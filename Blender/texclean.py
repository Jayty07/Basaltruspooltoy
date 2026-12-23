"""The skin of the legs after they were rebuilt: even grey, no weld line running through the knee, no bumps and shadows of the old shape. The orange
marking, claws and toe bands stay as they were. Reads the textures of commit 3505055 (so it can be run again), writes the ones in the repo."""
import numpy as np, cv2, subprocess
from scipy import ndimage as nd
REPO='/home/claude/basaltruspooltoy'; T='Assets/Basaultus/Textures/Basaultus_'; S=4096
rd=lambda n: cv2.imdecode(np.frombuffer(subprocess.check_output(['git','-C',REPO,'show','3505055:'+T+n+'.png']),np.uint8),-1)
Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); F,uv,W,BN=Z['F'],np.load('/home/claude/work/final/body_full.npz',allow_pickle=True)['uv'],Z['W'],[str(b) for b in Z['BN']]
leg=W[:,[i for i,b in enumerate(BN) if any(b.lower().startswith(p) for p in('thigh','shin','foot','toe'))]].sum(1); print('leg bones',[b for b in BN if any(b.lower().startswith(p) for p in('thigh','shin','foot','toe'))])
from scipy import sparse as sp; from scipy.spatial import cKDTree
# shadow per skin point: one value where skin points touch evened out along the skin
V0=Z['v']; _,key=np.unique(np.round(V0,3),axis=0,return_inverse=True); key=key.ravel(); K=key[F]; nk=key.max()+1; A=np.load('/tmp/ao.npz'); E=np.r_[K[:,[0,1]],K[:,[1,2]],K[:,[2,0]]]; J=sp.coo_matrix((np.ones(len(E)*2),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(nk,nk)).tocsr(); J=sp.diags(1/np.maximum(np.asarray(J.sum(1)).ravel(),1))@J
assert (A['key']==key).all()
def perpoint(r):
    r=r.astype(float)
    for _ in range(2): r=.6*r+.4*(J@r)
    return r
AO=(.6*perpoint(A['v'])+.4*perpoint(A['vi']))[K]*255
pos=np.zeros((S,S,3),np.float32); aomap=np.zeros((S,S),np.float32); lw=np.zeros((S,S),np.float32); isl=np.zeros((S,S),np.uint8); q=np.stack([uv[...,0]*S,(1-uv[...,1])*S],-1); cr=lambda a,b:a[...,0]*b[...,1]-a[...,1]*b[...,0]
for t in q: cv2.fillPoly(isl,[np.round(t).astype(np.int32)],1)
for f in range(len(F)):
    p=q[f]; x0,y0=np.maximum(np.floor(p.min(0)).astype(int)-1,0); x1,y1=np.minimum(np.ceil(p.max(0)).astype(int)+1,S-1); d=cr(p[1]-p[0],p[2]-p[0])
    if abs(d)<1e-9: continue
    gx,gy=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1)); P=np.stack([gx,gy],-1).astype(float); b1=cr(P-p[0],p[2]-p[0])/d; b2=cr(p[1]-p[0],P-p[0])/d; m=(b1>=-.02)&(b2>=-.02)&(b1+b2<=1.02); a=leg[F[f]]; val=a[0]+b1*(a[1]-a[0])+b2*(a[2]-a[0]); g=lw[y0:y1+1,x0:x1+1]; g[m]=np.maximum(g[m],val[m]); c=AO[f]; aomap[y0:y1+1,x0:x1+1][m]=(c[0]+b1*(c[1]-c[0])+b2*(c[2]-c[0]))[m]; c=V0[F[f]]; pos[y0:y1+1,x0:x1+1][m]=(c[0]+b1[...,None]*(c[1]-c[0])+b2[...,None]*(c[2]-c[0]))[m]
# into the gutter round each island as well, so nothing shines through at the seams
D,(iy,ix)=nd.distance_transform_edt(isl==0,return_indices=True); near=D<14; lw=np.where(near,lw[iy,ix],0); w=np.clip((lw-.35)/.4,0,1); w=w*w*(3-2*w); print('leg share of the texture',(w>.5).mean().round(3))
base,lat=rd('BaseColor').astype(int),rd('Latex_BaseColor').astype(int); PV,PL=np.array([96,99,111]),np.array([18,14,17])
L=w>.5; med=lambda I,s:np.array([np.bincount(I[L&s][:,c]).argmax() for c in range(3)]); PV=med(base,np.abs(base-PV).max(-1)<20); PL=med(lat,np.abs(lat-PL).max(-1)<20); print('plain colours',PV,PL)
sat=np.ptp(base,axis=-1); d=base-PV; painted=(sat>70)|(d.min(-1)>25)|(d.max(-1)<-45)          # orange, claws, black bands
lab,n=nd.label(painted&L,np.ones((3,3))); area=np.bincount(lab.ravel(),minlength=n+1); big=area>=1500; big[0]=False; yb,xb=np.where(big[lab]&(isl>0)); tr=cKDTree(pos[yb,xb][::7]); stray=np.zeros(n+1,bool)
for i in np.where(~big)[0][1:]:
    y,x=np.where((lab==i)&(isl>0)) if area[i]>0 else ([],[]); stray[i]=len(y)==0 or np.median(tr.query(pos[y,x])[0])>1.2
print('stray specks removed',int(stray.sum())); painted&=~stray[lab]
soft=cv2.GaussianBlur(cv2.dilate(painted.astype(np.uint8),np.ones((7,7))).astype(np.float32),(0,0),1.2); bp=np.zeros((S,S),bool); bp[yb,xb]=True; rim=cv2.GaussianBlur(cv2.dilate((painted&(big[lab]|~L)).astype(np.uint8),np.ones((31,31))).astype(np.float32),(0,0),4)
cc=(w*(1-np.clip(soft,0,1)))[...,None]; ce=w*(1-np.clip(rim,0,1))
mix=lambda I,to,a: np.clip(I+(np.asarray(to)-I)*a+.5,0,255).astype(np.uint8)
def lines(I): print('  seam pixels on the legs',int((I[L]>60).sum()),end=' -> ')
out={}
out['BaseColor']=mix(base.astype(np.float32),PV,cc); out['Latex_BaseColor']=mix(lat.astype(np.float32),PL,cc)
out['Normal']=mix(rd('Normal').astype(np.float32),(255,128,128),ce[...,None])
far=(isl>0)&(w<.01); aomap=aomap[iy,ix]
# ---- plain leg skin only differs in how deep the shadow is: all of it points to one patch that runs from dark to light, so no small texture pieces lie side by side
# that would bleed into each other in the smaller copies a game shows from a distance
legw=leg[F].min(1)>=.75; bar=np.array([(i,j,12-i-j) for i in range(13) for j in range(13-i)])/12.; bi=.88*bar+.04; lf=np.where(legw)[0]
raw=(sat>70)|(d.min(-1)>25)|(d.max(-1)<-45); pq=np.einsum('sk,fkd->fsd',bi,q[lf]).astype(int).clip(0,S-1); hp=raw[pq[...,1],pq[...,0]]; p3=np.einsum('sk,fkd->fsd',bi,V0[F[lf]])          # which faces really carry paint (their own pixels, not a neighbour's)
ar=np.linalg.norm(np.cross(V0[F[lf][:,1]]-V0[F[lf][:,0]],V0[F[lf][:,2]]-V0[F[lf][:,0]]),axis=1)/2*hp.mean(1); has_=np.where(hp.any(1))[0]; from scipy.sparse.csgraph import connected_components
Kf=F[lf][has_]; inc=sp.coo_matrix((np.ones(Kf.size),(np.repeat(np.arange(len(Kf)),3),Kf.ravel())),(len(Kf),len(V0))).tocsr(); nc,cl=connected_components(inc@inc.T); ca=np.bincount(cl,ar[has_]); print('painted areas on the legs, cm2',np.sort(ca)[::-1].round(1)[:24])
real=np.zeros(len(lf),bool); real[has_]=ca[cl]>3; pp=p3[real][hp[real]]; tr=cKDTree(pp); dd=tr.query(np.einsum('sk,fkd->fsd',bar,V0[F[lf]]).reshape(-1,3),distance_upper_bound=1.3)[0].reshape(len(lf),-1).min(1); plain=np.zeros(len(F),bool); plain[lf]=~(dd<1.2)
import sys; sys.path.insert(0,'/home/claude/tools'); import fbxparse          # the model has four-sided faces: a whole one is plain or it isn't
pvi=[g for g in fbxparse.parse('/home/claude/work/final/Basaultus_Pooltoy_v3.fbx')[0].find('Objects').children if g.name=='Geometry' and g.props[2]=='Mesh'][0].find('PolygonVertexIndex').props[0]; en=np.where(pvi<0)[0]; nt_=np.diff(np.r_[-1,en])-2; pid=np.repeat(np.arange(len(en)),nt_); assert len(pid)==len(F); whole=np.ones(len(en),bool); whole[pid[~plain]]=False; plain=whole[pid]
rest=np.zeros((S,S),np.uint8)
for t in q[~plain]: cv2.fillPoly(rest,[np.round(t).astype(np.int32)],1)
c=np.pad(cv2.dilate(rest,np.ones((9,9))).astype(np.int64).cumsum(0).cumsum(1),((1,0),(1,0))); found=None; print('plain faces',plain.sum(),'of',legw.sum(),'leg faces')
for PL_,PS,GUT in((768,64,40),(640,64,32),(512,64,40),(512,48,32),(384,48,32),(320,32,32),(256,32,32),(256,16,24)):
    for up in(False,True):
        bw,bh=(PS+2*GUT,PL_+2*GUT) if up else(PL_+2*GUT,PS+2*GUT); fr=c[bh:,bw:]-c[:-bh,bw:]-c[bh:,:-bw]+c[:-bh,:-bw]; ys,xs=np.where(fr==0)
        if len(ys): i=np.argmax(np.minimum.reduce([xs,ys,S-bw-xs,S-bh-ys])); found=(xs[i]+GUT,ys[i]+GUT); break
    if found: break
assert found,'no room for the patch'; X0,Y0=found; print('patch',PL_,'x',PS,'upright' if up else 'lying','at',X0,Y0)
box=(slice(Y0-GUT,Y0-GUT+bh),slice(X0-GUT,X0-GUT+bw)); r1=np.clip((np.arange(PL_+2*GUT)-GUT+.5)/PL_,0,1).astype(np.float32)*255; ramp=np.broadcast_to(r1[:,None] if up else r1,(bh,bw))
aomap=aomap.copy(); far=far.copy(); aomap[box]=ramp; far[box]=False; w=w.copy(); w[box]=1; ce=ce.copy(); ce[box]=1; isl[box]=1
for k,c in(('BaseColor',PV),('Latex_BaseColor',PL),('Normal',(255,128,128))): out[k][box]=np.asarray(c,np.uint8)
nuv=uv.copy(); hgt=(V0[F][...,1]/140+V0[F][...,2]/400+.25).clip(0,1); lo,sh=AO[plain]/255*PL_,hgt[plain]*PS; nuv[plain]=np.stack([(X0+(sh if up else lo))/S,1-(Y0+(lo if up else sh))/S],-1); D_=dict(Z); D_['uv']=nuv; np.savez('/home/claude/work/digi/body_full.npz',**D_)
def shade(old,full=True):        # same depth of shadow as on the rest of the body
    k=far[::4,::4]; o=(old if full else cv2.resize(old,(S,S)))[::4,::4]; pc=np.linspace(0,100,65); a,b=np.percentile(aomap[::4,::4][k],pc),np.percentile(o[k],pc); return np.interp(aomap,np.maximum.accumulate(a+np.arange(65)*1e-4),b).astype(np.float32)
for p in('','Latex_'):
    M=rd(p+'Mask'); ao=shade(M[...,0]); lines(M[...,1]); N=M.copy(); N[...,0]=mix(M[...,0].astype(np.float32),ao,w); N[...,1]=mix(M[...,1].astype(np.float32),0,ce); sm=np.bincount(M[...,2][L&~painted]).argmax(); N[...,2]=mix(M[...,2].astype(np.float32),sm,ce); print(int((N[...,1][L]>60).sum()),'smoothness',sm)
    out[p+'Mask']=N; ms=rd(p+'MetallicSmoothness'); ms[...,3]=N[...,2]; out[p+'MetallicSmoothness']=ms
o=rd('Occlusion'); g=(o if o.ndim==2 else o[...,0]).astype(np.float32); im=isl.astype(np.float32); sm=lambda I: cv2.resize(I,(1024,1024),interpolation=cv2.INTER_AREA); cov=sm(im); has=cov>.02; _,(y1,x1)=nd.distance_transform_edt(~has,return_indices=True)
inside=lambda I: (sm((I*im).astype(np.float32))/np.maximum(cov,1e-3))[y1,x1]          # average over skin only, then carry on into the gutter
gap=np.hypot(y1-np.arange(1024)[:,None],x1-np.arange(1024)[None])<6; out['Occlusion']=mix(g,inside(shade(g,False)),inside(w)*gap)
for k,v in out.items(): cv2.imwrite(f'{REPO}/{T}{k}.png',v,[cv2.IMWRITE_PNG_COMPRESSION,9]); cv2.imwrite(f'/home/claude/work/new/tex/Basaultus_{k}.png',v)
chg=(np.abs(out['BaseColor'].astype(int)-base).max(-1)>1); print('colour changed outside the legs',int((chg&(w<=0)).sum()))
