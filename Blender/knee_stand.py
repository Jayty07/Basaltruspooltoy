"""The knee, shaped in the pose the avatar stands in (stand.py), then taken back to the model's own pose. The bend is spread over the whole new knee: the joint sits far behind
the kneecap, so a short change-over from thigh to shin would squeeze or tear the skin in front of it."""
import numpy as np, subprocess, sys, scipy.sparse as sp, scipy.sparse.linalg as sl
from stand import *
Z=dict(np.load('/home/claude/work/digi/before_knee.npz',allow_pickle=True)); BN=[str(b) for b in Z['BN']]; W=Z['W'].astype(float); M=bones(True); F=Z['F']; S={k:skin(Z[k].astype(float),W,BN,M) for k in('v','vi')}
if '--weights' not in sys.argv: np.savez('/tmp/stand_in.npz',**{**Z,**S}); subprocess.check_call([sys.executable,'knee_blend.py','/tmp/stand_in.npz','/tmp/stand_out.npz'])
N=np.load('/tmp/stand_out.npz',allow_pickle=True); zone=N['zone']; X=N['v']; E=np.unique(np.sort(np.vstack([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]),1),axis=0); n=len(X); l=1/np.maximum(np.linalg.norm(X[E[:,0]]-X[E[:,1]],axis=1),.05)
A=sp.coo_matrix((np.r_[l,l],(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(n,n)).tocsr(); L=sp.identity(n)-sp.diags(1/np.maximum(np.asarray(A.sum(1)).ravel(),1e-9))@A; W2=W.copy()
for s in 'LR':
    t,h=BN.index('thigh.'+s),BN.index('shin.'+s); tot=W[:,t]+W[:,h]; r=W[:,h]/np.maximum(tot,1e-9); I=np.where((zone>.12)&(tot>.5)&((X[:,0]>0)==(s=='L')))[0]; R=np.setdiff1d(np.arange(n),I); Q=(L@L).tocsr(); r2=r.copy(); r2[I]=np.clip(sl.spsolve(Q[I][:,I].tocsc(),-(Q[I][:,R]@r[R])),0,1); print(s,'knee points',len(I),'share of the shin was %.2f-%.2f'%tuple(np.percentile(r[I],[5,95])),'now %.2f-%.2f'%tuple(np.percentile(r2[I],[5,95])),'steepest %.3f -> %.3f per cm'%tuple(np.percentile(np.abs(q[E[:,0]]-q[E[:,1]])[np.isin(E,I).any(1)]*l[np.isin(E,I).any(1)],98) for q in(r,r2)))
    W2[I,h]=tot[I]*r2[I]; W2[I,t]=tot[I]*(1-r2[I])
Z['W']=W2.astype(np.float32); own=zone>0
for k in('v','vi'):
    y=unskin(N[k],W2,BN,M); Z[k]=np.where((own|(np.abs(W2-W).max(1)>1e-6))[:,None],y,Z[k]); print(k,'in the model pose moved up to %.1f cm'%np.linalg.norm(Z[k]-np.load('/home/claude/work/digi/before_knee.npz')[k],axis=1).max())
np.savez('/home/claude/work/digi/body_full.npz',**Z)
