using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// Two mirrored cubic Beziers per corner, matching ComposeUI's ContinuousCorners.
// Cache only the most recent outline per control, including during size changes.
sealed class ContinuousOutline {
    readonly double radius;
    Rect last;
    StreamGeometry path;
    public ContinuousOutline(double radius){this.radius=radius;}

    public Geometry For(Rect rect){
        if(path!=null && last==rect)return path;
        double l=rect.Left,t=rect.Top,r=rect.Right,b=rect.Bottom;
        double e=Math.Min(1.36*radius,Math.Min(rect.Width,rect.Height)/2);
        var geometry=new StreamGeometry();
        using(var g=geometry.Open()){
            g.BeginFigure(new Point(l+e,t),true,true);
            Corner(g,r,t,e,0,0,e);
            Corner(g,r,b,0,e,-e,0);
            Corner(g,l,b,-e,0,0,-e);
            Corner(g,l,t,0,-e,e,0);
        }
        geometry.Freeze();
        last=rect;
        return path=geometry;
    }

    static void Corner(StreamGeometryContext g,double x,double y,double ix,double iy,double ox,double oy){
        g.LineTo(new Point(x-ix,y-iy),true,true);
        g.BezierTo(new Point(x-.65*ix,y-.65*iy),new Point(x-.46*ix,y-.46*iy),
            new Point(x+.23*(ox-ix),y+.23*(oy-iy)),true,true);
        g.BezierTo(new Point(x+.46*ox,y+.46*oy),new Point(x+.65*ox,y+.65*oy),
            new Point(x+ox,y+oy),true,true);
    }
}

// The menu and details use uniform strokes. Keep WPF's Border layout and shadow.
sealed class ContinuousBorder : Border {
    readonly ContinuousOutline outline;
    public ContinuousBorder(double radius){outline=new ContinuousOutline(radius);}
    protected override void OnRender(DrawingContext dc){
        double stroke=BorderThickness.Left;
        if(RenderSize.Width<=stroke || RenderSize.Height<=stroke)return;
        var rect=new Rect(stroke/2,stroke/2,RenderSize.Width-stroke,RenderSize.Height-stroke);
        var pen=stroke>0 && BorderBrush!=null?new Pen(BorderBrush,stroke):null;
        dc.DrawGeometry(Background,pen,outline.For(rect));
    }
}
