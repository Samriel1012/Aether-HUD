using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
partial class Hud {
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int id);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out RectangleNative r);
 [StructLayout(LayoutKind.Sequential)] struct RectangleNative{public int left,top,right,bottom;}
 Process client;
 volatile int terminalPid;
 bool focused;
 double focusLostAt=-1;

 // Ignore brief foreground handoffs between the terminal, menus and dialogs.
 void UpdateFocus(int id,double now){
  if(id==0)return;
  if(Match(id)){
   focusLostAt=-1;
   focused=true;
  }else if(focused){
   if(focusLostAt<0)focusLostAt=now;
   if(now-focusLostAt>=.14)focused=false;
  }
 }
 bool ClientPresent(){
  if(client!=null){
   if(!client.HasExited)return true;
   client.Dispose();client=null;terminalPid=0;
  }
  var map=Tree.Snapshot();
  if(map.Count==0)return seenClient;
  int chosen=0,host=0,front;
  GetWindowThreadProcessId(GetForegroundWindow(),out front);
  foreach(var e in map.Values){
   if(!CodexProcessName(System.IO.Path.GetFileNameWithoutExtension(e.name)))continue;
   try{
    using(var p=Process.GetProcessById(e.id)){
     if(!IsCodexClient(p))continue;
     int parent=e.parent,owner=0;
     Tree.Entry entry;
     for(int i=0;i<14 && map.TryGetValue(parent,out entry);i++){
      string name=entry.name.ToLowerInvariant();
      if(name=="windowsterminal.exe"||name=="windowsterminalpreview.exe"||name=="wezterm-gui.exe"||name=="alacritty.exe"||name=="mintty.exe"){owner=parent;break;}
      parent=entry.parent;
     }
     if(owner==0)foreach(var child in map.Values)
      if(child.name.Equals("conhost.exe",StringComparison.OrdinalIgnoreCase) && (child.parent==e.id||child.parent==e.parent)){owner=child.id;break;}
     if(owner==0)owner=e.id;
     if(chosen==0||owner==front){chosen=e.id;host=owner;}
    }
   }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  }
  if(chosen==0)return false;
  try{client=Process.GetProcessById(chosen);terminalPid=host;return true;}catch(ArgumentException){return false;}
 }
 bool Match(int id){return id!=0 && id==terminalPid;}
 bool awayHidden,awayPeek;
 PeekTab peekTab;
 const int PeekWidth=24,PeekHeight=10;
 int tabX=500,tabY=452;
 double tabHoverSince=-1;
 bool draggingTab;
 System.Drawing.Point tabGrip;
 readonly string tabFile=System.IO.Path.Combine(DataDirectory(),"peek-position.txt");
 void LoadPeekPosition(){
  try{
   if(!System.IO.File.Exists(tabFile))return;
   var fields=System.IO.File.ReadAllText(tabFile).Split(',');
   int x,y;
   if(fields.Length==2&&int.TryParse(fields[0],out x)&&int.TryParse(fields[1],out y)
      &&x>=0&&x<=1000&&y>=0&&y<=1000){tabX=x;tabY=y;}
  }catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
 }
 PeekTab CreatePeekTab(){
  var tab=new PeekTab();
  tab.MouseDown+=delegate(object sender,System.Windows.Forms.MouseEventArgs e){
   if(e.Button!=System.Windows.Forms.MouseButtons.Left)return;
   tabGrip=e.Location;draggingTab=true;tabHoverSince=-1;tab.Capture=true;
  };
  tab.MouseMove+=delegate{
   if(!draggingTab)return;
   var pointer=System.Windows.Forms.Cursor.Position;
   var home=restingPosition??Location;
   tabX=Fraction(pointer.X-home.X-tabGrip.X,Math.Max(0,Width-PeekWidth),tabX);
   tabY=Fraction(pointer.Y-home.Y-tabGrip.Y,Math.Max(0,Height-PeekHeight),tabY);
   tab.Bounds=PeekTabBounds();
  };
  tab.MouseCaptureChanged+=delegate{
   if(tab.Capture||!draggingTab)return;
   draggingTab=false;tabHoverSince=-1;
   try{System.IO.File.WriteAllText(tabFile,tabX+","+tabY);}
   catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
  };
  tab.MouseUp+=delegate{if(draggingTab)tab.Capture=false;};
  return tab;
 }
 sealed class PeekTab:System.Windows.Forms.Form{
  public PeekTab(){
   FormBorderStyle=System.Windows.Forms.FormBorderStyle.None;
   StartPosition=System.Windows.Forms.FormStartPosition.Manual;
   ShowInTaskbar=false;
   TopMost=true;
   BackColor=System.Drawing.Color.FromArgb(100,105,112);
   Opacity=.78;
   using(var outline=new System.Drawing.Drawing2D.GraphicsPath()){
    outline.AddArc(0,0,PeekHeight,PeekHeight,90,180);
    outline.AddArc(PeekWidth-PeekHeight,0,PeekHeight,PeekHeight,270,180);
    outline.CloseFigure();
    Region=new System.Drawing.Region(outline);
   }
  }
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override System.Windows.Forms.CreateParams CreateParams{
   get{var p=base.CreateParams;p.ExStyle|=0x80000|0x8000000|0x80;return p;}
  }
 }
 System.Drawing.Rectangle PeekTabBounds(){
  var home=restingPosition??Location;
  return new System.Drawing.Rectangle(home.X+Math.Max(0,Width-PeekWidth)*tabX/1000,
      home.Y+Math.Max(0,Height-PeekHeight)*tabY/1000,PeekWidth,PeekHeight);
 }
 void SyncPeekTab(){
  bool visible=awayHidden&&hover&&!suspended&&!leaving;
  if(!visible){tabHoverSince=-1;if(peekTab!=null)peekTab.Hide();return;}
  if(peekTab==null)peekTab=CreatePeekTab();
  var bounds=PeekTabBounds();
  if(peekTab.Bounds!=bounds)peekTab.Bounds=bounds;
  if(!peekTab.Visible)peekTab.Show();
 }
 double awaySlide,lastAwayFrame;
 System.Drawing.Point? restingPosition;
 System.Drawing.Rectangle slideHome,slideScreen,lastDockSlot;
 double AwayOpacity{get{return Docking?1:1-Stage(awaySlide,.55,1);}}
 void PositionAwaySlide(){
  if(!restingPosition.HasValue||awayHidden)return;
  var home=restingPosition.Value;
  if(awaySlide==0){
   slideHome=System.Drawing.Rectangle.Empty;
   if(Location!=home)Location=home;
   return;
  }
  if(Docking){
   var target=DockPosition(home);
   if(Location!=target)Location=target;
   return;
  }
  var rect=new System.Drawing.Rectangle(home,Size);
  if(slideHome!=rect){
   slideHome=rect;
   slideScreen=System.Windows.Forms.Screen.FromRectangle(rect).Bounds;
  }
  var screen=slideScreen;
  int padding=(int)(24*PixelScale);
  int left=screen.Left-rect.Right-padding, right=screen.Right-rect.Left+padding;
  int top=screen.Top-rect.Bottom-padding, bottom=screen.Bottom-rect.Top+padding;
  int x=Math.Abs(left)<Math.Abs(right)?left:right;
  int y=Math.Abs(top)<Math.Abs(bottom)?top:bottom;
  double amount=Stage(awaySlide,0,1);
  if(Math.Abs(x)<Math.Abs(y))home.X+=(int)Math.Round(x*amount);
  else home.Y+=(int)Math.Round(y*amount);
  if(Location!=home)Location=home;
 }
 double visibleUntil=5;
 string lastVisibilityStatus="IDLE";
 static double VisibilityDeadline(double now,double deadline,bool wake){
  return wake?now+5:deadline;
 }
 bool KeepVisible(bool changed,bool audible){
  return !hideAway||!seenClient||focused||settingsPreview||DemoPlaying||changed||audible||awayPeek||peek||(hover&&over);
 }
 void UpdateAwayVisibility(double now){
  bool statusChanged=status!=lastVisibilityStatus;
  lastVisibilityStatus=status;
  bool audible=bass.idle&&(bass.level>.02f||bass.mid>.04f||bass.high>.04f);
  var mouse=System.Windows.Forms.Cursor.Position;
  if(!restingPosition.HasValue)restingPosition=Location;
  var home=restingPosition.Value;
  bool onDock=Docking&&dockSlot.Contains(mouse);
  if(onDock)lastDockSlot=dockSlot;
  if(!Docked||!onDock||suspended||focused||!hover)dockHoverSince=-1;
  else if(dockHoverSince<0)dockHoverSince=now;
  else if(now-dockHoverSince>=.23)awayPeek=true;
  if(suspended||focused||!hover)awayPeek=false;
  else if(awayHidden){
   if(draggingTab||!PeekTabBounds().Contains(mouse))tabHoverSince=-1;
   else if(tabHoverSince<0)tabHoverSince=now;
   else if(now-tabHoverSince>=.35)awayPeek=true;
  }
  else if(awayPeek&&!lastDockSlot.Contains(mouse)&&!new System.Drawing.Rectangle(home,Size).Contains(mouse))awayPeek=false;
  if(!awayPeek&&!onDock)lastDockSlot=System.Drawing.Rectangle.Empty;
  settingsPreview=SettingsOwnsForeground();
  // Use the resting bounds. Sliding the overlay past the cursor must not trigger a peek.
  if(!suspended&&!awayHidden&&!Docking){
   mouse.Offset(-home.X,-home.Y);
   UpdateHover(mouse);
  }else peek=over=false;
  if(!settingsPreview||suspended||DemoPlaying)dockPreviewUntil=0;
  RefreshDockSlot(now,home);
  bool lostSlot=Docking&&availableSlot!=dockSlot;
  visibleUntil=VisibilityDeadline(now,visibleUntil,KeepVisible(statusChanged,audible)||lostSlot);
  bool hide=now>=visibleUntil||now<dockPreviewUntil;
  if(hide&&awaySlide==0&&!availableSlot.IsEmpty)dockSlot=availableSlot;
  double elapsed=Math.Min(.08,Math.Max(0,now-lastAwayFrame));
  lastAwayFrame=now;
  double previous=awaySlide;
  // The last hidden or compact frame may have been up to 100 ms ago.
  if((hide&&previous==0)||(!hide&&previous==1))elapsed=Math.Min(elapsed,1.0/60);
  awaySlide=Math.Min(1,Math.Max(0,awaySlide+(hide?elapsed:-elapsed)/.42));
  if(previous!=awaySlide)heldBase=false;
  if(awaySlide==0)dockSlot=System.Drawing.Rectangle.Empty;
  if(awaySlide>=1&&!Docking){
   if(!awayHidden){
    awayHidden=true;
    if(orbital!=null)orbital.Hide();
    Hide();
   }
   SyncPeekTab();
   return;
  }
  bool returning=awayHidden;
  awayHidden=false;
  SyncPeekTab();
  if(returning)frameSeconds=1.0/60;
  if(!suspended)UpdateZoom(now,hide&&Docking);
  PositionAwaySlide();
  if(returning&&!suspended){
   nextPower=0;
   heldBase=false;
   Show();
  }

 }
 IntPtr terminalWindow;
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
 bool TerminalBounds(out System.Drawing.Rectangle area){
  area=System.Drawing.Rectangle.Empty;
  int pid;
  GetWindowThreadProcessId(terminalWindow,out pid);
  if(!Match(pid)||!IsWindowVisible(terminalWindow)||IsIconic(terminalWindow))return false;
  RectangleNative r;
  var origin=System.Drawing.Point.Empty;
  if(!GetClientRect(terminalWindow,out r)||!ClientToScreen(terminalWindow,ref origin)||r.right<1||r.bottom<1)return false;
  area=new System.Drawing.Rectangle(origin.X,origin.Y,r.right,r.bottom);
  return true;
 }
 void TrackFocus(){
  int id;
  var window=GetForegroundWindow();
  GetWindowThreadProcessId(window,out id);
  bool wasFocused=focused;
  UpdateFocus(id,motion.Elapsed.TotalSeconds);
  if(wasFocused!=focused)SyncAudio();
  if(Match(id))terminalWindow=window;
  System.Drawing.Rectangle area;
  bool hasTerminal=TerminalBounds(out area);
  FitHud(area);
  if(hasTerminal){
   var target=HudPosition(area,Size,anchorX,anchorY);
   restingPosition=target;
   PositionAwaySlide();
  }
  if(id!=0)SuspendForScreen(Fullscreen(window));
 }
 void MeasureCost(){
  using(var p=Process.GetCurrentProcess()){
   foreach(float size in new float[]{1,.4f}){
    scale=size;Render();var start=p.TotalProcessorTime;
    for(int i=0;i<80;i++){TrackFocus();Render();}
    Console.WriteLine(size+" CPU ms/frame "+(p.TotalProcessorTime-start).TotalMilliseconds/80);
   }
   scale=1;
  }
 }
}

