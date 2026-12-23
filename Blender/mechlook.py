"""the parts on the body in the standing pose: blender -b -P mechlook.py -- prefix infl(0/1) mode(sword|cap) x,y,z,yaw,pitch,height ..."""
import sys,shutil,os; sys.path.insert(0,'/home/claude/bl'); from bl import *
from stand import *
a=sys.argv[sys.argv.index('--')+1:]; infl=int(a[1]); mode=a[2]; M=np.load('mech.npz'); Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); BN=[str(b) for b in Z['BN']]; ST=bones(True); C=np.load('cuts.npz')
if os.environ.get('POSE'):
    e,k_,h=map(float,os.environ['POSE'].split(','))
    def turn(b,ax,g):
        ax=np.array(ax,float); g=np.radians(g); K_=np.array([[0,-ax[2],ax[1]],[ax[2],0,-ax[0]],[-ax[1],ax[0],0]]); R=np.eye(3)+np.sin(g)*K_+(1-np.cos(g))*K_@K_; p=(ST[b]@np.r_[BP[b],1])[:3]; X=np.eye(4); X[:3,:3]=R; X[:3,3]=p-R@p
        def down(q): return [q]+[x for z in BP if PAR.get(z)==q for x in down(z)]
        for q in down(b): ST[q]=X@ST[q]
    turn('forearm.L',(0,1,0),-e); turn('forearm.L.001',(0,1,0),e); turn('thigh.L',(1,0,0),-h); turn('shin.L',(1,0,0),k_)
W=Z['W'].astype(float); F=Z['F'][:53887]; uv=Z['uv'][:53887]; V=(Z['vi'] if infl else Z['v']).astype(float)
def under(b): return [b]+[x for k in BP if PAR.get(k)==b for x in under(k)]
BONE={'LegL':'thigh.L','LegR':'thigh.R','ArmL':'upper_arm.L','ArmR':'upper_arm.L.001'}; d=np.full(len(V),-9.)
for nm,b in BONE.items(): w=W[:,[BN.index(x) for x in under(b) if x in BN]].sum(1)>.5; d[w]=((Z['v']-C[nm+'_c'])@C[nm+'_n'])[w]
if infl: from cinch import cinched; V=cinched(Z['v'].astype(float),Z['vi'].astype(float),list(BONE),C)          # the plates stay as they are, the balloon is held at them
reset(); world(.8); lights(); body=mat('a',(.16,.17,.19),.2,0,.6,'/home/claude/work/new/tex/Basaultus_BaseColor.png'); mesh('body',skin(V,W,BN,ST),F[(d[F]<0).all(1)],[body],uv[(d[F]<0).all(1)].reshape(-1,2))
MS=[mat('steel',(.42,.43,.47),.22,.85),mat('dark',(.045,.045,.05),.32,.5),mat('or',(.85,.13,.005),.3,0,.5),mat('blade',(.72,.74,.78),.12,1.),mat('honed',(.95,.96,1.),.05,1.)]
def back(m):
    if not os.environ.get('BACK'): return
    n=m.node_tree.nodes; L=m.node_tree.links; o=[x for x in n if x.type=='OUTPUT_MATERIAL'][0]; g=n.new('ShaderNodeNewGeometry'); e=n.new('ShaderNodeEmission'); e.inputs[0].default_value=(1,0,0,1); x=n.new('ShaderNodeMixShader'); L.new(g.outputs['Backfacing'],x.inputs[0]); L.new(n['Principled BSDF'].outputs[0],x.inputs[1]); L.new(e.outputs[0],x.inputs[2]); L.new(x.outputs[0],o.inputs[0])
[back(m) for m in MS]
plate=mat('plate',(.42,.43,.47),.16,.85,0,'/tmp/plate_tint.png') if os.path.exists('/tmp/plate_tint.png') else MS[0]; back(plate) if plate is not MS[0] else None
def put(n,bones_,mats,ang=True):
    v=M[n+'_v']; X=skin(v,M[n+'_w'],bones_,ST); B=blend(M[n+'_w'],bones_,ST)[:,:3,:3]; nn=np.einsum('vij,vj->vi',B,M[n+'_n']); t=M[n+'_t']; o=mesh(n,X,t,mats,M[n+'_uv'][t].reshape(-1,2),True,M[n+'_m']); nn/=np.linalg.norm(nn,axis=1)[:,None]; o.data.use_auto_smooth=True; o.data.normals_split_custom_set_from_vertices(np.stack([nn[:,0],-nn[:,2],nn[:,1]],1).tolist())
for nm,b in BONE.items(): put('Cap'+nm,[b],[plate])
if mode=='sword': put('SwordArms',['upper_arm.L','forearm.L','upper_arm.L.001','forearm.L.001'],MS); put('SwordLegs',['thigh.L','shin.L','thigh.R','shin.R'],MS)
if os.environ.get('FLOOR','1')=='1': bpy.ops.mesh.primitive_plane_add(size=400,location=(0,0,0)); bpy.context.object.data.materials.append(mat('g',(.8,.8,.82),.6))
R_=int(os.environ.get('SIZE','620')); S_=int(os.environ.get('SAMPLES','8'))
for i,s in enumerate(a[3:]): x,y,z,yaw,p,h=map(float,s.split(',')); shot('/tmp/ml.png',(x,y,z),yaw,p,h,(R_,R_),S_); shutil.copy('/tmp/ml.png',f'{a[0]}{i}.png')
