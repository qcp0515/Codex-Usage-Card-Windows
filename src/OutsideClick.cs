using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

// WPF's implicit capture is unreliable on non-activating tool windows.
// Observe only button-down events while the popup is open. Never swallow a click.
sealed class OutsideClick : IDisposable {
    delegate IntPtr MouseProc(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id,MouseProc proc,IntPtr module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string module);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point point);
    readonly MouseProc proc;
    readonly Flyout popup;
    readonly IntPtr hwnd,owner;
    IntPtr hook;

    public OutsideClick(Flyout p){
        popup=p;
        hwnd=((HwndSource)PresentationSource.FromVisual(p.Child)).Handle;
        var source=p.PlacementTarget==null?null:PresentationSource.FromVisual(p.PlacementTarget) as HwndSource;
        if(source!=null)owner=source.Handle;
        proc=Observe;
        hook=SetWindowsHookEx(14,proc,GetModuleHandle(null),0);
        if(hook==IntPtr.Zero)popup.StaysOpen=false;
    }
    IntPtr Observe(int code,IntPtr message,IntPtr data){
        long m=message.ToInt64();
        if(code>=0 && (m==0x201 || m==0x204 || m==0x207 || m==0x20B)){
            Native.Box r;
            if(Native.GetWindowRect(hwnd,out r)){
                int x=Marshal.ReadInt32(data),y=Marshal.ReadInt32(data,4);
                int margin=(int)(Native.GetDpiForWindow(hwnd)*14/96);
                // The badge toggles on right-button release. Closing on press as well
                // would reopen the menu after a long press or with animation disabled.
                bool toggle=m==0x204 && owner!=IntPtr.Zero && WindowFromPoint(new System.Drawing.Point(x,y))==owner;
                if(!toggle && (x<r.L+margin || x>=r.R-margin || y<r.T+margin || y>=r.B-margin))
                    popup.Dispatcher.BeginInvoke(new Action(()=>popup.Dismiss()));
            }
        }
        return CallNextHookEx(hook,code,message,data);
    }
    public void Dispose(){
        if(hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}
    }
}
