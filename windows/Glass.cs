using System;
using System.Windows.Media.Media3D;
using W=System.Windows;
using M=System.Windows.Media;
using System.Collections.Generic;
partial class Hud{
 partial class Orbital{
  readonly AxisAngleRotation3D yaw=new AxisAngleRotation3D(new Vector3D(0,1,0),0),nod=new AxisAngleRotation3D(new Vector3D(1,0,0),0),roll=new AxisAngleRotation3D(new Vector3D(0,0,1),0);
  readonly ScaleTransform3D knotSize=new ScaleTransform3D();
  readonly ScaleTransform3D[] unfold=new ScaleTransform3D[6];
  readonly M.SolidColorBrush plasma=new M.SolidColorBrush(),glass=new M.SolidColorBrush(),rim=new M.SolidColorBrush();
  readonly Model3DGroup knot=new Model3DGroup();
  double travel,turnSpeed=1;
  readonly AxisAngleRotation3D[] twist=new AxisAngleRotation3D[6];
  static Point3D Curve(double u){
   double az=u+.24*Math.Sin(4*u+.7);
   double el=.69*Math.Sin(3*u)+.27*Math.Sin(5*u+1.3);
   double r=10.1+1.38*Math.Sin(4*u-1.1)+.49*Math.Cos(7*u);
   return new Point3D(r*Math.Cos(el)*Math.Cos(az),r*Math.Cos(el)*Math.Sin(az),r*Math.Sin(el));
  }
  static MeshGeometry3D Tube(double radius,int sides){
   const int count=152;
   var mesh=new MeshGeometry3D();
   for(int j=0;j<count;j++){
    double u=j*2*Math.PI/count;
    var pt=Curve(u);
    var t=Curve(u+.001)-Curve(u-.001);t.Normalize();
    var n=Vector3D.CrossProduct(t,(Vector3D)pt);n.Normalize();
    var b=Vector3D.CrossProduct(t,n);
    for(int k=0;k<sides;k++){
     double a=k*2*Math.PI/sides;
     var norm=n*Math.Cos(a)+b*Math.Sin(a);
     mesh.Positions.Add(pt+norm*radius);mesh.Normals.Add(norm);
     int p=j*sides+k,q=j*sides+(k+1)%sides,r=(p+sides)%(count*sides),s=(q+sides)%(count*sides);
     foreach(int id in new[]{p,q,r,r,q,s})mesh.TriangleIndices.Add(id);
    }
   }
   mesh.Freeze();return mesh;
  }
  readonly M.SolidColorBrush halo=new M.SolidColorBrush();
  void BuildKnot(){
   var root=new Transform3DGroup();root.Children.Add(knotSize);
   foreach(var r in new[]{yaw,nod,roll,leanX,leanY})root.Children.Add(new RotateTransform3D(r));
   knot.Transform=root;
   knot.Children.Add(new AmbientLight(M.Color.FromRgb(24,28,35)));
   knot.Children.Add(new PointLight(M.Colors.White,new Point3D(1,3,15)){ConstantAttenuation=.42,QuadraticAttenuation=.006});
   knot.Children.Add(new DirectionalLight(M.Color.FromRgb(52,73,95),new Vector3D(.75,.5,-.4)));
   var inner=new MaterialGroup();inner.Children.Add(new EmissiveMaterial(plasma));inner.Children.Add(new DiffuseMaterial(rim));
   var outer=new MaterialGroup();outer.Children.Add(new DiffuseMaterial(glass));outer.Children.Add(new SpecularMaterial(M.Brushes.White,45));
   var core=Tube(.145,6);var shell=Tube(.29,10);var glow=Tube(.52,6);var bloom=new EmissiveMaterial(halo);var halos=new Model3DGroup();
   var cores=new Model3DGroup();var shells=new Model3DGroup();
   for(int j=0;j<6;j++){
    var tr=new Transform3DGroup();
    unfold[j]=new ScaleTransform3D();tr.Children.Add(unfold[j]);
    twist[j]=new AxisAngleRotation3D(new Vector3D(0,0,1),j*47);
    tr.Children.Add(new RotateTransform3D(twist[j]));
    tr.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1,0,0),29+j*26)));
    tr.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0,1,0),j*61)));
    MakePulses(j,tr);cores.Children.Add(new GeometryModel3D(core,inner){Transform=tr});
    shells.Children.Add(new GeometryModel3D(shell,outer){Transform=tr});
    halos.Children.Add(new GeometryModel3D(glow,bloom){Transform=tr});
   }
   knot.Children.Add(cores);knot.Children.Add(shells);knot.Children.Add(halos);
  }
  void AnimateKnot(Hud h,double dt,double t){
   turnSpeed+=(h.spin*(.78+Math.Min(velocity,78)/41)-turnSpeed)*(1-Math.Exp(-dt*5));
   travel+=dt*turnSpeed;
   double a=travel*Math.PI/12;
   yaw.Angle=travel*15-16*Math.Sin(a*2);
   nod.Angle=23*Math.Sin(a*.77);
   roll.Angle=travel*7.5;
   double beat=h.recording||h.status=="IDLE"?h.pulse:0;
   double size=6.14*h.scale*(1+.06*respiration+.13*beat);
   double bounce=h.recording?beat*.16*Math.Sin(t*15):0;knotSize.ScaleX=size*(1-bounce);knotSize.ScaleY=size*(1+bounce);knotSize.ScaleZ=size;
   for(int i=0;i<6;i++){
    double start=.13+i*.049;
    double u=Stage(deploy,start,start+.48);
    double radius=.001+.999*u+.045*(u-Stage(deploy,start+.48,start+.60));
    var strand=unfold[i];
    if(strand.ScaleX!=radius)strand.ScaleX=strand.ScaleY=strand.ScaleZ=radius;
    twist[i].Angle=i*47+(i%2==0?1:-1)*(travel*(4.5+i*.72)+125*(1-u))+17*Math.Sin(travel*.45+i*1.4);
   }
   Dynamic(h,dt,t);var c=h.tone;var l=h.glint;
   double power=.31+.23*beat+.05*respiration+.2*(Stage(deploy,.15,.42)-Stage(deploy,.42,.88));
   plasma.Color=M.Color.FromRgb((byte)(l.R*power),(byte)(l.G*power),(byte)(l.B*power));
   halo.Color=M.Color.FromArgb((byte)(42+36*beat),c.R,c.G,c.B);glass.Color=M.Color.FromArgb(93,c.R,c.G,c.B);
   rim.Color=M.Color.FromRgb(c.R,c.G,c.B);
  }
 }
}









