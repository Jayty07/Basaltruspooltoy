"""the flat bits round the feet of the tail spikes that are really the tail's own skin (they lie on its round surface) -> keep/skirt.npy, one flag per face"""
import numpy as np; from scipy.optimize import least_squares
P=np.load('keep/panels.npz',allow_pickle=True); O=np.load('/home/claude/work/digi/before_seams.npz',allow_pickle=True); V=O['v'].astype(float); F=O['F']; C=V[F].mean(1); n=P['names'][P['L']-1].astype(str); N=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); N/=np.maximum(np.linalg.norm(N,axis=1),1e-9)[:,None]
tail=np.char.startswith(n,'tail'); zs=np.arange(-470,-88,8.); fit=[]
for z in zs:
    m=tail&(abs(C[:,2]-z)<9); X=C[m][:,:2]; s=least_squares(lambda q:np.hypot(X[:,0],X[:,1]-q[0])-q[1],[X[:,1].mean(),X[:,0].max()],loss='soft_l1'); fit.append(s.x)
fit=np.array(fit); yc=np.interp(C[:,2],zs,fit[:,0]); r=np.interp(C[:,2],zs,fit[:,1]); rad=np.hypot(C[:,0],C[:,1]-yc); rn=(N[:,0]*C[:,0]+N[:,1]*(C[:,1]-yc))/np.maximum(rad,1e-6)
sk=np.char.startswith(n,'spine')&(C[:,2]<-92)&(rad>r*.7)&(rad<r*1.0+.35)&(rn>.7)
for k in np.unique(P['comp'][np.char.startswith(n,'spine')&(C[:,2]<-92)]):          # little round beads between the spikes stay black, little flat leftovers belong to the skin
    m=P['comp']==k; e=np.ptp(C[m],axis=0)
    if e[2]<14: sk[m]=e[1]<=5.6
print('radius',fit[::6,1].round(1),'skirt faces',sk.sum(),dict(zip(*np.unique(n[sk],return_counts=True)))); np.save('keep/skirt.npy',sk)
import sys
if len(sys.argv)>1:
    for i in(43487,43419,43424,3482,43360,43312,43291,3455,43218,28973,43494,43106,43522): print(i,C[i].round(0),'rad %.1f r %.1f rn %.2f'%(rad[i],r[i],rn[i]),n[i])
