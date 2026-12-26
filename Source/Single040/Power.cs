using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Ghost {
internal sealed class PlanSetting {
 public Guid Sub,Key;
 public uint Ac,Dc;
 public string Title;
 public uint Value(bool battery)=>battery?Dc:Ac;
}
internal sealed class PowerPreset {
 public string CopyTitle=>Title=="Ghost Boost"?Title:"GhostInput · "+Title;
 public Guid Id;
 public string Title;
 public readonly List<PlanSetting> Items=new();
 static readonly Lazy<List<PowerPreset>> Plans=new Lazy<List<PowerPreset>>(Read);
 internal static List<PowerPreset> All=>Plans.Value;
 static List<PowerPreset> Read(){
  var list=new List<PowerPreset>();
  var names=new Dictionary<Guid,string>();
  using var map=new StreamReader(Bundle.Resource("Names"));
  while(map.ReadLine() is string line){
   var d=line.Split('|');names[Guid.Parse(d[0])]=d[1];
  }
  using var data=new StreamReader(Bundle.Resource("Plans"));
  while(data.ReadLine() is string row){
   var d=row.Split('|');
   if(row.StartsWith("!"))list.Add(new PowerPreset{Id=Guid.Parse(d[0].Substring(1)),Title=d[1]});
   else{
    var key=Guid.Parse(d[1]);
    list.Last().Items.Add(new PlanSetting{Sub=Guid.Parse(d[0]),Key=key,Title=names.TryGetValue(key,out var text)?text:d[1],Ac=Convert.ToUInt32(d[2],16),Dc=Convert.ToUInt32(d[3],16)});
   }
  }
  return list;
 }
 public uint Get(string prefix,bool battery)=>Items.First(s=>s.Key.ToString().StartsWith(prefix,StringComparison.Ordinal)).Value(battery);
 const string Path=@"Software\GhostInput\Power";
 public Guid Copy{
  get{using var k=Registry.CurrentUser.OpenSubKey(Path);return Guid.TryParse(k?.GetValue(Id.ToString()) as string,out Guid guid)?guid:Guid.Empty;}
  set{using var k=Registry.CurrentUser.CreateSubKey(Path);k.SetValue(Id.ToString(),value.ToString());}
 }
 public bool MatchesId(Guid active)=>active!=Guid.Empty&&(active==Id||active==Copy);
}
internal static class PowerApi {
 const string Lib="powrprof.dll";
 [DllImport(Lib)] static extern uint PowerGetActiveScheme(IntPtr root,out IntPtr ptr);
 [DllImport(Lib)] static extern uint PowerDuplicateScheme(IntPtr root,ref Guid source,ref IntPtr destination);
 [DllImport(Lib)] static extern uint PowerSetActiveScheme(IntPtr root,ref Guid scheme);
 [DllImport(Lib)] static extern uint PowerDeleteScheme(IntPtr root,ref Guid scheme);
 [DllImport(Lib)] static extern uint PowerReadFriendlyName(IntPtr root,ref Guid scheme,IntPtr sub,IntPtr key,byte[] buf,ref uint length);
 [DllImport(Lib)] static extern uint PowerWriteFriendlyName(IntPtr root,ref Guid scheme,IntPtr sub,IntPtr key,byte[] buf,uint length);
 [DllImport(Lib)] static extern uint PowerReadACValueIndex(IntPtr root,ref Guid scheme,ref Guid sub,ref Guid setting,out uint value);
 [DllImport(Lib)] static extern uint PowerReadDCValueIndex(IntPtr root,ref Guid scheme,ref Guid sub,ref Guid setting,out uint value);
 [DllImport(Lib)] static extern uint PowerWriteACValueIndex(IntPtr root,ref Guid scheme,ref Guid sub,ref Guid setting,uint value);
 [DllImport(Lib)] static extern uint PowerWriteDCValueIndex(IntPtr root,ref Guid scheme,ref Guid sub,ref Guid setting,uint value);
 [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr h);
 static void Check(uint code){if(code!=0)throw new Win32Exception((int)code);}
 static Guid Take(IntPtr p){
  if(p==IntPtr.Zero)throw new IOException("Windows не вернула идентификатор схемы.");
  try{return Marshal.PtrToStructure<Guid>(p);}finally{LocalFree(p);}
 }
 public static Guid Active(){Check(PowerGetActiveScheme(IntPtr.Zero,out var ptr));return Take(ptr);}
 public static string Name(Guid id){
  if(id==Guid.Empty)return null;
  uint size=4096;var data=new byte[size];
  if(PowerReadFriendlyName(IntPtr.Zero,ref id,IntPtr.Zero,IntPtr.Zero,data,ref size)!=0)return null;
  return Encoding.Unicode.GetString(data,0,(int)size).TrimEnd('\0');
 }
 static bool Read(Guid id,PlanSetting item,bool battery,out uint value){
  uint code=battery?PowerReadDCValueIndex(IntPtr.Zero,ref id,ref item.Sub,ref item.Key,out value):
    PowerReadACValueIndex(IntPtr.Zero,ref id,ref item.Sub,ref item.Key,out value);
  return code==0;
 }
 public static int Match(Guid id,PowerPreset plan,bool write=false){
  int count=0;
  foreach(var item in plan.Items){
   for(int i=0;i<2;i++){
    bool battery=i==1;
    if(!Read(id,item,battery,out var actual))continue;
    uint target=item.Value(battery);
    if(actual!=target&&write){
     uint code=battery?PowerWriteDCValueIndex(IntPtr.Zero,ref id,ref item.Sub,ref item.Key,target):
                       PowerWriteACValueIndex(IntPtr.Zero,ref id,ref item.Sub,ref item.Key,target);
     if(code==5)Check(code);
     if(code!=0||!Read(id,item,battery,out actual))continue;
    }
    if(actual==target)count++;
   }
  }
  return count;
 }
 static bool SameSupportedValues(Guid left,Guid right,PowerPreset plan){
  foreach(var item in plan.Items)foreach(bool battery in new[]{false,true}){
   if(Read(right,item,battery,out var b)&&b==item.Value(battery)&&(!Read(left,item,battery,out var a)||a!=b))return false;
  }
  return true;
 }
 static void Activate(Guid id){
  Check(PowerSetActiveScheme(IntPtr.Zero,ref id));
  if(Active()!=id)throw new IOException("Windows не подтвердила смену схемы.");
 }
 public static int Apply(PowerPreset plan){
  var old=Active();int total=plan.Items.Count*2;
  foreach(var existing in new[]{plan.Id,plan.Copy}.Distinct()){
   if(Name(existing)==null||plan.Title=="Ghost Boost"&&Name(existing)!=plan.Title)continue;
   if(Match(existing,plan)==total){Activate(existing);return total;}
  }
  // Existing Windows schemes are never overwritten. Only populate a newly allocated copy.
  Guid source=Name(plan.Id)!=null?plan.Id:old;
  var ptr=IntPtr.Zero;Check(PowerDuplicateScheme(IntPtr.Zero,ref source,ref ptr));
  var copy=Take(ptr);
  try{
   var label=Encoding.Unicode.GetBytes(plan.CopyTitle+"\0");
   Check(PowerWriteFriendlyName(IntPtr.Zero,ref copy,IntPtr.Zero,IntPtr.Zero,label,(uint)label.Length));
   int applied=Match(copy,plan,true);
   if(applied==0)throw new IOException("Не удалось перенести параметры.");
   var prior=plan.Copy;
   if(Name(prior)==plan.CopyTitle&&Match(prior,plan)==applied&&SameSupportedValues(prior,copy,plan)){
    Activate(prior);PowerDeleteScheme(IntPtr.Zero,ref copy);return applied;
   }
   Activate(copy);plan.Copy=copy;
   return Match(copy,plan);
  }catch{
   if(Active()!=copy)PowerDeleteScheme(IntPtr.Zero,ref copy);
   throw;
  }
 }
}
internal partial class Main{
 bool power,battery,applying;
 string powerMessage="";
 static string Minutes(uint seconds)=>seconds==0?"Никогда":seconds%60==0?(seconds/60)+" мин":seconds+" с";
 void PowerPage(){
  Txt(screen,"План питания",286,66,680,60,37,ink,true);
  Guid active=Guid.Empty;
  string title;
  try{active=PowerApi.Active();title=PowerApi.Name(active)??active.ToString();}
  catch(Exception e){title=e.Message;}
  Txt(screen,"Сейчас в Windows    ·    "+title,289,120,760,37,17,sub);
  Btn(screen,"От сети",1034,86,138,43,()=>{battery=false;Draw();},!battery,"\uE945");
  Btn(screen,"Батарея",1181,86,161,43,()=>{battery=true;Draw();},battery,"\uE83F");
  var p=Glass(screen,282,181,1061,507);
  string[] cols={"Схема питания","CPU, мин. / макс.","Экран","Сон"};
  int[] left={27,409,598,751};
  for(int j=0;j<4;j++)Txt(p,cols[j],left[j],8,185,42,15,muted,true);
  int i=0;
  foreach(var item in PowerPreset.All){
   int y=54+i++*63;bool on=item.MatchesId(active)&&(item.Title!="Ghost Boost"||title==item.Title);
   if(on)Box(p,11,y,1039,59,18,light?"#457962C6":"#30C7A5FF",edge);
   else Box(p,24,y-2,1010,1,0,hair);
   Icon(p,on?"\uE73E":"\uE945",22,y,34,59,19,on?accent:muted);
   Txt(p,item.Title,66,y,303,59,17,on?accent:ink,true);
   Icon(p,"\uE946",365,y,29,59,16,sub);
   Txt(p,item.Get("893dee8e",battery)+"%   /   "+item.Get("bc5038f7",battery)+"%",409,y,183,59,16,sub);
   Txt(p,Minutes(item.Get("3c0bc021",battery)),598,y,138,59,16,sub);
   Txt(p,Minutes(item.Get("29f6c1db",battery)),751,y,128,59,16,sub);
   Click(p,item.Title,17,y,850,59,()=>PowerDetails(item));
   Btn(p,on?"Активен":"Применить",883,y+9,149,41,()=>ApplyPower(item),on).IsEnabled=!applying;
  }
  Txt(screen,powerMessage==""?"Нажмите на название, чтобы посмотреть все параметры. Схема применяется для сети и батареи.":powerMessage,289,698,1047,53,15,sub,false,false,true);
 }
 void PowerDetails(PowerPreset item){
  var c=Modal(item.Title,644,941);
  Txt(c,item.Items.Count+" параметров   ·   исходные значения Windows",28,81,650,40,16,sub);
  Txt(c,"Сеть",689,81,99,40,16,accent,true);
  Txt(c,"Батарея",785,81,110,40,16,accent,true);
  var lines=item.Items.Select(x=>{
   var row=new Canvas{Width=855,Height=41,ToolTip=x.Key.ToString()};
   Txt(row,x.Title,4,0,622,40,15);Txt(row,x.Ac.ToString(),655,0,95,40,15,sub);Txt(row,x.Dc.ToString(),751,0,100,40,15,sub);
   Box(row,0,40,845,1,0,hair);return row;
  }).ToList();
  At(c,new ListBox{ItemsSource=lines,Background=System.Windows.Media.Brushes.Transparent,BorderThickness=new Thickness(0)},26,133,888,480);
 }
 async void ApplyPower(PowerPreset item){
  if(applying)return;
  bool admin=false;applying=true;busy=true;powerMessage="Применяется "+item.Title+"…";Draw();
  try{
   int count=await Task.Run(()=>PowerApi.Apply(item));
   powerMessage="Windows подтвердила выбор    ·    "+item.Title+"    ·    Совпадает значений "+count+" из "+(item.Items.Count*2);
  }catch(Win32Exception ex)when(ex.NativeErrorCode==5&&!WindowsStore.Elevated){
   admin=true;powerMessage="Для смены схемы Windows нужны права администратора.";
  }catch(Exception e){powerMessage="Не удалось применить схему. "+e.Message;}
  finally{applying=false;busy=false;if(power&&overlay==null){Draw();if(admin)Admin("--power");}}
 }
}
}
