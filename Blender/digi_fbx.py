"""Writes the new feet (/home/claude/work/digi/body_full.npz: rest + inflated positions) into Basaultus_Pooltoy_v3.fbx. Same vertices, polygons, UVs and weights; normals are
recomputed where the skin moved, and the MuscleInflate shape follows."""
import sys, numpy as np, struct; sys.path.insert(0,'/home/claude/tools')
import fbxparse, fbxwrite, fbxscene
SRC='/home/claude/work/final/Basaultus_Pooltoy_v3.fbx'; OUT='/home/claude/work/digi/Basaultus_Pooltoy_v3.fbx'
import os; os.makedirs('/home/claude/work/digi',exist_ok=True)
Z=np.load('/home/claude/work/final/body_full.npz',allow_pickle=True); N=dict(np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True)); v0,i0,F=Z['v'],Z['vi'],Z['F']; P,PI=N['v'].copy(),N['vi'].copy()
for a,b in():
    for Q in(P,PI): Q[[a,b]]=Q[[a,b]].mean(0)
root,ver=fbxparse.parse(SRC); buf=open(SRC,'rb').read(); off=27
while True:
    end=struct.unpack_from('<I',buf,off)[0]
    if end==0: break
    off=end
foot=buf[off+13:off+29]
objs=root.find('Objects'); geo=[g for g in objs.children if g.name=='Geometry' and g.props[2]=='Mesh'][0]; shp=[g for g in objs.children if g.name=='Geometry' and g.props[2]=='Shape'][0]
sc=fbxscene.load(SRC); Wm=fbxscene.local_matrix([m for m in sc['models'].values() if m['type']=='Mesh'][0]); Winv=np.linalg.inv(Wm); R=Wm[:3,:3]; NV=len(P)
V=geo.find('Vertices'); VL=V.props[0].reshape(-1,3).copy(); assert len(VL)==NV; chk=(np.c_[v0,np.ones(NV)]@Winv.T)[:,:3]; print('positions agree to',np.abs(chk-VL).max())
mv=np.linalg.norm(P-v0,axis=1)>1e-5; VL[mv]=(np.c_[P[mv],np.ones(mv.sum())]@Winv.T)[:,:3]; V.props[0]=VL.ravel()
fn=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); fn/=np.linalg.norm(fn,axis=1,keepdims=True)+1e-12; vn=np.zeros((NV,3))
for a,b,c in((0,1,2),(1,2,0),(2,0,1)):
    p=P[F[:,b]]-P[F[:,a]]; q=P[F[:,c]]-P[F[:,a]]; an=np.arccos(np.clip((p*q).sum(1)/(np.linalg.norm(p,axis=1)*np.linalg.norm(q,axis=1)+1e-12),-1,1)); np.add.at(vn,F[:,a],fn*an[:,None])
for a,b in(): vn[[a,b]]=vn[[a,b]].sum(0)
vn/=np.linalg.norm(vn,axis=1,keepdims=True)+1e-12
redo=np.zeros(NV,bool); redo[np.unique(F[mv[F].any(1)])]=True
ln=geo.find('LayerElementNormal'); nn=ln.find('Normals').props[0].reshape(-1,3); ni=ln.find('NormalsIndex').props[0].copy(); pvi=geo.find('PolygonVertexIndex').props[0]; pv=np.where(pvi<0,~pvi,pvi)
nl=vn@R; nl/=np.linalg.norm(nl,axis=1,keepdims=True)+1e-12; nid=-np.ones(NV,int); nid[redo]=len(nn)+np.arange(redo.sum()); r=redo[pv]; ni[r]=nid[pv[r]]
ln.find('Normals').props[0]=np.vstack([nn,nl[redo]]).ravel(); ln.find('NormalsIndex').props[0]=ni.astype(np.int32)
full=PI-P; use=np.where(np.linalg.norm(full,axis=1)>1e-4)[0].astype(np.int32); shp.find('Indexes').props[0]=use; shp.find('Vertices').props[0]=(full@Winv[:3,:3].T)[use].ravel(); shp.find('Normals').props[0]=np.zeros(len(use)*3)
fbxwrite.write(OUT,root,ver,foot_id=foot); print('moved',mv.sum(),'normals redone',redo.sum(),'shape',len(use),'size',os.path.getsize(OUT)//1024,'KB')
nf=N['n'].copy() if 'n' in N else None; m=redo[F]; nf[m]=vn[F][m]; N.update(v=P,vi=PI,n=nf); np.savez('/home/claude/work/digi/body_full.npz',**N)
