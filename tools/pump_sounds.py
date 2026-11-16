"""Pump + valve sounds (48 kHz mono): pump strokes, valve pop / close, seamless deflation hiss loop."""
import numpy as np, wave, os
from scipy import signal
SR = 48000; OUT = '/home/claude/work/sounds_pump'; os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(5)
def save(name, x, peak=0.85, loop=False):
    x = x - np.mean(x); x = x / (np.max(np.abs(x)) + 1e-9) * peak
    if not loop:                                               # a loop must not fade at its seam
        F = int(0.004 * SR); x[:F] *= np.linspace(0, 1, F); x[-F:] *= np.linspace(1, 0, F)
    with wave.open(f'{OUT}/{name}.wav', 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype(np.int16).tobytes())
    print(name, f'{len(x) / SR:.2f}s')
def bp(x, lo, hi, order=2):
    b, a = signal.butter(order, [lo / (SR / 2), hi / (SR / 2)], 'band'); return signal.lfilter(b, a, x)
def reson(x, f, q):
    """time-varying resonator: f may be an array"""
    f = np.broadcast_to(f, x.shape); y = np.zeros_like(x); y1 = y2 = 0.0
    for i in range(len(x)):
        w = 2 * np.pi * f[i] / SR; r = np.exp(-w / (2 * q))
        y0 = x[i] * (1 - r) + 2 * r * np.cos(w) * y1 - r * r * y2
        y[i] = y0; y2, y1 = y1, y0
    return y
def env(n, a, d, r):
    e = np.ones(n); A = int(a * SR); R = int(r * SR)
    e[:A] = np.linspace(0, 1, A) ** 1.5; e[-R:] *= np.linspace(1, 0, R) ** 2
    t = np.arange(n) / SR; e *= np.exp(-np.maximum(t - a, 0) / d); return e
def stroke(dur, f0, f1, thump_f):
    n = int(dur * SR); t = np.arange(n) / SR
    nz = rng.normal(size=n)
    air = reson(bp(nz, 400, 6000), np.linspace(f0, f1, n), 6) * 1.2 + bp(nz, 2500, 7000) * 0.25
    air *= env(n, 0.035, dur * 0.55, 0.08)
    # piston bottoming out: soft low thump near the end of the push
    tb = t - dur * 0.62; th = np.sin(2 * np.pi * thump_f * np.maximum(tb, 0)) * np.exp(-np.maximum(tb, 0) / 0.05) * (tb > 0)
    # rubber flap valve at the start
    flap = bp(rng.normal(size=n), 1500, 5000) * np.exp(-t / 0.006) * 0.8
    return air + th * 0.9 + flap
save('pump_stroke_1', stroke(0.42, 900, 1700, 75))
save('pump_stroke_2', stroke(0.36, 1000, 1900, 82))
save('pump_stroke_3', stroke(0.48, 820, 1550, 70))
# valve pop: rubber plug pulled out, then a short burst of escaping air
n = int(0.45 * SR); t = np.arange(n) / SR
f = 520 * np.exp(-t / 0.03) + 160
pop = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.035)
burst = bp(rng.normal(size=n), 1200, 8000) * np.minimum(t / 0.02, 1) * np.exp(-t / 0.18) * 0.7
save('valve_open', pop + burst)
# valve close: soft rubbery thup
n = int(0.18 * SR); t = np.arange(n) / SR
f = 320 * np.exp(-t / 0.025) + 120
save('valve_close', np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.04) + bp(rng.normal(size=n), 800, 3000) * np.exp(-t / 0.01) * 0.3)
# deflation hiss: 2 s seamless loop (air jet + flutter + faint whistle)
L = int(2.0 * SR); X = int(0.4 * SR); n = L + X; t = np.arange(n) / SR
nz = rng.normal(size=n)
jet = bp(nz, 1800, 9000, 3) * 0.9 + reson(bp(nz, 2000, 6000), 3600 + 300 * np.sin(2 * np.pi * 0.7 * t), 4) * 0.6
flut = 1 + 0.18 * signal.lfilter([0.004], [1, -0.996], rng.normal(size=n)) / 0.06 + 0.08 * np.sin(2 * np.pi * 5.3 * t)
whistle = np.sin(2 * np.pi * np.cumsum(2400 + 40 * signal.lfilter([0.002], [1, -0.998], rng.normal(size=n)) / 0.04) / SR) * 0.05
y = (jet + whistle) * flut
loop = y[:L].copy(); fade = np.linspace(0, 1, X)
loop[:X] = y[:X] * fade + y[L:L + X] * (1 - fade)            # crossfade the tail into the head: seamless
save('valve_hiss', loop, peak=0.6, loop=True)
