using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
namespace Ghost {
internal partial class Main {
 bool activationPage;
 readonly Dictionary<string,Process> tools=new();
 internal const string WindowsLicenseCommand="irm https://get.activated.win | iex";
 internal static ProcessStartInfo ActivationCommand(){
  var system=Environment.SystemDirectory;
  var shell=Path.Combine(system,@"WindowsPowerShell\v1.0\powershell.exe");
  const string args=@"-NoLogo -NoProfile -NoExit -Command ""& ([IO.Path]::Combine([Environment]::SystemDirectory,'cscript.exe')) //Nologo ([IO.Path]::Combine([Environment]::SystemDirectory,'slmgr.vbs')) /ato""";
  return new ProcessStartInfo(shell,args){WorkingDirectory=system,UseShellExecute=true,Verb="runas"};
 }
 void ActivateWindows(){
  try{Process.Start(ActivationCommand())?.Dispose();}
  catch(Win32Exception ex)when(ex.NativeErrorCode==1223){}
 }
 void WindowsActivation(){
  Txt(screen,"Активация Windows",286,66,900,60,37,ink,true);
  Txt(screen,"Лицензия операционной системы",289,120,840,36,17,sub);
  var a=Glass(screen,282,181,1061,260);
  Icon(a,"\uE8D7",22,20,50,48,28,accent);
  Txt(a,"Активация установленного ключа",82,20,900,48,23,ink,true);
  Txt(a,"Откроется PowerShell с правами администратора. Windows выполнит slmgr.vbs /ato для установленного ключа и покажет результат в консоли.",29,84,990,65,17,sub,false,false,true);
  Btn(a,"Активировать Windows",28,175,320,54,ActivateWindows,true,"\uE8A7",17);
  var b=Glass(screen,282,460,1061,215);
  Icon(b,"\uE756",22,18,50,48,26,accent);
  Txt(b,"Команда PowerShell",82,18,900,48,22,ink,true);
  Box(b,28,77,740,59,15,sheen,edge);
  var field=At(b,new System.Windows.Controls.TextBox{
   Text=WindowsLicenseCommand,IsReadOnly=true,FontFamily=new System.Windows.Media.FontFamily("Consolas"),
   FontSize=18,Foreground=B(ink),Background=System.Windows.Media.Brushes.Transparent,
   BorderThickness=new System.Windows.Thickness(0),VerticalContentAlignment=System.Windows.VerticalAlignment.Center
  },46,80,704,53);
  System.Windows.Automation.AutomationProperties.SetName(field,"Команда PowerShell");
  field.GotKeyboardFocus+=(s,e)=>field.SelectAll();
  var note=Txt(b,"Копирование не запускает команду.",29,145,987,42,15,sub);
  Btn(b,"Скопировать",786,77,246,59,()=>{
   System.Windows.Clipboard.SetText(field.Text);
   note.Text="Команда скопирована в буфер обмена.";
  },false,"\uE8C8",17);
 }
 async void LaunchTool(string name){
  try{
   if(tools.TryGetValue(name,out var old)){
    if(!old.HasExited){Info("GhostInput","Утилита уже открыта.");return;}
    old.Dispose();tools.Remove(name);
   }
   if(name==Bundle.Tcp&&!WindowsStore.Elevated){Admin("--network --tcp");return;}
   using var kit=new Bundle();
   string file=name==Bundle.Ddu?kit.UnpackDdu():kit.Extract(name);
   string preset=name==Bundle.Tcp?kit.Extract(Bundle.Preset):null;
   var child=kit.Start(new ProcessStartInfo(file){UseShellExecute=true,Verb="runas"});
   tools[name]=child;
   if(preset!=null)await Task.Run(()=>TcpImport.Load(child,preset));
  }catch(Win32Exception ex)when(ex.NativeErrorCode==1223){}
  catch(Exception e){Info("Запуск утилиты",e.Message);}
 }
}
internal static class TcpImport {
 [DllImport("user32")]static extern IntPtr GetMenu(IntPtr h);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetMenuString(IntPtr menu,uint id,StringBuilder text,int size,uint flags);
 [DllImport("user32")]static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr h,IntPtr after,string cls,string text);
 [DllImport("user32")]static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32")]static extern IntPtr GetDlgItem(IntPtr h,int id);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr w,string text,uint flags,uint timeout,out IntPtr result);
 delegate bool EnumProc(IntPtr h,IntPtr context);
 [DllImport("user32")]static extern bool EnumChildWindows(IntPtr h,EnumProc fn,IntPtr context);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder name,int n);
 [DllImport("user32")]static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32")]static extern bool IsWindowVisible(IntPtr h);
 static IntPtr Find(IntPtr root,string cls,string label=null){
  if(root==IntPtr.Zero)return IntPtr.Zero;
  IntPtr result=IntPtr.Zero;
  EnumChildWindows(root,(h,c)=>{
   var b=new StringBuilder(128);GetClassName(h,b,128);
   if(b.ToString()!=cls||!IsWindowVisible(h)||!IsWindowEnabled(h))return true;
   if(label!=null){
    var buf=new StringBuilder(128);
    ReadText(h,13,(IntPtr)128,buf,2,500,out _);
    if(!buf.ToString().Replace("&","").Equals(label,StringComparison.OrdinalIgnoreCase))return true;
   }
   result=h;return false;
  },IntPtr.Zero);
  return result;
 }
 [DllImport("user32",EntryPoint="SendMessageTimeoutW",CharSet=CharSet.Unicode)]static extern IntPtr ReadText(IntPtr h,uint m,IntPtr w,StringBuilder b,uint f,uint t,out IntPtr r);
 internal static void Load(Process p,string path){
  const int import=32785;
  IntPtr main=IntPtr.Zero,dialog=IntPtr.Zero;
  int phase=0;
  for(int n=0;n<300&&!p.HasExited;n++){
   Thread.Sleep(150);
   if(phase==0){
    p.Refresh();main=p.MainWindowHandle;
    var b=new StringBuilder(64);
    if(main==IntPtr.Zero||!IsWindowEnabled(main)||GetMenuString(GetMenu(main),import,b,64,0)==0||b.ToString().Replace("&","").Trim()!="Import")continue;
    if(PostMessage(main,273,(IntPtr)import,IntPtr.Zero))phase=1;
   }else if(phase==1){
    for(IntPtr h=IntPtr.Zero;(h=FindWindowEx(IntPtr.Zero,h,"#32770",null))!=IntPtr.Zero;){
     GetWindowThreadProcessId(h,out int pid);
     if(pid!=p.Id||h==main||GetDlgItem(h,1)==IntPtr.Zero)continue;
     var edit=GetDlgItem(h,0x480);
     if(edit==IntPtr.Zero)edit=Find(GetDlgItem(h,0x47c),"Edit");
     if(edit==IntPtr.Zero||SendMessageTimeout(edit,12,IntPtr.Zero,path,2,1500,out var ok)==IntPtr.Zero||ok==IntPtr.Zero)continue;
     dialog=h;PostMessage(h,273,(IntPtr)1,GetDlgItem(h,1));phase=2;break;
    }
   }else if(!IsWindowVisible(dialog)&&IsWindowEnabled(main)){
    var apply=Find(main,"Button","Apply changes");
    if(apply!=IntPtr.Zero&&PostMessage(apply,245,IntPtr.Zero,IntPtr.Zero))return;
   }
  }
  if(!p.HasExited)throw new IOException("Автоматический импорт не подтверждён. Проверьте настройки в TCP Optimizer. При необходимости выберите File → Import и файл "+path+". Подтвердите изменения в самой утилите.");
 }
}
}
