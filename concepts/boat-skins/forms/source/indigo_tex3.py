import numpy as np
from PIL import Image, ImageFilter
import importlib.util
sp=importlib.util.spec_from_file_location('t2','/private/tmp/claude-501/s/537337507709/scratchpad/indigo/tex2.py'); t2=importlib.util.module_from_spec(sp); sp.loader.exec_module(t2)
O=t2.O; mix=t2.mix; noise=t2.noise
old=Image.open(O+'porcelain_albedo.png').convert('RGB').crop((1105,355,1625,690)); o=np.array(old).astype('f4'); ln=Image.fromarray((np.clip((225-o[...,0])/90,0,1)*(o[...,2]>o[...,0]+30)*255).astype('uint8'))
def noren(name,stops,ink,n):
    W,H=2048,1024; Y,X=np.mgrid[0:H,0:W].astype('f4'); X/=W; v=1-Y/H; q=np.clip(v+.10*(noise(X*2,v*2,2,2.5,7)-.5)*2+.05*(noise(X*2,v*.3,2,30,8,2)-.5),0,1)   # v 0 top (rod), 1 bottom
    a=np.stack([np.interp(q,[s[0] for s in stops],[s[1][k] for s in stops]) for k in range(3)],-1)
    w=int(W/n*1.04); h=int(w*335/520); layer=Image.new('L',(W,H),0); big=ln.resize((w,h),Image.LANCZOS).filter(ImageFilter.GaussianBlur(2.2)).point(lambda z:min(255,max(0,int((z-70)*2.6))))
    for i in range(-1,n+1): layer.paste(big,(int(i*W/n),int(H*.20)),big)
    k=np.array(layer).astype('f4')/255*(.80+.2*noise(X*2,v*2,2,26,9,2)); a=mix(a,np.array(ink)*np.ones_like(a),k[::-1]*.95)
    a*=(1+.03*np.sin(X*W*1.5)*np.sin(Y*1.5))[...,None]; Image.fromarray(np.clip(a,0,255).astype('uint8')).save(O+name+'.png')
noren('indigo4_noren',[(0,(14,28,104)),(.5,(24,50,150)),(.85,(60,102,204)),(1,(150,186,240))],(240,246,255),3)
noren('indigo4_norenpale',[(0,(250,251,254)),(.6,(228,237,251)),(1,(140,174,232))],(30,58,156),3)
