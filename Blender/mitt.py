import sys; sys.path.insert(0,'/home/claude/bl'); from kit import *
from export_parts import export
import pickle
Z=np.load('/home/claude/work/new/body_full.npz',allow_pickle=True); W=Z['W']; BN=[str(b) for b in Z['BN']]
O=np.array([138.33,198.35,-1.03]); a=nrm([.98,.15,.10]); u=nrm(np.array([0,1.,0])-a*a[1]); w=np.cross(a,u)       # axis out of the hand, up, back
T0,TC,R0,NP,NS=-16.0,22.0,29.0,48,6
arm=np.array([('.001' not in b) and any(k in b for k in('forearm.L','hand.L','palm','upper_arm.L')) for b in BN]); mem=W[:,arm].sum(1)>.5; F=Z['F'][mem[Z['F']].all(1)]
mir=np.array([-1,1,1.]); armR=np.array([('.L.001' in b) and any(k in b for k in('forearm','hand','palm','upper_arm')) for b in BN]); memR=W[:,armR].sum(1)>.5; FR=Z['F'][memR[Z['F']].all(1)]
ph=np.arange(NP)*2*np.pi/NP; dirs=u[None]*np.cos(ph)[:,None]+w[None]*np.sin(ph)[:,None]
def fit(v):
    """forearm radius by angle and station, the larger of both arms"""
    ts=np.linspace(T0-3,8,12); out=np.zeros((len(ts),NP))
    for f,m in((F,None),(FR,mir)):
        x=v if m is None else v*m; t=BVHTree.FromPolygons(x.tolist(),f.tolist())
        for i,s in enumerate(ts):
            for j,d in enumerate(dirs):
                o=O+a*s; q,_,_,_=t.ray_cast(Vector(o+d*90),Vector(-d)); 
                if q is not None: out[i,j]=max(out[i,j],np.linalg.norm(np.array(q)-o))
    for _ in range(3): out=np.maximum(out,(np.roll(out,1,1)+np.roll(out,-1,1)+2*out)/4)
    return ts,out
def body(v,R,tc,off,puff,cuffmin):
    ts,rf=fit(v); rings=[];St=[]
    cu=np.r_[np.linspace(T0,2.0,9)]; r2=np.maximum(R*R-(cu[-1]-tc)**2,0)**.5; th0=np.arctan2(r2,cu[-1]-tc); th=np.linspace(th0,0.0,19)[1:-1]
    for s in cu:
        r=np.array([np.interp(s,ts,rf[:,j]) for j in range(NP)])+off; r=np.maximum(r,cuffmin); sp=max(R*R-(s-tc)**2,0)**.5; k=3.0; r=np.logaddexp(r*k/4,sp*k/4)*4/k-(.35 if sp<r.min()-6 else 0); rings.append((s,r)); 
    last=rings[-1][1]
    for i,q in enumerate(th):
        s=tc+R*np.cos(q); r=np.full(NP,R*np.sin(q)); b=np.clip(1-(i+1)/5,0,1); r=np.maximum(r,r*(1-b)+last*b)
        sm=np.abs((ph*NS/(2*np.pi)+.5)%1-.5)*2*np.pi/NS; fade=np.clip((i+1)/4,0,1)*np.clip((len(th)-i)/4,0,1); g=1-puff*np.exp(-(sm/.13)**2)*fade; rings.append((tc+(s-tc)*(1-(1-g)*.8),r*g))
    V=[O+a*np.broadcast_to(s,(NP,))[:,None]+dirs*r[:,None] for s,r in rings]; V=np.array(V)
    # inner lip so the cuff's edge has thickness, then the pole
    lip=O+a*(rings[0][0]+1.2)+dirs*(rings[0][1]-1.8)[:,None]; V=np.concatenate([lip[None],V]); pole=O+a*(tc+R*.985)
    return np.vstack([V.reshape(-1,3),pole]),len(V)
Vr,nr=body(Z['v'],R0,TC,1.3,.075,21.5); Vi,_=body(Z['vi'],32.5,TC+2.0,1.5,.095,22.5)
f=grid(nr,NP,False,True); p=nr*NP; f+=[[p,(nr-1)*NP+j,(nr-1)*NP+(j+1)%NP] for j in range(NP)]
tri=[]; 
for q in f: tri+= [[q[0],q[1],q[2]],[q[0],q[2],q[3]]] if len(q)==4 else [q]
tri=np.array(tri); c=Vr[tri].mean(1); fn=np.cross(Vr[tri[:,1]]-Vr[tri[:,0]],Vr[tri[:,2]]-Vr[tri[:,0]]); k=np.arange(len(tri))>=2*NP
if (fn[k]*(c-(O+a*10))[k]).sum()<0: tri=tri[:,::-1]
S=Surf(Vr,tri); parts=[(Vr,tri.tolist(),LATEX,'skin',None)]; ring=lambda i:Vr[i*NP:(i+1)*NP]
# hem, wrist strap with buckle, piping in the seams, plug at the front
q=resample(ring(1),44); P=np.array([S.near(x) for x in q]); parts.append(tube(P[:,0]+P[:,1]*.2,1.15,7,True,P[:,1],ORANGE))
def loop(t): return min(S.loops(O+a*t,a),key=lambda L:-len(L))
B=[(-2.4,5.6),(-10.6,3.6)]
for t,wd in B: parts.append(belt(S,loop(t),a,wd,1.05,56))
def at(t,ang,h=0):
    d=u*np.cos(ang)+w*np.sin(ang); x,n=S.ray(O+a*t+d*80,-d); return x+n*h,n
for t,wd,ang in((-2.4,5.6,np.pi*.62),(-10.6,3.6,np.pi*.62)):
    x,n=at(t,ang); parts+=buckle(x,np.cross(n,a),a,n,wd,1.05)
for i in range(NS):
    P=[]
    for r in range(9,nr-1): x,n=S.near(ring(r)[i*NP//NS]); P.append(x+n*.1)
    parts.append(tube(np.array(P),.62,6,False,None,ORANGE))
x,n=S.near(O+a*(TC+R0)); pr=[(5.4,-.6),(5.4,.55),(4.9,.95),(3.3,1.05),(3.1,1.55),(1.6,1.75),(.01,1.8)]; parts.append(lathe(x,a,pr,24,STRAP,'rigid',x)); parts.append(tube(np.array([x+a*.55+(u*np.cos(q)+w*np.sin(q))*5.5 for q in np.linspace(0,2*np.pi,24,endpoint=False)]),.6,6,True,None,ORANGE,'rigid',x))
parts.append(lathe(x+a*1.2,a,[(2.3,0),(2.3,.8),(1.9,1.05),(1.5,.8),(1.5,0)],18,BRASS,'rigid',x))
# padlock standing on the top of the wrist strap, on a riveted hasp
x,n=at(-2.4,0,1.05); sd=np.cross(n,a); parts.append(box(x+n*.3,sd,a,n,7.4,6.0,.6,.2,BRASS,x)); 
for s in(-2.8,2.8): parts.append(lathe(x+sd*s+n*.55,n,[(.7,0),(.65,.28),(.3,.45),(.01,.5)],10,BRASS,'rigid',x))
parts.append(tube(np.array([x+n*.4+a*1.7*np.cos(q)*0+sd*1.7*np.cos(q)+n*2.0*np.sin(q) for q in np.radians(np.linspace(0,180,9))]),.5,7,False,None,BRASS,'rigid',x))
pc=x+n*3.0+a*4.2; pl=padlock(pc,-a,n,1.15); parts+=[(V_,F_,m,k_,x) for V_,F_,m,k_,_ in pl]; lockn=n
# D-ring on the underside of the wrist strap
x2,n2=at(-2.4,np.pi,1.05); parts.append(box(x2+n2*.3,np.cross(n2,a),a,n2,3.0,6.2,.8,.25,STRAP,x2)); parts.append(dring(x2+n2*.9,n2,np.cross(n2,a),2.6,.5,x2))
export(parts,S,'mitt_posed.npz',dict(lock=pc,lockn=lockn,V=Vr,VI=Vi,F=tri)); print('parts',len(parts))
reset(); world(.7); lights(); M=mat('body',(.28,.29,.32),.35); fing=[i for i,b in enumerate(BN) if b.endswith('.L') and any(k in b for k in('f_','thumb'))]; tr=W[:,fing].sum(1)>.4
mesh('body',Z['v'],Z['F'][~tr[Z['F']].any(1)],[M]); show(parts); bpy.ops.wm.save_as_mainfile(filepath='/home/claude/bl/ball_mitt.blend')
for i,(yaw,pit,h,t) in enumerate(((35,20,100,(150,197,0)),(200,25,100,(150,197,0)),(0,5,110,(145,197,0)),(20,70,70,(142,205,0)))): shot(f'/tmp/b{i}.png',t,yaw,pit,h,(560,560),18)
