"""A madeira da Árvore Anciã: abre a pintura da malha leve e assa nela o original (cor, relevo e sombra das fendas), em metros.
blender -b -P an_madeira.py -- <pasta de trabalho> [tela]      Grava <pasta>/madeira_pronta.npz."""
import bpy, sys, os, time, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from an_medida import metros
a = sys.argv[sys.argv.index('--') + 1:]; W = a[0]; t = int(a[1]) if len(a) > 1 else 4096; T = time.time()
bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.use_denoising = False
def le(col, attr, n, k): x = np.empty(len(col) * n, k); col.foreach_get(attr, x); return x.reshape(-1, n) if n > 1 else x
def malha(nome, P, Q, uv=None):
    me = bpy.data.meshes.new(nome); me.vertices.add(len(P)); me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.loops.add(Q.size); me.loops.foreach_set('vertex_index', Q.astype(np.int32).ravel())
    me.polygons.add(len(Q)); me.polygons.foreach_set('loop_start', np.arange(len(Q)) * 3); me.polygons.foreach_set('loop_total', np.full(len(Q), 3)); me.update(calc_edges=True)
    if uv is not None: me.uv_layers.new(name='uv').data.foreach_set('uv', uv.astype(np.float32).ravel())
    me.polygons.foreach_set('use_smooth', np.ones(len(Q), bool)); o = bpy.data.objects.new(nome, me); s.collection.objects.link(o); return o
def ativa(o):
    for x in bpy.data.objects: x.select_set(False)
    o.select_set(True); bpy.context.view_layer.objects.active = o
def aplica(o, tipo, **k):
    ativa(o); d = o.modifiers.new('m', tipo)
    for x, y in k.items(): setattr(d, x, y)
    bpy.ops.object.modifier_apply(modifier='m')
h = np.load(f'{W}/madeira.npz'); U = h['U'].copy(); U[..., 1] = 1 - U[..., 1]     # o glTF conta o v de cima
alto = malha('alto', metros(h['V']), h['F'], U); b = np.load(f'{W}/madeira_64000.npz'); baixo = malha('baixo', metros(b['V']), b['F'])
m = bpy.data.materials.new('alto'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); im = bpy.data.images.load(f'{W}/img0.jpg'); im.colorspace_settings.name = 'Non-Color'
tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = im; emi = nt.nodes.new('ShaderNodeEmission'); dif = nt.nodes.new('ShaderNodeBsdfDiffuse'); sai = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(tx.outputs[0], emi.inputs[0]); alto.data.materials.append(m)
# A planificação se decide numa cópia alisada (sem as quinas da casca) e encolhida no alto: o que o herói vê de perto fica com mais pintura.
liso = baixo.copy(); liso.data = baixo.data.copy(); s.collection.objects.link(liso); aplica(liso, 'SMOOTH', factor=.5, iterations=16)
P = le(liso.data.vertices, 'co', 3, np.float32); z = np.clip((P[:, 2] - 9) / 18, 0, 1); z = z * z * (3 - 2 * z); P = P * (1 - .62 * z)[:, None] + np.array([0, 0, 400.]) * z[:, None] * 0; liso.data.vertices.foreach_set('co', P.astype(np.float32).ravel()); liso.data.update()
ativa(liso); liso.data.uv_layers.new(name='uv'); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.0015); bpy.ops.object.mode_set(mode='OBJECT')
baixo.data.uv_layers.new(name='uv').data.foreach_set('uv', le(liso.data.uv_layers['uv'].data, 'uv', 2, np.float32).ravel()); bpy.data.objects.remove(liso); print('[m] pintura aberta %.0f s' % (time.time() - T), flush=True)
mb = bpy.data.materials.new('b'); mb.use_nodes = True; baixo.data.materials.append(mb); no = mb.node_tree.nodes.new('ShaderNodeTexImage'); mb.node_tree.nodes.active = no
for x in ('visible_shadow', 'visible_diffuse', 'visible_glossy', 'visible_transmission'): setattr(baixo, x, False)
out = {}; s.world = bpy.data.worlds.new('w'); s.world.light_settings.distance = 2.2
for tipo in ('EMIT', 'NORMAL', 'AO'):
    i = bpy.data.images.new(tipo, t, t, alpha=False, float_buffer=True); i.colorspace_settings.name = 'Non-Color'; no.image = i
    nt.links.new((emi if tipo == 'EMIT' else dif).outputs[0], sai.inputs[0]); s.cycles.samples = 24 if tipo == 'AO' else 1
    for x in bpy.data.objects: x.select_set(False)
    alto.select_set(True); baixo.select_set(True); bpy.context.view_layer.objects.active = baixo
    bpy.ops.object.bake(type=tipo, use_selected_to_active=True, cage_extrusion=.35, max_ray_distance=.9, margin=8, use_clear=True, **(dict(normal_space='OBJECT') if tipo == 'NORMAL' else {}))
    A = np.empty(t * t * 4, np.float32); i.pixels.foreach_get(A); out[tipo] = np.uint8(np.clip(A.reshape(t, t, 4)[..., :3], 0, 1) * 255 + .5); print('[m]', tipo, '%.0f s' % (time.time() - T), flush=True)
d = {}
for k, n in enumerate((0, 18000, 5000, 3000)):
    if n: aplica(baixo, 'DECIMATE', ratio=n / len(baixo.data.polygons), use_collapse_triangulate=True)
    q = baixo.data; q.calc_loop_triangles(); f, l = le(q.loop_triangles, 'vertices', 3, np.int32), le(q.loop_triangles, 'loops', 3, np.int32)
    d[f'V{k}'], d[f'N{k}'], d[f'F{k}'], d[f'U{k}'] = le(q.vertices, 'co', 3, np.float32), le(q.vertices, 'normal', 3, np.float32), f, le(q.uv_layers['uv'].data, 'uv', 2, np.float32)[l]; print('[m] nível', k, len(f), flush=True)
np.savez(f'{W}/madeira_pronta.npz', **d, **out); print('[m] fim %.0f s' % (time.time() - T))
