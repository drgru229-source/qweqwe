using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
namespace Ghost {
internal sealed class GpuEngines:IDisposable {
 [DllImport("pdh.dll")]static extern uint PdhOpenQueryW(IntPtr source,IntPtr data,out IntPtr query);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhAddEnglishCounterW(IntPtr query,string path,IntPtr data,out IntPtr counter);
 [DllImport("pdh.dll")]static extern uint PdhCollectQueryData(IntPtr query);
 [DllImport("pdh.dll")]static extern uint PdhGetFormattedCounterArrayW(IntPtr counter,uint flags,ref uint bytes,out uint count,IntPtr memory);
 [DllImport("pdh.dll")]static extern uint PdhCloseQuery(IntPtr query);
 [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetLuid(IntPtr handle,[Out]byte[] luid,out uint mask);
 [DllImport("dxgi.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr factory);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Description{
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
  public uint Vendor,Device,SubSys,Revision;
  public UIntPtr Dedicated,Video,Shared;
  public uint Low,High,Flags;
 }
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Enumerate(IntPtr factory,uint index,out IntPtr item);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Describe(IntPtr item,out Description result);
 static T Method<T>(IntPtr obj,int slot)where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size));
 // IDXGIFactory1::EnumAdapters1 and IDXGIAdapter1::GetDesc1. Ignore the software adapter.
 static string HardwareLuid(bool nvidia){
  var iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
  if(CreateDXGIFactory1(ref iid,out var factory)<0)return null;
  try{
   var enumerate=Method<Enumerate>(factory,12);string best=null;ulong mem=0;
   for(uint i=0;i<64&&enumerate(factory,i,out var item)==0;i++){
    try{
     if(Method<Describe>(item,10)(item,out var d)<0||(d.Flags&2)!=0||nvidia&&d.Vendor!=0x10de)continue;
     if(best!=null&&d.Dedicated.ToUInt64()<=mem)continue;
     mem=d.Dedicated.ToUInt64();best="luid_0x"+d.High.ToString("x8")+"_0x"+d.Low.ToString("x8")+"_";
    }finally{Marshal.Release(item);}
   }
   return best;
  }finally{Marshal.Release(factory);}
 }
 IntPtr query,counter,buffer;
 uint capacity;
 bool sampled;
 string adapter;
 public GpuEngines(IntPtr gpu){
  if(gpu!=IntPtr.Zero)try{
   var id=new byte[8];
   if(nvmlDeviceGetLuid(gpu,id,out _) == 0)adapter="luid_0x"+BitConverter.ToUInt32(id,4).ToString("x8")+"_0x"+BitConverter.ToUInt32(id,0).ToString("x8")+"_";
  }catch{}
  if(adapter==null)try{adapter=HardwareLuid(gpu!=IntPtr.Zero);}catch{}
  if(PdhOpenQueryW(IntPtr.Zero,IntPtr.Zero,out query)==0)
   PdhAddEnglishCounterW(query,@"\GPU Engine(*)\Utilization Percentage",IntPtr.Zero,out counter);
 }
 internal static void Add(Dictionary<string,double> totals,string instance,double value,string filter){
  if(instance==null||double.IsNaN(value)||double.IsInfinity(value)||value<0)return;
  int i=instance.IndexOf("luid_",StringComparison.OrdinalIgnoreCase);
  if(i<0)return;
  if(filter!=null&&instance.IndexOf(filter,StringComparison.OrdinalIgnoreCase)!=i)return;
  int j=instance.IndexOf("_engtype_",i,StringComparison.OrdinalIgnoreCase);
  if(j<0||instance.IndexOf("_eng_",i,StringComparison.OrdinalIgnoreCase)<0)return;
  var key=instance.Substring(i,j-i);
  totals.TryGetValue(key,out double v);totals[key]=Math.Min(v+value,100);
 }
 public double? Read(){
  if(counter==IntPtr.Zero||PdhCollectQueryData(query)!=0)return null;
  if(!sampled){sampled=true;return null;}
  for(int attempt=0;attempt<3;attempt++){
   uint size=capacity;
   var result=PdhGetFormattedCounterArrayW(counter,0x200|0x8000,ref size,out var count,buffer);
   if(result==0x800007D2&&size>0&&size<33554432){
    uint next=size+4096;
    var replacement=Marshal.AllocHGlobal((int)next);
    Marshal.FreeHGlobal(buffer);buffer=replacement;capacity=next;continue;
   }
   if(result!=0||count>capacity/24)return null;
   // x64 PDH_FMT_COUNTERVALUE_ITEM_W: pointer, DWORD status, padding, double.
   var totals=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
   for(int k=0;k<count;k++){
    var row=buffer+k*24;
    if((uint)Marshal.ReadInt32(row,8)>1)continue;
    Add(totals,Marshal.PtrToStringUni(Marshal.ReadIntPtr(row)),BitConverter.Int64BitsToDouble(Marshal.ReadInt64(row,16)),adapter);
   }
   return totals.Count==0?(double?)null:totals.Values.Max();
  }
  return null;
 }
 public void Dispose(){
  if(query!=IntPtr.Zero)PdhCloseQuery(query);
  Marshal.FreeHGlobal(buffer);buffer=query=counter=IntPtr.Zero;
 }
}
}
