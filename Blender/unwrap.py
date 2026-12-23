"""Blender: cuts the skin along the sheets and lays them flat"""
import bpy,bmesh,numpy as np,time
Q=np.load('/tmp/panels.npz'); K,P,L=Q['K'],Q['P'],Q['L']; bpy.ops.wm.read_factory_settings(use_empty=True); good=(K[:,0]!=K[:,1])&(K[:,1]!=K[:,2])&(K[:,2]!=K[:,0]); idx=np.where(good)[0]
import os
X=np.load('/tmp/extra_cuts.npy') if os.path.exists('/tmp/extra_cuts.npy') else np.zeros((0,2),int); cuts={tuple(sorted(e)) for e in X.tolist()}
me=bpy.data.meshes.new('b'); me.from_pydata((P/10).tolist(),[],K[idx].tolist()); bm=bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); n=0
for e in bm.edges:
    lf=e.link_faces
    if len(lf)!=2 or L[idx[lf[0].index]]!=L[idx[lf[1].index]] or tuple(sorted((e.verts[0].index,e.verts[1].index))) in cuts: e.seam=True; n+=1
bm.to_mesh(me); print('faces',len(bm.faces),'cut edges',n); assert len(bm.faces)==len(idx); bm.free(); o=bpy.data.objects.new('b',me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active=o; o.select_set(True); me.uv_layers.new(name='UVMap'); t=time.time(); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED',margin=.001,correct_aspect=False); bpy.ops.object.mode_set(mode='OBJECT'); u=np.empty(len(me.loops)*2); me.uv_layers[0].data.foreach_get('uv',u); uv=np.zeros((len(K),3,2)); uv[idx]=u.reshape(-1,3,2); np.save('/tmp/uv_raw.npy',uv); print('unwrapped in %.0f s'%(time.time()-t))
