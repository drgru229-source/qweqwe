using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using System.Reflection;
using System.Collections.Generic;

namespace Ghost {
internal partial class Main {
 internal bool gaming=Environment.GetCommandLineArgs().Skip(1).Contains("--gaming");
 string moving; int gameTab=0;
 internal GameLogic game=new(new WindowsStore());
 string[] gameTabs={"Игры и экран","Процессор","Питание","Устройства","Система","NVIDIA"};
 string[] gameIcons={"\uE7FC","\uE950","\uE945","\uE765","\uE770","\uE7F4"};
 void Tip(Button b,string message){
  var box=new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap,FontSize=15,MaxWidth=410,Foreground=B(ink)};
  b.ToolTip=new ToolTip{Content=box,Padding=new Thickness(16,12,16,12),Background=B(light?"#FFF9F7FF":"#FF2A2334"),BorderBrush=B(edge),BorderThickness=new Thickness(1)};
  ToolTipService.SetInitialShowDelay(b,260);ToolTipService.SetShowDuration(b,30000);
 }
 Button Switch(Canvas p,string action,double x,double y,bool? value,string label,Action fn){
  var track=Box(p,x+14,y+1,54,27,14,value==true?"#B992F4":light?"#777183":"#605968",edge);
  if(value==true)track.Background=Grad("#DBBBFF","#AE81EB",55);
  var knob=Box(p,x+(value==true?43:value==false?17:30.5),y+4,21,21,11,"#FFFFFFFF");
  if(value!=null&&CanMove&&action==moving){
   moving=null;var slide=new TranslateTransform();knob.RenderTransform=slide;
   slide.BeginAnimation(TranslateTransform.XProperty,new System.Windows.Media.Animation.DoubleAnimation(value==true?-24:24,0,TimeSpan.FromMilliseconds(185)){EasingFunction=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut}});
  }
  if(value==null)Box(p,x+36,y+14,10,2,1,"#766A88");
  Txt(p,label,x-8,y+30,98,22,12.5,value==true?accent:sub,false,true);
  return Click(p,action,x,y-3,82,58,()=>{moving=action;fn();});
 }
 void Gaming(){
  Txt(screen,"Gaming Tweaks",286,66,475,55,37,ink,true);
  Txt(screen,"32 REG-файла    /    30 профилей    /    6 разделов",289,116,540,27,15,sub);

  Btn(screen,"Как это работает",841,85,199,41,GameHelp,false,"\uE946");
  bool admin=WindowsStore.Elevated;
  Btn(screen,admin?"Права администратора":"Запуск от администратора",1052,85,292,41,()=>{
   if(admin){Info("Права администратора","Windows разрешила повышенные права. Политики и доступность ключей по-прежнему проверяются.");return;}
   if(plan.Map.Count>0){Info("Сохраните выбор Windows Tweaks","Сохраните выбранные действия в CFG и очистите список перед перезапуском.");return;}
   Confirm("Перезапустить GhostInput?","Для записей всего компьютера Windows запросит права администратора. После перезапуска откройте нужную карточку. Настройки автоматически не применяются.","Перезапустить",()=>{
    var pi=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--gaming"){UseShellExecute=true,Verb="runas"};
    using var child=Process.Start(pi);
    if(child!=null){exiting=true;Close();}
   });
  },false,"\uEA18");
  gameViewport=Area(screen,0,0,1360,768);
  gameViewport.Clip=new RectangleGeometry(new Rect(269,213,1091,492));
  var widths=new[]{199,182,156,187,172,126};
  var positions=new int[widths.Length];
  int x=282;
  for(int i=0;i<widths.Length;i++){
   positions[i]=x;
   Box(screen,x,162,widths[i],44,16,sheen,edge);
   x+=widths[i]+8;
  }
  var pill=Box(screen,0,162,widths[0],44,16,"Transparent",edge);
  pill.Background=Grad("#E2D2FF","#C4A0F9",40);
  var slide=new TranslateTransform();
  var stretch=new ScaleTransform();
  pill.RenderTransform=new TransformGroup{Children={stretch,slide}};
  var names=Area(screen,0,0,1360,768);
  var selectedNames=Area(screen,0,0,1360,768);
  names.IsHitTestVisible=selectedNames.IsHitTestVisible=false;
  // Share the pill's transform so every glyph changes ink exactly at its edge.
  selectedNames.Clip=new RectangleGeometry(new Rect(0,162,widths[0],44),16,16){Transform=pill.RenderTransform};
  void ShowTab(int index,bool animate){
   int dir=animate?Math.Sign(index-gameTab):0;
   gameTab=index;
   int duration=animate?335:0;
   Glide(slide,TranslateTransform.XProperty,positions[index],duration);
   Glide(stretch,ScaleTransform.ScaleXProperty,(double)widths[index]/widths[0],duration);
   var previous=gameBody;
   if(panels.Count>1)panels.RemoveRange(1,panels.Count-1);
   gameBody=Area(gameViewport,0,0,1360,768);
   DrawCards();
   Transition(gameViewport,previous,gameBody,dir,true);
  }
  for(int i=0;i<gameTabs.Length;i++){
   int idx=i;int left=positions[i];
   foreach(var layer in new[]{names,selectedNames}){
    var color=layer==names?ink:"#291C41";
    Icon(layer,gameIcons[i],left+9,162,26,44,17,color);
    Txt(layer,gameTabs[i],left+27,162,widths[i]-32,44,16,color,true,true);
   }
   Click(screen,gameTabs[i],left,162,widths[i],44,()=>{if(gameTab!=idx)ShowTab(idx,CanMove);},16);
  }
  ShowTab(gameTab,false);
  InputBar();
 }
 internal Canvas gameBody,gameViewport;
 void DrawCards(){
  int j=0;
  foreach(var t in game.Profiles.Where(q=>q.Cat==gameTab)){
   double xx=282+538*(j%2), yy=222+162*(j/2);j++;
   var c=Glass(gameBody,xx,yy,524,149,22);
   bool saved=false,same=false;string error=null;
   if(!t.Inform)try{saved=game.Db.Saved(t)!=null;same=game.Matches(t);}catch(Exception e){error=e.Message;}
   string source=t.Files.Replace(".reg","");string desc=t.Desc;
   Box(c,20,20,8,8,4,colors[t.Risk]);
   Txt(c,t.Inform?"Управление UAC":t.RestoreOnly?(saved?"Только откат":"Недоступно"):levels[t.Risk],36,9,180,28,14,colors[t.Risk],true);
   Txt(c,t.Inform?"":t.Admin?"Весь ПК":"Мой профиль",225,9,160,28,14,muted);
   Txt(c,t.Name,19,38,404,35,19,ink,true);
   Txt(c,t.Brief,20,75,483,43,15,sub,false,false,true);
   Txt(c,source,20,117,470,24,13,muted);Icon(c,"\uE76C",486,116,23,26,13,sub);
   string tip=t.Name+"\n\n"+desc+"\n\n"+t.Files;
   var detail=Click(c,t.Name,6,6,512,137,()=>GameDetail(t),18);Tip(detail,tip);
   if(t.Inform||t.RestoreOnly&&!saved){Icon(c,"\uE946",435,23,60,46,24,accent);continue;}
   string label=error!=null?"Проверить":saved?(t.RestoreOnly?"Откат":same?"Включено":"Изменено"):same?"Совпадает":"Выкл.";
   var sw=Switch(c,"Настройка "+t.Id,420,17,error==null?(bool?)(saved||same):null,label,()=>GameDetail(t));Tip(sw,tip);
  }

 }
 internal void GameDetail(Profile t){
  var c=Modal(t.Name,650,930);
  Txt(c,t.Files,28,81,875,36,16,accent,true);
  Txt(c,t.Desc,28,122,870,94,17,sub,false,false,true);
  bool has=!t.Inform&&game.Db.Saved(t)!=null;
  if(t.RestoreOnly&&!has){
   Txt(c,"В REG-файле "+t.Count+" записей. Сокращённый набор не применяется.",29,242,865,78,17,accent,true,false,true);
   Btn(c,"Закрыть",29,578,158,46,Dismiss);return;
  }
  bool needsAdmin=t.Admin&&!WindowsStore.Elevated;
  string title=t.Inform?"Применение не предусмотрено":has?"Текущее значение  →  исходное":"Текущее значение  →  значение профиля";
  Txt(c,title,29,220,865,33,17,ink,true);
  var stack=new StackPanel();
  At(c,new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},25,266,878,240);
  string[] old=has?game.Db.Saved(t):null;
  int i=0;bool matches=!t.Inform;
  foreach(var r in has?t.JournalItems(old.Length):t.Items){
   string actual;
   try{actual=game.Db.Read(r);}catch{actual="Sнет доступа";}
   matches&=actual==r.Target;
   string path=(r.Machine?"HKLM":"HKCU")+r.Path.Substring(1);
   string label=(r.Key==""?"(По умолчанию)":r.Key)+"     "+RegItem.Describe(actual)+"   →   "+RegItem.Describe(has?old[i]:r.Target);
   stack.Children.Add(new TextBlock{Text=path,TextWrapping=TextWrapping.Wrap,FontSize=14,Foreground=B(muted),Margin=new Thickness(5,5,10,4)});
   stack.Children.Add(new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,FontSize=16,Foreground=B(ink),Margin=new Thickness(5,0,10,12)});
   stack.Children.Add(new Border{Height=1,Background=B(hair)});
   i++;
  }
  string note=t.Inform?"Файл проанализирован. Его значения не передаются в реестр.":needsAdmin?"Нужны права администратора. Кнопка перезапуска находится вверху раздела.":has?"Отключение вернёт исходные значения этого профиля.":matches?"Значения уже совпадают. У GhostInput нет исходной копии для восстановления.":"До записи будет сохранена копия. Для вступления в силу может потребоваться перезагрузка.";
  if(t.Inform){Txt(c,"Записей в источнике  ·  "+t.Count,30,270,865,48,18,muted);}
  Txt(c,note,28,509,877,53,16,sub,false,false,true);
  Btn(c,"Закрыть",29,578,158,46,Dismiss);
  if(t.Inform){Btn(c,"Открыть настройки UAC",550,578,343,46,()=>Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"UserAccountControlSettings.exe")){UseShellExecute=true}),true);return;}
  if(needsAdmin||matches&&!has)return;
  Btn(c,has?"Вернуть исходные значения":"Включить профиль",587,578,315,46,()=>{
   void Do(){
    try{if(has)game.Undo(t);else game.Apply(t);}
    finally{Draw();}
    if(notice)Info(has?"Профиль отключён":"Значения проверены",has?"Исходные значения реестра восстановлены.":"Значения записаны и повторно прочитаны. Чтобы вернуть исходные настройки, выключите этот профиль. Некоторые параметры требуют повторного входа или перезагрузки.");
   }
   if(!has&&t.Risk>=2)Confirm("Высокий риск",t.Desc+"\n\nПроверьте наличие точки восстановления. Изменения могут затронуть другие приложения.","Подтвердить",Do);
   else Do();
  },true);
 }
 void GameHelp(){
  Info("Gaming Tweaks","Вкладки объединяют 32 файла из архива. Две пары дубликатов объединены. Включение профиля сохраняет предыдущие значения и проверяет запись. Выключение восстанавливает их. Профили с общими ключами нельзя применять одновременно.\n\n«Совпадает» означает, что значения уже были заданы вне GhostInput. Применяются только полные наборы записей. Для старых сокращённых профилей доступно восстановление. Для UAC открывается системное окно. Действие неподтверждённых параметров зависит от сборки Windows и драйвера. Запись ключа не доказывает прирост FPS.");
 }
}
}
