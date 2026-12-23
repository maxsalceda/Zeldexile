"""Etapa 52: esqueleto final e pesos do Kaya.

  blender -b --factory-startup -P Tools/Kaya/k52_esqueleto.py

- Leva o modelo ao tamanho final (1,71 m do chão ao alto do crânio), com o quadril sobre a origem.
- Coloca as juntas do tronco como as do esqueleto dos clipes (coluna levemente inclinada, clavículas descendo para
  os ombros), para os clipes não entortarem o corpo, e dá a cada osso do núcleo o mesmo quadro (eixos) que o osso
  do clipe tem, girado até a pose de costura.
- Acrescenta torções em níveis, meia-juntas, dedos do pé, rosto e encaixes.
- Calcula os pesos: calor dos ossos como base, cabeça rígida, dedos separados, meia-juntas nas zonas de transição,
  torção repartida ao longo dos membros, dedos do pé e rosto por regra; as roupas herdam os pesos da pele.
Saída: Builds/kaya/k52.blend e k52_rig.json.
"""
import bpy, os, sys, json, math
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
import kaya_rig as KR
from kaya_pesos import Malha, suave, plano_por, reparte
import kaya_correia
import kaya_cabelo
import kaya_gola
import kaya_mao
import kaya_pe

abre('k51d.blend')
O = bpy.data.objects
corpo = O['corpo']
D = json.load(open(os.path.join(OUT, 'k51d_juntas.json')))
J0 = {k: np.array(v) for k, v in D['juntas'].items()}; info = D['info']
PECAS = ('Cabelo', 'Camisa', 'Calca', 'Alpercatas')
Z = np.array([0.0, 0.0, 1.0])
I3 = np.eye(3)

for nm in PECAS:
    furos, aberturas = tapa_furos(O[nm])
    print('[k52] %s: %d furos fechados %s; aberturas (arestas, perímetro) %s' % (nm, len(furos), furos[:8], aberturas[:10]))

# ---------------- tamanho final ----------------
ALTURA = 1.75
topo = O['Cabelo']['topo']                      # medido antes de o cabelo perder os talos do alto (kaya_cabelo.limpa)
s = ALTURA / topo
xc = D['x_corpo']; y_quadril = J0['LeftUpLeg'][1] + 0.008
orig = np.array([xc, y_quadril, 0.0])


def leva(p):
    return (np.asarray(p, np.float64) - orig) * s


for nm in ('corpo',) + PECAS:
    poe_co(O[nm], leva(co(O[nm])))
J = {k: leva(v) for k, v in J0.items()}
zq = D['z_queixo'] * s; x0 = (D['x_meio'] - xc) * s
X, F, UV = le(corpo)
n = len(X)
rot_dedo = {l: np.rint(grupo(corpo, 'k_dedo_' + l) * 10).astype(int) for l, _ in KR.LADOS}
rot_art = {l: np.rint(grupo(corpo, 'k_artelho_' + l) * 10).astype(int) for l, _ in KR.LADOS}
bvh = BVHTree.FromPolygons([Vector(p) for p in X], [tuple(int(i) for i in f) for f in F])
print('[k52] escala %.4f; topo do crânio %.4f, do cabelo %.4f; queixo %.4f' % (s, X[:, 2].max(), co(O['Cabelo'])[:, 2].max(), zq))


def raio(de, para, padrao=None):
    h = bvh.ray_cast(Vector(de), Vector(unit(para)))
    if h[0] is None:
        return np.asarray(padrao if padrao is not None else de, np.float64)
    return np.array(h[0])


pele = Malha(X, F)
assert pele.n == n and (pele.inv == np.arange(n)).all(), 'a pele tem vértices repetidos'

# ---------------- junta do ombro no centro da capa do ombro ----------------
# A junta que veio do esqueleto automático ficava 2 cm para dentro e 2,5 cm abaixo do centro do ombro: girando ali, o
# alto do ombro varria um arco grande e entrava no trapézio. O centro certo fica no eixo do braço (medido em duas
# fatias do braço livre), a 60% da altura entre o fundo da axila e o alto do ombro.
AXILA = {}
_tc = X[F].mean(1); _ar = areas(X, F)
_novo = {}
for lado, sg in KR.LADOS:
    a0 = J[lado + 'Arm']; e0 = J[lado + 'ForeArm']
    ap = pele.fenda(sg, a0[2] - 0.03, a0[2] - 0.16, 0.08)
    AXILA[lado] = ap
    topo_z = raio([a0[0], a0[1], a0[2] + 0.4], [0, 0, -1])[2]
    zj = ap[2] + 0.60 * (topo_z - ap[2])
    ax = unit(e0 - a0); centros = []
    for fr in (0.55, 0.9):
        p = a0 + (e0 - a0) * fr
        rel = _tc - p; ao_longo = rel @ ax
        m = (np.abs(ao_longo) < 0.012) & (np.linalg.norm(rel - np.outer(ao_longo, ax), axis=1) < 0.075) & (_tc[:, 0] * sg > ap[0] * sg)
        centros.append((_tc[m] * _ar[m, None]).sum(0) / _ar[m].sum())
    dire = unit(centros[0] - centros[1])
    _novo[lado] = centros[0] + dire * ((zj - centros[0][2]) / dire[2])
    print('[k52] ombro %s: axila em x %.3f z %.3f, alto do ombro em z %.3f; junta de %s para %s' % (lado, ap[0], ap[2], topo_z, np.round(a0, 3), np.round(_novo[lado], 3)))
_m = 0.5 * (_novo['Left'] * np.array([1, 1, 1]) + _novo['Right'] * np.array([-1, 1, 1]))
for lado, sg in KR.LADOS:
    J[lado + 'Arm'] = _m * np.array([sg, 1, 1])

# ---------------- juntas do tronco (como as dos clipes) ----------------
quadril_z = J['LeftUpLeg'][2]
braco_z = 0.5 * (J['LeftArm'][2] + J['RightArm'][2]); braco_y = 0.5 * (J['LeftArm'][1] + J['RightArm'][1])
z_cab = zq + 0.022 * s
tronco = [('Hips', quadril_z + 0.045 * s, 0.0), ('Spine', quadril_z + 0.157 * s, 0.009 * s), ('Spine1', quadril_z + 0.277 * s, 0.019 * s),
          ('Spine2', braco_z - 0.045 * s, 0.032 * s), ('Neck', J['Neck'][2], 0.042 * s), ('Head', z_cab, 0.030 * s)]
for nome, z, y in tronco:
    J[nome] = np.array([0.0, y, z])
J['HeadTop_End'] = np.array([0.0, J['Head'][1] - (X[:, 2].max() - z_cab) * 0.118, X[:, 2].max()])
for lado, sg in KR.LADOS:
    a = J[lado + 'Arm']
    J[lado + 'Shoulder'] = np.array([sg * 0.049 * s if abs(a[0]) > 0.1 else 0, a[1], a[2] + 0.037 * s])
    # ponta do pé: no eixo do próprio pé, na altura da junta dos dedos
    T = J[lado + 'Foot']; f = unit(np.array(info[lado + '_pe']['frente']) * np.array([1, 1, 0]))
    J[lado + 'ToeBase'] = np.array([T[0] + f[0] * 0.1333 * s, T[1] + f[1] * 0.1333 * s, 0.022 * s])
print('[k52] quadril em z %.4f (as pernas saem de z %.4f); pescoço %.4f; cabeça gira em %.4f' % (J['Hips'][2], quadril_z, J['Neck'][2], z_cab))

NUCLEO, PAI = KR.nucleo()

# ---------------- quadros do núcleo, casados com o T dos clipes ----------------
Mu = np.array([[-1.0, 0, 0], [0, 0, 1], [0, -1, 0]]); Su = np.diag([-1.0, 1, 1])


def U(p):
    return Mu @ np.asarray(p, np.float64)


def quat_m(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def m_quat(m):
    q = Matrix(np.asarray(m).tolist()).to_quaternion()
    return [q.x, q.y, q.z, q.w]


CLIPE = os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned', 'Animacoes', 'heroi_ataque_basico_1_repouso.json')
clipe = {}
ordem_c = []
for b in json.load(open(CLIPE))['bones']:
    nm = b['name'].split(':')[-1]
    clipe[nm] = {'pai': b['parent'].split(':')[-1] if b['parent'] else '', 'R': quat_m(b['rot']), 'p': np.array(b['pos'], np.float64)}
    ordem_c.append(nm)
clipT = {}
for nm in ordem_c:
    p = clipe[nm]['pai']
    clipT[nm] = (clipT[p] if p in clipT else I3) @ clipe[nm]['R']


def mira(nome, tem, pai_de, ordem, desloc):
    """A regra do jogo (RestPose.Aim): para onde o osso aponta, ou None."""
    if nome == 'Hips':
        return None
    if nome == 'Spine2' and tem('Neck'):
        return desloc('Neck')
    if nome.endswith('Hand') and 'HandThumb' not in nome:
        a, b = nome + 'Index1', nome + 'Ring1'
        if tem(a) and tem(b):
            return (desloc(a) + desloc(b)) * 0.5
    so = None
    for o in ordem:
        if pai_de(o) != nome:
            continue
        if so is not None:
            return None
        so = o
    return None if so is None else desloc(so)


def mira_clipe(nome):
    return mira(nome, lambda k: k in clipe, lambda k: clipe[k]['pai'], ordem_c, lambda k: clipe[k]['p'])


# pontas do pé e do dedão: na direção em que o clipe as tem, para o pé ficar plano quando o clipe o deixa plano
for lado, sg in KR.LADOS:
    c = unit(clipT[lado + 'ToeBase'] @ mira_clipe(lado + 'ToeBase'))
    cb = Mu.T @ c
    pe = np.nonzero(rot_art[lado] > 0)[0]
    J[lado + 'Toe_End'] = J[lado + 'ToeBase'] + cb * max(0.04, float(((X[pe] - J[lado + 'ToeBase']) @ cb).max()))
MIRA_PROPRIA = {lado + 'Foot': unit(clipT[lado + 'Foot'] @ mira_clipe(lado + 'Foot')) for lado, _ in KR.LADOS}


def mira_heroi(nome):
    """Direção (no mundo, convenção da Unity) para onde o osso aponta na pose de costura."""
    if nome in MIRA_PROPRIA:
        return MIRA_PROPRIA[nome]
    if nome == 'Hips':
        return None
    if nome == 'Spine2':
        return U(J['Neck'] - J['Spine2'])
    if nome.endswith('Hand') and 'HandThumb' not in nome:
        return U(0.5 * (J[nome + 'Index1'] + J[nome + 'Ring1']) - J[nome])
    filhos = [k for k in NUCLEO if PAI[k] == nome]
    if len(filhos) != 1:
        return None
    return U(J[filhos[0]] - J[nome])


def substituto(nome):
    for lado, _ in KR.LADOS:
        for k in range(1, 5):
            if nome == '%sHandMiddle%d' % (lado, k):
                return '%sHandIndex%d' % (lado, k)
            if nome == '%sHandPinky%d' % (lado, k):
                return '%sHandRing%d' % (lado, k)
    return None


Au = {}; Du = {}; Tu = {}
for N in NUCLEO:
    P = PAI[N]
    DP = Du[P] if P else I3; TP = Tu[P] if P else I3
    ah = mira_heroi(N)
    if N in clipe:
        base = clipT[N]; c = mira_clipe(N)
        if ah is not None and c is not None and np.linalg.norm(ah) > 1e-9 and np.linalg.norm(c) > 1e-9:
            G = rot_de_para(base @ unit(c), DP @ unit(ah))
            Au[N] = DP.T @ G @ base; Du[N] = G.T @ DP
        else:
            Au[N] = DP.T @ base; Du[N] = DP
        Tu[N] = base
    else:
        pr = substituto(N)
        assert pr is not None, N + ' não existe no clipe e não tem substituto'
        base = TP @ clipe[pr]['R']
        c = mira_clipe(pr)
        c = unit(c) if c is not None else np.array([0.0, 1.0, 0.0])
        G = rot_de_para(base @ c, DP @ unit(ah)) if ah is not None else I3
        Tu[N] = G @ base; Au[N] = DP.T @ Tu[N]; Du[N] = DP

# repouso do núcleo, como o jogo o lê
repouso = []
for N in NUCLEO:
    P = PAI[N]
    AP = Au[P] if P else I3; pP = U(J[P]) if P else np.zeros(3)
    Rl = AP.T @ Au[N]; pl = AP.T @ (U(J[N]) - pP)
    item = {'name': N, 'parent': P or '', 'rot': [float(v) for v in m_quat(Rl)], 'pos': [float(v) for v in pl]}
    if N in MIRA_PROPRIA:
        item['aim'] = [float(v) for v in Au[N].T @ MIRA_PROPRIA[N]]
    repouso.append(item)

# confere: repete a conta do jogo (DirectClip) e vê se a correção de cada osso é nula
rep = {b['name']: b for b in repouso}


def mira_json(nome):
    if 'aim' in rep[nome]:
        return np.array(rep[nome]['aim'])
    return mira(nome, lambda k: k in rep, lambda k: rep[k]['parent'], [b['name'] for b in repouso], lambda k: np.array(rep[k]['pos']))


heroT = {}; pior = (0.0, '')
for b in repouso:
    N = b['name']; up = heroT[b['parent']] if b['parent'] else I3
    r = up @ quat_m(b['rot'])
    if N in clipe:
        ha, ca = mira_json(N), mira_clipe(N)
        if ha is not None and ca is not None and ha @ ha > 1e-12 and ca @ ca > 1e-12:
            r = rot_de_para(r @ ha, clipT[N] @ ca) @ r
        ang = math.degrees(math.acos(max(-1, min(1, (np.trace(clipT[N].T @ r) - 1) / 2))))
        if ang > pior[0]:
            pior = (ang, N)
    heroT[N] = r
print('[k52] quadros do núcleo: maior diferença para o T do clipe %.4f graus (%s)' % pior)
for N in ('Spine', 'Spine2', 'Neck', 'LeftShoulder', 'LeftArm', 'LeftForeArm', 'LeftHand', 'LeftUpLeg', 'LeftLeg', 'LeftFoot', 'LeftToeBase'):
    print('[k52]   %-13s do repouso ao T: %.1f graus' % (N, math.degrees(math.acos(max(-1, min(1, (np.trace(Du[N]) - 1) / 2))))))

RB = {N: Mu.T @ Au[N] @ Su for N in NUCLEO}        # matriz do osso no Blender

# ---------------- ossos extras ----------------
EX_PAI = {}; EX_M = {}; SEM_PESO = set(k for k in NUCLEO if k.endswith('4') or k.endswith('_End'))


def quadro(y, z):
    """Matriz de osso (Blender) cujo eixo Y da Unity aponta para y e o Z para z (vetores do mundo do Blender)."""
    y = unit(y); z = unit(z - y * (z @ y))
    return np.stack([np.cross(y, z), y, z], 1)


IDENT = quadro([0, 0, 1], [0, -1, 0])
for lado, sg in KR.LADOS:
    for osso, filho, modo, niveis in KR.torcoes(lado):
        for nome, fr in niveis:
            J[nome] = J[osso] + (J[filho] - J[osso]) * min(fr, 0.9)
            EX_PAI[nome] = osso; EX_M[nome] = RB[osso]
    for nome, pai_nome, segue, modo in KR.meias(lado):
        J[nome] = J[segue].copy(); EX_PAI[nome] = pai_nome; EX_M[nome] = RB[segue]
    td = np.array(info[lado + '_pe']['dedos_frente'])
    for d in KR.ARTELHOS:
        for i in (1, 2):
            nome = '%sToe%s%d' % (lado, d, i)
            EX_PAI[nome] = lado + 'ToeBase' if i == 1 else '%sToe%s1' % (lado, d)
            dire = unit(J['%sToe%s%d' % (lado, d, i + 1)] - J[nome])
            EX_M[nome] = rot_de_para(RB[lado + 'ToeBase'][:, 1], dire) @ RB[lado + 'ToeBase']
        J.pop('%sToe%s3' % (lado, d))
PONTA_ART = {k: v for k, v in ((('%sToe%s3' % (l, d)), leva(J0['%sToe%s3' % (l, d)])) for l, _ in KR.LADOS for d in KR.ARTELHOS)}

# rosto
orelha = {}
cab_v = (X[:, 2] > zq + 0.03 * s) & (X[:, 2] < zq + 0.14 * s) & (X[:, 1] > 0.0)
for lado, sg in KR.LADOS:
    i = np.nonzero(cab_v)[0]
    k = i[np.argmax(X[i, 0] * sg)]
    perto = i[np.abs(X[i, 0] - X[k, 0]) < 0.012]
    baixo = perto[X[perto, 2] < X[perto, 2].min() + 0.006]
    orelha[lado] = {'fora': X[k].copy(), 'lobulo': X[baixo].mean(0), 'y': (X[perto, 1].min(), X[perto, 1].max())}
y_atm = 0.5 * (orelha['Left']['y'][0] + orelha['Right']['y'][0]) - 0.006 * s
J['Jaw'] = np.array([x0, y_atm, zq + 0.092 * s]); EX_PAI['Jaw'] = 'Head'; EX_M['Jaw'] = IDENT
Y_CAB = J['Head'][1] - 0.0163                 # meio da cabeça, de frente para trás
ROSTO = {'BrowInner': (0.022, 0.119), 'BrowOuter': (0.048, 0.125), 'MouthCorner': (0.0262, 0.0434)}
for lado, sg in KR.LADOS:
    for nome, (dx, dz) in ROSTO.items():
        p = raio([x0 + sg * dx * s, 0.03, zq + dz * s], [0, -1, 0])
        J[lado + nome] = p; EX_PAI[lado + nome] = 'Head'; EX_M[lado + nome] = IDENT
for nome, (dx, dy, dz) in kaya_cabelo.OSSOS.items():
    J[nome] = np.array([x0 + dx * 0.001, Y_CAB + dy * 0.001, zq + dz * 0.001]); EX_PAI[nome] = 'Head'; EX_M[nome] = IDENT
print('[k52] mandíbula gira em y %.3f z %.3f; lóbulos %s e %s' % (J['Jaw'][1], J['Jaw'][2], np.round(orelha['Left']['lobulo'], 3), np.round(orelha['Right']['lobulo'], 3)))

# encaixes de equipamento
ENCAIXES = {}


def encaixe(nome, pai_nome, p, y, z, nota):
    J[nome] = np.asarray(p, np.float64); EX_PAI[nome] = pai_nome; EX_M[nome] = quadro(y, z); SEM_PESO.add(nome)
    ENCAIXES[nome] = {'osso': pai_nome, 'uso': nota}


C = J['Spine2'] + Z * 0.03 * s
encaixe('Encaixe_Peito', 'Spine2', raio(C, [0, -1, 0]), Z, [0, -1, 0], 'peito: broches, alças, medalhões')
encaixe('Encaixe_Costas', 'Spine2', raio(C, [0, 1, 0]), Z, [0, 1, 0], 'meio das costas: escudo, mochila, capa')
for lado, sg in KR.LADOS:
    letra = 'E' if sg > 0 else 'D'
    encaixe('Encaixe_Costas' + letra, 'Spine2', raio(C + np.array([sg * 0.075 * s, 0, 0.05 * s]), [0, 1, 0]), Z, [0, 1, 0], 'omoplata: bainha, aljava, arco')
C = J['Hips'] + Z * 0.06 * s
encaixe('Encaixe_Cintura', 'Hips', raio(C, [0, -1, 0]), Z, [0, -1, 0], 'frente do cinto: fivela, bolsa')
encaixe('Encaixe_CinturaTras', 'Hips', raio(C, [0, 1, 0]), Z, [0, 1, 0], 'trás do cinto: adaga, bolsa')
encaixe('Encaixe_Cabeca', 'Head', J['HeadTop_End'], Z, [0, -1, 0], 'topo do crânio: chapéu, elmo, capuz')
encaixe('Encaixe_Rosto', 'Head', raio([x0, 0.03, zq + 0.105 * s], [0, -1, 0]), Z, [0, -1, 0], 'entre os olhos: máscara, óculos')
encaixe('Encaixe_Pescoco', 'Neck', J['Neck'] + np.array([0, -0.012 * s, 0.03 * s]), Z, [0, -1, 0], 'base do pescoço: colar, cachecol')
for lado, sg in KR.LADOS:
    letra = 'E' if sg > 0 else 'D'
    lat = np.array([float(sg), 0, 0])
    encaixe('Encaixe_Orelha' + letra, 'Head', orelha[lado]['lobulo'], Z, [0, -1, 0], 'lóbulo: brinco')
    encaixe('Encaixe_Ombro' + letra, 'Shoulder' if False else lado + 'Shoulder', raio(J[lado + 'Arm'], Z), Z, lat, 'alto do ombro: ombreira')
    encaixe('Encaixe_Quadril' + letra, 'Hips', raio(J['Hips'] + Z * 0.04 * s, lat), Z, lat, 'lado do cinto: bainha da espada, aljava')
    q = J[lado + 'UpLeg'] + (J[lado + 'Leg'] - J[lado + 'UpLeg']) * 0.35
    encaixe('Encaixe_Coxa' + letra, lado + 'UpLeg', raio(q, lat), Z, lat, 'lado da coxa: coldre, faca')
    encaixe('Encaixe_Joelho' + letra, lado + 'Leg', raio(J[lado + 'Leg'], [0, -1, 0]), Z, [0, -1, 0], 'frente do joelho: joelheira')
    encaixe('Encaixe_Tornozelo' + letra, lado + 'Leg', J[lado + 'Leg'] + (J[lado + 'Foot'] - J[lado + 'Leg']) * 0.92, Z, [0, -1, 0], 'tornozelo: tornozeleira')
    ao = np.array(info[lado + '_palma']['ao_longo']); atr = np.array(info[lado + '_palma']['atravessado'])
    palma = unit(np.cross(ao, atr))
    if palma[0] * sg > 0:
        palma = -palma                                # as palmas olham para as coxas
    eixo = unit(J[lado + 'Hand'] - J[lado + 'ForeArm'])
    dorso = unit(-palma - eixo * (-palma @ eixo))
    q = J[lado + 'ForeArm'] + (J[lado + 'Hand'] - J[lado + 'ForeArm']) * 0.45
    encaixe('Encaixe_Antebraco' + letra, lado + 'ForeArm', raio(q, dorso), -eixo, dorso, 'costas do antebraço: escudo, braçadeira')
    encaixe('Encaixe_Pulso' + letra, lado + 'ForeArm', J[lado + 'ForeArm'] + (J[lado + 'Hand'] - J[lado + 'ForeArm']) * 0.93, -eixo, dorso, 'pulso: pulseira, luva')
    # O canal que os dedos fazem ao fechar em volta de um cabo, medido na mão esculpida com a dobra de quem segura (75):
    # o meio dele e a direção em que o cabo passa, saindo pelo lado do polegar um pouco inclinado para a frente.
    Qm = np.array(D['maos'][lado]['quadro']); mm = D['maos'][lado]['mm'] * s
    encaixe('Encaixe_Mao' + letra, lado + 'Hand', J[lado + 'Hand'] + Qm @ (np.array([-7.3, 80.3, 28.7]) * mm), Qm @ unit([0.965, 0.25, 0.06]), Qm @ np.array([0.0, 1.0, 0.0]),
            'palma: o que a mão segura. Y aponta para o lado do polegar (a lâmina), Z para a ponta dos dedos')

EXTRAS = list(EX_PAI.keys())
TODOS_PAI = dict(PAI); TODOS_PAI.update(EX_PAI)
TODOS_M = dict(RB); TODOS_M.update(EX_M)
print('[k52] ossos: %d do núcleo + %d extras (%d encaixes) = %d' % (len(NUCLEO), len(EXTRAS), len(ENCAIXES), len(NUCLEO) + len(EXTRAS)))

# ---------------- pesos da pele ----------------
aponta = {'Hips': 'Spine', 'Spine2': 'Neck', 'Head': 'HeadTop_End'}
for lado, _ in KR.LADOS:
    aponta.update({lado + 'Hand': lado + 'HandMiddle1', lado + 'ToeBase': lado + 'Toe_End', lado + 'Foot': lado + 'ToeBase', lado + 'Shoulder': lado + 'Arm'})
tmp_arm = monta_armadura('arm_tmp', {k: J[k] for k in NUCLEO}, PAI, aponta)
for b in tmp_arm.data.bones:
    if b.name in SEM_PESO:
        b.use_deform = False
tmp = corpo.copy(); tmp.data = corpo.data.copy(); tmp.name = 'tmp_calor'
bpy.context.scene.collection.objects.link(tmp)
for g in list(tmp.vertex_groups):
    tmp.vertex_groups.remove(g)
prende(tmp, tmp_arm, automatico=True)
Wb, nb = matriz_pesos(tmp)
assert (Wb.sum(1) > 0.5).all(), 'calor dos ossos deixou vértices sem peso'
bpy.data.objects.remove(tmp, do_unlink=True); bpy.data.objects.remove(tmp_arm, do_unlink=True)
Wb = Wb / Wb.sum(1, keepdims=True)
print('[k52] calor dos ossos: influências por vértice', np.bincount((Wb > 0.02).sum(1)).tolist(), '; quinto maior peso: máximo %.3f' % float(np.partition(Wb, -5, axis=1)[:, -5].max()))
Ab = arestas_np(F, n)
PRM = {'voltas': 60, 'ombro': (0.025, 0.065), 'quadril': (0.050, 0.060), 'raio_ombro': (0.17, 0.25), 'raio_quadril': (0.19, 0.28),
       'poda': 0.03, 'manga': (0.095, 0.034), 'alto_ombro': 0.6, 'meia_ombro': 0.35, 'meia_quadril': 0.6, 'perto_ombro': (0.07, 0.15), 'perto_quadril': (0.10, 0.20)}
if os.environ.get('K52'):
    PRM.update(json.loads(os.environ['K52']))


# Ombro e quadril: o calor dos ossos troca de tronco para membro em menos de 1 cm no fundo da axila e da virilha, e nesta
# malha de triângulos irregulares isso rasga a pele quando o braço sobe. Aqui os pesos da região são alisados até
# virarem um campo suave e depois a passagem é apertada de novo com uma curva: fica larga o bastante para a pele
# esticar por igual, e sem ruído.
BRACO = {l: [l + 'Arm', l + 'ForeArm', l + 'Hand'] + ['%sHand%s%d' % (l, d, i) for d in KR.DEDOS for i in (1, 2, 3)] for l, _ in KR.LADOS}
PERNA = {l: [l + 'UpLeg', l + 'Leg', l + 'Foot', l + 'ToeBase'] for l, _ in KR.LADOS}
regiao = np.zeros(n)
for l, _ in KR.LADOS:
    regiao = np.maximum(regiao, 1 - suave(PRM['raio_ombro'][0] * s, PRM['raio_ombro'][1] * s, np.linalg.norm(X - J[l + 'Arm'], axis=1)))
    regiao = np.maximum(regiao, 1 - suave(PRM['raio_quadril'][0] * s, PRM['raio_quadril'][1] * s, np.linalg.norm(X - J[l + 'UpLeg'], axis=1)))
dentro = np.nonzero(regiao > 0)[0]
cols = np.nonzero(Wb[dentro].max(0) > 1e-4)[0]
ea, eb, comp_a = pele.ea, pele.eb, pele.comp
Wb = Wb.astype(np.float64); Wb[:, cols] = pele.alisa(Wb[:, cols], PRM['voltas'], regiao)
# cotovelo e joelho: a mesma passagem, sem o ruído que a dobra de 140 graus transformava em rugas na ponta
dobra = np.zeros(n)
for l, _ in KR.LADOS:
    dobra = np.maximum(dobra, 1 - suave(0.045 * s, 0.075 * s, np.linalg.norm(X - J[l + 'ForeArm'], axis=1)))
    dobra = np.maximum(dobra, 1 - suave(0.065 * s, 0.100 * s, np.linalg.norm(X - J[l + 'Leg'], axis=1)))
cd = np.nonzero(Wb[dobra > 0].max(0) > 1e-4)[0]; Wb[:, cd] = pele.alisa(Wb[:, cd], 45, dobra)
Wb = Wb / Wb.sum(1, keepdims=True)
ib = {nm: i for i, nm in enumerate(nb)}

CORTES = {}; ALTO = {}
for l, sg in KR.LADOS:
    # ombro: do fundo da axila ao alto do ombro, um pouco para dentro da junta
    A_ = AXILA[l]
    xt = J[l + 'Arm'][0] - sg * 0.03 * s
    T_ = raio([xt, J[l + 'Arm'][1], J[l + 'Arm'][2] + 0.3], [0, 0, -1])
    v = np.array([T_[0] - A_[0], 0.0, T_[2] - A_[2]]); nrm = unit(np.array([v[2], 0.0, -v[0]]))
    nrm = nrm if nrm[0] * sg > 0 else -nrm
    CORTES[l + 'Arm'] = (nrm, A_, BRACO[l], PRM['ombro'], 'Spine2', l + 'ForeArm')
    ALTO[l + 'Arm'] = T_
    # quadril: do lado da virilha ao lado da bacia, acima do trocânter (a linha da virilha)
    entre = pele.fenda(1, J[l + 'UpLeg'][2] - 0.01, J[l + 'UpLeg'][2] - 0.25, -0.2, 0.2)
    C_ = np.array([sg * 0.02 * s, 0.0, entre[2]])
    zl = J[l + 'UpLeg'][2] + 0.085 * s
    L_ = raio([sg * 0.5, J[l + 'UpLeg'][1], zl], [-sg, 0, 0])
    v = np.array([L_[0] - C_[0], 0.0, L_[2] - C_[2]]); nrm = unit(np.array([v[2], 0.0, -v[0]]))
    nrm = nrm if nrm[2] < 0 else -nrm
    CORTES[l + 'UpLeg'] = (nrm, C_, PERNA[l], PRM['quadril'], 'Hips', l + 'Leg')
    ALTO[l + 'UpLeg'] = L_
    if l == 'Left':
        print('[k52] fundo da axila em x %.3f z %.3f, alto do ombro em x %.3f z %.3f; virilha em x %.3f z %.3f, lado da bacia em x %.3f z %.3f' % (A_[0], A_[2], T_[0], T_[2], C_[0], C_[2], L_[0], L_[2]))

def largura_no_alto(Xm, raiz, ponto):
    """No alto do ombro (o lado que fecha quando o braço sobe) a passagem é mais larga, para a pele encolher sem dobrar."""
    if not raiz.endswith('Arm'):
        return None
    return 1 + PRM['alto_ombro'] * suave(ponto[2] + 0.03 * s, J[raiz][2] + 0.03 * s, Xm[:, 2])


def campos_de(mg, alvos, cortes=None):
    """Campo de cada membro numa malha (a pele ou uma peça): {raiz: campo}. 'alvos' dá, por raiz, o ponto do membro de
    onde se parte para marcar o lado dele."""
    campos = {}
    for raiz, alvo in alvos.items():
        nrm, ponto, fam, (wt, wm), resto, filho = (cortes or CORTES)[raiz]
        sg = 1.0 if raiz.startswith('Left') else -1.0
        lado = mg.X[:, 0] * sg
        semente = int(np.argmin(np.linalg.norm(mg.X - alvo, axis=1) + np.where(((mg.X - ponto) @ nrm > 0) & (lado > 0), 0.0, 9.0)))
        a2, M = mg.campo(nrm, ponto, semente, wt * s, wm * s, largura_no_alto(mg.X, raiz, ponto), lado)
        campos[raiz] = a2
        if raiz.startswith('Left'):
            print('[k52]   passagem para %s: %d vértices do lado do membro, %d na faixa; maior variação %.1f por metro' % (raiz, int(M.sum()), int(((a2 > 0.02) & (a2 < 0.98)).sum()), mg.variacao(a2)))
    return campos


campos = campos_de(pele, {raiz: J[c[5]] for raiz, c in CORTES.items()})
Wb = reparte(Wb, [([ib[k] for k in CORTES[raiz][2] if k in ib], a2, ib[raiz], None) for raiz, a2 in campos.items()],
             np.where(X[:, 2] > J['Spine1'][2], ib['Spine2'], ib['Hips']))
Wb = Wb / Wb.sum(1, keepdims=True)
# o alisamento deixa caudas longas de peso pequeno; cortá-las por um limiar (e não pelo k-ésimo maior, que amplia
# qualquer diferença entre vizinhos) mantém o campo suave e poucos ossos por vértice
Wb = np.maximum(Wb - PRM['poda'], 0); Wb = Wb / Wb.sum(1, keepdims=True)
P = {nm: Wb[:, i].astype(np.float64) for i, nm in enumerate(nb)}
for nm in NUCLEO:
    P.setdefault(nm, np.zeros(n))

# cabeça rígida: acima de um plano inclinado que passa por baixo do queixo e pela nuca
y1, z1 = -0.045 * s, zq - 0.003 * s
dz = (X[:, 2] - z1) - (X[:, 1] - y1) * (0.048 / 0.11)
m_cab = suave(-0.028 * s, 0.006 * s, dz) * (np.abs(X[:, 0]) < 0.13)
for nm in P:
    P[nm] *= (1 - m_cab)
P['Head'] += m_cab

# dedos: cada vértice de um dedo só obedece aos ossos do próprio dedo
for lado, _ in KR.LADOS:
    for k, d in enumerate(KR.DEDOS):
        m = rot_dedo[lado] == k + 1
        for d2 in KR.DEDOS:
            if d2 != d:
                for i in (1, 2, 3):
                    P['%sHand%s%d' % (lado, d2, i)][m] = 0
tot = sum(P.values()); tot[tot < 1e-9] = 1
for nm in P:
    P[nm] /= tot

# mãos: o calor dos ossos só decide onde o antebraço vira mão; dali para a ponta valem os pesos da própria forma
DEDOS_MAO = {l: ['%sHand%s%d%s' % (l, d, i, x) for d in KR.DEDOS for i in (1, 2, 3) for x in ('', 'Half')] for l, _ in KR.LADOS}
for lado, sg in KR.LADOS:
    Qm = np.array(D['maos'][lado]['quadro']); mm = D['maos'][lado]['mm'] * s
    Lm = ((X - J[lado + 'Hand']) @ Qm) / mm
    fam = [lado + 'Hand'] + ['%sHand%s%d' % (lado, d, i) for d in KR.DEDOS for i in (1, 2, 3)]
    total = sum(P[k] for k in fam)
    m = np.nonzero(total > 1e-6)[0]
    # do nó dos dedos para a frente a mão é toda da mão
    na_mao = suave(8.0, 24.0, Lm[m, 1]) * (np.linalg.norm(Lm[m][:, [0, 2]], axis=1) < 95)
    novo = np.maximum(total[m], na_mao)
    for k in P:
        if k not in fam:
            P[k][m] *= (1 - novo) / np.maximum(1 - total[m], 1e-9) if k != 'x' else 1
    pm = kaya_mao.pesos(Lm[m])
    for k in fam:
        P[k][m] = 0
    for k, v in pm.items():
        nome = lado + 'Hand' if k == 'Hand' else lado + 'Hand' + k
        if nome not in P:
            P[nome] = np.zeros(n)
        P[nome][m] = novo * v


def meia(nome, A, B, forca, centro=None, perto=None, lado_de_fora=1.0):
    """A meia-junta fica com o peso da zona de transição sem mudar o quanto cada ponto gira em média: quem estava
    dividido 50/50 entre os dois ossos passa a obedecer só a ela (que gira a metade), e o volume não murcha."""
    a = sum(P[k] for k in A); b = sum(P[k] for k in B); soma = a + b
    u = np.where(soma > 1e-9, b / np.maximum(soma, 1e-9), 0.0)
    h = forca * 2 * np.minimum(u, 1 - u)
    if centro is not None:
        # Nas juntas de bola a meia-junta só serve do lado em que a pele dá a volta por fora (a capa do ombro, a nádega):
        # ali ela guarda o volume. Do lado que abre (a axila, a virilha) a pele tem de afundar para a junta, e a mistura
        # simples dos dois ossos já faz isso; com a meia-junta a axila viraria uma asa para fora.
        h = h * (1 - suave(perto[0], perto[1], np.linalg.norm(X - centro, axis=1))) * lado_de_fora
    fa = np.where(u < 1 - 1e-9, ((1 - u) - h / 2) / np.maximum(1 - u, 1e-9), 0.0)
    fb = np.where(u > 1e-9, (u - h / 2) / np.maximum(u, 1e-9), 0.0)
    for k in A:
        P[k] = P[k] * fa
    for k in B:
        P[k] = P[k] * fb
    P[nome] = h * soma
    return int((P[nome] > 0.05).sum())


FORCA = {'ShoulderHalf': PRM['meia_ombro'], 'ElbowHalf': 1.0, 'WristHalf': 0.85, 'HipHalf': PRM['meia_quadril'], 'KneeHalf': 1.0, 'AnkleHalf': 0.85}
TRONCO = ['Hips', 'Spine', 'Spine1', 'Spine2', 'Neck', 'Head', 'LeftShoulder', 'RightShoulder']
for lado, _ in KR.LADOS:
    mao = [lado + 'Hand'] + DEDOS_MAO[lado]
    pe = [lado + 'Foot', lado + 'ToeBase']
    grupos = {'ShoulderHalf': (TRONCO, [lado + 'Arm']), 'ElbowHalf': ([lado + 'Arm'], [lado + 'ForeArm']), 'WristHalf': ([lado + 'ForeArm'], mao),
              'HipHalf': (['Hips', 'Spine', 'Spine1'], [lado + 'UpLeg']), 'KneeHalf': ([lado + 'UpLeg'], [lado + 'Leg']), 'AnkleHalf': ([lado + 'Leg'], pe)}
    for nome, (A, B) in grupos.items():
        perto = {'ShoulderHalf': tuple(v * s for v in PRM['perto_ombro']), 'HipHalf': tuple(v * s for v in PRM['perto_quadril'])}.get(nome)
        fora = 1.0
        if nome == 'ShoulderHalf':
            fora = suave(-0.045 * s, -0.005 * s, X[:, 2] - J[lado + 'Arm'][2])
        if nome == 'HipHalf':
            fora = suave(-0.01 * s, 0.04 * s, X[:, 1] - J[lado + 'UpLeg'][1])
        q = meia(lado + nome, A, B, FORCA[nome], J[lado + nome] if perto else None, perto, fora)
        if lado == 'Left':
            print('[k52] meia-junta %-13s: %d vértices' % (nome, q))

# torção repartida ao longo do membro
for lado, _ in KR.LADOS:
    for osso, filho, modo, niveis in KR.torcoes(lado):
        w = P[osso].copy()
        eixo = J[filho] - J[osso]; L = np.linalg.norm(eixo)
        t = np.clip((((X - J[osso]) @ (eixo / L)) / L - 0.12) / 0.76, 0, 1)      # perto das juntas, um nível só
        if modo == 'proprio':
            # a carne do tronco que acompanha o braço (ou a coxa) não torce com ele
            rel = X - J[osso]; longe = np.linalg.norm(rel - np.outer(rel @ (eixo / L), eixo / L), axis=1)
            lim = (0.065 * s, 0.105 * s) if 'Arm' in osso else (0.115 * s, 0.165 * s)
            t = t * (1 - suave(lim[0], lim[1], longe))
        pontos = [(nm, fr) for nm, fr in niveis] + [(osso, 1.0 if modo == 'proprio' else 0.0)]
        pontos.sort(key=lambda e: e[1])
        ts = np.array([e[1] for e in pontos])
        for i, (nm, _) in enumerate(pontos):
            base = np.zeros(len(ts)); base[i] = 1
            P[nm] = w * np.interp(t, ts, base)

# dedos do pé: cada um com dois ossos, com os pesos da própria forma (kaya_pe.py)
for lado, _ in KR.LADOS:
    q = D['pes'][lado]; Qp = np.array(q['quadro']); mm = q['mm'] * s
    Lp = ((X - leva(np.array(q['origem']))) @ Qp) / mm
    m = np.nonzero((P[lado + 'Foot'] + P[lado + 'ToeBase'] > 1e-6) & (Lp[:, 1] > 96.0))[0]
    # a passagem do pé para a ponta: larga no coxim, já terminada onde os dedos nascem
    tudo = P[lado + 'Foot'][m] + P[lado + 'ToeBase'][m]
    frente = np.maximum(P[lado + 'ToeBase'][m] / np.maximum(tudo, 1e-9), suave(118.0, 146.0, Lp[m, 1] + 0.30 * np.maximum(Lp[m, 0] - 30.0, 0)))
    P[lado + 'Foot'][m] = tudo * (1 - frente)
    Tw = np.zeros(n); Tw[m] = tudo * frente
    fora = np.ones(n, bool); fora[m] = False
    Tw[fora] = P[lado + 'ToeBase'][fora]
    pp = kaya_pe.pesos(Lp[m]); soma_d = np.zeros(n)
    for k, v in pp.items():
        P[lado + 'Toe' + k] = np.zeros(n); P[lado + 'Toe' + k][m] = Tw[m] * v; soma_d[m] += v
    P[lado + 'ToeBase'] = Tw * (1 - np.clip(soma_d, 0, 1))

# rosto
P_CORPO_SEM_ROSTO = None
mz = zq + 0.0434 * s
wj = (1 - suave(mz - 0.012 * s, mz + 0.003 * s, X[:, 2])) * (1 - suave(y_atm - 0.038 * s, y_atm - 0.006 * s, X[:, 1])) * suave(-0.010 * s, 0.012 * s, dz)
wj *= (np.abs(X[:, 0] - x0) < 0.09)
P['Jaw'] = P['Head'] * wj; P['Head'] = P['Head'] * (1 - wj)
ROSTO_W = {'BrowInner': (0.026, 0.9), 'BrowOuter': (0.026, 0.9), 'MouthCorner': (0.020, 0.8)}
for lado, _ in KR.LADOS:
    for nome, (r, forca) in ROSTO_W.items():
        dist = np.linalg.norm(X - J[lado + nome], axis=1)
        f = forca * (1 - suave(0.25 * r * s, r * s, dist)) * (m_cab > 0.99)
        ja = sum(P[l + k] for l, _ in KR.LADOS for k in ROSTO_W if (l + k) in P)
        f = np.minimum(f, 1 - np.clip(ja, 0, 1)) if isinstance(ja, np.ndarray) else f
        tot = P['Head'] + P['Jaw']
        P[lado + nome] = tot * f
        P['Head'] = P['Head'] * (1 - f); P['Jaw'] = P['Jaw'] * (1 - f)


def fecha(Pd, quantos=4, poda=0.0):
    """No máximo 'quantos' ossos por vértice. Primeiro some o que está abaixo do limiar; do que restar além do limite
    tira-se de todos o peso do primeiro que sobra, para não haver degrau entre vizinhos."""
    nomes = [k for k, v in Pd.items() if isinstance(v, np.ndarray) and v.max() > 1e-4]
    Wm = np.stack([Pd[k] for k in nomes], 1)
    Wm = Wm / np.maximum(Wm.sum(1, keepdims=True), 1e-12)
    if poda > 0:
        Wm = np.maximum(Wm - poda, 0); Wm = Wm / np.maximum(Wm.sum(1, keepdims=True), 1e-12)
    resto = 0.0
    if Wm.shape[1] > quantos:
        quinto = np.partition(Wm, -(quantos + 1), axis=1)[:, -(quantos + 1)][:, None]
        resto = quinto[:, 0]
        Wm = np.maximum(Wm - quinto, 0)
    Wm = Wm / np.maximum(Wm.sum(1, keepdims=True), 1e-12)
    return Wm.astype(np.float32), nomes, resto


_Wt = np.stack([v for v in P.values()], 1); _Wt = _Wt / _Wt.sum(1, keepdims=True)
print('[k52] antes de limitar a 4: influências por vértice', np.bincount((_Wt > 0.02).sum(1)).tolist(), '; quinto maior peso: máximo %.3f, média %.4f' % (float(np.partition(_Wt, -5, axis=1)[:, -5].max()), float(np.partition(_Wt, -5, axis=1)[:, -5].mean())))
Wc, nc, resto = fecha(P, poda=0.025)
print('[k52] quinto osso depois da poda: máximo %.3f; vértices com mais de 0.03: %d' % (float(np.max(resto)), int((resto > 0.03).sum())))
print('[k52] pele: %d ossos com peso; vértices com 4 influências: %d; com 1: %d' % (len(nc), int(((Wc > 0).sum(1) == 4).sum()), int(((Wc > 0).sum(1) == 1).sum())))

# ---------------- armadura final ----------------
Jt = {k: J[k] for k in NUCLEO + EXTRAS}
compr = {}
for k in NUCLEO + EXTRAS:
    filhos = [c for c in NUCLEO if PAI[c] == k]
    if k in ENCAIXES:
        compr[k] = 0.03
    elif k in aponta:
        compr[k] = float(np.linalg.norm(J[aponta[k]] - J[k]))
    elif len(filhos) >= 1:
        compr[k] = float(np.linalg.norm(J[filhos[0]] - J[k]))
    else:
        compr[k] = 0.02
    compr[k] = max(compr[k], 0.008)
arm = monta_armadura('Kaya', Jt, TODOS_PAI, matrizes=TODOS_M, comprimento=compr)
for b in arm.data.bones:
    b.use_deform = b.name in nc
# confere os quadros gravados
erro = 0.0
for k in NUCLEO:
    mb = np.array(arm.data.bones[k].matrix_local.to_3x3())
    erro = max(erro, float(np.abs(mb - RB[k]).max()))
    erro = max(erro, float(np.linalg.norm(np.array(arm.data.bones[k].head_local) - J[k])))
print('[k52] armadura: maior desvio dos quadros e das juntas gravados %.2e' % erro)

poe_pesos(corpo, Wc, nc)
prende(corpo, arm)

# ---------------- roupas ----------------
ic = {nm: i for i, nm in enumerate(nc)}


def familia(l, qual):
    if qual == 'Arm':
        nomes = [l + 'Arm', l + 'ElbowHalf', l + 'ForeArm', l + 'WristHalf', l + 'Hand'] + [l + 'ArmTwist%d' % i for i in range(3)] + [l + 'ForeArmTwist%d' % i for i in (1, 2, 3)]
        nomes += DEDOS_MAO[l]
        return nomes, l + 'ArmTwist0', l + 'ShoulderHalf'
    nomes = [l + 'UpLeg', l + 'KneeHalf', l + 'Leg', l + 'AnkleHalf', l + 'Foot', l + 'ToeBase'] + [l + 'UpLegTwist%d' % i for i in range(3)] + [l + 'LegTwist%d' % i for i in (1, 2)]
    nomes += ['%sToe%s%d' % (l, d, i) for d in KR.ARTELHOS for i in (1, 2)]
    return nomes, l + 'UpLegTwist0', l + 'HipHalf'


def cortes_da_manga(mg):
    """A manga é folgada: a axila dela fica bem abaixo da axila do corpo. Embaixo, a passagem parte de lá e fica quase
    toda do lado do tronco: o tubo da manga inteiro acompanha o braço e é a lateral da camisa que sobe com ele, como num
    tecido. No alto do ombro vale a passagem da pele."""
    novos = dict(CORTES)
    for l, sg in KR.LADOS:
        nrm, A_, fam, larg, resto, filho = CORTES[l + 'Arm']; T_ = ALTO[l + 'Arm']; Y = mg.X[mg.F] * np.array([sg, 1, 1]); f = None
        for z in np.arange(A_[2] - 0.004, A_[2] - 0.15, -0.002):    # a primeira altura em que o corte do tronco se solta do da manga
            fs = np.nonzero((Y[:, :, 2].min(1) < z) & (Y[:, :, 2].max(1) > z) & (Y[:, :, 0].min(1) > 0.0))[0]; comp = componentes(mg.F[fs], mg.n)[0]; xf = Y[fs, :, 0]
            tronco = np.isin(comp, np.unique(comp[xf.mean(1) < 0.06])); fora = ~tronco
            if fora.sum() > 12 and xf[tronco].max() < J[l + 'Arm'][0] * sg + 0.03 * s:
                f = np.array([sg * 0.5 * (xf[tronco].max() + xf[fora].min()), 0.0, z + 0.002]); break
        assert f is not None, 'axila da camisa não achada'
        v = np.array([T_[0] - f[0], 0.0, T_[2] - f[2]]); nrm = unit(np.array([v[2], 0.0, -v[0]])); nrm = nrm if nrm[0] * sg > 0 else -nrm
        alto = suave(f[2] + 0.02 * s, J[l + 'Arm'][2] - 0.01 * s, mg.X[:, 2]); (ta, ma), (tb, mb) = larg, PRM['manga']
        novos[l + 'Arm'] = (nrm, f, fam, (tb + (ta - tb) * alto, mb + (ma - mb) * alto), resto, filho)
        print('[k52]   manga %s: axila da camisa em x %.3f z %.3f (a do corpo em x %.3f z %.3f)' % (l, f[0], f[2], A_[0], A_[2]))
    return novos


COBRE = {'Camisa': ('Arm',), 'Calca': ('UpLeg',), 'Alpercatas': (), kaya_correia.NOME: ()}
O[kaya_correia.NOME] if kaya_correia.NOME in O else kaya_correia.faz_correia(O['Camisa'], J, s)
PECAS = [p for p in PECAS if p != kaya_correia.NOME] + [kaya_correia.NOME]
for nome in PECAS:
    o = O[nome]
    Xg, Fg, _ = le(o)
    if nome == 'Cabelo':
        mechas = kaya_cabelo.pesos(Xg, zq, x0, Y_CAB); mechas['Head'] = 1 - sum(mechas.values()); assert mechas['Head'].min() > -1e-6
        Wg, ng, _ = fecha(mechas, poda=0.004); poe_pesos(o, Wg, ng); prende(o, arm); print('[k52] Cabelo: %d ossos com peso' % len(ng)); continue
    else:
        Wt = Wc.copy()
        if nome == 'Alpercatas':
            # a sola não dobra dedo a dedo
            for lado, _ in KR.LADOS:
                for d in KR.ARTELHOS:
                    for i in (1, 2):
                        k = ic.get('%sToe%s%d' % (lado, d, i))
                        if k is not None:
                            Wt[:, ic[lado + 'ToeBase']] += Wt[:, k]; Wt[:, k] = 0
        if nome == kaya_correia.NOME:
            # couro esticado sobre a camisa: acompanha o tecido que está embaixo
            Wt, nt = matriz_pesos(O['Camisa']); Xt, Ft, _ = le(O['Camisa'])
            Wt = np.stack([Wt[:, nt.index(k)] if k in nt else np.zeros(len(Xt)) for k in nc], 1).astype(np.float32)
            Wg, dist = transfere(Xg, Xt, Ft, Wt); Wg = kaya_correia.pesos_de_couro(Xg, Wg)
        else:
            Wg, dist = transfere(Xg, X, F, Wt)
        mg = Malha(Xg, Fg)
        U = mg.alisa(mg.junta(Wg), 6)
        U = U / U.sum(1, keepdims=True)
        alvos = {}
        for l, sg in KR.LADOS:
            if 'Arm' in COBRE[nome]:
                alvos[l + 'Arm'] = J[l + 'Arm'] + (J[l + 'ForeArm'] - J[l + 'Arm']) * 0.45
            if 'UpLeg' in COBRE[nome]:
                alvos[l + 'UpLeg'] = J[l + 'Leg']
        if alvos:
            print('[k52] %s:' % nome)
            fams = []
            for raiz, a2 in campos_de(mg, alvos, cortes_da_manga(mg) if nome == 'Camisa' else None).items():
                nomes_f, raiz_f, meia_f = familia(raiz[:-3] if raiz.endswith('Arm') else raiz[:-5], 'Arm' if raiz.endswith('Arm') else 'UpLeg')
                fams.append(([ic[k] for k in nomes_f if k in ic], a2, ic[raiz_f if raiz_f in ic else raiz], ic.get(meia_f)))
            U = reparte(U, fams, ic['Spine2'] if 'Arm' in COBRE[nome] else ic['Hips'])
        if nome == 'Camisa':
            vies = np.zeros(len(Xg), np.float32); o.data.attributes[kaya_gola.NOME].data.foreach_get('value', vies); vies = vies > 0.5
        if nome == 'Calca':
            # o cós é um elástico: fica com a bacia, e não abre atrás quando as coxas sobem
            cos_ = suave(Xg[:, 2].max() - 0.085, Xg[:, 2].max() - 0.040, mg.X[:, 2])[:, None]; U = U * (1 - cos_); U[:, ic['Hips']] += cos_[:, 0]
        Wg = mg.espalha(U)
        if nome == 'Camisa':                   # o viés é costurado: leva os pesos do pano debaixo dele
            Wg[vies] = transfere(Xg[vies], Xg, Fg[~vies[Fg].any(1)], Wg)[0]
    Wg, ng, _ = fecha({nm: Wg[:, i].astype(np.float64) for i, nm in enumerate(nc)}, poda=0.02)
    poe_pesos(o, Wg, ng)
    prende(o, arm)
    print('[k52] %s: %d ossos com peso' % (nome, len(ng)))

SUF = os.environ.get('K52S', '')
np.savez_compressed(os.path.join(OUT, 'k52%s_rotulos.npz' % SUF), dedo_L=rot_dedo['Left'], dedo_R=rot_dedo['Right'], art_L=rot_art['Left'], art_R=rot_art['Right'], cabeca=m_cab)
rig = {'altura': float(co(O['Cabelo'])[:, 2].max()), 'escala': float(s), 'z_queixo': float(zq), 'x_rosto': float(x0),
       'juntas': {k: [float(c) for c in v] for k, v in Jt.items()}, 'pais': TODOS_PAI, 'nucleo': NUCLEO, 'extras': EXTRAS,
       'sem_peso': sorted(SEM_PESO), 'com_peso': nc, 'repouso': repouso, 'encaixes': ENCAIXES,
       'quadros': {k: np.asarray(TODOS_M[k]).tolist() for k in NUCLEO + EXTRAS},
       'torcoes': [[o_, f_, m_, [[a_, float(b_)] for a_, b_ in nv]] for l, _ in KR.LADOS for o_, f_, m_, nv in KR.torcoes(l)],
       'meias': [list(e) for l, _ in KR.LADOS for e in KR.meias(l)],
       'pontas_artelhos': {k: [float(c) for c in v] for k, v in PONTA_ART.items()},
       'maos': {l: {'quadro': D['maos'][l]['quadro'], 'mm': D['maos'][l]['mm'] * float(s)} for l, _ in KR.LADOS},
       'orelhas': {l: {k: [float(c) for c in np.atleast_1d(v)] for k, v in o_.items()} for l, o_ in orelha.items()}, 'info': info}
json.dump(rig, open(os.path.join(OUT, 'k52%s_rig.json' % SUF), 'w'), indent=1)
salva('k52%s.blend' % SUF)
print('[k52] pronto')
