using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Management.Automation;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Ghost {
internal static class WinUtil {
 internal static readonly string[] Pack={
  "WPFTweaksActivity","WPFTweaksConsumerFeatures","WPFTweaksDisableExplorerAutoDiscovery",
  "WPFTweaksHiber","WPFTweaksLocation","WPFTweaksTelemetry","WPFTweaksBraveDebloat",
  "WPFToggleDarkMode","WPFToggleShowExt","WPFToggleGameMode","WPFToggleLoginBlur",
  "WPFToggleNewOutlook","WPFToggleStandbyFix","WPFToggleHideSettingsHome",
  "WPFToggleStartMenuRecommendations","WPFTweaksWidget","WPFTweaksDeleteTempFiles","WPFTweaksDiskCleanup"};
 internal static readonly string[] Once={"WPFTweaksWidget","WPFTweaksDeleteTempFiles","WPFTweaksDiskCleanup"};
 internal static string Read(string name){
  using var reader=new StreamReader(name.EndsWith(".json",StringComparison.OrdinalIgnoreCase)?Activation.Resource("WU."+name):Assembly.GetExecutingAssembly().GetManifestResourceStream("WU."+name));
  return reader.ReadToEnd();
 }
 static readonly Lazy<Dictionary<string,Dictionary<string,object>>> catalog=new(
  ()=>new JavaScriptSerializer().Deserialize<Dictionary<string,Dictionary<string,object>>>(Read("tweaks.json")),
  System.Threading.LazyThreadSafetyMode.PublicationOnly);
 internal static Dictionary<string,Dictionary<string,object>> All=>catalog.Value;
 internal static string Title(string id)=>All[id]["Content"].ToString();
 internal static bool Active=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\GhostInput","WinUtilPack1",0) is int state&&state==1;
 internal static HashSet<string> Fields(IEnumerable<string> ids){
  var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var id in ids){
   if(!All[id].TryGetValue("registry",out var entries))continue;
   foreach(Dictionary<string,object> row in (System.Collections.IEnumerable)entries){
    var path=row["Path"].ToString();
    if(path.StartsWith("HKLM:",StringComparison.OrdinalIgnoreCase)||path.StartsWith("HKCU:",StringComparison.OrdinalIgnoreCase))
     keys.Add((path.StartsWith("HKLM:",StringComparison.OrdinalIgnoreCase)?"M":"U")+path.Substring(5)+"|"+row["Name"]);
   }
  }
  return keys;
 }
 internal static int Run(string[] ids,bool undo,bool preview=false,string choice=""){
  if(!preview&&!WindowsStore.Elevated)throw new UnauthorizedAccessException();
  using var ps=PowerShell.Create();
  foreach(string name in new[]{"Set-WinUtilRegistry","Set-WinUtilService","Set-WinUtilStoreSearch","Set-WinUtilClassicContextMenu","Invoke-WinUtilExplorerUpdate","Invoke-WinUtilScript","Invoke-WinUtilTweaks","Get-WinUtilDNSBenchmark","Set-WinUtilDNS"}){
   ps.AddScript(Read(name+".ps1").Replace("function Invoke-WinUtilExplorerUpdate","function Update-GhostExplorer")).AddStatement();
  }
  ps.AddScript(Read("Ghost.ps1")).AddArgument(Read("tweaks.json")).AddArgument(Read("dns.json")).AddArgument(ids).AddArgument(undo).AddArgument(preview).AddArgument(choice);
  var output=ps.Invoke();
  if(ps.HadErrors)throw new IOException(string.Join("\n",ps.Streams.Error.Select(e=>e.ToString()).Take(8)));
  return output.Count;
 }
}
internal partial class Main {
 bool winUtilPage=Environment.GetCommandLineArgs().Contains("--winutil");
 string winQuery="";
 int winGroup,winPage;
 static int GroupOf(string id){
  string cat=(string)WinUtil.All[id]["category"];
  return cat.StartsWith("Essential")?1:cat.StartsWith("z__")?2:cat.StartsWith("Customize")?3:4;
 }
 internal string[] WinMatches()=>WinUtil.All.Keys.Where(id=>(winGroup==0||winGroup==GroupOf(id))&&
   WinUtil.Title(id).IndexOf(winQuery,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
 internal void PackDetails(){
  bool on=WinUtil.Active;
  var c=Modal("Игровой профиль WinUtil",656,946);
  Txt(c,"Настройки системы, игр и интерфейса    ·    "+WinUtil.Pack.Length+" настроек",28,78,890,38,16,accent,true);
  for(int i=0;i<WinUtil.Pack.Length;i++)Txt(c,"•  "+WinUtil.Title(WinUtil.Pack[i]),28+i%2*445,120+i/2*34,442,33,14,ink);
  Txt(c,"Высокий риск. Будут изменены параметры Windows и служб, отключена гибернация, удалены виджеты и очищены временные файлы. Проводник перезапустится. Нельзя вернуть очищенные файлы и удалённые виджеты или удалить прежние обновления после очистки. Отмена задаёт стандартные значения WinUtil. Переключатель показывает последний успешный запуск.",28,438,884,118,16,sub,false,false,true);
  Btn(c,"Отмена",28,579,143,46,Dismiss);
  Btn(c,on?"Отключить профиль":"Включить профиль",598,579,318,46,()=>RunWin(null,on),true);
 }
 internal void WinList(){
  Txt(screen,"WinUtil",286,66,540,55,37,ink,true);
  Txt(screen,"Параметры Windows и приложений",289,116,590,27,15,sub);
  var header=Glass(screen,282,159,1062,99,22);
  Box(header,20,20,58,58,16,active,edge);
  Icon(header,"\uE7FC",20,20,58,58,27,accent);
  Txt(header,"Игровой профиль",96,11,490,40,22,ink,true);
  Txt(header,"18 настроек   ·   Система, оформление и игровой режим",96,49,654,32,15,sub);
  Btn(header,"Состав профиля",704,27,200,45,PackDetails,false,"\uE946");
  bool on=WinUtil.Active;
  Switch(header,"Профиль WinUtil",937,25,on,on?"Включён":"Выкл.",PackDetails);
  Box(screen,282,275,326,44,18,sheen,edge);
  Icon(screen,"\uE721",290,275,36,44,18,sub);
  var hint=Txt(screen,"Найти настройку",330,275,256,44,16,muted);
  search=At(screen,new TextBox{FontSize=16,Text=winQuery,MaxLength=128,Background=System.Windows.Media.Brushes.Transparent,BorderThickness=new System.Windows.Thickness(0),Foreground=B(ink),CaretBrush=B(ink),VerticalContentAlignment=System.Windows.VerticalAlignment.Center},328,276,258,42);
  System.Windows.Automation.AutomationProperties.SetName(search,"Поиск WinUtil");
  var groups=new[]{"Все","Основные","Расширенные","Интерфейс","Питание"};
  int left=619;
  for(int i=0;i<groups.Length;i++){
   int idx=i,w=new[]{85,151,179,144,134}[i];
   Btn(screen,groups[i],left,275,w,44,()=>{winGroup=idx;winPage=0;Draw();},winGroup==i);
   left+=w+8;
  }
  var list=Glass(screen,282,334,1062,350,22);
  var footer=Area(screen,282,696,1062,48);
  void Fill(){
   hint.Visibility=winQuery.Length==0?System.Windows.Visibility.Visible:System.Windows.Visibility.Collapsed;
   var found=WinMatches();
   int pages=Math.Max(1,(found.Length+4)/5);
   winPage=Math.Max(0,Math.Min(winPage,pages-1));
   list.Children.Clear();footer.Children.Clear();
   int y=0;
   foreach(var key in found.Skip(winPage*5).Take(5)){
    string id=key;
    if(y>0)Box(list,20,y,1022,1,0,hair);
    var item=WinUtil.All[id];
    string category=groups[GroupOf(id)];
    if(WinUtil.Pack.Contains(id))category+="   /   Игровой профиль";
    if(id=="WPFTweaksBlockAdobeNet")category+="   /   Только справка";
    Txt(list,WinUtil.Title(id),25,y+5,806,34,17,ink,true);
    Txt(list,category,25,y+36,800,26,14,GroupOf(id)==2?colors[2]:sub);
    Btn(list,"Подробнее",858,y+14,180,42,()=>WinDetail(id),false,"\uE76C");
    y+=70;
   }
   if(found.Length==0)Txt(list,"Ничего не найдено",20,141,1022,60,22,sub,true,true);
   Txt(footer,"Найдено "+found.Length+" из "+WinUtil.All.Count,4,0,320,46,16,sub);
   Btn(footer,"‹",705,2,47,43,()=>{winPage=(winPage+pages-1)%pages;Fill();},false,null,24);
   Txt(footer,(winPage+1)+" / "+pages,753,0,89,46,16,ink,true,true);
   Btn(footer,"›",844,2,47,43,()=>{winPage=(winPage+1)%pages;Fill();},false,null,24);
   Btn(footer,"Сбросить",909,2,153,43,()=>{winGroup=winPage=0;winQuery="";Draw();});
  }
  var field=search;
  field.TextChanged+=(s,e)=>{winQuery=field.Text;winPage=0;Fill();};
  list.PreviewMouseWheel+=(s,e)=>{winPage+=e.Delta<0?1:-1;Fill();e.Handled=true;};
  Fill();
 }
 internal void WinDetail(string id){
  var item=WinUtil.All[id];
  var c=Modal(WinUtil.Title(id),515,916);
  string desc=item.TryGetValue("Description",out object text)?text.ToString():"";
  if(id=="WPFTweaksDiskCleanup")desc="Очистка диска и хранилища компонентов Windows с ResetBase. Установка прежних обновлений станет необратимой.";
  if(id=="WPFTweaksDeleteTempFiles")desc="Будут удалены доступные временные файлы и вложенные папки Temp пользователя и Windows. Восстановление не предусмотрено.";
  if(id=="WPFTweaksWidget")desc="Удаление виджетов затронет всех пользователей и перезапустит Проводник. Сохраните работу.";
  Txt(c,desc,28,80,855,130,16,sub,false,false,true);
  Txt(c,"Изменения затрагивают Windows и могут повлиять на другие профили. Отмена задаёт значения WinUtil по умолчанию. Создайте резервную копию перед применением.",28,215,850,92,16,sub,false,false,true);
  Btn(c,"Назад",28,440,148,45,Dismiss);
  if(id=="WPFTweaksBlockAdobeNet"){
   Txt(c,"Доступна справка. Записи в hosts не вносятся.",28,314,838,42,16,accent);
   Btn(c,"Документация WinUtil",574,440,310,45,()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo((string)item["link"]){UseShellExecute=true})?.Dispose(),true);return;
  }
  ComboBox box=null;
  if(item.TryGetValue("ComboItems",out object values)){
   box=At(c,new ComboBox{ItemsSource=values.ToString().Split(id=="WPFchangedns"?' ':'|'),SelectedIndex=0,FontSize=16},28,313,600,42);
  }
  void Ask(bool undo){
   string option=box?.SelectedItem as string??"";
   Confirm(undo?"Вернуть значения WinUtil?":"Применить изменения?",WinUtil.Title(id)+"  "+option+"\n\n"+(id=="WPFTweaksRemoveEdge"?"Удаление Edge может удалить профиль браузера. ":id=="WPFTweaksDisableBitLocker"?"Будет отключено шифрование системного диска. ":"")+"Действие может потребовать перезагрузки. Некоторые изменения нельзя отменить.","Подтвердить",()=>RunWin(id,undo,option));
  }
  if(box==null&&(item.ContainsKey("UndoScript")||item.ContainsKey("service")||item.ContainsKey("registry"))&&id!="WPFTweaksRestorePoint")
   Btn(c,"Отменить по WinUtil",337,440,251,45,()=>Ask(true));
  Btn(c,"Применить",608,440,277,45,()=>Ask(false),true);
 }
 async void RunWin(string id,bool undo,string choice=""){
  if(busy)return;
  try{await RunWinChecked(id,undo,choice);}catch(Exception e){Info("WinUtil",e.Message);}
 }
 async Task RunWinChecked(string id,bool undo,string choice){
  if(!WindowsStore.Elevated){Admin("--winutil");return;}
  var ids=id!=null?new[]{id}:undo?WinUtil.Pack.Except(WinUtil.Once).Reverse().ToArray():WinUtil.Pack;
  var fields=WinUtil.Fields(ids);
  var overlaps=game.Profiles.Where(p=>p.Items.Any(r=>fields.Contains(r.Identity))&&game.Db.Saved(p)!=null).Select(p=>p.Name)
   .Concat(native.Profiles.Where(kv=>fields.Contains(kv.Value.Items[0].Identity)&&native.Saved(kv.Key)).Select(kv=>kv.Key)).ToArray();
  if(overlaps.Length>0){
   Info("Совпадающие настройки","Сначала восстановите значения GhostInput для следующих пунктов, чтобы сохранить возможность отката.\n"+string.Join(", ",overlaps));return;
  }
  var panel=Modal("WinUtil",254);
  Txt(panel,"Выполняются действия. Дождитесь окончания операции.",27,92,625,104,17,sub,false,false,true);
  busy=true;
  string result;
  try{
   await Task.Run(()=>WinUtil.Run(ids,undo,false,choice));
   if(id==null)Registry.SetValue(@"HKEY_CURRENT_USER\Software\GhostInput","WinUtilPack1",undo?0:1);
   result="Обработка завершена. Для обновления некоторых настроек требуется повторный вход или перезагрузка.";
  }catch(Exception e){result="Часть параметров могла измениться. Проверьте результат.\n"+e.Message;}
  finally{busy=false;}
  Dismiss();Draw();Info("WinUtil",result);
 }
}
}
