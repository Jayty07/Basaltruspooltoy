"""colours in the new layout: every plain colour gets its one value back (the old painted weld lines and shading go, the new welds come from the maps), edges between colours are smoothed out.
The head keeps its painting. -> /tmp/new_BaseColor.png, /tmp/new_Latex_BaseColor.png"""
import numpy as np, cv2, sys
from scipy import ndimage as nd
S=4096; T='/home/claude/work/oldtex/Basaultus_'; xy=np.load('/tmp/rm_xy.npy')-.5; I=np.load('/tmp/rm_face.npy'); P=np.load('/home/claude/bl/keep/panels.npz',allow_pickle=True); names=P['names']; L=P['L']; ish=np.char.startswith(names[L-1].astype(str),'head'); on=I>=0; head=np.zeros((S,S),bool); head[on]=ish[I[on]]
near=nd.distance_transform_edt(~on,return_indices=True); D,(iy,ix)=near; gut=D<26; head=head[iy,ix]
out={}
def rs(n,k): r=cv2.remap(cv2.imread(T+n+'.png'),xy[...,0],xy[...,1],k); return r[iy,ix]
G=np.array((97,100,112.)); Or=np.array((16,108,246.)); C=np.array((186,190,206.)); K=np.array((36,38,46.)); LAT=np.array((17,15,16.))
b=rs('BaseColor',cv2.INTER_LINEAR); f=b.astype(np.float32); sat=f.max(-1)-f.min(-1); lum=f.mean(-1); cls=np.zeros((S,S),np.uint8)          # 0 grey 1 orange 2 cream 3 black
cls[lum<69]=3; cls[lum>146]=2; cls[sat>75]=1
print('share',[(cls[on]==i).mean().round(3) for i in range(4)])
# thin leftovers: painted lines and specks thinner than ~8 px turn into what is around them
def thin(c,r):
    m=(cls==c).astype(np.uint8); k=cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1)); op=cv2.dilate(cv2.erode(m,k),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+5,2*r+5))); return (m>0)&(op==0)
claw=cv2.dilate(((cls==2)&on).astype(np.uint8),np.ones((71,71)))>0          # the thin orange and black bands round the claws stay
for c,r in((3,4),(2,4),(0,3)):
    t=thin(c,r)&~head&~claw; ref=cls.copy(); _,(y,x)=nd.distance_transform_edt(t,return_indices=True); cls=np.where(t,ref[y,x],cls); print('thin',c,int((t&on).sum()))
# the orange rings of the tail run all the way up to the spikes instead of ending in ragged black patches; the spikes themselves are black
from scipy.spatial import cKDTree
kind=lambda w:np.r_[np.char.startswith(names[L-1].astype(str),w),False][I]          # -1 = nothing there
skirt=np.r_[np.load('/home/claude/bl/keep/skirt.npy'),False][I]; main=kind('tail')|skirt; Q3=np.load('/tmp/rm_z.npy',mmap_mode='r'); z=np.array(Q3[...,2]); tl=z<-92; bad=on&tl&main&(cls==3); wide=on&tl&main&(cv2.dilate(bad.astype(np.uint8),np.ones((9,9)))>0)
M3=np.array([.12,.12,1.]); gy,gx=np.where(on&tl&main&((cls==0)|(cls==1))&~(cv2.dilate(bad.astype(np.uint8),np.ones((21,21)))>0)); gy,gx=gy[::9],gx[::9]; by,bx=np.where(wide); T3=cKDTree(np.array(Q3)[gy,gx]*M3); _,ii=T3.query(np.array(Q3)[by,bx]*M3,k=9); cls[by,bx]=(cls[gy[ii],gx[ii]].mean(1)>.5).astype(np.uint8); print('black patches on the tail skin',int(bad.sum()),'-> its own rings')
sp_=on&(kind('spine')|kind('mane'))&~skirt&(cls!=3)&((z<-40)|kind('mane 5')); print('colour on the tail spikes',int(sp_.sum())); cls[sp_]=3; del Q3,main,wide,bad,tl,T3
cls=cls[iy,ix]; iy,ix=iy.astype(np.int16),ix.astype(np.int16)
# smooth the edges: each colour's share blurred, then sharpened to a clean antialiased edge
fine=cv2.dilate((((thin(1,7)|thin(3,7))&on)|(claw&((cls==1)|(cls==3)))).astype(np.uint8),np.ones((15,15))).astype(np.float32); fine=cv2.GaussianBlur(fine,(0,0),3)[...,None]
bl=lambda q:np.stack([cv2.GaussianBlur((cls==i).astype(np.float32),(0,0),q) for i in range(4)],-1); sh=bl(3.2)*(1-fine)+bl(1.1)*fine; top=sh.argmax(-1).astype(np.uint8); srt=np.partition(sh,2,-1)[...,2:]; gap=srt.max(-1)-srt.min(-1); q_=sh.copy(); np.put_along_axis(q_,top[...,None].astype(np.int64),-1,-1); s2=q_.argmax(-1).astype(np.uint8); del q_; g=np.hypot(cv2.Sobel(gap,cv2.CV_32F,1,0,scale=1/8),cv2.Sobel(gap,cv2.CV_32F,0,1,scale=1/8)); a=np.clip(.5+.5*gap/np.maximum(g,.04),0,1)[...,None]
a=a.astype(np.float32); top=top.astype(np.uint8); s2=s2.astype(np.uint8); del sh,srt,gap,g,f,sat,lum,z
def paint(pal): p=np.array(pal,np.float32); return p[top]*a+p[s2]*(1-a)
for n,pal in(('BaseColor',(G,Or,C,K)),('Latex_BaseColor',(LAT,Or,C,LAT))):
    flat=paint(pal); r=rs(n,cv2.INTER_CUBIC).astype(np.float32); d=np.abs(r-(G if n=='BaseColor' else LAT)).max(-1); near_=cv2.GaussianBlur((d>26).astype(np.float32),(0,0),2.5); w=np.clip(1.4-near_*6,0,1)*(d<30); hd=r+( (G if n=='BaseColor' else LAT)-r)*w[...,None]
    o=np.where(head[...,None],hd,flat); o[~gut]=G if n=='BaseColor' else LAT; out[n]=np.clip(o+.5,0,255).astype(np.uint8); cv2.imwrite(f'/tmp/new_{n}.png',out[n]); cv2.imwrite(f'/tmp/new_{n}_s.jpg',cv2.resize(out[n],(1400,1400),interpolation=cv2.INTER_AREA),[1,92])
df=np.abs(out['BaseColor'].astype(int)-b).max(-1); cv2.imwrite('/tmp/df.jpg',cv2.resize(np.where(on,np.clip(df*3,0,255),0).astype(np.uint8),(1400,1400),interpolation=cv2.INTER_AREA))

np.save('/tmp/cls.npy',cls); np.save('/tmp/headmask.npy',head)
