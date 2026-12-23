"""Couro de vaqueiro: junta as partes de cada peça numa malha, mede o que ela cobre e exporta o conjunto para o jogo.

    blender -b --factory-startup -P Tools/Kaya/vq_exporta.py -- cobre gibao|perneira|chapeu     (mede; os três em paralelo)
    blender -b --factory-startup -P Tools/Kaya/vq_exporta.py                                     (exporta)

Saídas em Resources/Models/Skinned: kaya_vaqueiro.fbx (o mesmo esqueleto do kaya.fbx, no mesmo repouso, com cinco malhas) e
kaya_vaqueiro.json, no formato das peças do kaya_rig.json com mais estes campos (uma peça por lugar: vestir
uma tira a outra, e o pano da roupa básica que aparece por baixo do couro já vem na malha dele):
  formas_de   a malha básica cujas formas corretivas esta acompanha
  mascara     nas zonas que ela só cobre em parte, onde a pele some: um quadrado de bits no UV da pele (zlib, base64)
  versao_de   esta malha toma o lugar daquela peça...
  com         ...enquanto esta outra está vestida (o cabelo assentado sob o chapéu, a correia por cima do couro)
  braco, costas   quanto (m) ela sobra sobre o antebraço nu e sobre as costas da camisa: a alça e a presilha do escudo dão lugar
  tinta       a cor que multiplica a segunda textura, a do pano da roupa básica (a calça sob a perneira é índigo)
O kaya.fbx e o kaya_rig.json não mudam. Um conjunto novo entra do mesmo jeito: kaya_<id do conjunto>.fbx e .json.
"""
import base64
import json
import os
import sys
import zlib

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import le, faz, dist_geo, arestas_np, areas, abre, unit, OUT  # noqa: E402
import kaya_rig as KR  # noqa: E402
import kaya_cabelo  # noqa: E402
import hashlib  # noqa: E402

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SAI = os.path.join(OUT, 'vaqueiro'); JOGO = os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned'); SAIDA = os.environ.get('VQ_SAIDA') or JOGO      # VQ_SAIDA: outra pasta, para não gravar em Assets com o Unity trabalhando
# o que a peça esconde e a medida às vezes nega por um fio: quem tem manga leva a axila, quem tem perna leva a virilha (k53) e,
# na perneira, a coxa: ela só é vista pela fresta de 5 mm entre o couro e a calça, por cima
SEMPRE = {'gibao': ['axila_E', 'axila_D'], 'perneira': ['virilha', 'calcao'] + ['coxa_%d_%s' % (i, l) for i in (1, 2, 3) for l in 'ED'], 'chapeu': []}
PECAS = [
    {'id': 'vaqueiro_gibao', 'malha': 'Kaya_VqGibao', 'de': 'gibao', 'lugar': 'tronco', 'materiais': ['kaya_vq_gibao_cor', 'kaya_traje_cor'], 'recuo': 1, 'formas_de': 'Kaya_Camisa', 'braco': 0.0055},
    {'id': 'vaqueiro_perneira', 'malha': 'Kaya_VqPerneira', 'de': 'perneira', 'lugar': 'pernas', 'materiais': ['kaya_vq_perneira_cor', 'kaya_traje_cor'], 'tinta': [0.50, 0.50, 0.62], 'recuo': 2, 'formas_de': 'Kaya_Calca'},
    {'id': 'vaqueiro_chapeu', 'malha': 'Kaya_VqChapeu', 'de': 'chapeu', 'lugar': 'cabeca', 'materiais': ['kaya_vq_chapeu_cor']},
    {'id': 'vaqueiro_cabelo', 'malha': 'Kaya_VqCabelo', 'de': 'cabelo', 'lugar': 'cabelo', 'materiais': ['kaya_traje_cor'], 'versao_de': 'cabelo', 'com': 'vaqueiro_chapeu'},
    {'id': 'vaqueiro_correia', 'malha': 'Kaya_VqCorreia', 'de': 'correia', 'lugar': 'costas', 'materiais': ['kaya_correia_cor'], 'versao_de': 'correia', 'com': 'vaqueiro_gibao', 'formas_de': 'Kaya_Camisa'},
]

LADO = 4096                # da máscara de pele coberta: fina, para duas ilhas do UV não caírem na mesma célula


def junta(nome):
    """As partes de um .npz numa malha só, a de cada material junta."""
    z = np.load(os.path.join(SAI, nome + '.npz')); P = json.loads(str(z['partes'])); r = {k: [] for k in ('X', 'F', 'UV', 'W', 'N', 'cor', 'mat')}; ini = 0; formas = sorted({f for p in P for f in p['formas']}); D = {f: [] for f in formas}; Dn = {f: [] for f in formas}
    for i, p in enumerate(P):
        X = z['%d|X' % i]; r['X'].append(X); r['F'].append(z['%d|F' % i] + ini); ini += len(X); r['mat'].append(np.full(len(r['F'][-1]), p['mat']))
        for k in ('UV', 'W', 'N', 'cor'): r[k].append(z['%d|%s' % (i, k)])
        for f in formas:
            tem = f in p['formas']; D[f].append(z['%d|D|%s' % (i, f)] if tem else np.zeros_like(X)); Dn[f].append(z['%d|Dn|%s' % (i, f)] if tem else np.zeros_like(X))
    r = {k: np.concatenate(v) for k, v in r.items()}; r['D'] = {f: np.concatenate(v) for f, v in D.items()}; r['Dn'] = {f: np.concatenate(v) for f, v in Dn.items()}; return r


def assinatura(r):
    """Da malha em que a cobertura foi medida: refeita a peça, a medida velha não serve."""
    return hashlib.sha1(r['X'].astype(np.float32).tobytes() + r['F'].astype(np.int32).tobytes()).hexdigest()


def cobertura(nome):
    """As zonas do corpo que a peça esconde por inteiro, com 3,5 cm de folga até qualquer abertura (a conta do k53_exporta.py)."""
    zonas = json.load(open(os.path.join(JOGO, 'kaya_rig.json'), encoding='utf-8'))['zonas']; abre('k53.blend'); o = bpy.data.objects['Kaya_Corpo']; X, F, _ = le(o); n = len(X); me = o.data
    lv = np.zeros(len(me.loops), np.int32); me.loops.foreach_get('vertex_index', lv); u = np.zeros(len(lv) * 2, np.float32); me.uv_layers['UV2'].data.foreach_get('uv', u); Z = np.zeros(n, np.int32); Z[lv] = np.floor(u[0::2] * 256).astype(np.int32)
    N = np.zeros(n * 3); me.vertices.foreach_get('normal', N); N = N.reshape(-1, 3); p_ = junta(nome); Xp, Fp = p_['X'], p_['F']; A = arestas_np(F, n); af = areas(X, F); ar = np.bincount(F.ravel(), np.repeat(af / 3, 3), n)
    bp = BVHTree.FromPolygons([Vector(p) for p in Xp], [tuple(map(int, f)) for f in Fp]); perto = np.array([bp.find_nearest(Vector(p), 0.09)[0] is not None for p in X]); tudo = BVHTree.FromPolygons([Vector(p) for p in X] + [Vector(p) for p in Xp], [tuple(map(int, f)) for f in F] + [tuple(int(i) + n for i in f) for f in Fp])
    i = np.arange(260) + 0.5; fi = np.arccos(1 - 2 * i / 260); te = np.pi * (1 + 5 ** 0.5) * i; DIRS = np.stack([np.cos(te) * np.sin(fi), np.sin(te) * np.sin(fi), np.cos(fi)], 1); longe = [Vector(d * 1.2) for d in DIRS]; volta = [Vector(-d) for d in DIRS]; olha = DIRS @ N.T > 0.2; ingreme = DIRS[:, 2] < -0.5; ordem = np.argsort(ingreme, kind='stable')
    tronco = np.array([nm.split('_')[0] in ('cintura', 'costelas', 'peito', 'trapezio', 'ombro', 'quadril') for nm in zonas] + [False] * 256)[Z]      # nos punhos e nas pernas a boca do pano se vira para a câmera
    visto = ~perto; de_lado = ~perto; ultimo = 0; lisas = len(F)          # de_lado: sem contar quem olha de baixo para cima, por dentro da barra
    for v in np.nonzero(perto)[0]:
        P = Vector(X[v]); ks = ordem[olha[ordem, v]]
        if olha[ultimo, v]: ks = np.r_[ultimo, ks]             # o vizinho costuma ser visto do mesmo lado
        for k in ks:
            h = tudo.ray_cast(P + longe[k], volta[k], 1.3)
            if h[0] is not None and h[2] < lisas and (h[0] - P).length < 0.004: visto[v] = True; de_lado[v] = not ingreme[k] or not tronco[v]; ultimo = k if not ingreme[k] else ultimo; break
    # ilhas pequenas de pele vista no meio do couro são a pele encostada nele, não uma abertura
    for vista in (visto, de_lado):
        r = np.arange(n); B = A[vista[A[:, 0]] & vista[A[:, 1]]]
        while len(B):
            q = r.copy(); np.minimum.at(q, B[:, 0], r[B[:, 1]]); np.minimum.at(q, B[:, 1], r[B[:, 0]]); q = q[q]
            if (q == r).all(): break
            r = q
        r[~vista] = -1
        for k in np.unique(r[r >= 0]):
            m = r == k
            if perto[m].all() and ar[m].sum() < 6e-4: vista[m] = False
    d = dist_geo(X, A, np.nonzero(visto)[0], 0.05); fundo = ~np.isfinite(d) | (d > 0.035); parte = {nm: float(ar[(Z == k) & fundo].sum() / max(ar[Z == k].sum(), 1e-9)) for k, nm in enumerate(zonas) if (Z == k).any()}; par = lambda nm: nm[:-1] + {'E': 'D', 'D': 'E'}[nm[-1]] if nm[-2:] in ('_E', '_D') else None
    cobre = [nm for nm in zonas if parte.get(nm, 0) >= 0.985]; cobre += [nm for nm in zonas if par(nm) in cobre and nm not in cobre and parte.get(nm, 0) >= 0.95]; cobre = [nm for nm in zonas if nm in cobre or nm in SEMPRE[nome]]
    print('[vq] %s cobre %d zonas: %s' % (nome, len(cobre), ', '.join(cobre))); print('[vq]    quase: %s' % {k: round(v, 2) for k, v in parte.items() if v > 0.3 and k not in cobre}); json.dump(cobre, open(os.path.join(SAI, 'cobre_%s.json' % nome), 'w'))
    # nas outras zonas, ponto a ponto: uma máscara de LADO x LADO bits no UV da pele (a célula só acende se todos os pontos dela estão cobertos)
    np.savez_compressed(os.path.join(SAI, 'visto_%s.npz' % nome), X=X, F=F, Z=Z, visto=visto, de_lado=de_lado, zonas=zonas)
    d = dist_geo(X, A, np.nonzero(de_lado)[0], 0.05); coberto = ~np.isfinite(d) | (d > 0.030); uv = np.zeros(len(lv) * 2, np.float32); me.uv_layers['UVMap'].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
    apaga = np.zeros((LADO, LADO), bool); acende = np.zeros((LADO, LADO), bool)
    for dx, dy in ((0, 0), (1e-5, 0), (-1e-5, 0), (0, 1e-5), (0, -1e-5)):          # na divisa de duas células vale para as duas
        c = np.clip(((uv + [dx, dy]) * LADO).astype(int), 0, LADO - 1); ok = coberto[lv]; acende[c[ok, 1], c[ok, 0]] = True; apaga[c[~ok, 1], c[~ok, 0]] = True
    bits = np.packbits((acende & ~apaga).ravel(), bitorder='little'); c = np.clip((uv * LADO).astype(int), 0, LADO - 1); tapa = np.zeros(n, bool); tapa[lv] = (acende & ~apaga)[c[:, 1], c[:, 0]]
    print('[vq]    máscara: %d pontos cobertos ficaram de fora por dividir a célula com outro' % (coberto & ~tapa).sum())
    print('[vq]    máscara: %s' % {nm: round(float(ar[(Z == k) & tapa].sum() / ar[Z == k].sum()), 2) for k, nm in enumerate(zonas) if nm not in cobre and (tapa & (Z == k)).any()})
    json.dump({'malha': assinatura(p_), 'mascara_lado': LADO, 'mascara': base64.b64encode(zlib.compress(bits.tobytes(), 9)).decode()}, open(os.path.join(SAI, 'mascara_%s.json' % nome), 'w'))


def exporta():
    abre('k53.blend'); arm = bpy.data.objects['Kaya']; arm.data.pose_position = 'REST'; ossos = [b.name for b in arm.data.bones]; rig = json.load(open(os.path.join(OUT, 'k52_rig.json'), encoding='utf-8')); J = {k: np.array(v) for k, v in rig['juntas'].items()}; normais = {}; saem = []; ficam = []
    for p in PECAS:
        r = junta(p['de']); nome = p['malha']; X = r['X']; o = faz(nome, X, r['F'], r['UV']); me = o.data; o.name = me.name = nome; me.materials.clear()
        if me.uv_layers[0].name != 'UVMap': me.uv_layers[0].name = 'UVMap'
        quantas = np.bincount(r['mat'], minlength=len(p['materiais'])); assert len(quantas) == len(p['materiais']) and (np.diff(quantas) < 0).all(), 'o jogo reconhece as partes da maior para a menor'
        for m in p['materiais']: me.materials.append(bpy.data.materials.new(m + nome))
        me.polygons.foreach_set('material_index', r['mat'].astype(np.int32)); me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool)); me.use_auto_smooth = True; me.auto_smooth_angle = np.pi; me.normals_split_custom_set_from_vertices((r['N'] / np.linalg.norm(r['N'], axis=1, keepdims=True)).tolist())
        for k, b in enumerate(ossos):
            w = r['W'][:, k]; quem = np.nonzero(w > 1e-4)[0]
            if not len(quem): continue
            g = o.vertex_groups.new(name=b)
            for v in quem: g.add([int(v)], float(w[v]), 'REPLACE')
        o.modifiers.new('Armature', 'ARMATURE').object = arm; o.parent = arm
        cor = r['cor'].astype(np.float32).copy()
        if p['de'] == 'gibao':
            # a axila do couro também se fecha com o braço erguido: ali o contorno recua (como na camisa, k53_exporta.py)
            q = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
            for c, (lado, sg) in enumerate(KR.LADOS):
                A_ = J[lado + 'Arm']; along = (X - A_) @ unit(J[lado + 'ForeArm'] - A_); ax = (1 - q(0.115, 0.150, np.linalg.norm((X - A_ - [-0.02 * sg, 0, -0.09]) * [1, 0.85, 0.75], axis=1))) * (1 - q(0.150, 0.168, along)) * q(0.03, 0.06, X[:, 0] * sg); cor[:, c] = np.minimum(cor[:, c], 1 - ax)
        me.color_attributes.new(kaya_cabelo.COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor.ravel())
        if r['D']:
            o.shape_key_add(name='Basis')
            for f, D in r['D'].items():
                if np.abs(D).max() < 1e-5: print('[vq] %s: a forma %s não mexe nada' % (nome, f))
                k = o.shape_key_add(name=f, from_mix=False); k.data.foreach_set('co', (X + D).astype(np.float32).ravel()); k.value = 0; normais['%s|%s' % (nome, f)] = r['Dn'][f]
        if p['de'] == 'correia':
            v = np.zeros(len(X) * 3); bpy.data.objects['Kaya_Correia'].data.vertices.foreach_get('co', v); v = v.reshape(-1, 3); assert len(v) == len(X); m = (np.abs(v[:, 0]) < 0.05) & (v[:, 1] > 0.03); p['costas'] = round(float(np.median((X - v)[m, 1])), 4); print('[vq] nas costas a correia sai mais %.1f mm; por altura: %s' % (1000 * p['costas'], [(round(z_, 2), round(float(np.median((X - v)[m & (np.abs(v[:, 2] - z_) < 0.03), 1])) * 1000, 1)) for z_ in np.arange(1.1, 1.5, 0.06) if (m & (np.abs(v[:, 2] - z_) < 0.03)).any()]))
        saem.append(o); d = {k: v for k, v in p.items() if k != 'de'}; arq = os.path.join(SAI, 'cobre_%s.json' % p['de']); d['cobre'] = json.load(open(arq)) if os.path.exists(arq) else []; arq = arq.replace('cobre_', 'mascara_'); masc = json.load(open(arq)) if os.path.exists(arq) else {}
        if p['de'] in ('gibao', 'perneira'):
            assert masc.pop('malha', None) == assinatura(r), 'a cobertura foi medida noutra malha: rode vq_exporta.py -- cobre %s' % p['de']
            d.update(masc)
        d['guardada'] = True; d['sola'] = 0.0; ficam.append(d); print('[vq] %s: %d pontos, %d faces, %d formas, até %d ossos' % (nome, len(X), len(r['F']), len(r['D']), (r['W'] > 1e-4).sum(1).max()))
    bpy.ops.object.select_all(action='DESELECT')
    for o in saem + [arm]: o.select_set(True)
    bpy.context.view_layer.objects.active = arm; bpy.context.view_layer.update()
    import io_scene_fbx.export_fbx_bin as EX
    formas_, vetor_ = EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array; fila = []      # o exportador grava zeros nas normais das formas (k53)

    def formas_com_nome(root, me_obj, me, dados, *resto):
        if me in dados.data_deformers_shape:
            for forma, (_, _, _, quem) in dados.data_deformers_shape[me][2].items(): fila.append(normais['%s|%s' % (me_obj.bdata.name, forma.name)][np.asarray(quem)])
        formas_(root, me_obj, me, dados, *resto); assert not fila, 'sobraram normais de formas'

    def vetor_com_normal(elem, nome_e, valores):
        if fila and nome_e == b'Normals':
            n_ = fila.pop(0); assert n_.size == valores.size; valores = n_.astype(np.float64).ravel()
        return vetor_(elem, nome_e, valores)
    EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array = formas_com_nome, vetor_com_normal
    bpy.ops.export_scene.fbx(filepath=os.path.join(SAIDA, 'kaya_vaqueiro.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_armature_deform_only=False, colors_type='LINEAR')
    json.dump({'pecas': ficam}, open(os.path.join(SAIDA, 'kaya_vaqueiro.json'), 'w', encoding='utf-8'), indent=1, ensure_ascii=False); print('[vq] kaya_vaqueiro.fbx pronto')


args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
if args[:1] == ['cobre']: cobertura(args[1])
else: exporta()
