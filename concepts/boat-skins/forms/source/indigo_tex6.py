# Indigo round 5: parasol paper, nautilus porcelain, one great wave for a sail. Same white, blue, gold and waves as the base boat.
import numpy as np
from PIL import Image, ImageFilter
from concurrent.futures import ThreadPoolExecutor
import importlib.util
sp=importlib.util.spec_from_file_location('t2','/private/tmp/claude-501/s/537337507709/scratchpad/indigo/tex2.py'); t2=importlib.util.module_from_spec(sp); sp.loader.exec_module(t2)
O=t2.O; mix=t2.mix; noise=t2.noise; sm=t2.sm
o=np.array(Image.open(O+'porcelain_albedo.png').convert('RGB').crop((1105,355,1625,690))).astype('f4'); wave=Image.fromarray((np.clip((225-o[...,0])/90,0,1)*(o[...,2]>o[...,0]+30)*255).astype('uint8'))
def big(w,h,b): return wave.resize((w,h),Image.LANCZOS).filter(ImageFilter.GaussianBlur(b)).point(lambda z:min(255,max(0,int((z-70)*2.6))))
GOLD=np.array([236,200,132.]); WHITE=np.array([245,247,251.])
def grad(q,st): return np.stack([np.interp(q,[s[0] for s in st],[s[1][k] for s in st]) for k in range(3)],-1)
def put(n,a,flip=True): a=np.clip(a,0,255).astype('uint8'); Image.fromarray(a[::-1] if flip else a).save(O+n+'.png')   # row 0 of a is v=0
def _p():
    W,H=4096,1024; Y,X=np.mgrid[0:H,0:W].astype('f4'); X/=W; v=Y/H; n=noise(X*6,v,6,3,4)-.5
    a=grad(v+.06*n,[(0,(40,62,150)),(.45,(66,92,182)),(.80,(120,150,216)),(1,(170,192,234))]); k=12; w=W//k; h=int(H*.30); L=Image.new('L',(W,H)); b=big(w,h,1.5).transpose(Image.FLIP_TOP_BOTTOM)
    for i in range(k): L.paste(b,(i*w,int(H*.46)))
    a=mix(a,WHITE*np.ones_like(a),np.array(L).astype('f4')/255); a=mix(a,WHITE*np.ones_like(a),sm(.86,.87,v)+sm(.17,.16,v)); a=mix(a,np.array([74,86,160.])*np.ones_like(a),sm(.012,.006,abs(v-.915))*sm(.0,.02,abs((X*48)%1-.5)-.12))
    a=mix(a,GOLD*np.ones_like(a),np.clip(sm(.972,.976,v)+sm(.008,.005,abs(v-.17))+sm(.006,.003,abs(v-.86)),0,1)); a*=(1+.03*noise(X*6,v,6,80,5,2))[...,None]; put('indigo6_parasol',a)
def _s():
    W,H=4096,1024; Y,X=np.mgrid[0:H,0:W].astype('f4'); X/=W; v=Y/H; s=abs(v-.0); s=np.minimum(s,1-s)*2   # s 0 on the outer ridge, 1 on the inner side
    n=noise(X*8,s,8,3,14)-.5; N=46; ph=X*N+1.5*s**1.6+.22*n; f=abs((ph%1)-.5)*2; wid=.50*(1-s)**.8*sm(.93,.80,s); m=sm(wid+.05,wid-.05,f); m2=sm(.05,.02,abs(f-wid-.17))*sm(.8,.6,s)
    a=WHITE*np.ones((H,W,3),'f4'); a=mix(a,np.array([150,176,226.])*np.ones_like(a),.35*sm(.4,1,s)); a=mix(a,grad(np.clip(s+.3*n,0,1),[(0,(38,58,146)),(.6,(74,100,186)),(1,(140,166,222))]),m); a=mix(a,np.array([74,96,176.])*np.ones_like(a),m2*.8); put('indigo6_shell',a)
def _l():
    W=H=2048; Y,X=np.mgrid[0:H,0:W].astype('f4'); X/=W; v=Y/H; n=noise(X*2,v*2,2,3,24)-.5; a=grad(v+.10*n,[(0,(30,46,132)),(.5,(62,88,180)),(.85,(150,176,228)),(1,(214,226,246))])
    L=Image.new('L',(W,H)); w=W//3; b=big(w-20,int(H*.30),3).transpose(Image.FLIP_TOP_BOTTOM)
    for i in range(3): L.paste(b,(i*w+10,int(H*.52)))
    a=mix(a,WHITE*np.ones_like(a),np.array(L).astype('f4')/255); seam=sm(.004,.002,abs((X*6)%1-.5)/6); a*=(1-.12*seam)[...,None]; a=mix(a,GOLD*np.ones_like(a),sm(.985,.99,v)); put('indigo6_sail',a)

full=np.array(Image.open(O+'porcelain_albedo.png').convert('RGB')).astype('f4'); LN=np.clip((225-full[...,0])/90,0,1)*(full[...,2]>full[...,0]+30)
def fan():   # the base boat's fan picture without its moon: pale at the hub, blue at the rim, a row of waves
    W,H=2048,1024; Y,X=np.mgrid[0:H,0:W].astype('f4'); X/=W; v=Y/H; n=noise(X*4,v,4,3,34)-.5; a=grad(v+.08*n,[(0,(236,241,251)),(.35,(196,208,240)),(.70,(104,128,204)),(1,(58,82,176))])
    L=Image.new('L',(W,H)); w=W//5; b=big(w-6,int(H*.30),2).transpose(Image.FLIP_TOP_BOTTOM)
    for i in range(5): L.paste(b,(i*w,int(H*.52)))
    a=mix(a,WHITE*np.ones_like(a),np.array(L).astype('f4')/255); a=mix(a,WHITE*np.ones_like(a),sm(.007,.004,abs(v-.90))+sm(.004,.002,abs(v-.875))); a=mix(a,GOLD*np.ones_like(a),sm(.968,.974,v)); put('indigo6_fan',a)
def deck():  # indigo boards with a white border that carries the hull's own vine
    W,H=1024,1024; Y,X=np.mgrid[0:H,0:W].astype('f4'); X/=W; v=Y/H; pl=np.floor(X*9); r=np.random.default_rng(4).uniform(.90,1.10,10)[pl.astype(int)]; g=noise(X*9,v*.5,9,8,44,3)-.5
    a=np.array([66,84,170.])*r[...,None]*(1+.16*g)[...,None]; seam=sm(.05,.02,abs((X*9)%1-.5)*-1+.5); a*=(1-.55*seam)[...,None]; s=np.minimum(X,1-X); a=mix(a,WHITE*np.ones_like(a),sm(.150,.147,s))
    vine=np.array(Image.fromarray((LN[196:372,:3000]*255).astype('uint8')).resize((1024,140),Image.LANCZOS)).astype('f4')/255; k=np.zeros((H,W),'f4'); k[:,6:146]=vine.T; k[:,-146:-6]=vine.T[:,::-1]; a=mix(a,np.array([74,86,160.])*np.ones_like(a),k); a=mix(a,GOLD*np.ones_like(a),sm(.006,.003,abs(s-.150))); put('indigo6_deck',a)
def wave_():  # the wave of Wave Ride: deep blue at its foot, white at its lip
    W,H=1024,512; Y,X=np.mgrid[0:H,0:W].astype('f4'); X/=W; v=Y/H; n=noise(X*4,v*2,4,3,54)-.5; a=grad(v+.10*n,[(0,(62,122,204)),(.40,(84,146,218)),(.70,(150,196,238)),(.86,(240,247,253)),(1,(248,250,254))])
    L=Image.new('L',(W,H)); w=W//3; b=big(w-6,int(H*.42),2).transpose(Image.FLIP_TOP_BOTTOM)
    for i in range(3): L.paste(b,(i*w,int(H*.36)))
    a=mix(a,WHITE*np.ones_like(a),np.array(L).astype('f4')/255); put('indigo6_wave',a,False)
with ThreadPoolExecutor(3) as e: [f.result() for f in [e.submit(g) for g in (fan,deck,wave_)]]
