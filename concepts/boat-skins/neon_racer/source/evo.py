"""Night Blade's evolved forms: three directions, each as Form II and Form III, in the racer's own armour and neon."""
import neon,sys,time,multiprocessing as mp
from neon import *
B=TH['blade']; TH.update(b2=B,b3=dict(B,base=(64,62,92),alt=(168,160,196)))
def near(z): d=np.maximum(z-1.,0); return np.where(z>1.,1.+.5*d+.6*(1-np.exp(-d/1.2)),z)
def hull(m,w=1.,h=1.,dy=0.,fangs=True,main=.80,sides=True,long=0.):
    """The Night Blade's needle hull and glass, wider or flatter."""
    H=lambda P:[(x*w,(y-.2)*h+.2+dy) for x,y in P]
    keys=[(5.1+long,[(0,.60),(.04,.60),(.09,.66),(.07,.72),(.03,.74),(0,.75)]),(3.3,[(0,.32),(.20,.33),(.46,.60),(.36,.82),(.15,.90),(0,.93)]),(1.2,[(0,.14),(.46,.18),(.98,.64),(.76,1.02),(.36,1.20),(0,1.26)]),(-.8,[(0,.10),(.60,.14),(1.34,.70),(1.04,1.20),(.52,1.52),(0,1.62)]),(-2.6,[(0,.20),(.66,.24),(1.42,.84),(1.10,1.38),(.56,1.66),(0,1.74)]),(-3.7,[(0,.42),(.60,.46),(1.12,.96),(.90,1.40),(.46,1.56),(0,1.60)])]
    loft(m,[(z,H(P)) for z,P in keys],[(CARB,.02),(CARB,-.06),('SIDE',.05),(TOP,.03),('dark',.02)],{2:('hot',.032),1:('cyan',.018),3:('cyan',.020)})
    g=[(2.5,[(.02,.96),(.012,1.02),(0,1.03)]),(1.5,[(.28,1.10),(.20,1.36),(0,1.44)]),(.2,[(.42,1.34),(.30,1.78),(0,1.90)]),(-1.2,[(.40,1.52),(.28,1.92),(0,2.02)]),(-2.7,[(.16,1.66),(.10,1.78),(0,1.82)])]
    loft(m,[(z,H(P)) for z,P in g],[(GLASS,.05),(GLASS,.08)],{0:('hot',.022)},80)
    for x in (-1,1):
        X=lambda a,b,c:A(x*a*w,(b-.2)*h+.2+dy,c)
        if fangs: prism(m,[X(.62,.62,2.2),X(.98,.72,.9),X(1.02,.86,.8),X(.50,.66,5.75+long),X(.40,.58,5.65+long)],.10,'armor',('cyan',(3,4)),.022)
        if sides: thruster(m,X(.98,.88,-3.65),.27,.5,False,'cyan','hot')
        rope(m,[X(.36,.86,3.2),X(.52,.95,2.2),X(.72,1.10,1.0)],.020,'white',n=16)
    if main: thruster(m,(0,(1.05-.2)*h+.2+dy,-3.7),main,.85)
def arc(m,c,R0,R1,z0,z1,a0,a1,face,n=48,edge=None,tz=0.,b=.10):
    """A bevelled piece of a ring round the ship's axis; outer face painted, both rims can glow."""
    S=[(R0,z0+b),(R0,z1-b),(R0+b,z1),(R1-b,z1),(R1,z1-b),(R1,z0+b),(R1-b,z0),(R0+b,z0),(R0,z0+b)]; a=np.linspace(a0,a1,n)[:,None]; c=np.asarray(c,float); cm=((R0+R1)/2,(z0+z1)/2)
    P=lambda r,z,a:c+np.stack([r*np.cos(a),r*np.sin(a),z+tz*np.sin(a)+0*a],-1)
    for i in range(8):
        (r0,q0),(r1,q1)=S[i],S[i+1]; t=np.array([[0.,1.]]); r=r0+(r1-r0)*t; z=q0+(q1-q0)*t; V=P(r,z,a); nr,nz=(r0+r1)/2-cm[0],(q0+q1)/2-cm[1]
        if i%2==0: k=i//2; nr,nz=[(-1,0),(0,1),(1,0),(0,-1)][k]
        out=np.stack([nr*np.cos(a)+0*t,nr*np.sin(a)+0*t,nz+0*a*t],-1); u=(a-a0)/(a1-a0)+0*t; U=at(face,u,t+0*a) if i in (2,4,6) else u_('dark' if i==0 else 'armor',.6+0*u); add(m,V,U,out)
    for g,s in ((a0,-1),(a1,1)): L=P(np.array([s_[0] for s_ in S[:8]]),np.array([s_[1] for s_ in S[:8]]),np.full(8,g)); m.add(np.vstack([L.mean(0),L]),[[0,k+1,(k+1)%8+1] for k in range(8)],u_('dark',np.full(9,.7)),np.broadcast_to(s*A(-np.sin(g),np.cos(g),0),(9,3)))
    for r,z,nm,rad in (edge or ()): rope(m,P(np.full(n,r),np.full(n,z),a[:,0]),rad,nm,n=n*2,sides=8)
def pod(m,c,R,L=2.4,core='cyan',rim='hot'):
    c=A(*c); rev(m,[(.001,L*.62),(R*.30,L*.48),(R*.72,L*.22),(R*1.0,-.02),(R*1.08,-L*.18),(R*1.0,-L*.30)],c,'z','armor',40); ring(m,c+A(0,0,L*.20),R*.76,R*.05,'z',core); thruster(m,c+A(0,0,-L*.26),R,.6,False,core,rim)
def tail(m,x0,y0,x1,y1,s=1.,z=0.,name='armor',th=.10,rects=True):
    for x in (-1,1): X=lambda a,b,c:A(x*a,b,c+z); prism(m,[X(x0,y0,-1.9),X(x0+.12,y0-.02,-3.5),X(x1+.12,y1+.1,-3.5-1.45*s),X(x1,y1,-3.5-.75*s)],th,name,('hot',(3,2)),.034,(SIDE_R if x>0 else SIDE_L) if rects else None)
# ---- A: Black Wing. The body melts into one wide blade of a wing, engines in a row along its back edge
def wing2(m):
    hull(m,1.05,.92,sides=False); tail(m,1.05,1.30,2.15,2.35)
    for x in (-1,1):
        X=lambda a,b,c:A(x*a,b,c)
        prism(m,[X(.95,.66,2.0),X(3.30,.52,-1.9),X(3.45,.52,-2.9),X(2.3,.66,-2.7),X(1.30,.80,-3.3)],.20,'armor',('hot',(0,1)),.036,TOP); prism(m,[X(1.05,.92,.9),X(2.35,.80,-1.6),X(2.2,.86,-2.5),X(1.25,1.02,-2.8)],.10,'dark',('cyan',(0,)),.024)
        prism(m,[X(3.32,.50,-1.75),X(3.50,.50,-2.95),X(3.95,1.35,-3.9),X(3.80,1.30,-3.2)],.09,'dark',('cyan',(3,2)),.028); pod(m,(x*1.95,.95,-2.35),.36,2.2)
def wing3(m):
    hull(m,1.10,.80,main=.66,sides=False,long=.5)
    for x in (-1,1):
        X=lambda a,b,c:A(x*a,b,c); sr=SIDE_R if x>0 else SIDE_L
        prism(m,[X(.60,.62,3.9),X(2.10,.60,.55),X(2.35,.66,-3.0),X(1.30,.78,-3.5),X(1.0,.74,1.2)],.26,'armor',('hot',(0,)),.038,TOP)      # the wing's root runs into the nose
        prism(m,[X(2.05,.60,.62),X(4.30,.86,-2.55),X(4.45,.90,-3.55),X(3.35,.78,-2.75),X(2.30,.66,-3.35)],.20,'armor',('hot',(0,)),.038,TOP); rope(m,[X(4.45,.90,-3.55),X(3.35,.78,-2.75),X(2.30,.66,-3.35)],.026,'cyan',n=30)
        prism(m,[X(.95,1.00,1.9),X(3.10,.98,-1.75),X(2.95,1.04,-2.35),X(1.25,1.18,-2.7)],.09,'dark',('cyan',(0,1)),.026)                                  # a second blade floats above it
        prism(m,[X(4.22,.84,-2.35),X(4.48,.90,-3.60),X(5.00,2.00,-4.75),X(4.86,1.95,-3.95)],.10,'armor',('hot',(3,2)),.034,sr); prism(m,[X(4.25,.80,-2.5),X(4.45,.86,-3.5),X(4.70,.18,-4.0),X(4.62,.20,-3.6)],.08,'dark',('cyan',(2,)),.022)
        pod(m,(x*1.62,.98,-2.75),.46,2.7,'hot','cyan'); pod(m,(x*2.78,.92,-2.45),.32,2.0)
        for i in range(5): prism(m,[X(1.25+.02*i,1.24,-.2-.42*i),X(1.62,1.20,-.45-.42*i),X(1.62,1.20,-.60-.42*i),X(1.25+.02*i,1.24,-.35-.42*i)],.03,'hot' if i%2 else 'cyan')
# ---- B: Halo. The boat threads through a ring drive
def halo(m,c,R,w,wd,k,gap,rot=0.,tz=0.,nm=('cyan','hot'),noz=0):
    for i in range(k):
        a0=rot+i*2*np.pi/k+gap; a1=rot+(i+1)*2*np.pi/k-gap; arc(m,c,R,R+w,-wd/2,wd/2,a0,a1,TOP,edge=((R+w*.98,0.,nm[1],.034),(R+w*.35,-wd/2,nm[0],.03),(R+w*.6,wd/2,nm[1],.022)),tz=tz)
        for q in range(noz):
            g=a0+(a1-a0)*(q+.5)/noz; d=A(np.cos(g),np.sin(g),0); p=A(*c)+d*(R+w*.5)+A(0,0,-wd/2+tz*np.sin(g)); thruster(m,p+A(0,0,.02),w*.34,.26,False,nm[0],nm[1])
    a=np.linspace(0,2*np.pi,90); C=A(*c)+np.stack([(R-.10)*np.cos(a),(R-.10)*np.sin(a),tz*np.sin(a)],-1); rope(m,C,.045,nm[0],n=180)
def strut(m,c,a,r0,R,z0,z1,w=.26):
    d=A(np.cos(a),np.sin(a),0); c=A(*c); prism(m,[c+d*r0+A(0,0,z0+w*2),c+d*(R+.05)+A(0,0,z1+w),c+d*(R+.05)+A(0,0,z1-w),c+d*r0+A(0,0,z0-w)],.12,'armor',('hot',(0,)),.024)
def halo2(m):
    hull(m); c=(0,1.15,-2.7); halo(m,c,2.05,.34,.62,3,.10,np.pi/2)
    for a in (np.pi/2,np.pi/2+2.094,np.pi/2-2.094): strut(m,c,a,.55,2.1,-.2,.0)
    for x in (-1,1): X=lambda a,b,q:A(x*a,b,q); prism(m,[X(1.22,.78,.5),X(2.35,.35,-.5),X(2.45,.35,-1.1),X(1.34,.84,-1.0)],.11,'armor',('hot',(0,1)),.032,TOP)
def halo3(m):
    hull(m,.95,1.,dy=.25,sides=False,main=.86); c=(0,1.30,-2.9); halo(m,c,2.55,.46,.80,5,.13,np.pi/2,.0,noz=2); halo(m,(0,1.20,.15),1.72,.20,.34,3,.22,-np.pi/2,.0,('hot','cyan'))
    for i in range(5): a=np.pi/2+i*2*np.pi/5+np.pi/5; strut(m,c,a,.70,2.6,.5,.0,.30)
    for i in range(3): a=-np.pi/2+i*2*np.pi/3+np.pi/3; strut(m,(0,1.20,.15),a,.75,1.75,.35,.0,.15)
    for i in range(5):                                                      # five blades stand out from the ring, one at every joint
        g=np.pi/2+i*2*np.pi/5
        if np.sin(g)<-.5: continue
        d=A(np.cos(g),np.sin(g),0); s=A(-np.sin(g),np.cos(g),0); P=lambda r,o,z:A(*c)+d*r+s*o+A(0,0,z); prism(m,[P(2.85,0,.75),P(3.95,0,-1.45),P(3.70,0,-1.35),P(2.85,0,-.55)],.16,'armor',('hot',(0,)),.034)
# ---- C: Four Blades. The hull climbs out of the water on blade wings set in an X
def xw(m,g,root,L,ch,sw,dy,k,eng=0.,core='cyan',rim='hot',tip='dark'):
    for x in (-1,1):
        d=A(x*np.cos(g),np.sin(g),0); o=A(x*root[0],root[1]+dy,root[2]); P=lambda r,z:o+d*r+A(0,0,z); prism(m,[P(0,ch*.55),P(L*.55,ch*.25-sw*.45),P(L,-sw),P(L*1.02,-sw-ch*.30),P(L*.5,-ch*.42-sw*.45),P(0,-ch*.55)],.17,'armor',('hot',(0,1)),.036,TOP); rope(m,[P(L*1.02,-sw-ch*.30),P(L*.5,-ch*.42-sw*.45),P(0,-ch*.55)],.024,'cyan',n=30)
        if eng: pod(m,P(L*k,-sw*k-ch*.05),eng,eng*6.4,core,rim)
        n=A(-d[1],d[0],0); e=P(L*.985,-sw-ch*.12); prism(m,[e+n*.50+A(0,0,-.95),e+n*.10+A(0,0,.45),e-n*.10+A(0,0,.45),e-n*.50+A(0,0,-.95),e-n*.10+A(0,0,-.45),e+n*.10+A(0,0,-.45)],.12,tip,('cyan',(0,2)),.026,bev=.92)
def four2(m):
    hull(m,1.,1.,dy=.55); xw(m,.62,(.95,1.20,-2.2),2.3,1.5,1.2,.55,.6); xw(m,-.42,(1.10,.62,-1.6),2.2,1.7,.9,.55,.6)
def four3(m):
    hull(m,.92,1.,dy=.95,sides=False,main=.74,long=.6); xw(m,.66,(.85,1.25,-2.0),3.5,1.8,2.0,.95,.52,.40,'hot','cyan'); xw(m,-.40,(1.0,.60,-1.5),3.1,2.0,1.5,.95,.55,.40,'hot','cyan')
    for x in (-1,1): X=lambda a,b,c:A(x*a,b+.95,c); prism(m,[X(.80,.66,2.9),X(1.75,.60,1.35),X(1.80,.60,1.0),X(.98,.72,1.5)],.08,'armor',('cyan',(0,1)),.024,TOP)     # small wings by the nose
    prism(m,[(0,2.55,-.9),(0,3.55,-3.3),(0,3.45,-3.9),(0,2.50,-3.3)],.12,'armor',('hot',(0,1)),.034,SIDE_R)
ALL=dict(base=(blade,'blade'),wing2=(wing2,'b2'),wing3=(wing3,'b3'),halo2=(halo2,'b2'),halo3=(halo3,'b3'),four2=(four2,'b2'),four3=(four3,'b3'))
def go(n):
    f,th=ALL[n]; m=Mesh(); e=Mesh(); f(m); s='evo'+n; e.add([[0,0,0],[.001,0,0],[0,.001,0]],[[0,1,2]],u_('dark',[.5]*3)); V,N,U,F=m.get(); V=V-A(0,.20,0); N=N.copy(); d=np.maximum(V[:,2]-1.,0); V[:,2]=near(V[:,2]); N[:,2]/=.5+.5*np.exp(-d/1.2); assert not(np.isnan(V).any() or np.isnan(N).any()),n
    for i,(V_,N_,U_,F_) in enumerate(((V,nrm(N),U,F),e.get())):
        with open(f'out/{s}_{i}.bin','wb') as q: np.array([len(V_),len(F_)],'<i4').tofile(q); np.hstack([V_,N_,U_]).astype('<f4').tofile(q); F_.astype('<i4').tofile(q)
    paint(s,th); print(s,len(F),V.min(0).round(2),V.max(0).round(2),flush=True)
if __name__=='__main__':
    ps=[mp.get_context('fork').Process(target=go,args=(n,)) for n in (sys.argv[1:] or ALL)]; [p.start() for p in ps]; [p.join() for p in ps]; sys.exit(any(p.exitcode for p in ps))
