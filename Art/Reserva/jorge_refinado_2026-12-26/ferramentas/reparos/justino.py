"""Acertos só do Pai Justino, chamados por mor_corpo.py.

pinta   cabelo, costeletas e barba viram uma casca só, que sai do crânio, com a linha do pelo desenhada em ângulos. O pelo é repartido em
        mechas curtas (Mechas): a mesma conta dá a borda dentada, o relevo e o risco cinza da pintura. Na coroa e na nuca ele rareia fio a
        fio sobre a pele, que a casca continua (calota lisa no alto da cabeça, saia em volta da nuca). Por cima vão mechas soltas de
        verdade (tufos). O colar vira contas, no caminho das de antes. A roupa branca perde as sombras que vinham desenhadas (limpa_roupa).
        O nariz ganha um pouco de relevo e a bochecha perde as quinas junto da barba (relevo_nariz); as feições são pintadas em planos de luz e
        sombra, com a boca pequena debaixo do bigode (feicoes).
        O avesso do pano do ombro ganha o mesmo xadrez do direito (avesso) e os riscos pretos da roupa branca saem (tira_riscos).
malha   camisa, faixa e quadril da calça com triângulos menores e lisos (tronco); a ponta de trás do pano mais para o meio das costas e mais
        longe da manga (recuo). Pernas e mangas também miúdas (fia). O pano do ombro cai a 7 mm das costas, fino e em malha que curva; os ossos dele não mudam
        (assenta_pano).
        No fim da pintura: a pele de pescoço, canelas, pés e braços num tom só (pele_una), as sombras pintadas do algodão mais leves (algodao) e a ponta das
        duas mangas refeita, com cotovelo, pregas e punho arregaçado (mangas).
pesos   as contas andam com o meio do peito, na altura de cada uma, e o U fica U com o tronco curvado; a barra da camisa e a faixa dobram
        juntas; o fundilho vai com as duas coxas e a axila não dobra sobre si (assento); e as normais da roupa branca e das mechas soltas (roupa), nas três malhas.
formas  'piteira': os lábios abrem um furo redondo no meio e abraçam a peça."""
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
import mor_face as MF, mor_face_pinta as FP
from mor_face import suave, borra, borra_so, RES, LADO

MEIO, OZ = -.1338 + 401.5 * .000325, 1.4483 + 428 * .000325        # meio dos olhos (mor_rosto_vivo.G)
GUARDA = {}
# a linha do pelo do lado esquerdo, em graus vistos do meio da cabeça: azimute (0 frente, 90 orelha, 180 nuca) e altura
ROSTO_ = ((35.5, -9.6), (39, -7.6), (42.5, -3.5), (45.5, 3), (47.3, 11), (48, 20), (48.6, 29), (49.6, 37), (51, 43), (54.5, 47.6))        # bochecha, costeleta, têmpora
ALTO_ = ((61, 49.4), (75, 48.2), (90, 46.6), (120, 43.4), (150, 41), (180, 39.8))        # debaixo do chapéu
NUCA_ = ((180, -33.5), (168, -32.4), (155, -28.4), (142, -22.6), (129, -17.2), (116, -12.4), (105, -7), (98, -.5), (96, 7), (97.5, 15), (97, 23), (92, 30), (84, 33.6), (76, 33.4), (69, 30), (64.5, 23), (62, 14), (61, 4), (61.2, -8), (60.5, -19), (57, -30), (50, -40), (40, -47.5), (28, -52), (14, -54.4), (0, -55))


def curva(p, n=24):
    p = np.array(p, float); q = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]]); s = np.linspace(0, len(p) - 1 - 1e-9, n * (len(p) - 1) + 1); i = s.astype(int); t = (s - i)[:, None]; a, b, c, d = q[i], q[i + 1], q[i + 2], q[i + 3]
    return .5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3)


def rumo(ae): a, e = np.radians(np.asarray(ae, float)).T; return np.stack([np.sin(a) * np.cos(e), -np.cos(a) * np.cos(e), np.sin(e)], 1)
def angulos(D): D = D / np.linalg.norm(D, axis=1)[:, None]; return np.stack([np.degrees(np.arctan2(D[:, 0], -D[:, 1])), np.degrees(np.arcsin(np.clip(D[:, 2], -1, 1)))], 1)


def uni(v): return v / np.linalg.norm(v)


def pedacos(n, F):
    pai = list(range(n))
    def r(a):
        while pai[a] != a: pai[a] = pai[pai[a]]; a = pai[a]
        return a
    for f in F.tolist():
        a = r(f[0])
        for b in f[1:]: pai[r(b)] = a
    return np.array([r(i) for i in range(n)])


def dentro(poli, q):
    d = np.zeros(len(q), bool)
    for a, b in zip(poli, np.roll(poli, -1, 0)):
        k = (a[1] > q[:, 1]) != (b[1] > q[:, 1]); d ^= k & (q[:, 0] < a[0] + (q[:, 1] - a[1]) * (b[0] - a[0]) / (b[1] - a[1] if abs(b[1] - a[1]) > 1e-12 else 1e-12))
    return d


def bola(n):
    """Esfera de triângulos quase iguais."""
    g = (1 + 5 ** .5) / 2; V = [(-1, g, 0), (1, g, 0), (-1, -g, 0), (1, -g, 0), (0, -1, g), (0, 1, g), (0, -1, -g), (0, 1, -g), (g, 0, -1), (g, 0, 1), (-g, 0, -1), (-g, 0, 1)]; V = np.array(V, float); V /= np.linalg.norm(V, axis=1)[:, None]
    F = np.array([(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)])
    for _ in range(n): V, F = parte(V, F, np.ones(len(F), bool))
    return V, F


def parte(V, F, quais):
    """Divide em quatro os triângulos pedidos e acerta os vizinhos, sem deixar emenda aberta."""
    V = list(V); meio = {}
    for f in F[quais]:
        for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])):
            k = (min(a, b), max(a, b))
            if k not in meio: m = V[a] + V[b]; meio[k] = len(V); V.append(m / np.linalg.norm(m))
    S = []
    for f in F.tolist():
        m = [meio.get((min(f[i], f[(i + 1) % 3]), max(f[i], f[(i + 1) % 3]))) for i in range(3)]; n = sum(x is not None for x in m)
        if n == 0: S.append(f)
        elif n == 3: S += [(f[0], m[0], m[2]), (m[0], f[1], m[1]), (m[2], m[1], f[2]), (m[0], m[1], m[2])]
        elif n == 1: i = next(j for j in range(3) if m[j] is not None); a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]; S += [(a, m[i], c), (m[i], b, c)]
        else: i = next(j for j in range(3) if m[j] is None); a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]; p, q = m[(i + 1) % 3], m[(i + 2) % 3]; S += [(p, c, q), (a, b, p), (a, p, q)]
    return np.array(V), np.array(S)


def vizinhos(n, F): e = np.unique(np.sort(np.concatenate([F[:, :2], F[:, 1:], F[:, ::2]]), 1), axis=0); return e, np.maximum(np.bincount(e[:, 0], minlength=n) + np.bincount(e[:, 1], minlength=n), 1)
def media(x, e, g): return (np.bincount(e[:, 0], x[e[:, 1]], len(x)) + np.bincount(e[:, 1], x[e[:, 0]], len(x))) / g


def espalha(x, vale, e, g, voltas=400):
    """Preenche o que não vale a partir dos vizinhos que valem."""
    x = np.where(vale, x, 0.); ok = vale * 1.
    for _ in range(80):
        s, q = np.bincount(e[:, 0], (x * ok)[e[:, 1]], len(x)) + np.bincount(e[:, 1], (x * ok)[e[:, 0]], len(x)), np.bincount(e[:, 0], ok[e[:, 1]], len(x)) + np.bincount(e[:, 1], ok[e[:, 0]], len(x))
        k = (ok == 0) & (q > 0)
        if not k.any(): break
        x[k] = s[k] / q[k]; ok[k] = 1
    for _ in range(voltas): x = np.where(vale, x, media(x, e, g))
    return x


def texeis(t, borda=1.):
    """Texels de um triângulo (3, 2) em pixels e um pouco além dele: linha, coluna, pesos dos três cantos e quanto passou da borda."""
    a, b, c = t - .5; lo = np.floor(t.min(0) - .5 - borda).astype(int); hi = np.ceil(t.max(0) - .5 + borda).astype(int); x, y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
    if abs(d) < 1e-6: return None
    w1 = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / d; w2 = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / d; w0 = 1 - w1 - w2; al = np.maximum(-np.minimum(np.minimum(w0, w1), w2), 0) * np.sqrt(abs(d)); k = al < borda; return y[k], x[k], np.stack([w0[k], w1[k], w2[k]], 1), al[k]


def tira_media(x, e, g, voltas):
    for _ in range(voltas): x = media(x, e, g)
    return x


class Mechas:
    """O cabelo repartido em mechas curtas, como telhas: cada uma nasce num ponto da casca, desce com o fio e termina em ponta por cima da
    seguinte. É a mesma conta para a malha (altura e borda) e para a pintura (contorno e tom), então uma combina com a outra."""
    def __init__(m, dist):
        r = np.random.RandomState(11); n = 9000; z = r.uniform(-.86, .80, n); a = r.uniform(0, np.pi, n); D = np.stack([np.sin(a) * np.sqrt(1 - z * z), -np.cos(a) * np.sqrt(1 - z * z), z], 1); d = dist(D); D = D[d > .8]; ae = angulos(D); T = m.fluxo(D); m.L = []
        for q, t, (az, el) in zip(D, T, ae):
            barba = az < 80 and el < 14; L = r.uniform(26, 40) if barba else r.uniform(20, 34); W = r.uniform(2.6, 4.6); b = np.cross(q, t)
            if any(((90 * (q - o[0]) @ o[1]) / (o[3] * .50)) ** 2 + ((90 * (q - o[0]) @ o[2]) / (o[4] * 1.55)) ** 2 < 1 for o in m.L): continue
            g = np.radians(r.uniform(-9, 9)); t = t * np.cos(g) + b * np.sin(g); m.L.append((q, t, np.cross(q, t), L, W, r.uniform(-.006, .006), r.uniform(-1, 1)))
        # os dois lados iguais só na costeleta e no maxilar, que dividem a mesma pintura; na frente e na nuca as do outro lado são outras
        v = []
        for q, t, b, L, W, c, k in m.L:
            az = angulos(q[None])[0, 0]
            if az > 1.5 or 1: v.append((q * (-1, 1, 1), t * (-1, 1, 1), -b * (-1, 1, 1), L, W, -c, k))
        for i, (q, t, b, L, W, c, k) in enumerate(v):
            az = -angulos(q[None])[0, 0]; solto = max(float(suave(28, 18, az)), float(suave(92, 108, az)))
            if solto > 0: g = r.uniform(-.16, .16) * solto; q2 = uni(q + t * r.uniform(-7, 7) / 90 * solto + b * r.uniform(-3, 3) / 90 * solto); t2 = t * np.cos(g) + b * np.sin(g); t2 = uni(t2 - q2 * (t2 @ q2)); v[i] = (q2, t2, np.cross(q2, t2), L * (1 + r.uniform(-.2, .2) * solto), W * (1 + r.uniform(-.15, .15) * solto), c, r.uniform(-1, 1))
        m.L += v; print('[justino] mechas', len(m.L))

    @staticmethod
    def fluxo(D):
        """Para onde o fio desce em cada ponto."""
        ae = angulos(D); a = np.abs(ae[:, 0]); el = ae[:, 1]; baixo = np.stack([-D[:, 0] * -D[:, 2], -D[:, 1] * -D[:, 2], -(1 - D[:, 2] ** 2)], 1); baixo /= np.linalg.norm(baixo, axis=1)[:, None] + 1e-9; lado = np.cross(baixo, D) * np.where(D[:, 0] > 0, 1, -1)[:, None]        # lado: para a frente
        lado = np.where((lado[:, 1] > 0)[:, None], -lado, lado); g = -34 * suave(58, 78, a) * suave(118, 98, a) * suave(6, 20, el) + 12 * suave(112, 128, a) * suave(179, 160, a) * suave(8, -14, el) * -1; g = np.radians(g)
        return baixo * np.cos(g)[:, None] + lado * np.sin(g)[:, None]

    def le(m, D):
        """Para cada ponto: quanto entra na mecha mais funda (mm), e, na que está por cima, a distância da beira, o caminho da raiz à ponta e o tom dela."""
        n = len(D); fundo = np.full(n, -9.); beira = np.zeros(n); de = np.zeros(n); fio = np.zeros(n); R = borra(np.random.RandomState(5).rand(512, 512), .8); R = (R - R.mean()) / R.std(); u = np.full(n, -1.); tom = np.zeros(n); D = D.astype(np.float32)
        for q, t, b, L, W, c, k in m.L:
            i = np.where((D @ q.astype(np.float32)) > np.cos((L + 8) / 90))[0]
            if not len(i): continue
            e = (D[i] - q) * 90; x = e @ t; y = e @ b - c * x * x; v = x / L; w = W * np.interp(v, (-.3, -.22, -.1, .1, .4, .62, .82, .94, 1, 1.3), (-.4, 0, .6, .95, 1, .86, .52, .22, 0, -1.2)); f = w - np.abs(y); fundo[i] = np.maximum(fundo[i], f); j = (f > 0) & (v > u[i]); o = i[j]; u[o] = v[j]; beira[o] = f[j]; tom[o] = k; de[o] = np.sign(y[j]) * np.sign(k); a_ = np.floor(y[j] / .24 + 256 + 37 * k).astype(int) % 512; z = x[j] / 5 + 9 + 200 * abs(k); z0 = np.floor(z).astype(int); z = z - z0; z = z * z * (3 - 2 * z); fio[o] = R[a_, z0 % 512] * (1 - z) + R[a_, (z0 + 1) % 512] * z
        return fundo, beira, u, tom, de, fio


class Pelo:
    """A casca: por onde passa a linha do pelo, a que altura fica do crânio, e a malha."""
    def __init__(s, P, F, pc, meio, oz):
        s.meio, s.oz = meio, oz; s.C = np.array((meio, -.005, 1.54)); lista = {k: np.where(pc == k)[0] for k in np.unique(pc)}; topo = P[:, 2].max()
        s.corpo = max(lista, key=lambda k: len(lista[k])); novos = {k: q for k, q in lista.items() if k != s.corpo}
        s.chapeu = next(k for k, q in novos.items() if P[q, 2].max() > topo - .004); s.velho = max((k for k, q in novos.items() if P[q, 2].min() > 1.40 and P[q, 2].max() < topo - .06 and np.ptp(P[q, 0]) > .15), key=lambda k: len(lista[k])); s.frente = max((k for k, q in novos.items() if P[q, 2].max() < 1.56 and P[q, 1].max() < -.02 and np.ptp(P[q, 0]) > .10), key=lambda k: len(lista[k]))
        fp = pc[F[:, 0]]; s.pele = BVHTree.FromPolygons(P.tolist(), F[fp == s.corpo].tolist()); s.aba = BVHTree.FromPolygons(P.tolist(), F[fp == s.chapeu].tolist()); s.fora = BVHTree.FromPolygons(P.tolist(), F[(fp == s.velho) | (fp == s.frente)].tolist()); s.linha(); s.mechas = Mechas(s.dist)

    def raio(s, arv, D, lim=.17): return np.array([lim - h[3] if (h := arv.ray_cast(Vector(s.C + d * lim), Vector(-d), lim * .75))[0] is not None else np.nan for d in D])

    def de_frente(s, u, v):
        """Pontos da pele vistos de frente, em mm do rosto."""
        S = []
        for a, b in zip(u, v): h = s.pele.ray_cast(Vector((s.meio + a / 1000, -.3, s.oz + b / 1000)), Vector((0, 1, 0)), .30); S.append(h[0] if h[0] is not None else (np.nan,) * 3)
        return np.array(S)

    def linha(s):
        a = np.linspace(0, 40, 60); alto = np.interp(a, (0, 3, 12, 20, 28, 35, 43), (-54.5, -53, -51.8, -53.5, -58.0, -61.0, -61.5)); big = angulos(s.de_frente(a, alto) - s.C); big = big[(big[:, 0] < 31) & (big[:, 0] >= 0)]; big[0, 0] = 0
        meia = np.concatenate([big, curva(np.concatenate([big[-4:-1:2], ROSTO_, ALTO_]))[24:], curva(NUCA_)]); esq = meia.copy(); s.contorno = [np.concatenate([meia, (meia * (-1, 1))[::-1]])]
        t = np.linspace(0, 2 * np.pi, 140, endpoint=False); s.contorno.append(angulos(s.de_frente(21.6 * np.cos(t), -80.6 + 9.0 * np.sin(t)) - s.C)); s.beira = []
        for c in s.contorno:
            c = np.concatenate([np.linspace(p, q, max(int(np.abs(q - p).max() / .35), 1), endpoint=False) for p, q in zip(c, np.roll(c, -1, 0)) if abs(p[0] - q[0]) < 90 and min(abs(p[0]), abs(q[0])) < 179.5]); s.beira.append(rumo(c) * .090)
        s.beira = np.concatenate(s.beira)

    def dist(s, D):
        """Milímetros para dentro da linha do pelo (negativo: pele)."""
        ae = angulos(D); q = rumo(ae) * .090; ae[:, 0] = np.clip(ae[:, 0], -179.9, 179.9); d = np.concatenate([np.sqrt(((q[i:i + 400, None] - s.beira[None]) ** 2).sum(2).min(1)) for i in range(0, len(q), 400)]) * 1000; return np.where(dentro(s.contorno[0], ae) & ~dentro(s.contorno[1], ae), d, -d)

    def onde(s, D):
        """mm abaixo da linha de cima (a da coroa calva), mm para dentro da calota que cobre o topo da cabeça, e a saia de pele em volta da nuca."""
        ae = angulos(D); a = np.abs(ae[:, 0]); alto = np.interp(a, *np.array(((0, 90), (50, 90)) + ((54.5, 47.6),) + ALTO_).T); return (alto - ae[:, 1]) * 1.571, (ae[:, 1] - np.interp(a, (0, 25, 40, 52, 61, 90, 120, 180), (44, 42.5, 38, 37, 43, 42, 39, 35))) * 1.571, 2.4 + 7.6 * suave(108, 124, a) * suave(4, -8, ae[:, 1])

    def dente(s, D, d=None):
        """A distância até a linha do pelo com as pontas das mechas: fora da linha só o que alguma mecha alcança."""
        d = s.dist(D) if d is None else d; f = s.mechas.le(D)[0]; a = np.abs(angulos(D)[:, 0]); k = suave(36, 50, a); return d * (1 - k) + k * np.maximum(d - 3.2, np.minimum(f * 1.15, d + 7.5))

    def cobre(s, D, d, du):
        """Quanto da pele o pelo esconde (0 a 1 e além): na coroa e na nuca ele rareia em mais de um centímetro, no rosto em poucos milímetros."""
        ae = angulos(D); a = np.abs(ae[:, 0]); t = suave(30, 16, du) * suave(56, 92, a); n = suave(104, 122, a) * suave(6, -6, ae[:, 1]) * (1 - t); q = (d + 1.2 + 4.8 * n) / (3.4 + 6.6 * n); return np.clip(np.where(a > 50, q * (1 - t) + np.minimum((du + 7) / 19, np.where(du > 16, q, 9)) * t, q), -1, 1.7)

    def tom_pele(s, P, F, quais, uv, px):
        """A cor da pele debaixo de cada ponto da casca, tirada da pintura do corpo: a saia e a calota continuam a pele em volta."""
        T = F[quais]; U = uv[quais]; H, W = px.shape[:2]; n = len(s.X); cor = np.zeros((n, 3)); vale = np.zeros(n, bool)
        for i, p in enumerate(s.X):
            q, _, k, _ = s.pele.find_nearest(Vector(p)); w = np.clip(np.linalg.lstsq(np.vstack([P[T[k]].T, np.ones(3) * .3]), np.append(q, .3), rcond=None)[0], 0, 1); x, y = (w / w.sum()) @ U[k]; x, y = int(np.clip(x, 2, W - 3)), int(np.clip(y, 2, H - 3)); c = np.median(px[y - 2:y + 3, x - 2:x + 3, :3].reshape(-1, 3), 0); cor[i] = c; vale[i] = c[0] > c[2] * 1.45 and .28 < c.sum() < 1.0
        med = s.med = np.median(cor[vale], 0); vale &= np.abs(cor - med).max(1) < .065; e, g = vizinhos(n, s.S); s.sk = np.stack([tira_media(espalha(cor[:, k], vale, e, g, 60), e, g, 6) for k in range(3)], 1); f = suave(8, 26, s.dc)[:, None]; s.sk = s.sk * (1 - f) + med * f; print('[justino] pele em volta', med.round(3), 'pontos com cor', int(vale.sum()), 'de', n)

    def fios_tom(s, D, d, cob, fino, grosso, larga):
        """Claro e escuro do pelo: mechas com a raiz mais funda e a ponta clara, a beira de cada uma em cinza, e grisalho onde ele rareia."""
        _, beira, u, k, de, fm = s.mechas.le(D); tem = u >= 0; fino = np.where(tem, fm, fino); q = np.where(tem, suave(.80, .10, beira + .10 * fino + .16 * grosso) * suave(.15, .45, u) * np.where(de > 0, 1, .15) * suave(-.9, .3, larga + 1.2 * np.abs(k)), 0); ralo = suave(1.25, .30, cob)
        return (1 + .026 * fino + .020 * grosso + .016 * larga + np.where(tem, .022 * k + .02 * suave(.2, .9, u) - .02, -.04)) * (1 - .20 * q) * (1 - .30 * ralo) * (1 - .10 * suave(.7, 1.9, larga))

    def tufos(s, px):
        """Mechas de verdade, soltas da casca, na nuca, atrás do maxilar e debaixo do queixo: o contorno do pelo deixa de ser uma linha só."""
        r = np.random.RandomState(4); casca = BVHTree.FromPolygons(s.X.tolist(), s.S.tolist()); L = []; nuca = np.array([p for p in NUCA_ if p[0] >= 105])[::-1]
        for sobe, passo, solta in ((4, 6., .30), (11, 6.5, .22), (19, 8, .16)):
            for a in np.arange(112 + sobe * .3, 248 - sobe * .3, passo): a += r.uniform(-2, 2); L.append((a, np.interp(180 - abs(a - 180), *nuca.T) + sobe + r.uniform(-2, 2), r.uniform(16, 25), r.uniform(2.6, 4.2), solta, r.uniform(-12, 12), sobe < 6))
        for a, e in ((62.5, 12), (59.5, 4), (60, -5), (58, -14), (57.5, -23), (53, -32), (46, -40)):
            for q in (1, -1): L.append((q * (a - 2.5 + r.uniform(-1, 1)), e + r.uniform(-2, 2), r.uniform(15, 22), r.uniform(2.6, 3.8), .24, q * r.uniform(-16, -6), False))
        for e, az in ((-37, (-35, -28, -20.5, -13, -6, 1, 8, 15.5, 23, 31)), (-29, (-38, -31, -24, -16, 17, 25, 32, 39))):
            for a in az: L.append((a + r.uniform(-2, 2), e + r.uniform(-2, 2), r.uniform(17, 29), r.uniform(2.8, 4.4), r.uniform(.28, .52) if e < -35 else .20, r.uniform(-8, 8), e < -35))
        H, W = px.shape[:2]; X, S, U = [], [], []; n = 6; x0, y0, lg, al = 2700, 24, 40, 132; yy, xx = np.mgrid[0:al, 0:lg]; v = yy / al; h = np.abs(xx / (lg - 1) - .5) * 2
        for i in range(3):
            f = np.random.RandomState(60 + i).rand(al + 40, lg); f = np.stack([np.convolve(f[:, c], np.ones(41) / 41, 'valid') for c in range(lg)], 1); f = (f - f.mean()) / f.std(); px[y0 - 8:y0 + al + 8, x0 + i * 60 - 8:x0 + i * 60 + lg + 8, :3] = s.cor; px[y0:y0 + al, x0 + i * 60:x0 + i * 60 + lg, :3] = s.cor * ((1 + .022 * f + .035 * v - .02) * (1 - .15 * suave(.62, 1, h) * suave(.15, .5, v)) * (1 + .02 * (i - 1)))[..., None]
        s.tinta = []
        for i, (a, e, cp, lar, solta, gira, risca) in enumerate(L):
            q = rumo([(a, e)])[0]; t = Mechas.fluxo(q[None])[0]; b = np.cross(q, t); g = np.radians(gira); t = t * np.cos(g) + b * np.sin(g); at = np.linspace(-.12, 1, n + 1); C = []; h0 = casca.ray_cast(Vector(s.C + q * .17), Vector(-q), .14)
            if h0[0] is None: continue
            p0, nn = np.array(h0[0]), np.array(h0[1]); nn = nn if nn @ q > 0 else -nn; nn = uni(.5 * nn + .5 * q); d3 = uni(t - nn * (t @ nn))
            for u in at:
                dq = uni(q + t * u * cp / 92); rr = np.nanmax(np.concatenate([s.raio(casca, [dq]), s.raio(s.pele, [dq]), [.05]])); rente = s.C + dq * rr; livre = p0 + d3 * u * cp / 1000; m = solta * suave(.1, 1, u); C.append(rente * (1 - m) + livre * m + nn * (-.0002 + .0009 * suave(0, .5, u) + .0004 * u))
            C = np.array(C); w = lar / 1000 * np.interp(at, (-.12, .12, .4, .65, .85, 1), (.8, 1, .92, .68, .34, .03)); T = np.gradient(C, axis=0); b0 = len(X); k = i % 3
            for j in range(n + 1):
                s.tinta += [0. if risca and at[j] > (.6 if e > -30 or a > 90 else .75) else .06] * 3; tt = uni(T[j]); ld = uni(np.cross(nn, tt)); no = np.cross(tt, ld); fu = min(1, w[j] / .003); base = C[j] - no * (.0014 * fu if j else .003)
                X += [base - ld * w[j], C[j] + no * (.0012 * fu if j else -.002), base + ld * w[j]]
            uvp = lambda c, j: ((x0 + k * 60 + (2, lg / 2, lg - 2)[c]) / W, (y0 + 3 + (al - 6) * j / n) / H)
            for j in range(n):
                for c in range(3):
                    A = [(c, j), ((c + 1) % 3, j), ((c + 1) % 3, j + 1), (c, j + 1)]; Q = [b0 + 3 * y + z for z, y in A]; G = [uvp(z, y) for z, y in A]
                    for f in ((0, 1, 2), (0, 2, 3)): S.append([Q[z] for z in f]); U.append([G[z] for z in f])
            S.append([b0, b0 + 2, b0 + 1]); U.append([uvp(0, 0), uvp(2, 0), uvp(1, 0)]); S.append([b0 + 3 * n, b0 + 3 * n + 1, b0 + 3 * n + 2]); U.append([uvp(0, n), uvp(1, n), uvp(2, n)])
        X = np.array(X); S = np.array(S); m = 3 * (n + 1); mio = X.reshape(-1, m, 3).mean(1); no = np.cross(X[S[:, 1]] - X[S[:, 0]], X[S[:, 2]] - X[S[:, 0]]); viram = np.bincount(S[:, 0] // m, (no * (X[S[:, 0]] - mio[S[:, 0] // m])).sum(1))[S[:, 0] // m] < 0
        for i in np.where(viram)[0]: S[i] = S[i][::-1]; U[i] = U[i][::-1]
        print('[justino] mechas soltas', len(mio), 'triângulos', len(S), 'viradas', int(viram.sum())); s.tufo = X; return X, S, U

    def malha(s):
        V, F = bola(5); perto = s.dist(V); V, F = V, F
        k = (perto[F].max(1) > -7); ae = angulos(V[F].mean(1)); fina = k & (np.abs(perto[F]).min(1) < np.where(np.abs(ae[:, 0]) < 30, 2.4, 1.4)) & (np.abs(ae[:, 0]) < 58) & (ae[:, 1] < 38) & (ae[:, 1] > -30); fina |= (np.abs(ae[:, 0]) > 104) & (ae[:, 1] < 4) & (perto[F].min(1) < 7) & (perto[F].max(1) > -8); V, F = parte(V, F, fina); liso = s.dist(V); d = s.dente(V, liso); du, dc, saia = s.onde(V); e, g = vizinhos(len(V), F); util = (d > -14) | (dc > -12); ae = angulos(V)
        rp = np.full(len(V), np.nan); rp[util] = s.raio(s.pele, V[util]); orelha = (np.abs(ae[:, 0]) > 65) & (np.abs(ae[:, 0]) < 99.5) & (ae[:, 1] > -12) & (ae[:, 1] < 35); vale = np.isfinite(rp) & ~orelha
        # rasgos da pele na emenda do maxilar: o raio passa por eles e só acha o outro lado
        rm = espalha(rp, vale, e, g); lis = rm.copy()
        for _ in range(12): lis = media(lis, e, g)
        vale &= np.abs(rm - lis) < .006; rm = espalha(rp, vale, e, g); ro = np.full(len(V), np.nan); ro[util] = s.raio(s.fora, V[util]); h = ro - rm; bom = np.isfinite(h) & (d > 5) & (h > .001) & (h < .022); h = espalha(h, bom, e, g)
        esp = np.array([1, 1, 1]) * V; esp[:, 0] *= -1; kd = KDTree(len(V)); [kd.insert(v, i) for i, v in enumerate(V)]; kd.balance(); par = np.array([kd.find(v)[1] for v in esp]); h = .5 * (h + h[par]); rl = .5 * (rm + rm[par])
        for _ in range(26): h = media(h, e, g)
        for _ in range(10): rl = media(rl, e, g)
        h = np.clip(h, .0028, .016); cheio = rl + h
        for _ in range(8): cheio = media(cheio, e, g)
        s.V, s.F, s.d, s.rm, s.h, s.cheio = V, F, d, rm, h, cheio; frente = np.abs(ae[:, 0]) < 34; cr = tira_media(rm, e, g, 34); cr = tira_media(cr, e, g, 24); cr = .5 * (cr + cr[par]) + .0008; alto_ = suave(24, 40, ae[:, 1]) * suave(-2, np.interp(np.abs(ae[:, 0]), (50, 95), (16, 6)), np.maximum(dc, liso)); pe = rm * (1 - alto_) + cr * alto_; pe = pe + np.maximum(rm + .0006 - pe, 0) * suave(-3, 1, dc) * suave(11, 3, dc)        # a calota: o crânio de antes, em facetas, vira uma curva só
        larg = np.where(frente, 4.5, np.interp(np.abs(ae[:, 0]), (34, 60, 100, 180), (5.0, 7.5, 9, 13))); t = np.clip((d + .6) / (larg + .6), 0, 1); prof = np.sqrt(np.clip(1 - (1 - t) ** 2, 0, 1)); topo = suave(50, 58, np.abs(ae[:, 0])) * suave(34, 22, du); prof = prof * (1 - topo) + suave(-2, 30, du) * topo; baixa = suave(108, 124, np.abs(ae[:, 0])) * suave(24, 0, ae[:, 1]); tn = np.clip((liso + 1) / 30, 0, 1); prof = prof * (1 - baixa) + (.10 * suave(0, .12, tn) + .90 * tn * tn * (3 - 2 * tn)) * baixa; m = suave(0, 1, t) * (1 - baixa) + suave(0, 1, tn) * baixa        # a nuca afina até a pele em quase três centímetros
        base = pe * (1 - m) + (cheio - h) * m; _, beira, u, _, _, _ = s.mechas.le(V); s.gomo = .0010 * np.clip(beira / 3.4, 0, 1) * suave(0, .55, u) * suave(3, 9, d) * suave(36, 46, np.abs(ae[:, 0])) * suave(26, 14, ae[:, 1])
        fora = np.maximum(np.where(saia > 3, np.minimum(.0008, .0008 + (d + saia - 3.5) * .0006), (d + .6) * .0013), np.where(dc > -4, np.minimum(.0002, (dc - 1.5) * .0010), -9)); r = np.where(d > -.6, np.maximum(base + (h * prof), pe + np.minimum(fora, .0008)), pe + fora); r = np.maximum(r, np.where(d > 1.5, pe + .0009, 0)) + s.gomo
        # o cabelo enche a copa até perto do chapéu, sem furá-lo, e sem copiar as quinas dele: deitado, o chapéu sai do lugar e o topo aparece
        teto = np.full(len(V), 9.); alto = np.where(((d > -3) | (dc > -4)) & (ae[:, 1] > 12))[0]
        for i in alto:
            c = [q[3] for z in (0, .03, -.03, .06, -.06) if (q := s.aba.ray_cast(Vector(s.C), Vector(uni(V[i] + (0, 0, z))), .2))[0] is not None]
            if c: teto[i] = max(min(c) - .0014, rm[i] - .002)
        for _ in range(1): b = teto.copy(); np.minimum.at(b, e[:, 0], teto[e[:, 1]]); np.minimum.at(b, e[:, 1], teto[e[:, 0]]); teto = np.where(teto < 9, np.maximum(b, rm - .002), 9.)
        dif = np.where(teto < 9, np.minimum(np.clip(teto - r, 0, .012) * .30 * suave(8, 30, du) * suave(0, 4, d), teto - r), 0); dif = np.minimum(dif, .5 * (dif + dif[par])); d0 = dif.copy()
        for _ in range(14): dif = np.where(d > 0, media(dif, e, g), d0)
        r = np.minimum(r + dif, np.where(teto < 9, teto + .0008, 9)); r = np.where(d > 0, np.maximum(r, rm + .0016 * suave(0, 2.5, d) * (1 - topo)), r)
        lisa = (dc > 5) & (d < 2)
        for _ in range(16): r = np.where(lisa, media(r, e, g), r)
        s.r = r
        # recorta na linha, um pouco abaixo da pele
        corte = 0.; x = np.maximum(d + saia, dc); F = F[(x[F] > 0).any(1)]; Q = s.C + V * r[:, None]; Dn = V.copy(); nx = {}; Vx, Rx, dx = list(V), list(r), list(d); s.cx = list(dc)
        def corta(a, b):
            k = (min(a, b), max(a, b))
            if k not in nx: t = x[a] / (x[a] - x[b]); v = V[a] + (V[b] - V[a]) * t; nx[k] = len(Vx); Vx.append(v / np.linalg.norm(v)); Rx.append(r[a] + (r[b] - r[a]) * t); dx.append(d[a] + (d[b] - d[a]) * t); s.cx.append(dc[a] + (dc[b] - dc[a]) * t)
            return nx[k]
        S = []
        for f in F.tolist():
            p = [i for i in range(3) if x[f[i]] > 0]
            if len(p) == 3: S.append(f)
            elif len(p) == 1: i = p[0]; a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]; S.append((a, corta(a, b), corta(a, c)))
            else: i = next(j for j in range(3) if j not in p); a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]; q1, q2 = corta(b, a), corta(c, a); S += [(q1, b, c), (q1, c, q2)]
        Vx, Rx, dx, S = np.array(Vx), np.array(Rx), np.array(dx), np.array(S); us, inv = np.unique(S, return_inverse=True); s.D, s.S, s.sd = Vx[us], inv.reshape(-1, 3), dx[us]; s.X = s.C + s.D * Rx[us, None]
        a = np.cross(s.X[s.S[:, 1]] - s.X[s.S[:, 0]], s.X[s.S[:, 2]] - s.X[s.S[:, 0]]); k = np.linalg.norm(a, axis=1) > 2e-9; s.S = s.S[k]; a = a[k]; vira = (a * s.D[s.S].mean(1)).sum(1) < 0; s.S[vira] = s.S[vira][:, ::-1]
        # corta também no meio da cabeça: os pedaços do lado servem aos dois lados, e um triângulo que passa de um para o outro dobraria a pintura
        s.D[np.abs(s.D[:, 0]) < .006, 0] = 0; R = np.linalg.norm(s.X - s.C, axis=1); D, R, sd, nx = list(s.D), list(R), list(s.sd), {}; x = s.D[:, 0]; S = []
        def meio(a, b):
            k = (min(a, b), max(a, b))
            if k not in nx: t = x[a] / (x[a] - x[b]); v = D[a] + (D[b] - D[a]) * t; v[0] = 0; nx[k] = len(D); D.append(v / np.linalg.norm(v)); R.append(R[a] + (R[b] - R[a]) * t); sd.append(sd[a] + (sd[b] - sd[a]) * t)
            return nx[k]
        for f in s.S.tolist():
            g = np.sign(x[f])
            if g.min() * g.max() >= 0: S.append(f); continue
            if (g == 0).any(): i = int(np.where(g == 0)[0][0]); a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]; q = meio(b, c); S += [(a, b, q), (a, q, c)]
            else: i = next(j for j in range(3) if (g == g[j]).sum() == 1); a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]; p, q = meio(a, b), meio(a, c); S += [(a, p, q), (p, b, c), (p, c, q)]
        s.D, s.S, s.sd = np.array(D), np.array(S), np.array(sd); s.X = s.C + s.D * np.array(R)[:, None]; s.dc = s.onde(s.D)[1]; s.sl = s.dist(s.D); return s


def acha_pano(P, pc):
    """Os pontos do pano xadrez do ombro."""
    return next(q for q in (np.where(pc == k)[0] for k in np.unique(pc)) if 250 < len(q) < 5000 and .05 < P[q, 0].mean() < .25 and P[q, 2].min() < 1.05 and P[q, 2].max() > 1.40 and np.ptp(P[q, 0]) < .24)


def recuo(z):
    """Quanto a ponta de trás do pano sai do lugar na altura z: para o meio das costas e para longe da manga."""
    z = np.asarray(z, float); return np.stack([-.042 * suave(1.445, 1.19, z), .020 * suave(1.43, 1.20, z), 0 * z], -1)


def tronco(o, px):
    """A camisa, a faixa e o quadril vinham com triângulos de 4 cm: a barra da camisa caía sobre a faixa numa quina e, sentado, a virilha
    dobrava em lâminas, que o contorno riscava. Arestas menores e a forma alisada sem encolher."""
    import bmesh
    me = o.data; bm = bmesh.new(); bm.from_mesh(me); braco = {g.index for g in o.vertex_groups if 'Arm' in g.name or 'Hand' in g.name}; antes = len(bm.faces)
    P = np.array([v.co[:] for v in bm.verts]); F = np.array([[v.index for v in f.verts] for f in bm.faces]); pc = pedacos(len(P), F); corpo = max((k for k in np.unique(pc) if np.ptp(P[pc == k, 2]) > .6), key=lambda k: (pc == k).sum())
    ml = bm.verts.layers.int.new('meu')
    for v in bm.verts: v[ml] = int(pc[v.index] == corpo)
    # pontos quase juntos viravam tiras finas, que dobram e o contorno risca: juntam-se antes, sem emendar ilhas da pintura
    def camadas(): bm.verts.ensure_lookup_table(); bm.verts.index_update(); return bm.verts.layers.int['meu'], bm.verts.layers.deform.active, bm.loops.layers.uv.active
    def nossos():
        ml, dl, _ = camadas()
        return np.array([v[ml] == 1 and .60 < v.co.z < 1.40 and (v.co.z < 1.27 or v.co.y > .02 or abs(v.co.x - MEIO) > .055) and abs(v.co.x) < .20 and sum(w for k, w in v[dl].items() if k in braco) < .35 for v in bm.verts])
    def emenda(e): ul = bm.loops.layers.uv.active; return any((a[ul].uv - b[ul].uv).length > 1e-5 for v in e.verts for a in v.link_loops for b in v.link_loops if a.face in e.link_faces and b.face in e.link_faces)
    reg = nossos(); n0 = len(bm.verts); bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if reg[v.index] and not any(emenda(e) for e in v.link_edges)], dist=.0045); junta = n0 - len(bm.verts)
    # a beira da faixa é um degrau de verdade, com a camisa por cima: ali a forma não se alisa, ou aparece a pintura que ele escondia
    ml, _, ul = camadas(); H, W = px.shape[:2]; claro, escuro = set(), set()
    for f in bm.faces:
        if not f.verts[0][ml] or not .85 < f.verts[0].co.z < 1.2: continue
        u = sum((l[ul].uv for l in f.loops), Vector((0, 0))) / 3; (escuro if px[int(u.y % 1 * H), int(u.x % 1 * W), :3].mean() < .25 else claro).update(v.index for v in f.verts)
    pts = [e.verts[0].co.lerp(e.verts[1].co, t) for e in bm.edges if all(v.index in claro and v.index in escuro for v in e.verts) for t in np.linspace(0, 1, 9)]; beira = KDTree(len(pts)); [beira.insert(q, k) for k, q in enumerate(pts)]; beira.balance(); longe = lambda e: min(beira.find(v.co)[2] for v in e.verts) > .012
    for passo in (.030, .019, 0):
        reg = nossos()
        if passo:
            bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if reg[e.verts[0].index] and reg[e.verts[1].index] and e.calc_length() > passo], cuts=1); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3], quad_method='SHORT_EDGE'); reg = nossos()
        es = [e for e in bm.edges if len(e.link_faces) == 2 and reg[e.verts[0].index] and reg[e.verts[1].index] and not emenda(e) and e.calc_face_angle(3) < .6 and longe(e)]; bmesh.ops.beautify_fill(bm, faces=list({f for e in es for f in e.link_faces}), edges=es, method='ANGLE')
    ml, dl, ul = camadas(); P = np.array([v.co[:] for v in bm.verts]); E = np.array([[v.index for v in e.verts] for e in bm.edges]); n = len(P); reg = np.zeros(n)
    for v in bm.verts: reg[v.index] = 0 if not v[ml] else suave(.62, .72, v.co.z) * suave(1.40, 1.33, v.co.z) * (1. if v.co.y > .03 else max(suave(1.25, 1.20, v.co.z), suave(.045, .08, abs(v.co.x - MEIO)))) * suave(.40, .10, sum(w for k, w in v[dl].items() if k in braco)) * suave(.003, .024, beira.find(v.co)[2])
    g = np.maximum(np.bincount(E[:, 0], minlength=n) + np.bincount(E[:, 1], minlength=n), 1)[:, None]; Q = P.copy(); viz = lambda X: np.stack([np.bincount(E[:, 0], X[E[:, 1], k], n) + np.bincount(E[:, 1], X[E[:, 0], k], n) for k in range(3)], 1) / g
    for _ in range(30):
        for f in (.52, -.54): Q += (viz(Q) - Q) * f * reg[:, None]
    for v, q in zip(bm.verts, Q): v.co = q
    bm.verts.layers.int.remove(ml)
    print('[justino] tronco', antes, 'pontos juntados', junta, '->', len(bm.faces), 'triângulos; alisado até mm', round(float(np.linalg.norm(Q - P, axis=1).max() * 1000), 1)); bm.to_mesh(me); bm.free(); me.update()


def malha(o, ro, px):
    tronco(o, px); fia(o); me = o.data; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); k = acha_pano(P, pedacos(len(P), F)); tras = k[P[k, 1] >= P[k][P[k, 2] > P[k, 2].max() - .03, 1].mean()]
    P[tras] += recuo(P[tras, 2]); me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.update(); assenta_pano(me, {g.index for g in o.vertex_groups if 'Arm' in g.name or 'Hand' in g.name})
    for p in me.polygons: p.use_smooth = True


def avesso(P, F, pc, px, uv):
    """O avesso do pano do ombro era um borrão cinza: cada ponto dele toma a cor do direito que está do outro lado do pano, um pouco mais escura."""
    k = acha_pano(P, pc); m = np.zeros(len(P), bool); m[k] = True; f = np.where(m[F[:, 0]])[0]; T = P[F[f]]; n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); n /= np.linalg.norm(n, axis=1)[:, None] + 1e-12; c = T.mean(1)
    ym = P[k][P[k, 2] > P[k, 2].max() - .03, 1].mean()
    def fora(q): q = q - np.stack([q[:, 0], np.full(len(q), ym), np.minimum(q[:, 2], 1.37)], 1); return q / np.linalg.norm(q, axis=1)[:, None]
    dentro_ = ((n * fora(c)).sum(1) < .12) | (n[:, 2] < -.35) & (c[:, 2] < P[k, 2].min() + .10); dir_ = f[~dentro_]; arv = BVHTree.FromPolygons(P.tolist(), F[dir_].tolist()); H, W = px.shape[:2]; orig = px.copy(); L = []; D = []
    for i in dir_:
        r = texeis(uv[i], .01)
        if r is not None: D.append(np.stack([r[0], r[1]], 1))
    for i in f[dentro_]:
        r = texeis(uv[i], 5.)
        if r is not None: L.append(np.column_stack([r[0], r[1], r[2] @ P[F[i]], r[3]]))
    L = np.concatenate(L); L = L[np.argsort(L[:, 5], kind='stable')]; _, q = np.unique(L[:, 0] * 100000 + L[:, 1], return_index=True); L = L[q]; D = np.concatenate(D); fixo = np.zeros((H, W), bool); fixo[np.clip(D[:, 0], 0, H - 1), np.clip(D[:, 1], 0, W - 1)] = True
    y, x = L[:, 0].astype(int), L[:, 1].astype(int); vale = (y >= 0) & (y < H) & (x >= 0) & (x < W); vale[vale] &= ~fixo[y[vale], x[vale]]; L, y, x = L[vale], y[vale], x[vale]; U = np.zeros((len(L), 2))
    for j, (p, d) in enumerate(zip(L[:, 2:5], fora(L[:, 2:5]))):        # atravessa o pano em linha reta; só na beira vale o ponto mais perto
        a, _, i, _ = arv.ray_cast(Vector(p - d * .003), Vector(d), .07)
        while a is not None and (h := arv.ray_cast(a + Vector(d) * .0004, Vector(d), .03))[0] is not None: a, i = h[0], h[2]        # a dobra do direito passa por cima dela mesma: vale a de fora
        if a is None: a, _, i, _ = arv.find_nearest(Vector(p))
        i = dir_[i]; t = P[F[i]]; w = np.clip(np.linalg.lstsq(np.vstack([t.T, np.ones(3) * .3]), np.append(a, .3), rcond=None)[0], 0, 1); U[j] = (w / w.sum()) @ uv[i]
    a = np.clip(U - .5, 0, (W - 1.001, H - 1.001)); i = a.astype(int); t = a - i; ac = lambda dx, dy: orig[i[:, 1] + dy, i[:, 0] + dx, :3]; cor = (ac(0, 0) * (1 - t[:, :1]) + ac(1, 0) * t[:, :1]) * (1 - t[:, 1:]) + (ac(0, 1) * (1 - t[:, :1]) + ac(1, 1) * t[:, :1]) * t[:, 1:]
    px[y, x, :3] = cor * (.80, .785, .79); print('[justino] avesso do pano:', int(dentro_.sum()), 'de', len(f), 'triângulos,', len(L), 'texels')


def tira_riscos(P, F, px, uv, quais):
    """Os traços pretos, finos e curtos, pintados na camisa e na calça (pregas, costura da braguilha, fundilho) somem na cor do pano em volta:
    o traço fica só no contorno. As dobras largas e a abertura da gola ficam."""
    c = P[F].mean(1); x, z = np.abs(c[:, 0] - MEIO), c[:, 2]; H, W = px.shape[:2]; M = np.zeros((H, W), bool)
    for f in np.where(quais & (z > .30) & (z < 1.44) & (x < np.where(z > 1.0, .165, .20)) & ~((x < .062) & (z > 1.245) & (c[:, 1] < 0)))[0]:
        r = texeis(uv[f], 2.)
        if r is not None: M[np.clip(r[0], 0, H - 1), np.clip(r[1], 0, W - 1)] = True
    cor = px[..., :3]; tudo = M.copy(); M &= (cor[..., 0] >= cor[..., 2]) & (cor[..., 0] - cor[..., 2] < .32); ys, xs = np.where(M); a, b, d, e = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1; m = tudo[a:b, d:e]; C = cor[a:b, d:e]; l = C.mean(2)
    def filtro(v, r, fn, vazio):        # máximo ou mínimo numa janela redonda, só com texels do pano
        v = np.where(m, v, vazio); s = np.full_like(v, vazio); h, w = v.shape
        for dy in range(-r, r + 1):
            q = int((r * r - dy * dy) ** .5); t = v.copy(); k = 1
            for dx in range(1, q + 1): t[:, dx:] = fn(t[:, dx:], v[:, :-dx]); t[:, :-dx] = fn(t[:, :-dx], v[:, dx:])
            y0, y1 = max(0, dy), min(h, h + dy); s[y0:y1] = fn(s[y0:y1], t[y0 - dy:y1 - dy])
        return s
    escuro = filtro(l, 6, np.maximum, -1.) < .42; perto = filtro(np.where(escuro, 0., 1.), 13, np.minimum, 9.) < .5; m = M[a:b, d:e]        # a faixa e a pele, com uma margem
    al = filtro(filtro(l, 7, np.maximum, -1.), 7, np.minimum, 9.); m &= ~perto & (al > .55); falta = np.where(m & (al < 5), al - l, 0); w = suave(.018, .05, falta) * m; g = np.ones(5) / 5
    for eixo in (0, 1): w = np.maximum(w * .999, np.apply_along_axis(lambda v: np.convolve(v, g, 'same'), eixo, w))
    w *= m; claro = np.median(C[m & (l > .75)], 0); tom = claro / claro.mean(); novo = np.clip(al, 0, 1)[..., None] * tom; C += (novo - C) * (w * .92)[..., None]; print('[justino] riscos tirados em', int((w > .3).sum()), 'texels')


def relevo_nariz(me):
    """O nariz visto de lado e a três quartos: dorso um pouco mais alto, ponta cheia, asas redondas e o sulco atrás delas. Poucos décimos de
    milímetro a dois milímetros, iguais dos dois lados; a pele debaixo do bigode não muda."""
    P = np.array([v.co[:] for v in me.vertices]); u, v = np.abs(P[:, 0] - MEIO) * 1000, (P[:, 2] - OZ) * 1000; k = (u < 32) & (v > -56) & (v < 14); fr = P[k & (u < 4) & (np.abs(v + 36) < 5), 1].min(); k &= P[:, 1] < fr + .034
    g = lambda c, r: np.exp(-(((u - c[0]) / r[0]) ** 2 + ((v - c[1]) / r[1]) ** 2)); alto = suave(-51, -46.5, v)
    d = 1.2 * np.exp(-(u / 6) ** 2) * suave(12, -6, v) * suave(-46, -36, v) + .8 * g((0, -39), (9, 6.5)) + 1.2 * g((13.6, -42), (4.4, 5)) - 1.0 * g((19.8, -41), (2.6, 7)) - .8 * g((9.6, -36), (2.2, 4)) - .9 * g((12.5, -14), (4.5, 14))
    d = np.where(k, d * alto, 0); P[:, 1] -= d / 1000
    # a beira da bochecha, junto da barba, vinha em quinas: de três quartos o contorno do rosto ganhava um dente
    F = np.array([p.vertices[:] for p in me.polygons]); pc = pedacos(len(P), F); m = (pc == pc[F[np.argmin(np.abs(P[F].mean(1) - (MEIO, fr, OZ - .036)).sum(1))][0]]) * suave(46, 54, u) * suave(-70, -58, v) * suave(-8, -20, v) * suave(-.012, -.026, P[:, 1]); e, g_ = vizinhos(len(P), F); P0 = P.copy()
    for _ in range(14): P += (np.stack([media(P[:, j], e, g_) for j in range(3)], 1) - P) * (.5 * m)[:, None]
    ju = np.where(m > .01)[0]; GUARDA['desvio'] = (P0[ju] - (MEIO, 0, OZ))[:, [0, 2]] * 1000, (P - P0)[ju][:, [0, 2]] * 1000        # pinta_pelo acha por aí o lugar novo de cada ponto da pintura de frente
    me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.update(); print('[justino] nariz: pontos', int((np.abs(d) > .05).sum()), 'para a frente até mm', round(float(d.max()), 1), 'para trás', round(float(-d.min()), 1))


def feicoes(px, cor):
    """A face em planos, por cima da pele lisa de mor_face_pinta: nariz (dorso, lados, ponta, asas, sombra embaixo), maçãs, olheiras, testa e
    as marcas do tempo; e a boca pequena, debaixo do bigode. cor é a da barba. Medidas em mm do meio dos olhos."""
    W = px.shape[1]; M = MF.Mapa(1 / RES, FP.U0, FP.U0 + LADO / RES, FP.V0, FP.V0 + LADO / RES); C = px[:, W - LADO:, :3].astype(float); T = FP.Tela(C.copy(), M); u, v = np.abs(M.u), M.v
    S = (.76, .64, .62); L = (1.26, 1.22, 1.18); R = (.46, .34, .32)
    # testa: dois altos claros, o meio, as têmporas fundas e a sombra debaixo da aba
    T.mancha((17, 41), (15, 11), L, .34); T.mancha((60, 26), (9, 24), S, .60); T.mancha((36, 29), (13, 3.2), L, .34); T.mancha((0, 20), (5, 9), S, .30, dois=False)
    for v0, larg, f in ((33, 27, .55), (41, 33, .50), (49, 30, .40)):
        T.risco(((-larg, v0 - 2.6), (-larg * .55, v0 + .8), (0, v0 - .6), (larg * .55, v0 + .8), (larg, v0 - 2.6)), (.1, 1.5, 1.2, 1.5, .1), (.66, .54, .52), f, .7, dois=False)
        T.risco(((-larg * .85, v0 - 4.4), (-larg * .5, v0 - 1.6), (0, v0 - 2.9), (larg * .5, v0 - 1.6), (larg * .85, v0 - 4.4)), (.1, 2.0, 1.6, 2.0, .1), L, f * .55, 1.0, dois=False)
    T.risco(((4.6, 24), (5.4, 18.5), (4.4, 13)), (.1, .9, .1), R, .50, .5)
    # olhos: a cova junto do nariz, a olheira com a sua dobra, os pés de galinha
    T.mancha((18.5, 8.5), (6.0, 7.5), S, .62); T.mancha((33, -11.0), (12, 2.8), L, .42)
    T.risco(((19, -8.5), (25, -14.2), (34, -16.8), (44, -14.6), (50, -8.5)), (.2, 2.0, 2.6, 1.8, .2), S, .70, 1.5); T.risco(((20.5, -8.0), (26, -13.0), (34, -15.3), (43, -13.4)), (.1, .55, .7, .1), R, .55, .45)
    for a, b in ((3.6, 7.0), (.2, 1.4), (-3.4, -4.6)): T.risco(((50.6, a), (55, a + b * .35), (60, a + b)), (.2, .9, .1), R, .50, .45)
    # maçãs do rosto claras, a cova da bochecha por baixo, a dobra do nariz ao bigode
    T.mancha((43, -24), (13, 6.5), L, .62); T.mancha((49, -44), (13, 10), S, .72); T.mancha((26, -27), (5.5, 9), L, .20)
    T.risco(((20.8, -36.5), (25.4, -44), (29.6, -53), (31.2, -61)), (.6, 3.6, 4.4, 2.6), S, .58, 2.0); T.risco(((21.2, -37.5), (25.4, -44.8), (29.2, -53.5), (30.6, -61)), (.1, .8, .7, .2), R, .50, .6); T.risco(((25.0, -38), (30.0, -46), (34, -54)), (.4, 3.0, .6), L, .34, 1.6)
    # nariz: os lados em sombra, um plano só da sobrancelha à asa, e o dorso e a ponta claros entre eles
    dentro_ = np.interp(v, (-46, -40, -34, -24, -10, 4, 14), (10.5, 9.6, 7.6, 5.6, 5.0, 5.6, 8.0)); fora_ = np.interp(v, (-46, -36, -30, -20, -6, 6, 16), (11, 11.5, 17.0, 15.2, 12.0, 12.5, 13))
    p = suave(-1.0, 1.0, u - dentro_) * suave(3.2, -2.4, u - fora_) * suave(-41, -34, v) * suave(17, 4, v); T.tinge((slice(None), slice(None)), .74 * p, S)
    d = suave(1.6, -1.2, u - np.interp(v, (-34, -24, -8, 6), (4.6, 3.6, 3.0, 3.8))) * suave(-36, -29, v) * suave(8, -4, v); T.tinge((slice(None), slice(None)), .62 * d, L)
    T.mancha((0, -37.2), (7.6, 5.2), L, .80, dois=False); T.mancha((0, -35.4), (3.6, 2.2), (1.16, 1.18, 1.20), .55, dois=False)
    # a asa: um gomo claro, a linha macia que o contorna, a sombra que deita na bochecha
    T.mancha((13.6, -40.4), (3.6, 3.8), L, .55); T.risco(((9.0, -43.6), (8.9, -39.0), (11.0, -35.4), (14.6, -34.4)), (.2, .8, .8, .1), R, .26, 1.0); T.risco(((14.6, -34.6), (18.4, -36.4), (20.0, -40.8), (18.8, -45.0), (15.8, -46.9)), (.2, .9, 1.2, 1.1, .3), R, .60, .75); T.mancha((21.6, -42), (3.2, 5.5), S, .55)
    # embaixo: a ponta vira para a sombra, as narinas, e a sombra do nariz no bigode
    T.risco(((0, -43.8), (5.0, -44.4), (9.4, -45.6)), (2.6, 2.4, 1.0), S, .72, 1.1); T.risco(((3.6, -47.0), (7.6, -45.8), (12.4, -46.6)), (.4, 2.1, .4), (.30, .20, .20), .86, .5); T.mancha((0, -50.2), (15, 3.2), (.56, .44, .44), .80, dois=False)
    # nada disso cobre pelo nem olho
    pelo = np.maximum(suave(-1.6, -.2, MF.barba_forma(M.u, M.v)), suave(.13, .08, C[..., 0] - C[..., 2]) * (v > 8) * (v < 28)); olho = suave(1.06, .94, np.hypot((u - 33.64) / 17.6, (v + .2) / 10.5)); k = np.maximum(pelo, olho)[..., None]; T.C = T.C * (1 - k) + C * k
    # a boca: bigode por cima do lábio de cima, barba por baixo do de baixo, e entre eles a linha e um lábio pequeno, cor de pele
    s = T.janela(-44, 44, -102, -56); a, f = u[s], v[s] - (-77.72 + np.interp(u[s], (0, 10, 18.4), (0, .14, .45)))
    fb = np.where(M.u[s] >= 0, FP.fios(M, s, 23, -52, 3.0, .24), FP.fios(M, s, 23, 232, 3.0, .24)); fc = FP.fios(M, s, 21, 90, 3.0, .24); vao = (np.hypot(a / 21.6, (v[s] + 80.6) / 9.0) - 1) * 10; zona = suave(8.5, 4.5, vao)
    alto = np.interp(a, (0, 3, 8, 13, 17, 20), (1.6, 1.9, 1.5, 1.0, .8, .4)); baixo = 4.6 * np.clip(1 - (a / 15.6) ** 2.2, 0, 1) ** .8; pele = np.median(C[(u < 40) & (u > 25) & (v < -22) & (v > -34)], 0)
    labio = np.where(f > 0, 1., 0)[..., None] * pele * (1.05, .82, .80) + np.where(f > 0, 0, 1.)[..., None] * pele * (1.45, 1.28, 1.32) * (1 - .20 * suave(1.6, 0, -f) + .10 * np.exp(-((f + 2.4) / .9) ** 2) * suave(11, 3, a))[..., None]
    livre = lambda q: np.maximum(suave(.35, .75, q), suave(18.8, 20.4, a) * (q > 0))        # na boca, fio nenhum passa da linha; dos cantos para fora ela some
    cima = suave(-.45, .45, f - alto + .55 * fb) * livre(f); emb = suave(-.40, .40, -f - baixo + .45 * fc) * livre(-f); pl = np.maximum(np.maximum(cima, emb), suave(18.8, 20.6, a)); fio_ = np.where(f > 0, fb, fc); som = np.where(f > 0, .16 * suave(4.5, 0, f - alto) * suave(26, 15, a), .30 * suave(3.6, 0, -f - baixo) * suave(17, 9, a) + .02); tom = cor * (1 + .036 * fio_ - som)[..., None]
    q = labio + (tom - labio) * pl[..., None]; li = suave(.25, -.25, np.abs(f) - np.interp(a, (0, 10, 15, 18.4, 20.5), (.42, .45, .80, .80, .05))) * suave(20.4, 18.4, a); q = q + ((.17, .085, .075) - q) * (.92 * li)[..., None]; T.C[s] += (q - T.C[s]) * zona[..., None]
    px[:, W - LADO:, :3] = np.clip(T.C, 0, 1); return px


# ------------------------------------------------------------------------------------------------ mangas
MANGA = dict(alto=-.084, pele=.030, seg=44, x=2690, y=1826, lg=640, al=212)        # onde a manga nova nasce no braço e onde a pele entra nela (m, da junta do cotovelo), e o lugar dela na pintura
# pregas: (grau, m) pelo comprimento do braço; 0 é a ponta do cotovelo, 90 o lado do corpo, 180 a dobra. Fundura em mm e largura em mm
PREGAS = (((187, -.017), (222, -.024), (258, -.034), (296, -.043)), 3.0, 4.6), (((184, -.028), (216, -.042), (250, -.057), (286, -.070)), 2.8, 5.0), (((190, -.010), (225, -.006), (262, .001), (300, .007)), 2.6, 4.2), \
    (((173, -.021), (138, -.031), (102, -.040), (64, -.046)), 3.0, 4.6), (((176, -.034), (142, -.050), (110, -.064), (82, -.074)), 2.6, 5.0), (((170, -.012), (135, -.005), (98, .002), (62, .006)), 2.6, 4.2), (((380, -.040), (352, -.050), (325, -.066)), 2.0, 5.0)
# o punho arregaçado, de fora para dentro: comprimento, quanto passa do raio da pele (mm)
PUNHO = ((.0225, 8.6), (.0205, 10.8), (.0215, 12.4), (.0260, 13.4), (.0320, 13.6), (.0380, 13.0), (.0430, 11.6), (.0462, 9.7), (.0486, 10.8), (.0530, 12.4), (.0590, 12.9), (.0650, 12.2), (.0692, 10.4), (.0712, 7.8), (.0700, 5.2), (.0660, 3.9), (.0560, 3.2), (.0440, 2.8))


class Braco:
    """O braço de um lado em duas coordenadas: s, metros abaixo da junta do cotovelo pelo osso, e o grau em volta dele (0 atrás, 90 para o corpo, 180 na dobra)."""
    H = .03
    def __init__(b, ro, ing):
        b.ing = ing; b.sg = 1 if ing == 'Left' else -1; b.a, b.b, b.c = (np.array(ro.data.bones[ing + k].head_local) for k in ('Arm', 'ForeArm', 'Hand')); b.d1, b.d2 = uni(b.b - b.a), uni(b.c - b.b); b.bis = uni(b.d1 + b.d2)

    def eixo(b, s):
        s = np.asarray(s, float); t = np.clip((s + b.H) / (2 * b.H), 0, 1)[..., None]; m = (1 - t) ** 2 * (b.b - b.H * b.d1) + 2 * t * (1 - t) * b.b + t * t * (b.b + b.H * b.d2); m = m + np.minimum(s + b.H, 0)[..., None] * b.d1 + np.maximum(s - b.H, 0)[..., None] * b.d2
        T = (1 - t) * b.d1 + t * b.d2; T = T / np.linalg.norm(T, axis=-1, keepdims=True); E = np.array((0, 1., 0)) - T * T[..., 1:2]; E = E / np.linalg.norm(E, axis=-1, keepdims=True); return m, T, E, -b.sg * np.cross(T, E)

    def ponto(b, s, g, r): m, _, E, G = b.eixo(s); a = np.radians(np.asarray(g, float))[..., None]; return m + (E * np.cos(a) + G * np.sin(a)) * np.asarray(r)[..., None]

    def acha(b, P):
        """s, grau e raio de pontos quaisquer."""
        s = np.where((P - b.b) @ b.bis < 0, (P - b.b) @ b.d1, (P - b.b) @ b.d2)
        for _ in range(4): m, T, E, G = b.eixo(s); s = s + ((P - m) * T).sum(1)
        m, T, E, G = b.eixo(s); d = P - m; return s, np.degrees(np.arctan2((d * G).sum(1), (d * E).sum(1))) % 360, np.linalg.norm(d, axis=1)

    def vira(b, s, g):
        """Quanto do antebraço há em cada ponto (0 a 1). A ponta do cotovelo é do osso de baixo, como de verdade: dobrado, ela faz quina em vez de bola."""
        tras = .5 + .5 * np.cos(np.radians(g)); return suave(-1, 1, (s + .017 * tras ** 1.5) / (.030 - .013 * tras))


def ondas(g, y, n):
    """Curva fechada lisa: só as primeiras n ondas."""
    a = np.radians(g); B = np.stack([np.ones_like(a)] + [f(k * a) for k in range(1, n + 1) for f in (np.cos, np.sin)], 1); c = np.linalg.lstsq(B, y, rcond=None)[0]
    return lambda h: np.stack([np.ones_like(h)] + [f(k * np.radians(h)) for k in range(1, n + 1) for f in (np.cos, np.sin)], -1) @ c


def pregas(s, g, raio=.055):
    """Distância (mm) à prega mais funda em cada ponto: relevo em mm e, para a pintura, o fundo e o lado de baixo de cada uma."""
    s, g = np.asarray(s, float), np.asarray(g, float); rel, fundo, lado = np.zeros(s.shape), np.zeros(s.shape), np.zeros(s.shape)
    for pts, fu, la in PREGAS:
        q = curva(pts, 40); d = np.full(s.shape, 1e9); si = np.zeros(s.shape); uu = np.zeros(s.shape)
        for i, (a, z) in enumerate(q):
            dx, dy = ((g - a + 180) % 360 - 180) * np.pi / 180 * raio * 1000, (s - z) * 1000; e = dx * dx + dy * dy; k = e < d; d = np.where(k, e, d); si = np.where(k, dy, si); uu = np.where(k, i / (len(q) - 1), uu)
        d = np.sqrt(d); f = np.clip(np.sin(np.pi * np.clip(uu, .02, .98)), 0, 1) ** .6; rel += f * fu * (-np.exp(-(d / la) ** 2) + .55 * np.exp(-((d - 2.1 * la) / la) ** 2)); fundo = np.maximum(fundo, f * np.exp(-(d / 1.5) ** 2)); lado = np.maximum(lado, f * np.exp(-(np.where(si > 0, d / (1.7 * la), d / (.55 * la))) ** 2))
    return rel, fundo, lado


def mangas(o, px):
    """A manga dobrada acabava em cima da junta: com o cotovelo dobrado o rolo inteiro virava uma bola fechada, com o antebraço saindo de trás. A
    ponta da manga é refeita nos dois braços: o pano cobre o cotovelo, com a quina do osso e as pregas da dobra, e o punho arregaçado abraça o
    antebraço logo abaixo. O contorno, a luz e a pintura saem da mesma conta (pregas, PUNHO)."""
    import bmesh, bpy
    me = o.data; ro = bpy.data.objects['mor']; H, W = px.shape[:2]; M = MANGA; seg = M['seg']; bm = bmesh.new(); bm.from_mesh(me); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.active; GUARDA['mangas'] = []; Ls = np.zeros(0); gr = np.arange(seg) * 360. / seg
    for ing in ('Left', 'Right'):
        b = Braco(ro, ing); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); P = np.array([v.co[:] for v in bm.verts]); F = np.array([[v.index for v in f.verts] for f in bm.faces]); pc = pedacos(len(P), F); corpo = max((k for k in np.unique(pc) if np.ptp(P[pc == k, 2]) > .6), key=lambda k: (pc == k).sum())
        C = P[F].mean(1); s, g, r = b.acha(C); perto = (pc[F[:, 0]] == corpo) & (r < .115) & (s > M['alto'] - .05) & (s < .12); nf = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); nf /= np.linalg.norm(nf, axis=1)[:, None] + 1e-12; perto &= (s > -.02) | ((nf * (C - b.eixo(s)[0])).sum(1) > -.2 * r); viz = perto & (np.abs(s) < .02)        # do cotovelo para os dois lados, sem passar ao tronco
        nosso = set(np.where(viz)[0].tolist()); fila = list(nosso)
        while fila:
            f = bm.faces[fila.pop()]
            for e in f.edges:
                for h in e.link_faces:
                    if perto[h.index] and h.index not in nosso: nosso.add(h.index); fila.append(h.index)
        nosso = np.array(sorted(nosso)); velha = BVHTree.FromPolygons(P.tolist(), F[nosso].tolist()); peso = [dict(v[dl].items()) for v in bm.verts]
        def corta(plano, n, faces):
            ge = list({x for f in faces for x in (f, *f.edges, *f.verts)}); q = bmesh.ops.bisect_plane(bm, geom=ge, plane_co=tuple(plano), plane_no=tuple(n), dist=1e-5); return [f for f in q['geom'] if isinstance(f, bmesh.types.BMFace)]
        fs = [bm.faces[i] for i in nosso]; m0, t0, _, _ = b.eixo(M['alto']); m1, t1, _, _ = b.eixo(M['pele']); fs = corta(m0, t0, fs); fs = corta(m1, t1, fs); fs = list({f for f in fs}); c = np.array([f.calc_center_median()[:] for f in fs]); some = [f for f, q in zip(fs, c) if (q - m0) @ t0 > 0 and (q - m1) @ t1 < 0]
        bmesh.ops.delete(bm, geom=some, context='FACES'); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); laco = {}
        for nome, m, t in (('alto', m0, t0), ('pele', m1, t1)):
            es = [e for e in bm.edges if e.is_boundary and all(abs((np.array(v.co) - m) @ t) < 2e-4 and np.linalg.norm(np.array(v.co) - m) < .11 for v in e.verts)]; viz_ = {}
            for e in es: x, y = e.verts; viz_.setdefault(x, []).append(y); viz_.setdefault(y, []).append(x)
            v = [es[0].verts[0]]        # na ordem do laço, não do grau: num canto apertado os dois diferem
            while True:
                q = [x for x in viz_[v[-1]] if x not in v[-2:]]
                if not q or q[0] is v[0]: break
                v.append(q[0])
            a = b.acha(np.array([q.co[:] for q in v]))[1]; a = np.degrees(np.unwrap(np.radians(a)))
            if a[-1] < a[0]: v, a = v[::-1], a[::-1]
            assert len(v) == len(es), (ing, nome, len(v), len(es)); laco[nome] = (v, np.maximum.accumulate(a))
        # raios de antes, lisos: os do pano acima do cotovelo e os da pele abaixo
        def raio(z, n):
            y = []
            for a in gr: p, q = b.ponto(z, a, 0.), b.ponto(z, a, .1); h = velha.ray_cast(Vector(p), Vector(uni(q - p)), .11); y.append(h[3] if h[0] is not None else np.nan)
            y = np.array(y); k = np.isfinite(y); return ondas(gr[k], y[k], n)(gr)
        zp = np.array((.030, .045, .060, .075, .090)); pele = np.stack([raio(z, 3) for z in zp]); pele = lambda z, T_=pele: np.stack([np.interp(z, zp, T_[:, i]) for i in range(seg)], -1); zc = np.linspace(M['alto'], -.045, 6); pano = np.stack([raio(z, 5) for z in zc]); topo = raio(M['alto'], 9)
        corpo_ = np.concatenate([np.linspace(M['alto'], -.045, 7)[1:], np.arange(-.039, .0195, .0058), [.0205]]); An, Ss = [], []
        base = pele(.040) + .0085 - .0045 * np.exp(-(((gr + 180) % 360 - 180) / 50) ** 2)        # raio do pano no cotovelo: folgado, e rente ao osso atrás
        for z in corpo_:
            w = suave(-.080, -.028, z); v_ = np.stack([np.interp(z, zc, pano[:, i]) for i in range(seg)]); v_ = topo * suave(M['alto'] + .03, M['alto'], z) + v_ * (1 - suave(M['alto'] + .03, M['alto'], z)); q = v_ * (1 - w) + base * w; tr = np.radians(gr)
            q = q + .0042 * np.exp(-((z + .004) / .017) ** 2) * (.45 + .55 * np.cos(tr) ** 2) - .0034 * suave(.010, .0205, z); q = q + .0125 * np.exp(-((z + .016) / (.034 if z < -.016 else .0110)) ** 2) * np.exp(-(((gr + 180) % 360 - 180) / 23) ** 2); q = q + pregas(np.full(seg, z), gr)[0] / 1000 * suave(M['alto'], M['alto'] + .022, z) * suave(.0205, .012, z); An.append(b.ponto(np.full(seg, z), gr, q)); Ss.append(np.full(seg, z))
        no = len(An)
        for j, (z, d) in enumerate(PUNHO):
            torto = .0016 * np.sin(np.radians(gr * 2 + 40)) + .0010 * np.sin(np.radians(gr * 3 + 200)) if z < .069 or j < 13 else 0. * gr; zz = z + torto * (.35 if j < 7 else 1.); q = pele(np.minimum(z, .066) * .5 + .024) + d / 1000 + (.0007 * np.sin(np.radians(gr * 5 + 60 * (j > 7))) if j < 13 else 0); An.append(b.ponto(zz, gr, q)); Ss.append(zz)
        A = np.stack(An); passo = np.linalg.norm(np.diff(A, axis=0), axis=2).mean(1); topo_ = np.linalg.norm(A[0] - b.ponto(np.full(seg, M['alto']), gr, topo), axis=1).mean(); Y = np.concatenate([[0], topo_ + np.concatenate([[0], np.cumsum(passo)])]); fim = Y[no + 14]; yy = lambda j: M['y'] + M['al'] * (1 - min(Y[j] / fim, 1))
        V = [[bm.verts.new(tuple(p)) for p in anel] for anel in A]; novos = []
        for anel, z in zip(V, Ss):
            for v, zz, a in zip(anel, z, gr):
                q, _, i, _ = velha.find_nearest(v.co); t = F[nosso[i]]; w = np.clip(np.linalg.lstsq(np.vstack([P[t].T, np.ones(3) * .3]), np.append(q, .3), rcond=None)[0], 0, 1); w /= w.sum()
                for k_, x in zip(t, w):
                    for gg, y in peso[k_].items(): v[dl][gg] = v[dl].get(gg, 0) + x * y
        ux = lambda a: (M['x'] + M['lg'] * a / 360) / W; feitos = []
        def face(vs, uvs):
            f = bm.faces.new(vs); f.smooth = True; feitos.append(f); m = sum(u[0] for u in uvs) / 3; vai = 1 if m < ux(0) else -1 if m > ux(360) else 0; uvs = [(u[0] + vai * (ux(360) - ux(0)), u[1]) for u in uvs]
            for l, u in zip(f.loops, uvs): l[ul].uv = u
        for j in range(len(V) - 1):
            for i in range(seg):
                k = (i + 1) % seg; a0, a1 = gr[i], gr[i] + 360 / seg; y0, y1 = yy(j + 1) / H, yy(j + 2) / H; q = [V[j][i], V[j][k], V[j + 1][k], V[j + 1][i]]; u = [(ux(a0), y0), (ux(a1), y0), (ux(a1), y1), (ux(a0), y1)]
                for t in ((0, 1, 2), (0, 2, 3)) if (i + j) % 2 else ((0, 1, 3), (1, 2, 3)): face([q[x] for x in t], [u[x] for x in t])
        def costura(la, anel, y0, y1):
            """Fecha a faixa entre um laço qualquer da malha antiga e um anel."""
            v, ag = la; n, i, j = len(v), 0, 0; ini = int(np.argmin(np.abs((gr - ag[0] + 180) % 360 - 180))); ga = lambda i: ag[i % n] + 360 * (i // n); g0 = ag[0] + (gr[ini] - ag[0] + 180) % 360 - 180; gb = lambda j: g0 + j * 360. / seg
            while i < n or j < seg:
                if j >= seg or i < n and ga(i + 1) <= gb(j + 1): face([v[i % n], v[(i + 1) % n], anel[(ini + j) % seg]], [(ux(ga(i)), y0), (ux(ga(i + 1)), y0), (ux(gb(j)), y1)]); i += 1
                else: face([v[i % n], anel[(ini + j + 1) % seg], anel[(ini + j) % seg]], [(ux(ga(i)), y0), (ux(gb(j + 1)), y1), (ux(gb(j)), y1)]); j += 1
        costura(laco['alto'], V[0], yy(0) / H, yy(1) / H); costura(laco['pele'], V[-1], yy(len(Y) - 1) / H, yy(len(Y) - 1) / H)
        bm.normal_update(); fora_ = feitos[seg * 8]; viva = np.array(fora_.normal) @ (np.array(fora_.calc_center_median()) - b.eixo(-.05)[0]) > 0
        # cada costura pode sair num sentido: acerta pelas vizinhas
        bmesh.ops.recalc_face_normals(bm, faces=feitos)
        fora_ = feitos[seg * 8]; fora_.normal_update()
        if np.array(fora_.normal) @ (np.array(fora_.calc_center_median()) - b.eixo(-.05)[0]) < 0: bmesh.ops.reverse_faces(bm, faces=feitos)
        GUARDA['mangas'].append((b, A.reshape(-1, 3), np.concatenate(Ss), np.tile(gr, len(A)), len(PUNHO) * seg)); print('[justino] manga', ing, 'laços', len(laco['alto'][0]), len(laco['pele'][0]), 'pontos', len(V) * seg, 'raio no cotovelo mm', (base * 1000).round().astype(int)[::5])
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(me); bm.free(); me.update()
    emenda_mangas(me, px); pinta_mangas(me, px, Y, no, np.concatenate([[M['alto']], corpo_, [z for z, _ in PUNHO]]), yy)


def pinta_mangas(me, px, Y, no, Z, yy):
    """O pano da manga nova: creme liso, a sombra macia de um lado de cada prega e um fio escuro no fundo dela; no punho, a dobra entre as duas voltas."""
    M = MANGA; H, W = px.shape[:2]; mx, mg = 28, 6; yp = np.array([yy(j) for j in range(len(Y))]); f_ = np.arange(len(Y)) * 1.; y, x = np.mgrid[M['y'] - mg:M['y'] + M['al'] + mg, M['x'] - mx:M['x'] + M['lg'] + mx]; g = ((x + .5 - M['x']) / M['lg'] * 360) % 360; od = np.argsort(yp); j = np.interp(y + .5, yp[od], f_[od]); z = np.interp(j, f_, Z)
    c = GUARDA.get('creme', np.array((.925, .863, .761))); r = np.random.RandomState(7).rand(*z.shape); r = borra(r, 5); r = (r - r.mean()) / r.std(); fr = suave(.0205, .012, z) * (j < no + 1)
    _, fundo, lado = pregas(z, g); som = lado * .15 * fr; fio = fundo * .30 * fr; k0 = no + 1        # k0: o primeiro anel do punho
    alto = np.exp(-((j - no) / 1.1) ** 2); vao = np.exp(-((j - (k0 + 7)) / .75) ** 2); som = np.maximum(som, np.maximum(.24 * np.exp(-(np.clip(no + .6 - j, 0, None) / 1.3) ** 2) * (j < no + 1.2), .13 * np.exp(-(np.abs(j - (k0 + 7.6)) / 1.2) ** 2))); fio = np.maximum(fio, np.maximum(.34 * np.exp(-((j - (no + .55)) / .45) ** 2), .36 * np.exp(-((j - (k0 + 7)) / .34) ** 2))); som = np.maximum(som, .42 * suave(k0 + 12.6, k0 + 14.5, j))
    # riscos curtos de pano torcido no punho
    for a, l, q in ((25, 10, 2.5), (80, 9, 9.6), (138, 11, 3.2), (170, 8, 10.2), (222, 10, 2.8), (268, 9, 9.4), (318, 11, 3.4), (350, 8, 10.4)): e = ((g - a + 180) % 360 - 180) / l; som = np.maximum(som, .10 * np.exp(-e ** 2) * np.exp(-((j - k0 - q - e * .8) / .8) ** 2))
    tom = np.array((.80, .70, .66)); cor = c * (1 + .006 * r)[..., None]; cor = cor * (1 - som[..., None] * (1.75 * (1 - tom))) * (1 - fio[..., None] * np.array((.78, .86, .90))); px[y, x, :3] = np.clip(cor, 0, 1)


def emenda_mangas(me, px):
    """O pano de antes, logo acima da manga nova, chega nela com o mesmo creme."""
    P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); H, W = px.shape[:2]; uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2) * (W, H); C = P[F].mean(1); velha = uv[:, :, 0].max(1) < W / 2; creme = GUARDA.get('creme', np.array((.925, .863, .761))); n = 0
    for b, *_ in GUARDA['mangas']:
        s, _, r = b.acha(C); L = []; nf = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); nf /= np.linalg.norm(nf, axis=1)[:, None] + 1e-12; fora = (nf * (C - b.eixo(s)[0])).sum(1) > 0
        for f in np.where(velha & fora & (r < .11) & (s < MANGA['alto'] + .01) & (s > MANGA['alto'] - .09) & (C[:, 0] * b.sg > .15))[0]:
            q = texeis(uv[f], 3.)
            if q is not None: L.append(np.column_stack([q[0], q[1], q[2] @ P[F[f]], q[3]]))
        L = np.concatenate(L); L = L[np.argsort(L[:, 5], kind='stable')]; _, k = np.unique(L[:, 0] * 100000 + L[:, 1], return_index=True); L = L[k]; y, x = L[:, 0].astype(int), L[:, 1].astype(int); s = b.acha(L[:, 2:5])[0]; w = suave(MANGA['alto'] - .055, MANGA['alto'] - .004, s)[:, None]; px[y, x, :3] += (creme - px[y, x, :3]) * w; n += len(L)
    print('[justino] emenda da manga', n, 'texels')


def pesa_mangas(c):
    """Manga nova e pele do cotovelo para baixo: até a ponta do cotovelo o pano é do braço, dali em diante do antebraço, sem a faixa larga de meia-junta que fazia a bola."""
    kd = KDTree(c.n); [kd.insert(p, i) for i, p in enumerate(c.P)]; kd.balance()
    for b, X, S, G, np_ in GUARDA['mangas']:
        l = 'E' if b.ing == 'Left' else 'D'; dono = [kd.find(p) for p in X]; assert max(k[2] for k in dono) < 1e-4; i = np.array([k[1] for k in dono]); fam = [k for k, n in enumerate(c.nomes) if n.endswith('_' + l) and any(t in n for t in ('braco', 'cotovelo', 'ante')) or n in (b.ing + 'Arm', b.ing + 'ForeArm')]
        def reparte(q, s, g, pano):
            v = b.vira(s, g); T = c.W[np.ix_(q, fam)].sum(1); T = np.where(pano, 1, T); W = c.W[q]; W[:, fam] = 0; W *= np.where(pano, 0, 1)[:, None]; a, m, d = np.clip(1 - 2 * v, 0, 1), 1 - np.abs(2 * v - 1), np.clip(2 * v - 1, 0, 1); tb = np.clip((c.P[q] - b.a) @ b.d1 / np.linalg.norm(b.b - b.a), 0, 1); ta = np.clip((c.P[q] - b.b) @ b.d2 / np.linalg.norm(b.c - b.b), 0, 1); n = lambda k: c.c('zx_%s_%s' % (k, l))
            b2 = suave(.48, .86, tb); b1 = suave(.10, .48, tb) * (1 - b2); W[:, n('braco2')] += T * a * b2; W[:, n('braco1')] += T * a * b1; W[:, n('braco0')] += T * a * (1 - b1 - b2); W[:, n('cotovelo')] += T * m
            a2 = suave(.50, .88, ta); a1 = suave(.12, .50, ta) * (1 - a2); a1, a2 = np.where(pano, 0, a1), np.where(pano, 0, a2); W[:, n('ante2')] += T * d * a2; W[:, n('ante1')] += T * d * a1; W[:, n('ante0')] += T * d * (1 - a1 - a2); c.W[q] = W
        s, g, r = b.acha(c.P); pele = np.where((s > MANGA['pele'] - .003) & (s < .12) & (r < .09) & (c.W[:, fam].sum(1) > .5))[0]; pele = np.setdiff1d(pele, i); reparte(pele, s[pele], g[pele], np.zeros(len(pele), bool)); reparte(i, S, G, np.ones(len(i), bool)); print('[justino] pesos da manga', b.ing, len(i), 'pele', len(pele))


# ------------------------------------------------------------------------------------------------ pele, algodão e pano do ombro
def tinta(P, F, uv, quais, borda, H=2048, W=4096):
    """Os texels de um conjunto de faces, cada um uma vez, com o lugar dele no corpo: linha, coluna, ponto."""
    L = [np.column_stack([r[0], r[1], r[2] @ P[F[f]], r[3]]) for f in np.where(quais)[0] for r in (texeis(uv[f], borda),) if r is not None]; L = np.concatenate(L); L = L[(L[:, 0] >= 0) & (L[:, 0] < H) & (L[:, 1] >= 0) & (L[:, 1] < W)]; L = L[np.argsort(L[:, 5], kind='stable')]
    _, k = np.unique(L[:, 0] * 100000 + L[:, 1], return_index=True); return L[k, 0].astype(int), L[k, 1].astype(int), L[k, 2:5]


def pele_una(me, px):
    """Pescoço, canelas, pés e braços num tom só, o do rosto. A escultura trazia ali manchas mais vermelhas e mais escuras, e a luz da lanterna
    (Villager.shader, `flesh`) só trata como pele o que tem azul/vermelho acima de 0,41: metade da mancha ficava laranja, com a borda rasgada."""
    P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); H, W = px.shape[:2]; uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2) * (W, H); c = P[F].mean(1); x, z = np.abs(c[:, 0] - MEIO), c[:, 2]; velha = uv[:, :, 0].max(1) < W / 2
    y_, x_, Q = tinta(P, F, uv, velha & ((z < .30) | (x < .125) & (z > 1.22) & (z < 1.53) | (np.abs(c[:, 0]) > .24) & (z < 1.30)), 3.); cor = px[y_, x_, :3]; s = cor.sum(1) + 1e-6; br = cor[:, 2] / (cor[:, 0] + 1e-6)
    w = suave(.64, .56, br) * suave(1.16, 1.00, s) * suave(.03, .07, cor[:, 0] - cor[:, 2]) * suave(.10, .17, s); antes_ = .653; tom = np.array((.436, .271, .196)); a = Q[:, 2]        # o tom é o de feicoes/justino.py (BASE); antes_ é a soma do que a escultura trazia
    gr = cor[:, 1] / (cor[:, 0] + 1e-6); w *= np.where(a < .11, suave(.700, .660, gr), suave(.74, .69, gr)); w = w * suave(.012, .04, np.abs(cor - tom).max(1)); e = np.where(a < .30, .34, np.where(a > 1.2, .30, .50)); novo = tom * np.clip((s / antes_)[:, None] ** e[:, None], .60, 1.25); antes = br[w > .5]
    px[y_, x_, :3] = cor + (novo - cor) * w[:, None]; print('[justino] pele de um tom só:', int((w > .5).sum()), 'texels; azul/vermelho de', np.percentile(antes, (5, 50, 95)).round(3), 'para', round(tom[2] / tom[0], 3))


def algodao(me, px):
    """As manchas de sombra pintadas na roupa branca inteira (pernas, ombros, mangas) ficam bem de leve: na borda da sombra do jogo elas viravam sujeira."""
    P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); H, W = px.shape[:2]; uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2) * (W, H); c = P[F].mean(1); pc = pedacos(len(P), F); corpo = max((k for k in np.unique(pc) if np.ptp(P[pc == k, 2]) > .6), key=lambda k: (pc == k).sum())
    y, x, Q = tinta(P, F, uv, (pc[F[:, 0]] == corpo) & (uv[:, :, 0].max(1) < W / 2) & (c[:, 2] > .15) & (c[:, 2] < 1.47), 2.5); cor = px[y, x, :3]; claro = np.median(cor[cor.min(1) > .70], 0); pano = suave(.42, .56, cor.min(1)) * (cor[:, 0] > cor[:, 2]) * suave(.32, .26, cor[:, 0] - cor[:, 2]); a = np.abs(Q[:, 0]); z = Q[:, 2]
    f = np.maximum(suave(.80, .66, z) * .55, suave(1.05, 1.14, z) * np.maximum(suave(.10, .19, a), suave(1.36, 1.44, z)) * .82); f = np.maximum(f, suave(1.05, 1.16, z) * suave(0, .04, Q[:, 1]) * .84); f *= 1 - suave(1.425, 1.445, z) * suave(.115, .095, a); w = f * pano; l0 = cor[pano > .5].mean(1); px[y, x, :3] = cor + (claro - cor) * w[:, None]; l1 = px[y, x, :3][pano > .5].mean(1); print('[justino] algodão:', int((w > .1).sum()), 'texels; claridade p5', np.percentile(l0, 5).round(3), '->', np.percentile(l1, 5).round(3), 'desvio', l0.std().round(4), '->', l1.std().round(4)); GUARDA['creme'] = claro


def fia(o):
    """Pernas e mangas vinham com triângulos de 3 a 5 cm, ao lado do quadril já miúdo: a borda da sombra andava em degraus e a silhueta em quinas."""
    import bmesh
    me = o.data; bm = bmesh.new(); bm.from_mesh(me); braco = {g.index for g in o.vertex_groups if 'Arm' in g.name}; mao = {g.index for g in o.vertex_groups if 'ForeArm' in g.name or 'Hand' in g.name}; antes = len(bm.faces)
    P = np.array([v.co[:] for v in bm.verts]); F = np.array([[v.index for v in f.verts] for f in bm.faces]); pc = pedacos(len(P), F); corpo = max((k for k in np.unique(pc) if np.ptp(P[pc == k, 2]) > .6), key=lambda k: (pc == k).sum()); ml = bm.verts.layers.int.new('meu')
    for v in bm.verts: v[ml] = int(pc[v.index] == corpo)
    # a escultura traz faces dobradas (as duas viradas uma para a outra, com os mesmos cantos)
    par = {}; [par.setdefault(frozenset(v.index for v in f.verts), []).append(f) for f in bm.faces if f.verts[0][ml]]; duplas = [f for v in par.values() if len(v) > 1 for f in v]; bmesh.ops.delete(bm, geom=duplas, context='FACES'); print('[justino] faces dobradas fora', len(duplas))
    def peso():
        ml, dl = bm.verts.layers.int['meu'], bm.verts.layers.deform.active; r = np.zeros(len(bm.verts))
        for i, v in enumerate(bm.verts):
            if not v[ml]: continue
            z, x = v.co.z, abs(v.co.x); d = v[dl]; r[i] = max(suave(1.28, 1.33, z) * suave(1.435, 1.41, z) * suave(.07, .10, x) * suave(.26, .21, x) * suave(.03, .06, v.co.y), suave(.300, .345, z) * suave(.68, .62, z), suave(1.12, 1.18, z) * suave(.180, .215, x) * suave(.55, .30, sum(w for k, w in d.items() if k in mao)))
        return r
    for passo in (.034, .024):
        bm.verts.index_update(); r = peso(); bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if r[e.verts[0].index] > .02 and r[e.verts[1].index] > .02 and e.calc_length() > passo], cuts=1); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3], quad_method='SHORT_EDGE'); ml = bm.verts.layers.int['meu']
        for f in bm.faces:
            if any(v[ml] for v in f.verts):
                for v in f.verts: v[ml] = 1
    bm.verts.index_update(); r = peso(); P = np.array([v.co[:] for v in bm.verts]); E = np.array([[v.index for v in e.verts] for e in bm.edges]); n = len(P); g = np.maximum(np.bincount(E[:, 0], minlength=n) + np.bincount(E[:, 1], minlength=n), 1)[:, None]; Q = P.copy()
    for _ in range(18):
        for f in (.52, -.54): Q += (np.stack([np.bincount(E[:, 0], Q[E[:, 1], k], n) + np.bincount(E[:, 1], Q[E[:, 0], k], n) for k in range(3)], 1) / g - Q) * f * r[:, None]
    for v, q in zip(bm.verts, Q): v.co = q
    bm.verts.layers.int.remove(bm.verts.layers.int['meu']); bm.to_mesh(me); bm.free(); me.update(); print('[justino] pernas e mangas', antes, '->', len(me.polygons), 'triângulos; alisado até mm', round(float(np.linalg.norm(Q - P, axis=1).max() * 1000), 1))


def assenta_pano(me, braco):
    """O pano do ombro caía a quatro e a oito centímetros das costas, com quatro centímetros de grosso: parecia papelão. Malha menor, para curvar em
    vez de quebrar, e a parte de trás a 7 mm da camisa onde as costas saem mais, dali para baixo a prumo."""
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me); P = np.array([v.co[:] for v in bm.verts]); F = np.array([[v.index for v in f.verts] for f in bm.faces]); k = set(acha_pano(P, pedacos(len(P), F)).tolist()); ml = bm.verts.layers.int.new('pano'); n0 = len(k)
    for v in bm.verts: v[ml] = int(v.index in k)
    # os ossos da cadeia ficam onde estavam (a mola do jogo não muda): os meios de antes, sem o recuo da malha
    q = P[sorted(k)]; alto = q[:, 2].max(); fr = q[:, 1] < q[q[:, 2] > alto - .03, 1].mean(); GUARDA['ossos_pano'] = []
    for lado, tira in ((q[fr], 0), (q[~fr], 1)):
        pts = []
        for z in np.linspace(alto - .07, lado[:, 2].min(), 4): e = lado[np.abs(lado[:, 2] - z) < .03]; pts.append(np.append(e[:, :2].mean(0), z) if len(e) else np.append(pts[-1][:2], z))
        GUARDA['ossos_pano'].append([p - tira * recuo(p[2]) for p in pts])
    for passo in (.034, .026):
        ml = bm.verts.layers.int['pano']; bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.verts[0][ml] and e.verts[1][ml] and e.calc_length() > passo], cuts=1); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3], quad_method='SHORT_EDGE'); ml = bm.verts.layers.int['pano']
        for f in bm.faces:
            if any(v[ml] for v in f.verts):
                for v in f.verts: v[ml] = 1
    bm.verts.layers.int.remove(ml); bm.to_mesh(me); bm.free(); me.update()
    P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); pc = pedacos(len(P), F); k = acha_pano(P, pc); alto = P[k, 2].max(); ym = P[k][P[k, 2] > alto - .03, 1].mean(); t = k[P[k, 1] >= ym]
    corpo = max((q for q in np.unique(pc) if np.ptp(P[pc == q, 2]) > .6), key=lambda q: (pc == q).sum()); wb = np.zeros(len(P))
    for v in me.vertices: wb[v.index] = sum(g.weight for g in v.groups if g.group in braco)
    arv = BVHTree.FromPolygons(P.tolist(), F[(pc[F[:, 0]] == corpo) & (wb[F].mean(1) < .5)].tolist()); xs = np.arange(P[t, 0].min() - .01, P[t, 0].max() + .015, .01); zs = np.arange(1.45, P[t, 2].min() - .015, -.01); B = np.full((len(zs), len(xs)), np.nan)
    for i, z in enumerate(zs):
        for j, x in enumerate(xs):
            h = arv.ray_cast(Vector((x, .4, z)), Vector((0, -1, 0)), .42)
            if h[0] is not None: B[i, j] = h[0][1]
        q = np.isfinite(B[i]); B[i] = np.interp(xs, xs[q], B[i, q]) if q.any() else B[i - 1]
    B = np.maximum(B, B.max(1, keepdims=True) - .020); C = B + .007
    for i in range(1, len(zs)): C[i] = np.maximum(C[i], C[i - 1] - .0006)        # a prumo: recua 6 cm por metro, não mais
    for _ in range(6): q = C.copy(); q[:, 1:-1] = (C[:, :-2] + 2 * C[:, 1:-1] + C[:, 2:]) / 4; q[1:-1] = (q[:-2] + 2 * q[1:-1] + q[2:]) / 4; C = np.maximum(q, B + .006)
    Q = P[t]; lo, hi = np.zeros(len(t)), np.zeros(len(t))
    for a, p in enumerate(Q): v = Q[((Q[:, [0, 2]] - p[[0, 2]]) ** 2).sum(1) < .024 ** 2, 1]; lo[a], hi[a] = np.percentile(v, (4, 96))
    e = [np.stack([Q[:, 0], Q[:, 2]], 1)]; d2 = ((e[0][:, None] - e[0][None]) ** 2).sum(2); g = np.exp(-.5 * d2 / .016 ** 2); g /= g.sum(1, keepdims=True); lo, hi = g @ lo, g @ hi
    fi, fj = np.clip((zs[0] - Q[:, 2]) / .01, 0, len(zs) - 1.001), np.clip((Q[:, 0] - xs[0]) / .01, 0, len(xs) - 1.001); i, j = fi.astype(int), fj.astype(int); a, b = fi - i, fj - j; casa = (C[i, j] * (1 - b) + C[i, j + 1] * b) * (1 - a) + (C[i + 1, j] * (1 - b) + C[i + 1, j + 1] * b) * a
    u = np.clip((Q[:, 1] - lo) / np.maximum(hi - lo, .004), -.1, 1.1); y = casa + u * np.minimum(hi - lo, .017); w = suave(1.435, 1.345, Q[:, 2]); D = np.zeros((len(t), 3)); D[:, 1] = (y - Q[:, 1]) * w; P[t] += D; me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.update()
    print('[justino] pano do ombro', n0, '->', len(k), 'pontos; costas chegam mm', np.percentile(-D[w > .9, 1] * 1000, (5, 50, 95)).round(1))


def pesa_pano(c, quais, preso):
    """Pesos do pano em curva de grau dois: cada ponto divide com três gomos, e a passagem da camisa para o primeiro tem dois palmos. Com a passagem
    de um gomo só, o pano dobrava numa quina em cada junta."""
    onde = {int(i): n for n, i in enumerate(quais)}
    for (pts, _, k), nome in zip(c.panos[:2], ('panof', 'panot')):
        z = c.P[k, 2]; u = (pts[0][2] - z) / (pts[0][2] - pts[1][2]); cad = [c.c('zx_%s_%d' % (nome, i)) for i in range(3)]; b2 = lambda x: np.where(np.abs(x) < .5, .75 - x * x, .5 * np.clip(1.5 - np.abs(x), 0, None) ** 2); N = np.stack([b2(u - i - .5) for i in range(-6, 9)], 1); G = np.stack([N[:, 6], N[:, 7], N[:, 8:].sum(1)], 1); so = suave(c.P[quais, 2].max() - .020, c.P[quais, 2].max() - .105, z); G *= so[:, None]; s = G.sum(1)[:, None]
        W = preso[[onde[int(i)] for i in k]] ** (1 + 2.5 * s); W *= (1 - s) / np.maximum(W.sum(1, keepdims=True), 1e-12); W[:, cad] = G; c.W[k] = W        # o jogo guarda quatro ossos por ponto: onde a cadeia entra, a camisa fica com os mais fortes
    print('[justino] pano do ombro: pesos em curva em', len(quais), 'pontos')


def pinta(o, px, texels):
    import bmesh
    me = o.data; relevo_nariz(me); P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); pc = pedacos(len(P), F); meio, oz = MEIO, OZ; pelo = Pelo(P, F, pc, meio, oz).malha(); px = px.copy()
    print('[justino] pelo', len(pelo.X), 'pontos', len(pelo.S), 'triângulos; altura mm', (pelo.h[pelo.d > 6] * 1000).min().round(1), (pelo.h[pelo.d > 6] * 1000).max().round(1))
    GUARDA['pelo'] = pelo; H, W = px.shape[:2]; uv_ = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2) * (W, H); pelo.tom_pele(P, F, F[:, 0] * 0 + pc[F[:, 0]] == pelo.corpo, uv_, px); uvs = pinta_pelo(pelo, px); feicoes(px, pelo.cor); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2) * (W, H); fc = pc[F[:, 0]] == pelo.corpo; velha_ = fc & (uv[:, :, 0].max(1) < W / 2)
    # a mesma bochecha, na parte que ainda usa a pintura antiga
    c = P[F].mean(1); L = []
    for f in np.where(velha_ & (c[:, 2] > 1.52) & (c[:, 2] < 1.61) & (c[:, 1] < -.03) & (np.abs(c[:, 0]) > .04))[0]:
        r = texeis(uv[f])
        if r is not None: L.append(np.column_stack([r[0], r[1], r[2] @ P[F[f]]]))
    L = np.concatenate(L); y, x = L[:, 0].astype(int), L[:, 1].astype(int); d = pelo.dist(L[:, 2:] - pelo.C); v = (L[:, 4] - oz) * 1000; q = np.abs(L[:, 2] - meio) * 1000; w = (.92 * suave(40, 50, q) * suave(-26, -13, d) * suave(6, -8, v) * (d < 4))[:, None]; liso = np.stack([np.interp(v, pelo.tons[0], pelo.tons[1][:, k]) for k in range(3)], 1); px[y, x, :3] = px[y, x, :3] * (1 - w) + liso * w
    # sombra velha do chapéu pintada na têmpora, na frente da costeleta
    med = pelo.med; T = []
    for f in np.where(velha_ & (c[:, 2] > 1.545) & (c[:, 2] < 1.66) & (c[:, 1] < .05) & (np.abs(c[:, 0]) > .04))[0]:
        r = texeis(uv[f], 2.)
        if r is not None: T.append(np.column_stack([r[0], r[1], r[2] @ P[F[f]]]))
    T = np.concatenate(T); y, x = T[:, 0].astype(int), T[:, 1].astype(int); a_ = angulos(T[:, 2:] - pelo.C); az_ = np.abs(a_[:, 0]); w = suave(40, 46, az_) * suave(74, 66, az_) * suave(6, 14, a_[:, 1]) * suave(.02, .055, np.abs(px[y, x, :3] - med).max(1)); px[y, x, :3] += (med - px[y, x, :3]) * w[:, None]
    limpa_roupa(P, F, px, uv, fc & (uv[:, :, 0].max(1) < W / 2)); tira_riscos(P, F, px, uv, fc & (uv[:, :, 0].max(1) < W / 2)); avesso(P, F, pc, px, uv)
    contas, velhas = colar(P, F, pc, pelo.corpo, px, uv, velha_)
    # caquinhos claros da escultura que sobraram dentro das narinas
    cacos = [k for k in np.unique(pc) if (pc == k).sum() < 16 and np.abs(P[pc == k, 0] - meio).max() < .016 and oz - .052 < P[pc == k, 2].min() and P[pc == k, 2].max() < oz - .034]; print('[justino] cacos na narina', len(cacos))
    sai = np.isin(pc, [pelo.velho, pelo.frente] + velhas + cacos)
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.active; Fc = F[pc[F[:, 0]] == pelo.corpo]; peso = [dict(v[dl].items()) for v in bm.verts]
    def poe(X, S, U):
        V = []
        for p in X:
            q, _, i, _ = pelo.pele.find_nearest(Vector(p)); t = Fc[i]; w = np.clip(np.linalg.lstsq(np.vstack([P[t].T, np.ones(3) * .3]), np.append(q, .3), rcond=None)[0], 0, 1); w /= w.sum(); g = {}
            for a, b in zip(t, w):
                for k, x in peso[a].items(): g[k] = g.get(k, 0) + b * x
            v = bm.verts.new(tuple(p)); V.append(v)
            for k, x in g.items(): v[dl][k] = x
        for f, u in zip(S, U):
            nf = bm.faces.new([V[i] for i in f]); nf.smooth = True
            for l, q in zip(nf.loops, u): l[ul].uv = q
    # a pele que o pelo cobre por inteiro sai: na emenda do maxilar ela furava a barba em lâminas
    D = P - pelo.C; rr = np.linalg.norm(D, axis=1); cand = np.where((pc == pelo.corpo) & (rr < .17) & ((rr < .13) | (D[:, 2] > .10)))[0]; fundo = np.zeros(len(P), bool); dd_ = pelo.dist(D[cand]); _, dc_, sa_ = pelo.onde(D[cand]); fundo[cand] = (dd_ > 5.5) | (dd_ + sa_ > 8.5) & (sa_ > 6) | (dc_ > 1.2) | (dd_ > -6) & (dc_ > 1.5) & (np.abs(angulos(D[cand])[:, 0]) > 58); bm.faces.ensure_lookup_table(); some = [bm.faces[i] for i in np.where(fundo[F].all(1))[0]]; print('[justino] pele coberta', len(some), 'faces fora; velhas', int(sai[F[:, 0]].sum()), 'total', len(F))
    # o que sobra do crânio velho debaixo da beira da calota entra por baixo dela: as quinas dele furavam a testa
    arv = BVHTree.FromPolygons(pelo.X.tolist(), pelo.S.tolist()); alto = cand[dc_ > 1.5]
    for i, r in zip(alto, pelo.raio(arv, D[alto] / rr[alto][:, None], .19)):
        if np.isfinite(r) and rr[i] > r - .0015: bm.verts[i].co = tuple(pelo.C + D[i] / rr[i] * (r - .0015))
    poe(pelo.X, pelo.S, uvs); poe(*pelo.tufos(px)); poe(*contas); bmesh.ops.delete(bm, geom=some, context='FACES_ONLY'); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[v for v, s in zip(list(bm.verts)[:len(P)], sai) if s], context='VERTS'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(me); bm.free(); me.update(); pele_una(me, px); algodao(me, px); mangas(o, px); return px


def botao(q): m = q.mean(0); return -.041 < m[0] < 0 and 1.248 < m[2] < 1.40 and m[1] < -.05


def colar(P, F, pc, corpo, px, uv, velha_):
    """Contas redondas, pretas e brancas, encostadas umas nas outras, no caminho das de antes e assentadas no que está por baixo."""
    lista = {k: np.where(pc == k)[0] for k in np.unique(pc)}; velhas = [k for k, q in lista.items() if k != corpo and len(q) <= 110 and 1.16 < P[q, 2].min() and P[q, 2].max() < 1.47 and not botao(P[q])]; botoes = [k for k, q in lista.items() if k != corpo and len(q) <= 60 and botao(P[q])]
    M = np.array([(P[lista[k]].min(0) + P[lista[k]].max(0)) / 2 for k in velhas]); tam = np.array([len(lista[k]) for k in velhas]); print('[justino] contas velhas', len(velhas))
    # o fio: as contas de antes em ordem, a volta fechada e alisada
    livre = list(range(len(M))); ordem = [int(np.argmin(M[:, 2]))]; livre.remove(ordem[0]); dirc = np.array((1., 0, 0))
    while livre:
        a = M[ordem[-1]]; g = [np.linalg.norm(M[i] - a) - .4 * np.dot(M[i] - a, dirc) for i in livre]; i = livre[int(np.argmin(g))]
        if np.linalg.norm(M[i] - a) > .06: break
        dirc = .5 * dirc + .5 * uni(M[i] - a); ordem.append(i); livre.remove(i)
    L = M[ordem]; print('[justino] fio', len(L), 'fora do caminho', len(livre), 'fecha a', round(float(np.linalg.norm(L[-1] - L[0])), 3)); L = np.concatenate([L, L[:1]]); s = np.append(0, np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=1))); n = 900; q = np.linspace(0, s[-1], n, endpoint=False); L = np.stack([np.interp(q, s, L[:, k]) for k in range(3)], 1)
    # na frente, um U: dois fios paralelos à mesma distância do meio e o fundo redondo; em volta do pescoço, o caminho de antes
    raio = .0064; zf = L[:, 2].min(); zc = zf + .062; x0_ = MEIO + .000; fr = (L[:, 1] < 0) & (L[:, 2] < 1.43); lado = np.sign(L[:, 0] - x0_); zz = L[fr, 2]; meia = .0445 * np.sqrt(np.clip(1 - np.clip((zc - zz) / (zc - zf), 0, 1) ** 2, 0, 1)); nx = x0_ + lado[fr] * meia; t_ = suave(1.355, 1.425, zz); L[fr, 0] += (nx - L[fr, 0]) * (1 - t_)
    s = np.append(0, np.cumsum(np.linalg.norm(np.diff(np.concatenate([L, L[:1]]), axis=0), axis=1))); q = np.linspace(0, s[-1], n, endpoint=False); L = np.stack([np.interp(q, s, np.append(L[:, k], L[0, k])) for k in range(3)], 1)
    g = np.exp(-.5 * (np.arange(-60, 61) * s[-1] / n / .011) ** 2); g /= g.sum(); L = np.stack([np.convolve(np.pad(L[:, k], 60, 'wrap'), g, 'valid') for k in range(3)], 1); fc = (pc[F[:, 0]] == corpo); arv = BVHTree.FromPolygons(P.tolist(), F[fc].tolist()); tudo = np.array([len(k) > 300 for k in [lista[a] for a in pc[F[:, 0]]]]); N = np.zeros_like(L)
    for _ in range(4):        # assenta e alisa, para as contas não saltarem de uma dobra para a outra
        for i, p in enumerate(L): a, m, _, d = arv.find_nearest(Vector(p)); N[i] = m; L[i] = np.array(a) + np.array(m) * raio * .74
        N = np.stack([np.convolve(np.pad(N[:, k], 60, 'wrap'), g, 'valid') for k in range(3)], 1); N /= np.linalg.norm(N, axis=1)[:, None]; g2 = np.exp(-.5 * (np.arange(-60, 61) * s[-1] / n / .005) ** 2); g2 /= g2.sum(); L = np.stack([np.convolve(np.pad(L[:, k], 60, 'wrap'), g2, 'valid') for k in range(3)], 1)
    s = np.append(0, np.cumsum(np.linalg.norm(np.roll(L, -1, 0) - L, axis=1))); k = int(round(s[-1] / (raio * 1.93) / 2)) * 2; at = np.arange(k) * s[-1] / k; L2 = np.concatenate([L, L[:1]]); N2 = np.concatenate([N, N[:1]]); C = np.stack([np.interp(at, s, L2[:, j]) for j in range(3)], 1); Nm = np.stack([np.interp(at, s, N2[:, j]) for j in range(3)], 1)
    H, W = px.shape[:2]; cx, cy, rp = (W - 296, W - 216), 600, 34; yy, xx = np.mgrid[cy - 38:cy + 39, -38:39]; r = np.hypot(xx, yy - cy) / rp; brilho = np.hypot((xx / rp + .13), ((yy - cy) / rp - .22) * 1.1)
    for c0, base, beira, luz, f in ((cx[0], (.075, .066, .070), (.045, .038, .042), (.50, .48, .48), .8), (cx[1], (.86, .83, .77), (.60, .55, .50), (1., .99, .96), .9)): cor = np.array(base) + (np.array(beira) - base) * suave(.62, 1.0, r)[..., None]; px[cy - 38:cy + 39, c0 - 38:c0 + 39, :3] = cor + (np.array(luz) - cor) * (f * suave(.17, .09, brilho))[..., None]
    X, S, U = [], [], []; seg = 9; an = np.arange(seg) * 2 * np.pi / seg
    for i, (c, m) in enumerate(zip(C, Nm)):
        m = uni(m); cima = np.array((0, 0, 1.)) - m * m[2]; cima = uni(cima) if np.linalg.norm(cima) > .2 else uni(np.array((0, 1., 0)) - m * m[1]); lado = np.cross(cima, m); b = len(X); X.append(c + m * raio); G = [np.zeros(2)]
        for j, la in enumerate(np.radians((42, -3, -48))):
            for a in an + (j % 2) * np.pi / seg: d = lado * np.cos(a) * np.cos(la) + cima * np.sin(a) * np.cos(la) + m * np.sin(la); X.append(c + d * raio); G.append(np.array((np.cos(a), np.sin(a))) * (1 - (np.degrees(la) + 90) / 180) * 1.42)
        T = [(0, 1 + a, 1 + (a + 1) % seg) for a in range(seg)]
        for j in range(2):
            for a in range(seg):
                p, q_, u, v = 1 + j * seg + a, 1 + j * seg + (a + 1) % seg, 1 + (j + 1) * seg + a, 1 + (j + 1) * seg + (a + 1) % seg
                T += [(p, u, q_), (q_, u, v)] if j % 2 == 0 else [(p, u, v), (p, v, q_)]
        for f in T:
            nf = np.cross(X[b + f[1]] - X[b + f[0]], X[b + f[2]] - X[b + f[0]]); f = f if nf @ (np.mean([X[b + w] for w in f], 0) - c) > 0 else f[::-1]; S.append(tuple(b + w for w in f)); U.append([((cx[i % 2] + G[w][0] * rp) / W, (cy + G[w][1] * rp) / H) for w in f])
    # os botões da gola vinham em cacos, que o contorno riscava: viram contas chatas no mesmo lugar
    Cb = []; nb = len(X) // k
    for b_ in botoes:
        a, m, _, _ = arv.find_nearest(Vector(P[lista[b_]].mean(0))); a, m = np.array(a), uni(np.array(m)); b = len(X); i0 = nb; v = np.array(X[i0:i0 + nb]) - C[1]; n1 = uni(Nm[1]); alt = v @ n1; e1 = v - alt[:, None] * n1; u1 = uni(np.array((0, 0, 1.)) - n1 * n1[2]); u2 = np.cross(u1, n1); w1 = uni(np.array((0, 0, 1.)) - m * m[2]); w2 = np.cross(w1, m)
        X += list(a + m * (.0002 + alt[:, None] * .30) + w1 * (e1 @ u1)[:, None] * .80 + w2 * (e1 @ u2)[:, None] * .80); S0 = [(f, u) for f, u in zip(S, U) if i0 <= f[0] < i0 + nb]; S += [tuple(b + w - i0 for w in f) for f, _ in S0]; U += [u for _, u in S0]; Cb.append(a)
    C = np.concatenate([C, np.array(Cb).reshape(-1, 3)]); GUARDA['contas'] = np.array(X).reshape(len(C), -1, 3), C, k; print('[justino] contas', k, 'triângulos', len(S), 'raio mm', raio * 1000, 'volta m', round(float(s[-1]), 3))
    # respingos brancos das contas velhas na pele do pescoço
    c = P[F].mean(1); T = []
    for f in np.where(velha_ & (c[:, 2] > 1.38) & (c[:, 2] < 1.475) & (np.abs(c[:, 0]) < .10))[0]:
        r = texeis(uv[f])
        if r is not None: T.append(np.column_stack([r[0], r[1], r[2] @ P[F[f]]]))
    T = np.concatenate(T); y, x = T[:, 0].astype(int), T[:, 1].astype(int); cor = px[y, x, :3]; pele = (cor[:, 0] > cor[:, 2] * 1.35) & (cor.sum(1) < 1.15); med = np.median(cor[pele], 0); d = np.concatenate([np.sqrt(((T[i:i + 4000, None, 2:] - L[None, ::6]) ** 2).sum(2).min(1)) for i in range(0, len(T), 4000)]); g3 = np.floor(T[:, 2:] / .006).astype(int); _, inv = np.unique(g3, axis=0, return_inverse=True); inv = inv.ravel()
    # a camisa é clara de verdade: só some o que é claro no meio de pele
    raz = np.bincount(inv, pele) / np.maximum(np.bincount(inv), 1); kd = KDTree(int(pele.sum())); [kd.insert(p, i) for i, p in enumerate(T[pele, 2:])]; kd.balance(); mancha = (d < .016) & (cor.sum(1) > med.sum() * 1.18); camisa = (cor[:, 0] > .70) & (cor[:, 0] - cor[:, 2] > .10); pt = KDTree(max(int(camisa.sum()), 1)); [pt.insert(p, i) for i, p in enumerate(T[camisa, 2:])]; pt.balance(); mancha &= np.array([(not m) or pt.find(p)[2] > .007 for m, p in zip(mancha, T[:, 2:])]); cp = cor[pele]
    for i in np.where(mancha)[0]: px[y[i], x[i], :3] = np.median(cp[[k[1] for k in kd.find_n(T[i, 2:], 24)]], 0) * .5 + med * .5
    print('[justino] respingos na pele', int(mancha.sum())); return (np.array(X), S, U), velhas + botoes


def veste(c):
    """Pesos da roupa branca. A barra da camisa ia com a coxa e com o ombro enquanto a faixa ia com o quadril, e sentado as duas se separavam num
    degrau; o meio do peito ia com o ombro, e a gola e o colar se fechavam quando ele erguia a mão."""
    P = c.P; W = c.W; z = P[:, 2]; maior = max((k for k in c.lista if np.ptp(P[k, 2]) > .6), key=len); m = np.zeros(c.n, bool); m[maior] = True; col = lambda f: [i for i, n in enumerate(c.nomes) if f(n)]
    braco = col(lambda n: any(k in n for k in ('braco', 'ante', 'cotovelo', 'punho', 'Arm', 'Hand', 'dedo', 'polegar'))); m = m * suave(.55, .05, W[:, braco].sum(1)); ombro = col(lambda n: 'zx_ombro' in n or 'Shoulder' in n); coxa = col(lambda n: 'quadril' in n or 'UpLeg' in n); hips, baixo, peito = c.c('Hips'), c.c('Spine02'), c.c('Spine')
    def passa(quem, para, f):
        tira = W[:, quem] * (f * m)[:, None]; W[:, quem] -= tira; W[:, para] += tira.sum(1)
    x = np.abs(P[:, 0] - MEIO); passa(coxa, hips, suave(.985, 1.07, z)); passa(ombro, baixo, suave(1.24, 1.10, z)); passa(ombro, peito, suave(.15, .055, x) * suave(.02, -.03, P[:, 1]) * suave(1.08, 1.26, z) * suave(1.47, 1.41, z))
    # a clavícula gira perto do pescoço: um ponto do peito preso a ela andava 13 cm para o meio quando a mão subia. O lado do tronco é da coluna
    passa(col(lambda n: 'Shoulder' in n), peito, suave(1.43, 1.32, z)); passa(col(lambda n: 'zx_ombro' in n), c.c('Spine01'), suave(.180, .135, x) * suave(1.37, 1.28, z))
    k = m > 0; a, b = c.A[k[c.A].all(1)].T; g = np.maximum(np.bincount(a, minlength=c.n) + np.bincount(b, minlength=c.n), 1); f = m * suave(.70, .80, z) * suave(1.44, 1.32, z) * .5
    for q in np.where(W[k].max(0) > .01)[0]:
        v = W[:, q].copy()
        for _ in range(24): v += ((np.bincount(a, v[b], c.n) + np.bincount(b, v[a], c.n)) / g - v) * f
        W[:, q] = v
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9); assento(c, maior)


def assento(c, maior):
    """O fundilho e as axilas, depois de veste. Sentado, o pano entre as pernas ia com a meia-junta do quadril e descia dez centímetros abaixo das
    coxas, em pregas que o toco cortava em dentes: agora ele vai com as duas coxas, repartido do meio para cada lado, e fica esticado na altura
    delas. No ombro e na axila o peso passava do tronco ao braço em dois centímetros; com o braço para a frente a camisa dobrava sobre si, e os
    triângulos virados eram os riscos pretos soltos no peito."""
    P, W = c.P, c.W; m = np.zeros(c.n, bool); m[maior] = True; x, y, z = P[:, 0] - MEIO, P[:, 1], P[:, 2]; a = np.abs(x); q = [c.c(k) for k in ('Hips', 'zx_quadril_E', 'zx_quadril_D')]; e, d = c.c('LeftUpLeg'), c.c('RightUpLeg')
    f = m * suave(.085, .045, a) * np.maximum(suave(.86, .76, z) * suave(.10, .04, y) * suave(-.095, -.065, y), suave(.80, .74, z) * suave(.12, .07, y)); lado = suave(-1, 1, x / (.012 + np.clip(z - .70, 0, .1) * .30))
    tot = W[:, q + [e, d]].sum(1); novo = W.copy(); novo[:, q] = 0; novo[:, e], novo[:, d] = tot * lado, tot * (1 - lado); W += (novo - W) * f[:, None]
    i, j = c.A[m[c.A].all(1)].T; g = np.maximum(np.bincount(i, minlength=c.n) + np.bincount(j, minlength=c.n), 1)
    for f, voltas in ((m * suave(.66, .72, z) * suave(1.0, .90, z) * suave(.16, .12, a), 14), (m * suave(.17, .13, a) * suave(1.0, 1.20, z) * np.maximum(suave(.055, .10, a) * suave(1.44, 1.36, z), suave(.045, .085, a) * suave(1.47, 1.40, z) * suave(.01, -.02, y)), 90)):
        for k in np.where(W[f > 0].max(0) > .002)[0]:
            v = W[:, k].copy()
            for _ in range(voltas): v += ((np.bincount(i, v[j], c.n) + np.bincount(j, v[i], c.n)) / g - v) * f * .5
            W[:, k] = v
    # a malha guarda só quatro ossos por ponto, e o corte seco dos menores reabria as dobras: na axila o tronco fica com dois ossos seguidos
    # da espinha e o braço com dois da cadeia dele, no mesmo lugar médio de antes
    L = np.arange(c.n); e = np.clip(f * 1.4, 0, 1)[:, None]; X = W.copy(); esp = [c.c(k) for k in ('Hips', 'Spine', 'Spine01', 'Spine02')]
    for k in ('neck', 'Head'): X[:, esp[3]] += X[:, c.c(k)]; X[:, c.c(k)] = 0
    for g_ in (esp, [c.c('zx_%s_E' % k) for k in ('ombro', 'braco0', 'braco1', 'braco2')], [c.c('zx_%s_D' % k) for k in ('ombro', 'braco0', 'braco1', 'braco2')]):
        G = X[:, g_]; T = G.sum(1); t = G @ np.arange(4.) / np.maximum(T, 1e-9); b = np.minimum(t.astype(int), 2); X[:, g_] = 0; X[L, np.array(g_)[b]] = T * (1 - t + b); X[L, np.array(g_)[b + 1]] = T * (t - b)
    W += (X - W) * e; W /= np.maximum(W.sum(1, keepdims=True), 1e-9)


def pesos(c):
    """Cada conta anda inteira. Na frente, com os pesos do meio do peito na altura dela, iguais dos dois lados; em volta do pescoço, com a
    superfície debaixo do meio dela. Os ossos do pano de trás ficam onde estavam antes do recuo da malha: a mola não muda."""
    for (pts, _, _), nome, de in zip(c.panos[:2], ('zx_panof_', 'zx_panot_'), GUARDA['ossos_pano']):
        for p, q in zip(pts, de): p[:] = q
        ficha = next(k for k in c.ficha['cadeias'] if k['ossos'][0] == nome + '0'); ficha['pontos'] = [v for q in pts for v in c.eixo(q)]; c.novos = [(n, pai, np.array(pts[int(n[-1])]), np.array(pts[int(n[-1]) + 1])) if n.startswith(nome) else (n, pai, a, b) for n, pai, a, b in c.novos]
    veste(c); pesa_mangas(c)
    # em cima do ombro o pano é da camisa debaixo dele, que mudou de pesos
    # (e o topo do nó da faixa, que sentado ficava para trás da barra e saía serrilhado por ela)
    W0 = c.W.copy(); T, arv = c.camisa(np.concatenate([c.pano, c.faixa]))
    for k, prefixo, alto in ((c.pano, 'zx_pano', None), (c.faixa, 'zx_faixa', (1.00, 1.03))):
        cad = [i for i, n in enumerate(c.nomes) if n.startswith(prefixo)]; preso = np.stack([c.sob(arv, T, p, W0) for p in c.P[k]]); preso = np.stack([preso[((c.P[k] - p) ** 2).sum(1) < .0009].mean(0) for p in c.P[k]]); preso[:, cad] = 0; preso /= preso.sum(1, keepdims=True)
        if k is c.pano: pesa_pano(c, k, preso); continue
        novo = preso * (1 - W0[np.ix_(k, cad)].sum(1, keepdims=True)); novo[:, cad] = W0[np.ix_(k, cad)]; u = np.ones(len(k)) if alto is None else np.array([suave(*alto, z) for z in c.P[k, 2]]); c.W[k] = W0[k] * (1 - u[:, None]) + novo * u[:, None]
    X, C, ncol = GUARDA['contas']; kd = KDTree(c.n); [kd.insert(p, i) for i, p in enumerate(c.P)]; kd.balance(); maior = max((k for k in c.lista if np.ptp(c.P[k, 2]) > .6), key=len); me = c.o.data; me.calc_loop_triangles(); T = np.array([t.vertices[:] for t in me.loop_triangles]); T = T[np.isin(T[:, 0], maior)]; arv = BVHTree.FromPolygons(c.P.tolist(), T.tolist()); W0 = c.W.copy(); n = 0
    fr = maior[(np.abs(c.P[maior, 0] - MEIO) < .075) & (c.P[maior, 1] < -.02) & (c.P[maior, 2] > 1.10) & (c.P[maior, 2] < 1.45)]; tr = [i for i, k in enumerate(c.nomes) if k in ('Hips', 'Spine02', 'Spine01', 'Spine')]
    for j, (x, m) in enumerate(zip(X, C)):
        q, _, i, _ = arv.find_nearest(Vector(m)); t = T[i]; w = np.clip(np.linalg.lstsq(np.vstack([c.P[t].T, np.ones(3) * .3]), np.append(q, .3), rcond=None)[0], 0, 1); v = [kd.find(p) for p in x]; assert max(k[2] for k in v) < 1e-4
        s = np.exp(-.5 * ((c.P[fr, 2] - m[2]) / .022) ** 2) + 1e-9; meio = np.zeros(c.W.shape[1]); meio[tr] = (s / s.sum()) @ W0[fr][:, tr]; meio /= meio.sum(); f = suave(1.36, 1.43, m[2]) if m[1] < .02 and j < ncol else 1.; c.W[[k[1] for k in v]] = (w / w.sum()) @ W0[t] * f + meio * (1 - f); n += 1
    print('[justino] contas presas ao corpo', n); roupa(c)


def roupa(c):
    """Luz da roupa branca: a normal de cada ponto vira a média da vizinhança (o pano liso), sem os caroços da malha, e no fundilho não
    olha para baixo: era ela que fazia a mancha em estrela na sombra em degrau. Vale também para as malhas de longe."""
    import bpy
    me = c.o.data; P = c.P; A = c.A; maior = max((k for k in c.lista if np.ptp(c.P[k, 2]) > .6), key=len); m = np.zeros(c.n, bool); m[maior] = True; cor = c.cor; pano = m & (cor.min(1) > .30) & (cor[:, 0] > .45) & (cor[:, 0] - cor[:, 2] < .32) & (P[:, 2] > .16) & (P[:, 2] < 1.47)
    F = np.array([q.vertices[:] for q in me.polygons]); nf = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); N = np.stack([sum(np.bincount(F[:, k], nf[:, j], c.n) for k in range(3)) for j in range(3)], 1); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15; N0 = N.copy()
    a, b = A[pano[A].all(1)].T; g = np.maximum(np.bincount(a, minlength=c.n) + np.bincount(b, minlength=c.n), 1)[:, None]; z, x = P[:, 2], np.abs(P[:, 0]); virilha = suave(.70, .78, z) * suave(1.0, .93, z) * suave(.16, .08, x)
    punho = np.maximum(suave(.42, .36, z), suave(.25, .31, x) * (z > 1.0)); forca = pano * (1 - .65 * punho); nova = KDTree(sum(len(q[1]) for q in GUARDA['mangas'])); [nova.insert(p, 0) for q in GUARDA['mangas'] for p in q[1]]; nova.balance(); forca *= np.array([.3 + .7 * suave(.001, .012, nova.find(p)[2]) if abs(p[0]) > .15 and p[2] > .9 else 1. for p in P]); perna = suave(.74, .66, z) * suave(.30, .36, z); ombro = suave(1.12, 1.20, z) * suave(.36, .30, x)
    canela = m * (cor[:, 0] < .52) * (cor[:, 0] > .20) * (cor[:, 0] > cor[:, 2] * 1.5); canela = canela * (suave(.085, .115, z) * suave(.215, .195, z) + suave(1.37, 1.395, z) * suave(1.475, 1.45, z) * suave(.095, .08, x)); np_ = canela > 0; a2, b2_ = A[np_[A].all(1)].T; g2 = np.maximum(np.bincount(a2, minlength=c.n) + np.bincount(b2_, minlength=c.n), 1)[:, None]        # a pele do pescoço e das canelas: a luz da lanterna mostrava cada caroço
    for i in range(12):
        v = np.stack([np.bincount(a2, N[b2_, j], c.n) + np.bincount(b2_, N[a2, j], c.n) for j in range(3)], 1) / g2; N = N + (v - N) * (canela * .5 * (g2[:, 0] > 1))[:, None]; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15
    for i in range(96):
        v = np.stack([np.bincount(a, N[b, j], c.n) + np.bincount(b, N[a, j], c.n) for j in range(3)], 1) / g; f = forca * (.55 if i < 14 else .55 * np.maximum(np.maximum(virilha * (i < 46), .9 * perna), .85 * np.maximum(suave(1.05, 1.12, z) * suave(.25, .19, x) * (1. if i < 46 else suave(.09, .13, x)), ombro))); N = N + (v - N) * f[:, None]
        N[:, 2] += (np.maximum(N[:, 2], -.02) - N[:, 2]) * virilha * pano * .6 * (i < 46); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15
    w = np.maximum(pano * 1., canela); me.calc_normals_split(); vi = np.array([l.vertex_index for l in me.loops]); L = np.array([l.normal[:] for l in me.loops]); arv = KDTree(len(P)); [arv.insert(q, i) for i, q in enumerate(P)]; arv.balance()
    # as mechas soltas tomam a luz da casca de que saem: cada uma com a sua, virava escama clara na sombra
    p = GUARDA['pelo']; kc = KDTree(len(p.X)); [kc.insert(q, i) for i, q in enumerate(p.X)]; kc.balance(); kt = KDTree(len(p.tufo)); [kt.insert(q, i) for i, q in enumerate(p.tufo)]; kt.balance(); casca = {}
    for i in np.where(np.linalg.norm(P - p.C, axis=1) < .17)[0]:
        _, j, d = kc.find(P[i])
        if d < 2e-5: casca[j] = i
    for i in np.where(np.linalg.norm(P - p.C, axis=1) < .17)[0]:
        _, j, d = kt.find(P[i])
        if d < 2e-5: n = sum((N0[casca[k[1]]] for k in kc.find_n(p.tufo[j // 21 * 21 + 4] + (0, 0, .008 if P[i, 1] > .02 else 0), 8) if k[1] in casca), np.zeros(3)); N[i] = uni(uni(n + 1e-9) * .8 + N0[i] * .2); w[i] = 1
    n = L * (1 - w[vi])[:, None] + N[vi] * w[vi][:, None]; n /= np.linalg.norm(n, axis=1)[:, None]; me.use_auto_smooth = True; me.normals_split_custom_set([tuple(q) for q in n])
    sup = BVHTree.FromPolygons(P.tolist(), F.tolist())
    for nome in (c.o.name + '_lod1', c.o.name + '_lod2'):
        q = bpy.data.objects[nome].data; Q = np.array([v.co[:] for v in q.vertices]); T = np.array([f.vertices[:] for f in q.polygons]); pq = pedacos(len(Q), T); ch = pq == pq[np.argmax(Q[:, 2])]; pc = c.pc == c.pc[np.argmax(P[:, 2])]; n = 0
        # o ponto da cabeça que ficou mais perto do chapéu que da pele pegava o osso do chapéu, e a testa subia com ele: chega para dentro
        for i in np.where(~ch & (Q[:, 2] > p.C[2]))[0]:
            for _ in range(12):
                if not pc[F[sup.find_nearest(Vector(Q[i]))[2]][0]]: break
                Q[i] = p.C + (Q[i] - p.C) * .985; n += 1
        q.vertices.foreach_set('co', Q.astype(np.float32).ravel()); q.update(); print('[justino]', nome, 'passos para fora do chapéu', n); q.calc_normals_split(); b_ = q.uv_layers['boca'].data; solto = np.array([kt.find(r)[2] < .0012 and kc.find(r)[2] > .0006 for r in Q]) & (np.linalg.norm(Q - p.C, axis=1) < .17)
        for j, l in enumerate(q.loops):
            if solto[l.vertex_index]: b_[j].uv = (.06, 0)
        L = np.array([l.normal[:] for l in q.loops]); vq = np.array([l.vertex_index for l in q.loops]); M = np.zeros_like(Q); k = np.zeros(len(Q))
        for i, r in enumerate(Q): j = [e[1] for e in arv.find_n(r, 3)]; k[i] = w[j].min(); M[i] = uni(N[j].sum(0) + 1e-9)
        n = L * (1 - k[vq])[:, None] + M[vq] * k[vq][:, None]; n /= np.linalg.norm(n, axis=1)[:, None]; q.use_auto_smooth = True; q.auto_smooth_angle = 3.1416; q.normals_split_custom_set([tuple(z) for z in n])
    print('[justino] roupa branca', int(pano.sum()), 'pontos com luz alisada; giro médio', round(float(np.degrees(np.arccos(np.clip((N[pano] * N0[pano]).sum(1), -1, 1))).mean()), 1), 'graus')


def limpa_roupa(P, F, px, uv, quais):
    """A pintura da roupa branca trazia sombra desenhada: raios escuros no fundilho e nódoas no peito. As dobras ficam, bem mais claras."""
    c = P[F].mean(1); n = 0; x, z = np.abs(c[:, 0]), c[:, 2]; L = []
    for f in np.where(quais & ((z > .62) & (z < 1.0) & (x < .24) | (z > 1.05) & (z < 1.46) & (x < .24)))[0]:
        r = texeis(uv[f], 2.5)
        if r is not None: L.append(np.column_stack([r[0], r[1], r[2] @ P[F[f]], r[3]]))
    L = np.concatenate(L); L = L[np.argsort(-L[:, 5], kind='stable')]; y, x = L[:, 0].astype(int), L[:, 1].astype(int); _, k = np.unique(y * 100000 + x, return_index=True); y, x, Q = y[k], x[k], L[k, 2:5]; cor = px[y, x, :3]; claro = np.median(cor[cor.min(1) > .70], 0); pano = (cor.min(1) > .34) & (cor[:, 0] > cor[:, 2]) & (cor[:, 0] - cor[:, 2] < .30) & (cor[:, 0] > .50)
    a = np.abs(Q[:, 0]); v = suave(.64, .72, Q[:, 2]) * suave(.99, .92, Q[:, 2]) * suave(.20, .11, a); risco = (v > .3) & (Q[:, 2] < .89) & ~pano & (cor[:, 0] > .16) & (cor[:, 0] - cor[:, 2] < .32); pano |= risco; t = suave(1.06, 1.12, Q[:, 2]) * suave(1.45, 1.40, Q[:, 2]) * suave(.22, .15, a); w = np.maximum(v * np.where(risco, .93, .72), t * .55) * pano; px[y, x, :3] = cor + (claro - cor) * w[:, None]; print('[justino] roupa: texels clareados', int((w > .1).sum()), 'tom', claro.round(3))


def kd_vert(P, X):
    """Índice, na malha, de um ponto do meio da nuca da casca: diz qual pedaço é ela."""
    return int(np.argmin(np.linalg.norm(P - X[np.argmax(X[:, 1])], axis=1)))


def formas(o, ros, cab):
    """Forma 'piteira': furo redondo no meio da linha dos lábios, que abraçam a peça e vão um pouco para a frente."""
    me = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); R = .005; x = P[:, 0] - ros.bx; f = ros.f; a = np.abs(x); s = np.sign(x); frente = suave(ros.boca_y + .040, ros.boca_y + .022, P[:, 1]); L = .0078
    t = np.clip(a / L, 0, 1); alvo = np.where(a < L, R * np.sin(t * np.pi / 2), R + (a - L)); abre = R * np.cos(t * np.pi / 2); puxa = (alvo - a) * np.exp(-(np.clip(a - L, 0, None) / .011) ** 2) - np.where(a < L, 0, 0)
    cai = np.exp(-(np.clip(np.abs(f) - ros.e, 0, None) / .0078) ** 1.7); lado = np.where(np.abs(f) < ros.e * .5, 0, np.sign(f)); fundo = ros.dentro > .55; D = np.zeros_like(P); meia = np.clip(np.abs(f) / ros.e, 0, 1)
    D[:, 0] = s * puxa * cai; D[:, 2] = lado * (abre - np.where(t < 1, np.minimum(np.abs(f), ros.e) * 0, 0)) * cai * meia; D[:, 1] = -.0024 * np.exp(-(x / .0095) ** 2) * np.exp(-(f / .0085) ** 2)
    w = np.clip((ros.dentro - .5) * 2, 0, 1) * suave(L * 1.05, L * .6, a); D[:, 1] += .009 * w; at = ros.atras | ros.funda; D[at] = 0; D[ros.atras, 1] = (.010 * suave(L * 1.05, L * .6, a))[ros.atras]
    D *= frente[:, None]; k = o.shape_key_add(name='piteira'); k.data.foreach_set('co', (P + D).astype(np.float32).ravel()); k.value = 0
    # o traço: a casca do pelo o leva inteiro nas costeletas, no maxilar e na nuca, menos na beirada, que mergulha na pele. Antes ele
    # era cortado ali por causa da emenda das duas barbas, e sobravam pontinhos soltos
    p = GUARDA['pelo']; kd = KDTree(len(p.X)); [kd.insert(q, i) for i, q in enumerate(p.X)]; kd.balance(); vi = np.array([l.vertex_index for l in me.loops]); boca = me.uv_layers['boca'].data; uv = np.zeros(len(vi) * 2, np.float32); boca.foreach_get('uv', uv); uv = uv.reshape(-1, 2); val = np.full(len(P), -1.); ae = angulos(P - p.C); ju = pedacos(len(P), np.array([q.vertices[:] for q in me.polygons])); alvo_ = ju[kd_vert(P, p.X)]
    for i in np.where((ju == alvo_) & (np.linalg.norm(P - p.C, axis=1) < .17))[0]:
        if abs(ae[i, 0]) > 30 or ae[i, 1] < -38: _, j, dd = kd.find(P[i]); val[i] = 0 if p.sd[j] > 1 or p.dc[j] > 6 else .06
        elif np.hypot((P[i, 0] - MEIO) / .0216, (P[i, 2] - OZ + .0806) / .0090) < 1.5: val[i] = .06        # a beira do vão da boca, agora coberta de pelo, não leva traço
    # nos cantos da boca o bigode anda um quarto do que anda a barba, e o salto cortava a casca em dentes: ali os pontos dela (só os dela)
    # dividem o movimento com os vizinhos
    T = np.array([q.vertices[:] for q in me.polygons]); T = T[ju[T[:, 0]] == alvo_]; e, g = vizinhos(len(P), T); cz = np.array([ros.linha(np.array([ros.bx + q * ros.bw]))[0] for q in (-1, 1)]); perto = np.maximum(*[np.exp(-(((P[:, 0] - ros.bx - q * (ros.bw + .002)) / .011) ** 2 + ((P[:, 2] - z) / .010) ** 2) ** 2) for q, z in zip((-1, 1), cz)]) * (ju == alvo_)
    for nome in ('sorriso', 'triste', 'bico'):
        K = me.shape_keys.key_blocks[nome].data; q = np.zeros(len(P) * 3, np.float32); K.foreach_get('co', q); d0 = q.reshape(-1, 3) - P; dd = d0.copy()
        for _ in range(30): dd += perto[:, None] * .8 * (np.stack([media(dd[:, j], e, g) for j in range(3)], 1) - dd)
        K.foreach_set('co', (P + dd).astype(np.float32).ravel()); print('[justino] canto', nome, int((np.abs(dd - d0).max(1) > 1e-4).sum()), 'pontos, até mm', round(float(np.linalg.norm(dd - d0, axis=1).max() * 1000), 1))
    kd = KDTree(len(p.tufo)); [kd.insert(q, i) for i, q in enumerate(p.tufo)]; kd.balance()        # nas mechas soltas, o traço só nas pontas que passam da borda
    for i in np.where(np.linalg.norm(P - p.C, axis=1) < .16)[0]:
        _, j, dd = kd.find(P[i])
        if dd < 2e-5: val[i] = p.tinta[j]
    k = val[vi] >= 0; uv[k, 0] = val[vi][k]; boca.foreach_set('uv', uv.ravel()); print('[justino] traço refeito em', int((val >= 0).sum()), 'pontos')
    # medidas, no eixo do Blender
    arv = BVHTree.FromPolygons(P.tolist(), [tuple(p.vertices) for p in me.polygons])
    def fr(xx, z): h = arv.ray_cast(Vector((xx, -.3, z)), Vector((0, 1, 0)), .4); return h[0].y if h[0] else float('nan')
    for dx in (-.010, 0, .010):
        xx = ros.bx + dx; z = float(ros.linha(np.array([xx]))[0]); cima, baixo = (min((fr(xx, z + g * q), q) for q in np.arange(.0006, .0036, .0003)) for g in (1, -1)); print('[justino] lábios em x', round(xx, 5), 'linha z', round(z, 5), 'y na linha', round(fr(xx, z), 5), 'frente do de cima', round(cima[0], 5), 'a', round(z + cima[1], 4), 'frente do de baixo', round(baixo[0], 5), 'a', round(z - baixo[1], 4))
    print('[justino] piteira: deslocamento máximo mm', round(float(np.linalg.norm(D, axis=1).max() * 1000), 1))


def pinta_pelo(s, px):
    """Pinta a barba de frente de novo, pela linha nova, e os dois pedaços do lado, que servem aos dois lados. Devolve as UV de cada triângulo."""
    H, W = px.shape[:2]; M = MF.Mapa(1 / RES, FP.U0, FP.U0 + LADO / RES, FP.V0, FP.V0 + LADO / RES); C = px[:, W - LADO:, :3].astype(float); ant = MF.barba_forma(M.u, M.v); cor = s.cor = np.median(C[(ant > 6) & (M.v > -98) & (np.abs(M.u) < 40)], 0)
    # onde cada ponto da pintura de frente fica em relação à linha
    q = MF.Mapa(1.5, -78, 78, -147, -20); casca = BVHTree.FromPolygons(s.X.tolist(), s.S.tolist()); qu, qv = q.u.ravel().astype(float), q.v.ravel().astype(float)
    # a bochecha alisada (relevo_nariz) saiu do lugar que a pintura de frente lhe dava: a linha da barba procura o ponto onde ele está agora
    on, de = GUARDA['desvio']; kd = KDTree(len(on)); [kd.insert((a, b, 0), i) for i, (a, b) in enumerate(on)]; kd.balance()
    for i in np.where((np.abs(qu) > 44) & (qv > -75))[0]:
        z = [(k, d) for _, k, d in kd.find_n((qu[i], qv[i], 0), 5)]; w = np.array([1 / (d * d + 1) for _, d in z]); g = de[[k for k, _ in z]].T @ w / w.sum() * suave(8, 3, z[0][1]); qu[i] += g[0]; qv[i] += g[1]
    f = s.de_frente(qu, qv); acha = np.zeros(q.u.size, bool)
    for i, (a, b) in enumerate(zip(qu, qv)):
        h = casca.ray_cast(Vector((s.meio + a / 1000, -.3, s.oz + b / 1000)), Vector((0, 1, 0)), .30)
        if h[0] is not None and (not h[0].y > f[i, 1] + .003 or s.sd[s.S[h[2]]].min() > 3): f[i] = h[0]; acha[i] = True
    k = np.isfinite(f[:, 0]); d = np.full(q.u.size, -20.); d[k] = s.dist(f[k] - s.C); d[~acha & (q.v.ravel() < -72)] = 8; d = q.le(d.reshape(q.u.shape), M.u, M.v); d = np.where((np.abs(M.u) > 74) | (M.v > -24), np.where(M.v < -72, 8, -20), d); dj = suave(-112, -100, M.v) * suave(30, 26, np.abs(M.u)); d = np.where(M.v < -90, np.maximum(d, 5) * (1 - dj) + ant * dj, np.where(np.abs(M.u) < 28, ant, d))
    # a pele por baixo da pintura de antes: o que está em volta, espalhado
    r = 6; red = lambda a: a[::r, ::r]; antes = red((ant > -5.5) & (np.abs(M.u) < 78)); pu, _ = borra_so(red(C), ~antes * 1., 2.); lg = red(C) * (~antes)[..., None]; pele = red(C).copy()
    for sg in (2, 5, 12, 25): b, w = borra_so(red(C), ~antes * 1., sg); pele = np.where((antes & (w > .02))[..., None], b, pele); antes = antes & ~(w > .02)
    pele = np.where(antes[..., None], np.median(red(C)[~antes], 0), pele); mm = MF.Mapa(M.p * r, M.u0, M.u0 + pele.shape[1] * M.p * r, M.v0, M.v0 + pele.shape[0] * M.p * r); pele = mm.le(pele, M.u, M.v); era = suave(-5.2, -3.4, ant)[..., None] * (np.abs(M.u) < 80)[..., None]
    zona = (np.abs(M.u) > 26)[..., None]; base = np.where(zona, C * (1 - era) + pele * era, C); a = np.abs(M.u); tudo = (slice(None), slice(None))
    fi = FP.fios(M, tudo, 21, 90, 3.0, .24); mv = suave(-66, -60, M.v) * suave(34, 26, a); fb = np.where(M.u >= 0, FP.fios(M, tudo, 23, -38, 3.0, .24), FP.fios(M, tudo, 23, 218, 3.0, .24)); fi = fi * (1 - mv) + fb * mv
    m = suave(-1.1, .1, d + .22 * fi)[..., None]; tom = cor * (1 + .036 * fi - .13 * suave(4.5, 0, d) - .05 * suave(-100, -135, M.v))[..., None]
    # a bochecha junto da costeleta trazia da pintura antiga um remendo escuro de borda reta: vai para o tom da própria bochecha, na mesma altura
    al = np.arange(-62, 40, 2.); s.tons = al, np.stack([np.median(pele[(np.abs(np.abs(M.u) - 36) < 5) & (np.abs(M.v - v0) < 3)], 0) for v0 in al]); liso = np.stack([np.interp(M.v, al, s.tons[1][:, k]) for k in range(3)], -1); w = (.92 * suave(40, 50, a) * suave(-26, -13, d) * suave(6, -8, M.v))[..., None]; base = base * (1 - w) + liso * w; novo = base * (1 - m) + tom * m; fica = np.maximum(suave(24, 32, a), suave(-100, -112, M.v))[..., None]; C = C * (1 - fica) + novo * fica; px[:, W - LADO:, :3] = np.clip(C, 0, 1)
    # os pedaços do lado: cada triângulo que não olha para a frente vai para o seu, dobrado sobre a metade esquerda
    X, S = s.X, s.S; n = np.cross(X[S[:, 1]] - X[S[:, 0]], X[S[:, 2]] - X[S[:, 0]]); n /= np.linalg.norm(n, axis=1)[:, None] + 1e-15; c = X[S].mean(1); u = (X[:, 0] - s.meio) * 1000; v = (X[:, 2] - s.oz) * 1000; ae = angulos(s.D); fa = angulos(s.D[S].mean(1))
    de_fr = (np.abs(fa[:, 0]) < 31) & (fa[:, 1] < 10) & (fa[:, 1] > -37); topo = ~de_fr & ((fa[:, 1] > 51) | (fa[:, 1] > 41) & (np.abs(fa[:, 0]) < 49)); tras = ~de_fr & ~topo & (np.abs(fa[:, 0]) > 78); nuca_ = tras & (fa[:, 1] < 6); alta = tras & ~nuca_; lado = ~de_fr & ~tras & ~topo; U = np.zeros((len(S), 3, 2)); U[de_fr] = np.stack([.5 + .5 * (u - M.u0) * RES / LADO, (v - M.v0) * RES / LADO], 1)[S[de_fr]]
    for quem, centro, x0, y0, cw, ch, dobra in ((lado, (52, -6), W - LADO + 14, 40, 322, 1020, True), (topo, (90, 88), W - 336, 40, 322, 495, True), (alta, (180, 24), W - LADO + 14, 1110, 368, 922, False), (nuca_, (180, -10), W - 370, 652, 356, 1382, False)):
        Ds = np.column_stack([np.abs(s.D[:, 0]), s.D[:, 1:]]) if dobra else s.D
        eixo = rumo([centro])[0]; e1 = np.cross((0, 0, 1), eixo); e1 /= np.linalg.norm(e1); e2 = np.cross(eixo, e1); idx = np.unique(S[quem]); an = np.arccos(np.clip(Ds[idx] @ eixo, -1, 1)); t = np.stack([Ds[idx] @ e1, Ds[idx] @ e2], 1); t = t / (np.linalg.norm(t, axis=1)[:, None] + 1e-12) * an[:, None] * 92
        best = min(np.radians(np.arange(-90, 90, 3)), key=lambda g: np.ptp(t @ (np.cos(g), np.sin(g)))); R = np.array([[np.cos(best), np.sin(best)], [-np.sin(best), np.cos(best)]]); t = t @ R.T; esc = min(cw / np.ptp(t[:, 0]), ch / np.ptp(t[:, 1]), 6.); t = (t - t.min(0)) * esc + (x0, y0); print('[justino] pedaço', centro, 'px/mm', round(esc, 2), 'px', np.ptp(t, axis=0).round(), 'giro', round(np.degrees(best)))
        mp = np.zeros((len(X), 2)); mp[idx] = t; U[quem] = mp[S[quem]] / (W, H); dono = np.full((H, W), 9.)
        for f in np.where(quem)[0]:
            r = texeis(mp[S[f]], 10.)        # margem larga: as malhas de longe e os níveis menores da textura passam da borda
            if r is None: continue
            yy, xx, B, al = r; k = al < dono[yy, xx]; yy, xx, B, al = yy[k], xx[k], B[k], al[k]; dono[yy, xx] = al
            for k, v in zip('yxDPsak', (yy, xx, B @ Ds[S[f]], B @ X[S[f]], B @ s.sl[S[f]], al, B @ s.sk[S[f]])): XO.setdefault(k, []).append(v)
    y, x, D, Q, sd, al, sk = (np.concatenate(XO[k]) for k in 'yxDPsak'); XO.clear(); ord_ = np.argsort(-al, kind='stable'); y, x, D, Q, dl, sk = y[ord_], x[ord_], D[ord_], Q[ord_], sd[ord_], sk[ord_]; D = D / np.linalg.norm(D, axis=1)[:, None]; ae = angulos(D); sd = s.dente(D, dl); du = s.onde(D)[0]; cob = s.cobre(D, sd, du)
    ac, ln = np.radians(ae[:, 0]) * 88 * (.70 + .30 * np.exp(-((ae[:, 1] - 8) / 46) ** 2)), np.radians(ae[:, 1]) * 90
    um = (slice(None), slice(None)); nuca = suave(84, 108, np.abs(ae[:, 0])); at = np.radians(180 - np.abs(ae[:, 0])) * 88
    def fio(*a):
        class M1: u, v = ac[None], ln[None]
        class M2: u, v = at[None], ln[None]
        return (FP.fios(M1, um, *a)[0] * (1 - nuca) + FP.fios(M2, um, *a)[0] * nuca) / np.sqrt((1 - nuca) ** 2 + nuca ** 2)
    fino, grosso, larga = fio(21, 90, 3.4, .30), fio(31, 90, 9., 1.1), fio(37, 90, 26., 7.)
    m = suave(.28, .72, cob + .15 * fino + .10 * grosso + .12 * larga * suave(1.3, .7, cob))[:, None]; tom = cor * s.fios_tom(D, sd, cob, fino, grosso, larga)[:, None]
    # junto da pintura de frente, a cor dela: a emenda não se vê
    uu, vv = np.abs(Q[:, 0] - s.meio) * 1000, (Q[:, 2] - s.oz) * 1000; fr = np.clip(M.le(px[:, W - LADO:, :3], uu, vv), 0, 1); w = (suave(39, 31, np.abs(ae[:, 0])) * suave(-46, -37, ae[:, 1]) * suave(14, 8, ae[:, 1]))[:, None]
    cl = sk * (1 - m) + tom * m; px[y, x, :3] = np.clip(cl * (1 - w) + fr * w, 0, 1); px[y, x, 3] = 1
    # em volta de cada pedaço, bem além da margem, a cor da própria beira: de longe os níveis menores da textura e as bordas dos triângulos
    # liam a barba do vizinho, e a testa ganhava pontos claros de um pixel
    feito = np.zeros((H, W), bool); feito[y, x] = True
    for a, b, c, d in ((0, 1100, W - LADO, W - LADO + 372), (0, 590, W - 372, W), (1084, H, W - LADO, W - LADO + 400), (610, H, W - 400, W)):
        q = px[a:b, c:d, :3].astype(float); m_ = feito[a:b, c:d]; falta = ~m_; cheio = q.copy()
        for sg in (2, 6, 14): z, w_ = borra_so(q, m_ * 1., sg); k_ = falta & (w_ > .004); cheio[k_] = z[k_]; falta &= ~k_
        px[a:b, c:d, :3] = np.clip(cheio, 0, 1)
    return U


XO = {}

# Meio da linha entre os lábios, no eixo da Unity: por aí passa o cabo da peça que ele leva à boca.
BOCA = [.0033, 1.5097, .1124]
