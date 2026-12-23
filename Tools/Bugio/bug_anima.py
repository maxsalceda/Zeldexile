"""Animações do Bugio Ruivo, escritas à mão como poses e curvas (o mesmo método de Tools/Goblin/gob_anima.py).
É um macaco: anda e galopa de quatro, com as mãos espalmadas no chão, senta para descansar, fica em pé só para
roncar, arremessar e bater. A cauda e a capa têm movimento próprio em todo clipe.
Eixos do modelo: x = esquerda do bugio, -y = frente, z = cima. Nas funções, f é "para a frente" (f = -y).
Uso: blender -b bugio.blend --python bug_anima.py   -> exporta os FBX para o jogo e salva bugio_anim.blend"""
import math, os, sys
import numpy as np
import bpy
from mathutils import Matrix, Vector

AQUI = os.path.dirname(os.path.abspath(__file__)); FPS = 30
OUT = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'bugio'))
JOGO = os.path.abspath(os.path.join(AQUI, '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned'))
N_CAUDA = 6


def V(*a): return np.array(a, float)
def unit(v): return v / max(1e-12, np.linalg.norm(v))
def rot(ax, g):
    a = unit(np.asarray(ax, float)); t = math.radians(g); c, s = math.cos(t), math.sin(t); x, y, z = a
    K = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]]); return np.eye(3) * c + s * K + (1 - c) * np.outer(a, a)
def E(x=0, y=0, z=0):
    """x>0 inclina para a frente; y>0 tomba para a esquerda do bugio; z>0 vira para a esquerda dele."""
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
def onda(t, per, f=0.): return math.sin(2 * math.pi * (t / per + f))
def mescla(A, Bm, k):
    if k <= 0: return A
    if k >= 1: return Bm
    return np.array(Matrix(A.tolist()).to_quaternion().slerp(Matrix(Bm.tolist()).to_quaternion(), k).to_matrix())


B = {}   # osso -> (cabeça, ponta, pai), preenchido a partir da armadura
RETO = []   # rotações que endireitam a cauda do modelo, osso a osso
def arco_rot(a, b):
    a, b = unit(a), unit(b); e = np.cross(a, b); n = np.linalg.norm(e)
    return np.eye(3) if n < 1e-9 else rot(e, math.degrees(math.atan2(n, a @ b)))


class Pose:
    """Quadro: rotações locais (eixos do modelo, carregados pelo pai) e posição do quadril; as IK resolvem no fim."""
    def __init__(s):
        s.r = {}; s.hip = V(0, 0, 0); s.raiz = V(0, 0, 0); s.pes = {}; s.maos = {}; s.olhar = None
        s.rabo = (95., 0., [0.] * (N_CAUDA - 1), [0.] * N_CAUDA); s.pende = .75; s.capa = V(0, 0, 0)
    def add(s, osso, R): s.r[osso] = R @ s.r.get(osso, np.eye(3))
    def par(s, osso, x=0, y=0, z=0):
        s.add(osso + '_E', E(x, y, z)); s.add(osso + '_D', E(x, -y, -z))
    def fk(s):
        R = {}; X = {}
        for n, (h, _, p) in B.items():
            L = s.r.get(n, np.eye(3))
            if p is None: R[n] = L; X[n] = h + s.raiz
            else: R[n] = R[p] @ L; X[n] = X[p] + R[p] @ (h - B[p][0]) + (R[p] @ s.hip if n == 'quadril' else 0)
        return R, X
    def ik(s, a, b, c, alvo, polo, rn=None):
        """Dois ossos: a→b→c até o alvo; polo = direção para onde a junta do meio aponta."""
        R, X = s.fk(); p = B[a][2]; l1 = np.linalg.norm(B[b][0] - B[a][0]); l2 = np.linalg.norm(B[c][0] - B[b][0])
        d = alvo - X[a]; D = min(max(np.linalg.norm(d), abs(l1 - l2) * 1.02 + 1e-4), (l1 + l2) * .9985); d = unit(d); pl = unit(polo - d * (polo @ d)); ca = (l1 * l1 + D * D - l2 * l2) / (2 * l1 * D)
        j = X[a] + d * l1 * ca + pl * l1 * math.sqrt(max(0, 1 - ca * ca)); f = X[a] + d * D
        r1 = B[b][0] - B[a][0]; r2 = B[c][0] - B[b][0]; wn = np.cross(j - X[a], f - j)
        if rn is None: rn = np.cross(r1, r2)
        if np.linalg.norm(wn) < 1e-9: wn = np.cross(d, pl)
        Ra = base(j - X[a], wn) @ base(r1, rn).T; Rb = base(f - j, wn) @ base(r2, rn).T
        s.r[a] = R[p].T @ Ra; s.r[b] = Ra.T @ Rb; return Rb
    def resolve(s):
        for L, (pos, pitch, yaw, dedo, polo) in s.pes.items():
            R = s.ik('coxa' + L, 'canela' + L, 'pe' + L, pos, polo)
            s.r['pe' + L] = R.T @ E(x=pitch, z=yaw); s.r['dedosp' + L] = E(x=dedo)
        for L, (pos, polo, Rm) in s.maos.items():
            R = s.ik('braco' + L, 'antebraco' + L, 'mao' + L, pos, polo, V(0, 0, -1 if L == '_E' else 1))
            if Rm is not None: s.r['mao' + L] = R.T @ Rm
        R, X = s.fk()
        if s.olhar is not None: s.r['cabeca'] = R['pescoco'].T @ E(*s.olhar)
        # cauda: endireitada (o gancho do modelo sai), o primeiro osso tem direção própria no mundo
        # (0 = pendurada, 90 = para trás, 180 = para cima) e os outros dobram a partir dele, no plano da cauda
        el, lado, enrola, balanco = s.rabo; Rz = E(z=lado); Rw = E(x=el, z=lado + balanco[0]) @ RETO[0]; ant = R['quadril']
        for j in range(N_CAUDA):
            if j: Rw = Rz @ E(x=enrola[j - 1]) @ Rz.T @ E(z=balanco[j]) @ Rw @ RETO[j]
            s.r[f'cauda{j + 1}'] = ant.T @ Rw; ant = Rw
        # capa: as abas pendem para o chão mesmo com o tronco deitado
        T = R['torax']
        for n, k, extra in (('capa_E', s.pende, E(x=s.capa[0], y=s.capa[1])), ('capa_D', s.pende, E(x=s.capa[0], y=-s.capa[1])), ('capa_M', s.pende * .25, E(x=s.capa[2]))):
            s.r[n] = mescla(np.eye(3), T.T, k) @ extra
        return s.fk()


def tronco(p, re, alto, inc, arco=0.):
    """Quadril a `re` metros atrás da origem e `alto` do chão, inclinado `inc` graus para a frente; arco curva as costas."""
    p.hip = V(0, re, alto) - B['quadril'][0]; p.add('quadril', E(x=inc))
    p.add('coluna1', E(x=arco * .40)); p.add('coluna2', E(x=arco * .35)); p.add('torax', E(x=arco * .25))
def pe(p, L, x, f, z=0., pitch=0., yaw=14., polo=None):
    """Pé no chão: x para fora, f para a frente, z de altura; gira em torno da bola quando o calcanhar sobe."""
    s = 1 if L == '_E' else -1; a = V(s * x, -f, B['pe' + L][0][2] + z)
    if pitch > 0: bola = B['dedosp' + L][0] - B['pe' + L][0]; bola = V(0, bola[1], bola[2]); a = a + bola - E(x=pitch) @ bola
    p.pes[L] = (a, pitch, yaw * s, -pitch * .9 if pitch > 0 else 0, V(s * .30, -1, .25) if polo is None else polo * V(s, 1, 1))
def mao(p, L, x, f, z=.04, abre=18., cai=0., polo=None):
    """Mão espalmada: punho em (x para fora, f para a frente, z); abre = dedos para fora; cai = dedos pendendo."""
    s = 1 if L == '_E' else -1
    p.maos[L] = (V(s * x, -f, z), (V(.45, .8, .45) if polo is None else polo) * V(s, 1, 1), E(z=-s * (90 - abre)) @ E(y=s * cai))
def alcanca(p, L, pos, polo, Rm=None, k=1.):
    """Mão solta no ar indo até uma posição do mundo (mistura k a partir de onde a pose a deixou)."""
    R, X = p.fk(); m0 = X['mao' + L]; p.maos[L] = (m0 + (pos - m0) * k, polo, Rm)
def cauda(p, t, ergue=95., enrola=8., amp=7., per=1.7, lado=0., fase=0., volta=0.):
    """ergue: direção da base (0 pendurada, 90 para trás); enrola: dobra de cada junta para cima; volta: dobra para o lado."""
    w = 2 * math.pi / per; en = enrola if isinstance(enrola, (list, tuple)) else [enrola] * (N_CAUDA - 1); vo = volta if isinstance(volta, (list, tuple)) else [0] + [volta] * (N_CAUDA - 1)
    p.rabo = (ergue, lado, list(en), [vo[j] + amp * (.35 + .22 * j) * math.sin(w * t + fase - .55 * j) for j in range(N_CAUDA)])
def dedos(p, L, g): p.add('dedos' + L, E(y=(1 if L == '_E' else -1) * g))
def capa(p, t, per, amp=1., tras=0.): p.capa = V(3 * amp * onda(t, per, -.2), 4 * amp * (1 + onda(t, per, -.3)), -tras - 3 * amp * (1 + onda(t, per, -.35)))


# ------------------------------------------------------------------ posturas de base
RE, ALTO = .19, .505          # quadril de quem está de quatro
def de_quatro(p, alto=ALTO, inc=86., arco=7., re=RE):
    tronco(p, re, alto, inc, arco); p.add('pescoco', E(x=-34)); p.olhar = (-4, 0, 0)
def agachado(p, q=1.):
    """Descanso: sentado sobre os calcanhares, mãos no chão à frente, costas redondas."""
    tronco(p, .16, .40, 64, 16); p.add('pescoco', E(x=-30)); p.olhar = (-6, 0, 0)
    pe(p, '_E', .17, -.06, yaw=26, polo=V(.75, -1, .5)); pe(p, '_D', .16, -.10, yaw=30, polo=V(.75, -1, .5))
def em_pe(p, alto=.70, inc=22., arco=10., re=.04):
    """De pé como macaco: joelhos dobrados, tronco à frente, braços compridos pendurados."""
    tronco(p, re, alto, inc, arco); p.add('pescoco', E(x=-10)); p.olhar = (0, 0, 0); p.pende = .5
    p.par('braco', y=68, x=-10); p.par('antebraco', z=-22); p.par('mao', y=8); dedos(p, '_E', 28); dedos(p, '_D', 28)


# ------------------------------------------------------------------ clipes
def parado(t):
    T = 3.6; p = Pose(); agachado(p); r = onda(t, T); r2 = onda(t, T / 2)
    p.hip += V(.010 * r, 0, .006 * r2); p.add('coluna2', E(x=1.6 * r2)); p.add('torax', E(x=1.8 * r2))
    olha = curva(t, (0, 0), (.8, 0), (1.1, 30), (1.8, 28), (2.1, -24), (2.8, -22), (3.1, 0), laco=T); p.add('pescoco', E(y=olha * .3)); p.olhar = (-6 + 2 * r2, olha * .12, olha * .7)
    mao(p, '_E', .19, .26, abre=24); mao(p, '_D', .17, .31, abre=20); p.add('mandibula', E(x=1.5 + 1.5 * r2))
    cauda(p, t, 24, [26, 30, 12, 0, -4], 5, T / 2, lado=10 + 6 * r, volta=[0, 4, 10, 22, 30, 34]); capa(p, t, T / 2, .5); return p


def cocar(t):
    """Tédio de macaco: senta, coça o flanco com a mão direita, olha em volta e boceja."""
    T = 4.4; p = Pose(); agachado(p); k = curva(t, (0, 0), (.45, 1), (2.5, 1), (2.95, 0), (T, 0)); bo = curva(t, (2.7, 0), (3.2, 1), (3.75, 1), (4.2, 0)); r2 = onda(t, 1.8)
    p.hip += V(.02 * k, .05 * k, -.06 * k + .004 * r2); p.add('quadril', E(x=-16 * k, y=3 * k)); p.add('coluna2', E(x=-4 * k + 1.5 * r2)); p.add('torax', E(x=-6 * k - 10 * bo, y=-5 * k))
    z = curva(t, (0, 0), (.5, -26), (1.3, -30), (1.9, 22), (2.5, 18), (3.0, 0)); p.olhar = (-4 - 26 * bo, 8 * k, z); p.add('pescoco', E(x=-8 * bo))
    mao(p, '_E', .20, .24 - .05 * k, abre=24)
    coc = math.sin(t * 21) * curva(t, (.5, 0), (.7, 1), (2.3, 1), (2.5, 0)); R, X = p.fk()
    alvo = X['coluna2'] + R['coluna2'] @ V(-.19, -.07 + .02 * coc, .02 + .035 * coc)
    q = Pose(); agachado(q); mao(q, '_D', .17, .31, abre=20); a0, polo0, R0 = q.maos['_D']
    p.maos['_D'] = (a0 + (alvo - a0) * k + V(0, 0, .10 * math.sin(math.pi * k) * (1 - k * .3)), V(-.9, .5, .1), mescla(R0, R['torax'] @ E(z=-36, y=-70), k)); dedos(p, '_D', 48 * k + 14 * coc * k)
    p.add('mandibula', E(x=2 + 30 * bo)); cauda(p, t, 24 + 30 * k, [26, 30 - 10 * k, 12 + 10 * k, 20 * k, -4 + 24 * k], 5 + 6 * k, 1.8, lado=10 + 10 * k, volta=[0, 4, 10, 22, 30, 34]); capa(p, t, 1.8, .5); return p


VEL_ANDAR, T_ANDAR = 1.25, .64
def andar(t):
    """Passo de quatro em sequência diagonal (pé, mão oposta, outro pé, outra mão), como os macacos."""
    T = T_ANDAR; p = Pose(); f = t / T; apoio = .60; passo = VEL_ANDAR * T * apoio
    s2 = math.sin(2 * math.pi * f); c2 = math.cos(2 * math.pi * f); q4 = math.cos(4 * math.pi * (f - .06))
    de_quatro(p); p.hip += V(.022 * s2, 0, -.010 * q4)
    p.add('quadril', E(z=7 * c2)); p.add('quadril', E(y=5 * s2)); p.add('coluna1', E(y=-5 * c2)); p.add('coluna2', E(y=-5 * c2)); p.add('torax', E(y=-4 * c2, z=4 * s2))
    for L, o in (('_E', 0.), ('_D', .5)):
        u = (f + o) % 1.
        if u < apoio: s = u / apoio; y = passo * (.5 - s); z = 0; pit = curva(s, (0, -6), (.2, 0), (.62, 0), (1, 34))
        else: s = (u - apoio) / (1 - apoio); e = s * s * (3 - 2 * s); y = passo * (-.5 + e); z = .085 * math.sin(math.pi * s) ** .9; pit = curva(s, (0, 34), (.4, 30), (.85, -8), (1, -6))
        pe(p, L, .115, -.30 + y, z, pitch=max(pit, 0), yaw=16)
    for L, o in (('_D', .12), ('_E', .62)):
        u = (f + o) % 1.
        if u < apoio: s = u / apoio; y = passo * (.5 - s); z = .04 + .03 * suave(.72, 1, s); cai = -30 * suave(.70, 1, s)
        else: s = (u - apoio) / (1 - apoio); e = s * s * (3 - 2 * s); y = passo * (-.5 + e); z = .04 + .03 + .10 * math.sin(math.pi * s) ** .9 - .03 * s; cai = curva(s, (0, -30), (.35, 46), (.8, 20), (1, 0))
        mao(p, L, .165, .19 + y, z, abre=16, cai=cai); dedos(p, L, max(cai, 0) * .7)
    p.olhar = (-3 + 1.5 * q4, 0, -3 * c2); p.add('mandibula', E(x=2))
    cauda(p, t, 122, [14, 6, -16, -30, -34], 9, T, fase=1.2); capa(p, t, T / 2, .8); return p


VEL_CORRER, T_CORRER = 4.2, .44
def correr(t):
    """Galope de macaco: os pés empurram juntos, o corpo estica no ar, as mãos caem uma depois da outra e o dorso fecha."""
    T = T_CORRER; p = Pose(); f = t / T; apoio = .27; passo = VEL_CORRER * T * apoio
    g = math.cos(2 * math.pi * (f - .14))            # +1 = esticado (pés empurrando), -1 = recolhido (mãos no chão)
    de_quatro(p, alto=.53, inc=84 + 7 * g, arco=10 - 16 * g, re=.20); p.hip += V(0, .03 * g, .035 * math.sin(2 * math.pi * (f - .30)))
    for L, o in (('_E', 0.), ('_D', .07)):
        u = (f - o) % 1.
        if u < apoio: s = u / apoio; y = passo * (.5 - s); z = 0; pit = curva(s, (0, 4), (.45, 8), (1, 56))
        else: s = (u - apoio) / (1 - apoio); e = s * s * (3 - 2 * s); y = passo * (-.5 + e * 1.0); z = .20 * math.sin(math.pi * s) ** .8; pit = curva(s, (0, 56), (.3, 62), (.75, 10), (1, 4))
        pe(p, L, .12, -.20 + y, z, pitch=pit, yaw=12, polo=V(.42, -1, .45))
    for L, o in (('_D', .50), ('_E', .58)):
        u = (f - o) % 1.
        if u < apoio: s = u / apoio; y = passo * (.5 - s); z = .04 + .035 * suave(.6, 1, s); cai = -34 * suave(.55, 1, s)
        else: s = (u - apoio) / (1 - apoio); e = s * s * (3 - 2 * s); y = passo * (-.5 + e); z = .075 + .17 * math.sin(math.pi * s) ** .8 - .035 * s; cai = curva(s, (0, -34), (.3, 60), (.8, 24), (1, 0))
        mao(p, L, .15, .27 + y, z, abre=12, cai=cai); dedos(p, L, max(cai, 0) * .7)
    p.add('pescoco', E(x=-6 + 6 * g)); p.olhar = (-2 - 4 * g, 0, 0); p.add('mandibula', E(x=9 + 4 * g))
    cauda(p, t, 104 + 12 * g, [6 - 10 * g, 2 - 10 * g, -4 - 8 * g, -8 - 6 * g, -10 - 6 * g], 4, T, fase=.6); capa(p, t, T, 1.6, 16 + 8 * g); p.pende = .45; return p


def notar(t):
    """O ronco do bugio: ergue-se, joga a cabeça para trás, abre a boca e ronca com o peito, braços abertos e baixos."""
    T = 1.7; k = curva(t, (0, 0), (.30, 1), (1.32, 1), (1.7, 0)); a = curva(t, (.12, 0), (.36, 1), (1.25, 1), (1.42, 0)); tr = math.sin(t * 58) * a; r = onda(t, .42)
    q = Pose(); agachado(q); mao(q, '_E', .19, .26, abre=24); mao(q, '_D', .17, .31, abre=20)
    p = Pose(); tronco(p, .16 - .10 * k, .40 + .34 * k, 64 - 60 * k, 16 - 26 * k); p.hip += V(.012 * r * a, 0, .004 * tr)
    p.add('pescoco', E(x=-30 + 2 * k - 16 * a)); p.olhar = (-6 - 44 * a + 1.5 * tr, 5 * r * a, 7 * r * a); p.add('torax', E(x=-6 * a + .8 * tr)); p.par('ombro', z=10 * a, y=-6 * a)
    pe(p, '_E', .17 + .03 * k, -.06, yaw=26, polo=V(.75 - .3 * k, -1, .5)); pe(p, '_D', .16 + .03 * k, -.10 + .03 * k, yaw=30, polo=V(.75 - .3 * k, -1, .5))
    R, X = p.fk()
    for L, s in (('_E', 1), ('_D', -1)):
        a0, polo0, R0 = q.maos[L]; alvo = X['torax'] + R['torax'] @ V(s * (.56 + .02 * r), -.08, -.20 + .012 * tr)
        sobe = math.sin(math.pi * min(1., k)) * .10
        p.maos[L] = (a0 + (alvo - a0) * k + V(0, 0, sobe), mescla(np.eye(3), np.eye(3), 0) @ (polo0 * (1 - k) + V(s * .9, .6, -.1) * k), mescla(R0, R['torax'] @ E(y=s * 62, x=-30) @ E(z=-s * 30), k)); dedos(p, L, 18 * k + 4 * tr)
    p.add('mandibula', E(x=2 + 30 * a + 2.5 * tr)); p.pende = .75 - .3 * k
    cauda(p, t, 24 + 86 * k, [26 - 14 * k, 30 - 14 * k, 12 + 8 * k, 26 * k, -4 + 40 * k], 5 + 5 * a, .42, fase=1., lado=10 * (1 - k), volta=[0] + [x * (1 - k) for x in (4, 10, 22, 30, 34)]); capa(p, t, .42, .5 + .9 * a, 6 * a); return p


LANCA = .80
def arremesso(t):
    """Arranca uma pinha do cipó, arma o braço atrás da cabeça e lança por cima; a pinha sai em 0,80 s."""
    T = 1.35; k = curva(t, (0, 0), (.26, 1), (1.02, 1), (1.35, 0)); arma = curva(t, (.20, 0), (.58, 1), (.66, 1.05), (.80, -1), (.95, -1.1), (1.2, 0)); pr = max(arma, 0); so = max(-arma, 0)
    pega = curva(t, (0, 0), (.16, 1), (.24, 1), (.42, 0))
    q = Pose(); agachado(q); mao(q, '_E', .19, .26, abre=24); mao(q, '_D', .17, .31, abre=20)
    p = Pose(); tronco(p, .16 - .08 * k - .05 * so, .40 + .28 * k - .03 * so, 64 - 44 * k - 12 * pr + 22 * so, 16 - 10 * k)
    p.add('quadril', E(z=-18 * pr + 20 * so)); p.add('coluna1', E(z=-10 * pr + 10 * so)); p.add('coluna2', E(z=-12 * pr + 12 * so)); p.add('torax', E(z=-16 * pr + 18 * so, y=-6 * pr + 6 * so))
    p.add('pescoco', E(x=-30 + 18 * k)); p.olhar = (-4 + 6 * so, 0, 0)
    pe(p, '_E', .17, -.06 + .16 * k, .05 * math.sin(math.pi * suave(.10, .34, t)), yaw=20, polo=V(.6, -1, .5)); pe(p, '_D', .17, -.10 - .06 * k, yaw=34, pitch=30 * so, polo=V(.6, -1, .5))
    R, X = p.fk(); Tx, Tr = X['torax'], R['torax']
    # braço esquerdo: aponta o alvo enquanto arma, recolhe no lançamento
    a0, polo0, R0 = q.maos['_E']; alvo = Tx + Tr @ (V(.26, -.46, -.10) * pr + V(.30, .05, -.34) * so + V(.34, -.14, -.40) * (1 - pr - so))
    p.maos['_E'] = (a0 + (alvo - a0) * k + V(0, 0, .08 * math.sin(math.pi * k)), V(.8, .5, -.3), mescla(R0, Tr @ E(z=-70, y=20 + 30 * so), k)); dedos(p, '_E', 20 * k)
    # braço direito: cipó no peito -> atrás da cabeça -> à frente e abaixo
    a0, polo0, R0 = q.maos['_D']; peito = Tx + Tr @ V(-.02, -.20, -.13); atras = Tx + Tr @ V(-.36, .26, .34); frente = Tx + Tr @ V(-.10, -.74, -.02); baixo = Tx + Tr @ V(.08, -.50, -.46)
    if arma >= 0: alvo = peito + (atras - peito) * suave(0, 1, pr)
    else: alvo = atras + (frente - atras) * suave(0, .62, so) + (baixo - frente) * suave(.62, 1.1, so)
    alvo = a0 + (alvo - a0) * max(k, pega); polo = V(-.7, .7, -.2) * (1 - pr) + V(-1, .1, .5) * pr
    Rm = mescla(Tr @ E(z=62, y=-56, x=20), Tr @ E(z=20, x=-80, y=-20), pr); Rm = mescla(Rm, Tr @ E(z=70, y=-34, x=30), so)
    p.maos['_D'] = (alvo + V(0, 0, .06 * math.sin(math.pi * min(1, max(k, pega))) * (1 - k)), polo, mescla(R0, Rm, max(k, pega)))
    dedos(p, '_D', 58 * curva(t, (0, 0), (.16, .2), (.24, 1), (.76, 1), (.82, -.25), (1.0, .2), (1.35, 0)))
    p.add('mandibula', E(x=2 + 5 * pr + 20 * so)); p.pende = .75 - .2 * k
    cauda(p, t, 24 + 86 * k + 20 * so, [26 - 14 * k, 30 - 22 * k, 12 - 8 * k - 10 * so, -6 * k - 12 * so, -4 - 10 * so], 6, .6, lado=10 * (1 - k) + 24 * pr - 34 * so, volta=[0] + [x * (1 - k) for x in (4, 10, 22, 30, 34)]); capa(p, t, .5, .6 + so, 10 * so); return p


def ataque_1(t):
    """Pancada de macaco: ergue os dois braços compridos acima da cabeça e desce com os punhos no chão em 0,60 s."""
    T = 1.15; w = curva(t, (0, 0), (.34, 1), (.48, 1.08), (.60, -1), (.80, -1.04), (1.15, 0)); pr = max(w, 0); tr = max(-w, 0); k = curva(t, (0, 0), (.30, 1), (.82, 1), (1.15, 0))
    q = Pose(); agachado(q); mao(q, '_E', .19, .26, abre=24); mao(q, '_D', .17, .31, abre=20)
    p = Pose(); tronco(p, .16 - .06 * pr - .10 * tr, .40 + .30 * pr + .03 * tr, 64 - 62 * pr + 14 * tr, 16 - 30 * pr + 6 * tr)
    p.add('pescoco', E(x=-30 + 14 * pr - 6 * tr)); p.olhar = (-6 + 6 * pr - 4 * tr, 0, 0); p.par('ombro', z=12 * pr, y=-10 * pr + 6 * tr)
    pe(p, '_E', .18, -.06 + .10 * tr, .04 * math.sin(math.pi * suave(.44, .60, t)), yaw=24, polo=V(.7, -1, .5)); pe(p, '_D', .17, -.10 + .04 * tr, yaw=28, pitch=22 * pr, polo=V(.7, -1, .5))
    R, X = p.fk(); Tx, Tr = X['torax'], R['torax']
    for L, s in (('_E', 1), ('_D', -1)):
        a0, polo0, R0 = q.maos[L]; cima = Tx + Tr @ V(s * .20, .10, .60); chao = V(s * .15, -.62 + .03 * s, .075)
        alvo = a0 + (cima - a0) * suave(0, 1, pr) if w >= 0 else cima + (chao - cima) * suave(0, .92, tr)
        if w < 0 and t > .80: alvo = chao + (a0 - chao) * suave(.86, 1.15, t)
        Rm = mescla(R0, Tr @ E(y=s * -74, z=-s * 30), pr) if w >= 0 else mescla(Tr @ E(y=s * -74, z=-s * 30), E(z=-s * 80) @ E(y=s * 30), suave(0, .9, tr))
        if w < 0 and t > .80: Rm = mescla(E(z=-s * 80) @ E(y=s * 30), R0, suave(.86, 1.15, t))
        p.maos[L] = (alvo, V(s * .9, .35, .1) if w >= 0 else V(s * .8, .5, .6), Rm); dedos(p, L, 70 * max(pr, tr) * suave(1.15, .86, t))
    p.add('mandibula', E(x=2 + 8 * pr + 26 * tr)); p.pende = .75 - .35 * pr
    cauda(p, t, 24 + 110 * pr + 100 * tr, [26 - 10 * k, 30 - 16 * k + 10 * tr, 12 + 14 * tr, 16 * tr - 10 * pr, -4 - 10 * pr + 10 * tr], 6, .5, lado=10 * (1 - k), volta=[0] + [x * (1 - k) for x in (4, 10, 22, 30, 34)]); capa(p, t, .5, .6 + tr, 14 * tr); return p


def ataque_2(t):
    """Braçada larga: apoia a mão direita no chão e varre com o braço esquerdo de fora para dentro; contato em 0,60 s."""
    T = 1.20; w = curva(t, (0, 0), (.34, 1), (.48, 1.06), (.60, -.5), (.72, -1.1), (.90, -.9), (1.20, 0)); pr = max(w, 0); tr = max(-w, 0); k = curva(t, (0, 0), (.30, 1), (.88, 1), (1.20, 0))
    q = Pose(); agachado(q); mao(q, '_E', .19, .26, abre=24); mao(q, '_D', .17, .31, abre=20)
    p = Pose(); tronco(p, .16 - .05 * k - .05 * tr, .40 + .10 * k, 64 - 14 * k + 6 * tr, 16 - 6 * k); p.hip += V(-.05 * pr + .07 * tr, 0, 0)
    p.add('quadril', E(z=22 * pr - 26 * tr)); p.add('coluna1', E(y=10 * pr - 12 * tr)); p.add('coluna2', E(y=12 * pr - 14 * tr)); p.add('torax', E(y=14 * pr - 18 * tr, z=10 * pr - 12 * tr))
    p.add('pescoco', E(x=-30 + 6 * k)); p.olhar = (-4, 0, 6 * pr - 8 * tr)
    pe(p, '_E', .19, -.06 - .05 * pr + .12 * tr, .04 * math.sin(math.pi * suave(.46, .62, t)), yaw=26, polo=V(.75, -1, .5)); pe(p, '_D', .17, -.10, yaw=30, pitch=14 * tr, polo=V(.75, -1, .5))
    mao(p, '_D', .14 + .04 * k, .31 + .05 * k, abre=14)
    R, X = p.fk(); Tx, Tr = X['torax'], R['torax']; a0, polo0, R0 = q.maos['_E']
    fora = Tx + Tr @ V(.62, .26, -.02); frente = V(-.06, -.80, .50); dentro = V(-.50, -.38, .34)
    if w >= 0: alvo = a0 + (fora - a0) * suave(0, 1, pr) + V(0, 0, .10 * math.sin(math.pi * pr))
    else: alvo = fora + (frente - fora) * suave(0, .55, tr) + (dentro - frente) * suave(.50, 1.05, tr)
    if t > .90: alvo = dentro + (a0 - dentro) * suave(.92, 1.20, t) + V(0, 0, .12 * math.sin(math.pi * suave(.92, 1.20, t)))
    Rm = mescla(R0, Tr @ E(z=30, x=-60), pr) if w >= 0 else mescla(Tr @ E(z=30, x=-60), E(z=-150, x=-70), suave(0, 1, tr))
    if t > .90: Rm = mescla(E(z=-150, x=-70), R0, suave(.92, 1.20, t))
    p.maos['_E'] = (alvo, V(.5, .9, .3) if w >= 0 else V(.3, .5, .9), Rm); dedos(p, '_E', 36 * k)
    p.add('mandibula', E(x=2 + 6 * pr + 24 * tr)); p.pende = .7
    cauda(p, t, 24 + 70 * k, [26 - 16 * k, 30 - 22 * k, 12 - 6 * k, 4 * k, -4 + 6 * k], 5, .5, lado=10 * (1 - k) - 34 * pr + 50 * tr, volta=[0] + [x * (1 - k) - 8 * pr + 12 * tr for x in (4, 10, 22, 30, 34)]); capa(p, t, .5, .6 + tr, 8 * tr); return p


def ferido(t):
    T = .48; k = curva(t, (0, 0), (.07, 1), (.18, .8), (.48, 0)); r = curva(t, (0, 0), (.10, 1), (.26, -.4), (.48, 0))
    p = Pose(); agachado(p); p.hip += V(0, .09 * k, .05 * k); p.add('quadril', E(x=-16 * k)); p.add('coluna2', E(x=-8 * k, y=8 * k)); p.add('torax', E(x=-12 * k, y=10 * k))
    p.add('pescoco', E(x=10 * k)); p.olhar = (-6 - 20 * r, 10 * k, -14 * k)
    mao(p, '_E', .19 + .05 * k, .26 - .10 * k, .04 + .16 * k, abre=24, cai=30 * k); mao(p, '_D', .17 + .03 * k, .31 - .16 * k, .04 + .05 * k, abre=20); dedos(p, '_E', 30 * k)
    p.add('mandibula', E(x=2 + 24 * k)); cauda(p, t, 24 + 100 * k, [26 - 20 * k, 30 - 30 * k, 12 - 20 * k, -10 * k, -4], 5 + 10 * k, .24, lado=10, volta=[0] + [x * (1 - k) for x in (4, 10, 22, 30, 34)]); capa(p, t, .24, 1.5 * k, 10 * k); return p


def sentado(p, re=.10, alto=.27, inc=10., arco=26.):
    tronco(p, re, alto, inc, arco)
    pe(p, '_E', .20, .25, yaw=22, polo=V(.75, -.5, 1)); pe(p, '_D', .21, .21, yaw=28, polo=V(.75, -.5, 1))


def atordoado(t):
    """Sentado no chão, mãos na cabeça, balançando sem saber onde está."""
    T = 1.5; p = Pose(); c, s = onda(t, T, .25), onda(t, T); sentado(p); p.hip += V(.025 * s, .015 * c, 0)
    p.add('quadril', E(y=4 * s, x=3 * c)); p.add('coluna2', E(x=3 * c, y=5 * s)); p.add('torax', E(y=5 * s)); p.add('pescoco', E(x=6, y=8 * s)); p.olhar = (16 + 8 * c, 14 * s, 8 * c)
    R, X = p.fk(); C = X['cabeca']; Rc = R['pescoco'] @ E(16 + 8 * c, 14 * s, 8 * c)
    for L, sg in (('_E', 1), ('_D', -1)):
        p.maos[L] = (C + Rc @ V(sg * .15, -.03, .16) + V(0, 0, .008 * onda(t, T / 2, .2 * sg)), V(sg * 1, -.3, .1), Rc @ E(z=sg * 96) @ E(y=sg * 56, x=20)); dedos(p, L, 30)
    p.add('mandibula', E(x=14)); p.pende = .4; cauda(p, t, 30, [34, 22, 4, 0, 0], 4, T, lado=40 + 8 * s, volta=[0, 6, 14, 24, 30, 30]); capa(p, t, T, .8); return p


def dormir(t):
    """Enrolado sobre si: sentado, cabeça entre os joelhos, braços abraçando as pernas, cauda em volta dos pés."""
    T = 3.8; p = Pose(); r = onda(t, T); sentado(p, re=.08, alto=.265 + .004 * r, inc=24, arco=44 + 3 * r)
    p.add('pescoco', E(x=16, y=6)); p.olhar = (58 - 2 * r, 10, 12)
    R, X = p.fk()
    for L, sg, at in (('_E', 1, V(-.04, -.50, .30)), ('_D', -1, V(.06, -.52, .24))):
        p.maos[L] = (at + V(0, 0, .004 * r), V(sg * .8, -.3, -.6), E(z=sg * 178 - 90 * sg + sg * 12) @ E(y=sg * 50)); dedos(p, L, 40)
    p.add('mandibula', E(x=5 + 4 * max(r, 0))); p.pende = .3; cauda(p, t, 34, [36, 18, 2, 0, 0], 1, T, lado=50, volta=[0, 20, 34, 44, 48, 44]); capa(p, t, T, .25); return p


def morrer(t):
    """O golpe o levanta do chão; cai de costas, braços e pernas se abrem e a cauda é a última a deitar."""
    k = curva(t, (0, 0), (.08, 1), (.30, .7), (.5, 0)); q = curva(t, (.10, 0), (.36, .40), (.58, .92), (.66, 1), (2, 1)); qu = curva(t, (.58, 0), (.66, 0), (.76, 1), (.90, 0), (.98, .3), (1.08, 0)); m = curva(t, (.10, 0), (.55, 1), (2, 1))
    p = Pose(); tronco(p, .16 - .10 * m, .40 + .08 * m, 64 - 62 * m - 10 * k, 16 - 22 * m + 6 * qu)
    p.add('raiz', E(x=-90 * q)); p.raiz = V(0, .16 * m, .15 * q + .03 * qu + .10 * math.sin(math.pi * min(q, 1)))
    p.add('pescoco', E(x=-30 + 34 * m)); p.olhar = None; p.add('cabeca', E(x=-18 * k + 6 * m + 8 * qu, z=26 * m * q))
    # braços e pernas soltos: FK, abrindo em cruz
    p.par('braco', y=40 - 36 * m, x=-30 * k + 14 * m - 10 * qu); p.par('antebraco', z=-50 + 30 * m - 12 * qu); dedos(p, '_E', 24); dedos(p, '_D', 30)
    fol = curva(t, (.10, 0), (.45, 1), (.62, .9), (.95, .2), (1.1, .28), (1.3, .16))
    for L, s, g in (('_E', 1, 1.), ('_D', -1, .7)):
        p.add('coxa' + L, E(x=-(40 + 50 * fol * g), y=s * (10 + 16 * m))); p.add('canela' + L, E(x=40 + 60 * fol * g)); p.add('pe' + L, E(x=14))
    p.add('mandibula', E(x=4 + 24 * k + 12 * m)); p.pende = .75 * (1 - m)
    cai = curva(t, (.5, 0), (1.0, .35), (1.45, 1), (2, 1))
    cauda(p, t, (24 + 90 * k + 40 * m) * (1 - q) + (-128 * (1 - cai) - 97 * cai) * q, [26 * (1 - m), 30 * (1 - m) - 20 * k, 12 * (1 - m), 0, 0], 10 * (1 - cai), .4, lado=10 + 14 * m, volta=[0] + [x * (1 - m) + 6 * cai for x in (4, 10, 22, 30, 34)]); capa(p, t, .4, 1 - m); return p


def suave(a, b, x):
    t = min(1., max(0., (x - a) / (b - a))) if b != a else float(x >= a); return t * t * (3 - 2 * t)


CLIPES = dict(parado=(parado, 3.6), cocar=(cocar, 4.4), andar=(andar, T_ANDAR), correr=(correr, T_CORRER), notar=(notar, 1.7), arremesso=(arremesso, 1.35),
              ataque_1=(ataque_1, 1.15), ataque_2=(ataque_2, 1.20), ferido=(ferido, .48), atordoado=(atordoado, 1.5), dormir=(dormir, 3.8), morrer=(morrer, 1.6))
ANT = {}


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


if __name__ == '__main__':
    ro = bpy.data.objects['bugio_rig']; rest = {b.name: b.matrix_local.to_3x3() for b in ro.data.bones}
    for b in ro.data.bones: B[b.name] = (np.array(b.head_local), np.array(b.tail_local), b.parent.name if b.parent else None)
    B = dict(sorted(B.items(), key=lambda kv: len(ro.data.bones[kv[0]].parent_recursive)))
    dirs = [unit(B[f'cauda{j + 1}'][1] - B[f'cauda{j + 1}'][0]) for j in range(N_CAUDA)]
    RETO[:] = [arco_rot(dirs[0], V(0, 0, -1))] + [arco_rot(dirs[j], dirs[j - 1]) for j in range(1, N_CAUDA)]
    sc = bpy.context.scene; sc.render.fps = FPS; ro.animation_data_create(); acoes = {}
    quais = [a for a in sys.argv[sys.argv.index('--') + 1:] if a in CLIPES] if '--' in sys.argv else []
    for nome, (f, T) in CLIPES.items():
        if quais and nome not in quais: continue
        ac = bpy.data.actions.new('bugio_' + nome); ac.use_fake_user = True; ro.animation_data.action = ac; ANT.clear(); n = int(round(T * FPS * 2)); acoes[nome] = (ac, n)
        for i in range(n + 1): aplica(ro, rest, f(min(i / (2 * FPS), T)), i / 2 + 0)
        for c in ac.fcurves:
            for k in c.keyframe_points: k.interpolation = 'LINEAR'
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'bugio_anim.blend'))
    if '--sem-fbx' not in sys.argv:
        o, l = bpy.data.objects['bugio'], bpy.data.objects['bugio_lod']; l.hide_set(False); l.hide_viewport = False; l.hide_render = False
        comum = dict(use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type='NONE')
        def sel(*x):
            bpy.ops.object.select_all(action='DESELECT')
            for y in x: y.select_set(True)
            bpy.context.view_layer.objects.active = x[0]
        ro.animation_data.action = None
        for b in ro.pose.bones: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
        os.makedirs(os.path.join(JOGO, 'Animacoes'), exist_ok=True)
        sel(ro, o, l); bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'bugio.fbx'), bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', **comum)
        sel(ro)
        for nome, (ac, n) in acoes.items():
            ro.animation_data.action = ac; sc.frame_start = 0; sc.frame_end = n // 2; sc.render.fps = FPS
            bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'Animacoes', f'bugio_{nome}.fbx'), bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0., bake_anim_step=.5, object_types={'ARMATURE'}, **comum)
        import shutil; shutil.copy(os.path.join(OUT, 'bugio_cor.png'), os.path.join(JOGO, 'bugio_cor.png'))
    print('[bug] clipes', len(acoes))
