"""Surface under each vinyl handle (v2). Starts from the original attach points (work/attach_points.json), moves each
handle to the clean spot found by handle_place.py, re-fits its frame there, and samples in the handle's tangent frame:
  h0 = surface height (rest), d = where that bit of vinyl goes at full inflation (along, out, across),
plus the body's bone weights under each weld pad, per-handle sizes and an arch height that keeps the strap clear of the
vinyl at rest and fully inflated. Writes work/handle_surface.json and Assets/.../Editor/BasaultusHandleData.cs."""
import sys, json, numpy as np
sys.path.insert(0, '/home/claude/tools')
import model
NB = 25904
M = model.load('/home/claude/work/Basaultus_Pooltoy_v3.fbx')
v = M['verts'][:NB]; tris = M['tris']; names = M['bone_names']
W = M['weights']; W = (W.toarray() if hasattr(W, 'toarray') else np.asarray(W))[:NB]
F = tris[(tris < NB).all(1)]
vi = v + np.load('/home/claude/work/inflate_delta.npy')[:NB]
cen = (v[F[:, 0]] + v[F[:, 1]] + v[F[:, 2]]) / 3
fn = np.cross(v[F[:, 1]] - v[F[:, 0]], v[F[:, 2]] - v[F[:, 0]])
A = {h['name']: h for h in json.load(open('/home/claude/work/attach_points.json'))['handles']}
P = json.load(open('/home/claude/work/handle_place.json'))
XS = np.arange(-20.0, 20.01, 2.5); ZS = np.arange(-5.0, 5.01, 2.5)

def cast(verts, o, d, cand):
    p0, p1, p2 = verts[F[cand, 0]], verts[F[cand, 1]], verts[F[cand, 2]]
    e1, e2 = p1 - p0, p2 - p0; h = np.cross(d, e2); a = (e1 * h).sum(1); ok = np.abs(a) > 1e-9
    f = np.where(ok, 1 / np.where(ok, a, 1), 0); s = o - p0
    u = f * (s * h).sum(1); q = np.cross(s, e1); w = f * (q @ d); t = f * (e2 * q).sum(1)
    hit = ok & (u >= 0) & (w >= 0) & (u + w <= 1) & (t > 1e-4)
    if not hit.any(): return None
    k = np.argmin(np.where(hit, t, np.inf)); return t[k], cand[k], np.array([1 - u[k] - w[k], u[k], w[k]])

def ortho(n, al):
    n = n / np.linalg.norm(n); al = al - n * (al @ n); al /= np.linalg.norm(al); z = np.cross(al, n); z /= np.linalg.norm(z)
    return n, al, z

def smooth_normal(p, n_hint, r=5.0):
    m = np.linalg.norm(cen - p, axis=1) < r
    nn = fn[m].sum(0); nn /= np.linalg.norm(nn)
    return nn if nn @ n_hint > 0 else -nn

def snap(p_guess, n):
    cand = np.where(np.linalg.norm(cen - p_guess, axis=1) < 60)[0]
    r = cast(v, p_guess + n * 30, -n, cand)
    return p_guess + n * (30 - r[0]) - n * 0 if r is None else p_guess + n * 30 - n * r[0]

def bone_weights_at(p, n, cand, top=3):
    r = cast(v, p + n * 25, -n, cand)
    wts = (W[F[r[1]]] * r[2][:, None]).sum(0)
    k = np.argsort(-wts)[:top]; tw = wts[k] / wts[k].sum()
    return [names[i] for i in k], [round(float(a), 3) for a in tw]

def sample(name, p, n, al, z, size):
    cand = np.where(np.linalg.norm(cen - p, axis=1) < 60)[0]
    H0 = np.zeros((len(XS), len(ZS))); D = np.zeros((len(XS), len(ZS), 3))
    for i, x in enumerate(XS):
        for j, zz in enumerate(ZS):
            r = cast(v, p + al * x + z * zz + n * 25, -n, cand)
            if r is None: H0[i, j] = np.nan; continue
            H0[i, j] = 25 - r[0]
            tri = F[r[1]]; b = r[2]
            dm = (vi[tri] * b[:, None]).sum(0) - (v[tri] * b[:, None]).sum(0)
            D[i, j] = [dm @ al, dm @ n, dm @ z]
    if np.isnan(H0).any():
        m = np.isnan(H0); H0[m] = np.nanmean(H0)
    L, a, b = size['L'], size['a'], size['b']
    padA = bone_weights_at(p - al * (L / 2), n, cand); padB = bone_weights_at(p + al * (L / 2), n, cand)
    # skin weights of the vinyl under every grid point; keep the 4 bones that matter most over the handle footprint
    Wg = np.zeros((len(XS), len(ZS), W.shape[1]))
    for i, x in enumerate(XS):
        for j, zz in enumerate(ZS):
            r = cast(v, p + al * x + z * zz + n * 25, -n, cand)
            if r is not None: Wg[i, j] = (W[F[r[1]]] * r[2][:, None]).sum(0)
    foot = np.abs(XS)[:, None] <= L / 2 + a + 2.5
    total = (Wg * foot[..., None]).sum((0, 1))
    keep = [int(k) for k in np.argsort(-total)[:4] if total[k] > 1e-3 * total.max()]
    Wk = Wg[..., keep]; Wk = Wk / np.maximum(Wk.sum(-1, keepdims=True), 1e-9)
    skin = dict(bones=[names[k] for k in keep], w=np.round(Wk, 3))
    rc = cast(v, p + n * 25, -n, cand)
    centre = names[int(np.argmax((W[F[rc[1]]] * rc[2][:, None]).sum(0)))]
    return H0, D, padA, padB, centre, skin

def grid(g, gx, gz):
    fx = np.clip((gx - XS[0]) / 2.5, 0, len(XS) - 1.001); fz = np.clip((gz - ZS[0]) / 2.5, 0, len(ZS) - 1.001)
    i = int(fx); j = int(fz); u = fx - i; w = fz - j
    return (g[i, j] * (1 - u) + g[i + 1, j] * u) * (1 - w) + (g[i, j + 1] * (1 - u) + g[i + 1, j + 1] * u) * w

def arch_height(H0g, D, L, a, Wd):
    """smallest arch (>= the design height) whose strap underside clears the vinyl between the pads, rest and inflated"""
    Hd = 0.25 * L + 2.0
    hA, hB = grid(H0g, -L / 2, 0), grid(H0g, L / 2, 0)
    dA, dC, dB = (np.array([grid(D[..., k], x, 0) for k in range(3)]) for x in (-L / 2, 0.0, L / 2))
    need = Hd
    for x in np.linspace(-(L / 2 - a), L / 2 - a, 25):
        t = (x + L / 2) / L; shape = np.sin(np.pi * t) ** 0.75
        base = hA + (hB - hA) * t
        u = x / (L / 2); dS = dC + (dB - dA) / 2 * u + ((dA + dB) / 2 - dC) * u * u
        zs = np.linspace(-Wd / 2, Wd / 2, 5)
        s_rest = max(grid(H0g, x, zz) for zz in zs)
        s_infl = max(grid(H0g, x, zz) + grid(D[..., 1], x, zz) for zz in zs)
        # clearance of the strap underside (base + 0.3 + H*shape - 0.6) over the vinyl, scaled with the arch shape:
        # rest keeps >= 60 % of the clearance it would have over flat vinyl, inflated >= 25 % (and never < 4-5 mm)
        c_rest = max(0.6 * (Hd * shape - 0.3), 0.5); c_infl = max(0.25 * Hd * shape, 0.4)
        need = max(need, (s_rest + c_rest - base - 0.3 + 0.6) / shape)
        need = max(need, (s_infl + c_infl - base - dS[1] - 0.3 + 0.6) / shape)
    return float(min(need, 1.8 * Hd))

out = {}
mirror = lambda a: np.array([-a[0], a[1], a[2]])
for nameL, nameR in (('ArmL', 'ArmR'), ('ThighL', 'ThighR'), ('BackL', 'BackR'), ('TailL', 'TailR')):
    h = A[nameL]; pl = P[nameL]
    n0, al0, z0 = ortho(np.array(h['normal']), np.array(h['along']))
    p0 = np.array(h['pos'])
    pL = snap(p0 + al0 * pl['sx'] + z0 * pl['sz'], n0)
    nL = smooth_normal(pL, n0); nL, alL, zL = ortho(nL, al0)
    size = dict(L=pl['L'], a=pl['a'], b=pl['b'])
    size['W'] = round(min(5.5, 2 * pl['b'] * 0.76), 2)
    for nm, p, n, al in ((nameL, pL, nL, alL), (nameR, None, None, None)):
        if nm == nameR:
            p = snap(mirror(pL), mirror(nL)); n = smooth_normal(p, mirror(nL)); n, al, _ = ortho(n, mirror(alL))
        n, al, z = ortho(n, al)
        H0g, D, padA, padB, centre, skin = sample(nm, p, n, al, z, size)
        Ha = arch_height(H0g, D, size['L'], size['a'], size['W'])
        out[nm] = dict(pos=[round(float(c), 2) for c in p], normal=[round(float(c), 4) for c in n], along=[round(float(c), 4) for c in al],
                       h0=np.round(H0g, 2).tolist(), d=np.round(D, 2).tolist(), pads=[padA, padB], bone=centre,
                       skin_bones=skin['bones'], skin_w=skin['w'].tolist(),
                       L=size['L'], a=round(size['a'], 2), b=round(size['b'], 2), W=size['W'], H=round(Ha, 2))
        print(f"{nm:7}: L {size['L']:4.1f}  pads {2*size['a']:4.1f} x {2*size['b']:3.1f}  strap {size['W']:3.1f}  arch {Ha:4.1f} cm | "
              f"skin {'/'.join(skin['bones'])}, pivot on {centre} | pos {np.round(p, 1)}")
json.dump(out, open('/home/claude/work/handle_surface.json', 'w'))

# ---- C# data
def f(x): s = f"{x:.2f}f"; return '0f' if s in ('0.00f', '-0.00f') else s
def arr(vals): return 'new float[] { ' + ', '.join(f(c) for c in vals) + ' }'
def vec(c, k=2): return f"new Vector3({c[0]:.{k}f}f, {c[1]:.{k}f}f, {c[2]:.{k}f}f)"
lines = []
for nm in ['ArmL', 'ArmR', 'ThighL', 'ThighR', 'BackL', 'BackR', 'TailL', 'TailR']:
    h = out[nm]
    h0 = [c for row in h['h0'] for c in row]; dd = [c for row in h['d'] for cell in row for c in cell]
    nbk = len(h['skin_bones']); ww = [c for row in h['skin_w'] for cell in row for c in cell]
    lines.append(f'''            new HandleSurface("{nm}", "{h['bone']}", {vec(h['pos'])}, {vec(h['normal'], 4)}, {vec(h['along'], 4)},
                {h['L']:.2f}f, {h['a']:.2f}f, {h['b']:.2f}f, {h['W']:.2f}f, {h['H']:.2f}f,
                new[] {{ {", ".join('"' + x + '"' for x in h['skin_bones'])} }},
                new float[] {{ {", ".join(('0f' if w == 0 else ('1f' if w == 1 else f"{w:.3f}f")) for w in ww)} }},
                {arr(h0)},
                {arr(dd)}),''')
src = '''// Basaultus Pooltoy - measured surface under each vinyl handle (generated by tools/handle_surface.py; don't edit by hand).
// Model space, cm. Each handle sits on a clean spot found by tools/handle_place.py (no creases, spikes or inflation folds).
// Grids are sampled in the handle's tangent frame: x (along) = -20..20 step 2.5 (17), z (across) = -5..5 step 2.5 (5).
// h0 = surface height above the tangent plane at rest; d = where that bit of vinyl moves at full inflation
// (x along, y out of the surface, z across). skin = the body's bone weights under each grid point (bones x grid).
// Sizes (cm): length = pad centre to pad centre, pad half-length / half-width, strap width, arch height.
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        class HandleSurface
        {
            public string name, bone; public Vector3 pos, normal, along;
            public float length, padHalfLength, padHalfWidth, strapWidth, archHeight;
            public string[] skinBones; public float[] skinWeights, h0, d;
            public HandleSurface(string name, string bone, Vector3 pos, Vector3 normal, Vector3 along,
                                 float length, float padHalfLength, float padHalfWidth, float strapWidth, float archHeight,
                                 string[] skinBones, float[] skinWeights, float[] h0, float[] d)
            {
                this.name = name; this.bone = bone; this.pos = pos; this.normal = normal; this.along = along;
                this.length = length; this.padHalfLength = padHalfLength; this.padHalfWidth = padHalfWidth;
                this.strapWidth = strapWidth; this.archHeight = archHeight;
                this.skinBones = skinBones; this.skinWeights = skinWeights; this.h0 = h0; this.d = d;
            }
        }
        const int HandleGridX = 17, HandleGridZ = 5;
        const float HandleGridX0 = -20f, HandleGridZ0 = -5f, HandleGridStep = 2.5f;

        static readonly HandleSurface[] HandleSurfaces =
        {
''' + '\n'.join(lines) + '''
        };
    }
}
'''
open('/home/claude/pkg/Assets/Basaultus/Editor/BasaultusHandleData.cs', 'w').write(src)
print('C# data:', len(src) // 1024, 'KB')
