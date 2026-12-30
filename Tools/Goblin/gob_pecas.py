"""Peças do goblin: olhos, dentes, capacete de ouriço de castanha, crina, ombreira de pinha, capa de folhas, cinto,
saiote, bolsa, faixas, garras e ferrugem lunar. Tudo em numpy; +X = esquerda do goblin, frente = -Y."""
import math
import numpy as np
import gob_sdf as G
from gob_sdf import V, unit, HEAD

ID = dict(pele=0, olho=1, dente=3, ourico=4, crina=5, pinha=6, folha=7, cipo=8, pano=9, linho=10, couro=11,
          garra=12, ferrugem=13, broto=14, lingua=15)
rng = np.random.RandomState(7)
M = np.array([-1., 1., 1.])
UP = V(0, 0, 1)


def lado(k):
    return k[:-2] + '_D' if k.endswith('_E') else k[:-2] + '_E' if k.endswith('_D') else k


class Peca:
    """v, f, material, pesos por osso; a/b = coordenada local (ao longo, através) usada na pintura."""
    def __init__(s, v, f, idn, w, a=None, b=None, seed=0.):
        s.v = np.asarray(v, float); s.f = [list(x) for x in f]; s.id = ID[idn]; n = len(s.v)
        s.w = {k: (np.full(n, x) if np.isscalar(x) else np.asarray(x, float)) for k, x in w.items()}
        s.a = np.zeros(n) if a is None else np.asarray(a, float)
        s.b = np.zeros(n) if b is None else np.asarray(b, float)
        s.seed = np.full(n, float(seed))

    def espelho(s):
        o = Peca.__new__(Peca); o.v = s.v * M; o.f = [x[::-1] for x in s.f]; o.id = s.id
        o.a, o.b, o.seed = s.a, -s.b, s.seed.copy(); o.w = {lado(k): x for k, x in s.w.items()}
        return o


def loft(rings, caps=True):
    """rings (R,S,3) -> malha em volta de S, com tampas."""
    R, S = rings.shape[:2]; v = list(rings.reshape(-1, 3)); f = []
    for i in range(R - 1):
        for j in range(S):
            k = (j + 1) % S; f.append([i * S + j, i * S + k, (i + 1) * S + k, (i + 1) * S + j])
    if caps:
        c0 = len(v); v.append(rings[0].mean(0)); c1 = len(v); v.append(rings[-1].mean(0))
        for j in range(S):
            k = (j + 1) % S; f.append([c0, k, j]); f.append([c1, (R - 1) * S + j, (R - 1) * S + k])
    return np.array(v), f


def orient(v, f):
    """Faces de uma malha fechada para fora (volume com sinal)."""
    vol = 0.
    for x in f:
        for i in range(1, len(x) - 1): vol += np.dot(v[x[0]], np.cross(v[x[i]], v[x[i + 1]]))
    return f if vol > 0 else [x[::-1] for x in f]


def virar(v, f, i, fora):
    """Inverte tudo se a face i não aponta para 'fora'."""
    x = f[i]; n = np.cross(v[x[1]] - v[x[0]], v[x[2]] - v[x[0]])
    return f if n @ fora > 0 else [y[::-1] for y in f]


def perp(path):
    d = unit(path[-1] - path[0]); return unit(np.cross(d, UP if abs(d[2]) < .8 else V(0, 1, 0)))


def lamina(path, side, W, T, idn, w, seed=0., S=6, vinco=0.):
    """Folha, mecha, escama, dente: seção em amêndoa ao longo de um caminho."""
    path = np.asarray(path, float); R = len(path); t = np.linspace(0, 1, R); tan = np.gradient(path, axis=0)
    W = np.broadcast_to(W, R); T = np.broadcast_to(T, R); side = np.broadcast_to(side, (R, 3)); rings = []; B = []
    an = np.arange(S) / S * 2 * np.pi; c, q = np.cos(an), np.sin(an)
    for i in range(R):
        d = unit(tan[i]); s = unit(side[i] - d * (side[i] @ d)); n = np.cross(d, s)
        rings.append(path[i] + np.outer(c, s) * W[i] + np.outer(q * T[i] - vinco * np.abs(c) * W[i], n)); B.append(c)
    v, f = loft(np.array(rings)); a = np.concatenate([np.repeat(t, S), [0, 1]]); b = np.concatenate(B + [[0, 0]])
    w = {k: (x if np.isscalar(x) else np.concatenate([np.repeat(x, S), [x[0], x[-1]]])) for k, x in w.items()}
    return Peca(v, orient(v, f), idn, w, a, b, seed)


def tubo(path, r, idn, w, seed=0., S=6, fechado=False):
    path = np.asarray(path, float); n = len(path)
    if not fechado: return lamina(path, perp(path), r, r, idn, w, seed, S)
    tan = np.roll(path, -1, 0) - np.roll(path, 1, 0); r = np.broadcast_to(r, n); rings = []
    an = np.arange(S) / S * 2 * np.pi
    for i in range(n):
        d = unit(tan[i]); s = unit(np.cross(d, UP)); q = np.cross(s, d)
        rings.append(path[i] + r[i] * (np.outer(np.cos(an), s) + np.outer(np.sin(an), q)))
    v = np.array(rings).reshape(-1, 3); f = []
    for i in range(n):
        for j in range(S):
            k = (j + 1) % S; m = (i + 1) % n; f.append([i * S + j, i * S + k, m * S + k, m * S + j])
    f = virar(v, f, 0, v[f[0]].mean(0) - (path[0] + path[1]) / 2)
    return Peca(v, f, idn, {k: (x if np.isscalar(x) else np.repeat(x, S)) for k, x in w.items()},
                np.repeat(np.arange(n) / n, S), np.tile(np.arange(S) / S * 2 - 1, n), seed)


def sair(f, o, d, r0=0., r1=.5, n=160):
    """Distância da última saída da superfície f ao longo de d a partir de o (procura de fora para dentro)."""
    t = np.linspace(r1, r0, n); s = f(o + np.outer(t, d))
    if not (s < 0).any(): return 0.
    i = int(np.argmax(s < 0)); a, b = t[i], t[max(i - 1, 0)]
    for _ in range(3):  # três cortes em 24 partes: o mesmo ponto da bisseção, em três contas
        t = np.linspace(a, b, 25); q = f(o + np.outer(t, d)) < 0; i = int(np.nonzero(q)[0][-1]) if q.any() else 0; a, b = t[i], t[min(i + 1, 24)]
    return (a + b) / 2


def sym(f):
    def g(P):
        p = P.copy(); p[:, 0] = np.abs(p[:, 0]); return f(p)
    return g


so_torso = sym(G.torso)
tronco = sym(lambda p: G.smin(G.torso(p), G.ell(p, G.SHOULDER, V(.052, .050, .050)), .035))
cabeca = sym(G.head)
rosto = sym(lambda p: G.head(p, False))  # sem o corte da boca
pernas = sym(lambda p: G.smin(G.torso(p), G.limbs(p)[1], .03))
bracos = sym(lambda p: G.limbs(p)[0])


def ruido(x, s=0): return math.sin(x * 2.1 + s) * .5 + math.sin(x * 5.3 + s * 1.7) * .3 + math.sin(x * 11.7 + s * 2.3) * .2


CAP_UP = unit(V(.15, .20, 1)); CAP_C = HEAD + V(.004, .026, .062)


def olhos(P):
    n = 24; an = np.arange(n) / n * 2 * np.pi
    for s in (1, -1):
        c = G.EYE * V(s, 1, 1); R = []
        for i in range(1, 15):
            p = np.pi * i / 15
            R.append(c + G.EYE_R * np.stack([np.sin(p) * np.cos(an), -np.full(n, np.cos(p)), np.sin(p) * np.sin(an)], 1))
        v, f = loft(np.array(R)); v[-2] = c + V(0, -G.EYE_R, 0); v[-1] = c + V(0, G.EYE_R, 0)
        P.append(Peca(v, orient(v, f), 'olho', {'olho_E' if s > 0 else 'olho_D': 1.}, seed=s))

    def palpebra(e0, e1, osso, rr):
        """Casca sobre o olho; a borda superior desce perto do nariz (olhar bravo)."""
        az = np.radians(np.linspace(-100, 100, 29)); rows = []
        for k, q in enumerate(np.concatenate([[0.], np.linspace(0, 1, 7)])):
            e = np.radians(e0(az) + (e1 - e0(az)) * q); r = G.EYE_R + .0006 if k == 0 else rr
            rows.append(G.EYE + r * np.stack([np.sin(az) * np.cos(e), -np.cos(az) * np.cos(e), np.sin(e)], 1))
        g = np.array(rows); a, b = g.shape[:2]; f = []
        for i in range(a - 1):
            for j in range(b - 1): f.append([i * b + j, i * b + j + 1, (i + 1) * b + j + 1, (i + 1) * b + j])
        v = g.reshape(-1, 3); m = 3 * (b - 1) + b // 2; f = virar(v, f, m, v[f[m][0]] - G.EYE)
        p = Peca(v, f, 'pele', {osso: 1.}, np.repeat(np.arange(a) / a, b), np.tile(az, a), .5); P.extend([p, p.espelho()])
    # as pálpebras se encontram nos dois cantos: de perfil não sobra globo à mostra
    def fecha(a): q = np.clip((a - .62) / .55, 0, 1) + np.clip((-a - .80) / .40, 0, 1); return q * q * (3 - 2 * q)
    palpebra(lambda a: (19 + 15 * np.sin(a)) * (1 - fecha(a)) + (2 + 4 * a) * fecha(a), 100, 'palpebra_E', G.EYE_R + .0062)
    palpebra(lambda a: (-33 + 5 * np.cos(a * 1.5)) * (1 - fecha(a)) + (4 + 4 * a) * fecha(a), -100, 'cabeca', G.EYE_R + .0046)


def lingua(P):
    z = HEAD[2] + G.mouth(0.)
    P.append(lamina([V(0, HEAD[1] - y, z + dz) for y, dz in ((.052, -.012), (.085, -.009), (.115, -.0085), (.135, -.011), (.146, -.014))], V(1, 0, 0),
                    [.034, .046, .046, .034, .006], [.006, .007, .007, .006, .002], 'lingua', {'mandibula': 1.}, 0., 10, .06))


def dentes(P):
    def em(x, dz):
        o = HEAD + V(x, 0, G.mouth(abs(x)) + dz); return o + V(0, -1, 0) * sair(rosto, o, V(0, -1, 0), .02, .35)
    for s in (1, -1):
        b = em(.066 * s, -.014) + V(0, .006, -.008); L = .046 if s > 0 else .038
        P.append(lamina([b, b + V(.002 * s, -.006, L * .35), b + V(.006 * s, -.010, L * .7), b + V(.010 * s, -.007, L)],
                        V(1, 0, 0), [.0105, .0105, .0075, .0008], [.0095, .0090, .006, .0008], 'dente', {'mandibula': 1.}, s, 7))
    for x, L, r, cima in ((-.094, .012, .0065, 1), (-.042, .016, .0085, 1), (-.016, .013, .0080, 1), (.013, .016, .0085, 1),
                          (.040, .012, .0080, 1), (.092, .014, .0065, 1), (-.034, .012, .0075, 0), (-.008, .010, .0070, 0), (.026, .013, .0075, 0)):
        s = -1 if cima else 1; b = em(x, -.015 * s) + V(0, .012, -.004 * s)
        P.append(lamina([b, b + V(0, 0, s * L * .55), b + V(0, .001, s * L)], V(1, 0, 0), [r, r * .95, r * .30],
                        [r * .7, r * .6, r * .2], 'dente', {'cabeca' if cima else 'mandibula': 1.}, x * 9, 6))


def capacete(P):
    n = 72; x = unit(np.cross(V(0, 1, 0), CAP_UP)); y = np.cross(CAP_UP, x); an = np.arange(n) / n * 2 * np.pi

    def borda(t):  # lascas, uma rachadura em V e uma falha
        t = (t + np.pi) % (2 * np.pi) - np.pi
        return (.006 * ruido(t * 3, 1.) + .060 * max(0, 1 - abs(t + 1.05) / .13) + .020 * max(0, 1 - abs(t - 2.2) / .28)
                + .012 * max(0, 1 - abs(t + .35) / .10))
    rec = np.array([borda(t) for t in an])

    def anel(phi, r, h, lasca, extra=0.):
        q = []
        for j, t in enumerate(an):
            ph = phi - rec[j] * lasca / .17; rr = r * (1 + .012 * ruido(t * 4, 3 + phi * 2) + .011 * (1 if j % 3 else -1) * min(1, math.sin(ph) * 1.3)) * math.sin(ph) + extra
            q.append(CAP_C + x * rr * math.cos(t) + y * rr * math.sin(t) + CAP_UP * h * math.cos(ph))
        return np.array(q)
    fi = np.linspace(math.radians(96), math.radians(13), 9); rows = []; A = []
    for k, p in enumerate(fi):
        rows.append(anel(p, .193, .168, max(0, 1 - k / 5.), [.007, .009, .003][k] if k < 3 else 0)); A.append(k / 12)
    rows.append(anel(math.radians(10), .193, .176, 0)); A.append(.80)
    rows.append(anel(math.radians(8), .165, .160, 0)); A.append(.95)
    top = len(rows); rows += [anel(fi[0], .180, .155, 1.), anel(fi[2], .176, .155, .6)]
    v = np.vstack(rows + [CAP_C + CAP_UP * .158]); f = []; b0 = top * n; t0 = (top - 1) * n; c = len(v) - 1
    for i in range(top - 1):
        for j in range(n): k = (j + 1) % n; f.append([i * n + j, i * n + k, (i + 1) * n + k, (i + 1) * n + j])
    for j in range(n):
        k = (j + 1) % n; f += [[b0 + j, b0 + k, k, j], [b0 + n + j, b0 + n + k, b0 + k, b0 + j], [t0 + j, t0 + k, c]]
    f = virar(v, f, 4 * n, v[f[4 * n][0]] - CAP_C)
    a = np.concatenate([np.repeat(A + [1.2, 1.3], n), [1.]]); b = np.concatenate([np.tile(an, top + 2), [0.]])
    P.append(Peca(v, f, 'ourico', {'cabeca': 1.}, a, b, 1))
    # broto da castanheira saindo pela boca do ouriço
    o = CAP_C + CAP_UP * .158; tip = o + CAP_UP * .072 + V(.010, .006, 0); ws = np.array([0., .7, 1., 1.])
    P.append(tubo([o, o + CAP_UP * .026 + V(-.004, 0, 0), o + CAP_UP * .052, tip], [.0075, .0060, .0050, .0040], 'broto',
                  {'broto': ws, 'cabeca': 1 - ws}, 3.))
    for d, L, sd in ((V(.95, -.25, .35), .108, 1.), (V(-.85, .20, .60), .088, 2.), (V(.1, -.5, 1.), .040, 4.)):
        d = unit(d); t = np.linspace(0, 1, 7)
        pth = tip - CAP_UP * .004 + np.outer(t * L, d) + np.outer(np.sin(t * 2.6) * .020 - t * t * .034, UP)
        P.append(lamina(pth, np.cross(d, UP), L * np.array([.03, .17, .25, .26, .20, .10, .01]), .0022, 'broto', {'broto': 1.}, sd, 6, .25))
    # tira de cipó sob o queixo
    pts = []
    for t in np.linspace(-1.42, 1.42, 35):
        d = unit(V(math.sin(t * math.pi * .5), -.10, -math.cos(t * math.pi * .5))); o = HEAD + V(0, -.010, .040)
        pts.append(o + d * (sair(cabeca, o, d, .02, .35) + .0035))
    z = np.array(pts); jaw = np.clip((HEAD[2] - .10 - z[:, 2]) / .05, 0, 1)
    P.append(tubo(z, .0058, 'cipo', {'cabeca': 1 - jaw, 'mandibula': jaw}, 4.))


def crina(P):
    for r, (z0, L0, out) in enumerate(((.010, .120, .030), (-.050, .115, .022), (-.095, .085, .012))):
        m = 24 - r * 7
        for i in range(m):
            t = (i / (m - 1) * 2 - 1) * (1.28 - r * .28) + rng.uniform(-.05, .05); d = V(math.sin(t), math.cos(t), 0); lat = np.cross(d, UP)
            o = HEAD + V(0, .02, z0); b = o + d * (sair(cabeca, o, d, .02, .35) - .010)
            L = L0 * rng.uniform(.80, 1.25) * (1 - .25 * abs(t) / 1.3); s = np.linspace(0, 1, 6); sw = rng.uniform(-.25, .25)
            pth = b + np.outer(np.sin(s * 1.9) * (out + .012), d) - np.outer(s ** 1.25 * L, UP) + np.outer(s * s * L * sw, lat)
            w = rng.uniform(.018, .026); hang = np.clip(s * 1.3 - .35, 0, 1) * .55
            P.append(lamina(pth, lat, w * np.array([.75, 1, .95, .75, .45, .04]), w * .42 * np.array([.8, 1, 1, .8, .5, .05]),
                            'crina', {'cabeca': 1 - hang, 'pescoco': hang}, rng.rand() * 9, 6))


def ombreira(P):
    c = G.SHOULDER + V(-.004, 0, -.004); ax = unit(V(.72, -.05, .70)); x = unit(np.cross(V(0, 1, 0), ax)); y = np.cross(ax, x)
    W = {'ombro_E': 1.}

    def dirp(th, ph): return ax * math.cos(th) + (x * math.cos(ph) + y * math.sin(ph)) * math.sin(th)
    for th0, th1, m, r, w, of in ((64, 108, 9, .062, .0330, 0.), (36, 82, 7, .071, .0345, .4), (10, 54, 5, .080, .0320, .1)):
        for i in range(m):
            ph = (i + of) / m * 2 * math.pi + rng.uniform(-.06, .06)
            pth = [c + dirp(math.radians(th0 + (th1 - th0) * q), ph) * (r + .004 + .018 * q ** 2.2) for q in np.linspace(0, 1, 5)]
            sd = unit(np.cross(dirp(math.radians(th0 + 30), ph), ax)); k = rng.uniform(.92, 1.1)
            P.append(lamina(pth, sd, w * k * np.array([.7, 1, 1.05, .78, .05]), [.005, .007, .0075, .006, .001], 'pinha', W, rng.rand() * 9, 6, .18))
    P.append(lamina([c + ax * .078, c + ax * .094, c + ax * .110], x, [.020, .016, .002], [.020, .016, .002], 'pinha', W, 5., 7))


def capa(P):
    al = lambda p: G.smin(tronco(p), bracos(p), .02)

    def solta(q, m):
        for _ in range(3): q = q + G.grad(al, q, .004) * np.clip(m - al(q), 0, .03)[:, None]
        return q
    for k, (z0, L0, m, ab) in enumerate(((.742, .215, 12, 1.00), (.788, .175, 13, 1.15), (.826, .135, 14, 1.40), (.852, .085, 17, 2.40))):
        for i in range(m):
            t = (i / (m - 1) * 2 - 1) * ab + rng.uniform(-.06, .06); d = V(math.sin(t), math.cos(t), 0); lat = np.cross(d, UP); o = V(0, .012, z0)
            b = o + d * (sair(tronco, o, d, .02, .32) + .004 + .003 * k)
            L = L0 * rng.uniform(.82, 1.18) * (1 - .30 * abs(t) / ab); s = np.linspace(0, 1, 7)
            pth = b + np.outer(s * (.020 + .004 * k) + .010 * np.sin(s * 3), d) - np.outer(s * L, UP) + np.outer(s * s * rng.uniform(-.02, .02), lat)
            pth = solta(pth, .008 + .004 * k); pth[-1] += d * .010
            w = L * rng.uniform(.17, .23) + .006; h = np.clip((.80 - pth[:, 2]) / .16, 0, 1) * np.clip(math.cos(t) + .2, 0, 1)
            e = abs(np.clip(t / .9, -1, 1)); cl = np.clip((abs(t) - .9) / .8, 0, 1) * .45; L_ = '_E' if t > 0 else '_D'
            W = {'torax': (1 - h) * (1 - cl), 'clavicula' + L_: (1 - h) * cl, 'capa_M': h * (1 - e), 'capa' + L_: h * e}
            P.append(lamina(pth, lat, w * np.array([.35, .85, 1.05, 1., .78, .42, .02]), .0030, 'folha', W, rng.rand() * 9 + (20 if k == 3 else 0), 6, .22))
    tras = V(0, -1, 0)
    for dz, dr in ((0, 0), (-.014, .003)):  # laço de cipó no peito
        pts = []
        for x in np.linspace(-1, 1, 19):
            o = V(x * .118, 0, .828 - .055 * (1 - x * x) + dz); pts.append(o + tras * (sair(tronco, o, tras, 0, .3) + .005 + dr))
        P.append(tubo(pts, .0060, 'cipo', {'torax': 1.}, 2. + dz))
    o = V(0, 0, .764); c = o + tras * (sair(tronco, o, tras, 0, .3) + .010)
    P.append(lamina([c + V(0, -.002, .026), c + V(0, -.006, .016), c + V(0, -.008, 0), c + V(0, -.006, -.016), c + V(0, -.002, -.026)],
                    V(1, 0, 0), [.003, .015, .019, .015, .003], [.003, .010, .012, .010, .003], 'ourico', {'torax': 1.}, 8., 8))


def cintura(P):
    an = np.arange(60) / 60 * 2 * np.pi

    def raio(t, z, f): return sair(f, V(0, .004, z), V(math.sin(t), -math.cos(t), 0), .02, .32)
    r0 = np.array([raio(t, .520, so_torso) for t in an])
    for ph in (0, math.pi):
        pts = []
        for t, r in zip(an, r0):
            q = r + .013 + .0055 * math.cos(9 * t + ph); pts.append(V(math.sin(t) * q, .004 - math.cos(t) * q, .520 + .0085 * math.sin(9 * t + ph)))
        P.append(tubo(pts, .0088, 'cipo', {'quadril': 1.}, 1. + ph, 6, True))

    def pano(t0, t1, comp, dr, seed, m=15, nz=7):
        ts = np.linspace(t0, t1, m); hem = []; g = []
        for j in range(m):
            e = abs(j / (m - 1) * 2 - 1)
            hem.append(comp * (1 - .20 * e ** 3) + .016 * ruido(j * .9, seed) - (.026 if (j * 7 + int(seed * 3)) % 5 == 0 else 0))
        for i in range(nz):
            s = i / (nz - 1); row = []
            for j, t in enumerate(ts):
                z = .528 - s * hem[j]; rr = max(raio(t + q, max(z, .40), pernas) for q in (-.25, 0, .25))
                r = max(rr, r0[int(round(t / (2 * np.pi) * 60)) % 60] * (1 - .15 * s)) + .007 + dr + .010 * s + .005 * s * math.sin(t * 11 + seed)
                row.append(V(math.sin(t) * r, .004 - math.cos(t) * r, z))
            g.append(row)
        g = np.array(g); nn = g - V(0, .004, 0); nn[..., 2] = 0; nn /= np.linalg.norm(nn, axis=2, keepdims=True)
        v = np.concatenate([g.reshape(-1, 3), (g - nn * .0045).reshape(-1, 3)]); N = nz * m; f = []
        for i in range(nz - 1):
            for j in range(m - 1):
                q = [i * m + j, i * m + j + 1, (i + 1) * m + j + 1, (i + 1) * m + j]; f += [q, [N + x for x in q[::-1]]]
        bd = (list(range(m)) + [i * m + m - 1 for i in range(1, nz)] + [(nz - 1) * m + j for j in range(m - 2, -1, -1)]
              + [i * m for i in range(nz - 2, 0, -1)])
        for i, a in enumerate(bd): b = bd[(i + 1) % len(bd)]; f.append([b, a, N + a, N + b])
        k = 2 * (m // 2); f = virar(v, f, k, v[f[k][0]] * V(1, 1, 0))
        s = np.tile(np.repeat(np.linspace(0, 1, nz), m), 2); leg = s ** .8 * .62; le = np.clip(.5 + v[:, 0] / .11, 0, 1)
        P.append(Peca(v, f, 'pano', {'quadril': 1 - leg, 'coxa_E': leg * le, 'coxa_D': leg * (1 - le)}, s,
                      np.tile(np.linspace(-1, 1, m), nz * 2), seed))
    pano(.95, 2.45, .120, .000, 1.); pano(-2.45, -.95, .130, .000, 2.); pano(2.2, 4.08, .165, .004, 3.); pano(-.78, .78, .185, .004, 4.)
    # bolsa no lado direito, com aba e botão de semente
    t = -1.42; r = raio(t, .50, so_torso) + .046; o = V(math.sin(t), -math.cos(t), 0); c = V(0, .004, .462) + o * r; sd = np.cross(o, UP); R = []
    sg = lambda x, e: np.sign(x) * np.abs(x) ** e; a = np.arange(14) / 14 * 2 * np.pi
    for p in np.linspace(.12, np.pi - .12, 9):
        k = math.sin(p) ** .55; R.append(c + np.outer(sg(np.cos(a), .6) * k * .050, sd) + np.outer(sg(np.sin(a), .6) * k * .030, o) + UP * sg(math.cos(p), .7) * .052)
    v, f = loft(np.array(R)); w = {'quadril': .75, 'coxa_D': .25}
    P.append(Peca(v, orient(v, f), 'couro', w, (v[:, 2] - c[2]) / .104 + .5, (v - c) @ sd / .05, 1))
    pth = [c + UP * .050 - o * .016, c + UP * .060 + o * .012, c + UP * .044 + o * .034, c + UP * .014 + o * .037, c - UP * .012 + o * .037]
    P.append(lamina(pth, sd, [.050, .054, .055, .048, .018], .0048, 'couro', w, 3., 8)); q = c - UP * .004 + o * .041
    P.append(lamina([q - o * .004, q + o * .003, q + o * .008], sd, [.011, .012, .004], [.011, .012, .004], 'ourico', w, 8., 8))


def faixas(P):
    def volta(a, b, t, f, tilt, w, half, seed, r1=.10):
        d = unit(b - a); c = a + (b - a) * t; x = perp(np.array([a, b])); y = np.cross(d, x); n = 18; rows = []
        for q, rr in ((-1, .0004), (-.8, .0042), (.8, .0046), (1, .0006)):
            ring = []
            for i in range(n):
                an = i / n * 2 * np.pi; e = x * math.cos(an) + y * math.sin(an); o = c + d * (q * half + tilt * math.sin(an + seed))
                ring.append(o + e * (sair(f, o, e, .0, r1) + rr))
            rows.append(ring)
        v, fc = loft(np.array(rows), False); fc = virar(v, fc, n + 2, v[fc[n + 2][0]] - c)
        P.append(Peca(v, fc, 'linho', w, np.repeat([0, .1, .9, 1.], n), np.tile(np.arange(n) / n * 2 - 1, 4), seed))
    br = lambda p: G.limbs(p)[0]; pr = lambda p: G.limbs(p)[1]
    for i, t in enumerate(np.linspace(.42, .97, 6)): volta(G.ELBOW, G.WRIST, t, br, .008 * (-1) ** i, {'antebraco_E': 1.}, .0125, i * 1.3)
    q = G.ELBOW + (G.WRIST - G.ELBOW) * .42 + V(.010, .034, 0)
    P.append(lamina([q, q + V(.012, .014, -.018), q + V(.014, .020, -.046), q + V(.026, .022, -.072)], V(.6, -.3, .5),
                    [.009, .010, .010, .008], .0018, 'linho', {'antebraco_E': 1.}, 4.))
    base = len(P)
    for i, t in enumerate(np.linspace(.34, .86, 6)): volta(G.KNEE, G.ANKLE, t, pr, .008 * (-1) ** i, {'canela_E': 1.}, .0125, i * 1.7, .046 if t < .7 else .040)
    P.extend([p.espelho() for p in P[base:]])


def garras(P):
    base = len(P); pontas = ('polegar2', 'dedo1b', 'dedo2b', 'dedo3b')
    for i in range(4):
        _, _, c, e = G.finger_chain(i); d = unit(e - c); n = unit(np.cross(d, G.HF)) if i == 0 else -unit(G.HN - d * (G.HN @ d)); r = .0105 if i else .0115
        o = e - d * .004 + n * .004
        P.append(lamina([o - d * .006 + n * .004, o + d * .010 + n * .0035, o + d * .024, o + d * .034 - n * .006], np.cross(d, n),
                        [r * .8, r, r * .7, .0008], [.004, .0065, .0050, .0008], 'garra', {pontas[i] + '_E': 1.}, i, 7))
    for i, t in enumerate(G.TOES):
        o = t + V(0, -.016, .008)
        P.append(lamina([o + V(0, .006, .008), o + V(0, -.008, .008), o + V(0, -.020, .000), o + V(0, -.029, -.012)], V(1, 0, 0),
                        [.009, .012, .009, .001], [.004, .007, .006, .001], 'garra', {'dedosp_E': 1.}, i + 5, 7))
    P.extend([p.espelho() for p in P[base:]])


def ferrugem(P):
    f = lambda p: G.limbs(p)[0]; a, b = G.ELBOW, G.WRIST; d = unit(b - a); x = perp(np.array([a, b])); y = np.cross(d, x)
    for t, an, L, r in ((.18, 2.2, .034, .012), (.32, 2.9, .052, .015), (.40, 1.9, .030, .011), (.52, 2.5, .058, .016),
                        (.60, 3.2, .034, .012), (.72, 2.3, .044, .013), (.86, 2.8, .030, .010), (.46, 3.6, .026, .010)):
        o = a + (b - a) * t; e = x * math.cos(an) + y * math.sin(an); s = o + e * (sair(f, o, e, 0, .1) - .006); g = unit(e - d * .55)
        P.append(lamina([s, s + g * L * .45, s + g * L * .78, s + g * L], d, [r, r * .95, r * .6, .0015], [r * .8, r * .75, r * .45, .001],
                        'ferrugem', {'antebraco_E': 1.}, t * 9, 5).espelho())


def todas():
    P = []
    for f in (olhos, lingua, dentes, capacete, crina, ombreira, capa, cintura, faixas, garras, ferrugem): f(P)
    return P
