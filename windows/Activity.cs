using System;
using System.Collections.Generic;
using System.Globalization;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class Hud {
 const int ActivityLimit=50;
 string activityFile=Path.Combine(DataDirectory(),"recent-activity.tsv");
 readonly List<Tuple<DateTime,string>> activity=new List<Tuple<DateTime,string>>();
 Form activityPanel;
 string lastActivityState="IDLE";

 static string ActivityLabel(string state){
  int index=Array.IndexOf(ColorStates,state);
  return index<0?state:ColorLabels[index];
 }

 void LoadActivity(){
  try{
   if(!File.Exists(activityFile)||new FileInfo(activityFile).Length>8192)return;
   foreach(var line in File.ReadLines(activityFile)){
    var fields=line.Split('\t');
    DateTime at;
    if(fields.Length==2&&Array.IndexOf(ColorStates,fields[1])>=0&&
       DateTime.TryParseExact(fields[0],"o",CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out at))
     AppendActivity(activity,at.ToUniversalTime(),fields[1]);
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }

 static void AppendActivity(List<Tuple<DateTime,string>> entries,DateTime time,string state){
  if(entries.Count>=ActivityLimit)entries.RemoveAt(0);
  entries.Add(Tuple.Create(time,state));
 }

 void RecordActivity(string next){
  if(next==lastActivityState||Array.IndexOf(ColorStates,next)<0)return;
  lastActivityState=next;
  AppendActivity(activity,DateTime.UtcNow,next);
  SaveActivity();
 }

 bool SaveActivity(){
  string temp=activityFile+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   var lines=new List<string>();
   foreach(var entry in activity)lines.Add(entry.Item1.ToString("o",CultureInfo.InvariantCulture)+"\t"+entry.Item2);
   File.WriteAllLines(temp,lines);
   if(File.Exists(activityFile))File.Replace(temp,activityFile,null);
   else File.Move(temp,activityFile);
   return true;
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
  finally{
   try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }

 void CheckActivity(){
  string original=activityFile;
  activityFile=Path.GetTempFileName();
  try{
   activity.Clear();lastActivityState="IDLE";
   RecordActivity("IDLE");RecordActivity("CODING");RecordActivity("CODING");RecordActivity("DONE");
   if(activity.Count!=2)throw new Exception("Activity duplicates");
   for(int i=0;i<55;i++)RecordActivity(i%2==0?"ACTIVE":"RUNNING");
   if(activity.Count!=ActivityLimit)throw new Exception("Activity cap");
   activity.Clear();LoadActivity();
   if(activity.Count!=ActivityLimit||activity[activity.Count-1].Item2!="ACTIVE")
    throw new Exception("Activity reload");
   activity.Clear();
   if(!SaveActivity())throw new Exception("Activity clear failed");
   LoadActivity();
   if(activity.Count!=0)throw new Exception("Activity clear failed");
   OpenActivity();
   if(activityPanel==null||!activityPanel.Visible)throw new Exception("Activity window");
   activityPanel.Close();
   Console.WriteLine("Activity window, persistence, limit and reset PASS");
  }finally{File.Delete(activityFile);activityFile=original;}
 }
 void OpenActivity(){
  if(activityPanel!=null&&!activityPanel.IsDisposed){activityPanel.Activate();return;}
  var dialog=activityPanel=new Form{Icon=Icon,
   Text="Aether HUD · Recent activity",StartPosition=FormStartPosition.CenterScreen,
   ClientSize=new Size(435,365),MinimumSize=new Size(380,275),
   BackColor=SettingsBackground,ForeColor=SettingsText,Font=new Font("Segoe UI",10),ShowInTaskbar=false
  };
  var caption=new Label{Dock=DockStyle.Top,Height=42,Padding=new Padding(12,12,6,0),
    Text="Recent Codex state changes",ForeColor=SettingsAccent};
  var list=new ListView{Dock=DockStyle.Fill,View=View.Details,HeaderStyle=ColumnHeaderStyle.Nonclickable,
    FullRowSelect=true,BackColor=SettingsPanel,ForeColor=SettingsText,BorderStyle=BorderStyle.None};
  list.Columns.Add("Local time",175);list.Columns.Add("State",205);
  var footer=new Panel{Dock=DockStyle.Bottom,Height=50};
  var clear=SettingsButton("Clear history",112);clear.Location=new Point(12,9);footer.Controls.Add(clear);
  var close=SettingsButton("Close",84);close.Location=new Point(135,9);footer.Controls.Add(close);
  close.Click+=delegate{dialog.Close();};dialog.CancelButton=close;
  dialog.Controls.Add(list);dialog.Controls.Add(footer);dialog.Controls.Add(caption);
  Tuple<DateTime,string> last=null;
  Action refresh=delegate{
   var latest=activity.Count==0?null:activity[activity.Count-1];
   if(ReferenceEquals(latest,last)&&list.Items.Count>0)return;
   last=latest;list.BeginUpdate();list.Items.Clear();
   if(activity.Count==0)list.Items.Add(new ListViewItem(new[]{"","No activity recorded"}));
   for(int i=activity.Count-1;i>=0;i--){
    var entry=activity[i];
    list.Items.Add(new ListViewItem(new[]{entry.Item1.ToLocalTime().ToString("g"),ActivityLabel(entry.Item2)}));
   }
   clear.Enabled=activity.Count>0;
   list.EndUpdate();
  };
  clear.Click+=delegate{
   if(MessageBox.Show(dialog,"Clear the activity history on this computer?",
       "Recent activity",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   var previous=activity.ToArray();activity.Clear();
   if(!SaveActivity()){
    activity.AddRange(previous);
    MessageBox.Show(dialog,"Could not clear saved activity.");
   }
   refresh();
  };
  var timer=new Timer{Interval=500};timer.Tick+=delegate{refresh();};
  dialog.FormClosed+=delegate{timer.Dispose();activityPanel=null;};
  refresh();timer.Start();dialog.Show();
 }
}
