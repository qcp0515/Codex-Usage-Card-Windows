using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class ClientWindow {
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,int cmd);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input input);
    [StructLayout(LayoutKind.Sequential)] struct Input {public int size; public uint tick;}
    public static bool RecentInput(){
        var input=new Input{size=8};
        return GetLastInputInfo(ref input) && unchecked((uint)Environment.TickCount-input.tick)<900;
    }
    public static bool Cloaked(IntPtr h){
        int flag;
        return DwmGetWindowAttribute(h,14,out flag,4)==0 && flag!=0;
    }
    internal static bool IsMain(IntPtr h,int pid){
        if(!IsWindowVisible(h) || IsIconicOrTool(h) || GetWindow(h,4)!=IntPtr.Zero || Cloaked(h))return false;
        try{using(var process=Process.GetProcessById(pid))return process.MainWindowHandle==h;}
        catch(ArgumentException){return false;}
        catch(InvalidOperationException){return false;}
        catch(System.ComponentModel.Win32Exception){return false;}
    }
    static bool IsIconicOrTool(IntPtr h){
        return Native.IsIconic(h) || (Native.GetWindowLong(h,-20)&0x80)!=0;
    }
    public static IntPtr Find(out int id,out string exe){
        bool starting;
        return Find(out id,out exe,out starting);
    }
    public static IntPtr Find(out int id,out string exe,out bool starting){
        starting=false;
        id=0;exe=null;
        int session;
        using(var current=Process.GetCurrentProcess())session=current.SessionId;
        IntPtr result=IntPtr.Zero;
        foreach(var p in Process.GetProcessesByName("ChatGPT")){
            using(p){
                try{
                    if(result!=IntPtr.Zero || p.SessionId!=session)continue;
                    var h=p.MainWindowHandle;
                    if(h==IntPtr.Zero || (Native.GetWindowLong(h,-20)&0x80)!=0){
                        if((DateTime.Now-p.StartTime).TotalMinutes<3)starting=true;
                        continue;
                    }
                    string path=p.MainModule.FileName;
                    if(path.IndexOf(@"\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)<0)continue;
                    string cli=Path.Combine(Path.GetDirectoryName(path),"resources","codex.exe");
                    if(!File.Exists(cli))continue;
                    exe=cli;id=p.Id;result=h;
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
        }
        return result;
    }
    // Keep the card immediately above the client, below independent foreground windows.
    public static void Stack(IntPtr card,IntPtr host){
        IntPtr previous=GetWindow(host,3);
        if(previous==card)return;
        if(previous!=IntPtr.Zero && (Native.GetWindowLong(previous,-20)&8)!=0)previous=IntPtr.Zero;
        Native.SetWindowPos(card,previous,0,0,0,0,0x13);
    }
    public static bool Covered(IntPtr host,IntPtr foreground){
        if(foreground==IntPtr.Zero || foreground==host || Native.IsIconic(foreground))return false;
        var screen=Screen.FromHandle(host);
        if(Screen.FromHandle(foreground).DeviceName!=screen.DeviceName)return false;
        if(Native.IsZoomed(foreground))return true;
        Native.Box r;
        var b=screen.Bounds;
        return Native.GetWindowRect(foreground,out r) && r.L<=b.Left && r.T<=b.Top && r.R>=b.Right && r.B>=b.Bottom;
    }
}
