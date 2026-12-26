"""blender -b -P poke.py : in many poses, can any skin that belongs under the glove be seen from outside?"""
import sys,numpy as np; from mathutils.bvhtree import BVHTree; from mathutils import Vector
Q=np.load('paw_final.npz'); S=np.load('paw_shape.npz'); Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); BN=[str(x) for x in Z['BN']]; W=Z['W'].astype(float); EL,HA=S['ELB'],S['O']; fa=S['fa']; CUT=float(S['CUT'])
ua,f1=BN.index('upper_arm.L'),BN.index('forearm.L'); hand=[i for i,x in enumerate(BN) if not x.endswith('.L.001') and any(x.startswith(k) for k in('hand','palm','f_','thumb'))]; BW=np.c_[W[:,ua],W[:,f1],W[:,hand].sum(1)]; tot=BW.sum(1); BW/=np.maximum(tot[:,None],1e-6); fing=W[:,[i for i in hand if BN[i].startswith(('f_','thumb'))]].sum(1)>.15
def rot(axis,g):
    axis=np.array(axis,float)/np.linalg.norm(axis); g=np.radians(g); C=np.array([[0,-axis[2],axis[1]],[axis[2],0,-axis[0]],[-axis[1],axis[0],0]]); return np.eye(3)+np.sin(g)*C+(1-np.cos(g))*C@C
def pose(x,w_,e,wx,wz,tw): Rf=rot((0,1,0),-e); Rh=Rf@rot((0,1,0),wx)@rot((0,0,1),wz)@rot(fa,tw); xf=(x-EL)@Rf.T+EL; hj=(HA-EL)@Rf.T+EL; xh=(x-HA)@Rh.T+hj; return w_[:,:1]*x+w_[:,1:2]*xf+w_[:,2:3]*xh
rng=np.random.default_rng(1); D=rng.normal(size=(90,3)); D/=np.linalg.norm(D,axis=1)[:,None]; F=S['F']; E=np.sort(np.vstack([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]),1); q_,c_=np.unique(E,axis=0,return_counts=True); rim=q_[c_==1]; r=np.unique(rim); n0=len(S['V']); t=np.vstack([F,np.c_[rim,np.full(len(rim),n0)]]); K=np.vstack([S['K'],S['K'][r].mean(0)]); add=lambda X:np.vstack([X,X[r].mean(0)])          # the open end closed with a lid
for lab,B,G in(('rest',Z['v'].astype(float),add(S['V'])),('inflated',Z['vi'].astype(float),add(S['VI']))):
    s=(Z['v']-EL)@fa; idx=np.flatnonzero((tot>.9)&(Z['v'][:,0]>60)&(s>CUT+3)&~fing)
    for p in((0,0,0,0),(60,0,0,0),(110,0,0,0),(0,22,0,0),(0,-22,0,0),(0,0,22,0),(0,0,-22,0),(0,0,0,40),(0,0,0,-40),(90,16,16,30),(0,50,0,0),(0,0,-50,0)):
        g=pose(G,K,*p); T=BVHTree.FromPolygons(g.tolist(),t.tolist()); b=pose(B[idx],BW[idx],*p); seen=[]
        for k,x in enumerate(b):
            for d in D:
                h=T.ray_cast(Vector(x+d*.05),Vector(d)); 
                if h[0] is None: seen.append(k); break
        print('%-9s elbow %3d wrist %3d %3d twist %3d: skin points in sight %d'%(lab,*p,len(seen)),(Z['v'][idx][seen].mean(0).round() if seen else ''),flush=True)
