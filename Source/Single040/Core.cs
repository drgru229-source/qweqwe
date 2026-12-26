using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Ghost {
internal sealed class Tweak {
 public string Id, Group, Scope, Rec, Name, Effect;
 public int Risk;
 public string Area => Scope=="M"?"Весь ПК":"Мой профиль";
 public string Rating => Rec=="yes"?"рекомендует":Rec=="limited"?"с оговорками":"не рекомендует";
 public static List<Tweak> Load(){
  using var reader=new StreamReader(Activation.Resource("Catalog"));
  var list=new List<Tweak>();
  while(reader.ReadLine() is string line){
   var d=line.Split('|');
   list.Add(new Tweak{Id=d[0],Group=d[1],Scope=d[2],Rec=d[3],Risk=int.Parse(d[4]),Name=d[5],Effect=d[6]});
  }
  return list;
 }
}
internal sealed class Plan {
 public readonly List<Tweak> All=Tweak.Load();
 public readonly Dictionary<string,bool> Map=new();
 public IEnumerable<Tweak> Selected => All.Where(t=>Map.ContainsKey(t.Id));
 public void Set(Tweak t,bool? flag){
  if(!All.Contains(t)) throw new InvalidOperationException("Неизвестный параметр.");
  if(flag==false && !CanReverse(t.Id))
   throw new InvalidOperationException("Обратное действие недоступно для "+t.Id+".");
  if(flag.HasValue) Map[t.Id]=flag.Value; else Map.Remove(t.Id);
 }
 public static Dictionary<string,bool> Parse(string text){
  var result=new Dictionary<string,bool>();
  foreach(string line in text.Split('\n')){
   var s=line.Trim().TrimStart('\ufeff'); if(s==""||s.StartsWith("#"))continue;
   var d=s.Split('\t',';').Select(x=>x.Trim()).ToArray();
   if(d.Length<2||!(d[1]=="+"||d[1]=="-"))throw new InvalidDataException("Неверная строка CFG. План сохранён без изменений.");
   var key=d[0].ToUpperInvariant();
   if(result.ContainsKey(key))throw new InvalidDataException("Повтор ID в файле. Проверьте конфигурацию.");
   result.Add(key,d[1]=="+");
  }
  return result;
 }
 public static bool CanReverse(string id)=>!new[]{"C106","C212","M026","M027"}.Contains(id);
 public int Read(string text){
  var tmp=new Dictionary<string,bool>(); int skipped=0;
  foreach(var pair in Parse(text)){
   var t=All.Find(x=>x.Id==pair.Key);
   if(t==null||!pair.Value&&!CanReverse(t.Id)){skipped++;continue;}
   tmp.Add(t.Id,pair.Value);
  }
  if(tmp.Count==0) throw new InvalidDataException("Нет доступных параметров. Пропущено строк: "+skipped);
  Map.Clear(); foreach(var kv in tmp)Map.Add(kv.Key,kv.Value);
  return skipped;
 }
 public string Cfg(){
  if(Map.Count==0||Selected.Count()!=Map.Count||Selected.Any(t=>!Map[t.Id]&&!CanReverse(t.Id)))throw new InvalidOperationException("Проверьте состав плана.");
  var b=new StringBuilder("# GhostInput 0.3\r\n");
  foreach(var t in Selected) b.Append(t.Id).Append('\t').Append(Map[t.Id]?"+":"-").Append("\r\n");
  return b.ToString();
 }
 public IEnumerable<Tweak> Filter(string q,string group,string area,int risk,bool selectedOnly,bool localOnly){
  string[] terms=q.ToLowerInvariant().Replace('ё','е').Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
  return All.Where(t=>(group==""||group==t.Group)&&(area==""||area==t.Scope)
    &&(risk<0||Math.Min(2,t.Risk)==risk)&&(!selectedOnly||Map.ContainsKey(t.Id))
    
    &&terms.All(w=>(t.Id+" "+t.Name+" "+t.Group+" "+t.Effect).ToLowerInvariant().Replace('ё','е').Contains(w)));
 }
}
internal static class Engine {public static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GhostInput");}
internal sealed class Native {
 public readonly GameLogic logic;
 public Dictionary<string,Profile> Profiles=new();
 public Dictionary<string,string> Off=new();
 static string Encode(string s)=>int.TryParse(s,out var n)?"D"+n.ToString("x8"):"S"+s;
 public Native(IGameStore store){
  logic=new GameLogic(store);logic.Profiles.Clear();
  using var read=new StreamReader(Activation.Resource("Native"));
  while(read.ReadLine() is string line){
   var d=line.Split('|');var id=d[0];
   var p=new Profile{Count=1,Id=id[0]*1000+int.Parse(id.Substring(1)),Name=id};
   p.Items.Add(new RegItem{Path=d[1],Key=d[2],Target=Encode(d[3])});
   Profiles.Add(id,p);Off[id]=Encode(d[4]);logic.Profiles.Add(p);
  }
 }
 public bool? Current(string id){
  if(!Profiles.TryGetValue(id,out var p))return null;
  var r=p.Items[0];var value=logic.Db.Read(r);
  if(value==r.Target)return true;
  return value==Off[id]?(bool?)false:null;
 }
 Profile Opposite(string id){
  var p=Profiles[id];var r=p.Items[0];
  return new Profile{Count=1,Id=-p.Id,Name=id,Items={new RegItem{Path=r.Path,Key=r.Key,Target=Off[id]}}};
 }
 public bool Saved(string id)=>logic.Db.Saved(Profiles[id])!=null||logic.Db.Saved(Opposite(id))!=null;
 public void Restore(string id){
  var p=Profiles[id];
  if(logic.Db.Saved(p)!=null){logic.Undo(p);return;}
  var off=Opposite(id);logic.Profiles.Add(off);
  try{logic.Undo(off);}finally{logic.Profiles.Remove(off);}
 }
 public void Change(string id,bool enabled){
  if(Current(id)==enabled)return;
  if(Saved(id)){Restore(id);if(Current(id)==enabled)return;}
  if(enabled){logic.Apply(Profiles[id]);return;}
  var off=Opposite(id);var p=Profiles[id];
  logic.Profiles.Remove(p);logic.Profiles.Add(off);
  try{logic.Apply(off);}finally{logic.Profiles.Remove(off);logic.Profiles.Add(p);}
 }
}
}
