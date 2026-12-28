# Sakura Drift, second round: four palettes (w white, d dark wood, r rose and gold, n night), each with a hull, an inlaid hull, a covered deck, planks and silk.
import sys, numpy as np
sys.path.insert(0,'/private/tmp/claude-501/s/537337507709/scratchpad/sakura'); from tex import *
from tex import noise, grid, grad, mix, sm, put, normal, flower, PAL, petal
GOLD=((255,226,160),(232,180,96),(186,120,52),(120,64,30)); LIL=((255,232,246),(246,188,226),(206,112,178),(255,214,150)); DEEP=((250,176,198),(232,120,156),(186,52,100),(120,20,56)); PALE=((255,240,240),(250,212,218),(224,140,162),(150,44,74))
#        hull: keel -> rim                                                        flowers        bough        gold dust
S={'w':dict(h=[(0,(214,120,150)),(.22,(240,186,202)),(.46,(254,240,242)),(1,(255,248,244))],f=(PAL[1],PAL[2],DEEP),b=(120,76,76),
       deck=((206,168,146),(246,222,202)),silk=[(0,(246,150,182)),(.40,(252,206,220)),(1,(255,244,246))],vein=(236,150,180)),
   'd':dict(h=[(0,(22,11,12)),(.5,(50,26,24)),(1,(86,48,40))],f=(PALE,PAL[0],PAL[1]),b=(196,132,92),
       deck=((82,46,38),(140,88,66)),silk=[(0,(214,82,124)),(.45,(244,158,184)),(1,(255,220,228))],vein=(206,84,126)),
   'r':dict(h=[(0,(52,4,20)),(.45,(112,12,44)),(1,(166,28,68))],f=(GOLD,GOLD,((255,240,200),(246,206,130),(200,140,66),(130,70,30))),b=(214,156,80),
       deck=((74,24,28),(128,52,48)),silk=[(0,(120,6,58)),(.45,(196,44,108)),(1,(246,146,182))],vein=(236,176,96)),
   'n':dict(h=[(0,(14,8,30)),(.5,(38,20,66)),(1,(74,42,108))],f=(LIL,LIL,PAL[0]),b=(150,110,170),
       deck=((62,44,86),(128,94,152)),silk=[(0,(70,34,116)),(.45,(150,84,176)),(1,(250,190,226))],vein=(238,170,226))}
def stampA(a,mk,cx,cy,s,pal,rot,seed,wrap=False):        # flower with a soft shadow under it; mk collects its relief
    H,W=a.shape[:2]; n=int(s*W); c,m=flower(max(48,n),pal,rot,1.,seed); x0=int(cx*W)-c.shape[1]//2; y0=int(cy*H)-c.shape[0]//2
    for dx,dy,sh in ((n//14,-n//14,1),(0,0,0)):
        ys=np.arange(max(0,y0+dy),min(H,y0+dy+c.shape[0])); xs=np.arange(x0+dx,x0+dx+c.shape[1]); ok=(xs>=0)&(xs<W); xx=xs[ok]; yy=ys-(y0+dy); mm=m[np.ix_(yy,np.where(ok)[0])]; I=np.ix_(ys,xx)
        if sh: a[I]=a[I]*(1-.38*mm[...,None])
        else: a[I]=a[I]*(1-mm[...,None])+c[np.ix_(yy,np.where(ok)[0])]*mm[...,None]; mk[I]=np.maximum(mk[I]*(1-mm),mm*(.6+.4*np.clip(c[np.ix_(yy,np.where(ok)[0])].mean(-1)/255,0,1)))
def stampP(a,mk,cx,cy,s,pal,rot):                         # one loose petal
    H,W=a.shape[:2]; n=max(16,int(s*W)); y,x=np.mgrid[-1:1:n*1j,-1:1:n*1j].astype('f4'); px=x*np.cos(rot)+y*np.sin(rot); py=-x*np.sin(rot)+y*np.cos(rot); m,t,e=petal((px+.95)/1.9,py*.62,1.,.5); c=grad(t,[(0,pal[2]),(.4,pal[1]),(1,pal[0])]); x0=int(cx*W)-n//2; y0=int(cy*H)-n//2
    if x0<0 or y0<0 or x0+n>W or y0+n>H: return
    s_=np.s_[y0:y0+n,x0:x0+n]; a[s_]=a[s_]*(1-m[...,None])+c*m[...,None]; mk[s_]=np.maximum(mk[s_],m*.6)
def base(p,W,H,rows,seed=3):
    X,v=grid(W,H); q=S[p]; a=0; h=np.zeros((H,W),'f4'); n=noise(X*4,v,4,3,seed)-.5; a=grad(np.clip(v+.08*n,0,1),q['h'])
    if p in 'd':
        r=noise(X*3,v*rows*1.4+np.floor(v*rows)*3.7,3,5,seed+4,4); ring=.5+.5*np.sin((r*7+v*rows*2)*6.28); fine=noise(X*6,v*220,6,6,seed+5,2)-.5; a*=(.80+.34*ring*.55+.34*fine)[...,None]; h+=ring*.5+fine
    if p=='w': s=noise(X*5,v*3,5,3,seed+7,4); a=mix(a,(255,214,226),sm(.52,.70,s)*.35); a=mix(a,(222,232,252),sm(.48,.30,s)*.30)      # mother of pearl
    if p=='n': s=noise(X*5,v*3,5,3,seed+7,4); a=mix(a,(112,60,140),sm(.5,.75,s)*.35)
    f=v*rows; e=np.abs(f-np.round(f)); g=(np.round(f)>0)&(np.round(f)<rows); a=mix(a,a*np.array([.93,.74,.80]) if p=='w' else a*.6,sm(.045,.0,e)*g); h+=(f-np.floor(f))*2.2                          # overlapping strakes
    if p in 'rn':                                                            # powdered gold (or starlight) thickening to the rim and the ends
        r=np.random.default_rng(seed+9); d=np.zeros((H,W),'f4'); k=9000; xs=r.random(k); xs=np.where(r.random(k)<.6,np.abs(r.normal(0,.12,k))%1,xs); ys=1-np.abs(r.normal(0,.22,k)); ok=(ys>0); ix=(xs*W).astype(int)%W; iy=np.clip(ys*H,0,H-2).astype(int); d[iy[ok],ix[ok]]=1; d[iy[ok]+1,ix[ok]]=.6; d[iy[ok],(ix[ok]+1)%W]=.6; a=mix(a,(240,190,110) if p=='r' else (214,176,236),d*.75)
    return X,v,a,h
def hull(p):                                                                # plain hull: petals blowing along it, thick at the stern (x 0), few at the bow
    W,H=4096,1024; X,v,a,h=base(p,W,H,5); mk=np.zeros((H,W),'f4'); r=np.random.default_rng(17); f=S[p]['f']
    for i in range(170):
        x=r.random()**1.7*.92+.03; y=np.clip(.80-.24*x+.10*np.sin(x*11)+r.normal(0,.10),.12,.92); stampP(a,mk,x,y,r.uniform(.010,.019),f[i%3],r.uniform(0,6.28))
    for i in range(9): x=.05+.055*i*(1+.05*i); stampA(a,mk,x,.80-.24*x+.10*np.sin(x*11)+r.normal(0,.05),r.uniform(.026,.040)*(1-.4*x),f[i%3],r.uniform(0,6),i)
    put('hull_'+p,a); normal('hull_'+p,h*1.2+mk*2.)
def bough(a,mk,p,pts,w0,size,dens,seed,ar):
    H,W=a.shape[:2]; r=np.random.default_rng(seed); P=np.array(pts,'f4'); t=np.linspace(0,1,len(P)); T=np.linspace(0,1,500); from numpy import interp
    C=np.stack([interp(T,t,P[:,0]),interp(T,t,P[:,1])],-1); k=np.hanning(61); k/=k.sum(); C=np.stack([np.convolve(np.pad(C[:,i],30,'edge'),k,'valid') for i in (0,1)],-1); from PIL import ImageDraw
    im=Image.new('L',(W,H)); d=ImageDraw.Draw(im); lines=[(C,w0)]; tips=[]
    for i in range(int(7*dens)):
        s=int(500*(i+1)/(7*dens+1)); o=C[s]; g=C[min(499,s+4)]-C[max(0,s-4)]; an=np.arctan2(g[1]*H,g[0]*W)+(1 if i%2 else -1)*r.uniform(.5,1.0); L=r.uniform(.05,.11); u=np.linspace(0,1,40)[:,None]; q=o+u*L*np.array([np.cos(an),np.sin(an)*W/H])+u*u*np.array([0,.02]); lines.append((q,w0*.45)); tips.append(q)
    for q,w in lines:
        for i in range(len(q)-1): z=w*(1-.75*i/len(q))*(1+.18*np.sin(i*.21)); x,y=q[i]*(W,H); d.ellipse([x-z,y-z,x+z,y+z],fill=255)
        d.line([tuple(z*np.array([W,H])) for z in q],fill=255,width=max(2,int(w*.5)))
    m=np.array(im.filter(ImageFilter.GaussianBlur(1))).astype('f4')/255; X,v=grid(W,H); gn=noise(X*20,v*60,20,4,seed,2); a[:]=mix(a,np.array(S[p]['b'])*1.,m); a[:]=a*(1-m*.35*(1-gn))[...,None]; mk[:]=np.maximum(mk,m*.8); f=S[p]['f']; j=0
    for q in tips+[C]:
        n=int((9 if len(q)<100 else 26)*dens); 
        for i in range(n):
            s=len(q)*(.25+.75*r.random()); o=q[min(len(q)-1,int(s))]; j+=1; sz=size*r.uniform(.6,1.25); stampA(a,mk,o[0]+r.normal(0,size*.6),np.clip(o[1]+r.normal(0,size*.6)*W/H,.06,.95),sz,f[j%3],r.uniform(0,6),j)
    for i in range(int(40*dens)): stampP(a,mk,r.uniform(.05,.95),r.uniform(.12,.9),size*r.uniform(.28,.45),f[i%3],r.uniform(0,6.28))
def inlay(p):
    W,H=4096,1024; X,v,a,h=base(p,W,H,1); mk=np.zeros((H,W),'f4'); bough(a,mk,p,[(.0,.30),(.16,.52),(.34,.50),(.50,.68),(.70,.62),(.84,.76)],13,.040,1.1,5,1); a=mix(a,(232,184,104),sm(.006,.003,np.abs(v-.93))*.9); put('inlay_'+p,a); normal('inlay_'+p,mk*5+h*.4)
def top(p):
    W,H=2048,1024; X,v=grid(W,H); q=S[p]; s=noise(X*3,v*2,3,3,91,4); a=np.zeros((H,W,3),'f4')+np.array(q['h'][-1][1]); a=grad(np.clip(.62+.5*(s-.5)+.18*np.cos((v-.5)*6.28)*-1+.1,0,1),q['h'])
    if p=='d': rr=noise(X*2,v*9,2,3,92,4); a*=(.80+.30*(.5+.5*np.sin(rr*40))+.3*(noise(X*4,v*200,4,6,93,2)-.5))[...,None]
    if p in 'rn': r=np.random.default_rng(6); d=(r.random((H,W))>.9975)*1.; d=np.maximum(d,np.roll(d,1,0)*.6); a=mix(a,(240,190,110) if p=='r' else (214,176,236),d*.7)
    mk=np.zeros((H,W),'f4'); bough(a,mk,p,[(.0,.20),(.22,.42),(.45,.40),(.68,.62),(.94,.58)],11,.066,1.0,8,1); put('top_'+p,a); normal('top_'+p,mk*5)
def deck(p): c0,c1=S[p]['deck']; planks('deck_'+p,c0,c1,8,31,.5)
def silk(p):                                                                # u across the petal, v from its base to its edge
    W=H=1024; X,v=grid(W,H); q=S[p]; n=noise(X*2,v*2,2,3,71)-.5; a=grad(np.clip(v+.10*n,0,1),q['silk']); s=X-.5; ve=np.zeros_like(X)
    for k in range(-9,10):
        c=k*.054; ve=np.maximum(ve,sm(.0045,.0008,np.abs(s-c-.004*np.sin(v*9+k)))*sm(1.,.6,v)*.8)
        for sg in (-1,1): f0=.36+.03*(k%3); ve=np.maximum(ve,sm(.0034,.0006,np.abs(s-c-sg*.03*np.clip(v-f0,0,1)**1.2*1.5))*(v>f0)*sm(1.,.75,v)*.5)
    a=mix(a,q['vein'],ve*.55); a*=(1+.05*(noise(X*2,v*150,2,120,72,2)-.5))[...,None]; a=mix(a,(250,206,130) if p in 'rnd' else (255,255,252),sm(.975,.985,v)*.85); put('silk_'+p,a)
if __name__=='__main__':
    J=[(f,p) for f in (hull,inlay,top,deck,silk) for p in (sys.argv[1] if len(sys.argv)>1 else 'wdrn')]
    with ProcessPoolExecutor(5) as e: [x.result() for x in [e.submit(f,p) for f,p in J]]
