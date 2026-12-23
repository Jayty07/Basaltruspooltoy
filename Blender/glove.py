"""Monoglove base surface: both forearms and hands, closed with a big ball so taut latex spans between them, tapering to a round tip."""
import numpy as np
from scipy import ndimage as nd
from skimage import measure
import sdfs as S, sys, trimesh, pymeshlab
Z=np.load('sdf.npz'); G,LO,H=S.G,S.LO,S.H; X,Y,ZZ=G[...,0],G[...,1],G[...,2]
def sym(o): return o|o[::-1]
aL,aR=Z['armL_rest'],Z['armR_rest']; arms=sym(aL|aR); print('grid',arms.shape)
body=np.maximum(Z['body_rest'],0)*0+Z['body_rest']; body=np.minimum(body,body[::-1])
# elbows and hand tips
e=S.pb.TR['forearm.L'][0]@np.array(S.pb.BP['forearm.L'])+S.pb.TR['forearm.L'][1]; h=S.pb.TR['forearm.L'][0]@np.array(S.pb.BP['hand.L'])+S.pb.TR['forearm.L'][1]; print('elbow',e.round(1),'hand',h.round(1))
def close(o,r,g):   # dilate r, erode r-g
    d=nd.distance_transform_edt(~o)*H; return r-nd.distance_transform_edt(d<=r)*H - g if False else sd2(d<=r,r-g)
def sd2(o,back):    # sdf of o eroded by back
    ins=nd.distance_transform_edt(o)*H; out=nd.distance_transform_edt(~o)*H; return np.where(o,back-ins,back+out)
sm=lambda f,s: nd.gaussian_filter(f,s)
if __name__=='__main__':
    # tip: a round cap past the finger tips so the claws don't poke out
    pts=np.argwhere(arms)*H+LO; zt=pts[np.abs(pts[:,0])<22]; k=zt[:,2]<np.percentile(zt[:,2],2)+8; print('finger tips',zt[k].min(0),zt[k].max(0)); yc=zt[k][:,1].mean(); zm=zt[:,2].min()
    def cone(p,q,ra,rb):
        p=np.array(p);q=np.array(q); d=q-p; u=np.clip(((G-p)@d)/(d@d),0,1); return np.linalg.norm(G-p-u[...,None]*d,axis=-1)-(ra+(rb-ra)*u)
    ell=(cone((0,yc+1,zm+14),(0,yc+3,zm-9),16.5,11.5)<0)
    spike=(body<0)&(np.abs(X)<15)&(ZZ<-52)&(ZZ>-79)&(Y>140)&(Y<yc+6)
    spike|=(body<0)&(np.abs(X)<15)&(ZZ<-79)&(ZZ>-119)&(Y>yc-9); spike&=~((ZZ<-112)&(Y<yc-4))
    f=sm(close(arms|ell|spike,36.,2.2),2.2)
    np.save('glove_f.npy',f.astype(np.float32))
    aI=sym(Z['armL_infl']|Z['armR_infl']); bI=Z['body_infl']; bI=np.minimum(bI,bI[::-1]); sI=(bI<0)&(np.abs(X)<17)&(ZZ<-52)&(ZZ>-128)&(Y>yc-9)&(Y<yc+14); sI&=~((ZZ<-118)&(Y<yc-3)); fI=sm(close(aI|ell|spike|sI,36.,2.4),2.8); np.save('glove_fi.npy',fI.astype(np.float32))
    v,t,_,_=measure.marching_cubes(np.pad(f,1,constant_values=50),0.0); v=(v-1)*H+LO; m=trimesh.Trimesh(v,t); 
    if m.volume<0: m.invert()
    ms=pymeshlab.MeshSet(); ms.add_mesh(pymeshlab.Mesh(m.vertices,m.faces)); ms.meshing_isotropic_explicit_remeshing(iterations=8,targetlen=pymeshlab.PureValue(3.0),featuredeg=180); q=ms.current_mesh(); np.savez('glove0.npz',v=q.vertex_matrix(),f=q.face_matrix()); print('glove',q.vertex_number(),q.face_number(),q.vertex_matrix().min(0).round(),q.vertex_matrix().max(0).round())
