"""Animações do Troll da Lapa, escritas à mão como quadros-chave (pés, quadril, pegada do porrete, mão livre, rosto) e
resolvidas por IK. Cada canal corre com um pequeno atraso próprio: o quadril puxa, o tronco segue, o braço chega e o
porrete arrasta por último; é isso que dá o peso. Ele é grande e lento: antecipação longa, golpe rápido, volta pesada.
Por cima das chaves, o que balança sozinho (orelhas, barriga, abas da tanga) responde como mola ao que o corpo faz.
O porrete nunca entra no chão: a pose pedida abaixo dele é erguida até encostar (é assim que ele pousa, bate e arrasta).
Eixos do modelo: x = esquerda dele, -y = frente, z = cima. Nos quadros, os pontos são (x, f, z), com f para a frente.
Uso: blender -b Builds/troll/troll.blend --python Tools/Troll/tro_anima.py [-- clipe... --sem-fbx --mede]
     com nomes de clipes, faz só esses e não salva o .blend (para rodar em paralelo); '--mede' confere, quadro a quadro,
     o que entra no chão, no corpo ou no porrete (malhas de longe, pele calculada aqui mesmo)."""
import json, math, os, sys
import numpy as np
import bpy, bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

AQUI = os.path.dirname(os.path.abspath(__file__)); FPS = 30
OUT = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'troll'))
JOGO = os.environ.get('TRO_JOGO') or os.path.abspath(os.path.join(AQUI, '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned'))
DEDOS = ('indicador', 'medio', 'anelar', 'minimo'); I3 = np.eye(3); ABERTA, RECOLHE = .02, .15; YAW0 = 11.          # os pés dele já nascem abertos 11 graus


def V(*a): return np.array(a, float)
def F(p): return V(p[0], -p[1], p[2])
def unit(v): v = np.asarray(v, float); return v / max(1e-12, np.linalg.norm(v))
def rot(ax, g):
    a = unit(ax); t = math.radians(g); c, s = math.cos(t), math.sin(t); x, y, z = a
    K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]]); return np.eye(3) * c + s * K + (1 - c) * np.outer(a, a)
def E(x=0, y=0, z=0):
    """x>0 inclina para a frente; y>0 tomba para a esquerda dele; z>0 vira para a esquerda dele."""
    return rot(V(0, 0, 1), z) @ rot(V(0, 1, 0), y) @ rot(V(1, 0, 0), x)
def base(d, n):
    d = unit(d); n = unit(n); n = n - d * (n @ d)
    if np.linalg.norm(n) < .03: n = np.cross(d, V(.31, .2, .93)); MED['instavel' + TAG[0]] = MED.get('instavel' + TAG[0], 0) + 1
    n = unit(n); return np.stack([d, n, np.cross(d, n)], 1)
def suave(a, b, x): t = min(1., max(0., (x - a) / (b - a))); return t * t * (3 - 2 * t)
def onda(t, per, f=0.): return math.sin(2 * math.pi * (t / per + f))
def quat(R): return Matrix(R.tolist()).to_quaternion()
def mescla(A, Bm, k): return np.array(quat(A).slerp(quat(Bm), min(1., max(0., k))).to_matrix())
def ajusta(P0, P1, w):
    """O movimento rígido que melhor leva os pontos P0 aos P1 (com pesos w): o giro e o centro de cada nuvem."""
    w = w / w.sum(); c0 = w @ P0; c1 = w @ P1; U, _, Vt = np.linalg.svd(((P0 - c0) * w[:, None]).T @ (P1 - c1)); return Vt.T @ np.diag([1., 1., np.sign(np.linalg.det(Vt.T @ U.T))]) @ U.T, c0, c1
def dirv(az, el=0.):
    """Direção: az = 0 à frente, positivo à esquerda dele; el = graus acima do horizonte."""
    a, e = math.radians(az), math.radians(el); return (math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e))
def pulso(t, t0, dur): u = (t - t0) / dur; return math.sin(math.pi * u) ** 2 if 0 < u < 1 else 0.
def pisca(t, quando, T=None, dur=.20):
    """Fator da abertura dos olhos: fecha depressa e abre mais devagar em cada instante de 'quando'."""
    k = 0.
    for q in quando:
        u = ((t - q) % T if T else t - q) / dur
        if 0 <= u <= 1: k = max(k, suave(0, .38, u) if u < .38 else 1 - suave(.38, 1, u))
    return 1 - k
def curva(t, x, y, laco=0):
    """Chaves (x, y) com tangentes monotônicas: não passa do ponto entre duas chaves."""
    if laco: x = np.concatenate([[x[-2] - laco], x, [x[1] + laco]]); y = np.concatenate([[y[-2]], y, [y[1]]])
    if t <= x[0]: return float(y[0])
    if t >= x[-1]: return float(y[-1])
    i = int(np.searchsorted(x, t, side='right') - 1); h = np.diff(x); d = np.diff(y) / h; m = np.zeros(len(x))
    for j in range(1, len(x) - 1):
        if d[j - 1] * d[j] > 0: m[j] = 2 * d[j - 1] * d[j] / (d[j - 1] + d[j])
    s = (t - x[i]) / h[i]
    return float((2 * s ** 3 - 3 * s * s + 1) * y[i] + (s ** 3 - 2 * s * s + s) * h[i] * m[i] + (-2 * s ** 3 + 3 * s * s) * y[i + 1] + (s ** 3 - s * s) * h[i] * m[i + 1])


B = {}; EIXO = {}; MED = {}; REST = {}; OSSOS = []; IX = {}; DADOS = {}; TAG = ['']; ULT = {}


class Pose:
    def __init__(s): s.r = {}; s.t = {}; s.esc = {}; s.v = None
    def fk(s):
        R = {}; X = {}
        for n, (h, _, p) in B.items():
            L = s.r.get(n, I3)
            if p is None: R[n] = L; X[n] = h.copy()
            else: R[n] = R[p] @ L; X[n] = X[p] + R[p] @ (h - B[p][0] + s.t.get(n, 0))
        return R, X
    def ik(s, a, b, c, alvo, polo):
        R, X = s.fk(); p = B[a][2]; r1 = B[b][0] - B[a][0]; r2 = B[c][0] - B[b][0]; l1, l2 = np.linalg.norm(r1), np.linalg.norm(r2)
        d = alvo - X[a]; q = np.linalg.norm(d) / (l1 + l2); k = 'alcance' + a[-2:] if a[:3] == 'bra' else 'perna' + a[-2:]; MED[k] = max(MED.get(k, 0), q); ULT[k] = q
        D = min(max(np.linalg.norm(d), abs(l1 - l2) * 1.05 + .02), (l1 + l2) * .9985); d = unit(d); pl = unit(polo - d * (polo @ d)); ca = (l1 * l1 + D * D - l2 * l2) / (2 * l1 * D)
        j = X[a] + d * l1 * ca + pl * l1 * math.sqrt(max(0, 1 - ca * ca)); f = X[a] + d * D; wn = np.cross(pl, d); rn = DOBRA.get(a, np.cross(r1, r2)); TAG[0] = '_ik'
        Ra = base(j - X[a], wn) @ base(r1, rn).T; Rb = base(f - j, wn) @ base(r2, rn).T; s.r[a] = R[p].T @ Ra; s.r[b] = Ra.T @ Rb; return Rb


# Em repouso os braços estão quase retos e a pequena dobra que têm é para baixo: quem diz para onde o cotovelo dobra é a anatomia
# (com a palma para baixo, o antebraço fecha para a frente), não essa dobra. Sem isto o braço inteiro gira 74 graus no próprio eixo.
DOBRA = dict(braco_E=V(0, 0, -1), braco_D=V(0, 0, 1))


def torce(R, eixo):
    """Separa a rotação em balanço e torção em torno do eixo: devolve o ângulo da torção em graus."""
    q = quat(R); v = V(q.x, q.y, q.z) @ eixo; g = math.degrees(2 * math.atan2(v, q.w)); return (g + 180) % 360 - 180
def dobra(R, eixo): return math.degrees(quat(rot(eixo, -torce(R, eixo)) @ R).angle)
def palp(a):
    """Escala do osso da pálpebra aberta a 'a' (1 aberta, 0 fechada). O osso aponta para onde ela fecha: achata-se contra a beira de cima (Y) e,
    quase aberta, encolhe também ao longo dessa beira (X), para sumir dentro da sobrancelha (tro_olhos.py)."""
    k = 1 - (1 - ABERTA) * min(1., max(0., float(a))); return (min(1., k / RECOLHE), k, 1.)


def esc_local(osso, s):
    """Escala dada nos eixos do modelo (x, y, z) -> nos eixos do osso, que é como o Blender e o jogo a guardam."""
    r = REST[osso]; return tuple(float(s[int(np.argmax(np.abs(r[:, i])))]) for i in range(3))
def ESC(osso, esc):
    if osso not in esc: return I3
    r = REST[osso]; return r @ np.diag(esc[osso]) @ r.T


# A pegada do porrete: quanto gira cada junta da mão direita (vetor de giro em graus, nos eixos do modelo) para cada falange encostar no cabo sem entrar nele e o
# polegar fechar por cima, do outro lado. Calculada na malha por tro_pega.py; refazer se mudarem a mão, o cabo ou o lugar da pegada no rig.
PEGADA = dict(
    indicador=((1.5, 11.7, -2.3), (-8.5, -64.3, 11.2), (-6.4, -48, 8.3)),
    medio=((-6.3, -43.7, 1.9), (-3.9, -29.7, 5.2), (-4.1, -30.8, 5.3)),
    anelar=((-5.6, -43, 8.7), (-0.8, -6.3, 1.1), (-1, -7.4, 1.3)),
    minimo=((0.8, 7.1, -2.3), (-4.8, -35.8, 6.2), (-2.6, -19.6, 3.4)),
    polegar=((13.3, 11.4, -21.8), (-1.8, -3.8, -12.4), (0.5, 3.8, -0.7)))


def fecha(p, L, k, aperto=(48, 62, 44), pol=(22, 26, 34), pega=0.):
    """Fecha a mão: k = 0 aberta, 1 fechada. 'pega' = 1 fecha a direita em volta do cabo (PEGADA); 0, no ar."""
    e = EIXO[L]; ax = np.cross(e['frente'], e['palma'])
    for j, d in enumerate(DEDOS):
        for f, g in enumerate(aperto): p.r[f'{d}{f + 1}{L}'] = rot(ax, g * k * (1 + .05 * j))
    t = B[f'polegar2{L}'][0] - B[f'polegar1{L}'][0]; para = unit(e['palma'] * .75 + e['frente'] * .15 - e['ao_longo'] * .55); at = np.cross(unit(t), para)
    for f, g in enumerate(pol): p.r[f'polegar{f + 1}{L}'] = rot(at, g * k)
    if pega > 0:
        for d, juntas in PEGADA.items():
            for f, g in enumerate(juntas): g = np.array(g) * k; m = float(np.linalg.norm(g)); n = f'{d}{f + 1}{L}'; p.r[n] = mescla(p.r[n], rot(g / m, m) if m > 1e-6 else I3, pega)


def pescoco(Rt, fx=0.):
    """Reparte o giro da cabeça (em relação ao tórax) entre pescoço e cabeça, até onde o pescoço dá. Ele é curto: pouco para a frente
    (o queixo bate no peito), mais para trás e para os lados."""
    q = quat(Rt)
    if q.angle > 1e-6:
        rv = np.array(q.axis) * math.degrees(q.angle); k = min([1.] + [lim / abs(c) for c, lim in zip(rv, (32. if rv[0] > 0 else 44. + 36. * fx, 24. + 14. * fx, 55. + 15. * fx)) if abs(c) > lim])     # 'fx': pescoço frouxo (o do morto), que vai além do que um vivo deixa
        if k < 1: Rt = mescla(I3, Rt, k)
    a = mescla(I3, Rt, .4); return a, a.T @ Rt
def queda(L, k, aperto=(50, 62, 44)):
    """Quanto as pontas dos dedos passam do centro da pegada, para o lado da palma, com a mão fechada em k: é a distância a que a mão
    tem de ficar de uma superfície para os dedos pousarem nela em vez de entrar."""
    e = EIXO[L]; ax = np.cross(e['frente'], e['palma']); pm = unit(e['palma']); pior = -1.
    for j, d in enumerate(DEDOS):
        R = I3; x = B[f'{d}1{L}'][0].copy()
        for f, g in enumerate(aperto): b = B[f'{d}{f + 1}{L}']; R = R @ rot(ax, g * k * (1 + .05 * j)); x = x + R @ (b[1] - b[0])
        pior = max(pior, float((x - e['centro']) @ pm))
    return pior
def R_esp(d, mao):
    """Mão direita com o porrete apontado para d; 'mao' diz para onde a mão (do punho aos nós) deve apontar, o mais que der."""
    e = EIXO['_D']; TAG[0] = '_porrete'; return base(F(d), F(mao)) @ base(e['ao_longo'], e['frente']).T
def R_mao(L, d, n):
    """Mão livre: aponta para d (eixos do modelo) com a palma virada para n."""
    e = EIXO[L]; TAG[0] = '_mao' + L; return base(d, n) @ base(e['frente'], e['palma']).T
def horiz(a, el=0., cai=0.):
    """Porrete no plano horizontal, golpe de direita: a = 0 à frente, negativo à direita dele; a mão aponta 90 graus à esquerda dele ('cai' a inclina para baixo)."""
    r = math.radians(a); return (dirv(a, el), (math.cos(r), -math.sin(r), -cai))
def vert(g, lado=0.):
    """Porrete no plano vertical: g = 0 para cima, 90 à frente, 180 para baixo, negativo atrás das costas; lado > 0 tomba o plano para a direita dele."""
    g, l = math.radians(g), math.radians(-lado); return ((math.sin(l) * math.cos(g), math.sin(g), math.cos(g) * math.cos(l)), (-math.sin(l) * math.sin(g), math.cos(g), -math.sin(g) * math.cos(l)))


SOLTA, ROLO, FOLGA = 15., float(os.environ.get('TRO_ROLO', 35.)), float(os.environ.get('TRO_FOLGA', 8.))
def folga(Rh, u):
    """A mão cede em volta do cabo, como cede uma mão de verdade: passado o que um punho dobra à vontade (SOLTA), ela rola em torno do cabo
    (até ROLO graus) e deixa o cabo deitar dentro do punho (até FOLGA graus). O porrete não sai de onde a pose o pôs: quem gira é a mão."""
    e = EIXO['_D']; b = Rh @ e['braco']; w = np.cross(b, u); n = float(np.linalg.norm(w)); ang = math.degrees(math.atan2(n, float(b @ u)))
    if ang <= SOLTA or n < 1e-6: return Rh
    w = w / n * (ang - SOLTA); a = unit(Rh @ e['ao_longo']); pm = unit(Rh @ e['palma']); c = a * float(np.clip(w @ a, -ROLO, ROLO)) + pm * float(np.clip(w @ pm, -FOLGA, FOLGA)); g = float(np.linalg.norm(c))
    return rot(c, g) @ Rh if g > 1e-6 else Rh


def apoia(Rm, g):
    """O porrete não entra no chão: gira a ponta para cima, em volta da pegada, até o ponto mais baixo encostar."""
    C = DADOS['casco']; z = lambda R, h=0.: float((C @ R.T)[:, 2].min() + g[2] + h)
    if z(Rm) >= 0: return Rm, g
    d = Rm @ EIXO['_D']['ao_longo']; h = V(d[0], d[1], 0); h = unit(h) if np.linalg.norm(h) > .02 else V(0, -1, 0); ax = np.cross(h, V(0, 0, 1)); a0 = None
    for a in range(2, 122, 2):
        if z(rot(ax, a) @ Rm) >= 0: a0 = a; break
    if a0 is None:                                                     # a pegada está baixa demais: sobe o porrete inteiro
        a = max(range(0, 122, 4), key=lambda a: z(rot(ax, a) @ Rm)); R = rot(ax, a) @ Rm; return R, g + V(0, 0, -z(R))
    lo, hi = a0 - 2., float(a0)
    for _ in range(14):
        m = (lo + hi) / 2
        if z(rot(ax, m) @ Rm) >= 0: hi = m
        else: lo = m
    return rot(ax, hi) @ Rm, g


ATRASO = dict(hq=-.06, q=-.05, na=-.05, nq=-.05, nz=-.05, ne=-.05, c=-.02, pE=-.04, pD=-.04, e=0., eo=.03, s=.02, sd=.03, sn=.03, o=.04, orl=.05, bg=.03, dE=.03, tF=.05, tT=.05)
CHAO = (dirv(-8, -60), (0, -.6, -1))                                   # pedido abaixo do chão: pousa onde encostar
GUARDA = dict(kb=0., hq=(0, 0, .12), q=(8, 0, -4), c=(20, 0, 3), o=(4, 0, 0), m=1., pE=(.30, -.08, 0, 0, 16, 0), pD=(.33, -.22, 0, 0, 24, 0), kn=(0, 0),
              e=(-.58, -.22, 1.15), eo=CHAO, ep=(-.7, -1, 0), dD=1., s=(.60, -.04, 1.06), sd=(0, 0, 0), sn=(-.45, -.9, 0), sp=(.7, -1, 0), dE=.4, sg=0., so=0.,
              ak=0., ar=.72, ap=0., sb=(0, 0), pa=(1, 1), orl=(0, 0, 0, 0), bg=1., om=(0, 0), of=(0, 0), tm=0., tF=0., tT=0., tf2=0., tt2=0., tr=0., na=0., nq=(0, 0, 0), nz=(0, 0, 0), ne=(1, 1, 1), gz=0., sol=0., h=(-.6, 0, 1.1), hd=(0, 0, -1), hn=(1, 0, 0), fx=0.)
ANCORA = {}; PISO = .045                                               # altura mínima dos ossos das abas da tanga sobre o chão
SENTA_T = .012; ABRE_T = 5.; DEITA_T = .045; ACHATA_T = .6             # sentado (canal 'tr'), a aba de trás pende da barra do cinto: quanto fica para fora dela (m), quantos graus se afasta do prumo,
#                                                                        altura mínima dos ossos dela sobre o chão (m) e quanto o arco dela se achata ao deitar-se nele
RAIZ_F = .925; RAIZ_T = .955                                           # as abas da tanga: altura (no modelo parado) do meio da faixa que prende cada uma à bainha do saiote, onde ela dobra
PENDE_F = 30.; ROLA_F = .5; DOBRA_F = .435; ABRE_F = (.09, .13)        # a da frente: graus que pende mais a prumo do que a bainha, parte da inclinação lateral da bainha que acompanha, parte do pendor que a ponta desfaz e desajuste da faixa (m) a partir do qual volta ao eixo dos quadris


def encosta(z, sinais, juntos=False, passo=3., voltas=40, piso=PISO):
    """O menor giro (graus) que põe z(giro) no piso ou acima: primeiro tudo no sentido sinais[0] e só depois no outro, ou ('juntos') o menor dos dois. 0 se nenhum der."""
    ordem = [g * passo * k for k in range(1, voltas + 1) for g in sinais] if juntos else [g * passo * k for g in sinais for k in range(1, voltas + 1)]
    for a in ordem:
        if z(a) < piso: continue
        lo = a - math.copysign(passo, a)                                 # entre o passo de antes (abaixo do piso) e este: afina, para o giro não andar aos degraus de um quadro para o outro
        for _ in range(7): m = (lo + a) / 2; lo, a = (lo, m) if z(m) >= piso else (m, a)
        return a
    return 0.


class so(dict):
    """Chave leve: só os canais que ela diz ganham um ponto aqui; os outros passam por ela sem parar.
    Numa chave comum, o que ela não diz fica parado desde a anterior: serve para segurar uma pose, e dá tranco se a intenção era só mexer uma mão ou um pé no caminho."""


def monta(chaves, T, t, laco=False, extra=None):
    """Interpola os quadros-chave; cada quadro herda do anterior o que não diz (e o segura até ali, a não ser que a chave seja 'so')."""
    cheias = []; at = dict(GUARDA)
    for tk, d in chaves: at = {**at, **d}; cheias.append((tk, at, set(d) if isinstance(d, so) else None))
    if laco: cheias.append((T, cheias[0][1], None))
    v = {}
    for c in GUARDA:
        ks = [(tk, k[c]) for tk, k, leve in cheias if leve is None or c in leve]; x = np.array([tk for tk, _ in ks], float)
        u = t - ATRASO.get(c, 0.); u = u % T if laco else min(max(u, 0), T)
        if t >= T and not laco: u = T
        if c == 'eo':
            if len(ks) == 1: v[c] = R_esp(*ks[0][1]); continue
            w = curva(u, x, np.arange(len(x), dtype=float), 0); i = min(int(w), len(x) - 2); v[c] = mescla(R_esp(*ks[i][1]), R_esp(*ks[i + 1][1]), w - i)
        else:
            a = [np.atleast_1d(np.array(k, float)) for _, k in ks]
            q = np.array([curva(u, x, np.array([z[j] for z in a]), T if laco and len(x) > 2 else 0) for j in range(len(a[0]))]); v[c] = q if len(q) > 1 else float(q[0])
    if extra: extra(v, t)
    return resolve(v, t)


def solto(d=None):
    """Canais prontos para resolve, a partir da guarda e do que 'd' muda (para os clipes que não usam chaves)."""
    v = {c: (np.array(x, float) if isinstance(x, tuple) and c != 'eo' else x) for c, x in {**GUARDA, **(d or {})}.items()}; v['eo'] = R_esp(*v['eo']); return v


def resolve(v, t):
    p = Pose(); p.v = v; p.t['quadril'] = F(v['hq']) * V(1, 1, -1); p.r['quadril'] = E(*v['q']); c = v['c']
    for n, k in (('coluna1', .30), ('coluna2', .34), ('torax', .36)): p.r[n] = E(c[0] * k, c[1] * k, c[2] * k)
    bg = v['bg']; p.esc['barriga'] = esc_local('barriga', (1 + (bg - 1) * .6, bg, 1 + (bg - 1) * .35))
    # porrete: pousa no chão se a pose pedir mais baixo; a mão direita vai com ele, a não ser que o tenha soltado
    R, X = p.fk(); e = EIXO['_D']; Rm = v['eo']; g = F(v['e']); ak = float(v['ak'])
    if ak > 0:                                                         # golpe: o braço estendido a partir do ombro, na direção da mão; 'ap' solta o punho para o lado do porrete
        ap = math.radians(float(v['ap'])); d = unit((Rm @ e['braco']) * math.cos(ap) + (Rm @ e['ao_longo']) * math.sin(ap))
        g = g + (X['braco_D'] + d * float(v['ar']) + Rm @ (e['centro'] - e['punho']) - g) * ak
    Rm, g = apoia(Rm, g); sol = float(v['sol']); Rh, ph = Rm, g
    if sol > 0:                                                        # largou o porrete: a mão vai para onde 'h' manda e segue o antebraço, como a esquerda
        ah = F(v['h']); nh = F(v['hn']); dh = F(v['hd']); kh = min(1., float(np.linalg.norm(dh))); fr = unit(ah - X['braco_D'])
        for _ in range(7):
            Rf = R_mao('_D', unit(dh + fr * (1 - kh)), nh); Rb = p.ik('braco_D', 'antebraco_D', 'mao_D', ah - Rf @ (e['centro'] - e['punho']), F(v['ep'])); fr = unit(fr + Rb @ e['braco'])
        Rh = mescla(Rm, R_mao('_D', unit(dh + (Rb @ e['braco']) * (1 - kh)), nh), sol); ph = g + (ah - g) * sol
    # clavículas: o ombro acompanha a mão que sobe ou vai à frente; 'of' é o que o chão o empurra para a frente em quem está deitado
    T = R['torax']
    for L, sg, alvo, om, of in (('_E', 1, F(v['s']), v['om'][0], v['of'][0]), ('_D', -1, ph, v['om'][1], v['of'][1])):
        d = T.T @ (alvo - X['braco' + L]) / .85; sobe = float(np.clip(d[2] + .25, 0, 1.2)) * 20 + om; vai = float(np.clip(-d[1] - .15, -.6, 1)) * 14 + of; p.r['ombro' + L] = E(0, -sg * sobe, -sg * vai)
    # pés: giram em torno da bola quando o calcanhar sobe; 'rol' deita o pé sobre a borda de fora
    for L, sg, q, kn in (('_E', 1, v['pE'], v['kn'][0]), ('_D', -1, v['pD'], v['kn'][1])):
        x, f, z, pit, yaw, rol = q; a = V(sg * x, -f, B['pe' + L][0][2] + z); bola = B['dedosp' + L][0] - B['pe' + L][0]; Ry = E(z=sg * (yaw - YAW0)); Rf = Ry @ E(y=sg * rol); Rp = E(x=pit)
        if pit > 0: a = a + Rf @ (bola - Rp @ bola)
        Rc = p.ik('coxa' + L, 'canela' + L, 'pe' + L, a, E(z=sg * kn) @ Ry @ V(sg * .32, -1, .15 + abs(kn) * .012 - float(v['kb']))); p.r['pe' + L] = Rc.T @ Rf @ Rp; p.r['dedosp' + L] = E(x=-max(0, pit))
    # nádegas: de pé, com a coxa; sentado ('na'), guardam o volume com o giro 'nq', o lugar 'nz' e o achatado 'ne' que o clipe der (eixos da bacia)
    na = float(v['na'])
    for L, sg in (('_E', 1), ('_D', -1)):
        n = 'nadega' + L; p.r[n] = p.r['coxa' + L]
        if na > 0:
            a, b, c_ = v['nq']; p.r[n] = mescla(p.r[n], E(a, sg * b, sg * c_), na); p.t[n] = V(sg * v['nz'][0], v['nz'][1], v['nz'][2]) * na; p.esc[n] = esc_local(n, [1 + (float(x) - 1) * na for x in v['ne']])
    # braço do porrete: o punho sai da pegada; a mão segura a orientação do porrete
    punho = ph - Rh @ (e['centro'] - e['punho']); Rb = p.ik('braco_D', 'antebraco_D', 'mao_D', punho, F(v['ep'])); Rg = Rh
    if sol <= 0:                                                       # a mão cede em volta do cabo até onde um punho deixa; o porrete fica onde a pose o pôs
        for _ in range(5): Rg = folga(Rh, Rb @ e['braco']); Rb = p.ik('braco_D', 'antebraco_D', 'mao_D', ph - Rg @ (e['centro'] - e['punho']), F(v['ep']))
        ULT['cede'] = math.degrees(quat(Rg @ Rh.T).angle); MED['cede'] = max(MED.get('cede', 0), ULT['cede'])
    p.r['mao_D'] = Rb.T @ Rg
    ULT['punho_D'] = dobra(p.r['mao_D'], e['braco']); MED['punho_D'] = max(MED.get('punho_D', 0), ULT['punho_D'])
    # braço livre: a palma vai ao alvo virada para 'sn'; a mão segue o antebraço, ou 'sd' quando ele é dado
    e = EIXO['_E']; alvo = F(v['s']); n = F(v['sn']); sd = F(v['sd']); k = min(1., float(np.linalg.norm(sd))); R, X = p.fk()
    if v['sg'] > 0 and ANCORA:                                         # mão colada num ponto da pele (coçar a barriga)
        a = ANCORA; o = a['osso']; Ro = R[o] @ ESC(o, p.esc); pw = X[o] + Ro @ (a['p'] + a['u'] * float(v['so']) - B[o][0]); nw = unit(R[o] @ a['n'])
        alvo = alvo + (pw + nw * (queda('_E', float(v['dE'])) + a['folga']) - alvo) * float(v['sg']); n = unit(unit(n) * (1 - v['sg']) - nw * float(v['sg']))
    fr = unit(alvo - X['braco_E'])
    for _ in range(7):                                                 # a mão segue o antebraço, que depende de onde a mão põe o punho: aproxima aos poucos
        Rh2 = R_mao('_E', unit(sd + fr * (1 - k)), n); Rb = p.ik('braco_E', 'antebraco_E', 'mao_E', alvo - Rh2 @ (e['centro'] - e['punho']), F(v['sp'])); fr = unit(fr + Rb @ e['braco'])
    Rh2 = R_mao('_E', unit(sd + (Rb @ e['braco']) * (1 - k)), n)
    p.r['mao_E'] = Rb.T @ Rh2; ULT['punho_E'] = dobra(p.r['mao_E'], e['braco']); MED['punho_E'] = max(MED.get('punho_E', 0), ULT['punho_E'])
    for L in ('_E', '_D'):
        e = EIXO[L]; p.r['antebraco_t' + L] = rot(e['braco'], torce(p.r['mao' + L], e['braco']) * .7)
        eb = unit(B['antebraco' + L][0] - B['braco' + L][0]); q = p.r['braco' + L]; p.r['braco_t' + L] = q @ rot(eb, -torce(q, eb) * .6)
    fecha(p, '_D', float(v['dD']), (56, 72, 46), (20, 24, 30), 1 - sol); fecha(p, '_E', float(v['dE']), (50, 62, 44), tuple(g * (1 - float(v['sg'])) for g in (22, 26, 34)))
    # cabeça: olha para onde 'o' manda, o tronco esteja como estiver, até onde o pescoço dá
    R, X = p.fk(); p.r['pescoco'], p.r['cabeca'] = pescoco(R['torax'].T @ E(*v['o']), float(v['fx'])); p.r['mandibula'] = E(x=v['m'])
    p.r['sobrancelha_E'] = E(x=v['sb'][0]); p.r['sobrancelha_D'] = E(x=v['sb'][1]); o = v['orl']; p.r['orelha_E'] = E(z=o[2]) @ E(y=o[0]); p.r['orelha_D'] = E(z=-o[3]) @ E(y=-o[1])
    for L, a in (('_E', v['pa'][0]), ('_D', v['pa'][1])): p.esc['palpebra' + L] = palp(a)
    # tanga: sentado ou deitado, o clipe diz como ficam as abas ('tm': a frente vai com a coxa que sobe, as costas com a que recua); de pé, cada uma pende da bainha do saiote
    fl = []
    for L in ('_E', '_D'):
        d0 = unit(B['canela' + L][0] - B['coxa' + L][0]); d = R['quadril'].T @ R['coxa' + L] @ d0; fl.append(math.degrees(math.atan2(-d[1], -d[2]) - math.atan2(-d0[1], -d0[2])))
    fl = [(a + 180) % 360 - 180 for a in fl]; tm = float(v['tm']); fr = max(sum(fl) / 2, max(fl) - 18.) * (1 - tm) + v['tF'] * tm; tr0 = min(sum(fl) / 2, min(fl) + 10.); tr = tr0 * (1 - tm) + v['tT'] * tm; bal = v['gz']
    Af = E(x=-fr * .92, z=bal * .5); p.r['tanga_F2'] = E(x=fr * .40 * (1 - tm) + v['tf2'], z=bal)
    # A de trás está costurada à bainha do saiote, e a bainha é pele das duas coxas. Posta noutro lugar ou noutro rumo, a faixa que a prende à bainha torce e os triângulos dela viram do
    # avesso (o traço do jogo os pinta de preto). Deitado ('tm'), ela gira no eixo dos quadris com as coxas, que a levam para debaixo do corpo; para trás e para cima gira na própria raiz, como
    # dobradiça. Sentado ('tr'), debaixo do corpo não há lugar para ela: larga a bainha e pende da barra do cinto, atrás dele; sentado nas nádegas ('na'), a bainha fica atrás dele, rente ao
    # chão, e a aba continua presa nela e se deita para trás. De pé, a raiz vai aonde a bainha a leva (o movimento rígido
    # que melhor acompanha a faixa: com uma coxa à frente e a outra atrás, a bainha entra no vão das pernas e gira para o lado da que avançou) e a aba pende dali no rumo da coxa que recua,
    # sem dobrar a faixa mais do que 30 graus.
    hT1 = B['tanga_T1'][0]; hq = B['quadril'][0]; r0 = np.array([0., B['tanga_T2'][0][1], RAIZ_T]); cT = r0 - hT1; cF = B['tanga_T2'][0] - r0; lT2 = B['tanga_T2'][1] - B['tanga_T2'][0]
    R, X = p.fk(); Rq = R['quadril']; Xq = X['quadril']
    a = min(-tr, 0.); l = max(-tr, 0.); Aq = E(x=a + l, z=bal * .5); rq = hT1 + E(x=a, z=bal * .5) @ cT; k = suave(0., .3, tm)
    if k < 1:
        Pf, Wf, pf = DADOS['faixa_T']; Rf, c0, c1 = ajusta(Pf, (pele(Pf, Wf, R, X, p.esc) - Xq) @ Rq + hq, pf)
        dl = min(max(-tr0 - math.degrees(math.atan2(Rf[2, 1], Rf[1, 1])), -5.), 30.); Aq = mescla(Rf @ E(x=dl, z=bal * .5), Aq, k); rq = (Rf @ (r0 - c0) + c1) * (1 - k) + rq * k
        # A da frente pende da bainha do mesmo jeito, 30 graus mais a prumo do que ela (cai no vão das coxas, em vez de entrar na que sobe) e com metade da inclinação lateral. Agachado de
        # joelhos abertos (ao levantar-se do chão), a faixa abre tanto que nenhum movimento rígido a acompanha: aí vale o giro no eixo dos quadris, como sentado.
        Pf, Wf, pf = DADOS['faixa_F']; P1 = (pele(Pf, Wf, R, X, p.esc) - Xq) @ Rq + hq; Rf, c0, c1 = ajusta(Pf, P1, pf); hF1 = B['tanga_F1'][0]; r0f = np.array([0., B['tanga_F2'][0][1], RAIZ_F])
        kf = max(k, suave(ABRE_F[0], ABRE_F[1], math.sqrt(float(pf @ (((Pf - c0) @ Rf.T + c1 - P1) ** 2).sum(1)) / pf.sum()))); gf = math.degrees(math.atan2(Rf[2, 1], Rf[1, 1])); Ab = mescla(np.eye(3), Rf @ E(x=-gf), ROLA_F) @ E(x=gf + PENDE_F, z=bal * .5)
        p.t['tanga_F1'] = (Rf @ (r0f - c0) + c1 - hF1 - Ab @ (r0f - hF1)) * (1 - kf); p.r['tanga_F2'] = E(x=(-DOBRA_F * (gf + PENDE_F) + v['tf2']) * (1 - kf) + (fr * .40 * (1 - tm) + v['tf2']) * kf, z=bal); Af = mescla(Ab, Af, kf)
    p.r['tanga_F1'] = Af; sr = float(v['tr'])
    if sr > 0:                                                         # sentado: ela pende da barra do cinto, atrás dele, a prumo; onde o chão não deixa, a dobra encosta nele e o resto se deita para trás
        Pf, Wf = DADOS['cinto']; rs = ((pele(Pf, Wf, R, X, p.esc) - Xq) @ Rq + hq).mean(0) + V(0, SENTA_T, 0); dn = -Rq[2]
        if na > 0: Pf, Wf, pf = DADOS['faixa_T']; Rf, c0, c1 = ajusta(Pf, (pele(Pf, Wf, R, X, p.esc) - Xq) @ Rq + hq, pf); kn_ = min(1., na * 2.5); rs = rs * (1 - kn_) + (Rf @ (r0 - c0) + c1) * kn_
        fundo = DEITA_T - float((Xq + Rq @ (rs - hq))[2])
        if fundo > 0: rs = rs + Rq.T @ V(0, 0, fundo)                  # a raiz não entra no chão: a bainha encosta nele e a aba sai dela rente
        rq = rq * (1 - sr) + rs * sr
        Aq = mescla(Aq, E(x=math.degrees(math.atan2(dn[1], -dn[2])) + ABRE_T, z=bal * .5), sr); zd = lambda a: (Xq + Rq @ (rq - hq + Aq @ E(x=a) @ cF))[2]
        if zd(0.) < DEITA_T: Aq = Aq @ E(x=encosta(zd, (1, -1), piso=DEITA_T))
        p.esc['tanga_T2'] = esc_local('tanga_T2', (1, 1 - ACHATA_T * sr, 1))
    def zT(b):                                                         # altura da dobra e da ponta com a ponta dobrada em 'b'
        d = rq - hq + Aq @ cF; return (Xq + Rq @ d)[2], (Xq + Rq @ (d + Aq @ E(x=b) @ lT2))[2]
    b2 = (tr * .35 * (1 - tm) + v['tt2']) * (1 - sr); zd, zp = zT(b2)
    if sr > 0: b2 += encosta(lambda x: zT(b2 + x)[1], (1, -1), piso=DEITA_T) if zp < DEITA_T else 0.
    elif zp < PISO:   # a ponta não entra no chão: dobra-se para a frente, para baixo do corpo (só se não der é que deita para trás). Com a dobra já debaixo do chão o corpo está em cima dela: fica como está
        b2 += encosta(lambda x: zT(b2 + x)[1], (-1, 1)) * suave(-.03, PISO, zd)
    p.r['tanga_T1'] = Aq; p.t['tanga_T1'] = rq - hT1 - Aq @ cT; p.r['tanga_T2'] = E(x=b2, z=bal)
    R, X = p.fk(); Rq = R['quadril']; n1, n2 = 'tanga_F1', 'tanga_F2'   # a da frente não entra no chão: desce até encostar e a ponta deita sobre ele, para a frente
    l1 = B[n2][0] - B[n1][0]; l2 = B[n2][1] - B[n2][0]; r1 = p.r[n1]; z1 = lambda a: (X[n1] + Rq @ E(x=a) @ r1 @ l1)[2]
    if z1(0) < PISO: p.r[n1] = E(x=encosta(z1, (-1, 1), True)) @ r1
    r1 = p.r[n1]; r2 = p.r[n2]; z2 = lambda b: (X[n1] + Rq @ r1 @ (l1 + E(x=b) @ r2 @ l2))[2]
    if z2(0) < PISO: p.r[n2] = E(x=encosta(z2, (-1, 1), True)) @ r2
    R, X = p.fk(); p.r['arma'] = R['mao_D'].T @ Rm                     # o cabo guarda a direção da pose, mesmo com a mão cedendo em volta dele
    if sol > 0: p.t['arma'] = R['mao_D'].T @ (g - X['mao_D']) - (B['arma'][0] - B['mao_D'][0])     # solto, segue as próprias chaves, não a mão
    p.dbg = dict(ULT); return p


# ------------------------------------------------------------------ o que balança sozinho
def secundario(poses, laco):
    """Orelhas, barriga e abas respondem como molas ao que o corpo faz: atrasam, passam do ponto e assentam."""
    n = len(poses) - (1 if laco else 0); dt = 1. / FPS; fk = [p.fk() for p in poses[:n]]
    def acel(s):
        s = np.array(s); a = np.zeros_like(s)
        if laco: a = (np.roll(s, -1, 0) - 2 * s + np.roll(s, 1, 0)) / dt ** 2
        elif n > 2: a[1:-1] = (s[2:] - 2 * s[1:-1] + s[:-2]) / dt ** 2
        return a
    def mola(a, hz, zeta):
        w = 2 * math.pi * hz; x = v = 0.; out = np.zeros(len(a)); h = dt / 6
        for _ in range(3 if laco else 1):
            for i in range(len(a)):
                for _ in range(6): v += (-w * w * x - 2 * zeta * w * v - a[i]) * h; x += v * h
                out[i] = x
        return out
    lim = lambda x, a, b: np.clip(x, a, b)
    for L, sg in (('_E', 1), ('_D', -1)):
        a = acel([X['orelha' + L] for R, X in fk]); a = np.array([fk[i][0]['cabeca'].T @ a[i] for i in range(n)])
        cai = lim(np.degrees(-mola(a[:, 2], 2.3, .38) / .15) * 1.5, -16, 18); atras = lim(np.degrees(mola(a[:, 1], 2.3, .38) / .15) * 1.5, -14, 18)
        for i in range(n): poses[i].r['orelha' + L] = E(z=sg * atras[i]) @ E(y=sg * cai[i]) @ poses[i].r['orelha' + L]
    a = acel([X['barriga'] + R['barriga'] @ (B['barriga'][1] - B['barriga'][0]) for R, X in fk]); cai = lim(np.degrees(-mola(a[:, 2], 2.0, .30) / .27) * 1.2, -6, 7)
    for i in range(n): poses[i].r['barriga'] = E(x=cai[i]); MED['barriga'] = max(MED.get('barriga', 0), abs(cai[i]))
    a = acel([X['quadril'] for R, X in fk]); a = np.array([fk[i][0]['quadril'].T @ a[i] for i in range(n)])
    vai = np.degrees(mola(a[:, 1], 1.8, .35) / .25) * .8; lado = lim(np.degrees(-mola(a[:, 0], 1.8, .35) / .30) * .8, -10, 10)
    for i in range(n):
        if poses[i].v['tm'] > .5: continue
        poses[i].r['tanga_F2'] = E(x=float(lim(vai[i], -22, 4)), y=lado[i]) @ poses[i].r['tanga_F2']; poses[i].r['tanga_T2'] = E(x=float(lim(vai[i], -5, 24)), y=lado[i]) @ poses[i].r['tanga_T2']
    if laco:
        for b in ('orelha_E', 'orelha_D', 'barriga', 'tanga_F2', 'tanga_T2'): poses[n].r[b] = poses[0].r[b]


# ------------------------------------------------------------------ clipes
def respira(T, k=1., f=0.):
    def g(v, t):
        r = onda(t, T, f); r2 = onda(t, T, f - .10); v['c'] = v['c'] + V(-2.2 * r, 0, 0) * k; v['bg'] = v['bg'] + (.028 + .028 * r) * k; v['om'] = v['om'] + V(1.6, 1.6) * r * k
        v['hq'] = v['hq'] + V(0, 0, -.006 * r2) * k; v['o'] = v['o'] + V(1.0 * r2, 0, 0) * k; v['e'] = v['e'] + V(-.004 * r2, 0, .014 * r2) * k; v['s'] = v['s'] + V(.004 * r2, 0, .014 * r2) * k; v['m'] = v['m'] + 1.0 * max(0, -r) * k
    return g


def ciclo(f, pontos):
    """Curva fechada pelos pontos (fase, valor), de período 1: passa por todos, sem passar do ponto entre dois, e emenda o fim no começo."""
    x = np.array([p[0] for p in pontos] + [pontos[0][0] + 1.]); y = np.array([p[1] for p in pontos] + [pontos[0][1]]); return curva(x[0] + (f - x[0]) % 1., x, y, 1.)


def tronco(v):
    """Onde o quadril e a coluna de 'v' põem o tórax e os ombros (sem os braços): serve para pendurar a mão e o porrete no corpo, e não no chão.
    Com a mão presa ao chão do modelo, o tronco mexe e o braço fica parado no ar: é o que faz um corpo parecer de pau."""
    p = Pose(); p.t['quadril'] = F(v['hq']) * V(1, 1, -1); p.r['quadril'] = E(*v['q']); c = v['c']
    for n, k in (('coluna1', .30), ('coluna2', .34), ('torax', .36)): p.r[n] = E(c[0] * k, c[1] * k, c[2] * k)
    return p.fk()


def pendulo(v, RX, th, ph, fora=9., gira=0., palma=(-.5, -.85, 0)):
    """O braço esquerdo dado por ângulos, em graus, sobre o tronco de 'RX' (o que 'tronco' devolve): 'th' é o braço em relação ao prumo (positivo para a frente) e 'ph' a dobra
    do cotovelo; 'fora' abre o cotovelo para o lado e 'gira' traz o antebraço para dentro. A mão segue o antebraço. Com o antebraço e a mão compridos que ele tem, dizer onde a
    palma fica não diz como o braço dobra (sai asa de galinha): diz-se o braço, e a palma é consequência. A clavícula vai atrás da mão (em 'resolve'): conta-se com ela aqui,
    senão o ombro anda, o punho fica e o cotovelo dobra o dobro."""
    R, X = RX; e = EIXO['_E']; T = R['torax']; o0 = X['braco_E']; o = o0; a, b, o_, g_ = (math.radians(x) for x in (th, th + ph, fora, gira)); n = V(*palma)
    L1 = float(np.linalg.norm(B['antebraco_E'][0] - B['braco_E'][0])); L2 = float(np.linalg.norm(B['mao_E'][0] - B['antebraco_E'][0]))
    u1 = V(math.sin(o_), math.sin(a) * math.cos(o_), -math.cos(a) * math.cos(o_)); u2 = V(-math.sin(g_), math.sin(b) * math.cos(g_), -math.cos(b) * math.cos(g_))
    mao = F(L1 * u1 + L2 * u2) + R_mao('_E', F(u2), F(n)) @ (e['centro'] - e['punho'])
    for _ in range(4):
        d = T.T @ (o + mao - o0) / .85; sobe = float(np.clip(d[2] + .25, 0, 1.2)) * 20 + float(v['om'][0]); vai = float(np.clip(-d[1] - .15, -.6, 1)) * 14; o = X['ombro_E'] + T @ E(0, -sobe, -vai) @ (B['braco_E'][0] - B['ombro_E'][0])
    v['s'] = F(o + mao); v['sd'] = u2; v['sn'] = n; v['sp'] = u1


PLANTA = {}
def planta():
    """A guarda, medida uma vez: onde ficam os ombros, e o ponto do chão em que a cabeça do porrete pousa (com a pegada e a orientação dele nesse instante)."""
    if not PLANTA:
        R, X = tronco(solto()); R0, g0 = apoia(R_esp(*CHAO), F(GUARDA['e'])); C = DADOS['casco'] @ R0.T; PLANTA.update(oE=F(X['braco_E']), oD=F(X['braco_D']), g0=g0, R0=R0, P=C[int(C[:, 2].argmin())] + g0)
    return PLANTA


def fincado(v, k=.75):
    """O porrete está fincado no chão e é nele que a mão direita se escora. A cabeça dele não sai do lugar: a mão vai com o ombro ('k' do que ele anda), mas sempre à mesma
    distância desse ponto (o porrete é duro), e o cabo gira em volta dele. A mão esquerda pende do ombro dela."""
    P0 = planta(); R, X = tronco(v); v['s'] = v['s'] + (F(X['braco_E']) - P0['oE']) * V(1, 1, .7); P = P0['P']; a = P - P0['g0']
    g = P + unit(F(v['e'] + (F(X['braco_D']) - P0['oD']) * V(k, k, k * .6)) - P) * float(np.linalg.norm(a)); v['e'] = F(g); a = unit(a); b = unit(P - g); w = np.cross(a, b); n = float(np.linalg.norm(w))
    v['eo'] = (rot(w, math.degrees(math.atan2(n, float(a @ b)))) if n > 1e-9 else I3) @ P0['R0']


T_PARADO = 7.5
def parado(t):
    """De pé, corcunda, escorado no porrete fincado no chão à frente da mão direita. Está vivo: respira fundo e devagar (duas vezes no laço), passa o peso para a perna esquerda
    (o quadril vai para cima dela, o lado solto cai, os ombros compensam, o calcanhar direito alivia) e depois para a direita e o porrete; a cabeça corre a toca, primeiro para a
    esquerda, onde fareja o ar em dois arrancos, depois para a direita; pisca ao virar a cabeça, mexe os dedos da mão solta, aperta o cabo, resmunga e espanta mosca com as orelhas."""
    T = T_PARADO
    def vida(v, t):
        respira(T / 2, 1.4)(v, t); v['pa'] = v['pa'] * pisca(t, (.72, 3.28, 3.50, 4.92, 6.82), T); v['c'] = v['c'] + V(0, 0, .14 * v['o'][2])     # o peito acompanha um pouco a cabeça
        a = pulso(t, 4.22, .24) - .5 * pulso(t, 4.46, .2); b = pulso(t, 2.62, .22) - .4 * pulso(t, 2.84, .2); v['orl'] = v['orl'] + V(-10 * a, -9 * b, 7 * a, 6 * b)
        f = pulso(t, 2.06, .20) + pulso(t, 2.34, .20); v['o'] = v['o'] + V(-2.6 * f, 0, 0); v['sb'] = v['sb'] + V(-2.5, -2.5) * f; v['bg'] = v['bg'] + .006 * f     # fareja
        fincado(v)
    direita = dict(hq=(-.02, 0, .12), q=(8, 1.2, -4), c=(20, -2, 3), pE=(.30, -.08, 0, 0, 16, 0), pD=(.33, -.22, 0, 0, 24, 0), s=(.60, -.04, 1.06))
    esquerda = dict(hq=(.056, .012, .134), q=(8.5, -3.4, -7.5), c=(19, 6, 7), pE=(.30, -.08, 0, 0, 16, 0), pD=(.33, -.22, 0, 7, 24, 0), s=(.635, -.03, 1.06))
    escorado = dict(hq=(-.052, .016, .128), q=(9, 3.2, -2), c=(22.5, -5.5, 0), pE=(.30, -.08, 0, 5, 16, 0), pD=(.33, -.22, 0, 0, 24, 0), s=(.60, -.04, 1.06))
    return monta(sorted([(0, {**direita, 'o': (5, 0, -3)}), (.8, so(**direita)), (1.9, so(**esquerda)), (3.7, so(**esquerda)), (4.9, so(**escorado)), (6.5, so(**escorado)),
                         (.45, so(o=(5, 0, -3))), (1.2, so(o=(3.5, -2, 13), sb=(2, 2))), (1.95, so(o=(3, -2.5, 17))), (2.95, so(o=(3.2, -2, 16), sb=(-2, -2))), (3.65, so(o=(7, 0, 1), sb=(0, 0))),
                         (4.55, so(o=(6, 1, -3))), (5.3, so(o=(4, 2.5, -15), sb=(3, 3))), (6.35, so(o=(4.2, 2.5, -17))), (7.1, so(o=(5, 0, -3), sb=(0, 0))),
                         (1.6, so(dE=.4)), (2.5, so(dE=.6)), (3.3, so(dE=.28)), (4.3, so(dE=.44)), (5.5, so(dD=1.)), (5.72, so(dD=.86)), (5.95, so(dD=1.)),
                         (5.78, so(m=1.)), (6.02, so(m=4.5)), (6.32, so(m=1.))], key=lambda k: k[0]), T, t, True, vida)


def cocar(t):
    """Coça a barriga com a mão esquerda e boceja de olhos apertados; estala a boca e volta."""
    T = 4.6
    def vida(v, t):
        a = suave(.55, .8, t) * (1 - suave(2.95, 3.3, t)); v['so'] = .105 * math.sin(2 * math.pi * 2.1 * t) * a; v['dE'] = v['dE'] + .13 * math.sin(2 * math.pi * 2.1 * t + 1.2) * a; v['bg'] = v['bg'] + .014 * math.sin(2 * math.pi * 2.1 * t + 2.) * a
        b = suave(1.7, 2.0, t) * (1 - suave(2.5, 2.75, t)); v['o'] = v['o'] + V(.6 * math.sin(t * 47), 0, .5 * math.sin(t * 39)) * b; respira(2.3, .5)(v, t)
        c = suave(3.55, 3.7, t) * (1 - suave(3.95, 4.2, t)); v['o'] = v['o'] + V(0, 0, 7 * math.sin(2 * math.pi * 3.6 * (t - 3.55))) * c
    mao = dict(sg=1., dE=.44, sd=(-.30, .0, -.22), sp=(1, -.6, .1))
    return monta([(0, {}), (.30, dict(s=(.58, .36, 1.18), dE=.5, sp=(1, -.6, .1))), (.6, dict(o=(11, 4, 9), pa=(.72, .72), **mao)), (1.25, dict(o=(2, 2, 4), c=(17, 0, 3), m=4, sb=(-7, -7), pa=(.6, .6), om=(2, 2))),
                  (1.95, dict(o=(-19, -4, -5), c=(9, 0, 3), hq=(0, -.01, .10), m=21, sb=(7, 7), pa=(.03, .03), orl=(0, 0, 15, 15), om=(6, 6), bg=1.06)), (2.5, dict(m=20, o=(-20, -4, -6))),
                  (2.95, dict(o=(3, 0, 0), c=(22, 0, 3), hq=(0, 0, .125), m=3, sb=(0, 0), pa=(.22, .22), orl=(0, 0, 0, 0), om=(0, 0), bg=.985)), (3.14, dict(m=5.5)), (3.3, dict(m=.5, pa=(.5, .5), **mao)), (3.46, dict(m=4.5)),
                  (3.62, dict(m=1, pa=(1, 1), sg=0., s=(.58, .36, 1.18), dE=.5, sd=(0, 0, 0))), (3.95, dict(s=(.61, .06, 1.08), dE=.4, sp=(.7, -1, 0), o=(5, 0, 0))), (4.6, GUARDA)], T, t, False, vida)


def notar(t):
    """Te viu: encolhe de susto, enche o peito, e urra com o corpo todo, o porrete erguido ao lado; a boca fica aberta de 0,55 a 1,75 s."""
    T = 2.4
    def urro(v, t):
        a = suave(.60, .78, t) * (1 - suave(1.66, 1.90, t)); tr = math.sin(t * 61) * a; v['o'] = v['o'] + V(tr * 1.5, tr * .9, 4.5 * onda(t - .6, 1.1) * a); v['c'] = v['c'] + V(tr * .9, 0, 2 * onda(t - .6, 1.1) * a)
        v['m'] = v['m'] + 1.6 * tr; v['e'] = v['e'] + V(0, 0, .02 * math.sin(t * 43) * a); v['s'] = v['s'] + V(0, 0, .015 * math.sin(t * 37) * a); v['bg'] = v['bg'] + .012 * tr
    alto = dict(e=(-1.00, .08, 1.80), eo=(dirv(-112, 62), (-1, .1, .3)), ep=(-.5, -1, -.5))
    return monta([(0, {}), (.30, dict(hq=(0, -.04, .20), q=(12, 0, -6), c=(30, 0, 0), o=(13, 0, 0), om=(8, 8), sb=(-11, -11), orl=(-9, -9, 0, 0), m=3, e=(-.60, -.17, 1.10), s=(.585, .06, 1.02), dE=.7, bg=1.03)),
                  (.55, dict(hq=(0, .0, .07), q=(1, 0, -4), c=(-5, 0, 0), o=(-17, 0, 0), om=(4, 4), sb=(11, 11), orl=(0, 0, 14, 14), m=11, bg=1.09, e=(-.86, -.06, 1.42), eo=(dirv(-70, 20), (-.6, -.2, -1)), ep=(-.6, -1, -.2),
                             s=(.86, .0, 1.26), sn=(-.1, .9, .3), sd=(.5, .1, -.5), sp=(.7, -1, .1), dE=.5, pE=(.30, -.02, .07, -4, 15, 0))),
                  (.74, dict(hq=(0, .12, .21), q=(16, 0, 0), c=(24, 0, 0), o=(-14, 0, 0), sb=(14, 14), pa=(.8, .8), orl=(0, 0, 26, 26), m=25, bg=.95, om=(2, 2), **alto, s=(1.0, .16, 1.22), sn=(-.1, 1, .25), sd=(.7, .15, -.45), dE=.55, pE=(.31, .12, 0, 0, 14, 0))),
                  (1.56, dict(c=(27, 0, 0), m=24, hq=(0, .13, .215), o=(-9, 0, 0))),
                  (1.99, dict(hq=(0, .04, .13), q=(9, 0, -4), c=(22, 0, 2), o=(6, 0, 0), sb=(8, 8), pa=(1, 1), orl=(0, 0, 8, 8), m=5, bg=1., e=(-.70, -.06, 1.30), eo=(dirv(-10, -28), (0, -.4, -1)), ep=(-.7, -1, 0),
                              s=(.66, .0, 1.12), sn=(-.45, -.9, 0), sd=(0, 0, 0), dE=.45, pE=(.30, .10, .0, 0, 15, 0))),
                  (2.10, so(pE=(.30, .02, .06, 4, 16, 0))), (2.24, dict(e=(-.58, -.21, 1.14), eo=CHAO, hq=(0, 0, .14), pE=(.30, -.08, 0, 0, 16, 0), m=2, sb=(3, 3), orl=(0, 0, 0, 0))), (2.4, GUARDA)], T, t, False, urro)


def aticar(t):
    """Atiça o fogo com a ponta do porrete: dá um passo, dobra-se sobre a perna da frente com a mão livre no joelho, cutuca as brasas três vezes (1,15, 1,70 e 2,25 s: é quando
    o jogo solta as fagulhas) e se encolhe da primeira que salta; ergue a ponta diante da cara, vê se pegou fogo, sopra e volta a se escorar."""
    T = 5.0
    def vida(v, t):
        respira(2.5, .8)(v, t); v['pa'] = v['pa'] * pisca(t, (1.20, 2.30, 3.72), T)
        a = sum(pulso(t, q, .22) for q in (1.12, 1.67, 2.22)); v['orl'] = v['orl'] + V(0, 0, 9, 9) * a
    ponta = lambda x, f, z, e: tuple(V(x, f, z) - V(*e))                                    # o porrete aponta da mão para a ponta que se quer
    def cutuca(x, f, z, e, **k): return so(e=e, eo=(ponta(x, f, z, e), (0, -.5, -1)), **k)
    joelho = dict(s=(.39, .47, .985), sn=(-.1, -.45, -.88), sd=(-.25, .75, -.35), sp=(1, -.4, .1), dE=.40)
    return monta([(0, {}), (.40, dict(hq=(-.03, -.02, .15), q=(11, 0, -6), c=(23, 0, 0), o=(8, 0, 2), pE=(.30, .14, .07, 2, 15, 0), e=(-.60, .10, 1.04), eo=(dirv(-8, -40), (0, -.5, -1)), s=(.58, .12, 1.02), dE=.35)),
                  (.80, dict(hq=(.02, .18, .26), q=(23, 0, 0), c=(32, 0, 2), o=(4, 0, 2), pE=(.31, .40, 0, 0, 12, 0), kn=(6, 2), e=(-.46, .70, .82), eo=(dirv(14, -22), (0, -.5, -1)), sb=(-4, -4), **joelho)),
                  (1.02, cutuca(-.05, 1.60, .34, (-.38, .76, .75))),
                  (1.15, cutuca(-.03, 1.78, .18, (-.32, .89, .64), hq=(.02, .24, .29), c=(38, 0, 2), sb=(9, 9), pa=(.45, .45), o=(-2, 0, 6))),
                  (1.42, cutuca(-.05, 1.63, .25, (-.36, .76, .72), hq=(.02, .19, .27), c=(33, 0, 2), sb=(-6, -6), pa=(1, 1), o=(6, 0, 1))),
                  (1.70, cutuca(.10, 1.77, .17, (-.29, .89, .63), hq=(.02, .24, .29), c=(38, 0, 4), o=(4, 0, -3))),
                  (1.96, cutuca(.04, 1.63, .24, (-.34, .76, .71), hq=(.02, .20, .275), c=(34, 0, 3))),
                  (2.25, cutuca(-.18, 1.78, .17, (-.37, .89, .64), hq=(.02, .24, .29), c=(38, 0, 0), o=(4, 0, 3))),
                  (2.55, cutuca(-.18, 1.66, .31, (-.43, .76, .80), hq=(.02, .18, .25), c=(31, 0, 0), **joelho)),
                  (3.00, dict(hq=(0, .10, .19), q=(13, 0, -2), c=(21, 0, 2), o=(2, 0, -3), kn=(0, 0), e=(-.52, .60, 1.02), eo=(ponta(-.10, 1.13, 1.64, (-.52, .60, 1.02)), (.2, .2, -1)), ep=(-1, -.5, -.2), s=(.60, .22, 1.02), sn=(-.45, -.9, 0), sd=(0, 0, 0), sp=(.7, -1, 0), dE=.4, sb=(-7, -7), pa=(.8, .8))),
                  (3.36, so(o=(-3, 0, -3), c=(17, 0, 2), m=8, bg=1.07, om=(5, 5), sb=(6, 6), pa=(1, 1))), (3.50, so(m=7)), (3.60, so(o=(9, 0, -6), c=(28, 0, 2), m=6, bg=1.05)), (3.95, so(o=(11, 0, -6), c=(31, 0, 2), m=5, bg=.95, om=(-1, -1), pa=(.7, .7), sb=(0, 0))),
                  (4.06, dict(o=(6, 0, 0), m=1.5, bg=1., om=(0, 0), pa=(1, 1), pE=(.31, .30, .0, 4, 13, 0))),
                  (4.30, dict(hq=(0, .04, .155), q=(10, 0, -3), c=(22, 0, 3), o=(5, 0, 0), pE=(.30, .10, .07, 3, 15, 0), e=(-.60, .22, 1.10), eo=(dirv(-8, -34), (0, -.5, -1)), ep=(-.7, -1, 0), s=(.61, .02, 1.05), sb=(0, 0), m=1)),
                  (4.58, dict(e=(-.59, -.14, 1.15), eo=CHAO, hq=(0, 0, .13), q=(8, 0, -4), pE=(.30, -.08, 0, 0, 16, 0))), (5.0, GUARDA)], T, t, False, vida)


def provocar(t):
    """Espera a vez dele e não gosta: bate a cabeça do porrete no chão duas vezes (0,46 e 0,88 s), estufa o peito, mostra os dentes e chama com a mão livre."""
    T = 2.4
    def vida(v, t):
        for q in (.46, .88):
            a = math.exp(-max(0, t - q) / .11) * (t >= q); w = math.cos(2 * math.pi * 9 * (t - q)); v['c'] = v['c'] + V(1.8 * w * a, 0, 0); v['hq'] = v['hq'] + V(0, 0, .010 * w * a); v['o'] = v['o'] + V(1.6 * w * a, 0, 0)
        a = suave(1.12, 1.24, t) * (1 - suave(1.66, 1.86, t)); tr = math.sin(t * 57) * a; v['m'] = v['m'] + 1.2 * tr; v['o'] = v['o'] + V(.9 * tr, .6 * tr, 0)
        # chama com a mão livre: o braço vai por ângulos, para a palma virada para cima sair do antebraço e não do punho torcido
        b = suave(.98, 1.26, t) * (1 - suave(1.72, 2.02, t)); k = .5 - .5 * math.cos(2 * math.pi * 2.6 * (t - 1.20)); w = dict(v)
        if b > 0: pendulo(w, tronco(v), 24 + 3 * k, 74 + 16 * k, 20., -14., (-.25, -.35, .9)); v.update({c: v[c] + (w[c] - v[c]) * b for c in ('s', 'sd', 'sn', 'sp')}); v['dE'] = v['dE'] + (.14 + .42 * k - v['dE']) * b
    alto = dict(hq=(-.02, 0, .085), q=(5, 0, -5), c=(13, 0, 0), o=(-3, 0, 2), e=(-.64, -.12, 1.47), eo=(dirv(-10, -62), (0, -.6, -1)), sb=(-9, -9), om=(2, 7), m=2, s=(.72, .06, 1.12), dE=.35)
    bate = dict(hq=(-.02, .01, .16), q=(10, 0, -4), c=(25, 0, 3), o=(5, 0, 0), e=(-.59, -.20, 1.13), eo=CHAO, sb=(4, 4), om=(0, -2), m=4, s=(.70, .02, 1.04))
    return monta([(0, {}), (.31, alto), (.46, bate), (.73, alto), (.88, bate),
                  (1.20, dict(hq=(0, .06, .15), q=(13, 0, -2), c=(20, 0, 4), o=(-10, 0, 3), sb=(14, 14), pa=(.85, .85), orl=(0, 0, 22, 22), m=15, bg=1.05, om=(5, 0))),
                  (1.70, dict(o=(-8, 0, -2), c=(22, 0, 2), m=13, bg=.98)), (2.00, dict(hq=(0, 0, .13), q=(9, 0, -4), c=(21, 0, 3), o=(3, 0, 0), m=3, sb=(3, 3), pa=(1, 1), orl=(0, 0, 4, 4), bg=1., om=(0, 0), s=(.62, 0, 1.07))),
                  (2.4, GUARDA)], T, t, False, vida)


VEL_ANDAR, T_ANDAR = 1.0, 1.8
VEL_CORRER, T_CORRER = 2.8, 1.0
def passada(u, apoio, passo, alto, toque, solta, giro, chega, pico, vale):
    """Um pé ao longo do ciclo, com u = 0 quando pousa: (avanço, altura, inclinação). No chão recua à velocidade do chão, rola do calcanhar à ponta e o calcanhar sobe.
    No ar sai ainda recuando (o calcanhar sobe atrás antes de a perna vir: 'pico' é a fase do ponto mais alto), passa a 'vale' dessa altura, estica à frente e já vem
    recuando quando pousa ('chega', parte da velocidade do chão): não chuta o chão nem escorrega nele. Desce com velocidade: o pé bate, não paira."""
    if u < apoio: s = u / apoio; return passo * (.5 - s), 0., float(np.interp(s, (0, .13, .52, 1), (toque, 0, 0, solta)))
    s = (u - apoio) / (1 - apoio); m = -passo * (1 - apoio) / apoio; h10 = s ** 3 - 2 * s * s + s; h01 = 3 * s * s - 2 * s ** 3; h11 = s ** 3 - s * s
    return (passo * (h01 - .5) + m * (h10 + chega * h11), max(0., curva(s, np.array([0, pico, .66, 1., 1.15]), np.array([0, alto, alto * vale, 0, -.3 * alto]))),
            float(np.interp(s, (0, .22, .55, .84, 1), (solta, giro, giro * .4, toque * .6, toque))))


def marcha(t, T, vel, apoio, alto, base_, largo=.28, abre=16., toque=-12., solta=36., giro=30., chega=.3, pico=.45, vale=.85):
    """Pernas de um ciclo de passos: o pé esquerdo pousa na fase 0 e o direito na 0,5 (é por elas que o jogo conta os passos e mistura o andar com o trote)."""
    f = t / T; passo = vel * T * apoio; v = solto(base_)
    for c, o_ in (('pE', 0.), ('pD', .5)):
        y, z, pit = passada((f + o_) % 1, apoio, passo, alto, toque, solta, giro, chega, pico, vale); v[c] = V(largo, y + base_['pf'], z + (.022 * pit / toque if pit < 0 else 0), pit, abre, 0)
    return v, f


def andar(t):
    """Passo pesado. O peso cai em cada pé que pousa (o quadril baixa logo depois) e o corpo passa por cima dele, no ponto mais alto, rolando para esse lado; o quadril avança
    com a perna que vai à frente e os ombros vão ao contrário. A cabeça acusa cada passo com atraso. O braço esquerdo pende do ombro e balança ao contrário da perna dele, dobrando
    na frente; o porrete vai baixo, rente ao chão, com o braço direito, e pesa: a cabeça dele atrasa em relação à mão e afunda depois de cada pisada."""
    v, f = marcha(t, T_ANDAR, VEL_ANDAR, .62, .12, dict(hq=(0, .10, .075), q=(9, 0, 0), c=(22, 0, 0), pf=-.05, eo=(dirv(-7, -38), (0, -.3, -1)), sn=(-.5, -.85, 0)), toque=-13., solta=42., giro=30., chega=.25, pico=.45, vale=.85)
    w = 2 * math.pi; c1 = lambda a: math.cos(w * (f - a)); s1 = lambda a: math.sin(w * (f - a)); c2 = lambda a: math.cos(2 * w * (f - a))
    v['hq'] = V(.055 * s1(.06), .10 + .008 * c2(.07), ciclo(2 * f, ((0, .078), (.16, .100), (.62, .040))))
    v['q'] = V(9 + 1.2 * c2(.10), -3.5 * s1(-.06), -7 * c1(.02)); v['c'] = V(22 + 2.2 * c2(.11), 6 * s1(-.02), 12.5 * c1(.07)); v['o'] = V(4.5 + 1.6 * c2(.17), -1.8 * s1(.02), 3 * c1(.14)); v['gz'] = 0.
    R, X = tronco(v); b = c1(.06)                                         # o braço esquerdo está todo atrás pouco depois de o pé esquerdo pousar à frente
    pendulo(v, (R, X), -1 - 17 * b, 26 - 10 * c1(.11), 21. + 7 * b, -7 - 9 * b, (-.75 - .25 * b, -.55 + .35 * b, 0)); v['dE'] = .64 + .10 * b     # o antebraço atrasa em relação ao braço
    v['e'] = F(X['braco_D']) + V(-.25, -.35 + .08 * c1(.08), -.75 - .012 * c2(.15)); v['eo'] = E(z=3 * s1(.10)) @ E(x=5 * c1(.16) + 3.5 * c2(.18)) @ v['eo']
    v['m'] = 2. + 1.4 * max(0, c2(.09)); v['bg'] = 1.02 - .016 * c2(.07); v['pa'] = v['pa'] * pisca(t, (.95,), T_ANDAR)
    return resolve(v, t)


def correr(t):
    """Trote de carga, lançado à frente, o porrete baixo, arrastado no ar atrás dele: erguido, ele quer dizer golpe, e na corrida ainda não é. Cada pisada é uma queda: o corpo desce uns 10 cm sobre a perna que pousou, ela empurra, e ele fica
    no ar até a outra pousar (o ponto mais alto é no meio do voo). O pé sai do chão para trás e para cima, antes de a perna vir. O tronco bombeia (dobra depois de cada pisada,
    estica no empurrão), rola para o lado do apoio e torce contra o quadril; a cabeça acusa com atraso; o braço esquerdo bombeia de punho fechado, à frente do queixo e atrás junto
    ao quadril; o braço do porrete vai esticado para trás, balança pouco, e a cabeça do porrete afunda atrás depois de cada pisada."""
    v, f = marcha(t, T_CORRER, VEL_CORRER, .38, .30, dict(hq=(0, .13, .10), q=(15, 0, 0), c=(27, 0, -6), pf=-.11, eo=(dirv(-168, -13), (.1, -.35, -1)), ep=(-.8, -1, .1),
                                                          sn=(-1, 0, -.2), sp=(.8, -1, -.3), dE=.9, sb=(10, 10), orl=(0, 0, 15, 15), m=8.), .29, 12., toque=-8., solta=52., giro=62., chega=.6, pico=.30, vale=.55)
    w = 2 * math.pi; c1 = lambda a: math.cos(w * (f - a)); s1 = lambda a: math.sin(w * (f - a)); c2 = lambda a: math.cos(2 * w * (f - a))
    v['hq'] = V(.035 * s1(-.06), .13 + .012 * c2(.08), ciclo(2 * f, ((0, .085), (.38, .185), (.76, .085), (.88, .067))))
    v['q'] = V(15 + 2.5 * c2(.08), -4 * s1(-.05), -8 * c1(.02)); v['c'] = V(27 + 4.5 * c2(.13), 7.5 * s1(-.03), -6 + 15 * c1(.06)); v['o'] = V(7 + 3 * c2(.19), -2.5 * s1(0), 4 * c1(.12))
    R, X = tronco(v); k = .5 - .5 * c1(.05)                               # 0: o braço esquerdo todo atrás (pouco depois de o pé esquerdo pousar); 1: todo à frente
    pendulo(v, (R, X), -48 + 72 * k, 70 + 8 * k, 15., -5 + 10 * k, (-1, 0, -.2))
    v['e'] = F(X['braco_D']) + V(-.27, -.46 + .07 * c1(.08), -.60 - .03 * c2(.15)); v['eo'] = E(z=5 * s1(.12)) @ E(x=-6 * c2(.17)) @ v['eo']
    v['m'] = 8. + 3.5 * c2(.08); v['bg'] = 1.03 + .025 * c2(.10)
    return resolve(v, t)


def ataque_1(t):
    """Pancada de cima: arranca o porrete do chão, arma atrás da cabeça, dá um passo e desce com o corpo inteiro. O porrete já está no chão em 1,03 s: aos 1,05 s, quando o jogo conta o golpe, ele bateu.
    Tem peso: a descida inteira leva 0,33 s (0,66 a 0,99 s), acelerando, e o último quarto de volta, 0,13 s; mais rápido do que isso ele some entre dois quadros.
    O braço dá a volta inteira (para cima, à frente, para baixo) e o porrete vai sempre um quarto de volta adiante dele."""
    def treme(v, t):
        a = math.exp(-max(0, t - 1.035) / .13) * (t >= 1.035); w = math.cos(2 * math.pi * 10 * (t - 1.035)); v['c'] = v['c'] + V(2.4 * w * a, 0, 0); v['hq'] = v['hq'] + V(0, 0, .012 * w * a); v['o'] = v['o'] + V(2 * w * a, 0, 0)
    return monta([(0, {}), (.28, dict(hq=(-.03, -.06, .17), q=(10, 0, -12), c=(22, 0, -8), o=(5, 0, 0), sb=(8, 8), m=3, bg=1.05, e=(-.66, -.28, 1.26), eo=(dirv(-18, -18), (0, -.3, -1)), s=(.44, .34, 1.18), sn=(-.8, -.3, -.5), sp=(.5, -.8, -.8), dE=.6)),
                  (.42, so(e=(-.76, .34, 1.66), eo=(dirv(-10, 75), (-.29, .92, -.24)), ep=(-.8, -.5, -.8))),
                  (.56, dict(hq=(-.04, -.10, .10), q=(-2, 0, -16), c=(-10, 0, -14), o=(2, 0, 0), sb=(12, 12), m=8, bg=1.08, om=(0, 4), e=(-.86, -.42, 2.44), eo=(dirv(-172, 14), (-.5, 0, .87)), ep=(-1, -.3, -.6),
                             s=(.34, .82, 1.86), sd=(0, .85, .53), sn=(0, .53, -.85), sp=(.5, -.3, -1), dE=.25, orl=(0, 0, 10, 10))),
                  (.66, dict(hq=(-.03, -.06, .11), q=(2, 0, -14), c=(-12, 0, -15), e=(-.84, -.36, 2.50), eo=(dirv(-174, 8), (-.45, 0, .9)), pE=(.30, .04, .10, -6, 14, 0), m=10, s=(.36, .84, 1.84))),
                  (.75, dict(hq=(0, .10, .17), q=(12, 0, -6), c=(2, 0, -6), ak=1., ar=.70, eo=vert(-100, 13), ep=(-1, -.5, .2), pE=(.30, .34, .06, -10, 12, 0), s=(.60, .66, 1.36), sd=(0, 0, 0), sn=(-.2, -.6, -.8), sp=(.7, -.7, -.4), dE=.7, m=13, sb=(14, 14))),
                  (.86, dict(hq=(.02, .24, .28), q=(26, 0, 2), c=(26, 0, 4), o=(12, 0, 0), ar=.74, eo=vert(-8, 12), ep=(-1, .1, .1), pE=(.30, .42, 0, 0, 10, 0), pD=(.33, -.26, 0, 22, 24, 0), s=(.92, .40, 1.22), sn=(-.2, -.8, -.6), sp=(.6, -1, -.3), dE=.9)),
                  (.99, dict(hq=(.02, .30, .34), q=(34, 0, 6), c=(40, 0, 8), o=(6, 0, 0), om=(4, -10), ar=.74, ap=26., e=(-.03, 1.10, .60), eo=vert(106, 4), pD=(.33, -.30, 0, 38, 24, 0), s=(1.16, .16, 1.22), sn=(0, -.5, -.87), dE=1., m=14, pa=(.7, .7), orl=(0, 0, 20, 20), bg=.95)),
                  (1.32, dict(c=(41, 0, 8), m=9, pa=(.9, .9), ak=0., ap=0., e=(-.03, 1.10, .58), eo=vert(106, 4), s=(1.12, .18, 1.16))), (1.50, dict(hq=(.01, .20, .29), q=(28, 0, 3), c=(34, 0, 5), o=(7, 0, 0), om=(0, 0), e=(-.17, .88, .66), s=(.92, .26, 1.10), dE=.7, m=5, sb=(8, 8), orl=(0, 0, 6, 6), bg=1.04, pa=(1, 1))),
                  (1.72, so(pE=(.30, .22, .07, 2, 15, 0), pD=(.33, -.26, 0, 8, 24, 0), e=(-.57, .42, .90))),
                  (1.90, dict(hq=(0, .04, .18), q=(14, 0, -2), c=(26, 0, 3), o=(6, 0, 0), e=(-.58, .16, 1.00), eo=CHAO, ep=(-.7, -1, 0), s=(.62, .04, 1.08), sn=(-.45, -.9, 0), sp=(.7, -1, 0), dE=.45, pE=(.30, -.06, .0, 0, 16, 0), pD=(.33, -.22, 0, 0, 24, 0), m=3, sb=(3, 3))),
                  (2.25, dict(hq=(0, 0, .13), q=(8, 0, -4), c=(21, 0, 3), e=(-.58, -.20, 1.14), o=(4, 0, 0), m=1, sb=(0, 0), orl=(0, 0, 0, 0), bg=1.)), (2.6, GUARDA)], 2.6, t, False, treme)


def ataque_2(t):
    """Varrida da direita dele para a esquerda, à altura do peito do herói; a cabeça do porrete passa pela frente em 1,05 s, a uns 2,3 m.
    O porrete vem atrasado em relação à mão, como numa raquetada: a mão passa rente ao peito e a ponta risca o arco largo.
    Tem peso: de armado atrás (0,85 s) até cruzar a frente e seguir (1,125 s) são 0,275 s. O tronco tomba para o lado do porrete e o ombro dele desce: de pé, os cristais do ombro
    passavam na altura da boca, e de quem está à direita dele sumiam quatro quintos dela na hora do golpe."""
    return monta([(0, {}), (.35, dict(hq=(-.05, -.04, .18), q=(8, 0, -22), c=(18, 0, -18), o=(5, 0, 0), sb=(8, 8), m=3, bg=1.05, e=(-.78, -.26, 1.26), eo=(dirv(-70, -12), (.2, .5, -1)), ep=(-1, -.6, 0), s=(.42, .50, 1.14), sn=(-.7, -.5, -.5), sp=(.8, -.5, -.3), dE=.55)),
                  (.70, dict(hq=(-.07, -.06, .19), q=(6, 0, -30), c=(14, 0, -32), o=(5, 0, 2), sb=(12, 12), m=7, bg=1.08, ak=1., ar=.66, eo=horiz(-150, 14, .1), ep=(-.6, -1, -.6), s=(.24, 1.00, 1.64), sd=(.1, .85, .5), sn=(0, .5, -.87), sp=(.7, .1, -1), dE=.25, orl=(0, 0, 10, 10))),
                  (.85, dict(c=(14, 0, -35), eo=horiz(-156, 16, .1), pE=(.31, .02, .07, -4, 14, 0))),
                  (.94, dict(hq=(0, .08, .25), q=(12, 0, 2), c=(24, -5, -4), eo=horiz(-95, 4, .5), ar=.72, ap=8., ep=(-1, -.4, -.4), pE=(.32, .16, 0, 0, 12, 0), m=13, sb=(14, 14), s=(.66, .56, 1.38), sd=(0, 0, 0), sn=(-.7, -.3, -.6), sp=(.5, -.9, -.4), dE=.75)),
                  (1.025, dict(hq=(.03, .18, .28), q=(14, 0, 20), c=(30, -14, 22), o=(-8, -3, 8), om=(0, -16), eo=horiz(-8, 4, 1.0), ar=.72, ap=26., ep=(-1, .2, -.5), pD=(.33, -.24, 0, 26, 24, 0), s=(.72, .25, 1.25), sn=(-.75, .5, -.4), sp=(.2, -1, -.5), dE=.95, m=14, orl=(0, 0, 20, 20), bg=.95)),
                  (1.125, dict(q=(14, 0, 28), c=(28, -16, 30), o=(-9, -3, 16), eo=horiz(52, 4, 1.2), ar=.60, ap=44., e=(.60, .70, 1.20), ep=(-.7, .3, -.7), s=(.70, .06, 1.13), sn=(-.57, .82, 0), sp=(-.3, -1, -.4))),
                  (1.30, dict(hq=(.05, .16, .25), q=(12, 0, 30), c=(24, -11, 32), ak=0., ap=0., e=(.44, .58, 1.02), eo=(dirv(84, 2), (.2, 0, -1)), o=(-4, -2, 16), om=(0, -10), m=9, pa=(.8, .8))), (1.52, dict(c=(21, -5, 28), o=(3, 0, 12), om=(0, -4), m=5, pa=(1, 1), sb=(8, 8), orl=(0, 0, 5, 5), bg=1.04)), (1.70, so(e=(.12, .68, 1.04))),
                  (1.86, dict(hq=(.01, .06, .18), q=(12, 0, 4), c=(24, 0, 4), o=(6, 0, 0), om=(0, 0), e=(-.26, .48, 1.08), eo=(dirv(8, -34), (.3, -.3, -1)), ep=(-.9, -.8, -.2), s=(.64, .0, 1.14), sn=(-.45, -.9, 0), sp=(.7, -1, 0), dE=.45, pE=(.31, .06, .06, 2, 15, 0), pD=(.33, -.22, 0, 0, 24, 0), sb=(3, 3))),
                  (2.08, dict(hq=(0, 0, .14), q=(8, 0, -4), c=(21, 0, 3), e=(-.56, -.16, 1.14), eo=CHAO, ep=(-.7, -1, 0), pE=(.30, -.08, 0, 0, 16, 0), m=2, o=(4, 0, 0), orl=(0, 0, 0, 0), bg=1.)), (2.3, GUARDA)], 2.3, t)


def ferido(t):
    """O golpe pega na barriga: o tronco é jogado para trás e torce, a ponta do pé esquerdo sai do chão, o braço livre voa para o lado e a cabeça estala um instante depois; o corpo
    volta dobrando-se sobre a pancada, com a mão nela, e só então se apruma. A silhueta muda de todos os lados: quem bate está quase sempre atrás ou ao lado dele."""
    return monta([(0, {}), (.09, dict(hq=(-.03, -.15, .15), q=(-6, 4, -11), c=(-6, 9, 17), o=(-17, 8, -6), m=17, pa=(.05, .05), sb=(13, 13), orl=(0, 0, 26, 26), s=(.90, .06, 1.52), sn=(-.2, .5, -.85), sp=(.6, -.8, -.6), dE=.12,
                                      e=(-.69, -.35, 1.25), bg=.92, om=(6, 5), pE=(.30, -.08, 0, -13, 16, 0), kn=(4, 6))),
                  (.16, so(o=(-33, 12, -9), s=(.93, -.02, 1.44))),
                  (.32, dict(hq=(0, -.05, .23), q=(14, -2, 2), c=(35, -5, -5), o=(17, -4, 5), m=9, pa=(.3, .3), sb=(-9, -9), orl=(8, 8, 6, 6), s=(.60, .42, 1.22), sn=(-.25, -1, .2), sd=(-.40, .0, -.30), sp=(1, -.5, -.2), dE=.20, sg=1., e=(-.63, -.18, 1.12), bg=.94, om=(3, 3),
                             pE=(.30, -.08, 0, 0, 16, 0), kn=(2, 3))),
                  (.46, dict(c=(30, -2, 0), o=(10, 0, 2), m=6, pa=(.75, .75), s=(.70, .26, 1.12), dE=.24, bg=1.02)), (.7, GUARDA)], .7, t)


TONTO = dict(hq=(0, .05, .22), q=(14, 0, 0), c=(32, 0, 0), o=(27, 0, 0), m=9, e=(-.52, .08, 1.02), eo=(dirv(-5, -62), (0, -.6, -1)), s=(.60, .10, .96), dE=.28, sb=(-5, 4), pa=(.32, .46), orl=(14, 12, 0, 0), sn=(-.3, -.95, 0))
def atordoado(t):
    """Tonto: escorado no porrete, a cabeça dando voltas, um olho mais fechado que o outro, o queixo caído."""
    T = 2.4
    def tonto(v, t):
        c, s = onda(t, T, .25), onda(t, T); v['o'] = v['o'] + V(9 * c, 15 * s, 9 * c); v['c'] = v['c'] + V(5 * c, 7.5 * s, 3 * c); v['q'] = v['q'] + V(2.5 * c, 3 * s, 0); v['hq'] = v['hq'] + V(.075 * s, .04 * c, .015 * onda(t, T / 2))
        v['m'] = v['m'] + 4 * onda(t, T / 2); v['kn'] = v['kn'] + V(5 * s, -5 * s)
        v['pa'] = v['pa'] + V(.12 * s, -.14 * c); v['sb'] = v['sb'] + V(3 * s, 0); v['orl'] = v['orl'] + V(4 * c, -4 * s, 0, 0); v['s'] = v['s'] + V(.055 * s + .015, .05 * c, 0); v['bg'] = v['bg'] + .02 * onda(t, T / 2, .2)
    return monta([(0, TONTO), (1.2, TONTO)], T, t, True, tonto)


# sentado no chão de pernas abertas, joelhos deitados para fora ('kb' os leva para baixo: coxas, canelas e pés se apoiam no chão), os pés onde estavam quando ele estava de pé; o porrete deitado à direita.
# Senta-se nas nádegas ('na'): elas ficam com a bacia, achatadas pelo peso, em vez de subir com as coxas. Assim a junta do quadril fica a uns 25 cm do chão e, por trás, veem-se o
# cinto e o quadril, e não um tronco cortado rente ao chão. O tronco pousa para a esquerda: o ombro cai, o cotovelo descansa no joelho e a mão na canela.
# A aba de trás da tanga continua presa à bainha do saiote e se deita no chão para trás dele ('tr'), em vez de passar por baixo.
SENTADO = dict(hq=(0, -.52, .975), q=(-4, 2, 0), c=(46, 9, -4), o=(41, 9, 8), m=1, pE=(.34, -.04, .02, 0, 50, 70), pD=(.36, -.16, .02, 0, 54, 70), kn=(60, 60), kb=1.15,
               e=(-.83, -.56, .28), eo=(dirv(-20, -40), (0, -.2, -1)), ep=(-1, -.6, .2), s=(.55, -.36, .40), sn=(0, -.30, -.95), sd=(0, 0, 0), sp=(.7, -.8, -.8), dE=.5, om=(-14, -6),
               pa=(0, 0), orl=(13, 15, 0, 0), sb=(2, 2), tm=1., tF=56., tT=45., tf2=22., tt2=0., tr=1., na=1., nq=(-20, 0, 0), nz=(.04, 0, 0), ne=(1.30, 1.15, .62))
def dormir(t):
    """Dorme sentado: puxa o ar de 0 a 2,2 s (o tronco se ergue, a barriga enche) e solta roncando de 2,6 a 4,6 s."""
    T = 5.2
    def ronco(v, t):
        a = suave(2.62, 2.9, t) * (1 - suave(4.25, 4.6, t)); v['m'] = v['m'] + (6.5 + 1.3 * math.sin(2 * math.pi * 8 * t)) * a; v['bg'] = v['bg'] + .008 * math.sin(2 * math.pi * 8 * t) * a
        b = pulso(t, 3.5, .26) - .4 * pulso(t, 3.76, .22); v['orl'] = v['orl'] + V(-11 * b, 0, 6 * b, 0); d = pulso(t, .7, 1.1); v['o'] = v['o'] + V(-2.5 * d, 0, 1.5 * d)
    cheio = dict(c=(39, 9, -4), bg=1.10, om=(-7, 1), o=(34, 9, 8), hq=(0, -.52, .969), e=(-.83, -.56, .295), s=(.55, -.36, .405))
    return monta([(0, SENTADO), (2.2, cheio), (2.6, cheio), (4.6, SENTADO)], T, t, True, ronco)


def despertar(t):
    """Acorda de susto: a cabeça salta, os olhos abrem; rola para cima dos pés, empurra o joelho com a mão esquerda, se escora no porrete e se põe de pé, sacudindo o sono.
    É pesado: tira o traseiro do chão de 0,14 a 0,66 s (os pés se plantam antes, em 0,5 s) e do agachado ao de pé leva de 0,94 a 1,66 s, sem parar no meio
    (as chaves que só mexem pé ou mão são leves). O quadril sobe sempre a menos de 1 m/s."""
    T = 2.0
    def sacode(v, t): a = suave(1.54, 1.62, t) * (1 - suave(1.78, 1.95, t)); v['o'] = v['o'] + V(0, 3 * math.sin(2 * math.pi * 5 * (t - 1.54)) * a, 9 * math.sin(2 * math.pi * 5 * (t - 1.54)) * a)
    return monta([(0, SENTADO), (.14, dict(o=(17, 4, 3), c=(40, 6, -3), pa=(1, 1), sb=(-12, -12), orl=(-10, -10, 0, 0), m=7, om=(6, 6))),
                  (.32, so(pE=(.32, -.06, .06, 0, 40, 36), pD=(.345, -.19, .06, 0, 44, 36), s=(.54, -.21, .59), sp=(1, -.5, .2))), (.50, so(pE=(.30, -.08, 0, 0, 30, 0), pD=(.33, -.22, 0, 0, 34, 0))),
                  (.66, dict(hq=(0, -.36, .80), q=(4, 0, 0), c=(50, 0, 0), o=(10, 0, 0), m=4, sb=(4, 4), pE=(.30, -.08, 0, 0, 30, 0), pD=(.33, -.22, 0, 0, 34, 0), kn=(26, 26), kb=0., e=(-.93, -.30, .78), eo=(dirv(-12, -62), (0, -.5, -1)),
                             s=(.64, -.12, .755), sn=(-.3, -.5, -.8), sd=(.5, .3, -.8), dE=.34, tm=.6, tF=60., tT=45., tr=1., om=(3, 3), na=.4, nq=(0, 0, 0), nz=(0, 0, 0), ne=(1, 1, 1))),
                  (.80, so(s=(.64, .045, .745))),
                  (.94, dict(hq=(0, -.05, .60), q=(30, 0, 0), c=(34, 0, 0), o=(4, 0, 0), kn=(22, 22), e=(-.70, -.10, .94), s=(.65, .15, .705), tm=0., tr=0., na=0., sb=(9, 9), m=8, orl=(0, 0, 6, 6))),
                  (1.06, so(s=(.58, .218, .73))), (1.18, so(s=(.63, .17, .94), sd=(0, 0, 0), sn=(-.45, -.9, 0), dE=.4)),
                  (1.42, dict(hq=(0, 0, .22), q=(14, 0, -3), c=(24, 0, 2), e=(-.60, -.20, 1.05), s=(.62, 0, 1.02), sn=(-.45, -.9, 0), kn=(4, 4), pE=(.30, -.08, 0, 0, 16, 0), pD=(.33, -.22, 0, 0, 24, 0), sp=(.7, -1, 0), ep=(-.7, -1, 0), m=4, dE=.4, om=(0, 0))),
                  (1.66, dict(hq=(0, 0, .085), c=(16, 0, 3), o=(1, 0, 0), kn=(0, 0), m=2, sb=(5, 5), orl=(0, 0, 0, 0), e=(-.59, -.21, 1.20), s=(.60, -.03, 1.10))), (2.0, GUARDA)], T, t, False, sacode)


def morrer(t):
    """Cambaleia para trás, larga o porrete (cai em 1,3 s), os joelhos cedem, senta com tudo (o traseiro bate no chão em 1,7 s, a 3 m/s) e desaba de costas: o corpo bate no chão em 2,15 s.
    Nada para no meio: as chaves que só mexem um pé, uma mão ou o porrete solto são leves, e as duas quedas chegam ao chão acelerando.
    Fica de barriga para cima, um pouco virado para o lado esquerdo: os cristais do ombro direito não entram no chão. O tronco se arqueia por cima da corcunda ('c' de -32), e assim
    ombros, traseiro e cabeça pousam juntos: reto, a corcunda deixava o pescoço no alto, e a cabeça só chegava ao chão dobrada 74 graus para trás (de cima, um tubo com o rosto do avesso).
    O chão empurra os ombros para a frente ('of') e os braços caem moles, de cotovelo no chão. A cabeça vem atrasada, bate um instante depois do corpo, quica pouco e assenta tombada
    para a esquerda, com o rosto à vista de quem está aos pés dele. Nada fica mais de 1 cm abaixo do chão."""
    T = 3.2
    de_costas = dict(hq=(0, -1.02, 1.087), q=(-74, 8, 0), c=(-32, 0, 0), of=(40, 26), fx=1., pE=(.36, -.03, -.04, -62, 34, 0), pD=(.37, -.20, -.04, -58, 44, 0), kn=(18, 26),
                     s=(.95, -1.34, .212), sn=(.1, -.2, 1), sd=(0, 0, 0), sp=(.6, -.3, -1), dE=.35, h=(-.93, -1.32, .245), hn=(-.1, -.2, 1), hd=(0, 0, 0), ep=(-.6, -.3, -1),
                     tm=1., tF=-16., tf2=38., tT=25., tr=0., pa=(.1, .08), m=13, orl=(10, 12, 0, 0), sb=(-4, -4), bg=1.02)
    return monta([(0, {}), (.12, dict(hq=(0, -.06, .10), q=(2, 0, -4), c=(4, 5, 12), o=(-22, 8, -10), m=22, pa=(.1, .1), sb=(-12, -12), orl=(0, 0, 25, 25), s=(.88, .10, 1.56), sn=(-.2, .6, -.8), dE=.1)),
                  (.26, so(e=(-.74, -.06, 1.30), eo=(dirv(-25, -12), (0, -.3, -1)))), (.30, so(pD=(.34, -.40, .08, 6, 26, 0))),
                  (.50, dict(hq=(-.02, -.22, .14), q=(-4, 0, -6), c=(8, -4, -6), o=(-10, -6, 6), pa=(.5, .4), m=14, sb=(-6, -8), orl=(6, 8, 6, 6), pD=(.34, -.55, 0, 0, 28, 0), s=(.92, -.05, 1.34), sn=(0, 0, -1), dE=.2, e=(-.72, -.14, 1.22), eo=(dirv(-20, -14), (0, -.2, -1)))),
                  (.70, so(pE=(.30, -.22, .07, 4, 17, 0))),
                  (.90, dict(hq=(0, -.26, .18), q=(4, 0, -4), c=(18, 2, -2), o=(14, 4, 0), pa=(.3, .25), m=10, pE=(.30, -.34, 0, 0, 18, 0), s=(.74, -.14, 1.10), sn=(-.5, -.8, 0), dE=.3, e=(-.70, -.30, 1.16), eo=(dirv(-14, -28), (0, -.4, -1)))),
                  (1.08, so(e=(-.70, -.30, 1.10), dD=1., sol=0., h=(-.70, -.30, 1.10), hd=(0, 0, 0), hn=(1, 0, 0))),
                  (1.30, dict(hq=(0, -.46, .44), q=(-12, 0, 0), c=(10, 0, 0), o=(9, 0, 0), m=16, pa=(.2, .2), dD=.15, sol=1., e=(-.82, -.06, .40), eo=(dirv(-30, -14), (.3, -.3, -1)), h=(-.66, -.42, .98), hn=(1, 0, 0),
                              s=(.66, -.30, 1.02), ep=(-.9, -.6, -.3))),
                  (1.44, so(tr=0.)), (1.46, so(e=(-.90, .04, .16), eo=(dirv(-36, -3), (.3, -.3, -1)))), (1.54, so(e=(-.90, .05, .21))), (1.56, so(hq=(0, -.68, .66))), (1.62, so(tr=1.)), (1.64, so(e=(-.91, .06, .16), h=(-.64, -.56, .92), s=(.64, -.46, .96))),
                  (1.74, dict(hq=(0, -.95, 1.09), q=(-30, 0, 0), c=(14, 0, 0), o=(-4, 0, 0), pE=(.33, -.30, 0, -24, 22, 0), pD=(.35, -.50, 0, -20, 30, 0), kn=(10, 14), s=(.74, -.72, .84), sn=(.2, -.2, -1), dE=.25, h=(-.64, -.50, .98), hn=(-.3, .1, -1),
                              tm=1., tF=40., tT=45., tr=1., m=18, pa=(.15, .15), bg=1.06)),
                  (1.90, so(o=(-30, 0, -5), fx=0.)), (1.94, so(tr=1.)), (2.00, so(pE=(.35, -.12, .05, -40, 30, 0), pD=(.36, -.30, .13, -46, 38, 0), s=(.94, -1.22, .46), h=(-.80, -1.02, .74), sp=(1, -.2, .2), ep=(-1, -.2, .3))), (2.09, so(q=(-70, 9, 0))),
                  (2.18, dict(o=(-98, 3, -14), **de_costas)), (2.25, so(o=(-140, 10, -33))), (2.32, so(hq=(0, -1.02, 1.062), c=(-25, 0, 0), s=(.95, -1.34, .25), h=(-.93, -1.32, .27))), (2.36, so(o=(-121, 7, -27))),
                  (2.52, dict(o=(-133, 8, -31), **de_costas)),
                  (2.9, dict(o=(-136, 9, -32), bg=.965, m=11, pa=(0, 0), orl=(14, 15, 0, 0))), (3.2, {})], T, t)


CLIPES = dict(parado=(parado, T_PARADO, True), cocar=(cocar, 4.6, False), andar=(andar, T_ANDAR, True), correr=(correr, T_CORRER, True), notar=(notar, 2.4, False), despertar=(despertar, 2.0, False),
              aticar=(aticar, 5.0, False), provocar=(provocar, 2.4, False), ataque_1=(ataque_1, 2.6, False),
              ataque_2=(ataque_2, 2.3, False), ferido=(ferido, .7, False), atordoado=(atordoado, 2.4, True), dormir=(dormir, 5.2, True), morrer=(morrer, 3.2, False))
ESCALA = ('palpebra_E', 'palpebra_D', 'barriga', 'tanga_T2', 'nadega_E', 'nadega_D'); SOLTO = ('raiz', 'quadril', 'arma', 'tanga_T1', 'tanga_F1', 'nadega_E', 'nadega_D')


# ------------------------------------------------------------------ medida
def pele(P, W, R, X, esc):
    M = np.stack([R[b] @ ESC(b, esc) for b in OSSOS]); t = np.stack([X[b] - M[j] @ B[b][0] for j, b in enumerate(OSSOS)])
    return np.einsum('vab,vb->va', np.einsum('vj,jab->vab', W, M), P) + W @ t


def prepara_medida():
    D = DADOS; Pc, Wc, Tc = D['troll_lod']; Pp, Wp, Tp = D['troll_pecas_lod']; soma = lambda W, ns: sum(W[:, IX[n]] for n in ns)
    dd = lambda L: [f'{d}{k}{L}' for d in ('polegar',) + DEDOS for k in (1, 2, 3)]; mao = {L: ['mao' + L] + dd(L) for L in ('_E', '_D')}; ante = {L: mao[L] + ['antebraco' + L, 'antebraco_t' + L] for L in mao}
    braco = {L: ante[L] + ['braco' + L, 'braco_t' + L] for L in mao}; perna = {L: ['coxa' + L, 'canela' + L, 'pe' + L, 'dedosp' + L, 'nadega' + L] for L in mao}; tanga = ['tanga_F1', 'tanga_F2', 'tanga_T1', 'tanga_T2']
    cab = ['pescoco', 'cabeca', 'mandibula', 'orelha_E', 'orelha_D', 'sobrancelha_E', 'sobrancelha_D', 'palpebra_E', 'palpebra_D']
    pts = lambda m, k=260: np.where(m)[0][::max(1, int(m.sum()) // k)]
    virt = {'c': [], 'p': []}; nv = {'c': len(Pc), 'p': len(Pp)}; reais = D['reais'] = {}
    def tampa(tris, k):
        """Fecha as bocas de um pedaço da malha com um leque por contorno aberto: só assim contar paredes diz quem está dentro."""
        ar = {}
        for a, b, c in tris.tolist():
            for u, w in ((a, b), (b, c), (c, a)): ar[(min(u, w), max(u, w))] = ar.get((min(u, w), max(u, w)), 0) + 1
        viz = {}
        for (u, w), q in ar.items():
            if q == 1: viz.setdefault(u, []).append(w); viz.setdefault(w, []).append(u)
        novos = []; visto = set()
        for s0 in viz:
            if s0 in visto: continue
            comp = []; pilha = [s0]; visto.add(s0)
            while pilha:
                u = pilha.pop(); comp.append(u)
                for w in viz[u]:
                    if w not in visto: visto.add(w); pilha.append(w)
            c = nv[k] + len(virt[k]); virt[k].append(np.array(comp)); cs = set(comp); novos += [(u, w, c) for (u, w), q in ar.items() if q == 1 and u in cs]
        o = np.vstack([tris, np.array(novos, int).reshape(-1, 3)]) if novos else tris; reais[id(o)] = len(tris); return o
    alvo = lambda fora: tampa(Tc[(soma(Wc, fora)[Tc] < .25).all(1)], 'c')
    clube = Wp[:, IX['arma']] > .5
    D['testes'] = [('porrete no corpo', 'p', pts(clube, 420), 'c', alvo(mao['_D'])),
                   ('mão esq. no corpo', 'c', pts(soma(Wc, ante['_E']) > .6), 'c', alvo(braco['_E'])), ('mão dir. no corpo', 'c', pts(soma(Wc, ante['_D']) > .6), 'c', alvo(braco['_D'])),
                   ('mão esq. no porrete', 'c', pts(soma(Wc, ante['_E']) > .6), 'p', tampa(Tp[clube[Tp].all(1)], 'p')),
                   ('perna esq. no resto', 'c', pts(soma(Wc, perna['_E'][1:]) > .6), 'c', alvo(perna['_E'] + tanga)), ('perna dir. no resto', 'c', pts(soma(Wc, perna['_D'][1:]) > .6), 'c', alvo(perna['_D'] + tanga)),
                   ('rosto no tronco', 'c', pts(soma(Wc, ['cabeca', 'mandibula']) > .7), 'c', alvo(cab)), ('coxas no tronco', 'c', pts(soma(Wc, ['coxa_E', 'coxa_D']) > .7), 'c', alvo(perna['_E'] + perna['_D'] + tanga + ['quadril']))]
    cris = soma(Wp, ['ombro_D', 'braco_D', 'braco_t_D', 'torax']) > .6; cara = [c for c in cab if c != 'pescoco']; cabeca_t = Tc[(soma(Wc, cara)[Tc] > .6).all(1)]
    D['testes'].append(('cristais na cabeça', 'p', pts(cris, 500), 'c', tampa(cabeca_t, 'c')))
    D['cruzam'] = [('cristais cruzam a cabeça', 'p', Tp[cris[Tp].all(1)], 'c', cabeca_t), ('porrete cruza o corpo', 'p', Tp[clube[Tp].all(1)], 'c', Tc[(soma(Wc, mao['_D'])[Tc] < .25).all(1)])]
    D['dono'] = {'c': [OSSOS[i] for i in Wc.argmax(1)], 'p': [OSSOS[i] for i in Wp.argmax(1)]}; D['virt'] = virt
    print('[tro] medida: bocas fechadas', {k: [len(l) for l in virt[k]] for k in virt})


VE = os.environ.get('TRO_VE', '')                                      # TRO_VE=mão: escreve, quadro a quadro, as travessias cujo nome tem esse pedaço
RAIOS = [Vector(unit(d)) for d in ((.93, .21, .30), (-.9, .25, .33), (-.15, -.96, .24), (.2, .95, .22), (.12, .18, -.97))]
def dentro(bv, q):
    """O ponto está dentro da malha? Conta as paredes que cinco raios atravessam; vale a maioria (a malha tem bocas abertas)."""
    n = 0
    for d in RAIOS:
        o = Vector(q); k = 0
        for _ in range(16):
            loc = bv.ray_cast(o, d)[0]
            if loc is None: break
            k += 1; o = loc + d * 1e-4
        n += k % 2
    return n >= 3


MARGEM = .004
def cede_cabeca(poses, laco, nome=''):
    """O rosto não entra no ombro, no braço nem no peito: a cabeça cede, girando no pescoço, só o que falta para sair, como cede a de
    quem leva o ombro ao queixo. Roda depois de tudo, com a pele de verdade; entra e sai aos poucos e respeita os limites do pescoço."""
    D = DADOS
    if 'testes' not in D: prepara_medida()
    assert B['pescoco'][2] == 'torax' and B['cabeca'][2] == 'pescoco'
    Pc, Wc, _ = D['troll_lod']; _, _, idx, _, tris = next(x for x in D['testes'] if x[0] == 'rosto no tronco'); reais = D['reais'][id(tris)]; n = len(poses) - (1 if laco else 0); W = np.zeros((n, 3)); sobra = []
    for i in range(n):
        p = poses[i]; R, X = p.fk(); Vc = pele(Pc, Wc, R, X, p.esc); bv = BVHTree.FromPolygons(np.vstack([Vc] + [Vc[l].mean(0)[None] for l in D['virt']['c']]).tolist(), tris.tolist()); c = X['pescoco']; Q0 = Vc[idx] - c; w = np.zeros(3)
        for _ in range(14):                                            # quem está mais fundo manda mais (peso ao quadrado); para quando o pior fica a menos de 1 mm
            a = float(np.linalg.norm(w)); Q = c + (Q0 @ rot(w, math.degrees(a)).T if a > 1e-9 else Q0); soma = np.zeros(3); peso = 0.; pior = 0.
            for q in Q:
                loc, nor, tri, dist = bv.find_nearest(Vector(q), .30)
                if loc is None or tri >= reais or dist < 1e-6: continue
                den = dentro(bv, q); falta = dist + MARGEM if den else MARGEM - dist
                if falta <= 0: continue
                d = (np.array(loc) - q) / dist * (falta if den else -falta); r = q - c; soma += np.cross(r, d) / float(r @ r) * falta * falta; peso += falta * falta; pior = max(pior, falta)
            if pior < .001: break
            w = w + soma / peso
        W[i] = w; sobra.append(pior)
    if n > 8:                                                          # começa antes e demora a voltar (um desvio, não um tranco), sem nunca ceder menos do que precisa
        nor = np.linalg.norm(W, axis=1); viz = lambda i: [(i + d) % n if laco else min(max(i + d, 0), n - 1) for d in range(-4, 5)]
        Dl = np.stack([W[max(viz(i), key=lambda j: nor[j])] for i in range(n)]); k = np.array([1, 2, 3, 4, 3, 2, 1], float) / 16
        borda = (lambda a: np.concatenate([a[-3:], a, a[:3]])) if laco else (lambda a: np.concatenate([a[:1]] * 3 + [a] + [a[-1:]] * 3)); W = np.stack([np.convolve(borda(Dl[:, j]), k, 'valid') for j in range(3)], 1)
    for i in range(n):
        a = math.degrees(float(np.linalg.norm(W[i]))); p = poses[i]; p.dbg['cabeca'] = a
        if a < 1e-3: continue
        R, X = p.fk(); T = R['torax']; p.r['pescoco'], p.r['cabeca'] = pescoco(T.T @ rot(W[i], a) @ T @ p.r['pescoco'] @ p.r['cabeca'], float(p.v['fx'])); MED['cabeca'] = max(MED.get('cabeca', 0), a)
    if laco: poses[n].r['pescoco'] = poses[0].r['pescoco']; poses[n].r['cabeca'] = poses[0].r['cabeca']; poses[n].dbg['cabeca'] = poses[0].dbg['cabeca']
    if max(sobra) > .006: i = int(np.argmax(sobra)); print(f"[tro]   {nome + ': ' if nome else ''}a cabeça não conseguiu sair de todo: faltaram {max(sobra) * 100:.1f} cm em {i / FPS:.2f} s")


def mede(nome, poses, T):
    D = DADOS; res = {t[0]: (0., 0., '', 0) for t in D['testes']}; chao = (9., 0., ''); n = len(poses) - 1; cruz = {}
    for i in range(0, n + 1, 2):
        p = poses[i]; R, X = p.fk(); Vv = {'c': pele(*D['troll_lod'][:2], R, X, p.esc), 'p': pele(*D['troll_pecas_lod'][:2], R, X, p.esc)}; tempo = i / FPS
        for k in 'cp':
            j = int(Vv[k][:, 2].argmin())
            if Vv[k][j, 2] < chao[0]: chao = (float(Vv[k][j, 2]), tempo, D['dono'][k][j])
        Vv = {k: np.vstack([Vv[k]] + [Vv[k][l].mean(0)[None] for l in D['virt'][k]]) for k in 'cp'}; arvores = {}; linha = []
        for nome_t, km, idx, ka, tris in D['testes']:
            if not len(tris) or not len(idx): continue
            ch = (ka, id(tris))
            if ch not in arvores: arvores[ch] = BVHTree.FromPolygons(Vv[ka].tolist(), tris.tolist())
            bv = arvores[ch]; pior = 0.; onde = ''; quantos = 0; quem = {}
            for jv, q in zip(idx, Vv[km][idx]):
                loc, nor, tri, dist = bv.find_nearest(Vector(q))
                if loc is not None and dist > .012 and tri < D['reais'].get(id(tris), 1 << 30) and dentro(bv, q):
                    quantos += 1; quem[D['dono'][km][jv]] = max(quem.get(D['dono'][km][jv], 0), round(dist * 100, 1))
                    if dist > pior: pior = dist; onde = D['dono'][ka][tris[tri][0]]
            if pior > res[nome_t][0]: res[nome_t] = (pior, tempo, onde, quantos)
            if quantos and VE and VE in nome_t: linha.append(f"{nome_t} {pior * 100:.1f} cm {onde} {quantos} {quem}")
        for nome_t, km, ta, ka, tb in D['cruzam']:
            if not len(ta) or not len(tb): continue
            pares = BVHTree.FromPolygons(Vv[km].tolist(), ta.tolist()).overlap(BVHTree.FromPolygons(Vv[ka].tolist(), tb.tolist()))
            if len(pares) > cruz.get(nome_t, (0,))[0]: cruz[nome_t] = (len(pares), tempo, D['dono'][ka][tb[pares[0][1]][0]])
            if pares and VE and VE in nome_t: linha.append(f"{nome_t} {len(pares)} pares {sorted(set(D['dono'][ka][tb[b][0]] for a, b in pares))}")
        if linha: print(f"[tro]     {tempo:.2f} s: " + '; '.join(linha))
    print(f"[tro]   chão: ponto mais baixo {chao[0] * 100:+.1f} cm em {chao[1]:.2f} s ({chao[2]})")
    for k, (d, tempo, onde, q) in res.items():
        if d > .012: print(f"[tro]   {k}: {d * 100:.1f} cm em {tempo:.2f} s ({onde}; {q} pontos)")
    for k, (q, tempo, onde) in cruz.items(): print(f"[tro]   {k}: {q} pares de triângulos em {tempo:.2f} s ({onde})")


def grava(ro, nome, f, T, laco, medir):
    """Calcula o clipe inteiro e escreve as curvas de uma vez (bem mais rápido que inserir chave por chave)."""
    n = int(round(T * FPS)); MED.clear(); ANCORA.clear()
    if nome in ('cocar', 'ferido'): ANCORA.update(DADOS['barriga'])
    poses = [f(min(i / FPS, T)) for i in range(n + 1)]; secundario(poses, laco)
    if not os.environ.get('TRO_SEM_CEDE'): cede_cabeca(poses, laco, nome)
    Q = np.zeros((n + 1, len(OSSOS), 4)); D = {b: np.zeros((n + 1, 3)) for b in SOLTO}; S = {b: np.ones((n + 1, 3)) for b in ESCALA}; e = EIXO['_D']; pz = []; az = []
    for i, p in enumerate(poses):
        for j, b in enumerate(OSSOS):
            q = np.array(quat(REST[b].T @ p.r.get(b, I3) @ REST[b]))
            if i and q @ Q[i - 1, j] < 0: q = -q
            Q[i, j] = q
        for b in SOLTO:
            if b in p.t: D[b][i] = REST[b].T @ p.t[b]
        for b in ESCALA: S[b][i] = p.esc.get(b, (1, 1, 1))
        R, X = p.fk(); d = R['arma'] @ e['ao_longo']; pz.append(float((DADOS['casco'] @ R['arma'].T)[:, 2].min() + X['arma'][2])); az.append(math.degrees(math.atan2(d[0], -d[1])))
    ac = bpy.data.actions.new('troll_' + nome); ac.use_fake_user = True; ro.animation_data.action = ac; fr = np.arange(n + 1, dtype=float)
    def linha(cam, k, y, g):
        c = ac.fcurves.new(cam, index=k, action_group=g); c.keyframe_points.add(n + 1); c.keyframe_points.foreach_set('co', np.stack([fr, y], 1).ravel()); c.keyframe_points.foreach_set('interpolation', [1] * (n + 1)); c.update()
    for j, b in enumerate(OSSOS):
        for k in range(4): linha(f'pose.bones["{b}"].rotation_quaternion', k, Q[:, j, k], b)
        if b in D:
            for k in range(3): linha(f'pose.bones["{b}"].location', k, D[b][:, k], b)
        if b in S:
            for k in range(3): linha(f'pose.bones["{b}"].scale', k, S[b][:, k], b)
    alto = int(np.argmax(pz)); toca = next((i / FPS for i in range(alto, n + 1) if pz[i] < .004), None); frente = next((i / FPS for i in range(1, n + 1) if az[i - 1] < 0 <= az[i] and abs(az[i] - az[i - 1]) < 90), None)
    def m(*ks):
        o = []
        for k in ks:
            if k not in MED: continue
            i = max(range(n + 1), key=lambda i: poses[i].dbg.get(k, -1)); x = poses[i].dbg.get(k); o.append((f"{k} {MED[k]:.2f}" if MED[k] < 10 else f"{k} {MED[k]:.0f}") + (f"@{i / FPS:.2f}" if x is not None else ''))
        return ' '.join(o)
    print(f"[tro] {nome}: porrete sobe a {max(pz):.2f} m e volta ao chão {'em %.2f s' % toca if toca is not None else 'nunca'}, cruza a frente {'em %.2f s' % frente if frente is not None else 'nunca'}; "
          + m('alcance_E', 'alcance_D', 'perna_E', 'perna_D', 'punho_E', 'punho_D', 'cede', 'cabeca', 'barriga', 'instavel_porrete', 'instavel_mao_E', 'instavel_mao_D', 'instavel'))
    if nome.startswith('ataque'):
        for tc in (1.0, 1.033, 1.067): R, X = poses[int(round(tc * FPS))].fk(); q = X['ponta']; print(f"[tro]   ponta em {tc:.2f} s: {-q[1]:.2f} m à frente, {q[0]:+.2f} m à esquerda, {q[2]:.2f} m de altura")
    if medir: mede(nome, poses, T)
    if os.environ.get('TRO_PZ'):                                      # por quadro: altura do porrete (cm), alcance e punho de cada braço
        for i in range(0, n + 1, int(os.environ['TRO_PZ'])): d = poses[i].dbg; print(f"[q] {i / FPS:.2f} chão {pz[i] * 100:5.1f}  D alc {d['alcance_D']:.2f} punho {d['punho_D']:3.0f} cede {d.get('cede', 0):2.0f} cabeça {d.get('cabeca', 0):4.1f}  E alc {d['alcance_E']:.2f} punho {d['punho_E']:3.0f}  pernas {d['perna_E']:.2f} {d['perna_D']:.2f}")
    return ac, n


def carrega(ro):
    REST.update({b.name: np.array(b.matrix_local.to_3x3()) for b in ro.data.bones})
    B.update(sorted(((b.name, (np.array(b.head_local), np.array(b.tail_local), b.parent.name if b.parent else None)) for b in ro.data.bones), key=lambda kv: len(ro.data.bones[kv[0]].parent_recursive)))
    OSSOS[:] = list(B); IX.update({b: i for i, b in enumerate(OSSOS)})
    for L, d in ro['eixos'].to_dict().items(): EIXO[L] = {a: np.array(v) for a, v in d.items()}
    def malha(nome):
        o = bpy.data.objects[nome]; me = o.data; n = len(me.vertices); P = np.zeros(n * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3); nomes = [g.name for g in o.vertex_groups]; W = np.zeros((n, len(OSSOS)))
        for v in me.vertices:
            for g in v.groups:
                if nomes[g.group] in IX: W[v.index, IX[nomes[g.group]]] = g.weight
        W /= np.maximum(W.sum(1, keepdims=True), 1e-9); me.calc_loop_triangles(); return P, W, np.array([t.vertices[:] for t in me.loop_triangles])
    for nome in ('troll_lod', 'troll_pecas_lod', 'troll_pecas'): DADOS[nome] = malha('troll_medida' if nome == 'troll_lod' and 'troll_medida' in bpy.data.objects else nome)        # a medida tem a sua malha rala, sem os versos
    P, W, _ = DADOS['troll_lod']; k = (np.abs(P[:, 0]) < .13) & (P[:, 1] > .30) & (P[:, 2] > 1.19) & (P[:, 2] < 1.285); DADOS['cinto'] = (P[k], W[k])       # a barra de baixo do cinto, atrás: dela pende a aba quando ele se senta
    # casco do porrete, em volta da pegada: é o que pode tocar o chão
    P, W, _ = DADOS['troll_pecas']; bm = bmesh.new()
    for q in P[W[:, IX['arma']] > .5]: bm.verts.new(q)
    r = bmesh.ops.convex_hull(bm, input=bm.verts); DADOS['casco'] = np.array([g.co[:] for g in r['geom'] if isinstance(g, bmesh.types.BMVert)]) - EIXO['_D']['centro']; bm.free()
    # ponto da barriga que a mão esquerda coça: achado na pele, de frente
    o = bpy.data.objects['troll']; me = o.data; me.calc_loop_triangles(); n = len(me.vertices); P = np.zeros(n * 3); me.vertices.foreach_get('co', P)
    bv = BVHTree.FromPolygons(P.reshape(-1, 3).tolist(), [t.vertices[:] for t in me.loop_triangles]); loc, nor, _, _ = bv.ray_cast(Vector((.13, -2, 1.56)), Vector((0, 1, 0)))
    nor = np.array(nor) * (1 if nor[1] < 0 else -1); DADOS['barriga'] = dict(osso='barriga', p=np.array(loc), n=nor, u=unit(np.cross(nor, V(1, 0, 0))), folga=float(os.environ.get('TRO_PALMA', -.022)))
    # a faixa que prende cada aba à bainha do saiote, gravada pelo rig: os pontos dela, os pesos de antes da aba (para onde a bainha e as coxas os levam) e quanto cada um conta
    if 'faixas' not in ro.keys(): raise SystemExit('[tro] este troll.blend é de um rig antigo, sem a faixa das abas: rode bash Tools/Troll/tudo.sh sem --so-anima')
    quantos = {}
    for lado, fz in json.loads(ro['faixas']).items():
        Wf = np.zeros((len(fz['p']), len(OSSOS)))
        for k, w in enumerate(fz['w']):
            for b, x in w.items(): Wf[k, IX[b]] = x
        DADOS['faixa_' + lado] = (np.array(fz['p']), Wf / Wf.sum(1, keepdims=True), np.array(fz['c'])); quantos[lado] = len(fz['p'])
    print('[tro] casco do porrete', len(DADOS['casco']), 'pontos; barriga em', np.round(loc, 3), 'normal', np.round(nor, 2), '; dedos passam da palma', [round(queda('_E', k), 3) for k in (0, .3, .45, .6, .75)], '; faixas das abas', quantos)


if __name__ == '__main__':
    ro = bpy.data.objects['troll_rig']; carrega(ro)
    arg = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; quais = [a for a in arg if a in CLIPES]; sc = bpy.context.scene; sc.render.fps = FPS; ro.animation_data_create(); medir = '--mede' in arg
    if medir: prepara_medida()
    for b in ro.pose.bones: b.rotation_mode = 'QUATERNION'
    acoes = {nome: grava(ro, nome, f, T, laco, medir) for nome, (f, T, laco) in CLIPES.items() if not quais or nome in quais}
    if not quais or '--salva' in arg: bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'troll_anim.blend' if not quais else 'troll_anim_' + quais[0] + '.blend'))
    if '--sem-fbx' not in arg:
        comum = dict(use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False)
        def sel(*x):
            bpy.ops.object.select_all(action='DESELECT')
            for y in x: y.hide_set(False); y.hide_viewport = False; y.hide_render = False; y.select_set(True)
            bpy.context.view_layer.objects.active = x[0]
        os.makedirs(os.path.join(JOGO, 'Animacoes'), exist_ok=True)
        if not quais or 'parado' in quais:
            ro.animation_data.action = None
            for b in ro.pose.bones: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0); b.scale = (1, 1, 1)
            sel(ro, *[bpy.data.objects[x] for x in ('troll', 'troll_lod', 'troll_pecas', 'troll_pecas_lod')])
            bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'troll.fbx'), bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', colors_type='LINEAR', **comum)
            import shutil
            for x in ('cor', 'pecas'): shutil.copy(os.path.join(OUT, f'troll_{x}.png'), os.path.join(JOGO, f'troll_{x}.png'))
        sel(ro)
        for nome, (ac, n) in acoes.items():
            ro.animation_data.action = ac; sc.frame_start = 0; sc.frame_end = n
            bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'Animacoes', f'troll_{nome}.fbx'), bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0., bake_anim_step=1., object_types={'ARMATURE'}, colors_type='NONE', **comum)
    print('[tro] clipes', len(acoes))
