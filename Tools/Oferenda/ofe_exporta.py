"""Oferenda da encruzilhada: o modelo do Meshy (Art/Oferenda/oferenda.glb) reduzido, com o chão em y = 0 e as rosas para +Z.
  bash Tools/Oferenda/refaz.sh [pasta das provas]   -> Resources/Models/Props/oferenda.bytes e oferenda_cor.png (alfa: metal)
A malha reduzida é aberta de novo e a pintura é projetada nela a partir da original, como a do atabaque.
Formato (NightOffering.cs): uma parte de PaintedModel.cs e, depois dela, int velas e a ponta do pavio de cada uma (3 float)."""
import bpy, bmesh, numpy as np, math
R = 'D:/19 - Zeldexile'; RES = R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Props/'
LARGO, FACES, LADO = 1.10, 46000, 2048      # largura (m), triângulos, lado da pintura
# Onde está cada vela na planta do modelo (x, y): a oitava vem colada ao prato do charuto.
VELAS = [(-.583, .679), (.481, .662), (-.890, -.059), (.130, .685), (-.381, .713), (.415, -.325), (-.593, .288), (.885, -.174)]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=R + '/Art/Oferenda/oferenda.glb')
def ativa(o, *outros):
    bpy.ops.object.select_all(action='DESELECT')
    for x in (o, *outros): x.select_set(True)
    bpy.context.view_layer.objects.active = o
def pontos(m): X = np.empty(len(m.vertices) * 3); m.vertices.foreach_get('co', X); return X.reshape(-1, 3)
alto = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]; ativa(alto); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
A = pontos(alto.data); lo, hi = A.min(0), A.max(0); esc = LARGO / (hi[0] - lo[0]); meio = (lo + hi) / 2; pe = lo[2] + .006   # o que mal encosta no chão entra nele
def unity(P): return np.c_[-(P[:, 0] - meio[0]), P[:, 2] - pe, -(P[:, 1] - meio[1])] * esc
pavios = []
for x, y in VELAS:
    q = A[np.hypot(A[:, 0] - x, A[:, 1] - y) < .06]; t = q[q[:, 2] > q[:, 2].max() - .012]; r = np.ptp(t[:, :2], axis=0).max()
    if r < .035: pavios.append([*t[:, :2].mean(0), q[:, 2].max()])      # ponta fina: é pavio (o copo e o prato não são)
    print('[oferenda] vela em %.3f %.3f: ponta com %.3f de largura, altura %.3f' % (x, y, r, q[:, 2].max()))
# As pétalas soltas são finas, e o chão é torto: sobem um dedo, para ele não lhes engolir o meio.
_, junto = np.unique(np.round(A, 5), axis=0, return_inverse=True); junto = junto.ravel(); E = np.empty(len(alto.data.edges) * 2, int); alto.data.edges.foreach_get('vertices', E); E = junto[E.reshape(-1, 2)]; ilha = np.arange(junto.max() + 1)
while True:
    a = np.minimum(ilha[E[:, 0]], ilha[E[:, 1]]); n = ilha.copy(); np.minimum.at(n, E[:, 0], a); np.minimum.at(n, E[:, 1], a); n = n[n]; n = n[n]
    if (n == ilha).all(): break
    ilha = n
ilha = ilha[junto]; soltas = 0
for k in np.unique(ilha):
    q = ilha == k
    if np.ptp(A[q], axis=0).max() < .16 and A[q][:, 2].max() < -.25: A[q, 2] += .012 / esc; soltas += 1
alto.data.vertices.foreach_set('co', A.ravel()); alto.data.update(); print('[oferenda] %d pétalas soltas' % soltas)
o = alto.copy(); o.data = alto.data.copy(); bpy.context.collection.objects.link(o); ativa(o)
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(o.data); bm.free()
d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, FACES / len(o.data.polygons)); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
m = o.data; m.use_auto_smooth = True; m.auto_smooth_angle = math.radians(50); m.polygons.foreach_set('use_smooth', np.ones(len(m.polygons), bool))
while m.uv_layers: m.uv_layers.remove(m.uv_layers[0])
m.uv_layers.new(name='uv'); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.0014, area_weight=.3); bpy.ops.object.mode_set(mode='OBJECT')

# A pintura: cor e metal da original, sem luz, vistas de cada ponto da malha nova.
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.device = 'CPU'; sc.view_settings.view_transform = 'Standard'
fonte = alto.data.materials[0]; nt = fonte.node_tree; tex = {n.image.name: n for n in nt.nodes if n.type == 'TEX_IMAGE'}; saida = [n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'][0]
emite = nt.nodes.new('ShaderNodeEmission'); nt.links.new(emite.outputs[0], saida.inputs[0]); sep = nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(tex['Image_1'].outputs[0], sep.inputs[0])
novo = bpy.data.materials.new('n'); novo.use_nodes = True; alvo = novo.node_tree.nodes.new('ShaderNodeTexImage'); novo.node_tree.nodes.active = alvo; m.materials.clear(); m.materials.append(novo)
def assa(nome, de, dados):
    i = bpy.data.images.new(nome, LADO, LADO, alpha=False, float_buffer=False); i.colorspace_settings.name = 'Non-Color' if dados else 'sRGB'; alvo.image = i; nt.links.new(de, emite.inputs[0]); ativa(o, alto)
    bpy.ops.object.bake(type='EMIT', use_selected_to_active=True, cage_extrusion=.008, max_ray_distance=.03, margin=10, use_clear=True); p = np.empty(LADO * LADO * 4, np.float32); i.pixels.foreach_get(p); return p.reshape(LADO, LADO, 4)
cor = assa('cor', tex['Image_0'].outputs[0], False); metal = assa('metal', sep.outputs[2], True)[..., 0]

m.calc_normals_split(); nl = len(m.loops); lv = np.empty(nl, int); m.loops.foreach_get('vertex_index', lv); uv = np.empty(nl * 2); m.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
ln = np.empty(nl * 3); m.loops.foreach_get('normal', ln); ln = ln.reshape(-1, 3); ln = np.c_[-ln[:, 0], ln[:, 2], -ln[:, 1]]; V = unity(pontos(m))
_, i, inv = np.unique(np.c_[lv, np.round(ln * 60).astype(int), np.round(uv * 8192).astype(int)], axis=0, return_index=True, return_inverse=True); T = inv.ravel().reshape(-1, 3)[:, ::-1]
F = unity(np.array(pavios))
with open(RES + 'oferenda.bytes', 'wb') as f:
    np.array([len(i), len(T)], '<i4').tofile(f); V[lv[i]].astype('<f4').tofile(f); ln[i].astype('<f4').tofile(f); uv[i].astype('<f4').tofile(f); T.astype('<i4').tofile(f)
    np.array([len(F)], '<i4').tofile(f); F.astype('<f4').tofile(f)
print('[oferenda] %d pontos, %d triângulos; de %s a %s; metal médio %.2f; %d velas' % (len(i), len(T), V.min(0).round(3), V.max(0).round(3), metal.mean(), len(F)))
for p in F: print('[oferenda] pavio', p.round(3))
q = cor.copy(); q[..., 3] = np.clip(metal, .004, 1); g = bpy.data.images.new('final', LADO, LADO, alpha=True); g.alpha_mode = 'CHANNEL_PACKED'; g.pixels.foreach_set(q.ravel()); g.filepath_raw = RES + 'oferenda_cor.png'; g.file_format = 'PNG'; g.save()
