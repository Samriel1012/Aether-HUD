const el=id=>document.getElementById(id),bg=el('back'),fg=el('topper'),sphere=el('sphere');
for(let c of [bg,fg,sphere]){c.width=640;c.height=688}
const back=bg.getContext('2d'),front=fg.getContext('2d'),pi=Math.PI,tau=pi*2;
const palette={IDLE:[108,111,119],ACTIVE:[0,192,255],WORKING:[45,154,255],CODING:[24,170,255],INPUT:[255,207,54],RUNNING:[255,149,27],ERROR:[255,80,52],DONE:[34,255,146],OFFLINE:[230,100,80]};
const rates={IDLE:9,ACTIVE:31,WORKING:42,CODING:56,RUNNING:78,INPUT:14,ERROR:19,DONE:23};
const glyph={ACTIVE:'\u2022\u2022\u2022',WORKING:'\u2022\u2022\u2022',RUNNING:'>_',CODING:'</>',INPUT:'\u2161',ERROR:'!',DONE:'\u2713',OFFLINE:'\u00d7'};
let d={opts:{},bands:[0,0,0],status:'IDLE',context:-1,stats:[0,0]},started=0,ending=null,last=0,angle=0,speed=3.15,beat=0,dx=0,dy=0,scale=1,age=0,live=false,col=palette.IDLE.slice(),globe,failed=false;
let awaySlide=0,lastSlide=-1;
let parked=false,nextFrameAt=0,lastFramePeriod=0,completionProgress=0;
let awayEdge=[1,0];
function receive(x){
 if(x.peekPosition){
  const marker=el('peek-tab');
  if(marker){
   marker.style.left=x.peekPosition[0]+'px';
   marker.style.top=x.peekPosition[1]+'px'
  }
 }
 if(typeof x.peekTab==='boolean'){
  parked=x.peekTab;
  const marker=el('peek-tab');
  if(marker)marker.style.display=x.peekTab?'block':'none';
  for(const layer of [bg,sphere,fg])layer.style.visibility=x.peekTab?'hidden':'visible'
 }
 if(x.park){parked=true;return}
 if(x.launch){
  const now=performance.now();
  if(!x.returning&&!x.resume){
   coreMotion=neuralSignalPhase=0;
   resetNeuralSpikes();
   completionProgress=nextIdleMotion=idleMotionStart=idleStrength=0;
   idleMotion=-1;
   workLevel=workPhase=workRate=0;
   scale=zoomTarget=1;
   zoomVelocity=0;
   started=age=now
  }else{
   // A peek resumes the current pose, even if the last launch was interrupted.
   started=Math.min(started,now-2000);
   nextIdleMotion=0
  }
  quietSince=null;
  commandAt=-Infinity;
  startParticles=!x.returning&&!x.resume;
  parked=false;
  nextFrameAt=lastFramePeriod=0;
  last=now;
  awaySlide=x.returning?1:0;
  awayEdge=x.awayEdge||[1,0];
  d.away=false;
  ending=null;
  beat=0;
  d.bands=[0,0,0];
  if(!live){live=true;requestAnimationFrame(draw)}
  return
 }
 if(x.exit){ending=performance.now();return}
 if(x.status&&x.status!==d.status){
  age=performance.now();
  if(x.status==='RUNNING')commandAt=age
 }
 if(x.command && x.command!==d.command && !['IDLE','DONE','ERROR'].includes(x.status))
  commandAt=performance.now();
 Object.assign(d,x)
}
function arc(c,r,a,len,w,color){c.beginPath();c.arc(0,0,r,a,a+len);c.strokeStyle=color;c.lineWidth=w;c.stroke()}
function circle(c,r,f){c.fillStyle=f;c.beginPath();c.arc(0,0,r,0,tau);c.fill()}
function glow(c,r,colors){const g=c.createRadialGradient(0,0,0,0,0,r);colors.forEach((v,i)=>g.addColorStop(i/(colors.length-1),v));circle(c,r,g)}
function text(c,s,y,h,color){c.fillStyle=color;c.font='bold '+h+'px monospace';c.textAlign='center';c.textBaseline='middle';c.fillText(s,0,y)}
let zoomVelocity=0,zoomTarget=1;
function easeZoom(target,dt){
 if(target!==zoomTarget)dt=Math.min(dt,1/60);
 zoomTarget=target;
 if(scale===target&&zoomVelocity===0)return;
 const delta=scale-target,decay=Math.exp(-18*dt),v=zoomVelocity+18*delta;
 scale=target+(delta+v*dt)*decay;
 zoomVelocity=(zoomVelocity-18*v*dt)*decay;
 if(Math.abs(target-scale)<.001&&Math.abs(zoomVelocity)<.02){scale=target;zoomVelocity=0}
}
const pulseHz={ACTIVE:.68,WORKING:.84,CODING:1,RUNNING:1.16};
let workPhase=0,workLevel=0,workRate=0;
function workPulse(state,dt){
 const hz=pulseHz[state]||0;
 if(!hz&&workLevel<.002){workLevel=workPhase=workRate=0;return 0}
 if(!workRate)workRate=hz;
 if(hz)workRate+=(hz-workRate)*(1-Math.exp(-6*dt));
 workLevel+=((hz?1:0)-workLevel)*(1-Math.exp(-10*dt));
 workPhase=(workPhase+workRate*dt)%1;
 const wave=.5-.5*Math.cos(tau*workPhase);
 return workLevel*wave*wave
}
function stage(x,a,b){
 const u=Math.max(0,Math.min(1,(x-a)/(b-a)));
 return u*u*(3-2*u)
}
let nextIdleMotion=0,idleMotionStart=0,idleMotion=-1,idleStrength=0;
function idleEffect(quiet,t,dt){
 if(!quiet)nextIdleMotion=0;
 else if(!nextIdleMotion)nextIdleMotion=t+16+Math.random()*18;
 else if(t>=nextIdleMotion){
  idleMotion=idleMotion<0?Math.floor(Math.random()*3):(idleMotion+1+Math.floor(Math.random()*2))%3;
  idleMotionStart=t;
  nextIdleMotion=t+22+Math.random()*23
 }
 idleStrength+=((quiet?1:0)-idleStrength)*(1-Math.exp(-9*dt));
 const progress=(t-idleMotionStart)/3.6;
 const envelope=idleMotion>=0&&progress>=0&&progress<1?Math.sin(pi*progress)**2*idleStrength:0;
 return {tilt:idleMotion===0?envelope:0,ripple:idleMotion===1?envelope:0,flare:idleMotion===2?envelope:0,progress}
}
let coreMotion=0,neuralSignalPhase=0,quietSince=null,commandAt=-Infinity,startParticles=true;
function statusText(c,label,y,height,width,color,now){
 const gradient=c.createLinearGradient(-width/2,y,width/2,y);
 const head=.09+.82*((now/2800)%1);
 const tone=mix=>'rgb('+color.map(channel=>Math.round(channel+(255-channel)*mix)).join(',')+')';
 gradient.addColorStop(0,tone(.69));
 gradient.addColorStop(head*.72,tone(.88));
 gradient.addColorStop(head,'white');
 gradient.addColorStop(head+(1-head)*.28,tone(.88));
 gradient.addColorStop(1,tone(.69));
 text(c,label,y,height,gradient)
}
function startupDust(c,t,color){
 const opacity=stage(t,0,.24)*(1-stage(t,.72,1.36));
 if(opacity<=0)return;
 for(let i=0;i<28;i++){
  const gather=stage(t,.04+(i%7)*.038,1.18+(i%7)*.02);
  const radius=142-(i%6)*4-(55+(i%4)*7)*gather;
  const angle=i*2.399963+1.25*gather;
  c.save();c.translate(Math.cos(angle)*radius,Math.sin(angle)*radius);
  c.globalAlpha=opacity*(.36+(i%4)*.19);
  circle(c,1+(i%3)*.5,color);c.restore()
 }
}
function transferDots(c,elapsed,color){
 if(elapsed<.32||elapsed>.68)return;
 const progress=stage(elapsed,.32,.68);
 const opacity=stage(elapsed,.32,.39)*(1-stage(elapsed,.61,.68));
 c.save();c.globalAlpha=opacity;
 for(let i=0;i<6;i++){
  const angle=i*tau/6+(i%2?1:-1)*progress*.75;
  const radius=102*(1-progress);
  c.save();c.translate(radius*Math.cos(angle),radius*Math.sin(angle));
  circle(c,2.1+.7*progress,color);c.restore()
 }
 c.restore()
}
// Keep the graph fixed across frames. Project it onto the canvas as the core turns.
const neuralRadius=25;
const neuralNodes=Array.from({length:136},(_,i)=>{
 const z=1-2*(i+.5)/136;
 const angle=i*2.399963+.16*Math.sin(i*7.3);
 const variation=(Math.sin(i*41.73)+1)*.5;
 const radius=neuralRadius*(i%5===0?.48+.36*variation:.94+.06*variation);
 const ring=radius*Math.sqrt(1-z*z);
 const x=ring*Math.cos(angle);
 return {x,y:ring*Math.sin(angle),z:z*radius,r:.44+.28*variation,band:Math.floor((x/neuralRadius+1)*3)}
});
const neuralLinks=[];
const neuralNeighbors=neuralNodes.map(()=>[]);
{
 const seen=new Set();
 neuralNodes.forEach((a,i)=>{
  const nearest=neuralNodes.map((b,j)=>({j,d:i===j?Infinity:(a.x-b.x)**2+(a.y-b.y)**2+(a.z-b.z)**2}));
  nearest.sort((a,b)=>a.d-b.d);
  for(const {j} of nearest.slice(0,3)){
   const key=Math.min(i,j)*neuralNodes.length+Math.max(i,j);
   if(seen.has(key))continue;
   seen.add(key);
   neuralLinks.push([i,j]);
   neuralNeighbors[i].push(j);
   neuralNeighbors[j].push(i)
  }
 })
}
const projectedNodes=neuralNodes.map(()=>({x:0,y:0,z:0}));
const bandIndices=Array.from({length:6},()=>[]);
neuralNodes.forEach((node,index)=>bandIndices[node.band].push(index));
const neuralLight=new Float64Array(6);
const spikeTravel=.26,spikeDecay=.18,spikeLimit=12;
const neuralSpikes=[];
let neuralClock=0,nextSpike=.9,wasFiring=false,wasDone=false;
function resetNeuralSpikes(){
 neuralClock=0;
 nextSpike=.9;
 wasFiring=wasDone=false;
 neuralSpikes.length=0
}

function startNeuralBurst(branches,maxDepth,budget){
 const origin=Math.floor(Math.random()*neuralNodes.length);
 const fired=new Set([origin]);
 neuralSpikes.length=0;
 for(let parent=-1;parent<neuralSpikes.length&&neuralSpikes.length<budget;parent++){
  const prior=neuralSpikes[parent];
  const depth=prior?prior.depth+1:1;
  if(depth>maxDepth)continue;
  const from=prior?prior.to:origin;
  const starts=prior?prior.starts+spikeTravel:neuralClock;
  const neighbors=neuralNeighbors[from];
  const offset=Math.floor(Math.random()*neighbors.length);
  let children=prior?(depth===2&&maxDepth>2?2:1):branches;
  for(let i=0;i<neighbors.length&&children>0&&neuralSpikes.length<budget;i++){
   const to=neighbors[(i+offset)%neighbors.length];
   if(fired.has(to))continue;
   fired.add(to);
   neuralSpikes.push({from,to,depth,starts});
   children--
  }
 }
}

function updateNeuralSpikes(dt,firing,done,resting){
 neuralClock+=dt;
 if((done&&!wasDone)||(firing&&!wasFiring)||neuralClock>=nextSpike){
  startNeuralBurst(done&&!wasDone?3:2,done||firing?4:2,done||firing?spikeLimit:4);
  nextSpike=neuralClock+(firing?1.12+Math.random()*.22:
   resting?4.8+Math.random()*2.6:2.9+Math.random()*1.8)
 }
 wasFiring=firing;
 wasDone=done
}

function drawNeuralSpikes(c,front,ink){
 for(const spike of neuralSpikes){
  const age=neuralClock-spike.starts;
  if(age<0||age>=spikeTravel+spikeDecay)continue;
  const a=projectedNodes[spike.from],b=projectedNodes[spike.to];
  const progress=Math.min(1,age/spikeTravel);
  if((a.z+(b.z-a.z)*progress>=0)!==front)continue;
  const headX=a.x+(b.x-a.x)*progress,headY=a.y+(b.y-a.y)*progress;
  const opacity=(progress<1?1:1-(age-spikeTravel)/spikeDecay)*(front?1:.63);
  c.globalAlpha=opacity;
  if(progress<1){
   const tail=Math.max(0,progress-.45);
   c.strokeStyle=ink(.94);
   c.lineWidth=front?1.35:.92;
   c.beginPath();
   c.moveTo(a.x+(b.x-a.x)*tail,a.y+(b.y-a.y)*tail);
   c.lineTo(headX,headY);
   c.stroke()
  }
  c.save();
  c.translate(headX,headY);
  circle(c,progress<1?(front?1.08:.81):1.68,'#f5fbff');
  c.restore()
 }
 c.globalAlpha=1
}
function drawNeuralCore(c,motion,dx,dy,color,signal,time,output){
 const tint=color.map(Math.round).join(',');
 const ink=alpha=>'rgba('+tint+','+alpha+')';
 const yaw=motion+.24*dx,pitch=.33+.2*Math.sin(motion)+.23*dy;
 const cy=Math.cos(yaw),sy=Math.sin(yaw),cp=Math.cos(pitch),sp=Math.sin(pitch);
 for(let i=0;i<neuralNodes.length;i++){
  const a=neuralNodes[i],p=projectedNodes[i];
  const y=a.y*cp-a.z*sp,z=a.y*sp+a.z*cp;
  p.z=z*cy-a.x*sy;
  const perspective=230/(230-p.z);
  p.x=(a.x*cy+z*sy)*perspective;
  p.y=y*perspective
 }
 for(let i=0;i<neuralLight.length;i++){
  const wave=.5+.5*Math.cos(neuralSignalPhase-i*.88);
  neuralLight[i]=.50+.19*wave+signal*(.08+.20*wave)
 }
 c.save();
 c.translate(.56*output*Math.sin(time*27),-3+.56*output*Math.sin(time*32));
 glow(c,31,[ink(.06+.23*signal),ink(.08+.18*signal),ink(0)]);
 for(const front of [false,true]){
  c.beginPath();
  for(const [i,j] of neuralLinks){
   const a=projectedNodes[i],b=projectedNodes[j];
   if((a.z+b.z>=0)!==front)continue;
   c.moveTo(a.x,a.y);
   c.lineTo(b.x,b.y)
  }
  c.lineWidth=front?.53:.36;
  c.strokeStyle=ink(front?.52+.25*signal:.29+.23*signal);
  c.stroke();
  for(let band=0;band<neuralLight.length;band++){
   c.beginPath();
   for(const i of bandIndices[band]){
    const a=neuralNodes[i],p=projectedNodes[i];
    if((p.z>=0)!==front)continue;
    const radius=a.r*(front?1.1:.75)*(1+.35*signal);
    c.moveTo(p.x+radius,p.y);
    c.arc(p.x,p.y,radius,0,tau)
   }
   const alpha=neuralLight[band]*(front?1:.54);
   c.fillStyle='rgba(236,243,255,'+alpha+')';
   c.fill()
  }
  drawNeuralSpikes(c,front,ink);
 }
 c.restore()
}
function draw(now){
 let o=d.opts,t=(now-started)/1000,fade=ending===null?0:Math.min(1,(now-ending)/850);
 if(parked||fade>=1){live=false;return}
 requestAnimationFrame(draw);
 const quiet=o.idleSleep===true&&!d.demo&&!d.preview&&d.status==='IDLE'&&!d.hover&&Math.max(...d.bands)<.035;
 if(!quiet)quietSince=null;
 else if(quietSince===null)quietSince=now;
 const asleep=quietSince!==null&&now-quietSince>=14000;
 const zoom=d.compact&&t>1.8?.4:asleep?.58:1;
 const animated=(!d.compact&&!asleep)||t<2||fade||d.away||awaySlide>0||d.bands[0]>.03||scale!==zoom||now-age<620;
 const period=animated?1000/(d.ac===true?60:30):64;
 if(period!==lastFramePeriod||!nextFrameAt)nextFrameAt=now;
 lastFramePeriod=period;
 if(now+0.75<nextFrameAt)return;
 nextFrameAt+=period;
 if(nextFrameAt<=now)nextFrameAt=now+period;
 const dt=Math.min(.1,Math.max(0,now-last)/1000);
 last=now;
 if(awaySlide===0)awayEdge=d.awayEdge||[1,0];
 awaySlide=Math.max(0,Math.min(1,awaySlide+(d.away?dt:-dt)/.42));
 const slide=100*stage(awaySlide,0,1);
 if(awaySlide!==lastSlide){
  const transform='translate('+awayEdge[0]*slide+'%,'+awayEdge[1]*slide+'%)';
  for(const layer of [bg,sphere,fg])layer.style.transform=transform;
  lastSlide=awaySlide
 }
 let k=1-Math.exp(-dt*8),state=d.status,target=(d.colors&&d.colors[state])||palette[state]||palette.ACTIVE;
 if(ending===null)easeZoom(zoom,dt);
 let s=scale*(1-.95*fade*fade);
 const offset=(1-scale)/.6;
 const x=160+(d.compactX??91)*offset,y=160+(d.compactY??-91)*offset;
 const targetSpeed=state==="IDLE"?rates.IDLE*(o.idleSpeed??35)/100*(asleep?.52:1):rates[state]||25;
 speed+=(targetSpeed-speed)*k;angle+=speed*dt*pi/180;
 col=col.map((v,i)=>v+k*(target[i]-v));
 let rgb=col.map(Math.round).join(','),a=v=>'rgba('+rgb+','+v+')',ice='rgb('+col.map(v=>Math.round(145+v*.42)).join(',')+')';
 beat=state==='IDLE'?Math.max(d.bands[0],beat*Math.exp(-dt*11)):0;
 const cursorX=((d.dx||0)-(x-160))/(110*scale);
 const cursorY=((d.dy||0)-(y-160))/(110*scale);
 const distance=Math.hypot(cursorX,cursorY);
 const influence=o.tilt?(1-stage(distance,1.25,2.6))/Math.sqrt(.35+distance*distance):0;
 const tracking=1-Math.exp(-dt*10);
 dx+=(cursorX*influence-dx)*tracking;
 dy+=(cursorY*influence-dy)*tracking;
 let err=o.weather&&state==='ERROR',jitter=err?.05*Math.sin(t*21):0;
 let gpu=(d.ac===true?o.globe:d.ac===false&&o.battery3D)&&!failed;
 if(gpu&&!globe){try{globe=createGlobe(sphere)}catch(e){console.warn(e)}failed=!globe;gpu=!!globe}
 const deploy=Math.min(1,(ending===null?t:(ending-started)/1000)/1.7)*(1-fade);
 const idle=idleEffect(gpu&&!asleep&&state==='IDLE'&&ending===null&&!d.compact&&scale>.98&&deploy>=1&&beat<.035,t,dt);
 const orbit=gpu?stage(deploy,.43,1):1;
 const commandAge=(now-commandAt)/1000;
 const commandActive=o.energy&&commandAge<.7&&!['IDLE','INPUT','DONE','ERROR'].includes(state);
 const arrival=state==='RUNNING'&&o.energy?stage(commandAge,.46,.66):1;
 const hit=o.energy?stage(commandAge,.49,.65)*(1-stage(commandAge,.65,1.13)):0;
 const revealCore=state==='DONE'||state==='INPUT';
 if(gpu)s=scale;
 sphere.style.display=gpu?'block':'none';
 for(let c of [back,front]){
  c.globalAlpha=1;c.setTransform(2,0,0,2,0,0);c.clearRect(0,0,320,344);c.translate(x,y);c.scale(s,s)
 }
 for(let c of [bg,sphere,fg])c.style.opacity=gpu?stage(deploy,0,.13):Math.min(1,t*3)*(1-fade)
 back.save();
 if(gpu){
  const reveal=stage(deploy,.24,.79);
  back.globalAlpha=reveal;
  back.scale(.55+.45*reveal,.55+.45*reveal)
 }
 glow(back,139,[a(.84),a(.55),a(0)]);circle(back,104,'#07101ae8');arc(back,104,0,tau,1,a(.95));back.restore();
 completionProgress=Math.max(0,Math.min(1,completionProgress+(revealCore?dt:-dt)/.22));
 if(gpu){
  const completionOpen=stage(completionProgress,0,1);
  const signal=Math.min(1,workPulse(state,dt)*stage(deploy,.55,1)*arrival+hit*.58);
  const respiration=Math.sin(t*2*pi/7),core=(1+.105*signal)*(.001+.999*stage(deploy,0,.24)+.08*(stage(deploy,.1,.23)-stage(deploy,.23,.38)))*(1+.03*respiration)*(1+.19*offset);
  const coreX=-5*dx,coreY=-5*dy;
  globe(x,y,9.12*s*(1+.06*respiration+.1*beat)*(asleep?.76:1),angle*1.85,-.56*dx+.72*idle.tilt,.56*dy-.4*idle.tilt,jitter,col,beat+.8*idle.flare,o.energy&&state!=='IDLE'&&state!=='RUNNING'?angle*4:-1,deploy,s*core,idle.ripple,idle.progress,completionOpen,[s*coreX,s*coreY],commandActive?commandAge:-1,state==='INPUT'?completionOpen:0,scale<.64);
  let c=back;c.save();c.translate(coreX,coreY);c.scale(core,core);
  glow(c,56,[ice,a(.72),a(0)]);circle(c,42,'#06111d');
  let metal=c.createLinearGradient(-24,-39,22,40);['#14222c','#daeaff','#12171f','#34414d','#030410','#e3efff','#364855'].forEach((v,i)=>metal.addColorStop(i/6,v));
  arc(c,40,0,tau,4,metal);
  for(let j=0;j<6;j++)arc(c,35,angle+j*pi/3,.73,1.6,ice);
  glow(c,32,['#0b1926','#020814','#061222',a(.96)]);arc(c,32,0,tau,1,ice);
  const neuralColor=state==='IDLE'?col.map((v,i)=>.25*v+.75*[151,175,224][i]):col;
  const output=workLevel*stage(deploy,.55,1)*(1-completionOpen)*arrival;
  coreMotion=(coreMotion+dt*(state==='IDLE'?.157*(o.idleSpeed??35)/100:.21+.262*output))%tau;
  neuralSignalPhase=(neuralSignalPhase+dt*(1.4+4*output))%tau;
  if(o.neuralSignals!==false)updateNeuralSpikes(dt,output>.35,state==='DONE',state==='IDLE'||asleep);
  else if(neuralSpikes.length)resetNeuralSpikes();
  drawNeuralCore(c,coreMotion,dx,dy,neuralColor,signal,t,output);
  c.restore()

 }else{
  arc(back,108,0,tau,1,a(.32));
  arc(back,92,0,tau,7,a(.27));
  arc(back,69,0,tau,1,a(.24));
  for(let j=0;j<4;j++){
   const theta=j*pi/2+angle;
   arc(back,92,theta,.855,6,a(1));
   arc(back,92,theta+.907,.14,2.8,ice);
   arc(back,105,theta-.105,.506,1.5,a(.7));
   arc(back,70,-theta,.559,2.8,a(.62))
  }
  if(scale>.55)for(let j=0;j<48;j++)
   arc(back,80,j*tau/48-angle*.32,.012,j%4?3:7,a(.63));
  if(beat>.04)arc(back,64,angle,.785+beat*pi,3,a(.65));
  glow(back,51,['#081421','#0a1522',a(.82)]);
  arc(back,51,0,tau,1.5,a(.86));
  arc(back,47,3.58,1.31,1.05,ice);
  arc(back,47,.44,.925,1.4,a(.6));
  const stateGlyph=['CODING','RUNNING','INPUT','ERROR','OFFLINE','DONE'].includes(state)?glyph[state]:null;
  if(stateGlyph)text(back,stateGlyph,0,state==='DONE'?45:33,ice);
  else{
   back.save();back.rotate(angle*.11);
   const logoScale=2.55+.36*beat;
   back.scale(logoScale,logoScale);back.translate(-12,-12);
   back.fillStyle=ice;back.fill(logo,'evenodd');back.restore()
  }
  if(state==='DONE'){
   const progress=stage((now-age)/1000,0,.75);
   if(progress<1)arc(front,51+progress*53,0,tau,1.7,a(.85*(1-progress)))
  }
 }
 if(gpu&&orbit>0){
  front.save();
  if(gpu){
   front.translate(7*dx,7*dy);
   front.transform(1-.12*Math.abs(dx),.12*dy,.12*dx,1-.12*Math.abs(dy),0,0)
  }
  for(let i=0;i<3;i++)arc(front,135*orbit,i*tau/3-angle*.47+1.75*(1-orbit),.71,1.35*orbit,ice);
  front.restore()
 }
 if(commandActive)transferDots(front,commandAge,ice);
 if(gpu&&startParticles&&t<1.36)startupDust(front,t,ice);
 if(gpu&&state==='DONE'){
  const ageSeconds=(now-age)/1000;
  const progress=stage(ageSeconds,.20,.94);
  if(ageSeconds>=.20&&progress<1)
   arc(front,52+112*progress,0,tau,2.5-progress*1.7,a(.87*stage(ageSeconds,.20,.28)*(1-progress)))
 }
 if(gpu)front.globalAlpha=stage(deploy,.48,.89);
 if(o.context&&d.context>=0){
  arc(front,124,0,tau,2,a(.3));arc(front,124,-pi/2,tau*d.context/100,2.5,d.context<15?'#ff7957':ice)
 }
 if(o.music&&state==='IDLE')for(let i=0;i<72;i++){let h=d.bands[Math.floor(i/8)%3]*16;if(h>.3)arc(front,110+h/2,i*tau/72,.022,h,ice)}
 if(err)for(let j=0;j<7;j++){let v=(t*1.7+j*.37)%1;arc(front,72+v*51,j*2.41+Math.floor(t*1.7+j*.37),.067,2,'rgba(255,207,122,'+(1-v)+')')}
 if(!gpu&&startParticles&&t<1.4)for(let i=0;i<110;i++){let r=(1-t/1.4)*139+8;arc(front,r,i*2.4+t,.022,2,ice)}
 if(d.hover&&scale>.88&&state!=='DONE'){
  if(o.context&&d.context>=0)text(front,'CONTEXT ~'+d.context+'% LEFT',-146,12,ice)
  front.fillStyle='#07101af5';front.fillRect(-104,132,208,48);
  statusText(front,state+'   '+Math.floor((now-age)/1000)+'s',145,14,190,col,now);text(front,'CPU '+d.stats[0]+'%   RAM '+d.stats[1]+'%',166,13,ice)
 }else if((o.label&&(scale>.76||gpu))||state==='DONE'){
  front.fillStyle='#06101af5';front.fillRect(-80,132,160,34);front.strokeStyle=a(1);front.lineWidth=1;front.strokeRect(-80,132,160,34);
  statusText(front,state==='DONE'?'\u2713 Job completed':state,150,16,145,col,now)
 }
}
