using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Management;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Path=System.IO.Path;
namespace Ghost {
internal sealed class Counters:IDisposable {
 [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In,Out]byte[] status);
 [DllImport("pdh.dll")] static extern uint PdhOpenQueryW(IntPtr source,IntPtr data,out IntPtr query);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr query,string path,IntPtr data,out IntPtr counter);
 [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
 [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr counter,uint flags,IntPtr type,[Out]byte[] value);
 [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern SafeFileHandle CreateFileW(string path,int access,int share,IntPtr sa,int mode,int flags,IntPtr tmpl);
 [DllImport("kernel32.dll")]static extern bool DeviceIoControl(SafeFileHandle h,uint code,byte[] input,int insize,[Out]byte[] output,int size,out int bytes,IntPtr over);
 [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlInit_v2();
 [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlShutdown();
 [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr gpu);
 [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetTemperature(IntPtr gpu,uint sensor,out uint temp);
 GpuEngines engines;
 readonly string drive=Path.GetPathRoot(Environment.SystemDirectory).TrimEnd('\\');
 long lastIdle,lastTotal;
 IntPtr query,counter,gpu;
 bool started,nvReady,disposed;
 int tick;
 double? diskTemp;
 public void Dispose(){
  lock(this){
   disposed=true;engines?.Dispose();
   if(query!=IntPtr.Zero)PdhCloseQuery(query);
   if(nvReady)try{nvmlShutdown();}catch{}
   query=counter=gpu=IntPtr.Zero;started=nvReady=false;
  }
 }
 void Init(){
  started=true;
  try{
   if(PdhOpenQueryW(IntPtr.Zero,IntPtr.Zero,out query)==0)
    PdhAddEnglishCounterW(query,@"\LogicalDisk("+drive+@")\% Idle Time",IntPtr.Zero,out counter);
  }catch{}
  try{
   nvReady=nvmlInit_v2()==0;
   if(nvReady&&nvmlDeviceGetHandleByIndex_v2(0,out gpu)!=0)gpu=IntPtr.Zero;
  }catch{}
  try{engines=new GpuEngines(gpu);}catch{}
 }
 double? DiskTemperature(){
  using var volume=CreateFileW(@"\\.\"+drive,0,3,IntPtr.Zero,3,0,IntPtr.Zero);
  byte[] data=new byte[2048];
  if(volume.IsInvalid||!DeviceIoControl(volume,0x560000,null,0,data,data.Length,out int size,IntPtr.Zero)||size<12||BitConverter.ToUInt32(data,0)!=1)return null;
  using var disk=CreateFileW(@"\\.\PhysicalDrive"+BitConverter.ToUInt32(data,8),0,3,IntPtr.Zero,3,0,IntPtr.Zero);
  var req=new byte[12];req[0]=52;
  if(disk.IsInvalid||!DeviceIoControl(disk,0x2d1400,req,req.Length,data,data.Length,out size,IntPtr.Zero)||size<28||BitConverter.ToUInt16(data,12)==0)return null;
  int result=BitConverter.ToInt16(data,26);
  return result>0&&result<140?result:(double?)null;
 }
 static void Record(double?[] a,string id,string name,double value){
  if(double.IsNaN(value)||value<=0||value>150)return;
  string text=(id+" "+name).ToLowerInvariant();
  int index=text.Contains("cpu")||text.Contains("tctl")||text.Contains("tdie")?4:
   text.Contains("gpu")?5:text.Contains("dimm")||text.Contains("/ram/")||text.Contains("ddr")?6:-1;
  if(index<0||text.Contains("junction")||text.Contains("vrm")||text.Contains("hot spot"))return;
  a[index]=Math.Max(a[index]??0,value);
 }
 // Only use explicitly identified sensors. ACPI thermal zones do not identify a CPU or DIMM.
 internal static double?[] Additional(){
  var values=new double?[8];
  foreach(string scope in new[]{@"root\LibreHardwareMonitor",@"root\OpenHardwareMonitor"}){
   try{
    using var search=new ManagementObjectSearcher(scope,"SELECT Identifier,Name,Value FROM Sensor WHERE SensorType='Temperature'");
    search.Options.Timeout=TimeSpan.FromSeconds(2);
    using var sensors=search.Get();
    foreach(ManagementObject row in sensors)using(row)Record(values,(string)row["Identifier"],(string)row["Name"],Convert.ToDouble(row["Value"]));
   }catch{}
  }
  try{
   using var key=Registry.CurrentUser.OpenSubKey(@"Software\HWiNFO64\VSB");
   if(key!=null)foreach(string label in key.GetValueNames().Where(n=>n.StartsWith("Label"))){
    string id=label.Substring(5);var raw=key.GetValue("Value"+id) as string;
    if(raw==null||!raw.Contains("°C"))continue;
    if(double.TryParse(raw.Replace("°C","").Trim().Replace(',','.'),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double v))
     Record(values,"",key.GetValue(label) as string??"",v);
   }
  }catch{}
  return values;
 }
 public double?[] Sample(){
  lock(this){
   if(disposed)return new double?[8];
   if(!started)Init();
   var data=new double?[8];
   if(GetSystemTimes(out long idle,out long k,out long u)){
    long dt=k+u-lastTotal;
    if(lastTotal>0&&dt>0)data[0]=Math.Min(100,Math.Max(0,100-100.0*(idle-lastIdle)/dt));
    lastTotal=k+u;lastIdle=idle;
   }
   var mem=new byte[64];mem[0]=64;
   if(GlobalMemoryStatusEx(mem))data[2]=BitConverter.ToUInt32(mem,4);
   try{
    var buf=new byte[16];
    if(counter!=IntPtr.Zero&&PdhCollectQueryData(query)==0&&PdhGetFormattedCounterValue(counter,512,IntPtr.Zero,buf)==0&&BitConverter.ToUInt32(buf,0)<=1)
     data[3]=Math.Min(100,Math.Max(0,100-BitConverter.ToDouble(buf,8)));
   }catch{}
   try{
    if(gpu!=IntPtr.Zero){
     if(nvmlDeviceGetTemperature(gpu,0,out uint t)==0)data[5]=t;
    }
   }catch{}
   try{data[1]=engines?.Read();}catch{}
   if(tick++%5==0)try{diskTemp=DiskTemperature();}catch{diskTemp=null;}
   data[7]=diskTemp;
   return data;
  }
 }
}
internal partial class Main {
 readonly DispatcherTimer monitorTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
 readonly List<double?[]> history=new();
 readonly List<long> sampleTimes=new();
 Counters counters;
 double?[] extras=new double?[8];
 bool temps,reading;
 int extraTick;
 Task<double?[]> pendingSensors;
 Canvas graph;
 internal void StopDashboard(){
  monitorTimer.Stop();monitorTimer.Tick-=SampleTick;
  var old=counters;counters=null;graph=null;history.Clear();sampleTimes.Clear();extraTick=0;extras=new double?[8];pendingSensors=null;
  if(old!=null)Task.Run(old.Dispose);
 }
 async void SampleTick(object sender,EventArgs e){
  if(reading||!home||WindowState==WindowState.Minimized||counters==null)return;
  reading=true;var instance=counters;
  try{
   if(pendingSensors!=null&&pendingSensors.IsCompleted){
    extras=pendingSensors.Status==TaskStatus.RanToCompletion?pendingSensors.Result:new double?[8];pendingSensors=null;
   }
   if(pendingSensors==null&&extraTick++%5==0){pendingSensors=Task.Run(Counters.Additional);}
   var sample=await Task.Run(instance.Sample);
   if(instance!=counters||!home)return;
   for(int i=0;i<8;i++)if(!sample[i].HasValue)sample[i]=extras[i];
   long now=System.Diagnostics.Stopwatch.GetTimestamp();
   history.Add(sample);sampleTimes.Add(now);
   while(now-sampleTimes[0]>60L*System.Diagnostics.Stopwatch.Frequency){history.RemoveAt(0);sampleTimes.RemoveAt(0);}
   Plot();
  }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);}finally{reading=false;}
 }
 void MonitorPanel(){
  graph=Glass(screen,829,181,515,267);
  Icon(graph,"\uE9D9",17,10,40,44,23,accent);
  Txt(graph,"Мониторинг",63,10,200,43,21,ink,true);
  Btn(graph,"Нагрузка",302,13,105,36,()=>{temps=false;Draw();},!temps,null,14);
  Btn(graph,"°C",417,13,76,36,()=>{temps=true;Draw();},temps,null,15);
  graph=Area(graph,0,0,515,267);
  Plot();
  if(counters==null&&Application.Current!=null){
   counters=new Counters();
   monitorTimer.Tick+=SampleTick;
   monitorTimer.Start();Dispatcher.BeginInvoke(new Action(()=>SampleTick(null,EventArgs.Empty)));
  }
 }
 internal static string FormatLoad(int index,double? value){
  if(!value.HasValue)return "—";
  if(index==1&&value>0&&value<0.1)return "<0,1%";
  return value.Value.ToString(index==1?"0.#":"0")+"%";
 }
 void Plot(){
  var p=graph;if(p==null)return;
  p.Children.Clear();
  double seconds=sampleTimes.Count<2?0:(sampleTimes.Last()-sampleTimes[0])/(double)System.Diagnostics.Stopwatch.Frequency;
  Txt(p,"Компонент",23,54,95,21,13,muted);
  Txt(p,seconds<0.5?"Динамика":"Динамика за "+Math.Round(seconds)+" с",121,54,177,21,13,muted);
  Txt(p,"Загрузка",309,54,88,21,13,muted,false,true);
  Txt(p,"Темп.",410,54,85,21,13,muted,false,true);
  var colors=light?new[]{"#7448BA","#167477","#AB5016","#B52A67"}:new[]{"#D5B3FF","#78E4D8","#FFC08E","#FF96C4"};
  var current=history.LastOrDefault()??new double?[8];
  for(int i=0;i<4;i++){
   double y=78+i*40;string color=colors[i];
   Box(p,24,y+15,8,8,4,color);
   Txt(p,new[]{"CPU","GPU","RAM","Диск"}[i],43,y,66,38,16,ink,true);
   Txt(p,FormatLoad(i,current[i]),310,y,88,38,16,temps?sub:color,true,true);
   Txt(p,current[i+4]?.ToString("0") is string deg?deg+" °C":"—",406,y,90,38,16,temps?color:sub,true,true);
   Box(p,108,y+32,188,1,0,hair);
   int index=i+(temps?4:0);Polyline line=null;
   for(int j=0;j<history.Count;j++){
    if(!(history[j][index] is double v)||double.IsNaN(v)){line=null;continue;}
    if(j>0&&sampleTimes[j]-sampleTimes[j-1]>3L*System.Diagnostics.Stopwatch.Frequency)line=null;
    if(line==null)line=At(p,new Polyline{Stroke=B(color),StrokeThickness=1.9,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round},108,y,190,39);
    double x=187-(sampleTimes.Last()-sampleTimes[j])*187.0/System.Diagnostics.Stopwatch.Frequency/Math.Max(5,seconds);
    double height=32-Math.Max(0,Math.Min(1,v/(temps?120:100)))*27;
    line.Points.Add(new Point(x,height));
    if(j==history.Count-1)Box(p,105+x,y+height-3,6,6,3,color);
   }
  }
  Txt(p,"—   Нет данных от датчика или счётчика Windows",24,236,472,24,13,muted);
 }
}
}
