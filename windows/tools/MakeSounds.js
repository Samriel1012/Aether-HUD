const fs=require("fs"),R=44100,P=2*Math.PI
fs.mkdirSync("Sounds",{recursive:true})
let track=[],seed=407
function note(start,f,d,amp,pan=0,bend=0,air=.006,attack=.011){
 let smooth=0
 for(let i=0;i<d*R;i++){
 let t=i/R,x=t/d,k=2*(Math.round(start*R)+i)
 let phase=P*f*(t+bend*.085*(1-Math.exp(-t/.085)))
 let env=(1-Math.exp(-t/attack))*Math.exp(-3.4*x)*Math.min(1,(1-x)*12)
 seed=(seed*16807)%2147483647
 smooth=.87*smooth+.13*(seed/1073741824-1)
 let a=amp*env*(Math.sin(phase+.36*Math.exp(-8*t)*Math.sin(phase*2.01))+.16*Math.sin(2.002*phase)+.09*Math.sin(3.01*phase)+air*6*smooth)
 track[k]=(track[k]||0)+a*Math.sqrt(1-pan)
 track[k+1]=(track[k+1]||0)+a*Math.sqrt(1+pan)
 }}
function chord(notes,spacing,d,a){notes.forEach((f,i)=>note(i*spacing,f,d,a,Math.sin(i*4)*.38,.016))}
function wav(name,arr){
 let b=Buffer.alloc(44+arr.length*2)
 b.write('RIFF');b.writeUInt32LE(b.length-8,4);b.write('WAVEfmt ',8);b.writeUInt32LE(16,16);b.writeUInt16LE(1,20);b.writeUInt16LE(2,22);b.writeUInt32LE(R,24);b.writeUInt32LE(R*4,28);b.writeUInt16LE(4,32);b.writeUInt16LE(16,34);b.write('data',36);b.writeUInt32LE(b.length-44,40)
 let peak=0,power=0
 for(let j=0;j<arr.length;j++){let z=arr[j]||0;peak=Math.max(peak,Math.abs(z));power+=z*z;b.writeInt16LE(Math.round(z*32767),44+j*2)}
 console.log(name,peak.toFixed(3),Math.sqrt(power/arr.length).toFixed(3))
 fs.writeFileSync('Sounds/'+name+'.wav',b)}
let all=[]
function save(name,volume){
 let out=[],max=0
 for(let i=0;i<track.length+R*.36;i++){
 let v=(track[i]||0)+.15*(track[(i^1)-7056]||0)+.07*(track[i-12828]||0)
 out.push(v);max=Math.max(max,Math.abs(v))}
 out=out.map(v=>v*volume/max);wav(name,out);all=all.concat(out,Array(2*Math.round(.38*R)).fill(0));track=[]}
note(0,147,1.35,.47,0,-.68,.24,.09);chord([294,440,587.33,880,1108.73],.132,.8,.25);note(.54,220,1,.28);note(.68,1760,.61,.052,.32);save('Startup',.52)
note(0,440,.19,.3,-.2,-.31);note(.052,659,.24,.17,.21);save('Active',.26)
chord([659.25,880],.19,.54,.26);save('Input',.4)
note(0,246.94,.31,.29,0,.12);note(.135,196,.43,.29,0,.09);save('Error',.38)
chord([587.33,739.99,880,1174.66],.102,.86,.23);note(.205,293.66,.94,.23);note(.32,1760,.57,.049,-.38);save('Completed',.49)
note(0,293.66,.58,.29,0,.55,.12);note(.047,440,.4,.16,.27);note(.16,146.83,.48,.3,0,.31);save('Shutdown',.38)
wav('Aether Sound Preview',all)
