class Bench{
 public static void Run(System.Action render){
 for(int i=0;i<10;i++)render();
 var times=new double[100];
 var watch=new System.Diagnostics.Stopwatch();
 for(int i=0;i<100;i++){watch.Restart();render();times[i]=watch.Elapsed.TotalMilliseconds;}
 System.Array.Sort(times);
 System.Console.WriteLine("median "+times[50]+" p95 "+times[94]);
 }
}
