"""Models the limb caps (smooth domed steel, the lock is printed on by its texture) and the mechanical sword arms and legs that bolt onto them.
blender -b -P mech.py -> mech.npz. Everything is laid out in the pose the avatar stands in, around each joint: x = the hinge axle, y = along the limb, z = the side that
straightens the joint (front of the knee, back of the elbow); then taken back to the model's pose with the bone it rides on."""
import sys; sys.path.insert(0,'/home/claude/bl'); from bl import *
import bmesh, math
from stand import bones, BP
STEEL,DARK,ORANGE,BLADE,HONED=range(5); C=np.load('/home/claude/bl/cuts.npz'); ST=bones(True); nrm=lambda a:np.asarray(a,float)/np.linalg.norm(a); sst=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((np.asarray(x,float)-a)/(b-a),0,1))
def grid(n,m,cu,cv): return [[i*m+j,((i+1)%n)*m+j,((i+1)%n)*m+(j+1)%m,i*m+(j+1)%m] for i in range(n if cu else n-1) for j in range(m if cv else m-1)]
def bev(V,F,w,seg=1,ang=35):
    bm=bmesh.new(); vs=[bm.verts.new(p) for p in V]; [bm.faces.new([vs[i] for i in f]) for f in F]; bm.normal_update(); bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    es=[e for e in bm.edges if len(e.link_faces)==2 and e.calc_face_angle(0)>math.radians(ang)]; bmesh.ops.bevel(bm,geom=es,offset=w,segments=seg,profile=.7,affect='EDGES',clamp_overlap=True); bm.verts.index_update(); V=np.array([v.co[:] for v in bm.verts]); F=[[v.index for v in f.verts] for f in bm.faces]; bm.free(); return V,F
def prism(poly,a,b,w=.35,seg=1):
    """2D outline (n,2) raised between a and b in the third direction -> (u,v,h)"""
    n=len(poly); V=np.vstack([np.c_[poly,np.full(n,a)],np.c_[poly,np.full(n,b)]]); F=[list(range(n))[::-1],[n+i for i in range(n)]]+[[i,(i+1)%n,n+(i+1)%n,n+i] for i in range(n)]; return bev(V,F,w,seg) if w else (V,F)
def lathe(prof,seg=28,ax='y'):
    """profile [(along,r)...] turned round an axis, closed at both ends"""
    p=np.array(prof,float); a=2*np.pi*np.arange(seg)/seg; m=len(p); V=np.array([[r*np.cos(t),y,r*np.sin(t)] for t in a for y,r in p]); F=grid(seg,m,True,False); n=len(V); V=np.vstack([V,[0,p[0,0],0],[0,p[-1,0],0]]); F+=[[i*m,((i+1)%seg)*m,n] for i in range(seg)]+[[((i+1)%seg)*m+m-1,i*m+m-1,n+1] for i in range(seg)]
    if ax=='x': V=V[:,[1,0,2]]
    if ax=='z': V=V[:,[0,2,1]]
    return V,F
def tube(P,r,seg=10,cap=True):
    P=np.asarray(P,float); r=np.broadcast_to(r,len(P)); T=np.gradient(P,axis=0); T/=np.linalg.norm(T,axis=1)[:,None]; u=nrm(np.cross(T[0],[1,0,0] if abs(T[0,0])<.8 else [0,0,1])); V=[]
    for p,t,q in zip(P,T,r): u=nrm(u-t*(u@t)); v=np.cross(t,u); V+=[p+q*(np.cos(a)*u+np.sin(a)*v) for a in 2*np.pi*np.arange(seg)/seg]
    F=grid(len(P),seg,False,True); n=len(V); V+=[P[0],P[-1]]; F+=[[i,(i+1)%seg,n] for i in range(seg)]+[[n-seg+(i+1)%seg,n-seg+i,n+1] for i in range(seg)]; return np.array(V),F
def rod(a,b,prof,seg=12):
    """turned part from a to b: profile [(share of the length, radius)]"""
    a,b=np.asarray(a,float),np.asarray(b,float); return tube([a+(b-a)*(s+1e-4*i) for i,(s,_) in enumerate(prof)],[r for _,r in prof],seg)
def hexnut(r,h,ax='y'): a=np.pi/6+np.pi/3*np.arange(6); V,F=prism(np.c_[r*np.cos(a),r*np.sin(a)],0,h,.18*r); V=V[:,[0,2,1]]; return (V,F) if ax=='y' else (V[:,[1,0,2]],F)
# ------------------------------------------------------------------------------------------------ caps
DEP={'Leg':11.5,'Arm':7.,'Sho':9.}; UP={'Leg':7.,'Arm':6.5,'Sho':6.}
NT=52; TH=-np.pi+2*np.pi*np.arange(NT)/NT; EX=2.2; DEC=.42
def basis(n): a=nrm(np.cross(n,[0,0,1.] if abs(n[2])<.9 else [0,1.,0])); return a,np.cross(n,a)
class Cap:
    def __init__(s,nm):
        s.nm=nm; s.c,s.n=C[nm+'_c'],C[nm+'_n']; s.D,s.up=DEP[nm[:3]],UP[nm[:3]]; g=-np.pi+2*np.pi*(np.arange(48)+.5)/48; f=lambda r:np.interp(TH,np.r_[g-2*np.pi,g,g+2*np.pi],np.tile(r,3)); s.R,s.Q=f(C[nm+'_r']),f(C[nm+'_q']); a,b=basis(s.n); s.dir=np.outer(np.cos(TH),a)+np.outer(np.sin(TH),b)
    def at(s,rho,h,off):
        """points round the cap: share of the radius, height past the cut, extra cm outward. The rim follows the skin, the dome the rounder outline"""
        R=s.Q+(s.R-s.Q)*sst(-s.up,-.35*s.up,h); m=s.R.mean(); r=(m+(R-m)*sst(.5,.95,rho))*rho+off; p=s.c+s.dir*r[:,None]+s.n*h
        if s.nm[:3]=='Leg': p[:,0]=np.maximum(p[:,0]*np.sign(s.c[0]),.35)*np.sign(s.c[0])
        return p
    def dome(s,rho): h0=2.2-s.up; return h0+(s.D-h0)*(1-rho**EX)**(1/EX)
    def rows(s):
        o=[]; WO,BR=1.9,1.45                                                                       # wall just off the skin, a rolled bead round the rim
        for a in(205,160,115,75,35,-5,-45): t=np.radians(a); o.append((1.,-s.up-BR*np.sin(t),1.35+BR*np.cos(t)))
        for r in(1.,.995,.975,.94,.88,.79,.68,.56,DEC,.28,.14): o.append((r,s.dome(r),WO*r))
        return o
def cap(nm):
    k=Cap(nm); rw=k.rows(); V=np.vstack([k.at(*r) for r in rw]+[k.c+k.n*k.dome(0.)]); m=len(rw); F=[[i*NT+j,i*NT+(j+1)%NT,(i+1)*NT+(j+1)%NT,(i+1)*NT+j] for i in range(m-1) for j in range(NT)]+[[(m-1)*NT+j,(m-1)*NT+(j+1)%NT,m*NT] for j in range(NT)]
    ref=np.array([0,1.,0]) if abs(k.n[1])<.8 else np.array([0,0,1.]); up=nrm(ref-k.n*(ref@k.n)); rt=np.cross(-k.n,up); uv=np.vstack([.5+.5*min(1,r[0]/DEC)*np.c_[k.dir@rt,k.dir@up] for r in rw]+[[.5,.5]]); return V,F,uv
# ------------------------------------------------------------------------------------------------ limbs
class Limb:
    def __init__(s,nm):
        s.leg=nm[:3]=='Leg'; left=nm[-1]=='L'; s.cap=Cap(nm); s.U=('thigh.' if s.leg else 'upper_arm.L')+(nm[-1] if s.leg else '' if left else '.001'); s.L=('shin.' if s.leg else 'forearm.L')+(nm[-1] if s.leg else '' if left else '.001'); sd=1. if left else -1.; pt=lambda b:(ST[b]@np.r_[BP[b],1])[:3]; s.K=pt(s.L)
        s.A=np.array([[sd,0,0],[0,-1,0],[0,0,1.]]).T if s.leg else np.array([[0,1.,0],[sd,0,0],[0,0,-1.]]).T          # columns: x hinge, y along, z straightening side
        s.parts=[]; s.nm=nm; s.g=1.42 if s.leg else 1.2          # how much bigger than drawn: heavy legs under heavy thighs
    def world(s,V): return s.K+s.g*np.asarray(V,float)@s.A.T
    def back(s,X,b): M=ST[b]; return np.linalg.solve(M[:3,:3],(X-M[:3,3]).T).T
    def add(s,VF,mat,bone='L',smooth=40,w=None,keep=None):
        V,F=VF; X=s.world(V)
        if w is None: P=s.back(X,s.L if bone=='L' else s.U); w=np.full(len(V),1. if bone=='L' else 0.)
        else: M=(1-w)[:,None,None]*ST[s.U]+w[:,None,None]*ST[s.L]; P=np.linalg.solve(M[:,:3,:3],(X-M[:,:3,3])[...,None])[...,0]
        s.parts.append(dict(v=P,d=np.zeros_like(P),F=F,m=mat,w=w,smooth=smooth,keep=keep))
    def addcap(s,V0,F,mat,smooth=40): s.parts.append(dict(v=V0,d=np.zeros_like(V0),F=F,m=mat,w=np.zeros(len(V0)),smooth=smooth))
def spline(P,n):
    P=np.asarray(P,float); t=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; 
    from numpy.polynomial import polynomial as pl
    m=np.gradient(P,t,axis=0); u=np.linspace(0,t[-1],n); i=np.clip(np.searchsorted(t,u,side='right')-1,0,len(t)-2); h=(t[i+1]-t[i])[:,None]; x=((u-t[i])/(t[i+1]-t[i]))[:,None]; return P[i]*(2*x**3-3*x**2+1)+h*m[i]*(x**3-2*x**2+x)+P[i+1]*(-2*x**3+3*x**2)+h*m[i+1]*(x**3-x**2), u/t[-1]
def build(nm):
    s=Limb(nm); leg=s.leg; k=s.cap
    # where the cap's dome is above the joint
    X=np.vstack([k.at(r,k.dome(r),1.9*r) for r in(.02,.14,.28,.42,.56)]); M=ST[s.U]; g=s.g; Y=((X@M[:3,:3].T+M[:3,3])-s.K)@s.A/g; j=np.argsort(np.hypot(Y[:,0],Y[:,2]))[:8]; y0=Y[j,1].mean(); print(nm,'dome sits %.1f cm above the joint'%(-y0*g))
    Rb,xl,Rf=(5.6,8.0,11.) if leg else (4.9,7.,9.6)          # hinge barrel, half the fork's opening, turret
    # ---- on the upper bone: mounting plate on the cap (covers the printed lock), its bolts, the turret, the fork
    rr=[(.57,-.6),(.575,.5),(.56,1.),(.5,1.15),(.36,1.15),(.18,1.15)]; P=np.vstack([k.at(r,k.dome(r)+h,1.9*r) for r,h in rr]+[k.c+k.n*(k.dome(0.)+1.15)]); m=len(rr); s.addcap(P,[[i*NT+j,i*NT+(j+1)%NT,(i+1)*NT+(j+1)%NT,(i+1)*NT+j] for i in range(m-1) for j in range(NT)]+[[(m-1)*NT+j,(m-1)*NT+(j+1)%NT,m*NT] for j in range(NT)],DARK,50)
    a_,b_=basis(k.n)
    for q in range(8):
        i=int((q+.5)*NT/8); c=k.at(.49,k.dome(.49)+1.1,.9)[i]; V,F=hexnut(1.5,1.1); B=V[:,[0]]*a_+V[:,[2]]*b_+V[:,[1]]*k.n; s.addcap(c+B,F,STEEL)
    yt=-(Rb+.5); H=yt-y0; tf=lambda x:y0+.75+(H-.75)*x          # the turret fills what is left between the plate and the barrel
    s.add(lathe([(y0-3.5,Rf),(tf(.32),Rf),(tf(.42),Rf-.45),(tf(.42),Rf-1.7),(tf(.62),Rf-1.7),(tf(.62),Rf-1.),(tf(.88),Rf-1.),(tf(1.),Rf-1.5)],22),STEEL,'U'); s.add(lathe([(tf(.40),Rf-1.35),(tf(.64),Rf-1.35)],22),ORANGE,'U')
    for sx in(1,-1):
        rl=Rb+.6; a=np.radians(np.linspace(-8,188,9)); lug=np.vstack([np.c_[rl*np.cos(a),rl*np.sin(a)],[[-rl*1.12,tf(.8)],[rl*1.12,tf(.8)]]]); V,F=prism(lug,0,2.8,.5,1); V=np.c_[sx*(xl+V[:,2]),V[:,1],V[:,0]]; s.add((V,F),STEEL,'U')
        V,F=lathe([(0,rl-1.3),(.5,rl-1.3),(.9,rl-1.7),(.9,3.9)],18,'x'); V[:,0]=sx*(xl+2.7+V[:,0]); s.add((V,F),DARK,'U')
    # ---- on the lower bone: barrel with a cog, axle ends, neck
    w=xl-.35; s.add(lathe([(-w,Rb-1.2),(-w+.5,Rb-.6),(-3.2,Rb-.6),(-3.2,Rb-1.8),(3.2,Rb-1.8),(3.2,Rb-.6),(w-.5,Rb-.6),(w,Rb-1.2)],18,'x'),DARK)
    nt=14; a=2*np.pi*np.arange(nt*4)/(nt*4); rad=np.where(np.arange(nt*4)%4<2,Rb+.9,Rb-.7); V,F=prism(np.c_[rad*np.cos(a+.05),rad*np.sin(a+.05)],-1.7,1.7,0); s.add((V[:,[2,0,1]],F),STEEL)
    for sx in(1,-1):
        V,F=lathe([(0,3.2),(1.5,3.2),(2.,2.7)],12,'x'); V[:,0]=sx*(xl+2.9+V[:,0]); s.add((V,F),STEEL); V,F=hexnut(2.,1.,'x'); V[:,0]=sx*(xl+4.8+V[:,0]); s.add((V,F),ORANGE)
    # ---- the line of the limb: arms straight, legs back to the hock and down to the point like his own
    tipy=None
    if leg: P,u=spline(np.array([[2.,-1.],[12,-7.],[23,-17.],[34,-24.],[46,-21.],[59,-11.],[71.6,0]])/g,45); pos=np.c_[np.zeros(len(P)),P[:,0],P[:,1]]
    else: P,u=spline(np.array([[2.,0],[35,0],[70,0],[103,0]])/g,45); pos=np.c_[np.zeros(len(P)),P[:,0],P[:,1]]
    T=np.gradient(pos,axis=0); T/=np.linalg.norm(T,axis=1)[:,None]; N=np.tile([1.,0,0],(len(u),1)); B=np.cross(N,T)          # leg: broad front to back; N thin, B broad (towards the front)
    if leg: B*=np.sign(B[:,2])[:,None]
    else: B,N=N.copy(),np.tile([0,0,1.],(len(u),1))          # arm: broad along the hinge
    L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(pos,axis=0),axis=1))]; L_=L[-1]
    def loc(l,b,t):
        l,b,t=np.broadcast_arrays(np.asarray(l,float),np.asarray(b,float),np.asarray(t,float)); f=lambda A:np.stack([np.interp(l.ravel(),L,A[:,q]) for q in range(3)],1); n=f(N); g=f(B); return f(pos)+g*b.ravel()[:,None]+n*t.ravel()[:,None]
    fe=(30.5 if leg else 38.5)          # the frame ends here (the hock / the wrist), the bare blade goes on
    # blade: half width along the limb
    if leg: wb=lambda l:np.interp(l,[0,8,20,fe,fe+7,L_*.88,L_],[5.5,7.5,9,9.6,9.4,5.2,.1])
    else: wb=lambda l:np.interp(l,[0,8,20,fe,fe+16,L_*.86,L_],[6,8.5,9.6,10.,9.6,7.2,.1])
    ls=np.unique(np.r_[np.linspace(6,fe,6),np.linspace(fe,L_*.86,17),np.linspace(L_*.86,L_,6)[1:]]); nl=len(ls); th=1.9*np.interp(ls,[0,fe,L_*.86,L_],[1,1,.7,.08]); W=wb(ls); fu=(ls>fe-6)&(ls<L_*(.86 if leg else .76)); tooth=np.where((ls>fe+3)&(ls<L_*(.8 if leg else .68))&(np.arange(nl)%2==1),.90,1.)
    sec=[]          # front edge, bevel, lip, fuller floor, and round the back
    for l,w,h,f,tt in zip(ls,W,th,fu,tooth):
        q=.42 if f else 1.; e=[(w,0),(.70*w,.82*h),(.40*w,h),(.33*w,q*h),(-.33*w,q*h),(-.40*w,h),(-.70*w,.82*h),(-w*tt,0),(-.70*w,-.82*h),(-.40*w,-h),(-.33*w,-q*h),(.33*w,-q*h),(.40*w,-h),(.70*w,-.82*h)]; sec.append(loc(np.full(14,l),[b for b,_ in e],[t for _,t in e]))
    V=np.vstack(sec); n=14; quads={BLADE:[],HONED:[],DARK:[]}
    for i in range(nl-1):
        for j in range(n): (quads[HONED] if j in(0,6,7,13) else quads[DARK] if j in(3,10) and fu[i] and fu[i+1] else quads[BLADE]).append([i*n+j,(i+1)*n+j,(i+1)*n+(j+1)%n,i*n+(j+1)%n])
    quads[BLADE]+=[[j for j in range(n)],[(nl-1)*n+j for j in range(n)][::-1]]
    aq=np.array([t for q in quads.values() for f in q for t in([[f[0],f[i],f[i+1]] for i in range(1,len(f)-1)])]); Vw=s.world(V); vol=np.einsum('ij,ij->',Vw[aq[:,0]]-Vw.mean(0),np.cross(Vw[aq[:,1]]-Vw.mean(0),Vw[aq[:,2]]-Vw.mean(0)))
    for mt,q in quads.items(): s.add((V,q),mt,smooth=25,keep=vol>0)
    # steel rungs across the groove and an orange pilot line: a machine part, not a forged sword
    for l in np.linspace(fe+5,L_*(.80 if leg else .70),3 if leg else 4):
        w=.36*np.interp(l,ls,W); h=np.interp(l,ls,th)*.86; 
        for st in(1,-1): V=loc([l-.7,l+.7,l+.7,l-.7]*2,[w,w,-w,-w]*2,[.3*h*st]*4+[h*st]*4); s.add(bev(V,[[0,1,2,3],[4,5,6,7],[0,1,5,4],[1,2,6,5],[2,3,7,6],[3,0,4,7]],.22),STEEL)
    ll=np.linspace(fe+1,L_*(.82 if leg else .72),7)
    for st in(1,-1): h=np.interp(ll,ls,th)*.5; s.add(tube(loc(ll,0*ll,st*h),.4,5),ORANGE)
    # ---- neck and frame
    box=lambda l0,l1,b0,b1,t0,t1,w=.4,sg=1,b2=None,b3=None: bev(loc([l0,l0,l0,l0,l1,l1,l1,l1],[b0,b1,b1,b0,b2 if b2 is not None else b0,b3 if b3 is not None else b1,b3 if b3 is not None else b1,b2 if b2 is not None else b0],[t0,t0,t1,t1]*2),[[0,1,2,3],[7,6,5,4],[0,4,5,1],[1,5,6,2],[2,6,7,3],[3,7,4,0]],w,sg)
    nb,ntk=(5.6,5.4) if leg else (5.4,4.6); s.add(box(1.5,14,-nb,nb,-ntk,ntk,.8,2,-nb-1.5,nb+1.5),DARK)
    for st in(1,-1): s.add(box(9,fe+1,-7,7,st*2.2,st*4.2,.5,1,-7.4,7.4),DARK)          # the two cheeks that hold the blade
    # ---- armour: two rounded shells, thick at the muscle, slim at the wrist / hock
    a0,a1=(6.5,fe-4.5); sp=a1-a0
    rt=lambda l:np.interp(l,[a0,a0+.3*sp,a0+.6*sp,a1],[9.2,12.4,11.6,8.]) if leg else np.interp(l,[a0,a0+.27*sp,a0+.55*sp,a1],[9.4,12.6,12.,7.8])
    rb=lambda l:np.interp(l,[a0,a0+.3*sp,a0+.6*sp,a1],[8.8,11.6,11.2,8.8]) if leg else np.interp(l,[a0,a0+.27*sp,a0+.55*sp,a1],[9.,12.,12.,9.2])
    la=np.linspace(0,1,7); ph=np.radians(np.linspace(-62,62,8))
    for st in(1,-1):
        O=[];I=[]
        for x in la:
            for p_ in ph:
                rake=2.6*(p_/ph[-1])**2; l=a0+rake+(a1-a0-rake*2)*x; ct,sn=np.cos(p_)**.8,np.sin(p_); O.append(loc(l,rb(l)*sn*1.0,st*rt(l)*ct)[0]); I.append(loc(l,(rb(l)-1.1)*sn,st*(rt(l)-1.1)*ct)[0])
        n1,n2=len(la),len(ph); V=np.vstack([O,I]); o=n1*n2; g=grid(n1,n2,False,False); F=g+[[o+i for i in f[::-1]] for f in g]; F+=[[j,j+1,o+j+1,o+j] for j in range(n2-1)]+[[(n1-1)*n2+j,(n1-1)*n2+j+1,o+(n1-1)*n2+j+1,o+(n1-1)*n2+j] for j in range(n2-1)]+[[i*n2,(i+1)*n2,o+(i+1)*n2,o+i*n2] for i in range(n1-1)]+[[i*n2+n2-1,(i+1)*n2+n2-1,o+(i+1)*n2+n2-1,o+i*n2+n2-1] for i in range(n1-1)]
        s.add(bev(V,F,.3,1,50),STEEL,smooth=45)
        # louvres over the muscle, an orange band near the end
        for q,l in enumerate(np.linspace(a0+.34*sp,a0+.62*sp,4 if not leg else 3)):
            pp=np.radians(np.linspace(-30,30,4)); r0=lambda dl,dh:np.vstack([loc(l+dl,(rb(l)+dh)*np.sin(p_),st*(rt(l)+dh)*np.cos(p_)**.8) for p_ in pp]); V=np.vstack([r0(-.8,-.4),r0(-.8,.15),r0(.7,.75),r0(.8,-.4)]); s.add((V,grid(4,4,True,False)+[[0,4,8,12],[15,11,7,3]]),DARK,smooth=25)
        l=a1-3.6; pp=np.radians(np.linspace(-56,56,7)); r0=lambda dl,dh:np.vstack([loc(l+dl,(rb(l+dl)+dh)*np.sin(p_),st*(rt(l+dl)+dh)*np.cos(p_)**.8) for p_ in pp]); V=np.vstack([r0(-.9,-.3),r0(-.8,.22),r0(.8,.22),r0(.9,-.3)]); s.add((V,grid(4,7,True,False)),ORANGE,smooth=25)
        for l,p_ in((a0+4.2,-44),(a0+4.2,44),(a1-1.6,0)):          # cap screws
            p_=np.radians(p_); e=lambda x:loc(l,(rb(l)+x)*np.sin(p_),st*(rt(l)+x)*np.cos(p_)**.8)[0]; s.add(rod(e(-.4),e(.55),[(0,.95),(.7,.95),(1,.6)],6),DARK)
    # ---- the collar the blade comes out of
    cb,ct=wb(fe)*.98+.9,5.6; f0=[loc(fe,b,t)[0] for b,t in((0,0),(1,0),(0,1))]; f0=(f0[0],f0[1]-f0[0],f0[2]-f0[0]); fT=np.array([np.interp(fe-1.5,L,T[:,q]) for q in range(3)]); fT=nrm(fT-f0[1]*(fT@f0[1])); stiff=lambda l,b,t:f0[0]+np.outer(l-fe,fT)+np.outer(b,f0[1])+np.outer(t,f0[2])          # one stiff frame, also where the leg bends
    ring=lambda l,g:stiff(np.full(8,l),np.array([cb-2.2,cb,cb,cb-2.2,-cb+2.2,-cb,-cb,-cb+2.2])+g*np.sign([1,1,1,1,-1,-1,-1,-1]),np.array([ct,ct-2.4,-ct+2.4,-ct,-ct,-ct+2.4,ct-2.4,ct])+g*np.sign([1,1,-1,-1,-1,-1,1,1]))
    rg=[(fe-5.5,-1.),(fe-4.8,0),(fe-2.4,0),(fe-2.2,-.5),(fe-1.4,-.5),(fe-1.2,0),(fe+1.,0),(fe+1.8,-1.)]; V=np.vstack([ring(l,g) for l,g in rg]); s.add((V,grid(len(rg),8,False,True)+[list(range(8))[::-1],[(len(rg)-1)*8+i for i in range(8)]]),STEEL,smooth=20)
    V=np.vstack([ring(l,-.35) for l in(fe-2.3,fe-1.3)]); s.add((V,grid(2,8,False,True)),ORANGE,smooth=20)
    # ---- hydraulics: rams between the joint and the collar, along both edges
    ram=[(0,.9),(.03,1.75),(.5,1.75),(.53,1.35),(.55,.85),(.97,.85),(1,.85)]
    for sb,ts in(((1,(0,)),(-1,(2.6,-2.6))) if leg else ((1,(0,)),(-1,(0,)))):
        for t in ts:
            a=loc(5.5,sb*(8.6 if leg else 9.),t)[0]; b=stiff(np.array([fe-2.6]),np.array([sb*(cb+.6)]),np.array([t]))[0]; q=np.array([x for x,_ in ram]); s.add(rod(a,a+(b-a)*.56,[(0,.9),(.05,1.75),(.88,1.75),(1,1.3)],10),DARK); s.add(rod(a+(b-a)*.5,b,[(0,.8),(1,.8)],7),HONED); s.add(rod(a+(b-a)*.44,a+(b-a)*.49,[(0,1.95),(1,1.95)],10),ORANGE)
            for p_ in(a,b): s.add(rod(p_-N[0]*1.9,p_+N[0]*1.9,[(0,1.6),(1,1.6)],9),STEEL)
        l0=4.; s.add(box(2.5,8.5,sb*4.,sb*(9.2 if leg else 9.6),-(4.2 if leg else 1.5),(4.2 if leg else 1.5),.4),DARK)          # their bracket
    # ---- hoses across the joint, bending with it
    for x,z,sg in((3.6,1,1),(-3.6,1,1),(0,-1,1)):
        z0=z*(Rf-2.6); A_=np.array([x,tf(.8),z0]); e=loc(11.,(z*6.2 if leg else 0) if leg else x*.9,(x if leg else z*5.))[0]; mid=np.array([x*1.25,.5,z*(Rb+4.2)]); t=np.linspace(0,1,9)[:,None]; Q=(1-t)**2*A_+2*t*(1-t)*(2*mid-.5*(A_+e))+t**2*e; V,F=tube(Q,.95,6); wt=np.r_[np.repeat(sst(.1,.9,t[:,0]),6),0,1]; s.add((V,F),DARK,w=wt,smooth=60)
        s.add(rod(Q[0],Q[1],[(0,1.35),(1,1.35)],7),ORANGE,'U'); s.add(rod(Q[-2],Q[-1],[(0,1.35),(1,1.35)],7),ORANGE,'L')
    return s
def finish(parts):
    """triangles, outward windings, normals: faces meeting under the part's angle share one, weighted by size"""
    OV,ON,OD,OW,OT,OM=[],[],[],[],[],[]; off=0
    for p in parts:
        bm=bmesh.new(); lay=bm.verts.layers.int.new('i'); vs=[bm.verts.new(x) for x in p['v']]
        for i,x in enumerate(vs): x[lay]=i
        for f in p['F']:
            if len(set(f))>2:
                try: bm.faces.new([vs[i] for i in f])
                except ValueError: pass
        bmesh.ops.triangulate(bm,faces=bm.faces[:]); T=np.array([[v[lay] for v in f.verts] for f in bm.faces]); bm.free(); v=p['v']; a=np.linalg.norm(np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]]),axis=1); T=T[a>1e-6]
        p['T']=T
    # outward: make each part's windings agree, then point away from its own middle (by volume for closed parts)
    for p in parts:
        v=p['v']; T=p['T']
        if p.get('keep') is None:
            bm=bmesh.new(); vs=[bm.verts.new(x) for x in p['v']]; ok=[]
            for t in p['T']:
                try: ok.append(bm.faces.new([vs[i] for i in t]))
                except ValueError: pass
            bm.verts.index_update(); bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]); T=np.array([[v.index for v in f.verts] for f in bm.faces]); bm.free(); v=p['v']
        elif not p['keep']: T=T[:,::-1]
        if p.get('out') is not None: q=v[T]; fn=np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]); flip=(fn*(q.mean(1)-p['out'])).sum()<0
        else: flip=False
        if flip: T=T[:,::-1]
        p['T']=T; q=v[T]; fn=np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]); ln=np.linalg.norm(fn,axis=1,keepdims=True); un=fn/np.maximum(ln,1e-9); inc={}
        for i,t in enumerate(T):
            for x in t: inc.setdefault(int(x),[]).append(i)
        cs=math.cos(math.radians(p['smooth'])); cn=np.zeros((len(T),3,3)); ed={}
        for i,t in enumerate(T):
            for c in range(3): ed.setdefault((min(t[c],t[(c+1)%3]),max(t[c],t[(c+1)%3])),[]).append(i)
        soft={}          # neighbours across a soft edge, per corner point
        for (x,y),fs in ed.items():
            for m_ in range(len(fs)):
                for n_ in range(m_):
                    if un[fs[m_]]@un[fs[n_]]>cs: [soft.setdefault((int(q_),fs[u_]),[]).append(fs[w_]) for q_ in(x,y) for u_,w_ in((m_,n_),(n_,m_))]
        for x,fs in inc.items():          # one normal per fan of softly joined faces, weighted by size
            left=set(fs)
            while left:
                g=[left.pop()]; st=list(g)
                while st:
                    for h in soft.get((x,st.pop()),[]):
                        if h in left: left.discard(h); g.append(h); st.append(h)
                nn=nrm(fn[g].sum(0)) if np.linalg.norm(fn[g].sum(0))>1e-9 else un[g[0]]
                for i in g: cn[i,list(T[i]).index(x)]=nn
        key=np.c_[T.ravel(),np.round(cn.reshape(-1,3)*64).astype(int)]; _,ix,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); src=T.ravel()[ix]; OV.append(v[src]); ON.append(cn.reshape(-1,3)[ix]); OD.append(p['d'][src]); OW.append(p['w'][src]); OT.append(inv.reshape(-1,3)+off); OM.append(np.full(len(T),p['m'])); off+=len(ix)
    tot={}; [tot.__setitem__(p.get('m'),tot.get(p.get('m'),0)+len(p['T'])) for p in parts]; print('  by material',tot,'biggest',sorted([len(p['T']) for p in parts])[::-1][:8]); return [np.concatenate(x) for x in(OV,ON,OD,OW,OT,OM)]
if __name__=='__main__':
    R={}
    for nm in('ArmL','ArmR','LegL','LegR','ShoulderL','ShoulderR'):
        a,F,uv=cap(nm); k=Cap(nm); T=np.array([t for f in F for t in([f[:3]] if len(f)==3 else [[f[0],f[1],f[2]],[f[0],f[2],f[3]]])]); fn=np.cross(a[T[:,1]]-a[T[:,0]],a[T[:,2]]-a[T[:,0]])
        if (fn*(a[T].mean(1)-(k.c-k.n*3))).sum()<0: T=T[:,::-1]; fn=-fn
        n=np.zeros_like(a); [np.add.at(n,T[:,i],fn) for i in range(3)]; n/=np.linalg.norm(n,axis=1)[:,None]; R.update({f'Cap{nm}_{x}':y for x,y in dict(v=a,n=n,d=np.zeros_like(a),w=np.ones((len(a),1)),t=T,m=np.zeros(len(T),int),uv=uv).items()}); print('cap',nm,len(T),'triangles')
    for name,two in(('SwordArms',('ArmL','ArmR')),('SwordLegs',('LegL','LegR'))):
        J=[]
        for i,nm in enumerate(two):
            s=build(nm); v,n,d,w,t,m=finish(s.parts); W=np.zeros((len(v),4)); W[:,2*i]=1-w; W[:,2*i+1]=w; J.append((v,n,d,W,t,m)); print(nm,len(t),'triangles')
        o=len(J[0][0]); R.update({f'{name}_{x}':np.concatenate([J[0][i],J[1][i]+(o if x=='t' else 0)]) for i,x in enumerate(('v','n','d','w','t','m'))}); R[name+'_uv']=np.zeros((len(R[name+'_v']),2))
    np.savez('/home/claude/bl/mech.npz',**R)
