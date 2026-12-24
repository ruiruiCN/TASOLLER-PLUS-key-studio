using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
class Receiver:Form{
    readonly List<string> events=new List<string>();
    readonly Label count=new Label{AutoSize=true,Top=65,Left=20,Font=new Font("Segoe UI",15)};
    readonly Timer timer=new Timer{Interval=52000};
    int downs,ups;readonly int target;
    Receiver(int expected){target=expected;
        Text="TASOLLER Plus · 64 位输入测试";
        ClientSize=new Size(445,124);StartPosition=FormStartPosition.CenterScreen;
        Controls.Add(new Label{Text="请激活此窗口以测试按键。完成后本窗口会自动关闭。",AutoSize=true,Top=24,Left=20,Font=new Font("Microsoft YaHei UI",11)});
        Controls.Add(count);ImeMode=ImeMode.Disable;
        KeyDown+=delegate(object sender,KeyEventArgs e){events.Add("+"+e.KeyValue);downs++;count.Text="↓ "+downs+"    ↑ "+ups;};
        KeyUp+=delegate(object sender,KeyEventArgs e){events.Add("-"+e.KeyValue);ups++;count.Text="↓ "+downs+"    ↑ "+ups;if(ups>=target)timer.Interval=230;};
        Activated+=delegate{timer.Interval=3500;};
        timer.Tick+=delegate{Close();};timer.Start();
    }
    [STAThread] static int Main(string[] args){
        bool all=args.Length>0;
        var f=new Receiver(all?136:5);Application.Run(f);
        if(all){
            var check=new List<string>();
            for(int i=1;i<=16;i++){
                var profile=Tslp.Profile.Create("test",i,null);
                foreach(int k in profile.Keys)check.Add("+"+k);
                foreach(int k in profile.Keys)check.Add("-"+k);
            }
            return IntPtr.Size==8 && String.Join(",",f.events)==String.Join(",",check)?0:1;
        }
        string got=String.Join(",",f.events);
        return IntPtr.Size==8 && got=="+68,-68,+70,-70,+32,+74,+75,-32,-74,-75"?0:1;
    }
}