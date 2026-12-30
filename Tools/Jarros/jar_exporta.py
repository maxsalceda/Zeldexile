"""Os quatro jarros de cerâmica: separa as peças de Art/Jarros/jarros.glb (Meshy, todas numa malha só), reduz, dá a cada um a sua altura e o pé em y = 0.
  bash Tools/Jarros/refaz.sh [pasta das provas]   -> Resources/Models/Props/jarros.bytes e jarros_cor.png (uma pintura para os quatro; alfa: metal, nenhum)
Como no atabaque, a malha reduzida é aberta de novo e a pintura é projetada nela a partir da original.
Formato (World/Region/JarModels.cs), na ordem de JARROS: int pontos, int triângulos, pontos (3 float), normais (3 float), uv (2 float), triângulos (3 int);
depois int anéis e, de cada anel do pé à tampa: altura, raio da parede (sem as alças) e raio de tudo (com elas)."""
import bpy, bmesh, numpy as np, math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
R = 'D:/19 - Zeldexile'; RES = R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Props/'
FACES, LADO, ANEIS = 30000, 2048, 13          # triângulos dos quatro juntos, lado da pintura, anéis do perfil
JARROS = {  # nome no jogo: (à direita?, em cima?), altura em metros
    'laranja': ((False, True), .60), 'branco': ((True, True), .66), 'azul': ((False, False), .62), 'escuro': ((True, False), .50)}
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=R + '/Art/Jarros/jarros.glb')
def ativa(o, *outros):
    bpy.ops.object.select_all(action='DESELECT')
    for x in (o, *outros): x.select_set(True)
    bpy.context.view_layer.objects.active = o
alto = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]; ativa(alto); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
o = alto.copy(); o.data = alto.data.copy(); bpy.context.collection.objects.link(o); ativa(o)
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(o.data); bm.free()
d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, FACES / len(o.data.polygons)); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
m = o.data; m.use_auto_smooth = True; m.auto_smooth_angle = math.radians(50); m.polygons.foreach_set('use_smooth', np.ones(len(m.polygons), bool))
while m.uv_layers: m.uv_layers.remove(m.uv_layers[0])
m.uv_layers.new(name='uv'); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.0016, area_weight=.3); bpy.ops.object.mode_set(mode='OBJECT')

# A pintura: a cor da original, sem luz, vista de cada ponto da malha nova.
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.device = 'CPU'; sc.view_settings.view_transform = 'Standard'
nt = alto.data.materials[0].node_tree; bsdf = [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'][0]; saida = [n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'][0]
emite = nt.nodes.new('ShaderNodeEmission'); nt.links.new(bsdf.inputs['Base Color'].links[0].from_socket, emite.inputs[0]); nt.links.new(emite.outputs[0], saida.inputs[0])
novo = bpy.data.materials.new('n'); novo.use_nodes = True; alvo = novo.node_tree.nodes.new('ShaderNodeTexImage'); novo.node_tree.nodes.active = alvo; m.materials.clear(); m.materials.append(novo)
i = bpy.data.images.new('cor', LADO, LADO, alpha=False); alvo.image = i; ativa(o, alto)
bpy.ops.object.bake(type='EMIT', use_selected_to_active=True, cage_extrusion=.012, max_ray_distance=.04, margin=12, use_clear=True); q = np.empty(LADO * LADO * 4, np.float32); i.pixels.foreach_get(q); q[3::4] = 0
g = bpy.data.images.new('final', LADO, LADO, alpha=True); g.alpha_mode = 'CHANNEL_PACKED'; g.pixels.foreach_set(q); g.filepath_raw = RES + 'jarros_cor.png'; g.file_format = 'PNG'; g.save(); q = q.reshape(LADO, LADO, 4)

P = np.empty(len(m.vertices) * 3); m.vertices.foreach_get('co', P); P = P.reshape(-1, 3); m.calc_normals_split(); nl = len(m.loops); lv = np.empty(nl, int); m.loops.foreach_get('vertex_index', lv)
uv = np.empty(nl * 2); m.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); ln = np.empty(nl * 3); m.loops.foreach_get('normal', ln); ln = ln.reshape(-1, 3)
F = lv.reshape(-1, 3); C = P[F].mean(1); qual = np.c_[C[:, 0] > np.where(C[:, 2] > 0, .016, -.095), C[:, 2] > 0]
with open(RES + 'jarros.bytes', 'wb') as f:
    for nome, (lado, altura) in JARROS.items():
        sel = np.flatnonzero((qual == lado).all(1)); L = (sel[:, None] * 3 + np.arange(3)).ravel(); X = P[lv[L]]; pe, esc = X[:, 2].min(), altura / np.ptp(X[:, 2])
        base = X[X[:, 2] < pe + .06]; eixo = (base[:, :2].min(0) + base[:, :2].max(0)) / 2      # em pé sobre o meio do pé
        V = np.c_[-(X[:, 0] - eixo[0]), X[:, 2] - pe, -(X[:, 1] - eixo[1])] * esc; N = np.c_[-ln[L, 0], ln[L, 2], -ln[L, 1]]; U = uv[L]
        _, k, inv = np.unique(np.c_[lv[L], np.round(N * 60).astype(int), np.round(U * 8192).astype(int)], axis=0, return_index=True, return_inverse=True); T = inv.ravel().reshape(-1, 3)[:, ::-1]
        # O perfil: de fora para o eixo, em volta; a parede é o raio do meio, que as duas alças não alteram.
        bvh = BVHTree.FromPolygons([Vector(p) for p in V[k].tolist()], T.tolist()); aneis = []
        for h in np.linspace(.012, .985, ANEIS) * altura:
            raios = []
            for a in np.arange(96) * math.tau / 96:
                r = Vector((math.cos(a), 0, math.sin(a))); acha = bvh.ray_cast(r * 2 + Vector((0, h, 0)), -r, 2); raios.append(math.hypot(acha[0].x, acha[0].z) if acha[0] else 0)
            aneis.append((h, np.median(raios), max(raios)))
        aneis[0] = (0, *aneis[0][1:]); aneis[-1] = (altura, *aneis[-1][1:])
        np.array([len(k), len(T)], '<i4').tofile(f); V[k].astype('<f4').tofile(f); N[k].astype('<f4').tofile(f); U[k].astype('<f4').tofile(f); T.astype('<i4').tofile(f)
        np.array([ANEIS], '<i4').tofile(f); np.array(aneis, '<f4').tofile(f)
        u = (U * LADO).astype(int) % LADO; cor = np.median(q[u[:, 1], u[:, 0], :3], axis=0)
        print('[jarros] %-8s %d pontos, %d triângulos; %s m; cor do meio %s' % (nome, len(k), len(T), np.ptp(V, axis=0).round(3), cor.round(2)))
        print('[jarros]   perfil', ' '.join('%.2f:%.3f/%.3f' % t for t in aneis))
