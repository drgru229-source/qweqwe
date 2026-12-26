using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Ghost {
internal static class FormatV1 {
 internal const string RequestTag="GIH1-", LicenseTag="GIK1-";
 internal static byte[] Text(string v)=>Encoding.UTF8.GetBytes(v);
 internal static byte[] Join(params byte[][] arrays)=>arrays.SelectMany(x=>x).ToArray();
 internal static byte[] Hash(byte[] bytes){using var h=SHA256.Create();return h.ComputeHash(bytes);}
 internal static byte[] Random(int n){var result=new byte[n];using var rng=RandomNumberGenerator.Create();rng.GetBytes(result);return result;}
 internal static string Encode(byte[] b)=>Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
 internal static byte[] Decode(string s,string tag,int length){
  if(string.IsNullOrEmpty(s)||s.Length>2048)throw new FormatException();
  s=new string(s.Where(c=>!char.IsWhiteSpace(c)).ToArray());
  if(!s.StartsWith(tag,StringComparison.Ordinal))throw new FormatException();
  s=s.Substring(tag.Length);
  byte[] result=Convert.FromBase64String(s.Replace('-','+').Replace('_','/')+new string('=',(4-s.Length%4)%4));
  if(result.Length!=length||Encode(result)!=s)throw new FormatException();
  return result;
 }
 internal static string Fingerprint(byte[] data)=>BitConverter.ToString(Hash(data),0,8).Replace("-","");
 internal static byte[] Request(string code){
  var all=Decode(code,RequestTag,424);
  var req=all.Take(416).ToArray();
  if(!Hash(req).Take(8).SequenceEqual(all.Skip(416))||(req[32]&128)==0||(req[415]&1)==0)throw new FormatException();
  return req;
 }
 internal static byte[] Message(byte[] request,byte[] wrapped)=>Join(Text("GhostInput/License/v1/lifetime\0"),request,wrapped);
 internal static byte[] PublicKey(){
  using var f=Assembly.GetExecutingAssembly().GetManifestResourceStream("Issuer");
  using var m=new MemoryStream();f.CopyTo(m);return m.ToArray();
 }
 internal static bool Verify(byte[] req,byte[] wrapped,byte[] sig){
  using var key=CngKey.Import(PublicKey(),CngKeyBlobFormat.EccPublicBlob);
  using var ec=new ECDsaCng(key);
  return ec.VerifyData(Message(req,wrapped),sig,HashAlgorithmName.SHA256);
 }
 internal static byte[] Mac(byte[] secret,string label,byte[] body){
  using var h=new HMACSHA256(secret.Skip(32).ToArray());
  return h.ComputeHash(Join(Text("GhostInput/Data/v1/"+label+"\0"),body));
 }
 internal static byte[] Open(byte[] secret,string label,byte[] blob){
  if(secret?.Length!=64||blob.Length<64||blob.Length%16!=0)throw new CryptographicException();
  byte[] body=blob.Take(blob.Length-32).ToArray();var mac=Mac(secret,label,body);
  int diff=0;for(int i=0;i<32;i++)diff|=mac[i]^blob[body.Length+i];
  if(diff!=0)throw new CryptographicException();
  using var aes=Aes.Create();aes.Key=secret.Take(32).ToArray();aes.IV=body.Take(16).ToArray();
  using var transform=aes.CreateDecryptor();return transform.TransformFinalBlock(body,16,body.Length-16);
 }
 [DllImport("mscoree.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 [return:MarshalAs(UnmanagedType.U1)]
 static extern bool StrongNameSignatureVerificationEx(string path,[MarshalAs(UnmanagedType.U1)]bool force,[MarshalAs(UnmanagedType.U1)]out bool verified);
 internal static void Integrity(){
  var f=Assembly.GetExecutingAssembly().Location;
  if(!StrongNameSignatureVerificationEx(f,true,out bool verified)||!verified)
   throw new InvalidDataException("Проверка целостности не пройдена. Используйте исходный EXE GhostInput.");
 }
}
}
