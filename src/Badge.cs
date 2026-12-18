using System;
using System.Windows;
using System.Windows.Media;
using System.Globalization;
using System.Windows.Media.Animation;

sealed class Badge : FrameworkElement {
    public Quota.Window[] Data;
    public bool ShowContext, Stale;
    public ContextReading Context;
    internal static int UsedPercent(ContextReading value){
        if(value==null || value.Window<=0 || value.Used<0)return -1;
        return (int)Math.Round(100*Math.Min(1,(double)value.Used/value.Window));
    }
    // Advisory percentages, interpolated between the two window profiles.
    static readonly int[] Standard={25,40,60},Large={20,35,55};
    static readonly string[] MarkerColors={"E5AF22","F07822","E44252"};
    internal static double Threshold(int level,long window){
        double t=Math.Max(0,Math.Min(1,(window-258400.0)/(475000-258400)));
        double percent=Standard[level]+(Large[level]-Standard[level])*t;
        return Math.Round(percent,1,MidpointRounding.AwayFromZero)/100;
    }
    internal static Brush MarkerBrush(int level){return Brush(MarkerColors[level]);}
    void Markers(DrawingContext dc,Point center,double radius){
        var halo=new Pen(new SolidColorBrush(Surface),.65);
        for(int level=0;level<3;level++){
            double angle=2*Math.PI*Threshold(level,Context.Window);
            var direction=new Vector(Math.Sin(angle),-Math.Cos(angle));
            dc.DrawEllipse(MarkerBrush(level),halo,center+direction*radius,1.38,1.38);
        }
    }
    public Color Surface=Colors.White;
    public int Count { get {return Data==null?0:Data.Length;} }
    public int W {get{return 40;}}
    const int Pitch=62,ContextGap=7;
    public int HeightFor(bool context){return Data==null?48:68+Pitch*(Count-1)+(context?Pitch+ContextGap:0);}
    public int H {get{return HeightFor(ShowContext);}}
    readonly ContinuousOutline outline=new ContinuousOutline(12);
    bool firstReading;
    double[] from={0,0};
    static readonly DependencyProperty ProgressProperty=DependencyProperty.Register("Progress",typeof(double),typeof(Badge),new FrameworkPropertyMetadata(1.0,FrameworkPropertyMetadataOptions.AffectsRender));
    public void Update(Quota.Window[] next){
        for(int i=0;i<next.Length;i++){
            var previous=Data==null?null:Array.Find(Data,q=>q.Minutes==next[i].Minutes);
            from[i]=previous==null?0:previous.Remaining;
        }
        firstReading=Data==null;
        Data=next;Stale=false;
        if(SystemParameters.ClientAreaAnimation)
            BeginAnimation(ProgressProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(240)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
        InvalidateVisual();
    }
    static SolidColorBrush Brush(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));}
    // Interpolate in linear light. These are control points, not discrete bands.
    static readonly int[] stops={0,10,22,33,43,52,62,78,100};
    static readonly Color[] colors={
        Color.FromRgb(211,36,58), Color.FromRgb(239,67,71), Color.FromRgb(244,130,52),
        Color.FromRgb(173,94,204), Color.FromRgb(57,113,231), Color.FromRgb(17,154,202),
        Color.FromRgb(5,166,124), Color.FromRgb(20,179,86), Color.FromRgb(81,200,65)
    };
    static Color Mix(Color a,Color b,double amount){
        float t=(float)Math.Max(0,Math.Min(1,amount));
        return Color.FromScRgb(1,a.ScR+(b.ScR-a.ScR)*t,a.ScG+(b.ScG-a.ScG)*t,a.ScB+(b.ScB-a.ScB)*t);
    }
    internal static Color Ring(double remaining,bool dark){
        int i=1;
        while(i<stops.Length-1 && remaining>stops[i])i++;
        var c=Mix(colors[i-1],colors[i],(remaining-stops[i-1])/(stops[i]-stops[i-1]));
        return dark?Mix(c,Colors.White,.10):c;
    }
    public static string Label(Quota.Window window){
        int m=window.Minutes;
        // Keep the server's actual period and reset time. Only shorten the display label.
        bool monthlyPlan=window.Plan=="Free" || window.Plan=="Go";
        if(m==30*1440 || (monthlyPlan && m%1440==0 && m>=28*1440 && m<=31*1440))return "月额度";
        if(m==10080)return "周额度";
        return (m%1440==0?m/1440+"天":m%60==0?m/60+"h":m+"分")+"额度";
    }
    void Text(DrawingContext dc,string s,double x,double y,double size,Brush color,bool bold){
        var t=new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
          new Typeface(new FontFamily(bold?"Segoe UI":"Microsoft YaHei UI"),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal),
          size,color,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        t.MaxTextWidth=37;t.MaxLineCount=1;t.TextAlignment=TextAlignment.Center;
        dc.DrawText(t,new Point(x-18.5,y));
    }
    protected override void OnRender(DrawingContext dc){
        bool dark=Surface.R<145;
        dc.DrawGeometry(new SolidColorBrush(Surface),new Pen(Brush(dark?(IsMouseOver?"40FFFFFF":"20FFFFFF"):(IsMouseOver?"48526474":"23526474")),1),outline.For(new Rect(.5,.5,W-1,H-1)));
        if(Data==null){
            // A failed first read gets a compact retry indicator, never a pair of empty rings.
            var pen=new Pen(Brush(dark?"FFB467":"B56019"),1.65){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            dc.DrawGeometry(null,pen,Geometry.Parse("M27,17 A7.2,7.2 0 1 0 26,22 M27,12 L27,17 L22,17"));
            Text(dc,"重试中",20,29,9,Brush(dark?"E7E8EC":"55616D"),false);
            return;
        }
        for(int i=0;i<Count+(ShowContext?1:0);i++){
            bool context=i==Count;
            double x=20,y=21+Pitch*i+(context?ContextGap:0);
            if(context){
                var line=new Pen(Brush(dark?"34FFFFFF":"22000000"),.8);
                dc.DrawLine(line,new Point(10,y-21),new Point(30,y-21));
            }
            int value=context?UsedPercent(Context):Data[i].Remaining;
            double v=context?value:from[i]+(value-from[i])*(double)GetValue(ProgressProperty);
            var center=new Point(x,y);
            bool muted=context?value<0:Stale;
            double remaining=context?100-value:firstReading?value:v;
            var arcColor=muted?Colors.Gray:Ring(remaining,dark);
            var track=value<0?(dark?Color.FromRgb(104,104,104):Color.FromRgb(190,190,190)):Mix(Surface,arcColor,dark?.17:.26);
            var ink=dark?Color.FromRgb(245,247,245):Color.FromRgb(37,49,58);
            if(value<0)ink=dark?Color.FromRgb(180,180,180):Color.FromRgb(122,122,122);
            if(!muted)ink=Mix(ink,dark?Color.FromRgb(255,145,137):Color.FromRgb(191,39,39),(20-remaining)/12.0);
            const double r=12.85;
            dc.DrawEllipse(null,new Pen(new SolidColorBrush(track),3.6),center,r,r);
            var pen=new Pen(new SolidColorBrush(arcColor),3.9){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            if(v>=99.99)dc.DrawEllipse(null,pen,center,r,r);
            else if(v>0){
                var arc=new StreamGeometry();double a=v*Math.PI/50;
                using(var g=arc.Open()){
                    g.BeginFigure(new Point(x,y-r),false,false);
                    g.ArcTo(new Point(x+r*Math.Sin(a),y-r*Math.Cos(a)),new Size(r,r),0,v>50,SweepDirection.Clockwise,true,false);
                }
                dc.DrawGeometry(null,pen,arc);
            }
            if(context && !muted)Markers(dc,center,r);
            Text(dc,value<0?"—":value+"%",x,y+16,11.5,new SolidColorBrush(ink),true);
            Text(dc,context?"上下文":Label(Data[i]),x,y+31,8.5,Brush(dark?"B6BBB7":"65737C"),false);
        }
    }
}

