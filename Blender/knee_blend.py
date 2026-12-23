"""After digi_relax.py: one skin over the knee. The crease between thigh and calf stays behind the knee, like on any bent leg; round the sides it runs out, and the
front is a smooth sheet from the quad over the kneecap into the shin (a thin-plate surface that meets both without an edge)."""
import numpy as np, scipy.sparse as sp, scipy.sparse.linalg as sl
from scipy.sparse.csgraph import dijkstra
A=np.load('/home/claude/work/final/body_full.npz',allow_pickle=True); import sys; IN=sys.argv[1] if len(sys.argv)>1 else '/home/claude/work/digi/body_full.npz'; B=dict(np.load(IN,allow_pickle=True)); F=A['F']; v0=A['v'].astype(float)
key=np.unique(np.round(v0,4),axis=0,return_inverse=True)[1].ravel(); nk=key.max()+1; cnt=np.bincount(key,minlength=nk); W=lambda X:np.stack([np.bincount(key,X[:,j].astype(float),nk)/cnt for j in range(3)],1); K=key[F]; K=K[(K[:,0]!=K[:,1])&(K[:,1]!=K[:,2])&(K[:,0]!=K[:,2])]
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1)); o=W(A['v']); E=np.unique(np.sort(np.vstack([K[:,[0,1]],K[:,[1,2]],K[:,[2,0]]]),1),axis=0)
def lap(P,cot):
    if not cot: w=np.ones(len(E)); i,j=E.T
    else:
        i=np.r_[K[:,0],K[:,1],K[:,2]]; j=np.r_[K[:,1],K[:,2],K[:,0]]; k=np.r_[K[:,2],K[:,0],K[:,1]]; a,b=P[i]-P[k],P[j]-P[k]; w=np.clip((a*b).sum(1)/np.maximum(np.linalg.norm(np.cross(a,b),axis=1),1e-6),.05,6)*.5
    M=sp.coo_matrix((np.r_[w,w],(np.r_[i,j],np.r_[j,i])),(nk,nk)).tocsr(); d=np.asarray(M.sum(1)).ravel(); return sp.identity(nk)-sp.diags(1/np.maximum(d,1e-9))@M
#            where the crease has run out (z), how far the new sheet reaches up the thigh / down the shin, kneecap height
import cv2; from scipy.spatial import cKDTree
tex=cv2.imread('/tmp/oldtex.png').astype(int); uv=A['uv']; H=tex.shape[0]; col=tex[((1-uv[...,1])*H).astype(int).clip(0,H-1),(uv[...,0]*H).astype(int).clip(0,H-1)]; paint=np.zeros(nk,bool); paint[key[F][np.abs(col-np.array([96,99,111])).max(-1)>=26]]=True
SET={'v':dict(z=(4,34),up=24,down=46,ball=(76,41,20)),'vi':dict(z=(6,40),up=30,down=58,ball=(88,50,22))}
ZN=np.zeros(nk)
for name,q in SET.items():
    P=W(B[name]); crease=80-.30*o[:,2]; h=o[:,1]-crease; new=P.copy()
    for s in(1,-1):
        side=(o[:,0]*s>1.5)&(o[:,2]>-37)&(o[:,1]>35)&(o[:,1]<135); on=side&(np.abs(h)<2.6)
        src=np.where(on)[0]; i,j=E.T; ok=side[i]&side[j]; G=sp.coo_matrix((np.linalg.norm(P[i]-P[j],axis=1)[ok]+1e-6,(i[ok],j[ok])),(nk,nk)).tocsr()
        D,_,near=dijkstra(G,directed=False,indices=src,min_only=True,return_predecessors=True,limit=60); f=np.zeros(nk); hit=near>=0; f[hit]=sm(*q['z'],P[near[hit],2])
        free=side&np.isfinite(D)&(D<np.where(h>0,q['up'],q['down'])*f); X=new.copy(); print(name,'LR'[s<0],'free',int(free.sum()))
        for it in range(5):
            L=lap(X,it>0); M=(L@L).tocsr(); I=np.where(free)[0]; R=np.where(~free)[0]; X[I]=sl.spsolve(M[I][:,I].tocsc(),-(M[I][:,R]@X[R]))
        # the kneecap: whatever of the sheet lies inside a ball at the front of the knee is pushed out onto it, softly
        y,z,R=q['ball']; c=np.array([37.*s,y,z]); d=X-c; r=np.linalg.norm(d,axis=1); k=5.; m=np.clip(.5+.5*(R-r)/k,0,1); tgt=r+(R-r)*m+k*m*(1-m)*.5; tgt=np.maximum(tgt,r); w=free*f*sm(-.2,.55,(d@np.array([0,-.3,.95]))/np.maximum(r,1e-6)); X=X+(w*(tgt-r)/np.maximum(r,1e-6))[:,None]*d
        for _ in range(10):                                                         # even out, without shrinking
            for lam in(.5,-.52): X=X-(lam*np.where(free,1,0))[:,None]*(lap(X,False)@X)
        # that's the shape. Now slide the skin along it: painted parts keep their size, the plain vinyl below takes the stretch
        S=X.copy(); T=K[(free[K]).any(1)]; tri=S[T]; tc=tri.mean(1); tree=cKDTree(tc)
        def onto(p):
            _,q0=tree.query(p,k=24); best=np.full(len(p),1e9); out=p.copy()
            for c0 in range(q0.shape[1]):
                a,b,c1=(tri[q0[:,c0],t] for t in range(3)); ab,ac,ap=b-a,c1-a,p-a; d1,d2=(ab*ap).sum(1),(ac*ap).sum(1); d00,d01,d11=(ab*ab).sum(1),(ab*ac).sum(1),(ac*ac).sum(1); den=np.maximum(d00*d11-d01*d01,1e-9); u=(d11*d1-d01*d2)/den; w=(d00*d2-d01*d1)/den
                u,w=np.maximum(u,0),np.maximum(w,0); t=np.maximum(u+w,1); u/=t; w/=t; cp=a+u[:,None]*ab+w[:,None]*ac; e=np.linalg.norm(cp-p,axis=1); m=e<best; best[m]=e[m]; out[m]=cp[m]
            return out
        i,j=E.T; ed=free[i]|free[j]; i,j=i[ed],j[ed]; stiff=np.where(paint[i]&paint[j],8.,np.where((h[i]>0)&(h[j]>0),1.5,.12)); l0=np.linalg.norm(P[i]-P[j],axis=1); l0=np.where(stiff<1,0,l0); I=np.where(free)[0]
        for it in range(260):
            d=X[j]-X[i]; l=np.maximum(np.linalg.norm(d,axis=1),1e-6); fc=(stiff*(l-l0)/l)[:,None]*d; G2=np.zeros_like(X); np.add.at(G2,i,fc); np.add.at(G2,j,-fc); Wd=np.zeros(nk); np.add.at(Wd,i,stiff); np.add.at(Wd,j,stiff)
            X[I]+=.7*G2[I]/np.maximum(Wd[I],1e-6)[:,None]; X[I]=onto(X[I])
        # round where the fold runs out, and wherever sliding pinched something: even the skin out a little, painted parts less
        ring=free.astype(float)
        for _ in range(3): ring=np.maximum(ring,.75*np.asarray(sp.coo_matrix((np.ones(2*len(E)),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(nk,nk)).tocsr()@ring/np.maximum(np.bincount(E.ravel(),minlength=nk),1)))
        zone=ring*side*np.where(paint,.35,1)*np.where(f>0,1,.6)
        def fold(Q):
            n=np.cross(Q[K[:,1]]-Q[K[:,0]],Q[K[:,2]]-Q[K[:,0]]); V=np.zeros((nk,3)); [np.add.at(V,K[:,t],n) for t in range(3)]; V=V-lap(Q,False)@V+V; m=V[K].sum(1); return (n*m).sum(1)<.15*np.linalg.norm(n,axis=1)*np.linalg.norm(m,axis=1)
        for it in range(60):
            bad=fold(X)&side[K].all(1)&(zone[K].max(1)>.05); 
            if not bad.any(): break
            w=np.zeros(nk); w[np.unique(K[bad])]=1; w=np.maximum(w,.7*(w-lap(X,False)@w)); w=np.maximum(w,.5*(w-lap(X,False)@w)); X=X-(.45*np.clip(w,0,1)*np.minimum(1,zone*1.4))[:,None]*(lap(X,False)@X)
        for _ in range(5):
            for lam in(.45,-.46): X=X-(lam*zone)[:,None]*(lap(X,False)@X)
        print('   pinched triangles left',int((fold(X)&side[K].all(1)&free[K].any(1)).sum()))
        print('   painted edges now %.2f of their length'%np.median((np.linalg.norm(X[i]-X[j],axis=1)/np.maximum(np.linalg.norm(P[i]-P[j],axis=1),1e-6))[stiff>5]))
        ZN=np.maximum(ZN,zone); ch=zone>0; new[ch]=X[ch]; new[:,0]=np.where(ch,np.maximum(new[:,0]*s,.5)*s,new[:,0])
    print('   moved up to %.1f cm'%np.linalg.norm(new-P,axis=1).max()); B[name]=new[key]
B['zone']=ZN[key]; np.savez(sys.argv[2] if len(sys.argv)>2 else '/home/claude/work/digi/body_full.npz',**B)
