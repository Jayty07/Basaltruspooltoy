import sys; sys.path.insert(0,'/home/claude/bl'); from bl import *
import bmesh
B=np.load('/home/claude/work/body.npz'); v=B['v'];F=B['F'];uv=B['uv']; C=np.load('/home/claude/bl/cutter.npz')
nb=25904
Fb=F[(F<nb).all(1)]; uvb=uv[(F<nb).all(1)]
# largest shell only
par=np.arange(len(v))
from collections import defaultdict
import numpy as np
lab=np.load('/home/claude/bl/lab.npy'); main=np.argmax(np.bincount(lab[:nb])); k=(lab[Fb[:,0]]==main)
Fm=Fb[k]; uvm=uvb[k]
used=np.unique(Fm); remap=-np.ones(len(v),int); remap[used]=np.arange(len(used))
reset()
mb=mat('body',(.5,.5,.5)); mc=mat('cut',(1,.2,.1))
o=mesh('body',v[used],remap[Fm],[mb],uvm.reshape(-1,2)); c=mesh('cutter',C['v'],C['f'],[mc],np.zeros((len(C['f'])*3,2)))
a=o.data.attributes.new('oid','INT','POINT'); a.data.foreach_set('value',(used+1).astype(np.int32)); c.data.attributes.new('oid','INT','POINT')
bm=bmesh.new(); bm.from_mesh(o.data); print('nonmanifold edges',sum(not e.is_manifold for e in bm.edges),'boundary',sum(e.is_boundary for e in bm.edges)); bm.free()
md=o.modifiers.new('b','BOOLEAN'); md.operation='DIFFERENCE'; md.object=c; md.solver='EXACT'; md.use_self=False; md.use_hole_tolerant=False
try: md.material_mode='TRANSFER'
except Exception as e: print('mm',e)
bpy.context.view_layer.objects.active=o; o.select_set(True); bpy.ops.object.modifier_apply(modifier='b')
bpy.data.objects.remove(c)
bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>3]); bm.to_mesh(o.data); bm.free()
me=o.data; n=len(me.vertices); V=np.empty(n*3); me.vertices.foreach_get('co',V); V=from_b(V.reshape(-1,3))
T=np.empty(len(me.polygons)*3,int); me.polygons.foreach_get('vertices',T); T=T.reshape(-1,3)
mi=np.empty(len(me.polygons),int); me.polygons.foreach_get('material_index',mi)
U=np.empty(len(me.loops)*2); me.uv_layers[0].data.foreach_get('uv',U); U=U.reshape(-1,3,2)
print('mats',[m.name for m in me.materials], 'attrs',[x.name for x in me.attributes])
oid=np.zeros(n,int); me.attributes['oid'].data.foreach_get('value',oid)
print('result',n,'verts',len(T),'tris; cut faces',(mi==1).sum(),'removed orig',len(used)-len(np.unique(oid[oid>0])))
np.savez('/home/claude/bl/cut.npz',V=V,T=T,mi=mi,U=U,oid=oid-1)
