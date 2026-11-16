"""Placement search for the vinyl handles. Around each original attach point, map the surface at 1 cm (rest height,
inflation delta, inflation folds of nearby vinyl, crest-spike membership) and pick the largest handle whose pads sit on
clean vinyl: no creases, no spikes, never swallowed by a fold at full inflation, close to the original spot.
Writes work/handle_place.json (new centre/frame/size per handle; right side mirrored)."""
import sys, json, numpy as np
sys.path.insert(0, '/home/claude/tools')
import model
NB = 25904
M = model.load('/home/claude/work/Basaultus_Pooltoy_v3.fbx')
v = M['verts'][:NB]; tris = M['tris']; F = tris[(tris < NB).all(1)]
vi = v + np.load('/home/claude/work/inflate_delta.npy')[:NB]
spk = np.load('/home/claude/work/spike_seg.npz')['m'][:NB]
D = json.load(open('/home/claude/work/handle_surface.json'))
cen = (v[F[:, 0]] + v[F[:, 1]] + v[F[:, 2]]) / 3
fn = np.cross(v[F[:, 1]] - v[F[:, 0]], v[F[:, 2]] - v[F[:, 0]])          # area-weighted face normals (rest)

def cast(verts, o, d, cand):
    p0, p1, p2 = verts[F[cand, 0]], verts[F[cand, 1]], verts[F[cand, 2]]
    e1, e2 = p1 - p0, p2 - p0; h = np.cross(d, e2); a = (e1 * h).sum(1); ok = np.abs(a) > 1e-9
    f = np.where(ok, 1 / np.where(ok, a, 1), 0); s = o - p0
    u = f * (s * h).sum(1); q = np.cross(s, e1); w = f * (q @ d); t = f * (e2 * q).sum(1)
    hit = ok & (u >= 0) & (w >= 0) & (u + w <= 1) & (t > 1e-4)
    if not hit.any(): return None
    k = np.argmin(np.where(hit, t, np.inf)); return t[k], cand[k], np.array([1 - u[k] - w[k], u[k], w[k]])

def frame(h):
    p = np.array(h['pos']); n = np.array(h['normal']); n /= np.linalg.norm(n); al = np.array(h['along'])
    z = np.cross(al, n); z /= np.linalg.norm(z); al = np.cross(n, z); return p, n, al, z

XS = np.arange(-36, 37, 1.0); ZS = np.arange(-12, 13, 1.0)
def surface_map(name):
    p, n, al, z = frame(D[name])
    cand = np.where(np.linalg.norm(cen - p, axis=1) < 85)[0]
    local = np.where(np.linalg.norm(cen - p, axis=1) < 40)[0]
    S = dict(h=np.full((len(XS), len(ZS)), np.nan), dy=np.zeros((len(XS), len(ZS))), cov=np.zeros((len(XS), len(ZS))),
             spk=np.zeros((len(XS), len(ZS))))
    for i, x in enumerate(XS):
        for j, zz in enumerate(ZS):
            r = cast(v, p + al * x + z * zz + n * 30, -n, cand)
            if r is None: continue
            t, tri, b = r
            S['h'][i, j] = 30 - t
            S0 = (v[F[tri]] * b[:, None]).sum(0); S1 = (vi[F[tri]] * b[:, None]).sum(0)
            S['dy'][i, j] = (S1 - S0) @ n
            S['spk'][i, j] = spk[F[tri]] @ b
            tn = np.cross(vi[F[tri, 1]] - vi[F[tri, 0]], vi[F[tri, 2]] - vi[F[tri, 0]]); tn /= np.linalg.norm(tn)
            if tn @ n < 0: tn = -tn
            oc = cast(vi, S1 + tn * 0.5, tn, local)
            S['cov'][i, j] = 0 if oc is None else 1
    return S

def pad_size(L):
    a = float(np.clip(0.19 * L, 2.75, 5.0)); b = float(np.clip(0.72 * a + 0.0, 2.6, 3.6)); return a, b

def evaluate(S, sx, sz, L):
    a, b = pad_size(L)
    X, Z = np.meshgrid(XS, ZS, indexing='ij')
    lap = np.full_like(S['h'], np.nan)
    hh = S['h']
    lap[1:-1, 1:-1] = np.maximum(np.abs(hh[2:, 1:-1] - 2 * hh[1:-1, 1:-1] + hh[:-2, 1:-1]), np.abs(hh[1:-1, 2:] - 2 * hh[1:-1, 1:-1] + hh[1:-1, :-2]))
    out = dict(bend=0.0, bendI=0.0, crease=0.0, cov=0.0, spike=0.0, strapcov=0.0)
    for xc in (sx - L / 2, sx + L / 2):
        m = ((X - xc) / a) ** 2 + ((Z - sz) / b) ** 2 <= 1.0
        mm = ((X - xc) / (a + 1.5)) ** 2 + ((Z - sz) / (b + 1.5)) ** 2 <= 1.0    # margin ring for creases / spikes
        if m.sum() < 6 or np.isnan(hh[mm]).any() or np.isnan(lap[mm]).any(): return None
        A = np.stack([np.ones(m.sum()), X[m], Z[m]], 1)
        for key, val in (('bend', hh[m]), ('bendI', hh[m] + S['dy'][m])):
            c, *_ = np.linalg.lstsq(A, val, rcond=None); out[key] = max(out[key], float(np.abs(val - A @ c).max()))
        out['crease'] = max(out['crease'], float(lap[mm].max()))
        out['cov'] = max(out['cov'], float(S['cov'][mm].mean()))
        out['spike'] = max(out['spike'], float(S['spk'][mm].max()))
    sm = (np.abs(Z - sz) <= 1.0) & (X > sx - L / 2 + a) & (X < sx + L / 2 - a)
    out['strapcov'] = float(S['cov'][sm].mean()) if sm.any() else 0.0
    return out

names = ['ArmL', 'ThighL', 'BackL', 'TailL']
result = {}
for name in names:
    S = surface_map(name)
    best = None
    orig = evaluate(S, 0, 0, 26)
    for L in (26, 24, 22, 20, 18, 16, 14, 12):
        for sx in np.arange(-16, 17, 1.0):
            for sz in np.arange(-5, 6, 1.0):
                e = evaluate(S, sx, sz, L)
                if e is None: continue
                ok = e['cov'] == 0 and e['strapcov'] == 0 and e['spike'] < 0.25 and e['crease'] < 0.6 and e['bend'] < 0.9 and e['bendI'] < 2.5
                if not ok: continue
                score = e['bend'] + 0.4 * e['bendI'] + 0.6 * e['crease'] + 0.04 * abs(sx) + 0.06 * abs(sz)
                if best is None or score < best[0]: best = (score, sx, sz, L, e)
        if best is not None: break                                  # largest size that fits wins
    print(f"{name}: original (26 cm at 0,0): " + ', '.join(f"{k} {vv:.2f}" for k, vv in orig.items()) if orig else f"{name}: original out of map")
    if best is None: print('   no clean placement found'); continue
    _, sx, sz, L, e = best
    a, b = pad_size(L)
    print(f"   -> L {L} cm (pads {2*a:.1f} x {2*b:.1f} cm), shift along {sx:+.0f}, across {sz:+.0f}: " + ', '.join(f"{k} {vv:.2f}" for k, vv in e.items()))
    result[name] = dict(sx=float(sx), sz=float(sz), L=float(L), a=a, b=b)
json.dump(result, open('/home/claude/work/handle_place.json', 'w'), indent=1)
