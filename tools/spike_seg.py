"""Dorsal spike segmentation on the mesh: core faces grown out to the concave crease at each spike's base.
Writes work/spike_seg.npz (per-vertex membership 0 / 0.5 / 1, per-face label)."""
import sys, numpy as np, cv2
from collections import deque
from scipy import ndimage
sys.path.insert(0, '/home/claude/tools')
import model, raster
from bake2 import group_of

OUT = '/home/claude/work'
N_BODY_V = 25904
M = model.load(f'{OUT}/Basaultus_Pooltoy_v3.fbx')
v = M['verts']; tris_all = M['tris']
body_f = np.where((tris_all < N_BODY_V).all(1))[0]
F = tris_all[body_f]
nv = N_BODY_V
W = M['weights']; names = M['bone_names']
W = W.toarray() if hasattr(W, 'toarray') else np.asarray(W)
GR = ['head', 'headback', 'neck', 'torso', 'shoulder', 'tail']
gw = {g: np.zeros(len(v)) for g in set(group_of(n) for n in names)}
for j, n in enumerate(names):
    gw[group_of(n)] += W[:, j]
dorsal_w = sum(gw.get(g, 0) for g in GR)

# ---- protrusion above the 7 cm opened body, smoothed over the mesh
OP = np.load(f'{OUT}/opened.npz')
prot = ndimage.map_coordinates(OP['d_er'], ((v - OP['lo']) / OP['vs']).T, order=1, mode='nearest') - OP['rho']
nbr = [[] for _ in range(nv)]
for a, b, c in F:
    nbr[a] += [b, c]; nbr[b] += [a, c]; nbr[c] += [a, b]
nbr = [np.unique(x) for x in nbr]
ps = prot[:nv].copy()
for _ in range(3):
    ps = np.array([0.5 * ps[i] + 0.5 * ps[nb].mean() if len(nb) else ps[i] for i, nb in enumerate(nbr)])

# ---- analytic tail-spike field (same as paint.py)
tp = np.load(f'{OUT}/tail_profile.npz')
def d_tail_spike(Pc):
    z = Pc[:, 2]
    hw = np.interp(z, tp['zb'], tp['mx']); yc = np.interp(z, tp['zb'], tp['yc']); yb = np.interp(z, tp['zb'], tp['ybot'])
    hh = np.maximum(yc - yb, 3.0)
    e = np.sqrt((Pc[:, 0] / np.maximum(hw, 2)) ** 2 + ((Pc[:, 1] - yc) / hh) ** 2)
    d = (1.035 - e) * np.minimum(hw, hh)
    return np.where(Pc[:, 1] > yc + 0.3 * hh, d, 1e3)

# ---- faces
p0, p1, p2 = v[F[:, 0]], v[F[:, 1]], v[F[:, 2]]
fn = np.cross(p1 - p0, p2 - p0); fa = np.linalg.norm(fn, axis=1); fn /= np.maximum(fa, 1e-12)[:, None]
fc = (p0 + p1 + p2) / 3
fprot = ps[F].mean(1)
fdor = dorsal_w[F].mean(1)
is_tail = (gw['tail'][F].mean(1) > 0.5) & (fc[:, 2] < -42)
dts = d_tail_spike(fc)
horn = (fc[:, 1] > 236) & (fc[:, 2] > 36)
front = ((fc[:, 2] > -5) & (fc[:, 1] < 200)) | ((gw['head'][F].mean(1) > 0.5) & (fc[:, 2] > 14) & (fc[:, 1] < 239.5))
elig = (fdor > 0.5) & ~horn & ~front
yc_t = np.interp(fc[:, 2], tp['zb'], tp['yc']); hh_t = np.maximum(yc_t - np.interp(fc[:, 2], tp['zb'], tp['ybot']), 3.0)
z_end = v[:nv][gw['tail'][:nv] > 0.5, 2].min()          # tail tip: thin enough to read as a protrusion, but not a spike
core = np.where(is_tail, (dts < -0.8) | ((fprot > 1.3) & (fc[:, 1] > yc_t + 0.5 * hh_t) & (fc[:, 2] > z_end + 15)), elig & (fprot > 1.5))
guard = np.where(is_tail, dts < 0.8, elig & (fprot > 0.35))


import heapq
# ---- concavity per vertex (cotan mean curvature along the normal; > 0 = concave crease)
L = np.zeros((nv, 3)); A = np.zeros(nv); vn = np.zeros((nv, 3))
P0, P1, P2 = v[F[:, 0]], v[F[:, 1]], v[F[:, 2]]
fnu = np.cross(P1 - P0, P2 - P0)
for k in range(3):
    np.add.at(vn, F[:, k], fnu)
vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12)
for k in range(3):
    i, j, l = F[:, k], F[:, (k + 1) % 3], F[:, (k + 2) % 3]
    u = v[j] - v[l]; w = v[i] - v[l]                       # angle at l, opposite edge (i, j)
    cot = (u * w).sum(1) / np.maximum(np.linalg.norm(np.cross(u, w), axis=1), 1e-12)
    np.add.at(L, i, cot[:, None] * (v[j] - v[i])); np.add.at(L, j, cot[:, None] * (v[i] - v[j]))
    np.add.at(A, i, np.linalg.norm(fnu, axis=1) / 6)
conc = (L * vn).sum(1) / np.maximum(2 * A, 1e-9)
conc = np.array([0.5 * conc[i] + 0.5 * conc[nb].mean() if len(nb) else conc[i] for i, nb in enumerate(nbr)])

# ---- seeds
lab = np.zeros(nv, np.int8)                 # 0 unknown, 1 spike, 2 body
sv = np.unique(F[core].ravel())
# graph distance from the spike seeds (Dijkstra over edges)
dist = np.full(nv, np.inf); dist[sv] = 0
hq = [(0.0, int(i)) for i in sv]
while hq:
    d, i = heapq.heappop(hq)
    if d > dist[i] or d > 12: continue
    for j in nbr[i]:
        nd = d + np.linalg.norm(v[i] - v[j])
        if nd < dist[j]:
            dist[j] = nd; heapq.heappush(hq, (nd, int(j)))
eligv = np.zeros(nv, bool)
for k in range(3):
    eligv[F[elig | is_tail, k]] = True

# ---- protect each spike's lower flank: no body markers inside the downward extension of its cone
core_v = np.zeros(nv, bool); core_v[sv] = True
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
rows = [i for i in range(nv) if core_v[i] for j in nbr[i] if core_v[j]]
cols = [j for i in range(nv) if core_v[i] for j in nbr[i] if core_v[j]]
A_ = coo_matrix((np.ones(len(rows)), (rows, cols)), shape=(nv, nv))
ncomp, comp_of = connected_components(A_, directed=False)
shield = np.zeros(nv, bool)
for cidx in np.unique(comp_of[core_v]):
    C = np.where(core_v & (comp_of == cidx))[0]
    if len(C) < 4: continue
    Bk = np.array([i for i in C if any(not core_v[j] for j in nbr[i])])
    if len(Bk) < 3: continue
    tip = C[np.argmax(ps[C])]
    b = v[Bk].mean(0); ax = v[tip] - b; Lk = np.linalg.norm(ax)
    if Lk < 1.0: continue
    ax /= Lk
    def hr(P):
        d = P - b; h = d @ ax; r = np.linalg.norm(d - h[:, None] * ax, axis=1); return h, r
    hB, rB = hr(v[Bk]); Rk = rB.mean()
    hC, rC = hr(v[C])
    slope = np.polyfit(hC, rC, 1)[0] if len(C) > 6 else -0.4
    tana = float(np.clip(-slope, 0.1, 1.2))
    depth = min(1.6 * Lk, 22.0)
    near = np.where(np.linalg.norm(v[:nv] - b, axis=1) < depth + Rk + 15)[0]
    h, r = hr(v[near])
    inside = (h < 0.5) & (h > -depth) & (r < (Rk + np.maximum(-h, 0) * tana) * 1.2 + 1.0)
    shield[near[inside]] = True
print('flank-shielded vertices', int(shield.sum()))
lab[(dist > 10) & (ps < 0.6) & ~shield] = 2
lab[~eligv] = 2
lab[sv] = 1

# ---- marker watershed on concavity: the two floods meet on the crease ridge at each spike's base
hq = []; cnt = 0
for i in np.where(lab > 0)[0]:
    for j in nbr[i]:
        if lab[j] == 0:
            heapq.heappush(hq, (conc[j], cnt, int(j), int(lab[i]))); cnt += 1
while hq:
    c, _, i, l = heapq.heappop(hq)
    if lab[i]: continue
    lab[i] = l
    for j in nbr[i]:
        if lab[j] == 0:
            heapq.heappush(hq, (conc[j], cnt, int(j), l)); cnt += 1

m = (lab == 1).astype(float)
# centre the boundary on the crease: the more concave end of every boundary edge sits at 0.5
for a, b, c in F:
    for x, y in ((a, b), (b, c), (c, a)):
        if lab[x] != lab[y]:
            r = x if conc[x] >= conc[y] else y
            m[r] = 0.55 if lab[r] == 1 else 0.45
mv = np.zeros(len(v)); mv[:nv] = m
facel = (m[F].mean(1) > 0.5)
np.savez(f'{OUT}/spike_seg.npz', m=mv, face_lab=facel, body_f=body_f)
print('spike verts', (lab == 1).sum(), 'boundary', (m == 0.5).sum())

col = np.zeros((len(tris_all), 3)) + 0.62
mt = mv[tris_all].mean(1)
col[mt > 0.5] = [0.85, 0.12, 0.1]
col[(mt > 0.2) & (mt <= 0.5)] = [0.9, 0.6, 0.5]
tri_n = np.load(f'{OUT}/v3_tri_n.npy')
views = {
 'back': (np.array([[-1, 0, 0], [0, 1, 0], [0, 0, -1.0]]), np.array([0, 200, -20.0]), 6.0, 900, 700),
 'side': (np.array([[0, 0, -1.0], [0, 1, 0], [1, 0, 0]]), np.array([0, 205, -20.0]), 6.0, 900, 700),
 'tail': (np.array([[0, 0, -1.0], [0, 1, 0], [1, 0, 0]]), np.array([0, 120, -160.0]), 3.0, 1100, 500),
 'head': (np.array([[0.62, 0, 0.78], [0, 1, 0], [-0.78, 0, 0.62]]), np.array([0, 226, 25.0]), 10.0, 900, 640),
 'front': (np.array([[1, 0, 0], [0, 1, 0], [0, 0, 1.0]]), np.array([0, 127, 0.0]), 2.45, 1000, 680),
 'backside': (np.array([[-0.7071, 0, -0.7071], [0, 1, 0], [0.7071, 0, -0.7071]]), np.array([-10, 210, -20.0]), 6.0, 1000, 700),
}
for nm, (R, ctr, sc, Wd, H) in views.items():
    R = R / np.linalg.norm(R, axis=1, keepdims=True)
    img, _ = raster.render_view(v, tris_all, Wd, H, R, sc, ctr, tri_n=tri_n, colors=col, bg=(242, 232, 232))
    cv2.imwrite(f'/tmp/seg_{nm}.png', (img[..., ::-1] * 255).astype(np.uint8))
