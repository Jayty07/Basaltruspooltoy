"""which pieces of the layout share pixels? overlaps(uv,isl) -> list of (piece a, piece b, px)"""
import numpy as np, cv2
def overlaps(uv,isl,S=4096):
    own=np.full((S,S),-1,np.int32); out={}; q=np.stack([uv[...,0]*S,(1-uv[...,1])*S],-1); cr=lambda a,b:a[...,0]*b[...,1]-a[...,1]*b[...,0]
    for f in range(len(uv)):
        p=q[f]; d=cr(p[1]-p[0],p[2]-p[0])
        if abs(d)<.5: continue
        x0,y0=np.maximum(np.floor(p.min(0)).astype(int),0); x1,y1=np.minimum(np.ceil(p.max(0)).astype(int),S-1); gx,gy=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5); g=np.stack([gx,gy],-1); b1=cr(g-p[0],p[2]-p[0])/d; b2=cr(p[1]-p[0],g-p[0])/d; e=1e-6; m=(b1>e)&(b2>e)&(b1+b2<1-e)
        w=own[y0:y1+1,x0:x1+1]; o=w[m]; o=o[o>=0]
        for k,c in zip(*np.unique(o,return_counts=True)): out.setdefault(f,[]).append((int(k),int(c)))
        w[m]=f
    return out
if __name__=='__main__':
    import sys; sys.argv=['x']; from stretch import *
    uv=np.load('/home/claude/bl/keep/uv_new.npy'); isl=islands(uv); ov=overlaps(uv,isl); T={}
    for f,l in ov.items():
        for k,c in l: a=(isl[f],isl[k]); T[a]=T.get(a,0)+c
    for (a,b),c in sorted(T.items(),key=lambda x:-x[1])[:25]: print('pieces',a,b,'share',c,'px',names[L[isl==a][0]-1],(isl==a).sum(),'|',names[L[isl==b][0]-1],(isl==b).sum())
    print('total',sum(T.values()))
