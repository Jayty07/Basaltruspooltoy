"""Digitigrade legs. A smooth bend of space around both legs (the same for the resting and the inflated shape and for every measured spot on the legs):
hip stays, knee goes forward, the ankle becomes a high hock at the back, the foot a long slope down to the ball; toes stay on the ground.
The bones stay where they are, so leg tracking and animations are untouched."""
import numpy as np
# centre line of the old left leg -> new one (cm; x left, y up, z forward)
OLD=np.array([[33,150,0],[36,118,1],[37,72,5],[38,24,-9],[39,9,25],[41,7,60]],float)
NEW=np.array([[33,150,0],[36,118,1],[37,86,44],[38,53,-42],[39.5,10.5,24],[41,7,61]],float)
RAD=np.array([46,36,30,27,22],float)               # how far each stretch reaches, for sharing space between them
THICK=np.array([1,1,.96,.92,1.0])
def frames(P):
    out=[]
    for i in range(len(P)-1):
        d=P[i+1]-P[i]; L=np.linalg.norm(d); d/=L; x=np.array([1.,0,0]); x-=d*(x@d); x/=np.linalg.norm(x); out.append((P[i],d,x,np.cross(d,x),L))
    return out
FO,FN=frames(OLD),frames(NEW)
CREASE,ANKLE=.69,.985                                # the calf balloon used to end this far down the shin; now it runs on to the hock
def calf(t):
    a,b=ANKLE/CREASE,(1-ANKLE)/(1-CREASE); w=.05; return np.where(t<CREASE,a*t,ANKLE+b*(t-CREASE))-(a-b)*w*.5*np.exp(-np.abs(t-CREASE)/w)
def taper(t): x=np.clip((t-.22)/(CREASE-.22),0,1); x=x*x*(3-2*x); y=np.clip((t-CREASE)/(1-CREASE),0,1); return 1-.36*x+.20*y*y*(3-2*y)
def bend_left(p,tau=.20):
    p=np.asarray(p,float); n=len(FO); D=np.zeros((len(p),n)); Q=np.zeros((len(p),n,3))
    for i in range(n):
        a,d,x,y,L=FO[i]; q=p-a; t=q@d/L; tc=np.clip(t,0,1); D[:,i]=np.linalg.norm(q-np.outer(tc*L,d),axis=1)/RAD[i]
        b,e,u,w,M=FN[i]; s=t.copy(); lo,hi=t<0,t>1; along=np.where(lo,t*L*(.38 if i==3 else 1),np.where(hi,M+(t-1)*L*(.5 if i==2 else 1),(calf(t) if i==2 else t)*M)); k=THICK[i]*(taper(t)[:,None] if i==2 else 1)        # past its ends a stretch keeps its scale
        k=np.broadcast_to(np.asarray(k,float).reshape(-1),(len(p),)) if np.ndim(k) else np.full(len(p),k); Q[:,i]=b+np.outer(along,e)+np.outer(q@x*k,u)+np.outer(q@y*k,w)
    e=np.exp(-(D-D.min(1,keepdims=True))/tau); e/=e.sum(1,keepdims=True); return (e[:,:,None]*Q).sum(1)
def plump(p,ref,full):
    """rounds the foot between hock and ball out into a balloon: every point eases onto a round, fat outline about the foot's own line. `ref` = where the points were"""
    p=p.copy()
    for s in(1,-1):
        q=p*[s,1,1]; b,e,u,w,M=FN[3]; b=b+w*(0. if not full else 0.); d=q-b; t=d@e/M; x,y=d@u,d@w; r=np.hypot(x,y)
        o=np.array(ref)*[s,1,1]; a0,d0,x0,y0,L0=FO[3]; foot=smooth(34,24,o[:,1])*smooth(-3,6,o[:,0])*smooth(40,22,o[:,2])     # was foot, behind the toes
        m=np.clip((t-.40)/.80,-1,1); R=(25. if not full else 31.)*np.sqrt(np.maximum(1-m*m,.05)); R=np.maximum(R,(12 if not full else 17)); g=foot*smooth(-.30,-.05,t)*smooth(1.0,.72,t)*.86
        k=1+g*(R/np.maximum(r,3.)-1); k=np.clip(k,.8,2.2); d2=d+((k-1)*x)[:,None]*u+((k-1)*y)[:,None]*w; p=np.where((q[:,0]>0)[:,None],(b+d2)*[s,1,1],p)
        # the hock: a round ball at the back instead of a flat end
        q=p*[s,1,1]; c=np.array([38.,47.,-41.] if not full else [39.,45.,-41.]); d=q-c; r=np.linalg.norm(d,axis=1); R=np.where(True,18.5 if not full else 25.,0); near=smooth(R*1.75,R*1.15,r); back=smooth(.05,-.55,(d@np.array([0,.25,.97]))/np.maximum(r,1e-6)); g=near*back*smooth(-3,6,o[:,0])*smooth(52,40,o[:,1])*.85
        d2=d*(1+g*(R/np.maximum(r,6.)-1))[:,None]; p=np.where((q[:,0]>0)[:,None],(c+d2)*[s,1,1],p)
    p[:,1]=np.maximum(p[:,1],0.); return p
def smooth(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def bend(p):
    p=np.asarray(p,float).reshape(-1,3); out=p.copy()
    for s in(1,-1):
        q=p*[s,1,1]; r=bend_left(q)*[s,1,1]
        g=smooth(140,108,p[:,1])*smooth(-3,6,q[:,0])                                  # fades out into the hips and at the middle
        tail=smooth(-52,-36,p[:,2]); g=g*np.where(p[:,1]>66,tail,1)                    # the tail is not part of the leg
        out+=(r-p)*g[:,None]
    y=out[:,1]; low=(p[:,1]<40)&(y<2.); out[low,1]=np.maximum(y[low],0)*.75+.5*np.minimum(y[low],0)*0+.0
    return out
def rigid(p,h=1.):
    """the bend at a point as a move and a turn"""
    p=np.asarray(p,float); c=bend(p)[0]; J=np.stack([(bend(p+h*e)[0]-bend(p-h*e)[0])/(2*h) for e in np.eye(3)],1); U,_,V=np.linalg.svd(J); R=U@V; return c,R
if __name__=='__main__':
    Z=dict(np.load('/home/claude/work/final/body_full.npz',allow_pickle=True)); v,vi,F,W=Z['v'].astype(float),Z['vi'].astype(float),Z['F'],Z['W']; BN=[str(b) for b in Z['BN']]
    tail=W[:,[i for i,b in enumerate(BN) if b in('spine.%03d'%k for k in range(6,17))]].sum(1)
    keep=np.clip(1-tail*1.0,0,1)[:,None]
    q=v+(bend(v)-v)*keep; qi=vi+(bend(vi)-vi)*keep
    print('moved',(np.linalg.norm(q-v,axis=1)>.05).sum(),'most',np.linalg.norm(q-v,axis=1).max().round(1),'lowest',q[:,1].min().round(2),qi[:,1].min().round(2))
    # even out what the bend stretched: a few gentle smoothing passes on the displacement only
    import scipy.sparse as sp
    key=np.unique(np.round(v,4),axis=0,return_inverse=True)[1].ravel(); nk=key.max()+1; E=np.vstack([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); E=key[E]; A=sp.coo_matrix((np.ones(len(E)*2),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(nk,nk)).tocsr(); A.data[:]=1; A=sp.diags(1/np.maximum(np.asarray(A.sum(1)).ravel(),1))@A; cnt=np.bincount(key,minlength=nk)
    def relax(P0,P1,n):
        d=np.stack([np.bincount(key,(P1-P0)[:,k],nk)/cnt for k in range(3)],1); m=np.linalg.norm(d,axis=1)>.05
        for _ in range(n): d2=A@d; d[m]=.5*d[m]+.5*d2[m]
        return P0+d[key]
    q=relax(v,q,6); qi=relax(vi,qi,6)
    q=relax(v,plump(q,v,False),4); qi=relax(vi,plump(qi,v,True),4)
    for P in(q,qi): low=P[:,1]<0; P[low,1]=0
    fn=lambda P:np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]])
    n0=fn(v); n1=fn(q); print('area change',(np.linalg.norm(n1,axis=1).sum()/np.linalg.norm(n0,axis=1).sum()).round(3))
    Z['v'],Z['vi']=q,qi; import os; os.makedirs('/home/claude/work/digi',exist_ok=True); np.savez('/home/claude/work/digi/body_full.npz',**Z)
