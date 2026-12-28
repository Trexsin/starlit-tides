# Sakura forms: moss (petals lying in it) and garden stone
from tex import *
def moss():
    W,H=1024,1024; X,v=grid(W,H); n=noise(X*3,v*3,3,4,5,5); c=noise(X*6,v*6,6,22,6,3); f=noise(X*8,v*8,8,70,7,2); k=np.clip(.10+.55*n+.35*c+.30*(f-.5),0,1)
    a=grad(k,[(0,(18,44,34)),(.45,(48,98,56)),(.75,(104,150,76)),(1,(168,196,112))]); r=np.random.default_rng(3)
    for i in range(70):
        m=int(r.uniform(26,46)); y,x=np.mgrid[-1:1:m*1j,-1:1:m*1j].astype('f4'); t=r.uniform(0,6.28); q,_,_=petal((x*np.cos(t)+y*np.sin(t)+.95)/1.9,(-x*np.sin(t)+y*np.cos(t))*.62,1.,.5); x0,y0=r.integers(0,W-m,2); a[y0:y0+m,x0:x0+m]=mix(a[y0:y0+m,x0:x0+m],PAL[i%2][i%3%2],q)
    put('moss',a); normal('moss',(c*5+f*5+n*4)*1.4)
def stone():
    W,H=1024,512; X,v=grid(W,H); n=noise(X*3,v*2,3,4,15,5); f=noise(X*8,v*4,8,60,16,2); k=np.clip(n*.9+.3*(f-.5),0,1); a=grad(k,[(0,(70,72,88)),(.5,(128,130,144)),(1,(186,186,194))]); a=mix(a,(70,112,66),sm(.55,.72,noise(X*4,v*2,4,5,17,4))*.75); put('stone',a); normal('stone',n*8+f*2)
moss(); stone()
