import model, raster, numpy as np, cv2
M = model.load()
v = M['verts']; tris = M['tris']; tri_n = M['tri_n'].copy()
fn = np.cross(v[tris[:,1]]-v[tris[:,0]], v[tris[:,2]]-v[tris[:,0]])
fn /= np.linalg.norm(fn,axis=1,keepdims=True)+1e-12
bad = ~np.isfinite(tri_n).all(2); tri_n[bad] = np.repeat(fn[:,None,:],3,1)[bad]
np.save('/home/claude/work/tri_n_fixed.npy', tri_n)
grey = np.full((len(tris),3),0.75)
def shade(nw, alb, yy, xx, t, L0, L1, L2, R=None):
    return alb
views = {
 'front': np.array([[1,0,0],[0,1,0],[0,0,1.0]]),
 'side': np.array([[0,0,-1],[0,1,0],[1,0,0.0]]),
 'top': np.array([[1,0,0],[0,0,-1],[0,1,0.0]]),
 'q34': None,
}
# 3/4 view rotation
a = np.radians(35)
q = np.array([[np.cos(a),0,np.sin(a)],[0,1,0],[-np.sin(a),0,np.cos(a)]])
views['q34'] = q
for nm,R in views.items():
    img,_ = raster.render_view(v, tris, 900, 700, R, 9.0, np.array([0,222,15.0]), colors=grey, tri_n=tri_n)
    cv2.imwrite(f'/home/claude/work/head_{nm}.png', (img[...,::-1]*255).astype(np.uint8))
R = views['side']
img,_ = raster.render_view(v, tris, 1500, 650, R, 2.0, np.array([0,127,-200.0]), colors=grey, tri_n=tri_n)
cv2.imwrite('/home/claude/work/full_side.png', (img[...,::-1]*255).astype(np.uint8))
