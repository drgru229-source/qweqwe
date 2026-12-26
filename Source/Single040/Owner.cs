using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;

namespace Ghost {
internal static class Owner {
 const string VaultName="GhostInput.owner";
 static readonly byte[] entropy=FormatV1.Text("GhostInput/owner/1");
 static byte[] HostEntropy(byte[] hardware,byte[] issuer)=>FormatV1.Hash(FormatV1.Join(FormatV1.Text("GhostInput/keygen-host/v1"),hardware,issuer));
#if PROVISION
 static string vault;
#else
 internal static string BoundPath(byte[] hardware){
  try{
   using var f=Assembly.GetExecutingAssembly().GetManifestResourceStream("Location")??throw new InvalidDataException();
   using var m=new MemoryStream();f.CopyTo(m);
   var data=ProtectedData.Unprotect(m.ToArray(),HostEntropy(hardware,FormatV1.PublicKey()),DataProtectionScope.CurrentUser);
   var location=System.Text.Encoding.UTF8.GetString(data);
   if(!Path.IsPathRooted(location)||Path.GetFileName(location)!=VaultName)throw new InvalidDataException();
   return location;
  }catch(CryptographicException){
   throw new UnauthorizedAccessException("Для генератора требуется исходный компьютер и учётная запись Windows владельца.");
  }
 }
 internal static void RequireHost()=>BoundPath(MachineIdentity.Hardware());
#endif
 static string Destination{
  get{
#if PROVISION
   return vault;
#else
   string original=BoundPath(MachineIdentity.Hardware());
   var local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GhostInput","Issuer",VaultName);
   return File.Exists(original)?original:local;
#endif
  }
 }
 internal static void Save(byte[] owner){
  if(owner.Length!=168)throw new InvalidDataException();
  var file=Destination;Directory.CreateDirectory(Path.GetDirectoryName(file));
  var encrypted=ProtectedData.Protect(owner,entropy,DataProtectionScope.LocalMachine);
  using var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);f.Write(encrypted,0,encrypted.Length);
 }
 internal static byte[] Load(){
  var secret=ProtectedData.Unprotect(File.ReadAllBytes(Destination),entropy,DataProtectionScope.LocalMachine);
  if(secret.Length!=168)throw new InvalidDataException();
#if !PROVISION
  Validate(secret);
#endif
  return secret;
 }
 internal static byte[] Pub(byte[] secret){
  using var k=CngKey.Import(secret.Take(104).ToArray(),CngKeyBlobFormat.EccPrivateBlob);
  return k.Export(CngKeyBlobFormat.EccPublicBlob);
 }
 internal static void Validate(byte[] secret){
  if(secret.Length!=168||!Pub(secret).SequenceEqual(FormatV1.PublicKey()))throw new CryptographicException("Копия от другого выпуска GhostInput.");
 }
 internal static byte[] Seal(byte[] secret,string name,byte[] data){
  using var aes=Aes.Create();aes.Key=secret.Take(32).ToArray();aes.GenerateIV();
  using var encrypt=aes.CreateEncryptor();
  var body=FormatV1.Join(aes.IV,encrypt.TransformFinalBlock(data,0,data.Length));
  return FormatV1.Join(body,FormatV1.Mac(secret,name,body));
 }
 internal static string Issue(string code){
  var request=FormatV1.Request(code);
  var owner=Load();
  try{
   using var rsa=new RSACng();
   rsa.ImportParameters(new RSAParameters{Modulus=request.Skip(32).ToArray(),Exponent=new byte[]{1,0,1}});
   var wrapped=rsa.Encrypt(owner.Skip(104).ToArray(),RSAEncryptionPadding.OaepSHA256);
   using var key=CngKey.Import(owner.Take(104).ToArray(),CngKeyBlobFormat.EccPrivateBlob);
   using var ec=new ECDsaCng(key);
   byte[] sig=ec.SignData(FormatV1.Message(request,wrapped),HashAlgorithmName.SHA256);
   if(!FormatV1.Verify(request,wrapped,sig))throw new CryptographicException();
   return FormatV1.LicenseTag+FormatV1.Encode(FormatV1.Join(wrapped,sig));
  }finally{Array.Clear(owner,0,owner.Length);}
 }
 static byte[] Derive(string password,byte[] salt){
  if(password.Length<14||password.Length>256||string.IsNullOrWhiteSpace(password))throw new ArgumentException("Введите пароль длиной от 14 до 256 символов.");
  using var kdf=new Rfc2898DeriveBytes(password,salt,600000,HashAlgorithmName.SHA256);
  return kdf.GetBytes(64);
 }
 internal static byte[] Backup(string password){
  byte[] salt=FormatV1.Random(16),secret=Load();
  try{return FormatV1.Join(FormatV1.Text("GIB1"),salt,Seal(Derive(password,salt),"Backup",secret));}
  finally{Array.Clear(secret,0,secret.Length);}
 }
 internal static byte[] ReadBackup(string password,byte[] bytes){
  if(bytes.Length!=244||!bytes.Take(4).SequenceEqual(FormatV1.Text("GIB1")))throw new InvalidDataException();
  var secret=FormatV1.Open(Derive(password,bytes.Skip(4).Take(16).ToArray()),"Backup",bytes.Skip(20).ToArray());
  Validate(secret);return secret;
 }
 internal static bool Available(){
  try{var s=Load();Array.Clear(s,0,s.Length);return true;}catch{return false;}
 }
 internal static void Import(string password,string path){
  if(new FileInfo(path).Length!=244)throw new InvalidDataException();
  var s=ReadBackup(password,File.ReadAllBytes(path));
  try{
   if(File.Exists(Destination)){
    if(Available())return;
    throw new IOException("Существующее хранилище не читается. Перенесите его в безопасное место и повторите восстановление.");
   }
   Save(s);
  }finally{Array.Clear(s,0,s.Length);}
 }
#if PROVISION
 static void Main(string[] args){
  vault=Path.GetFullPath(args.Length==0?Path.Combine("..","GhostOwner",VaultName):args[0]);
  if(args.Length>0&&(!File.Exists(vault)||Path.GetFileName(vault)!=VaultName))
   throw new IOException("Owner vault not found.");
  var folder="Sealed";Directory.CreateDirectory(folder);
  if(!File.Exists(Destination)){
   if(File.Exists("Issuer.pub"))throw new IOException("Missing existing owner key. Restore it first.");
   using var ec=new ECDsaCng(256);
   Save(FormatV1.Join(ec.Key.Export(CngKeyBlobFormat.EccPrivateBlob),FormatV1.Random(64)));
  }
  var owner=Load();var pub=Pub(owner);
  if(File.Exists("Issuer.pub")&&!File.ReadAllBytes("Issuer.pub").SequenceEqual(pub))throw new IOException("Issuer mismatch.");
  File.WriteAllBytes("Issuer.pub",pub);
  var binding=ProtectedData.Protect(FormatV1.Text(Destination),HostEntropy(MachineIdentity.Hardware(),pub),DataProtectionScope.CurrentUser);
  File.WriteAllBytes("Owner.bind",binding);
  foreach(var pair in new[]{("Native","Native.txt"),("Catalog","Catalog.txt"),("Gaming","Gaming.txt"),("Names",@"Assets\SettingNames.txt"),("Plans",@"Assets\Plans.txt"),("Ghost Precision.nip",@"Assets\Ghost Precision.nip"),
    ("private net settings2.spg",@"Assets\private net settings2.spg"),("WU.tweaks.json",@"Assets\WinUtil\tweaks.json"),("WU.dns.json",@"Assets\WinUtil\dns.json")}){
   var secret=owner.Skip(104).ToArray();
   var original=File.ReadAllBytes(pair.Item2);
   var data=Seal(secret,pair.Item1,original);
   if(!FormatV1.Open(secret,pair.Item1,data).SequenceEqual(original))throw new IOException();
   File.WriteAllBytes(Path.Combine(folder,pair.Item1),data);
  }
  using var strong=new RSACryptoServiceProvider(3072){PersistKeyInCsp=false};
  using var f=new FileStream(Path.Combine("..","GhostOwner","build.snk"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
  var key=strong.ExportCspBlob(true);f.Write(key,0,key.Length);
 }
#endif
}
}
