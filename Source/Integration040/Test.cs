using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using System.Linq;
using System.Security.Cryptography;

class Integration {
 const BindingFlags Methods=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Public;
 static object New(Type type,params object[] args)=>Activator.CreateInstance(type,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance,null,args,null);
 static object Call(Type t,object instance,string action,params object[] args)=>t.GetMethod(action,Methods).Invoke(instance,args);
 static void Assert(bool ok,string s){if(!ok)throw new Exception(s);Console.WriteLine("OK "+s);}
 static void Invoke(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 static T Field<T>(object instance,string name)=>(T)instance.GetType().GetField(name,Methods).GetValue(instance);
 [STAThread] static int Main(){
  try{return Run();}catch(Exception e){Console.WriteLine(e);return 1;}
 }
 static int Run(){
  var client=Assembly.LoadFile(Path.GetFullPath("GhostInput.exe"));
  var owner=Assembly.LoadFile(Path.GetFullPath("GhostInput-Keygen.exe"));
  foreach(var app in new[]{client,owner})Call(app.GetType("Ghost.FormatV1"),null,"Integrity");
  Assert(client.GetType("Ghost.Owner")==null&&!client.GetManifestResourceNames().Contains("Location"),"client contains neither issuer code nor vault path");
  Assert((bool)Call(owner.GetType("Ghost.Owner"),null,"Available"),"owner key accessible");
  var ui=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var gen=(Window)New(owner.GetType("Ghost.AccessUI"));
  Call(gen.GetType(),gen,"Preview","Keygen.png");
  var at=client.GetType("Ghost.Activation");
  var hw=(byte[])Call(at,null,"Hardware");
  var issuer=owner.GetType("Ghost.Owner");
  var foreign=(byte[])hw.Clone();foreign[0]^=1;
  bool refused=false;
  try{Call(issuer,null,"BoundPath",foreign);}catch(TargetInvocationException ex)when(ex.InnerException is UnauthorizedAccessException){refused=true;}
  Assert(refused,"key generator rejects a different machine identity");
  var folder=Path.GetFullPath("Test-"+Guid.NewGuid().ToString("N"));bool written=true;
  try{
   using var device=(IDisposable)New(at,hw,written?folder:null);
   var gate=(Window)New(client.GetType("Ghost.AccessUI"),device);
   var code=Field<TextBox>(gate,"request").Text;
   Field<TextBox>(gen,"request").Text=code;Invoke(Field<Button>(gen,"submit"));
   var token=Field<TextBox>(gen,"token").Text;
   Assert(token.StartsWith("GIK1-"),"owner UI issued token");
   if(written){
    gate.WindowStartupLocation=WindowStartupLocation.Manual;gate.Top=gate.Left=-10000;gate.ShowInTaskbar=false;
    gate.ContentRendered+=(s,e)=>{
     var input=Field<TextBox>(gate,"token");var submit=Field<Button>(gate,"submit");
     input.Text="invalid";Invoke(submit);Assert(gate.IsVisible,"reject invalid key");
     input.Text=token;Invoke(submit);if(gate.IsVisible)throw new Exception(Field<TextBlock>(gate,"message").Text);
    };
    Assert(gate.ShowDialog()==true,"valid access via dialog");
    using var repeat=(IDisposable)New(at,hw,folder);
    Assert((bool)Call(at,repeat,"Restore"),"restart accepts saved key");
    var alt=(byte[])hw.Clone();alt[0]^=1;
    using var another=(IDisposable)New(at,alt,folder);
    Assert(!(bool)Call(at,another,"Restore"),"reject hardware change with same installation");
   }else{
    Assert((bool)Call(at,device,"Unlock",token,false),"cross-EXE validation");
    gate.Close();
   }
   gen.Close();
   var t=client.GetType("Ghost.Main");var win=(Window)New(t);
   ui.ShutdownMode=ShutdownMode.OnLastWindowClose;
   bool opened=false;
   win.ContentRendered+=(s,e)=>{opened=true;win.Close();};
   var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(9)};
   timer.Tick+=(s,e)=>{timer.Stop();ui.Shutdown();};timer.Start();
   Call(t,win,"RunApp",ui);
   Assert(opened,"main window opens after activation");
  }finally{if(Directory.Exists(folder)){File.Delete(Path.Combine(folder,"Device.dat"));File.Delete(Path.Combine(folder,"Access.dat"));Directory.Delete(folder,false);}}
  return 0;
 }
}
