using System;
using System.Diagnostics;
using System.IO;

namespace Tslp {
 // Keep WinUSB handles in a short-lived child so disconnect releases the device.
 internal static class Device {
    public static bool ReadFrame(Stream s,byte[] b) {
        int n=0;
        while(n<b.Length) {
            int read=s.Read(b,n,b.Length-n); if(read==0)return false;
            n+=read;
        }
        return true;
    }
    public static int Run() { return DirectUsb.Run(); }

    public static Process Launch(string exe) {
        var psi=new ProcessStartInfo(exe,"--device");
        psi.WorkingDirectory=Path.GetDirectoryName(exe);
        psi.UseShellExecute=false;psi.RedirectStandardInput=psi.RedirectStandardOutput=true;psi.CreateNoWindow=true;
        return Process.Start(psi);
    }
    public static string Explain(int code) {
        switch(code) {
            case 13:case 14:return "无法初始化 WinUSB 接口。请确认设备支持 WinUSB 模式。";
            case 15:return "请连接 WinUSB 模式的手台，关闭占用它的程序后重试。";
            case 16:return "无法打开手台。请关闭其他占用手台的程序，检查 WinUSB 模式后重连。";
            case 17:return "手台接口或数据格式不匹配。请确认设备为 TASOLLER Plus 且处于 WinUSB 模式。";
            case 18:return "灯光写入失败，已停止映射。请检查 USB 线并重新连接。";
            case 19:return "手台读数中断，已停止映射。请检查 USB 线并重新连接。";
            case 20:return "Windows 拒绝访问手台（错误 5）。请退出 TASOLLER Options 等程序，检查设备权限后重连。";
            case 21:return "手台被占用（错误 32）。请退出 TASOLLER Options 等程序后重连。";
            case 0:return "手台连接中断，已停止映射。请重新连接。";
            default:return "设备进程已退出（"+code+"），请重新连接。";
        }
    }
 }
}
