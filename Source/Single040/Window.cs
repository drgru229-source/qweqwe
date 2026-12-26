using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Automation;
using System.Windows.Shapes;
using System.Reflection;
using System.Collections.Generic;

using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Path=System.IO.Path;
[assembly:AssemblyTitle("GhostInput")]
[assembly:AssemblyVersion("0.4.3.0")]
namespace Ghost {
internal partial class Main:Window {
 [STAThread] public static void MainEntry(){
  bool timer=Environment.GetCommandLineArgs().Contains(TimerMode.Argument);
  try{
   FormatV1.Integrity();
   if(timer){using var device=new Activation();if(device.Restore())TimerMode.Run();return;}
   StartLicensed();
  }catch(Exception e){if(!timer)MessageBox.Show(e.Message,"GhostInput · Активация",MessageBoxButton.OK,MessageBoxImage.Error);}
 }
 static void StartLicensed(){
  var app=new Application();
  app.DispatcherUnhandledException+=(s,e)=>{MessageBox.Show(e.Exception.Message,"GhostInput");e.Handled=true;};
  using var single=new System.Threading.Mutex(true,@"Local\GhostInput_WindowsTweaks_01",out bool first);
  if(!first){
   bool entered=false;
   if(Environment.GetCommandLineArgs().Any(a=>a=="--winutil"||a=="--gaming"||a=="--network"||a=="--windows"||a=="--power")){
    try{entered=single.WaitOne(6000);}catch(System.Threading.AbandonedMutexException){entered=true;}
   }
   if(!entered){MessageBox.Show("GhostInput уже открыт.");return;}
  }
  try{
   app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
   using(var device=new Activation()){
    if(!device.Restore()){
     var prompt=new AccessUI(device);
     if(prompt.ShowDialog()!=true||!device.Restore()){app.Shutdown();return;}
    }
   }
   app.ShutdownMode=ShutdownMode.OnLastWindowClose;
   new Main().RunApp(app);
  }finally{single.ReleaseMutex();}
 }
 internal Canvas root=new(){Width=1360,Height=768,ClipToBounds=true};
 internal Canvas screen;
 internal Plan plan=new();
 internal Native native=new(new WindowsStore());
 bool network=Environment.GetCommandLineArgs().Contains("--network");
 internal bool light=false;
 string prefs=>Path.Combine(Engine.Folder,"preferences.txt");
 string ink=>light?"#221D31":"#FFFBFF";
 string sub=>light?"#534A62":"#D4CCDD";
 string muted=>light?"#645972":"#BBB2C6";
 string accent=>light?"#66409D":"#D8BCFF";
 string hair=>light?"#271C1431":"#2DFFFFFF";
 string edge=>light?"#7EFFFFFF":"#52FFFFFF";
 string sheen=>light?"#77FFFFFF":"#18FFFFFF";
 string active=>light?"#B9FFFFFF":"#42DAC8FA";
 string[] colors=>light?new[]{"#066445","#8B4909","#A32347"}:new[]{"#8CE8BF","#FFD091","#FF9DB2"};
 string[] levels={"Низкий риск","Есть последствия","Высокий риск"};
 string[] tabs={"Главная","Windows Tweaks","Gaming Tweaks","WinUtil","Сеть","Nvidia","Timer Resolution","Interrupt Policy","План питания","Активация Windows","DeviceCLeanup","Tcp Optimizer","Настройки"};
 string[] icons={"\uE80F","\uE782","\uE7FC","\uE90F","\uE701","\uE7F4","\uE916","\uE9D9","\uE945","\uE8D7","\uE74D","\uE839","\uE713"};
 static Color C(string s)=>(Color)ColorConverter.ConvertFromString(s);
 static Brush B(string s){var b=new SolidColorBrush(C(s));b.Freeze();return b;}
 static LinearGradientBrush Grad(string a,string b,double angle=85)=>new(C(a),C(b),angle);
 static T At<T>(Canvas parent,T item,double x,double y,double w,double h) where T:FrameworkElement {
  item.Width=w; item.Height=h;Canvas.SetLeft(item,x);Canvas.SetTop(item,y);parent.Children.Add(item);return item;
 }
 static Canvas Area(Canvas p,double x,double y,double w,double h)=>At(p,new Canvas(),x,y,w,h);
 Border Box(Canvas p,double x,double y,double w,double h,double r,string bg,string stroke=null){
  return At(p,new Border{Background=B(bg),CornerRadius=new CornerRadius(r),BorderBrush=B(stroke??"Transparent"),BorderThickness=new Thickness(stroke==null?0:1)},x,y,w,h);
 }
 Canvas Glass(Canvas p,double x,double y,double w,double h,double r=24,bool solid=false){
  var box=Box(p,x,y,w,h,r,"Transparent",edge);
  box.Background=light?Grad(solid?"#FFFAF8FF":"#A7FFFFFF",solid?"#FFE9E6F5":"#74FFFFFF"):Grad(solid?"#FF373040":"#812C2732",solid?"#FF24212D":"#991D1C27");
  if(!solid){panels.Add(box);StylePanel(box);}
  box.BorderBrush=new LinearGradientBrush(new GradientStopCollection{new(C(light?"#F4FFFFFF":"#78FFFFFF"),0),new(C(hair),0.38),new(C(hair),0.8),new(C(edge),1)},90);
  Box(p,x+1,y+1,w-2,h-2,r-1,"Transparent").Background=new LinearGradientBrush(new GradientStopCollection{new(C("#11FFFFFF"),0),new(C("#00FFFFFF"),.075),new(C("#00FFFFFF"),.92),new(C("#0FFFFFFF"),1)},90);
  return Area(p,x,y,w,h);
 }
 TextBlock Txt(Canvas p,string s,double x,double y,double w,double h,double size=16,string color=null,bool bold=false,bool center=false,bool wrap=false){
  var t=new TextBlock{Text=s,Foreground=B(color??ink),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
   TextAlignment=center?TextAlignment.Center:TextAlignment.Left,TextWrapping=wrap?TextWrapping.Wrap:TextWrapping.NoWrap,
   TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,MaxHeight=h,IsHitTestVisible=false};
  At(p,new Grid{Children={t},IsHitTestVisible=false},x,y,w,h);return t;
 }
 new TextBlock Icon(Canvas p,string glyph,double x,double y,double w,double h,double size=20,string color=null){
  var t=Txt(p,glyph,x,y,w,h,size,color,false,true);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");return t;
 }
 Button Click(Canvas p,string label,double x,double y,double w,double h,Action action,double rad=13){
  var button=At(p,new Button{Background=Brushes.Transparent,Cursor=Cursors.Hand,BorderThickness=new Thickness(0),Focusable=true},x,y,w,h);
  var b=new FrameworkElementFactory(typeof(Border));b.SetValue(Border.CornerRadiusProperty,new CornerRadius(rad));
  b.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
  button.Template=new ControlTemplate(typeof(Button)){VisualTree=b};
  AutomationProperties.SetName(button,label);
  button.RenderTransformOrigin=new Point(.5,.5);
  button.MouseEnter+=(s,e)=>Hover(button,true);
  button.MouseLeave+=(s,e)=>Hover(button,false);
  button.GotKeyboardFocus+=(s,e)=>{if(!button.IsMouseOver)button.Background=B(active);};
  button.LostKeyboardFocus+=(s,e)=>{if(!button.IsMouseOver)button.Background=Brushes.Transparent;};
  button.Click+=(s,e)=>{Guard(action);};
  return button;
 }
 void Guard(Action a){try{a();}catch(Exception ex){Info("Не удалось выполнить действие",ex.Message);}}
 Button Btn(Canvas p,string text,double x,double y,double w,double h,Action fn,bool primary=false,string glyph=null,double fs=15){
  var b=Box(p,x,y,w,h,Math.Min(16,h/2),sheen,edge);
  if(primary)b.Background=Grad("#E2D2FF","#C4A0F9",40);
  if(glyph!=null)Icon(p,glyph,x+9,y,26,h,17,primary?"#261939":ink);
  Txt(p,text,x+(glyph==null?0:27),y,w-(glyph==null?0:32),h,fs,primary?"#291C41":ink,true,true);
  return Click(p,text,x,y,w,h,fn,16);
 }
 void Glow(double x,double y,double w,double h,string rgb){
  var col=C(rgb);var clear=Color.FromArgb(0,col.R,col.G,col.B);
  At(backdrop,new Rectangle{Fill=new RadialGradientBrush(col,clear)},x,y,w,h);
 }
 public Main(){
  Title="GhostInput"; WindowStyle=WindowStyle.None;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=B("#17141E");
  WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),CornerRadius=new CornerRadius(0),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
  double s=Math.Min(1,Math.Min(SystemParameters.WorkArea.Width/1390,SystemParameters.WorkArea.Height/795));
  Width=1360*s;Height=768*s;MinWidth=860;MinHeight=508;
  TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
  using(var f=Assembly.GetExecutingAssembly().GetManifestResourceStream("Ghost"))
   IconSource=new IconBitmapDecoder(f,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames.Last();
  base.Icon=IconSource;
  Content=new Viewbox{Child=root,Stretch=Stretch.Uniform};
  try{var t=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\GhostInput","Interface",null) as string;if(t==null&&File.Exists(prefs))t=File.ReadAllText(prefs);if(t!=null)ReadOptions(t);}catch{}
  power=Environment.GetCommandLineArgs().Contains("--power");home=!winUtilPage&&!power&&!gaming&&!network&&!Environment.GetCommandLineArgs().Contains("--windows");Loaded+=(s,e)=>{if(updates)Guard(CheckRelease);};
  var resume=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--selection="));
  if(resume!=null)try{
   var draft=new Plan();draft.Read(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(resume.Substring(12))));
   if(draft.Map.Keys.All(native.Profiles.ContainsKey))plan=draft;
  }catch(Exception){MessageBox.Show("Не удалось прочитать выбор. Изменения не применены.");}
  PreviewKeyDown+=(s1,e)=>{
   if(e.Key==Key.Escape){if(overlay!=null)Dismiss();else if(search!=null)search.Clear();e.Handled=true;}
   if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control&&overlay==null&&search!=null){search.Focus();search.SelectAll();e.Handled=true;}
  };
  Closed+=(sender,args)=>{EndWatch();StopDashboard();StopTimerPanel();};
  Closing+=(s1,e)=>{if(busy||plan.Map.Count>0&&!exiting){e.Cancel=true;if(!busy)Confirm("Закрыть GhostInput?","В плане остались параметры. При выходе несохранённый выбор будет потерян.","Выйти",()=>{exiting=true;Close();});}};
  if(network&&Environment.GetCommandLineArgs().Contains("--tcp")&&WindowsStore.Elevated)ContentRendered+=(s,e)=>LaunchTool(Bundle.Tcp);
  Draw();
 }
 ImageSource IconSource;bool exiting;
 void SavePrefs(){Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Software\GhostInput","Interface",string.Join(" ",theme,alpha,blur,glass,notice,updates,animations));}
 void BuildFrame(){
  frameTheme=theme;frameLight=light;frameGlass=glass;
  root.Children.Clear();
  Background=root.Background=B(light?"#D4CBDD":"#13121E");
  panels.Clear(); backdrop=new Canvas{Width=1360,Height=768,ClipToBounds=true};
  wallpaper=At(root,new Image{IsHitTestVisible=false,Stretch=Stretch.Fill},0,0,1360,768);renderedBlur=-1;
  Glow(-280,-340,1400,790,light?"#FCDFCF":"#A3935E4E");
  Glow(230,-340,1080,710,light?"#FDBBCB":"#C6B31942");
  Glow(660,95,1150,660,light?"#C9BBF7":"#A36B6285");
  Glow(470,285,1090,930,light?"#F6E5DD":"#A18B7B77");
  Glow(40,460,735,620,light?"#F3CED8":"#9A82564B");
  Glow(-350,300,640,700,light?"#BBABC8":"#7F4A3549");
  if(theme==0||theme==3)backdrop.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M 420,-35 C 735,15 742,310 980,81 S 1230,20 1410,41 M -25,556 C 97,816 264,668 410,830"),Stroke=Grad("#18FFFFFF","#A0FFFFFF",15),StrokeThickness=8});
  Paint();
  shell=Area(root,0,0,1360,768);
  var drag=Box(shell,6,6,835,58,0,"Transparent");
  drag.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)Maximize();else DragMove();};
  At(shell,new Image{Source=IconSource,IsHitTestVisible=false},32,13,45,45);
  Txt(shell,"GhostInput",89,8,198,51,29,ink,true);
  Icon(shell,"\uE946",1135,13,44,43,21);Click(shell,"Справка",1135,13,44,43,Help);
  Box(shell,1190,23,1,24,0,hair);
  Action[] commands={ ()=>WindowState=WindowState.Minimized,Maximize,Close };
  for(int i=0;i<3;i++){double x=1202+49*i;Icon(shell,new[]{"\uE921","\uE922","\uE8BB"}[i],x,13,45,43,16);Click(shell,new[]{"Свернуть","Развернуть","Закрыть"}[i],x,13,45,43,commands[i]);}
  var nav=Glass(shell,13,76,250,675,29);
  navMark=Box(nav,12,20,226,45,16,active,edge);
  navMark.Background=Grad(light?"#E8FFFFFF":"#666F5D7E",light?"#CBF4EAFF":"#629E8DA9");
  navMark.RenderTransform=new TranslateTransform();
  navMark.IsHitTestVisible=false;
  for(int i=0;i<tabs.Length;i++){
   int index=i;double y=i==12?605:20+NavStep*i;
   if(i==1){
    for(int k=0;k<4;k++)windowsIcon[k]=Box(nav,34+(k%2)*12,y+12+(k/2)*12,10,10,1,"Transparent",ink);
   }else navIcon[i]=Icon(nav,icons[i],26,y,38,45,22,ink);
   navText[i]=Txt(nav,tabs[i],76,y,166,45,i==9?15:17,sub);
   Click(nav,tabs[i],12,y,226,45,()=>Navigate(index));
  }
  Box(nav,20,590,210,1,0,edge);
  stage=Area(shell,0,0,1360,768);
  stage.Clip=new RectangleGeometry(new Rect(269,59,1091,709));
 }
 internal void Draw(){
  int current=CurrentPage;
  if(!home)StopDashboard();
  StopTimerPanel();
  bool rebuild=shell==null||theme!=frameTheme||light!=frameLight||glass!=frameGlass;
  if(overlay!=null)Dismiss();
  if(rebuild)BuildFrame();
  bool move=!rebuild&&CanMove&&lastPage>=0&&lastPage!=current;
  if(rebuild||lastPage!=current)SelectNav(current,move);
  int direction=move?Math.Sign(current-lastPage):0;
  var previous=screen;
  lastPage=current;
  search=null;panel=null;riskMark=null;gameViewport=null;gameBody=null;
  if(panels.Count>1)panels.RemoveRange(1,panels.Count-1);
  screen=Area(stage,0,0,1360,768);
  if(winUtilPage)WinList();else if(activationPage)WindowsActivation();else if(power)PowerPage();else if(nvidia)NvidiaPage();else if(policy)PolicyPage();else if(home)Home();else if(timerPage)TimerPage();else if(network)NetworkPage();else if(gaming)Gaming();else Workspace();
  Transition(stage,previous,screen,direction);
 }
 void Maximize()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
 void Navigate(int i){
  if(i==CurrentPage)return;
  if(i==12){Settings();return;}
  if(i==10||i==11){LaunchTool(i==10?Bundle.Device:Bundle.Tcp);return;}
  activationPage=i==9;winUtilPage=i==3;
  home=i==0;gaming=i==2;network=i==4;nvidia=i==5;timerPage=i==6;policy=i==7;power=i==8;
  if(i==1)Reset();else Draw();
 }
 Canvas overlay; bool busy=false;
 void Dismiss(){if(busy)return;if(overlay!=null)root.Children.Remove(overlay);overlay=null;shell.IsEnabled=true;}
 Canvas Modal(string title,int h=330,int w=680){
  Dismiss();shell.IsEnabled=false;overlay=Area(root,0,0,1360,768);overlay.Background=B("#9A0C0914");
  var card=Glass(overlay,(1360-w)/2,(768-h)/2,w,h,26,true);
  Txt(card,title,28,16,w-92,49,25,ink,true);
  Icon(card,"\uE8BB",w-64,18,44,44,17);Click(card,"Закрыть",w-64,18,44,44,Dismiss);
  Motion(card);Box(card,25,72,w-50,1,0,hair);return card;
 }
 void Info(string title,string msg){
  var p=Modal(title,376);var block=new TextBlock{Text=msg,TextWrapping=TextWrapping.Wrap,FontSize=17,Foreground=B(sub)};
  At(p,new ScrollViewer{Content=block,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},30,88,620,196);
  Btn(p,"Понятно",477,304,175,45,Dismiss,true);
 }
 void Confirm(string title,string msg,string ok,Action act){
  var p=Modal(title,366);Txt(p,msg,30,85,622,185,17,sub,false,false,true);
  Btn(p,"Отмена",298,293,145,46,Dismiss);Btn(p,ok,455,293,196,46,()=>{Dismiss();act();},true);
 }
}
internal static class Start { [STAThread] public static void Main()=>Ghost.Main.MainEntry(); }
}
