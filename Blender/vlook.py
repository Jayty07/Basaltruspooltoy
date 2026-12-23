"""glossy preview of the new vinyl. blender -b -P vlook.py -- prefix infl wrinkle(0..2) x,y,z,yaw,pitch,h ...   env NRM, SIZE, SAMPLES, OLD=1 (today's look)"""
import sys,shutil,os; sys.path.insert(0,'/home/claude/bl'); from bl import *
from stand import *
a=sys.argv[sys.argv.index('--')+1:]; infl=int(a[1]); wk=float(a[2]); Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); O=np.load('/home/claude/work/digi/before_seams.npz',allow_pickle=True); BN=[str(b) for b in Z['BN']]; F=Z['F'][:53887]; W=Z['W'].astype(float); ST=bones(True); old=os.environ.get('OLD'); src=O if old else Z; X=skin((src['vi'] if infl else src['v']).astype(float),W,BN,ST); reset(); world(.22)
def box_(loc,at_,sx,sy,e):
    l=bpy.data.lights.new('s','AREA'); l.shape='RECTANGLE'; l.size=sx; l.size_y=sy; l.energy=e; q=bpy.data.objects.new('s',l); q.location=to_b(loc); q.rotation_euler=(Vector(to_b(at_))-Vector(to_b(loc))).to_track_quat('-Z','Y').to_euler(); bpy.context.scene.collection.objects.link(q)
for k in(-1,1): box_((k*420,330,260),(0,120,-40),34,8,13000); box_((k*470,120,-330),(0,110,-150),34,7,11000)
box_((0,560,-40),(0,100,-60),16,46,13000); box_((60,260,620),(0,120,0),20,20,8000)
o=mesh('b',X,F,[],O['uv'][:53887].reshape(-1,2)); me=o.data; l=me.uv_layers.new(name='New'); l.data.foreach_set('uv',np.load('/home/claude/bl/keep/uv_new.npy')[:53887].reshape(-1,2).astype(np.float32).ravel()); m=bpy.data.materials.new('v'); m.use_nodes=True; t=m.node_tree; b=t.nodes['Principled BSDF']; me.materials.append(m)
def img(p,uvn,nc=False):
    i=t.nodes.new('ShaderNodeTexImage'); i.image=bpy.data.images.load(p); u=t.nodes.new('ShaderNodeUVMap'); u.uv_map=uvn; t.links.new(u.outputs[0],i.inputs[0]); 
    if nc: i.image.colorspace_settings.name='Non-Color'
    return i
T='/home/claude/basaltruspooltoy/Assets/Basaultus/Textures/Basaultus_'; c=img(os.environ.get('BASE',T+'BaseColor.png'),os.environ.get('BUV','UVMap')); t.links.new(c.outputs[0],b.inputs['Base Color']); b.inputs['Roughness'].default_value=.2; b.inputs['Coat Weight'].default_value=.6; b.inputs['Coat Roughness'].default_value=.05
def nm(p,s,uvn,prev=None): i=img(p,uvn,True); n=t.nodes.new('ShaderNodeNormalMap'); n.uv_map=uvn; n.inputs[0].default_value=s; t.links.new(i.outputs[0],n.inputs[1]); return n
if old: n=nm(T+'Normal.png',1,'UVMap'); t.links.new(n.outputs[0],b.inputs['Normal'])
else:
    n=nm('/tmp/vn_weld.png',1,'New'); 
    if wk>0:
        k=nm('/tmp/vn_wrk.png',wk,'New'); g=t.nodes.new('ShaderNodeNewGeometry'); s=t.nodes.new('ShaderNodeVectorMath'); s.operation='SUBTRACT'; ad=t.nodes.new('ShaderNodeVectorMath'); ad.operation='ADD'; t.links.new(k.outputs[0],s.inputs[0]); t.links.new(g.outputs['Normal'],s.inputs[1]); t.links.new(n.outputs[0],ad.inputs[0]); t.links.new(s.outputs[0],ad.inputs[1]); no=t.nodes.new('ShaderNodeVectorMath'); no.operation='NORMALIZE'; t.links.new(ad.outputs[0],no.inputs[0]); n=no
    t.links.new(n.outputs[0],b.inputs['Normal']); t.links.new(n.outputs[0],b.inputs['Coat Normal'])
if os.environ.get('FLOOR','1')=='1': bpy.ops.mesh.primitive_plane_add(size=400,location=(0,0,0)); bpy.context.object.data.materials.append(mat('g',(.8,.8,.82),.6))
R_=int(os.environ.get('SIZE','700')); S_=int(os.environ.get('SAMPLES','14'))
for i,s in enumerate(a[3:]): x,y,z,yaw,p,h=map(float,s.split(',')); shot('/tmp/vl.png',(x,y,z),yaw,p,h,(R_,R_),S_); shutil.copy('/tmp/vl.png',f'{a[0]}{i}.png')
