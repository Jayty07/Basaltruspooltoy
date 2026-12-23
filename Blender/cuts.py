"""Where the limbs come off (knees, elbows): planes just above the joint where the skin hardly moves with the lower limb, and the limb's outline there, measured in the pose the
avatar stands in and as the upper bone sees it. Smooth and rounded, always outside the skin. Shoulders keep their planes. -> BasaultusPortalData.cs, cuts.npz (for mech.py)"""
import re, numpy as np
from stand import *
import edge as eg
Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); BN=[str(b) for b in Z['BN']]; W=Z['W'].astype(float); F=Z['F']; v,vi=Z['v'].astype(float),Z['vi'].astype(float); ST=bones(True); NA=48; DEP={'Leg':11.5,'Arm':7.,'Sho':9.}          # how deep the caps are (as in mech.py)
def under(b): return [b]+[x for k in BP if PAR.get(k)==b for x in under(k)]
f='/home/claude/basaltruspooltoy/Assets/Basaultus/Editor/BasaultusPortalData.cs'; txt=open(f).read(); txt=txt.replace('public Vector3 centre, normal, centreInflated; public float radius, radiusInflated; public float[] outline, outlineInflated;','public Vector3 centre, normal; public float radius; public float[] outline;'); num=lambda s:np.array([float(x) for x in s.replace('f','').split(',')]); out={}
CUT={'LegL':('thigh.L',(35.,94.,0.),(0,-.954,.30),7),'LegR':('thigh.R',(-35.,94.,0.),(0,-.954,.30),7),'ArmL':('upper_arm.L',(82.,194.,0.),(.9858,-.0355,-.1639),6.5),'ArmR':('upper_arm.L.001',(-81.4,193.4,0.),(-.9858,-.0355,-.1639),6.5),'ShoulderL':('upper_arm.L',None,None,6),'ShoulderR':('upper_arm.L.001',None,None,6)}
def slab(X,c,n,mem,h):
    d=(X-c)@n-h; T=F[mem[F].all(1)]; P=[]
    for i,j in((0,1),(1,2),(2,0)):
        di,dj=d[T[:,i]],d[T[:,j]]; k=(di<0)!=(dj<0); t=di[k]/(di[k]-dj[k]); P.append(X[T[k,i]]+(X[T[k,j]]-X[T[k,i]])*t[:,None])
    p=np.vstack(P); return p-np.outer((p-c)@n,n)
def outline(p,n):
    a=np.cross(n,[0,0,1.] if abs(n[2])<.9 else [0,1.,0]); a/=np.linalg.norm(a); b=np.cross(n,a); c=p.mean(0)
    for _ in range(4): q=p-c; x,y=q@a,q@b; c=c+a*(x.max()+x.min())/2+b*(y.max()+y.min())/2
    q=p-c; r=np.hypot(q@a,q@b); th=np.arctan2(q@b,q@a); ang=-np.pi+2*np.pi*(np.arange(NA)+.5)/NA
    # support-like hull: round, no dents, then only its slow waves, lifted until it clears every point
    hull=np.array([max((r*np.cos(np.clip(th-g+2*np.pi*k,-1.2,1.2)))[np.abs(th-g+2*np.pi*k)<1.2].max(initial=0) for k in(-1,0,1)) for g in ang]); ft=np.fft.rfft(np.r_[hull]); ft[5:]=0; s=np.fft.irfft(ft,NA)
    # support function -> radius of the convex shape it describes
    fine=np.linspace(-np.pi,np.pi,720,endpoint=False); sf=np.interp(fine,np.r_[ang-2*np.pi,ang,ang+2*np.pi],np.r_[s,s,s]); rad=np.array([np.min(sf[np.cos(fine-g)>.05]/np.cos(fine-g)[np.cos(fine-g)>.05]) for g in ang])
    at=np.interp(th,np.r_[ang-2*np.pi,ang,ang+2*np.pi],np.r_[rad,rad,rad]); rad=rad+max(0,(r-at).max())+.5; return c,rad
fa=lambda p:'new float[] { '+', '.join(f'{x:.2f}f' for x in p)+' }'; v3=lambda p,k=2:f"new Vector3({p[0]:.{k}f}f, {p[1]:.{k}f}f, {p[2]:.{k}f}f)"
for nm,(bone,c0,n0,up) in CUT.items():
    old=re.search(r'            new LimbPortal \{ name = "'+nm+r'".*?\} \},',txt,re.S).group(0)
    if c0 is None: c0,n0=(num(re.search(k+r' = new Vector3\((.*?)\)',old).group(1)) for k in('centre','normal'))
    c0=np.array(c0,float); n=np.array(n0,float); n/=np.linalg.norm(n); mem=W[:,[BN.index(b) for b in under(bone) if b in BN]].sum(1)>.5; Ti=np.linalg.inv(ST[bone]); see=lambda X:(lambda y:y@Ti[:3,:3].T+Ti[:3,3])(skin(X,W,BN,ST))
    flat=lambda p:p-np.outer((p-c0)@n,n)
    if nm[:3]=='Leg': c,r=outline(np.vstack([slab(see(v),c0,n,mem,h) for h in np.linspace(-up*.75,0,4)]),n)
    else: c,r=outline(np.vstack([flat(eg.edge(bone,c0,n,.5,0))]+[slab(see(v),c0,n,mem,h) for h in np.linspace(-up*.6,0,3)]),n)          # round the open edge itself
    c=c-n*((c-c0)@n)
    # the rim hugs the skin where it ends (its own outline, less smoothed)
    a=np.cross(n,[0,0,1.] if abs(n[2])<.9 else [0,1.,0]); a/=np.linalg.norm(a); b=np.cross(n,a); ang=-np.pi+2*np.pi*(np.arange(NA)+.5)/NA; p=np.vstack([slab(see(v),c,n,W[:,[BN.index(x) for x in under(bone) if x in BN]].sum(1)>.35,h) for h in(-up-1.2,-up,-up+1.2)])-c; th,rr=np.arctan2(p@b,p@a),np.hypot(p@a,p@b)
    q=np.array([rr[np.abs((th-g+np.pi)%(2*np.pi)-np.pi)<.11].max(initial=0) for g in ang]); ok=q>.5*r; q=np.interp(ang,np.r_[ang[ok]-2*np.pi,ang[ok],ang[ok]+2*np.pi],np.tile(q[ok],3)); q=np.clip(q,r-3,r+2.5); ft=np.fft.rfft(np.r_[q]); ft[5:]=0; q=np.fft.irfft(ft,NA); ft=np.fft.rfft(r); ft[6:]=0; r=np.fft.irfft(ft,NA)          # slow waves only: a smooth, round plate
    # then as wide as it takes for the skin and the 1.1 cm glove or boot on it to stay inside, all the way from the rim to the cut
    X=see(v); sh=W[:,[BN.index(x) for x in under(bone) if x in BN]].sum(1); S_=[slab(X,c,n,sh>.6,h)-c for h in np.linspace(-up,.0,8)]; D_=DEP[nm[:3]]; h0=2.2-up
    kd=np.minimum((v-c)@n,(eg.share(bone)-(.7 if nm[:3]=='Leg' else .5))*40); KP=np.vstack([eg.edge(bone,c,n,.7 if nm[:3]=='Leg' else .5,0),X[(kd<=0)&(kd>-9)&(eg.share(bone)>.6)]])-c; kh=KP@n; far_=np.hypot(KP@a,KP@b)>(1.12 if nm[:3]=='Leg' else 1.3)*r.max(); KP,kh=KP[(kh>-.5)&~far_],kh[(kh>-.5)&~far_]          # and the skin's real edge, which reaches a little past the cut
    if nm[:3]=='Leg': KP,kh=KP[kh<2.5],kh[kh<2.5]          # (further on it is the tail's)
    for it in range(20):
        need=[]
        for h,p_ in zip(np.linspace(-up,.0,8),S_):
            t=np.clip((h+up)/(.65*up),0,1); t=t*t*(3-2*t); R_=q+(r-q)*t; rho=(1-np.clip((h-h0)/(D_-h0),0,1)**2.2)**(1/2.2) if h>h0 else 1.; g_=np.interp(np.arctan2(p_@b,p_@a),np.r_[ang-2*np.pi,ang,ang+2*np.pi],np.tile(R_*rho+1.9*rho,3)); need.append((np.hypot(p_@a,p_@b)+1.35-g_).max())
        if len(KP): rho=(1-np.clip((kh-h0)/(D_-h0),0,.995)**2.2)**(1/2.2); g_=np.interp(np.arctan2(KP@b,KP@a),np.r_[ang-2*np.pi,ang,ang+2*np.pi],np.tile(r,3)); need.append(((np.hypot(KP@a,KP@b)+1.35-1.9*rho)/rho-g_).max())
        w_=max(need)
        if w_<=.05: break
        q=q+.6*max(need[:4])*(max(need[:4])>0); r=r+.6*max(need[3:])*(max(need[3:])>0)
    print(nm,'rim closer than the outline by %.1f..%.1f cm, tightest spot %.1f cm short'%((r-q).min(),(r-q).max(),w_))
    low={'Leg':'shin.','Arm':'forearm.','Sho':None}[nm[:3]]; d=(v-c)@n; msg=''
    if low: lb=low+('L' if nm.endswith('L') or nm[:3]=='Arm' else 'R')+('.001' if nm=='ArmR' else ''); lw=W[:,[BN.index(b) for b in under(lb) if b in BN]].sum(1); m=mem&(lw>.5)&(d<0); msg='lower-limb points left above the cut %d (highest %.1f cm)'%(m.sum(),-d[m].min() if m.any() else 0)
    print(nm,'centre',c.round(1),'outline %.0f-%.0f'%(r.min(),r.max()),msg)
    txt=txt.replace(old,f'            new LimbPortal {{ name = "{nm}", bone = "{bone}", centre = {v3(c)}, normal = {v3(n,4)}, radius = {r.max():.2f}f,\n                outline = {fa(r)} }},')
    for k,x in(('c',c),('n',n),('r',r),('q',q)): out[nm+'_'+k]=x
open(f,'w').write(txt); np.savez('cuts.npz',**out)
