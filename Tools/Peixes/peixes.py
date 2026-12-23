"""Bichos do Lago Espelho: malha (perto e longe) e textura pintada de cada espécie, a partir das medidas do corpo.
Grava Resources/World/Peixes/<nome>.bytes e <nome>.png. Comprimento 1 do focinho (+Z) à ponta da cauda (-Z), dorso +Y.
Cor do vértice: R parte (0 corpo, 128 nadadeira par, 255 nadadeira do meio), G quanto a ponta balança.
Uso: python Tools/Peixes/peixes.py [nome...]"""
import os, sys, struct, numpy as np
from PIL import Image

SAIDA = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'World', 'Peixes')
W, H = 1024, 512
A = np.array
c = lambda r, g, b: np.array([r, g, b], float)
mix = lambda a, b, t: a + (b - a) * (t[..., None] if isinstance(t, np.ndarray) and t.ndim == 2 else t)
def passo(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def curva(pts, x):
    """Hermite pelas medidas, sem passar do ponto."""
    p = A(pts, float); X, Y = p[:, 0], p[:, 1]; d = np.diff(Y) / np.diff(X)
    m = np.zeros(len(X)); m[0], m[-1] = d[0], d[-1]
    for i in range(1, len(X) - 1):
        m[i] = 0 if d[i - 1] * d[i] <= 0 else 2 * d[i - 1] * d[i] / (d[i - 1] + d[i])
    x = np.clip(np.asarray(x, float), X[0], X[-1]); i = np.clip(np.searchsorted(X, x, 'right') - 1, 0, len(X) - 2)
    h = X[i + 1] - X[i]; t = (x - X[i]) / h
    return (2*t**3 - 3*t**2 + 1) * Y[i] + (t**3 - 2*t**2 + t) * h * m[i] + (3*t**2 - 2*t**3) * Y[i + 1] + (t**3 - t**2) * h * m[i + 1]
def ruido(x, y, s=0):
    i, j = np.floor(x).astype(int), np.floor(y).astype(int); fx, fy = x - i, y - j
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    def r(a, b):
        n = np.sin(a * 127.1 + b * 311.7 + s * 74.7) * 43758.5453; return n - np.floor(n)
    return (r(i, j) * (1 - fx) + r(i + 1, j) * fx) * (1 - fy) + (r(i, j + 1) * (1 - fx) + r(i + 1, j + 1) * fx) * fy
def escamas(s, v, n, m):
    """Fileiras de arcos abertos para a cauda: (linha 0..1, brilho dentro da escama 0..1, sorteio por escama)."""
    b = v * m; j = np.floor(b); t = b - j - .5; a = s * n + .5 * (j % 2) - 1.5 * t * t
    f = a - np.floor(a); sort = ruido(np.floor(a) * 7.3 + .5, j * 5.1 + .5, 3)
    return 1 - passo(.0, .26, f) * (1 - passo(.93, 1, f)), f, sort
def pintas(s, v, lista):
    """Manchas (s, v, raio em s, raio em v) de borda macia."""
    o = np.zeros_like(s)
    for a, b, ra, rb in lista: o = np.maximum(o, 1 - passo(.78, 1.08, np.hypot((s - a) / ra, (v - b) / rb)))
    return o

# ---------------------------------------------------------------- malha
class Malha:
    def __init__(m): m.p, m.uv, m.cor, m.t = [], [], [], []
    def v(m, p, uv, parte=0, peso=0):
        m.p.append(p); m.uv.append(uv); m.cor.append((parte, int(round(np.clip(peso, 0, 1) * 255)), 0, 255)); return len(m.p) - 1
    def grade(m, idx, fecha=False):
        n, k = len(idx), len(idx[0])
        for i in range(n - 1):
            for j in range(k if fecha else k - 1):
                a, b, d, e = idx[i][j], idx[i][(j + 1) % k], idx[i + 1][j], idx[i + 1][(j + 1) % k]
                m.t += [a, b, e, a, e, d]
    def normais(m):
        p, t = A(m.p), A(m.t).reshape(-1, 3); n = np.zeros_like(p)
        f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
        for k in range(3): np.add.at(n, t[:, k], f)
        return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    def bytes(m, normais=None):
        n = m.normais() if normais is None else normais
        assert len(m.p) < 65536
        return (struct.pack('<ii', len(m.p), len(m.t)) + A(m.p, '<f4').tobytes() + np.round(np.clip(n, -1, 1) * 127).astype('i1').tobytes()
                + A(m.uv, '<f4').tobytes() + A(m.cor, 'u1').tobytes() + A(m.t, '<u2').tobytes())

# Atlas: metade de baixo = corpo (u focinho-cauda, v ventre-dorso); de cima, oito células.
CELULA = dict(caudal=(0, 2), dorsal=(2, 2), anal=(4, 1), peitoral=(5, 1), pelvica=(6, 1), olho=(7, 1))
def cel(nome, a, b):
    i, n = CELULA[nome]; return ((i + (.03 + .94 * a) * n) / 8, .5 + (.02 + .96 * b) * .5)

def peixe(e, perto):
    m = Malha(); L = 1 + e['cauda'][0]; bl = 1 / L
    top, bot, lar = (lambda s: curva(e['cima'], s) * bl), (lambda s: curva(e['baixo'], s) * bl), (lambda s: curva(e['largo'], s) * bl)
    z = lambda s: .5 - s * bl
    # Um pouco abaixo do meio fica a maior largura.
    meio = lambda s: bot(s) + (top(s) - bot(s)) * e.get('meio', .5)
    def casca(s, phi, lado, solta=0.):
        cy, co, se = meio(s), max(0., np.cos(phi)) ** e.get('quadra', .85), np.sin(phi)
        return A([lado * (lar(s) + solta) * co, cy + ((top(s) - cy) if se > 0 else (cy - bot(s))) * se, z(s)])
    nS, nA = (30, 9) if perto else (9, 4)
    S = np.linspace(0, 1, nS) ** 1.25 * .999 + .001
    idx = []
    for s in S:
        linha = []
        for lado, faixa in ((1, range(nA + 1)), (-1, range(nA - 1, 0, -1))):
            for j in faixa:
                v = j / nA; linha.append(m.v(casca(s, (v - .5) * np.pi, lado), (np.clip(s, .004, .996), .5 * (.01 + .98 * v))))
        idx.append(linha)
    m.grade(idx, True)

    def nada(nome, bases, pontas, linhas, parte, cheio=1.):
        idx = []; k = len(bases)
        for r in range(linhas + 1):
            q = r / linhas; idx.append([])
            for i in range(k):
                p = bases[i] + (pontas[i] - bases[i]) * q
                idx[-1].append(m.v(p, cel(nome, i / (k - 1), q), parte, q * cheio))
        m.grade(idx)
    k = 1 if perto else .5
    # Cauda: raios em leque, com a forquilha de cada espécie.
    lc, alt, fork, redonda = e['cauda']; n = max(5, int(15 * k)) | 1; T = np.linspace(-1, 1, n)
    base = [A([0, meio(1) + t * (top(1) - bot(1)) * .5, z(.985)]) for t in T]
    tip = [A([0, meio(1) + np.sign(t) * abs(t) ** .9 * alt * bl, z(1 + lc * (1 - fork * (1 - abs(t) ** 1.25) - redonda * t * t))]) for t in T]
    nada('caudal', base, tip, 5 if perto else 2, 255)
    for nome in ('dorsal', 'dorsal2', 'anal'):
        if nome not in e: continue
        s0, s1, alturas, queda = e[nome]; n = max(4, int(12 * k)); lado = -1 if nome == 'anal' else 1
        base, tip = [], []
        for t in np.linspace(0, 1, n):
            s = s0 + (s1 - s0) * t; h = curva(alturas, t) * bl
            y = (top(s) if lado > 0 else bot(s)); y -= lado * .10 * (top(s) - bot(s))
            base.append(A([0, y, z(s)])); tip.append(A([0, y + lado * (h + .10 * (top(s) - bot(s))), z(s) - h * queda]))
        nada('dorsal' if nome != 'anal' else 'anal', base, tip, 3 if perto else 1, 255, .8)
    for nome in ('peitoral', 'pelvica'):
        if nome not in e: continue
        s, v, comp, corda, abre, cai = e[nome]
        for lado in (1, -1):
            b0 = casca(s, (v - .5) * np.pi, lado, -.004); n = 6 if perto else 3; base, tip = [], []
            for t in np.linspace(0, 1, n):
                b = b0 + A([-lado * .002, -corda * .5 * t, -corda * .5 * t]) * bl
                l = comp * bl * (1 - .55 * t ** 1.4)
                base.append(b); tip.append(b + A([lado * abre, -cai - .35 * t, -.85 + .1 * t]) * l)
            nada(nome, base, tip, 3 if perto else 1, 128)
    # Olho: uma calota encostada na cabeça.
    s, v, r = e['olho']; r *= bl; phi = (v - .5) * np.pi
    for lado in (1, -1):
        p = casca(s, phi, lado); d = 2e-2
        ta = casca(s + d, phi, lado) - casca(max(.002, s - d), phi, lado); tb = casca(s, phi + .1, lado) - casca(s, phi - .1, lado)
        n = np.cross(ta, tb); n /= np.linalg.norm(n); n = n if n[0] * lado > 0 else -n
        ta /= np.linalg.norm(ta); tb = np.cross(n, ta); tb = tb if tb[1] > 0 else -tb
        aneis, voltas = (3, 12) if perto else (1, 6)
        centro = m.v(p + n * r * .52, cel('olho', .5, .5)); ant = None
        for a in range(1, aneis + 1):
            q = a / aneis; an = []
            for g in range(voltas):
                w = g * 2 * np.pi / voltas
                an.append(m.v(p + (ta * np.cos(w) + tb * np.sin(w)) * r * q + n * r * (.62 * np.sqrt(max(0, 1 - q * q * .97)) - .10), cel('olho', .5 - .5 * q * np.cos(w), .5 + .5 * q * np.sin(w))))
            for g in range(voltas):
                h = (g + 1) % voltas
                tri = [[centro, an[g], an[h]]] if ant is None else [[ant[g], an[g], an[h]], [ant[g], an[h], ant[h]]]
                for f in tri:
                    P = [A(m.p[i]) for i in f]
                    if np.dot(np.cross(P[1] - P[0], P[2] - P[0]), n) < 0: f = [f[0], f[2], f[1]]
                    m.t += f
            ant = an
    # Barbilhões dos bagres.
    for s, v, comp, sai, cai in e.get('barbas', []) if perto else []:
        for lado in (1, -1):
            p0 = casca(s, (v - .5) * np.pi, lado, -.003); idx = []
            for r in range(7):
                q = r / 6; o = p0 + A([lado * sai * np.sin(q * 1.9) * .6, -cai * q * q, -comp * q * .9]) * bl
                idx.append([m.v(o + A([np.cos(w), np.sin(w), 0]) * .0045 * (1 - q * .85), (.03, .5 * .75), 128, q * .8) for w in (0, 2.09, 4.19)])
            m.grade(idx, True)
    return m

# ---------------------------------------------------------------- pintura
def tela(): 
    y, x = np.mgrid[0:H // 2, 0:W]; return (x + .5) / W, (y + .5) / (H // 2)
def cabeca(cor, s, v, e, risco):
    """Opérculo, boca e o focinho mais liso."""
    g = e['guelra']; arco = s - (g - .055 * (2 * (v - .46)) ** 2)
    dentro = passo(.16, .24, v) * (1 - passo(.72, .84, v))
    cor = mix(cor, cor * .55, np.exp(-(arco / .0075) ** 2) * dentro * .8)
    cor = mix(cor, cor * 1.18 + .03, np.exp(-((arco + .016) / .011) ** 2) * dentro * .5)
    sb, vb, comp, cai = e['boca']; linha = v - (vb - cai * (s / comp))
    return mix(cor, risco, np.exp(-(linha / .016) ** 2) * (1 - passo(comp * .85, comp, s)) * .85)
def corpo(e, dorso, flanco, ventre, n, m, linha=.35, risco=c(.12, .10, .10), brilho=.16, corte=(.30, .52, .60, .86)):
    s, v = tela(); onda = .03 * (ruido(s * 14, v * 6, 5) - .5)
    cor = mix(np.broadcast_to(ventre, s.shape + (3,)), flanco, passo(corte[0] - .14, corte[1] - .05, v + onda))
    cor = mix(cor, dorso, passo(corte[2] - .06, corte[3], v + onda))
    l, f, sort = escamas(s, v, n, m); onde = passo(e['guelra'] - .01, e['guelra'] + .05, s) * passo(.10, .22, v)
    cor = cor * (1 + onde[..., None] * ((.5 - f[..., None]) * brilho * 1.6 + (sort[..., None] - .5) * brilho))
    cor = mix(cor, cor * .52, l * onde * linha)
    return s, v, cor
def raios(nome, base, ponta, n, escuro=.62, beira=None, extra=None):
    larg = CELULA[nome][1] * 128; y, x = np.mgrid[0:H // 2, 0:larg]; t, r = np.clip(((x + .5) / larg - .03) / .94, 0, 1), np.clip(((y + .5) / (H // 2) - .02) / .96, 0, 1)
    cor = mix(np.broadcast_to(base, t.shape + (3,)), ponta, passo(.05, .9, r)); f = np.abs(((t * n) % 1) - .5) * 2
    cor = mix(cor, cor * escuro, passo(.62, .95, f) * (.35 + .65 * (1 - r * .5)))
    cor = mix(cor, cor * 1.18 + .02, (1 - passo(.0, .4, f)) * .5)
    if beira is not None: cor = mix(cor, beira, passo(.86, .95, r))
    return extra(cor, t, r) if extra else cor
def olho(iris, fora=c(.10, .09, .09)):
    y, x = np.mgrid[0:H // 2, 0:128]; a, b = ((x + .5) / 128 - .5) * 2 / .94, ((y + .5) / (H // 2) - .5) * 2 / .96; r = np.hypot(a, b)
    cor = np.broadcast_to(fora, r.shape + (3,)); cor = mix(cor, iris * (.72 + .5 * passo(-1, 1, b))[..., None], 1 - passo(.80, .88, r))
    cor = mix(cor, c(.03, .03, .05), 1 - passo(.46, .54, r)); return mix(cor, c(1, 1, 1), 1 - passo(.13, .19, np.hypot(a + .22, b - .28)))
def folha(cor, **celulas):
    img = np.zeros((H, W, 3)); img[:H // 2] = cor
    for nome, q in celulas.items():
        i, n = CELULA[nome]; img[H // 2:, i * 128:(i + n) * 128] = q
    return img

# ---------------------------------------------------------------- espécies
ESPECIES = {}
def especie(f): ESPECIES[f.__name__] = f; return f

@especie
def lambari():
    e = dict(cima=[(0, .0), (.05, .045), (.16, .092), (.34, .138), (.48, .148), (.66, .112), (.84, .062), (1, .050)],
             baixo=[(0, 0), (.05, -.045), (.16, -.100), (.34, -.160), (.48, -.168), (.66, -.120), (.84, -.056), (1, -.050)],
             largo=[(0, .004), (.06, .036), (.2, .060), (.42, .064), (.7, .042), (.9, .018), (1, .012)],
             cauda=(.27, .19, .52, 0), dorsal=(.45, .57, [(0, .15), (.3, .17), (1, .05)], .55), dorsal2=(.84, .88, [(0, .02), (.5, .035), (1, .01)], 1.2),
             anal=(.60, .88, [(0, .10), (.25, .085), (1, .03)], .5), peitoral=(.27, .26, .17, .05, .35, .10), pelvica=(.45, .08, .12, .04, .25, .30),
             olho=(.105, .60, .040), guelra=.235, boca=(0, .50, .06, .10))
    s, v, cor = corpo(e, c(.30, .44, .40), c(.84, .92, .92), c(.98, .98, .95), 34, 12, .26)
    cor = mix(cor, c(.62, .86, .92), np.exp(-((v - .55) / .055) ** 2) * passo(.24, .34, s) * .75)
    cor = mix(cor, c(.07, .09, .11), np.maximum(pintas(s, v, [(.295, .60, .022, .11)]), np.exp(-((v - .5) / .07) ** 2) * passo(.87, .97, s)))
    cor = mix(cor, c(.98, .62, .30), passo(.93, 1., s) * .55); cor = cabeca(cor, s, v, e, c(.25, .22, .2))
    ama, ver = c(1., .78, .26), c(.95, .26, .12)
    return e, folha(cor, caudal=raios('caudal', c(1, .55, .22), ver, 15, extra=lambda q, t, r: mix(q, c(.1, .08, .1), np.exp(-((t - .5) / .06) ** 2) * (1 - passo(.2, .7, r)))),
                    dorsal=raios('dorsal', ama, c(1., .52, .20), 9), anal=raios('anal', c(1, .66, .3), ver, 12), peitoral=raios('peitoral', ama, c(1, .9, .6), 7),
                    pelvica=raios('pelvica', ama, ver, 6), olho=olho(c(1., .80, .30)))

@especie
def piraputanga():
    e = dict(cima=[(0, .0), (.05, .046), (.18, .100), (.38, .142), (.56, .138), (.76, .086), (.9, .054), (1, .052)],
             baixo=[(0, -.0), (.05, -.046), (.18, -.112), (.38, -.158), (.56, -.148), (.76, -.082), (.9, -.052), (1, -.052)],
             largo=[(0, .005), (.06, .044), (.2, .072), (.42, .078), (.7, .050), (.9, .022), (1, .014)],
             cauda=(.24, .18, .42, 0), dorsal=(.46, .58, [(0, .12), (.3, .14), (1, .05)], .6), dorsal2=(.85, .89, [(0, .02), (.5, .035), (1, .01)], 1.2),
             anal=(.70, .89, [(0, .11), (.3, .08), (1, .03)], .55), peitoral=(.25, .24, .15, .05, .35, .10), pelvica=(.48, .08, .11, .04, .25, .30),
             olho=(.095, .58, .024), guelra=.225, boca=(0, .50, .07, .12))
    s, v, cor = corpo(e, c(.38, .40, .22), c(.92, .84, .56), c(.99, .95, .86), 42, 15, .42, brilho=.2)
    cor = mix(cor, c(.98, .52, .20), passo(.80, 1., s) * .6); cor = mix(cor, c(.10, .08, .08), np.exp(-((v - .5) / .09) ** 2) * passo(.86, .97, s))
    cor = mix(cor, c(.15, .14, .12), pintas(s, v, [(.275, .60, .013, .065)]) * .8); cor = cabeca(cor, s, v, e, c(.22, .16, .12))
    ver = c(.93, .22, .10); faixa = lambda q, t, r: mix(q, c(.09, .07, .08), np.exp(-((t - .5) / .10) ** 4) * (1 - passo(.75, 1, r)))
    return e, folha(cor, caudal=raios('caudal', c(1, .50, .18), ver, 17, extra=faixa), dorsal=raios('dorsal', c(.85, .62, .28), c(.95, .48, .2), 9), anal=raios('anal', c(1, .52, .2), ver, 11),
                    peitoral=raios('peitoral', c(1, .74, .36), c(1, .62, .3), 7), pelvica=raios('pelvica', c(1, .6, .26), ver, 6), olho=olho(c(1., .72, .24)))

@especie
def dourado():
    e = dict(cima=[(0, .008), (.05, .046), (.2, .098), (.40, .128), (.58, .122), (.78, .078), (.92, .052), (1, .054)],
             baixo=[(0, -.012), (.04, -.052), (.14, -.098), (.34, -.138), (.56, -.128), (.78, -.074), (.92, -.050), (1, -.054)],
             largo=[(0, .012), (.05, .046), (.18, .074), (.42, .082), (.7, .052), (.9, .024), (1, .016)],
             cauda=(.23, .185, .44, 0), dorsal=(.47, .58, [(0, .10), (.3, .125), (1, .05)], .6), dorsal2=(.86, .90, [(0, .02), (.5, .034), (1, .01)], 1.2),
             anal=(.70, .90, [(0, .095), (.3, .07), (1, .03)], .55), peitoral=(.25, .24, .14, .05, .35, .10), pelvica=(.49, .08, .10, .04, .25, .30),
             olho=(.105, .62, .019), guelra=.245, boca=(0, .54, .125, .20))
    s, v, cor = corpo(e, c(.62, .36, .06), c(1., .62, .12), c(1., .86, .52), 46, 17, .30, brilho=.22)
    # Uma fila de traços escuros em cada fileira de escamas.
    b = v * 17; j = np.floor(b); a = s * 46 + .5 * (j % 2); q = np.exp(-(((a % 1) - .55) / .22) ** 2 - (((b % 1) - .5) / .24) ** 2) * passo(.27, .34, s) * passo(.28, .42, v)
    cor = mix(cor, c(.32, .19, .04), q * .72); cor = mix(cor, c(1, .46, .10), passo(.84, 1., s) * .6)
    cor = mix(cor, c(.12, .07, .05), np.exp(-((v - .5) / .10) ** 2) * passo(.90, .99, s)); cor = cabeca(cor, s, v, e, c(.30, .16, .05))
    lar, ver = c(1, .56, .10), c(.94, .26, .06); faixa = lambda q, t, r: mix(q, c(.11, .07, .06), np.exp(-((t - .5) / .085) ** 4) * (1 - passo(.8, 1, r)))
    return e, folha(cor, caudal=raios('caudal', lar, ver, 17, extra=faixa), dorsal=raios('dorsal', c(.92, .60, .14), lar, 9), anal=raios('anal', lar, ver, 11),
                    peitoral=raios('peitoral', c(1, .72, .2), lar, 7), pelvica=raios('pelvica', lar, ver, 6), olho=olho(c(1., .86, .36)))

@especie
def pacu():
    e = dict(cima=[(0, .0), (.05, .066), (.16, .160), (.34, .262), (.50, .282), (.70, .200), (.88, .080), (1, .058)],
             baixo=[(0, -.012), (.05, -.078), (.16, -.190), (.34, -.284), (.50, -.292), (.70, -.196), (.88, -.076), (1, -.058)],
             largo=[(0, .010), (.06, .058), (.2, .086), (.42, .092), (.7, .056), (.9, .022), (1, .014)],
             cauda=(.25, .215, .36, 0), dorsal=(.47, .70, [(0, .13), (.2, .16), (1, .05)], .6), dorsal2=(.86, .91, [(0, .02), (.5, .036), (1, .01)], 1.),
             anal=(.66, .91, [(0, .16), (.2, .13), (1, .05)], .6), peitoral=(.27, .22, .17, .06, .35, .10), pelvica=(.47, .06, .11, .04, .25, .30),
             olho=(.110, .55, .024), guelra=.235, boca=(0, .47, .055, .08))
    s, v, cor = corpo(e, c(.20, .24, .33), c(.50, .55, .60), c(1., .66, .20), 40, 22, .30, brilho=.15, corte=(.22, .42, .52, .84))
    cor = mix(cor, c(.98, .56, .14), passo(.28, .10, v) * passo(.02, .12, s) * .6); cor = cabeca(cor, s, v, e, c(.12, .10, .12))
    esc, lar = c(.24, .26, .33), c(.92, .48, .14)
    return e, folha(cor, caudal=raios('caudal', c(.40, .40, .44), esc, 17, beira=c(.12, .12, .16)), dorsal=raios('dorsal', c(.38, .40, .46), esc, 14), anal=raios('anal', lar, c(.45, .26, .20), 14),
                    peitoral=raios('peitoral', c(.9, .6, .3), c(.7, .5, .36), 7), pelvica=raios('pelvica', lar, c(.6, .3, .2), 6), olho=olho(c(.95, .72, .30)))

@especie
def tucunare():
    e = dict(cima=[(0, .012), (.05, .052), (.18, .108), (.34, .150), (.50, .150), (.72, .102), (.90, .064), (1, .066)],
             baixo=[(0, -.022), (.04, -.068), (.15, -.116), (.34, -.150), (.54, -.142), (.72, -.094), (.90, -.062), (1, -.066)],
             largo=[(0, .014), (.05, .052), (.18, .082), (.42, .088), (.7, .054), (.9, .026), (1, .018)],
             cauda=(.23, .155, 0, .12), dorsal=(.33, .92, [(0, .05), (.18, .115), (.42, .085), (.54, .055), (.68, .125), (.86, .115), (1, .04)], .45),
             anal=(.68, .90, [(0, .06), (.4, .11), (1, .05)], .6), peitoral=(.30, .32, .17, .06, .35, .08), pelvica=(.35, .10, .15, .05, .25, .30),
             olho=(.130, .68, .026), guelra=.295, boca=(0, .56, .125, .16))
    s, v, cor = corpo(e, c(.30, .40, .12), c(.86, .80, .22), c(1., .92, .72), 44, 17, .30, brilho=.17)
    cor = mix(cor, c(1., .56, .18), passo(.34, .14, v) * passo(.05, .16, s) * (1 - passo(.55, .8, s)) * .6)
    for q in (.40, .57, .74): cor = mix(cor, c(.09, .11, .07), np.exp(-(np.abs(s - q - .02 * (v - .6) + .012 * (ruido(v * 9, s * 0, q * 9) - .5)) / .026) ** 3) * passo(.36, .52, v) * .88)
    d = np.hypot((s - .955) / .034, (v - .60) / .24); cor = mix(mix(cor, c(1., .90, .36), 1 - passo(1., 1.12, d)), c(.05, .05, .06), 1 - passo(.62, .74, d)); cor = cabeca(cor, s, v, e, c(.16, .14, .08))
    pin = lambda q, t, r: mix(q, c(.93, .95, .80), pintas(t, r, [(a + .05 * np.sin(b * 23 + a * 5), b + .05 * np.sin(a * 31), .035, .05) for a in (.12, .32, .52, .72, .90) for b in (.35, .62, .86)]) * .8)
    return e, folha(cor, caudal=raios('caudal', c(.62, .62, .24), c(.30, .42, .36), 15, extra=lambda q, t, r: mix(pin(q, t, r), c(.95, .36, .12), (1 - passo(.18, .42, t)) * .85)), dorsal=raios('dorsal', c(.50, .54, .20), c(.28, .42, .38), 22, extra=pin),
                    anal=raios('anal', c(1, .52, .16), c(.92, .28, .10), 10), peitoral=raios('peitoral', c(.95, .82, .4), c(.96, .9, .6), 8), pelvica=raios('pelvica', c(1, .55, .18), c(.92, .26, .10), 6), olho=olho(c(.96, .22, .10)))

@especie
def pintado():
    e = dict(cima=[(0, .012), (.06, .030), (.20, .062), (.36, .094), (.54, .086), (.76, .054), (.92, .036), (1, .040)],
             baixo=[(0, -.016), (.06, -.040), (.20, -.062), (.36, -.078), (.54, -.070), (.76, -.044), (.92, -.034), (1, -.040)],
             largo=[(0, .052), (.03, .072), (.12, .090), (.26, .104), (.40, .092), (.66, .052), (.9, .020), (1, .014)], meio=.42, quadra=.75,
             cauda=(.20, .150, .56, 0), dorsal=(.38, .47, [(0, .11), (.25, .13), (1, .04)], .7), dorsal2=(.72, .82, [(0, .02), (.5, .045), (1, .015)], .9),
             anal=(.70, .82, [(0, .05), (.35, .075), (1, .02)], .8), peitoral=(.27, .24, .15, .06, .75, .05), pelvica=(.53, .16, .10, .05, .6, .15),
             olho=(.150, .84, .012), guelra=.265, boca=(0, .36, .085, .03), barbas=[(.03, .55, .42, .30, .05), (.05, .25, .20, .16, .10), (.07, .20, .15, .06, .12)])
    s, v, cor = corpo(e, c(.38, .42, .46), c(.68, .72, .74), c(.97, .97, .95), 1, 1, 0, brilho=0, corte=(.30, .44, .50, .80))
    cor *= (1 + .10 * (ruido(s * 60, v * 14, 2) - .5))[..., None]; rng = np.random.default_rng(7); lista = []
    for i in range(20):
        for j in range(5): lista.append((.30 + i * .036 + rng.uniform(-.008, .008) + .018 * (j % 2), .46 + j * .115 + rng.uniform(-.02, .02), rng.uniform(.007, .0115), rng.uniform(.034, .052)))
    for i in range(26): lista.append((rng.uniform(.04, .28), rng.uniform(.60, .97), rng.uniform(.004, .007), rng.uniform(.018, .03)))
    cor = mix(cor, c(.08, .09, .12), pintas(s, v, lista) * .94); cor = cabeca(cor, s, v, e, c(.20, .18, .2))
    cor[:, :50][(v[:, :50] > .70) & (v[:, :50] < .80)] = c(.62, .64, .66)
    pin = lambda q, t, r: mix(q, c(.10, .11, .14), pintas(t, r, [(a + .05 * np.sin(b * 23 + a * 5), b + .05 * np.sin(a * 31), .035, .055) for a in (.08, .24, .40, .60, .76, .92) for b in (.3, .55, .8)]) * .9); cin, cla = c(.60, .62, .64), c(.78, .74, .70)
    return e, folha(cor, caudal=raios('caudal', cin, cla, 15, extra=pin), dorsal=raios('dorsal', cin, cla, 8, extra=pin), anal=raios('anal', c(.86, .8, .74), c(.9, .72, .62), 9), peitoral=raios('peitoral', cin, cla, 8, extra=pin),
                    pelvica=raios('pelvica', c(.86, .82, .78), c(.88, .7, .6), 6), olho=olho(c(.80, .78, .60)))

@especie
def pirarucu():
    e = dict(cima=[(0, .004), (.04, .022), (.14, .050), (.30, .084), (.50, .092), (.72, .080), (.90, .046), (1, .034)],
             baixo=[(0, -.014), (.04, -.036), (.14, -.066), (.30, -.092), (.50, -.096), (.72, -.080), (.90, -.044), (1, -.034)],
             largo=[(0, .016), (.05, .036), (.16, .062), (.34, .078), (.56, .076), (.76, .054), (.92, .026), (1, .018)],
             cauda=(.085, .072, 0, .45), dorsal=(.70, .985, [(0, .02), (.35, .060), (.8, .062), (1, .03)], .5), anal=(.72, .985, [(0, .02), (.35, .058), (.8, .060), (1, .03)], .5),
             peitoral=(.185, .20, .085, .035, .4, .12), pelvica=(.62, .08, .05, .025, .3, .3), olho=(.072, .70, .0095), guelra=.165, boca=(0, .60, .065, .10))
    s, v, cor = corpo(e, c(.20, .29, .27), c(.46, .56, .50), c(.90, .86, .76), 44, 15, .55, brilho=.24, corte=(.16, .34, .56, .84))
    # O nome diz: pira (peixe) + urucum. As escamas avermelham rumo à cauda.
    l, f, sort = escamas(s, v, 44, 15); verm = passo(.34, .80, s + .10 * (sort - .5)) * passo(.05, .2, v)
    cor = mix(cor, c(.86, .12, .09), verm * (1 - passo(.30, .62, f)) * .95); cor = mix(cor, c(.62, .10, .09), passo(.86, 1., s) * .55)
    cor = mix(cor, c(.30, .42, .34) * (1 + .25 * (ruido(s * 90, v * 20, 4) - .5))[..., None], (1 - passo(.13, .18, s)) * passo(.3, .5, v) * .7); cor = cabeca(cor, s, v, e, c(.10, .13, .12))
    pin = lambda q, t, r: mix(q, c(.88, .16, .10), pintas(t, r, [(a + .05 * np.sin(b * 23 + a * 5), b + .05 * np.sin(a * 31), .03, .07) for a in np.linspace(.06, .94, 9) for b in (.3, .6, .88)]) * .85); esc = c(.20, .24, .25)
    return e, folha(cor, caudal=raios('caudal', esc, c(.30, .12, .12), 13, extra=pin), dorsal=raios('dorsal', esc, c(.28, .16, .16), 22, extra=pin), anal=raios('anal', esc, c(.28, .16, .16), 18, extra=pin),
                    peitoral=raios('peitoral', c(.42, .46, .42), esc, 7), pelvica=raios('pelvica', c(.5, .42, .36), c(.6, .2, .16), 6), olho=olho(c(.86, .74, .40)))

@especie
def cascudo():
    e = dict(cima=[(0, .004), (.06, .050), (.20, .112), (.36, .130), (.52, .104), (.76, .056), (.92, .036), (1, .040)],
             baixo=[(0, -.030), (.06, -.040), (.2, -.050), (.36, -.052), (.52, -.050), (.76, -.036), (.92, -.030), (1, -.040)],
             largo=[(0, .060), (.04, .094), (.14, .126), (.28, .134), (.44, .108), (.7, .054), (.9, .026), (1, .020)], meio=.30, quadra=.62,
             cauda=(.25, .150, .26, 0), dorsal=(.34, .60, [(0, .20), (.25, .215), (.7, .15), (1, .06)], .45), dorsal2=(.80, .86, [(0, .03), (.5, .05), (1, .02)], .8),
             anal=(.70, .76, [(0, .04), (.5, .06), (1, .03)], .8), peitoral=(.25, .30, .24, .10, .95, .12), pelvica=(.44, .24, .16, .08, .75, .16),
             olho=(.170, .86, .018), guelra=.27, boca=(0, .18, .05, .0))
    s, v, cor = corpo(e, c(.30, .24, .17), c(.50, .41, .28), c(.82, .74, .58), 22, 8, .62, brilho=.30, corte=(.18, .32, .5, .84)); rng = np.random.default_rng(3)
    cor = mix(cor, c(.13, .10, .08), pintas(s, v, [(rng.uniform(.02, .98), rng.uniform(.34, 1), rng.uniform(.008, .016), rng.uniform(.03, .06)) for _ in range(120)]) * .75); cor = cabeca(cor, s, v, e, c(.16, .12, .1))
    pin = lambda q, t, r: mix(q, c(.14, .11, .09), pintas(t, r, [(a + .05 * np.sin(b * 23 + a * 5), b + .05 * np.sin(a * 31), .045, .06) for a in (.1, .3, .5, .7, .9) for b in (.2, .45, .7, .92)]) * .85); a, b = c(.54, .44, .30), c(.70, .56, .36)
    return e, folha(cor, caudal=raios('caudal', a, b, 13, extra=pin), dorsal=raios('dorsal', a, b, 9, extra=pin), anal=raios('anal', a, b, 6), peitoral=raios('peitoral', a, b, 7, extra=pin), pelvica=raios('pelvica', a, b, 6, extra=pin), olho=olho(c(.80, .62, .30)))

def calota(m, centro, eixo, r, uv, voltas=10):
    """Meia bola, para olhos vistos de cima."""
    eixo = A(eixo, float) / np.linalg.norm(eixo); x = np.cross(eixo, A([0, 0, 1.])); x /= np.linalg.norm(x); y = np.cross(eixo, x); idx = []
    for a in (0.02, .5, 1.1, 1.75): idx.append([m.v(A(centro) + (x * np.cos(w) + y * np.sin(w)) * r * np.sin(a) + eixo * r * np.cos(a), uv(a / 1.6 * np.cos(w), a / 1.6 * np.sin(w))) for w in np.arange(voltas) * 2 * np.pi / voltas])
    ini = len(m.t); m.grade(idx, True); vira(m, ini, centro)
def vira(m, ini, centro):
    """Faces do trecho viradas para fora do centro."""
    for i in range(ini, len(m.t), 3):
        P = [A(m.p[k]) for k in m.t[i:i + 3]]
        if np.dot(np.cross(P[1] - P[0], P[2] - P[0]), sum(P) / 3 - A(centro)) < 0: m.t[i + 1], m.t[i + 2] = m.t[i + 2], m.t[i + 1]

def arraia_malha(perto):
    m = Malha(); nr, nt = (9, 40) if perto else (4, 16)
    raio = lambda w: .5 * (1 + .035 * np.cos(2 * w) + .03 * np.cos(4 * w) - .03 * np.cos(w)); altura = lambda q: .085 * (1 - q ** 1.7) ** 1.15 + .004
    for lado in (1, -1):
        idx = []
        for i in range(nr + 1):
            q = max(.01, (i / nr) ** .85); idx.append([])
            for w in np.arange(nt) * 2 * np.pi / nt:
                x, z = np.sin(w) * raio(w) * q, np.cos(w) * raio(w) * q; y = altura(q) if lado > 0 else -.018 * (1 - q ** 3) + .002
                y += lado * .020 * np.exp(-((abs(x) - .075) / .05) ** 2 - ((z - .20) / .07) ** 2) * (lado > 0)
                idx[-1].append(m.v([x, y, z], ((.25 if lado > 0 else .75) + x * .475, .5 + z * .95), 0, passo(.35, 1., q)))
        ini = len(m.t); m.grade(idx, True); vira(m, ini, [0, -5 if lado > 0 else 5, 0])
    idx = []; n = 9 if perto else 4
    for i in range(n):
        q = i / (n - 1); r = .032 * (1 - q) ** 1.3 + .003; idx.append([m.v([np.cos(w) * r * 1.25, .02 * (1 - q) + np.sin(w) * r, -.43 - q * .55], (.02 + .03 * np.cos(w) ** 2, .02 + .05 * q), 128, q) for w in np.arange(6) * np.pi / 3])
    ini = len(m.t); m.grade(idx, True); vira(m, ini, [0, 0, -.7]) if False else None
    for i in range(ini, len(m.t), 3):
        P = [A(m.p[k]) for k in m.t[i:i + 3]]; q = sum(P) / 3
        if np.dot(np.cross(P[1] - P[0], P[2] - P[0]), A([q[0], q[1] - .01, 0])) < 0: m.t[i + 1], m.t[i + 2] = m.t[i + 2], m.t[i + 1]
    for lado in (1, -1): calota(m, [lado * .075, .088, .215], [lado * .55, .9, .25], .024, lambda a, b: (.455 + a * .03, .045 + b * .03), 10 if perto else 6)
    return m
def arraia_textura():
    y, x = np.mgrid[0:H, 0:W]; u, v = (x + .5) / W, (y + .5) / H; img = np.zeros((H, W, 3))
    X, Z = (u - .25) / .475, (v - .5) / .95; r = np.hypot(X, Z) / .5
    cor = mix(np.broadcast_to(c(.42, .29, .17), u.shape + (3,)), c(.24, .16, .10), passo(.55, 1., r)); cor *= (1 + .35 * (ruido(X * 26, Z * 26, 1) - .5) + .25 * (ruido(X * 70, Z * 70, 2) - .5))[..., None]
    rng = np.random.default_rng(11); pts = []
    for _ in range(4000):
        a, b = rng.uniform(-.5, .5, 2); q = np.hypot(a, b) / .5
        if q < .95 and all(np.hypot(a - p[0], b - p[1]) > (.115 - .055 * q) for p in pts): pts.append((a, b, (.034 - .017 * q) * rng.uniform(.85, 1.15)))
    d = np.full(u.shape, 9.)
    for a, b, k in pts: d = np.minimum(d, np.hypot(X - a, Z - b) / k)
    cor = mix(cor, c(.13, .08, .06), 1 - passo(1.15, 1.5, d)); cor = mix(cor, c(.98, .62, .16), 1 - passo(.80, .98, d)); cor = mix(cor, c(1., .84, .40), 1 - passo(.25, .60, d)); cor = mix(cor, c(.80, .60, .36), passo(.955, .985, r) * .8)
    baixo = mix(np.broadcast_to(c(.96, .92, .86), u.shape + (3,)), c(.62, .50, .40), passo(.72, 1., np.hypot((u - .75) / .475, Z) / .5))
    img[:] = np.where((u < .5)[..., None], cor, baixo); img[:44, :70] = c(.30, .20, .13)
    a, b = (u - .455) / .03, (v - .045) / .03; q = np.hypot(a, b); ol = mix(mix(np.broadcast_to(c(.34, .24, .14), u.shape + (3,)), c(.90, .70, .30), 1 - passo(.70, .80, q)), c(.04, .03, .04), 1 - passo(.42, .50, q)); ol = mix(ol, c(1, 1, 1), 1 - passo(.12, .18, np.hypot(a + .2, b - .2)))
    onde = (np.abs(a) < 1.35) & (np.abs(b) < 1.35); img[onde] = ol[onde]; return img

def tracaja_malha(perto):
    m = Malha(); nr, nt = (9, 32) if perto else (4, 14); larg = lambda w: .375 * (1 + .05 * np.cos(w) - .04 * np.cos(2 * w)); comp = .5
    for lado in (1, -1):
        idx = []
        for i in range(nr + 1):
            q = max(.01, (i / nr) ** .8); idx.append([])
            for w in np.arange(nt) * 2 * np.pi / nt:
                x, z = np.sin(w) * larg(w) * q, np.cos(w) * comp * q
                y = .205 * (1 - q ** 2.4) ** .72 + .012 * (q > .9) if lado > 0 else -.085 * (1 - q ** 4) ** .8 + .01
                idx[-1].append(m.v([x, y, z], ((.25 if lado > 0 else .625) + x * (.475 if lado > 0 else .24), .5 + z * .95 if lado > 0 else .25 + z * .46)))
        ini = len(m.t); m.grade(idx, True); vira(m, ini, [0, -5 if lado > 0 else 5, 0])
    # Cabeça e pescoço, com focinho curto.
    idx = []; n, k = (10, 12) if perto else (5, 7); perfil = [(0, .075), (.25, .066), (.45, .072), (.68, .086), (.88, .062), (1, .004)]
    for q in np.linspace(0, 1, n):
        r = float(curva(perfil, q)); idx.append([m.v([np.cos(w) * r * .95, .03 + .05 * q + np.sin(w) * r * .80, .38 + .36 * q], (.77 + .22 * q, .52 + .46 * (np.sin(w) * .5 + .5)), 64, q) for w in np.arange(k) * 2 * np.pi / k])
    ini = len(m.t); m.grade(idx, True); vira(m, ini, [0, .055, .50])
    for lado in (1, -1): calota(m, [lado * .058, .108, .655], [lado * .85, .45, .25], .019, lambda a, b: (.70 + a * .035, .94 + b * .05), 8 if perto else 5)
    # Nadadeiras: remos achatados.
    for z0, x0, cp, lg, tr, peso in ((.30, .27, .40, .15, .35, 1.), (-.32, .22, .27, .14, .75, .7)):
        for lado in (1, -1):
            idx = []; n = 7 if perto else 4
            for q in np.linspace(0, 1, n):
                o = A([lado * (x0 + cp * q * (1 - .25 * tr)), .0 - .03 * q, z0 - cp * tr * q ** 1.4 * 1.1]); w = lg * (.55 + .75 * q - 1.15 * q ** 4) * .5; e = .022 * (1 - q * .8)
                idx.append([m.v(o + A(d), (.52 + .20 * b, .54 + .40 * q), 200, q * peso) for d, b in (((0, e, w * .3), .3), ((0, 0, w), 0), ((0, -e, w * .3), .3), ((0, -e * .6, -w * .6), .7), ((0, 0, -w), 1), ((0, e * .6, -w * .6), .7))])
            ini = len(m.t); m.grade(idx, True)
            for i in range(ini, len(m.t), 3):
                P = [A(m.p[k]) for k in m.t[i:i + 3]]; q = sum(P) / 3; g = np.cross(P[1] - P[0], P[2] - P[0]); s = g[1] * (q[1] + .015 + .03 * (abs(q[0]) - x0) / cp) if abs(g[1]) > abs(g[2]) * .4 else g[2] * (q[2] - (z0 - cp * tr * 1.1 * max(0, (abs(q[0]) - x0) / (cp * (1 - .25 * tr))) ** 1.4))
                if s < 0: m.t[i + 1], m.t[i + 2] = m.t[i + 2], m.t[i + 1]
    return m
def tracaja_textura():
    y, x = np.mgrid[0:H, 0:W]; u, v = (x + .5) / W, (y + .5) / H; X, Z = (u - .25) / .475, (v - .5) / .95; r = np.hypot(X / .375, Z / .5)
    cen = [(0, z) for z in (.40, .21, .0, -.21, -.40)] + [(l * .235, z) for l in (1, -1) for z in (.29, .10, -.10, -.29)]
    d = np.sort(np.stack([np.hypot((X - a) * 1.05, Z - b) for a, b in cen]), axis=0); beira = d[1] - d[0]
    cor = mix(np.broadcast_to(c(.42, .40, .24), u.shape + (3,)), c(.24, .26, .17), passo(.02, .13, d[0])); cor *= (1 + .20 * np.sin(d[0] * 190) * passo(.03, .08, d[0]) + .22 * (ruido(X * 30, Z * 30, 1) - .5))[..., None]
    cor = mix(cor, c(.09, .10, .07), 1 - passo(.004, .016, beira)); w = np.arctan2(X, Z); marg = passo(.835, .85, r)
    cor = mix(cor, mix(np.broadcast_to(c(.34, .33, .20), u.shape + (3,)), c(.86, .66, .26), passo(.93, .97, r)), marg); cor = mix(cor, c(.09, .10, .07), marg * (1 - passo(.05, .14, np.abs(((w / (2 * np.pi) * 24) % 1) - .5) * 2)) * .8); cor = mix(cor, c(.09, .10, .07), np.exp(-((r - .842) / .012) ** 2))
    pl = mix(np.broadcast_to(c(.90, .80, .50), u.shape + (3,)), c(.62, .50, .30), 1 - passo(.004, .014, np.abs(((v / .115) % 1) - .5) * .115)); pele = np.broadcast_to(c(.30, .32, .22), u.shape + (3,)) * (1 + .4 * (ruido(u * 160, v * 90, 4) - .5))[..., None]
    pele = mix(pele, c(.98, .80, .20), pintas(u, v, [(.945, .80, .018, .05), (.905, .90, .014, .04), (.915, .66, .016, .05), (.965, .64, .012, .04), (.86, .78, .012, .05)]) * (u > .76)); pele = mix(pele, c(.55, .52, .34), passo(.62, .54, v) * (u > .76) * .8)
    img = np.where((u < .5)[..., None], cor, np.where((v < .5)[..., None], pl, pele)); a, b = (u - .70) / .035, (v - .94) / .05; q = np.hypot(a, b)
    ol = mix(mix(np.broadcast_to(c(.10, .10, .08), u.shape + (3,)), c(.92, .78, .28), 1 - passo(.74, .84, q)), c(.03, .03, .04), 1 - passo(.44, .52, q)); ol = mix(ol, c(1, 1, 1), 1 - passo(.14, .2, np.hypot(a + .2, b - .2))); onde = (np.abs(a) < 1.2) & (np.abs(b) < 1.15); img[onde] = ol[onde]; return img

# ---------------------------------------------------------------- saída
def grava(nome, perto, longe, img):
    os.makedirs(SAIDA, exist_ok=True)
    with open(os.path.join(SAIDA, nome + '.bytes'), 'wb') as f: f.write(perto.bytes() + longe.bytes())
    Image.fromarray((np.clip(img[::-1], 0, 1) * 255 + .5).astype('u1')).save(os.path.join(SAIDA, nome + '.png'))
    print(f'{nome}: perto {len(perto.t) // 3} triângulos, longe {len(longe.t) // 3}')
for nome in sys.argv[1:] or [*ESPECIES, 'arraia', 'tracaja']:
    if nome == 'arraia': grava(nome, arraia_malha(True), arraia_malha(False), arraia_textura())
    elif nome == 'tracaja': grava(nome, tracaja_malha(True), tracaja_malha(False), tracaja_textura())
    else: e, img = ESPECIES[nome](); grava(nome, peixe(e, True), peixe(e, False), img)
