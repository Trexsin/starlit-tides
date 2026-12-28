"""Sakura Drift, Form II and III: a white fox spirit gliding low on the water. II three tails, III nine that turn into cherry blossom."""
import sys,time,multiprocessing as mp
from heads import *
import body as B
SINK=.78; HC=A(0,2.66,2.62); HR=rotx(7); HS=1.58
FUR=dict(a=['#c096b0','#eedbe6','#fffafa','#ffffff'],b=['#8e1450','#e0407e','#ff84ae','#ffc0d6'],smooth=.30,glow=(.22,1.4))
PALF=dict(scale=FUR,skin=FUR,mane=FUR,membrane=FUR,horn=dict(a=['#a83a68','#f08cae','#ffc4d6','#fff0f4'],smooth=.3,glow=(.1,1)),trim=dict(a=['#7a0c3c','#c8185c','#ee4686','#ff9abc'],smooth=.55,glow=(.12,1)),
 fin=dict(a=['#d03a78','#f688ac','#ffc6d8','#fff4f6'],b=['#f088ac','#ffbcd0','#ffe2ea','#ffffff'],smooth=.35,glow=(.28,1.2)),eye=dict(a=['#1c0414','#7a0c3c','#ff4c8c','#ffd0e0'],smooth=.9,glow=(1.3,2.2)),
 mouth=dict(a=['#1c0a16','#3a1426','#6a2a44'],smooth=.8),claw=dict(a=['#ff9ac0','#ffd8e6','#ffffff'],smooth=.95,glow=(1.5,1.)),belly=FUR,spare=FUR)
def onto(sd,P,off):
    q=np.array(P,float); s=np.sign(q[...,:1]+1e-9)
    for _ in range(5): q=q-sd.grad(q)*sd(q)[...,None]
    n=sd.grad(q); return q+n*off,n
def stroke(m,sd,P,w,band='trim',t=(.45,.7),off=.007,n=26,prof=None,cols=5):
    """A brush stroke laid on the fur: tapered both ends, crisp edged."""
    C,_=spline(P,n); C,N=onto(sd,C,off); T=nrm(np.gradient(C,axis=0)); S=np.cross(T,N); u=np.linspace(0,1,n); r=w*(prof(u) if prof else np.sin(np.pi*np.clip(u,.0,1)**.7)**.75); x=np.linspace(-1,1,cols)
    V=C[:,None]+S[:,None]*(r[:,None]*x[None])[...,None]; V,N=onto(sd,V,off+.004*(1-x[None,:,None]**2)); m.add(V.reshape(-1,3),grid(n,cols),uv((t[0]+(t[1]-t[0])*u[:,None]*np.ones((1,cols))).ravel(),band),N.reshape(-1,3))
def petal(m,c,d,n,L,f=0.,t0=.25,cup=.28,W=.42):
    d=nrm(d); n=nrm(n-d*(n@d)); s=np.cross(n,d); y=np.linspace(0,1,6)[:,None]; x=np.linspace(-1,1,5)[None]; w=W*L*np.sin(np.pi*np.clip(y,0.03,1)**.62*.86)**.8; ln=y*(1-.17*(1-np.abs(x))**2*y**4-.10*x**4*y**3)
    V=c+d*(ln*L)[...,None]+s*(x*w)[...,None]+n*(L*cup*(y**2*.55+x**2*.35*y))[...,None]; m.add(V.reshape(-1,3),grid(6,5),uv((t0+(.95-t0)*y*np.ones((1,5))).ravel(),'fin',f),nrm(np.cross(np.gradient(V,axis=0),np.gradient(V,axis=1))).reshape(-1,3)*(1 if (np.cross(V[3,2]-V[2,2],V[2,3]-V[2,2])@n)>0 else -1))
def flower(m,c,n,r,roll,f=0.):
    n=nrm(n); a=nrm(np.cross(n,A(.3,.9,.2))); b=np.cross(n,a)
    for i in range(5): q=roll+i*1.2566; petal(m,c+n*r*.04,a*np.cos(q)+b*np.sin(q),n,r,f)
    cone(m,c,c+n*r*.22,r*.11,'trim',.5,.9,sides=5,n=4)
def soft(m,k,P,o,mix=.78):                          # light a lock as part of the mass it lies on, not as a blade
    for i in range(k,len(m.N)): m.N[i]=nrm(m.N[i]*(1-mix)+(o(m.V[i]) if callable(o) else o)*mix)
def ear(x,b,tip,w,rng,full):
    b=A(*b);tip=A(*tip); up=nrm(tip-b); L=np.linalg.norm(tip-b); fw=nrm(A(.42,.0,1)-up*(A(.42,0,1)@up)); sd=np.cross(up,fw); v=np.linspace(0,1,16)[:,None]; u=np.linspace(-1,1,13)[None]; W=w*np.clip(1-v**1.7,0,1)**.8*(1+.18*np.sin(np.pi*v)); mid=b+up*(v*L)[...,None]-fw*(.05*np.sin(np.pi*v))[...,None]
    out=mid+sd*(u*W)[...,None]-fw*((1-u**2)*W*.62)[...,None]; inn=mid+sd*(u*W*.93)[...,None]-fw*((1-u**2)*W*.38)[...,None]+fw*.004
    tn=.62+.30*v+.0*u; x.add(out.reshape(-1,3),grid(16,13),uv(tn.ravel(),'skin',(ss(.72,.98,v)*np.ones_like(u)).ravel()),nrm(sd*u[...,None]*np.ones((16,1,1))-fw*(1.05-u**2)[...,None]*np.ones((16,1,1))).reshape(-1,3))
    x.add(inn.reshape(-1,3),grid(16,13),uv((.25+.55*v+.15*u**2).ravel(),'horn'),nrm(fw*np.ones((16,13,1))-sd*(u*.6)[...,None]*np.ones((16,1,1))).reshape(-1,3))
    for i in range(5):
        g=(i-2)/2; o=b+up*.03+sd*g*w*.62; h=L*(.50-.18*abs(g))*(.85+.3*rng.random()); lock(x,[o,o+up*h*.5+fw*.05-sd*g*.02,o+up*h+fw*.02-sd*g*.09],.052,'mane',10,fw,.4,0.,.6,.98)
def head(full,rng):
    m=Mesh(); s=SDF(); s.ell((0,.12,-.02),(.40,.33,.42)).ell((.25,-.05,.10),(.25,.22,.28),.14).cap((0,.05,.28),(0,-.050,.74),.225,.098,.16,(1,.92,1)).cap((0,-.13,.15),(0,-.145,.58),.14,.060,.07)
    s.ell((.16,.20,.31),(.10,.055,.13),.09).cap((.0,.17,.38),(0,.045,.72),.06,.045,.10)
    s.ell((.05,-.010,.80),(.055,.05,.04),.04)
    V,F=s.mesh((-.62,-.48,-.62),(.62,.62,1.12),.026); N=s.grad(V); ao=s.ao(V,N,(.02,.05,.1)); f=.30*ss(.0,.42,np.abs(V[:,0]))*ss(.25,-.2,V[:,1])*ss(.55,.1,np.abs(V[:,2]-.25)); m.add(V,F,uv(.84-.55*ao+.10*N[:,1],'skin',f),N)
    # nose and the line of the mouth
    e=np.linspace(0,np.pi,12)[:,None];a=np.linspace(0,2*np.pi,17)[None]; d=np.stack([np.sin(e)*np.cos(a),np.sin(e)*np.sin(a),np.cos(e)*np.ones_like(a)],-1); m.add((A(0,.010,.838)+d*A(.066,.050,.042)).reshape(-1,3),grid(12,17),uv(np.clip(.35+.4*d[...,1],0,1).ravel(),'mouth'),nrm(d/A(.066,.05,.042)).reshape(-1,3))
    def side(x):
        # the eye: a long almond, slanted, lined in rose, with a flick at its outer corner
        i,o=A(.115,.045,.46),A(.335,.165,.26); md=(i+o)/2
        alm=lambda u:np.sin(np.pi*u**.85)**.8
        stroke(x,s,[i+A(-.02,-.028,.02),md+A(.0,.012,.02),o+A(.03,.035,-.02),o+A(.13,.12,-.15)],.080,'trim',(.30,.62),.006,34,lambda u:np.where(u<.55,np.sin(np.pi*np.clip(u/1.02,0,1)**.8)**.7,np.clip((1-u)/.45,0,1)**.75*.86))
        stroke(x,s,[i,md+A(0,.004,.02),o],.060,'eye',(.02,.04),.012,28,alm)
        stroke(x,s,[i+(o-i)*.18,md+A(0,.006,.02),i+(o-i)*.86],.049,'eye',(.62,.80),.018,22,alm)
        stroke(x,s,[md+A(.004,.052,.01),md+A(.004,.0,.03),md+A(.0,-.046,.02)],.017,'eye',(.02,.02),.025,14)
        stroke(x,s,[md+A(.022,.030,.01),md+A(.034,.012,.01)],.016,'claw',(.98,.98),.030,8)
        for k in range(3 if full else 2): z=.36-.085*k; y=-.075-.062*k; stroke(x,s,[(.215,y,z),(.30,y+.012,z-.12),(.40,y+.055,z-.26)],.020,off=.008)
        stroke(x,s,[(.012,-.115,.79),(.08,-.120,.66),(.16,-.075,.50)],.0085,'mouth',(.3,.5),.006,16)
        ear(x,(.235,.32,-.03),(.43,1.10 if full else 1.02,-.20),.205,rng,full)
        # cheek ruff
        for k in range(13 if full else 10):
            a=k/(12 if full else 9); o=A(.30+.05*np.sin(a*3),.10-.36*a,.06-.10*a); q=nrm(A(.62-.35*a,-.10-.65*a,-.85+.10*a)); h=(.50 if full else .40)*(.75+.5*rng.random())*(1.1-.4*abs(a-.4)); w=A(.10,.03,0)*rng.normal()
            lock(x,[o,o+q*h*.45+A(.05,.02,0),o+q*h*.8+w,o+q*h*1.05+A(.05,.05,-.04)],.070,'mane',12,A(1,.3,.2),.42,.10+.25*rng.random()*a,.45,.98)
    both(m,side)
    # the brow mark: a cherry petal and two flames
    stroke(m,s,[(0,.30,.34),(0,.36,.27),(0,.42,.16)],.050,prof=lambda u:np.sin(np.pi*np.clip(u*.92+.02,0,1)**.8)**.8)
    both(m,lambda x:stroke(x,s,[(.050,.29,.33),(.085,.36,.25),(.075,.43,.10)],.026))
    if full: both(m,lambda x:stroke(x,s,[(.115,.29,.29),(.165,.35,.20),(.165,.41,.05)],.020))
    p,n,r=poisson(V,F,N,lambda P:np.where((P[:,2]>.22)|(P[:,1]<-.2),0,.040),rng,3500); d=nrm(A(0,-.15,-1)+p*A(.9,.0,0)+A(0,-1.1,0)*ss(-.05,-.40,p[:,2])[:,None]+rng.normal(0,.12,p.shape)); k0=len(m.N); scale_plates(m,p-d*r[:,None]*.8,n,d,r*1.5,r*4.2,.78+rng.normal(0,.06,len(p))-.3*s.ao(p,n),np.zeros(len(p)),'mane',.10,.06,s)
    for k in range(9): a=(k-4)/4; o=A(.16*a,.40-.06*a*a,-.02-.03*(k%2)); h=.36*(.8+.5*rng.random()); lock(m,[o,o+A(.10*a,.13,-.16)*h/.36,o+A(.16*a,.12,-.38)*h/.36],.05,'mane',10,A(0,1,.3),.4,0,.6,1.)
    return m
def flow(p):                                        # which way the fur lies
    d=np.zeros_like(p); d[:,2]=-1; d[:,1]=-.28*np.sign(p[:,1]-0)*ss(1.9,1.1,p[:,1])-.55*ss(2.1,2.9,p[:,1])*0; k=ss(1.5,2.3,p[:,2])*ss(1.4,1.9,p[:,1]); d=d*(1-k[:,None])+A(0,-.85,-.55)*k[:,None]; return d
def tail(m,root,ang,L,W,rng,full,lean,phase,pink):
    """One brush of a tail: a plump flame that narrows at its root, swells and curls to a point."""
    sa,ca=np.sin(ang),np.cos(ang); out=A(sa,ca*np.cos(lean),-ca*np.sin(lean)-.34*abs(sa)); out=nrm(out); back=A(0,.05,-1.); side=nrm(np.cross(out,A(0,.55,-1.))); cv=.16*(1 if ang>0 else -1 if ang<0 else phase)
    P=[root,root+back*.12*L+out*.12*L,root+back*.17*L+out*.38*L-side*cv*.40*L,root+back*.16*L+out*.68*L-side*cv*.25*L,root+back*.20*L+out*.92*L+side*cv*.45*L,root+back*.33*L+out*1.02*L+side*cv*1.25*L]
    n=40; C,_=spline(P,n); T,D,Bn=frames(C,A(0,1,.4)); u=np.linspace(0,1,n); prof=lambda u:W*(.24+.76*ss(0,.52,u))*np.clip(1-((u-.55)/.47).clip(0,1)**2.2,0,1)**.62+.004
    R=prof(u); tint=lambda u:np.clip(ss(.50,.92,u)*pink,0,1); a=np.linspace(0,2*np.pi,25)[None]; fl=1+.05*np.cos(a*8+u[:,None]*3); V=C[:,None]+(D[:,None]*np.cos(a)[...,None]+Bn[:,None]*np.sin(a)[...,None])*(R[:,None]*.90*fl)[...,None]
    m.add(V.reshape(-1,3),grid(n,25),uv((.50+.18*np.cos(a*8+u[:,None]*3)).ravel(),'mane',(tint(u)[:,None]*np.ones_like(a)).ravel()))
    rows=13 if full else 15
    for i in range(rows):                           # layered locks, each row over the last
        s=.05+.83*i/(rows-1); j=s*(n-1); k=int(j); c,t,d,b,r=C[k],T[k],D[k],Bn[k],R[k]; cnt=11 if full else 14; h=L*(.16+.08*np.sin(np.pi*s))
        for q in range(cnt):
            g=(q+.5*(i%2)+.25*rng.normal())/cnt*2*np.pi; o=d*np.cos(g)+b*np.sin(g); k1=min(n-1,k+int(h/L*n*.55)); k2=min(n-1,k+int(h/L*n*1.05)); hh=.8+.45*rng.random(); f=float(tint(np.array(s+.10*rng.random())))
            lock(m,[c+o*r*.80,C[k1]+o*R[k1]*1.02,C[k2]+o*R[k2]*1.01+t*.03*L*hh,C[k2]+t*.10*L*hh+o*(R[k2]*1.0+.06*W)+np.cross(t,o)*rng.normal()*.10*W],W*.24,'mane',9,np.cross(t,o),.34,f,.60+.14*rng.random(),.96); soft(m,len(m.N)-1,0,nrm(o+t*.15),.80)
    for g in (-.5,0,.5): lock(m,[C[-9],C[-5]+Bn[-5]*g*W*.2,C[-1]+T[-1]*.05*L,C[-1]+T[-1]*.16*L+Bn[-1]*g*W*.5],W*.30,'mane',12,D[-5],.45,min(1,pink),.5,.95)
    # blossom: flowers open where the fur turns pink, and petals leave the tip
    cnt=(15 if full else 6)
    for i in range(cnt):
        s=(.52 if full else .66)+(.40 if full else .26)*(i+rng.random())/cnt; k=int(s*(n-1)); g=i*2.4+rng.random(); o=D[k]*np.cos(g)+Bn[k]*np.sin(g); flower(m,C[k]+o*(R[k]*1.0+.02),o+T[k]*.25,W*(.44+.20*rng.random())*(1.15-.35*(s-.5)/.4),rng.random()*6,rng.random()*.9)
    for i in range(9 if full else 4):
        q=.10+.62*(i+rng.random())/(9 if full else 4); p=C[-1]+T[-1]*L*(q*.36)+back*L*q*.55+rng.normal(0,.07+.13*q,3)*L*.5; petal(m,p,nrm(rng.normal(size=3)),nrm(A(0,1,-.4)+rng.normal(0,.5,3)),W*(.44-.14*q),rng.random(),.35)
def build(full):
    rng=np.random.default_rng(5); m=Mesh(); tl=Mesh(); s=SDF()
    s.ell((0,1.22,1.20),(.66,.72,.92)).cap((0,1.24,.90),(0,1.20,-.45),.62,.56,.30,(1,1.05,1)).ell((0,1.24,-.80),(.64,.66,.76),.30).cap((0,1.55,1.55),(0,2.50,2.45),.50,.33,.30)
    s.cap((.40,1.25,1.45),(.56,.92,2.05),.34,.19,.18).cap((.56,.92,2.05),(.50,.90,2.95),.185,.125,.10).ell((.49,.88,3.22),(.165,.125,.27),.09)
    s.cap((.40,1.22,-.80),(.62,1.0,-.45),.50,.32,.26).cap((.62,1.0,-.45),(.62,.92,-1.50),.28,.15,.16).cap((.62,.92,-1.50),(.56,.90,-2.15),.14,.11,.08).ell((.55,.89,-2.35),(.145,.11,.26),.07)
    for dx in(-.075,0,.075): s.ell((.49+dx,.875,3.42-.25*abs(dx)),(.048,.085,.12),.03)
    V,F=s.mesh((-1.3,.2,-3.6),(1.3,3.1,3.8),.052); N=s.grad(V); ao=s.ao(V,N); f=.55*ss(3.0,3.4,V[:,2])*ss(1.3,1.0,V[:,1])+.55*ss(-1.9,-2.4,V[:,2])
    m.add(V,F,uv(.78-.50*ao+.10*N[:,1],'skin',f),N)
    rad=lambda P:np.where((np.abs(P[:,0])<.0)|(P[:,2]>2.75)|(P[:,2]<-1.9)|(P[:,1]<.72),0,.072+.03*ss(1.9,1.2,P[:,2]))
    p,n,r=poisson(V,F,N,rad,rng,9000); d=nrm(flow(p)+rng.normal(0,.10,p.shape)); scale_plates(m,p-d*r[:,None]*.8,n,d,r*1.35,r*3.8,.76+rng.normal(0,.07,len(p))-.35*s.ao(p,n),np.clip(rng.normal(.04,.05,len(p)),0,1),'mane',.055,.06,s)
    # neck and chest ruff, laid in rings from the jaw down
    rows=9 if full else 7
    for i in range(rows):
        a=i/(rows-1); c=A(0,2.52,2.42)*(1-a)+A(0,1.42,1.42)*a; ax=nrm(A(0,-1.0,-.95)); e1=A(1,0,0); e2=nrm(np.cross(ax,e1)); r=.33+.25*a; cnt=13+2*i
        for q in range(cnt):
            g=(q+.5*(i%2))/cnt*2*np.pi+.06*rng.normal(); o=e1*np.cos(g)+e2*np.sin(g); front=ss(-.2,.9,o@nrm(A(0,-.5,1))); h=(.44+.20*front+(.10 if full else 0))*(1-.45*front*ss(.55,1.,a))*(.8+.4*rng.random()); q0=c+o*r*.86; dn=nrm(ax*1.+A(0,-.75,.55)*front*.9); lock(m,[q0,q0+dn*h*.42+o*.10,q0+dn*h*.80+o*.10,q0+dn*h*1.12+o*.20],.098,'mane',11,np.cross(ax,o),.36,.04+.08*rng.random(),.62+.1*rng.random(),1.); soft(m,len(m.N)-1,0,o,.70)
    def side(x):
        for k in range(8 if full else 5):           # feathering behind the elbow and the haunch
            a=k/7; o=A(.62,.98+.05*a,2.0-.55*a); h=.50*(.8+.4*rng.random()); lock(x,[o,o+A(.10,.02,-.45)*h,o+A(.12,.06,-1.0)*h,o+A(.24,.18,-1.35)*h],.075,'mane',11,A(1,.4,0),.4,.15+.4*rng.random(),.55,1.)
            o=A(.78-.05*a,1.20-.26*a,-.80-.25*a); h=.62*(.8+.4*rng.random()); lock(x,[o,o+A(.10,.02,-.45)*h,o+A(.08,.04,-1.0)*h,o+A(.20,.20,-1.35)*h],.085,'mane',11,A(1,.4,0),.4,.15+.4*rng.random(),.55,1.)
        # rose brush marks: a curl on the shoulder and one on the haunch, stripes on the paws
        def curl(c,r,turn,w,sg=1): c=A(*c); return [c+A(.0,np.sin(t)*r*(1-t/turn*.72),sg*np.cos(t)*r*(1-t/turn*.72)) for t in np.linspace(0,turn,9)]
        stroke(x,s,curl((.80,1.42,1.18),.34,5.2,0),.050,off=.050,n=44); stroke(x,s,curl((.86,1.36,-.82),.36,5.2,0),.054,off=.050,n=44)
        if full:
            for z,l in((.62,.42),(.30,.36),(.02,.30)): stroke(x,s,[(.42,1.62,z+.18),(.58,1.44,z),(.60,1.44-l,z-.16)],.036,off=.048)
        for z in(2.62,2.42) if full else (2.62,): stroke(x,s,[(.36,1.02,z),(.50,1.06,z+.05),(.68,.94,z)],.030,off=.020)
    both(m,side)
    if full: both(m,lambda x:[stroke(x,s,[(.10,1.78,z+.10),(.20,1.76,z-.12),(.16,1.74,z-.34)],.034,off=.05) for z in(.95,.55,.15,-.25,-.65)])
    # a rose cord round the neck and the spirit pearl it carries
    c=A(0,2.17,2.10); ax=nrm(A(0,-1.,-.95)); e2=nrm(np.cross(ax,A(1,0,0))); rr=.53
    for w in range(2): tube(m,[c+(A(1,0,0)*np.cos(g)+e2*np.sin(g))*(rr+.028*np.cos(g*22+w*np.pi))+ax*.028*np.sin(g*22+w*np.pi) for g in np.linspace(0,2*np.pi,100)],lambda u:.036+0*u,'trim',lambda u,a:.55+.2*np.cos(a),n=170,sides=6)
    fr=e2 if e2[2]>0 else -e2; pc=c+fr*(rr+.17)+A(0,-.06,.02); e=np.linspace(0,np.pi,18)[:,None];a=np.linspace(0,2*np.pi,25)[None]; dd=np.stack([np.sin(e)*np.cos(a),np.cos(e)*np.ones_like(a),np.sin(e)*np.sin(a)],-1); R=.20 if full else .155; m.add((pc+dd*R).reshape(-1,3),grid(18,25),uv((.55+.4*dd[...,1]).ravel(),'claw'),dd.reshape(-1,3))
    for i in range(5): g=i*1.2566; petal(m,pc-fr*R*.6,A(1,0,0)*np.cos(g)+np.cross(fr,A(1,0,0))*np.sin(g),fr,R*1.55,.2,.3,.5)
    h=head(full,rng); m.merge(h,(HR,HC,HS))
    root=A(0,1.46,-1.36)
    if full:
        for i in range(9): k=i-4; a=np.radians(k*22.5); tail(tl,root+A(.06*k,-.012*k*k,-.02*abs(k)),a,(3.55 if i%2==0 else 3.0)-.03*k*k,.42,rng,True,.30+.30*(i%2),(-1)**(i//2),1.)
    else:
        for k in(-1,0,1): tail(tl,root+A(.10*k,-.03*abs(k),0),np.radians(46*k),3.1-.15*abs(k),.60,rng,False,.50,1,.62)
    for g in (m,tl): g.V=[v-A(0,SINK,0) for v in g.V]
    return m.get(),tl.get(),pc-A(0,SINK,0)
def go(s):
    t=time.time(); heads_pal=B.PAL; B.PAL[s]=PALF; *p,pearl=build(s=='fox3'); V=np.vstack([q[0] for q in p]); print(s,'tris',[len(q[3]) for q in p],V.min(0).round(2),V.max(0).round(2),'nan',np.isnan(V).sum(),round(time.time()-t,1),flush=True); B.export(s,p,pearl)
    if '-f' not in sys.argv:
        im=Image.new('RGB',(2500,1240)); 
        for (x,y,W,H),(e,tg,fv) in zip([(0,0,900,620),(900,0,800,620),(1700,0,800,620),(0,620,900,620),(900,620,1600,620)],[((-7,3.2,10),(0,1.2,-.3),40),((3.,7.5,-12),(0,1.2,-1.),40),((-13,2.2,-.2),(0,1.2,-.6),42),((-2.4,2.6,6.2),(0,1.9,2.6),32),((0,12,-9),(0,.8,-1),44)]): im.paste(look(p,PALF,e,tg,W,H,fv,2600000),(x,y))
        im.save(f'p_{s}.png')
    print(s,round(time.time()-t,1),flush=True)
if __name__=='__main__':
    ps=[mp.get_context('fork').Process(target=go,args=(s,)) for s in ([a for a in sys.argv[1:] if a[0]!='-'] or ['fox2','fox3'])]; [p.start() for p in ps]; [p.join() for p in ps]
