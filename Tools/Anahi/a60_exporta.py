"""a60: exporta a Anahí para o jogo: anahi.fbx, anahi_rig.json, anahi_repouso.json e as texturas. Mesmas camadas de dados do k53 (Kaya).
blender -b --factory-startup -P Tools/Anahi/a60_exporta.py [-- pasta Skinned de destino]"""
import sys, os, json, shutil; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, bpy
import numpy as np
JOGO = sys.argv[sys.argv.index('--') + 1] if '--' in sys.argv else 'D:/zx-copia-anahi/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned'
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a53.blend'); O = bpy.data.objects; arm = O['Anahi']
K = json.load(open(A.RAIZ + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/kaya_rig.json', encoding='utf-8')); RK = json.load(open(A.KAYA + '/k52_rig.json', encoding='utf-8')); R = json.load(open(A.OUT + '/a20_rig.json', encoding='utf-8')); CAB = json.load(open(A.OUT + '/a53.json', encoding='utf-8')); z30 = np.load(A.OUT + '/a30.npz')
ZN = K['zonas']; J = {k: np.array(v) for k, v in R['juntas'].items()}; Q = {k: np.array(v) for k, v in R['quadros'].items()}
def loops(me): lv = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', lv); return lv
# ---- corpo: sem a parte vazia do rosto antigo; a zona é por vértice (o corte do pescoço misturou algumas)
c = O['Anahi_Corpo']; me = c.data; mi = np.zeros(len(me.polygons), int); me.polygons.foreach_get('material_index', mi); assert not (mi == 1).any(); mi[mi == 2] = 1; me.materials.pop(index=1); me.polygons.foreach_set('material_index', mi)
lv = loops(me); uv = np.zeros(len(lv) * 2); me.uv_layers['UV2'].data.foreach_get('uv', uv); q = uv[0::2] * 256 - .5; zv = np.full(len(me.vertices), -1.); o = np.argsort(np.abs(q - q.round())); zv[lv[o[::-1]]] = q[o[::-1]]; zv = zv.round(); X = U.co(c)
borda = X[:, 2] > 1.357 + (X[:, 1] + .045) * .29 + .010 - 5e-5; zv[borda] = ZN.index('pescoco_baixo'); uv[0::2] = (zv[lv] + .5) / 256; uv[1::2] = .5; me.uv_layers['UV2'].data.foreach_set('uv', uv.astype(np.float32)); print('[a60] zonas do corpo:', len(np.unique(zv)), 'anel', int(borda.sum()))
# ---- junto ao anel a pele não recua sob a camisa: a cabeça não recua, e a emenda abriria
g_ = X[:, 2] - (1.357 + (X[:, 1] + .045) * .29); per = np.clip((.004 - g_) / .022, 0, 1); per = np.where(np.hypot(X[:, 0], X[:, 1]) < .16, per, 1); u3 = np.zeros(len(lv) * 2); me.uv_layers['UV3'].data.foreach_get('uv', u3); print('[a60] recuo perto do anel era até %.3f' % u3[0::2][borda[lv]].max()); u3 *= np.repeat(per[lv], 2); me.uv_layers['UV3'].data.foreach_set('uv', u3.astype(np.float32))
# ---- cabelo: o que um chapéu esconde
h = O['Anahi_Cabelo'].data; Xh = U.co(O['Anahi_Cabelo']); zh = np.where(Xh[:, 2] > 1.600, ZN.index('cabelo_alto'), ZN.index('cabelo_baixo')); lv = loops(h); h.uv_layers.new(name='UV2').data.foreach_set('uv', np.stack([(zh[lv] + .5) / 256, np.full(len(lv), .5)], 1).ravel()); h.uv_layers.active = h.uv_layers['UVMap']
# ---- peças
if not len(O['Anahi_Correia'].data.materials): O['Anahi_Correia'].data.materials.append(bpy.data.materials.new('correia'))
troca = {'kaya_traje_cor': 'anahi_traje_cor'}; PECAS = []
for p in K['pecas']:
    p = dict(p); p['malha'] = p['malha'].replace('Kaya', 'Anahi'); p['materiais'] = [m.replace('kaya', 'anahi') for m in p['materiais']]
    if p['id'] == 'corpo': p['materiais'] = ['anahi_corpo_cor', 'anahi_maos_cor']
    if p['id'] == 'cabelo': p['materiais'] = ['anahi_cabelo_cor']
    if p['id'] == 'alpercatas': p['sola'] = round(max(0., -float(U.co(O['Anahi_Alpercatas'])[:, 2].min())), 4)
    if p['id'] in ('camisa_de_linho', 'calca_de_algodao'): p['fecha'] = 'cima' if p['id'] == 'camisa_de_linho' else 'baixo'          # que roupa de baixo some (a35_pinta.py)
    PECAS.append(p)
    if p['id'] == 'corpo': PECAS += [dict(id='rosto', malha='Anahi_Rosto', lugar='rosto', materiais=['anahi_rosto_cor', 'anahi_boca_cor', 'anahi_tracos_cor'], cobre=[], sola=0.), dict(id='olhos', malha='Anahi_Olhos', lugar='olhos', materiais=['anahi_olhos_cor'], cobre=[], sola=0.)]
for p in PECAS:
    o = O[p['malha']]; o.data.name = p['malha']; q = np.zeros(len(o.data.polygons), int); o.data.polygons.foreach_get('material_index', q); q = np.bincount(q, minlength=len(p['materiais'])); assert len(o.material_slots) == len(p['materiais']) and (np.diff(q) < 0).all(), (p['id'], q); print('[a60] %-17s %6d vértices, partes %s' % (p['id'], len(o.data.vertices), q.tolist()))
    for i, m in enumerate(p['materiais']): assert os.path.exists('%s/tex/%s.png' % (A.OUT, m)), m
    W, g = U.matriz_pesos(o); fora = [n for n in np.array(g)[W.any(0)] if n not in arm.data.bones]; assert not fora, fora; assert np.abs(W.sum(1) - 1).max() < 2e-3, (p['id'], W.sum(1).min())
    if o.data.shape_keys:
        for k in o.data.shape_keys.key_blocks: k.value = 0
# ---- normais das formas (o exportador do Blender grava zeros): as da roupa são as do Kaya; as do rosto, da própria malha
NORM = np.load(A.KAYA + '/k52_normais.npz'); ro = O['Anahi_Rosto']; Xr = U.co(ro); Fr = U.tris(ro)[0]; rot = z30['rot']; nP = len(rot); u = (z30['X'] - z30['T']) / float(z30['S'])
def normal(P): N = np.zeros_like(P); f = np.cross(P[Fr[:, 1]] - P[Fr[:, 0]], P[Fr[:, 2]] - P[Fr[:, 0]]); [np.add.at(N, Fr[:, j], f) for j in range(3)]; return N / np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]
N0 = normal(Xr); ex = lambda cx, cz, rx, rz: np.clip((1.35 - np.hypot((np.abs(u[:, 0]) - cx) / rx, (u[:, 2] - cz) / rz)) / .55, 0, 1); calma = np.zeros(len(Xr)); q = np.maximum(np.maximum(ex(.20, .285, .13, .09), ex(0, -.05, .13, .07)), ex(.20, .40, .15, .04) * .7); calma[:nP] = q * q * (3 - 2 * q) * (rot < 40) * (u[:, 1] < -.1); calma[nP:] = 1
def forma(o, nome):
    if o.name != 'Anahi_Rosto': return NORM['%s|%s' % (o.name.split('_')[1], nome)]
    if nome not in INTEIRA: P = np.zeros(len(Xr) * 3); o.data.shape_keys.key_blocks[nome].data.foreach_get('co', P); INTEIRA[nome] = (normal(P.reshape(-1, 3)) - N0) * (1 - .85 * calma)[:, None]
    return INTEIRA[nome]
INTEIRA = {}; [forma(ro, k.name) for k in ro.data.shape_keys.key_blocks[1:]]          # antes de an_ossos.rosto: a normal é a da expressão inteira, não a do que sobra dela
import io_scene_fbx.export_fbx_bin as EX
formas_, vetor_ = EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array; fila = []
def formas_com_nome(root, me_obj, me, dados, *resto):
    if me in dados.data_deformers_shape:
        for f, (_, _, _, quem) in dados.data_deformers_shape[me][2].items(): fila.append(forma(me_obj.bdata, f.name)[np.asarray(quem)])
    formas_(root, me_obj, me, dados, *resto); assert not fila, 'sobraram normais de formas'
def vetor_com_normal(elem, nome_e, valores):
    if fila and nome_e == b'Normals': n_ = fila.pop(0); assert n_.size == valores.size; valores = n_.astype(np.float64).ravel()
    return vetor_(elem, nome_e, valores)
EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array = formas_com_nome, vetor_com_normal
sys.path.insert(0, A.RAIZ + '/Tools'); import umbigo, kaya_cabelo; umbigo.esculpe(O['Anahi_Corpo'], 'anahi', kaya_cabelo.COR)
import an_porte; pe_ = X[(X[:, 2] < .025) & (X[:, 0] > 0)]; an_porte.aplica(arm, J); J = an_porte.juntas(J)
import an_ossos; an_ossos.rosto(arm, ro)
bpy.ops.object.select_all(action='DESELECT'); [O[p['malha']].select_set(True) for p in PECAS]; arm.select_set(True); bpy.context.view_layer.objects.active = arm; arm.data.pose_position = 'REST'; os.makedirs(JOGO, exist_ok=True)
bpy.ops.export_scene.fbx(filepath=JOGO + '/anahi.fbx', use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_armature_deform_only=False, colors_type='LINEAR')
# ---- repouso: giros iguais aos do Kaya, posições dela
nuc = set(K['nucleo']); rep = []
for b in RK['repouso']:
    if b['name'] not in nuc: continue
    b = dict(b); pai = b['parent']; b['pos'] = [float(v) for v in ((Q[pai].T @ (J[b['name']] - J[pai])) * [-1, 1, 1] if pai else [-J['Hips'][0], J['Hips'][2], -J['Hips'][1]])]; rep.append(b)
json.dump({'bones': rep}, open(JOGO + '/anahi_repouso.json', 'w', encoding='utf-8'), indent=1)
un = lambda p: [round(float(-p[0]), 5), round(float(p[2]), 5), round(float(-p[1]), 5)]; CG = z30['CG']; pe = pe_; tor = J['LeftFoot']
d = dict(K); d['altura'] = round(float(z30['X'][:, 2].max()), 4); d['ossos'] = len(arm.data.bones); d['pecas'] = PECAS; d['mechas'] = []; d['corretivos'] = [dict(k, malhas=[m.replace('Kaya', 'Anahi') for m in k['malhas']]) for k in K['corretivos']]; d.update(CAB); d['panos'] = json.load(open(A.RAIZ + '/Tools/Anahi/panos.json', encoding='utf-8'))['panos']
d['olhos'] = [dict(osso='LeftEye', centro=un(CG), raio=round(float(z30['R']), 5), fora=24, dentro=22, cima=16, baixo=18), dict(osso='RightEye', centro=un(CG * [-1, 1, 1]), raio=round(float(z30['R']), 5), fora=24, dentro=22, cima=16, baixo=18)]
d['medidas'] = dict(calcanhar=round(float(pe[:, 1].max() - tor[1]), 4), ponta_pe=round(float(tor[1] - pe[:, 1].min()), 4), quadril=round(float(J['Hips'][2]), 4), ombro=round(float(J['LeftArm'][2]), 4), olhos=round(float(CG[2]), 4), escudo=.055)     # escudo: quanto mais baixo que a presilha, para a borda não cortar o cabelo na nuca
an_porte.ficha(d); an_ossos.ficha(d)
json.dump(d, open(JOGO + '/anahi_rig.json', 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
for f in sorted(os.listdir(A.OUT + '/tex')):
    if f.startswith('anahi_') and f.endswith('_cor.png'): shutil.copyfile('%s/tex/%s' % (A.OUT, f), '%s/%s' % (JOGO, f))
arm.data.pose_position = 'POSE'; bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/anahi_ossos.blend', copy=True, compress=True)          # para animar: corpo, rosto e cabelo com todos os ossos
print('[a60] altura %.3f, %d ossos, medidas %s; fbx %.1f MB' % (d['altura'], d['ossos'], d['medidas'], os.path.getsize(JOGO + '/anahi.fbx') / 1e6))
