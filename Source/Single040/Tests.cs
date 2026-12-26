using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
namespace Ghost {
internal sealed class GameMemory:IGameStore{
 public Dictionary<string,string> Fields=new();
 public Dictionary<int,string[]> Logs=new();
 public string Fail;
 public string Read(RegItem r)=>Fields.TryGetValue(r.Identity,out string s)?s:"-";
 public void Write(RegItem r,string value){if(r.Identity==Fail){Fail=null;throw new IOException();}Fields[r.Identity]=value;}
 public string[] Saved(Profile p)=>Logs.TryGetValue(p.Id,out var v)?v:null;
 public void Save(Profile p,string[] before)=>Logs.Add(p.Id,before);
 public void Forget(Profile p)=>Logs.Remove(p.Id);
 public void Verify(Profile p){}
}
internal class Tests {
 static int n;
 static void Check(bool value){n++;if(!value)throw new Exception("Test "+n);}
 static void Fails(Action fn){try{fn();}catch{Check(true);return;}throw new Exception("Expected rejection");}
 static Button Find(DependencyObject node,string title){
  if(node is Button b&&System.Windows.Automation.AutomationProperties.GetName(b)==title&&b.IsEnabled)return b;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){
   var c=Find(VisualTreeHelper.GetChild(node,i),title); if(c!=null)return c;
  }
  return null;
 }
 static void Click(Main w,string name){
  var b=Find(w.root,name); if(b==null)throw new Exception("No button "+name);
  b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));n++;
 }
 static void Render(Main win,string name){
  var root=win.root;root.Measure(new Size(1360,768));root.Arrange(new Rect(0,0,1360,768));root.UpdateLayout();
  var b=new RenderTargetBitmap(1360,768,96,96,PixelFormats.Pbgra32);
  b.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));
  using var f=File.Create(name+".png");png.Save(f);
 }
 [STAThread] public static void Main(){try{Run();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}} static void Run(){
  FormatV1.Integrity();
  Check(Owner.Available());
  Fails(()=>Activation.Resource("Catalog"));
  var hw=Activation.Hardware();
  Owner.RequireHost();
  var otherHost=(byte[])hw.Clone();otherHost[0]^=1;
  Fails(()=>Owner.BoundPath(otherHost));
  Fails(()=>Activation.Resource(Bundle.Preset));
  Fails(()=>Activation.Resource("WU.tweaks.json"));
  Fails(()=>{var unavailable=WinUtil.All;});
  using var a=new Activation(hw,null);
  Check(FormatV1.Request(a.Code).Length==416);
  var valid=Owner.Issue(a.Code);
  Check(a.Unlock(valid,false));
  Check(!a.Unlock("bad",false));
  using var other=new Activation(hw,null);
  Check(!other.Unlock(valid,false));
  var damaged=FormatV1.Decode(valid,FormatV1.LicenseTag,448);
  damaged[44]^=1;Check(!a.Unlock(FormatV1.LicenseTag+FormatV1.Encode(damaged),false));
  Fails(()=>Owner.Issue("GIH1-abc"));
  var check=FormatV1.Random(64);var encrypted=Owner.Seal(check,"a",hw);
  Check(FormatV1.Open(check,"a",encrypted).SequenceEqual(hw));encrypted[17]^=1;
  Fails(()=>FormatV1.Open(check,"a",encrypted));
  var random=FormatV1.Encode(FormatV1.Random(32));var backup=Owner.Backup(random);
  Check(Owner.ReadBackup(random,backup).SequenceEqual(Owner.Load()));
  Fails(()=>Owner.ReadBackup(random+"!",backup));
  Console.WriteLine("Passed offline activation, data integrity and owner backup tests");
  var p=new Plan();var memory=new GameMemory();var native=new Native(memory);
  Check(p.All.Count==native.Profiles.Count);
  foreach(var t in p.All){
   var prof=native.Profiles[t.Id];Check(prof.Admin==(t.Scope=="M"));
   native.Change(t.Id,true);Check(native.Current(t.Id)==true);native.Restore(t.Id);Check(native.Current(t.Id)==null);
   native.Change(t.Id,false);Check(native.Current(t.Id)==false);native.Restore(t.Id);Check(native.Current(t.Id)==null);
   native.Change(t.Id,true);var key=prof.Items[0];memory.Write(key,native.Off[t.Id]);Fails(()=>native.Restore(t.Id));
   memory.Write(key,key.Target);native.Change(t.Id,false);Check(native.Current(t.Id)==false);native.Restore(t.Id);Check(native.Current(t.Id)==null);
   p.Set(t,true);
  }
  string cfg=p.Cfg();Check(p.Read(cfg)==0&&p.Cfg()==cfg);
  string tmp;
  using(var kit=new Bundle()){
   tmp=kit.Folder;
   var spec=Nvidia.Prepare(kit);Check(File.Exists(spec.FileName)&&File.Exists(spec.Arguments.Trim('"')));
   Check(Nvidia.Count()==38);Check(System.Xml.Linq.XDocument.Load(spec.Arguments.Trim('"')).Descendants("ProfileSetting").Count()==38);
   Check(File.Exists(kit.Extract(Bundle.Cleaner)));Check(File.Exists(kit.Extract(Bundle.Realtek)));Check(File.Exists(kit.Extract(Bundle.Policy)));
  }
  Check(!Directory.Exists(tmp));
  Check(Bundle.Preset=="private net settings2.spg");
  foreach(string label in new[]{Bundle.Preset,"WU.tweaks.json","WU.dns.json"}){
   using var input=Activation.Resource(label);
   using var copy=new MemoryStream();input.CopyTo(copy);
   string file=label==Bundle.Preset?Path.Combine("Assets",label):Path.Combine("Assets","WinUtil",label.Substring(3));
   Check(copy.ToArray().SequenceEqual(File.ReadAllBytes(file)));
   using var sealedResource=typeof(Activation).Assembly.GetManifestResourceStream(label);
   using var raw=new MemoryStream();sealedResource.CopyTo(raw);
   Check(!raw.ToArray().SequenceEqual(copy.ToArray()));
  }
  Check(WinUtil.Fields(WinUtil.Pack).Contains(@"U\Software\Microsoft\GameBar|AutoGameModeEnabled"));
  Check(WinUtil.Fields(WinUtil.All.Keys).Count>80);
  Check(WinUtil.Pack.Length==18&&WinUtil.Pack.Distinct().Count()==18);
  Check(WinUtil.Run(WinUtil.All.Keys.ToArray(),false,true)==WinUtil.All.Count);
  using(var kit=new Bundle()){
   Check(File.Exists(kit.UnpackDdu()));Check(File.Exists(kit.Extract(Bundle.Tcp)));Check(File.Exists(kit.Extract(Bundle.Device)));Check(File.Exists(kit.Extract(Bundle.Preset)));
   Check(File.Exists(Path.Combine(kit.Folder,"Settings","Settings.xml")));
  }
  Check(PowerPreset.All.Count==7);
  var current=PowerApi.Active();Console.WriteLine("Active: "+PowerApi.Name(current));
  foreach(var item in PowerPreset.All){
   Check(item.Items.Count==177&&item.Items.Select(x=>x.Key).Distinct().Count()==177);
   if(PowerApi.Name(item.Id)!=null)Console.WriteLine(item.Title+" "+PowerApi.Match(item.Id,item)+"/354");
  }
  var unit=new InputUnit{name="Receiver"};unit.sources[IntPtr.Zero]=0;Check(unit.Kind()==0);unit.sources[new IntPtr(1)]=1;Check(unit.Kind()==null);unit.boot.Add(1);Check(unit.Kind()==1);unit.boot.Add(0);unit.name="LAMZU Pro 1K Receiver";Check(unit.Kind()==0);
  var sim=new GameMemory();var g=new GameLogic(sim);Check(g.Profiles.Count==30&&g.Profiles.Count(t=>t.Inform)==1&&g.Profiles.Sum(t=>t.Items.Count)==97&&g.Profiles.Count(t=>t.RestoreOnly)==1);
  Check(g.Profiles.Where(t=>t.Cat==5).Select(t=>t.Id).OrderBy(n=>n).SequenceEqual(new[]{15,22}));
  foreach(var t in g.Profiles){
   if(t.Inform||t.RestoreOnly){
    Fails(()=>g.Apply(t));Check(!g.Matches(t)&&sim.Logs.Count==0);
    if(t.RestoreOnly){
     sim.Save(t,Enumerable.Repeat("-",t.Items.Count).ToArray());
     foreach(var r in t.Items)sim.Write(r,r.Target);
     Check(!g.Matches(t));g.Undo(t);Check(t.Items.All(r=>sim.Read(r)=="-"));
    }
    continue;
   }
   if(t.Id==15){
    Check(t.Items.Count==6&&t.Items.All(r=>r.Path.Contains("ControlSet001")));
    var legacy=t.JournalItems(4);Check(legacy.All(r=>r.Path.Contains("CurrentControlSet")));
    Fails(()=>t.JournalItems(5));sim.Save(t,Enumerable.Repeat("-",4).ToArray());
    foreach(var field in legacy)sim.Write(field,field.Target);
    g.Undo(t);Check(legacy.All(r=>sim.Read(r)=="-")&&sim.Saved(t)==null);
   }
   var before=t.Items.Select(sim.Read).ToArray();
   if(t.Items.Count>1){sim.Fail=t.Items.Last().Identity;Fails(()=>g.Apply(t));Check(before.SequenceEqual(t.Items.Select(sim.Read))&&sim.Saved(t)==null);}
   g.Apply(t);Check(g.Matches(t));Fails(()=>g.Apply(t));
   foreach(var overlap in g.Profiles.Where(x=>t.Conflicts(x)))Fails(()=>g.Apply(overlap));
   var item=t.Items.First();sim.Write(item,"SExternal");Fails(()=>g.Undo(t));sim.Write(item,item.Target);
   g.Undo(t);Check(before.SequenceEqual(t.Items.Select(sim.Read)));
  }
  Console.WriteLine("HPET "+InputSettings.Hpet(out var id)+" "+id);
  if(id!=null)Check(InputSettings.Command(id,true).Arguments.StartsWith("/enable-device"));
  try{Console.WriteLine("Mouse "+InputSettings.Mouse()[2]);}catch(Exception e){Console.WriteLine(e.Message);}
  Check(Ghost.Main.FormatLoad(1,.03)=="<0,1%"&&Ghost.Main.FormatLoad(1,0)=="0%"&&Ghost.Main.FormatLoad(1,null)=="—");
  Check(Bundle.Profile=="Ghost Precision.nip");
  var q=TimerMode.Query();Console.WriteLine("Timer: "+q.fine+" "+q.coarse+" now="+q.current);Check(q.fine<=q.coarse&&q.fine>0);
  Check(TimerMode.Command(@"C:\My Folder\Test.exe")=="\"C:\\My Folder\\Test.exe\" --timer-resolution");
  var dGPU=new Dictionary<string,double>();
  GpuEngines.Add(dGPU,"pid_1_luid_0x0_0x2_phys_0_eng_0_engtype_3D",19.1,null);
  GpuEngines.Add(dGPU,"pid_2_luid_0x0_0x2_phys_0_eng_0_engtype_3D",25.9,null);
  GpuEngines.Add(dGPU,"pid_1_luid_0x0_0x2_phys_0_eng_1_engtype_Video",38,null);
  GpuEngines.Add(dGPU,"pid_1_luid_0x0_0x3_phys_0_eng_1_engtype_Video",90,"luid_0x0_0x2_");
  Check(dGPU.Count==2&&dGPU.Values.Max()==45);
  foreach(var u in InputUnit.Scan())Console.WriteLine("HID "+u.name+" "+u.Kind()+" port "+u.port+" hub "+u.hub+" composite="+PolicyTool.Composite(u));
  using(var meter=new Counters()){
   meter.Sample();System.Threading.Thread.Sleep(1100);var v=meter.Sample();
   Console.WriteLine("Load/temp: "+string.Join(" ",v.Select(n=>n?.ToString("0.0")??"—")));Check(v[0].HasValue&&v[2].HasValue);for(int i=0;i<3;i++){System.Threading.Thread.Sleep(1010);var gpu=meter.Sample()[1];Console.WriteLine("GPU Engine: "+gpu);Check(!gpu.HasValue||gpu>=0&&gpu<=100);}
  }
  var app=new Application();var view=new AccessUI(a);view.Preview("Activation.png");var win=new Main();win.ReadOptions("0 65 40 True True False");win.Draw();
  foreach(var t in win.game.Profiles){
   Check(t.Files.Length>4&&t.Desc.Length>30&&t.Brief.Length>20);
   foreach(var item in t.Items){
    try {var now=win.game.Db.Read(item);Check(now.Length>0);}
    catch(UnauthorizedAccessException){Console.WriteLine("Read restricted: "+item.Key);}
    catch(System.Security.SecurityException){Console.WriteLine("Read restricted: "+item.Key);}
   }
  }
   Click(win,"Главная");Click(win,"Обновить данные");Render(win,"Home");Click(win,"°C");Click(win,"Нагрузка");Check(Find(win.root,"Тема")==null);var sliders=win.screen.Children.OfType<Canvas>().SelectMany(c=>c.Children.OfType<Slider>()).ToList();Check(sliders.Count==2);foreach(var slider in sliders){var original=slider.Value;slider.Value=0;Check(slider.Value==0);slider.Value=100;Check(slider.Value==100);slider.Value=original;}Click(win,"Windows Tweaks");Render(win,"WindowsTweaks");Check(Find(win.root,"Параметры быстродействия")!=null);
  Check(Find(win.root,"Права")==null&&Find(win.root,"Кому применить")==null&&Find(win.root,"Экспорт CFG")!=null);
  var real=win.native;var db=new GameMemory();win.native=new Native(db);
  Check(win.WindowsSnapshot().Map.Count==0);
  win.native.Change("P070",true);win.native.Change("P006",false);
  var exported=new Plan();Check(exported.Read(win.WindowsSnapshot().Cfg())==0&&exported.Map.Count==2&&exported.Map["P070"]&&!exported.Map["P006"]);
  win.plan.Read("P070;-");Check(!win.WindowsSnapshot().Map["P070"]&&win.native.Current("P070")==true);
  win.plan.Map.Clear();win.native=real;
  Click(win,"Твик P070");Check(win.plan.Map.Count==1);
  Click(win,"Применить");Click(win,"Применить изменения");Click(win,"Отмена");
  Click(win,"Сбросить фильтры");Click(win,"Все категории");Render(win,"Groups");Click(win,"Закрыть");
  Click(win,"Сверить CFG");Click(win,"Закрыть");Check(Find(win.root,"Оборудование")==null);Click(win,"Timer Resolution");Render(win,"TimerResolution");Check(Find(win.root,"Включить минимум и автозапуск")!=null||Find(win.root,"Повторить запуск")!=null||Find(win.root,"Отключить и убрать из автозапуска")!=null);Click(win,"Interrupt Policy");Render(win,"InterruptPolicy");if(Environment.GetEnvironmentVariable("GHOST_VERIFY_POLICY")=="1")foreach(var u in InputUnit.Scan().Where(PolicyTool.Composite)){var selection=PolicyTool.Open(u,true);Console.WriteLine(u.name+" -> "+selection);Check(selection.Contains("Port_#"));}Click(win,"Nvidia");Render(win,"NvidiaProfile");Check(Find(win.root,"Открыть NVCleanstall")!=null&&Find(win.root,"Удалить видеодрайвер")!=null);Check(Find(win.root,"Импорт профиля")!=null&&Find(win.root,"Панель управления NVIDIA")!=null);
  Click(win,"План питания");Render(win,"Power");Click(win,"Батарея");Click(win,"Ghost Boost");Render(win,"PlanDetails");Click(win,"Закрыть");Click(win,"От сети");Check(current==PowerApi.Active());
  Click(win,"Активация Windows");Render(win,"ActivationWindows");Check(Find(win.root,"Активировать Windows")!=null);Check(Find(win.root,"DeviceCLeanup")!=null&&Find(win.root,"Tcp Optimizer")!=null);
  Check(Find(win.root,"Скопировать")!=null);
  Check(win.screen.Children.OfType<Canvas>().SelectMany(c=>c.Children.OfType<TextBox>()).Any(f=>f.IsReadOnly&&f.Text=="slmgr.vbs /ato"));
  var command=Ghost.Main.ActivationCommand();Check(command.UseShellExecute&&command.Verb=="runas"&&File.Exists(command.FileName)&&command.Arguments.Contains("/ato"));
  Click(win,"Windows Tweaks");Check(Find(win.screen,"WinUtil")==null);Click(win,"WinUtil");Render(win,"WinList");
  Check(Find(win.root,"Лицензия MIT")==null&&WinUtil.Read("LICENSE").Contains("MIT License"));
  Check(win.WinMatches().Length==69);Click(win,"Основные");Check(win.WinMatches().Length==18);
  Click(win,"Все");win.search.Text="Game Mode";Check(win.WinMatches().SequenceEqual(new[]{"WPFToggleGameMode"}));
  Click(win,"Подробнее");Click(win,"Назад");Click(win,"Сбросить");
  Check(win.WinMatches().Length==69);
  Click(win,"Профиль WinUtil");Render(win,"WinPack");Click(win,"Отмена");Click(win,"Gaming Tweaks");Check(Find(win.root,"Профиль WinUtil")==null);
  Click(win,"Сеть");Render(win,"Network");Click(win,"Windows Tweaks");
  Click(win,"Низкий риск");Click(win,"Выбрать низкий риск");Click(win,"Добавить");Check(win.plan.Map.Count>10);
  Click(win,"Применить");Click(win,"Очистить");Click(win,"Сбросить фильтры");
  win.search.Text="микрофон";Render(win,"Search");win.Detail(win.plan.All.Single(t=>t.Id=="P035"));Render(win,"Detail");
  win.light=true;win.Draw();Render(win,"Light");win.light=false;win.Draw();win.plan.Read(cfg);win.Review();Render(win,"Review");
  win.light=false;win.plan.Map.Clear();win.Draw();win.native=native;win.search.Text="L008";Click(win,"Твик L008");Click(win,"Выбрать");Check(win.plan.Map["L008"]);Click(win,"Твик L008");Click(win,"Выбрать");Check(!win.plan.Map["L008"]);
  win.search.Text="";win.plan.Map.Clear();win.plan.Read("P070;+\nP006;-");win.Draw();Render(win,"Switches");win.plan.Map.Clear();win.game=g;
  Click(win,"Gaming Tweaks");Render(win,"GamingTweaks");Check(Find(win.root,"Акселерация мыши")!=null&&Find(win.root,"Высокоточный таймер (HPET)")!=null);
  foreach(string tab in new[]{"Процессор","Питание","Устройства","Система","NVIDIA","Игры и экран"}){Click(win,tab);Render(win,tab);}
  Click(win,"Настройка 6");Render(win,"GameDetails");Click(win,"Включить профиль");Check(g.Matches(g.Profiles.Single(t=>t.Id==6)));Click(win,"Понятно");Click(win,"Настройка 6");Click(win,"Вернуть исходные значения");Check(sim.Logs.Count==0);
  // Exercise the real WPF clocks without touching the user's preferences or system settings.
  void Tick(int ms){
   var loop=new System.Windows.Threading.DispatcherFrame();
   var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
   timer.Tick+=(s,e)=>{timer.Stop();loop.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(loop);
  }
  win.ReadOptions("0 65 40 True True False False");Check(!win.animations);
  win.ReadOptions("0 65 40 True True False");Check(win.animations);
  win.Draw();win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-9000;win.Top=-9000;win.ShowInTaskbar=false;win.ShowActivated=false;win.Show();Tick(100);
  var logoWindow=win.Splash();logoWindow.WindowStartupLocation=WindowStartupLocation.Manual;logoWindow.Left=-9000;logoWindow.Top=-9000;logoWindow.ShowActivated=false;
  logoWindow.Show();Tick(480);Check(logoWindow.IsVisible&&((Image)logoWindow.Content).Opacity>.5);Tick(1000);Check(!logoWindow.IsVisible);
  double Y()=>((TranslateTransform)win.navMark.RenderTransform).Y;
  var marker=win.navMark;
  var previous=win.screen;
  Click(win,"Главная");
  Check(!previous.IsEnabled&&!previous.IsHitTestVisible);
  Check(win.screen.HasAnimatedProperties&&win.navMark==marker);
  Tick(90);
  double middle=Y();
  Check(middle>=0&&middle<2*Ghost.Main.NavStep);
  Click(win,"Interrupt Policy");
  Check(Math.Abs(Y()-middle)<.1);
  Tick(480);
  Click(win,"Windows Tweaks");Click(win,"Gaming Tweaks");
  Tick(650);
  Check(Math.Abs(Y()-2*Ghost.Main.NavStep)<.01&&win.screen.Opacity==1);
  Check(((Canvas)win.screen.Parent).Children.Count==1);
  var gamingPage=win.screen;var oldBody=win.gameBody;
  Click(win,"Процессор");Check(oldBody!=win.gameBody&&!oldBody.IsEnabled&&gamingPage==win.screen);
  Click(win,"Питание");Click(win,"Устройства");Click(win,"NVIDIA");Tick(440);
  Check(win.gameViewport.Children.Count==1&&win.gameBody.Opacity==1);
  Check(Find(win.root,"Настройка 15")!=null);
  Click(win,"Сеть");Tick(510);
  Check(win.screen.Opacity==1&&Find(win.root,"Windows Tweaks")!=null&&Find(win.root,"Процессор")==null);
  Click(win,"Главная");Click(win,"Обновить данные");Check(!win.screen.HasAnimatedProperties);Tick(3400);Render(win,"HomeLive");Click(win,"°C");Render(win,"TempLive");Click(win,"Нагрузка");
  Click(win,"Настройки");Check(Find(win.root,"Анимации интерфейса")!=null);Click(win,"Закрыть");
  Click(win,"Windows Tweaks");Tick(520);Click(win,"Есть последствия");Click(win,"Высокий риск");
  Check(Find(win.root,"Применить")!=null);Click(win,"Главная");
  win.animations=false;Click(win,"Windows Tweaks");
  Check(!win.screen.HasAnimatedProperties&&Y()==Ghost.Main.NavStep&&((Canvas)win.screen.Parent).Children.Count==1);
  Click(win,"Gaming Tweaks");Click(win,"Система");Check(!win.gameBody.HasAnimatedProperties);
  win.Close();
  Console.WriteLine("Passed "+n+" checks. No system changes.");
 }
}
}
