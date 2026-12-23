"""Body in the binder pose (hands behind the back), rest and inflated + per-side transforms."""
import sys,numpy as np; sys.path.insert(0,'/home/claude/tools'); import model
Z=np.load('/home/claude/work/new/body_full.npz'); M=model.load('/home/claude/work/new/Basaultus_Pooltoy_v3.fbx'); BP=M['bone_pos'];PAR=M['bone_parent'];BN=[str(b) for b in Z['BN']]
def rb(a,b):
    a=a/np.linalg.norm(a);b=b/np.linalg.norm(b);c=np.cross(a,b);s=np.linalg.norm(c);d=a@b;k=c/s;K=np.array([[0,-k[2],k[1]],[k[2],0,-k[0]],[-k[1],k[0],0]]); return np.eye(3)+K*s+K@K*(1-d)
def chain(b):
    o=[]
    while b is not None: o.append(b);b=PAR.get(b)
    return o
TR={}; UPD=(.12,-.52,-.846); AIM=(5.,163.,-92.)
for s,x in(('L',1),('R',-1)):
    sf='' if s=='L' else '.001'; p1,p2,p3=[np.array(BP[b+'.L'+sf]) for b in('upper_arm','forearm','hand')]
    R1=rb(p2-p1,np.array([UPD[0]*x,UPD[1],UPD[2]])); t1=p1-R1@p1; e=R1@p2+t1; R2=rb(R1@(p3-p2),np.array([AIM[0]*x,AIM[1],AIM[2]])-e); Rf=R2@R1; TR['upper_arm.L'+sf]=(R1,t1); TR['forearm.L'+sf]=(Rf,e-Rf@p2)
def pose(v,W=Z['W'],bn=BN):
    out=np.zeros_like(v)
    for i,b in enumerate(bn):
        k=next((c for c in chain(b) if c in TR),None); w=W[:,i:i+1]; out+=w*(v if k is None else v@TR[k][0].T+TR[k][1])
    return out
if __name__=='__main__':
    pv,pvi=pose(Z['v']),pose(Z['vi']); arm=np.zeros(len(pv),int)
    dom=np.array([chain(BN[i]) for i in Z['W'].argmax(1)],object)
    for s,sf in((1,'.L'),(2,'.L.001')):
        for i,b in enumerate(BN):
            if 'forearm'+sf in chain(b) and b.endswith(sf): arm[Z['W'].argmax(1)==i]=s
    np.savez('posedA.npz',v=pv,vi=pvi,F=Z['F'],arm=arm,**{f'{k}|{n}':x for k,(R,t) in TR.items() for n,x in(('R',R),('t',t))})
    for s in(1,2):
        for n,q in(('rest',pv),('infl',pvi)): p=q[arm==s]; print(s,n,p.min(0).round(0),p.max(0).round(0))
    for b in('forearm.L','hand.L','upper_arm.L','spine.003','spine.002','spine.001','spine','spine.006','spine.007'): 
        k=next((c for c in chain(b) if c in TR),None); q=np.array(BP[b]); print(b,q.round(1),'->',(q if k is None else TR[k][0]@q+TR[k][1]).round(1),'parent',PAR.get(b))
