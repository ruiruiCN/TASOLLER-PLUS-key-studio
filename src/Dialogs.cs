using System;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using PanelBase=System.Windows.Controls.Panel;

namespace Tslp {
 internal partial class App {
    Window Dialog(string title, out StackPanel panel) {
        var w=new Window{Title=Product.Name,Owner=win,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=468,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,FontFamily=win.FontFamily,FontSize=14,
            Background=ColorOf(0x191F2C),Foreground=white,UseLayoutRounding=true,MaxHeight=SystemParameters.WorkArea.Height-14};
        Dark(w);
        w.Resources=win.Resources;
        panel=new StackPanel{Margin=new Thickness(24,18,24,24)};
        w.Content=new ScrollViewer{Content=panel,Background=w.Background,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        panel.Children.Add(new TextBlock{Text=title,FontWeight=FontWeights.Bold,FontSize=20,Margin=new Thickness(0,0,0,14)});
        w.PreviewKeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Escape)w.Close();};
        return w;
    }
    static TextBlock Desc(PanelBase host,string s) {
        var t=new TextBlock{Text=s,Foreground=muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8),LineHeight=22};
        host.Children.Add(t);return t;
    }
    static Button ActionButton(PanelBase host,string title,Action click,bool primary) {
        var b=new Button{Content=title,Margin=new Thickness(0,6,8,2),MinWidth=78};
        if(primary){b.Background=b.BorderBrush=cyan;b.Foreground=ink;b.FontWeight=FontWeights.Bold;}
        b.Click+=delegate{click();};host.Children.Add(b);return b;
    }
    static StackPanel Row(PanelBase p) {
        var row=new StackPanel{Orientation=Orientation.Horizontal};p.Children.Add(row);return row;
    }
    static Slider Bar(StackPanel p,string name,int min,int max,int value,Brush color,string unit) {
        var row=Row(p);row.Margin=new Thickness(0,6,0,6);
        row.Children.Add(new TextBlock{Text=name,Width=74,VerticalAlignment=VerticalAlignment.Center});
        var s=new Slider{Width=246,Maximum=max,Minimum=min,Value=value,Foreground=color};
        AutomationProperties.SetName(s,name);
        row.Children.Add(s);var v=new TextBlock{Width=72,Text=value+unit,TextAlignment=TextAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        s.ValueChanged+=delegate{v.Text=((int)s.Value)+unit;};row.Children.Add(v);return s;
    }
    static CheckBox Check(StackPanel p,string title,bool value) {
        var b=new CheckBox{Content=title,IsChecked=value,Foreground=white,Padding=new Thickness(6,0,0,0),Margin=new Thickness(0,7,0,7),VerticalContentAlignment=VerticalAlignment.Center};
        p.Children.Add(b);return b;
    }
    void Picker(int z,bool pressed) {
        StackPanel p;var w=Dialog("第 "+(z+1)+" 区  ·  "+(pressed?"按下色":"常亮色"),out p);
        int[] colors=pressed?profile.Down:profile.Idle;
        int original=colors[z],rgb=original;
        bool busy=false,apply=false;
        var line=Row(p);
        var chip=new Border{CornerRadius=new CornerRadius(8),Width=240,Height=56,Background=ColorOf(rgb)};
        line.Children.Add(chip);
        var codeBox=new TextBox{Width=142,Margin=new Thickness(14,0,0,0),Padding=new Thickness(0,10,0,10),Background=ColorOf(0x10141D),Foreground=white,
            CaretBrush=white,BorderBrush=muted,TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            FontSize=18,FontFamily=new FontFamily("Consolas"),Text="#"+rgb.ToString("X6")};
        AutomationProperties.SetName(codeBox,"十六进制颜色");line.Children.Add(codeBox);
        var palette=new UniformGrid{Rows=2,Columns=8,Margin=new Thickness(-3,14,-3,8)};p.Children.Add(palette);
        var r=Bar(p,"红  R",0,255,rgb>>16,ColorOf(0xFB7185),"");
        var g=Bar(p,"绿  G",0,255,(rgb>>8)&255,ColorOf(0x34D399),"");
        var b=Bar(p,"蓝  B",0,255,rgb&255,ColorOf(0x60A5FA),"");
        var all=Check(p,"应用到全部 "+profile.Count+" 个分区的"+(pressed?"按下色":"常亮色"),false);
        var msg=Desc(p,"手台实时试色。黑色表示熄灯，按 Esc 取消。");
        var buttons=Row(p);
        var ok=ActionButton(buttons,"应用",delegate{apply=true;w.Close();},true);
        ok.IsDefault=true;
        Action<int,bool> change=delegate(int c,bool updateText) {
            if(busy)return;busy=true;
            rgb=c;chip.Background=ColorOf(c);
            if(updateText)codeBox.Text="#"+c.ToString("X6");
            r.Value=c>>16;g.Value=(c>>8)&255;b.Value=c&255;
            ok.IsEnabled=true;codeBox.BorderBrush=muted;msg.Text="手台实时试色。黑色表示熄灯，按 Esc 取消。";
            Profile preview=profile.Copy();
            for(int j=0;j<profile.Count;j++)if(j==z||all.IsChecked==true)(pressed?preview.Down:preview.Idle)[j]=c;
            engine.Configure(preview);Preview(pressed?(all.IsChecked==true?profile.All:1<<z):0);
            busy=false;
        };
        foreach(int v in new[]{0xFF375F,0xFF7139,0xFFAF27,0xFFE653,0x9BEF3E,0x00D991,0x27D6DE,0x168AFF,
                               0x325CFF,0x794BFF,0xA660FF,0xED4AFF,0xFF407F,0xFFD8A6,0xFFFFFF,0x000000}) {
            int c=v;var button=new Button{Background=ColorOf(c),Height=38,Margin=new Thickness(3),Padding=new Thickness(0),ToolTip="#"+c.ToString("X6")};
            AutomationProperties.SetName(button,"#"+c.ToString("X6"));
            button.Click+=delegate{change(c,true);};palette.Children.Add(button);
        }
        foreach(var s in new[]{r,g,b})s.ValueChanged+=delegate{change(((int)r.Value<<16)|((int)g.Value<<8)|(int)b.Value,true);};
        codeBox.TextChanged+=delegate{
            if(busy)return;
            var val=codeBox.Text.Trim().TrimStart('#');int n;
            if(val.Length==6&&int.TryParse(val,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out n))change(n,false);
            else {ok.IsEnabled=false;codeBox.BorderBrush=warn;msg.Text="请输入 6 位十六进制颜色，例如 #168AFF。";}
        };
        all.Click+=delegate{change(rgb,true);};
        ActionButton(buttons,"还原",delegate{change(original,true);},false);
        ActionButton(buttons,"取消",delegate{w.Close();},false);
        w.Loaded+=delegate{change(rgb,false);};
        w.ShowDialog();
        Preview(0);
        if(apply){
            for(int j=0;j<profile.Count;j++)if(j==z||all.IsChecked==true)colors[j]=rgb;
            LoadProfile();Changed();
        } else engine.Configure(profile);
    }
    void Options() {
        StackPanel p;var w=Dialog("输入设置",out p);
        string selected=profile.Game;
        var only=Check(p,"仅在指定游戏位于前台时映射",profile.GameOnly);
        var scope=Desc(p,"");
        Action setScope=delegate{scope.Text=only.IsChecked==true?"仅向下面的游戏发送按键，切出时松键。":"全局模式下，点启动后立即向当前前台窗口发键。";};
        only.Click+=delegate{setScope();};setScope();
        var title=Desc(p,selected==""?"未指定目标程序":selected);
        title.MaxHeight=72;title.TextTrimming=TextTrimming.CharacterEllipsis;title.ToolTip=title.Text;
        var row=Row(p);
        ActionButton(row,"选择游戏程序",delegate{
            var dialog=new OpenFileDialog{Filter="游戏程序 (*.exe)|*.exe",Title="选择接收按键的游戏程序"};
            if(dialog.ShowDialog(w)==true){
                if(String.Equals(dialog.FileName,exe,StringComparison.OrdinalIgnoreCase)){MessageBox.Show(w,"请选择游戏的 EXE 文件。");return;}
                only.IsChecked=true;setScope();selected=dialog.FileName;title.Text=selected;title.ToolTip=selected;
            }
        },false);
        ActionButton(row,"清除目标",delegate{only.IsChecked=false;setScope();selected="";title.Text="未指定目标程序";title.ToolTip=title.Text;},false);
        row.Margin=new Thickness(0,0,0,12);
        var ms=Bar(p,"防连触",0,80,profile.ReleaseMs,cyan," ms");
        var explanation=Desc(p,"");
        Action explain=delegate{int v=(int)ms.Value;explanation.Text=v==0?"关闭时间过滤。同区的多个触点仍只算一个键。":
            "连续离开 "+v+" 毫秒才算松手。单次按键至少保持 "+(v*2)+" 毫秒。快速连打漏键时可调小。";};
        ms.ValueChanged+=delegate{explain();};explain();
        var edge=Check(p,"过滤分区边界的蹭键",profile.GuardEdges);
        Desc(p,"一根手指跨过边界时，忽略蹭到的边缘格。如果需要在两区交界处双押，请关闭此项。");
        var rev=Check(p,"左右翻转触摸方向",profile.ReverseTouch);
        var lamps=Check(p,"左右翻转灯光方向",profile.ReverseLights);
        row=Row(p);row.Margin=new Thickness(0,12,0,0);
        ActionButton(row,"应用",delegate{
            if(only.IsChecked==true&&String.IsNullOrWhiteSpace(selected)){title.Text="请先选择要接收按键的游戏程序。";title.Foreground=warn;return;}
            profile.GameOnly=only.IsChecked==true;profile.Game=selected;profile.ReleaseMs=(int)ms.Value;profile.GuardEdges=edge.IsChecked==true;
            profile.ReverseTouch=rev.IsChecked==true;profile.ReverseLights=lamps.IsChecked==true;
            Changed();w.Close();
        },true);
        ActionButton(row,"取消",delegate{w.Close();},false);
        w.ShowDialog();
    }
 }
}
