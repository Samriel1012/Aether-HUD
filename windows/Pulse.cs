using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Windows.Media.Media3D;
using M=System.Windows.Media;
partial class Hud {
 bool[] fx={true,true,true,true,true};
 bool suspended;
 volatile int remaining=-1;
 readonly string fxPath=Path.Combine(DataDirectory(),"effects.txt");
 void LoadFx(){
  try{string values=File.ReadAllText(fxPath);if(Regex.IsMatch(values,"^[01]{5}$"))for(int i=0;i<5;i++)fx[i]=values[i]=='1';}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void SetEffect(int index,bool enabled){
  fx[index]=enabled;
  heldBase=false;
  try{File.WriteAllText(fxPath,string.Concat(Array.ConvertAll(fx,v=>v?"1":"0")));}
  catch(IOException){MessageBox.Show("Could not save visual effects.");}
  catch(UnauthorizedAccessException){MessageBox.Show("Could not save visual effects.");}
 }
 static int ContextLeft(string l){
  var m=Regex.Match(l,"\"last_token_usage\"\\s*:\\s*\\{[^}]*\"total_tokens\"\\s*:\\s*(\\d+)");
  var w=Regex.Match(l,"\"model_context_window\"\\s*:\\s*(\\d+)");
  long used,limit;
  if(!long.TryParse(m.Groups[1].Value,out used)||!long.TryParse(w.Groups[1].Value,out limit)||limit<=0)return -1;
  return (int)Math.Max(0,Math.Round(100-100.0*used/limit));
 }
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out RectangleNative rect);
 [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref Point p);
 [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,System.Text.StringBuilder s,int n);
 static bool Covers(Rectangle a,Rectangle b){
  return Math.Abs(a.Left-b.Left)<=2&&Math.Abs(a.Top-b.Top)<=2&&Math.Abs(a.Right-b.Right)<=2&&Math.Abs(a.Bottom-b.Bottom)<=2;
 }
 bool Fullscreen(IntPtr h){
  if(!fx[4]||h==IntPtr.Zero||h==GetShellWindow()||h==Handle)return false;
  RectangleNative r;Point p=Point.Empty;
  if(!GetClientRect(h,out r)||!ClientToScreen(h,ref p))return false;
  var home=restingPosition??Location;
  var screen=Screen.FromPoint(new Point(home.X+Width/2,home.Y+Height/2));
  if(!Covers(new Rectangle(p.X,p.Y,r.right,r.bottom),screen.Bounds))return false;
  var name=new System.Text.StringBuilder(128);GetClassName(h,name,128);
  return !Regex.IsMatch(name.ToString(),"^(Progman|WorkerW|Shell_TrayWnd|Shell_SecondaryTrayWnd)$");
 }
 void SuspendForScreen(bool hide){
  if(hide==suspended)return;
  suspended=hide;heldBase=false;SyncAudio();SyncPeekTab();
  if(hide){Drop3D();Hide();}
  else if(!awayHidden){nextPower=0;Show();}
 }
 void ActivityLayer(Graphics g,float t,Color ice){
  int left=remaining;
  if(fx[2]&&left>=0){
   Arc(g,Color.FromArgb(100,ice),75,1.3f,0,360);
   var col=left<=10?Color.Tomato:left<=25?Color.Gold:ice;
   if(left>0)Arc(g,col,75,1.65f,-90,3.6f*left);
   if(over&&scale>.9f){
    using(var b=new SolidBrush(Color.FromArgb(238,10,18,28)))
    using(var text=new SolidBrush(col))
    using(var font=new Font("Consolas",9,FontStyle.Bold,GraphicsUnit.Pixel))
    using(var fmt=new StringFormat{Alignment=StringAlignment.Center}){
     g.FillRectangle(b,-56,-92,112,15);
     g.DrawString("CONTEXT ~"+left+"% LEFT",font,text,0,-90,fmt);
    }
   }
  }
  if(fx[3]&&status=="ERROR"){
   for(int i=0;i<7;i++){
    float v=(t*1.7f+i*.37f)%1;
    double a=2.4*i+Math.Floor(t*1.7+i*.37)*1.74;
    float x=(float)Math.Cos(a),y=(float)Math.Sin(a),r=59+24*v;
    using(var pen=new Pen(Color.FromArgb((int)(235*(1-v)),255,213,122),1.55f)){
     g.DrawLines(pen,new PointF[]{new PointF(r*x,r*y),new PointF((r+4)*x-3*y,(r+4)*y+3*x),new PointF((r+9)*x,(r+9)*y)});
    }
   }
  }
 }
 partial class Orbital {
  readonly AxisAngleRotation3D leanX=new AxisAngleRotation3D(new Vector3D(1,0,0),0),leanY=new AxisAngleRotation3D(new Vector3D(0,1,0),0);
  readonly TranslateTransform3D[] packets=new TranslateTransform3D[18];
  readonly Model3DGroup flows=new Model3DGroup();
  double energy;
  void MakePulses(int i,Transform3DGroup strand){
   var bead=new MeshGeometry3D();
   foreach(var p in new[]{new Point3D(1,0,0),new Point3D(0,1,0),new Point3D(-1,0,0),new Point3D(0,-1,0),new Point3D(0,0,1),new Point3D(0,0,-1)})bead.Positions.Add(p);
   for(int n=0;n<4;n++)foreach(int id in new[]{n,(n+1)%4,4,(n+1)%4,n,5})bead.TriangleIndices.Add(id);
   bead.Freeze();
   for(int j=0;j<3;j++){
    double r=.7-.13*j;
    var tr=new Transform3DGroup();tr.Children.Add(new ScaleTransform3D(r,r,r));
    packets[i*3+j]=new TranslateTransform3D();tr.Children.Add(packets[i*3+j]);tr.Children.Add(strand);
    flows.Children.Add(new GeometryModel3D(bead,new EmissiveMaterial(j==0?M.Brushes.White:j==1?light:rim)){Transform=tr});
   }
  }
  double parallaxX,parallaxY;
  void UpdateParallax(Hud h,double dt){
   var pointer=System.Windows.Forms.Cursor.Position;
   double radius=82*h.PixelScale*h.scale;
   double x=(pointer.X-h.Left-h.CenterX(h.scale)*h.PixelScale)/radius;
   double y=(pointer.Y-h.Top-h.CenterY(h.scale)*h.PixelScale)/radius;
   double distance=Math.Sqrt(x*x+y*y);
   double gain=h.fx[1]?(1-Stage(distance,1.25,2.6))/Math.Sqrt(.35+x*x+y*y):0;
   if(gain==0&&parallaxX==0&&parallaxY==0)return;
   double ease=1-Math.Exp(-dt*10);
   parallaxX+=(x*gain-parallaxX)*ease;
   parallaxY+=(y*gain-parallaxY)*ease;
   if(gain==0&&Math.Abs(parallaxX)+Math.Abs(parallaxY)<.0001)parallaxX=parallaxY=0;
   leanX.Angle=-32*parallaxY;
   leanY.Angle=32*parallaxX;
   ringLeanX.Angle=14*parallaxY;
   ringLeanY.Angle=-14*parallaxX;
   coreCenter.X=160-5*h.scale*parallaxX;
   coreCenter.Y=160-5*h.scale*parallaxY;
   // At this camera distance, one world unit spans about 1.5 screen pixels.
   coreOffset.OffsetX=(coreCenter.X-160)/1.5;
   coreOffset.OffsetY=(160-coreCenter.Y)/1.5;
   completionHole.Center=new System.Windows.Point(coreCenter.X,coreCenter.Y);
  }
  void Dynamic(Hud h,double dt,double t){
   if(h.fx[3]&&h.status=="ERROR")roll.Angle+=3*Math.Sin(17*t)+1.6*Math.Sin(27*t);
   bool transfer=commandAge<.7&&h.status!="DONE"&&h.status!="INPUT"&&h.status!="ERROR";
   if(!h.fx[0]||h.status=="IDLE"||(h.status=="RUNNING"&&!transfer)){
    if(knot.Children.Contains(flows))knot.Children.Remove(flows);
    return;
   }
   if(!knot.Children.Contains(flows))knot.Children.Insert(4,flows);
   energy+=dt*(.54+velocity*.032+h.pulse);
   for(int j=0;j<18;j++){
    int i=j/3;
    double travel=transfer?Stage(commandAge,.03+(j%3)*.033,.54):energy;
    var p=Curve(i*2.17+(i%2==0?1:-1)*(travel*(1+i*.07)-.049*(j%3)));
    if(transfer){
     double inward=1-Stage(commandAge,.34,.66);
     p=new Point3D(p.X*inward,p.Y*inward,p.Z*inward);
    }
    packets[j].OffsetX=p.X;packets[j].OffsetY=p.Y;packets[j].OffsetZ=p.Z;
   }
  }
 }
}


