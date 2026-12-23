"""How the vinyl is held at a plate: f = 1 at the plate, 0 far from it (same maths as CinchHold in BasaultusPortals.cs)"""
import numpy as np
from stand import *
REACH={'Leg':24.,'Arm':17.,'Sho':20.}; UPS={'Leg':7.,'Arm':6.5,'Sho':6.}
def hold(p,nm,C):
    c,n,o=C[nm+'_c'],C[nm+'_n'],C[nm+'_r']; k=nm[:3]; a=np.cross(n,[0,0,1.] if abs(n[2])<.9 else [0,1.,0]); a/=np.linalg.norm(a); b=np.cross(n,a); q=p-c; h=q@n; x,y=q@a,q@b; r=np.hypot(x,y); g=-np.pi+2*np.pi*(np.arange(48)+.5)/48; R=np.interp(np.arctan2(y,x),np.r_[g-2*np.pi,g,g+2*np.pi],np.tile(o,3))
    d=np.hypot(np.maximum(0,-UPS[k]-2.-h),.8*np.maximum(0,r-R-3)); s=lambda e:(lambda t:1-t*t*(3-2*t))(np.clip(d/e,0,1)); f,fn=s(REACH[k]),s(REACH[k]*1.5)
    if k=='Leg': t=np.clip((p[:,0]*np.sign(c[0])+5)/10,0,1); t=t*t*(3-2*t); f,fn=f*t,fn*t
    return f,fn,n
def cinched(v,vi,limbs,C):
    D=vi-v; out=vi.copy()
    for nm in limbs: f,fn,n=hold(v,nm,C); dn=(D@n)[:,None]*n; out-=(D-dn)*f[:,None]+dn*fn[:,None]
    return out
