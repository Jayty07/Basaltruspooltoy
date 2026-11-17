"""Mouth ring placement: frame at the front of the snout (where the printed mouth was), surface height grid in that frame
(x across, y up the face, z out), and the inflation delta there. Writes the C# data snippet to work/mouth_ring.json."""
import sys, json, numpy as np
sys.path.insert(0, '/home/claude/tools'); import model
NB = 25904
M = model.load('/home/claude/work/Basaultus_Pooltoy_v3.fbx'); v = M['verts'][:NB]; F = M['tris']; F = F[(F < NB).all(1)]
D = np.load('/home/claude/work/inflate_delta.npy')[:NB]
cen = v[F].mean(1); fn = np.cross(v[F[:, 1]] - v[F[:, 0]], v[F[:, 2]] - v[F[:, 0]])
def cast(o, d):
    p0, p1, p2 = v[F[:, 0]], v[F[:, 1]], v[F[:, 2]]; e1, e2 = p1 - p0, p2 - p0; h = np.cross(d, e2); a = (e1 * h).sum(1); ok = np.abs(a) > 1e-9
    f = np.where(ok, 1 / np.where(ok, a, 1), 0); s = o - p0; u = f * (s * h).sum(1); q = np.cross(s, e1); w = f * (q @ d); t = f * (e2 * q).sum(1)
    hit = ok & (u >= 0) & (w >= 0) & (u + w <= 1) & (t > 0)
    if not hit.any(): return None
    k = np.argmin(np.where(hit, t, np.inf)); return t[k], k, np.array([1 - u[k] - w[k], u[k], w[k]])
y0 = 220.0
m0 = (np.abs(v[:, 0]) < 1.0) & (np.abs(v[:, 1] - y0) < 1); p = np.array([0.0, y0, v[m0, 2].max()])
n = fn[np.linalg.norm(cen - p, axis=1) < 4].sum(0); n /= np.linalg.norm(n)
ax = np.array([1.0, 0, 0]); ax -= n * (ax @ n); ax /= np.linalg.norm(ax); ay = np.cross(n, ax)
r = cast(p + n * 10, -n); p = p + n * (10 - r[0])                     # exactly on the surface
GS = np.arange(-7, 7.01, 1.0); Hg = np.zeros((len(GS), len(GS)))
for i, gx in enumerate(GS):
    for j, gy in enumerate(GS):
        r = cast(p + ax * gx + ay * gy + n * 15, -n)
        Hg[i, j] = 15 - r[0] if r else np.nan
Hg[np.isnan(Hg)] = np.nanmin(Hg)
r = cast(p + n * 5, -n); tri = F[r[1]]; dmouth = (D[tri] * r[2][:, None]).sum(0)
W = M['weights']; W = (W.toarray() if hasattr(W, 'toarray') else np.asarray(W))[:NB]
bone = M['bone_names'][int(np.argmax((W[tri] * r[2][:, None]).sum(0)))]
print('centre', np.round(p, 2), 'normal', np.round(n, 3), 'across', np.round(ax, 3), 'up', np.round(ay, 3))
print('height grid row y=0:', np.round(Hg[:, 7], 1)); print('column x=0:', np.round(Hg[7, :], 1))
print('inflation delta at the mouth', np.round(dmouth, 2), 'bone', bone)
json.dump(dict(pos=p.tolist(), normal=n.tolist(), across=ax.tolist(), h=np.round(Hg, 2).tolist(), delta=dmouth.tolist(), bone=bone),
          open('/home/claude/work/mouth_ring.json', 'w'))
