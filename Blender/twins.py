"""Triangles you can look through from outside (facing inward or folded over): each gets an outward-facing twin with the skin's own shading."""
import numpy as np, cv2, trimesh, struct, sys; sys.path.insert(0,'/home/claude/tools')
import fbxparse, fbxwrite, fbxscene
O='/home/claude/work/final/'; Z=dict(np.load(O+'body_full.npz',allow_pickle=True)); F=Z['F']; hit=set()
P=Z['v']; area=lambda f: np.linalg.norm(np.cross(P[F[f][:,1]]-P[F[f][:,0]],P[F[f][:,2]]-P[F[f][:,0]]),axis=1)/2
for k in('v','vi'):                                              # what ids.py saw from behind: (triangle, pixels, views)
    t=np.load(f'/tmp/holes/ids_{k}.npy'); t=t[t[:,1]>=2]; hit|=set(t[area(t[:,0])<30][:,0].tolist())
hit|={319,1805}                                                  # single flipped triangles on the thumbs
h=np.array(sorted(hit)); P=Z['v']; ar=np.linalg.norm(np.cross(P[F[h][:,1]]-P[F[h][:,0]],P[F[h][:,2]]-P[F[h][:,0]]),axis=1)/2; print('triangles to twin',len(h),'largest',np.sort(ar)[::-1][:6].round(1),'cm2')
new=F[h][:,::-1]; nu=Z['uv'][h][:,::-1]
fn=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); fn[h]=0; vn=np.zeros((len(P),3)); [np.add.at(vn,F[:,k],fn) for k in range(3)]; z=np.linalg.norm(vn,axis=1); tn=np.cross(P[new[:,1]]-P[new[:,0]],P[new[:,2]]-P[new[:,0]])
for k in range(3): b=z[new[:,k]]<1e-6; vn[new[b,k]]=tn[b]
vn/=np.linalg.norm(vn,axis=1,keepdims=True)+1e-12
f=O+'Basaultus_Pooltoy_v3.fbx'; root,ver=fbxparse.parse(f); buf=open(f,'rb').read(); off=27
while True:
    end=struct.unpack_from('<I',buf,off)[0]
    if end==0: break
    off=end
foot=buf[off+13:off+29]; objs=root.find('Objects'); geo=[g for g in objs.children if g.name=='Geometry' and g.props[2]=='Mesh'][0]; sc=fbxscene.load(f); R=fbxscene.local_matrix([m for m in sc['models'].values() if m['type']=='Mesh'][0])[:3,:3]; nl=vn@R; nl/=np.linalg.norm(nl,axis=1,keepdims=True)+1e-12
g=geo.find('PolygonVertexIndex'); add=new.copy(); add[:,2]=~add[:,2]; g.props[0]=np.r_[g.props[0],add.ravel()].astype(np.int32)
ln=geo.find('LayerElementNormal'); nn=ln.find('Normals').props[0].reshape(-1,3); ln.find('Normals').props[0]=np.vstack([nn,nl[new.ravel()]]).ravel(); ln.find('NormalsIndex').props[0]=np.r_[ln.find('NormalsIndex').props[0],len(nn)+np.arange(new.size)].astype(np.int32)
lu=geo.find('LayerElementUV'); uu=lu.find('UV').props[0].reshape(-1,2); lu.find('UV').props[0]=np.vstack([uu,nu.reshape(-1,2)]).ravel(); lu.find('UVIndex').props[0]=np.r_[lu.find('UVIndex').props[0],len(uu)+np.arange(new.size)].astype(np.int32)
fbxwrite.write(f,root,ver,foot_id=foot); Z.update(F=np.vstack([F,new]),uv=np.concatenate([Z['uv'],nu]),n=np.concatenate([Z['n'],vn[new]])); np.save('/tmp/holes/twinned.npy',np.r_[h,np.arange(len(F),len(F)+len(h))]); np.savez(O+'body_full.npz',**Z); print('triangles',len(Z['F']))
