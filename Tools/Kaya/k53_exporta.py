"""k53: marca as zonas ocultáveis do corpo, mede o que cada peça cobre e exporta o Kaya para o jogo.

Saídas em Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/:
  kaya.fbx            armadura 'Kaya' (191 ossos) + Kaya_Corpo, Kaya_Cabelo, Kaya_Camisa, Kaya_Calca, Kaya_Alpercatas
  kaya_repouso.json   repouso dos 65 ossos do núcleo (o mesmo formato dos clipes), com 'aim' nos pés
  kaya_rig.json       torções, meias-juntas, encaixes, zonas, peças e como a mão fecha (lido pelo jogo)

Zonas: cada vértice do corpo guarda no segundo UV o número da sua zona (u = (zona + 0,5) / 256). Uma peça de roupa
declara as zonas que cobre; o jogo tira do corpo os triângulos dessas zonas, para a pele nunca atravessar o tecido.
Uma zona só entra na lista de uma peça se, vestindo só essa peça, nenhum ponto dela (nem a menos de 3,5 cm sobre a pele)
puder ser visto de fora: assim uma manga larga não mostra um braço cortado lá dentro.

blender -b --factory-startup -P Tools/Kaya/k53_exporta.py
"""
import json
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import le, matriz_pesos, dist_geo, arestas_np, areas, unit, solta_pose, laplaciano  # noqa: E402
import kaya_rig as KR  # noqa: E402
import kaya_uv  # noqa: E402
import kaya_corretivos as KC  # noqa: E402
import kaya_cabelo  # noqa: E402

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SAI = os.path.join(RAIZ, 'Builds', 'kaya')
JOGO = os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned')

bpy.ops.wm.open_mainfile(filepath=os.path.join(SAI, 'k52.blend'))
rig = json.load(open(os.path.join(SAI, 'k52_rig.json'), encoding='utf-8'))
J = {k: np.array(v) for k, v in rig['juntas'].items()}
s = rig['escala']
O = bpy.data.objects
corpo = O['corpo']; arm = O['Kaya']
# faces com um canto em cada ilha do atlas (viram pontinhos escuros no jogo): só o UV muda, a malha fica como está
_z = np.load(os.path.join(SAI, 'k51d_bordas.npz')); faixas = {'Camisa': [_z['vies'], _z['liso_camisa']], 'Calca': [*np.reshape(_z['tiras_cos'], (-1, 4)), *np.reshape(_z['tiras_cordao'], (-1, 4)), _z['no'], _z['liso_calca']]}
for nome_, mats_ in (('corpo', [0]), ('Cabelo', None), ('Camisa', None), ('Calca', None)):
    feitas, sobra = kaya_uv.conserta_uv(O[nome_], mats_, faixas=faixas.get(nome_, ()))
    print('[k53] UV de %s: %d faces atravessavam ilhas e foram consertadas, %d ficaram' % (nome_, feitas, sobra))
X, F, _ = le(corpo)
n = len(X)
W, nomes = matriz_pesos(corpo)
iw = {nm: i for i, nm in enumerate(nomes)}
mat_face = np.array([p.material_index for p in corpo.data.polygons])
N = np.array([v.normal[:] for v in corpo.data.vertices])


def soma(prefixos, exato=()):
    r = np.zeros(n)
    for nm, i in iw.items():
        if nm in exato or any(nm.startswith(p) for p in prefixos):
            r += W[:, i]
    return r


# ---------------- zonas do corpo ----------------
ZONAS = []


def zona(nome):
    if nome not in ZONAS:
        ZONAS.append(nome)
    return ZONAS.index(nome)


Z = np.full(n, -1, np.int32)
letra = {'Left': 'E', 'Right': 'D'}
membro = np.zeros(n, bool)
for lado, sg in KR.LADOS:
    L = letra[lado]
    # braço
    fam = soma([lado + 'Arm', lado + 'ForeArm', lado + 'Hand', lado + 'ElbowHalf', lado + 'WristHalf']) + 0.5 * soma([], [lado + 'ShoulderHalf'])
    m = fam > 0.5
    membro |= m
    A, E, H = J[lado + 'Arm'], J[lado + 'ForeArm'], J[lado + 'Hand']
    u = unit(E - A); f = unit(H - E); Lu = np.linalg.norm(E - A); Lf = np.linalg.norm(H - E)
    ne = unit(u + f)
    se = (X - E) @ ne; sw = (X - H) @ f
    tu = ((X - A) @ u) / Lu; tf = ((X - E) @ f) / Lf
    dedos = {d: [soma([], ['%sHand%s%d' % (lado, d, i)]) for i in (1, 2, 3)] for d in KR.DEDOS}
    base = dedos['Thumb'][1] + sum(dedos[d][0] for d in KR.DEDOS if d != 'Thumb')
    ponta = dedos['Thumb'][2] + sum(dedos[d][1] + dedos[d][2] for d in KR.DEDOS if d != 'Thumb')
    z = np.full(n, -1, np.int32)
    z[:] = zona('braco_1_' + L)
    z[tu > 0.36] = zona('braco_2_' + L)
    z[tu > 0.68] = zona('braco_3_' + L)
    z[np.abs(se) < 0.035 * s] = zona('cotovelo_' + L)
    z[(se >= 0.035 * s)] = zona('antebraco_1_' + L)
    z[(se >= 0.035 * s) & (tf > 0.40)] = zona('antebraco_2_' + L)
    z[(se >= 0.035 * s) & (tf > 0.70)] = zona('antebraco_3_' + L)
    z[(se >= 0.035 * s) & (sw > -0.03 * s)] = zona('pulso_' + L)
    z[(se >= 0.035 * s) & (sw > 0.02 * s)] = zona('mao_' + L)
    z[base + ponta > 0.5] = zona('dedos_base_' + L)
    z[(base + ponta > 0.5) & (ponta > base)] = zona('dedos_ponta_' + L)
    Z[m] = z[m]
    # perna
    fam = soma([lado + 'UpLeg', lado + 'Leg', lado + 'Foot', lado + 'Toe', lado + 'KneeHalf', lado + 'AnkleHalf']) + 0.5 * soma([], [lado + 'HipHalf'])
    m = fam > 0.5
    membro |= m
    Q, K, T = J[lado + 'UpLeg'], J[lado + 'Leg'], J[lado + 'Foot']
    u = unit(K - Q); f = unit(T - K); Lu = np.linalg.norm(K - Q); Lf = np.linalg.norm(T - K)
    sk = (X - K) @ unit(u + f); st = (X - T) @ f
    tu = ((X - Q) @ u) / Lu; tf = ((X - K) @ f) / Lf
    art = soma([lado + 'Toe'])
    z = np.full(n, -1, np.int32)
    z[:] = zona('coxa_1_' + L)
    z[tu > 0.36] = zona('coxa_2_' + L)
    z[tu > 0.66] = zona('coxa_3_' + L)
    z[np.abs(sk) < 0.05 * s] = zona('joelho_' + L)
    z[sk >= 0.05 * s] = zona('canela_1_' + L)
    z[(sk >= 0.05 * s) & (tf > 0.40)] = zona('canela_2_' + L)
    z[(sk >= 0.05 * s) & (tf > 0.68)] = zona('canela_3_' + L)
    z[(sk >= 0.05 * s) & (st > -0.05 * s)] = zona('tornozelo_' + L)
    z[(sk >= 0.05 * s) & ((st > 0.03 * s) | (soma([], [lado + 'Foot']) + art > 0.75))] = zona('pe_' + L)
    z[art > 0.5] = zona('artelhos_' + L)
    Z[m] = z[m]

# tronco, pescoço e cabeça
cab = soma(['Jaw', 'LeftBrow', 'RightBrow', 'LeftMouth', 'RightMouth'], ['Head'])
rosto_v = np.zeros(n, bool); rosto_v[np.unique(F[mat_face == 1])] = True
tr = ~membro
zs = {'quadril': -9, 'cintura': J['Spine'][2] - 0.075 * s, 'costelas': J['Spine1'][2], 'peito': J['Spine2'][2] - 0.02 * s}
for lado, sg in KR.LADOS:
    L = letra[lado]
    do_lado = (X[:, 0] * sg >= 0)
    for ft, mf in (('frente', X[:, 1] < 0.02 * s), ('tras', X[:, 1] >= 0.02 * s)):
        for nome_z, z0 in zs.items():
            Z[tr & do_lado & mf & (X[:, 2] >= z0)] = zona('%s_%s_%s' % (nome_z, ft, L))
    alto = tr & do_lado & (X[:, 2] >= J['Neck'][2] - 0.05 * s)
    Z[alto] = zona('trapezio_' + L)
    Z[tr & do_lado & (X[:, 2] >= J[lado + 'Arm'][2] - 0.06 * s) & (X[:, 0] * sg > J[lado + 'Arm'][0] * sg - 0.045 * s)] = zona('ombro_' + L)
pesc = tr & (X[:, 2] >= J['Neck'][2] - 0.012 * s) & (np.abs(X[:, 0]) < 0.075 * s)
Z[pesc] = zona('pescoco_baixo')
Z[pesc & (X[:, 2] >= 0.5 * (J['Neck'][2] + J['Head'][2]))] = zona('pescoco_alto')
Z[cab > 0.5] = zona('cabeca')
for lado, sg in KR.LADOS:
    o_ = np.array(rig['orelhas'][lado]['fora'])
    Z[(cab > 0.5) & (np.linalg.norm(X - o_, axis=1) < 0.04 * s) & (X[:, 0] * sg > 0.062 * s)] = zona('orelha_' + letra[lado])
Z[rosto_v] = zona('rosto')
# em volta da axila (medida pelo k52c_axila.py): toda peça de tronco com mangas a declara
AXILA = np.load(os.path.join(SAI, 'k52_axila.npz')); VIRILHA = AXILA['virilha']; AXILA = AXILA['axila']
assert len(AXILA) == n, 'k52_axila.npz é de outra malha: rode o k52c_axila.py de novo'
for lado, sg in KR.LADOS:
    Z[AXILA & (X[:, 0] * sg > 0)] = zona('axila_' + letra[lado])
Z[VIRILHA] = zona('virilha')          # e toda calça, esta
# o calção some inteiro debaixo de uma calça: com o quadril dobrado, o verde aparecia pela folga do cós
CALCA_ALTO = max(v.co.z for v in O['Calca'].data.vertices)
Z[np.array([ZONAS[z_].startswith(('quadril_', 'cintura_')) for z_ in Z]) & (X[:, 2] < CALCA_ALTO - 0.010)] = zona('calcao')
assert (Z >= 0).all() and len(ZONAS) < 250
ar_v = np.zeros(n); ar_f = areas(X, F)
for k in range(3):
    np.add.at(ar_v, F[:, k], ar_f / 3)
print('[k53] %d zonas no corpo' % len(ZONAS))


def poe_uv2(o, valores):
    me = o.data
    uv = me.uv_layers.get('UV2') or me.uv_layers.new(name='UV2')
    dados = np.zeros(len(me.loops) * 2, np.float32)
    lv = np.zeros(len(me.loops), np.int32); me.loops.foreach_get('vertex_index', lv)
    dados[0::2] = (valores[lv] + 0.5) / 256.0; dados[1::2] = 0.5
    uv.data.foreach_set('uv', dados)
    me.uv_layers.active = me.uv_layers['UVMap']
    me.uv_layers['UVMap'].active_render = True


poe_uv2(corpo, Z)
# quanto a pele recua sob a camisa (x) e sob a calça (y), em fração de RECUO_MAX (medido em 17 poses pelo k52b_recuo.py)
RECUO_MAX = 0.040
rec = np.load(os.path.join(SAI, 'k52_recuo.npz'))
assert len(rec['Camisa']) == n, 'k52_recuo.npz é de outra malha: rode o k52b_recuo.py de novo'
u3 = corpo.data.uv_layers.get('UV3') or corpo.data.uv_layers.new(name='UV3')
lv = np.zeros(len(corpo.data.loops), np.int32); corpo.data.loops.foreach_get('vertex_index', lv)
u3.data.foreach_set('uv', (np.stack([rec['Camisa'][lv], rec['Calca'][lv]], 1) / RECUO_MAX).astype(np.float32).ravel())
corpo.data.uv_layers.active = corpo.data.uv_layers['UVMap']; corpo.data.uv_layers['UVMap'].active_render = True

# cabelo: o que um chapéu esconde (acima da linha das orelhas) e o resto
cabelo = O['Cabelo']
Xh, Fh, _ = le(cabelo)
z_orelha = max(rig['orelhas']['Left']['fora'][2], rig['orelhas']['Right']['fora'][2]) + 0.035 * s
Zh = np.where(Xh[:, 2] > z_orelha, zona('cabelo_alto'), zona('cabelo_baixo')).astype(np.int32)
poe_uv2(cabelo, Zh)

# ---------------- o que cada peça cobre ----------------
A = arestas_np(F, n)


def esfera(k):
    i = np.arange(k) + 0.5
    fi = np.arccos(1 - 2 * i / k); te = np.pi * (1 + 5 ** 0.5) * i
    return np.stack([np.cos(te) * np.sin(fi), np.sin(te) * np.sin(fi), np.cos(fi)], 1)


DIRS = esfera(260)


def cobertura(peca):
    """Zonas do corpo que a peça esconde por inteiro, com folga (ver o texto no alto do arquivo)."""
    Xp, Fp, _ = le(O[peca])
    bp = BVHTree.FromPolygons([Vector(p) for p in Xp], [tuple(int(i) for i in f) for f in Fp])
    perto = np.array([bp.find_nearest(Vector(p), 0.09)[0] is not None for p in X])
    tudo = BVHTree.FromPolygons([Vector(p) for p in X] + [Vector(p) for p in Xp],
                                [tuple(int(i) for i in f) for f in F] + [tuple(int(i) + n for i in f) for f in Fp])
    visto = ~perto
    cand = np.nonzero(perto)[0]
    for i in cand:
        p = X[i]; nv = N[i]
        for d in DIRS[(DIRS @ nv) > 0.2]:
            h = tudo.ray_cast(Vector(p + d * 1.2), Vector(-d), 1.3)
            # só conta se o raio chegou na própria pele (uma face do corpo), e não no tecido encostado nela
            if h[0] is not None and h[2] < len(F) and (np.array(h[0]) - p) @ (np.array(h[0]) - p) < 0.004 ** 2:
                visto[i] = True; break
    # Ilhas pequenas de pele vista no meio do tecido, longe de qualquer abertura, não são aberturas: é a pele
    # encostando ou atravessando a peça (a barra do calção do corpo faz isso na coxa). Não contam como vistas,
    # e esconder a zona é justamente o que resolve.
    pai = np.arange(n)

    def acha(v):
        while pai[v] != v:
            pai[v] = pai[pai[v]]; v = pai[v]
        return v
    for a, b in A[visto[A[:, 0]] & visto[A[:, 1]]]:
        ra, rb = acha(int(a)), acha(int(b))
        if ra != rb:
            pai[ra] = rb
    raiz = np.array([acha(int(v)) if visto[v] else -1 for v in range(n)])
    ilhas = 0
    for r in np.unique(raiz[raiz >= 0]):
        m = raiz == r
        if perto[m].all() and ar_v[m].sum() < 6e-4:
            visto[m] = False; ilhas += 1
            if ar_v[m].sum() > 1.5e-4:
                print('[k53]    %s: pele encostada ou atravessando perto de %s (%d vértices, %.1f cm2, zona %s)' % (peca, np.round(X[m].mean(0), 3), int(m.sum()), ar_v[m].sum() * 1e4, ZONAS[int(np.bincount(Z[m]).argmax())]))
    if os.environ.get('K53D'):
        for nome_z in os.environ['K53D'].split(','):
            m = (Z == ZONAS.index(nome_z)) & visto
            print('[k53]    vistos em %s: %d' % (nome_z, int(m.sum())))
            for i in np.nonzero(m)[0][:12]:
                q = bp.find_nearest(Vector(X[i]))
                print('[k53]       ', np.round(X[i], 3), 'peça a %.4f, por fora da pele: %s' % (q[3], (np.array(q[0]) - X[i]) @ N[i] > 0))
    d = dist_geo(X, A, np.nonzero(visto)[0], 0.05)
    fundo = ~np.isfinite(d) | (d > 0.035)
    # parte de cada zona que fica no fundo; a zona entra com 98,5% (ou 95% se a zona espelhada entrou: a peça é simétrica)
    parte = {nome: float(ar_v[(Z == k) & fundo].sum() / max(ar_v[Z == k].sum(), 1e-9)) for k, nome in enumerate(ZONAS) if (Z == k).any()}
    cobre = [nome for nome in ZONAS if parte.get(nome, 0) >= 0.985]
    for nome in ZONAS:
        par = nome[:-1] + ('D' if nome.endswith('_E') else 'E') if nome[-2:] in ('_E', '_D') else None
        if par in cobre and nome not in cobre and parte.get(nome, 0) >= 0.95:
            cobre.append(nome)
    cobre = [nome for nome in ZONAS if nome in cobre]
    parcial = {nome: round(v, 2) for nome, v in parte.items() if 0.3 < v and nome not in cobre}
    print('[k53] %s cobre %d zonas: %s' % (peca, len(cobre), ', '.join(cobre)))
    print('[k53]    quase: %s' % parcial)
    return cobre


PECAS = [
    {'id': 'corpo', 'malha': 'Kaya_Corpo', 'objeto': 'corpo', 'lugar': 'corpo', 'materiais': ['kaya_corpo_cor', 'kaya_rosto_cor', 'kaya_maos_cor'], 'cobre': []},
    {'id': 'cabelo', 'malha': 'Kaya_Cabelo', 'objeto': 'Cabelo', 'lugar': 'cabelo', 'materiais': ['kaya_traje_cor'], 'cobre': []},
    {'id': 'camisa_de_linho', 'malha': 'Kaya_Camisa', 'objeto': 'Camisa', 'lugar': 'tronco', 'materiais': ['kaya_traje_cor'], 'mede': True, 'recuo': 1},
    {'id': 'calca_de_algodao', 'malha': 'Kaya_Calca', 'objeto': 'Calca', 'lugar': 'pernas', 'materiais': ['kaya_traje_cor'], 'mede': True, 'recuo': 2},
    {'id': 'alpercatas', 'malha': 'Kaya_Alpercatas', 'objeto': 'Alpercatas', 'lugar': 'pes', 'materiais': ['kaya_alpercatas_cor'], 'cobre': []},
    {'id': 'correia', 'malha': 'Kaya_Correia', 'objeto': 'Correia', 'lugar': 'costas', 'materiais': ['kaya_correia_cor'], 'cobre': [], 'guardada': True},
]
for p in PECAS:
    if p.pop('mede', False):
        p['cobre'] = cobertura(p['objeto'])
        if p['lugar'] == 'tronco':
            p['cobre'] += [z_ for z_ in ('axila_E', 'axila_D') if z_ not in p['cobre']]
        else:
            p['cobre'] += [z_ for z_ in ('virilha', 'calcao') if z_ not in p['cobre']]
    # sola: o quanto a peça desce abaixo da planta do pé (o corpo sobe isso para a sola pisar no chão)
    zmin = min(v.co.z for v in O[p['objeto']].data.vertices)
    p['sola'] = round(max(0.0, -zmin), 4) if p['lugar'] == 'pes' else 0.0

# formas corretivas da roupa (k52d): direções de cada pose e a conta dos pesos, nos eixos do jogo (x para a direita dele, y para cima)
corretivos = []
for peca in ('Camisa', 'Calca'):
    for lado, _ in KR.LADOS:
        t = KC.tabela(arm, peca, lado); base, osso, filho = KC.OSSOS[peca]
        corretivos.append({'malhas': ['Kaya_Camisa', 'Kaya_Correia'] if peca == 'Camisa' else ['Kaya_Calca'], 'base': base, 'osso': lado + osso, 'filho': lado + filho,
                           'formas': t['formas'], 'meio': [KC.chave_meio(n) for p, n in KC.FORMAS if p == peca] if peca in KC.MEIO and lado == 'Right' else [], 'dirs': [round(float(v), 5) for d in t['dirs'] for v in (-d[0], d[2], -d[1])], 'mat': [round(float(v), 6) for v in t['mat'].ravel()]})
solta_pose(arm)
for o in (O['Camisa'], O['Calca'], O['Correia']):
    for k in o.data.shape_keys.key_blocks: k.value = 0

# ---------------- exporta ----------------
os.makedirs(JOGO, exist_ok=True)
for p in PECAS:
    o = O[p.pop('objeto')]
    o.name = p['malha']; o.data.name = p['malha']
    for poly in o.data.polygons:
        poly.use_smooth = True
# ---------------- o rosto na luz e o traço em volta da pele ----------------
# As pálpebras e os lábios esculpidos são rasos: a sombra dura do jogo parte a luz deles em barras soltas (sobre o olho, no
# canto da boca). Ali as normais são as de uma superfície alisada, e a sombra passa inteira ou não passa; o desenho já dá a forma.
A = arestas_np(F, n); u_ = np.full((n, 2), 9.0); mc = corpo.data; mc.calc_loop_triangles()
luv = np.zeros(len(mc.loops) * 2); mc.uv_layers['UVMap'].data.foreach_get('uv', luv); luv = luv.reshape(-1, 2)
do_rosto = np.repeat(mat_face == 1, 3); u_[lv[do_rosto]] = (luv[do_rosto] - 0.5) * 168.0      # mm a partir do meio do rosto (KayaFace.cginc)


def zona_do_rosto(cx, cy, rx, ry):
    q = np.hypot((np.abs(u_[:, 0]) - cx) / rx, (u_[:, 1] - cy) / ry); t = np.clip((1.35 - q) / 0.55, 0, 1)
    return t * t * (3 - 2 * t) * rosto_v


calma = np.maximum(zona_do_rosto(34, 40, 31, 21), zona_do_rosto(0, -31, 35, 17))
Ns = N.copy(); Ns /= np.linalg.norm(Ns, axis=1, keepdims=True)
for _ in range(3):
    lis = laplaciano(Ns, A, n, voltas=70); lis /= np.maximum(np.linalg.norm(lis, axis=1, keepdims=True), 1e-9)
    Ns = N + (lis - N) * calma[:, None]; Ns /= np.maximum(np.linalg.norm(Ns, axis=1, keepdims=True), 1e-9)
mc.use_auto_smooth = True; mc.auto_smooth_angle = np.pi
mc.polygons.foreach_set('use_smooth', np.ones(len(mc.polygons), bool)); mc.normals_split_custom_set_from_vertices(Ns.tolist())
print('[k53] normais do rosto alisadas em %d vértices (até %.0f graus)' % (int((calma > 0.05).sum()), np.degrees(np.arccos(np.clip((Ns * N).sum(1), -1, 1))).max()))
# O contorno é uma casca virada do avesso: num vão mais estreito que ele (o oco do punho, a prega do polegar, a axila) ela se
# corta em quadradinhos pretos. O alfa da cor de cada vértice o afina ali; de resto ele fica inteiro.
fino = np.zeros(n)
for lado, sg in KR.LADOS:
    lat = unit(J[lado + 'HandPinky1'] - J[lado + 'HandIndex1']); frente_ = unit(J[lado + 'HandMiddle2'] - J[lado + 'HandMiddle1']); palma = np.cross(lat, frente_) * sg
    mao = np.clip(soma([lado + 'Hand']) * 2, 0, 1); dedo = np.clip(soma([lado + 'HandIndex', lado + 'HandMiddle', lado + 'HandRing', lado + 'HandPinky']) * 2, 0, 1)
    fino = np.maximum(fino, mao * np.clip((N @ palma - 0.05) / 0.45, 0, 1))
    prega = 0.5 * (J[lado + 'HandThumb2'] + J[lado + 'HandIndex1']); fino = np.maximum(fino, mao * np.clip((0.030 - np.linalg.norm(X - prega, axis=1)) / 0.010, 0, 1))
for nome_z in ('axila_E', 'axila_D', 'virilha', 'orelha_E', 'orelha_D'):
    fino[Z == ZONAS.index(nome_z)] = np.maximum(fino[Z == ZONAS.index(nome_z)], 1)
fino = laplaciano(fino, A, n, voltas=6)
cor_c = np.ones((n, 4), np.float32); cor_c[:, 3] = 1 - 0.72 * np.clip(fino, 0, 1)
# Junto ao que está embaixo (o pé na palmilha, a sola no chão) uma casca 12 mm atrás fica enterrada, e o traço saía em lascas. O azul
# da cor diz onde ela está: 0 na borda da sola, à frente da parede; 1 a 12 mm dali, atrás dela como no resto. Assim ela nunca passa
# do chão, de nenhum ângulo. O pé começa em 0,42, nem à frente nem atrás: à frente, os dedos se riscariam uns aos outros.
RENTE = 0.012


def rente(z, chao): return np.clip((z - chao) / RENTE, 0, 1)


cor_c[:, 2] = np.where(X[:, 2] < 0.05, 0.42 + 0.58 * rente(X[:, 2], 0.0), 1)
if kaya_cabelo.COR in mc.color_attributes: mc.color_attributes.remove(mc.color_attributes[kaya_cabelo.COR])
mc.color_attributes.new(kaya_cabelo.COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor_c.ravel())
print('[k53] contorno mais fino em %.1f%% da pele' % (100 * (fino > 0.5).mean()))
# A boca dos bolsos e o gancho, com a coxa dobrada, e a axila da camisa, com o braço erguido, fecham sobre si, e a casca aparecia
# em pontinhos entre as dobras. Ali ela recua mais enquanto o membro está dobrado (KayaRig.Fold, ToonOutlineTextured.shader): o
# vermelho da cor marca o lado esquerdo e o verde o direito. A silhueta, o cadarço e a barra da manga ficam com a linha inteira.


def rampa(a_, b_, x_): t_ = np.clip((x_ - a_) / (b_ - a_), 0, 1); return t_ * t_ * (3 - 2 * t_)


def marca(o_, esq, dir_):
    ca = o_.data.color_attributes; cor = np.ones((len(o_.data.vertices), 4), np.float32)
    if kaya_cabelo.COR in ca:
        velha = np.zeros(cor.size, np.float32); ca[kaya_cabelo.COR].data.foreach_get('color', velha); cor[:, 3] = velha.reshape(-1, 4)[:, 3]; ca.remove(ca[kaya_cabelo.COR])
    cor[:, 0], cor[:, 1] = 1 - esq, 1 - dir_; ca.new(kaya_cabelo.COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor.ravel())
    print('[k53] contorno recuado nas dobras de %s: %d e %d de %d vértices' % (o_.name, (esq > 0.5).sum(), (dir_ > 0.5).sum(), len(cor)))


Xc, Fc, _ = le(O['Kaya_Calca']); Ac = arestas_np(Fc, len(Xc)); rot_ = np.arange(len(Xc))
while True:
    q_ = rot_.copy(); np.minimum.at(q_, Ac[:, 0], rot_[Ac[:, 1]]); np.minimum.at(q_, Ac[:, 1], rot_[Ac[:, 0]]); q_ = q_[q_]
    if (q_ == rot_).all(): break
    rot_ = q_
pano_ = rot_ == np.bincount(rot_).argmax(); ax_, zc = np.abs(Xc[:, 0]), Xc[:, 2]; cz_ = X[np.abs(X[:, 0]) < 0.004, 2].min(); alto_ = zc.max()
boca_ = rampa(0.070, 0.092, ax_) * rampa(alto_ - 0.235, alto_ - 0.205, zc) * (1 - rampa(alto_ - 0.045, alto_ - 0.03, zc)) * (1 - rampa(0.0, 0.03, Xc[:, 1]))
gan_ = (1 - rampa(0.045, 0.065, ax_)) * (1 - rampa(cz_ + 0.035, cz_ + 0.055, zc)) * rampa(cz_ - 0.09, cz_ - 0.06, zc) * (1 - rampa(0.02, 0.05, Xc[:, 1]))
dobra_ = np.maximum(boca_, gan_) * pano_; marca(O['Kaya_Calca'], dobra_ * rampa(-0.02, 0.02, Xc[:, 0]), dobra_ * rampa(-0.02, 0.02, -Xc[:, 0]))
Xs, _, _ = le(O['Kaya_Camisa']); axilas = []
for lado, sg in KR.LADOS:
    A_ = J[lado + 'Arm']; ao_longo = (Xs - A_) @ unit(J[lado + 'ForeArm'] - A_)
    axilas.append((1 - rampa(0.115, 0.150, np.linalg.norm((Xs - A_ - [-0.02 * sg, 0, -0.09]) * [1, 0.85, 0.75], axis=1))) * (1 - rampa(0.125, 0.150, ao_longo)) * rampa(0.03, 0.06, Xs[:, 0] * sg))
assert [l for l, _ in KR.LADOS] == ['Left', 'Right']; marca(O['Kaya_Camisa'], *axilas)
Xa = le(O['Kaya_Alpercatas'])[0]; cor_a = np.ones((len(Xa), 4), np.float32); cor_a[:, 2] = rente(Xa[:, 2], Xa[:, 2].min()); ca = O['Kaya_Alpercatas'].data.color_attributes
if kaya_cabelo.COR in ca: ca.remove(ca[kaya_cabelo.COR])
ca.new(kaya_cabelo.COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor_a.ravel())
print('[k53] contorno rente ao chão: sola a %.1f mm, %d pontos dela e %d do pé' % (Xa[:, 2].min() * 1000, (cor_a[:, 2] < 1).sum(), (cor_c[:, 2] < 1).sum()))
# cor por vértice: a do cabelo (kaya_cabelo.tinta), a da calça, a da sola e, na camisa, o contorno que some na beira da gola (k51d)
for p in PECAS:
    ca = O[p['malha']].data.color_attributes
    for nome_c in [a.name for a in ca if not (p['id'] in ('corpo', 'cabelo', 'camisa_de_linho', 'calca_de_algodao', 'alpercatas') and a.name == kaya_cabelo.COR)]:
        ca.remove(ca[nome_c])
bpy.ops.object.select_all(action='DESELECT')
for p in PECAS:
    O[p['malha']].select_set(True)
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
arm.data.pose_position = 'REST'
# o exportador do Blender grava zeros no lugar das normais das formas: aqui entram as que o k52d calculou
import io_scene_fbx.export_fbx_bin as EX  # noqa: E402
NORMAIS = np.load(os.path.join(SAI, 'k52_normais.npz')); DE = {p['malha']: p['malha'].split('_')[1] for p in PECAS}
formas_, vetor_ = EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array; fila = []


def formas_com_nome(root, me_obj, me, dados, *resto):
    if me in dados.data_deformers_shape:
        for forma, (_, _, _, quem) in dados.data_deformers_shape[me][2].items():
            fila.append(NORMAIS['%s|%s' % (DE[me_obj.bdata.name], forma.name)][np.asarray(quem)])
    formas_(root, me_obj, me, dados, *resto)
    assert not fila, 'sobraram normais de formas'


def vetor_com_normal(elem, nome_e, valores):
    if fila and nome_e == b'Normals':
        n_ = fila.pop(0); assert n_.size == valores.size; valores = n_.astype(np.float64).ravel()
    return vetor_(elem, nome_e, valores)


EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array = formas_com_nome, vetor_com_normal
# o umbigo só existe no que vai para o jogo: o k53.blend guarda a malha de sempre, base das armaduras e da Anahí
sys.path.insert(0, os.path.join(RAIZ, 'Tools')); import umbigo  # noqa: E402
sem_umbigo = O['Kaya_Corpo'].data; sem_umbigo.name = 'sem_umbigo'; O['Kaya_Corpo'].data = sem_umbigo.copy(); O['Kaya_Corpo'].data.name = 'Kaya_Corpo'; umbigo.esculpe(O['Kaya_Corpo'], 'kaya', kaya_cabelo.COR)
bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'kaya.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False,
                         primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, bake_anim=False,
                         object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_armature_deform_only=False, colors_type='LINEAR')
com_umbigo = O['Kaya_Corpo'].data; O['Kaya_Corpo'].data = sem_umbigo; bpy.data.meshes.remove(com_umbigo); sem_umbigo.name = 'Kaya_Corpo'
# as texturas vão para o jogo pelo k54_texturas.py, que preenche o que fica fora das ilhas de UV de cada uma
usos = {}
for p in PECAS:
    o = O[p['malha']]
    for i, nome in enumerate(p['materiais']):
        usos[nome + '|' + p['id']] = kaya_uv.triangulos_uv(o, i if len(p['materiais']) > 1 else None)
np.savez_compressed(os.path.join(SAI, 'k53_uv.npz'), **usos)
# o importador pode trocar a ordem das partes de uma malha: o jogo as reconhece pelo tamanho, da maior para a menor
for p in PECAS:
    if len(p['materiais']) > 1:
        quantas = np.bincount([f.material_index for f in O[p['malha']].data.polygons], minlength=len(p['materiais']))
        ordem = np.argsort(-quantas)
        assert len(set(quantas.tolist())) == len(quantas)
        p['materiais'] = [p['materiais'][i] for i in ordem]
        print('[k53] partes de %s: %s' % (p['malha'], ', '.join('%s %d' % (p['materiais'][k], quantas[i]) for k, i in enumerate(ordem))))

# como a mão fecha (kaya_punho.py): os giros saem do quadro da mão para o de cada osso, na convenção do jogo
fecha = json.load(open(os.path.join(SAI, 'mao_giros.json')))
espelho = np.diag([-1.0, 1.0, 1.0])
dedos = []
for lado, _ in KR.LADOS:
    Q = np.array(rig['maos'][lado]['quadro'])
    for nome, giros in fecha['giros'].items():
        osso = lado + 'Hand' + nome; B = np.array(rig['quadros'][osso]); q4 = []
        antes = None
        for R in giros:
            G = espelho @ (B.T @ (Q @ np.array(R) @ Q.T) @ B) @ espelho
            q = Matrix(G.tolist()).to_quaternion(); q = np.array([q.x, q.y, q.z, q.w])
            if antes is not None and q @ antes < 0:
                q = -q
            antes = q; q4 += [round(float(v), 5) for v in q]
        dedos.append({'osso': osso, 'giros': q4})

nucleo = set(rig['nucleo'])
json.dump({'bones': [b for b in rig['repouso'] if b['name'] in nucleo]}, open(os.path.join(JOGO, 'kaya_repouso.json'), 'w', encoding='utf-8'), indent=1)
dados = {
    'altura': rig['altura'],
    'ossos': len(arm.data.bones),
    'nucleo': rig['nucleo'],
    'torcoes': [{'osso': o_, 'filho': f_, 'modo': m_, 'niveis': [{'osso': a, 'f': b} for a, b in niveis]} for o_, f_, m_, niveis in rig['torcoes']],
    'meias': [{'osso': o_, 'pai': p_, 'filho': f_, 'modo': m_} for o_, p_, f_, m_ in rig['meias']],
    'encaixes': [{'nome': k, 'osso': v['osso'], 'uso': v['uso']} for k, v in rig['encaixes'].items()],
    'zonas': ZONAS,
    'recuo_max': RECUO_MAX,
    'pecas': PECAS,
    'corretivos': corretivos,
    'mechas': list(kaya_cabelo.OSSOS),
    'largura_corretivos': KC.LARGURA,
    'passo_dedos': fecha['dobras'][1] - fecha['dobras'][0],
    'dedos': dedos,
}
json.dump(dados, open(os.path.join(JOGO, 'kaya_rig.json'), 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SAI, 'k53.blend'))
print('[k53] kaya.fbx: %d ossos, %s' % (len(arm.data.bones), ', '.join('%s %d tri' % (p['malha'], len(O[p['malha']].data.polygons)) for p in PECAS)))
print('[k53] pronto')
