"""Luvas e botas do Kaya: junta as partes, diz o que cada peça esconde da pele e exporta tudo para o jogo.

    blender -b --factory-startup -P Tools/Kaya/ex_exporta.py

Saídas em Resources/Models/Skinned (ou em EX_SAIDA): kaya_extremos.fbx, no mesmo esqueleto do kaya.fbx, e kaya_extremos.json, no
formato das peças do kaya_<conjunto>.json (vq_exporta.py) com mais um campo:
  par   a malha parada do par arrumado, para o ícone do inventário e para o chão
O id é <id do conjunto>_<luvas|botas>; com ele o jogo acha a peça de cada item. Toda bota tem uma versão curta, que entra com a perneira do
vaqueiro: sem nada em cima do couro e com o cano recolhido para dentro da barra dela.
"""
import base64
import json
import os
import sys
import zlib

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ex_comum import *  # noqa: E402,F403
from kaya_util import faz, RAIZ  # noqa: E402
import kaya_cabelo  # noqa: E402
from mathutils.kdtree import KDTree  # noqa: E402

JOGO = os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned'); SAIDA = os.environ.get('EX_SAIDA') or JOGO; LADO = 4096; os.makedirs(SAIDA, exist_ok=True)
base = Base(); C = base.corpo; arm = base.arm; zonas = json.load(open(os.path.join(JOGO, 'kaya_rig.json'), encoding='utf-8'))['zonas']; me_c = bpy.data.objects['Kaya_Corpo'].data
lv = np.zeros(len(me_c.loops), np.int32); me_c.loops.foreach_get('vertex_index', lv); u_ = np.zeros(len(lv) * 2, np.float32); me_c.uv_layers['UV2'].data.foreach_get('uv', u_); ZONA = np.zeros(len(C.X), np.int32); ZONA[lv] = np.floor(u_[0::2] * 256).astype(np.int32); me_c.uv_layers['UVMap'].data.foreach_get('uv', u_); UVC = u_.reshape(-1, 2).copy()
kd = KDTree(len(C.X)); [kd.insert(Vector(p), i) for i, p in enumerate(C.X)]; kd.balance()


def carrega(nome):
    z = np.load(os.path.join(SAI, nome + '.npz')); L = json.loads(str(z['partes'])); r = [dict(d, X=z['%d|X' % i], F=z['%d|F' % i], UV=z['%d|UV' % i], W=z['%d|W' % i], N=z['%d|N' % i], cor=z['%d|cor' % i]) for i, d in enumerate(L)]
    if nome.endswith('_botas'):                                    # a linha rente ao chão, como no pé (k53_exporta.py): à frente, como na alpercata, ela descola da sola chanfrada
        chao = min(p['X'][:, 2].min() for p in r)
        for p in r: p['cor'][:, 2] = 0.42 + 0.58 * np.clip((p['X'][:, 2] - chao) / 0.012, 0, 1)
        # a parede da sola e o seu chão são peças separadas: com normais diferentes na emenda a casca do contorno se abre entre as duas
        S = [p for p in r if p['nome'].startswith('sola_')]; K = np.concatenate([p['X'] for p in S]); NK = np.concatenate([p['N'] for p in S])
        for p in r:
            if not p['nome'].startswith('chao_'): continue
            for i, x in enumerate(p['X']):
                d = np.abs(K - x).max(1); j = d.argmin()
                if d[j] < 5e-5: p['N'][i] = NK[j]
    return r, z


def junta(ps):
    ini = np.cumsum([0] + [len(p['X']) for p in ps]); return dict(X=np.concatenate([p['X'] for p in ps]), F=np.concatenate([p['F'] + i for p, i in zip(ps, ini)]), **{k: np.concatenate([p[k] for p in ps]) for k in ('UV', 'W', 'N', 'cor')})


def cobertura(esq):
    """O lado direito some como o esquerdo. Zonas inteiras vão pelo nome; o resto, ponto a ponto, na máscara do UV (vq_exporta.py)."""
    some = esq.copy()
    for i in np.nonzero(C.X[:, 0] < -0.02)[0]: some[i] = esq[kd.find(Vector(C.X[i] * [-1, 1, 1]))[1]]
    cobre = [nm for k, nm in enumerate(zonas) if (ZONA == k).any() and some[ZONA == k].all()]; apaga = np.zeros((LADO, LADO), bool); acende = np.zeros((LADO, LADO), bool)
    for dx, dy in ((0, 0), (1e-5, 0), (-1e-5, 0), (0, 1e-5), (0, -1e-5)): c = np.clip(((UVC + [dx, dy]) * LADO).astype(int), 0, LADO - 1); ok = some[lv]; acende[c[ok, 1], c[ok, 0]] = True; apaga[c[~ok, 1], c[~ok, 0]] = True
    M = acende & ~apaga; c = np.clip((UVC * LADO).astype(int), 0, LADO - 1); tapa = np.zeros(len(C.X), bool); tapa[lv] = M[c[:, 1], c[:, 0]]; print('[ex]    esconde %d pontos; %d ficaram por dividir a célula; zonas: %s' % (some.sum(), (some & ~tapa & ~np.isin(ZONA, [zonas.index(n) for n in cobre])).sum(), ', '.join(cobre)))
    return dict(cobre=cobre, mascara_lado=LADO, mascara=base64.b64encode(zlib.compress(np.packbits(M.ravel(), bitorder='little').tobytes(), 9)).decode())


def objeto(nome, r, pele_=True):
    o = faz(nome, r['X'], r['F'], r['UV']); me = o.data; o.name = me.name = nome; me.materials.clear(); me.materials.append(bpy.data.materials.new(nome))
    if me.uv_layers[0].name != 'UVMap': me.uv_layers[0].name = 'UVMap'
    me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool)); me.use_auto_smooth = True; me.auto_smooth_angle = np.pi; me.normals_split_custom_set_from_vertices(unit(r['N']).tolist()); me.color_attributes.new(kaya_cabelo.COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', r['cor'].astype(np.float32).ravel())
    if pele_:
        for k, b in enumerate(base.ossos):
            quem = np.nonzero(r['W'][:, k] > 1e-4)[0]
            if len(quem):
                g = o.vertex_groups.new(name=b)
                for v in quem: g.add([int(v)], float(r['W'][v, k]), 'REPLACE')
        o.modifiers.new('Armature', 'ARMATURE').object = arm; o.parent = arm
    return o


def gira_z(g): c, s = math.cos(math.radians(g)), math.sin(math.radians(g)); return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1.0]])


def par(ps, tipo, z):
    """O par arrumado, de pé e de frente para -Y: luvas lado a lado, dedos para cima e dorso à vista; botas no chão, de três quartos."""
    r = []
    for p in ps:
        s = -1.0 if p['nome'].endswith('_D') else 1.0; q = dict(p)
        if tipo == 'luvas':
            esp = np.array([s, 1, 1]); AX, DOR, H0 = z['AX'], z['DOR'], z['H0']; M = np.stack([np.cross(-DOR, AX), -DOR, AX]); a = math.radians(8); G = np.array([[math.cos(a), 0, -math.sin(a)], [0, 1, 0], [math.sin(a), 0, math.cos(a)]]); X = ((p['X'] * esp - H0) @ M.T) @ G.T; N = ((p['N'] * esp) @ M.T) @ G.T; X = X + [-0.064, 0, 0]; q['X'], q['N'] = X * esp, N * esp
        else:
            G = gira_z(38); q['X'] = (p['X'] + [s * -0.022, 0.06, 0.020]) @ G.T; q['N'] = p['N'] @ G.T
        r.append(q)
    return junta(r)


z_ = np.load(os.path.join(OUT, 'vaqueiro', 'perneira.npz')); BARRA = {}
for i, d in enumerate(json.loads(str(z_['partes']))):
    if d['nome'] in ('perna_E', 'perna_D'): X_, F_ = z_['%d|X' % i].astype(np.float64), z_['%d|F' % i]; BARRA[d['nome'][-1]] = (X_, F_, z_['%d|W' % i], arvore(X_, F_))


def curta(ps):
    """A bota debaixo da perneira: recolhida para dentro da barra, andando com ela dali para cima e encostada nela onde é cortada.

    Com ela não sobra pele do pé à perneira: um anel de pele no tornozelo deixava ver o oco do corpo com o pé esticado."""
    r = []
    for lado in 'ED':
        XP, FP, WP, bvh = BARRA[lado]; meus = [p for p in ps if p['nome'].endswith('_' + lado) and p['nome'].startswith(('cabedal', 'sola', 'chao', 'vivo_cap', 'vivo_contra', 'vivo_goma')) and 'forro' not in p['nome']]; c = next(p for p in meus if p['tinta'] == 'cabedal'); X = c['X'].astype(np.float64); falta = np.zeros(len(X)); para = np.zeros((len(X), 3))
        for i in np.nonzero(X[:, 2] > 0.050)[0]:
            p, n, f, d = bvh.find_nearest(Vector(X[i]))
            if p is None or d > 0.05: continue
            v = X[i] - np.array(p); n = unit(np.array(n) * [1, 1, 0]); s = v @ n; para[i] = -n; falta[i] = max(s + 0.0050 - 0.0035 * suave(0.098, 0.112, X[i, 2]), 0) * suave(0.030, 0.006, max(XP[:, 2].min() + 0.004 - X[i, 2], 0))      # some aos poucos abaixo da barra
        al = Alisa(c['F'], len(X)); falta = np.maximum(al.passa(falta, 12), falta * suave(0.080, 0.088, X[:, 2])); falta = al.passa(falta, 6); D = al.passa(para * falta[:, None], 6); print('[ex]    lado %s: recolhe até %.1f mm' % (lado, 1000 * np.linalg.norm(D, axis=1).max())); arv = arvore(X, c['F']); wp = NaMalha(X, XP, FP, bvh).leva(WP); q = suave(0.066, 0.092, X[:, 2])[:, None]; Wc = quatro(c['W'] * (1 - q) + wp * q)
        for p in meus:
            q_ = dict(p)
            if p['nome'].startswith(('sola', 'chao')): r.append(q_); continue
            if p is c: q_['X'] = X + D; q_['W'] = Wc; q_['N'] = normais_np(q_['X'], c['F'])
            else: na = NaMalha(p['X'].astype(np.float64), X, c['F'], arv); q_['X'] = p['X'] + na.leva(D); q_['W'] = quatro(na.leva(Wc))
            f = (q_['X'][p['F'], 2] < 0.122).all(1); usa = np.zeros(len(p['X']), bool); usa[p['F'][f]] = True
            if not f.any(): continue
            m = np.cumsum(usa) - 1; r.append(dict(q_, F=m[p['F'][f]], UV=p['UV'][f], **{k: q_[k][usa] for k in ('X', 'W', 'N', 'cor')}))
    return junta(r)


pecas, saem, ficam = [], [], []
for conjunto in CONJUNTOS:
    for tipo in ('luvas', 'botas'):
        ident = conjunto + '_' + tipo; ps, z = carrega(ident); malha = 'Kaya_Ex' + conjunto.capitalize() + tipo.capitalize(); r = junta(ps); saem.append(objeto(malha, r)); parado = objeto(malha + 'Par', par(ps, tipo, z), False); saem.append(parado)
        print('[ex] %s: %d pontos, %d faces' % (ident, len(r['X']), len(r['F']))); cob = cobertura(z['esquerda']); d = dict(id=ident, malha=malha, lugar='maos' if tipo == 'luvas' else 'pes', materiais=['kaya_ex_%s_cor' % ident], par=malha + 'Par', guardada=True, sola=0.020 if tipo == 'botas' else 0.0, **cob); ficam.append(d)
        if tipo == 'botas': r = curta(ps); saem.append(objeto(malha + 'Curta', r)); print('[ex] %s curta: %d faces' % (ident, len(r['F']))); ficam.append(dict(d, id=ident + '_curta', malha=malha + 'Curta', par='', versao_de=ident, com='vaqueiro_perneira', **cobertura((C.X[:, 0] > 0) & (C.X[:, 2] < 0.17))))
for d in ficam: d.setdefault('versao_de', ''); d.setdefault('com', '')
arm.data.pose_position = 'REST'; bpy.ops.object.select_all(action='DESELECT')
for o in saem + [arm]: o.hide_set(False); o.select_set(True)
bpy.context.view_layer.objects.active = arm; bpy.context.view_layer.update()
bpy.ops.export_scene.fbx(filepath=os.path.join(SAIDA, 'kaya_extremos.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_armature_deform_only=False, colors_type='LINEAR')
json.dump({'pecas': ficam}, open(os.path.join(SAIDA, 'kaya_extremos.json'), 'w', encoding='utf-8'), indent=1, ensure_ascii=False); print('[ex] kaya_extremos.fbx pronto: %.1f MB' % (os.path.getsize(os.path.join(SAIDA, 'kaya_extremos.fbx')) / 1e6))
