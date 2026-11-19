import sys, numpy as np, cv2
sys.argv = ['x']
exec(open('/home/claude/tools/binder_pose.py').read().split("if __name__ == '__main__'")[0])
exec(open('/home/claude/tools/restraint_data.py').read().split("if __name__ == '__main__'")[0])
POSE = {'L': ((0.2, -0.55, -0.81), (6, 150, -78)), 'R': ((-0.2, -0.55, -0.81), (-6, 150, -78))}
def transforms(targets):
    out = {}
    for side, (d_up, ht) in targets.items():
        sfx = '' if side == 'L' else '.001'
        p1, p2, p3 = np.array(BP['upper_arm.L' + sfx]), np.array(BP['forearm.L' + sfx]), np.array(BP['hand.L' + sfx])
        R1 = rot_between(p2 - p1, np.array(d_up)); t1 = p1 - R1 @ p1
        e = R1 @ p2 + t1; R2 = rot_between(R1 @ (p3 - p2), np.array(ht) - e); Rf = R2 @ R1; tf = e - Rf @ p2
        out[side] = (Rf, tf)
    return out
def sleeve_mesh(S, T):
    ax, u = S['ax'], S['u']; w = np.cross(ax, u); V = []; Tri = []
    nR = len(S['ts'])
    for i, tc in enumerate(S['ts']):
        for j in range(NA):
            a = -np.pi + 2 * np.pi * (j + 0.5) / NA
            V.append(S['e'] + ax * tc + (u * np.cos(a) + w * np.sin(a)) * S['rings'][i, j])
    V = np.array(V); R_, t_ = T; V = V @ R_.T + t_
    for i in range(nR - 1):
        for j in range(NA):
            a0, b0 = i * NA + j, i * NA + (j + 1) % NA; Tri += [[a0, a0 + NA, b0 + NA], [a0, b0 + NA, b0]]
    return V, np.array(Tri)
def sphere(c, r, n=24):
    V = []; T = []
    for i in range(n + 1):
        th = np.pi * i / n
        for j in range(n): ph = 2 * np.pi * j / n; V.append(c + r * np.array([np.sin(th) * np.cos(ph), np.cos(th), np.sin(th) * np.sin(ph)]))
    for i in range(n):
        for j in range(n): a0, b0 = i * n + j, i * n + (j + 1) % n; T += [[a0, a0 + n, b0 + n], [a0, b0 + n, b0]]
    return np.array(V), np.array(T)
def render(parts, R, ctr, scale, W_=560, H_=520):
    verts = []; tris = []; cols = []; off = 0
    for Vv, T, col in parts: verts.append(Vv); tris.append(T + off); cols.append(np.tile(col, (len(T), 1))); off += len(Vv)
    verts = np.concatenate(verts); tris = np.concatenate(tris)
    img, _ = raster.render_view(verts, tris, W_, H_, R, scale, ctr, colors=np.concatenate(cols), tri_n=vertex_normals(verts, tris)[tris])
    return (img[..., ::-1] * 255).astype(np.uint8)
TR = transforms(POSE); Pz, J = pose(POSE)
SL, SR = sleeve(False), sleeve(True)
VL, TL = sleeve_mesh(SL, TR['L']); VRr, TRr = sleeve_mesh(SR, TR['R'])
body = (Pz, F, (0.78, 0.76, 0.74))
parts = [body, (VL, TL, (0.07, 0.07, 0.08)), (VRr, TRr, (0.07, 0.07, 0.08))]
# lacing: inner-most points of 5 rings, crisscross
def inner_pts(V, other_c, idxs):
    pts = []
    for i in idxs:
        ring = V[i * NA:(i + 1) * NA]; pts.append(ring[np.argmin(np.linalg.norm(ring - other_c, axis=1))])
    return np.array(pts)
idx = np.linspace(3, int(len(SL['ts']) * 0.62), 5).astype(int)
cL = VL.reshape(-1, NA, 3).mean(1); cR = VRr.reshape(-1, NA, 3).mean(1)
pl = inner_pts(VL, cR.mean(0), idx); pr = inner_pts(VRr, cL.mean(0), idx)
def strap(a, b, r=0.8, n=8):
    d = b - a; L_ = np.linalg.norm(d); z = d / L_; x = np.cross(z, [0, 1, 0]); x /= np.linalg.norm(x); y = np.cross(z, x); V = []; T = []
    for e_ in (a, b):
        for j in range(n): t = 2 * np.pi * j / n; V.append(e_ + r * (np.cos(t) * x + np.sin(t) * y))
    for j in range(n): T += [[j, n + j, n + (j + 1) % n], [j, n + (j + 1) % n, (j + 1) % n]]
    return np.array(V), np.array(T)
for i in range(len(idx) - 1):
    for a, b in ((pl[i], pr[i + 1]), (pl[i + 1], pr[i])):
        Vs, Ts = strap(a, b); parts.append((Vs, Ts, (0.25, 0.25, 0.27)))
lock_c = 0.5 * (pl[0] + pr[0]) + np.array([0, 2, -4.0])
Vl, Tl = sphere(lock_c, 3.0, 10); parts.append((Vl, Tl, (0.8, 0.75, 0.3)))
print('lacing gap top/bottom (cm):', np.round(np.linalg.norm(pl - pr, axis=1), 0))
tiles = [render(parts, rot(-155, 15), np.array([0, 160, -40]), 3.2), render(parts, rot(-100, 5), np.array([0, 160, -30]), 3.0)]
# mitts on the rest pose
M2 = MI_L = mitt(False); MI_R = mitt(True)
pm = [(v, F, (0.78, 0.76, 0.74))]
for Mi in (MI_L, MI_R):
    Vb, Tb = sphere(Mi['c'], Mi['r']); pm.append((Vb, Tb, (0.07, 0.07, 0.08)))
tiles.append(render(pm, rot(-20, 10), np.array([150, 195, 0]), 6.0))
for t, lab in zip(tiles, ('binder, from behind', 'binder, side', 'ball mitt (fingers tucked)')): cv2.putText(t, lab, (8, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (40, 40, 40), 1, cv2.LINE_AA)
cv2.imwrite('/home/claude/work/restraints_preview.png', np.concatenate(tiles, 1)); print('wrote')
