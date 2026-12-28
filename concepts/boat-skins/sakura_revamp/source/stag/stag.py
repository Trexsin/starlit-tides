"""Sakura Drift, Form II and III: a royal barge whose bow is a white stag. The two cherry branches of the base boat have become its antlers."""
import sys,time,copy,multiprocessing as mp
from fox import *
SINK=.74; HC=A(0,3.62,2.44); HR=rotx(17); HS=1.36
PALS=copy.deepcopy(PALF)
PALS['skin']=PALS['scale']=dict(a=['#a88aa6','#e6d4e2','#fffafa','#ffffff'],b=['#a03468','#ee86ac','#ffd0de','#fff0f4'],smooth=.62,glow=(.20,1.4))
PALS['membrane']=dict(a=['#d8608e','#ffaac6','#ffe2ea','#ffffff'],b=['#f088ac','#ffc8d8','#fff0f4','#ffffff'],smooth=.5,glow=(.62,1.1)); PALS['horn']=dict(a=['#3a1826','#7c3a4c','#c07a80','#ffd8d0'],smooth=.45,glow=(.12,1.5)); PALS['spare']=dict(a=['#8a3c3c','#e09a7c','#ffdcc0','#fff6ea'],metal=.45,smooth=.72,glow=(.22,1.4))
CZ,RX,RY,RZ,CY=-.95,1.42,1.16,2.85,1.38
rimy=lambda z:1.42+1.05*np.clip(-(z-CZ)/RZ,0,1)**2.4+.35*np.clip((z-.4)/1.6,0,1)**2
def rimx(z): y=rimy(z); return RX*np.sqrt(np.clip(1-((y-CY-.42*np.clip(-(z-CZ)/RZ,0,1)**2*2)/RY)**2*0-((z-CZ)/RZ)**2,0,1))
class Hull(SDF):
    """An SDF with one more shape under it: a deep, high-sterned hull, hollow."""
    def __call__(s,P):
        q=np.array(P,float); x,y,z=np.abs(q[...,0]),q[...,1],q[...,2]; t=(z-CZ)/RZ; rise=1.05*np.clip(-t,0,1.2)**2.4; yy=y-CY-rise*.95
        def shell(rx,ry,rz,dy): k=np.sqrt((x/rx)**2+((yy-dy)/ry)**2+((z-CZ)/rz)**2+1e-9); return (k-1)*min(rx,ry)*.92
        d=shell(RX,RY,RZ,.10); d=np.maximum(d,(y-rimy(z))*.9); inn=shell(RX-.13,RY-.42,RZ-.20,.22); inn=np.maximum(inn,-9); d=np.maximum(d,-inn)
        for o in s.ops:
            if o[0]=='e':
                _,c,r,k,rot,sub=o; p=np.stack([x,y,z],-1)-c; k0=np.linalg.norm(p/r,axis=-1);k1=np.maximum(np.linalg.norm(p/r**2,axis=-1),1e-6); e=k0*(k0-1)/k1
            else:
                _,a,b,r1,r2,k,sq,sub=o; p=np.stack([x,y,z],-1)-a; ba=b-a; h=np.clip((p@ba)/(ba@ba),0,1); e=np.linalg.norm(p-h[...,None]*ba,axis=-1)-(r1+(r2-r1)*h)
            h=np.maximum(k-np.abs(d-e),0)/k; d=np.minimum(d,e)-h*h*k*.25
        return d
def rail(z):                                        # the edge of the hull, where the sheer cuts it
    t=(z-CZ)/RZ; y=rimy(z); yy=y-CY-1.05*np.clip(-t,0,1.2)**2.4*.95-.10; return np.stack([RX*np.sqrt(np.clip(1-(yy/RY)**2-t**2,0,1)),y,z],-1)
def bloom(m,c,n,r,roll,f):                          # a small flower, light enough to use by the hundred
    n=nrm(n); a=nrm(np.cross(n,A(.3,.9,.2))); b=np.cross(n,a)
    for i in range(5):
        q=roll+i*1.2566; d=a*np.cos(q)+b*np.sin(q); e=np.cross(n,d); V=np.stack([c+d*r*.06,c+d*r*.62-e*r*.44+n*r*.20,c+d*r*.60+n*r*.08,c+d*r*.62+e*r*.44+n*r*.20,c+d*r*1.0-e*r*.24+n*r*.34,c+d*r*.88+n*r*.24,c+d*r*1.0+e*r*.24+n*r*.34]); m.add(V,[[0,1,2],[0,2,3],[1,4,2],[2,4,5],[2,5,6],[2,6,3]],uv(A(.34,.80,.66,.80,.97,.92,.97),'fin',f),np.broadcast_to(nrm(n+.2*d),V.shape))
    cone(m,c+n*r*.05,c+n*r*.30,r*.13,'trim',.5,.9,sides=4,n=2)
def leaf_ear(x,b,tip,w,rng):
    ear(x,b,tip,w,rng,False)
def head(full,rng):
    m=Mesh(); s=SDF(); s.ell((0,.10,-.08),(.25,.27,.36)).cap((0,.07,.14),(0,-.075,.86),.205,.118,.14,(1,1,1)).ell((0,-.085,.93),(.125,.105,.10),.07).cap((0,-.10,.05),(0,-.16,.72),.13,.065,.08).ell((.15,.12,.20),(.09,.07,.14),.08)
    V,F=s.mesh((-.5,-.45,-.55),(.5,.5,1.12),.026); N=s.grad(V); ao=s.ao(V,N,(.02,.05,.1)); m.add(V,F,uv(.84-.5*ao+.1*N[:,1],'skin',.35*ss(.60,1.0,V[:,2])),N)
    p,n,r=poisson(V,F,N,lambda P:np.where(P[:,2]>.35,0,.036),rng,3000); d=nrm(A(0,-.2,-1)+p*A(.8,0,0)+rng.normal(0,.10,p.shape)); scale_plates(m,p-d*r[:,None]*.8,n,d,r*1.5,r*4.,.80+rng.normal(0,.05,len(p))-.3*s.ao(p,n),np.zeros(len(p)),'mane',.08,.05,s)
    e=np.linspace(0,np.pi,12)[:,None];a=np.linspace(0,2*np.pi,17)[None]; d=np.stack([np.sin(e)*np.cos(a),np.sin(e)*np.sin(a),np.cos(e)*np.ones_like(a)],-1); m.add((A(0,-.045,.985)+d*A(.085,.052,.050)).reshape(-1,3),grid(12,17),uv(np.clip(.35+.4*d[...,1],0,1).ravel(),'mouth'),nrm(d/A(.085,.052,.05)).reshape(-1,3))
    alm=lambda u:np.sin(np.pi*u**.9)**.7
    def side(x):
        i,o=A(.17,.055,.36),A(.255,.135,.12); md=(i+o)/2+A(.02,.012,0)
        stroke(x,s,[i+A(-.01,-.02,.05),md,o+A(0,.02,-.03),o+A(.02,.05,-.16)],.026,'fin',(.45,.70),.006,34,lambda u:np.where(u<.6,np.sin(np.pi*np.clip(u/1.1,0,1)**.8)**.6,np.clip((1-u)/.4,0,1)**.8*.9)); stroke(x,s,[i,md,o],.050,'eye',(.02,.04),.012,28,alm); stroke(x,s,[i+(o-i)*.16,md,i+(o-i)*.86],.040,'eye',(.42,.62),.018,22,alm)
        stroke(x,s,[md+A(0,.020,.012),md+A(0,.012,-.02)],.018,'claw',(.98,.98),.026,8); stroke(x,s,[(.03,-.155,.99),(.10,-.145,.88),(.135,-.115,.70)],.008,'mouth',(.3,.5),.006,16); stroke(x,s,[(.055,-.02,1.015),(.075,-.01,1.0),(.09,-.02,.975)],.012,'eye',(.02,.02),.012,8)
        ear(x,(.20,.20,-.20),(.74,.42,-.44),.135,rng,False)
    both(m,side)
    stroke(m,s,[(0,.30,.28),(0,.33,.16),(0,.37,.0)],.040,prof=lambda u:np.sin(np.pi*np.clip(u*.92+.02,0,1)**.8)**.8); both(m,lambda x:[stroke(x,s,[(.045,.285,.30),(.08,.33,.16),(.07,.36,.02)],.022),stroke(x,s,[(.03,.16,.60),(.035,.19,.45),(.03,.25,.34)],.013)])
    # the pearl on the brow, in a setting of petals
    e=np.linspace(0,np.pi,14)[:,None];a=np.linspace(0,2*np.pi,19)[None]; dd=np.stack([np.sin(e)*np.cos(a),np.cos(e)*np.ones_like(a),np.sin(e)*np.sin(a)],-1); c=A(0,.275,.36); m.add((c+dd*.050).reshape(-1,3),grid(14,19),uv((.6+.35*dd[...,1]).ravel(),'claw'),dd.reshape(-1,3))
    return m
def antlers(m,full,rng):
    """Two cherry boughs that sweep out, up and back until they almost meet over the boat, in flower."""
    main=[(.11,.16,.0),(.46,.52,-.02),(1.12,.82,-.18),(1.72,1.30,-.72),(1.90,1.82,-1.55),(1.52,2.20,-2.45),(.95,2.34,-3.15)] if full else [(.11,.16,.0),(.38,.50,-.04),(.88,.80,-.24),(1.26,1.22,-.70),(1.32,1.62,-1.30),(1.06,1.86,-1.85)]
    x=Mesh(); C,_=spline(main,80); r0=.092 if full else .078; R=lambda u:r0*(1-u)**.55+.010; tube(x,main,lambda u:R(u)*(1+.09*np.sin(u*47)+.05*np.sin(u*95)),'horn',lambda u,a:.30+.45*u+.16*np.cos(a),n=70,sides=11)
    T=[(.13,(.10,.55,1.0),.62),(.26,(.35,1.,.62),.95),(.40,(.75,.85,.35),1.05),(.54,(.75,.95,-.05),1.10),(.68,(.60,1.,-.25),1.0),(.81,(.25,1.,-.35),.85),(.36,(.95,.05,-.35),.70),(.60,(.95,.0,-.55),.80),(.74,(.70,-.10,-.75),.70)] if full else [(.16,(.10,.55,1.0),.48),(.34,(.35,1.,.55),.70),(.54,(.75,.9,.15),.78),(.74,(.55,1.,-.2),.70),(.50,(.95,.0,-.45),.50)]
    lines=[C]; 
    for u,d,l in T:
        b=C[int(u*79)]; d=nrm(A(*d)); l=l*(1.05 if full else 1.); sd=nrm(np.cross(d,A(.3,.2,1))); P=[b,b+d*l*.35+sd*.10*l+A(.08,-.04,0)*l,b+d*l*.72+A(.10,.06,-.10)*l,b+d*l+A(-.02,.26,-.32)*l]; rr=R(np.array(u))*.72; tube(x,P,lambda q:rr*(1-q)**.7+.007,'horn',lambda q,a:.35+.5*q+.12*np.cos(a),n=18,sides=8); L,_=spline(P,24); lines.append(L)
        for q in (.45,.72): c=L[int(q*23)]; e=nrm(d+rng.normal(0,.55,3)+A(0,.2,0)); w=[c,c+e*l*.18,c+e*l*.34+A(0,.04,0)]; tube(x,w,lambda q:.016*(1-q)+.005,'horn',lambda q,a:.5+.4*q,n=8,sides=6); lines.append(spline(w,12)[0])
    # blossom, thick toward the ends of the boughs, open wood near the brow
    for j,L in enumerate(lines):
        n=len(L); length=np.linalg.norm(np.diff(L,axis=0),axis=1).sum(); cnt=int(length*(52 if full else 40)*(1 if j else .75))
        for i in range(cnt):
            q=(i+rng.random())/cnt; q=.34+.66*q if j==0 else .22+.80*min(q,.97); k=min(n-1,int(q*(n-1))); o=nrm(rng.normal(size=3)+A(.25,.75,-.1)); f=rng.random(); puff=np.sin(q*9.5+j*1.7); thick=(.55+.75*max(0,puff))*(1.15-.75*q)*(1.25 if j==0 else 1.)
            if puff<-.45 and rng.random()<.72: continue
            bloom(x,L[k]+o*(.030+.24*rng.random()**.7*thick),o,.090+.060*rng.random(),rng.random()*6,.45+.55*f)
    if full:                                        # strands of buds fall from the outer boughs
        for L in lines[4:12]:
            for q in (.6,.95):
                b=L[int(q*(len(L)-1))]; h=.35+.45*rng.random(); tube(x,[b,b+A(.01,-h*.5,-.04),b+A(0,-h,-.14)],lambda u:.006+0*u,'horn',n=8,sides=4)
                for i in range(9): t=(i+.6)/9; bloom(x,b+A(.0,-h*t,-.14*t*t),nrm(rng.normal(size=3)),.075*(1.1-.5*t),rng.random()*6,.3+.6*rng.random())
    m.merge(x); m.merge(x,mirror=True)
def build(full):
    rng=np.random.default_rng(9); m=Mesh(); tl=Mesh(); s=Hull()
    s.ell((0,1.30,1.50),(.78,.90,.84),.50).cap((0,1.62,1.92),(0,2.76,2.34),.60,.37,.40).cap((0,2.76,2.34),(0,3.56,2.34),.37,.27,.18)
    s.cap((.40,1.34,1.95),(.50,1.46,2.72),.30,.155,.20).cap((.50,1.46,2.72),(.50,1.30,3.10),.150,.110,.06).cap((.50,1.30,3.10),(.47,.80,2.96),.100,.066,.05).cap((.47,.80,2.96),(.47,.60,3.10),.074,.078,.04)
    V,F=s.mesh((-1.6,.0,-4.5),(1.6,3.8,3.5),.058); N=s.grad(V); ao=s.ao(V,N,(.04,.10,.2)); inside=(N[:,1]>.35)&(V[:,2]<1.2)&(V[:,1]<rimy(V[:,2])-.10); f=.80*inside+.34*ss(.95,.30,V[:,1])*(~inside)+.55*ss(1.0,.8,V[:,1])*ss(2.7,2.9,V[:,2])
    m.add(V,F,uv(np.where(inside,.40-.16*ao+.05*np.sin(V[:,0]*30),.82-.42*ao+.10*N[:,1]),'skin',f),N)
    # the coat of the neck and chest dissolves into the smooth hull
    p,n,r=poisson(V,F,N,lambda P:np.where((P[:,2]<.75)|((P[:,1]<1.8)&(P[:,2]>2.75)),0,.075),rng,6000); d=nrm(A(0,-.75,-.75)+rng.normal(0,.10,p.shape)); scale_plates(m,p-d*r[:,None]*.8,n,d,r*1.35,r*3.8,.80+rng.normal(0,.06,len(p))-.35*s.ao(p,n),np.zeros(len(p)),'mane',.055,.05,s)
    rows=8 if full else 6
    for i in range(rows):                           # the mane: long on the chest and the nape
        a=i/(rows-1); c=A(0,3.22,2.36)*(1-a)+A(0,1.80,1.90)*a; ax=nrm(A(0,-1.,-.50)); e1=A(1,0,0); e2=nrm(np.cross(ax,e1)); r=.29+.31*a; cnt=13+2*i
        for q in range(cnt):
            g=(q+.5*(i%2))/cnt*2*np.pi+.06*rng.normal(); o=e1*np.cos(g)+e2*np.sin(g); h=(.52+(.16 if full else 0))*(.75+.5*rng.random())*(1+.25*abs(o[2])); q0=c+o*r*.86; dn=nrm(ax+A(0,-.1,-.25)); lock(m,[q0,q0+dn*h*.42+o*.09,q0+dn*h*.80+o*.08,q0+dn*h*1.15+o*.20],.092,'mane',11,np.cross(ax,o),.36,.04+.30*a*rng.random(),.62+.1*rng.random(),1.); soft(m,len(m.N)-1,0,o,.70)
    # hooves
    both(m,lambda x:tube(x,[(.47,.64,3.06),(.47,.50,3.20),(.47,.40,3.30)],lambda u:.085+.035*u,'spare',lambda u,a:.35+.45*u,n=8,sides=14))
    # a low rose-gold rail follows the sheer, and a cherry bough is inlaid along each side
    def side(x):
        z=np.linspace(-3.74,1.0,60); 
        def edge(z): y=rimy(z); P=np.stack([np.full_like(z,1.0)*np.sqrt(np.clip(1-((z-CZ)/RZ)**2,.0004,1))*1.06,y-.05,z],-1); return onto(s,P,.012)[0]
        tube(x,rail(z)-A(.05,.0,0),lambda u:.060+0*u,'spare',lambda u,a:.55+.3*np.cos(a),n=90,sides=9)
        Z=np.linspace(-3.4,.9,12); B0=[(1.5*np.sqrt(max(.05,1-((q-CZ)/RZ)**2)),rimy(q)-.42-.10*np.sin(q*2.1),q) for q in Z]; stroke(x,s,B0,.030,'horn',(.35,.75),.008,90,lambda u:.35+.65*(1-u)*np.ones_like(u)*(1+.2*np.sin(u*40)))
        for i in range(26 if full else 18):
            q=rng.uniform(-3.3,.85); P=A(1.5*np.sqrt(max(.05,1-((q-CZ)/RZ)**2)),rimy(q)-.42-.10*np.sin(q*2.1)+rng.normal(0,.13),q); c,nn=onto(s,P[None],.014); flower(x,c[0],nn[0],.10+.07*rng.random(),rng.random()*6,.0+.5*rng.random())
    both(m,side)
    h=head(full,rng); m.merge(h,(HR,HC,HS)); h=Mesh(); antlers(h,full,rng); m.merge(h,(rotx(2),HC,HS))
    # the mantle: rank on rank of great petals that rise from the stern and sweep back like the train of a robe
    ranks=[(11,3.05,.0,.75),(10,2.40,-.10,.40),(9,1.75,-.20,.10)] if full else [(7,2.10,.0,.60),(6,1.45,-.12,.15)]
    for ri,(cnt,L,dz,f) in enumerate(ranks):
        for i in range(cnt):
            a=(i-(cnt-1)/2)/((cnt-1)/2)*(1.50 if full else 1.25); sa,ca=np.sin(a),np.cos(a); b=A(.80*sa,2.10-.85*(1-ca),-3.50+.42*abs(sa)+dz); d=nrm(A(sa*1.15,ca*.92+.10,-.72-.25*abs(sa))); n0=nrm(A(sa*.35,.35,1.)); l=L*(1.05-.16*abs(a)); sd=nrm(np.cross(n0,d)); y=np.linspace(0,1,16)[:,None]; q=np.linspace(-1,1,13)[None]; w=.235*l*np.sin(np.pi*np.clip(.05+y*.86,0,1)**.85)**.75; ln=y*(1-.13*np.exp(-q*q/.05)*y**6-.12*np.abs(q)**4*y**4)
            n1=nrm(np.cross(d,sd)); n1=n1 if n1[2]>0 else -n1; V=b+d*(ln*l)[...,None]+sd*(q*w)[...,None]-n1*(l*(.16*y**2.2-.12*y))[...,None]+n1*(l*.10*q**2*y)[...,None]+A(0,1,0)*(.02*l*y**3)[...,None]
            nn=nrm(np.cross(np.gradient(V,axis=0),np.gradient(V,axis=1))); vein=.07*np.cos(q*22)*(1-y); tl.add(V.reshape(-1,3),grid(16,13),uv((.24+.70*y**.9+vein*1.6-.10*np.abs(q)**3).ravel(),'membrane',(np.clip(1-f+.3*y,0,1)*np.ones_like(q)).ravel()),nn.reshape(-1,3))
    for i in range(26 if full else 10): p=A(rng.normal(0,1.0),rng.uniform(1.4,3.6),-4.6-1.9*rng.random()); petal(tl,p,nrm(rng.normal(size=3)),nrm(A(0,1,-.4)+rng.normal(0,.5,3)),.17+.07*rng.random(),rng.random(),.35)
    for g in (m,tl): g.V=[v-A(0,SINK,0) for v in g.V]
    return m.get(),tl.get(),A(0,2.1-SINK,-.6)
def go(s):
    t=time.time(); B.PAL[s]=PALS; *p,pearl=build(s=='stag3'); V=np.vstack([q[0] for q in p]); print(s,'tris',[len(q[3]) for q in p],V.min(0).round(2),V.max(0).round(2),'nan',np.isnan(V).sum(),round(time.time()-t,1),flush=True); B.export(s,p,pearl)
if __name__=='__main__':
    ps=[mp.get_context('fork').Process(target=go,args=(s,)) for s in ('stag2','stag3')]; [p.start() for p in ps]; [p.join() for p in ps]; sys.exit(any(p.exitcode for p in ps))
