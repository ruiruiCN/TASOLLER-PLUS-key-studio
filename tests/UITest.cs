using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Collections.Generic;
using System.Threading;

namespace Tslp {
 internal class UIEntry {
    [STAThread] public static int Main(string[] args) {
        if(args.Length>0)return Device.Run();
        try{return App.ValidateUI();}catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
 }
 internal partial class App {
    static void Capture(Window w,string fileName) {
        w.UpdateLayout();
        FrameworkElement v=(FrameworkElement)w.Content;
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(v.ActualWidth),(int)Math.Ceiling(v.ActualHeight),96,96,PixelFormats.Pbgra32);
        var d=new DrawingVisual();
        using(var ctx=d.RenderOpen()){
            var rect=new Rect(0,0,v.ActualWidth,v.ActualHeight);
            ctx.DrawRectangle(w.Background,null,rect);ctx.DrawRectangle(new VisualBrush(v),null,rect);
        }
        bmp.Render(d);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(fileName+".png"))encoder.Save(f);
    }
    static Window Popup(App a){return Application.Current.Windows.OfType<Window>().Single(x=>x!=a.win);}
    static Button ActionNamed(Window window,string label) {return FindAll<Button>(window).First(x=>(x.Content as string)==label || AutomationProperties.GetName(x)==label);}
    static void Press(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    static IEnumerable<T> FindAll<T>(DependencyObject p) where T:DependencyObject {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(p);i++){
            var c=VisualTreeHelper.GetChild(p,i);if(c is T)yield return (T)c;
            foreach(var x in FindAll<T>(c))yield return x;
        }
    }
    static void CheckOk(bool pass,string test){if(!pass)throw new Exception(test);Console.WriteLine("PASS "+test);}
    static void Later(int ms,Action body) {
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
        timer.Tick+=delegate{timer.Stop();body();};timer.Start();
    }
    public static int ValidateUI(){
        var application=new Application();var a=new App();
        int result=1;
        application.DispatcherUnhandledException+=delegate(object s,DispatcherUnhandledExceptionEventArgs e){
            Console.WriteLine(e.Exception);e.Handled=true;if(a.engine!=null)a.engine.Dispose();application.Shutdown(1);};
        if(File.Exists(file))File.Delete(file);
        a.Init();a.win.ShowActivated=false;
        a.win.Loaded+=delegate{Later(1700,delegate{
            Console.WriteLine("device: "+a.dev.Text+" rate: "+a.rate.Text+" status: "+a.hint.Text);
            CheckOk(a.engine.Snapshot().Connected,"device connection");
            Capture(a.win,"window");
            Later(240,delegate{
                var dialog=application.Windows.OfType<Window>().Single(x=>x!=a.win);
                Capture(dialog,"partition");
                var boxes=FindAll<TextBox>(dialog).ToArray();
                var ok=FindAll<Button>(dialog).First(x=>(x.Content as string)=="应用分区");
                boxes[0].Text="1";CheckOk(!ok.IsEnabled,"reject invalid total");
                boxes[2].Text="6";CheckOk(ok.IsEnabled,"valid custom total");
                Press(FindAll<Button>(dialog).First(x=>Convert.ToString(x.ToolTip)=="第 1 条分界线向右移动一格"));
                CheckOk(boxes[0].Text=="2"&&boxes[1].Text=="2","step buttons");
                Press(ok);
            });
            Press(a.Get<Button>("Divide"));
            CheckOk(String.Join(",",a.profile.Widths)=="2,2,6,3,3"&&Grid.GetColumnSpan(a.pads[2])==6,"custom layout applied");
            a.Refresh();Capture(a.win,"custom");
            Later(250,delegate{
                var dialog=application.Windows.OfType<Window>().Single(x=>x!=a.win);
                Press(FindAll<Button>(dialog).First(x=>(x.Content as string)=="恢复均分"));
                dialog.Close();
            });
            Press(a.Get<Button>("Divide"));
            CheckOk(String.Join(",",a.profile.Widths)=="2,2,6,3,3","cancel restores layout");
            CheckOk(!a.profile.GameOnly,"global default");
            a.profile.GameOnly=true;a.profile.Game="ExampleGame.exe";a.Changed();
            Press(a.keys[1]);
            a.OnKey(a.win,new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(a.win),0,Key.D){RoutedEvent=Keyboard.PreviewKeyDownEvent});
            CheckOk(a.profile.Keys[0]==70&&a.profile.Keys[1]==68,"swap keys");
            Later(380,delegate{
                var dialog=application.Windows.OfType<Window>().Single(x=>x!=a.win);
                var txt=FindAll<TextBox>(dialog).First();txt.Text="#12EFAB";
                Capture(dialog,"picker");
                Press(FindAll<Button>(dialog).First(x=>(x.Content as string)=="应用"));
            });
            Press(a.down[2]);CheckOk(a.profile.Down[2]==0x12EFAB,"individual press color");
            Later(300,delegate{
                var dialog=application.Windows.OfType<Window>().Single(x=>x!=a.win);
                FindAll<TextBox>(dialog).First().Text="#112200";dialog.Close();
            });
            Press(a.idle[3]);CheckOk(a.profile.Idle[3]==0xA660FF,"cancel live preview");
            Later(300,delegate{
                var dialog=application.Windows.OfType<Window>().Single(x=>x!=a.win);
                FindAll<Slider>(dialog).First().Value=31;
                Capture(dialog,"options");Press(FindAll<Button>(dialog).First(x=>(string)x.Content=="应用"));
            });
            Press(a.Get<Button>("Options"));
            CheckOk(a.profile.ReleaseMs==31,"debounce slider");
            a.bright.Value=76;a.threshold.Value=19;a.Save();
            string notice;var p=Library.Open(file,null,out notice).Active;CheckOk(p.Brightness==76&&p.Threshold==19&&p.Down[2]==0x12EFAB,"disk settings");
            Press(a.start);
            CheckOk(a.engine.Snapshot().Armed&&!a.engine.Snapshot().Focused,"arm, external foreground blocked");
            a.Stop();CheckOk(!a.engine.Snapshot().Armed,"stop");
            a.profile=new Profile();a.LoadProfile();a.Changed();a.Refresh();
            Later(160,delegate{
                var dialog=Popup(a);
                FindAll<TextBox>(dialog).Single().Text="节奏练习";
                Capture(dialog,"rename");
                Press(ActionNamed(dialog,"保存名称"));
            });
            Press(a.Get<Button>("Rename"));
            CheckOk(a.profile.Name=="节奏练习","click title + rename in Chinese");
            Later(160,delegate{
                var dialog=Popup(a);Capture(dialog,"counts");
                Press(ActionNamed(dialog,"8K"));
            });
            Press(a.Get<Button>("Count"));
            CheckOk(a.profile.Count==8&&a.keys.Length==8,"switch to 8K");a.Refresh();Capture(a.win,"eight");
            Later(180,delegate{
                var dialog=Popup(a);Capture(dialog,"eight_partition");dialog.Close();
            });
            Press(a.Get<Button>("Divide"));
            for(int k=1;k<=16;k++){
                a.library.SelectCount(k);a.ApplySelection("已切换到 "+k+"K");a.win.UpdateLayout();
                CheckOk(a.keys.Length==k&&a.pads.Length==k&&a.profile.Count==k&&a.keys.All(b=>b.ActualWidth>30),"layout "+k+"K");
                if(k==1||k==6||k==7||k==12||k==16)Capture(a.win,"layout"+k);
            }
            Later(180,delegate{var dialog=Popup(a);Capture(dialog,"max_partition");dialog.Close();});
            Press(a.Get<Button>("Divide"));
            Later(180,delegate{
                var dialog=Popup(a);FindAll<TextBox>(dialog).First().Text="#33CCFF";Press(ActionNamed(dialog,"应用"));
            });
            Press(a.down[15]);CheckOk(a.profile.Down[15]==0x33CCFF,"last lane color");
            Later(180,delegate{
                var dialog=Popup(a);Capture(dialog,"library");Press(ActionNamed(dialog,"节奏练习 5K"));
            });
            Press(a.Get<Button>("Presets"));
            CheckOk(a.profile.Count==5&&a.profile.Down[2]==0xFFFFFF,"select existing 5K");
            Later(180,delegate{
                var dialog=Popup(a);
                Later(170,delegate{
                    var inner=application.Windows.OfType<Window>().Single(x=>x!=a.win&&x!=dialog);
                    FindAll<TextBox>(inner).Single().Text="双手练习";
                    Press(ActionNamed(inner,"6K"));Capture(inner,"create");Press(ActionNamed(inner,"新建并使用"));
                });
                Press(ActionNamed(dialog,"＋  新建方案"));
            });
            Press(a.Get<Button>("Presets"));
            CheckOk(a.profile.Name=="双手练习"&&a.profile.Count==6,"create new 6K via library");
            Later(160,delegate{var dialog=Popup(a);Capture(dialog,"help");dialog.Close();});
            Press(a.Get<Button>("Help"));
            a.library.Selected=0;a.ApplySelection("自检");
            Later(350,delegate{
                var w=application.Windows.OfType<Window>().Single(x=>x!=a.win);
                w.Activate();
                CheckOk(a.keyboard.TestWindow!=IntPtr.Zero && a.keyboard.Focused(""),"self-test window foreground");
                var m=new Mapper(a.keyboard);
                var filter=new TouchFilter();var guard=new EdgeGuard();var p1=a.profile;
                m.Start(p1,0);
                Action<int,int[]> tick=delegate(int time,int[] cols){
                    byte[] frame=new byte[32];foreach(int c in cols)frame[2*(16-c)+1]=60;
                    int peak;uint cells;int mask=Panel.Input(frame,p1,out cells,out peak);
                    filter.Sample(guard.Apply(mask,cells,frame,p1),time,p1.ReleaseMs);
                    m.Tick(filter.Active,"");
                };
                var empty=new int[0];
                tick(0,new[]{1,2});tick(12,new[]{2,3});tick(15,empty);tick(28,new[]{2});tick(70,empty);tick(92,empty);
                tick(120,new[]{4,5});tick(124,empty);tick(142,new[]{5,6});tick(160,empty);tick(182,empty);
                tick(210,new[]{8,12,15});tick(325,empty);tick(347,empty);m.Stop();
                CheckOk(!m.Failed,"SendInput accepted by Windows");
                Later(300,delegate{
                    Capture(w,"keytest");
                    Console.WriteLine("Actual counts: "+string.Join(",",a.keyCounts)+" held="+a.testHeld);
                    CheckOk(string.Join(",",a.keyCounts)=="1,1,1,1,1" && a.testHeld==0,"WM_KEYDOWN and WM_KEYUP for every zone");
                    w.Close();
                });
            });
            a.KeyTest();CheckOk(!a.engine.Snapshot().Armed&&a.keyboard.TestWindow==IntPtr.Zero,"end keyboard self-test");
            Press(a.connect);
            Later(400,delegate{
                CheckOk(!a.engine.Snapshot().Connected,"disconnect");a.win.Close();result=0;
            });
        });};
        application.Run(a.win);
        if(a.engine!=null)a.engine.Dispose();return result;
    }
 }
}