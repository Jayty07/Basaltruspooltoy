"""Review render of the robot sword legs + arms (mirrors BasaultusRobotLegs.cs geometry, model cm)."""
import sys, numpy as np, cv2
src = open('/home/claude/tools/portal_data.py').read().split("def v3")[0]
exec(src)
import raster
TOPF = 0.9
tex = cv2.imread('/home/claude/pkg/Assets/Basaultus/Textures/Basaultus_BaseColor.png')[..., ::-1] / 255.0
TUV = M['tri_uv'][(M['tris'] < NB).all(1)]; UV = True
STEEL, DARK, ORANGE, BLADE, BRASS = [0.52, 0.53, 0.57], [0.12, 0.12, 0.13], [0.94, 0.41, 0.055], [0.82, 0.84, 0.9], [0.8, 0.62, 0.2]
LIMBS = {'LegL': ('shin.L', 'foot.L', False), 'LegR': ('shin.R', 'foot.R', False),
         'ArmL': ('forearm.L', 'hand.L', True), 'ArmR': ('forearm.L.001', 'hand.L.001', True)}
def nrm(x): return x / np.linalg.norm(x)
class Mesh:
    def __init__(s): s.V = []; s.T = []; s.C = []; s.lower = []
    def add(s, verts, tris, col, lower):
        o = len(s.V); s.V += list(verts); s.T += [[a + o, b + o, c + o] for a, b, c in tris]; s.C += [col] * len(tris); s.lower += [lower] * len(verts)
def tube(m, a, b, ra, rb, col, lower, segs=20):
    ax = nrm(b - a); p = nrm(np.cross(ax, [0, 1, 0] if abs(ax[1]) < 0.9 else [1, 0, 0])); q = np.cross(ax, p)
    vs = [(a if e == 0 else b) + (np.cos(t) * p + np.sin(t) * q) * (ra if e == 0 else rb) for e in range(2) for t in np.linspace(0, 2 * np.pi, segs, endpoint=False)]
    vs += [a, b]; ca, cb = 2 * segs, 2 * segs + 1; tr = []
    for i in range(segs):
        i1 = (i + 1) % segs; tr += [[i, segs + i, segs + i1], [i, segs + i1, i1], [ca, i1, i], [cb, segs + i, segs + i1]]
    m.add(vs, tr, col, lower)
def box(m, c, ux, uy, uz, h, col, lower):
    vs = [c + ux * ((1 if k & 1 else -1) * h[0]) + uy * ((1 if k & 2 else -1) * h[1]) + uz * ((1 if k & 4 else -1) * h[2]) for k in range(8)]
    tr = []
    for f in ([0, 2, 3, 1], [4, 5, 7, 6], [0, 1, 5, 4], [2, 6, 7, 3], [0, 4, 6, 2], [1, 3, 7, 5]): tr += [[f[0], f[1], f[2]], [f[0], f[2], f[3]]]
    m.add(vs, tr, col, lower)
def build(bend):
    m = Mesh(); hidden = np.zeros(len(v), bool)
    for nm, (shinN, footN, arms) in LIMBS.items():
        bone, c, n, r, ci, ri, prof, profi = OUT[nm]
        chain = CHAINS[nm][0]; idx = [BN.index(x) for x in chain if x in BN]; mem = W[:, idx].sum(1) > 0.5
        hidden |= (((v - c) @ n) > 0) & mem
        # clamp band + steel end plate + brass lock emblem
        a = np.cross(n, [0, 0, 1.0] if abs(n[2]) < 0.9 else [0, 1.0, 0]); a /= np.linalg.norm(a); b = np.cross(n, a)
        H = np.clip(0.4 * r, 12, 22); Tt = 2.4; NA = len(prof)
        PRO = [(-0.6, -H / 2), (Tt + 0.9, -H / 2), (Tt + 0.9, -H / 2 + 1.6), (Tt, -H / 2 + 2.2), (Tt, H / 2 - 2.2), (Tt + 0.9, H / 2 - 1.6), (Tt + 0.9, H / 2), (-0.6, H / 2)]
        ring = []; tris = []; NP = len(PRO)
        for i in range(NA):
            t = -np.pi + 2 * np.pi * (i + 0.5) / NA; d = np.cos(t) * a + np.sin(t) * b
            for (dr, h) in PRO: ring.append(c + d * (prof[i] + dr) + n * h)
        for i in range(NA):
            for j in range(NP):
                p0 = i * NP + j; p1 = ((i + 1) % NA) * NP + j; p2 = ((i + 1) % NA) * NP + (j + 1) % NP; p3 = i * NP + (j + 1) % NP
                tris += [[p0, p1, p2], [p0, p2, p3]]
        m.add(ring, tris, STEEL, None)
        pc = c + n * (H / 2); plate = [pc] + [pc + (np.cos(t) * a + np.sin(t) * b) * (prof[i] + Tt) for i, t in enumerate(-np.pi + 2 * np.pi * (np.arange(NA) + 0.5) / NA)]
        m.add(plate, [[0, 1 + i, 1 + (i + 1) % NA] for i in range(NA)], STEEL, None)
        kL = np.clip(r * 0.09, 2.5, 4.5); box(m, pc + n * 0.6, a, b, n, [kL, kL * 0.8, 0.6], BRASS, None)
        # robot limb
        K = np.array(BP[shinN]); A = np.array(BP[footN]); down = nrm(A - K); L = np.linalg.norm(A - K)
        href = np.array([0, 1.0, 0]) if arms else np.array([1.0, 0, 0]); X = nrm(href - down * (href @ down))
        Z = np.cross(X, down)
        if (-Z[2] if arms else Z[2]) < 0: Z = -Z
        G = K + down * (2.1 * L) if arms else np.array([A[0], 0.3, A[2]])
        R = float(np.mean(prof)); lw = (nm, K, X, arms)
        ci_ = OUT[nm][4]; profi_ = OUT[nm][7]; Hc = np.clip(0.4 * r, 12, 22); Mg = 7.5
        OD = [np.cos(t) * a + np.sin(t) * b for t in -np.pi + 2 * np.pi * (np.arange(NA) + 0.5) / NA]
        rings = [(-Hc / 2 - 3, Mg - 4.5), (-Hc / 2 - 1, Mg), (Hc / 2 + 1.5, Mg), (Hc / 2 + 3.5, Mg - 2.5)]
        vs = [c + OD[i] * (prof[i] + e) + n * hh for hh, e in rings for i in range(NA)]; vs += [c + n * rings[0][0], c + n * rings[-1][0]]
        ct, cb_ = len(vs) - 2, len(vs) - 1; tr = []
        for rr in range(len(rings) - 1):
            for i in range(NA):
                i1 = (i + 1) % NA; tr += [[rr * NA + i, rr * NA + i1, (rr + 1) * NA + i1], [rr * NA + i, (rr + 1) * NA + i1, (rr + 1) * NA + i]]
        for i in range(NA):
            i1 = (i + 1) % NA; tr += [[ct, i1, i], [cb_, (len(rings) - 1) * NA + i, (len(rings) - 1) * NA + i1]]
        m.add(vs, tr, STEEL, None)
        vs = [c + OD[i] * (prof[i] + Mg + 0.4) + n * hh for hh in (-1.6, 1.6) for i in range(NA)]
        m.add(vs, [[i, (i + 1) % NA, NA + (i + 1) % NA] for i in range(NA)] + [[i, NA + (i + 1) % NA, NA + i] for i in range(NA)], ORANGE, None)
        def ext(sd): return max(float((c + OD[i] * (prof[i] + Mg) - K) @ (X * sd)) for i in range(NA))
        eP, eN = ext(1), ext(-1)
        tube(m, K - X * (eN + 0.05 * R), K + X * (eP + 0.05 * R), 0.42 * R, 0.42 * R, DARK, lw, 28)
        for sd, ex in ((1, eP), (-1, eN)):
            if (X * sd) @ np.array([-np.sign(K[0]), 0, 0]) > 0.5: continue
            tube(m, K + X * sd * (ex - 0.1 * R), K + X * sd * (ex + 0.16 * R), 0.66 * R, 0.62 * R, DARK, None, 32)
            tube(m, K + X * sd * (ex + 0.16 * R), K + X * sd * (ex + 0.24 * R), 0.44 * R, 0.38 * R, STEEL, None, 28)
            tube(m, K + X * sd * (ex + 0.24 * R), K + X * sd * (ex + 0.32 * R), 0.2 * R, 0.16 * R, ORANGE, None, 20)
        S = K + down * 0.75 * R
        tube(m, K, S, 0.74 * R, 0.68 * R, STEEL, lw, 28); tube(m, S - down * 0.16 * R, S, 0.72 * R, 0.7 * R, ORANGE, lw, 28)
        B0 = S - down * 0.08 * R; ax = G - B0; ln = np.linalg.norm(ax); dv = ax / ln
        bro = X if arms else Z; zb = nrm(bro - dv * (bro @ dv)); xb = np.cross(dv, zb); NS = 64; NC = 12; vs = []
        ful = lambda u: 0.06 < u < 0.62
        for i in range(NS):
            u = i / NS; w = 0.7 * R * (1 - u) ** 0.2 * (np.interp(u, [0.7, 1], [1, 0.04]) if u > 0.7 else 1); h = 0.25 * R * (1 - u) ** 0.35
            wb = w * (1 - 0.075 * (i % 4)) if 0.06 < u < 0.42 else w; hc = h * (0.55 if ful(u) else 1)
            cp = B0 + dv * ln * u
            ring = [zb * w, zb * 0.72 * w + xb * 0.5 * h, zb * 0.28 * w + xb * 0.9 * h, xb * hc, -zb * 0.28 * w + xb * 0.9 * h, -zb * 0.72 * w + xb * 0.5 * h, -zb * wb,
                    -zb * 0.72 * w - xb * 0.5 * h, -zb * 0.28 * w - xb * 0.9 * h, -xb * hc, zb * 0.28 * w - xb * 0.9 * h, zb * 0.72 * w - xb * 0.5 * h]
            vs += [cp + r_ for r_ in ring]
        vs += [G, B0]; tip, top = NC * NS, NC * NS + 1
        HONED = [0.97, 0.98, 1.0]; tb, te, tf = [], [], []
        for i in range(NS - 1):
            fu = ful(i / NS) and ful((i + 1) / NS)
            for e in range(NC):
                a0 = i * NC + e; a1 = i * NC + (e + 1) % NC; q = [[a0, a0 + NC, a1 + NC], [a0, a1 + NC, a1]]
                (te if e in (0, 5, 6, 11) else tf if fu and e in (2, 3, 8, 9) else tb).extend(q)
        for e in range(NC):
            (te if e in (0, 5, 6, 11) else tb).append([(NS - 1) * NC + e, tip, (NS - 1) * NC + (e + 1) % NC]); tb.append([top, e, (e + 1) % NC])
        o = len(m.V); m.add(vs, tb, BLADE, lw)
        for tl, col in ((te, HONED), (tf, DARK)):
            m.T += [[x + o for x in t_] for t_ in tl]; m.C += [col] * len(tl)
    RV = np.array(m.V)
    if bend:   # bend knees back / elbows forward round each axle
        for i, lw in enumerate(m.lower):
            if lw is None: continue
            nm, K, X, arms = lw; ang = np.radians(bend * (0.8 if arms else 1.0))
            sgn = 1
            p = RV[i] - K; ax = X
            # pick the rotation direction that sends the blade backward (legs) / forward (arms)
            def rotv(p, an): return p * np.cos(an) + np.cross(ax, p) * np.sin(an) + ax * (ax @ p) * (1 - np.cos(an))
            test = rotv(np.array(BP[LIMBS[nm][1]]) - K, ang)
            if (test[2] > 0) != arms: an = -ang
            else: an = ang
            RV[i] = K + rotv(p, an)
    # boots / gloves: latex shell lifted off the body from the housing up to near the hip / shoulder, rolled cuff + orange trim
    shellV = []; shellT = []; shellC = []
    for nm in LIMBS:
        bone, c, n, r, ci, ri, prof, profi = OUT[nm]
        chain = CHAINS[nm][0]; idx = [BN.index(x) for x in chain if x in BN]; wc = W[:, idx].sum(1)
        head = np.array(BP[bone]); d = (v - c) @ n; dTop = TOPF * ((head - c) @ n)
        rad = np.linalg.norm((v - c) - np.outer(d, n), axis=1)
        ok = (wc > 0.05) & (rad < 1.4 * max(prof)) & (d <= 2.0)
        SV = []; ST = []; TT = []; SC = []; cache = {}
        LV = [0.0, 1.6, 4.4, 1e9]                                  # slabs: cuff above the trim, orange trim, rest of the boot
        def mk(i, j, lev):
            key = (min(i, j), max(i, j), lev) if j is not None else (i,)
            if key not in cache:
                if j is None: P, N, tt = v[i], VN[i], d[i] - dTop
                else:
                    f = (dTop + lev - d[i]) / (d[j] - d[i]); P = v[i] + (v[j] - v[i]) * f; N = VN[i] + (VN[j] - VN[i]) * f; tt = lev
                N = N / np.linalg.norm(N); SV.append(P + N * np.interp(tt, [6, 8.5], [2.6, 1.1])); TT.append(tt); cache[key] = len(SV) - 1
            return cache[key]
        for tri in F:
            if not ok[tri].all(): continue
            tts = d[tri] - dTop
            if (tts < 0).all(): continue
            for sl in range(3):
                lo, hi = LV[sl], LV[sl + 1]
                if (tts < lo).all() or (tts >= hi).all(): continue
                poly = [(int(t), None, 0.0, tv) for t, tv in zip(tri, tts)]   # (i, j, lev, tt)
                for lev, keep_above in ((lo, True), (hi, False)):
                    out = []
                    for k in range(len(poly)):
                        A, B = poly[k], poly[(k + 1) % len(poly)]
                        ina = A[3] >= lev if keep_above else A[3] < lev; inb = B[3] >= lev if keep_above else B[3] < lev
                        if ina: out.append(A)
                        if ina != inb:
                            # the crossing point lies on an original body edge: find it from the two original endpoints
                            out.append(('x', A, B, lev))
                    poly = []
                    for q in out:
                        if q[0] == 'x':
                            _, A, B, lv = q
                            # resolve to an original edge (i0, i1): both A and B lie on the triangle's boundary
                            ea = [A[0]] if A[1] is None else [A[0], A[1]]; eb = [B[0]] if B[1] is None else [B[0], B[1]]
                            common = [x for x in ea if x in eb]
                            e = (ea + eb) if not common else ([common[0]] + [x for x in ea + eb if x != common[0]][:1])
                            i0, i1 = e[0], e[1] if len(e) > 1 else e[0]
                            poly.append((i0, i1, lv, lv))
                        else: poly.append(q)
                    if len(poly) < 3: break
                if len(poly) < 3: continue
                ids = [mk(q[0], q[1], q[2]) if q[1] is not None else mk(q[0], None, 0) for q in poly]
                for k in range(1, len(ids) - 1): ST.append([ids[0], ids[k], ids[k + 1]]); SC.append(ORANGE if sl == 1 else [0.06, 0.06, 0.075])
        o = len(v) + len(m.V) + sum(len(x) for x in shellV)
        SV = np.array(SV); ST = np.array(ST); TT = np.array(TT)
        shellV.append(SV); shellT.append(ST + o)
        shellC.append(np.array(SC))
    keep = ~hidden[F].any(1); bt = F[keep]
    if UV is not None:
        uvc = TUV[keep].mean(1); px = np.clip((uvc[:, 0] % 1) * (tex.shape[1] - 1), 0, tex.shape[1] - 1).astype(int); py = np.clip((1 - uvc[:, 1] % 1) * (tex.shape[0] - 1), 0, tex.shape[0] - 1).astype(int)
        bc = tex[py, px]
    else: bc = np.tile([0.72, 0.72, 0.74], (len(bt), 1))
    Vall = np.concatenate([v, RV] + shellV); Tall = np.concatenate([bt, np.array(m.T) + len(v)] + shellT); Call = np.concatenate([bc, np.array(m.C)] + shellC)
    return Vall, Tall, Call
tiles = []
for bend, R_, ctr, sc, lab in ((0, rot(-30, 8), np.array([10, 125, 0]), 1.55, 'front 3/4'), (0, rot(-90, 4), np.array([10, 125, 0]), 1.55, 'side'),
                               (55, rot(-40, 10), np.array([10, 125, 0]), 1.55, 'knees + elbows bent'), (0, rot(-150, 8), np.array([10, 125, 0]), 1.55, 'back 3/4')):
    V_, T_, C_ = build(bend); tn = vertex_normals(V_, T_)[T_]
    img, _ = raster.render_view(V_, T_, 560, 760, R_, sc, ctr, colors=C_, tri_n=tn)
    im = (img[..., ::-1] * 255).astype(np.uint8); cv2.putText(im, lab, (10, 26), cv2.FONT_HERSHEY_SIMPLEX, 0.7, (40, 40, 40), 2, cv2.LINE_AA); tiles.append(im)
cv2.imwrite('/home/claude/work/robot_limbs.png', np.concatenate([np.concatenate(tiles[:2], 1), np.concatenate(tiles[2:], 1)], 0)); print('ok', UV is not None)
