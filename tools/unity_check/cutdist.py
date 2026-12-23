"""distance past the cuts, for dumplook.py (CUT=1): what the shader hides"""
import re,json,numpy as np
from scipy.spatial import cKDTree
t=open('/home/claude/basaltruspooltoy/Assets/Basaultus/Editor/BasaultusPortalData.cs').read(); Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); BN=[str(b) for b in Z['BN']]; V=Z['v']; W=Z['W']; d=np.full((6,len(V)),-100.); q=0; import sys; sys.path.insert(0,'/home/claude/bl'); from stand import PAR,BP
def under(b): return [b]+[x for k in BP if PAR.get(k)==b for x in under(k)]
for nm in('LegL','LegR','ArmL','ArmR','ShoulderL','ShoulderR'):
    m=re.search(r'name = "'+nm+r'", bone = "(.*?)".*?centre = new Vector3\((.*?)\), normal = new Vector3\((.*?)\)',t,re.S); c,n=[np.array([float(x.strip().rstrip('f')) for x in g.split(',')]) for g in m.groups()[1:]]; w=W[:,[BN.index(b) for b in under(m.group(1)) if b in BN]].sum(1); d[q]=np.minimum((V-c)@n,(w-(.7 if nm[:3]=='Leg' else .5))*40); q+=1
nv=json.load(open('/home/claude/chk/run/scene.json'))['nv']; s=np.fromfile('/home/claude/chk/run/scene.bin','<f4',nv*3).reshape(-1,3)*[-100,100,100]; np.save('/tmp/cutdist.npy',d[:,cKDTree(V).query(s)[1]])
