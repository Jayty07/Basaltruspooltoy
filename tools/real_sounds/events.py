import json, numpy as np
from scipy import ndimage
S = np.load('/home/claude/realsnd/work/scan.npz'); Y = np.load('/home/claude/realsnd/work/yin.npz')
rms = S['rms_db']; cen = S['cen']; H, W, sr = int(S['H']), int(S['W']), int(S['sr']); fps = sr / H
f0 = Y['f0']; ap = Y['ap']; n = min(len(rms), len(f0)); rms, cen, f0, ap = rms[:n], cen[:n], f0[:n], ap[:n]
floor = ndimage.percentile_filter(rms, 15, size=int(4 * fps)); snr = rms - floor
ti = (np.arange(n) * H + W / 2) / sr
cr = np.interp(ti, np.arange(len(S['creak'])) * 0.01 + 0.06, S['creak'])
tonal = (ap < 0.25) & (f0 >= 150) & (f0 <= 1600)
m = ndimage.binary_closing(snr > 8, np.ones(12))
lab, k = ndimage.label(m)
ev = []
for sl in ndimage.find_objects(lab):
    a, b = sl[0].start, sl[0].stop
    dur = (b - a) / fps
    if dur < 0.12: continue
    s = slice(a, b); act = snr[s] > 8
    tf = float((tonal[s] & act).sum() / max(act.sum(), 1))
    tv = tonal[s] & act
    q = dict(t0=float(ti[a] - W / 2 / sr), t1=float(ti[b - 1] + W / 2 / sr), dur=float(dur), snr=float(np.percentile(snr[s], 75)),
             peak=float(rms[s].max()), tonal=tf, creak=float(np.median(cr[s][act])) if act.any() else 0.0,
             f0=float(np.median(f0[s][tv])) if tv.any() else 0.0,
             f0lo=float(np.percentile(f0[s][tv], 10)) if tv.any() else 0.0, f0hi=float(np.percentile(f0[s][tv], 90)) if tv.any() else 0.0,
             cen=float(np.median(cen[s][act])) if act.any() else 0.0)
    q['kind'] = 'squeak' if tf >= 0.5 else ('creak' if (tf < 0.35 and q['creak'] >= 0.3) else 'other')
    ev.append(q)
json.dump(ev, open('/home/claude/realsnd/work/events.json', 'w'))
from collections import Counter
print('events >= 0.12 s:', len(ev), Counter(e['kind'] for e in ev))
for kind, key in (('squeak', lambda e: -(e['dur'] ** 1.0 * e['tonal'] * max(e['snr'], 0))), ('creak', lambda e: -(e['dur'] * e['creak'] * max(e['snr'], 0)))):
    rk = sorted([e for e in ev if e['kind'] == kind], key=key)
    print(f'\n{kind}: {len(rk)}  (durations pct 50/90/max: {np.percentile([e["dur"] for e in rk], [50, 90, 100]).round(2) if rk else "-"})')
    for e in rk[:25]:
        print(f"  {e['t0']:8.2f}-{e['t1']:8.2f}  dur {e['dur']:.2f}  snr {e['snr']:4.1f}  peak {e['peak']:5.1f}dB  tonal {e['tonal']:.2f}  creak {e['creak']:.2f}  f0 {e['f0']:5.0f} ({e['f0lo']:4.0f}-{e['f0hi']:4.0f})  cen {e['cen']:5.0f}")
