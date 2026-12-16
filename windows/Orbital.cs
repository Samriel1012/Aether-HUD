using System;
using System.Windows.Forms;
using System.Windows.Media.Media3D;
using System.Windows.Interop;
using W=System.Windows;
using M=System.Windows.Media;
using System.Runtime.InteropServices;
partial class Hud {
 bool want3D,battery3D,failed3D;
 Orbital orbital;
 string mode="Power saving";
 double nextPower;
 static bool Allowed(bool enabled,PowerLineStatus power,int tier,bool battery=false){return tier>=2 && (power==PowerLineStatus.Online?enabled:power==PowerLineStatus.Offline&&battery);}
 void PowerMode(){
  double time=motion.Elapsed.TotalSeconds;
  if(time<nextPower)return;
  nextPower=time+.4;
  ApplyPower(SystemInformation.PowerStatus.PowerLineStatus); } void ApplyPower(PowerLineStatus source){bool online=source==PowerLineStatus.Online;
  bool selected=online?want3D:source==PowerLineStatus.Offline&&battery3D;bool use=!suspended && selected && !failed3D;
  try{
   if(use)use=Allowed(want3D,source,M.RenderCapability.Tier>>16,battery3D);
   if(use && orbital==null){orbital=new Orbital();orbital.Show();}
  }catch{failed3D=true;use=false;}
  if(!use)Drop3D();
  mode=use?(online?"3D  /  AC power":"3D  /  Battery"):suspended?"Paused":selected?"Power saving  /  GPU unavailable":"Power saving";
 }
 void Drop3D(){if(orbital!=null){orbital.Close();orbital=null;}}
 protected override void WndProc(ref Message msg){
  if(msg.Msg==0x312 && msg.WParam.ToInt32()==148){TalkHotkey();return;} if(msg.Msg==0x218){nextPower=0;}
  base.WndProc(ref msg);
 }
 partial class Orbital:W.Window {
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
  [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int style);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
  readonly AxisAngleRotation3D[] spin=new AxisAngleRotation3D[3],pitch=new AxisAngleRotation3D[3];
  readonly M.SolidColorBrush light=new M.SolidColorBrush(M.Colors.White);
  readonly ScaleTransform3D expand=new ScaleTransform3D();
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
  readonly AxisAngleRotation3D longitude=new AxisAngleRotation3D(new Vector3D(0,1,0),0);
  readonly AxisAngleRotation3D tilt=new AxisAngleRotation3D(new Vector3D(1,0,0),0);
  readonly AxisAngleRotation3D[] node=new AxisAngleRotation3D[3];
  readonly M.SolidColorBrush grid=new M.SolidColorBrush();
  readonly M.RectangleGeometry bounds=new M.RectangleGeometry(new W.Rect(0,0,320,320)); readonly M.EllipseGeometry hole=new M.EllipseGeometry(new W.Point(160,160),43,43);
  double phase,velocity=9,previous;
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
  void Advance(string state,double dt){
   velocity+=(Rate(state)-velocity)*(1-Math.Exp(-dt*4));
   phase+=velocity*dt;
   longitude.Angle=phase;
   tilt.Angle=16+10*Math.Sin(phase*Math.PI/240);
   for(int i=0;i<3;i++){
    spin[i].Angle=(i==1?-1:1)*(phase*(1.35+i*.44)+100*(1-orbitOpen));
    pitch[i].Angle=orbitOpen*(62+19*Math.Sin(phase*.012+i*2.1));
    node[i].Angle=i*60+phase*(i==1?-.35:.45)+12*Math.Sin(phase*.01+i);
   }
  }
  void Globe(Model3DGroup scene){
   var globe=new Model3DGroup();
   var orientation=new Transform3DGroup();
   orientation.Children.Add(new RotateTransform3D(longitude));
   orientation.Children.Add(new RotateTransform3D(tilt));
   orientation.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0,0,1),-18)));
   globe.Transform=orientation;
   var shell=new MaterialGroup();
   shell.Children.Add(new DiffuseMaterial(enamel));
   shell.Children.Add(new SpecularMaterial(new M.SolidColorBrush(M.Color.FromArgb(150,220,245,255)),36));
   Material[] coats={new EmissiveMaterial(grid),shell,new EmissiveMaterial(mist)};
   double[] widths={.75,1.45,2.92};
   for(int pass=0;pass<3;pass++){
    var mat=coats[pass];
    var arc=Torus(78,widths[pass]);
    for(int i=0;i<5;i++){
     var meridian=new GeometryModel3D(arc,mat);
     meridian.Transform=new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0,1,0),i*36));
     globe.Children.Add(meridian);
    }
    for(int i=-2;i<=2;i++){
     double lat=i*Math.PI/6;
     var circle=new GeometryModel3D(Torus(78*Math.Cos(lat),widths[pass]*(i==0?1.24:1)),mat);
     var pos=new Transform3DGroup();
     pos.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1,0,0),90)));
     pos.Children.Add(new TranslateTransform3D(0,78*Math.Sin(lat),0));
     circle.Transform=pos;globe.Children.Add(circle);
    }
   }
   scene.Children.Add(globe);
  }
  readonly M.SolidColorBrush enamel=new M.SolidColorBrush(),mist=new M.SolidColorBrush();
  static MeshGeometry3D Torus(double radius,double width){
   const int count=80,sides=8;
   var mesh=new MeshGeometry3D();
   for(int j=0;j<count;j++){
    double a=j*2*Math.PI/count,x=Math.Cos(a),y=Math.Sin(a);
    for(int k=0;k<sides;k++){
     double v=k*2*Math.PI/sides;
     var normal=new Vector3D(x*Math.Cos(v),y*Math.Cos(v),Math.Sin(v));
     mesh.Normals.Add(normal);
     mesh.Positions.Add(new Point3D(x*radius,y*radius,0)+normal*width);
     int p=j*sides+k,q=j*sides+(k+1)%sides,r=(p+sides)%(sides*count),s=(q+sides)%(sides*count);
     foreach(int id in new[]{p,r,q,q,r,s})mesh.TriangleIndices.Add(id);
    }
   }
   mesh.Freeze();return mesh;
  }
  public Orbital(){
   WindowStyle=W.WindowStyle.None;AllowsTransparency=true;Background=M.Brushes.Transparent;
   Topmost=true;ShowActivated=false;ShowInTaskbar=false;Focusable=false;IsHitTestVisible=false;
   Width=Height=320;ResizeMode=W.ResizeMode.NoResize;Opacity=0;
   var view=new W.Controls.Viewport3D();
   view.Clip=new M.CombinedGeometry(M.GeometryCombineMode.Exclude,bounds,hole);
   view.Camera=new PerspectiveCamera(new Point3D(0,0,400),new Vector3D(0,0,-1),new Vector3D(0,1,0),30);
   var scene=new Model3DGroup();scene.Transform=expand;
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
   var center=new W.Controls.Viewport3D{Camera=view.Camera,Width=320,Height=320};
   center.Children.Add(new ModelVisual3D{Content=assembly});
   var layers=new W.Controls.Grid{Width=320,Height=320};layers.Children.Add(view);layers.Children.Add(center);MakeLens();layers.Children.Add(new LensHost(coreDrawing));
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
   foreach(int degrees in new[]{0,48,90,135,360}){if(degrees==48||degrees==90){hud.status=degrees==48?"CODING":"DONE";hud.palette=null;hud.Render();Draw(hud);}if(degrees==135){hud.status="ERROR";hud.palette=null;hud.Render();Draw(hud);}if(degrees==360){hud.over=false;hud.scale=.4f;hud.status="IDLE";hud.palette=null;hud.Render();Draw(hud);hud.scale=1;}yaw.Angle=degrees;nod.Angle=degrees==0?0:13;roll.Angle=0;var source=(W.Controls.Viewport3D)((W.Controls.Grid)((W.Controls.Viewbox)Content).Child).Children[0];var view=new W.Controls.Viewport3D{Camera=source.Camera.Clone(),Clip=source.Clip.Clone()};view.Children.Add(new ModelVisual3D{Content=((ModelVisual3D)source.Children[0]).Content.Clone()});
   view.Measure(new W.Size(320,320));view.Arrange(new W.Rect(0,0,320,320));view.UpdateLayout();
   double dpi=1;Console.WriteLine(dpi);int px=(int)(320*dpi);var target=new M.Imaging.RenderTargetBitmap(px,px,96*dpi,96*dpi,M.PixelFormats.Pbgra32);
   target.Render(view);
   var top=new W.Controls.Viewport3D{Camera=source.Camera.Clone()};
   top.Children.Add(new ModelVisual3D{Content=assembly.Clone()});top.Measure(new W.Size(320,320));top.Arrange(new W.Rect(0,0,320,320));top.UpdateLayout();target.Render(top);target.Render(coreDrawing);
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
   UpdateLens(hud,t,dt);AnimateKnot(hud,dt,t);Advance(hud.status,dt);
   Opacity=.87*Stage(deploy,0,.13);
  }
 }
}



















