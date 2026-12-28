# Sakura Drift, new designs: painted blossoms, cherry wood, bark, petal, parasol paper, basket, bark shingles, dyed silk.
import numpy as np, sys
from PIL import Image, ImageFilter
from concurrent.futures import ProcessPoolExecutor
O='/private/tmp/claude-501/s/537337507709/scratchpad/unity/Assets/_StarlitTides/Generated/BoatSkins/Textures/'
def sm(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def mix(a,b,k): return a*(1-k[...,None])+np.asarray(b,'f4')*k[...,None]
def noise(X,Y,px,f,seed,oct=4):
    r=np.random.default_rng(seed); out=0; amp=1; tot=0
    for o in range(oct):
        nx=max(1,int(round(px*f))); ny=int(np.ceil(Y.max()*f))+3; g=r.random((ny,nx)); x=X/px*nx; y=np.maximum(Y,0)*f
        i=np.floor(x).astype(int); j=np.floor(y).astype(int); a=x-i; b=y-j; a=a*a*(3-2*a); b=b*b*(3-2*b)
        out=out+amp*((g[j,i%nx]*(1-a)+g[j,(i+1)%nx]*a)*(1-b)+(g[j+1,i%nx]*(1-a)+g[j+1,(i+1)%nx]*a)*b); tot+=amp; amp*=.5; f*=2
    return out/tot
def grad(q,st): return np.stack([np.interp(q,[s[0] for s in st],[s[1][k] for s in st]) for k in range(3)],-1).astype('f4')
def put(n,a): Image.fromarray(np.clip(a,0,255).astype('uint8')[::-1]).save(O+'sk_'+n+'.png')      # row 0 of a is v=0
def normal(n,h,k=1.):
    gx=(np.roll(h,-1,1)-np.roll(h,1,1))*k; gy=(np.roll(h,-1,0)-np.roll(h,1,0))*k; v=np.stack([-gx,-gy,np.ones_like(h)],-1); v/=np.linalg.norm(v,axis=-1,keepdims=True); put(n+'_n',(v*.5+.5)*255)
def grid(w,h): Y,X=np.mgrid[0:h,0:w].astype('f4'); return X/w,Y/h
def petal(px,py,L=1.,W=.40):     # px along, py across; returns mask 0..1 and t along
    t=px/L; w=W*np.clip(t,0,1)**.55*np.sqrt(np.clip(1-np.clip(t,0,1)**4.5,0,1)); notch=.13*np.exp(-(py/.075)**2)
    return sm(0,.02,w-np.abs(py))*sm(0,.02,(1-notch)-t)*(t>0),t,np.abs(py)/np.maximum(w,1e-3)
def flower(n,pal,rot=0,open=1.,seed=0,five=5):
    y,x=np.mgrid[-1:1:n*1j,-1:1:n*1j].astype('f4'); x=x*1.06; y=y*1.06; col=np.zeros((n,n,3),'f4')+pal[1]; al=np.zeros((n,n),'f4'); r=np.random.default_rng(seed)
    for k in [0,2,4,1,3][:five]:
        a=rot+k*2*np.pi/5+r.uniform(-.06,.06); L=r.uniform(.93,1.); px=x*np.cos(a)+y*np.sin(a); py=(-x*np.sin(a)+y*np.cos(a)); m,t,e=petal(px,py,L,.455*open)
        sh=sm(.10,.0,.0) ; c=grad(t,[(0,pal[2]),(.16,pal[2]),(.42,pal[1]),(.80,pal[0]),(1,pal[0])]); vein=.5+.5*np.cos(np.arctan2(py,px+.05)*34); c=c*(1-.05*(vein**4)*sm(.2,.5,t))[...,None]; c=mix(c,pal[1],.55*sm(.75,1.,e)); c=c*(1-.10*sm(.0,.9,py/.4*np.sign(1)))[...,None]
        halo=np.clip(petal(px,py+.03,L*1.02,.49*open)[0]-m,0,1)*al; col=mix(col,np.array(pal[2])*.85,halo*.45); col=mix(col,c,m); al=np.maximum(al,m)
    rr=np.hypot(x,y); col=mix(col,pal[3],sm(.10,.05,rr))
    for k in range(16):
        a=r.uniform(0,2*np.pi); R=r.uniform(.22,.42); d=np.abs(-x*np.sin(a)+y*np.cos(a)); al2=x*np.cos(a)+y*np.sin(a); col=mix(col,(255,236,240),sm(.014,.006,d)*(al2>0)*(al2<R)); col=mix(col,(250,205,92),sm(.034,.022,np.hypot(x-R*np.cos(a),y-R*np.sin(a))))
    return col,al
PAL=[((255,243,246),(255,216,227),(240,120,158),(190,46,88)),((255,224,233),(252,186,206),(226,92,138),(176,36,80)),((248,184,205),(236,138,172),(200,66,116),(150,26,70))]
def blossom():
    n=512; T=[]; 
    for p,s in ((0,1),(1,2),(2,3)): T.append(flower(n,PAL[p],.3*s,1.,s))
    y,x=np.mgrid[-1:1:n*1j,-1:1:n*1j].astype('f4'); c=np.zeros((n,n,3),'f4')+PAL[2][1]; a=np.zeros((n,n),'f4')   # a spray of buds
    for bx,by,s,g in ((-.35,.45,.34,0),(.38,.30,.30,1),(.02,-.05,.36,0),(-.45,-.25,.24,1),(.42,-.42,.26,0)):
        d=np.hypot((x-bx)/s*1.15,(y-by)/s); st=np.abs(x-bx*(1-sm(by,-1,y)))-.022; k=sm(.02,.0,st)*(y<by); c=mix(c,(120,60,70),k*(1-a)); a=np.maximum(a,k); m=sm(1.,.96,d); q=grad(np.clip((y-by)/s*.5+.5,0,1),[(0,(150,34,70)),(.35,(226,92,138)),(1,(255,206,222))]); c=mix(c,q,m); a=np.maximum(a,m)
    T.append((c,a))
    for p in (0,1):                                                          # one loose petal
        m,t,e=petal((x+.95)/1.9,y*.62,1.,.5); T.append((grad(t,[(0,PAL[p][2]),(.4,PAL[p][1]),(1,PAL[p][0])]),m))
    T.append(flower(n,PAL[0],-.5,.92,7,4)); m,t,e=petal((x+.95)/1.9,y*.9,1.06,.36); T.append((mix(grad(t,[(0,(120,64,48)),(1,(176,116,70))]),(206,150,110),sm(.06,.0,np.abs(y))*.6),m))
    A=np.zeros((n*2,n*4,4),'f4')
    for i,(c,a) in enumerate(T): A[(i//4)*n:(i//4+1)*n,(i%4)*n:(i%4+1)*n,:3]=c; A[(i//4)*n:(i//4+1)*n,(i%4)*n:(i%4+1)*n,3]=a*255
    put('blossom',A)
def stamp(a,cx,cy,s,k,rot,asp=1.):     # paints a flower on an image; asp stretches in x
    H,W=a.shape[:2]; c,m=flower(256,PAL[k],rot,1.,int(cx*999)); w=int(s*W*asp); h=int(s*W); c=np.array(Image.fromarray(np.clip(c,0,255).astype('uint8')).resize((w,h),Image.LANCZOS)).astype('f4'); m=np.array(Image.fromarray((m*255).astype('uint8')).resize((w,h),Image.LANCZOS)).astype('f4')/255
    x0=int(cx*W)-w//2; y0=int(cy*H)-h//2
    ys=np.arange(max(0,y0),min(H,y0+h)); xs=np.arange(x0,x0+w); yy=ys-y0; a[np.ix_(ys,xs%W)]=mix(a[np.ix_(ys,xs%W)],0,np.zeros((len(ys),w)))*(1-m[yy][...,None])+c[yy]*m[yy][...,None]
def planks(name,c0,c1,n,seed,seam):
    W,H=2048,1024; X,v=grid(W,H); p=np.floor(v*n); r=np.random.default_rng(seed); off=r.uniform(0,1,n+1)[p.astype(int)]; tone=r.uniform(-.5,.5,n+1)[p.astype(int)]
    g=noise((X+off)%1*1,v*n*1.+p*3,1,6,seed,3)-.5; rings=.5+.5*np.sin((v*n*9+4.5*noise((X+off)%1,v*n*.6+p*2,1,3,seed+1,3))*3.1); fine=noise((X+off)%1,v*160,1,14,seed+2,2)-.5; k=np.clip(.5+.35*tone+.55*g+.22*(rings-.5)+.35*fine,0,1)
    a=grad(k,[(0,c0),(1,c1)]); f=v*n-p; e=np.minimum(f,1-f); a=mix(a,np.array(c0)*seam,sm(.055,.012,e)); peg=((X*6+off*3)%1-.5)/6*W; a=mix(a,np.array(c0)*.55,sm(6,4,np.hypot(peg,(f-.5)*H/n))*.8); put(name,a); normal(name,sm(0,.07,e)*7+rings*.5+fine*1.2)
def wood(): planks('cedar',(66,34,34),(142,82,66),7,3,.35)
def pale(): planks('pale',(206,172,146),(244,222,200),8,5,.62)
def bark():
    W,H=512,1024; X,v=grid(W,H); n=noise(X,v*2,1,5,8,4); a=grad(np.clip(n*1.3-.15,0,1),[(0,(50,32,38)),(.5,(88,60,62)),(1,(126,94,90))]); h=n*4
    r=np.random.default_rng(4)
    for i in range(120):
        cx,cy=r.random(2); w=r.uniform(.05,.17); t=r.uniform(.0016,.0042); dx=np.abs(X-cx); dx=np.minimum(dx,1-dx); m=sm(1.,.7,(dx/w)**2+((v-cy)/t)**2); a=mix(a,(178,140,126),m*.8); h+=m*3
    put('bark',a); normal('bark',h)
def petaltex(name='petal',st=[(0,(206,58,112)),(.14,(232,112,154)),(.38,(250,176,200)),(.72,(255,220,230)),(1,(255,242,246))]):   # u across the petal (rays from its base), v from its base to its edge
    W,H=2048,1024; X,v=grid(W,H); n=noise(X*4,v*2,4,2,31)-.5; a=grad(np.clip(v+.10*n,0,1),st)
    s=X-.5; ve=np.zeros_like(X)
    for k in range(-9,10):
        c=k*.052*(1+.10*v); ve=np.maximum(ve,sm(.0042,.0008,np.abs(s-c-.004*np.sin(v*9+k)))*sm(1.,.72,v)*.9)
        for sg in (-1,1):
            f0=.34+.03*(k%3); ve=np.maximum(ve,sm(.0032,.0006,np.abs(s-c-sg*.030*np.clip(v-f0,0,1)**1.2*1.5))*(v>f0)*sm(1.,.80,v)*.6)
    a=mix(a,(224,104,150),ve*.5); a=mix(a,(255,250,251),sm(.985,.995,v)*.8); put(name,a); normal(name,ve*2.5+n*2)
def petal2(): petaltex('petal2',[(0,(140,44,82)),(.20,(190,84,122)),(.45,(226,140,168)),(.75,(244,192,208)),(1,(253,230,236))])
def parasol():    # u round, v from the crown to the edge
    W,H=4096,1024; X,v=grid(W,H); n=noise(X*8,v*2,8,4,41)-.5; fib=noise(X*8,v*2,8,60,43,2)-.5; a=grad(np.clip(v+.05*n,0,1),[(0,(170,62,98)),(.30,(206,112,142)),(.62,(228,158,180)),(1,(240,190,204))])
    a=mix(a,(255,240,243),sm(.60,.61,v)*sm(.80,.79,v)); r=np.random.default_rng(12)
    for i in range(22): stamp(a,(i+.5+r.uniform(-.2,.2))/22,.70+r.uniform(-.07,.07),r.uniform(.020,.030),1+(i%2),r.uniform(0,6),1.)
    a=mix(a,(150,30,74),sm(.985,.99,v)); a=mix(a,(150,30,74),sm(.05,.045,v)); rib=np.abs((X*32)%1-.5); a*=(1-.20*sm(.44,.5,rib)+.10*fib)[...,None]; put('parasol',a); normal('parasol',sm(.5,.40,rib)*5+fib*2)
def basket():
    W=H=1024; X,v=grid(W,H); N,M=48,16; p=np.floor(v*M); q=np.floor(X*N); f=v*M-p; g=X*N-q; over=((p+q)%2); arch=np.where(over==1,np.sin(np.pi*g),.35*np.sin(np.pi*g)); strip=np.sin(np.pi*f)**.5; stake=(np.sin(np.pi*g)**.5)*(1-over)*.75; h=np.maximum(strip*arch,stake)
    r=np.random.default_rng(9); tone=r.uniform(-.5,.5,(M+1,))[p.astype(int)]; fib=noise(X,v*90,1,10,17,2)-.5; a=grad(np.clip(h*.85+.12*tone+.25*fib,0,1),[(0,(74,42,30)),(.35,(158,104,66)),(.8,(222,178,124)),(1,(242,208,158))]); band=(p%8==5); a=mix(a,a*np.array([.92,.48,.52]),band.astype('f4')); put('basket',a); normal('basket',h*9+fib)
def shingle():
    W,H=2048,1024; X,v=grid(W,H); N,M=40,15; y=v*M; p=np.floor(y); f=y-p; x=X*N+.5*(p%2); q=np.floor(x); g=x-q; r=np.random.default_rng(21); tone=r.uniform(-.5,.5,(M+1,N+1))[p.astype(int),(q%N).astype(int)]; edge=f-(.10*np.cos((g-.5)*2*np.pi)*-1+.0); fib=noise(X*1,v*3,1,120,22,2)-.5
    a=grad(np.clip(.42+.42*tone+.30*f+.4*fib,0,1),[(0,(58,38,58)),(.5,(104,70,92)),(1,(160,116,134))]); a*=(1-.55*sm(.10,.0,f)-.35*sm(.05,.0,np.minimum(g,1-g)))[...,None]; put('shingle',a); normal('shingle',f*7*sm(0,.05,np.minimum(g,1-g))+fib)
def silk():
    W,H=2048,1024; X,v=grid(W,H); n=noise(X*2,v,2,4,51)-.5; a=grad(np.clip(v+.12*n,0,1),[(0,(255,240,243)),(.45,(250,196,212)),(1,(214,72,120))]); r=np.random.default_rng(5)
    for i in range(16): stamp(a,(i+.5)/16,.62+.20*np.sin(i*2.4),r.uniform(.030,.052),0,r.uniform(0,6),1.)
    put('silk',a)
def shell():    # hull of the sail boat: white at the rim, rose at the keel, a painted cherry bough
    W,H=4096,1024; X,v=grid(W,H); n=noise(X*4,v,4,3,61)-.5; a=grad(np.clip(v+.10*n,0,1),[(0,(176,40,88)),(.30,(216,92,136)),(.58,(248,196,212)),(.80,(255,240,242)),(1,(255,246,246))]); 
    for x0,sg in ((.0,1),(1.,-1)):
        s=(X-x0)*sg; c=.80-.32*s+.05*np.sin(s*16); a=mix(a,(92,52,58),sm(.013,.008,np.abs(v-c)*(1+s))*(s<.62)*sm(.62,.4,s)**.3); r=np.random.default_rng(3)
        for i in range(17): s0=.05+.035*i; stamp(a,(x0+sg*s0)%1,.80-.32*s0+.05*np.sin(s0*16)+r.uniform(-.10,.10),r.uniform(.020,.034),i%3,r.uniform(0,6),1.)
    put('shell',a)
def rose():
    W,H=1024,512; X,v=grid(W,H); n=noise(X,v,1,5,71)-.5; put('rose',grad(np.clip(v+.2*n,0,1),[(0,(244,178,196)),(.6,(250,206,218)),(1,(255,232,237))]))
F=[blossom,wood,pale,bark,petaltex,parasol,basket,shingle,silk,shell,rose,petal2]
def go(i): F[i](); return F[i].__name__
if __name__=='__main__':
    with ProcessPoolExecutor(4) as e: print(*e.map(go,range(len(F))))
