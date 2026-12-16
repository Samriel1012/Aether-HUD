using System;
using System.IO;
using System.Windows.Forms;
using System.Speech.Recognition;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
partial class Hud{
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 [DllImport("kernel32.dll")]static extern bool AttachConsole(int id);
 [DllImport("kernel32.dll")]static extern bool FreeConsole();
 [DllImport("kernel32.dll")]static extern uint GetConsoleProcessList(int[] ids,int count);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateFile(string name,uint access,uint share,IntPtr security,uint create,uint flags,IntPtr template);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 [StructLayout(LayoutKind.Explicit,Size=20)]
 struct KeyRecord{
  [FieldOffset(0)]public ushort type;
  [FieldOffset(4)]public int down;
  [FieldOffset(8)]public ushort repeat;
  [FieldOffset(10)]public ushort key;
  [FieldOffset(12)]public ushort scan;
  [FieldOffset(14)]public ushort unicode;
 }
 [DllImport("kernel32.dll",EntryPoint="WriteConsoleInputW")]static extern bool WriteKeys(IntPtr input,KeyRecord[] keys,int count,out int written);
 static KeyRecord[] PromptKeys(string text){
  string message=Regex.Replace(text,@"\s+"," ").Trim();
  if(message.Length==0||message.Length>2000||message.StartsWith("/")||message.StartsWith("!"))return null;
  foreach(char ch in message)if(char.IsControl(ch))return null;
  var keys=new KeyRecord[2*(message.Length+1)];
  for(int i=0;i<=message.Length;i++){
   bool enter=i==message.Length;
   var k=new KeyRecord{type=1,repeat=1,down=1,key=(ushort)(enter?13:0),scan=(ushort)(enter?28:0),unicode=enter?(ushort)13:message[i]};
   keys[2*i]=k;k.down=0;keys[2*i+1]=k;
  }
  return keys;
 }
 SpeechRecognitionEngine speech;
 bool recording,pressed,voiceEnabled,invalidSpeech;
 string transcript="",voiceState="";
 double voiceUntil,heldAt;
 float mic;
 IntPtr origin;
 int voicePid;
 readonly string voiceFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice.enabled");
 static bool KeyHeld(int n){return (GetAsyncKeyState(n)&0x8000)!=0;}
 bool SameTarget(){
  try{
   int id;var h=GetForegroundWindow();GetWindowThreadProcessId(h,out id);
   return h==origin && Match(id) && client!=null && client.Id==voicePid && !client.HasExited && !suspended && !leaving;
  }catch{return false;}
 }
 [DllImport("kernel32.dll")]static extern bool AllocConsole();
 [DllImport("kernel32.dll",EntryPoint="ReadConsoleInputW")]static extern bool ReadKeys(IntPtr input,[Out] KeyRecord[] keys,int count,out int read);
 static void ConsoleTest(){
  if(!AllocConsole()){Console.WriteLine("No isolated console");return;}
  try{
   var input=CreateFile("CONIN$",0xC0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
   var keys=PromptKeys("hello world");int n;
   if(!WriteKeys(input,keys,keys.Length,out n)||n!=keys.Length)throw new Exception("Write failed");
   var received=new KeyRecord[64];
   if(!ReadKeys(input,received,64,out n)||n<keys.Length)throw new Exception("Read failed");
   CloseHandle(input);
  }finally{FreeConsole();}
 }
 bool DispatchVoice(string message){
  var keys=PromptKeys(message);
  if(keys==null||!SameTarget()||!AttachConsole(voicePid))return false;
  try{
   int[] ids=new int[32];uint count=GetConsoleProcessList(ids,ids.Length);
   if(count==0||count>ids.Length||Array.IndexOf(ids,voicePid)<0)return false;
   var input=CreateFile("CONIN$",0xC0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
   if(input==new IntPtr(-1))return false;
   try{int written;return SameTarget()&&WriteKeys(input,keys,keys.Length,out written)&&written==keys.Length;}
   finally{CloseHandle(input);}
  }finally{FreeConsole();}
 }
 void VoiceResult(string label){
  voiceState=status=label;voiceUntil=motion.Elapsed.TotalSeconds+1.4;
  heldBase=false;mic=0;
 }
 void CancelTalk(){
  var engine=speech;speech=null;recording=false;mic=0;transcript="";
  if(engine!=null){try{engine.RecognizeAsyncCancel();}catch{}engine.Dispose();}
 }
 void BeginTalk(){
  if(client==null||client.HasExited)return;
  origin=GetForegroundWindow();voicePid=client.Id;
  if(!SameTarget())return;
  try{
   var engine=speech=new SpeechRecognitionEngine(SpeechRecognitionEngine.InstalledRecognizers()[0]);
   engine.LoadGrammar(new DictationGrammar());
   engine.AudioLevelUpdated+=(o,e)=>{if(engine==speech&&recording)mic=Math.Min(1,e.AudioLevel/43f);};
   engine.SpeechRecognized+=(o,e)=>{if(engine==speech){if(e.Result.Confidence<.42f)invalidSpeech=true;else transcript+=" "+e.Result.Text;}};
   engine.SpeechRecognitionRejected+=(o,e)=>{if(engine==speech&&e.Result!=null&&e.Result.Text.Length>0)invalidSpeech=true;};
   engine.RecognizeCompleted+=(o,e)=>{
    if(engine!=speech||IsDisposed)return;
    string text=transcript.Trim();bool ok=!invalidSpeech&&!recording&&e.Error==null&&!e.Cancelled;
    speech=null;recording=false;engine.Dispose();transcript="";
    if(!ok||text.Length==0){VoiceResult("RETRY");return;}
    if(!DispatchVoice(text)){VoiceResult("NOT SENT");var draft=new Form{Text="Aether - not sent",Width=480,Height=180,StartPosition=FormStartPosition.CenterScreen};draft.Controls.Add(new TextBox{Multiline=true,Text=text,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical});draft.Show();return;}
    VoiceResult("SENT");
   };
   if(!KeyHeld(0x77)||!SameTarget()){CancelTalk();return;}
   engine.SetInputToDefaultAudioDevice();transcript="";invalidSpeech=false;recording=true;
   heldAt=motion.Elapsed.TotalSeconds;voiceState=status="LISTEN";SyncAudio();
   engine.RecognizeAsync(RecognizeMode.Multiple);
  }catch(Exception ex){CancelTalk();VoiceResult("MIC ERR");icon.ShowBalloonTip(4500,"Voice unavailable",ex.Message,ToolTipIcon.Warning);}
 }
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr handle,int id,uint modifiers,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr handle,int id);
 bool reserved;
 static bool PressOnce(ref bool held,bool down){
  bool start=down&&!held;held=down;return start;
 }
 void TalkHotkey(){
  if(!reserved||!voiceEnabled||leaving||suspended||!KeyHeld(0x77))return;
  if(!PressOnce(ref pressed,true)||speech!=null||!focused)return;
  if(status=="IDLE"||status=="DONE"||voiceState=="RETRY")BeginTalk();
 }
 void ReserveTalk(bool enable){
  if(reserved==enable)return;
  if(enable){reserved=RegisterHotKey(Handle,148,0x4000,0x77);if(!reserved){voiceEnabled=false;icon.ShowBalloonTip(3000,"Aether","F8 is unavailable.",ToolTipIcon.Warning);}}
  else{UnregisterHotKey(Handle,148);reserved=false;}
 }
 void SetupVoice(){
  voiceEnabled=File.Exists(voiceFile);
  var item=new MenuItem("Hold F8 to talk and send"){Checked=voiceEnabled};
  icon.ContextMenu.MenuItems.Add(item);
  var timer=new Timer{Interval=25};
  item.Click+=delegate{
   voiceEnabled=item.Checked=!item.Checked;
   try{if(voiceEnabled)File.WriteAllText(voiceFile,"on");else File.Delete(voiceFile);}catch(IOException){}
   if(!voiceEnabled){ReserveTalk(false);CancelTalk();voiceState="";status=pending;SyncAudio();}
   pressed=false;ReserveTalk(voiceEnabled&&focused&&!suspended&&!leaving);timer.Enabled=voiceEnabled;
  };
  timer.Tick+=delegate{
   if(!voiceEnabled){timer.Stop();item.Checked=false;return;}if(!pressed&&speech==null&&reserved!=(focused&&!suspended&&!leaving))ReserveTalk(focused&&!suspended&&!leaving);bool down=KeyHeld(0x77);double now=motion.Elapsed.TotalSeconds;
   if(speech!=null){
    if(!SameTarget()||KeyHeld(27)||now-heldAt>90||(!recording&&now-heldAt>6)){CancelTalk();VoiceResult("CANCEL");}
    else if(!down&&recording){
     recording=false;mic=0;voiceState=status="SENDING";heldAt=now;
     try{speech.RecognizeAsyncStop();}catch{CancelTalk();VoiceResult("RETRY");}
    }
   }
   else if(voiceState!=""&&now>voiceUntil){voiceState="";status=pending;SyncAudio();}
   if(!down)PressOnce(ref pressed,false);
  };
  Shown+=delegate{timer.Enabled=voiceEnabled&&!profiling;};
  FormClosed+=delegate{timer.Dispose();ReserveTalk(false);CancelTalk();};
 }
 static void VoiceTest(){try{
  bool held=false;int count=0;for(int cycle=0;cycle<2;cycle++){for(int i=0;i<150;i++)if(PressOnce(ref held,true))count++;PressOnce(ref held,false);}if(count!=2)throw new Exception("repeat");Console.WriteLine("300 keydown events, 2 holds PASS");
  var k=PromptKeys("hello\r\nworld");
  if(k.Length!=24||k[22].key!=13||k[23].down!=0||PromptKeys("!test")!=null||PromptKeys(" ")!=null)throw new Exception("keys");
  Console.WriteLine("Formatting PASS");ConsoleTest();Console.WriteLine("Isolated console test finished");using(var e=new SpeechRecognitionEngine(SpeechRecognitionEngine.InstalledRecognizers()[0])){
   e.LoadGrammar(new DictationGrammar());Console.WriteLine(e.RecognizerInfo.Culture+" dictation and prompt formatting PASS");
  }
 }catch(Exception err){Console.WriteLine(err.Message);} }
}




