"""weld boolean slivers, wall coordinates t (0 = arch middle, 1 = thigh wall)"""
import numpy as np
D=np.load('cut.npz'); V=D['V'].copy();T=D['T'].copy();mi=D['mi'].copy();U=D['U'].copy();oid=D['oid'].copy(); n=len(V); _v=np.load('/home/claude/work/body.npz')['v']; oid[np.linalg.norm(V-_v[np.clip(oid,0,None)],axis=1)>1e-2]=-1
adj=[set() for _ in range(n)]
for a,b,c in T: adj[a]|={b,c};adj[b]|={a,c};adj[c]|={a,b}
rep=np.arange(n)
def find(i):
    while rep[i]!=i: i=rep[i]
    return i
E=np.unique(np.sort(np.vstack([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]),1),axis=0)
isnew=oid<0; cand=E[isnew[E].any(1)]; L=np.linalg.norm(V[cand[:,0]]-V[cand[:,1]],axis=1); merged=0
for i in np.argsort(L):
    a,b=map(find,cand[i])
    if a==b or b not in adj[a]: continue
    if np.linalg.norm(V[a]-V[b])>1.1: continue
    if len(adj[a]&adj[b])!=2: continue
    if not isnew[a] and not isnew[b]: continue
    if isnew[a] and not isnew[b]: a,b=b,a       # keep a
    if isnew[a] and isnew[b]: V[a]=(V[a]+V[b])/2
    rep[b]=a; merged+=1
    for c in adj[b]:
        adj[c].discard(b)
        if c!=a: adj[c].add(a); adj[a].add(c)
    adj[a].discard(b); adj[a].discard(a)
R=np.array([find(i) for i in range(n)]); T=R[T]; ok=(T[:,0]!=T[:,1])&(T[:,1]!=T[:,2])&(T[:,0]!=T[:,2]); T,mi,U=T[ok],mi[ok],U[ok]
u,inv=np.unique(T,return_inverse=True); V=V[u];oid=oid[u];T=inv.reshape(-1,3)
def edges(T):
    e=np.sort(np.vstack([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]),1); return np.unique(e,axis=0,return_counts=True)
e,c=edges(T); print('merged',merged,'verts',len(V),'tris',len(T),'edge counts',np.bincount(c),'new verts',(oid<0).sum(),'short',(np.linalg.norm(V[e[:,0]]-V[e[:,1]],axis=1)<0.4).sum())
np.savez('welded.npz',V=V,T=T,mi=mi,U=U,oid=oid)
seam=np.intersect1d(np.unique(T[mi==1]),np.unique(T[mi==0]))
B=np.load('/home/claude/work/body.npz',allow_pickle=True); W=B['W'];BN=list(B['BN'])
import cv2,glob
t=cv2.imread('/home/claude/basaltruspooltoy/Assets/Basaultus/Textures/Basaultus_BaseColor.png'); print(t.shape)
s=np.isin(T,seam)&(mi==0)[:,None]; uu=U[s]; col=t[np.clip(((1-uu[:,1])*t.shape[0]).astype(int),0,t.shape[0]-1),np.clip((uu[:,0]*t.shape[1]).astype(int),0,t.shape[1]-1)]; print('seam colour bgr median',np.median(col,0),'p10',np.percentile(col,10,0),'p90',np.percentile(col,90,0))
print('seam z,y range',V[seam].min(0),V[seam].max(0))
