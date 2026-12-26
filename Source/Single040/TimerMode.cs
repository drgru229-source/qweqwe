using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
namespace Ghost {
internal static class TimerMode {
 internal const string Argument="--timer-resolution";
 const string Entry="GhostInput Timer Resolution",RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string Session=@"Local\GhostInput.TimerResolution.";
 static string FileName=>Assembly.GetExecutingAssembly().Location;
 internal static string Command(string path)=>"\""+path+"\" "+Argument;
 [DllImport("ntdll.dll")]static extern int NtQueryTimerResolution(out uint coarse,out uint fine,out uint current);
 [DllImport("ntdll.dll")]static extern int NtSetTimerResolution(uint requested,byte enable,out uint actual);
 internal static string Format(uint n)=>(n/10000.0).ToString("0.000#")+" мс";
 internal static (uint fine,uint coarse,uint current) Query(){
  if(NtQueryTimerResolution(out uint hi,out uint lo,out uint now)<0||lo==0||hi<lo||now==0)throw new IOException("Windows не сообщила разрешение таймера.");
  return (lo,hi,now);
 }
 internal static string Registration(){
  using var k=Registry.CurrentUser.OpenSubKey(RunKey);
  return k?.GetValue(Entry) as string;
 }
 internal static bool Configured=>Registration()==Command(FileName);
 internal static bool Registered=>Registration()!=null;
 static void Save(string value){
  using var key=Registry.CurrentUser.CreateSubKey(RunKey);
  if(value==null)key.DeleteValue(Entry,false);else key.SetValue(Entry,value,RegistryValueKind.String);
  if(Registration()!=value)throw new IOException("Windows не подтвердила настройку автозапуска.");
 }
 static bool Signal(string name,bool set){
  if(!EventWaitHandle.TryOpenExisting(Session+name,out var h))return false;
  using(h)return set?h.Set():h.WaitOne(0);
 }
 internal static bool Running=>Signal("Ready",false);
 static void Stop(){
  Signal("Stop",true);
  using var owner=new Mutex(false,Session+"Owner");
  try{if(!owner.WaitOne(3500))throw new IOException("Фоновый режим ещё завершает работу. Повторите попытку.");}
  catch(AbandonedMutexException){}
  owner.ReleaseMutex();
 }
 internal static void Change(bool enable){
  string old=Registration();
  if(!enable){Save(null);Stop();return;}
  if(Command(FileName).Length>260)throw new IOException("Путь к EXE слишком длинный для автозапуска. Переместите файл ближе к корню диска.");
  if(Running&&Configured)return;
  if(Running)Stop();
  Query();
  Save(Command(FileName));
  try{
   using var child=Process.Start(new ProcessStartInfo(FileName,Argument){UseShellExecute=false});
   for(int i=0;i<100;i++){
    if(Running)return;
    if(child.WaitForExit(50))break;
   }
   throw new IOException("Не удалось подтвердить запрос минимального интервала. Проверьте запуск GhostInput в Windows.");
  }catch{Save(old);Signal("Stop",true);throw;}
 }
 internal static void Run(){
  try{
   if(!Configured)return;
   using var owner=new Mutex(true,Session+"Owner",out bool created);
   if(!created)return;
   try{
    using var stop=new EventWaitHandle(false,EventResetMode.ManualReset,Session+"Stop");
    using var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Session+"Ready");
    var target=Query().fine;
    if(NtSetTimerResolution(target,1,out var actual)<0)return;
    try{
     if(!Configured||actual>target)return;
     using var image=System.Drawing.Icon.ExtractAssociatedIcon(FileName);
     using var menu=new Forms.ContextMenuStrip();
     using var tray=new Forms.NotifyIcon{Icon=image,Text="GhostInput · Timer Resolution · "+Format(target),ContextMenuStrip=menu};
     menu.Items.Add("Запрошено "+Format(target)).Enabled=false;
     menu.Items.Add("Отключить и убрать из автозапуска",null,(s,e)=>{
      try{if(Configured)Save(null);stop.Set();}
      catch(Exception ex){Forms.MessageBox.Show(ex.Message,Entry);}
     });
     using var timer=new Forms.Timer{Interval=500};
     timer.Tick+=(s,e)=>{if(stop.WaitOne(0))Forms.Application.ExitThread();};
     timer.Start();tray.Visible=true;ready.Set();
     try{Forms.Application.Run();}finally{ready.Reset();tray.Visible=false;}
    }finally{NtSetTimerResolution(target,0,out _);}
   }finally{owner.ReleaseMutex();}
  }catch(Exception e){Debug.WriteLine(e.Message);Environment.ExitCode=1;}
 }
}
internal partial class Main{
 bool timerPage,timerChanging;
 DispatcherTimer timerRefresh;
 void StopTimerPanel(){timerRefresh?.Stop();timerRefresh=null;}
 async void SetResolution(bool on){
  if(timerChanging)return;
  timerChanging=true;
  try{
   Draw();
   await Task.Run(()=>TimerMode.Change(on));
  }catch(Exception ex){if(timerPage)Info("Timer Resolution",ex.Message);}
  finally{timerChanging=false;if(timerPage&&overlay==null)Draw();}
 }
 void TimerPage(){
  Txt(screen,"Timer Resolution",286,66,780,60,37,ink,true);
  Txt(screen,"Разрешение системного таймера Windows",289,120,840,36,17,sub);
  var a=Glass(screen,282,181,1061,272);
  Icon(a,"\uE916",19,15,51,48,27,accent);
  Txt(a,"Интервал таймера",78,15,489,48,22,ink,true);
  bool running=TimerMode.Running,configured=TimerMode.Configured,registered=TimerMode.Registered;
  bool active=running&&configured;
  string state=timerChanging?"Применение…":active?"Запрос активен":running?"Фоновый режим":registered?"Требуется запуск":"Стандартный режим";
  Box(a,786,20,247,40,18,sheen,edge);Box(a,802,35,10,10,5,running?colors[0]:muted);
  Txt(a,state,821,20,199,40,16,ink,true,true);
  var values=new System.Windows.Controls.TextBlock[3];
  string[] titles={"Сейчас в Windows","Минимальный интервал","Максимальный интервал"};
  for(int i=0;i<3;i++){
   int x=28+343*i;
   if(i>0)Box(a,x-21,94,1,93,0,hair);
   Txt(a,titles[i],x,89,310,36,17,sub);
   values[i]=Txt(a,"—",x,124,310,64,35,i==1?accent:ink,true);
  }
  Box(a,28,207,1005,1,0,hair);
  Txt(a,"Чем меньше интервал, тем выше разрешение таймера. Показания обновляются каждую секунду.",28,216,1000,44,16,sub);
  var b=Glass(screen,282,474,1061,259);
  Icon(b,"\uE768",19,15,51,48,24,accent);
  Txt(b,"Запуск при входе в Windows",78,15,695,48,22,ink,true);
  Txt(b,"GhostInput запрашивает минимальный интервал и сохраняет автозапуск в реестре текущего пользователя. После закрытия окна запрос поддерживает значок в трее. Оставьте EXE на месте.",29,64,995,66,17,sub,false,false,true);
  Txt(b,"Windows может ограничивать эффект для других программ. Возможен повышенный расход энергии.",29,126,999,44,16,sub,false,false,true);
  if(!timerChanging){
   if(!active)Btn(b,registered?"Повторить запуск":"Включить минимум и автозапуск",28,184,376,51,()=>SetResolution(true),true,"\uE916",17);
   if(running||registered)Btn(b,"Отключить и убрать из автозапуска",active?28:420,184,396,51,()=>SetResolution(false),false,"\uE711",17);
  }else Txt(b,"Ожидание ответа Windows…",28,184,690,51,17,accent);
  void Refresh(){
   try{
    var t=TimerMode.Query();
    values[0].Text=TimerMode.Format(t.current);values[1].Text=TimerMode.Format(t.fine);values[2].Text=TimerMode.Format(t.coarse);
   }catch{foreach(var v in values)v.Text="—";}
  }
  Refresh();
  timerRefresh=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  timerRefresh.Tick+=(s,e)=>{
   if(!timerPage||!IsLoaded){StopTimerPanel();return;}
   if(!timerChanging&&overlay==null&&(running!=TimerMode.Running||registered!=TimerMode.Registered||configured!=TimerMode.Configured)){Draw();return;}
   Refresh();
  };
  timerRefresh.Start();
 }
}
}
