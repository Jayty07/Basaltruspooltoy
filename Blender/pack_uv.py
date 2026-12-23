"""fixes the few sheets that don't lie flat, sizes them (more detail for the face) and packs them -> /tmp/uv_new.npy (0..1, v up)"""
import numpy as np, xatlas, cv2, sys; from stretch import *
uv=np.load('/tmp/uv_raw.npy'); isl=islands(uv); 
def overlap(uv,f,m,res=700):
    q=uv[f]; lo=q.reshape(-1,2).min(0); sz=np.ptp(q.reshape(-1,2),axis=0).max(); p=((q-lo)/sz*res*16).astype(np.int32); c=np.zeros((res+2,res+2),np.uint16); 
    for t in p: b=np.zeros_like(c,np.uint8); x0,y0=(t.min(0)//16); x1,y1=t.max(0)//16+2; w=np.zeros((y1-y0,x1-x0),np.uint8); cv2.fillConvexPoly(w,t-np.array([x0,y0])*16,1,cv2.LINE_8,4); c[y0:y1,x0:x1]+=w[:c.shape[0]-y0,:c.shape[1]-x0]
    e=(c>=3).sum(); return e/max((c>0).sum(),1)
s1,s2,det,m=measure(uv,isl); ar=np.bincount(isl,area); redo=[]
for i in range(isl.max()+1):
    f=np.where(isl==i)[0]; w=area[f]; sg=np.sign((det[f]*w).sum()); bad=w[(s2[f]<.35)|(s1[f]>2.3)|(det[f]*sg<=0)].sum()/w.sum(); ov=overlap(uv,f,m[i]) if len(f)>30 else 0
    if (bad>.12 and w.sum()>30) or ov>.03: redo.append(i); print('again:',names[L[f][0]-1],len(f),'faces, bad %.2f overlap %.2f'%(bad,ov))
nxt=isl.max()+1
for i in redo:
    f=np.where(isl==i)[0]; a=xatlas.Atlas(); vv,inv=np.unique(K[f],return_inverse=True); inv=inv.reshape(-1,3); a.add_mesh(P[vv].astype(np.float32),inv.astype(np.uint32)); co=xatlas.ChartOptions(); co.max_iterations=4; co.normal_deviation_weight=1.; co.max_cost=8.; a.generate(chart_options=co); mp,ix,u=a[0]; assert (mp[ix]==inv).all(); uv[f]=u[ix]*np.array([a.width,a.height])/1000
# a four-sided face must stay in one piece (the model file keeps one spot per corner): where its two halves were cut apart, the second is laid down next to the first
pid=np.load('/home/claude/bl/keep/panels.npz')['pid']; order=np.argsort(pid,kind='stable'); st=np.r_[0,np.where(np.diff(pid[order]))[0]+1,len(pid)]; nfix=0
for a_,b_ in zip(st[:-1],st[1:]):
    if b_-a_<2: continue
    fs=order[a_:b_]; big=fs[np.argmax(area[fs])]; got={K[big][c]:uv[big][c].copy() for c in range(3)}; todo=[f for f in fs if f!=big]
    if all(np.abs(uv[f][c]-got[K[f][c]]).max()<1e-7 for f in todo for c in range(3) if K[f][c] in got): continue
    A,B_,C_=P[K[big]]; ua,ub,uc=uv[big]; e1,e2=B_-A,C_-A; G=np.linalg.pinv(np.stack([e1,e2],1)); J=np.stack([ub-ua,uc-ua],1)@G; nr=np.cross(e1,e2); nr/=np.linalg.norm(nr)+1e-12; nfix+=1
    for f in todo:
        for c in range(3):
            k=K[f][c]
            if k not in got: got[k]=ua+J@(P[k]-A)
            uv[f][c]=got[k]
print('faces put back in one piece:',nfix)
isl=islands(uv); cx=P[K].mean(1)[:,0]          # the strip along the top of the tail folds over itself when laid flat: cut it down the middle
from overlap import overlaps
for i in np.where((np.bincount(isl)<600)&(np.bincount(isl)>150))[0]:
    f=np.where(isl==i)[0]
    if not names[L[f][0]-1].startswith('tail top') or cx[f].min()>-5 or cx[f].max()<5: continue
    uv[f[cx[f]<0]]+=np.array([500.,0.]); print('cut in two:',names[L[f][0]-1],len(f),'faces')
isl=islands(uv); s1,s2,det,m=measure(uv,isl); ni=isl.max()+1; sg=np.sign(np.bincount(isl,det*area)); print(ni,'pieces, flipped faces',int((det*sg[isl]<0).sum()))
# size: 1 unit = 1 cm times how much detail the piece deserves; every piece seen from outside (not mirrored)
Z=P[K].mean(1); W=np.ones(len(names)+1)
for j,n in enumerate(names,1): W[j]=1.9 if n.startswith('head') else 1.25 if n.startswith('hand') else 1.1 if n.startswith(('belly','pec','chest','claw','foot')) else .62 if n.startswith(('mane','spine')) else .8 if n.startswith('sole') else .97
out=np.zeros_like(uv)
for i in range(ni):
    f=isl==i; q=uv[f].copy(); q[...,0]*=sg[i]; q=q/m[i]*W[L[f][0]]; pts=q.reshape(-1,2); r=cv2.minAreaRect(pts.astype(np.float32)); th=np.radians(r[2]); R=np.array([[np.cos(th),np.sin(th)],[-np.sin(th),np.cos(th)]]); q=q@R.T; e=np.ptp(q.reshape(-1,2),axis=0); q=q[...,::-1]*np.array([1,-1]) if e[0]>e[1] else q; out[f]=q-q.reshape(-1,2).min(0)
a=xatlas.Atlas(); cor=out.reshape(-1,2); u,inv=np.unique(np.c_[np.repeat(isl,3),np.round(cor,5)],axis=0,return_inverse=True); inv=inv.ravel().reshape(-1,3); good=(inv[:,0]!=inv[:,1])&(inv[:,1]!=inv[:,2])&(inv[:,2]!=inv[:,0]); shift=np.cumsum(np.r_[0,[np.ptp(cor[np.repeat(isl,3)==i,0])+5 for i in range(ni)]])[u[:,0].astype(int)]; U=np.c_[u[:,1]+shift,u[:,2]].astype(np.float32); a.add_uv_mesh(U,inv[good].astype(np.uint32),isl[good].astype(np.uint32).reshape(-1,1))
po=xatlas.PackOptions(); po.resolution=4096; po.padding=10; po.bilinear=True; po.rotate_charts=True; po.bruteForce=False
lo,hi=3.,9.
for _ in range(7):
    t=(lo+hi)/2; b=xatlas.Atlas(); b.add_uv_mesh(U,inv[good].astype(np.uint32),isl[good].astype(np.uint32).reshape(-1,1)); po.texels_per_unit=t; b.generate(pack_options=po); ok=b.atlas_count==1
    if ok: lo=t; best=b
    else: hi=t
print('detail %.2f px per cm'%lo,'used %.0f%%'%(100*best.utilization),best.width,best.height,'charts',best.chart_count); mp,ix,w=best[0]; new=np.zeros_like(uv); new[good]=(w[ix]*np.array([best.width,best.height]))/4096
bad=~good; new[bad]=new[good][0,0]; new[...,1]=1-new[...,1]          # v up
isl2=islands(new); s1,s2,det,m2=measure(new,isl2); print('after packing',isl2.max()+1,'pieces; face detail px/cm head %.1f body %.1f'%(np.median(m2[isl2[np.char.startswith(names[L-1].astype(str),'head')]])*4096,np.median(m2[isl2[np.char.startswith(names[L-1].astype(str),'tail')]])*4096)); np.save('/tmp/uv_new.npy',new); np.save('/home/claude/bl/keep/uv_new.npy',new)
I=np.zeros((1400,1400,3),np.uint8); rg=np.random.default_rng(3).integers(60,255,(len(names)+1,3)); 
for t,l in zip(new,L): cv2.fillConvexPoly(I,(np.c_[t[:,0],1-t[:,1]]*1400).astype(np.int32),rg[l].tolist())
cv2.imwrite('/tmp/atlas_new.png',I)
