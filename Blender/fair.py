"""Separated balloon thighs: rest + inflated positions, weights, UVs."""
import numpy as np, cv2, sys
from scipy.sparse import coo_matrix, diags, vstack, identity
from scipy.sparse.linalg import splu, spsolve
from scipy.ndimage import gaussian_filter1d
from scipy.spatial import cKDTree
import legs_shape as L
D=np.load('flipped.npz'); V=D['V'];T=D['T'];mi=D['mi'];U=D['U'].copy();oid=D['oid']; n=len(V)
B=np.load('/home/claude/work/body.npz',allow_pickle=True); W0=B['W'];BN=[str(x) for x in B['BN']]; dl=np.load('/home/claude/work/inflate_delta.npy'); v0=B['v']; F0=B['F']
P=L.P
# ---- gap half-widths: the cut that was made, the wanted rest shape and the wanted inflated shape
yy=np.arange(20,190,.5)
def low(tab_y,tab_x,s=3): t=gaussian_filter1d(np.interp(yy,tab_y,tab_x),s); return lambda y: np.interp(y,yy,t)
cut_low=low([40,62,67,71,74,80,88],[3,3,5.5,12,15,19,42])
g_cut=lambda y,z: L.smin(np.where(y<74,60.,L.inner(L.THIGH,y,z,40.)),cut_low(y),3.)
REST=dict(c=np.array([37.,97.5,11.]),r=np.array([36.35,34.5,41.]))              # about 0.7 cm each side at the fullest point
INFL=dict(c=np.array([48.5,103.,17.]),r=np.array([48.5,43.,65.]));SHI=dict(c=np.array([44.,52.,3.]),r=np.array([43.4,33.,50.]))                 # presses into a small contact patch
rest_low=low([40,60,66,70,73,78,84],[3.6,3.6,6,9.5,10.5,14,42],2.5)
def inn(E,y,z,cap,p): L.P,q=p,L.P; r=L.inner(E,y,z,cap); L.P=q; return r
g_rest=lambda y,z: L.smin(np.where(y<70,60.,inn(REST,y,z,40.,2.55)),rest_low(y),2.5)
g_infl=lambda y,z: np.maximum(L.smin(inn(INFL,y,z,52.,2.35),inn(SHI,y,z,52.,2.2),4.),.45)
E=np.vstack([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]); A=coo_matrix((np.ones(len(E)*2),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(n,n)).tocsr(); A.data[:]=1
wall=np.zeros(n,bool); wall[np.unique(T[mi==1])]=True; seam=np.zeros(n,bool); seam[np.intersect1d(T[mi==1],T[mi==0])]=True; inner=wall&~seam
def rings(m,k):
    m=m.copy()
    for _ in range(k): m=m|((A@m.astype(float))>0)
    return m
# geodesic-ish distance from the seam (cm) along the mesh
from scipy.sparse.csgraph import dijkstra
el=np.linalg.norm(V[E[:,0]]-V[E[:,1]],axis=1); G=coo_matrix((el,(E[:,0],E[:,1])),(n,n)).tocsr(); G=G.maximum(G.T)
ds=dijkstra(G,directed=False,indices=np.where(seam)[0],min_only=True)
band=(ds<10)&~wall&(V[:,1]<120); free=wall|band
# cotangent laplacian (rest), clamped
def lap(X):
    r=[];c=[];w=[]
    for i,j,k in ((0,1,2),(1,2,0),(2,0,1)):
        a=X[T[:,i]]-X[T[:,k]]; b=X[T[:,j]]-X[T[:,k]]; ct=(a*b).sum(1)/(np.linalg.norm(np.cross(a,b),axis=1)+1e-9); ct=np.clip(ct,.05,5)/2
        r+=[T[:,i],T[:,j]];c+=[T[:,j],T[:,i]];w+=[ct,ct]
    M=coo_matrix((np.concatenate(w),(np.concatenate(r),np.concatenate(c))),(n,n)).tocsr(); d=np.asarray(M.sum(1)).ravel(); return (diags(1/np.maximum(d,1e-9))@M-identity(n)).tocsr()
def fair(X,tgt,wt,stiff,Lp=None):
    Lp=lap(X) if Lp is None else Lp; act=rings(free,2); rows=rings(free,1); LL=(diags(stiff)@Lp)[np.where(rows)[0]]
    fi=np.where(free)[0]; fx=np.where(~free)[0]; H=LL[:,fi]; b=-LL[:,fx]@X[fx]; w2=diags(wt[fi]**2)
    lu=splu((H.T@H+w2+1e-9*identity(len(fi))).tocsc()); Y=X.copy(); rhs=H.T@b+w2@tgt[fi]; Y[fi]=np.column_stack([lu.solve(rhs[:,k]) for k in range(3)]); return Y
sgn=np.sign(V[:,0]); t=np.clip(np.abs(V[:,0])/np.maximum(g_cut(V[:,1],V[:,2]),.5),0,1)
# anchors: original skin holds its place away from the seam, the wall follows the balloon
ring=lambda d,a,b: np.clip((d-a)/(b-a),0,1)
wt=np.where(wall,.55*ring(ds,1.0,7),1.6*ring(ds,1.5,10)**2); wt[free]+=.02
X=V.copy()
# relax the ragged seam first, then push the walls out to the balloon
tg=V.copy(); tg[wall,0]=(sgn*t*g_rest(V[:,1],V[:,2]))[wall]
for it in range(3): X=fair(X,tg,wt,np.ones(n))
rest=X
# ---- weights: every wall belongs to its own leg
W=np.zeros((n,len(BN))); o=oid>=0; W[o]=W0[oid[o]]
iL={b:BN.index(b) for b in BN}; Ls=['pelvis.L','thigh.L','shin.L','foot.L','toe.L','heel.02.L']
def own_side(W,x,y):
    W=W.copy(); k=np.clip(.5+x/5.0,0,1)   # share that stays on / goes to the left
    for a in Ls[1:]:
        l,r=iL[a],iL[a[:-1]+'R']; s=W[:,l]+W[:,r]; m=y<125; W[m,l]=(s*k)[m]; W[m,r]=(s*(1-k))[m]
    return W
legreg=(V[:,1]<125)
W=own_side(W,V[:,0],V[:,1])
known=(~wall)&~(band&(ds<2.0)); 
Lr=lap(rest); hold=np.zeros(n); tw=np.zeros_like(W)
arch=wall&(t<.35)&(V[:,1]>L.crotch(V[:,2])-6)&(ds>2); tw[arch,iL['spine']]=1; hold[arch]=.35
own=wall&(t>.8)&(V[:,1]>76)&(V[:,1]<101)
for s,a in((1,'thigh.L'),(-1,'thigh.R')): m=own&(sgn==s); tw[m,iL[a]]=1; hold[m]=.12
fi=np.where(~known)[0]; kn=np.where(known)[0]; M=-Lr[fi]; lu=splu((M[:,fi]+diags(hold[fi])).tocsc()); W[fi]=np.column_stack([lu.solve((-M[:,kn]@W[kn,j])+hold[fi]*tw[fi,j]) for j in range(W.shape[1])])
W=np.clip(W,0,None); W=own_side(W,rest[:,0],V[:,1]); W[~wall&~band&~legreg]=W[~wall&~band&~legreg]
o4=np.argsort(-W,1)[:,4:]; np.put_along_axis(W,o4,0,1); W/=W.sum(1,keepdims=True)
cross=[(np.minimum(W[:,iL['thigh.L']]+W[:,iL['shin.L']],W[:,iL['thigh.R']]+W[:,iL['shin.R']])>.02).sum()]; print('verts still shared by both legs',cross,'(was 1429)')
# ---- inflated
De=np.zeros((n,3)); De[o]=dl[oid[o]]; lu=splu(M[:,fi].tocsc()); De[fi]=np.column_stack([lu.solve(-M[:,kn]@De[kn,j]) for j in range(3)])
I0=rest+De; 
# the arch rises a little less than the skin around it so the crease stays; thigh skin that used to cross the middle comes back to its own side
tI=I0.copy(); yI,zI=I0[:,1],I0[:,2]; tI[wall,0]=(sgn*np.clip(t,0,1)*g_infl(yI,zI))[wall]
low_leg=(~wall)&(V[:,1]<112)&(V[:,1]>30)&(np.abs(V[:,0])<34)&(np.sign(V[:,0])!=0)
lim=g_infl(yI,zI); x=np.abs(I0[:,0])*np.sign(I0[:,0]*sgn)      # signed distance on own side
lim=np.where(lim>40,.45,np.minimum(lim,12)); push=low_leg&(x<lim); tI[push,0]=(sgn*lim)[push]
free2=free.copy(); free=free|rings(push,3)|((ds<26)&(V[:,1]<121))
# wall: the same spot on the inflated balloon as on the resting one
u=(rest-np.where((sgn>0)[:,None],1,np.array([-1,1,1]))*REST['c'])/REST['r']; q=(np.abs(u)**2.35).sum(1)**(1/2.35); u/=np.maximum(q,.5)[:,None]
BT=np.where((sgn>0)[:,None],1,np.array([-1,1,1]))*INFL['c']+u*INFL['r']; BT[:,0]=sgn*np.maximum(BT[:,0]*sgn,.45)
ss=lambda a: (lambda c: c*c*(3-2*c))(np.clip(a,0,1))
gate=ss((V[:,1]-71)/12)*ss((119-V[:,1])/12)*ss((rest[:,2]+24)/22)*np.where(wall,ss((t-.45)/.45),1); sd=np.where(wall,ds,-ds)
up=gate*ss((sd+16)/21); reg=free&(np.abs(V[:,0])>1e-3)
# skin outside the seam slides toward the balloon only along the balloon's own direction (keeps its texture in place)
nb=np.abs(u)**1.35*np.sign(u)/INFL['r']; nb/=np.linalg.norm(nb,axis=1,keepdims=True)+1e-9
full=BT-I0; along=(full*nb).sum(1,keepdims=True)*nb; mv=np.where(wall[:,None],full,along*(1-ss((sd+8)/8))[:,None]+full*ss((sd+8)/8)[:,None])
Y=I0.copy(); Y[reg]+=(up[:,None]*mv)[reg]
rem=wall&(up<.98); Y[rem]=(up[:,None]*Y+(1-up[:,None])*tI)[rem]; Y[push&~wall,0]=np.where(np.abs(Y[:,0])<lim,tI[:,0],Y[:,0])[push&~wall]
tI=Y.copy(); wI=np.where(wall,.10+.25*up*ring(ds,1,8),.10+1.2*ring(ds,3,22)**1.5); um=np.ones(n)
lo=(~wall)&(V[:,1]<71)&~push; wI[lo]=np.maximum(wI,.35*ring(ds,1,8))[lo]
for it in range(2): Y=fair(Y,tI,wI,um,.4*lap(rest)+.6*lap(Y))
# last polish: a volume-keeping smooth over the front seam only
A2=diags(1/np.maximum(np.asarray(A.sum(1)).ravel(),1))@A; k=(free&(V[:,1]>78)&(V[:,1]<119)&(rest[:,2]>0)&(np.abs(V[:,0])>6)).astype(float)*np.clip((16-ds)/10,0,1); k[wall]=np.where((V[:,1]>78)&(rest[:,2]>10)&(np.abs(V[:,0])>6),np.clip((22-ds)/10,0,1),0)[wall]; k=(A2@(A2@k))*free
for it in range(24): Y+=.6*k[:,None]*(A2@Y-Y); Y-=.62*k[:,None]*(A2@Y-Y)
bad=(V[:,1]<118)&(V[:,1]>30)&(np.abs(V[:,0])>.6)&(Y[:,0]*sgn<.35)&free; Y[bad,0]=(sgn*.35)[bad]
print('inflated crossings fixed',bad.sum())
free=free2
ob=o&(~free); print('moved original verts',(np.linalg.norm(rest-V,axis=1)[o]>.05).sum(),'max',np.linalg.norm(rest-V,axis=1)[o].max().round(2))
# ---- UVs: walls use a plain patch of the same latex colour
tex='/home/claude/basaltruspooltoy/Assets/Basaultus/Textures/'
np.savez('legs.npz',V=V,rest=rest,infl=Y,T=T,mi=mi,U=U,oid=oid,W=W,t=t,wall=wall,seam=seam,ds=ds,free=free)
for nm,X in(('rest',rest),('infl',Y)):
    m=wall&(np.abs(V[:,0])>1); print(nm,'gap between thighs, cm:',{y:round(2*np.abs(X[m&(np.abs(X[:,1]-y)<3)&(np.abs(X[:,2]-10)<14),0]).min(),2) for y in(62,76,84,92,100)})
import sys; sys.argv=['x']; from slices import sheet
sheet([(v0+dl,F0,(170,190,255)),(Y,T,(60,60,230)),(v0,F0,(190,190,190)),(rest,T,(0,0,0))],'slices2.png')
