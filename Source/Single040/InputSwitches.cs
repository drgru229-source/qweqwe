using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.ComponentModel;
using Microsoft.Win32;
using System.Threading.Tasks;
using System.Linq;
namespace Ghost {
internal static class InputSettings {
 [DllImport("user32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
 static extern bool SystemParametersInfoW(uint action,uint arg,[In,Out]int[] settings,uint flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
 static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
 [DllImport("cfgmgr32.dll")]
 static extern uint CM_Get_DevNode_Status(out uint state,out uint problem,uint node,uint flags);
 public static int[] Mouse(){
  int[] v=new int[3];
  if(!SystemParametersInfoW(3,0,v,0))throw new Win32Exception();
  return v;
 }
 public static void ToggleMouse(){
  int[] values=Mouse();
  using var prefs=Registry.CurrentUser.CreateSubKey(@"Software\GhostInput");
  if(values[2]!=0){
   prefs.SetValue("MouseMode",values[2]);values[2]=0;
  }else values[2]=prefs.GetValue("MouseMode") is int n&&n==2?2:1;
  if(!SystemParametersInfoW(4,0,values,3))throw new Win32Exception();
  if(Mouse()[2]!=values[2])throw new IOException("Windows не подтвердила состояние акселерации.");
 }
 public static bool? Hpet(out string device){
  device=null;
  using var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\ACPI\PNP0103");
  if(root==null)return null;
  foreach(string key in root.GetSubKeyNames()){
   if(key.Contains("\"")||key.Contains("\\"))continue;
   string id=@"ACPI\PNP0103\"+key;
   if(CM_Locate_DevNodeW(out uint node,id,0)!=0||CM_Get_DevNode_Status(out uint state,out uint code,node,0)!=0)continue;
   device=id;
   if(code==22)return false;
   if(code==0)return true;
  }
  return null;
 }
 public static ProcessStartInfo Command(string id,bool enabled){
  if(id==null||!id.StartsWith(@"ACPI\PNP0103\",StringComparison.Ordinal)||id.Contains("\""))throw new InvalidOperationException();
  return new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"pnputil.exe"),
   (enabled?"/enable-device ":"/disable-device ")+"\""+id+"\""){
   Verb="runas",UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden};
 }
}
internal partial class Main{
 bool hpetBusy;
 internal async void ToggleTimer(){
  if(hpetBusy)return;
  bool? state=InputSettings.Hpet(out var device);
  if(!state.HasValue){Info("HPET","Windows не сообщает доступного состояния таймера ACPI. Проверьте раздел «Системные устройства» в диспетчере устройств.");return;}
  hpetBusy=true;
  string message=null;
  try{
   if(gaming)Draw();
   using var child=Process.Start(InputSettings.Command(device,!state.Value));
   await Task.Run(()=>child.WaitForExit());
   if(child.ExitCode==3010)message="Для завершения Windows запрашивает перезагрузку.";
   else{
    for(int i=0;i<8&&InputSettings.Hpet(out _)!=!state.Value;i++)await Task.Delay(200);
    if(InputSettings.Hpet(out var after)!=!state.Value||device!=after)
     message="Windows не подтвердила изменение. Код PnPUtil "+child.ExitCode+".";
   }
  }catch(Win32Exception ex)when(ex.NativeErrorCode==1223){}
  catch(Exception e){message=e.Message;}
  finally{hpetBusy=false;if(IsLoaded&&gaming&&overlay==null){Draw();if(message!=null)Info("HPET",message);}}
 }
 void InputBar(){
  void Item(int x,string label,string glyph,bool? on,string hint,Action toggle,bool pending=false){
   Box(screen,x,702,524,51,17,sheen,edge);
   Icon(screen,glyph,x+13,702,37,51,20,accent);
   Txt(screen,label,x+57,702,311,51,16,ink,true);
   Txt(screen,pending?"…":on==null?"Нет данных":on.Value?"Вкл.":"Выкл.",x+355,702,92,51,15,on==true?accent:sub,true,true);
   Box(screen,x+451,714,53,27,14,on==true?"#B992F4":"#706980",edge);
   Box(screen,x+(on==true?480:on==false?454:467),717,21,21,11,"White");
   var button=Click(screen,label,x,702,524,51,toggle,17);button.IsEnabled=!pending;
   Tip(button,hint);
  }
  bool? timer=null,mouse=null;
  try{timer=InputSettings.Hpet(out _);}catch{}
  try{mouse=InputSettings.Mouse()[2]!=0;}catch{}
  Item(282,"Высокоточный таймер (HPET)","\uE916",timer,"Включает или отключает высокоточный таймер событий в диспетчере устройств. Для изменения Windows запросит права администратора.",ToggleTimer,hpetBusy);
  Item(820,"Акселерация мыши","\uE962",mouse,"Переключает повышенную точность указателя Windows. При выключении сохраняет прежний режим ускорения.",()=>{try{InputSettings.ToggleMouse();}finally{Draw();}});
 }
}
}
