import numpy as np, json, sys
sys.argv = ['paint.py', '2048']
# reuse paint.py helpers without running its main loop
src = open('paint.py').read()
head, _ = src.split('# ------------------------------------------------------------------ main loop (chunked)')
exec(head)
m = ((G[:, GI['head']] + G[:, GI['headback']]) > 0.35) & (P[:, 2] > 12) & (P[:, 1] > 205)
idx = np.where(m)[0]
Pf, Nf = P[idx], N[idx]
ws = head_weights(Pf, Nf)
sf, rgb, den = sheet_fields(Pf, ws)
ok = den > 0.02
phi = np.degrees(np.arctan2(np.abs(Pf[:, 0]), Pf[:, 2] - 28.0))
y = Pf[:, 1]
band = (sf['band'] > 0.5) & ok
res = []
for p in range(0, 132, 3):
    sel = band & (np.abs(phi - p) < 1.5)
    if sel.sum() > 15:
        res.append((p, float(np.percentile(y[sel], 97)), float(np.percentile(y[sel], 3)), int(sel.sum())))
for r in res: print('phi %3d  top %.1f  bot %.1f  n %d' % r)
eye = (sf['eye'] > 0.5) & ok & (Pf[:, 0] < 0)
pe = Pf[eye]
print('eye centroid (right side)', pe.mean(0).round(2), 'n', eye.sum(), 'z range', pe[:, 2].min().round(1), pe[:, 2].max().round(1), 'y range', pe[:, 1].min().round(1), pe[:, 1].max().round(1), 'x range', pe[:,0].min().round(1), pe[:,0].max().round(1))
json.dump({'band': res, 'eye_c': pe.mean(0).tolist(), 'eye_zr': [float(pe[:,2].min()), float(pe[:,2].max())], 'eye_yr': [float(pe[:,1].min()), float(pe[:,1].max())]}, open('/home/claude/work/face_measure.json','w'))
