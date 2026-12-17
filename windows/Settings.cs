using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
partial class Hud {
 bool intro=true,details=true,spectrum=true; bool shrink=true,hover=true,sparks=true,labels=true;
 int spin=1;
 Form panel;
 string prefs=Path.Combine(DataDirectory(),"preferences.txt");
 int requestedSize=100,shownSize=100;
 bool settingsPreview;
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern IntPtr GetAncestor(IntPtr window,uint flags);
 bool SettingsOwnsForeground(){
  if(panel==null||!panel.Visible||!panel.IsHandleCreated)return false;
  var foreground=GetForegroundWindow();
  const uint rootOwner=3;
  return foreground==panel.Handle||GetAncestor(foreground,rootOwner)==panel.Handle;
 }
 void PlaceSettingsBesideGlobe(Form settings){
  var bounds=new Rectangle(restingPosition??Location,HudSize);
  Rectangle work=Screen.FromRectangle(bounds).WorkingArea;
  const int gap=20;
  bounds.Inflate(gap,gap);
  Size size=settings.Size;
  int x=Math.Max(work.Left,Math.Min(bounds.Left,work.Right-size.Width));
  int y=Math.Max(work.Top,Math.Min(bounds.Top,work.Bottom-size.Height));
  var options=new[]{
   new Rectangle(bounds.Left-size.Width,y,size.Width,size.Height),
   new Rectangle(bounds.Right,y,size.Width,size.Height),
   new Rectangle(x,bounds.Bottom,size.Width,size.Height),
   new Rectangle(x,bounds.Top-size.Height,size.Width,size.Height)
  };
  foreach(Rectangle candidate in options){
   if(!work.Contains(candidate))continue;
   settings.StartPosition=FormStartPosition.Manual;
   settings.Location=candidate.Location;
   return;
  }
 }
 string sizeFile=Path.Combine(DataDirectory(),"hud-size.txt");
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
   shrink=!updated || v[0]=='1';hover=v[1]=='1';sparks=v[2]=='1';labels=v[3]=='1';reactToBass=v[4]=='1';spin=v[5]-'0';
  }catch(IOException){}
 }
 void SavePrefs(){
  try{
   File.WriteAllText(prefs,"v3-"+(shrink?"1":"0")+(hover?"1":"0")+(sparks?"1":"0")+(labels?"1":"0")+(reactToBass?"1":"0")+spin+(intro?"1":"0")+(details?"1":"0")+(spectrum?"1":"0")+(want3D?"1":"0")+(battery3D?"1":"0"));
  }catch(Exception){MessageBox.Show("Could not save settings in the AetherHUD folder.");}
 }
 static readonly string[] ColorStates={"IDLE","ACTIVE","WORKING","CODING","RUNNING","INPUT","DONE","ERROR","OFFLINE"};
 static readonly string[] ColorLabels={"Idle","Thinking","Working","Coding","Running","Waiting for input","Job completed","Error","Offline"};
 readonly System.Collections.Generic.Dictionary<string,Color> stateColors=new System.Collections.Generic.Dictionary<string,Color>();
 string colorFile=Path.Combine(DataDirectory(),"state-colors.txt");
 static Color DefaultStateColor(string state){
  switch(state){
   case "IDLE":return Color.FromArgb(90,92,96);
   case "ACTIVE":return Color.DeepSkyBlue;
   case "RUNNING":return Color.Orange;
   case "INPUT":return Color.Yellow;
   case "DONE":return Color.SpringGreen;
   case "ERROR":case "OFFLINE":return Color.Tomato;

   default:return Color.FromArgb(20,169,255);
  }
 }
 Color StateColor(string state){
  Color custom;
  return stateColors.TryGetValue(state,out custom)?custom:DefaultStateColor(state);
 }
 void LoadStateColors(){
  try{
   if(!File.Exists(colorFile))return;
   foreach(string line in File.ReadLines(colorFile)){
    var parts=line.Split('=');
    int rgb;
    if(parts.Length==2&&Array.IndexOf(ColorStates,parts[0])>=0&&parts[1].Length==6
       &&int.TryParse(parts[1],System.Globalization.NumberStyles.HexNumber,null,out rgb))
     stateColors[parts[0]]=Color.FromArgb(unchecked((int)0xff000000)|rgb);
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void SaveStateColors(){
  heldBase=false;
  if(palette!=null)palette="";

  try{
   var lines=new System.Collections.Generic.List<string>();
   foreach(var entry in stateColors)lines.Add(entry.Key+"="+(entry.Value.ToArgb()&0xffffff).ToString("X6"));
   File.WriteAllLines(colorFile,lines);
  }catch(IOException){MessageBox.Show("Could not save state colors.");}
   catch(UnauthorizedAccessException){MessageBox.Show("Could not save state colors.");}
 }
 void CheckStateColors(){
  var previous=colorFile;
  colorFile=Path.GetTempFileName();
  try{
   stateColors["CODING"]=Color.FromArgb(0x47,0x22,0xcb);
   SaveStateColors();
   stateColors.Clear();
   LoadStateColors();
   if(StateColor("CODING").ToArgb()!=Color.FromArgb(0x47,0x22,0xcb).ToArgb()
      ||StateColor("IDLE")!=DefaultStateColor("IDLE"))throw new Exception("State color persistence");
   stateColors.Clear();
   SaveStateColors();
   LoadStateColors();
   if(stateColors.Count!=0)throw new Exception("State color reset");
   Console.WriteLine("State colors save, reload and reset PASS");
  }finally{File.Delete(colorFile);colorFile=previous;stateColors.Clear();LoadStateColors();}
 }
 void AddColorSettings(Control page){
  var rows=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(12)};
  page.Controls.Add(rows);
  var swatches=new Button[ColorStates.Length];
  Action refresh=delegate{
   for(int i=0;i<swatches.Length;i++){
    var color=StateColor(ColorStates[i]);
    swatches[i].BackColor=color;
    swatches[i].ForeColor=(color.R*299+color.G*587+color.B*114)>128000?Color.Black:Color.White;
    swatches[i].Text="#"+(color.ToArgb()&0xffffff).ToString("X6");
   }
  };
  for(int i=0;i<ColorStates.Length;i++){
   string state=ColorStates[i];
   var row=new Panel{Width=450,Height=36,BackColor=SettingsPanel,Margin=new Padding(2,2,2,4)};
   row.Controls.Add(new Label{Text=ColorLabels[i],Left=10,Top=8,AutoSize=true});
   var swatch=swatches[i]=new Button{Left=325,Top=2,Width=114,Height=30,FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,AccessibleName=ColorLabels[i]+" color"};
   swatch.Click+=delegate{
    using(var dialog=new ColorDialog{Color=StateColor(state),FullOpen=true}){
     if(dialog.ShowDialog(page)!=DialogResult.OK)return;
     stateColors[state]=dialog.Color;SaveStateColors();refresh();
    }
   };
   row.Controls.Add(swatch);rows.Controls.Add(row);
  }
  var reset=SettingsButton("Reset defaults",162);
  reset.Click+=delegate{stateColors.Clear();SaveStateColors();refresh();};
  rows.Controls.Add(reset);refresh();
 }
 void CheckSizeSlider(){
  sizeFile=Path.GetTempFileName();
  idleSpeedFile=Path.GetTempFileName();
  placementFile=Path.GetTempFileName();
  try{
   File.WriteAllText(placementFile,"140,580");
   LoadPosition();
   Show();intro=false;OpenSettings();
   if(positionX.Value!=140||positionY.Value!=580)throw new Exception("Legacy position");
   positionX.Value=630;positionY.Value=340;taskbarSlider.Value=810;
   if(anchorX!=630||anchorY!=340||taskbarPosition!=810)throw new Exception("Position preview");
   var slider=(TrackBar)panel.Controls.Find("HUD size",true)[0];
   foreach(bool gpu in new[]{false,true}){
    want3D=gpu;ApplyPower(PowerLineStatus.Online);
    foreach(int pct in new[]{50,73,100,125,150,87}){
     slider.Value=pct;Render();
     if(orbital!=null)orbital.Draw(this);
     if(surface.Size!=HudSize||requestedSize!=pct||ClientSize!=HudSize)throw new Exception("Size preview");
    }
   }
   var idleSlider=(TrackBar)panel.Controls.Find("Idle ring speed",true)[0];
   idleSlider.Value=12;
   if(IdleMotionScale!=.12)throw new Exception("Idle speed preview");
   panel.Close();requestedSize=100;idleSpeed=35;LoadHudSize();LoadIdleSpeed();
   anchorX=anchorY=taskbarPosition=0;
   LoadPosition();
   if(anchorX!=630||anchorY!=340||taskbarPosition!=810)throw new Exception("Saved position");
   if(idleSpeed!=12)throw new Exception("Saved idle speed");
   if(requestedSize!=87)throw new Exception("Saved size");
   Console.WriteLine("Size slider preview and persistence PASS");
  }finally{Drop3D();File.Delete(sizeFile);File.Delete(idleSpeedFile);File.Delete(placementFile);}
 }
 static readonly Color SettingsBackground=Color.FromArgb(16,22,32);
 static readonly Color SettingsPanel=Color.FromArgb(25,34,47);
 static readonly Color SettingsBorder=Color.FromArgb(54,70,88);
 static readonly Color SettingsText=Color.FromArgb(232,239,247);
 static readonly Color SettingsMuted=Color.FromArgb(167,185,204);
 static readonly Color SettingsAccent=Color.FromArgb(105,214,245);
 int idleSpeed=35;
 double IdleMotionScale{get{return idleSpeed/100.0;}}
 string idleSpeedFile=Path.Combine(DataDirectory(),"idle-speed.txt");
 void LoadIdleSpeed(){
  try{
   int value;
   if(File.Exists(idleSpeedFile)&&int.TryParse(File.ReadAllText(idleSpeedFile),out value)&&value>=0&&value<=100)
    idleSpeed=value;
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static Button SettingsButton(string text,int width){
  var button=new Button{Text=text,Width=width,Height=32,FlatStyle=FlatStyle.Flat,
   BackColor=SettingsPanel,ForeColor=SettingsText,UseVisualStyleBackColor=false};
  button.FlatAppearance.BorderColor=SettingsBorder;
  button.FlatAppearance.MouseOverBackColor=SettingsBorder;
  return button;
 }
 static Label SettingsLabel(string text,int left,int top,int width){
  return new Label{Text=text,Left=left,Top=top,Width=width,Height=24,ForeColor=SettingsText};
 }
 void OpenSettings(){
  if(panel!=null&&!panel.IsDisposed){panel.WindowState=FormWindowState.Normal;panel.Activate();return;}
  var area=Screen.FromPoint(Cursor.Position).WorkingArea;
  var f=panel=new Form{Icon=Icon,Text="Aether HUD settings  v"+InstalledVersion(),StartPosition=FormStartPosition.CenterScreen,
   FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
   Font=new Font("Segoe UI",10),ClientSize=new Size(515,Math.Min(680,area.Height-70)),
   BackColor=SettingsBackground,ForeColor=SettingsText};

  var header=new Panel{Dock=DockStyle.Top,Height=60,BackColor=SettingsBackground};
  var title=SettingsLabel("Aether HUD",20,15,320);
  title.Font=new Font("Segoe UI Semibold",16);
  title.Height=32;
  header.Controls.Add(title);
  var play=SettingsButton(DemoPlaying?"Stop demo":"Play demo",128);
  play.Location=new Point(358,14);
  play.Click+=delegate{ToggleDemo();play.Text=DemoPlaying?"Stop demo":"Play demo";};
  header.Controls.Add(play);

  var footer=new Panel{Dock=DockStyle.Bottom,Height=54,BackColor=SettingsBackground};
  var connection=SettingsButton("Codex status",151);
  connection.Location=new Point(14,10);
  connection.Click+=async delegate{
   connection.Enabled=false;
   var report=await System.Threading.Tasks.Task.Run(()=>CodexConnectionStatus());
   if(!f.IsDisposed){connection.Enabled=true;MessageBox.Show(f,report,"Aether HUD");}
  };
  footer.Controls.Add(connection);
  var updater=SettingsButton("Check for updates",190);
  updater.Location=new Point(175,10);
  updater.Click+=delegate{CheckForUpdates(updater);};
  footer.Controls.Add(updater);
  var done=SettingsButton("Done",90);
  done.Location=new Point(396,10);
  done.Click+=delegate{f.Close();};
  footer.Controls.Add(done);
  f.CancelButton=done;

  var navigation=new FlowLayoutPanel{Dock=DockStyle.Top,Height=42,Padding=new Padding(12,2,12,0),
   BackColor=SettingsBackground,WrapContents=false};
  var body=new Panel{Dock=DockStyle.Fill,BackColor=SettingsBackground};
  var display=new Panel{Name="DisplaySettings",Dock=DockStyle.Fill,BackColor=SettingsBackground,AutoScroll=true};
  var audioPage=new Panel{Name="AudioSettings",Dock=DockStyle.Fill,BackColor=SettingsBackground,AutoScroll=true};
  var colors=new Panel{Name="StateColorsSettings",Dock=DockStyle.Fill,BackColor=SettingsBackground};
  var experience=new Panel{Name="EffectsSettings",Dock=DockStyle.Fill,BackColor=SettingsBackground,AutoScroll=true};
  var positionPage=new Panel{Name="PositionSettings",Dock=DockStyle.Fill,BackColor=SettingsBackground,AutoScroll=true};
  var pages=new[]{display,positionPage,experience,audioPage,colors};
  var buttons=new Button[pages.Length];
  var captions=new[]{"Display","Position","Effects","Audio","State colors"};
  int[] widths={86,89,80,72,124};
  Action<int> select=index=>{
   for(int i=0;i<pages.Length;i++){
    pages[i].Visible=i==index;
    buttons[i].BackColor=i==index?SettingsPanel:SettingsBackground;
    buttons[i].ForeColor=i==index?SettingsAccent:SettingsMuted;
    buttons[i].FlatAppearance.BorderColor=i==index?SettingsAccent:SettingsBorder;
   }
  };
  for(int i=0;i<pages.Length;i++){
   int index=i;
   body.Controls.Add(pages[i]);
   var button=buttons[i]=SettingsButton(captions[i],widths[i]);
   button.Click+=delegate{select(index);};
   navigation.Controls.Add(button);
  }
  select(0);
  f.Controls.Add(body);f.Controls.Add(footer);f.Controls.Add(navigation);f.Controls.Add(header);
  AddColorSettings(colors);

  Func<Panel,string,int,int,Panel> section=(page,caption,y,height)=>{
   var card=new Panel{Left=14,Top=y,Width=472,Height=height,BackColor=SettingsPanel,ForeColor=SettingsText};
   var label=SettingsLabel(caption,14,10,425);
   label.ForeColor=SettingsAccent;
   card.Controls.Add(label);page.Controls.Add(card);return card;
  };
  Func<Panel,string,int,bool,Action<bool>,CheckBox> toggle=(card,text,y,value,apply)=>{
   var box=new CheckBox{Text=text,Left=14,Top=y,Checked=value,AutoSize=true,ForeColor=SettingsText};
   box.CheckedChanged+=delegate{apply(box.Checked);heldBase=false;SavePrefs();};
   card.Controls.Add(box);return box;
  };
  Func<Panel,string,int,int,int,TrackBar> slider=(card,name,y,min,max)=>{
   var bar=new TrackBar{Name=name,AccessibleName=name,Left=182,Top=y,Width=200,Height=35,
    Minimum=min,Maximum=max,TickStyle=TickStyle.None,AutoSize=false,SmallChange=1,LargeChange=5,
    BackColor=SettingsPanel};
   card.Controls.Add(bar);return bar;
  };

  var motionCard=section(display,"Size and motion",12,175);
  var size=slider(motionCard,"HUD size",43,50,150);
  size.Value=requestedSize;
  var sizeLabel=SettingsLabel("HUD size",14,50,160);
  size.Width=130;
  var sizeValue=SettingsLabel(size.Value+"%",317,50,61);
  var resetSize=SettingsButton("Reset",78);
  resetSize.Location=new Point(380,43);
  resetSize.AccessibleName="Reset HUD size to 100 percent";
  resetSize.Click+=delegate{size.Value=100;};
  motionCard.Controls.Add(resetSize);
  motionCard.Controls.Add(sizeLabel);motionCard.Controls.Add(sizeValue);
  var idle=slider(motionCard,"Idle ring speed",83,0,100);
  idle.Value=idleSpeed;
  var idleLabel=SettingsLabel("Idle ring speed",14,90,160);
  var idleValue=SettingsLabel(idle.Value+"%",393,90,65);
  motionCard.Controls.Add(idleLabel);motionCard.Controls.Add(idleValue);
  var speed=new ComboBox{Left=182,Top=127,Width=194,DropDownStyle=ComboBoxStyle.DropDownList,
    BackColor=SettingsBackground,ForeColor=SettingsText};
  speed.Items.AddRange(new object[]{"Off","Slow","Fast"});
  speed.SelectedIndex=spin;
  speed.SelectedIndexChanged+=delegate{spin=speed.SelectedIndex;SavePrefs();};
  motionCard.Controls.Add(SettingsLabel("Logo rotation",14,130,160));motionCard.Controls.Add(speed);

  var visibility=section(display,"Visibility",199,187);
  toggle(visibility,"Shrink outside the Codex terminal",39,shrink,v=>shrink=v);
  toggle(visibility,"Expand compact HUD on hover",66,hover,v=>hover=v);
  toggle(visibility,"Show status label",93,labels,v=>labels=v);
  toggle(visibility,"Shrink during quiet idle",120,idleSleep,v=>{idleSleep=v;SaveExperience();});
  toggle(visibility,"Show system stats on hover",147,details,v=>details=v);

  var position=section(positionPage,"Inside the Codex terminal",12,184);
  var away=section(positionPage,"Away from Codex",208,211);
  AddPositionSliders(position,away);
  var hide=toggle(away,"Hide after 5 seconds away from Codex",39,hideAway,v=>{hideAway=v;SaveExperience();});
  var dock=toggle(away,"Dock in empty taskbar space when hiding",68,dockOnTaskbar,v=>{dockOnTaskbar=v;SaveExperience();});
  Action updateDock=delegate{
   dock.Enabled=hideAway;
   taskbarSlider.Enabled=hideAway&&dockOnTaskbar;
   testDockButton.Enabled=taskbarSlider.Enabled;
   dockPreviewUntil=0;
  };
  hide.CheckedChanged+=delegate{updateDock();};
  dock.CheckedChanged+=delegate{updateDock();};
  updateDock();

  var power=section(display,"3D rendering",398,121);
  toggle(power,"Use 3D on AC power",39,want3D,v=>{want3D=v;failed3D=false;nextPower=0;PowerMode();});
  toggle(power,"Allow 3D on battery",66,battery3D,v=>{battery3D=v;failed3D=false;nextPower=0;PowerMode();});
  var modeLabel=SettingsLabel(mode,14,93,440);
  modeLabel.ForeColor=SettingsMuted;power.Controls.Add(modeLabel);

  var animations=section(experience,"Visual effects",12,214);
  toggle(animations,"Neural firing and cascades",39,neuralSignals,v=>{neuralSignals=v;SaveExperience();});
  toggle(animations,"Show orbiting lights",66,sparks,v=>sparks=v);
  toggle(animations,"Play startup animation",93,intro,v=>intro=v);
  toggle(animations,"Energy pulses (3D)",120,fx[0],v=>SetEffect(0,v));
  toggle(animations,"Cursor tilt (3D)",147,fx[1],v=>SetEffect(1,v));
  toggle(animations,"Error sparks",174,fx[3],v=>SetEffect(3,v));
  var context=section(experience,"Context and fullscreen",238,105);
  toggle(context,"Show remaining context",39,fx[2],v=>SetEffect(2,v));
  toggle(context,"Hide in fullscreen",66,fx[4],v=>SetEffect(4,v));

  var playback=section(audioPage,"Music response",12,208);
  toggle(playback,"React to bass when idle",39,reactToBass,v=>{reactToBass=v;SyncAudio();});
  toggle(playback,"Show music spectrum when idle",66,spectrum,v=>spectrum=v);
  playback.Controls.Add(SettingsLabel("Bass sync (ms)",14,106,160));
  var delay=new NumericUpDown{Left=182,Top=102,Width=140,Maximum=500,Increment=10,BackColor=SettingsBackground,ForeColor=SettingsText};
  playback.Controls.Add(delay);
  var auto=SettingsButton("Auto",118);auto.Location=new Point(340,99);playback.Controls.Add(auto);
  var info=SettingsLabel("",14,148,430);info.Height=45;info.ForeColor=SettingsMuted;
  playback.Controls.Add(info);

  var cues=section(audioPage,"Sound effects",232,128);
  toggle(cues,"Play sound effects",39,sounds,v=>{sounds=v;SaveAudio();});
  cues.Controls.Add(SettingsLabel("Volume (%)",14,80,160));
  var gain=new NumericUpDown{Left=182,Top=76,Width=140,Minimum=1,Maximum=100,Value=volume,
    BackColor=SettingsBackground,ForeColor=SettingsText};
  gain.ValueChanged+=delegate{volume=(int)gain.Value;SaveAudio();};
  cues.Controls.Add(gain);
  var preview=SettingsButton("Preview",118);preview.Location=new Point(340,73);
  preview.Click+=delegate{Cue("Completed",true);};cues.Controls.Add(preview);

  int initialSize=requestedSize,initialIdle=idleSpeed;
  size.ValueChanged+=delegate{
   requestedSize=size.Value;sizeValue.Text=requestedSize+"%";
   TrackFocus();
  };
  idle.ValueChanged+=delegate{
   idleSpeed=idle.Value;idleValue.Text=idleSpeed+"%";
  };

  f.FormClosed+=delegate{
   settingsPreview=false;
   FinishPositionEdit();
   try{
    if(initialSize!=requestedSize)File.WriteAllText(sizeFile,requestedSize.ToString());
    if(initialIdle!=idleSpeed)File.WriteAllText(idleSpeedFile,idleSpeed.ToString());
   }catch(IOException){if(!leaving)MessageBox.Show("Could not save display settings.");}
    catch(UnauthorizedAccessException){if(!leaving)MessageBox.Show("Could not save display settings.");}
  };

  string current=null;bool updating=false;int last=-1;
  Action refresh=delegate{
   modeLabel.Text=mode;play.Text=DemoPlaying?"Stop demo":"Play demo";updating=true;
   current=bass.output;
   delay.Enabled=auto.Enabled=current!=null&&bass.idle;
   info.Text=delay.Enabled?"Adjust the animation delay for this audio output.":"Bass sync is available when audio response is active.";
   if(last!=bass.delay){last=bass.delay;delay.Value=last;}
   updating=false;
  };
  delay.ValueChanged+=delegate{if(!updating&&delay.Enabled)bass.Choose(current,(int)delay.Value);};
  auto.Click+=delegate{bass.Choose(current,-1);last=-1;refresh();};
  var timer=new Timer{Interval=350};timer.Tick+=delegate{refresh();};
  f.FormClosed+=delegate{timer.Dispose();panel=null;};
  PlaceSettingsBesideGlobe(f);
  refresh();timer.Start();f.Show();f.Activate();
 }
}
