using System;
using System.IO;
using System.Diagnostics;
using System.Threading;

namespace Tslp {
 internal struct Status {
    public bool Connected,Busy,Armed,Focused;
    public int Active,Lit,Peak,Hits,Rate,Output;
    public uint Cells;
    public string Error;
 }
 internal sealed class Engine : IDisposable {
    readonly object sync=new object();
    readonly Mapper mapper;
    readonly EdgeGuard guard=new EdgeGuard();
    readonly TouchFilter filter=new TouchFilter();
    readonly string exe;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Timer watchdog;
    Profile config;
    Thread pump;
    Process child;
    int preview,painted=-1;
    long last,rateStart,lastPaint;
    int rateCount;
    volatile bool cancel;
    bool disposed;
    Status state;
    public Engine(string path,Profile p,IKeyboard keyboard) {
        exe=path;config=p.Copy();mapper=new Mapper(keyboard);
        watchdog=new Timer(Check,null,50,50);
    }
    public Status Snapshot() {
        lock(sync) {
            Status s=state;s.Armed=mapper.Armed;s.Focused=mapper.InGame;s.Output=mapper.Held;
            s.Active=filter.Active;s.Lit=filter.Lit|preview;
            return s;
        }
    }
    public void SetPreview(int mask) {lock(sync)preview=mask&config.All;}
    public void Configure(Profile p) {
        p.Validate();
        lock(sync) {
            bool remap=p.GameOnly!=config.GameOnly || !config.Layout.SameAs(p.Layout) || p.GuardEdges!=config.GuardEdges || p.ReverseTouch!=config.ReverseTouch || p.Game!=config.Game || p.Threshold!=config.Threshold || p.ReleaseMs!=config.ReleaseMs;
            if(!remap)for(int i=0;i<p.Count;i++)if(p.Keys[i]!=config.Keys[i]){remap=true;break;}
            if(remap){mapper.Stop();filter.Clear();guard.Clear();preview=0;state.Cells=0;state.Peak=0;state.Hits=0;}
            config=p.Copy();painted=-1;
            if(state.Connected && remap)state.Error=null;
        }
    }
    public void Connect() {
        lock(sync) {
            if(disposed||pump!=null)return;
            state=new Status{Busy=true};
            last=clock.ElapsedMilliseconds;
            cancel=false;painted=-1;
            pump=new Thread(Pump){IsBackground=true,Name="TSLP input",Priority=ThreadPriority.AboveNormal};
            pump.Start();
        }
    }
    public void Disconnect() {
        lock(sync) {
            cancel=true;mapper.Stop();preview=0;state.Error=null;
            if(pump!=null){state.Connected=false;state.Busy=true;}
        }
    }
    public bool Arm() {
        lock(sync) {
            if(!state.Connected||cancel)return false;
            if(config.GameOnly && String.IsNullOrWhiteSpace(config.Game)){
                state.Error="请在输入设置中选择目标程序，或切换到全局键盘。";return false;
            }
            state.Error=null;
            if(mapper.Start(config,filter.Active))return true;
            state.Error="无法释放按键，请检查游戏与工具的权限。";return false;
        }
    }
    public void Disarm() {lock(sync)mapper.Stop();}
    void Check(object unused) {
        lock(sync) {
            if(disposed)return;
            if(!mapper.Armed && mapper.Held!=0)mapper.Stop();
            if(pump==null)return;
            long age=clock.ElapsedMilliseconds-last;
            if(age>(state.Connected?300:4500) || (cancel && age>500)) {
                if(!cancel)state.Error="设备长时间没有响应，已停止映射。请重新连接。";
                cancel=true;mapper.Stop();
                try {if(child!=null && !child.HasExited) child.Kill();}catch{}
            }
        }
    }
    bool Frame(byte[] frame,byte[] led) {
        long now=clock.ElapsedMilliseconds;
        long lag=Stopwatch.GetTimestamp()-BitConverter.ToInt64(frame,32);
        lock(sync) {
            if(cancel)return false;
            if(lag>Stopwatch.Frequency/10) {
                // Never play a backlog of delayed taps after sleep or a stalled reader.
                mapper.Stop();filter.Clear();guard.Clear();state.Error="输入中断超过 100 毫秒，映射已暂停。";
                return false;
            }
            last=now;
            if(!state.Connected){state.Busy=false;state.Connected=true;rateCount=0;rateStart=now;}
            rateCount++;
            if(now-rateStart>=1000){state.Rate=(int)(rateCount*1000L/(now-rateStart));rateStart=now;rateCount=0;}
            int raw=Panel.Input(frame,config,out state.Cells,out state.Peak);
            int old=filter.Active;
            filter.Sample(guard.Apply(raw,state.Cells,frame,config),now,config.ReleaseMs);
            int fresh=filter.Active&~old;
            for(;fresh!=0;fresh&=fresh-1)state.Hits++;
            bool wasArmed=mapper.Armed;
            mapper.Tick(filter.Active,config.GameOnly?config.Game:null);
            if(wasArmed && mapper.Failed)state.Error="Windows 未接受按键，请检查游戏与工具的权限是否一致。";
            int mask=filter.Lit|preview;
            if(painted==mask && now-lastPaint<500)return false;
            lastPaint=now;
            Panel.Paint(config,mask,led);painted=mask;return true;
        }
    }
    void Pump() {
        Process proc=null;
        int code=-1;
        string fault=null;
        try {
            proc=Device.Launch(exe);
            lock(sync)child=proc;
            var input=proc.StandardOutput.BaseStream;
            var output=proc.StandardInput.BaseStream;
            byte[] frame=new byte[40],led=new byte[96];
            while(!cancel && Device.ReadFrame(input,frame)) {
                if(Frame(frame,led)) {
                    // StandardInput.BaseStream buffers 4096 bytes. Flush each 96-byte
                    // update immediately, including the final return to idle.
                    output.Write(led,0,led.Length);
                    output.Flush();
                }
            }
        } catch(IOException){} catch(Exception ex){fault=ex.Message;}
        finally {
            lock(sync){
                mapper.Stop();filter.Clear();guard.Clear();state.Connected=false;state.Busy=true;
                state.Peak=state.Rate=0;state.Cells=0;
            }
            if(proc!=null) {
                try {proc.StandardInput.Close();} catch{}
                try {
                    if(!proc.WaitForExit(700)){proc.Kill();proc.WaitForExit(400);}
                    if(proc.HasExited)code=proc.ExitCode;
                } catch{}
            }
            lock(sync) {
                child=null;pump=null;state.Busy=false;
                if(!cancel)state.Error=fault??Device.Explain(code);
            }
            if(proc!=null)proc.Dispose();
        }
    }
    public void Dispose() {
        Thread t;
        lock(sync) {
            if(disposed)return;
            disposed=true;cancel=true;mapper.Stop();t=pump;
        }
        watchdog.Dispose();
        if(t!=null && !t.Join(1000)) {
            lock(sync){try{if(child!=null&&!child.HasExited)child.Kill();}catch{}}
            t.Join(600);
        }
        lock(sync)mapper.Stop();
    }
 }
}