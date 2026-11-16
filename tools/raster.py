"""Small numpy triangle rasterizers: UV-space baking and simple view rendering."""
import numpy as np


def raster_uv(uv_tris, W, H, attr_cb=None):
    """Rasterize triangles given in UV space (N,3,2) in [0,1].
    Returns tri_id (H,W) int32 (-1 empty) and barycentrics (H,W,3) float32.
    Pixel centers are sampled (conservative rasterization handled later by dilation)."""
    tri_id = np.full((H, W), -1, np.int32)
    bary = np.zeros((H, W, 3), np.float32)
    # UV v=0 is bottom in Unity/FBX, image row 0 is top -> flip v
    P = np.empty_like(uv_tris)
    P[..., 0] = uv_tris[..., 0] * W - 0.5
    P[..., 1] = (1.0 - uv_tris[..., 1]) * H - 0.5
    for t in range(len(P)):
        a, b, c = P[t]
        xmin = int(np.floor(min(a[0], b[0], c[0])))
        xmax = int(np.ceil(max(a[0], b[0], c[0])))
        ymin = int(np.floor(min(a[1], b[1], c[1])))
        ymax = int(np.ceil(max(a[1], b[1], c[1])))
        xmin = max(xmin, 0); ymin = max(ymin, 0)
        xmax = min(xmax, W - 1); ymax = min(ymax, H - 1)
        if xmax < xmin or ymax < ymin:
            continue
        xs = np.arange(xmin, xmax + 1)
        ys = np.arange(ymin, ymax + 1)
        X, Y = np.meshgrid(xs, ys)
        v0 = b - a
        v1 = c - a
        den = v0[0] * v1[1] - v1[0] * v0[1]
        if abs(den) < 1e-12:
            continue
        px = X - a[0]
        py = Y - a[1]
        l1 = (px * v1[1] - v1[0] * py) / den
        l2 = (v0[0] * py - px * v0[1]) / den
        l0 = 1 - l1 - l2
        eps = -1e-4
        m = (l0 >= eps) & (l1 >= eps) & (l2 >= eps)
        if not m.any():
            continue
        yy = Y[m]; xx = X[m]
        tri_id[yy, xx] = t
        bary[yy, xx, 0] = l0[m]
        bary[yy, xx, 1] = l1[m]
        bary[yy, xx, 2] = l2[m]
    return tri_id, bary


def render_view(verts, tris, W, H, view, scale, center, light=None, colors=None, uv=None, tex=None,
                normals=None, tri_uv=None, tri_n=None, shade_fn=None, bg=(245, 235, 235)):
    """Orthographic render. view: 3x3 rotation (rows = screen x, screen y(up), depth toward camera).
    verts in world space. tris (N,3) vertex index. Optional per-corner uv (N,3,2) + tex image for texturing,
    per-corner normals (N,3,3) for smooth shading. shade_fn(n_world, view_dir, albedo) -> rgb."""
    V = (verts - center) @ view.T
    sx = V[:, 0] * scale + W / 2
    sy = -V[:, 1] * scale + H / 2
    sz = V[:, 2]
    zbuf = np.full((H, W), -1e30, np.float32)
    img = np.zeros((H, W, 3), np.float32)
    img[:] = np.array(bg, np.float32) / 255.0
    th, tw = (tex.shape[0], tex.shape[1]) if tex is not None else (0, 0)
    for t in range(len(tris)):
        i0, i1, i2 = tris[t]
        ax, ay, az = sx[i0], sy[i0], sz[i0]
        bx, by, bz = sx[i1], sy[i1], sz[i1]
        cx, cy, cz = sx[i2], sy[i2], sz[i2]
        xmin = max(int(np.floor(min(ax, bx, cx))), 0)
        xmax = min(int(np.ceil(max(ax, bx, cx))), W - 1)
        ymin = max(int(np.floor(min(ay, by, cy))), 0)
        ymax = min(int(np.ceil(max(ay, by, cy))), H - 1)
        if xmax < xmin or ymax < ymin:
            continue
        den = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
        if abs(den) < 1e-12:
            continue
        xs = np.arange(xmin, xmax + 1) + 0.0
        ys = np.arange(ymin, ymax + 1) + 0.0
        X, Y = np.meshgrid(xs, ys)
        l1 = ((X - ax) * (cy - ay) - (cx - ax) * (Y - ay)) / den
        l2 = ((bx - ax) * (Y - ay) - (X - ax) * (by - ay)) / den
        l0 = 1 - l1 - l2
        m = (l0 >= -1e-5) & (l1 >= -1e-5) & (l2 >= -1e-5)
        if not m.any():
            continue
        z = l0 * az + l1 * bz + l2 * cz
        yy = Y[m].astype(int); xx = X[m].astype(int); zz = z[m]
        closer = zz > zbuf[yy, xx]
        if not closer.any():
            continue
        yy = yy[closer]; xx = xx[closer]; zz = zz[closer]
        L0 = l0[m][closer]; L1 = l1[m][closer]; L2 = l2[m][closer]
        zbuf[yy, xx] = zz
        if tri_n is not None:
            n = tri_n[t]
            nw = L0[:, None] * n[0] + L1[:, None] * n[1] + L2[:, None] * n[2]
            nw /= np.linalg.norm(nw, axis=1, keepdims=True) + 1e-12
        else:
            e1 = verts[i1] - verts[i0]; e2 = verts[i2] - verts[i0]
            fn = np.cross(e1, e2); fn /= np.linalg.norm(fn) + 1e-12
            nw = np.repeat(fn[None], len(yy), 0)
        if tex is not None and tri_uv is not None:
            u = L0 * tri_uv[t, 0, 0] + L1 * tri_uv[t, 1, 0] + L2 * tri_uv[t, 2, 0]
            v = L0 * tri_uv[t, 0, 1] + L1 * tri_uv[t, 1, 1] + L2 * tri_uv[t, 2, 1]
            px = np.clip((u * tw).astype(int), 0, tw - 1)
            py = np.clip(((1 - v) * th).astype(int), 0, th - 1)
            alb = tex[py, px, :3]
        elif colors is not None:
            alb = np.repeat(colors[t][None], len(yy), 0)
        else:
            alb = np.full((len(yy), 3), 0.7, np.float32)
        if shade_fn is not None:
            img[yy, xx] = shade_fn(nw, alb, yy, xx, t, L0, L1, L2)
        else:
            ld = np.array([0.3, 0.5, 0.8]); ld /= np.linalg.norm(ld)
            nv = nw @ view.T
            lam = np.clip(nv @ ld, 0, 1)
            img[yy, xx] = alb * (0.35 + 0.65 * lam[:, None])
    return np.clip(img, 0, 1), zbuf
