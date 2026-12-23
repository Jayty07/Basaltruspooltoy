"""welds, gathers and wrinkles for the whole skin (weldbake.c) in the new layout -> /tmp/vinyl.npz (slopes, masks)"""
import re,subprocess,sys,time,numpy as np,cv2,trimesh
from scipy import ndimage as nd
S=int(sys.argv[1]) if len(sys.argv)>1 else 4096; Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); V=Z['v'].astype(float); F=Z['F']; uv=np.load('/tmp/uv_new.npy'); key=np.unique(np.round(np.load('/home/claude/work/digi/before_seams.npz')['v'],3),axis=0,return_inverse=True)[1].ravel(); K=key[F]; nk=key.max()+1; P=np.zeros((nk,3)); P[key]=V
n=np.cross(P[K[:,1]]-P[K[:,0]],P[K[:,2]]-P[K[:,0]]); N=np.zeros((nk,3)); [np.add.at(N,K[:,i],n) for i in range(3)]; N/=np.maximum(np.linalg.norm(N,axis=1),1e-9)[:,None]
px=np.stack([uv[...,0]*S,(1-uv[...,1])*S],-1); e1,e2=P[K[:,1]]-P[K[:,0]],P[K[:,2]]-P[K[:,0]]; d1,d2=uv[:,1]-uv[:,0],uv[:,2]-uv[:,0]; det=d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0]; det=np.where(np.abs(det)<1e-14,1e-14,det); T=(e1*d2[:,1:2]-e2*d1[:,1:2])/det[:,None]; B=(e2*d1[:,0:1]-e1*d2[:,0:1])/det[:,None]; ln=lambda a:a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-9); w=np.linalg.norm(n,axis=1)[:,None]
q=np.unique(np.c_[K.ravel(),np.round(uv.reshape(-1,2)*1e5).astype(np.int64)],axis=0,return_inverse=True)[1].ravel(); TT=np.zeros((q.max()+1,3)); BB=TT.copy(); np.add.at(TT,q,np.repeat(ln(T)*w,3,0)); np.add.at(BB,q,np.repeat(ln(B)*w,3,0)); TT,BB=ln(TT)[q].reshape(-1,3,3),ln(BB)[q].reshape(-1,3,3)
Q=np.load('pattern.npz'); names=Q['names']; RE={'tail ring':1.15,'tail side':1.,'tail base':1.4,'shoulder':1.35,'hip':1.45,'arm':1.15,'leg':1.4,'side':1.1,'wrist':.75,'hand':.45,'claws':.3,'spines':.45,'mane':.45,'front middle':.6,'neck':.8,'belly panel':.8,'fold':1.2}
GA={'neck':.5,'belly panel':.25,'side':.8,'wrist':.55,'spines':.35,'mane':.35,'front middle':.3,'hand':.55,'claws':.25,'fold':.35}; ga=lambda n:next((GA[x] for x in GA if n.startswith(x)),1.)
def bend(p,t,n,s,cl):
    """how much the weld bends outward here (1/cm, over about 12 cm): only there do the sheets have too much vinyl"""
    m=len(p); h=max(int(6/.4),1); i=np.arange(m); L=s[-1]
    if cl: a,b=(i-h)%m,(i+h)%m; ds=np.full(m,2*h*L/max(m,1))
    else: a,b=np.maximum(i-h,0),np.minimum(i+h,m-1); ds=np.maximum(s[b]-s[a],.4)
    k=-((t[b]-t[a])*n).sum(1)/ds; w=np.hanning(2*min(h,max(m//2-1,1))+3); w/=w.sum(); return np.convolve(np.pad(k,len(w)//2,mode='wrap' if cl else 'edge'),w,'valid')[:m]
rows=[]; closed=Q['closed']
for j,nm in enumerate(names):
    m=Q['i']==j; k=next(x for x in RE if nm.startswith(x)); s=Q['s'][m]; kb=bend(Q['p'][m],Q['t'][m],Q['n'][m],s,closed[j]); f=np.clip((kb-.003)/.020,.06,1.15); print('  %-13s bends %.3f..%.3f  folds %.2f'%(nm,*np.percentile(kb,[5,95]),f.mean())) if j<33 else 0; rows.append(np.c_[Q['p'][m],Q['t'][m],Q['n'][m],s,Q['k'][m],Q['g'][m]*ga(nm)*f,np.full(m.sum(),s[-1]),np.full(m.sum(),RE[k]),np.full(m.sum(),j)])
E='/home/claude/basaltruspooltoy/Assets/Basaultus/Editor/'; t=open(E+'BasaultusHandleData.cs').read(); C=[]; mesh=trimesh.Trimesh(P,K[(K[:,0]!=K[:,1])&(K[:,1]!=K[:,2])&(K[:,2]!=K[:,0])],process=False)
def ringweld(c,nn,r,k,g,re,j):
    a=ln(np.cross(nn,[0,0,1.] if abs(nn[2])<.9 else [0,1.,0])); b=np.cross(nn,a); th=np.linspace(0,2*np.pi,int(2*np.pi*r/.4)+1); p,_,fi=trimesh.proximity.closest_point(mesh,c+r*(np.cos(th)[:,None]*a+np.sin(th)[:,None]*b)); tn=ln(np.gradient(p,axis=0)); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]; o=np.ones(len(p)); rows.append(np.c_[p,tn,np.tile(nn,(len(p),1)),s,o*k,o*g,o*s[-1],o*re,o*j])
num=lambda s:np.array([float(x) for x in s.replace('f','').split(',')]); j=len(names)
for m in re.finditer(r'new HandleSurface\("(\w+)", "[^"]+", new Vector3\(([^)]*)\), new Vector3\(([^)]*)\), new Vector3\(([^)]*)\),\s*([\d.]+)f',t):
    c,nn,al=num(m[2]),ln(num(m[3])),ln(num(m[4])); L=float(m[5])
    for sd in(-1,1): f=trimesh.proximity.closest_point(mesh,[c+al*sd*(L*.5)])[0][0]; C.append([*f,*nn,4.4,10.,1.,15])
vp,vn=np.array([7.,143.,37.6]),ln(np.array([.2548,-.3296,.9091])); ringweld(vp,vn,5.6,.55,.5,.45,j); C.append([*vp,*vn,6.2,8.,.7,20]); print(len(C),'stress points,',len(rows),'seams')
R=np.vstack(rows).astype('<f4'); C=np.array(C,'<f4'); tri=np.concatenate([px,P[K],N[K],TT,BB],-1).astype('<f4')
with open('/tmp/wb.in','wb') as f: f.write(np.array([S,len(F),len(R),len(C),0],'<i4').tobytes()+tri.tobytes()+R.tobytes()+C.tobytes())
t0=time.time(); subprocess.check_call(['./weldbake','/tmp/wb.in','/tmp/wb.out']); print('baked in %.0f s'%(time.time()-t0)); O=np.fromfile('/tmp/wb.out','<f4',S*S*6).reshape(S,S,6); M=np.fromfile('/tmp/wb.out',np.uint8,offset=S*S*24).reshape(S,S); print('covered %.2f'%(M>0).mean(),'steepest weld %.2f wrinkles %.2f'%tuple(np.percentile(np.hypot(O[...,a],O[...,a+1])[M>0],99.7) for a in(0,2)))
d,(iy,ix)=nd.distance_transform_edt(M==0,return_indices=True); g=(d>0)&(d<14); O[g]=O[iy[g],ix[g]]; O[d>=14]=0; np.save('/tmp/vinyl.npy',O.astype(np.float32)); np.save('/tmp/vinyl_m.npy',M)
def nmap(sx,sy,seed=1): z=1/np.sqrt(1+sx*sx+sy*sy); r=np.random.default_rng(seed); q=lambda a:np.clip(a*127.5+127.5+r.random(a.shape,np.float32)*.8+.1,0,255).astype(np.uint8); return np.dstack([q(z),q(sy*z),q(sx*z)])
if __name__=='__main__': cv2.imwrite('/tmp/vn_weld.png',nmap(O[...,0],O[...,1])); cv2.imwrite('/tmp/vn_wrk.png',nmap(O[...,2],O[...,3])); cv2.imwrite('/tmp/vn_all.png',nmap(O[...,0]+O[...,2],O[...,1]+O[...,3])); cv2.imwrite('/tmp/v_mask.png',(O[...,4]*255).astype(np.uint8)); cv2.imwrite('/tmp/v_cav.png',255-(O[...,5]*255).astype(np.uint8))
