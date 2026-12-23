"""Own texture patch for the new inner thigh walls: the old skin (stripes and all) slides round the balloon by arc length."""
import numpy as np, cv2, os, sys
from scipy.spatial import cKDTree
O=np.load('/home/claude/work/body.npz'); v,F,uv=O['v'],O['F'],O['uv']; D=np.load('legs.npz'); X,T,mi,V0=D['rest'],D['T'],D['mi'],D['V']
SRC='/home/claude/basaltruspooltoy/Assets/Basaultus/Textures/'; OUT='/home/claude/work/new/tex/'; os.makedirs(OUT,exist_ok=True)
cr=lambda a,b: a[...,0]*b[...,1]-a[...,1]*b[...,0]
def raster(q,attrs,W,H,depth=None):
    """triangles q (n,3,2 px), per-corner attrs (n,3,k) -> (H,W,k), mask; frontmost by depth"""
    out=np.zeros((H,W,attrs.shape[2])); zb=np.full((H,W),-1e9); m=np.zeros((H,W),bool)
    for f in range(len(q)):
        p=q[f]; x0,y0=np.maximum(np.floor(p.min(0)).astype(int),0); x1=min(int(np.ceil(p[:,0].max())),W-1);y1=min(int(np.ceil(p[:,1].max())),H-1)
        if x1<x0 or y1<y0: continue
        d=cr(p[1]-p[0],p[2]-p[0])
        if abs(d)<1e-9: continue
        gx,gy=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1)); P=np.stack([gx,gy],-1).astype(float)
        b1=cr(P-p[0],p[2]-p[0])/d; b2=cr(p[1]-p[0],P-p[0])/d; ins=(b1>=-1e-3)&(b2>=-1e-3)&(b1+b2<=1.001)
        if not ins.any(): continue
        a=attrs[f][0]+b1[...,None]*(attrs[f][1]-attrs[f][0])+b2[...,None]*(attrs[f][2]-attrs[f][0])
        if depth is not None: z=a[...,depth]; ins&=z>zb[gy,gx]
        out[gy[ins],gx[ins]]=a[ins]; m[gy[ins],gx[ins]]=True
        if depth is not None: zb[gy[ins],gx[ins]]=z[ins]
    return out,m
R=10; XM,Y0,Y1=44,66,118; W,H=XM*R+1,(Y1-Y0)*R+1
S=4096; atlas=[]        # patches: (x0,y0,w,h) px, vertical = a (front..back), horizontal = b (height)
PATCH={1:(6,1296,428,850),-1:None}
free=cv2.imread('occ_full.png',0) if os.path.exists('occ_full.png') else None
def coords(s,tri):
    p=X[tri]; ax=p[:,0]*s; g=np.maximum(np.maximum(ax,D['t'][tri]*0),0); gap=np.maximum(2.0,np.abs(p[:,0])/np.maximum(D['t'][tri],.05)); gap=np.minimum(gap,20)
    return p[:,2]+ax, p[:,1]+np.clip(gap-ax,0,20)*(D['t'][tri]<.6)
wf=np.where(mi==1)[0]; side=np.where(X[T[wf]].mean(1)[:,0]>=0,1,-1)
AB={}
for s in(1,-1):
    f=wf[side==s]; a=np.zeros((len(f),3));b=np.zeros((len(f),3))
    for k in range(3): a[:,k],b[:,k]=coords(s,T[f,k])
    AB[s]=(f,a,b); print(s,'a',a.min().round(1),a.max().round(1),'b',b.min().round(1),b.max().round(1))
A3=np.linalg.norm(np.cross(v[F[:,1]]-v[F[:,0]],v[F[:,2]]-v[F[:,0]]),axis=1); A2=np.abs(cr(uv[:,1]-uv[:,0],uv[:,2]-uv[:,0]))*S*S; k=(v[F][...,1].mean(1)<130)&(v[F][...,1].mean(1)>60); print('body texel density px/cm',np.sqrt(np.median(A2[k]/np.maximum(A3[k],1e-9))).round(2))

occ=np.zeros((S,S),np.uint8)
for t in np.stack([uv[...,0]*S,(1-uv[...,1])*S],-1): cv2.fillPoly(occ,[np.round(t).astype(np.int32)],255)
occ=cv2.dilate(occ,np.ones((13,13)))
def place(need,xr,yr,r):
    I=cv2.integral((occ>0).astype(np.uint8)); w,h=need; best=None
    for y in range(yr[0],yr[1]-h,8):
        for x in range(xr[0],xr[1]-w,8):
            if I[y+h,x+w]-I[y,x+w]-I[y+h,x]+I[y,x]==0: return x,y
    return None
plan={}
for s,xr in((1,(8,560)),(-1,(690,1100))):
    f,a,b=AB[s]
    for r in(5.9,5.6,5.3,5.0,4.7,4.4,4.1):
        w,h=int((b.max()-b.min())*r)+16,int((a.max()-a.min())*r)+16; q=place((w,h),xr,(900,2700),r)
        if q: plan[s]=(q[0]+8,q[1]+8,r,a.max(),b.min(),w-16,h-16); break
    print('patch',s,plan.get(s))
# ---- old skin and new skin seen from the front, per side
UN=[]; tex={k:cv2.imread(SRC+f'Basaultus_{k}.png',cv2.IMREAD_UNCHANGED) for k in('BaseColor','Latex_BaseColor','Normal','Mask','Latex_Mask','MetallicSmoothness','Latex_MetallicSmoothness')}
c0=np.load('uvpatch.npy'); plainpx=(int((1-c0[1])*S),int(c0[0]*S)); newuv=U=D['U'].copy()
for s in(1,-1):
    def front(P3,TT,at):
        p=P3[TT]; c=p.mean(1); k=(c[:,2]>8)&(c[:,0]*s>-3)&(c[:,0]*s<XM+3)&(c[:,1]>Y0-2)&(c[:,1]<Y1+2)
        q=np.stack([p[k][...,0]*s*R,(Y1-p[k][...,1])*R],-1); A=np.concatenate([p[k][...,2:3],at[k]],-1); return raster(q,A,W,H,0)
    old,om=front(v,F,uv); new,nm=front(X,T,np.zeros((len(T),3,1)))
    def fill(z,m):   # hold the last value toward the middle
        z=np.where(m,z,np.nan)
        for x in range(W-2,-1,-1): z[:,x]=np.where(np.isnan(z[:,x]),z[:,x+1],z[:,x])
        return z
    zo,zn=fill(old[...,0],om),fill(new[...,0],nm)
    arc=lambda z: np.cumsum(np.hypot(1/R,np.diff(z,axis=1,append=z[:,-1:]))[:,::-1],1)[:,::-1]
    zo_s=cv2.GaussianBlur(np.nan_to_num(zo),(0,0),4); zn_s=cv2.GaussianBlur(np.nan_to_num(zn),(0,0),4); Lo,Ln=arc(zo_s),arc(zn_s)
    f,a,b=AB[s]; x0,y0,r,amax,bmin,pw,ph=plan[s]
    # per vertex: where on the old skin it came from. The seam knows exactly; further in, slide by arc length plus the seam's offset, fading out
    vs=np.unique(T[f]); P3=X[vs]; pxv=np.clip((P3[:,0]*s*R).round().astype(int),0,W-1); pyv=np.clip(((Y1-P3[:,1])*R).round().astype(int),0,H-1)
    mx=np.array([np.interp(-Ln[yy,xx],-Lo[yy],np.arange(W),left=-1,right=W-1) for xx,yy in zip(pxv,pyv)])/R; my=P3[:,1].copy(); 
    sm=D['seam'][vs]&(V0[vs,2]>8); Vs=V0[vs]; off=np.stack([Vs[:,0]*s-mx,Vs[:,1]-my],-1); tr=cKDTree(P3[sm]); dd,ii=tr.query(P3,k=5); wv=1/(dd+.05)**2; of=(off[sm][ii]*wv[...,None]).sum(1)/wv.sum(1)[:,None]*np.exp(-(dd[:,0]/9)**2)[:,None]; of[sm]=off[sm]
    mo=np.stack([mx,my],-1)+of; vo=np.zeros((len(X),2)); vo[vs]=mo; print('seam offsets, cm: median',np.median(np.linalg.norm(off[sm],axis=1)).round(2),'max',np.linalg.norm(off[sm],axis=1).max().round(2))
    q=np.stack([(b-bmin)*r,(amax-a)*r],-1)+8; pos=np.concatenate([X[T[f]],vo[T[f]]],-1); img,m=raster(q,pos,pw+16,ph+16)
    for it in range(7):
        w=cv2.blur(m.astype(np.float64),(3,3)); g=cv2.blur(img*m[...,None],(3,3))/np.maximum(w,1e-9)[...,None]; n=(w>0)&~m; img[n]=g[n]; m=m|n
    on=m&(img[...,2]>12)&(img[...,1]>Y0+2)&(img[...,0]*s>.8)
    xo=np.where(on,img[...,3]*R,-1); px=xo; py=np.clip(((Y1-img[...,4])*R).round().astype(int),0,H-1)
    xi=xo.round().astype(int); ok=on&(xi>12); ok&=om[py,np.clip(xi,0,W-1)]; t=old[py,np.clip(xi,0,W-1),1:]
    ty=np.clip(((1-t[...,1])*S).astype(int),0,S-1);tx=np.clip((t[...,0]*S).astype(int),0,S-1)
    col=tex['Latex_BaseColor'][ty,tx].astype(int); orange=ok&(col[...,2]>150)&(col[...,2]-col[...,0]>70); print('side',s,'texels',m.sum(),'mapped',ok.sum(),'orange',orange.sum())
    ys,xs=np.where(m)
    for kname,im in tex.items():
        src=im[ty,tx]; plain=im[plainpx]; val=np.where(ok[...,None],src,plain) if im.ndim==3 else np.where(ok,src,plain)
        if kname=='Normal': val=np.broadcast_to(np.array([255,128,128],np.uint8),val.shape)
        val=val.astype(np.uint8)
        # only the marking matters: soften everything else (cracks, painted shading) to the plain latex
        im[y0-8+ys,x0-8+xs]=val[ys,xs]
    U[f]=np.stack([(q[...,0]-8+x0)/S,1-(q[...,1]-8+y0)/S],-1)
    crop=tex['Latex_BaseColor'][max(0,y0-20):y0+ph+20,max(0,x0-20):x0+pw+20]; UN.append(cv2.resize(crop,(int(crop.shape[1]*.8),int(700))))
for k,im in tex.items(): cv2.imwrite(OUT+f'Basaultus_{k}.png',im,[cv2.IMWRITE_PNG_COMPRESSION,7])
cv2.imwrite('walltex.png',np.hstack([cv2.resize(u,(330,700)) for u in UN])); d=dict(D); d['U']=U; np.savez('legs_uv.npz',**d)
