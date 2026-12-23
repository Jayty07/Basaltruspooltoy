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
reset(); world(.22)
from mathutils import Vector
def box_(loc,at_,sx,sy,e):
    l=bpy.data.lights.new('s','AREA'); l.shape='RECTANGLE'; l.size=sx; l.size_y=sy; l.energy=e; q=bpy.data.objects.new('s',l); q.location=to_b(loc); q.rotation_euler=(Vector(to_b(at_))-Vector(to_b(loc))).to_track_quat('-Z','Y').to_euler(); bpy.context.scene.collection.objects.link(q)
for k_ in(-1,1): box_((k_*420,330,260),(0,120,-40),34,8,13000); box_((k_*470,120,-330),(0,110,-150),34,7,11000)
box_((0,560,-40),(0,100,-60),16,46,13000); box_((60,260,620),(0,120,0),20,20,9000)
T={'Basaultus_BaseColor':'/home/claude/basaltruspooltoy/Assets/Basaultus/Textures/Basaultus_BaseColor.png'}; TX='/home/claude/basaltruspooltoy/Assets/Basaultus/Textures/'; M={}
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
            elif n=='Body':
                M[mn]=mat(mn,(.16,.17,.19),.2,0,.6,T['Basaultus_BaseColor']); t_=M[mn].node_tree; im=t_.nodes.new('ShaderNodeTexImage'); im.image=bpy.data.images.load(TX+'Basaultus_NormalResonite.png'); im.image.colorspace_settings.name='Non-Color'; nm=t_.nodes.new('ShaderNodeNormalMap'); nm.inputs[0].default_value=float(os.environ.get('RELIEF','1')); t_.links.new(im.outputs[0],nm.inputs[1]); pb=[x for x in t_.nodes if x.type=='BSDF_PRINCIPLED'][0]; t_.links.new(nm.outputs[0],pb.inputs['Normal']); pb.inputs['Coat Roughness'].default_value=.05; pb.inputs['Coat Weight'].default_value=.6
            else: M[mn]=mat(mn,tuple(c),.12 if 'Latex' in mn or 'Blade' in mn or 'Plate' in mn else .3,.9 if 'Steel' in mn or 'Blade' in mn else 0,.0 if 'Steel' in mn or 'Blade' in mn else .5)
            if 'Plate' in mn: M[mn]=mat(mn+'p',tuple(c),.14,.9,0,'/tmp/plate_tint.png')
        if n=='Body' and os.environ.get('CUT'):          # what the shader cuts away past the knee clamps (measured in the model's own pose)
            sys.path.insert(0,'/home/claude/bl'); s0=np.fromfile('/home/claude/chk/run/scene.bin','<f4',len(V)*3).reshape(-1,3)*[-100,100,100]; dd=np.load('/tmp/cutdist.npy')[[int(x) for x in os.environ['CUT'].split(',')]]; V=V.astype(float); U=U.astype(float)
            for d0 in dd:          # per pixel, like the shader: triangles crossing the cut are trimmed along it
                d0=np.r_[d0,np.full(len(V)-len(d0),-1.)]; pos=d0[F]>0; keep=F[~pos.any(1)]; NV=[];NU=[];NF=[];o=len(V)
                for f in F[pos.any(1)&~pos.all(1)]:
                    P=[]
                    for i in range(3):
                        x,y=f[i],f[(i+1)%3]
                        if d0[x]<=0: P.append((V[x],U[x]))
                        if (d0[x]>0)!=(d0[y]>0): t=d0[x]/(d0[x]-d0[y]); P.append((V[x]+(V[y]-V[x])*t,U[x]+(U[y]-U[x])*t))
                    k=o+len(NV); NV+=[p[0] for p in P]; NU+=[p[1] for p in P]; NF+=[[k,k+i,k+i+1] for i in range(1,len(P)-1)]
                dd=np.c_[dd,np.full((len(dd),len(NV)),-1.)] if len(NV) else dd; V=np.vstack([V]+([NV] if NV else [])); U=np.vstack([U]+([NU] if NU else [])); F=np.vstack([keep]+([NF] if NF else []))
        mesh(n+str(k),V.astype(float),F,[M[mn]],U[F].reshape(-1,2))
if os.environ.get('FLOOR','1')=='1':
    bpy.ops.mesh.primitive_plane_add(size=400,location=(0,0,0)); bpy.context.object.data.materials.append(mat('g',(.8,.8,.82),.6))
S_=int(os.environ.get('SAMPLES','8')); W_=int(os.environ.get('SIZE','560'))
for i,v in enumerate(a[2:]):
    x,y,z,yaw,pi,h=map(float,v.split(',')); shot(f'/tmp/dl.png',(x,y,z),yaw,pi,h,(W_,W_),S_); shutil.copy('/tmp/dl.png',f'{a[1]}{i}.png')
