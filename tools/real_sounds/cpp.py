import sys, numpy as np
from scipy.io import wavfile
def cpp_track(x, sr, W=2048, H=480, fmin=150, fmax=1600):
    win = np.hanning(W)
    n = (len(x) - W) // H
    out = np.zeros(n, np.float32); q0 = np.zeros(n, np.float32)
    qlo, qhi = int(sr / fmax), int(sr / fmin)
    qs = np.arange(qlo, qhi)
    for c in range(0, n, 4000):
        idx = np.arange(c, min(n, c + 4000))
        fr = np.stack([x[i * H:i * H + W] for i in idx]) * win
        spec = 20 * np.log10(np.abs(np.fft.rfft(fr, axis=1)) + 1e-9)
        cep = np.fft.irfft(spec, axis=1)[:, :W // 2]
        seg = cep[:, qlo:qhi]
        k = np.argmax(seg, 1); pk = seg[np.arange(len(idx)), k]
        # regression line over the searched quefrency range
        A = np.vstack([qs, np.ones_like(qs)]).T
        coef, *_ = np.linalg.lstsq(A, seg.T, rcond=None)
        base = coef[0] * (k + qlo) + coef[1]
        out[idx] = pk - base; q0[idx] = sr / (k + qlo)
    return out, q0
if __name__ == '__main__':
    sr, x = wavfile.read(sys.argv[1]); x = x.astype(np.float64)
    c, f = cpp_track(x, sr)
    np.savez(sys.argv[2], cpp=c, f0=f)
    print(sys.argv[1].split('/')[-1], 'frames', len(c), 'cpp pct 50/90/99/max', np.percentile(c, [50, 90, 99, 100]).round(3))
