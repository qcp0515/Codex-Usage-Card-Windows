using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class Quota
{
    public class Window
    {
        public int Minutes, Remaining;
        public long Reset;
        public string Plan;
    }

    public static async Task<Window[]> ReadAsync(string exe)
    {
        using (var session = new Session())
            return await session.ReadAsync(exe).ConfigureAwait(false);
    }

    private sealed class RequestFailure : Exception
    {
        public readonly bool Transient;
        public RequestFailure(string reason, bool transient = false) : base(reason)
        {
            Transient = transient;
        }
    }

    public static string Describe(Exception e)
    {
        if (e is AggregateException) e = e.GetBaseException();
        if (e is RequestFailure) return e.Message;
        if (e is TimeoutException) return "额度请求超时";
        if (e is FileNotFoundException) return "找不到 Codex 命令行程序";
        if (e is System.ComponentModel.Win32Exception || e is UnauthorizedAccessException)
            return "无法启动 Codex 命令行程序";
        if (e is InvalidDataException) return "未返回可用额度";
        if (e is IOException) return "额度查询进程已断开";
        return "额度读取失败";
    }

    // Translate only known categories. Server messages may contain private URLs.
    private static Exception Classify(object error, int id)
    {
        string msg = Convert.ToString(Field(error, "message")).ToLowerInvariant();
        if (msg.Contains("401") || msg.Contains("unauthorized") || msg.Contains("login") ||
            msg.Contains("logged in") || msg.Contains("authentication"))
            return new RequestFailure("请检查 Codex 登录状态");
        if (msg.Contains("403")) return new RequestFailure("额度查询被拒绝");
        if (msg.Contains("429") || msg.Contains("too many requests"))
            return new RequestFailure("额度查询过于频繁");
        if (msg.Contains("timeout") || msg.Contains("timed out"))
            return new RequestFailure("额度请求超时", true);
        if (msg.Contains("sending request") || msg.Contains("connect") || msg.Contains("network"))
            return new RequestFailure("无法连接额度服务", true);
        if (id == 1) return new RequestFailure("Codex 初始化失败");
        return new RequestFailure("额度服务暂不可用");
    }

    private static ProcessStartInfo StartInfo(string exe)
    {
        if (!Path.IsPathRooted(exe) || !File.Exists(exe))
            throw new FileNotFoundException("Codex CLI unavailable.");
        var start = new ProcessStartInfo(exe, "app-server --stdio")
        {
            WorkingDirectory = Path.GetDirectoryName(exe),
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8
        };
        // A scheduled task does not inherit the desktop app's proxy environment.
        // Respect an explicit environment or bypass list. Only mirror a configured
        // local Windows HTTP proxy into this child process; never save its address.
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HTTPS_PROXY")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ALL_PROXY")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_PROXY")))
        {
            try
            {
                var target = new Uri("https://chatgpt.com/");
                var proxy = System.Net.WebRequest.GetSystemWebProxy().GetProxy(target);
                if (proxy != null && proxy.IsLoopback && proxy.Scheme == "http" &&
                    proxy.UserInfo.Length == 0 && proxy.AbsolutePath == "/" &&
                    proxy.Query.Length == 0 && proxy.Fragment.Length == 0)
                    start.EnvironmentVariables["HTTPS_PROXY"] = proxy.GetLeftPart(UriPartial.Authority);
            }
            catch (System.Net.WebException) { }
            catch (NotSupportedException) { }
        }
        return start;
    }

    public sealed class Session : IDisposable
    {
        // Only the current owner of the lock can read or close these pipes.
        private readonly object gate = new object();
        private readonly CancellationTokenSource closing = new CancellationTokenSource();
        private Process child;
        private string executable;
        private int nextId, disposed;

        public Task<Window[]> ReadAsync(string exe)
        {
            return Task.Run(() =>
            {
                lock (gate)
                {
                    if (disposed != 0) throw new ObjectDisposedException("Session");
                    try { return Query(exe, closing.Token); }
                    catch { CloseChild(); throw; }
                }
            });
        }

        private void Send(string message)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(message + "\n");
            child.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
            child.StandardInput.BaseStream.Flush();
        }

        private Window[] Query(string exe, CancellationToken cancel)
        {
            var clock = Stopwatch.StartNew();
            if (child != null && (child.HasExited || !String.Equals(executable, exe, StringComparison.OrdinalIgnoreCase)))
                CloseChild();
            if (child == null)
            {
                var start = StartInfo(exe);
                cancel.ThrowIfCancellationRequested();
                child = Process.Start(start);
                executable = exe;
                child.BeginErrorReadLine();
                Send(@"{""id"":1,""method"":""initialize"",""params"":{""clientInfo"":{""name"":""usage_card"",""title"":""Usage Card"",""version"":""1.0""}}}");
                Receive(child.StandardOutput, 1, clock, cancel);
                Send(@"{""method"":""initialized"",""params"":{}}");
                nextId = 2;
            }
            for (int attempt = 0; ; attempt++)
            {
                cancel.ThrowIfCancellationRequested();
                int id = nextId++;
                Send(@"{""id"":" + id + @",""method"":""account/rateLimits/read"",""params"":{}}");
                try { return Parse(Receive(child.StandardOutput, id, clock, cancel)); }
                catch (RequestFailure failure)
                {
                    if (!failure.Transient || attempt != 0 || clock.ElapsedMilliseconds >= 23500)
                        throw;
                    if (cancel.WaitHandle.WaitOne(1500)) cancel.ThrowIfCancellationRequested();
                }
            }
        }

        private void CloseChild()
        {
            if (child == null) return;
            using (var process = child)
            {
                child = null;
                try { process.StandardInput.Close(); } catch (IOException) { }
                catch (ObjectDisposedException) { }
                if (!process.WaitForExit(1200))
                {
                    Stop(process);
                    process.WaitForExit(1000);
                }
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            closing.Cancel();
            // Let the UI return immediately. A foreground thread keeps teardown
            // alive even if WPF shuts down while an RPC is still in progress.
            new Thread(() =>
            {
                lock (gate)
                {
                    CloseChild();
                    closing.Dispose();
                }
            }) { Name = "UsageCard shutdown" }.Start();
        }
    }
    private static void Stop(Process process)
    {
        try { if (!process.HasExited) process.Kill(); }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private static object Field(object obj, string name)
    {
        var fields = obj as IDictionary<string, object>;
        object value;
        return fields != null && fields.TryGetValue(name, out value) ? value : null;
    }

    private static object Receive(TextReader output, int id, Stopwatch clock, CancellationToken cancel)
    {
        var serializer = new JavaScriptSerializer();
        while (true)
        {
            // One deadline across initialization, unrelated notifications and the response.
            int left = 25000 - (int)clock.ElapsedMilliseconds;
            if (left <= 0) throw new TimeoutException();
            var read = output.ReadLineAsync();
            if (!read.Wait(left, cancel)) throw new TimeoutException();
            string line = read.GetAwaiter().GetResult();
            if (line == null) throw new IOException("Codex disconnected.");
            object message;
            try { message = serializer.DeserializeObject(line); }
            catch (ArgumentException) { continue; }
            catch (InvalidOperationException) { continue; }
            if (!object.Equals(Field(message, "id"), id) || Field(message, "method") != null)
                continue;
            if (Field(message, "error") != null)
                throw Classify(Field(message, "error"), id);
            return Field(message, "result");
        }
    }

    private static string PlanName(object value)
    {
        switch (Convert.ToString(value).Trim().ToLowerInvariant())
        {
            case "free": return "Free";
            case "go": return "Go";
            case "plus": return "Plus";
            case "pro": return "Pro";
            case "team": return "Team";
            case "business": return "Business";
            case "enterprise": return "Enterprise";
            case "edu": return "Edu";
            default: return null;
        }
    }

    private static Window[] Parse(object result)
    {
        // Never combine percentages from different metered buckets.
        var bucket = Field(Field(result, "rateLimitsByLimitId"), "codex") ?? Field(result, "rateLimits");
        var plan = PlanName(Field(bucket, "planType") ?? Field(Field(result, "rateLimits"), "planType"));
        var windows = new List<Window>(2);
        foreach (string key in new[] { "primary", "secondary" })
        {
            var item = Field(bucket, key);
            int minutes, used;
            long reset;
            if (!int.TryParse(Convert.ToString(Field(item, "windowDurationMins")), out minutes) ||
                minutes <= 0 || !int.TryParse(Convert.ToString(Field(item, "usedPercent")), out used) ||
                used < 0 || used > 100) continue;
            if (!long.TryParse(Convert.ToString(Field(item, "resetsAt")), out reset) ||
                reset < 0 || reset > 253402300799L) reset = 0;
            windows.Add(new Window { Minutes = minutes, Remaining = 100 - used, Reset = reset, Plan = plan });
        }
        if (windows.Count == 0) throw new InvalidDataException("No quota windows available.");
        windows.Sort((a, b) => a.Minutes.CompareTo(b.Minutes));
        return windows.ToArray();
    }
}

