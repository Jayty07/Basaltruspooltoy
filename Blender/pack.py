"""binder + mitts + bapper paws -> one little-endian binary Unity reads (Assets/Basaultus/Model/Basaultus_Restraints.bytes)
'BASR' version(1) count, then per piece: name, bones (names), nv, nt, nsub; positions, normals (int8 x4), inflated deltas (model cm), weights (u8 per bone), triangles (u16/u32) per submesh, padlock point + facing"""
import numpy as np, struct
B=np.load('binder_final.npz'); M=np.load('mitt_final.npz'); P=np.load('paw_final.npz'); mir=np.array([-1,1,1.])
def st(s): s=s.encode(); return struct.pack('<B',len(s))+s
def piece(name,bones,v,n,d,w,t,m,lock,locki,face):
    o=st(name)+struct.pack('<B',len(bones))+b''.join(map(st,bones))+struct.pack('<II',len(v),4)+v.astype('<f4').tobytes()+n.astype('<f4').tobytes()+d.astype('<f4').tobytes()+w.astype('<f4').tobytes()
    for s in range(4): q=t[m==s]; o+=struct.pack('<I',len(q)*3)+q.astype('<u2' if len(v)<65536 else '<u4').tobytes()
    return o+np.r_[lock,locki,face].astype('<f4').tobytes()
d=lambda P:P['infl']-P['rest']
out=b'BASR'+struct.pack('<II',1,5)
out+=piece('ArmBinder',['upper_arm.L','forearm.L','upper_arm.L.001','forearm.L.001'],B['rest'],B['n'],d(B),B['w'],B['t'],B['m'],B['lock'],B['locki'],B['lockn'])          # the padlock point is where it sits in the binder pose
out+=piece('BallMittL',['forearm.L','hand.L'],M['rest'],M['n'],d(M),M['w'],M['t'],M['m'],M['lock'],M['locki'],M['lockn'])
out+=piece('BallMittR',['forearm.L.001','hand.L.001'],M['rest']*mir,M['n']*mir,d(M)*mir,M['w'],M['t'][:,::-1],M['m'],M['lock']*mir,M['locki']*mir,M['lockn']*mir)
# the paws' fourth material is pink; their padlock sits on the forearm, near the elbow
out+=piece('BapperPawL',['upper_arm.L','forearm.L','hand.L'],P['rest'],P['n'],d(P),P['w'],P['t'],P['m'],P['lock'],P['locki'],P['lockn'])
out+=piece('BapperPawR',['upper_arm.L.001','forearm.L.001','hand.L.001'],P['rest']*mir,P['n']*mir,d(P)*mir,P['w'],P['t'][:,::-1],P['m'],P['lock']*mir,P['locki']*mir,P['lockn']*mir)
open('Basaultus_Restraints.bytes','wb').write(out); print(len(out)//1024,'KB', 'lock',B['lock'].round(2),B['lockn'].round(2),'mitt lock',M['lock'].round(2),M['lockn'].round(2))
