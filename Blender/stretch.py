import numpy as np,sys
from scipy import sparse as sp; from scipy.sparse.csgraph import connected_components
Q=np.load('/tmp/panels.npz'); K,P,L,names=Q['K'],Q['P'],Q['L'],Q['names']; uv=np.load(sys.argv[1] if len(sys.argv)>1 else '/tmp/uv_raw.npy'); area=Q['area']
def islands(uv):
    q=np.unique(np.c_[K.ravel(),np.round(uv.reshape(-1,2)*1e5).astype(np.int64)],axis=0,return_inverse=True)[1].reshape(-1,3); n=q.max()+1; e=np.r_[q[:,:2],q[:,1:]]; _,c=connected_components(sp.coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(n,n))); return np.unique(c[q[:,0]],return_inverse=True)[1].ravel()
def jac(uv):
    a,b,c=(P[K[:,i]] for i in range(3)); e1,e2=b-a,c-a; l=np.linalg.norm(e1,axis=1); X=e1/np.maximum(l,1e-9)[:,None]; n=np.cross(e1,e2); nn=np.linalg.norm(n,axis=1); Y=np.cross(n/np.maximum(nn,1e-9)[:,None],X); x2,y2=(e2*X).sum(1),(e2*Y).sum(1); d1,d2=uv[:,1]-uv[:,0],uv[:,2]-uv[:,0]; Ju=d1/np.maximum(l,1e-9)[:,None]; Jv=(d2-Ju*x2[:,None])/np.maximum(y2,1e-9)[:,None]; return Ju,Jv          # uv per cm along x, y
def measure(uv,isl):
    Ju,Jv=jac(uv); A,B,C=(Ju**2).sum(1),(Jv**2).sum(1),(Ju*Jv).sum(1); r=np.sqrt(((A-B)/2)**2+C**2); s1,s2=np.sqrt((A+B)/2+r),np.sqrt(np.maximum((A+B)/2-r,0)); det=Ju[:,0]*Jv[:,1]-Ju[:,1]*Jv[:,0]; ua=np.abs(det)*area; m=np.sqrt(np.bincount(isl,ua)/np.maximum(np.bincount(isl,area),1e-9)); return s1/m[isl],s2/m[isl],det,m
if __name__=='__main__':
    isl=islands(uv); s1,s2,det,m=measure(uv,isl); ni=isl.max()+1; ar=np.bincount(isl,area); sg=np.sign(np.bincount(isl,det*area)); fl=(det*sg[isl]<0); print(ni,'pieces; flipped faces',fl.sum(),'skin with stretch >1.6: %.1f%%, squeezed <0.6: %.1f%%'%(100*area[s1>1.6].sum()/area.sum(),100*area[s2<.6].sum()/area.sum()))
    for i in np.argsort(-ar)[:46]: f=isl==i; nm=names[L[f][0]-1]; w=area[f]; print('%-16s %5d faces %7.0f cm2  biggest %.2f smallest %.2f (5/95%%) flipped %d'%(nm,f.sum(),ar[i],np.percentile(s1[f],95),np.percentile(s2[f],5),fl[f].sum()))
    print('small pieces under 80 cm2:',(ar<80).sum())
