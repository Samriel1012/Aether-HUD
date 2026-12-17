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
 layout(location=0) in vec3 point;
 layout(location=1) in vec3 tubeNormal;
 layout(location=2) in float phase;
 uniform vec4 pose,center;
 uniform float strand,radius,ripple,rippleProgress,completionOpen,iris;
 out vec3 normal;
 out float u,depth;out vec2 offset;
 mat2 rot(float a){float c=cos(a),s=sin(a);return mat2(c,s,-s,c);}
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
  u=phase;
  normal=turn(tubeNormal);
  float start=.13+strand*.049;
  float f=opened();
  float spread=.001+.999*f+.045*(f-smoothstep(start+.48,start+.60,center.w));
  vec3 v=(turn(point)+normal*radius)*spread*(1.+.08*completionOpen+.11*iris+.17*ripple*sin(6.2831853*rippleProgress-strand*1.04719755));depth=v.z;
  vec2 q=center.xy+v.xy*center.z/(1.-v.z*.014);
  offset=q-center.xy;gl_Position=vec4(q.x/160.-1.,1.-q.y/172.,-v.z/24.,1.);
 }`);
 shader(gl.FRAGMENT_SHADER,`#version 300 es
 precision highp float;
 in vec3 normal;in float u,depth;in vec2 offset;uniform float coreScale,completionOpen;uniform vec2 coreOffset;
 uniform vec3 color;uniform float strand,energy,beat,radius,transfer;
 out vec4 frag;
 void main(){
  float distanceFromCore=length(offset-coreOffset);
  if(distanceFromCore<44.*coreScale*completionOpen ||
     (depth<0. && distanceFromCore<42.*coreScale))discard;
  vec3 n=normalize(normal);
  float lum=.52+depth*.029;
  float spec=pow(max(0.,dot(n,normalize(vec3(-.4,-.65,1.)))),18.);
  float fire=energy<0.?0.:pow(max(0.,cos(u-energy*(1.+strand*.07)-strand*2.17)),140.);
  if(transfer>=0.){
   float phase=transfer*8.+strand*.8;
   fire=pow(max(0.,cos(u-phase)),110.)*
     smoothstep(0.,.12,transfer)*(1.-smoothstep(.34,.62,transfer));
  }
  float line=pow(abs(n.z),5.);
  vec3 rgb=color*(lum+.45*line+beat*.34)+vec3(.24*line+spec*.88+fire);
  if(radius>.4){float a=.17+.18*fire;frag=vec4((color+.35*fire)*a,a);}
  else frag=vec4(rgb,1.);
 }`);
 gl.linkProgram(program);if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(program));
 gl.useProgram(program);const loc={};for(let s of ["pose","center","color","radius","strand","energy","beat","coreScale","ripple","rippleProgress","completionOpen","coreOffset","transfer","iris"])loc[s]=gl.getUniformLocation(program,s);
 // All twelve passes use the same centerline and normals. Build them once per mesh.
 function curve(u){
  const a=u+.24*Math.sin(4*u+.7),e=.69*Math.sin(3*u)+.27*Math.sin(5*u+1.3);
  const radius=10.1+1.38*Math.sin(4*u-1.1)+.49*Math.cos(7*u);
  const r=radius*Math.cos(e);
  return [r*Math.cos(a),r*Math.sin(a),radius*Math.sin(e)]
 }
 function unit(v){
  const length=Math.hypot(...v);
  return v.map(value=>value/length)
 }
 function cross(a,b){
  return [a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]
 }
 function makeMesh(steps,sides){
  const vao=gl.createVertexArray(),vertices=[],indices=[];
  gl.bindVertexArray(vao);
  for(let j=0;j<=steps;j++){
   const u=j*2*Math.PI/steps,p=curve(u),prior=curve(u-.002);
   const tangent=unit(curve(u+.002).map((v,k)=>v-prior[k]));
   const n=unit(cross(tangent,p)),binormal=cross(tangent,n);
   for(let i=0;i<sides;i++){
    const angle=i*2*Math.PI/sides,c=Math.cos(angle),s=Math.sin(angle);
    const normal=n.map((v,k)=>v*c+binormal[k]*s);
    vertices.push(...p,...normal,u);
    if(j<steps){
     const a=j*sides+i,b=j*sides+(i+1)%sides;
     indices.push(a,b,a+sides,a+sides,b,b+sides)
    }
   }
  }
  gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());
  gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(vertices),gl.STATIC_DRAW);
  const stride=7*Float32Array.BYTES_PER_ELEMENT;
  for(let i=0;i<3;i++){
   gl.enableVertexAttribArray(i);
   gl.vertexAttribPointer(i,i===2?1:3,gl.FLOAT,false,stride,i*3*Float32Array.BYTES_PER_ELEMENT)
  }
  gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER,gl.createBuffer());
  gl.bufferData(gl.ELEMENT_ARRAY_BUFFER,new Uint16Array(indices),gl.STATIC_DRAW);
  return {vao,length:indices.length}
 }
 const detailedMesh=makeMesh(128,8),compactMesh=makeMesh(72,6);
 gl.enable(gl.DEPTH_TEST);gl.blendFunc(gl.ONE,gl.ONE_MINUS_SRC_ALPHA);
 return function(x,y,scale,t,dx,dy,jitter,color,beat,energy,assemble,coreScale,ripple,rippleProgress,completionOpen,coreOffset,transfer,iris,compact){
  const mesh=compact?compactMesh:detailedMesh;
  gl.bindVertexArray(mesh.vao);
  gl.viewport(0,0,canvas.width,canvas.height);gl.clear(gl.COLOR_BUFFER_BIT|gl.DEPTH_BUFFER_BIT);
  gl.uniform4f(loc.pose,t,dx,dy,jitter);gl.uniform3fv(loc.color,color.map(v=>v/255));
  gl.uniform2fv(loc.coreOffset,coreOffset);
  gl.uniform1f(loc.transfer,transfer);gl.uniform1f(loc.iris,iris);
  gl.uniform1f(loc.completionOpen,completionOpen);
  gl.uniform1f(loc.ripple,ripple);gl.uniform1f(loc.rippleProgress,rippleProgress);
  gl.uniform1f(loc.coreScale,coreScale);gl.uniform1f(loc.energy,energy);gl.uniform1f(loc.beat,beat);
  gl.uniform4f(loc.center,x,y,scale,assemble);
  for(let pass=0;pass<2;pass++){
   if(pass){gl.enable(gl.BLEND);gl.depthMask(false)}
   gl.uniform1f(loc.radius,pass?.57:.28);
   for(let j=0;j<6;j++){gl.uniform1f(loc.strand,j);gl.drawElements(gl.TRIANGLES,mesh.length,gl.UNSIGNED_SHORT,0)}
  }
  gl.disable(gl.BLEND);gl.depthMask(true)
 }
}
