using System;
using System.Windows.Forms;
using System.Windows.Media.Media3D;
using System.Windows.Interop;
using W=System.Windows;
using M=System.Windows.Media;
using System.Runtime.InteropServices;
partial class Hud {
 bool want3D,battery3D,failed3D,acPower;
 Orbital orbital;
 string mode="Power saving";
 double nextPower;
 static bool Allowed(bool enabled,PowerLineStatus power,int tier,bool battery=false){return tier>=2 && (power==PowerLineStatus.Online?enabled:power==PowerLineStatus.Offline&&battery);}
 void PowerMode(){
  double time=motion.Elapsed.TotalSeconds;
  if(time<nextPower)return;
  nextPower=time+.4;
  ApplyPower(SystemInformation.PowerStatus.PowerLineStatus); } void ApplyPower(PowerLineStatus source){bool online=source==PowerLineStatus.Online;acPower=online;
  bool selected=online?want3D:source==PowerLineStatus.Offline&&battery3D;bool use=!suspended && !awayHidden && selected && !failed3D;
  try{
   if(use)use=Allowed(want3D,source,M.RenderCapability.Tier>>16,battery3D);
   if(use && orbital==null){heldBase=false;orbital=new Orbital();orbital.Show();}
  }catch{failed3D=true;use=false;}
  if(!use)Drop3D();
  mode=use?(online?"3D  /  AC power":"3D  /  Battery"):suspended?"Paused":selected?"Power saving  /  GPU unavailable":"Power saving";
 }
 void Drop3D(){if(orbital!=null){heldBase=false;orbital.Close();orbital=null;}}
 protected override void WndProc(ref Message msg){
  if(msg.Msg==0x218){nextPower=0;}
  base.WndProc(ref msg);
 }
 partial class Orbital:W.Window {
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
  [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int style);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
  readonly AxisAngleRotation3D[] spin=new AxisAngleRotation3D[3],pitch=new AxisAngleRotation3D[3];
  readonly M.SolidColorBrush light=new M.SolidColorBrush(M.Colors.White);
  readonly ScaleTransform3D expand=new ScaleTransform3D();
  readonly AxisAngleRotation3D ringLeanX=new AxisAngleRotation3D(new Vector3D(1,0,0),0);
  readonly AxisAngleRotation3D ringLeanY=new AxisAngleRotation3D(new Vector3D(0,1,0),0);
  W.Controls.Viewport3D completionNeuralCore;
  IntPtr hwnd;int lastX=int.MinValue,lastY,lastSide;
  static MeshGeometry3D Band(double radius,double width,double depth,int segments,double fill){
   var mesh=new MeshGeometry3D();
   for(int n=0;n<segments;n++){
    int steps=Math.Max(2,120/segments);
    for(int j=0;j<=steps;j++){
     double theta=2*Math.PI*(n+fill*j/steps)/segments;
     int b=mesh.Positions.Count;
     for(int k=0;k<4;k++){
      double r=radius+(k==0||k==3?-width:width);
      mesh.Positions.Add(new Point3D(r*Math.Cos(theta),r*Math.Sin(theta),k<2?-depth:depth));
     }
     if(j==0)continue;
     for(int k=0;k<4;k++){
      int a=b+k,c=b+(k+1)%4;
      foreach(int id in new[]{a-4,c-4,c,a-4,c,a})mesh.TriangleIndices.Add(id);
     }
    }
   }
   mesh.Freeze();return mesh;
  }
  readonly AxisAngleRotation3D[] node=new AxisAngleRotation3D[3];
  readonly M.RectangleGeometry bounds=new M.RectangleGeometry(new W.Rect(0,0,320,320)); readonly M.EllipseGeometry hole=new M.EllipseGeometry(new W.Point(160,160),43,43);
  double phase,velocity=3.15,previous;
  static double Rate(string state){
   switch(state){
    case "IDLE":return 9;
    case "ACTIVE":return 31;
    case "WORKING":return 42;
    case "CODING":return 56;
    case "RUNNING":return 78;
    case "INPUT":return 14;
    case "ERROR":return 19;
    case "OFFLINE":return 4;
    case "DONE":return 23;
    default:return 10;
   }
  }
  void Advance(string state,double dt,double idleScale=.35){
   double target=Rate(state)*(state=="IDLE"?idleScale:1);
   velocity+=(target-velocity)*(1-Math.Exp(-dt*4));
   phase+=velocity*dt;
   for(int i=0;i<3;i++){
    spin[i].Angle=(i==1?-1:1)*(phase*(1.35+i*.44)+100*(1-orbitOpen));
    pitch[i].Angle=orbitOpen*(62+19*Math.Sin(phase*.012+i*2.1));
    node[i].Angle=i*60+phase*(i==1?-.35:.45)+12*Math.Sin(phase*.01+i);
   }
  }
  public Orbital(){
   WindowStyle=W.WindowStyle.None;AllowsTransparency=true;Background=M.Brushes.Transparent;
   Topmost=true;ShowActivated=false;ShowInTaskbar=false;Focusable=false;IsHitTestVisible=false;
   Width=Height=320;ResizeMode=W.ResizeMode.NoResize;Opacity=0;
   var view=new W.Controls.Viewport3D();
   view.Clip=new M.CombinedGeometry(M.GeometryCombineMode.Exclude,bounds,hole);
   view.Camera=new PerspectiveCamera(new Point3D(0,0,400),new Vector3D(0,0,-1),new Vector3D(0,1,0),30);
   var scene=new Model3DGroup();
   var rings=new Transform3DGroup();
   rings.Children.Add(expand);
   rings.Children.Add(new RotateTransform3D(ringLeanX));
   rings.Children.Add(new RotateTransform3D(ringLeanY));
   scene.Transform=rings;
   scene.Children.Add(new AmbientLight(M.Color.FromRgb(44,48,56)));
   scene.Children.Add(new DirectionalLight(M.Colors.White,new Vector3D(-.7,-1,-.8)));
   var key=new PointLight(M.Colors.White,new Point3D(12,24,107));
   key.ConstantAttenuation=.65;key.QuadraticAttenuation=.00021;scene.Children.Add(key);

   var metal=new MaterialGroup();
   metal.Children.Add(new DiffuseMaterial(light));metal.Children.Add(new SpecularMaterial(M.Brushes.White,28));
   for(int i=0;i<3;i++){
    var layer=new Model3DGroup();
    var rot=new Transform3DGroup();
    spin[i]=new AxisAngleRotation3D(new Vector3D(0,0,1),0);
    pitch[i]=new AxisAngleRotation3D(new Vector3D(1,0,0),0);
    rot.Children.Add(new RotateTransform3D(spin[i]));rot.Children.Add(new RotateTransform3D(pitch[i]));
    node[i]=new AxisAngleRotation3D(new Vector3D(0,0,1),i*60);rot.Children.Add(new RotateTransform3D(node[i]));
    layer.Transform=rot;
    var ring=new GeometryModel3D(Band(86+i*2,.52,.38,4+i,.43),metal);
    ring.BackMaterial=metal;layer.Children.Add(ring);
    var marks=new EmissiveMaterial(light);
    var ticks=new GeometryModel3D(Band(88+i*2,.7,.23,20,.06),marks);
    ticks.BackMaterial=marks;layer.Children.Add(ticks);
    scene.Children.Add(layer);
   }
   view.Children.Add(new ModelVisual3D{Content=scene});view.Width=view.Height=320;BuildKnot();
   completionClip=new M.CombinedGeometry(M.GeometryCombineMode.Exclude,bounds,completionHole);
   var center=new W.Controls.Viewport3D{Camera=view.Camera,Width=320,Height=320,Clip=completionClip};
   center.Children.Add(new ModelVisual3D{Content=assembly});
   var layers=new W.Controls.Grid{Width=320,Height=320};
   layers.Children.Add(view);
   MakeLens();
   layers.Children.Add(new LensHost(completionLens));
   completionNeuralCore=new W.Controls.Viewport3D{Camera=view.Camera,Width=320,Height=320,
     Clip=completionHole,Visibility=W.Visibility.Collapsed};
   var completionScene=new Model3DGroup();
   completionScene.Children.Add(new AmbientLight(M.Color.FromRgb(105,105,105)));
   completionScene.Children.Add(new DirectionalLight(M.Colors.White,new Vector3D(.48,-.65,-.59)));
   completionScene.Children.Add(neuralCore);
   completionNeuralCore.Children.Add(new ModelVisual3D{Content=completionScene});
   layers.Children.Add(completionNeuralCore);
   layers.Children.Add(center);
   layers.Children.Add(new LensHost(stateEffects));
   Content=new W.Controls.Viewbox{Child=layers,Stretch=M.Stretch.Fill};
   SourceInitialized+=delegate{
    hwnd=new WindowInteropHelper(this).Handle;
    SetWindowLong(hwnd,-20,GetWindowLong(hwnd,-20)|0x20|0x8000000|0x80);
   };
  }
  double PresentationSourceDpi(){return W.PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;} public void Verify(Hud hud){
   hud.remaining=68;hud.over=true;hud.intro=false;hud.status="ACTIVE";hud.began=-2;hud.palette=null;
   hud.Render();Draw(hud);
   for(int j=0;j<90;j++)Advance("RUNNING",1.0/60);
   Console.WriteLine("Running "+velocity);
   for(int j=0;j<90;j++)Advance("IDLE",1.0/60);
   Console.WriteLine("Idle "+velocity);
   foreach(int degrees in new[]{0,48,65,72,90,135,360}){
   if(degrees==65){
    hud.status="RUNNING";hud.palette=null;hud.Render();
    effectState="RUNNING";commandAt=hud.motion.Elapsed.TotalSeconds-.81;
    deploy=1;
    for(int frame=0;frame<18;frame++){previous=hud.motion.Elapsed.TotalSeconds-.033;Draw(hud);}
   }
   if(degrees==72){
    hud.status="INPUT";hud.palette=null;hud.Render();
    for(int frame=0;frame<10;frame++){previous=hud.motion.Elapsed.TotalSeconds-.033;Draw(hud);}
   }
   if(degrees==90){effectState="DONE";effectStateAt=hud.motion.Elapsed.TotalSeconds-.49;}
   if(degrees==48||degrees==90){hud.status=degrees==48?"CODING":"DONE";completionProgress=degrees==90?1:0;hud.palette=null;hud.Render();Draw(hud);}if(degrees==135){completionProgress=0;hud.status="ERROR";hud.palette=null;hud.Render();Draw(hud);}if(degrees==360){hud.over=false;hud.scale=.4f;hud.status="IDLE";hud.palette=null;hud.Render();Draw(hud);hud.scale=1;}yaw.Angle=degrees;nod.Angle=degrees==0?0:13;roll.Angle=0;var source=(W.Controls.Viewport3D)((W.Controls.Grid)((W.Controls.Viewbox)Content).Child).Children[0];var view=new W.Controls.Viewport3D{Camera=source.Camera.Clone(),Clip=source.Clip.Clone()};view.Children.Add(new ModelVisual3D{Content=((ModelVisual3D)source.Children[0]).Content.Clone()});
   view.Measure(new W.Size(320,320));view.Arrange(new W.Rect(0,0,320,320));view.UpdateLayout();
   double dpi=1;Console.WriteLine(dpi);int px=(int)(320*dpi);var target=new M.Imaging.RenderTargetBitmap(px,px,96*dpi,96*dpi,M.PixelFormats.Pbgra32);
   target.Render(view);
   target.Render(completionLens);
   if(completionOpen>0){
    var revealed=new W.Controls.Viewport3D{Camera=source.Camera.Clone(),Clip=completionHole.Clone()};
    revealed.Children.Add(new ModelVisual3D{Content=((ModelVisual3D)completionNeuralCore.Children[0]).Content.Clone()});
    revealed.Measure(new W.Size(320,320));revealed.Arrange(new W.Rect(0,0,320,320));
    revealed.UpdateLayout();target.Render(revealed);
   }
   var top=new W.Controls.Viewport3D{Camera=source.Camera.Clone(),Clip=completionClip.Clone()};
   top.Children.Add(new ModelVisual3D{Content=assembly.Clone()});top.Measure(new W.Size(320,320));top.Arrange(new W.Rect(0,0,320,320));top.UpdateLayout();target.Render(top);target.Render(stateEffects);
   var png=new M.Imaging.PngBitmapEncoder();png.Frames.Add(M.Imaging.BitmapFrame.Create(target));
   using(var stream=new System.IO.MemoryStream()){
    png.Save(stream);stream.Position=0;
    using(var overlay=new System.Drawing.Bitmap(stream))
    using(var image=new System.Drawing.Bitmap(320,344))
    using(var g=System.Drawing.Graphics.FromImage(image)){
     g.Clear(System.Drawing.Color.FromArgb(7,10,16));g.DrawImageUnscaled(hud.surface,16,19);g.DrawImage(overlay,degrees==360?68:0,degrees==360?-67:0,320,320);
     image.Save("Glass"+degrees+".png",System.Drawing.Imaging.ImageFormat.Png);}
    }
   }
  }
  double respiration,deploy=1,orbitOpen=1;
  double sleepAmount,commandAge=double.PositiveInfinity;
  double commandAt=-100,effectStateAt;
  int commandSequenceSeen;
  string effectState;
  readonly M.DrawingVisual stateEffects=new M.DrawingVisual();
  readonly M.SolidColorBrush effectColor=new M.SolidColorBrush();
  readonly M.SolidColorBrush startupDust=White(210);
  bool effectsVisible;
  void DrawStateEffects(Hud hud,double time){
   double completionAge=time-effectStateAt;
   bool wave=hud.status=="DONE"&&completionAge>=.20&&completionAge<.94;
   bool assembly=hud.intro&&!hud.leaving&&time<1.36;
   if(!wave&&!assembly&&!effectsVisible)return;
   effectsVisible=wave||assembly;
   var tint=hud.glint;
   using(var d=stateEffects.RenderOpen()){
    var center=new W.Point(coreCenter.X,coreCenter.Y);
    if(wave){
     double travel=Stage(completionAge,.20,.94);
     double strength=Stage(completionAge,.20,.28)*(1-travel);
     effectColor.Color=M.Color.FromArgb((byte)(205*strength),tint.R,tint.G,tint.B);
     d.DrawEllipse(null,new M.Pen(effectColor,2.2-1.35*travel),center,
       (34+110*travel)*hud.scale,(34+110*travel)*hud.scale);
    }
    if(assembly){
     for(int i=0;i<28;i++){
      double gather=Stage(time,.04+(i%7)*.038,1.18+(i%7)*.02);
      double radius=(142-(i%6)*4-(55+(i%4)*7)*gather)*hud.scale;
      double angle=i*2.399963+1.25*gather;
      double strength=Stage(time,0,.24)*(1-Stage(time,.72,1.36));
      d.PushOpacity(strength*(.36+(i%4)*.19));
      d.DrawEllipse(startupDust,null,new W.Point(center.X+Math.Cos(angle)*radius,
       center.Y+Math.Sin(angle)*radius),1.0+(i%3)*.5,1.0+(i%3)*.5);
      d.Pop();
     }
    }
   }
  }
  public void Draw(Hud hud){
   double t=hud.motion.Elapsed.TotalSeconds;
   int side=(320*hud.shownSize+50)/100;
   int x=hud.Left+(int)Math.Round(hud.CenterX(hud.scale)*hud.PixelScale)-side/2;
   int y=hud.Top+(int)Math.Round(hud.CenterY(hud.scale)*hud.PixelScale)-side/2;
   if(x!=lastX||y!=lastY||side!=lastSide){SetWindowPos(hwnd,new IntPtr(-1),x,y,side,side,0x10);lastSide=side;lastX=x;lastY=y;}
   deploy=hud.Deployment(t);
   orbitOpen=Stage(deploy,.43,1);
   respiration=Math.Sin(t*(2*Math.PI/7));
   double s=(1+.02*respiration)*hud.scale*(.001+.999*orbitOpen)*(1+.045*hud.pulse);
   expand.ScaleX=expand.ScaleY=expand.ScaleZ=s;
   var c=hud.glint;var tint=M.Color.FromRgb(c.R,c.G,c.B);if(light.Color!=tint)light.Color=tint;
   double radius=70*s;
   hole.RadiusX=hole.RadiusY=radius;double topMargin=hud.fx[2]&&hud.over&&hud.remaining>=0&&hud.scale>.9f?160-111*hud.scale:0;bounds.Rect=new W.Rect(0,topMargin,320,(hud.scale>.78 && (hud.labels||hud.over||hud.status=="DONE")?160+106*hud.scale:320)-topMargin);
   double dt=Math.Min(.12,Math.Max(0,t-previous));previous=t;
   if(effectState!=hud.status){
    effectState=hud.status;effectStateAt=t;
    if(effectState=="RUNNING")commandAt=t;
   }
   int commandSequence=hud.commandSequence;
   if(commandSequence!=commandSequenceSeen){
    commandSequenceSeen=commandSequence;
    if(!hud.DemoPlaying&&hud.status!="IDLE"&&hud.status!="DONE"&&hud.status!="ERROR")commandAt=t;
   }
   commandAge=t-commandAt;
   sleepAmount+=((hud.sleeping?1:0)-sleepAmount)*(1-Math.Exp(-dt*5));
   bool reveal=hud.status=="DONE"||hud.status=="INPUT";
   completionProgress=Math.Max(0,Math.Min(1,completionProgress+(reveal?dt:-dt)/.22));
   completionOpen=Stage(completionProgress,0,1);
   UpdateParallax(hud,dt);
   UpdateLens(hud,t,dt);
   if(completionOpen>0||completionHole.RadiusX!=0)
    completionHole.RadiusX=completionHole.RadiusY=44*lensScale.ScaleX*completionOpen;
   bool revealed=completionOpen>0;
   if(revealed!=(completionNeuralCore.Visibility==W.Visibility.Visible)){
    completionSurface.Opacity=revealed?1:0;
    completionNeuralCore.Visibility=revealed?W.Visibility.Visible:W.Visibility.Collapsed;
   }
   AnimateKnot(hud,dt,t);DrawStateEffects(hud,t);Advance(hud.status,dt,hud.IdleMotionScale);
   Opacity=.87*Stage(deploy,0,.13)*hud.AwayOpacity;
  }
 }
}



















