import numpy as np, cv2, json
import model, raster
M = model.load(); v = M['verts']; tris = M['tris']
tri_n = np.load('/home/claude/work/tri_n_fixed.npy')
hreg = json.load(open('/home/claude/work/head_registration.json'))
def load(name):
    r = hreg[name]; im = cv2.imread(f"/mnt/user-data/uploads/{r['file']}-image.png")[...,::-1].astype(np.float32)/255
    return r, im
# per-vertex projection color (for head-region vertices), with visibility via zbuffer
def proj_colors(name, pts, nrm, mirror=False):
    r, im = load(name); R = np.array(r['R']); s, tx, ty = r['s'], r['tx'], r['ty']
    P = pts.copy()
    if mirror: P[:,0] = -P[:,0]; nr = nrm.copy(); nr[:,0] = -nr[:,0]
    else: nr = nrm
    uvw = P @ R.T
    xr = s*uvw[:,0] + tx; yr = -s*uvw[:,1] + ty
    H, W, _ = im.shape
    xi = np.clip(np.round(xr).astype(int), 0, W-1); yi = np.clip(np.round(yr).astype(int), 0, H-1)
    col = im[yi, xi]
    facing = (nr @ R[2])   # positive = facing camera
    return col, facing, (xr, yr)
# visibility: render depth from that view with the same mapping
def depth_vis(name, pts, mirror=False, tol=1.5):
    r, _ = load(name); R = np.array(r['R'])
    vv = v.copy()
    P = pts.copy()
    if mirror: vv[:,0] = -vv[:,0]; P[:,0] = -P[:,0]
    # orthographic z-buffer at 0.5cm
    sc = 2.0; ctr = np.array([0, 226, 20.0])
    img, zb = raster.render_view(vv, tris[:, ::-1] if mirror else tris, 400, 400, R, sc, ctr, colors=np.zeros((len(tris),3)), tri_n=tri_n)
    V = (P - ctr) @ R.T
    xs = np.clip((V[:,0]*sc + 200).astype(int), 0, 399); ys = np.clip((-V[:,1]*sc + 200).astype(int), 0, 399)
    return V[:,2] >= zb[ys, xs] - tol
sel = np.where(v[:,1] > 205)[0]
vn = np.load('/home/claude/work/vert_normals.npy')
pts = v[sel]; nr = vn[sel]
colS, facS, _ = proj_colors('side_R', pts, nr, mirror=False)
colSm, facSm, _ = proj_colors('side_R', pts, nr, mirror=True)
colF, facF, _ = proj_colors('front', pts, nr)
visS = depth_vis('side_R', pts, False); visSm = depth_vis('side_R', pts, True); visF = depth_vis('front', pts)
wS = np.clip(facS,0,1)**2 * visS * (pts[:,0] < 2)
wSm = np.clip(facSm,0,1)**2 * visSm * (pts[:,0] > -2)
wF = np.clip(facF,0,1)**2 * visF
wsum = wS + wSm + wF + 1e-6
col = (colS*wS[:,None] + colSm*wSm[:,None] + colF*wF[:,None]) / wsum[:,None]
col[wsum < 0.05] = [0.2, 0.8, 0.2]
vcol = np.full((len(v),3), 0.6); vcol[sel] = col
np.save('/home/claude/work/head_projcol.npy', vcol)
tc = vcol[tris].mean(1)
for nm,R,ctr in [('side',np.array([[0,0,1.0],[0,1,0],[-1,0,0]]),np.array([0,226,25.0])),
                 ('front',np.array([[1,0,0],[0,1,0],[0,0,1.0]]),np.array([0,226,25.0])),
                 ('q34',np.array([[0.7,0,0.71],[0,1,0],[-0.71,0,0.7]]),np.array([0,226,25.0])),
                 ('top',np.array([[1,0,0],[0,0,-1.0],[0,1,0]]),np.array([0,226,15.0]))]:
    img,_ = raster.render_view(v, tris, 900, 640, R, 11.0, ctr, colors=tc, tri_n=tri_n,
        shade_fn=lambda nw, alb, yy, xx, t, L0, L1, L2: alb*(0.75+0.25*np.clip(nw@R[2],0,1))[:,None])
    cv2.imwrite(f'/home/claude/work/headproj_{nm}.png', (img[...,::-1]*255).astype(np.uint8))
