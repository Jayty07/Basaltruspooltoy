"""The pose the avatar stands in in game (BuildSkeleton in BasaultusSetup.cs): spine upright, legs straight down, soles flat, arms level. bones(flat=True) -> {bone: 4x4} in model cm,
skin(v,W,BN,M) moves the skin along, unskin takes it back to the model's own pose."""
import numpy as np, sys, warnings; warnings.simplefilter('ignore'); sys.path.insert(0,'/home/claude/tools'); import model
MD=model.load('/home/claude/work/final/Basaultus_Pooltoy_v3.fbx'); BP={k:np.array(v,float) for k,v in MD['bone_pos'].items()}; PAR=MD['bone_parent']
def ft(a,b):
    a=a/np.linalg.norm(a); b=b/np.linalg.norm(b); v=np.cross(a,b); c=a@b; K=np.array([[0,-v[2],v[1]],[v[2],0,-v[0]],[-v[1],v[0],0]]); return np.eye(3)+K+K@K/(1+c)
def bones(flat=True,legs_only=False):
    T={b:np.eye(4) for b in BP}; kids={}; [kids.setdefault(PAR.get(b),[]).append(b) for b in BP]
    def under(b): return [b]+[x for k in kids.get(b,[]) for x in under(k)]
    pos=lambda b:(T[b]@np.r_[BP[b],1])[:3]
    def turn(b,R):
        p=pos(b); X=np.eye(4); X[:3,:3]=R; X[:3,3]=p-R@p
        for k in under(b): T[k]=X@T[k]
    aim=lambda b,c,f:(lambda cur:turn(b,ft(cur,f(cur))))(pos(c)-pos(b))
    tail=[b for b in BP if b.lower().startswith('tail') and not str(PAR.get(b)).lower().startswith('tail')]
    up,down=lambda d:np.array([0,1.,0]),lambda d:np.array([0,-1.,0]); f0=(pos('foot.L')[1]+pos('foot.R')[1])/2
    ch=['spine','spine.001','spine.002','spine.003','spine.004','spine.005']
    for a,b in zip(ch,ch[1:]): aim(a,b,up)
    for s in 'LR':
        aim('thigh.'+s,'shin.'+s,down); aim('shin.'+s,'foot.'+s,down)
        if flat: turn('foot.'+s,T['foot.'+s][:3,:3].T)
        else: aim('foot.'+s,'toe.'+s,lambda d:np.array([d[0],0,d[2]]))
    for s in('.L','.L.001'):
        for a,b in(('upper_arm','forearm'),('forearm','hand'),('hand','f_middle.01')): aim(a+s,b+s,lambda d:np.array([np.sign(d[0]),0,0]))
    lift=f0-min(pos('foot.L')[1],pos('foot.R')[1]); 
    for b in T: T[b]=np.array([[1,0,0,0],[0,1,0,lift],[0,0,1,0],[0,0,0,1.]])@T[b]
    return T
def blend(W,BN,M): return np.einsum('vb,bij->vij',W/np.maximum(W.sum(1,keepdims=True),1e-9),np.stack([M[b] for b in BN]))
def skin(v,W,BN,M): B=blend(W,BN,M); return np.einsum('vij,vj->vi',B[:,:3,:3],v)+B[:,:3,3]
def unskin(x,W,BN,M): B=blend(W,BN,M); return np.linalg.solve(B[:,:3,:3],(x-B[:,:3,3])[...,None])[...,0]
if __name__=='__main__':
    sys.argv=['x','/tmp/look/rest.bin']; exec(open('dumpdiff.py').read().split("V,U=load(")[0]); V,U=load('/tmp/look/rest.bin'); s=np.fromfile('/home/claude/chk/run/scene.bin','<f4',len(V)*3).reshape(-1,3)*[-100,100,100]
    Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); BN=[str(b) for b in Z['BN']]; from scipy.spatial import cKDTree; i=cKDTree(Z['v']).query(s)[1]
    x=skin(Z['v'].astype(float),Z['W'].astype(float),BN,bones(False)); d=np.linalg.norm(x[i]-V,axis=1); tl=Z['W'][:,[k for k,b in enumerate(BN) if 'tail' in b.lower()]].sum(1)[i]; print('same as the build within, cm: legs',d[(tl<.01)&(s[:,1]<118)&(abs(s[:,0])<95)].max().round(2),'rest',d[tl<.01].max().round(2),'tail',d[tl>.01].max().round(2) if (tl>.01).any() else '-')
    O=np.load('/home/claude/work/final/body_full.npz',allow_pickle=True)['v']
    for n,Q in(('original model',O),('now',Z['v'])):
        for nm,fl in(('own pose',None),('build today',False),('soles flat',True)):
            y=Q if fl is None else skin(Q.astype(float),Z['W'].astype(float),BN,bones(fl)); f=(Q[:,1]<12)&(Q[:,0]>5); z=Q[f][:,2]; print(n,nm,'lowest at heel %.1f, at toes %.1f'%(y[f][z<np.percentile(z,30)][:,1].min(),y[f][z>np.percentile(z,70)][:,1].min()))
