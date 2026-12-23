"""final relief, shine, seam and shadow maps -> /tmp/new_*.png. Weld relief and wrinkles are separate for VRChat (the wrinkles follow the air), one map for Resonite."""
import numpy as np, cv2
from scipy import ndimage as nd
S=4096; O=np.load('/tmp/vinyl.npy',mmap_mode='r'); I=np.load('/tmp/rm_face.npy'); on=I>=0; D,(iy,ix)=nd.distance_transform_edt(~on,return_indices=True); ao=np.load('/tmp/rm_ao.npy')[iy,ix]; cls=np.load('/tmp/cls.npy'); head=np.load('/tmp/headmask.npy'); old=cv2.imread('/home/claude/work/oldtex/Basaultus_Mask.png',-1); xy=np.load('/tmp/rm_xy.npy')-.5
o=cv2.remap(old,xy[...,0],xy[...,1],cv2.INTER_LINEAR)[...,0]; k=on[::4,::4]; pc=np.linspace(0,100,65); a,b=np.percentile(ao[::4,::4][k],pc),np.percentile(o[::4,::4][k],pc); depth=np.interp(ao,np.maximum.accumulate(a+np.arange(65)*1e-4),b).astype(np.float32); print('old depth',np.percentile(b,[0,10,50,100]).round())          # as deep as the shadows were
cav=np.array(O[...,5]); weld=np.array(O[...,4]); gut=D<26
B=np.where(gut,depth*(1-.5*cav),255); G=np.where(gut,weld*255,0)
for n,sm in(('Mask',(204,209,204,217)),('Latex_Mask',(229,209,204,232))):
    r=np.array(sm,np.float32)[cls]; r=cv2.GaussianBlur(r,(0,0),1.5)-26*weld; M=np.dstack([B,G,np.where(gut,r,sm[0]),np.full((S,S),255.)]); M=np.clip(M+.5,0,255).astype(np.uint8); cv2.imwrite(f'/tmp/new_{n}.png',M); ms=np.zeros((S,S,4),np.uint8); ms[...,3]=M[...,2]; cv2.imwrite('/tmp/new_'+n.replace('Mask','MetallicSmoothness')+'.png',ms)
cov=cv2.resize(on.astype(np.float32),(1024,1024),interpolation=cv2.INTER_AREA); has=cov>.02; _,(y,x)=nd.distance_transform_edt(~has,return_indices=True); cv2.imwrite('/tmp/new_Occlusion.png',np.clip((cv2.resize((B*on).astype(np.float32),(1024,1024),interpolation=cv2.INTER_AREA)/np.maximum(cov,1e-3))[y,x]+.5,0,255).astype(np.uint8))
def nmap(sx,sy,seed=1): z=1/np.sqrt(1+sx*sx+sy*sy); r=np.random.default_rng(seed); flat=np.hypot(sx,sy)<.0035; q=lambda a,f:np.where(flat,f,np.clip(a*127.5+127.5+r.random(a.shape,np.float32)*.8+.1,0,255)).astype(np.uint8); return np.dstack([q(z,255),q(sy*z,128),q(sx*z,128)])
wx,wy,gx,gy=[np.array(O[...,i]) for i in range(4)]; sv=lambda n,i: cv2.imwrite(n,i,[cv2.IMWRITE_PNG_COMPRESSION,9])
sv('/tmp/new_Normal.png',nmap(wx,wy)); sv('/tmp/new_NormalFull.png',nmap(wx+gx,wy+gy))
h=lambda q:cv2.resize(q,(2048,2048),interpolation=cv2.INTER_AREA); sv('/tmp/new_Wrinkles.png',nmap(h(gx),h(gy)))
