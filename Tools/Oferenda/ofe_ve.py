"""Prova do oferenda.bytes no Blender: de frente, de cima, de trás e de baixo. blender -b -P Tools/Oferenda/ofe_ve.py -- pasta"""
import bpy, sys, numpy as np, mathutils
R = 'D:/19 - Zeldexile/Zeldexile/Assets/Zeldexile/Resources/Models/Props/'; out = sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True); b = open(R + 'oferenda.bytes', 'rb').read(); at = 0
mat = bpy.data.materials.new('m'); mat.use_nodes = True; tx = mat.node_tree.nodes.new('ShaderNodeTexImage'); tx.image = bpy.data.images.load(R + 'oferenda_cor.png'); tx.image.alpha_mode = 'NONE'; p = mat.node_tree.nodes['Principled BSDF']; mat.node_tree.links.new(tx.outputs[0], p.inputs['Base Color']); p.inputs['Roughness'].default_value = .8; mat.use_backface_culling = True
for k in range(1):
    n, t = np.frombuffer(b[at:at + 8], '<i4'); at += 8
    P = np.frombuffer(b[at:at + 12 * n], '<f4').reshape(-1, 3); at += 12 * n; N = np.frombuffer(b[at:at + 12 * n], '<f4').reshape(-1, 3); at += 12 * n
    U = np.frombuffer(b[at:at + 8 * n], '<f4').reshape(-1, 2); at += 8 * n; T = np.frombuffer(b[at:at + 12 * t], '<i4').reshape(-1, 3); at += 12 * t
    m = bpy.data.meshes.new('m'); m.from_pydata([(-x, -z, y) for x, y, z in P.tolist()], [], [(a, c, b_) for a, b_, c in T.tolist()]); l = m.uv_layers.new(); iv = np.empty(len(m.loops), int); m.loops.foreach_get('vertex_index', iv); l.data.foreach_set('uv', U[iv].ravel())
    m.use_auto_smooth = True; m.polygons.foreach_set('use_smooth', np.ones(len(m.polygons), bool)); m.normals_split_custom_set_from_vertices([(-x, -z, y) for x, y, z in N.tolist()]); m.materials.append(mat)
    o = bpy.data.objects.new('o', m); bpy.context.collection.objects.link(o)
c = bpy.data.objects.new('c', bpy.data.cameras.new('c')); c.data.lens = 45; bpy.context.collection.objects.link(c); sc = bpy.context.scene; sc.camera = c
s = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); s.data.energy = 3; s.rotation_euler = (.7, .2, -.4); bpy.context.collection.objects.link(s); w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.45, .45, .5)
sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x = 1100; sc.render.resolution_y = 800; sc.view_settings.view_transform = 'Standard'
for v, q in (('frente', (0, -1.9, 1.0)), ('cima', (0, -.35, 2.1)), ('tras', (0, 1.9, .8)), ('perto', (.75, -1.0, .55))):
    c.location = q; c.rotation_euler = (mathutils.Vector((0, 0, .12)) - c.location).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = '%s/ofe_%s.png' % (out, v); bpy.ops.render.render(write_still=True)
