using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// One cursor per recently modified rollout. Never deserialize conversation bodies.
internal sealed class TurnMonitor : IDisposable {
    sealed class Cursor {
        public long Offset;
        public string Turn;
        public DateTime Written;
        public int Used;
        public readonly byte[] Header=new byte[512];
    }
    static readonly Regex Event=new Regex(@"^\{(?:\s*""(?:timestamp|ordinal)""\s*:\s*(?:""[^""]*""|\d+)\s*,)*\s*""type""\s*:\s*""event_msg""\s*,\s*""payload""\s*:\s*\{\s*""type""\s*:\s*""(task_started|task_complete|turn_aborted)""");
    static readonly Regex Id=new Regex(@"""turn_id""\s*:\s*""([a-zA-Z0-9_-]+)""");
    readonly string root;
    readonly byte[] buffer=new byte[32768];
    readonly Dictionary<string,Cursor> files=new Dictionary<string,Cursor>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> pending=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    FileSystemWatcher watcher;
    Timer timer;
    DateTime reconcile;
    volatile bool disposed, rescan=true;
    int running, count=-2;
    public int Count {get{return Volatile.Read(ref count);}}
    public TurnMonitor(string directory){
        root=Path.GetFullPath(directory);
        timer=new Timer(Pump,null,0,400);
    }
    void Enqueue(string path){
        lock(pending)if(!disposed)pending.Add(Path.GetFullPath(path));
    }
    void Watch(){
        var w=new FileSystemWatcher(root,"*.jsonl"){
            IncludeSubdirectories=true,NotifyFilter=NotifyFilters.FileName|NotifyFilters.Size|NotifyFilters.LastWrite
        };
        w.Changed+=OnWrite;w.Created+=OnWrite;w.Deleted+=OnWrite;
        w.Renamed+=(s,e)=>{Enqueue(e.OldFullPath);Enqueue(e.FullPath);};
        w.Error+=(s,e)=>rescan=true;
        try{w.EnableRaisingEvents=true;watcher=w;}
        catch{w.Dispose();throw;}
    }
    void OnWrite(object sender,FileSystemEventArgs e){Enqueue(e.FullPath);}

    void Pump(object state){
        if(disposed || Interlocked.Exchange(ref running,1)!=0)return;
        try{
            var now=DateTime.UtcNow;
            if(watcher==null){
                if(now<reconcile)return;
                Watch();rescan=true;
            }
            if(rescan || now>=reconcile){
                if(!Directory.Exists(root))throw new DirectoryNotFoundException();
                rescan=false;
                reconcile=now.AddMinutes(2);
                foreach(string path in files.Keys)Enqueue(path);
                foreach(var f in new DirectoryInfo(root).EnumerateFiles("*.jsonl",SearchOption.AllDirectories)){
                    if(disposed)return;
                    if(now-f.LastWriteTimeUtc<TimeSpan.FromMinutes(15))Enqueue(f.FullName);
                }
            }
            string[] batch;
            lock(pending){
                if(pending.Count==0){
                    if(files.Count==0)Volatile.Write(ref count,0);
                    return;
                }
                batch=new string[pending.Count];pending.CopyTo(batch);pending.Clear();
            }
            bool failed=false;
            foreach(string path in batch){
                if(disposed)return;
                try{Consume(path,now);}
                catch(IOException){failed=true;Enqueue(path);}
                catch(UnauthorizedAccessException){failed=true;Enqueue(path);}
            }
            int active=0;
            foreach(var f in files.Values)if(f.Turn!=null)active++;
            Volatile.Write(ref count,failed?-1:active);
        }catch(Exception){
            Volatile.Write(ref count,-1);
            if(watcher!=null)watcher.Dispose();
            watcher=null;reconcile=DateTime.UtcNow.AddSeconds(20);
        }finally{
            Array.Clear(buffer,0,buffer.Length);
            Volatile.Write(ref running,0);
            if(disposed && watcher!=null)watcher.Dispose();
        }
    }
    void Consume(string path,DateTime now){
        var info=new FileInfo(path);
        if(!info.Exists || now-info.LastWriteTimeUtc>TimeSpan.FromMinutes(15)){files.Remove(path);return;}
        Cursor f;
        if(!files.TryGetValue(path,out f) || info.Length<f.Offset ||
           (info.Length==f.Offset && f.Written!=info.LastWriteTimeUtc)){
            f=new Cursor();files[path]=f;
        }
        if(info.Length==f.Offset)return;
        using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            if(f.Offset==0 && info.Length>1048576){
                // Walk backwards only until we have the most recent lifecycle marker.
                long end=info.Length;
                while(end>0 && !disposed){
                    long start=Math.Max(0,end-1048576);
                    input.Position=start;
                    var probe=new Cursor();
                    bool seen=Read(input,probe,end);
                    if(seen || start==0){
                        f.Turn=probe.Turn;
                        break;
                    }
                    end=start+512;
                }
                input.Position=info.Length-1048576;
                f.Offset=input.Position;
            }
            else input.Position=f.Offset;
            Read(input,f,info.Length);
            f.Written=info.LastWriteTimeUtc;
        }
    }
    bool Read(FileStream input,Cursor f,long end){
        bool seen=false;
        while(input.Position<end && !disposed){
            int n=input.Read(buffer,0,(int)Math.Min(buffer.Length,end-input.Position));
            if(n==0)break;
            for(int i=0;i<n;){
                int newline=Array.IndexOf(buffer,(byte)10,i,n-i);
                int limit=newline<0?n:newline;
                int take=Math.Min(limit-i,f.Header.Length-f.Used);
                if(take>0){Buffer.BlockCopy(buffer,i,f.Header,f.Used,take);f.Used+=take;}
                if(newline<0 && !(input.Position==end && end<input.Length && f.Used==512))break;
                if(f.Used>0 && f.Header[0]==123){
                    string line=Encoding.ASCII.GetString(f.Header,0,f.Used);
                    var m=Event.Match(line);
                    if(m.Success){
                        var id=Id.Match(line);
                        string key=id.Success?id.Groups[1].Value:"";
                        if(m.Groups[1].Value=="task_started")f.Turn=key;
                        else if(key=="" || f.Turn=="" || key==f.Turn)f.Turn=null;
                        seen=true;
                    }
                }
                if(newline<0)break;
                Array.Clear(f.Header,0,f.Used);
                f.Used=0;i=newline+1;
            }
            f.Offset=input.Position;
        }
        return seen;
    }
    public void Dispose(){
        disposed=true;
        timer.Dispose();
        if(Volatile.Read(ref running)==0 && watcher!=null)watcher.Dispose();
    }
}



