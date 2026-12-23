"""Resonite's DynamicBoneChain simulation (FrooxEngine 2026.12.17, one chain, no collisions) on Basaultus' real bones at 5 m tall:
used to choose the spring values in Editor/BasaultusResonite.cs (BoneFeel). Run: python3 tools/jiggle_sim.py"""
import numpy as np, ctypes, json, re, os, subprocess, tempfile
here=os.path.dirname(os.path.abspath(__file__)); so=os.path.join(tempfile.gettempdir(),'jiggle_sim.so')
subprocess.run(['gcc','-O3','-shared','-fPIC','-o',so,os.path.join(here,'jiggle_sim.c'),'-lm'],check=True); lib=ctypes.CDLL(so); DP=ctypes.POINTER(ctypes.c_double)
def P(x): return x.ctypes.data_as(DP)
def run(root,yaw,pitch,seg,p,dt):
    root=np.ascontiguousarray(root,float); yaw=np.ascontiguousarray(yaw,float); pitch=np.ascontiguousarray(pitch,float); seg=np.ascontiguousarray(seg,float); f,n=len(root),len(seg); o=np.zeros((f,n)); t=np.zeros((f,3))
    lib.run(f,ctypes.c_double(dt),P(root),P(yaw),P(pitch),n,P(seg),*[ctypes.c_double(p[k]) for k in('In','IF','D','k','S','g')],P(o),P(t)); return o,t
W=5/2.81                                              # model m -> world m at 5 m tall
def motion(kind,dt,T=14):
    t=np.arange(0,T,dt); r=np.zeros((len(t),3)); y=np.zeros(len(t)); x=np.zeros(len(t)); ss=lambda u:np.clip(u,0,1)**2*(3-2*np.clip(u,0,1))
    if kind=='stop':  v=5*ss((t-.5)/.2)*(1-ss((t-2)/.2)); r[:,2]=np.cumsum(v)*dt; t0=2.2
    if kind=='jump':
        v0=5.; g=9.81; air=2*v0/g; u=t-.5; r[:,1]=np.where((u>0)&(u<air),v0*u-g*u*u/2,0); t0=.5+air
    if kind=='turn':  y=np.radians(90)*ss((t-.5)/.35); t0=.85
    if kind=='bob':   e=ss((t-.5)/.3)*(1-ss((t-3.5)/.3)); r[:,1]=.05*np.sin(2*np.pi*1.8*t)*e; t0=3.8
    if kind=='nod':   x=np.radians(20)*np.sin(2*np.pi*1.2*(t-.5))*((t>.5)&(t<1.333)); t0=1.333
    return t,r,y,x,t0
sk={'spine.017': [[-0.00925, -0.14206, 2.27838]], 'spine.017_end': [[-0.00925, -0.46906, 2.30696]], 'breast.L': [[0.17455, -0.2677, 1.80017]], 'breast.L_end': [[0.25339, -0.48501, 1.80017]], 'breast.L.001': [[-0.23243, -0.24113, 1.80216]], 'breast.L.001_end': [[-0.31126, -0.45844, 1.80216]], 'spine.006': [[-0.00925, 0.29316, 1.06771]], 'spine.007': [[-0.00925, 0.69517, 1.06771]], 'spine.008': [[-0.00925, 1.09192, 1.06771]], 'spine.009': [[-0.00925, 1.46916, 1.06771]], 'spine.010': [[-0.00925, 1.82677, 1.06771]], 'spine.011': [[-0.00925, 2.20769, 1.06771]], 'spine.012': [[-0.00925, 2.59879, 1.06771]], 'spine.013': [[-0.00925, 2.97679, 1.06771]], 'spine.014': [[-0.00925, 3.38157, 1.06771]], 'spine.015': [[-0.00925, 3.76668, 1.06771]], 'spine.016': [[-0.00925, 4.13533, 1.06771]], 'spine.016_end': [[-0.00925, 4.51091, 1.06771]]}     # rest positions, model metres (x left, y back, z up)
H=lambda n:np.array([sk[n][0][0],sk[n][0][2],-sk[n][0][1]])      # y up, z forward
pec=(H('breast.L_end')-H('breast.L'))[None]*W; tail=[f'spine.{i:03d}' for i in range(6,17)]+['spine.016_end']; tail=np.diff([H(b) for b in tail],axis=0)*W
src=open(os.path.join(here,'../Assets/Basaultus/Editor/BasaultusJiggleData.cs')).read()
vec=lambda q:np.array([[float(a) for a in m] for m in re.findall(r'new Vector3\((-?[\d.]+)f, (-?[\d.]+)f, (-?[\d.]+)f\)',q)])
mus={m[0]:(vec(m[2])[1]-vec(m[2])[0])[None]*.01*W for m in re.findall(r'JiggleMuscle \{ name = "(\w+)", bone = "([\w.]+)", (.*?radius)',src)}
h=re.search(r'name = "HornL".*?path = new\[\] \{(.*?)\},',src,re.S)[1]; h=vec(h)[4:]; arc=np.r_[0,np.cumsum(np.linalg.norm(np.diff(h,axis=0),axis=1))]
horn=np.diff(np.stack([np.interp(np.linspace(0,arc[-1],6),arc,h[:,i]) for i in range(3)],1),axis=0)*.01*W
def report(name,seg,p,kinds=('stop','jump','turn','bob'),dt=1/72,seglist=None):
    for k in kinds:
        t,r,y,x,t0=motion(k,dt); o,tp=run(r,y,x,seg,p,dt); e=tp; rest=e[-1]; w=np.linalg.norm(e-0*rest,axis=1); a=o[:,-1]; ln=np.linalg.norm(seg,axis=1).sum()
        dev=np.linalg.norm(e-rest,axis=1); aft=t>=t0; pk=dev.max(); th=.1*dev[aft].max(); last=t[np.where(dev>th)[0][-1]]-t0 if pk>1e-6 else 0
        ax=np.argmax(np.ptp(e[aft],axis=0)); q=e[aft][:,ax]-rest[ax]; q=q[:max(3,int(last/dt))]; z=np.sum(np.diff(np.sign(q))!=0)
        print(f'{name:9s}{k:5s} peak {pk*100:6.1f} cm ({np.degrees(np.arcsin(min(1,pk/ln))):4.0f} deg)  max seg angle {o.max():5.0f}  after it ends: {z/2:4.1f} bounces over {last:4.1f} s, {z/2/max(last,.01):4.1f} Hz   resting lean {np.linalg.norm(rest)*100:5.1f} cm / {a[-1]:3.0f} deg')
if __name__=='__main__':
    print('lengths (world cm): pec',np.linalg.norm(pec)*100,'tail seg',np.linalg.norm(tail,axis=1).round(2)[:3],'horn seg',np.linalg.norm(horn,axis=1).round(3),{k:round(float(np.linalg.norm(v))*100) for k,v in mus.items() if k.endswith('L')})
    def F(hz,damping,swing,carry,lean,seg):              # the same formulas as BoneFeel
        k=(2*np.pi*hz)**2; D=2*damping*2*np.pi*hz; ln=np.linalg.norm(seg,axis=1).mean()
        return dict(In=carry,IF=D*(1-carry),D=D,k=k,S=1-np.sin(np.radians(swing)/2),g=min(9.81,k*ln*np.tan(np.radians(lean))))
    print('\nVRChat-style 0..1 numbers: no spring, parts hang or drift')
    report('pec',pec,dict(In=.25,IF=1,D=.12,k=.15,S=.12,g=9.81)); report('horn',horn,dict(In=.2,IF=1,D=.035,k=.04,S=.06,g=0),('stop','turn','nod'))
    print('\nin use')
    report('pec',pec,F(1.9,.075,28,.2,6,pec)); report('muscle',mus['QuadL'],F(2.5,.085,24,.2,4,mus['QuadL']))
    report('horn',horn,F(1.305,.1705,20,.3,0,horn),('stop','turn','nod','bob')); report('tail',tail,F(.9,.3,22,.3,6,tail))
