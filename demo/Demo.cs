partial class Hud{
 double demoTime;
 [System.STAThread] static void Main(){
 using(var h=new Hud())
 using(var output=new System.IO.StreamWriter("Aether Demo.html")){
 output.WriteLine(System.IO.File.ReadAllText("DemoHead.txt"));
 h.intro=h.sparks=h.labels=h.spectrum=true;h.spin=1;h.scale=1;h.bass.idle=true;
 using(var image=new System.Drawing.Bitmap(448,448))
 using(var g=System.Drawing.Graphics.FromImage(image)){
 h.canvas=g;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
 g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
 for(int k=0;k<504;k++){
 double t=h.demoTime=k/18.0;
 h.status=t<5?"IDLE":t<7?"ACTIVE":t<9?"WORKING":t<12?"CODING":t<15?"RUNNING":t<17?"INPUT":t<19?"ERROR":t<21?"OFFLINE":t<23?"ACTIVE":t<27?"DONE":"IDLE";
 if(t>=2&&t<5){h.pulse=(float)System.Math.Exp(-9*(t%.5));h.bass.mid=(float)(.45+.4*System.Math.Sin(t*12));h.bass.high=(float)(.35+.3*System.Math.Cos(t*19));}else h.pulse=h.bass.mid=h.bass.high=0;
 h.fade=(float)System.Math.Max(0,System.Math.Min(1,(t-27)/.88));h.fade*=h.fade*(3-2*h.fade);
 g.ResetTransform();g.Clear(System.Drawing.Color.FromArgb(8,12,18));g.TranslateTransform(224,207);g.ScaleTransform(2.08f*(1-.94f*h.fade),2.08f*(1-.94f*h.fade));g.RotateTransform(55*h.fade);
 h.DrawHud(g);g.ResetTransform();
 if(h.fade>0)using(var mask=new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb((int)(255*h.fade),8,12,18)))g.FillRectangle(mask,0,0,448,448);
 using(var ms=new System.IO.MemoryStream()){image.Save(ms,System.Drawing.Imaging.ImageFormat.Jpeg);output.WriteLine("'"+System.Convert.ToBase64String(ms.ToArray())+"',");}
 }
 h.canvas=null;
 }
 output.WriteLine(System.IO.File.ReadAllText("DemoTail.txt"));
 }
 }
}
