"""Rubber null drone skin: glossy black latex in place of the dark vinyl (and the dark spikes), orange accents and the light
underbelly / claws / valve kept, printed face (grin, teeth, cheek, lip, eyes) removed. Seams and wrinkles stay (the normal map
and the seam channel are reused). Writes Basaultus_Latex_BaseColor / _Mask / _MetallicSmoothness at 4096."""
import sys, json, numpy as np, cv2, time
sys.path.insert(0, '/home/claude/tools')
import model
OUT = '/home/claude/work'; RES = 4096; BIG = 1e3
t0 = time.time()
def srgb(c): return np.array(c, np.float32) / 255.0
def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)

# --- reuse the painter's printed-face layout functions without running the painter
src = open('/home/claude/tools/paint.py').read()
a = src.index('# ---- face (procedural, legacy)'); b = src.index('# ------------------------------------------------------------------ main loop (chunked)')
M3 = model.load(f"{OUT}/Basaultus_Pooltoy_v3.fbx"); V3 = M3["verts"]; TR3 = M3["tris"]; TR_BODY = TR3[(TR3 < 25904).all(1)]
exec(src[a:b])

GROUPS_SRC = src[src.index('GROUPS = '):src.index('GI = ')]
exec(GROUPS_SRC); GI = {g: i for i, g in enumerate(GROUPS)}

D = np.load(f"{OUT}/bake3_{RES}.npz")
ys, xs = D["ys"], D["xs"]; P = D["P"]; Gw = D["G"]; TEX = D["texel"]
n_body_t = int(D["n_body_t"]); valve = D["tid"] >= n_body_t
print('loaded', round(time.time() - t0, 1), 's')

base = cv2.imread(f'{OUT}/tex_basecolor_{RES}.png')[..., ::-1].astype(np.float32) / 255.0      # RGB, sRGB values
mask = cv2.imread(f'{OUT}/tex_mask_{RES}.png', cv2.IMREAD_UNCHANGED)                               # BGRA: B=AO, G=seam, R=smooth
H, W = base.shape[:2]

# --- 1) recolour. Every grey darker than the light underbelly (the dark vinyl ~(108,96,96), the spikes / dark panels
# ~(40,36,36)) becomes black latex; the light underbelly, claws and valve (luminance > ~0.6) stay; orange (high saturation)
# stays. Anti-aliased edges blend smoothly: grey edges by luminance, orange edges by saturation.
LATEX = srgb((16, 15, 17))
ORANGE = srgb((240, 104, 14))
flat = base.reshape(-1, 3)
lum = flat @ np.array([0.3, 0.59, 0.11], np.float32)
sat = flat.max(1) - flat.min(1)
w_light = smoothstep(0.50, 0.64, lum)[:, None]
grey_rule = LATEX[None] * (1 - w_light) + flat * w_light
w_or = np.clip(sat / 0.85, 0, 1)[:, None]
orange_rule = np.where(w_or >= 0.999, flat, LATEX[None] * (1 - w_or) + ORANGE[None] * w_or)
s_mix = smoothstep(0.08, 0.20, sat)[:, None]
new = (grey_rule * (1 - s_mix) + orange_rule * s_mix).reshape(H, W, 3)

# --- 2) remove the printed face (same shapes the painter drew), on face texels only
facem = ((Gw[:, GI["head"]].astype(np.float32) + Gw[:, GI["headback"]].astype(np.float32)) > 0.35) & (P[:, 2] > 12) & (P[:, 1] > 205) & ~valve
fi = np.where(facem)[0]
F = face_layout(P[fi].astype(np.float64), np.zeros((len(fi), 3)))
tf = np.maximum(TEX[fi].astype(np.float64), 1e-3)
alpha = np.zeros(len(fi))
for key, off in (("lip_upper", 0), ("cheek", 0), ("band", -0.24), ("zig", 0), ("eye", -0.30), ("lid", 0)):
    d = F[key] + off
    alpha = np.maximum(alpha, np.clip(0.5 - d / tf + 1.0, 0, 1))         # +1 texel: covers the anti-aliased rim too
yy, xx = ys[fi], xs[fi]
new[yy, xx] = new[yy, xx] * (1 - alpha[:, None]) + LATEX[None] * alpha[:, None]
print('face texels', len(fi), 'printed', int((alpha > 0.5).sum()))

# --- 2b) leftover orange specks on the face (bits of the printed eyes); real accents there (horn, markings) are big patches
fm_img = np.zeros((H, W), np.uint8); fm_img[ys[facem], xs[facem]] = 1
fm_img = cv2.dilate(fm_img, np.ones((5, 5), np.uint8))
nsat = new.max(2) - new.min(2)
orange_img = ((nsat > 0.25) & (fm_img > 0)).astype(np.uint8)
ncc, lab, stats, _ = cv2.connectedComponentsWithStats(orange_img, connectivity=8)
small = np.zeros(ncc, bool); small[1:] = stats[1:, cv2.CC_STAT_AREA] < 2500
specks = small[lab] & (orange_img > 0)
specks = cv2.dilate(specks.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool) & (fm_img > 0)
new[specks] = LATEX
print('face orange patches', ncc - 1, 'removed', int(small.sum()), 'specks px', int(specks.sum()))

# --- 2c) thin orange lines on the head and neck (anti-aliasing / leftover print strokes, e.g. at the horn base): an opening
# keeps every marking thicker than a few texels and drops the thin strokes
hn = (Gw[:, GI["head"]].astype(np.float32) + Gw[:, GI["headback"]].astype(np.float32) + Gw[:, GI["neck"]].astype(np.float32)) > 0.35
hn_img = np.zeros((H, W), np.uint8); hn_img[ys[hn & ~valve], xs[hn & ~valve]] = 1
nsat = new.max(2) - new.min(2)
om = ((nsat > 0.2) & (hn_img > 0)).astype(np.uint8)
opened = cv2.morphologyEx(om, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7)))
thin = (om > 0) & (opened == 0)
horn = hn & (P[:, 2] > 43) & (P[:, 1] > 226) & (np.abs(P[:, 0]) < 12)       # snout tip + nostrils: thin orange there is real
horn_img = np.zeros((H, W), np.uint8); horn_img[ys[horn], xs[horn]] = 1
horn_img = cv2.dilate(horn_img, np.ones((5, 5), np.uint8))
thin &= horn_img == 0
new[thin] = LATEX
# dim, half-blended orange left from thin printed outlines (e.g. the brow line at the horn base); real markings are bright
nl = new @ np.array([0.3, 0.59, 0.11], np.float32); nsat = new.max(2) - new.min(2)
dim = (hn_img > 0) & (horn_img == 0) & (nsat > 0.08) & (nl < 0.33)
new[dim] = LATEX
print('dim orange remnants removed', int(dim.sum()), 'px')
print('thin orange strokes removed', int(thin.sum()), 'px')

# --- 2d) the whole horn orange, back face included (the original only printed its front orange; the back was body grey with a
# thin outline where they met)
hornfull = (P[:, 2] > 41.5) & (P[:, 1] > 239.5) & (np.abs(P[:, 0]) < 7.0) & ~valve
new[ys[hornfull], xs[hornfull]] = ORANGE
print('horn texels painted orange', int(hornfull.sum()))

# --- 3) latex gloss: smoother where it's black latex (seams / AO channels untouched)
blackness = np.clip(1 - (new @ np.array([0.3, 0.59, 0.11], np.float32)) / 0.25, 0, 1)
sm = mask[..., 2].astype(np.float32) / 255
sm = np.maximum(sm, 0.93 * blackness + sm * (1 - blackness))
mask2 = mask.copy(); mask2[..., 2] = np.clip(sm * 255 + 0.5, 0, 255).astype(np.uint8)
ms = np.zeros((H, W, 4), np.uint8); ms[..., 3] = mask2[..., 2]

# --- 4) rebuild the padding around every UV island from the new colours (the old padding still held orange / grey, which
# filtering and mipmaps pull in as thin lines along UV seams)
from scipy.ndimage import distance_transform_edt
valid = np.zeros((H, W), bool); valid[ys, xs] = True
_, (iy, ix) = distance_transform_edt(~valid, return_indices=True)
new = new[iy, ix]
mask2 = mask2[iy, ix]; ms = ms[iy, ix]
print('padding rebuilt')
cv2.imwrite(f'{OUT}/latex_basecolor_{RES}.png', (np.clip(new, 0, 1) * 255 + 0.5).astype(np.uint8)[..., ::-1])
cv2.imwrite(f'{OUT}/latex_mask_{RES}.png', mask2)
cv2.imwrite(f'{OUT}/latex_metallicsmooth_{RES}.png', ms)
print('done', round(time.time() - t0, 1), 's')
