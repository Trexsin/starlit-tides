# Sakura forms, second round (heritage): the painted robe, woven silk, armour rows laced with silk
from tex2 import *
from tex import noise,grid,grad,mix,sm,put,normal
def crest(a,cx,cy,s):                                    # a family crest: one white flower in a ring
    H,W=a.shape[:2]; n=int(s*W); c,m=flower(n,((255,250,248),(255,240,242),(240,190,206),(226,140,166)),-np.pi/2,1.,1); y,x=np.mgrid[-1:1:n*1j,-1:1:n*1j]; r=np.hypot(x,y); x0=int(cx*W)-n//2; y0=int(cy*H)-n//2
    q=np.s_[y0:y0+n,x0:x0+n]; big=int(n*.74); off=(n-big)//2; ring=sm(.07,.04,np.abs(r-.90)); a[q]=mix(a[q],(255,248,246),ring.astype('f4')); im=np.array(Image.fromarray(np.dstack([c,m*255]).clip(0,255).astype('uint8')).resize((big,big),Image.LANCZOS)).astype('f4'); q=np.s_[y0+off:y0+off+big,x0+off:x0+off+big]; a[q]=mix(a[q],0,np.zeros((big,big)))*(1-im[...,3:]/255)+im[...,:3]*im[...,3:]/255
def robe():                                              # v 0 is the shoulders
    W=H=2048; X,v=grid(W,H); n=noise(X*3,v*3,3,3,81)-.5; a=grad(np.clip(v+.10*n+.06*np.abs(X-.5),0,1),[(0,(255,244,244)),(.26,(252,214,224)),(.52,(238,146,176)),(.78,(198,56,104)),(1,(138,20,66))])
    c=noise(X*2,v*7,2,3,82,4); g=sm(.56,.60,c)*(.45+.55*noise(X*8,v*8,8,30,83,2)); a=mix(a,(240,196,112),g*.62*sm(.10,.3,v))                                  # drifts of gold leaf
    for k in range(9): y=.80+.022*k+.012*np.sin(X*18+k*.8)+.006*np.sin(X*41+k); a=mix(a,(255,232,236),sm(.0022,.0008,np.abs(v-y))*.75)                       # a stream at the hem
    mk=np.zeros((H,W),'f4'); bough(a,mk,'d',[(1.0,.10),(.80,.17),(.66,.30),(.55,.36),(.44,.50),(.42,.64),(.32,.74)],15,.062,1.25,5,1); bough(a,mk,'w',[(.0,.13),(.12,.16),(.22,.26),(.30,.28)],10,.050,.8,8,1)
    r=np.random.default_rng(2)
    for i in range(120): stampP(a,mk,r.uniform(.03,.97),r.uniform(.40,.97),r.uniform(.012,.026),(PALE,PAL[0],PAL[1])[i%3],r.uniform(0,6.28))
    crest(a,.5,.085,.058); crest(a,.245,.16,.050); crest(a,.755,.16,.050); a*=(1+.06*(noise(X*2,v*200,2,200,84,2)-.5))[...,None]; put('robe',a)
def weave():
    W=H=1024; X,v=grid(W,H); a=np.zeros((H,W,3),'f4')+218; mk=np.zeros((H,W),'f4'); q=((255,255,255),(252,250,250),(232,226,228),(214,206,208))
    for j in range(8):
        for i in range(8): stampA(a,mk,(i+.5*(j%2)+.25)/8,(j+.5)/8,.082,q,(i*7+j*3)%6,3)
    a=218+mk[...,None]*37*np.ones(3,'f4')
    a*=(1+.08*(noise(X*2,v*150,2,150,85,2)-.5))[...,None]; a=mix(a,(255,214,130),sm(.982,.988,v)); put('weave',a)
def lames(i,cs):                                          # one row of armour: plate heads, silk lacing, a lacquered foot with a gold line. v 0 is its top
    W,H=2048,256; X,v=grid(W,H); N=56; f=(X*N)%1; g=np.abs(f-.5)*2; r=np.random.default_rng(i); t=r.uniform(-.5,.5,N)[(np.floor(X*N)%N).astype(int)]
    a=grad(np.clip(v,0,1),[(0,(250,240,240)),(1,(226,206,212))]); a*=(1-.45*sm(.80,1.,g))[...,None]; T=N*2; h=(X*T)%1; tw=.5+.5*np.sin((h*1.2+v*13)*6.283); silk=grad(np.clip(.5+.35*tw+.15*t-.55*sm(.62,1.,np.abs(h-.5)*2),0,1),[(0,np.array(cs)*.42),(.55,cs),(1,np.minimum(255,np.array(cs)*1.22+18))]); m=sm(.12,.17,v)*sm(.80,.75,v); a=mix(a,silk,m)
    foot=sm(.80,.82,v); a=mix(a,(250,236,238),foot); a=mix(a,(236,180,92),sm(.035,.02,np.abs(v-.965))); a=mix(a,(236,180,92),sm(.012,.006,np.abs(v-.83)))
    put('lame%d'%i,a); hgt=m*(np.sin(np.pi*h)**.6*5+tw*1.5)+(1-m)*(1-sm(.80,1.,g))*3*(1-foot)+foot*5; normal('lame%d'%i,hgt)
if __name__=='__main__':
    with ProcessPoolExecutor(5) as e: [x.result() for x in [e.submit(robe),e.submit(weave)]+[e.submit(lames,i,c) for i,c in enumerate(((186,26,78),(232,96,142),(248,176,200)))]]
