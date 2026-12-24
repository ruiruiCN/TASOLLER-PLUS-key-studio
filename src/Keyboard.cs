using System;
using System.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace Tslp {
 internal interface IKeyboard {
    bool Focused(string game);
    bool Send(int[] keys,int from,int to,out int result);
 }
 internal sealed class WindowsKeyboard:IKeyboard {
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("kernel32")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref uint size);
    [DllImport("kernel32")] static extern uint GetCurrentProcessId();
    [DllImport("user32",SetLastError=true)] static extern uint SendInput(uint count,[In] NativeInput[] records,int bytes);
    [DllImport("user32")] static extern uint MapVirtualKey(uint code,uint type);
    // x86 INPUT, with space for MOUSEINPUT, the largest union member.
    [StructLayout(LayoutKind.Sequential,Size=28)]
    internal struct NativeInput {
        public uint type;
        public ushort vk,scan;
        public uint flags,time;
        public IntPtr extra;
    }
    readonly NativeInput[] pending=new NativeInput[16];
    readonly int[] states=new int[16];
    internal const int Signature=0x544c5035;
    internal volatile IntPtr TestWindow=IntPtr.Zero;
    readonly uint ownId=GetCurrentProcessId();
    string target;
    uint lastPid;
    IntPtr lastWindow;
    bool matches;
    int checkedAt;
    internal static bool Match(string path,string selected) {
        if(string.IsNullOrEmpty(path))return false;
        if(String.IsNullOrWhiteSpace(selected))return false;
        string actual=Path.IsPathRooted(selected)?path:Path.GetFileName(path);
        return String.Equals(actual,selected,StringComparison.OrdinalIgnoreCase);
    }
    public bool Focused(string game) {
        IntPtr w=GetForegroundWindow(); uint pid;
        var test=TestWindow;
        if(test!=IntPtr.Zero)return w==test;
        if(w==IntPtr.Zero)return false;
        if(game==null) {lastWindow=w;target=null;return true;}
        if(GetWindowThreadProcessId(w,out pid)==0 || pid==ownId)return false;
        int tick=Environment.TickCount;
        if(pid==lastPid && w==lastWindow && target==game && unchecked((uint)(tick-checkedAt))<1500u)return matches;
        lastPid=pid;lastWindow=w;target=game;checkedAt=tick;matches=false;
        var process=OpenProcess(0x1000,false,pid);
        if(process==IntPtr.Zero)return false;
        try {
            uint size=1024;
            var path=new StringBuilder((int)size);
            if(QueryFullProcessImageName(process,0,path,ref size)) matches=Match(path.ToString(),game);
        } finally {CloseHandle(process);}
        return matches;
    }
    internal static NativeInput Record(int vk,bool down) {
        uint scan=MapVirtualKey((uint)vk,4);
        NativeInput record=new NativeInput();
        record.type=1;record.extra=new IntPtr(Signature);record.scan=(ushort)(scan&255);
        record.flags=(down?0u:2u) | ((scan&0xFF00)==0xE000?1u:0u);
        if(record.scan!=0)record.flags|=8;
        else record.vk=(ushort)vk;
        return record;
    }
    public bool Send(int[] keys,int from,int to,out int result) {
        int n=0;result=from;
        // Key-ups before key-downs. All simultaneous changes go into a single SendInput.
        for(int pass=0;pass<2;pass++)for(int i=0;i<keys.Length;i++) {
            int bit=1<<i;
            if(((from^to)&bit)==0 || ((to>>i)&1)!=pass)continue;
            pending[n]=Record(keys[i],pass==1);
            result^=bit;states[n++]=result;
        }
        if(n==0)return true;
        if((to&~from)!=0) {
            IntPtr expected=TestWindow==IntPtr.Zero?lastWindow:TestWindow;
            if(expected==IntPtr.Zero || GetForegroundWindow()!=expected){result=from;return false;}
        }
        int sent=(int)SendInput((uint)n,pending,Marshal.SizeOf(typeof(NativeInput)));
        result=sent==0?from:states[sent-1];
        return sent==n;
    }
 }

 internal sealed class Mapper {
    readonly IKeyboard keyboard;
    int[] keys;
    int blocked;
    public int Held{get;private set;}
    public bool Armed{get;private set;}
    public bool InGame{get;private set;}
    public bool Failed{get;private set;}
    public Mapper(IKeyboard keyboard) {this.keyboard=keyboard;}
    public bool Start(Profile p,int current) {
        Stop();
        if(Held!=0)return false;
        keys=(int[])p.Keys.Clone();blocked=current&p.All;Failed=false;Armed=true;
        return true;
    }
    bool Output(int to) {
        if(Held==to)return true;
        int actual;
        bool success=keyboard.Send(keys,Held,to,out actual);
        Held=actual;
        if(!success)Failed=true;
        return success;
    }
    public void Tick(int current,string target) {
        if(!Armed){if(Held!=0)Output(0);return;}
        InGame=keyboard.Focused(target);
        if(!InGame)blocked=current;
        blocked&=current;
        int desired=InGame?(current&~blocked):0;
        if(!Output(desired)) Stop();
    }
    public void Stop() {
        Armed=InGame=false;
        Output(0);
    }
 }
}