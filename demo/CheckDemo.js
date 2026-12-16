const fs=require('fs'),vm=require('vm'),assert=require('assert');
const html=fs.readFileSync('Aether Demo.html','utf8');
const code=Array.from(html.matchAll(/<script(?: src="(frames\/part-\d+\.js)")?>([\s\S]*?)<\/script>/g),
  ([,src,inline])=>src?fs.readFileSync(src,'utf8'):inline).join('\n');
const el={},ctx={performance:{now:()=>0},document:{createElement:()=>({setAttribute(){}}),getElementById:id=>el[id]??={append(){}},addEventListener(){}},requestAnimationFrame:f=>ctx.tick=f};
vm.runInNewContext(code+';globalThis.data=frames;globalThis.btn=buttons',ctx);
assert.equal(ctx.data.length,504);for(const frame of ctx.data){let b=Buffer.from(frame,'base64');assert.equal(b.readUInt16BE(0),65496);assert.equal(b.readUInt16BE(b.length-2),65497)}
for(let i=0;i<505;i++)ctx.tick(i*1000/18);
assert.equal(el.play.textContent,'Play');el.again.onclick();ctx.tick(0);assert.equal(el.seek.value,0);ctx.btn[10].onclick();ctx.tick(0);assert.equal(el.seek.value,414);
fs.writeFileSync('demo-frame.jpg',Buffer.from(ctx.data[441],'base64'));console.log('PASS');
