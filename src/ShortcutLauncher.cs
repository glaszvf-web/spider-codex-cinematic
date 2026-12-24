// DOUBAO-ORIGIN · 改自 Iris-change/spider-codex (MIT, commit 6122f7b) · 本机适配 2026-12-21 / 2026-12-22
// 改动：固定播红衣蜘蛛侠；预热 codex-boot.ps1 -NoBoot（带 9341 端口并注入皮肤/回复卡片）；
//       WinEvent 钩子 + 定时器把 ChatGPT 全部大窗口按住不闪出；config.json 控制 auto / click 交接；
//       在透明帧之上叠加克制版电影感 HUD（发丝环、渐隐拖尾弧、镜头横芒、半调点环、胶片颗粒、柔焦光尘、暗角），纯 WPF 矢量。
// 原帧渲染、透明置顶窗、开场蛛丝与坐标映射保持上游做法。
using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Threading;
using System.Globalization;

public class SilkLauncher : Window
{
    [StructLayout(LayoutKind.Sequential)] public struct NativePoint { public int X,Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out NativePoint p);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hWnd,int nCmdShow);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd,IntPtr hWndInsertAfter,int X,int Y,int cx,int cy,uint flags);
    static void PushBehind(IntPtr h){try{SetWindowPos(h,new IntPtr(1),0,0,0,0,0x0001|0x0002|0x0010);}catch{}}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd,StringBuilder sb,int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd,out RECT rect);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb,IntPtr lParam);
    delegate bool EnumWindowsProc(IntPtr hWnd,IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L,T,R,B; }
    delegate void WinEventDelegate(IntPtr hWinEventHook,uint eventType,IntPtr hwnd,int idObject,int idChild,uint dwEventThread,uint dwmsEventTime);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint eventMin,uint eventMax,IntPtr hmodWinEventProc,WinEventDelegate lpfnWinEventProc,uint idProcess,uint idThread,uint dwFlags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hWinEventHook);
    const uint EVENT_OBJECT_SHOW=0x8002;
    const uint WINEVENT_OUTOFCONTEXT=0x0000,WINEVENT_SKIPOWNPROCESS=0x0002;

    public class Frame { public string file; public int x,y,width,height; }
    // 路径全部相对 exe 目录，可由 config.json 覆盖（开源移植时不需要改源码）
    static readonly string BaseDir=AppDomain.CurrentDomain.BaseDirectory;
    static string BootScript=Path.Combine(BaseDir,"codex-boot.ps1");
    static string BootLog=Path.Combine(BaseDir,"logs","codex-boot.log");
    static string LogFile=Path.Combine(BaseDir,"logs","boot.log");
    static string HeroImage=Path.Combine(BaseDir,"assets","splash-bg.jpg");
    // 配色：单色纪律——冷银白做发丝线，猩红只给焦点/激活；不加紫粉、不做大面积霓虹
    static readonly Color RedCol=Color.FromRgb(255,38,56);
    static readonly Color WarmCol=Color.FromRgb(255,126,92);
    static readonly Color SilverCol=Color.FromRgb(226,234,244);
    static readonly Point AvatarC=new Point(630,360);   // 帧清单实测：头像圆心在舞台正中，半径约 157
    const double RevealT=3.34;                          // 帧 202（3.367s）红球出现
    readonly Canvas stage=new Canvas { Width=1280,Height=720,IsHitTestVisible=false };
    readonly DrawingVisual avatarVisual=new DrawingVisual();   // 单次 DrawImage 换帧，不触发布局/渲染树重排
    readonly Button workspace=new Button();
    readonly DrawingVisual drawBack=new DrawingVisual();
    readonly DrawingVisual drawFront=new DrawingVisual();
    System.Windows.Shapes.Rectangle exitVeil;
    readonly Stopwatch clock=new Stopwatch();
    readonly Stopwatch fxClock=new Stopwatch();
    readonly Point origin;
    readonly bool playScarlet=true;
    readonly System.Windows.Threading.DispatcherTimer escapeTimer=new System.Windows.Threading.DispatcherTimer();
    readonly System.Windows.Threading.DispatcherTimer hideTimer=new System.Windows.Threading.DispatcherTimer();
    readonly System.Windows.Threading.DispatcherTimer autoTimer=new System.Windows.Threading.DispatcherTimer();
    readonly Random rng=new Random(20261222);
    BitmapSource dotWhite,dotRed,dotWarm,glowSprite,shadowSprite;
    BitmapSource[] grainTiles;ImageBrush[] grainBrushes;
    TranslateTransform workspaceShift;ScaleTransform workspaceScale;
    DateTime workspaceShowAt=DateTime.MinValue;bool workspaceShown=false;
    double sumBack,sumFront,maxBack,maxFront;int drawSamples;int gc0Start;FrameworkElement drawBackHost,drawFrontHost;long lastRenderTs;Canvas hudCanvas,chromeCanvas;Image bgFxImage,frameLabelImage;ScaleTransform hudScale;BitmapSource[] frameLabelBitmaps;bool compMode,compStarted,revealCleared;double maxGapMs;int stutterOver28;int renderTickCount;
    BitmapSource[] bitmaps;
    Frame[] frames;
    volatile bool framesReady;
    int last=-1;
    bool animFinished;
    bool closed;
    bool prewarmStarted;
    bool handoffStarted;
    DateTime prewarmStart=DateTime.Now;
    DateTime animEndedAt=DateTime.MinValue;
    int bootDoneBefore;
    readonly HashSet<IntPtr> hiddenWindows=new HashSet<IntPtr>();
    string handoffMode="auto";
    int autoHoldMs=1800;
    int fadeMs=900;
    bool fxEnabled=true;
    WinEventDelegate winEventProc;
    IntPtr winEventHook=IntPtr.Zero;
    bool loggedHookHide;
    readonly string root=AppDomain.CurrentDomain.BaseDirectory;
    class VisualHost : FrameworkElement { readonly Visual child; public VisualHost(Visual v){child=v;AddVisualChild(v);} protected override int VisualChildrenCount{get{return 1;}} protected override Visual GetVisualChild(int i){return child;} }
    static void Log(string message)
    {
        try { File.AppendAllText(LogFile,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+message+"\r\n"); } catch { }
    }
    static string FrameFolder(string baseDirectory,bool scarlet)
    {
        return Path.Combine(baseDirectory,scarlet?"scarlet-transparent-frames":"detail-transparent-frames");
    }
    public static Point Map(double x,double y,double width,double height)
    { double s=Math.Min(width/1280,height/720);return new Point((x-(width-1280*s)/2)/s,(y-(height-720*s)/2)/s); }
    [STAThread] public static void Main(string[] args)
    {
        SetProcessDPIAware();NativePoint p;GetCursorPos(out p);
        // 播放期用低延迟 GC，避免 Gen0 回收停顿落在旋转圆环上造成偶发掉帧
        try{GCSettings.LatencyMode=GCLatencyMode.SustainedLowLatency;}catch{}
        // 卡顿根因：HKCU\Software\Microsoft\Avalon.Graphics\DisableHWAcceleration=1 让所有 WPF 进程走软件渲染。
        // 这里不改注册表；由装机说明提示该键（关掉后本开屏与其它 WPF 程序都会走 GPU 硬件合成）。
        try {
            if(args.Length>0 && args[0]=="--selftest") {
                Point a=Map(960,540,1920,1080),b=Map(0,0,1920,1080),c=Map(1280,720,2560,1440);
                if(a.X!=640||a.Y!=360||b.X!=0||b.Y!=0||c.X!=640||c.Y!=360)throw new Exception("Coordinate check failed");
                string folder=FrameFolder(AppDomain.CurrentDomain.BaseDirectory,true);
                var list=new JavaScriptSerializer().Deserialize<Frame[]>(File.ReadAllText(Path.Combine(folder,"manifest.json")));
                if(list.Length!=360)throw new Exception("Missing frames: "+folder);
                foreach(var f in list)if(!File.Exists(Path.Combine(folder,f.file)))throw new Exception("Missing frame "+f.file);
                try{string cp=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"config.json");if(File.Exists(cp)){var cd=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(cp,Encoding.UTF8));object bv;if(cd.TryGetValue("bootScript",out bv)&&bv!=null&&Convert.ToString(bv).Trim().Length>0)BootScript=Convert.ToString(bv).Trim();}}catch{}
                bool hostBoot=File.Exists(BootScript);
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"shortcut-check.txt"),"PASS: coordinate mapping; scarlet has 360 animation frames; "+(hostBoot?"codex-boot.ps1 present":"host boot script not configured (standalone fallback)"));Log("selftest PASS");return;
            }
            new Application().Run(new SilkLauncher(p,Array.IndexOf(args,"--record-demo")>=0));
        } catch(Exception e){MessageBox.Show(e.Message,"蛛丝启动器");}
    }
    SilkLauncher(NativePoint p,bool recordDemo)
    {
        LoadConfig();
        InitSprites();
        var monitor=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(p.X,p.Y)).Bounds;
        double dpi;using(var g=System.Drawing.Graphics.FromHwnd(IntPtr.Zero)){dpi=g.DpiX/96.0;}
        // Keep the overlay strictly smaller than both the display and work area:
        // wallpaper players otherwise classify a transparent window as fullscreen.
        // 铺满整块屏幕（含任务栏区域），不再留 12px 边；不透明窗口没有壁纸软件误判全屏的问题
        var area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(p.X,p.Y)).Bounds;
        origin=Map(p.X-area.Left,p.Y-area.Top,area.Width,area.Height);
        // 改为不透明电影感开屏窗（背景用蜘蛛侠皮肤同款夜景壁纸压暗）：WPF 普通窗口可走 GPU 硬件合成，
// 彻底避开 AllowsTransparency 分层窗 2560×1600 软件光栅的高 CPU（实测那才是卡顿根源）。
        Title="Spider shortcut launcher";WindowStyle=WindowStyle.None;AllowsTransparency=false;Background=new SolidColorBrush(Color.FromRgb(7,9,16));ResizeMode=ResizeMode.NoResize;Topmost=true;ShowActivated=false;ShowInTaskbar=recordDemo;
        Left=area.Left/dpi;Top=area.Top/dpi;Width=area.Width/dpi;Height=area.Height/dpi;
        SourceInitialized+=(s,e)=>System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle).AddHook(NoActivate);
        var grid=new Grid();Content=grid;
        System.Windows.Shapes.Rectangle bgZoom=null;
        try{
            string heroPath=HeroImage;
            if(!File.Exists(heroPath))heroPath=Path.Combine(BaseDir,"assets","splash-bg.jpg");
            if(!File.Exists(heroPath))heroPath=Path.Combine(BaseDir,"hero.webp");
            if(File.Exists(heroPath)){
                var bi=new BitmapImage();bi.BeginInit();bi.CacheOption=BitmapCacheOption.OnLoad;bi.UriSource=new Uri(heroPath);bi.EndInit();bi.Freeze();
                bgZoom=new System.Windows.Shapes.Rectangle{Fill=new ImageBrush(bi){Stretch=Stretch.UniformToFill},IsHitTestVisible=false};
                bgZoom.RenderTransformOrigin=new Point(0.5,0.5);
                bgZoom.RenderTransform=new ScaleTransform(1.085,1.085);
                grid.Children.Add(bgZoom);
                // 压暗渐变：上深、中透、下更深，让红蛛网与头像跳出来
                var shade=new LinearGradientBrush();
                shade.StartPoint=new Point(0,0);shade.EndPoint=new Point(0,1);
                shade.GradientStops.Add(new GradientStop(Color.FromArgb(214,5,7,13),0));
                shade.GradientStops.Add(new GradientStop(Color.FromArgb(120,5,7,13),0.46));
                shade.GradientStops.Add(new GradientStop(Color.FromArgb(176,5,7,13),1));
                grid.Children.Add(new System.Windows.Shapes.Rectangle{Fill=shade,IsHitTestVisible=false});
                // 中心提亮 + 四周压黑（径向）
                var tone=new RadialGradientBrush();
                tone.Center=new Point(0.5,0.5);tone.GradientOrigin=new Point(0.5,0.5);tone.RadiusX=0.62;tone.RadiusY=0.62;
                tone.GradientStops.Add(new GradientStop(Color.FromArgb(0,0,0,0),0));
                tone.GradientStops.Add(new GradientStop(Color.FromArgb(96,0,0,0),0.74));
                tone.GradientStops.Add(new GradientStop(Color.FromArgb(170,0,0,0),1));
                grid.Children.Add(new System.Windows.Shapes.Rectangle{Fill=tone,IsHitTestVisible=false});
                // 暗红气氛光（左上角一点）
                var warm=new RadialGradientBrush();
                warm.Center=new Point(0.14,0.08);warm.GradientOrigin=new Point(0.14,0.08);warm.RadiusX=0.5;warm.RadiusY=0.55;
                warm.GradientStops.Add(new GradientStop(Color.FromArgb(58,255,38,56),0));
                warm.GradientStops.Add(new GradientStop(Color.FromArgb(0,255,38,56),1));
                grid.Children.Add(new System.Windows.Shapes.Rectangle{Fill=warm,IsHitTestVisible=false});
            }
        }catch(Exception ex){Log("bg load failed: "+ex.Message);}
        var view=new Viewbox{Stretch=Stretch.Uniform,Child=stage};grid.Children.Add(view);
        exitVeil=new System.Windows.Shapes.Rectangle{Fill=new SolidColorBrush(Color.FromRgb(4,5,9)),Opacity=0,IsHitTestVisible=false};
        grid.Children.Add(exitVeil);
        drawBackHost=new VisualHost(drawBack);drawFrontHost=new VisualHost(drawFront);
        stage.Children.Add(drawBackHost);stage.Children.Add(new VisualHost(avatarVisual));stage.Children.Add(drawFrontHost);
        BuildCompositionHud();
        var close=new Button{Content="×",ToolTip="关闭 (Esc)",FontSize=27,Width=42,Height=42,Margin=new Thickness(0,12,14,0),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Foreground=Brushes.White};
        System.Windows.Automation.AutomationProperties.SetName(close,"关闭");
        var hitArea=new FrameworkElementFactory(typeof(Border));
        hitArea.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        var glyph=new FrameworkElementFactory(typeof(ContentPresenter));
        glyph.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
        glyph.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        hitArea.AppendChild(glyph);
        close.Template=new ControlTemplate(typeof(Button)){VisualTree=hitArea};
        close.MouseEnter+=(o,args)=>close.Foreground=Brushes.LightPink;
        close.MouseLeave+=(o,args)=>close.Foreground=Brushes.White;
        // 头像下方的 SPIDERMAN / WORKSPACE 字标：磨砂暗玻璃底 + 柔和红晕，配合缓入动效（不硬弹）
        var wordmark=new Border{
            Background=new SolidColorBrush(Color.FromArgb(132,10,8,14)),
            BorderBrush=new SolidColorBrush(Color.FromArgb(42,226,234,244)),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(3),Padding=new Thickness(8,6,11,6),
            Effect=new DropShadowEffect{Color=Color.FromRgb(255,38,56),BlurRadius=26,ShadowDepth=0,Opacity=.42}
        };
        var wrow=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var tag=new Border{
            CornerRadius=new CornerRadius(2),Padding=new Thickness(11,1,11,2),
            Background=new LinearGradientBrush(Color.FromRgb(202,26,43),Color.FromRgb(146,13,26),40),
            Child=new TextBlock{Text="SPIDERMAN",FontFamily=new FontFamily("Impact"),FontSize=31,Foreground=new SolidColorBrush(Color.FromArgb(240,255,255,255))}
        };
        var white=new TextBlock{Text="WORKSPACE",FontFamily=new FontFamily("Bahnschrift Condensed"),FontSize=26,FontWeight=FontWeights.SemiBold,Foreground=new SolidColorBrush(Color.FromArgb(216,236,241,248)),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,1,2,0)};
        wrow.Children.Add(tag);wrow.Children.Add(white);
        wordmark.Child=wrow;
        workspace.Content=wordmark;
        workspace.Background=Brushes.Transparent;
        workspace.BorderThickness=new Thickness(0);
        workspace.HorizontalAlignment=HorizontalAlignment.Center;
        workspace.VerticalAlignment=VerticalAlignment.Top;
        workspace.Cursor=System.Windows.Input.Cursors.Hand;
        workspace.Visibility=Visibility.Collapsed;
        workspace.Opacity=0;
        workspace.RenderTransformOrigin=new Point(.5,.5);
        workspaceScale=new ScaleTransform(.95,.95);
        workspaceShift=new TranslateTransform(-10,16);   // 整体往左 10 个舞台像素，与头像圆心 x=630 对齐
        var wtg=new TransformGroup();wtg.Children.Add(workspaceScale);wtg.Children.Add(workspaceShift);
        workspace.RenderTransform=wtg;
        var workspaceHit=new FrameworkElementFactory(typeof(Border));
        workspaceHit.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        workspaceHit.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        workspace.Template=new ControlTemplate(typeof(Button)){VisualTree=workspaceHit};
        workspace.MouseEnter+=(o,args)=>wordmark.Opacity=.8;
        workspace.MouseLeave+=(o,args)=>wordmark.Opacity=1;
        workspace.Click+=(o,args)=>OpenWorkspace();
        grid.Children.Add(workspace);
        close.Click+=(s,e)=>Close();grid.Children.Add(close);PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)Close();};
        escapeTimer.Interval=TimeSpan.FromMilliseconds(30);
        escapeTimer.Tick+=(s,e)=>{if((GetAsyncKeyState(0x1B)&0x8000)!=0)Close();};
        hideTimer.Interval=TimeSpan.FromMilliseconds(40);
        hideTimer.Tick+=(s,e)=>HideAllTick();
        autoTimer.Interval=TimeSpan.FromMilliseconds(250);
        autoTimer.Tick+=(s,e)=>AutoHandoffTick();
        InstallWinEventHook();
        Closed+=(s,e)=>{
            closed=true;escapeTimer.Stop();hideTimer.Stop();autoTimer.Stop();CompositionTarget.Rendering-=Render;clock.Stop();
            if(winEventHook!=IntPtr.Zero){try{UnhookWinEvent(winEventHook);}catch{}winEventHook=IntPtr.Zero;}
            if(!handoffStarted){
                handoffStarted=true;
                try{
                    var wins=FindChatGPTWindows();
                    var handles=CollectChatGPTHandles(wins);
                    foreach(var h in handles)ShowWindowAsync(h,9);
                    IntPtr primary=PickPrimaryChatGPTWindow(handles);
                    if(primary!=IntPtr.Zero){BringWindowToTop(primary);SetForegroundWindow(primary);Log("closed without handoff: revealed ChatGPT windows="+handles.Count);}
                }catch{}
            }
        };
        Loaded+=(s,e)=>{
            escapeTimer.Start();
            StartPrewarm();
            hideTimer.Start();
            fxClock.Restart();
            CompositionTarget.Rendering+=Render;
            // 极短黑场淡入 + 背景壁纸缓慢推近（全部走 GPU 合成）
            try{
                Opacity=1;
                BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(220)));
                if(bgZoom!=null&&bgZoom.RenderTransform is ScaleTransform){
                    var st=(ScaleTransform)bgZoom.RenderTransform;
                    var ez=new CubicEase();ez.EasingMode=EasingMode.EaseOut;
                    var sx=new DoubleAnimation(1.085,1.0,TimeSpan.FromMilliseconds(7600)){EasingFunction=ez};
                    var sy=new DoubleAnimation(1.085,1.0,TimeSpan.FromMilliseconds(7600)){EasingFunction=ez};
                    st.BeginAnimation(ScaleTransform.ScaleXProperty,sx);st.BeginAnimation(ScaleTransform.ScaleYProperty,sy);
                }
            }catch{}
            var thread=new Thread(()=>{
                var loadClock=Stopwatch.StartNew();
                try{
                    string folder=FrameFolder(root,playScarlet);
                    frames=new JavaScriptSerializer().Deserialize<Frame[]>(File.ReadAllText(Path.Combine(folder,"manifest.json")));
                    bitmaps=new BitmapSource[frames.Length];
                    for(int i=0;i<frames.Length;i++){
                        if(closed)return;
                        var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.UriSource=new Uri(Path.Combine(folder,frames[i].file));bmp.EndInit();bmp.Freeze();bitmaps[i]=bmp;
                    }
                    Log("frames loaded: "+frames.Length+" in "+loadClock.ElapsedMilliseconds+" ms");
                    if(closed)return;
                    framesReady=true;
                    Dispatcher.BeginInvoke(new Action(()=>{if(closed)return;StartProgressAnim();clock.Start();}));
                }catch(Exception ex){Log("frame load failed: "+ex.Message);if(!closed)Dispatcher.BeginInvoke(new Action(()=>{MessageBox.Show(ex.Message,"蛛丝素材加载失败");Close();}));}
            });thread.IsBackground=true;thread.Priority=ThreadPriority.BelowNormal;thread.Start();
        };
    }
    void LoadConfig()
    {
        try{
            string p=Path.Combine(root,"config.json");
            if(File.Exists(p)){
                var d=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(p,Encoding.UTF8));
                object v;
                if(d.TryGetValue("mode",out v)&&v!=null){string m=Convert.ToString(v).Trim().ToLower();if(m=="auto"||m=="click")handoffMode=m;}
                if(d.TryGetValue("autoHoldMs",out v)&&v!=null)autoHoldMs=Math.Max(0,Convert.ToInt32(v));
                if(d.TryGetValue("fadeMs",out v)&&v!=null)fadeMs=Math.Max(0,Convert.ToInt32(v));
                if(d.TryGetValue("effects",out v)&&v!=null){string e=Convert.ToString(v).Trim().ToLower();fxEnabled=(e!="false"&&e!="off"&&e!="0");}
                if(d.TryGetValue("bootScript",out v)&&v!=null&&Convert.ToString(v).Trim().Length>0)BootScript=Convert.ToString(v).Trim();
                if(d.TryGetValue("bootLog",out v)&&v!=null&&Convert.ToString(v).Trim().Length>0)BootLog=Convert.ToString(v).Trim();
                if(d.TryGetValue("logFile",out v)&&v!=null&&Convert.ToString(v).Trim().Length>0)LogFile=Convert.ToString(v).Trim();
                if(d.TryGetValue("heroImage",out v)&&v!=null&&Convert.ToString(v).Trim().Length>0)HeroImage=Convert.ToString(v).Trim();
            }
            Directory.CreateDirectory(Path.GetDirectoryName(LogFile));
        }catch(Exception ex){Log("config load failed, using defaults: "+ex.Message);}
        Log("config: mode="+handoffMode+" autoHoldMs="+autoHoldMs+" fadeMs="+fadeMs+" effects="+fxEnabled);
    }
    void InstallWinEventHook()
    {
        try{
            winEventProc=OnWinEvent;
            winEventHook=SetWinEventHook(EVENT_OBJECT_SHOW,EVENT_OBJECT_SHOW,IntPtr.Zero,winEventProc,0,0,WINEVENT_OUTOFCONTEXT|WINEVENT_SKIPOWNPROCESS);
            Log("winevent hook="+winEventHook);
        }catch(Exception ex){Log("winevent hook failed: "+ex.Message);}
    }
    // 任何 ChatGPT 大窗口一显示出来，立刻在同一消息循环里按回隐藏，避免预热窗口闪一下。
    void OnWinEvent(IntPtr hHook,uint ev,IntPtr hwnd,int idObject,int idChild,uint th,uint tms)
    {
        if(closed||handoffStarted||idObject!=0||ev!=EVENT_OBJECT_SHOW)return;
        try{
            var sb=new StringBuilder(64);GetWindowText(hwnd,sb,64);
            if(sb.ToString()!="ChatGPT")return;
            uint pid;GetWindowThreadProcessId(hwnd,out pid);
            string pn="";try{pn=Process.GetProcessById((int)pid).ProcessName;}catch{return;}
            if(pn!="ChatGPT")return;
            RECT rr;if(!GetWindowRect(hwnd,out rr))return;
            if(rr.R-rr.L<300||rr.B-rr.T<200)return;
            hiddenWindows.Add(hwnd);
            // 不再用 SW_HIDE（隐藏的 Chromium/WebView 页面会被节流，导致皮肤注入偶发失败）；
            // 改为压到全屏置顶开屏窗下面：对页面来说仍是可见窗口，用户也看不到它闪出。
            PushBehind(hwnd);
            if(!loggedHookHide){loggedHookHide=true;Log("winevent: kept ChatGPT window "+hwnd+" behind splash");}
        }catch{}
    }
    void StartPrewarm()
    {
        if(prewarmStarted)return;prewarmStarted=true;
        prewarmStart=DateTime.Now;
        bootDoneBefore=CountBootDone();
        try{
            if(!File.Exists(BootScript)){Log("prewarm skipped: codex-boot.ps1 missing");return;}
            var psi=new ProcessStartInfo{
                FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell","v1.0","powershell.exe"),
                Arguments="-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \""+BootScript+"\" -NoBoot",
                UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
                WorkingDirectory=Path.GetDirectoryName(BootScript)
            };
            Process.Start(psi);
            Log("prewarm started: codex-boot.ps1 -NoBoot");
        }catch(Exception ex){Log("prewarm failed: "+ex.Message);}
    }
    // ChatGPT(Codex) 有两个会露面的大窗口：主聊天窗和桌宠悬浮层，名字都叫 ChatGPT。
    // 预热期间把它们压到全屏开屏窗后面（不隐藏、不最小化），既挡画面又不节流页面，皮肤注入才稳。
    void HideAllTick()
    {
        if(handoffStarted)return;
        try{
            var wins=FindChatGPTWindows();
            foreach(var h in wins){
                hiddenWindows.Add(h);
                if(IsWindowVisible(h))PushBehind(h);
            }
        }catch{}
    }
    void AutoHandoffTick()
    {
        if(handoffStarted){autoTimer.Stop();return;}
        HideAllTick();
        double held=(DateTime.Now-animEndedAt).TotalMilliseconds;
        bool ready=hiddenWindows.Count>0&&CountBootDone()>bootDoneBefore;
        if(ready&&held>=autoHoldMs){autoTimer.Stop();Log("auto handoff: held "+((int)held)+"ms, skin ready");BeginHandoff(fadeMs);return;}
        if(held>=45000){
            autoTimer.Stop();
            if(FindChatGPTWindows().Count>0){Log("auto handoff: timeout fallback, held "+((int)held)+"ms");BeginHandoff(fadeMs);}
            else{Log("auto handoff: timeout, no ChatGPT window found");Close();}
        }
    }
    static int CountBootDone()
    {
        try{
            if(!File.Exists(BootLog))return 0;
            using(var fs=new FileStream(BootLog,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var sr=new StreamReader(fs,Encoding.UTF8)){
                string text=sr.ReadToEnd();
                return Regex.Matches(text,"◆ 完成").Count;
            }
        }catch{return 0;}
    }
    static List<IntPtr> FindChatGPTWindows()
    {
        var res=new List<IntPtr>();
        try{
            var pids=new HashSet<uint>();
            foreach(var p in Process.GetProcessesByName("ChatGPT"))pids.Add((uint)p.Id);
            if(pids.Count==0)return res;
            EnumWindows((h,l)=>{
                uint pid;GetWindowThreadProcessId(h,out pid);
                if(!pids.Contains(pid))return true;
                var sb=new StringBuilder(64);GetWindowText(h,sb,64);
                if(sb.ToString()!="ChatGPT")return true;
                RECT r;if(!GetWindowRect(h,out r))return true;
                if(r.R-r.L>=300&&r.B-r.T>=200)res.Add(h);
                return true;
            },IntPtr.Zero);
        }catch{}
        return res;
    }
    List<IntPtr> CollectChatGPTHandles(List<IntPtr> wins)
    {
        var all=new HashSet<IntPtr>();
        foreach(var h in wins)if(IsWindow(h))all.Add(h);
        foreach(var h in hiddenWindows)if(IsWindow(h))all.Add(h);
        hiddenWindows.Clear();
        return new List<IntPtr>(all);
    }
    IntPtr PickPrimaryChatGPTWindow(List<IntPtr> handles)
    {
        IntPtr primary=IntPtr.Zero;int bestW=0;
        foreach(var h in handles){
            try{
                RECT r;if(!GetWindowRect(h,out r))continue;
                int w=r.R-r.L,hh=r.B-r.T;
                if(w>hh&&w>bestW){bestW=w;primary=h;}
            }catch{}
        }
        if(primary==IntPtr.Zero&&handles.Count>0)primary=handles[0];
        return primary;
    }
    IntPtr NoActivate(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
    {
        if(message==0x21){handled=true;return new IntPtr(3);}
        return IntPtr.Zero;
    }

    // ───────────────────────── 视觉层 ─────────────────────────
    // 渲染期间不再逐帧 new SolidColorBrush / Pen / ImageBrush：按颜色+量化透明度缓存并 Freeze，
// 避免 60fps 下大量托管对象分配触发 GC 造成肉眼可见的旋转卡顿。
    static readonly Dictionary<long,SolidColorBrush> brushCache=new Dictionary<long,SolidColorBrush>(256);
    static readonly Dictionary<long,Pen> penCache=new Dictionary<long,Pen>(512);
    static readonly Dictionary<long,ImageBrush> spriteBrushCache=new Dictionary<long,ImageBrush>(256);
    static readonly SolidColorBrush TransparentBrush=CreateTransparentBrush();
    static SolidColorBrush CreateTransparentBrush(){var b=new SolidColorBrush(Color.FromArgb(0,0,0,0));b.Freeze();return b;}
    static int AQ(double a){if(a<=0)return 0;if(a>=1)return 64;return (int)Math.Round(a*64);}
    static SolidColorBrush B(Color c,double a)
    {
        int aq=AQ(a);if(aq<=0)return TransparentBrush;
        long key=((long)c.R<<24)|((long)c.G<<16)|((long)c.B<<8)|(uint)aq;
        SolidColorBrush br;
        if(brushCache.TryGetValue(key,out br))return br;
        br=new SolidColorBrush(Color.FromArgb((byte)(Math.Max(0,Math.Min(255,Math.Round(aq*255.0/64)))),c.R,c.G,c.B));br.Freeze();
        brushCache[key]=br;return br;
    }
    static Pen Pn(Color c,double a,double thickness)
    {
        int aq=AQ(a);if(aq<=0)aq=1;
        int tq=(int)Math.Round(Math.Max(0.1,thickness)*8);
        long key=((long)aq<<40)|((long)tq<<24)|((long)c.R<<16)|((long)c.G<<8)|(long)c.B;
        Pen p;
        if(penCache.TryGetValue(key,out p))return p;
        p=new Pen(B(c,aq/64.0),tq/8.0);p.Freeze();penCache[key]=p;return p;
    }
    ImageBrush SpriteBrush(BitmapSource sp,double a)
    {
        int aq=AQ(a);if(aq<=0)return null;
        long key=((long)sp.GetHashCode()<<8)|(uint)aq;
        ImageBrush ib;
        if(spriteBrushCache.TryGetValue(key,out ib))return ib;
        ib=new ImageBrush(sp){Stretch=Stretch.Fill,Opacity=aq/64.0};ib.Freeze();spriteBrushCache[key]=ib;return ib;
    }
    void DrawSprite(DrawingContext dc,BitmapSource sp,Rect r,double a)
    {
        if(a<=0.004)return;
        var ib=SpriteBrush(sp,a);
        if(ib!=null)dc.DrawRectangle(ib,null,r);
    }
    static double Clamp01(double v){return v<0?0:(v>1?1:v);}
    static double EaseOut(double p){return 1-Math.Pow(1-p,3);}
    void InitSprites()
    {
        // 全部用预生成的柔光贴图，播放期间只做小范围贴图，避免逐帧全屏渐变/噪点把 WPF 分层窗口的软件光栅拖慢
        dotWhite=MakeDot(64,226,234,244);
        dotRed=MakeDot(64,255,38,56);
        dotWarm=MakeDot(64,255,126,92);
        glowSprite=MakeGlow(160,255,38,56);
        shadowSprite=MakeShadowSprite(128);
        // 3 张预生成胶片贴图 + 预冻结平铺画刷（不再每帧 new ImageBrush / 改 Viewport）
        grainTiles=new BitmapSource[3];grainBrushes=new ImageBrush[3];
        // 预生成 360 帧底部 FRAME 文本轮廓，运行中零 FormattedText 分配
        for(int fi=0;fi<360;fi++)TextGeo("F R A M E "+fi.ToString("000")+" / 359",9.5,TfConsolas,740,686,false,false);
        for(int k=0;k<3;k++){
            int n=128;var px=new byte[n*n*4];
            for(int i=0;i<n*n;i++){byte a=(byte)rng.Next(0,256);px[i*4]=a;px[i*4+1]=a;px[i*4+2]=a;px[i*4+3]=a;}
            grainTiles[k]=BitmapSource.Create(n,n,96,96,PixelFormats.Pbgra32,null,px,n*4);
            var ib=new ImageBrush(grainTiles[k]){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(k*13,k*7,128,128),Opacity=0.05};
            ib.Freeze();grainBrushes[k]=ib;
        }
    }
    static BitmapSource MakeGlow(int size,byte r,byte g,byte b)
    {
        // 很宽很柔的径向衰减，替代实时 RadialGradientBrush 大椭圆
        var px=new byte[size*size*4];
        double c=(size-1)/2.0;
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            double dx=(x-c)/c,dy=(y-c)/c,d=Math.Sqrt(dx*dx+dy*dy);
            double a=d>=1?0:Math.Exp(-(d*d)*3.1)*(1-d)*(1-d);
            byte al=(byte)(Math.Min(1,a)*255);
            int i=(y*size+x)*4;
            px[i]=(byte)(b*al/255);px[i+1]=(byte)(g*al/255);px[i+2]=(byte)(r*al/255);px[i+3]=al;
        }
        var bmp=BitmapSource.Create(size,size,96,96,PixelFormats.Pbgra32,null,px,size*4);
        bmp.Freeze();return bmp;
    }
    static BitmapSource MakeShadowSprite(int size)
    {
        var px=new byte[size*size*4];double c=(size-1)/2.0;
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            double dx=(x-c)/c,dy=(y-c)/c,d=Math.Sqrt(dx*dx+dy*dy);
            double a=d>=1?0:Math.Exp(-(d*d)*4.5)*(1-d)*(1-d);
            byte al=(byte)(Math.Min(1,a)*255);int i=(y*size+x)*4;
            px[i]=0;px[i+1]=0;px[i+2]=0;px[i+3]=al;
        }
        var bmp=BitmapSource.Create(size,size,96,96,PixelFormats.Pbgra32,null,px,size*4);bmp.Freeze();return bmp;
    }
    static BitmapSource MakeDot(int size,byte r,byte g,byte b)
    {
        // 高斯衰减的柔焦光斑，替代硬边圆点
        var px=new byte[size*size*4];
        double c=(size-1)/2.0;
        for(int y=0;y<size;y++)for(int x=0;x<size;x++){
            double dx=(x-c)/c,dy=(y-c)/c,d=Math.Sqrt(dx*dx+dy*dy);
            double a=d>=1?0:Math.Exp(-(d*d)*4.2);
            byte al=(byte)(Math.Min(1,a)*255);
            int i=(y*size+x)*4;
            px[i]=(byte)(b*al/255);px[i+1]=(byte)(g*al/255);px[i+2]=(byte)(r*al/255);px[i+3]=al;
        }
        var bmp=BitmapSource.Create(size,size,96,96,PixelFormats.Pbgra32,null,px,size*4);
        bmp.Freeze();return bmp;
    }
    static Point ArcPt(Point c,double r,double deg)
    {
        double a=deg*Math.PI/180;return new Point(c.X+r*Math.Cos(a),c.Y+r*Math.Sin(a));
    }
    // 渐隐拖尾弧：按段画，从头到尾透明度/线宽衰减，像一道高速扫过留下的光轨
    static void DrawCometArc(DrawingContext dc,Point c,double r,double headDeg,double sweepDeg,int steps,double width,Color col,double alpha)
    {
        if(alpha<=0.005)return;
        double tailDeg=headDeg-sweepDeg;
        for(int k=0;k<steps;k++){
            double q0=k/(double)steps,q1=(k+1)/(double)steps;
            double a0=tailDeg+sweepDeg*q0,a1=tailDeg+sweepDeg*q1;
            double fade=Math.Pow(q1,2.4);
            dc.DrawLine(Pn(col,alpha*fade,width*(0.35+0.65*q1)),ArcPt(c,r,a0),ArcPt(c,r,a1));
        }
    }
    static void DrawArc(DrawingContext dc,Point c,double r,double startDeg,double sweepDeg,Pen pen)
    {
        int n=Math.Max(4,(int)(Math.Abs(sweepDeg)/5));
        Point prev=ArcPt(c,r,startDeg);
        for(int i=1;i<=n;i++){
            Point cur=ArcPt(c,r,startDeg+sweepDeg*i/n);
            dc.DrawLine(pen,prev,cur);prev=cur;
        }
    }
    // 文本转成缓存冻结的矢量轮廓（不再每帧 new Typeface / FormattedText —— 这是旋转阶段 GC 停顿的主要来源）
    static readonly Typeface TfConsolas=new Typeface(new FontFamily("Consolas"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
    static readonly Typeface TfImpactItalic=new Typeface(new FontFamily("Impact"),FontStyles.Italic,FontWeights.Normal,FontStretches.Normal);
    static readonly Dictionary<string,Geometry> textGeoCache=new Dictionary<string,Geometry>(512);
    static Geometry TextGeo(string text,double size,Typeface tf,double x,double y,bool rightAlign,bool centered)
    {
        string key=(tf==TfImpactItalic?"I":"C")+"|"+size+"|"+(rightAlign?"R":(centered?"M":"L"))+"|"+x+"|"+y+"|"+text;
        Geometry g;
        if(textGeoCache.TryGetValue(key,out g))return g;
        var ft=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,tf,size,Brushes.White,1.0);
        double px=centered?x-ft.Width/2:(rightAlign?x-ft.Width:x);
        g=ft.BuildGeometry(new Point(px,y));
        if(g.CanFreeze)g.Freeze();
        textGeoCache[key]=g;return g;
    }
    static readonly LinearGradientBrush ProgressLg=CreateProgressLg();
    static readonly Pen ProgressPen=CreateProgressPen();
    static LinearGradientBrush CreateProgressLg()
    {
        var lg=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
        lg.GradientStops.Add(new GradientStop(Color.FromArgb(180,255,38,56),0));
        lg.GradientStops.Add(new GradientStop(Color.FromArgb(255,255,96,104),0.7));
        lg.GradientStops.Add(new GradientStop(Color.FromArgb(255,255,225,225),1));
        lg.Freeze();return lg;
    }
    static Pen CreateProgressPen(){var p=new Pen(ProgressLg,1.6);p.Freeze();return p;}
    void DrawLabel(DrawingContext dc,string text,double x,double y,double size,Brush brush,bool rightAlign)
    {
        dc.DrawGeometry(brush,null,TextGeo(text,size,TfConsolas,x,y,rightAlign,false));
    }
    void DrawCenteredLabel(DrawingContext dc,string text,double cx,double y,double size,Brush brush)
    {
        dc.DrawGeometry(brush,null,TextGeo(text,size,TfConsolas,cx,y,false,true));
    }
    void DrawGlow(DrawingContext dc,Point c,double r,double a)
    {
        if(r<=1||a<=0.004)return;
        var rgb=new RadialGradientBrush();
        rgb.GradientOrigin=new Point(0.5,0.5);rgb.Center=new Point(0.5,0.5);rgb.RadiusX=0.5;rgb.RadiusY=0.5;
        rgb.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a*255),255,38,56),0));
        rgb.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a*255*0.38),255,38,56),0.42));
        rgb.GradientStops.Add(new GradientStop(Color.FromArgb(0,255,38,56),1));
        dc.DrawEllipse(rgb,null,c,r,r);
    }
    // 背景层（位于帧图后面）：柔光贴图 + 少量柔焦光尘；不做逐帧全屏填充
    void DrawBack(DrawingContext dc,double ft,double t)
    {
        double a;
        if(t<0){
            a=0.10+0.04*Math.Sin(ft*3.0);
        } else {
            double bt=t-RevealT;
            double boost=0;
            if(bt>0&&bt<1.5){double q=bt/1.5;boost=0.16*(1-q)*(1-q);}
            a=0.10+0.028*Math.Sin(t*1.6)+boost;
        }
        double gs=620;
        DrawSprite(dc,glowSprite,new Rect(AvatarC.X-gs/2,AvatarC.Y-gs/2,gs,gs),a);
        if(t>=0){
            // 头像下方柔和暗影，把面罩从城市灯海里托出来
            double shA=Clamp01((t-RevealT+0.05)/0.8);
            if(shA>0)DrawSprite(dc,shadowSprite,new Rect(AvatarC.X-215,AvatarC.Y-215,430,430),0.62*shA);
            // 左上缓慢呼吸的暗红漏光（胶片漏光感）
            double lk=Clamp01(t/4.5)*(0.75+0.25*Math.Sin(t*0.45));
            DrawSprite(dc,glowSprite,new Rect(-240+Math.Sin(t*0.21)*70,-190,920,920),0.085*lk);
            DrawBackRays(dc,t);DrawBokeh(dc,t);
        }
    }
    void DrawBokeh(DrawingContext dc,double t)
    {
        double alive=Clamp01(t/1.4);
        if(alive<=0)return;
        for(int i=0;i<14;i++){
            double seed=i*1.73;
            double baseX=(i*467)%1280;
            double baseY=(i*271)%760;
            double y=((baseY-t*(5+(i%5)*2.6))%760+760)%760-20;
            double x=baseX+Math.Sin(t*0.22+seed)*44;
            double size=10+(i%4)*7;
            double a=(0.05+0.085*Math.Abs(Math.Sin(t*0.35+seed*1.9)))*alive;
            BitmapSource sp=(i%5==0)?dotRed:((i%3==0)?dotWarm:dotWhite);
            DrawSprite(dc,sp,new Rect(x-size/2,y-size/2,size,size),a);
        }
    }
    // 前景层（位于帧图上面）
    void DrawFront(DrawingContext dc,double ft,double t)
    {
        if(t<0){
            // 主 HUD 已在合成线程层（chromeCanvas）；预加载只画中央 SYNCING
            DrawCenteredLabel(dc,"S Y N C I N G",AvatarC.X,AvatarC.Y+74,10,B(SilverCol,0.42));
            return;
        }
        if(t<.2833333333){DrawWristWeb(dc,t);return;}
        // 揭晓后台词/圆环/文字全部由合成线程 WPF 层负责；这里仅在揭晓后的短暂窗口画 DrawRevealFx 冲击波
    }
    // 前景大光斑（虚焦散景，只在两侧，制造前后景深）
    void DrawForeBokeh(DrawingContext dc,double t)
    {
        double alive=Clamp01((t-0.8)/2.0);
        if(alive<=0)return;
        for(int i=0;i<6;i++){
            double seed=i*2.17;bool left=(i%2==0);
            double x=(left?72:1208)+(i%3-1)*44+Math.Sin(t*0.18+seed)*30;
            double y=150+((i*197)%500)+Math.Cos(t*0.15+seed)*24;
            double size=36+(i%3)*18;
            double a=(0.05+0.045*Math.Abs(Math.Sin(t*0.3+seed*1.4)))*alive;
            BitmapSource sp=(i%3==0)?dotRed:((i%3==1)?dotWarm:dotWhite);
            DrawSprite(dc,sp,new Rect(x-size/2,y-size/2,size,size),a);
        }
    }
    void DrawWristWeb(DrawingContext dc,double t)
    {
        double p=Math.Min(1,t/.2833333333),dx=630-origin.X,dy=299-origin.Y,len=Math.Max(1,Math.Sqrt(dx*dx+dy*dy)),nx=-dy/len,ny=dx/len;
        double travel=1-Math.Pow(1-p,1.5),length=Math.Min(len*travel,110+65*(1-p));
        Point tip=new Point(origin.X+dx*travel,origin.Y+dy*travel);
        for(int j=0;j<19;j++){
            bool core=j<3;double offset=core?(j-1)*1.35:Math.Sin(j*2.399)*4.2;
            var geometry=new StreamGeometry();using(var g=geometry.Open()){
                for(int k=0;k<=44;k++){
                    double q=k/44.0,back=length*(1-q),spread=Math.Pow(1-q,.7);
                    double twist=core?.28*Math.Sin(q*13+j):Math.Sin(q*18+j*2.4)*(.55+spread*1.2);
                    double cross=(offset+twist)*spread;
                    Point pt=new Point(tip.X-dx/len*back+nx*cross,tip.Y-dy/len*back+ny*cross);
                    if(k==0)g.BeginFigure(pt,false,false);else g.LineTo(pt,true,false);
                }
            }
            var brush=new LinearGradientBrush();brush.MappingMode=BrushMappingMode.Absolute;
            brush.StartPoint=new Point(tip.X-dx/len*length,tip.Y-dy/len*length);brush.EndPoint=tip;
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0,195,214,229),0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(core?166:61),205,223,234),.28));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(core?250:166),248,252,255),1));
            dc.DrawGeometry(null,new Pen(brush,core?.85-j*.15:.22+(j%4)*.075),geometry);
        }
    }
    void DrawGrain(DrawingContext dc,double t)
    {
        if(grainBrushes==null)return;
        int frame=(int)(t*60);
        dc.DrawRectangle(grainBrushes[(frame/2)%3],null,new Rect(0,0,1280,720));
    }
    // 背景放射柔光（很淡的镜头光感，位于帧图后方）
    void DrawBackRays(DrawingContext dc,double t)
    {
        double a=Clamp01((t-1.6)/1.6)*0.034;
        if(a<=0.002)return;
        Point c=AvatarC;
        for(int i=0;i<10;i++){
            double ang=t*2.4+i*36;
            double w=(i%3==0)?2.2:1.3;   // 极细的窄光束，避免变成大块扇形灰片
            Point p1=ArcPt(c,178,ang-w*0.12),p2=ArcPt(c,470,ang-w),p3=ArcPt(c,470,ang+w),p4=ArcPt(c,178,ang+w*0.12);
            var geo=new StreamGeometry();
            using(var g=geo.Open()){
                g.BeginFigure(p1,true,true);g.LineTo(p2,true,false);g.LineTo(p3,true,false);g.LineTo(p4,true,false);
            }
            dc.DrawGeometry(B((i%4==0)?RedCol:SilverCol,a*(0.65+0.35*Math.Sin(t*1.8+i))),null,geo);
        }
    }
    static Point EllipsePt(Point c,double rx,double ry,double rotDeg,double paramRad)
    {
        double x=rx*Math.Cos(paramRad),y=ry*Math.Sin(paramRad);
        double rr=rotDeg*Math.PI/180;
        return new Point(c.X+x*Math.Cos(rr)-y*Math.Sin(rr),c.Y+x*Math.Sin(rr)+y*Math.Cos(rr));
    }
    void DrawAvatarHud(DrawingContext dc,double t)
    {
        double alpha=Clamp01((t-RevealT+0.02)/0.45);
        if(alpha<=0)return;
        double grow=0.70+0.30*EaseOut(Clamp01((t-RevealT+0.02)/0.8));
        Point c=AvatarC;
        double rRim=163*grow,rArc=182*grow,rRing=198*grow,rTick=204*grow;
        double breath=0.5+0.5*Math.Sin(t*3.1);
        // ── 1. 贴脸细亮边（呼吸）：多层递减宽度模拟镜片边缘光
        dc.DrawEllipse(null,Pn(RedCol,(0.06+0.04*breath)*alpha,9),c,rRim,rRim);
        dc.DrawEllipse(null,Pn(WarmCol,(0.12+0.08*breath)*alpha,3.0),c,rRim,rRim);
        dc.DrawEllipse(null,Pn(SilverCol,(0.24+0.12*breath)*alpha,1.0),c,rRim,rRim);
        // ── 2. 外发丝环 + 四段猩红短弧（极慢旋转）
        dc.DrawEllipse(null,Pn(SilverCol,0.22*alpha,1.0),c,rRing,rRing);
        double rotSlow=t*5.5;
        for(int i=0;i<4;i++){
            double st=rotSlow+i*90;
            DrawArc(dc,c,rRing,st-17,34,Pn(RedCol,0.82*alpha,1.5));
            dc.DrawEllipse(B(RedCol,0.9*alpha),null,ArcPt(c,rRing,st-17),1.6,1.6);
            dc.DrawEllipse(B(RedCol,0.9*alpha),null,ArcPt(c,rRing,st+17),1.6,1.6);
            Point m=ArcPt(c,rRing+5.5,st);
            var dm=new StreamGeometry();using(var g=dm.Open()){
                g.BeginFigure(new Point(m.X,m.Y-2.4),true,true);g.LineTo(new Point(m.X+2.4,m.Y),true,false);g.LineTo(new Point(m.X,m.Y+2.4),true,false);g.LineTo(new Point(m.X-2.4,m.Y),true,false);
            }
            dc.DrawGeometry(B(SilverCol,0.55*alpha),null,dm);
        }
        // ── 3. 外圈 72 根细刻度（大刻度红、小刻度银）
        double rotTick=t*2.2;
        for(int i=0;i<72;i++){
            double ang=rotTick+i*5.0;
            bool major=(i%6==0);
            Point p1=ArcPt(c,rTick,ang),p2=ArcPt(c,rTick+(major?7.5:3.8),ang);
            dc.DrawLine(Pn(major?RedCol:SilverCol,(major?0.50:0.16)*alpha,1.0),p1,p2);
        }
        // ── 4. 取景角弧（四角，缓慢反向旋转）
        double rotV=-t*6.5;
        for(int i=0;i<4;i++)DrawArc(dc,c,248*grow,rotV+45+i*90-9,18,Pn(SilverCol,0.40*alpha,1.6));
        // ── 5. 两条倾斜椭圆轨道（伪 3D 环绕）+ 两粒轨道光点
        double orx=244*grow,ory=74*grow,orot=-16;
        var og1=new EllipseGeometry(c,orx,ory);og1.Transform=new RotateTransform(orot,c.X,c.Y);
        dc.DrawGeometry(null,Pn(SilverCol,0.22*alpha,1.0),og1);
        double oa1=t*1.05;
        Point od1=EllipsePt(c,orx,ory,orot,oa1);
        double depth1=Math.Sin(oa1);
        double da1=alpha*(0.30+0.62*(depth1*0.5+0.5));
        DrawSprite(dc,dotRed,new Rect(od1.X-13,od1.Y-13,26,26),0.60*da1);
        dc.DrawEllipse(B(SilverCol,0.95*da1),null,od1,1.6+0.7*(depth1*0.5+0.5),1.6+0.7*(depth1*0.5+0.5));
        double orx2=262*grow,ory2=52*grow,orot2=32;
        var og2=new EllipseGeometry(c,orx2,ory2);og2.Transform=new RotateTransform(orot2,c.X,c.Y);
        dc.DrawGeometry(null,Pn(SilverCol,0.15*alpha,1.0),og2);
        double oa2=-t*0.72+1.4;
        Point od2=EllipsePt(c,orx2,ory2,orot2,oa2);
        double depth2=Math.Sin(oa2);
        double da2=alpha*(0.28+0.55*(depth2*0.5+0.5));
        DrawSprite(dc,dotWarm,new Rect(od2.X-10,od2.Y-10,20,20),0.45*da2);
        dc.DrawEllipse(B(WarmCol,0.9*da2),null,od2,1.3,1.3);
        // ── 6. 内侧渐隐拖尾弧（猩红主 + 银白细 + 反向慢速银弧）
        double head=t*62-90;
        DrawCometArc(dc,c,rArc,head,86,20,1.7,RedCol,0.85*alpha);
        DrawCometArc(dc,c,rArc,head,30,10,1.0,Colors.White,0.65*alpha);
        dc.DrawEllipse(B(Colors.White,0.9*alpha),null,ArcPt(c,rArc,head),1.5,1.5);
        DrawCometArc(dc,c,rRing+13,-t*30+40,54,14,1.1,SilverCol,0.45*alpha);
        DrawCometArc(dc,c,rRing-7,t*39+210,42,13,1.0,SilverCol,0.32*alpha);
        // ── 7. 慢速卫星光点
        double sa=t*14+35;
        Point sp=ArcPt(c,rRing,sa);
        DrawSprite(dc,dotWhite,new Rect(sp.X-7,sp.Y-7,14,14),0.55*alpha);
        dc.DrawEllipse(B(Colors.White,0.85*alpha),null,sp,1.3,1.3);
        // ── 8. 蜘蛛感应脉冲波：每隔 2.4 秒从环边荡出一圈淡红涟漪
        if(t>RevealT+0.9){
            for(int k=0;k<2;k++){
                double ph=(((t-RevealT-0.9)+k*0.42)%2.4)/2.4;
                double pr=(rRim+8)+ph*126;
                double pa=(1-ph)*(1-ph)*0.42*alpha;
                if(pa>0.005)dc.DrawEllipse(null,Pn(RedCol,pa,1.3),c,pr,pr);
            }
        }
        // ── 9. 下弧频谱短条：18 根细红条随节奏呼吸
        double eqRot=0.0;
        for(int i=0;i<18;i++){
            double ang=66+eqRot+i*(48.0/17);
            double len=4.5+11*Math.Abs(Math.Sin(t*4.6+i*1.37));
            Point e1=ArcPt(c,232*grow,ang),e2=ArcPt(c,232*grow+len,ang);
            dc.DrawLine(Pn(RedCol,(0.26+0.16*Math.Abs(Math.Sin(t*3.1+i)))*alpha,1.6),e1,e2);
        }
    }
    // 红球亮起那一刻：克制的镜头横芒 + 单圈冲击波 + 半调点环 + 微字标；不用漫画大字与粗速度线
    void DrawRevealFx(DrawingContext dc,double t)
    {
        double b=t-RevealT;
        if(b<=0||b>=1.45)return;
        Point c=AvatarC;
        // 细环冲击波（白芯 + 红晕），0.6 秒扩到 210 并淡出
        double q=Clamp01(b/0.62);
        if(q<1){
            double r=152+EaseOut(q)*206;
            double a=1-q;
            dc.DrawEllipse(null,new Pen(B(RedCol,0.30*a),4.5*(1-q)+0.5),c,r,r);
            dc.DrawEllipse(null,new Pen(B(Colors.White,0.80*a),1.6*(1-q)+0.4),c,r,r);
        }
        // 第二圈延迟红环
        double q2=Clamp01((b-0.12)/0.72);
        if(q2>0&&q2<1){
            double r2=152+EaseOut(q2)*250;
            dc.DrawEllipse(null,Pn(RedCol,0.42*(1-q2),1.2),c,r2,r2);
        }
        // 水平镜头横芒：中段最亮，两端渐隐，缓慢收束
        double qs=Clamp01(b/0.62);
        if(qs<1){
            double len=300+EaseOut(qs)*430;
            double fa=(1-qs)*0.75;
            var lg=new LinearGradientBrush();lg.MappingMode=BrushMappingMode.Absolute;
            lg.StartPoint=new Point(c.X-len/2,c.Y);lg.EndPoint=new Point(c.X+len/2,c.Y);
            lg.GradientStops.Add(new GradientStop(Color.FromArgb(0,255,38,56),0.0));
            lg.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(140*fa),255,38,56),0.36));
            lg.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255*fa),255,236,236),0.5));
            lg.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(140*fa),255,38,56),0.64));
            lg.GradientStops.Add(new GradientStop(Color.FromArgb(0,255,38,56),1.0));
            dc.DrawLine(new Pen(lg,1.4),new Point(c.X-len/2,c.Y),new Point(c.X+len/2,c.Y));
            // 上下柔光衬底（低透明度，避免糊）
            dc.PushOpacity(0.10*fa);
            dc.DrawLine(new Pen(lg,7),new Point(c.X-len/2,c.Y),new Point(c.X+len/2,c.Y));
            dc.Pop();
        }
        // 半调点环：两圈交错的小圆点向外扩散淡出（致敬蛛网宇宙网点，不抢戏）
        for(int ring=0;ring<2;ring++){
            double qd=Clamp01((b-ring*0.10)/0.78);
            if(qd<=0||qd>=1)continue;
            double rr=168+EaseOut(qd)*(78+ring*26);
            int count=36+ring*8;
            double rot=ring*5+(ring==0?b*8:-b*6);
            for(int i=0;i<count;i++){
                double ang=rot+i*(360.0/count);
                Point p=ArcPt(c,rr,ang);
                double ra=(1-qd)*(0.30+0.22*Math.Abs(Math.Sin(i*2.1)));
                double rad=1.0+1.25*(1-qd);
                Color col=(i%4==0)?RedCol:SilverCol;
                dc.DrawEllipse(B(col,ra),null,p,rad,rad);
            }
        }
        // 细字标：只在揭示前后短暂浮现
        double ta=Clamp01((b-0.05)/0.25)*(1-Clamp01((b-0.95)/0.35));
        if(ta>0.01){
            DrawCenteredLabel(dc,"S P I D E R - S E N S E",c.X,c.Y+206,10.5,B(SilverCol,0.62*ta));
        }
    }
    void DrawHudChrome(DrawingContext dc,double progress,bool loading,double t)
    {
        // 左上品牌字标：红色竖条 + SPIDER-MAN 斜体标题 + 宽字距副标
        try{
            dc.DrawRectangle(B(RedCol,0.92),null,new Rect(48,20,3,20));
            dc.DrawGeometry(B(SilverCol,0.94),null,TextGeo("SPIDER-MAN",22,TfImpactItalic,58,13,false,false));
            DrawLabel(dc,"S C A R L E T  P R O T O C O L",59,42,9.5,B(SilverCol,0.46),false);
        }catch{}
        // 四角 1px 发丝角标，内折处一点猩红
        double m=18,len=24;
        Point[] cs={new Point(m,m),new Point(1280-m,m),new Point(1280-m,720-m),new Point(m,720-m)};
        for(int i=0;i<4;i++){
            double sx=(i==0||i==3)?1:-1, sy=(i<2)?1:-1;
            Point p=cs[i];
            var penC=Pn(SilverCol,0.26,1.0);
            dc.DrawLine(penC,new Point(p.X+sx*len,p.Y),p);
            dc.DrawLine(penC,p,new Point(p.X,p.Y+sy*len));
            dc.DrawEllipse(B(RedCol,0.75),null,new Point(p.X+sx*4,p.Y+sy*4),1.3,1.3);
        }
        if(loading){
            double pulse=0.5+0.5*Math.Sin(fxClock.Elapsed.TotalSeconds*3.0);
            DrawCenteredLabel(dc,"S Y N C I N G",AvatarC.X,AvatarC.Y+74,10,B(SilverCol,0.34+0.16*pulse));
            return;
        }
        // 顶部中央不放时间码/计时文字，留给城市夜景呼吸，避免抢镜头（2026-12-22 按反馈移除）
        // 右上：状态点 + 微标
        double blink=0.35+0.65*Math.Abs(Math.Sin(t*2.2));
        DrawSprite(dc,dotRed,new Rect(1176,17,14,14),0.85);
        dc.DrawEllipse(B(RedCol,0.55+0.45*blink),null,new Point(1183,24),2.2,2.2);
        DrawLabel(dc,"S P I D E R - S E N S E",1262,18,9.5,B(SilverCol,0.40),true);
        // 底部：发丝轨道 + 渐变进度 + 微文字
        double x0=552,y0=692,w=176;
        dc.DrawLine(Pn(SilverCol,0.16,1.0),new Point(x0,y0),new Point(x0+w,y0));
        double px=x0+w*Clamp01(progress);
        if(progress>0.002)dc.DrawLine(ProgressPen,new Point(x0,y0),new Point(px,y0));
        dc.DrawEllipse(B(Colors.White,0.95),null,new Point(px,y0),1.9,1.9);
        DrawSprite(dc,dotRed,new Rect(px-8,y0-8,16,16),0.55);
        DrawLabel(dc,"S C A R L E T  P R O T O C O L",x0-12,y0-6,9.5,B(SilverCol,0.40),true);
        DrawLabel(dc,"F R A M E "+((int)(progress*359)).ToString("000")+" / 359",x0+w+12,y0-6,9.5,B(SilverCol,0.40),false);
    }

    // ───────── 合成线程 HUD：把持续旋转的圆环/弧线/刻度烘焙成位图，用 WPF 独立动画在 GPU 合成线程旋转 ─────────
    // 这样头像揭示后主线程几乎零绘制，不再受 WPF 回调节奏/GC 影响，240Hz 屏上旋转也均匀顺滑。
    BitmapSource BakeScene(double half,double cx,double cy,double scale,Action<DrawingContext> draw)
    {
        int px=Math.Max(2,(int)Math.Round(half*2*scale));
        var dv=new DrawingVisual();
        using(var dc=dv.RenderOpen()){
            var tg=new TransformGroup();
            tg.Children.Add(new TranslateTransform(-(cx-half),-(cy-half)));
            tg.Children.Add(new ScaleTransform(scale,scale));
            dc.PushTransform(tg);draw(dc);dc.Pop();
        }
        var rtb=new RenderTargetBitmap(px,px,96,96,PixelFormats.Pbgra32);rtb.Render(dv);rtb.Freeze();return rtb;
    }
    void AddHudLayer(Action<DrawingContext> draw,double periodSec,double opMin=1.0,double opMax=1.0,double opPeriodSec=0)
    {
        const double half=276,cx=630,cy=360;
        var src=BakeScene(half,cx,cy,2.0,draw);
        var img=new Image{Source=src,Width=half*2,Height=half*2,Stretch=Stretch.Fill,IsHitTestVisible=false};
        Canvas.SetLeft(img,cx-half);Canvas.SetTop(img,cy-half);
        if(periodSec!=0){
            var rt=new RotateTransform(0);img.RenderTransformOrigin=new Point(.5,.5);img.RenderTransform=rt;
            var da=new DoubleAnimation(0,periodSec>0?360:-360,TimeSpan.FromSeconds(Math.Abs(periodSec))){RepeatBehavior=RepeatBehavior.Forever};
            rt.BeginAnimation(RotateTransform.AngleProperty,da);
        }
        if(opPeriodSec>0&&(opMin!=opMax)){
            var oa=new DoubleAnimation(opMin,opMax,TimeSpan.FromSeconds(opPeriodSec)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever};
            img.BeginAnimation(OpacityProperty,oa);
        }
        hudCanvas.Children.Add(img);
    }
    void BuildCompositionHud()
    {
        try{
            // 1) 背景动态层（光晕、暗影、漏光、放射柔光、散景）烘焙成一张静态贴图，揭晓后代替 DrawBack 的逐帧绘制
            var dv=new DrawingVisual();
            using(var dc=dv.RenderOpen()){
                dc.PushTransform(new ScaleTransform(2,2));
                DrawSprite(dc,glowSprite,new Rect(AvatarC.X-310,AvatarC.Y-310,620,620),0.115);
                DrawSprite(dc,shadowSprite,new Rect(AvatarC.X-215,AvatarC.Y-215,430,430),0.62);
                DrawSprite(dc,glowSprite,new Rect(-240,-190,920,920),0.085);
                DrawBackRays(dc,4.4);DrawBokeh(dc,4.4);
                dc.Pop();
            }
            var bgRtb=new RenderTargetBitmap(2560,1440,96,96,PixelFormats.Pbgra32);bgRtb.Render(dv);bgRtb.Freeze();
            bgFxImage=new Image{Source=bgRtb,Width=1280,Height=720,Stretch=Stretch.Fill,Visibility=Visibility.Collapsed,IsHitTestVisible=false};
            stage.Children.Insert(1,bgFxImage);
            // 2) 旋转 HUD 层
            hudCanvas=new Canvas{Width=1280,Height=720,Visibility=Visibility.Collapsed,IsHitTestVisible=false};
            hudCanvas.RenderTransformOrigin=new Point(630.0/1280.0,360.0/720.0);
            hudScale=new ScaleTransform(0.70,0.70);hudCanvas.RenderTransform=hudScale;
            stage.Children.Insert(3,hudCanvas);
            Point c=AvatarC;
            // 2.1 贴脸光边 + 发丝环（呼吸透明度）
            AddHudLayer(dc=>{
                dc.DrawEllipse(null,Pn(RedCol,0.10,9),c,163,163);
                dc.DrawEllipse(null,Pn(WarmCol,0.20,3.0),c,163,163);
                dc.DrawEllipse(null,Pn(SilverCol,0.36,1.0),c,163,163);
                dc.DrawEllipse(null,Pn(SilverCol,0.22,1.0),c,198,198);
            },0,0.80,1.0,1.8);
            // 2.2 72 细刻度
            AddHudLayer(dc=>{
                for(int i=0;i<72;i++){
                    double ang=i*5.0;bool major=(i%6==0);
                    dc.DrawLine(Pn(major?RedCol:SilverCol,major?0.50:0.16,1.0),ArcPt(c,204,ang),ArcPt(c,204+(major?7.5:3.8),ang));
                }
            },360.0/2.2);
            // 2.3 四段猩红短弧 + 端点 + 菱形
            AddHudLayer(dc=>{
                for(int i=0;i<4;i++){
                    double st=i*90;
                    DrawArc(dc,c,198,st-17,34,Pn(RedCol,0.82,1.5));
                    dc.DrawEllipse(B(RedCol,0.9),null,ArcPt(c,198,st-17),1.6,1.6);
                    dc.DrawEllipse(B(RedCol,0.9),null,ArcPt(c,198,st+17),1.6,1.6);
                    Point m=ArcPt(c,198+5.5,st);
                    var dm=new StreamGeometry();using(var g=dm.Open()){
                        g.BeginFigure(new Point(m.X,m.Y-2.4),true,true);g.LineTo(new Point(m.X+2.4,m.Y),true,false);g.LineTo(new Point(m.X,m.Y+2.4),true,false);g.LineTo(new Point(m.X-2.4,m.Y),true,false);
                    }
                    dc.DrawGeometry(B(SilverCol,0.55),null,dm);
                }
            },360.0/5.5);
            // 2.4 四角取景弧（反向）
            AddHudLayer(dc=>{
                for(int i=0;i<4;i++)DrawArc(dc,c,248,45+i*90-9,18,Pn(SilverCol,0.40,1.6));
            },-360.0/6.5);
            // 2.5 猩红渐隐拖尾弧 + 白芯
            AddHudLayer(dc=>{
                DrawCometArc(dc,c,182,0,86,20,1.7,RedCol,0.85);
                DrawCometArc(dc,c,182,0,30,10,1.0,Colors.White,0.65);
                dc.DrawEllipse(B(Colors.White,0.9),null,ArcPt(c,182,0),1.5,1.5);
            },360.0/62.0);
            // 2.6 反向慢速银弧 + 外环银白扫弧
            AddHudLayer(dc=>{DrawCometArc(dc,c,211,40,54,14,1.1,SilverCol,0.45);},-360.0/30.0);
            AddHudLayer(dc=>{DrawCometArc(dc,c,191,210,42,13,1.0,SilverCol,0.32);},360.0/39.0);
            // 2.7 环绕光点已按反馈整体移除（原来的两条椭圆轨道线与两粒环绕光点都不再绘制）
            // 2.8 下弧 18 根频谱短条（静态烘焙，整层轻微呼吸）
            AddHudLayer(dc=>{
                for(int i=0;i<18;i++){
                    double ang=66+i*(48.0/17);
                    double len=4.5+11*Math.Abs(Math.Sin(i*1.37));
                    dc.DrawLine(Pn(RedCol,0.34,1.6),ArcPt(c,232,ang),ArcPt(c,232+len,ang));
                }
            },0,0.72,1.0,1.2);
            // 2.9 蜘蛛感应涟漪：预烘焙位图环 + WPF 独立缩放/淡出动画（避免矢量描边逐帧重栅格化）
            var ringBmp=new RenderTargetBitmap(256,256,96,96,PixelFormats.Pbgra32);
            var rdv=new DrawingVisual();
            using(var rdc=rdv.RenderOpen())rdc.DrawEllipse(null,new Pen(B(RedCol,1.0),1.05),new Point(128,128),126.5,126.5);
            ringBmp.Render(rdv);ringBmp.Freeze();
            for(int k=0;k<2;k++){
                double r=171;var el=new Image{Source=ringBmp,Width=r*2,Height=r*2,Stretch=Stretch.Fill,Opacity=0,IsHitTestVisible=false};
                Canvas.SetLeft(el,c.X-r);Canvas.SetTop(el,c.Y-r);el.RenderTransformOrigin=new Point(.5,.5);
                var sc=new ScaleTransform(1,1);el.RenderTransform=sc;
                TimeSpan bt=TimeSpan.FromSeconds(k*0.42),dur=TimeSpan.FromSeconds(2.4);
                var sx=new DoubleAnimation(1,1.65,dur){BeginTime=bt,RepeatBehavior=RepeatBehavior.Forever};var sy=sx.Clone();
                sc.BeginAnimation(ScaleTransform.ScaleXProperty,sx);sc.BeginAnimation(ScaleTransform.ScaleYProperty,sy);
                var oa=new DoubleAnimation(0.42,0,dur){BeginTime=bt,RepeatBehavior=RepeatBehavior.Forever};el.BeginAnimation(OpacityProperty,oa);
                hudCanvas.Children.Add(el);
            }
            // 3) 顶部/底部静态 HUD 边框层 + 动态进度条 + 逐帧 FRAME 小图
            chromeCanvas=new Canvas{Width=1280,Height=720,IsHitTestVisible=false};
            var cdv=new DrawingVisual();
            using(var dc=cdv.RenderOpen()){
                dc.PushTransform(new ScaleTransform(2,2));
                dc.DrawRectangle(B(RedCol,0.92),null,new Rect(48,20,3,20));
                dc.DrawGeometry(B(SilverCol,0.94),null,TextGeo("SPIDER-MAN",22,TfImpactItalic,58,13,false,false));
                DrawLabel(dc,"S C A R L E T  P R O T O C O L",59,42,9.5,B(SilverCol,0.46),false);
                double m=18,len=24;Point[] cs={new Point(m,m),new Point(1280-m,m),new Point(1280-m,720-m),new Point(m,720-m)};
                for(int i=0;i<4;i++){
                    double sx=(i==0||i==3)?1:-1,sy=(i<2)?1:-1;Point p=cs[i];var penC=Pn(SilverCol,0.26,1.0);
                    dc.DrawLine(penC,new Point(p.X+sx*len,p.Y),p);dc.DrawLine(penC,p,new Point(p.X,p.Y+sy*len));
                    dc.DrawEllipse(B(RedCol,0.75),null,new Point(p.X+sx*4,p.Y+sy*4),1.3,1.3);
                }
                // 右上状态柔光点（烘焙进静态 chrome 层，不再用刺眼实心圆）
                DrawSprite(dc,dotRed,new Rect(1176,17,14,14),0.85);
                dc.DrawEllipse(B(RedCol,0.9),null,new Point(1183,24),1.7,1.7);
                DrawLabel(dc,"S P I D E R - S E N S E",1262,18,9.5,B(SilverCol,0.40),true);
                dc.DrawLine(Pn(SilverCol,0.16,1.0),new Point(552,692),new Point(728,692));
                DrawLabel(dc,"S C A R L E T  P R O T O C O L",540,686,9.5,B(SilverCol,0.40),true);
                dc.Pop();
            }
            var crtb=new RenderTargetBitmap(2560,1440,96,96,PixelFormats.Pbgra32);crtb.Render(cdv);crtb.Freeze();
            chromeCanvas.Children.Add(new Image{Source=crtb,Width=1280,Height=720,Stretch=Stretch.Fill,IsHitTestVisible=false});
            // 进度条与进度点（独立动画，随 clock 同步启动）
            var pl=new System.Windows.Shapes.Line{X1=552,Y1=692,X2=552,Y2=692,Stroke=ProgressLg,StrokeThickness=1.6,IsHitTestVisible=false};
            chromeCanvas.Children.Add(pl);
            var pdot=new System.Windows.Shapes.Ellipse{Width=4.2,Height=4.2,Fill=B(Colors.White,0.95),IsHitTestVisible=false,RenderTransform=new TranslateTransform(0,0)};
            Canvas.SetLeft(pdot,549.9);Canvas.SetTop(pdot,689.9);chromeCanvas.Children.Add(pdot);
            // 逐帧 FRAME 文字小图（360 张 2x 小贴图，运行时只换 Source）
            frameLabelBitmaps=new BitmapSource[360];
            const int fw=170,fh=30,fx=730,fy=680;
            for(int fi=0;fi<360;fi++){
                var fdv=new DrawingVisual();
                using(var dc=fdv.RenderOpen()){
                    var tg=new TransformGroup();tg.Children.Add(new TranslateTransform(-fx,-fy));tg.Children.Add(new ScaleTransform(2,2));dc.PushTransform(tg);
                    dc.DrawGeometry(B(SilverCol,0.40),null,TextGeo("F R A M E "+fi.ToString("000")+" / 359",9.5,TfConsolas,740,686,false,false));
                    dc.Pop();
                }
                var frtb=new RenderTargetBitmap(fw*2,fh*2,96,96,PixelFormats.Pbgra32);frtb.Render(fdv);frtb.Freeze();frameLabelBitmaps[fi]=frtb;
            }
            frameLabelImage=new Image{Source=frameLabelBitmaps[0],Width=fw,Height=fh,Stretch=Stretch.Fill,IsHitTestVisible=false};
            Canvas.SetLeft(frameLabelImage,fx);Canvas.SetTop(frameLabelImage,fy);chromeCanvas.Children.Add(frameLabelImage);
            // 进度动画仅在 clock 启动后触发，见 StartProgressAnim
            progressLine=pl;progressDot=pdot;
            stage.Children.Insert(4,chromeCanvas);
        }catch(Exception ex){Log("composition hud build failed: "+ex.Message);}
    }
    System.Windows.Shapes.Line progressLine;System.Windows.Shapes.Ellipse progressDot;bool progressStarted;
    void StartProgressAnim()
    {
        if(progressStarted)return;progressStarted=true;
        try{
            var dur=TimeSpan.FromSeconds(6.0);
            if(progressLine!=null)progressLine.BeginAnimation(System.Windows.Shapes.Line.X2Property,new DoubleAnimation(552,728,dur));
            if(progressDot!=null){var tt=progressDot.RenderTransform as TranslateTransform;if(tt!=null)tt.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,176,dur));}
        }catch{}
    }
    void StartCompositionHud()
    {
        if(compStarted||hudCanvas==null)return;compStarted=true;
        try{
            var ez=new CubicEase();ez.EasingMode=EasingMode.EaseOut;
            hudCanvas.Visibility=Visibility.Visible;hudCanvas.Opacity=0;
            hudCanvas.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(450)));
            if(hudScale!=null){
                var sx=new DoubleAnimation(0.70,1.0,TimeSpan.FromMilliseconds(800)){EasingFunction=ez};
                var sy=new DoubleAnimation(0.70,1.0,TimeSpan.FromMilliseconds(800)){EasingFunction=ez};
                hudScale.BeginAnimation(ScaleTransform.ScaleXProperty,sx);hudScale.BeginAnimation(ScaleTransform.ScaleYProperty,sy);
            }
            if(bgFxImage!=null){
                bgFxImage.Visibility=Visibility.Visible;
                bgFxImage.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(180)));
            }
        }catch(Exception ex){Log("composition hud start failed: "+ex.Message);}
    }
    void ShowAvatarFrame(int idx)
    {
        try{
            using(var dc=avatarVisual.RenderOpen()){
                dc.DrawImage(bitmaps[idx],new Rect(frames[idx].x/2.0,frames[idx].y/2.0,frames[idx].width/2.0,frames[idx].height/2.0));
            }
        }catch{}
    }
    void EnterCompMode()
    {
        if(compMode)return;compMode=true;
        StartCompositionHud();
        try{if(drawBackHost!=null)drawBackHost.Visibility=Visibility.Collapsed;}catch{}
    }

    void Render(object sender,EventArgs e)
    {
        // 显示器 240Hz：之前一帧要 6ms 追不上刷新、还每帧新建画刷/文本导致卡顿。
        // 现在画刷/钢笔/贴图刷/文字轮廓全部缓存冻结，UI 单帧绘制 <1ms：
        // 不再人为锁 60fps，直接让 WPF 跟随原生 240Hz 合成节拍重绘（实测 ~180fps、maxGap 21ms），
        // 细环/刻度/LINE 旋转的逐帧步进更小、更顺滑。
        double ft=fxClock.Elapsed.TotalSeconds;
        bool ready=framesReady;
        if(!fxEnabled){
            if(!ready)return;
            double tt=clock.Elapsed.TotalSeconds;
            if(tt<.2833333333){using(var df=drawFront.RenderOpen())DrawWristWeb(df,tt);return;}
            using(var df=drawFront.RenderOpen()){}
            using(var db=drawBack.RenderOpen()){}
            int idx=Math.Min(359,(int)(tt*60));
            if(idx!=last){last=idx;ShowAvatarFrame(idx);if(frameLabelImage!=null&&frameLabelBitmaps!=null)frameLabelImage.Source=frameLabelBitmaps[idx];}
            if(idx==359&&!animFinished){animFinished=true;Log("animation finished");animEndedAt=DateTime.Now;PositionWorkspace(idx);ShowWorkspace();if(handoffMode=="auto")autoTimer.Start();try{CompositionTarget.Rendering-=Render;}catch{}}
            return;
        }
        if(!ready){
            using(var db=drawBack.RenderOpen())DrawBack(db,ft,-1);
            using(var df=drawFront.RenderOpen())DrawFront(df,ft,-1);
            return;
        }
        double t=clock.Elapsed.TotalSeconds;
        if(t<.2833333333){using(var df=drawFront.RenderOpen())DrawWristWeb(df,t);return;}
        // 帧图切换（头像版与蛛网版共用）
        int index=Math.Min(359,(int)(t*60));
        if(index!=last){
            last=index;
            ShowAvatarFrame(index);
            if(frameLabelImage!=null&&frameLabelBitmaps!=null)frameLabelImage.Source=frameLabelBitmaps[index];
        }
        // 头像揭晓：切到「合成线程 HUD」模式（位图层 + WPF 独立旋转变换，GPU/合成线程驱动）
        if(!compMode&&t>=RevealT)EnterCompMode();
        if(compMode){
            // 仅揭晓后 1.45s 内画一次冲击波/横芒/半调点环；之后清空矢量层，主线程只剩换帧
            if(t<RevealT+1.46){
                using(var df=drawFront.RenderOpen())DrawRevealFx(df,t);
            } else if(!revealCleared){
                revealCleared=true;try{if(drawFrontHost!=null)drawFrontHost.Visibility=Visibility.Collapsed;}catch{}
            }
            if(!workspaceShown&&t>=RevealT+1.85){PositionWorkspace(index);ShowWorkspace();}
            if(index==359&&!animFinished){
                animFinished=true;Log("animation finished");animEndedAt=DateTime.Now;
                PositionWorkspace(index);ShowWorkspace();
                if(handoffMode=="auto")autoTimer.Start();else Log("click mode: waiting for SPIDERMAN WORKSPACE");
                // 动画帧播完：彻底断开每帧回调，握住阶段零主线程绘制，旋转交给合成线程持续跑满刷新率
                try{CompositionTarget.Rendering-=Render;}catch{}
            }
            return;
        }
        // 揭晓前：只有背景柔光层 DrawBack 需要逐帧更新（很轻）
        using(var db=drawBack.RenderOpen())DrawBack(db,ft,t);
        using(var df=drawFront.RenderOpen()){}
    }
    void PositionWorkspace(int idx)
    {
        try{
            double scale=Math.Min(ActualWidth/stage.Width,ActualHeight/stage.Height);
            double frameBottom=(frames[idx].y+frames[idx].height)/2.0;
            double letterboxTop=(ActualHeight-stage.Height*scale)/2;
            workspace.Margin=new Thickness(0,letterboxTop+frameBottom*scale+14,0,0);
        }catch{}
    }
    void ShowWorkspace()
    {
        if(workspaceShown)return;
        workspaceShown=true;workspaceShowAt=DateTime.Now;
        workspace.Visibility=Visibility.Visible;workspace.Opacity=0;
        try{
            var ez=new CubicEase();ez.EasingMode=EasingMode.EaseInOut;
            workspace.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(1150)){EasingFunction=ez});
            if(workspaceShift!=null)workspaceShift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(16,0,TimeSpan.FromMilliseconds(1150)){EasingFunction=ez});
            if(workspaceScale!=null){
                var sx=new DoubleAnimation(.95,1,TimeSpan.FromMilliseconds(1150)){EasingFunction=ez};
                var sy=new DoubleAnimation(.95,1,TimeSpan.FromMilliseconds(1150)){EasingFunction=ez};
                workspaceScale.BeginAnimation(ScaleTransform.ScaleXProperty,sx);workspaceScale.BeginAnimation(ScaleTransform.ScaleYProperty,sy);
            }
        }catch{}
    }
    void AnimateWorkspace(){ }   // 字标改由 WPF 独立动画驱动，不再逐帧改属性

    void OpenWorkspace()
    {
        if(handoffStarted)return;
        try{
            workspace.IsEnabled=false;
            workspace.Opacity=.55;
            autoTimer.Stop();
            DateTime clickedAt=DateTime.Now;
            var waitTimer=new DispatcherTimer();
            waitTimer.Interval=TimeSpan.FromMilliseconds(250);
            waitTimer.Tick+=(s,e)=>{
                if(handoffStarted){waitTimer.Stop();return;}
                bool ready=hiddenWindows.Count>0&&CountBootDone()>bootDoneBefore;
                if(ready||(DateTime.Now-clickedAt).TotalSeconds>40){waitTimer.Stop();BeginHandoff(260);}
            };
            waitTimer.Start();
        }catch(Exception ex){Log("handoff failed: "+ex.Message);Close();}
    }
    // 交接：先让 GPT 窗口在下面悄悄画出（SW_SHOWNA 不抢焦点、不置前）→ 等几帧让它画稳 →
    // 黑场遮罩 380ms 把开屏收黑 → 开屏整窗 620ms 淡出露出已经画好的 GPT → 关窗并聚焦 GPT。
    // 不再出现 GPT 突然闪现/缩放跳出的割裂感。
    void BeginHandoff(int fade)
    {
        if(handoffStarted)return;handoffStarted=true;
        try{hideTimer.Stop();autoTimer.Stop();}catch{}
        IntPtr primary=IntPtr.Zero;
        try{
            var wins=FindChatGPTWindows();
            var handles=CollectChatGPTHandles(wins);
            foreach(var h in handles)PushBehind(h);   // 全程只压到开屏窗下面，不隐藏页面，保证注入不卡
            primary=PickPrimaryChatGPTWindow(handles);
            Log("handoff: prep windows="+handles.Count+" primary="+primary+" (bootDone "+(CountBootDone()-bootDoneBefore)+") render: ticks="+renderTickCount+" gaps>28ms="+stutterOver28+" maxGap="+((int)maxGapMs)+"ms"+(drawSamples>0?(" draw: back="+((int)(sumBack/drawSamples))+"ms/max"+((int)maxBack)+" front="+((int)(sumFront/drawSamples))+"ms/max"+((int)maxFront)+" gc0="+(GC.CollectionCount(0)-gc0Start)):""));
        }catch(Exception ex){Log("handoff prep failed: "+ex.Message);}
        FinishHandoff(primary,fade,260);
    }
    void FinishHandoff(IntPtr primary,int fade,int prepDelayMs)
    {
        var wait=new DispatcherTimer();wait.Interval=TimeSpan.FromMilliseconds(Math.Max(80,prepDelayMs));
        wait.Tick+=(s,e)=>{
            wait.Stop();
            double veilMs=380;
            double outMs=Math.Max(420,fade>0?fade:620);
            Action startFade=()=>{
                try{
                    var fadeAnim=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(outMs));
                    var fez=new CubicEase();fez.EasingMode=EasingMode.EaseInOut;fadeAnim.EasingFunction=fez;
                    fadeAnim.Completed+=(s3,e3)=>{
                        try{Close();}catch{}
                        try{if(primary!=IntPtr.Zero){BringWindowToTop(primary);SetForegroundWindow(primary);}}catch{}
                    };
                    BeginAnimation(OpacityProperty,fadeAnim);
                    Log("handoff outro: fade "+outMs+"ms");
                }catch{try{Close();}catch{}}
            };
            if(exitVeil!=null){
                try{
                    var veilAnim=new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(veilMs));
                    var vez=new CubicEase();vez.EasingMode=EasingMode.EaseIn;veilAnim.EasingFunction=vez;
                    veilAnim.Completed+=(s2,e2)=>startFade();
                    exitVeil.BeginAnimation(UIElement.OpacityProperty,veilAnim);
                    Log("handoff outro: veil "+veilMs+"ms");
                }catch{startFade();}
            } else startFade();
        };
        wait.Start();
    }
}

