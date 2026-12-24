using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tslp {
    // Exercise the WPF view offline. Never show a window, connect USB or arm keys.
    internal static class Preview {
        [STAThread] public static void Main() {
            var application = new Application();
            App.RenderExamples();
            application.Shutdown();
        }
    }

    internal partial class App {
        public static void RenderExamples() {
            var a = new App();
            a.Init();
            try {
                a.library = new Library();
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"screenshots");
                Directory.CreateDirectory(dir);
                for (int k=1; k<=16; k++) {
                    var p = Profile.Create(k==5 ? "我的方案" : "节奏练习", k, null);
                    a.library.Add(p);
                    a.engine.Configure(p);
                    a.LoadProfile();
                    a.Refresh();
                    var v = (FrameworkElement)a.win.Content;
                    v.Measure(new Size(960,704));
                    v.Arrange(new Rect(0,0,960,704));
                    v.UpdateLayout();
                    if (a.keys.Length != k || a.pads.Length != k || a.start.IsEnabled ||
                        !a.win.Title.StartsWith(Product.Name) || a.Get<System.Windows.Controls.TextBlock>("VersionLabel").Text != "v"+Product.Version)
                        throw new InvalidOperationException("Unexpected offline UI at "+k+"K");
                    foreach (var key in a.keys) if (key.ActualWidth < 30) throw new Exception("Clipped key");
                    if (k!=5 && k!=8 && k!=16) continue;
                    var bmp = new RenderTargetBitmap(960,704,96,96,PixelFormats.Pbgra32);
                    bmp.Render(v);
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(bmp));
                    string fileName = k==5 ? "window.png" : k==8 ? "eight.png" : "layout16.png";
                    using (var file = File.Create(Path.Combine(dir,fileName))) enc.Save(file);
                }
                Console.WriteLine("PASS offline WPF layouts 1K-16K, version and disabled mapping");
            } finally { a.engine.Dispose(); }
        }
    }
}
