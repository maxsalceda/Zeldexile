"""Prova da tenda_trancadeira.bytes no Blender: frente, trás, por dentro, de cima e a versão de longe. blender -b -P Tools/Chiquinha/chi_ve.py -- pasta"""
import bpy, sys, numpy as np, mathutils
R = 'D:/19 - Zeldexile/Zeldexile/Assets/Zeldexile/Resources/Models/Props/tenda_trancadeira'; out = sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True); b = open(R + '.bytes', 'rb').read(); at = 0; os_ = []
mat = bpy.data.materials.new('m'); mat.use_nodes = True; tx = mat.node_tree.nodes.new('ShaderNodeTexImage'); tx.image = bpy.data.images.load(R + '_cor.png'); tx.image.alpha_mode = 'NONE'; mat.node_tree.links.new(tx.outputs[0], mat.node_tree.nodes['Principled BSDF'].inputs['Base Color']); mat.node_tree.nodes.active = tx
for k in range(2):
    n, t = np.frombuffer(b[at:at + 8], '<i4'); at += 8; P = np.frombuffer(b[at:at + 12 * n], '<f4').reshape(-1, 3); at += 12 * n; N = np.frombuffer(b[at:at + 12 * n], '<f4').reshape(-1, 3); at += 12 * n
    U = np.frombuffer(b[at:at + 8 * n], '<f4').reshape(-1, 2); at += 8 * n; T = np.frombuffer(b[at:at + 12 * t], '<i4').reshape(-1, 3); at += 12 * t
    m = bpy.data.meshes.new('m'); m.from_pydata([(-x, -z, y) for x, y, z in P.tolist()], [], [(a, c, b_) for a, b_, c in T.tolist()]); l = m.uv_layers.new(); iv = np.empty(len(m.loops), int); m.loops.foreach_get('vertex_index', iv); l.data.foreach_set('uv', U[iv].ravel())
    m.use_auto_smooth = True; m.polygons.foreach_set('use_smooth', np.ones(len(m.polygons), bool)); m.normals_split_custom_set_from_vertices([(-x, -z, y) for x, y, z in N.tolist()]); m.materials.append(mat); o = bpy.data.objects.new('o', m); bpy.context.collection.objects.link(o); os_.append(o)
c = bpy.data.objects.new('c', bpy.data.cameras.new('c')); c.data.lens = 35; bpy.context.collection.objects.link(c); sc = bpy.context.scene; sc.camera = c; w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.45, .45, .5)
sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'; sc.display.shading.show_backface_culling = True; sc.display.shading.show_specular_highlight = False; sc.render.resolution_x = 900; sc.render.resolution_y = 700; sc.view_settings.view_transform = 'Standard'; sc.render.image_settings.file_format = 'JPEG'
for v, q, a, k in (('frente', (0, -5.2, 1.5), (0, 0, 1.4), 0), ('lado', (3.9, -3.9, 2.6), (0, 0, 1.3), 0), ('tras', (-2.4, 5.0, 2.6), (0, 0, 1.4), 0), ('dentro', (0, -.9, 1.3), (0, 1.2, 1.9), 0), ('cima', (0, -2.2, 5.6), (0, 0, 1.8), 0), ('longe', (3.9, -3.9, 2.6), (0, 0, 1.3), 1)):
    for i, o in enumerate(os_): o.hide_render = i != k
    c.location = q; c.rotation_euler = (mathutils.Vector(a) - c.location).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = '%s/tenda_%s.jpg' % (out, v); bpy.ops.render.render(write_still=True)
