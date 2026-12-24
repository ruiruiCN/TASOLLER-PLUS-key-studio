using System;
using System.IO;
using System.Xml.Serialization;

namespace Tslp {
 internal sealed class Zones {
    public readonly int[] Starts,Zone=new int[16],Counts;
    public Zones(int[] values) {
        if(values==null || values.Length<1 || values.Length>16)throw new InvalidDataException("分区数量应在 1 到 16 之间。");
        Starts=new int[values.Length+1];
        Counts=(int[])values.Clone();
        for(int i=0;i<Counts.Length;i++) {
            if(Counts[i]<1 || Counts[i]>17-Counts.Length || Starts[i]+Counts[i]>16)throw new InvalidDataException("每区至少一格，合计 16 格。");
            Starts[i+1]=Starts[i]+Counts[i];
            for(int col=Starts[i];col<Starts[i+1];col++)Zone[col]=i;
        }
        if(Starts[Counts.Length]!=16)throw new InvalidDataException("分区合计必须为 16 格。");
    }
    public bool SameAs(Zones other) {
        if(other==null || Counts.Length!=other.Counts.Length)return false;
        for(int i=1;i<Counts.Length;i++)if(Starts[i]!=other.Starts[i])return false;
        return true;
    }
    public string Range(int i) {
        int a=Starts[i]+1,b=Starts[i+1];
        return (a==b?a.ToString():a+"–"+b)+" 格";
    }
    public Zones Move(int edge,int target) {
        if(edge<1||edge>=Counts.Length)throw new ArgumentOutOfRangeException("edge");
        int n=Math.Max(Starts[edge-1]+1,Math.Min(Starts[edge+1]-1,target));
        int[] next=(int[])Counts.Clone();
        next[edge-1]=n-Starts[edge-1];
        next[edge]=Starts[edge+1]-n;
        return new Zones(next);
    }
 }
 public sealed class Profile {
    public string Name="我的方案";
    [XmlIgnore] public int Count {get{return Layout.Counts.Length;}}
    [XmlIgnore] public int All {get{return (1<<Count)-1;}}
    public static int[] Balanced(int n) {
        if(n<1 || n>16)throw new ArgumentOutOfRangeException("n");
        var a=new int[n];
        for(int i=0;i<n;i++)a[i]=(16*(i+1)+n/2)/n-(16*i+n/2)/n;
        return a;
    }
    static readonly string[] KeyRows={
        "", " ", "FJ", "F J", "DFJK", "DF JK", "SDFJKL", "SDF JKL", "ASDFJKL;", "ASDF JKL;",
        "QWERTYUIOP", "QWERT YUIOP", "QWERASDFJKL;", "QWERASDF JKL;", "QWERASDFUIOJKL", "QWERASDF UIOJKL", "QWERASDFUIOPJKL;"
    };
    static readonly int[] Palette={0x168AFF,0x00D991,0xFFAF27,0xA660FF,0xFF407F,0x00CCEF,0xFF7139,0x91DB41,
        0x5E69FF,0xE456E9,0x23D4B8,0xFFCF51,0x528FFF,0xFF6766,0xA6EA53,0xA588FF};
    public static Profile Create(string name,int n,Profile source) {
        var p=new Profile{Name=name,Widths=Balanced(n),Keys=new int[n],Idle=new int[n],Down=new int[n]};
        if(source!=null){
            p.Brightness=source.Brightness;p.Threshold=source.Threshold;p.ReleaseMs=source.ReleaseMs;
            p.GameOnly=source.GameOnly;p.Game=source.Game;p.GuardEdges=source.GuardEdges;
            p.ReverseLights=source.ReverseLights;p.ReverseTouch=source.ReverseTouch;
        }
        for(int i=0;i<n;i++){
            char ch=KeyRows[n][i];
            p.Keys[i]=ch==';'?186:(int)ch;
            p.Idle[i]=Palette[i];p.Down[i]=0xFFFFFF;
            if(source!=null){
                int old=source.Layout.Zone[p.Layout.Starts[i]+(p.Layout.Counts[i]-1)/2];
                if(source.Count>=n)p.Idle[i]=source.Idle[old];
                p.Down[i]=source.Down[old];
            }
        }
        p.Validate();return p;
    }
    internal Zones Layout=new Zones(new[]{3,3,4,3,3});
    public int[] Widths {
        get{return (int[])Layout.Counts.Clone();}
        set{Layout=new Zones(value);}
    }
    public bool GameOnly=false;
    public int[] Idle = {0x168AFF,0x00D991,0xFFAF27,0xA660FF,0xFF407F};
    public int[] Down = {0xFFFFFF,0xFFFFFF,0xFFFFFF,0xFFFFFF,0xFFFFFF};
    public int[] Keys = {68,70,32,74,75};
    public int Brightness=48, Threshold=10, ReleaseMs=22;
    public bool GuardEdges=true;
    public bool ReverseTouch=false, ReverseLights=false;
    public string Game="";
    public Profile Copy() {
        var p=(Profile)MemberwiseClone();
        p.Idle=(int[])Idle.Clone();p.Down=(int[])Down.Clone();p.Keys=(int[])Keys.Clone();
        return p;
    }
    public void Validate() {
        if(String.IsNullOrWhiteSpace(Name)||Name.Length>32||Name.Trim()!=Name)throw new InvalidDataException("方案名称应为 1 到 32 个字符。");
        foreach(char ch in Name)if(Char.IsControl(ch))throw new InvalidDataException("名称中不能包含换行或控制符。");
        if(Idle==null || Down==null || Keys==null || Idle.Length!=Count || Down.Length!=Count || Keys.Length!=Count ||
           Brightness<0 || Brightness>100 || Threshold<1 || Threshold>100 || ReleaseMs<0 || ReleaseMs>80 || Game==null)
            throw new InvalidDataException();
        for(int i=0;i<Count;i++) {
            if(Idle[i]<0 || Idle[i]>0xFFFFFF || Down[i]<0 || Down[i]>0xFFFFFF || !Allowed(Keys[i]) || Array.IndexOf(Keys,Keys[i])!=i)
                throw new InvalidDataException();
        }
    }
    public static bool Allowed(int k) {
        return k==32 || (k>=48 && k<=57) || (k>=65 && k<=90) || (k>=37 && k<=40) ||
               (k>=186 && k<=192) || (k>=219 && k<=222) || k==226;
    }
    public static Profile Load(string path) {
        if(!File.Exists(path))return new Profile();
        var p=ReadXml<Profile>(path);p.Validate();return p;
    }
    public void Save(string path) {
        Validate();WriteXml(path,this);
    }
    internal static T ReadXml<T>(string path) {
        var settings=new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8388608};
        using(var f=File.OpenRead(path))
        using(var xml=System.Xml.XmlReader.Create(f,settings))return (T)new XmlSerializer(typeof(T)).Deserialize(xml);
    }
    internal static void WriteXml<T>(string path,T value) {
        path=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(path));
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var f=File.Create(tmp))new XmlSerializer(typeof(T)).Serialize(f,value);
            if(File.Exists(path))File.Replace(tmp,path,null);
            else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
 }

 public static class Panel {
    public static int Input(byte[] data,Profile p,out uint cells,out int peak) {
        int mask=0;cells=0;peak=0;
        for(int i=0;i<32;i++) {
            int value=data[i]; if(value>peak)peak=value;
            if(value<p.Threshold)continue;
            int col=p.ReverseTouch ? i/2 : 15-i/2;
            cells|=1u<<(2*col+(i&1));
            mask|=1<<p.Layout.Zone[col];
        }
        return mask;
    }
    // The internal B,R,G buffer is converted to R,G,B by DirectUsb.Encode. Addresses alternate between a key and a separator.
    public static void Paint(Profile p,int mask,byte[] led) {
        for(int i=0;i<31;i++) {
            int pos=p.ReverseLights?i:30-i;
            int z=p.Layout.Zone[pos/2];
            int c=(mask & (1<<z))!=0?p.Down[z]:p.Idle[z];
            if(z!=p.Layout.Zone[(pos+1)/2])c=0;
            led[i*3]=(byte)(((c&255)*p.Brightness+50)/100);
            led[i*3+1]=(byte)(((c>>16)*p.Brightness+50)/100);
            led[i*3+2]=(byte)((((c>>8)&255)*p.Brightness+50)/100);
        }
        led[93]=led[94]=led[95]=0;
    }
 }
 // A single contiguous touch across a zone border often spills into the first
 // cell on the other side. Only suppress edge-only spill; keep separated chords.
 public sealed class EdgeGuard {
    int previous;
    int suppressedColumns;
    public void Clear(){previous=suppressedColumns=0;}
    public int Apply(int raw,uint cells,byte[] data,Profile p) {
        if(!p.GuardEdges){Clear();return raw;}
        int result=raw;
        int columns=0;
        for(int j=0;j<16;j++)if(On(cells,j))columns|=1<<j;
        // A trailing contact on the wrong side must not become a new tap
        // when the main finger leaves first. Clear the latch on lift or entry.
        suppressedColumns&=columns;
        for(int z=0;z<p.Count;z++) {
            int span=(1<<p.Layout.Starts[z+1])-(1<<p.Layout.Starts[z]);
            if((columns&span&~suppressedColumns)!=0)suppressedColumns&=~span;
            else if((columns&span)!=0)result&=~(1<<z);
        }
        for(int z=0;z<p.Count-1;z++) {
            int left=1<<z,right=left<<1;
            if((result&(left|right))!=(left|right))continue;
            // A one-column zone has no interior to distinguish from a spill.
            // Keep its only playable column available for chords.
            if(p.Layout.Counts[z]==1 || p.Layout.Counts[z+1]==1)continue;
            int b=p.Layout.Starts[z+1];
            if(!On(cells,b-1)||!On(cells,b))continue;
            bool leftInside=false,rightInside=false;
            for(int j=p.Layout.Starts[z];j<b-1;j++)leftInside|=On(cells,j);
            for(int j=b+1;j<p.Layout.Starts[z+2];j++)rightInside|=On(cells,j);
            if(leftInside&&rightInside)continue;
            if((previous&(left|right))==(left|right))continue;
            bool keepRight=rightInside || (!leftInside && ((previous&right)!=0 ||
                ((previous&left)==0 && Pressure(data,p,b)>Pressure(data,p,b-1))));
            if(keepRight){result&=~left;suppressedColumns|=1<<(b-1);}
            else {result&=~right;suppressedColumns|=1<<b;}
        }
        previous=result;return result;
    }
    static bool On(uint cells,int col){return ((cells>>(col*2))&3)!=0;}
    static int Pressure(byte[] data,Profile p,int col) {
        int i=2*(p.ReverseTouch?col:15-col);
        return Math.Max(data[i],data[i+1]);
    }
 }
 public sealed class TouchFilter {
    readonly long[] release=new long[16],minimum=new long[16],light=new long[16];
    int previous;
    public int Active, Lit;
    public void Clear(){previous=Active=Lit=0;Array.Clear(release,0,16);Array.Clear(light,0,16);Array.Clear(minimum,0,16);}
    public void Sample(int raw,long now,int linger) {
        int last=Active;Active=Lit=0;
        for(int i=0;i<release.Length;i++) {
            int bit=1<<i;
            if((raw&bit)!=0){
                if((last&bit)==0)minimum[i]=now+2*linger;
                light[i]=now+55;
            } else if((previous&bit)!=0)release[i]=now+linger;
            if((raw&bit)!=0 || now<release[i] || now<minimum[i]) Active|=bit;
            if((Active&bit)!=0 || now<light[i]) Lit|=bit;
        }
        previous=raw;
    }
 }
}
