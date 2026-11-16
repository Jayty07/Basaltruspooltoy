"""Port of the v2 handle builder (BasaultusPump.cs: ringed pads, smooth arch, per-handle sizes, drape + Inflated delta).
Measures how flush the pads sit on the vinyl they're welded to, strap clearance, and renders before/after close-ups."""
import sys, json, numpy as np, cv2
sys.path.insert(0, '/home/claude/tools')
import model, raster
from inflate import vertex_normals
NB = 25904
M = model.load('/home/claude/work/Basaultus_Pooltoy_v3.fbx')
v = M['verts'][:NB]; tris = M['tris']; F = tris[(tris < NB).all(1)]
vi = v + np.load('/home/claude/work/inflate_delta.npy')[:NB]
D = json.load(open('/home/claude/work/handle_surface.json'))
OLD = {h['name']: h for h in json.load(open('/home/claude/work/attach_points.json'))['handles']}
cen0 = (v[F[:, 0]] + v[F[:, 1]] + v[F[:, 2]]) / 3
GX0, GZ0, ST, NX, NZ = -20.0, -5.0, 2.5, 17, 5

class MB:
    def __init__(s): s.V, s.N, s.T = [], [], []
    def add(s, p, n): s.V.append(np.array(p, float)); s.N.append(np.array(n, float) / (np.linalg.norm(n) + 1e-12)); return len(s.V) - 1
    def tri(s, a, b, c):
        fn = np.cross(s.V[b] - s.V[a], s.V[c] - s.V[a])
        if fn @ (s.N[a] + s.N[b] + s.N[c]) < 0: b, c = c, b
        s.T.append((a, b, c))
    def cap(s, c, n, a, b, ra, rb, seg):
        ctr = s.add(c, n); r0 = len(s.V)
        for i in range(seg):
            g = 2 * np.pi * i / seg; s.add(c + a * np.cos(g) * ra + b * np.sin(g) * rb, n)
        for i in range(seg): s.tri(ctr, r0 + i, r0 + (i + 1) % seg)
    def sweep(s, P, side, nrm, prof, profN):
        m = len(prof); s0 = len(s.V)
        for i in range(len(P)):
            for j in range(m): s.add(P[i] + side[i] * prof[j][0] + nrm[i] * prof[j][1], side[i] * profN[j][0] + nrm[i] * profN[j][1])
        for i in range(len(P) - 1):
            for j in range(m):
                a = s0 + i * m + j; b = s0 + i * m + (j + 1) % m; s.tri(a, a + m, b + m); s.tri(a, b + m, b)
        for i in (0, len(P) - 1):
            tan = (P[0] - P[1]) if i == 0 else (P[i] - P[i - 1]); tan = tan / np.linalg.norm(tan)
            ctr = s.add(P[i], tan); r0 = len(s.V)
            for j in range(m): s.add(P[i] + side[i] * prof[j][0] + nrm[i] * prof[j][1], tan)
            for j in range(m): s.tri(ctr, r0 + j, r0 + (j + 1) % m)
    def prism(s, c0, ax, ra, rb, h, seg):   # old pads (v1), for the "before" render
        ax = np.array(ax, float); r = np.array([1.0, 0, 0]); a = np.cross(ax, r); a /= np.linalg.norm(a); b = np.cross(ax, a)
        c0 = np.array(c0, float); c1 = c0 + ax * h; s0 = len(s.V)
        for i in range(seg + 1):
            g = 2 * np.pi * i / seg; off = a * np.cos(g) * ra + b * np.sin(g) * rb; nn = a * np.cos(g) / ra + b * np.sin(g) / rb
            s.add(c0 + off, nn); s.add(c1 + off, nn)
        for i in range(seg):
            k = s0 + 2 * i; s.tri(k, k + 1, k + 3); s.tri(k, k + 3, k + 2)
        s.cap(c1, ax, a, b, ra, rb, seg); s.cap(c0, -ax, a, b, ra, rb, seg)
    def pad(s, c0, ha, hc, h, seg, rings):
        c0 = np.array(c0, float); c1 = c0 + np.array([0, h, 0.0]); s0 = len(s.V)
        for i in range(seg + 1):
            g = 2 * np.pi * i / seg; ca, sa = np.cos(g), np.sin(g)
            off = np.array([ca * ha, 0, sa * hc]); nn = np.array([ca / ha, 0, sa / hc])
            s.add(c0 + off, nn); s.add(c1 + off, nn)
        for i in range(seg):
            k = s0 + 2 * i; s.tri(k, k + 1, k + 3); s.tri(k, k + 3, k + 2)
        ctr = s.add(c1, [0, 1, 0]); prev = -1
        for r in range(1, rings + 1):
            f = r / rings; start = len(s.V)
            for i in range(seg):
                g = 2 * np.pi * i / seg; s.add(c1 + np.array([np.cos(g) * ha * f, 0, np.sin(g) * hc * f]), [0, 1, 0])
            for i in range(seg):
                j = (i + 1) % seg
                if r == 1: s.tri(ctr, start + i, start + j)
                else: s.tri(prev + i, start + i, start + j); s.tri(prev + i, start + j, prev + j)
            prev = start
        s.cap(c0, np.array([0, -1.0, 0]), np.array([1.0, 0, 0]), np.array([0, 0, 1.0]), ha, hc, seg)

def strap_geometry(mb, L, H, Wd, base):
    n = 26; Th = 1.2
    P = np.array([[(t - 0.5) * L, base + H * np.sin(np.pi * t) ** 0.75, 0] for t in np.linspace(0, 1, n)])
    side = np.tile([0, 0, 1.0], (n, 1)); nrm = np.zeros((n, 3))
    for i in range(n):
        tan = P[min(i + 1, n - 1)] - P[max(i - 1, 0)]; tan /= np.linalg.norm(tan); nrm[i] = [-tan[1], tan[0], 0]
    hw, hth, c = Wd / 2, Th / 2, Th * 0.35
    prof = [(hw, hth - c), (hw - c, hth), (-hw + c, hth), (-hw, hth - c), (-hw, -hth + c), (-hw + c, -hth), (hw - c, -hth), (hw, -hth + c)]
    profN = [(0.92, 0.38), (0.38, 0.92), (-0.38, 0.92), (-0.92, 0.38), (-0.92, -0.38), (-0.38, -0.92), (0.38, -0.92), (0.92, -0.38)]
    mb.sweep(P, side, nrm, prof, profN)

def grid(g, gx, gz, comp=None):
    g = np.asarray(g)
    fx = np.clip((gx - GX0) / ST, 0, NX - 1.001); fz = np.clip((gz - GZ0) / ST, 0, NZ - 1.001)
    i = fx.astype(int); j = fz.astype(int); u = fx - i; w = fz - j
    A = g if comp is None else g[..., comp]
    return (A[i, j] * (1 - u) + A[i + 1, j] * u) * (1 - w) + (A[i, j + 1] * (1 - u) + A[i + 1, j + 1] * u) * w

def smoothstep(t): t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)
def invlerp(a, b, x): return np.clip((x - a) / (b - a), 0, 1)

def frame_of(h):
    p = np.array(h['pos']); n = np.array(h['normal']); n /= np.linalg.norm(n); al = np.array(h['along'])
    z = np.cross(al, n); z /= np.linalg.norm(z); al = np.cross(n, z); return p, n, al, z

def build_new(name, inflated=False):
    h = D[name]; p, n, al, z = frame_of(h)
    L, H, Wd, a, b = h['L'], h['H'], h['W'], h['a'], h['b']; halfL = L / 2
    mb = MB(); strap_geometry(mb, L, H, Wd, 0.3); sv = len(mb.V)
    for sx in (-1, 1): mb.pad([sx * halfL, -0.2, 0], a, b, 0.7, 24, 4)
    V = np.array(mb.V); T = np.array(mb.T)
    gx, y, gz = V[:, 0], V[:, 1], V[:, 2]
    h0 = np.array(h['h0']); d = np.array(h['d'])
    surf = grid(h0, gx, gz); dl = np.stack([grid(d, gx, gz, k) for k in range(3)], 1)
    hA, hB = grid(h0, np.array([-halfL]), np.array([0.0]))[0], grid(h0, np.array([halfL]), np.array([0.0]))[0]
    dA, dC, dB = (np.array([grid(d, np.array([x]), np.array([0.0]), k)[0] for k in range(3)]) for x in (-halfL, 0.0, halfL))
    s_ = np.arange(len(V)) < sv
    t = invlerp(-halfL, halfL, gx); wpad = smoothstep(invlerp(halfL - 0.6 * a, halfL - 0.15 * a, np.abs(gx)))
    u = np.clip(gx / halfL, -1, 1)[:, None]
    dS = dC + (dB - dA) * (0.5 * u) + ((dA + dB) * 0.5 - dC) * (u * u)
    surf = np.where(s_, (hA + (hB - hA) * t) * (1 - wpad) + surf * wpad, surf)
    dl = np.where(s_[:, None], dS * (1 - wpad[:, None]) + dl * wpad[:, None], dl)
    dl[(~s_) & (y > 0.2), 1] += 0.7
    Wv = p + np.outer(gx, al) + np.outer(y + surf, n) + np.outer(gz, z)
    if inflated: Wv = Wv + np.outer(dl[:, 0], al) + np.outer(dl[:, 1], n) + np.outer(dl[:, 2], z)
    return Wv, T, sv, (p, n, al, z), V, dict(L=L, a=a, b=b, H=H, W=Wd)

def build_old(name):
    h = OLD[name]; p = np.array(h['pos']); n = np.array(h['normal']); n /= np.linalg.norm(n); al = np.array(h['along'])
    z = np.cross(al, n); z /= np.linalg.norm(z); al = np.cross(n, z)
    mb = MB(); strap_geometry(mb, 26.0, 8.5, 5.5, 0.4); sv = len(mb.V)
    for sx in (-1, 1): mb.prism([sx * 13.0, 0, 0], [0, 1, 0], 3.6, 5.0, 0.8, 20)
    V = np.array(mb.V); T = np.array(mb.T)
    Wv = (p - 0.4 * n) + np.outer(V[:, 0], al) + np.outer(V[:, 1], n) + np.outer(V[:, 2], z)
    return Wv, T, sv, (p, n, al, z), V

def heights(verts, tri_patch, pts, n):
    p0, p1, p2 = verts[tri_patch[:, 0]], verts[tri_patch[:, 1]], verts[tri_patch[:, 2]]
    e1, e2 = p1 - p0, p2 - p0; h = np.cross(n, e2); a = (e1 * h).sum(1); ok = np.abs(a) > 1e-9
    f = np.where(ok, 1 / np.where(ok, a, 1), 0)
    out = np.full(len(pts), np.nan)
    for k, o in enumerate(pts):
        s_ = o - p0; u = f * (s_ * h).sum(1); q = np.cross(s_, e1); w = f * (q @ n); t = f * (e2 * q).sum(1)
        hit = ok & (u >= 0) & (w >= 0) & (u + w <= 1)
        if hit.any(): tt = t[hit]; out[k] = -tt[np.argmin(np.abs(tt))]
    return out

if __name__ == '__main__' and 'render' not in sys.argv:
    print("height above the vinyl the handle is welded to (cm).  pad TOP: design +0.5   pad BOTTOM: design -0.2 (must stay < 0)")
    print(f"{'':7} | {'REST  top':>14} {'bottom':>13} {'strap clear':>11} | {'INFLATED top':>14} {'bottom':>13} {'strap clear':>11}")
    for name in D:
        cells = []
        for inf in (False, True):
            Wv, T, sv, (p, n, al, z), Vloc, sz = build_new(name, inf)
            body = vi if inf else v
            patch = F[np.linalg.norm(cen0 - p, axis=1) < sz['L'] / 2 + sz['a'] + 8]
            tri_pad = T[(T >= sv).all(1)]
            bc = np.array([[1/3, 1/3, 1/3], [.6, .2, .2], [.2, .6, .2], [.2, .2, .6], [.45, .45, .1], [.1, .45, .45], [.45, .1, .45]])
            pts = np.concatenate([Wv[sv:], np.einsum('tkc,bk->tbc', Wv[tri_pad], bc).reshape(-1, 3)])
            ly = np.concatenate([Vloc[sv:, 1], np.einsum('tk,bk->tb', Vloc[tri_pad, 1], bc).reshape(-1)])
            hg = heights(body, patch, pts, n)
            top = hg[np.isclose(ly, ly.max(), atol=1e-6)]; bot = hg[np.isclose(ly, ly.min(), atol=1e-6)]
            mid = np.where((np.arange(len(Wv)) < sv) & (np.abs(Vloc[:, 0]) < sz['L'] / 2 - sz['a']))[0]
            sc = heights(body, patch, Wv[mid], n)
            cells.append(f"{np.nanmin(top):6.2f}..{np.nanmax(top):5.2f} {np.nanmin(bot):6.2f}..{np.nanmax(bot):5.2f} {np.nanmin(sc):11.2f}")
        print(f"{name:7} | " + ' | '.join(cells))
