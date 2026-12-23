"""renders a dump of the built avatar: blender -b -P dumplook.py -- file.bin prefix  x,y,z,yaw,pitch,height ..."""
import sys,struct; sys.path.insert(0,'/home/claude/bl'); from bl import *
import shutil
a=sys.argv[sys.argv.index('--')+1:]; b=open(a[0],'rb').read(); p=0
def rd(f):
    global p; r=struct.unpack_from('<'+f,b,p); p+=struct.calcsize('<'+f); return r if len(r)>1 else r[0]
def st():
    global p; n=0;s=0
    while 1:
        c=b[p]; p+=1; n|=(c&127)<<s; s+=7
        if c<128: break
    r=b[p:p+n].decode(); p+=n; return r
reset(); world(.8); lights(); T={'Basaultus_BaseColor':'/home/claude/work/new/tex/Basaultus_BaseColor.png'}; TX='/home/claude/basaltruspooltoy/Assets/Basaultus/Textures/'; M={}
import os
skip=set(os.environ.get('SKIP','').split(','))
def flat(name,file,scale=(1,1),off=(0,0),alpha=False):
    m=bpy.data.materials.new(name); m.use_nodes=True; n=m.node_tree.nodes; n.clear(); L=m.node_tree.links; o=n.new('ShaderNodeOutputMaterial'); e=n.new('ShaderNodeEmission'); t=n.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(file); c=n.new('ShaderNodeMapping'); u=n.new('ShaderNodeUVMap'); c.inputs['Scale'].default_value=(*scale,1); c.inputs['Location'].default_value=(*off,0); L.new(u.outputs[0],c.inputs[0]); L.new(c.outputs[0],t.inputs[0]); L.new(t.outputs[0],e.inputs[0]); L.new(e.outputs[0],o.inputs[0]); return m
for _ in range(rd('i')):
    n=st(); nv=rd('i'); V=np.frombuffer(b,'<f4',nv*3,p).reshape(-1,3); p+=nv*12; U=np.frombuffer(b,'<f4',nv*2,p).reshape(-1,2); p+=nv*8
    for k in range(rd('i')):
        mn=st(); tx=st(); c=rd('3f'); nt=rd('i'); F=np.frombuffer(b,'<i4',nt,p).reshape(-1,3)[:,[0,2,1]]; p+=nt*4
        if n in skip or not len(F) or n in('BAS_EyeViewHead',) : continue
        if mn not in M:
            if 'Tablet' in mn: M[mn]=flat(mn,TX+'Basaultus_Tablet.png')
            elif mn=='BAS_Panel': M[mn]=flat(mn,TX+'Basaultus_Panel.png')
            elif 'VisorScreen' in mn: M[mn]=flat(mn,TX+'Basaultus_Visor.png',(.25,.25),(0,.75))
            elif n=='Body': M[mn]=mat(mn,(.16,.17,.19),.2,0,.6,T['Basaultus_BaseColor'])
            else: M[mn]=mat(mn,tuple(c),.12 if 'Latex' in mn else .3,.6 if 'Lock' in mn or 'Steel' in mn else 0,.5)
        mesh(n+str(k),V.astype(float),F,[M[mn]],U[F].reshape(-1,2))
if os.environ.get('FLOOR','1')=='1':
    bpy.ops.mesh.primitive_plane_add(size=400,location=(0,0,0)); bpy.context.object.data.materials.append(mat('g',(.8,.8,.82),.6))
S_=int(os.environ.get('SAMPLES','8')); W_=int(os.environ.get('SIZE','560'))
for i,v in enumerate(a[2:]):
    x,y,z,yaw,pi,h=map(float,v.split(',')); shot(f'/tmp/dl.png',(x,y,z),yaw,pi,h,(W_,W_),S_); shutil.copy('/tmp/dl.png',f'{a[1]}{i}.png')
