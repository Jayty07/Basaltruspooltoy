"""the real open edge a cut leaves (same rule as BakePortalUVs), seen from the upper bone in the standing pose"""
import numpy as np
from stand import *
Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); BN=[str(b) for b in Z['BN']]; W=Z['W'].astype(float); F=Z['F']; ST=bones(True); v,vi=Z['v'].astype(float),Z['vi'].astype(float)
def under(b): return [b]+[x for k in BP if PAR.get(k)==b for x in under(k)]
_S={}
def seen(bone,inf):
    if (bone,inf) not in _S: Ti=np.linalg.inv(ST[bone]); y=skin(vi if inf else v,W,BN,ST); _S[bone,inf]=y@Ti[:3,:3].T+Ti[:3,3]
    return _S[bone,inf]
def share(bone): return W[:,[BN.index(b) for b in under(bone) if b in BN]].sum(1)
def edge(bone,c,n,th,inf):
    d=np.minimum((v-c)@n,(share(bone)-th)*40); X=seen(bone,inf); P=[]
    for i,j in((0,1),(1,2),(2,0)):
        a,b=F[:,i],F[:,j]; k=(d[a]>0)!=(d[b]>0); t=d[a][k]/(d[a][k]-d[b][k]); P.append(X[a[k]]+(X[b[k]]-X[a[k]])*t[:,None])
    return np.vstack(P)
if __name__=='__main__':
    n=np.array([.9858,-.0355,-.1639]); n/=np.linalg.norm(n)
    for x in(66.4,70,73,76):
        for th in(.5,.3,.15):
            c=np.array([x,192.4,-1.1]); o=[]
            for inf in(0,1): p=edge('upper_arm.L',c,n,th,inf); h=(p-c)@n; o.append('%s h %.0f..%.0f y %.0f..%.0f z %.0f..%.0f'%('infl' if inf else 'rest',np.percentile(h,2),np.percentile(h,98),p[:,1].min(),p[:,1].max(),p[:,2].min(),p[:,2].max()))
            print(x,th,' | '.join(o))
    C=np.load('cuts.npz')
    for nm,b,th in(('ArmL','upper_arm.L',.5),('ArmR','upper_arm.L.001',.5),('LegL','thigh.L',.7),('LegR','thigh.R',.7)):
        for inf in(0,1): p=edge(b,C[nm+'_c'],C[nm+'_n'],th,inf); h=(p-C[nm+('_ci' if inf else '_c')])@C[nm+'_n']; print(nm,inf,'edge h',np.percentile(h,[0,2,50,98,100]).round(1))
