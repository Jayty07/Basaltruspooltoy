"""Cuts the real pooltoy/rubber recordings into the avatar's sound slots.

Picks (found by spectrogram analysis of the user's recordings):
  limb_creak_1-5  long creaks / squeak runs from pooltoy_sounds + the Rubber_Squeak_1 creak
  voice_creak_1-6 short squeaky chirps from pooltoy_sounds (vinyl voice syllables)
  nose_squeak_1-3 the Nose_Squeak recording, plus a deeper take and a double squeak
Each cut: gentle spectral noise reduction (noise profile from quiet frames nearby), 55 Hz high-pass,
tight trim to the sound, short fades, then loudness matching within the set.
"""
import sys, os, numpy as np
from scipy.io import wavfile
from scipy import signal, ndimage

SRC, OUTDIR = sys.argv[1], sys.argv[2]
os.makedirs(OUTDIR, exist_ok=True)
SR = 48000


def load(name):
    sr, x = wavfile.read(os.path.join(SRC, name))
    assert sr == SR
    return x.astype(np.float64)


POOL = load('pooltoy.wav'); RUBBER = load('rubber.wav'); NOSE = load('nose.wav')


def noise_profile(x, t0, t1, span=4.0, nper=1024):
    """Median magnitude spectrum of the quietest frames within +-span s of the cut."""
    a = max(0, int((t0 - span) * SR)); b = min(len(x), int((t1 + span) * SR))
    f, t, Z = signal.stft(x[a:b], SR, nperseg=nper, noverlap=nper * 3 // 4)
    mag = np.abs(Z)
    e = mag.sum(0)
    quiet = e <= np.percentile(e, 20)
    return np.median(mag[:, quiet], axis=1)


def denoise(seg, prof, nper=1024, over=1.6, floor=0.12):
    f, t, Z = signal.stft(seg, SR, nperseg=nper, noverlap=nper * 3 // 4)
    mag = np.abs(Z) + 1e-12
    g = np.clip(1 - over * prof[:, None] / mag, floor, 1.0)
    g = ndimage.uniform_filter(g, size=(3, 3))               # smooth the mask: no musical noise
    _, y = signal.istft(Z * g, SR, nperseg=nper, noverlap=nper * 3 // 4)
    return y[:len(seg)]


def trim(y, pre=0.012, post=0.035, top_db=38):
    env = ndimage.maximum_filter1d(np.abs(y), int(0.004 * SR))
    thr = env.max() * 10 ** (-top_db / 20)
    idx = np.nonzero(env > thr)[0]
    a = max(0, idx[0] - int(pre * SR)); b = min(len(y), idx[-1] + int(post * SR))
    return y[a:b]


def fades(y, fin=0.004, fout=0.025):
    y = y.copy()
    i = int(fin * SR); o = min(int(fout * SR), len(y) // 3)
    y[:i] *= np.linspace(0, 1, i) ** 2
    y[-o:] *= np.linspace(1, 0, o) ** 1.5
    return y


def highpass(y, fc=55):
    b, a = signal.butter(2, fc / (SR / 2), 'high')
    return signal.filtfilt(b, a, y)


def cut_pool(t0, t1, pad=0.06):
    a = int((t0 - pad) * SR); b = int((t1 + pad) * SR)
    seg = POOL[a:b]
    y = denoise(seg, noise_profile(POOL, t0, t1))
    return fades(trim(highpass(y)))


def chirp(t0, t1, before=0.015, after=0.2):
    """One squeaky chirp: centred on the loudest burst inside [t0, t1], with its natural decay."""
    y = cut_pool(t0 - 0.05, t1 + 0.25, pad=0.0)
    env = ndimage.uniform_filter1d(np.abs(y), int(0.01 * SR))
    lim = int((t1 - t0 + 0.05) * SR)
    k = int(np.argmax(env[:max(lim, 1)]))
    on = k
    while on > 0 and env[on] > env[k] * 0.12: on -= 1
    a = max(0, on - int(before * SR)); b = min(len(y), on + int(after * SR))
    return fades(y[a:b], fout=0.04)


def clean_file(x, dn=True):
    y = highpass(x)
    if dn:
        # the short files have little silence: profile from their quietest 15 % of frames
        f, t, Z = signal.stft(x, SR, nperseg=1024, noverlap=768)
        mag = np.abs(Z); e = mag.sum(0)
        prof = np.median(mag[:, e <= np.percentile(e, 15)], axis=1)
        y = denoise(y, prof, over=1.2, floor=0.2)
    return fades(trim(y, top_db=45), fout=0.012)


def pitch(y, semitones):
    """Resample-based pitch change (duration changes too, like a real slower/faster squeak)."""
    r = 2 ** (-semitones / 12)
    up, down = int(round(r * 400)), 400
    return signal.resample_poly(y, up, down)


def limit(y, ceiling, look=0.002, release=0.04):
    """Look-ahead peak limiter: clicks get turned down, the body of the sound doesn't."""
    L = int(look * SR)
    need = np.maximum(np.abs(y) / ceiling, 1.0)
    need = ndimage.maximum_filter1d(need, 2 * L + 1)               # react before the peak
    g = 1 / need
    a = np.exp(-1 / (release * SR))
    out = np.empty_like(g); cur = 1.0
    for i, v in enumerate(g):                                     # instant attack, smooth release
        cur = v if v < cur else a * cur + (1 - a) * v
        out[i] = cur
    return y * out


def level(clips, rms_db, peak_db=-1.0, max_gr_db=9.0):
    """Same loudness across a set: push to the RMS target, limiting peaks by up to max_gr_db."""
    out = []
    ceil = 10 ** (peak_db / 20)
    for y in clips:
        y = y / (np.max(np.abs(y)) + 1e-12) * ceil
        g = 10 ** (rms_db / 20) / (np.sqrt(np.mean(y ** 2)) + 1e-12)
        g = min(max(g, 1.0), 10 ** (max_gr_db / 20))
        out.append(limit(y * g, ceil))
    return out


def save(name, y):
    x16 = np.clip(y * 32767, -32768, 32767).astype(np.int16)
    wavfile.write(os.path.join(OUTDIR, name + '.wav'), SR, x16)
    print(f'{name:16s} {len(y) / SR:.2f}s  rms {20 * np.log10(np.sqrt(np.mean(y ** 2)) + 1e-12):6.1f} dB  peak {np.max(np.abs(y)):.2f}')


# ---------------------------------------------------------------- picks
limb = [
    cut_pool(499.62, 500.16),        # long, steady stretchy creak
    cut_pool(30.06, 30.57),          # dense rubbing creak
    cut_pool(56.71, 57.77),          # run of squeaky chirps (back-and-forth rub)
    cut_pool(518.38, 519.39),        # long creak, 1 s
    clean_file(RUBBER),              # Rubber_Squeak_1
]
voice = [chirp(57.30, 57.58), chirp(411.50, 411.83), chirp(70.95, 71.23),
         chirp(522.62, 522.84), chirp(336.33, 336.56), chirp(47.40, 47.62)]
n0 = clean_file(NOSE, dn=False)
nose = [n0, pitch(n0, -2.0), np.concatenate([n0, np.zeros(int(0.06 * SR)), pitch(n0, -1.0)])]

for i, y in enumerate(level(limb, -15), 1): save(f'limb_creak_{i}', y)
for i, y in enumerate(level(voice, -16), 1): save(f'voice_creak_{i}', y)
for i, y in enumerate(level(nose, -13), 1): save(f'nose_squeak_{i}', y)
