"""Blender helpers. Model space: cm, x = character left, y up, z forward -> Blender metres/10? kept as decimetres: (x, -z, y) / 10."""
import bpy, numpy as np, math
from mathutils import Vector, Matrix
S = 0.1
def to_b(p): p = np.asarray(p, float); return np.stack([p[..., 0], -p[..., 2], p[..., 1]], -1) * S
def from_b(p): p = np.asarray(p, float) / S; return np.stack([p[..., 0], p[..., 2], -p[..., 1]], -1)
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
def mat(name, col, rough=0.3, metal=0.0, coat=0.0, tex=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal; b.inputs['Coat Weight'].default_value = coat; b.inputs['Coat Roughness'].default_value = 0.08
    m.diffuse_color = (*col, 1)
    if tex:
        t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(tex); m.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color'])
    return m
def mesh(name, v, F, mats=(), uv=None, smooth=True, fmat=None):
    me = bpy.data.meshes.new(name); me.from_pydata(to_b(v).tolist(), [], F if isinstance(F, list) else np.asarray(F).tolist()); me.update()
    if uv is not None:
        l = me.uv_layers.new(name='UVMap'); l.data.foreach_set('uv', np.asarray(uv, np.float32).ravel())
    if smooth: me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    for m in mats: me.materials.append(m)
    if fmat is not None: me.polygons.foreach_set('material_index', np.asarray(fmat, np.int32))
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o
def world(strength=0.9, col=(0.93, 0.92, 0.95)):
    w = bpy.data.worlds.new('w'); bpy.context.scene.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (*col, 1); w.node_tree.nodes['Background'].inputs[1].default_value = strength
def lights():
    for loc, e, sz in (((40, -50, 60), 30000, 20), ((-50, -20, 40), 14000, 25), ((10, 60, 50), 20000, 20)):
        l = bpy.data.lights.new('a', 'AREA'); l.energy = e; l.size = sz; o = bpy.data.objects.new('a', l); o.location = loc
        o.rotation_euler = (Vector((0, 0, 14)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); bpy.context.scene.collection.objects.link(o)
def shot(path, target, yaw, pitch, height, res=(520, 520), samples=24):
    """yaw 0 = from the front (camera on +z model), 180 = from behind, 90 = from the character's left. height = cm framed."""
    sc = bpy.context.scene; cam = sc.camera
    if cam is None:
        c = bpy.data.cameras.new('c'); c.type = 'ORTHO'; cam = bpy.data.objects.new('c', c); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.ortho_scale = height * S * max(1, res[0] / res[1]); cam.data.clip_end = 1000
    y, p = math.radians(yaw), math.radians(pitch); d = np.array([math.sin(y) * math.cos(p), math.sin(p), math.cos(y) * math.cos(p)])
    loc = Vector(to_b(np.asarray(target, float) + d * 900)); tgt = Vector(to_b(target)); cam.location = loc
    cam.rotation_euler = (tgt - loc).to_track_quat('-Z', 'Y').to_euler()
    sc.render.engine = 'CYCLES'; sc.cycles.samples = samples; sc.cycles.use_denoising = False; sc.cycles.max_bounces = 3; sc.cycles.device = 'CPU'
    sc.render.resolution_x, sc.render.resolution_y = res; sc.render.resolution_percentage = 100; sc.view_settings.view_transform = 'Standard'
    sc.render.filepath = path; sc.render.image_settings.file_format = 'PNG'; bpy.ops.render.render(write_still=True)
