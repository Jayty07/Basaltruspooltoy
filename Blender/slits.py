"""Every open edge loop on the model: which are real openings, which are hairline slits."""
import numpy as np, sys
Z=np.load(sys.argv[1],allow_pickle=True); v,F,W,BN=Z['v'],Z['F'],Z['W'],[str(b) for b in Z['BN']]
d=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); s=np.sort(d,1); u,inv,c=np.unique(s,axis=0,return_inverse=True,return_counts=True); print('edges',len(u),'open',(c==1).sum(),'shared by 3+',(c>2).sum())
o=d[c[inv.ravel()]==1]; nxt={}
for a,b in o: nxt.setdefault(b,[]).append(a)          # walk against the faces' direction: the missing face's own winding
loops=[]; 
while nxt:
    a=next(iter(nxt)); L=[a]; 
    while True:
        if a not in nxt: break
        b=nxt[a].pop(); 
        if not nxt[a]: del nxt[a]
        if b==L[0]: break
        L.append(b); a=b
    loops.append(L)
from scipy.spatial import cKDTree
out=[]
for L in loops:
    p=v[L]; q=np.roll(p,-1,0); per=np.linalg.norm(q-p,axis=1).sum(); ar=np.linalg.norm(np.cross(p-p.mean(0),q-p.mean(0)).sum(0))/2; out.append((2*ar/per*2 if per>0 else 0,ar,per,L))
out.sort(key=lambda t:-t[1]); print(len(out),'loops')
for w,ar,per,L in out: print(f'n={len(L):3d} width~{w:6.2f} cm area {ar:8.2f} length {per/2:6.1f} at {v[L].mean(0).round(1)} bone {BN[W[L].sum(0).argmax()]}')
# points that almost touch but aren't joined
k=cKDTree(v).query_pairs(.15,output_type='ndarray'); e=set(map(tuple,u)); k=[t for t in map(tuple,np.sort(k,1)) if t not in e]; print('near-touching unjoined point pairs (<0.15 cm):',len(k)); 
import collections; print(collections.Counter(BN[W[a].argmax()] for a,b in k).most_common(20))
import pickle; pickle.dump(dict(loops=[t[3] for t in out],pairs=k),open('slits.pkl','wb'))
