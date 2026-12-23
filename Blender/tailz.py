"""where along the tail every pixel is (z, cm) -> /tmp/rm_z.npy"""
import numpy as np, subprocess
S=4096; O=np.load('/home/claude/work/digi/before_seams.npz',allow_pickle=True); F=O['F']; new=np.load('/home/claude/bl/keep/uv_new.npy'); px=np.stack([new[...,0]*S,(1-new[...,1])*S],-1); z=O['v'][F]
with open('/tmp/rm.in','wb') as f: f.write(np.array([S,len(F)],'<i4').tobytes()+np.concatenate([px,z[...,[0,1]],z[...,2:]],-1).astype('<f4').tobytes())
subprocess.check_call(['/home/claude/bl/remap','/tmp/rm.in','/tmp/rm2.out']); np.save('/tmp/rm_z.npy',np.fromfile('/tmp/rm2.out','<f4',S*S*3).reshape(S,S,3))
