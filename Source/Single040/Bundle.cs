using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Ghost {
// Third-party programs need real paths. Keep each launch separate, including concurrent sessions.
internal sealed class Bundle:IDisposable {
 public const string Cleaner="NVCleanstall_1.19.0.exe", Realtek="RealtekNetadaptercx.exe", Policy="intPolicy_x64.exe",
  Inspector="nvidiaProfileInspector.exe", Profile="Ghost Precision.nip";
 public const string Device="DeviceCleanup.exe", Tcp="TCPOptimizer.exe", Preset="private net settings2.spg", Ddu="DDU.zip";
 static readonly Dictionary<string,string> expected=new(){
  {Ddu,"C25ACC7B459FBEA71739CC71A07A8B3EFC855C0BBDFA1A91CA6A085371C9DA7E"},
  {Device,"A15C92096837FEEC1D17EFF8D86585450BF41E2ED6AD09D79B525735A3C9F876"},
  {Preset,"84620B39D8DD506C2E5CA5D7FDE39FB9E1ABA078F97382A4D934763D5D8D2819"},
  {Tcp,"0A49DC0D2CE725AF347DF632539B70AFCFD22B38E285920B515143332A5511E9"},
  {Cleaner,"9DD36EF956AF927CF41FA441F91B329A7973E13965E4E7D70E6FA9C1DF1CADE6"},
  {Realtek,"8F700F87949F5CBF6493DDB61EAFFD9AFB2FB7262AD3F2BEDCDC1ADD121CD988"},
  {Policy,"EFB1CA93C6BEEF992B59AD8B4C8B83C418B418040514D8597D9E4CA0686B0E46"},
  {Inspector,"74CD2D5B03AFB5876052DE79F4AEE9835EBB296F18363C705EB850549ED9EA6F"},
  {Profile,"61B0ABCE0E97152414FA0D8E9D0B372AC8D270A5CF7914BD8EF0C54B91BB17C9"}
 };
 internal readonly string Folder=Path.Combine(Path.GetTempPath(),"GhostInput-"+Guid.NewGuid().ToString("N"));
 readonly List<string> files=new();
 readonly List<Stream> holds=new();
 Process child;
 public static Stream Resource(string name)=>Activation.Resource(name);
 public string Extract(string name){
  if(!expected.TryGetValue(name,out var hash))throw new IOException("Неизвестный компонент.");
  Directory.CreateDirectory(Folder);
  var dest=Path.Combine(Folder,name);
  using(var src=name==Ddu?Assembly.GetExecutingAssembly().GetManifestResourceStream(name):Resource(name))
  using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   files.Add(dest);src.CopyTo(output);
  }
  var check=File.OpenRead(dest);holds.Add(check);
  using var sha=SHA256.Create();
  if(BitConverter.ToString(sha.ComputeHash(check)).Replace("-","")!=hash)throw new IOException("Повреждён компонент "+name);
  if(name==Profile){check.Dispose();holds.Remove(check);}
  return dest;
 }
 public string UnpackDdu(){
  string zip=Extract(Ddu);
  System.IO.Compression.ZipFile.ExtractToDirectory(zip,Folder);
  var exe=Path.Combine(Folder,"Display Driver Uninstaller.exe");
  if(!File.Exists(exe))throw new IOException("Отсутствует DDU.");
  files.Add(exe);return exe;
 }
 public Process Start(ProcessStartInfo info){
  if(!files.Contains(info.FileName)||child!=null)throw new InvalidOperationException();
  info.WorkingDirectory=Folder;
  var p=Process.Start(info)??throw new IOException("Не удалось запустить компонент.");
  try{child=Process.GetProcessById(p.Id);}catch(ArgumentException){}
  return p;
 }
 void Clear(){
  foreach(var stream in holds)stream.Dispose();
  for(int i=0;i<20;i++){
   try{
    foreach(var file in files)File.Delete(file);
    if(Directory.Exists(Folder))Directory.Delete(Folder,files.Contains(Path.Combine(Folder,Ddu)));
    return;
   }catch(IOException){}catch(UnauthorizedAccessException){}
   Thread.Sleep(150);
  }
 }
 public void Dispose(){
  if(child==null||child.HasExited){child?.Dispose();Clear();return;}
  new Thread(()=>{try{child.WaitForExit();}catch(InvalidOperationException){}finally{child.Dispose();Clear();}})
   {IsBackground=false,Name="GhostInput component cleanup"}.Start();
 }
}
}
