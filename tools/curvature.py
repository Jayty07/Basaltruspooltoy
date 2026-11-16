import model, raster, numpy as np, cv2
from scipy.sparse import coo_matrix, diags
M = model.load()
v = M['verts']; tris = M['tris']; n=len(v)
tri_n = np.load('/home/claude/work/tri_n_fixed.npy')
# cotangent laplacian
def cot(a,b):
    return (a*b).sum(1)/np.maximum(np.linalg.norm(np.cross(a,b),axis=1),1e-12)
I,J,K = tris[:,0],tris[:,1],tris[:,2]
c0 = cot(v[J]-v[I], v[K]-v[I]); c1 = cot(v[K]-v[J], v[I]-v[J]); c2 = cot(v[I]-v[K], v[J]-v[K])
rows = np.r_[J,K,K,I,I,J]; cols = np.r_[K,J,I,K,J,I]; vals = 0.5*np.r_[c0,c0,c1,c1,c2,c2]
L = coo_matrix((vals,(rows,cols)),shape=(n,n)).tocsr()
L = L - diags(np.asarray(L.sum(1)).ravel())
area = np.zeros(n); fa = 0.5*np.linalg.norm(np.cross(v[J]-v[I],v[K]-v[I]),axis=1)
for k in range(3): np.add.at(area, tris[:,k], fa/3)
Hn = (L @ v)/area[:,None]/2   # mean curvature normal
# vertex normals
vn = np.zeros((n,3)); fn = np.cross(v[J]-v[I],v[K]-v[I])
for k in range(3): np.add.at(vn, tris[:,k], fn)
vn /= np.linalg.norm(vn,axis=1,keepdims=True)+1e-12
H = -(Hn*vn).sum(1)   # positive convex
np.save('/home/claude/work/vert_meancurv.npy', H)
np.save('/home/claude/work/vert_normals.npy', vn)
print('edge length median', np.median(np.linalg.norm(v[J]-v[I],axis=1)))
print('H percentiles', np.percentile(H,[1,5,25,50,75,95,99]).round(3))
c = np.clip(H/0.15, -1, 1)
col = np.zeros((n,3)); col[:,0] = np.clip(c,0,1); col[:,2] = np.clip(-c,0,1); col[:,1] = 1-np.abs(c)
tri_col = col[tris].mean(1)
for nm,R,ctr,sc in [('back',np.array([[-1,0,0],[0,1,0],[0,0,-1.0]]),np.array([0,190,0.0]),4.5),
                    ('side',np.array([[0,0,-1],[0,1,0],[1,0,0.0]]),np.array([0,190,-60.0]),4.0)]:
    img,_ = raster.render_view(v, tris, 1200, 800, R, sc, ctr, colors=tri_col, tri_n=tri_n)
    cv2.imwrite(f'/home/claude/work/curv_{nm}.png', (img[...,::-1]*255).astype(np.uint8))
