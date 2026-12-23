"""The flat (no air at all) shape and the pressed shapes, as one smooth field over model space (cm; x left, y up, z forward).
Each part has a centre line, a direction it collapses in and how far; near parts blend. The same numbers live in BasaultusAir.cs."""
import numpy as np
#        name        from                 to                  radius collapse-axis  keep  widen
SEG=[('torso',     (0,146,0),           (0,205,2),           34, (0,0,1), .13, 1.14),
     ('hips',      (0,118,2),           (0,146,0),           34, (0,0,1), .15, 1.10),
     ('neck',      (0,212,-6),          (0,226,-2),          15, (0,0,1), .30, 1.05),
     ('head',      (0,232,-8),          (0,229,40),          17, (1,0,0), .30, 1.10),
     ('armL',      (52,198,-3),         (150,197,-2),        20, (0,0,1), .14, 1.22),
     ('handL',     (156,197,0),         (190,196,0),         12, (0,1,0), .30, 1.10),
     ('thighL',    (28,124,4),          (36,94,26),          27, (0,0,1), .14, 1.12),
     ('shinL',     (37,80,36),          (38,54,-36),         15, (1,0,0), .16, 1.12),
     ('footL',     (38,47,-42),         (39,14,18),          19, (1,0,0), .16, 1.10),
     ('toesL',     (40,4,24),           (42,4,58),           15, (0,1,0), .20, 1.05),
     ('tail1',     (0,113,-46),         (0,116,-160),        36, (0,1,0), .13, 1.18),
     ('tail2',     (0,116,-160),        (0,113,-466),        28, (0,1,0), .13, 1.22)]
def mirror(s):
    f=lambda p:(-p[0],p[1],p[2]); return (s[0][:-1]+'R',f(s[1]),f(s[2]))+s[3:]
SEG=SEG+[mirror(s) for s in SEG if s[0].endswith('L')]
def parts(p,tau=.16):
    """distance to every centre line in radii -> smooth shares"""
    p=np.asarray(p,float); D=np.zeros((len(p),len(SEG))); C=np.zeros((len(p),len(SEG),3))
    for i,(n,a,b,r,ax,k,w) in enumerate(SEG):
        a,b=np.array(a,float),np.array(b,float); ab=b-a; t=((p-a)@ab/(ab@ab)); tc=np.clip(t,0,1); c=a+tc[:,None]*ab; D[:,i]=np.linalg.norm(p-c,axis=1)/r; C[:,i]=a+np.clip(t,-.25,1.25)[:,None]*ab
    e=np.exp(-(D-D.min(1,keepdims=True))/tau); return e/e.sum(1,keepdims=True),C
def crease(p):
    """slow waves both skins share, so the sheet looks crumpled without folding through itself"""
    x,y,z=p.T; return 1.5*np.sin(y*.115+x*.05+1.3*np.sin(z*.04))+1.1*np.sin(x*.13-y*.06+z*.09)+.8*np.sin(y*.27+z*.21-x*.17)
def flat(p):
    S,C=parts(p); out=np.zeros_like(p)
    cr=crease(p)
    for i,(n,a,b,r,ax,k,w) in enumerate(SEG):
        a,b,ax=np.array(a,float),np.array(b,float),np.array(ax,float); d=(b-a)/np.linalg.norm(b-a); ax=ax-d*(ax@d); ax/=np.linalg.norm(ax); m=np.cross(ax,d); q=p-C[:,i]; u=q@ax; s=q@m
        out+=S[:,[i]]*(((k-1)*u+cr*(0 if n[:4] in('foot','toes') else 1))[:,None]*ax+((w-1)*s)[:,None]*m)
    y=p[:,1]+out[:,1]; low=y<.6; out[low,1]=.6-p[low,1]                       # never through the floor
    return out
def soft(u,keep,knee):
    """0 below the knee, then squeezed to `keep` of the way"""
    e=np.maximum(u-knee,0.); return -(1-keep)*e*e/(e+6.)
PRESS={'torso':1.,'hips':1.,'thighL':.9,'thighR':.9,'shinL':.5,'shinR':.5,'armL':.0,'armR':.0}
def press(p,side):
    """side +1: something flat against his front, -1: against his back. The skin gives way and swells out to the sides"""
    S,C=parts(p); out=np.zeros_like(p)
    for i,(n,*_) in enumerate(SEG):
        g=PRESS.get(n,0.)
        if g==0: continue
        q=p-C[:,i]; u=q[:,2]*side; dz=soft(u,.42,8.)*g; near=np.exp(-(u/34.)**2)*g
        out+=S[:,[i]]*np.stack([q[:,0]*.13*near,q[:,1]*0+np.sign(q[:,1])*0,dz*side],1)
    return out
def seat(p):
    """sitting or lying on the backs of the thighs: they and the bottom flatten and spread"""
    S,C=parts(p); out=np.zeros_like(p)
    for i,(n,*_) in enumerate(SEG):
        if n[:5] not in('thigh','hips'): continue
        q=p-C[:,i]; u=-q[:,2]; near=np.exp(-((u-6)/26.)**2); out+=S[:,[i]]*np.stack([q[:,0]*.16*near,0*u,-soft(u,.4,5.)],1)
        if n=='hips': dn=np.maximum(128-p[:,1],0)*(p[:,2]<20); out[:,1]+=S[:,i]*dn*.35
    return out
def slosh(p,up):
    """air swaying: up = into the chest and shoulders, down = into the belly, hips and thighs"""
    S,C=parts(p); out=np.zeros_like(p); y=p[:,1]
    hi=np.exp(-((y-192)/24.)**2); lo=np.exp(-((y-128)/30.)**2); g=(.075*hi-.055*lo) if up else (.085*lo-.05*hi)
    for i,(n,*_) in enumerate(SEG):
        if n[:4] not in('tors','hips','thig','armL','armR'): continue
        q=p-C[:,i]; k=.5 if n[:3]=='arm' else 1.; w=S[:,i]*k*g; out[:,0]+=w*(q[:,0] if n[:3]!='arm' else 0); out[:,2]+=w*q[:,2]*1.25; out[:,1]+=w*(q[:,1] if n[:3]=='arm' else 0)
        if n in('torso','hips'): out[:,1]+=S[:,i]*(1.6 if up else -2.2)*np.exp(-((y-165)/34.)**2)*np.clip(p[:,2]/30.,0,1)
    return out
SHAPES={'Flat':flat,'PressFront':lambda p:press(p,1),'PressBack':lambda p:press(p,-1),'PressSeat':seat,'SloshDown':lambda p:slosh(p,False),'SloshUp':lambda p:slosh(p,True)}
if __name__=='__main__':
    Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); v,F=Z['v'].astype(float),Z['F']; vi=Z['vi'].astype(float); O={}
    n0=np.cross(v[F[:,1]]-v[F[:,0]],v[F[:,2]]-v[F[:,0]])
    for n,f in SHAPES.items():
        d=f(v); O[n]=d; q=v+d; m=np.cross(q[F[:,1]]-q[F[:,0]],q[F[:,2]]-q[F[:,0]]); print('%-10s moved %5d, most %.1f cm, folded triangles %d'%(n,(np.linalg.norm(d,axis=1)>.05).sum(),np.linalg.norm(d,axis=1).max(),((m*n0).sum(1)<-1e-3).sum()))
    np.savez('/tmp/shapes.npz',**O)
