from tools2 import *; from places2 import spot
from scipy import sparse
_m=np.load('/tmp/df/mesh.npz'); Vk,Kf,key=_m['Vk'],_m['K'],_m['key']; nk=len(Vk); _I,_B=raster(None); f_=np.asarray(_I)[on]; b_=np.asarray(_B)[on]
_E=np.concatenate([Kf[:,[0,1]],Kf[:,[1,2]],Kf[:,[2,0]]]); _E=np.unique(np.sort(_E,1),axis=0); _E=_E[_E[:,0]!=_E[:,1]]; _w=1/np.maximum(np.linalg.norm(Vk[_E[:,0]]-Vk[_E[:,1]],axis=1),.15)
_A=sparse.coo_matrix((np.r_[_w,_w],(np.r_[_E[:,0],_E[:,1]],np.r_[_E[:,1],_E[:,0]])),shape=(nk,nk)).tocsr(); _d=np.maximum(np.asarray(_A.sum(1)).ravel(),1e-9)
_fn=np.cross(Vk[Kf[:,1]]-Vk[Kf[:,0]],Vk[Kf[:,2]]-Vk[Kf[:,0]]); _ar=np.linalg.norm(_fn,axis=1)*.5
Lf=np.load('/home/claude/bl/keep/panels.npz',allow_pickle=True)['L']
def onskin(v):
    """a value per place of the mesh -> per texel"""
    t=Kf[f_]; w=b_; return (v[t[:,0]]*(1-w[:,0]-w[:,1])+v[t[:,1]]*w[:,0]+v[t[:,2]]*w[:,1]).astype(np.float32)
def zone(face,n=14,lim=3.):
    """signed distance (cm, + inside) to a set of faces, its ragged edge ironed out over the mesh"""
    s=np.where(face,1.,-1.); f=np.zeros(nk); a=np.zeros(nk)
    for i in range(3): np.add.at(f,Kf[:,i],s*_ar); np.add.at(a,Kf[:,i],_ar)
    f/=np.maximum(a,1e-9)
    for _ in range(n): f=.4*f+.6*(_A@f)/_d
    # how steep it is, per face, then per place
    e1=Vk[Kf[:,1]]-Vk[Kf[:,0]]; e2=Vk[Kf[:,2]]-Vk[Kf[:,0]]; d1=f[Kf[:,1]]-f[Kf[:,0]]; d2=f[Kf[:,2]]-f[Kf[:,0]]; nn=np.maximum((_fn*_fn).sum(1),1e-12); g=(d1[:,None]*np.cross(e2,_fn)+d2[:,None]*np.cross(_fn,e1))/nn[:,None]; gl=np.linalg.norm(g,axis=1); G=np.zeros(nk)
    for i in range(3): np.add.at(G,Kf[:,i],gl*_ar)
    G/=np.maximum(a,1e-9)
    for _ in range(3): G=.4*G+.6*(_A@G)/_d
    return np.clip(onskin(f/np.maximum(G,.03)),-lim,lim)
def cells(scale,which,turn=0.):
    b,c=hexgrid(scale,which,turn); m=np.flatnonzero(b>-50); k=c[m].astype(np.int64)*256+panel[m]; u,j=np.unique(k,return_inverse=True); i=np.full(len(P),-1,np.int64); i[m]=j; return b,i,len(u)
def percell(i,n,v):
    m=i>=0; c=np.bincount(i[m],minlength=n); s=np.bincount(i[m],weights=v[m],minlength=n)/np.maximum(c,1); return s,c
