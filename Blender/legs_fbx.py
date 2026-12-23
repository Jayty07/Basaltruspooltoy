"""Writes the separated balloon legs (legs.npz) into Basaultus_Pooltoy_v3.fbx: kept vertices stay in their slots, the slots of the
skin that was cut away and new ones after the valve take the new walls. Normals are recomputed only where the skin changed."""
import sys, numpy as np; sys.path.insert(0,'/home/claude/tools')
import fbxparse, fbxwrite, fbxscene, struct
SRC='/home/claude/work/Basaultus_Pooltoy_v3.fbx'; OUT='/home/claude/work/new/Basaultus_Pooltoy_v3.fbx'
import os; os.makedirs('/home/claude/work/new',exist_ok=True)
D=np.load('legs_uv.npz'); rest,infl,T,mi,U,oid,W=[D[k] for k in('rest','infl','T','mi','U','oid','W')]
B=np.load('/home/claude/work/body.npz',allow_pickle=True); v0,F0,W0=B['v'],B['F'],B['W']; dl=np.load('/home/claude/work/inflate_delta.npy'); lab=np.load('lab.npy')
N0=len(v0); main=np.argmax(np.bincount(lab[:25904])); shell=np.where(lab==main)[0]
gone=np.setdiff1d(shell,oid[oid>=0]); new=np.where(oid<0)[0]; slot=oid.copy(); k=min(len(gone),len(new)); slot[new[:k]]=gone[:k]; slot[new[k:]]=np.arange(N0,N0+len(new)-k); NV=N0+len(new)-k
assert len(new)>=len(gone); print('vertices',N0,'->',NV)
P=np.zeros((NV,3));P[:N0]=v0;P[slot]=rest; PI=np.zeros((NV,3));PI[:N0]=v0+dl;PI[slot]=infl; WW=np.zeros((NV,W0.shape[1]));WW[:N0]=W0;WW[slot]=W
root,ver=fbxparse.parse(SRC); buf=open(SRC,'rb').read(); off=27
while True:
    end=struct.unpack_from('<I',buf,off)[0]
    if end==0: break
    off=end
foot=buf[off+13:off+29]
objs=root.find('Objects'); geo=[g for g in objs.children if g.name=='Geometry' and g.props[2]=='Mesh'][0]; shp=[g for g in objs.children if g.name=='Geometry' and g.props[2]=='Shape'][0]
sc=fbxscene.load(SRC); Wm=fbxscene.local_matrix([m for m in sc['models'].values() if m['type']=='Mesh'][0]); Winv=np.linalg.inv(Wm); R=Wm[:3,:3]
loc=lambda p: (np.c_[p,np.ones(len(p))]@Winv.T)[:,:3]
V=geo.find('Vertices'); Vo=V.props[0].reshape(-1,3); VL=np.zeros((NV,3)); VL[:N0]=Vo; ch=np.ones(NV,bool); ch[:N0]=np.linalg.norm(P[:N0]-v0,axis=1)>1e-6; VL[ch]=loc(P[ch]); V.props[0]=VL.ravel()
# polygons: untouched ones as they were, the rest from the new triangles
pvi=geo.find('PolygonVertexIndex').props[0]; e=np.where(pvi<0)[0]; st=np.r_[0,e[:-1]+1]
ni=geo.find('LayerElementNormal').find('NormalsIndex').props[0]; nn=geo.find('LayerElementNormal').find('Normals').props[0].reshape(-1,3)
ui=geo.find('LayerElementUV').find('UVIndex').props[0]; uu=geo.find('LayerElementUV').find('UV').props[0].reshape(-1,2)
Ts=slot[T]; keyset={}
for f,t in enumerate(Ts):
    if mi[f]==0: keyset.setdefault(tuple(sorted(t)),[]).append(f)
onew=set(slot[new].tolist()); goneset=set(gone.tolist()); used=np.zeros(len(T),bool)
polys=[];pn=[];pu=[]          # vertex ids, normal ids (or -1), uv ids
import itertools
drop=0
shellset=np.zeros(N0,bool); shellset[shell]=True
tri_pv=sc['tri_pv']; pv_vert=sc['pv_vert']; pol_of_pv=np.zeros(len(pvi),int)
for i,(a,b) in enumerate(zip(st,e)): pol_of_pv[a:b+1]=i
tp=pol_of_pv[tri_pv[:,0]]; tris_of=[[] for _ in st]
for q,p in enumerate(tp): tris_of[p].append(q)
reuse=np.zeros(NV,bool); reuse[gone]=True
for i,(a,b) in enumerate(zip(st,e)):
    idx=pvi[a:b+1].copy(); idx[-1]=~idx[-1]
    if not shellset[idx[0]]: polys.append(idx);pn.append(ni[a:b+1]);pu.append(ui[a:b+1]); continue
    ok=not reuse[idx].any(); fs=[]
    if ok:
        for q in tris_of[i]:
            c=[f for f in keyset.get(tuple(sorted(pv_vert[tri_pv[q]])),[]) if not used[f] and not (set(Ts[f].tolist())&onew)]
            if not c: ok=False;break
            fs.append(c[0])
    if ok and len(fs)==len(idx)-2:
        used[fs]=True; polys.append(idx);pn.append(ni[a:b+1]);pu.append(ui[a:b+1])
    else: drop+=1
rem=np.where(~used)[0]; print('polygons kept',len(polys),'replaced',drop,'new triangles',len(rem))
newuv=[];base=len(uu)
for f in rem:
    polys.append(Ts[f]); pn.append(np.array([-1,-1,-1])); pu.append(np.arange(3)+base+len(newuv)); newuv+=list(U[f])
uv2=np.vstack([uu,np.array(newuv)])
# normals: smooth, angle weighted, on every vertex whose surroundings changed
allT=np.vstack([F0[~shellset[F0].any(1)],Ts]); X=P
fnv=np.cross(X[allT[:,1]]-X[allT[:,0]],X[allT[:,2]]-X[allT[:,0]]); fnv/=np.linalg.norm(fnv,axis=1,keepdims=True)+1e-12; vn=np.zeros((NV,3))
for a,b,cc in((0,1,2),(1,2,0),(2,0,1)):
    p=X[allT[:,b]]-X[allT[:,a]];q=X[allT[:,cc]]-X[allT[:,a]]; an=np.arccos(np.clip((p*q).sum(1)/(np.linalg.norm(p,axis=1)*np.linalg.norm(q,axis=1)+1e-12),-1,1)); np.add.at(vn,allT[:,a],fnv*an[:,None])
vn/=np.linalg.norm(vn,axis=1,keepdims=True)+1e-12
moved=ch.copy(); moved[:N0]=np.linalg.norm(P[:N0]-v0,axis=1)>.02; moved[slot[new]]=True; redo=moved.copy(); 
tm=moved[Ts].any(1)|(~used); redo[np.unique(Ts[tm])]=True
nl=vn@R; nl/=np.linalg.norm(nl,axis=1,keepdims=True)+1e-12; nbase=len(nn); nn2=np.vstack([nn,nl[redo]]); nid=-np.ones(NV,int); nid[redo]=nbase+np.arange(redo.sum())
fl=np.concatenate(polys); fn_=np.concatenate(pn); r=redo[fl]; assert (r|(fn_>=0)).all(); fn_=np.where(r,nid[fl],fn_)
ln=np.array([len(p) for p in polys]); en=np.cumsum(ln)-1; sv=fl.copy(); fl=fl.copy(); fl[en]=~fl[en]
geo.find('PolygonVertexIndex').props[0]=fl.astype(np.int32)
geo.find('LayerElementNormal').find('Normals').props[0]=nn2.ravel(); geo.find('LayerElementNormal').find('NormalsIndex').props[0]=fn_.astype(np.int32)
geo.find('LayerElementUV').find('UV').props[0]=uv2.ravel(); geo.find('LayerElementUV').find('UVIndex').props[0]=np.concatenate(pu).astype(np.int32)
nx=np.arange(len(sv))+1; nx[en]=np.r_[0,en[:-1]+1]; k2=np.sort(np.c_[sv,sv[nx]],1); _,first=np.unique(k2,axis=0,return_index=True); geo.find('Edges').props[0]=np.sort(first).astype(np.int32)
# skin: rewrite each cluster for the main shell, keep the others
names={o.props[0]:o.props[1].split('\x00')[0] for o in objs.children if o.name=='Model'}; con=root.find('Connections'); BN=[str(x) for x in B['BN']]
bone_of={c.props[2]:names[c.props[1]] for c in con.children if c.props[1] in names}
isS=np.zeros(NV,bool); isS[slot]=True; isS[gone]=True; nc=0
for o in objs.children:
    if o.name=='Deformer' and o.props[2]=='Cluster':
        b=bone_of.get(o.props[0]); 
        if b not in BN: continue
        w=WW[:,BN.index(b)].copy(); a=o.find('Indexes'); g=o.find('Weights'); m=w>1e-4
        if a is None:
            if m.any(): print('no index list for',b,m.sum())
            continue
        a.props[0]=np.where(m)[0].astype(np.int32); g.props[0]=w[m].astype(np.float64); nc+=1
full=PI-P; use=np.where(np.linalg.norm(full,axis=1)>1e-4)[0].astype(np.int32)
shp.find('Indexes').props[0]=use; shp.find('Vertices').props[0]=(full@Winv[:3,:3].T)[use].ravel(); shp.find('Normals').props[0]=np.zeros(len(use)*3)
fbxwrite.write(OUT,root,ver,foot_id=foot); print('clusters',nc,'normals redone',redo.sum(),'shape',len(use))
np.savez('/home/claude/work/new/body.npz',v=P,vi=PI,W=WW)
