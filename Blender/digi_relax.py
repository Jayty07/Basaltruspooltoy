"""After leg_wrap.py: opens up triangles the bend pinched (inside of ankle and knee), without touching the rest."""
import numpy as np, scipy.sparse as sp
A=np.load('/home/claude/work/final/body_full.npz',allow_pickle=True); B=dict(np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True)); F=A['F']; v0=A['v'].astype(float)
key=np.unique(np.round(v0,4),axis=0,return_inverse=True)[1].ravel(); nk=key.max()+1; E=key[np.vstack([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]])]; Ad=sp.coo_matrix((np.ones(len(E)*2),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(nk,nk)).tocsr(); Ad.data[:]=1; Av=sp.diags(1/np.maximum(np.asarray(Ad.sum(1)).ravel(),1))@Ad; cnt=np.bincount(key,minlength=nk); KF=key[F]
def nrm(P): return np.cross(P[KF[:,1]]-P[KF[:,0]],P[KF[:,2]]-P[KF[:,0]])
def folded(P):
    """triangles facing against the skin around them"""
    n=nrm(P); V=np.zeros((nk,3)); [np.add.at(V,KF[:,k],n) for k in range(3)]; V=Av@V+V; m=V[KF].sum(1); return (n*m).sum(1)<-.1*np.linalg.norm(n,axis=1)*np.linalg.norm(m,axis=1)
W=lambda X:np.stack([np.bincount(key,X[:,j].astype(float),nk)/cnt for j in range(3)],1)
for k in('v','vi'):
    P0=W(A[k]); P=W(B[k]); f0=folded(P0); start=P.copy(); f=folded(P); print(k,'folded before',f0.sum(),'after the bend',f.sum())
    best=(f.sum(),P.copy())
    for it in range(40):
        bad=folded(P)&~f0
        if bad.sum()<best[0]: best=(bad.sum(),P.copy())
        if not bad.any(): break
        w=np.zeros(nk); w[np.unique(KF[bad])]=1; w=np.maximum(w,.6*(Av@w)).clip(0,1); P=P+(.45*w)[:,None]*(Av@P-P); P[:,1]=np.maximum(P[:,1],0)
    P=best[1]; print('   new folds left',(folded(P)&~f0).sum(),'most moved %.1f cm'%np.linalg.norm(P-start,axis=1).max()); B[k]=P[key]
np.savez('/home/claude/work/digi/body_full.npz',**B)
