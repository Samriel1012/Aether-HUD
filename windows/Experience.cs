using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class Hud{
 bool hideAway=true,idleSleep,neuralSignals=true;
 string experienceFile=Path.Combine(DataDirectory(),"experience.txt");

 void LoadExperience(){
  try{
   if(!File.Exists(experienceFile))return;
   var flags=File.ReadAllText(experienceFile).Trim();
   if(!System.Text.RegularExpressions.Regex.IsMatch(flags,"^[01]{3,4}$"))return;
   hideAway=flags[0]=='1';
   idleSleep=flags[1]=='1';
   neuralSignals=flags[2]=='1';
   dockOnTaskbar=flags.Length==4&&flags[3]=='1';
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }

 void SaveExperience(){
  try{File.WriteAllText(experienceFile,(hideAway?"1":"0")+(idleSleep?"1":"0")+(neuralSignals?"1":"0")+(dockOnTaskbar?"1":"0"));}
  catch(IOException){MessageBox.Show("Could not save experience settings.");}
  catch(UnauthorizedAccessException){MessageBox.Show("Could not save experience settings.");}
 }

 static readonly string[] DemoStates={"IDLE","ACTIVE","WORKING","CODING","RUNNING","INPUT","ERROR","ACTIVE","DONE","IDLE"};
 static readonly double[] DemoCuts={4,6,8,11,14,16,18,21,25};
 const double DemoDuration=28;
 double demoStart=-1;
 string liveStatus="IDLE";
 bool DemoPlaying{get{return demoStart>=0;}}

 void ShowStatus(string next){
  if(next==status){if(!initialized)ChangeCue(next);return;}
  if(next=="DONE")completedAt=motion.Elapsed.TotalSeconds;
  ChangeCue(next);
  status=next;
 }

 static string DemoStateAt(double seconds){
  int index=0;
  while(index<DemoCuts.Length&&seconds>=DemoCuts[index])index++;
  return DemoStates[index];
 }

 void ToggleDemo(){
  if(DemoPlaying){StopDemo();return;}
  demoStart=motion.Elapsed.TotalSeconds;
  ShowStatus(DemoStates[0]);
  SyncAudio();
 }

 void StopDemo(){
  demoStart=-1;
  ShowStatus(liveStatus);
  SyncAudio();
 }

 void UpdateDemo(){
  if(!DemoPlaying)return;
  double age=motion.Elapsed.TotalSeconds-demoStart;
  if(age>=DemoDuration)StopDemo();
  else ShowStatus(DemoStateAt(age));
 }

 void CheckExperience(){
  intro=false;
  idleSleep=false;
  hideAway=true;
  seenClient=true;
  terminalPid=200;
  UpdateFocus(200,1);
  UpdateFocus(100,1.05);
  UpdateFocus(0,1.09);
  if(!focused)throw new Exception("Transient focus change");
  UpdateFocus(100,1.25);
  if(focused)throw new Exception("Focus must settle outside Codex");
  UpdateFocus(200,1.26);
  if(!focused)throw new Exception("Focus must resume immediately");
  status="IDLE";
  focused=true;
  quietSince=motion.Elapsed.TotalSeconds-15;
  Zoom(Point.Empty);
  if(sleeping||zoomTarget!=1)throw new Exception("Focused idle must stay full size");
  idleSleep=true;
  quietSince=motion.Elapsed.TotalSeconds-15;
  Zoom(Point.Empty);
  if(!sleeping||zoomTarget!=.58f)throw new Exception("Opt-in idle shrink");
  idleSleep=false;
  focused=false;
  shrink=true;
  Zoom(Point.Empty);
  if(zoomTarget!=.4f)throw new Exception("Compact mode must follow focus");

  hover=true;
  Zoom(new Point((int)(CenterX(.4f)*PixelScale),(int)(CenterY(.4f)*PixelScale)));
  if(!KeepVisible(false,false)||zoomTarget!=1)throw new Exception("Hide during hover");
  Zoom(new Point(-50,-50));
  if(KeepVisible(false,false)||!KeepVisible(true,false)||!KeepVisible(false,true))
   throw new Exception("Wake and hide");
  CheckDocking();
  dockOnTaskbar=true;
  dockScan=System.Threading.Tasks.Task.FromResult(new Rectangle(10,10,40,40));
  nextDockScan=2;
  focused=true;
  RefreshDockSlot(1,Point.Empty);
  focused=false;
  visibleUntil=10;
  RefreshDockSlot(2,Point.Empty);
  if(!availableSlot.IsEmpty)throw new Exception("Stale taskbar slot after refocus");
  liveStatus="WORKING";
  ToggleDemo();
  Zoom(Point.Empty);
  if(zoomTarget!=1||status!="IDLE")throw new Exception("Demo must appear full size");
  if(DemoStateAt(11)!="RUNNING"||DemoStateAt(21)!="DONE"||DemoStateAt(25)!="IDLE")
   throw new Exception("Demo timing");
  StopDemo();
  if(DemoPlaying||status!="WORKING")throw new Exception("Demo must restore live state");

  experienceFile=Path.GetTempFileName();
  try{
   File.WriteAllText(experienceFile,"101");
   dockOnTaskbar=true;
   LoadExperience();
   if(dockOnTaskbar||!hideAway||idleSleep||!neuralSignals)throw new Exception("Legacy experience flags");
   hideAway=false;idleSleep=true;neuralSignals=false;dockOnTaskbar=true;
   SaveExperience();
   hideAway=true;idleSleep=false;neuralSignals=true;dockOnTaskbar=false;
   LoadExperience();
   if(hideAway||!idleSleep||neuralSignals||!dockOnTaskbar)throw new Exception("Experience settings persistence");
  }finally{File.Delete(experienceFile);}
  Console.WriteLine("Focused idle, compact, demo and experience preferences PASS");
 }
}
