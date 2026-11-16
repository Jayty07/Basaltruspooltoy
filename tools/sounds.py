"""Synthesizes the vinyl/pooltoy sound set (44.1 kHz mono 16-bit WAV):
   nose squeaks (3), limb pressure squeaks/creaks (5), vinyl 'voice' syllables (6)."""
import numpy as np, wave, os
from scipy import signal

SR = 44100
OUT = "/home/claude/work/sounds"
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(42)


def env_adsr(n, a, d, s, r, sustain=0.8):
    t = np.arange(n) / SR
    e = np.ones(n) * sustain
    A = int(a * SR); D = int(d * SR); R = int(r * SR)
    e[:A] = np.linspace(0, 1, A) ** 1.5 if A > 0 else e[:A]
    if D > 0:
        e[A:A + D] = np.linspace(1, sustain, D)
    if R > 0:
        e[-R:] *= np.linspace(1, 0, R) ** 1.3
    return e


def osc(freq_curve, harm, phase_noise=0.0):
    """Band-limited-ish harmonic oscillator following an instantaneous frequency curve."""
    ph = 2 * np.pi * np.cumsum(freq_curve) / SR
    if phase_noise:
        ph += phase_noise * np.cumsum(rng.normal(size=len(ph))) / np.sqrt(SR) * 40
    y = np.zeros_like(ph)
    for k, amp in enumerate(harm, start=1):
        mask = (freq_curve * k) < SR * 0.45
        y += amp * np.sin(k * ph) * mask
    return y


def bandpass(x, lo, hi, order=2):
    b, a = signal.butter(order, [lo / (SR / 2), hi / (SR / 2)], btype="band")
    return signal.lfilter(b, a, x)


def resonator(x, f, q):
    w0 = 2 * np.pi * f / SR
    alpha = np.sin(w0) / (2 * q)
    b = np.array([alpha, 0, -alpha]); a = np.array([1 + alpha, -2 * np.cos(w0), 1 - alpha])
    return signal.lfilter(b / a[0], a / a[0], x)


def stick_slip(dur, rate0, rate1, jitter=0.25, decay=0.004):
    """Train of friction 'slips' (creak): impulses at a gliding rate, each a short decaying burst."""
    n = int(dur * SR)
    y = np.zeros(n)
    t = 0.0
    while t < dur:
        u = t / dur
        rate = rate0 + (rate1 - rate0) * u
        idx = int(t * SR)
        L = int(decay * 6 * SR)
        seg = np.exp(-np.arange(L) / (decay * SR)) * (rng.uniform(0.6, 1.0))
        seg *= np.sign(rng.normal()) if rng.random() < 0.15 else 1
        end = min(n, idx + L)
        y[idx:end] += seg[:end - idx]
        t += (1.0 / rate) * (1 + jitter * rng.normal())
        t = max(t, idx / SR + 1e-4)
    return y


def finish(x, peak_db=-3.0, fade=0.006):
    x = x - np.mean(x)
    F = int(fade * SR)
    x[:F] *= np.linspace(0, 1, F)
    x[-F:] *= np.linspace(1, 0, F)
    x = x / (np.max(np.abs(x)) + 1e-9) * (10 ** (peak_db / 20))
    return x


def save(name, x):
    x16 = np.clip(x * 32767, -32768, 32767).astype(np.int16)
    with wave.open(f"{OUT}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(x16.tobytes())
    print(name, f"{len(x) / SR:.2f}s")


# ---------------------------------------------------------------- nose squeaks (squeaker-toy whistle)
def squeaker(dur, f_start, f_peak, f_end, wobble=6.0, air=0.08, harm=(1, 0.55, 0.32, 0.18, 0.1, 0.06)):
    n = int(dur * SR); t = np.arange(n) / SR; u = t / dur
    f = np.where(u < 0.25, f_start + (f_peak - f_start) * np.sin(np.pi / 2 * u / 0.25),
                 f_peak + (f_end - f_peak) * np.clip((u - 0.25) / 0.75, 0, 1) ** 1.4)
    f = f * (1 + 0.012 * np.sin(2 * np.pi * wobble * t))
    tone = osc(f, harm, phase_noise=0.02)
    noise = bandpass(rng.normal(size=n), 1800, 7000) * air
    e = env_adsr(n, 0.012, 0.05, 0.75, 0.06)
    return (tone + noise) * e


save("nose_squeak_1", finish(squeaker(0.22, 1500, 2350, 1950)))
a = squeaker(0.16, 1300, 2100, 1900); b = squeaker(0.24, 1700, 2600, 2100)
save("nose_squeak_2", finish(np.concatenate([a, np.zeros(int(0.035 * SR)), b])))
save("nose_squeak_3", finish(squeaker(0.30, 1050, 1650, 1250, wobble=9, harm=(1, 0.75, 0.5, 0.35, 0.2, 0.12, 0.08))))


# ---------------------------------------------------------------- vinyl pressure squeaks / creaks (limbs)
def rub_squeak(dur, f0, f1, rough=0.35, res=(900, 2200)):
    n = int(dur * SR); t = np.arange(n) / SR; u = t / dur
    f = f0 * (f1 / f0) ** u
    f *= 1 + 0.03 * np.sin(2 * np.pi * 23 * t) + 0.02 * rng.normal(size=n).cumsum() / np.sqrt(n) * 3
    tone = osc(f, (1, 0.6, 0.45, 0.3, 0.2, 0.12), phase_noise=rough * 0.05)
    am = 1 + rough * np.sin(2 * np.pi * rng.uniform(28, 45) * t + rng.uniform(0, 6))
    x = tone * am
    x = resonator(x, res[0], 3.0) * 0.6 + resonator(x, res[1], 4.0) * 0.4 + x * 0.25
    x += bandpass(rng.normal(size=n), 1200, 6000) * 0.05
    return x * env_adsr(n, 0.02, 0.06, 0.8, 0.07)


def creak(dur, r0, r1, f_res=(520, 1350, 2600), decay=0.0035):
    x = stick_slip(dur, r0, r1, decay=decay)
    y = sum(resonator(x, f, q) * g for f, q, g in zip(f_res, (8, 10, 12), (1.0, 0.6, 0.3)))
    n = len(y)
    return y * env_adsr(n, 0.03, 0.08, 0.85, 0.09)


def groan(dur, f0, f1):
    n = int(dur * SR); t = np.arange(n) / SR; u = t / dur
    f = f0 + (f1 - f0) * u + 4 * np.sin(2 * np.pi * 5 * t)
    src = osc(f, [1 / k ** 0.8 for k in range(1, 26)], phase_noise=0.06)
    src += stick_slip(dur, f0 * 0.9, f1 * 0.9, jitter=0.08, decay=0.002) * 0.6
    y = resonator(src, 420, 5) + resonator(src, 980, 7) * 0.7 + resonator(src, 2100, 9) * 0.35
    return y * env_adsr(n, 0.05, 0.1, 0.8, 0.12)


save("limb_creak_1", finish(rub_squeak(0.24, 620, 1150)))                              # short rubbery squeak
save("limb_creak_2", finish(creak(0.58, 38, 95)))                                      # long stick-slip creak
d1 = rub_squeak(0.13, 780, 1050, rough=0.25); d2 = rub_squeak(0.17, 900, 1300, rough=0.3)
save("limb_creak_3", finish(np.concatenate([d1, np.zeros(int(0.03 * SR)), d2])))       # double squeak
save("limb_creak_4", finish(groan(0.48, 175, 138)))                                    # low stretchy groan
sq = rub_squeak(0.32, 1300, 1900, rough=0.6, res=(1600, 3100)) + creak(0.32, 70, 120, f_res=(900, 2000, 3600)) * 0.5
save("limb_creak_5", finish(sq))                                                       # squealing rub


# ---------------------------------------------------------------- vinyl 'voice' syllables (squeaky talking)
def syllable(dur, f0, f1, vowel):
    n = int(dur * SR); t = np.arange(n) / SR; u = t / dur
    f = f0 + (f1 - f0) * np.sin(np.pi * u) * 0.8 + (f1 - f0) * 0.2 * u
    src = osc(f, [1 / k for k in range(1, 18)], phase_noise=0.03)
    src += stick_slip(dur, f0 * 0.25, f1 * 0.25, jitter=0.1, decay=0.0015) * 0.35
    F1, F2 = vowel
    y = resonator(src, F1, 6) + resonator(src, F2, 9) * 0.8 + resonator(src, 2900, 12) * 0.25
    return y * env_adsr(n, 0.015, 0.04, 0.85, 0.05)


VOWELS = [(500, 1500), (700, 1200), (350, 2200), (450, 900), (600, 1800), (400, 1700)]
specs = [(0.16, 520, 760), (0.22, 430, 640), (0.12, 610, 820), (0.28, 380, 560), (0.18, 560, 900), (0.14, 480, 700)]
for i, ((dur, f0, f1), v) in enumerate(zip(specs, VOWELS), start=1):
    save(f"voice_creak_{i}", finish(syllable(dur, f0, f1, v), peak_db=-4.0))
