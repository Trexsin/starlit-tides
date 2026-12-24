import numpy as np
from PIL import Image
A=lambda *a:np.array(a,float)
def nrm(v): return v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-9)
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)

# ---- bands of the paint atlas: every vertex is (tone 0..1, band, blend between the band's two ramps)
BANDS=['scale','belly','horn','membrane','trim','mane','eye','mouth','skin','fin','claw','spare']
NB=len(BANDS)
def uv(tone,band,f=0.):
    tone=np.clip(tone,0.02,0.98); f=np.clip(f,0,1)
    b=BANDS.index(band); return np.stack(np.broadcast_arrays(tone,1-(b+0.15+0.7*np.asarray(f,float))/NB),-1)

class Mesh:
    def __init__(s): s.V=[];s.N=[];s.U=[];s.F=[];s.n=0
    def add(s,V,F,U,N=None):
        V=np.asarray(V,float);F=np.asarray(F,int).reshape(-1,3)
        fn=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]])
        if N is None:
            N=np.zeros_like(V)
            for i in range(3): np.add.at(N,F[:,i],fn)
            N=nrm(N)
        else:
            bad=(fn*(N[F].sum(1))).sum(1)<0; F=F.copy(); F[bad]=F[bad][:,[0,2,1]]
        s.V.append(V);s.N.append(N);s.U.append(np.broadcast_to(U,(len(V),2)));s.F.append(F+s.n);s.n+=len(V)
    def get(s):
        if not s.V: return np.zeros((0,3)),np.zeros((0,3)),np.zeros((0,2)),np.zeros((0,3),int)
        return np.concatenate(s.V),np.concatenate(s.N),np.concatenate(s.U),np.concatenate(s.F)
    def merge(s,o,M=None,mirror=False):
        V,N,U,F=o.get()
        if len(V)==0: return
        if mirror: V=V*A(-1,1,1);N=N*A(-1,1,1);F=F[:,[0,2,1]]
        if M is not None:
            R,t,k=M; V=(V*k)@R.T+t; N=N@R.T
        s.V.append(V);s.N.append(N);s.U.append(U);s.F.append(F+s.n);s.n+=len(V)
def grid(r,c):
    i=np.arange(r-1)[:,None]*c+np.arange(c-1)[None]; i=i.ravel()
    return np.concatenate([np.stack([i,i+c,i+1],1),np.stack([i+1,i+c,i+c+1],1)])

# ---- curves
def spline(P,n,extra=None):
    """Catmull-Rom through P (centripetal enough), resampled evenly by length; extra columns ride along."""
    P=np.asarray(P,float); d=3
    Q=np.vstack([2*P[0]-P[1],P,2*P[-1]-P[-2]]); out=[]
    for i in range(1,len(Q)-2):
        t=np.linspace(0,1,40,endpoint=False)[:,None]
        a,b,c,e=Q[i-1],Q[i],Q[i+1],Q[i+2]
        out.append(.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-e)*t**2+(-a+3*b-3*c+e)*t**3))
    out=np.vstack(out+[Q[-2][None]]); L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(out[:,:3],axis=0),axis=1))]
    s=np.linspace(0,L[-1],n); return np.stack([np.interp(s,L,out[:,k]) for k in range(out.shape[1])],1),L[-1]
def frames(C,up):
    T=nrm(np.gradient(C,axis=0)); D=np.zeros_like(C); d=up-T[0]*(up@T[0]); D[0]=d/np.linalg.norm(d)
    for i in range(1,len(C)):
        d=D[i-1]-T[i]*(D[i-1]@T[i]); D[i]=d/np.linalg.norm(d)
    return T,D,np.cross(T,D)

def tube(m,P,r,band,tone=lambda u,a:.5,f=lambda u,a:0.,n=24,sides=10,up=A(0,1,0),flat=1.,ring=None):
    """Tapered tube through P; r(u); flat squashes the side axis; ring(u) scales the radius (horn rings)."""
    C,_=spline(P,n); T,D,B=frames(C,up); u=np.linspace(0,1,n)[:,None]; a=np.linspace(0,2*np.pi,sides+1)[None]
    R=r(u)*(1 if ring is None else ring(u)); d=D[:,None]*np.cos(a)[...,None]+B[:,None]*np.sin(a)[...,None]*flat
    V=C[:,None]+d*np.broadcast_to(R,(n,sides+1))[...,None]
    N=nrm(D[:,None]*np.cos(a)[...,None]*flat+B[:,None]*np.sin(a)[...,None])
    uu=np.broadcast_to(u,(n,sides+1)); aa=np.broadcast_to(a,(n,sides+1))
    U=uv(np.broadcast_to(tone(uu,aa),uu.shape),band,np.broadcast_to(f(uu,aa),uu.shape))
    m.add(V.reshape(-1,3),grid(n,sides+1),U.reshape(-1,2),N.reshape(-1,3)); return C

def lock(m,P,w,band,n=12,up=A(0,1,0),thick=.35,f0=0.,tone0=.25,tone1=.95,bulge=.35):
    """A flame-shaped lock of mane / a crest blade: a flat lens-section tube, widest near `bulge`, tapering to a point."""
    r=lambda u:w*np.maximum(.0,np.where(u<bulge,.45+.55*np.sin(np.pi/2*u/bulge),np.cos(np.pi/2*(u-bulge)/(1-bulge))**.85))+.0008
    tube(m,P,r,band,lambda u,a:tone0+(tone1-tone0)*u+.12*np.abs(np.cos(a))-.06,lambda u,a:f0+0*u,max(7,int(n*.72)),6,up,thick)

def cone(m,base,tip,r,band,t0=.35,t1=.95,bend=A(0,0,0),sides=7,n=6,f=0.):
    base=np.asarray(base,float);tip=np.asarray(tip,float); mid=(base+tip)/2+bend
    q=tip-base; up=A(1,0,0) if abs(q[0])<.7*np.linalg.norm(q) else A(0,1,0)
    tube(m,[base,mid,tip],lambda u:r*(1-u)**.8+.0008,band,lambda u,a:t0+(t1-t0)*u,lambda u,a:f+0*u,n,sides,up)

# ---- signed distance sculpting (mirrored in x)
class SDF:
    def __init__(s): s.ops=[]
    def ell(s,c,r,k=.08,rot=None,sub=False): s.ops.append(('e',A(*c),A(*r),k,rot,sub)); return s
    def cap(s,a,b,r1,r2,k=.08,sq=(1,1,1),sub=False): s.ops.append(('c',A(*a),A(*b),r1,r2,k,A(*sq),sub)); return s
    def plane(s,fn,k=.03): s.ops.append(('p',fn,k)); return s     # keep where fn(p)<0
    def __call__(s,P):
        q=np.array(P,float); q[...,0]=np.abs(q[...,0]); d=np.full(q.shape[:-1],9.)
        for o in s.ops:
            if o[0]=='e':
                _,c,r,k,rot,sub=o; p=q-c
                if rot is not None: p=p@rot
                k0=np.linalg.norm(p/r,axis=-1);k1=np.maximum(np.linalg.norm(p/r**2,axis=-1),1e-6); e=k0*(k0-1)/k1
            elif o[0]=='c':
                _,a,b,r1,r2,k,sq,sub=o; p=(q-a)/sq; ba=(b-a)/sq; h=np.clip((p@ba)/(ba@ba),0,1); e=(np.linalg.norm(p-h[...,None]*ba,axis=-1)-(r1+(r2-r1)*h))*sq.min()
            else:
                _,fn,k=o; e=fn(q); h=np.maximum(k-np.abs(d-e),0)/k; d=np.maximum(d,e)+h*h*k*.25; continue
            if sub: e=-e; h=np.maximum(k-np.abs(d-e),0)/k; d=np.maximum(d,e)+h*h*k*.25
            else: h=np.maximum(k-np.abs(d-e),0)/k; d=np.minimum(d,e)-h*h*k*.25
        return d
    def grad(s,P,e=.006):
        return nrm(np.stack([s(P+A(*(e if i==j else 0 for j in range(3))))-s(P-A(*(e if i==j else 0 for j in range(3)))) for i in range(3)],-1))
    def ao(s,P,N,ds=(.03,.07,.15,.28)):
        o=0
        for d in ds: o=o+np.clip(1-s(P+N*d)/d,0,1.5)
        return o/len(ds)                      # 0 open .. 1 buried
    def mesh(s,lo,hi,h):
        """Surface nets."""
        ax=[np.arange(l,u+h,h) for l,u in zip(lo,hi)]; G=np.stack(np.meshgrid(*ax,indexing='ij'),-1); D=s(G); I=D<0; sh=tuple(x-1 for x in D.shape)
        acc=np.zeros(sh+(3,));cnt=np.zeros(sh)
        c=[(i,j,k) for i in(0,1) for j in(0,1) for k in(0,1)]
        sl=lambda o:tuple(slice(o[i],o[i]+sh[i]) for i in range(3))
        for a in c:
            for i in range(3):
                if a[i]==0:
                    b=tuple(1 if j==i else a[j] for j in range(3)); da,db=D[sl(a)],D[sl(b)]; x=(da<0)!=(db<0)
                    t=np.where(x,da/np.where(x,da-db,1),0); p=np.broadcast_to(A(*a),sh+(3,)).copy(); p[...,i]+=t; acc+=p*x[...,None]; cnt+=x
        act=cnt>0; ids=np.full(sh,-1); ids[act]=np.arange(act.sum())
        V=(np.argwhere(act)+acc[act]/cnt[act][:,None])*h+A(*lo); F=[]
        for i in range(3):
            j,k=(i+1)%3,(i+2)%3
            s0=[slice(1,sh[q]) for q in range(3)]; s0[i]=slice(0,sh[i]); a=I[tuple(s0)]; s1=list(s0); s1[i]=slice(1,sh[i]+1); b=I[tuple(s1)]
            w=np.argwhere(a!=b); w[:,j]+=1; w[:,k]+=1; fl=a[a!=b]
            def g(dj,dk): q=w.copy(); q[:,j]-=dj; q[:,k]-=dk; return ids[q[:,0],q[:,1],q[:,2]]
            q0,q1,q2,q3=g(1,1),g(0,1),g(0,0),g(1,0)
            F+= [np.stack([q0,q1,q2],1),np.stack([q0,q2,q3],1)]
        F=np.concatenate(F); F=F[(F>=0).all(1)]
        for _ in range(2): V=V-s.grad(V)*s(V)[:,None]
        return V,F

def scale_plates(m,P,N,Dir,W,L,tone,f,band='scale',lift=.12,ridge=.10,project=None,edge=.0):
    """Overlapping shield scales: P base centres, N normals, Dir tip directions, W widths, L lengths, all per scale."""
    n=len(P); Dir=nrm(Dir-N*(Dir*N).sum(1,keepdims=True)); S=np.cross(N,Dir)
    l=A(0,.38,.72,1.); hw=A(.44,.53,.40,.03); x=A(-1,0,1)
    V=[];T=[]
    for i in range(4):
        for j in range(3):
            up=lift*l[i]**1.3+ridge*(1-abs(x[j]))*(1-.5*l[i])-.05*(1-l[i])
            V.append(P+Dir*(L*l[i])[:,None]+S*(W*hw[i]*x[j])[:,None]+N*(W*up)[:,None]); T.append(tone+(-.26+.42*l[i]**1.2)+.10*(1-abs(x[j]))+edge*(l[i]==1))
    V=np.stack(V,1);T=np.stack(T,1)
    if project is not None:
        h=((V-P[:,None])*N[:,None]).sum(-1); q=(V-N[:,None]*h[...,None]).reshape(-1,3)
        for _ in range(2): q=q-project.grad(q)*project(q)[:,None]
        V=q.reshape(V.shape)+project.grad(q).reshape(V.shape)*h[...,None]
    F=(grid(4,3)[None]+np.arange(n)[:,None,None]*12).reshape(-1,3)
    U=uv(T.ravel(),band,np.repeat(f,12))
    # normals: smooth inside a plate, always facing out
    v=V.reshape(-1,3); fn=np.cross(v[F[:,1]]-v[F[:,0]],v[F[:,2]]-v[F[:,0]]); NN=np.repeat(N,12,0)
    s=np.sign((fn*NN[F[:,0]]).sum(1)); fn*=s[:,None]; F[s<0]=F[s<0][:,[0,2,1]]
    Q=np.zeros_like(v); [np.add.at(Q,F[:,i],fn) for i in range(3)]
    m.add(v,F,U,nrm(nrm(Q)+.25*NN))

def poisson(V,F,N,rad,rng,tries=9000):
    """Points spread over a mesh, at least rad(p) apart."""
    a=np.linalg.norm(np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]),axis=1); i=rng.choice(len(F),tries,p=a/a.sum()); b=rng.dirichlet((1,1,1),tries)
    P=(V[F[i]]*b[...,None]).sum(1); Q=nrm((N[F[i]]*b[...,None]).sum(1)); R=rad(P); keep=[]
    K=np.zeros((0,3));KR=np.zeros(0); ok=R>0
    for j in range(tries):
        if not ok[j]: continue
        if len(K)==0 or (np.linalg.norm(K-P[j],axis=1)>np.minimum(KR,R[j])).all(): keep.append(j);K=np.vstack([K,P[j]]);KR=np.r_[KR,R[j]]
    return P[keep],Q[keep],R[keep]

# ---- paint: ramps -> atlas textures
def hexc(h): h=h.lstrip('#'); return A(*(int(h[i:i+2],16)/255 for i in(0,2,4)))
def atlas(pal,H=24,W=256):
    """pal[band]=dict(a=[colours dark..light],b=[...],metal,smooth,glow=(strength,power))"""
    al=np.zeros((NB*H,W,3));me=np.zeros((NB*H,W,4));em=np.zeros((NB*H,W,3)); x=np.linspace(0,1,W)
    def ramp(cs): cs=np.array([hexc(c) for c in cs]); t=np.linspace(0,1,len(cs)); return np.stack([np.interp(x,t,cs[:,i]) for i in range(3)],1)
    for b,name in enumerate(BANDS):
        p=pal.get(name,pal['scale']); ra,rb=ramp(p['a']),ramp(p.get('b',p['a']))
        f=np.clip((np.arange(H)/(H-1)-.15)/.7,0,1)[:,None,None]; c=ra[None]*(1-f)+rb[None]*f; g=p.get('glow',(0,1))
        al[b*H:b*H+H]=c; me[b*H:b*H+H,:,0]=p.get('metal',0); me[b*H:b*H+H,:,3]=p.get('smooth',.5); em[b*H:b*H+H]=c*(g[0]*x**g[1])[None,:,None]
    return al,me,em

# ---- quick look renderer (point splats)
def look(parts,pal,eye,target,W=900,H=700,fov=30,pts=2600000,bg=(.05,.12,.28),seed=1):
    al,me,em=atlas(pal); al=al**2.2; em=em**2.2 if False else em; V,N,U,F=[np.concatenate(x) if i<3 else None for i,x in enumerate(zip(*[p[:3]+(0,) for p in parts]))]
    off=np.cumsum([0]+[len(p[0]) for p in parts[:-1]]); F=np.concatenate([p[3]+o for p,o in zip(parts,off)])
    rng=np.random.default_rng(seed); e=A(*eye);t=A(*target); f=nrm(t-e); r=nrm(np.cross(A(0,1,0),f)); up=np.cross(f,r); foc=.5*H/np.tan(np.radians(fov/2))
    c=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); ar=np.linalg.norm(c,axis=1); i=rng.choice(len(F),pts,p=ar/ar.sum()); b=rng.random((pts,2)); fl=b.sum(1)>1; b[fl]=1-b[fl]; b=np.c_[b,1-b.sum(1)][...,None]
    P=(V[F[i]]*b).sum(1);n=nrm((N[F[i]]*b).sum(1));u=(U[F[i]]*b).sum(1); q=P-e; z=q@f; x=(W/2+foc*(q@r)/z).astype(int); y=(H/2-foc*(q@up)/z).astype(int)
    ok=(x>=0)&(x<W)&(y>=0)&(y<H)&(z>.1); o=np.argsort(-z[ok]); x,y=x[ok][o],y[ok][o]; n=n[ok][o];u=u[ok][o];P=P[ok][o]
    buf=np.full((H,W),-1); buf[y,x]=np.arange(len(x)); j=buf[buf>=0]
    n=n[j];u=u[j];v=nrm(e-P[j]); n=np.where(((n*v).sum(1)<0)[:,None],-n,n)
    tx=np.clip((u[:,0]*255).astype(int),0,255);ty=np.clip(((1-u[:,1])*al.shape[0]).astype(int),0,al.shape[0]-1); a=al[ty,tx];g=em[ty,tx]**1.6; sm=me[ty,tx,3]
    L=nrm(A(-.45,.75,.5)); dif=np.clip(n@L,0,1)[:,None]*A(1.5,1.35,1.2); amb=(.35+.35*n[:,1:2])*A(.55,.6,1.); h=nrm(L+v); sp=np.clip((n*h).sum(1),0,1)**(8+90*sm**2)*sm*.7
    rim=np.clip(1-(n*v).sum(1),0,1)**3; col=a*(dif+amb)+sp[:,None]*A(1,.95,.9)+rim[:,None]*A(.35,.3,.7)*.5+g
    im=np.ones((H,W,3))*(A(*bg)**2.2); im[buf>=0]=col; im=im/(1+.25*im); im=np.clip(im,0,1)**(1/2.2); return Image.fromarray((im*255).astype(np.uint8))
