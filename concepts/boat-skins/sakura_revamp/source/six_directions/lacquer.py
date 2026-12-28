"""Sakura Drift, Form II and III: a sleek closed boat of pearl lacquer whose outline is one cherry petal, with a single painted cherry branch."""
import sys,time,multiprocessing as mp
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
from dk import *
K=4096; PX=436.; ZA,ZB=-4.2,5.2; XW=1.5                       # deck canvas: z along the picture, x across
R_DECK=(0,0,4096,1308); R_SIDE=(0,1324,4096,1000); R_POOL=(0,2340,1700,640); SW={}
for i,n in enumerate(('gold','white','blush','wood','glow','petal','shell','dark')): SW[n]=(i*300+8,3060,280,600)
def at(rect,u,v): x,y,w,h=rect; return np.stack([(x+3+np.clip(u,0,1)*(w-6))/K,1-(y+3+np.clip(v,0,1)*(h-6))/K],-1)
# ------------------------------------------------------------------ the painting
class Cloth:
    S=2
    def __init__(s,w,h):
        s.w,s.h=w,h; S=s.S; s.a=Image.new('RGB',(w*S,h*S),(250,246,246)); s.m=Image.new('L',s.a.size,0); s.g=Image.new('L',s.a.size,240); s.e=Image.new('RGB',s.a.size,(44,40,42))
    def ground(s,arr): s.a=Image.fromarray(np.clip(arr,0,255).astype(np.uint8)).resize(s.a.size,Image.BICUBIC)
    def poly(s,P,c,metal=0,gloss=235,glow=None):
        P=[tuple(q) for q in np.asarray(P)*s.S]; ImageDraw.Draw(s.a).polygon(P,fill=c); ImageDraw.Draw(s.m).polygon(P,fill=metal); ImageDraw.Draw(s.g).polygon(P,fill=gloss); ImageDraw.Draw(s.e).polygon(P,fill=glow or tuple(int(v*.05) for v in c))
    def stamp(s,spr,c,r,ang,squash=1.):
        S=s.S; n=max(8,int(r*2*S)); q=spr.resize((n,max(6,int(n*squash))),Image.LANCZOS).rotate(ang,expand=True,resample=Image.BICUBIC); al=q.split()[3]; at_=(int(c[0]*S-q.width/2),int(c[1]*S-q.height/2)); rgb=q.convert('RGB')
        s.a.paste(rgb,at_,al); s.m.paste(0,(at_[0],at_[1],at_[0]+q.width,at_[1]+q.height),al); s.g.paste(205,(at_[0],at_[1],at_[0]+q.width,at_[1]+q.height),al); s.e.paste(Image.blend(Image.new('RGB',q.size),rgb,.30),at_,al)
    def out(s): f=lambda i:np.asarray(i.resize((s.w,s.h),Image.LANCZOS)).astype(np.uint8); return f(s.a),f(s.m),f(s.g),f(s.e)
def sprite(kind,rng,n=420):
    y,x=np.mgrid[-1:1:n*1j,-1:1:n*1j]; r=np.hypot(x,y); t=np.arctan2(y,x); col=np.zeros((n,n,3)); al=np.zeros((n,n))
    def ramp(v,ks,cs): return np.stack([np.interp(v,ks,[c[i] for c in cs]) for i in range(3)],-1)
    if kind=='petal':
        k=(y+1)/2; w=.62*np.sin(np.pi*np.clip(.06+k*.80,0,1)**1.05)**.75; tip=1-.16*np.exp(-(x/.16)**2); d=np.minimum((w-np.abs(x))/.62,(tip-k)*1.6); al=ss(0,.03,d); col=ramp(k,[0,.3,.7,1],[(232,96,146),(255,176,202),(255,222,232),(255,238,243)]); ed=ss(.09,.0,d)[...,None]; col=col*(1-ed*.55)+np.array([214,92,138])*ed*.55
    else:
        for i in range(5):
            a0=i*2*np.pi/5+rng.normal(0,.05); ca,sa=np.cos(a0),np.sin(a0); u=x*ca+y*sa; v=-x*sa+y*ca; L=.97*(1+rng.normal(0,.03)); k=u/L; w=.44*np.sin(np.pi*np.clip(.05+np.clip(k,0,1)*.82,0,1)**1.12)**.68; tip=1-.15*np.exp(-(v/.10)**2); d=np.where(k>0,np.minimum((w-np.abs(v)),(tip-k)*.9),-1); a=ss(0,.018,d)
            c=ramp(k,[0,.18,.45,.8,1],[(196,34,92),(232,84,138),(250,142,180),(255,184,208),(255,214,228)]); vein=.10*np.abs(np.cos(v*46))**8*(k<.8); c=c*(1-vein[...,None]); ed=ss(.055,0,d)[...,None]; c=c*(1-ed*.6)+np.array([188,48,104])*ed*.6; sh=ss(.0,.16,v+.30)[...,None]*.12+.88; col=col*(1-a[...,None])+c*sh*a[...,None]; al=np.maximum(al,a)
        im=Image.fromarray(np.dstack([col,al*255]).astype(np.uint8)); g=ImageDraw.Draw(im)
        for i in range(17):
            a0=i*2.39996; l=n*(.10+.10*rng.random()); c=n/2; e=(c+np.cos(a0)*l,c+np.sin(a0)*l); g.line([(c,c),e],fill=(176,40,84,255),width=3); g.ellipse([e[0]-6,e[1]-6,e[0]+6,e[1]+6],fill=(255,214,120,255))
        return im
    return Image.fromarray(np.dstack([col,al*255]).astype(np.uint8))
def branch(c,P,w0,rng,full,depth=0,tips=None,ok=lambda p:True):
    """A brushed bough: dark lacquer below, gold where the light falls, knotted, tapering; twigs and blossom follow it."""
    C,L=spline(np.c_[np.asarray(P,float),np.zeros(len(P))],max(30,int(np.linalg.norm(np.diff(np.asarray(P),axis=0),axis=1).sum()/6))); C=C[:,:2]; n=len(C); u=np.linspace(0,1,n); T=nrm(np.gradient(C,axis=0)); N=np.stack([-T[:,1],T[:,0]],-1); N*=np.where(N[:,1:]<0,1,-1)
    kn=np.interp(np.arange(n),np.arange(0,n+14,14),rng.normal(0,1,len(np.arange(0,n+14,14)))); C=C+N*(kn*w0*.20)[:,None]; w=w0*(1-u)**.62*(1+.16*np.abs(kn))+max(1.5,w0*.07); wob=1+.10*np.sin(u*n*.21)
    c.poly(np.r_[C+N*(w*wob)[:,None],(C-N*(w)[:,None])[::-1]],(112,44,62)); c.poly(np.r_[C+N*(w*wob*.94)[:,None],(C+N*(w*(.05+.22*np.sin(u*n*.33)))[:,None])[::-1]],(246,190,120),90,215,(92,62,34))
    pts=[C[int(n*.99)-1]]
    if depth<2:
        k=int((3.4 if depth==0 else 1.2)*(L/1100 if depth==0 else 1)*(1.3 if full else 1.))
        for i in range(max(k,2)):
            a=int(n*np.clip((i+.6+.5*rng.random())/(max(k,2)+.6),.06,.94)); sg=1 if (i+depth)%2 else -1; d=nrm(T[a]*(.9+.4*rng.random())+N[a]*sg*(.75+.4*rng.random())); l=(L*.20 if depth==0 else L*.42)*(.7+.6*rng.random()); q=[C[a],C[a]+d*l*.4+N[a]*sg*l*.08,C[a]+d*l*.75-N[a]*sg*l*.03,C[a]+d*l+T[a]*l*.20]
            if ok(q[2]) and ok(q[3]): pts+=branch(c,q,max(2.2,w[a]*.50),rng,full,depth+1,ok=ok)
    pts+=[C[int(n*v)] for v in (np.arange(.05,.97,.075 if full else .095) if depth==0 else ())]; pts+=[C[int(n*v)] for v in rng.uniform(.25,.95,int((3 if depth==0 else 1)*(1.5 if full else 1)))]; return pts
def dress(c,pts,rng,size,full,ok):
    F=[sprite('flower',rng) for _ in range(4)]; B=sprite('petal',rng); todo=[]
    for p in pts:
        if rng.random()<(.12 if full else .25): continue
        for _ in range(rng.integers(2,5) if full else rng.integers(1,4)):
            q=p+rng.normal(0,size*.62,2); todo.append((q,size*(.62+.62*rng.random())))
    for q,r in sorted(todo,key=lambda t:t[1]):
        if not ok(q): continue
        if rng.random()<.20: c.stamp(B,q,r*.42,rng.uniform(0,360)); continue
        c.stamp(F[rng.integers(4)],q,r,rng.uniform(0,360),rng.uniform(.66,1.))
    return B
def paint(s,full,shape):
    rng=np.random.default_rng(21); A3=np.zeros((K,K,3),np.uint8); M=np.zeros((K,K),np.uint8); G=np.full((K,K),230,np.uint8); E=np.zeros((K,K,3),np.uint8)
    def put(rect,c): x,y,w,h=rect; a,m,g,e=c.out(); A3[y:y+h,x:x+w]=a; M[y:y+h,x:x+w]=m; G[y:y+h,x:x+w]=g; E[y:y+h,x:x+w]=e
    # deck
    x0,y0,W,H=R_DECK; c=Cloth(W,H); X=lambda z,x:((np.asarray(z,float)-ZA)/(ZB-ZA)*W,(np.asarray(x,float)+XW)/(2*XW)*H); yy,xx=np.mgrid[0:H//8,0:W//8]; z=ZA+xx/(W/8)*(ZB-ZA); q=yy/(H/8)*2-1; sh=ss(-1.6,-3.9*shape['k'],z)[...,None]*.75+.10*np.abs(q[...,None])
    c.ground(np.array([253,249,248])*(1-sh)+np.array([255,196,214])*sh); k=shape['k']; P=lambda L:np.stack(X([a*k for a,_ in L],[b for _,b in L]),-1)
    ok=lambda p:True
    pts=branch(c,P([(-3.45,-.62),(-2.75,-.50),(-2.05,-.02),(-1.45,.52),(-.55,.80),(.45,.78),(1.35,.50),(2.15,.20),(2.95,.03),(3.6,.0)]),21 if full else 18,rng,full,ok=ok)
    pts+=branch(c,P([(-2.55,-.42),(-1.85,-.66),(-1.05,-.84),(-.15,-.90),(.65,-.76),(1.25,-.55)]),13,rng,full,1,ok=ok)
    if full: pts+=branch(c,P([(-2.9,-.55),(-3.0,-.05),(-3.05,.50),(-3.35,.80)]),12,rng,full,1,ok=ok)
    B=dress(c,pts,rng,84 if full else 76,full,ok)
    for i in range(46 if full else 30): z=rng.uniform(-3.4,3.4)*k; c.stamp(B,np.stack(X(z,rng.uniform(-1.05,1.05))),rng.uniform(13,24),rng.uniform(0,360),rng.uniform(.5,1))
    put(R_DECK,c)
    # sides: the bough comes over the stern and runs low along the hull, its petals falling toward the water
    x0,y0,W,H=R_SIDE; c=Cloth(W,H); yy,xx=np.mgrid[0:H//8,0:W//8]; v=(yy/(H/8))[...,None]; f1=ss(.22,.62,v); f2=ss(.55,.95,v); g=np.array([253,249,248])*(1-f1)+np.array([255,214,226])*f1; c.ground(g*(1-f2)+np.array([246,140,178])*f2)
    for a,b,t in ((.075,.088,0),(.112,.117,0)): c.poly([(0,H*a),(W,H*a),(W,H*b),(0,H*b)],(248,196,130),90,215,(100,68,38))
    pts=branch(c,[(W*.95,H*.30),(W*.86,H*.36),(W*.77,H*.30),(W*.67,H*.36),(W*.57,H*.30),(W*.47,H*.30)],15,rng,full,ok=ok); B=dress(c,pts,rng,70 if full else 62,full,ok)
    for i in range(60 if full else 40): c.stamp(B,(rng.uniform(.06,.97)*W,H*(.2+.45*rng.random()**1.2)),rng.uniform(11,22),rng.uniform(0,360),rng.uniform(.5,1))
    put(R_SIDE,c)
    # the pool in the cockpit: a raft of fallen petals on lit water
    x0,y0,W,H=R_POOL; c=Cloth(W,H); yy,xx=np.mgrid[0:H//8,0:W//8]; d=np.hypot((xx/(W/8)-.5)*2,(yy/(H/8)-.5)*2)[...,None]; c.ground(np.array([255,150,186])*(1-ss(0,1.,d))+np.array([150,26,82])*ss(0,1.,d)); c.e=c.a.point(lambda v:int(v*.34))
    F=sprite('flower',rng)
    for i in range(420): c.stamp(B,(rng.uniform(0,W),rng.uniform(0,H)),rng.uniform(17,32),rng.uniform(0,360),rng.uniform(.6,1))
    for i in range(26): c.stamp(F,(rng.uniform(0,W),rng.uniform(0,H)),rng.uniform(36,58),rng.uniform(0,360),rng.uniform(.8,1))
    put(R_POOL,c)
    def sw(n,cs,metal=0,gloss=235,glow=.05): x,y,w,h=SW[n]; t=np.linspace(0,1,h)[:,None,None]*np.ones((1,w,1)); r=np.stack([np.interp(t[...,0],np.linspace(0,1,len(cs)),[q[i] for q in cs]) for i in range(3)],-1); A3[y:y+h,x:x+w]=r; M[y:y+h,x:x+w]=metal; G[y:y+h,x:x+w]=gloss; E[y:y+h,x:x+w]=r*glow
    sw('gold',[(255,208,146),(246,180,118)],90,222,.42); sw('white',[(253,249,248)]*2); sw('blush',[(255,214,226),(255,186,206)]); sw('wood',[(150,54,84),(96,26,52)],0,240,.06); sw('glow',[(255,196,216),(255,110,162)],0,120,.40); sw('petal',[(236,100,150),(255,190,210),(255,238,243)],0,190,.13); sw('shell',[(255,244,246),(255,220,230),(255,184,206),(240,124,166)],0,238,.14); sw('dark',[(80,22,44)]*2,0,240,.05)
    Image.fromarray(A3).save(f'out/{s}_albedo.png',compress_level=1); Image.fromarray(np.dstack([M,M*0,M*0,G])).save(f'out/{s}_metal.png',compress_level=1); Image.fromarray(E).save(f'out/{s}_emit.png',compress_level=1)
# ------------------------------------------------------------------ the boat
BEAM=1.16
def outline(k,sx,n):
    P=[(0,4.35),(.075,3.80),(.27,2.95),(.62,1.85),(.98,.65),(1.21,-.65),(1.24,-1.85),(1.06,-2.75),(.80,-3.30),(.52,-3.52),(.27,-3.36),(.10,-3.00),(0,-2.62)]; C,_=spline([(x*sx,z*k,0) for x,z in P],n); C[:,0]=np.maximum(C[:,0],0); C[0,0]=C[-1,0]=0; return C[:,:2]
def rail(z,k,bow,st,y0=.88): t=np.clip(z/(4.35*k),0,1.2); u=np.clip(-z/(3.52*k),0,1.2); return y0+bow*t**2.7+st*u**3.2
def surf(V):
    N=np.cross(np.gradient(V,axis=0),np.gradient(V,axis=1)); return nrm(N)
def shell(m,O,yf,k,rect,depth=1.,low=0.,z0=.0,nv=30):
    n=len(O); v=np.linspace(0,1,nv)[None]; x,z=O[:,:1],O[:,1:]; y=yf(z); z2=z0+(z-z0)*np.where(z>0,.66,.74); yk=low+.42*np.clip(z2/(2.9*k),0,1)**3*1.6+.30*np.clip(-z2/(2.7*k),0,1)**2.4
    p=[(x,y,z),(x*1.045,y-.40*(y-yk),z*.985+.015*z0),(x*.74,yk+.10*(y-yk),z2*.45+z*.55),(x*0,yk,z2)]; b=[(1-v)**3,3*v*(1-v)**2,3*v**2*(1-v),v**3]; V=np.stack([sum(b[i]*p[i][j] for i in range(4)) for j in range(3)],-1)
    N=surf(V); o=V-np.array([0,.7,-.2]); N*=np.sign((N*o).sum(-1).mean()); N[:,-1]=A(0,-1,0); L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(O,axis=0),axis=1))]; L/=L[-1]
    U=at(rect,L[:,None]*np.ones((1,nv)),v*np.ones((n,1))); return V,N,U
def add2(m,V,N,U,mirror=True):
    g=grid(*V.shape[:2]); m.add(V.reshape(-1,3),g,U.reshape(-1,2),N.reshape(-1,3))
    if mirror: m.add((V*A(-1,1,1)).reshape(-1,3),g,U.reshape(-1,2),(N*A(-1,1,1)).reshape(-1,3))
def wire(m,C,r,sw,sides=8,t=.3,close=False):
    T=nrm(np.gradient(C,axis=0)); up=np.broadcast_to(A(0,1,0),T.shape); B1=nrm(np.cross(T,up)); D=np.cross(B1,T); a=np.linspace(0,2*np.pi,sides+1)[None]; n=D[:,None]*np.cos(a)[...,None]+B1[:,None]*np.sin(a)[...,None]; r=np.broadcast_to(np.asarray(r,float).reshape(-1,1),(len(C),sides+1)); V=C[:,None]+n*r[...,None]; m.add(V.reshape(-1,3),grid(len(C),sides+1),at(SW[sw],np.full(V.shape[:2],.5),np.full(V.shape[:2],t)).reshape(-1,2),n.reshape(-1,3))
def deckmap(x,z): x0,y0,W,H=R_DECK; return at(R_DECK,(z-ZA)/(ZB-ZA),(x+XW)/(2*XW))
def build(full):
    rng=np.random.default_rng(5); m=Mesh(); tl=Mesh(); k=1.12 if full else 1.; bow,st=(2.75,1.75) if full else (2.05,.95); n=220; O=outline(k,BEAM,n); yf=lambda z:rail(z,k,bow,st)
    V,N,U=shell(m,O,yf,k,R_SIDE); add2(m,V,N,U)
    # deck: from the edge in to the cockpit, gently crowned, drawn to a spine at the prow
    j=O[:,1].argmin(); iw=O[:j,0].argmax(); zz=O[:iw+1,1][::-1]; xx=O[:iw+1,0][::-1]; bz=lambda z:np.where(z<zz[0],xx[0],np.interp(z,zz,xx))
    ck,_=spline([(0,1.30*k,0),(.19,.95*k,0),(.38,.32*k,0),(.45,-.42*k,0),(.35,-1.02*k,0),(.15,-1.28*k,0),(0,-1.26*k,0)],n); ck=ck[:,:2]; ck[:,0]=np.maximum(ck[:,0],0); ck[0,0]=ck[-1,0]=0
    def dy(x,z): q=np.clip(np.abs(x)/np.maximum(bz(z),.02),0,1); r=ss(1.0,3.2,z/k); c=(1-q**2)*(1-r)+(1-q)**1.15*r; return yf(z)+(.19-.05*r)*c*(1-.85*ss(-2.2*k,-3.3*k,z))
    r=np.linspace(0,1,26)[None]; r=r**.9; x=O[:,:1]*(1-r)+ck[:,:1]*r; z=O[:,1:]*(1-r)+ck[:,1:]*r; y=dy(x,z); y[:,0]=yf(O[:,1]); V=np.stack([x,y,z],-1); N=surf(V); N*=np.sign(N[...,1:2]+1e-9); N[0]=N[1]; N[-1]=N[-2]
    for sg in (1,-1): m.add((V*A(sg,1,1)).reshape(-1,3),grid(n,26),deckmap(x*sg,z).reshape(-1,2),(N*A(sg,1,1)).reshape(-1,3))
    # rose-gold: one fine line where deck meets hull, one round the cockpit
    E=np.stack([O[:,0],yf(O[:,1])+.004,O[:,1]],-1)
    loop=np.vstack([E,(E*A(-1,1,1))[::-1][1:]]); wire(m,loop,.030,'gold'); Cc=np.stack([ck[:,0],dy(ck[:,0],ck[:,1]),ck[:,1]],-1); lp=np.vstack([Cc,(Cc*A(-1,1,1))[::-1][1:]]); wire(m,lp+A(0,.012,0),.045,'white'); wire(m,lp*A(.93,1,.975)+A(0,.022,0),.018,'gold')
    # cockpit wall, and the pool of petals
    w=np.linspace(0,1,8)[None]; fl=.60 if full else .58; V=np.stack([ck[:,:1]*(1-.10*w),Cc[:,1:2]*(1-w)+(yf(0*ck[:,:1])-.17)*w,ck[:,1:]*(1-.05*w)],-1); N=surf(V); N*=np.sign((N*(A(0,.9,0)-V)).sum(-1).mean()); add2(m,V,N,at(SW['wood'],np.full(V.shape[:2],.5),w*np.ones((n,1))))
    e=np.linspace(0,1,12)[None]; x=ck[:,:1]*.90*(1-e); zc=0.; z=ck[:,1:]*.95; V=np.stack([x,np.full_like(x,float(yf(np.array(0.)))-.17)+.02*np.sin(z*5+x*7),z*np.ones_like(e)],-1)
    for sg in (1,-1): m.add((V*A(sg,1,1)).reshape(-1,3),grid(n,12),at(R_POOL,(V[...,2]+1.4*k)/(2.9*k),(x*sg+.48)/.96).reshape(-1,2),np.broadcast_to(A(0,1,0),V.shape).reshape(-1,3))
    def petal(c,d,nn,L,cup=.25):
        d=nrm(d); nn=nrm(nn-d*(nn@d)); s=np.cross(nn,d); y=np.linspace(0,1,8)[:,None]; q=np.linspace(-1,1,7)[None]; wd=.44*L*np.sin(np.pi*np.clip(.06+y*.8,0,1)**1.05)**.75; ln=y*(1-.16*np.exp(-q*q/.07)*y**5); V=c+d*(ln*L)[...,None]+s*(q*wd)[...,None]+nn*(L*cup*(.5*y**2+.4*q**2*y))[...,None]; N=surf(V); N*=np.sign((N*nn).sum(-1).mean()); U=at(SW['petal'],np.full(V.shape[:2],.5),y*np.ones_like(q))
        tl.add(V.reshape(-1,3),grid(8,7),U.reshape(-1,2),N.reshape(-1,3)); tl.add((V-N*.006).reshape(-1,3),grid(8,7),U.reshape(-1,2),-N.reshape(-1,3))
    for i in range(46): t=rng.integers(8,n-8); f=rng.uniform(-.8,.8); petal(A(ck[t,0]*f,float(yf(np.array(0.)))-.135,ck[t,1]*.9),A(rng.normal(),.1,rng.normal()),A(rng.normal(0,.2),1,rng.normal(0,.2)),rng.uniform(.10,.16))
    if full:                                                                       # a second petal opens beneath the first, with light in the gap between them
        for i,(sx,sz,dr,ls,off) in enumerate(((1.17,.955,.30,1.35,-.02),(1.33,.86,.52,.95,-.06))):
            O2=outline(k*sz,sx*BEAM,n); O2=O2+A(0,-.16*(i+1)); y2=lambda z,dr=dr,ls=ls,sz=sz:rail(z,k*sz,bow*(.70-.24*i),ls,.88-dr); V,N,U=shell(m,O2,y2,k*sz,R_SIDE,low=-.03*(i+1)); add2(m,V,N,U)
            I=np.stack([O2[:,:1]*(1-.30*w),y2(O2[:,1:])*(1-w)+(y2(O2[:,1:])-.16)*w+0*w,O2[:,1:]*(1-.10*w)],-1); N=surf(I); N*=np.sign((N*A(0,1,0)).sum(-1).mean()); add2(m,I,N,at(SW['glow'],np.full(I.shape[:2],.5),w*np.ones((n,1)))); E2=np.stack([O2[:,0],y2(O2[:,1]),O2[:,1]],-1); wire(m,np.vstack([E2,(E2*A(-1,1,1))[::-1][1:]]),.024,'gold')
    for i in range(26 if full else 16): petal(A(rng.normal(0,.8),rng.uniform(.5,2.),-3.7*k-2.2*rng.random()),rng.normal(size=3),A(0,1,-.4)+rng.normal(0,.5,3),.17+.07*rng.random())
    for g in (m,tl): g.V=[q-A(0,.30,0) for q in g.V]
    return m.get(),tl.get(),dict(k=k)
def go(s):
    t=time.time(); full=s[-1]=='3'; *p,shape=build(full); V=np.vstack([q[0] for q in p]); assert not np.isnan(V).any(); print(s,'tris',[len(q[3]) for q in p],V.min(0).round(2),V.max(0).round(2),flush=True)
    for i,(V,N,U,F) in enumerate(p):
        with open(f'out/{s}_{i}.bin','wb') as f: np.array([len(V),len(F)],'<i4').tofile(f); np.hstack([V,N,U]).astype('<f4').tofile(f); F.astype('<i4').tofile(f)
    open(f'out/{s}.txt','w').write('0.0 0.9 -0.6'); paint(s,full,shape); print(s,round(time.time()-t,1),'s',flush=True)
if __name__=='__main__':
    ps=[mp.get_context('fork').Process(target=go,args=(s,)) for s in ('lacquer2','lacquer3')]; [p.start() for p in ps]; [p.join() for p in ps]; sys.exit(any(p.exitcode for p in ps))
