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
# shaded for the pose the avatar stands in: the skin's own directions there, taken back through the bones
import stand; BN=[str(b) for b in N['BN']]; Wn=N['W'].astype(float); PM=stand.bones(True); Ps=stand.skin(P,Wn,BN,PM); vs=np.zeros((NV,3)); fs=np.cross(Ps[F[:,1]]-Ps[F[:,0]],Ps[F[:,2]]-Ps[F[:,0]]); fs/=np.linalg.norm(fs,axis=1,keepdims=True)+1e-12
for a,b,c in((0,1,2),(1,2,0),(2,0,1)):
    p=Ps[F[:,b]]-Ps[F[:,a]]; q=Ps[F[:,c]]-Ps[F[:,a]]; an=np.arccos(np.clip((p*q).sum(1)/(np.linalg.norm(p,axis=1)*np.linalg.norm(q,axis=1)+1e-12),-1,1)); np.add.at(vs,F[:,a],fs*an[:,None])
Bm=stand.blend(Wn,BN,PM)[:,:3,:3]; vs=np.linalg.solve(Bm,vs[...,None])[...,0]; vs/=np.linalg.norm(vs,axis=1,keepdims=True)+1e-12; print('shading turned by up to %.0f deg against the model pose'%np.degrees(np.arccos(np.clip((vs*vn).sum(1)[redo],-1,1))).max()); vn=vs
# skin weights of the knee
W0=Z['W'].astype(float); cl={}
for m in objs.children:
    if m.name=='Deformer' and m.props[2]=='Cluster': cl[str(m.props[1]).split('\x00')[0].replace('SubDeformer::','').strip()]=m
con=root.find('Connections'); idn={m.props[0]:str(m.props[1]).split('\x00')[0].replace('Model::','') for m in objs.children if m.name=='Model'}; dfi={m.props[0]:m for m in objs.children if m.name=='Deformer' and m.props[2]=='Cluster'}; bone={}
for c in con.children:
    if c.props[1] in idn and c.props[2] in dfi: bone[idn[c.props[1]]]=dfi[c.props[2]]
for k,b in enumerate(BN):
    if np.abs(Wn[:,k]-W0[:,k]).max()<1e-6: continue
    m=bone[b]; ix,ww=m.find('Indexes').props[0],m.find('Weights').props[0]; full_=np.zeros(NV); full_[ix]=ww; ref=full_/1.; sc_=np.abs(ref-W0[:,k]).max(); use_=np.where(Wn[:,k]>1e-4)[0].astype(np.int32); m.find('Indexes').props[0]=use_; m.find('Weights').props[0]=Wn[use_,k].astype(np.float64); print('weights',b,'file and data agreed to %.4f,'%sc_,len(ix),'->',len(use_),'points')
nl=vn@R; nl/=np.linalg.norm(nl,axis=1,keepdims=True)+1e-12; nid=-np.ones(NV,int); nid[redo]=len(nn)+np.arange(redo.sum()); r=redo[pv]; ni[r]=nid[pv[r]]
ln.find('Normals').props[0]=np.vstack([nn,nl[redo]]).ravel(); ln.find('NormalsIndex').props[0]=ni.astype(np.int32)
en=np.where(pvi<0)[0]; st=np.r_[0,en[:-1]+1]; TC=np.array([(s,k,k+1) for s,e in zip(st,en) for k in range(s+1,e)]); U0,U1=Z['uv'],N['uv']; assert (pv[TC]==F).all(); lu=geo.find('LayerElementUV'); uu=lu.find('UV').props[0].reshape(-1,2); ui=lu.find('UVIndex').props[0].copy(); print('uv agrees to',np.abs(uu[ui][TC]-U0).max()); ch=(np.abs(U1-U0).max(-1)>1e-9).ravel()          # plain leg skin: one shared texture patch
nu,ix=np.unique(np.c_[F.ravel()[ch],U1.reshape(-1,2)[ch]],axis=0,return_inverse=True); ui[TC.ravel()[ch]]=len(uu)+ix.ravel(); assert np.abs(np.vstack([uu,nu[:,1:]])[ui][TC]-U1).max()<1e-6; lu.find('UV').props[0]=np.vstack([uu,nu[:,1:]]).ravel(); lu.find('UVIndex').props[0]=ui.astype(np.int32); print('uv corners moved',ch.sum(),'->',len(nu),'entries')
full=PI-P; use=np.where(np.linalg.norm(full,axis=1)>1e-4)[0].astype(np.int32); shp.find('Indexes').props[0]=use; shp.find('Vertices').props[0]=(full@Winv[:3,:3].T)[use].ravel(); shp.find('Normals').props[0]=np.zeros(len(use)*3)
fbxwrite.write(OUT,root,ver,foot_id=foot); print('moved',mv.sum(),'normals redone',redo.sum(),'shape',len(use),'size',os.path.getsize(OUT)//1024,'KB')
nf=N['n'].copy() if 'n' in N else None; m=redo[F]; nf[m]=vn[F][m]; N.update(v=P,vi=PI,n=nf); np.savez('/home/claude/work/digi/body_full.npz',**N)
