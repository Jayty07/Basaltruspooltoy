import numpy as np; from skimage import measure; from scipy.ndimage import gaussian_filter1d
from legs_shape import *
h=1.0; xs=np.arange(-46,46.1,h); ys=np.arange(50,122.1,h); zs=np.arange(-56,78.1,h)
zf=np.arange(-80,100,0.5); cf=gaussian_filter1d(crotch(zf),8)
X,Y,Z=np.meshgrid(xs,ys,zs,indexing='ij')
g=inner(THIGH,Y,Z,40.0)
yy=np.arange(40,130,.5); lw=gaussian_filter1d(np.interp(yy,[40,62,67,71,74,80,88],[3.0,3.0,5.5,12,15,19,42]),3); low=np.interp(Y,yy,lw); g=smin(np.where(Y<74,60.,g),low,3.0)           # knee crease: meets the top of the shin
A=(np.abs(X)-g)*0.9
C=(Y-np.interp(Z,zf,cf))*0.85
f=smax(A,C,9.0); f=smax(f,(56.3-Y),2.0)                                      # rounded arch, floor at the knee crease
f=smax(f,-(Z+44),4.0); f=np.maximum(f,Z-76.31)
v,t,_,_=measure.marching_cubes(f,0.0); v=v*h+np.array([xs[0],ys[0],zs[0]])
import pymeshlab, trimesh
ms=pymeshlab.MeshSet(); ms.add_mesh(pymeshlab.Mesh(v,t)); ms.meshing_remove_duplicate_vertices()
ms.apply_coord_taubin_smoothing(stepsmoothnum=10)
ms.meshing_isotropic_explicit_remeshing(iterations=12,targetlen=pymeshlab.PureValue(3.2),featuredeg=180)
m=trimesh.Trimesh(ms.current_mesh().vertex_matrix(),ms.current_mesh().face_matrix(),process=True)
if m.volume<0: m.invert()
print('cutter',len(m.vertices),len(m.faces),'watertight',m.is_watertight,'euler',m.euler_number,m.bounds.round(1).tolist())
np.savez('cutter.npz',v=m.vertices,f=m.faces)
