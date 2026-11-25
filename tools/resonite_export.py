"""Basaultus -> Resonite: writes a GLB that Resonite imports as a ready-to-set-up avatar.

- Straightened pose (spine and neck upright, legs straight down, feet flat, arms level), mesh re-skinned into it, feet on
  the floor: Resonite's IK wants a T/A-pose, and the model's own leaning pose is what pulled the legs back in VRChat.
- Bones renamed for Resonite's rig detector (Hips/Spine/Chest/UpperChest/Neck/Head, Shoulder/UpperArm/LowerArm/Hand .L/.R,
  Thigh/Shin/Foot/Toe, Thumb1-3/Index1-3/...); every non-skeleton bone gets <NoIK>.
- MuscleInflate blend shape (the spikes ride out with it).
- Inflated horns + elbow/knee spikes on their own bone chains, muscle jiggle bones (with tips), tail chain: ready for
  DynamicBoneChain ("Setup From Children").
- Materials: vinyl (base colour, normal, metallic/roughness, occlusion), orange horns.
Usage: python3 resonite_export.py [outdir]
"""
import sys, os, json, struct, io
import numpy as np
from PIL import Image

OUT = sys.argv[1] if len(sys.argv) > 1 else '/home/claude/work/resonite'
os.makedirs(OUT, exist_ok=True)
TEX = '/home/claude/pkg/Assets/Basaultus/Textures'
FBX = '/home/claude/pkg/Assets/Basaultus/Model/Basaultus_Pooltoy_v3.fbx'

# horns / spikes / muscles + model arrays (also loads the model: v, F, W, BN, M, delta_at)
_argv = sys.argv; sys.argv = ['x']
exec(open('/home/claude/tools/jiggle_data.py').read().rsplit("if __name__ == '__main__'", 1)[0])
sys.argv = _argv
import fbxparse
MU = muscles()

VALL = M['verts']                                  # all vertices (body + valve), world cm, bind pose
NV = len(VALL)
TRI = M['tris']; TUV = M['tri_uv']; TN = M['tri_n']
WALL = M['weights']; WALL = WALL.toarray() if hasattr(WALL, 'toarray') else np.asarray(WALL, np.float64)
BONES_W = list(M['bone_names'])                    # weighted bones (columns of WALL)
G0 = {k: np.array(m, float) for k, m in M['bone_mat'].items()}
PAR = dict(M['bone_parent'])
PAR['spine.006'] = 'spine'                         # tail root under the hips (as the Unity build does)
G0 = {k: m for k, m in G0.items() if not k.endswith('_end')}
PAR = {k: p for k, p in PAR.items() if k in G0}

def ortho(Mx):
    U, _, Vt = np.linalg.svd(Mx[:3, :3]); R = U @ Vt
    if np.linalg.det(R) < 0: U[:, -1] *= -1; R = U @ Vt
    o = np.eye(4); o[:3, :3] = R; o[:3, 3] = Mx[:3, 3]; return o
G0 = {k: ortho(m) for k, m in G0.items()}

# ---------------------------------------------------------------- blend shape from the FBX
root, _ = fbxparse.parse(FBX)
obj = root.find('Objects')
shape = None
for g in obj.findall('Geometry'):
    if str(g.props[2]).strip("b'") == 'Shape':
        idx = np.asarray(g.find('Indexes').props[0], int); dv = np.asarray(g.find('Vertices').props[0], float).reshape(-1, 3)
        shape = (idx, dv)
Wm = model.mesh_world_matrix(M['sc'])
DALL = np.zeros((NV, 3))
DALL[shape[0]] = shape[1] @ Wm[:3, :3].T
chk = np.abs(DALL[:len(D)] - D).max()
print(f'MuscleInflate: {len(shape[0])} vertices, max difference vs measured delta {chk:.3f} cm')
if chk > 0.5:                                      # FBX shape stored as absolute positions: fall back to the measured delta
    DALL[:] = 0; DALL[:len(D)] = D

# ---------------------------------------------------------------- straightened pose
kids = {}
for b, p in PAR.items(): kids.setdefault(p, []).append(b)
def subtree(b):
    out = [b]
    for c in kids.get(b, []): out += subtree(c)
    return out
G1 = {k: m.copy() for k, m in G0.items()}
def fromto(a, b):
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b); v_ = np.cross(a, b); c = a @ b
    if np.linalg.norm(v_) < 1e-9: return np.eye(3)
    K = np.array([[0, -v_[2], v_[1]], [v_[2], 0, -v_[0]], [-v_[1], v_[0], 0]]); return np.eye(3) + K + K @ K / (1 + c)
def aim(b, c, want):
    if b not in G1 or c not in G1: return
    cur = G1[c][:3, 3] - G1[b][:3, 3]; w = want(cur)
    if np.linalg.norm(w) < 1e-9: return
    R = np.eye(4); R[:3, :3] = fromto(cur, w); p = G1[b][:3, 3]
    T = np.eye(4); T[:3, 3] = p; Ti = np.eye(4); Ti[:3, 3] = -p
    X = T @ R @ Ti
    for n in subtree(b): G1[n] = X @ G1[n]
UP = lambda d: np.array([0, 1.0, 0]); DOWN = lambda d: np.array([0, -1.0, 0])
LEVEL = lambda d: np.array([d[0], 0, d[2]]); OUTW = lambda d: np.array([np.sign(d[0]), 0, 0.0])
ch = ['spine', 'spine.001', 'spine.002', 'spine.003', 'spine.004', 'spine.005']
for i in range(len(ch) - 1): aim(ch[i], ch[i + 1], UP)
for sd in ('L', 'R'):
    aim('thigh.' + sd, 'shin.' + sd, DOWN); aim('shin.' + sd, 'foot.' + sd, DOWN); aim('foot.' + sd, 'toe.' + sd, LEVEL)
for sd in ('.L', '.L.001'):
    aim('upper_arm' + sd, 'forearm' + sd, OUTW); aim('forearm' + sd, 'hand' + sd, OUTW); aim('hand' + sd, 'f_middle.01' + sd, OUTW)
S = {k: G1[k] @ np.linalg.inv(G0[k]) for k in G0}          # rest -> straightened, per bone

def skin(pts, Wrows, bones, vec=False):
    out = np.zeros_like(pts)
    h = np.c_[pts, np.zeros(len(pts)) if vec else np.ones(len(pts))]
    for j, b in enumerate(bones):
        w = Wrows[:, j]; nz = w > 0
        if not nz.any(): continue
        out[nz] += w[nz, None] * (h[nz] @ S[b].T)[:, :3]
    return out

# ---------------------------------------------------------------- muscle jiggle bones (same rules as the Unity build)
bones = list(BONES_W)                               # skin joint list (grows)
Wj = np.zeros((NV, len(bones) + 2 * len(MU))); Wj[:, :len(bones)] = WALL
extra = {}                                          # name -> (parent, G0 matrix, weighted?)
for m in MU:
    bi = bones.index(m['bone']); a, Sf, R = m['anchor'], m['surf'], m['radius']
    d_ = (Sf - a) / np.linalg.norm(Sf - a)
    wp = Wj[:, bi]; dist = np.linalg.norm(VALL - Sf, axis=1) / R
    f = np.clip(1 - dist, 0, 1); f = f * f * (3 - 2 * f)
    ok = (wp >= 0.4) & (((VALL - a) @ d_) > -0.25 * R) & (f > 0)
    amt = np.where(ok, wp * f * m['share'], 0)
    jn = 'JG_' + m['name']; ji = len(bones); bones.append(jn)
    Wj[:, bi] -= amt; Wj[:, ji] += amt
    Gp = G0[m['bone']]; Gj = Gp.copy(); Gj[:3, 3] = a; Gt = Gp.copy(); Gt[:3, 3] = Sf
    extra[jn] = (m['bone'], Gj, True); extra[jn + '_Tip'] = (jn, Gt, False)
Wj = Wj[:, :len(bones)]
print(f'muscle jiggle bones: {len(MU)}')

# ---------------------------------------------------------------- body vertices: split by (vertex, uv, normal)
corner_v = TRI.reshape(-1); corner_uv = TUV.reshape(-1, 2); corner_n = TN.reshape(-1, 3)
key = np.c_[corner_v, np.round(corner_uv * 8192), np.round(corner_n * 512)]
uniq, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.reshape(-1)
first = np.zeros(len(uniq), int); first[inv[::-1]] = np.arange(len(inv))[::-1]
bv = corner_v[first]; buv = corner_uv[first]; bn = corner_n[first]
btri = inv.reshape(-1, 3)
print(f'body: {len(bv)} glTF vertices, {len(btri)} triangles')

# ---------------------------------------------------------------- horns / spikes tubes + chains
SEG = 20
hv, hn, huv, htri, hw, hdelta = [], [], [], [], [], []
chains = {}                                          # piece -> list of chain bone names
for nm, C, r, bone in PIECES:
    b0 = BASE_INDEX[nm]; n = len(C); horn = nm.startswith('Horn')
    arc = np.zeros(n)
    for i in range(b0 + 1, n): arc[i] = arc[i - 1] + np.linalg.norm(C[i] - C[i - 1])
    total = arc[-1]
    def at_arc(a_):
        for i in range(b0 + 1, n):
            if arc[i] >= a_:
                t = (a_ - arc[i - 1]) / max(arc[i] - arc[i - 1], 1e-6); return C[i - 1] * (1 - t) + C[i] * t
        return C[-1]
    k = 5 if horn else 3
    names = []
    side = 'L' if nm.endswith('L') else 'R'
    base_name = {'Horn': 'Horn', 'Elbow': 'Spur_E', 'Knee': 'Spur_K'}[nm[:-1]]
    for c in range(k + 1):
        cn = f'{base_name}.{side}' + ('' if c == 0 else f'.{c}')
        Gc = G0[bone].copy(); Gc[:3, 3] = at_arc(total * c / k)
        extra[cn] = (bone if c == 0 else names[-1], Gc, c < k)
        names.append(cn)
        if c < k: bones.append(cn)
    chains[nm] = names
    ip = bones.index(bone); ic = [bones.index(x) for x in names[:-1]]
    vstart = sum(len(x) for x in hv)
    prev = np.cross(C[min(b0 + 1, n - 1)] - C[b0], [0.2, 1, 0.3]); prev /= np.linalg.norm(prev)
    P_, N_, W_ = [], [], []
    for i in range(n):
        i0, i1 = max(i - 1, 0), min(i + 1, n - 1)
        tg = C[i1] - C[i0]
        if np.linalg.norm(tg) < 1e-8: tg = C[min(i + 2, n - 1)] - C[i]
        tg /= np.linalg.norm(tg)
        sd = np.cross(tg, np.cross(prev, tg)); sd /= np.linalg.norm(sd); prev = sd; nmv = np.cross(tg, sd)
        ds = np.linalg.norm(C[i1] - C[i0]); drds = (r[i1] - r[i0]) / ds if ds > 1e-5 else 0
        if i == n - 1: drds = -1e4
        if i == 0: drds = 1e4
        w = {}
        if i < b0 + 1: w[ip] = 1.0
        else:
            u = arc[i] / total * k; g = min(int(np.floor(u)), k - 1); fr = u - g
            prevb = ip if g == 0 else ic[g - 1]
            wprev = (1 - np.clip(fr / 0.6, 0, 1) ** 2 * (3 - 2 * np.clip(fr / 0.6, 0, 1))) if g == 0 else 0.5 * np.clip(1 - fr / 0.35, 0, 1)
            w[ic[g]] = 1 - wprev; w[prevb] = w.get(prevb, 0) + wprev
        for j in range(SEG):
            a_ = 2 * np.pi * j / SEG; radial = np.cos(a_) * sd + np.sin(a_) * nmv
            P_.append(C[i] + radial * r[i]); nn = radial - tg * drds; N_.append(nn / np.linalg.norm(nn)); W_.append(w)
    P_ = np.array(P_); N_ = np.array(N_)
    T_ = []
    for i in range(n - 1):
        for j in range(SEG):
            a0 = vstart + i * SEG + j; a1 = vstart + i * SEG + (j + 1) % SEG
            T_ += [[a0, a0 + SEG, a1 + SEG], [a0, a1 + SEG, a1]]
    T_ = np.array(T_)
    # wind outward
    l0 = T_[len(T_) // 2] - vstart
    if np.cross(P_[l0[1]] - P_[l0[0]], P_[l0[2]] - P_[l0[0]]) @ N_[l0[0]] < 0: T_ = T_[:, [0, 2, 1]]
    hv.append(P_); hn.append(N_); htri.append(T_); hw += W_
    huv.append(np.zeros((len(P_), 2)) + 0.5)
    hdelta.append(inflated_points(nm, P_) - P_)        # rides out with the inflation (knee spikes swing outward too)
hv = np.concatenate(hv); hn = np.concatenate(hn); htri = np.concatenate(htri); huv = np.concatenate(huv); hdelta = np.concatenate(hdelta)
Wh = np.zeros((len(hv), len(bones)))
for i, w in enumerate(hw):
    for j, x in w.items(): Wh[i, j] = x

# ---------------------------------------------------------------- pose everything into the straightened pose
for nme, (p, Gx, _) in extra.items():               # extra bones ride their parent's rest -> straightened change
    pass
def S_of(bname):
    if bname in S: return S[bname]
    p = extra[bname][0]; return S_of(p)
for nme, (p, Gx, _) in extra.items():
    G0[nme] = Gx; G1[nme] = S_of(p) @ Gx; S[nme] = G1[nme] @ np.linalg.inv(Gx); PAR[nme] = p

Wb = Wj[bv]                                          # per glTF vertex
Wb = np.c_[Wb, np.zeros((len(bv), len(bones) - Wb.shape[1]))]
P1 = skin(VALL[bv], Wb, bones); N1 = skin(bn, Wb, bones, vec=True); N1 /= np.linalg.norm(N1, axis=1, keepdims=True)
D1 = skin(DALL[bv], Wb, bones, vec=True)
H1 = skin(hv, Wh, bones); HN1 = skin(hn, Wh, bones, vec=True); HN1 /= np.linalg.norm(HN1, axis=1, keepdims=True)
HD1 = skin(hdelta, Wh, bones, vec=True)
# feet on the floor
dy = VALL[:, 1].min() - P1[:, 1].min()
for k_ in G1: G1[k_] = G1[k_].copy(); G1[k_][1, 3] += dy
P1[:, 1] += dy; H1[:, 1] += dy
print(f'straightened: lifted {dy:.1f} cm so the feet stand on the floor; height {P1[:,1].max()-P1[:,1].min():.0f} cm')

# ---------------------------------------------------------------- names for Resonite's rig detector
RN = {'spine': 'Hips', 'spine.001': 'Spine', 'spine.002': 'Chest', 'spine.003': 'UpperChest', 'spine.004': 'Neck', 'spine.005': 'Head',
      'spine.017': '<NoIK>Snout'}
for i, t in enumerate(['spine.006', 'spine.007', 'spine.008', 'spine.009', 'spine.010', 'spine.011', 'spine.012', 'spine.013', 'spine.014', 'spine.015', 'spine.016']):
    RN[t] = f'<NoIK>Tail.{i:02d}'
for sd, s2 in (('.L', 'L'), ('.L.001', 'R')):
    RN['shoulder' + sd] = f'Shoulder.{s2}'; RN['upper_arm' + sd] = f'UpperArm.{s2}'; RN['forearm' + sd] = f'LowerArm.{s2}'; RN['hand' + sd] = f'Hand.{s2}'
    RN['breast' + sd] = f'<NoIK>Pec.{s2}'
    for i in range(1, 5): RN[f'palm.0{i}' + sd] = f'<NoIK>Knuckle{i}.{s2}'
    for fsrc, fdst in (('thumb', 'Thumb'), ('f_index', 'Index'), ('f_middle', 'Middle'), ('f_ring', 'Ring'), ('f_pinky', 'Pinky')):
        for i in range(1, 4): RN[f'{fsrc}.0{i}' + sd] = f'{fdst}{i}.{s2}'
for s2 in ('L', 'R'):
    RN['thigh.' + s2] = f'Thigh.{s2}'; RN['shin.' + s2] = f'Shin.{s2}'; RN['foot.' + s2] = f'Foot.{s2}'; RN['toe.' + s2] = f'Toe.{s2}'
    RN['heel.02.' + s2] = f'<NoIK>Heel.{s2}'; RN['pelvis.' + s2] = f'<NoIK>Groin.{s2}'
JGN = {'Deltoid': 'Delt', 'Biceps': 'Bis', 'Triceps': 'Tris', 'Forearm': 'Brach', 'Quad': 'Quad', 'Calf': 'Gastro', 'Lat': 'Lat', 'Trap': 'Trap'}
def rname(b):
    if b in RN: return RN[b]
    if b.startswith('JG_'):
        core = b[3:]; tip = core.endswith('_Tip'); core = core[:-4] if tip else core
        mus, s2 = core[:-1], core[-1]
        return f'<NoIK>Jiggle {JGN.get(mus, mus)}.{s2}' + (' Tip' if tip else '')
    if b.startswith(('Horn', 'Spur')): return '<NoIK>' + b
    return '<NoIK>' + b
allnames = [b for b in G1]
assert len(set(rname(b) for b in allnames)) == len(allnames), 'duplicate bone names'

# ---------------------------------------------------------------- glTF assembly
CM = 0.01
buf = bytearray(); views = []; accs = []
def add_view(data, target=None):
    while len(buf) % 4: buf.append(0)
    off = len(buf); buf.extend(data)
    v_ = {'buffer': 0, 'byteOffset': off, 'byteLength': len(data)}
    if target: v_['target'] = target
    views.append(v_); return len(views) - 1
def add_acc(arr, ctype, typ, target=None, minmax=False, normalized=False):
    arr = np.ascontiguousarray(arr)
    vi = add_view(arr.tobytes(), target)
    a = {'bufferView': vi, 'componentType': ctype, 'count': int(arr.shape[0]), 'type': typ}
    if normalized: a['normalized'] = True
    if minmax:
        a['min'] = [float(x) for x in arr.min(0)]; a['max'] = [float(x) for x in arr.max(0)]
    accs.append(a); return len(accs) - 1
F32, U16, U32, U8 = 5126, 5123, 5125, 5121

def top4(Wfull):
    idx = np.argsort(-Wfull, axis=1)[:, :4]; w = np.take_along_axis(Wfull, idx, 1); w[w < 1e-4] = 0
    s_ = w.sum(1, keepdims=True); w = w / np.maximum(s_, 1e-9); idx[w == 0] = 0
    return idx.astype(np.uint16), w.astype(np.float32)

# joints: weighted bones in `bones`, then every other bone too (so the whole hierarchy is one skeleton)
joint_names = list(bones) + [b for b in G1 if b not in bones]
jindex = {b: i for i, b in enumerate(joint_names)}
def remap(idx, bonelist):
    m_ = np.array([jindex[b] for b in bonelist], np.uint16); return m_[idx]

bj, bw_ = top4(Wb); bj = remap(bj, bones)
hj, hw_ = top4(Wh); hj = remap(hj, bones)

prims = []
def primitive(P, N, UV, J, Wt, Dl, tris, mat):
    attrs = {'POSITION': add_acc((P * CM).astype(np.float32), F32, 'VEC3', 34962, True),
             'NORMAL': add_acc(N.astype(np.float32), F32, 'VEC3', 34962),
             'TEXCOORD_0': add_acc(np.c_[UV[:, 0], 1 - UV[:, 1]].astype(np.float32), F32, 'VEC2', 34962),
             'JOINTS_0': add_acc(J, U16, 'VEC4', 34962), 'WEIGHTS_0': add_acc(Wt, F32, 'VEC4', 34962)}
    tgt = {'POSITION': add_acc((Dl * CM).astype(np.float32), F32, 'VEC3', 34962, True)}
    ind = add_acc(tris.reshape(-1).astype(np.uint32), U32, 'SCALAR', 34963)
    return {'attributes': attrs, 'indices': ind, 'material': mat, 'targets': [tgt]}
prims.append(primitive(P1, N1, buv, bj, bw_, D1, btri, 0))
prims.append(primitive(H1, HN1, huv, hj, hw_, HD1, htri, 1))

# textures: base colour, normal, ORM (R occlusion, G roughness, B metallic)
def png_bytes(im):
    b_ = io.BytesIO(); im.save(b_, 'PNG', optimize=False, compress_level=6); return b_.getvalue()
base = Image.open(f'{TEX}/Basaultus_BaseColor.png').convert('RGB')
nrm = Image.open(f'{TEX}/Basaultus_Normal.png').convert('RGB')
ms = np.asarray(Image.open(f'{TEX}/Basaultus_MetallicSmoothness.png').convert('RGBA'))
mk = np.asarray(Image.open(f'{TEX}/Basaultus_Mask.png').convert('RGBA'))
orm = np.stack([mk[..., 2], 255 - ms[..., 3], ms[..., 0]], -1).astype(np.uint8)
ormim = Image.fromarray(orm, 'RGB')
images = []
for nm_, im in (('Basaultus_BaseColor', base), ('Basaultus_Normal', nrm), ('Basaultus_ORM', ormim)):
    images.append({'name': nm_, 'mimeType': 'image/png', 'bufferView': add_view(png_bytes(im))})
gl = {
    'asset': {'version': '2.0', 'generator': 'Basaultus resonite_export.py'},
    'scene': 0,
    'images': images,
    'samplers': [{'magFilter': 9729, 'minFilter': 9987, 'wrapS': 10497, 'wrapT': 10497}],
    'textures': [{'source': i, 'sampler': 0} for i in range(3)],
    'materials': [
        {'name': 'Basaultus_Vinyl', 'pbrMetallicRoughness': {'baseColorTexture': {'index': 0}, 'metallicRoughnessTexture': {'index': 2},
                                                              'metallicFactor': 1.0, 'roughnessFactor': 1.0},
         'normalTexture': {'index': 1}, 'occlusionTexture': {'index': 2}},
        {'name': 'Basaultus_HornOrange', 'pbrMetallicRoughness': {'baseColorFactor': [0.87, 0.14, 0.004, 1.0], 'metallicFactor': 0.0, 'roughnessFactor': 0.16}},
    ],
}
gl['meshes'] = [{'name': 'Basaultus_Body', 'primitives': prims, 'weights': [0.0], 'extras': {'targetNames': ['MuscleInflate']}}]

# nodes: 0 = scene root, 1 = skinned mesh node, then bones
nodes = [{'name': 'Basaultus', 'children': []}, {'name': 'Basaultus_Body', 'mesh': 0, 'skin': 0}]
node_of = {}
for b in joint_names:
    node_of[b] = len(nodes); nodes.append({'name': rname(b)})
def local_trs(b):
    p = PAR.get(b); L = G1[b] if p is None else np.linalg.inv(G1[p]) @ G1[b]
    R = L[:3, :3]; t = L[:3, 3] * CM
    q = quat(R); return t, q
def quat(R):
    tr = np.trace(R)
    if tr > 0:
        s_ = np.sqrt(tr + 1) * 2; w = 0.25 * s_; x = (R[2, 1] - R[1, 2]) / s_; y = (R[0, 2] - R[2, 0]) / s_; z = (R[1, 0] - R[0, 1]) / s_
    elif R[0, 0] > R[1, 1] and R[0, 0] > R[2, 2]:
        s_ = np.sqrt(1 + R[0, 0] - R[1, 1] - R[2, 2]) * 2; w = (R[2, 1] - R[1, 2]) / s_; x = 0.25 * s_; y = (R[0, 1] + R[1, 0]) / s_; z = (R[0, 2] + R[2, 0]) / s_
    elif R[1, 1] > R[2, 2]:
        s_ = np.sqrt(1 + R[1, 1] - R[0, 0] - R[2, 2]) * 2; w = (R[0, 2] - R[2, 0]) / s_; x = (R[0, 1] + R[1, 0]) / s_; y = 0.25 * s_; z = (R[1, 2] + R[2, 1]) / s_
    else:
        s_ = np.sqrt(1 + R[2, 2] - R[0, 0] - R[1, 1]) * 2; w = (R[1, 0] - R[0, 1]) / s_; x = (R[0, 2] + R[2, 0]) / s_; y = (R[1, 2] + R[2, 1]) / s_; z = 0.25 * s_
    q = np.array([x, y, z, w]); return q / np.linalg.norm(q)
roots = []
for b in joint_names:
    t, q = local_trs(b); nd = nodes[node_of[b]]
    nd['translation'] = [float(x) for x in t]; nd['rotation'] = [float(x) for x in q]
    p = PAR.get(b)
    if p is None: roots.append(node_of[b])
    else: nodes[node_of[p]].setdefault('children', []).append(node_of[b])
nodes[0]['children'] = [1] + roots
ibm = []
for b in joint_names:
    Gm = G1[b].copy(); Gm[:3, 3] *= CM; ibm.append(np.linalg.inv(Gm).T.reshape(-1))    # column-major
gl['skins'] = [{'name': 'Basaultus_Skeleton', 'joints': [node_of[b] for b in joint_names], 'skeleton': node_of['spine'],
                'inverseBindMatrices': add_acc(np.array(ibm, np.float32), F32, 'MAT4')}]
gl['nodes'] = nodes; gl['scenes'] = [{'name': 'Scene', 'nodes': [0]}]
gl['bufferViews'] = views; gl['accessors'] = accs
while len(buf) % 4: buf.append(0)
gl['buffers'] = [{'byteLength': len(buf)}]
js = json.dumps(gl, separators=(',', ':')).encode()
while len(js) % 4: js += b' '
glb = struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(buf)) + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(buf), 0x004E4942) + bytes(buf)
path = os.path.join(OUT, 'Basaultus_Pooltoy_Resonite.glb')
open(path, 'wb').write(glb)
print(f'wrote {path}: {len(glb) / 1e6:.1f} MB, {len(joint_names)} bones ({len(bones)} weighted)')

# external textures (Resonite naming convention), latex set too
os.makedirs(os.path.join(OUT, 'Textures'), exist_ok=True)
for src, dst in (('Basaultus_BaseColor', 'Basaultus_albedo'), ('Basaultus_Normal', 'Basaultus_normal'),
                 ('Basaultus_Latex_BaseColor', 'BasaultusLatex_albedo')):
    Image.open(f'{TEX}/{src}.png').save(os.path.join(OUT, 'Textures', dst + '.png'))
Image.open(f'{TEX}/Basaultus_MetallicSmoothness.png').save(os.path.join(OUT, 'Textures', 'Basaultus_metallic.png'))
Image.open(f'{TEX}/Basaultus_Latex_MetallicSmoothness.png').save(os.path.join(OUT, 'Textures', 'BasaultusLatex_metallic.png'))
Image.fromarray(mk[..., 2]).save(os.path.join(OUT, 'Textures', 'Basaultus_ao.png'))
lm = np.asarray(Image.open(f'{TEX}/Basaultus_Latex_Mask.png').convert('RGBA'))
Image.fromarray(lm[..., 2]).save(os.path.join(OUT, 'Textures', 'BasaultusLatex_ao.png'))

# data for checks / the guide
np.savez('/home/claude/work/resonite_check.npz', P1=P1, btri=btri, H1=H1, htri=htri, D1=D1, HD1=HD1)
json.dump({'chains': {k: [rname(x) for x in v] for k, v in chains.items()},
           'jiggle': [rname('JG_' + m['name']) for m in MU]}, open('/home/claude/work/resonite_bones.json', 'w'), indent=1)
