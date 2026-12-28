"""The Night Blade's Forms II and III (Black Wing) for the game: parts that move, with their hinges and anchors."""
import evo
from evo import *
DYV=A(0,.20,0)
def shutters(m,c,R,L=.85):
    for i in range(5):
        b2=np.pi/2+i*2*np.pi/5+np.pi/5; D=A(np.cos(b2),np.sin(b2),0); n=nrm(np.cross(D,A(0,0,1))); z=A(0,0,-L*.45); prism(m,[c+D*R*.24+z,c+D*R*.80+n*R*.17+z,c+D*R*.80-n*R*.17+z],.05,'dark',('cyan',(0,2)),.014)
def fangs(M,w,h,long):
    for x,s in ((1,'R'),(-1,'L')): X=lambda a,b,c:A(x*a*w,(b-.2)*h+.2,c); prism(M['Blade '+s],[X(.62,.62,2.2),X(.98,.72,.9),X(1.02,.86,.8),X(.50,.66,5.75+long),X(.40,.58,5.65+long)],.10,'armor',('cyan',(3,4)),.022)
def two():
    M={k:Mesh() for k in 'Part,Shutters,Fin R,Fin L,Wing R,Wing L,Blade R,Blade L,Flap R,Flap L'.split(',')}; m=M['Part']; w,h=1.05,.92; e=(1.05-.2)*h+.2
    hull(m,w,h,fangs=False,sides=False,main=0); thruster(m,(0,e,-3.7),.80,.85,False); shutters(M['Shutters'],A(0,e,-3.7),.80); fangs(M,w,h,0)
    for x,s in ((1,'R'),(-1,'L')):
        X=lambda a,b,c:A(x*a,b,c); sr=SIDE_R if x>0 else SIDE_L
        prism(M['Fin '+s],[X(1.05,1.30,-1.9),X(1.17,1.28,-3.5),X(2.27,2.45,-4.95),X(2.15,2.35,-4.25)],.10,'armor',('hot',(3,2)),.034,sr)
        prism(m,[X(.95,.66,2.0),X(2.08,.59,.12),X(2.12,.62,-2.74),X(1.30,.80,-3.3)],.20,'armor',('hot',(0,)),.036,TOP)
        W=M['Wing '+s]; prism(W,[X(2.04,.59,.18),X(2.90,.52,-1.9),X(3.05,.52,-2.9),X(2.06,.62,-2.72)],.18,'armor',('hot',(0,)),.036,TOP); rope(W,[X(3.03,.53,-2.88),X(2.5,.59,-2.79),X(2.06,.63,-2.72)],.022,'cyan',n=12); prism(W,[X(2.91,.50,-1.75),X(3.09,.50,-2.95),X(3.53,1.35,-3.9),X(3.39,1.30,-3.2)],.09,'dark',('cyan',(3,2)),.028)
        prism(M['Flap '+s],[X(1.05,.95,.9),X(1.98,.86,-.7),X(1.95,.90,-1.6),X(1.20,1.06,-1.8)],.09,'dark',('cyan',(0,1)),.024); pod(m,(x*1.70,.95,-2.35),.36,2.2)
    H={'Shutters':(0,e,-3.7-.3825),'Fin':(1.05,1.33,-2.75),'Wing':(2.05,.60,-.1),'Blade':(.78,.60,2.0),'Flap':(1.4,.93,.6)}
    An={'Engine':(0,e,-4.5,1.05),'Jet':(1.70,.95,-3.47,1.35),'Tip':(3.50,1.34,-3.85,1)}
    return M,H,An,[(.12,.66,3.6),(.55,.66,2.6),(.97,.72,1.95),(1.55,.72,1.02),(2.08,.72,.1),(2.10,.74,-.9),(2.10,.75,-1.8),(2.11,.76,-2.7),(1.5,.85,-3.2)]
def three():
    M={k:Mesh() for k in 'Part,Shutters,Wing R,Wing L,Blade R,Blade L,Flap R,Flap L'.split(',')}; m=M['Part']; w,h=1.12,.86; e=(1.05-.2)*h+.2
    hull(m,w,h,fangs=False,sides=False,main=0,long=.5); thruster(m,(0,e,-3.7),.70,.85,False); shutters(M['Shutters'],A(0,e,-3.7),.70); fangs(M,w,h,.5)
    for x,s in ((1,'R'),(-1,'L')):
        X=lambda a,b,c:A(x*a,b,c); sr=SIDE_R if x>0 else SIDE_L; W=M['Wing '+s]; f=M['Flap '+s]
        prism(m,[X(.60,.62,3.9),X(2.10,.60,.55),X(2.35,.66,-3.0),X(1.30,.78,-3.5),X(1.0,.74,1.2)],.26,'armor',('hot',(0,)),.038,TOP)
        prism(m,[X(2.05,.60,.62),X(3.02,.71,-.75),X(3.05,.76,-2.98),X(2.30,.66,-3.35)],.21,'armor',('hot',(0,)),.038,TOP); rope(m,[X(3.05,.78,-2.98),X(2.30,.68,-3.35)],.026,'cyan',n=8)
        prism(W,[X(2.98,.71,-.69),X(3.67,.83,-2.15),X(3.81,.88,-3.25),X(3.02,.76,-2.96)],.18,'armor',('hot',(0,)),.038,TOP); rope(W,[X(3.79,.90,-3.23),X(3.04,.78,-2.96)],.026,'cyan',n=8)
        prism(W,[X(3.59,.81,-1.98),X(3.84,.88,-3.27),X(4.27,1.98,-4.40),X(4.15,1.93,-3.60)],.10,'armor',('hot',(3,2)),.034,sr); prism(W,[X(3.63,.78,-2.12),X(3.81,.84,-3.12),X(4.05,.20,-3.65),X(3.97,.22,-3.25)],.08,'dark',('cyan',(2,)),.022)
        prism(f,[X(.98,1.06,1.9),X(3.00,1.00,-1.55),X(2.85,1.06,-2.15),X(1.25,1.26,-2.6)],.09,'dark',('cyan',(0,1)),.026)
        for i in range(5): prism(f,[X(1.25+.02*i,1.30,-.2-.42*i),X(1.62,1.25,-.45-.42*i),X(1.62,1.25,-.60-.42*i),X(1.25+.02*i,1.30,-.35-.42*i)],.03,'hot' if i%2 else 'cyan')
        pod(m,(x*1.62,.98,-2.75),.46,2.7,'hot','cyan'); pod(m,(x*2.68,.92,-2.45),.32,2.0)
    H={'Shutters':(0,e,-3.7-.3825),'Wing':(3.0,.72,-1.0),'Blade':(.80,.56,2.0),'Flap':(1.5,1.05,1.0)}
    An={'Engine':(0,e,-4.5,.98),'Jet':(1.62,.98,-4.0,1.7),'Jet2':(2.68,.92,-3.52,1.25),'Tip':(4.25,1.96,-4.36,1)}
    return M,H,An,[(.12,.64,3.9),(.62,.78,3.85),(1.1,.78,2.8),(1.6,.77,1.65),(2.10,.76,.55),(2.58,.80,-.1),(3.02,.84,-.75),(3.04,.86,-1.9),(3.05,.88,-2.95)]
def bake(id,fn):
    M,H,An,S=fn(); out=[]
    def q(p): p=np.array(p,float); p[2]=near(p[2:3])[0]; return p
    for i,(k,m) in enumerate(M.items()):
        V,N,U,F=m.get(); V=V.copy(); N=N.copy(); d=np.maximum(V[:,2]-1.,0); V[:,2]=near(V[:,2]); N[:,2]/=.5+.5*np.exp(-d/1.2); assert len(F)>20 and not(np.isnan(V).any() or np.isnan(N).any()),k
        b,_,s=k.partition(' '); h=q(H[b]) if b in H else DYV.copy(); h[0]*=-1 if s=='L' else 1; V=V-h; o=h-DYV
        with open(f'out/{id}_{i}.bin','wb') as f: np.array([len(V),len(F)],'<i4').tofile(f); np.hstack([V,nrm(N),U]).astype('<f4').tofile(f); F.astype('<i4').tofile(f)
        out.append('part|%s|%.4f|%.4f|%.4f|1'%(k,*o)); print(id,k,len(F),(V+o).min(0).round(2),(V+o).max(0).round(2))
    for k,(a,b,c,s) in An.items():
        for x,t in (((0,''),) if a==0 else ((1,' R'),(-1,' L'))): p=q((x*a,b,c))-DYV; out.append('anchor|%s|%.4f|%.4f|%.4f|%.3f'%(k+t,*p,s))
    for i,p in enumerate(S): out.append('anchor|Seam %d|%.4f|%.4f|%.4f|1'%(i,*(q(p)-DYV)))
    open(f'out/{id}.txt','w').write('\n'.join(out))
if __name__=='__main__': bake('nightblade_2',two); bake('nightblade_3',three); paint('nightblade_3','b3')
