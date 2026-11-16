"""Solid voxelization (winding number along z columns) + EDT -> per-vertex inscribed-sphere radius."""
import numpy as np, time
from scipy import ndimage
import model

OUT = "/home/claude/work"
VS = 1.25  # voxel size cm


def voxelize(v, tris, vs=VS, pad=3):
    lo = v.min(0) - pad * vs
    hi = v.max(0) + pad * vs
    shape = np.ceil((hi - lo) / vs).astype(int) + 1
    nx, ny, nz = shape
    delta = np.zeros((nx, ny, nz + 1), np.int16)
    P = (v - lo) / vs  # continuous voxel coords; voxel centers at integer coords
    for t in range(len(tris)):
        a, b, c = P[tris[t, 0]], P[tris[t, 1]], P[tris[t, 2]]
        xmin = int(np.ceil(min(a[0], b[0], c[0]))); xmax = int(np.floor(max(a[0], b[0], c[0])))
        ymin = int(np.ceil(min(a[1], b[1], c[1]))); ymax = int(np.floor(max(a[1], b[1], c[1])))
        if xmax < xmin or ymax < ymin:
            continue
        den = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(den) < 1e-12:
            continue
        X, Y = np.meshgrid(np.arange(xmin, xmax + 1), np.arange(ymin, ymax + 1), indexing="ij")
        l1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / den
        l2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / den
        l0 = 1 - l1 - l2
        # half-open edge rule to avoid double counting
        m = (l0 >= 0) & (l1 >= 0) & (l2 >= 0) & ~((l0 == 0) | (l1 == 0) | (l2 == 0)) | ((l0 > 0) & (l1 > 0) & (l2 > 0))
        m = (l0 > -1e-9) & (l1 > -1e-9) & (l2 > -1e-9)
        if not m.any():
            continue
        z = l0 * a[2] + l1 * b[2] + l2 * c[2]
        # normal z sign in xy-projection: den>0 => counter-clockwise => normal +z
        s = 1 if den > 0 else -1
        k = np.ceil(z[m]).astype(int)
        k = np.clip(k, 0, nz)
        np.add.at(delta, (X[m], Y[m], k), -s)
    wind = np.cumsum(delta[:, :, :nz], axis=2)
    return wind > 0, lo, shape


def main():
    t0 = time.time()
    M = model.load()
    v = M["verts"]; tris = M["tris"]
    inside, lo, shape = voxelize(v, tris)
    print("voxelized", time.time() - t0, shape, "inside frac", inside.mean())
    inside = ndimage.binary_closing(inside, iterations=1)
    edt = ndimage.distance_transform_edt(inside).astype(np.float32) * VS
    np.savez_compressed(f"{OUT}/voxels.npz", inside=inside, edt=edt, lo=lo, vs=VS)
    vn = np.load(f"{OUT}/vert_normals.npy")
    rs = np.arange(0.6, 45, 0.6)
    radius = np.full(len(v), rs[-1], np.float32)
    alive = np.ones(len(v), bool)
    for r in rs:
        q = (v - vn * r - lo) / VS
        e = ndimage.map_coordinates(edt, q.T, order=1, mode="constant", cval=0.0)
        fail = alive & (e < 0.85 * r - 0.8)
        radius[fail] = r
        alive &= ~fail
    np.save(f"{OUT}/vert_radius.npy", radius)
    print("radius percentiles", np.percentile(radius, [1, 5, 25, 50, 75, 95]).round(2), time.time() - t0)


if __name__ == "__main__":
    main()
