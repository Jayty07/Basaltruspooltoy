"""Clean orange 'mane' pattern for the neck / back of head / upper back (replaces the splotchy projection).

  crest band : solid band around the base of the dorsal spikes (smoothed geodesic offset, clean curved edge)
  spine stripe: straight-edged stripe down the spine under the spine spikes, tapering to a point at mid-back
  zone        : where the old splotchy orange gets repainted (behind the face print, never the face itself)

Writes work/mane_field_{RES}.npz: per-texel signed distance to the band edge (cm, < 0 inside), its outward
surface direction, and the repaint-zone weight (0..1)."""
import sys, numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra
sys.path.insert(0, '/home/claude/tools')
import model
from bake2 import group_of

OUT = '/home/claude/work'
RES = int(sys.argv[1]) if len(sys.argv) > 1 else 4096
NB = 25904
M = model.load(f'{OUT}/Basaultus_Pooltoy_v3.fbx'); v = M['verts']; tris = M['tris']
F = tris[(tris < NB).all(1)]
W = M['weights']; W = W.toarray() if hasattr(W, 'toarray') else np.asarray(W)
gw = {}
for j, n in enumerate(M['bone_names']):
    g = group_of(n); gw[g] = gw.get(g, 0) + W[:NB, j]
def G(name): return gw.get(name, np.zeros(NB))
vb = v[:NB]
m = np.load(f'{OUT}/spike_seg.npz')['m'][:NB]
spike = m >= 0.5

# ---- graph + geodesic distance from the spike bases
e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
e = np.unique(np.sort(e, 1), axis=0)
L = np.linalg.norm(vb[e[:, 0]] - vb[e[:, 1]], axis=1)
A = coo_matrix((np.r_[L, L], (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), shape=(NB, NB)).tocsr()
src = np.where(spike)[0]
dg = dijkstra(A, indices=src, min_only=True, limit=30.0)
dg = np.where(np.isfinite(dg), dg, 30.0)

nbr = [[] for _ in range(NB)]
for a, b in e:
    nbr[a].append(b); nbr[b].append(a)
nbr = [np.array(x) for x in nbr]
def smooth(f, it, lam=0.6):
    f = f.copy()
    for _ in range(it):
        f = (1 - lam) * f + lam * np.array([f[nb].mean() if len(nb) else f[i] for i, nb in enumerate(nbr)])
    return f

head = G('head') + G('headback'); neck = G('neck'); back = G('torso') + G('shoulder')
arm = G('upperarm') + G('forearm') + G('hand') + G('finger')
x, y, z = vb[:, 0], vb[:, 1], vb[:, 2]

# ---- repaint zone (vertex weights, softened); never the printed face or the horn
face = (head > 0.35) & (z > 14) & (y < 239.5)
horn = (y > 234) & (z > 34)
# everywhere the old splotchy projection / spine valley could have painted, minus the printed face and horn
zone = ((head + neck) > 0.3) | ((y > 196) & (np.abs(x) < 48) & (back > 0.25)) | ((back > 0.3) & (y > 150) & (z < 0) & (np.abs(x) < 48))
zone &= ~face & ~horn
zw = np.clip(smooth(zone.astype(float), 3), 0, 1)
zw[face | horn] = 0.0

# ---- crest band: offset of the spike bases, width by body part, smoothed into a clean edge
wsum = head + neck + back + 1e-6
width = (6.0 * head + 8.5 * neck + 7.5 * back) / wsum
f = np.clip(width - dg, -12, 12)
f = smooth(f, 6)
f[~zone & ~spike] = np.minimum(f[~zone & ~spike], -3.0)   # the band lives in the zone only

# ---- per-texel interpolation (barycentric) + per-triangle gradient
D = np.load(f'{OUT}/bake3_{RES}.npz')
P = D['P'].astype(np.float64); tid = D['tid']; Nn = D['N'].astype(np.float64)
t = tris[tid]
ok = (t < NB).all(1)
t = np.where(ok[:, None], t, 0)
p0, p1, p2 = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
e1, e2 = p1 - p0, p2 - p0
nrm = np.cross(e1, e2); a2 = np.linalg.norm(nrm, axis=1); nh = nrm / np.maximum(a2, 1e-12)[:, None]
w_ = P - p0
d00 = (e1 * e1).sum(1); d01 = (e1 * e2).sum(1); d11 = (e2 * e2).sum(1); d20 = (w_ * e1).sum(1); d21 = (w_ * e2).sum(1)
den = np.maximum(d00 * d11 - d01 * d01, 1e-18)
b1 = (d11 * d20 - d01 * d21) / den; b2 = (d00 * d21 - d01 * d20) / den; b0 = 1 - b1 - b2
def interp(fv):
    return b0 * fv[t[:, 0]] + b1 * fv[t[:, 1]] + b2 * fv[t[:, 2]]
def grad(fv):
    g0 = np.cross(nh, p2 - p1); g1 = np.cross(nh, p0 - p2); g2 = np.cross(nh, p1 - p0)
    return (fv[t[:, 0]][:, None] * g0 + fv[t[:, 1]][:, None] * g1 + fv[t[:, 2]][:, None] * g2) / np.maximum(a2, 1e-12)[:, None]
fc = interp(f); gc = grad(f); gm = np.linalg.norm(gc, axis=1)
d_crest = np.where(gm > 0.05, -fc / np.maximum(gm, 0.05), np.where(fc > 0, -4.0, 4.0))
dir_crest = -gc / np.maximum(gm, 1e-6)[:, None]
zt = np.clip(interp(zw), 0, 1)

# ---- spine stripe: |x| under a straight taper, pointed end at mid-back (back-facing surface only)
Y = P[:, 1]; X = P[:, 0]
ws = np.interp(Y, [158, 166, 186, 214, 224], [0.0, 7.5, 10.5, 13.0, 13.0])
backside = (P[:, 2] < -12) | (Nn[:, 2] < -0.2)
d_spine = np.where(backside & (Y > 158) & (Y < 226), np.abs(X) - ws, 50.0)
sx = np.sign(X); sx[sx == 0] = 1
dir_spine = np.stack([sx, np.zeros_like(sx), np.zeros_like(sx)], 1)

# ---- union with a smooth corner
k = 1.5
h = np.clip(0.5 + 0.5 * (d_spine - d_crest) / k, 0, 1)
d = d_spine * (1 - h) + d_crest * h - k * h * (1 - h)
dirv = dir_spine * (1 - h)[:, None] + dir_crest * h[:, None]
dirv -= (dirv * Nn).sum(1, keepdims=True) * Nn
dirv /= np.maximum(np.linalg.norm(dirv, axis=1, keepdims=True), 1e-6)
d = np.where(ok & (zt > 0.002), d, 50.0)
zt = np.where(ok, zt, 0.0)
np.savez(f'{OUT}/mane_field_{RES}.npz', d=d.astype(np.float32), dir=dirv.astype(np.float32), zone=zt.astype(np.float32))
print('zone texels', int((zt > 0.002).sum()), 'inside band', int((d < 0).sum()))
