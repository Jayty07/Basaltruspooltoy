"""Drone gear design: mouth ring, breathing tubes (composite cubic Bezier, skinned straight to the control nodes) and the
twin-canister backpack. Model cm, x = model left (+), y up, z forward. Prints clearances, renders review views and writes
work/gear.json for the C# side."""
import sys, json, numpy as np, cv2
sys.path.insert(0, '/home/claude/tools'); import model, raster
from inflate import vertex_normals
NB = 25904
M = model.load('/home/claude/work/Basaultus_Pooltoy_v3.fbx'); v = M['verts'][:NB]; F = M['tris']; F = F[(F < NB).all(1)]
D = np.load('/home/claude/work/inflate_delta.npy')[:NB]; vi = v + D
spk = np.load('/home/claude/work/spike_seg.npz')['m'][:NB] > 0.5
VN = vertex_normals(v, F); VNi = vertex_normals(vi, F)
W = M['weights']; W = (W.toarray() if hasattr(W, 'toarray') else np.asarray(W))[:NB]; BN = M['bone_names']
def nearest(p, body=v): return np.argmin(np.linalg.norm(body - p, axis=1))
def dom_bone(p): return BN[int(np.argmax(W[nearest(p)]))]
def delta_at(p):
    d = np.linalg.norm(v - p, axis=1); k = np.argsort(d)[:8]; w = 1 / (d[k] + 0.5); return (D[k] * w[:, None]).sum(0) / w.sum()
def sdist(p, body, VNb):
    k = nearest(p, body); d = p - body[k]; return np.linalg.norm(d) * np.sign(d @ VNb[k] + 1e-9)

# ---------------------------------------------------------------- tanks: big twin tanks standing off the back on brackets,
# behind the spine spike tips (a twin set on a backplate), between the back handles
CAN_R, CAN_X, CAN_Y0, CAN_Y1, GAP = 9.5, 12.5, 166.0, 205.0, 0.8
BRACKET_X, BRACKET_YS, BRACKET_R = 14.5, (174.0, 197.0), 2.0
def tank(side, body):
    x = side * CAN_X; ax = np.array([0, 1.0, 0])
    m = (np.abs(body[:, 0] - x) < CAN_R + GAP) & (body[:, 1] > CAN_Y0 - 1) & (body[:, 1] < CAN_Y1 + 4) & (body[:, 2] < -10) & (body[:, 2] > -100)
    P = body[m]; dx = P[:, 0] - x
    zc = (P[:, 2] - np.sqrt(np.maximum((CAN_R + GAP) ** 2 - dx ** 2, 0))).min()
    return np.array([x, 0.5 * (CAN_Y0 + CAN_Y1), zc]), ax
cans = {}
for side in (1, -1):
    c0, ax = tank(side, v)
    bases = []
    for by in BRACKET_YS:
        m = (np.abs(v[:, 0] - side * BRACKET_X) < 3) & (np.abs(v[:, 1] - by) < 3) & (v[:, 2] < -10) & ~spk
        k = np.where(m)[0][np.argmin(v[m, 2])]; bases.append(v[k])
    dlt = np.mean([delta_at(q) for q in bases], 0); dlt[0] = 0.0          # stay apart: only move out, not inwards
    cans[side] = dict(c=c0, ax=ax, n=np.array([0, 0, -1.0]), ci=c0 + dlt, h0=-(CAN_Y1 - CAN_Y0) / 2, h1=(CAN_Y1 - CAN_Y0) / 2,
                      bases=np.array(bases), delta=dlt)
    print(f"tank {side:+d}: centre {np.round(c0,1)}, r {CAN_R}, length {CAN_Y1-CAN_Y0:.0f}, bracket bases {np.round(bases,1).tolist()}, inflation shift {np.round(dlt,1)}")

# ---------------------------------------------------------------- mouth ring frame (from mouth_ring.py)
MR = json.load(open('/home/claude/work/mouth_ring.json'))
mp, mn, mx = np.array(MR['pos']), np.array(MR['normal']), np.array(MR['across']); my = np.cross(mn, mx)
MRH = np.array(MR['h']); GS = np.arange(-7, 7.01, 1.0)
def mouth_h(x, y):
    i = np.clip((x + 7), 0, 13.999); j = np.clip((y + 7), 0, 13.999); i0, j0 = int(i), int(j); fi, fj = i - i0, j - j0
    return (MRH[i0, j0] * (1 - fi) * (1 - fj) + MRH[i0 + 1, j0] * fi * (1 - fj) + MRH[i0, j0 + 1] * (1 - fi) * fj + MRH[i0 + 1, j0 + 1] * fi * fj)
HOLE_R, RING_R, RING_T = 2.6, 4.0, 1.25          # hole radius, ring centre-line radius, ring tube radius (cm)

# ---------------------------------------------------------------- tube route (left side; right mirrors x)
TUBE_R = 2.6
def surf_point(x, z, y_from=260):
    o = np.array([x, y_from, z]); m = (np.abs(v[:, 0] - x) < 1.5) & (np.abs(v[:, 2] - z) < 1.5)
    return v[m][np.argmax(v[m, 1])]
cheek = v[nearest(np.array([10.5, 221.0, 37.0]))]
cheek_n = VN[nearest(cheek)]
P0 = cheek + cheek_n * (TUBE_R + 0.4)
sh = surf_point(50, -3); P1 = sh + np.array([0, 1, 0]) * (TUBE_R + 0.4)
def route(side, infl):
    s = np.array([side, 1, 1.0])
    c = cans[side]; cc = c['ci'] if infl else c['c']
    top = cc + c['ax'] * (c['h1'] + 2.2)
    p0 = P0 * s; p1 = P1 * s + (delta_at(P1) * s if infl else 0)
    pts = [p0, p0 + (cheek_n * s) * 5 + np.array([0, -7, 1]) * 1, p1 + np.array([-side * 4, -2, 12]), p1,
           p1 + np.array([side * 1, -2, -13]), top + c['ax'] * 13 + np.array([side * 8, 0, 0]), top]
    if infl:
        for k in (2, 4): pts[k] = pts[k] + delta_at(P1 * s) * 0  # shoulder nodes ride with P1 (already offset)
        pts[5] = pts[5]  # follows the canister (already offset through top)
    return np.array(pts), top
def bez(pts, n=40):
    out = []
    for sgi in range(0, len(pts) - 1, 3):
        a, b, c, d = pts[sgi:sgi + 4]
        for t in np.linspace(0, 1, n, endpoint=sgi + 4 == len(pts)):
            out.append((1 - t) ** 3 * a + 3 * t * (1 - t) ** 2 * b + 3 * t * t * (1 - t) * c + t ** 3 * d)
    return np.array(out)
for infl in (False, True):
    body, VNb = (vi, VNi) if infl else (v, VN)
    for side in (1,):
        pts, _ = route(side, infl); C = bez(pts)
        dd = np.array([sdist(p, body, VNb) for p in C]) - TUBE_R
        bad = np.where(dd < 0)[0]
        print(('inflated' if infl else 'rest'), 'tube clearance min %.2f  (%d of %d samples inside)' % (dd.min(), len(bad), len(C)),
              'worst at', np.round(C[np.argmin(dd)], 1), ' length %.0f cm' % np.linalg.norm(np.diff(C, axis=0), axis=1).sum())
print('bones: cheek', dom_bone(cheek), ' shoulder', dom_bone(sh), ' shoulder delta', np.round(delta_at(sh), 1))

# ---------------------------------------------------------------- meshes for review
def sweep(C, r, seg=16, ribs=True):
    Vv = []; T = []
    arc = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]
    prev = np.cross(C[1] - C[0], [0, 1, 0]); prev /= np.linalg.norm(prev)
    for i in range(len(C)):
        t = C[min(i + 1, len(C) - 1)] - C[max(i - 1, 0)]; t /= np.linalg.norm(t)
        sd = np.cross(t, np.cross(prev, t)); sd /= np.linalg.norm(sd); prev = sd; nm = np.cross(t, sd)
        for j in range(seg):
            rr = r * (1 + (0.07 * np.cos(2 * np.pi * arc[i] / 1.8) if ribs else 0))
            cuff = max(0.0, 1 - min(arc[i], arc[-1] - arc[i]) / 3.5)
            rr = max(rr, r * (1 + 0.28 * (cuff > 0)))
            a = 2 * np.pi * j / seg; Vv.append(C[i] + rr * (np.cos(a) * sd + np.sin(a) * nm))
    for i in range(len(C) - 1):
        for j in range(seg):
            a, b = i * seg + j, i * seg + (j + 1) % seg; T += [[a, a + seg, b + seg], [a, b + seg, b]]
    return np.array(Vv), np.array(T)
def cylinder(c, ax, r, h0, h1, seg=20):
    a = np.cross(ax, [1, 0, 0]); a /= np.linalg.norm(a); b = np.cross(ax, a)
    rings = [(h0, 0.0), (h0, r * 0.8), (h0 + 0.8, r), (h1 - 0.8, r), (h1, r * 0.8), (h1, 0.0)]
    Vv = []; T = []
    for h, rr in rings:
        for j in range(seg):
            t = 2 * np.pi * j / seg; Vv.append(c + ax * h + rr * (np.cos(t) * a + np.sin(t) * b))
    for i in range(len(rings) - 1):
        for j in range(seg):
            p, q = i * seg + j, i * seg + (j + 1) % seg; T += [[p, p + seg, q + seg], [p, q + seg, q]]
    return np.array(Vv), np.array(T)
def ring_mesh(seg=40, mseg=12):
    Vv = []; T = []
    for i in range(seg):
        th = 2 * np.pi * i / seg; ct, st = np.cos(th), np.sin(th)
        for j in range(mseg):
            ph = 2 * np.pi * j / mseg
            rr = RING_R + RING_T * np.cos(ph); x, y = rr * ct, rr * st
            base = mp + mx * x + my * y + mn * mouth_h(x, y)
            Vv.append(base + mn * (RING_T * np.sin(ph) + RING_T * 0.55))
    for i in range(seg):
        for j in range(mseg):
            a = i * mseg + j; b = ((i + 1) % seg) * mseg + j; c = ((i + 1) % seg) * mseg + (j + 1) % mseg; d = i * mseg + (j + 1) % mseg
            T += [[a, b, c], [a, c, d]]
    return np.array(Vv), np.array(T)
def hole_mesh(seg=32, depth=3.5):
    Vv = []; T = []
    for k, (r, dz) in enumerate([(HOLE_R + 0.6, 0.15), (HOLE_R, -0.6), (HOLE_R * 0.9, -depth), (0.0, -depth - 0.4)]):
        for i in range(seg):
            th = 2 * np.pi * i / seg; x, y = r * np.cos(th), r * np.sin(th)
            Vv.append(mp + mx * x + my * y + mn * (mouth_h(x, y) + dz))
    for k in range(3):
        for i in range(seg):
            a, b = k * seg + i, k * seg + (i + 1) % seg; T += [[a, a + seg, b + seg], [a, b + seg, b]]
    return np.array(Vv), np.array(T)

def scene(infl):
    body = vi if infl else v
    parts = [(body, F, (0.78, 0.76, 0.74))]
    Vr, Tr_ = ring_mesh(); parts.append((Vr, Tr_, (0.10, 0.10, 0.11)))
    Vh, Th = hole_mesh(); parts.append((Vh, Th, (0.02, 0.02, 0.02)))
    for side in (1, -1):
        c = cans[side]; cc = c['ci'] if infl else c['c']; sh = c['delta'] if infl else 0
        Vc, Tc = cylinder(cc, c['ax'], CAN_R, c['h0'], c['h1'], 28); parts.append((Vc, Tc, (0.12, 0.12, 0.13)))
        for hb in (c['h1'] - 7, c['h0'] + 5):
            Vb, Tb = cylinder(cc + c['ax'] * hb, c['ax'], CAN_R + 0.45, 0, 2.2, 28); parts.append((Vb, Tb, (0.94, 0.42, 0.06)))
        Vb, Tb = cylinder(cc + c['ax'] * c['h1'], c['ax'], 2.6, 0, 3.0); parts.append((Vb, Tb, (0.2, 0.2, 0.21)))
        for q in c['bases']:
            q = q + sh; tgt = np.array([q[0], q[1], cc[2]])
            d = tgt - q; L_ = np.linalg.norm(d)
            Vb, Tb = cylinder(q - d / L_ * 1.0, d / L_, BRACKET_R, 0, L_); parts.append((Vb, Tb, (0.2, 0.2, 0.21)))
        import os
        if os.path.exists('/home/claude/work/gear_route.npz'):
            R_ = np.load('/home/claude/work/gear_route.npz'); k_ = 'L' if side > 0 else 'R'
            C = R_[k_] + (R_[k_ + 'd'] if infl else 0)
        else:
            pts, top = route(side, infl); C = bez(pts)
        Vt, Tt = sweep(C, TUBE_R); parts.append((Vt, Tt, (0.15, 0.15, 0.16)))
        if os.path.exists('/home/claude/work/gear_route.npz') and (k_ + 'P') in R_:
            pp, pn = R_[k_ + 'P'], R_[k_ + 'N']
            Vp, Tp = cylinder(pp - pn * 1.6, pn / np.linalg.norm(pn), 4.4, 0, 2.0, 24); parts.append((Vp, Tp, (0.3, 0.3, 0.32)))
            Vp, Tp = cylinder(pp, pn / np.linalg.norm(pn), 3.8, 0, 2.7, 24); parts.append((Vp, Tp, (0.3, 0.3, 0.32)))
    # bridge across the spine over the canister tops
    a, b = (cans[1]['ci'] if infl else cans[1]['c']), (cans[-1]['ci'] if infl else cans[-1]['c'])
    for hh in (cans[1]['h1'] - 12, cans[1]['h0'] + 10):
        ta, tb = a + cans[1]['ax'] * hh, b + cans[-1]['ax'] * hh
        Vt, Tt = sweep(np.linspace(ta, tb, 12), 1.8, ribs=False); parts.append((Vt, Tt, (0.2, 0.2, 0.21)))
    ta, tb = a + cans[1]['ax'] * (cans[1]['h1'] + 1.5), b + cans[-1]['ax'] * (cans[-1]['h1'] + 1.5)
    mid = 0.5 * (ta + tb) + np.array([0, 4.0, 0])
    Vt, Tt = sweep(bez(np.array([ta, ta + (mid - ta) * 0.7, tb + (mid - tb) * 0.7, tb]), 20), 1.9, ribs=False); parts.append((Vt, Tt, (0.12, 0.12, 0.13)))
    verts = []; tris = []; cols = []; off = 0
    for Vv, T, col in parts:
        verts.append(Vv); tris.append(T + off); cols.append(np.tile(col, (len(T), 1))); off += len(Vv)
    return np.concatenate(verts), np.concatenate(tris), np.concatenate(cols)

def view(R, ctr, scale, infl=False, W_=520, H_=420):
    verts, tris, cols = scene(infl)
    tn = vertex_normals(verts, tris)[tris]
    img, _ = raster.render_view(verts, tris, W_, H_, R, scale, ctr, colors=cols, tri_n=tn)
    return (img[..., ::-1] * 255).astype(np.uint8)
def rot(yaw, pitch=0):
    cy, sy = np.cos(np.radians(yaw)), np.sin(np.radians(yaw)); cp, sp = np.cos(np.radians(pitch)), np.sin(np.radians(pitch))
    Ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]); Rx = np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]])
    return Rx @ Ry
if __name__ == '__main__' and 'render' in sys.argv:
    tiles = [(view(rot(-35, 12), np.array([5, 222, 32]), 11), 'mouth ring + ports'),
             (view(rot(-90, 5), np.array([0, 205, -5]), 4.2), 'left side'),
             (view(rot(-155, 20), np.array([0, 200, -30]), 4.2), 'back, rest'),
             (view(rot(-155, 20), np.array([0, 200, -38]), 4.2, True), 'back, fully inflated'),
             (view(rot(-70, 8), np.array([10, 221, 34]), 16), 'snout port close-up'),
             (view(rot(-45, 35), np.array([20, 212, -10]), 4.2), 'over the shoulder')]
    for im, lab in tiles: cv2.putText(im, lab, (8, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (40, 40, 40), 1, cv2.LINE_AA)
    rows = [np.concatenate([t[0] for t in tiles[i:i + 3]], 1) for i in (0, 3)]
    cv2.imwrite('/home/claude/work/gear_review.png', np.concatenate(rows, 0)); print('wrote review')
