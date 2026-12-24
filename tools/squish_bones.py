"""Where Resonite's squishable skin gives way: spots spread evenly over the whole body (hands and tail aside), each with the bone it rides on,
how deep the body is behind it and which way its lever lies. Writes Assets/Basaultus/Editor/BasaultusSquishBoneData.cs (model cm).
  python3 tools/squish_bones.py   (needs numpy, scipy and the model reader tools/model.py)"""
import sys,os,numpy as np,warnings; warnings.simplefilter('ignore')
from scipy.spatial import cKDTree
H=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,H); import model
M=model.load(H+'/../Assets/Basaultus/Model/Basaultus_Pooltoy_v3.fbx'); V=M['verts']; F=M['tris']; W=M['weights']; names=list(M['bone_names']); pos=M['bone_pos']; par=M['bone_parent']
fn=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); N=np.zeros_like(V)
for k in range(3): np.add.at(N,F[:,k],fn)
N/=np.linalg.norm(N,axis=1,keepdims=True)+1e-12; T=cKDTree(V)
Nw=np.array([N[q].mean(0) for q in T.query_ball_point(V,9.)]); Nw/=np.linalg.norm(Nw,axis=1,keepdims=True)+1e-12       # which way the skin faces, details aside
def related(b):                                                                                       # what a spot on this bone may ride on
    while b in names and (b.startswith(('BAS_','breast','pelvis')) ): b=par[b]
    return b
group=np.array([related(b) for b in names]); top=group[W.argmax(1)]
SKIP=('f_','thumb','palm','hand','toe','heel')
def tailish(b):
    while b:
        if b=='spine.006': return True
        b=par.get(b)
    return False
ok=np.array([not (str(b).startswith(SKIP) or tailish(b)) for b in top])
leg=np.array([str(b).startswith(('thigh','shin','foot')) for b in top])
ok&=~((np.abs(V[:,0])<8)&(V[:,1]<118)&(Nw[:,1]<-.3))&~(leg&(np.abs(V[:,0])<27)&(Nw[:,0]*np.sign(V[:,0])<-.35))&~(leg&(V[:,1]<7))    # nothing between the legs or under the feet
def depth(c,n):                                                                                        # how much body lies behind this spot
    o=c-n*1.; d=-n; a=V[F[:,0]]; e1=V[F[:,1]]-a; e2=V[F[:,2]]-a; p=np.cross(d,e2); det=(e1*p).sum(1); m=np.abs(det)>1e-9; inv=np.where(m,1/np.where(m,det,1),0)
    s=o-a; u=(s*p).sum(1)*inv; q=np.cross(s,e1); v=(q@d)*inv; t=(e2*q).sum(1)*inv; h=m&(u>=0)&(v>=0)&(u+v<=1)&(t>2.); return t[h].min() if h.any() else 60.
rng=np.random.default_rng(5); half=ok&(V[:,0]>=-1e-3); P=[]                                             # one side, then mirrored
# farthest-point spread: start on the midline, always add the spot farthest from the ones there, each spot's reach set by the body behind it
cand=np.flatnonzero(half); cand=cand[np.abs(V[cand,0])>-1]; C=V[cand].copy(); near=(np.abs(C[:,0])<13.)&(~leg[cand]|(np.abs(C[:,0])<9)&(C[:,1]>100)); mid=cand[near]
def mirror(p): return p*np.array([-1,1,1])
sel=[]; D=np.full(len(cand),1e9); SPACING=float(sys.argv[1]) if len(sys.argv)>1 else 38.
i=int(np.argmin(np.linalg.norm(C-np.array([0,150.,60.]),axis=1)))
while True:
    c=V[cand[i]].copy(); n=Nw[cand[i]].copy(); centre=bool(near[i])
    if centre:                                                                                         # snapped onto the midline
        j=mid[np.argmin(np.linalg.norm(V[mid]*[6,1,1]-c*[0,1,1],axis=1)+40*(Nw[mid]@n<.5))]; c=V[j].copy(); c[0]=0; n=Nw[j]*[0,1,1]; n/=np.linalg.norm(n)
    sel.append((c,n,centre,'spine' if centre and leg[cand[i]] else str(top[cand[i]])))
    # facing away counts as far: front and back of a limb both get their own spots
    for q,m in ((c,n),)+(((mirror(c),mirror(n)),) if not centre else ()): D=np.minimum(D,np.linalg.norm(C-q,axis=1)+14*np.clip(.3-Nw[cand]@m,0,1.3))
    i=int(D.argmax())
    if D[i]<SPACING or len(sel)>90: break
out=[]
for c,n,centre,b in sel:
    th=depth(c,n)
    if th<14: continue                                                                                 # a thin edge: nothing to press in
    R=float(np.clip(SPACING*.98,16,.95*th+8)); dent=float(np.clip(.24*th,5.,13.)); ball=float(np.clip(.36*th,7.,15.)); L=float(np.clip(2.2*R,36,84))
    a=pos[b]; k=[x for x in names if par.get(x)==b and x in pos and not tailish(x)]; ax=(pos[k[0]]-a) if k else np.array([0,1.,0])   # the lever lies across the limb: free to go in, and up and down with every step
    ax/=np.linalg.norm(ax); t=np.cross(n,ax)
    if np.linalg.norm(t)<.35: t=np.cross(n,[0,1.,0])
    if np.linalg.norm(t)<.35: t=np.array([1.,0,0])
    t/=np.linalg.norm(t); out.append((c,n,t,R,L,dent,ball,th,b,centre))
sfx=lambda b,left:b if left else (b[:-2]+'.R' if b.endswith('.L') and b[:-2]+'.R' in names else b+'.001' if b.endswith('.L') and b+'.001' in names else b)
rows=[]
for k,(c,n,t,R,L,d,r,th,b,centre) in enumerate(out):
    for left in((True,) if centre else (True,False)):
        s=np.array([1. if left else -1.,1,1]); rows.append((f"{k:02d}"+('' if centre else 'L' if left else 'R'),sfx(b,left),c*s,n*s,t*s,R,L,d,r))
v3=lambda q:f"new Vector3({q[0]:.2f}f, {q[1]:.2f}f, {q[2]:.2f}f)"; u3=lambda q:f"new Vector3({q[0]:.3f}f, {q[1]:.3f}f, {q[2]:.3f}f)"
txt="""// Generated by tools/squish_bones.py - where his skin gives way under a hand in Resonite (model cm).
// at / normal = the spot on the skin, along = which way its lever lies, reach = how far round it the skin follows, lever = its length,
// dent = the deepest it goes in, ball = the size of what a hand bumps into there.
using UnityEngine;

namespace Basaultus.Pooltoy
{
    public static partial class BasaultusBuilder
    {
        struct SquishSpot { public string name, bone; public Vector3 at, normal, along; public float reach, lever, dent, ball; }
        static readonly SquishSpot[] SquishSpots =
        {
"""+"".join(f"            new SquishSpot {{ name = \"{a}\", bone = \"{b}\", at = {v3(c)}, normal = {u3(n)}, along = {u3(t)}, reach = {R:.1f}f, lever = {L:.1f}f, dent = {d:.1f}f, ball = {r:.1f}f }},\n" for a,b,c,n,t,R,L,d,r in rows)+"""        };
    }
}
"""
open(H+'/../Assets/Basaultus/Editor/BasaultusSquishBoneData.cs','w').write(txt)
A=np.array([r[2] for r in rows]); ds,ix=cKDTree(A).query(V[ok&(V[:,1]>0)]); print(len(rows),'spots; farthest skin from one:',ds.max().round(1),'median',np.median(ds).round(1)); from collections import Counter; print(Counter(r[1] for r in rows)); print('body behind:',sorted(round(o[7]) for o in out)); np.savez('/tmp/spots.npz',A=A,N=np.array([r[3] for r in rows]),T=np.array([r[4] for r in rows]),R=np.array([r[5] for r in rows]))
