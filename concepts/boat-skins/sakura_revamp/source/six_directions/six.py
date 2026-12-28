"""Six quick, deliberately unlike directions for the Sakura skin. Rough models to choose from, none of them made of petals."""
import sys,time,multiprocessing as mp
import numpy as np
from PIL import Image
from dk import *
import lacquer as Q
K=2048
C=dict(white=[(236,226,232),(255,250,250)],pearl=[(255,214,226),(255,246,248)],pink=[(226,84,136),(255,176,204)],hot=[(255,60,140),(255,130,190)],red=[(120,10,30),(222,34,54)],crim=[(90,8,34),(176,20,58)],gold=[(196,120,54),(255,214,140)],dark=[(22,14,28),(64,44,70)],char=[(30,30,40),(86,88,104)],roof=[(38,44,66),(98,108,140)],stone=[(92,84,104),(186,176,190)],wood=[(74,30,26),(170,86,60)],bone=[(214,180,150),(255,244,226)],lit=[(255,170,90),(255,226,170)],cloud=[(255,176,206),(255,250,252)],cyan=[(60,220,255),(180,250,255)])
GL=dict(hot=1.,lit=.9,cyan=.9,gold=.22,cloud=.14,white=.12,pearl=.14,pink=.16,red=.12); ME=dict(gold=90,char=70,dark=30); GS=dict(stone=70,cloud=110,roof=150,white=190,wood=150,red=200,bone=170,char=215,dark=225)
NM=list(C); R={n:(i*120+4,4,112,900) for i,n in enumerate(NM)}; WASHI=(0,1024,1020,1020); CREST=(1026,1024,1020,1020)
def at(r,u,v): x,y,w,h=r; return np.stack(np.broadcast_arrays((x+4+np.clip(u,0,1)*(w-8))/K,1-(y+4+np.clip(v,0,1)*(h-8))/K),-1)
def u_(n,t): return at(R[n],.5,np.asarray(t,float))
def paint(s):
    rng=np.random.default_rng(3); a=np.zeros((K,K,3),np.uint8); m=np.zeros((K,K),np.uint8); g=np.full((K,K),200,np.uint8); e=np.zeros((K,K,3),np.uint8)
    for n in NM: x,y,w,h=R[n]; t=np.linspace(0,1,h)[:,None,None]; c=np.array(C[n][0])*(1-t)+np.array(C[n][1])*t; a[y:y+h,x:x+w]=c; e[y:y+h,x:x+w]=c*GL.get(n,.05)*.4; m[y:y+h,x:x+w]=ME.get(n,0); g[y:y+h,x:x+w]=GS.get(n,215)
    F=[Q.sprite('flower',rng) for _ in range(3)]
    for r,bg in ((WASHI,(206,30,66)),(CREST,(250,240,232))):
        x,y,w,h=r; c=Q.Cloth(w,h); c.poly([(0,0),(w,0),(w,h),(0,h)],bg,0,120)
        if r is WASHI:
            yy,xx=np.mgrid[0:h,0:w]; q=np.full((h,w),9.)
            for row in range(-1,24):
                cy=row*46; 
                for col in range(-1,13): cx=col*92+(row%2)*46; d=np.hypot(xx-cx,yy-cy); inn=(d<46)&(yy<=cy); q[inn]=d[inn]
            ln=(np.abs((q%13)-6.5)<1.5)&(q<46)&(q!=9.); im=np.full((h,w,3),bg,np.uint8); im[ln]=(238,150,110); c.ground(im)
            for i in range(34): c.stamp(F[i%3],(rng.uniform(0,w),rng.uniform(0,h)),rng.uniform(56,112),rng.uniform(0,360))
        else:
            t=np.linspace(0,2*np.pi,90); ring=lambda q,col,mt=0:c.poly(np.stack([w/2+np.cos(t)*q,h/2+np.sin(t)*q],-1),col,mt,150,tuple(int(v*.12) for v in col)); ring(505,(250,238,226)); ring(440,(204,30,62)); ring(415,(250,238,226))
            for i in range(5):
                b=-np.pi/2+i*2*np.pi/5; L=[]; 
                for y0,ww in ((.10,.03),(.3,.20),(.55,.34),(.8,.34),(.95,.20),(1.0,.12),(.88,0)): L.append((y0,ww))
                L=L[:-1]+[(.88,0)]+[(p,-q) for p,q in L[:-1][::-1]]; d=np.array([np.cos(b),np.sin(b)]); n=np.array([-d[1],d[0]]); c.poly([np.array([w/2,h/2])+(d*p+n*q)*385 for p,q in L],(214,40,84),0,150,(40,8,16)); c.poly([np.array([w/2,h/2])+(d*(p*.93+.02)+n*q*.80)*385 for p,q in L],(244,120,160),0,150,(60,26,38))
            for i in range(15): b=i*2*np.pi/15; d=np.array([np.cos(b),np.sin(b)])*(110+50*(i%3)); p=np.array([w/2,h/2]); n=np.array([-d[1],d[0]])/np.hypot(*d)*4; c.poly([p+n,p-n,p+d-n,p+d+n],(255,214,140),0); q=t[::6]; c.poly(np.stack([p[0]+d[0]+np.cos(q)*13,p[1]+d[1]+np.sin(q)*13],-1),(255,214,140),0)
        A3,M,G,E=c.out(); a[y:y+h,x:x+w]=A3; m[y:y+h,x:x+w]=M; g[y:y+h,x:x+w]=G; e[y:y+h,x:x+w]=E
    Image.fromarray(a).save(f'out/{s}_albedo.png'); Image.fromarray(np.dstack([m,m*0,m*0,g])).save(f'out/{s}_metal.png'); Image.fromarray(e).save(f'out/{s}_emit.png')
# ---- building blocks
def face(m,P,U,both=True):                           # a flat facet
    P=np.asarray(P,float); n=nrm(np.cross(P[1]-P[0],P[2]-P[0])); F=[[0,i,i+1] for i in range(1,len(P)-1)]; U=np.broadcast_to(U,(len(P),2)); m.add(P,F,U,np.broadcast_to(n,P.shape))
    if both: m.add(P-n*.012,F,U,np.broadcast_to(-n,P.shape))
def box(m,c,s,name,t=(.35,.9),taper=1.,rot=None):
    s=np.asarray(s,float)/2; V=np.array([[x*(taper if y>0 else 1),y,z*(taper if y>0 else 1)] for x in (-1,1) for y in (-1,1) for z in (-1,1)])*s; V=V if rot is None else V@np.asarray(rot).T; V=V+np.asarray(c)
    for q in ((0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)): P=V[list(q)]; n=np.cross(P[1]-P[0],P[2]-P[0]); P=P if n@(P.mean(0)-np.asarray(c))>0 else P[::-1]; face(m,P,u_(name,[t[0] if i in (0,1,4,5) else t[1] for i in (q if n@(V[list(q)].mean(0)-np.asarray(c))>0 else q[::-1])]),False)
def lathe(m,prof,name,c,ax='y',n=36,tone=None,sc=(1,1)):
    P=np.asarray(prof,float); a=np.linspace(0,2*np.pi,n+1)[None]; r,h=P[:,:1],P[:,1:2]; X,Y,Z=r*np.cos(a)*sc[0],h*np.ones_like(a),r*np.sin(a)*sc[1]; V=np.stack([X,Y,Z] if ax=='y' else [X,Z,Y],-1); N=nrm(np.cross(np.gradient(V,axis=0),np.gradient(V,axis=1))); ctr=V.mean(1,keepdims=True); N*=np.sign((N*(V-ctr)).sum(-1).sum()); t=np.linspace(.2,.95,len(P))[:,None]*np.ones_like(a) if tone is None else np.full(X.shape,tone); m.add((V+np.asarray(c)).reshape(-1,3),grid(len(P),n+1),u_(name,t).reshape(-1,2),N.reshape(-1,3))
def ball(m,c,r,name,t0=.35,t1=1.,n=16): e=np.linspace(0,np.pi,n)[:,None]; a=np.linspace(0,2*np.pi,2*n)[None]; d=np.stack([np.sin(e)*np.cos(a),np.cos(e)*np.ones_like(a),np.sin(e)*np.sin(a)],-1); m.add((np.asarray(c)+d*np.asarray(r)).reshape(-1,3),grid(n,2*n),u_(name,t0+(t1-t0)*(d[...,1]*.5+.5)).reshape(-1,2),nrm(d/np.asarray(r)).reshape(-1,3))
def rope(m,P,r,name,t=.7,n=40,sides=8,taper=None,up=A(0,1,0)):
    c0=Mesh(); f=(lambda u:r+0*u) if taper is None else (lambda u:r*taper(u)); tube(c0,P,f,'skin',lambda u,a:0*u,n=n,sides=sides,up=up); V,N,U,F=c0.get(); T=t if np.isscalar(t) else np.repeat(np.linspace(t[0],t[1],n),sides+1); m.add(V,F,u_(name,T*np.ones(len(V))),N)
def hull(m,zf,za,w,sheer,keel,name,rail=None,inner='wood',p=2.2,stern=.0,nz=80,deck=.4,ton=(.25,1.)):
    s=np.linspace(-1,1,nz)[:,None]; z=np.where(s>0,s*zf,-s*za); wd=w*np.maximum(1-np.where(s>0,s,-s*(1-stern))**p,0)**.8+.01; a=np.linspace(-1,1,33)[None]; y0,y1=keel(z),sheer(z); X=wd*np.sign(a)*np.abs(np.sin(a*np.pi/2))**.75; k=np.abs(np.cos(a*np.pi/2))**.8; Y=y1-(y1-y0)*k; V=np.stack([X,Y,z+0*a],-1); N=nrm(np.cross(np.gradient(V,axis=0),np.gradient(V,axis=1))); N*=np.sign((N*(V-A(0,1.,0))).sum()); m.add(V.reshape(-1,3),grid(nz,33),u_(name,ton[0]+(ton[1]-ton[0])*(1-k)+0*z).reshape(-1,2),N.reshape(-1,3))
    I=V*A(.93,1,.985); I[...,1]=np.maximum(I[...,1],(y1-deck*(y1-y0))); m.add(I.reshape(-1,3),grid(nz,33),u_(inner,.45+.2*(1-k)+0*z).reshape(-1,2),np.where((I[...,1]>V[...,1]+1e-6)[...,None],A(0,1,0),-N).reshape(-1,3))
    if rail:
        for i in (0,-1): rope(m,V[::4,i],.05,rail,.8,n=90)
    return V
# ---- the six
def origami(m):
    W=lambda P:np.stack([at(WASHI,(p[2]+4.4)/8.8,(p[1]+abs(p[0])*.6)/4.2) for p in np.asarray(P,float)])
    f=A(0,2.5,4.3);b=A(0,2.5,-4.3);kf=A(0,.0,2.0);kb=A(0,.0,-2.0); top=A(0,3.7,0)
    for x in (-1,1):
        r=A(x*1.75,1.25,0); lo=A(x*.55,.0,0); inn=A(x*1.45,1.22,0)
        for q in ([f,r,kf],[r,lo,kf],[b,r,kb],[r,lo,kb]): face(m,q,W(q))
        for q in ([f,A(x*1.60,1.62,0),r],[b,A(x*1.60,1.62,0),r]): face(m,q,u_('white',[.95,.6,.75]))       # the turned-up brim, white paper
        for e,k in ((f,1),(b,-1)): face(m,[e*A(1,.985,.985),A(x*1.45,1.3,0),A(0,.75,0)],u_('gold',[.95,.6,.3]))
        for k in (1,-1): q=[top,A(x*.95,1.05,0),A(0,1.0,k*2.35)]; face(m,q,W(q))
        face(m,[top+A(0,.02,0),A(x*.30,2.55,0),A(0,2.5,.62)],u_('white',[1,.8,.7])); face(m,[top+A(0,.02,0),A(x*.30,2.55,0),A(0,2.5,-.62)],u_('white',[1,.8,.7]))
        rope(m,[f,A(x*1.60,1.62,0),b],.022,'gold',.9,n=60); rope(m,[f+A(0,0,.0),r*.5+f*.5,r],.012,'gold',.8,n=20)
    face(m,[kf,A(.55,0,0),kb,A(-.55,0,0)],W([kf,A(.55,0,0),kb,A(-.55,0,0)]))
def oni(m):
    rng=np.random.default_rng(1); s=SDF(); s.ell((0,1.75,2.55),(1.02,1.20,.92)).ell((0,1.05,2.95),(.66,.50,.62),.25).ell((.44,1.45,3.10),(.36,.30,.34),.18).cap((.12,2.32,3.30),(.72,2.66,2.95),.17,.12,.12).ell((0,1.72,3.52),(.20,.20,.24),.14).ell((.15,1.60,3.46),(.12,.10,.14),.08).cap((0,1.8,3.35),(0,2.25,3.22),.12,.10,.12).ell((.42,2.10,3.42),(.27,.15,.20),.08,None,True).ell((0,1.02,3.50),(.46,.20,.34),.06,None,True)
    V,F=s.mesh((-1.4,.2,1.3),(1.4,3.2,4.),.045); N=s.grad(V); ao=s.ao(V,N,(.05,.12,.25)); U=np.array(u_('white',1-.75*ao))
    x,y=np.abs(V[:,0]),V[:,1]; fr=V[:,2]>2.5; st=np.zeros(len(V),bool)
    for (a,b0,c0,w) in ((.30,2.52,.95,.075),(.40,1.86,1.0,.07),(.52,1.62,1.0,.06)): st|=(np.abs(y-(b0+.55*(x-a)+.35*(x-a)**2))<w*(1-.5*(x-a)))&(x>a)&(x<c0)
    st|=(np.abs(x-.10-.18*(y-2.4))<.055)&(y>2.42)&(y<2.9); st|=(np.abs(np.hypot(x/.62,(y-1.02)/.36)-1)<.13)&(y<1.6); U[st&fr]=u_('red',.8); U[(np.hypot(x/.50,(y-1.02)/.23)<1)&fr&(V[:,2]<3.62)]=u_('crim',.3); m.add(V,F,U,N)
    for sx in (-1,1):
        ball(m,(sx*.42,2.10,3.24),(.21,.15,.14),'gold',.7,1.); ball(m,(sx*.40,2.09,3.37),(.055,.10,.03),'dark',0,.2)
        rope(m,[(sx*.45,2.75,2.7),(sx*.80,3.25,2.75),(sx*1.02,3.95,2.60),(sx*.86,4.65,2.25)],.24,'gold',(.35,1.),n=40,sides=14,taper=lambda u:(1-u)**.75*(1+.10*np.sin(u*42))+.01)
        rope(m,[(sx*.30,.90,3.42),(sx*.36,1.18,3.62),(sx*.40,1.52,3.66)],.09,'bone',(.4,1.),n=14,taper=lambda u:(1-u)**.7+.02); rope(m,[(sx*.17,1.22,3.60),(sx*.17,1.08,3.66),(sx*.16,.98,3.64)],.06,'bone',(.6,1.),n=10,taper=lambda u:(1-u)**.7+.02)
        for i in range(8): rope(m,[(sx*(.14+.08*i),2.36+.045*i,3.40-.05*i),(sx*(.24+.09*i),2.60+.05*i,3.42-.06*i),(sx*(.40+.10*i),2.72+.07*i,3.24-.06*i)],.045,'dark',.4,n=12,taper=lambda u:(1-u)**.6+.05)
    hull(m,2.6,4.3,1.25,lambda z:1.05+.95*np.clip(-z/4.3,0,1)**2.2,lambda z:.0+.9*np.clip(-z/4.3,0,1)**2.6,'dark','gold','crim',stern=.12)
    for i in range(230):                               # the wild mane is the body of the boat: it pours back over both sides
        g=rng.uniform(-1.75,1.75); r=.95+.15*rng.random(); p=A(np.sin(g)*r,1.85+np.cos(g)*1.05,2.2-.25*rng.random()); L=rng.uniform(3.2,6.3)*(1-.15*abs(g)); o=A(np.sin(g),np.cos(g)*.6,0); yl=.55+1.1*max(0,np.cos(g))+.5*rng.random()
        rope(m,[p,p+A(0,.15,-.25*L)+o*.40,p*A(1.05,0,1)+A(0,yl+.35,-.60*L)+o*.38,p*A(.75,0,1)+A(0,yl+.75+.6*rng.random(),-L)+o*.25*rng.random()],.105,'red' if rng.random()<.78 else 'white',(.35,1.),n=16,sides=6,taper=lambda u:np.sin(np.pi*np.clip(.16+.84*u,0,1))**.7+.01)
def castle(m):
    V=hull(m,4.3,3.9,1.75,lambda z:1.15+.75*np.clip(np.abs(z)/4.2,0,1)**3,lambda z:.05+.5*np.clip(np.abs(z)/4.2,0,1)**3,'stone','stone','stone',p=3.2,stern=.28,deck=.16); rng=np.random.default_rng(2)
    for i in range(330):                               # dressed stone on the ramparts
        a=rng.integers(3,76); b=rng.choice(np.r_[2:12,21:31]); p=V[a,b]; n=nrm(np.cross(V[a+1,b]-V[a-1,b],V[a,b+1]-V[a,b-1])); n=n*np.sign(n@(p-A(0,1,p[2]))+1e-9); s=nrm(np.cross(A(0,1,0),n)); box(m,p,(rng.uniform(.26,.46),rng.uniform(.17,.26),.10),'stone',(.2+.5*rng.random(),.6+.4*rng.random()),.86,np.stack([s,np.cross(n,s),n],1))
    def roof(c,w,d,h,ov,flip=.28):
        n=13; W,D=w/2+ov,d/2+ov; y=np.linspace(0,1,9)[:,None]
        for sx,sz in ((1,0),(-1,0),(0,1),(0,-1)):
            q=np.linspace(-1,1,n)[None]; oX=(W*(1-y)+w*.26*y) if sx else 0; oZ=(D*(1-y)+d*.26*y) if sz else 0; along=((D*(1-y)+d*.26*y) if sx else (W*(1-y)+w*.26*y))*q; up=h*y**1.55+flip*np.abs(q)**4*(1-y)**2.5
            P=np.stack([(sx*oX if sx else along)+0*q,c[1]+up,(sz*oZ if sz else along)+0*q],-1)+A(c[0],0,c[2]); N=nrm(np.cross(np.gradient(P,axis=0),np.gradient(P,axis=1))); N*=np.sign(N[...,1:2].sum()); m.add(P.reshape(-1,3),grid(9,n),u_('roof',.25+.5*y+.22*(np.cos(q*np.pi*12)>0)).reshape(-1,2),N.reshape(-1,3)); m.add((P-A(0,.07,0)).reshape(-1,3),grid(9,n),u_('pink',.6*np.ones((9,n))).reshape(-1,2),-N.reshape(-1,3)); rope(m,P[0],.045,'gold',.8,n=26); 
            for e in (0,-1): rope(m,P[:,e],.05,'roof',.95,n=14)
    y=1.45; dims=[(2.5,3.6,.95),(1.95,2.7,.85),(1.4,1.9,.80),(.95,1.25,.75)]
    for i,(w,d,h) in enumerate(dims):
        c=A(0,y+h/2,-.55); box(m,c,(w,h,d),'white',(.7,1.),.96); box(m,A(0,y+.10,-.55),(w*1.02,.20,d*1.02),'wood',(.3,.5))
        for sx in (-1,1):
            for q in np.linspace(-.34,.34,4 if i<2 else 2): box(m,A(sx*w*.488,y+h*.56,-.55+q*d),(.05,h*.38,d*.11),'lit',(.6,1.)); box(m,A(q*w*.95,y+h*.56,-.55+sx*d*.488),(w*.12,h*.38,.05),'lit',(.6,1.))
        roof((0,y+h*.93,-.55),w,d,.42 if i<3 else .72,.36-.03*i); y+=h+.24
    top=y+.42
    for k in (1,-1): rope(m,[(0,top-.20,-.55+k*.12),(0,top+.02,-.55+k*.38),(0,top+.42,-.55+k*.42),(0,top+.62,-.55+k*.25)],.10,'gold',(.5,1.),n=20,taper=lambda u:(1-u)**.6+.05)
    for sx,zz in ((-1,2.7),(1,2.7)): box(m,(sx*.62,1.75,zz),(.62,.72,.70),'white',(.7,1.)); roof((sx*.62,2.08,zz),.62,.70,.40,.20,.14)
def racer(m):
    P=lambda x,y,z:A(x,y,z); T=lambda n,*t:u_(n,list(t))
    for x in (-1,1):
        nose=P(0,.62,4.6); a=P(x*.62,.78,1.9); b=P(x*1.20,.95,-1.2); c=P(x*1.05,1.25,-3.5); ka=P(0,.16,2.4); kb=P(x*.50,.10,-1.0); kc=P(x*.62,.34,-3.6); ra=P(0,1.02,2.2); rb=P(x*.42,1.72,-.6); rc=P(x*.30,1.85,-2.6); rd=P(x*.42,1.30,-3.7)
        for q,t in (([nose,a,ka],(.9,.6,.3)),([a,kb,ka],(.6,.2,.2)),([a,b,kb],(.7,.8,.2)),([b,kc,kb],(.7,.2,.2)),([b,c,kc],(.8,.8,.2)),([kc,c,rd],(.2,.5,.3)),([kc,rd,P(0,.5,-3.6)],(.2,.3,.2))): face(m,q,T('char',*t))
        for q,t in (([nose,ra,a],(1,.9,.8)),([a,ra,rb],(.8,1.,.9)),([a,rb,b],(.8,.9,.7)),([b,rb,rc],(.7,1.,.9)),([b,rc,c],(.7,.9,.6)),([c,rc,rd],(.6,.9,.5))): face(m,q,T('white',*t))
        face(m,[ra+A(0,.012,0),P(0,1.80,.1),rb+A(0,.01,0)],T('dark',.9,.5,.2)); face(m,[P(0,1.80,.1),P(0,1.98,-1.8),rc,rb],T('dark',.5,.6,.3,.2)); face(m,[P(0,1.98,-1.8),P(0,1.45,-3.7),rd,rc],T('white',1.,.7,.5,.9))
        for q in ([nose,a,b,c],[ka,kb,kc],[rb,rc,rd]): 
            for i in range(len(q)-1): rope(m,[q[i],(q[i]+q[i+1])/2,q[i+1]],.030,'hot',.9,n=6,sides=6)
        # foils carry it clear of the sea, the tail blades steer
        f0=P(x*1.0,.75,.3); f1=P(x*2.35,.02,-.5)
        for q in ([f0,f1,P(x*2.55,.0,-1.3),P(x*1.05,.75,-1.0)],): face(m,q,T('white',.8,1.,.9,.6)); rope(m,[q[0],(q[0]+q[1])/2,q[1]],.035,'hot',.9,n=6)
        face(m,[f1,P(x*2.55,.0,-1.3),P(x*2.6,1.0,-2.1),P(x*2.42,.95,-1.6)],T('hot',.4,.5,1.,.9)); face(m,[P(x*.95,1.35,-2.6),P(x*1.05,1.30,-3.5),P(x*1.65,3.0,-4.7),P(x*1.5,2.9,-4.1)],T('white',.7,.6,.9,1.)); rope(m,[P(x*.95,1.35,-2.6),P(x*1.23,2.12,-3.35),P(x*1.5,2.9,-4.1)],.035,'hot',.9,n=8)
        lathe(m,[(.30,.0),(.36,-.12),(.36,-.75),(.27,-.95)],'char',(x*.55,.92,-3.05),'z',24); lathe(m,[(.27,.0),(.17,.02),(.001,.03)],'hot',(x*.55,.92,-3.93),'z',24,1.); lathe(m,[(.13,.0),(.08,-.7),(.001,-1.5)],'cyan',(x*.55,.92,-3.95),'z',18,.9)
def taiko(m):
    t=np.linspace(-1,1,31); r=1.16+.42*(1-t**2); lathe(m,np.stack([r,t*2.35],-1),'red',(0,1.62,-.3),'z',72)
    for k in (-1,1):
        a=np.linspace(0,2*np.pi,73)[None]; q=np.linspace(0,1,8)[:,None]; X,Y=q*1.20*np.cos(a),q*1.20*np.sin(a); V=np.stack([X,1.62+Y,-.3+k*(2.36+.05*(1-q**2))+0*a],-1); m.add(V.reshape(-1,3),grid(8,73),at(CREST,.5-k*X/2.46,.5-Y/2.46).reshape(-1,2),np.broadcast_to(A(0,0,k),V.shape).reshape(-1,3))
        for i in range(30): b=i*2*np.pi/30; ball(m,(1.245*np.cos(b),1.62+1.245*np.sin(b),-.3+k*2.16),.075,'gold',.5,1.,8)
        th=np.linspace(0,2*np.pi,41); rope(m,np.stack([1.22*np.cos(th),1.62+1.22*np.sin(th),-.3+k*2.37+0*th],-1)[::2],.085,'dark',.6,n=90,up=A(0,0,1))
        for rr,zz in ((1.44,1.25),): rope(m,np.stack([rr*np.cos(th),1.62+rr*np.sin(th),-.3+k*zz+0*th],-1)[::2],.06,'gold',.8,n=90,up=A(0,0,1))
    # the cradle is the boat: a black lacquer hull with flame-carved ends that hold the drum
    hull(m,4.2,3.6,1.62,lambda z:.92+1.5*np.clip(np.abs(z)/4.2,0,1)**3.2,lambda z:.0+1.0*np.clip(np.abs(z)/4.2,0,1)**3.0,'dark','gold','crim',p=2.6,deck=.35)
    for x in (-1,1):
        for i,(zz,h) in enumerate(((2.35,2.2),(1.2,1.2),(0,1.0),(-1.3,1.2),(-2.7,1.9))): rope(m,[(x*1.50*(1 if abs(zz)<2 else .82),.85,zz),(x*(1.95 if abs(zz)<2 else 1.55),1.2+.35*h,zz*1.03),(x*(1.55),1.0+.85*h,zz*1.12),(x*(1.80),1.15+1.15*h,zz*1.22)],.17,'gold' if i%2 else 'crim',(.4,1.),n=26,taper=lambda u:np.sin(np.pi*np.clip(.25+.75*u,0,1))**.6+.02)
    for k in range(9): b=np.pi*(.12+.76*k/8); rope(m,[(1.60*np.cos(b),1.62+1.60*np.sin(b),1.2-.3),(1.66*np.cos(b+.12),1.62+1.66*np.sin(b+.12),-.3),(1.60*np.cos(b),1.62+1.60*np.sin(b),-1.2-.3)],.035,'white',.9,n=14)
def cloud(m):
    rng=np.random.default_rng(6)
    for i in range(46):
        z=rng.uniform(-3.3,3.2); w=1.5*(1-(abs(z)/4.)**2.2); x=rng.uniform(-1,1)*w; r=(.50+.42*rng.random())*(1-.38*abs(z)/3.6); ball(m,(x,.55+.35*rng.random()+.10*abs(x),z),(r*1.1,r*.72,r*1.15),'cloud',.05,1.,18)
    for x in (-1,1):
        for (zz,yy,s,sg) in ((2.9,1.35,.72,1),(1.7,1.0,.60,1),(.5,.95,.66,1),(-.8,1.05,.72,1),(-2.1,1.25,.85,1),(-3.2,1.75,.95,1)):
            g=np.linspace(0,1,40); a=g*4.3*np.pi; rr=s*(.95*(1-g)**1.15+.05); c=A(x*(1.55 if abs(zz)<2 else 1.05),yy,zz); P=np.stack([c[0]+x*.30*g,c[1]+rr*np.sin(a+.6),c[2]+rr*np.cos(a+.6)],-1); rope(m,P[::2],.20*s,'white',(.75,1.),n=110,sides=12,taper=lambda u:(1-.55*u),up=A(1,0,0)); rope(m,P[::2]+A(x*.17*s,0,0),.035,'gold',.95,n=110,sides=6,up=A(1,0,0))
            rope(m,[P[0],P[0]+A(0,-.25*s,-.7*s),P[0]+A(-x*.2,-.35*s,-1.9*s)],.19*s,'pearl',(.9,.4),n=30,sides=10,taper=lambda u:(1-u)**.6+.02)
    for j,(h,l,xx) in enumerate(((3.1,2.6,0),(2.5,2.3,.55),(2.5,2.3,-.55))):   # the tail streams up behind like the clouds on a gold screen
        g=np.linspace(0,1,34); a=g*3.6*np.pi; rr=.72*(1-g)**1.1+.04; c=A(xx,h,-3.9-.2*j); P=np.stack([c[0]+0*g,c[1]+rr*np.sin(a-1.2),c[2]-rr*np.cos(a-1.2)],-1); rope(m,np.vstack([[(xx*1.2,.8,-1.6),(xx*1.2,1.0,-2.9)],P[::2]]),.21,'white' if j==0 else 'pearl',(.6,1.),n=120,sides=12,taper=lambda u:(1-.5*u),up=A(1,0,0)); rope(m,P[::2]+A(.19*(1 if xx>=0 else -1),0,0),.035,'gold',.95,n=90,sides=6,up=A(1,0,0))
    lathe(m,[(.001,.0),(.55,.02),(.80,.16),(.86,.34),(.78,.36),(.5,.22),(.001,.18)],'gold',(0,1.0,.1),'y',48,.8); ball(m,(0,1.75,.1),(.52,.52,.52),'hot',.5,1.,24)
ALL=dict(origami=origami,oni=oni,castle=castle,racer=racer,taiko=taiko,cloud=cloud)
def go(n):
    t=time.time(); m=Mesh(); e=Mesh(); ALL[n](m); s='opt'+n; m.V=[v-A(0,.28,0) for v in m.V]; e.add([[0,0,0],[.001,0,0],[0,.001,0]],[[0,1,2]],u_('dark',.5)); p=[m.get(),e.get()]; V=p[0][0]; assert not (np.isnan(V).any() or np.isnan(p[0][1]).any()),n
    for i,(V,N,U,F) in enumerate(p):
        with open(f'out/{s}_{i}.bin','wb') as f: np.array([len(V),len(F)],'<i4').tofile(f); np.hstack([V,N,U]).astype('<f4').tofile(f); F.astype('<i4').tofile(f)
    paint(s); V=p[0][0]; print(s,len(p[0][3]),V.min(0).round(2),V.max(0).round(2),round(time.time()-t,1),'s',flush=True)
if __name__=='__main__':
    ps=[mp.get_context('fork').Process(target=go,args=(n,)) for n in (sys.argv[1:] or ALL)]; [p.start() for p in ps]; [p.join() for p in ps]; sys.exit(any(p.exitcode for p in ps))
