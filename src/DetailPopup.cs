using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

sealed class DetailPopup : CardPopup {
    readonly StackPanel body=new StackPanel{Margin=new Thickness(16,13,16,12)};
    readonly Brush line,warning;
    readonly TextBlock[] countdowns=new TextBlock[2];
    readonly TextBlock[] markers=new TextBlock[3];
    static readonly string[] hints={"留意","建议压缩","建议新开"};
    UniformGrid guide;
    Quota.Window[] shown;
    DateTime updated;
    bool stale,showContext;
    TextBlock contextAmount,contextTokens;
    string error;
    int state;
    public bool Night {get{return dark;}}
    public DetailPopup(bool night):base(night){
        line=Paint("E8EBED","404246");warning=Paint("A35113","FFB474");
        Child=Shell(body);
        Placement=PlacementMode.Left;
        HorizontalOffset=-8;
    }
    static TextBlock Text(string value,Brush brush,double size,bool bold=false){
        return new TextBlock{Text=value,Foreground=brush,FontFamily=new FontFamily("Microsoft YaHei UI"),
            FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
    }
    static string Until(DateTime reset,DateTime now){
        var span=reset-now;
        if(span.TotalSeconds<=0)return "已到重置时间";
        if(span.TotalMinutes<1)return "不到 1 分钟后重置";
        return "还剩 "+(span.Days>0?span.Days+"天 ":"")+span.Hours+"时 "+span.Minutes+"分";
    }
    // Keep the visual tree while the pointer rests on the card.
    public void Render(Quota.Window[] data,bool expired,string problem,DateTime last,int active,DateTime now,bool enabled=false,ContextReading context=null){
        int mode=Math.Sign(active);
        bool layout=enabled!=showContext || data!=shown || stale!=expired || error!=problem || updated!=last || state!=mode;
        if(layout){
            showContext=enabled;shown=data;stale=expired;error=problem;updated=last;state=mode;
            Build();
        }
        if(data==null){if(layout)AlignPopup();return;}
        if(showContext){
            int used=Badge.UsedPercent(context);
            string amount=used<0?"—":"已用 "+used+"%";
            if(contextAmount.Text!=amount){
                contextAmount.Text=amount;
                contextAmount.Foreground=used<0?muted:AmountColor(100-used);
            }
            var visibility=used<0?Visibility.Collapsed:Visibility.Visible;
            if(guide.Visibility!=visibility){guide.Visibility=visibility;layout=true;}
            if(used>=0){
                for(int i=0;i<markers.Length;i++){
                    double threshold=Badge.Threshold(i,context.Window);
                    markers[i].Text=threshold.ToString("0.#%")+" "+hints[i];
                    bool reached=(double)context.Used/context.Window>=threshold;
                    markers[i].Foreground=reached?ink:muted;
                    markers[i].FontWeight=reached?FontWeights.SemiBold:FontWeights.Normal;
                }
            }
            contextTokens.Text=used<0?"暂无当前对话数据":
                string.Format("{0:N0} / {1:N0} tokens",context.Used,context.Window);
        }
        for(int i=0;i<data.Length;i++){
            if(data[i].Reset<=0)continue;
            string value=Until(DateTimeOffset.FromUnixTimeSeconds(data[i].Reset).LocalDateTime,now);
            if(countdowns[i].Text!=value)countdowns[i].Text=value;
        }
        // Measure after all labels are populated, including on the first hover.
        if(layout)AlignPopup();
    }
    void AlignPopup(){
        var target=PlacementTarget as FrameworkElement;
        if(target==null)return;
        Child.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        VerticalOffset=(target.ActualHeight-Child.DesiredSize.Height)/2;
    }
    Brush AmountColor(int remaining){
        var color=Badge.Ring(remaining,dark);
        // Keep the hue of bright ring strokes legible on a white surface.
        if(!dark){
            double factor=Math.Min(1,135.0/Math.Max(1,(int)color.G));
            color=Color.FromRgb((byte)(color.R*factor),(byte)(color.G*factor),(byte)(color.B*factor));
        }
        return new SolidColorBrush(color);
    }
    void Build(){
        body.Children.Clear();
        Array.Clear(countdowns,0,countdowns.Length);
        bool dual=shown!=null && shown.Length==2;
        string plan=shown!=null && shown.Length>0?shown[0].Plan:null;
        body.Width=dual || showContext?278:plan==null?176:224;
        var head=new Grid();
        var title=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left};
        title.Children.Add(Text("剩余额度",ink,13,true));
        if(plan!=null)title.Children.Add(Text("  ·  "+plan,muted,12,true));
        head.Children.Add(title);
        if(shown!=null){
            var status=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            var color=state>0?accent:muted;
            status.Children.Add(new Ellipse{Width=6,Height=6,Fill=color,Margin=new Thickness(0,0,6,0)});
            status.Children.Add(Text(state>0?"任务中 · 10 秒":state==0?"空闲 · 60 秒":"自动 · 30 秒",color,11.5));
            head.Children.Add(status);
        }
        body.Children.Add(head);
        if(!string.IsNullOrEmpty(error)){
            string info=error+" · 自动重试中";
            if(shown!=null)info+="\n"+(stale?"数据已过期":"上次成功读取的额度");
            body.Children.Add(new ContinuousBorder(7){Child=Text(info,warning,11.5),Background=Paint("FFF4E7","42342A"),
                Padding=new Thickness(9,6,9,6),Margin=new Thickness(0,10,0,0)});
        }
        if(shown==null){
            if(string.IsNullOrEmpty(error))body.Children.Add(Text("正在读取额度…",muted,12));
            return;
        }
        var columns=new UniformGrid{Rows=1,Columns=shown.Length,Margin=new Thickness(0,12,0,0)};
        for(int i=0;i<shown.Length;i++){
            var q=shown[i];
            var col=new StackPanel();
            col.Children.Add(Text(Badge.Label(q),muted,12));
            var amount=Text(q.Remaining+"%",stale?muted:AmountColor(q.Remaining),27,true);
            amount.FontFamily=new FontFamily("Segoe UI");
            amount.Margin=new Thickness(0,0,0,4);
            col.Children.Add(amount);
            if(q.Reset>0){
                var reset=DateTimeOffset.FromUnixTimeSeconds(q.Reset).LocalDateTime;
                col.Children.Add(Text(reset.ToString("M月d日 HH:mm")+" 重置",ink,11.5));
                countdowns[i]=Text("",muted,11.5);
                countdowns[i].Margin=new Thickness(0,3,0,0);
                col.Children.Add(countdowns[i]);
            }else col.Children.Add(Text("重置时间未知",muted,11.5));
            columns.Children.Add(new Border{Child=col,BorderBrush=line,
                BorderThickness=new Thickness(i==0?0:1,0,0,0),Padding=new Thickness(i==0?0:14,0,0,0)});
        }
        body.Children.Add(columns);
        if(showContext){
            var section=new StackPanel();
            var row=new Grid();
            row.Children.Add(Text("当前对话上下文",ink,12,true));
            contextAmount=Text("—",muted,12,true);
            contextAmount.HorizontalAlignment=HorizontalAlignment.Right;
            row.Children.Add(contextAmount);
            section.Children.Add(row);
            contextTokens=Text("暂无当前对话数据",muted,11.5);
            contextTokens.Margin=new Thickness(0,4,0,0);
            section.Children.Add(contextTokens);
            guide=new UniformGrid{Rows=1,Columns=3,Margin=new Thickness(0,8,0,0)};
            for(int i=0;i<3;i++){
                var item=new StackPanel{Orientation=Orientation.Horizontal,
                    HorizontalAlignment=i==0?HorizontalAlignment.Left:i==1?HorizontalAlignment.Center:HorizontalAlignment.Right};
                item.Children.Add(new Border{Width=3,Height=10,CornerRadius=new CornerRadius(1.5),
                    Background=Badge.MarkerBrush(i),Margin=new Thickness(0,0,5,0)});
                markers[i]=Text("",muted,11);
                item.Children.Add(markers[i]);
                guide.Children.Add(item);
            }
            section.Children.Add(guide);
            body.Children.Add(new Border{BorderBrush=line,BorderThickness=new Thickness(0,1,0,0),
                Margin=new Thickness(0,12,0,0),Padding=new Thickness(0,10,0,0),Child=section});
        }
        var footer=new StackPanel{Orientation=Orientation.Horizontal};
        footer.Children.Add(new Path{Data=Geometry.Parse("M6 0.8 A5.2 5.2 0 1 1 5.99 0.8 Z M6 3 V6 L8.2 7.2"),
            Stroke=muted,StrokeThickness=1.1,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0)});
        footer.Children.Add(Text("额度更新于 "+updated.ToString("HH:mm:ss"),muted,11.5));
        body.Children.Add(new Border{BorderBrush=line,BorderThickness=new Thickness(0,1,0,0),
            Margin=new Thickness(0,12,0,0),Padding=new Thickness(0,9,0,0),Child=footer});
    }
}
