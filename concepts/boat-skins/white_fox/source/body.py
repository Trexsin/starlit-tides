from heads import *
WL=.17; SINK=.30
def body(style,rng=None):
    rng=rng or np.random.default_rng(7); T=dict(tyrant=0,emperor=1,leviathan=2)[style]; m=Mesh(); wing=Mesh()
    # the pose of the skin the player likes: neck reared, chest up, wings spread, the tail swimming behind and lifted at its end. x y z radius
    HP=A(0,3.62,2.62); pitch=(13,10,12)[T]; HS=(1.42,1.42,1.40)[T]
    P=[(0,3.80,2.48,.47),(0,3.52,1.98,.50),(0,2.86,1.70,.52),(0,2.12,1.80,.58),(0,1.42,1.84,.67),(0,.95,1.42,.76),(0,.74,.72,.78),(.05,.62,-.05,.70),(.24,.56,-.85,.62),(.50,.62,-1.65,.55),(.38,.72,-2.40,.48),(-.12,.62,-3.05,.41),(-.55,.52,-3.70,.34),(-.42,.72,-4.35,.27),(.05,1.20,-4.72,.20),(.28,1.80,-4.90,.13),(.22,2.32,-5.16,.06)]
    if T==0: P=[(x,y,z,r*(1.0+.10*(3<i<9))) for i,(x,y,z,r) in enumerate(P)]
    if T==1: P=[(x,y,z,r*.93) for x,y,z,r in P]
    if T==2: P=[(x,y,z,r*.90) for x,y,z,r in P]
    n=300; C,L=spline(P,n); R=C[:,3]; C=C[:,:3]; Tn,D,B=frames(C,A(0,1,.3)); S=np.linspace(0,L,n)
    at=lambda s:[np.stack([np.interp(s,S,X[:,k]) for k in range(3)],-1) for X in(C,Tn,D,B)]+[np.interp(s,S,R)]
    # under-skin
    a=np.linspace(0,2*np.pi,25)[None]; V=C[:,None]+(D[:,None]*np.cos(a)[...,None]+B[:,None]*np.sin(a)[...,None]*.92)*(R*.97)[:,None,None]
    m.add(V[::3].reshape(-1,3),grid(100,25),uv(np.full(100*25,.12),'skin'))
    # scales, ring by ring, each ring half a scale round from the last
    pP=[];pN=[];pD=[];pW=[];pt=[];pf=[]; s=.05; k=0; bel=(.62,.66,.60)[T]
    while s<L-.12:
        c,t,d,b,r=at(np.array([s])); c,t,d,b,r=c[0],nrm(t[0]),nrm(d[0]),nrm(b[0]),r[0]; half=np.pi-bel; cnt=(15,17,19)[T] if r>.16 else 9; w=2*half*r/cnt
        an=(np.arange(cnt+(k%2))-(cnt-1+(k%2))/2)/cnt*2*half; nn=d*np.cos(an)[:,None]+b*np.sin(an)[:,None]*1.0; pos=c+(d*np.cos(an)[:,None]+b*np.sin(an)[:,None]*.92)*r*.97
        u=s/L; q=np.abs(an)/half; pP.append(pos-t*w*.55);pN.append(nn);pD.append(np.broadcast_to(t,pos.shape));pW.append(np.full(len(an),w*1.16)); 
        pt.append(.50+.16*np.sin(q*2.6)+.07*np.cos(an*2)*0+rng.normal(0,.055,len(an))+.10*u); pf.append(np.clip(.05+.75*q**1.5+.25*u,0,1)); s+=w*.80; k+=1
    pP,pN,pD=map(np.vstack,(pP,pN,pD)); pW,pt,pf=map(np.concatenate,(pW,pt,pf)); scale_plates(m,pP,pN,pD,pW,pW*1.62,pt,pf,'scale',.15,.12)
    # belly plates
    s=.1
    while s<L*.93:
        r=at(np.array([s]))[4][0]; st=max(.055,r*.36); e=np.array([0,.25,.8,1.12]); c,t,d,b,rr=at(np.minimum(s+st*e,L)); g=np.linspace(-1,1,9)*(bel+.16); lift=np.array([-.01,.03,.055,.02])*r/.6
        V=c[:,None]-(d[:,None]*np.cos(g)[None,:,None]-b[:,None]*np.sin(g)[None,:,None]*.92)*((rr*.985)[:,None]+lift[:,None]*(1-.6*(g/g[-1])**2)[None])[...,None]
        tn=np.array([.22,.48,.80,.95])[:,None]-.18*(np.abs(g)/g[-1])[None]**2; NN=-(d[:,None]*np.cos(g)[None,:,None]-b[:,None]*np.sin(g)[None,:,None]); NN=NN+t[:,None]*np.array([-.3,-.15,.15,.6])[:,None,None]
        m.add(V.reshape(-1,3),grid(4,9),uv(tn.ravel(),'belly'),nrm(NN).reshape(-1,3)); s+=st
    crest(m,at,L,T,rng); legs(m,at,L,T,rng); tail(m,C,Tn,D,B,T,rng); wings(wing,at,L,T,rng)
    h=head(style); m.merge(h,(rotx(pitch),HP,HS)); 
    for g in (m,wing): g.V=[v-A(0,SINK,0) for v in g.V]     # ride deeper: the belly stays wet in the troughs
    return m,wing,HP+rotx(pitch)@A(0,-.10,1.35)*HS-A(0,SINK,0)

def crest(m,at,L,T,rng):
    if T==0:                                   # a saw of horn blades, tallest over the shoulders
        s=.45
        while s<L*.95:
            c,t,d,b,r=[x[0] for x in at(np.array([s]))]; h=r*(.95+.45*np.exp(-((s/L-.16)/.16)**2)); o=c+d*r*.9; W=max(.05,r*.30)
            cone(m,o,o+d*h*1.05+t*h*.95,W*.55,'horn',.12,.95,d*h*.16,8,8)
            for g in(-1,1): q=c+(d*np.cos(.55)+g*b*np.sin(.55))*r*.95; cone(m,q,q+(d*.55+g*b*.42)*h*.55+t*h*.6,W*.30,'horn',.15,.9,A(0,0,0),6,5) if r>.22 else None
            s+=max(.13,r*.62)
    if T==1:                                   # a flowing flame mane from crown to tail
        s=.12
        while s<L*.97:
            c,t,d,b,r=[x[0] for x in at(np.array([s]))]; u=s/L; big=.62*np.exp(-(u/.22)**2)+.50; h=r*big*1.45
            for g in ((-.40,-.20,0,.20,.40) if u<.24 else (-.3,0,.3) if u<.40 else (0,)):
                k=.75+.5*rng.random(); g=g+.12*rng.normal(); o=c+(d*np.cos(g)+b*np.sin(g))*r*.88; q=d*np.cos(g*1.6)+b*np.sin(g*1.6); sw=b*.16*rng.normal()
                lock(m,[o,o+(q*.24+t*.38)*h*k,o+(q*.40+t*.88+sw)*h*k,o+(q*.52+t*1.32+sw*2)*h*k,o+(q*.92+t*1.74+sw)*h*k] if u<.40 else [o,o+(q*.50+t*.20)*h*k,o+(q*.72+t*.72+sw)*h*k,o+(q*.80+t*1.20+sw*2)*h*k,o+(q*1.15+t*1.60+sw)*h*k],max(.035,r*.27),'mane',10,np.cross(t,q),.42,rng.random())
            s+=max(.10,r*.40)
    if T==2:                                   # a sail fin on fine coral rays, all the way down the back
        n=62; s=np.linspace(.35,L*.90,n); c,t,d,b,r=at(s); u=s/L; h=(r*(1.05+.95*np.exp(-((u-.14)/.12)**2)+.55*np.exp(-((u-.62)/.14)**2)))*(ss(0,.05,u)*.6+.4); base=c+d*r[:,None]*.86; tip=base+d*h[:,None]+t*h[:,None]*.62; e=np.linspace(0,1,7)[None,:,None]
        ray=(np.arange(n)%3==0); hh=np.where(ray,1.,.80)[:,None,None]; V=base[:,None]+(tip-base)[:,None]*e*hh+t[:,None]*(.12*h)[:,None,None]*np.sin(np.pi*e)*-1
        m.add(V.reshape(-1,3),grid(n,7),uv((.15+.75*e[...,0]*np.ones((n,1))).ravel(),'fin',(e[...,0]*np.ones((n,1))).ravel()))
        for i in np.where(ray)[0]: tube(m,[V[i,0],V[i,3],V[i,6]+(tip-base)[i]*.05],lambda q:.028*r[i]/.5*(1-q)**.6+.004,'horn',lambda q,a:.3+.6*q,n=8,sides=6)

def legs(m,at,L,T,rng):
    def one(x):
        sd=SDF(); sh=A(.52,.95,1.62); el=A(1.12,.74,1.02); wr=A(1.24,.68,1.92); pa=A(1.26,.62,2.22)
        sd.cap(sh,el,.34,.20,.1).cap(el,wr,.20,.13,.10).ell(el+A(.03,.02,-.06),(.17,.17,.20),.1).ell(pa,(.17,.10,.20),.10)
        tips=[]
        for dx,l in((-.20,.34),(-.02,.42),(.17,.36)): k=pa+A(dx*.8,.06,.20); e=pa+A(dx*1.35,-.02,.20+l*.62); sd.cap(pa+A(dx*.4,.0,.05),k,.085,.075,.05).cap(k,e,.075,.062,.03); tips.append((e,A(dx*.4,-.24,l*.55)))
        sd.cap(pa+A(-.10,.0,-.05),pa+A(-.30,-.04,-.02),.07,.055,.04); tips.append((pa+A(-.30,-.04,-.02),A(-.16,-.20,.10)))
        V,F=sd.mesh((.1,.0,.5),(1.75,1.45,2.95),.055); 
        g=sd.grad(V); ao=sd.ao(V,g); x.add(V,F,uv(.58-.5*ao,'skin',0.),g)
        p,n,r=poisson(V,F,g,lambda P:np.where((P[:,0]<.45),0,.062+.045*ss(1.9,1.0,P[:,2])*1.),rng,3500); d=np.where(p[:,2:]<1.05,A(.5,-.35,-.6),A(0,-.05,1.))
        scale_plates(x,p-nrm(d)*r[:,None]*.6,n,d,r*1.75,r*2.,.54+rng.normal(0,.05,len(p)),np.full(len(p),.35),'scale',.12,.10,sd)
        for e,d in tips: cone(x,e,e+d*1.15,.060,'claw',.35,1.,A(0,.07,.05),8,8)
        if T==0: cone(x,el+A(.05,.05,-.12),el+A(.22,.22,-.72),.085,'horn',.2,.95,A(0,.02,-.02),8,7)
        if T==1: [lock(x,[el+A(.05,.05-.05*i,-.1),el+A(.18,.12-.08*i,-.38),el+A(.24,.02-.1*i,-.68),el+A(.36,.16-.1*i,-1.0)],.085,'mane',12,A(0,1,0),.4,.3*i) for i in range(3)]
        if T==2: fan(x,el+A(.05,.05,-.08),[(.35,.75,-.7),(.6,.35,-1.),(.6,-.1,-1.)],[.55,.72,.6],'fin',.22,spine=.022)
    x=Mesh(); one(x); m.merge(x); m.merge(x,mirror=True)

def tail(m,C,Tn,D,B,T,rng):
    e=C[-1]; t=nrm(Tn[-1]); d=D[-1]; b=B[-1]
    if T==0: [cone(m,C[-14]+g*b*.05,C[-14]+g*b*.62+t*.55+d*.05,.075,'horn',.15,.95,t*-.04,8,8) for g in(-1,1)]; [cone(m,C[-26]+g*b*.08,C[-26]+g*b*.50+t*.42,.065,'horn',.15,.95,t*-.04,8,8) for g in(-1,1)]; cone(m,C[-6],e+t*.62,.07,'horn',.2,1.)
    if T==1:
        for i in range(17):                      # a brush of broad flame locks, longest in the middle
            g=(i-8)/8; k=(.85+.4*rng.random())*(1.10-.50*abs(g)); o=C[-16+(i%3)*4]; side=nrm(t+b*g*1.1+d*.25*rng.normal()); lock(m,[o,o+side*.30*k,o+side*.70*k+b*g*.12+d*.06,o+side*1.10*k-b*g*.10,o+side*1.50*k+b*g*.16+d*.10],.135,'mane',12,np.cross(side,d),.40,rng.random())
    if T==2:
        fan(m,C[-10],[t*(.45+.55*(1-abs(g)))+b*g for g in np.linspace(-1,1,9)],[1.35,1.45,1.25,1.0,.85,1.0,1.25,1.45,1.35],'fin',.20,spine=.032,cup=.06)

def wings(w,at,L,T,rng):
    x=Mesh()
    sh=A(.42,1.30,.95); el=A(1.28,2.35,.25); wr=A(2.25,3.18,.72)
    if T==0: tips=[A(4.10,3.55,-.55),A(4.02,2.42,-1.45),A(3.25,1.55,-2.05),A(2.15,1.10,-2.15)]; back=A(.50,1.05,-.95); sc=(.30,.30,.26,.22)
    if T==1: tips=[A(4.05,3.85,-.45),A(4.15,2.85,-1.30),A(3.60,1.95,-1.95),A(2.70,1.35,-2.25),A(1.65,1.05,-2.05)]; back=A(.48,1.0,-.85); sc=(.20,.20,.20,.18,.18)
    if T==2: tips=[A(4.05,3.95,-.65),A(4.30,3.05,-1.15),A(4.05,2.20,-1.70),A(3.35,1.55,-2.10),A(2.45,1.15,-2.20),A(1.50,.98,-1.95)]; back=A(.46,.98,-.80); sc=(.15,)*6
    # arm: scaled muscle, then the long fingers
    arm=[sh,(sh+el)/2+A(.02,.16,-.05),el,(el+wr)/2+A(-.02,.10,.12),wr]; AC=tube(x,arm,lambda u:.21*(1-u)**.8+.095,'skin',lambda u,a:.36+.16*np.cos(a),n=22,sides=12)
    CT,_=spline(arm,60); Ta,Da,Ba=frames(CT,A(0,1,.2)); pp=[];nn=[];dd=[];ww=[]
    for i,s in enumerate(np.linspace(0,.97,26)):
        c=CT[int(s*59)];t,d,b=(q[int(s*59)] for q in(Ta,Da,Ba)); r=.21*(1-s)**.8+.095; a=(np.arange(9)+.5*(i%2))/9*2*np.pi; o=d*np.cos(a)[:,None]+b*np.sin(a)[:,None]; pp.append(c+o*r);nn.append(o);dd.append(np.broadcast_to(t,o.shape));ww.append(np.full(9,2*np.pi*r/9*1.15))
    pp,nn,dd=map(np.vstack,(pp,nn,dd));ww=np.concatenate(ww); scale_plates(x,pp,nn,dd,ww,ww*1.6,.56+rng.normal(0,.05,len(pp)),np.full(len(pp),.25),'scale',.12,.1)
    def ray(p,bow): return spline([p[0],(p[0]+p[1])/2+A(.0,bow,.10),p[1]],24)[0]
    rays=[ray((wr,t),.30-.03*i) for i,t in enumerate(tips)]
    for i,r in enumerate(rays): tube(x,r[::4].tolist()+[r[-1]],lambda u:.062*(1-u)**.65+.010,'horn' if T else 'skin',lambda u,a:.34+.5*u,n=20,sides=8)
    cone(x,wr+A(0,.02,.02),wr+A(.16,.42,.42),.085,'claw',.3,1.,A(0,.05,.1),8,8)
    for i,r in enumerate(rays): cone(x,r[-2],r[-1]+nrm(r[-1]-r[-4])*.20,.020,'claw',.5,1.,A(0,0,0),6,4)
    # the inner edge runs elbow -> back; membrane panels between neighbours
    nt=22; ns=13; inner=spline([el,(el+back)/2+A(.12,-.12,-.25),back],24)[0]
    edges=rays+[np.vstack([spline([wr,el],8)[0][:-1],spline([el,(el+back)/2+A(.18,.0,-.35),back+A(.05,0,0)],17)[0]])]
    up=A(0,1,.25)
    for k,(a,b) in enumerate(zip(edges[:-1],edges[1:])):
        t=np.linspace(0,1,nt); pa=np.stack([np.interp(t*(len(a)-1),np.arange(len(a)),a[:,q]) for q in range(3)],1); pb=np.stack([np.interp(t*(len(b)-1),np.arange(len(b)),b[:,q]) for q in range(3)],1)
        s=np.linspace(0,1,ns)[:,None,None]; V=pa[None]*(1-s)+pb[None]*s; cut=1-sc[min(k,len(sc)-1)]*np.sin(np.pi*s)**.75; root=wr; tt=t[None,:,None]*cut
        ti=tt[...,0]*(nt-1); i0=np.clip(ti.astype(int),0,nt-2); fr=(ti-i0)[...,None]; q=np.arange(ns)[:,None]; V=V[q,i0]*(1-fr)+V[q,i0+1]*fr
        V=V+up*(.16*np.sin(np.pi*s)*np.sin(np.pi*np.clip(tt,0,1)**.8)); e=(np.minimum(s,1-s)*2)[...,0]; T1=tt[...,0]
        vein=.10*np.exp(-((np.abs(np.sin((s[...,0]*3+.25*T1**2)*np.pi)))/.22)**2)*np.exp(-((T1-.55)/.35)**2)
        rim=.22*ss(.90,1.,t[None]*np.ones((ns,1))); tone=.16+.60*T1**1.15+rim+vein-.12*(1-ss(0,.25,e))*(1-T1); f=np.clip(-.05+1.10*T1+.12*np.sin(s[...,0]*6+k),0,1)
        x.add(V.reshape(-1,3),grid(ns,nt),uv(tone.ravel(),'membrane',f.ravel()))
    w.merge(x); w.merge(x,mirror=True)

def export(s,p,mouth):
    """Raw binaries for Unity. Thin webs get a second face, because the game's material shades one side only."""
    for i,(V,N,U,F) in enumerate(p):
        b=((1-U[:,1])*NB).astype(int); thin=np.isin(b[F[:,0]],[BANDS.index('membrane'),BANDS.index('fin')]); G=F[thin]; ids,inv=np.unique(G,return_inverse=True); g=inv.reshape(-1,3)[:,[0,2,1]]+len(V)
        V=np.vstack([V,V[ids]-N[ids]*.004]);N=np.vstack([N,-N[ids]]);U=np.vstack([U,U[ids]]);F=np.vstack([F,g])
        with open(f'out/{s}_{i}.bin','wb') as f: np.array([len(V),len(F)],'<i4').tofile(f); np.hstack([V,N,U]).astype('<f4').tofile(f); F.astype('<i4').tofile(f)
    al,me,em=atlas(PAL[s])
    Image.fromarray((al*255).astype(np.uint8)).save(f'out/{s}_albedo.png'); Image.fromarray((me*255).astype(np.uint8)).save(f'out/{s}_metal.png')
    Image.fromarray((np.clip(em/2.5,0,1)*255).astype(np.uint8)).save(f'out/{s}_emit.png'); open(f'out/{s}.txt','w').write(' '.join(f'{x:.4f}' for x in mouth))

if __name__=='__main__':
    import sys,time,multiprocessing as mp
    def go(s):
        t=time.time(); fast='-f' in sys.argv; m,w,mouth=body(s); p=[m.get(),w.get()]; V=np.vstack([q[0] for q in p]); print(s,'tris',[len(q[3]) for q in p],V.min(0).round(2),V.max(0).round(2),'nan',np.isnan(V).sum(),flush=True)
        v=[((-7.5,3.6,10.5),(0,1.9,-.6),900,760,40),((3.0,8.5,-12.5),(0,1.7,-.6),900,760,38),((0,17,-1.5),(0,1.,-.9),700,760,36)]
        if fast: export(s,p,mouth); print(s,round(time.time()-t,1)); return
        im=Image.new('RGB',(2500,760)); x=0
        for e,tg,W,H,fv in v: a=look(p,PAL[s],e,tg,W,H,fv,3200000); im.paste(a,(x,0)); x+=W
        im.save(f'body_{s}.png')
        export(s,p,mouth)
        np.save(f'{s}_mouth.npy',mouth); print(s,round(time.time()-t,1))
    ps=[mp.get_context('fork').Process(target=go,args=(s,)) for s in ([a for a in sys.argv[1:] if a[0]!='-'] or ['tyrant','emperor','leviathan'])]; [p.start() for p in ps]; [p.join() for p in ps]
