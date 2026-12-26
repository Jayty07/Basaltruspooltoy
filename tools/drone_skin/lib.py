"""helpers to paint on the skin by place on the body"""
import sys; sys.path.insert(0,'/home/claude/drone'); from base import *
import cv2
from scipy.spatial import cKDTree
D=lambda n:np.load(f'/tmp/df/{n}.npy')
on=D('on'); P=D('P'); N=D('N'); panel=D('panel'); geo=D('geo_chest'); part=D('part'); cls=np.load('/tmp/cls.npy')[on]
Q=np.load('/home/claude/bl/pattern.npz',allow_pickle=True); QN=Q['names'].astype(str); names=np.load('/home/claude/bl/keep/panels.npz',allow_pickle=True)['names'].astype(str)
BIG=99.
def ids(*w): return [i for i in range(len(QN)) if any(QN[i].startswith(x) for x in w)]
def near(p,t,n,maxd,cosn=.25,sub=None):
    """distance on the skin (cm) from every texel to a line given as points with direction and normal"""
    X=P if sub is None else P[sub]; NN=N if sub is None else N[sub]; d,j=cKDTree(p).query(X,distance_upper_bound=maxd,workers=2); out=np.full(len(X),BIG,np.float32); at_=np.full(len(X),-1,np.int32); ok=np.flatnonzero(j<len(p)); jj=j[ok]; r=X[ok]-p[jj]
    if t is not None: a=np.clip((r*t[jj]).sum(1),-.35,.35)[:,None]; r=r-a*t[jj]
    dd=np.linalg.norm(r,axis=1)
    if n is not None: dd=np.where((NN[ok]*n[jj]).sum(1)<cosn,BIG,dd)
    out[ok]=dd; at_[ok]=jj
    if sub is None: return out,at_
    o=np.full(len(P),BIG,np.float32); o[sub]=out; return o,at_
def seam(which,maxd=5.,**k):
    s=np.isin(Q['i'],which); return near(Q['p'][s].astype(np.float32),Q['t'][s].astype(np.float32),Q['n'][s].astype(np.float32),maxd,**k)[0]
def img(v,fill=0.,dt=np.float32): a=np.full((S,S),fill,dt); a[on]=v; return a
def edge(a,b,where=None):
    """places where colour class a meets colour class b (texels on both sides)"""
    c=np.full((S,S),255,np.uint8); q=cls if where is None else np.where(where,cls,254); c[on]=q; A=np.isin(c,a); B=np.isin(c,b); e=np.zeros((S,S),bool)
    e[:,1:]|=(A[:,1:]&B[:,:-1])|(B[:,1:]&A[:,:-1]); e[1:]|=(A[1:]&B[:-1])|(B[1:]&A[:-1]); return e[on]
def dedge(e,maxd=5.,cosn=.25,thin=1):
    i=np.flatnonzero(e)[::thin]; return near(P[i],None,N[i],maxd,cosn)[0]
smooth=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
def hexgrid(scale_cm,which,turn=0.):
    """hexagons in the flat pattern of each panel: distance to the nearest border (cm; negative outside the panels)"""
    yx=np.argwhere(on).astype(np.float32); out=np.full(len(P),-BIG,np.float32); cid=np.zeros(len(P),np.int32)
    for p_ in which:
        m=np.flatnonzero(panel==p_); q=yx[m][:,::-1]*(1/DENS[p_]); c,s=np.cos(turn),np.sin(turn); x=q[:,0]*c-q[:,1]*s; y=q[:,0]*s+q[:,1]*c; w=scale_cm; h=w*np.sqrt(3)/2
        r=np.round(y/h); best=np.full(len(m),1e9,np.float32); sec=best.copy(); bi=np.zeros(len(m),np.int32)
        cand=[]
        for dr in(-1,0,1):
            rr=r+dr; ox=np.where(rr.astype(np.int64)%2!=0,.5,0)*w; k=np.round((x-ox)/w)
            for dk in(-1,0,1): cx=(k+dk)*w+ox; cy=rr*h; cand.append((cx,cy))
        cx=np.stack([c_[0] for c_ in cand]); cy=np.stack([c_[1] for c_ in cand]); d2=(cx-x)**2+(cy-y)**2; o=np.argsort(d2,0)[:4]; tk=lambda a,i:np.take_along_axis(a,o[i:i+1],0)[0]
        bx,by=tk(cx,0),tk(cy,0); b=np.full(len(m),1e9)
        for i in(1,2,3): nx,ny=tk(cx,i)-bx,tk(cy,i)-by; l=np.hypot(nx,ny); b=np.minimum(b,l/2-((x-bx)*nx+(y-by)*ny)/l)
        out[m]=b; cid[m]=(np.round(bx/w*2).astype(np.int64)*7919+np.round(by/h).astype(np.int64)*104729)%2147483647
    return out,cid
DENS=np.full(256,5.65); DENS[[1,3,5,6]]=6.3; DENS[7]=6.3; DENS[[8,9]]=11; DENS[[15,25]]=5.35; DENS[[16,17,26,27]]=6.6; DENS[[18,19,28,29]]=6.1; DENS[[20,30]]=4.5; DENS[[32,33]]=3.5; DENS[11]=5.65
def gutter(im,g=26):
    """run the paint on past the edge of every piece"""
    from scipy import ndimage as nd
    global _g
    if '_g' not in globals(): d,(iy,ix)=nd.distance_transform_edt(~on,return_indices=True); _g=(d,iy.astype(np.int16),ix.astype(np.int16))
    return im[_g[1],_g[2]]
