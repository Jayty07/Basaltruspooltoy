"""Re-measures the knee cuts (LegL / LegR) of BasaultusPortalData.cs on the separated legs."""
import re, sys, numpy as np
sys.path.insert(0, '/home/claude/tools'); import model
Z = np.load('/home/claude/work/new/body_full.npz'); M = model.load('/home/claude/work/new/Basaultus_Pooltoy_v3.fbx'); BP = M['bone_pos']; v, vi, F, W, BN = Z['v'], Z['vi'], Z['F'], Z['W'], [str(b) for b in Z['BN']]
src = open('/home/claude/tools/portal_data.py').read(); body = src[src.index('def cut('):src.index('OUT = {}')]
CH = {s: ([f'{b}.{s[-1]}' for b in ('thigh', 'shin', 'foot', 'toe', 'heel.02')], f'thigh.{s[-1]}', f'shin.{s[-1]}', .82) for s in ('LegL', 'LegR')}; CHAINS = CH; exec(body)
f = sys.argv[1]; t = open(f).read(); v3 = lambda p: f"new Vector3({p[0]:.2f}f, {p[1]:.2f}f, {p[2]:.2f}f)"
for nm in CH:
    c, n, r, k, prof = cut(nm, v); ci, _, ri, _, profi = cut(nm, vi)
    old = re.search(r'            new LimbPortal \{ name = "' + nm + r'".*?\} \},', t, re.S).group(0)
    print(nm, 'was', re.search(r'centre = (.*?), normal', old).group(1), re.findall(r'adius = ([\d.]+)', old)); print('   now', np.round(c, 2), round(r, 2), 'outline', prof.min().round(1), prof.max().round(1), 'inflated', np.round(ci, 2), round(ri, 2), profi.min().round(1), profi.max().round(1))
    new = (f'            new LimbPortal {{ name = "{nm}", bone = "{CH[nm][1]}", centre = {v3(c)}, normal = new Vector3({n[0]:.4f}f, {n[1]:.4f}f, {n[2]:.4f}f), radius = {r:.2f}f, centreInflated = {v3(ci)}, radiusInflated = {ri:.2f}f,\n'
           '                outline = new float[] { ' + ', '.join(f'{x:.2f}f' for x in prof) + ' },\n                outlineInflated = new float[] { ' + ', '.join(f'{x:.2f}f' for x in profi) + ' } },')
    t = t.replace(old, new)
open(f, 'w').write(t)
