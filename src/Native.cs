using System;
using System.Runtime.InteropServices;
using D = System.Drawing;
using System.Drawing.Imaging;

static class Native {
    [StructLayout(LayoutKind.Sequential)]
    public struct Box { public int L,T,R,B; }
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Box b);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h,int n);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h,int n,int v);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);

    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr source);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,int[] header,uint usage,out IntPtr pixels,IntPtr section,uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();

    static bool Fits(D.Rectangle r,int w,int h){
        return r.Width>0 && r.Height>0 && r.X>=0 && r.Y>=0 && r.X<=w-r.Width && r.Y<=h-r.Height;
    }

    // PrintWindow renders Chromium from (0,0), ignoring viewport offsets.
    // Limit the destination to the first candidate; grow only when an alternative is needed.
    public static Tuple<int,D.Color> Inspect(IntPtr h,int w,int height,D.Rectangle[] regions) {
        if(w<1 || height<1 || (long)w*height>36000000 || regions==null) return null;
        int first=-1,right=0,bottom=0;
        for(int i=0;i<regions.Length;i++){
            var r=regions[i];
            if(!Fits(r,w,height))continue;
            if(first<0)first=i;
            right=Math.Max(right,r.Right);bottom=Math.Max(bottom,r.Bottom);
        }
        if(first<0)return null;
        var preferred=regions[first];
        if((long)preferred.Right*preferred.Bottom < (long)right*bottom*9/10){
            var match=Capture(h,preferred.Right,preferred.Bottom,regions,first,first+1);
            if(match!=null)return match;
        }
        return Capture(h,right,bottom,regions,first,regions.Length);
    }

    // A loading screen can have controls in the top right and a logo in the middle.
    // Look for independent high-contrast edges in the actual toolbar / navigation area.
    internal static unsafe bool HasInterface(IntPtr pixels,int width,int height,int stride) {
        if(width<160 || height<56 || pixels==IntPtr.Zero)return false;
        int groups=0, last=-1;
        for(int x=14;x<width-12;x+=2){
            if(x/24==last)continue;
            int hits=0;
            for(int y=10;y<height-3;y+=2){
                if(x>width*0.6 && y<height*0.42)continue;
                byte* q=(byte*)pixels+y*stride+4*x;
                if(Math.Abs(q[1]-q[9])>=35 || Math.Abs(q[1]-q[2*stride+1])>=35)hits++;
                if(hits>=3){
                    last=x/24;
                    if(++groups>=3)return true;
                    break;
                }
            }
        }
        return false;
    }
    public static bool Ready(IntPtr h,int w,int height,double dpi){
        if(w<320*dpi || height<260*dpi || w>16384 || dpi<=0)return false;
        int rows=Math.Min(height/3,(int)Math.Ceiling(118*dpi));
        return Capture(h,w,rows,null,0,0)!=null;
    }

    static unsafe Tuple<int,D.Color> Capture(IntPtr h,int width,int height,D.Rectangle[] regions,int start,int end){
        // BITMAPINFOHEADER: negative height gives top-down rows, one plane, 32-bit BGRX.
        int[] header={40,width,-height,(32<<16)|1,0,0,0,0,0,0};
        IntPtr dc=CreateCompatibleDC(IntPtr.Zero),dib=IntPtr.Zero,previous=IntPtr.Zero,pixels;
        if(dc==IntPtr.Zero)return null;
        try{
            dib=CreateDIBSection(dc,header,0,out pixels,IntPtr.Zero,0);
            if(dib==IntPtr.Zero || pixels==IntPtr.Zero)return null;
            previous=SelectObject(dc,dib);
            if(previous==IntPtr.Zero || !PrintWindow(h,dc,2) || !GdiFlush())return null;
            if(regions==null)
                return HasInterface(pixels,width,height,width*4)?Tuple.Create(0,D.Color.Empty):null;
            for(int i=start;i<end;i++){
                var r=regions[i];
                if(!Fits(r,width,height))continue;
                var color=Blank((byte*)pixels+4*(width*r.Y+r.X),width*4,r.Width,r.Height);
                if(color.HasValue)return Tuple.Create(i,color.Value);
            }
            return null;
        }finally{
            if(previous!=IntPtr.Zero)SelectObject(dc,previous);
            DeleteDC(dc);
            if(dib!=IntPtr.Zero)DeleteObject(dib);
        }
    }
    public static unsafe D.Color? Blank(D.Bitmap bmp,D.Rectangle region){
        if(!Fits(region,bmp.Width,bmp.Height))return null;
        var data=bmp.LockBits(region,ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try {return Blank((byte*)data.Scan0,data.Stride,region.Width,region.Height);}
        finally {bmp.UnlockBits(data);}
    }
    static unsafe D.Color? Blank(byte* first,int stride,int width,int height){
        // The image viewer's dimmed margin can be #040404. Keep rejecting
        // black capture failures and require an almost flat neutral margin here.
        bool dim=first[2]<5;
        if(dim && (first[2]!=4 || first[0]!=4 || first[1]!=4))return null;
        if(Math.Abs(first[0]-first[2])>36 || Math.Abs(first[1]-first[2])>36) return null;
        int tolerance=dim?1:5;
        for(int y=0;y<height;y++){
            byte* p=first+y*stride;
            for(int x=0;x<width;x++,p+=4)
                if(Math.Abs(p[0]-first[0])>tolerance || Math.Abs(p[1]-first[1])>tolerance || Math.Abs(p[2]-first[2])>tolerance) return null;
        }
        return D.Color.FromArgb(first[2],first[1],first[0]);
    }
}

