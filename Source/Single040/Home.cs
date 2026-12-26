using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Diagnostics;
using System.Reflection;
using System.Net;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Runtime.InteropServices;
namespace Ghost {
internal partial class Main {
 bool home,glass=true,notice=true,updates;
 int theme,alpha=65,blur=40;
 Canvas backdrop;
 Image wallpaper;
 int renderedBlur=-1;
 List<Border> panels=new();
 void SetTheme(int t){theme=t;light=t==3;}
 internal void ReadOptions(string text){
  var a=text.Split(' ');if(a.Length<6){SetTheme(text.Contains("light")?3:0);return;}
  SetTheme(Math.Max(0,Math.Min(3,int.Parse(a[0]))));alpha=Math.Max(0,Math.Min(100,int.Parse(a[1])));blur=Math.Max(0,Math.Min(100,int.Parse(a[2])));
  glass=bool.Parse(a[3]);notice=bool.Parse(a[4]);updates=bool.Parse(a[5]);animations=a.Length<7||bool.Parse(a[6]);
 }
 void StylePanel(Border b){
  b.Opacity=glass?1-alpha*.007:1;
  if(!glass){b.Opacity=1-alpha*.003;b.Background=B(light?"#F4F2FA":theme==2?"#45454B":"#201F26");}
 }
 void Paint(){
  root.Background=B(new[]{"#13121E","#09090B","#44444B","#D4CBDD"}[theme]);
  // Blur the stationary backdrop once. Animating the pages never re-runs the blur pass.
  if(renderedBlur!=blur){
   wallpaper.Opacity=theme==1?.17:theme==2?.29:1;
   backdrop.Effect=blur==0?null:new BlurEffect{Radius=blur*.7,RenderingBias=RenderingBias.Performance};
   backdrop.Measure(new Size(1360,768));backdrop.Arrange(new Rect(0,0,1360,768));
   int factor=blur>=20?4:blur>=8?2:1;
   var raster=new System.Windows.Media.Imaging.RenderTargetBitmap(1360/factor,768/factor,96/factor,96/factor,PixelFormats.Pbgra32);
   raster.Render(backdrop);raster.Freeze();wallpaper.Source=raster;renderedBlur=blur;
  }
  foreach(var x in panels)StylePanel(x);
 }
 string exe=>Assembly.GetExecutingAssembly().Location;
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 bool Startup(){using var k=Registry.CurrentUser.OpenSubKey(RunKey);return (k?.GetValue("GhostInput") as string)==("\""+exe+"\"");}
 void Startup(bool on){using var k=Registry.CurrentUser.CreateSubKey(RunKey);if(on)k.SetValue("GhostInput","\""+exe+"\"");else k.DeleteValue("GhostInput",false);}
 void CheckRelease(){
  var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Updates","GhostInput.exe");
  if(!File.Exists(path))return;
  var version=AssemblyName.GetAssemblyName(path);
  if(version.Name!="GhostInput"||version.Version<=Assembly.GetExecutingAssembly().GetName().Version)return;
  Confirm("Доступна версия "+version.Version,"Файл "+path+"\nПроверьте источник. Подпись издателя не проверяется. Заменить EXE? Изменения вступят в силу при следующем запуске.","Заменить",()=>{
   string old=exe+".bak";if(File.Exists(old))throw new IOException("Сохраните предыдущую копию .bak в другом месте.");
   File.Move(exe,old);try{File.Copy(path,exe);}catch{if(!File.Exists(exe))File.Move(old,exe);throw;}
   Info("Обновление","Перезапустите GhostInput. Старая версия сохранена в файле .bak.");
  });
 }
 [DllImport("kernel32")] static extern bool GetPhysicallyInstalledSystemMemory(out ulong kb);
 string[] specs;
 void RefreshSpecs(){
  specs=Enumerable.Repeat("—",8).ToArray();
  try{
   using var cpu=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
   specs[0]=(cpu.GetValue("ProcessorNameString") as string??"—").Trim().Split(new[]{" with "," @ "},StringSplitOptions.None)[0];
   specs[1]=(Convert.ToInt32(cpu.GetValue("~MHz"))/1000d).ToString("0.##")+" ГГц";
  }catch{}
  try{
   using var cards=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
   long max=-1;
   foreach(var id in cards.GetSubKeyNames().Where(x=>x.Length==4)){
    using var k=cards.OpenSubKey(id);long size=Convert.ToInt64(k.GetValue("HardwareInformation.qwMemorySize"));
    if(size<=max||!(k.GetValue("DriverDesc") is string name))continue;
    max=size;specs[2]=name;specs[3]=size>0?(size/1073741824d).ToString("0.#")+" ГБ":"—";
   }
  }catch{}
  try{if(GetPhysicallyInstalledSystemMemory(out var kb))specs[4]=(kb/1048576d).ToString("0.#")+" ГБ";
   var drive=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));specs[6]=drive.Name+"   "+(drive.TotalSize>>30)+" ГБ";specs[7]=(1-drive.TotalFreeSpace/(double)drive.TotalSize).ToString("P0");
  }catch{}
  try{
   var raw=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\mssmbios\Data","SMBiosData",null) as byte[];
   for(int i=8;raw!=null&&i+4<raw.Length;){
    int len=raw[i+1];if(len<4||i+len>raw.Length)break;
    if(raw[i]==17&&len>=23&&BitConverter.ToUInt16(raw,i+12)!=0){
     int speed=BitConverter.ToUInt16(raw,i+(len>=34?32:21));
     if(speed>0&&speed<65535)specs[5]=speed+" MT/s";
     specs[4]+=raw[i+18]==26?" DDR4":raw[i+18]==34?" DDR5":raw[i+18]==24?" DDR3":"";break;
    }
    i+=len;while(i+1<raw.Length&&(raw[i]!=0||raw[i+1]!=0))i++;i+=2;
   }
  }catch{}
 }
 void Toggle(Canvas p,string title,double x,double y,double width,bool value,Action<bool> apply,Action refresh=null){
  Txt(p,title,x,y,width-54,44,16);
  Box(p,x+width-49,y+9,48,26,13,value?"#B994EE":"#74717D",edge);
  Box(p,x+width-(value?25:46),y+12,20,20,10,"White");
  Click(p,title,x,y,width,44,()=>{apply(!value);SavePrefs();if(refresh==null)Draw();else refresh();});
 }
 void Heading(Canvas p,string title,string glyph,string desc){
  Icon(p,glyph,17,18,40,44,25,accent);Txt(p,title,65,13,310,38,21,ink,true);Txt(p,desc,65,48,323,25,14,sub);
 }
 void Range(Canvas p,string label,int y,int v,Action<int> change){
  Txt(p,label,344,y,193,28,15);var value=Txt(p,v+"%",551,y,62,28,15,accent,true,true);
  var slider=At(p,new Slider{Maximum=100,Value=v,IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,TickFrequency=1},342,y+31,268,30);
  System.Windows.Automation.AutomationProperties.SetName(slider,label);
  slider.ValueChanged+=(s,e)=>{int num=(int)e.NewValue;value.Text=num+"%";change(num);Paint();};
  slider.LostMouseCapture+=(s,e)=>Guard(SavePrefs);slider.KeyUp+=(s,e)=>Guard(SavePrefs);
 }
 void Home(){
  Txt(screen,"Главная",286,70,550,60,37,ink,true);
  Txt(screen,"Обзор системы",289,127,550,30,17,sub);
  if(specs==null)RefreshSpecs();
  var a=Glass(screen,282,181,530,267);Heading(a,"Оборудование","\uE950","Информация о системе");
  Btn(a,"Обновить данные",340,21,172,40,()=>{RefreshSpecs();Draw();},false,"\uE72C",14);
  for(int i=0;i<4;i++){
   double y=88+i*41;
   Txt(a,new[]{"CPU","GPU","RAM","Диск"}[i],24,y,64,34,16,accent,true);
   Txt(a,specs[2*i],91,y,309,34,16);
   Txt(a,specs[2*i+1],401,y,122,34,15,ink,true,true);
  }
  MonitorPanel();
  var c=Glass(screen,282,465,410,282);Heading(c,"Системные настройки","\uE713","Параметры программы");
  Toggle(c,"Запускать вместе с Windows",22,94,363,Startup(),Startup);
  Toggle(c,"Уведомления об оптимизации",22,148,363,notice,v=>notice=v);
  Toggle(c,"Автопроверка обновлений",22,202,363,updates,v=>updates=v);
  Txt(c,"При запуске из папки Updates",23,243,365,25,13,muted);
  var d=Glass(screen,709,465,635,282);Heading(d,"Внешний вид","\uE7F4","Тема и эффекты интерфейса");
  for(int i=0;i<4;i++){
   int idx=i;int x=18+76*i;
   var tile=Box(d,x,121,68,77,15,new[]{"#35243F","#111116","#575762","#ECECF3"}[i],i==theme?ink:edge);
   if(i==0)tile.Background=Grad("#9F395A","#534A95",44);
   if(i==theme){tile.BorderThickness=new Thickness(2);Icon(d,"\uE73E",x+17,140,35,34,21,i==3?"Black":"White");}
   string name=new[]{"Liquid","Тёмная","Серая","Светлая"}[i];
   Txt(d,name,x-3,201,74,32,14,ink,i==theme,true);
   Click(d,name,x,119,68,116,()=>{SetTheme(idx);SavePrefs();Draw();});
  }
  Box(d,326,95,1,162,0,hair);
  Range(d,"Прозрачность",83,alpha,v=>alpha=v);
  Range(d,"Размытие фона",148,blur,v=>blur=v);
  Toggle(d,"Эффекты стекла",344,215,265,glass,v=>glass=v);
 }
}
}
