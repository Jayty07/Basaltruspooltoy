"""Inflated horns + spikes and muscle jiggle: measured on the model, written to Editor/BasaultusJiggleData.cs (model cm).
Muscles: an anchor inside the limb, the surface point it bulges towards (ray from the anchor), and a falloff radius.
Horns/spikes: base on the surface, a curved centre line and a radius profile. `render` makes a review sheet."""
import sys, numpy as np, cv2
sys.argv_saved = list(sys.argv); sys.argv = ['x']
exec(open('/home/claude/tools/gear.py').read().split("if __name__ == '__main__'")[0])
sys.argv = sys.argv_saved
BP = M['bone_pos']

def ray(o, d):
    d = np.asarray(d, float); d /= np.linalg.norm(d); o = np.asarray(o, float)
    p0, p1, p2 = v[F[:, 0]], v[F[:, 1]], v[F[:, 2]]; e1, e2 = p1 - p0, p2 - p0; h = np.cross(d, e2); a = (e1 * h).sum(1); ok = np.abs(a) > 1e-9
    f = np.where(ok, 1 / np.where(ok, a, 1), 0); s_ = o - p0; u = f * (s_ * h).sum(1); q = np.cross(s_, e1); w = f * (q @ d); t = f * (e2 * q).sum(1)
    hit = ok & (u >= 0) & (w >= 0) & (u + w <= 1) & (t > 0); ts = np.where(hit, t, np.inf); k = np.argmin(ts)
    if not np.isfinite(ts[k]): return None
    n = np.cross(e1[k], e2[k]); n /= np.linalg.norm(n)
    if n @ d < 0: n = -n
    return o + d * ts[k], n

def along(a, b, t): return np.array(BP[a]) * (1 - t) + np.array(BP[b]) * t

# (name, parent bone (left side), anchor, direction, falloff x depth, share)
MUSCLES_L = [
    ('Deltoid', 'upper_arm.L', lambda: along('upper_arm.L', 'forearm.L', 0.12), (0.25, 0.95, -0.1), 0.95, 0.7),
    ('Biceps', 'upper_arm.L', lambda: along('upper_arm.L', 'forearm.L', 0.55), (0, 0.25, 1), 0.85, 0.75),
    ('Triceps', 'upper_arm.L', lambda: along('upper_arm.L', 'forearm.L', 0.5), (0, 0.1, -1), 0.85, 0.75),
    ('Forearm', 'forearm.L', lambda: along('forearm.L', 'hand.L', 0.35), (0, 1, 0.15), 0.9, 0.6),
    ('Quad', 'thigh.L', lambda: along('thigh.L', 'shin.L', 0.45), (0.1, 0, 1), 0.9, 0.7),
    ('Calf', 'shin.L', lambda: along('shin.L', 'foot.L', 0.3), (0, 0.1, -1), 0.85, 0.7),
    ('Lat', 'shoulder.L', lambda: np.array([26.0, 186.0, -6.0]), (0.55, 0, -0.85), 0.8, 0.6),
    ('Trap', 'shoulder.L', lambda: np.array([14.0, 200.0, -4.0]), (0.25, 0.75, -0.6), 0.9, 0.55),
]
MUSCLES_C = []   # abs ride the pec bones (already jiggling), glutes are the tail root (tail PhysBones)

def mirror_bone(b):
    if b.endswith('.L') and b.split('.')[0] in ('upper_arm', 'forearm', 'hand', 'shoulder'): return b + '.001'
    if b.endswith('.L'): return b[:-2] + '.R'
    return b

def muscles():
    out = []
    for nm, bone, anc, d, fr, share in MUSCLES_L:
        for side in (1, -1):
            a = anc().copy(); dd = np.array(d, float)
            b = bone
            if side < 0:
                a[0] = -a[0]; dd[0] = -dd[0]; b = mirror_bone(bone)
                if bone.endswith('.L') and b == bone: b = bone
                # anchors from bone positions: use the mirrored bones directly
                if 'arm' in bone or bone in ('thigh.L', 'shin.L'):
                    pass
            r = ray(a, dd)
            if r is None: print('no hit', nm, side); continue
            S, n = r; depth = np.linalg.norm(S - a)
            piv = S + (a - S) * 0.45                                    # pivot just under the muscle, not deep in the limb
            out.append(dict(name=nm + ('L' if side > 0 else 'R'), bone=b, anchor=piv, surf=S, normal=n, radius=min(depth * 0.62, 19.0), share=share))
    for nm, bone, anc, d, fr, share in MUSCLES_C:
        a = anc(); S, n = ray(a, d); depth = np.linalg.norm(S - a)
        out.append(dict(name=nm, bone=bone, anchor=a, surf=S, normal=n, radius=depth * fr, share=share))
    return out

# ---------------------------------------------------------------- horns and spikes: base, centre line, radius profile
def bez(P, n):
    P = np.array(P, float); t = np.linspace(0, 1, n)[:, None]
    return (1 - t) ** 3 * P[0] + 3 * t * (1 - t) ** 2 * P[1] + 3 * t * t * (1 - t) * P[2] + t ** 3 * P[3]

def inflate_profile(C, r0, rtip, ribs, rib_amp=0.07, power=0.8):
    """Taper from r0 to a blunt rtip with inflated seam ribs, then a round domed cap past the end (pooltoy tip)."""
    C = np.asarray(C, float); seg = np.linalg.norm(np.diff(C, axis=0), axis=1); s = np.concatenate([[0], np.cumsum(seg)]); t = s / s[-1]
    r = rtip + (r0 - rtip) * (1 - t) ** power
    fr = (t * ribs) % 1.0
    r *= 1 - rib_amp * np.exp(-((np.minimum(fr, 1 - fr)) / 0.07) ** 2) * (t > 0.06) * (t < 0.9)   # pinched seams between puffy segments
    r[0] *= 1.08                                                       # welded flare at the base
    tg = C[-1] - C[-2]; tg /= np.linalg.norm(tg); rt = r[-1]
    cap = [C[-1] + tg * rt * np.sin(a) for a in np.linspace(0, np.pi / 2, 7)[1:]]
    capr = [rt * np.cos(a) for a in np.linspace(0, np.pi / 2, 7)[1:]]
    C = np.vstack([C, cap]); r = np.concatenate([r, capr]); r[-1] = 0.0
    return C, r

def sink_base(C, r, n, depth):
    """Carry the tube on into the body along the surface normal and close it there, so its open edge sits out of sight
    inside the mesh (also while the body inflates around it). Returns the path, radii and the index of the surface base."""
    ext = [C[0] - n * depth * f for f in (1.0, 0.66, 0.33)]
    tipin = C[0] - n * (depth + 1.5)
    er = [r[0] * 0.86, r[0] * 0.92, r[0] * 0.97]
    C = np.vstack([[tipin], ext, C]); r = np.concatenate([[0.0], er, r])
    return C, r, 4

def horn(side):
    base, n = ray((0, 232, 16), (0.6 * side, 0.75, 0.0))
    base = base - n * 2.5                          # sunk a little into the head
    out = np.array([side, 0, 0.0])
    # dragon sweep: up off the skull, back along the head, dipping, then the tip hooks up and out
    # one clean dragon sweep: up off the skull, back past the head, tip flicking up and out
    P = [base, base + n * 20 + np.array([0, 2, -6.0]), base + out * 30 + np.array([0, 16, -52.0]), base + out * 40 + np.array([0, 34, -74.0])]
    C = bez(P, 34)
    C, r = inflate_profile(C, 13.0, 4.2, ribs=5, rib_amp=0.1, power=1.25)
    return sink_base(C, r, n, 14.0) + ('spine.017',)

def spike(kind, side):
    if kind == 'Elbow':
        e = np.array(BP['forearm.L' if side > 0 else 'forearm.L.001'])
        base, n = ray(e, (0, 0, -1)); bone = 'forearm.L' if side > 0 else 'forearm.L.001'
        tip_dir = np.array([-0.2 * side, 0.08, -1.0])
        hook = np.array([-side * 1.0, 0.05, 0.0])        # tip curls back toward the upper arm (inward), like a dragon's elbow claw
    else:
        k = np.array(BP['shin.L' if side > 0 else 'shin.R'])
        base, n = ray(k, (0, 0, 1)); bone = 'shin.L' if side > 0 else 'shin.R'
        tip_dir = np.array([0.15 * side, 0.35, 1.0]); hook = np.array([0, 1.0, 0.0])   # tip curls upward
    tip_dir /= np.linalg.norm(tip_dir)
    base = base - n * 2.5
    L = 30.0 if kind == 'Elbow' else 32.0
    P = [base, base + n * 11, base + tip_dir * L * 0.55 + n * 4, base + tip_dir * L * 0.85 + hook * L * 0.35]
    C = bez(P, 18)
    C, r = inflate_profile(C, 10.0, 3.8, ribs=3, rib_amp=0.1, power=1.15)
    return sink_base(C, r, n, 10.0) + (bone,)

PIECES = [('HornL',) + horn(1), ('HornR',) + horn(-1), ('ElbowL',) + spike('Elbow', 1), ('ElbowR',) + spike('Elbow', -1),
          ('KneeL',) + spike('Knee', 1), ('KneeR',) + spike('Knee', -1)]
BASE_INDEX = {p[0]: p[3] for p in PIECES}
PIECES = [(p[0], p[1], p[2], p[4]) for p in PIECES]

# ---------------------------------------------------------------- how each spike moves when fully inflated
# The muscles swell far more than the skin right at the spike bases, so a spike that just slid with its base would be
# swallowed. Inflated, each spike moves to where the inflated surface is along its base normal, and the knee spikes also
# swing outward (toward the normal), push out and grow so the bulging thigh and calf don't close over them; all spikes
# grow a little as they inflate. Checked: visible part outside, buried
# part still inside the inflated body.
KNEE_SWING = 50.0
def _rotm(axis, ang):
    axis = axis / np.linalg.norm(axis); K = np.array([[0, -axis[2], axis[1]], [axis[2], 0, -axis[0]], [-axis[1], axis[0], 0]])
    return np.eye(3) + np.sin(ang) * K + (1 - np.cos(ang)) * K @ K
def _first_hit(VV, o, d):
    p0, p1, p2 = VV[F[:, 0]], VV[F[:, 1]], VV[F[:, 2]]; e1, e2 = p1 - p0, p2 - p0
    h = np.cross(d, e2); a = (e1 * h).sum(1); ok = np.abs(a) > 1e-9
    f = np.where(ok, 1 / np.where(ok, a, 1), 0); s_ = o - p0; u = f * (s_ * h).sum(1); q = np.cross(s_, e1); w = f * (q @ d); t = f * (e2 * q).sum(1)
    hit = ok & (u >= 0) & (w >= 0) & (u + w <= 1) & (t > 1e-4); ts = np.where(hit, t, np.inf); return ts.min()
INFLATE = {}                                       # name -> (base point, 3x3 rotation, translation), model cm
for _nm, _C, _r, _b in PIECES:
    _b0 = BASE_INDEX[_nm]; _base = _C[_b0]
    if _nm.startswith('Horn'): INFLATE[_nm] = (_base, np.eye(3), np.zeros(3)); continue
    _n = _C[_b0] - _C[1]; _n /= np.linalg.norm(_n)
    _o = _base - _n * 25; _dl = _o + _n * _first_hit(vi, _o, _n) - _base
    if _nm.startswith('Knee'):     # the knee sits in a deep crease between the swollen thigh and calf: swing out, push out, grow
        _R = _rotm(np.cross(_C[-1] - _base, _n), np.radians(KNEE_SWING)) * 1.4; _dl = _dl + _n * 6.0
    else:
        _R = np.eye(3) * 1.25       # spikes inflate a little too
    INFLATE[_nm] = (_base, _R, _dl)
def inflated_points(nm, P):
    b_, R_, d_ = INFLATE[nm]; return (np.asarray(P) - b_) @ R_.T + b_ + d_

def tube(C, r, seg=20):
    Vv = []; T = []
    prev = np.cross(C[1] - C[0], [0, 1, 0.3]); prev /= np.linalg.norm(prev)
    for i in range(len(C)):
        tg = C[min(i + 1, len(C) - 1)] - C[max(i - 1, 0)]; tg /= np.linalg.norm(tg)
        sd = np.cross(tg, np.cross(prev, tg)); sd /= np.linalg.norm(sd); prev = sd; nm = np.cross(tg, sd)
        for j in range(seg):
            a = 2 * np.pi * j / seg; Vv.append(C[i] + r[i] * (np.cos(a) * sd + np.sin(a) * nm))
    for i in range(len(C) - 1):
        for j in range(seg):
            a0, b0 = i * seg + j, i * seg + (j + 1) % seg; T += [[a0, b0 + seg, a0 + seg], [a0, b0, b0 + seg]]
    return np.array(Vv), np.array(T)

if __name__ == '__main__':
    MU = muscles()
    for m in MU:
        print(f"{m['name']:11s} bone {m['bone']:16s} anchor {np.round(m['anchor'],0)} surface {np.round(m['surf'],0)} radius {m['radius']:.1f} share {m['share']}")
    for nm, C, r, bone in PIECES:
        print(f"{nm}: base {np.round(C[BASE_INDEX[nm]],1)} tip {np.round(C[-1],1)} bone {bone} delta at base {np.round(delta_at(C[BASE_INDEX[nm]]),1)}")
    def v3(p): return f"new Vector3({p[0]:.2f}f, {p[1]:.2f}f, {p[2]:.2f}f)"
    L = ["// Generated by tools/jiggle_data.py - muscle jiggle and inflated horns / spikes (model cm).",
         "using UnityEngine;\n\nnamespace Basaultus.Pooltoy\n{\n    public static partial class BasaultusBuilder\n    {",
         "        struct JiggleMuscle { public string name, bone; public Vector3 anchor, surface; public float radius, share; }",
         "        static readonly JiggleMuscle[] JiggleMuscles =\n        {"]
    for m in MU:
        L.append(f'            new JiggleMuscle {{ name = "{m["name"]}", bone = "{m["bone"]}", anchor = {v3(m["anchor"])}, surface = {v3(m["surf"])}, radius = {m["radius"]:.2f}f, share = {m["share"]:.2f}f }},')
    L.append("        };")
    L.append("        // inflated (blend shape): p' = inflBase + (dot(inflRx, p - inflBase), dot(inflRy, ..), dot(inflRz, ..)) + inflMove")
    L.append("        struct InflatedPiece { public string name, bone; public Vector3[] path; public float[] radius; public Vector3 delta; public bool horn; public int baseIndex;")
    L.append("                               public Vector3 inflBase, inflRx, inflRy, inflRz, inflMove; }")
    L.append("        static readonly InflatedPiece[] InflatedPieces =\n        {")
    for nm, C, r, bone in PIECES:
        ib, iR, idl = INFLATE[nm]
        L.append(f'            new InflatedPiece {{ name = "{nm}", bone = "{bone}", horn = {"true" if nm.startswith("Horn") else "false"}, baseIndex = {BASE_INDEX[nm]}, delta = {v3(delta_at(C[BASE_INDEX[nm]]) if not nm.startswith("Horn") else np.zeros(3))},')
        def v4(q): return f"new Vector3({q[0]:.5f}f, {q[1]:.5f}f, {q[2]:.5f}f)"
        L.append(f'                inflBase = {v3(ib)}, inflRx = {v4(iR[0])}, inflRy = {v4(iR[1])}, inflRz = {v4(iR[2])}, inflMove = {v3(idl)},')
        L.append("                path = new[] { " + ", ".join(v3(p) for p in C) + " },")
        L.append("                radius = new float[] { " + ", ".join(f"{x:.2f}f" for x in r) + " } },")
    L.append("        };\n    }\n}")
    open('/home/claude/pkg/Assets/Basaultus/Editor/BasaultusJiggleData.cs', 'w').write("\n".join(L) + "\n")
    print('wrote BasaultusJiggleData.cs')
    if 'render' in sys.argv:
        # jiggle share heat map on the body (share x falloff, only where the vertex is weighted to the muscle's bone)
        heat = np.zeros(len(v))
        for m in MU:
            bi = BN.index(m['bone']) if m['bone'] in BN else None
            if bi is None: continue
            d = np.linalg.norm(v - m['surf'], axis=1) / m['radius']
            f = np.clip(1 - d, 0, 1); f = f * f * (3 - 2 * f)
            dd = (m['surf'] - m['anchor']) / np.linalg.norm(m['surf'] - m['anchor'])
            ok = (W[:, bi] >= 0.4) & (((v - m['anchor']) @ dd) > -0.25 * m['radius'])     # same rules as the C# builder
            heat = np.maximum(heat, np.where(ok, f * m['share'] * W[:, bi], 0))
        col_v = np.stack([0.78 - 0.5 * heat, 0.76 - 0.3 * heat, 0.74 + 0.2 * heat], 1)
        parts_v = [v]; parts_t = [F]; cols = [col_v[F].mean(1)]; off = len(v)
        for nm, C, r, bone in PIECES:
            Vt, Tt = tube(C, r); parts_v.append(Vt); parts_t.append(Tt + off); cols.append(np.tile([0.94, 0.42, 0.06] if nm.startswith('Horn') else [0.5, 0.5, 0.52], (len(Tt), 1))); off += len(Vt)
        verts = np.concatenate(parts_v); tris = np.concatenate(parts_t); cols = np.concatenate(cols)
        tn = vertex_normals(verts, tris)[tris]
        tiles = []
        for R_, ctr, sc, lab in ((rot(-30, 10), np.array([0, 150, 0]), 2.2, 'front 3/4'), (rot(-150, 15), np.array([0, 150, -20]), 2.2, 'back 3/4'),
                                 (rot(-70, 12), np.array([0, 240, -25]), 3.2, 'horns'), (rot(-180, 75), np.array([85, 200, -30]), 6.0, 'elbow from above')):
            img, _ = raster.render_view(verts, tris, 560, 560, R_, sc, ctr, colors=cols, tri_n=tn)
            im = (img[..., ::-1] * 255).astype(np.uint8); cv2.putText(im, lab + '  (blue = jiggle share)', (8, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (40, 40, 40), 1, cv2.LINE_AA)
            tiles.append(im)
        cv2.imwrite('/home/claude/work/jiggle_review.png', np.concatenate([np.concatenate(tiles[:2], 1), np.concatenate(tiles[2:], 1)], 0)); print('wrote review')
