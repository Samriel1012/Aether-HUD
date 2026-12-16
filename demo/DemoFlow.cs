using System;
using System.Drawing;
using System.Drawing.Imaging;
partial class Hud {
 Color tone,glint,shade,startTone,startGlint,startShade;
 string palette;
 double began,speed=13,phaseTime;
 static Color Blend(Color x,Color y,double t){
  return Color.FromArgb((int)Math.Round(x.A+(y.A-x.A)*t),(int)Math.Round(x.R+(y.R-x.R)*t),(int)Math.Round(x.G+(y.G-x.G)*t),(int)Math.Round(x.B+(y.B-x.B)*t));
 }
 void Ease(double now,ref Color c,ref Color ice,ref Color dark){
  if(palette!=status){
   began=palette==null?now-1:now;
   startTone=tone;startGlint=glint;startShade=shade;palette=status;
  }
  double u=Math.Max(0,Math.Min(1,(now-began)/.62));u=u*u*(3-2*u);
  tone=c=Blend(startTone,c,u);glint=ice=Blend(startGlint,ice,u);shade=dark=Blend(startShade,dark,u);
 }
 readonly System.Collections.Generic.Dictionary<Bitmap,Bitmap> colors=new System.Collections.Generic.Dictionary<Bitmap,Bitmap>();
 void TintLayer(Graphics g,Bitmap layer,int pos,int width,Color a,Color b){
  Bitmap cached;
  if(demoTime-began<.62){
   if(colors.TryGetValue(layer,out cached)){colors.Remove(layer);cached.Dispose();}
   ApplyTint(g,layer,pos,width,a,b);return;
  }
  if(!colors.TryGetValue(layer,out cached)||!object.Equals(cached.Tag,a)){
   if(cached!=null)cached.Dispose();
   cached=new Bitmap(layer.Width,layer.Height,PixelFormat.Format32bppPArgb);
   using(var cg=Graphics.FromImage(cached))ApplyTint(cg,layer,0,layer.Width,a,b);
   cached.Tag=a;colors[layer]=cached;
  }
  g.DrawImage(cached,pos,pos,width,width);
 }
 static void ApplyTint(Graphics g,Bitmap layer,int pos,int width,Color a,Color b){
  using(var attr=new ImageAttributes()){
   var matrix=new ColorMatrix();
   matrix.Matrix00=a.R/255f;matrix.Matrix01=a.G/255f;matrix.Matrix02=a.B/255f;
   matrix.Matrix10=b.R/255f;matrix.Matrix11=b.G/255f;matrix.Matrix12=b.B/255f;
   matrix.Matrix20=matrix.Matrix21=matrix.Matrix22=1;
   attr.SetColorMatrix(matrix);
   g.DrawImage(layer,new Rectangle(pos,pos,width,width),0,0,layer.Width,layer.Height,GraphicsUnit.Pixel,attr);
  }
 }
 void CheckEase(){
  string save=status;
  Color c=Color.Black,i=c,d=c;
  palette=null;status="IDLE";Ease(0,ref c,ref i,ref d);
  status="DONE";c=Color.White;Ease(1,ref c,ref i,ref d);
  if(c.R!=0)throw new Exception("start");
  c=Color.White;Ease(1.31,ref c,ref i,ref d);
  if(Math.Abs(c.R-128)>1)throw new Exception("midpoint");
  status="ACTIVE";c=Color.Red;Ease(1.31,ref c,ref i,ref d);
  if(Math.Abs(c.G-128)>1)throw new Exception("interruption");
  c=Color.Red;Ease(2,ref c,ref i,ref d);
  if(c.R!=255||c.G!=0)throw new Exception("end");
  palette=null;status=save;Console.WriteLine("Transition PASS");
 }
}


