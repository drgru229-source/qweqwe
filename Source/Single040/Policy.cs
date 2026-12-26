using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Windows.Controls;
namespace Ghost {
internal static class PolicyTool {
 [DllImport("user32")] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string text);
 [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32")] static extern IntPtr GetDlgItem(IntPtr h,int id);
 [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32")] static extern bool ShowWindow(IntPtr h,int cmd);
 [DllImport("user32")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h,uint m,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
 static int Send(IntPtr h,uint m,int w,IntPtr l=default){
  if(h==IntPtr.Zero||SendMessageTimeoutW(h,m,(IntPtr)w,l,2,2000,out var result)==IntPtr.Zero)throw new IOException("Interrupt Policy не отвечает. Проверьте права запуска.");
  return unchecked((int)result.ToInt64());
 }
 static string Read(IntPtr h,int i=-1){
  int size=i<0?Send(h,14,0):Send(h,394,i);
  if(size<1||size>32768)return "";
  var mem=Marshal.AllocHGlobal((size+1)*2);
  try{int n=Send(h,i<0?13u:393u,i<0?size+1:i,mem);return n<1?"":Marshal.PtrToStringUni(mem,n);}
  finally{Marshal.FreeHGlobal(mem);}
 }
 public static bool Composite(InputUnit u){
  if(u.bus!="USB"||u.port=="—"||u.hub=="—")return false;
  using var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\"+u.id);
  return string.Equals(k?.GetValue("Service") as string,"usbccgp",StringComparison.OrdinalIgnoreCase);
 }
 public static string Open(InputUnit u,bool verify=false){
  if(!InputUnit.Scan().Any(x=>x.id==u.id&&x.port==u.port&&x.hub==u.hub&&x.Kind()==u.Kind()))throw new IOException("Подключение изменилось. Нажмите «Обновить» и выберите устройство заново.");
  if(!Composite(u))throw new IOException("Составное USB-устройство не найдено. Обновите список.");
  string target="Port_#"+int.Parse(u.port).ToString("D4")+".Hub_#"+int.Parse(u.hub).ToString("D4");
  using var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\"+u.id);
  var desc=(key.GetValue("DeviceDesc") as string??"").Split(';').Last();
  var friendly=key.GetValue("FriendlyName") as string;
  using var package=new Bundle();var file=package.Extract(Bundle.Policy);
  using var p=package.Start(new ProcessStartInfo(file){UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Path.GetDirectoryName(file)});
  IntPtr dialog=IntPtr.Zero,list=IntPtr.Zero;bool keep=false;
  try{
   p.WaitForInputIdle(4500);
   for(int a=0;a<40&&!p.HasExited&&list==IntPtr.Zero;a++){
    for(var h=IntPtr.Zero;(h=FindWindowEx(IntPtr.Zero,h,"#32770",null))!=IntPtr.Zero;){
     GetWindowThreadProcessId(h,out int pid);
     if(pid!=p.Id||GetDlgItem(h,1002)==IntPtr.Zero)continue;
     dialog=h;list=GetDlgItem(h,1001);break;
    }
    if(list==IntPtr.Zero)Thread.Sleep(75);
   }
   if(list==IntPtr.Zero)throw new IOException("Не удалось открыть список Interrupt Policy.");
   int count=Send(list,395,0);
   for(int i=0;i<count;i++){
    string label=Read(list,i);
    if(label.Length==0||!new[]{desc,friendly,"USB Composite Device","Составное USB устройство","Составное USB-устройство"}.Contains(label,StringComparer.OrdinalIgnoreCase))continue;
    if(Send(list,390,i)!=i)continue;
    Send(dialog,273,65536+1001,list);
    var location=Read(GetDlgItem(dialog,1002));
    if(!target.Equals(location,StringComparison.OrdinalIgnoreCase)||Send(list,392,0)!=i)continue;
    if(!InputUnit.Scan().Any(x=>x.id==u.id&&x.port==u.port&&x.hub==u.hub))break;
    Send(list,407,Math.Max(0,i-3));
    if(!verify){ShowWindow(dialog,5);SetForegroundWindow(dialog);keep=true;}
    return label+"  "+location;
   }
   throw new IOException("Не найдено точное совпадение для "+target+". Обновите список и проверьте подключение.");
  }finally{
   if(!keep&&!p.HasExited){
    if(dialog!=IntPtr.Zero)PostMessage(dialog,16,IntPtr.Zero,IntPtr.Zero);
    if(!p.WaitForExit(700))p.Kill();
   }
  }
 }
}
internal partial class Main{
 bool policy,openingPolicy;
 async void SelectPolicy(InputUnit u){
  if(openingPolicy)return;openingPolicy=true;
  try{await Task.Run(()=>PolicyTool.Open(u));}
  catch(Exception e){Info("Interrupt Policy",e.Message);}
  finally{openingPolicy=false;}
 }
 void PolicyPage(){
  Txt(screen,"Interrupt Policy",286,66,760,60,37,ink,true);
  Txt(screen,"Выберите устройство, чтобы открыть его в Interrupt Policy Filter",288,120,810,34,17,sub);
  Btn(screen,"Обновить",1140,86,190,44,Draw,false,"\uE72C");
  var units=InputUnit.Scan().OrderByDescending(PolicyTool.Composite).ThenBy(u=>u.Kind()==null).ToArray();
  for(uint role=0;role<2;role++){
   string title=role==0?"Мышь":"Клавиатура";
   var matches=units.Where(u=>u.Kind()==role||u.Kind()==null&&u.sources.Values.Contains(role)).ToList();
   var card=Glass(screen,282+role*539,181,522,353);
   Box(card,25,25,58,58,18,active,edge);
   Icon(card,role==0?"\uE962":"\uE765",25,25,58,58,29,accent);
   Txt(card,title,99,26,390,53,24,ink,true);
   var name=Txt(card,"Устройство не найдено",27,102,460,43,20,ink,true);
   var details=Txt(card,"Проверьте подключение",27,157,470,40,17,sub);
   if(matches.Count==0)continue;
   int index=0;
   var launch=Area(card,26,272,468,54);
   var button=Btn(launch,title,0,0,468,54,()=>SelectPolicy(matches[index]),true,"\uE8A7",18);
   var unavailable=Txt(card,"Нет составного USB-устройства",26,272,468,54,16,sub,true,true);
   Btn(card,"Сведения",311,209,181,40,()=>{
    var u=matches[index];
    Info(title,u.name+"\n"+u.id+"\n\n"+(u.bus=="USB"?"Порт и хаб относятся к физическому USB-устройству или его приёмнику.":u.bus+" · USB-порт и хаб не применяются.")+"\n"+(PolicyTool.Composite(u)?"Можно открыть в Interrupt Policy.":"Для выбора в Interrupt Policy требуется составное USB-устройство с известным портом и хабом."));
   });
   void Update(){
    var u=matches[index];name.Text=u.name.Length==0?title:u.name;
    details.Text=u.bus!="USB"?u.bus:u.port=="—"?"USB  ·  Порт и хаб не определены":"Порт "+u.port+"    /    Hub #"+u.hub+(u.Kind()==null?"    ·    Общий интерфейс":"");
    bool valid=PolicyTool.Composite(u);
    button.IsEnabled=valid;
    launch.Opacity=valid?1:0;unavailable.Opacity=valid?0:1;
   }
   Update();
   if(matches.Count>1)Btn(card,"Следующее устройство",26,209,238,40,()=>{index=(index+1)%matches.Count;Update();});

  }
  var note=Glass(screen,282,557,1061,143);
  Txt(note,"Составное USB-устройство",26,18,980,42,21,ink,true);
  Txt(note,"GhostInput сверяет порт и хаб в поле Location Info. Назначение процессоров и политика прерываний останутся без изменений, пока вы сами не измените их в утилите.",27,63,997,66,17,sub,false,false,true);
 }
}
}
