// Drawing kit for the second round of icons: painted nebula, sculpted gold, silk ribbons, and a small 3D renderer for the dragon.
const TAU=Math.PI*2,mix=(a,b,t)=>a+(b-a)*t,cl=(x,a=0,b=1)=>Math.min(b,Math.max(a,x)),ss=(a,b,x)=>{x=cl((x-a)/(b-a));return x*x*(3-2*x)};
const rnd=n=>{const x=Math.sin(n*127.1+311.7)*43758.5453;return x-Math.floor(x)};
const Q=new URLSearchParams(location.search);
const canvas=(w=1024,h=w)=>{const c=document.createElement('canvas');c.width=w;c.height=h;return c};
const cv=document.getElementById('c');let g=cv.getContext('2d');g.translate(512,512);
const stops=(q,s)=>{s.forEach((c,i)=>Array.isArray(c)?q.addColorStop(c[0],c[1]):q.addColorStop(i/(s.length-1),c));return q};
const lin=(a,b,c,d,...s)=>stops(g.createLinearGradient(a,b,c,d),s),rad=(x,y,r,...s)=>stops(g.createRadialGradient(x,y,0,x,y,r),s);
const save=f=>{g.save();f();g.restore()};
const add=f=>save(()=>{g.globalCompositeOperation='lighter';f()});
const glow=(x,y,r,rgb,a)=>add(()=>{g.fillStyle=rad(x,y,r,[0,`rgba(${rgb},${a})`],[.25,`rgba(${rgb},${a*.45})`],[.55,`rgba(${rgb},${a*.12})`],[1,`rgba(${rgb},0)`]);g.fillRect(x-r,y-r,2*r,2*r)});
const dot=(x,y,r,c)=>{g.fillStyle=c;g.beginPath();g.arc(x,y,r,0,TAU);g.fill()};
const full=f=>{g.fillStyle=f;g.fillRect(-512,-512,1024,1024)};
const star4=(x,y,r,f,k=.12,rot=0)=>save(()=>{g.translate(x,y);g.rotate(rot);g.fillStyle=f;g.beginPath();g.moveTo(0,-r);for(let i=1;i<=4;i++){const a=i*TAU/4,m=a-TAU/8;g.quadraticCurveTo(Math.sin(m)*r*k,-Math.cos(m)*r*k,Math.sin(a)*r,-Math.cos(a)*r)}g.fill()});
const spark=(x,y,r,rgb='255,240,205',a=1)=>{glow(x,y,r*1.6,rgb,a*.7);add(()=>star4(x,y,r,`rgba(255,250,240,${a})`,.08))};
const layer=f=>{const o=g,c=canvas();g=c.getContext('2d');g.translate(512,512);f();g=o;return c};
const put=(c,a=1)=>save(()=>{g.globalAlpha*=a;g.drawImage(c,-512,-512,1024,1024)});
const vig=(a=.55,c='4,2,24')=>full(rad(0,-20,760,[0,`rgba(${c},0)`],[.55,`rgba(${c},0)`],[1,`rgba(${c},${a})`]));

// ---- fragment-shader painting. p is centred, y down, the icon spans -1..1
function paint(body,w=1024){const c=canvas(w),gl=c.getContext('webgl2',{preserveDrawingBuffer:true,premultipliedAlpha:false});
 const mk=(t,s)=>{const o=gl.createShader(t);gl.shaderSource(o,s);gl.compileShader(o);if(!gl.getShaderParameter(o,gl.COMPILE_STATUS))throw gl.getShaderInfoLog(o);return o};
 const P=gl.createProgram();gl.attachShader(P,mk(gl.VERTEX_SHADER,`#version 300 es
 void main(){vec2 v=vec2(gl_VertexID%2*4-1,gl_VertexID/2*4-1);gl_Position=vec4(v,0,1);}`));
 gl.attachShader(P,mk(gl.FRAGMENT_SHADER,`#version 300 es
 precision highp float;out vec4 o;
 float h(vec2 p){p=fract(p*vec2(123.34,456.21));p+=dot(p,p+45.32);return fract(p.x*p.y);}
 float n(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y);}
 float fbm(vec2 p){float a=.5,s=0.;for(int i=0;i<7;i++){s+=a*n(p);p=mat2(1.6,1.2,-1.2,1.6)*p+3.1;a*=.5;}return s;}
 float warp(vec2 p){vec2 q=vec2(fbm(p),fbm(p+5.2));return fbm(p+2.6*q);}
 float stars(vec2 p,float k,float d){vec2 i=floor(p*k),f=fract(p*k)-.5;float r=h(i);vec2 j=vec2(h(i+7.),h(i+13.))-.5;return r>d?smoothstep(.13,.0,length(f-j*.7))*fract(r*91.7):0.;}
 void main(){vec2 p=gl_FragCoord.xy/${(w/2).toFixed(1)}-1.;p.y=-p.y;vec3 c=vec3(0);float a=1.;${body}
 c+=(h(gl_FragCoord.xy)-.5)/170.;o=vec4(c,a);}`));gl.linkProgram(P);gl.useProgram(P);gl.bindVertexArray(gl.createVertexArray());gl.drawArrays(gl.TRIANGLES,0,3);return c}

// ---- sculpted metal: paint heights in grey, get lit relief back
const METAL={
 gold:t=>[[.17,.05,.06],[.50,.20,.07],[.86,.48,.14],[1,.78,.36],[1,.95,.72],[1,1,.95]],
 ivory:t=>[[.36,.22,.40],[.66,.46,.56],[.92,.76,.70],[1,.92,.80],[1,.98,.92],[1,1,1]],
 sapphire:t=>[[.01,.02,.14],[.03,.08,.38],[.06,.20,.68],[.14,.42,.92],[.48,.80,1],[.95,1,1]]};
function relief(f,{metal='gold',k=9,soft=1.2,round=0}={}){const src=layer(f),N=1024;
 const read=b=>{const c=canvas(),x=c.getContext('2d',{willReadFrequently:true});x.fillStyle='#000';x.fillRect(0,0,N,N);if(b)x.filter=`blur(${b}px)`;x.drawImage(src,0,0);const D=x.getImageData(0,0,N,N).data;let a=new Float32Array(N*N),t=new Float32Array(N*N);for(let i=0;i<N*N;i++)a[i]=D[i*4];
  for(let q=0;q<2;q++){for(let y=0;y<N;y++)for(let X=2;X<N-2;X++){const i=y*N+X;t[i]=(a[i-2]+a[i-1]*2+a[i]*3+a[i+1]*2+a[i+2])/9}for(let y=2;y<N-2;y++)for(let X=0;X<N;X++){const i=y*N+X;a[i]=(t[i-2*N]+t[i-N]*2+t[i]*3+t[i+N]*2+t[i+2*N])/9}}return a};
 const A=src.getContext('2d').getImageData(0,0,N,N).data,B=read(soft),C=round?read(round):null,H=new Float32Array(N*N);for(let i=0;i<N*N;i++)H[i]=B[i]/255+(C?C[i]/255*2.2:0);
 const out=canvas(),x=out.getContext('2d'),I=x.createImageData(N,N),R=METAL[metal](),L=[-.42,-.72,.55];
 for(let y=0;y<N;y++)for(let X=0;X<N;X++){const i=y*N+X,a=A[i*4+3];if(!a)continue;
  const dx=(H[i+(X<N-1?1:0)]-H[i-(X?1:0)])*k*4,dy=(H[i+(y<N-1?N:0)]-H[i-(y?N:0)])*k*4,l=1/Math.hypot(dx,dy,1),nx=-dx*l,ny=-dy*l,nz=l;
  const d=nx*L[0]+ny*L[1]+nz*L[2],ry=2*nz*ny,rx=2*nz*nx;                                     // reflected view ray: a bright sky, a dark horizon, a warm floor
  let t=.36+.40*d+.20*ss(.05,-.75,ry)-.20*ss(.0,.35,ry)*ss(.9,.35,ry)+.10*ss(.6,1,ry)+.10*Math.sin(rx*5+ry*3)*(1-nz)+.45*Math.pow(cl(d),22)+(H[i]-.5)*.10-(y/N-.5)*.12;
  t=cl(t)*(R.length-1);const q=Math.min(R.length-2,t|0),u=t-q;for(let c=0;c<3;c++)I.data[i*4+c]=255*mix(R[q][c],R[q+1][c],u);I.data[i*4+3]=a}
 x.putImageData(I,0,0);return out}

// ---- a sheet of fine silk lines between two curves
const bez=(P,t)=>{const n=(P.length-1)/3,i=Math.min(n-1,Math.floor(t*n)),u=t*n-i,v=1-u,a=P[i*3],b=P[i*3+1],c=P[i*3+2],d=P[i*3+3];return[0,1].map(k=>v*v*v*a[k]+3*v*v*u*b[k]+3*v*u*u*c[k]+u*u*u*d[k])};
const cat=(P,t)=>{const n=P.length-1,k=Math.min(n-1,Math.floor(t*n)),u=t*n-k,a=P[Math.max(0,k-1)],b=P[k],c=P[k+1],d=P[Math.min(n,k+2)];return b.map((_,j)=>.5*(2*b[j]+(c[j]-a[j])*u+(2*a[j]-5*b[j]+4*c[j]-d[j])*u*u+(3*b[j]-a[j]-3*c[j]+d[j])*u*u*u))};

// ---- the dragon: the game's own Sapphire Emperor model, lit for a portrait
const M={mul:(a,b)=>{const o=new Float32Array(16);for(let c=0;c<4;c++)for(let r=0;r<4;r++)for(let k=0;k<4;k++)o[c*4+r]+=a[k*4+r]*b[c*4+k];return o},
 persp:(f,n,z)=>{const t=1/Math.tan(f/2);return new Float32Array([t,0,0,0,0,t,0,0,0,0,(z+n)/(n-z),-1,0,0,2*z*n/(n-z),0])},
 ortho:(s,n,z)=>new Float32Array([1/s,0,0,0,0,1/s,0,0,0,0,-2/(z-n),0,0,0,-(z+n)/(z-n),1]),
 look:(e,t,u=[0,1,0])=>{const s=(a,b)=>a.map((v,i)=>v-b[i]),x=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]],n=a=>{const l=Math.hypot(...a);return a.map(v=>v/l)},d=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2];const f=n(s(e,t)),r=n(x(u,f)),q=x(f,r);return new Float32Array([r[0],q[0],f[0],0,r[1],q[1],f[1],0,r[2],q[2],f[2],0,-d(r,e),-d(q,e),-d(f,e),1])}};
async function dragon({eye,at,fov,roll=0,key=[-.55,.75,.75],rimA=[.8,.45,-.75],rimB=[-.9,.2,-.6],ca=[1.,.62,.28],cb=[.35,.75,1.],size=2048}){
 const c=canvas(size),gl=c.getContext('webgl2',{antialias:true,preserveDrawingBuffer:true,premultipliedAlpha:true,alpha:true});
 const mk=(t,s)=>{const o=gl.createShader(t);gl.shaderSource(o,s);gl.compileShader(o);if(!gl.getShaderParameter(o,gl.COMPILE_STATUS))throw gl.getShaderInfoLog(o);return o};
 const prog=(v,f)=>{const p=gl.createProgram();gl.attachShader(p,mk(gl.VERTEX_SHADER,'#version 300 es\n'+v));gl.attachShader(p,mk(gl.FRAGMENT_SHADER,'#version 300 es\nprecision highp float;precision highp sampler2DShadow;\n'+f));gl.bindAttribLocation(p,0,'p');gl.bindAttribLocation(p,1,'n');gl.bindAttribLocation(p,2,'u');gl.linkProgram(p);return p};
 const bin=b=>Uint8Array.from(atob(b),x=>x.charCodeAt(0)).buffer;
 const parts=DRAGON.mesh.map(b=>{const d=bin(b),[nv,nf]=new Int32Array(d,0,2),v=gl.createVertexArray();gl.bindVertexArray(v);gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(d,8,nv*8),gl.STATIC_DRAW);[[3,0],[3,12],[2,24]].forEach(([k,o],i)=>{gl.enableVertexAttribArray(i);gl.vertexAttribPointer(i,k,gl.FLOAT,false,32,o)});gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER,gl.createBuffer());gl.bufferData(gl.ELEMENT_ARRAY_BUFFER,new Uint32Array(d,8+nv*32,nf*3),gl.STATIC_DRAW);return[v,nf*3]});
 const tex=await Promise.all(['albedo','metal','emit'].map(async(k,i)=>{const im=new Image();im.src='data:image/png;base64,'+DRAGON[k];await im.decode();gl.activeTexture(gl.TEXTURE0+i);const t=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,t);gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,true);gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,false);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,im);for(const[a,b]of[[gl.TEXTURE_MIN_FILTER,gl.LINEAR],[gl.TEXTURE_MAG_FILTER,gl.LINEAR],[gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE],[gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE]])gl.texParameteri(gl.TEXTURE_2D,a,b);return t}));
 const nz=a=>{const l=Math.hypot(...a);return a.map(v=>v/l)};key=nz(key);rimA=nz(rimA);rimB=nz(rimB);
 const mid=[0,2.2,0],LV=M.mul(M.ortho(6.5,1,30),M.look(mid.map((v,i)=>v+key[i]*14),mid)),SZ=4096;
 gl.activeTexture(gl.TEXTURE3);const sm=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,sm);gl.texStorage2D(gl.TEXTURE_2D,1,gl.DEPTH_COMPONENT32F,SZ,SZ);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_COMPARE_MODE,gl.COMPARE_REF_TO_TEXTURE);
 const fb=gl.createFramebuffer();gl.bindFramebuffer(gl.FRAMEBUFFER,fb);gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.DEPTH_ATTACHMENT,gl.TEXTURE_2D,sm,0);
 const draw=()=>parts.forEach(([v,n])=>{gl.bindVertexArray(v);gl.drawElements(gl.TRIANGLES,n,gl.UNSIGNED_INT,0)});gl.enable(gl.DEPTH_TEST);
 const sp=prog('in vec3 p;uniform mat4 m;void main(){gl_Position=m*vec4(p,1);}','out vec4 o;void main(){o=vec4(1);}');gl.useProgram(sp);gl.uniformMatrix4fv(gl.getUniformLocation(sp,'m'),false,LV);gl.viewport(0,0,SZ,SZ);gl.clear(gl.DEPTH_BUFFER_BIT);draw();
 const P=prog(`in vec3 p,n;in vec2 u;out vec3 P,N;out vec2 U;out vec4 S;uniform mat4 m,l;void main(){P=p;N=n;U=u;S=l*vec4(p+n*.03,1);gl_Position=m*vec4(p,1);}`,`
 in vec3 P,N;in vec2 U;in vec4 S;out vec4 o;uniform sampler2D A,B,E;uniform sampler2DShadow Z;uniform vec3 eye,K,Ra,Rb,Ca,Cb;
 float D(float h,float r){float a=r*r;a*=a;float d=h*h*(a-1.)+1.;return a/(3.14159*d*d);}
 vec3 env(vec3 r,float g){vec3 c=mix(vec3(.05,.07,.30),vec3(.42,.16,.55),smoothstep(-.7,.5,r.y));c=mix(c,vec3(1.,.62,.52),smoothstep(.15,.9,r.y)*.7);c+=vec3(1.,.9,.75)*smoothstep(.93-g*.3,1.,dot(r,normalize(K+vec3(.2,.1,0))))*2.2*(1.-g);return c;}
 vec3 lit(vec3 L,vec3 col,vec3 n,vec3 v,vec3 al,vec3 F0,float r,float m){float d=max(dot(n,L),0.);vec3 h=normalize(L+v);vec3 F=F0+(1.-F0)*pow(1.-max(dot(h,v),0.),5.);return col*d*(al*(1.-m)*.32+F*D(max(dot(n,h),0.),r)*.25/max(.15,dot(n,v)));}
 void main(){vec3 n=normalize(N),v=normalize(eye-P);if(dot(n,v)<0.)n=normalize(n-1.02*dot(n,v)*v);vec3 al=pow(texture(A,U).rgb,vec3(2.2));{float b=smoothstep(.0,.25,al.b-al.r);al=mix(al,al*vec3(.45,.62,1.02),b*.85);float w=smoothstep(.12,.0,al.b-al.r)*smoothstep(.02,.2,al.r-al.b);al=mix(al,al*vec3(1.2,.70,.30),w*.7);}vec4 mt=texture(B,U);vec3 em=pow(texture(E,U).rgb,vec3(2.2))*2.5;
 float m=mt.r,r=clamp(1.-mt.a*.86,.24,1.);vec3 F0=mix(vec3(.05),al,m);float s=0.;vec3 q=S.xyz*.5+.5;for(int i=-2;i<=2;i++)for(int j=-2;j<=2;j++)s+=texture(Z,vec3(q.xy+vec2(i,j)*.0007,q.z-.0012));s/=25.;
 vec3 c=lit(K,vec3(1.,.93,.86)*4.3*mix(.10,1.,s),n,v,al,F0,r,m);c+=lit(Ra,Ca*13.,n,v,al,F0,max(r,.38),m)*(.35+.65*pow(1.-max(dot(n,v),0.),1.5));c+=lit(Rb,Cb*9.,n,v,al,F0,max(r,.38),m)*(.35+.65*pow(1.-max(dot(n,v),0.),1.5));
 vec3 R=reflect(-v,n);float fr=pow(1.-max(dot(n,v),0.),4.);c+=al*(1.-m)*mix(vec3(.10,.12,.38),vec3(.55,.32,.62),n.y*.5+.5)*(.45+.55*s);c+=env(R,r)*(F0+(1.-F0)*fr*.45)*(1.-r*.5)*(.4+.6*s);c+=em*1.3;{float l=dot(c,vec3(.3,.6,.1));c=max(mix(vec3(l),c,1.22),0.);}
 c=c*(2.51*c+.03)/(c*(2.43*c+.59)+.14);o=vec4(pow(clamp(c,0.,1.),vec3(1./2.2)),1.);}`);
 gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.viewport(0,0,size,size);gl.clearColor(0,0,0,0);gl.clear(gl.COLOR_BUFFER_BIT|gl.DEPTH_BUFFER_BIT);gl.useProgram(P);const U=k=>gl.getUniformLocation(P,k);
 gl.uniformMatrix4fv(U('m'),false,M.mul(M.persp(fov*Math.PI/180,.5,60),M.look(eye,at,[Math.sin(roll),Math.cos(roll),0])));gl.uniformMatrix4fv(U('l'),false,LV);['A','B','E','Z'].forEach((k,i)=>gl.uniform1i(U(k),i));gl.uniform3fv(U('eye'),eye);gl.uniform3fv(U('K'),key);gl.uniform3fv(U('Ra'),rimA);gl.uniform3fv(U('Rb'),rimB);gl.uniform3fv(U('Ca'),ca);gl.uniform3fv(U('Cb'),cb);draw();
 if(gl.getError())throw 'gl error';return c}
