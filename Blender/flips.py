import numpy as np
D=dict(np.load('welded.npz')); V=D['V'];T=D['T'].copy();mi=D['mi'];U=D['U'].copy();oid=D['oid']
def ang(a,b,c):
    u=a-c;v=b-c; return np.arccos(np.clip(u@v/(np.linalg.norm(u)*np.linalg.norm(v)+1e-12),-1,1))
new=oid<0; near=np.zeros(len(V),bool); near[np.unique(T[new[T].any(1)])]=True; near[np.unique(T[mi==1])]=True
total=0
for sweep in range(8):
    em={}
    for f in np.where(near[T].sum(1)>=2)[0]:
        for k in range(3): em.setdefault((min(T[f,k],T[f,(k+1)%3]),max(T[f,k],T[f,(k+1)%3])),[]).append((f,k))
    edgeset=set(em); dirty=set(); cnt=0
    for (a,b),fs in em.items():
        if len(fs)!=2: continue
        (f,k),(g,l)=fs
        if f in dirty or g in dirty or mi[f]!=mi[g]: continue
        a,b,c=T[f,k],T[f,(k+1)%3],T[f,(k+2)%3]; d=T[g,(l+2)%3]
        if T[g,l]!=b: continue
        if not(new[[a,b,c,d]].any()) and mi[f]==0: continue
        if mi[f]==0 and (np.abs(U[f,k]-U[g,(l+1)%3]).max()>1e-4 or np.abs(U[f,(k+1)%3]-U[g,l]).max()>1e-4): continue
        if ang(V[a],V[b],V[c])+ang(V[a],V[b],V[d])<=np.pi+.05: continue
        if (min(c,d),max(c,d)) in edgeset: continue
        n1=np.cross(V[b]-V[a],V[c]-V[a]);n2=np.cross(V[a]-V[b],V[d]-V[b]); m1=np.cross(V[d]-V[c],V[b]-V[c])*-1; 
        # new tris: (c,a,d) and (d,b,c)
        m1=np.cross(V[a]-V[c],V[d]-V[c]); m2=np.cross(V[b]-V[d],V[c]-V[d]); s=n1+n2
        if m1@s<=0 or m2@s<=0: continue
        if (m1@m2)/(np.linalg.norm(m1)*np.linalg.norm(m2)+1e-12)<.75: continue
        ua,ub,uc,ud=U[f,k].copy(),U[f,(k+1)%3].copy(),U[f,(k+2)%3].copy(),U[g,(l+2)%3].copy()
        T[f]=[c,a,d];U[f]=[uc,ua,ud];T[g]=[d,b,c];U[g]=[ud,ub,uc]; dirty|={f,g}; edgeset.add((min(c,d),max(c,d))); cnt+=1
    total+=cnt
    if cnt==0: break
e=np.sort(np.vstack([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]),1); _,c=np.unique(e,axis=0,return_counts=True); print('flips',total,'edge counts',np.bincount(c))
D['T']=T;D['U']=U; np.savez('flipped.npz',**D)
