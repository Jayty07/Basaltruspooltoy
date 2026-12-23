import sys; sys.path.insert(0,'/home/claude/bl'); from kit import *
import pickle
g=np.load('glove0.npz'); S=Surf(g['v'],g['f']); D=np.load('posedA.npz',allow_pickle=True)
E=np.array([58.85,170.74,-35.17]); H=np.array([26.07,166.03,-69.77]); ax=nrm(H-E); UD=nrm([.12,-.52,-.846]); A=nrm([0,-.2,-.98]); parts=[(g['v'],g['f'].tolist(),LATEX,'skin',None)]
flip=np.array([-1,1,1.])
def pick(loops,c): return min(loops,key=lambda L:np.linalg.norm(L.mean(0)-c)-(0 if len(L)>12 else -999))
# ---- each arm: rolled orange hem, buckled cuff above the elbow, buckled forearm strap
for s in(1,-1):
    m=np.array([s,1,1.]); e,ud,a=E*m,UD*m,ax*m
    L=pick(S.loops(e+ud*-10.2,ud),e+ud*-10.2); q=resample(smooth_loop(resample(L,96),5),52); P=np.array([S.near(p) for p in q]); parts.append(tube(P[:,0]+P[:,1]*.25,1.15,7,True,P[:,1],ORANGE))
    for d,n,w,cnt in((-4.6,ud,5.6,52),(17.,a,5.0,52)):
        c=e+n*d; L=pick(S.loops(c,n),c); parts.append(belt(S,L,n,w,1.0,cnt))
        o=nrm(np.array([s*.35,.55,-.75])); k=L[np.argmax((L-L.mean(0))@o)]; p,nn=S.near(k); parts+=buckle(p,np.cross(n,nn)*s,n,nn,w,1.0)
# ---- round both arms: wrists and hands
CC=lambda z: np.array([0,171-(z+35)*(-.2/.98)*-1,z])
for z,w,cnt in((-77.,6.4,88),(-98.5,5.2,64)):
    c=np.array([0,152.,z]); L=max(S.loops(c,A),key=lambda L:np.ptp(L[:,0])); parts.append(belt(S,L,A,w,1.1,cnt))
    for sx in((1,-1) if z>-90 else (0,)):
        k=L[np.argmax((L-L.mean(0))@nrm([sx*.8,.55,-.3]) if sx else (L@[0,1,0])-np.abs(L[:,0])*2)]; p,nn=S.near(k); t=np.cross(A,nn)*(sx or 1); 
        if sx: parts+=buckle(p,t,A,nn,w,1.1)
# ---- back lacing from the web's top edge down to the wrist strap: two plackets, brass eyelets, crossed laces and a bow
d=nrm([0,.8,-.6]); sec=max(S.loops(np.array([0.05,150,-60]),np.array([1,0,0.])),key=len); top=sec[np.argmax(sec@nrm([0,.55,.83]))]
N=6; w0=np.array([0,0,0.]); down=nrm([0,-.35,-.94]); Lp,_=lay(S,[0,170,-52],d,0); z0,z1=-52.5,-71.0; rows=np.linspace(z0,z1,N); U=np.linspace(15.5,7.0,N)
def pt(x,z,h):
    q,n=S.ray([x,230,z],[0,-1,0]); 
    if q is None: q,n=S.near([x,165,z])
    return q+n*h,n
for s in(1,-1):
    zs=np.linspace(z0+4.2,z1-2.6,16); W=2.3; prof=[(-W,-.4),(-W,.45),(-W+.4,.75),(0,.8),(W-.4,.75),(W,.45),(W,-.4)]; V=[]
    for z in zs:
        u=np.interp(-z,-rows,U)
        for x,h in prof: V.append(pt(s*(u+x),z,h)[0])
    parts.append((np.array(V),grid(len(zs),len(prof),False,False),STRAP,'skin',None))
    edge=[pt(s*(np.interp(-z,-rows,U)-W-.15),z,.35)[0] for z in zs]; parts.append(tube(np.array(edge),.42,6,False,None,ORANGE))
ey={}
for i,(z,u) in enumerate(zip(rows,U)):
    for s in(1,-1): p,n=pt(s*u,z,.8); ey[i,s]=(p,n); parts.append(eyelet(p,n)); parts.append(disc(p,n,1.0,LATEX,.05))
def lace(a,b,bow=.55,lift=.0,k=9):
    (p,n),(q,m)=a,b; P=[]
    for t in np.linspace(0,1,k):
        c=p*(1-t)+q*t; x,nn=pt(c[0],c[2],1.15+lift+.35*np.sin(np.pi*t)); P.append(x)
    P[0]=p-n*.4;P[-1]=q-m*.4; return tube(np.array(P),.52,6,False,None,STRAP)
for i in range(N-1):
    for s in(1,-1): parts.append(lace(ey[i,s],ey[i+1,-s],lift=.55 if s>0 else 0))
parts.append(lace(ey[0,1],ey[0,-1]))
# ---- padlock on a hasp in the middle of the wrist strap, hanging down the slope
p,n=pt(0,-77.,1.1); n=nrm(n*[0,1,1]); p=p*[0,1,1]; t=nrm(np.cross(np.cross(n,[0,-.2,-1.]),n)); sd=np.array([1,0,0.]); parts.append(box(p+n*.35,sd,t,n,8.4,7.4,.7,.25,BRASS,p)); 
for x in(-3.1,3.1): parts.append(lathe(p+sd*x+n*.6,n,[(.75,0),(.7,.3),(.35,.5),(.01,.55)],10,BRASS,'rigid',p))
parts.append(tube(np.array([p+t*1.0+n*.5+sd*1.7*np.cos(a)+n*1.9*np.sin(a) for a in np.radians(np.linspace(0,180,9))]),.5,8,False,None,BRASS,'rigid',p))
pc=p+n*2.9+t*4.6; PL=padlock(pc,-t,n,1.25); PL=[(V,F,m,k,p) for V,F,m,k,a in PL]; parts+=PL; lockn=n
# ---- reinforced end cap, orange seam and a D-ring at the tip
c=np.array([0,152.,-112.]); L=max(S.loops(c,A),key=len); q=resample(smooth_loop(resample(L,64),4),48); P=np.array([S.near(x) for x in q]); parts.append(tube(P[:,0]+P[:,1]*.35,.75,8,True,P[:,1],ORANGE))
f=S.f; k=((S.v[f]-c)@A).min(1)>-.5; u,inv=np.unique(f[k],return_inverse=True); parts.append((S.v[u]+S.n[u]*.55,inv.reshape(-1,3).tolist(),STRAP,'skin',None))
tip=S.v[np.argmax(S.v@A)]; tp,tn=S.near(tip+A*3); parts.append(box(tp+tn*1.0+np.array([0,0,0]),sd,np.cross(tn,sd),tn,4.6,1.6,2.6,.3,STRAP,tp)); parts.append(dring(tp+tn*1.9,tn+np.array([0,-.5,0]),sd,2.5,.5,tp))
# ---- side seams down each forearm in orange piping
for s in(1,-1):
    m=np.array([s,1,1.]); P=[]
    for t in np.linspace(-2,62,40):
        c=E*m+ax*m*t; o=nrm(np.array([s*.95,.25,-.55])); x,n=S.ray(c+o*70,-o); P.append(x+n*.15)
        if x[2]<-80: P.pop(); break
    P=np.array(P); parts.append(tube(P,.5,6,False,None,ORANGE))
pickle.dump(dict(parts=parts,lock=pc,lockn=n),open('binder_parts.pkl','wb'))
print('parts',len(parts),'verts',sum(len(p[0]) for p in parts),'tris',sum(sum(len(f)-2 for f in p[1]) for p in parts))
from export_parts import export; export(parts,S,'binder_posed.npz',dict(lock=pc,lockn=lockn))
reset(); world(.7); lights(); mesh('body',D['v'],D['F'],[mat('body',(.28,.29,.32),.35)]); show(parts)
bpy.ops.wm.save_as_mainfile(filepath='/home/claude/bl/arm_binder.blend')
for i,(yaw,pit,h,t) in enumerate(((180,12,175,(0,160,-60)),(180,58,150,(0,160,-65)),(218,25,150,(0,160,-60)),(180,48,62,(0,165,-75)))): shot(f'/tmp/b{i}.png',t,yaw,pit,h,(640,640),20)
