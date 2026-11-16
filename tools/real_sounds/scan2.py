"""YIN pitch + periodicity per 5 ms frame (40 ms window)."""
import sys, numpy as np
from scipy.io import wavfile
sr, x = wavfile.read(sys.argv[1]); x = x.astype(np.float64)
H = 240; W = 1920; TMAX = int(sr / 70); TMIN = int(sr / 1600)
nfr = (len(x) - W - TMAX) // H
f0 = np.zeros(nfr, np.float32); ap = np.ones(nfr, np.float32)
CH = 3000
for c in range(0, nfr, CH):
    idx = np.arange(c, min(nfr, c + CH))
    fr = np.stack([x[i * H:i * H + W + TMAX] for i in idx])          # frame + max lag
    N = W
    # difference function d(tau) = sum_{j<N} (x_j - x_{j+tau})^2 via FFT cross-correlation
    L = 1 << int(np.ceil(np.log2(N + TMAX + N)))
    A = np.fft.rfft(fr[:, :N], L, axis=1); B = np.fft.rfft(fr, L, axis=1)
    r = np.fft.irfft(np.conj(A) * B, L, axis=1)[:, :TMAX]            # r(tau) = sum x_j x_{j+tau}
    cs = np.cumsum(fr ** 2, axis=1)
    e0 = cs[:, N - 1]
    taus = np.arange(TMAX)
    e_tau = cs[:, N - 1 + taus] - np.concatenate([np.zeros((len(idx), 1)), cs[:, taus[1:] - 1]], 1)
    d = e0[:, None] + e_tau - 2 * r
    d[:, 0] = 0
    cm = np.cumsum(d[:, 1:], axis=1) / np.arange(1, TMAX)
    dn = np.ones_like(d); dn[:, 1:] = d[:, 1:] / (cm + 1e-12)
    for j in range(len(idx)):
        row = dn[j]
        cand = np.nonzero(row[TMIN:] < 0.2)[0]
        if len(cand):
            t0 = TMIN + cand[0]
            while t0 + 1 < TMAX and row[t0 + 1] < row[t0]: t0 += 1
        else:
            t0 = TMIN + np.argmin(row[TMIN:])
        # parabolic refinement
        if 1 <= t0 < TMAX - 1:
            a_, b_, c_ = row[t0 - 1], row[t0], row[t0 + 1]
            den = a_ - 2 * b_ + c_
            tt = t0 + (0.5 * (a_ - c_) / den if abs(den) > 1e-12 else 0)
        else:
            tt = t0
        f0[idx[j]] = sr / tt; ap[idx[j]] = row[t0]
np.savez('/home/claude/realsnd/work/yin.npz', f0=f0, ap=ap, H=H, W=W)
print('ok', nfr)
