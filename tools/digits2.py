import numpy as np, json
from scipy.ndimage import gaussian_filter1d
import model
from digits import ring_profile
OUT = '/home/claude/work'
M = model.load(); names = M['bone_names']; bp = M['bone_pos']
D = np.load(f'{OUT}/bake_2048.npz'); P = D['P']; W = D['W'].astype(np.float32)
def gw(*bn):
    idx = [names.index(b) for b in bn if b in names]
    return W[:, idx].sum(1)
digits = []
for side, suf in (('L','.L'), ('R','.L.001')):
    for f in ['f_index', 'f_middle', 'f_ring', 'thumb']:
        b2, b3, be = f'{f}.02{suf}', f'{f}.03{suf}', f'{f}.03{suf}_end'
        if f == 'thumb':
            b2, b3, be = f'thumb.02{suf}', f'thumb.03{suf}', f'thumb.03{suf}_end'
        reg = gw(b2, b3) > 0.45
        a = bp[be] - bp[b2]; a /= np.linalg.norm(a)
        s = (P[reg] - bp[b2]) @ a
        tip = P[reg][np.argmax(s)]
        digits.append({'kind':'hand', 'side':side, 'name':f, 'tip':tip, 'axis':-a, 'mask':'hand'})
for side, suf, sx in (('L','.L',1), ('R','.R',-1)):
    toe = gw(f'toe{suf}', f'foot{suf}') 
    front = (toe > 0.5) & (P[:,2] > 25) & (P[:,1] < 30)
    xs = P[front,0]
    cx = np.array([np.percentile(xs,10), np.median(xs), np.percentile(xs,90)])
    for _ in range(20):
        lab = np.argmin(np.abs(xs[:,None]-cx[None]),1)
        cx = np.array([xs[lab==k].mean() for k in range(3)])
    for k in range(3):
        pts = P[front][lab==k]
        tip = pts[np.argmax(pts[:,2] - 0.25*pts[:,1])]
        # axis: tip -> centroid of points 10-14cm back
        d = pts - tip; dist = np.linalg.norm(d,axis=1)
        c = pts[(dist>9)&(dist<14)].mean(0); a = c - tip; a /= np.linalg.norm(a)
        digits.append({'kind':'toe','side':side,'name':f'toe{k}','tip':tip,'axis':a})
    heel = (gw(f'heel.02{suf}') > 0.35) & (P[:,1] < 30)
    pts = P[heel]; tip = pts[np.argmin(pts[:,2] + 0.25*pts[:,1])]
    d = pts - tip; dist = np.linalg.norm(d,axis=1)
    c = pts[(dist>6)&(dist<10)].mean(0); a = c - tip; a /= np.linalg.norm(a)
    digits.append({'kind':'heel','side':side,'name':'heel','tip':tip,'axis':a})
out=[]
for dg in digits:
    region = np.linalg.norm(P - dg['tip'], axis=1) < 32
    bins, sm, ring = ring_profile(P[region], dg['tip'], dg['axis'], max_s=28, max_r=14)
    dg['ring_s'] = ring
    pr = ' '.join(f'{x:.1f}' for x in sm[:70:3])
    print(f"{dg['kind']:4s} {dg['side']} {dg['name']:9s} tip {np.round(dg['tip'],1)} ring {ring}  prof: {pr}")
    out.append({k:(v.tolist() if isinstance(v,np.ndarray) else v) for k,v in dg.items()})
json.dump(out, open(f'{OUT}/digits.json','w'), indent=1)
