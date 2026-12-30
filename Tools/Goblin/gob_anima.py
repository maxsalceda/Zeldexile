"""Animações do goblin, escritas à mão como poses e curvas, com cinemática própria e IK das pernas e do braço.
Cada osso recebe uma rotação em eixos do modelo (x = esquerda, -y = frente, z = cima), aplicada sobre a do pai.
Uso: blender -b goblin.blend --python gob_anima.py   -> exporta os FBX para o jogo e salva goblin_anim.blend"""
import math, os, sys
import numpy as np
import bpy
from mathutils import Matrix, Quaternion, Vector
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI)
import gob_sdf as G, gob_pesos as W
from gob_sdf import V, unit
B = W.BONES; FPS = 30
OUT = os.environ.get('GOB_SAIDA') or os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'goblin'))
JOGO = os.path.abspath(os.path.join(AQUI, '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned'))


def rot(ax, g):
    a = unit(np.asarray(ax, float)); t = math.radians(g); c, s = math.cos(t), math.sin(t); x, y, z = a
    K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]]); return np.eye(3) * c + s * K + (1 - c) * np.outer(a, a)
def E(x=0, y=0, z=0):
    """x>0 inclina para a frente; y>0 tomba para a esquerda do goblin; z>0 vira para a esquerda dele."""
    return rot(V(0, 0, 1), z) @ rot(V(0, 1, 0), y) @ rot(V(1, 0, 0), x)
def base(d, n): d = unit(d); n = unit(n - d * (n @ d)); return np.stack([d, n, np.cross(d, n)], 1)
def curva(t, *ks, laco=0):
    """Valor em t de chaves (tempo, valor) com tangentes suaves (Catmull-Rom monotônica)."""
    ks = sorted(ks, key=lambda k: k[0]); x = np.array([k[0] for k in ks], float); y = np.array([k[1] for k in ks], float)
    if laco: x = np.concatenate([[x[-1] - laco], x, [x[0] + laco]]); y = np.concatenate([[y[-1]], y, [y[0]]])
    if t <= x[0]: return float(y[0])
    if t >= x[-1]: return float(y[-1])
    i = int(np.searchsorted(x, t) - 1); h = np.diff(x); d = np.diff(y) / h; m = np.zeros(len(x))
    for j in range(1, len(x) - 1):
        if d[j - 1] * d[j] > 0: m[j] = 2 * d[j - 1] * d[j] / (d[j - 1] + d[j])
    if laco: m[0] = m[-2] if len(x) > 2 else 0; m[-1] = m[1]
    s = (t - x[i]) / h[i]
    return float((2 * s ** 3 - 3 * s * s + 1) * y[i] + (s ** 3 - 2 * s * s + s) * h[i] * m[i] + (-2 * s ** 3 + 3 * s * s) * y[i + 1] + (s ** 3 - s * s) * h[i] * m[i + 1])


class Pose:
    """Quadro: rotações locais (eixos do modelo) e deslocamento do quadril/raiz; as IK resolvem no fim."""
    def __init__(s): s.r = {}; s.hip = V(0, 0, 0); s.raiz = V(0, 0, 0); s.pes = {}; s.maos = {}; s.piscar = 0.
    def add(s, osso, R): s.r[osso] = R @ s.r.get(osso, np.eye(3))
    def par(s, osso, x=0, y=0, z=0):  # espelhado nos dois lados
        s.add(osso + '_E', E(x, y, z)); s.add(osso + '_D', E(x, -y, -z))
    def fk(s):
        R = {}; X = {}
        for n, (h, _, p) in B.items():
            L = s.r.get(n, np.eye(3))
            if p is None: R[n] = L; X[n] = h + s.raiz
            else: R[n] = R[p] @ L; X[n] = X[p] + R[p] @ (h - B[p][0]) + (R[p] @ s.hip if n == 'quadril' else 0)
        return R, X
    def ik(s, a, b, c, alvo, polo):
        """Dois ossos: a→b→c até o alvo; polo = direção para onde a junta do meio aponta."""
        R, X = s.fk(); p = B[a][2]; l1 = np.linalg.norm(B[b][0] - B[a][0]); l2 = np.linalg.norm(B[c][0] - B[b][0])
        d = alvo - X[a]; D = min(np.linalg.norm(d), (l1 + l2) * .9985); d = unit(d); pl = unit(polo - d * (polo @ d)); ca = (l1 * l1 + D * D - l2 * l2) / (2 * l1 * D)
        j = X[a] + d * l1 * ca + pl * l1 * math.sqrt(max(0, 1 - ca * ca)); f = X[a] + d * D
        r1 = B[b][0] - B[a][0]; r2 = B[c][0] - B[b][0]; rn = np.cross(r1, r2); wn = np.cross(j - X[a], f - j)
        Ra = base(j - X[a], wn) @ base(r1, rn).T; Rb = base(f - j, wn) @ base(r2, rn).T
        s.r[a] = R[p].T @ Ra; s.r[b] = Ra.T @ Rb; return Rb
    def resolve(s):
        for L, (pos, pitch, yaw, dedo) in s.pes.items():
            R = s.ik('coxa' + L, 'canela' + L, 'pe' + L, pos, E(z=yaw * .7) @ V(.10 if L == '_E' else -.10, -1, 0))
            s.r['pe' + L] = R.T @ E(x=pitch, z=yaw); s.r['dedosp' + L] = E(x=dedo)
        for L, (pos, polo, Rm) in s.maos.items():
            R = s.ik('braco' + L, 'antebraco' + L, 'mao' + L, pos, polo)
            if Rm is not None: s.r['mao' + L] = R.T @ Rm
        if s.piscar:
            for L in ('_E', '_D'): s.add('palpebra' + L, E(x=54 * s.piscar))
        for m, f in (('ombro', 'braco'), ('cotovelo', 'antebraco'), ('joelho', 'canela')):  # meia-junta: metade da dobra
            for L in ('_E', '_D'):
                if f + L in s.r: s.r[m + L] = np.array(Quaternion().slerp(Matrix(s.r[f + L].tolist()).to_quaternion(), .5).to_matrix())
        return s.fk()


ANK = {'_E': B['pe_E'][0], '_D': B['pe_D'][0]}
def pe(p, L, x=0., y=0., z=0., pitch=0., yaw=0., dedo=0.):
    """Pé no chão: x para fora, y para a frente, z de altura; gira em torno da bola quando o calcanhar sobe."""
    s = 1 if L == '_E' else -1; a = ANK[L] + V(x * s, -y, z)
    if pitch > 0: bola = B['dedosp' + L][0] - ANK[L]; a = a + bola - E(x=pitch) @ bola
    p.pes[L] = (a, pitch, yaw * s, dedo if dedo else (-pitch if pitch > 0 else 0))


def punho(p, L='_D', f=1.):
    """Fecha os dedos em volta do cabo (a = eixo transversal da palma)."""
    s = 1 if L == '_E' else -1; ax = G.HF * V(s, 1, 1) * 1.; sg = np.cross(G.HD, G.HN) @ G.HF
    for i in (1, 2, 3):
        for seg, g in (('a', 62), ('b', 78)): p.add(f'dedo{i}{seg}{L}', rot(ax, g * f * sg * s))
    eixo = G.HD * V(s, 1, 1); p.add('polegar1' + L, rot(eixo, 38 * f * s * sg)); p.add('polegar2' + L, rot(eixo, 30 * f * s * sg))


def corcunda(p, q=1.):
    """Postura de base: agachado, tronco à frente, cabeça erguida, braços soltos à frente."""
    p.hip = V(0, .035, -.045) * q; p.add('quadril', E(x=8 * q)); p.add('coluna', E(x=9 * q)); p.add('torax', E(x=11 * q)); p.add('pescoco', E(x=-8 * q)); p.add('cabeca', E(x=-17 * q))
    p.par('braco', x=-16 * q, y=22 * q); p.par('antebraco', x=-34 * q, z=-6 * q); punho(p, '_D'); punho(p, '_E', .30)
    p.par('orelha1', z=10 * q)


def solto(p, t, per, amp=1., fase=0.):
    """Movimento secundário: orelhas, broto, capa e crina atrasados em relação ao corpo."""
    w = 2 * math.pi / per
    p.par('orelha1', y=-3.0 * amp * math.sin(w * t + fase - .6), z=3 * amp * math.sin(w * t + fase - .9)); p.par('orelha2', y=-5 * amp * math.sin(w * t + fase - 1.3), z=5 * amp * math.sin(w * t + fase - 1.6))
    p.add('broto', E(x=7 * amp * math.sin(w * t + fase - 1.2), y=4 * amp * math.sin(w * t + fase - .4)))
    for n, k in (('capa_M', 0), ('capa_E', .4), ('capa_D', -.4)): p.add(n, E(x=-(3 + 4 * amp * (1 + math.sin(w * t + fase - 1.0 + k)) * .5)))


def onda(t, per, f=0.): return math.sin(2 * math.pi * (t / per + f))


# -------------------------------------------------------------------- clipes
def parado(t):
    T = 3.2; p = Pose(); corcunda(p); r = onda(t, T); r2 = onda(t, T / 2)
    p.hip += V(.012 * onda(t, T, .1), 0, -.006 + .006 * r2); p.add('torax', E(x=1.8 * r2, y=1.2 * onda(t, T, .1))); p.add('coluna', E(x=-1 * r2))
    olha = curva(t, (0, 0), (.9, 0), (1.15, 26), (1.75, 24), (2.0, -18), (2.6, -16), (2.9, 0), laco=T); p.add('pescoco', E(z=olha * .35)); p.add('cabeca', E(z=olha * .65, y=olha * .18, x=-2 * r2))
    p.par('olho', z=0); p.add('olho_E', E(z=olha * .25)); p.add('olho_D', E(z=olha * .25)); p.par('braco', x=2.5 * onda(t, T / 2, -.1), y=1.5 * r2); p.par('antebraco', x=-3 * onda(t, T / 2, -.15)); solto(p, t, T / 2, .6)
    tique = curva(t, (.95, 0), (1.05, 1), (1.15, 0), (1.22, .8), (1.34, 0)); p.add('orelha1_E', E(z=24 * tique)); p.add('orelha2_E', E(z=18 * tique)); p.add('mandibula', E(x=2 + 1.5 * r2))
    p.piscar = max(curva(t, (.96, 0), (1.03, 1), (1.12, 0)), curva(t, (2.55, 0), (2.62, 1), (2.72, 0))); pe(p, '_E', .015, .035, yaw=14); pe(p, '_D', .02, -.02, yaw=20); return p


def fuca(t):
    """Tédio: fareja o ar, coça a barriga com a mão livre e espia em volta."""
    T = 4.0; p = Pose(); corcunda(p); k = curva(t, (0, 0), (.5, 1), (1.7, 1), (2.1, 0), (4, 0)); c = curva(t, (0, 0), (1.9, 0), (2.4, 1), (3.5, 1), (4.0, 0)); r2 = onda(t, 1.6)
    far = math.sin(t * 22) * k * curva(t, (.5, 0), (.7, 1), (1.1, .2), (1.3, 1), (1.6, 0)); p.hip += V(.015 * k - .02 * c, 0, .015 * k + .004 * r2); p.add('quadril', E(y=-2 * c)); p.add('coluna', E(x=-6 * k)); p.add('torax', E(x=-7 * k + 1.5 * r2 + 3 * c))
    z = curva(t, (0, 0), (.6, 20), (1.2, -14), (1.7, -10), (2.2, 0)); p.add('pescoco', E(x=-5 * k, z=z * .4)); p.add('cabeca', E(x=-12 * k + far * 2.4 + 10 * c, z=z * .6, y=6 * c)); solto(p, t, 1.6, .6); p.par('orelha1', z=-12 * k)
    coc = math.sin(t * 19) * curva(t, (2.3, 0), (2.5, 1), (3.35, 1), (3.5, 0)); p.add('mandibula', E(x=3 + 4 * c))
    if c > .001:
        R, X = p.fk(); m0 = X['mao_E']; alvo = X['coluna'] + R['coluna'] @ (V(.085, -.195, .575) - B['coluna'][0]) + V(.018 * coc, 0, .022 * coc); R_, X_ = p.fk()
        p.maos['_E'] = (m0 + (alvo - m0) * c, V(1, .4, -.4), None); p.add('mao_E', E(z=38 * c, x=14 * coc))
    p.piscar = max(curva(t, (2.2, 0), (2.3, 1), (2.4, 0)), .45 * c); pe(p, '_E', .015, .035, yaw=14); pe(p, '_D', .02, -.02, yaw=20); return p


def passada(t, T, vel, alto, apoio, agacha, largura, pend, quica):
    """Ciclo com pés travados no chão: durante o apoio o pé recua na velocidade do jogo."""
    p = Pose(); corcunda(p); f = t / T; passo = vel * T * apoio
    for L, o in (('_E', 0.), ('_D', .5)):
        u = (f + o) % 1.
        if u < apoio:
            s = u / apoio; y = passo * (.5 - s); z = 0; pit = curva(s, (0, -16), (.18, 0), (.60, 0), (1, 42))
        else:
            s = (u - apoio) / (1 - apoio); e = s * s * (3 - 2 * s); y = passo * (-.5 + e) ; z = alto * math.sin(math.pi * min(1, s * 1.02)) ** .9; pit = curva(s, (0, 42), (.35, 50), (.80, -14), (1, -16))
        pe(p, L, largura, y - .02, z if pit > 0 else z + .10 * math.sin(math.radians(-pit)) * (1 if u >= apoio else 1), pitch=pit, yaw=8)
    c = math.cos(2 * math.pi * f); p.hip += V(pend * math.sin(2 * math.pi * f), 0, -agacha + quica * math.cos(4 * math.pi * (f - .03)) * -1)
    return p, c


def andar(t):
    T = .72; p, c = passada(t, T, 1.6, .075, .60, .030, -.012, .018, .010); f = t / T
    p.add('quadril', E(z=-9 * c, y=3 * math.sin(2 * math.pi * f))); p.add('coluna', E(z=7 * c, y=-2 * math.sin(2 * math.pi * f))); p.add('torax', E(z=11 * c, x=3)); p.add('cabeca', E(z=-8 * c, x=2 * onda(t, T / 2)))
    for L, s in (('_E', 1), ('_D', -1)): p.add('braco' + L, E(x=s * 20 * c)); p.add('antebraco' + L, E(x=-10 + s * 10 * math.cos(2 * math.pi * f - .6)))
    solto(p, t, T / 2, 1.); p.add('mandibula', E(x=2)); return p


def correr(t):
    T = .50; p, c = passada(t, T, 3.2, .16, .42, .035, -.018, .012, .022); f = t / T
    p.add('quadril', E(x=10, z=-13 * c)); p.add('coluna', E(x=5, z=9 * c)); p.add('torax', E(x=4, z=15 * c)); p.add('pescoco', E(x=-8)); p.add('cabeca', E(x=-9, z=-10 * c))
    p.add('braco_E', E(x=44 * c - 6, y=10)); p.add('antebraco_E', E(x=-42 + 18 * math.cos(2 * math.pi * f - .7)))
    p.add('braco_D', E(x=-22 * c - 58, y=-26)); p.add('antebraco_D', E(x=-50 - 8 * c)); p.add('mao_D', E(x=-10))   # porrete erguido, pronto para bater
    solto(p, t, T / 2, 1.8); p.par('orelha1', z=26); p.par('orelha2', z=12)
    for n in ('capa_M', 'capa_E', 'capa_D'): p.add(n, E(x=-22))
    p.add('mandibula', E(x=13 + 3 * onda(t, T / 2))); return p


def notar(t):
    """Susto, salto e provocação batendo o porrete no ar."""
    p = Pose(); corcunda(p); j = curva(t, (0, 0), (.10, -.06), (.24, .12), (.38, 0), (.46, -.05), (.60, 0)); a = curva(t, (0, 0), (.22, 1), (.95, 1), (1.2, 0)); s = curva(t, (0, 0), (.18, 1), (.45, .2), (.6, 0))
    p.hip += V(0, 0, min(j, .02)); p.raiz = V(0, 0, max(j, 0)); p.add('coluna', E(x=-10 * s)); p.add('torax', E(x=-12 * s - 4 * a)); p.add('cabeca', E(x=-6 * s, y=8 * a * onda(t, .42)))
    p.add('braco_D', E(x=-92 * a + 16 * a * onda(t, .28), y=-20 * a)); p.add('antebraco_D', E(x=-34 * a + 22 * a * onda(t, .28, -.12))); p.add('braco_E', E(x=-34 * a, y=34 * a)); p.add('antebraco_E', E(x=-40 * a)); punho(p, '_E', -.35 * a)
    p.par('orelha1', z=-30 * s - 8 * a, y=-14 * s); solto(p, t, .42, .9 * a); p.add('mandibula', E(x=24 * a)); p.add('broto', E(x=-26 * s)); p.par('palpebra', x=-10 * s)
    pe(p, '_E', .03 * a, .035, yaw=16, pitch=24 * max(j, 0) / .12); pe(p, '_D', .03 * a, -.02, yaw=20, pitch=24 * max(j, 0) / .12)
    if p.raiz[2] > 0:
        for L in p.pes: q = p.pes[L]; p.pes[L] = (q[0] + p.raiz * 1., *q[1:])
    return p


def ataque_1(t):
    """Pancada de cima para baixo. O golpe cai em 0,60 s, quando o jogo aplica o dano."""
    p = Pose(); corcunda(p); w = curva(t, (0, 0), (.30, 1), (.47, 1.10), (.60, -1), (.78, -1.06), (1.05, 0)); g = curva(t, (.30, 0), (.47, 0), (.60, 1), (.80, 1), (1.05, 0)); pr = max(w, 0); tr = max(-w, 0)
    p.hip += V(0, .05 * pr - .10 * g, .02 * pr - .075 * g); p.add('quadril', E(x=-6 * pr + 9 * tr, z=-14 * pr + 14 * tr)); p.add('coluna', E(x=-12 * pr + 11 * tr, z=-9 * pr + 8 * tr)); p.add('torax', E(x=-14 * pr + 13 * tr, z=-14 * pr + 14 * tr)); p.add('pescoco', E(x=6 * pr - 8 * tr, z=14 * pr - 12 * tr)); p.add('cabeca', E(x=4 * pr - 14 * tr, z=16 * pr - 14 * tr))
    p.add('braco_D', E(x=-134 * pr - 74 * tr, y=-24 * pr + 16 * tr)); p.add('antebraco_D', E(x=-52 * pr + 26 * tr)); p.add('mao_D', E(x=-24 * pr + 64 * tr)); p.add('braco_E', E(x=-42 * pr + 40 * tr, y=14)); p.add('antebraco_E', E(x=-24 * pr)); punho(p, '_E', .3 * pr)
    p.add('mandibula', E(x=5 * pr + 26 * tr)); p.par('orelha1', z=20 * pr - 14 * tr); p.par('orelha2', z=16 * pr - 18 * tr); p.add('broto', E(x=-20 * pr + 34 * tr))
    for n in ('capa_M', 'capa_E', 'capa_D'): p.add(n, E(x=-4 - 18 * tr + 4 * pr))
    tr_p = curva(t, (.34, 0), (.56, 1), (.85, 1), (1.05, 0)); lev = math.sin(math.pi * min(max((t - .34) / .22, 0), 1)); pe(p, '_E', .02, .035 + .13 * tr_p, .05 * lev, yaw=10); pe(p, '_D', .02, -.02, pitch=34 * g, yaw=18); return p


def ataque_2(t):
    """Varrida de fora para dentro, com giro do quadril; mesmo instante de contato."""
    p = Pose(); corcunda(p); w = curva(t, (0, 0), (.32, 1), (.48, 1.08), (.60, -.55), (.74, -1.15), (.90, -.9), (1.12, 0)); g = curva(t, (.46, 0), (.62, 1), (.86, 1), (1.12, 0)); pr = max(w, 0); tr = max(-w, 0); b = curva(t, (0, 0), (.32, 1), (.80, 1), (1.12, 0))
    p.hip += V(-.03 * pr + .03 * tr, .02 * pr - .07 * g, -.035 * b); p.add('quadril', E(z=-24 * pr + 22 * tr, x=6 * tr)); p.add('coluna', E(z=-16 * pr + 16 * tr, x=4 * b)); p.add('torax', E(z=-24 * pr + 26 * tr, y=-6 * pr + 6 * tr)); p.add('pescoco', E(z=26 * pr - 24 * tr)); p.add('cabeca', E(z=30 * pr - 30 * tr, x=-6 * b))
    p.add('braco_D', rot(V(0, 0, 1), -34 * pr + 62 * tr) @ E(x=-30 * b, y=-46 * b)); p.add('antebraco_D', E(x=-46 * pr + 8 * tr)); p.add('mao_D', E(z=-22 * pr + 26 * tr)); p.add('braco_E', E(x=-22 * pr + 34 * tr, y=24 * b)); p.add('antebraco_E', E(x=-22 * b)); punho(p, '_E', .2 * b)
    p.add('mandibula', E(x=4 * pr + 22 * tr)); p.par('orelha1', z=18 * pr - 6 * tr); p.add('orelha2_E', E(z=-14 * tr)); p.add('orelha2_D', E(z=-14 * tr)); p.add('broto', E(y=-16 * pr + 28 * tr))
    for n in ('capa_M', 'capa_E', 'capa_D'): p.add(n, E(x=-4 - 12 * g, y=-8 * tr + 6 * pr))
    tr_p = curva(t, (.40, 0), (.60, 1), (.88, 1), (1.12, 0)); lev = math.sin(math.pi * min(max((t - .40) / .20, 0), 1)); pe(p, '_D', .03, -.02 + .12 * tr_p, .045 * lev, yaw=22); pe(p, '_E', .03, .035, pitch=22 * g, yaw=12); return p


def ferido(t):
    p = Pose(); corcunda(p); k = curva(t, (0, 0), (.06, 1), (.16, .8), (.45, 0)); r = curva(t, (0, 0), (.10, 1), (.24, -.4), (.45, 0)); p.hip += V(0, .07 * k, -.03 * k); p.add('coluna', E(x=-14 * k, z=10 * k)); p.add('torax', E(x=-18 * k, z=14 * k)); p.add('pescoco', E(x=14 * k)); p.add('cabeca', E(x=-22 * r, z=-16 * k, y=10 * k))
    p.par('braco', x=-30 * k, y=26 * k); p.par('antebraco', x=-40 * k); p.add('mandibula', E(x=22 * k)); p.par('orelha1', z=34 * k); p.par('orelha2', z=26 * r); p.add('broto', E(x=-30 * r)); p.piscar = min(1, k * 1.1)
    pe(p, '_E', .02, .035 - .03 * k, yaw=14); pe(p, '_D', .03, -.02 - .07 * k, .02 * k, yaw=20); return p


def atordoado(t):
    T = 1.4; p = Pose(); corcunda(p); c, s = onda(t, T, .25), onda(t, T); p.hip += V(.030 * s, .02 * c, -.05); p.add('quadril', E(y=4 * s, x=3 * c)); p.add('coluna', E(x=1 + 4 * c, y=5 * s)); p.add('torax', E(x=-2, y=5 * s)); p.add('pescoco', E(x=4, y=8 * s)); p.add('cabeca', E(x=3 + 10 * c, y=16 * s, z=8 * c))
    p.par('braco', x=14, y=-12); p.par('antebraco', x=22); p.add('braco_E', E(x=8 * s)); p.add('braco_D', E(x=-8 * s)); p.par('orelha1', y=26, z=8); p.par('orelha2', y=14); solto(p, t, T, 1.4); p.add('mandibula', E(x=16)); p.piscar = .55 + .15 * c
    p.add('olho_E', E(z=14 * c, x=10 * s)); p.add('olho_D', E(z=-14 * c, x=-10 * s)); pe(p, '_E', .05, .05, yaw=20); pe(p, '_D', .05, -.03, yaw=24); return p


def dormir(t):
    """Sentado, abraçado ao porrete, roncando."""
    T = 3.6; p = Pose(); corcunda(p, .8); r = onda(t, T); p.hip = V(0, .10, -.385 + .004 * r); p.r['quadril'] = E(x=-16); p.add('coluna', E(x=20 + 1.5 * r)); p.add('torax', E(x=14 - 4 * r)); p.add('pescoco', E(x=8, y=5)); p.add('cabeca', E(x=14 - 3 * r, y=13, z=8))
    p.par('braco', x=-12, y=-4); p.par('antebraco', x=-40, z=-24); p.add('mandibula', E(x=9 + 6 * max(r, 0))); p.par('orelha1', y=30, z=14); p.par('orelha2', y=16 + 3 * r); p.add('broto', E(x=14 + 6 * onda(t, T, -.15), y=8)); p.piscar = 1.12
    for n in ('capa_M', 'capa_E', 'capa_D'): p.add(n, E(x=-34))
    pe(p, '_E', .05, .17, pitch=0, yaw=26); pe(p, '_D', .06, .12, pitch=0, yaw=34); return p


def morrer(t):
    """Rodopia com o golpe, solta o porrete e cai de costas; o broto tomba por último."""
    p = Pose(); corcunda(p); k = curva(t, (0, 0), (.08, 1), (.30, .7), (.5, 0)); q = curva(t, (.16, 0), (.40, .34), (.62, .90), (.70, 1), (2, 1)); qu = curva(t, (.62, 0), (.70, 0), (.80, 1), (.92, 0), (1.0, .3), (1.08, 0)); m = curva(t, (.16, 0), (.55, 1), (2, 1))
    cor = 1 - m; p.r['coluna'] = E(x=9 * cor - 16 * k + 4 * m); p.r['torax'] = E(x=11 * cor - 20 * k - 4 * m, z=14 * k); p.r['quadril'] = E(x=8 * cor)
    p.add('pescoco', E(x=6 * m)); p.add('cabeca', E(x=-18 * k + 16 * m + 8 * qu, z=22 * m * q, y=-10 * k)); p.add('raiz', E(x=-88 * q)); p.raiz = V(0, -.02 * q + .10 * m, .125 * q + .035 * qu + .05 * math.sin(math.pi * min(q, 1)))
    p.par('braco', x=-40 * k + 27 * m, y=-26 * m - 12 * qu); p.par('antebraco', x=50 * m - 30 * k - 14 * qu, z=6 * m); punho(p, '_D', -.80 * m); p.add('mandibula', E(x=26 * k + 12 * m)); p.par('orelha1', z=30 * k, y=12 * m); p.par('orelha2', y=10 * m + 16 * qu); p.add('broto', E(x=-40 * k - 12 * qu - curva(t, (.9, 0), (1.35, 62), (1.5, 55)), y=curva(t, (.9, 0), (1.35, 30))))
    for n in ('capa_M', 'capa_E', 'capa_D'): p.add(n, E(x=6 * m))
    p.piscar = max(k * .9, curva(t, (.7, 0), (1.0, .5), (1.15, .25), (1.45, 1.1)))
    if q <= .02: pe(p, '_E', .02, .035, yaw=14); pe(p, '_D', .03, -.02, yaw=20)
    else:
        e = min(1, q * 1.6); fol = curva(t, (.16, 0), (.5, 1), (.66, .9), (.95, .18), (1.1, .25), (1.3, .15)); a = Pose(); corcunda(a); pe(a, '_E', .02, .035, yaw=14); pe(a, '_D', .03, -.02, yaw=20); a.resolve()
        for L, s, g in (('_E', 1, 1.), ('_D', -1, .72)):
            for n, M in (('coxa', E(x=-62 * fol * g, y=0, z=10 * s) @ rot(V(0, 1, 0), -8 * s)), ('canela', E(x=66 * fol * g + 6)), ('pe', E(x=18)), ('dedosp', np.eye(3))):
                A = Matrix(a.r.get(n + L, np.eye(3)).tolist()).to_quaternion().slerp(Matrix(M.tolist()).to_quaternion(), e); p.r[n + L] = np.array(A.to_matrix())
    return p


def arco(t):
    """Tiro de arco: perfila o corpo, encaixa, puxa a corda até o rosto e solta em 0,95 s (o jogo lança a flecha aí)."""
    p = Pose(); corcunda(p); k = curva(t, (0, 0), (.30, 1), (1.10, 1), (1.42, 0)); q = curva(t, (.30, 0), (.62, 1), (.94, 1.04), (.97, 1.04), (1.0, 0)); r = curva(t, (.95, 0), (1.0, 1), (1.14, .35), (1.42, 0))
    tr = .010 * math.sin(t * 46) * curva(t, (.62, 0), (.80, 1), (.94, 1), (.96, 0))
    p.hip += V(0, .02 * k, .012 * k - .010 * q); p.add('quadril', E(x=-5 * k, z=-34 * k)); p.add('coluna', E(x=-7 * k - 2 * q, z=-12 * k)); p.add('torax', E(x=-9 * k - 3 * q, z=-14 * k - 5 * q + 6 * r)); p.add('pescoco', E(x=3 * k, z=24 * k)); p.add('cabeca', E(x=7 * k, z=33 * k + 4 * q, y=-7 * k * q))
    R, X = p.fk(); e0, d0 = X['mao_E'], X['mao_D']; o = X['braco_E']
    alvo = V(.045, -.50, .80) + V(0, -.012 * q + .03 * r, tr); corda = V(-.005, -.36, .80); rosto = V(-.075, -.085 , .825); m = corda + (rosto - corda) * min(q, 1.04) + V(-.10, .13, .02) * r + V(0, 0, tr)
    cesto = curva(t, (0, 0), (.12, 1), (.28, 0)); p.maos['_E'] = (e0 + (alvo - e0) * k, V(.8, .2, -.5), None); p.maos['_D'] = (d0 + (m - d0) * k + V(-.03, .05, .06) * cesto, V(-1, .5, .25), None)
    punho(p, '_E', .62 * k); punho(p, '_D', -.35 * k * (1 - q) - .75 * r); p.add('mandibula', E(x=3 * q + 12 * r)); p.par('orelha1', z=16 * q - 18 * r); p.par('orelha2', z=10 * q - 14 * r); p.add('broto', E(x=-8 * q + 22 * r)); p.par('palpebra', x=10 * q)
    for n in ('capa_M', 'capa_E', 'capa_D'): p.add(n, E(x=-4 - 8 * r))
    pe(p, '_E', .035 * k + .015, .035 + .09 * k, .035 * math.sin(math.pi * min(max(t / .26, 0), 1)), yaw=10); pe(p, '_D', .05 * k + .02, -.02 - .07 * k, yaw=20 + 30 * k); return p


CLIPES = dict(parado=(parado, 3.2), fucar=(fuca, 4.0), andar=(andar, .72), correr=(correr, .50), notar=(notar, 1.2), ataque_1=(ataque_1, 1.05), ataque_2=(ataque_2, 1.12),
              ferido=(ferido, .45), atordoado=(atordoado, 1.4), dormir=(dormir, 3.6), morrer=(morrer, 1.6), arco=(arco, 1.45))


def aplica(ro, rest, p, fr=None):
    p.resolve()
    for n, b in ro.pose.bones.items():
        L = Matrix(p.r.get(n, np.eye(3)).tolist()); R = rest[n]; q = (R.inverted() @ L @ R).to_quaternion(); b.rotation_mode = 'QUATERNION'
        if fr is not None and n in ANT and q.dot(ANT[n]) < 0: q.negate()
        ANT[n] = q; b.rotation_quaternion = q; d = p.raiz if n == 'raiz' else p.hip if n == 'quadril' else None
        if d is not None: b.location = R.inverted() @ Vector(d)
        if fr is not None:
            b.keyframe_insert('rotation_quaternion', frame=fr)
            if d is not None: b.keyframe_insert('location', frame=fr)


ANT = {}
if __name__ == '__main__':
    ro = bpy.data.objects['goblin_rig']; rest = {b.name: b.matrix_local.to_3x3() for b in ro.data.bones}; sc = bpy.context.scene; sc.render.fps = FPS; ro.animation_data_create(); acoes = {}
    for nome, (f, T) in CLIPES.items():
        ac = bpy.data.actions.new('goblin_' + nome); ac.use_fake_user = True; ro.animation_data.action = ac; ANT.clear(); n = int(round(T * FPS * 2)); acoes[nome] = (ac, n)
        for i in range(n + 1): aplica(ro, rest, f(min(i / (2 * FPS), T)), i / 2 + 0)
        for c in ac.fcurves:
            for k in c.keyframe_points: k.interpolation = 'LINEAR'
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'goblin_anim.blend'))
    if '--sem-fbx' not in sys.argv:
        o, l = bpy.data.objects['goblin'], bpy.data.objects['goblin_lod']; l.hide_set(False); l.hide_viewport = False
        comum = dict(use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type='LINEAR')
        def sel(*x):
            bpy.ops.object.select_all(action='DESELECT')
            for y in x: y.select_set(True)
            bpy.context.view_layer.objects.active = x[0]
        ro.animation_data.action = None
        for b in ro.pose.bones: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
        sel(ro, o, l); bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'goblin.fbx'), bake_anim=False, object_types={'ARMATURE', 'MESH'}, **comum)
        sel(ro)
        for nome, (ac, n) in acoes.items():
            ro.animation_data.action = ac; sc.frame_start = 0; sc.frame_end = n // 2; sc.render.fps = FPS
            bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'Animacoes', f'goblin_{nome}.fbx'), bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0., bake_anim_step=.5, object_types={'ARMATURE'}, **comum)
        import shutil; shutil.copy(os.path.join(OUT, 'goblin_cor.png'), os.path.join(JOGO, 'goblin_cor.png'))
    print('[gob] clipes', len(acoes))
