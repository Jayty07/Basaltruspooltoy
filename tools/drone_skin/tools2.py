"""second round of helpers: smoothed seam lines, signed distances from colour areas, decals, heights"""
from lib import *; from glyph import field,width; from scipy.ndimage import gaussian_filter1d
import time; t0=time.time(); say=lambda *a:print('%5.0f'%(time.time()-t0),*a,flush=True)
dens=DENS[panel].astype(np.float32)
_L={}
def line(i,sm=1.6):
    """points, direction, normal of seam i, its little wobbles from the mesh smoothed away (cm)"""
    if (i,sm) in _L: return _L[i,sm]
    m=np.flatnonzero(Q['i']==i); m=m[Q['s'][m].argsort()]; p=Q['p'][m].astype(float); n=Q['n'][m].astype(float); step=np.median(np.diff(Q['s'][m])); loop=np.linalg.norm(p[0]-p[-1])<1.2; k='wrap' if loop else 'nearest'
    q=gaussian_filter1d(p,sm/step,axis=0,mode=k)
    if not loop:      # ends stay where they are
        e=np.minimum(np.arange(len(p)),np.arange(len(p))[::-1])*step; w=np.clip(e/(2*sm),0,1)[:,None]; q=q*w+p*(1-w)
    q+=n*((p-q)*n).sum(1,keepdims=True); t=np.gradient(q,axis=0); t/=np.maximum(np.linalg.norm(t,axis=1),1e-9)[:,None]; _L[i,sm]=(q.astype(np.float32),t.astype(np.float32),n.astype(np.float32)); return _L[i,sm]
def seams(which,maxd=3.,sm=1.6,sub=None):
    a=[line(i,sm) for i in which]; return near(np.concatenate([x[0] for x in a]),np.concatenate([x[1] for x in a]),np.concatenate([x[2] for x in a]),maxd,sub=sub)[0]
def area(mask,panels,blur=1.2,lim=6.):
    """signed distance (cm, + inside) to a painted area, inside the given panels; its outline smoothed by about `blur` cm"""
    out=np.full(len(P),-lim,np.float32); img_=np.zeros((S,S),np.uint8); img_[on]=mask; pan=np.zeros((S,S),np.uint8); pan[on]=panel
    for p in panels:
        w=pan==p; ys,xs=np.where(w); 
        if not len(ys): continue
        y0,y1,x0,x1=ys.min(),ys.max()+1,xs.min(),xs.max()+1; W=w[y0:y1,x0:x1]; A=(img_[y0:y1,x0:x1]>0)&W; k=DENS[p]
        # outside the panel the area runs on, so its outline doesn't bend at the panel's edge
        from scipy import ndimage as nd
        iy,ix=nd.distance_transform_edt(~W,return_distances=False,return_indices=True); A=A[iy,ix]
        d=cv2.distanceTransform(A.astype(np.uint8),cv2.DIST_L2,5)-cv2.distanceTransform((~A).astype(np.uint8),cv2.DIST_L2,5); d=np.clip(d/k,-lim,lim)
        if blur>0: d=cv2.GaussianBlur(d.astype(np.float32),(0,0),blur*k)
        T=np.full((S,S),0,np.float32); T[y0:y1,x0:x1]=d; m=panel==p; out[m]=T[on][m]
    return out
def frame(c,n,u):
    c,n,u=[np.array(x,float) for x in (c,n,u)]; n/=np.linalg.norm(n); u=u-n*(u@n); u/=np.linalg.norm(u); return c,np.cross(u,n),u,n
def decal(c,n,u,r,panels=None,cosn=.15):
    """texels round a spot, and where they are on a flat sticker there: x to the reader's right, y up (cm)"""
    c,R_,U,N_=frame(c,n,u); X=P-c.astype(np.float32); d=np.sqrt((X*X).sum(1)); m=(d<r)&((N@N_.astype(np.float32))>cosn)
    if panels is not None: m&=np.isin(panel,panels)
    i=np.flatnonzero(m); q=X[i]; x=q@R_.astype(np.float32); y=q@U.astype(np.float32); z=q@N_.astype(np.float32); rho=np.hypot(x,y); k=np.sqrt(rho*rho+z*z)/np.maximum(rho,1e-3)      # laid on, not projected: lengths along the skin stay true
    return i,x*np.minimum(k,1.4),y*np.minimum(k,1.4)
def hexagon(x,y,r,turn=0.):
    """distance to the outline of a hexagon with inner radius r (+ inside)"""
    a=np.arange(6)*np.pi/3+turn; return r-np.max([x*np.cos(t)+y*np.sin(t) for t in a],0)
def poly(x,y,pts):
    """distance to an open line through points"""
    d=np.full(np.shape(x),1e9,np.float32)
    for (ax,ay),(bx,by) in zip(pts[:-1],pts[1:]): vx,vy=bx-ax,by-ay; l=max(vx*vx+vy*vy,1e-9); t=np.clip(((x-ax)*vx+(y-ay)*vy)/l,0,1); d=np.minimum(d,np.hypot(x-ax-t*vx,y-ay-t*vy))
    return d
def emblem(x,y,r):
    """+ inside the strokes: a hexagon with three chevrons falling into it"""
    k=r/6.; a=.62*k-np.abs(hexagon(x,y,r,0)); s=np.full(np.shape(x),-9.,np.float32)
    for y0,w in((3.0,3.05),(.65,3.05),(-1.7,1.75)): s=np.maximum(s,.56*k-poly(x,y,[(-w*k,(y0+w*.62-1.0)*k),(0,(y0-1.0)*k),(w*k,(y0+w*.62-1.0)*k)]))
    return np.maximum(a,s)
def to_img(a,ch=None):
    o=np.zeros((S,S)+(() if a.ndim==1 else (a.shape[1],)),np.float32); o[on]=a; return gutter(o)
def normalmap(h):
    """height (cm) per texel -> tangent space normal map, slopes measured inside each panel only"""
    H=to_img(h); k=np.full((S,S),6.,np.float32); k[on]=dens; k=gutter(k); gx=cv2.Sobel(H,cv2.CV_32F,1,0,ksize=3)/8*k; gy=cv2.Sobel(H,cv2.CV_32F,0,1,ksize=3)/8*k
    n=np.stack([-gx,gy,np.ones_like(gx)],-1); n/=np.linalg.norm(n,axis=-1,keepdims=True); return n
