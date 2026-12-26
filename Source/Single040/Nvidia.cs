using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
namespace Ghost {
internal static class Nvidia {
 [ComImport,Guid("2e941141-7f97-4756-ba1d-9decde894a3d"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IActivate {
  [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)]string app,[MarshalAs(UnmanagedType.LPWStr)]string args,uint options,out uint pid);
 }
 internal const string AppId="NVIDIACorp.NVIDIAControlPanel_56jybvy8sckqj!NVIDIACorp.NVIDIAControlPanel";
 public static void Control(){
  var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\Control Panel Client\nvcplui.exe");
  if(File.Exists(path)){Process.Start(new ProcessStartInfo(path){UseShellExecute=true})?.Dispose();return;}
  var manager=(IActivate)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"),true));
  try{
   int hr=manager.ActivateApplication(AppId,null,0,out uint pid);
   if(hr<0)throw new IOException("Не удалось открыть панель NVIDIA. Проверьте наличие панели и драйвера NVIDIA. Код 0x"+hr.ToString("X8"));
  }finally{Marshal.ReleaseComObject(manager);}
 }
 public static ProcessStartInfo Prepare(Bundle bundle){
  string exe=bundle.Extract(Bundle.Inspector),nip=bundle.Extract(Bundle.Profile);
  return new ProcessStartInfo(exe,"\""+nip+"\""){UseShellExecute=true,WorkingDirectory=bundle.Folder};
 }
 public static int Count(){
  using var src=Bundle.Resource(Bundle.Profile);
  return XDocument.Load(src).Descendants("ProfileSetting").Count();
 }
}
internal partial class Main{
 bool nvidia;
 Process importer;
 void ImportNvidia(){
  if(importer!=null&&!importer.HasExited){Info("Nvidia","Импорт уже открыт в NVIDIA Profile Inspector.");return;}
  importer?.Dispose();importer=null;
  using var bundle=new Bundle();
  try{importer=bundle.Start(Nvidia.Prepare(bundle));}
  catch(Win32Exception ex)when(ex.NativeErrorCode==1223){}
 }

 Process cleaner;
 void OpenCleaner(){
  if(cleaner!=null&&!cleaner.HasExited){Info("NVCleanstall","NVCleanstall уже запущен.");return;}
  cleaner?.Dispose();cleaner=null;
  using var bundle=new Bundle();
  string path=bundle.Extract(Bundle.Cleaner);
  try{cleaner=bundle.Start(new ProcessStartInfo(path){UseShellExecute=true});}
  catch(Win32Exception e)when(e.NativeErrorCode==1223){}
 }
 void NvidiaPage(){
  Txt(screen,"Nvidia",286,66,760,60,37,ink,true);
  Txt(screen,"Профиль, панель управления и драйверы",289,120,980,36,17,sub);
  var a=Glass(screen,282,181,1062,260);
  Box(a,27,26,58,58,18,active,edge);Icon(a,"\uE8B5",27,26,58,58,28,accent);
  Txt(a,"Ghost Precision",104,18,660,47,25,ink,true);
  Txt(a,"Глобальный профиль   ·   "+Nvidia.Count()+" параметров",105,63,760,29,16,sub);
  Box(a,780,29,251,37,16,sheen,hair);Txt(a,"Profile Inspector  2.4.0.34",780,29,251,37,15,accent,true,true);
  Txt(a,"Вертикальная синхронизация, фильтрация текстур, задержка кадров и другие настройки драйвера.",29,101,990,48,17,sub,false,false,true);
  Btn(a,"Импорт профиля",28,175,256,54,ImportNvidia,true,"\uE896",17);
  Btn(a,"Панель управления NVIDIA",302,175,335,54,Nvidia.Control,false,"\uE8A7",17);
  var b=Glass(screen,282,459,522,285);
  Icon(b,"\uE950",20,21,48,48,28,accent);Txt(b,"NVCleanstall",77,20,293,49,23,ink,true);
  Txt(b,"1.19.0",405,21,90,48,16,accent,true,true);
  Txt(b,"Выберите компоненты драйвера NVIDIA и запустите установку с нужными параметрами.",28,83,460,80,17,sub,false,false,true);
  Btn(b,"Открыть NVCleanstall",27,198,293,55,OpenCleaner,true,"\uE8A7",17);
  var p=Glass(screen,822,459,522,285);
  Icon(p,"\uE74D",20,21,48,48,28,accent);Txt(p,"Удаление видеодрайвера",77,20,420,49,21,ink,true);
  Txt(p,"Откроется Display Driver Uninstaller. Выберите видеокарту и подтвердите удаление в самой утилите.",28,78,463,94,17,sub,false,false,true);
  Btn(p,"Удалить видеодрайвер",28,198,315,55,()=>LaunchTool(Bundle.Ddu),true,"\uE8A7",17);
 }
}
}
