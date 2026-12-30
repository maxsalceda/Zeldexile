"""Junta as cinco peças do Traje da Corticeira com o esqueleto dela e exporta para o jogo.
  blender -b --factory-startup -P Tools/Anahi/corticeira/cor_exporta.py -- <pasta do jogo ou -> [pasta das fotos] [vistas]
Precisa de cor_modelo.py e cor_pinta.py antes. Os ossos Saia* vão pendurados em Hips; no jogo quem os cria é o KayaRig, e quem os move, o PetalSkirt."""
import bpy, sys, os, json, shutil, time, math
sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
t0 = time.time(); ENT = A.OUT + '/corticeira'; ARG = sys.argv[sys.argv.index('--') + 1:]; JOGO = ARG[0]; FOTOS = ARG[1] if len(ARG) > 1 else ''; VISTAS = ARG[2].split(',') if len(ARG) > 2 else ['frente', '34', 'esq', 'costas']
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a53.blend'); O = bpy.data.objects; arm = O['Anahi']; COR = O['Anahi_Corpo'].data.color_attributes[0].name; MASC = json.load(open(ENT + '/mascaras.json')); saia = json.load(open(ENT + '/saia.json'))
assert np.allclose(np.array(arm.matrix_world), np.eye(4), atol=1e-5), arm.matrix_world
# ---- ossos da saia
bpy.ops.object.select_all(action='DESELECT'); arm.hide_set(False); arm.select_set(True); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
for i, col in enumerate(saia['nos']):
    pai = eb['Hips']
    for j in range(len(col) - 1): b = eb.new('Saia%02d_%d' % (i, j)); b.head = col[j]; b.tail = col[j + 1]; b.parent = pai; b.use_connect = False; b.align_roll(Vector((math.sin(math.radians(saia['colunas'][i])), -math.cos(math.radians(saia['colunas'][i])), 0))); pai = b
bpy.ops.object.mode_set(mode='OBJECT')
# ---- malhas
MAT = {}
def material(tex, pasta):
    if tex not in MAT: m = MAT[tex] = bpy.data.materials.new(tex); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); im = nt.nodes.new('ShaderNodeTexImage'); im.image = bpy.data.images.load('%s/%s.png' % (pasta, tex)); e = nt.nodes.new('ShaderNodeEmission'); s = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(im.outputs[0], e.inputs[0]); nt.links.new(e.outputs[0], s.inputs[0]); nt.nodes.active = im
    return MAT[tex]
def objeto(nome, X, F, UVc, N, cor, tex, W=None, ossos=None):
    me = bpy.data.meshes.new(nome); me.from_pydata(X.tolist(), [], F.tolist()); o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o); assert len(me.polygons) == len(F)
    me.uv_layers.new(name='UVMap').data.foreach_set('uv', UVc.astype(np.float32).ravel()); me.materials.append(material(tex, ENT + '/tex')); me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); me.use_auto_smooth = True; me.auto_smooth_angle = np.pi; me.normals_split_custom_set_from_vertices(unit(N).tolist()); me.color_attributes.new(COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor.astype(np.float32).ravel())
    if W is not None: us = np.nonzero((W > 1e-4).any(0))[0]; U.poe_pesos(o, W[:, us], [str(ossos[j]) for j in us]); o.modifiers.new('Armature', 'ARMATURE').object = arm; o.parent = arm
    return o
J = {k: np.array(v) for k, v in json.load(open(A.OUT + '/a20_rig.json', encoding='utf-8'))['juntas'].items()}
LUG = dict(peitoral='tronco', calca='pernas', botas='pes', luvas='maos', diadema='cabeca'); NM = dict(peitoral='Peitoral', calca='Calca', botas='Botas', luvas='Luvas', diadema='Diadema'); pecas = []; saem = []; casca = []
for k in LUG:
    z = np.load('%s/%s.npz' % (ENT, k)); X, F, N = z['X'], z['F'], z['N']; a = np.linalg.norm(np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]), axis=1); ok = a > 1e-12; F = F[ok]; UV = z['UV'][ok]; cor = np.ones((len(X), 4)); cor[:, 3] = z['alfa']
    if k == 'botas': cor[:, 2] = np.clip((X[:, 2] + .004) / .030, 0, 1)
    tex = 'anahi_co_%s_cor' % k; nome = 'Anahi_Co' + NM[k]; saem.append(objeto(nome, X, F, UV, N, cor, tex, z['W'], z['ossos'])); p = dict(id='corticeira_' + k, malha=nome, lugar=LUG[k], materiais=[tex], cobre=[], guardada=True, sola=0.); p.update(MASC.get(k, {}))
    if k == 'peitoral': p['fecha'] = 'cima'; casca = [(X, F)]
    if k == 'calca': p['fecha'] = 'baixo'
    if k == 'botas': p['sola'] = .0195
    if k == 'luvas': p['braco'] = .006
    if k in ('botas', 'luvas'):
        Xp, Np = X.copy(), N.copy()
        if k == 'luvas':
            for s, L in ((1, 'Left'), (-1, 'Right')):
                q = X[:, 0] * s > 0; a_, b_ = J[L + 'ForeArm'], J[L + 'Hand']; d = unit(b_ - a_); v = np.array([s * .75, -.25, .6]); e = unit(v - d * (v @ d)); M = np.stack([np.cross(-e, d), -(-e) * -1 * -1, d]) if False else np.stack([np.cross(e, d) * -1, -e, d]); assert abs(abs(np.linalg.det(M)) - 1) < 1e-6
                if np.linalg.det(M) < 0: M[0] *= -1
                Xp[q] = (X[q] - b_) @ M.T + [s * -.075, 0, .3]; Np[q] = N[q] @ M.T
        p['par'] = nome + 'Par'; saem.append(objeto(p['par'], Xp, F, UV, Np, cor, tex))
    pecas.append(p); print('[exp] %s: %d faces' % (nome, len(F)))
# ---- a correia do escudo, assentada sobre o corpete e a pele do ombro
c0 = O['Anahi_Correia']; c1 = c0.copy(); c1.data = c0.data.copy(); c1.name = c1.data.name = 'Anahi_CoCorreia'; bpy.context.scene.collection.objects.link(c1); X = U.co(c1); body = U.co(O['Anahi_Corpo']); fb = U.tris(O['Anahi_Corpo'])[0]
alvo = BVHTree.FromPolygons(np.vstack([body, casca[0][0]]).tolist(), np.vstack([fb, casca[0][1] + len(body)]).tolist()); corpo = BVHTree.FromPolygons(body.tolist(), fb.tolist()); d = np.zeros(len(X)); Nc = np.zeros_like(X); alt = np.zeros(len(X))
for i, p in enumerate(X.tolist()):
    h = corpo.find_nearest(Vector(p)); n = Vector(p) - h[0]; n = (n if (n @ h[1]) > 0 else Vector(h[1])).normalized(); Nc[i] = n; q = alvo.ray_cast(Vector(p) + n * .03, -n); t = h[3]; alt[i] = q[3] - .03 if q[0] and q[3] < .06 else t
D = np.sqrt(((X[:, None, :] - X[None, ::1]) ** 2).sum(-1)) if len(X) < 5000 else None
if D is not None: viz = D < .020; m = np.where(viz, alt[None], 9.).min(1); mv = np.clip(.0012 - m, -.012, .012); w = np.exp(-(D / .030) ** 2); mv = (w @ mv) / w.sum(1); Nm = unit(w @ Nc)
else: raise SystemExit('correia grande demais: %d' % len(X))
Y = X + Nm * mv[:, None]; c1.data.calc_normals_split(); lv = np.empty(len(c1.data.loops), int); c1.data.loops.foreach_get('vertex_index', lv); ln = np.empty(len(lv) * 3); c1.data.loops.foreach_get('normal', ln); NV = np.zeros_like(X); NV[lv] = ln.reshape(-1, 3); c1.data.vertices.foreach_set('co', Y.astype(np.float32).ravel()); c1.data.update(); c1.data.normals_split_custom_set_from_vertices(NV.tolist())
if c1.data.shape_keys: bpy.context.view_layer.objects.active = c1; c1.shape_key_clear()
if not len(c1.data.materials): c1.data.materials.append(bpy.data.materials.new('correia'))
tras = (np.abs(X[:, 0]) < .05) & (X[:, 1] > .03); costas = float(np.median((Y - X)[tras, 1])); saem.append(c1); pecas.append(dict(id='corticeira_correia', malha='Anahi_CoCorreia', lugar='costas', materiais=['anahi_correia_cor'], versao_de='correia', com='corticeira_peitoral', costas=round(costas, 4), cobre=[], guardada=True, sola=0.)); print('[exp] correia: %d pontos, move %.1f a %.1f mm, costas %.1f' % (len(X), mv.min() * 1000, mv.max() * 1000, costas * 1000))
# ---- o rabo de cavalo debaixo de um chapéu (só o Jacarandá tem um: jac_exporta.py troca este False). O cabelo solto cabe na copa como é
CHAPEU = False
import an_chapeu
if CHAPEU and an_chapeu.rabo(O['Anahi_Cabelo']).any():
    z = np.load(ENT + '/chapeu.npz'); ro = O['Anahi_Rosto']; g_, prende = an_chapeu.guarda(an_chapeu.le(O['Anahi_Cabelo']), z['X'].astype(float), z['F'], BVHTree.FromPolygons(U.co(ro).tolist(), U.tris(ro)[0].tolist()), an_chapeu.meio_do_rabo(arm)); material('anahi_cabelo_cor', A.OUT + '/tex')
    saem.append(objeto('Anahi_JaCabelo', g_['X'], g_['F'], g_['UVL'], g_['N'], g_['cor'], 'anahi_cabelo_cor', g_['W'], g_['ossos'])); pecas.append(dict(id='jacaranda_cabelo', malha='Anahi_JaCabelo', lugar='cabelo', materiais=['anahi_cabelo_cor'], versao_de='cabelo', com='jacaranda_chapeu', prende=round(prende, 3), cobre=[], guardada=True, sola=0.))
# ---- exporta
import an_porte; an_porte.aplica(arm, J)
if JOGO != '-':
    bpy.ops.object.select_all(action='DESELECT'); arm.data.pose_position = 'REST'; [o.select_set(True) for o in saem + [arm]]; bpy.context.view_layer.objects.active = arm; f = JOGO + '/anahi_corticeira.fbx'
    bpy.ops.export_scene.fbx(filepath=f, use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_armature_deform_only=False, colors_type='LINEAR')
    json.dump({'pecas': pecas}, open(JOGO + '/anahi_corticeira.json', 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
    for t in ['anahi_co_%s_cor' % k for k in LUG]: shutil.copyfile('%s/tex/%s.png' % (ENT, t), '%s/%s.png' % (JOGO, t))
    print('[exp] anahi_corticeira.fbx %.1f MB (%.0f s)' % (os.path.getsize(f) / 1e6, time.time() - t0))
# ---- fotos, com a pele escondida como no jogo
if FOTOS:
    import base64, zlib
    os.makedirs(FOTOS, exist_ok=True); b = O['Anahi_Corpo']; me = b.data; zonas = json.load(open(A.RAIZ + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/anahi_rig.json', encoding='utf-8'))['zonas']; nl = len(me.loops); uv = np.empty(nl * 2); me.uv_layers['UVMap'].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); u2 = np.empty(nl * 2); me.uv_layers['UV2'].data.foreach_get('uv', u2); z = np.floor(u2[0::2] * 256).astype(int); lv = np.empty(nl, int); me.loops.foreach_get('vertex_index', lv); fora = np.zeros(nl, bool)
    for p in pecas:
        fora |= np.isin(z, [zonas.index(q) for q in p['cobre']])
        if p.get('mascara'): L = p['mascara_lado']; bits = np.unpackbits(np.frombuffer(zlib.decompress(base64.b64decode(p['mascara'])), np.uint8), bitorder='little').reshape(L, L); ij = np.clip((uv * L).astype(int), 0, L - 1); fora |= bits[ij[:, 1], ij[:, 0]] > 0
    vfora = np.zeros(len(me.vertices), bool); vfora[lv[fora]] = True; import bmesh; bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); some = [f for f in bm.faces if all(vfora[v.index] for v in f.verts)]; print('[exp] pele escondida: %d de %d faces' % (len(some), len(bm.faces))); bmesh.ops.delete(bm, geom=some, context='FACES'); bm.to_mesh(me); bm.free()
    T = A.OUT + '/tex'; JT = A.RAIZ + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned'
    def pinta(o, texs):
        for i, t in enumerate(texs):
            if t and i < len(o.data.materials): o.data.materials[i] = material(t, ENT + '/tex' if '_corticeira_' in t else JT)
    idx = np.empty(len(me.polygons), int); me.polygons.foreach_get('material_index', idx); pinta(b, ['anahi_corpo_lisa_cor', None, 'anahi_maos_cor']); pinta(O['Anahi_Cabelo'], ['anahi_cabelo_cor']); pinta(c1, ['anahi_correia_cor'])
    ver = {b.name, 'Anahi_Rosto', 'Anahi_Olhos'} | (set() if O.get('Anahi_JaCabelo') else {'Anahi_Cabelo'}) | {o.name for o in saem if not o.name.endswith('Par')}
    if 'semcorreia' in VISTAS: ver.discard('Anahi_CoCorreia')
    for o in bpy.data.objects:
        if o.type == 'MESH': o.hide_render = o.name not in ver
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; s = sc.display.shading; s.light = 'STUDIO'; s.color_type = 'TEXTURE'; s.show_object_outline = True; s.show_cavity = False; sc.view_settings.view_transform = 'Standard'; sc.display.render_aa = '8'; sc.render.film_transparent = False; s.show_backface_culling = True; sc.world = sc.world or bpy.data.worlds.new('w'); s.background_type = 'VIEWPORT'; s.background_color = (.62, .68, .72)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'
    V = {'frente': ((0, -1, .02), .86, 1.85, (760, 1500)), '34': ((.7, -.75, .05), .86, 1.85, (760, 1500)), 'esq': ((1, 0, .02), .86, 1.85, (760, 1500)), 'costas': ((0, 1, .02), .86, 1.85, (760, 1500)), 'dir': ((-1, -.1, .02), .86, 1.85, (760, 1500)), '34t': ((-.7, .75, .05), .86, 1.85, (760, 1500)), 'busto': ((.25, -1, .05), 1.27, .52, (900, 900)), 'bustot': ((.2, 1, .1), 1.22, .55, (900, 900)), 'quadril': ((.3, -1, .05), .90, .62, (900, 900)), 'pes': ((.6, -1, .35), .22, .62, (900, 900)), 'rosto': ((.45, -1, .1), 1.60, .34, (900, 900)), 'mao': ((1, -.6, .1), .93, .45, (900, 900)), 'ombro': ((.9, -.7, .35), 1.32, .36, (900, 900))}
    for v in VISTAS:
        if v not in V: continue
        d, h, esc, res = V[v]; d = Vector(d).normalized(); al = Vector((.36 if v == 'mao' else .12 if v == 'ombro' else 0, 0, h)); cam.location = al + d * 4; cam.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); cam.data.ortho_scale = esc; sc.render.resolution_x, sc.render.resolution_y = res; sc.render.filepath = '%s/%s.png' % (FOTOS, v); bpy.ops.render.render(write_still=True)
    print('[exp] fotos (%.0f s)' % (time.time() - t0))
