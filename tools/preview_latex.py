"""Renders the textured model with normal map + glossy vinyl shading for review."""
import numpy as np, cv2, sys
import model, raster

OUT = "/home/claude/work"
RES = int(sys.argv[1]) if len(sys.argv) > 1 else 2048
INFL = float(sys.argv[2]) if len(sys.argv) > 2 else 0.0
M = model.load(f"{OUT}/Basaultus_Pooltoy_v3.fbx")
v = M["verts"].copy(); tris = M["tris"]; tuv = M["tri_uv"]
tri_n = np.load(f"{OUT}/v3_tri_n.npy")
if INFL > 0:
    from inflate import vertex_normals
    d = np.load(f"{OUT}/inflate_delta.npy")
    vb = np.load(f"{OUT}/valve_mesh.npz")
    dv = np.zeros_like(v); dv[:len(d)] = d
    base = np.array(__import__("json").load(open(f"{OUT}/valve_info.json"))["base"])
    nb = np.argsort(np.linalg.norm(v[:len(d)] - base, axis=1))[:6]
    dv[len(d):] = d[nb].mean(0)
    v = v + INFL * dv
    vn = vertex_normals(v, tris)
    tri_n = vn[tris]
alb = cv2.imread(f"{OUT}/latex_basecolor_{RES}.png")[..., ::-1].astype(np.float32) / 255
nrm = cv2.imread(f"{OUT}/tex_normal_{RES}.png")[..., ::-1].astype(np.float32) / 255 * 2 - 1
msk = cv2.imread(f"{OUT}/latex_mask_{RES}.png", cv2.IMREAD_UNCHANGED).astype(np.float32) / 255
# per triangle tangent frames
p0, p1, p2 = v[tris[:, 0]], v[tris[:, 1]], v[tris[:, 2]]
e1 = p1 - p0; e2 = p2 - p0
du1 = tuv[:, 1] - tuv[:, 0]; du2 = tuv[:, 2] - tuv[:, 0]
det = du1[:, 0] * du2[:, 1] - du2[:, 0] * du1[:, 1]
det = np.where(np.abs(det) < 1e-14, 1e-14, det)
dPdu = (e1 * du2[:, 1:2] - e2 * du1[:, 1:2]) / det[:, None]
dPdv = (e2 * du1[:, 0:1] - e1 * du2[:, 0:1]) / det[:, None]


def srgb_to_lin(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lin_to_srgb(c):
    c = np.clip(c, 0, None)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def make_shade(R, use_normal=True):
    view = R[2]
    lights = [(np.array([0.35, 0.75, 0.55]), 1.0), (np.array([-0.6, 0.3, 0.4]), 0.35), (np.array([0.0, -0.4, -0.9]), 0.2)]
    def shade(nw, a_unused, yy, xx, t, L0, L1, L2):
        uv = L0[:, None] * tuv[t, 0] + L1[:, None] * tuv[t, 1] + L2[:, None] * tuv[t, 2]
        px = np.clip((uv[0] * RES if False else uv[:, 0] * RES).astype(int), 0, RES - 1)
        py = np.clip(((1 - uv[:, 1]) * RES).astype(int), 0, RES - 1)
        albedo = srgb_to_lin(alb[py, px])
        n = nw
        if use_normal:
            T = dPdu[t]; T = T - (T @ n.T).diagonal()[:, None] * n if False else T[None] - (n @ T)[:, None] * n
            T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-12
            Bv = dPdv[t]
            sgn = np.sign((np.cross(n, T) @ Bv))
            sgn[sgn == 0] = 1
            B = np.cross(n, T) * sgn[:, None]
            nt = nrm[py, px]
            n = nt[:, 0:1] * T + nt[:, 1:2] * B + nt[:, 2:3] * n
            n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12
        smooth = msk[py, px, 2] if msk.shape[2] == 4 else msk[py, px, 0]
        # cv2 loads BGRA: R channel (smoothness) is index 2
        ao = msk[py, px, 0]
        rough = np.clip(1 - smooth, 0.04, 1)
        shin = 2.0 / (rough ** 4) - 2
        vdir = view
        col = albedo * 0.18 * (0.6 + 0.4 * ao[:, None])
        for ld, inten in lights:
            ld = ld / np.linalg.norm(ld)
            ndl = np.clip(n @ ld, 0, 1)
            h = ld + vdir; h /= np.linalg.norm(h)
            ndh = np.clip(n @ h, 0, 1)
            spec = (shin + 2) / 8 * np.power(ndh, shin) * 0.05
            col = col + inten * (albedo * ndl[:, None] + (spec * ndl)[:, None])
        ndv = np.clip(n @ vdir, 0, 1)
        fres = 0.04 + 0.96 * (1 - ndv) ** 5
        env = 0.5 + 0.5 * n[:, 1]
        col = col + (fres * smooth * 0.55 * (0.4 + 0.6 * env))[:, None] * np.array([1.0, 0.95, 0.95])
        return lin_to_srgb(col)
    return shade


VIEWS = {
    "front": (np.array([[1, 0, 0], [0, 1, 0], [0, 0, 1.0]]), np.array([0, 127, 0.0]), 2.45, 1000, 680),
    "back": (np.array([[-1, 0, 0], [0, 1, 0], [0, 0, -1.0]]), np.array([0, 127, 0.0]), 2.45, 1000, 680),
    "sideL": (np.array([[0, 0, -1.0], [0, 1, 0], [1, 0, 0]]), np.array([0, 127, -205.0]), 2.0, 1180, 560),
    "head": (np.array([[0.62, 0, 0.78], [0, 1, 0], [-0.78, 0, 0.62]]), np.array([0, 226, 25.0]), 10.0, 900, 640),
    "headfront": (np.array([[1, 0, 0], [0, 1, 0], [0, 0, 1.0]]), np.array([0, 222, 25.0]), 9.0, 900, 600),
    "q34": (None, np.array([0, 140, -20.0]), 2.3, 1100, 760),
    "hand": (np.array([[0.3, 0, 0.95], [-0.2, 0.97, 0.06], [-0.93, -0.22, 0.29]]), np.array([170, 196, 0.0]), 11.0, 800, 520),
    "foot": (np.array([[0.85, 0, 0.53], [-0.1, 0.98, 0.16], [-0.52, -0.19, 0.83]]), np.array([38, 14, 25.0]), 9.0, 800, 520),
    "belly": (np.array([[0.94, 0, 0.34], [-0.06, 0.98, 0.17], [-0.33, -0.18, 0.93]]), np.array([5, 150, 40.0]), 7.0, 800, 600),
}
a = np.radians(-38); b = np.radians(12)
Ry = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
Rx = np.array([[1, 0, 0], [0, np.cos(b), -np.sin(b)], [0, np.sin(b), np.cos(b)]])
a2 = np.radians(150); b2 = np.radians(25)
Ry2 = np.array([[np.cos(a2), 0, np.sin(a2)], [0, 1, 0], [-np.sin(a2), 0, np.cos(a2)]])
Rx2 = np.array([[1, 0, 0], [0, np.cos(b2), -np.sin(b2)], [0, np.sin(b2), np.cos(b2)]])
VIEWS["hornback"] = (Rx2 @ Ry2, np.array([0, 240, 38.0]), 16.0, 800, 520)
VIEWS["q34"] = (Rx @ Ry, VIEWS["q34"][1], VIEWS["q34"][2], VIEWS["q34"][3], VIEWS["q34"][4])

if __name__ == "__main__":
    which = sys.argv[3].split(",") if len(sys.argv) > 3 else list(VIEWS)
    for nm in which:
        R, ctr, sc, W, H = VIEWS[nm]
        R = R / np.linalg.norm(R, axis=1, keepdims=True)
        img, _ = raster.render_view(v, tris, W, H, R, sc, ctr, tri_n=tri_n, shade_fn=make_shade(R),
                                    colors=np.zeros((len(tris), 3)), bg=(242, 232, 232))
        suffix = f"_infl{int(INFL*100)}" if INFL > 0 else ""
        cv2.imwrite(f"{OUT}/latexprev_{nm}{suffix}.png", (img[..., ::-1] * 255).astype(np.uint8))
        print("rendered", nm)
