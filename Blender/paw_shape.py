"""Bapper paw, the rubber itself: a long smooth glove over the forearm (from just before the elbow) that ends in one big round mitt.
Rest and inflated shape with the same triangles, and skin weights -> paw_shape.npz (left; model cm)"""
import numpy as np, trimesh, pymeshlab
from scipy import ndimage as nd
from scipy.spatial import cKDTree
from skimage import measure
Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); v,vi,W=Z['v'].astype(float),Z['vi'].astype(float),Z['W'].astype(float); BN=[str(b) for b in Z['BN']]; F=Z['F']
ELB=np.array([97.1,192.1,-5.1]); O=np.array([144.2,199.2,-.5]); nrm=lambda a:np.asarray(a,float)/np.linalg.norm(a)
fa=nrm(O-ELB); a=nrm([.98,.12,.08]); u=nrm(np.array([0,1.,0])-a*a[1]); w=np.cross(a,u)          # out of the hand, up (back of the hand), forward (thumb side)
CUT=6.0          # the glove starts this far (cm) past the elbow joint
arm=np.array([(not b.endswith('.L.001')) and any(b.startswith(k) for k in('upper_arm','forearm','hand','palm')) for b in BN]); fing=np.array([(not b.endswith('.L.001')) and any(b.startswith(k) for k in('f_','thumb')) for b in BN])
mem=(W[:,arm].sum(1)>.5)&(v[:,0]>0); FA=F[mem[F].all(1)]
def loc(p): d=p-O; return np.stack([d@a,d@w,d@u],-1)          # s out, t to the thumb side, h up
# ---- grid
H=.8; lo=np.array([84.,140.,-62.]); hi=np.array([246.,258.,62.]); n=np.ceil((hi-lo)/H).astype(int); G=np.stack(np.meshgrid(*[lo[i]+H*np.arange(n[i]) for i in range(3)],indexing='ij'),-1)
m=trimesh.Trimesh(v,FA,process=False); pts,fi=trimesh.sample.sample_surface(m,260000,seed=1); fn=m.face_normals[fi]
d,i=cKDTree(pts).query(G.reshape(-1,3),k=6,workers=2); s_=((G.reshape(-1,3)[:,None]-pts[i])*fn[i]).sum(-1).mean(1); body=(np.where(s_<0,-1,1)*d[:,0]).reshape(G.shape[:3])
glove=nd.gaussian_filter(np.clip(body,-14,40),2.6/H)-1.7          # a smooth sleeve a good centimetre off the skin
def smin(x,y,k): h=np.clip(.5+.5*(y-x)/k,0,1); return y*(1-h)+x*h-k*h*(1-h)
L=loc(G); 
def ell(c,r): q=(L-np.array(c))/np.array(r); k0=np.linalg.norm(q,axis=-1); k1=np.linalg.norm(q/np.array(r),axis=-1); return k0*(k0-1)/np.maximum(k1,1e-6)
# one smooth padded mitt: a long round bulb, a little flatter than wide, the wrist runs into it without a step
glove=glove+np.clip(L[...,0]-1,0,None)*3          # the sleeve ends at the wrist (the thumb is tucked in)
bulb=smin(ell((37,0,0),(38,37.5,31.5)),ell((14,0,0),(26,27,24.5)),16); fx=np.stack([(G-ELB)@fa],-1)[...,0]; ax=np.linalg.norm(G-ELB-fx[...,None]*fa,axis=-1); core=np.min([np.linalg.norm(G-(ELB+fa*k_),axis=-1)-np.interp(k_,[14,20,44,58],[24.,25.5,27.,23.5]) for k_ in np.arange(14,58.1,2.)],0); f=smin(smin(glove,core,8.),bulb,17.)          # and is filled out at the wrist, so arm and paw make one smooth club
f=nd.gaussian_filter(f,3.0/H); np.savez('field.npz',lo=lo,H=H,f=f.astype(np.float32))
V,T,_,_=measure.marching_cubes(np.pad(f,1,constant_values=50),0.); V=(V-1)*H+lo; M=trimesh.Trimesh(V,T); 
if M.volume<0: M.invert()
M=max(M.split(only_watertight=False),key=lambda q:q.area)
# cut it open before the elbow
M=trimesh.intersections.slice_mesh_plane(M,fa,ELB+fa*CUT,cap=False); print('volume part',len(M.faces),M.bounds.round())
ms=pymeshlab.MeshSet(); ms.add_mesh(pymeshlab.Mesh(M.vertices,M.faces)); ms.meshing_merge_close_vertices(threshold=pymeshlab.PureValue(.05)); ms.meshing_isotropic_explicit_remeshing(iterations=10,targetlen=pymeshlab.PureValue(3.25),featuredeg=180,adaptive=False); q=ms.current_mesh(); V=q.vertex_matrix(); T=q.face_matrix(); M=trimesh.Trimesh(V,T,process=False); print('rubber',len(V),'points',len(T),'triangles, open edges',len(trimesh.grouping.group_rows(M.edges_sorted,require_count=1)))
gr=np.gradient(f,H); at=lambda A,p:nd.map_coordinates(A,((p-lo)/H).T,order=1,mode='nearest')
def grad(p): g_=np.stack([at(x,p) for x in gr],1); return g_/np.maximum(np.linalg.norm(g_,axis=1,keepdims=True),1e-9)
E0=np.sort(np.vstack([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]),1); uq,ct=np.unique(E0,axis=0,return_counts=True); rimv=np.unique(uq[ct==1]); free=~np.isin(np.arange(len(V)),rimv)
for _ in range(4): V[free]-=(at(f,V[free])[:,None]*grad(V[free]))
# ---- inflated: the glove goes with the forearm's own swelling, the paw grows a little all round
b=np.flatnonzero(mem); tr=cKDTree(v[b]); dl=(vi-v)[b]
def soft(p,k=60,sg=4.5): d,j=tr.query(p,k=k); w_=np.exp(-((d-d[:,:1])/sg)**2); w_/=w_.sum(1,keepdims=True); return (dl[j]*w_[...,None]).sum(1),j,w_
D,j,w_=soft(V); L=loc(V); sm=lambda x,p,q:(lambda t:t*t*(3-2*t))(np.clip((x-p)/(q-p),0,1)); g=sm(L[:,0],-14,14)[:,None]; C=O+a*34; grow=(V-C)*.18+a*5.
VI=V+D*(1-g)+grow*g
E=np.unique(np.sort(np.vstack([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]),1),axis=0); deg=np.bincount(E.ravel(),minlength=len(V)).astype(float); 
def lap(x,it):
    for _ in range(it): s=np.zeros_like(x); np.add.at(s,E[:,0],x[E[:,1]]); np.add.at(s,E[:,1],x[E[:,0]]); x=.5*x+.5*s/deg[:,None]
    return x
VI=V+lap(VI-V,34)
# never closer to the inflated skin than a centimetre
mi=trimesh.Trimesh(vi,FA,process=False)
for _ in range(40):
    pc,dd,ti=trimesh.proximity.closest_point(mi,VI); nn=mi.face_normals[ti]; h=((VI-pc)*nn).sum(1); near=(L[:,0]<6); push=np.where(near,np.clip(1.6-h,0,6),0); 
    if (push>.05).sum()==0: break
    VI=VI+lap((nn*push[:,None]),1)*1.3
pc,dd,ti=trimesh.proximity.closest_point(trimesh.Trimesh(v,FA,process=False),V); h=((V-pc)*m.face_normals[ti]).sum(1); near=L[:,0]<6; print('off the skin at rest: least %.1f median %.1f'%(h[near].min(),np.median(h[near]))); pc,dd,ti=trimesh.proximity.closest_point(mi,VI); h=((VI-pc)*mi.face_normals[ti]).sum(1); print('inflated: least %.1f median %.1f'%(h[near].min(),np.median(h[near])))
# ---- weights: the skin's own under the glove, all hand in the paw
hand=arm.copy(); hand[[BN.index('upper_arm.L'),BN.index('forearm.L')]]=False; hand|=fing; BW=np.c_[W[:,BN.index('upper_arm.L')],W[:,BN.index('forearm.L')],W[:,hand].sum(1)][b]; BW/=np.maximum(BW.sum(1,keepdims=True),1e-6); _,j2,w2=soft(V,24,2.6); K0=lap((BW[j2]*w2[...,None]).sum(1),3); hs=sm(L[:,0],-24,24); K1=np.stack([K0[:,0]*0,1-hs,hs],1); g=sm(L[:,0],-36,-22)[:,None]; K=K0*(1-g)+K1*g; K=lap(K,2)          # the thick club bends softly round the wrist
K/=K.sum(1,keepdims=True)
VI=VI+(lap(VI-V,4)-(VI-V))*.5
np.savez('paw_shape.npz',GN=grad(V),V=V,VI=VI,F=T,K=K,O=O,a=a,u=u,w=w,fa=fa,ELB=ELB,CUT=CUT); print('rest',V.min(0).round(),V.max(0).round(),'inflated',VI.min(0).round(),VI.max(0).round())
