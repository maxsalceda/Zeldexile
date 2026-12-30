"""Animações do Flamirubu, escritas à mão. O pescoço é uma lista de oito ângulos (0 = para a frente, 90 = para cima,
180 = para trás), da base para a cabeça, cada um um pouco atrasado: é o chicote da bicada. Asas em poses de direções
(fora, frente, cima), iguais dos dois lados; pés por IK com o tornozelo dobrando para trás.
Eixos do modelo: x = esquerda dele, -y = frente, z = cima. Nos quadros os pontos são (x para fora, f para a frente, z).
Uso: blender -b flamirubu.blend --python fla_anima.py [-- --sem-fbx]   -> FBX no jogo e flamirubu_anim.blend"""
import math, os, shutil, sys
import numpy as np
import bpy
from mathutils import Matrix

AQUI = os.path.dirname(os.path.abspath(__file__)); FPS = 30; RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..')); OUT = os.path.join(RAIZ, 'Builds', 'flamirubu')
JOGO = os.environ.get('FLA_JOGO') or os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned')
LADOS = (('_E', 1), ('_D', -1))


def V(*a): return np.array(a, float)
def F(p): return V(p[0], -p[1], p[2])
def unit(v): v = np.asarray(v, float); return v / max(1e-12, np.linalg.norm(v))
def rot(ax, g):
    a = unit(ax); t = math.radians(g); c, s = math.cos(t), math.sin(t); x, y, z = a; K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]]); return np.eye(3) * c + s * K + (1 - c) * np.outer(a, a)
def E(x=0, y=0, z=0):
    """x>0 inclina para a frente; y>0 tomba para a esquerda dele; z>0 vira para a esquerda dele."""
    return rot(V(0, 0, 1), z) @ rot(V(0, 1, 0), y) @ rot(V(1, 0, 0), x)
def base(d, n): d = unit(d); n = unit(n - d * (n @ d)); return np.stack([d, n, np.cross(d, n)], 1)
def suave(a, b, x): t = min(1., max(0., (x - a) / (b - a))); return t * t * (3 - 2 * t)
def onda(t, per, f=0.): return math.sin(2 * math.pi * (t / per + f))
def quat(R): return Matrix(np.asarray(R).tolist()).to_quaternion()
def mescla(A, B_, k): return np.array(quat(A).slerp(quat(B_), min(1., max(0., k))).to_matrix())
def curva(t, x, y, laco=0):
    if laco: x = np.concatenate([[x[-2] - laco], x, [x[1] + laco]]); y = np.concatenate([[y[-2]], y, [y[1]]])
    if t <= x[0]: return float(y[0])
    if t >= x[-1]: return float(y[-1])
    i = int(np.searchsorted(x, t, side='right') - 1); h = np.diff(x); d = np.diff(y) / h; m = np.zeros(len(x))
    for j in range(1, len(x) - 1):
        if d[j - 1] * d[j] > 0: m[j] = 2 * d[j - 1] * d[j] / (d[j - 1] + d[j])
    s = (t - x[i]) / h[i]; return float((2 * s ** 3 - 3 * s * s + 1) * y[i] + (s ** 3 - 2 * s * s + s) * h[i] * m[i] + (-2 * s ** 3 + 3 * s * s) * y[i + 1] + (s ** 3 - s * s) * h[i] * m[i + 1])


B = {}; REP = {}; MED = {}
# ------------------------------------------------------------------ asas: direção (fora, frente, cima) de cada osso e a face de baixo
OSSOS_ASA = ('umero', 'antebraco', 'mao', 'sec1', 'sec2', 'prim1', 'prim2', 'prim3')
def asa(n, esc, **d): return dict(n=n, esc=esc, d=d)
ASAS = dict(
    # recolhida: braço para trás, antebraço para a frente, penas longas deitadas até a cauda
    fechada=asa((-1, .05, .10), .70, umero=(.10, -1, -.18), antebraco=(.06, 1, .30), mao=(.03, -1, -.34), sec1=(.10, -1, -.50), sec2=(.10, -1, -.46), prim1=(-.03, -1, -.40), prim2=(-.03, -1, -.34), prim3=(-.03, -1, -.28)),
    # meio aberta, como na referência: ombros altos e penas caídas
    aberta=asa((.05, 1, .05), .92, umero=(.80, -.05, .52), antebraco=(.12, .28, .92), mao=(.42, .02, -.88), sec1=(.30, -.05, -.95), sec2=(.38, 0, -.92), prim1=(.26, 0, -.96), prim2=(.46, 0, -.88), prim3=(.66, 0, -.74)),
    # ameaça: abertas ao máximo, penas em leque
    alta=asa((-.10, 1, .12), 1., umero=(.80, -.10, .58), antebraco=(.62, .18, .76), mao=(.97, -.05, .22), sec1=(.54, -.10, -.84), sec2=(.90, -.10, -.42), prim1=(1, -.09, .01), prim2=(.97, -.08, .20), prim3=(.84, -.05, .54)),
    # batida, vista de voo: a face de baixo olha para o chão
    voo_cima=asa((-.55, .15, -.60), 1., umero=(.62, -.10, .74), antebraco=(.66, .22, .68), mao=(.72, -.20, .66), sec1=(.35, -.90, .10), sec2=(.60, -.70, .40), prim1=(.72, -.35, .59), prim2=(.72, -.30, .62), prim3=(.74, -.10, .67)),
    voo_baixo=asa((-.45, .10, -.85), 1., umero=(.88, -.05, -.28), antebraco=(.84, .30, -.36), mao=(.86, .05, -.52), sec1=(.35, -.92, -.20), sec2=(.62, -.75, -.36), prim1=(.81, -.23, -.53), prim2=(.82, -.18, -.52), prim3=(.85, .0, -.51)),
    # corrida: soltas para trás, longe do corpo
    corre=asa((-.62, .72, .10), .82, umero=(.55, -.72, .30), antebraco=(.42, .55, .66), mao=(.52, -.72, -.30), sec1=(.30, -.75, -.62), sec2=(.42, -.72, -.55), prim1=(.53, -.725, -.395), prim2=(.55, -.72, -.36), prim3=(.61, -.70, -.26)))
QUADRO = {}


def prepara_asas():
    for L, sg in LADOS:
        for nome, a in ASAS.items():
            for b, d in a['d'].items():
                h, t, _ = B[b + L]; r = base(t - h, V(0, -1, 0)); QUADRO[nome, b + L] = base(F((d[0] * sg, d[1], d[2])), F((a['n'][0] * sg, a['n'][1], a['n'][2]))) @ r.T


PHI, PHC = 13.9, 28.1
def lateral(g): return rot(V(0, 0, 1), -g) @ V(1, 0, 0)
def dir_plano(g, yaw=0.): g = math.radians(g); return rot(V(0, 0, 1), yaw) @ V(0, -math.cos(g), math.sin(g))


class Pose:
    def __init__(s): s.abs = {}; s.r = {}; s.hip = V(0, 0, 0); s.esc = {}; s.raiz = (np.eye(3), V(0, 0, 0))
    def fk(s):
        R = {}; X = {}; S = {}
        for n, (h, _, p) in B.items():
            Rp, Xp, Sp = (R[p], X[p], S[p]) if p else (np.eye(3), None, 1.); R[n] = s.abs[n] if n in s.abs else Rp @ s.r.get(n, np.eye(3)); S[n] = Sp * s.esc.get(n, 1.)
            X[n] = h.copy() if p is None else Xp + Sp * (Rp @ (h - B[p][0])) + (s.hip if n == 'quadril' else 0)
        return R, X, S
    def perna(s, L, alvo, polo):
        R, X, _ = s.fk(); a, b, c = 'coxa' + L, 'tarso' + L, 'pe' + L; r1 = B[b][0] - B[a][0]; r2 = B[c][0] - B[b][0]; l1, l2 = np.linalg.norm(r1), np.linalg.norm(r2); d = alvo - X[a]; q = np.linalg.norm(d) / (l1 + l2); MED['perna'] = max(MED.get('perna', 0), q)
        D = min(max(np.linalg.norm(d), abs(l1 - l2) + .06), (l1 + l2) * .9985); d = unit(d); pl = unit(polo - d * (polo @ d)); ca = min(1, (l1 * l1 + D * D - l2 * l2) / (2 * l1 * D)); j = X[a] + d * l1 * ca + pl * l1 * math.sqrt(max(0, 1 - ca * ca)); f = X[a] + d * D
        w = np.cross(pl, d); s.abs[a] = base(j - X[a], w) @ base(r1, V(1, 0, 0)).T; s.abs[b] = base(f - j, w) @ base(r2, V(1, 0, 0)).T


# pescoço em repouso: S alto; armado: puxado para trás; bote: reto para a frente
S_ = (-8, 32, 78, 112, 124, 112, 84, 20); ARMA = (30, 88, 128, 152, 150, 118, 70, 10); BOTE = (20, 20, 18, 14, 8, 0, -10, -22); BAIXO = (13, 2, -14, -30, -45, -57, -65, -54); GUARDA_ = (0, 48, 92, 124, 132, 112, 74, 8); CORRE_ = (14, 34, 58, 82, 88, 74, 48, 6)
ATRASO = dict(hq=-.03, q=-.03, c=-.015, pE=0., pD=0., o=.045, m=.02, aE=.03, aD=.035, cd=.05, l=.0, of=0.)
REPOUSO = dict(hq=(0, 0, -.045), q=(0, 0, 0), c=(0, 0, 0), pE=(.10, .02, 0, 0, 6), pD=(.10, -.02, 0, 0, 6), n=S_, l=0., o=(0, 0, 0), m=0., cr=0., aE=('fechada', 'aberta', 0.), aD=('fechada', 'aberta', 0.), bE=(0, 0, 0), bD=(0, 0, 0), cd=(0, 0), pl=0., rq=(0, 0, 0), rp=(0, 0, 0))


def monta(chaves, T, t, laco=False, extra=None, volta=None):
    cheias = []; at = {**REPOUSO, **(volta or {})}
    for tk, d in chaves:
        if 'a' in d: d = {**d, 'aE': d['a'], 'aD': d['a']}; d.pop('a')
        if 'b' in d: d = {**d, 'bE': d['b'], 'bD': d['b']}; d.pop('b')
        at = {**at, **d}; cheias.append((tk, at))
    if laco: cheias.append((T, cheias[0][1]))
    x = np.array([k for k, _ in cheias]); v = {}; tempo = lambda atr: (t - atr) % T if laco else (T if t >= T else min(max(t - atr, 0), T))
    for c in REPOUSO:
        if c in ('aE', 'aD'):
            w = curva(tempo(ATRASO[c]), x, np.arange(len(x), dtype=float)); i = min(int(w), len(x) - 2); v[c] = (cheias[i][1][c], cheias[i + 1][1][c], w - i)
        else:
            a = np.array([np.atleast_1d(np.array(k[c], float)) for _, k in cheias]); q = np.array([curva(tempo(ATRASO.get(c, 0.) + (j * .011 if c == 'n' else 0)), x, a[:, j], T if laco and len(x) > 2 else 0) for j in range(a.shape[1])]); v[c] = q if len(q) > 1 else float(q[0])
    if extra: extra(v, t)
    return resolve(v, t)


def asa_em(k, b): n1, n2, m = k; return mescla(QUADRO[n1, b], QUADRO[n2, b], m), ASAS[n1]['esc'] * (1 - m) + ASAS[n2]['esc'] * m


def resolve(v, t):
    p = Pose(); p.hip = F(v['hq']); Rq = E(*v['q']); p.abs['quadril'] = Rq @ E(z=PHI); c = v['c']; Rp = Rq @ E(*c); p.abs['peito'] = Rp @ E(z=PHI)
    for i, ang in enumerate(v['n']):
        n = f'pescoco{i + 1}'; h, tt, _ = B[n]; k = (i + 1) / 8; yaw = v['l'] * k + (v['q'][2] + c[2]) * (1 - k); r = tt - h; g = PHI + (PHC - PHI) * min(1, i / 5); p.abs[n] = base(dir_plano(ang, yaw), rot(V(0, 0, 1), yaw) @ V(1, 0, 0)) @ base(r, lateral(g)).T
    o = v['o']; p.abs['cabeca'] = E(o[0], o[1], o[2] + v['l']) @ E(z=PHC); p.r['mandibula'] = rot(lateral(PHC), v['m']); p.r['crista'] = rot(lateral(PHC), -v['cr'])
    for (L, sg), a, b in zip(LADOS, (v['aE'], v['aD']), (v['bE'], v['bD'])):
        k1, k2, m = a; giro = Rp @ E(b[0], -sg * b[1], sg * b[2])      # b = inclina, ergue, varre para a frente
        for n in OSSOS_ASA: A1, e1 = asa_em(k1, n + L); A2, e2 = asa_em(k2, n + L); p.abs[n + L] = giro @ mescla(A1, A2, m)
        p.esc['umero' + L] = e1 * (1 - m) + e2 * m
        # as penas longas arrastam um pouco atrás do braço
        p.r['pluma' + L] = E(v['pl'] * .6, -sg * v['pl'], 0)
    p.r['pluma_T'] = E(-v['pl'], 0, 0); p.r['cauda1'] = E(v['cd'][0], 0, v['cd'][1]); p.r['cauda2'] = E(v['cd'][0] * .6, 0, v['cd'][1] * 1.2)
    for L, sg, q in (('_E', 1, v['pE']), ('_D', -1, v['pD'])):
        x, f, z, pit, yaw = q; Rf = E(z=sg * yaw); tornozelo = B['pe' + L][0]; bola = B['dedos' + L][0] - tornozelo; pp = max(0, pit); al = V(sg * x, -f + .06, tornozelo[2] + z); Rpit = E(x=pit)
        if pit > 0: al = al + Rf @ (bola - Rpit @ bola)
        p.perna(L, al, V(sg * .04, 1, .25)); p.abs['pe' + L] = Rf @ Rpit; fecha = max(0, -pit) if False else suave(.05, .16, z) * 38
        p.abs['dedos' + L] = Rf @ E(x=(0 if z < .02 else pit * .6 + fecha)); p.r['halux' + L] = E(x=-fecha * 1.1)
    p.raiz = (E(*v['rq']), F(v['rp'])); return p


# ------------------------------------------------------------------ clipes
A0 = lambda k: ('fechada', 'aberta', k)
def respira(T, k=1.):
    def f(v, t): r = onda(t, T); v['pl'] = v['pl'] + 2.5 * r * k; v['hq'] = v['hq'] + V(0, 0, .004 * r) * k; v['n'] = v['n'] + V(1, 1.5, 1, 0, -1, -2, -1, 0) * onda(t, T, -.15) * k; v['cd'] = v['cd'] + V(1.5 * onda(t, T, -.2), 0) * k
    return f


UMA = dict(hq=(-.075, .0, -.012), q=(0, 3, 0), pD=(.03, -.05, .27, 48, 0), pE=(.035, .01, 0, 0, 4))
def parado(t):
    """Descansa numa perna só, como flamingo; a cabeça olha em volta em pulinhos, como urubu."""
    T = 5.
    def olha(v, t): respira(2.5)(v, t); p = lambda a, b: suave(a, a + .12, t) - suave(b, b + .14, t); l = 32 * p(.9, 2.1) - 38 * p(2.5, 3.9); v['l'] = v['l'] + l; v['o'] = v['o'] + V(0, 9 * p(1.4, 2.1) - 8 * p(3.0, 3.9), 0); v['pD'] = v['pD'] + V(0, 0, .010 * onda(t, 2.5, .2), 4 * onda(t, 2.5), 0)
    return monta([(0, UMA), (2.5, UMA)], T, t, True, olha)
def guarda(t):
    """Em luta: duas pernas, joelhos soltos, asas entreabertas, pescoço armado balançando."""
    T = 1.2; G = dict(hq=(0, -.01, -.085), n=GUARDA_, a=A0(.34), pE=(.13, .05, 0, 0, 10), pD=(.13, -.06, 0, 0, 14), cr=22, cd=(-8, 0), m=5)
    def b(v, t): r = onda(t, T); v['hq'] = v['hq'] + V(.012 * onda(t, T * 2 if False else T), 0, .012 * onda(t, T / 2)); v['n'] = v['n'] + V(2, 4, 5, 4, 2, 0, -2, 0) * r; v['bE'] = v['bE'] + V(0, 4 * onda(t, T, -.2), 0); v['bD'] = v['bD'] + V(0, 4 * onda(t, T, -.25), 0); v['l'] = v['l'] + 5 * onda(t, T, .1); v['pl'] = v['pl'] + 4 * onda(t, T / 2, -.1)
    return monta([(0, G), (.6, G)], T, t, True, b)
def ciscar(t):
    """Baixa o pescoço até o chão, cata duas vezes e se ergue engolindo."""
    P = dict(hq=(0, .02, -.07), q=(16, 0, 0), pE=(.10, .06, 0, 0, 6), pD=(.10, -.06, 0, 0, 6)); D = {**P, 'n': BAIXO, 'o': (38, 0, 0)}
    def f(v, t): respira(4.2, .5)(v, t); a = suave(.95, 1.1, t) - suave(2.4, 2.55, t); v['m'] = v['m'] + 9 * a * max(0, onda(t, .16)); v['l'] = v['l'] + 14 * a * onda(t, 1.1)
    return monta([(0, UMA), (.45, dict(**{**P, 'q': (4, 0, 0), 'hq': (0, 0, -.05)})), (1.0, D), (1.35, dict(o=(46, 0, 0), n=tuple(x + 6 for x in BAIXO))), (1.6, D), (2.1, dict(n=tuple(x + 5 for x in BAIXO))), (2.4, D), (3.1, dict(hq=(0, 0, -.05), q=(0, 0, 0), n=tuple(x + 6 for x in S_), o=(-22, 0, 0), m=6)), (3.35, dict(m=0)), (3.55, dict(o=(-14, 0, 0))), (4.2, UMA | dict(n=S_, o=(0, 0, 0)))], 4.2, t, False, f)


def passada(t, T, comp, duty, alto, larg, volta, bate, meio=0.):
    """Trilha dos dois pés: apoio recua à velocidade do chão, balanço sobe com o tornozelo bem dobrado."""
    r = {}
    for c, f0 in (('pE', 0.), ('pD', .5)):
        u = (t / T + f0) % 1.
        if u < duty: k = u / duty; f = comp / 2 - comp * k; z = 0.; pit = volta * suave(.55, 1., k) - bate * (1 - suave(0, .18, k))
        else: k = (u - duty) / (1 - duty); f = -comp / 2 + comp * suave(0, 1, k) ; z = alto * math.sin(math.pi * k ** .85); pit = volta * (1 - suave(.15, .75, k)) + 30 * math.sin(math.pi * k) - bate * suave(.75, 1, k)
        r[c] = np.array((larg, f + meio, z, pit, 4))
    return r
T_ANDA, V_ANDA, T_CORRE, V_CORRE = .84, 1.05, .46, 5.4
def andar(t):
    """O corpo segue liso e a cabeça salta: fica parada no ar enquanto o corpo a alcança, depois se atira à frente."""
    T = T_ANDA
    def f(v, t):
        v.update(passada(t, T, .53, .60, .17, .045, 26, 6)); u = (t / (T / 2)) % 1.; s = (suave(0, .35, u) - u); v['n'] = v['n'] + V(0, -26, -30, -24, -16, -8, 0, 0) * s; v['hq'] = v['hq'] + V(.022 * onda(t, T, .05), 0, .010 * onda(t, T / 2, .1)); v['q'] = v['q'] + V(0, 2.5 * onda(t, T, .05), 5 * onda(t, T)); v['cd'] = v['cd'] + V(3 * onda(t, T / 2), 6 * onda(t, T, -.1)); v['pl'] = 3 * onda(t, T / 2, -.1)
    return monta([(0, dict(hq=(0, 0, -.075), q=(4, 0, 0), c=(2, 0, 0))), (T / 2, {})], T, t, True, f)
def correr(t):
    """Corrida de ema: passadas de dois metros e meio, com voo; asas soltas atrás, bico aberto, pescoço baixo para a frente."""
    T = T_CORRE
    def f(v, t):
        v.update(passada(t, T, .62, .27, .34, .05, 52, 10, -.02)); v['hq'] = v['hq'] + V(.014 * onda(t, T, .1), 0, .040 * onda(t, T / 2, -.32)); v['q'] = v['q'] + V(3 * onda(t, T / 2, .1), 3 * onda(t, T, .1), 7 * onda(t, T)); k = onda(t, T / 2, -.1); v['n'] = v['n'] + V(5, 7, 6, 2, -3, -6, -4, 0) * k; v['pl'] = 9 * onda(t, T / 2, -.15); w = onda(t, T, -.05); v['bE'] = v['bE'] + V(5 * k, 9 * k + 5 * w, 8 * w); v['bD'] = v['bD'] + V(5 * k, 9 * k - 5 * w, -8 * w); v['cd'] = v['cd'] + V(9 * k, 0); v['cr'] = 14 + 10 * k
    C = dict(hq=(0, .0, -.075), q=(17, 0, 0), c=(4, 0, 0), n=CORRE_, a=('corre', 'corre', 0.), o=(4, 0, 0), m=9, cd=(-22, 0)); return monta([(0, C), (T / 2, C)], T, t, True, f)
def notar(t):
    """Viu alguém: puxa o pescoço, escancara as asas e grita, batendo o pé."""
    def g(v, t): a = suave(.36, .44, t) - suave(.92, 1.05, t); v['o'] = v['o'] + V(2.2 * math.sin(t * 95), 0, 1.6 * math.sin(t * 77)) * a; v['m'] = v['m'] + 4 * a * math.sin(t * 60); w = a * 7 * math.sin(t * 24); v['bE'] = v['bE'] + V(0, w, 0); v['bD'] = v['bD'] + V(0, w, 0)
    G = dict(hq=(0, -.01, -.085), n=GUARDA_, a=A0(.34), pE=(.13, .05, 0, 0, 10), pD=(.13, -.06, 0, 0, 14), cr=22, cd=(-8, 0), m=5, o=(0, 0, 0), q=(0, 0, 0), c=(0, 0, 0))
    return monta([(0, UMA), (.18, dict(G, n=ARMA, a=A0(.5), hq=(0, -.05, -.14), o=(14, 0, 0), pD=(.12, -.04, .12, 20, 10))), (.40, dict(n=(20, 58, 84, 92, 84, 58, 30, 4), a=('alta', 'alta', 0.), hq=(0, .03, -.02), q=(-6, 0, 0), o=(-16, 0, 0), m=36, cr=46, pl=16, cd=(-20, 0), pD=(.15, -.04, 0, 0, 14))), (.60, dict(m=30, n=(20, 54, 80, 90, 84, 62, 34, 6))), (.90, dict(m=34, pl=12)), (1.25, dict(G, pl=0))], 1.25, t, False, g)
GU = dict(hq=(0, -.01, -.085), q=(0, 0, 0), c=(0, 0, 0), n=GUARDA_, a=A0(.34), pE=(.13, .05, 0, 0, 10), pD=(.13, -.06, 0, 0, 14), cr=22, cd=(-8, 0), m=5, o=(0, 0, 0), l=0., pl=0.)
def ataque_1(t):
    """Bicada de cima: arma o pescoço, abre as asas e crava o bico no alvo em 0,45 s."""
    return monta([(0, GU), (.26, dict(n=ARMA, hq=(0, -.11, -.12), q=(-9, 0, 0), a=A0(.85), b=(0, 12, 0), o=(18, 0, 0), m=20, cr=44, pl=9, cd=(10, 0), pE=(.12, .14, .10, -6, 8))), (.33, dict(hq=(0, -.09, -.12), pE=(.12, .24, .07, -6, 8))), (.45, dict(n=BOTE, hq=(0, .17, -.17), q=(19, 0, 0), c=(7, 0, 0), a=('corre', 'corre', 0.), b=(0, 16, -14), o=(27, 0, 0), m=27, pE=(.12, .30, 0, 0, 8), pD=(.13, -.14, 0, 34, 14), cd=(-26, 0), pl=-6)), (.50, dict(n=tuple(x - 7 for x in BOTE), m=0, o=(33, 0, 0))), (.60, dict(n=(8, 14, 20, 22, 16, 4, -10, -20))), (.98, dict(GU, b=(0, 0, 0)))], 1., t)
def ataque_2(t):
    """Duas bicadas curtas de lado, tomando impulso com a asa: a primeira engana, a segunda acerta."""
    return monta([(0, GU), (.12, dict(n=tuple(x + 12 for x in GUARDA_), l=26, q=(0, 0, 14), hq=(.03, -.05, -.10), m=16, aE=A0(.7))), (.22, dict(n=(8, 26, 46, 58, 54, 38, 14, -8), l=14, hq=(.02, .05, -.12), q=(9, 0, 6), o=(18, 0, 0), m=3, pE=(.13, .12, 0, 0, 10))), (.33, dict(n=tuple(x + 6 for x in ARMA), l=-24, q=(-5, 0, -16), hq=(-.03, -.05, -.11), m=22, o=(10, -12, 0), aD=A0(.9), aE=A0(.45), bD=(0, 14, 0), pD=(.13, .02, .09, 0, 12))), (.45, dict(n=(16, 16, 12, 6, -2, -10, -18, -28), l=6, q=(18, 0, 8), c=(6, 0, 4), hq=(0, .16, -.17), o=(30, 10, 0), m=24, a=('corre', 'corre', 0.), bD=(0, 10, -16), pD=(.13, .24, 0, 0, 12), pE=(.13, -.10, 0, 30, 10), cd=(-22, 0))), (.50, dict(m=0, o=(36, 10, 0))), (.62, dict(n=(8, 14, 20, 22, 16, 4, -10, -20))), (.98, dict(GU, b=(0, 0, 0)))], 1., t)
def ferido(t): return monta([(0, GU), (.09, dict(n=(20, 70, 120, 150, 160, 140, 96, 40), hq=(0, -.10, -.13), q=(-10, 5, 10), o=(-30, 16, 18), m=30, a=A0(.9), b=(0, 16, 0), pl=18, cr=40)), (.22, dict(n=GUARDA_, o=(6, -8, -8), m=14, pl=-5)), (.5, dict(GU, b=(0, 0, 0)))], .5, t)
def atordoado(t):
    """Pernas bambas e abertas, uma asa arrastando, a cabeça rodando pendurada."""
    T = 2.; P = dict(hq=(0, -.02, -.20), q=(12, 0, 0), n=(4, 18, 34, 40, 26, -4, -36, -58), o=(48, 0, 0), m=14, aE=A0(.55), aD=A0(.8), bE=(8, -22, 0), bD=(8, -30, 0), pE=(.19, .08, 0, 0, 24), pD=(.18, -.07, 0, 0, 26))
    def f(v, t): c, s = onda(t, T, .25), onda(t, T); v['l'] = v['l'] + 26 * s; v['n'] = v['n'] + V(1, 3, 5, 7, 8, 9, 9, 6) * c; v['o'] = v['o'] + V(8 * c, 16 * s, 0); v['hq'] = v['hq'] + V(.035 * onda(t, T, -.1), .015 * c, .012 * onda(t, T / 2)); v['q'] = v['q'] + V(2 * c, 5 * onda(t, T, -.1), 0); v['pl'] = 4 * c
    return monta([(0, P), (1., P)], T, t, True, f)
def morrer(t):
    """O pescoço chicoteia para trás, as asas batem uma vez, as pernas cedem e ele tomba de lado; o pescoço cai por último."""
    DEIT = dict(rq=(0, 0, 0), hq=(.06, .02, -.655), q=(-4, 76, 0), c=(4, 4, 0), n=(-14, -12, -8, -4, -2, 0, -4, -8), o=(8, 74, 0), l=20, m=16, aE=A0(.42), aD=A0(.25), bE=(0, -10, 0), bD=(0, 4, 0), pE=(.62, -.10, .02, 60, -10), pD=(-.58, .16, .16, 50, 0), cr=0, pl=-6, cd=(6, 0))
    return monta([(0, GU), (.13, dict(n=(30, 88, 130, 158, 170, 158, 120, 70), o=(-50, 10, 0), m=38, hq=(0, -.08, -.09), q=(-14, 0, 0), a=('alta', 'alta', 0.), pl=20, cr=46)), (.40, dict(n=(24, 60, 90, 104, 100, 80, 50, 20), o=(-10, 12, 10), hq=(0, -.06, -.26), q=(4, 10, 0), a=A0(1.), m=26, pE=(.17, .10, 0, 0, 20), pD=(.16, -.10, 0, 20, 20))), (.72, dict(n=(20, 44, 64, 74, 66, 44, 20, 0), hq=(.05, 0, -.50), q=(6, 38, 0), o=(10, 30, 0), pE=(.32, .04, 0, 20, 10), pD=(.02, .06, .04, 20, 0), a=A0(.7))), (.98, {**DEIT, 'n': (22, 36, 46, 48, 40, 26, 10, 0), 'o': (0, 50, 0)}), (1.06, dict(hq=(.06, .02, -.632))), (1.16, dict(hq=(.06, .02, -.655))), (1.34, dict(n=DEIT['n'], o=DEIT['o'], m=24)), (1.42, dict(n=(-8, -6, -2, 2, 4, 5, 0, -6))), (1.54, DEIT), (1.9, dict(m=10))], 1.9, t)
def voar(t):
    """Voo de partida e de chegada: pescoço esticado, pernas para trás, batidas largas."""
    T = .56; P = dict(hq=(0, 0, .10), q=(34, 0, 0), n=(10, 12, 14, 12, 8, 4, 0, -4), o=(2, 0, 0), cd=(-34, 0), pE=(.05, -.62, .38, 100, 0), pD=(.05, -.66, .36, 100, 0), pl=-4, m=3)
    def f(v, t): v['hq'] = v['hq'] + V(0, 0, -.055 * onda(t, T, .20)); v['q'] = v['q'] + V(3 * onda(t, T, .1), 0, 0); v['cd'] = v['cd'] + V(7 * onda(t, T, .1), 0); v['n'] = v['n'] + V(-3, -3, -2, 0, 1, 2, 2, 0) * onda(t, T, .15)
    return monta([(0, dict(P, a=('voo_cima', 'voo_cima', 0.), q=(34, 0, 0))), (.27, dict(a=('voo_baixo', 'voo_baixo', 0.)))], T, t, True, f)


CLIPES = dict(parado=(parado, 5.), ciscar=(ciscar, 4.2), guarda=(guarda, 1.2), andar=(andar, T_ANDA), correr=(correr, T_CORRE), notar=(notar, 1.25), ataque_1=(ataque_1, 1.), ataque_2=(ataque_2, 1.), ferido=(ferido, .5), atordoado=(atordoado, 2.), morrer=(morrer, 1.9), voar=(voar, .56))


def grava(ro, rest, nome, f, T):
    n = int(round(T * FPS)); ossos = list(B); Q = np.zeros((n + 1, len(ossos), 4)); D = {'raiz': np.zeros((n + 1, 3)), 'quadril': np.zeros((n + 1, 3))}; S = {b: np.ones(n + 1) for b in ('umero_E', 'umero_D')}; MED.clear(); alc = -9; chao = 9; bico = 9
    for i in range(n + 1):
        p = f(min(i / FPS, T) if n / FPS >= T - 1e-6 else i / n * T); R0, X0 = p.raiz; R, X, _ = p.fk()
        for j, b in enumerate(ossos):
            pai = B[b][2]; L = R0 if pai is None else (R[pai].T @ R[b]); q = np.array(quat(rest[b].T @ L @ rest[b]))
            if i and q @ Q[i - 1, j] < 0: q = -q
            Q[i, j] = q
        for b in S: S[b][i] = p.esc[b]
        D['raiz'][i] = rest['raiz'].T @ X0; D['quadril'][i] = rest['quadril'].T @ p.hip; pt = X['cabeca'] + R['cabeca'] @ (V(-.225, -.535, 1.335) - B['cabeca'][0]); alc = max(alc, -pt[1]); bico = min(bico, pt[2]); chao = min(chao, min(X['pe' + L][2] for L in ('_E', '_D')))
    ac = bpy.data.actions.new('flamirubu_' + nome); ac.use_fake_user = True; ro.animation_data.action = ac; fr = np.arange(n + 1, dtype=float)
    def linha(cam, k, y, g): c = ac.fcurves.new(cam, index=k, action_group=g); c.keyframe_points.add(n + 1); c.keyframe_points.foreach_set('co', np.stack([fr, y], 1).ravel()); c.keyframe_points.foreach_set('interpolation', [1] * (n + 1)); c.update()
    for j, b in enumerate(ossos):
        for k in range(4): linha(f'pose.bones["{b}"].rotation_quaternion', k, Q[:, j, k], b)
        for k in range(3):
            if b in D: linha(f'pose.bones["{b}"].location', k, D[b][:, k], b)
            if b in S: linha(f'pose.bones["{b}"].scale', k, S[b], b)
    print(f"[fla] {nome}: perna {MED['perna']:.2f}, bico alcança {alc:.2f} m, tornozelo mais baixo {chao:.3f}, bico {bico:.2f}"); return ac, n


if __name__ == '__main__':
    ro = bpy.data.objects['flamirubu_rig']; rest = {b.name: np.array(b.matrix_local.to_3x3()) for b in ro.data.bones}
    B.update(sorted(((b.name, (np.array(b.head_local), np.array(b.tail_local), b.parent.name if b.parent else None)) for b in ro.data.bones), key=lambda kv: len(ro.data.bones[kv[0]].parent_recursive))); prepara_asas()
    arg = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; sc = bpy.context.scene; sc.render.fps = FPS; ro.animation_data_create()
    for b in ro.pose.bones: b.rotation_mode = 'QUATERNION'
    acoes = {nome: grava(ro, rest, nome, f, T) for nome, (f, T) in CLIPES.items()}; bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'flamirubu_anim.blend'))
    if '--sem-fbx' not in arg:
        comum = dict(use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type='NONE')
        def sel(*x):
            bpy.ops.object.select_all(action='DESELECT')
            for y in x: y.hide_set(False); y.hide_viewport = False; y.hide_render = False; y.select_set(True)
            bpy.context.view_layer.objects.active = x[0]
        os.makedirs(os.path.join(JOGO, 'Animacoes'), exist_ok=True); ro.animation_data.action = None
        for b in ro.pose.bones: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0); b.scale = (1, 1, 1)
        sel(ro, bpy.data.objects['flamirubu'], bpy.data.objects['flamirubu_lod']); bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'flamirubu.fbx'), bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', **comum); shutil.copy(os.path.join(OUT, 'flamirubu_cor.png'), os.path.join(JOGO, 'flamirubu_cor.png')); sel(ro)
        for nome, (ac, n) in acoes.items():
            ro.animation_data.action = ac; sc.frame_start = 0; sc.frame_end = n
            bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'Animacoes', f'flamirubu_{nome}.fbx'), bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0., bake_anim_step=1., object_types={'ARMATURE'}, **comum)
    print('[fla] clipes', len(acoes))
