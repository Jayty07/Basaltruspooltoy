"""Computes the 'MuscleInflate' blend shape: thickness- and convexity-scaled normal inflation with
collision capping (muscles press flat against each other) and rigid carry-through for spikes/claws/horn."""
import numpy as np, time
from scipy import ndimage
from scipy.sparse import coo_matrix, diags
import model, thickness

OUT = "/home/claude/work"

MASK = {
    "spine.017": 0.0, "spine.005": 0.18, "spine.004": 0.55,
    "spine.003": 1.0, "breast.L": 1.05, "breast.L.001": 1.05,
    "spine.001": 0.95, "spine.002": 1.0, "spine": 0.9, "pelvis.L": 0.95, "pelvis.R": 0.95,
    "shoulder.L": 1.0, "shoulder.L.001": 1.0,
    "upper_arm.L": 1.05, "upper_arm.L.001": 1.05, "forearm.L": 0.9, "forearm.L.001": 0.9,
    "hand.L": 0.3, "hand.L.001": 0.3,
    "thigh.L": 1.05, "thigh.R": 1.05, "shin.L": 0.85, "shin.R": 0.85,
    "foot.L": 0.4, "foot.R": 0.4, "toe.L": 0.05, "toe.R": 0.05, "heel.02.L": 0.12, "heel.02.R": 0.12,
}


def bone_mask(name):
    if name in MASK:
        return MASK[name]
    if name.startswith("palm."):
        return 0.3
    if name.startswith("f_") or name.startswith("thumb."):
        return 0.08
    if name.startswith("spine.0") and name[6:].isdigit():
        k = int(name[6:])
        if 6 <= k <= 16:  # tail: 0.5 at base -> 0.2 at tip
            return 0.5 - 0.3 * (k - 6) / 10.0
    return 0.5


def adjacency(tris, n):
    r = np.r_[tris[:, 0], tris[:, 1], tris[:, 2], tris[:, 1], tris[:, 2], tris[:, 0]]
    c = np.r_[tris[:, 1], tris[:, 2], tris[:, 0], tris[:, 0], tris[:, 1], tris[:, 2]]
    A = coo_matrix((np.ones(len(r)), (r, c)), shape=(n, n)).tocsr()
    A.data[:] = 1.0
    deg = np.asarray(A.sum(1)).ravel()
    return A, deg


def vertex_normals(v, tris):
    n = np.zeros_like(v)
    fn = np.cross(v[tris[:, 1]] - v[tris[:, 0]], v[tris[:, 2]] - v[tris[:, 0]])
    for k in range(3):
        np.add.at(n, tris[:, k], fn)
    return n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-12)


def smooth_field(f, A, deg, iters, fixed=None, lam=0.5):
    f = f.copy()
    for _ in range(iters):
        avg = (A @ f) / deg[:, None] if f.ndim == 2 else (A @ f) / deg
        nf = f + lam * (avg - f)
        if fixed is not None:
            nf[fixed] = f[fixed]
        f = nf
    return f


def gaps(v, nrm, inside, lo, vs, start=2.0, maxd=60.0, step=0.75):
    g = np.full(len(v), maxd, np.float32)
    alive = np.ones(len(v), bool)
    for d in np.arange(start, maxd, step):
        q = (v + nrm * d - lo) / vs
        occ = ndimage.map_coordinates(inside.astype(np.float32), q.T, order=1, mode="constant", cval=0.0)
        hit = alive & (occ > 0.5)
        g[hit] = d
        alive &= ~hit
        if not alive.any():
            break
    return g


def rigid_mask(M, v):
    """Spikes / claws / horn: parts that should translate, not swell."""
    r = np.load(f"{OUT}/vert_radius.npy")
    names = M["bone_names"]; W = M["weights"]
    def gw(pred):
        idx = [i for i, nm in enumerate(names) if pred(nm)]
        return W[:, idx].sum(1)
    digits = gw(lambda n: n.startswith("f_") or n.startswith("thumb.") or n.startswith("toe.") or n.startswith("heel."))
    thin = r < 7.5
    head_front = (v[:, 1] > 236) & (v[:, 2] > 36)     # horn
    crotch = (v[:, 2] > 0) & (v[:, 1] < 150) & (np.abs(v[:, 0]) < 25)
    spikes_etc = thin & ~crotch
    rig = spikes_etc | (digits > 0.5) | head_front
    return rig


def compute(alpha=0.72, beta=0.65, steps=3, verbose=True):
    t0 = time.time()
    M = model.load()
    v0 = M["verts"].copy(); tris = M["tris"]; n = len(v0)
    A, deg = adjacency(tris, n)
    names = M["bone_names"]; W = M["weights"]
    mvec = np.array([bone_mask(nm) for nm in names], np.float32)
    mask = W @ mvec
    rig = rigid_mask(M, v0)
    # keep the head visible: ease inflation near the neck axis (traps / upper pecs)
    a = np.array([0.0, 200.0, -4.0]); b = np.array([0.0, 222.0, 48.0])
    ab = b - a
    t = np.clip(((v0 - a) @ ab) / (ab @ ab), 0, 1)
    dn = np.linalg.norm(v0 - (a + t[:, None] * ab), axis=1)
    x = np.clip((dn - 12.0) / (44.0 - 12.0), 0, 1)
    neck_factor = 0.15 + 0.85 * x * x * (3 - 2 * x)
    mask = mask * neck_factor
    mask = smooth_field(mask, A, deg, 6)
    mask[rig] = 0.0
    rad = np.clip(np.load(f"{OUT}/vert_radius.npy"), 5.0, 38.0)
    rad = smooth_field(rad, A, deg, 10)
    H = np.load(f"{OUT}/vert_meancurv.npy")
    Hs = smooth_field(np.clip(H, -0.5, 0.5), A, deg, 25)
    shape = np.clip(1.0 + beta * np.tanh(Hs * 9.0), 0.25, 1.8)
    target = alpha * mask * rad * shape                      # total displacement magnitude (cm)
    target = smooth_field(target, A, deg, 8)
    v = v0.copy()
    for s in range(steps):
        nrm = vertex_normals(v, tris)
        nrm_s = smooth_field(nrm, A, deg, 12)
        nrm_s /= np.linalg.norm(nrm_s, axis=1, keepdims=True) + 1e-12
        inside, lo, shp = thickness.voxelize(v, tris, vs=1.25)
        g = gaps(v, nrm_s, inside, lo, 1.25)
        want = target / steps
        cap = 0.45 * np.maximum(g - 0.5, 0.0)
        k = 1.2
        eff = -k * np.log(np.exp(-want / k) + np.exp(-cap / k))  # smooth min
        eff = np.maximum(eff, 0.0)
        eff[rig] = 0.0
        eff = smooth_field(eff, A, deg, 4, fixed=None)
        disp = nrm_s * eff[:, None]
        # carry rigid parts with their surroundings (harmonic extension, body fixed)
        dfix = ~rig
        disp_r = disp.copy()
        disp_r[rig] = 0.0
        disp_r = smooth_field(disp_r, A, deg, 120, fixed=dfix, lam=1.0)
        disp[rig] = disp_r[rig]
        v = v + disp
        if verbose:
            print(f"step {s}: mean disp {np.linalg.norm(disp, axis=1).mean():.2f} max {np.linalg.norm(disp, axis=1).max():.2f} t={time.time()-t0:.1f}s")
    delta = v - v0
    np.save(f"{OUT}/inflate_delta.npy", delta.astype(np.float32))
    np.save(f"{OUT}/rigid_mask.npy", rig)
    return M, v0, v, delta


if __name__ == "__main__":
    compute()
