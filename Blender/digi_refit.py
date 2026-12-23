"""Moves everything measured on the legs onto the digitigrade ones: knee clamp cuts, thigh handles, thigh and calf jiggle, touch-squish capsules.
Also measures the hobble cuffs (BasaultusLegData.cs)."""
import re, sys, numpy as np
sys.path.insert(0, '.'); import digi
O=np.load('/home/claude/work/final/body_full.npz',allow_pickle=True); N=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); v0=O['v'].astype(float); v,vi,F,W=N['v'],N['vi'],N['F'],N['W']; BN=[str(b) for b in N['BN']]
ED='/home/claude/basaltruspooltoy/Assets/Basaultus/Editor/'; num=r'(-?[\d.]+)f'; V3=r'new Vector3\('+num+', '+num+', '+num+r'\)'
v3=lambda p,k=2:f"new Vector3({p[0]:.{k}f}f, {p[1]:.{k}f}f, {p[2]:.{k}f}f)"
def slice_(verts,c0,n,mem,NA=48):
    d=(verts-c0)@n; T=F[mem[F].all(1)]; pts=[]
    for i,j in((0,1),(1,2),(2,0)):
        di,dj=d[T[:,i]],d[T[:,j]]; k=(di<0)!=(dj<0); t=di[k]/(di[k]-dj[k]); pts.append(verts[T[k,i]]+(verts[T[k,j]]-verts[T[k,i]])*t[:,None])
    pts=np.vstack(pts); return pts
def outline(pts,n,near=None,NA=48):
    if near is not None: pts=pts[np.linalg.norm(pts-near,axis=1)<48]
    c=.5*(pts.min(0)+pts.max(0)); q0=pts-c; c=c-n*(q0@n).mean()*0
    a=np.cross(n,[0,0,1.] if abs(n[2])<.9 else [0,1.,0]); a/=np.linalg.norm(a); b=np.cross(n,a)
    for _ in range(3): q=pts-c; x,y=q@a,q@b; c=c+a*(x.max()+x.min())/2+b*(y.max()+y.min())/2
    q=pts-c; c=c+n*(q@n).mean(); q=pts-c; q-=np.outer(q@n,n); r=np.linalg.norm(q,axis=1); th=np.arctan2(q@b,q@a); bins=((th+np.pi)/(2*np.pi)*NA).astype(int)%NA; prof=np.array([r[bins==k].max() if (bins==k).any() else np.nan for k in range(NA)]); g=~np.isnan(prof); ix=np.arange(NA); prof=np.interp(ix,np.r_[ix[g]-NA,ix[g],ix[g]+NA],np.tile(prof[g],3)); prof=np.array([prof[[(k-1)%NA,k,(k+1)%NA]].mean() for k in range(NA)]); return c,prof,float(np.percentile(r,95))
fa=lambda p:'new float[] { '+', '.join(f'{x:.2f}f' for x in p)+' }'
# ---- knee clamps
f=ED+'BasaultusPortalData.cs'; t=open(f).read()
for nm in('LegL','LegR'):
    s=nm[-1]; old=re.search(r'            new LimbPortal \{ name = "'+nm+r'".*?\} \},',t,re.S).group(0); m=re.search(r'centre = '+V3+', normal = '+V3,old); c0=np.array([float(x) for x in m.groups()[:3]]); n0=np.array([float(x) for x in m.groups()[3:]]); n0/=np.linalg.norm(n0)
    c1=np.array([(1 if s=='L' else -1)*35.,92.,6.]); n=np.array([0,-.993,.118]);       # just above the fold between thigh and calf, which now runs level
    mem=W[:,[BN.index(f'{b}.{s}') for b in('thigh','shin','foot','toe','heel.02')]].sum(1)>.5
    # the strap is 19 cm tall and rides on the thigh: it has to clear the skin over all of its height, where that skin sits when the avatar stands
    import stand; Tm=np.linalg.inv(stand.bones(True)['thigh.'+s]); onthigh=lambda X:(lambda y:y@Tm[:3,:3].T+Tm[:3,3])(stand.skin(X.astype(float),W.astype(float),BN,stand.bones(True)))
    tall=lambda X:np.vstack([(lambda p:p-np.outer((p-c1)@n,n))(slice_(X,c1+n*h,n,mem)) for h in(-9.7,-7,-4.5,-2,0)])
    c,prof,r=outline(tall(onthigh(v)),n); ci,profi,ri=outline(tall(onthigh(vi)),n)
    print(nm,'clamp',c0.round(1),'->',c.round(1),'normal',n.round(2),'radius %.1f outline %.1f-%.1f inflated %.1f-%.1f'%(r,prof.min(),prof.max(),profi.min(),profi.max()))
    t=t.replace(old,f'            new LimbPortal {{ name = "{nm}", bone = "thigh.{s}", centre = {v3(c)}, normal = {v3(n,4)}, radius = {r:.2f}f, centreInflated = {v3(ci)}, radiusInflated = {ri:.2f}f,\n                outline = {fa(prof)},\n                outlineInflated = {fa(profi)} }},')
open(f,'w').write(t)
def ray(o,d):
    p0,p1,p2=v[F[:,0]],v[F[:,1]],v[F[:,2]]; e1,e2=p1-p0,p2-p0; h=np.cross(d,e2); a=(e1*h).sum(1); ok=np.abs(a)>1e-9; g=np.where(ok,1/np.where(ok,a,1),0); q0=o-p0; u=g*(q0*h).sum(1); q=np.cross(q0,e1); w=g*(q@d); tt=g*(e2*q).sum(1); return tt[ok&(u>=0)&(w>=0)&(u+w<=1)&(tt>.5)].min()
# ---- jiggle: anchors and surface spots move with the vinyl
f=ED+'BasaultusJiggleData.cs'; t=open(f).read()
for nm in('QuadL','QuadR','CalfL','CalfR'):
    old=re.search(r'new JiggleMuscle \{ name = "'+nm+r'".*?\}',t).group(0); P=[np.array([float(x) for x in g]) for g in re.findall(V3,old)]; Q=[digi.bend(p)[0] for p in P]; new=old
    if nm[:4]=='Calf':                                      # the calf's round side is its front now; its back is in the fold
        sx=1 if nm[-1]=='L' else -1; o=np.array([sx*38.,70.,16.]); d=np.array([sx*.12,-.22,1.]); d/=np.linalg.norm(d); r=ray(o,d); Q=[o,o+d*r]
    for g,q in zip(re.finditer(V3,old),Q): new=new.replace(g.group(0),v3(q))
    t=t.replace(old,new); print(nm,[p.round(0).tolist() for p in P],'->',[q.round(0).tolist() for q in Q])
open(f,'w').write(t)
# ---- touch capsules, refitted to the skin they cover
dom=np.array(BN)[np.argmax(W,1)]; f=ED+'BasaultusSquishData.cs'; t=open(f).read()
G={'BasSqThigh':['thigh'],'BasSqLeg':['shin','foot','toe','heel.02'],'BasSqSLeg':['thigh','shin','foot','toe','heel.02']}
for nm,gs in G.items():
    for s in'LR':
        P=v[np.isin(dom,[f'{g}.{s}' for g in gs])]; c=P.mean(0); ax=np.linalg.svd(P-c,full_matrices=False)[2][0]; ax*=np.sign(ax[np.argmax(np.abs(ax))]); tt=(P-c)@ax; rad=np.linalg.norm((P-c)-np.outer(tt,ax),axis=1); r=np.percentile(rad,96); a,b=np.percentile(tt,1),np.percentile(tt,99); ctr=c+ax*.5*(a+b); half=max(.5*(b-a)-r,0); bd=np.linalg.norm(P-ctr,axis=1).max()
        old=re.search(r'new SquishRegion \{ name = "'+nm+s+r'".*?\}',t).group(0); new=re.sub('centre = '+V3,'centre = '+v3(ctr),old); new=re.sub('axis = '+V3,'axis = '+v3(ax),new); new=re.sub(r'radius = [\d.]+f',f'radius = {r:.2f}f',new); new=re.sub(r'half = [\d.]+f',f'half = {half:.2f}f',new); bo=float(re.search(r'bound = ([\d.]+)f',old).group(1)); new=re.sub(r'bound = [\d.]+f',f'bound = {bd:.2f}f',new); t=t.replace(old,new); print(nm+s,'radius',re.search(r'radius = ([\d.]+)',old).group(1),'->',round(r,1),'bound',bo,'->',round(bd,1))
open(f,'w').write(t)
# ---- thigh handles: same grids, re-measured
XS=np.arange(-20,20.01,2.5); ZS=np.arange(-5,5.01,2.5); cen=v[F].mean(1)
def cast(o,d,cand):
    p0,p1,p2=v[F[cand,0]],v[F[cand,1]],v[F[cand,2]]; e1,e2=p1-p0,p2-p0; h=np.cross(d,e2); a=(e1*h).sum(1); ok=np.abs(a)>1e-9; g=np.where(ok,1/np.where(ok,a,1),0); s=o-p0; u=g*(s*h).sum(1); q=np.cross(s,e1); w=g*(q@d); tt=g*(e2*q).sum(1); hit=ok&(u>=0)&(w>=0)&(u+w<=1)&(tt>1e-4)
    if not hit.any(): return None
    k=np.argmin(np.where(hit,tt,np.inf)); return tt[k],F[cand[k]],np.array([1-u[k]-w[k],u[k],w[k]])
f=ED+'BasaultusHandleData.cs'; t=open(f).read(); z2=lambda x:'0f' if f'{x:.2f}' in('0.00','-0.00') else f'{x:.2f}f'
for s in'LR':
    i=t.index(f'new HandleSurface("Thigh{s}"'); j=t.find('new HandleSurface(',i+20); old=t[i:j]; P=[np.array([float(x) for x in g]) for g in re.findall(V3,old)[:3]]; c,R=digi.rigid(P[0]); n=R@P[1]; al=R@P[2]
    # slide along the thigh to where the vinyl under both weld pads curves away least
    best=None
    for sh in np.arange(-14,6.1,2.):
        cc=c+al*sh; n2=n.copy(); al2=al.copy()
        for _ in range(3):                                   # tip the handle to match the skin under its two pads
            cd=np.where(np.linalg.norm(cen-cc,axis=1)<60)[0]; hs=[]
            for x in(-17,-13,-9,0,9,13,17):
                r=cast(cc+al2*x+n2*25,-n2,cd); hs.append(np.nan if r is None else 25-r[0])
            hs=np.array(hs)
            if np.isnan(hs).any(): break
            sl=(hs[4:].mean()-hs[:3].mean())/26; al2=al2+n2*sl; al2/=np.linalg.norm(al2); n2=n2-al2*(n2@al2); n2/=np.linalg.norm(n2); cc=cc+n2*hs[3]
        if np.isnan(hs).any(): continue
        score=np.ptp(hs)+.05*abs(sh)
        if best is None or score<best[0]: best=(score,cc,n2,al2,sh,np.ptp(hs))
    _,c,n,al,sh,pt=best; print('  slid %.0f cm along, surface varies %.1f cm under it'%(sh,pt))
    cand=np.where(np.linalg.norm(cen-c,axis=1)<60)[0]; r=cast(c+n*30,-n,cand); c=c+n*(30-r[0]); al-=n*(al@n); al/=np.linalg.norm(al); z=np.cross(al,n); z0=np.cross(P[2],P[1]); H=np.zeros((17,5)); D=np.zeros((17,5,3)); S=np.zeros((17,5,2)); bi=[BN.index(f'{b}.{s}') for b in('thigh','shin')]
    for a,x in enumerate(XS):
        for b,zz in enumerate(ZS):
            r=cast(c+al*x+z*zz+n*25,-n,cand)
            if r is None: H[a,b]=np.nan; continue
            H[a,b]=25-r[0]; dm=((vi-v)[r[1]]*r[2][:,None]).sum(0); D[a,b]=[dm@al,dm@n,dm@z]; sw=(W[r[1]][:,bi]*r[2][:,None]).sum(0); S[a,b]=sw/max(sw.sum(),1e-9)
    miss=np.isnan(H); print('handle',s,P[0].round(1),'->',c.round(1),'missed rays',miss.sum(),'surface height',np.nanmin(H).round(1),np.nanmax(H).round(1))
    for a,b in zip(*np.where(miss)): k=np.argmin(np.where(miss,1e9,(np.arange(17)[:,None]-a)**2+(np.arange(5)[None]-b)**2)); H[a,b],D[a,b],S[a,b]=H.flat[k],D.reshape(-1,3)[k],S.reshape(-1,2)[k]
    parts=list(re.finditer(r'new float\[\] \{[^}]*\}',old)); assert len(parts)==3
    # which way "across" runs: check against the old grid's own axis convention
    new=old
    for g,q,k in zip(list(re.finditer(V3,old))[:3],(c,n,al),(2,4,4)): new=new.replace(g.group(0),v3(q,k),1)
    for g,arr in zip(parts,(S,H,D)): new=new.replace(g.group(0),'new float[] { '+', '.join((f'{x:.3f}f' if arr is S else z2(x)) for x in arr.ravel())+' }',1)
    t=t.replace(old,new)
open(f,'w').write(t)
