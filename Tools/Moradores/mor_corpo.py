"""Prepara um morador para o jogo a partir do esqueleto da Meshy (Art/Meshy/moradores/<nome>_rig.fbx):
solda a malha, refaz as normais, cria duas versões leves para longe e o rosto que se mexe (mor_rosto_vivo.py): olhos
refeitos, boca fechada com corte de verdade, sete formas e a ficha <nome>_rosto.json que o shader Zeldexile/Villager usa.
Uso: blender -b --python mor_corpo.py -- nome    (MOR_SAIDA=pasta grava fora do jogo, para prova)"""
import json, os, sys
import bmesh, bpy
import numpy as np
from mathutils import Vector
AQUI = os.path.dirname(os.path.abspath(__file__)); RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..'))
sys.path.insert(0, AQUI); from mor_rosto_vivo import Rosto, suave
from mor_mao import segura
import importlib, mor_face, mor_esqueleto, mor_traje
from mor_rosto_vivo import G
PROVA = os.environ.get('MOR_SAIDA')
FONTE = os.path.join(RAIZ, 'Art', 'Meshy', 'moradores'); OUT = PROVA or os.path.join(RAIZ, 'Builds', 'moradores')
JOGO = PROVA or os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned', 'Moradores')
nome = sys.argv[sys.argv.index('--') + 1]
# canto de baixo, à esquerda, das fotos de mor_rosto.py
x0, z0 = dict(zefa=(-.1335, 1.333), jurema=(-.14, 1.2912), damiao=(-.13, 1.608), bento=(-.134, 1.5327), raimundo=(-.13, 1.4728), halina=(-.1374, 1.45),
              hideo=(-.13, 1.4218), tico=(-.1329, 1.0811), tiao=(-.13, 1.5203), cida=(-.1372, 1.3904),
              matinta=(-.1341, 1.5091), justino=(-.1338, 1.4483), carmem=(-.13, 1.4277), jorge=(-.1341, 1.6127), cosme=(-.1327, .9914),
              boiadeiro=(-.13, 1.5742), chiquinha=(-.1337, 1.4091))[nome]        # o esqueleto dele vem de Tools/Curral/cur_boiadeiro.py
# O Jorge: corpo, armadura e proporções como saíram da Meshy, sem feições, reparos nem traje (escolha do dono em 26/12/2026), com a cabeça no traço do
# jogo feita em jorge_traco.py pela arte que ele mandou no mesmo dia. As versões anteriores estão em Art/Reserva (jorge_refinado e jorge_meshy).
ORIGINAL = nome in ('jorge',)
# As feições de cada um, em feicoes/<nome>.py: OLHOS (olhos e boca: entra em G), FACE, FORMA e TRACO (entram nas tabelas de mor_face.py e
# mor_face_pinta.py) e, se houver, molda(o, ro, px, ros), relevo(M, H, ros), pinta(T, ros, g), formas(o, ros, cab) e termina(o, ros, cab). Tudo opcional.
fei = importlib.import_module('feicoes.' + nome) if not ORIGINAL and os.path.exists(os.path.join(AQUI, 'feicoes', nome + '.py')) else None; mor_face.FEICAO = fei
if fei:
    import mor_face_pinta
    for tab, novo_ in ((G, 'OLHOS'), (mor_face.FACE, 'FACE'), (mor_face.FORMA, 'FORMA'), (mor_face_pinta.TRACO, 'TRACO')): tab[nome].update(getattr(fei, novo_, {}))
def feicao(qual, *a): f = getattr(fei, qual, None); return f(*a) if f else None
NOVO = nome in mor_traje.ROSTO and not ORIGINAL; qa = z0 + (800 - G[nome]['queixo']) * .000325
if NOVO: mor_traje.ajusta_g(nome, G[nome])
if ORIGINAL: import jorge_traco; G[nome].update(jorge_traco.OLHOS)
ros = Rosto(nome, x0, z0)
# Acertos só desta pessoa, em reparos/<nome>.py: malha(o, ro, px), pinta(o, px, texels), formas(o, ros, cab) e pesos(corpo), todos opcionais.
rep = importlib.import_module('reparos.' + nome) if not ORIGINAL and os.path.exists(os.path.join(AQUI, 'reparos', nome + '.py')) else None
if ORIGINAL: rep = importlib.import_module('reparos.%s_original' % nome)        # só os pesos
def reparo(qual, *a): f = getattr(rep, qual, None); return f(*a) if f else None

bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.join(FONTE, nome + '_rig.fbx'))
ro = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]; o = [m for m in bpy.data.objects if m.type == 'MESH'][0]
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
ro.animation_data_clear()
for b in ro.pose.bones: b.matrix_basis.identity()
bpy.ops.object.select_all(action='SELECT'); bpy.context.view_layer.objects.active = ro
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
ro.name = ro.data.name = 'mor'; o.name = o.data.name = nome
bpy.ops.object.mode_set(mode='EDIT')
for v in ('head_end', 'headfront'):
    if v in ro.data.edit_bones: ro.data.edit_bones.remove(ro.data.edit_bones[v])
bpy.ops.object.mode_set(mode='OBJECT')
for v in ('head_end', 'headfront'):
    if v in o.vertex_groups: o.vertex_groups.remove(o.vertex_groups[v])
cab = ro.data.bones['Head'].head_local.copy(); alt = max(v.co.z for v in o.data.vertices)

# ---------------------------------------------------------------- malha: solda, normais lisas
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
antes = len(o.data.vertices)
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=alt * 4e-5)
bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode='OBJECT'); bpy.ops.object.shade_smooth()
if 'fio' in ros.g:        # tira de geometria perdida, da boca ao colar: sai, e o furinho que ela deixa fecha
    xa, xb, za, zb, comp = ros.g['fio']; bm = bmesh.new(); bm.from_mesh(o.data); uvl = bm.loops.layers.uv.active
    fora = [f for f in bm.faces if max(e.calc_length() for e in f.edges) > comp and all(xa < v.co.x < xb and za < v.co.z < zb for v in f.verts)]; bmesh.ops.delete(bm, geom=fora, context='FACES')
    novas = bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary and all(xa < v.co.x < xb and zb - .05 < v.co.z < zb and v.co.y < -.10 for v in e.verts)], sides=4)['faces']
    for f in novas:
        f.smooth = True
        # as pontas vêm todas da mesma vizinha, a do rosto: de ilhas diferentes, a face mostraria um pedaço qualquer da pintura
        viz = max({k.face for e in f.edges for k in e.link_loops if k.face not in novas}, key=lambda q: q.calc_center_median().z); cv = {k.vert: k[uvl].uv.copy() for k in viz.loops}; media = sum(cv.values(), Vector((0, 0))) / len(cv)
        for l in f.loops: l[uvl].uv = cv.get(l.vert, media)
    print('[cor] fio', len(fora), 'faces fora,', len(novas), 'refeitas'); bm.to_mesh(o.data); bm.free()
if NOVO:
    mor_traje.proporcao(o, ros, qa)
    if nome == 'matinta': mor_traje.chapeu(o)
    if nome == 'matinta': i_ = [i for i in bpy.data.images if i.size[0] > 0][0]; p_ = np.array(i_.pixels[:], np.float32).reshape(i_.size[1], i_.size[0], 4); mor_traje.mecha_lado(o, p_); mor_traje.forro(o, p_); mor_traje.avesso(o, p_); mor_traje.saia_dentro(o)
    if nome == 'justino': mor_traje.calca(o, ro)
    if nome == 'jorge': i_ = [i for i in bpy.data.images if i.size[0] > 0][0]; mor_traje.miolo(o, np.array(i_.pixels[:], np.float32).reshape(i_.size[1], i_.size[0], 4), cab)
    if nome in mor_traje.BRINCO: mor_traje.brincos(o, nome)
if rep: i_ = [i for i in bpy.data.images if i.size[0] > 0][0]; reparo('malha', o, ro, np.array(i_.pixels[:], np.float32).reshape(i_.size[1], i_.size[0], 4))
if fei: i_ = [i for i in bpy.data.images if i.size[0] > 0][0]; feicao('molda', o, ro, np.array(i_.pixels[:], np.float32).reshape(i_.size[1], i_.size[0], 4), ros)
PX = None
if ORIGINAL: i_ = [i for i in bpy.data.images if i.size[0] > 0][0]; os.makedirs(JOGO, exist_ok=True); PX = jorge_traco.monta(o, ros, np.array(i_.pixels[:], np.float32).reshape(i_.size[1], i_.size[0], 4), JOGO)
o.data.use_auto_smooth = True; o.data.auto_smooth_angle = 1.35
me = o.data; print('[cor]', nome, 'alt', round(alt, 3), 'verts', antes, '->', len(me.vertices), 'tris', len(me.polygons), 'cabeca', [round(x, 3) for x in cab])

# ---------------------------------------------------------------- textura
img = [i for i in bpy.data.images if i.size[0] > 0][0]; W, H = img.size
px = np.array(img.pixels[:], np.float32).reshape(H, W, 4) if PX is None else PX; W = px.shape[1]; px[..., 3] = 1.
if nome in mor_face.FACE and not ORIGINAL: px = mor_face.poe(o, cab, ros, px); W = px.shape[1]        # a frente do rosto dos cinco do acampamento é refeita
n = len(me.vertices); P = np.array([v.co[:] for v in me.vertices]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); me.calc_loop_triangles()
T = np.array([t.loops[:] for t in me.loop_triangles]); TV = np.array([t.vertices[:] for t in me.loop_triangles])
nor = np.cross(P[TV[:, 1]] - P[TV[:, 0]], P[TV[:, 2]] - P[TV[:, 0]]); nor /= np.linalg.norm(nor, axis=1)[:, None] + 1e-12


def texels(cx, cz, rx, rz, vira=-.12):
    """Todo texel do rosto dentro da caixa vista de frente: linha, coluna, x e z relativos."""
    C = P[TV].mean(1); perto = np.where((np.abs(C[:, 0] - cx) < rx * 2.4) & (np.abs(C[:, 2] - cz) < rz * 3.2) & (C[:, 1] < cab.y - .01) & (nor[:, 1] < vira))[0]; L = []
    for t in perto:
        a, b, c = uv[T[t]] * (W, H) - .5; lo = np.floor(np.minimum(np.minimum(a, b), c)).astype(int) - 1; hi = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1
        X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9: continue
        w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; w0 = 1 - w1 - w2
        k = (w0 > -.12) & (w1 > -.12) & (w2 > -.12)        # um pouco além da borda: sem fresta na emenda
        if not k.any(): continue
        q = w0[k, None] * P[TV[t, 0]] + w1[k, None] * P[TV[t, 1]] + w2[k, None] * P[TV[t, 2]]
        L.append(np.stack([np.clip(Y[k], 0, H - 1), np.clip(X[k], 0, W - 1), q[:, 0] - cx, q[:, 2] - cz], 1))
    return np.concatenate(L) if L else np.zeros((0, 4))


if ORIGINAL: cores = px[..., :3].copy(); px = ros.pinta(px, texels); px[..., :3] = cores; ros.tom = np.array((.735, .455, .275))        # do olho refeito fica só a pálpebra, no alfa: o resto é a arte
else: px = ros.pinta(px, texels)
if nome == 'matinta': px = mor_traje.mecha_branca(o, px, texels)
if nome == 'justino': mor_traje.coroa(o)
if nome == 'jorge' and not ORIGINAL: px = mor_traje.nuca(o, px)
px_ = reparo('pinta', o, px, texels); px = px if px_ is None else px_
os.makedirs(JOGO, exist_ok=True)
novo = bpy.data.images.new(nome + '_cor', W, H, alpha=True); novo.alpha_mode = 'CHANNEL_PACKED'; novo.pixels = px.ravel(); novo.filepath_raw = os.path.join(JOGO, nome + '_cor.png'); novo.file_format = 'PNG'; novo.save()

# ---------------------------------------------------------------- versões de longe
def leve(sufixo, razao):
    c = o.copy(); c.data = o.data.copy(); c.name = c.data.name = nome + sufixo; bpy.context.scene.collection.objects.link(c)
    m = c.modifiers.new('d', 'DECIMATE'); m.ratio = razao; bpy.ops.object.select_all(action='DESELECT'); c.select_set(True); bpy.context.view_layer.objects.active = c
    while c.modifiers.find('d') > 0: bpy.ops.object.modifier_move_up(modifier='d')
    bpy.ops.object.modifier_apply(modifier='d'); c.data.use_auto_smooth = False; print('[cor]', nome + sufixo, 'tris', len(c.data.polygons)); return c


l1, l2 = leve('_lod1', .32), leve('_lod2', .085)

# ---------------------------------------------------------------- o rosto que se mexe, só na malha de perto
def cinza(malha):
    """Vértices de pelo grisalho (o bigode do Bento): não descem com o queixo."""
    uv = np.array([l.uv[:] for l in malha.uv_layers[0].data]); i = np.clip((uv * (W, H)).astype(int), 0, (W - 1, H - 1)); c = px[i[:, 1], i[:, 0], :3]; g = ((c.max(1) - c.min(1)) < .10).astype(float)
    v = np.array([l.vertex_index for l in malha.loops]); return np.bincount(v, g, len(malha.vertices)) / np.maximum(np.bincount(v, minlength=len(malha.vertices)), 1) > .5


ros.corta(o, cab, cinza(o.data)); ros.camadas(o, cab); ros.formas(o, cab, cinza(o.data)); reparo('formas', o, ros, cab); feicao('formas', o, ros, cab); ros.forra(o); ros.ficha(JOGO); ros.longe(l1); ros.longe(l2)
if nome in ('matinta', 'justino', 'carmem', 'jorge', 'cosme') or os.environ.get('MOR_RIG') == nome or nome == 'chiquinha':        # os do acampamento; MOR_RIG=boiadeiro dá o mesmo esqueleto a ele, e é assim que o refaz do curral o gera; seguram coisas de perto: por onde passa o cabo, em metros, no eixo do Unity
    pega = segura(o, ro, formas=False); eixo = lambda v: [round(float(-v[0]), 5), round(float(v[2]), 5), round(float(-v[1]), 5)]
    ficha = {k[-1]: dict(at=eixo(g['cabo']), along=eixo(g['ao_longo']), fingers=eixo(g['frente']), palm=eixo(g['palma']), radius=round(g['raio'], 5)) for k, g in pega.items()}
    # A boca, para o cachimbo e o pirulito (o meio do que se mexe no bico), e a altura das costas da couraça, para a espada.
    K = o.data.shape_keys.key_blocks; Q = np.array([v.co[:] for v in K['base'].data]); peso = np.linalg.norm(np.array([v.co[:] for v in K['bico'].data]) - Q, axis=1) ** 2; b = (Q * peso[:, None]).sum(0) / peso.sum()
    ficha['boca'] = [round(float(-b[0]), 4), round(float(b[2]), 4), round(float(-b[1]), 4)]
    ficha['boca'] = getattr(rep, 'BOCA', ficha['boca'])        # medida na linha entre os lábios, quando a pessoa segura algo ali
    # O meio dos dois olhos, no centro dos globos: dali cada um mira o que olha.
    e = (np.abs(np.abs(Q[:, 0] - ros.meio) - abs(ros.olhos[1][0] - ros.meio)) < .012) & (np.abs(Q[:, 2] - ros.origem[1]) < .010) & (Q[:, 1] < cab.y - .02); ficha['olhos'] = [round(float(-ros.meio), 4), round(float(ros.origem[1]), 4), round(float(-np.median(Q[e, 1]) - .011), 4)]
    if nome == 'jorge': ficha['costas'] = round(float(Q[(np.abs(Q[:, 2] - 1.4) < .05) & (np.abs(Q[:, 0]) < .14), 1].max()), 3)
    json.dump(ficha, open(os.path.join(JOGO, nome + '_mao.json'), 'w'), indent=1)
    vl = np.array([l.vertex_index for l in o.data.loops]); ul = np.array([l.uv[:] for l in o.data.uv_layers[0].data]); i = np.clip((ul * (W, H)).astype(int), 0, (W - 1, H - 1)); ct = np.maximum(np.bincount(vl, minlength=len(o.data.vertices)), 1)
    cor = np.stack([np.bincount(vl, px[i[:, 1], i[:, 0], k], len(o.data.vertices)) / ct for k in range(3)], 1); mor_esqueleto.monta(o, ro, nome, cor, pega, [l1, l2], JOGO, lambda c: reparo('pesos', c)); NOVO and mor_traje.normais(o, ros, cab, cor); feicao('termina', o, ros, cab)

if not ORIGINAL and os.path.exists(os.path.join(AQUI, 'proporcao', nome + '.py')):        # quem tem medidas novas de corpo (só o Justino): malha, ossos, formas, malhas de longe e fichas mudam juntos, por último
    import importlib
    importlib.import_module('proporcao.' + nome).aplica(o, ro, [l1, l2], JOGO, nome)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, nome + '.blend'))
bpy.ops.object.select_all(action='DESELECT')
for y in (o, l1, l2, ro): y.select_set(True)
bpy.context.view_layer.objects.active = ro
bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, nome + '.fbx'), bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                         add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type='NONE')
