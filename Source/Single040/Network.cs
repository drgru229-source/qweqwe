using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Ghost {
internal sealed class Adapter {
 public string Name,Version,Id;
 public string[] Hardware;
 public static List<Adapter> Detect(){
  var list=new List<Adapter>();
  var cards=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.NetworkInterfaceType==NetworkInterfaceType.Ethernet).ToArray();
  using var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\PCI");
  if(root==null)return list;
  foreach(string pci in root.GetSubKeyNames().Where(s=>s.StartsWith("VEN_10EC",StringComparison.OrdinalIgnoreCase))){
   using var dev=root.OpenSubKey(pci);if(dev==null)continue;
   foreach(string instance in dev.GetSubKeyNames()){
    using var sub=dev.OpenSubKey(instance);var driver=sub?.GetValue("Driver") as string;
    if(driver==null||!driver.StartsWith("{4d36e972-e325-11ce-bfc1-08002be10318}",StringComparison.OrdinalIgnoreCase))continue;
    using var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\"+driver);
    string guid=k?.GetValue("NetCfgInstanceId") as string;
    var nic=cards.FirstOrDefault(n=>n.Id.Equals(guid,StringComparison.OrdinalIgnoreCase));if(nic==null)continue;
    var ids=(sub.GetValue("HardwareID") as string[]??new string[0]).Concat(sub.GetValue("CompatibleIDs") as string[]??new string[0]).Where(s=>s.StartsWith(@"PCI\VEN_10EC&DEV_",StringComparison.OrdinalIgnoreCase)).ToArray();
    list.Add(new Adapter{Name=nic.Description,Id=nic.Id,Version=k.GetValue("DriverVersion") as string??"—",Hardware=ids});
   }
  }
  return list;
 }

}
internal partial class Main {
 void Motion(FrameworkElement el){
  if(!CanMove)return;
  var t=new TranslateTransform();el.RenderTransform=t;
  var span=TimeSpan.FromMilliseconds(215);
  t.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(9,0,span){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
  el.BeginAnimation(OpacityProperty,new DoubleAnimation(.55,1,span));
 }
 void Hover(Button b,bool on){
  var color=C(light?"#1875479C":"#19FFFFFF");
  var clear=Color.FromArgb(0,color.R,color.G,color.B);
  Color start=b.Background is SolidColorBrush old&&old.Color.A!=0?old.Color:clear;
  var end=on?color:clear;
  var brush=new SolidColorBrush(end);b.Background=brush;
  if(CanMove)brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(start,end,Ms(on?130:175)){
   EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
  });
 }
 void Admin(string arg){
  if(WindowsStore.Elevated){Info("Права","Программа запущена от администратора.");return;}
  if(plan.Map.Count>0)arg+=" --selection="+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(plan.Cfg()));
  Confirm("Перезапустить от администратора?","Windows запросит разрешение. Выбор сохранится. После запуска проверьте его и повторите действие.","Перезапустить",()=>{
   using var child=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,arg){UseShellExecute=true,Verb="runas"});
   if(child!=null){exiting=true;Close();}
  });
 }
 Process setup;
 void InstallRealtek(){
  if(setup!=null&&!setup.HasExited){Info("Realtek","Мастер установки уже запущен.");return;}
  setup?.Dispose();setup=null;
  using var package=new Bundle();var path=package.Extract(Bundle.Realtek);
  try{setup=package.Start(new ProcessStartInfo(path){WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=true,Verb="runas"});}
  catch(System.ComponentModel.Win32Exception e)when(e.NativeErrorCode==1223){}
 }
 void NetworkPage(){
  Txt(screen,"Сеть",286,66,550,60,37,ink,true);
  Txt(screen,"Ethernet    /    Realtek",288,120,700,34,17,sub);
  var p=Glass(screen,282,174,1062,393);
  Icon(p,"\uE839",24,22,44,44,31,accent);
  Txt(p,"Драйвер Realtek Ethernet",84,20,920,51,23,ink,true);
  Adapter nic=null;
  try{nic=Adapter.Detect().FirstOrDefault();}catch(Exception){}
  Txt(p,nic?.Name??"Адаптер Realtek PCIe не обнаружен",32,84,995,56,28,ink,true);
  Txt(p,"Установленная версия    "+(nic?.Version??"—"),33,144,965,37,18,sub);
  Box(p,32,201,992,1,0,hair);
  Txt(p,"Локальный установщик из NETWORK.rar    ·    RealtekNetadaptercx.exe",32,215,991,39,17,accent,true);
  Txt(p,"Откроется мастер Realtek. Во время установки сеть может временно отключиться.",32,252,991,39,17,sub);
  Btn(p,"Установить драйверы Realtek",32,311,365,54,InstallRealtek,true,"\uE896",17);
 }
}
}
