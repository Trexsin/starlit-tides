"""Three cyberpunk racers: hard-surface bodies, painted panels, neon that really glows."""
import sys,time,multiprocessing as mp
import numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageOps
from dk import *
K=4096; JP='/System/Library/Fonts/ヒラギノ角ゴシック W8.ttc'; EN='/System/Library/Fonts/Supplemental/Impact.ttf'
SIDE_R=(0,0,4096,640); SIDE_L=(0,648,4096,640); TOP=(0,1296,4096,520); CARB=(0,1824,2040,480); GLASS=(2052,1824,2040,480)
SW={n:(i*200+6,2330,188,500) for i,n in enumerate(('hot','cyan','white','dark','metal','chrome','amber','violet','armor','accent','red','rub'))}
def at(r,u,v): x,y,w,h=r; return np.stack(np.broadcast_arrays((x+4+np.clip(u,0,1)*(w-8))/K,1-(y+4+np.clip(v,0,1)*(h-8))/K),-1)
def u_(n,t): return at(SW[n],.5,np.asarray(t,float))
TH=dict(blade=dict(base=(80,80,108),alt=(120,116,150),acc=(255,40,130),acc2=(40,230,255),line=(18,16,28),txt='夜桜',num='07',word='NIGHT BLADE'),
        bike=dict(base=(214,24,62),alt=(236,60,84),acc=(255,70,150),acc2=(70,240,255),line=(70,4,22),txt='桜',num='08',word='SAKURA MOTORS'),
        shard=dict(base=(226,224,238),alt=(196,192,218),acc=(255,50,150),acc2=(120,90,255),line=(96,90,124),txt='零',num='00',word='GHOST UNIT'))
def paint(s,k):
    T=TH[k]; rng=np.random.default_rng(7); A3=Image.new('RGB',(K,K)); M=Image.new('L',(K,K)); G=Image.new('L',(K,K),180); E=Image.new('RGB',(K,K)); dA,dM,dG,dE=[ImageDraw.Draw(q) for q in (A3,M,G,E)]
    def panel(r,seed,text,flip):
        rg=np.random.default_rng(seed); w,h=r[2],r[3]; a=Image.new('RGB',(w,h),T['base']); e=Image.new('RGB',(w,h),tuple(int(c*.05) for c in T['base'])); m=Image.new('L',(w,h),70); g=Image.new('L',(w,h),212); a_,e_,m_,g_=[ImageDraw.Draw(q) for q in (a,e,m,g)]; x=0; cuts=[0]
        while x<w: x+=int(rg.uniform(150,420)); cuts.append(min(x,w))
        for i in range(len(cuts)-1):
            x0,x1=cuts[i],cuts[i+1]; sl=int(rg.uniform(-90,90)); P=[(x0,0),(x1,0),(x1+sl,h),(x0+sl,h)]; q=rg.random(); f=rg.uniform(.86,1.12); col=tuple(int(min(255,c*f)) for c in (T['alt'] if q<.30 else T['base']))
            a_.polygon(P,fill=col)
            if q>.86: a_.polygon(P,fill=(24,22,34)); g_.polygon(P,fill=130)
            y=int(h*rg.uniform(.3,.7)); a_.line([(x0,y),(x1,y)],fill=T['line'],width=5); a_.line([(x0,y+5),(x1,y+5)],fill=tuple(min(255,c+50) for c in col),width=2)
            a_.line([P[0],P[3]],fill=T['line'],width=7); a_.line([(P[0][0]+6,0),(P[3][0]+6,h)],fill=tuple(min(255,c+60) for c in col),width=2)
            if rg.random()<.45:
                vx,vy=x0+40,int(h*rg.uniform(.12,.6)); 
                for j in range(5): a_.polygon([(vx+j*22,vy),(vx+j*22+10,vy),(vx+j*22-12,vy+74),(vx+j*22-22,vy+74)],fill=(10,8,16))
            for bx,by in ((x0+22,24),(x1-26,24),(x0+22,h-34),(x1-26,h-34)): a_.ellipse([bx,by,bx+10,by+10],fill=T['line']); a_.ellipse([bx+2,by+2,bx+6,by+6],fill=(180,176,196))
        for i in range(5):                          # light traces, bent like a circuit
            x,y=rg.uniform(0,w*.8),rg.uniform(h*.15,h*.85); P=[(x,y)]
            for j in range(4): x+=rg.uniform(60,260); P.append((x,y)); d=rg.choice([-1,1])*rg.uniform(30,90); x+=abs(d); y=float(np.clip(y+d,14,h-14)); P.append((x,y))
            c=T['acc'] if i%2 else T['acc2']; a_.line(P,fill=c,width=9); e_.line(P,fill=c,width=9); [ (a_.ellipse([q[0]-13,q[1]-13,q[0]+13,q[1]+13],fill=c),e_.ellipse([q[0]-13,q[1]-13,q[0]+13,q[1]+13],fill=c)) for q in (P[0],P[-1])]
        if text:
            def put(t,fn,sz,cx,cy,col,gl=0.):
                f=ImageFont.truetype(fn,sz); b=f.getbbox(t); q=Image.new('L',(b[2]+20,b[3]+20)); ImageDraw.Draw(q).text((10,0),t,font=f,fill=255); q=ImageOps.mirror(q) if flip else q; p=(int(cx-q.width/2),int(cy-q.height/2)); a.paste(col,(p[0],p[1],p[0]+q.width,p[1]+q.height),q); e.paste(tuple(int(c*gl) for c in col),(p[0],p[1],p[0]+q.width,p[1]+q.height),q)
            put(T['txt'],JP,380,w*.47,h*.46,T['acc'],.30); put(T['num'],EN,360,w*.25,h*.48,(250,248,255),.25); put(T['word'],EN,96,w*.66,h*.30,(250,248,255),.25); put('桜 十三 // SK-'+T['num'],JP,58,w*.67,h*.55,T['acc2'],.7)
            hx=int(w*.80)
            for j in range(9): P=[(hx+j*56,h*.72),(hx+j*56+28,h*.72),(hx+j*56-12,h*.86),(hx+j*56-40,h*.86)]; a_.polygon(P,fill=(255,196,40)); e_.polygon(P,fill=(70,50,8))
        for I,Q_ in ((A3,a),(M,m),(G,g),(E,e)): I.paste(Q_,(r[0],r[1]))
    panel(SIDE_R,3,True,False); panel(SIDE_L,3,True,True); panel(TOP,11,False,False)
    x,y,w,h=CARB; yy,xx=np.mgrid[0:h,0:w]; c=(((xx//12+yy//12)%2)*16+22)[...,None]*np.array([1.,.95,1.25]); A3.paste(Image.fromarray(c.astype(np.uint8)),(x,y)); dM.rectangle([x,y,x+w,y+h],fill=60); dG.rectangle([x,y,x+w,y+h],fill=205)
    for i in range(3): yq=y+h*(.3+.2*i); dA.line([(x,yq),(x+w,yq)],fill=T['acc'] if i==1 else (10,8,16),width=6); dE.line([(x,yq),(x+w,yq)],fill=T['acc'] if i==1 else (0,0,0),width=6)
    x,y,w,h=GLASS; t=(np.mgrid[0:h,0:w][1]/w)[...,None]; v=(np.mgrid[0:h,0:w][0]/h)[...,None]; c=np.array(T['acc2'])*(1-t)+np.array(T['acc'])*t; hexy=((np.mgrid[0:h,0:w][0]%24)<2)[...,None]; gl=c*(.10+.32*(1-v)**2+.20*hexy); A3.paste(Image.fromarray(np.clip(c*.22+12,0,255).astype(np.uint8)),(x,y)); E.paste(Image.fromarray(np.clip(gl,0,255).astype(np.uint8)),(x,y)); dG.rectangle([x,y,x+w,y+h],fill=248)
    sw=dict(hot=(T['acc'],1.,0,120),cyan=(T['acc2'],1.,0,120),white=((250,248,255),.9,0,150),dark=((26,24,38),.03,40,190),metal=((104,102,126),.04,120,190),chrome=((226,222,240),.06,200,240),amber=((255,170,50),1.,0,120),violet=((130,80,255),1.,0,120),armor=(T['base'],.05,70,215),accent=(T['alt'],.05,70,215),red=((230,30,60),.10,40,225),rub=((20,18,26),.02,0,120))
    for n,(c,g,me,gs) in sw.items():
        x,y,w,h=SW[n]; t=np.linspace(.55,1.15 if g<.5 else 1.,h)[:,None,None]*np.ones((1,w,1)); im=np.clip(np.array(c)*(t if g<.5 else 1),0,255).astype(np.uint8); A3.paste(Image.fromarray(np.broadcast_to(im,(h,w,3)).copy()),(x,y)); E.paste(tuple(int(q*g) for q in c),(x,y,x+w,y+h)); dM.rectangle([x,y,x+w,y+h],fill=me); dG.rectangle([x,y,x+w,y+h],fill=gs)
    A3.save(f'out/{s}_albedo.png',compress_level=1); E.save(f'out/{s}_emit.png',compress_level=1); z=Image.new('L',(K,K)); Image.merge('RGBA',(M,z,z,G)).save(f'out/{s}_metal.png',compress_level=1)
# ---- building
def herm(zk,Y,z):                                     # shape-keeping cubic through keys (rows by z)
    zk=np.asarray(zk,float); Y=np.asarray(Y,float); o=np.argsort(zk); zk,Y=zk[o],Y[o]; h=np.diff(zk)[:,None]; d=np.diff(Y,axis=0)/h; T=np.zeros_like(Y); T[0],T[-1]=d[0],d[-1]; a,b=d[:-1],d[1:]; w=np.where(a*b>0,2*a*b/np.where(np.abs(a+b)<1e-9,1,a+b),0); T[1:-1]=w; i=np.clip(np.searchsorted(zk,z)-1,0,len(zk)-2); t=((z-zk[i])/h[i,0])[:,None]; H=h[i]
    return (2*t**3-3*t**2+1)*Y[i]+(t**3-2*t**2+t)*H*T[i]+(-2*t**3+3*t**2)*Y[i+1]+(t**3-t**2)*H*T[i+1]
def add(m,V,U,out):
    N=nrm(np.cross(np.gradient(V,axis=0),np.gradient(V,axis=1))); N*=np.sign((N*out).sum()); m.add(V.reshape(-1,3),grid(*V.shape[:2]),U.reshape(-1,2),N.reshape(-1,3))
def loft(m,keys,bands,edges={},n=130,cap=True):
    zs=[k[0] for k in keys]; Z=np.linspace(min(zs),max(zs),n); P=herm(zs,[np.asarray(k[1],float).ravel() for k in keys],Z).reshape(n,-1,2); lo,hi=Z[0],Z[-1]; cy=P[...,1].mean(1)
    for sx in (1,-1):
        for b,(rect,bul) in enumerate(bands):
            q=np.linspace(0,1,7)[None]; p0,p1=P[:,b,None],P[:,b+1,None]; X=p0*(1-q[...,None])+p1*q[...,None]; d=p1-p0; nn=np.stack([d[...,1],-d[...,0]],-1); nn/=np.maximum(np.linalg.norm(nn,axis=-1,keepdims=True),1e-6); X=X+nn*(bul*4*q*(1-q)*np.linalg.norm(d,axis=-1))[...,None]; V=np.stack([sx*X[...,0],X[...,1],Z[:,None]+0*q],-1); u=((Z-lo)/(hi-lo))[:,None]+0*q; r=rect
            if r=='SIDE': r=SIDE_R if sx>0 else SIDE_L; uu=1-u if False else u
            U=u_(r,.35+.5*q+0*u) if isinstance(r,str) else at(r,u,1-q+0*u); add(m,V,U,np.stack([sx*nn[...,0]+0*q,nn[...,1]+0*q,0*u],-1))
        for e,(name,rad) in edges.items(): C=np.stack([sx*P[:,e,0]*1.004,P[:,e,1],Z],-1); rope(m,C[::3],rad,name,n=n)
    if cap:
        for i,dz in ((0,-1),(-1,1)):
            L=np.array([[x,y,Z[i]] for x,y in P[i]]+[[-x,y,Z[i]] for x,y in P[i][::-1]]); c=L.mean(0); V=np.vstack([c,L]); m.add(V,[[0,k,k+1] for k in range(1,len(L))],u_('dark',np.full(len(V),.6)),np.broadcast_to(A(0,0,dz),V.shape))
    return Z,P
def rope(m,P,r,name,t=.8,n=40,sides=8,taper=None,up=A(0,1,0)):
    c=Mesh(); f=(lambda u:r+0*u) if taper is None else (lambda u:r*taper(u)); tube(c,P,f,'skin',lambda u,a:0*u,n=n,sides=sides,up=up); V,N,U,F=c.get(); m.add(V,F,u_(name,np.full(len(V),t)),N)
def prism(m,P,th,name,edge=None,er=.022,rect=None,t=(.4,1.),bev=.82):
    """A bevelled plate: polygon P, thickness th, optional glowing rim."""
    P=np.asarray(P,float); n=nrm(np.cross(P[1]-P[0],P[2]-P[0])); c=P.mean(0); k=len(P); s0=P[:,2].min(); s1=np.ptp(P[:,2])+1e-6; h=P@nrm(np.cross(n,A(0,0,1))+1e-9); 
    for sg in (1,-1):
        I=c+(P-c)*bev+n*sg*th/2; rq=(SIDE_R if (n*sg)[0]>0 else SIDE_L) if rect in (SIDE_R,SIDE_L) else rect; uv_=at(rq,(I[:,2]-s0)/s1,(1-(P[:,1]-P[:,1].min())/(np.ptp(P[:,1])+1e-6)) if np.ptp(P[:,1])>np.ptp(P[:,0]) else (h-h.min())/(np.ptp(h)+1e-6)) if rect else u_(name,np.linspace(t[0],t[1],k)); m.add(I,[[0,i,i+1] for i in range(1,k-1)],uv_,np.broadcast_to(n*sg,I.shape))
        for i in range(k): j=(i+1)%k; Q=np.array([P[i],P[j],I[j],I[i]]); nn=nrm(np.cross(Q[1]-Q[0],Q[2]-Q[0])); nn=nn*np.sign(nn@(Q.mean(0)-c)+1e-9); m.add(Q,[[0,1,2],[0,2,3]],u_(name,[.95,.95,.75,.75]),np.broadcast_to(nn,Q.shape))
    if edge:
        for e in edge[1]: a,b=P[e],P[(e+1)%k]; rope(m,[a,(a+b)/2,b],er,edge[0],n=5,sides=6)
def rev(m,prof,c,ax,name,n=64,t=None,clip=None):       # turn a profile (radius, along) round an axis
    P=np.asarray(prof,float); a=np.linspace(0,2*np.pi,n+1)[None]; r,h=P[:,:1],P[:,1:2]; X=dict(z=lambda:(r*np.cos(a),r*np.sin(a),h+0*a),x=lambda:(h+0*a,r*np.sin(a),r*np.cos(a)),y=lambda:(r*np.cos(a),h+0*a,r*np.sin(a)))[ax](); V=np.stack(X,-1); N=nrm(np.cross(np.gradient(V,axis=0),np.gradient(V,axis=1))); dr,dh=np.gradient(P[:,0]),np.gradient(P[:,1]); ref=np.stack(dict(z=(np.cos(a)*dh[:,None],np.sin(a)*dh[:,None],-dr[:,None]+0*a),x=(-dr[:,None]+0*a,np.sin(a)*dh[:,None],np.cos(a)*dh[:,None]),y=(np.cos(a)*dh[:,None],-dr[:,None]+0*a,np.sin(a)*dh[:,None]))[ax],-1); N=np.where((N*ref).sum(-1,keepdims=True)<0,-N,N); N=N if t is None or t>=0 else -N
    m.add((V+np.asarray(c)).reshape(-1,3),grid(len(P),n+1),u_(name,(np.linspace(.35,1.,len(P))[:,None]+0*a) if t is None else np.full(V.shape[:2],abs(t))).reshape(-1,2),N.reshape(-1,3))
def ring(m,c,R,r,ax,name,n=64,sx=1.,t=.85): b=np.linspace(0,2*np.pi,15); rev(m,np.stack([R+r*np.cos(b),r*sx*np.sin(b)],-1),c,ax,name,n,t)
def thruster(m,c,R,L=.7,iris=True,core='hot',rim='cyan'):
    c=np.asarray(c,float); rev(m,[(R*.80,.25),(R*1.0,.10),(R*1.10,-.12),(R*1.12,-L*.7),(R*1.02,-L),(R*.90,-L*1.02)],c,'z','metal'); rev(m,[(R*.90,-L*1.02),(R*.78,-L*.55),(R*.76,-.05)],c,'z','dark',t=-.7); ring(m,c+A(0,0,-L*1.0),R*.97,R*.045,'z',rim); ring(m,c+A(0,0,-L*.62),R*.80,R*.05,'z',core); ring(m,c+A(0,0,-L*.05),R*1.09,R*.03,'z',core)
    rev(m,[(R*.78,0.),(.001,0.)],c+A(0,0,-L*.30),'z',core,t=.9)
    m.add(*(lambda V:(V,[[0,k,k+1] for k in range(1,41)],u_(core,np.full(42,.9)),np.broadcast_to(A(0,0,-1.),V.shape)))(np.vstack([[0,0,0],np.stack([np.cos(np.linspace(0,2*np.pi,41))*R*.78,np.sin(np.linspace(0,2*np.pi,41))*R*.78,np.zeros(41)],-1)])+c+A(0,0,-L*.31)))
    if iris:                                          # five shutter blades: the blossom hidden in the engine
        for i in range(5):
            b=np.pi/2+i*2*np.pi/5; d=A(np.cos(b),np.sin(b),0); s=A(-np.sin(b),np.cos(b),0); b2=b+np.pi/5; D=A(np.cos(b2),np.sin(b2),0); prism(m,[c+D*R*.24+A(0,0,-L*.45),c+D*R*.80+s*0+nrm(np.cross(D,A(0,0,1)))*R*.17+A(0,0,-L*.45),c+D*R*.80-nrm(np.cross(D,A(0,0,1)))*R*.17+A(0,0,-L*.45)],.05,'dark',(rim,(0,2)),.014)
def spots(m,P,name,r=.05):
    for p in P: rev(m,[(r,0.),(r*.8,-.02),(.001,-.03)],p,'z',name,12)
def blade(m):
    keys=[(5.1,[(0,.60),(.04,.60),(.09,.66),(.07,.72),(.03,.74),(0,.75)]),(3.3,[(0,.32),(.20,.33),(.46,.60),(.36,.82),(.15,.90),(0,.93)]),(1.2,[(0,.14),(.46,.18),(.98,.64),(.76,1.02),(.36,1.20),(0,1.26)]),(-.8,[(0,.10),(.60,.14),(1.34,.70),(1.04,1.20),(.52,1.52),(0,1.62)]),(-2.6,[(0,.20),(.66,.24),(1.42,.84),(1.10,1.38),(.56,1.66),(0,1.74)]),(-3.7,[(0,.42),(.60,.46),(1.12,.96),(.90,1.40),(.46,1.56),(0,1.60)])]
    loft(m,keys,[(CARB,.02),(CARB,-.06),('SIDE',.05),(TOP,.03),('dark',.02)],{2:('hot',.032),1:('cyan',.018),3:('cyan',.020)})
    loft(m,[(2.5,[(.02,.96),(.012,1.02),(0,1.03)]),(1.5,[(.28,1.10),(.20,1.36),(0,1.44)]),(.2,[(.42,1.34),(.30,1.78),(0,1.90)]),(-1.2,[(.40,1.52),(.28,1.92),(0,2.02)]),(-2.7,[(.16,1.66),(.10,1.78),(0,1.82)])],[(GLASS,.05),(GLASS,.08)],{0:('hot',.022)},80)
    for x in (-1,1):
        X=lambda a,b,c:A(x*a,b,c)
        prism(m,[X(.62,.62,2.2),X(.98,.72,.9),X(1.02,.86,.8),X(.50,.66,5.75),X(.40,.58,5.65)],.10,'armor',('cyan',(3,4)),.022)   # split prow: two long fangs beside the needle
        prism(m,[X(1.28,.78,-.2),X(2.55,.20,-1.5),X(2.75,.20,-2.5),X(1.36,.86,-2.2)],.11,'armor',('hot',(0,1)),.032,TOP); prism(m,[X(2.30,.30,-1.45),X(2.50,.30,-2.42),X(2.95,1.05,-3.35),X(2.80,1.0,-2.75)],.10,'dark',('cyan',(2,3)),.026)
        prism(m,[X(.92,1.42,-2.0),X(1.04,1.40,-3.5),X(1.70,3.05,-4.95),X(1.58,2.95,-4.25)],.10,'armor',('hot',(3,2)),.034,SIDE_R if x>0 else SIDE_L)
        for i in range(4): prism(m,[X(1.20-.05*i,.98+.10*i,-2.95),X(1.20-.05*i,1.03+.10*i,-2.95),X(1.26-.05*i,1.03+.10*i,-1.5),X(1.26-.05*i,.98+.10*i,-1.5)],.03,'dark')
        thruster(m,(x*.98,.88,-3.65),.27,.5,False,'cyan','hot'); rope(m,[X(.36,.86,3.2),X(.52,.95,2.2),X(.72,1.10,1.0)],.020,'white',n=16)
        for i in range(6): spots(m,[X(.50+.06*i,1.66-.012*i,-3.0+.0*i)],'amber',.03)
    thruster(m,(0,1.05,-3.7),.80,.85)
def bike(m):
    def S(z,yb,yt,w,mid=.45): h=yt-yb; return (z,[(0,yb),(w*.55,yb+.02),(w,yb+h*mid),(w*.92,yb+h*.72),(w*.46,yt-.02*h),(0,yt)])
    loft(m,[S(3.95,1.72,1.80,.07),S(3.3,2.12,2.40,.36),S(2.6,2.34,2.78,.56),S(1.7,1.98,2.92,.70),S(1.15,.55,2.86,.80,.62),S(.3,.24,2.70,.86,.66),S(-.6,.32,2.20,.74,.66),S(-1.25,1.55,2.12,.56),S(-1.9,2.12,2.42,.46),S(-2.7,2.42,2.70,.36),S(-3.7,2.76,2.92,.10)],[(CARB,.02),('dark',.04),('SIDE',.05),(TOP,.05),('armor',.05)],{2:('hot',.026)},150)
    loft(m,[(2.75,[(.34,2.70),(.22,2.80),(0,2.84)]),(1.9,[(.46,2.84),(.34,3.22),(0,3.34)]),(1.15,[(.44,2.86),(.36,3.42),(0,3.56)]),(1.0,[(.42,2.84),(.34,3.38),(0,3.52)])],[(GLASS,.05),(GLASS,.08)],{0:('cyan',.02)},50)
    prism(m,[(-.30,2.30,-.55),(.30,2.30,-.55),(.34,2.24,-1.2),(.22,2.64,-2.1),(-.22,2.64,-2.1),(-.34,2.24,-1.2)],.16,'rub')
    for zc,yc,R,w in ((2.72,1.02,1.16,.20),(-2.45,1.02,1.22,.40)):
        b=np.linspace(-1,1,15); rev(m,np.stack([R-.16*np.abs(b)**2.6,b*w],-1),(0,yc,zc),'x','rub',88); 
        for sx in (-1,1):
            rev(m,[(R-.16,sx*w),(R-.30,sx*w*.94),(R-.34,sx*w*.70)][::sx],(0,yc,zc),'x','metal',88); ring(m,(sx*w*.98,yc,zc),R-.20,.045,'x','cyan' if zc>0 else 'hot',88); ring(m,(sx*w*.80,yc,zc),R-.36,.022,'x','white',88)
        rev(m,[(R-.34,-w*.7),(R-.34,w*.7)],(0,yc,zc),'x','dark',88,-.6)
        for i in range(26): g=i*2*np.pi/26; d=A(0,np.sin(g),np.cos(g)); s=A(0,np.cos(g),-np.sin(g)); p=A(0,yc,zc)+d*(R-.005); prism(m,[p+A(-w*.5,0,0)-s*.05,p+s*.09,p+A(w*.5,0,0)-s*.05,p+s*.02],.03,'hot' if zc<0 else 'cyan')
    for x in (-1,1):
        X=lambda a,b,c:A(x*a,b,c)
        for a,b,c_ in (((.34,2.25,2.35),(.36,1.55,2.05),(.30,.60,1.95)),): prism(m,[X(.34,2.45,2.2),X(.34,2.40,2.6),X(.30,1.30,2.05),X(.28,.62,2.02),X(.28,.70,1.72),X(.32,1.45,1.70)],.12,'metal',('cyan',(1,2)),.02)   # hubless clamp, front
        prism(m,[X(.66,1.10,-.35),X(.60,.72,-.45),X(.52,.55,-1.70),X(.50,.95,-1.62)],.14,'metal',('hot',(1,)),.022); prism(m,[X(.52,.42,-1.55),X(.52,1.30,-1.40),X(.50,1.20,-1.75),X(.50,.50,-1.85)],.14,'armor')
        prism(m,[X(.88,2.35,1.55),X(.96,1.55,1.75),X(1.02,.72,.75),X(.98,.60,-.35),X(.94,1.45,-.15),X(.90,2.10,.70)],.09,'armor',('hot',(0,1,2)),.026,SIDE_R if x>0 else SIDE_L)   # side fairing
        prism(m,[X(.80,2.62,2.65),X(.42,2.52,3.35),X(.44,2.42,3.35),X(.84,2.44,2.60)],.05,'white'); rope(m,[X(.40,2.90,1.25),X(.82,2.98,1.05),X(1.12,2.88,.80)],.055,'rub',n=16); rope(m,[X(.70,2.98,1.25),X(1.05,3.22,1.25),X(1.25,3.28,1.15)],.03,'metal',n=12); prism(m,[X(1.15,3.36,1.10),X(1.48,3.32,1.0),X(1.46,3.16,1.0),X(1.16,3.20,1.10)],.05,'dark',('hot',(0,)),.014)
        for k,(xx,yy) in enumerate(((.62,1.75),(.70,1.50))): rope(m,[X(.62,.62+.1*k,.2),X(.88,.70+.2*k,-.8),X(xx+.12,yy-.2,-2.0),X(xx,yy+.15,-3.35)],.115,'chrome',n=50,sides=14); rev(m,[(.15,.35),(.16,0),(.14,-.05)],(x*xx,yy+.15,-3.40),'z','metal',24); rev(m,[(.13,0.),(.001,.02)],(x*xx,yy+.15,-3.42),'z','hot',24,-.9)
        prism(m,[X(.34,2.62,-2.6),X(.40,2.60,-3.2),X(.62,3.25,-4.25),X(.52,3.25,-3.85)],.06,'armor',('hot',(3,2)),.024); prism(m,[X(.95,.55,.9),X(1.35,.18,.3),X(1.42,.18,-.9),X(.98,.50,-.6)],.08,'dark',('cyan',(0,1)),.026)
    prism(m,[(-.30,2.80,-3.3),(.30,2.80,-3.3),(.16,2.72,-3.75),(-.16,2.72,-3.75)],.07,'hot'); rope(m,[(-.30,2.42,3.38),(0,2.18,3.86),(.30,2.42,3.38)],.035,'white',n=20)
def shard(m):
    c=A(0,1.15,0); rev(m,[(.001,3.4),(.16,2.6),(.33,1.2),(.40,0),(.36,-1.6),(.24,-2.8),(.001,-3.2)],c,'z','hot',40,.9)
    for z,R in ((1.9,.46),(.9,.58),(-.2,.64),(-1.3,.62),(-2.3,.54)): ring(m,c+A(0,0,z),R,.045,'z','metal'); ring(m,c+A(0,0,z),R+.055,.018,'z','violet')
    def leaf(g,r0,z0,z1,w,h,lift,name='armor',rect=TOP,edge='hot',tw=0.):         # one plate floating off the core, long axis along the ship
        d=A(np.cos(g),np.sin(g),0); s=A(-np.sin(g),np.cos(g),0); P=lambda z,a,o:c+d*(r0+o)+s*a+A(0,0,z); zm=z0+(z1-z0)*.42; prism(m,[P(z0,0,0),P(zm,w*.5,h*.6),P(z1+.35,w*.36,h+lift),P(z1,0,h*1.1+lift),P(z1+.35,-w*.36,h+lift),P(zm,-w*.5,h*.6)],.12,name,(edge,(0,1,4,5)),.024,rect)
    up=np.pi/2
    leaf(up,.30,5.1,.9,.72,.30,0.,rect=None); leaf(up,.62,1.6,-3.3,1.05,.36,.35,edge='violet')
    for x in (0,1):
        f=lambda a:a if x==0 else np.pi-a
        leaf(f(.62),.32,4.6,.6,.80,.32,0.); leaf(f(-.45),.32,4.9,.8,.66,.28,0.,'dark',None,'violet'); leaf(f(.42),.72,1.5,-2.9,1.15,.42,.30); leaf(f(-.62),.60,1.7,-2.6,.95,.30,.10,'dark',None,'violet')
        leaf(f(.05),1.05,.7,-2.4,.62,.45,.55,rect=(SIDE_R,SIDE_L)[x]); 
        sx=1 if x==0 else -1; X=lambda a,b,q:A(sx*a,b,q); prism(m,[X(1.55,1.10,-.3),X(3.05,.35,-1.9),X(3.15,.35,-2.7),X(1.75,1.12,-1.9)],.10,'armor',('hot',(0,1)),.030,TOP); prism(m,[X(3.10,.42,-1.95),X(3.35,1.35,-3.4),X(3.22,.42,-2.75)],.06,'dark',('violet',(0,)),.024)
    # five blades stand open round the drive: seen from behind it is a cherry blossom made of light and steel
    for i in range(5):
        g=up+i*2*np.pi/5; d=A(np.cos(g),np.sin(g),0); s=A(-np.sin(g),np.cos(g),0); P=lambda r,a,z:c+A(0,.12,0)+d*r+s*a+A(0,0,z); prism(m,[P(.62,0,-2.9),P(1.15,.44,-3.35),P(1.72,.36,-3.95),P(1.55,0,-3.8),P(1.72,-.36,-3.95),P(1.15,-.44,-3.35)],.10,'armor',('hot',(0,1,2,3,4,5)),.034); rope(m,[P(.75,0,-3.08),P(1.1,0,-3.36),P(1.42,0,-3.68)],.030,'white',n=10)
    thruster(m,c+A(0,.12,-2.75),.50,.55,False,'hot','violet')
ALL=dict(blade=blade,bike=bike,shard=shard)
PIV=A(1.0,1.41,-2.75); ENG=A(0,1.05,-3.7); DY=A(0,.20,0)
def split():
    """The game's Night Blade: hull, engine shutters and two tail fins as parts of their own, so they can move."""
    global prism
    keep=prism; fins={1:Mesh(),-1:Mesh()}; iris=Mesh(); body=Mesh(); c=ENG; wing={1:Mesh(),-1:Mesh()}; fang={1:Mesh(),-1:Mesh()}; WP=A(1.3,.75,-.7); FP=A(.75,.62,2.0)
    near=lambda V:np.where(V[:,2]>1.,1.+.5*np.maximum(V[:,2]-1.,0)+.6*(1-np.exp(-np.maximum(V[:,2]-1.,0)/1.2)),V[:,2])
    def route(m,P,th,name,*a,**k):
        P=np.asarray(P,float)
        if name=='dark' and np.ptp(P[:,2])<1e-6 and abs(P[0,2]-(c[2]-.85*.45))<1e-6: return keep(iris,P,th,name,*a,**k)
        if name=='armor' and P[:,1].max()>3.0: return keep(fins[1 if P[0,0]>0 else -1],P,th,name,*a,**k)
        if (name=='armor' and np.ptp(P[:,0])>1. and P[:,2].max()<0) or (name=='dark' and np.abs(P[:,0]).max()>2.9): return keep(wing[1 if P[0,0]>0 else -1],P,th,name,*a,**k)
        if name=='armor' and P[:,2].max()>5: return keep(fang[1 if P[0,0]>0 else -1],P,th,name,*a,**k)
        return keep(m,P,th,name,*a,**k)
    prism=route; blade(body); prism=keep
    F1=A(-1,1,1); o=[DY,c+A(0,0,-.85*.45),PIV,PIV*F1,WP,WP*F1,FP,FP*F1]; out=[]
    # The needle used up the length every boat may have and left a small body: draw the nose in, so the whole racer is scaled up.
    for m,p in zip((body,iris,fins[1],fins[-1],wing[1],wing[-1],fang[1],fang[-1]),o):
        V,N,U,F=m.get(); assert len(F)>20 and not np.isnan(V).any() and not np.isnan(N).any(); V=V.copy(); N=N.copy(); d=np.maximum(V[:,2]-1.,0); V[:,2]=near(V); N[:,2]/=.5+.5*np.exp(-d/1.2); q=np.array(p,float); q[2]=near(q[None])[0]; print('at',(q-(0 if m is body else DY)).round(3) if m is not body else 0); out.append((V-q,nrm(N),U,F))
    for i,(V,N,U,F) in enumerate(out):
        with open(f'out/nightblade_{i}.bin','wb') as f: np.array([len(V),len(F)],'<i4').tofile(f); np.hstack([V,N,U]).astype('<f4').tofile(f); F.astype('<i4').tofile(f)
        print('part',i,len(F),V.min(0).round(2),V.max(0).round(2))
    paint('nightblade','blade')
    for k,z in (('_metal',2048),('_emit',2048)): Image.open(f'out/nightblade{k}.png').resize((z,z),Image.BOX).save(f'out/nightblade{k}.png')
def go(n):
    t=time.time(); m=Mesh(); e=Mesh(); ALL[n](m); s='neon'+n; m.V=[v-A(0,.20,0) for v in m.V]; e.add([[0,0,0],[.001,0,0],[0,.001,0]],[[0,1,2]],u_('dark',[.5]*3)); p=[m.get(),e.get()]; V=p[0][0]; assert not (np.isnan(V).any() or np.isnan(p[0][1]).any()),n
    for i,(V,N,U,F) in enumerate(p):
        with open(f'out/{s}_{i}.bin','wb') as f: np.array([len(V),len(F)],'<i4').tofile(f); np.hstack([V,N,U]).astype('<f4').tofile(f); F.astype('<i4').tofile(f)
    paint(s,n); V=p[0][0]; print(s,len(p[0][3]),V.min(0).round(2),V.max(0).round(2),round(time.time()-t,1),'s',flush=True)
if __name__=='__main__' and 'game' in sys.argv: split(); sys.exit()
if __name__=='__main__':
    ps=[mp.get_context('fork').Process(target=go,args=(n,)) for n in (sys.argv[1:] or ALL)]; [p.start() for p in ps]; [p.join() for p in ps]; sys.exit(any(p.exitcode for p in ps))
