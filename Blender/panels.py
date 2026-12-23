"""which vinyl sheet every face belongs to (the texture is cut along the same lines as the vinyl) -> /tmp/panels.npz"""
import sys; sys.path.insert(0,'/home/claude/tools'); from pattern import *
import fbxparse
pvi=[g for g in fbxparse.parse('/home/claude/work/final/Basaultus_Pooltoy_v3.fbx')[0].find('Objects').children if g.name=='Geometry' and g.props[2]=='Mesh'][0].find('PolygonVertexIndex').props[0]; en=np.where(pvi<0)[0]; pid=np.repeat(np.arange(len(en)),np.diff(np.r_[-1,en])-2)
def poly(f): return (np.bincount(pid,f)/np.bincount(pid))[pid]          # one value per whole face
at=lambda f:poly(f[K0].mean(1))
r_=np.array([(i,j,6-i-j) for i in range(7) for j in range(7-i)])/6*.86+.0467; lab=label(sample(base,np.einsum('sk,fkd->fsd',r_,UV))); share=lambda *n:poly(np.isin(lab,[CK.index(q) for q in n]).mean(1))
L=np.zeros(len(F),int); nm={}
def put(m,name): nm.setdefault(name,len(nm)+1); L[m]=nm[name]
mn=at(main.astype(float))>.5; T_=at(smooth(tail,8)); H_=at(smooth(headw,8)); X_,Y_,Z_=at(x),at(y),at(z); Nx,Ny,Nz=(at(smooth(N[:,i],2)) for i in range(3)); lr=np.where(X_>-.9,'L','R')
for s in 'LR': put(mn&(lr==s)&(Z_>=-7),'chest '+s); put(mn&(lr==s)&(Z_<-7),'back '+s)
cream=share('cream','white','orange')>.5
for s in 'LR': put(mn&(lr==s)&(Z_>-15)&cream&(Nz>-.4)&(Y_>150),'pec '+s); 
put(mn&cream&(Z_>-15)&(Nz>-.3)&(Y_<=165)&(np.abs(X_)<45),'belly')
for s in 'LR': put(mn&(H_>.5)&(lr==s),'head '+s)
cyt_=None
tl=main&(tail>.5); g_=np.arange(-476,0,4); low=np.array([y[tl&(np.abs(z-q)<5)].min() if (tl&(np.abs(z-q)<5)).any() else 100 for q in g_]); hw=np.array([np.abs(x[tl&(np.abs(z-q)<5)]).max() if (tl&(np.abs(z-q)<5)).any() else 8 for q in g_]); up=Y_>np.interp(Z_,g_,low+hw)
put(mn&(T_>.5)&up,'tail top'); put(mn&(T_>.5)&~up,'tail under')
for k in 'LR':
    sg=1 if k=='L' else -1; aw,hd,lg=at(smooth(armw[k],22)),at(smooth(handw[k],8)),at(smooth(legw[k],14)); al=main&(armw[k]>.5)&(handw[k]<.5); fr=at(z-centre(z,x*sg,al))>0
    put(mn&(aw>.5)&fr,'arm front '+k); put(mn&(aw>.5)&~fr,'arm back '+k)
    put(mn&(lg>.5)&(X_*sg>37.6),'leg outside '+k); put(mn&(lg>.5)&(X_*sg<=37.6),'leg inside '+k)
    c=np.zeros((nk,3)); ws=np.zeros(nk)
    for b in [b for b in under('hand.L'+arms[k]) if b in BN]:
        ch=[q for q in BP if PAR.get(q)==b]; a=BP[b]; e=BP[ch[0]] if ch else a+(a-BP[PAR[b]])*.9; d=e-a; t=np.clip(((P-a)@d)/max(d@d,1e-9),0,1); w=WK[:,BN.index(b)]; c+=w[:,None]*(a+t[:,None]*d); ws+=w
    tp=at(y-c[:,1]/np.maximum(ws,1e-6))>0; put(mn&(hd>.5)&tp,'hand top '+k); put(mn&(hd>.5)&~tp,'hand palm '+k)
    ft=at(smooth(sum(WK[:,BN.index(b+'.'+k)] for b in('foot','toe','heel.02') if b+'.'+k in BN),6)); 
    for s,m in(('outside',X_*sg>37.6),('inside',X_*sg<=37.6)): put(mn&(lg>.5)&(ft>.55)&m,f'foot {s} {k}')
    put(mn&(lg>.5)&(ft>.55)&(Ny<-.45),'sole '+k)
    if True: cl=share('cream','white')>.5; put(mn&(lg>.5)&(ft>.5)&cl&(Y_<40),'claw '+k); 
# spines of tail and back: each its own two-sided piece
sp_=mn&(share('black')>.5)&((T_>.3)|(Z_<-20))&(Y_>105)&(np.abs(X_)<26); e_=np.r_[K0[:,[0,1]],K0[:,[1,2]],K0[:,[2,0]]]
for s in 'LR': put(sp_&(lr==s),'spine '+s)
for q in range(nc):
    m=comp==q
    if main[m].any(): continue
    c=P[m].mean(0); vt=np.linalg.svd(P[m]-c,full_matrices=False)[2]; f=m[K0].all(1); side=poly(((P-c)@vt[2])[K0].mean(1))>0; put(f&side,f'mane {q} a'); put(f&~side,f'mane {q} b')
# lone flecks join the sheet around them
ed={}
for i,t in enumerate(K0):
    for a,b in((t[0],t[1]),(t[1],t[2]),(t[2],t[0])): ed.setdefault((min(a,b),max(a,b)),[]).append(i)
pr=np.array([(v_[0],v_[1]) for v_ in ed.values() if len(v_)==2]); area=np.linalg.norm(np.cross(P[K0[:,1]]-P[K0[:,0]],P[K0[:,2]]-P[K0[:,0]]),axis=1)/2
for it in range(8):
    same=L[pr[:,0]]==L[pr[:,1]]; _,c=connected_components(sp.coo_matrix((np.ones(same.sum()),(pr[same,0],pr[same,1])),(len(F),len(F)))); ar=np.bincount(c,area); inv={v_:k_ for k_,v_ in nm.items()}; small=np.where(ar<(60))[0]; small=[s for s in small if not inv[L[np.where(c==s)[0][0]]].startswith(('mane','claw'))]
    if not len(small): break
    d=pr[~same]; ch=0
    for s in small:
        f=c==s; nb=np.r_[d[f[d[:,0]]&~f[d[:,1]],1],d[f[d[:,1]]&~f[d[:,0]],0]]
        if len(nb): L[f]=np.bincount(L[nb]).argmax(); ch+=1
    if not ch: break
L=np.array([0]) if False else L; b=np.zeros(len(en),int); b[pid]=L; L=b[pid]
np.savez('/tmp/panels.npz',L=L,K=K0,names=np.array(sorted(nm,key=nm.get)),pid=pid,area=area,P=P,comp=c)
print(len(np.unique(L)),'sheets,',c.max()+1,'pieces'); 
