"""Bakes per-texel geometry (position, normal, tangent frame, texel size, bone weights) for covered texels."""
import numpy as np, time, sys
import model, raster

OUT = "/home/claude/work"


def bake(res):
    t0 = time.time()
    M = model.load()
    v = M["verts"]; tris = M["tris"]; tuv = M["tri_uv"]
    tri_n = np.load(f"{OUT}/tri_n_fixed.npy")
    tri_id, bary = raster.raster_uv(tuv, res, res)
    cov = tri_id >= 0
    ys, xs = np.nonzero(cov)
    tid = tri_id[ys, xs]
    b = bary[ys, xs]
    print("raster", time.time() - t0, "covered", cov.mean())
    P = (b[:, 0:1] * v[tris[tid, 0]] + b[:, 1:2] * v[tris[tid, 1]] + b[:, 2:3] * v[tris[tid, 2]]).astype(np.float32)
    N = (b[:, 0:1] * tri_n[tid, 0] + b[:, 1:2] * tri_n[tid, 1] + b[:, 2:3] * tri_n[tid, 2])
    N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
    # per-triangle tangent frame from UV derivatives
    p0, p1, p2 = v[tris[:, 0]], v[tris[:, 1]], v[tris[:, 2]]
    u0, u1, u2 = tuv[:, 0], tuv[:, 1], tuv[:, 2]
    e1 = p1 - p0; e2 = p2 - p0
    du1 = u1 - u0; du2 = u2 - u0
    det = du1[:, 0] * du2[:, 1] - du2[:, 0] * du1[:, 1]
    det = np.where(np.abs(det) < 1e-14, 1e-14, det)
    dPdu = (e1 * du2[:, 1:2] - e2 * du1[:, 1:2]) / det[:, None]
    dPdv = (e2 * du1[:, 0:1] - e1 * du2[:, 0:1]) / det[:, None]
    # per-vertex-accumulated tangents (closer to MikkTSpace smoothness)
    nv = len(v)
    tri_area = 0.5 * np.linalg.norm(np.cross(e1, e2), axis=1)
    # texel world size: sqrt(area3D / areaUV_in_texels)
    uv_area = 0.5 * np.abs(det) * res * res
    texel_cm = np.sqrt(tri_area / np.maximum(uv_area, 1e-12))
    T = dPdu[tid]
    Bv = dPdv[tid]
    T = T - (T * N).sum(1, keepdims=True) * N
    T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-12
    sign = np.sign((np.cross(N, T) * Bv).sum(1))
    sign[sign == 0] = 1
    B = np.cross(N, T) * sign[:, None]
    # bone weights interpolated (store dense float16)
    W = M["weights"]
    Wt = (b[:, 0:1] * W[tris[tid, 0]] + b[:, 1:2] * W[tris[tid, 1]] + b[:, 2:3] * W[tris[tid, 2]]).astype(np.float16)
    np.savez(f"{OUT}/bake_{res}.npz", ys=ys.astype(np.int16 if res <= 32767 else np.int32), xs=xs.astype(np.int16),
             tid=tid, bary=b.astype(np.float32), P=P, N=N.astype(np.float32), T=T.astype(np.float32),
             B=B.astype(np.float32), texel=texel_cm[tid].astype(np.float32), W=Wt, res=res)
    print("done", time.time() - t0, "texels", len(ys), "median texel cm", np.median(texel_cm[tid]))


if __name__ == "__main__":
    bake(int(sys.argv[1]) if len(sys.argv) > 1 else 2048)
