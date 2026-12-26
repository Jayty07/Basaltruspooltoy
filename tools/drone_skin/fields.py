"""everything the paint needs to know about each spot on the skin -> /tmp/df/*.npy (flat lists over the covered texels)"""
import sys,time,numpy as np,cv2; sys.path.insert(0,'/home/claude/drone'); from base import *
from scipy.spatial import cKDTree; from scipy import ndimage as nd, sparse; from scipy.sparse.csgraph import dijkstra
os.makedirs('/tmp/df',exist_ok=True); t0=time.time(); say=lambda *a:print('%5.0f s'%(time.time()-t0),*a,flush=True); sv=lambda n,a:np.save(f'/tmp/df/{n}.npy',a)
M=load(); V,F=M['verts'].astype(np.float64),M['tris']; I,B=raster(M,force=True); on=np.asarray(I)>=0; f=np.asarray(I)[on]; b=np.asarray(B)[on]; sv('on',on); n=len(f); say('texels',n)
P=at(V,F,f,b).astype(np.float32); sv('P',P)
# one normal per place: corners split by the texture layout share it
key=np.unique(np.round(V,3),axis=0,return_inverse=True)[1].ravel(); nk=key.max()+1; K=key[F]; Vk=np.zeros((nk,3)); Vk[key]=V
fn=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); Nk=np.zeros((nk,3)); [np.add.at(Nk,K[:,i],fn) for i in range(3)]; Nk/=np.maximum(np.linalg.norm(Nk,axis=1),1e-9)[:,None]; N=at(Nk[key],F,f,b); N/=np.maximum(np.linalg.norm(N,axis=1),1e-9)[:,None]; sv('N',N.astype(np.float32)); say('normals')
# which part of him: shares of the bones
W,names,par=M['weights'],list(M['bone_names']),M['bone_parent']
def part(x):
    c=[x]
    while par.get(c[-1]): c.append(par[c[-1]])
    has=lambda *s:any(any(q.startswith(z) for z in s) for q in c)
    if has('spine.006'): return 4
    if has('hand','f_','thumb','palm'): return 6
    if has('upper_arm','forearm'): return 1
    if has('foot','toe','heel'): return 7
    if has('thigh','shin'): return 2
    if has('spine.004','spine.005','spine.017','spine.018'): return 3
    return 0
pt=np.array([part(x) for x in names]); print({k:[n_ for n_,q in zip(names,pt) if q==k][:12] for k in range(8)})
sh=np.stack([W[:,pt==k].sum(1) for k in range(8)],-1); sh/=np.maximum(sh.sum(1,keepdims=True),1e-9); sv('part',at(sh,F,f,b).astype(np.float32)); say('parts')
# panels of the pattern
L=np.load('/home/claude/bl/keep/panels.npz',allow_pickle=True)['L']; print('panel faces',L.shape); sv('panel',L[f].astype(np.uint8))
# distance over the skin from the middle of the chest, and from the valve
from scipy.spatial import cKDTree as KD
E=np.concatenate([K[:,[0,1]],K[:,[1,2]],K[:,[2,0]]]); E=np.unique(np.sort(E,1),axis=0); E=E[E[:,0]!=E[:,1]]
# shortcuts over the far corner of each neighbouring pair of triangles make the way over the mesh nearly straight
ed={}
for t in range(len(K)):
    for i in range(3):
        a,c,o=K[t,i],K[t,(i+1)%3],K[t,(i+2)%3]; ed.setdefault((min(a,c),max(a,c)),[]).append(o)
X=np.array([v for v in ed.values() if len(v)==2 and v[0]!=v[1]]); E=np.unique(np.sort(np.concatenate([E,X]),1),axis=0)
# parts that only touch (spikes sunk into the body) are joined at their nearest places
G=sparse.coo_matrix((np.linalg.norm(Vk[E[:,0]]-Vk[E[:,1]],axis=1)+1e-4,(E[:,0],E[:,1])),shape=(nk,nk)).tocsr(); nc,lab=sparse.csgraph.connected_components(G,directed=False); say('pieces',nc)
main=np.bincount(lab).argmax(); T=KD(Vk[lab==main]); idm=np.where(lab==main)[0]; ex=[]
for c in range(nc):
    if c==main: continue
    q=np.where(lab==c)[0]; d,j=T.query(Vk[q]); o=d.argsort()[:max(4,len(q)//8)]; ex+=[(q[k],idm[j[k]],d[k]+.01) for k in o]
ex=np.array(ex); G=G+sparse.coo_matrix((ex[:,2],(ex[:,0].astype(int),ex[:,1].astype(int))),shape=(nk,nk)).tocsr() if len(ex) else G
out={}
for nm,src in(('chest',(0,178.,52.)),('valve',(7.,143.,37.6))):
    s=KD(Vk).query(np.array(src))[1]; d=dijkstra(G,directed=False,indices=s); d=np.where(np.isinf(d),np.nanmax(d[~np.isinf(d)]),d)
    A=(G>0).astype(float); dg=np.asarray(A.sum(1)).ravel(); 
    for _ in range(6): d=.5*d+.5*np.asarray(A@d).ravel()/np.maximum(dg,1)
    out[nm]=d; sv('geo_'+nm,at(d[key],F,f,b).astype(np.float32)); print(nm,'farthest',d.max())
np.savez('/tmp/df/mesh.npz',Vk=Vk,Nk=Nk,K=K,key=key,geo=out['chest'],geov=out['valve']); say('distances')
