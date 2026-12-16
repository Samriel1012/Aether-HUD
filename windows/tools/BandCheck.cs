class Check {
 static void Main(){
 foreach(int delay in new[]{0,40,140,500}){
 var q=new BeatBuffer();
 for(int t=0;t<600;t+=10)if(q.Read(t,t==0?1:0,delay)!=(t==delay?1:0))throw new System.Exception();
 }
 System.Console.WriteLine("Sync timing PASS");
 foreach(int freq in new[]{0,60,1000,8000}){
 var b=new Bass();var x=new float[480];float v=0;
 for(int j=0;j<100;j++){
 for(int i=0;i<480;i++)x[i]=(float)(.1*System.Math.Sin(2*System.Math.PI*freq*(480*j+i)/48000));
 v=b.Measure(x,480,1,48000);}
 System.Console.WriteLine(freq+"Hz "+v+" mid "+b.mids+" high "+b.highs);}
 var a=new Bass();a.idle=true;a.Begin();System.Threading.Thread.Sleep(650);System.Console.WriteLine(a.state+" delay "+a.delay);a.idle=false;System.Threading.Thread.Sleep(250);System.Console.WriteLine(a.state);a.closed=true;
 }
}


