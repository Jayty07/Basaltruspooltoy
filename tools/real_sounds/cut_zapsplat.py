"""ZapSplat inflatable sounds -> extra clips for the avatar's random pools (kept out of the public repo).
Names start with the pool prefix (limb_creak / voice_creak / nose_squeak) so the setup adds them automatically."""
import sys, os, numpy as np
from scipy.io import wavfile
from scipy import signal, ndimage
SRC, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
SR = 48000
def load(n):
    sr, x = wavfile.read(os.path.join(SRC, n)); assert sr == SR; return x.astype(np.float64)
S1 = load('infalted_rubber_toy_stress_squeak_001.wav'); S2 = load('infalted_rubber_toy_stress_squeak_002.wav')
S3 = load('infalted_rubber_toy_stress_squeak_003.wav'); LILO = load('inflated_rubber_ring_or_lilo_movement_handling_004.wav')
def highpass(y, fc=55):
    b, a = signal.butter(2, fc / (SR / 2), 'high'); return signal.filtfilt(b, a, y)
def denoise(y, prof, over=1.5, floor=0.15, nper=1024):
    f, t, Z = signal.stft(y, SR, nperseg=nper, noverlap=nper * 3 // 4)
    g = np.clip(1 - over * prof[:, None] / (np.abs(Z) + 1e-12), floor, 1.0)
    g = ndimage.uniform_filter(g, size=(3, 3))
    _, out = signal.istft(Z * g, SR, nperseg=nper, noverlap=nper * 3 // 4); return out[:len(y)]
def quiet_profile(x, pct=12):
    f, t, Z = signal.stft(x, SR, nperseg=1024, noverlap=768); m = np.abs(Z); e = m.sum(0)
    return np.median(m[:, e <= np.percentile(e, pct)], axis=1)
def trim(y, top_db=42, pre=0.008, post=0.04):
    env = ndimage.maximum_filter1d(np.abs(y), int(0.004 * SR)); idx = np.nonzero(env > env.max() * 10 ** (-top_db / 20))[0]
    return y[max(0, idx[0] - int(pre * SR)):min(len(y), idx[-1] + int(post * SR))]
def fades(y, fin=0.003, fout=0.03):
    y = y.copy(); i = int(fin * SR); o = min(int(fout * SR), len(y) // 3)
    y[:i] *= np.linspace(0, 1, i) ** 2; y[-o:] *= np.linspace(1, 0, o) ** 1.5; return y
def part(x, t0, t1):
    return x[int(t0 * SR):int(t1 * SR)]
def limit(y, ceiling, look=0.002, release=0.04):
    L = int(look * SR); need = ndimage.maximum_filter1d(np.maximum(np.abs(y) / ceiling, 1.0), 2 * L + 1)
    g = 1 / need; a = np.exp(-1 / (release * SR)); out = np.empty_like(g); cur = 1.0
    for i, v in enumerate(g):
        cur = v if v < cur else a * cur + (1 - a) * v; out[i] = cur
    return y * out
def level(clips, rms_db, peak_db=-1.0, max_gr_db=9.0):
    ceil = 10 ** (peak_db / 20); res = []
    for y in clips:
        y = y / (np.max(np.abs(y)) + 1e-12) * ceil
        g = min(max(10 ** (rms_db / 20) / (np.sqrt(np.mean(y ** 2)) + 1e-12), 1.0), 10 ** (max_gr_db / 20))
        res.append(limit(y * g, ceil))
    return res
def save(name, y):
    wavfile.write(os.path.join(OUT, name + '.wav'), SR, np.clip(y * 32767, -32768, 32767).astype(np.int16))
    print(f'{name:22s} {len(y) / SR:.2f}s rms {20 * np.log10(np.sqrt(np.mean(y ** 2)) + 1e-12):6.1f} dB')
def burst(x, t0, t1, after=0.2):
    """single squeak burst: from just before its onset, with its decay"""
    seg = x[int(t0 * SR):int(t1 * SR)]
    env = ndimage.uniform_filter1d(np.abs(seg), int(0.005 * SR)); k = int(np.argmax(env)); on = k
    while on > 0 and env[on] > env[k] * 0.1: on -= 1
    a = int(t0 * SR) + max(0, on - int(0.008 * SR))
    return fades(highpass(x[a:a + int(after * SR)]), fout=0.05)
lp = quiet_profile(LILO)
limb = [fades(trim(highpass(S3))),                                  # rapid squeaks opening into a long squeal
        fades(trim(highpass(S1))),                                  # sustained squeal + chirp
        fades(trim(highpass(S2))),                                  # squeak, then a train of short squeaks
        fades(trim(denoise(highpass(part(LILO, 0.18, 1.27)), lp))),  # lilo handling creak
        fades(trim(denoise(highpass(part(LILO, 1.72, 2.78)), lp)))]
voice = [burst(S2, 0.22, 0.30, 0.12), burst(S2, 0.39, 0.47, 0.12), burst(S2, 0.51, 0.59, 0.12), burst(S2, 0.61, 0.69, 0.12)]
nose = [fades(trim(highpass(part(S2, 0.0, 0.17))), fout=0.03)]                     # clean tonal squeak
for i, y in enumerate(level(limb, -15), 1): save(f'limb_creak_zs_{i}', y)
for i, y in enumerate(level(voice, -16), 1): save(f'voice_creak_zs_{i}', y)
for i, y in enumerate(level(nose, -13), 1): save(f'nose_squeak_zs_{i}', y)
