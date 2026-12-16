using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class Hud {
 // Store fractions of the available travel, never desktop coordinates.
 int anchorX=1000,anchorY;
 float CenterX(float zoom){return 96+(anchorX-500)*.15f*(1-zoom);}
 float CenterY(float zoom){return 94+(anchorY-500)*.15f*(1-zoom);}
 readonly string placementFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"terminal-position.txt");
 static Rectangle Travel(Rectangle area,Size size){
  int x=Math.Min(8,Math.Max(0,(area.Width-size.Width)/2));
  int y=Math.Min(48,Math.Max(0,area.Height-size.Height-8));
  return new Rectangle(area.Left+x,area.Top+y,Math.Max(0,area.Width-size.Width-2*x),Math.Max(0,area.Height-size.Height-y-8));
 }
 static Point HudPosition(Rectangle area,Size size,int x,int y){
  var t=Travel(area,size);
  return new Point(t.Left+(t.Width*x+500)/1000,t.Top+(t.Height*y+500)/1000);
 }
 static int Fraction(int offset,int span,int fallback){
  return span==0?fallback:Math.Min(1000,Math.Max(0,(int)Math.Round(1000.0*offset/span)));
 }
 void Place(int x,int y){
  anchorX=x;anchorY=y;heldBase=false;
  TrackFocus();
  try{File.WriteAllText(placementFile,x+","+y);}
  catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;
   icon.ShowBalloonTip(3000,"Aether","Position changed for this session only.",ToolTipIcon.Warning);}
 }
 void PickPosition(){
  Rectangle rect;
  if(!TerminalBounds(out rect)){
   icon.ShowBalloonTip(3000,"Aether","Focus your Codex terminal first, then try again.",ToolTipIcon.Info);return;
  }
  using(var pick=new Form()){
   pick.FormBorderStyle=FormBorderStyle.None;pick.StartPosition=FormStartPosition.Manual;
   pick.Bounds=rect;pick.TopMost=true;pick.ShowInTaskbar=false;pick.Cursor=Cursors.Cross;
   pick.BackColor=Color.FromArgb(12,34,50);pick.Opacity=.65;
   Point choice=Point.Empty;
   Func<Point,Point> select=delegate(Point mouse){
    var travel=Travel(pick.ClientRectangle,Size);
    return new Point(Fraction(mouse.X-Width/2-travel.X,travel.Width,anchorX),
                     Fraction(mouse.Y-(int)(94*PixelScale)-travel.Y,travel.Height,anchorY));
   };
   choice=select(pick.PointToClient(Cursor.Position));
   pick.Paint+=delegate(object sender,PaintEventArgs args){
    var point=HudPosition(pick.ClientRectangle,Size,choice.X,choice.Y);
    args.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    using(var pen=new Pen(Color.Cyan,2))args.Graphics.DrawEllipse(pen,point.X+16*PixelScale,point.Y+14*PixelScale,160*PixelScale,160*PixelScale);
    TextRenderer.DrawText(args.Graphics,"Click to place Aether   /   Esc to cancel",pick.Font,pick.ClientRectangle,
      Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.Top);
   };
   pick.MouseMove+=delegate(object sender,MouseEventArgs e){choice=select(e.Location);pick.Invalidate();};
   pick.MouseDown+=delegate(object sender,MouseEventArgs e){
    choice=select(e.Location);pick.DialogResult=e.Button==MouseButtons.Left?DialogResult.OK:DialogResult.Cancel;
   };
   pick.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape)pick.DialogResult=DialogResult.Cancel;};
   pick.Deactivate+=delegate{if(pick.DialogResult==DialogResult.None)pick.DialogResult=DialogResult.Cancel;};
   if(pick.ShowDialog()==DialogResult.OK)Place(choice.X,choice.Y);
  }
 }
 void CheckPosition(){
  foreach(int percent in new[]{50,75,100,125,150}){
  requestedSize=percent;
  foreach(var area in new[]{new Rectangle(-1920,50,1280,720),new Rectangle(150,90,900,550),new Rectangle(0,0,288,312)}){
   FitHud(area);
   if(shownSize!=Math.Min(100*area.Height/312,percent))throw new Exception("Size fitting");
   foreach(int x in new[]{0,283,500,1000})foreach(int y in new[]{0,500,736,1000}){
    var pt=HudPosition(area,Size,x,y);
    if(!area.Contains(new Rectangle(pt,Size)))throw new Exception("Position outside terminal");
    var moved=area;moved.Offset(525,-142);
    if(HudPosition(moved,Size,x,y)!=new Point(pt.X+525,pt.Y-142))throw new Exception("Move");
    anchorX=x;anchorY=y;scale=.4f;focused=false;intro=false;shrink=hover=true;peek=false;
    Zoom(new Point((int)(CenterX(.4f)*PixelScale),(int)(CenterY(.4f)*PixelScale)));
    if(!peek)throw new Exception("Compact hover");
   }
  }
  }
  Console.WriteLine("HUD size, terminal position, move and hover PASS");
 }
 void SetupPosition(){
  try{
   if(File.Exists(placementFile)){
    var parts=File.ReadAllText(placementFile).Split(',');int x,y;
    if(parts.Length==2&&int.TryParse(parts[0],out x)&&int.TryParse(parts[1],out y)&&x>=0&&x<=1000&&y>=0&&y<=1000){anchorX=x;anchorY=y;}
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  var menu=new MenuItem("Terminal position");
  menu.MenuItems.Add("Place with mouse...",delegate{BeginInvoke(new Action(PickPosition));});
  menu.MenuItems.Add("-");
  string[] names={"Top left","Top center","Top right (default)","Middle left","Center","Middle right","Bottom left","Bottom center","Bottom right"};
  for(int i=0;i<9;i++){
   int x=i%3*500,y=i/3*500;
   var item=menu.MenuItems.Add(names[i],delegate{Place(x,y);});
   menu.Popup+=delegate{item.Checked=anchorX==x&&anchorY==y;};
  }
  icon.ContextMenu.MenuItems.Add(menu);
 }
}
