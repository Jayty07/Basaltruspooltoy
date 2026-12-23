import numpy as np, posebody as pb
from scipy.spatial import cKDTree
from scipy.ndimage import map_coordinates
from scipy.sparse import coo_matrix, diags
from bindlib import *
g=np.load('glove0.npz'); v,f=g['v'],g['f']; P=np.load('binder_posed.npz'); D=np.load('posedA.npz',allow_pickle=True); fI=np.load('glove_fi.npy'); LO=np.array([-142,92,-156.])
W,BN=pb.Z['W'],pb.BN; n=len(v); E=np.vstack([f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]]); A=coo_matrix((np.ones(len(E)),(E[:,0],E[:,1])),(n,n)).tocsr(); A=((A+A.T)>0).astype(float); L=diags(1/np.asarray(A.sum(1)).ravel())@A
ch={s:[i for i,b in enumerate(BN) if f'upper_arm.L{s}' in pb.chain(b)] for s in('','.001')}; fo={s:[i for i,b in enumerate(BN) if f'forearm.L{s}' in pb.chain(b)] for s in('','.001')}
arm=(W[:,ch['']+ch['.001']].sum(1)>.5)
# ---- inflated glove
tr=cKDTree(D['v'][arm]); d,i=tr.query(v,k=10); w=1/(d+.5)**2; disp=((D['vi']-D['v'])[arm][i]*w[...,None]).sum(1)/w.sum(1)[:,None]
for _ in range(12): disp=.4*disp+.6*(L@disp)
V=v+disp; gr=np.stack(np.gradient(fI),-1)
smp=lambda a,x: map_coordinates(a,((x-LO)).T,order=1,mode='nearest')
V[:]=V
for it in range(120):
    val=smp(fI,V); G=np.stack([smp(gr[...,k],V) for k in range(3)],1); G/=np.linalg.norm(G,axis=1,keepdims=True)+1e-9; V-=.5*np.clip(val,-6,6)[:,None]*G
    lp=L@V-V; V+=.45*(lp-(lp*G).sum(1,keepdims=True)*G)
val=smp(fI,V); fa=lambda x:np.cross(x[f[:,1]]-x[f[:,0]],x[f[:,2]]-x[f[:,0]]); a0,a1=np.linalg.norm(fa(v),axis=1),np.linalg.norm(fa(V),axis=1); G=np.stack([smp(gr[...,k],V) for k in range(3)],1)
print('inflated glove: off surface',np.abs(val).max().round(2),'area ratio 1..99%',np.percentile(a1/a0,[1,50,99]).round(2),'flipped tris',((fa(V)*G[f].mean(1)).sum(1)<0).sum())
# symmetric left / right
tm=cKDTree(v*[-1,1,1]); 
# ---- weights on the glove, then on every part vertex
d,i=tr.query(v,k=6); w=1/(d+.5)**2; Wa=W[arm]; ua=sum(Wa[:,ch[s]].sum(1)-Wa[:,fo[s]].sum(1) for s in ch); u=(ua[i]*w).sum(1)/w.sum(1)
for _ in range(6): u=.5*u+.5*(L@u)
u=np.where(np.abs(v[:,0])<35,u*np.clip((np.abs(v[:,0])-25)/10,0,1),u); lr=np.clip((v[:,0]+11)/22,0,1); lr=lr*lr*(3-2*lr)
gw=np.stack([u*lr,(1-u)*lr,u*(1-lr),(1-u)*(1-lr)],1)
p,part,kind,anc=P['v'],P['p'],P['kind'],P['anchor']; q,R,ti,b=carry(p,part,kind,anc,v,f,V); pw=(gw[f[ti]]*b[...,None]).sum(1); base=part==0
idx=cKDTree(v).query(p[base])[1]; q[base]=V[idx]; pw[base]=gw[idx]
for k in np.unique(part):
    if kind[k]=='rigid': j,bb=bind(anc[k][None],v,f); pw[part==k]=(gw[f[j]]*bb[...,None]).sum(1)[0]
pw[pw<.004]=0; pw/=pw.sum(1,keepdims=True)
TR=[pb.TR[k] for k in('upper_arm.L','forearm.L','upper_arm.L.001','forearm.L.001')]; Rm=np.array([t[0] for t in TR]); tm_=np.array([t[1] for t in TR])
M=np.einsum('ik,kab->iab',pw,Rm); T=pw@tm_; det=np.linalg.det(M); print('blend determinant min',det.min().round(3),'verts below .1:',(np.abs(det)<.1).sum()); Mi=np.linalg.inv(M)
un=lambda x: np.einsum('iab,ib->ia',Mi,x-T); r,ri=un(p),un(q); nr=np.einsum('iab,ib->ia',Mi,P['n']); nr/=np.linalg.norm(nr,axis=1,keepdims=True)
back=np.einsum('iab,ib->ia',M,r)+T; print('re-posed error',np.abs(back-p).max()); print('rest extent',r.min(0).round(),r.max(0).round())
li=np.array([P['lock']]); j,bb=bind(li,v,f); 
cs=[(np.linalg.norm(p[part==k].mean(0)-P['lock']),k) for k in np.unique(part) if kind[k]=='rigid']; lk=min(cs)[1]; locki=P['lock']+q[part==lk].mean(0)-p[part==lk].mean(0); print('lock',P['lock'].round(1),'inflated',locki.round(1))
np.savez('binder_final.npz',rest=r,infl=ri,n=nr,w=pw,t=P['t'],m=P['m'],posed=p,posedi=q,lock=P['lock'],locki=locki,lockn=P['lockn'],nposed=P['n']); print('binder',len(r),'verts',len(P['t']),'tris')
