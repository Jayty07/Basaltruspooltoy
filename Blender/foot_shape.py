"""Target foot (model cm, left; mirror x for the right): one rounded balloon foot, three plump toes, three smooth curved claws."""
import numpy as np
def smin(a,b,k):
    if k<=0: return np.minimum(a,b)
    h=np.clip(.5+.5*(b-a)/k,0,1); return b*(1-h)+a*h-k*h*(1-h)
def ell(p,c,r):
    q=(p-np.array(c,float))/np.array(r,float); k0=np.linalg.norm(q,axis=-1); k1=np.linalg.norm(q/np.array(r,float),axis=-1); return np.where(k0<1e-6,-min(r),k0*(k0-1)/np.maximum(k1,1e-9))
def cone(p,a,b,ra,rb):
    a=np.array(a,float);b=np.array(b,float);d=b-a;L=np.linalg.norm(d);d/=L; q=p-a; s=(ra-rb)/L; c=np.sqrt(max(1-s*s,1e-9)); y=q@d; x=np.linalg.norm(q-y[...,None]*d,axis=-1); k=y+x*(s/c)    # round cone
    t=np.clip((y*c+x*s)/(L*c)*1.0,0,1) if False else np.clip((y+x*s/c)/L,0,1); return np.linalg.norm(q-(t*L)[...,None]*d,axis=-1)-(ra+(rb-ra)*t)
class Foot:
    def __init__(s,g=0.0):
        """g = 0 rest, 1 fully inflated"""
        s.g=g; G=lambda a,b:a+(b-a)*g
        s.floor=G(0.0,-2.6)
        s.toes=[dict(a=(25.8,G(13.5,14),12),ra=G(11.6,14.8),b=(16.2,G(11.0,11.6),G(34.5,36.0)),rb=G(11.2,13.9)),
                dict(a=(41.5,G(14.6,15.5),14),ra=G(12.4,14.8),b=(42.6,G(12.2,12.7),G(41.0,42.5)),rb=G(12.2,14.6)),
                dict(a=(57.6,G(13.5,14),11),ra=G(11.6,14.8),b=(68.0,G(11.0,11.6),G(32.0,33.5)),rb=G(11.2,13.9))]
        dirs=[(-.20,0,1),(.02,0,1),(.24,0,1)]; s.claws=[]
        for t,d in zip(s.toes,dirs):
            d=np.array(d)/np.linalg.norm(d); b=np.array(t['b'],float); r=t['rb']; P=[]
            for u in np.linspace(0,1,9): P.append((b+d*(r*.42+u*(r*.60+9.0))+np.array([0,1.2+2.0*np.sin(np.pi*u*.8)-6.0*u**2,0]),r*.56*(1-u)**.70+1.6))
            s.claws.append(P)
    def toe(s,p,i): t=s.toes[i]; return cone(p,t['a'],t['b'],t['ra'],t['rb'])
    def claw(s,p,i):
        P=s.claws[i]; f=np.full(p.shape[:-1],1e9)
        for (a,ra),(b,rb) in zip(P[:-1],P[1:]): f=np.minimum(f,cone(p,a,b,ra,rb))
        return f
    def body(s,p):
        g=s.g; G=lambda a,b:a+(b-a)*g
        f=ell(p,(39.0,G(18,17.5),G(-8,-9)),(G(24,34.5),G(21,24.5),G(23.5,34))); f=smin(f,ell(p,(41.3,G(15.0,16.5),9),(G(30.5,36),G(17.0,20.5),G(24,28))),9)
        q=p.copy(); zc,kz=G(-8.5,-6),G(1.08,1.12); q[...,2]=(q[...,2]-zc)/kz
        f=smin(f,cone(q,(38.7,20,0),(38.4,46,0),G(20.4,30),G(20.6,32)),9); return f
    def flat(s,f,p,k=3.5): h=s.floor-p[...,1]; return -smin(-f,-h,k)
    def skin(s,p):
        """everything but the claws"""
        t=[s.toe(p,i) for i in range(3)]; tt=smin(smin(t[0],t[1],1.2),t[2],1.2); return s.flat(smin(s.body(p),tt,4.0),p)
    def claws_all(s,p): return s.flat(np.minimum(np.minimum(s.claw(p,0),s.claw(p,1)),s.claw(p,2)),p,1.5)
if __name__=='__main__':
    from skimage import measure
    out={}
    for n,g in(('r',0.),('i',1.)):
        F=Foot(g); ax=[np.arange(-2,86,1.),np.arange(-6,44,1.),np.arange(-46,76,1.)]; P=np.stack(np.meshgrid(*ax,indexing='ij'),-1)
        for m,f in(('skin',F.skin(P)),('claw',F.claws_all(P))): v,t,_,_=measure.marching_cubes(f,0); out[f'{n}_{m}_v']=v+np.array([-2,-6,-46.]); out[f'{n}_{m}_f']=t[:,::-1]
        s=out[f'{n}_skin_v']; c=out[f'{n}_claw_v']; print(n,'skin',s.min(0).round(),s.max(0).round(),'claw',c.min(0).round(),c.max(0).round())
    np.savez('foot_target.npz',**out)
