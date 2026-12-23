import numpy as np
from bindlib import *
P=np.load('mitt_posed.npz'); v,f,V=P['V'],P['F'],P['VI']; O=np.array([138.33,198.35,-1.03]); a=np.array([.98,.15,.10]); a/=np.linalg.norm(a)
p,part,kind,anc=P['v'],P['p'],P['kind'],P['anchor']; q,R,ti,b=carry(p,part,kind,anc,v,f,V)
from scipy.spatial import cKDTree
base=part==0; q[base]=V[cKDTree(v).query(p[base])[1]]
s=(p-O)@a
for k in np.unique(part):
    if kind[k]=='rigid': s[part==k]=(anc[k]-O)@a
h=np.clip((s+9)/10,0,1); h=h*h*(3-2*h); w=np.stack([1-h,h],1); print('mitt',len(p),'verts',len(P['t']),'tris, inflated reach',q.min(0).round(),q.max(0).round())
cs=[(np.linalg.norm(p[part==k].mean(0)-P['lock']),k) for k in np.unique(part) if kind[k]=='rigid']; lk=min(cs)[1]; locki=P['lock']+q[part==lk].mean(0)-p[part==lk].mean(0); print('lock',P['lock'].round(1),'inflated',locki.round(1))
np.savez('mitt_final.npz',rest=p,infl=q,n=P['n'],w=w,t=P['t'],m=P['m'],lock=P['lock'],locki=locki,lockn=P['lockn'])
