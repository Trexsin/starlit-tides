"""Sakura Drift, Form II and III: a royal barge. One long hull, bow and stern swept high, carved in layers of cherry petals with light between them."""
import sys,time,copy,multiprocessing as mp
from fox import *
PALS=copy.deepcopy(PALF)
PALS['skin']=dict(a=['#f04c88','#ff7aa8','#ffa6c4','#ffd0de'],b=['#f04c88','#ff7aa8','#ffa6c4','#ffd0de'],smooth=.4,glow=(.7,1.0))      # the light under the petals
PALS['membrane']=dict(a=['#ee7aa2','#ffd0de','#fffcfa','#ffffff'],b=['#e0568c','#ff9cbe','#ffdce6','#fffafa'],smooth=.55,glow=(.62,1.5))   # petals: white above, pink toward the water
PALS['fin']=dict(a=['#f07ca4','#ffc0d4','#fff0f4','#ffffff'],b=['#d8407e','#f884ac','#ffb8ce','#ffe8ee'],smooth=.5,glow=(.50,1.4)); PALS['scale']=dict(a=['#c8a0b0','#f2dce4','#ffffff','#ffffff'],smooth=.86,glow=(.10,1.5))                                               # white lacquer
PALS['claw']=dict(a=['#ffb8cc','#ffe0e8','#fffaf6','#ffffff'],smooth=.92,glow=(.75,1.2)); PALS['spare']=dict(a=['#ff86ae','#ffc6d8','#fff6f6','#ffffff'],b=['#f0608f','#ff9cbc','#ffd4e0','#fff4f6'],smooth=.5,glow=(.85,1.25)); PALS['belly']=dict(a=['#a04a50','#d8867c','#f4bca4','#ffe6cc'],metal=.45,smooth=.74,glow=(.22,1.4))                                               # the deck
class Hull:
    def __init__(h,full):
        P=[(0,4.35,-5.05),(0,3.55,-4.68),(0,2.65,-4.12),(0,1.95,-3.40),(0,1.48,-2.50),(0,1.25,-1.35),(0,1.18,0),(0,1.25,1.45),(0,1.58,2.75),(0,2.20,3.75),(0,3.05,4.42),(0,3.95,4.80)] if full else [(0,3.15,-4.45),(0,2.55,-4.05),(0,1.95,-3.42),(0,1.50,-2.55),(0,1.24,-1.40),(0,1.18,0),(0,1.24,1.4),(0,1.52,2.6),(0,2.08,3.5),(0,2.85,4.05)]
        h.n=240; h.C,h.L=spline(P,h.n); h.T=nrm(np.gradient(h.C,axis=0)); h.U=np.cross(h.T,A(1,0,0)); h.U*=np.sign(h.U[h.n//2,1]); s=np.linspace(0,1,h.n)
        q=np.abs(2*s-1); h.w=(1.42 if full else 1.28)*np.where(s<.5,np.maximum(1-q**1.55,0)**1.45,np.maximum(1-q**2.0,0)**1.10)+.13*(1-q**6)+.015; h.d=(1.22 if full else 1.14)*np.maximum(1-q**1.7,0)**1.05+.22*(1-q**5)+.015
    def at(h,s,a,off=0.):                          # s along the boat (0 stern, 1 bow), a from the keel (0) to the rail (1), signed by side
        s=np.clip(np.asarray(s,float),0,1)*(h.n-1); i=np.minimum(s.astype(int),h.n-2); k=(s-i)[...,None]; g=lambda X:X[i]*(1-k)+X[i+1]*k
        C,T,U=g(h.C),nrm(g(h.T)),nrm(g(h.U)); w,d=g(h.w[:,None])[...,0],g(h.d[:,None])[...,0]; x=np.sign(a)*np.abs(a)*np.pi/2; e=.82
        sx,cx=np.sin(x),np.cos(x); X=np.sign(sx)*np.abs(sx)**e; Y=np.abs(cx)**e
        return C+A(1,0,0)*(X*(w+off))[...,None]-U*(Y*(d+off))[...,None],T,U
    def nor(h,s,a):
        e=1e-3; p=h.at(s+e,a)[0]-h.at(s-e,a)[0]; q=h.at(s,a+e)[0]-h.at(s,a-e)[0]; N=nrm(np.cross(p,q)); o=h.at(s,a)[0]-h.at(s,0*a)[0]; c=h.at(s,a,.05)[0]-h.at(s,a)[0]; return N*np.where((N*c).sum(-1,keepdims=True)<0,-1,1)
def scale(m,h,s0,a0,ls,wa,lift,f,tone,rows=9,cols=9):
    """One carved petal lying on the hull: rooted toward the bow, its notched tip toward the stern and standing off the hull."""
    y=np.linspace(0,1,rows)[:,None]; q=np.linspace(-1,1,cols)[None]; prof=np.sin(np.pi*np.clip(.16+y*.72,0,1))**.7; ln=y*(1-.15*np.exp(-q*q/.05)*y**6-.10*np.abs(q)**3*y**4)
    s=s0-ls*ln; a=a0+wa*prof*q; P=h.at(s,a)[0]; N=h.nor(np.clip(s,.004,.996),a); up=.020+lift*y**1.45+.045*(1-q**2)*np.sin(np.pi*y)+.035*np.abs(q)**2*y; V=P+N*up[...,None]
    n=nrm(np.cross(np.gradient(V,axis=0),np.gradient(V,axis=1))); n*=np.sign((n*N).sum(-1,keepdims=True).mean()); edge=np.maximum(np.abs(q)**5,y**7*np.ones_like(q)); vein=.05*np.cos(q*17)*(1-y)
    m.add(V.reshape(-1,3),grid(rows,cols),uv((tone*(.42+.58*y**.8)+vein+.16*edge).ravel(),'membrane',f),n.reshape(-1,3))
    # a thin back so the lifted edge has body
    m.add((V-N*.022).reshape(-1,3),grid(rows,cols),uv((.30+.25*y*np.ones_like(q)).ravel(),'membrane',.8),-n.reshape(-1,3))
def pearl(m,c,r,t=.95):
    e=np.linspace(0,np.pi,6)[:,None]; a=np.linspace(0,2*np.pi,8)[None]; d=np.stack([np.sin(e)*np.cos(a),np.cos(e)*np.ones_like(a),np.sin(e)*np.sin(a)],-1); m.add((c+d*r).reshape(-1,3),grid(6,8),uv(np.full(48,t),'claw'),d.reshape(-1,3))
def great(m,c,d,n,L,W,curl,f,seed=0.):              # one large petal of an open blossom: notched, veined, ruffled at the rim, with a back
    d=nrm(d); n=nrm(n-d*(n@d)); s=np.cross(n,d); y=np.linspace(0,1,15)[:,None]; q=np.linspace(-1,1,17)[None]; w=W*L*np.sin(np.pi*np.clip(.07+y*.78,0,1)**1.05)**.62; ln=y*(1-.17*np.exp(-q*q/.03)*y**6-.13*np.abs(q)**4*y**3)
    r=.030*L*np.sin(q*11+seed)*y**5; V=c+d*(ln*L)[...,None]+s*(q*w)[...,None]+n*(L*(curl*np.sin(np.pi*.62*y)-curl*.55*y**3+.16*q**2*y)+r)[...,None]; nn=nrm(np.cross(np.gradient(V,axis=0),np.gradient(V,axis=1))); nn*=np.sign((nn*n).sum(-1).mean()); vein=.10*np.abs(np.cos(q*15))**.5*(1-y)**.7
    m.add(V.reshape(-1,3),grid(15,17),uv((.20+.78*y**.62-vein).ravel(),'membrane',(np.clip(f+.75-1.5*y,0,1)+0*q).ravel()),nn.reshape(-1,3)); m.add((V-nn*.03).reshape(-1,3),grid(15,17),uv((.45+.5*y**.7-vein).ravel(),'membrane',(np.clip(f+.6-.9*y,0,1)+0*q).ravel()),-nn.reshape(-1,3))
    tube(m,(V-nn*.015)[-1],lambda u:.016+0*u,'belly',lambda u,a:.75+0*u,n=17,sides=5)
def crest(m,c,n,R,rings,rng,roll=np.pi/2):          # a double cherry blossom, wide open, gold threads and pearls at its heart
    n=nrm(n); a=nrm(np.cross(A(0,1,0) if abs(n[1])<.9 else A(0,0,1),n)); b=np.cross(n,a)
    for k in range(rings):
        r=R*(1-.24*k)
        for i in range(5):
            g=roll+(i+.5*(k%2))*1.2566; d=a*np.cos(g)+b*np.sin(g); great(m,c+n*(.05+.09*k)*R+d*.05*R,d+n*(.10+.26*k),n,r,.50,.10+.05*k,.10*k,k*2.1+i)
    c0=c+n*.10*R
    for i in range(34 if rings>2 else 22):
        g=i*2.39996; u=np.sqrt((i+.5)/34); d=nrm(n*(1.15-.55*u)+(a*np.cos(g)+b*np.sin(g))*.85*u); l=R*(.34+.10*u); tube(m,[c0,c0+d*l*.55+n*.03*R,c0+d*l],lambda q:.011*R*(1.2-.5*q),'belly',lambda q,z:.45+.5*q,n=6,sides=5); pearl(m,c0+d*l,.034*R)
def swag(m,p,q,drop,n,r):                           # a string of pearls hung between two points, largest at its lowest
    for i in range(n): u=(i+.5)/n; pearl(m,p+(q-p)*u-A(0,drop*4*u*(1-u),0),r*(.65+.6*np.sin(np.pi*u)))
def build(full):
    rng=np.random.default_rng(4); m=Mesh(); tl=Mesh(); h=Hull(full)
    # the lit core, and the hollow inside
    S=np.linspace(.004,.996,150)[:,None]; a=np.linspace(-1,1,41)[None]; V=h.at(S+0*a,a+0*S)[0]; N=h.nor(S+0*a,a+0*S); m.add(V.reshape(-1,3),grid(150,41),uv((.90-.10*np.cos(a*np.pi*7)**8+0*S).ravel(),'membrane',(np.clip(1.1-1.7*np.abs(a),0,1)*np.ones_like(S)).ravel()),N.reshape(-1,3))
    P,T,U=h.at(S+0*a,a+0*S,-.10); C=h.at(S,0*S)[0]; top=h.at(S,1+0*S)[0]; dk=.64*np.interp(S[:,0],np.linspace(0,1,h.n),h.d); y=((P-(h.at(S,0*S)[0]+h.U[(S[:,0]*(h.n-1)).astype(int)][:,None]*dk[:,None,None]))*U).sum(-1); P=P+U*np.maximum(-y,0)[...,None]
    plank=.09*(np.abs(((P[...,0]*4.2)%1)-.5)<.44)-.06; flat=y<0; m.add(P.reshape(-1,3),grid(150,41),uv((np.where(flat,.50+plank,.62+.10*np.cos(a*np.pi*9)**6)).ravel(),'membrane',np.where(flat,.75,.45).ravel()),np.where(flat[...,None],U,-N).reshape(-1,3))
    # the rail: a thick lacquer line that runs from tip to tip and draws the whole shape in one stroke
    for x in (-1,1):
        s=np.linspace(.004,.996,150); R=h.at(s,x+0*s,.03)[0]+h.at(s,x+0*s)[2]*.05; tube(m,R[::3],lambda u:.052+.050*np.sin(np.pi*u)**.5,'scale',lambda u,a:.62+.30*np.cos(a),n=150,sides=10); tube(m,(R-h.at(s,x+0*s)[2]*.13+A(x*.02,0,0))[::3],lambda u:.022+0*u,'skin',lambda u,a:.7+0*u,n=120,sides=6)
    # petals, rank over rank from the bow back to the stern, so they lie like water running along the hull
    # ranks of large petals from the bow to the stern; toward the stern they stand further open, like a robe
    HP=h.at(np.linspace(.004,.996,90)[:,None]+0*np.linspace(0,1,25),np.linspace(0,1,25)[None]+0*np.linspace(0,1,90)[:,None])[0].reshape(-1,3)
    # long petals, each as long as the boat, nested one outside the other; their ends rise and open like a flower from both tips
    #        half length, beam, spread of the tips, rail height, rise at the stern, rise at the bow, depth of the root
    for k,(Z,X,xe,Y,Rs,Rb,yb) in enumerate([(4.10,1.66,.80,1.14,2.45,1.55,.16),(3.60,2.15,1.70,.96,2.05,1.25,.12),(3.00,2.62,2.55,.74,1.55,.90,.10)] if full else [(3.40,1.50,.80,1.04,1.55,1.00,.15),(2.80,1.90,1.55,.82,1.15,.70,.11)]):
        t=np.linspace(-1,1,97)[:,None]; v=np.linspace(0,1,21)[None]; q=np.abs(t); R=np.where(t<0,Rs,Rb); zc=-.35
        for x in (-1,1):
            tx=X*(1-q**2.6)**.9*1.+xe*q**2.2; ty=Y+R*q**2.7; tz=zc+Z*t*(1+.05*q**4)
            bx=.42*(1-q**2)+xe*.94*q**2.6; by=yb+(Y+R*.93-yb)*q**4.2; bz=zc+Z*t*.97
            mx=np.maximum(tx,bx)*(1.10-.06*q); my=yb+.10+(ty-yb-.10)*(.12+.5*q**3); mz=(tz+bz)/2
            Q=lambda b,m_,tt:(1-v)**2*b+2*v*(1-v)*m_+v**2*tt
            lip=v**5*(1-q**6)*(.17+(.085 if full else .055)*np.sin(t*(34 if full else 28)+k*1.3)); X0,Y0,Z0=Q(bx,mx,tx)+lip,Q(by,my,ty)-.35*lip,Q(bz,mz,tz); near=((Y0.reshape(-1,1)-HP[None,:,1])**2+(Z0.reshape(-1,1)-HP[None,:,2])**2).argmin(1).reshape(Y0.shape); X0=np.maximum(X0,HP[near,0]+.05+.07*k); V=np.stack([x*X0,Y0,Z0],-1); nn=nrm(np.cross(np.gradient(V,axis=0),np.gradient(V,axis=1))); o=A(x,-.35,0); nn*=np.sign((nn[40]*o).sum(-1).mean())
            rib=.07*np.cos(v*np.pi*10)**6*(v>.05)*(v<.9); pk=np.clip(1.05-1.45*v-.6*q**3,0,1)
            tl.add(V.reshape(-1,3),grid(97,21),uv((.92-rib-.10*(1-v)+0*q).ravel(),'membrane',(pk+0*q).ravel()),nn.reshape(-1,3)); tl.add((V-nn*.035).reshape(-1,3),grid(97,21),uv((.80-rib+.12*v-.45*(1-v)**2+0*q).ravel(),'membrane',np.clip(.9-.8*v+0*q,0,1).ravel()),-nn.reshape(-1,3))
            tube(tl,V[::4,-1]-nn[::4,-1]*.017,lambda u:.030*np.sin(np.pi*np.clip(u,.02,.98))**.4,'scale',lambda u,a:.85+.1*np.cos(a),n=110,sides=7)
            # a carved vine runs the length of every petal: it swings from side to side, throws a curl at each swing, and flowers there
            G=lambda ti,vi:(lambda a0,b0,fa,fb:((V[a0,b0]+nn[a0,b0]*.014)*(1-fa)*(1-fb)+(V[a0+1,b0]+nn[a0+1,b0]*.014)*fa*(1-fb)+(V[a0,b0+1]+nn[a0,b0+1]*.014)*(1-fa)*fb+(V[a0+1,b0+1]+nn[a0+1,b0+1]*.014)*fa*fb))(int(np.clip(ti,0,95)),int(np.clip(vi,0,19)),np.clip(ti,0,95.99)%1,np.clip(vi,0,19.99)%1)
            fr=.19; wave=lambda ti:12.2+3.4*np.sin((ti-6)*fr+k); tube(tl,[G(ti,wave(ti)) for ti in np.linspace(5,91,60)],lambda u:.020*np.sin(np.pi*np.clip(u,.03,.97))**.4+.004,'belly',lambda u,a:.62+.3*np.cos(a),n=130,sides=6)
            for c0 in np.arange(12,90,np.pi/fr/2):
                sg=1 if rng.random()<.5 else -1; g=np.linspace(0,1,9); rr=(1-g)*2.6+.5; ph=g*5.2; tube(tl,[G(c0+sg*(2.2*a1+rr_*np.sin(p_)*.9),wave(c0)-np.sign(np.sin((c0-6)*fr+k)+1e-3)*(a1*4.4+rr_*(1-np.cos(p_))*.35)) for a1,rr_,p_ in zip(g,rr,ph)],lambda u:.015*(1-u)+.004,'belly',lambda u,a:.65+.25*np.cos(a),n=22,sides=5)
            for i in range(int((30 if full else 22)-3*k)):
                u=((i+rng.random()*.6)/30)**1.25; ti=6+u*84; vi=np.clip(wave(ti)+rng.normal(0,1.1),4,18.5); a0,b0=int(ti),int(vi); size=(.27-.13*u)*(.55+.6*rng.random()); flower(tl,G(ti,vi)+nn[a0,b0]*.02,nn[a0,b0],size,rng.random()*6,.05+.45*rng.random()); 
                if size>.17: pearl(tl,G(ti,vi)+nn[a0,b0]*(.02+size*.22),size*.13)
            # pearls swing from the lip, with a petal at each low point
            if k<(2 if full else 1):
                st=np.arange(16,86,10)
                for a1,b1 in zip(st[:-1],st[1:]): p0,p1=V[a1,-1],V[b1,-1]; swag(tl,p0+A(x*.03,0,0),p1+A(x*.03,0,0),.24,11,.032); petal(tl,(p0+p1)/2+A(x*.05,-.25,0),A(0,-1,0),A(x,0,0),.17,.1,.6,.2)
    # one great blossom laid into the deck
    c=h.at(np.array(.52),np.array(0.))[0]; dd=.64*np.interp(.52,np.linspace(0,1,h.n),h.d); c0p=c+A(0,dd,0); crest(m,c+A(0,dd-.02,0),A(0,1,0),.92 if full else .74,2,rng)
    # the crests: the stern sweeps up into one great open blossom, the face the player sees; a smaller one is the figurehead
    c=h.C[0]; crest(tl,c+A(0,-.10,-.02),A(0,.34,-1.),1.42 if full else .98,3 if full else 2,rng); crest(tl,c+A(0,-.10,.10),A(0,.10,1.),1.05 if full else .72,1,rng)
    c=h.C[-1]; crest(tl,c+A(0,-.03,.03),A(0,.45,1.),.74 if full else .50,2,rng); crest(tl,c+A(0,-.03,-.04),A(0,.2,-1.),.52 if full else .36,1,rng)
    # a collar of blossom gathers under the great one and trails down the stem
    for i in range(44 if full else 24):
        u=(i/(44 if full else 24))**1.3; s0=.015+.20*u; aa=rng.uniform(-.75,.75); P0=h.at(np.array(s0),np.array(aa),.03)[0]; flower(tl,P0,h.nor(np.array(s0),np.array(aa)),(.27-.15*u)*(.7+.5*rng.random()),rng.random()*6,.05+.5*rng.random())
    # and a bough of blossom runs from the figurehead back along each side of the bow
    for x in (-1,1):
        S0=np.linspace(.985,.62,40); A0=x*(.50+.20*np.sin(np.linspace(0,7.5,40))); L=h.at(S0,A0,.022)[0]; tube(m,L[::2],lambda u:.034*(1-.6*u)+.004,'belly',lambda u,a:.5+.35*np.cos(a),n=70,sides=7)
        for i in range(34 if full else 24):
            u=rng.random()**.8; q=S0[0]+(S0[-1]-S0[0])*u; g=np.interp(-q,-S0,A0)+rng.normal(0,.13); g=np.clip(g*x,.08,.93)*x; flower(tl,h.at(np.array(q),np.array(g),.03)[0],h.nor(np.array(q),np.array(g)),(.13+.15*np.sin(np.pi*min(1,u+.1)))*(.65+.55*rng.random()),rng.random()*6,.05+.5*rng.random())
    # the bower: tall petals grow out of both rails amidships and close overhead, a pavilion of blossom with a light at its heart
    zs=np.linspace(.355,.665,4) if full else np.linspace(.40,.62,3); H=2.75 if full else 2.05; ridge=[]
    for i,s0 in enumerate(zs):
        e0=(i-(len(zs)-1)/2)/((len(zs)-1)/2); l=H*(1-.16*e0*e0); half=.60 if full else .52
        for x in (-1,1):
            b,T,U=h.at(np.array(s0),np.array(x*.97)); bx=abs(b[0]); y=np.linspace(0,1,25)[:,None]; q=np.linspace(-1,1,15)[None]
            path,_=spline([(bx,b[1]-.12,b[2]),(bx+.20,b[1]+.26*l,b[2]),(bx*.92+.10,b[1]+.60*l,b[2]+.05*e0),(bx*.50,b[1]+.90*l,b[2]+.14*e0),(.13,b[1]+1.06*l,b[2]+.24*e0),(.20,b[1]+1.27*l,b[2]+.36*e0)],25); path[:,0]*=x
            t0=nrm(np.gradient(path,axis=0)); sd=np.broadcast_to(A(0,0,1.),t0.shape); on=nrm(np.cross(t0,sd)); on*=np.sign((on*A(x,.4,0)).sum(-1,keepdims=True)); w=half*(.15+.85*np.sin(np.pi*np.clip(y*1.02,0,1)**1.35)**.85)*(1-.55*y**9); drop=.22*l*np.abs(q)**2.2*y**5
            V=path[:,None]+A(0,0,1)*(q*w)[...,None]-t0[:,None]*drop[...,None]-on[:,None]*(.16*q**2*w+.03*np.sin(q*9+i)*y**4)[...,None]; nn=nrm(np.cross(np.gradient(V,axis=0),np.gradient(V,axis=1))); nn*=np.sign((nn*on[:,None]).sum(-1).mean()); vein=.09*np.abs(np.cos(q*11))**.6*(1-y)
            tl.add(V.reshape(-1,3),grid(25,15),uv((.40+.56*y**.7-vein).ravel(),'spare',(np.clip(.75-1.1*y,0,1)+0*q).ravel()),nn.reshape(-1,3)); tl.add((V-nn*.03).reshape(-1,3),grid(25,15),uv((.55+.4*y-vein).ravel(),'spare',(np.clip(.6-.7*y,0,1)+0*q).ravel()),-nn.reshape(-1,3))
            for c1 in (0,-1): tube(tl,(V-nn*.015)[:,c1][::2],lambda u:.018+0*u,'belly',lambda u,a:.7+.25*np.cos(a),n=26,sides=5)
            crest(tl,V[2,7]+nn[2,7]*.05,A(x,.25,0),.30 if full else .25,1,rng,i)
            for q1 in range(5): flower(tl,V[3+q1,7]+nn[3+q1,7]*.05+A(0,0,rng.normal(0,.12)),nn[3+q1,7],.17-.02*q1,rng.random()*6,.1+.5*rng.random())
        ridge.append(A(0,b[1]+1.05*l,b[2]+.22*e0))
    # curtains of blossom and pearl weep from the crown of the bower, before, behind and at the sides
    top=np.array(ridge); C1,_=spline(top,40); 
    for i in range(22 if full else 13):
        k=rng.integers(0,40); c=C1[k]+A(rng.normal(0,.34),-.10-.25*rng.random(),rng.normal(0,.12)); end=k<8 or k>31; L0=(1.25 if end else .8)*(.6+.6*rng.random())*(1. if full else .75); n=int(L0/.105)
        for q in range(n):
            P0=c-A(0,q*.105,0)+A(.05*np.sin(q*.6+i),0,.05*np.cos(q*.5+i))
            if q%3==2: pearl(tl,P0,.030)
            else: flower(tl,P0,nrm(rng.normal(size=3)+A(0,.2,0)),.105*(1.1-.45*q/n),rng.random()*6,.1+.6*rng.random())
    # its crown: a wreath of open blossom along the ridge
    for k,c in enumerate(C1[1::(3 if full else 5)]): crest(tl,c+A(rng.normal(0,.16),.08,0),nrm(A(rng.normal(0,.55),1.,rng.normal(0,.35))),(.40 if full else .33)*(.75+.5*rng.random()),1,rng,rng.random()*6)
    # the light it shelters: a great pearl resting in the deck blossom
    e=np.linspace(0,np.pi,22)[:,None]; a2=np.linspace(0,2*np.pi,33)[None]; D=np.stack([np.sin(e)*np.cos(a2),np.cos(e)*np.ones_like(a2),np.sin(e)*np.sin(a2)],-1); m.add((c0p+A(0,.50 if full else .40,0)+D*(.42 if full else .32)).reshape(-1,3),grid(22,33),uv((.72+.25*D[...,1]).ravel(),'claw'),D.reshape(-1,3))
    # a carpet of fallen blossom over the deck
    for i in range(70 if full else 44):
        q=rng.uniform(.24,.84); xw=np.interp(q,np.linspace(0,1,h.n),h.w)*.62; k=int(q*(h.n-1)); c=h.C[k]-h.U[k]*h.d[k]*.36; flower(m,c+A(rng.uniform(-1,1)*xw,.03,0),nrm(h.U[k]+rng.normal(0,.12,3)),.13+.10*rng.random(),rng.random()*6,.1+.6*rng.random())
    # arches of pearl-tipped rib inside the hull
    for s0 in np.linspace(.20,.86,10 if full else 8): aa=np.linspace(-.97,.97,19); tube(m,h.at(s0+0*aa,aa,-.150)[0][::2],lambda u:.024+0*u,'belly',lambda u,a:.6+.3*np.cos(a),n=30,sides=6,up=A(0,0,1))
    for i in range(34 if full else 14): p=A(rng.normal(0,.9),rng.uniform(.9,4.2 if full else 3.),-3.6-2.4*rng.random()); petal(tl,p,nrm(rng.normal(size=3)),nrm(A(0,1,-.4)+rng.normal(0,.5,3)),.17+.07*rng.random(),rng.random(),.35)
    for g in (m,tl): g.V=[v-A(0,.42,0) for v in g.V]
    return m.get(),tl.get(),A(0,.9,-.6)
def go(s):
    t=time.time(); B.PAL[s]=PALS; *p,mouth=build(s=='bower3'); V=np.vstack([q[0] for q in p]); print(s,'tris',[len(q[3]) for q in p],V.min(0).round(2),V.max(0).round(2),'nan',np.isnan(V).sum(),round(time.time()-t,1),flush=True); assert not np.isnan(V).any(); B.export(s,p,mouth)
if __name__=='__main__':
    ps=[mp.get_context('fork').Process(target=go,args=(s,)) for s in ('bower2','bower3')]; [p.start() for p in ps]; [p.join() for p in ps]; sys.exit(any(p.exitcode for p in ps))
