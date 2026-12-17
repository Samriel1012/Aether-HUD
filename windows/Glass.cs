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
  static MeshGeometry3D Tube(double radius,int sides,int count){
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
  static readonly Lazy<MeshGeometry3D[]> fullStrands=new Lazy<MeshGeometry3D[]>(
    ()=>new[]{Tube(.145,6,128),Tube(.29,8,128),Tube(.52,5,128)});
  static readonly Lazy<MeshGeometry3D[]> smallStrands=new Lazy<MeshGeometry3D[]>(
    ()=>new[]{Tube(.145,4,72),Tube(.29,6,72),Tube(.52,4,72)});
  readonly GeometryModel3D[,] strandModels=new GeometryModel3D[6,3];
  bool smallMeshes;
  void SetStrandDetail(float scale){
   bool compact=smallMeshes?scale<.69f:scale<.63f;
   if(compact==smallMeshes)return;
   smallMeshes=compact;
   var mesh=compact?smallStrands.Value:fullStrands.Value;
   for(int i=0;i<6;i++)
    for(int j=0;j<3;j++)strandModels[i,j].Geometry=mesh[j];
  }
  void BuildKnot(){
   var root=new Transform3DGroup();root.Children.Add(knotSize);
   foreach(var r in new[]{yaw,nod,roll,leanX,leanY})root.Children.Add(new RotateTransform3D(r));
   knot.Transform=root;
   knot.Children.Add(new AmbientLight(M.Color.FromRgb(24,28,35)));
   knot.Children.Add(new PointLight(M.Colors.White,new Point3D(1,3,15)){ConstantAttenuation=.42,QuadraticAttenuation=.006});
   knot.Children.Add(new DirectionalLight(M.Color.FromRgb(52,73,95),new Vector3D(.75,.5,-.4)));
   var inner=new MaterialGroup();inner.Children.Add(new EmissiveMaterial(plasma));inner.Children.Add(new DiffuseMaterial(rim));
   var outer=new MaterialGroup();outer.Children.Add(new DiffuseMaterial(glass));outer.Children.Add(new SpecularMaterial(M.Brushes.White,45));
   var mesh=fullStrands.Value;var bloom=new EmissiveMaterial(halo);var halos=new Model3DGroup();
   var cores=new Model3DGroup();var shells=new Model3DGroup();
   for(int j=0;j<6;j++){
    var tr=new Transform3DGroup();
    unfold[j]=new ScaleTransform3D();tr.Children.Add(unfold[j]);
    twist[j]=new AxisAngleRotation3D(new Vector3D(0,0,1),j*47);
    tr.Children.Add(new RotateTransform3D(twist[j]));
    tr.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1,0,0),29+j*26)));
    tr.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0,1,0),j*61)));
    MakePulses(j,tr);
    strandModels[j,0]=new GeometryModel3D(mesh[0],inner){Transform=tr};
    strandModels[j,1]=new GeometryModel3D(mesh[1],outer){Transform=tr};
    strandModels[j,2]=new GeometryModel3D(mesh[2],bloom){Transform=tr};
    cores.Children.Add(strandModels[j,0]);shells.Children.Add(strandModels[j,1]);halos.Children.Add(strandModels[j,2]);
   }
   knot.Children.Add(cores);knot.Children.Add(shells);knot.Children.Add(halos);
  }
  readonly Random idleRandom=new Random();
  double nextIdleMotion, idleMotionStart, idleMotionStrength;
  int idleMotion=-1;
  void UpdateIdleMotion(Hud h,double dt,double t){
   bool quiet=h.status=="IDLE"&&!h.sleeping&&!h.leaving&&h.scale>.98f&&deploy>=1&&h.pulse<.035;
   if(!quiet)nextIdleMotion=0;
   else if(nextIdleMotion==0)nextIdleMotion=t+16+idleRandom.NextDouble()*18;
   else if(t>=nextIdleMotion){
    idleMotion=idleMotion<0?idleRandom.Next(3):(idleMotion+1+idleRandom.Next(2))%3;
    idleMotionStart=t;
    nextIdleMotion=t+22+idleRandom.NextDouble()*23;
   }
   idleMotionStrength+=((quiet?1:0)-idleMotionStrength)*(1-Math.Exp(-9*dt));
  }
  void AnimateKnot(Hud h,double dt,double t){
   SetStrandDetail(h.scale);
   UpdateIdleMotion(h,dt,t);
   double progress=(t-idleMotionStart)/3.6;
   double envelope=idleMotion>=0&&progress<1?Math.Pow(Math.Sin(Math.PI*progress),2)*idleMotionStrength:0;
   double tilt=idleMotion==0?envelope:0;
   double ripple=idleMotion==1?envelope:0;
   double flare=idleMotion==2?envelope:0;

   turnSpeed+=(h.spin*(.78+Math.Min(velocity,78)/41)*(h.status=="IDLE"?h.IdleMotionScale:1)-turnSpeed)*(1-Math.Exp(-dt*5));
   travel+=dt*turnSpeed;
   double a=travel*Math.PI/12;
   yaw.Angle=travel*15-16*Math.Sin(a*2);
   nod.Angle=23*Math.Sin(a*.77)+52*tilt;
   roll.Angle=travel*7.5-26*tilt;
   double beat=h.status=="IDLE"?h.pulse:0;
   double size=6.14*h.scale*(1+.06*respiration+.13*beat)*(1-.24*sleepAmount);
   knotSize.ScaleX=knotSize.ScaleY=knotSize.ScaleZ=size;
   for(int i=0;i<6;i++){
    double start=.13+i*.049;
    double u=Stage(deploy,start,start+.48);
    double radius=.001+.999*u+.045*(u-Stage(deploy,start+.48,start+.60));
    radius+=(h.status=="INPUT"?.19:.08)*completionOpen+.17*ripple*Math.Sin(progress*2*Math.PI-i*Math.PI/3);
    var strand=unfold[i];
    if(strand.ScaleX!=radius)strand.ScaleX=strand.ScaleY=strand.ScaleZ=radius;
    twist[i].Angle=i*47+(i%2==0?1:-1)*(travel*(4.5+i*.72)+125*(1-u))+17*Math.Sin(travel*.45+i*1.4);
   }
   Dynamic(h,dt,t);var c=h.tone;var l=h.glint;
   double power=.31+.25*flare+.23*beat+.05*respiration+.2*(Stage(deploy,.15,.42)-Stage(deploy,.42,.88));
   var emission=M.Color.FromRgb((byte)(l.R*power),(byte)(l.G*power),(byte)(l.B*power));
   if(plasma.Color!=emission)plasma.Color=emission;
   var bloom=M.Color.FromArgb((byte)(42+88*flare+36*beat),c.R,c.G,c.B);
   if(halo.Color!=bloom)halo.Color=bloom;
   var tint=M.Color.FromRgb(c.R,c.G,c.B);
   if(rim.Color!=tint){
    glass.Color=M.Color.FromArgb(93,c.R,c.G,c.B);
    rim.Color=tint;
   }
  }
 }
}









