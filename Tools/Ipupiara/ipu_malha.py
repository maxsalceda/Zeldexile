"""Malhas do Ipupiara a partir do modelo do dono (Art/Meshy/ipupiara_fonte, 1,87 milhão de triângulos).
Saem quatro, todas com a mesma textura: a de perto (a que o jogador vê na luta), a do meio, a de longe e a da sombra. A de perto
guarda 1 triângulo em 4, escolhidos pela curvatura; o relevo que se perde vai para um mapa de normais assado do original.
Medidas do jogo: 9 m do focinho à ponta da cauda, sola das patas em z = 0, frente em -y.
Uso: blender -b --factory-startup --python ipu_malha.py   -> Builds/ipupiara/malha.blend e ipupiara_normal.png"""
import os, sys, time
import numpy as np
import bpy

AQUI = os.path.dirname(os.path.abspath(__file__)); RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..'))
FONTE = os.path.join(RAIZ, 'Art', 'Meshy', 'ipupiara_fonte'); OUT = os.path.join(RAIZ, 'Builds', 'ipupiara'); os.makedirs(OUT, exist_ok=True)
COMPRIMENTO = 9.0
NIVEIS = (('ipupiara', 470000), ('ipupiara_lod', 120000), ('ipupiara_longe', 22000), ('ipupiara_sombra', 40000))
t0 = time.time()
def diz(*a): print('[ipu]', f'{time.time() - t0:5.0f}s', *a, flush=True)


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(FONTE, 'ipupiara.fbx'))
alta = [x for x in bpy.data.objects if x.type == 'MESH'][0]; alta.name = alta.data.name = 'alta'
bpy.context.view_layer.objects.active = alta; alta.select_set(True); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = alta.data; n = len(me.vertices); P = np.empty(n * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3)
k = COMPRIMENTO / (P[:, 1].max() - P[:, 1].min())
# a origem fica no chão, sob o meio do corpo (entre as patas da frente e as de trás), no plano que divide o lombo
P = P * k; P[:, 2] -= P[:, 2].min(); P[:, 0] -= np.median(P[P[:, 2] > 2.2, 0]); me.vertices.foreach_set('co', P.ravel())
me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool)); me.use_auto_smooth = False
if me.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
me.update(); diz('escala', round(k, 4), 'caixa', P.min(0).round(2), P.max(0).round(2), 'vértices', n)

uv = me.uv_layers[0]; uv.name = 'UVMap'
for i in list(bpy.data.images): bpy.data.images.remove(i)
for m in list(bpy.data.materials): bpy.data.materials.remove(m)
me.materials.clear()
feitos = []
antes = alta; tem = len(me.polygons)
for nome, alvo in NIVEIS:
    o = antes.copy(); o.data = antes.data.copy(); o.name = o.data.name = nome; bpy.context.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = o; o.select_set(True)
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = alvo / len(o.data.polygons); m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='d'); o.data.polygons.foreach_set('use_smooth', np.ones(len(o.data.polygons), bool)); o.data.update()
    feitos.append(o); diz(nome, len(o.data.vertices), 'vértices', len(o.data.polygons), 'triângulos')
    antes = o if nome != 'ipupiara_longe' else feitos[1]

# ------------------------------------------------------------------ mapa de normais: o original (com o relevo fino dele) sobre a de perto
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 4; sc.cycles.use_denoising = False
fina = bpy.data.materials.new('fina'); fina.use_nodes = True; nt = fina.node_tree
im = bpy.data.images.load(os.path.join(FONTE, 'ipupiara_normal.png')); im.colorspace_settings.name = 'Non-Color'
t = nt.nodes.new('ShaderNodeTexImage'); t.image = im; nm = nt.nodes.new('ShaderNodeNormalMap'); nm.uv_map = 'UVMap'
nt.links.new(t.outputs[0], nm.inputs['Color']); nt.links.new(nm.outputs[0], nt.nodes['Principled BSDF'].inputs['Normal']); alta.data.materials.append(fina)
alvo = bpy.data.materials.new('alvo'); alvo.use_nodes = True; nt = alvo.node_tree
fora = bpy.data.images.new('ipupiara_normal', 4096, 4096, alpha=False, float_buffer=False); fora.colorspace_settings.name = 'Non-Color'
t = nt.nodes.new('ShaderNodeTexImage'); t.image = fora; nt.nodes.active = t; feitos[0].data.materials.append(alvo)
bpy.ops.object.select_all(action='DESELECT'); alta.select_set(True); feitos[0].select_set(True); bpy.context.view_layer.objects.active = feitos[0]
b = sc.render.bake; b.use_selected_to_active = True; b.cage_extrusion = .012; b.max_ray_distance = .03; b.margin = 12; b.normal_space = 'TANGENT'
bpy.ops.object.bake(type='NORMAL'); fora.filepath_raw = os.path.join(OUT, 'ipupiara_normal.png'); fora.file_format = 'PNG'; fora.save(); diz('normais assadas')

for o in feitos: o.data.materials.clear()
# quanto a malha de perto se afasta do original (m)
from mathutils.bvhtree import BVHTree
bv = BVHTree.FromPolygons([v.co for v in feitos[0].data.vertices], [p.vertices[:] for p in feitos[0].data.polygons])
q = P[np.random.default_rng(1).choice(n, 60000, replace=False)]; d = np.array([bv.find_nearest(x)[3] for x in q]) * 1000
diz('desvio do original (mm): médio', d.mean().round(2), '99%', np.percentile(d, 99).round(2), 'maior', d.max().round(2))
bpy.data.objects.remove(alta); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'malha.blend')); diz('pronto')
