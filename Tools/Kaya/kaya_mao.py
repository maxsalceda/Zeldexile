"""A mão do Kaya, esculpida por fórmula: um campo de distâncias (SDF) feito de falanges, coxins, palma e unhas.

Quadro da mão (milímetros): origem na junta do punho; x para o lado do polegar, y para a ponta dos dedos, z para fora da
palma (o dorso fica em -z). A mesma fórmula serve às duas mãos: a direita é a esquerda lida num quadro espelhado.

Daqui saem as juntas exatas, a malha (quadrados de tamanho uniforme, para os dedos dobrarem sem virar lascas), os pesos e a
pintura (unhas, vincos das juntas, linhas da palma).
"""
import math

import numpy as np

DEDOS4 = ('Index', 'Middle', 'Ring', 'Pinky')
DEDOS = ('Thumb',) + DEDOS4


def un(v):
    v = np.asarray(v, np.float64)
    return v / max(np.linalg.norm(v), 1e-12)


def sobe(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def rot(eixo, graus):
    e = un(eixo); a = math.radians(graus)
    K = np.array([[0, -e[2], e[1]], [e[2], 0, -e[0]], [-e[1], e[0], 0]])
    return np.eye(3) + math.sin(a) * K + (1 - math.cos(a)) * (K @ K)


# ---------------------------------------------------------------- juntas
# base (junta do nó), abertura (graus, + para o polegar), comprimentos das falanges, meia largura na base, no meio e na ponta
FORMA = {
    'Index': ((22.0, 86.0, -2.0), 5.0, (42.0, 25.0, 21.5), (9.5, 8.6, 7.4)),
    'Middle': ((1.0, 89.0, -3.5), 0.5, (46.0, 28.0, 22.5), (9.7, 8.8, 7.6)),
    'Ring': ((-18.0, 84.5, -2.5), -4.5, (42.0, 26.5, 22.0), (9.2, 8.3, 7.2)),
    'Pinky': ((-34.0, 75.5, 0.5), -11.0, (33.5, 20.0, 19.0), (8.0, 7.2, 6.3)),
}
CURVA = (3.0, 5.0, 4.0)      # quanto cada falange já nasce dobrada para a palma


def juntas():
    """{dedo: [j1, j2, j3, ponta]} e {dedo: [dorso de cada falange]} no quadro da mão."""
    J = {}; N = {}
    for d in DEDOS4:
        base, abre, comp, _ = FORMA[d]
        a = math.radians(abre)
        lado = np.array([math.cos(a), -math.sin(a), 0.0])
        dire = np.array([math.sin(a), math.cos(a), 0.0])
        dorso = np.array([0.0, 0.0, -1.0])
        p = np.array(base); js = [p]; ns = []
        ac = 0.0
        for c, L in zip(CURVA, comp):
            ac += c
            R = rot(lado, ac)
            v = R @ dire; n = R @ dorso
            if v[2] < 0:
                R = rot(lado, -ac); v = R @ dire; n = R @ dorso
            js.append(js[-1] + v * L); ns.append(n)
        J[d] = js; N[d] = ns
    cmc = np.array([17.0, 13.0, 7.0])
    v1 = un([0.62, 0.74, 0.26]); v2 = un([0.47, 0.86, 0.19]); v3 = un([0.36, 0.92, 0.17])
    js = [cmc, cmc + v1 * 43.0]
    js.append(js[-1] + v2 * 32.0); js.append(js[-1] + v3 * 27.5)
    J['Thumb'] = js
    pad = np.array([-0.62, 0.10, 0.78])        # para onde olha a polpa do polegar
    N['Thumb'] = [-un(pad - v * (pad @ v)) for v in (v1, v2, v3)]
    return J, N


J, N = juntas()


# ---------------------------------------------------------------- primitivas
def smin(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0.0) / k
    return np.minimum(a, b) - h * h * k * 0.25


def smax(a, b, k):
    return -smin(-a, -b, k)


def elipsoide(p, c, R, r):
    """R: colunas = eixos do elipsoide; r = meios eixos."""
    q = (p - c) @ R
    r = np.asarray(r, np.float64)
    k0 = np.linalg.norm(q / r, axis=-1); k1 = np.linalg.norm(q / (r * r), axis=-1)
    return np.where(k1 > 1e-9, k0 * (k0 - 1) / np.maximum(k1, 1e-9), -r.min())


def bastao(p, a, b, n, ra, rb):
    """Bastão de seção elíptica entre a e b. n = dorso; ra, rb = (meia largura, meia altura) em cada ponta."""
    a = np.asarray(a, np.float64); b = np.asarray(b, np.float64)
    ab = b - a; L2 = ab @ ab; y = ab / math.sqrt(L2)
    n = un(np.asarray(n) - y * (np.asarray(n) @ y)); s = np.cross(y, n)
    rel = p - a
    t = np.clip((rel @ ab) / L2, 0, 1)
    q = rel - t[..., None] * ab
    rs = ra[0] + (rb[0] - ra[0]) * t; rn = ra[1] + (rb[1] - ra[1]) * t; rl = 0.5 * (rs + rn)
    qs = q @ s; qn = q @ n; ql = q @ y
    k0 = np.sqrt((qs / rs) ** 2 + (qn / rn) ** 2 + (ql / rl) ** 2)
    k1 = np.sqrt((qs / rs ** 2) ** 2 + (qn / rn ** 2) ** 2 + (ql / rl ** 2) ** 2)
    return np.where(k1 > 1e-9, k0 * (k0 - 1) / np.maximum(k1, 1e-9), -np.minimum(rs, rn))


def base_de(y, n):
    y = un(y); n = un(np.asarray(n) - y * (np.asarray(n) @ y))
    return np.stack([np.cross(y, n), y, n], 1)     # colunas: lado, ao longo, dorso


# ---------------------------------------------------------------- unha
def unha_de(d):
    """Lugar da unha: origem, base (lado, ao longo, dorso), começo, fim, meia largura (no arco) e raio da curvatura."""
    j = J[d]; n = N[d][2]
    B = base_de(j[3] - j[2], n)
    L = np.linalg.norm(j[3] - j[2])
    if d == 'Thumb':
        return j[2], B, 0.40 * L, L - 1.2, 6.9, 9.0
    r = FORMA[d][3][2]
    return j[2], B, 0.40 * L, L - 1.0, 0.80 * r, r


def unha_uv(p, d):
    """Coordenadas na unha: u ao longo (0 na cutícula, 1 na ponta), v de lado (-1 a 1) e a distância assinada, em mm, até a
    borda dela (negativa dentro). Fora do dorso a distância é grande."""
    o, B, u0, u1, larg, raio = unha_de(d)
    q = (p - o) @ B
    ang = np.arctan2(q[..., 0], q[..., 2])
    arco = ang * raio
    comp = u1 - u0
    u = (q[..., 1] - u0) / comp; v = arco / larg
    # superelipse alongada: a cutícula é redonda, a ponta quase reta
    cx = np.abs(arco); cy = q[..., 1] - (u0 + u1) * 0.5; hy = comp * 0.5
    exp_ = np.where(cy < 0, 2.3, 3.6)
    g = ((cx / larg) ** exp_ + (np.abs(cy) / hy) ** exp_) ** (1.0 / exp_)
    esc = np.minimum(larg, hy)
    borda = (g - 1.0) * esc
    borda = np.where(np.abs(ang) > 1.7, 50.0, borda)
    return u, v, borda


# ---------------------------------------------------------------- dedos
def corrente(p, pts, dorsos, raios):
    """Corrente de bastões com as mesmas medidas nas emendas: sem o inchaço que a união suave daria em cada uma."""
    e = None
    for a, b, n, ra, rb in zip(pts[:-1], pts[1:], dorsos, raios[:-1], raios[1:]):
        k = bastao(p, a, b, n, ra, rb)
        e = k if e is None else smin(e, k, 0.6)
    return e


def dedo(p, d):
    j = J[d]; n = N[d]
    v = [un(j[i + 1] - j[i]) for i in range(3)]
    L = [np.linalg.norm(j[i + 1] - j[i]) for i in range(3)]
    if d == 'Thumb':
        fim = j[3] - v[2] * 8.0
        pts = [j[0], j[0] + v[0] * L[0] * 0.55, j[1], j[1] + v[1] * L[1] * 0.5, j[2], j[2] + v[2] * L[2] * 0.42, fim]
        dor = [n[0], n[0], n[1], n[1], n[2], n[2]]
        r = [(12.0, 11.5), (11.6, 11.2), (11.4, 11.0), (10.5, 9.8), (10.7, 9.7), (10.2, 8.8), (8.5, 7.1)]
        e = corrente(p, pts, dor, r)
        B = base_de(v[2], n[2])
        e = smin(e, elipsoide(p, j[2] + v[2] * (L[2] * 0.50) - n[2] * 2.6, B, (8.4, 11.5, 7.6)), 4.0)
        B = base_de(v[1], n[1])
        e = smin(e, elipsoide(p, 0.5 * (j[1] + j[2]) - n[1] * 2.4, B, (8.8, 13.0, 8.6)), 5.0)
    else:
        rb, rm, rp = FORMA[d][3]
        fim = j[3] - v[2] * rp * 0.96
        rd = 0.52 * rm + 0.48 * rp
        pts = [j[0], j[0] + v[0] * L[0] * 0.58, j[1], j[1] + v[1] * L[1] * 0.52, j[2], j[2] + v[2] * L[2] * 0.40, fim]
        dor = [n[0], n[0], n[1], n[1], n[2], n[2]]
        r = [(rb, rb * 1.02), (rm * 1.03, rm * 1.0), (rm * 1.045, rm * 0.99), (rm * 0.965, rm * 0.92), (rd * 1.01, rd * 0.93), (rp * 1.03, rp * 0.90),
             (rp * 0.92, rp * 0.78)]
        e = corrente(p, pts, dor, r)
        k = rb / 8.9
        # coxins do lado da palma: cheios no meio das falanges, para os vincos caírem nas juntas
        for a_, meio, comp, desce in ((0, 0.60, 0.30, 1.9), (1, 0.50, 0.36, 1.6), (2, 0.50, 0.42, 1.5)):
            B = base_de(v[a_], n[a_]); rr = (rm, rm * 0.95, rp * 0.96)[a_]
            e = smin(e, elipsoide(p, j[a_] + v[a_] * L[a_] * meio - n[a_] * desce * k, B, (rr * 0.88, L[a_] * comp, rr * 0.90)), 4.0)
    # unha: a placa sobe um nada e tem um sulco em volta
    _, _, b = unha_uv(p, d)
    q = (p - J[d][2]) @ N[d][2]
    fora = sobe(0.0, 3.0, q)
    e = e - 0.30 * sobe(0.9, -0.9, b) * fora + 0.32 * np.exp(-((b - 0.5) / 0.9) ** 2) * fora
    return e


# ---------------------------------------------------------------- palma
def palma(p):
    I = np.eye(3)
    carpo = {'Index': (10.5, 6.0, -1.5), 'Middle': (1.5, 5.0, -3.0), 'Ring': (-7.5, 5.0, -2.5), 'Pinky': (-15.0, 6.0, 0.0)}
    dorso = np.array([0.0, 0.0, -1.0])
    e = None
    for d, (r0, r1) in (('Index', ((12.0, 13.5), (11.0, 10.6))), ('Middle', ((12.0, 14.0), (11.0, 10.6))),
                        ('Ring', ((12.0, 13.5), (10.6, 10.2))), ('Pinky', ((11.5, 12.5), (9.8, 9.2)))):
        b = bastao(p, np.array(carpo[d]), J[d][0] - np.array([0, 3.0, 0.0]), dorso, r0, r1)
        e = b if e is None else smin(e, b, 15.0)
    # punho: elipse que casa com a seção do antebraço
    e = smin(e, bastao(p, np.array([-0.5, -50.0, -1.5]), np.array([0.0, 6.0, -0.5]), dorso, (28.0, 23.0), (26.0, 18.5)), 14.0)
    # tenar (base do polegar), hipotenar (lado do mínimo) e a almofada na base dos dedos
    t = J['Thumb']; vt = un(t[1] - t[0])
    B = base_de(vt, un(np.array([0.35, -0.2, -0.9])))
    e = smin(e, elipsoide(p, t[0] + vt * 22.0 + np.array([-3.5, 1.0, 1.5]), B, (13.5, 27.0, 12.0)), 11.0)
    B = base_de(un([-0.20, 1.0, 0.03]), dorso)
    e = smin(e, elipsoide(p, np.array([-21.5, 34.0, 6.0]), B, (13.0, 32.0, 11.5)), 11.0)
    B = base_de(un([1.0, 0.22, 0.0]), dorso)
    e = smin(e, elipsoide(p, np.array([-5.0, 77.5, 4.5]), B, (13.0, 34.0, 7.4)), 12.0)
    # o oco da palma
    oco = elipsoide(p, np.array([-1.0, 47.0, 29.5]), base_de(un([-0.12, 1.0, 0.0]), dorso), (19.0, 31.0, 13.0))
    e = smax(e, -oco, 16.0)
    # nós da mão, no dorso
    for d, alto in (('Index', 1.2), ('Middle', 1.6), ('Ring', 1.1), ('Pinky', 1.0)):
        j = J[d][0]; r = FORMA[d][3][0]
        e = smin(e, elipsoide(p, j + np.array([0, -1.0, -alto]), I, (r * 0.92, r * 1.35, r * 0.96)), 9.0)
    return e


def membranas(p):
    """A pele entre os dedos, e entre o polegar e a palma."""
    e = None
    for a, b in (('Index', 'Middle'), ('Middle', 'Ring'), ('Ring', 'Pinky')):
        fa, fb = (0.42, 0.42) if b != 'Pinky' else (0.34, 0.46)
        pa = J[a][0] + (J[a][1] - J[a][0]) * fa; pb = J[b][0] + (J[b][1] - J[b][0]) * fb
        m = 0.5 * (pa + pb)
        qa = 0.5 * (J[a][0] + J[b][0])
        w = bastao(p, qa + np.array([0, 2.0, 1.0]), m + np.array([0, -4.0, 1.6]), np.array([0.0, 0.0, -1.0]), (6.0, 7.6), (4.6, 4.6))
        e = w if e is None else np.minimum(e, w)
    return e


def teia_polegar(p):
    t = J['Thumb']; i = J['Index'][0]
    a = t[0] + (t[1] - t[0]) * 0.62; b = np.array([18.0, 60.0, 0.0])
    n = un(np.cross(b - a, np.array([0.0, 1.0, 0.0])))
    e = bastao(p, a, b, n, (13.0, 8.2), (15.0, 9.5))
    a2 = t[1] - un(t[1] - t[0]) * 3.0; b2 = np.array([25.0, 72.0, 0.0])
    return smin(e, bastao(p, a2, b2, n, (5.0, 5.0), (6.5, 6.5)), 8.0)


def campo(p, partes=False):
    """Distância (mm) à pele da mão; negativa dentro."""
    p = np.asarray(p, np.float64)
    pal = palma(p)
    ded = {d: dedo(p, d) for d in DEDOS}
    f = None
    for d in DEDOS4:
        f = ded[d] if f is None else smin(f, ded[d], 1.6)
    f = smin(f, membranas(p), 5.0)
    e = smin(pal, f, 6.5)
    pol = smin(ded['Thumb'], teia_polegar(p), 9.0)
    e = smin(e, pol, 9.0)
    return (e, ded) if partes else e


def gradiente(f, p, h=0.15):
    g = np.zeros_like(p)
    for i in range(3):
        d = np.zeros(3); d[i] = h
        g[:, i] = (f(p + d) - f(p - d)) / (2 * h)
    return g


# ---------------------------------------------------------------- malha
def rede(f, lo, hi, h):
    """Superfície f=0 em quadrados (surface nets), depois relaxada sobre a própria superfície."""
    lo = np.asarray(lo, np.float64); hi = np.asarray(hi, np.float64)
    nn = np.ceil((hi - lo) / h).astype(int) + 1
    eixos = [lo[i] + h * np.arange(nn[i]) for i in range(3)]
    D = np.empty(nn)
    Y, Zz = np.meshgrid(eixos[1], eixos[2], indexing='ij')
    for i, x in enumerate(eixos[0]):
        D[i] = f(np.stack([np.full(Y.size, x), Y.ravel(), Zz.ravel()], 1)).reshape(Y.shape)
    S = D < 0
    soma = np.zeros(tuple(nn - 1) + (3,)); conta = np.zeros(tuple(nn - 1))
    grade = np.stack(np.meshgrid(*eixos, indexing='ij'), -1)
    for ax in range(3):
        a = [slice(None)] * 3; b = [slice(None)] * 3
        a[ax] = slice(0, -1); b[ax] = slice(1, None)
        Da, Db = D[tuple(a)], D[tuple(b)]
        cruza = S[tuple(a)] != S[tuple(b)]
        t = np.where(cruza, Da / np.where(cruza, Da - Db, 1.0), 0.0)
        P = grade[tuple(a)] + t[..., None] * (grade[tuple(b)] - grade[tuple(a)])
        o1, o2 = [k for k in range(3) if k != ax]
        for d1 in (0, 1):
            for d2 in (0, 1):
                s = [slice(None)] * 3
                s[o1] = slice(d1, nn[o1] - 1 + d1); s[o2] = slice(d2, nn[o2] - 1 + d2)
                c = cruza[tuple(s)]
                soma += P[tuple(s)] * c[..., None]; conta += c
    tem = conta > 0
    num = -np.ones(tuple(nn - 1), np.int64); num[tem] = np.arange(int(tem.sum()))
    V = soma[tem] / conta[tem][:, None]
    quads = []
    for ax in range(3):
        o1, o2 = [(1, 2), (2, 0), (0, 1)][ax]
        a = [slice(None)] * 3; b = [slice(None)] * 3
        a[ax] = slice(0, -1); b[ax] = slice(1, None)
        cruza = S[tuple(a)] != S[tuple(b)]
        cruza = cruza.copy()
        for o in (o1, o2):
            s = [slice(None)] * 3; s[o] = 0; cruza[tuple(s)] = False
            s = [slice(None)] * 3; s[o] = -1; cruza[tuple(s)] = False
        idx = np.argwhere(cruza)
        if len(idx) == 0:
            continue
        e1 = np.zeros(3, int); e1[o1] = 1; e2 = np.zeros(3, int); e2[o2] = 1
        q = np.stack([num[tuple((idx - e1 - e2).T)], num[tuple((idx - e2).T)], num[tuple(idx.T)], num[tuple((idx - e1).T)]], 1)
        dentro = S[tuple(a)][cruza]
        q[~dentro] = q[~dentro][:, ::-1]
        quads.append(q)
    Q = np.concatenate(quads)
    Q = Q[(Q >= 0).all(1)]
    usa = np.unique(Q); novo = -np.ones(len(V), np.int64); novo[usa] = np.arange(len(usa))
    return V[usa], novo[Q]


def relaxa(V, Q, f, voltas=30, fixo=None, passo=0.5):
    """Espalha os vértices por igual sem sair da superfície."""
    n = len(V)
    E = np.concatenate([Q[:, [0, 1]], Q[:, [1, 2]], Q[:, [2, 3]], Q[:, [3, 0]]])
    E = np.unique(np.sort(E, 1), axis=0)
    grau = np.bincount(E.ravel(), minlength=n).astype(np.float64)
    V = V.copy()
    for k in range(voltas):
        s = np.zeros_like(V)
        np.add.at(s, E[:, 0], V[E[:, 1]]); np.add.at(s, E[:, 1], V[E[:, 0]])
        d = s / grau[:, None] - V
        g = gradiente(f, V); g2 = np.maximum((g * g).sum(1), 1e-6)
        nr = g / np.sqrt(g2)[:, None]
        d -= nr * (d * nr).sum(1)[:, None]
        W = V + passo * d
        W -= gradiente(f, W) * (f(W) / g2)[:, None]
        if fixo is not None:
            W[fixo] = V[fixo]
        V = W
    for _ in range(3):
        g = gradiente(f, V); W = V - g * (f(V) / np.maximum((g * g).sum(1), 1e-6))[:, None]
        if fixo is not None:
            W[fixo] = V[fixo]
        V = W
    return V


# ---------------------------------------------------------------- pesos
FAIXA = {'Thumb': (15.0, 9.0, 7.5), 'Index': (10.5, 7.2, 5.6), 'Middle': (10.5, 7.4, 5.8), 'Ring': (10.0, 7.0, 5.5), 'Pinky': (9.0, 6.0, 4.8)}


def dist_corrente(p, d, antes=0.0):
    """Distância à corrente de ossos do dedo, começando 'antes' mm antes da primeira junta."""
    j = [np.asarray(q, np.float64) for q in J[d]]
    if antes:
        j[0] = j[0] - un(j[1] - j[0]) * antes
    m = np.full(len(p), np.inf)
    for a, b in zip(j[:-1], j[1:]):
        ab = b - a; t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
        m = np.minimum(m, np.linalg.norm(p - a - t[:, None] * ab, axis=1))
    return m


def passagem(p, d, i):
    """0 antes da junta i do dedo, 1 depois: medido ao longo da bissetriz dos dois ossos."""
    j = J[d]
    v1 = un(j[i + 1] - j[i])
    if i > 0:
        v0 = un(j[i] - j[i - 1])
    elif d == 'Thumb':
        v0 = v1
    else:
        v0 = un(np.array([0.0, 1.0, 0.0]) + v1)
    b = un(v0 + v1)
    r = FAIXA[d][i]
    return sobe(-r, r, (p - j[i]) @ b)


def pesos(p):
    """{osso: peso} para pontos da mão: 'Hand', 'Index1'... e as meias-juntas 'Index1Half'..."""
    p = np.asarray(p, np.float64)
    n = len(p)
    # a que dedo cada ponto pertence: perto da membrana, os dois vizinhos dividem
    dist = np.stack([dist_corrente(p, d) - FORMA[d][3][0] for d in DEDOS4], 1)
    m = np.exp(-(dist - dist.min(1, keepdims=True)) / 1.5)
    m /= m.sum(1, keepdims=True)
    # polegar: divide a carne da base (tenar) com a palma
    dt = dist_corrente(p, 'Thumb') - 11.0
    outros = np.minimum(dist.min(1), palma_sem_tenar(p))
    mt = sobe(6.5, -6.5, dt - outros)
    P = {}
    resta = np.ones(n)
    resto = 1 - mt
    for k, d in list(enumerate(DEDOS4)) + [(None, 'Thumb')]:
        mem = mt if d == 'Thumb' else resto * m[:, k]
        u = [passagem(p, d, i) for i in range(3)]
        a = [u[0] * (1 - u[1]), u[1] * (1 - u[2]), u[2]]
        # u crescente ao longo do dedo: quem passou da junta 2 passou da 1
        a[0] = np.maximum(0, np.maximum(u[0], u[1]) * (1 - u[1]))
        antes = 1 - np.clip(a[0] + a[1] + a[2], 0, 1)
        fam = [antes] + a
        # meia-junta: fica com o miolo da passagem, tirado por igual dos dois lados
        for i, forca in ((0, 0.45), (1, 0.9), (2, 0.9)):
            A, B = fam[i], fam[i + 1]; s = A + B
            q = np.where(s > 1e-9, B / np.maximum(s, 1e-9), 0.0)
            h = forca * 2 * np.minimum(q, 1 - q) * s
            fam[i] = np.maximum(A - h / 2, 0); fam[i + 1] = np.maximum(B - h / 2, 0)
            P['%s%dHalf' % (d, i + 1)] = h * mem
        for i in range(3):
            P['%s%d' % (d, i + 1)] = fam[i + 1] * mem
        resta -= sum(P['%s%d' % (d, i)] + P['%s%dHalf' % (d, i)] for i in (1, 2, 3))
    P['Hand'] = np.maximum(resta, 0)
    return P


def palma_sem_tenar(p):
    dorso = np.array([0.0, 0.0, -1.0])
    e = None
    for d, a in (('Index', (10.5, 6.0, -1.5)), ('Middle', (1.5, 5.0, -3.0)), ('Ring', (-7.5, 5.0, -2.5)), ('Pinky', (-15.0, 6.0, 0.0))):
        b = bastao(p, np.array(a), J[d][0], dorso, (12.0, 13.0), (11.0, 11.0))
        e = b if e is None else np.minimum(e, b)
    return e


def dedo_de(p):
    """Rótulo por ponto: 0 palma, 1 polegar ... 5 mínimo (para as zonas e para os pesos)."""
    P = pesos(p)
    soma = np.stack([sum(P['%s%d%s' % (d, i, x)] for i in (1, 2, 3) for x in ('', 'Half')) for d in DEDOS], 1)
    k = soma.argmax(1)
    return np.where(soma.max(1) > 0.5, k + 1, 0)


# ---------------------------------------------------------------- pintura
def _risco(d, meia, fio=0.18):
    """1 no meio de um risco de meia largura 'meia' (mm), 0 fora, com borda macia de 'fio' mm."""
    return np.clip((meia + fio - np.abs(d)) / (2 * fio), 0, 1)


def _polilinha(xy, pts):
    """Distância no plano da palma até uma linha quebrada suave, e a posição ao longo dela (0 a 1)."""
    pts = np.asarray(pts, np.float64)
    # Catmull-Rom para a linha ficar curva
    q = np.concatenate([2 * pts[:1] - pts[1:2], pts, 2 * pts[-1:] - pts[-2:-1]])
    fino = []
    for i in range(1, len(q) - 2):
        for t in np.linspace(0, 1, 8, endpoint=False):
            a, b, c, d = q[i - 1], q[i], q[i + 1], q[i + 2]
            fino.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    fino.append(pts[-1]); fino = np.array(fino)
    comp = np.r_[0, np.cumsum(np.linalg.norm(np.diff(fino, axis=0), axis=1))]
    dist = np.full(len(xy), np.inf); onde = np.zeros(len(xy))
    for i in range(len(fino) - 1):
        a, ab = fino[i], fino[i + 1] - fino[i]
        t = np.clip(((xy - a) @ ab) / (ab @ ab), 0, 1)
        dd = np.linalg.norm(xy - a - t[:, None] * ab, axis=1)
        m = dd < dist
        dist[m] = dd[m]; onde[m] = (comp[i] + t[m] * (comp[i + 1] - comp[i])) / comp[-1]
    return dist, onde


LINHAS_PALMA = (
    [(31.0, 69.0), (24.0, 63.0), (18.5, 52.0), (15.5, 38.0), (14.5, 24.0), (13.0, 13.0)],         # em volta do polegar
    [(30.0, 70.0), (18.0, 65.5), (4.0, 59.0), (-10.0, 50.0), (-20.0, 43.0)],                      # atravessa o meio
    [(-39.0, 63.0), (-26.0, 65.5), (-10.0, 71.0), (4.0, 77.0), (13.0, 84.0)],                     # sob os dedos
)


def pinta(p, nrm, pele):
    """Cor (0-255) de cada ponto da mão. p em mm no quadro da mão, nrm a normal ali, pele a cor de base (n x 3)."""
    p = np.asarray(p, np.float64); cor = np.array(pele, np.float64)
    P = pesos(p)
    zn = nrm[:, 2]

    def mistura(c, alvo, f):
        return c + (np.asarray(alvo, np.float64) - c) * np.clip(f, 0, 1)[:, None]

    def escurece(c, f):
        return c * (1 - np.clip(f, 0, 1)[:, None] * np.array([0.20, 0.30, 0.34]))
    # a palma é um pouco mais clara e rosada; pontas dos dedos e nós mais corados
    cor = mistura(cor, cor * np.array([1.045, 1.035, 1.03]), sobe(-0.1, 0.6, zn) * sobe(2, 16, p[:, 1]))
    corado = np.zeros(len(p))
    for d in DEDOS:
        j = J[d]
        corado = np.maximum(corado, 0.55 * sobe(16.0, 3.0, np.linalg.norm(p - j[3], axis=1)))
        for i in ((1, 2) if d != 'Thumb' else (1, 2)):
            corado = np.maximum(corado, 0.45 * sobe(9.5, 3.0, np.linalg.norm(p - (j[i] + N[d][min(i, 2)] * 6.0), axis=1)))
    for d in DEDOS4:
        corado = np.maximum(corado, 0.40 * sobe(13.0, 4.0, np.linalg.norm(p - (J[d][0] + np.array([0, 0, -9.0])), axis=1)))
    cor = mistura(cor, cor * np.array([1.0, 0.915, 0.89]), corado)

    fam = {d: sum(P['%s%d%s' % (d, i, x)] for i in (1, 2, 3) for x in ('', 'Half')) for d in DEDOS}
    # vincos das juntas: do lado da palma, traços que somem nas laterais; no dorso, risquinhos curtos
    for d in DEDOS:
        j = J[d]; meu = sobe(0.55, 0.9, fam[d])
        for i in (1, 2):
            v = un(un(j[i + 1] - j[i]) + un(j[i] - j[i - 1])); n = un(N[d][i] + N[d][i - 1]); s = np.cross(v, n)
            q = p - j[i]; a = q @ v; ang = np.arctan2(q @ s, -(q @ n))        # 0 no meio da palma do dedo
            dentro = sobe(1.35, 0.75, np.abs(ang))
            arco = 0.9 * (ang / 1.3) ** 2
            desl = (-1.1, 1.3) if (i == 1 and d != 'Thumb') else (0.0,)
            for k_, o in enumerate(desl):
                f = _risco(a - o + arco, 0.30 * (0.4 + 0.6 * dentro)) * dentro
                cor = escurece(cor, 0.62 * f * meu * (1.0 if k_ == 0 else 0.7))
            ang2 = np.arctan2(q @ s, q @ n); topo = sobe(0.85, 0.35, np.abs(ang2))
            for o, c in ((-2.1, 0.7), (0.0, 1.0), (2.1, 0.7)) if i == 1 else ((-1.0, 0.8), (1.0, 0.8)):
                f = _risco(a - o - np.sign(o) * 0.8 * (ang2 / 0.8) ** 2, 0.20) * sobe(0.85 * c, 0.45 * c, np.abs(ang2))
                cor = escurece(cor, 0.34 * f * topo * meu)
    # vinco na raiz de cada dedo
    for d in DEDOS4:
        j = J[d]; v = un(j[1] - j[0]); s = np.cross(v, N[d][0]); q = p - j[0]
        a = q @ v; ang = np.arctan2(q @ s, -(q @ N[d][0]))
        f = _risco(a - 21.0 * (FORMA[d][2][0] / 42.0) + 1.2 * (ang / 1.2) ** 2, 0.30) * sobe(1.15, 0.6, np.abs(ang))
        cor = escurece(cor, 0.55 * f * sobe(0.5, 0.8, fam[d]))
    # linhas da palma
    lado = sobe(0.15, 0.55, zn)
    for pts in LINHAS_PALMA:
        dist, t = _polilinha(p[:, :2], pts)
        fino = np.minimum(sobe(0, 0.18, t), sobe(1, 0.72, t))
        f = _risco(dist, 0.10 + 0.34 * fino) * (0.35 + 0.65 * fino)
        cor = escurece(cor, 0.62 * f * lado * (1 - sobe(0.6, 0.95, fam['Thumb'])))
    # dobra do punho
    f = _risco(p[:, 1] - 3.0 - 1.6 * np.cos(p[:, 0] / 25.0 * 1.3) + 1.6, 0.26) * sobe(0.1, 0.6, zn) * sobe(24, 14, np.abs(p[:, 0]))
    cor = escurece(cor, 0.45 * f)
    # unhas
    for d in DEDOS:
        u, v, b = unha_uv(p, d)
        meu = (fam[d] > 0.5) & ((p - J[d][2]) @ N[d][2] > 0)
        dentro = np.clip(0.5 - b / 0.30, 0, 1) * meu
        base = np.array([232.0, 178.0, 152.0])
        c = np.tile(base, (len(p), 1))
        # meia-lua clara na cutícula, borda livre clara na ponta e um brilho de um lado só
        o, B, u0, u1, larg, raio = unha_de(d)
        comp = u1 - u0
        lua = np.clip(0.5 + (0.17 - u - 0.10 * v ** 2) * comp / 0.35, 0, 1)
        c = mistura(c, [243.0, 205.0, 184.0], 0.75 * lua)
        livre = np.clip(0.5 + (u - 0.905 + 0.05 * v ** 2) * comp / 0.30, 0, 1)
        c = mistura(c, [250.0, 232.0, 216.0], livre)
        brilho = _risco((v + 0.38) * larg, 0.55) * sobe(0.26, 0.34, u) * sobe(0.76, 0.66, u)
        c = mistura(c, [252.0, 226.0, 208.0], 0.85 * brilho)
        cor = cor + (c - cor) * dentro[:, None]
        traco = _risco(b - 0.12, 0.17 + 0.10 * sobe(0.35, 0.0, u), 0.15) * meu * np.where(u > 0.93, 0.55, 1.0)
        cor = mistura(cor, [141.0, 84.0, 62.0], 0.85 * traco)
    return np.clip(cor, 0, 255)
