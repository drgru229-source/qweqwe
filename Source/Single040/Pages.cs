using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Ghost {
internal partial class Main {
 internal TextBox search;
 string query="",category="";
 int risk=-1,page=0;
 bool selectedOnly=false;
 Dictionary<string,bool> snapshot=new();
 Canvas panel;
 void Reset(){query=category="";risk=-1;page=0;selectedOnly=false;Draw();}
 void Workspace(){
  Txt(screen,"Windows Tweaks",286,66,472,56,37,ink,true);
  Txt(screen,"Настройки Windows    ·    "+native.Profiles.Count+" доступно",289,117,470,26,15,sub);

  Btn(screen,snapshot.Count==0?"Сверить CFG":"Снимок  ·  "+snapshot.Count,659,85,155,41,Compare,snapshot.Count!=0,"\uE9D5");
  Btn(screen,"Импорт CFG",825,85,153,41,Import,false,"\uE8B5");
  Btn(screen,"Отмена изменений",1147,85,197,41,UndoMenu,false,"\uE7A7");
  Btn(screen,"Экспорт CFG",988,85,149,41,ExportWindows,false,"\uE898");
  Box(screen,282,159,377,44,19,light?"#9BFFFFFF":"#50090714",edge);
  Icon(screen,"\uE721",291,159,37,44,18,sub);
  var hint=Txt(screen,"Найти настройку или ID",334,159,241,44,16,muted);
  search=At(screen,new TextBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),FontSize=17,Text=query,Foreground=B(ink),CaretBrush=B(ink),VerticalContentAlignment=VerticalAlignment.Center,MaxLength=120},332,161,249,40);
  System.Windows.Automation.AutomationProperties.SetName(search,"Поиск настроек");
  var clear=Txt(screen,query==""?"Ctrl F":"×",596,159,53,44,15,sub,false,true);
  Action update=()=>{hint.Visibility=query==""?Visibility.Visible:Visibility.Collapsed;clear.Text=query==""?"Ctrl F":"×";clear.FontSize=query==""?14:23;};
  update();Click(screen,"Очистить поиск",596,159,52,44,()=>{search.Clear();search.Focus();});
  search.TextChanged+=(s,e)=>{query=search.Text;page=0;update();Rows();};
  Btn(screen,category==""?"Все категории":category,670,159,214,44,Categories,category!="","\uE8FD");
  Btn(screen,"Параметры быстродействия",895,159,290,44,()=>Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"SystemPropertiesPerformance.exe")){UseShellExecute=true})?.Dispose(),false,"\uE9D9");
  Btn(screen,"Обновить",1196,159,148,44,Draw,false,"\uE72C");
  panel=Area(screen,282,213,1062,538);Rows();
 }
 Border riskMark;
 void Rows(){
  double startX=0,startWidth=0;
  bool glide=CanMove&&riskMark!=null&&riskMark.Parent==panel;
  if(glide){
   var matrix=riskMark.RenderTransform.Value;
   startX=matrix.OffsetX;startWidth=matrix.M11;
  }
  panel.Children.Clear();
  if(panels.Count>1)panels.RemoveRange(1,panels.Count-1);
  var matches=plan.Filter(query,category,"",risk,selectedOnly,false).Where(t=>native.Profiles.ContainsKey(t.Id)).OrderByDescending(t=>t.Id=="P070").ThenByDescending(t=>t.Scope=="U").ToList();
  int pages=Math.Max(1,(matches.Count+4)/5);page=Math.Min(pages-1,Math.Max(0,page));
  double x=0;
  riskMark=Box(panel,0,1,100,37,17,active,edge);
  var slider=new TranslateTransform(startX,0);
  var stretch=new ScaleTransform(startWidth,1);
  riskMark.RenderTransform=new TransformGroup{Children={stretch,slider}};
  for(int i=-1;i<3;i++){
   int key=i;double w=new[]{100,176,213,182}[i+1];
   if(risk==i){
    Glide(slider,TranslateTransform.XProperty,x,glide?300:0);
    Glide(stretch,ScaleTransform.ScaleXProperty,w/100,glide?300:0);
   }
   string label=i<0?"Все":levels[i];
   if(i>=0)Box(panel,x+15,16,8,8,4,colors[i]);
   Txt(panel,label,x+(i<0?0:15),1,w-(i<0?0:15),37,16,risk==i?ink:sub,true,true);
   Click(panel,label,x,1,w,37,()=>{risk=key;page=0;Rows();});x+=w+2;
  }
  Btn(panel,"Выбрать низкий риск",841,0,221,38,()=>{
    var set=matches.Where(t=>t.Risk==0&&t.Rec=="yes"&&!plan.Map.ContainsKey(t.Id)).ToList();
    if(set.Count==0){Info("Нет новых пунктов","В текущем фильтре нет невыбранных настроек с низким риском.");return;}
    Confirm("Добавить в план?", "Подходит настроек в текущем фильтре — "+set.Count+". Будут добавлены пункты со всех страниц. Уже выбранные действия сохранятся. Параметры Windows пока не изменятся.","Добавить",()=>{foreach(var t in set)plan.Set(t,true);Rows();});
  },false,"\uE710");
  var list=Glass(panel,0,49,1062,408,23);
  list.Background=Brushes.Transparent;
  list.PreviewMouseWheel+=(s,e)=>{int next=page+(e.Delta<0?1:-1);if(next>=0&&next<pages){page=next;Rows();}e.Handled=true;};
  int row=0;
  foreach(var t in matches.Skip(page*5).Take(5)){
   double y=81.6*row++;bool chosen=plan.Map.TryGetValue(t.Id,out bool op);int r=Math.Min(t.Risk,2);
   if(row>1)Box(list,23,y,1016,1,0,hair);
   if(chosen)Box(list,7,y+4,1048,74,16,light?"#32A881E8":"#16D6BDFF");
   string state="";
   if(snapshot.TryGetValue(t.Id,out bool recorded))state=recorded?"CFG  +":"CFG  −";
   double tagY=y+(state==""?21:10);
   Box(list,21,tagY,67,39,12,sheen,hair);Txt(list,t.Id,21,tagY,67,39,15,accent,true,true);
   if(state!="")Txt(list,state,17,y+50,75,22,13,sub,true,true);
   Txt(list,t.Name,107,y+8,655,31,18,ink,true);
   Txt(list,t.Effect,107,y+38,648,38,14.4,sub,false,false,true);
   Box(list,782,y+19,8,8,4,colors[r]);Txt(list,levels[r],798,y+7,157,31,15,colors[r],true);
   Txt(list,t.Area,798,y+39,145,26,14,muted);
   Click(list,t.Name,10,y+3,933,76,()=>Detail(t)).ToolTip=t.Group+"   ·   Справочник "+t.Rating+"   ·   Подробнее";
   bool? live=null;
   try{live=native.Current(t.Id);}catch{}
   bool? displayed=chosen?(bool?)op:live;
   var toggle=Switch(list,"Твик "+t.Id,961,y+15,displayed,chosen?"Выбрано":live==null?"Не задано":"Сейчас",()=>{
    bool next=displayed!=true;
    void Change(){plan.Set(t,live==next||!next&&!Plan.CanReverse(t.Id)?(bool?)null:next);Rows();}
    if(t.Risk==2&&live!=next)Confirm(next?"Включить твик?":"Отключить твик?",t.Name+"\n\n"+t.Effect+"\n\nИзменение потребует отдельного применения.","Выбрать",Change);
    else Change();
   });
   Tip(toggle,t.Name+"\n"+t.Effect+"\n"+(live==null?"Нет данных о состоянии. Выберите положение и нажмите «Применить».":"Нажмите, чтобы изменить состояние твика."));
  }
  if(matches.Count==0){
   Icon(list,"\uE721",481,86,100,70,42,accent);Txt(list,"Ничего не найдено",25,156,1012,54,24,ink,true,true);
   Btn(list,"Сбросить фильтры",423,238,216,44,Reset,true);
  }
  Txt(panel,"Найдено "+matches.Count+" из "+native.Profiles.Count,4,471,173,46,16,sub);
  Btn(panel,"‹",180,473,43,42,()=>{page=(page+pages-1)%pages;Rows();},false,null,24);
  Txt(panel,(page+1)+" / "+pages,226,473,80,42,16,ink,true,true);
  Btn(panel,"›",310,473,43,42,()=>{page=(page+1)%pages;Rows();},false,null,24);
  Btn(panel,"Сбросить фильтры",378,473,189,42,Reset);
  Btn(panel,"Выбрано  ·  "+plan.Map.Count,648,473,161,42,()=>{selectedOnly=!selectedOnly;page=0;Rows();},selectedOnly);
  Btn(panel,"Применить",821,470,241,48,Review,true,"\uE8A1",17);
 }
 internal void Detail(Tweak t){
  var c=Modal(t.Id+"   /   "+t.Group,500,786);int r=Math.Min(2,t.Risk);
  Txt(c,t.Name,30,85,726,66,22,ink,true,false,true);
  Txt(c,levels[r]+"     •     "+t.Area+"     •     Справочник "+t.Rating,30,155,726,34,17,colors[r],true);
  Txt(c,t.Effect,30,196,726,74,18,sub,false,false,true);
  string message=t.Scope=="M"?"Изменение коснётся всех пользователей. Нужны права администратора.":"Действие для текущего профиля. Политики компьютера могут иметь приоритет.";
  var reg=native.Profiles[t.Id].Items[0]; message+="\n"+reg.Display;
  Txt(c,message,30,274,726,92,16,sub,false,false,true);

  Txt(c,"Отключение твика не возвращает исходное значение. Для отката нужна история.",30,370,730,40,15,muted);
  void Pick(bool? value){plan.Set(t,value);Dismiss();Rows();}
  Btn(c,"Убрать из плана",30,426,186,45,()=>Pick(null));
  if(Plan.CanReverse(t.Id))
   Btn(c,"Отключить твик  −",331,426,200,45,()=>Pick(false));
  Btn(c,"Включить твик  +",543,426,213,45,()=>Pick(true),true);
 }
 void Categories(){
  var p=Modal("Категории",613,892);
  var names=new[]{""}.Concat(plan.All.Where(t=>native.Profiles.ContainsKey(t.Id)).Select(t=>t.Group).Distinct()).ToList();
  for(int i=0;i<names.Count;i++){
   string name=names[i];int n=plan.All.Count(t=>native.Profiles.ContainsKey(t.Id)&&(name==""||t.Group==name));
   Btn(p,(name==""?"Все категории":name)+"   ·   "+n,25+(i%2)*428,88+(i/2)*46,414,38,()=>{category=name;page=0;Draw();},name==category);
  }
 }
 internal void Compare(){
  var a=Modal("Сверка с CFG",432,760);
  Txt(a,"Загрузите сохранённый CFG, чтобы сравнить его с выбранными действиями. Значки CFG обозначают данные файла.",28,88,705,115,17,sub,false,false,true);
  var known=plan.Map.Where(kv=>snapshot.ContainsKey(kv.Key)).ToArray();
  int same=known.Count(kv=>snapshot[kv.Key]==kv.Value);
  Txt(a,snapshot.Count==0?"Сверка не меняет план и настройки компьютера.":"Распознано параметров в снимке — "+snapshot.Count+".\nПлан и снимок совпадают по "+same+" пунктам. Отличаются — "+(known.Length-same)+". Нет в снимке — "+(plan.Map.Count-known.Length)+".",28,208,705,112,17,accent,true,false,true);
  if(snapshot.Count>0)Btn(a,"Убрать снимок",27,355,177,47,()=>{snapshot.Clear();Draw();});
  Btn(a,"Загрузить снимок",515,355,215,47,()=>{
   var d=new OpenFileDialog{Filter="GhostInput (*.cfg)|*.cfg",Title="Сопоставить со снимком"};
   if(d.ShowDialog(this)!=true)return;
   if(new FileInfo(d.FileName).Length>1024*1024)throw new InvalidDataException("Слишком большой файл CFG.");
   var set=Plan.Parse(File.ReadAllText(d.FileName)).Where(kv=>plan.All.Any(t=>t.Id==kv.Key)).ToDictionary(kv=>kv.Key,kv=>kv.Value);
   if(set.Count==0)throw new InvalidDataException("Нет знакомых ID в снимке.");
   snapshot=set;Draw();Compare();
  },true);
 }
 void Import(){
  var d=new OpenFileDialog{Filter="GhostInput (*.cfg)|*.cfg",Title="Загрузить план без применения"};
  if(d.ShowDialog(this)!=true)return;
  if(new FileInfo(d.FileName).Length>1024*1024)throw new InvalidDataException("Слишком большой файл CFG.");
  var txt=File.ReadAllText(d.FileName);var candidate=new Plan();int omitted=candidate.Read(txt);foreach(var id in candidate.Map.Keys.Where(id=>!native.Profiles.ContainsKey(id)).ToArray()){candidate.Map.Remove(id);omitted++;} if(candidate.Map.Count==0)throw new IOException("Нет поддерживаемых записей.");
  Confirm("Импортировать план?","Будет заменён текущий выбор. Доступно "+candidate.Map.Count+" параметров. Пропущено неизвестных или неподдерживаемых строк — "+omitted+".\n\nПолный экспорт может содержать обратные действия. Перед применением просмотрите каждое из них.","Импорт",()=>{plan=candidate;Reset();Review();});
 }
 internal Plan WindowsSnapshot(){
  var output=new Plan();
  foreach(var t in output.All){
   bool? state;
   if(plan.Map.TryGetValue(t.Id,out bool pending))state=pending;
   else try{state=native.Current(t.Id);}catch(UnauthorizedAccessException){continue;}catch(IOException){continue;}catch(System.Security.SecurityException){continue;}
   if(state.HasValue&&(state.Value||Plan.CanReverse(t.Id)))output.Set(t,state);
  }
  return output;
 }
 void ExportWindows(){
  var output=WindowsSnapshot();
  if(output.Map.Count==0){Info("Экспорт CFG","Нет определённых значений. Выберите нужные настройки и повторите экспорт.");return;}
  var d=new SaveFileDialog{Title="Экспорт Windows Tweaks с учётом выбранных изменений",FileName="GhostInput-WindowsTweaks.cfg",DefaultExt=".cfg",Filter="GhostInput (*.cfg)|*.cfg",OverwritePrompt=true};
  if(d.ShowDialog(this)!=true)return;
  File.WriteAllText(d.FileName,output.Cfg(),System.Text.Encoding.ASCII);
  Info("Windows Tweaks сохранены","В файле "+output.Map.Count+" параметров, включая выбранные изменения ("+plan.Map.Count+"). Пропущено неопределённых или недоступных значений — "+(output.All.Count-output.Map.Count)+". Windows не изменена.");
 }
 void Export(){
  var d=new SaveFileDialog{FileName="GhostInput.cfg",DefaultExt=".cfg",Filter="GhostInput (*.cfg)|*.cfg"};
  if(d.ShowDialog(this)==true){File.WriteAllText(d.FileName,plan.Cfg(),System.Text.Encoding.ASCII);Info("План сохранён","Файл содержит только выбранные действия. Windows не изменена.");}
 }
 internal void Review(){
  if(plan.Map.Count==0){Info("План пуст","Используйте переключатели в строках. Нажмите на название настройки, чтобы увидеть последствия и выбрать направление. До подтверждения ничего не изменится.");return;}
  var p=Modal("Проверка плана    ·    "+plan.Map.Count,660,980);
  int high=plan.Selected.Count(t=>t.Risk>=2);int pc=plan.Selected.Count(t=>t.Scope=="M");int minus=plan.Map.Count(k=>!k.Value);
  Txt(p,"Высокий риск   "+high+"        Весь ПК   "+pc+"        Обратные действия   "+minus,27,79,912,38,17,high>0?colors[2]:accent,true);
  Txt(p,"«+» выполняет действие в названии. «−» отключает этот твик и может вновь разрешить доступ.",27,115,920,34,16,sub);
  var stack=new StackPanel();
  At(p,new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},25,159,932,349);
  foreach(var t in plan.Selected.OrderByDescending(x=>x.Risk)){
   var a=new Canvas{Width=895,Height=83};stack.Children.Add(a);
   Box(a,0,0,890,1,0,hair);
   Txt(a,(plan.Map[t.Id]?"+  ":"−  ")+t.Id+"    "+t.Name,3,4,655,31,16,ink,true);
   Txt(a,snapshot.TryGetValue(t.Id,out bool previous)?(previous==plan.Map[t.Id]?"Как в CFG":"Изменение CFG"):t.Area,668,3,128,31,14,sub);
   Txt(a,(plan.Map[t.Id]?"":"При включении твика • ")+t.Effect,4,34,795,43,14.5,colors[Math.Min(2,t.Risk)],false,false,true);
   Btn(a,"Убрать",800,21,88,36,()=>{plan.Set(t,null);Rows();Review();},false,null,14);
  }
  Txt(p,"Перед записью GhostInput сохранит исходные значения. Изменения для всего ПК требуют прав администратора.",27,515,927,52,16,sub,false,false,true);
  Btn(p,"Очистить",25,585,133,46,()=>{plan.Map.Clear();Rows();Dismiss();});
  Btn(p,"Экспорт CFG",170,585,157,46,Export);
  Btn(p,"Применить изменения",664,585,289,46,ApplyNative,true);
 }
 void ApplyNative(){
  if(plan.Selected.Any(t=>native.Profiles[t.Id].Admin)&&!WindowsStore.Elevated){
   Admin("--windows");return;
  }
  Confirm("Применить выбранные изменения?","Изменения затронут "+plan.Map.Count+" параметров. Перед записью проверьте список, особенно пункты высокого риска. Для обновления некоторых функций нужен повторный вход или перезагрузка.","Записать",()=>{
   int ok=0;string errors="";
   foreach(var kv in plan.Map.ToArray())try{native.Change(kv.Key,kv.Value);ok++;plan.Map.Remove(kv.Key);}catch(Exception ex){errors+=kv.Key+"  "+ex.Message+"\n";}
   Rows();if(notice||errors!="")Info("Результат записи","Обработано "+ok+". Осталось "+plan.Map.Count+". Политики и версия Windows могут влиять на результат.\n"+errors);
  });
 }
 void UndoMenu(){
  var p=Modal("Исходные значения",580,854);var box=new StackPanel();
  At(p,new ScrollViewer{Content=box,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},25,93,803,450);
  foreach(var t in plan.All.Where(t=>native.Profiles.ContainsKey(t.Id)&&native.Saved(t.Id))){
   var row=new Canvas{Width=770,Height=63};box.Children.Add(row);
   Txt(row,t.Id+"   "+t.Name,6,0,585,60,16);
   Btn(row,"Восстановить",597,9,161,42,()=>Confirm("Восстановить "+t.Id+"?",t.Name,"Вернуть",()=>{native.Restore(t.Id);plan.Map.Remove(t.Id);Rows();UndoMenu();}));
  }
  if(box.Children.Count==0)Txt(p,"Нет сохранённых изменений этой версии.",30,130,780,50,18,sub);
 }
 void Settings(){
  var p=Modal("Настройки GhostInput",199);
  Toggle(p,"Анимации интерфейса",30,106,619,animations,v=>animations=v,()=>{Draw();Settings();});
 }
 void Help(){Info("GhostInput 0.4.3","Windows Tweaks работает автономно. Для фильтрации доступны "+native.Profiles.Count+" параметров. Черта в центре означает, что исходное значение не определено. Переключатель задаёт действие из названия. Перед записью нажмите «Применить» и проверьте список. Для восстановления используйте «Отмена изменений».");}
}
}
