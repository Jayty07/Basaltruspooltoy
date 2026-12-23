"""Voxel distance fields of the posed body (1 cm): whole body, and each forearm + hand (+ a little upper arm)."""
import numpy as np
from scipy import ndimage as nd
from scipy.spatial import cKDTree
import posebody as pb
D=np.load('posedA.npz',allow_pickle=True); F=D['F']; W=pb.Z['W']; BN=pb.BN
LO=np.array([-142,92,-156.]); HI=np.array([142,235,60.]); H=1.0; N=((HI-LO)/H).astype(int)+1
def surf(v,F=F,extra=None):
    t=v[F]
    if extra is not None: t=np.concatenate([t,extra])
    k=((t.max(1)>LO)&(t.min(1)<HI)).all(1); t=t[k]; P=[]
    n=np.ceil(np.maximum(np.linalg.norm(t[:,1]-t[:,0],axis=1),np.maximum(np.linalg.norm(t[:,2]-t[:,0],axis=1),np.linalg.norm(t[:,2]-t[:,1],axis=1)))/.45).astype(int)+1
    for m in np.unique(n):
        q=t[n==m]; i,j=np.meshgrid(np.arange(m+1),np.arange(m+1)); s=(i+j)<=m; a,b=(i[s]/m)[None,:,None],(j[s]/m)[None,:,None]; P.append((q[:,None,0]*(1-a-b)+q[:,None,1]*a+q[:,None,2]*b).reshape(-1,3))
    P=np.vstack(P); I=np.round((P-LO)/H).astype(int); I=I[((I>=0)&(I<N)).all(1)]; o=np.zeros(N,bool); o[tuple(I.T)]=True; return o
def solid(v):
    s0=surf(v); s=nd.binary_dilation(s0,iterations=2); lab,_=nd.label(~s); out=np.zeros(N,bool); ids=set(np.unique(lab[[0,-1]]))
    big=np.bincount(lab.ravel()); ids={i for i in ids if i and big[i]>50000}; print('outside comps',ids,'inside share',1-np.isin(lab,list(ids)).mean()); return nd.binary_erosion(~np.isin(lab,list(ids)),iterations=2,border_value=1)|s0
def sd(o): return (nd.distance_transform_edt(~o)-nd.distance_transform_edt(o))*H
G=np.stack(np.meshgrid(*[np.arange(n) for n in N],indexing='ij'),-1)*H+LO
arm={}
if __name__=='__main__':
    out={}
    for n,v in(('rest',D['v']),('infl',D['vi'])):
        o=solid(v); out['body_'+n]=sd(o).astype(np.float32); tr=cKDTree(v)
        for s,sf in(('L','.L'),('R','.L.001')):
            fw=sum(W[:,i] for i,b in enumerate(BN) if 'forearm'+sf in pb.chain(b)); uw=sum(W[:,i] for i,b in enumerate(BN) if 'upper_arm'+sf in pb.chain(b))
            R1,t1=pb.TR['upper_arm'+sf]; p1=np.array(pb.BP['upper_arm'+sf]);p2=np.array(pb.BP['forearm'+sf]); e=R1@p2+t1; d=R1@(p2-p1); d/=np.linalg.norm(d)
            mem=(fw>.5)|((uw>.5)&(((v-e)@d)>-13))
            f=F[mem[F].all(1)]; e_=np.vstack([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]); es=np.sort(e_,1); u,ix,c=np.unique(es,axis=0,return_index=True,return_counts=True); be=e_[ix[c==1]]
            # cap the cut end(s)
            from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
            l=connected_components(coo_matrix((np.ones(len(be)),(be[:,0],be[:,1])),(len(v),)*2),False)[1]; caps=[]
            for g in np.unique(l[be[:,0]]):
                q=be[l[be[:,0]]==g]; c0=v[np.unique(q)].mean(0); caps.append(np.stack([v[q[:,0]],v[q[:,1]],np.repeat(c0[None],len(q),0)],1))
            sf_=surf(v,f,np.concatenate(caps)); lb,_=nd.label(~sf_); a=lb!=lb[0,-1,0]; a=nd.binary_opening(a,iterations=2); l2,c=nd.label(a); a=l2==np.argmax(np.bincount(l2.ravel())[1:])+1; q=np.argwhere(a)*H+LO; print(n,s,'arm voxels',a.sum(),'x',q.min(0).round(),q.max(0).round()); out[f'arm{s}_{n}']=a
    np.savez_compressed('sdf.npz',**out)
