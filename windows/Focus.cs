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
   if(!string.Equals(e.name,"codex.exe",StringComparison.OrdinalIgnoreCase))continue;
   try{
    using(var p=Process.GetProcessById(e.id)){
     if(p.SessionId!=session||p.MainModule.FileName.IndexOf(@"\app-server-daemon\",StringComparison.OrdinalIgnoreCase)>=0)continue;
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
  focused=Match(id);
  if(focused)terminalWindow=window;
  System.Drawing.Rectangle area;
  bool hasTerminal=TerminalBounds(out area);
  FitHud(area);
  if(hasTerminal){
   var target=HudPosition(area,Size,anchorX,anchorY);
   if(Location!=target)Location=target;
  }
  SuspendForScreen(Fullscreen(window));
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

