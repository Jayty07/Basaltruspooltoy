import numpy as np, cv2, sys
from scipy import ndimage
RES = int(sys.argv[1]) if len(sys.argv) > 1 else 4096
D = np.load(f'/home/claude/work/bake3_{RES}.npz')
cov = np.zeros((RES, RES), bool); cov[D['ys'], D['xs']] = True
cov = ndimage.binary_dilation(cov, iterations=12 if RES >= 4096 else 6)   # already-padded band counts as valid
_, (iy, ix) = ndimage.distance_transform_edt(~cov, return_indices=True)
for name in ('basecolor', 'normal', 'mask', 'metallicsmooth'):
    p = f'/home/claude/work/tex_{name}_{RES}.png'
    im = cv2.imread(p, cv2.IMREAD_UNCHANGED)
    im = im[iy, ix]
    cv2.imwrite(p, im)
    print('filled', name, im.shape)
