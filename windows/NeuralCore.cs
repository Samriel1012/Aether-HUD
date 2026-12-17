using System;
using System.Collections.Generic;
using System.Windows.Media.Media3D;
using M=System.Windows.Media;

partial class Hud{
 partial class Orbital{
  const int NeuralNodeCount=136;
  const int NeuralBands=6;
  const double NeuralRadius=16.5;
  const double SpikeTravel=.26;
  const double SpikeDecay=.18;
  const int SpikeLimit=12;

  sealed class NeuralSpike{
   public int From,To,Depth;
   public double Starts;
   public readonly TranslateTransform3D Position=new TranslateTransform3D();
   public readonly ScaleTransform3D Size=new ScaleTransform3D(0,0,0);
  }

  readonly Point3D[] neuralPoints=new Point3D[NeuralNodeCount];
  readonly List<int>[] neuralNeighbors=new List<int>[NeuralNodeCount];
  readonly NeuralSpike[] neuralSpikes=new NeuralSpike[SpikeLimit];
  readonly M.SolidColorBrush spikeLight=new M.SolidColorBrush();
  readonly Model3DGroup firingNodes=new Model3DGroup();
  double lastSpikeEnd;
  readonly Random spikeRandom=new Random();
  double neuralClock,nextSpike=.9;
  int spikeCount;
  bool wasFiring,wasDone;
  readonly M.SolidColorBrush neuralThreads=new M.SolidColorBrush();
  readonly M.SolidColorBrush[] neuralNodes=new M.SolidColorBrush[NeuralBands];
  readonly AxisAngleRotation3D neuralYaw=new AxisAngleRotation3D(new Vector3D(.19,1,.24),0);
  readonly AxisAngleRotation3D neuralPitch=new AxisAngleRotation3D(new Vector3D(1,0,0),0);
  readonly TranslateTransform3D neuralOffset=new TranslateTransform3D();
  double neuralPhase,neuralSignalPhase;

  static void NeuralTriangle(MeshGeometry3D mesh,int a,int b,int c){
   mesh.TriangleIndices.Add(a);
   mesh.TriangleIndices.Add(b);
   mesh.TriangleIndices.Add(c);
  }

  static void AddNeuralNode(MeshGeometry3D mesh,Point3D point,double radius){
   int start=mesh.Positions.Count;
   mesh.Positions.Add(point+new Vector3D(0,0,radius));
   mesh.Positions.Add(point-new Vector3D(0,0,radius));
   mesh.Positions.Add(point+new Vector3D(radius,0,0));
   mesh.Positions.Add(point+new Vector3D(0,radius,0));
   mesh.Positions.Add(point-new Vector3D(radius,0,0));
   mesh.Positions.Add(point-new Vector3D(0,radius,0));
   for(int side=0;side<4;side++){
    int a=start+2+side,b=start+2+(side+1)%4;
    NeuralTriangle(mesh,start,a,b);
    NeuralTriangle(mesh,start+1,b,a);
   }
  }

  static void AddNeuralThread(MeshGeometry3D mesh,Point3D a,Point3D b){
   var side=Vector3D.CrossProduct(b-a,new Vector3D(0,0,1));
   if(side.LengthSquared<.0001)side=Vector3D.CrossProduct(b-a,new Vector3D(0,1,0));
   side.Normalize();
   side*=.105;
   int start=mesh.Positions.Count;
   mesh.Positions.Add(a-side);
   mesh.Positions.Add(a+side);
   mesh.Positions.Add(b+side);
   mesh.Positions.Add(b-side);
   NeuralTriangle(mesh,start,start+1,start+2);
   NeuralTriangle(mesh,start,start+2,start+3);
  }

  static GeometryModel3D NeuralModel(MeshGeometry3D mesh,M.SolidColorBrush brush){
   if(!mesh.IsFrozen)mesh.Freeze();
   var material=new MaterialGroup();
   material.Children.Add(new DiffuseMaterial(M.Brushes.Black));
   material.Children.Add(new EmissiveMaterial(brush));
   return new GeometryModel3D(mesh,material){BackMaterial=material};
  }

  void MakeNeuralCore(){
   var points=neuralPoints;
   var groups=new MeshGeometry3D[NeuralBands];
   var threads=new MeshGeometry3D();
   var connected=new bool[NeuralNodeCount,NeuralNodeCount];
   var random=new Random(7823);
   for(int i=0;i<NeuralBands;i++)groups[i]=new MeshGeometry3D();

   // Keep most nodes near the surface, with a smaller network visible through it.
   for(int i=0;i<points.Length;i++){
    double z=1-2*(i+.5)/points.Length;
    double angle=i*2.399963+random.NextDouble()*.18;
    double radius=NeuralRadius*(i%5==0?.48+random.NextDouble()*.36:.94+random.NextDouble()*.06);
    double ring=radius*Math.Sqrt(1-z*z);
    var point=new Point3D(ring*Math.Cos(angle),ring*Math.Sin(angle),z*radius);
    points[i]=point;
    neuralNeighbors[i]=new List<int>();
    int band=Math.Min(NeuralBands-1,(int)((point.X/NeuralRadius+1)*.5*NeuralBands));
    AddNeuralNode(groups[band],point,.31+random.NextDouble()*.29);
   }
   for(int i=0;i<points.Length;i++){
    var nearest=new int[3]{-1,-1,-1};
    var distances=new double[3]{double.MaxValue,double.MaxValue,double.MaxValue};
    for(int j=0;j<points.Length;j++){
     if(i==j)continue;
     double distance=(points[i]-points[j]).LengthSquared;
     for(int k=0;k<nearest.Length;k++){
      if(distance>=distances[k])continue;
      for(int n=nearest.Length-1;n>k;n--){
       nearest[n]=nearest[n-1];
       distances[n]=distances[n-1];
      }
      nearest[k]=j;
      distances[k]=distance;
      break;
     }
    }
    foreach(int j in nearest){
     if(connected[i,j])continue;
     connected[i,j]=connected[j,i]=true;
     neuralNeighbors[i].Add(j);
     neuralNeighbors[j].Add(i);
     AddNeuralThread(threads,points[i],points[j]);
    }
   }

   neuralCore.Children.Add(NeuralModel(threads,neuralThreads));
   for(int i=0;i<NeuralBands;i++){
    neuralNodes[i]=new M.SolidColorBrush();
    neuralCore.Children.Add(NeuralModel(groups[i],neuralNodes[i]));
   }

   var spark=new MeshGeometry3D();
   AddNeuralNode(spark,new Point3D(),.86);
   for(int i=0;i<neuralSpikes.Length;i++){
    var spike=new NeuralSpike();
    neuralSpikes[i]=spike;
    var motion=new Transform3DGroup();
    motion.Children.Add(spike.Size);
    motion.Children.Add(spike.Position);
    var model=NeuralModel(spark,spikeLight);
    model.Transform=motion;
    firingNodes.Children.Add(model);
   }

   // Share the globe's depth buffer so foreground glass can cross the network.
   var pose=new Transform3DGroup();
   pose.Children.Add(new RotateTransform3D(neuralPitch));
   pose.Children.Add(new RotateTransform3D(neuralYaw));
   pose.Children.Add(neuralOffset);
   pose.Children.Add(size3D);
   pose.Children.Add(coreOffset);
   neuralCore.Transform=pose;
   assembly.Children.Add(neuralCore);
  }

  void StartNeuralBurst(int branches,int maxDepth,int budget){
   int origin=spikeRandom.Next(NeuralNodeCount);
   var fired=new HashSet<int>{origin};
   if(spikeCount==0)neuralCore.Children.Add(firingNodes);
   spikeCount=0;
   for(int parent=-1;parent<spikeCount&&spikeCount<budget;parent++){
    int node=parent<0?origin:neuralSpikes[parent].To;
    int depth=parent<0?1:neuralSpikes[parent].Depth+1;
    if(depth>maxDepth)continue;
    double starts=parent<0?neuralClock:neuralSpikes[parent].Starts+SpikeTravel;
    var neighbors=neuralNeighbors[node];
    int offset=spikeRandom.Next(neighbors.Count);
    int children=parent<0?branches:depth==2&&maxDepth>2?2:1;
    for(int j=0;j<neighbors.Count&&children>0&&spikeCount<budget;j++){
     int target=neighbors[(offset+j)%neighbors.Count];
     if(!fired.Add(target))continue;
     var spike=neuralSpikes[spikeCount++];
     spike.From=node;spike.To=target;spike.Depth=depth;spike.Starts=starts;
     lastSpikeEnd=starts+SpikeTravel+SpikeDecay;
     children--;
    }
   }
  }

  void UpdateNeuralSpikes(double dt,bool firing,bool done,bool resting,bool enabled,M.Color tint){
   if(!enabled){
    if(spikeCount==0)return;
    neuralCore.Children.Remove(firingNodes);
    spikeCount=0;wasFiring=wasDone=false;nextSpike=neuralClock+.9;
    return;
   }
   neuralClock+=dt;
   if((done&&!wasDone)||(firing&&!wasFiring)||neuralClock>=nextSpike){
    StartNeuralBurst(done&&!wasDone?3:2,done||firing?4:2,done||firing?SpikeLimit:4);
    nextSpike=neuralClock+(firing?1.12+spikeRandom.NextDouble()*.22:
      resting?4.8+spikeRandom.NextDouble()*2.6:2.9+spikeRandom.NextDouble()*1.8);
   }
   wasDone=done;
   wasFiring=firing;
   if(spikeCount==0)return;
   if(neuralClock>=lastSpikeEnd){
    neuralCore.Children.Remove(firingNodes);
    spikeCount=0;
    return;
   }
   if(spikeLight.Color!=tint)spikeLight.Color=tint;
   for(int i=0;i<neuralSpikes.Length;i++){
    var spike=neuralSpikes[i];
    double age=neuralClock-spike.Starts;
    double size=0;
    if(i<spikeCount&&age>=0&&age<SpikeTravel+SpikeDecay){
     double progress=Math.Min(1,age/SpikeTravel);
     Point3D point=neuralPoints[spike.From]+(neuralPoints[spike.To]-neuralPoints[spike.From])*progress;
     spike.Position.OffsetX=point.X;
     spike.Position.OffsetY=point.Y;
     spike.Position.OffsetZ=point.Z;
     size=progress<1?.62+.28*Math.Exp(-age*28):1.17*(1-(age-SpikeTravel)/SpikeDecay);
    }
    if(spike.Size.ScaleX!=size)spike.Size.ScaleX=spike.Size.ScaleY=spike.Size.ScaleZ=size;
   }
  }

  void UpdateNeuralCore(Hud hud,double time,double dt,double signal){
   double arrival=hud.status=="RUNNING"&&hud.fx[0]?Stage(commandAge,.46,.66):1;
   double output=workLevel*Stage(deploy,.55,1)*(1-completionOpen)*arrival;
   double hit=Stage(commandAge,.49,.65)*(1-Stage(commandAge,.65,1.13));
   double activity=Math.Min(1,signal*arrival+(hud.fx[0]?hit*.58:0));
   neuralPhase=(neuralPhase+dt*(hud.status=="IDLE"?9*hud.IdleMotionScale:12+15*output))%360;
   double angle=neuralPhase*Math.PI/180;
   neuralYaw.Angle=neuralPhase+14*parallaxX;
   neuralPitch.Angle=19+12*Math.Sin(angle)+13*parallaxY;
   neuralOffset.OffsetX=.37*output*Math.Sin(time*27);
   neuralOffset.OffsetY=2+.37*output*Math.Sin(time*32);
   // The back of the sphere stays in front of the curved lens.
   if(neuralOffset.OffsetZ!=45)neuralOffset.OffsetZ=45;
   neuralSignalPhase=(neuralSignalPhase+dt*(1.4+4*output))%(2*Math.PI);

   var tint=hud.tone;
   if(hud.status=="IDLE")tint=Blend(tint,System.Drawing.Color.FromArgb(151,175,224),.75);
   UpdateNeuralSpikes(dt,output>.35,hud.status=="DONE",hud.status=="IDLE"||hud.sleeping,hud.neuralSignals,
    M.Color.FromRgb((byte)(226+.11*tint.R),(byte)(233+.08*tint.G),(byte)(242+.05*tint.B)));
   var threadColor=M.Color.FromRgb((byte)(56+.30*tint.R+33*activity),
     (byte)(62+.30*tint.G+33*activity),(byte)(73+.30*tint.B+33*activity));
   if(neuralThreads.Color!=threadColor)neuralThreads.Color=threadColor;
   for(int i=0;i<neuralNodes.Length;i++){
    double wave=.5+.5*Math.Cos(neuralSignalPhase-i*.88);
    double light=.53+.17*wave+activity*(.08+.18*wave);
    var nodeColor=M.Color.FromRgb((byte)(tint.R+(255-tint.R)*light),
     (byte)(tint.G+(255-tint.G)*light),(byte)(tint.B+(255-tint.B)*light));
    if(neuralNodes[i].Color!=nodeColor)neuralNodes[i].Color=nodeColor;
   }
  }
 }
}
