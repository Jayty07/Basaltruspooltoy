"""Measures where the posture collar, hobble cuffs and visor sit (rest + inflated) and writes Editor/BasaultusWearData.cs (model cm)."""
import numpy as np, scipy.ndimage as nd
Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); v,vi,F,W=Z['v'].astype(float),Z['vi'].astype(float),Z['F'],Z['W']; BN=[str(b) for b in Z['BN']]; NA=48
def slice_(V,c,n,mem=None):
    T=F if mem is None else F[mem[F].all(1)]; d=(V-c)@n; P=[]
    for i,j in((0,1),(1,2),(2,0)):
        di,dj=d[T[:,i]],d[T[:,j]]; k=(di<0)!=(dj<0); t=di[k]/(di[k]-dj[k]); P.append(V[T[k,i]]+(V[T[k,j]]-V[T[k,i]])*t[:,None])
    return np.vstack(P)
def ring(V,c,n,pick,near,mem=None,sm=1.2):
    n=n/np.linalg.norm(n); a=np.cross(n,[0,0,1.] if abs(n[2])<.9 else [0,1.,0]); a/=np.linalg.norm(a); b=np.cross(n,a); P=slice_(V,c,n,mem)-c; P=P[np.linalg.norm(P,axis=1)<near]; r=np.hypot(P@a,P@b); th=np.arctan2(P@b,P@a); k=((th+np.pi)/(2*np.pi)*NA).astype(int)%NA; out=np.array([pick(r[k==i]) if (k==i).any() else np.nan for i in range(NA)]); g=~np.isnan(out); x=np.arange(NA); out=np.interp(x,np.r_[x[g]-NA,x[g],x[g]+NA],np.tile(out[g],3)); return nd.gaussian_filter1d(out,sm,mode='wrap')
fa=lambda p,k=2:'new float[] { '+', '.join(f'{x:.{k}f}f' for x in np.ravel(p))+' }'; v3=lambda p,k=2:f"new Vector3({p[0]:.{k}f}f, {p[1]:.{k}f}f, {p[2]:.{k}f}f)"
L=["// Measured by Blender/wear_data.py on the model (cm; x = his left, y up, z forward). Don't edit by hand.","using UnityEngine;","","namespace Basaultus.Pooltoy","{","    public static partial class BasaultusBuilder","    {","        // outline: distance from the centre to the skin, by angle -180..180 deg in the basis a = normalize(n x (z, or y if n is near z)), b = n x a","        struct WearRing { public string name, bone; public Vector3 centre, normal, centreInflated; public float[] outline, outlineInflated; }","        static readonly WearRing[] WearRings =","        {"]
def add(name,bone,c,n,ci,pick,near,mem=None,sm=1.2):
    n=np.array(n,float); n/=np.linalg.norm(n); c=np.array(c,float); ci=np.array(ci,float); o=ring(v,c,n,pick,near,mem,sm); oi=ring(vi,ci,n,pick,near+12,mem,sm); print(name,'outline %.1f-%.1f, inflated %.1f-%.1f'%(o.min(),o.max(),oi.min(),oi.max())); L.append(f'            new WearRing {{ name = "{name}", bone = "{bone}", centre = {v3(c)}, normal = {v3(n,4)}, centreInflated = {v3(ci)},\n                outline = {fa(o)},\n                outlineInflated = {fa(oi)} }},'); return o,oi
# collar: from the throat (front, y 207) up to just under the jaw, tilted up to the back; four rings, so it follows the neck: the nearest skin in
# every direction (the shoulders and mane lie further out)
CN=np.array([0,.935,.353]); CN/=np.linalg.norm(CN); C0=np.array([0,216.,3.])
for k,h in enumerate((0,4.5,9,13.5)): add(f'Collar{k}','spine.004',C0+CN*h,CN,C0+CN*h,lambda r:np.percentile(r[r>9],10) if (r>9).any() else np.nan,42,sm=2.4)
def first(r):                                                 # the foot's own skin: the first layer from the middle, not the calf above it
    r=np.sort(r[r>8]); 
    if not len(r): return np.nan
    k=np.where(np.diff(r)>3)[0]; return r[k[0]] if len(k) else r[-1] if r[-1]<34 else np.nan
# hobble cuffs: round the long foot, halfway from hock to toes, clear of the calf
FA,FB=np.array([38,53,-42.]),np.array([39.5,10.5,24]); FE=(FB-FA)/np.linalg.norm(FB-FA)
for s in'LR':
    x=1 if s=='L' else -1; mem=W[:,[BN.index(f'{b}.{s}') for b in('shin','foot','toe','heel.02')]].sum(1)>.5; m3=np.array([x,1,1]); n=FE*m3; c=(FA+(FB-FA)*.5)*m3
    def centre(V):
        lim=26 if V is v else 33; P=slice_(V,c,n,mem); P=P[np.linalg.norm(P-c,axis=1)<lim]; q=.5*(P.min(0)+P.max(0)); return q-n*((q-c)@n)
    add('Hobble'+s,f'foot.{s}',centre(v),n,centre(vi),first,34,mem,sm=2.2)
L+=['        };','']
# visor: the head's own surface seen from a line through the skull, by angle round it (0 = up, + = his left) and along the snout
PH=np.radians(np.linspace(-104,104,41)); ZZ=np.linspace(19.,43.,13); hm=np.isin(np.array(BN)[np.argmax(W,1)],['spine.017','spine.005','spine.004']); T=F[hm[F].all(1)]; AX=232.
def cast(V,z,ph):
    o=np.array([0,AX,z]); d=np.array([np.sin(ph),np.cos(ph),0.]); p0,p1,p2=V[T[:,0]],V[T[:,1]],V[T[:,2]]; e1,e2=p1-p0,p2-p0; h=np.cross(d,e2); a=(e1*h).sum(1); ok=np.abs(a)>1e-9; g=np.where(ok,1/np.where(ok,a,1),0); s=o-p0; u=g*(s*h).sum(1); q=np.cross(s,e1); w=g*(q@d); t=g*(e2*q).sum(1); hit=ok&(u>=0)&(w>=0)&(u+w<=1)&(t>2)&(t<40); return t[hit].max() if hit.any() else np.nan
for nm,V in(('VisorR',v),('VisorRInflated',vi)):
    R=np.array([[cast(V,z,p) for z in ZZ] for p in PH]); m=np.isnan(R); print(nm,'missing',m.sum(),'radius %.1f-%.1f'%(np.nanmin(R),np.nanmax(R))); R[m]=np.nanmean(R); R=np.minimum(R,nd.median_filter(R,size=(7,5),mode='nearest')+.6); S=nd.gaussian_filter(R,(1.6,1.1),mode='nearest'); S=np.maximum(S,R-.2); S=nd.gaussian_filter(S,.7,mode='nearest'); print('   clearance needed %.2f'%(R-S).max()); L.append(f'        // head radius (cm) from the line (0, {AX:.0f}, z): {len(PH)} angles from {np.degrees(PH[0]):.0f} to {np.degrees(PH[-1]):.0f} deg (0 = up, + = his left) x {len(ZZ)} steps from z = {ZZ[0]:.0f} to {ZZ[-1]:.0f}'); L.append(f'        static readonly float[] {nm} = {fa(S)};')
L+=[f'        const int VisorNA = {len(PH)}, VisorNZ = {len(ZZ)}; const float VisorA0 = {np.degrees(PH[0]):.1f}f, VisorA1 = {np.degrees(PH[-1]):.1f}f, VisorZ0 = {ZZ[0]:.1f}f, VisorZ1 = {ZZ[-1]:.1f}f, VisorAxisY = {AX:.1f}f;','    }','}']
open('/home/claude/basaltruspooltoy/Assets/Basaultus/Editor/BasaultusWearData.cs','w').write('\n'.join(L)+'\n')
