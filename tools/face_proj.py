"""Extracts the face design (teeth band, ink lines, eyes, nostrils) from the reference renders as
smooth probability maps in reference pixel space, restricted to zones around each feature."""
import numpy as np, cv2, json

OUT = "/home/claude/work"
UP = "/mnt/user-data/uploads"


def poly_mask(shape, pts):
    m = np.zeros(shape, np.uint8)
    cv2.fillPoly(m, [np.round(np.array(pts) * 8).astype(np.int32)], 1, shift=3)
    return m


def ellipse_mask(shape, c, r):
    m = np.zeros(shape, np.uint8)
    cv2.ellipse(m, (int(round(c[0] * 8)), int(round(c[1] * 8))), (int(round(r[0] * 8)), int(round(r[1] * 8))), 0, 0, 360, 1, -1, shift=3)
    return m


def sig(x):
    return 1 / (1 + np.exp(-x))


ZONES = {
    "side_R": {
        "file": "3660c9be",
        "mouth": [(1588, 71), (1672.5, 87.5), (1672.5, 121.5), (1640, 121.5), (1588, 99)],
        "eyes": [((1627.5, 69.5), (17.5, 11.0))],
        "nostrils": [((1663.5, 70.5), (5.5, 7.0))],
    },
    "front": {
        "file": "c132cb5b",
        "mouth": [(711, 99), (829, 99), (829, 136), (798, 159), (770, 162), (742, 159), (711, 136)],
        "eyes": [((736.0, 90.0), (13.5, 11.0)), ((799.5, 90.0), (13.5, 11.0))],
        "nostrils": [((758.0, 93.0), (5.0, 7.0)), ((777.3, 93.0), (5.0, 7.0))],
    },
}


def build(name):
    z = ZONES[name]
    im = cv2.imread(f"{UP}/{z['file']}-image.png")
    hsv = cv2.cvtColor(im, cv2.COLOR_BGR2HSV).astype(np.float32)
    H, S, V = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    shape = V.shape
    zm = poly_mask(shape, z["mouth"]).astype(bool)
    ze = np.zeros(shape, bool)
    for c, r in z["eyes"]:
        ze |= ellipse_mask(shape, c, r).astype(bool)
    zn = np.zeros(shape, bool)
    for c, r in z["nostrils"]:
        zn |= ellipse_mask(shape, c, r).astype(bool)
    orange = ((H >= 3) & (H <= 26) & (V > 90) & ((S > 107) | ((S > 70) & (V > 230))))
    p_ink = sig((78 - V) / 7.0)
    p_white = sig((V - 168) / 9.0) * sig((70 - S) / 10.0)
    # --- teeth band region: white in mouth zone, closed over the ink zigzag, holes filled
    w = ((p_white > 0.5) & zm).astype(np.uint8)
    w = cv2.morphologyEx(w, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))
    n, lab, st, _ = cv2.connectedComponentsWithStats(w, 8)
    band = np.zeros_like(w)
    if n > 1:
        big = 1 + np.argmax(st[1:, cv2.CC_STAT_AREA])
        band[lab == big] = 1
    ff = band.copy(); h, wd = ff.shape
    flood = np.zeros((h + 2, wd + 2), np.uint8)
    inv = (1 - ff).astype(np.uint8)
    cv2.floodFill(inv, flood, (0, 0), 0)
    band = (band | inv).astype(np.uint8)
    band_f = cv2.GaussianBlur(band.astype(np.float32), (0, 0), 0.9)
    # ink inside/around the band (zigzag + outline)
    near_band = cv2.dilate(band, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))).astype(bool) & zm
    mouth_ink = cv2.GaussianBlur((p_ink * near_band).astype(np.float32), (0, 0), 0.6)
    # --- eyes: non-skin pixels (orange / white / ink) inside the eye zones -> filled shape
    eye_px = (orange | (p_white > 0.5) | (p_ink > 0.5)) & ze
    e = cv2.morphologyEx(eye_px.astype(np.uint8), cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)))
    n, lab, st, _ = cv2.connectedComponentsWithStats(e, 8)
    eye = np.zeros_like(e)
    for i in range(1, n):
        if st[i, cv2.CC_STAT_AREA] > 25:
            eye[lab == i] = 1
    inv = (1 - eye).astype(np.uint8); flood = np.zeros((h + 2, wd + 2), np.uint8)
    cv2.floodFill(inv, flood, (0, 0), 0)
    eye = (eye | inv).astype(np.uint8)
    eye_f = cv2.GaussianBlur(eye.astype(np.float32), (0, 0), 0.8)
    eye_ink = cv2.GaussianBlur((p_ink * ze).astype(np.float32), (0, 0), 0.55)
    eye_white = cv2.GaussianBlur((p_white * ze * eye).astype(np.float32), (0, 0), 0.6)
    eye_orange = cv2.GaussianBlur((orange & ze).astype(np.float32), (0, 0), 0.7)
    nos_ink = cv2.GaussianBlur((p_ink * zn).astype(np.float32), (0, 0), 0.7)
    out = {"band": band_f, "mouth_ink": mouth_ink, "eye": eye_f, "eye_ink": eye_ink, "eye_white": eye_white,
           "eye_orange": eye_orange, "nos_ink": nos_ink}
    np.savez(f"{OUT}/face_{name}.npz", **out)
    # visualization
    vis = im.astype(np.float32).copy()
    def tint(mask, color, a=0.65):
        m = np.clip(mask, 0, 1)[..., None] * a
        return vis * (1 - m) + np.array(color, np.float32)[None, None] * m
    vis = tint(band_f, (255, 255, 0)); vis = tint(mouth_ink, (255, 0, 255), 0.9)
    vis = tint(eye_f, (0, 255, 0), 0.4); vis = tint(eye_ink, (255, 0, 0), 0.9); vis = tint(eye_white, (0, 255, 255), 0.9)
    vis = tint(nos_ink, (0, 0, 255), 0.9)
    xs = [p[0] for p in z["mouth"]] + [c[0] for c, _ in z["eyes"]]
    ys_ = [p[1] for p in z["mouth"]] + [c[1] for c, _ in z["eyes"]]
    x0, x1 = int(min(xs)) - 30, int(max(xs)) + 30; y0, y1 = max(int(min(ys_)) - 40, 0), int(max(ys_)) + 20
    crop = vis[y0:y1, x0:x1].clip(0, 255).astype(np.uint8)
    cv2.imwrite(f"{OUT}/face_vis_{name}.png", cv2.resize(crop, None, fx=4, fy=4, interpolation=cv2.INTER_NEAREST))


if __name__ == "__main__":
    for nm in ZONES:
        build(nm)
    print("ok")
