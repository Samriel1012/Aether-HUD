using System;
using System.IO;
using System.Media;
partial class Hud {
 bool sounds;
 int volume=35;
 double lastSound=-10;
 string soundFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sound-volume.txt");
 void LoadAudio(){
  try{int n;if(int.TryParse(File.ReadAllText(soundFile),out n)&&n>=-100&&n<=100){sounds=n>0;volume=Math.Max(1,Math.Abs(n));}}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void SaveAudio(){
  try{File.WriteAllText(soundFile,(sounds?volume:-volume).ToString());}catch(Exception){System.Windows.Forms.MessageBox.Show("Unable to save sound volume.");}
 }
 static byte[] Samples(string name,int gain){
  byte[] data=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Sounds",name+".wav"));
  for(int i=44;i+1<data.Length;i+=2){
   int sample=BitConverter.ToInt16(data,i)*gain/100;
   data[i]=(byte)sample;data[i+1]=(byte)(sample>>8);
  }
  return data;
 }
 void Cue(string name,bool preview=false){
  if((!sounds||suspended)&&!preview)return;
  double t=motion.Elapsed.TotalSeconds;
  if(!preview && t-lastSound<(name=="Active"?2:.36))return;
  lastSound=t;int gain=volume;
  System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   try{using(var stream=new MemoryStream(Samples(name,gain)))
    using(var player=new SoundPlayer(stream)){player.PlaySync();}}
   catch(Exception){}
  });
 }
 bool initialized;
 void ChangeCue(string next){
  if(initialized && status!=next){
   if(next=="DONE")Cue("Completed");
   else if(next=="INPUT")Cue("Input");
   else if(next=="ERROR")Cue("Error");
   else if(status=="IDLE"&&next=="ACTIVE")Cue("Active");
  }else if(!initialized&&next=="DONE")Cue("Completed");
  initialized=true;
 }
}


