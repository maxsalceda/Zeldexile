"""Prova da Árvore Anciã no Blender, a partir dos arquivos do jogo (sem o shader dele: serve para malha, pintura e níveis).
blender -b -P an_ve.py -- <pasta com ancia.bytes e as texturas> <pasta das fotos> [nível]"""
import bpy, sys, struct, numpy as np, mathutils
a = sys.argv[sys.argv.index('--') + 1:]; D, S = a[:2]; so = int(a[2]) if len(a) > 2 else 0
bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; b = open(D + '/ancia.bytes', 'rb').read(); at = 0
PONTO = np.dtype([('p', '<f4', 3), ('n', 'i1', 4), ('c', 'u1', 4), ('u', '<f4', 3)])
def mat(copa):
    m = bpy.data.materials.new('m'); m.use_nodes = True; n = m.node_tree; p = n.nodes['Principled BSDF']; p.inputs['Roughness'].default_value = 1; p.inputs['Specular'].default_value = 0
    if copa: v = n.nodes.new('ShaderNodeVertexColor'); v.layer_name = 'cor'
    else: v = n.nodes.new('ShaderNodeTexImage'); v.image = bpy.data.images.load(D + '/ancia_casca.png'); v.image.alpha_mode = 'CHANNEL_PACKED'
    n.links.new(v.outputs[0], p.inputs['Base Color']); return m
for k in range(8):
    n, t = struct.unpack_from('<ii', b, at); at += 8; P = np.frombuffer(b, PONTO, n, at); at += n * 32; F = np.frombuffer(b, '<i4', t * 3, at).reshape(-1, 3)[:, ::-1]; at += t * 12
    if k % 4 != so: continue
    me = bpy.data.meshes.new('m'); me.vertices.add(n); me.vertices.foreach_set('co', P['p'][:, [0, 2, 1]].ravel()); me.loops.add(t * 3); me.loops.foreach_set('vertex_index', F.astype(np.int32).ravel()); me.polygons.add(t)
    me.polygons.foreach_set('loop_start', np.arange(t) * 3); me.polygons.foreach_set('loop_total', np.full(t, 3)); me.update(calc_edges=True); me.uv_layers.new(name='uv').data.foreach_set('uv', P['u'][F.ravel(), :2].ravel())
    c = (P['c'].astype(np.float32) / 255) ** [2.2, 2.2, 2.2, 1]; me.color_attributes.new('cor', 'FLOAT_COLOR', 'POINT').data.foreach_set('color', c.astype(np.float32).ravel()); me.polygons.foreach_set('use_smooth', np.ones(t, bool))
    N = P['n'][:, [0, 2, 1]].astype(np.float32) / 127; me.use_auto_smooth = True; me.normals_split_custom_set_from_vertices(N.tolist()); o = bpy.data.objects.new('m', me); s.collection.objects.link(o); me.materials.append(mat(k > 3))
s.render.engine = 'BLENDER_EEVEE'; s.view_settings.view_transform = 'Standard'; s.render.resolution_x, s.render.resolution_y = 900, 640; w = s.world = bpy.data.worlds.new('w'); w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.35, .5, .8, 1)
l = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); l.data.energy = 3; l.rotation_euler = (.75, .2, .5); s.collection.objects.link(l); c = bpy.data.objects.new('c', bpy.data.cameras.new('c')); s.collection.objects.link(c); s.camera = c; c.data.clip_end = 2000
def foto(n, p, t, lente=35): c.location = p; c.data.lens = lente; c.rotation_euler = (mathutils.Vector(t) - mathutils.Vector(p)).to_track_quat('-Z', 'Y').to_euler(); s.render.filepath = f'{S}/n{so}-{n}.png'; bpy.ops.render.render(write_still=True)
g = np.radians(-40); u = np.array([np.cos(g), np.sin(g)]); e = u * 72; foto('trilha', (*e, 2), (0, 0, 27), 28); e = u * 27; foto('perto', (*e, 1.8), (0, 0, 7), 26); e = u * 18; foto('casca', (*e, 1.7), (0, 0, 3), 30); foto('debaixo', (*(u * 18), 1.7), (0, 4, 45), 22); foto('ramada', (30, -52, 40), (18, -20, 42), 40); foto('longe', (*(u * 260), 20), (0, 0, 30), 60); foto('pe', (*(u * 20), 1.2), (0, 0, 1.5), 24)
g = np.radians(120); foto('atras', (np.cos(g) * 72, np.sin(g) * 72, 2), (0, 0, 27), 28)
