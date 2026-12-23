"""After digi.py: the lower leg as one clean balloon. Calf (knee to hock) and foot (hock to ball) are smooth oval tubes that melt into each other; the skin is
shrink-wrapped onto them and evened out, from just under the thigh fold to behind the toes. No step where the old calf ended."""
import numpy as np, scipy.sparse as sp, digi
A=np.load('/home/claude/work/final/body_full.npz',allow_pickle=True); B=dict(np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True)); F=A['F']; v0=A['v'].astype(float)
key=np.unique(np.round(v0,4),axis=0,return_inverse=True)[1].ravel(); nk=key.max()+1; E=key[np.vstack([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]])]; E=E[E[:,0]!=E[:,1]]; Ad=sp.coo_matrix((np.ones(len(E)*2),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(nk,nk)).tocsr(); Ad.data[:]=1; Av=sp.diags(1/np.maximum(np.asarray(Ad.sum(1)).ravel(),1))@Ad; cnt=np.bincount(key,minlength=nk); W=lambda X:np.stack([np.bincount(key,X[:,j].astype(float),nk)/cnt for j in range(3)],1)
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
# The lower leg follows a real digitigrade leg (dog/wolf), every muscle blown up as its own round balloon:
#   gastrocnemius, two heads behind the knee, then one long taper (the Achilles tendon) to the hock | tibialis on the front of the shin | kneecap | long springy metatarsus with a full sole
#        t    half width  half depth  depth offset  sideways offset      (depth + = front/under side, - = back/upper side)
SHIN={0:np.array([[-.15,25,14,6,0],[0,27,15,6,0],[.15,27,16,5.5,0],[.3,26.5,16.5,5,0],[.45,25.5,16.5,4,0],[.6,24,15.5,3,0],[.75,22,14.5,1.8,0],[.9,19.5,13.5,.5,0],[1.05,18.5,13.5,-.5,0]]),
      1:np.array([[-.15,32,18,10,3],[0,35,20,10,4],[.15,35.5,21,10,4],[.3,35,21.5,9.5,4],[.45,33.5,21,8,3],[.6,31,20,6,2],[.75,28,19,3.5,1.5],[.9,25,18,1,.5],[1.05,24.5,18,-.5,0]])}
FOOT={0:np.array([[-.06,17.5,14,-2,0],[.1,19,15.5,-2,0],[.25,20.5,16.5,-1.2,0],[.45,22.5,17.5,.5,0],[.65,25,17,1.8,0],[.85,26.5,14.5,3,0],[1.1,28,12,3,0]]),
      1:np.array([[-.06,24.5,18,-4,0],[.1,26,19,-3.5,0],[.25,28,20.5,-1.5,0],[.45,30,21,1.5,0],[.65,31.5,20.5,5,0],[.85,32,18,7,0],[1.1,35,15,6,0]])}
#        t   x (+ outer)  w      half length  half width  half depth
MUSC={0:[(.42, 15.5,-1.5, 40,19,18.5),(.47,-14.5,-1.5, 42,18.5,19),(.32, 7,13.5, 36,17,12.5),(-.03,0,6, 17,18,16)],
      1:[(.42, 19,-1, 46,26,23),(.47,-15,-1, 47,21,23),(.32, 9,17, 42,23,15),(-.03,4,8, 22,25,20)]}
def tube(q,i,T):
    a,e,u,w,M=digi.FN[i]; d=q-a; t=d@e/M; tc=np.clip(t,T[0,0],T[-1,0]); hx,hw,w0,x0=(np.interp(tc,T[:,0],T[:,k]) for k in(1,2,3,4)); x,y=(d@u-x0)/hx,(d@w-w0)/hw; z=(t-tc)*M/np.minimum(hx,hw); return (np.sqrt(x*x+y*y+z*z)-1)*np.minimum(hx,hw)
def ball(q,i,m):
    a,e,u,w,M=digi.FN[i]; d=q-a-m[0]*M*e-m[1]*u-m[2]*w; p=np.stack([d@e/m[3],d@u/m[4],d@w/m[5]],1); k0=np.linalg.norm(p,axis=1); k1=np.linalg.norm(p/np.array(m[3:]),axis=1); return np.where(k0<1e-6,-min(m[3:]),k0*(k0-1)/np.maximum(k1,1e-6))
def join(a,b,k): h=np.clip(.5+.5*(b-a)/k,0,1); return b*(1-h)+a*h-k*h*(1-h)
def field(q,full):
    f=tube(q,2,SHIN[full])
    for m in MUSC[full]: f=join(f,ball(q,2,m),(9.,10.)[full])
    return join(f,tube(q,3,FOOT[full]),(12.,14.)[full])
def grad(q,full,h=.25): return np.stack([(field(q+h*e,full)-field(q-h*e,full))/(2*h) for e in np.eye(3)],1)
def project(q,full,n=6):
    q=q.copy()
    for _ in range(n): f=field(q,full); g=grad(q,full); q-=np.clip(f/np.maximum((g*g).sum(1),.05),-6,6)[:,None]*g
    return q
def folded(P):
    K=key[F]; n=np.cross(P[K[:,1]]-P[K[:,0]],P[K[:,2]]-P[K[:,0]]); V=np.zeros((nk,3)); [np.add.at(V,K[:,k],n) for k in range(3)]; V=Av@V+V; m=V[K].sum(1); return (n*m).sum(1)<-.1*np.linalg.norm(n,axis=1)*np.linalg.norm(m,axis=1)
o=W(A['v']); x=np.abs(o[:,0]); tail=o[:,2]<-37
ZT,DT=(30,8),(7,24)                                          # where the smooth foot hands over to the round toes
crease=80-.30*o[:,2]                                        # the fold between thigh and calf: higher at the back
# toes and claws keep their shape: everything near painted claws and their cuffs
import cv2; from scipy.spatial import cKDTree
tex=cv2.imread('/home/claude/work/new/tex/Basaultus_BaseColor.png').astype(int); uv=A['uv']; H=tex.shape[0]; col=tex[((1-uv[...,1])*H).astype(int).clip(0,H-1),(uv[...,0]*H).astype(int).clip(0,H-1)]; grey=(np.abs(col-np.array([96,99,111])).max(-1)<26); K=key[F]; paint=np.zeros(nk,bool); paint[K[~grey]]=True; claw=paint&(o[:,1]<34)&(o[:,2]>4); dist=cKDTree(o[claw]).query(o)[0]
g=sm(0,-4.5,o[:,1]-crease)*np.where(o[:,1]<40,sm(ZT[0],ZT[1],o[:,2])*np.where(o[:,2]>-5,sm(DT[0],DT[1],dist),1),1)*sm(1.5,7,x)*~tail
# the painted heel pad keeps its round shape: laid onto the new hock as one piece
pad=paint&(o[:,1]<34)&(o[:,2]<-8)&(o[:,2]>-40)&(x>8); pad&=o[:,0]*0+1>0; c0=o[pad&(o[:,0]>0)].mean(0); pd=cKDTree(np.c_[np.abs(o[pad][:,0]),o[pad][:,1:]]).query(np.c_[x,o[:,1:]])[0]; hold=sm(7,1.5,pd)*(o[:,2]<0); print('heel pad',int(pad.sum()),'points round',c0.round(1),'size',np.ptp(np.c_[x,o[:,1:]][pad],axis=0).round(1))
def padded(Q,full):
    a,e,u,w,M=digi.FN[3]; n=-digi.FN[2][1]*-1.; n=np.array([0,-.18,-1.]); n/=np.linalg.norm(n); c1=project((a+np.array([0,-1.,-13.]))[None],full,12)[0]; up=np.array([0,1,0.]); up=up-n*(up@n); up/=np.linalg.norm(up); sd=np.array([1.,0,0]); d=np.c_[x,o[:,1:]]-c0; n0=np.array([0,.0,-1.]); k=(.95,1.15)[full]
    T=c1+k*(d[:,0:1]*sd+d[:,1:2]*up)+0*n; m=hold>1e-3; R=Q.copy(); R[m]=project(T[m],full,10); return R
for name,full in(('v',0),('vi',1)):
    P=W(B[name]); f0=folded(W(A[name])).sum(); s=np.sign(o[:,0]); S=np.c_[s,np.ones((nk,2))]; Q=P*S; base=Q.copy(); on=g>1e-3; T=Q.copy()
    T[on]=project(Q[on],full); Q=base+(T-base)*g[:,None]
    HP=padded(Q,full)
    for it in range(60):                                    # even spacing along the surface, always back onto it
        L=(Av@(Q*S))*S; d=L-Q; Q=Q+(.6*g)[:,None]*d
        Q=Q+(HP-Q)*(hold*min(1,it/20))[:,None]
        T[on]=project(Q[on],full,2); Q[on]+=(T[on]-Q[on])*np.minimum(1,g[on]*1.0)[:,None]
    band=np.clip(4*g*(1-g)*1.4,0,1)*(o[:,1]<40); 
    for it in range(14): Lp=(Av@(Q*S))*S-Q; Q=Q+(.6*band)[:,None]*Lp; Lp=(Av@(Q*S))*S-Q; Q=Q-(.42*band)[:,None]*Lp       # a soft hand-over, without shrinking the toes
    P2=Q*S; P2[:,1]=np.maximum(P2[:,1],0); r=np.abs(field((P2*S)[g>.98],full)); print(name,'wrapped',int((g>.98).sum()),'points, off the shape by at most %.2f cm; moved up to %.1f; folds %d -> %d'%(r.max(),np.linalg.norm(P2-P,axis=1).max(),f0,folded(P2).sum())); B[name]=P2[key]
# the thigh: quadriceps in front, hamstring behind, glute on top, with soft valleys between, on the big round ball
LOBES=np.array([[.62,-.10,.78,58],[.60,-.22,-.77,58],[.52,.78,-.35,46],[.35,.72,.60,42]]); LOBES[:,:3]/=np.linalg.norm(LOBES[:,:3],axis=1)[:,None]
def lobes(d,k=.10):
    f=np.full(len(d),-.6)
    for *c,r in LOBES: t=np.degrees(np.arccos(np.clip(d@np.array(c),-1,1)))/r; f=-join(-f,-(1-t*t),k)
    return f
for name,full in(('v',0),('vi',1)):
    P=W(B[name]); s=np.where(o[:,0]<0,-1.,1.); S=np.c_[s,np.ones((nk,2))]; Q=P*S; C=np.array([(30,40)[full],108,(13,20)[full]]); d=Q-C; r=np.linalg.norm(d,axis=1); d/=r[:,None]
    m=sm(1.5,8,o[:,1]-crease)*sm(142,118,o[:,1])*sm(6,20,x)*~tail*(o[:,2]>-40)*sm(-.35,.15,d[:,0])        # not on the inner side: there the thighs touch
    h=lobes(d); amp=(25.,27.)[full]; Q=Q+(amp*(h-.50)*m)[:,None]*d
    for it in range(4): L=(Av@(Q*S))*S-Q; Q=Q+(.35*m)[:,None]*L
    m2=sm(3,10,o[:,1]-crease)*sm(140,122,o[:,1])*sm(2,7,x)*~tail*(o[:,2]>-40)
    for it in range(26): L=(Av@(Q*S))*S-Q; Q=Q+(.6*m2)[:,None]*L; L=(Av@(Q*S))*S-Q; Q=Q-(.61*m2)[:,None]*L          # polish out small dents, without shrinking
    P2=Q*S; print(name,'thigh lobes: out by',(np.linalg.norm(Q-C,axis=1)-r)[m>.5].max().round(1),'in by',(np.linalg.norm(Q-C,axis=1)-r)[m>.5].min().round(1),'folds',folded(P2).sum()); B[name]=P2[key]
np.savez('/home/claude/work/digi/body_full.npz',**B)
