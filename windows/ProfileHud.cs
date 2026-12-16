partial class Hud{
 static bool profiling; static void ProfileHud(){
  profiling=true;using(var hud=new Hud())using(var proc=System.Diagnostics.Process.GetCurrentProcess()){
   hud.Show();hud.intro=false;hud.bass.idle=false;
   foreach(bool gpu in new[]{false,true}){
    hud.want3D=gpu;hud.ApplyPower(System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus);
    if(gpu&&hud.orbital==null)break;
    foreach(string test in new[]{"full","mini","blend"}){
     hud.scale=test=="mini"?.4f:1;hud.status="IDLE";hud.palette=null;hud.over=false;
     double[] times=new double[64];var w=new System.Diagnostics.Stopwatch();double start=0;
     for(int i=-6;i<64;i++){
      if(i==0)start=proc.TotalProcessorTime.TotalMilliseconds;
      if(test=="blend" && i>=0&&i%18==0)hud.status=hud.status=="ACTIVE"?"RUNNING":"ACTIVE";
      w.Restart();hud.Render();if(gpu)hud.orbital.Draw(hud);
      System.Windows.Forms.Application.DoEvents();
      if(i>=0)times[i]=w.Elapsed.TotalMilliseconds;
      System.Threading.Thread.Sleep(10);
     }
     System.Array.Sort(times);
     System.Console.WriteLine("{0} {1} median {2:F2} p95 {3:F2} CPU {4:F2}",gpu?"3D":"2D",test,times[32],times[60],(proc.TotalProcessorTime.TotalMilliseconds-start)/64);
    }
   }
   hud.Drop3D();
  }
 }
}


