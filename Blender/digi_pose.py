import sys,numpy as np; sys.path.insert(0,'/home/claude/tools'); import model
Z=np.load('/home/claude/work/digi/body_full.npz'); M=model.load('/home/claude/work/digi/Basaultus_Pooltoy_v3.fbx'); BP=M['bone_pos'];PAR=M['bone_parent'];BN=[str(b) for b in Z['BN']]
def rx(a): c,s=np.cos(np.radians(a)),np.sin(np.radians(a)); return np.array([[1,0,0],[0,c,-s],[0,s,c]])
def rz(a): c,s=np.cos(np.radians(a)),np.sin(np.radians(a)); return np.array([[c,-s,0],[s,c,0],[0,0,1]])
def chain(b):
    o=[]
    while b is not None: o.append(b);b=PAR.get(b)
    return o
def pose(v,ang):
    out=np.zeros_like(v); T={}
    for s in 'LR':
        th,kn=ang[s]; R1=th; p1=np.array(BP['thigh.'+s]);p2=np.array(BP['shin.'+s]); t1=p1-R1@p1; R2=R1@kn; e=R1@p2+t1; T['thigh.'+s]=(R1,t1);T['shin.'+s]=(R2,e-R2@p2)
    for i,b in enumerate(BN):
        ch=chain(b); k=next((c for c in ch if c in T),None); w=Z['W'][:,i:i+1]
        out+=w*(v if k is None else v@T[k][0].T+T[k][1])
    return out
P={'walk':{'L':(rx(-32),rx(18)),'R':(rx(24),rx(12))},'kneel':{'L':(rx(-70),rx(80)),'R':(rx(5),rx(35))},'wide':{'L':(rz(20),np.eye(3)),'R':(rz(-20),np.eye(3))}}
r={}
for n,a in P.items():
    r[n]=pose(Z['v'],a); r[n+'_i']=pose(Z['vi'],a)
np.savez('/tmp/posed.npz',F=Z['F'],**r)
