"""shared data for the drone skin: per-texel face, 3D place, vertex weights; from the shipped model itself"""
import sys,numpy as np,warnings; warnings.simplefilter('ignore'); sys.path.insert(0,'/home/claude/basaltruspooltoy/tools'); import model
R='/home/claude/basaltruspooltoy/Assets/Basaultus/'; S=4096
def load():
    M=model.load(R+'Model/Basaultus_Pooltoy_v3.fbx'); return M
import subprocess,os
def raster(M,S=S,force=False):
    out=f'/tmp/dr_{S}.bin'
    if force or not os.path.exists(out):
        uv=np.asarray(M['tri_uv'],float); px=np.stack([uv[...,0]*S,(1-uv[...,1])*S],-1).astype('<f4'); open('/tmp/dr.in','wb').write(np.array([S,len(px)],'<i4').tobytes()+px.tobytes()); subprocess.check_call(['/home/claude/drone/rast','/tmp/dr.in',out])
    I=np.memmap(out,'<i4','r',shape=(S,S)); B=np.memmap(out,'<f4','r',offset=S*S*4,shape=(S,S,2)); return I,B
def at(A,F,I,B):
    """vertex values A at the texels (1-d lists of face, barycentrics)"""
    A=np.asarray(A,np.float32); t=F[I]; w=B; r=A[t[:,0]]*(1-w[:,0]-w[:,1]).reshape(-1,*([1]*(A.ndim-1))); r=r+A[t[:,1]]*w[:,0].reshape(-1,*([1]*(A.ndim-1))); return r+A[t[:,2]]*w[:,1].reshape(-1,*([1]*(A.ndim-1)))
