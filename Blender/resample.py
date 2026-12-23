"""old layout -> new layout: where every new pixel was. Writes /tmp/rm_xy.npy (float32 S,S,2 old pixel), /tmp/rm_ao.npy, /tmp/rm_face.npy (-1 = nothing here), gutters filled"""
import numpy as np, subprocess, cv2
from scipy import ndimage as nd; from scipy import sparse as sp
S=4096; D='/home/claude/work/digi/'; O=np.load(D+'before_seams.npz',allow_pickle=True); F=O['F']; old=O['uv']; new=np.load('/home/claude/bl/keep/uv_new.npy'); A=np.load('/tmp/ao.npz'); K=A['key'][F]; nk=K.max()+1
E=np.r_[K[:,[0,1]],K[:,[1,2]],K[:,[2,0]]]; J=sp.coo_matrix((np.ones(len(E)*2),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(nk,nk)).tocsr(); J=sp.diags(1/np.maximum(np.asarray(J.sum(1)).ravel(),1))@J
def ev(r):
    r=r.astype(float)
    for _ in range(2): r=.6*r+.4*(J@r)
    return r
ao=(.6*ev(A['v'])+.4*ev(A['vi']))[K]; px=lambda u:np.stack([u[...,0]*S,(1-u[...,1])*S],-1)
with open('/tmp/rm.in','wb') as f: f.write(np.array([S,len(F)],'<i4').tobytes()+np.concatenate([px(new),px(old),ao[...,None]],-1).astype('<f4').tobytes())
subprocess.check_call(['/home/claude/bl/remap','/tmp/rm.in','/tmp/rm.out']); a=np.fromfile('/tmp/rm.out','<f4',S*S*3).reshape(S,S,3); I=np.fromfile('/tmp/rm.out','<i4',offset=S*S*12).reshape(S,S)
np.save('/tmp/rm_xy.npy',a[...,:2]); np.save('/tmp/rm_ao.npy',a[...,2]); np.save('/tmp/rm_face.npy',I); print('covered',(I>=0).mean().round(3),'ao percentiles',np.percentile(a[...,2][I>=0],[1,10,50,90]).round(2))
