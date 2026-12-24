using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Tslp;
using System.Runtime.InteropServices;
class CrossBit {
    [DllImport("user32")]static extern IntPtr GetForegroundWindow();
    public static int Main(string[] args) {
        Profile p=new Profile{Game=args.Length>1?null:Path.GetFullPath(args[0])};
        WindowsKeyboard kb=new WindowsKeyboard();
        Mapper m=new Mapper(kb);
        bool all=args.Length>1;
        using(var receiver=Process.Start(Path.GetFullPath(args[0]),all?"all":"")){
            try{
                receiver.WaitForInputIdle(1500);receiver.Refresh();
                for(int i=0;i<2000 && !receiver.HasExited && !kb.Focused(Path.GetFullPath(args[0]));i++)Thread.Sleep(25);
                if(!kb.Focused(Path.GetFullPath(args[0]))){
                   receiver.Refresh();
                   Console.WriteLine("Activation timed out. Receiver owns foreground = "+(GetForegroundWindow()==receiver.MainWindowHandle));return 5;
                }
                if(!kb.Focused(p.Game)||kb.Focused("")){Console.WriteLine("no focus");return 2;}
                if(all){
                    for(int n=1;n<=16;n++){
                        if(!kb.Focused(Path.GetFullPath(args[0])))return 6;
                        var layout=Profile.Create("test",n,null);m.Start(layout,0);
                        m.Tick(layout.All,null);m.Tick(layout.All,null);
                        if(!m.InGame||m.Held!=layout.All)return 7;
                        Thread.Sleep(16);m.Tick(0,null);m.Stop();Thread.Sleep(16);
                    }
                }else{
                m.Start(p,0);
                foreach(int mask in new[]{1,1,0,2,2,0,28,28,0}) {
                    if(!kb.Focused(Path.GetFullPath(args[0])))return 6;
                    m.Tick(mask,p.Game);
                    if(!m.InGame || m.Failed){Console.WriteLine("receiver lost focus");return 3;}
                    Thread.Sleep(22);
                }
                }
                receiver.WaitForExit(5000);
                if(!receiver.HasExited || receiver.ExitCode!=0)return 4;
                Console.WriteLine((p.Game==null?"Global ":"Game only ")+"PASS 32-bit foreground gate and SendInput -> 64-bit receiver, "+(all?"1K to 16K, 136 downs + 136 ups":"5 downs + 5 ups"));
                return 0;
            }finally{m.Stop();}
        }
    }
}