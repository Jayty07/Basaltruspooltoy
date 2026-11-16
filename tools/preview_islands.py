import model, raster, numpy as np, cv2
M = model.load()
v = M['verts']; tris = M['tris']
tri_n = np.load('/home/claude/work/tri_n_fixed.npy')
isl = np.load('/home/claude/work/tri_island.npy')
rng = np.random.default_rng(7); pal = rng.uniform(0.2,1.0,(isl.max()+1,3))
cols = pal[isl]
R = np.array([[0,0,-1],[0,1,0],[1,0,0.0]])
img,_ = raster.render_view(v, tris, 1400, 700, R, 5.0, np.array([0,190,-40.0]), colors=cols, tri_n=tri_n)
cv2.imwrite('/home/claude/work/isl_side.png', (img[...,::-1]*255).astype(np.uint8))
R = np.array([[-1,0,0],[0,1,0],[0,0,-1.0]])
img,_ = raster.render_view(v, tris, 1000, 900, R, 4.0, np.array([0,170,0.0]), colors=cols, tri_n=tri_n)
cv2.imwrite('/home/claude/work/isl_back.png', (img[...,::-1]*255).astype(np.uint8))
