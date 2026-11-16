"""Builds clean 2D masks / SDFs from the reference renders (in reference pixel space)."""
import numpy as np, cv2, json

OUT = "/home/claude/work"
UP = "/mnt/user-data/uploads"


def hsv_of(fid):
    im = cv2.imread(f"{UP}/{fid}-image.png")
    return cv2.cvtColor(im, cv2.COLOR_BGR2HSV).astype(np.int32), im


def orange_mask(hsv):
    H, S, V = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    m = (H >= 3) & (H <= 26) & (V > 90) & ((S > 107) | ((S > 70) & (V > 230)))
    return m.astype(np.uint8)


def light_mask(hsv):
    H, S, V = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    return ((V > 165) & (S < 100)).astype(np.uint8)


def clean(m, close=5, open_=3, min_area=40, blur=1.6):
    if close:
        m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (close, close)))
    if open_:
        m = cv2.morphologyEx(m, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (open_, open_)))
    n, lab, stats, _ = cv2.connectedComponentsWithStats(m, 8)
    keep = np.zeros_like(m)
    for i in range(1, n):
        if stats[i, cv2.CC_STAT_AREA] >= min_area:
            keep[lab == i] = 1
    if blur:
        keep = (cv2.GaussianBlur(keep.astype(np.float32), (0, 0), blur) > 0.5).astype(np.uint8)
    return keep


def sdf(m, px_per_cm, smooth=1.2):
    din = cv2.distanceTransform(m, cv2.DIST_L2, 5)
    dout = cv2.distanceTransform(1 - m, cv2.DIST_L2, 5)
    d = (dout - din).astype(np.float32)
    if smooth:
        d = cv2.GaussianBlur(d, (0, 0), smooth)
    return d / px_per_cm


def main():
    reg = json.load(open(f"{OUT}/registration.json"))
    hreg = json.load(open(f"{OUT}/head_registration.json"))
    # ---------------- front body
    fr = reg["front"]
    hsv, im = hsv_of(fr["file"])
    Hh, Ww = hsv.shape[:2]
    org = orange_mask(hsv)
    yy, xx = np.mgrid[0:Hh, 0:Ww]
    chest_zone = (yy > 178) & (yy < 330) & (xx > 540) & (xx < 1000)
    thigh_zone = (yy > 540) & (yy < 770) & (xx > 480) & (xx < 1060)
    chest = clean((org & chest_zone).astype(np.uint8), close=7, open_=3, min_area=200, blur=2.0)
    thigh = clean((org & thigh_zone).astype(np.uint8), close=7, open_=3, min_area=200, blur=2.0)
    lt = light_mask(hsv) & ~org.astype(bool)
    lt = (lt & (yy > 225) & (yy < 560) & (xx > 520) & (xx < 1020)).astype(np.uint8)
    lt = cv2.morphologyEx(lt, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9)))
    n, lab, stats, _ = cv2.connectedComponentsWithStats(lt, 8)
    seeds = [(360, 690), (360, 850), (420, 768), (470, 768)]
    keep = set(lab[y, x] for (y, x) in seeds if lab[y, x] > 0)
    light = np.isin(lab, list(keep)).astype(np.uint8)
    light = cv2.morphologyEx(light, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (15, 15)))
    light = clean(light, close=0, open_=5, min_area=500, blur=3.0)
    s = fr["s"]
    np.savez(f"{OUT}/front_sdf.npz", chest=sdf(chest, s), thigh=sdf(thigh, s), light=sdf(light, s, smooth=2.0),
             s=s, tx=fr["tx"], ty=fr["ty"])
    vis = im.copy()
    vis[chest > 0] = (0, 255, 0); vis[thigh > 0] = (255, 0, 0)
    vis[(light > 0)] = (vis[(light > 0)] * 0.4 + np.array([255, 255, 0]) * 0.6).astype(np.uint8)
    cv2.imwrite(f"{OUT}/refmask_front_vis.png", vis)
    # ---------------- head projections (orange probability)
    for name in ("side_R", "front"):
        r = hreg[name]
        hsv, im = hsv_of(r["file"])
        org = orange_mask(hsv)
        org = cv2.morphologyEx(org, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3)))
        p = cv2.GaussianBlur(org.astype(np.float32), (0, 0), 1.3)
        np.save(f"{OUT}/head_orange_{name}.npy", p)
        dark = ((hsv[..., 2] < 70)).astype(np.float32)
        np.save(f"{OUT}/head_dark_{name}.npy", cv2.GaussianBlur(dark, (0, 0), 0.8))
    print("ok")


if __name__ == "__main__":
    main()
