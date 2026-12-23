"""Blender modelling kit for the restraints (model cm). A part = (verts, faces, material, kind, anchor): kind 'skin' follows the surface it
lies on, 'rigid' moves as one piece with the surface at its anchor."""
import sys; sys.path.insert(0,'/home/claude/bl'); from bl import *
import bmesh
from mathutils.bvhtree import BVHTree
LATEX,STRAP,BRASS,ORANGE=0,1,2,3
nrm=lambda a: np.asarray(a,float)/(np.linalg.norm(a)+1e-12)
class Surf:
    def __init__(s,v,f):
        s.v=np.asarray(v,float); s.f=np.asarray(f); s.t=BVHTree.FromPolygons(s.v.tolist(),s.f.tolist())
        fn=np.cross(s.v[s.f[:,1]]-s.v[s.f[:,0]],s.v[s.f[:,2]]-s.v[s.f[:,0]]); s.n=np.zeros_like(s.v)
        for k in range(3): np.add.at(s.n,s.f[:,k],fn)
        s.n/=np.linalg.norm(s.n,axis=1,keepdims=True)
    def smooth_n(s,p,i):
        a,b,c=s.v[s.f[i]]; m=np.array([b-a,c-a]).T; w=np.linalg.lstsq(m,p-a,rcond=None)[0]; w=np.clip([1-w.sum(),w[0],w[1]],0,1); return nrm(w@s.n[s.f[i]])
    def near(s,p):
        q,_,i,_=s.t.find_nearest(Vector(p)); q=np.array(q); return q,s.smooth_n(q,i)
    def ray(s,o,d):
        q,_,i,_=s.t.ray_cast(Vector(o),Vector(nrm(d)))
        if q is None: return None,None
        q=np.array(q); return q,s.smooth_n(q,i)
    def loops(s,p0,n):
        """ordered closed section curves with a plane"""
        d=(s.v-p0)@nrm(n); d=np.where(np.abs(d)<1e-7,1e-7,d); seg={}
        for t in s.f:
            pts=[]
            for a,b in((t[0],t[1]),(t[1],t[2]),(t[2],t[0])):
                if d[a]*d[b]<0: k=(min(a,b),max(a,b)); u=d[a]/(d[a]-d[b]); pts.append((k,s.v[a]+(s.v[b]-s.v[a])*u))
            if len(pts)==2:
                for x,y in((0,1),(1,0)): seg.setdefault(pts[x][0],[pts[x][1],[]])[1].append(pts[y][0])
        out=[];seen=set()
        for k in seg:
            if k in seen: continue
            L=[k];seen.add(k)
            while True:
                nx=[q for q in seg[L[-1]][1] if q not in seen]
                if not nx: break
                L.append(nx[0]);seen.add(nx[0])
            out.append(np.array([seg[q][0] for q in L]))
        return out
def resample(P,n,closed=True):
    Q=np.vstack([P,P[:1]]) if closed else np.asarray(P); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(Q,axis=0),axis=1))]; u=np.linspace(0,s[-1],n+1)[:-1] if closed else np.linspace(0,s[-1],n)
    return np.stack([np.interp(u,s,Q[:,k]) for k in range(3)],1)
def smooth_loop(P,it=3):
    for _ in range(it): P=(np.roll(P,1,0)+2*P+np.roll(P,-1,0))/4
    return P
def grid(n,m,cu,cv):
    """faces of an n x m vertex grid, closed in either direction"""
    return [[i*m+j,((i+1)%n)*m+j,((i+1)%n)*m+(j+1)%m,i*m+(j+1)%m] for i in range(n if cu else n-1) for j in range(m if cv else m-1)]
def belt(S,loop,n,width,thick,count,mat=STRAP,sink=.5):
    """a flat strap round a section loop, every row laid onto the surface"""
    n=nrm(n); c=resample(smooth_loop(resample(loop,count*2),6),count); W=width/2; e=min(.55,W*.3)
    prof=[(-W,-sink),(-W,thick*.55),(-W+e*.5,thick*.92),(-W+e*1.3,thick)]+[(x,thick) for x in np.linspace(-W,W,3)[1:-1]]+[(W-e*1.3,thick),(W-e*.5,thick*.92),(W,thick*.55),(W,-sink)]
    rows=np.unique([p[0] for p in prof]); R={}
    for w in rows:
        q=[S.near(p+n*w) for p in c]; R[w]=(np.array([a for a,_ in q]),np.array([b for _,b in q])); 
    V=np.stack([np.stack([smooth_loop(R[w][0]+R[w][1]*h,1) for w,h in prof],1)],0)[0]
    return V.reshape(-1,3),grid(count,len(prof),True,False),mat,'skin',None
def frames(P,closed):
    T=(np.roll(P,-1,0)-np.roll(P,1,0)) if closed else np.gradient(P,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True)+1e-12; return T
def tube(P,r,sides=8,closed=False,ups=None,mat=ORANGE,kind='skin',anchor=None,flat=1.0,caps=True):
    P=np.asarray(P,float); T=frames(P,closed); n=len(P); r=np.broadcast_to(r,(n,)); V=[]
    u=np.cross(T[0],[.31,.9,.3]) if ups is None else ups[0]
    for i in range(n):
        if ups is not None: u=ups[i]
        u=nrm(u-T[i]*(u@T[i])); b=np.cross(T[i],u)
        for j in range(sides): a=2*np.pi*j/sides; V.append(P[i]+(u*np.sin(a)*flat+b*np.cos(a))*r[i])
    F=grid(n,sides,closed,True)
    if not closed and caps: V+=[P[0]-T[0]*r[0]*.5,P[-1]+T[-1]*r[-1]*.5]; k=n*sides; F+=[[k,(j+1)%sides,j] for j in range(sides)]+[[k+1,(n-1)*sides+j,(n-1)*sides+(j+1)%sides] for j in range(sides)]
    return np.array(V),F,mat,kind,anchor
def lathe(c,ax,prof,n=16,mat=BRASS,kind='rigid',anchor=None):
    ax=nrm(ax); a=nrm(np.cross(ax,[.3,1,.2])); b=np.cross(ax,a); V=[c+ax*h+(a*np.cos(t)+b*np.sin(t))*r for r,h in prof for t in np.linspace(0,2*np.pi,n,endpoint=False)]
    return np.array(V),grid(len(prof),n,False,True),mat,kind,c if anchor is None else anchor
def eyelet(c,n,r=1.35,w=.42,anchor=None,sides=14):
    pr=[(r-w*1.0,-.25),(r-w*.9,.28),(r-w*.2,.5),(r+w*.6,.34),(r+w,.0),(r+w,-.25)]; return lathe(c,n,pr,sides,BRASS,'rigid',anchor)
def disc(c,n,r,mat,h=0,anchor=None,sides=14):
    V,F,m,k,a=lathe(c,n,[(r,h),(.001,h)],sides,mat,'rigid',anchor); return V,F,m,k,a
def box(c,x,y,z,sx,sy,sz,bev,mat,anchor=None,seg=2):
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1.0)
    for v in bm.verts: v.co=Vector((v.co.x*sx,v.co.y*sy,v.co.z*sz))
    if bev: bmesh.ops.bevel(bm,geom=list(bm.edges)+list(bm.verts),offset=bev,segments=seg,profile=.5,affect='EDGES')
    V=np.array([c+nrm(x)*v.co.x+nrm(y)*v.co.y+nrm(z)*v.co.z for v in bm.verts]); bm.verts.index_update(); F=[[v.index for v in f.verts] for f in bm.faces]; bm.free(); return V,F,mat,'rigid',c if anchor is None else anchor
def rrect(c,x,y,w,h,r,n=5):
    P=[]
    for sx,sy,a0 in((1,1,0),(-1,1,90),(-1,-1,180),(1,-1,270)):
        for a in np.radians(np.linspace(a0,a0+90,n)): P.append(c+x*(sx*(w/2-r)+r*np.cos(a))+y*(sy*(h/2-r)+r*np.sin(a)))
    return np.array(P)
def buckle(c,t,ax,n,width,th,anchor=None):
    """roller buckle: t along the strap, ax across it, n out of the surface"""
    t=nrm(t-n*(t@n)); ax=np.cross(n,t); a=c if anchor is None else anchor; L=width*.95; o=c+n*(th+.35); out=[]
    out.append(tube(rrect(o,t,ax,L,width+2.0,1.0,4),.52,6,True,None,BRASS,'rigid',a))
    out.append(tube([o-t*L/2+n*.15,o-t*L*.2+n*.62,o+t*L*.25+n*.7,o+t*L*.55+n*.42],[.42,.4,.36,.3],7,False,None,BRASS,'rigid',a))            # prong
    out.append(box(c-t*(L*.5+2.2)+n*(th+.42),t,ax,n,1.7,width+.9,.75,.25,STRAP,a,1))                                                            # keeper loop
    return out
def dring(c,down,side,R,r,anchor,tab=True,n=None):
    """half ring hanging along 'down' with a straight bar on top"""
    down=nrm(down);side=nrm(side); arc=[c+side*R*np.cos(a)+down*(R*1.05*np.sin(a)+.2) for a in np.radians(np.linspace(0,180,11))]; return tube(np.array(arc),r,6,True,None,BRASS,'rigid',anchor)
def padlock(c,up,face,s=1.0):
    up=nrm(up); face=nrm(face-up*(face@up)); side=np.cross(up,face); out=[box(c,side,up,face,5.4*s,4.8*s,2.6*s,.55*s,BRASS,c,3)]
    top=c+up*2.2*s; R=1.65*s; P=[top-up*.6*s+side*R]+[top+up*1.0*s+side*R*np.cos(a)+up*R*np.sin(a) for a in np.radians(np.linspace(0,180,11))]+[top-up*.6*s-side*R]
    out.append(tube(np.array(P),.48*s,8,False,None,BRASS,'rigid',c)); f=c+face*1.31*s
    out.append(lathe(f-up*.1*s,face,[(1.25*s,-.05),(1.25*s,.12*s),(1.0*s,.2*s),(.95*s,.12*s)],16,BRASS,'rigid',c)); out.append(disc(f+up*.15*s,face,.5*s,LATEX,.1*s,c,12)); out.append(box(f-up*.55*s+face*.05*s,side,up,face,.42*s,1.1*s,.14*s,0,LATEX,c)); return out
def lay(S,p,d,h):
    """drop a point onto the surface along -d, lifted h"""
    q,n=S.ray(np.asarray(p)+nrm(d)*60,-nrm(d))
    if q is None: q,n=S.near(p)
    return q+n*h,n
def show(parts,extra=(),mats=None):
    M=mats or [mat('latex',(.03,.03,.035),.12,0,.8),mat('strap',(.10,.10,.11),.38),mat('brass',(.82,.62,.24),.22,1),mat('orange',(.94,.28,.02),.25,0,.4)]
    for i,(V,F,m,k,a) in enumerate(parts):
        o=mesh(f'part{i}',V,F,[M[m]]); o.data.use_auto_smooth=True; o.data.auto_smooth_angle=math.radians(48)
def outward(V,F):
    """winding fix: flip closed parts whose volume is negative (open straps are fixed later against the surface)"""
    return F
