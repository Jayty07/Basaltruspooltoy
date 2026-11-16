"""Balloon-like vinyl sound set for the Basaultus pooltoy (48 kHz mono 16-bit WAV).

Model: a stick-slip friction pulse train (the rubbing finger / skin catching and releasing the vinyl)
excites the resonances of a large air-filled vinyl body. The pitch glides and snaps between modes the
way a real balloon squeak does, the onset and release are irregular, every slip adds a little friction
grit, pressing the body adds a low air "whump", and a short cavity reverb gives the hollow inside-an-
inflatable sound. Everything sits much lower than the old squeaker-toy set (fundamentals ~80-500 Hz).

   nose_squeak_1-3   boop on the nose: short honky balloon squeaks
   limb_creak_1-5    limbs moving: deep pressure squeaks, stick-slip creaks, stretchy groans
   voice_creak_1-6   vinyl voice: rubbery balloon "syllables" played while talking
"""
import numpy as np, wave, os
from scipy import signal

SR = 48000
OUT = "/home/claude/work/sounds"
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)

# resonances of a big inflated vinyl body (Hz, Q, gain); scaled per sound
BODY = [(118, 7, 0.85), (196, 8, 1.0), (292, 9, 0.95), (410, 10, 0.9), (560, 11, 0.8), (745, 12, 0.66),
        (980, 13, 0.52), (1270, 14, 0.42), (1650, 15, 0.32), (2150, 16, 0.22), (2800, 16, 0.13), (3600, 16, 0.07)]


# ------------------------------------------------------------------ building blocks
def contour(points, dur, wobble=(5.5, 0.012), drift=0.02):
    """Pitch curve through (time fraction, Hz) points, eased in log-frequency, plus hand wobble and drift.
    Two points very close together make a mode jump."""
    n = int(dur * SR); u = np.arange(n) / n
    ts = np.array([p[0] for p in points], float); lf = np.log([p[1] for p in points])
    i = np.clip(np.searchsorted(ts, u, side="right") - 1, 0, len(ts) - 2)
    w = np.clip((u - ts[i]) / np.maximum(ts[i + 1] - ts[i], 1e-9), 0, 1)
    w = 0.5 - 0.5 * np.cos(np.pi * w)
    f = np.exp(lf[i] * (1 - w) + lf[i + 1] * w)
    t = np.arange(n) / SR
    rate, depth = wobble
    f *= 1 + depth * np.sin(2 * np.pi * rate * t + rng.uniform(0, 2 * np.pi))
    slow = signal.lfilter([0.002], [1, -0.998], rng.normal(size=n))
    f *= 1 + drift * slow / (np.std(slow) + 1e-9) * 0.5
    return f


def pulse(frac, rise, fall):
    """One slip: a fast rise and a ringing exponential release, placed at a fractional sample offset."""
    L = int((rise * 4 + fall * 7) * SR) + 2
    t = (np.arange(L) - frac) / SR
    t = np.maximum(t, 0)
    p = (1 - np.exp(-t / rise)) * np.exp(-t / fall)
    return p - p.mean() * 0.15


def slips(f, jit=(0.12, 0.025, 0.10), shimmer=0.12, rise=0.00012, fall=0.0009, miss=0.03, sub=0.0):
    """Stick-slip pulse train following the pitch curve f. Irregular at the start and end (catching and
    letting go), steadier in the middle; optional period-doubling (sub) for a growly lock."""
    n = len(f)
    y = np.zeros(n + int(0.03 * SR))
    act = np.zeros_like(y)
    t = rng.uniform(0, SR / max(f[0], 1.0))
    k = 0
    while t < n:
        i = int(t); u = i / n
        j = jit[1] + (jit[0] - jit[1]) * np.exp(-u / 0.09) + (jit[2] - jit[1]) * np.exp(-(1 - u) / 0.12)
        a = max(0.15, 1 + shimmer * rng.normal())
        if rng.random() < miss:
            a *= 0.25
        p = pulse(t - i, rise, fall) * a
        y[i:i + len(p)] += p[:len(y) - i]
        act[i:i + 40] += a
        per = SR / max(f[i], 8.0) * (1 + j * rng.normal())
        if sub:
            per *= 1 + sub * (1 if k % 2 else -1)
        t += max(per, SR / 2500)
        k += 1
    return y[:n], act[:n]


def modes(x, scale=1.0, spread=0.05, table=BODY, extra=()):
    """Parallel resonator bank (constant-peak band-pass biquads) = the vinyl body's resonances."""
    y = np.zeros_like(x)
    for f, q, g in list(table) + list(extra):
        f = f * scale * (1 + spread * rng.normal())
        if f > SR * 0.42:
            continue
        w = 2 * np.pi * f / SR; al = np.sin(w) / (2 * q)
        b = np.array([al, 0, -al]); a = np.array([1 + al, -2 * np.cos(w), 1 - al])
        y += g * signal.lfilter(b / a[0], a / a[0], x)
    return y


def whump(n, f0=72.0, f1=52.0, tau=0.11, att=0.008, delay=0.0):
    """Low air-pressure thump of the inflated body being pressed."""
    t = np.arange(n) / SR - delay
    tp = np.maximum(t, 0)
    f = f1 + (f0 - f1) * np.exp(-tp / 0.07)
    ph = 2 * np.pi * np.cumsum(f) / SR
    e = (1 - np.exp(-tp / att)) * np.exp(-tp / tau) * (t >= 0)
    return np.sin(ph) * e


def grit(act, lo=1300, hi=5200):
    """Friction noise that rides on the slips."""
    n = len(act)
    b, a = signal.butter(2, [lo / (SR / 2), hi / (SR / 2)], btype="band")
    nz = signal.lfilter(b, a, rng.normal(size=n))
    eb, ea = signal.butter(1, 180 / (SR / 2))
    env = signal.lfilter(eb, ea, act)
    return nz * env / (np.max(env) + 1e-9)


def cavity(x, mix=0.14, fb=0.58, delays_ms=(6.3, 8.9, 11.7, 14.9)):
    """Short hollow reverb: the air space inside the toy."""
    wet = np.zeros(len(x) + int(0.25 * SR))
    xp = np.concatenate([x, np.zeros(len(wet) - len(x))])
    for d in delays_ms:
        D = int(d * SR / 1000)
        a = np.zeros(D + 1); a[0] = 1; a[D] = -fb
        wet += signal.lfilter([1.0], a, xp)
    for d, g in ((2.1, 0.6), (3.7, 0.55)):
        D = int(d * SR / 1000)
        b = np.zeros(D + 1); b[0] = -g; b[D] = 1
        a = np.zeros(D + 1); a[0] = 1; a[D] = -g
        wet = signal.lfilter(b, a, wet)
    lb, la = signal.butter(2, 2600 / (SR / 2))
    wet = signal.lfilter(lb, la, wet) / len(delays_ms)
    return np.concatenate([x, np.zeros(len(wet) - len(x))]) * (1 - mix) + wet * mix * 2.2


def env(n, att=0.012, rel=0.06, shape=None):
    e = np.ones(n)
    A = max(1, int(att * SR)); R = max(1, int(rel * SR))
    e[:A] = (np.arange(A) / A) ** 1.6
    e[-R:] *= (1 - np.arange(R) / R) ** 1.4
    if shape is not None:
        e *= np.interp(np.arange(n) / n, *zip(*shape))
    return e


def finish(x, drive=1.8, lp=6200, hp=36):
    x = np.asarray(x, float)
    x /= np.max(np.abs(x)) + 1e-9
    x = np.tanh(drive * x) / np.tanh(drive)                 # rubbery buzz
    b, a = signal.butter(2, hp / (SR / 2), btype="high"); x = signal.lfilter(b, a, x)
    b, a = signal.butter(4, lp / (SR / 2)); x = signal.lfilter(b, a, x)
    nz = np.nonzero(np.abs(x) > 1e-4 * np.max(np.abs(x)))[0]
    x = x[:nz[-1] + int(0.01 * SR)] if len(nz) else x      # trim the silent reverb tail
    F = int(0.004 * SR)
    x[:F] *= np.linspace(0, 1, F); x[-F:] *= np.linspace(1, 0, F)
    return x


def level(clips, rms_db=-17.0, peak_db=-1.5):
    """Same loudness across a set without clipping."""
    out = []
    for x in clips:
        g = 10 ** (rms_db / 20) / (np.sqrt(np.mean(x ** 2)) + 1e-12)
        g = min(g, 10 ** (peak_db / 20) / (np.max(np.abs(x)) + 1e-12))
        out.append(x * g)
    return out


def save(name, x):
    x16 = np.clip(x * 32767, -32768, 32767).astype(np.int16)
    with wave.open(f"{OUT}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(x16.tobytes())
    print(f"{name:16s} {len(x) / SR:.2f}s")


def gap(sec):
    return np.zeros(int(sec * SR))


# ------------------------------------------------------------------ sound recipes
def squeak(dur, pts, scale=1.0, wob=(5.5, 0.012), jit=(0.12, 0.025, 0.10), sub=0.0, fall=0.0009,
           thump=0.0, thump_f=(72, 52), grit_amt=0.05, shape=None, extra=()):
    f = contour(pts, dur, wobble=wob)
    x, act = slips(f, jit=jit, fall=fall, sub=sub)
    y = modes(x, scale, extra=extra) + 0.12 * x
    y *= env(len(y), shape=shape)
    y += grit(act) * grit_amt * np.max(np.abs(y))
    if thump:
        y += whump(len(y), *thump_f) * thump * np.max(np.abs(y))
    return y


def creak(dur, pts, scale=0.85, jit=(0.3, 0.22, 0.3), fall=0.0026, thump=0.0, shape=None):
    f = contour(pts, dur, wobble=(3.0, 0.04), drift=0.08)
    x, act = slips(f, jit=jit, fall=fall, shimmer=0.3, miss=0.12)
    y = modes(x, scale) + 0.05 * x
    y *= env(len(y), att=0.02, rel=0.08, shape=shape)
    y += grit(act, 900, 4200) * 0.08 * np.max(np.abs(y))
    if thump:
        y += whump(len(y), 62, 46, tau=0.16) * thump * np.max(np.abs(y))
    return y


def syllable(dur, pts, vowel):
    F1, F2 = vowel
    f = contour(pts, dur, wobble=(6.0, 0.02))
    x, act = slips(f, jit=(0.08, 0.03, 0.08), fall=0.0011, shimmer=0.1)
    y = modes(x, 0.9, extra=[(F1, 6, 1.4), (F2, 9, 1.0), (2700, 12, 0.3)]) + 0.08 * x
    y *= env(len(y), att=0.015, rel=0.05)
    y += grit(act) * 0.04 * np.max(np.abs(y))
    return y


# ---- nose: boop squeaks (honky balloon squeaks, a smaller part of the body so the modes sit higher)
nose = [
    squeak(0.30, [(0, 320), (0.25, 425), (0.7, 405), (1, 350)], scale=1.35, thump=0.35, thump_f=(95, 70)),
    np.concatenate([squeak(0.16, [(0, 340), (0.4, 445), (1, 415)], scale=1.35, thump=0.3, thump_f=(95, 70)), gap(0.045),
                    squeak(0.22, [(0, 370), (0.3, 495), (1, 430)], scale=1.35, thump=0.25, thump_f=(95, 70))]),
    squeak(0.44, [(0, 295), (0.3, 405), (0.44, 398), (0.46, 268), (1, 225)], scale=1.3, sub=0.06,
           thump=0.35, thump_f=(90, 64), shape=[(0, 1), (0.45, 1), (0.5, 0.85), (1, 0.7)]),
]
for i, x in enumerate(level([finish(cavity(s)) for s in nose], rms_db=-13), 1):
    save(f"nose_squeak_{i}", x)

# ---- limbs: deep pressure squeaks / creaks / groans
limb = [
    squeak(0.36, [(0, 172), (0.4, 238), (1, 222)], thump=0.45),                                        # rubbery squeak
    creak(0.85, [(0, 22), (0.5, 46), (1, 68)], thump=0.35, shape=[(0, 0.8), (0.3, 1), (1, 0.85)]),     # stick-slip creak
    np.concatenate([squeak(0.18, [(0, 188), (0.5, 248), (1, 238)], thump=0.4), gap(0.05),
                    squeak(0.22, [(0, 212), (0.4, 284), (1, 258)], thump=0.3)]),                       # double squeak
    squeak(0.75, [(0, 104), (0.3, 118), (1, 82)], scale=0.8, wob=(4.0, 0.02), jit=(0.15, 0.05, 0.12),
           sub=0.12, fall=0.0016, thump=0.5, thump_f=(60, 44), grit_amt=0.07),                         # stretchy groan
    np.concatenate([creak(0.24, [(0, 32), (1, 58)], scale=0.9),
                    squeak(0.42, [(0, 186), (0.35, 232), (1, 204)], jit=(0.06, 0.025, 0.1))]),         # creak snapping into a squeak
]
for i, x in enumerate(level([finish(cavity(s, mix=0.16)) for s in limb], rms_db=-14), 1):
    save(f"limb_creak_{i}", x)

# ---- vinyl voice: rubbery balloon syllables
VOICE = [(0.18, [(0, 150), (0.5, 190), (1, 165)], (520, 1250)),
         (0.24, [(0, 128), (0.4, 165), (1, 140)], (650, 1050)),
         (0.14, [(0, 178), (0.5, 214), (1, 190)], (380, 1900)),
         (0.30, [(0, 120), (0.5, 150), (1, 114)], (480, 850)),
         (0.20, [(0, 165), (0.5, 228), (1, 185)], (600, 1500)),
         (0.16, [(0, 145), (0.5, 180), (1, 160)], (420, 1600))]
voice = [syllable(d, p, v) for d, p, v in VOICE]
for i, x in enumerate(level([finish(cavity(s, mix=0.1), drive=1.5) for s in voice], rms_db=-15), 1):
    save(f"voice_creak_{i}", x)
