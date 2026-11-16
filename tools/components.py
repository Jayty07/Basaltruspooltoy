import model, numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
M = model.load()
v = M['verts']; tris = M['tris']; n = len(v)
# vertex adjacency via triangles
r = np.r_[tris[:,0],tris[:,1],tris[:,2]]; c = np.r_[tris[:,1],tris[:,2],tris[:,0]]
A = coo_matrix((np.ones(len(r)),(r,c)),shape=(n,n))
ncomp, lab = connected_components(A, directed=False)
print('components', ncomp)
sizes = np.bincount(lab)
order = np.argsort(-sizes)
names = M['bone_names']; W = M['weights']
for k in order[:60]:
    idx = np.where(lab==k)[0]
    ctr = v[idx].mean(0); ext = v[idx].max(0)-v[idx].min(0)
    dom = names[np.bincount(W[idx].argmax(1)).argmax()]
    print(k, sizes[k], ctr.round(1), ext.round(1), dom)
np.save('/home/claude/work/comp_label.npy', lab)
# UV islands: connected via shared uv indices
sc = M['sc']; tri_pv = M['tri_pv']; uvi = sc['uvidx'][tri_pv]
nu = len(sc['uv'])
r = np.r_[uvi[:,0],uvi[:,1],uvi[:,2]]; c = np.r_[uvi[:,1],uvi[:,2],uvi[:,0]]
A = coo_matrix((np.ones(len(r)),(r,c)),shape=(nu,nu))
nisl, ulab = connected_components(A, directed=False)
print('uv islands', nisl)
tri_isl = ulab[uvi[:,0]]
print('largest islands (tris):', np.sort(np.bincount(tri_isl))[::-1][:20])
np.save('/home/claude/work/tri_island.npy', tri_isl)
