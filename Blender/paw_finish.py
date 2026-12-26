"""skins the paw and works out its inflated shape -> paw_final.npz; then checks that no skin shows through in many poses"""
import numpy as np, trimesh, sys
from bindlib import *
P=np.load('paw_posed.npz'); Q=np.load('paw_shape.npz'); v,f,V2,K=Q['V'],Q['F'],Q['VI'],Q['K']; p,part,kind,anc=P['v'],P['p'],P['kind'],P['anchor']; q,R,ti,b=carry(p,part,kind,anc,v,f,V2)
from scipy.spatial import cKDTree
base=part==0; q[base]=V2[cKDTree(v).query(p[base])[1]]; w=(K[f[ti]]*b[...,None]).sum(1); w[base]=K[cKDTree(v).query(p[base])[1]]
for k in np.unique(part):
    if kind[k]=='rigid': i_,b_=bind(anc[k][None],v,f); w[part==k]=(K[f[i_]]*b_[...,None]).sum(1)[0]
# smooth shading straight from the shape, not from its triangles
from scipy import ndimage as nd
fd=np.load('field.npz'); gr=np.gradient(fd['f'],float(fd['H'])); smooth_n=lambda x:(lambda g:g/np.maximum(np.linalg.norm(g,axis=1,keepdims=True),1e-9))(np.stack([nd.map_coordinates(k,((x-fd['lo'])/float(fd['H'])).T,order=1,mode='nearest') for k in gr],1)); N=P['n'].copy(); far=((p-Q['ELB'])@Q['fa'])>Q['CUT']+3; N[base&far]=smooth_n(p[base&far]); flat=np.isin(part,[2,3,4,5]); sn=smooth_n(p); up=flat&((N*sn).sum(1)>.9); N[up]=sn[up]
w=np.round(w,4); w/=w.sum(1,keepdims=True)
cs=[(np.linalg.norm(p[part==k].mean(0)-P['lock']),k) for k in np.unique(part) if kind[k]=='rigid']; lk=min(cs)[1]; locki=P['lock']+q[part==lk].mean(0)-p[part==lk].mean(0)
np.savez('paw_final.npz',rest=p,infl=q,n=N,w=w,t=P['t'],m=P['m'],lock=P['lock'],locki=locki,lockn=P['lockn']); print('paw',len(p),'points',len(P['t']),'triangles; lock',P['lock'].round(1),'inflated',locki.round(1))
# ---- poses: does his skin come through the glove?
Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); BN=[str(x) for x in Z['BN']]; W=Z['W'].astype(float); mem=(Z['v'][:,0]>96); ax=np.array; EL,HA=Q['ELB'],Q['O']; ua,fa_=BN.index('upper_arm.L'),BN.index('forearm.L'); hand=[i for i,x in enumerate(BN) if not x.endswith('.L.001') and any(x.startswith(k) for k in('hand','palm','f_','thumb'))]
BW=np.c_[W[:,ua],W[:,fa_],W[:,hand].sum(1)]; BW/=np.maximum(BW.sum(1,keepdims=True),1e-6); idx=np.flatnonzero(mem&(W[:,[ua,fa_]+hand].sum(1)>.9)); fing=W[:,[i for i in hand if BN[i].startswith(('f_','thumb'))]].sum(1)>.15; idx=idx[~fing[idx]]
def rot(axis,g):
    axis=np.array(axis,float)/np.linalg.norm(axis); g=np.radians(g); C=np.array([[0,-axis[2],axis[1]],[axis[2],0,-axis[0]],[-axis[1],axis[0],0]]); return np.eye(3)+np.sin(g)*C+(1-np.cos(g))*C@C
def pose(x,w_,elbow,wx,wz,tw):
    fa=(HA-EL)/np.linalg.norm(HA-EL); Rf=rot((0,1,0),-elbow); Rh=Rf@rot((0,1,0),wx)@rot((0,0,1),wz)@rot(fa,tw); xf=(x-EL)@Rf.T+EL; hj=(HA-EL)@Rf.T+EL; xh=(x-HA)@Rh.T+hj; return w_[:,:1]*x+w_[:,1:2]*xf+w_[:,2:3]*xh
bf=P['m']==0; g=trimesh.Trimesh(v,f,process=False)
for lab,B,G in(('rest',Z['v'],v),('inflated',Z['vi'],V2)):
    for e,wx,wz,tw in((0,0,0,0),(60,0,0,0),(110,0,0,0),(0,50,0,0),(0,-50,0,0),(0,0,50,0),(0,0,-50,0),(0,0,0,70),(0,0,0,-70),(80,30,30,50)):
        bp=pose(B[idx].astype(float),BW[idx],e,wx,wz,tw); gp=pose(G,K,e,wx,wz,tw); m=trimesh.Trimesh(gp,f,process=False); c,d,t_=trimesh.proximity.closest_point(m,bp); h=((bp-c)*m.face_normals[t_]).sum(1); Qe=pose(np.array([EL+(HA-EL)/np.linalg.norm(HA-EL)*(Q['CUT']+1.5)]),np.array([[.3,.7,0.]]),e,wx,wz,tw)
        # only skin that lies under the glove counts: its closest glove point is not on the open edge
        E=np.sort(np.vstack([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]),1); u_,ct=np.unique(E,axis=0,return_counts=True); edge=np.unique(u_[ct==1]); el=np.isin(f[t_],edge).any(1); out=(h>0)&~el; print('%-9s elbow %3d wrist %3d %3d twist %3d: skin points outside %d, worst %.1f cm'%(lab,e,wx,wz,tw,out.sum(),h[out].max() if out.any() else 0),(B[idx][out].mean(0).round() if out.any() else ''))
