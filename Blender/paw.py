"""inside Blender: the bapper paw's flat latex pads, rolled edge, strap and padlock. blender -b -P paw.py -- [x,y,z,yaw,pitch,height ...]"""
import sys; sys.path.insert(0,'/home/claude/bl'); from kit import *
from export_parts import export
P=np.load('paw_shape.npz'); V,F=P['V'],P['F']; O,a,u,w,fa,ELB=[P[k] for k in('O','a','u','w','fa','ELB')]; CUT=float(P['CUT']); PINK=ORANGE          # the fourth material: pink on this piece
S=Surf(V,F); parts=[(V,F.tolist(),LATEX,'skin',None)]
# ---- the open end before the elbow: a thick rolled rubber edge
E=np.sort(np.vstack([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]),1); q,c=np.unique(E,axis=0,return_counts=True); B=q[c==1]; nb={}
for x,y in B: nb.setdefault(x,[]).append(y); nb.setdefault(y,[]).append(x)
L=[B[0][0]]
while True:
    n_=[k for k in nb[L[-1]] if k not in L]
    if not n_: break
    L.append(n_[0])
e1=nrm(u-fa*(u@fa)); e2=np.cross(fa,e1)
def order(loop): r=loop-loop.mean(0); return loop[np.argsort(np.arctan2(r@e2,r@e1))]
rim=smooth_loop(resample(order(V[L]),48),2); nn=np.array([nrm(n-fa*(n@fa)) for n in (S.near(p)[1] for p in rim)])
lip=[rim+nn*.1+fa*1.6,rim+nn*.75+fa*1.0,rim+nn*.95,rim+nn*.6-fa*.85,rim-nn*.3-fa*1.15,rim-nn*1.2-fa*.7,rim-nn*1.6+fa*.6,rim-nn*1.7+fa*3.]; LV=np.stack(lip,1).reshape(-1,3); parts.append((LV,grid(48,len(lip),True,False),LATEX,'skin',None))
# ---- the pads: thin flat latex, glued on. Drawn flat (cm; x towards the toes, y across) and laid round the mitt without stretching
C=O+a*37; RR=34.
def wrap(x,y): r=np.hypot(x,y); g=r/RR; d=(-u*np.cos(g)+(a*x+w*y)/max(r,1e-6)*np.sin(g)); return d
def sheet(out,m,T=.36,n=6):          # outline (closed, flat) -> a sheet T thick with a clean edge
    out=np.asarray(out,float); c=out.mean(0); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(np.vstack([out,out[:1]]),axis=0),axis=1))]; k=np.linspace(0,s[-1],m,endpoint=False); o=np.vstack([out,out[:1]]); e=np.stack([np.interp(k,s,o[:,j]) for j in(0,1)],1); VV=[]
    for r,h in [(1.,-.5),(1.,T*.55),(.988,T*.92),(.965,T)]+[(q,T) for q in np.linspace(.965,0,n+1)[1:-1]]:
        for p in e: x,y=c+(p-c)*r; d=wrap(x,y); q_,nn_=S.ray(C+d*90,-d); VV.append(q_+nn_*h)
    x,y=c; d=wrap(x,y); q_,nn_=S.ray(C+d*90,-d); VV.append(q_+nn_*T); R=3+n; f=grid(R,m,False,True); k=len(VV)-1; f+=[[k,(R-1)*m+j,(R-1)*m+(j+1)%m] for j in range(m)]; return np.array(VV),f,PINK,'skin',None
def spline(p,n=10):          # smooth closed curve through the points
    p=np.asarray(p,float); m=len(p); out=[]
    for i in range(m):
        a_,b,c_,d=p[i-1],p[i],p[(i+1)%m],p[(i+2)%m]
        for t in np.linspace(0,1,n,endpoint=False): out.append(.5*((2*b)+(-a_+c_)*t+(2*a_-5*b+4*c_-d)*t*t+(-a_+3*b-3*c_+d)*t**3))
    return np.array(out)
k=.37; X0=-7.; half=[(64,0),(59.5,21),(48,42),(30,60),(9,72),(-8,78),(-19,76.5),(-25.5,69),(-24,57),(-26,43),(-35,22)]; o=np.array(half+[(-42,0)]+[(x,-y) for x,y in half[:0:-1]],float)*k+[X0,0]; parts.append(sheet(spline(o),72,n=8))
for x,y,la,sa in((110,0,33,21.5),(66,88,33,21.5),(66,-88,33,21.5)):
    r=np.array([x,y])/np.hypot(x,y); t_=np.array([-r[1],r[0]]); parts.append(sheet([np.array([x*k+X0,y*k])+(t_*la*np.cos(g)+r*sa*np.sin(g))*k for g in np.linspace(0,2*np.pi,60,endpoint=False)],34,n=3))
# ---- one slim strap near the top, with buckle and padlock: only someone else can take the paws off
def loop(t): return min(S.loops(ELB+fa*t,fa),key=lambda L_:-len(L_))
T,WD,TH=CUT+8.,5.2,1.; parts.append(belt(S,loop(T),fa,WD,TH,52))
def at(t,ang,h=0): d=e1*np.cos(ang)+e2*np.sin(ang); x,n=S.ray(ELB+fa*t+d*90,-d); return x+n*h,n
x,n=at(T,np.pi*.55); parts+=buckle(x,np.cross(n,fa),fa,n,WD,TH)
x,n=at(T,0,TH); sd=np.cross(n,fa); parts.append(box(x+n*.3,sd,fa,n,7.4,5.6,.6,.2,BRASS,x))
for s in(-2.8,2.8): parts.append(lathe(x+sd*s+n*.55,n,[(.7,0),(.65,.28),(.3,.45),(.01,.5)],10,BRASS,'rigid',x))
parts.append(tube(np.array([x+n*.4+sd*1.7*np.cos(q_)+n*2.0*np.sin(q_) for q_ in np.radians(np.linspace(0,180,9))]),.52,7,False,None,BRASS,'rigid',x))
pc=x+n*3.0+fa*4.3; pl=padlock(pc,-fa,n,1.2); parts+=[(V_,F_,m_,k_,x) for V_,F_,m_,k_,_ in pl]; lockn=n
export(parts,S,'paw_posed.npz',dict(lock=pc,lockn=lockn,V=V,VI=P['VI'],F=F)); print('parts',len(parts))
reset(); world(.7); lights(); Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); BN=[str(b) for b in Z['BN']]; W=Z['W']; fing=[i for i,b in enumerate(BN) if not b.endswith('.L.001') and any(k in b for k in('f_','thumb'))]; tr=W[:,fing].sum(1)>.4
mesh('body',Z['v'],Z['F'][~tr[Z['F']].any(1)],[mat('body',(.28,.29,.32),.35)]); show(parts,mats=[mat('latex',(.022,.022,.026),.16,0,.8),mat('strap',(.07,.07,.08),.38),mat('brass',(.82,.62,.24),.22,1),mat('pink',(.86,.50,.52),.3,0,.35)]); bpy.ops.wm.save_as_mainfile(filepath='/home/claude/paw/bapper_paw.blend')
for i,s in enumerate(sys.argv[sys.argv.index('--')+1:]): x_,y_,z_,yaw,p,h=map(float,s.split(',')); shot(f'/tmp/b{i}.png',(x_,y_,z_),yaw,p,h,(640,640),20)
