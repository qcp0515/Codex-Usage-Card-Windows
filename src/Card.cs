using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Threading;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using D=System.Drawing;
using F=System.Windows.Forms;

sealed class Card:Window {
    public class Prefs {public bool ShowContext=true,CenterRight=false; public int Right=17,Bottom=32,Normal=100,Maximized=135;}
    readonly string config=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"layout.json");
    Prefs prefs=new Prefs();
    readonly Badge badge=new Badge();
    readonly F.NotifyIcon tray=new F.NotifyIcon();
    readonly DispatcherTimer timer=new DispatcherTimer();
    DetailPopup tip;
    readonly DispatcherTimer dismiss=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
    readonly DispatcherTimer hover=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(220)};
    IntPtr self,host,lastForeground;
    string exe;
    int pid=-1, revision, generation, failures, readyFrames;
    bool ready,checking;
    string problem="";
    DateTime nextCheck,restartUntil;
    static System.Threading.EventWaitHandle activated;
    bool busy,scanning,paused,drag;
    DateTime scan,last;
    PollPlan plan=new PollPlan();
    TurnMonitor turns;
    Quota.Session session;
    void Release(){
        if(session==null)return;
        session.Dispose();session=null;
    }
    readonly ContextReader contextReader=new ContextReader();
    ContextRoute route,placementRoute;
    bool fadingOut;
    DoubleAnimation opacityAnimation;
    void FadeCard(bool show){
        if(IsVisible && show!=fadingOut)return;
        if(!show && !IsVisible)return;
        fadingOut=!show;
        badge.IsHitTestVisible=show;
        double from=IsVisible?badge.Opacity:0;
        double target=show?1:0;
        opacityAnimation=null;
        badge.BeginAnimation(UIElement.OpacityProperty,null);
        badge.Opacity=target;
        if(!SystemParameters.ClientAreaAnimation || Math.Abs(target-from)<.001){
            if(show){if(!IsVisible)Show();}else Hide();
            return;
        }
        var animation=new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(show?145:160)){
            EasingFunction=new QuadraticEase{EasingMode=show?EasingMode.EaseOut:EasingMode.EaseInOut},
            FillBehavior=FillBehavior.Stop
        };
        opacityAnimation=animation;
        animation.Completed+=(s,e)=>{
            if(opacityAnimation!=animation)return;
            opacityAnimation=null;
            badge.BeginAnimation(UIElement.OpacityProperty,null);
            if(!show)Hide();
        };
        badge.BeginAnimation(UIElement.OpacityProperty,animation);
        if(show && !IsVisible)Show();
    }
    void SetRightPanel(bool open){
        if(rightPanelOpen==open)return;
        rightPanelOpen=open;
        if(menu!=null && menu.IsOpen)menu.Dismiss();
        Reset();
    }
    readonly SettingsPage settingsPage=new SettingsPage();
    // Separate caches: periodic reading and pre-placement validation may overlap.
    readonly ProfilePage profilePage=new ProfilePage(),placementHeader=new ProfilePage();
    bool readingContext,rightPanelOpen,panelKnown;
    int chatCount;
    int contextEpoch;
    DateTime nextContext;
    void ClearContext(){
        contextEpoch++;
        nextContext=DateTime.MinValue;
        badge.Context=null;
        badge.InvalidateVisual();
    }
    // One worker at a time. Recheck the route after reading a different or
    // growing log so a background conversation cannot win a switch race.
    async void ReadContext(bool visible){
        readingContext=true;
        int epoch=contextEpoch,client=pid;
        IntPtr window=host;
        var previous=badge.Context;
        bool show=prefs.ShowContext;
        bool side=rightPanelOpen;
        int active=chatCount;
        try{
            var value=await Task.Run(()=>{
                try{
                    // Track Chat even when the overlay is hidden or the context ring is off.
                    bool settings=settingsPage.Check(client);
                    active=settingsPage.ChatCount;
                    if(!visible)return null;
                    string id=settings?null:route.CurrentId();
                    side=!settings && (route.RightPanelOpen(id) ?? side);
                    if(side || settings)return null;
                    bool profile=profilePage.Check(window,ClientWindow.RecentInput());
                    side=profilePage.PanelOpen;
                    if(side || !show || profile)return null;
                    string path=route.PathFor(id);
                    if(path==null)return null;
                    var reading=contextReader.Read(path);
                    if(reading==previous || reading==null || route.CurrentPath()==path)return reading;
                }catch(Exception){ /* Client database may be busy or updating. */ }
                return null;
            });
            if(contextEpoch!=epoch || pid!=client || window!=host)return;
            chatCount=active;
            if(!visible)return;
            panelKnown=true;
            SetRightPanel(side);
            if(side)return;
            var old=badge.Context;
            if(old==value || (old!=null && value!=null && old.Used==value.Used && old.Window==value.Window))return;
            badge.Context=value;
            badge.InvalidateVisual();
            Details();
        }finally{readingContext=false;}
    }
    void EndTracking(){
        ClearContext();
        Release();
        if(turns!=null){turns.Dispose();turns=null;}
        plan=new PollPlan();chatCount=0;rightPanelOpen=panelKnown=false;
    }
    Native.Box bounds;
    double scale;
    bool maximized;
    int Percent {get{return Math.Max(80,Math.Min(200,maximized?prefs.Maximized:prefs.Normal));}}
    double Zoom {get{return Percent/100.0;}}
    D.Point down;
    D.Rectangle pos;
    int offsetX,offsetY;
    [STAThread] static void Main(){
        bool created;
        using(activated=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\CodexCardOpen_7813"))
        using(var mutex=new System.Threading.Mutex(true,"Local\\CodexUsageCard_7813",out created)){
            if(!created){
                // A second activation may arrive while the old window is being replaced.
                activated.Set();
                try{if(!mutex.WaitOne(1000))return;}
                catch(System.Threading.AbandonedMutexException){}
            }
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var card=new Card();app.Run();GC.KeepAlive(card);
        }
    }
    Card(){
        try{prefs=new JavaScriptSerializer().Deserialize<Prefs>(File.ReadAllText(config))??new Prefs();}catch{}
        WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=System.Windows.Media.Brushes.Transparent;
        ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;ShowActivated=false;Focusable=false;Topmost=false;
        Title="Codex Usage Card";Content=badge;
        self=new WindowInteropHelper(this).EnsureHandle();
        Native.SetWindowLong(self,-20,Native.GetWindowLong(self,-20)|0x08000080);
        tray.Icon=System.Drawing.Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName);
        tray.Text="Codex 剩余额度";tray.Visible=true;
        tray.MouseUp+=(s,e)=>{if(e.Button==F.MouseButtons.Right)OpenMenu(true);};
        badge.MouseRightButtonUp+=(s,e)=>{e.Handled=true;OpenMenu(false);};
        hover.Tick+=(s,e)=>{
            hover.Stop();
            if(tip!=null || !badge.IsMouseOver || !IsVisible || fadingOut || drag || (menu!=null && menu.IsOpen))return;
            tip=new DetailPopup(badge.Surface.R<145){PlacementTarget=this};
            tip.Child.MouseEnter+=(sender,args)=>KeepDetails();
            tip.Child.MouseLeave+=(sender,args)=>ScheduleDismiss();
            Details();
            tip.IsOpen=true;
        };
        dismiss.Tick+=(s,e)=>{
            dismiss.Stop();
            if(tip==null || badge.IsMouseOver || tip.Child.IsMouseOver)return;
            var current=tip;
            current.FadeOut(()=>{
                if(tip==current && !badge.IsMouseOver && !current.Child.IsMouseOver)CloseDetails();
            });
        };
        badge.MouseEnter+=(s,e)=>{badge.InvalidateVisual();KeepDetails();if(tip==null)hover.Start();};
        badge.MouseLeave+=(s,e)=>{badge.InvalidateVisual();hover.Stop();ScheduleDismiss();};
        badge.MouseLeftButtonDown+=(s,e)=>{
            down=F.Cursor.Position;offsetX=down.X-bounds.L-pos.X;offsetY=down.Y-bounds.T-pos.Y;
            drag=badge.CaptureMouse();CloseDetails();
        };
        badge.MouseMove+=(s,e)=>{
            if(!drag)return;
            var p=F.Cursor.Position;
            pos.X=Math.Max(12,Math.Min(bounds.R-bounds.L-pos.Width-12,p.X-bounds.L-offsetX));
            pos.Y=Math.Max(12,Math.Min(bounds.B-bounds.T-pos.Height-12,p.Y-bounds.T-offsetY));
            Place();
        };
        badge.MouseLeftButtonUp+=(s,e)=>{
            if(!drag)return;
            drag=false;badge.ReleaseMouseCapture();
            if(Math.Abs(F.Cursor.Position.X-down.X)+Math.Abs(F.Cursor.Position.Y-down.Y)<5){
                if(failures>0 && !busy)plan.Force();
                return;
            }
            int r=(int)((bounds.R-bounds.L-pos.Right)/scale),b=(int)((bounds.B-bounds.T-pos.Bottom)/scale);
            prefs.CenterRight=false;prefs.Right=r<30?17:r;prefs.Bottom=b<38?32:b;Save();Reset();
        };
        badge.LostMouseCapture+=(s,e)=>{drag=false;};
        timer.Interval=TimeSpan.FromMilliseconds(100);timer.Tick+=(s,e)=>Tick();timer.Start();
    }
    Flyout menu;
    IntPtr menuHost;
    void OpenMenu(bool fromTray){
        if(menu!=null && menu.IsOpen){menu.Dismiss();return;}
        CloseDetails();
        menuHost=Native.GetForegroundWindow();
        bool editMaximized=maximized,changed=false;
        menu=new Flyout(badge.Surface.R<145,prefs.ShowContext,paused,maximized,Percent,prefs.CenterRight,prefs.Right==17 && prefs.Bottom==32,value=>{
            if(editMaximized)prefs.Maximized=value;else prefs.Normal=value;
            changed=true;
            scan=DateTime.MinValue;
            if(ready && (badge.Data!=null || failures>0) && !suppressed && !scanning && host!=IntPtr.Zero && scale>0)CheckSpace();
        },name=>{
            switch(name){
                case "显示上下文":prefs.ShowContext=!prefs.ShowContext;ClearContext();Save();Reset();break;
                case "右侧居中":case "恢复右下角":
                    prefs.CenterRight=name=="右侧居中";
                    prefs.Right=17;prefs.Bottom=32;Save();Reset();break;
                case "立即刷新":plan.Force();break;
                case "显示卡片":case "隐藏卡片":paused=!paused;if(paused)EndTracking();Reset();break;
                case "退出卡片":Quit();break;
            }
        });
        menu.PlacementTarget=this;
        if(fromTray)menu.Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        else{
            menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Left;
            menu.HorizontalOffset=-8;
            menu.Child.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            menu.VerticalOffset=Math.Max(-pos.Y/scale,Height-menu.Child.DesiredSize.Height+14);
        }
        menu.Closed+=(s,e)=>{if(changed)Save();};
        menu.IsOpen=true;
    }
    void Save(){
        try{File.WriteAllText(config,new JavaScriptSerializer().Serialize(prefs));}
        catch{tray.ShowBalloonTip(2000,"Codex","当前目录无法保存布局",F.ToolTipIcon.Warning);}
    }
    void Reset(){
        stable=0;revision++;scan=DateTime.MinValue;CloseDetails();
        if(drag){drag=false;badge.ReleaseMouseCapture();}
        FadeCard(false);
    }
    // Separate windows share one dismissal timer. Re-entry cancels even a running fade.
    void KeepDetails(){
        dismiss.Stop();
        if(tip!=null)tip.CancelFade();
    }
    void ScheduleDismiss(){
        if(tip==null || badge.IsMouseOver || tip.Child.IsMouseOver)return;
        dismiss.Stop();
        dismiss.Start();
    }
    void CloseDetails(){
        hover.Stop();
        dismiss.Stop();
        var previous=tip;
        tip=null;
        if(previous!=null)previous.IsOpen=false;
    }
    void Details(){
        if(tip!=null)tip.Render(badge.Data,badge.Stale,problem,last,plan.Active,DateTime.Now,prefs.ShowContext,badge.Context);
    }
    async void Refresh(){
        busy=true;
        int request=generation;
        plan.Begin(DateTime.UtcNow);
        if(session==null)session=new Quota.Session();
        var current=session;
        try{
            var data=await current.ReadAsync(exe);
            if(request!=generation || current!=session)return;
            failures=0;problem="";tray.Text="Codex 剩余额度";
            int n=badge.Count;badge.Update(data);last=DateTime.Now;
            if(n!=badge.Count){
                if(menu!=null && menu.IsOpen)menu.Dismiss();
                Reset();
            }

            foreach(var q in data)if(q.Reset>0){
                var when=DateTimeOffset.FromUnixTimeSeconds(q.Reset).UtcDateTime.AddSeconds(2);
                if(when>DateTime.UtcNow)plan.ResetDue(when);
            }
        }catch(Exception error){
            if(request!=generation || current!=session)return;
            problem=Quota.Describe(error);
            failures++;
            if(failures==1 && badge.Data==null)Reset();
            int seconds=problem.Contains("频繁")?90:problem.Contains("登录")||problem.Contains("拒绝")?60:
                failures==1?6:failures==2?15:failures==3?30:60;
            plan.Failed(DateTime.UtcNow.AddSeconds(seconds));
            tray.Text="Codex · "+problem+"，"+seconds+" 秒后重试";
            UpdateStaleness();
        }
        finally{busy=false;if(!plan.KeepSession || failures>0)Release();Details();}
    }
    void UpdateStaleness(){
        if(failures==0 || badge.Stale || badge.Data==null)return;
        if((DateTime.Now-last).TotalSeconds>=90 ||
           Array.Exists(badge.Data,q=>q.Reset>0 && q.Reset<=DateTimeOffset.UtcNow.ToUnixTimeSeconds())){
            badge.Stale=true;badge.InvalidateVisual();Details();
        }
    }
    DateTime nextFind,deadline=DateTime.UtcNow.AddMinutes(3);
    void Detach(DateTime now){
        generation++;host=IntPtr.Zero;pid=-1;exe=null;
        badge.Data=null;badge.Stale=false;failures=0;problem="";
        EndTracking();nextCheck=DateTime.MinValue;
        deadline=now.AddSeconds(10);
        ready=false;readyFrames=0;Reset();
        tray.Text="Codex · 等待客户端窗口";
    }
    async void CheckInterface(IntPtr h,int width,int height,double dpi){
        checking=true;
        int current=generation;
        try{
            bool loaded=await Task.Run(()=>Native.Ready(h,width,height,dpi));
            if(current!=generation || host!=h)return;
            readyFrames=loaded?readyFrames+1:0;
            if(readyFrames>=2){
                ready=true;
                tray.Text="Codex · 正在读取额度";
            }
        }catch{readyFrames=0;}
        finally{checking=false;nextCheck=DateTime.UtcNow.AddMilliseconds(350);}
    }
    bool suppressed;
    int stable;
    void Quit(){
        CloseDetails();timer.Stop();EndTracking();tray.Visible=false;tray.Dispose();
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>Application.Current.Shutdown()));
    }
    void Tick(){
        var now=DateTime.UtcNow;
        var fg=Native.GetForegroundWindow();
        bool changedForeground=fg!=lastForeground;
        lastForeground=fg;
        if(menu!=null && menu.IsOpen && fg!=menuHost)
            menu.Dismiss();
        if(tip!=null && (Native.GetAsyncKeyState(27)&32768)!=0)CloseDetails();
        bool relaunch=activated.WaitOne(0);
        if(relaunch)restartUntil=now.AddSeconds(25);
        int owner;
        Native.GetWindowThreadProcessId(host,out owner);
        if(host==IntPtr.Zero || owner!=pid || !ClientWindow.IsWindowVisible(host)){
            if(host!=IntPtr.Zero){
                Detach(now);
            }
            if(now<restartUntil)deadline=now.AddSeconds(10);
            if(now<nextFind)return;
            nextFind=now.AddMilliseconds(550);
            bool starting;
            host=ClientWindow.Find(out pid,out exe,out starting);
            if(host==IntPtr.Zero){
                if(starting)deadline=now.AddSeconds(10);
                if(now>=deadline && !busy)Quit();
                return;
            }
            tray.Text="Codex · 等待主界面加载";
            Reset();
        }
        // Startup can leave a visible bootstrap window behind. Follow only a
        // verified main window, never an owned dialog or another application.
        if(changedForeground && fg!=IntPtr.Zero && fg!=host){
            int foregroundPid;
            Native.GetWindowThreadProcessId(fg,out foregroundPid);
            if(foregroundPid==pid && ClientWindow.IsMain(fg,pid)){
                host=fg;ready=false;readyFrames=0;Reset();
            }
        }
        if(changedForeground && fg==host){
            nextCheck=DateTime.MinValue;
            if(!IsVisible || fadingOut)Reset();
            else scan=DateTime.MinValue;
        }
        // Quota belongs to the account. Visibility only controls painting and layout checks.
        UpdateStaleness();
        if(!paused && ready){
            if(turns==null){
                string home=Environment.GetEnvironmentVariable("CODEX_HOME");
                if(string.IsNullOrWhiteSpace(home))home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
                turns=new TurnMonitor(Path.Combine(home,"sessions"));
                if(route==null){
                    route=new ContextRoute(home);
                    placementRoute=new ContextRoute(home);
                }
            }
            int count=turns.Count;
            if(count>=0)count+=chatCount;
            else if(count==-1 && chatCount>0)count=chatCount;
            if(count!=-2 && count!=plan.Active){plan.Observe(count,now);Details();}
            if(!busy && !plan.KeepSession)Release();
            if(count!=-2 && !busy && plan.Due(now,Native.IsIconic(host)))Refresh();
        }
        var h=host;
        Native.Box b;
        bool hide=paused || Native.IsIconic(h) || ClientWindow.Cloaked(h) || ClientWindow.Covered(h,fg);
        if(hide!=suppressed){
            suppressed=hide;panelKnown=false;
            contextEpoch++;nextContext=DateTime.MinValue;
            Reset();
        }
        if(!paused && ready && !readingContext && now>=nextContext){
            nextContext=now.AddMilliseconds(hide?1000:500);
            ReadContext(!hide);
        }
        if(paused || Native.IsIconic(h) || !Native.GetWindowRect(h,out b))return;
        double dpi=Native.GetDpiForWindow(h)/96.0;
        if(maximized!=Native.IsZoomed(h)||h!=host||b.L!=bounds.L||b.T!=bounds.T||b.R!=bounds.R||b.B!=bounds.B||dpi!=scale){
            if(menu!=null && menu.IsOpen && host!=IntPtr.Zero)menu.Dismiss();
            host=h;bounds=b;scale=dpi;maximized=Native.IsZoomed(h);Reset();
        }
        if(dpi<=0||drag)return;
        if(b.R-b.L<320*dpi || b.B-b.T<260*dpi){if(IsVisible)Reset();return;}
        if(!ready){
            if(!checking && now>=nextCheck)CheckInterface(h,b.R-b.L,b.B-b.T,dpi);
            return;
        }
        if(hide || !panelKnown || rightPanelOpen || (badge.Data==null && failures==0))return;
        if(IsVisible && !fadingOut)ClientWindow.Stack(self,host);
        if(!scanning && DateTime.UtcNow>=scan)CheckSpace();
    }
    int lastPlacedPercent;
    void Place(){
        lastPlacedPercent=Percent;
        badge.LayoutTransform=new System.Windows.Media.ScaleTransform(Zoom,Zoom);
        Width=badge.W*Zoom;Height=badge.H*Zoom;
        Native.SetWindowPos(self,IntPtr.Zero,bounds.L+pos.X,bounds.T+pos.Y,pos.Width,pos.Height,0x14);
        FadeCard(true);
        ClientWindow.Stack(self,host);
    }
    internal static IEnumerable<int> CenterPositions(int height,int cardHeight,double dpi){
        int middle=(height-cardHeight)/2;
        yield return middle;
        int step=Math.Max(1,(int)(12*dpi));
        // Try the nearest space first. Keep the bottom 15% free when shifting down.
        int limit=height/4;
        int down=Math.Min(limit,height*85/100-cardHeight-middle);
        for(int offset=step;offset<limit+step;offset+=step){
            yield return middle-Math.Min(limit,offset);
            if(down>offset-step)yield return middle+Math.Min(down,offset);
        }
    }
    async void CheckSpace(){
        if(rightPanelOpen || !panelKnown || placementRoute==null)return;
        scanning=true;
        int requested=Percent,startRevision=revision;
        try{
            int w=bounds.R-bounds.L,height=bounds.B-bounds.T;
            var h=host;
            int cw=(int)Math.Ceiling(badge.W*Zoom*scale),ch=0,pad=(int)(4*scale);
            var choices=new List<D.Rectangle>();
            Action<int,int> add=(right,y)=>{
                int x=w-(int)(right*scale)-cw;
                if(x>=pad && right>=8 && y>=85*scale && y+ch<=height-8*scale)
                    choices.Add(new D.Rectangle(x-pad,y-pad,cw+2*pad,ch+2*pad));
            };
            // Prefer all rings; if only the shorter card fits, keep context in the popup.
            int fullCount=0;
            for(int pass=prefs.ShowContext && badge.Data!=null?0:1;pass<2;pass++){
                ch=(int)Math.Ceiling(badge.HeightFor(pass==0)*Zoom*scale);
                if(prefs.CenterRight){
                    foreach(int y in CenterPositions(height,ch,scale))add(17,y);
                }else{
                    add(prefs.Right,height-(int)(prefs.Bottom*scale)-ch);
                    for(int b=32;b<height/scale-80;b+=36)add(17,height-(int)(b*scale)-ch);
                }
                if(pass==0)fullCount=choices.Count;
            }
            if(choices.Count==0){if(IsVisible)Reset();return;}
            var found=await Task.Run(()=>Native.Inspect(h,w,height,choices.ToArray()));
            if(startRevision!=revision || drag || suppressed || host!=h)return;
            if(requested!=Percent)return;
            if(found==null){if(IsVisible)Reset();return;}

            var next=choices[found.Item1];next.Inflate(-pad,-pad);
            bool move=!IsVisible || fadingOut || next!=pos;
            if(move){
                // Chromium may paint the panel before it commits the panel state.
                // Keep the old geometry until the panel has been checked again.
                if(IsVisible && !fadingOut && requested==lastPlacedPercent && ClientWindow.RecentInput())
                    await Task.Delay(140);
                if(startRevision!=revision || rightPanelOpen || suppressed || drag || host!=h || requested!=Percent)return;
                var reader=placementRoute;
                bool? panel=await Task.Run(()=>{
                    bool? saved=reader.RightPanelOpen(reader.CurrentId());
                    if(saved==true)return saved;
                    placementHeader.Check(h,true);
                    return placementHeader.PanelOpen ? true : saved;
                });
                if(startRevision!=revision || rightPanelOpen || suppressed || drag || host!=h || requested!=Percent)return;
                if(panel==null){stable=0;return;}
                if(panel==true){
                    contextEpoch++;
                    SetRightPanel(true);
                    return;
                }
            }
            badge.ShowContext=found.Item1<fullCount;
            stable=move?0:Math.Min(5,stable+1);
            pos=next;
            var c=found.Item2;
            var surface=System.Windows.Media.Color.FromRgb(c.R,c.G,c.B);
            if(surface!=badge.Surface){badge.Surface=surface;badge.InvalidateVisual();}
            if(move){CloseDetails();Place();}
            if(tip!=null && tip.Night!=(surface.R<145)){CloseDetails();if(badge.IsMouseOver)hover.Start();}
            Details();
        }catch{if(startRevision==revision && IsVisible)Reset();}
        finally{scanning=false;scan=requested!=Percent || startRevision!=revision ? DateTime.MinValue : DateTime.UtcNow.AddMilliseconds(!IsVisible?950:stable<3?400:ClientWindow.RecentInput()?700:1800);}
    }
}
