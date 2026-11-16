"""Per-texel geometry bake for the v3 mesh (valve included), compact group weights, seam field, AO."""
import numpy as np, time, sys
from scipy import ndimage
import model, raster, thickness
from inflate import adjacency, smooth_field, vertex_normals

OUT = "/home/claude/work"
V3 = f"{OUT}/Basaultus_Pooltoy_v3.fbx"

GROUPS = ["head", "headback", "neck", "torso", "pec", "shoulder", "upperarm", "forearm", "hand", "finger",
          "thigh", "shin", "foot", "toe", "heel", "tail", "valve"]


def group_of(name):
    if name == "spine.017": return "head"
    if name == "spine.005": return "headback"
    if name == "spine.004": return "neck"
    if name in ("breast.L", "breast.L.001"): return "pec"
    if name in ("spine", "spine.001", "spine.002", "spine.003", "pelvis.L", "pelvis.R"): return "torso"
    if name.startswith("shoulder"): return "shoulder"
    if name.startswith("upper_arm"): return "upperarm"
    if name.startswith("forearm"): return "forearm"
    if name.startswith("hand") or name.startswith("palm"): return "hand"
    if name.startswith("f_") or name.startswith("thumb"): return "finger"
    if name.startswith("thigh"): return "thigh"
    if name.startswith("shin"): return "shin"
    if name.startswith("foot"): return "foot"
    if name.startswith("toe"): return "toe"
    if name.startswith("heel"): return "heel"
    if name.startswith("spine.0") and name[6:].isdigit() and 6 <= int(name[6:]) <= 16: return "tail"
    return "torso"


def vertex_ao(v, vn, inside, lo, vs, ndir=48):
    rng = np.random.default_rng(3)
    d = rng.normal(size=(ndir * 3, 3)); d /= np.linalg.norm(d, axis=1, keepdims=True)
    ao = np.zeros(len(v)); cnt = np.zeros(len(v))
    occf = inside.astype(np.float32)
    dists = [2.5, 5.0, 9.0, 15.0, 24.0]
    for k in range(ndir):
        dirv = d[k]
        dots = vn @ dirv
        use = dots > 0.15
        occl = np.zeros(len(v))
        for dist in dists:
            q = (v + vn * 1.2 + dirv * dist - lo) / vs
            o = ndimage.map_coordinates(occf, q.T, order=1, mode="constant", cval=0.0)
            occl = np.maximum(occl, o * (1.0 - dist / 40.0))
        ao[use] += (occl * dots)[use]
        cnt[use] += dots[use]
    return 1.0 - ao / np.maximum(cnt, 1e-6)


def main(res):
    t0 = time.time()
    M = model.load(V3)
    v = M["verts"]; tris = M["tris"]; tuv = M["tri_uv"]; nv = len(v)
    tri_n = M["tri_n"].copy()
    fn = np.cross(v[tris[:, 1]] - v[tris[:, 0]], v[tris[:, 2]] - v[tris[:, 0]])
    fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-12
    bad = ~np.isfinite(tri_n).all(2)
    tri_n[bad] = np.repeat(fn[:, None, :], 3, 1)[bad]
    np.save(f"{OUT}/v3_tri_n.npy", tri_n)
    n_body_v = 25904
    n_body_t = int((tris < n_body_v).all(1).sum())
    # group weights per vertex
    names = M["bone_names"]
    G = np.zeros((nv, len(GROUPS)), np.float32)
    for j, nm in enumerate(names):
        G[:, GROUPS.index(group_of(nm))] += M["weights"][:, j]
    G[n_body_v:] = 0; G[n_body_v:, GROUPS.index("valve")] = 1.0
    # smoothed normals -> side-seam field (forward component)
    A, deg = adjacency(tris, nv)
    vn = vertex_normals(v, tris)
    ns = smooth_field(vn, A, deg, 45)
    ns /= np.linalg.norm(ns, axis=1, keepdims=True) + 1e-12
    fseam = ns[:, 2].astype(np.float64)
    # per-vertex radius (thickness) for body verts; valve gets large
    rad = np.full(nv, 40.0); rad[:n_body_v] = np.load(f"{OUT}/vert_radius.npy")
    # AO
    inside, lo, shp = thickness.voxelize(v[:n_body_v], tris[:n_body_t], vs=1.25)
    ao = np.ones(nv); ao[:n_body_v] = vertex_ao(v[:n_body_v], vn[:n_body_v], inside, lo, 1.25)
    ao = smooth_field(ao, A, deg, 3)
    # mean curvature (cotan) for body vertices, smoothed narrow/wide
    from scipy.sparse import coo_matrix, diags
    vb = v[:n_body_v]; tb = tris[(tris < n_body_v).all(1)]
    I_, J_, K_ = tb[:, 0], tb[:, 1], tb[:, 2]
    def cot(a, b):
        return (a * b).sum(1) / np.maximum(np.linalg.norm(np.cross(a, b), axis=1), 1e-12)
    c0 = cot(vb[J_] - vb[I_], vb[K_] - vb[I_]); c1 = cot(vb[K_] - vb[J_], vb[I_] - vb[J_]); c2 = cot(vb[I_] - vb[K_], vb[J_] - vb[K_])
    rows = np.r_[J_, K_, K_, I_, I_, J_]; cols = np.r_[K_, J_, I_, K_, J_, I_]; vals = 0.5 * np.r_[c0, c0, c1, c1, c2, c2]
    Lc = coo_matrix((vals, (rows, cols)), shape=(n_body_v, n_body_v)).tocsr()
    Lc = Lc - diags(np.asarray(Lc.sum(1)).ravel())
    area = np.zeros(n_body_v); fa = 0.5 * np.linalg.norm(np.cross(vb[J_] - vb[I_], vb[K_] - vb[I_]), axis=1)
    for kk in range(3):
        np.add.at(area, tb[:, kk], fa / 3)
    Hn = -((Lc @ vb) / np.maximum(area, 1e-6)[:, None] / 2 * vn[:n_body_v]).sum(1)
    Hn = np.clip(Hn, -0.6, 0.6)
    Hfull = np.zeros(nv); Hfull[:n_body_v] = Hn
    Hnar = smooth_field(Hfull, A, deg, 5)
    Hwide = smooth_field(Hfull, A, deg, 40)
    print("vertex fields", time.time() - t0)
    tri_id, bary = raster.raster_uv(tuv, res, res)
    cov = tri_id >= 0
    ys, xs = np.nonzero(cov)
    tid = tri_id[ys, xs]; b = bary[ys, xs]
    def interp(field):
        f = field[tris[tid]]
        if f.ndim == 2:
            return (f * b).sum(1)
        return (f * b[:, :, None]).sum(1)
    P = interp(v).astype(np.float32)
    N = (tri_n[tid] * b[:, :, None]).sum(1)
    N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
    p0, p1, p2 = v[tris[:, 0]], v[tris[:, 1]], v[tris[:, 2]]
    e1 = p1 - p0; e2 = p2 - p0
    du1 = tuv[:, 1] - tuv[:, 0]; du2 = tuv[:, 2] - tuv[:, 0]
    det = du1[:, 0] * du2[:, 1] - du2[:, 0] * du1[:, 1]
    det = np.where(np.abs(det) < 1e-14, 1e-14, det)
    dPdu = (e1 * du2[:, 1:2] - e2 * du1[:, 1:2]) / det[:, None]
    dPdv = (e2 * du1[:, 0:1] - e1 * du2[:, 0:1]) / det[:, None]
    tri_area = 0.5 * np.linalg.norm(np.cross(e1, e2), axis=1)
    texel_cm = np.sqrt(tri_area / np.maximum(0.5 * np.abs(det) * res * res, 1e-12))
    T = dPdu[tid]; Bv = dPdv[tid]
    T = T - (T * N).sum(1, keepdims=True) * N
    T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-12
    sign = np.sign((np.cross(N, T) * Bv).sum(1)); sign[sign == 0] = 1
    B = np.cross(N, T) * sign[:, None]
    # per-triangle surface gradient of fseam
    f0, f1, f2 = fseam[tris[:, 0]], fseam[tris[:, 1]], fseam[tris[:, 2]]
    a11 = (e1 * e1).sum(1); a12 = (e1 * e2).sum(1); a22 = (e2 * e2).sum(1)
    dd = a11 * a22 - a12 * a12; dd = np.where(np.abs(dd) < 1e-12, 1e-12, dd)
    r1 = f1 - f0; r2 = f2 - f0
    c1 = (a22 * r1 - a12 * r2) / dd; c2 = (a11 * r2 - a12 * r1) / dd
    gtri = c1[:, None] * e1 + c2[:, None] * e2
    def tri_grad(field):
        q1 = field[tris[:, 1]] - field[tris[:, 0]]; q2 = field[tris[:, 2]] - field[tris[:, 0]]
        k1 = (a22 * q1 - a12 * q2) / dd; k2 = (a11 * q2 - a12 * q1) / dd
        return k1[:, None] * e1 + k2[:, None] * e2
    gH = tri_grad(Hnar)
    gtorso = tri_grad((G[:, GROUPS.index("torso")] + G[:, GROUPS.index("pec")]).astype(np.float64))
    gp = G[:, GROUPS.index("pec")].astype(np.float64)
    q1 = gp[tris[:, 1]] - gp[tris[:, 0]]; q2 = gp[tris[:, 2]] - gp[tris[:, 0]]
    k1 = (a22 * q1 - a12 * q2) / dd; k2 = (a11 * q2 - a12 * q1) / dd
    gpec = k1[:, None] * e1 + k2[:, None] * e2
    np.savez(f"{OUT}/bake3_{res}.npz", ys=ys.astype(np.int32), xs=xs.astype(np.int32), tid=tid.astype(np.int32),
             P=P, N=N.astype(np.float32), T=T.astype(np.float32), B=B.astype(np.float32),
             texel=texel_cm[tid].astype(np.float32), G=interp(G).astype(np.float16),
             fseam=interp(fseam).astype(np.float32), gseam=gtri[tid].astype(np.float32),
             rad=interp(rad).astype(np.float32), gpec=gpec[tid].astype(np.float32), Hnar=interp(Hnar).astype(np.float32), Hwide=interp(Hwide).astype(np.float32), gH=gH[tid].astype(np.float32), gtorso=gtorso[tid].astype(np.float32), ao=interp(ao).astype(np.float32),
             res=res, n_body_t=n_body_t)
    print("done", res, len(ys), time.time() - t0)


if __name__ == "__main__":
    main(int(sys.argv[1]) if len(sys.argv) > 1 else 2048)
