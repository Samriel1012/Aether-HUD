using System;
using System.Drawing;
using System.Runtime.InteropServices;
partial class Hud {
 [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In,Out] long[] data);
 long oldIdle,oldTotal;
 long[] memory=new long[8];
 double nextSample,started;
 string cpu="--",ram="--",lastStatus="";
 bool over;
 void Stats(){
  if(lastStatus!=status){lastStatus=status;started=motion.Elapsed.TotalSeconds;}
  if(!details||motion.Elapsed.TotalSeconds<nextSample)return;
  nextSample=motion.Elapsed.TotalSeconds+1;
  long idle,k,u;
  if(GetSystemTimes(out idle,out k,out u)){
   long total=k+u;
   if(oldTotal!=0&&total>oldTotal)cpu=Math.Round(100-100.0*(idle-oldIdle)/(total-oldTotal))+"%";
   oldIdle=idle;oldTotal=total;
  }
  memory[0]=64;
  if(GlobalMemoryStatusEx(memory))ram=(memory[0]>>32)+"%";
 }
 void Dashboard(Graphics g,Color ice){
  var span=TimeSpan.FromSeconds(motion.Elapsed.TotalSeconds-started);
  using(var bg=new SolidBrush(Color.FromArgb(245,17,19,22)))
  using(var font=new Font("Consolas",10,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(ice))
  using(var fmt=new StringFormat{Alignment=StringAlignment.Center}){
   g.FillRectangle(bg,-70,72,140,33);
   using(var title=StatusTitleBrush(new RectangleF(-64,74,128,16),ice))
   g.DrawString(status+"   "+(int)span.TotalMinutes+":"+span.Seconds.ToString("00"),font,title,0,74,fmt);
   g.DrawString("CPU "+cpu+"   RAM "+ram,font,brush,0,88,fmt);
  }
 }
 void Launch(Graphics g,float time,Color ice){
  float f=Math.Min(1,time/1.2f);
  float remain=(1-f)*(1-f);
  using(var dots=new SolidBrush(Color.FromArgb((int)(255*(1-f*f)),ice))){
   var pts=logo.PathPoints;
   for(int i=0;i<112;i++){
    PointF pt=pts[(i*317)%pts.Length];
    double a=i*2.4+remain*2;
    float r=remain*(50+i%30);
    float x=(pt.X-12)*2*(1-remain)+r*(float)Math.Cos(a);
    float y=(pt.Y-12)*2*(1-remain)+r*(float)Math.Sin(a);
    g.FillEllipse(dots,x-1,y-1,2,2);
   }
  }
  float q=(time-1)/.85f;
  if(q>0 && q<1)Arc(g,Color.FromArgb((int)(230*(1-q)),ice),8+64*q,1.4f,0,360);
 }
 void MusicRing(Graphics g,Color ice){
  float m=bass.mid,h=bass.high;
  if(Math.Max(pulse,Math.Max(m,h))<.02)return;
  using(var p=new Pen(ice,1.35f)){
   var s=g.Save();
   for(int i=0;i<60;i++){
    int j=i%20;float v=j<7?pulse:j<14?m:h;
    float len=v*(4+6*(float)Math.Abs(Math.Sin(j*.46)));
    g.DrawLine(p,0,-72,0,-72-len);g.RotateTransform(6);
   }
   g.Restore(s);
  }
 }
}
