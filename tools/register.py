"""Registers the reference renders to orthographic projections of the mesh.
Finds s, tx, ty such that ref_px = (s*u + tx, -s*v + ty) where (u, v) = first two rows of R @ p."""
import numpy as np, cv2, json
import model, raster

REFS = {
    "front": ("c132cb5b", np.array([[1, 0, 0], [0, 1, 0], [0, 0, 1.0]])),
    "back": ("8e1dba7e", np.array([[-1, 0, 0], [0, 1, 0], [0, 0, -1.0]])),
    "side_L": ("7638813b", np.array([[0, 0, -1], [0, 1, 0], [1, 0, 0.0]])),   # facing image-left, camera at +X
    "side_R": ("3660c9be", np.array([[0, 0, 1], [0, 1, 0], [-1, 0, 0.0]])),   # facing image-right, camera at -X
}


def ref_mask(path):
    im = cv2.imread(path)[..., ::-1].astype(np.float32)
    edge = np.concatenate([im[:20].reshape(-1, 3), im[:, :20].reshape(-1, 3), im[:, -20:].reshape(-1, 3)])
    bg = np.median(edge, 0)
    d = np.linalg.norm(im - bg, axis=2)
    m = (d > 30).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    return m, im


def model_mask(M, R, k=4.0):
    v = M["verts"] @ R.T
    umin, umax = v[:, 0].min(), v[:, 0].max()
    vmin, vmax = v[:, 1].min(), v[:, 1].max()
    W = int(np.ceil((umax - umin) * k)) + 4
    H = int(np.ceil((vmax - vmin) * k)) + 4
    tris = M["tris"]
    img = np.zeros((H, W), np.uint8)
    px = np.stack([(v[:, 0] - umin) * k + 2, (vmax - v[:, 1]) * k + 2], -1)
    pts = px[tris].astype(np.int32)
    for t in range(len(pts)):
        cv2.fillConvexPoly(img, pts[t], 1)
    return img, (umin, umax, vmin, vmax, k)


def warp_model_to_ref(mm, info, s, tx, ty, shape):
    umin, umax, vmin, vmax, k = info
    # model pixel (mx,my) -> u = umin + (mx-2)/k, v = vmax - (my-2)/k
    # ref x = s*u + tx = s*umin + s*(mx-2)/k + tx ; ref y = -s*v + ty = -s*vmax + s*(my-2)/k + ty
    a = s / k
    A = np.array([[a, 0, s * umin - 2 * a + tx], [0, a, -s * vmax - 2 * a + ty]], np.float32)
    return cv2.warpAffine(mm, A, (shape[1], shape[0]), flags=cv2.INTER_NEAREST)


def iou(a, b, rowlim):
    a = a[:rowlim]; b = b[:rowlim]
    inter = np.logical_and(a, b).sum()
    uni = np.logical_or(a, b).sum()
    return inter / max(uni, 1)


def fit(name, M):
    fid, R = REFS[name]
    rm, im = ref_mask(f"/mnt/user-data/uploads/{fid}-image.png")
    mm, info = model_mask(M, R)
    umin, umax, vmin, vmax, k = info
    H, W = rm.shape
    ys, xs = np.where(rm)
    top = ys.min()
    # init: assume horizontal extent of the model inside ref bbox, compute scale from the top & a guess
    # use column extents of rows above the bottom 5% (to skip the ground shadow)
    rows_ok = ys < (top + 0.9 * (ys.max() - top))
    x0, x1 = xs[rows_ok].min(), xs[rows_ok].max()
    s0 = (x1 - x0) / (umax - umin)
    tx0 = x0 - s0 * umin
    ty0 = top + s0 * vmax
    best = (-1, s0, tx0, ty0)
    for it, (ds, dt, n) in enumerate([(0.06, 30, 9), (0.015, 8, 9), (0.004, 2, 9), (0.001, 0.6, 7)]):
        _, s_c, tx_c, ty_c = best
        for s in np.linspace(s_c * (1 - ds), s_c * (1 + ds), n):
            for tx in np.linspace(tx_c - dt, tx_c + dt, n):
                for ty in np.linspace(ty_c - dt, ty_c + dt, n):
                    wm = warp_model_to_ref(mm, info, s, tx, ty, rm.shape)
                    feet_row = int(ty - s * vmin) - int(0.02 * s * (vmax - vmin))
                    sc = iou(wm, rm, max(feet_row, 10))
                    if sc > best[0]:
                        best = (sc, s, tx, ty)
        print(name, "iter", it, "IoU %.4f" % best[0], "s %.4f tx %.2f ty %.2f" % best[1:])
    sc, s, tx, ty = best
    wm = warp_model_to_ref(mm, info, s, tx, ty, rm.shape)
    over = im.copy() / 255.0
    edge = cv2.Canny(wm * 255, 50, 150) > 0
    over[edge] = [0, 0.6, 1]
    cv2.imwrite(f"/home/claude/work/reg_{name}.png", (over[..., ::-1] * 255).astype(np.uint8))
    return {"s": float(s), "tx": float(tx), "ty": float(ty), "iou": float(sc), "R": R.tolist(), "file": fid}


if __name__ == "__main__":
    M = model.load()
    out = {}
    for name in REFS:
        out[name] = fit(name, M)
    json.dump(out, open("/home/claude/work/registration.json", "w"), indent=1)
