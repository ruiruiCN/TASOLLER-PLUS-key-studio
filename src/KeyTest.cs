using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tslp {
 internal partial class App {
    int[] keyCounts;
    int testHeld;
    void KeyTest() {
        if(!engine.Snapshot().Connected||engine.Snapshot().Armed)return;
        StackPanel p;var w=Dialog("按键自检",out p);
        Desc(p,"请只触摸手台。这里统计本窗口收到的键盘按下次数，同区多指按住应只增加一次。");
        int k=profile.Count;keyCounts=new int[k];
        int columns=k<=8?k:(k+1)/2;
        w.Width=Math.Min(SystemParameters.WorkArea.Width-10,Math.Max(468,columns*86+64));
        var row=new UniformGrid{Columns=columns,Margin=new Thickness(-3,8,-3,14)};p.Children.Add(row);
        var tiles=new Border[k];var counts=new TextBlock[k];
        testHeld=0;Array.Clear(keyCounts,0,k);
        for(int z=0;z<k;z++){
            var stack=new StackPanel();
            stack.Children.Add(new Border{Height=6,CornerRadius=new CornerRadius(2),Background=ColorOf(profile.Idle[z]),Margin=new Thickness(0,0,0,10)});
            stack.Children.Add(new TextBlock{Text=Label(profile.Keys[z]),FontFamily=new FontFamily("Segoe UI"),FontSize=15,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center});
            counts[z]=new TextBlock{Text="0 次",HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,5,0,2)};
            stack.Children.Add(counts[z]);tiles[z]=new Border{Background=ColorOf(0x2A3445),CornerRadius=new CornerRadius(7),Padding=new Thickness(7,8,7,10),Margin=new Thickness(3,3,3,3),Child=stack};
            row.Children.Add(tiles[z]);
        }
        var line=Desc(p,"等待按键 …");line.Foreground=cyan;
        var desc=Desc(p,"自检期间只向此窗口发键。切出窗口暂停，关闭窗口停止。");
        var buttons=Row(p);
        ActionButton(buttons,"清零",delegate{
            Array.Clear(keyCounts,0,k);foreach(var c in counts)c.Text="0 次";line.Text="等待按键 …";
        },false);
        ActionButton(buttons,"结束自检",delegate{w.Close();},true);
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
        timer.Tick+=delegate{
            var s=engine.Snapshot();
            if(!s.Armed){desc.Text=s.Error??"自检已停止。请关闭此窗口后重试。";desc.Foreground=warn;timer.Stop();}
        };
        testing=true;
        System.Windows.Input.InputMethod.SetIsInputMethodEnabled(w,false);
        ThreadMessageEventHandler listener=delegate(ref MSG message,ref bool handled) {
                int msg=message.message;
                if(message.hwnd==keyboard.TestWindow && (msg==0x100||msg==0x101)) {
                    int n=Array.IndexOf(profile.Keys,message.wParam.ToInt32());
                    if(n>=0){
                        handled=true;int bit=1<<n;
                        if(msg==0x100) {
                            if((testHeld&bit)==0)keyCounts[n]++;
                            testHeld|=bit;counts[n].Text=keyCounts[n]+" 次";tiles[n].Background=ColorOf(0x106379);
                        }else{testHeld&=~bit;tiles[n].Background=ColorOf(0x2A3445);}
                        line.Text=Label(profile.Keys[n])+(msg==0x100?"  按下":"  松开")+"     ·     累计 "+keyCounts[n]+" 次";
                    }
                }
                };
        w.SourceInitialized+=delegate{
            keyboard.TestWindow=new WindowInteropHelper(w).Handle;
            ComponentDispatcher.ThreadFilterMessage+=listener;
        };
        w.Deactivated+=delegate{
            testHeld=0;foreach(var t in tiles)t.Background=ColorOf(0x2A3445);
        };
        w.Loaded+=delegate{engine.Arm();timer.Start();};
        try {w.ShowDialog();}finally{
            ComponentDispatcher.ThreadFilterMessage-=listener;
            timer.Stop();engine.Disarm();keyboard.TestWindow=IntPtr.Zero;testing=false;Refresh();
        }
    }
 }
}