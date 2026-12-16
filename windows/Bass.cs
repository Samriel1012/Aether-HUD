using System;
using System.Runtime.InteropServices;
using System.Threading;

[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices {
 void Skip();
 void Default(int flow,int role,out Device device);
}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device {
 void Activate(ref Guid id,int context,IntPtr options,out Client client);
 void Store();
 void Id([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Client {
 void Init(int mode,uint flags,long duration,long period,IntPtr format,IntPtr session);
 void Size(); void Latency(); void Padding(); void Supported();
 void Mix(out IntPtr format);
 void Period();
 void Start(); void Stop(); void Reset(); void Handle();
 void Service(ref Guid id,out Capture capture);
}
[ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Capture {
 void Buffer(out IntPtr data,out int frames,out int flags,IntPtr pos,IntPtr time);
 void Release(int frames);
 void Next(out int count);
}
class BeatBuffer {
 struct Peak {public long Item1;public float Item2;} readonly System.Collections.Generic.Queue<Peak> q=new System.Collections.Generic.Queue<Peak>(64);
 public float Read(long now,float value,int delay){
  if(value>0)q.Enqueue(new Peak{Item1=now,Item2=value});
  float v=0;
  while(q.Count>0 && q.Peek().Item1<=now-delay)v=Math.Max(v,q.Dequeue().Item2);
  return v;
 }
}
class Bass {
 public volatile int delay;
 public volatile string output;
 public static int Auto(string key){
  try{
   using(var k=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\"+key+@"\Properties")){
    string bus=Convert.ToString(k.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},24")).ToUpperInvariant();
    if(bus.StartsWith("BTHHF"))return 40;
    if(bus.StartsWith("BTH"))return 140;
   }
  }catch{}
  return 0;
 }
 static string PathFor(string key){return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sync-"+key+".txt");}
 static int Load(string key){
  int n;
  try{if(int.TryParse(System.IO.File.ReadAllText(PathFor(key)),out n)&&n>=0&&n<=500)return n;}catch{}
  return Auto(key);
 }
 public void Choose(string key,int n){
  if(key==null||key!=output)return;
  try{System.IO.File.WriteAllText(PathFor(key),n.ToString());}catch{}
  delay=n<0?Auto(key):n;
 }
 public volatile bool idle,closed;
 public volatile float level;
 public volatile string state="Paused";
 public volatile float mid,high; public float mids,highs; double upper,lower; double dc,low,low2,low3,peak=.03;
 public float Measure(float[] samples,int frames,int channels,int rate){
  double hp=1-Math.Exp(-2*Math.PI*32/rate),lp=1-Math.Exp(-2*Math.PI*155/rate),power=0,mp=0,tp=0,cut=1-Math.Exp(-2*Math.PI*2300/rate);
  for(int i=0;i<frames;i++){
   double x=samples[i*channels];
   if(channels>1)x=(x+samples[i*channels+1])*.5;
   dc+=hp*(x-dc);low+=lp*(x-dc-low);low2+=lp*(low-low2);low3+=lp*(low2-low3);
   lower+=lp*(x-lower);upper+=cut*(x-upper);mp+=(upper-lower)*(upper-lower);tp+=(x-upper)*(x-upper);power+=low3*low3;
  }
  mids=(float)Math.Min(1,Math.Sqrt(mp/frames)*8);highs=(float)Math.Min(1,Math.Sqrt(tp/frames)*16);double rms=Math.Sqrt(power/frames);
  peak=Math.Max(.018,Math.Max(rms,peak*Math.Exp(-frames/(rate*1.6))));
  return (float)Math.Max(0,(rms-.001)/peak);
 }
 public void Begin(){new Thread(Run){IsBackground=true}.Start();}
 void Run(){
  while(!closed){
   if(!idle){state="Paused";Thread.Sleep(80);continue;}
   try{Listen();}catch(Exception ex){state="Unavailable "+ex.HResult.ToString("X");Thread.Sleep(1500);}
  }
 }
 static void Drop(object o){if(o!=null)Marshal.ReleaseComObject(o);}
 void Listen(){
  Devices devices=null;Device device=null;Client client=null;Capture cap=null;IntPtr fmt=IntPtr.Zero;
  try{
   devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
   devices.Default(0,1,out device);
   string name;device.Id(out name);
   Guid id=typeof(Client).GUID;device.Activate(ref id,23,IntPtr.Zero,out client);
   client.Mix(out fmt);
   int rate=Marshal.ReadInt32(fmt,4),channels=Marshal.ReadInt16(fmt,2),tag=Marshal.ReadInt16(fmt);
   if(tag==-2)tag=Marshal.ReadInt32(fmt,24);
   if(tag!=3||Marshal.ReadInt16(fmt,14)!=32)throw new NotSupportedException();
   client.Init(0,0x20000,1000000,0,fmt,IntPtr.Zero);
   id=typeof(Capture).GUID;client.Service(ref id,out cap);
      string key=Guid.Parse(name.Substring(name.LastIndexOf('{'))).ToString("B");
   delay=Load(key);output=key;
   var buffer=new BeatBuffer();var mb=new BeatBuffer();var hb=new BeatBuffer();lower=upper=0;var clock=System.Diagnostics.Stopwatch.StartNew();
   client.Start();state="Listening";
   float[] samples=new float[rate*channels/10+channels];
   dc=low=low2=low3=0;peak=.03;
   int ticks=0;
   while(idle&&!closed){
    float target=0,m=0,h=0;int count;
    cap.Next(out count);
    while(count>0 && idle){
     IntPtr ptr;int frames,flags;
     cap.Buffer(out ptr,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
     try{
      if(frames>0 && (flags&2)==0){
       if(samples.Length<frames*channels)samples=new float[frames*channels];
       Marshal.Copy(ptr,samples,0,frames*channels);
       target=Math.Max(target,Measure(samples,frames,channels,rate));m=Math.Max(m,mids);h=Math.Max(h,highs);
      }
     }finally{cap.Release(frames);}
     cap.Next(out count);
    }
    long now=clock.ElapsedMilliseconds;level=Math.Max(buffer.Read(now,target,delay),level*.91f);mid=Math.Max(mb.Read(now,m,delay),mid*.88f);high=Math.Max(hb.Read(now,h,delay),high*.85f);
    if(++ticks%40==0){
     Device current;devices.Default(0,1,out current);
     try{string next;current.Id(out next);if(next!=name)break;}finally{Drop(current);}
    }
    Thread.Sleep(10);
   }
   client.Stop();
  }finally{
   output=null;mid=high=level=0;Drop(cap);Drop(client);Drop(device);Drop(devices);
   if(fmt!=IntPtr.Zero)Marshal.FreeCoTaskMem(fmt);
  }
 }
}



