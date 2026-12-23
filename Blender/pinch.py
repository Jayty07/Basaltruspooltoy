"""The skin draws in at the welds: a little at rest, clearly when he is full (the panels bulge, the weld holds). From before_seams.npz to body_full.npz; not under handles, valve and pump"""
import re, numpy as np
from scipy.spatial import cKDTree
Z=dict(np.load('/home/claude/work/digi/before_seams.npz',allow_pickle=True)); Q=np.load('pattern.npz'); V,VI=Z['v'].astype(float),Z['vi'].astype(float); names=Q['names']
#            rest depth, width, full depth, width (cm)
D={'tail ring':(1.7,6,4.2,9),'tail side':(.8,5.5,2.,8.5),'tail base':(1.,5.5,2.8,8.5),'shoulder':(1.1,5.5,3.,8),'hip':(1.1,5.5,2.8,8.5),'arm':(.6,5,1.7,7.5),'wrist':(.5,3.8,1.2,5),'leg':(.5,5,1.5,8),'side':(.6,5,1.5,7),'belly panel':(.6,4.5,1.7,7),'neck':(.3,4,.7,5)}
E='/home/claude/basaltruspooltoy/Assets/Basaultus/Editor/'; t=open(E+'BasaultusHandleData.cs').read(); hs=np.array([[float(x) for x in m] for m in re.findall(r'new HandleSurface\("[^"]+", "[^"]+", new Vector3\((-?[\d.]+)f, (-?[\d.]+)f, (-?[\d.]+)f\)',t)]); p=open(E+'BasaultusPump.cs').read(); ext=[[float(x) for x in m] for m in re.findall(r'(?:ValvePos|ValveCentre|PumpBackPos|ValveCm|PumpBack|HoseBack)\w* = new Vector3\((-?[\d.]+)f, (-?[\d.]+)f, (-?[\d.]+)f\)',p)]
keep=np.vstack([hs]+([ext] if ext else [])); print(len(hs),'handles',len(ext),'other fittings'); 
key=np.unique(np.round(V,3),axis=0,return_inverse=True)[1].ravel(); F=Z['F']
def normals(X): n=np.cross(X[F[:,1]]-X[F[:,0]],X[F[:,2]]-X[F[:,0]]); N=np.zeros((key.max()+1,3)); [np.add.at(N,key[F[:,i]],n) for i in range(3)]; N/=np.maximum(np.linalg.norm(N,axis=1),1e-9)[:,None]; return N[key]
N,NI=normals(V),normals(VI); nz=cKDTree(Q['p']).query(V)[0]; away=np.clip((cKDTree(keep).query(V)[0]-13)/11,0,1); away=away*away*(3-2*away); dr=np.zeros(len(V)); di=np.zeros(len(V))
for j,nm in enumerate(names):
    k=next((q for q in D if nm.startswith(q)),None)
    if k is None: continue
    m=Q['i']==j; d,i=cKDTree(Q['p'][m]).query(V,distance_upper_bound=26); ok=np.isfinite(d); a,s,ai,si=D[k]; pn=Q['n'][m]; st=Q['k'][m]; face=np.zeros(len(V)); face[ok]=np.clip((pn[i[ok]]*N[ok]).sum(1)*1.6,0,1)*st[i[ok]]          # only skin that faces the same way, not the other side of a fold
    e=np.where(ok,d,99); dr=np.maximum(dr,a*np.exp(-(e/s)**2)*face); di=np.maximum(di,ai*np.exp(-(e/si)**2)*face)
dr*=away; di*=away; Z['v']=V-N*dr[:,None]; Z['vi']=VI-NI*di[:,None]; print('drawn in: rest up to %.1f cm, full up to %.1f cm'%(dr.max(),di.max())); np.savez('/home/claude/work/digi/body_full.npz',**Z)
