# Sakura forms, third round (the boat itself changes): sailcloth, fan paper, tempered steel, hilt wrap
from tex2 import *
from tex4 import crest
def big(a,cx,cy,s):                                      # the crest, dyed into the cloth: no shadow under it
    H,W=a.shape[:2]; n=int(s*W); c,m=flower(n,((250,170,196),(236,96,142),(196,34,88),(255,226,232)),np.pi/2,1.,1); x0=int(cx*W)-n//2; y0=int(cy*H)-n//2; q=np.s_[y0:y0+n,x0:x0+n]; a[q]=a[q]*(1-m[...,None])+c*(.80+.20*a[q]/255)*m[...,None]
def bsail():                                             # v 0 is the yard
    W=H=2048; X,v=grid(W,H); n=noise(X*3,v*3,3,3,61)-.5; a=grad(np.clip(v+.10*n,0,1),[(0,(255,248,246)),(.40,(255,236,240)),(.70,(250,190,210)),(1,(222,92,138))]); mk=np.zeros((H,W),'f4')
    P=9; f=(X*P)%1; e=np.minimum(f,1-f); a*=(1-.26*sm(.05,.0,e))[...,None]; a*=(.95+.07*np.sin(f*np.pi))[...,None]; a=mix(a,(206,120,150),sm(.012,.004,np.abs(e-.07))*((v*70)%1>.45)*.8)
    big(a,.5,.43,.60); r=np.random.default_rng(5)
    for i in range(90): x=r.uniform(.03,.97); stampP(a,mk,x,np.clip(.78+.10*np.sin(x*8)+r.normal(0,.07),.6,.96),r.uniform(.016,.034),(PALE,PAL[0],PAL[1])[i%3],r.uniform(0,6.28))
    a=mix(a,(236,180,96),sm(.985,.989,v)+sm(.012,.008,v)); a*=(1+.05*(noise(X*2,v*220,2,220,62,2)-.5))[...,None]; put('bsail',a)
def bfan():                                              # u across the fan, v from the inner edge to the outer
    W,H=4096,1536; X,v=grid(W,H); n=noise(X*4,v*2,4,3,63)-.5; a=grad(np.clip(v+.12*n,0,1),[(0,(196,40,92)),(.18,(240,130,166)),(.42,(254,214,226)),(1,(255,250,248))]); c=noise(X*3,v*5,3,3,64,4); g=sm(.55,.60,c)*(.5+.5*noise(X*12,v*10,12,24,65,2)); a=mix(a,(242,198,112),g*.55)
    mk=np.zeros((H,W),'f4'); bough(a,mk,'w',[(.02,.34),(.16,.46),(.32,.44),(.48,.62),(.66,.60),(.80,.74),(.95,.70)],18,.040,1.0,5,1)
    a=mix(a,(238,184,96),sm(.968,.974,v)); a*=(1+.05*(noise(X*200,v*3,200,3,66,2)-.5))[...,None]; put('bfan',a)
def steel():                                             # u stern to tip, v cutting edge to back
    W,H=4096,512; X,v=grid(W,H); w=.40+.055*np.sin(X*62)+.035*np.sin(X*103+1)+.03*(noise(X*40,v*0,40,1,67,2)-.5); g=noise(X*10,v*40,10,4,68,4)-.5; a=grad(np.clip(v,0,1),[(0,(255,252,253)),(.36,(255,242,247)),(.50,(226,214,226)),(.80,(204,192,208)),(1,(250,244,248))]); d=v-w
    a=mix(a,(255,252,252),sm(.0,-.05,d)*.75); a=mix(a,(255,96,156),sm(.045,.0,np.abs(d))*.95); a*=(1+.16*g*sm(0,.1,d))[...,None]; a=mix(a,(120,84,108),sm(.012,.004,np.abs(v-.74))*.8); mk=np.zeros((H,W),'f4'); r=np.random.default_rng(8)
    for i in range(26): x=r.random()**1.3*.86+.04; stampP(a,mk,x,r.uniform(.60,.90),r.uniform(.012,.020),((236,180,96),)*3 if i%3==0 else PAL[1],r.uniform(0,6.28))
    put('steel',a)
def wrap():
    W=H=512; X,v=grid(W,H); f=np.abs((X*4)%1-.5)+np.abs((v*2)%1-.5); inn=sm(.27,.24,f); peb=.5+.5*np.sin(X*330)*np.sin(v*330); a=np.zeros((H,W,3),'f4')+(196,30,82); tw=.5+.5*np.sin((X*4+v*2)*50); a*=(.72+.34*tw)[...,None]; a=mix(a,a*.45,sm(.32,.27,f)); b=np.zeros((H,W,3),'f4')+(250,240,238); b*=(.80+.20*peb)[...,None]; a=a*(1-inn[...,None])+b*inn[...,None]; put('wrap',a); normal('wrap',(1-inn)*7+tw*1.5+peb*inn)
if __name__=='__main__':
    with ProcessPoolExecutor(4) as e: [x.result() for x in [e.submit(f) for f in (bsail,bfan,steel,wrap)]]
