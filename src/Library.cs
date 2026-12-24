using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace Tslp {
 public sealed class Library {
    public int Selected=0;
    public List<Profile> Items=new List<Profile>();
    [XmlIgnore] public Profile Active {get{return Items[Selected];}}
    public int Find(string name,int k,int ignore) {
        for(int i=0;i<Items.Count;i++)if(i!=ignore && Items[i].Count==k &&
            String.Equals(Items[i].Name,name,StringComparison.OrdinalIgnoreCase))return i;
        return -1;
    }
    public string Unique(string name,int k){
        string basis=String.IsNullOrWhiteSpace(name)?"我的方案":name.Trim();
        if(basis.Length>32)basis=basis.Substring(0,32).TrimEnd();
        if(Find(basis,k,-1)<0)return basis;
        for(int i=2;;i++){
            string suffix=" ("+i+")";
            int length=Math.Min(basis.Length,32-suffix.Length);
            if(length>0 && char.IsHighSurrogate(basis[length-1]))length--;
            string candidate=basis.Substring(0,length).TrimEnd()+suffix;
            if(Find(candidate,k,-1)<0)return candidate;
        }
    }
    public void Validate() {
        if(Items==null||Selected<0||Selected>=Items.Count)throw new InvalidDataException("没有可用方案。");
        for(int i=0;i<Items.Count;i++){
            Profile p=Items[i];if(p==null)throw new InvalidDataException();
            p.Validate();
            if(Find(p.Name,p.Count,i)>=0)throw new InvalidDataException("存在同名同键数方案。");
        }
    }
    public void Add(Profile p) {
        p.Validate();
        if(Find(p.Name,p.Count,-1)>=0)throw new InvalidDataException("同一键数下已经有这个名称。");
        Items.Add(p);Selected=Items.Count-1;
    }
    public void SelectCount(int k) {
        int index=Find(Active.Name,k,-1);
        if(index>=0){Selected=index;return;}
        Add(Profile.Create(Active.Name,k,Active));
    }
    public void Remove(int index) {
        if(Items.Count<=1)throw new InvalidOperationException("至少保留一套方案。");
        Items.RemoveAt(index);
        if(index<Selected)Selected--;
        if(Selected>=Items.Count)Selected=Items.Count-1;
    }
    public static Library Open(string path,string previous,out string status) {
        status="";
        if(File.Exists(path)){
            try{var db=Profile.ReadXml<Library>(path);db.Validate();return db;}
            catch {
                if(File.Exists(path+".bak")){
                    try {
                        var db=Profile.ReadXml<Library>(path+".bak");db.Validate();
                        status="方案库无法读取，已从上次备份恢复。";return db;
                    }catch{}
                }
                status="方案库无法读取，已保留原文件并加载初始方案。";
                File.Copy(path,path+".unreadable-"+DateTime.UtcNow.Ticks);
            }
        }
        var lib=new Library();
        if(!string.IsNullOrEmpty(previous)&&File.Exists(previous)){
            try{
                var p=Profile.Load(previous);
                if(p.GameOnly&&String.IsNullOrEmpty(p.Game))p.Game="KALPA CosmicSymphony.exe";
                lib.Add(p);status="已复制旧版方案。点击方案名可改名，点击键数切换布局。";
            }catch{status="旧版设置无法读取，已使用初始方案。";}
        }
        if(lib.Items.Count==0)lib.Add(new Profile());
        return lib;
    }
    public void Save(string path) {
        Validate();
        if(File.Exists(path)){
            bool usable=false;
            try{var old=Profile.ReadXml<Library>(path);old.Validate();usable=true;}catch{}
            if(usable)File.Copy(path,path+".bak",true);
        }
        Profile.WriteXml(path,this);
    }
 }
}