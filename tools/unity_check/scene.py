"""the avatar as Unity imports it (x mirrored, metres), as one binary file for Test.cs"""
import sys,struct,json,numpy as np; sys.path.insert(0,'/home/claude/tools'); import warnings; warnings.simplefilter('ignore'); import model
M=model.load('/home/claude/basaltruspooltoy/Assets/Basaultus/Model/Basaultus_Pooltoy_v3.fbx'); Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); S=np.diag([-1.,1,1])
print('verts agree',np.abs(M['verts']-Z['v']).max())
F=M['tris']; uv=M['tri_uv']; n=np.nan_to_num(M['tri_n']); C=np.c_[F.reshape(-1,1),np.round(uv.reshape(-1,2),6),np.round(n.reshape(-1,3),3)]; U,first,inv=np.unique(C,axis=0,return_index=True,return_inverse=True); vi=F.reshape(-1)[first]; inv=inv.reshape(-1,3)[:,[0,2,1]]
sc=.01; v=Z['v'][vi]@S*sc; d=(Z['vi']-Z['v'])[vi]@S*sc; nn=n.reshape(-1,3)[first]@S; uu=uv.reshape(-1,2)[first]; W=M['weights'][vi]; top=np.argsort(-W,axis=1)[:,:4]; w=np.take_along_axis(W,top,1); w/=w.sum(1,keepdims=True)
names=list(M['bone_pos']); par=M['bone_parent']; bones=[]
for b in names:
    m=M['bone_mat'][b]; R=S@(m[:3,:3]/np.linalg.norm(m[:3,:3],axis=0))@S; bones.append(dict(name=b,parent=par[b] or '',pos=(S@m[:3,3]*sc).tolist(),r=R.T.tolist()))
json.dump(dict(bones=bones,skin=M['bone_names'],nv=len(v),nt=len(inv)),open('scene.json','w'))
open('scene.bin','wb').write(b''.join(a.astype(t).tobytes() for a,t in((v,'<f4'),(nn,'<f4'),(uu,'<f4'),(top,'<i4'),(w,'<f4'),(d,'<f4'),(inv,'<i4')))); print(len(v),'corners',len(inv),'triangles',len(bones),'bones')
