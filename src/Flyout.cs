using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using System.Windows.Automation;
using System.Windows.Shapes;

abstract class CardPopup : Popup {
    protected readonly bool dark;
    protected readonly Brush ink, muted,hover,accent;
    protected Brush Paint(string light,string night) {
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+(dark?night:light)));
    }
    protected static DropShadowEffect Shadow(double blur,double depth,double opacity){
        return new DropShadowEffect{Color=Colors.Black,BlurRadius=blur,ShadowDepth=depth,Direction=270,Opacity=opacity};
    }
    public Border Shell(UIElement contents){
        return new ContinuousBorder(18){Background=Paint("FFFFFF","262729"),BorderBrush=Paint("E5E7EA","424345"),BorderThickness=new Thickness(1),
            Margin=new Thickness(14),Effect=Shadow(14,3,dark?.32:.13),Child=contents};
    }
    DoubleAnimation fade;
    public void FadeOut(Action done){
        if(!SystemParameters.ClientAreaAnimation){done();return;}
        var animation=new DoubleAnimation(Child.Opacity,0,TimeSpan.FromMilliseconds(160)){
            EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseInOut}
        };
        fade=animation;
        animation.Completed+=(s,e)=>{if(fade==animation)done();};
        Child.BeginAnimation(UIElement.OpacityProperty,animation);
    }
    public void CancelFade(){
        if(fade==null)return;
        fade=null;
        Child.BeginAnimation(UIElement.OpacityProperty,null);
    }
    protected CardPopup(bool night){
        dark=night;
        ink=Paint("24272B","F3F4F6");muted=Paint("676E77","B3B8C0");hover=Paint("F2F4F6","36383C");accent=Paint("087B60","65DFB3");
        AllowsTransparency=true;StaysOpen=true;
        Opened+=(s,e)=>{
            if(!SystemParameters.ClientAreaAnimation)return;
            var shell=Child;
            var translate=new TranslateTransform();
            shell.RenderTransform=translate;
            var duration=TimeSpan.FromMilliseconds(145);
            shell.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,duration){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
            translate.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(5,0,duration){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
        };
    }
}

sealed class Flyout : CardPopup {
    readonly Action<string> choose;
    bool closing;

    // Several sources can request dismissal in the same frame. Run a selection once,
    // after Closed has released the mouse hook and saved any live resize.
    public void Dismiss(string selection=null){
        if(!IsOpen || closing)return;
        closing=true;
        if(Child.IsMouseCaptureWithin)System.Windows.Input.Mouse.Capture(null);
        Child.IsHitTestVisible=false;
        FadeOut(()=>{
            IsOpen=false;
            if(selection!=null)choose(selection);
        });
    }

    public Flyout(bool night,bool context,bool hidden,bool maximized,int zoom,bool centered,bool atCorner,Action<int> resize,Action<string> select):base(night){
        choose=select;
        var body=new StackPanel{Width=186,Margin=new Thickness(8)};
        body.Children.Add(SizeControl(maximized,zoom,resize));
        body.Children.Add(new Border{Height=1,Background=Paint("EDEEF0","3A3C40"),Margin=new Thickness(9,0,9,5)});
        body.Children.Add(Entry("立即刷新","M17 8 A7.2 7.2 0 1 0 16.6 13 M17 3 V8 H12"));
        body.Children.Add(Entry("显示上下文","M10 2 A8 8 0 1 1 2 10 M10 6 A4 4 0 1 1 6 10",context));
        body.Children.Add(Entry("右侧居中","M15 3 H5 Q3 3 3 5 V15 Q3 17 5 17 H15 M8 10 H17 M14 7 L17 10 L14 13",centered));
        body.Children.Add(Entry("恢复右下角","M9 3 H5 Q3 3 3 5 V15 Q3 17 5 17 H15 Q17 17 17 15 V11 M8 8 L13 13 M8.5 13 H13 V8.5",!centered && atCorner));
        body.Children.Add(Entry(hidden?"显示卡片":"隐藏卡片","M1.5 10 Q10 -2 18.5 10 Q10 22 1.5 10 Z M12.6 10 A2.6 2.6 0 1 1 7.4 10 A2.6 2.6 0 1 1 12.6 10"+(hidden?"":" M3 3 L17 17")));
        body.Children.Add(new Border{Height=1,Background=Paint("EDEEF0","3A3C40"),Margin=new Thickness(9,5,9,5)});
        body.Children.Add(Entry("退出卡片","M10 2 V9 M5.6 4.5 A7.3 7.3 0 1 0 14.4 4.5"));
        Child=Shell(body);
        OutsideClick listener=null;
        // The non-activating popup does not receive focus or keyboard events.
        var escape=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        escape.Tick+=(s,e)=>{if((Native.GetAsyncKeyState(27)&32768)!=0)Dismiss();};
        Closed+=(s,e)=>{escape.Stop();if(listener!=null)listener.Dispose();};
        Opened+=(s,e)=>{listener=new OutsideClick(this);escape.Start();};
    }
    FrameworkElement SizeControl(bool maximized,int initial,Action<int> apply){
        var section=new StackPanel{Margin=new Thickness(10,5,10,4)};
        var title=new Grid();
        var label=new TextBlock{Text=maximized?"最大化尺寸":"窗口尺寸",Foreground=ink,FontSize=12.5,FontFamily=new FontFamily("Microsoft YaHei UI")};
        var readout=new TextBlock{Foreground=accent,FontWeight=FontWeights.SemiBold,FontSize=13,HorizontalAlignment=HorizontalAlignment.Right};
        title.Children.Add(label);title.Children.Add(readout);section.Children.Add(title);
        var slider=new Canvas{Width=166,Height=28,Background=Brushes.Transparent,Cursor=System.Windows.Input.Cursors.Hand,Margin=new Thickness(0,2,0,0)};
        var track=new Border{Width=154,Height=4,CornerRadius=new CornerRadius(2),Background=Paint("E5E9EB","494D50")};
        var progress=new Border{Height=4,CornerRadius=new CornerRadius(2),Background=accent};
        var knob=new Ellipse{Width=14,Height=14,Fill=Brushes.White,Stroke=accent,StrokeThickness=2,Effect=Shadow(3,1,.14)};
        foreach(var item in new Border[]{track,progress}){Canvas.SetTop(item,12);Canvas.SetLeft(item,6);slider.Children.Add(item);}
        Canvas.SetTop(knob,7);slider.Children.Add(knob);section.Children.Add(slider);
        int value=initial;
        Action<int> show=v=>{
            value=Math.Max(80,Math.Min(200,v));
            readout.Text=value+"%";progress.Width=154*(value-80)/120.0;
            Canvas.SetLeft(knob,progress.Width-1);
            AutomationProperties.SetName(slider,label.Text+" "+readout.Text);
        };
        show(initial);
        Action<double> drag=x=>{
            int previous=value;
            show(80+(int)Math.Round(120*(x-6)/154));
            if(value!=previous)apply(value);
        };
        slider.MouseLeftButtonDown+=(s,e)=>{slider.CaptureMouse();drag(e.GetPosition(slider).X);e.Handled=true;};
        slider.MouseMove+=(s,e)=>{if(slider.IsMouseCaptured)drag(e.GetPosition(slider).X);};
        slider.MouseLeftButtonUp+=(s,e)=>{
            if(!slider.IsMouseCaptured)return;
            drag(e.GetPosition(slider).X);slider.ReleaseMouseCapture();e.Handled=true;

        };
        return section;
    }
    Button Entry(string name,string path,bool selected=false){
        var line=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(10,0,0,0)};
        var glyph=new Path{Data=Geometry.Parse(path),Stroke=selected?accent:muted,StrokeThickness=1.65,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        var canvas=new Canvas{Width=20,Height=20};canvas.Children.Add(glyph);
        line.Children.Add(new Viewbox{Child=canvas,Width=16,Height=16});
        line.Children.Add(new TextBlock{Text=name,FontSize=12.5,FontFamily=new FontFamily("Microsoft YaHei UI"),FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal,Foreground=selected?accent:ink,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(11,0,0,0)});
        var content=new Grid();
        content.Children.Add(line);
        if(selected){
            var check=new Path{Data=Geometry.Parse("M1 6 L5 10 L13 2"),Stroke=accent,StrokeThickness=1.7,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
                VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,13,0)};
            content.Children.Add(check);
        }
        Brush normal=Brushes.Transparent;
        var border=new ContinuousBorder(7){Background=normal,Child=content};
        var button=new Button{Content=border,Height=34,Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))}};
        AutomationProperties.SetName(button,name);
        button.MouseEnter+=(s,e)=>{border.Background=hover;};
        button.MouseLeave+=(s,e)=>border.Background=normal;
        button.Click+=(s,e)=>Dismiss(name);
        return button;
    }
}


