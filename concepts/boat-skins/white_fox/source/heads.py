import numpy as np
np.seterr(all='ignore')
from dk import *

def banded(m,V,F,N,tone,band,f):
    b=np.array([BANDS.index(x) for x in np.unique(band)]); 
    fb=band[F]; pick=np.where(fb[:,1]==fb[:,2],fb[:,1],fb[:,0])
    for x in np.unique(pick):
        G=F[pick==x]; ids,inv=np.unique(G,return_inverse=True)
        m.add(V[ids],inv.reshape(-1,3),uv(tone[ids],x,f[ids]),N[ids])

def rotx(d): c,s=np.cos(np.radians(d)),np.sin(np.radians(d)); return np.array([[1,0,0],[0,c,-s],[0,s,c]])
def both(m,fn):
    s=Mesh(); fn(s); m.merge(s); m.merge(s,mirror=True)

def eye(m,c,r,look=A(1,.05,.55),slit=.17):
    """A glowing eye with a slit pupil: tone runs dark pupil -> bright iris -> dark rim."""
    n=26; th=np.linspace(0,np.pi,n)[:,None]; ph=np.linspace(0,2*np.pi,n)[None]; z=nrm(look); x=nrm(np.cross(A(0,1,0),z)); y=np.cross(z,x)
    d=(np.cos(th)*np.ones_like(ph))[...,None]*z+(np.sin(th)*np.cos(ph))[...,None]*x+(np.sin(th)*np.sin(ph))[...,None]*y
    a=np.sin(th)*np.cos(ph); b=np.sin(th)*np.sin(ph); w=slit*np.sqrt(np.clip(1-(b/.8)**2,0,1)); t=np.where(np.cos(th)<.1,.05,np.clip(ss(w*.7,w*1.3,np.abs(a)),0,1)*(1-.75*ss(.55,.95,np.sin(th)*np.ones_like(ph))))
    m.add((c+d*r).reshape(-1,3),grid(n,n),uv(t.ravel()*.95+.02,'eye'),d.reshape(-1,3))

def lids(m,c,r,slant,top=.52,low=.30,look=A(1,.05,.55)):
    """Upper and lower eyelids: shells over the eyeball, slanted down toward the nose."""
    z=nrm(look); x=nrm(np.cross(A(0,1,0),z)); y=np.cross(z,x); cs,sn=np.cos(slant),np.sin(slant); x,y=x*cs+y*sn,y*cs-x*sn
    n=22
    for sgn,cov in((1,top),(-1,low)):
        a=np.linspace(-1.45,1.45,n)[:,None]; e=np.linspace(0,1,8)[None]
        lo=np.arcsin(np.clip(1-2*cov*1.,-1,1))*np.cos(a)**.5 if sgn>0 else np.arcsin(np.clip(1-2*cov,-1,1))*np.cos(a)**.5
        el=lo+(1.62-lo)*e; R=r*(1.13+.05*(e<.10)); d=(np.cos(el)*np.sin(a))[...,None]*x+(np.sin(el)*sgn)[...,None]*y+(np.cos(el)*np.cos(a))[...,None]*z
        P=c+d*np.broadcast_to(R,el.shape)[...,None]; P[:,0]=c+d[:,0]*r*.98
        m.add(P.reshape(-1,3),grid(n,8),uv((.30+.45*np.exp(-((e-.12)/.12)**2)*np.ones((n,1))).ravel(),'skin',.0),d.reshape(-1,3))

def antler(m,P,r,branches,band='horn',ring=0,n=34,sides=10):
    R=lambda u:r*(1-u)**.7+.004
    C=tube(m,P,R,band,lambda u,a:.22+.72*u-.10*(np.sin(u*ring*6.28)>0.2)*(ring>0),n=n if not ring else 64,sides=sides,ring=(lambda u:1+.10*np.abs(np.sin(u*ring*3.14))) if ring else None)
    for u,d,l in branches:
        i=int(u*(len(C)-1)); b=C[i]; d=nrm(A(*d)); rr=float(R(np.array(u)))*.85
        tube(m,[b,b+d*l*.5+A(0,-.03*l,-.10*l),b+d*l],lambda u:rr*(1-u)**.8+.003,band,lambda q,a:.22+.72*(u+(1-u)*q),n=12,sides=8)

def head(style,h=.034,rng=None):
    rng=rng or np.random.default_rng(4); m=Mesh(); up=SDF(); jw=SDF(); T=dict(tyrant=0,emperor=1,leviathan=2)[style]
    if T==0:            # a western tyrant: long wedge, heavy hooked brows, armoured
        up.ell((0,.14,-.15),(.34,.30,.48)).cap((0,.12,.2),(0,.04,1.18),.30,.185,.14,(1,.86,1))
        up.cap((.10,.07,1.12),(.07,.05,1.36),.12,.10,.08).ell((0,-.02,1.40),(.13,.13,.12),.06)               # muzzle
        up.cap((.05,.24,.55),(.035,.20,1.22),.05,.04,.06)                                                       # nose ridge
        up.cap((.11,.27,.60),(.33,.42,-.10),.055,.085,.055).cap((.33,.42,-.10),(.47,.54,-.52),.085,.012,.05)    # brow, running out to a spike
        up.cap((.24,-.02,.62),(.40,.00,-.10),.06,.12,.07).cap((.40,.0,-.10),(.60,.05,-.58),.10,.012,.05)        # cheekbone spike
        up.cap((.12,-.09,1.34),(.20,-.115,.95),.06,.055,.05).cap((.20,-.115,.95),(.30,-.10,.25),.055,.06,.05)   # upper lip
        up.ell((.29,.165,.33),(.115,.075,.17),.035,None,True)                                                    # eye socket
        up.ell((.115,.12,1.405),(.035,.030,.055),.03,None,True)  # nostril
        up.ell((.27,-.10,-.25),(.17,.26,.30),.08)
        eyeC,eyeR=A(.255,.165,.32),.092
        jw.cap((.27,-.03,-.12),(.17,-.03,.75),.10,.075,.08).cap((.17,-.03,.75),(.05,-.02,1.24),.075,.075,.08).ell((0,-.06,1.22),(.11,.075,.10),.05)
        jw.cap((0,-.05,.2),(0,-.06,1.1),.14,.06,.10,(1,.5,1)).ell((0,.12,.55),(.13,.13,.72),.05,None,True).cap((.12,-.12,1.05),(.17,-.24,.86),.04,.008,.04).cap((.20,-.10,.62),(.27,-.25,.40),.05,.008,.04)
        hinge=A(0,-.14,.02); ang=17; mz=1.45; lipy=lambda z:-.125-.0*z
    elif T==1:          # the imperial long: short broad lion muzzle, bulb nose, curling lip, bushy brows
        up.ell((0,.16,-.12),(.37,.33,.44)).cap((0,.10,.2),(0,.02,.82),.31,.23,.14,(1,.85,1))
        up.ell((0,.14,1.04),(.20,.135,.15),.07).ell((.155,.11,1.02),(.10,.09,.12),.05)                          # lion nose with flared wings
        up.ell((.18,-.04,.90),(.15,.13,.22),.07)                                                                # whisker pads
        up.cap((.04,.26,.40),(.03,.22,.90),.055,.045,.07)
        for i,z in enumerate((.50,.63,.76)): up.cap((0,.285-.02*i,z),(.13,.235-.02*i,z-.03),.03,.018,.03)       # nose folds
        up.cap((.10,.30,.47),(.36,.42,.08),.075,.10,.05).ell((.36,.40,.05),(.11,.09,.13),.05)                   # brows
        up.cap((.26,-.02,.55),(.40,.02,.02),.09,.14,.08).ell((.28,-.08,-.18),(.19,.26,.28),.08)
        up.cap((.10,-.12,1.03),(.25,-.13,.78),.055,.055,.05).cap((.25,-.13,.78),(.30,-.07,.52),.055,.05,.04).cap((.30,-.07,.52),(.36,-.17,.22),.05,.055,.04)
        up.ell((.30,.185,.36),(.12,.085,.15),.035,None,True).ell((.125,.10,1.155),(.05,.040,.06),.03,None,True)
        eyeC,eyeR=A(.262,.185,.345),.105
        jw.cap((.27,-.03,-.10),(.20,-.03,.55),.11,.085,.08).cap((.20,-.03,.55),(.07,-.02,.92),.085,.085,.08).ell((0,-.05,.92),(.14,.09,.11),.05)
        jw.cap((0,-.05,.15),(0,-.06,.8),.15,.09,.10,(1,.5,1)).ell((0,.12,.40),(.15,.13,.56),.05,None,True)
        hinge=A(0,-.15,.02); ang=20; mz=1.12; lipy=lambda z:-.13
    else:               # the sea dragon: slender, streamlined, swept crest, fin ears
        up.ell((0,.13,-.12),(.30,.27,.50)).cap((0,.10,.2),(0,-.01,1.20),.27,.135,.15,(1,.80,1)).ell((0,-.02,1.28),(.125,.10,.13),.06)
        up.cap((.0,.30,-.05),(0,.12,1.15),.055,.03,.08)
        up.cap((.10,.23,.62),(.29,.33,-.02),.045,.07,.05).cap((.29,.33,-.02),(.40,.40,-.62),.07,.010,.05)
        up.cap((.22,-.02,.66),(.35,-.01,-.05),.05,.10,.07).ell((.25,-.08,-.22),(.15,.22,.30),.08)
        up.cap((.08,-.09,1.26),(.17,-.115,.85),.045,.045,.05).cap((.17,-.115,.85),(.27,-.08,.22),.045,.055,.05)
        up.ell((.265,.15,.36),(.11,.065,.17),.03,None,True).ell((.085,.055,1.33),(.028,.022,.05),.025,None,True)
        eyeC,eyeR=A(.232,.15,.35),.088
        jw.cap((.25,-.03,-.12),(.15,-.03,.70),.09,.06,.08).cap((.15,-.03,.70),(.04,-.02,1.16),.06,.06,.08).ell((0,-.045,1.14),(.09,.06,.10),.05)
        jw.cap((0,-.05,.2),(0,-.06,1.0),.13,.05,.10,(1,.5,1)).ell((0,.10,.50),(.11,.11,.68),.05,None,True)
        hinge=A(0,-.12,.02); ang=14; mz=1.36; lipy=lambda z:-.12
    # the palate: hollow the roof of the mouth between the lips, and trim the skull's underside
    up.ell((0,-.25,mz*.48),((.17,.20,.125)[T],.15,mz*.50),.03,None,True)
    V,F=up.mesh((-.75,-.45,-.75),(.75,.70,1.60),h); N=up.grad(V); ao=up.ao(V,N)
    tone=.62-.62*ao+.13*N[:,1]+.05*np.sin(V[:,2]*40)*np.sin(V[:,0]*40)*0
    band=np.full(len(V),'skin',dtype='<U8'); band[(N[:,1]<-.25)&(np.abs(V[:,0])<(.165,.19,.12)[T])&(V[:,1]<-.02)&(V[:,2]>.02)&(V[:,2]<mz-.10)]='mouth'
    f=ss(-.05,-.35,V[:,1])*.9; tone=np.where(band=='mouth',.55-.5*ao,tone)
    banded(m,V,F,N,tone,band,f)
    R=rotx(ang); J=(R,hinge,1.)
    j=Mesh(); Vj,Fj=jw.mesh((-.5,-.35,-.35),(.5,.25,1.45),h); Nj=jw.grad(Vj); aj=jw.ao(Vj,Nj); bj=np.full(len(Vj),'skin',dtype='<U8')
    bj[(Nj[:,1]>.2)&(np.abs(Vj[:,0])<.17)&(Vj[:,2]>-.05)&(jw(Vj+A(0,.10,0))>.03)&(np.abs(Vj[:,0])<.19-.10*np.clip(Vj[:,2],0,1.3))]='mouth'
    banded(j,Vj,Fj,Nj,np.where(bj=='mouth',.5-.4*aj,.60-.55*aj+.1*Nj[:,1]),bj,ss(.05,-.6,Nj[:,1]))
    # tongue
    tz=mz*.80
    tube(j,[(0,.0,.05),(0,.035,tz*.5),(0,.03,tz*.85),(0,.09,tz*1.02)],lambda u:.085*(1-u**3)**.5+.004,'mouth',lambda u,a:.75+.2*u,n=18,sides=10,flat=1.) if T!=2 else None
    # teeth: along both lips, long fangs in front
    def teeth(mm,sd,pts,lens,down,r0):
        C,_=spline(pts,len(lens))
        for p,l in zip(C,lens): 
            if l>0: cone(mm,p,p+A(-.018,-l if down else l,.02),r0*(.6+.5*l/.12),'claw',.45,1.,A(.012,0,.012),6,5)
    y=-.13
    if T==0: up_l=[.15,.09,.17,.08,.07,.12,.07,.06,.09,.05,.05]; P=[(.07,y,1.40),(.145,y,1.22),(.19,y-.015,.95),(.24,y,.60),(.28,y,.34)]
    if T==1: up_l=[.08,.10,.21,.09,.08,.11,.07,.06,.05]; P=[(.07,y-.02,1.05),(.17,y-.03,.93),(.245,y-.03,.76),(.28,y+.02,.55),(.32,y-.03,.32)]
    if T==2: up_l=[.07,.11,.06,.06,.08,.05,.05,.06,.05,.04,.04]; P=[(.05,y+.01,1.30),(.11,y,1.12),(.165,y-.01,.85),(.21,y+.01,.55),(.25,y+.02,.34)]
    both(m,lambda s:teeth(s,up,P,up_l,True,.030))
    P2=[(a*.80,.045,b*.92-.05) for a,_,b in P]; both(j,lambda s:teeth(s,jw,P2,[l*.72 for l in [.12]+up_l[:-1]],False,.026))
    both(m,lambda s:(eye(s,eyeC,eyeR),lids(s,eyeC,eyeR,(-.42,-.25,-.35)[T],(.36,.30,.34)[T],(.20,.18,.20)[T])))
    # scale plates over the skull and jaw
    def rad(P):
        x=np.abs(P[:,0]); r=.034+.050*ss(1.0,-.35,P[:,2]); 
        bad=(np.linalg.norm((np.c_[x,P[:,1:]]-eyeC)/A(1,1,1.35),axis=1)<eyeR*1.45)|(P[:,1]<lipy(P[:,2])+.05)&(P[:,2]>.15)|(P[:,2]>mz-.20)
        return np.where(bad,0,r)
    p,n,r=poisson(V,F,N,rad,rng); d=np.broadcast_to(A(0,.10,-1),p.shape)+np.c_[np.sign(p[:,0])*.25,0*p[:,1],0*p[:,2]]
    aa=up.ao(p,n); scale_plates(m,p-nrm(d)*r[:,None]*.6,n,d,r*1.75,r*2.0,.62-.5*aa+rng.normal(0,.05,len(p))+.08*n[:,1],np.clip(.15+.7*ss(.3,-.2,p[:,1]),0,1),'scale',.10,.10,up)
    jr=lambda P:np.where((P[:,2]>mz*.72)|(P[:,1]>.0)|(np.abs(P[:,0])<.07),0,.055)
    p,n,r=poisson(Vj,Fj,Nj,jr,rng,2500); scale_plates(j,p+A(0,0,.03),n,np.broadcast_to(A(0,0,-1.),p.shape),r*1.75,r*2.,.56+rng.normal(0,.05,len(p)),np.full(len(p),.75),'scale',.10,.10,jw)
    H=Mesh()  # horns, manes, fins: per style
    dress(H,j,T,rng); m.merge(j,J); m.merge(H); return m

def fan(m,root,dirs,lens,band,scallop=.24,up=A(0,1,0),spine=.022,sb='horn',cup=.10,f=0.,sub=7,nt=9):
    """A webbed fin: curved rays from a root point with a scalloped membrane between them."""
    R=[]
    for d,l in zip(dirs,lens): d=nrm(A(*d)); R.append((d,l))
    nrmv=nrm(np.cross(R[0][0],R[-1][0])); t=np.linspace(0,1,nt)
    for d,l in R: tube(m,[root,root+d*l*.5+nrmv*cup*l*.6,root+d*l],lambda u:spine*(1-u)**.7+.003,sb,lambda u,a:.3+.6*u,n=10,sides=6)
    for (d0,l0),(d1,l1) in zip(R[:-1],R[1:]):
        s=np.linspace(0,1,sub)[:,None]; d=nrm(d0*(1-s)+d1*s); l=(l0*(1-s)+l1*s)*(.97-scallop*np.sin(np.pi*s)**.8)
        V=root+d[:,None]*(l[:,None]*t[None,:,None])+nrmv*(cup*l0*(.6*4*t*(1-t))[None,:,None]*1.+.0)
        edge=np.minimum(s,1-s)*2; tn=.18+.72*t[None]**1.1-.15*(edge<.2)*(1-t[None])
        m.add(V.reshape(-1,3),grid(sub,nt),uv(np.broadcast_to(tn,(sub,nt)).ravel(),band,np.clip(f+.8*t[None]*np.ones((sub,1)),0,1).ravel()))

def dress(m,j,T,rng):
    if T==0:
        def s(x):
            antler(x,[(.20,.34,-.22),(.36,.62,-.62),(.60,.72,-1.15),(.78,1.02,-1.62),(.74,1.42,-1.86)],.125,[],ring=13)
            antler(x,[(.30,.22,-.36),(.52,.28,-.74),(.74,.26,-1.10),(.90,.40,-1.36)],.082,[],ring=8)
            for i,(y,z,l) in enumerate([(.02,-.42,.50),(-.13,-.38,.42),(-.26,-.30,.32)]): cone(x,(.36-.03*i,y,z),(.36+l*.62,y-.06*i,z-l*.95),.055-.006*i,'horn',.2,.95,A(.05,.02,0))
            for i in range(4): cone(x,(.13+.05*i,.26+.035*i,.86-.20*i),(.15+.075*i,.36+.05*i,.70-.22*i),.030+.006*i,'horn',.25,.9)
        both(m,s)
        for i in range(6): z=.98-.22*i; cone(m,(0,.22+.045*i,z),(0,.31+.075*i,z-.18-.02*i),.032+.006*i,'horn',.25,.95)
        cone(j,(0,-.09,1.18),(0,-.30,1.10),.04,'horn')
        both(j,lambda x:[cone(x,(.10+.045*i,-.10,1.0-.24*i),(.13+.06*i,-.27-.02*i,.86-.27*i),.035,'horn') for i in range(4)])
    if T==1:
        def s(x):
            antler(x,[(.17,.40,-.14),(.24,.78,-.42),(.40,1.10,-.86),(.62,1.42,-1.10),(.66,1.78,-1.18)],.088,[(.30,(.35,.75,.45),.42),(.55,(-.35,.8,-.2),.40),(.70,(.8,.35,.0),.36)])
            for i in range(8):                                     # flaming brows
                a=i/7; b=A(.13+.27*a,.35+.09*a,.48-.46*a); k=.75+.5*rng.random(); lift=.16+.16*np.sin(np.pi*a)
                lock(x,[b,b+A(.05+.07*a,lift,-.06)*k,b+A(.10+.17*a,lift*1.55,-.26)*k,b+A(.08+.26*a,lift*2.3+.06*(i%2),-.44-.1*a)*k],.058,'mane',13,A(0,1,0),.45,.7*rng.random())
            for L in range(3):                                     # the ruff: three loose layers of flame locks
                for i in range(7):
                    a=(i+.5*(L%2))/6.5; b=A(.40-.05*a-.05*L,.24-.56*a,-.08-.17*L); l=(.62+.42*rng.random())*(1-.25*a); w=.10*rng.normal(); h0=.30-.62*a
                    lock(x,[b,b+A(.20,h0*.35,-.16)*l,b+A(.34,h0*.60+w,-.52)*l,b+A(.34+.10*rng.normal(),h0*.75-w,-.88)*l,b+A(.46,h0*1.25+.12+w,-1.18)*l],.085+.03*rng.random(),'mane',16,A(0,1,.2),.42,rng.random())
            wh=[(.22,-.01,.98),(.42,.05,1.13),(.68,.02,1.10),(.90,-.12,.82),(1.02,-.16,.42),(1.14,.02,.02),(1.30,.16,-.34),(1.40,.10,-.75)]
            tube(x,wh,lambda u:.028*(1-u)**.7+.007,'trim',lambda u,a:.35+.6*u,n=46,sides=7)
            for i in range(3): b=A(.27+.02*i,-.06-.03*i,.66-.10*i); lock(x,[b,b+A(.12,-.06,-.03),b+A(.24,-.04+.03*i,-.22)],.032,'mane',10,A(0,1,0),.5,.5)
        both(m,s)
        for i in range(9):                                         # the beard
            a=(i-4)/4; b=A(.13*a,-.10,.92-.16*abs(a)); l=(.66-.26*abs(a))*(.8+.4*rng.random()); lock(j,[b,b+A(.04*a,-.40*l,.06),b+A(.10*a,-.85*l,-.04),b+A(.12*a+.05*np.sin(i*2.),-1.15*l,-.26)],.062,'mane',14,A(1,0,0),.5,.5*(i%2))
        for i in range(5): z=.30-.14*i; lock(m,[(0,.38+.02*i,z),(0,.56+.05*i,z-.08),(0,.66+.09*i,z-.34)],.07,'mane',12,A(1,0,0),.4,.2)
    if T==2:
        def s(x):
            fan(x,A(.33,.04,-.22),[(.62,.95,-.50),(.95,.62,-.62),(1.0,.18,-.80),(.85,-.28,-.95),(.50,-.65,-.90)],[.78,1.02,1.08,.90,.62],'fin',.26,spine=.028,cup=.08)
            antler(x,[(.18,.32,-.22),(.27,.58,-.62),(.36,.74,-1.12),(.40,1.02,-1.55)],.070,[(.34,(.30,.85,.05),.34),(.58,(.35,.9,-.15),.30),(.36,(.9,.15,-.5),.26)])
            wh=[(.13,-.02,1.26),(.34,-.06,1.30),(.62,-.22,1.02),(.80,-.12,.58),(1.06,-.20,.20)]
            tube(x,wh,lambda u:.020*(1-u)**.6+.005,'trim',lambda u,a:.35+.6*u,n=36,sides=6)
        both(m,s)
        fan(m,A(0,.26,.12),[(0,.62,.55),(0,.95,.10),(0,1.,-.35),(0,.8,-.8),(0,.45,-1.1)],[.36,.58,.74,.86,.92],'fin',.22,spine=.026,cup=0.)
        fan(j,A(0,-.07,.98),[(0,-.7,.35),(0,-1,-.2),(0,-.75,-.8)],[.20,.30,.36],'fin',.2,spine=.016,cup=0.)

PAL={}
PAL['emperor']=dict(scale=dict(a=['#04123f','#0d3f9e','#2a8bf0','#a8ecff'],b=['#06214a','#0a6d9c','#22c6d8','#d6fff4'],metal=.2,smooth=.62,glow=(.62,1.2)),skin=dict(a=['#030f36','#0d3f9e','#2f8df0','#9fe4ff'],b=['#3a2a1c','#a8824a','#f0d69a','#fff6dc'],metal=.05,smooth=.55,glow=(.62,1.2)),
  belly=dict(a=['#5a3a16','#c99a4e','#ffe3a4','#fffbe6'],metal=.1,smooth=.55,glow=(.15,1.5)),horn=dict(a=['#6b3a10','#c98a2c','#ffd877','#fff7d8'],metal=.3,smooth=.6,glow=(.12,2)),membrane=dict(a=['#0a1f7a','#1870e0','#36d0f0','#d2fff6'],b=['#2a1690','#7a3cf0','#d878ff','#ffd9ff'],smooth=.45,glow=(.55,1.4)),
  trim=dict(a=['#7a4a10','#e0a63c','#ffe9a0'],metal=.4,smooth=.6,glow=(.25,2)),mane=dict(a=['#164fa6','#4fbfe4','#aee6ec','#dff6f6'],b=['#1c3fa8','#458fe8','#9fd2f2','#d6ecfa'],smooth=.3,glow=(.38,1.3)),eye=dict(a=['#120400','#ff8a10','#ffe070'],glow=(2.2,1.2),smooth=.9),
  mouth=dict(a=['#2a0414','#8c1f3c','#f0788a'],smooth=.7),fin=dict(a=['#1a5bb8','#5fd0f0','#ffffff'],glow=(.4,1.5)),claw=dict(a=['#8a6a3a','#f2dfb4','#fffdf2'],smooth=.7))
PAL['tyrant']=dict(scale=dict(a=['#08021c','#260c70','#5a26d0','#c79aff'],b=['#16032a','#64128a','#d23cb8','#ffb8e4'],metal=.2,smooth=.6,glow=(.75,1.1)),skin=dict(a=['#0a0220','#34148a','#7a42ee','#d2b0ff'],b=['#2a0830','#7c2a86','#d874c4','#ffdcf0'],metal=.05,smooth=.55,glow=(.75,1.1)),
  belly=dict(a=['#4a1638','#b04a78','#ffb0b8','#fff0e6'],smooth=.5),horn=dict(a=['#1c0c2c','#6a4a78','#e8d0c8','#fffaf0'],smooth=.6,glow=(.28,1.5)),membrane=dict(a=['#2a0a6a','#8a1ec0','#ff4ab0','#ffc080'],b=['#5a1080','#e02a90','#ff8a50','#ffe6a0'],smooth=.45,glow=(.6,1.4)),
  trim=dict(a=['#7a2a10','#ff9040','#ffe6a0'],glow=(.6,1.5),smooth=.6),mane=dict(a=['#5a1090','#e040d0','#ffd0f0'],glow=(.4,1.5)),eye=dict(a=['#100010','#ffb020','#fff0a0'],glow=(2.5,1.2),smooth=.9),mouth=dict(a=['#2c0210','#a01838','#ff7a60'],smooth=.7,glow=(.2,2)),
  fin=dict(a=['#5a1090','#e040d0','#ffd0f0'],glow=(.4,1.5)),claw=dict(a=['#6a4a68','#eadcd4','#fffaf2'],smooth=.7))
PAL['leviathan']=dict(scale=dict(a=['#0c5870','#2fa6b4','#8fe4dc','#e8fff6'],b=['#5a7898','#a9c2d6','#dfeaf0','#fbfdff'],metal=.1,smooth=.6,glow=(.85,1.1)),skin=dict(a=['#1c5a78','#5fb0c0','#c4ece8','#ffffff'],b=['#c08a90','#ffd6d0','#fff2ec','#ffffff'],metal=.0,smooth=.55,glow=(.85,1.1)),
  belly=dict(a=['#c07a80','#ffc8bc','#fff0e4','#ffffff'],smooth=.55),horn=dict(a=['#a03a58','#ff7a80','#ffc0a8','#fff2dc'],smooth=.6,glow=(.15,2)),membrane=dict(a=['#0a7a98','#20c4c8','#7af0dc','#e0fff4'],b=['#b83078','#f0609c','#ff9cb8','#ffe4dc'],smooth=.4,glow=(.35,1.5)),
  trim=dict(a=['#c07a30','#ffd080','#fff4d0'],glow=(.3,2),smooth=.6),mane=dict(a=['#1aa0b8','#7ae8e0','#ffffff'],glow=(.3,1.5)),eye=dict(a=['#00101c','#10a8e8','#a0fff8'],glow=(2.2,1.2),smooth=.9),mouth=dict(a=['#5a1830','#e07088','#ffc0c0'],smooth=.7),
  fin=dict(a=['#1a9ab8','#50dcdc','#d0fff0'],b=['#f060a0','#ffa0c8','#fff0f4'],glow=(.35,1.5)),claw=dict(a=['#b0a090','#fff0dc','#ffffff'],smooth=.7))
if __name__=='__main__':
    import sys,time
    from concurrent.futures import ProcessPoolExecutor
    def go(s):
        t=time.time(); m=head(s); p=m.get(); a=look([p],PAL[s],(3.0,1.0,3.6),(0,.12,.15),700,600,28); b=look([p],PAL[s],(4.6,.3,.1),(0,.15,.0),700,600,30); c=look([p],PAL[s],(0.,.7,4.8),(0,.2,.1),700,600,28)
        im=Image.new('RGB',(2100,600)); [im.paste(x,(700*i,0)) for i,x in enumerate((a,b,c))]; im.save(f'head_{s}.png'); print(s,len(p[3]),round(time.time()-t,1))
    import multiprocessing as mp; ps=[mp.get_context('fork').Process(target=go,args=(s,)) for s in (sys.argv[1:] or ['tyrant','emperor','leviathan'])]; [p.start() for p in ps]; [p.join() for p in ps]
