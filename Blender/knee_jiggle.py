import re,numpy as np
from scipy.spatial import cKDTree
A=np.load('/home/claude/knee/before.npz',allow_pickle=True)['v'].astype(float); B=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True)['v'].astype(float); t=cKDTree(A); f='/home/claude/basaltruspooltoy/Assets/Basaultus/Editor/BasaultusJiggleData.cs'; s=open(f).read(); out=s
for nm in('QuadL','QuadR','CalfL','CalfR'):
    m=re.search(r'name = "'+nm+r'".*?surface = new Vector3\((-?[\d.]+)f, (-?[\d.]+)f, (-?[\d.]+)f\)',s); p=np.array([float(x) for x in m.groups()]); d,i=t.query(p,k=4); w=1/np.maximum(d,.1); q=p+((B-A)[i]*w[:,None]).sum(0)/w.sum(); new=m.group(0)[:m.group(0).rindex('new Vector3')]+f'new Vector3({q[0]:.2f}f, {q[1]:.2f}f, {q[2]:.2f}f)'; out=out.replace(m.group(0),new); print(nm,p.round(1),'->',q.round(1))
open(f,'w').write(out)
