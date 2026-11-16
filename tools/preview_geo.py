import model, raster, numpy as np, cv2, time
M = model.load()
v = M['verts']; tris = M['tris']; tri_n = M['tri_n'].copy()
# fix NaN normals with face normals
fn = np.cross(v[tris[:,1]]-v[tris[:,0]], v[tris[:,2]]-v[tris[:,0]])
fn /= np.linalg.norm(fn,axis=1,keepdims=True)+1e-12
bad = ~np.isfinite(tri_n).all(2)
tri_n[bad] = np.repeat(fn[:,None,:],3,1)[bad]
print('bad normals', bad.sum())
# color by dominant bone group
names = M['bone_names']; W = M['weights']
dom = W.argmax(1)
rng = np.random.default_rng(3)
pal = rng.uniform(0.25,0.95,(len(names),3))
tri_col = pal[dom[tris[:,0]]]
center = np.array([0,127,-100.0])
views = {
 'front': np.array([[1,0,0],[0,1,0],[0,0,1.0]]),
 'back': np.array([[-1,0,0],[0,1,0],[0,0,-1.0]]),
 'side': np.array([[0,0,-1],[0,1,0],[1,0,0.0]]),
}
for nm, R in views.items():
    t=time.time()
    c = center if nm=='side' else np.array([0,127,0.0])
    img,_ = raster.render_view(v, tris, 1100, 700 if nm=='side' else 800, nm, 2.2 if nm=='side' else 2.6, c, colors=tri_col, tri_n=tri_n) if False else (None,None)
    img,_ = raster.render_view(v, tris, 1400 if nm=='side' else 1000, 600 if nm=='side' else 700, R, 2.6 if nm=='side' else 2.4, c, colors=tri_col, tri_n=tri_n)
    cv2.imwrite(f'/home/claude/work/geo_{nm}.png', (img[...,::-1]*255).astype(np.uint8))
    print(nm, time.time()-t)
