"""Finds claw tips/axes for hands and feet and locates the cuff ring along each claw axis."""
import numpy as np, json
from scipy.ndimage import gaussian_filter1d
import model

OUT = "/home/claude/work"


def find_tips(P, mask, axis_dir, n_tips, min_sep=7.0):
    """Greedy pick of extreme points along axis_dir among masked points, separated by min_sep."""
    pts = P[mask]
    score = pts @ axis_dir
    order = np.argsort(-score)
    tips = []
    for i in order:
        p = pts[i]
        if all(np.linalg.norm(p - t) > min_sep for t in tips):
            tips.append(p)
        if len(tips) >= n_tips:
            break
    return tips


def ring_profile(P, tip, a, max_s=26.0, max_r=12.0):
    d = P - tip
    s = d @ a
    sel = (s > -0.5) & (s < max_s)
    rad = np.linalg.norm(d[sel] - np.outer(s[sel], a), axis=1)
    sel2 = rad < max_r
    s_ = s[sel][sel2]; r_ = rad[sel2]
    bins = np.arange(0, max_s, 0.4)
    prof = np.full(len(bins), np.nan)
    for i, b in enumerate(bins):
        m = (s_ >= b) & (s_ < b + 0.4)
        if m.sum() > 3:
            prof[i] = np.percentile(r_[m], 92)
    ok = ~np.isnan(prof)
    prof = np.interp(bins, bins[ok], prof[ok])
    sm = gaussian_filter1d(prof, 1.2)
    # first local maximum after the cone has grown past 60% of the max early radius
    ring = None
    for i in range(3, len(sm) - 3):
        if sm[i] >= sm[i - 1] and sm[i] >= sm[i + 1] and sm[i] > sm[i + 3] + 0.15 and bins[i] > 4.0:
            ring = bins[i] + 0.2
            break
    return bins, sm, ring


def refine_axis(P, tip, a0, length=12.0):
    """Axis through the claw: from tip toward the centroid of the claw's base cross-section."""
    d = P - tip
    s = d @ a0
    rad = np.linalg.norm(d - np.outer(s, a0), axis=1)
    m = (s > length * 0.6) & (s < length) & (rad < 9)
    if m.sum() < 10:
        return a0
    c = P[m].mean(0)
    a = c - tip
    return a / np.linalg.norm(a)


def main():
    M = model.load()
    names = M["bone_names"]
    D = np.load(f"{OUT}/bake_2048.npz")
    P = D["P"]; W = D["W"].astype(np.float32)
    def gw(pred):
        idx = [i for i, nm in enumerate(names) if pred(nm)]
        return W[:, idx].sum(1) if idx else np.zeros(len(P))
    digits = []
    for side, sgn, suffix in (("L", 1, ".L"), ("R", -1, ".L.001")):
        # fingers: tips along +/-X
        hand_w = gw(lambda n: (n.startswith("f_") or n.startswith("thumb.") or n.startswith("palm.") or n.startswith("hand.")) and n.endswith(suffix))
        hm = hand_w > 0.5
        tips = find_tips(P, hm, np.array([sgn, -0.15, 0.0]) / np.linalg.norm([1, 0.15, 0]), 5, min_sep=6.0)
        for t in tips:
            a = refine_axis(P[hm], t, -np.array([sgn, -0.15, 0.0]) / np.linalg.norm([1, 0.15, 0]))
            digits.append({"kind": "hand", "side": side, "tip": t, "axis": a})
        # feet: toe claws along +Z, heel along -Z
        lsuf = ".L" if side == "L" else ".R"
        foot_w = gw(lambda n: (n.startswith("toe") or n.startswith("foot") or n.startswith("heel")) and n.endswith(lsuf))
        fm = (foot_w > 0.5) & (P[:, 1] < 30)
        tips = find_tips(P, fm, np.array([0, -0.25, 1.0]) / np.linalg.norm([0, 0.25, 1]), 3, min_sep=10.0)
        for t in tips:
            a = refine_axis(P[fm], t, -np.array([0, -0.25, 1.0]) / np.linalg.norm([0, 0.25, 1]), 14.0)
            digits.append({"kind": "toe", "side": side, "tip": t, "axis": a})
        heel_w = gw(lambda n: n.startswith("heel") and n.endswith(lsuf))
        hm2 = (heel_w > 0.3) | (fm & (P[:, 2] < -12))
        tips = find_tips(P, hm2 & (P[:, 1] < 25), np.array([0, -0.3, -1.0]) / np.linalg.norm([0, 0.3, 1]), 1)
        for t in tips:
            a = refine_axis(P[hm2], t, -np.array([0, -0.3, -1.0]) / np.linalg.norm([0, 0.3, 1]), 10.0)
            digits.append({"kind": "heel", "side": side, "tip": t, "axis": a})
    out = []
    for dg in digits:
        region = np.linalg.norm(P - dg["tip"], axis=1) < 30
        bins, sm, ring = ring_profile(P[region], dg["tip"], dg["axis"])
        dg["ring_s"] = float(ring) if ring is not None else None
        dg["profile"] = [float(x) for x in sm[:60]]
        print(dg["kind"], dg["side"], "tip", np.round(dg["tip"], 1), "axis", np.round(dg["axis"], 2), "ring at s =", ring)
        out.append({k: (v.tolist() if isinstance(v, np.ndarray) else v) for k, v in dg.items()})
    json.dump(out, open(f"{OUT}/digits.json", "w"), indent=1)


if __name__ == "__main__":
    main()
