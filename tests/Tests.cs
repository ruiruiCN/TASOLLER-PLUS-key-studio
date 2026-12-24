using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using Tslp;
class Tests {
 class Fake:IKeyboard {
    public bool front=true;
    public List<int> events=new List<int>();
    public bool Focused(string ignored){return front;}
    public bool Send(int[] keys,int from,int to,out int actual) {
        for(int i=0;i<keys.Length;i++)if(((from^to)&(1<<i))!=0)events.Add(((to&(1<<i))==0?-1:1)*keys[i]);
        actual=to;return true;
    }
 }
 static int assertions;
 static void Assert(bool ok,string why) {assertions++;if(!ok)throw new Exception(why);}
 static Profile p=new Profile();
 static TouchFilter filter=new TouchFilter();
 static EdgeGuard guard=new EdgeGuard();
 static Fake sink=new Fake();
 static Mapper mapper=new Mapper(sink);
 static void Sample(int ms,params int[] columns) {
    var b=new byte[32];
    foreach(int col in columns)b[2*(16-col)]=35;
    uint cells;int peak;int raw=Panel.Input(b,p,out cells,out peak);
    filter.Sample(guard.Apply(raw,cells,b,p),ms,p.ReleaseMs);
    mapper.Tick(filter.Active,p.Game);
 }
 static void Expect(string name,params int[] expected) {
    string events=String.Join(",",sink.events);Assert(events==String.Join(",",expected),name+" got "+events);
    Console.WriteLine("PASS "+name+" -> "+events);sink.events.Clear();
 }
 static void Mapping() {
    mapper.Start(p,0);
    Sample(0,1,2);Sample(8,2,3);Sample(14);Sample(30,1);Sample(39,1,2,3);Sample(48);Sample(69);
    Expect("D only, 1+2, glide, 16ms gap",68);
    Sample(70);Expect("D release",-68);
    Sample(90,4,5);Sample(92);Sample(117,5);Sample(120,4);Sample(133,4,5,6);Sample(135);Sample(157);
    Expect("F only, 4+5 plus rapid chatter",70,-70);
    Sample(200,7,8,9,10);Sample(220,9);Sample(1000,10);Sample(1001);Sample(1023);
    Expect("one SPACE throughout long hold",32,-32);
    Sample(1100,1,5,9,12,16);Sample(1110,1,5,9,12,16);Sample(1160);Sample(1182);
    Expect("five-zone chord",68,70,32,74,75,-68,-70,-32,-74,-75);
    Sample(1200,2,3,4);Sample(1230,3,4);Sample(1240,4);Sample(1250);Sample(1272);Expect("boundary spill",68,-68);
    Sample(1300,4,5);Sample(1360);Sample(1382);Sample(1400,4,5);Sample(1450);Sample(1472);
    Expect("real repeated F after full release",70,-70,70,-70);
    Sample(1500,16);sink.front=false;Sample(1501,16);sink.front=true;Sample(1502,16);Sample(1600);Sample(1622);
    Sample(1700,16);mapper.Stop();Expect("focus loss, no stuck or carried holds",75,-75,75,-75);
    filter.Clear();guard.Clear();mapper.Start(p,0);
    Sample(1800,4,5);Sample(1803,3,4,5);Sample(1810,3);Sample(1818);Sample(1860);
    Expect("reverse spill with trailing contact",70,-70);
    Sample(1900,3,4);Sample(1920,4);Sample(1923,4,5);Sample(1990);Sample(2020);
    Expect("deliberate crossing clears edge latch",68,70,-68,-70);
    p.GuardEdges=false; filter.Clear();mapper.Start(p,0);Sample(2100,3,4);mapper.Stop();Expect("independent boundary mode",68,70,-68,-70);
    p=new Profile();
    for(int i=0;i<32;i++) {
        var b=new byte[32];uint c;int v;
        b[i]=9;Assert(Panel.Input(b,p,out c,out v)==0,"threshold");
        b[i]=10;int z=p.Layout.Zone[15-i/2];Assert(Panel.Input(b,p,out c,out v)==(1<<z),"cell "+i);
    }
    for(int pattern=0;pattern<65536;pattern++) {
        var b=new byte[32];int expected=0;uint c;int v;
        for(int i=0;i<16;i++)if((pattern&(1<<i))!=0) {
            b[30-i*2]=90;b[31-i*2]=34;
            expected|=i<3?1:i<6?2:i<10?4:i<13?8:16;
        }
        Assert(Panel.Input(b,p,out c,out v)==expected,"pattern "+pattern);
    }
    Console.WriteLine("PASS 32 contacts and all 65536 column combinations before edge suppression");
 }
 static void Layouts(){
    int layouts=0;
    var sample=new Profile{Brightness=100};
    for(int a=1;a<13;a++)for(int b=1;b<14-a;b++)for(int c=1;c<15-a-b;c++)for(int d=1;d<16-a-b-c;d++){
        sample.Widths=new[]{a,b,c,d,16-a-b-c-d};layouts++;
        var led=new byte[96];
        Panel.Paint(sample,0,led);
        int z=0;var w=sample.Widths;int bound=w[0];
        for(int col=0;col<16;col++){
            if(col==bound)bound+=w[++z];
            var data=new byte[32];data[(15-col)*2]=44;int peak;uint cells;
            Assert(Panel.Input(data,sample,out cells,out peak)==(1<<z),"new input zone");
            int pos=(15-col)*6;
            Assert(((led[pos+1]<<16)|(led[pos+2]<<8)|led[pos])==sample.Idle[z],"new LED zone");
            if(col>0)Assert((led[pos+3]==0 && led[pos+4]==0 && led[pos+5]==0)==(bound-w[z]==col),"gap");
        }
        for(int cut=1;cut<=4;cut++){
            Assert(sample.Layout.Move(cut,-20).Counts[cut-1]==1,"left clamp");
            Assert(sample.Layout.Move(cut,100).Counts[cut]==1,"right clamp");
        }
    }
    Assert(layouts==1365,"expected all layouts");
    var tmp=Path.GetTempFileName();
    try{
        sample.Widths=new[]{1,2,6,5,2};sample.Save(tmp);
        var again=Profile.Load(tmp);Assert(again.Layout.SameAs(sample.Layout),"custom width persistence");
        string old=File.ReadAllText(tmp);int start=old.IndexOf("<Widths>");int end=old.IndexOf("</Widths>")+9;
        File.WriteAllText(tmp,old.Remove(start,end-start).Replace("<GameOnly>false</GameOnly>",""));
        var oldP=Profile.Load(tmp);Assert(oldP.Layout.SameAs(new Profile().Layout)&&!oldP.GameOnly,"upgrade v1.0");
        try{sample.Widths=new[]{1,2,3,4,5};Assert(false,"invalid widths");}catch(InvalidDataException){}
    }finally{File.Delete(tmp);}
    Console.WriteLine("PASS all 1365 layouts, touch, LEDs, dividers, XML round-trip and v1.0 upgrade");
 }
 static void AllCounts() {
    var stock=new Profile[17];
    var keys=new Fake();var m=new Mapper(keys);
    for(int n=1;n<=16;n++) {
        var item=stock[n]=Profile.Create("新方案",n,null);
        item.Brightness=100;
        Assert(item.Count==n && item.Keys.Length==n,"count");
        m.Start(item,0);m.Tick(item.All,null);m.Tick(item.All,null);m.Tick(0,null);
        Assert(keys.events.Count==2*n&&m.Held==0,"N-key chord");keys.events.Clear();m.Stop();
        for(int j=0;j<n;j++)Assert(item.Layout.Counts[j]>=16/n&&item.Layout.Counts[j]<=(16+n-1)/n,"balance");
    }
    Assert(String.Join(",",stock[5].Widths)=="3,3,4,3,3","5k default");
    byte[] data=new byte[32],led=new byte[96];
    for(int dividers=0;dividers<32768;dividers++){
        int start=0;var sizes=new List<int>();int[] expected=new int[16];
        for(int col=0;col<16;col++){
            expected[col]=sizes.Count;
            if(col==15||(dividers&(1<<col))!=0){sizes.Add(col+1-start);start=col+1;}
        }
        var item=stock[sizes.Count];item.Widths=sizes.ToArray();
        int mask=dividers% (item.All+1);
        Panel.Paint(item,mask,led);
        for(int col=0;col<16;col++){
            int target=expected[col];uint cell;int peak,ix=(15-col)*2;
            data[ix]=100;data[ix+1]=80;
            int on=Panel.Input(data,item,out cell,out peak);
            data[ix]=data[ix+1]=0;
            Assert(on==(1<<target)&&cell==(3u<<(2*col)),"dynamic input");
            int pos=ix*3;
            int color=((mask&(1<<target))==0?item.Idle:item.Down)[target];
            Assert(((led[pos+1]<<16)|(led[pos+2]<<8)|led[pos])==color,"dynamic color");
            if(col>0)Assert((led[pos+3]==0&&led[pos+4]==0&&led[pos+5]==0)==(expected[col-1]!=target),"dynamic divider");
        }
    }
    Console.WriteLine("PASS 1K-16K, all 32768 partitions, 32 touch cells, LED identity + boundaries, multi-key holds");
 }
 static void Storage(){
    string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".xml"),old=path+".v1";
    try{
        string status;var db=Library.Open(path,null,out status);
        Assert(db.Active.Count==5 && db.Active.Brightness==48 && db.Items.Count==1,"clean install");
        var p=new Profile{Brightness=82,Widths=new[]{2,4,4,4,2}};
        p.Save(old);db=Library.Open(path,old,out status);
        Assert(db.Active.Brightness==82 && db.Active.Widths[0]==2,"v1 migration");
        db.Active.Name="星轨 练习";db.Active.Keys[0]=65;db.Active.Down[0]=0x123456;
        for(int i=1;i<=16;i++)db.SelectCount(i);
        Assert(db.Items.Count==16,"same-name modes");
        db.SelectCount(5);Assert(db.Active.Keys[0]==65&&db.Active.Down[0]==0x123456&&db.Active.Widths[0]==2,"restore original");
        var clone=db.Active.Copy();clone.Name=db.Unique(clone.Name,5);clone.Keys[0]=66;
        db.Add(clone);db.Save(path);
        db=Library.Open(path,null,out status);
        Assert(db.Active.Name=="星轨 练习 (2)"&&db.Active.Keys[0]==66 && db.Items.Count==17,"storage");
        db.Remove(db.Selected);db.SelectCount(5);
        Assert(db.Active.Keys[0]==65,"independent copy");
        db.Save(path);File.WriteAllText(path,"invalid xml");var recovered=Library.Open(path,null,out status);
        Assert(recovered.Items.Count==17 && status.Length>0,"restore backup");
        Console.WriteLine("PASS migration, non-ASCII names, copy, 16 profile variants, backup recovery");
    }finally{foreach(var f in new[]{path,path+".bak",old})if(File.Exists(f))File.Delete(f);}
 }
 static void Colors() {
    p.Brightness=100;
    for(int z=0;z<5;z++){p.Idle[z]=0x010203+z;p.Down[z]=0x708090+z;}
    for(int mask=0;mask<32;mask++) {
        byte[] b=new byte[96];Panel.Paint(p,mask,b);
        var packet=new byte[114]; DirectUsb.Encode(b,packet);
        Assert(packet[0]==0x44&&packet[1]==0x4C&&packet[2]==2,"DL2 header");
        for(int j=96;j<114;j++)Assert(packet[j]==0,"side LEDs off");
        for(int i=0;i<31;i++) {
            int z=p.Layout.Zone[(30-i)/2];int value=(b[3*i+1]<<16)+(b[3*i+2]<<8)+b[3*i];
            int expected=(i==5||i==11||i==19||i==25)?0:(mask&(1<<z))!=0?p.Down[z]:p.Idle[z];
            Assert(value==expected,"LED "+i);
            Assert(((packet[3+3*i]<<16)|(packet[4+3*i]<<8)|packet[5+3*i])==value,"WinUSB packaging");
        }
    }
    p.Brightness=0;byte[] dark=new byte[96];Panel.Paint(p,31,dark);foreach(var c in dark)Assert(c==0,"blackout");
    Console.WriteLine("PASS all LED combinations, direction, separator and blackout");
    string tmp=Path.GetTempFileName();
    try {p.Save(tmp);var p2=Profile.Load(tmp);Assert(p2.Down[4]==p.Down[4]&&p2.Brightness==0,"save/load");
        p2.Keys[0]=70;try{p2.Validate();Assert(false,"duplicates");}catch(InvalidDataException){}
    } finally{File.Delete(tmp);}
    Assert(Marshal.SizeOf(typeof(WindowsKeyboard.NativeInput))==28,"x86 struct");
    Assert(WindowsKeyboard.Match(@"D:\Games\ExampleGame.exe","ExampleGame.exe"),"game target");
    Assert(!WindowsKeyboard.Match(@"D:\Games\ExampleGame.exe",@"C:\Other\ExampleGame.exe"),"game target exclusion");
    foreach(var k in new[]{68,70,32,74,75,37}){
        var rec=WindowsKeyboard.Record(k,true);
        Assert(rec.scan!=0&&rec.vk==0&&(rec.flags&8)==8,"scancode");
        Assert(WindowsKeyboard.Record(k,false).flags==rec.flags+2,"release");}
    Console.WriteLine("PASS profile round trip, duplicate keys, foreground match and scancodes");
 }
 public static int Main(string[] args){try{return Run(args);}catch(Exception ex){Console.WriteLine(ex.GetType()+" "+ex.Message);return 1;}}
 static int Run(string[] args){
    if(args.Length==1 && args[0]=="--device")return Device.Run();
    Mapping();Colors();Layouts();AllCounts();Storage();
    Assert(Device.Explain(DirectUsb.OpenError(5)).Contains("错误 5"),"access denied message");
    Assert(Device.Explain(DirectUsb.OpenError(32)).Contains("错误 32"),"sharing violation message");
    Assert(DirectUsb.OpenError(999)==16,"unknown WinUSB error");
    Console.WriteLine("PASS device access and sharing error messages");
    if(args.Length>0){
        using(var engine=new Engine(Path.GetFullPath(args[0]),new Profile(),new Fake())) {
            for(int i=0;i<2;i++){
                engine.Connect();Thread.Sleep(1700);
                var s=engine.Snapshot();Console.WriteLine("connected="+s.Connected+" rate="+s.Rate+" error="+s.Error);
                Assert(s.Connected&&s.Rate>100,"hardware input");
                if(i==0)for(int n=0;n<5;n++){engine.SetPreview(1<<n);Thread.Sleep(250);}
                engine.SetPreview(0);Thread.Sleep(150);engine.Disconnect();Thread.Sleep(500);
                Assert(!engine.Snapshot().Busy,"disconnect");
            }
        }
    }
    Console.WriteLine("PASS "+assertions+" assertions");return 0;
 }
}
