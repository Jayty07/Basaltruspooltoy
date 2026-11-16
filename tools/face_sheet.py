"""Class maps from the warped design sheet (render pixel space, 4x supersampled)."""
import numpy as np, cv2

OUT = "/home/claude/work"

ZONES = {
    "side_R": {"mouth": [(1586, 66), (1675, 84), (1675, 123), (1640, 124), (1586, 102)],
               "eyes": [((1625.5, 71.0), (23.0, 14.0))],
               "face": [(1578, 40), (1700, 30), (1700, 130), (1585, 130)]},
    "front": {"mouth": [(706, 96), (834, 96), (834, 140), (800, 163), (770, 166), (740, 163), (706, 140)],
              "eyes": [((735.5, 91.5), (19.0, 13.0)), ((800.0, 91.5), (19.0, 13.0))],
              "face": [(700, 36), (840, 36), (840, 168), (700, 168)]},
}


def sig(x):
    return 1 / (1 + np.exp(-x))


def build(name):
    d = np.load(f"{OUT}/sheet_warp_{name}.npz")
    img = d["img"]; x0, y0, x1, y1 = d["box"]; ss = int(d["ss"])
    hsv = cv2.cvtColor(img, cv2.COLOR_BGR2HSV).astype(np.float32)
    H, S, V = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    sh = V.shape
    def to_px(pts):
        return [((x - x0) * ss, (y - y0) * ss) for x, y in pts]
    def poly(pts):
        m = np.zeros(sh, np.uint8)
        cv2.fillPoly(m, [np.round(np.array(to_px(pts))).astype(np.int32)], 1)
        return m.astype(bool)
    zm = poly(ZONES[name]["mouth"]); zf = poly(ZONES[name]["face"])
    ze = np.zeros(sh, bool)
    for c, r in ZONES[name]["eyes"]:
        m = np.zeros(sh, np.uint8)
        cv2.ellipse(m, (int((c[0] - x0) * ss), int((c[1] - y0) * ss)), (int(r[0] * ss), int(r[1] * ss)), 0, 0, 360, 1, -1)
        ze |= m.astype(bool)
    orange = (H >= 3) & (H <= 26) & (S > 105) & (V > 95)
    p_ink = sig((88 - V) / 7.0) * sig((S - 20) / 8.0 + 3)
    light = ((V > 150) & (S < 70)).astype(np.uint8)
    # background = light pixels connected to the box border
    nb, labb = cv2.connectedComponents(light, connectivity=4)
    border = set(np.unique(np.r_[labb[0], labb[-1], labb[:, 0], labb[:, -1]])) - {0}
    bg = np.isin(labb, list(border))
    bg = cv2.dilate(bg.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))).astype(bool)
    teeth_px = (H >= 7) & (H <= 19) & (S >= 36) & (S <= 100) & (V > 112) & zm & ~bg
    # teeth band: close over zigzag lines, keep largest component, fill holes
    k = lambda r: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (r, r))
    band = cv2.morphologyEx(teeth_px.astype(np.uint8), cv2.MORPH_CLOSE, k(5 * ss + 1))
    band = cv2.morphologyEx(band, cv2.MORPH_OPEN, k(2 * ss + 1))
    n, lab, st, _ = cv2.connectedComponentsWithStats(band, 8)
    if n > 1:
        band = (lab == 1 + np.argmax(st[1:, cv2.CC_STAT_AREA])).astype(np.uint8)
    inv = (1 - band).astype(np.uint8); fl = np.zeros((sh[0] + 2, sh[1] + 2), np.uint8)
    cv2.floodFill(inv, fl, (0, 0), 0); band = band | inv
    band_f = cv2.GaussianBlur(band.astype(np.float32), (0, 0), 1.2 * ss / 2)
    near = cv2.dilate(band, k(3 * ss + 1)).astype(bool)
    bandb = band.astype(bool)
    Vm = cv2.GaussianBlur(V * bandb, (0, 0), 3.0 * ss) / np.maximum(cv2.GaussianBlur(bandb.astype(np.float32), (0, 0), 3.0 * ss), 1e-3)
    zig = (V < 0.74 * Vm) & cv2.erode(band, k(2 * ss + 1)).astype(bool)
    zig = cv2.morphologyEx(zig.astype(np.uint8), cv2.MORPH_OPEN, k(max(1, ss // 2) + 1)).astype(np.float32)
    mouth_ink = cv2.GaussianBlur(np.maximum(p_ink * near * zm, zig).astype(np.float32), (0, 0), 0.5 * ss)
    lipz = cv2.dilate(band, k(9 * ss + 1)).astype(bool) & ~band.astype(bool) & zm
    lip = cv2.GaussianBlur(((V < 105) & (S < 80) & lipz).astype(np.float32), (0, 0), 0.8 * ss)
    # eyes: non-skin pixels in eye zone, filled
    eyepx = (orange | ((V > 205) & ~bg) | (p_ink > 0.5)) & ze
    e = cv2.morphologyEx(eyepx.astype(np.uint8), cv2.MORPH_CLOSE, k(2 * ss + 1))
    n, lab, st, _ = cv2.connectedComponentsWithStats(e, 8)
    eye = np.zeros_like(e)
    for i in range(1, n):
        if st[i, cv2.CC_STAT_AREA] > 30 * ss * ss:
            eye[lab == i] = 1
    inv = (1 - eye).astype(np.uint8); fl = np.zeros((sh[0] + 2, sh[1] + 2), np.uint8)
    cv2.floodFill(inv, fl, (0, 0), 0); eye = eye | inv
    eye_f = cv2.GaussianBlur(eye.astype(np.float32), (0, 0), 0.7 * ss)
    eye_rgb = cv2.GaussianBlur(img.astype(np.float32), (0, 0), 0.6 * ss)[..., ::-1] / 255.0
    org_f = cv2.GaussianBlur((orange & zf).astype(np.float32), (0, 0), 1.1 * ss)
    cover = cv2.GaussianBlur(zf.astype(np.float32), (0, 0), 4 * ss)
    np.savez(f"{OUT}/face_sheet_{name}.npz", band=band_f, mouth_ink=mouth_ink, lip=lip, eye=eye_f, eye_rgb=eye_rgb,
             orange=org_f, cover=cover, box=d["box"], ss=ss)
    vis = img.astype(np.float32).copy()
    def tint(m, c, a):
        m = np.clip(m, 0, 1)[..., None] * a
        return vis * (1 - m) + np.array(c, np.float32)[None, None] * m
    vis = tint(band_f, (0, 255, 255), 0.5); vis = tint(lip, (255, 0, 0), 0.6); vis = tint(mouth_ink, (255, 0, 255), 0.9)
    vis = tint(eye_f, (0, 255, 0), 0.35)
    cv2.imwrite(f"{OUT}/face_sheet_vis_{name}.png", cv2.resize(vis.clip(0, 255).astype(np.uint8), None, fx=0.5, fy=0.5))


if __name__ == "__main__":
    for nm in ZONES:
        build(nm)
    print("ok")
