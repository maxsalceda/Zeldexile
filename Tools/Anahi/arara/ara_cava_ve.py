"""Prova da cava do macacão (PECA=jaqueta no ambiente: a manga da jaqueta): leva o braço esquerdo (LADO=Right no ambiente: o direito) a várias posições, com a meia junta do ombro como no jogo, e mede em cada uma
  fura:   pontos da pele à vista que saíram por cima do pano (e quantos mm); buraco: pontos escondidos sem pano por cima; estica: quanto a aresta do pano cresce (99%).
  blender -b --factory-startup -P Tools/Anahi/arara/ara_cava_ve.py -- <pasta do fbx> [pasta das fotos] [poses]      (uns 25 s; com fotos, 40 s)"""
import bpy, sys, os, json, math, zlib, base64, numpy as np
from mathutils import Vector, Matrix, Quaternion
from mathutils.bvhtree import BVHTree
RAIZ = 'D:/19 - Zeldexile'; JT = RAIZ + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned'; ARG = sys.argv[sys.argv.index('--') + 1:]; PASTA = ARG[0]; FOTOS = ARG[1] if len(ARG) > 1 else ''; SO = ARG[2].split(',') if len(ARG) > 2 else None
# (cruza, alto): 0 ao lado, 90 à frente; e o avanço e a subida da clavícula, tudo em graus em relação ao peito
PECA = os.environ.get('PECA', 'macacao'); MALHA = {'macacao': 'Anahi_ArMacacao', 'jaqueta': 'Anahi_ArJaqueta'}[PECA]; LADO = os.environ.get('LADO', 'Left'); SG = 1 if LADO == 'Left' else -1
POSES = {'repouso': None, 'solto': (30, -75, 0, 0), 'cintura': (10, -45, 0, 0), 'frente': (90, 0, 10, 2), 'frente_alto': (85, 50, 10, 15), 'lado': (0, 0, 0, 4), 'lado_alto': (5, 55, 0, 18), 'guarda': (75, -45, 8, 0), 'cajado_arma': (104, 5, 22, 7), 'cajado_mira': (96, -8, 28, 9), 'cruza': (118, -10, 25, 5), 'tras': (-35, -50, -10, 0)}
bpy.ops.wm.read_factory_settings(use_empty=True); O = bpy.data.objects
bpy.ops.import_scene.fbx(filepath=JT + '/anahi.fbx'); arm = next(o for o in O if o.type == 'ARMATURE'); corpo = O['Anahi_Corpo']; antes = set(O)
bpy.ops.import_scene.fbx(filepath=PASTA + '/anahi_araraazul.fbx'); pano = O[MALHA]
for o in set(O) - antes:
    if o is not pano and o.type == 'MESH': o.hide_render = True
for o in (pano,):
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
    for m in o.modifiers:
        if m.type == 'ARMATURE': m.object = arm
peca = next(p for p in json.load(open(PASTA + '/anahi_araraazul.json', encoding='utf-8'))['pecas'] if p['id'] == 'araraazul_' + PECA); ZN = json.load(open(JT + '/anahi_rig.json', encoding='utf-8'))['zonas']
def tris(o): me = o.data; me.calc_loop_triangles(); t = np.empty(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get('vertices', t); return t.reshape(-1, 3)
def pos(o): e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); m = e.to_mesh(); v = np.empty(len(m.vertices) * 3); m.vertices.foreach_get('co', v); M = np.array(o.matrix_world); e.to_mesh_clear(); return v.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
def normais(P, F): n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); r = np.stack([np.bincount(F.ravel(), np.repeat(n[:, j], 3), len(P)) for j in range(3)], 1); return r / np.maximum(np.linalg.norm(r, axis=1, keepdims=True), 1e-12)
# a pele que o traje esconde
me = corpo.data; nl = len(me.loops); lv = np.empty(nl, int); me.loops.foreach_get('vertex_index', lv); uv = np.empty(nl * 2); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); u2 = np.empty(nl * 2); me.uv_layers[1].data.foreach_get('uv', u2)
L = peca.get('mascara_lado', 8); bits = np.unpackbits(np.frombuffer(zlib.decompress(base64.b64decode(peca['mascara'])), np.uint8), bitorder='little').reshape(L, L) if peca.get('mascara') else np.zeros((L, L), np.uint8); ij = np.clip((uv * L).astype(int), 0, L - 1); f = np.isin(np.floor(u2[0::2] * 256).astype(int), [ZN.index(z) for z in peca['cobre']]) | (bits[ij[:, 1], ij[:, 0]] > 0); sumida = np.ones(len(me.vertices), bool); sumida[lv[~f]] = False
FB, FP = tris(corpo), tris(pano); R3 = {b.name: b.matrix_local.to_3x3() for b in arm.data.bones}; BR = {b.name: b.head_local.copy() for b in arm.data.bones}
for pb in arm.pose.bones: pb.rotation_mode = 'QUATERNION'
XB0, XP0 = pos(corpo), pos(pano); MW = arm.matrix_world; wj = lambda n: np.array(MW @ BR[n]); JO = wj(LADO + 'Arm'); rep = Vector(wj(LADO + 'ForeArm') - JO).normalized()
A0 = np.unique(np.sort(np.vstack([FP[:, [0, 1]], FP[:, [1, 2]], FP[:, [2, 0]]]), 1), axis=0); perto = lambda X, r: np.linalg.norm(X - JO, axis=1) < r; vb, vp = perto(XB0, .15) & (XB0[:, 2] > JO[2] - .12), perto(XP0, .15); A1 = A0[vp[A0].all(1)]; l0 = np.linalg.norm(XP0[A1[:, 0]] - XP0[A1[:, 1]], axis=1); A1, l0 = A1[l0 > .0015], l0[l0 > .0015]
def poe(p):
    for pb in arm.pose.bones: pb.rotation_quaternion = (1, 0, 0, 0)
    if p:
        az, el, ca, cs = [math.radians(v) for v in p]; M3 = MW.to_3x3().normalized(); d = Vector((SG * math.cos(el) * math.cos(az), -math.cos(el) * math.sin(az), math.sin(el))); clav = (Matrix.Rotation(-SG * ca, 3, 'Z') @ Matrix.Rotation(-SG * cs, 3, 'Y')).to_quaternion()
        giro = (clav @ rep).rotation_difference(d); rel = clav.inverted() @ giro @ clav; meia = Quaternion().slerp(rel, .5)
        for n, q in ((LADO + 'Shoulder', clav), (LADO + 'Arm', rel), (LADO + 'ShoulderHalf', meia)): m = (M3.inverted() @ q.to_matrix() @ M3); arm.pose.bones[n].rotation_quaternion = (R3[n].transposed() @ m @ R3[n]).to_quaternion()
    bpy.context.view_layer.update()
def mede():
    B, P = pos(corpo), pos(pano); NB = normais(B, FB); T = BVHTree.FromPolygons(P.tolist(), FP.tolist()); fura = np.zeros(len(B)); nu = np.zeros(len(B), bool)
    for i in np.nonzero(vb)[0]:
        n = Vector(NB[i]); p = Vector(B[i])
        if sumida[i]: nu[i] = T.ray_cast(p - n * .024, n, .072)[0] is None
        else:
            h = T.ray_cast(p, -n, .03)
            if h[0] is not None and h[1] @ n > .2: fura[i] = h[3]
    return fura, nu, np.linalg.norm(P[A1[:, 0]] - P[A1[:, 1]], axis=1) / l0
if FOTOS:
    os.makedirs(FOTOS, exist_ok=True); import bmesh
    v = corpo.copy(); v.data = corpo.data.copy(); v.name = 'vista'; bpy.context.scene.collection.objects.link(v); bm = bmesh.new(); bm.from_mesh(v.data); bmesh.ops.delete(bm, geom=[q for q in bm.faces if all(sumida[w.index] for w in q.verts)], context='FACES'); bm.to_mesh(v.data); bm.free()
    for o in O:
        if o.type == 'MESH': o.hide_render = o.name not in ('vista', MALHA)
    im = pano.data.materials[0]; im.use_nodes = True; nt = im.node_tree; t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(JT + '/anahi_ar_%s_cor.png' % PECA); nt.nodes.active = t
    for mt in v.data.materials: mt.use_nodes = False; mt.diffuse_color = (.95, .62, .5, 1)
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; s = sc.display.shading; s.light = 'STUDIO'; s.color_type = 'TEXTURE'; sc.view_settings.view_transform = 'Standard'; sc.world = bpy.data.worlds.new('w'); s.show_backface_culling = True; s.background_type = 'VIEWPORT'; s.background_color = (.6, .66, .7); cam = O.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = .42; sc.render.resolution_x = sc.render.resolution_y = 380
mt = bpy.data.materials.new('traco'); mt.diffuse_color = (0, 0, 0, 1); trc = O.new('traco', bpy.data.meshes.new('traco')); sc.collection.objects.link(trc) if FOTOS else None
def traco():
    """o traço do jogo: a malha do avesso, 1,5 mm maior e preta. Forro que passa por cima do tecido vira mancha escura"""
    P = pos(pano); velha = trc.data; trc.data = bpy.data.meshes.new('traco'); trc.data.from_pydata((P + normais(P, FP) * .0015).tolist(), [], FP[:, ::-1].tolist()); trc.data.materials.append(mt); bpy.data.meshes.remove(velha)
base = None; feitas = []; pior = [0, 0]
for nome, p in POSES.items():
    if SO and nome not in SO and nome != 'repouso': continue
    poe(p); fu, nu, es = mede()
    if base is None: base = (fu, nu)
    novo = (fu > .0008) & (base[0] < .0008); bur = nu & ~base[1]; q = fu[novo] * 1e3; pior = [pior[0] + int(novo.sum()), pior[1] + int(bur.sum())]
    print('[cava] %-12s fura %4d (até %4.1f mm)  buraco %4d  estica %.2f' % (nome, novo.sum(), q.max() if len(q) else 0, bur.sum(), np.percentile(es, 99)) + ('   (no repouso: %d e %d de %d)' % ((fu > .0008).sum(), nu.sum(), vb.sum()) if p is None else ''))
    if FOTOS:
        traco()
        for k, d in enumerate(((.25, -1, .1), (1, -.25, .15), (.5, 1, .3))): d = Vector((SG * d[0], d[1], d[2])).normalized(); cam.location = Vector(JO) + Vector((-.03 * SG, 0, -.02)) + d * 3; cam.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); sc.render.filepath = '%s/%02d_%d.png' % (FOTOS, len(feitas), k); bpy.ops.render.render(write_still=True)
        feitas.append(nome)
print('[cava] soma: fura %d, buraco %d' % tuple(pior))
if FOTOS: open(FOTOS + '/nomes.txt', 'w').write('\n'.join(feitas))
