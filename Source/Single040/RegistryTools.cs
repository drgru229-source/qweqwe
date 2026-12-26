using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using Microsoft.Win32;

namespace Ghost {
internal sealed class RegItem {
 public string Path, Key, Target;
 public bool Machine=>Path.StartsWith("M\\");
 public string Identity=>Path+"|"+Key;
 public string Display=> (Machine?"HKLM":"HKCU")+Path.Substring(1)+"\n"+(Key==""?"(По умолчанию)":Key)+"   →   "+Describe(Target);
 public static string Describe(string encoded){
  if(encoded=="-")return "не задано";
  if(encoded[0]=='D')return "0x"+encoded.Substring(1);
  return encoded.Substring(1);
 }
}
internal sealed class Profile {
 public int Id,Cat,Risk,Count;
 public string Name,Desc,Files,Brief;
 public List<RegItem> Items=new();
 public bool Admin=>Items.Any(r=>r.Machine);
 public bool RestoreOnly=>Items.Count>0&&Items.Count!=Count;
 // Version 0.4.1 saved four entries under CurrentControlSet, in this order.
 public List<RegItem> JournalItems(int length){
  if(length==Items.Count)return Items;
  if(Id==15&&length==4&&Items.Count==6){
   var names=new[]{"RMAERRForceDisable","RMNoECCFuseCheck","RMDisableRCOnDBE","RMAERRHandling"};
   return names.Select(key=>Items.Single(r=>r.Key==key)).Select(r=>new RegItem{
    Key=r.Key,Target=r.Target,Path=r.Path.Replace(@"\ControlSet001\",@"\CurrentControlSet\")
   }).ToList();
  }
  throw new InvalidDataException("Размер копии не совпадает с профилем.");
 }
 public bool Inform=>Items.Count==0;
 public bool Conflicts(Profile other)=>other!=this&&Items.Any(a=>other.Items.Any(b=>a.Identity.Equals(b.Identity,StringComparison.OrdinalIgnoreCase)));
 public static List<Profile> Read(){
  var profiles=new List<Profile>();
  using var reader=new StreamReader(Activation.Resource("Gaming"));
  while(reader.ReadLine() is string line){
   if(line=="")continue;
   var d=line.Split('|');
   if(line[0]=='!'){
    profiles.Add(new Profile{Id=int.Parse(d[0].Substring(1)),Cat=int.Parse(d[1]),Risk=int.Parse(d[2]),Name=d[3],Desc=d[4],Files=d[5],Count=int.Parse(d[6]),Brief=d[7]});
   }else{
    if(d.Length!=4||!new[]{"D","E","S"}.Contains(d[2])||!(d[0].StartsWith("M\\")||d[0].StartsWith("U\\")))throw new InvalidDataException("Ошибка встроенного каталога.");
    profiles.Last().Items.Add(new RegItem{Path=d[0],Key=d[1],Target=d[2]+d[3].Replace("$SYSTEM",Environment.SystemDirectory)});
   }
  }
  return profiles;
 }
}
internal interface IGameStore {
 string Read(RegItem r);
 void Write(RegItem r,string value);
 string[] Saved(Profile p);
 void Save(Profile p,string[] before);
 void Forget(Profile p);
 void Verify(Profile p);
}
internal sealed class WindowsStore:IGameStore {
 static RegistryKey Root(bool machine)=>machine?Registry.LocalMachine:Registry.CurrentUser;
 const string Journal=@"Software\GhostInput\Gaming02";
 static string BackupName(Profile p)=>"Profile"+p.Id;
 public void Verify(Profile p){
  if(p.Admin&&!Elevated)throw new UnauthorizedAccessException("Для этого профиля запустите GhostInput от имени администратора.");
  if(p.Id==22||p.Id==15){
   using var service=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\nvlddmkm");
   if(service==null)throw new IOException("Служба видеодрайвера NVIDIA не найдена.");
   if(p.Id==15){
    using var card=Registry.LocalMachine.OpenSubKey(p.Items.First().Path.Substring(2));
    if((card?.GetValue("DriverDesc") as string??"").IndexOf("NVIDIA",StringComparison.OrdinalIgnoreCase)<0)
     throw new IOException("Видеоустройство 0000 не опознано как NVIDIA. Профиль не применён.");
   }
  }
  if(p.Id==27||p.Id==23||p.Id==12){
   var service=p.Items.First().Path.Split('\\')[4];
   using var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\"+service);
   if(key==null)throw new IOException("Соответствующая служба не найдена.");
  }
 }
 public static bool Elevated {
  get{using var id=System.Security.Principal.WindowsIdentity.GetCurrent();return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);}
 }
 public string Read(RegItem r){
  using var k=Root(r.Machine).OpenSubKey(r.Path.Substring(2));
  if(k==null||!k.GetValueNames().Contains(r.Key,StringComparer.OrdinalIgnoreCase))return "-";
  object value=k.GetValue(r.Key,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
  switch(k.GetValueKind(r.Key)){
   case RegistryValueKind.DWord:return "D"+((int)value).ToString("x8");
   case RegistryValueKind.String:return "S"+(string)value;
   case RegistryValueKind.ExpandString:return "E"+(string)value;
   default:throw new InvalidDataException("Неподдерживаемый тип текущей записи "+r.Key+". Запись оставлена без изменений.");
  }
 }
 public void Write(RegItem r,string value){
  using var k=Root(r.Machine).CreateSubKey(r.Path.Substring(2));
  switch(value[0]){
   case '-':k.DeleteValue(r.Key,false);break;
   case 'D':k.SetValue(r.Key,unchecked((int)Convert.ToUInt32(value.Substring(1),16)),RegistryValueKind.DWord);break;
   case 'E':k.SetValue(r.Key,value.Substring(1),RegistryValueKind.ExpandString);break;
   case 'S':k.SetValue(r.Key,value.Substring(1),RegistryValueKind.String);break;
   default:throw new InvalidDataException("Неизвестный тип записи.");
  }
  if(Read(r)!=value)throw new IOException("Проверка записи не пройдена. "+r.Key);
 }
 static string Enc(string s)=>Convert.ToBase64String(Encoding.UTF8.GetBytes(s));
 public string[] Saved(Profile p){
  using var k=Root(p.Admin).OpenSubKey(Journal);
  object value=k?.GetValue(BackupName(p));
  if(value==null)return null;
  if(!(value is string[] rows))throw new InvalidDataException("Некорректный формат копии.");
  var items=p.JournalItems(rows.Length);
  var result=new string[rows.Length];
  for(int n=0;n<rows.Length;n++){
   string[] d=rows[n].Split(':');
   if(d.Length!=2||d[0]!=Enc(items[n].Identity))throw new InvalidDataException("Копия создана для другого набора ключей.");
   string old=Encoding.UTF8.GetString(Convert.FromBase64String(d[1]));
   if(old!="-"&&!old.StartsWith("S")&&!old.StartsWith("E")&&!System.Text.RegularExpressions.Regex.IsMatch(old,"^D[0-9a-f]{8}$"))throw new InvalidDataException("Не удалось проверить тип копии.");
   result[n]=old;
  }
  return result;
 }
 public void Save(Profile p,string[] before){
  using var k=Root(p.Admin).CreateSubKey(Journal);
  if(k.GetValue(BackupName(p))!=null)throw new IOException("Резервная копия уже существует.");
  k.SetValue(BackupName(p),p.Items.Select((r,i)=>Enc(r.Identity)+":"+Enc(before[i])).ToArray(),RegistryValueKind.MultiString);
  k.Flush();
  if(!before.SequenceEqual(Saved(p)))throw new IOException("Не удалось проверить копию.");
 }
 public void Forget(Profile p){using var k=Root(p.Admin).OpenSubKey(Journal,true);k.DeleteValue(BackupName(p));}
}
internal sealed class GameLogic {
 public readonly List<Profile> Profiles=Profile.Read();
 public readonly IGameStore Db;
 public GameLogic(IGameStore db){Db=db;}
 public bool Matches(Profile p)=>!p.Inform&&!p.RestoreOnly&&p.Items.All(r=>Db.Read(r)==r.Target);
 public void Apply(Profile p){
  if(!Profiles.Contains(p)||p.Inform||p.RestoreOnly||p.Items.Select(r=>r.Identity).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=p.Count)throw new InvalidOperationException("Профиль недоступен для полной записи.");
  Db.Verify(p);
  if(Db.Saved(p)!=null)throw new InvalidOperationException("Сначала восстановите предыдущую копию.");
  var other=Profiles.FirstOrDefault(q=>p.Conflicts(q)&&Db.Saved(q)!=null);
  if(other!=null)throw new InvalidOperationException("Есть общие значения. Сначала выключите профиль «"+other.Name+"».");
  var old=p.Items.Select(Db.Read).ToArray();
  if(old.SequenceEqual(p.Items.Select(r=>r.Target)))throw new InvalidOperationException("Все значения уже совпадают. Изменений нет.");
  Db.Save(p,old);
  try{
   for(int i=0;i<old.Length;i++){
    var item=p.Items[i];if(Db.Read(item)!=old[i])throw new IOException("Настройки изменились извне.");
    if(old[i]!=item.Target)Db.Write(item,item.Target);
   }
   if(!Matches(p))throw new IOException("Проверка записи не пройдена.");
  }catch(Exception e){
   try{Undo(p);}catch{throw new IOException("Часть значений могла измениться. Копия сохранена для возврата. "+e.Message);}
   throw new IOException("Исходные значения восстановлены. "+e.Message);
  }
 }
 public void Undo(Profile p){
  if(!Profiles.Contains(p)||p.Inform)throw new InvalidOperationException();
  var old=Db.Saved(p)??throw new IOException("Нет сохранённых значений для возврата.");
  var restore=p.JournalItems(old.Length);
  for(int i=0;i<old.Length;i++){
   var r=restore[i];string now=Db.Read(r);
   if(now!=r.Target&&now!=old[i])throw new IOException("Значение изменено извне. "+r.Key+". Копия сохранена, перезапись отменена.");
  }
  for(int i=old.Length-1;i>=0;i--){
   var r=restore[i];if(Db.Read(r)==r.Target&&old[i]!=r.Target)Db.Write(r,old[i]);
  }
  if(!old.SequenceEqual(restore.Select(Db.Read)))throw new IOException("Не всё восстановлено. Копия сохранена.");
  Db.Forget(p);
 }
}
}
