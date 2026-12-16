const tick = new QTimer();
let previous="";
function update(){
 const w=workspace.activeWindow,p=workspace.cursorPos;
 const o=w && w.output, g=o && o.geometry;
 let values=[w?Number(w.pid):0,!!(w&&w.fullScreen),p.x,p.y,g?g.x:0,g?g.y:0,g?g.width:0,g?g.height:0];
 const key=values.join(",");
 if(key===previous)return;
 previous=key;
 callDBus("org.aether.Hud","/Hud","org.aether.Hud","Focus",JSON.stringify(values));
}
tick.interval=100;
tick.timeout.connect(update);
tick.start();
update();
