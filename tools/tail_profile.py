import model, numpy as np
from scipy.signal import argrelextrema
from scipy.ndimage import gaussian_filter1d
M = model.load(); names = M['bone_names']
D = np.load('/home/claude/work/bake_2048.npz')
P = D['P']; W = D['W'].astype(np.float32)
tail_idx = [i for i,n in enumerate(names) if n in ['spine.%03d'%k for k in range(6,17)]]
tw = W[:, tail_idx].sum(1)
sel = (tw > 0.5) & (P[:,2] < -20)
pt = P[sel]
zb = np.arange(-475, -20, 0.5)
mx = np.full(len(zb), np.nan); ybot = np.full(len(zb), np.nan); yc = np.full(len(zb), np.nan)
for i,z in enumerate(zb):
    m = np.abs(pt[:,2]-z) < 0.4
    if m.sum() < 20: continue
    p = pt[m]
    mx[i] = np.abs(p[:,0]).max()
    ybot[i] = p[:,1].min()
    side = np.abs(p[:,0]) > 0.9*mx[i]
    yc[i] = p[side,1].mean()
ok = ~np.isnan(mx)
sm = gaussian_filter1d(np.interp(zb, zb[ok], mx[ok]), 1.0)
mins = argrelextrema(sm, np.less, order=8)[0]
mins = [i for i in mins if zb[i] < -40]
print('grooves z:', [round(float(zb[i]),1) for i in mins])
print('depth:', [round(float(np.max(sm[max(0,i-20):i+20]) - sm[i]),2) for i in mins])
for z in [-40,-60,-80,-100,-150,-200,-250,-300,-350,-400,-450,-470]:
    i = np.argmin(np.abs(zb-z)); print('z',z,'halfwidth',round(float(mx[i]),1),'ybot',round(float(ybot[i]),1),'ycenter',round(float(yc[i]),1))
np.savez('/home/claude/work/tail_profile.npz', zb=zb, mx=sm, ybot=np.interp(zb, zb[ok], ybot[ok]), yc=np.interp(zb, zb[ok], yc[ok]), grooves=zb[mins])
