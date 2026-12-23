"""Carries modelled parts from a rest surface onto its inflated version."""
import numpy as np, trimesh
def vnorm(v,f):
    fn=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]); n=np.zeros_like(v)
    for k in range(3): np.add.at(n,f[:,k],fn)
    return n/(np.linalg.norm(n,axis=1,keepdims=True)+1e-12)
def bind(p,v,f):
    m=trimesh.Trimesh(v,f,process=False); q,d,i=trimesh.proximity.closest_point(m,p); b=trimesh.triangles.points_to_barycentric(v[f[i]],q); return i,np.clip(b,0,1)/np.clip(b,0,1).sum(1,keepdims=True)
def carry(p,part,kind,anchor,v,f,v2,rad=7.0):
    n,n2=vnorm(v,f),vnorm(v2,f); i,b=bind(p,v,f); ev=lambda a:(a[f[i]]*b[...,None]).sum(1); s,s2=ev(v),ev(v2); nn,m2=ev(n),ev(n2); nn/=np.linalg.norm(nn,axis=1,keepdims=True); m2/=np.linalg.norm(m2,axis=1,keepdims=True); h=((p-s)*nn).sum(1,keepdims=True); r=p-s-h*nn
    out=s2+h*m2+r; R=np.tile(np.eye(3),(len(p),1,1))
    for k in np.unique(part):
        if kind[k]!='rigid': continue
        a=anchor[k]; d=np.linalg.norm(v-a,axis=1); w=np.exp(-(d/rad)**2)*(d<2.5*rad); sel=w>1e-3
        if sel.sum()<4: sel=np.argsort(d)[:12]; w[sel]=1
        A,B,ww=v[sel],v2[sel],w[sel]/w[sel].sum(); ca,cb=ww@A,ww@B; U,_,Vt=np.linalg.svd(((B-cb)*ww[:,None]).T@(A-ca)); Q=U@np.diag([1,1,np.sign(np.linalg.det(U@Vt))])@Vt
        ia,ba=bind(a[None],v,f); a2=(v2[f[ia]]*ba[...,None]).sum(1)[0]; a1=(v[f[ia]]*ba[...,None]).sum(1)[0]; e=part==k; out[e]=(p[e]-a1)@Q.T+a2; R[e]=Q
    return out,R,i,b
