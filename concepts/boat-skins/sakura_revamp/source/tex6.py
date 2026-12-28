# one great petal (u across, v from its base at the stern to its notched tip at the bow), and the wheel's petals
from tex2 import *
def great():
    W,H=2048,2048; X,v=grid(W,H); n=noise(X*3,v*3,3,3,71)-.5; a=grad(np.clip(v+.10*n+.10*np.abs(X-.5),0,1),[(0,(206,54,106)),(.12,(238,122,160)),(.32,(255,200,216)),(.55,(255,236,241)),(.85,(255,250,250)),(1,(255,226,234))]); s=X-.5; ve=np.zeros_like(X)
    for k in range(-15,16):
        c=k*.032*(.35+.65*np.sin(np.pi*np.clip(v*.9+.08,0,1))); ve=np.maximum(ve,sm(.0030,.0006,np.abs(s-c-.004*np.sin(v*8+k)))*sm(1.,.72,v)*(.9 if k%3==0 else .5))
    a=mix(a,(250,168,196),np.exp(-((v-.97)/.10)**2)*.55+.45*np.clip((np.abs(X-.5)-.36)/.14,0,1)*sm(.4,.8,v))
    a=mix(a,(232,120,160),ve*.40); p=noise(X*4,v*6,4,4,72,3); a=mix(a,(238,228,255),sm(.55,.75,p)*.30); a*=(1+.03*(noise(X*2,v*120,2,120,73,2)-.5))[...,None]; put('great',a); normal('great',-ve*2.2)
if __name__=='__main__': great()
