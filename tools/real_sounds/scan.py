"""Frame-by-frame scan: level, pitch/periodicity (squeak), envelope pulse regularity (creak)."""
import sys, numpy as np
from scipy.io import wavfile
from scipy import signal, ndimage
sr, x = wavfile.read(sys.argv[1]); x = x.astype(np.float32)
H = 240; W = 2048
nfr = (len(x) - W) // H
win = np.hanning(W).astype(np.float32)
lo, hi = int(sr / 1500), int(sr / 80)
freqs = np.fft.rfftfreq(W, 1 / sr)
band = (freqs > 150) & (freqs < 8000)
rms_db = np.zeros(nfr, np.float32); per = np.zeros(nfr, np.float32); f0 = np.zeros(nfr, np.float32)
cen = np.zeros(nfr, np.float32); flat = np.zeros(nfr, np.float32)
CH = 4000
for c in range(0, nfr, CH):
    idx = np.arange(c, min(nfr, c + CH))
    fr = np.stack([x[i * H:i * H + W] for i in idx]) * win
    rms_db[idx] = 10 * np.log10((fr ** 2).mean(1) + 1e-12)
    F = np.fft.rfft(fr, 2 * W, axis=1)
    P2 = np.abs(F) ** 2
    ac = np.fft.irfft(P2, axis=1)[:, :W]
    # unbiased-ish: divide by overlap of the window with itself
    norm = np.fft.irfft(np.abs(np.fft.rfft(win, 2 * W)) ** 2)[:W]
    acn = ac / (ac[:, :1] + 1e-12) / np.maximum(norm / norm[0], 0.05)
    seg = acn[:, lo:hi]
    k = np.argmax(seg, 1)
    best = seg[np.arange(len(idx)), k]
    # prefer the shortest lag whose peak is within 90 % of the best (avoid octave-down errors)
    kk = k.copy()
    for j in range(len(idx)):
        pk = signal.find_peaks(seg[j], height=best[j] * 0.9)[0]
        if len(pk): kk[j] = pk[0]
    per[idx] = seg[np.arange(len(idx)), kk]; f0[idx] = sr / (kk + lo)
    Pm = np.abs(np.fft.rfft(fr, axis=1)) ** 2
    Pb = Pm[:, band] + 1e-14
    cen[idx] = (Pb * freqs[band]).sum(1) / Pb.sum(1)
    flat[idx] = np.exp(np.log(Pb).mean(1)) / Pb.mean(1)
    print(f'{c}/{nfr}', flush=True) if c % 40000 == 0 else None
# creak: regularity of the high-band envelope at pulse rates 18-160 Hz (100 ms windows, 10 ms hop)
b, a = signal.butter(4, 400 / (sr / 2), 'high'); xh = signal.filtfilt(b, a, x)
envl = np.abs(xh); b, a = signal.butter(2, 600 / (sr / 2)); envl = signal.filtfilt(b, a, envl)
d = 12; envd = envl[::d]; srd = sr / d                               # 4 kHz envelope
Wc = int(0.12 * srd); Hc = int(0.01 * srd)
nc = (len(envd) - Wc) // Hc
lag_lo, lag_hi = int(srd / 160), int(srd / 18)
creak = np.zeros(nc, np.float32); prate = np.zeros(nc, np.float32)
for c in range(0, nc, 20000):
    idx = np.arange(c, min(nc, c + 20000))
    fr = np.stack([envd[i * Hc:i * Hc + Wc] for i in idx]); fr = fr - fr.mean(1, keepdims=True)
    ac = np.fft.irfft(np.abs(np.fft.rfft(fr, 2 * Wc, axis=1)) ** 2, axis=1)[:, :Wc]
    ac = ac / (ac[:, :1] + 1e-12)
    seg = ac[:, lag_lo:lag_hi]; k = np.argmax(seg, 1)
    creak[idx] = seg[np.arange(len(idx)), k]; prate[idx] = srd / (k + lag_lo)
np.savez('/home/claude/realsnd/work/scan.npz', rms_db=rms_db, per=per, f0=f0, cen=cen, flat=flat, creak=creak, prate=prate, H=H, W=W, sr=sr)
print('done', nfr, nc)
