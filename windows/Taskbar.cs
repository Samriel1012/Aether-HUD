using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

partial class Hud {
 bool dockOnTaskbar;
 int taskbarPosition=750;
 double dockHoverSince=-1;
 Rectangle dockSlot,availableSlot,dockScreen;
 double nextDockScan,slotExpires,dockPreviewUntil;

 async void TestDock(Button button,Label note){
  if(button.IsDisposed||!button.Enabled)return;
  if(DemoPlaying){
   note.Text="Stop the HUD demo to test docking.";
   return;
  }
  int position=taskbarPosition;
  var monitor=Screen.FromRectangle(new Rectangle(restingPosition??Location,Size));
  var screen=monitor.Bounds;
  var work=monitor.WorkingArea;
  note.Text="Looking for a free spot...";
  button.Enabled=false;
  try{
   var slot=await Task.Run(()=>FindDockSlot(screen,work,position));
   if(button.IsDisposed||IsDisposed||leaving)return;
   if(!hideAway||!dockOnTaskbar||position!=taskbarPosition||!SettingsOwnsForeground()||DemoPlaying){
    note.Text="Ready to test.";
    return;
   }
   if(slot.IsEmpty){
    note.Text="No clear gap found. Aether will slide away.";
    return;
   }
   availableSlot=slot;
   dockPreviewUntil=motion.Elapsed.TotalSeconds+3;
   note.Text="Previewing for 3 seconds.";
   await Task.Delay(3000);
   if(!note.IsDisposed)note.Text="Uses the nearest clear gap.";
  }catch(Exception ex){
   System.Diagnostics.Debug.WriteLine(ex);
   if(!note.IsDisposed)note.Text="Taskbar unavailable. Aether will slide away.";
  }finally{
   if(!button.IsDisposed)button.Enabled=hideAway&&dockOnTaskbar;
  }
 }
 Task<Rectangle> dockScan;
 bool Docking{get{return !dockSlot.IsEmpty;}}
 bool Docked{get{return Docking&&awaySlide>=1;}}

 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string className,string title);

 // Search along the long axis, leaving a gutter around both icons and the screen edges.
 static Rectangle TaskbarGap(Rectangle bar,List<Rectangle> occupied,Point preferred){
  bool horizontal=bar.Width>=bar.Height;
  int thickness=horizontal?bar.Height:bar.Width;
  if(thickness<24||!occupied.Exists(bar.IntersectsWith))return Rectangle.Empty;
  int side=Math.Min(64,thickness-8);
  int padding=Math.Max(5,thickness/6);
  int start=(horizontal?bar.Left:bar.Top)+padding;
  int end=(horizontal?bar.Right:bar.Bottom)-padding;
  int ideal=(horizontal?preferred.X:preferred.Y)-side/2;
  int best=0,distance=int.MaxValue;
  occupied.Sort((a,b)=>horizontal?a.Left.CompareTo(b.Left):a.Top.CompareTo(b.Top));
  for(int i=0;i<=occupied.Count;i++){
   int limit=end;
   if(i<occupied.Count){
    var item=occupied[i];
    if(!bar.IntersectsWith(item))continue;
    limit=Math.Min(limit,(horizontal?item.Left:item.Top)-padding);
   }
   if(limit-start>=side){
    int pos=Math.Max(start,Math.Min(ideal,limit-side));
    if(Math.Abs(pos-ideal)<distance){
     best=pos;
     distance=Math.Abs(pos-ideal);
    }
   }
   if(i<occupied.Count)start=Math.Max(start,(horizontal?occupied[i].Right:occupied[i].Bottom)+padding);
  }
  if(distance==int.MaxValue)return Rectangle.Empty;
  int inset=(thickness-side)/2;
  return horizontal?new Rectangle(best,bar.Top+inset,side,side):new Rectangle(bar.Left+inset,best,side,side);
 }

 static Rectangle ReadTaskbarGap(IntPtr window,Rectangle bar,Point preferred){
  var tray=AutomationElement.FromHandle(window);
  bool hasButtons=false;
  var occupied=new List<Rectangle>();
  // Read geometry in one automation request. No window titles or control text are needed.
  var request=new CacheRequest{AutomationElementMode=AutomationElementMode.None};
  request.Add(AutomationElement.BoundingRectangleProperty);
  request.Add(AutomationElement.ControlTypeProperty);
  request.Add(AutomationElement.IsOffscreenProperty);
  using(request.Activate()){
   var controls=tray.FindAll(TreeScope.Descendants,Condition.TrueCondition);
   foreach(AutomationElement control in controls){
    if(control.Cached.IsOffscreen)continue;
    var bounds=control.Cached.BoundingRectangle;
    if(bounds.IsEmpty||bounds.Width<=0||bounds.Height<=0)continue;
    var rect=Rectangle.FromLTRB((int)Math.Floor(bounds.Left),(int)Math.Floor(bounds.Top),
      (int)Math.Ceiling(bounds.Right),(int)Math.Ceiling(bounds.Bottom));
    if(!bar.IntersectsWith(rect))continue;
    var type=control.Cached.ControlType;
    if(type==ControlType.Pane||type==ControlType.ToolBar||type==ControlType.List||
       type==ControlType.Group||type==ControlType.Window||type==ControlType.Custom){
     // Explorer's layout containers often span all the empty space between buttons.
     if(Math.Max(rect.Width,rect.Height)>4*Math.Min(bar.Width,bar.Height))continue;
    }
    if(type==ControlType.Button||type==ControlType.ListItem||type==ControlType.MenuItem)hasButtons=true;
    occupied.Add(rect);
   }
  }
  return hasButtons?TaskbarGap(bar,occupied,preferred):Rectangle.Empty;
 }

 static Rectangle FindDockSlot(Rectangle screen,Rectangle work,int position){
  try{
   foreach(string trayClass in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd"}){
    IntPtr handle=IntPtr.Zero;
    while((handle=FindWindowEx(IntPtr.Zero,handle,trayClass,null))!=IntPtr.Zero){
     RectangleNative r;
     if(!IsWindowVisible(handle)||!GetWindowRect(handle,out r))continue;
     var bar=Rectangle.Intersect(screen,Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom));
     if(bar.Width<24||bar.Height<24)continue;
     if(bar.Width<screen.Width/2&&bar.Height<screen.Height/2)continue;
     // An auto-hidden taskbar has no reserved area to dock in.
     var overlap=Rectangle.Intersect(work,bar);
     if(overlap.Width>2&&overlap.Height>2)continue;
     var preferred=new Point(bar.Left+bar.Width*position/1000,bar.Top+bar.Height*position/1000);
     return ReadTaskbarGap(handle,bar,preferred);
    }
   }
  }catch(ElementNotAvailableException){}catch(InvalidOperationException){}
   catch(UnauthorizedAccessException){}catch(COMException){}catch(ArgumentException){}
  return Rectangle.Empty;
 }

 void RefreshDockSlot(double now,Point home){
  if(dockPreviewUntil>now)return;
  if(!dockOnTaskbar||!hideAway||awayHidden||suspended||focused||DemoPlaying||settingsPreview){
   availableSlot=Rectangle.Empty;
   nextDockScan=0;
   return;
  }
  if(now>slotExpires)availableSlot=Rectangle.Empty;
  if(dockScan!=null){
   if(!dockScan.IsCompleted)return;
   if(dockScan.IsFaulted){
    System.Diagnostics.Debug.WriteLine(dockScan.Exception);
    availableSlot=Rectangle.Empty;
   }else if(nextDockScan>0&&now<=nextDockScan+3){
    // A scan from before a focus change or a long Explorer stall is no longer reliable.
    availableSlot=dockScan.Result;
    slotExpires=now+5;
   }
   dockScan=null;
  }
  if(now<nextDockScan||(!Docking&&visibleUntil-now>1.5))return;
  var monitor=Screen.FromRectangle(new Rectangle(home,Size));
  var screen=monitor.Bounds;
  var work=monitor.WorkingArea;
  if(screen!=dockScreen)availableSlot=Rectangle.Empty;
  dockScreen=screen;
  int preferred=taskbarPosition;
  nextDockScan=now+2;
  dockScan=Task.Run(()=>FindDockSlot(screen,work,preferred));
 }

 void CheckDocking(){
  var bar=new Rectangle(-1920,1032,1920,48);
  var controls=new List<Rectangle>{new Rectangle(-360,1032,360,48),new Rectangle(-1300,1032,760,48)};
  var left=TaskbarGap(bar,controls,new Point(-1650,1056));
  var right=TaskbarGap(bar,controls,new Point(-120,1056));
  if(left.Left!=-1670||!bar.Contains(right)||right.Left<-540||right.Right>-360)
   throw new Exception("Nearest free taskbar gap");
  var vertical=new Rectangle(0,-800,40,800);
  var items=new List<Rectangle>{new Rectangle(0,-800,40,410),new Rectangle(0,-200,40,200)};
  var side=TaskbarGap(vertical,items,new Point(20,-100));
  if(!vertical.Contains(side)||items.Exists(side.IntersectsWith))throw new Exception("Vertical taskbar");
  if(!TaskbarGap(bar,new List<Rectangle>{bar},Point.Empty).IsEmpty||
     !TaskbarGap(bar,new List<Rectangle>(),Point.Empty).IsEmpty)throw new Exception("Taskbar fallback");
  dockSlot=right;
  var home=new Point(-1250,100);
  for(int i=0;i<=60;i++){
   awaySlide=Math.Min(1,i/25.0);
   UpdateZoom(i/60.0,true);
   if(i==0&&DockPosition(home)!=home)throw new Exception("Dock start");
  }
  var end=DockPosition(home);
  end.Offset((int)Math.Round(CenterX(scale)*PixelScale),(int)Math.Round(CenterY(scale)*PixelScale));
  if(end!=DockCenter||scale*PixelScale*200>right.Width+.01)throw new Exception("Dock landing");
  awaySlide=0;
  dockSlot=Rectangle.Empty;
  CheckZoom();
  Console.WriteLine("Taskbar placement, docking and fallback PASS");
 }

 Point DockCenter{get{return new Point(dockSlot.Left+dockSlot.Width/2,dockSlot.Top+dockSlot.Height/2);}}
 Point DockPosition(Point home){
  var center=DockCenter;
  double t=Stage(awaySlide,0,1);
  int x=center.X-(int)Math.Round(CenterX(scale)*PixelScale);
  int y=center.Y-(int)Math.Round(CenterY(scale)*PixelScale);
  return new Point(home.X+(int)Math.Round((x-home.X)*t),home.Y+(int)Math.Round((y-home.Y)*t));
 }
}
