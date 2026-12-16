using System.Windows.Media.Media3D;
using System;
using W=System.Windows;
using M=System.Windows.Media;
partial class Hud{
 partial class Orbital{
  readonly M.DrawingVisual coreDrawing=new M.DrawingVisual();
  sealed class LensHost:W.FrameworkElement{
   readonly M.DrawingVisual visual;
   public LensHost(M.DrawingVisual v){visual=v;AddVisualChild(v);}
   protected override int VisualChildrenCount{get{return 1;}}
   protected override M.Visual GetVisualChild(int index){return visual;}
  }
  readonly M.SolidColorBrush edge=new M.SolidColorBrush();
  readonly M.SolidColorBrush hot=new M.SolidColorBrush();
  readonly M.RadialGradientBrush lens=new M.RadialGradientBrush();
  readonly M.RadialGradientBrush shine=new M.RadialGradientBrush();
  readonly M.RotateTransform wheel=new M.RotateTransform();
  readonly M.ScaleTransform lensScale=new M.ScaleTransform();
  readonly M.ScaleTransform breath=new M.ScaleTransform();
  readonly M.DrawingGroup symbol=new M.DrawingGroup();
  int lastTone,lastGlint;
  bool tinted;
  string lastGlyph;
  double cycle;
  static M.Color Alpha(M.Color color,byte a){color.A=a;return color;}
  readonly M.TranslateTransform reflection=new M.TranslateTransform();
  readonly M.RotateTransform rimTurn=new M.RotateTransform();
  static M.SolidColorBrush White(byte a){return new M.SolidColorBrush(M.Color.FromArgb(a,255,255,255));}
  static M.LinearGradientBrush Alloy(){
   var b=new M.LinearGradientBrush{StartPoint=new W.Point(.18,0),EndPoint=new W.Point(.82,1)};
   byte[] light={38,214,77,17,48,13,84,195,32};
   for(int i=0;i<light.Length;i++){
    byte v=light[i];b.GradientStops.Add(new M.GradientStop(M.Color.FromRgb((byte)(v*.84),(byte)(v*.94),v),i/8.0));
   }
   return b;
  }
  readonly Model3DGroup assembly=new Model3DGroup();
  readonly ScaleTransform3D size3D=new ScaleTransform3D();
  readonly M.DrawingGroup surface=new M.DrawingGroup();
  void MakeLens(){
   // Project the lens artwork onto a hemisphere facing the camera.
   var mesh=new MeshGeometry3D();
   for(int r=0;r<=16;r++){
    double a=r*Math.PI/32;
    for(int i=0;i<48;i++){
     double b=i*Math.PI/24,x=Math.Sin(a)*Math.Cos(b),y=Math.Sin(a)*Math.Sin(b);
     mesh.Positions.Add(new Point3D(28*x,28*y,28*Math.Cos(a)));
     mesh.TextureCoordinates.Add(new W.Point(.5+x*.5,.5-y*.5));
     if(r==0)continue;
     int p=r*48+i,q=r*48+(i+1)%48;
     mesh.TriangleIndices.Add(p-48);mesh.TriangleIndices.Add(p);mesh.TriangleIndices.Add(q);
     mesh.TriangleIndices.Add(q);mesh.TriangleIndices.Add(q-48);mesh.TriangleIndices.Add(p-48);
    }
   }
   mesh.Freeze();
   var map=new M.DrawingBrush(surface);
   var material=new MaterialGroup();material.Children.Add(new DiffuseMaterial(M.Brushes.Black));material.Children.Add(new EmissiveMaterial(map)); assembly.Children.Add(new GeometryModel3D(mesh,material){Transform=size3D});
   assembly.Children.Add(knot);
   lens.GradientOrigin=new W.Point(.4,.31);
   lens.GradientStops.Add(new M.GradientStop(M.Colors.Black,0));
   lens.GradientStops.Add(new M.GradientStop(M.Color.FromRgb(3,7,16),.54));
   lens.GradientStops.Add(new M.GradientStop(M.Colors.Black,.81));
   lens.GradientStops.Add(new M.GradientStop(M.Colors.Black,.95));
   lens.GradientStops.Add(new M.GradientStop(M.Color.FromRgb(9,16,24),1));
   shine.GradientStops.Add(new M.GradientStop(M.Colors.White,0));
   shine.GradientStops.Add(new M.GradientStop(M.Colors.Cyan,.32));
   shine.GradientStops.Add(new M.GradientStop(M.Colors.Transparent,1));
   var o=new W.Point();
   using(var d=coreDrawing.RenderOpen()){
    d.PushTransform(new M.TranslateTransform(160,160));d.PushTransform(lensScale);
    var shade=new M.RadialGradientBrush(M.Color.FromArgb(198,2,6,14),M.Color.FromArgb(0,2,6,14));
    d.DrawEllipse(shade,null,o,24,24);
    d.PushTransform(breath);d.DrawDrawing(symbol);d.Pop();
    d.Pop();d.Pop();
   }
   using(var d=surface.Open()){

    d.DrawEllipse(M.Brushes.Black,new M.Pen(edge,1.1),new W.Point(0,2),42,42);
    d.PushTransform(rimTurn);
    d.DrawEllipse(Alloy(),new M.Pen(White(95),.7),o,42,42);
    d.DrawEllipse(M.Brushes.Black,null,o,38,38);
    d.Pop();
    d.PushTransform(wheel);
    for(int i=0;i<36;i++){
     d.PushTransform(new M.RotateTransform(i*10));
     d.DrawLine(new M.Pen(i%6==0?hot:edge,i%6==0?2.4:1),new W.Point(0,35),new W.Point(0,i%6==0?39:37));
     if(i%6==0)d.DrawGeometry(null,new M.Pen(edge,1.6),M.Geometry.Parse("M 4,-34 A 34,34 0 0 1 24,-24"));
     d.Pop();
    }
    d.Pop();
    d.DrawEllipse(lens,new M.Pen(hot,.8),o,32,32);
    d.DrawEllipse(workLight,null,o,32,32);
    d.PushClip(new M.EllipseGeometry(o,31,31));
    d.PushTransform(reflection);
    var sheen=new M.LinearGradientBrush(M.Color.FromArgb(168,255,255,255),M.Color.FromArgb(0,180,229,255),78);
    d.DrawGeometry(sheen,null,M.Geometry.Parse("M -29,-4 C -27,-34 9,-39 25,-16 C 9,-20 -9,-1 -29,-4 Z"));
    d.DrawGeometry(null,new M.Pen(White(210),1.6),M.Geometry.Parse("M -23,-15 Q -17,-25 -6,-26"));
    d.DrawEllipse(White(238),null,new W.Point(-18,-20),1.7,1.3);
    d.Pop();d.Pop();
    d.DrawGeometry(null,new M.Pen(White(134),1.2),M.Geometry.Parse("M 4,29 Q 20,27 26,13"));
   }
  }
  readonly M.RadialGradientBrush workLight=new M.RadialGradientBrush(M.Colors.Transparent,M.Colors.White){Opacity=0};
  double workPhase,workLevel,workRate;
  double WorkPulse(string state,double dt){
   double hz=state=="ACTIVE"?.68:state=="WORKING"?.84:state=="CODING"?1:state=="RUNNING"?1.16:0;
   if(hz==0&&workLevel<.002){workLevel=workPhase=workRate=0;return 0;}
   if(workRate==0)workRate=hz;
   if(hz>0)workRate+=(hz-workRate)*(1-Math.Exp(-6*dt));
   workLevel+=((hz>0?1:0)-workLevel)*(1-Math.Exp(-10*dt));
   workPhase=(workPhase+workRate*dt)%1;
   double wave=.5-.5*Math.Cos(2*Math.PI*workPhase);
   return workLevel*wave*wave;
  }
  void UpdateLens(Hud h,double t,double dt){
   cycle+=dt*(1+velocity*.055);
   double signal=WorkPulse(h.status,dt)*Stage(deploy,.55,1);
   if(workLight.Opacity!=.26*signal)workLight.Opacity=.26*signal;
   double s=(1+.105*signal)*(1+.03*respiration)*h.scale*(.001+.999*Stage(deploy,0,.24)+.08*(Stage(deploy,.1,.23)-Stage(deploy,.23,.38)))*(h.scale<1?1+.45*(1-h.scale):1);
   size3D.ScaleX=size3D.ScaleY=size3D.ScaleZ=s; lensScale.ScaleX=lensScale.ScaleY=s;
   wheel.Angle=phase*1.6;
   double wave=.5+.5*Math.Sin(cycle);
   double v=.92+.15*wave+.15*h.pulse;
   breath.ScaleX=breath.ScaleY=v;
   var c=h.tone;var l=h.glint;
   if(!tinted||c.ToArgb()!=lastTone||l.ToArgb()!=lastGlint){
    tinted=true;lastTone=c.ToArgb();lastGlint=l.ToArgb();
    edge.Color=M.Color.FromRgb(c.R,c.G,c.B);
   hot.Color=M.Color.FromRgb(l.R,l.G,l.B);
   shine.GradientStops[1].Color=Alpha(edge.Color,210);
   shine.GradientStops[2].Color=Alpha(edge.Color,0);
   lens.GradientStops[0].Color=Alpha(M.Color.FromRgb((byte)(c.R*.3),(byte)(c.G*.3),(byte)(c.B*.3)),255);
   lens.GradientStops[2].Color=M.Color.FromRgb((byte)(c.R*.32),(byte)(c.G*.32),(byte)(c.B*.32));
   lens.GradientStops[3].Color=edge.Color;
   }
   rimTurn.Angle=12*Math.Sin(cycle*.39);
   reflection.X=3*Math.Sin(cycle*.49);reflection.Y=1.6*Math.Cos(cycle*.44);
   lens.GradientOrigin=new W.Point(.4+reflection.X*.019,.31+reflection.Y*.016);
   if(lastGlyph==h.status)return;
   lastGlyph=h.status;
   using(var d=symbol.Open()){
    var pen=new M.Pen(M.Brushes.White,3.1){StartLineCap=M.PenLineCap.Round,EndLineCap=M.PenLineCap.Round,LineJoin=M.PenLineJoin.Round};
    string path=null;
    switch(h.status){
     case "LISTEN":path="M -12,-3 L -12,3 M -6,-7 L -6,7 M 0,-12 L 0,12 M 6,-7 L 6,7 M 12,-3 L 12,3";break;case "CODING":path="M -8,-7 L -15,0 -8,7 M 8,-7 L 15,0 8,7 M 3,-11 L -3,11";break;
     case "RUNNING":path="M -12,-9 L -3,0 -12,9 M 1,9 L 13,9";break;
     case "DONE":path="M -12,0 L -4,8 12,-9";break;
     case "INPUT":path="M -5,-9 L -5,9 M 5,-9 L 5,9";break;
     case "ERROR":path="M 0,-11 L 0,3 M 0,10 L 0,11";break;
     case "OFFLINE":path="M -9,-9 L 9,9 M 9,-9 L -9,9";break;
     case "IDLE":
      d.DrawEllipse(shine,null,new W.Point(),23,23);
      d.DrawEllipse(M.Brushes.White,null,new W.Point(),4,4);
      d.DrawEllipse(null,new M.Pen(hot,1),new W.Point(),13,13);break;
     default:
      for(int i=-1;i<=1;i++)d.DrawEllipse(M.Brushes.White,null,new W.Point(i*10,0),2.8,2.8);break;
    }
    if(path!=null)d.DrawGeometry(null,pen,M.Geometry.Parse(path));
   }
  }
 }
}






