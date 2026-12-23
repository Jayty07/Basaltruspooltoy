"""caps and sword limbs (mech.npz) -> Assets/Basaultus/Model/Basaultus_Limbs.bytes. 'BASR' version 2: as pack.py, with UVs after the weights and no padlock point"""
import numpy as np, struct
M=np.load('mech.npz'); st=lambda s:(lambda b:struct.pack('<B',len(b))+b)(s.encode()); f=lambda a:np.asarray(a,'<f4').tobytes(); out=b''; n=0
PC={f'Cap{k}':[b] for k,b in(('ArmL','upper_arm.L'),('ArmR','upper_arm.L.001'),('LegL','thigh.L'),('LegR','thigh.R'),('ShoulderL','upper_arm.L'),('ShoulderR','upper_arm.L.001'))}; PC['SwordArms']=['upper_arm.L','forearm.L','upper_arm.L.001','forearm.L.001']; PC['SwordLegs']=['thigh.L','shin.L','thigh.R','shin.R']
for k,b in PC.items():
    v,nn,d,w,uv,t,m=[M[f'{k}_{x}'] for x in('v','n','d','w','uv','t','m')]; assert len(v)<65536 and np.isfinite(v).all() and np.isfinite(nn).all() and np.isfinite(d).all(),k; ns=int(m.max())+1
    out+=st(k)+struct.pack('<B',len(b))+b''.join(map(st,b))+struct.pack('<II',len(v),ns)+f(v)+f(nn)+f(d)+f(w)+f(uv)
    for q in range(ns): x=t[m==q]; out+=struct.pack('<I',x.size)+x.astype('<u2').tobytes()
    n+=1; print(k,len(v),'points',len(t),'triangles')
open('/home/claude/basaltruspooltoy/Assets/Basaultus/Model/Basaultus_Limbs.bytes','wb').write(b'BASR'+struct.pack('<II',2,n)+out)
