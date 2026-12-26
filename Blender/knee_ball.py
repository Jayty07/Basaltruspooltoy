"""The knee as one round balloon. In the pose he stands in, the leg is turned into a solid shape and its front between thigh and shin is melted into one smooth dome (no crease, ridge or
corner there any more; behind the knee the fold stays). Then the skin is laid onto that shape without folding over itself and evened out to the size it has in the texture. in.npz -> out.npz"""
import sys,numpy as np,scipy.sparse as sp,scipy.sparse.linalg as sl; sys.path.insert(0,'/home/claude/bl'); from stand import *
from scipy import ndimage as nd; from scipy.spatial import cKDTree
IN,OUT=sys.argv[1:3]; Z=dict(np.load(IN,allow_pickle=True)); BN=[str(b) for b in Z['BN']]; W0=Z['W'].astype(float); F=Z['F']; M=bones(True)
_,first,key=np.unique(np.round(Z['v'],3),axis=0,return_index=True,return_inverse=True); key=key.ravel(); nk=len(first); K=key[F]; good=(K[:,0]!=K[:,1])&(K[:,1]!=K[:,2])&(K[:,0]!=K[:,2]); K=K[good]; UV=Z['uv'][good].astype(float)*4096/5.65
E,ei=np.unique(np.sort(np.vstack([K[:,[0,1]],K[:,[1,2]],K[:,[2,0]]]),1),axis=0,return_inverse=True); ei=ei.ravel(); LU=np.bincount(ei,np.concatenate([np.linalg.norm(UV[:,b]-UV[:,a],axis=1) for a,b in((0,1),(1,2),(2,0))]))/np.bincount(ei)          # how long each edge is in the texture (cm)
W=W0[first]; sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1)); i,j=E.T; legW={s:W[:,[BN.index(b+'.'+s) for b in('thigh','shin','foot')]].sum(1) for s in 'LR'}
A1=sp.coo_matrix((np.ones(2*len(E)),(np.r_[i,j],np.r_[j,i])),(nk,nk)).tocsr(); deg=np.asarray(A1.sum(1)).ravel(); avg=sp.diags(1/np.maximum(deg,1))@A1
rng=np.random.default_rng(3); H=1.0
def solid(P,tri,lo,n):          # signed distance of the leg, from many points on its skin
    T=P[tri]; ar=.5*np.linalg.norm(np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]),axis=1); c=rng.choice(len(T),260000,p=ar/ar.sum()); r=rng.random((len(c),2)); m=r.sum(1)>1; r[m]=1-r[m]; q=T[c,0]+(T[c,1]-T[c,0])*r[:,:1]+(T[c,2]-T[c,0])*r[:,1:]; nn=np.cross(T[c,1]-T[c,0],T[c,2]-T[c,0]); nn/=np.maximum(np.linalg.norm(nn,axis=1),1e-9)[:,None]
    G=np.stack(np.meshgrid(*[lo[a]+H*np.arange(n[a]) for a in range(3)],indexing='ij'),-1).reshape(-1,3); d,k=cKDTree(q).query(G,k=10,workers=2); s=((G[:,None]-q[k])*nn[k]).sum(-1); return (np.where(np.median(s,1)<0,-1,1)*d[:,0]).reshape(n),G.reshape(*n,3)
SET={'v':dict(front=59.5,s=8.5,y=(17,38),z=(4,30),cy=89.),'vi':dict(front=79.,s=11.,y=(24,50),z=(4,38),cy=91.)}; res={}; zone=np.zeros(nk); HANDLE={'L':(62.82,117.37,12.65),'R':(-62.82,117.37,12.65)}          # the thigh handles stay where they sit
for name,q in SET.items():
    P=skin(Z[name].astype(float),W0,BN,M)[first]; new=P.copy()
    for s,sg in(('L',1),('R',-1)):
        box=(P[:,0]*sg>.5)&(P[:,1]>25)&(P[:,1]<150)&(P[:,2]>-60)&(legW[s]>.3); tri=K[box[K].all(1)]; lo=np.array([-14. if sg>0 else -126.,24.,-44.]); n=np.array([140,126,150]); f,G=solid(P,tri,lo,n); X_,Y_,Z_=G[...,0]*sg,G[...,1],G[...,2]
        mask=lambda x,y,z:sm(q['y'][1],q['y'][0],np.abs(y-q['cy']))*sm(*q['z'],z)*sm(5,24,x+.35*np.maximum(z-30,0))          # the insides of the thighs keep their distance
        g=nd.gaussian_filter(np.clip(f,-30,30),q['s']/H); at=lambda A,p,o=1:nd.map_coordinates(A,((p-lo)/H).T,order=o,mode='nearest')
        ih=np.argmin(np.linalg.norm(Z['v'][first]-np.array(HANDLE[s]),axis=1)); hp=P[ih]; keep=lambda p:sm(15,34,np.linalg.norm(p-hp,axis=-1))
        ray=np.c_[np.full(400,38.*sg),np.full(400,q['cy']),np.linspace(10,95,400)]; gz=at(g,ray); off=np.interp(q['front'],ray[:,2],gz)          # as far forward as it was
        m=mask(X_,Y_,Z_)*keep(G); t=f*(1-m)+(g-off)*m; t=nd.gaussian_filter(t,1.2/H)*sm(0,.25,m)+t*(1-sm(0,.25,m)); gr=np.gradient(t,H); print('   ',name,s,'offset %.1f cm'%off)
        def grad(p): d=np.stack([at(a,p) for a in gr],1); return d/np.maximum(np.linalg.norm(d,axis=1,keepdims=True),1e-6)
        free=box&(mask(P[:,0]*sg,P[:,1],P[:,2])*keep(P)>.004); I=np.flatnonzero(free); X=new.copy(); near=np.flatnonzero(free[i]|free[j]); a,b=E[near].T; tf=np.flatnonzero(free[K].any(1)); dg=np.zeros(nk); np.add.at(dg,a,1); np.add.at(dg,b,1)
        def lay(X,n=6):
            for _ in range(n): X[I]-=np.clip(at(t,X[I]),-4,4)[:,None]*grad(X[I])
            return X
        def wrong(X): T=X[K[tf]]; nn=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); g_=grad(T.mean(1)); return (nn*g_).sum(1)<.2*np.linalg.norm(nn,axis=1)
        X=lay(X)
        for it in range(400):          # first only spread the points out evenly along the shape until nothing lies on its face
            d=(avg@X-X)[I]; g_=grad(X[I]); X[I]+=.6*(d-(d*g_).sum(1)[:,None]*g_)
            if it%5==4: X=lay(X,2)
        w0=wrong(X).sum()
        ar=lambda T:.5*np.linalg.norm(np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]),axis=1).sum(); ut=.5*np.abs((UV[tf,1,0]-UV[tf,0,0])*(UV[tf,2,1]-UV[tf,0,1])-(UV[tf,1,1]-UV[tf,0,1])*(UV[tf,2,0]-UV[tf,0,0])).sum()
        for it in range(900):          # then towards the size each bit has in the texture, as far as it goes without folding
            k=np.sqrt(ar(X[K[tf]])/ut); d=X[b]-X[a]; l=np.maximum(np.linalg.norm(d,axis=1),1e-6); l0=np.clip(LU[near]*k,1.0,None); fc=((l-l0)/l)[:,None]*d; Hh=np.zeros((nk,3)); np.add.at(Hh,a,fc); np.add.at(Hh,b,-fc); st=.45*Hh[I]/np.maximum(dg[I],1)[:,None]+.10*(avg@X-X)[I]; g_=grad(X[I]); X[I]+=st-(st*g_).sum(1)[:,None]*g_
            if it%5==4:
                X=lay(X,2); bad=wrong(X)
                if bad.any(): w=np.zeros(nk); w[np.unique(K[tf][bad])]=1; w=np.maximum(w,.7*(avg@w))*free; X+=(.8*np.clip(w,0,1))[:,None]*(avg@X-X); X=lay(X,1)
        X=lay(X,8); r=np.linalg.norm(X[a]-X[b],axis=1)/np.maximum(LU[near],1e-6); mv=np.linalg.norm(X-new,axis=1); print(name,s,'free',len(I),'front was at %.1f, now %.1f'%(P[free,2].max(),X[free,2].max()),'on their face: %d -> %d'%(w0,wrong(X).sum()),'size against the texture 5/50/95 %%: %s'%np.percentile(r,[5,50,95]).round(2),'off the shape %.2f'%np.abs(at(t,X[I])).max(),'moved up to %.1f'%mv.max())
        new[free]=X[free]; zone=np.maximum(zone,free*1.)
    res[name]=new
# where the fold behind the knee begins: the last small ridges are evened out
for name in SET:
    X=res[name]
    for sg in(1,-1):
        c=np.array([69.*sg,88.5,19.]) if name=='v' else np.array([78.*sg,80.,26.]); r0=17. if name=='v' else 20.; w=sm(1.,.35,np.linalg.norm(X-c,axis=1)/r0)*(np.maximum(legW['L'],legW['R'])>.3)
        for _ in range(16):
            for lam in(.5,-.51): X=X+(lam*w)[:,None]*(avg@X-X)
    res[name]=X; zone=np.maximum(zone,(np.linalg.norm(X-skin(Z[name].astype(float),W0,BN,M)[first],axis=1)>1e-3)*1.)
E2=1/np.maximum(np.linalg.norm(res['v'][i]-res['v'][j],axis=1),.05); A=sp.coo_matrix((np.r_[E2,E2],(np.r_[i,j],np.r_[j,i])),(nk,nk)).tocsr(); L=sp.identity(nk)-sp.diags(1/np.maximum(np.asarray(A.sum(1)).ravel(),1e-9))@A; Q=(L.T@L).tocsr(); W2=W.copy()
for s in 'LR':
    t,c=BN.index('thigh.'+s),BN.index('shin.'+s); tot=W[:,t]+W[:,c]; r=W[:,c]/np.maximum(tot,1e-9); I=np.flatnonzero((zone>0)&(tot>.5)&(legW[s]>.3)); R=np.setdiff1d(np.arange(nk),I); r[I]=np.clip(sl.spsolve(Q[I][:,I].tocsc(),-(Q[I][:,R]@r[R])),0,1); W2[I,c]=tot[I]*r[I]; W2[I,t]=tot[I]*(1-r[I]); print(s,'share of the shin in the knee %.2f-%.2f'%tuple(np.percentile(r[I],[3,97])))
Wn=W0.copy(); ch=(zone[key]>0); Wn[ch]=W2[key][ch]; Z['W']=Wn.astype(np.float32)
for name in SET: y=unskin(res[name][key],Wn,BN,M); old=Z[name].copy(); Z[name]=np.where(ch[:,None],y,Z[name]).astype(old.dtype); print(name,'moved up to %.1f cm in the model pose'%np.linalg.norm(Z[name]-old,axis=1).max())
Z['zone']=zone[key]; np.savez(OUT,**Z)
