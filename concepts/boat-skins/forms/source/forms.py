"""What the Sapphire Emperor grows into: three paths, Form II and Form III each. Same dragon, same pose."""
import copy,sys,time,multiprocessing as mp
import heads,body as B
from heads import *
SINK=B.SINK
P0=[(0,3.80,2.48,.47),(0,3.52,1.98,.50),(0,2.86,1.70,.52),(0,2.12,1.80,.58),(0,1.42,1.84,.67),(0,.95,1.42,.76),(0,.74,.72,.78),(.05,.62,-.05,.70),(.24,.56,-.85,.62),(.50,.62,-1.65,.55),(.38,.72,-2.40,.48),(-.12,.62,-3.05,.41),(-.55,.52,-3.70,.34),(-.42,.72,-4.35,.27),(.05,1.20,-4.72,.20),(.28,1.80,-4.90,.13),(.22,2.32,-5.16,.06)]
C,L=spline([(x,y,z,r*.93) for x,y,z,r in P0],300); R=C[:,3]; C=C[:,:3]; Tn,D,Bn=frames(C,A(0,1,.3)); S=np.linspace(0,L,300)
def at(s): return [np.array([np.interp(s,S,X[:,k]) for k in range(3)]) for X in(C,Tn,D,Bn)]+[np.interp(s,S,R)]

def plate(m,c,n,d,w,l,band='spare',curve=.35,ridge=.10,f=0.,t0=.35,t1=.9,rim=.018):
    """A curved shield plate: centre c of its top edge, facing n, pointing along d, with a rolled edge."""
    n=nrm(A(*n)); d=nrm(A(*d)-n*(A(*d)@n)); s=np.cross(n,d); x=np.linspace(-1,1,13); y=np.linspace(0,1,10)
    Y,X=np.meshgrid(y,x,indexing='ij'); hw=w*.5*(1-.55*Y**2.6)*np.where(Y>.70,np.sqrt(np.clip(1-((Y-.70)/.30)**2*.96,0,1)),1)
    h=-curve*w*X**2*hw/(w*.5)+ridge*w*(1-np.abs(X))*(1-.5*Y)-.10*l*Y**2
    V=c+s*(X*hw)[...,None]+d*(l*Y)[...,None]+n*h[...,None]; gu=np.gradient(V,axis=0);gv=np.gradient(V,axis=1); N=nrm(np.cross(gu,gv)); N=np.where((N@n)[...,None]<0,-N,N)
    m.add(V.reshape(-1,3),grid(10,13),uv((t0+(t1-t0)*(.55*Y+.45*(1-np.abs(X)))).ravel(),band,f),N.reshape(-1,3))
    e=np.vstack([V[:,0],V[-1,1:-1],V[::-1,-1]])+n*.008; tube(m,e[::2].tolist()+[e[-1]],lambda u:rim+0*u,'trim',lambda u,a:.75+.2*np.cos(a),n=30,sides=6)
def gem(m,c,n,r,band='fin'):
    n=nrm(A(*n)); u=nrm(np.cross(n,A(1,0,.01))); v=np.cross(n,u); th=np.linspace(0,np.pi,9)[:,None]; ph=np.linspace(0,2*np.pi,17)[None]
    d=(np.cos(th)*np.ones_like(ph))[...,None]*n*.6+(np.sin(th)*np.cos(ph))[...,None]*u+(np.sin(th)*np.sin(ph))[...,None]*v*1.25
    m.add((c+d*r).reshape(-1,3),grid(9,17),uv((.62+.35*np.cos(th)*np.ones_like(ph)).ravel(),band),nrm(d).reshape(-1,3))
def collar(m,s,k,l,cnt,arc=2.3,w=None,band='spare',t1=.9):
    c,t,d,b,r=at(s); w=w or 2*arc*r/cnt*1.25
    for i in range(cnt):
        a=(i-(cnt-1)/2)/cnt*2*arc; n=d*np.cos(a)+b*np.sin(a)*.95; plate(m,c+n*r*k-t*l*.35,n+t*.10,t,w,l*(1.15-.28*abs(a)/arc),band,t1=t1)

def armour(m,full):
    # what the sailing camera sees: plates down the wing arms and one great plate between the wings
    def arm(x):
        for i,(c,n,d,w,l) in enumerate([((.50,1.72,.98),(.1,1,.55),(.72,.62,-.45),.62,.80),((.95,2.24,.52),(-.1,1,.6),(.62,.70,-.45),.48,.66),((1.42,2.66,.34),(-.35,1,.4),(.80,.62,.30),.36,.70)][:3 if full else 2]): plate(x,A(*c),n,d,w,l,t1=1.,t0=.5,rim=.02)
    both(m,arm)
    for s,k in ((3.30,1.35),(3.85,1.15))[:2 if full else 1]: c,t,d,b,r=at(s); plate(m,c+d*r*1.30-t*.2,d+t*.1,t,r*1.5*k,.85*k,t1=1.,t0=.5,rim=.024); gem(m,c+d*(r*1.30+.17)+t*.10,d,.13 if full else .10)
    """Gold on sapphire: neck collars, shoulder plates and a jewelled breastplate."""
    for s in ((.95,1.75) if not full else (.72,1.30,1.95,2.62)): collar(m,s,1.17,.46 if full else .40,7 if full else 6,2.2)
    def side(x):
        for i in range(3 if full else 2): plate(x,A(.56+.10*i,1.62-.20*i,1.30-.02*i),(.85,.55,.15),(.35,-.80,-.35),.78-.10*i,.62,t1=.95,rim=.022)
        if full: [plate(x,A(.62+.0*i,1.02,.55-.52*i),(1,.30,0),(.10,-.5,-1),.50-.05*i,.60,rim=.018) for i in range(3)]
    both(m,side)
    c,t,d,b,r=at(2.95); n=-d
    plate(m,c+n*r*1.12-t*.35,n,t,.92 if full else .70,.80 if full else .62,t1=.95,rim=.026); gem(m,c+n*(r*1.12+.10)-t*.08,n,.15 if full else .11)
    if full:
        for s in np.arange(3.9,L*.80,.52): c,t,d,b,r=at(s); plate(m,c+d*r*1.22-t*.1,d+t*.15,t,r*1.0,.50,rim=.015)
def crystals(m,full):
    """Storm: glass-bright crystal blades out of the back, the shoulders and the tail."""
    s=.35
    while s<L*.93:
        c,t,d,b,r=at(s); u=s/L; h=r*((1.45 if full else 1.10)+.75*np.exp(-((u-.2)/.13)**2)); o=c+d*r*.8
        for g,k in ((0,1.),(-.62,.62),(.62,.62)) if (full or u<.55) else ((0,1.),): q=d*np.cos(g)+b*np.sin(g); cone(m,c+q*r*.8,c+q*(r*.8+h*k*1.15)+t*h*.75*k,r*.17*(.7+.3*k),'fin',.35,1.,d*h*.05,6,6)
        s+=max(.24,r*.80)
    both(m,lambda x:[cone(x,A(.60+.05*i,1.50-.22*i,1.15-.12*i),A(1.15+.12*i,2.05-.28*i,.35-.30*i),.10-.012*i,'fin',.35,1.,A(0,.08,0),6,7) for i in range(4 if full else 2)])
def wings2(w,k,t,deg,tilt=1.):
    x=Mesh(); B.wings(x,None,L,1,np.random.default_rng(3)); w.merge(x,(rotx(deg),A(*t),k))
def silk(m,full,rng):
    """Moon: long ribbons of mane streaming from the neck, the wing roots and the tail."""
    for i in range(10 if full else 5):
        s=.9+i*(.36 if full else .55); c,t,d,b,r=at(s); g=(-1)**i*(.55+.35*rng.random()); q=d*np.cos(g)+b*np.sin(g); l=(1.9 if full else 1.25)*(.8+.4*rng.random()); w=b*np.sign(g)*.22
        lock(m,[c+q*r*.9,c+q*(r+.30*l)+A(0,.05,-.25)*l,c+q*(r+.42*l)+w+A(0,-.02,-.62)*l,c+q*(r+.40*l)-w*.3+A(0,.10,-1.0)*l,c+q*(r+.55*l)+w+A(0,.24,-1.35)*l],.12,'mane',22,np.cross(t,q),.28,rng.random(),bulge=.25)
    e=C[-14]; t=nrm(Tn[-6]); b=A(1,0,0)
    for i in range(9 if full else 5):
        g=(i-(4 if full else 2))/(4 if full else 2); k=(1.45 if full else 1.1)*(1-.25*abs(g)); lock(m,[e,e+(A(0,.55,-.25)+b*g*.45)*k,e+(A(0,.85,-.62)+b*g*.85)*k,e+(A(0,.80,-1.05)+b*g*.95)*k,e+(A(0,1.0,-1.45)+b*g*1.25)*k],.13,'mane',22,A(0,1,.4),.28,rng.random(),bulge=.3)

old_dress=heads.dress; old_ant=heads.antler; CFG={}
def dress(m,j,T,rng):
    k=CFG.get('antler',1.)
    def big(mm,P,r,br,*a,**q): P=np.asarray(P,float); return old_ant(mm,P[0]+(P-P[0])*k,r*(1+.45*(k-1)),[(u,d,l*k) for u,d,l in br]+CFG.get('tines',[]),*a,**q)
    heads.antler=big; old_dress(m,j,T,rng); heads.antler=old_ant; p=CFG['path']; full=CFG['full']
    if p=='gold':
        plate(m,A(0,.44,.10),(0,1,.35),(0,-.35,1),.30 if full else .22,.46 if full else .34,rim=.014,t1=.95); gem(m,A(0,.50,.22),(0,1,.5),.055 if full else .04)
        if full:                                    # a crown of gold blades behind the brows
            for i in range(7): a=(i-3)/3; b=A(.34*a,.46-.12*abs(a),-.10-.06*abs(a)); cone(m,b,b+A(.30*a,.58-.22*abs(a),-.14),.060,'spare',.45,1.,A(0,.02,.03),7,7)
        both(m,lambda x:[plate(x,A(.40,.10-.17*i,.10-.08*i),(1,.15,.1),(.15,-.25,-1),.20,.34,rim=.011) for i in range(3 if full else 1)])
    if p=='storm':
        both(m,lambda x:[cone(x,A(.36,.30-.17*i,-.10-.05*i),A(.36+(.62 if full else .42),.52-.24*i,-.72-.12*i),.062,'fin',.35,1.,A(.05,.05,0),6,7) for i in range(3 if full else 2)])
        for i in range(5 if full else 3): z=.62-.22*i; cone(m,A(0,.30+.03*i,z),A(0,.52+.09*i,z-.24),.045,'fin',.35,1.,A(0,.02,0),6,6)
    if p=='moon':
        if full: both(m,lambda x:fan(x,A(.34,.10,-.18),[(.55,1.,-.45),(.95,.66,-.60),(1.,.20,-.80),(.85,-.25,-.95)],[.85,1.05,1.10,.85],'fin',.26,spine=.022,cup=.08))
        gem(m,A(0,.42,.34),(0,.9,.6),.06 if full else .045)
        both(m,lambda x:tube(x,[(.24,-.04,.98),(.52,-.10,1.05),(.86,-.24,.78),(1.10,-.22,.20),(1.32,.02,-.45),(1.62,.05,-1.05)],lambda u:.026*(1-u)**.6+.007,'trim',lambda u,a:.4+.55*u,n=46,sides=7))
heads.dress=dress

E=heads.PAL['emperor']
def pal(**k): p=copy.deepcopy(E); p['spare']=dict(a=['#a8681c','#f0b840','#ffe48c','#fffae0'],metal=.25,smooth=.62,glow=(.55,1.6)); p['fin']=dict(a=['#a83a08','#ff9a2c','#ffe39a','#fffdf0'],smooth=.85,glow=(1.5,1.3)); [p[a].update(b) if a in p else p.__setitem__(a,b) for a,b in k.items()]; return p
F=dict(
 gold2=dict(path='gold',full=False,antler=1.12,pal=pal(membrane=dict(a=['#0a1f7a','#1c60e0','#58a0ff','#ffe0b0'],b=['#2a1690','#6a44f0','#f090b0','#ffe2a0'],glow=(.65,1.4)),
   mane=dict(a=['#5a78c0','#a8c8ec','#f2ecd8','#fffaf0'],b=['#2c58b8','#70a8ec','#c8e2f8','#f4fbff'],glow=(.40,1.3)))),
 gold3=dict(path='gold',full=True,antler=1.22,tines=[(.42,(.6,.7,.3),.34)],pal=pal(scale=dict(a=['#04103f','#0b34a6','#2b7cf6','#b4ecff'],b=['#0a1c5a','#1a4fc0','#48a6ff','#e0f6ff'],glow=(.80,1.2)),membrane=dict(a=['#0a1a78','#1c5ce6','#5cb6ff','#fff0c0'],b=['#1c1a90','#4a56f0','#ffb648','#fff2c0'],glow=(.75,1.4)),
   mane=dict(a=['#c8862c','#ffd070','#fff0c4','#fffdf2'],b=['#5a7ec8','#a8d2f4','#e8f6ff','#ffffff'],glow=(.42,1.3)))),
 storm2=dict(path='storm',full=False,antler=1.08,pal=pal(scale=dict(a=['#030a2c','#0a2a78','#1c6ee0','#8cf0ff'],b=['#04143c','#084a86','#12b4e0','#c8ffff'],glow=(.80,1.3)),fin=dict(a=['#0a50b0','#20c0ff','#b0f8ff','#ffffff'],glow=(1.5,1.2),smooth=.9),horn=dict(a=['#1a3a70','#4a90c8','#c0f0ff','#ffffff'],glow=(.5,1.6)),belly=dict(a=['#1c2c5a','#5a80b4','#c4e4f4','#f4ffff']),membrane=dict(a=['#061458','#1450d0','#28b8ff','#d8ffff'],b=['#141478','#4848e8','#60c8ff','#e8ffff'],glow=(.85,1.4)),trim=dict(a=['#1a60a8','#50c8f0','#e0ffff'],glow=(.7,1.4)))),
 storm3=dict(path='storm',full=True,antler=1.20,tines=[(.42,(.7,.6,.2),.36),(.80,(-.5,.8,.1),.26)],four=True,pal=pal(scale=dict(a=['#02030e','#0a0f34','#1c2f86','#58e6ff'],b=['#030618','#0c1a4c','#1450b0','#a0ffff'],metal=.35,smooth=.72,glow=(1.0,2.2)),skin=dict(a=['#02030e','#0c1238','#223a94','#6ae8ff'],b=['#0a1230','#22407c','#5aa8dc','#d8ffff'],glow=(.9,2.)),
   fin=dict(a=['#0868d8','#18d0ff','#b8fcff','#ffffff'],glow=(2.2,1.1),smooth=.9),horn=dict(a=['#0c2050','#2888e0','#a0f4ff','#ffffff'],glow=(1.1,1.4)),belly=dict(a=['#0c1434','#30508c','#8cc8ec','#e8ffff'],glow=(.4,1.5)),membrane=dict(a=['#04082c','#0c2a94','#1cb4ff','#e0ffff'],b=['#0a0a40','#2a30c0','#40d8ff','#f0ffff'],glow=(1.7,1.5)),
   mane=dict(a=['#0a2a80','#1c90f0','#90f0ff','#ffffff'],b=['#101a60','#2858d8','#60c8ff','#e8ffff'],glow=(.8,1.3)),trim=dict(a=['#0a50a0','#30c8ff','#e0ffff'],glow=(1.1,1.3)),claw=dict(a=['#2a5a90','#a0e4ff','#ffffff']),eye=dict(a=['#00081c','#20d8ff','#e0ffff'],glow=(2.6,1.2)))),
 moon2=dict(path='moon',full=False,antler=1.10,pal=pal(scale=dict(a=['#123a7c','#3c86d0','#8cc8f4','#f0fcff'],b=['#3a5a94','#88b4e0','#d0e8fa','#ffffff'],glow=(.60,1.2)),skin=dict(a=['#123a7c','#3c86d0','#8cc8f4','#f0fcff'],b=['#8a7a90','#d8c8d8','#f8ecf4','#ffffff']),belly=dict(a=['#8a6a78','#e4c0c0','#fff0e4','#ffffff']),membrane=dict(a=['#1a4aa0','#3cb0e4','#90f0e4','#f4fff4'],b=['#5030a8','#a068f0','#f0a0f0','#ffeaff'],glow=(.65,1.4)),fin=dict(a=['#5060d0','#90b4ff','#e8f0ff','#ffffff'],glow=(1.2,1.3)))),
 moon3=dict(path='moon',full=True,antler=1.22,tines=[(.42,(.6,.7,.3),.34)],four=True,pal=pal(scale=dict(a=['#5a6ea4','#a8bce0','#e4eefa','#ffffff'],b=['#7a70b0','#c0b4e8','#ece4ff','#ffffff'],metal=.1,smooth=.7,glow=(.60,1.2)),skin=dict(a=['#5a6ea4','#a8bce0','#e4eefa','#ffffff'],b=['#a08098','#e8ccd8','#fff2f4','#ffffff'],glow=(.75,1.1)),
   belly=dict(a=['#a07058','#f0c090','#ffecc8','#ffffff'],glow=(.2,1.5)),horn=dict(a=['#8a5a28','#e8b050','#ffe8a8','#fffbe8'],glow=(.35,1.8)),membrane=dict(a=['#1058a8','#20c8d0','#90ffd8','#f8fff0'],b=['#6028c0','#c858f0','#ff98d8','#fff0f8'],glow=(.95,1.4)),
   mane=dict(a=['#3888d0','#78e0e8','#d8fff8','#ffffff'],b=['#7848d0','#c888f8','#ffd0f8','#ffffff'],glow=(.60,1.3)),fin=dict(a=['#3048c0','#50b8f0','#c0fff0','#ffffff'],b=['#8030c8','#e070f0','#ffd8f8','#ffffff'],glow=(1.0,1.3)),eye=dict(a=['#100428','#8a50ff','#f0e0ff'],glow=(2.6,1.2)))))
def build(s):
    global CFG
    CFG.clear(); CFG.update(F[s]); m,w,mouth=B.body('emperor'); x=Mesh(); xw=Mesh(); rng=np.random.default_rng(11); full=CFG['full']
    dict(gold=lambda:armour(x,full),storm=lambda:crystals(x,full),moon=lambda:silk(x,full,rng))[CFG['path']]()
    if CFG.get('four'): wings2(xw,.70,(.10,.12,-1.45),-14)
    for g,o in((m,x),(w,xw)): o.V=[v-A(0,SINK,0) for v in o.V]; g.merge(o)
    heads.PAL[s]=CFG['pal']; return m.get(),w.get(),mouth
def go(s):
    t=time.time(); *p,mouth=build(s); V=np.vstack([q[0] for q in p]); print(s,'tris',[len(q[3]) for q in p],V.min(0).round(2),V.max(0).round(2),'nan',np.isnan(V).sum(),flush=True)
    B.export(s,p,mouth)
    if '-f' not in sys.argv:
        im=Image.new('RGB',(2400,760)); x=0
        for e,tg,W,H,fv in [((-7.5,3.6,10.5),(0,1.7,-.6),900,760,40),((3.0,8.5,-12.5),(0,1.5,-.6),800,760,38),((-13,2.6,.5),(0,1.7,-1.),700,760,42)]: im.paste(look(p,heads.PAL[s],e,tg,W,H,fv,3000000),(x,0)); x+=W
        im.save(f'p_{s}.png')
    print(s,round(time.time()-t,1),flush=True)
if __name__=='__main__':
    ps=[mp.get_context('fork').Process(target=go,args=(s,)) for s in ([a for a in sys.argv[1:] if a[0]!='-'] or list(F))]; [p.start() for p in ps]; [p.join() for p in ps]
