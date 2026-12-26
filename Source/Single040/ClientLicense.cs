using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace Ghost {
internal sealed class Activation:IDisposable {
 static string Folder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GhostInput","Licensing","V1");
 static string Store{
  get{
#if SEPARATE_STORE
   return Path.Combine(Folder,FormatV1.Fingerprint(FormatV1.PublicKey()));
#else
   return Folder;
#endif
  }
 }
 static byte[] content;
 static readonly byte[] entropy=FormatV1.Hash(FormatV1.Join(FormatV1.Text("GhostInput/installation/v1"),FormatV1.PublicKey()));
 readonly RSACng rsa;
 readonly string folder;
 internal readonly byte[] request;
 internal readonly string Code;
 internal static byte[] Hardware()=>MachineIdentity.Hardware();
 internal Activation():this(Hardware(),Store){}
 internal Activation(byte[] hardware,string store){
  folder=store;
  if(store==null)rsa=new RSACng(3072);
  else{
   using var mutex=new System.Threading.Mutex(false,@"Local\GhostInput.Activation.1");
   try{if(!mutex.WaitOne(12000))throw new IOException("Повторите запуск через несколько секунд.");}
   catch(System.Threading.AbandonedMutexException){}
   try{
    Directory.CreateDirectory(folder);
    var path=Path.Combine(folder,"Device.dat");
    if(File.Exists(path)){
     if(new FileInfo(path).Length>16384)throw new InvalidDataException("Повреждены данные устройства.");
     var saved=File.ReadAllBytes(path);
     byte[] raw=ProtectedData.Unprotect(saved,entropy,DataProtectionScope.LocalMachine);
     try{using var key=CngKey.Import(raw,CngKeyBlobFormat.GenericPrivateBlob);rsa=new RSACng(key);}
     finally{Array.Clear(raw,0,raw.Length);}
    }else{
     rsa=new RSACng(3072);
     var raw=rsa.Key.Export(CngKeyBlobFormat.GenericPrivateBlob);
     try{SaveFile(path,ProtectedData.Protect(raw,entropy,DataProtectionScope.LocalMachine),false);}
     finally{Array.Clear(raw,0,raw.Length);}
    }
   }finally{mutex.ReleaseMutex();}
  }
  var pub=rsa.ExportParameters(false);
  if(pub.Modulus.Length!=384||!pub.Exponent.SequenceEqual(new byte[]{1,0,1}))throw new CryptographicException();
  request=FormatV1.Join(hardware,pub.Modulus);
  Code=FormatV1.RequestTag+FormatV1.Encode(FormatV1.Join(request,FormatV1.Hash(request).Take(8).ToArray()));
 }
 internal bool Unlock(string input,bool save){
  try{
   var raw=FormatV1.Decode(input,FormatV1.LicenseTag,448);
   var ciphertext=raw.Take(384).ToArray();
   if(!FormatV1.Verify(request,ciphertext,raw.Skip(384).ToArray()))return false;
   var session=rsa.Decrypt(ciphertext,RSAEncryptionPadding.OaepSHA256);
   if(session.Length!=64)return false;
   FormatV1.Open(session,"Catalog",Bytes("Catalog"));
   if(save){
    SaveFile(Path.Combine(folder,"Access.dat"),FormatV1.Text(FormatV1.LicenseTag+FormatV1.Encode(raw)),true);
   }
   content=session;return true;
  }catch(FormatException){return false;}catch(CryptographicException){return false;}
 }
 internal bool Restore(){
  var file=Path.Combine(folder,"Access.dat");
  return File.Exists(file)&&new FileInfo(file).Length<=2048&&Unlock(File.ReadAllText(file),false);
 }
 static void SaveFile(string path,byte[] data,bool overwrite){
  var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(data,0,data.Length);f.Flush(true);}
   if(overwrite&&File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static byte[] Bytes(string name){
  using var f=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)??throw new InvalidDataException("Повреждены данные GhostInput.");
  using var m=new MemoryStream();f.CopyTo(m);return m.ToArray();
 }
 internal static Stream Resource(string name){
  if(content==null)throw new InvalidOperationException("Сначала активируйте GhostInput.");
  if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return Assembly.GetExecutingAssembly().GetManifestResourceStream(name)??throw new InvalidDataException();
  return new MemoryStream(FormatV1.Open(content,name,Bytes(name)),false);
 }
 public void Dispose()=>rsa.Dispose();
}
}
