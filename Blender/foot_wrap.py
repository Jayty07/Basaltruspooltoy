"""Fits both feet of the model (rest and fully inflated) onto the smooth target in foot_shape.py. Vertices, UVs and weights stay; only positions move."""
import numpy as np, cv2, sys
from scipy.sparse import coo_matrix, csr_matrix, diags; from scipy.sparse.csgraph import connected_components; from scipy.sparse.linalg import spsolve
from foot_shape import Foot
Z=np.load('/home/claude/work/new/body_full.npz',allow_pickle=True) if len(sys.argv)<2 else np.load(sys.argv[1],allow_pickle=True)
v,vi,F,uv=Z['v'],Z['vi'],Z['F'],Z['uv']; N=len(v); tex=cv2.imread('/home/claude/work/new/tex/Basaultus_BaseColor.png'); H=tex.shape[0]
c=uv*.8+uv.mean(1,keepdims=True)*.2; col=tex[np.clip(((1-c[...,1])*H).astype(int),0,H-1),np.clip((c[...,0]*H).astype(int),0,H-1)].astype(float).mean(1); pale=col.min(1)>150
E=np.unique(np.sort(np.r_[F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]],1),axis=0); A=coo_matrix((np.ones(2*len(E)),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),shape=(N,N)).tocsr()
ss=lambda x,a,b:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
def grad(f,p,h=.05): return np.stack([(f(p+np.eye(3)[k]*h)-f(p-np.eye(3)[k]*h))/(2*h) for k in range(3)],-1)
def proj(f,p,w=1.,n=3):
    for _ in range(n):
        d=f(p); g=grad(f,p); p=p-(w*np.clip(d,-4,4)/np.maximum((g*g).sum(-1),.25))[...,None]*g if np.ndim(w)==0 else p-((w*np.clip(d,-4,4))/np.maximum((g*g).sum(-1),.25))[:,None]*g
    return p
def fit(side):
    sx=1 if side=='L' else -1; M=np.array([sx,1,1.]); X0={'r':v*M,'i':vi*M}; X=X0['r']
    reg=np.where((X[:,1]<80)&(X[:,0]>-1)&(X[:,2]<66)&(X[:,2]>-60)&(X[:,0]<92))[0]
    # only the leg shell the foot belongs to (the tail and hands can hang here too)
    m=np.zeros(N,bool); m[reg]=True; k=np.where(m[E].all(1))[0]; nc,lab=connected_components(coo_matrix((np.ones(len(k)),(E[k,0],E[k,1])),shape=(N,N)),False)
    cand=reg[X[reg,1]<8]; root=np.bincount(lab[cand]).argmax(); reg=reg[lab[reg]==root]; m[:]=False; m[reg]=True; idx=-np.ones(N,int); idx[reg]=np.arange(len(reg)); n=len(reg)
    f=np.where(m[F].all(1))[0]; T=idx[F[f]]; pf=pale[f]&(X[F[f]][...,2].mean(1)>25)&(X[F[f]][...,1].max(1)<30); y0=X[reg,1]
    a=A[reg][:,reg]; deg=np.asarray(a.sum(1)).ravel(); L=diags(1/deg)@a; ii,jj=a.nonzero(); wl=1/np.maximum(np.linalg.norm(X[reg][ii]-X[reg][jj],axis=1),.25); aw=csr_matrix((wl,(ii,jj)),shape=(n,n)); Lw=diags(1/np.asarray(aw.sum(1)).ravel())@aw
    # three claw patches, left to right
    pt=T[pf]; e=np.r_[pt[:,[0,1]],pt[:,[1,2]]]; _,pl=connected_components(coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),shape=(n,n)),False)
    ids,ct=np.unique(pl[np.unique(pt)],return_counts=True); ids=ids[np.argsort(-ct)][:3]; ids=sorted(ids,key=lambda i:X[reg][pl==i][:,0].mean()); claw=-np.ones(n,int)
    for q,i in enumerate(ids): claw[pl==i]=q
    pf=pf&(claw[T[:,0]]>=0); inner=np.ones(n,bool); inner[np.unique(T[~pf])]=False; ring=(claw>=0)&~inner; print(side,'region',n,'faces',len(T),'claws',[(int((claw==q).sum()),int((ring&(claw==q)).sum())) for q in range(3)])
    # the claw's true edge: where the texture turns from pale to black, sampled inside the triangles; it's a clean plane around each toe
    from scipy.sparse.csgraph import dijkstra
    X0r=X0['r'][reg]; G_=csr_matrix((np.linalg.norm(X0r[ii]-X0r[jj],axis=1),(ii,jj)),shape=(n,n)); par={}; cuff={}; CUFF=6.; K=14
    bc=np.array([(i/K,j/K) for i in range(K+1) for j in range(K+1-i)]); bc=np.c_[bc,1-bc.sum(1)]; nb=[(p,q) for p in range(len(bc)) for q in range(p) if np.abs(bc[p]-bc[q]).max()<1.01/K]
    near=dijkstra(G_,indices=[np.where(claw==q)[0][0] for q in range(3)]); own=near.argmin(0); fz=np.where((X0r[T][...,2].max(1)>24)&(X0r[T][...,1].min(1)<24))[0]
    pu=np.einsum('kb,fbd->fkd',bc,uv[f[fz]]); pc=tex[np.clip(((1-pu[...,1])*H).astype(int),0,H-1),np.clip((pu[...,0]*H).astype(int),0,H-1)].min(-1)>150; p3=np.einsum('kb,fbd->fkd',bc,X0r[T[fz]]); nb=np.array(nb); ch=pc[:,nb[:,0]]!=pc[:,nb[:,1]]; ff_,ee=np.where(ch); ep3=(p3[ff_,nb[ee,0]]+p3[ff_,nb[ee,1]])/2; eo=own[T[fz[ff_],0]]
    for q in range(3):
        e=ep3[eo==q]; o=np.median(e,0)
        for _ in range(6): _,_,vt=np.linalg.svd(e-o); nrm=vt[2]*np.sign(vt[2][2]); d=(e-o)@nrm; k=np.abs(d)<max(.4,1.5*np.median(np.abs(d))); e=e[k]; o=e.mean(0)
        s=(X0r-o)@nrm; up=np.array([0,1.,0])-nrm*nrm[1]; up/=np.linalg.norm(up); sd=np.cross(up,nrm); r_=np.median(np.linalg.norm(e-o,axis=1)); mine=(own==q)&(np.linalg.norm(X0r-o-s[:,None]*nrm,axis=1)<r_*1.6)&(y0<30)
        c_=np.where(mine&(s>0))[0]; claw[claw==q]=-1; claw[c_]=q; h=s[c_].max(); ti=int(np.argmax(s[c_])); cl_=o+(X0r[c_[ti]]-o)*(s[c_]/h)[:,None]; par[q]=(c_,s[c_]/h,np.arctan2(((X0r[c_]-cl_)*sd).sum(1),((X0r[c_]-cl_)*up).sum(1)),ti)     # angle around the claw's own bent middle line
        cu=np.where(mine&(s<=0)&(s>-CUFF))[0]; cuff[q]=(cu,-s[cu],np.arctan2((X0r[cu]-o)@sd,(X0r[cu]-o)@up)); print('  claw',q,'edge flat to',np.abs((e-o)@nrm).max().round(2),'radius',r_.round(1),'height',h.round(1),'verts',len(c_),'cuff',len(cu))
    ring=np.zeros(n,bool); pf=(claw[T]>=0).all(1)
    # the shin's puckers above the ankle, evened out without shrinking (Taubin)
    wy=(ss(y0,34,39)*(1-ss(y0,49,57)))[:,None]; X1={}
    for st in 'ri':
        P=X0[st][reg].copy()
        for _ in range(200): P=P+.6*wy*(L@P-P); P=P-.612*wy*(L@P-P)
        X1[st]=P
    out={}; Pr=None
    for st,g in(('r',0.),('i',1.)):
        FT=Foot(g); P0=X1['r'] if st=='r' else Pr; goal=X1[st]; skin=FT.skin; cf=[(lambda p,q=q:FT.flat(FT.claw(p,q),p,1.5)) for q in range(3)]
        fixed=np.zeros(n,bool); D=np.zeros((n,3))
        for q in range(3):
            s,u,th,tipi=par[q]; C=np.array([c for c,_ in FT.claws[q]]); r=np.array([r for _,r in FT.claws[q]]); t=np.linspace(0,1,len(C)); tc=np.gradient(C,axis=0); I=lambda w,Y:np.stack([np.interp(w,t,Y[:,k]) for k in range(3)],1)
            def place(w,th):
                na=I(w,tc); na/=np.linalg.norm(na,axis=1)[:,None]; U=np.array([0,1.,0])-na*na[:,1:2]; U/=np.linalg.norm(U,axis=1)[:,None]; S=np.cross(U,na); return I(w,C)+(U*np.cos(th)[:,None]+S*np.sin(th)[:,None])*np.interp(w,t,r)[:,None],na
            # where the claw leaves the toe, for every direction around it
            uu=np.linspace(0,.8,81); w0=np.array([uu[np.argmax(skin(place(uu,np.full(81,x))[0])>0)] for x in th]); w=w0+(1-w0)*u**.9; Q,na=place(np.clip(w,0,1),th); Q[tipi]=C[-1]+na[tipi]*r[-1]; kq=np.ones(len(s),bool); kq[tipi]=False; Q[kq]=proj(cf[q],Q[kq],1.,3)
            D[s]=Q-P0[s]; fixed[s]=True
            # the cuff around it (black band, orange line): rings on the toe's round end, at the distance they had
            cu,go,tc_=cuff[q]; te=FT.toes[q]; o_=np.array(te['b'],float); rt=te['rb']; wc=np.array([uu[np.argmax(skin(place(uu,np.full(81,x))[0])>0)] for x in tc_]); ep,na=place(wc,tc_); e_=ep-o_; e_/=np.linalg.norm(e_,axis=1)[:,None]
            ca=(C[0]+(C[-1]-C[0])*.25)-o_; ca/=np.linalg.norm(ca); tn=e_*(e_@ca)[:,None]-ca; tn/=np.linalg.norm(tn,axis=1)[:,None]      # away from the claw, along the toe's end
            phi=go*(rt/11.2)/rt; Q=o_+rt*(e_*np.cos(phi)[:,None]+tn*np.sin(phi)[:,None]); Q=proj(skin,Q,1.,4); D[cu]=Q-P0[cu]; fixed[cu]=True
        # everything else follows smoothly, up to the shin
        top=y0>44; D[top]=(goal-P0)[top]; fixed|=top; fr=~fixed; Lp=diags(np.ones(n))-L
        for k in range(3): D[fr,k]=spsolve(Lp[fr][:,fr].tocsc(),-(Lp[fr][:,fixed]@D[fixed,k]))
        P=P0+D; D0=(Lw@P0-P0)                                   # each point's own spacing to its neighbours, kept while it settles
        b=1-ss(y0,31,43); body=(claw<0); mv=body.copy(); [mv.__setitem__(cuff[q][0],False) for q in range(3)]
        hop=(~mv).astype(float)
        for _ in range(5): hop=np.maximum(hop,(a.multiply(hop[None,:])).max(1).toarray().ravel()*.72)
        keep=1-.6*ss(hop,.3,.6)                                 # near the claws the spacing comes from the neighbours alone, so nothing can fold
        for it in range(400):
            d=(Lw@P-P)-D0*keep[:,None]; gs=grad(skin,P); gs/=np.linalg.norm(gs,axis=1)[:,None]+1e-9; tan=d-gs*((d*gs).sum(1)*b)[:,None]
            P=np.where((mv&(y0<=46))[:,None],P+.45*tan,P); P=proj(skin,P,np.where(body,b,0),1)
        # iron out what still folds: let the points around it even out along the surface
        def flips(P):
            t=P[T]; nr=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0]); nr/=np.linalg.norm(nr,axis=1)[:,None]+1e-9; md=t.mean(1); gg=grad(skin,md); gg/=np.linalg.norm(gg,axis=1)[:,None]+1e-9; al=(claw[T]>=0).all(1)
            for q in range(3): k=al&(claw[T[:,0]]==q); gc=grad(cf[q],md[k]); gg[k]=gc/(np.linalg.norm(gc,axis=1)[:,None]+1e-9)
            return ((nr*gg).sum(1)*sx<.15)&(y0[T].max(1)<34)
        for it in range(300):
            k=flips(P); 
            if not k.any(): break
            m_=np.zeros(n); m_[np.unique(T[k])]=1; m_=np.maximum(m_,np.asarray((a@m_>0))*1.); tipv=[par[q][0][par[q][3]] for q in range(3)]; m_[tipv]=0
            for q in range(-1,3):
                j=np.where((m_>0)&(claw==q)&(y0<34))[0]
                if len(j)==0: continue
                P[j]+=.5*((L if it%2 else Lw)@P-P)[j]; P[j]=proj(skin if q<0 else cf[q],P[j],1.,2)
        print('   ironed in',it,'rounds, left',int(flips(P).sum()))
        if st=='r': Pr=P.copy()
        t=P[T]; nrm=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0]); ar=np.linalg.norm(nrm,axis=1)/2; mid=t.mean(1); low=y0[T].max(1)<30
        gg=np.where(pf[:,None],np.where((claw[T].max(1)==0)[:,None],grad(cf[0],mid),np.where((claw[T].max(1)==1)[:,None],grad(cf[1],mid),grad(cf[2],mid))),grad(skin,mid)); o=(nrm*gg).sum(1)*sx
        fl=np.where(low&(o<0))[0]; print('   flips at',mid[fl].round(0)[:6].tolist()); print(st,'flipped',int((o[low]<0).sum()),'of',int(low.sum()),'smallest area',ar[low].min().round(3),'off surface',np.abs(FT.skin(P[(y0<28)&body])).max().round(2),'moved',np.linalg.norm(P-P0,axis=1).max().round(1),'floor',P[:,1].min().round(2))
        out[st]=P*M
    return reg,out,claw,ring
if __name__=='__main__':
    nv,ni=v.copy(),vi.copy(); info={}
    for side in 'LR': reg,o,cl,ri=fit(side); nv[reg]=o['r']; ni[reg]=o['i']; info[side]=reg
    np.savez('feet_new.npz',**{**{k:Z[k] for k in Z.files},'v':nv,'vi':ni}); np.savez('feet_reg.npz',**info)
