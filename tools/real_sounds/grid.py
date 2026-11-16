import sys, json, numpy as np
from scipy.io import wavfile
from scipy import signal
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
sr, x = wavfile.read('/home/claude/realsnd/src/pooltoy.wav'); x = x.astype(np.float32)
items = json.loads(sys.argv[1]); out = sys.argv[2]
cols = 4; rows = (len(items) + cols - 1) // cols
fig, axs = plt.subplots(rows, cols, figsize=(5 * cols, 2.6 * rows))
for ax, (t0, t1, label) in zip(axs.flat, items):
    a, b = int((t0 - 0.05) * sr), int((t1 + 0.05) * sr)
    seg = x[max(a, 0):b]
    f, t, S = signal.spectrogram(seg, sr, nperseg=1024, noverlap=960)
    ax.pcolormesh(t + t0 - 0.05, f, 10 * np.log10(S + 1e-14), shading='auto', vmin=-125, vmax=-45, cmap='magma')
    ax.set_ylim(0, 5000); ax.set_title(label, fontsize=8); ax.tick_params(labelsize=6)
for ax in axs.flat[len(items):]: ax.axis('off')
plt.tight_layout(); plt.savefig(out, dpi=55)
