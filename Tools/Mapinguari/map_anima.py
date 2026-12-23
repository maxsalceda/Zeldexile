"""Animações do Mapinguari, escritas à mão como quadros-chave (posições de pés, quadril, espada e escudo) e resolvidas
por IK. Cada canal corre com um pequeno atraso próprio: o quadril puxa, o tronco segue, o braço chega e a lâmina arrasta
por último; é isso que dá o peso. Ele é lento: antecipação longa, golpe rápido, recuperação pesada.
Eixos do modelo: x = esquerda dele, -y = frente, z = cima. Nos quadros, os pontos são (x, f, z), com f para a frente.
Uso: blender -b mapinguari.blend --python map_anima.py [-- clipe...]   -> FBX no jogo e mapinguari_anim.blend
     com nomes de clipes, exporta só esses e não salva o .blend (para rodar em paralelo); '--sem-fbx' não exporta."""
import math, os, sys
import numpy as np
import bpy
from mathutils import Matrix, Vector

AQUI = os.path.dirname(os.path.abspath(__file__)); FPS = 30
OUT = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'mapinguari'))
JOGO = os.environ.get('MAP_JOGO') or os.path.abspath(os.path.join(AQUI, '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned'))
DEDOS = ('indicador', 'medio', 'anelar', 'minimo')


def V(*a): return np.array(a, float)
def F(p): return V(p[0], -p[1], p[2])
def unit(v): v = np.asarray(v, float); return v / max(1e-12, np.linalg.norm(v))
def rot(ax, g):
    a = unit(ax); t = math.radians(g); c, s = math.cos(t), math.sin(t); x, y, z = a
    K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]]); return np.eye(3) * c + s * K + (1 - c) * np.outer(a, a)
def E(x=0, y=0, z=0):
    """x>0 inclina para a frente; y>0 tomba para a esquerda dele; z>0 vira para a esquerda dele."""
    return rot(V(0, 0, 1), z) @ rot(V(0, 1, 0), y) @ rot(V(1, 0, 0), x)
def base(d, n): d = unit(d); n = unit(n - d * (n @ d)); return np.stack([d, n, np.cross(d, n)], 1)
def suave(a, b, x): t = min(1., max(0., (x - a) / (b - a))); return t * t * (3 - 2 * t)
def onda(t, per, f=0.): return math.sin(2 * math.pi * (t / per + f))
def quat(R): return Matrix(R.tolist()).to_quaternion()
def mescla(A, Bm, k): return np.array(quat(A).slerp(quat(Bm), min(1., max(0., k))).to_matrix())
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


B = {}; EIXO = {}; MED = {}


class Pose:
    def __init__(s): s.r = {}; s.hip = V(0, 0, 0); s.pes = {}; s.olhar = (0, 0, 0); s.raiz = (np.eye(3), V(0, 0, 0))
    def add(s, osso, R): s.r[osso] = R @ s.r.get(osso, np.eye(3))
    def fk(s):
        R = {}; X = {}
        for n, (h, _, p) in B.items():
            L = s.r.get(n, np.eye(3))
            if p is None: R[n] = L; X[n] = h.copy()
            else: R[n] = R[p] @ L; X[n] = X[p] + R[p] @ (h - B[p][0]) + (s.hip if n == 'quadril' else 0)
        return R, X
    def ik(s, a, b, c, alvo, polo):
        R, X = s.fk(); p = B[a][2]; r1 = B[b][0] - B[a][0]; r2 = B[c][0] - B[b][0]; l1, l2 = np.linalg.norm(r1), np.linalg.norm(r2)
        d = alvo - X[a]; q = np.linalg.norm(d) / (l1 + l2); MED['alcance'] = max(MED.get('alcance', 0), q if a[:3] == 'bra' else 0); MED['perna'] = max(MED.get('perna', 0), q if a[:3] == 'cox' else 0)
        D = min(max(np.linalg.norm(d), abs(l1 - l2) * 1.05 + .02), (l1 + l2) * .9985); d = unit(d); pl = unit(polo - d * (polo @ d)); ca = (l1 * l1 + D * D - l2 * l2) / (2 * l1 * D)
        j = X[a] + d * l1 * ca + pl * l1 * math.sqrt(max(0, 1 - ca * ca)); f = X[a] + d * D; wn = np.cross(j - X[a], f - j); rn = np.cross(r1, r2)
        Ra = base(j - X[a], wn) @ base(r1, rn).T; Rb = base(f - j, wn) @ base(r2, rn).T; s.r[a] = R[p].T @ Ra; s.r[b] = Ra.T @ Rb; return Rb


def torce(R, eixo):
    """Separa a rotação em balanço e torção em torno do eixo: devolve o ângulo da torção em graus."""
    q = quat(R); v = V(q.x, q.y, q.z) @ eixo; g = math.degrees(2 * math.atan2(v, q.w)); return (g + 180) % 360 - 180


def fecha(p, L, k, aperto=(48, 62, 44)):
    """Fecha a mão: k = 0 aberta, 1 em volta do cabo."""
    e = EIXO[L]; ax = np.cross(e['frente'], e['palma'])
    for j, d in enumerate(DEDOS):
        for f, g in enumerate(aperto): p.r[f'{d}{f + 1}{L}'] = rot(ax, g * k * (1 + .05 * j))
    t = B[f'polegar2{L}'][0] - B[f'polegar1{L}'][0]; para = unit(e['palma'] * .75 + e['frente'] * .15 - e['ao_longo'] * .55); at = np.cross(unit(t), para)
    for f, g in enumerate((22, 26, 34)): p.r[f'polegar{f + 1}{L}'] = rot(at, g * k)


def R_esp(d, fio): e = EIXO['_D']; return base(F(d), F(fio)) @ base(e['ao_longo'], e['frente']).T
def horiz(a, el=0.):
    """Lâmina no plano horizontal: a = 0 à frente, negativo à direita dele (-180 atrás), el = graus acima."""
    a, el = math.radians(a), math.radians(el); return ((math.sin(a) * math.cos(el), math.cos(a) * math.cos(el), math.sin(el)), (math.cos(a), -math.sin(a), 0))
def horiz_volta(a, el=0.): d, f = horiz(a, el); return (d, tuple(-x for x in f))
def vert(g, lado=0.):
    """Lâmina no plano vertical: g = 0 para cima, 90 à frente, 180 para baixo, negativo atrás das costas."""
    g, l = math.radians(g), math.radians(lado); return ((math.sin(l) * math.cos(g), math.sin(g), math.cos(g) * math.cos(l)), (-math.sin(l) * math.sin(g), math.cos(g), -math.sin(g) * math.cos(l)))


ATRASO = dict(hq=-.07, q=-.06, c=-.03, pE=-.05, pD=-.05, e=0., eo=.025, s=0., sn=.02, o=.03, m=0.)
GUARDA = dict(hq=(0, -.02, .060), q=(5, 0, -14), c=(7, 0, -4), o=(4, 0, 0), m=2, pE=(.25, .13, 0, 0, 8), pD=(.29, -.20, 0, 0, 26),
              e=(-.60, .24, .86), eo=vert(62, -24), ep=(-1, -.9, -.2), s=(.33, .40, 1.05), sn=(.30, 1, .10), sp=(1, -.35, -.55), dE=1., gz=0., rq=(0, 0, 0), rp=(0, 0, 0))


def monta(chaves, T, t, laco=False, extra=None):
    """Interpola os quadros-chave; cada quadro herda do anterior o que não diz."""
    cheias = []; at = dict(GUARDA)
    for tk, d in chaves: at = {**at, **d}; cheias.append((tk, at))
    if laco: cheias.append((T, cheias[0][1]))
    x = np.array([k for k, _ in cheias]); v = {}
    for c in GUARDA:
        u = t - ATRASO.get(c, 0.); u = u % T if laco else min(max(u, 0), T)
        if t >= T and not laco: u = T
        if c == 'eo':
            if len(cheias) == 1: v[c] = R_esp(*cheias[0][1][c]); continue
            w = curva(u, x, np.arange(len(x), dtype=float), 0); i = min(int(w), len(x) - 2); v[c] = mescla(R_esp(*cheias[i][1][c]), R_esp(*cheias[i + 1][1][c]), w - i)
        else:
            a = [np.atleast_1d(np.array(k[c], float)) for _, k in cheias]
            q = np.array([curva(u, x, np.array([z[j] for z in a]), T if laco and len(x) > 2 else 0) for j in range(len(a[0]))]); v[c] = q if len(q) > 1 else float(q[0])
    if extra: extra(v, t)
    return resolve(v, t)


def resolve(v, t):
    p = Pose(); p.hip = F(v['hq']) * V(1, 1, -1); p.r['quadril'] = E(*v['q']); c = v['c']
    for n, k in (('coluna1', .30), ('coluna2', .34), ('torax', .36)): p.r[n] = E(c[0] * k, c[1] * k, c[2] * k)
    # clavículas: o ombro acompanha a mão que sobe ou vai à frente
    R, X = p.fk(); T = R['torax']
    for L, sg, alvo in (('_E', 1, F(v['s'])), ('_D', -1, F(v['e']))):
        d = T.T @ (alvo - X['braco' + L]) / .73; sobe = np.clip(d[2] + .25, 0, 1.2) * 20; vai = np.clip(-d[1] - .15, -.6, 1) * 14; p.r['ombro' + L] = E(0, -sg * sobe, -sg * vai)
    # pés: giram em torno da bola quando o calcanhar sobe
    for L, sg, q in (('_E', 1, v['pE']), ('_D', -1, v['pD'])):
        x, f, z, pit, yaw = q; a = V(sg * x, -f, B['pe' + L][0][2] + z); bola = B['dedosp' + L][0] - B['pe' + L][0]; Rf = E(z=sg * (yaw - 8)); Rp = E(x=pit)
        if pit > 0: a = a + Rf @ (bola - Rp @ bola)
        Rc = p.ik('coxa' + L, 'canela' + L, 'pe' + L, a, Rf @ V(sg * .32, -1, .15)); p.r['pe' + L] = Rc.T @ Rf @ Rp; p.r['dedosp' + L] = E(x=-max(0, pit) * .85)
    # braço da espada: o punho sai da pegada; a mão segura a orientação da lâmina
    e = EIXO['_D']; Rm = v['eo']; punho = F(v['e']) - Rm @ (e['centro'] - e['punho']); Rb = p.ik('braco_D', 'antebraco_D', 'mao_D', punho, F(v['ep'])); p.r['mao_D'] = Rb.T @ Rm
    MED['punho'] = max(MED.get('punho', 0), math.degrees(quat(rot(e['braco'], -torce(p.r['mao_D'], e['braco'])) @ p.r['mao_D']).angle))
    # braço do escudo: o antebraço rola até a face do escudo olhar para onde deve
    e = EIXO['_E']; Rb = p.ik('braco_E', 'antebraco_E', 'mao_E', F(v['s']), F(v['sp'])); ax = Rb @ e['braco']; a = Rb @ e['fora']; n = F(v['sn']); n = unit(n - ax * (n @ ax)); g = math.degrees(math.atan2(np.cross(a, n) @ ax, a @ n))
    MED['rolo'] = max(MED.get('rolo', 0), abs(g)); g = min(max(g, -115), 115); p.r['antebraco_t_E'] = rot(e['braco'], g); p.r['mao_E'] = rot(e['braco'], g * .8)
    g = torce(p.r['mao_D'], EIXO['_D']['braco']); p.r['antebraco_t_D'] = rot(EIXO['_D']['braco'], g * .7)
    for L in ('_E', '_D'):
        eb = unit(B['antebraco' + L][0] - B['braco' + L][0]); q = p.r['braco' + L]; g = torce(q, eb); p.r['braco_t' + L] = q @ rot(eb, -g * .6)
        p.r['ombreira' + L] = mescla(np.eye(3), q @ rot(eb, -g), .42); p.r['joelho' + L] = mescla(np.eye(3), p.r['canela' + L], .5)
    fecha(p, '_D', 1.); fecha(p, '_E', v['dE'], (40, 50, 36))
    R, X = p.fk(); p.r['cabeca'] = E(*v['o']); Rt = R['torax'].T @ E(*v['o']); p.r['pescoco'] = mescla(np.eye(3), Rt, .4); p.r['cabeca'] = p.r['pescoco'].T @ Rt; p.r['mandibula'] = E(x=v['m'])
    # tanga: a frente é empurrada pela coxa que sobe, as costas pela que recua; o resto pende para o chão
    fl = []
    for L in ('_E', '_D'): d = R['quadril'].T @ R['coxa' + L] @ unit(B['canela' + L][0] - B['coxa' + L][0]); fl.append(math.degrees(math.atan2(-d[1], -d[2])))
    inc = v['q'][0]; bal = v['gz']; fr = max(max(fl) - 14, inc, 0); tr = min(min(fl) + 6, inc, 4)
    p.r['tanga_F1'] = E(x=-fr * .92, z=bal * .5); p.r['tanga_F2'] = E(x=fr * .55 + 5 * onda(t, 1.1) * .4, z=bal); p.r['tanga_T1'] = E(x=-tr, z=bal * .5); p.r['tanga_T2'] = E(x=tr * .4 + 2 * onda(t, 1.1, .3), z=bal)
    p.raiz = (E(*v['rq']), F(v['rp'])); return p


# ------------------------------------------------------------------ clipes
def respira(T, k=1.):
    def f(v, t):
        r = onda(t, T); r2 = onda(t, T, -.12); v['c'] = v['c'] + V(-2.4 * r, 0, 0) * k; v['hq'] = v['hq'] + V(0, 0, -.007 * r2) * k; v['o'] = v['o'] + V(1.2 * r2, 0, 0) * k
        v['e'] = v['e'] + V(-.006, 0, .016 * r2) * k; v['s'] = v['s'] + V(.004, 0, .016 * r2) * k; v['m'] = v['m'] + 1.5 * max(0, r) * k
    return f


def parado(t): return monta([(0, {}), (2.1, dict(hq=(.03, -.02, .066), q=(5, 1, -11), o=(4, 0, 3), eo=vert(65, -21)))], 4.2, t, True, respira(2.1))


OMBRO = dict(e=(-.50, .26, 1.14), eo=((.02, -.93, .36), (.10, -.36, -.93)), ep=(-1, .1, -.7))
def ignorar(t):
    """Zomba: lâmina deitada no ombro, olha para baixo, ri sacudindo o peito, faz pouco caso com o braço e vira a cara."""
    T = 4.8; de_pe = dict(hq=(0, 0, .020), q=(0, 0, -6), c=(2, 0, 0), pE=(.24, .06, 0, 0, 14), pD=(.27, -.07, 0, 0, 22), s=(.60, .10, .86), sn=(1, .35, .1), sp=(.7, -1, .1), dE=.55, **OMBRO)
    def ri(v, t):
        k = suave(1.0, 1.25, t) * (1 - suave(2.45, 2.75, t)); h = abs(math.sin(math.pi * (t - 1) / .30)) * k; v['c'] = v['c'] + V(-4 * k + 5 * h, 0, 0); v['hq'] = v['hq'] + V(0, 0, .012 * h); v['m'] = v['m'] + 6 * k + 13 * h; v['o'] = v['o'] + V(4 * h, 0, 0); v['e'] = v['e'] + V(0, 0, .012 * h); respira(2.4, .7)(v, t)
    return monta([(0, de_pe), (.75, dict(o=(24, 7, 0), c=(9, 0, 0), m=2)), (1.0, {}), (1.30, dict(o=(-12, -6, 4), c=(-9, 0, 0))), (2.4, dict(o=(-8, 5, 4))), (2.85, dict(o=(16, 8, -4), c=(5, 0, -10), s=(.36, .46, 1.10), sn=(.9, .3, .6), sp=(1, -.2, -.8), dE=.35)),
                  (3.20, dict(s=(.84, .36, 1.22), sn=(.4, -.2, 1), dE=0., c=(2, -3, 10), o=(2, -6, 26))), (3.75, dict(s=(.80, .22, 1.02), o=(-6, -8, 40))), (4.8, {**de_pe, 'o': (4, 0, 0)})], T, t, False, ri)


def notar(t):
    """Ele te leva a sério: finca o pé, abre os braços e urra; termina batendo a lâmina no escudo."""
    T = 3.4
    def urro(v, t): a = suave(.62, .80, t) * (1 - suave(1.80, 2.05, t)); tr = math.sin(t * 61) * a; v['o'] = v['o'] + V(tr * 1.6, tr, 3.5 * onda(t, .5) * a); v['c'] = v['c'] + V(tr * .9, 0, 2 * onda(t, .5) * a); v['m'] = v['m'] + 2 * tr
    return monta([(0, {}), (.42, dict(hq=(0, -.05, .15), q=(14, 0, -8), c=(20, 0, 0), o=(26, 0, 0), e=(-.52, .34, .84), s=(.40, .42, .92), pD=(.30, -.12, .10, 0, 26))), (.62, dict(pD=(.36, -.02, 0, 0, 34), hq=(0, 0, .10))),
                  (.86, dict(hq=(0, .02, .045), q=(-5, 0, 0), c=(-20, 0, 0), o=(-30, 0, 0), m=26, e=(-.92, .02, 1.22), eo=((-.75, -.05, .75), (-.2, .95, -.1)), ep=(-.5, -1, -.4), s=(.88, .02, 1.16), sn=(.9, .55, .1), sp=(.5, -1, -.5), dE=.7)),
                  (1.80, dict(o=(-27, 0, 0), m=24)), (2.20, dict(hq=(0, 0, .07), q=(6, 0, -8), c=(8, 0, 0), o=(4, 0, 0), m=6, s=(.30, .46, 1.10), sn=(.25, 1, .1), sp=(1, -.35, -.55), e=(-.62, .34, 1.06), eo=((-.25, .45, .85), (.75, .5, 0)), ep=(-1, -.9, -.2), dE=1.)),
                  (2.42, dict(e=(-.38, .60, .98), eo=((.52, .45, .72), (.75, -.6, 0)), c=(9, 0, 6), s=(.32, .43, 1.09))), (2.62, dict(e=(-.62, .38, 1.04), eo=((-.2, .5, .85), (.75, .5, 0)), c=(8, 0, -4))), (2.80, dict(e=(-.38, .60, .98), eo=((.52, .45, .72), (.75, -.6, 0)), c=(9, 0, 6))), (3.4, GUARDA)], T, t, False, urro)


VEL_ANDAR, T_ANDAR = .62, 1.5
VEL_INVESTIDA, T_INVESTIDA = 1.70, .84
def marcha(t, T, vel, apoio, alto, inc, base_, rola=6., sobe=.012, giro=8.):
    f = t / T; passo = vel * T * apoio; v = {c: (np.array(x, float) if isinstance(x, tuple) and c != 'eo' else x) for c, x in {**GUARDA, **base_}.items()}; v['eo'] = R_esp(*v['eo'])
    s2, c2 = math.sin(2 * math.pi * f), math.cos(2 * math.pi * (f - .02)); q = math.cos(4 * math.pi * (f - .08))
    for c, o_, x in (('pE', 0., .205), ('pD', .5, .205)):
        u = (f + o_) % 1
        if u < apoio: s = u / apoio; y = passo * (.5 - s); z = 0; pit = float(np.interp(s, (0, .12, .62, 1), (-13, 0, 0, 34)))
        else: s = (u - apoio) / (1 - apoio); y = passo * (-.5 + s * s * (3 - 2 * s)); z = alto * math.sin(math.pi * s) ** .9; pit = float(np.interp(s, (0, .35, .8, 1), (34, 24, -10, -13)))
        v[c] = V(x, y + inc * .001, z + (.03 * (-pit) / 13 if pit < 0 else 0), pit, 12)
    v['hq'] = V(.045 * s2, -.02 + inc * .004, base_['hq'][2] + sobe * q); v['q'] = V(inc, -rola * .5 * s2, giro * c2); v['c'] = V(base_['c'][0] + 1.5 * q, rola * .8 * s2, -1.7 * giro * c2 + base_['c'][2]); v['o'] = V(3 + q, 0, 0); v['gz'] = 5 * s2; return v, s2, c2, q


def andar(t):
    """Passo de gigante: o peso cai em cada pé, o tronco rola por cima, a espada pesa no braço direito."""
    v, s2, c2, q = marcha(t, T_ANDAR, VEL_ANDAR, .62, .085, 5., dict(hq=(0, 0, .072), c=(6, 0, -3)))
    v['e'] = v['e'] + V(-.02 * s2, .10 * c2, .018 * q); v['s'] = v['s'] + V(0, -.05 * c2, .018 * q); v['eo'] = E(x=5 * c2) @ v['eo']; v['m'] = 3.; return resolve(v, t)


def investida(t):
    """Carga com o escudo à frente do corpo; a lâmina vai baixa, atrás."""
    v, s2, c2, q = marcha(t, T_INVESTIDA, VEL_INVESTIDA, .46, .15, 17., dict(hq=(0, 0, .11), c=(13, 0, -14), e=(-.72, -.14, .84), eo=((-.42, -.80, -.02), (-.5, .25, -.83)), ep=(-1, -.8, .3), s=(.18, .52, 1.10), sn=(.10, 1, .12), sp=(1, 0, -.45)), 5., .026, 6.)
    v['e'] = v['e'] + V(0, .05 * c2, .03 * q); v['s'] = v['s'] + V(0, 0, .022 * q); v['o'] = V(6 + 2 * q, 0, 0); v['m'] = 10.; return resolve(v, t)


def virar(t):
    """Passinhos no lugar enquanto o corpo gira."""
    T = 1.2; f = t / T; v = {c: (np.array(x, float) if isinstance(x, tuple) and c != 'eo' else x) for c, x in GUARDA.items()}; v['eo'] = R_esp(*GUARDA['eo'])
    for c, o_ in (('pE', 0.), ('pD', .5)): u = (f + o_) % 1; s = min(1, u / .42); v[c][2] += .075 * math.sin(math.pi * s); v[c][3] = 14 * math.sin(math.pi * s)
    s2 = math.sin(2 * math.pi * f); v['hq'] = v['hq'] + V(-.045 * s2, 0, .01 * math.cos(4 * math.pi * f)); v['q'][1] += 3 * s2; v['c'][1] -= 4 * s2; v['gz'] = 4 * s2; return resolve(v, t)


def corte(t):
    """Corte horizontal da direita para a esquerda; contato em 1,05 s."""
    return monta([(0, {}), (.40, dict(q=(6, 0, -24), c=(8, 0, -14), e=(-.72, .02, 1.12), eo=horiz(-70, 45), hq=(-.05, -.05, .08))), (.78, dict(q=(4, -3, -34), c=(4, -4, -30), o=(4, 0, 6), e=(-.62, -.36, 1.30), eo=horiz(-150, 26), ep=(-1, -.6, .1), hq=(-.07, -.08, .09), s=(.26, .46, 1.10), m=8)), (.93, dict(c=(4, -4, -33), eo=horiz(-154, 24))),
                  (1.04, dict(q=(18, 0, 4), c=(26, 2, 4), o=(-6, 0, 4), e=(-.36, .64, .62), eo=horiz(-22, -9), hq=(.02, .06, .20), pD=(.29, -.20, 0, 24, 26), s=(.50, .16, 1.06), sn=(.8, .7, 0), m=20)), (1.13, dict(q=(18, 2, 20), c=(26, 4, 20), e=(.14, .68, .60), eo=horiz(52, -9), ep=(-1, .1, -.5))), (1.30, dict(q=(15, 2, 26), c=(20, 4, 28), e=(.34, .50, .68), eo=horiz(98, -6), o=(6, 0, 8), m=8)), (1.52, dict(c=(18, 3, 26))), (2.1, GUARDA)], 2.1, t)


def corte_volta(t):
    """Volta do corte, da esquerda para a direita, de baixo para cima; contato em 0,80 s."""
    return monta([(0, {}), (.52, dict(q=(9, 2, 22), c=(22, 4, 26), o=(0, 0, 4), e=(.30, .48, .70), eo=horiz_volta(118, -4), ep=(-1, .3, -.4), s=(.56, .02, 1.02), sn=(1, .4, 0), hq=(.05, -.02, .11), m=6)), (.68, dict(c=(22, 4, 29), eo=horiz_volta(124, -4))), (.80, dict(q=(17, 0, -2), c=(24, 0, -2), e=(-.18, .70, .62), eo=horiz_volta(8, -8), hq=(0, .06, .18), m=20)),
                  (.90, dict(q=(10, -2, -20), c=(14, -3, -18), e=(-.68, .48, .84), eo=horiz_volta(-68, 2), ep=(-1, -.5, -.3))), (1.06, dict(q=(4, -2, -26), c=(2, -3, -26), e=(-.80, .10, 1.30), eo=horiz_volta(-116, 24), m=8, o=(4, 0, -4))), (1.26, dict(c=(3, -3, -25))), (1.9, GUARDA)], 1.9, t)


def giro(t):
    """Volta inteira com a lâmina estendida: ninguém fica nas costas dele. A lâmina corre de 0,95 a 1,50 s."""
    T = 2.6; k = suave(.90, 1.62, t)
    p = monta([(0, {}), (.80, dict(q=(8, -2, -34), c=(8, -4, -34), o=(6, 0, -10), e=(-.70, -.22, .98), eo=horiz(-140, -2), ep=(-1, -.6, 0), hq=(0, -.03, .15), s=(.30, .44, 1.06), m=6)), (.95, dict(c=(8, -4, -38))), (1.08, dict(q=(17, 0, -6), c=(24, 0, -8), o=(-6, 0, 0), e=(-.66, .46, .62), eo=horiz(-62, -9), s=(.62, .10, 1.10), sn=(1, .3, 0), m=22, pD=(.28, .0, .12, 20, 20), pE=(.26, .02, 0, 14, 10))),
               (1.30, dict(pD=(.30, .10, .03, 8, 20), pE=(.27, -.08, .11, 18, 10))), (1.50, dict(pD=(.30, -.05, 0, 0, 24), pE=(.27, .06, .03, 8, 10), eo=horiz(-50, -9))), (1.70, dict(q=(13, 0, 12), c=(16, 2, 14), e=(-.42, .58, .74), eo=horiz(10, -4), pE=(.27, .12, 0, 0, 10), pD=(.30, -.18, 0, 0, 26), m=8)), (1.92, dict(c=(9, 2, 16))), (2.6, GUARDA)], T, t)
    p.raiz = (E(z=360 * k), V(0, 0, 0)); return p


def vertical(t):
    """Pancada de cima para baixo: a lâmina passa pelas costas e racha o chão; contato em 1,30 s."""
    return monta([(0, {}), (.45, dict(q=(2, 0, -20), c=(0, 0, -10), e=(-.52, .16, 1.42), eo=vert(6, -6), ep=(-1, .1, -.3), hq=(0, -.05, .05), s=(.34, .46, 1.14))), (.92, dict(q=(-7, 0, -18), c=(-20, 0, -12), o=(-4, 0, 6), e=(-.30, -.02, 1.92), eo=vert(-78, -10), ep=(-1, .5, .3), hq=(0, -.09, .035), pD=(.29, -.20, 0, 12, 26), s=(.36, .52, 1.26), m=12)), (1.16, dict(c=(-22, 0, -13), eo=vert(-86, -10), e=(-.29, -.05, 1.93))),
                  (1.24, dict(q=(8, 0, -6), c=(4, 0, -2), e=(-.26, .52, 1.70), eo=vert(16, -3), pE=(.25, .16, .06, 0, 8))), (1.31, dict(q=(30, 0, 2), c=(34, 0, 4), o=(16, 0, 0), e=(-.16, .82, .56), eo=vert(108), ep=(-1, .1, -.1), hq=(0, .10, .25), pE=(.25, .30, 0, 0, 8), pD=(.29, -.24, 0, 34, 26), s=(.62, -.02, .92), sn=(1, .1, .2), m=24)), (1.40, dict(e=(-.16, .82, .53), c=(36, 0, 4))),
                  (1.85, dict(m=8, e=(-.16, .81, .54))), (2.15, dict(q=(18, 0, -8), c=(20, 0, -4), e=(-.36, .62, .84), eo=vert(80), hq=(0, .03, .14), pE=(.25, .22, .04, 0, 8))), (2.8, GUARDA)], 2.8, t)


def estocada(t):
    """Estocada longa com o corpo inteiro atrás da ponta; contato em 1,05 s."""
    return monta([(0, {}), (.70, dict(q=(6, 0, -32), c=(6, 0, -26), o=(4, 0, 4), e=(-.56, -.22, 1.14), eo=((.10, .99, .04), (.0, .04, -1)), ep=(-1, -.8, .5), hq=(0, -.13, .12), s=(.24, .52, 1.14), m=6)), (.90, dict(e=(-.57, -.25, 1.14), c=(6, 0, -28))), (1.05, dict(q=(21, 0, 18), c=(26, 0, 20), o=(-8, 0, 0), e=(-.10, .94, .80), eo=((.03, 1, -.25), (0, -.25, -1)), ep=(-.9, .1, -.7), hq=(0, .20, .20), pE=(.24, .46, 0, 0, 6), pD=(.30, -.28, 0, 38, 26), s=(.62, -.12, 1.02), sn=(1, 0, .1), m=20)),
                  (1.42, dict(m=8)), (1.72, dict(q=(9, 0, -6), c=(9, 0, 0), e=(-.44, .50, .98), eo=vert(74, 4), hq=(0, .05, .11), pE=(.25, .28, .05, 0, 8), pD=(.29, -.22, 0, 10, 26))), (2.3, GUARDA)], 2.3, t)


def escudada(t):
    """Pancada com a face do escudo, passo à frente; contato em 0,72 s."""
    return monta([(0, {}), (.45, dict(q=(8, 0, 20), c=(10, 0, 22), o=(6, 0, 0), s=(.46, .10, 1.10), sn=(.45, 1, 0), sp=(.8, -1, -.3), hq=(0, -.10, .13), e=(-.66, .08, .86), eo=vert(66, 10), m=5)), (.60, dict(c=(10, 0, 25), s=(.47, .07, 1.10))), (.72, dict(q=(18, 0, -22), c=(12, 0, -24), o=(8, 0, 0), s=(.10, .84, 1.22), sn=(0, 1, .12), sp=(1, .1, -.4), hq=(0, .16, .13), pE=(.23, .40, 0, 0, 6), pD=(.29, -.20, 0, 30, 26), e=(-.74, -.10, .88), eo=vert(40, 14), m=20)),
                  (.98, dict(m=6, s=(.10, .80, 1.20))), (1.6, GUARDA)], 1.6, t)


def pisao(t):
    """Ergue o joelho até o peito e pisa: a terra treme. Contato em 1,02 s."""
    return monta([(0, {}), (.35, dict(hq=(-.06, -.03, .11), q=(8, 0, -6), c=(10, 0, 0))), (.72, dict(hq=(-.17, -.04, .030), q=(-9, -7, 2), c=(-8, -8, 4), o=(8, 0, 0), pE=(.20, .34, .46, -12, 6), e=(-.86, .06, 1.08), eo=((-.80, .10, .60), (-.1, .95, -.2)), s=(.74, .18, 1.26), sn=(.8, .7, .1), m=8)), (.90, dict(pE=(.20, .36, .50, -14, 6))),
                  (1.02, dict(hq=(.02, .08, .20), q=(18, 0, -4), c=(24, 0, 0), o=(14, 0, 0), pE=(.24, .32, 0, 0, 8), pD=(.29, -.20, 0, 22, 26), e=(-.78, .22, .80), eo=((-.6, .55, .55), (.1, .8, -.6)), s=(.66, .28, .90), m=22)), (1.12, dict(hq=(.02, .08, .23))), (1.42, dict(m=6)), (2.0, GUARDA)], 2.0, t)


RAIO = dict(hq=(0, -.04, .15), q=(10, 0, 0), c=(16, 0, 0), o=(2, 0, 0), m=20, pE=(.31, .15, 0, 0, 14), pD=(.33, -.18, 0, 0, 26), e=(-.82, -.10, .92), eo=((-.60, .45, -.36), (-.3, .45, .8)), ep=(-.6, -1, .3), s=(.82, -.10, .96), sn=(1, .1, .1), sp=(.6, -1, .3), dE=1.)
def raio_carga(t):
    """O olho junta luz: ele recua a cabeça, abre a base, e no fim a lança à frente (o raio sai em 1,40 s)."""
    def treme(v, t): a = suave(.5, 1.25, t); v['o'] = v['o'] + V(math.sin(t * 57), 0, math.sin(t * 43)) * .9 * a; v['c'] = v['c'] + V(math.sin(t * 57) * .7 * a, 0, 0)
    return monta([(0, {}), (.50, dict(hq=(0, -.06, .10), q=(0, 0, 0), c=(-6, 0, 0), o=(-10, 0, 0), pE=(.31, .15, 0, 0, 14), pD=(.33, -.18, 0, 0, 26), e=(-.72, .10, 1.0), s=(.62, .20, 1.06), sn=(.8, .6, 0))), (1.22, dict(q=(-6, 0, 0), c=(-19, 0, 0), o=(-27, 0, 0), m=12, e=(-.86, .02, 1.10), eo=((-.70, .35, .10), (-.1, .6, .7)), ep=(-.6, -1, 0), s=(.86, .02, 1.12), sn=(1, .3, .1), sp=(.6, -1, 0), hq=(0, -.09, .09))), (1.40, RAIO)], 1.4, t, False, treme)
def raio(t):
    """Segura o raio: o corpo inteiro empurra a cabeça para a frente e treme. O jogo aponta a cabeça."""
    T = 1.2
    def treme(v, t):
        w = 2 * math.pi / T; a = math.sin(w * 11 * t); b_ = math.sin(w * 7 * t + 1); v['o'] = v['o'] + V(.7 * a, .4 * b_, .5 * b_); v['c'] = v['c'] + V(.7 * a + 1.4 * math.sin(w * t), 0, .5 * b_); v['e'] = v['e'] + V(0, 0, .005 * b_ + .012 * math.sin(w * t)); v['s'] = v['s'] + V(0, 0, .005 * a + .012 * math.sin(w * t)); v['m'] = v['m'] + 1.5 * a
    return monta([(0, RAIO), (.6, RAIO)], T, t, True, treme)


def defender(t):
    """Atrás do escudo: agacha, encosta o disco no elmo e só o olho aparece por cima."""
    return monta([(0, dict(hq=(0, -.05, .16), q=(12, 0, -20), c=(16, 0, -6), o=(6, 0, 0), s=(.10, .50, 1.20), sn=(.05, 1, .10), sp=(1, .1, -.5), e=(-.66, -.02, .84), eo=vert(70, 10), pE=(.26, .18, 0, 0, 8), pD=(.31, -.24, 0, 10, 28))), (1.0, dict(hq=(0, -.05, .168)))], 2.0, t, True, respira(2.0, .7))


def ferido(t): return monta([(0, {}), (.10, dict(c=(-8, 5, 12), o=(-12, 8, -14), q=(0, 0, -8), hq=(0, -.07, .07), s=(.46, .30, 1.0), e=(-.66, .14, .88), m=20)), (.24, dict(c=(-4, 3, 8), o=(-4, 4, -8), m=12)), (.7, GUARDA)], .7, t)


JOELHO = dict(hq=(0, -.08, .47), q=(18, 0, -8), c=(26, 0, 0), pE=(.24, .22, 0, 0, 10), pD=(.22, -.46, .0, 62, 6), e=(-.26, .46, .98), eo=((.04, .10, -1), (.2, -1, -.1)), ep=(-1, .2, .1), s=(.44, .26, .58), sn=(.8, .8, .1), sp=(.9, -.4, .2), o=(24, 0, 0), m=10)
def atordoado(t):
    """Um joelho no chão, pendurado na espada cravada, a cabeça dando voltas."""
    T = 2.4
    def tonto(v, t): c, s = onda(t, T, .25), onda(t, T); v['o'] = v['o'] + V(8 * c, 11 * s, 7 * c); v['c'] = v['c'] + V(3 * c, 4 * s, 0); v['m'] = v['m'] + 5 * onda(t, T / 2)
    return monta([(0, JOELHO), (1.2, JOELHO)], T, t, True, tonto)


def morrer(t):
    """Cambaleia, cai de joelhos, tenta se segurar na lâmina e desaba para a frente; o chão responde em 2,75 s."""
    return monta([(0, {}), (.18, dict(c=(-14, 6, 10), o=(-26, 8, -8), q=(-4, 0, -4), hq=(0, -.12, .06), m=26, pD=(.30, -.30, .06, 0, 26), e=(-.80, .10, 1.10), s=(.74, .12, 1.10), sn=(.9, .5, 0))), (.55, dict(pD=(.30, -.38, 0, 0, 26), hq=(0, -.18, .10), c=(4, -4, -6), o=(6, -8, 6), e=(-.66, .16, .92), m=14)), (1.0, {**JOELHO, 'hq': (0, -.10, .45)}), (1.12, dict(hq=(0, -.08, .49), c=(32, 0, 0))),
                  (1.70, dict(o=(-6, 4, 6), c=(16, 0, 0), m=20)), (2.05, dict(o=(18, -4, -4), c=(24, -4, 4), m=12)), (2.45, dict(hq=(0, .04, .50), q=(46, 0, 0), c=(34, 0, 0), pE=(.24, -.20, .0, 55, 10), pD=(.22, -.52, .0, 74, 6), e=(-.46, .86, .56), eo=((-.35, .92, -.10), (.2, .0, -1)), s=(.52, .78, .46), sn=(.3, .2, 1), sp=(1, 0, .4), o=(40, 0, 0))),
                  (2.75, dict(hq=(0, .10, .745), q=(84, 0, 0), c=(4, 0, 0), pE=(.26, -.66, -.02, 84, 16), pD=(.24, -.68, -.02, 84, 14), e=(-.62, .98, .12), eo=((-.42, .90, .02), (.0, .02, -1)), ep=(-1, -.2, .5), s=(.62, .92, .16), sn=(.0, .0, 1), sp=(1, -.2, .5), o=(76, 0, 24), m=16)), (2.86, dict(hq=(0, .10, .715), q=(80, 0, 0))), (2.98, dict(hq=(0, .10, .745), q=(84, 0, 0), m=8)), (3.4, {})], 3.4, t)


CLIPES = dict(parado=(parado, 4.2), ignorar=(ignorar, 4.8), notar=(notar, 3.4), andar=(andar, T_ANDAR), investida=(investida, T_INVESTIDA), virar=(virar, 1.2), corte=(corte, 2.1), corte_volta=(corte_volta, 1.9), giro=(giro, 2.6), vertical=(vertical, 2.8),
              estocada=(estocada, 2.3), escudada=(escudada, 1.6), pisao=(pisao, 2.0), raio_carga=(raio_carga, 1.4), raio=(raio, 1.2), defender=(defender, 2.0), ferido=(ferido, .7), atordoado=(atordoado, 2.4), morrer=(morrer, 3.4))


def grava(ro, rest, nome, f, T):
    """Calcula o clipe inteiro e escreve as curvas de uma vez (bem mais rápido que inserir chave por chave)."""
    n = int(round(T * FPS)); ossos = list(B); Q = np.zeros((n + 1, len(ossos), 4)); D = {'raiz': np.zeros((n + 1, 3)), 'quadril': np.zeros((n + 1, 3))}; MED.clear(); ponta = 9.; e = EIXO['_D']; baixo = 9.
    for i in range(n + 1):
        p = f(min(i / FPS, T)); R0, X0 = p.raiz; p.r['raiz'] = R0
        for j, b in enumerate(ossos):
            q = quat(rest[b].T @ p.r.get(b, np.eye(3)) @ rest[b]); q = np.array(q)
            if i and q @ Q[i - 1, j] < 0: q = -q
            Q[i, j] = q
        D['raiz'][i] = rest['raiz'].T @ X0; D['quadril'][i] = rest['quadril'].T @ p.hip; p.r['raiz'] = np.eye(3); R, X = p.fk(); tip = X['arma'] + R['arma'] @ e['ao_longo'] * 1.62; ponta = min(ponta, tip[2]); baixo = min(baixo, X['quadril'][2])
    ac = bpy.data.actions.new('mapinguari_' + nome); ac.use_fake_user = True; ro.animation_data.action = ac; fr = np.arange(n + 1, dtype=float)
    def linha(cam, k, y, g):
        c = ac.fcurves.new(cam, index=k, action_group=g); c.keyframe_points.add(n + 1); c.keyframe_points.foreach_set('co', np.stack([fr, y], 1).ravel()); c.keyframe_points.foreach_set('interpolation', [1] * (n + 1)); c.update()
    for j, b in enumerate(ossos):
        for k in range(4): linha(f'pose.bones["{b}"].rotation_quaternion', k, Q[:, j, k], b)
        if b in D:
            for k in range(3): linha(f'pose.bones["{b}"].location', k, D[b][:, k], b)
    print(f"[map] {nome}: ponta z {ponta:.2f}, quadril z {baixo:.2f}, alcance {MED.get('alcance', 0):.2f}, perna {MED.get('perna', 0):.2f}, punho {MED.get('punho', 0):.0f}, rolo {MED.get('rolo', 0):.0f}"); return ac, n


if __name__ == '__main__':
    ro = bpy.data.objects['mapinguari_rig']; rest = {b.name: np.array(b.matrix_local.to_3x3()) for b in ro.data.bones}
    B.update(sorted(((b.name, (np.array(b.head_local), np.array(b.tail_local), b.parent.name if b.parent else None)) for b in ro.data.bones), key=lambda kv: len(ro.data.bones[kv[0]].parent_recursive)))
    for L, d in ro['eixos'].to_dict().items(): EIXO[L] = {a: np.array(v) for a, v in d.items()}
    arg = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; quais = [a for a in arg if a in CLIPES]; sc = bpy.context.scene; sc.render.fps = FPS; ro.animation_data_create()
    for b in ro.pose.bones: b.rotation_mode = 'QUATERNION'
    acoes = {nome: grava(ro, rest, nome, f, T) for nome, (f, T) in CLIPES.items() if not quais or nome in quais}
    if not quais: bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'mapinguari_anim.blend'))
    if '--sem-fbx' not in arg:
        comum = dict(use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type='NONE')
        def sel(*x):
            bpy.ops.object.select_all(action='DESELECT')
            for y in x: y.hide_set(False); y.hide_viewport = False; y.hide_render = False; y.select_set(True)
            bpy.context.view_layer.objects.active = x[0]
        os.makedirs(os.path.join(JOGO, 'Animacoes'), exist_ok=True)
        if not quais or 'parado' in quais:
            ro.animation_data.action = None
            for b in ro.pose.bones: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
            sel(ro, *[bpy.data.objects[x] for x in ('mapinguari', 'mapinguari_lod', 'mapinguari_espada', 'mapinguari_escudo')])
            bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'mapinguari.fbx'), bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', **comum)
            import shutil
            for x in ('cor', 'pedra'): shutil.copy(os.path.join(OUT, f'mapinguari_{x}.png'), os.path.join(JOGO, f'mapinguari_{x}.png'))
        sel(ro)
        for nome, (ac, n) in acoes.items():
            ro.animation_data.action = ac; sc.frame_start = 0; sc.frame_end = n
            bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'Animacoes', f'mapinguari_{nome}.fbx'), bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0., bake_anim_step=1., object_types={'ARMATURE'}, **comum)
    print('[map] clipes', len(acoes))
