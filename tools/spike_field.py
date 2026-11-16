"""Per-texel spike membership (interpolated crease-aligned field) for the 4096 bake."""
import sys, numpy as np
sys.path.insert(0, '/home/claude/tools')
import model
OUT = '/home/claude/work'
RES = int(sys.argv[1]) if len(sys.argv) > 1 else 4096
D = np.load(f'{OUT}/bake3_{RES}.npz')
P = D['P'].astype(np.float64); tid = D['tid']
S = np.load(f'{OUT}/spike_seg.npz'); m = S['m']
M = model.load(f'{OUT}/Basaultus_Pooltoy_v3.fbx'); v = M['verts']; tris = M['tris']
assert tid.max() < len(tris)
t = tris[tid]
p0, p1, p2 = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
e1 = p1 - p0; e2 = p2 - p0; n = np.cross(e1, e2); a2 = np.linalg.norm(n, axis=1); nh = n / np.maximum(a2, 1e-12)[:, None]
# barycentrics of the texel position
w = P - p0
d00 = (e1 * e1).sum(1); d01 = (e1 * e2).sum(1); d11 = (e2 * e2).sum(1); d20 = (w * e1).sum(1); d21 = (w * e2).sum(1)
den = np.maximum(d00 * d11 - d01 * d01, 1e-18)
b1 = (d11 * d20 - d01 * d21) / den; b2 = (d00 * d21 - d01 * d20) / den; b0 = 1 - b1 - b2
m0, m1, m2 = m[t[:, 0]], m[t[:, 1]], m[t[:, 2]]
mi = b0 * m0 + b1 * m1 + b2 * m2
# surface gradient of the linear field on each triangle
g0 = np.cross(nh, p2 - p1); g1 = np.cross(nh, p0 - p2); g2 = np.cross(nh, p1 - p0)
grad = (m0[:, None] * g0 + m1[:, None] * g1 + m2[:, None] * g2) / np.maximum(a2, 1e-12)[:, None]
np.savez(f'{OUT}/spike_field_{RES}.npz', m=mi.astype(np.float32), grad=grad.astype(np.float32))
print('texels', len(mi), 'inside', int((mi > 0.5).sum()))
