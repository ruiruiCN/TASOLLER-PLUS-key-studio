using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using Tslp;
class LampPipe {
    internal class Sink:IKeyboard {
        public int down,up;
        public bool Focused(string game){return game==null;}
        public bool Send(int[] keys,int from,int to,out int actual) {
            if((to&~from)!=0)Interlocked.Increment(ref down);
            if((from&~to)!=0)Interlocked.Increment(ref up);
            actual=to;return true;
        }
    }
    static int Mock() {
        var s=Console.OpenStandardOutput();
        var r=Console.OpenStandardInput();

        var p=new Profile();var data=new byte[40];var led=new byte[96];int emitted=0;
        Action<int> send=delegate(int col){
            Array.Clear(data,0,32);
            if(col>0)data[2*(16-col)]=80;
            Buffer.BlockCopy(BitConverter.GetBytes(Stopwatch.GetTimestamp()),0,data,32,8);
            s.Write(data,0,40);s.Flush();
        };
        Action<int> confirm=delegate(int mask){
            var expected=new byte[96];Panel.Paint(p,mask,expected);
            if(!Device.ReadFrame(r,led))Environment.Exit(51);
            for(int i=0;i<96;i++)if(led[i]!=expected[i]){Console.Error.WriteLine("bad lamp frame "+mask+" index="+i+" actual="+led[i]+" expected="+expected[i]);Environment.Exit(52);}
            emitted++;
        };
        // No further input follows each update until the exact LED frame arrives.
        send(0);confirm(0);
        for(int j=0;j<6;j++){send(0);Thread.Sleep(18);}
        send(4);confirm(2);
        send(0);Thread.Sleep(75);send(0);confirm(0);
        for(int j=0;j<10;j++){
            send(1);confirm(1);send(0);Thread.Sleep(61);send(0);confirm(0);
        }
        send(12);confirm(8); // simulate unplug with J held
        return emitted==24?0:53;
    }
    public static int Main(string[] args) {
        if(args.Length>0)return Mock();
        var k=new Sink();
        using(var engine=new Engine(Process.GetCurrentProcess().MainModule.FileName,new Profile(),k)){
            engine.Connect();
            for(int t=0;t<200 && !engine.Snapshot().Connected;t++)Thread.Sleep(5);
            if(!engine.Arm())return 31;
            for(int t=0;t<600&&engine.Snapshot().Connected;t++)Thread.Sleep(5);
            for(int t=0;t<80&&engine.Snapshot().Busy;t++)Thread.Sleep(20);var s=engine.Snapshot();
            Console.WriteLine("LED regression: taps="+s.Hits+" down="+k.down+" up="+k.up+" held="+s.Output);
            if(s.Connected||s.Armed||s.Hits!=12||s.Output!=0||k.down!=12||k.up!=12)return 32;
            Console.WriteLine("PASS initial frame, single tap + idle, 10 isolated taps, disconnect during hold");
        }
        return 0;
    }
}
