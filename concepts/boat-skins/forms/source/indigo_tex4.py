# Indigo round 4: silk painted with the boat's own pictures: the hull's waves on white, the fan's waves on its blue.
import numpy as np
from PIL import Image, ImageFilter
import importlib.util
sp=importlib.util.spec_from_file_location('t2','/private/tmp/claude-501/s/537337507709/scratchpad/indigo/tex2.py'); t2=importlib.util.module_from_spec(sp); sp.loader.exec_module(t2)
O=t2.O; mix=t2.mix; noise=t2.noise; sm=t2.sm
W,H=4096,1024; Y,X=np.mgrid[0:H,0:W].astype('f4'); X/=W; v=Y/H   # v 0 where it is sewn, 1 at the hem
old=np.array(Image.open(O+'porcelain_albedo.png').convert('RGB')).astype('f4'); ln=np.clip((225-old[...,0])/90,0,1)*(old[...,2]>old[...,0]+30)
def band(y0,y1,v0,v1):
    h=int((v1-v0)*H); b=np.array(Image.fromarray((ln[y0:y1]*255).astype('uint8')).resize((W,h),Image.LANCZOS)).astype('f4')/255; o=np.zeros((H,W),'f4'); o[int(v0*H):int(v0*H)+h]=b; return o
wav=band(372,668,.27,.72); soft=noise(X*4,v,4,3,7)-.5; thread=noise(X*4,v*.3,4,60,8,2)-.5
def done(name,a): a*=(1+.02*np.sin(X*W*1.5)*np.sin(Y*1.5))[...,None]; Image.fromarray(np.clip(a,0,255).astype('uint8')[::-1]).save(O+name+'.png')
one=np.ones((H,W,3),'f4'); GOLD=np.array([238,204,140.]); INK=np.array([74,86,160.]); BLUE=np.array([84,96,166.])
a=one*np.array([245,247,251.]); a=mix(a,INK*one,wav); a=mix(a,BLUE*one,sm(.76,.86,v+.05*soft+.05*thread)); a=mix(a,GOLD*one,sm(.955,.965,v)); done('indigo5_hull',a)
q=np.clip(v+.10*soft+.06*thread,0,1); st=[(0,(62,98,192)),(.35,(84,120,206)),(.75,(196,210,240)),(1,(238,243,252))]
a=np.stack([np.interp(q,[s[0] for s in st],[s[1][k] for s in st]) for k in range(3)],-1); a=mix(a,np.array([248,251,255.])*one,np.clip(wav*1.1,0,1)*sm(.95,.6,v)); a=mix(a,GOLD*one,sm(.955,.965,v)); done('indigo5_fan',a)
