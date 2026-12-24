using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using Path=System.IO.Path;

namespace Tslp {
 internal partial class App {
    [DllImport("user32", SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32")] static extern IntPtr GetMessageExtraInfo();
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int v,int size);
    #if UITEST
    static readonly string home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"uitest");
    #else
    static readonly string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TslpStudio");
    #endif
    static readonly string file=Path.Combine(home,"profiles.xml");
    #if UITEST
    static readonly string previousFile=null;
    #else
    static readonly string previousFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tslp5K","settings.xml");
    #endif
    static string exe=Assembly.GetExecutingAssembly().Location;
    static void Log(Exception ex) {
        try {Directory.CreateDirectory(home);File.AppendAllText(Path.Combine(home,"error.log"),DateTime.Now+" "+ex+Environment.NewLine);}catch{}
    }
    [STAThread] public static int Main(string[] args) {
        if(args.Length==1 && args[0]=="--device") {
            try {return Device.Run();}catch(Exception ex){Log(ex);return 13;}
        }
        bool first;
        using(var mutex=new Mutex(true,"Local\\TASOLLER_Plus_Studio_2",out first)) {
            if(!first){MessageBox.Show("控制面板已经打开，请切换到原窗口。",Product.Name);return 0;}
            App a=null;
            try {
                var application=new Application();
                a=new App();a.Init();
                return application.Run(a.win);
            } catch(Exception ex) {
                Log(ex);MessageBox.Show("控制面板启动失败。"+ex.Message,Product.Name);return 1;
            } finally {if(a!=null&&a.engine!=null)a.engine.Dispose();}
        }
    }
    static void Dark(Window w) {
        w.SourceInitialized+=delegate{try{int yes=1;DwmSetWindowAttribute(new WindowInteropHelper(w).Handle,20,ref yes,4);}catch{}};
    }
    Window win;
    Engine engine;
    readonly WindowsKeyboard keyboard=new WindowsKeyboard();
    bool testing;
    Library library;
    Profile profile {get{return library.Active;}set{library.Items[library.Selected]=value;}}
    DispatcherTimer refresh,save;
    Button[] keys,idle,down,pads;
    TextBlock[] titles;
    Border[] cells=new Border[32];
    Slider threshold,bright;
    Button connect,start;
    TextBlock hint,mode,counter,dev,rate;
    bool loading,hot,dirty;
    int editing=-1,lastLit=-1,lastActive=-1,mouseMask;
    uint lastCells;
    IntPtr handle;
    string note="",saveError="";
    DateTime until;
    internal T Get<T>(string name)where T:class {return win.FindName(name) as T;}
    static SolidColorBrush ColorOf(int rgb){
        var c=new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));c.Freeze();return c;
    }
    static readonly Brush white=ColorOf(0xF1F5F9),muted=ColorOf(0xA5B2C6),cyan=ColorOf(0x67E8F9),ink=ColorOf(0x082F38),warn=ColorOf(0xFDA4AF);
    static string Label(int vk) {
        if(vk==32)return "SPACE";
        if(vk>=48&&vk<=90)return ((char)vk).ToString();
        if(vk>=37&&vk<=40)return new[]{"←","↑","→","↓"}[vk-37];
        if(vk>=186&&vk<=192)return ";=,-./\x60"[vk-186].ToString();
        if(vk>=219&&vk<=222)return "[\\]'"[vk-219].ToString();
        return "\\";
    }
    void Init() {
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))win=(Window)XamlReader.Load(s);
        Dark(win);
        Get<TextBlock>("VersionLabel").Text="v"+Product.Version;
        InputMethod.SetIsInputMethodEnabled(win,false);
        var work=SystemParameters.WorkArea;
        double scale=Math.Min(1,Math.Min((work.Width-12)/976,(work.Height-12)/748));
        win.MinWidth=Math.Min(win.MinWidth,976*scale);win.MinHeight=Math.Min(win.MinHeight,748*scale);
        win.Width*=scale;win.Height*=scale;
        string status;
        library=Library.Open(file,previousFile,out status);
        if(status!="")Notify(status);
        engine=new Engine(exe,profile,keyboard);
        connect=Get<Button>("Connect");start=Get<Button>("Start");dev=Get<TextBlock>("DeviceStatus");rate=Get<TextBlock>("Rate");
        mode=Get<TextBlock>("State");hint=Get<TextBlock>("Hint");counter=Get<TextBlock>("Counter");
        bright=Get<Slider>("Brightness");threshold=Get<Slider>("Threshold");
        save=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
        save.Tick+=delegate{Save();};
        LoadProfile();if(!File.Exists(file)){dirty=true;Save();}
        refresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        refresh.Tick+=delegate{Refresh();};
        bright.ValueChanged+=delegate{if(!loading){profile.Brightness=(int)bright.Value;Changed();}};
        threshold.ValueChanged+=delegate{if(!loading){profile.Threshold=(int)threshold.Value;Changed();}};
        start.Click+=delegate{CancelKey();if(engine.Snapshot().Armed)Stop();else if(engine.Arm()){
            hot=RegisterHotKey(handle,1805,0x4000,0x77);
            until=DateTime.MinValue;
        }Refresh();};
        connect.Click+=delegate{CancelKey();Stop();if(engine.Snapshot().Connected)engine.Disconnect();else engine.Connect();Refresh();};
        Get<Button>("KeyTest").Click+=delegate{CancelKey();KeyTest();};
        Get<Button>("Divide").Click+=delegate{CancelKey();Divide();};
        Get<Button>("Options").Click+=delegate{CancelKey();Options();};
        Get<Button>("Presets").Click+=delegate{CancelKey();Presets();};
        Get<Button>("Rename").Click+=delegate{CancelKey();EditName(library.Selected,false);};
        Get<Button>("Count").Click+=delegate{CancelKey();ChooseCount();};
        Get<Button>("Help").Click+=delegate{CancelKey();Help();};
        win.PreviewKeyDown+=OnKey;
        win.Deactivated+=delegate{CancelKey();Preview(0);};
        win.Loaded+=delegate{
            handle=new WindowInteropHelper(win).Handle;
            HwndSource.FromHwnd(handle).AddHook(Hotkey);
            ComponentDispatcher.ThreadFilterMessage+=IgnoreOwnControlKeys;
            engine.Connect();refresh.Start();Refresh();
        };
        win.Closing+=delegate{ComponentDispatcher.ThreadFilterMessage-=IgnoreOwnControlKeys;refresh.Stop();Stop();Save();engine.Dispose();};
        win.StateChanged+=delegate{refresh.Interval=TimeSpan.FromMilliseconds(win.WindowState==WindowState.Minimized?200:16);};
    }
    void IgnoreOwnControlKeys(ref MSG msg,ref bool handled) {
        // Keep our simulated space/arrows from pressing focused UI buttons.
        if(!testing && (msg.message==0x100 || msg.message==0x101 || msg.message==0x104 || msg.message==0x105) &&
            GetMessageExtraInfo()==new IntPtr(WindowsKeyboard.Signature))handled=true;
    }
    void Preview(int mask){mouseMask=mask;engine.SetPreview(mask);}
    IntPtr Hotkey(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled) {
        if(msg==0x312 && wp.ToInt32()==1805){Stop();handled=true;Notify("映射已停止，按键已释放。");}return IntPtr.Zero;
    }
    void Stop() {
        engine.Disarm();if(hot){UnregisterHotKey(handle,1805);hot=false;}
    }
    void Save() {
        save.Stop();if(!dirty)return;
        try{library.Save(file);dirty=false;saveError="";}catch{saveError="无法保存设置，请检查本地配置目录是否可写。";}
    }
    void Notify(string m){note=m;until=DateTime.Now.AddSeconds(4);}
    void Changed() {
        engine.Configure(profile);dirty=true;save.Stop();save.Start();UpdateValues();
    }
    void UpdateValues() {
        Get<TextBlock>("BrightValue").Text=profile.Brightness+"%";
        Get<TextBlock>("ThresholdValue").Text=profile.Threshold.ToString();
        var g=Get<TextBlock>("Game");
        g.Text=profile.GameOnly?(String.IsNullOrEmpty(profile.Game)?"请选择目标程序":Path.GetFileName(profile.Game)):"全局键盘  ·  无需启动游戏";
        g.ToolTip=!profile.GameOnly?"启动映射后向当前前台窗口发送按键":String.IsNullOrEmpty(profile.Game)?"请在输入设置中选择游戏程序":profile.Game;
        var layout=Get<TextBlock>("LayoutText");
        layout.Text=profile.Count>=8?String.Join("/",profile.Widths):String.Join(" / ",profile.Widths);
        layout.FontSize=profile.Count>12?12:14;
        layout.ToolTip=String.Join(" / ",profile.Widths);
        Get<TextBlock>("ProfileName").Text=profile.Name;
        Get<Button>("Rename").ToolTip=profile.Name+"  ·  点击改名";
        Get<TextBlock>("KeyCount").Text=profile.Count+"K";
        AutomationProperties.SetName(Get<Button>("Count"),"切换键数，当前 "+profile.Count+"K");
        win.Title=Product.Name+"   ·   "+profile.Name+"   "+profile.Count+"K";
    }
    void LoadProfile() {
        loading=true;editing=-1;Preview(0);
        if(keys==null || keys.Length!=profile.Count)BuildTracks();
        BuildSurface(profile.Layout);bright.Value=profile.Brightness;threshold.Value=profile.Threshold;
        for(int i=0;i<profile.Count;i++){
            KeyLabel(i);
            Swatch(idle[i],profile.Idle[i],i,false);Swatch(down[i],profile.Down[i],i,true);
        }
        loading=false;lastLit=lastActive=-1;UpdateValues();
    }
    void Swatch(Button b,int c,int i,bool pressed) {
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        row.Children.Add(new Border{Background=ColorOf(c),BorderBrush=ColorOf(0x536078),BorderThickness=new Thickness(.5),CornerRadius=new CornerRadius(5),Width=23,Height=23});
        row.Children.Add(new TextBlock{Text="#"+c.ToString("X6"),FontFamily=new FontFamily("Consolas"),FontSize=14,Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center});
        if(profile.Count>=8){
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Content=new Border{Height=24,Background=ColorOf(c),BorderBrush=ColorOf(0x536078),BorderThickness=new Thickness(.5),CornerRadius=new CornerRadius(4),Margin=new Thickness(4,0,4,0)};
        }else b.Content=row;
        string title="第 "+(i+1)+" 区"+(pressed?"按下色":"常亮色");
        AutomationProperties.SetName(b,title+" #"+c.ToString("X6"));b.ToolTip="修改"+title+"  #"+c.ToString("X6");
    }
    void KeyLabel(int i) {
        bool compact=profile.Count>=6;
        var row=new StackPanel{Orientation=compact?Orientation.Vertical:Orientation.Horizontal};
        string key=Label(profile.Keys[i]);if(compact&&key=="SPACE")key="空格";
        row.Children.Add(new TextBlock{Text=key,FontSize=compact?15:19,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
        var range=titles[i]=new TextBlock{Text=compact?profile.Layout.Range(i).Replace(" 格",""):profile.Layout.Range(i),FontFamily=win.FontFamily,FontSize=profile.Count>=12?10:12,HorizontalAlignment=HorizontalAlignment.Center,FontWeight=FontWeights.Normal,Foreground=muted,VerticalAlignment=VerticalAlignment.Center,Margin=compact?new Thickness(0,1,0,0):new Thickness(9,2,0,0)};
        row.Children.Add(range);
        keys[i].Content=row;
        AutomationProperties.SetName(keys[i],"第 "+(i+1)+" 区  "+Label(profile.Keys[i])+"  "+range.Text);
    }
    Zones displayed;
    void BuildSurface(Zones layout) {
        if(displayed!=null && displayed.SameAs(layout))return;
        displayed=layout;lastLit=lastActive=-1;
        var top=Get<Grid>("Surface");top.Children.Clear();top.ColumnDefinitions.Clear();
        for(int j=0;j<16;j++){
            top.ColumnDefinitions.Add(new ColumnDefinition());
            var n=new TextBlock{Text=(j+1).ToString("00"),FontSize=13,FontFamily=new FontFamily("Consolas"),Foreground=muted,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            Grid.SetColumn(n,j);top.Children.Add(n);
        }
        for(int z=0;z<profile.Count;z++){
            int i=z;
            var pad=pads[i]=TrackButton(top,layout.Starts[i],1,71);
            pad.Margin=new Thickness(profile.Count>8?2:5,0,profile.Count>8?2:5,0);
            Grid.SetColumnSpan(pad,layout.Counts[i]);
            pad.Background=Brushes.Transparent;pad.BorderBrush=Brushes.Transparent;pad.Padding=new Thickness(0);
            pad.HorizontalContentAlignment=HorizontalAlignment.Stretch;pad.VerticalContentAlignment=VerticalAlignment.Stretch;
            var keysGrid=new UniformGrid{Rows=2,Columns=layout.Counts[i],IsHitTestVisible=false};
            for(int row=0;row<2;row++)for(int col=layout.Starts[i];col<layout.Starts[i+1];col++) {
                var cell=cells[2*col+row]=new Border{CornerRadius=new CornerRadius(4),Margin=new Thickness(1),BorderThickness=new Thickness(2),BorderBrush=Brushes.Transparent};
                keysGrid.Children.Add(cell);
            }
            pad.Content=keysGrid;pad.ToolTip="按住试灯，不发送键盘输入";
            AutomationProperties.SetName(pad,"第 "+(i+1)+" 区试灯");
            pad.PreviewMouseLeftButtonDown+=delegate{CancelKey();Preview(1<<i);};
            pad.PreviewMouseLeftButtonUp+=delegate{Preview(0);};
            pad.LostMouseCapture+=delegate{if(mouseMask!=0)Preview(0);};
            pad.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Space)Preview(1<<i);};
            pad.PreviewKeyUp+=delegate{Preview(0);};
            pad.LostKeyboardFocus+=delegate{Preview(0);};
             }
    }
    void BuildTracks() {
        var tracks=Get<Grid>("Mappings");tracks.Children.Clear();tracks.ColumnDefinitions.Clear();
        int count=profile.Count;armedUI=null;displayed=null;
        keys=new Button[count];idle=new Button[count];down=new Button[count];pads=new Button[count];titles=new TextBlock[count];
        for(int z=0;z<count;z++) {
            tracks.ColumnDefinitions.Add(new ColumnDefinition());
            int i=z;
            var key=keys[i]=TrackButton(tracks,i,0,profile.Count>=6?51:46);key.FontSize=profile.Count>8?12:17;key.FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");key.FontWeight=FontWeights.Bold;
            key.ToolTip="点击后按一个键，Esc 取消";AutomationProperties.SetName(key,"第 "+(i+1)+" 区键位");
            key.Click+=delegate{CancelKey();editing=i;keys[i].Content=profile.Count>8?"…":"按新键";keys[i].BorderBrush=cyan;until=DateTime.MinValue;};
            idle[i]=TrackButton(tracks,i,1,44);down[i]=TrackButton(tracks,i,2,44);
            if(count>=7)foreach(var b in new[]{key,idle[i],down[i]})b.Margin=new Thickness(2,0,2,0);
            idle[i].Click+=delegate{CancelKey();Picker(i,false);};
            down[i].Click+=delegate{CancelKey();Picker(i,true);};
        }
    }
    static Button TrackButton(Grid g,int i,int row,int height) {
        var b=new Button{Height=height,Margin=new Thickness(5,0,5,0),Padding=new Thickness(2,0,2,0)};
        Grid.SetColumn(b,i);Grid.SetRow(b,row);g.Children.Add(b);return b;
    }
    void CancelKey(){
        if(editing<0)return;
        KeyLabel(editing);lastActive=-1;keys[editing].ClearValue(Control.BorderBrushProperty);
        editing=-1;
    }
    void OnKey(object sender,KeyEventArgs e) {
        if(editing<0)return;
        e.Handled=true;if(e.IsRepeat)return;
        if(e.Key==Key.Escape){CancelKey();return;}
        int vk=KeyInterop.VirtualKeyFromKey(e.Key);
        if(!Profile.Allowed(vk)||Keyboard.Modifiers!=ModifierKeys.None){Notify("请按单个字母、数字、方向键、标点键或空格。");return;}
        int other=Array.IndexOf(profile.Keys,vk);
        if(other>=0)profile.Keys[other]=profile.Keys[editing];
        profile.Keys[editing]=vk;CancelKey();LoadProfile();Changed();
        Notify(other>=0?"已交换键位，每区只使用一个键。":"已修改键位，请同步设置游戏中的按键。");
    }
    bool? armedUI;
    int lastRate=-1,lastPeak=-1,lastHits=-1;
    string lastDevice;
    void Refresh() {
        Status s=engine.Snapshot();
        if(!s.Armed && hot)Stop();
        if(armedUI!=s.Armed){
            armedUI=s.Armed;
            foreach(var k in keys)k.IsEnabled=!s.Armed;
            foreach(var name in new[]{"Options","Presets","Divide","Count","Rename"})Get<Button>(name).IsEnabled=!s.Armed;
            threshold.IsEnabled=!s.Armed;
            start.Content=s.Armed?"停止映射":"启动映射";start.Background=start.BorderBrush=s.Armed?warn:cyan;
        }
        start.IsEnabled=s.Connected;
        Get<Button>("KeyTest").IsEnabled=!s.Armed&&s.Connected;
        string status=s.Connected?"已连接  ·  WinUSB":s.Busy?"正在处理连接":"未连接";
        if(lastDevice!=status){
            lastDevice=status;dev.Text=status;
            Get<System.Windows.Shapes.Ellipse>("Dot").Fill=s.Connected?ColorOf(0x34D399):muted;
            connect.IsEnabled=!s.Busy;connect.Content=s.Connected?"断开设备":"连接设备";
        }
        if(lastRate!=s.Rate){rate.Text=s.Rate>0?s.Rate+" Hz":"";lastRate=s.Rate;rate.ToolTip="近一秒收到的 WinUSB 数据包数";}
        if(lastHits!=s.Hits||lastPeak!=s.Peak){
            counter.Text="当前压力  "+s.Peak+"      ·      触发  "+s.Hits+" 次";lastHits=s.Hits;lastPeak=s.Peak;
        }
        if(lastLit!=s.Lit || lastActive!=s.Active || lastCells!=s.Cells) {
            for(int z=0;z<profile.Count;z++){
                bool lit=(s.Lit&(1<<z))!=0;
                var brush=ColorOf(lit?profile.Down[z]:profile.Idle[z]);
                for(int j=2*displayed.Starts[z];j<2*displayed.Starts[z+1];j++) {
                    cells[j].Background=brush;
                    cells[j].BorderBrush=(s.Cells&(1u<<j))!=0?ink:Brushes.Transparent;
                }
                bool on=(s.Active&(1<<z))!=0;
                titles[z].Foreground=on?ink:muted;
                keys[z].Background=on?cyan:ColorOf(0x283242);keys[z].Foreground=on?ink:white;
            }
            lastLit=s.Lit;lastActive=s.Active;lastCells=s.Cells;
        }
        string text=s.Armed?(!profile.GameOnly?"全局映射中":s.Focused?"映射中":"等待游戏窗口"):(s.Connected?"仅试灯":"映射已停止");
        string help=s.Armed?(profile.GameOnly?"仅向前台目标程序发送按键。":"按键会发送到当前前台窗口。")+(hot?"按 F8 随时停止。":"F8 已被占用，请返回此处停止。"):
            "点击方案名改名，点击键数切换布局。按住色带试灯。";
        if(testing){text="按键自检";help="自检期间只向测试窗口发送按键。";}
        if(s.Armed&&!testing&&profile.GameOnly&&!s.Focused)help="切回游戏后生效。"+(hot?"按 F8 停止映射。":"F8 已被占用，请返回此处停止。");
        if(editing>=0){text="正在修改第 "+(editing+1)+" 区";help="按一个键完成设置，重复键位会互换。按 Esc 取消。";}
        if(until>DateTime.Now)help=note;
        if(!string.IsNullOrEmpty(saveError))help=saveError;
        if(!string.IsNullOrEmpty(s.Error))help=s.Error;
        if(mode.Text!=text){mode.Text=text;mode.Foreground=s.Armed?cyan:white;}
        if(hint.Text!=help){hint.Text=help;hint.Foreground=String.IsNullOrEmpty(s.Error)&&saveError==""?muted:warn;}
    }
 }
}
