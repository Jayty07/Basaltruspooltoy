"""Arm-binder pose study: poses the arms with linear blend skinning (rotations about the shoulder and elbow in rest space)
and renders it, so the clipping of each candidate pose can be judged. Usage: python3 binder_pose.py"""
import sys, numpy as np, cv2
sys.path.insert(0, '/home/claude/tools'); import model, raster
from inflate import vertex_normals
NB = 25904
M = model.load('/home/claude/work/Basaultus_Pooltoy_v3.fbx'); v = M['verts'][:NB]; F = M['tris']; F = F[(F < NB).all(1)]
W = M['weights']; W = (W.toarray() if hasattr(W, 'toarray') else np.asarray(W))[:NB]; BN = M['bone_names']; BP = M['bone_pos']; PAR = M['bone_parent']

def chain_of(b):
    out = [];
    while b is not None: out.append(b); b = PAR.get(b)
    return out

def rot_between(a, b):
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b); c = np.cross(a, b); s = np.linalg.norm(c); d = a @ b
    if s < 1e-8: return np.eye(3)
    k = c / s; K = np.array([[0, -k[2], k[1]], [k[2], 0, -k[0]], [-k[1], k[0], 0]])
    return np.eye(3) + K * s + K @ K * (1 - d)

def pose(targets):
    """targets: {side: (elbow_dir, hand_point)} in model cm. Returns posed vertices and the joint positions."""
    D = {b: (np.eye(3), np.zeros(3)) for b in BN}     # world delta per bone: x -> R x + t
    joints = {}
    for side, (d_up, hand_target) in targets.items():
        sfx = '' if side == 'L' else '.001'
        ua, fa, ha = 'upper_arm.L' + sfx, 'forearm.L' + sfx, 'hand.L' + sfx
        p1, p2, p3 = np.array(BP[ua]), np.array(BP[fa]), np.array(BP[ha])
        R1 = rot_between(p2 - p1, np.array(d_up)); t1 = p1 - R1 @ p1
        e = R1 @ p2 + t1                                   # posed elbow
        cur = R1 @ (p3 - p2)                               # forearm direction after R1
        R2 = rot_between(cur, np.array(hand_target) - e)
        Rf = R2 @ R1; tf = e - Rf @ p2
        h = Rf @ p3 + tf
        for b in BN:
            ch = chain_of(b)
            if ua in ch: D[b] = (R1, t1)
            if fa in ch: D[b] = (Rf, tf)
        joints[side] = (p1, e, h)
    out = np.zeros_like(v)
    for i, b in enumerate(BN):
        R, t = D[b]
        if np.allclose(R, np.eye(3)) and not t.any(): out += W[:, i:i + 1] * v
        else: out += W[:, i:i + 1] * (v @ R.T + t)
    return out, joints

def view(verts, R, ctr, scale, W_=520, H_=520):
    tn = vertex_normals(verts, F)[F]
    img, _ = raster.render_view(verts, F, W_, H_, R, scale, ctr, colors=np.tile([0.78, 0.76, 0.74], (len(F), 1)), tri_n=tn)
    return (img[..., ::-1] * 255).astype(np.uint8)

def rot(yaw, pitch=0):
    cy, sy = np.cos(np.radians(yaw)), np.sin(np.radians(yaw)); cp, sp = np.cos(np.radians(pitch)), np.sin(np.radians(pitch))
    return np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]]) @ np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])

def inside_fraction(posed, side_bones):
    """share of arm vertices that end up inside the torso (rough: nearest torso vertex normal test)"""
    arm = np.isin(np.array([BN[i] for i in np.argmax(W, 1)]), side_bones)
    torso = ~arm & ~np.isin(np.array([BN[i] for i in np.argmax(W, 1)]), [b for b in BN if any(k in b for k in ('arm', 'hand', 'palm', 'thumb', 'f_', 'shoulder'))])
    from scipy.spatial import cKDTree
    VN = vertex_normals(posed, F)
    kd = cKDTree(posed[torso]); d, k = kd.query(posed[arm])
    tv = posed[torso][k]; tn = VN[torso][k]
    return float(((posed[arm] - tv) * tn).sum(1).__lt__(-0.5).mean())

if __name__ == '__main__':
    arm_bones = [b for b in BN if any(k in b for k in ('upper_arm', 'forearm', 'hand', 'palm', 'thumb', 'f_'))]
    poses = {
        'A  behind the back (forearms meet)': {'L': ((0.2, -0.55, -0.81), (6, 150, -78)), 'R': ((-0.2, -0.55, -0.81), (-6, 150, -78))},
        'B  down at the sides, pulled back': {'L': ((0.18, -0.93, -0.32), (40, 105, -40)), 'R': ((-0.18, -0.93, -0.32), (-40, 105, -40))},
        'C  forearms together in front': {'L': ((0.25, -0.75, 0.6), (8, 165, 95)), 'R': ((-0.25, -0.75, 0.6), (-8, 165, 95))},
    }
    rows = []
    for name, tg in poses.items():
        P, J = pose(tg)
        frac = inside_fraction(P, arm_bones)
        print(f"{name}: elbow L {np.round(J['L'][1],0)}, hand L {np.round(J['L'][2],0)}, arm verts inside the body ~{frac*100:.0f}%")
        tiles = [view(P, rot(-150, 12), np.array([0, 150, -20]), 1.7), view(P, rot(-90, 5), np.array([0, 150, -10]), 1.7), view(P, rot(-30, 10), np.array([0, 150, 0]), 1.7)]
        for t, lab in zip(tiles, ('back', 'side', 'front')):
            cv2.putText(t, f"{name[:40]}", (8, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (40, 40, 40), 1, cv2.LINE_AA)
            cv2.putText(t, lab + f"  (~{frac*100:.0f}% of arm inside body)", (8, 42), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (40, 40, 40), 1, cv2.LINE_AA)
        rows.append(np.concatenate(tiles, 1))
    cv2.imwrite('/home/claude/work/binder_poses.png', np.concatenate(rows, 0)); print('wrote')
