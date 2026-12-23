"""Closes every hairline slit left in the model, and sinks the open bases of the back and tail spikes into the body. Vertices keep their numbers; the
slits are filled with new triangles between the points that were already there."""
import numpy as np, struct, sys, trimesh, os; sys.path.insert(0,'/home/claude/tools')
import fbxparse, fbxwrite, fbxscene
D='/home/claude/work/feet/'; O='/home/claude/work/final/'; os.makedirs(O,exist_ok=True)
Z=dict(np.load(D+'body_full.npz',allow_pickle=True)); P,PI,F,uv=Z['v'].copy(),Z['vi'].copy(),Z['F'],Z['uv']; NV=len(P); P_,PI_=P.copy(),PI.copy()
def opens(F):
    d=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); u,inv,c=np.unique(np.sort(d,1),axis=0,return_inverse=True,return_counts=True); return d[c[inv.ravel()]==1][:,::-1]
def paths(o):
    nx={}; pv={}
    for a,b in o: nx.setdefault(a,[]).append(b); pv.setdefault(b,[]).append(a)
    out=[]
    st=[a for a in nx if a not in pv]+list(nx)
    for a in st:
        while nx.get(a):
            L=[a]; b=a
            while nx.get(b):
                b=nx[b].pop(); 
                if b==L[0]: break
                L.append(b)
            out.append(L)
    return out
def tri(L,X):
    """smallest-area triangulation"""
    n=len(L); A=lambda i,j,k: np.linalg.norm(np.cross(X[L[j]]-X[L[i]],X[L[k]]-X[L[i]]))/2; C=np.zeros((n,n)); K=np.zeros((n,n),int)
    for g in range(2,n):
        for i in range(n-g):
            j=i+g; q=[C[i,k]+C[k,j]+A(i,k,j) for k in range(i+1,j)]; C[i,j]=min(q); K[i,j]=i+1+int(np.argmin(q))
    r=[]; s=[(0,n-1)]
    while s:
        i,j=s.pop()
        if j-i<2: continue
        k=K[i,j]; r.append([L[i],L[k],L[j]]); s+=[(i,k),(k,j)]
    return r
L=paths(opens(F)); small=[l for l in L if len(l)<10]; big=[l for l in L if len(l)>=10]
new=[]
for l in small:
    if len(l)>=3: new+=tri(l,P)
new=[t for t in new if len(set(t))==3 and np.linalg.norm(np.cross(P[t[1]]-P[t[0]],P[t[2]]-P[t[0]]))>1e-4]; new=np.array(new); print('open paths',len(L),'filled',sum(len(l)>=3 for l in small),'with',len(new),'triangles; left alone',[l for l in small if len(l)<3])
# UVs: a few texels right beside the slit, on the triangle across the edge, so each patch has the colour of the skin it closes
side={}
for f,t in enumerate(F):
    for k in range(3): side.setdefault((int(t[k]),int(t[(k+1)%3])),[]).append((f,k))
nu=[]; done={}
def beside(f,k,e=6/4096):
    a,b,c=uv[f,k],uv[f,(k+1)%3],uv[f,(k+2)%3]; m=(a+b)*.5*.8+c*.2; d=b-a; d=d/(np.linalg.norm(d)+1e-9)*min(e,np.linalg.norm(b-a)*.3); n=c-(a+b)/2; n=n/(np.linalg.norm(n)+1e-9)*min(e,np.linalg.norm(n)*.3); return [m-d,m+d,m+n]
todo=list(range(len(new)))
while todo:
    left=[]
    for i in todo:
        t=[int(x) for x in new[i]]; q=None
        for k in range(3):
            o=side.get((t[(k+1)%3],t[k]))              # the neighbour runs along the shared edge the other way
            if o: q=beside(*o[0]); break
            j=done.get((t[(k+1)%3],t[k]))
            if j is not None: q=j; break
        if q is None: left.append(i); continue
        for k in range(3): done[(t[k],t[(k+1)%3])]=q
        done[i]=q
    if len(left)==len(todo): 
        for i in left: done[i]=[uv[cor0][0] for cor0 in [0,0,0]]
        break
    todo=left
nu=np.array([done[i] for i in range(len(new))]).reshape(-1,3,2)
# spike bases: every rim point at least 1 cm under the skin, resting and inflated
m=trimesh.Trimesh(P,F,process=False); comp=trimesh.graph.connected_component_labels(m.face_adjacency,node_count=len(F)); vc=np.zeros(NV,int); vc[F.ravel()]=np.repeat(comp,3); main=np.bincount(comp).argmax()
E=np.unique(np.sort(np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]),1),axis=0); nb=lambda i: np.setdiff1d(E[(E==i).any(1)].ravel(),[i]); sunk=0
for X in(P,PI):
    M=trimesh.Trimesh(X,F[comp==main],process=False)
    for l in big:
        if vc[l[0]]==main or len(l)==40: continue
        q,_,t=trimesh.proximity.closest_point(M,X[l]); n=M.face_normals[t]; sd=((X[l]-q)*n).sum(1); push=np.clip(sd+1.0,0,None); X[l]-=n*push[:,None]; sunk+=(push>0).sum()
print('rim points sunk',sunk)
root,ver=fbxparse.parse(D+'Basaultus_Pooltoy_v3.fbx'); buf=open(D+'Basaultus_Pooltoy_v3.fbx','rb').read(); off=27
while True:
    end=struct.unpack_from('<I',buf,off)[0]
    if end==0: break
    off=end
foot=buf[off+13:off+29]; objs=root.find('Objects'); geo=[g for g in objs.children if g.name=='Geometry' and g.props[2]=='Mesh'][0]; shp=[g for g in objs.children if g.name=='Geometry' and g.props[2]=='Shape'][0]
sc=fbxscene.load(D+'Basaultus_Pooltoy_v3.fbx'); Wm=fbxscene.local_matrix([m for m in sc['models'].values() if m['type']=='Mesh'][0]); Winv=np.linalg.inv(Wm); R=Wm[:3,:3]
mv=np.linalg.norm(P-P_,axis=1)>1e-6; V=geo.find('Vertices'); VL=V.props[0].reshape(-1,3).copy(); VL[mv]=(np.c_[P[mv],np.ones(mv.sum())]@Winv.T)[:,:3]; V.props[0]=VL.ravel()
G=np.vstack([F,new]); fn=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); vn=np.zeros((NV,3)); [np.add.at(vn,F[:,k],fn) for k in range(3)]; vn/=np.linalg.norm(vn,axis=1,keepdims=True)+1e-12; nl=vn@R; nl/=np.linalg.norm(nl,axis=1,keepdims=True)+1e-12
g=geo.find('PolygonVertexIndex'); pvi=g.props[0]; add=new.copy(); add[:,2]=~add[:,2]; g.props[0]=np.r_[pvi,add.ravel()].astype(np.int32)
ln=geo.find('LayerElementNormal'); nn=ln.find('Normals').props[0].reshape(-1,3); ln.find('Normals').props[0]=np.vstack([nn,nl[new.ravel()]]).ravel(); ln.find('NormalsIndex').props[0]=np.r_[ln.find('NormalsIndex').props[0],len(nn)+np.arange(new.size)].astype(np.int32)
lu=geo.find('LayerElementUV'); uu=lu.find('UV').props[0].reshape(-1,2); lu.find('UV').props[0]=np.vstack([uu,nu.reshape(-1,2)]).ravel(); lu.find('UVIndex').props[0]=np.r_[lu.find('UVIndex').props[0],len(uu)+np.arange(new.size)].astype(np.int32)
fl=geo.find('PolygonVertexIndex').props[0]; en=np.where(fl<0)[0]; sv=np.where(fl<0,~fl,fl); nx=np.arange(len(sv))+1; nx[en]=np.r_[0,en[:-1]+1]; k2=np.sort(np.c_[sv,sv[nx]],1); _,first=np.unique(k2,axis=0,return_index=True); geo.find('Edges').props[0]=np.sort(first).astype(np.int32)
for x in geo.children:
    if x.name.startswith('LayerElement') and x.name not in('LayerElementNormal','LayerElementUV'): print('  layer',x.name,x.find('MappingInformationType').props[0])
full=PI-P; use=np.where(np.linalg.norm(full,axis=1)>1e-4)[0].astype(np.int32); shp.find('Indexes').props[0]=use; shp.find('Vertices').props[0]=(full@Winv[:3,:3].T)[use].ravel(); shp.find('Normals').props[0]=np.zeros(len(use)*3)
fbxwrite.write(O+'Basaultus_Pooltoy_v3.fbx',root,ver,foot_id=foot)
Z.update(v=P,vi=PI,F=G,uv=np.concatenate([uv,nu]),n=np.concatenate([Z['n'],vn[new]])); np.savez(O+'body_full.npz',**Z); print('triangles',len(F),'->',len(G))
