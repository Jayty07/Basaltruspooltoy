import model, raster, numpy as np, cv2
M = model.load(); v=M['verts']; tris=M['tris']
tri_n = np.load('/home/claude/work/tri_n_fixed.npy')
r = np.load('/home/claude/work/vert_radius.npy')
c = np.clip((r-2)/14,0,1)
col = np.stack([1-c, 0.3+0.0*c, c],1)
tc = col[tris].mean(1)
for nm,R,ctr,sc,w,h in [('side',np.array([[0,0,-1],[0,1,0],[1,0,0.0]]),np.array([0,127,-200.0]),2.2,1400,650),
                    ('back',np.array([[-1,0,0],[0,1,0],[0,0,-1.0]]),np.array([0,150,0.0]),2.6,1100,750),
                    ('front',np.array([[1,0,0],[0,1,0],[0,0,1.0]]),np.array([0,127,0.0]),2.6,1100,750)]:
    img,_ = raster.render_view(v, tris, w, h, R, sc, ctr, colors=tc, tri_n=tri_n)
    cv2.imwrite(f'/home/claude/work/rad_{nm}.png', (img[...,::-1]*255).astype(np.uint8))
