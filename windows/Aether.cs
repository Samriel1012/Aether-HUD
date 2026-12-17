using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Linq;
using System.Runtime.InteropServices;
partial class Hud:Form {
 static string CodexConnectionStatus(){
  bool running;
  using(var process=FindClient())running=process!=null;
  bool logs=false;
  try{
   string directory=SessionRoot();
   logs=Directory.Exists(directory)&&Directory.EnumerateFiles(directory,"rollout*.jsonl",SearchOption.AllDirectories).Any();
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return "Codex process in this Windows session: "+(running?"detected":"not detected")+"\n"+
         "Codex session logs for this account: "+(logs?"found":"not found")+"\n\n"+
         "Run Aether and Codex from the same Windows account. Start a prompt in Codex to generate a session log.";
 }
 static string SessionRoot(){
  string home=Environment.GetEnvironmentVariable("CODEX_HOME");
  if(string.IsNullOrWhiteSpace(home))home=Environment.GetEnvironmentVariable("CODEX_HOME",EnvironmentVariableTarget.User);
  if(string.IsNullOrWhiteSpace(home))
   home=Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE") ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
  return Path.Combine(home,"sessions");
 }
 string root=SessionRoot(),file="",status="IDLE";
 readonly DateTime launched=DateTime.UtcNow; long offset; DateTime scan,changed; NotifyIcon icon=new NotifyIcon();



 protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x80000|0x20|0x8000000|0x80;return p;}}
 protected override bool ShowWithoutActivation{get{return true;}}
 volatile int commandSequence;
 string pending="IDLE"; bool reading; void Set(string s){pending=s;changed=DateTime.UtcNow;}
 static readonly Regex timestamp=new Regex("\"timestamp\"\\s*:\\s*\"([^\"]+)\"");
 static DateTime Stamp(string line){
  DateTimeOffset when;
  return DateTimeOffset.TryParse(timestamp.Match(line).Groups[1].Value,out when)?when.UtcDateTime:DateTime.MinValue;
 }
 readonly System.Collections.Generic.Dictionary<string,Tuple<long,DateTime,DateTime>> recentLogs=new System.Collections.Generic.Dictionary<string,Tuple<long,DateTime,DateTime>>();
 void FindSession(){
  if(!Directory.Exists(root))return;
  DateTime best=DateTime.MinValue;string winner=null;
  foreach(var f in new DirectoryInfo(root).EnumerateFiles("rollout*.jsonl",SearchOption.AllDirectories)){
   try{
    Tuple<long,DateTime,DateTime> old;
    long len=f.Length;
    if(len==0)continue;
    if(!recentLogs.TryGetValue(f.FullName,out old)||old.Item1!=len||old.Item2!=f.LastWriteTimeUtc){
     var when=f.LastWriteTimeUtc;
     using(var s=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
      s.Position=Math.Max(0,len-8192);
      using(var reader=new StreamReader(s)){
       var lines=reader.ReadToEnd().Split('\n');
       for(int j=lines.Length-2;j>=0;j--){
        var dt=Stamp(lines[j]);if(dt!=DateTime.MinValue){when=dt;break;}
       }
      }
     }
     old=Tuple.Create(len,f.LastWriteTimeUtc,when);recentLogs[f.FullName]=old;
    }
    if(old.Item3>best||(old.Item3==best&&file==f.FullName)){best=old.Item3;winner=f.FullName;}
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  if(winner!=file){file=winner??"";offset=0;remaining=-1;Set("IDLE");}
 }
 void Read(){
  if(DateTime.UtcNow>=scan){
   scan=DateTime.UtcNow.AddSeconds(2);
   FindSession();
  }
  if(file=="")return;
  using(var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   long end=fs.Length;
   if(end<offset){offset=0;remaining=-1;Set("IDLE");}
   if(end==offset)return;
   long start=Math.Max(offset,end-524288);
   fs.Position=start;
   var bytes=new byte[(int)(end-start)];
   int n=0,k;
   while(n<bytes.Length && (k=fs.Read(bytes,n,bytes.Length-n))>0)n+=k;
   int finish=Array.LastIndexOf(bytes,(byte)10,n-1);
   if(finish<0)return;
   var lines=System.Text.Encoding.UTF8.GetString(bytes,0,finish+1).Split('\n');
   for(int i=start>offset?1:0;i<lines.Length;i++){
    var l=lines[i].TrimEnd('\r');
    if(!l.EndsWith("}"))continue;
    var m=Regex.Match(l,"\"payload\"\\s*:\\s*\\{\\s*\"type\"\\s*:\\s*\"([a-z_]+)\"");
    string next=null;
    switch(m.Groups[1].Value){
     case "token_count":remaining=ContextLeft(l);continue;
     case "task_started":case "reasoning":next="ACTIVE";break;
     case "task_complete":next="DONE";break;
     case "turn_aborted":next="IDLE";break;
     case "error":next="ERROR";break;
     case "function_call":case "custom_tool_call":
      next=l.Contains("request_user_input")?"INPUT":Regex.IsMatch(l,@"apply_patch|Set-Content|WriteAllText|Out-File|write_file|cat >")?"CODING":l.Contains("exec_command")?"RUNNING":"WORKING";break;
     case "function_call_output":case "custom_tool_call_output":
      next=Regex.IsMatch(l,@"exit_code\\?"":\s*[1-9]|Exit code: [1-9]")?"ERROR":"ACTIVE";break;
    }
    if(next==null)continue;
    DateTime at=Stamp(l);
    if(at<launched&&(next=="DONE"||next=="ERROR"||at<DateTime.UtcNow.AddMinutes(-3)))next="IDLE";
    if(next=="RUNNING"&&at>=launched)commandSequence++;
    Set(next);if(at!=DateTime.MinValue)changed=at;
   }
   offset=start+finish+1;
  }
 }

 Bass bass=new Bass();
 float pulse;
 bool reactToBass=true;
 void SyncAudio(){bass.idle=!DemoPlaying && !suspended && reactToBass && (status=="IDLE"||(seenClient&&!focused));}
 Hud(){
 FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;
 LoadHudSize();ClientSize=HudSize;StartPosition=FormStartPosition.Manual;
 Location=new Point(Screen.PrimaryScreen.WorkingArea.Right-Width-6,55);
 using(var resource=typeof(Hud).Assembly.GetManifestResourceStream("AetherAppIcon"))
  Icon=resource==null?SystemIcons.Information:new Icon(resource);
 icon.Icon=Icon;icon.ContextMenu=new ContextMenu();
 LoadPrefs();LoadExperience();LoadFx();LoadPosition();LoadPeekPosition();LoadStateColors();LoadIdleSpeed();LoadActivity();
 icon.ContextMenu.MenuItems.Add("Settings...",delegate{OpenSettings();}).DefaultItem=true;
 icon.ContextMenu.MenuItems.Add("Recent activity...",delegate{OpenActivity();});
 icon.DoubleClick+=delegate{OpenSettings();};
 Shown+=delegate{if(profiling)return;bass.Begin();LoadAudio();Cue("Startup");};
 icon.ContextMenu.MenuItems.Add("-");
 restartItem=icon.ContextMenu.MenuItems.Add("Restart HUD",delegate{restartRequested=true;Close();});
 icon.ContextMenu.MenuItems.Add("Exit Aether",delegate{Close();});icon.Visible=true;
 FormClosed+=delegate{bass.closed=true;bass.idle=false;icon.Dispose();};
 var poll=new Timer{Interval=400};poll.Tick+=async delegate{if(reading)return;reading=true;await System.Threading.Tasks.Task.Run(delegate{
 try{Read();}catch{Set("OFFLINE");}
 var age=(DateTime.UtcNow-changed).TotalSeconds;
 if(age>(pending=="DONE"||pending=="ERROR"?4:180))pending="IDLE";});reading=false;if(IsDisposed||Disposing||bass.closed)return;if(leaving)return;liveStatus=pending;RecordActivity(liveStatus);if(!DemoPlaying)ShowStatus(liveStatus);
 SyncAudio();string tip=(DemoPlaying?"Aether | Demo ":"Aether | Codex ")+status+(bass.idle?" | Bass "+bass.state:"");if(icon.Text!=tip)icon.Text=tip;
 };if(!profiling)poll.Start();
 var anim=new FrameTimer(this);
 double nextFrame=0,framePeriod=0,nextBackingFrame=0;
 anim.Tick=delegate{
  double now=motion.Elapsed.TotalSeconds;
  frameSeconds=Math.Max(.001,Math.Min(.1,now-lastFrame));lastFrame=now;
  if(!leaving){UpdateDemo();UpdateAwayVisibility(now);}
  if(suspended||awayHidden){
   nextFrame=nextBackingFrame=0;
   if(leaving){finishClose=true;Close();}
   else anim.Schedule(100);
   return;
  }
  if(leaving){
   float u=(float)((motion.Elapsed.TotalSeconds-exitStart)/ExitDuration);
   if(u>=1){finishClose=true;Close();return;}
   fade=Math.Max(0,u);fade=fade*fade*(3-2*fade);
  }else Stats();
  bool moving=leaving||(awaySlide>0&&awaySlide<1)||motion.Elapsed.TotalSeconds-began<.62||Math.Abs(scale-zoomTarget)>.002||motion.Elapsed.TotalSeconds<1.9;
  bool musicActive=bass.idle && (bass.level>.02f||pulse>.02f||bass.high>.04f||bass.mid>.04f);
  PowerMode();
  double period=Docked&&!moving?.1:AnimationPeriod(acPower,moving||scale>.60f||musicActive,status=="IDLE");

  if(period!=framePeriod||nextFrame==0)nextFrame=now;
  framePeriod=period;
  nextFrame+=period;
  if(nextFrame<=now)nextFrame=now+period;
  pulse=bass.idle?Math.Max(bass.level,pulse*(float)Math.Exp(-frameSeconds*17)):0;
  // WPF animates the 3D scene separately. The flat interface can update at 30 Hz.
  if(orbital==null||moving||status!=palette||now+.00075>=nextBackingFrame){
   Render();
   const double backingPeriod=1.0/30;
   if(moving||nextBackingFrame==0)nextBackingFrame=now;
   nextBackingFrame+=backingPeriod;
   if(nextBackingFrame<=now)nextBackingFrame=now+backingPeriod;
  }
  if(orbital!=null){
   orbital.Draw(this);
   if(!orbital.IsVisible)orbital.Show();
  }
  double interval=Math.Max(1,(nextFrame-motion.Elapsed.TotalSeconds)*1000);
  anim.Schedule(interval);
 };if(!profiling)Shown+=delegate{anim.Schedule(15);};FormClosed+=delegate{if(peekTab!=null)peekTab.Dispose();Drop3D();anim.Dispose();poll.Dispose();if(panel!=null)panel.Close();if(activityPanel!=null)activityPanel.Close();};
 }
 // A one-shot Windows timer posts a frame to the UI thread. The next frame is
 // scheduled only after this one completes, so slow rendering cannot queue work.
 sealed class FrameTimer:IDisposable{
  readonly Hud owner;
  readonly System.Threading.Timer timer;
  readonly System.Threading.AutoResetEvent signal;
  readonly System.Threading.RegisteredWaitHandle waiter;
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
  static extern IntPtr CreateWaitableTimerEx(IntPtr attributes,string name,uint flags,uint access);
  [DllImport("kernel32.dll")]
  static extern bool SetWaitableTimer(IntPtr handle,ref long due,int period,IntPtr callback,IntPtr context,bool resume);
  bool disposed;
  public Action Tick;
  public FrameTimer(Hud owner){
   this.owner=owner;
   timer=new System.Threading.Timer(Post,null,System.Threading.Timeout.Infinite,System.Threading.Timeout.Infinite);
   var handle=CreateWaitableTimerEx(IntPtr.Zero,null,2,0x100002);
   if(handle!=IntPtr.Zero){
    signal=new System.Threading.AutoResetEvent(false);
    signal.SafeWaitHandle=new Microsoft.Win32.SafeHandles.SafeWaitHandle(handle,true);
    waiter=System.Threading.ThreadPool.RegisterWaitForSingleObject(signal,delegate(object state,bool timedOut){Post(state);},null,System.Threading.Timeout.Infinite,false);
   }
  }
  void Post(object state){
   try{
    owner.BeginInvoke(new Action(delegate{if(!disposed)Tick();}));
   }catch(InvalidOperationException){}
  }
  public void Schedule(double delay){
   if(disposed)return;
   long due=-(long)(delay*10000);
   if(signal==null||!SetWaitableTimer(signal.SafeWaitHandle.DangerousGetHandle(),ref due,0,IntPtr.Zero,IntPtr.Zero,false))
    timer.Change((int)Math.Ceiling(delay),System.Threading.Timeout.Infinite);
  }
  public void Dispose(){
   disposed=true;timer.Dispose();
   if(waiter!=null)waiter.Unregister(null);
   if(signal!=null)signal.Dispose();
  }
 }
 static double AnimationPeriod(bool ac,bool animated,bool idle){
  return animated?1.0/(ac?60:30):idle?.075:.040;
 }
 double frameSeconds=.016,lastFrame;float scale=1;
 bool peek;

 [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dst,ref Point pos,ref Size size,IntPtr src,ref Point zero,int key,ref int blend,int flags);
 [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
 [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
 static readonly int session=System.Diagnostics.Process.GetCurrentProcess().SessionId;
 bool seenClient;
 int absent;
 void CheckPresence(bool present){
  if(present||DemoPlaying){if(present)seenClient=true;absent=0;}
  else if(seenClient && ++absent>=3)Close();
 }
 void StartMonitor(){
  var check=new Timer{Interval=700};
  bool busy=false;
  check.Tick+=async delegate{
   if(busy)return;
   busy=true;
   try{
    bool present=await System.Threading.Tasks.Task.Run(()=>ClientPresent());
    if(!IsDisposed&&!Disposing)CheckPresence(present);
   }finally{busy=false;}
  };
  FormClosed+=delegate{check.Dispose();};
  seenClient=ClientPresent();Shown+=delegate{TrackFocus();};var focusTimer=new Timer{Interval=100};focusTimer.Tick+=delegate{if(!leaving)TrackFocus();};focusTimer.Start();FormClosed+=delegate{focusTimer.Dispose();if(!busy && client!=null)client.Dispose();};
  check.Start();
 }
 double zoomVelocity;
 float zoomTarget=1;
 void EaseZoom(float target){
  if(scale==target && zoomVelocity==0){zoomTarget=target;return;}
  // The idle timer may have slept before the cursor entered the HUD.
  double dt=target==zoomTarget?frameSeconds:Math.Min(frameSeconds,1.0/60);
  zoomTarget=target;
  const double rate=18;
  double delta=scale-target,decay=Math.Exp(-rate*dt),v=zoomVelocity+rate*delta;
  scale=(float)(target+(delta+v*dt)*decay);
  zoomVelocity=(zoomVelocity-rate*v*dt)*decay;
  if(Math.Abs(target-scale)<.001 && Math.Abs(zoomVelocity)<.02){scale=target;zoomVelocity=0;}
 }
 void CheckZoom(){
  double saved=frameSeconds;
  try{
   foreach(double step in new[]{.016,.033,.075}){
    scale=zoomTarget=.4f;zoomVelocity=0;frameSeconds=step;
    EaseZoom(1);
    if(scale<=.4f||scale>.43f)throw new Exception("Hover first frame");
    for(int i=0;i<32;i++){
     EaseZoom(i%4<2?.4f:1);
     if(scale<.4f||scale>1)throw new Exception("Zoom range");
    }
    for(int i=0;i<50;i++)EaseZoom(.4f);
    if(scale!=.4f||zoomVelocity!=0)throw new Exception("Zoom settling");
   }
   Console.WriteLine("Zoom timing and reversal PASS");
  }finally{frameSeconds=saved;scale=zoomTarget=1;zoomVelocity=0;}
 }
 bool sleeping;
 double quietSince=double.NaN;
 void Zoom(Point mouse){
  UpdateHover(mouse);
  UpdateZoom(motion.Elapsed.TotalSeconds,false);
 }
 bool CompactMode{get{return shrink&&!focused&&!settingsPreview&&!DemoPlaying&&!awayPeek;}}
 void UpdateHover(Point mouse){
  mouse=new Point((int)(mouse.X/PixelScale),(int)(mouse.Y/PixelScale)); float dx=mouse.X-CenterX(.4f),dy=mouse.Y-CenterY(.4f);
  bool compact=CompactMode;
  bool onCompact=dx*dx+dy*dy<37*37;
  bool onExpanded=peek&&new Rectangle(10,9,174,193).Contains(mouse);
  peek=hover&&compact&&(onCompact||onExpanded);
  over=peek || ((!compact) && new Rectangle(24,20,144,180).Contains(mouse));
 }
 void UpdateZoom(double now,bool dock){
  bool quiet=idleSleep&&status=="IDLE"&&!over&&!settingsPreview&&!DemoPlaying&&!awayPeek&&
   !(bass.idle&&(bass.level>.02f||bass.mid>.04f||bass.high>.04f));
  if(!quiet)quietSince=double.NaN;
  else if(double.IsNaN(quietSince))quietSince=now;
  sleeping=quiet&&now-quietSince>=14;
  float target=CompactMode?.4f:sleeping?.58f:1f;
  if((intro&&now<1.85)||peek||settingsPreview||DemoPlaying)target=1;
  if(dock)target=Math.Min(.4f,dockSlot.Width/(200*PixelScale));
  EaseZoom(target);

 }
 Bitmap Frame(float factor=3){
  var b=new Bitmap((int)(192*factor),(int)(208*factor),System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(b)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   g.ScaleTransform(factor,factor);g.TranslateTransform(CenterX(scale),CenterY(scale));
   g.ScaleTransform(scale,scale);
   DrawHud(g);
  }
  return b;
 }
 double angle,lastTime;
 [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,int[] header,uint usage,out IntPtr data,IntPtr section,uint offset);
 IntPtr dc,dib,original;
 Bitmap surface;
 Graphics canvas;
 void ReleaseSurface(){
  if(surface==null)return;
  canvas.Dispose();surface.Dispose();surface=null;
  SelectObject(dc,original);DeleteObject(dib);DeleteDC(dc);
 }
 protected override void Dispose(bool disposing){
  if(disposing && surface!=null){
   foreach(var cache in colors.Values)cache.Dispose();colors.Clear();if(back!=null)back.Dispose();if(flatBack!=null)flatBack.Dispose();if(tile!=null)tile.Dispose();ReleaseSurface();

  }
  base.Dispose(disposing);
 }
 bool leaving,finishClose;
 double exitStart,completedAt;
 const double ExitDuration=.85;
 float fade;
 // One reversible timeline. Closing during startup retracts only what has opened.
 double Deployment(double now){
  double opened=intro?Math.Min(1,(leaving?Math.Min(now,exitStart):now)/1.7):1;
  return opened*(leaving?Math.Max(0,1-(Math.Max(0,now-exitStart)/ExitDuration)):1);
 }
 static double Stage(double phase,double start,double end){
  double u=Math.Min(1,Math.Max(0,(phase-start)/(end-start)));
  return u*u*(3-2*u);
 }
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(!finishClose && e.CloseReason==CloseReason.UserClosing){
   e.Cancel=true;
   if(!leaving){
    leaving=true;Cue("Shutdown");
    exitStart=motion.Elapsed.TotalSeconds;
    if(status=="DONE")exitStart=Math.Max(exitStart,completedAt+2.4);
    if(panel!=null)panel.Close();
    bass.idle=false;
    icon.Visible=false;
   }
  }
  base.OnFormClosing(e);
 }
 // Keep the ends readable while a brighter band travels through the title.
 Brush StatusTitleBrush(RectangleF bounds,Color tint){
  float travel=(float)((motion.Elapsed.TotalSeconds%2.8)/2.8);
  float peak=.09f+.82f*travel;
  var edge=Blend(tint,Color.White,.69);
  var mid=Blend(tint,Color.White,.88);
  var brush=new LinearGradientBrush(bounds,edge,edge,LinearGradientMode.Horizontal);
  brush.InterpolationColors=new ColorBlend{
   Colors=new[]{edge,mid,Color.White,mid,edge},
   Positions=new[]{0f,peak*.72f,peak,peak+(1-peak)*.28f,1f}
  };
  return brush;
 }
 void Completed(Graphics g){
  using(var bg=new SolidBrush(Color.FromArgb(248,5,32,28)))
  using(var border=new Pen(tone,.8f))
  using(var font=new Font("Segoe UI",12,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
   Point[] box={new Point(-69,81),new Point(-61,73),new Point(69,73),new Point(69,91),new Point(61,99),new Point(-69,99)};
   g.FillPolygon(bg,box);g.DrawPolygon(border,box);
   border.Width=1.8f;
   g.DrawLines(border,new Point[]{new Point(-57,86),new Point(-53,90),new Point(-46,82)});
   var textBounds=new RectangleF(-44,73,108,25);
   using(var title=StatusTitleBrush(textBounds,tone))g.DrawString("Job completed",font,title,textBounds,fmt);
  }
 }
 int heldRemaining=-2;bool heldBase;
 string heldStatus;
 void Render(){
  // The WPF globe and glass lens animate separately from this backing surface.
  bool hold=orbital!=null && (scale==.4f||Docked) && !leaving && !over && status==palette &&
   status!="DONE" && status!="CODING" && motion.Elapsed.TotalSeconds-began>.7 &&
   motion.Elapsed.TotalSeconds>2 && pulse<.002f && bass.mid<.002f && bass.high<.002f &&
   motion.Elapsed.TotalSeconds-lastWave>.6;
  if(hold && heldBase && heldStatus==status && heldRemaining==remaining && status!="ERROR")return;
  heldRemaining=remaining;
  heldBase=hold;heldStatus=status;
  if(surface!=null && surface.Size!=HudSize)ReleaseSurface();
  if(surface==null){
   int w=HudSize.Width,h=HudSize.Height;
   dc=CreateCompatibleDC(IntPtr.Zero);
   IntPtr data;
   dib=CreateDIBSection(dc,new int[]{40,w,-h,0x200001,0,0,0,0,0,0,0},0,out data,IntPtr.Zero,0);
   if(dib==IntPtr.Zero)throw new InvalidOperationException("Display buffer unavailable");
   original=SelectObject(dc,dib);
   surface=new Bitmap(w,h,w*4,System.Drawing.Imaging.PixelFormat.Format32bppPArgb,data);
   canvas=Graphics.FromImage(surface);
   canvas.SmoothingMode=SmoothingMode.AntiAlias;
   canvas.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  }
  canvas.ResetTransform();
  canvas.Clear(Color.Transparent);
  canvas.ScaleTransform(PixelScale,PixelScale);
  canvas.TranslateTransform(CenterX(scale),CenterY(scale));
  float backdrop=orbital==null?1-fade:(float)Stage(Deployment(motion.Elapsed.TotalSeconds),.24,.79);
  float sizeNow=scale*(orbital==null?1-.94f*fade:.55f+.45f*backdrop);canvas.ScaleTransform(sizeNow,sizeNow);if(orbital==null)canvas.RotateTransform(55*fade);
  DrawHud(canvas);
  canvas.Flush();
  Point pos=Location,zero=Point.Empty;Size size=surface.Size;int blend=0x01000000|((int)(255*backdrop*AwayOpacity)<<16);
  if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref size,dc,ref zero,0,ref blend,2))System.Diagnostics.Debug.WriteLine("Frame skipped");
 }
 static void Arc(Graphics g,Color c,float r,float w,float start,float sweep){
  using(var p=new Pen(c,w))g.DrawArc(p,-r,-r,r*2,r*2,start,sweep);
 }
 static void Aura(Graphics g,Color c,float r,int alpha){
  using(var path=new GraphicsPath()){
   path.AddEllipse(-r,-r,2*r,2*r);
   using(var b=new PathGradientBrush(path)){
    b.CenterColor=Color.FromArgb(alpha,c);b.SurroundColors=new[]{Color.FromArgb(0,c)};g.FillPath(b,path);
   }
  }
 }
 // OpenAI mark from Lobe Icons, MIT, https://github.com/lobehub/lobe-icons
 static readonly GraphicsPath logo=CreateLogo();
 static GraphicsPath CreateLogo(){
 var path=new GraphicsPath(FillMode.Alternate);path.AddPolygon(new PointF[]{new PointF(9.205f,8.658f),new PointF(9.205f,6.398f),new PointF(9.2188f,6.2643f),new PointF(9.2365f,6.2041f),new PointF(9.2618f,6.1484f),new PointF(9.2947f,6.0971f),new PointF(9.3358f,6.0502f),new PointF(9.3851f,6.0079f),new PointF(9.443f,5.97f),new PointF(13.986f,3.354f),new PointF(14.2235f,3.229f),new PointF(14.4709f,3.1217f),new PointF(14.7272f,3.0316f),new PointF(14.9913f,2.9586f),new PointF(15.262f,2.9023f),new PointF(15.5382f,2.8625f),new PointF(15.8189f,2.8388f),new PointF(16.103f,2.831f),new PointF(16.3675f,2.8374f),new PointF(16.6257f,2.8564f),new PointF(16.8775f,2.8876f),new PointF(17.1227f,2.9306f),new PointF(17.3613f,2.9851f),new PointF(17.593f,3.0507f),new PointF(17.8178f,3.1269f),new PointF(18.0355f,3.2134f),new PointF(18.2459f,3.3099f),new PointF(18.4489f,3.4159f),new PointF(18.6444f,3.5311f),new PointF(18.8323f,3.655f),new PointF(19.0123f,3.7874f),new PointF(19.1844f,3.9278f),new PointF(19.3485f,4.0759f),new PointF(19.5042f,4.2313f),new PointF(19.6517f,4.3935f),new PointF(19.7906f,4.5623f),new PointF(19.9209f,4.7372f),new PointF(20.0424f,4.9178f),new PointF(20.155f,5.1039f),new PointF(20.2586f,5.2949f),new PointF(20.3529f,5.4906f),new PointF(20.4379f,5.6905f),new PointF(20.5134f,5.8942f),new PointF(20.5793f,6.1015f),new PointF(20.6355f,6.3119f),new PointF(20.6817f,6.5249f),new PointF(20.718f,6.7404f),new PointF(20.744f,6.9578f),new PointF(20.7597f,7.1768f),new PointF(20.765f,7.397f),new PointF(20.7646f,7.5262f),new PointF(20.762f,7.6619f),new PointF(20.7549f,7.8019f),new PointF(20.741f,7.944f),new PointF(16.031f,5.185f),new PointF(15.93f,5.1305f),new PointF(15.8238f,5.0915f),new PointF(15.7143f,5.0681f),new PointF(15.603f,5.0603f),new PointF(15.4917f,5.0681f),new PointF(15.3822f,5.0915f),new PointF(15.276f,5.1305f),new PointF(15.175f,5.185f),new PointF(9.205f,8.658f),new PointF(9.205f,8.658f)});
path.AddPolygon(new PointF[]{new PointF(19.814f,17.458f),new PointF(19.814f,12.06f),new PointF(19.8073f,11.9396f),new PointF(19.7872f,11.8278f),new PointF(19.7537f,11.7245f),new PointF(19.7067f,11.6292f),new PointF(19.6464f,11.5418f),new PointF(19.5727f,11.4618f),new PointF(19.4855f,11.389f),new PointF(19.385f,11.323f),new PointF(13.415f,7.85f),new PointF(15.365f,6.732f),new PointF(15.421f,6.7008f),new PointF(15.48f,6.6785f),new PointF(15.541f,6.6652f),new PointF(15.603f,6.6607f),new PointF(15.665f,6.6652f),new PointF(15.726f,6.6785f),new PointF(15.785f,6.7008f),new PointF(15.841f,6.732f),new PointF(20.384f,9.349f),new PointF(20.6243f,9.5013f),new PointF(20.8539f,9.6724f),new PointF(21.0721f,9.861f),new PointF(21.2783f,10.0657f),new PointF(21.4717f,10.2852f),new PointF(21.6519f,10.5182f),new PointF(21.818f,10.7633f),new PointF(21.9694f,11.0192f),new PointF(22.1055f,11.2847f),new PointF(22.2255f,11.5583f),new PointF(22.329f,11.8387f),new PointF(22.415f,12.1247f),new PointF(22.4832f,12.4148f),new PointF(22.5326f,12.7078f),new PointF(22.5628f,13.0023f),new PointF(22.573f,13.297f),new PointF(22.5606f,13.6341f),new PointF(22.5237f,13.9667f),new PointF(22.4631f,14.2934f),new PointF(22.3794f,14.6132f),new PointF(22.2733f,14.9247f),new PointF(22.1453f,15.2268f),new PointF(21.9963f,15.5182f),new PointF(21.8267f,15.7977f),new PointF(21.6374f,16.0642f),new PointF(21.429f,16.3163f),new PointF(21.202f,16.5529f),new PointF(20.9572f,16.7727f),new PointF(20.6953f,16.9745f),new PointF(20.4168f,17.1572f),new PointF(20.1225f,17.3194f),new PointF(19.813f,17.46f),new PointF(19.814f,17.458f)});
path.AddPolygon(new PointF[]{new PointF(7.802f,12.703f),new PointF(5.852f,11.561f),new PointF(5.7938f,11.5231f),new PointF(5.7442f,11.4808f),new PointF(5.703f,11.4339f),new PointF(5.6699f,11.3826f),new PointF(5.6446f,11.3269f),new PointF(5.6269f,11.2667f),new PointF(5.613f,11.133f),new PointF(5.613f,5.899f),new PointF(5.6187f,5.6623f),new PointF(5.6355f,5.4294f),new PointF(5.6634f,5.2006f),new PointF(5.7019f,4.9762f),new PointF(5.751f,4.7563f),new PointF(5.8104f,4.5412f),new PointF(5.8798f,4.3313f),new PointF(5.959f,4.1266f),new PointF(6.0477f,3.9274f),new PointF(6.1459f,3.7341f),new PointF(6.2531f,3.5467f),new PointF(6.3693f,3.3656f),new PointF(6.4941f,3.191f),new PointF(6.6273f,3.0232f),new PointF(6.7687f,2.8623f),new PointF(6.9181f,2.7086f),new PointF(7.0753f,2.5624f),new PointF(7.2399f,2.4239f),new PointF(7.4118f,2.2933f),new PointF(7.5908f,2.1709f),new PointF(7.7766f,2.0569f),new PointF(7.9689f,1.9516f),new PointF(8.1676f,1.8552f),new PointF(8.3725f,1.7679f),new PointF(8.5832f,1.6899f),new PointF(8.7996f,1.6216f),new PointF(9.0214f,1.5631f),new PointF(9.2485f,1.5148f),new PointF(9.4805f,1.4767f),new PointF(9.7172f,1.4493f),new PointF(9.9585f,1.4326f),new PointF(10.204f,1.427f),new PointF(10.3906f,1.4309f),new PointF(10.5754f,1.4425f),new PointF(10.7583f,1.4617f),new PointF(10.9392f,1.4883f),new PointF(11.2946f,1.5637f),new PointF(11.6406f,1.6679f),new PointF(11.9766f,1.7999f),new PointF(12.3017f,1.959f),new PointF(12.6151f,2.1443f),new PointF(12.916f,2.355f),new PointF(8.23f,5.067f),new PointF(8.1298f,5.1327f),new PointF(8.0429f,5.2054f),new PointF(7.9693f,5.2853f),new PointF(7.9091f,5.3729f),new PointF(7.8623f,5.4682f),new PointF(7.8288f,5.5717f),new PointF(7.8087f,5.6835f),new PointF(7.802f,5.804f),new PointF(7.802f,12.702f),new PointF(7.802f,12.703f)});
path.AddPolygon(new PointF[]{new PointF(12f,15.128f),new PointF(9.205f,13.558f),new PointF(9.205f,10.228f),new PointF(12f,8.658f),new PointF(14.795f,10.228f),new PointF(14.795f,13.558f),new PointF(12f,15.128f)});
path.AddPolygon(new PointF[]{new PointF(13.796f,22.358f),new PointF(13.6094f,22.3541f),new PointF(13.4246f,22.3426f),new PointF(13.2417f,22.3234f),new PointF(13.0608f,22.2968f),new PointF(12.7054f,22.2216f),new PointF(12.3594f,22.1176f),new PointF(12.0234f,21.9858f),new PointF(11.6983f,21.8269f),new PointF(11.3849f,21.6417f),new PointF(11.084f,21.431f),new PointF(15.77f,18.719f),new PointF(15.8702f,18.6533f),new PointF(15.9571f,18.5806f),new PointF(16.0307f,18.5007f),new PointF(16.0909f,18.4131f),new PointF(16.1377f,18.3178f),new PointF(16.1712f,18.2143f),new PointF(16.1913f,18.1025f),new PointF(16.198f,17.982f),new PointF(16.198f,11.084f),new PointF(18.172f,12.226f),new PointF(18.2302f,12.2639f),new PointF(18.2796f,12.3062f),new PointF(18.3207f,12.3531f),new PointF(18.3536f,12.4044f),new PointF(18.3787f,12.4601f),new PointF(18.3963f,12.5203f),new PointF(18.41f,12.654f),new PointF(18.41f,17.887f),new PointF(18.4043f,18.1237f),new PointF(18.3872f,18.3566f),new PointF(18.359f,18.5854f),new PointF(18.32f,18.8098f),new PointF(18.2704f,19.0297f),new PointF(18.2104f,19.2448f),new PointF(18.1403f,19.4547f),new PointF(18.0603f,19.6594f),new PointF(17.9707f,19.8586f),new PointF(17.8716f,20.0519f),new PointF(17.7634f,20.2393f),new PointF(17.6462f,20.4204f),new PointF(17.5203f,20.595f),new PointF(17.386f,20.7628f),new PointF(17.2435f,20.9237f),new PointF(17.093f,21.0774f),new PointF(16.9348f,21.2236f),new PointF(16.769f,21.3621f),new PointF(16.5961f,21.4927f),new PointF(16.4161f,21.6151f),new PointF(16.2293f,21.7291f),new PointF(16.036f,21.8344f),new PointF(15.8364f,21.9308f),new PointF(15.6307f,22.0181f),new PointF(15.4192f,22.0961f),new PointF(15.2021f,22.1644f),new PointF(14.9797f,22.2229f),new PointF(14.7522f,22.2712f),new PointF(14.5199f,22.3093f),new PointF(14.2829f,22.3367f),new PointF(14.0415f,22.3534f),new PointF(13.796f,22.359f),new PointF(13.796f,22.358f)});
path.AddPolygon(new PointF[]{new PointF(8.159f,17.055f),new PointF(3.615f,14.438f),new PointF(3.3749f,14.2855f),new PointF(3.1454f,14.1143f),new PointF(2.9274f,13.9256f),new PointF(2.7213f,13.7209f),new PointF(2.5279f,13.5013f),new PointF(2.3479f,13.2684f),new PointF(2.1819f,13.0233f),new PointF(2.0305f,12.7674f),new PointF(1.8945f,12.502f),new PointF(1.7744f,12.2285f),new PointF(1.671f,11.9481f),new PointF(1.5849f,11.6622f),new PointF(1.5168f,11.3721f),new PointF(1.4674f,11.0792f),new PointF(1.4372f,10.7847f),new PointF(1.427f,10.49f),new PointF(1.4387f,10.1501f),new PointF(1.4755f,9.8156f),new PointF(1.5368f,9.4875f),new PointF(1.6217f,9.167f),new PointF(1.7296f,8.8552f),new PointF(1.8595f,8.5533f),new PointF(2.0109f,8.2624f),new PointF(2.1829f,7.9836f),new PointF(2.3747f,7.7181f),new PointF(2.5857f,7.467f),new PointF(2.815f,7.2315f),new PointF(3.0619f,7.0127f),new PointF(3.3256f,6.8117f),new PointF(3.6053f,6.6296f),new PointF(3.9004f,6.4677f),new PointF(4.21f,6.327f),new PointF(4.21f,11.75f),new PointF(4.2167f,11.8705f),new PointF(4.2368f,11.9823f),new PointF(4.2703f,12.0858f),new PointF(4.3171f,12.1812f),new PointF(4.3773f,12.2689f),new PointF(4.4509f,12.3491f),new PointF(4.5378f,12.422f),new PointF(4.638f,12.488f),new PointF(10.585f,15.937f),new PointF(8.635f,17.055f),new PointF(8.579f,17.0863f),new PointF(8.52f,17.1086f),new PointF(8.459f,17.122f),new PointF(8.397f,17.1265f),new PointF(8.335f,17.122f),new PointF(8.274f,17.1086f),new PointF(8.215f,17.0863f),new PointF(8.159f,17.055f),new PointF(8.159f,17.055f)});
path.AddPolygon(new PointF[]{new PointF(7.897f,20.955f),new PointF(7.6471f,20.9491f),new PointF(7.4017f,20.9317f),new PointF(7.1609f,20.903f),new PointF(6.9249f,20.8633f),new PointF(6.6941f,20.8129f),new PointF(6.4686f,20.752f),new PointF(6.2487f,20.681f),new PointF(6.0346f,20.6002f),new PointF(5.8265f,20.5098f),new PointF(5.6246f,20.41f),new PointF(5.4293f,20.3013f),new PointF(5.2407f,20.1838f),new PointF(5.059f,20.0579f),new PointF(4.8845f,19.9238f),new PointF(4.7174f,19.7818f),new PointF(4.558f,19.6322f),new PointF(4.4064f,19.4754f),new PointF(4.263f,19.3114f),new PointF(4.1279f,19.1407f),new PointF(4.0013f,18.9636f),new PointF(3.8836f,18.7803f),new PointF(3.7749f,18.591f),new PointF(3.6754f,18.3961f),new PointF(3.5854f,18.1959f),new PointF(3.5052f,17.9907f),new PointF(3.4349f,17.7806f),new PointF(3.3748f,17.5661f),new PointF(3.3251f,17.3474f),new PointF(3.286f,17.1247f),new PointF(3.2578f,16.8984f),new PointF(3.2407f,16.6687f),new PointF(3.235f,16.436f),new PointF(3.2391f,16.2935f),new PointF(3.2499f,16.151f),new PointF(3.282f,15.866f),new PointF(7.968f,18.576f),new PointF(8.0752f,18.6308f),new PointF(8.1823f,18.6699f),new PointF(8.2894f,18.6934f),new PointF(8.3964f,18.7013f),new PointF(8.5033f,18.6934f),new PointF(8.6102f,18.6699f),new PointF(8.7171f,18.6308f),new PointF(8.824f,18.576f),new PointF(14.794f,15.128f),new PointF(14.794f,17.388f),new PointF(14.7805f,17.5217f),new PointF(14.763f,17.5819f),new PointF(14.7381f,17.6376f),new PointF(14.7054f,17.6889f),new PointF(14.6645f,17.7358f),new PointF(14.6151f,17.7781f),new PointF(14.557f,17.816f),new PointF(10.014f,20.432f),new PointF(9.7765f,20.557f),new PointF(9.5291f,20.6643f),new PointF(9.2728f,20.7544f),new PointF(9.0087f,20.8274f),new PointF(8.738f,20.8836f),new PointF(8.4618f,20.9235f),new PointF(8.1811f,20.9472f),new PointF(7.897f,20.955f),new PointF(7.897f,20.955f)});
path.AddPolygon(new PointF[]{new PointF(13.796f,23.785f),new PointF(14.0597f,23.7792f),new PointF(14.3209f,23.762f),new PointF(14.5792f,23.7336f),new PointF(14.8344f,23.6943f),new PointF(15.0863f,23.6441f),new PointF(15.3345f,23.5834f),new PointF(15.5788f,23.5124f),new PointF(15.8189f,23.4313f),new PointF(16.0546f,23.3403f),new PointF(16.2855f,23.2396f),new PointF(16.5115f,23.1295f),new PointF(16.7322f,23.0102f),new PointF(16.9473f,22.8819f),new PointF(17.1567f,22.7448f),new PointF(17.36f,22.5992f),new PointF(17.5569f,22.4452f),new PointF(17.7472f,22.2831f),new PointF(17.9306f,22.1131f),new PointF(18.1068f,21.9355f),new PointF(18.2756f,21.7504f),new PointF(18.4368f,21.5581f),new PointF(18.5899f,21.3588f),new PointF(18.7348f,21.1527f),new PointF(18.8711f,20.94f),new PointF(18.9987f,20.721f),new PointF(19.1173f,20.4959f),new PointF(19.2265f,20.2649f),new PointF(19.326f,20.0282f),new PointF(19.4158f,19.786f),new PointF(19.4953f,19.5386f),new PointF(19.5645f,19.2862f),new PointF(19.623f,19.029f),new PointF(19.8699f,18.9591f),new PointF(20.1112f,18.8789f),new PointF(20.3465f,18.7887f),new PointF(20.5759f,18.6889f),new PointF(20.7992f,18.5798f),new PointF(21.0162f,18.4617f),new PointF(21.2268f,18.335f),new PointF(21.4308f,18.1999f),new PointF(21.6281f,18.0568f),new PointF(21.8186f,17.906f),new PointF(22.1786f,17.5826f),new PointF(22.3478f,17.4107f),new PointF(22.5096f,17.2323f),new PointF(22.6639f,17.0479f),new PointF(22.8105f,16.8577f),new PointF(22.9493f,16.6622f),new PointF(23.0802f,16.4614f),new PointF(23.203f,16.2559f),new PointF(23.3175f,16.046f),new PointF(23.4237f,15.8319f),new PointF(23.5214f,15.614f),new PointF(23.6104f,15.3926f),new PointF(23.6907f,15.168f),new PointF(23.7621f,14.9406f),new PointF(23.8244f,14.7106f),new PointF(23.8774f,14.4785f),new PointF(23.9212f,14.2444f),new PointF(23.9555f,14.0089f),new PointF(23.9801f,13.772f),new PointF(23.995f,13.5343f),new PointF(24f,13.296f),new PointF(23.9917f,12.9845f),new PointF(23.9669f,12.6747f),new PointF(23.9257f,12.3672f),new PointF(23.8685f,12.0625f),new PointF(23.7954f,11.7614f),new PointF(23.7066f,11.4644f),new PointF(23.6024f,11.172f),new PointF(23.4829f,10.8849f),new PointF(23.3483f,10.6036f),new PointF(23.1989f,10.3288f),new PointF(23.0348f,10.061f),new PointF(22.8563f,9.8008f),new PointF(22.6636f,9.5488f),new PointF(22.4568f,9.3056f),new PointF(22.2362f,9.0718f),new PointF(22.002f,8.848f),new PointF(22.0819f,8.4732f),new PointF(22.1416f,8.0986f),new PointF(22.179f,7.7243f),new PointF(22.192f,7.35f),new PointF(22.184f,7.0337f),new PointF(22.1602f,6.7227f),new PointF(22.1212f,6.4174f),new PointF(22.0672f,6.118f),new PointF(21.9988f,5.8249f),new PointF(21.9164f,5.5383f),new PointF(21.8203f,5.2585f),new PointF(21.7111f,4.986f),new PointF(21.5891f,4.7209f),new PointF(21.4548f,4.4637f),new PointF(21.3086f,4.2145f),new PointF(21.151f,3.9738f),new PointF(20.9823f,3.7417f),new PointF(20.8029f,3.5187f),new PointF(20.6134f,3.3051f),new PointF(20.4141f,3.1011f),new PointF(20.2055f,2.9071f),new PointF(19.988f,2.7234f),new PointF(19.762f,2.5502f),new PointF(19.5279f,2.3879f),new PointF(19.2862f,2.2369f),new PointF(19.0373f,2.0973f),new PointF(18.7816f,1.9696f),new PointF(18.5196f,1.854f),new PointF(18.2516f,1.7508f),new PointF(17.9782f,1.6604f),new PointF(17.6997f,1.583f),new PointF(17.4165f,1.519f),new PointF(17.1291f,1.4687f),new PointF(16.838f,1.4324f),new PointF(16.5435f,1.4104f),new PointF(16.246f,1.403f),new PointF(16.0063f,1.4075f),new PointF(15.7686f,1.4212f),new PointF(15.5325f,1.4444f),new PointF(15.2978f,1.4774f),new PointF(15.064f,1.5204f),new PointF(14.831f,1.5739f),new PointF(14.5985f,1.638f),new PointF(14.366f,1.713f),new PointF(14.1535f,1.5138f),new PointF(13.9324f,1.3259f),new PointF(13.7033f,1.1497f),new PointF(13.4666f,0.9852f),new PointF(13.2228f,0.8327f),new PointF(12.9723f,0.6923f),new PointF(12.7157f,0.5643f),new PointF(12.4533f,0.4489f),new PointF(12.1857f,0.3462f),new PointF(11.9133f,0.2564f),new PointF(11.6367f,0.1797f),new PointF(11.3561f,0.1164f),new PointF(11.0722f,0.0665f),new PointF(10.7854f,0.0304f),new PointF(10.4962f,0.0082f),new PointF(10.205f,0f),new PointF(9.9413f,0.0058f),new PointF(9.6801f,0.023f),new PointF(9.4217f,0.0514f),new PointF(9.1665f,0.0908f),new PointF(8.9146f,0.141f),new PointF(8.6664f,0.2017f),new PointF(8.422f,0.2727f),new PointF(8.1819f,0.3539f),new PointF(7.9462f,0.4449f),new PointF(7.7152f,0.5456f),new PointF(7.4893f,0.6557f),new PointF(7.2686f,0.7751f),new PointF(7.0534f,0.9034f),new PointF(6.8441f,1.0405f),new PointF(6.6408f,1.1862f),new PointF(6.4439f,1.3402f),new PointF(6.2536f,1.5023f),new PointF(6.0701f,1.6723f),new PointF(5.8939f,1.85f),new PointF(5.7251f,2.0351f),new PointF(5.564f,2.2275f),new PointF(5.4109f,2.4268f),new PointF(5.266f,2.633f),new PointF(5.1296f,2.8457f),new PointF(5.0021f,3.0647f),new PointF(4.8836f,3.2899f),new PointF(4.7744f,3.5209f),new PointF(4.6748f,3.7577f),new PointF(4.5851f,3.9999f),new PointF(4.5056f,4.2473f),new PointF(4.4364f,4.4998f),new PointF(4.378f,4.757f),new PointF(4.131f,4.8269f),new PointF(3.8897f,4.9071f),new PointF(3.6542f,4.9973f),new PointF(3.4247f,5.0971f),new PointF(3.2014f,5.2061f),new PointF(2.9844f,5.3242f),new PointF(2.7737f,5.4509f),new PointF(2.5696f,5.586f),new PointF(2.3723f,5.7291f),new PointF(2.1817f,5.8798f),new PointF(1.8216f,6.2031f),new PointF(1.6524f,6.375f),new PointF(1.4906f,6.5533f),new PointF(1.3363f,6.7377f),new PointF(1.1896f,6.9279f),new PointF(1.0508f,7.1235f),new PointF(0.9199f,7.3241f),new PointF(0.7971f,7.5296f),new PointF(0.6825f,7.7396f),new PointF(0.5763f,7.9537f),new PointF(0.4786f,8.1716f),new PointF(0.3896f,8.393f),new PointF(0.3093f,8.6176f),new PointF(0.2379f,8.845f),new PointF(0.1757f,9.075f),new PointF(0.1226f,9.3072f),new PointF(0.0788f,9.5413f),new PointF(0.0445f,9.7769f),new PointF(0.0199f,10.0138f),new PointF(0.005f,10.2516f),new PointF(0f,10.49f),new PointF(0.0083f,10.8017f),new PointF(0.0331f,11.1117f),new PointF(0.0743f,11.4193f),new PointF(0.1315f,11.724f),new PointF(0.2046f,12.0252f),new PointF(0.2934f,12.3223f),new PointF(0.3976f,12.6147f),new PointF(0.5171f,12.9019f),new PointF(0.6517f,13.1831f),new PointF(0.8011f,13.4579f),new PointF(0.9652f,13.7257f),new PointF(1.1437f,13.9858f),new PointF(1.3364f,14.2377f),new PointF(1.5432f,14.4807f),new PointF(1.7638f,14.7144f),new PointF(1.998f,14.938f),new PointF(1.9181f,15.313f),new PointF(1.8584f,15.6879f),new PointF(1.821f,16.0626f),new PointF(1.808f,16.437f),new PointF(1.816f,16.7533f),new PointF(1.8398f,17.0642f),new PointF(1.8788f,17.3696f),new PointF(1.9328f,17.669f),new PointF(2.0012f,17.9621f),new PointF(2.0836f,18.2486f),new PointF(2.1797f,18.5283f),new PointF(2.2889f,18.8009f),new PointF(2.4109f,19.0659f),new PointF(2.5452f,19.3231f),new PointF(2.6914f,19.5722f),new PointF(2.849f,19.8129f),new PointF(3.0177f,20.0449f),new PointF(3.1971f,20.2678f),new PointF(3.3866f,20.4814f),new PointF(3.5859f,20.6854f),new PointF(3.7945f,20.8793f),new PointF(4.012f,21.063f),new PointF(4.238f,21.2362f),new PointF(4.4721f,21.3984f),new PointF(4.7138f,21.5494f),new PointF(4.9627f,21.6889f),new PointF(5.2184f,21.8166f),new PointF(5.4804f,21.9322f),new PointF(5.7484f,22.0353f),new PointF(6.0218f,22.1257f),new PointF(6.3003f,22.203f),new PointF(6.5835f,22.267f),new PointF(6.8709f,22.3173f),new PointF(7.162f,22.3536f),new PointF(7.4565f,22.3756f),new PointF(7.754f,22.383f),new PointF(7.9937f,22.3785f),new PointF(8.2314f,22.3648f),new PointF(8.4675f,22.3417f),new PointF(8.7022f,22.3088f),new PointF(8.936f,22.2658f),new PointF(9.169f,22.2126f),new PointF(9.4015f,22.1487f),new PointF(9.634f,22.074f),new PointF(9.8466f,22.2733f),new PointF(10.0677f,22.4612f),new PointF(10.2968f,22.6375f),new PointF(10.5336f,22.8021f),new PointF(10.7774f,22.9546f),new PointF(11.028f,23.095f),new PointF(11.2847f,23.223f),new PointF(11.5471f,23.3385f),new PointF(11.8148f,23.4412f),new PointF(12.0872f,23.531f),new PointF(12.364f,23.6076f),new PointF(12.6446f,23.6709f),new PointF(12.9285f,23.7207f),new PointF(13.2154f,23.7568f),new PointF(13.5047f,23.7789f),new PointF(13.796f,23.787f),new PointF(13.796f,23.785f)});
return path;}
 readonly System.Diagnostics.Stopwatch motion=System.Diagnostics.Stopwatch.StartNew();
 double lastWave=-1;
 float previousBeat;
 Bitmap back,flatBack;void PaintBack(Graphics g,Color c,Color dark,int halo=215){ Aura(g,c,91,halo);
 using(var b=new SolidBrush(dark))g.FillEllipse(b,-69,-69,138,138);
 for(int j=9;j>0;j--)Arc(g,Color.FromArgb(12,c),61,j*3,0,360);
 Arc(g,c,68,1,0,360);
 Arc(g,Color.FromArgb(155,c),64,1,0,360);
} Bitmap tile; void PaintLogo(Graphics g,Color c,Color ice){Color white=c==Color.Red?Color.Blue:Color.White; for(int k=3;k>0;k--){
  using(var edge=new Pen(Color.FromArgb((int)(50),c),k*.55f)){
   edge.LineJoin=LineJoin.Round;g.DrawPath(edge,logo);
  }
 }
 using(var metal=new LinearGradientBrush(new PointF(0,0),new PointF(19,24),ice,c)){
  metal.InterpolationColors=new ColorBlend{
   Colors=new[]{ice,white,ice,c,white,ice},
   Positions=new[]{0f,.22f,.42f,.67f,.85f,1f}};
  g.FillPath(metal,logo);
 }
 using(var line=new Pen(Color.FromArgb(205,white),.17f))g.DrawPath(line,logo);
} void Rings(Graphics g,Color c,Color ice,float angle,float beat,float time){
  Color rail=Color.FromArgb(75,c);
  Arc(g,rail,71,.7f,0,360);
  Arc(g,rail,61,5,0,360);
  Arc(g,Color.FromArgb(52,c),45,.75f,0,360);
  for(int i=0;i<4;i++){
   float position=i*90+angle;
   if(intro&&time<1.5f)position+=(1.5f-time)*(1.5f-time)*78;
   Arc(g,c,61,4,position,49);
   Arc(g,ice,61,1.9f,position+52,8);
   Arc(g,Color.FromArgb(145,ice),69,1,position-6,29);
   Arc(g,Color.FromArgb(160,c),46,2,-position,32);
  }
  if(scale>.55f){
   var ticks=g.Save();
   g.RotateTransform(-angle*.32f);
   using(var p=new Pen(Color.FromArgb(124,ice),.8f)){
    g.DrawPath(p,flatTicks);
   }
   g.Restore(ticks);
  }
  if(beat>.04f)Arc(g,Color.FromArgb(145,ice),42,2,angle,45+beat*180);
 }
 static readonly GraphicsPath flatTicks=MakeFlatTicks();
 static GraphicsPath MakeFlatTicks(){
  var path=new GraphicsPath();
  for(int i=0;i<48;i++){
   double a=i*Math.PI/24;
   float x=(float)Math.Cos(a),y=(float)Math.Sin(a),inner=i%4==0?50:52;
   path.StartFigure();
   path.AddLine(x*inner,y*inner,x*55,y*55);
  }
  return path;
 }
 static string FlatGlyph(string state){
  switch(state){
   case "CODING":return "</>";
   case "RUNNING":return ">_";
   case "INPUT":return "\u2161";
   case "DONE":return "\u2713";
   case "ERROR":return "!";
   case "OFFLINE":return "\u00d7";

   default:return null;
  }
 }
 void DrawFlatLens(Graphics g,Color c,Color ice,double now){
  using(var fill=new LinearGradientBrush(new RectangleF(-35,-35,70,70),
    Blend(Color.FromArgb(255,23,29,39),c,.30),
    Color.FromArgb(255,4,9,17),58f)){
   g.FillEllipse(fill,-34,-34,68,68);
  }
  Arc(g,Color.FromArgb(140,c),34,1.1f,0,360);
  Arc(g,Color.FromArgb(105,ice),31,.75f,205,75);
  Arc(g,Color.FromArgb(90,c),31,1,25,53);
  double elapsed=now-completedAt;
  if(status=="DONE"&&elapsed<.82){
   float progress=(float)Stage(elapsed,0,.82);
   Arc(g,Color.FromArgb((int)(200*(1-progress)),ice),34+progress*46,1.5f,0,360);
  }
 }
 void DrawFlatGlyph(Graphics g,string glyph,Color ice){
  using(var font=new Font(glyph=="\u2713"?"Segoe UI Symbol":"Consolas",glyph=="\u2713"?31:24,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(ice))
  using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
   g.DrawString(glyph,font,brush,new RectangleF(-32,-29,64,58),format);
  }
 } void DrawHud(Graphics g){
 float t=(float)motion.Elapsed.TotalSeconds;
 float beat=status=="IDLE"?pulse:0;
 double now=motion.Elapsed.TotalSeconds; double dt=Math.Min(.12,now-lastTime);speed+=((status=="IDLE"?13*IdleMotionScale*(sleeping?.52:1):status=="RUNNING"?145:65)-speed)*(1-Math.Exp(-dt*6));angle=(angle+dt*speed)%18000;phaseTime=(phaseTime+dt*spin*(status=="IDLE"?IdleMotionScale:1))%48; lastTime=now; float a=(float)angle;
 Color c=StateColor(status);
 Color ice=status=="IDLE"&&!stateColors.ContainsKey("IDLE")?Color.FromArgb(188,190,194):Color.FromArgb(150+c.R*105/255,170+c.G/3,165+c.B/3);
 Color dark=status=="IDLE"?Color.FromArgb(247,23,24,26):Color.FromArgb(240,2,13,30);
 if(g==canvas){
  Ease(now,ref c,ref ice,ref dark);
  bool flat=orbital==null;
  Bitmap artwork=flat?flatBack:back;
  if(artwork==null){
   artwork=new Bitmap(288,288,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
   if(flat)flatBack=artwork;
   else back=artwork;
   using(var bg=Graphics.FromImage(artwork)){
    bg.Clear(Color.Transparent);bg.SmoothingMode=SmoothingMode.AntiAlias;
    bg.TranslateTransform(144,144);bg.ScaleTransform(1.5f,1.5f);
    PaintBack(bg,Color.Red,Color.FromArgb(244,0,255,0),flat?108:215);
   }
  }
  TintLayer(g,artwork,-96,192,c,dark);
 }else PaintBack(g,c,dark,orbital==null?108:215);
 string flatGlyph=orbital==null?FlatGlyph(status):null;
 if(orbital==null){
  Rings(g,c,ice,a,beat,t);
  DrawFlatLens(g,c,ice,now);
 }
 if(spectrum && bass.idle && status=="IDLE")MusicRing(g,ice); if(orbital==null && intro && t<1.85f)Launch(g,t,ice);float z=22+beat*3+1.1f*(float)Math.Sin(t*(status=="INPUT"?7:2));
 if(intro && t<1.2f)z*=Math.Max(.01f,Math.Min(1,(t-.72f)/.48f));double seconds=motion.Elapsed.TotalSeconds;
 float phase=(float)phaseTime*7.5f;
 float breathe=.5f+.5f*(float)Math.Sin(seconds*2);
 if(orbital!=null&&(scale>.4f||beat>.02f))Aura(g,c,39,(int)(105+70*breathe+65*beat));
 if(beat>.33f && beat-previousBeat>.08f && seconds-lastWave>.29)lastWave=seconds;
 previousBeat=beat;
 float wave=(float)((seconds-lastWave)/.55);
 if(wave<1 && status=="IDLE")Arc(g,Color.FromArgb((int)(220*(1-wave)),ice),26+wave*26,1.4f-wave,0,360);
 var state=g.Save();if(orbital==null&&flatGlyph==null){
 g.RotateTransform(phase);
 g.ScaleTransform(z/12,z/12);g.TranslateTransform(-12,-12);
 if(g==canvas){
  if(tile==null){
   tile=new Bitmap(140,140,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
   using(var brush=Graphics.FromImage(tile)){
    brush.SmoothingMode=SmoothingMode.AntiAlias;
    brush.ScaleTransform(5,5);brush.TranslateTransform(2,2);
    PaintLogo(brush,Color.Red,Color.Lime);
   }
   
  }
  TintLayer(g,tile,-2,28,c,ice);
 }else PaintLogo(g,c,ice);
 g.Restore(state);
 float sweep=scale<.6f?50:(float)((seconds+.95)%4.8)*42-40;
 if(sweep<42 && (!intro||t>1.1f)){
  state=g.Save();
  g.RotateTransform(phase);g.ScaleTransform(z/12,z/12);g.TranslateTransform(-12,-12);
  
  g.SetClip(logo,CombineMode.Intersect);g.TranslateTransform(12,12);g.ScaleTransform(12/z,12/z);g.RotateTransform(-phase);

  g.RotateTransform(22);
  using(var shine=new LinearGradientBrush(new PointF(sweep-9,0),new PointF(sweep+9,0),Color.Transparent,Color.White)){
   shine.InterpolationColors=new ColorBlend{Colors=new[]{Color.Transparent,Color.White,Color.Transparent},Positions=new[]{0f,.5f,1f}};
   g.FillRectangle(shine,sweep-9,-32,18,64);
  }
  g.Restore(state);
 }
 }else g.Restore(state);
 if(flatGlyph!=null)DrawFlatGlyph(g,flatGlyph,ice);
 if(sparks && scale>.6f && (orbital!=null||status!="IDLE")){
  for(int i=0;i<3;i++){
   state=g.Save();g.RotateTransform(i*120-(float)(seconds%12)*30);
   g.TranslateTransform(31,0);Aura(g,c,4,220);
   g.FillEllipse(Brushes.White,-.78f,-.78f,1.56f,1.56f);
   g.Restore(state);
  }
 }

 if(orbital!=null&&status=="CODING")for(int i=0;i<10;i++)Arc(g,ice,30,2,t*150+i*36,12);
 if(Docking&&scale<.37f)return;
 ActivityLayer(g,t,ice);if(status=="DONE" && fade<.1f){var badge=g.Save();if(scale<=.78f){g.TranslateTransform(-55,0);g.ScaleTransform(1.85f,1.85f);g.TranslateTransform(0,-32);}Completed(g);g.Restore(badge);}else if(fade>.0f)return;else if(details && over && scale>.9f)Dashboard(g,ice);else if(labels && (scale>.78f||orbital!=null)){
 using(var p=new Pen(c,1)){
  g.DrawPolygon(p,new Point[]{new Point(-9,-80),new Point(9,-80),new Point(4,-73),new Point(-4,-73)});
  Point[] box={new Point(-52,84),new Point(-42,74),new Point(52,74),new Point(52,88),new Point(42,98),new Point(-52,98)};
  using(var b=new SolidBrush(dark))g.FillPolygon(b,box);
  g.DrawPolygon(p,box);
  for(int i=0;i<3;i++){g.DrawLine(p,-46+i*3,90,-43+i*3,83);g.DrawLine(p,37+i*3,89,40+i*3,82);}
 }
 using(var font=new Font("Consolas",13,FontStyle.Bold,GraphicsUnit.Pixel))
 using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
 using(var title=StatusTitleBrush(new RectangleF(-38,74,76,24),c))g.DrawString(status,font,title,new RectangleF(-38,74,76,24),fmt);
 }
 }
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();  
#if ALERTS
 static void HudMain(string[] args){
#else
 [STAThread] static void Main(string[] args){
#endif
SetProcessDPIAware();
 if(args.Length==1 && (args[0]=="--watch"||args[0]=="--watch-test")){Watch(args[0]=="--watch-test");return;}
 if(args.Length==1 && args[0]=="--start"){
  using(var watcher=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath,"--watch"){UseShellExecute=false,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory})){}
  args=new string[0];
 }
 bool automatic=args.Length==1&&args[0]=="--auto";
 if(args.Length==1 && args[0]=="--colors-test"){using(var h=new Hud())h.CheckStateColors();return;}
 if(args.Length==1 && args[0]=="--experience-test"){using(var h=new Hud())h.CheckExperience();return;}
 if(args.Length==1 && args[0]=="--connection-test"){
  Console.WriteLine(CodexConnectionStatus());return;
 }
 if(args.Length==1 && args[0]=="--activity-test"){using(var h=new Hud())h.CheckActivity();return;}
 if(args.Length==1 && args[0]=="--update-test"){CheckUpdateSelection();return;}
 if(args.Length==1 && args[0]=="--size-test"){using(var h=new Hud())h.CheckSizeSlider();return;}
 if(args.Length==1 && args[0]=="--position-test"){using(var h=new Hud())h.CheckPosition();return;}
 if(args.Length==1 && args[0]=="--history-test"){
  string path=Path.GetTempFileName();
  try{
   using(var h=new Hud()){
    h.file=path;h.scan=DateTime.MaxValue;
    Func<DateTime,string,string> line=(when,kind)=>"{\"timestamp\":\""+when.ToString("o")+"\",\"payload\":{\"type\":\""+kind+"\"}}\n";
    File.WriteAllText(path,line(((DateTime)h.launched).AddSeconds(-1),"task_complete"));
    h.Read();Console.WriteLine("Previous completion "+h.pending);
    File.AppendAllText(path,line(DateTime.UtcNow,"task_started"));h.Read();Console.WriteLine("New task "+h.pending);
    File.AppendAllText(path,line(DateTime.UtcNow,"task_complete"));h.Read();Console.WriteLine("New completion "+h.pending);
   }
  }finally{File.Delete(path);}
  return;
 }
 if(args.Length==1&&args[0]=="--profile-hud"){ProfileHud();return;} if(args.Length==1&&args[0]=="--power-test"){
  Console.WriteLine("Tier "+(System.Windows.Media.RenderCapability.Tier>>16));
  using(var h=new Hud()){
   h.Show();h.battery3D=false;h.want3D=true;h.ApplyPower(PowerLineStatus.Online);h.Render();if(h.orbital!=null)h.orbital.Verify(h);
   Console.WriteLine(h.mode);
   if(Allowed(true,PowerLineStatus.Offline,2)||Allowed(true,PowerLineStatus.Unknown,2)||Allowed(false,PowerLineStatus.Online,2)||!Allowed(true,PowerLineStatus.Online,2))throw new Exception("switch");
   h.prefs=Path.GetTempFileName();
   try{
    File.WriteAllText(h.prefs,"v3-1111021011");h.LoadPrefs();
    if(!h.want3D||h.battery3D)throw new Exception("legacy");
    h.battery3D=true;h.SavePrefs();h.battery3D=h.want3D=false;h.LoadPrefs();
    if(!h.want3D||!h.battery3D)throw new Exception("prefs");h.battery3D=false;
   }finally{File.Delete(h.prefs);}
   bool active=h.orbital!=null;
   h.ApplyPower(PowerLineStatus.Offline);if(h.orbital!=null)throw new Exception("battery");
   Console.WriteLine("Battery "+h.mode);
   h.battery3D=true;h.want3D=false;h.ApplyPower(PowerLineStatus.Offline);
   Console.WriteLine("Override "+h.mode);
   if((System.Windows.Media.RenderCapability.Tier>>16)>=2 && h.orbital==null)throw new Exception("override");
   if(Allowed(true,PowerLineStatus.Unknown,2,true)||Allowed(true,PowerLineStatus.Offline,1,true))throw new Exception("fallback");
   h.ApplyPower(PowerLineStatus.Online);if(h.orbital!=null)throw new Exception("independent");
   h.battery3D=false;h.want3D=true;
   h.ApplyPower(PowerLineStatus.Online);if(active&&h.orbital==null)throw new Exception("resume");
   Console.WriteLine("Restored "+h.mode);
   h.want3D=false;h.nextPower=0;h.PowerMode();Console.WriteLine(h.mode);
  }return;
 }
 if(args.Length==1&&args[0]=="--tracking"){
  using(var h=new Hud()){
   h.Read();Console.WriteLine("Live "+Path.GetFileName(h.file)+" "+h.pending+" "+h.remaining);
   string test=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());h.root=test;
   string a=Path.Combine(test,"old","rollout-a.jsonl"),b=Path.Combine(test,"today","rollout-b.jsonl");
   Directory.CreateDirectory(Path.GetDirectoryName(a));Directory.CreateDirectory(Path.GetDirectoryName(b));
   Func<int,string,string> line=(delta,kind)=>"{\"timestamp\":\""+DateTime.UtcNow.AddSeconds(delta).ToString("o")+"\",\"payload\":{\"type\":\""+kind+"\"}}\n";
   try{
    File.WriteAllText(a,line(0,"task_started"));File.WriteAllText(b,line(-300,"task_complete"));
    h.scan=DateTime.MinValue;h.Read();if(h.file!=a||h.pending!="ACTIVE")throw new Exception("resume");
    var end=line(1,"task_complete");File.AppendAllText(a,end.Substring(0,15));h.Read();if(h.pending!="ACTIVE")throw new Exception("partial");
    File.AppendAllText(a,end.Substring(15));h.Read();if(h.pending!="DONE")throw new Exception("completion");
    File.AppendAllText(b,line(2,"task_started"));h.scan=DateTime.MinValue;h.Read();if(h.file!=b||h.pending!="ACTIVE")throw new Exception("switch");
    Console.WriteLine("Resume, split record, completion and session switching PASS");
   }finally{File.Delete(a);File.Delete(b);Directory.Delete(Path.GetDirectoryName(a));Directory.Delete(Path.GetDirectoryName(b));Directory.Delete(test);}
  }return;
 }
 bool smoke=args.Length==1 && args[0]=="--restart-test";
 using(var mutex=new System.Threading.Mutex(true,smoke?"AetherRestartTest":"AetherCodexHudLocal",out created)){
 if(smoke || automatic || args.Length==0){
  if(!created)return;
  int cycle=0;
  do{
   using(var hud=new Hud()){
    if(smoke){
     cycle++;
     hud.Shown+=delegate{hud.BeginInvoke(new Action(delegate{
      Console.WriteLine("HUD "+cycle+" "+hud.restartItem.Text+" spin="+hud.spin);
      if(cycle==1){hud.OpenSettings();hud.restartItem.PerformClick();}else hud.Close();
     }));};
    }
    if(!smoke)hud.StartMonitor();if(automatic&&!hud.seenClient)return;Application.Run(hud);
    if(!hud.restartRequested)break;
   }
  }while(true);
  if(smoke && cycle==2)Console.WriteLine("Restart PASS");
  return;
 }
 if(args.Length>0){using(var h=new Hud()){
  if(VisibilityDeadline(4,5,false)!=5||VisibilityDeadline(7,5,true)!=12)throw new Exception("Away visibility deadline");
  h.CheckZoom();h.CheckEase();h.Show();h.Stats();h.Render();h.intro=false;Bench.Run(h.Render);h.over=true;h.nextSample=0;h.Stats();h.Render();h.surface.Save("dashboard.png");h.over=false;h.Render();h.surface.Save("live.png");h.OpenSettings();h.OpenSettings();if(h.panel.Controls.Find("StateColorsSettings",true).Length!=1)throw new Exception("Settings");h.panel.Close();h.prefs=Path.GetTempFileName();try{File.WriteAllText(h.prefs,"111111");h.LoadPrefs();if(h.spin!=1)throw new Exception("legacy");h.shrink=false;h.spin=2;h.SavePrefs();h.spin=0;h.shrink=true;h.LoadPrefs();if(h.shrink||h.spin!=2)throw new Exception("Persistence");}finally{File.Delete(h.prefs);}h.spin=1;h.shrink=h.hover=true;
  for(int j=0;j<50;j++)h.Zoom(Point.Empty);
  if(h.scale!=.4f)throw new Exception("compact");
  using(var b=h.Frame())b.Save("compact.png");
  for(int j=0;j<50;j++)h.Zoom(new Point((int)(141*h.PixelScale),(int)(49*h.PixelScale)));
  if(h.scale!=1)throw new Exception("peek");
  using(var b=h.Frame())b.Save("preview.png");using(var big=h.Frame(12))big.Save("Aether-HD.png");
  h.Zoom(Point.Empty);if(h.peek)throw new Exception("leave");
  h.focused=true;for(int j=0;j<50;j++)h.Zoom(Point.Empty);
  if(h.scale!=1)throw new Exception("focus");
  Console.WriteLine("Client detected "+h.ClientPresent()+" terminal PID "+h.terminalPid);if(!h.Match(h.terminalPid)||h.Match(-1))throw new Exception("PID");h.focused=h.Match(-1);for(int j=0;j<50;j++)h.Zoom(Point.Empty);if(h.scale!=.4f)throw new Exception("loss");h.Render();h.surface.Save("mini.png");h.focused=h.Match(h.terminalPid);for(int j=0;j<50;j++)h.Zoom(Point.Empty);if(h.scale!=1)throw new Exception("restore");h.MeasureCost();h.Read();Console.WriteLine("Context left "+h.remaining);if(!Covers(new Rectangle(0,0,1920,1080),new Rectangle(0,0,1920,1080))||Covers(new Rectangle(0,0,1920,1030),new Rectangle(0,0,1920,1080)))throw new Exception("fullscreen");h.SuspendForScreen(true);if(h.Visible)throw new Exception("hide");h.SuspendForScreen(false);if(!h.Visible)throw new Exception("show");h.CheckPresence(true);h.CheckPresence(false);h.CheckPresence(false);if(h.IsDisposed)throw new Exception("early exit");h.CheckPresence(true);for(int i=0;i<3;i++)h.CheckPresence(false);if(!h.leaving)throw new Exception("close failed");h.status="DONE";h.Render();h.began-=1;h.Render();h.surface.Save("completed.png");h.fade=.5f;h.Render();h.finishClose=true;h.Close();Console.WriteLine("PASS");
 }return;}
 }}
 bool restartRequested; MenuItem restartItem; static bool created;
}











































