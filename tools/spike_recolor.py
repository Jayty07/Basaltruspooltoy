"""Paints every dorsal spike one solid color (base color only on spike texels); syncs mask + metallic/smoothness."""
import sys, numpy as np, cv2
from scipy import ndimage
OUT = '/home/claude/work'
RES = int(sys.argv[1]) if len(sys.argv) > 1 else 4096
SPIKE = np.array([47, 40, 39], np.float32) / 255.0      # same dark vinyl as before
SPIKE_SMOOTH = 0.85
D = np.load(f'{OUT}/bake3_{RES}.npz')
ys, xs, tex = D['ys'], D['xs'], D['texel'].astype(np.float32)
SF = np.load(f'{OUT}/spike_field_{RES}.npz'); m = SF['m']; gm = np.linalg.norm(SF['grad'], axis=1)
a = np.where(gm > 1e-4, np.clip(0.5 + (m - 0.5) / (np.maximum(gm, 1e-4) * np.maximum(tex, 1e-4)), 0, 1), (m > 0.5).astype(np.float32))
A = np.zeros((RES, RES), np.float32); A[ys, xs] = a
cov = np.zeros((RES, RES), bool); cov[ys, xs] = True
# carry the coverage into the padding next to spike texels (nearest covered texel)
_, (iy, ix) = ndimage.distance_transform_edt(~cov, return_indices=True)
near = ndimage.binary_dilation(A > 0, iterations=20) & ~cov
ry, rx = np.nonzero(near); A[ry, rx] = A[iy[ry, rx], ix[ry, rx]]
sel = A > 0
print('spike px', int(sel.sum()))

def rd(name):
    im = cv2.imread(f'{OUT}/{name}', cv2.IMREAD_UNCHANGED)
    return im[..., ::-1].copy() if im.shape[2] == 3 else np.concatenate([im[..., 2::-1], im[..., 3:4]], 2)
def wr(name, im):
    cv2.imwrite(f'{OUT}/{name}', im[..., ::-1] if im.shape[2] == 3 else np.concatenate([im[..., 2::-1], im[..., 3:4]], 2))

base = rd(f'tex_basecolor_{RES}.png')
b = base[sel].astype(np.float32) / 255; w = A[sel][:, None]
base[sel] = np.clip((b * (1 - w) + SPIKE * w) * 255 + 0.5, 0, 255).astype(np.uint8)
wr(f'tex_basecolor_{RES}.png', base)

mask = rd(f'tex_mask_{RES}.png')
mm = mask[sel].astype(np.float32) / 255; w1 = A[sel]
mm[:, 0] = mm[:, 0] * (1 - w1) + SPIKE_SMOOTH * w1      # uniform gloss on the spikes
mm[:, 1] = mm[:, 1] * (1 - w1)                           # no seam darkening drawn across them
mask[sel] = np.clip(mm * 255 + 0.5, 0, 255).astype(np.uint8)
wr(f'tex_mask_{RES}.png', mask)

ms = np.zeros((RES, RES, 4), np.uint8); ms[..., 3] = mask[..., 0]
wr(f'tex_metallicsmooth_{RES}.png', ms)
print('saved')
