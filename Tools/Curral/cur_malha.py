"""Um modelo do dono (Art/Curral, Meshy) -> malha leve do jogo, com a pintura assada do original.
  blender -b --factory-startup -P cur_malha.py -- cavalo|vaca|boiadeiro|sela|cachorro
Endireita (cabeça para -Y, pés no chão), põe no tamanho do jogo, reduz os triângulos, refaz a planificação e assa cor e sombra das dobras.
Grava Builds/curral/<nome>.blend, <nome>_base.png e <nome>_ao.png (o cachorro, Builds/cachorro; a boca dele se abre em Tools/Cachorro/cao_talho.py)."""
import bpy, sys, os, math, time, numpy as np
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')).replace('\\', '/'); SAI = R + '/Builds/curral'; T = time.time()
# arquivo, altura total no jogo (m; a sela: comprimento), triângulos, lado da pintura
FONTE = dict(cavalo=('horse.glb', 2.06, 19000, 2048), vaca=('vaca.glb', 1.62, 11000, 2048), boiadeiro=('boiadero.glb', 1.86, 21000, 2048), sela=('cela.glb', .98, 6500, 1024), cachorro=('../Cachorro/sereno.glb', 1.04, 19000, 2048))
nome = sys.argv[sys.argv.index('--') + 1]; arq, alt, tris, lado = FONTE[nome]
if nome == 'cachorro': SAI = R + '/Builds/cachorro'
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=f'{R}/Art/Curral/{arq}')
alto = [o for o in bpy.data.objects if o.type == 'MESH'][0]; s = bpy.context.scene
def ativa(*obs):
    for x in bpy.data.objects: x.select_set(False)
    for x in obs: x.select_set(True)
    bpy.context.view_layer.objects.active = obs[-1]
def P(o): a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('co', a); return a.reshape(-1, 3)
M = np.array(alto.matrix_world); V = P(alto) @ M[:3, :3].T + M[:3, 3]; alto.parent = None; alto.matrix_world.identity()
if nome in ('cavalo', 'vaca', 'cachorro'):       # os quatro cascos dizem para onde o corpo aponta
    b = V[V[:, 2] < V[:, 2].min() + .035 * np.ptp(V[:, 2])][:, :2]; c = b[np.argsort(b[:, 1])][[0, len(b) // 3, 2 * len(b) // 3, -1]].copy()
    c = np.array([b[((b * (sx, sy)).sum(1)).argmax()] for sx in (-1, 1) for sy in (-1, 1)], float)
    for _ in range(30): d = np.linalg.norm(b[:, None] - c[None], axis=2).argmin(1); c = np.array([b[d == k].mean(0) if (d == k).any() else c[k] for k in range(4)])
    c = c[np.argsort(c[:, 1])]; eixo = c[:2].mean(0) - c[2:].mean(0); g = math.atan2(eixo[0], -eixo[1]); print('[cur] cascos', c.round(3).tolist(), 'giro', round(math.degrees(g), 1))
    co, si = math.cos(-g), math.sin(-g); V[:, :2] = V[:, :2] @ np.array([[co, si], [-si, co]])
    b = V[V[:, 2] < V[:, 2].min() + .035 * np.ptp(V[:, 2])]; V[:, 0] -= (b[:, 0].min() + b[:, 0].max()) / 2; V[:, 1] -= (b[:, 1].min() + b[:, 1].max()) / 2
else: V[:, 1] -= (V[:, 1].min() + V[:, 1].max()) / 2; V[:, 0] -= (V[:, 0].min() + V[:, 0].max()) / 2
V[:, 2] -= V[:, 2].min(); V *= alt / (np.ptp(V[:, 0]) if nome == 'sela' else V[:, 2].max())
alto.data.vertices.foreach_set('co', V.astype(np.float32).ravel()); alto.data.update(); alto.name = 'alto'
ba = alto.copy(); ba.data = alto.data.copy(); s.collection.objects.link(ba); ba.name = ba.data.name = nome; ativa(ba)
if ba.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
import bmesh
bm = bmesh.new(); bm.from_mesh(ba.data); n0 = len(bm.faces); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=alt * 5e-5); bm.to_mesh(ba.data); bm.free()
if nome == 'cachorro': exec(open(R + '/Tools/Cachorro/cao_talho.py', encoding='utf-8').read())
while ba.data.uv_layers: ba.data.uv_layers.remove(ba.data.uv_layers[0])
def aplica(o, tipo, **k):
    ativa(o); m = o.modifiers.new('m', tipo)
    for a, b in k.items(): setattr(m, a, b)
    bpy.ops.object.modifier_apply(modifier='m')
n = len(ba.data.polygons)
if nome == 'boiadeiro':       # o rosto e as mãos pedem mais malha que as botas
    g = ba.vertex_groups.new(name='fino'); W = P(ba); f = np.clip((W[:, 2] - 1.53) / .05, 0, 1) * np.clip((-W[:, 1] + .03) / .04, 0, 1) * (np.abs(W[:, 0]) < .13); f = np.maximum(f * .85, np.clip((np.abs(W[:, 0]) - .73) / .04, 0, 1) * .55)
    for k in range(1, 11): g.add(np.where(np.round(f * 10) == k)[0].tolist(), k / 10, 'REPLACE')
    aplica(ba, 'DECIMATE', ratio=max(.0001, 90000 / n), use_collapse_triangulate=True); n = len(ba.data.polygons)
    aplica(ba, 'DECIMATE', ratio=tris / n, use_collapse_triangulate=True, vertex_group='fino', invert_vertex_group=True, vertex_group_factor=1.6)
elif nome == 'cachorro':      # a cara e a beirada da boca pedem mais malha que o lombo
    g = ba.vertex_groups.new(name='fino'); W = P(ba); cara, corpo, resto = [float(x) for x in os.environ.get('CAO_MALHA', '.80,.55,.68').split(',')]; f = np.full(len(W), corpo)
    f = np.maximum(f, corpo + (cara - corpo) * np.clip((W[:, 1].min() + .34 - W[:, 1]) / .08, 0, 1) * np.clip((W[:, 2] - .62) / .04, 0, 1)); f = np.maximum(f, corpo + (resto - corpo) * np.maximum(np.clip((.10 - W[:, 2]) / .03, 0, 1), np.clip((W[:, 1] - .50) / .05, 0, 1)))       # patas e rabo
    for k in range(1, 101): g.add(np.where(np.round(f * 100) == k)[0].tolist(), k / 100, 'REPLACE')
    aplica(ba, 'DECIMATE', ratio=70000 / n, use_collapse_triangulate=True); n = len(ba.data.polygons)
    aplica(ba, 'DECIMATE', ratio=tris / n, use_collapse_triangulate=True, vertex_group='fino', invert_vertex_group=True, vertex_group_factor=1.6)
elif n > tris * 1.15: aplica(ba, 'DECIMATE', ratio=tris / n, use_collapse_triangulate=True)
bm = bmesh.new(); bm.from_mesh(ba.data); bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-5); bmesh.ops.triangulate(bm, faces=bm.faces); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(ba.data); bm.free()
ba.data.polygons.foreach_set('use_smooth', np.ones(len(ba.data.polygons), bool)); ba.data.use_auto_smooth = False
liso = ba.copy(); liso.data = ba.data.copy(); s.collection.objects.link(liso); aplica(liso, 'SMOOTH', factor=.5, iterations=6); liso.data.uv_layers.new(name='uv')
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.004); bpy.ops.object.mode_set(mode='OBJECT')
u = np.empty(len(ba.data.loops) * 2, np.float32); liso.data.uv_layers[0].data.foreach_get('uv', u); ba.data.uv_layers.new(name='uv').data.foreach_set('uv', u); bpy.data.objects.remove(liso)
# ---- assa
mat = alto.data.materials[0]; nt = mat.node_tree; bs = [x for x in nt.nodes if x.type == 'BSDF_PRINCIPLED'][0]; out = [x for x in nt.nodes if x.type == 'OUTPUT_MATERIAL'][0]; emi = nt.nodes.new('ShaderNodeEmission'); nt.links.new(bs.inputs['Base Color'].links[0].from_socket, emi.inputs['Color'])
mb = bpy.data.materials.new('b'); mb.use_nodes = True; ba.data.materials.clear(); ba.data.materials.append(mb); no = mb.node_tree.nodes.new('ShaderNodeTexImage'); mb.node_tree.nodes.active = no
s.render.engine = 'CYCLES'; s.cycles.use_denoising = False; s.view_settings.view_transform = 'Standard'
pr = bpy.context.preferences.addons['cycles'].preferences
try: pr.compute_device_type = 'OPTIX'; pr.get_devices(); [setattr(d, 'use', True) for d in pr.devices]; s.cycles.device = 'GPU'
except Exception as e: print('[cur] sem placa', e)
for a in ('visible_shadow', 'visible_diffuse', 'visible_glossy', 'visible_transmission'): setattr(ba, a, False)
for tipo, suf in (('EMIT', 'base'), ('AO', 'ao')):
    im = bpy.data.images.new(nome + '_' + suf, lado, lado, alpha=False); im.colorspace_settings.name = 'sRGB' if tipo == 'EMIT' else 'Non-Color'; no.image = im; nt.links.new((emi if tipo == 'EMIT' else bs).outputs[0], out.inputs['Surface']); s.cycles.samples = 4 if tipo == 'EMIT' else 48
    if tipo == 'AO': s.world = bpy.data.worlds.new('w'); s.world.light_settings.distance = alt * .05
    ativa(alto, ba); bpy.ops.object.bake(type=tipo, use_selected_to_active=True, cage_extrusion=alt * .008, max_ray_distance=alt * .03, margin=12, use_clear=True)
    im.filepath_raw = f'{SAI}/{nome}_{suf}.png'; im.file_format = 'PNG'; im.save()
no.image = bpy.data.images[nome + '_base']; mb.node_tree.links.new(no.outputs[0], [x for x in mb.node_tree.nodes if x.type == 'BSDF_PRINCIPLED'][0].inputs['Base Color'])
# As normais do original seguram os músculos e as dobras na malha leve.
bpy.data.objects.remove(alto); bpy.data.meshes.remove([m for m in bpy.data.meshes if m.users == 0][0]) if any(m.users == 0 for m in bpy.data.meshes) else None
for i in list(bpy.data.images):
    if not i.name.startswith(nome): bpy.data.images.remove(i)
bpy.ops.outliner.orphans_purge(do_recursive=True); bpy.ops.wm.save_as_mainfile(filepath=f'{SAI}/{nome}.blend')
W = P(ba); print('[cur]', nome, n0, '->', len(ba.data.polygons), 'tri', len(W), 'vert', 'caixa', W.min(0).round(3).tolist(), W.max(0).round(3).tolist(), round(time.time() - T), 's')
