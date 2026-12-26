using System;
using System.Runtime.InteropServices;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
namespace Ghost {
internal class InputUnit {
 [StructLayout(LayoutKind.Sequential)] internal struct Device {public IntPtr handle; public uint type;}
 [StructLayout(LayoutKind.Sequential)] struct Key {public Guid guid;public uint id;}
 [DllImport("user32")] static extern uint GetRawInputDeviceList([Out] Device[] a,ref uint n,uint size);
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern uint GetRawInputDeviceInfoW(IntPtr h,uint what,StringBuilder s,ref uint n);
 [DllImport("cfgmgr32")] static extern int CM_Locate_DevNodeW(out uint node,[MarshalAs(UnmanagedType.LPWStr)]string id,uint flags);
 [DllImport("cfgmgr32")] static extern int CM_Get_Parent(out uint parent,uint node,uint flags);
 [DllImport("cfgmgr32",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_IDW(uint node,StringBuilder id,uint size,uint flags);
 [DllImport("cfgmgr32")] static extern int CM_Get_DevNode_PropertyW(uint node,ref Key key,out uint type,byte[] buf,ref uint len,uint flags);
 static string Property(uint node,Guid guid,uint id){
  var key=new Key{guid=guid,id=id};
  uint n=2048;var b=new byte[n];
  return CM_Get_DevNode_PropertyW(node,ref key,out var t,b,ref n,0)==0&&t==18?Encoding.Unicode.GetString(b,0,(int)n).TrimEnd('\0'):"";
 }

 public string id,name,port="—",hub="—",bus="USB";
 public Dictionary<IntPtr,uint> sources=new();
 public HashSet<uint> boot=new();
 public uint? Kind(){
  var types=sources.Values.Distinct().ToArray();
  if(types.Length==1)return types[0];
  if(Regex.IsMatch(name,@"^LAMZU (?:Pro 1K Receiver|Atlantis Pro)$",RegexOptions.IgnoreCase))return 0;
  if(boot.Count==1)return boot.First();
  bool m=Regex.IsMatch(name,@"mouse|мышь",RegexOptions.IgnoreCase),k=Regex.IsMatch(name,@"keyboard|клавиатура",RegexOptions.IgnoreCase);
  return m==k?(uint?)null:m?0u:1u;
 }
 public static List<InputUnit> Scan(){
  uint n=0,size=(uint)Marshal.SizeOf(typeof(Device));
  if(GetRawInputDeviceList(null,ref n,size)==uint.MaxValue)throw new Exception("Список устройств недоступен.");
  var a=new Device[n];var count=GetRawInputDeviceList(a,ref n,size);
  if(count==uint.MaxValue)throw new Exception("Состав устройств изменился. Обновите список.");
  var units=new Dictionary<string,InputUnit>(StringComparer.OrdinalIgnoreCase);
  foreach(var d in a.Take((int)count).Where(x=>x.type<2)){
   uint len=2048;var buf=new StringBuilder((int)len);
   if(GetRawInputDeviceInfoW(d.handle,0x20000007,buf,ref len)==uint.MaxValue)continue;
   var parts=buf.ToString().Split('#');if(parts.Length<4)continue;
   string path=parts[0].Substring(4)+"\\"+parts[1]+"\\"+parts[2];
   if(CM_Locate_DevNodeW(out var node,path,0)!=0)continue;
   uint? protocol=null;
   for(int i=0;i<16;i++){
    buf.Clear();if(CM_Get_Device_IDW(node,buf,2048,0)!=0)break;
    string id=buf.ToString().ToUpperInvariant();
    if(id.StartsWith(@"USB\VID_")||id.StartsWith("BTHENUM\\")||id.StartsWith("BTHLEDEVICE\\")||id.StartsWith("ACPI\\")){
     using var reg=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\"+id);
     foreach(string c in reg?.GetValue("CompatibleIDs") as string[]??Array.Empty<string>()){
      if(c.EndsWith("SubClass_01&Prot_01",StringComparison.OrdinalIgnoreCase))protocol=1;
      if(c.EndsWith("SubClass_01&Prot_02",StringComparison.OrdinalIgnoreCase))protocol=0;
     }
     if(!id.Contains("&MI_")){
      if(!units.TryGetValue(id,out var u)){
       u=new InputUnit{id=id,name=Property(node,new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"),4),bus=id.StartsWith("USB")?"USB":id.StartsWith("BTH")?"Bluetooth":"Встроенное"};
       if(u.name=="")u.name=reg?.GetValue("FriendlyName") as string??"";
       string location=Property(node,new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),15);
       if(string.IsNullOrEmpty(location))location=reg?.GetValue("LocationInformation") as string??"";
       var match=Regex.Match(location.Trim(),@"^Port_#0*(\d+)\.Hub_#0*(\d+)$",RegexOptions.IgnoreCase);
       if(u.bus=="USB"&&match.Success){u.port=match.Groups[1].Value;u.hub=match.Groups[2].Value;}
       units[id]=u;
      }
      u.sources[d.handle]=d.type;if(protocol.HasValue&&protocol==d.type)u.boot.Add(d.type);break;
     }
    }
    if(id.StartsWith("ROOT\\")||id.StartsWith("PCI\\")||CM_Get_Parent(out var next,node,0)!=0)break;
    node=next;
   }
  }
  return units.Values.OrderBy(u=>u.port).ToList();
 }
}
}
