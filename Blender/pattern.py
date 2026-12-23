"""The panel pattern: where the vinyl sheets are welded together. Curves on the skin (model pose, cm) -> pattern.npz: points every 4 mm with direction, normal, running length,
strength (how deep the weld sits), pucker (how much the vinyl gathers along it) and the seam's number."""
import sys; sys.path.insert(0,'/home/claude/bl'); from pat0 import *
from scipy import sparse as sp
nk=key.max()+1; P=np.zeros((nk,3)); P[key]=V; WK=np.zeros((nk,W.shape[1])); WK[key]=W; K=key[F]; K0=K; ok=(K[:,0]!=K[:,1])&(K[:,1]!=K[:,2])&(K[:,2]!=K[:,0])
fn=np.cross(P[K[:,1]]-P[K[:,0]],P[K[:,2]]-P[K[:,0]]); N=np.zeros((nk,3)); [np.add.at(N,K[:,i],fn) for i in range(3)]; N/=np.maximum(np.linalg.norm(N,axis=1),1e-9)[:,None]
E=np.unique(np.sort(np.vstack([K[:,[0,1]],K[:,[1,2]],K[:,[2,0]]]),1),axis=0); A=sp.coo_matrix((np.ones(2*len(E)),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),(nk,nk)).tocsr(); A=sp.diags(1/np.maximum(np.asarray(A.sum(1)).ravel(),1))@A
def smooth(f,n): 
    f=f.astype(float)
    for _ in range(n): f=.5*f+.5*(A@f)
    return f
nc,comp=connected_components(sp.coo_matrix((np.ones(len(E)),(E[:,0],E[:,1])),(nk,nk))); main=comp==np.bincount(comp).argmax()
def under(b): return [b]+[x for k in BP if PAR.get(k)==b for x in under(k)]
sh=lambda b:WK[:,[BN.index(x) for x in under(b) if x in BN]].sum(1); only=lambda *bs:WK[:,[i for i,x in enumerate(BN) if any(x==b or x.startswith(b+'.0') for b in bs)]].sum(1)
def contour(phi,region):
    """ordered curves where phi = 0, inside the region (per point)"""
    phi=np.where(np.abs(phi)<1e-7,1e-7,phi); T=K[ok&region[K0].all(1)]; seg={}
    s=phi[T]>0; cr=s.any(1)&~s.all(1)
    for t in T[cr]:
        e=[]
        for a,b in((t[0],t[1]),(t[1],t[2]),(t[2],t[0])):
            if (phi[a]>0)!=(phi[b]>0): e.append((min(a,b),max(a,b)))
        seg.setdefault(e[0],[]).append(e[1]); seg.setdefault(e[1],[]).append(e[0])
    out=[]; seen=set()
    for start in sorted(seg,key=lambda k:len(seg[k])):
        if start in seen: continue
        L=[start]; seen.add(start)
        while True:
            nx=[q for q in seg[L[-1]] if q not in seen]
            if not nx: break
            L.append(nx[0]); seen.add(nx[0])
        closed=len(L)>4 and L[0] in seg[L[-1]]; a=np.array(L); t=phi[a[:,0]]/(phi[a[:,0]]-phi[a[:,1]]); out.append((P[a[:,0]]+(P[a[:,1]]-P[a[:,0]])*t[:,None],N[a[:,0]]+(N[a[:,1]]-N[a[:,0]])*t[:,None],closed))
    return out
def colour_contour(names,faces,n=8):
    """curves where the printed colour changes from these colours to others (fine grid inside every face)"""
    B=[(i,j,n-i-j) for i in range(n+1) for j in range(n+1-i)]; ix={b:q for q,b in enumerate(B)}; b=np.array(B)/n; bi=b*.94+.02; fs=np.where(faces)[0]; w=np.einsum('sk,fkd->fsd',b,V[F[fs]]); nn=np.einsum('sk,fkd->fsd',b,N[K0[fs]]); on=np.isin(label(sample(base,np.einsum('sk,fkd->fsd',bi,UV[fs]))),[CK.index(q) for q in names])
    u,inv=np.unique(np.round(w.reshape(-1,3),3),axis=0,return_inverse=True); inv=inv.ravel(); f=np.bincount(inv,on.ravel())/np.bincount(inv); no=np.zeros((len(u),3)); no[inv]=nn.reshape(-1,3)
    T=[(ix[i,j,n-i-j],ix[i+1,j,n-i-j-1],ix[i,j+1,n-i-j-1]) for i in range(n) for j in range(n-i)]+[(ix[i+1,j,n-i-j-1],ix[i+1,j+1,n-i-j-2],ix[i,j+1,n-i-j-1]) for i in range(n) for j in range(n-i-1)]
    t=inv.reshape(len(fs),-1)[:,np.array(T)].reshape(-1,3); e=np.unique(np.sort(np.r_[t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]],1),axis=0); e=e[e[:,0]!=e[:,1]]; M=sp.coo_matrix((np.ones(2*len(e)),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),(len(u),len(u))).tocsr(); M=sp.diags(1/np.maximum(np.asarray(M.sum(1)).ravel(),1))@M
    for _ in range(14): f=.5*f+.5*(M@f)          # rounds the pixel steps and swallows specks
    return u,t,no,f-.5
def contour_on(u,t,no,phi):
    global P,N,K,K0,ok
    keep=P,N,K,K0,ok; P,N,K,K0,ok=u,no,t,t,(t[:,0]!=t[:,1])&(t[:,1]!=t[:,2])&(t[:,2]!=t[:,0]); r=contour(phi,np.ones(len(u),bool)); P,N,K,K0,ok=keep; return r
SE=[]
def add(name,curves,strength=1.,pucker=1.,least=12.,sm=6,fade=0.):
    for p,n,c in curves:
        if len(p)<4: continue
        if c: p,n=np.vstack([p,p[:1]]),np.vstack([n,n[:1]])
        s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]
        if s[-1]<least: continue
        m=max(int(s[-1]/.4),8); u=np.linspace(0,s[-1],m); q=np.stack([np.interp(u,s,p[:,i]) for i in range(3)],1); nn=np.stack([np.interp(u,s,n[:,i]) for i in range(3)],1)
        for _ in range(sm*4): r=q.copy(); r[1:-1]=.25*q[:-2]+.5*q[1:-1]+.25*q[2:]; q=r if not c else np.r_[(r[-2:-1]+2*r[:1]+r[1:2])/4,r[1:-1],(r[-2:-1]+2*r[:1]+r[1:2])/4]
        nn/=np.linalg.norm(nn,axis=1)[:,None]; t=np.gradient(q,axis=0); t/=np.maximum(np.linalg.norm(t,axis=1),1e-9)[:,None]; f=np.ones(m)
        if not c and fade: e=np.minimum(u,s[-1]-u)/fade; f=np.clip(e,0,1); f=f*f*(3-2*f)
        SE.append(dict(name=name,p=q,t=t,n=nn,s=u,k=strength*f,g=pucker*f,closed=c))
def centre(coord,along,region,step=3.):
    """middle of the limb's cross-section, along it"""
    lo,hi=along[region].min(),along[region].max(); g=np.arange(lo,hi+step,step); c=np.full(len(g),np.nan)
    for i,x in enumerate(g):
        m=region&(np.abs(along-x)<step*1.2)
        if m.sum()>5: q=coord[m]; c[i]=.5*(q.min()+q.max())
    k=np.isfinite(c); c=np.interp(g,g[k],c[k]); 
    for _ in range(4): c=np.convolve(np.pad(c,1,'edge'),[.25,.5,.25],'valid')
    return np.interp(along,g,c)
x,y,z=P.T; tail=sum(WK[:,BN.index(f'spine.{i:03d}')] for i in range(6,17)); headw=only('spine.017')+only('spine.005')
arms={'L':'','R':'.001'}; armw={k:sh('upper_arm.L'+a) for k,a in arms.items()}; legw={k:sh('thigh.'+k) for k in 'LR'}; handw={k:sh('hand.L'+a) for k,a in arms.items()}
torso=main&(tail<.5)&(headw<.5)&(armw['L']<.5)&(armw['R']<.5)&(legw['L']<.5)&(legw['R']<.5)
if __name__=='__main__':
    # ---- tail: two halves, left and right seam, and a ring weld between the bands
    tl=main&(tail>.5); cy=centre(y,z,tl&(np.abs(x)>6)); cy=np.where(z>-440,.5*(cy+centre(np.where(np.abs(x)>.6*np.abs(x).max(),y,cy),z,tl&(np.abs(x)>6))),cy)
    low=np.array([y[tl&(np.abs(z-q)<5)].min() if (tl&(np.abs(z-q)<5)).any() else 100 for q in np.arange(-476,0,4)]); hw=np.array([np.abs(x[tl&(np.abs(z-q)<5)]).max() if (tl&(np.abs(z-q)<5)).any() else 8 for q in np.arange(-476,0,4)]); cyt=np.interp(z,np.arange(-476,0,4),low+hw)          # round section: its middle is one half-width above its lowest point
    for s in(1,-1): add('tail side',contour(y-cyt,tl&(x*s>2)),1.,1.,30,fade=0)
    for q in(-431,-388,-342,-294,-242,-190,-138,-87): add('tail ring',contour(z-q,tl),.9,1.15,30)
    # ---- where head, arms, legs and tail are welded on
    add('tail base',contour(smooth(tail,8)-.5,main),1.,1.2,30)
    for k in 'LR':
        sg=1 if k=='L' else -1; add('shoulder '+k,contour(smooth(armw[k],22)-.5,main),1.,1.2,30,sm=14); add('hip '+k,contour(smooth(legw[k],14)-.5,main),1.,1.1,30,sm=10); add('wrist '+k,contour(smooth(handw[k],8)-.5,main),.9,1.,20,sm=10)
        # arms: front and back sheet, seams along the top and the bottom
        al=main&(armw[k]>.5)&(handw[k]<.5); add('arm '+k,contour(z-centre(z,x*sg,al),al),1.,1.,20)
        # legs: an inner and an outer sheet, one seam round the whole profile: thigh, kneecap, shin, middle toe, sole, hock, back of the thigh
        ll=main&(legw[k]>.5); add('leg '+k,contour(x-sg*37.6,ll),1.,1.,30)
        # torso: side seams
        add('side '+k,contour(z-(-7.),torso&(x*sg>12)&(y<205)),1.,1.1,12)
        # hands: like a glove, one seam round the edge of the palm and every finger
        hb=[b for b in under('hand.L'+arms[k]) if b in BN]; H=main&(handw[k]>.5); c=np.zeros((nk,3)); ws=np.zeros(nk)
        for b in hb:
            ch=[q for q in BP if PAR.get(q)==b]; a=BP[b]; e=BP[ch[0]] if ch else a+(a-BP[PAR[b]])*.9; d=e-a; t=np.clip(((P-a)@d)/max(d@d,1e-9),0,1); w=WK[:,BN.index(b)]; c+=w[:,None]*(a+t[:,None]*d); ws+=w
        add('hand '+k,contour(smooth(np.where(H,y-c[:,1]/np.maximum(ws,1e-6),0),1),H),.75,.8,14)
    add('neck',contour(smooth(headw,8)-.5,main),.8,.8,30)
    # ---- the middle: horn, chin, throat and between the pecs; spines of tail and back
    front=main&(tail<.5)&(N[:,2]>.05)&(z>0); add('front middle',contour(x+.9,front&(y>168)&(headw+(y<222)>.5)),.55,.45,8,fade=3)
    add('spines',contour(x+.9,main&(N[:,1]>-.75)&((tail>.3)|(z<-12))&(y>100)),.6,.35,20)
    for q in range(nc):
        m=comp==q
        if main[m].any() or m.sum()<20: continue
        c=P[m].mean(0); u,s_,vt=np.linalg.svd(P[m]-c,full_matrices=False); add('mane',contour((P-c)@vt[2],m),.5,.3,8)
    # ---- no weld, but the vinyl gathers where he bends: elbows, knees, ankles, waist
    for k in 'LR':
        add('fold',contour(smooth(sh('forearm.L'+arms[k]),10)-.5,main),0,.55,30,sm=14); add('fold',contour(smooth(sh('shin.'+k),10)-.62,main&(legw[k]>.5)),0,.5,30,sm=14); add('fold',contour(smooth(sum(WK[:,BN.index(b+'.'+k)] for b in('foot','toe','heel.02') if b+'.'+k in BN),8)-.5,main&(legw[k]>.5)),0,.6,30,sm=14)
    add('fold',contour(y-149,torso),0,.55,30,sm=10)
    # ---- the pale belly and chest panel, and every claw, are pieces of their own
    fr=lambda m:m[K0].all(1)
    add('belly panel',contour_on(*colour_contour(('cream','white','orange'),fr(main&(headw<.3)&(legw['L']<.5)&(legw['R']<.5)&(armw['L']<.7)&(armw['R']<.7)&(N[:,2]>-.35)&(z>-22)&(y>100)))),.9,1.,30,sm=10)
    for k in 'LR':
        add('claws',contour_on(*colour_contour(('cream','white'),fr(main&(handw[k]>.6)))),.6,.5,5,sm=2); add('claws',contour_on(*colour_contour(('cream','white'),fr(main&(legw[k]>.6)&(y<45)))),.7,.6,10,sm=3)
    # seams stop at the claws, and run softly over the face print
    ends=[q for q in SE if q['name']=='claws']; Q_=np.vstack([q['p'] for q in ends]); from scipy.spatial import cKDTree; r_=np.array([(i,j,6-i-j) for i in range(7) for j in range(7-i)])/6*.9+.0333; lab=label(sample(base,np.einsum('sk,fkd->fsd',r_,UV))); PT=np.einsum('sk,fkd->fsd',r_,V[F]).reshape(-1,3); lab=lab.reshape(-1); tr=cKDTree(PT)
    for q in SE:
        if q['name'][:4] in('leg ','hand'):
            l=lab[tr.query(q['p'],k=5)[1]]; a=np.isin(l,[2,4]).mean(1)>.5; g_=cKDTree(q['p'][a]).query(q['p'])[0] if a.any() else np.full(len(a),99.); k_=np.clip((g_-.4)/1.6,0,1); q['k']=q['k']*k_; q['g']=q['g']*k_
        if q['name']=='front middle': l=lab[tr.query(q['p'],k=5)[1]]; a=(np.isin(l,[4,2,3]).mean(1)>.4)&(q['p'][:,1]>212); g_=cKDTree(q['p'][a]).query(q['p'])[0] if a.any() else np.full(len(a),99.); k_=np.clip((g_-.5)/3,0,1); q['k']=q['k']*k_; q['g']=q['g']*k_
    np.savez('pattern.npz',**{k:np.concatenate([q[k] for q in SE]) for k in('p','t','n','s','k','g')},i=np.concatenate([np.full(len(q['p']),j) for j,q in enumerate(SE)]),names=np.array([q['name'] for q in SE]),closed=np.array([q['closed'] for q in SE]))
    from collections import Counter; L=Counter(); C_=Counter()
    for q in SE: L[q['name']]+=q['s'][-1]; C_[q['name']]+=1
    print({k:(C_[k],round(v)) for k,v in L.items()})
