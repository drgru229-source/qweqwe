using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Ghost {
internal static class MachineIdentity {
 [DllImport("kernel32.dll")]static extern uint GetSystemFirmwareTable(uint provider,uint table,[Out]byte[] bytes,uint size);
 static string Firmware(){
  try{
   const uint id=0x52534d42;
   uint n=GetSystemFirmwareTable(id,0,null,0);
   if(n<12||n>16777216)return "";
   byte[] b=new byte[n];if(GetSystemFirmwareTable(id,0,b,n)!=n)return "";
   for(int i=8;i+4<b.Length;){
    int len=b[i+1];if(len<4||i+len>b.Length||b[i]==127)break;
    if(b[i]==1&&len>=24){
     byte[] value=b.Skip(i+8).Take(16).ToArray();
     if(!value.All(x=>x==0)&&!value.All(x=>x==255))return Convert.ToBase64String(value);
    }
    i+=len;while(i+1<b.Length&&(b[i]!=0||b[i+1]!=0))i++;i+=2;
   }
  }catch{}
  return "";
 }
 internal static byte[] Hardware(){
  using var k=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
  string guid=k?.GetValue("MachineGuid") as string;
  if(!Guid.TryParse(guid,out var id)||id==Guid.Empty)throw new IOException("Windows не предоставила идентификатор установки.");
  return FormatV1.Hash(FormatV1.Text("GhostInput/HWID/v1/"+id.ToString("N")+"/"+Firmware()));
 }
}
}
