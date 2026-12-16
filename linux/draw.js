const el=id=>document.getElementById(id),bg=el('back'),fg=el('topper'),sphere=el('sphere');
for(let c of [bg,fg,sphere]){c.width=640;c.height=688}
const back=bg.getContext('2d'),front=fg.getContext('2d'),pi=Math.PI,tau=pi*2;
const palette={IDLE:[108,111,119],ACTIVE:[0,192,255],WORKING:[45,154,255],CODING:[24,170,255],INPUT:[255,207,54],RUNNING:[255,149,27],ERROR:[255,80,52],DONE:[34,255,146],OFFLINE:[230,100,80],LISTEN:[44,235,183]};
const rates={IDLE:9,ACTIVE:31,WORKING:42,CODING:56,RUNNING:78,INPUT:14,ERROR:19,DONE:23};
const glyph={ACTIVE:'\u2022\u2022\u2022',WORKING:'\u2022\u2022\u2022',RUNNING:'>_',CODING:'</>',INPUT:'\u2161',ERROR:'!',DONE:'\u2713',OFFLINE:'\u00d7',LISTEN:'|||'};
let d={opts:{},bands:[0,0,0],status:'IDLE',context:-1,stats:[0,0]},started=0,ending=null,last=0,angle=0,speed=9,beat=0,dx=0,dy=0,scale=1,age=0,live=false,col=palette.IDLE.slice(),globe,failed=false;
function receive(x){
 if(x.launch){workLevel=workPhase=workRate=0;scale=zoomTarget=1;zoomVelocity=0;beat=0;started=performance.now();ending=null;age=started;d.bands=[0,0,0];if(!live){live=true;requestAnimationFrame(draw)}return}
 if(x.exit){ending=performance.now();return}
 if(x.status&&x.status!==d.status)age=performance.now();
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
function draw(now){
 let o=d.opts,t=(now-started)/1000,fade=ending===null?0:Math.min(1,(now-ending)/850);
 if(fade>=1){live=false;return}
 requestAnimationFrame(draw);
 const dt=Math.min(.1,(now-last)/1000),fast=t<2||fade||d.bands[0]>.03||scale!==(d.compact?.4:1)||now-age<620;
 if(dt<(fast?.014:d.compact?.064:.029))return;last=now;
 let k=1-Math.exp(-dt*8),state=d.status,target=palette[state]||palette.ACTIVE;
 if(ending===null)easeZoom(d.compact&&t>1.8?.4:1,dt);
 let s=scale*(1-.95*fade*fade),offset=91*(1-scale)/.6,anchor=d.anchor??2,x=160+(anchor%3-1)*offset,y=160+(Math.floor(anchor/3)-1)*offset;
 speed+=((rates[state]||25)-speed)*k;angle+=speed*dt*pi/180;
 col=col.map((v,i)=>v+k*(target[i]-v));
 let rgb=col.map(Math.round).join(','),a=v=>'rgba('+rgb+','+v+')',ice='rgb('+col.map(v=>Math.round(145+v*.42)).join(',')+')';
 beat=state==='IDLE'?Math.max(d.bands[0],beat*Math.exp(-dt*11)):0;
 let len=Math.hypot(d.dx||0,d.dy||0,250);
 dx+=((o.tilt?.23*(d.dx||0)/len:0)-dx)*k;dy+=((o.tilt?.23*(d.dy||0)/len:0)-dy)*k;
 let err=o.weather&&state==='ERROR',jitter=err?.05*Math.sin(t*21):0;
 let gpu=(d.ac===true?o.globe:d.ac===false&&o.battery3D)&&!failed;
 if(gpu&&!globe){try{globe=createGlobe(sphere)}catch(e){console.warn(e)}failed=!globe;gpu=!!globe}
 const deploy=Math.min(1,(ending===null?t:(ending-started)/1000)/1.7)*(1-fade);
 const orbit=gpu?stage(deploy,.43,1):1;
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
 if(gpu){
  const signal=workPulse(state,dt)*stage(deploy,.55,1);
  const respiration=Math.sin(t*2*pi/7),core=(1+.105*signal)*(.001+.999*stage(deploy,0,.24)+.08*(stage(deploy,.1,.23)-stage(deploy,.23,.38)))*(1+.03*respiration)*(d.compact?1.19:1);
  globe(x,y,9.12*s*(1+.06*respiration+.1*beat),angle*1.85,dx,dy,jitter,col,beat,o.energy?angle*4:-1,deploy,s*core);
  let c=back;c.save();c.scale(core,core);
  glow(c,56,[ice,a(.72),a(0)]);circle(c,42,'#06111d');
  let metal=c.createLinearGradient(-24,-39,22,40);['#14222c','#daeaff','#12171f','#34414d','#030410','#e3efff','#364855'].forEach((v,i)=>metal.addColorStop(i/6,v));
  arc(c,40,0,tau,4,metal);
  for(let j=0;j<6;j++)arc(c,35,angle+j*pi/3,.73,1.6,ice);
  glow(c,32,['#0b1926','#020814','#061222',a(.96)]);arc(c,32,0,tau,1,ice);
  if(signal>0)glow(c,32,['rgba(255,255,255,0)','rgba(255,255,255,'+.26*signal+')']);
  c.save();c.translate(-12+3*Math.sin(t),-21);c.rotate(-.46);c.scale(1,.25);glow(c,14,['#ffffffbc','#ffffff00']);c.restore();
  c.restore();c=front;c.save();c.scale(core,core);glow(c,24,['#030911cc','#03091100']);
  if(state==='IDLE'){glow(c,19+beat*4,[ice,a(.7),a(0)]);circle(c,4+Math.sin(t*2),'white')}
  else text(c,glyph[state]||'•••',0,state==='LISTEN'?10:18,'white');
  c.restore()
 }else{
  for(let j=0;j<120;j++)arc(back,82,j*tau/120-angle*.4,.012,j%5?3:8,ice)
  for(let j=0;j<4;j++){arc(back,94,j*pi/2+angle,1.22,5,a(1));arc(back,69,j*pi/2-angle,1.05,2,ice)}
  glow(back,61,[ice,a(.6),a(0)]);back.save();back.rotate(t*.13);let z=3+.45*beat;back.scale(z,z);back.translate(-12,-12);
  back.fillStyle=ice;back.shadowBlur=16;back.shadowColor=a(1);back.fill(logo,'evenodd');back.restore()
 }
 if(orbit>0)for(let i=0;i<3;i++)arc(front,135*orbit,i*tau/3-angle*.47+1.75*(1-orbit),.71,1.35*orbit,ice);
 if(gpu)front.globalAlpha=stage(deploy,.48,.89);
 if(o.context&&d.context>=0){
  arc(front,124,0,tau,2,a(.3));arc(front,124,-pi/2,tau*d.context/100,2.5,d.context<15?'#ff7957':ice)
 }
 if(o.music&&state==='IDLE')for(let i=0;i<72;i++){let h=d.bands[Math.floor(i/8)%3]*16;if(h>.3)arc(front,110+h/2,i*tau/72,.022,h,ice)}
 if(err)for(let j=0;j<7;j++){let v=(t*1.7+j*.37)%1;arc(front,72+v*51,j*2.41+Math.floor(t*1.7+j*.37),.067,2,'rgba(255,207,122,'+(1-v)+')')}
 if(!gpu&&t<1.4)for(let i=0;i<110;i++){let r=(1-t/1.4)*139+8;arc(front,r,i*2.4+t,.022,2,ice)}
 if(d.hover&&scale>.88){
  if(o.context&&d.context>=0)text(front,'CONTEXT ~'+d.context+'% LEFT',-146,12,ice)
  front.fillStyle='#07101af5';front.fillRect(-104,132,208,48);
  text(front,state+'   '+Math.floor((now-age)/1000)+'s',145,14,'white');text(front,'CPU '+d.stats[0]+'%   RAM '+d.stats[1]+'%',166,13,ice)
 }else if((o.label&&scale>.76)||state==='DONE'){
  front.fillStyle='#06101af5';front.fillRect(-80,132,160,34);front.strokeStyle=a(1);front.lineWidth=1;front.strokeRect(-80,132,160,34);
  text(front,state==='DONE'?'\u2713 Job completed':state,150,16,'white')
 }
}
