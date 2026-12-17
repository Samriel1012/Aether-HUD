const fs=require('fs'),vm=require('vm'),assert=require('assert');
for(const gpu of [false,true]){
 let calls=0
 const ctx={createRadialGradient:()=>({addColorStop(){}}),createLinearGradient:()=>({addColorStop(){}})}
 const gl={getShaderParameter:()=>true,getProgramParameter:()=>true,drawElements(){calls++}}
 const mock=o=>new Proxy(o,{get(obj,s){return obj[s]||(()=>{})}})
 let elements={}
 const context={console,document:{getElementById(id){return elements[id]??={style:{},getContext(t){return t=='webgl2'?gpu?mock(gl):null:mock(ctx)}}}},Path2D:class{},performance:{now:()=>0},requestAnimationFrame(){}}
 vm.createContext(context)
 for(let s of ['logo','globe','draw'])vm.runInContext(fs.readFileSync(s+'.js','utf8'),context)
 for(const dt of [.016,.033,.075]){
  vm.runInContext('scale=zoomTarget=.4;zoomVelocity=0',context)
  context.easeZoom(1,dt)
  assert(vm.runInContext('scale>.4&&scale<.43',context))
  for(let j=0;j<32;j++){
   context.easeZoom(j%4<2?.4:1,dt)
   assert(vm.runInContext('scale>=.4&&scale<=1',context))
  }
  for(let j=0;j<50;j++)context.easeZoom(.4,dt)
  assert(vm.runInContext('scale===.4&&zoomVelocity===0',context))
 }
 for(const state of ['ACTIVE','WORKING','CODING','RUNNING']){
  const samples=Array.from({length:120},()=>context.workPulse(state,1/60))
  assert(Math.max(...samples)>.95&&Math.min(...samples)<.01)
 }
 for(const state of ['IDLE','INPUT','DONE','ERROR','OFFLINE']){
  for(let j=0;j<60;j++)context.workPulse(state,1/60)
  assert.equal(context.workPulse(state,1/60),0)
 }
 context.receive({launch:true})
 for(let [i,status] of ['IDLE','CODING','RUNNING','ERROR','DONE','INPUT','OFFLINE','ACTIVE','WORKING'].entries()){
 context.receive({status,bands:[.4,.3,.2],opts:{energy:true,weather:true,globe:true,tilt:true,label:true,music:true,context:true},ac:true,context:64,hover:i%2==0,dx:17,dy:7,compact:i==5})
 for(let j=1;j<=40;j++)context.draw(100*(i*40+j))
 }
 if(gpu)assert(calls>100)
 let stamp=37000;
 for(let [ac,globe,battery3D,on] of [[false,true,false,false],[false,false,true,true],[true,false,true,false],[true,true,false,true]]){
  context.receive({ac,opts:{globe,battery3D}});context.draw(stamp);stamp+=100;
  assert.equal(elements.sphere.style.display,gpu&&on?'block':'none')
 }
 context.receive({launch:true});
 context.receive({status:'IDLE',compact:false,hover:false,bands:[0,0,0],opts:{idleSleep:false,neuralSignals:false}});
 for(let now=0;now<=16000;now+=100)context.draw(now);
 assert.equal(vm.runInContext('zoomTarget',context),1,'Focused idle stays full size');
 assert.equal(vm.runInContext('neuralSpikes.length',context),0,'Neural firing can be disabled');
 context.receive({opts:{idleSleep:true}});
 for(let now=16100;now<=31000;now+=100)context.draw(now);
 assert.equal(vm.runInContext('zoomTarget',context),.58,'Idle shrink is opt-in');
 context.receive({demo:true});context.draw(31100);
 assert.equal(vm.runInContext('zoomTarget',context),1,'Demo restores full size');
 context.receive({peekTab:true});context.draw(31200);
 assert.equal(vm.runInContext('live',context),false,'Parked HUD stops drawing');
 context.receive({launch:true,returning:true,peekTab:false});
 assert(vm.runInContext('started<=-2000&&!startParticles&&awaySlide===1',context),'Wake resumes the existing globe');
 context.receive({demo:false,compact:true,compactX:-41,compactY:26});
 for(let now=0;now<1200;now+=20)context.draw(now);
 assert(vm.runInContext('scale===.4&&awaySlide===0',context),'No full-size flash on compact wake');
 context.receive({exit:true});context.draw(40000)
 console.log(gpu?'GL draw dispatch':'2D draw dispatch','PASS')
}
