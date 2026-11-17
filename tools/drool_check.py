import sys, numpy as np, cv2
sys.argv = ['x']
exec(open('/home/claude/tools/gear.py').read().split("if __name__ == '__main__'")[0])
up = np.array([0, 1.0, 0]); D_ = 5.0; T_ = RING_T; R_ = RING_R
TP = [(R_ + 0.15, 0.2), (R_ - 0.3, -1.0), (HOLE_R + 0.7, -2.8), (HOLE_R - 0.2, -D_ + 0.5)]
def throat_r(h):
    if h >= TP[0][1]: return TP[0][0]
    for i in range(len(TP) - 1):
        if h >= TP[i + 1][1]: return np.interp(h, [TP[i + 1][1], TP[i][1]], [TP[i + 1][0], TP[i][0]])
    return TP[-1][0]
def FP(x, y, h): return mp + mx * x + my * y + mn * h
# body with the opening cut out
cen = v[F].mean(1); rel = cen - mp; lx, ly, lh = rel @ mx, rel @ my, rel @ mn
keep = ~((lx ** 2 + ly ** 2 < TP[0][0] ** 2) & (np.abs(lh) < 3))
body = (v, F[keep], (0.55, 0.55, 0.57))
# throat (inside faces)
seg = 32; Vt = []; Tt = []
prof = TP + [(0.0, -D_)]
for k, (r, h) in enumerate(prof):
    for i in range(seg):
        th = 2 * np.pi * i / seg; x, y = r * np.cos(th), r * np.sin(th); Vt.append(FP(x, y, mouth_h(x, y) + h))
for k in range(len(prof) - 1):
    for i in range(seg):
        a, b = k * seg + i, k * seg + (i + 1) % seg; Tt += [[a, b + seg, a + seg], [a, b, b + seg]]
throat = (np.array(Vt), np.array(Tt), (0.03, 0.03, 0.035))
Vr, Tr_ = ring_mesh(); ringp = (Vr, Tr_, (0.09, 0.09, 0.10))
# drool path (same maths as BuildDrool)
FT = 0.44; pts = []
for h in np.arange(-(D_ - 0.9), -0.75 + 1e-6, 0.25):
    g = (h + (D_ - 0.9)) / (D_ - 0.9 - 0.75); w = 1.5 + (0.9 - 1.5) * (g * g * (3 - 2 * g))
    pts.append((-(throat_r(h) - 0.03), h, 1, 0, w, FT))
hc = mouth_h(0, -R_) + 0.55 * T_; rr = T_ + 0.03
lip_deg = np.degrees(np.arctan2(-up @ mn, up @ my))
for ph in np.arange(240, lip_deg - 0.01, -6):
    p = np.radians(ph); pts.append((-(R_ + rr * np.cos(p)), hc + rr * np.sin(p), -np.cos(p), np.sin(p), 0.9, FT))
p = np.radians(lip_deg); pts.append((-(R_ + rr * np.cos(p)), hc + rr * np.sin(p), -np.cos(p), np.sin(p), 0.9, 0.5))
rings = []
for (y, h, ny, nh, w, t) in pts:
    o = my * ny + mn * nh; o /= np.linalg.norm(o); rings.append((FP(0, y, h) + o * t / 2, mx, o, w / 2, t / 2))
lip = pts[-1]; lipPt = FP(0, lip[0], lip[1]); lipOut = my * lip[2] + mn * lip[3]; lipOut /= np.linalg.norm(lipOut)
hangB = np.cross(up, mx); hangB /= np.linalg.norm(hangB)
for sl in np.arange(0.25, 8.1 - 0.2 + 1e-6, 0.25):
    base = 0.42 + (0.21 - 0.42) * np.clip(sl / 5.5, 0, 1) ** 2 * (3 - 2 * np.clip(sl / 5.5, 0, 1))
    bead = np.sqrt(max(0, 0.62 ** 2 - (sl - 7.45) ** 2)); r = max(bead, 0.05) if sl > 7.45 else max(base, bead)
    bl = np.clip(sl / 1.2, 0, 1); bl = bl * bl * (3 - 2 * bl)
    ra = 0.45 + (r - 0.45) * bl; rb = 0.25 + (r - 0.25) * bl
    bvec = lipOut * (1 - bl) + hangB * bl; bvec /= np.linalg.norm(bvec)
    rings.append((lipPt + lipOut * 0.25 * (1 - bl) - up * sl, mx, bvec, ra, rb))
S = 14; Vd = []; Td = []
for (cc, a, b, ra, rb) in rings:
    for j in range(S):
        th = 2 * np.pi * j / S; Vd.append(cc + a * np.cos(th) * ra + b * np.sin(th) * rb)
for r in range(len(rings) - 1):
    for j in range(S):
        a0, b0 = r * S + j, r * S + (j + 1) % S; Td += [[a0, a0 + S, b0 + S], [a0, b0 + S, b0]]
drool = (np.array(Vd), np.array(Td), (0.75, 0.85, 0.95))
def render(R, ctr, scale, W_=560, H_=440):
    verts = []; tris = []; cols = []; off = 0
    for Vv, T, col in (body, throat, ringp, drool):
        verts.append(Vv); tris.append(T + off); cols.append(np.tile(col, (len(T), 1))); off += len(Vv)
    verts = np.concatenate(verts); tris = np.concatenate(tris); cols = np.concatenate(cols)
    tn = vertex_normals(verts, tris)[tris]
    img, _ = raster.render_view(verts, tris, W_, H_, R, scale, ctr, colors=cols, tri_n=tn)
    return (img[..., ::-1] * 255).astype(np.uint8)
c0 = mp + mn * 1.0 - my * 2.5
c0 = mp - my * 3.5 - up * 2
tiles = [(render(rot(-25, 20), c0, 22), 'front, slightly above'), (render(rot(-80, 5), c0, 20), 'side'), (render(rot(-15, -10), c0 + my * 2, 22), 'front, slightly below')]
for im, l in tiles: cv2.putText(im, l, (8, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (40, 40, 40), 1, cv2.LINE_AA)
cv2.imwrite('/home/claude/work/drool_check.png', np.concatenate([t[0] for t in tiles], 1)); print('lip deg', round(lip_deg, 1))
