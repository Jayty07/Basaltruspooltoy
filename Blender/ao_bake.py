"""Soft shadows in the creases for the body as it is now (resting and inflated), one value per skin point -> /tmp/ao.npz. Needs: gcc -O3 -march=native -ffast-math -fopenmp ao.c -o ao -lm"""
import numpy as np, subprocess, time
Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); F=Z['F']; V0=Z['v']; _,key=np.unique(np.round(np.load('/home/claude/work/digi/before_seams.npz')['v'],3),axis=0,return_inverse=True); key=key.ravel(); K=key[F]; nk=key.max()+1; out={}; import stand; BN=[str(b) for b in Z['BN']]; PM=stand.bones(True)          # in the pose the avatar stands in
for w in('v','vi'):
    t0=time.time(); P=np.zeros((nk,3)); P[key]=stand.skin(Z[w].astype(float),Z['W'].astype(float),BN,PM); T=P[K]; n=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); N=np.zeros((nk,3)); [np.add.at(N,K[:,t],n) for t in range(3)]; N/=np.maximum(np.linalg.norm(N,axis=1),1e-9)[:,None]
    with open('/tmp/ao.in','wb') as f: f.write(np.array([len(T),nk],np.int32).tobytes()); f.write(T.astype(np.float32).tobytes()); f.write(P.astype(np.float32).tobytes()); f.write(N.astype(np.float32).tobytes())
    subprocess.check_call(['./ao','/tmp/ao.in','/tmp/ao.out']); out[w]=np.fromfile('/tmp/ao.out',np.float32); print('AO',w,np.percentile(out[w],[1,10,50,90]).round(2),round(time.time()-t0,1),'s')
np.savez('/tmp/ao.npz',key=key,**out)
