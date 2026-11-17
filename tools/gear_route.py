"""Breathing tube route: shortest path over the vinyl (mesh graph, spikes / handles / pump area excluded) from the cheek port
to the canister top, lifted off the surface by the tube radius and smoothed. Per-ring skin weights (from the vinyl under it)
and inflation deltas. Saves work/gear_route.npz."""
import sys, numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra
sys.argv_saved = list(sys.argv); sys.argv = ['x']
exec(open('/home/claude/tools/gear.py').read().split("if __name__ == '__main__'")[0])
sys.argv = sys.argv_saved

E = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); E = np.unique(np.sort(E, 1), axis=0)
L = np.linalg.norm(v[E[:, 0]] - v[E[:, 1]], axis=1)
# keep-out: spikes (and a margin round them), handles, the stowed pump, the face front (eyes), canister bodies
from scipy.spatial import cKDTree
kd_s = cKDTree(v[spk]); dsp = kd_s.query(v)[0]
bad = dsp < 3.5
for hx in (26.6, -26.6): bad |= np.linalg.norm((v - [hx, 172.9, -39.7]) * [1, 0.55, 1], axis=1) < 11
bad |= np.linalg.norm(v - [-42, 160, -46], axis=1) < 22
bad |= (v[:, 2] > 26) & (v[:, 1] > 224)
cost = L * (1 + 0.0 * dsp[E[:, 0]])
# prefer staying a little away from spikes: cheaper edges further from spikes
cost = L * (1 + 3.0 / (1 + dsp[E[:, 0]]))
ok = ~bad[E[:, 0]] & ~bad[E[:, 1]]
G = coo_matrix((np.r_[cost[ok], cost[ok]], (np.r_[E[ok, 0], E[ok, 1]], np.r_[E[ok, 1], E[ok, 0]])), shape=(NB, NB)).tocsr()

WAYPOINTS = [(30, 24), (52, -6)]
def path_for(side):
    s = np.array([side, 1, 1.0])
    a = nearest(np.array([16.0, 220.0, 22.0]) * s)
    c = cans[side]; top = c['c'] + c['ax'] * (c['h1'] + 1.0)
    # end on the vinyl just above the canister top (inboard of it)
    cand = np.where(~bad & (np.linalg.norm(v - top, axis=1) < 16) & (v[:, 1] > top[1] - 4))[0]
    b = cand[np.argmin(np.linalg.norm(v[cand] - top, axis=1))]
    def topv(x, z):
        m = ~bad & (np.abs(v[:, 0] - x * side) < 2) & (np.abs(v[:, 2] - z) < 2)
        i = np.where(m)[0]; return i[np.argmax(v[i, 1])]
    stops = [a] + [topv(x, z) for x, z in WAYPOINTS] + [b]
    full = [a]
    for u, w in zip(stops[:-1], stops[1:]):
        dist, pred = dijkstra(G, indices=u, return_predecessors=True)
        if not np.isfinite(dist[w]): raise SystemExit('no path for side %d' % side)
        p = [w]
        while p[-1] != u: p.append(pred[p[-1]])
        full += p[::-1][1:]
    return np.array(full), top

def resample(P, step):
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    t = np.arange(0, d[-1], step); t = np.r_[t, d[-1]]
    return np.stack([np.interp(t, d, P[:, k]) for k in range(3)], 1)

def lift(C, body, VNb, r, iters=60, fixed_ends=True):
    kd = cKDTree(body)
    for it in range(iters):
        S = C.copy(); S[1:-1] = 0.25 * C[:-2] + 0.5 * C[1:-1] + 0.25 * C[2:]
        C = S
        for _ in range(3):
            d, k = kd.query(C, k=12)
            for j in range(len(C)):
                if fixed_ends and (j == 0 or j == len(C) - 1): continue
                q = body[k[j]]; n = VNb[k[j]]
                h = ((C[j] - q) * n).sum(1)            # height above each nearby vertex's tangent plane
                m = h.min()
                if m < r: C[j] += n[np.argmin(h)] * (r - m)
    return C

def catmull(Pts, n=12):
    Pts = np.vstack([2 * Pts[0] - Pts[1], Pts, 2 * Pts[-1] - Pts[-2]]); out = []
    for i in range(1, len(Pts) - 2):
        p0, p1, p2, p3 = Pts[i - 1:i + 3]
        for t in np.linspace(0, 1, n, endpoint=False):
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(Pts[-2]); return np.array(out)
WP = [(20.0, 219.0, 26.0), (34.0, 221.0, 10.0), (50.0, 228.0, -8.0), (46.0, 214.0, -32.0), (30.0, 209.0, -56.0)]
out = {}
for side in (1, -1):
    s3 = np.array([side, 1, 1.0]); c = cans[side]; top = c['c'] + c['ax'] * (c['h1'] + 3.0)
    pts = np.array([P0 * s3, P0 * s3 + cheek_n * s3 * 3.0] + [np.array(w) * s3 for w in WP] + [top + c['ax'] * 5.0 + np.array([side * 5.0, 0, -1.0]), top + c['ax'] * 2.5, top])
    C = resample(catmull(pts), 1.2)
    C = lift(C, v, VN, TUBE_R + 0.4, iters=25)
    C = resample(C, 1.2)
    clear = np.array([sdist(p, v, VN) for p in C]) - TUBE_R
    dspk = kd_s.query(C)[0] - TUBE_R
    print(f"side {side:+d}: tube {len(C)} rings, length {np.linalg.norm(np.diff(C,axis=0),axis=1).sum():.0f} cm, "
          f"clearance min {clear.min():.2f} at {np.round(C[np.argmin(clear)],1)}, spike clearance min {dspk.min():.2f} at {np.round(C[np.argmin(dspk)],1)}")
    # per-ring skin weights (vinyl under it) and inflation; the last stretch blends onto the tank (rigid on its mount)
    arc = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]
    kd = cKDTree(v); dd, kk = kd.query(C, k=10); ww = 1 / (dd + 0.5); ww /= ww.sum(1, keepdims=True)
    Wr = np.einsum('rk,rkb->rb', ww, W[kk]); Dr = np.einsum('rk,rkd->rd', ww, D[kk])
    def smooth(A, n=9):
        K = np.ones(n) / n; P_ = np.pad(A, ((n // 2, n // 2), (0, 0)), mode='edge')
        return np.stack([np.convolve(P_[:, j], K, 'valid') for j in range(A.shape[1])], 1)
    Wr = smooth(smooth(Wr)); Dr = smooth(smooth(Dr))
    te = 1 - np.clip((arc[-1] - arc) / 28.0, 0, 1); te = te * te * (3 - 2 * te)
    tb = BN.index('spine.003'); tank_w = np.zeros(len(BN)); tank_w[tb] = 1
    Wr = Wr * (1 - te[:, None]) + tank_w * te[:, None]; Dr = Dr * (1 - te[:, None]) + c['delta'] * te[:, None]
    out[side] = C; out[('d', side)] = Dr; out[('w', side)] = Wr
    top4 = np.argsort(-Wr, 1)[:, :4]
    print('   bones used:', sorted({BN[b] for b in top4[Wr[np.arange(len(Wr))[:, None], top4] > 0.05]}))
np.savez('/home/claude/work/gear_route.npz', L=out[1], R=out[-1], Ld=out[('d', 1)], Rd=out[('d', -1)], Lw=out[('w', 1)], Rw=out[('w', -1)],
         bones=np.array(BN))
