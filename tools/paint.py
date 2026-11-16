"""Procedural pooltoy texture painter: albedo, tangent-space seam normals, mask maps (UV-space, from 3D)."""
import numpy as np, json, sys, time, cv2
from scipy import ndimage
import model, raster

OUT = "/home/claude/work"
RES = int(sys.argv[1]) if len(sys.argv) > 1 else 2048
GROUPS = ["head", "headback", "neck", "torso", "pec", "shoulder", "upperarm", "forearm", "hand", "finger",
          "thigh", "shin", "foot", "toe", "heel", "tail", "valve"]
GI = {g: i for i, g in enumerate(GROUPS)}
BIG = 1e3


def srgb(c):
    return np.array(c, np.float32) / 255.0


COL = {
    "body": srgb((112, 100, 97)), "light": srgb((200, 184, 180)), "orange": srgb((246, 108, 16)),
    "spike": srgb((47, 40, 39)), "claw": srgb((208, 192, 188)), "ring": srgb((31, 27, 26)),
    "teeth": srgb((239, 233, 230)), "ink": srgb((20, 16, 16)), "iris": srgb((255, 124, 14)),
    "iris_dark": srgb((214, 82, 8)), "sclera": srgb((250, 236, 214)), "pupil": srgb((14, 10, 10)),
    "hl": srgb((255, 252, 248)), "valve_flange": srgb((216, 209, 206)), "valve_plug": srgb((238, 234, 231)),
    "mouth": srgb((60, 30, 30)), "lip": srgb((58, 54, 53)), "teeth_sheet": srgb((226, 218, 212)), "iris_light": srgb((255, 168, 72)),
}
SMOOTH = {"body": 0.80, "light": 0.80, "orange": 0.82, "spike": 0.85, "claw": 0.80, "ring": 0.82,
          "teeth": 0.78, "ink": 0.80, "eye": 0.88, "valve": 0.72}


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ data
t0 = time.time()
D = np.load(f"{OUT}/bake3_{RES}.npz")
ys, xs, tid = D["ys"], D["xs"], D["tid"]
P = D["P"].astype(np.float64); N = D["N"].astype(np.float64); T = D["T"].astype(np.float64); B = D["B"].astype(np.float64)
TEX = D["texel"].astype(np.float64); G = D["G"].astype(np.float32)
FSEAM = D["fseam"].astype(np.float64); GSEAM = D["gseam"].astype(np.float64)
AO = D["ao"].astype(np.float64); GPEC = D["gpec"].astype(np.float64)
HNAR = D["Hnar"].astype(np.float64); HWIDE = D["Hwide"].astype(np.float64); GH = D["gH"].astype(np.float64)
GTOR = D["gtorso"].astype(np.float64)
n_body_t = int(D["n_body_t"])
NT = len(P)
IS_VALVE = tid >= n_body_t
print("texels", NT, "valve texels", IS_VALVE.sum())

def g(name):
    return G[:, GI[name]]

reg = json.load(open(f"{OUT}/registration.json"))
hreg = json.load(open(f"{OUT}/head_registration.json"))
FS = np.load(f"{OUT}/front_sdf.npz")
tp = np.load(f"{OUT}/tail_profile.npz")
OP = np.load(f"{OUT}/opened.npz")
DIG = json.load(open(f"{OUT}/digits.json"))
VALVE = json.load(open(f"{OUT}/valve_info.json"))
M3 = model.load(f"{OUT}/Basaultus_Pooltoy_v3.fbx")
V3 = M3["verts"]; TR3 = M3["tris"]
TR_BODY = TR3[(TR3 < 25904).all(1)]


# ------------------------------------------------------------------ helpers
def bilinear(img, x, y):
    H, W = img.shape[:2]
    x = np.clip(x, 0, W - 1.001); y = np.clip(y, 0, H - 1.001)
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int)
    fx = x - x0; fy = y - y0
    return (img[y0, x0] * (1 - fx) * (1 - fy) + img[y0, x0 + 1] * fx * (1 - fy)
            + img[y0 + 1, x0] * (1 - fx) * fy + img[y0 + 1, x0 + 1] * fx * fy)


def grad3(fun, Pc, eps=0.12):
    gx = (fun(Pc + [eps, 0, 0]) - fun(Pc - [eps, 0, 0])) / (2 * eps)
    gy = (fun(Pc + [0, eps, 0]) - fun(Pc - [0, eps, 0])) / (2 * eps)
    gz = (fun(Pc + [0, 0, eps]) - fun(Pc - [0, 0, eps])) / (2 * eps)
    return np.stack([gx, gy, gz], 1)


def surf_norm(d, gr, Nc):
    """Normalize a field to surface distance using its tangential gradient."""
    gt = gr - (gr * Nc).sum(1, keepdims=True) * Nc
    m = np.linalg.norm(gt, axis=1)
    m = np.maximum(m, 0.15)
    return d / m, gt / m[:, None]


def depth_buffer(verts, tris, R, s, tx, ty, W, H, mirror=False):
    vv = verts.copy()
    if mirror:
        vv[:, 0] = -vv[:, 0]
    R = np.array(R)
    cu = (W / 2 - tx) / s
    cv = (ty - H / 2) / s
    center = cu * R[0] + cv * R[1]
    _, zb = raster.render_view(vv, tris, W, H, R, s, center, colors=np.zeros((len(tris), 3)))
    return zb


def project(Pc, R, s, tx, ty, mirror=False):
    Q = Pc.copy()
    if mirror:
        Q[:, 0] = -Q[:, 0]
    R = np.array(R)
    u = Q @ R[0]; v = Q @ R[1]; w = Q @ R[2]
    return s * u + tx, -s * v + ty, w


# ------------------------------------------------------------------ region SDFs (negative inside)
def d_tail_spike(Pc):
    z = Pc[:, 2]
    hw = np.interp(z, tp["zb"], tp["mx"]); yc = np.interp(z, tp["zb"], tp["yc"]); yb = np.interp(z, tp["zb"], tp["ybot"])
    hh = np.maximum(yc - yb, 3.0)
    e = np.sqrt((Pc[:, 0] / np.maximum(hw, 2)) ** 2 + ((Pc[:, 1] - yc) / hh) ** 2)
    d = (1.035 - e) * np.minimum(hw, hh)
    return np.where(Pc[:, 1] > yc + 0.3 * hh, d, BIG)


def d_protrusion(Pc):
    q = (Pc - OP["lo"]) / OP["vs"]
    der = ndimage.map_coordinates(OP["d_er"], q.T, order=1, mode="nearest")
    prot = der - OP["rho"]
    return 1.3 - prot


def spike_sdf(idx):
    Pc = P[idx]; Gc = G[idx]
    tailw = Gc[:, GI["tail"]]
    is_tail = (tailw > 0.5) & (Pc[:, 2] < -42)
    d = np.full(len(idx), BIG); gr = np.zeros((len(idx), 3))
    if is_tail.any():
        q = Pc[is_tail]
        d[is_tail] = d_tail_spike(q); gr[is_tail] = grad3(d_tail_spike, q)
    other = ~is_tail & ((Gc[:, GI["headback"]] + Gc[:, GI["neck"]] + Gc[:, GI["torso"]] + Gc[:, GI["shoulder"]] + Gc[:, GI["head"]] + tailw) > 0.5)
    # exclusions: horn (head front), crotch, front of torso
    other &= ~((Pc[:, 1] > 236) & (Pc[:, 2] > 36))
    other &= ~((Pc[:, 2] > -5) & (Pc[:, 1] < 200))
    other &= ~((Gc[:, GI["head"]] > 0.5) & (Pc[:, 2] > 14))
    if other.any():
        q = Pc[other]
        d[other] = d_protrusion(q); gr[other] = grad3(d_protrusion, q, eps=0.4)
    return d, gr


def digit_sdfs(idx):
    Pc = P[idx]; Gc = G[idx]
    dc = np.full(len(idx), BIG); dr = np.full(len(idx), BIG); dl = np.full(len(idx), BIG)
    ac = np.zeros((len(idx), 3)); ar = np.zeros((len(idx), 3)); al = np.zeros((len(idx), 3))
    for dg in DIG:
        tip = np.array(dg["tip"]); a = np.array(dg["axis"])
        if dg["kind"] == "hand":
            L, w, Rc, lw = 10.2, 2.8, 6.5, 0.55
            gm = (Gc[:, GI["finger"]] + Gc[:, GI["hand"]]) > 0.5
        elif dg["kind"] == "toe":
            L, w, Rc, lw = 13.8, 3.5, 11.5, 0.65
            gm = (Gc[:, GI["toe"]] + Gc[:, GI["foot"]]) > 0.5
        else:
            L, w, Rc, lw = 3.2, 2.6, 11.0, 0.6
            gm = (Gc[:, GI["heel"]] + Gc[:, GI["foot"]]) > 0.3
        dd = Pc - tip
        s = dd @ a
        rad = np.linalg.norm(dd - s[:, None] * a, axis=1)
        m = gm & (rad < Rc) & (s > -1.5) & (s < L + w + 4)
        if not m.any():
            continue
        sm = s[m]
        c = sm - L
        r = np.abs(sm - (L + w / 2)) - w / 2
        l = np.abs(sm - (L + w - lw / 2 - 0.15)) - lw / 2
        for arr, val, agr, sgnv in ((dc, c, ac, None), (dr, r, ar, L + w / 2), (dl, l, al, L + w - lw / 2 - 0.15)):
            better = val < arr[m]
            sub = np.where(m)[0][better]
            arr[sub] = val[better]
            if sgnv is None:
                agr[sub] = a
            else:
                agr[sub] = np.sign(sm[better] - sgnv)[:, None] * a
    return (dc, ac), (dr, ar), (dl, al)


def front_sdf_sample(img, Pc):
    s, tx, ty = float(FS["s"]), float(FS["tx"]), float(FS["ty"])
    x = s * Pc[:, 0] + tx; y = -s * Pc[:, 1] + ty
    d = bilinear(img, x, y)
    gx = (bilinear(img, x + 1, y) - bilinear(img, x - 1, y)) / 2 * s
    gy = -(bilinear(img, x, y + 1) - bilinear(img, x, y - 1)) / 2 * s
    return d, np.stack([gx, gy, np.zeros_like(gx)], 1)


# front visibility buffer (body registration)
fr = reg["front"]
FIMG = cv2.imread(f"/mnt/user-data/uploads/{fr['file']}-image.png")
ZF = depth_buffer(V3, TR_BODY, fr["R"], fr["s"], fr["tx"], fr["ty"], FIMG.shape[1], FIMG.shape[0])


def front_visible(Pc, tol=24.0):
    x, y, w = project(Pc, fr["R"], fr["s"], fr["tx"], fr["ty"])
    zb = bilinear(ZF, x, y)
    return w > zb - tol


FA_HEAD = np.array(M3["bone_pos"]["forearm.L"]); FA_TAIL = np.array(M3["bone_pos"]["hand.L"])


def arm_band_sdf(Pc):
    out = np.full(len(Pc), BIG)
    for sx in (1, -1):
        h = FA_HEAD * [sx, 1, 1]; tl = FA_TAIL * [sx, 1, 1]
        a = (tl - h) / np.linalg.norm(tl - h)
        t = (Pc - h) @ a
        side = (Pc[:, 0] * sx) > 60
        for c, w in ((12.6, 10.2), (40.8, 8.6)):
            d = np.abs(t - c) - w / 2
            out = np.where(side, np.minimum(out, d), out)
    return out


STRIPES = [(-62.25, 17.1), (-112.85, 18.1), (-164.05, 17.5), (-215.75, 17.7), (-267.45, 17.5),
           (-318.25, 16.7), (-366.6, 15.2), (-411.35, 13.9), (-448.7, 11.0)]


def tail_stripe_sdf(Pc):
    z = Pc[:, 2]
    d = np.full(len(Pc), BIG)
    for c, w in STRIPES:
        d = np.minimum(d, np.abs(z - c) - w / 2)
    return np.where(z < -38, d, BIG)


def back_valley_sdf(Pc):
    y = Pc[:, 1]
    w = 5.5 + 6.5 * smoothstep(182, 226, y)
    d = np.maximum(np.abs(Pc[:, 0]) - w, np.maximum(178 - y, y - 242))
    return np.where(Pc[:, 2] < 6, d, BIG)


def abs_sdf(Pc):
    y = Pc[:, 1]
    yk = np.array([112, 116, 118, 124, 132, 145, 160, 172, 176])
    wk = np.array([-2, 0, 3.0, 9.0, 15.0, 19.0, 22.0, 24.0, 24.0])
    w = np.interp(y, yk, wk)
    d = np.maximum(np.abs(Pc[:, 0]) - w, y - 174)
    return np.where(Pc[:, 2] > 12, d, BIG)


# ---- head projection
HP = {}
for name in ("side_R", "front"):
    r = hreg[name]
    img = cv2.imread(f"/mnt/user-data/uploads/{r['file']}-image.png")
    Hh, Ww = img.shape[:2]
    HP[name] = {"r": r, "p": np.load(f"{OUT}/head_orange_{name}.npy"),
                "zb": depth_buffer(V3, TR_BODY, r["R"], r["s"], r["tx"], r["ty"], Ww, Hh)}
HP["side_Rm"] = dict(HP["side_R"])
r = hreg["side_R"]
img = cv2.imread(f"/mnt/user-data/uploads/{r['file']}-image.png")
HP["side_Rm"]["zb"] = depth_buffer(V3, TR_BODY, r["R"], r["s"], r["tx"], r["ty"], img.shape[1], img.shape[0], mirror=True)


def head_weights(Pc, Nc):
    ws = {}
    for key, mirror in (("side_R", False), ("side_Rm", True), ("front", False)):
        h = HP[key]; r = h["r"]
        x, y, w = project(Pc, r["R"], r["s"], r["tx"], r["ty"], mirror)
        zb = bilinear(h["zb"], x, y)
        vis = (w > zb - 1.2).astype(float)
        Nm = Nc.copy()
        if mirror:
            Nm[:, 0] = -Nm[:, 0]
        facing = np.clip(Nm @ np.array(r["R"])[2], 0, 1) ** 2
        if key == "side_R":
            facing = facing * (Pc[:, 0] < 1.5)
        if key == "side_Rm":
            facing = facing * (Pc[:, 0] > -1.5)
        ws[key] = facing * vis
    return ws


def head_orange_p(Pc, ws):
    num = np.zeros(len(Pc)); den = np.full(len(Pc), 1e-4)
    for key, mirror in (("side_R", False), ("side_Rm", True), ("front", False)):
        h = HP[key]; r = h["r"]
        x, y, _ = project(Pc, r["R"], r["s"], r["tx"], r["ty"], mirror)
        num += ws[key] * bilinear(h["p"], x, y)
        den += ws[key]
    return num / den, den


# ---- face from the design sheet (warped onto the registered renders)
FSH = {nm: dict(np.load(f"{OUT}/face_sheet_{nm}.npz")) for nm in ("side_R", "front")}


def sheet_sample(nm, key, x, y):
    d = FSH[nm]; x0, y0 = d["box"][0], d["box"][1]; ss = int(d["ss"])
    img = d[key]
    X = (x - x0) * ss; Y = (y - y0) * ss
    Hh, Ww = img.shape[:2]
    inside = (X >= 0) & (Y >= 0) & (X < Ww - 1) & (Y < Hh - 1)
    if img.ndim == 3:
        out = np.stack([bilinear(img[..., c], X, Y) for c in range(img.shape[2])], 1)
        out[~inside] = 0
    else:
        out = bilinear(img, X, Y); out[~inside] = 0
    return out


def sheet_fields(Pc, ws):
    keys = ("band", "mouth_ink", "lip", "eye", "orange", "cover")
    acc = {k: np.zeros(len(Pc)) for k in keys}
    rgb = np.zeros((len(Pc), 3)); den = np.full(len(Pc), 1e-4)
    for key, nm, mirror in (("side_R", "side_R", False), ("side_Rm", "side_R", True), ("front", "front", False)):
        r = HP[key]["r"]
        x, y, _ = project(Pc, r["R"], r["s"], r["tx"], r["ty"], mirror)
        w = ws[key] ** 2
        for k in keys:
            acc[k] += w * sheet_sample(nm, k, x, y)
        rgb += w[:, None] * sheet_sample(nm, "eye_rgb", x, y)
        den += w
    for k in keys:
        acc[k] /= den
    return acc, rgb / den[:, None], den


# ---- face (procedural, legacy)
def snap(p):
    i = np.argmin(np.linalg.norm(V3[:25904] - p, axis=1))
    return V3[i]


EYE_C = {s: snap(np.array([s * 11.3, 236.4, 34.5])) for s in (1, -1)}


def eye_fields(Pc, Nc):
    """Returns dict of SDFs for eye parts (cm, negative inside)."""
    out = {k: np.full(len(Pc), BIG) for k in ("eye", "iris", "pupil", "hl", "brow", "sclera_back")}
    for s in (1, -1):
        E = EYE_C[s]
        nE = E / 1.0
        # local frame from the averaged normal at the eye
        m = np.linalg.norm(V3[:25904] - E, axis=1) < 3.0
        nn = np.array([s * 0.75, 0.25, 0.6]); nn /= np.linalg.norm(nn)
        a = np.array([0, 0, 1.0]) - nn * nn[2]; a /= np.linalg.norm(a)
        b = np.cross(nn, a) * s
        if b[1] < 0:
            b = -b
        dd = Pc - E
        al = dd @ a; be = dd @ b; hn = dd @ nn
        near = (np.abs(hn) < 4.0) & (Pc[:, 0] * s > 2)
        L, Hh = 2.75, 1.5
        t = np.clip(np.abs(al) / L, 0, 1)
        half = Hh * np.power(np.maximum(1 - t ** 2, 0), 0.62)
        brow = Hh * 0.62 - 0.36 * al
        d_eye = np.maximum(np.abs(be) - half, be - brow)
        d_eye = np.maximum(d_eye, np.abs(al) - L)
        d_iris = np.hypot(al - 0.45, be + 0.05) - 1.28
        d_pup = np.hypot((al - 0.62) / 0.8, be + 0.05) * 0.8 - 0.52
        d_hl = np.hypot(al - 0.12, be - 0.5) - 0.27
        d_brow = np.maximum(np.abs(be - (brow + 0.32)) - 0.34, np.abs(al + 0.1) - (L + 0.15))
        for k, v in (("eye", d_eye), ("iris", d_iris), ("pupil", d_pup), ("hl", d_hl), ("brow", d_brow)):
            out[k] = np.where(near, np.minimum(out[k], v), out[k])
    return out


# mouth: cylindrical angle around the snout
def mouth_fields(Pc):
    x, y, z = Pc[:, 0], Pc[:, 1], Pc[:, 2]
    phi = np.degrees(np.arctan2(np.abs(x), z - 30.0))
    pk = np.array([0, 40, 70, 90, 105, 116, 122])
    hi = np.interp(phi, pk, [229.7, 229.9, 230.4, 231.0, 231.9, 232.6, 232.2])
    lo = np.interp(phi, pk, [224.5, 224.7, 225.1, 225.8, 226.7, 227.9, 230.6])
    r = np.hypot(x, z - 30.0)
    arc = np.radians(phi) * np.clip(r, 8, 22)
    mid = (hi + lo) / 2; hh = (hi - lo) / 2
    d_band = np.maximum(np.abs(y - mid) - hh, phi - 121.0)
    period = 5.0
    ph = (arc / period) % 1.0
    tri = 1 - 4 * np.abs(ph - 0.5)            # -1..1
    zig = mid + 0.62 * hh * tri
    slope = 4 * 0.62 * hh / period
    d_zig = np.abs(y - zig) / np.sqrt(1 + slope ** 2) - 0.17
    head = (y > 220) & (y < 236) & (z > 18)
    return np.where(head, d_band, BIG), np.where(head, d_zig, BIG)


def nostril_sdf(Pc, Nc):
    d = np.full(len(Pc), BIG)
    for cx in (-0.55 - 2.95, -0.55 + 2.95):
        dd = np.hypot((Pc[:, 0] - cx) / 0.62, (Pc[:, 1] - 233.4) / 1.65) - 1.0
        d = np.minimum(d, dd * 0.62)
    return np.where((Pc[:, 2] > 46) & (Nc[:, 2] > 0.2), d, BIG)


def horn_sdf(Pc):
    # horn = thin protrusion on the head top-front
    q = (Pc - OP["lo"]) / OP["vs"]
    der = ndimage.map_coordinates(OP["d_er"], q.T, order=1, mode="nearest")
    prot = der - OP["rho"]
    d = 0.5 - prot
    return np.where((Pc[:, 1] > 236.5) & (Pc[:, 2] > 37), d, BIG)



# ---- printed face layout (vector shapes in a chart wrapped around the snout)
# upper lip line: rises steeply toward the back so the grin gets bigger along the face (like the sheet)
TOP_PHI = np.array([0, 20, 40, 60, 75, 88, 98, 106, 118])
TOP_Y = np.array([224.4, 225.6, 227.3, 229.0, 230.5, 232.0, 233.4, 234.6, 235.6])
_JT = json.load(open(f"{OUT}/jaw_table.json"))
JAW_PHI = np.array(_JT["phi"]); JAW_Y = np.array(_JT["y"])               # traced jaw edge of the mesh
JAW_Y = np.where(JAW_PHI > 96, np.interp(96, JAW_PHI, JAW_Y), JAW_Y)
JAW_OFF = 1.6                                                            # grin bottom sits this far above the jaw edge
PHI_END = 125.0                                                          # safety cut far behind the face


def grin_bot(phi):
    return np.interp(phi, JAW_PHI, JAW_Y) + JAW_OFF


def grin_top(phi):
    return np.interp(phi, TOP_PHI, TOP_Y)


# back edge of the grin: a diagonal in the side view, top corner further back (under the back of the eye),
# bottom corner further forward on the jaw line; the orange cheek crescent hugs it
BACK_T = np.array([25.0, float(grin_top(102.0))])                 # (z, y)
BACK_B = np.array([29.2, float(grin_bot(86.0))])
_BU = (BACK_B - BACK_T) / np.linalg.norm(BACK_B - BACK_T)
_BN = np.array([-_BU[1], _BU[0]])
if _BN[0] > 0:
    _BN = -_BN                                                     # normal points backward (-z) = outside the grin
_BL = float(np.linalg.norm(BACK_B - BACK_T))


def back_coords(y, z):
    dz = z - BACK_T[0]; dy = y - BACK_T[1]
    e = dz * _BN[0] + dy * _BN[1]                                   # cm behind the diagonal (positive = outside)
    t = (dz * _BU[0] + dy * _BU[1]) / _BL                           # 0 at the top corner, 1 at the bottom corner
    return e, t


# tooth spacing follows the band height so teeth grow toward the back like the sheet
_PH = np.linspace(0, 125, 2501)
_HH = np.maximum(grin_top(_PH) - grin_bot(_PH), 3.0)
_PER = np.clip(0.56 * _HH, 3.6, 6.8)
_PHASE = np.concatenate([[0], np.cumsum(np.radians(np.diff(_PH)) * 15.0 / _PER[1:])])


def _eye_frame(E, sgn):
    fnrm = np.cross(V3[TR_BODY[:, 1]] - V3[TR_BODY[:, 0]], V3[TR_BODY[:, 2]] - V3[TR_BODY[:, 0]])
    fc = V3[TR_BODY].mean(1)
    sel = np.linalg.norm(fc - E, axis=1) < 3.5
    nn = fnrm[sel].sum(0); nn /= np.linalg.norm(nn)
    if nn[0] * sgn < 0:
        nn = -nn
    a = np.array([0, -0.30, 1.0]); a = a - nn * (a @ nn); a /= np.linalg.norm(a)
    b = np.cross(nn, a)
    if b[1] < 0:
        b = -b
    return nn, a, b


EYE_CTR = {s: snap(np.array([s * 10.4, 234.4, 34.6])) for s in (1, -1)}
EYE_FR = {s: _eye_frame(EYE_CTR[s], s) for s in (1, -1)}


def cheek_zone(Pc):
    """Smooth mask around the cheek crescent where the projected orange is replaced by the clean shape."""
    x, y, z = Pc[:, 0], Pc[:, 1], Pc[:, 2]
    e, t = back_coords(y, z)
    m = smoothstep(-2.2, -0.8, e) * (1 - smoothstep(4.8, 6.2, e))
    m *= smoothstep(-0.55, -0.35, t) * (1 - smoothstep(1.25, 1.45, t))
    return m * (z > 12) * (y > 208) * (np.abs(x) > 4)


def face_layout(Pc, Nc):
    x, y, z = Pc[:, 0], Pc[:, 1], Pc[:, 2]
    rr = np.hypot(x, z - 28.0)
    phi = np.degrees(np.arctan2(np.abs(x), z - 28.0))
    top = grin_top(phi); bot = grin_bot(phi)
    cm_per_deg = np.radians(1.0) * np.clip(rr, 6, 24)
    e_back, t_back = back_coords(y, z)
    e_back = np.where(np.abs(x) > 3.0, e_back, -BIG)                # the diagonal only exists on the sides
    e1 = np.maximum(y - top, bot - y)
    e2 = np.maximum(e_back, (phi - PHI_END) * cm_per_deg)
    rc = 0.5
    q1 = e1 + rc; q2 = e2 + rc
    d_band = np.hypot(np.maximum(q1, 0), np.maximum(q2, 0)) + np.minimum(np.maximum(q1, q2), 0) - rc
    h = np.maximum(top - bot, 0.01); mid = (top + bot) / 2
    phase = np.interp(phi, _PH, _PHASE)
    ph = phase % 1.0
    tri = 1 - 4 * np.abs(ph - 0.5)                       # -1 at upper-tooth tips, +1 at lower-tooth tips
    amp = 0.40 * h
    zig = mid + amp * tri
    per = np.interp(phi, _PH, _PER)
    slope = 4 * amp / per
    d_zig = np.abs(y - zig) / np.sqrt(1 + slope ** 2) - 0.115
    d_shade = np.maximum(np.maximum(d_band, (y - zig)), -(y - (bot + 0.22 * h)))
    lip_up = np.maximum(np.maximum(y - (top + 1.35), (top + 0.05) - y), e2 + 1.2)
    inside = (y > 210) & (y < 240) & (z > 14)
    # orange cheek crescent hugging the diagonal back edge, pointed at both ends, fullest in the middle
    tt = np.clip(t_back, 0, 1)
    env = smoothstep(-0.26, 0.04, t_back) * (1 - smoothstep(0.96, 1.16, t_back))
    w = (1.0 + 2.5 * np.sin(np.pi * tt)) * env
    d_cheek = np.maximum(-e_back - 0.02, e_back - w)
    d_cheek = np.where(w > 0.05, d_cheek, BIG)
    d_cheek = np.where(np.abs(x) > 3.0, d_cheek, BIG)
    out = {"band": np.where(inside, d_band, BIG), "zig": np.where(inside, d_zig, BIG),
           "cheek": np.where(inside | (y > 208), d_cheek, BIG),
           "tooth_shade": np.where(inside, d_shade, BIG),
           "lip_upper": np.where(inside & (phi < PHI_END), lip_up, BIG)}
    for k in ("eye", "iris", "iris_in", "pupil", "glint", "glint2", "lid"):
        out[k] = np.full(len(Pc), BIG)
    for sgn in (1, -1):
        E = EYE_CTR[sgn]; nn, a, b = EYE_FR[sgn]
        dd = Pc - E
        al = dd @ a; be = dd @ b; hn = dd @ nn
        near = (np.abs(hn) < 5.5) & (x * sgn > 1.5)
        L, H = 5.0, 2.75
        t = np.clip(np.abs(al) / L, 0, 1)
        lower = -H * np.power(np.maximum(1 - t ** 2, 0), 0.5)               # round lower lid
        upper = H * 0.55 - 0.34 * al                                         # straight, angry brow line
        upper = np.minimum(upper, H * 1.05 * np.power(np.maximum(1 - t ** 2, 0), 0.3) + 0.25)
        d_eye = np.maximum(np.maximum(lower - be, be - upper), np.abs(al) - L)
        ic = (1.15, -0.25)
        d_iris = np.hypot(al - ic[0], be - ic[1]) - 2.45
        d_iris_in = np.hypot(al - ic[0] + 0.2, be - ic[1] - 0.2) - 1.45
        d_pup = np.hypot((al - (ic[0] + 1.0)) / 0.5, (be - ic[1] + 0.05) / 1.6) * 0.5 - 0.5
        d_glint = np.hypot((al - (ic[0] - 0.95)) / 1.25, (be - (ic[1] + 0.95)) / 0.85) * 0.85 - 0.62
        d_glint2 = np.hypot(al - (ic[0] + 0.45), be - (ic[1] - 1.35)) - 0.22
        lid_w = 0.45 + 0.35 * (1 - np.clip(np.abs(al + 0.8) / (L + 1.2), 0, 1))
        d_lid = np.maximum(np.abs(be - (upper + lid_w * 0.5)) - lid_w * 0.72, np.maximum(-al - (L + 1.4), al - (L - 0.1)))
        for k, v in (("eye", d_eye), ("iris", d_iris), ("iris_in", d_iris_in), ("pupil", d_pup), ("glint", d_glint), ("glint2", d_glint2), ("lid", d_lid)):
            out[k] = np.where(near, np.minimum(out[k], v), out[k])
    return out

# ------------------------------------------------------------------ main loop (chunked)
albedo = np.zeros((NT, 3), np.float32)
smooth = np.zeros(NT, np.float32)
grad_h = np.zeros((NT, 3), np.float32)        # tangential gradient of the height field
seam_mask = np.zeros(NT, np.float32)
rng = np.random.default_rng(11)
PH = rng.uniform(0, 2 * np.pi, 8)

import os
FACE_ONLY = os.environ.get("FACE_ONLY") == "1"
HEAD_ONLY = os.environ.get("HEAD_ONLY") == "1"      # rebuild the head's normal + mask only (base color untouched)
BACK_ONLY = os.environ.get("BACK_ONLY") == "1"      # repaint neck / back of head / upper back with the clean mane pattern
W_HEAD = (G[:, GI["head"]] + G[:, GI["headback"]]).astype(np.float64)
if BACK_ONLY:
    MF = np.load(f"{OUT}/mane_field_{RES}.npz")
    MF_D = MF["d"].astype(np.float64); MF_DIR = MF["dir"].astype(np.float64); MF_Z = MF["zone"].astype(np.float64)
    SEL = np.where(MF_Z > 0.002)[0]
elif HEAD_ONLY:
    SEL = np.where(W_HEAD > 0.2)[0]
elif FACE_ONLY:
    SEL = np.where((P[:, 1] > 200) & (P[:, 2] > -5) & (np.abs(P[:, 0]) < 40))[0]
else:
    SEL = np.arange(NT)
if HEAD_ONLY or BACK_ONLY:
    SF = np.load(f"{OUT}/spike_field_{RES}.npz")
    SF_M = SF["m"].astype(np.float64); SF_G = SF["grad"].astype(np.float64)


def spike_seg_sdf(idx):
    """Signed distance (cm, negative inside) to the crease-aligned spike boundary, plus its outward direction."""
    mm = SF_M[idx]; gg = SF_G[idx]
    gm = np.linalg.norm(gg, axis=1)
    d = np.where(gm > 1e-4, (0.5 - mm) / np.maximum(gm, 1e-4), np.where(mm > 0.5, -5.0, 5.0))
    d = np.clip(d, -5.0, 5.0)
    dirv = np.where((gm > 1e-4)[:, None], -gg / np.maximum(gm, 1e-4)[:, None], 0.0)
    return d, dirv
CH = 400000
for c0 in range(0, len(SEL), CH):
    idx = SEL[c0:c0 + CH]
    Pc = P[idx]; Nc = N[idx]; Gc = G[idx]; tex = TEX[idx]
    n = len(idx)
    col = np.repeat(COL["body"][None], n, 0)
    sm = np.full(n, SMOOTH["body"])
    regions = []      # (name, d_surf, dir, color, smooth, seam?)

    def add(name, d, gr, color, smv, seam=True, mask=None, normalize=True):
        if mask is not None:
            d = np.where(mask, d, BIG)
        if normalize:
            ds, dirv = surf_norm(d, gr, Nc)
        else:
            ds, dirv = d, gr
        regions.append((name, ds, dirv, color, smv, seam))

    front = (Gc[:, GI["torso"]] + Gc[:, GI["pec"]] + Gc[:, GI["shoulder"]] + Gc[:, GI["neck"]]) > 0.5
    fvis = front_visible(Pc)
    # light panels: pecs (bone weight) + abs shape
    pw = Gc[:, GI["pec"]].astype(np.float64)
    d_pec = (0.5 - pw) / np.maximum(np.linalg.norm(GPEC[idx], axis=1), 1e-3)
    d_pec = np.where(Pc[:, 2] > 8, np.clip(d_pec, -50, 50), BIG)
    gpec = -GPEC[idx] / np.maximum(np.linalg.norm(GPEC[idx], axis=1), 1e-3)[:, None]
    d_ab = abs_sdf(Pc); g_ab = grad3(abs_sdf, Pc)
    tw = (Gc[:, GI["torso"]] + Gc[:, GI["pec"]]).astype(np.float64)
    gtn = np.maximum(np.linalg.norm(GTOR[idx], axis=1), 1e-3)
    d_tor = np.clip((0.5 - tw) / gtn, -50, 50)
    d_ab = np.where(Nc[:, 2] > -0.35, np.maximum(d_ab, d_tor), BIG)
    g_ab = np.where((d_tor > abs_sdf(Pc))[:, None], -GTOR[idx] / gtn[:, None], g_ab)
    use_pec = d_pec < d_ab
    d_light = np.where(use_pec, d_pec, d_ab)
    g_light = np.where(use_pec[:, None], gpec, g_ab)
    add("light", d_light, g_light, COL["light"], SMOOTH["light"], normalize=False)
    # orange body markings
    d_ch, g_ch = front_sdf_sample(FS["chest"], Pc)
    add("chest", d_ch, g_ch, COL["orange"], SMOOTH["orange"], mask=front & fvis)
    thighm = (Gc[:, GI["thigh"]] + Gc[:, GI["torso"]]) > 0.5
    d_th, g_th = front_sdf_sample(FS["thigh"], Pc)
    backside = Nc[:, 2] < 0.05
    add("chevron", d_th, g_th, COL["orange"], SMOOTH["orange"], mask=thighm & ((fvis & (Nc[:, 2] > -0.3)) | backside) & (Pc[:, 1] < 125))
    armm = (Gc[:, GI["forearm"]] + Gc[:, GI["hand"]] + Gc[:, GI["upperarm"]]) > 0.5
    add("armband", arm_band_sdf(Pc), grad3(arm_band_sdf, Pc), COL["orange"], SMOOTH["orange"], mask=armm)
    tailm = (Gc[:, GI["tail"]] > 0.5) | ((Pc[:, 2] < -45) & (Gc[:, GI["torso"]] < 0.5))
    add("stripe", tail_stripe_sdf(Pc), grad3(tail_stripe_sdf, Pc), COL["orange"], SMOOTH["orange"], mask=tailm)
    backm = ((Gc[:, GI["torso"]] + Gc[:, GI["neck"]] + Gc[:, GI["headback"]] + Gc[:, GI["shoulder"]]) > 0.5) & (Nc[:, 2] < 0.35)
    if not BACK_ONLY:
        add("valley", back_valley_sdf(Pc), grad3(back_valley_sdf, Pc), COL["orange"], SMOOTH["orange"], mask=backm)
    else:
        regions.append(("mane", MF_D[idx], MF_DIR[idx], COL["orange"], SMOOTH["orange"], True))
    # head / neck orange from projection
    headm = ((Gc[:, GI["head"]] + Gc[:, GI["headback"]] + Gc[:, GI["neck"]]) > 0.35) | ((Pc[:, 1] > 200) & (np.abs(Pc[:, 0]) < 45) & (Pc[:, 2] > -10) & ((Gc[:, GI["shoulder"]] + Gc[:, GI["torso"]]) > 0.3))
    if headm.any() and not BACK_ONLY:
        hi = np.where(headm)[0]
        Ph, Nh = Pc[hi], Nc[hi]
        ws = head_weights(Ph, Nh)
        def comb(Q):
            pr, _ = head_orange_p(Q, ws)
            sf, _, _ = sheet_fields(Q, ws)
            c = np.clip(sf["cover"] * 1.4 - 0.2, 0, 1)
            return (c * sf["orange"] + (1 - c) * pr) * (1 - cheek_zone(Q))
        p = comb(Ph); den = head_orange_p(Ph, ws)[1]
        gp = grad3(comb, Ph, eps=0.15)
        dpo = np.full(n, BIG); gpo = np.zeros((n, 3))
        valid = den > 0.03
        dpo[hi[valid]] = (0.5 - p[valid]); gpo[hi[valid]] = -gp[valid]
        # convert probability field to approx distance
        gt = gpo - (gpo * Nc).sum(1, keepdims=True) * Nc
        gm = np.maximum(np.linalg.norm(gt, axis=1), 0.08)
        dpo_s = np.where(dpo < BIG, dpo / gm, BIG)
        # printed marking: no weld seam around it when rebuilding the head (those ridges made the face look odd)
        regions.append(("headorange", dpo_s, gt / gm[:, None], COL["orange"], SMOOTH["orange"], not HEAD_ONLY))
    add("horn", horn_sdf(Pc), grad3(horn_sdf, Pc, eps=0.3), COL["orange"], SMOOTH["orange"], seam=not HEAD_ONLY)
    # spikes
    if HEAD_ONLY or BACK_ONLY:
        d_sp, g_sp = spike_seg_sdf(idx)
        add("spike", d_sp, g_sp, COL["spike"], SMOOTH["spike"], normalize=False)
    else:
        d_sp, g_sp = spike_sdf(idx)
        add("spike", d_sp, g_sp, COL["spike"], SMOOTH["spike"])
    # claws
    (dc, ac), (dr, ar), (dl, al_) = digit_sdfs(idx)
    add("claw", dc, ac, COL["claw"], SMOOTH["claw"])
    add("ring", dr, ar, COL["ring"], SMOOTH["ring"])
    add("ringline", dl, al_, COL["orange"], SMOOTH["orange"], seam=False)

    # composite (in order added = increasing priority)
    seam_d = np.full(n, BIG); seam_dir = np.zeros((n, 3))
    covered_hi = np.full(n, BIG)
    # compute coverage of higher-priority regions for boundary visibility (reverse pass)
    covers = [None] * len(regions)
    acc = np.full(n, BIG)
    for k in range(len(regions) - 1, -1, -1):
        covers[k] = acc.copy()
        acc = np.minimum(acc, regions[k][1])
    for k, (name, ds, dirv, color, smv, seam) in enumerate(regions):
        aa = np.clip(0.5 - ds / np.maximum(tex, 1e-3), 0, 1)
        col = col * (1 - aa[:, None]) + color[None] * aa[:, None]
        sm = sm * (1 - aa) + smv * aa
        if seam:
            vis = covers[k] > 0.25
            dd = np.where(vis, np.abs(ds), BIG)
            better = dd < seam_d
            seam_d = np.where(better, dd, seam_d)
            seam_dir = np.where(better[:, None], dirv * np.sign(ds)[:, None], seam_dir)

    # ---------------- printed face (clean vector shapes laid out from the design sheet)
    facem = ((Gc[:, GI["head"]] + Gc[:, GI["headback"]]) > 0.35) & (Pc[:, 2] > 12) & (Pc[:, 1] > 205)
    if facem.any():
        fi = np.where(facem)[0]
        Pf, Nf = Pc[fi], Nc[fi]; tf = tex[fi]
        cf = col[fi]; smf = sm[fi]
        def paintd(cf, smf, d, color, smv):
            a = np.clip(0.5 - d / np.maximum(tf, 1e-3), 0, 1)
            if np.ndim(color) == 1:
                color = np.repeat(color[None], len(d), 0)
            return cf * (1 - a[:, None]) + color * a[:, None], smf * (1 - a) + smv * a
        F = face_layout(Pf, Nf)
        cf, smf = paintd(cf, smf, F["lip_upper"], COL["lip"], SMOOTH["ink"])
        cf, smf = paintd(cf, smf, F["cheek"], COL["orange"], SMOOTH["orange"])
        cf, smf = paintd(cf, smf, F["band"] - 0.24, COL["ink"], SMOOTH["ink"])
        cf, smf = paintd(cf, smf, F["band"], COL["teeth_sheet"], SMOOTH["teeth"])
        cf, smf = paintd(cf, smf, F["tooth_shade"], COL["teeth_sheet"] * 0.88, SMOOTH["teeth"])
        cf, smf = paintd(cf, smf, np.maximum(F["zig"], F["band"]), COL["ink"], SMOOTH["ink"])
        # eyes
        cf, smf = paintd(cf, smf, F["eye"] - 0.30, COL["ink"], SMOOTH["ink"])
        cf, smf = paintd(cf, smf, F["eye"], COL["sclera"], SMOOTH["eye"])
        cf, smf = paintd(cf, smf, np.maximum(F["iris"], F["eye"]), COL["iris_dark"], SMOOTH["eye"])
        cf, smf = paintd(cf, smf, np.maximum(F["iris"] + 0.28, F["eye"]), COL["iris"], SMOOTH["eye"])
        cf, smf = paintd(cf, smf, np.maximum(F["iris_in"], F["eye"]), COL["iris_light"], SMOOTH["eye"])
        cf, smf = paintd(cf, smf, np.maximum(F["pupil"], F["eye"]), COL["pupil"], SMOOTH["eye"])
        cf, smf = paintd(cf, smf, np.maximum(F["glint"], F["eye"]), COL["hl"], SMOOTH["eye"])
        cf, smf = paintd(cf, smf, np.maximum(F["glint2"], F["eye"]), COL["hl"], SMOOTH["eye"])
        cf, smf = paintd(cf, smf, F["lid"], COL["ink"], SMOOTH["ink"])
        col[fi] = cf; smf = smf; sm[fi] = smf

    # ---------------- structural seams
    # side seam (front/back panel split) on torso, arms, legs
    sidem = ((Gc[:, GI["torso"]] + Gc[:, GI["pec"]] + Gc[:, GI["shoulder"]] + Gc[:, GI["upperarm"]] + Gc[:, GI["forearm"]] + Gc[:, GI["thigh"]] + Gc[:, GI["shin"]]) > 0.6)
    gs = GSEAM[idx]; gsm = np.maximum(np.linalg.norm(gs, axis=1), 1e-3)
    d_side = FSEAM[idx] / gsm
    covered_any = np.full(n, BIG)
    for (name, ds, dirv, color, smv, seam) in regions:
        if name in ("spike", "claw", "ring"):
            covered_any = np.minimum(covered_any, ds)
    ok = sidem & (covered_any > 0.3) & (Pc[:, 2] > -40)
    dd = np.where(ok, np.abs(d_side), BIG)
    better = dd < seam_d
    seam_d = np.where(better, dd, seam_d)
    seam_dir = np.where(better[:, None], (gs / gsm[:, None]) * np.sign(d_side)[:, None], seam_dir)
    # tail side seams (horizontal mid-plane)
    z = Pc[:, 2]
    yc = np.interp(z, tp["zb"], tp["yc"]); hw = np.interp(z, tp["zb"], tp["mx"])
    tm = tailm & (np.abs(Pc[:, 0]) > 0.35 * hw) & (covered_any > 0.3)
    dt = Pc[:, 1] - yc
    dd = np.where(tm, np.abs(dt), BIG)
    better = dd < seam_d
    seam_d = np.where(better, dd, seam_d)
    seam_dir = np.where(better[:, None], np.array([0, 1.0, 0])[None] * np.sign(dt)[:, None], seam_dir)
    # midline seams: head top, horn, dorsal spikes
    if HEAD_ONLY or BACK_ONLY:
        # the face gets exactly one weld seam: straight up the centre line (chin, mouth, snout, horn, brow),
        # stopping where the head-top spikes start
        midm = ((Gc[:, GI["head"]] + Gc[:, GI["headback"]]) > 0.35) & (Pc[:, 2] > 8) & (d_sp > 0.3)
        dmx = Pc[:, 0].copy()
    else:
        midm = ((Gc[:, GI["head"]] + Gc[:, GI["headback"]]) > 0.5) & (((Pc[:, 1] > 239.5) & (Pc[:, 2] < 46)) | (Pc[:, 1] < 214))
        midm |= (d_sp < 0) & (np.abs(Pc[:, 0]) < 6)
        dmx = Pc[:, 0] + 0.55
    dd = np.where(midm, np.abs(dmx), BIG)
    better = dd < seam_d
    seam_d = np.where(better, dd, seam_d)
    seam_dir = np.where(better[:, None], np.array([1.0, 0, 0])[None] * np.sign(dmx)[:, None], seam_dir)

    # ---------------- seam height profile -> gradient
    sd = seam_d
    sdir = seam_dir - (seam_dir * Nc).sum(1, keepdims=True) * Nc
    sdir /= np.maximum(np.linalg.norm(sdir, axis=1, keepdims=True), 1e-6)
    WG, AG = 0.75, 0.13      # groove half-width / depth (cm)
    WB, AB = 0.17, 0.075     # weld bead
    # h(s) = -AG*(1-smoothstep(0,WG,s)) + AB*exp(-(s/WB)^2)
    tt = np.clip(sd / WG, 0, 1)
    dsm = np.where(sd < WG, 6 * tt * (1 - tt) / WG, 0.0)
    dh = AG * dsm - AB * 2 * sd / WB ** 2 * np.exp(-(sd / WB) ** 2)
    # puckers along the seam
    tang = np.cross(Nc, sdir)
    noise = (np.sin(Pc @ np.array([0.11, 0.07, 0.05]) + PH[0]) + np.sin(Pc @ np.array([-0.05, 0.13, 0.09]) + PH[1])) * 0.5
    lam = 1.05
    phase = 2 * np.pi * (Pc * tang).sum(1) / lam + 2.0 * noise
    WP, AP = 0.85, 0.028 * (0.6 + 0.4 * np.sin(Pc @ np.array([0.03, 0.05, 0.02]) + PH[2]))
    env = np.exp(-(sd / WP) ** 2)
    hp_t = AP * env * np.cos(phase) * 2 * np.pi / lam
    hp_n = AP * np.sin(phase) * env * (-2 * sd / WP ** 2)
    near = sd < 2.5
    gh = np.zeros((n, 3))
    gh[near] = (dh + hp_n)[near, None] * sdir[near] + hp_t[near, None] * tang[near]
    # natural stretch wrinkles radiating from concave creases (shader guide)
    hw = HWIDE[idx]; gHc = GH[idx]
    gHt = gHc - (gHc * Nc).sum(1, keepdims=True) * Nc
    gHm = np.linalg.norm(gHt, axis=1)
    acrs = gHt / np.maximum(gHm, 1e-6)[:, None]
    along = np.cross(Nc, acrs)
    strength = smoothstep(0.012, 0.06, -hw) * smoothstep(0.002, 0.02, gHm)
    rigid_like = np.zeros(n, bool)
    for (name_, ds_, dv_, c_, s_, sm_) in regions:
        if name_ in ("spike", "claw", "ring"):
            rigid_like |= ds_ < 0.5
    strength = np.where(rigid_like | IS_VALVE[idx], 0.0, strength)
    if HEAD_ONLY:
        strength[:] = 0.0          # molded head: no stretch wrinkles
    elif BACK_ONLY:
        strength = np.where(W_HEAD[idx] > 0.3, 0.0, strength)
    nz = np.sin(Pc @ np.array([0.21, 0.13, 0.17]) + PH[3]) * np.sin(Pc @ np.array([-0.11, 0.19, 0.07]) + PH[4])
    lamw = 3.2 * (1 + 0.25 * nz)
    phw = 2 * np.pi * (Pc * along).sum(1) / lamw + 1.5 * np.sin(Pc @ np.array([0.05, 0.08, -0.06]) + PH[5])
    Aw = 0.055 * strength * (0.55 + 0.45 * np.sin(Pc @ np.array([0.04, -0.03, 0.06]) + PH[6]))
    gh = gh + (Aw * np.cos(phw) * 2 * np.pi / lamw)[:, None] * along
    seam_line = np.exp(-(sd / 0.16) ** 2)
    col = col * (1 - 0.13 * seam_line[:, None])
    sm = sm - 0.18 * seam_line - 0.05 * np.exp(-(sd / 0.7) ** 2)

    # ---------------- valve
    vm = IS_VALVE[idx]
    if vm.any():
        vi = np.where(vm)[0]
        Pv = Pc[vi]
        base = np.array(VALVE["base"]); nv_ = np.array(VALVE["normal"])
        h = (Pv - base) @ nv_
        rr = np.linalg.norm((Pv - base) - h[:, None] * nv_, axis=1)
        stem = (rr < 1.47) & (h > VALVE["hb"] + 0.45)
        cv = np.where(stem[:, None], COL["valve_plug"][None], COL["valve_flange"][None])
        # groove line between stem and cap lip, rib rings on the flange
        groove = np.exp(-((h - (VALVE["hb"] + 1.86)) / 0.07) ** 2) * stem
        cv = cv * (1 - 0.22 * groove[:, None])
        flange = ~stem
        ribs = 0.5 + 0.5 * np.cos(2 * np.pi * rr / 0.42)
        rib_env = flange * smoothstep(1.7, 2.0, rr) * (1 - smoothstep(2.9, 3.15, rr))
        col[vi] = cv * (1 - 0.05 * (ribs * rib_env)[:, None])
        sm[vi] = SMOOTH["valve"]
        # normal detail: ribs on flange (radial gradient)
        radial = ((Pv - base) - h[:, None] * nv_) / np.maximum(rr, 1e-3)[:, None]
        dribs = -0.012 * np.sin(2 * np.pi * rr / 0.42) * 2 * np.pi / 0.42 * rib_env
        gh[vi] = dribs[:, None] * radial
        seam_line[vi] = 0

    # subtle AO in albedo
    ao = AO[idx]
    col = col * (0.86 + 0.14 * np.clip(ao, 0, 1))[:, None]
    albedo[idx] = col
    smooth[idx] = np.clip(sm, 0.3, 0.97)
    grad_h[idx] = gh
    seam_mask[idx] = seam_line
    print(f"chunk {c0}/{len(SEL)} {time.time() - t0:.1f}s")

# ------------------------------------------------------------------ normals -> tangent space
Nn = N - grad_h
Nn /= np.linalg.norm(Nn, axis=1, keepdims=True)
nts = np.stack([(Nn * T).sum(1), (Nn * B).sum(1), (Nn * N).sum(1)], 1)


def to_img(vals, fill):
    img = np.empty((RES, RES, vals.shape[1] if vals.ndim == 2 else 1), np.float32)
    img[:] = fill
    img[ys, xs] = vals if vals.ndim == 2 else vals[:, None]
    return img


def dilate(img, covered, iters):
    img = img.copy(); cov = covered.copy()
    k = np.ones((3, 3), np.float32)
    for _ in range(iters):
        s = cv2.filter2D(img * cov[..., None], -1, k, borderType=cv2.BORDER_REPLICATE)
        c = cv2.filter2D(cov.astype(np.float32), -1, k, borderType=cv2.BORDER_REPLICATE)
        newc = (c > 0) & (cov == 0)
        img[newc] = s[newc] / c[newc][:, None]
        cov = cov | newc
    return img


if BACK_ONLY:
    tag = f"_{RES}"
    yy, xx = ys[SEL], xs[SEL]
    wz = np.clip(MF_Z[SEL], 0, 1).astype(np.float32)
    alb_s = albedo[SEL].astype(np.float32); nts_s = nts[SEL].astype(np.float32)
    sm_s = smooth[SEL].astype(np.float32); sl_s = seam_mask[SEL].astype(np.float32)
    covy, covx = ys.copy(), xs.copy()
    for _nm in ("P", "N", "T", "B", "G", "TEX", "FSEAM", "GSEAM", "GPEC", "HNAR", "HWIDE", "GH", "GTOR", "AO", "D",
                "albedo", "grad_h", "Nn", "nts", "smooth", "seam_mask", "SF_M", "SF_G"):
        globals().pop(_nm, None)
    import gc; gc.collect()
    def load(path):
        im = cv2.imread(path, cv2.IMREAD_UNCHANGED)
        return im[..., ::-1].copy() if im.shape[2] == 3 else np.concatenate([im[..., 2::-1], im[..., 3:4]], 2)
    a8 = load(f"{OUT}/tex_basecolor{tag}.png"); n8 = load(f"{OUT}/tex_normal{tag}.png"); m8 = load(f"{OUT}/tex_mask{tag}.png")
    ao_ = a8[yy, xx].astype(np.float32) / 255
    a8[yy, xx] = np.clip((ao_ * (1 - wz[:, None]) + alb_s * wz[:, None]) * 255 + 0.5, 0, 255).astype(np.uint8)
    no = n8[yy, xx].astype(np.float32) / 127.5 - 1
    nn = no * (1 - wz[:, None]) + nts_s * wz[:, None]
    nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-6)
    n8[yy, xx] = np.clip(nn * 127.5 + 127.5 + 0.5, 0, 255).astype(np.uint8)
    mo = m8[yy, xx, :2].astype(np.float32) / 255
    mo[:, 0] = mo[:, 0] * (1 - wz) + sm_s * wz
    mo[:, 1] = mo[:, 1] * (1 - wz) + sl_s * wz
    m8[yy, xx, :2] = np.clip(mo * 255 + 0.5, 0, 255).astype(np.uint8)
    cov = np.zeros((RES, RES), bool); cov[covy, covx] = True
    pad = 12 if RES <= 2048 else 20
    zp = np.zeros((RES, RES), bool); zp[yy, xx] = True
    reach = ndimage.binary_dilation(zp, iterations=pad) & ~cov
    _, (iy, ix) = ndimage.distance_transform_edt(~cov, return_indices=True)
    ry, rx = np.nonzero(reach); sy, sx = iy[ry, rx], ix[ry, rx]
    a8[ry, rx] = a8[sy, sx]; n8[ry, rx] = n8[sy, sx]; m8[ry, rx, :2] = m8[sy, sx, :2]
    cv2.imwrite(f"{OUT}/tex_basecolor{tag}.png", a8[..., ::-1])
    cv2.imwrite(f"{OUT}/tex_normal{tag}.png", n8[..., ::-1])
    cv2.imwrite(f"{OUT}/tex_mask{tag}.png", np.concatenate([m8[..., 2::-1], m8[..., 3:4]], 2))
    print("back-only repaint saved", len(SEL), "texels", time.time() - t0)
    raise SystemExit(0)
if HEAD_ONLY:
    tag = f"_{RES}"
    yy, xx = ys[SEL], xs[SEL]
    sel_w = smoothstep(0.3, 0.65, W_HEAD[SEL]).astype(np.float32)   # blend into the untouched neck / body normals
    nts_s = nts[SEL].astype(np.float32); sm_s = smooth[SEL].astype(np.float32); sl_s = seam_mask[SEL].astype(np.float32)
    covy, covx = ys.copy(), xs.copy()
    for _nm in ("P", "N", "T", "B", "G", "TEX", "FSEAM", "GSEAM", "GPEC", "HNAR", "HWIDE", "GH", "GTOR", "AO", "D",
                "albedo", "grad_h", "Nn", "nts", "smooth", "seam_mask"):
        globals().pop(_nm, None)
    import gc; gc.collect()
    def load(path):
        im = cv2.imread(path, cv2.IMREAD_UNCHANGED)
        return im[..., ::-1].copy() if im.shape[2] == 3 else np.concatenate([im[..., 2::-1], im[..., 3:4]], 2)
    n8 = load(f"{OUT}/tex_normal{tag}.png"); m8 = load(f"{OUT}/tex_mask{tag}.png")
    no = n8[yy, xx].astype(np.float32) / 127.5 - 1
    nn = no * (1 - sel_w[:, None]) + nts_s * sel_w[:, None]
    nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-6)
    n8[yy, xx] = np.clip(nn * 127.5 + 127.5 + 0.5, 0, 255).astype(np.uint8)
    mo = m8[yy, xx, :2].astype(np.float32) / 255
    mo[:, 0] = mo[:, 0] * (1 - sel_w) + sm_s * sel_w
    mo[:, 1] = mo[:, 1] * (1 - sel_w) + sl_s * sel_w
    m8[yy, xx, :2] = np.clip(mo * 255 + 0.5, 0, 255).astype(np.uint8)
    # rebuild the padding around the head's UV islands from the new texels (nearest covered texel)
    cov = np.zeros((RES, RES), bool); cov[covy, covx] = True
    pad = 12 if RES <= 2048 else 20
    headpix = np.zeros((RES, RES), bool); headpix[yy, xx] = True
    reach = ndimage.binary_dilation(headpix, iterations=pad) & ~cov
    _, (iy, ix) = ndimage.distance_transform_edt(~cov, return_indices=True)
    ry, rx = np.nonzero(reach)
    sy, sx = iy[ry, rx], ix[ry, rx]
    n8[ry, rx] = n8[sy, sx]; m8[ry, rx, :2] = m8[sy, sx, :2]
    cv2.imwrite(f"{OUT}/tex_normal{tag}.png", n8[..., ::-1])
    cv2.imwrite(f"{OUT}/tex_mask{tag}.png", np.concatenate([m8[..., 2::-1], m8[..., 3:4]], 2))
    print("head-only normal + mask saved", len(SEL), "texels,", len(ry), "padding px", time.time() - t0)
    raise SystemExit(0)
if FACE_ONLY:
    def merge(path, vals, ch):
        im = cv2.imread(path, cv2.IMREAD_UNCHANGED)
        if im.ndim == 3 and im.shape[2] == 3:
            im = im[..., ::-1]
        elif im.ndim == 3:
            im = np.concatenate([im[..., 2::-1], im[..., 3:4]], 2)
        im = im.astype(np.float32) / 255.0
        im[ys[SEL], xs[SEL], :vals.shape[1]] = vals
        return im
    tag = f"_{RES}"
    a_img = merge(f"{OUT}/tex_basecolor{tag}.png", albedo[SEL], 3)
    n_img = merge(f"{OUT}/tex_normal{tag}.png", (nts[SEL] * 0.5 + 0.5), 3)
    m_img = merge(f"{OUT}/tex_mask{tag}.png", np.stack([smooth[SEL], seam_mask[SEL], AO[SEL].astype(np.float32)], 1), 3)
    def save(path, img):
        img8 = np.clip(img * 255 + 0.5, 0, 255).astype(np.uint8)
        if img8.shape[2] == 3:
            cv2.imwrite(path, img8[..., ::-1])
        else:
            cv2.imwrite(path, np.concatenate([img8[..., 2::-1], img8[..., 3:4]], 2))
    save(f"{OUT}/tex_basecolor{tag}.png", a_img); save(f"{OUT}/tex_normal{tag}.png", n_img); save(f"{OUT}/tex_mask{tag}.png", m_img)
    print("face-only merge saved", time.time() - t0)
    raise SystemExit(0)
cov = np.zeros((RES, RES), bool); cov[ys, xs] = True
pad = 12 if RES <= 2048 else 20
alb_img = dilate(to_img(albedo, 0.0), cov, pad)
nrm_img = dilate(to_img(nts * 0.5 + 0.5, 0.5), cov, pad)
mask_img = dilate(np.concatenate([to_img(smooth, 0.87), to_img(seam_mask, 0.0), to_img(AO.astype(np.float32), 1.0), to_img(np.ones(NT, np.float32), 1.0)], 2), cov, pad)
# fill remaining empty with neutral
nrm_img[~ndimage.binary_dilation(cov, iterations=pad)] = [0.5, 0.5, 1.0]


def save(path, img):
    img8 = np.clip(img * 255 + 0.5, 0, 255).astype(np.uint8)
    if img8.shape[2] == 3:
        cv2.imwrite(path, img8[..., ::-1])
    else:
        cv2.imwrite(path, np.concatenate([img8[..., 2::-1], img8[..., 3:4]], 2))


tag = f"_{RES}"
save(f"{OUT}/tex_basecolor{tag}.png", alb_img)
save(f"{OUT}/tex_normal{tag}.png", nrm_img)
save(f"{OUT}/tex_mask{tag}.png", mask_img)
ms = np.zeros((RES, RES, 4), np.float32); ms[..., 3] = mask_img[..., 0]
save(f"{OUT}/tex_metallicsmooth{tag}.png", ms)
print("saved", time.time() - t0)
