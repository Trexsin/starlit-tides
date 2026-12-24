// Added to the end of the preview page's script by bake.py: paints each loading screen's layers
// (no moving parts, no title in the backgrounds) and leaves them in the page as data URLs.
// Sprites carry their box in art units: 1000 = the screen's height, y down, relative to their pivot.
const OUT=[], PX=1.4;
const put=(set,name,cv,box,type='image/png')=>OUT.push({set,name,box,w:cv.width,h:cv.height,url:cv.toDataURL(type,.95)});
// lights are blended in linear colour in the game, which spreads them: a steeper falloff looks the same (the noise hides the last steps to nothing)
const steep=(cv,p)=>{const q=cv.getContext('2d'),d=q.getImageData(0,0,cv.width,cv.height),a=d.data;for(let i=3;i<a.length;i+=4)a[i]=Math.floor(255*(a[i]/255)**p+Math.random()*.999);q.putImageData(d,0,0)};
function paint(x0,y0,x1,y1,fn,px=PX){const cv=document.createElement('canvas');cv.width=Math.ceil((x1-x0)*px);cv.height=Math.ceil((y1-y0)*px);const keep=[g,U];g=cv.getContext('2d');U=px;g.setTransform(px,0,0,px,-x0*px,-y0*px);fn();[g,U]=keep;return cv}
const sprite=(set,name,x0,y0,x1,y1,fn,o={})=>{const cv=paint(x0,y0,x1,y1,fn,o.px);if(o.grain)grainOn(cv);if(o.steep)steep(cv,o.steep);put(set,name,cv,[x0,y0,x1,y1],o.type)};
const grainOn=cv=>{const c=document.createElement('canvas');c.width=cv.width;c.height=cv.height;c.getContext('2d').drawImage(cv,0,0);const q=cv.getContext('2d');q.setTransform(1,0,0,1,0,0);q.globalCompositeOperation='overlay';q.globalAlpha=.34;q.fillStyle=q.createPattern(grain,'repeat');q.fillRect(0,0,cv.width,cv.height);q.globalAlpha=1;q.globalCompositeOperation='destination-in';q.drawImage(c,0,0)};
function back(name,scene,p,h,over){const w=Math.round(h*2.4);sea.width=w;sea.height=h;P=p;T=12;gl.viewport(0,0,w,h);gl.uniform2f(uni.R,w,h);gl.uniform1f(uni.T,T);gl.uniform1f(uni.P,P);gl.uniform1i(uni.S,scene);gl.drawArrays(gl.TRIANGLES,0,3);
 const cv=document.createElement('canvas');cv.width=w;cv.height=h;cv.getContext('2d').drawImage(sea,0,0);if(over){const keep=[g,U];g=cv.getContext('2d');U=h/1000;g.setTransform(U,0,0,U,w/2,h/2);over();[g,U]=keep}put('',name,cv,[-1200,-500,1200,500],'image/jpeg')}
const body=(cx,cy,w,h)=>{g.beginPath();g.moveTo(cx-w*.52,cy-h);g.bezierCurveTo(cx-w*1.16,cy-h*.72,cx-w*1.16,cy+h*.72,cx-w*.52,cy+h);g.lineTo(cx+w*.52,cy+h);g.bezierCurveTo(cx+w*1.16,cy+h*.72,cx+w*1.16,cy-h*.72,cx+w*.52,cy-h);g.closePath()};
const noGlow=f=>{NOGLOW=true;f();NOGLOW=false};
const theBoat=(set,s,o)=>sprite(set,'boat',-.56*s,-.75*s,.72*s,.23*s,()=>noGlow(()=>boat(0,0,s,0)),o);

for(const set of ['moonrise','lantern','chart','whale','paper']){
 sprite(set,'glow',-1,-1,1,1,()=>{const s=[];for(let i=0;i<=24;i++){const d=i/24;s.push([d,`rgba(255,255,255,${(1-d*d)**2/(1+(d/.22)**2)})`])}g.fillStyle=rad(0,0,1,...s);g.fillRect(-1,-1,2,2)},{px:90,steep:1.7});
 sprite(set,'spark',-1.05,-1.05,1.05,1.05,()=>{g.fillStyle='#fff';g.beginPath();for(let i=0;i<8;i++){const q=i*TAU/8,R=i%2?.1:(i%4?.72:1);g.lineTo(Math.sin(q)*R,-Math.cos(q)*R)}g.fill()},{px:70});
 sprite(set,'dot',-1.1,-1.1,1.1,1.1,()=>dot(0,0,1,'#fff'),{px:30});
 sprite(set,'line',0,-1,1,1,()=>{g.fillStyle=lin(0,-1,0,1,[0,'rgba(255,255,255,0)'],[.22,'#fff'],[.78,'#fff'],[1,'rgba(255,255,255,0)']);g.fillRect(0,-1,1,2)},{px:16});
 sprite(set,'haze',0,-1,1,1,()=>{const s=[];for(let i=0;i<=16;i++){const v=i/8-1;s.push([i/16,`rgba(255,255,255,${Math.exp(-v*v*5)*(1-v*v)})`])}g.fillStyle=lin(0,-1,0,1,...s);g.fillRect(0,-1,1,2)},{px:32,steep:1.4});
 sprite(set,'title',-545,-125,545,45,()=>title(0,0,128,.5,0));
}

// 1 moonrise
back('moonrise_sea',0,0,1200);theBoat('moonrise',250);

// 2 lantern
back('lantern_dark',1,0,900);back('lantern_lit',1,1,900);
{const w=168,h=182,S='lantern';
 sprite(S,'pole',-20,-510,490,-340,()=>{g.lineCap='round';const p=()=>{g.beginPath();g.moveTo(470,-560);g.bezierCurveTo(340,-450,150,-490,60,-462);g.bezierCurveTo(10,-446,0,-420,0,-352);g.stroke()};g.strokeStyle='#1b0d1d';g.lineWidth=17;p();g.strokeStyle='rgba(255,170,90,.5)';g.lineWidth=2.5;g.translate(-2,6);p()});
 sprite(S,'unlit',-172,-190,172,190,()=>{g.fillStyle=lin(-w,0,w,0,'#2a1f4d','#5d4478','#7a5684','#4a3569','#231a45');body(0,0,w,h);g.fill()});
 sprite(S,'lit',-172,-190,172,190,()=>{g.fillStyle=lin(0,-h,0,h,'#ffeec2','#ffdc93','#ffbb5e','#f58a3a');body(0,0,w,h);g.fill();g.globalCompositeOperation='source-atop';g.fillStyle=rad(0,40,200,'rgba(255,244,214,.95)','rgba(255,214,130,0)');g.fillRect(-200,-200,400,400)});
 sprite(S,'ribs',-172,-190,172,190,()=>{body(0,0,w,h);g.clip();for(let i=1;i<12;i++){const v=i/12*2-1,yy=v*h,q=w*(.52+.5*(1-v*v)**.8);g.strokeStyle='rgba(96,36,30,.46)';g.lineWidth=2.4;g.beginPath();g.ellipse(0,yy-5,q,12,0,0,Math.PI);g.stroke();g.strokeStyle='rgba(255,240,205,.12)';g.lineWidth=1.6;g.beginPath();g.ellipse(0,yy-2,q,12,0,0,Math.PI);g.stroke()}
  g.fillStyle=lin(-w,0,w,0,[0,'rgba(60,12,50,.78)'],[.24,'rgba(120,30,40,0)'],[.76,'rgba(120,30,40,0)'],[1,'rgba(60,12,50,.78)']);g.fillRect(-w*1.2,-h,w*2.4,h*2)});
 sprite(S,'caps',-106,-250,106,210,()=>{for(const s of [-1,1]){const yy=s*(h+8);g.fillStyle=lin(-100,0,100,0,'#12070f','#5b2a33','#12070f');g.beginPath();g.roundRect(-100,yy-14,200,28,7);g.fill();g.fillStyle='#e9a955';g.fillRect(-100,yy+(s<0?9:-13),200,4)}g.strokeStyle='#e9a955';g.lineWidth=5;g.beginPath();g.arc(0,-h-40,20,0,TAU);g.stroke()});
 sprite(S,'tassel',-26,-4,26,118,()=>{g.strokeStyle='#e9a955';g.lineWidth=4;g.beginPath();g.moveTo(0,0);g.lineTo(0,26);g.stroke();dot(0,32,10,'#ffc56e');g.fillStyle=lin(0,38,0,118,'#ff9d4a','#b3392f');g.beginPath();g.moveTo(-9,38);g.lineTo(9,38);g.lineTo(20,112);g.lineTo(-20,112);g.fill();g.strokeStyle='rgba(90,16,24,.6)';g.lineWidth=1.5;for(let i=-2;i<=2;i++){g.beginPath();g.moveTo(i*3,40);g.lineTo(i*7,111);g.stroke()}});
 sprite(S,'shadow',-84,-112,98,32,()=>{g.scale(150,150);g.fillStyle=g.strokeStyle='#42162a';g.beginPath();g.moveTo(-.5,-.235);g.quadraticCurveTo(-.05,.12,.5,-.2);g.quadraticCurveTo(.475,-.02,.415,.155);g.quadraticCurveTo(.05,.205,-.27,.165);g.quadraticCurveTo(-.46,.1,-.5,-.235);g.moveTo(-.02,-.7);g.bezierCurveTo(.09,-.46,.19,-.22,.245,.02);g.lineTo(-.225,.02);g.bezierCurveTo(-.17,-.2,-.1,-.42,-.02,-.7);g.fill();g.lineWidth=.022;g.beginPath();g.moveTo(.3,-.02);g.bezierCurveTo(.33,-.25,.42,-.47,.52,-.42);g.stroke();dot(.53,-.34,.05,'#42162a')});
 sprite(S,'lamp',-.7,-.9,.7,.9,()=>{g.fillStyle=lin(0,-1,0,1,'#ffe9b0','#ff9d42');g.beginPath();g.roundRect(-.62,-.8,1.24,1.6,.3);g.fill()},{px:50});}

// 3 star chart: the rings that don't move are part of the background
back('chart_sky',2,0,1200,()=>{g.translate(0,-104);const ring=(r,a,w=1.4)=>{g.strokeStyle=`rgba(${GOLD},${a})`;g.lineWidth=w;g.beginPath();g.arc(0,0,r,0,TAU);g.stroke()};
 g.fillStyle=rad(0,0,372,'rgba(20,34,110,.55)','rgba(8,14,56,.25)','rgba(4,8,34,.55)');g.beginPath();g.arc(0,0,372,0,TAU);g.fill();ring(346,.55);ring(372,.8,2);ring(560,.13);ring(566,.13);ring(800,.10);ring(1040,.08);
 g.save();for(let i=0;i<180;i++){g.rotate(TAU/180);g.fillStyle=`rgba(${GOLD},.18)`;g.fillRect(-.7,-560,1.4,i%15?9:26);g.fillRect(-.7,-800,1.4,i%15?6:20)}for(let i=0;i<12;i++){g.rotate(TAU/12);g.strokeStyle=`rgba(${GOLD},.07)`;g.lineWidth=1.2;g.beginPath();g.moveTo(0,-386);g.lineTo(0,-1200);g.stroke()}g.restore();
 for(const r of [120,232])ring(r,.10,1);for(let i=0;i<8;i++){g.save();g.rotate(i*TAU/8);g.strokeStyle=`rgba(${GOLD},.08)`;g.beginPath();g.moveTo(0,0);g.lineTo(0,-346);g.stroke();g.restore()}
 for(let i=0;i<120;i++){const q=-Math.PI/2+(i+.5)*TAU/120;g.strokeStyle=`rgba(${GOLD},.22)`;g.lineWidth=1.5;g.beginPath();g.moveTo(Math.cos(q)*(i%10?352:349),Math.sin(q)*(i%10?352:349));g.lineTo(Math.cos(q)*(i%10?366:369),Math.sin(q)*(i%10?366:369));g.stroke()}});
theBoat('chart',430);
for(let i=0;i<4;i++)sprite('chart','moon'+i,-34,-34,34,34,()=>{const r=25-i*2.5,k=mix(r,-r,1-i/3*.86);dot(0,0,r,'#1c2660');g.fillStyle='#ffe6b8';g.beginPath();g.arc(0,0,r,-Math.PI/2,Math.PI/2,true);g.ellipse(0,0,Math.abs(k),r,0,Math.PI/2,-Math.PI/2,k<0);g.fill();g.strokeStyle=`rgba(${GOLD},.6)`;g.lineWidth=1.3;g.beginPath();g.arc(0,0,r+7,0,TAU);g.stroke()});

// 4 the deep below
back('whale_sea',3,.5,1200,()=>{glow(-360,-388,170,'255,200,190',.5);dot(-360,-388,40,'#ffe9d2');g.save();g.beginPath();g.arc(-360,-388,40,0,TAU);g.clip();dot(-374,-398,12,'rgba(200,150,170,.35)');dot(-346,-378,16,'rgba(200,150,170,.3)');dot(-352,-406,7,'rgba(200,150,170,.3)');g.restore()});
theBoat('whale',128,{px:1.8});
for(const [n,w] of [['body',0],['lights',1],['shut',0],['open',1]]){PART=n;const eye=w=>sprite('whale',n,250,-55,376,80,()=>whale(0,0,1060,{wake:w}));if(n=='body'||n=='lights')sprite('whale',n,-680,-215,545,265,()=>whale(0,0,1060,{wake:w}),n=='lights'?{steep:1.3}:{});else eye(w)}
for(const [n,c] of [['jellyA','120,235,255'],['jellyB','222,140,255']]){T=0;sprite('whale',n,-110,-110,110,150,()=>noGlow(()=>jelly(0,0,34,c,0)),{px:1.8,steep:1.25})}
sprite('whale','bubble',-1.15,-1.15,1.15,1.15,()=>{g.strokeStyle='#fff';g.lineWidth=.2;g.beginPath();g.arc(0,0,1,0,TAU);g.stroke()},{px:14});

// 5 paper theatre. Shadows are blended in linear colour too, which thins them: they are cut deeper here.
{const e=1087;PAPERSHADE=a=>1-(1-a)**2.2;
 const deep=cut;const hill=(c,pts,b=26)=>{g.save();cut(b,-2,.4);g.fillStyle=c;g.beginPath();g.moveTo(-e-50,520);pts.forEach(([x,y])=>g.lineTo(x,y));g.lineTo(e+50,520);g.fill();g.restore()};
 sprite('','paper_sky',-e,-500,e,500,()=>{g.fillStyle=lin(0,-420,0,230,'#4a1f78','#a02f86','#ee5f7e','#ffb37c');g.fillRect(-e,-500,2*e,1000);g.fillStyle=rad(70,-85,620,'rgba(255,226,170,.75)','rgba(255,150,130,.25)','rgba(255,120,140,0)');g.fillRect(-e,-500,2*e,1000)},{px:.8,grain:1,type:'image/jpeg'});
 sprite('paper','moon',-300,-300,300,300,()=>{g.save();cut(46,8,.25);for(const [r,c] of [[262,'#ff9a86'],[222,'#ffb795'],[182,'#fff0cf']])dot(0,0,r,c);g.restore();for(const [x,y,r] of [[-52,-48,30],[44,34,42],[58,-78,17],[-24,76,20],[-100,36,14]]){g.save();g.beginPath();g.arc(x,y,r,0,TAU);g.clip();dot(x,y,r,'#f4d3ae');g.lineWidth=5;g.strokeStyle='rgba(190,120,110,.35)';g.beginPath();g.arc(x-2,y-3,r+1,0,TAU);g.stroke();g.restore()}},{grain:1,px:1.2});
 sprite('paper','cloud',-180,-145,185,45,()=>{cut(20,9,.32);g.fillStyle='#fff';g.beginPath();g.moveTo(-150,0);g.arc(-105,-26,42,Math.PI*.8,Math.PI*1.6);g.arc(-30,-56,60,Math.PI*1.05,Math.PI*1.85);g.arc(58,-36,48,Math.PI*1.3,Math.PI*.05);g.lineTo(158,0);g.closePath();g.fill();g.shadowColor='transparent';g.fill()},{grain:1});
 sprite('','paper_hills',-e,-160,e,260,()=>{hill('#a8407f',[[-1140,40],[-760,-90],[-650,-20],[-520,-125],[-390,10],[-260,85],[0,120],[300,100],[430,20],[540,60],[690,-105],[800,-30],[900,-85],[1140,30]]);hill('#6d2c79',[[-1140,-10],[-820,20],[-700,-35],[-560,60],[-420,95],[-200,140],[340,140],[520,82],[640,70],[760,20],[880,60],[1140,-20]])},{grain:1,px:1.2});
 sprite('paper','headland',310,50,1087,230,()=>hill('#43206c',[[330,220],[400,150],[450,128],[490,104],[620,98],[670,122],[740,112],[860,80],[1140,60]]),{grain:1,px:1.2});
 sprite('paper','lighthouse',-46,-220,46,34,()=>{const lx=0,ly=0;g.save();cut(14,5,.5);g.fillStyle='#fff0da';g.beginPath();g.moveTo(-27,20);g.lineTo(-17,-142);g.lineTo(17,-142);g.lineTo(27,20);g.fill();g.restore();g.fillStyle='#d8364f';for(const v of [0,2]){const y0=-142+v*40,y1=y0+40,q=y=>mix(17,27,(y+142)/162);g.beginPath();g.moveTo(-q(y0),y0);g.lineTo(q(y0),y0);g.lineTo(q(y1),y1);g.lineTo(-q(y1),y1);g.fill()}g.fillStyle='#3b1552';g.fillRect(-25,-148,50,8);g.fillRect(-13,-182,26,34);g.fillStyle='#ffe59a';g.fillRect(-10,-178,20,28);g.fillStyle='#d8364f';g.beginPath();g.moveTo(-20,-180);g.lineTo(0,-206);g.lineTo(20,-180);g.fill()},{grain:1});
 sprite('paper','beam',0,-60,640,60,()=>{g.fillStyle=lin(0,0,640,0,'rgba(255,226,150,.62)','rgba(255,190,120,0)');g.beginPath();g.moveTo(0,-5);g.lineTo(640,-58);g.lineTo(640,58);g.lineTo(0,5);g.fill()},{steep:1.3,px:.8});
 [[168,30,190,'#5b3aa8','#3d2487',24],[212,38,236,'#3f47bd','#2b2c93',24],[262,44,282,'#2563c4','#173a92',24],[318,46,330,'#1a4aa6','#10256e',30]].forEach(([y,amp,len,c,c2,b],i)=>sprite('paper','wave'+i,-3,y-amp-34,len+3,352,()=>{g.save();cut(b,-5,.5);g.fillStyle=lin(0,y-amp,0,y+150,c,c2);g.beginPath();g.moveTo(-len*3,540);g.lineTo(-len*3,y);for(let x=-len*3;x<len*3;x+=len){g.bezierCurveTo(x+len*.30,y+amp*.25,x+len*.52,y-amp*.95,x+len*.80,y-amp);g.bezierCurveTo(x+len*.98,y-amp*1.02,x+len*1.02,y-amp*.45,x+len*.90,y-amp*.42);g.bezierCurveTo(x+len*.86,y-amp*.2,x+len*.93,y,x+len,y)}g.lineTo(len*3,540);g.fill();g.shadowColor='transparent';g.strokeStyle='rgba(255,255,255,.12)';g.lineWidth=2;g.stroke();g.restore()},{grain:1}));
 sprite('paper','boat',-185,-245,225,90,()=>{g.save();cut(26,8,.5);g.fillStyle='#3c1450';g.scale(300,300);g.beginPath();g.moveTo(-.48,-.2);g.quadraticCurveTo(-.05,.2,.48,-.18);g.lineTo(.4,.14);g.lineTo(-.27,.15);g.fill();g.beginPath();g.moveTo(-.02,-.68);g.lineTo(-.2,0);g.lineTo(.22,0);g.fill();g.restore();noGlow(()=>boat(0,0,300,0))},{grain:1});
 for(const on of [0,1])sprite('paper',on?'starlit':'star',-56,-52,56,64,()=>{const S=(r,c)=>{g.fillStyle=c;g.beginPath();for(let j=0;j<10;j++){const q=j*TAU/10,R=j%2?r*.47:r;g.lineTo(Math.sin(q)*R,-Math.cos(q)*R)}g.closePath();g.fill()};g.save();cut(16,7,.6);S(36,on?'#ffd071':'#59407f');g.restore();for(let j=0;j<5;j++){const q=j*TAU/5;g.fillStyle=on?'rgba(255,248,214,.75)':'rgba(255,255,255,.10)';g.beginPath();g.moveTo(0,0);g.lineTo(Math.sin(q)*36,-Math.cos(q)*36);g.lineTo(Math.sin(q+TAU/10)*17,-Math.cos(q+TAU/10)*17);g.fill()}},{grain:1});
 sprite('','paper_frame',-e,-500,e,500,()=>{const frame=(rx,ry,cy,seed,c,c2,b=44)=>{g.save();cut(b,12,.72);g.fillStyle=lin(0,-500,0,500,c,c2);g.beginPath();g.rect(-e-80,-600,2*e+160,1200);const n=160;for(let i=n;i>=0;i--){const q=i/n*TAU,p=2.7,C=Math.cos(q),S=Math.sin(q),R=(Math.abs(C)**p+Math.abs(S)**p)**(-1/p),wob=1+.022*Math.sin(q*5+seed)+.014*Math.sin(q*9-seed*2);g[i==n?'moveTo':'lineTo'](C*R*rx*wob,cy+S*R*ry*wob)}g.closePath();g.fill('evenodd');g.shadowColor='transparent';g.strokeStyle='rgba(255,220,235,.10)';g.lineWidth=2;g.stroke();g.restore()};
  frame(800,372,-62,1,'#7a2b83','#4a2186');frame(880,408,-66,2.6,'#531f73','#321a6c');frame(962,446,-72,4.1,'#33175c','#1f1452');frame(1046,484,-80,5.7,'#1b0f3f','#110d36')},{grain:1,px:1.2});}

document.body.innerHTML='';const pre=document.createElement('pre');pre.id='baked';pre.textContent=JSON.stringify(OUT);document.body.append(pre);document.title='baked';
