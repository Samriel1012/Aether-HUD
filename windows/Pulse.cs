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
 readonly string fxPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"effects.txt");
 void SetupFx(){
  try{string values=File.ReadAllText(fxPath);if(Regex.IsMatch(values,"^[01]{5}$"))for(int i=0;i<5;i++)fx[i]=values[i]=='1';}catch(IOException){}catch(UnauthorizedAccessException){}
  var menu=new MenuItem("Effects and visibility");
  string[] names={"Energy pulses (3D)","Cursor tilt (3D)","Remaining context","Error sparks","Hide in fullscreen"};
  for(int j=0;j<names.Length;j++){
   int k=j;var item=new MenuItem(names[k]){Checked=fx[k]};
   item.Click+=delegate{
    item.Checked=fx[k]=!fx[k];heldBase=false;
    try{File.WriteAllText(fxPath,string.Concat(Array.ConvertAll(fx,v=>v?"1":"0")));}catch(IOException){}catch(UnauthorizedAccessException){}
   };
   menu.MenuItems.Add(item);
  }
  icon.ContextMenu.MenuItems.Add(menu);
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
  if(!Covers(new Rectangle(p.X,p.Y,r.right,r.bottom),Screen.FromPoint(new Point(Left+Width/2,Top+Height/2)).Bounds))return false;
  var name=new System.Text.StringBuilder(128);GetClassName(h,name,128);
  return !Regex.IsMatch(name.ToString(),"^(Progman|WorkerW|Shell_TrayWnd|Shell_SecondaryTrayWnd)$");
 }
 void SuspendForScreen(bool hide){
  if(hide==suspended)return;
  suspended=hide;heldBase=false;SyncAudio();
  if(hide){Drop3D();Hide();}
  else{nextPower=0;Show();}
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
  void Dynamic(Hud h,double dt,double t){
   var point=System.Windows.Forms.Cursor.Position;
   double x=point.X-h.Left-h.CenterX(h.scale)*h.PixelScale,y=point.Y-h.Top-h.CenterY(h.scale)*h.PixelScale;
   double gain=h.fx[1]?11/Math.Sqrt(220*220+x*x+y*y):0;
   double ease=1-Math.Exp(-dt*6);
   leanX.Angle+=(-y*gain-leanX.Angle)*ease;leanY.Angle+=(x*gain-leanY.Angle)*ease;
   if(h.fx[3]&&h.status=="ERROR")roll.Angle+=3*Math.Sin(17*t)+1.6*Math.Sin(27*t);
   if(!h.fx[0]){if(knot.Children.Contains(flows))knot.Children.Remove(flows);return;}
   if(!knot.Children.Contains(flows))knot.Children.Insert(4,flows);
   energy+=dt*(.54+velocity*.032+h.pulse);
   for(int j=0;j<18;j++){
    int i=j/3;
    var p=Curve(i*2.17+(i%2==0?1:-1)*(energy*(1+i*.07)-.049*(j%3)));
    packets[j].OffsetX=p.X;packets[j].OffsetY=p.Y;packets[j].OffsetZ=p.Z;
   }
  }
 }
}


