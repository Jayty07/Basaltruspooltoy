import model, raster, numpy as np, cv2
from inflate import vertex_normals
M = model.load(); v0 = M['verts']; tris = M['tris']
d = np.load('/home/claude/work/inflate_delta.npy')
v1 = v0 + d
def tn(v):
    vn = vertex_normals(v, tris); return vn[tris]
grey = np.full((len(tris),3),0.72)
for nm,R,ctr,sc,W,H in [('front',np.array([[1,0,0],[0,1,0],[0,0,1.0]]),np.array([0,135,0.0]),2.0,1000,620),
                        ('side',np.array([[0,0,-1.0],[0,1,0],[1,0,0]]),np.array([0,135,-120.0]),1.6,1000,620)]:
    a,_ = raster.render_view(v0, tris, W, H, R, sc, ctr, colors=grey, tri_n=tn(v0))
    b,_ = raster.render_view(v1, tris, W, H, R, sc, ctr, colors=grey, tri_n=tn(v1))
    cv2.imwrite(f'/home/claude/work/inflate_{nm}.png', (np.concatenate([a,b],1)[...,::-1]*255).astype(np.uint8))
print('max disp', np.linalg.norm(d,axis=1).max())
