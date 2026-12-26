"""puts the new knees into the working files: body_full.npz, and the weld lines carried along with the skin (the gathers across the front of the knee are gone: nothing folds there any more)"""
import sys,numpy as np,trimesh; sys.path.insert(0,'/home/claude/bl'); from stand import *
A=np.load('before.npz',allow_pickle=True); B=dict(np.load('after.npz',allow_pickle=True)); B.pop('zone',None); F=A['F']; a,b=A['v'].astype(float),B['v'].astype(float); Q=dict(np.load('pattern_before.npz',allow_pickle=True)); BN=[str(x) for x in A['BN']]
moved=np.linalg.norm(b-a,axis=1)>1e-4; fs=np.flatnonzero(moved[F].any(1)); m=trimesh.Trimesh(a,F[fs],process=False); near=np.flatnonzero((np.abs(Q['p'][:,0])>1)&(Q['p'][:,1]<135)&(Q['p'][:,1]>30)&(Q['p'][:,2]>-40)); c,d,t=trimesh.proximity.closest_point(m,Q['p'][near]); ok=d<.6; near,c,t=near[ok],c[ok],t[ok]; T=F[fs][t]; bc=trimesh.triangles.points_to_barycentric(a[T],c); new=(b[T]*bc[...,None]).sum(1); print('weld points carried',len(near),'moved up to %.1f cm'%np.linalg.norm(new-Q['p'][near],axis=1).max())
P=Q['p'].copy(); P[near]=new; mb=trimesh.Trimesh(b,F,process=False); vn=mb.vertex_normals; key=np.unique(np.round(a,3),axis=0,return_inverse=True)[1].ravel(); N=np.zeros((key.max()+1,3)); np.add.at(N,key,vn); N/=np.maximum(np.linalg.norm(N,axis=1),1e-9)[:,None]; nn=(N[key][T]*bc[...,None]).sum(1); NN=Q['n'].copy(); NN[near]=nn/np.linalg.norm(nn,axis=1)[:,None]
ST=bones(True); W=B['W'].astype(float); st=skin(b,W,BN,ST); from scipy.spatial import cKDTree; tr=cKDTree(b)
names=Q['names'].astype(str); closed=Q['closed'].copy(); out={k:[] for k in('p','t','n','s','k','g','i')}
for j,nm in enumerate(names):
    e=np.flatnonzero(Q['i']==j); p,n,k,g=P[e],NN[e],Q['k'][e],Q['g'][e].copy(); touched=np.isin(e,near).any()
    if nm=='fold' and touched and p[:,1].min()>50 and np.abs(p[:,0]).max()>60:
        z=st[tr.query(p)[1]][:,2]; keep=z<20; s0=np.flatnonzero(keep&~np.roll(keep,1)); print(j,nm,'kept',keep.sum(),'of',len(e),'in',len(s0),'pieces'); r=np.roll(np.arange(len(e)),-s0[np.argmax([ (np.roll(keep,-q)).argmin() if (~np.roll(keep,-q)).any() else len(e) for q in s0])]); L=(~keep[r]).argmax(); r=r[:L]; p,n,k,g=p[r],n[r],k[r],g[r]; closed[j]=False; u=np.linspace(0,1,len(r)); g=g*np.clip(np.minimum(u,1-u)*8,0,1)
    if touched:
        for _ in range(3): q=p.copy(); q[1:-1]=.25*p[:-2]+.5*p[1:-1]+.25*p[2:]; p=q
        s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]; t_=np.gradient(p,axis=0); t_/=np.maximum(np.linalg.norm(t_,axis=1),1e-9)[:,None]
    else: s,t_=Q['s'][e],Q['t'][e]
    for kk,v in zip(('p','t','n','s','k','g','i'),(p,t_,n,s,k,g,np.full(len(p),j))): out[kk].append(v)
np.savez('/home/claude/bl/pattern.npz',**{k:np.concatenate(v) for k,v in out.items()},names=Q['names'],closed=closed); np.savez('/home/claude/work/digi/body_full.npz',**B); print('installed')
