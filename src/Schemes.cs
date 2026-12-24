using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Tslp {
 internal partial class App {
    void ApplySelection(string notice) {
        Stop();Preview(0);LoadProfile();Changed();Save();Notify(notice);Refresh();
    }
    static string KeyLine(Profile p) {
        string[] names=new string[p.Count];for(int i=0;i<names.Length;i++)names[i]=p.Keys[i]==32?"空格":Label(p.Keys[i]);
        return String.Join("  ",names);
    }
    void ChooseCount() {
        StackPanel host;var w=Dialog("切换键数",out host);
        w.Width=560;
        Desc(host,"各键数独立保存。选「已保存」恢复原布局，选「新建」保留当前方案并创建同名布局。");
        var grid=new UniformGrid{Columns=4,Margin=new Thickness(-4,6,-4,8)};host.Children.Add(grid);
        int selected=0;
        var status=new TextBlock{Foreground=muted,FontSize=14,Margin=new Thickness(0,7,0,4),TextWrapping=TextWrapping.Wrap};
        host.Children.Add(status);
        Action<int> describe=delegate(int k) {
            int ix=library.Find(profile.Name,k,-1);
            var p=ix<0?Profile.Create(profile.Name,k,profile):library.Items[ix];
            status.Text=k+"K     "+String.Join(" / ",p.Widths)+"\n"+KeyLine(p);
        };
        for(int i=1;i<=16;i++){
            int k=i;
            bool current=k==profile.Count,exists=library.Find(profile.Name,k,-1)>=0;
            var tile=new StackPanel();
            tile.Children.Add(new TextBlock{Text=k+"K",FontWeight=FontWeights.Bold,FontFamily=new FontFamily("Segoe UI"),HorizontalAlignment=HorizontalAlignment.Center,FontSize=20});
            tile.Children.Add(new TextBlock{Text=current?"当前":exists?"已保存":"新建",Foreground=current?cyan:muted,FontSize=12,HorizontalAlignment=HorizontalAlignment.Center});
            var b=new Button{Content=tile,Padding=new Thickness(5,7,5,8),Margin=new Thickness(4)};
            if(current){b.Background=ColorOf(0x164450);b.BorderBrush=cyan;}
            b.MouseEnter+=delegate{describe(k);};b.GotKeyboardFocus+=delegate{describe(k);};
            b.Click+=delegate{selected=k;w.Close();};
            AutomationProperties.SetName(b,k+"K");grid.Children.Add(b);
        }
        describe(profile.Count);
        var row=Row(host);ActionButton(row,"取消",delegate{w.Close();},false);
        w.ShowDialog();
        if(selected==0||selected==profile.Count)return;
        library.SelectCount(selected);ApplySelection("已切换到 "+profile.Name+"  ·  "+profile.Count+"K，原方案已保留。");
    }

    // A new profile starts from a balanced layout. Copy keeps the complete
    // configuration. Renaming one layout never changes another saved layout.
    bool EditName(int index,bool duplicate,Window owner=null,bool create=false) {
        Profile original=library.Items[index];
        StackPanel host;var w=Dialog(create?"新建方案":duplicate?"复制方案":"重命名方案",out host);
        if(owner!=null)w.Owner=owner;
        var input=new TextBox{Text=create?"":duplicate?library.Unique(original.Name,original.Count):original.Name,
            Foreground=white,Background=ColorOf(0x10141D),BorderBrush=ColorOf(0x526176),CaretBrush=white,FontSize=17,Padding=new Thickness(10,8,10,8)};
        InputMethod.SetIsInputMethodEnabled(input,true);
        AutomationProperties.SetName(input,"方案名称");
        host.Children.Add(input);
        int k=original.Count;
        var explain=Desc(host,create?"可用游戏名、模式或自定义名称。":"当前为 "+k+"K，可使用中文、字母或数字。");
        var grid=new UniformGrid{Columns=8,Margin=new Thickness(-3,5,-3,9)};
        if(create)host.Children.Add(grid);
        var row=Row(host);
        bool done=false;
        var ok=ActionButton(row,create?"新建并使用":duplicate?"保存副本":"保存名称",delegate{
            string name=input.Text.Trim();
            if(library.Find(name,k,create||duplicate?-1:index)>=0)return;
            if(create){
                var item=Profile.Create(name,k,null);item.Brightness=original.Brightness;
                item.ReverseTouch=original.ReverseTouch;item.ReverseLights=original.ReverseLights;
                library.Add(item);
            } else if(duplicate) {
                var item=original.Copy();item.Name=name;library.Add(item);
            } else original.Name=name;
            done=true;w.Close();
        },true);
        ok.IsDefault=true;
        ActionButton(row,"取消",delegate{w.Close();},false);
        var available=new Button[16];
        Action validate=delegate{
            string name=input.Text.Trim();
            string error=name.Length<1?"请输入方案名称。":name.Length>32?"名称最多 32 个字符。":
               library.Find(name,k,create||duplicate?-1:index)>=0?"已经有同名的 "+k+"K 方案。":"";
            foreach(char ch in name)if(Char.IsControl(ch))error="名称中不能包含换行或控制符。";
            ok.IsEnabled=error=="";explain.Foreground=name==""?muted:error!=""?warn:muted;
            explain.Text=error!=""?error:(create?"将使用 "+k+"K 初始键位，可在主界面继续调整。":"只修改这套 "+k+"K 方案，保留键位和灯色。");
            if(create)for(int j=0;j<16;j++){
                available[j].Background=k==j+1?cyan:ColorOf(0x283242);
                available[j].Foreground=k==j+1?ink:white;
            }
        };
        if(create)for(int j=1;j<=16;j++){
            int n=j;
            var b=available[n-1]=new Button{Content=n+"K",Padding=new Thickness(0,8,0,8),Margin=new Thickness(2),FontSize=13};
            b.Click+=delegate{k=n;validate();};grid.Children.Add(b);
        }
        input.TextChanged+=delegate{validate();};validate();
        w.Loaded+=delegate{input.Focus();input.SelectAll();};w.ShowDialog();
        if(done)ApplySelection("当前方案  ·  "+profile.Name+"  /  "+profile.Count+"K");
        return done;
    }

    static string FileTitle(Profile p) {
        string name=p.Name;foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');
        return name+"-"+p.Count+"K.xml";
    }
    void Presets() {
        StackPanel host;var w=Dialog("方案库",out host);
        w.Width=Math.Min(660,SystemParameters.WorkArea.Width-10);
        var actions=Row(host);
        var list=new StackPanel();
        var scroll=new ScrollViewer{Content=list,MaxHeight=284,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            Margin=new Thickness(0,12,0,8),Padding=new Thickness(0,0,5,0)};
        host.Children.Add(scroll);
        var note=Desc(host,"点击一行即可切换。导出方案会去掉本机游戏路径，导入时自动保留原方案。");
        var tools=Row(host);
        ActionButton(actions,"＋  新建方案",delegate{if(EditName(library.Selected,false,w,true))w.Close();},true);
        ActionButton(actions,"复制当前",delegate{if(EditName(library.Selected,true,w))w.Close();},false);
        ActionButton(actions,"重命名",delegate{if(EditName(library.Selected,false,w))w.Close();},false);
        ActionButton(actions,"导入",delegate{
            var dialog=new OpenFileDialog{Filter="手台方案 (*.xml)|*.xml",Title="导入方案"};
            if(dialog.ShowDialog(w)!=true)return;
            try{
                var next=Profile.Load(dialog.FileName);
                next.Game="";next.GameOnly=false;next.Name=library.Unique(next.Name,next.Count);
                library.Add(next);ApplySelection("已导入 "+next.Name+"，映射范围设为全局。");w.Close();
            }catch{note.Foreground=warn;note.Text="无法读取这个文件，请选择从方案库导出的单个 XML 方案。";}
        },false);
        ActionButton(actions,"导出当前",delegate{
            var dialog=new SaveFileDialog{Filter="手台方案 (*.xml)|*.xml",FileName=FileTitle(profile),DefaultExt=".xml"};
            if(dialog.ShowDialog(w)!=true)return;
            try{
                if(String.Equals(dialog.FileName,file,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("请选择方案库以外的文件。");
                var copy=profile.Copy();copy.Game="";copy.GameOnly=false;copy.Save(dialog.FileName);note.Foreground=cyan;note.Text="已导出 "+Path.GetFileName(dialog.FileName);
            }catch(Exception ex){note.Foreground=warn;note.Text="保存失败。"+ex.Message;}
        },false);
        Button active=null;
        for(int j=0;j<library.Items.Count;j++) {
            int ix=j;bool current=ix==library.Selected;
            var item=library.Items[ix];
            var name=new TextBlock{Text=item.Name,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=350,FontSize=16,FontWeight=FontWeights.Bold,Foreground=white};
            var entry=new Grid();var lines=new StackPanel();
            var header=Row(lines);
            header.Children.Add(new TextBlock{Text=item.Count+"K",Foreground=cyan,FontSize=16,FontWeight=FontWeights.Bold,Width=50});
            header.Children.Add(name);
            var text=new TextBlock{Text=KeyLine(item)+"     ·     "+(item.GameOnly?Path.GetFileName(item.Game):"全局键盘"),Foreground=muted,FontSize=13,
                TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=415,Margin=new Thickness(0,5,0,0)};
            lines.HorizontalAlignment=HorizontalAlignment.Left;
            lines.Children.Add(text);entry.Children.Add(lines);
            entry.Children.Add(new TextBlock{Text=current?"使用中":"切换",Foreground=current?cyan:muted,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right});
            var b=new Button{Content=entry,Margin=new Thickness(0,3,0,3),Padding=new Thickness(14,10,14,10),
                HorizontalContentAlignment=HorizontalAlignment.Stretch,ToolTip=item.Name+"    "+String.Join(" / ",item.Widths)};
            if(current){b.Background=ColorOf(0x16343F);b.BorderBrush=cyan;active=b;}
            AutomationProperties.SetName(b,item.Name+" "+item.Count+"K");
            b.Click+=delegate{library.Selected=ix;ApplySelection("当前方案  ·  "+profile.Name+"  /  "+profile.Count+"K");w.Close();};
            list.Children.Add(b);
        }
        w.Loaded+=delegate{if(active!=null)active.BringIntoView();};
        ActionButton(tools,"重置当前",delegate{
            if(MessageBox.Show(w,"恢复此方案的默认分区、键位、灯色和触发设置？其他方案不变。","重置 "+profile.Name+" · "+profile.Count+"K",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
            var initial=Profile.Create(profile.Name,profile.Count,null);initial.GameOnly=profile.GameOnly;initial.Game=profile.Game;
            profile=initial;ApplySelection("已恢复当前方案的初始设置。");w.Close();
        },false);
        var remove=ActionButton(tools,"删除当前",delegate{
            if(MessageBox.Show(w,"确定删除「"+profile.Name+"」的 "+profile.Count+"K 方案？","删除方案",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            library.Remove(library.Selected);ApplySelection("已删除方案，当前为 "+profile.Name+"。");w.Close();
        },false);
        remove.Foreground=warn;remove.IsEnabled=library.Items.Count>1;
        ActionButton(tools,"关闭",delegate{w.Close();},false);w.ShowDialog();
    }
    void Help() {
        StackPanel host;var w=Dialog("使用帮助",out host);
        Desc(host,"1   将手台切换到 WinUSB 模式。关闭其他占用手台的程序。");
        Desc(host,"2   点击左上角方案名称改名，点击键数选择 1K 到 16K。点「自定义分区」划分 16 格。");
        Desc(host,"3   点击键位或色块修改。启动映射前可用「按键自检」核对输入。");
        Desc(host,"4   默认向前台窗口发键，按 F8 停止。只想在某款游戏中生效，请到「输入设置」选择游戏程序。");
        Desc(host,"5   在「方案库」新建、复制和切换方案。修改会自动保存。");
        var actions=Row(host);
        Action<string> open=delegate(string name){
            var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name);
            try{if(!File.Exists(path))throw new FileNotFoundException();System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});}
            catch{MessageBox.Show(w,"请在解压后的文件夹中查看 "+name+"。");}
        };
        ActionButton(actions,"图文说明",delegate{open("使用说明.html");},true);
        ActionButton(actions,"反馈模板",delegate{open("测试反馈.txt");},false);
        ActionButton(actions,"关闭",delegate{w.Close();},false);
        Desc(host,Product.Name+"   ·   v"+Product.Version+"   ·   WinUSB 直连");
        w.ShowDialog();
    }
 }
}
