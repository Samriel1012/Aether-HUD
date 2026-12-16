const fs=require('fs'),R=44100,T=2*Math.PI
let samples=[],all=[]
function pulse(ms,len,f,amp=.16,pan=0,gate=0){
 const n=Math.round(R*len/1000)
 for(let i=0;i<n;i++){
  let x=i/R, p=T*f*x, k=2*(Math.round(ms*R/1000)+i)
  let env=Math.sin(Math.PI*.5*Math.min(1,i/110,(n-1-i)/190))**2
  let v=Math.sin(p)+.27*Math.sin(3*p)+.12*Math.sin(5*p)+.046*Math.sin(7*p)
  v*=env*amp*(.74+.26*Math.exp(-x*115))*(gate?.72+.28*Math.cos(T*gate*x):1)
  samples[k]=(samples[k]||0)+v*(1-pan);samples[k+1]=(samples[k+1]||0)+v*(1+pan)
 }
}
function bits(start,pattern,step,lo=640,hi=1280,amp=.115){
 [...pattern].forEach((b,i)=>{if(b!='-')pulse(start+i*step,step*.67,b=='1'?hi:lo,amp,i%2?.14:-.14)})
}
function write(name,a){
 let b=Buffer.alloc(44+a.length*2)
 b.write('RIFF');b.writeUInt32LE(b.length-8,4);b.write('WAVEfmt ',8);b.writeUInt32LE(16,16);b.writeUInt16LE(1,20);b.writeUInt16LE(2,22);b.writeUInt32LE(R,24);b.writeUInt32LE(R*4,28);b.writeUInt16LE(4,32);b.writeUInt16LE(16,34);b.write('data',36);b.writeUInt32LE(b.length-44,40)
 let max=0
 for(let i=0;i<a.length;i++){let z=a[i]??0;if(!Number.isFinite(z)||Math.abs(z)>=1)throw Error('clip');max=Math.max(max,Math.abs(z));b.writeInt16LE(Math.round(z*32767),44+i*2)}
 if(!max||b.length%4||b.readInt16LE(b.length-2))throw Error(name)
 console.log(name,Math.round(a.length*500/R)+'ms',max.toFixed(2))
 fs.writeFileSync('Sounds/'+name+'.wav',b)
}
function cue(name){write(name,samples);all=all.concat(samples,Array(R).fill(0));samples=[]}
pulse(0,76,192,.22,0,64);bits(95,'01001101-1010',29);bits(503,'01',53,512,1024);pulse(632,103,1536,.11);cue('Startup')
bits(0,'101',34,480,960,.09);cue('Active')
bits(0,'01-01',68,672,1344,.135);cue('Input')
pulse(0,117,246,.21,0,42);pulse(158,144,164,.22,0,36);cue('Error')
bits(0,'1001',31,576,1152);pulse(168,46,768,.14);pulse(237,115,1536,.12);cue('Completed')
bits(0,'110100-00',37,448,896);pulse(360,79,320,.176);pulse(465,146,160,.2,0,48);cue('Shutdown')
write('Aether Sound Preview',all)
