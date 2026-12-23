import sys,bpy,numpy as np; sys.path.insert(0,'/home/claude/bl'); from bl import *
from mathutils import Vector
dirs=[(a,e) for e in(-50,-15,15,50) for a in range(0,360,45)]+[(0,89),(0,-89)]
f,out=sys.argv[sys.argv.index('--')+1:][:2]; Z=np.load(f,allow_pickle=True); F=Z['F']
m=bpy.data.materials.new('g')
def glow():
    m=bpy.data.materials.new('g'); m.use_nodes=True; t=m.node_tree; t.nodes.clear(); o=t.nodes.new('ShaderNodeOutputMaterial'); e=t.nodes.new('ShaderNodeEmission'); g=t.nodes.new('ShaderNodeNewGeometry'); x=t.nodes.new('ShaderNodeMixRGB'); a=t.nodes.new('ShaderNodeVertexColor'); a.layer_name='bfid'; x.inputs[1].default_value=(0,0,0,1); t.links.new(a.outputs[0],x.inputs[2]); t.links.new(g.outputs['Backfacing'],x.inputs[0]); t.links.new(x.outputs[0],e.inputs[0]); t.links.new(e.outputs[0],o.inputs[0]); return m
for k in('v','vi'):
    reset(); world(0); ob=mesh('b',Z[k],F,[glow()],smooth=False); me=ob.data; ids=np.arange(len(F))+1; c=np.stack([ids&255,(ids>>8)&255,ids>>16,np.full(len(F),255)],1)/255.; at=me.color_attributes.new(name='bfid',type='FLOAT_COLOR',domain='CORNER'); at.data.foreach_set('color',np.repeat(c,3,0).astype(np.float32).ravel())
    s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=1; s.cycles.use_denoising=False; s.cycles.max_bounces=0; s.view_settings.view_transform='Raw'; s.render.resolution_x=2600; s.render.resolution_y=1700; s.render.image_settings.file_format='OPEN_EXR'; s.render.image_settings.color_depth='32'; s.cycles.pixel_filter_type='BOX'; s.cycles.filter_width=.01
    cd=bpy.data.cameras.new('c'); cd.type='ORTHO'; c=bpy.data.objects.new('c',cd); s.collection.objects.link(c); s.camera=c; bb=np.array([ob.matrix_world@v.co for v in me.vertices]); mid=Vector((bb.min(0)+bb.max(0))/2); size=float((bb.max(0)-bb.min(0)).max()); cd.ortho_scale=size*1.05; cd.clip_end=size*10; cd.clip_start=size*.01; tot={}
    for i,(a,e) in enumerate(dirs):
        a,e=np.radians(a),np.radians(e); d=Vector((np.sin(a)*np.cos(e),-np.cos(a)*np.cos(e),np.sin(e))); c.location=mid+d*size*3; c.rotation_euler=d.to_track_quat('Z','Y').to_euler(); s.render.filepath=f'/tmp/holes/id.exr'; bpy.ops.render.render(write_still=True); im=bpy.data.images.load('/tmp/holes/id.exr',check_existing=False); im.colorspace_settings.name='Non-Color'; p=np.empty(len(im.pixels),np.float32); im.pixels.foreach_get(p); p=np.round(p.reshape(-1,4)[:,:3]*255).astype(int); bpy.data.images.remove(im); q=p[:,0]+(p[:,1]<<8)+(p[:,2]<<16); u,n=np.unique(q[q>0],return_counts=True)
        for x,y in zip(u,n): t=tot.setdefault(int(x)-1,[0,0]); t[0]+=int(y); t[1]+=1
    np.save(f'{out}_{k}.npy',np.array([[a,*b] for a,b in tot.items()]))
print('IDSDONE')
