using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
partial class Hud {
 bool intro=true,details=true,spectrum=true; bool shrink=true,hover=true,sparks=true,labels=true;
 int spin=1;
 Form panel;
 string prefs=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preferences.txt");
 int requestedSize=100,shownSize=100;
 bool sizePreview;
 string sizeFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"hud-size.txt");
 float PixelScale{get{return shownSize*.015f;}}
 Size HudSize{get{return new Size((288*shownSize+50)/100,(312*shownSize+50)/100);}}
 void LoadHudSize(){
  try{
   int value;
   if(File.Exists(sizeFile)&&int.TryParse(File.ReadAllText(sizeFile),out value)&&value>=50&&value<=150)
    requestedSize=shownSize=value;
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void FitHud(Rectangle area){
  int value=requestedSize;
  if(!area.IsEmpty)value=Math.Max(50,Math.Min(value,Math.Min(area.Width*100/288,area.Height*100/312)));
  if(value==shownSize)return;
  shownSize=value;heldBase=false;
  ClientSize=HudSize;
 }
 void LoadPrefs(){
  if(!File.Exists(prefs))return;
  try{
   var v=File.ReadAllText(prefs).Trim();
   bool updated=v.StartsWith("v3-");if(updated||v.StartsWith("v2-"))v=v.Substring(3);
   if(!System.Text.RegularExpressions.Regex.IsMatch(v,"^[01]{5}[0-2]([01]{3,5})?$"))return;
   battery3D=v.Length==11 && v[10]=='1';want3D=v.Length>=10 && v[9]=='1';if(v.Length>=9){intro=v[6]=='1';details=v[7]=='1';spectrum=v[8]=='1';}
   shrink=!updated || v[0]=='1';hover=v[1]=='1';sparks=v[2]=='1';labels=v[3]=='1';music.Checked=v[4]=='1';spin=v[5]-'0';
  }catch(IOException){}
 }
 void SavePrefs(){
  try{
   File.WriteAllText(prefs,"v3-"+(shrink?"1":"0")+(hover?"1":"0")+(sparks?"1":"0")+(labels?"1":"0")+(music.Checked?"1":"0")+spin+(intro?"1":"0")+(details?"1":"0")+(spectrum?"1":"0")+(want3D?"1":"0")+(battery3D?"1":"0"));
  }catch(Exception){MessageBox.Show("Could not save settings in the AetherHUD folder.");}
 }
 void CheckSizeSlider(){
  sizeFile=Path.GetTempFileName();
  try{
   Show();intro=false;OpenSettings();
   var slider=System.Linq.Enumerable.Single(System.Linq.Enumerable.OfType<TrackBar>(panel.Controls));
   foreach(bool gpu in new[]{false,true}){
    want3D=gpu;ApplyPower(PowerLineStatus.Online);
    foreach(int pct in new[]{50,73,100,125,150,87}){
     slider.Value=pct;Render();
     if(orbital!=null)orbital.Draw(this);
     if(surface.Size!=HudSize||requestedSize!=pct||ClientSize!=HudSize)throw new Exception("Size preview");
    }
   }
   panel.Close();requestedSize=100;LoadHudSize();
   if(requestedSize!=87)throw new Exception("Saved size");
   Console.WriteLine("Size slider preview and persistence PASS");
  }finally{Drop3D();File.Delete(sizeFile);}
 }
 void OpenSettings(){
  if(panel!=null&&!panel.IsDisposed){panel.WindowState=FormWindowState.Normal;panel.Activate();return;}
  var f=panel=new Form{Text="Aether HUD settings",StartPosition=FormStartPosition.CenterScreen,
   FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
   Font=new Font("Segoe UI",10),ClientSize=new Size(400,724),BackColor=Color.FromArgb(12,24,39),ForeColor=Color.White};
  Action<string,int> heading=(text,y)=>f.Controls.Add(new Label{Text=text,ForeColor=Color.FromArgb(102,221,255),Left=22,Top=y,AutoSize=true});
  Func<string,int,bool,Action<bool>,CheckBox> toggle=(text,y,value,apply)=>{
   var box=new CheckBox{Text=text,Left=22,Top=y,Checked=value,AutoSize=true};
   box.CheckedChanged+=delegate{apply(box.Checked);SavePrefs();};f.Controls.Add(box);return box;
  };
  heading("DISPLAY",18);
  toggle("Shrink when the Codex terminal loses focus",49,shrink,v=>shrink=v);
  toggle("Expand compact HUD on hover",80,hover,v=>hover=v);
  toggle("Show status label",111,labels,v=>labels=v);
  toggle("Show orbiting lights",142,sparks,v=>sparks=v);
  f.Controls.Add(new Label{Text="Logo rotation",Left=22,Top=183,AutoSize=true});
  var speed=new ComboBox{Left=172,Top=178,Width=204,DropDownStyle=ComboBoxStyle.DropDownList};
  speed.Items.AddRange(new object[]{"Off","Slow (48 s per turn)","Fast (24 s per turn)"});
  speed.SelectedIndex=spin;
  speed.SelectedIndexChanged+=delegate{spin=speed.SelectedIndex;SavePrefs();};f.Controls.Add(speed);
  heading("AUDIO",230);
  var audio=toggle("React to bass when idle",260,music.Checked,v=>{music.Checked=v;SyncAudio();});
  var info=new Label{Left=22,Top=299,Width=362,Height=48};
  f.Controls.Add(info);
  var delay=new NumericUpDown{Left=22,Top=350,Width=104,Maximum=500,Increment=10};
  f.Controls.Add(delay);
  f.Controls.Add(new Label{Text="ms",Left=130,Top=354,AutoSize=true});
  Func<string,int,int,Button> button=(text,x,y)=>{
   var b=new Button{Text=text,Left=x,Top=y,Width=110,Height=34,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(23,58,82)};
   f.Controls.Add(b);return b;
  };
  var auto=button("Auto",172,346);
  var done=button("Done",266,668);done.Click+=delegate{f.Close();};f.CancelButton=done;
  toggle("Play startup animation",409,intro,v=>intro=v);
  toggle("Show system stats on hover",442,details,v=>details=v);
  toggle("Show music spectrum when idle",475,spectrum,v=>spectrum=v);
  toggle("3D on AC power (GPU accelerated)",510,want3D,v=>{want3D=v;failed3D=false;nextPower=0;PowerMode();});
  toggle("Allow 3D on battery",539,battery3D,v=>{battery3D=v;failed3D=false;nextPower=0;PowerMode();});
  var modeLabel=new Label{Left=22,Top=568,Width=360,Height=24,ForeColor=Color.LightSkyBlue};
  f.Controls.Add(modeLabel);
  var sound=toggle("HUD sound effects",592,sounds,v=>{sounds=v;SaveAudio();});
  var gain=new NumericUpDown{Left=172,Top=618,Width=76,Minimum=1,Maximum=100,Value=volume,Increment=5};
  gain.ValueChanged+=delegate{volume=(int)gain.Value;SaveAudio();};
  f.Controls.Add(gain);
  f.Controls.Add(new Label{Left=22,Top=622,Text="Volume (%)",AutoSize=true});
  button("Preview",266,615).Click+=delegate{Cue("Completed",true);};
  foreach(Control item in f.Controls)if(item.Top>=45)item.Top+=48;
  var sizeLabel=new Label{Left=22,Top=54,Width=113,Height=28,Text="Size "+requestedSize+"%"};
  var slider=new TrackBar{Left=133,Top=47,Width=181,Minimum=50,Maximum=150,TickFrequency=25,SmallChange=1,LargeChange=5,Value=requestedSize};
  var reset=new Button{Text="100%",Left=316,Top=46,Width=60,Height=32,FlatStyle=FlatStyle.Flat};
  f.Controls.AddRange(new Control[]{sizeLabel,slider,reset});
  int initial=requestedSize;
  slider.ValueChanged+=delegate{
   requestedSize=slider.Value;sizeLabel.Text="Size "+requestedSize+"%";
   sizePreview=true;TrackFocus();
  };
  reset.Click+=delegate{slider.Value=100;};
  f.Deactivate+=delegate{sizePreview=false;};
  f.FormClosed+=delegate{
   sizePreview=false;
   if(initial==requestedSize)return;
   try{File.WriteAllText(sizeFile,requestedSize.ToString());}
   catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;
    if(!leaving)MessageBox.Show("Could not save HUD size.");}
  };
  f.AutoScroll=true;
  f.ClientSize=new Size(400,Math.Min(772,Screen.PrimaryScreen.WorkingArea.Height-70));
  string current=null;bool updating=false;int last=-1;
  Action refresh=delegate{
   modeLabel.Text=mode;updating=true;
   audio.Checked=music.Checked;
   current=bass.output;
   delay.Enabled=auto.Enabled=current!=null&&bass.idle;
   info.Text=delay.Enabled?"Visual delay for this output (0 to 500 ms)":"Bass sync is available while idle with audio response enabled.";
   if(last!=bass.delay){last=bass.delay;delay.Value=last;}
   updating=false;
  };
  delay.ValueChanged+=delegate{if(!updating&&delay.Enabled)bass.Choose(current,(int)delay.Value);};
  auto.Click+=delegate{bass.Choose(current,-1);last=-1;refresh();};
  var timer=new Timer{Interval=350};timer.Tick+=delegate{refresh();};
  f.FormClosed+=delegate{timer.Dispose();panel=null;};
  refresh();timer.Start();f.Show();f.Activate();
 }
}






