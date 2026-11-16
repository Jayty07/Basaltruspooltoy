"""Port of the v3 handle (molded loop on a bevelled plate, rigid) -> drape on the measured surface, flushness, renders."""
import sys, json, numpy as np, cv2
sys.argv_saved = list(sys.argv); sys.argv = ['x', 'render']
exec(open('/home/claude/tools/handle_check2.py').read().split("if __name__ == '__main__'")[0])
sys.argv = sys.argv_saved

def plate(mb, c0, hl, hw, h, corner, ch, seg, rings):
    c0 = np.array(c0, float); O = []; ON = []
    cc = [(hl - corner, hw - corner), (-(hl - corner), hw - corner), (-(hl - corner), -(hw - corner)), (hl - corner, -(hw - corner))]
    for c in range(4):
        for k in range(seg + 1):
            a = np.pi / 2 * (c + k / seg); d = np.array([np.cos(a), np.sin(a)])
            O.append(np.array(cc[c]) + d * corner); ON.append(d)
    m = len(O); At = lambda q, y: c0 + np.array([q[0], y, q[1]])
    b0 = len(mb.V); [mb.add(At(O[k], 0), [ON[k][0], 0, ON[k][1]]) for k in range(m)]
    b1 = len(mb.V); [mb.add(At(O[k], h - ch), [ON[k][0], 0, ON[k][1]]) for k in range(m)]
    for k in range(m): k1 = (k + 1) % m; mb.tri(b0 + k, b1 + k, b1 + k1); mb.tri(b0 + k, b1 + k1, b0 + k1)
    e0 = len(mb.V); [mb.add(At(O[k], h - ch), [ON[k][0], 1, ON[k][1]]) for k in range(m)]
    e1 = len(mb.V); [mb.add(At(O[k] - ON[k] * ch, h), [ON[k][0], 1, ON[k][1]]) for k in range(m)]
    for k in range(m): k1 = (k + 1) % m; mb.tri(e0 + k, e1 + k, e1 + k1); mb.tri(e0 + k, e1 + k1, e0 + k1)
    prev = len(mb.V); [mb.add(At(O[k] - ON[k] * ch, h), [0, 1, 0]) for k in range(m)]
    for r in range(rings - 1, 0, -1):
        f = r / rings; st = len(mb.V); [mb.add(At((O[k] - ON[k] * ch) * f, h), [0, 1, 0]) for k in range(m)]
        for k in range(m): k1 = (k + 1) % m; mb.tri(prev + k, st + k, st + k1); mb.tri(prev + k, st + k1, prev + k1)
        prev = st
    top = mb.add(At([0, 0], h), [0, 1, 0]); [mb.tri(prev + k, top, prev + (k + 1) % m) for k in range(m)]
    bot = mb.add(c0, [0, -1, 0]); bb = len(mb.V); [mb.add(At(O[k], 0), [0, -1, 0]) for k in range(m)]
    [mb.tri(bb + k, bot, bb + (k + 1) % m) for k in range(m)]

def geometry(h):
    L, H, Wd, Th = h['L'], h['H'], h['W'], 2.2
    r = min(0.35 * H, 0.3 * L); dip = 0.07 * H; plateH = 0.9; baseY = plateH - 0.55; x0, x1 = -L / 2, L / 2
    P = [[x0, baseY + (H - r - baseY) * i / 6, 0] for i in range(6)]
    P += [[x0 + r + r * np.cos(np.pi * (1 - 0.5 * i / 8)), H - r + r * np.sin(np.pi * (1 - 0.5 * i / 8)), 0] for i in range(8)]
    for i in range(15):
        x = x0 + r + (x1 - r - (x0 + r)) * i / 14; u = x / max(L / 2 - r, 1e-6); P.append([x, H - dip * (1 - u * u), 0])
    P += [[x1 - r + r * np.cos(np.pi / 2 * (1 - i / 8)), H - r + r * np.sin(np.pi / 2 * (1 - i / 8)), 0] for i in range(1, 9)]
    P += [[x1, H - r + (baseY - (H - r)) * i / 6, 0] for i in range(1, 7)]
    P = np.array(P); n = len(P); side = np.tile([0, 0, 1.0], (n, 1)); nrm = np.zeros((n, 3))
    for i in range(n):
        t = P[min(i + 1, n - 1)] - P[max(i - 1, 0)]; t /= np.linalg.norm(t); nrm[i] = [-t[1], t[0], 0]
    hw, hth = Wd / 2, Th / 2; cr = min(0.8 * hth, 0.3 * hw)
    ctrs = [(hw - cr, hth - cr), (-(hw - cr), hth - cr), (-(hw - cr), -(hth - cr)), (hw - cr, -(hth - cr))]
    prof, profN = [], []
    for c in range(4):
        for k in range(4):
            a = np.pi / 2 * (c + k / 3); d = (np.cos(a), np.sin(a)); prof.append((ctrs[c][0] + d[0] * cr, ctrs[c][1] + d[1] * cr)); profN.append(d)
    mb = MB(); mb.sweep(P, side, nrm, prof, profN); lv = len(mb.V)
    plate(mb, [0, -0.25, 0], L / 2 + hth + 2.2, hw + 1.6, plateH + 0.25, min(1.6, 0.6 * (hw + 1.6)), 0.35, 4, 5)
    return np.array(mb.V), np.array(mb.T), lv

def build3(name, inflated=False):
    h = D[name]; p, n, al, z = frame_of(h); L, H = h['L'], h['H']; halfL = L / 2
    V, T, lv = geometry(h); gx, y, gz = V[:, 0], V[:, 1], V[:, 2]
    h0 = np.array(h['h0']); d = np.array(h['d'])
    surf = grid(h0, gx, gz); dl = np.stack([grid(d, gx, gz, k) for k in range(3)], 1)
    hA = grid(h0, np.array([-halfL]), np.array([0.]))[0]; hB = grid(h0, np.array([halfL]), np.array([0.]))[0]
    dA, dC, dB = (np.array([grid(d, np.array([x]), np.array([0.]), k)[0] for k in range(3)]) for x in (-halfL, 0., halfL))
    loop = np.arange(len(V)) < lv
    wfoot = 1 - smoothstep(invlerp(0.3, 0.5 * H, y)); t = invlerp(-halfL, halfL, gx); u = np.clip(gx / halfL, -1, 1)[:, None]
    dS = dC + (dB - dA) * (0.5 * u) + ((dA + dB) * 0.5 - dC) * (u * u)
    surf = np.where(loop, (hA + (hB - hA) * t) * (1 - wfoot) + surf * wfoot, surf)
    dl = np.where(loop[:, None], dS * (1 - wfoot[:, None]) + dl * wfoot[:, None], dl)
    dl[(~loop) & (y > 0.3), 1] += 0.7
    W_ = p + np.outer(gx, al) + np.outer(y + surf, n) + np.outer(gz, z)
    if inflated: W_ = W_ + np.outer(dl[:, 0], al) + np.outer(dl[:, 1], n) + np.outer(dl[:, 2], z)
    return W_, T, lv, (p, n, al, z), V

if __name__ == '__main__':
    print("plate height above the vinyl (cm): top (design ~+0.65) / bottom (must stay < 0); loop underside clearance")
    for name in ['ArmL', 'ThighL', 'BackL', 'TailL']:
        cells = []
        for inf in (False, True):
            Wv, T, lv, (p, n, al, z), Vl = build3(name, inf); body = vi if inf else v
            patch = F[np.linalg.norm(cen0 - p, axis=1) < D[name]['L'] / 2 + 12]
            pl = np.arange(lv, len(Wv)); ly = Vl[pl, 1]
            hg = heights(body, patch, Wv[pl], n)
            top = hg[ly > ly.max() - 1e-6]; bot = hg[ly < ly.min() + 1e-6]
            mid = np.where((np.arange(len(Wv)) < lv) & (np.abs(Vl[:, 0]) < D[name]['L'] / 2 - 2))[0]
            sc = heights(body, patch, Wv[mid], n)
            cells.append(f"top {np.nanmin(top):5.2f}..{np.nanmax(top):5.2f}  bottom {np.nanmin(bot):5.2f}..{np.nanmax(bot):5.2f}  loop clear {np.nanmin(sc):4.1f}")
        print(f"{name:7} rest: {cells[0]} | inflated: {cells[1]}")
