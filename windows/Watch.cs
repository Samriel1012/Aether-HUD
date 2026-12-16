using System;
using System.Diagnostics;
using System.Threading;
using System.IO;
using System.Windows.Forms;
partial class Hud {
 static Process FindClient(){
  var candidates=Process.GetProcessesByName("codex");
  Process found=null;
  foreach(var p in candidates){
   try{
    if(found==null && p.SessionId==session && p.MainModule.FileName.IndexOf(@"\app-server-daemon\",StringComparison.OrdinalIgnoreCase)<0 && !p.HasExited){
     found=p;continue;
    }
   }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   p.Dispose();
  }
  return found;
 }
 static void Watch(bool test){
  bool first;
  using(var gate=new Mutex(true,test?"AetherWatcherTest":"AetherCodexWatch",out first)){
   if(!first)return;
   do{
    try{
     using(var proc=FindClient()){
      if(test){
       Console.WriteLine(proc==null?"No client":"Watcher client PID "+proc.Id);
       return;
      }
      if(proc!=null){
       using(var child=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--auto"){UseShellExecute=false,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory})){
        proc.WaitForExit();
       }
      }
     }
    }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(IOException){}
    Thread.Sleep(1600);
   }while(true);
  }
 }
}
