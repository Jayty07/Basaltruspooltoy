"""Thin-plate-spline warp of the head design sheet onto the registered renders (side_R, front)."""
import numpy as np, cv2

OUT = "/home/claude/work"
SHEET = "/mnt/user-data/uploads/f9244b43-image.png"

# (render px) <- (sheet px)
LM = {
    "side_R": {
        "file": "3660c9be",
        "dst": [(1667.5, 41.25), (1643.75, 61.25), (1670.0, 86.25), (1625.5, 71.0), (1644.0, 77.0), (1607.0, 65.0),
                (1595.0, 77.5), (1667.5, 93.75), (1657.5, 115.0), (1625.0, 103.75), (1622.5, 53.75), (1605.0, 115.0)],
        "src": [(428.1, 127.3), (345.4, 154.2), (395.4, 235.0), (295.4, 175.4), (324.2, 198.5), (260.8, 152.3),
                (205.0, 175.4), (395.4, 260.0), (380.0, 325.4), (314.6, 306.2), (291.5, 102.3), (230.0, 275.4)],
        "box": (1570, 25, 1700, 135),
    },
    "front": {
        "file": "c132cb5b",
        "dst": [(767.5, 41.25), (767.5, 111.25), (735.0, 91.25), (800.0, 91.25), (717.5, 108.75), (820.0, 107.5),
                (770.0, 157.5), (768.75, 115.0), (707.5, 90.0), (828.75, 90.0), (733.75, 140.0), (805.0, 140.0),
                (720.5, 87.0), (751.5, 97.0), (784.5, 97.0), (815.5, 87.0)],
        "src": [(550.8, 126.9), (548.8, 225.0), (495.0, 180.8), (598.8, 180.8), (462.3, 215.4), (635.4, 215.4),
                (548.8, 309.6), (548.8, 230.8), (452.7, 173.0), (648.8, 173.0), (493.0, 269.2), (604.6, 269.2),
                (477.7, 168.0), (516.2, 196.0), (581.5, 196.0), (620.0, 168.0)],
        "box": (690, 30, 850, 170),
    },
}


def tps_fit(src, dst, lam=1e-3):
    """Fit mapping dst -> src (so we can sample the sheet for each render pixel)."""
    X = np.array(dst, float); Y = np.array(src, float)
    n = len(X)
    d = np.linalg.norm(X[:, None] - X[None], axis=2)
    K = np.where(d > 0, d * d * np.log(d + 1e-12), 0.0) + lam * np.eye(n)
    Pm = np.c_[np.ones(n), X]
    A = np.zeros((n + 3, n + 3)); A[:n, :n] = K; A[:n, n:] = Pm; A[n:, :n] = Pm.T
    b = np.zeros((n + 3, 2)); b[:n] = Y
    w = np.linalg.solve(A, b)
    return X, w


def tps_eval(X, w, pts):
    d = np.linalg.norm(pts[:, None] - X[None], axis=2)
    U = np.where(d > 0, d * d * np.log(d + 1e-12), 0.0)
    n = len(X)
    return U @ w[:n] + np.c_[np.ones(len(pts)), pts] @ w[n:]


def warp(name):
    cfg = LM[name]
    sheet = cv2.imread(SHEET)
    ref = cv2.imread(f"/mnt/user-data/uploads/{cfg['file']}-image.png")
    H, W = ref.shape[:2]
    X, w = tps_fit(cfg["src"], cfg["dst"])
    x0, y0, x1, y1 = cfg["box"]
    # supersample 4x inside the box for crisp class maps later
    ss = 4
    gx, gy = np.meshgrid(np.arange(x0, x1, 1 / ss), np.arange(y0, y1, 1 / ss))
    pts = np.stack([gx.ravel(), gy.ravel()], 1)
    srcp = tps_eval(X, w, pts).astype(np.float32)
    mapx = srcp[:, 0].reshape(gx.shape); mapy = srcp[:, 1].reshape(gx.shape)
    out = cv2.remap(sheet, mapx, mapy, cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT, borderValue=(230, 230, 230))
    np.savez(f"{OUT}/sheet_warp_{name}.npz", img=out, box=np.array(cfg["box"]), ss=ss)
    # side-by-side check: render crop vs warped sheet
    rc = cv2.resize(ref[y0:y1, x0:x1], (out.shape[1], out.shape[0]), interpolation=cv2.INTER_CUBIC)
    blend = cv2.addWeighted(rc, 0.5, out, 0.5, 0)
    cv2.imwrite(f"{OUT}/sheet_warp_check_{name}.png", np.concatenate([rc, out, blend], 1))


if __name__ == "__main__":
    for nm in LM:
        warp(nm)
    print("ok")
