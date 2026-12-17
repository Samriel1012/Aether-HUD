using System;
using System.Diagnostics;
using System.Threading;
using System.IO;
using System.Windows.Forms;
partial class Hud {
 static bool CodexProcessName(string name){
  return string.Equals(name,"codex",StringComparison.OrdinalIgnoreCase)||
         string.Equals(name,"codex-x86_64-pc-windows-msvc",StringComparison.OrdinalIgnoreCase)||
         string.Equals(name,"codex-aarch64-pc-windows-msvc",StringComparison.OrdinalIgnoreCase);
 }
 static bool IsCodexClient(Process process){
  return process.SessionId==session&&!process.HasExited&&
     process.MainModule.FileName.IndexOf(@"\app-server-daemon\",StringComparison.OrdinalIgnoreCase)<0;
 }
 static Process FindClient(){
  string[] names={"codex","codex-x86_64-pc-windows-msvc","codex-aarch64-pc-windows-msvc"};
  foreach(var name in names){
   var found=FindNamedClient(name);
   if(found!=null)return found;
  }
  return null;
 }
 static Process FindNamedClient(string name){
  var candidates=Process.GetProcessesByName(name);
  Process found=null;
  foreach(var p in candidates){
   try{
    if(found==null && IsCodexClient(p)){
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
       string executable=ActiveWatcherExecutable();
       using(var child=Process.Start(new ProcessStartInfo(executable,"--auto"){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(executable)})){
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
