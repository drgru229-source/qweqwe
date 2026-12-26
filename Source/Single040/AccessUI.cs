using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Shell;
using Microsoft.Win32;
#if ISSUER
[assembly:AssemblyTitle("GhostInput Keygen")]
[assembly:AssemblyVersion("0.4.3.0")]
#endif
namespace Ghost {
internal sealed class AccessUI:Window {
 static Color ColorOf(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
 static Brush Dye(string hex)=>new SolidColorBrush(ColorOf(hex));
 static LinearGradientBrush Fade(string a,string b)=>new LinearGradientBrush(ColorOf(a),ColorOf(b),35);
 const string White="#FEFAFF",Lilac="#D5B6FF",Soft="#CBC1D6",Line="#46E2D6FF";
 Canvas page=new Canvas{Width=654,Height=564,ClipToBounds=true,Background=Fade("#302033","#151421")};
 TextBlock message,mark;TextBox request,token;
 Button submit;
 static T Put<T>(Canvas p,T x,double l,double t,double w,double h)where T:FrameworkElement{
  x.Width=w;x.Height=h;Canvas.SetLeft(x,l);Canvas.SetTop(x,t);p.Children.Add(x);return x;
 }
 static Border Box(Canvas p,int x,int y,int w,int h,int radius,Brush brush,string border=Line)=>
  Put(p,new Border{Background=brush,CornerRadius=new CornerRadius(radius),BorderBrush=Dye(border),BorderThickness=new Thickness(1)},x,y,w,h);
 static TextBlock Label(Canvas p,string text,int x,int y,int w,int h,double size=16,string color=White,bool bold=false,bool center=false){
  var label=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Text=text,Foreground=Dye(color),TextWrapping=TextWrapping.Wrap,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextAlignment=center?TextAlignment.Center:TextAlignment.Left};
  Put(p,new Grid{Children={label},IsHitTestVisible=false},x,y,w,h);return label;
 }
 static void Haze(Canvas p,int x,int y,int w,int h,string color){
  var b=new RadialGradientBrush(ColorOf(color),ColorOf("#00000000"));
  Put(p,new Border{Background=b,IsHitTestVisible=false},x,y,w,h);
 }
 static TextBox Field(Canvas p,int x,int y,int w,int h,string name,bool read){
  Box(p,x,y,w,h,14,Dye("#6511101D"));
  var t=Put(p,new TextBox{FontSize=14,Padding=new Thickness(1),Foreground=Dye("#F6EFFF"),Background=Brushes.Transparent,BorderThickness=new Thickness(0),CaretBrush=Brushes.White,SelectionBrush=Dye("#9E6ACC"),VerticalContentAlignment=VerticalAlignment.Center,MaxLength=1500,TextWrapping=TextWrapping.NoWrap,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,FontFamily=new FontFamily("Consolas"),IsReadOnly=read,SpellCheck={IsEnabled=false}},x+12,y+7,w-24,h-14);
  AutomationProperties.SetName(t,name);return t;
 }
 Button ActionButton(Canvas p,string text,int x,int y,int w,int h,Action action,bool primary=false){
  var frame=Box(p,x,y,w,h,Math.Min(15,h/2),primary?Fade("#E2CAFF","#BE9BFF"):Dye("#19FFFFFF"),primary?"#C0F2E0FF":Line);
  Label(p,text,x,y,w,h,primary?17:14,primary?"#24172D":White,true,true);
  var b=Put(p,new Button{Cursor=Cursors.Hand,Background=Brushes.Transparent,BorderThickness=new Thickness(0)},x,y,w,h);
  var template=new FrameworkElementFactory(typeof(Border));template.SetValue(Border.BackgroundProperty,Brushes.Transparent);
  b.Template=new ControlTemplate(typeof(Button)){VisualTree=template};
  AutomationProperties.SetName(b,text);
  b.MouseEnter+=(s,e)=>frame.Opacity=.75;b.MouseLeave+=(s,e)=>frame.Opacity=1;
  b.GotKeyboardFocus+=(s,e)=>frame.BorderBrush=Brushes.White;b.LostKeyboardFocus+=(s,e)=>frame.BorderBrush=Dye(Line);
  b.Click+=(s,e)=>{try{action();}catch(FormatException){Status("Проверьте код HWID. Скопируйте его целиком.",true);}catch(Exception ex){Status(ex.Message,true);}};
  return b;
 }
 void Status(string text,bool error=false){message.Text=text;message.Foreground=Dye(error?"#FFAABB":"#9DEBCA");}
 void Copy(string value,string label){
  if(string.IsNullOrEmpty(value)){Status("Сначала создайте ключ доступа.",true);return;}
  Clipboard.SetText(value);Status(label+" скопирован");
 }
 void Paste(TextBox field){
  string value=Clipboard.GetText().Trim();
  if(value.Length==0||value.Length>1500){Status("В буфере обмена нет подходящего кода.",true);return;}
  field.Text=value;field.Focus();field.SelectAll();
 }
 void Layout(string title,string caption,string badge){
  Title="GhostInput · "+title;
  Width=654;Height=564;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
  double scale=Math.Min(1,Math.Min(SystemParameters.WorkArea.Width/668,SystemParameters.WorkArea.Height/580));Width*=scale;Height*=scale;
  Background=Dye("#1B1525");WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Segoe UI");
  WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(0),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
  Content=new Viewbox{Child=page};
  using var f=Assembly.GetExecutingAssembly().GetManifestResourceStream("Ghost");
  Icon=new IconBitmapDecoder(f,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames.Last();
  Haze(page,-175,-250,781,592,"#987B263D");Haze(page,317,264,620,520,"#98484283");
  Haze(page,339,-220,495,482,"#58272E73");
  Box(page,0,0,654,564,0,Brushes.Transparent);
  var drag=Put(page,new Border{Background=Brushes.Transparent},0,0,592,77);
  drag.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)DragMove();};
  var logo=Put(page,new Image{Source=Icon,IsHitTestVisible=false},29,23,48,48);
  RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.HighQuality);
  Label(page,"GhostInput",88,22,171,47,24,White,true);
  Box(page,259,32,115,28,12,Dye("#1DFFFFFF"));
  Label(page,badge,259,32,115,28,12,Lilac,true,true);
  ActionButton(page,"✕",585,23,39,37,Close);
  Label(page,title,35,88,590,53,32,White,true);
  Label(page,caption,36,142,590,32,16,Soft);
  Box(page,28,190,598,288,23,Fade("#50353042","#8B191A2A"));
  message=Label(page,"",34,488,316,61,14,Soft);
  PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&page.IsEnabled)Close();};
 }
#if !ISSUER
 internal AccessUI(Activation device){
  Layout("Активация GhostInput","Отправьте HWID владельцу программы и вставьте полученный ключ.","ЛИЦЕНЗИЯ");
  Label(page,"HWID",50,205,77,34,17,White,true);
  mark=Label(page,FormatV1.Fingerprint(device.request),127,205,289,34,14,Lilac,true);
  request=Field(page,50,248,553,76,"HWID",true);request.Text=device.Code;request.CaretIndex=0;
  ActionButton(page,"Скопировать HWID",424,205,179,34,()=>Copy(device.Code,"HWID"));
  Label(page,"Ключ доступа",50,339,290,35,17,White,true);
  token=Field(page,50,382,553,76,"Ключ доступа",false);
  ActionButton(page,"Вставить",479,339,124,34,()=>Paste(token));
  token.TextChanged+=(s,e)=>message.Text="";
  message.Text="Ключ сохранится для следующих запусков.";
  submit=ActionButton(page,"Активировать",364,495,260,48,()=>{
   if(!device.Unlock(token.Text,true)){Status("Ключ не подходит. Проверьте HWID и скопируйте ключ целиком.",true);return;}
   DialogResult=true;
  },true);
  submit.IsDefault=true;Loaded+=(s,e)=>token.Focus();
 }
#else
 internal AccessUI(){
  Layout("Выпуск ключа","Вставьте HWID клиента. Ключ бессрочный и действует на одной установке.","KEYGEN");
  Label(page,"HWID клиента",50,205,150,34,17,White,true);
  mark=Label(page,"",207,205,242,34,14,Lilac,true);
  request=Field(page,50,248,553,76,"HWID клиента",false);
  ActionButton(page,"Вставить",479,205,124,34,()=>Paste(request));
  Label(page,"Ключ доступа",50,339,299,35,17,White,true);
  token=Field(page,50,382,553,76,"Ключ доступа",true);
  ActionButton(page,"Скопировать ключ",424,339,179,34,()=>Copy(token.Text,"Ключ"));
  request.TextChanged+=(s,e)=>{
   token.Clear();message.Text="";
   try{mark.Text=FormatV1.Fingerprint(FormatV1.Request(request.Text));}catch{mark.Text="";}
  };
  submit=ActionButton(page,"Создать ключ",364,495,260,48,()=>{
   if(!Ghost.Owner.Available()){Status("Восстановите резервную копию.",true);return;}
   token.Text=Ghost.Owner.Issue(request.Text);token.CaretIndex=0;Status("Ключ готов. Отправьте его клиенту.");
  },true);
  submit.IsDefault=true;
  ActionButton(page,"Резервная копия",413,100,190,38,()=>BackupDialog(Ghost.Owner.Available()));
  if(Ghost.Owner.Available())message.Text="Создайте резервную копию хранилища.";
  else Status("Хранилище недоступно. Нажмите «Резервная копия».",true);
  Loaded+=(s,e)=>request.Focus();
 }
 void BackupDialog(bool export){
  var panel=new Canvas{Width=540,Height=389,Background=Fade("#37233C","#201D33")};
  var dialog=new Window{Owner=this,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=540,Height=389,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Content=panel,Title="Резервная копия",Icon=Icon};
  Box(panel,0,0,540,389,0,Brushes.Transparent);
  Label(panel,export?"Сохранить резервную копию":"Восстановить хранилище",25,17,498,49,24,White,true);
  Label(panel,export?"Задайте пароль от 14 символов. Храните его отдельно от копии. Этот генератор привязан к ПК и учётной записи Windows.":"Выберите свою копию и укажите пароль, заданный при её создании.",26,70,480,63,15,Soft);
  PasswordBox Password(int y,string label){
   Label(panel,label,27,y,157,39,14);
   var pass=Put(panel,new PasswordBox{Background=Dye("#3B314D"),Foreground=Brushes.White,CaretBrush=Brushes.White,BorderBrush=Dye(Line),MaxLength=256,Padding=new Thickness(8,5,8,4),FontSize=17},189,y,321,39);
   AutomationProperties.SetName(pass,label);return pass;
  }
  var password=Password(150,"Пароль");var confirm=export?Password(201,"Повторите пароль"):null;
  var note=Label(panel,"",27,247,488,61,14,"#FFAABB");
  var cancel=ActionButton(panel,"Отмена",25,319,165,44,dialog.Close);
  Button ok=null;
  async void Apply(){
   try{
    string pass=password.Password;
    if(pass.Length<14||string.IsNullOrWhiteSpace(pass)){note.Text="Нужно не менее 14 символов.";return;}
    if(export&&pass!=confirm.Password){note.Text="Пароли не совпадают.";return;}
    FileDialog file=export?new SaveFileDialog{FileName="GhostInput-Owner.gib",OverwritePrompt=true}:new OpenFileDialog();
    file.Filter="GhostInput Backup (*.gib)|*.gib";file.DefaultExt=".gib";
    if(file.ShowDialog(dialog)!=true)return;
    string path=file.FileName;
    cancel.IsEnabled=ok.IsEnabled=false;note.Text="Обработка…";
    await Task.Run(()=>{if(export)File.WriteAllBytes(path,Ghost.Owner.Backup(pass));else Ghost.Owner.Import(pass,path);});
    Status(export?"Резервная копия сохранена.":"Хранилище восстановлено.");dialog.Close();
   }catch{note.Text=export?"Не удалось записать копию. Проверьте папку.":"Проверьте пароль и файл резервной копии.";}
   finally{ok.IsEnabled=cancel.IsEnabled=true;}
  }
  ok=ActionButton(panel,export?"Сохранить":"Восстановить",260,319,250,44,Apply,true);
  dialog.Loaded+=(s,e)=>password.Focus();dialog.ShowDialog();
 }
 [STAThread] public static void Main(){
  try{FormatV1.Integrity();Ghost.Owner.RequireHost();var app=new Application();app.Run(new AccessUI());}
  catch(Exception e){MessageBox.Show(e.Message,"GhostInput Keygen");}
 }
#endif
 internal void Preview(string file){
  page.Measure(new Size(654,564));page.Arrange(new Rect(0,0,654,564));page.UpdateLayout();
  var image=new RenderTargetBitmap(654,564,96,96,PixelFormats.Pbgra32);image.Render(page);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using var f=File.Create(file);png.Save(f);
 }
}
}
