using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using System.Collections.Generic;
partial class Hud {
 Hud(bool previewOnly){}
 [STAThread] static void Main(){
  SetProcessDPIAware();
  bool first;
  using(var gate=new System.Threading.Mutex(true,"AetherAlertsLocal",out first)){
   if(!first)return;
   Application.Run(new Alerts());
  }
 }
 class Alerts:Form{
  Hud hud;
  Timer scan=new Timer{Interval=1300},frames=new Timer{Interval=40};
  NotifyIcon tray=new NotifyIcon{Icon=SystemIcons.Information,Text="Aether notification previews"};
  HashSet<uint> known;
  bool busy,paused;
  string title="",body="";
  DateTime until;
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x8000020|0x80;return p;}}
  public Alerts(){
   Width=472;Height=144;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;
   Opacity=0;BackColor=Color.FromArgb(15,19,26);
   tray.ContextMenu=new ContextMenu();
   tray.ContextMenu.MenuItems.Add("Preview demo",delegate{Display("Aether","Notification previews are ready.");});
   tray.ContextMenu.MenuItems.Add("Pause previews",delegate(object sender,EventArgs e){paused=!paused;((MenuItem)sender).Checked=paused;known=null;Opacity=0;frames.Stop();});
   tray.ContextMenu.MenuItems.Add("Exit previews",delegate{Close();});tray.Visible=true;
   Shown+=async delegate{
    try{
     var request=UserNotificationListener.Current.RequestAccessAsync();while(request.Status==Windows.Foundation.AsyncStatus.Started)await System.Threading.Tasks.Task.Delay(100);var access=request.GetResults();
     if(access!=UserNotificationListenerAccessStatus.Allowed)throw new Exception("Allow notification access for Aether Alerts in Windows Settings.");
     scan.Tick+=delegate{ReadAlerts();};scan.Start();ReadAlerts();
     Display("Aether","Notification previews are ready.");
    }catch(Exception e){MessageBox.Show(e.Message,"Aether Alerts");Close();}
   };
   frames.Tick+=delegate{
    double left=(until-DateTime.UtcNow).TotalSeconds;
    if(left<=0){Opacity=0;frames.Stop();return;}
    Opacity=Math.Min(1,Math.Min(left*2.5,(6-left)*4));Invalidate();
   };
   FormClosed+=delegate{tray.Dispose();scan.Dispose();frames.Dispose();if(hud!=null)hud.Dispose();};
  }
  async void ReadAlerts(){
   if(busy||paused)return;busy=true;
   try{
    var op=UserNotificationListener.Current.GetNotificationsAsync(NotificationKinds.Toast);while(op.Status==Windows.Foundation.AsyncStatus.Started)await System.Threading.Tasks.Task.Delay(50);var items=op.GetResults();
    if(paused||IsDisposed)return;
    var prev=known;known=new HashSet<uint>(items.Select(n=>n.Id));
    if(prev==null)return;
    var item=items.Where(n=>!prev.Contains(n.Id)).OrderByDescending(n=>n.CreationTime).FirstOrDefault();
    if(item==null)return;
    var binding=item.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
    if(binding!=null)Display(item.AppInfo.DisplayInfo.DisplayName,string.Join("  ",binding.GetTextElements().Select(x=>x.Text)));
   }catch(Exception){known=null;}finally{busy=false;}
  }
  void Display(string app,string text){
   if(hud==null){hud=new Hud(true);hud.icon.Dispose();hud.intro=hud.labels=false;hud.status="ACTIVE";}
   title=app;body=text;var area=Screen.PrimaryScreen.WorkingArea;
   Location=new Point(area.Right-Width-16,area.Top+18);
   until=DateTime.UtcNow.AddSeconds(6);frames.Start();
  }
  protected override void OnPaint(PaintEventArgs e){
   if(hud==null)return;
   var g=e.Graphics;
   using(var pic=hud.Frame(.7f))g.DrawImage(pic,0,4,134,146);
   using(var head=new Font("Segoe UI",11,FontStyle.Bold))
   using(var font=new Font("Segoe UI",10)){
    TextRenderer.DrawText(g,title,head,new Rectangle(138,18,312,26),Color.LightSkyBlue,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    TextRenderer.DrawText(g,body,font,new Rectangle(138,48,312,82),Color.White,TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
   }
  }
 }
}

