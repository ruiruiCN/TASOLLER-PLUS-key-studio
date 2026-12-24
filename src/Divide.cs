using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tslp {
 internal partial class App {
    void Divide() {
        if(engine.Snapshot().Armed)return;
        StackPanel host;var w=Dialog("自定义分区",out host);
        w.Width=Math.Min(800,SystemParameters.WorkArea.Width-12);
        var draft=profile.Copy();int k=profile.Count;bool fixedWidth=k==1||k==16;
        bool writing=false,apply=false;
        Desc(host,fixedWidth?(k==1?"1K 使用全部 16 格，触摸任意位置都触发同一个键。":"16K 每个区恰好占一格。可以在主界面修改每格的按键和颜色。"):"拖动白色分界线，或输入 "+k+" 个区的格数。每区至少 1 格，合计 16 格。");
        const double unit=44;
        var board=new Canvas{Width=16*unit,Height=122,Background=Brushes.Transparent};
        var fit=new Viewbox{Child=board,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Margin=new Thickness(0,9,0,8)};
        host.Children.Add(fit);
        var bars=new Border[16];var grips=new Thumb[k-1];var sizes=new TextBox[k];
        var labels=new TextBlock[k];var gripsLeft=new Button[k-1];var gripsRight=new Button[k-1];
        var counts=new UniformGrid{Columns=k<=8?k:(k+1)/2};host.Children.Add(counts);
        var buttons=new UniformGrid{Columns=Math.Max(1,Math.Min(k-1,5)),Visibility=fixedWidth?Visibility.Collapsed:Visibility.Visible,Margin=new Thickness(0,4,0,4)};
        host.Children.Add(buttons);
        var total=Desc(host,"");
        var actions=Row(host);
        var ok=ActionButton(actions,"应用分区",delegate{apply=true;w.Close();},true);ok.IsDefault=true;
        int paintedMask=-1;
        Action paint=delegate{
            int mask=engine.Snapshot().Lit;
            if(mask==paintedMask)return;
            paintedMask=mask;
            for(int c=0;c<16;c++){
                int idx=draft.Layout.Zone[c];
                bars[c].Background=ColorOf(((mask&(1<<idx))!=0?draft.Down:draft.Idle)[idx]);
            }
        };
        Action<Zones,bool> show=delegate(Zones layout,bool setNumbers){
            writing=true;
            draft.Layout=layout;
            for(int i=0;i<k;i++){
                if(setNumbers)sizes[i].Text=layout.Counts[i].ToString();
                sizes[i].BorderBrush=ColorOf(0x455569);
                labels[i].Text=layout.Range(i);
                if(i<k-1){
                    Canvas.SetLeft(grips[i],layout.Starts[i+1]*unit-13);
                    gripsLeft[i].IsEnabled=layout.Counts[i]>1;
                    gripsRight[i].IsEnabled=layout.Counts[i+1]>1;
                    AutomationProperties.SetName(grips[i],"第 "+(i+1)+" 条分界线，在第 "+layout.Starts[i+1]+" 格后");
                }
            }
            writing=false;ok.IsEnabled=true;
            total.Foreground=cyan;
            total.Text="已分配 16 / 16 格     ·     "+String.Join(k<9?"  /  ":" / ",draft.Widths)+"     ·     可直接触摸手台试灯";
            engine.Configure(draft);
            paintedMask=-1;paint();
        };
        Action read=delegate{
            if(writing)return;
            int sum=0;bool valid=true;var values=new int[k];
            for(int i=0;i<k;i++){
                bool ready=Int32.TryParse(sizes[i].Text,out values[i]) && values[i]>=1 && values[i]<=17-k;
                sizes[i].BorderBrush=ready?ColorOf(0x455569):warn;
                if(!ready)valid=false;else sum+=values[i];
            }
            if(valid&&sum==16)show(new Zones(values),false);
            else {
                ok.IsEnabled=false;total.Foreground=warn;
                total.Text=!valid?"每个区请输入 1 到 "+(17-k)+" 之间的整数。灯光保留最近一次有效分区。":
                    "已分配 "+sum+" / 16 格，"+(sum<16?"还需要分配 "+(16-sum)+" 格。":"请减少 "+(sum-16)+" 格。");
            }
        };
        for(int c=0;c<16;c++){
            var number=new TextBlock{Text=(c+1).ToString("00"),FontFamily=new FontFamily("Consolas"),FontSize=14,Foreground=muted,Width=unit,TextAlignment=TextAlignment.Center};
            Canvas.SetLeft(number,c*unit);Canvas.SetTop(number,2);board.Children.Add(number);
            var bar=bars[c]=new Border{Height=60,Width=unit-4,CornerRadius=new CornerRadius(4)};
            Canvas.SetLeft(bar,c*unit+2);Canvas.SetTop(bar,34);board.Children.Add(bar);
        }
        for(int j=0;j<k;j++) {
            int i=j;
            var column=new StackPanel{Margin=new Thickness(6,0,6,4)};
            counts.Children.Add(column);
            var keyText=new TextBlock{Text=Label(profile.Keys[i]),FontWeight=FontWeights.Bold,FontSize=16,FontFamily=new FontFamily("Segoe UI"),HorizontalAlignment=HorizontalAlignment.Center};
            column.Children.Add(keyText);
            var v=sizes[i]=new TextBox{IsReadOnly=fixedWidth,FontFamily=new FontFamily("Consolas"),FontSize=20,Foreground=white,Background=ColorOf(0x10141D),CaretBrush=white,
                VerticalContentAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center,Height=40,Margin=new Thickness(0,6,0,6)};
            AutomationProperties.SetName(v,"第 "+(i+1)+" 区格数");v.TextChanged+=delegate{read();};
            v.GotKeyboardFocus+=delegate{v.SelectAll();};
            v.PreviewMouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){if(!v.IsKeyboardFocusWithin){v.Focus();e.Handled=true;}};
            column.Children.Add(v);
            labels[i]=new TextBlock{Foreground=muted,HorizontalAlignment=HorizontalAlignment.Center,FontSize=13};
            column.Children.Add(labels[i]);
        }
        for(int j=0;j<k-1;j++){
            int i=j;
            Action<int> move=delegate(int delta){show(draft.Layout.Move(i+1,draft.Layout.Starts[i+1]+delta),true);};
            var grip=grips[i]=new Thumb{Visibility=fixedWidth?Visibility.Collapsed:Visibility.Visible,Width=26,Height=90,Cursor=Cursors.SizeWE,Focusable=true,ToolTip="左右拖动或按方向键微调"};
            grip.Template=(ControlTemplate)win.FindResource("DividerGrip");
            Canvas.SetTop(grip,19);board.Children.Add(grip);
            double origin=0;
            grip.DragStarted+=delegate{grip.Focus();origin=Mouse.GetPosition(board).X-draft.Layout.Starts[i+1]*unit;};
            grip.DragDelta+=delegate{
                int requested=(int)Math.Round((Mouse.GetPosition(board).X-origin)/unit);
                if(requested!=draft.Layout.Starts[i+1])show(draft.Layout.Move(i+1,requested),true);
            };
            grip.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Left||e.Key==Key.Right){move(e.Key==Key.Left?-1:1);e.Handled=true;}
            };
            var step=Row(buttons);step.HorizontalAlignment=HorizontalAlignment.Center;
            var l=gripsLeft[i]=ActionButton(step,"←",delegate{move(-1);},false);
            step.Children.Add(new TextBlock{Text="线 "+(i+1),Foreground=muted,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)});
            var r=gripsRight[i]=ActionButton(step,"→",delegate{move(1);},false);
            foreach(var btn in new[]{l,r}){
                btn.Margin=new Thickness(2,4,2,4);btn.MinWidth=34;btn.Padding=new Thickness(7,5,7,5);
                btn.ToolTip="第 "+(i+1)+" 条分界线向"+(btn==l?"左":"右")+"移动一格";
                AutomationProperties.SetName(btn,btn.ToolTip.ToString());
            }
        }
        if(!fixedWidth)ActionButton(actions,"恢复均分",delegate{show(new Zones(Profile.Balanced(k)),true);},false);
        ActionButton(actions,"取消",delegate{w.Close();},false);
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        timer.Tick+=delegate{paint();};
        show(draft.Layout,true);timer.Start();
        try {w.ShowDialog();}finally{timer.Stop();}
        if(apply){
            profile.Layout=draft.Layout;LoadProfile();Changed();Save();
            Notify("分区已应用，触摸、键位和灯光使用相同的分界线。");
        }else engine.Configure(profile);
        lastLit=-1;Refresh();
    }
 }
}