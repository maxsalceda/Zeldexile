"""Atabaque do Jorge: o modelo do Meshy (Art/Atabaque/atabaque.glb) reduzido, em pé, com o pé em y = 0.
  bash Tools/Atabaque/refaz.sh [pasta das provas]   -> Resources/Models/Props/atabaque.bytes e atabaque_cor.png (alfa: metal)
Reduzir com as coordenadas do Meshy arrasta retalhos de corda pela madeira (as ilhas dele são miúdas): a malha reduzida é aberta de novo e a pintura é projetada nela a partir da original.
Formato (PaintedModel.cs): int pontos, int triângulos, pontos (3 float), normais (3 float), uv (2 float), triângulos (3 int)."""
import bpy, bmesh, numpy as np, math
R = 'D:/19 - Zeldexile'; RES = R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Props/'
ALTO, FACES, LADO = 1.12, 26000, 2048      # altura (m), triângulos, lado da pintura
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=R + '/Art/Atabaque/atabaque.glb')
def ativa(o, *outros):
    bpy.ops.object.select_all(action='DESELECT')
    for x in (o, *outros): x.select_set(True)
    bpy.context.view_layer.objects.active = o
alto = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]; ativa(alto); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
o = alto.copy(); o.data = alto.data.copy(); bpy.context.collection.objects.link(o); ativa(o)
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(o.data); bm.free()
d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, FACES / len(o.data.polygons)); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
m = o.data; m.use_auto_smooth = True; m.auto_smooth_angle = math.radians(44); m.polygons.foreach_set('use_smooth', np.ones(len(m.polygons), bool))
while m.uv_layers: m.uv_layers.remove(m.uv_layers[0])
m.uv_layers.new(name='uv'); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.0016, area_weight=.3); bpy.ops.object.mode_set(mode='OBJECT')

# A pintura: cor e metal da original, sem luz, vistas de cada ponto da malha nova.
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.device = 'CPU'; sc.view_settings.view_transform = 'Standard'
fonte = alto.data.materials[0]; nt = fonte.node_tree; tex = {n.image.name: n for n in nt.nodes if n.type == 'TEX_IMAGE'}; saida = [n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'][0]
emite = nt.nodes.new('ShaderNodeEmission'); nt.links.new(emite.outputs[0], saida.inputs[0]); sep = nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(tex['Image_1'].outputs[0], sep.inputs[0])
novo = bpy.data.materials.new('n'); novo.use_nodes = True; alvo = novo.node_tree.nodes.new('ShaderNodeTexImage'); novo.node_tree.nodes.active = alvo; m.materials.clear(); m.materials.append(novo)
def assa(nome, de, dados):
    i = bpy.data.images.new(nome, LADO, LADO, alpha=False, float_buffer=False); i.colorspace_settings.name = 'Non-Color' if dados else 'sRGB'; alvo.image = i; nt.links.new(de, emite.inputs[0]); ativa(o, alto)
    bpy.ops.object.bake(type='EMIT', use_selected_to_active=True, cage_extrusion=.012, max_ray_distance=.04, margin=12, use_clear=True); p = np.empty(LADO * LADO * 4, np.float32); i.pixels.foreach_get(p); return p.reshape(LADO, LADO, 4)
cor = assa('cor', tex['Image_0'].outputs[0], False); metal = assa('metal', sep.outputs[2], True)[..., 0]

def pontos(m): X = np.empty(len(m.vertices) * 3); m.vertices.foreach_get('co', X); return X.reshape(-1, 3)
P = pontos(m); pe, esc = P[:, 2].min(), ALTO / np.ptp(P[:, 2]); base = P[P[:, 2] < pe + .1]; eixo = (base[:, :2].min(0) + base[:, :2].max(0)) / 2     # em pé sobre o meio do pé
m.calc_normals_split(); nl = len(m.loops); lv = np.empty(nl, int); m.loops.foreach_get('vertex_index', lv); uv = np.empty(nl * 2); m.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
ln = np.empty(nl * 3); m.loops.foreach_get('normal', ln); ln = ln.reshape(-1, 3); ln = np.c_[-ln[:, 0], ln[:, 2], -ln[:, 1]]; V = np.c_[-(P[:, 0] - eixo[0]), P[:, 2] - pe, -(P[:, 1] - eixo[1])] * esc
_, i, inv = np.unique(np.c_[lv, np.round(ln * 60).astype(int), np.round(uv * 8192).astype(int)], axis=0, return_index=True, return_inverse=True); T = inv.ravel().reshape(-1, 3)[:, ::-1]
with open(RES + 'atabaque.bytes', 'wb') as f: np.array([len(i), len(T)], '<i4').tofile(f); V[lv[i]].astype('<f4').tofile(f); ln[i].astype('<f4').tofile(f); uv[i].astype('<f4').tofile(f); T.astype('<i4').tofile(f)
r = np.hypot(V[:, 0], V[:, 2]); print('[atabaque] %d pontos, %d triângulos; de %s a %s; raio %.3f, no pé %.3f; metal médio %.2f' % (len(i), len(T), V.min(0).round(3), V.max(0).round(3), r.max(), r[V[:, 1] < .05].max(), metal.mean()))
q = cor.copy(); q[..., 3] = np.clip(metal, .004, 1); g = bpy.data.images.new('final', LADO, LADO, alpha=True); g.alpha_mode = 'CHANNEL_PACKED'; g.pixels.foreach_set(q.ravel()); g.filepath_raw = RES + 'atabaque_cor.png'; g.file_format = 'PNG'; g.save()
