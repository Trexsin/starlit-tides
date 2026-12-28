import numpy as np, os
from PIL import Image, ImageDraw, ImageFilter
O='/private/tmp/claude-501/s/537337507709/scratchpad/unity/Assets/_StarlitTides/Generated/BoatSkins/Textures/'
R=np.random.default_rng(4); N=1024; S=2; M=N*S
def lerp(stops,t):
    xs=[s[0] for s in stops]; return np.stack([np.interp(t,xs,[s[1][k] for s in stops]) for k in range(3)],-1)
def grad(stops): return Image.fromarray(np.repeat(lerp(stops,np.linspace(1,0,M))[:,None,:],M,1).astype('uint8'))   # row 0 = v 1
def cracks(im,n,w=5):
    d=ImageDraw.Draw(im)
    for _ in range(n):
        x,y=R.uniform(0,M),R.uniform(M*.15,M*.9); a=R.uniform(0,6.28)
        for b in range(R.integers(1,3)):
            p=[(x,y)]; q=a+b*R.uniform(.7,1.4)
            for _ in range(R.integers(7,15)): q+=R.normal(0,.35); p.append((p[-1][0]+np.cos(q)*M*.028,p[-1][1]+np.sin(q)*M*.028))
            d.line(p,fill=(226,178,92),width=w,joint='curve')
def save(im,name): im.resize((N,N),Image.LANCZOS).save(O+f'indigo2_{name}.png')
# the wave's back: deep glaze to white foam, streaks running up to the crest
def wave(name,stops,light,dark,n):
    im=grad(stops).convert('RGBA'); ov=Image.new('RGBA',(M,M),(0,0,0,0)); d=ImageDraw.Draw(ov); v=np.linspace(0,1,90)
    for k in range(n):
        x0=(k+.5)/n+R.normal(0,.35/n); top=R.uniform(.80,.97); lo=R.uniform(-.02,.25); c=light if k%2 else dark
        x=x0+.012*np.sin(v*5+k*.6)
        pts=[((a%1.0001)*M,(1-(lo+(top-lo)*b))*M) for a,b in zip(x,v)]
        w=max(2,int(M/n*(.40 if k%2 else .20)*R.uniform(.45,1.3)))
        for i in range(len(pts)-1):
          if abs(pts[i][0]-pts[i+1][0])<M*.5:
            ww=max(2,int(w*np.sin(np.pi*(i+4)/(len(pts)+6))**.6)); d.line([pts[i],pts[i+1]],fill=c,width=ww); d.ellipse([pts[i][0]-ww/2,pts[i][1]-ww/2,pts[i][0]+ww/2,pts[i][1]+ww/2],fill=c)
    im=Image.alpha_composite(im,ov).convert('RGB')
    if name=='wave':          # foam: long white fingers running down the back from the crest, each with a blue outline
        d=ImageDraw.Draw(im); nf=15; f=[(R.uniform(.50,.64),R.uniform(.35,.5)) for _ in range(nf)]
        for grow,c in ((14,(24,52,150)),(0,(247,250,255))):
            d.rectangle([0,0,M,(1-.74)*M+grow],fill=c)
            for k,(lo,wd) in enumerate(f):
                for q in np.linspace(0,1,60):
                    v=.76+(lo-.76)*q; r=M/nf*wd*(1-.45*q)+grow; x=(k+.5)/nf*M+np.sin(q*3+k)*M*.012
                    for o in (-M,0,M): d.ellipse([x+o-r,(1-v)*M-r,x+o+r,(1-v)*M+r],fill=c)
        for k in range(26):
            x,v=R.uniform(0,1)*M,R.uniform(.80,.97); r=M*R.uniform(.012,.026); d.arc([x-r,(1-v)*M-r,x+r,(1-v)*M+r],150,400,fill=(96,140,220),width=9)
    cracks(im,3); save(im,name)
wave('wave',[(0,(16,34,112)),(.42,(22,52,150)),(.68,(40,84,190)),(.84,(98,148,226)),(.93,(238,245,255)),(1,(250,252,255))],(196,218,250,225),(12,24,90,225),22)
wave('wavein',[(0,(96,140,220)),(.5,(168,198,242)),(.85,(232,241,254)),(1,(252,253,255))],(250,252,255,240),(48,86,186,220),26)
# koi scales with blue patches
yy,xx=np.mgrid[0:M,0:M]/M; nx,ny=16,14
best=np.zeros((M,M,3)); done=np.zeros((M,M),bool)
def noise(x,y): return np.sin(x*6.28+1.1+1.6*np.sin(y*6.28))+.8*np.sin(x*12.57-y*6.28+2)+.6*np.sin(y*12.57+.4+np.sin(x*6.28))
for j in range(ny+2):           # lower rows lie under the row above
    cy=1-(j-.0)/ny; off=.5*(j%2)
    gx=(xx*nx-off); ix=np.round(gx); dx=(gx-ix); r=np.sqrt((dx/.60)**2+((yy-cy)*ny/1.18)**2); inside=(r<1)&(yy<cy+.0+1.2/ny)&~done
    cxn=((ix+off)/nx)%1; pat=noise(cxn,np.full_like(cxn,cy))>.55
    base=np.where(pat[...,None],np.array([30,62,166.]),np.array([246,249,255.])); edge=np.where(pat[...,None],np.array([150,186,242.]),np.array([52,92,190.]))
    k=np.clip((r-.80)/.06,0,1)[...,None]; shade=np.clip(1-(r[...,None]*.12),.8,1)
    best=np.where(inside[...,None],(base*(1-k)+edge*k)*shade,best); done|=inside
im=Image.fromarray(np.clip(best,0,255).astype('uint8')).filter(ImageFilter.GaussianBlur(1.2)); cracks(im,4); save(im,'scale')
# the head: white glaze with soft blue patches
n=noise(xx,yy*.8+.2); k=1/(1+np.exp(-(n-.75)*9)); a=np.array([247,250,255.])*(1-k[...,None])+np.array([34,66,172.])*k[...,None]
im=Image.fromarray(a.astype('uint8')); cracks(im,5); save(im,'head')
# fins: rays
im=grad([(0,(22,46,140)),(.45,(66,110,208)),(.8,(176,204,246)),(1,(246,250,255))]); d=ImageDraw.Draw(im)
for i in range(29): x=(i+.5)/29*M; d.line([(x,M),(x,M*.03)],fill=(232,241,255) if i%2 else (18,38,124),width=12 if i%2 else 9)
save(im.filter(ImageFilter.GaussianBlur(2)),'fin')
# fans: the game's own fan painting without its moon and stars; and a pale one
f=np.array(Image.open(O+'fan_albedo.png').convert('RGB')).astype(float); b=f.copy()
for y in range(22,275): b[y]=np.median(f[y],0)+(f[y]-np.median(f[y],0))*0
b[275:330]=f[275:330]; 
import math
b*=np.array([.80,.88,1.0]); im=Image.fromarray(b.astype('uint8')).resize((M,M),Image.LANCZOS); d=ImageDraw.Draw(im)
def seig(d,y0,y1,rows,n,cols):
    d.rectangle([0,0,M,M],fill=cols[0][0]); r0=M/n*.5
    for j in range(-2,int((y1-y0)/(r0*.5))+3):
        cy=y0+r0*.5*j+r0
        for i in range(-1,n+1):
            cx=(i+.5*(j%2)+.5)*M/n
            for q,c in zip((1,.74,.48),cols): r=r0*q; d.ellipse([cx-r,cy-r,cx+r,cy+r],fill=c[0],outline=c[1],width=6)
top=im.crop((0,0,M,int(M*.02))); band=Image.new('RGB',(M,M)); bd=ImageDraw.Draw(band); seig(bd,M*.0,M*.26,5,16,[((38,74,176),(214,228,252)),((58,98,200),(214,228,252)),((92,134,222),(236,244,255))])
im.paste(band.crop((0,int(M*.03),M,int(M*.2))),(0,int(M*.03))); d.rectangle([0,M*.2,M,M*.212],fill=(230,186,100)); save(im,'fan')
im=grad([(0,(250,252,255)),(1,(236,243,254))]); band=Image.new('RGB',(M,M)); bd=ImageDraw.Draw(band); seig(bd,0,M*.5,9,16,[((248,251,255),(48,88,190)),((248,251,255),(86,126,214)),((222,234,252),(48,88,190))])
im.paste(band.crop((0,int(M*.03),M,int(M*.42))),(0,int(M*.03))); d=ImageDraw.Draw(im); d.rectangle([0,0,M,M*.03],fill=(230,186,100)); d.rectangle([0,M*.42,M,M*.432],fill=(230,186,100)); save(im,'fanpale')
s=Image.new('RGB',(7*300,300)); [s.paste(Image.open(O+f'indigo2_{x}.png').resize((300,300)),(i*300,0)) for i,x in enumerate('wave wavein scale head fin fan fanpale'.split())]; s.save('/private/tmp/claude-501/s/537337507709/scratchpad/indigo/tex.png')
