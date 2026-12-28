# Indigo round 2: glazes with real gold seams (albedo, metal/smooth, normal, glow), and dyed silk.
import numpy as np
from PIL import Image, ImageFilter
O='/private/tmp/claude-501/s/537337507709/scratchpad/unity/Assets/_StarlitTides/Generated/BoatSkins/Textures/'
R=np.random.default_rng(11)
def sm(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def mix(a,b,k): return a*(1-k[...,None])+b*k[...,None]
def noise(X,Y,px,f,seed,oct=4):   # value noise, periodic in x with period px
    r=np.random.default_rng(seed); out=0; amp=1; tot=0
    for o in range(oct):
        nx=max(1,int(round(px*f))); ny=int(np.ceil(Y.max()*f))+3; g=r.random((ny,nx)); x=X/px*nx; y=np.maximum(Y,0)*f
        i=np.floor(x).astype(int); j=np.floor(y).astype(int); a=x-i; b=y-j; a=a*a*(3-2*a); b=b*b*(3-2*b)
        out=out+amp*((g[j,i%nx]*(1-a)+g[j,(i+1)%nx]*a)*(1-b)+(g[j+1,i%nx]*(1-a)+g[j+1,(i+1)%nx]*a)*b); tot+=amp; amp*=.5; f*=2
    return out/tot
def seams(X,Y,px,pts,warp,seed):   # distance to the cracks between shards, and which shard
    wx=X+warp*(noise(X,Y+1,px,4,seed)-.5)+warp*.25*(noise(X,Y+1,px,18,seed+5)-.5); wy=Y+warp*(noise(X,Y+1,px,4,seed+1)-.5)+warp*.25*(noise(X,Y+1,px,18,seed+6)-.5)
    D=[]
    for x,y in pts:
        dx=np.abs(wx-x)%px; dx=np.minimum(dx,px-dx); D.append(np.sqrt(dx**2+(wy-y)**2).astype('f4'))
    D=np.stack(D); idx=np.argsort(D,0)[:3]; d=np.take_along_axis(D,idx,0); return (d[1]-d[0])*.5,(d[2]-d[0])*.5,idx[0]
def save(name,alb,metal,smooth,h,glow):
    Image.fromarray(np.clip(alb,0,255).astype('uint8')).save(O+name+'_albedo.png')
    ms=np.zeros(alb.shape[:2]+(4,),'uint8'); ms[...,0]=ms[...,1]=ms[...,2]=np.clip(metal,0,1)*255; ms[...,3]=np.clip(smooth,0,1)*255; Image.fromarray(ms).save(O+name+'_metal.png')
    gx=(np.roll(h,-1,1)-np.roll(h,1,1)); gy=(np.roll(h,-1,0)-np.roll(h,1,0)); n=np.stack([-gx,gy,np.ones_like(h)],-1); n/=np.linalg.norm(n,axis=-1,keepdims=True)
    Image.fromarray(((n*.5+.5)*255).astype('uint8')).save(O+name+'_normal.png'); Image.fromarray(np.clip(glow,0,255).astype('uint8')).save(O+name+'_glow.png')
GOLD=np.array([232,182,98.]); GOLDLIT=np.array([255,214,140.])
def glaze(X,Y,px,depth,seed):   # deep blue that pools dark low down and breaks pale toward the top, with fine streaks
    n=noise(X,Y,px,3,seed); st=noise(X*1.0,Y*.12,px,42,seed+2,3); k=np.clip(depth*.75+.25*n+(st-.5)*.34,0,1)
    a=mix(np.array([9,17,64.])*np.ones(X.shape+(3,)),np.array([25,52,150.]),sm(.18,.62,k)); return mix(a,np.array([104,146,220.]),sm(.70,1.0,k)*.75)
def paint_gold(alb,d,d3,w,cell,filled,h0):
    pool=.9*sm(.05,0,d3); W=w*(1+1.3*pool); g=sm(W*1.12,W*.86,d)
    for c in filled: g=np.maximum(g,(cell==c)*1.0)
    g=np.maximum(g,0); return g
def hull(name,mode):
    W,H=4096,1024; px=4.9; hy=.65; Y,X=np.mgrid[0:H,0:W].astype('f4'); X=X/W*px; v=1-(Y+.5)/H; Yv=v*hy
    old=np.array(Image.open(O+'porcelain_albedo.png').convert('RGB')).astype('f4'); line=np.clip((235-old[...,0])/120,0,1)*(old[...,2]>old[...,0]+18); up=v>.30
    white=old.copy(); goldold=(old[...,0]>old[...,2]+25)&(v<.975); blur=np.array(Image.fromarray(np.uint8(np.dstack([white]))).filter(ImageFilter.MedianFilter(9))).astype('f4'); white[goldold]=np.array([244,246,250.])
    white=mix(white,np.array([28,50,140.])*np.ones_like(white),line*up*.85)
    pts=[]; r=np.random.default_rng(5)
    while len(pts)<(34 if mode==2 else 46):
        p=(r.uniform(0,px),r.uniform(-.06,hy+.06))
        if all(min(abs(p[0]-q[0]),px-abs(p[0]-q[0]))**2+(p[1]-q[1])**2>(.19 if mode==2 else .165)**2 for q in pts): pts.append(p)
        else:
            r.random();
            if r.random()<.002: break
    d,d3,cell=seams(X,Yv,px,pts,.16,21)
    if mode==2:   # dipped: the blue glaze has run up the hull and stops in a soft wandering edge
        edge=.66+.13*(noise(X,Yv*0,px,1.1,31,3)-.5)*2+.05*(noise(X,Yv*0,px,7,32,2)-.5)*2; k=sm(edge+.012,edge-.012,v); rim=np.exp(-((v-edge+.02)/.022)**2)
        gl=glaze(X,Yv,px,np.clip(v/edge,0,1)*.72,41); gl=mix(gl,np.array([176,200,240.])*np.ones_like(gl),line*up*.55); a=mix(white,gl,k); a=mix(a,np.array([14,24,84.])*np.ones_like(a),rim*k*.6); hgt=k*2.2; w=.0065; filled=[]
    else:
        a=glaze(X,Yv,px,.10+.55*v**2,41); a=mix(a,np.array([92,128,206.])*np.ones_like(a),line*up*.55); hgt=np.zeros_like(v); w=.0085; filled=[i for i in range(len(pts)) if r.random()<.13]
    g=paint_gold(a,d,d3,w,cell,filled,0); g[v>.975]=0
    # shards differ a little in tone, as mended pots do
    tone=np.array([r.uniform(.86,1.12) for _ in pts])[cell]; a*= (1+(tone-1)*(.35 if mode==2 else 1))[...,None]
    leaf=.88+.24*noise(X,Yv,px,30,51,3); a=mix(a,GOLD*leaf[...,None],g); a[v>.975]=GOLD
    soft=np.array(Image.fromarray((g*255).astype('uint8')).filter(ImageFilter.GaussianBlur(3))).astype('f4')/255
    save(name,a,g*.45,.90-.28*g,hgt+soft*7+noise(X,Yv,px,6,61)*2.2,a*(1-g[...,None])*np.array([.20,.30,.42])*(1.7 if mode==3 else .9)+GOLDLIT*leaf[...,None]*g[...,None]*(.42 if mode==2 else .62)+a*0)
def fan(name,mode):   # a brise fan: thin porcelain blades side by side, mended across with gold
    N=2048; Y,X=np.mgrid[0:N,0:N].astype('f4')/N; v=1-Y; nb=20; px=2.4; f=(X*nb)%1
    old=np.array(Image.open(O+'fan_albedo.png').convert('RGB').resize((N,N),Image.LANCZOS)).astype('f4'); lum=old.mean(-1); wl=np.array(Image.fromarray(lum.astype('uint8')).filter(ImageFilter.GaussianBlur(26))).astype('f4'); line=np.clip((lum-wl-9)/38,0,1)*(v<.72)*(v>.30)
    if mode==2:
        a=mix(np.array([22,46,142.])*np.ones((N,N,3)),np.array([246,248,252.]),sm(.36,.86,v+.10*(noise(X*px,Y,px,3,71)-.5))); a=mix(a,np.array([225,236,252.]),line*.8*(v<.62))
    else: a=glaze(X*px,Y,px,.06+.62*v**2.2,72); a=mix(a,np.array([150,182,236.]),line*.8)
    band=sm(.006,.003,np.abs(v-.90))+sm(.004,.002,np.abs(v-.875)); 
    r=np.random.default_rng(8 if mode==2 else 9); pts=[(((i%6)+.5+.5*((i//6)%2)+r.uniform(-.28,.28))*px/6,((i//6)+.5+r.uniform(-.3,.3))/(2 if mode==2 else 3)) for i in range(12 if mode==2 else 18)]
    d,d3,cell=seams(X*px,v,px,pts,.22,81); g=np.maximum(paint_gold(a,d,d3,.006 if mode==2 else .008,cell,[],0),np.clip(band,0,1)); g*=v<.985
    gap=sm(.05,.0,np.minimum(f,1-f)); a*=(1-.45*gap)[...,None]; leaf=.88+.24*noise(X*px,Y,px,30,52,3); a=mix(a,GOLD*leaf[...,None],g); a[v>.985]=GOLD
    soft=np.array(Image.fromarray((g*255).astype('uint8')).filter(ImageFilter.GaussianBlur(3))).astype('f4')/255
    save(name,a,g*.45,.86-.25*g,soft*6+np.sin(f*np.pi)**.5*9,a*(1-g[...,None])*np.array([.20,.30,.42])*(1.7 if mode==3 else .9)+GOLDLIT*leaf[...,None]*g[...,None]*(.42 if mode==2 else .62))
def curl(name,mode):   # the bow's curl: x once round it, y along it
    W,H=512,3072; px=.40; Y,X=np.mgrid[0:H,0:W].astype('f4'); X=X/W*px; Yv=Y/H*2.53
    a=np.array([244,246,250.])*np.ones((H,W,3)) if mode==2 else glaze(X,Yv,px,.35+.2*noise(X,Yv,px,3,45),46)
    r=np.random.default_rng(12); k=.36; n=5 if mode==2 else 8; pts=[((i%2*.5+.25+r.uniform(-.1,.1))*px,(i+.5+r.uniform(-.25,.25))*2.53*k/n) for i in range(n)]
    d,d3,cell=seams(X,Yv*k,px,pts,.10,85); g=paint_gold(a,d,d3,.0032 if mode==2 else .0042,cell,[],0); leaf=.88+.24*noise(X,Yv,px,30,53,3); a=mix(a,GOLD*leaf[...,None],g)
    soft=np.array(Image.fromarray((g*255).astype('uint8')).filter(ImageFilter.GaussianBlur(2))).astype('f4')/255
    save(name,a[::-1],(g*.45)[::-1],(.9-.28*g)[::-1],(soft*6)[::-1],(a*(1-g[...,None])*np.array([.20,.30,.42])*(1.7 if mode==3 else .35)+GOLDLIT*leaf[...,None]*g[...,None]*(.42 if mode==2 else .62))[::-1])
def silk(name,stops,pattern):   # v 0 where it is sewn, 1 at the free end; fold-dyed rings and a fine weave
    W,H=1024,2048; Y,X=np.mgrid[0:H,0:W].astype('f4'); X/=W; v=1-Y/H; n=noise(X*2,v*3,2,2.2,91); q=np.clip(v+.16*(n-.5)*2+.05*(noise(X*2,v*.4,2,24,92,2)-.5),0,1)
    a=np.stack([np.interp(q,[s[0] for s in stops],[s[1][k] for s in stops]) for k in range(3)],-1)
    if pattern:
        r=np.random.default_rng(3)
        for row in range(5):
            for i in range(6):
                cx=(i+.5*(row%2)+.25)/6; cy=.34+row*.125; dx=np.abs(X-cx); dx=np.minimum(dx,1-dx)*1.0; rr=np.sqrt((dx*1.0)**2+((v-cy)*1.7)**2); an=np.arctan2((v-cy)*1.7,X-cx); wob=1+.10*np.sin(an*9+i)+.06*np.sin(an*17+row)
                for rad in (.052,.034,.016): k=np.exp(-((rr*wob-rad)/.0042)**2)*(.55+.45*noise(X*2,v*3,2,20,95+row,2)); a=mix(a,np.array([214,228,250.]),k*pattern)
    weave=1+.028*np.sin(X*W*np.pi*.5)*np.sin(Y*np.pi*.5); a*=weave[...,None]; Image.fromarray(np.clip(a,0,255).astype('uint8')).save(O+name+'.png')
import sys
if __name__=='__main__':
    import subprocess
    if len(sys.argv)>1: exec(sys.argv[1]); sys.exit()
    ps=[subprocess.Popen([sys.executable,__file__,j]) for j in ["hull('indigo3_dip',2)", "curl('indigo3_curl2',2)", "curl('indigo3_curl3',3)", "hull('indigo3_night',3)", "fan('indigo3_blade2',2)", "fan('indigo3_blade3',3)", "silk('indigo3_silk',[(0,(28,52,150)),(.25,(52,92,194)),(.55,(138,176,232)),(.8,(226,236,250)),(1,(250,251,253))],0)", "silk('indigo3_silkdeep',[(0,(20,38,124)),(.45,(17,33,110)),(.75,(40,78,182)),(1,(150,186,238))],.75)"]]
    [q.wait() for q in ps]
    S=Image.new('RGB',(2000,1560)); y=0
    for n in ('indigo3_dip_albedo','indigo3_night_albedo'): S.paste(Image.open(O+n+'.png').resize((2000,500)),(0,y)); y+=510
    for i,n in enumerate(('indigo3_blade2_albedo','indigo3_blade3_albedo','indigo3_blade3_glow','indigo3_silk','indigo3_silkdeep')): S.paste(Image.open(O+n+'.png').convert('RGB').resize((390,540)),(i*402,y))
    S.save('/private/tmp/claude-501/s/537337507709/scratchpad/indigo/tex2.png')
