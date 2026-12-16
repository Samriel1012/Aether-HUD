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
 // Cached premultiplied masks use red for the base, green for highlights and blue for white.
 sealed class TintCache:IDisposable {
  readonly int[] indices,mask,output;
  readonly int[] primary=new int[256],secondary=new int[256];
  readonly Bitmap result;
  int key1=-1,key2=-1;
  readonly Rectangle bounds;
  public TintCache(Bitmap input){
   bounds=new Rectangle(0,0,input.Width,input.Height);
   result=new Bitmap(input.Width,input.Height,PixelFormat.Format32bppPArgb);
   mask=new int[input.Width*input.Height];output=new int[mask.Length];
   var data=input.LockBits(bounds,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
   try{System.Runtime.InteropServices.Marshal.Copy(data.Scan0,mask,0,mask.Length);}finally{input.UnlockBits(data);}
   var used=new System.Collections.Generic.List<int>();
   for(int i=0;i<mask.Length;i++)if(mask[i]!=0)used.Add(i);
   indices=used.ToArray();
  }
  static void Table(int[] lut,Color c){
   for(int i=0;i<256;i++)lut[i]=(i*c.R/255<<16)|(i*c.G/255<<8)|(i*c.B/255);
  }
  public Bitmap Get(Color a,Color b){
   if(key1==a.ToArgb()&&key2==b.ToArgb())return result;
   Table(primary,a);Table(secondary,b);
   foreach(int i in indices){
    int v=mask[i];
    output[i]=(v&unchecked((int)0xff000000)) | (primary[(v>>16)&255]+secondary[(v>>8)&255]+(v&255)*65793);
   }
   var data=result.LockBits(bounds,ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
   try{System.Runtime.InteropServices.Marshal.Copy(output,0,data.Scan0,output.Length);}finally{result.UnlockBits(data);}
   key1=a.ToArgb();key2=b.ToArgb();return result;
  }
  public void Dispose(){result.Dispose();}
 }
 readonly System.Collections.Generic.Dictionary<Bitmap,TintCache> colors=new System.Collections.Generic.Dictionary<Bitmap,TintCache>();
 void TintLayer(Graphics g,Bitmap layer,int pos,int width,Color a,Color b){
  TintCache cache;
  if(!colors.TryGetValue(layer,out cache))colors[layer]=cache=new TintCache(layer);
  g.DrawImage(cache.Get(a,b),pos,pos,width,width);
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


