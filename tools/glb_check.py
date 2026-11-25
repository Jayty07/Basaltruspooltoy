"""Reads the GLB back: checks structure, rebuilds the skeleton from the nodes, verifies bind matrices, renders views."""
import sys, json, struct, numpy as np, cv2
sys.path.insert(0, '/home/claude/tools'); import raster
from inflate import vertex_normals
path = sys.argv[1]
b = open(path, 'rb').read()
magic, ver, L = struct.unpack_from('<III', b, 0); assert magic == 0x46546C67 and ver == 2 and L == len(b)
jl, jt = struct.unpack_from('<II', b, 12); gl = json.loads(b[20:20 + jl]); bl, bt = struct.unpack_from('<II', b, 20 + jl)
B = b[28 + jl:28 + jl + bl]; assert bt == 0x004E4942
CT = {5126: np.float32, 5123: np.uint16, 5125: np.uint32, 5121: np.uint8}; NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
def acc(i):
    a = gl['accessors'][i]; v = gl['bufferViews'][a['bufferView']]
    arr = np.frombuffer(B, CT[a['componentType']], a['count'] * NC[a['type']], v['byteOffset'] + a.get('byteOffset', 0))
    assert v['byteOffset'] % 4 == 0 and v['byteOffset'] + v['byteLength'] <= len(B)
    return arr.reshape(a['count'], NC[a['type']]) if NC[a['type']] > 1 else arr
def qm(q):
    x, y, z, w = q; return np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)], [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)], [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])
N = gl['nodes']; G = [None] * len(N)
def walk(i, P):
    n = N[i]; Lm = np.eye(4)
    if 'rotation' in n: Lm[:3, :3] = qm(n['rotation'])
    if 'translation' in n: Lm[:3, 3] = n['translation']
    G[i] = P @ Lm
    for c in n.get('children', []): walk(c, G[i])
walk(0, np.eye(4))
assert all(g is not None for g in G), 'node not in scene'
sk = gl['skins'][0]; ibm = acc(sk['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1)
J = np.array([G[j] @ ibm[k] for k, j in enumerate(sk['joints'])])
print('max |joint matrix - identity| at rest:', float(np.abs(J - np.eye(4)).max()))
names = [N[j]['name'] for j in sk['joints']]
print('humanoid names found:', [n for n in names if '<NoIK>' not in n])
allv, allt, cols = [], [], []; off = 0
mesh = gl['meshes'][0]; print('targets:', mesh['extras']['targetNames'], 'materials:', [m['name'] for m in gl['materials']])
for k, p in enumerate(mesh['primitives']):
    P = acc(p['attributes']['POSITION']); Wt = acc(p['attributes']['WEIGHTS_0']); Jt = acc(p['attributes']['JOINTS_0'])
    Dt = acc(p['targets'][0]['POSITION']); I = acc(p['indices']).reshape(-1, 3)
    assert Jt.max() < len(sk['joints']) and I.max() < len(P)
    print(f'prim {k}: {len(P)} verts, weight sums {Wt.sum(1).min():.4f}-{Wt.sum(1).max():.4f}, max morph {np.linalg.norm(Dt,axis=1).max()*100:.1f} cm')
    infl = float(sys.argv[2]) if len(sys.argv) > 2 else 0.0
    allv.append((P + infl * Dt) * 100); allt.append(I + off); off += len(P)
    cols.append(np.tile([0.7, 0.7, 0.72] if k == 0 else [0.94, 0.42, 0.06], (len(I), 1)))
V = np.concatenate(allv).astype(float); T = np.concatenate(allt); C = np.concatenate(cols)
print('bounds cm:', np.round(V.min(0), 1), np.round(V.max(0), 1))
tn = vertex_normals(V, T)[T]
def rot(yaw, pitch):
    a, p_ = np.radians(yaw), np.radians(pitch)
    Ry = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]]); Rx = np.array([[1, 0, 0], [0, np.cos(p_), -np.sin(p_)], [0, np.sin(p_), np.cos(p_)]])
    return Rx @ Ry
tiles = []
for R_, lab in ((rot(0, 0), 'front'), (rot(-90, 0), 'side'), (rot(-35, 12), '3/4')):
    img, _ = raster.render_view(V, T, 520, 620, R_, 1.9, np.array([0, 140, 0]), colors=C, tri_n=tn)
    im = (img[..., ::-1] * 255).astype(np.uint8); cv2.putText(im, lab, (8, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (40, 40, 40), 1); tiles.append(im)
out = sys.argv[3] if len(sys.argv) > 3 else '/home/claude/work/resonite_review.png'
cv2.imwrite(out, np.concatenate(tiles, 1)); print('wrote', out)
