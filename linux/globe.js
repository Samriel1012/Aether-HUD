function createGlobe(canvas){
 const gl=canvas.getContext("webgl2",{alpha:true,antialias:true,premultipliedAlpha:true});
 if(!gl)return null;
 let program=gl.createProgram();
 function shader(type,source){
  let sh=gl.createShader(type);gl.shaderSource(sh,source);gl.compileShader(sh);
  if(!gl.getShaderParameter(sh,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(sh));
  gl.attachShader(program,sh)
 }
 shader(gl.VERTEX_SHADER,`#version 300 es
 precision highp float;
 layout(location=0) in vec2 uv;
 uniform vec4 pose,center;
 uniform float strand,radius;
 out vec3 normal;
 out float u,depth;out vec2 offset;
 mat2 rot(float a){float c=cos(a),s=sin(a);return mat2(c,s,-s,c);}
 vec3 point(float v){
  float a=v+.24*sin(4.*v+.7),e=.69*sin(3.*v)+.27*sin(5.*v+1.3);
  return (10.1+1.38*sin(4.*v-1.1)+.49*cos(7.*v))*vec3(cos(e)*cos(a),cos(e)*sin(a),sin(e));
 }
 float opened(){
  float start=.13+strand*.049;
  return smoothstep(start,start+.48,center.w);
 }
 vec3 turn(vec3 p){
  float j=strand,t=pose.x;
  p.xy=rot(j*.82+(1.-2.*mod(j,2.))*(t*(.08+.012*j)+2.18*(1.-opened()))+.29*sin(.45*t+j*1.4))*p.xy;
  p.yz=rot(.506+j*.454)*p.yz;
  p.xz=rot(j*1.065+t*.26+pose.y)*p.xz;
  p.yz=rot(.4*sin(.21*t)+pose.z)*p.yz;
  p.xy=rot(.13*t+pose.w)*p.xy;return p;
 }
 void main(){
  u=uv.x;vec3 p=point(u),t=normalize(point(u+.002)-point(u-.002)),n=normalize(cross(t,p));
  normal=turn(n*cos(uv.y)+cross(t,n)*sin(uv.y));
  float start=.13+strand*.049;
  float f=opened();
  float spread=.001+.999*f+.045*(f-smoothstep(start+.48,start+.60,center.w));
  vec3 v=(turn(p)+normal*radius)*spread;depth=v.z;
  vec2 q=center.xy+v.xy*center.z/(1.-v.z*.014);
  offset=q-center.xy;gl_Position=vec4(q.x/160.-1.,1.-q.y/172.,-v.z/24.,1.);
 }`);
 shader(gl.FRAGMENT_SHADER,`#version 300 es
 precision highp float;
 in vec3 normal;in float u,depth;in vec2 offset;uniform float coreScale;
 uniform vec3 color;uniform float strand,energy,beat,radius;
 out vec4 frag;
 void main(){
  if(depth<0. && length(offset)<42.*coreScale)discard;
  vec3 n=normalize(normal);
  float lum=.52+depth*.029;
  float spec=pow(max(0.,dot(n,normalize(vec3(-.4,-.65,1.)))),18.);
  float fire=energy<0.?0.:pow(max(0.,cos(u-energy*(1.+strand*.07)-strand*2.17)),140.);
  float line=pow(abs(n.z),5.);
  vec3 rgb=color*(lum+.45*line+beat*.34)+vec3(.24*line+spec*.88+fire);
  if(radius>.4){float a=.17+.18*fire;frag=vec4((color+.35*fire)*a,a);}
  else frag=vec4(rgb,1.);
 }`);
 gl.linkProgram(program);if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(program));
 gl.useProgram(program);const loc={};for(let s of ["pose","center","color","radius","strand","energy","beat","coreScale"])loc[s]=gl.getUniformLocation(program,s);
 let vertices=[],indices=[];const N=144,K=10;
 for(let j=0;j<=N;j++)for(let i=0;i<K;i++){
  vertices.push(j*2*Math.PI/N,i*2*Math.PI/K);
  if(j<N){let a=j*K+i,b=j*K+(i+1)%K;indices.push(a,b,a+K,a+K,b,b+K)}
 }
 gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(vertices),gl.STATIC_DRAW);
 gl.enableVertexAttribArray(0);gl.vertexAttribPointer(0,2,gl.FLOAT,false,0,0);
 gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER,gl.createBuffer());gl.bufferData(gl.ELEMENT_ARRAY_BUFFER,new Uint16Array(indices),gl.STATIC_DRAW);
 gl.enable(gl.DEPTH_TEST);gl.blendFunc(gl.ONE,gl.ONE_MINUS_SRC_ALPHA);
 return function(x,y,scale,t,dx,dy,jitter,color,beat,energy,assemble,coreScale){
  gl.viewport(0,0,canvas.width,canvas.height);gl.clear(gl.COLOR_BUFFER_BIT|gl.DEPTH_BUFFER_BIT);
  gl.uniform4f(loc.pose,t,dx,dy,jitter);gl.uniform3fv(loc.color,color.map(v=>v/255));
  gl.uniform1f(loc.coreScale,coreScale);gl.uniform1f(loc.energy,energy);gl.uniform1f(loc.beat,beat);
  gl.uniform4f(loc.center,x,y,scale,assemble);
  for(let pass=0;pass<2;pass++){
   if(pass){gl.enable(gl.BLEND);gl.depthMask(false)}
   gl.uniform1f(loc.radius,pass?.57:.28);
   for(let j=0;j<6;j++){gl.uniform1f(loc.strand,j);gl.drawElements(gl.TRIANGLES,indices.length,gl.UNSIGNED_SHORT,0)}
  }
  gl.disable(gl.BLEND);gl.depthMask(true)
 }
}
