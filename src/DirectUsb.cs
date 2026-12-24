using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Microsoft.Win32;

namespace Tslp {
 // Standalone driver for the TASOLLER Plus DBT / DL 02 WinUSB interface.
 // All native state belongs to this helper process. No installation, USB control
 // requests, firmware writes, HID filtering, or registry changes.
 internal sealed class DirectUsb {
    const string Instance=@"SYSTEM\CurrentControlSet\Enum\USB\VID_0E8F&PID_1231&MI_00";
    const string PathPrefix=@"\\?\usb#vid_0e8f&pid_1231&mi_00#";
    const byte In=0x84,Out=0x03;
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]static extern int CM_Get_Device_Interface_List_SizeW(out uint chars,ref Guid type,string id,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]static extern int CM_Get_Device_Interface_ListW(ref Guid type,string id,[Out] char[] paths,uint chars,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("winusb.dll",SetLastError=true)] static extern bool WinUsb_Initialize(SafeFileHandle file,out IntPtr handle);
    [DllImport("winusb.dll")]static extern bool WinUsb_Free(IntPtr h);
    [DllImport("winusb.dll")]static extern bool WinUsb_QueryInterfaceSettings(IntPtr h,byte setting,[Out]byte[] data);
    [DllImport("winusb.dll")]static extern bool WinUsb_QueryPipe(IntPtr h,byte setting,byte index,[Out]byte[] info);
    [DllImport("winusb.dll")] static extern bool WinUsb_SetPipePolicy(IntPtr h,byte pipe,uint type,uint size,ref uint value);
    [DllImport("winusb.dll",SetLastError=true)]static extern bool WinUsb_ReadPipe(IntPtr h,byte pipe,[Out]byte[] data,uint length,out uint got,IntPtr ov);
    [DllImport("winusb.dll",SetLastError=true)]static extern bool WinUsb_WritePipe(IntPtr h,byte pipe,byte[] data,uint length,out uint sent,IntPtr ov);

    static List<string> Paths(){
        var types=new HashSet<Guid>{new Guid("1D4B2365-4749-48EA-B38A-7C6FDDDD7E26")};
        try {
            using(var root=Registry.LocalMachine.OpenSubKey(Instance)){
                if(root!=null)foreach(string id in root.GetSubKeyNames()){
                    using(var key=root.OpenSubKey(id+@"\Device Parameters")){
                        if(key==null)continue;
                        var entries=key.GetValue("DeviceInterfaceGUIDs") as string[];
                        if(entries!=null)foreach(string item in entries){Guid g;if(Guid.TryParse(item,out g))types.Add(g);}
                    }
                }
            }
        }catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
        var results=new List<string>();
        foreach(var g in types) {
            Guid type=g;uint n;
            if(CM_Get_Device_Interface_List_SizeW(out n,ref type,null,0)!=0||n<2||n>65536)continue;
            var chars=new char[n];
            if(CM_Get_Device_Interface_ListW(ref type,null,chars,n,0)!=0)continue;
            foreach(string path in new string(chars).Split('\0')){
                if(path.StartsWith(PathPrefix,StringComparison.OrdinalIgnoreCase))results.Add(path);
            }
        }
        return results;
    }
    static bool CheckPipes(IntPtr h){
        var desc=new byte[16];
        if(!WinUsb_QueryInterfaceSettings(h,0,desc)||desc[2]!=0)return false;
        bool readyIn=false,readyOut=false;
        for(byte j=0;j<desc[4];j++) {
            var info=new byte[24];
            if(!WinUsb_QueryPipe(h,0,j,info))return false;
            if(info[4]==In)readyIn=true;
            if(info[4]==Out)readyOut=true;
        }
        return readyIn&&readyOut;
    }
    internal static int OpenError(int windowsError) {
        switch(windowsError) {
            case 5: return 20; // ERROR_ACCESS_DENIED
            case 32: return 21; // ERROR_SHARING_VIOLATION
            default: return 16;
        }
    }
    public static int Run() {
        int result=15;
        foreach(string path in Paths()){
            using(var file=CreateFileW(path,0xC0000000,3,IntPtr.Zero,3,0x40000080,IntPtr.Zero)){
                if(file.IsInvalid){result=OpenError(Marshal.GetLastWin32Error());continue;}
                IntPtr h;
                if(!WinUsb_Initialize(file,out h)){result=OpenError(Marshal.GetLastWin32Error());continue;}
                try {
                    if(!CheckPipes(h)){result=17;continue;}
                    uint ms=240;
                    if(!WinUsb_SetPipePolicy(h,In,3,4,ref ms)||!WinUsb_SetPipePolicy(h,Out,3,4,ref ms))return 17;
                    return new DirectUsb().Transfer(h);
                }finally{WinUsb_Free(h);}
            }
        }
        return result;
    }
    internal static void Encode(byte[] brg,byte[] packet) {
        Array.Clear(packet,0,packet.Length);
        packet[0]=0x44;packet[1]=0x4C;packet[2]=2;
        for(int j=0;j<93;j+=3){
            packet[j+3]=brg[j+1];packet[j+4]=brg[j+2];packet[j+5]=brg[j];
        }
    }
    readonly object gate=new object();
    volatile bool stop;
    volatile int error;
    bool online;
    int Transfer(IntPtr h) {
        Stream output=Console.OpenStandardOutput(),input=Console.OpenStandardInput();
        var data=new byte[36];var message=new byte[40];uint got;
        var sender=new Thread(delegate(){
            var brg=new byte[96];var packet=new byte[114];uint sent;
            try{
                while(!stop && Device.ReadFrame(input,brg)) {
                    Encode(brg,packet);
                    lock(gate) {
                        if(stop)return;
                        if(!WinUsb_WritePipe(h,Out,packet,114,out sent,IntPtr.Zero)||sent!=114){error=18;return;}
                    }
                }
            }catch(IOException){}finally{stop=true;}
        });
        sender.IsBackground=true;
        try{
            while(!stop){
                if(!WinUsb_ReadPipe(h,In,data,36,out got,IntPtr.Zero))return stop?error:19;
                if(got!=36||data[0]!=0x44||data[1]!=0x42||data[2]!=0x54)return 17;
                if(!online){online=true;sender.Start();}
                Buffer.BlockCopy(data,4,message,0,32);
                long t=Stopwatch.GetTimestamp();
                for(int j=32;j<40;j++){message[j]=(byte)t;t>>=8;}
                output.Write(message,0,40);
            }
        }catch(IOException){}finally{
            stop=true;
            lock(gate){
                if(online&&error==0) {
                    var off=new byte[114];Encode(new byte[96],off);
                    uint sent;WinUsb_WritePipe(h,Out,off,114,out sent,IntPtr.Zero);
                }
            }
        }
        return error;
    }
 }
}
