"""Stowed pump on the back: mount point, inflation delta, and a cubic hose path (spout -> around the right side -> valve)
checked for clearance against the torso (arms excluded: they move in game), at rest and fully inflated."""
import sys, numpy as np
sys.path.insert(0, '/home/claude/tools')
import model
NB = 25904
M = model.load('/home/claude/work/Basaultus_Pooltoy_v3.fbx'); v = M['verts'][:NB]; F = M['tris']; F = F[(F < NB).all(1)]
D = np.load('/home/claude/work/inflate_delta.npy')[:NB]; vi = v + D
W = M['weights']; W = (W.toarray() if hasattr(W, 'toarray') else np.asarray(W))[:NB]; names = M['bone_names']
arm = np.zeros(NB, bool)
for i, n in enumerate(names):
    if any(k in n for k in ('upper_arm', 'forearm', 'hand', 'thumb', 'f_')): arm |= W[:, i] > 0.3
Fb = F[~arm[F].any(1)]
def cast(verts, o, d, FF):
    p0, p1, p2 = verts[FF[:, 0]], verts[FF[:, 1]], verts[FF[:, 2]]; e1, e2 = p1 - p0, p2 - p0; h = np.cross(d, e2); a = (e1 * h).sum(1); ok = np.abs(a) > 1e-9
    f = np.where(ok, 1 / np.where(ok, a, 1), 0); s = o - p0; u = f * (s * h).sum(1); q = np.cross(s, e1); w = f * (q @ d); t = f * (e2 * q).sum(1)
    return ok & (u >= 0) & (w >= 0) & (u + w <= 1) & (t > 0), t
DIRS = [np.array(d) / np.linalg.norm(d) for d in ((0, -1., 0.05), (0.05, -0.6, -0.8), (0.03, -0.6, 0.8))]
def inside(verts, p):
    votes = sum(cast(verts, p, d, Fb)[0].sum() % 2 == 1 for d in DIRS)   # rays aimed down, away from the (removed) arms
    return votes >= 2
def delta_at(p, n):
    r = cast(v, p + n * 40, -n, F); hit, t = r
    k = np.argmin(np.where(hit, t, np.inf)); tri = F[k]
    return D[tri].mean(0)
# mount: back surface at (-42, 180)
hit, t = cast(v, np.array([-42., 180, -150]), np.array([0, 0, 1.]), F)
zb = -150 + t[hit].min(); dm = delta_at(np.array([-42., 180, zb]), np.array([0, 0, -1.]))
print(f"back surface z at (-42,180): {zb:.1f}; inflation delta there {np.round(dm,1)}")
sc = 0.7; R = 6.5 * sc
mount = np.array([-42., 150., zb - R - 3.0])                      # pump base (barrel axis), 3 cm off the vinyl
spout = mount + np.array([-12 * sc, 7 * sc, 0])                    # rotated 180 deg: spout points outward (character right = -x)
valve = np.array([7.0, 143.0, 37.603]) + np.array([0.2548, -0.3296, 0.9091]) * (2.845 + 1.2)
vdel = np.array([1.94, -3.17, 5.86])
side = np.array([-1., 0, 0])
dsd = delta_at(np.array([-60., 140, 0]), side)
print(f"side delta at (-60,140,0) {np.round(dsd,1)}")
dbl = delta_at(np.array([-40., 140, 0]), np.array([0, 0, 1.]))
print(f"belly delta at front (-40,140) {np.round(dbl,1)}")
def path(c1, c2, infl):
    S = spout + (dm if infl else 0); E = valve + (vdel if infl else 0)
    C1 = c1 + (dsd if infl else 0); C2 = c2 + (dbl if infl else 0)
    ts = np.linspace(0, 1, 41)[:, None]
    return (1 - ts) ** 3 * S + 3 * ts * (1 - ts) ** 2 * C1 + 3 * ts ** 2 * (1 - ts) * C2 + ts ** 3 * E
best = None
for c1x in (-100, -120, -140):
    for c1z in (-50, -30, -10):
        for c2x in (-60, -80, -100):
            for c2z in (60, 80, 100):
                c1 = np.array([c1x, 145., c1z]); c2 = np.array([c2x, 138., c2z])
                bad = 0
                for infl in (False, True):
                    P = path(c1, c2, infl); verts = vi if infl else v
                    bad += sum(inside(verts, p) for p in P[3:-3])
                score = bad * 100 + abs(c1x) * 0.1 + abs(c2x) * 0.1 + c2z * 0.05
                if best is None or score < best[0]: best = (score, c1, c2, bad)
print("best controls", best[1], best[2], "samples inside the body:", best[3])
np.save('/home/claude/work/pump_back.npy', np.array([mount, spout, best[1], best[2], dm, dsd, dbl, [zb, 0, 0]]))
