"""O solo que as raízes da Árvore Anciã rompem.  python an_solo.py [pasta com ancia.bytes] [pasta de saída]   (sem nada: lê e grava no jogo)
Resources/Models/Nature/ancia_solo.bytes: solo de perto, a meia distância e de longe, a malha do colisor e os lugares das samambaias e cogumelos
(int quantos; cada um: x, z, giro, tamanho, qual). Malhas no formato de an_junta.py; altura contada do chão (o jogo soma o relevo). Marca: x = 0 terra ou
grama, pintada como o chão do vale, 1 = cor própria; y = quanto céu chega (0 no fundo da fenda); z = quanto é gramado (0 terra, 1 grama; o shader desfia a passagem).
É terra, não concreto (regra do dono, 29/12/2026): nada de placas, blocos nem rachadura de quina viva. A raiz empurra e a terra estufa num lombo macio, mais alto na
frente da ponta; esfarela e escorre até o pé do lombo; a grama sobe por cima, estica e se desfia numa borda irregular; onde a terra esticou ficam sulcos rasos, tortos
e de beira redonda. Depois, raízes finas, leivas, grãos, pedras e tufos."""
import sys, os, struct, time, numpy as np
R = 'D:/19 - Zeldexile/Zeldexile/Assets/Zeldexile/Resources/Models/Nature'; ENT = sys.argv[1] if len(sys.argv) > 1 else R; SAI = sys.argv[2] if len(sys.argv) > 2 else R
T = time.time(); sorte = np.random.default_rng(29); PONTO = np.dtype([('p', '<f4', 3), ('n', 'i1', 4), ('c', 'u1', 4), ('u', '<f4', 3)])
def sobe(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def cor(h): return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])
def ruido(P, passo, semente=0):     # ruído de valor, liso, 0..1
    q = np.asarray(P, float) / passo; i = np.floor(q).astype(int); f = q - i; f = f * f * (3 - 2 * f); t = np.random.default_rng(semente).random((64, 64)); g = lambda a, b: t[(i[..., 0] + a) % 64, (i[..., 1] + b) % 64]
    return (g(0, 0) * (1 - f[..., 0]) + g(1, 0) * f[..., 0]) * (1 - f[..., 1]) + (g(0, 1) * (1 - f[..., 0]) + g(1, 1) * f[..., 0]) * f[..., 1]
TERRA, SECA, FUNDA, LAMA = cor('967452'), cor('ad9069'), cor('46362a'), cor('69503b')

# ---------------------------------------------------------------- onde a madeira corta o chão
b = open(ENT + '/ancia.bytes', 'rb').read(); n, t = struct.unpack_from('<ii', b, 0); K = np.frombuffer(b, PONTO, n, 8); F = np.frombuffer(b, '<i4', t * 3, 8 + n * 32).reshape(-1, 3)
M = K['p'][:, [0, 2, 1]].astype(float); M[:, 2] -= .25 + .35 * sobe(10, 20, np.hypot(M[:, 0], M[:, 1]))   # a mesma conta de AncientTree.Rooted
h = M[F][:, :, 2]; corta = (h.min(1) < 0) & (h.max(1) > 0); S = []
for tri, z in zip(M[F][corta], h[corta]):
    c = [tri[i][:2] + (tri[j][:2] - tri[i][:2]) * z[i] / (z[i] - z[j]) for i, j in ((0, 1), (1, 2), (2, 0)) if z[i] * z[j] < 0]
    if len(c) == 2: S.append(c)
S = np.array(S); q = .05; L = 27.; N = int(2 * L / q); parede = np.zeros((N, N), bool)
for s in np.linspace(0, 1, 24): c = ((S[:, 0] * (1 - s) + S[:, 1] * s + L) / q).astype(int); parede[c[:, 0], c[:, 1]] = True
fora = np.zeros((N, N), bool); fora[0] = True
while True:     # o que se alcança vindo de longe é chão; o resto, madeira
    a = fora.copy()
    for eixo in (0, 1):
        for volta in (1, -1):
            x = np.moveaxis(fora, eixo, 0)[::volta]; w = np.moveaxis(parede, eixo, 0)[::volta]
            v = np.zeros(N, bool)
            for i in range(N): v = (v | x[i]) & ~w[i]; x[i] = v
    if (a == fora).all(): break
def longe(alvo, ate):   # distância até o alvo, em metros (0 dentro dele)
    k = int(ate / q); g = np.where(alvo, 0, 1e6).astype(np.float32)
    for i in range(1, N): g[i] = np.minimum(g[i], g[i - 1] + 1)
    for i in range(N - 2, -1, -1): g[i] = np.minimum(g[i], g[i + 1] + 1)
    g = g * g; m = g.copy()
    for i in range(1, k + 1): m[:, i:] = np.minimum(m[:, i:], g[:, :-i] + i * i); m[:, :-i] = np.minimum(m[:, :-i], g[:, i:] + i * i)
    return np.sqrt(np.minimum(m, k * k)) * q
D = longe(~fora, 5.) - longe(fora, 2.)
def em(A, P): k = np.clip((np.asarray(P) + L) / q - .5, 0, N - 1.01); i = k.astype(int); f = k - i; return (A[i[..., 0], i[..., 1]] * (1 - f[..., 0]) + A[i[..., 0] + 1, i[..., 1]] * f[..., 0]) * (1 - f[..., 1]) + (A[i[..., 0], i[..., 1] + 1] * (1 - f[..., 0]) + A[i[..., 0] + 1, i[..., 1] + 1] * f[..., 0]) * f[..., 1]
def para_fora(P, e=.2): P = np.asarray(P, float); g = np.stack([em(D, P + [e, 0]) - em(D, P - [e, 0]), em(D, P + [0, e]) - em(D, P - [0, e])], -1); return g / np.maximum(np.linalg.norm(g, axis=-1, keepdims=True), 1e-6)
i, j = np.where((D < 1.5 * q) & fora); BEIRA = np.stack([i, j], 1) * q - L + q / 2; raio = np.hypot(*BEIRA.T)
# pontas das raízes: o ponto mais afastado do tronco em cada vizinhança
PONTAS = []
for i in np.argsort(-raio):
    if raio[i] > 9 and all(np.hypot(*(BEIRA[i] - p)) > 2.6 for p in PONTAS) and raio[np.hypot(*(BEIRA - BEIRA[i]).T) < 1.6].max() <= raio[i] + 1e-9: PONTAS.append(BEIRA[i])
PONTAS = np.array(PONTAS); RUMO = []
for p in PONTAS:    # para onde a raiz ia quando sumiu
    i, j = np.mgrid[-50:51, -50:51]; i, j = i.ravel() + int((p[0] + L) / q), j.ravel() + int((p[1] + L) / q); m = (~fora[i, j]) & (np.hypot(i * q - L - p[0], j * q - L - p[1]) < 2.4); c = np.array([(i[m] * q - L).mean(), (j[m] * q - L).mean()]); r = p - c; RUMO.append(r / np.linalg.norm(r))
RUMO = np.array(RUMO)
if len(sys.argv) > 2: import json; json.dump(PONTAS.tolist(), open(SAI + '/pontas.json', 'w'))
print('beira', len(BEIRA) * q, 'm; pontas', len(PONTAS), PONTAS.round(1).tolist(), '%.0f s' % (time.time() - T), flush=True)
porta = np.array([np.cos(np.radians(-40)), np.sin(np.radians(-40))])
def livre(P): P = np.asarray(P); a = P @ porta; return sobe(1.0, 2.0, np.hypot(np.maximum(15.2 - a, 0), P[..., 0] * porta[1] - P[..., 1] * porta[0]))    # 0 no fim da trilha
def ponta(P): return np.exp(-(np.min(np.linalg.norm(np.asarray(P)[..., None, :] - (PONTAS + RUMO * .5), axis=-1), -1) / 1.5) ** 2)
def largura(P): return (.95 + 1.0 * ruido(P, 2.3, 1) + .75 * ponta(P)) * (.35 + .65 * livre(P))
def borda(P): return .46 + .50 * (ruido(P, 1.3, 22) - .5) + .34 * (ruido(P, .45, 23) - .5) + .22 * (ruido(P, .17, 27) - .5)     # em que parte da largura a grama começa: desfiada
def grama(P, d=None): d = em(D, P) if d is None else d; t = d / largura(P); return np.maximum(sobe(-.05, .09, t - borda(P)), sobe(.84, .95, t))
def sulco(P, d):    # onde a terra esticou: riscos curtos e tortos, mais ou menos em volta da raiz, e alguns para fora nas pontas. 0..1
    t = d / largura(P); volta = np.abs(d + .34 * (ruido(P, .8, 31) - .5) + .10 * (ruido(P, .25, 32) - .5) - largura(P) * (.50 + .16 * ruido(P, 3.1, 33))); a = np.exp(-(volta / .040) ** 2) * sobe(.52, .66, ruido(P, .95, 34))
    fio = np.abs(ruido(P, .85, 35) + .22 * (ruido(P, .24, 36) - .5) - .5); b_ = np.exp(-(fio / .045) ** 2) * sobe(.35, .75, ponta(P)) * sobe(.56, .68, ruido(P, .7, 37)); return np.maximum(a, b_) * sobe(.10, .25, t) * sobe(1.0, .82, t)
def lombo(P, d=None, fino=True):
    d = em(D, P) if d is None else d; t = np.clip(d / largura(P), 0, 1.3); alto = (.20 + .20 * ruido(P, 1.7, 2) + .14 * ponta(P)) * (.4 + .6 * livre(P)); g = grama(P, d)
    z = alto * (1 - np.minimum(t, 1)) ** 1.25 * (.72 + .56 * ruido(P, .62, 21)) + .035 * g * sobe(1., .70, t) + .012 - .10 * sobe(.92, 1.16, t)      # escorre em línguas; a grama tem a grossura dela
    if fino: z = z + (.075 * (ruido(P, .30, 3) - .5) + .045 * (ruido(P, .13, 28) - .5)) * (1 - .75 * g) * sobe(1.05, .7, t) - .055 * sulco(P, d)
    return z

class Malha:
    def __init__(s): s.v = []; s.f = []; s.n = 0
    def poe(s, P, N, C, F, simples=0., ceu=1., relva=0., vento=0.):
        P = np.asarray(P, float); k = len(P); r = np.zeros((k, 13)); r[:, :3] = P; r[:, 3:6] = N; r[:, 6:9] = C; r[:, 9] = vento; r[:, 10] = simples; r[:, 11] = ceu; r[:, 12] = relva; s.v.append(r); s.f.append(np.asarray(F, int).reshape(-1, 3) + s.n); s.n += k
    def facetas(s, P, F, C, **m):   # cada triângulo com a normal dele
        P = np.asarray(P, float); F = np.asarray(F, int).reshape(-1, 3); q_ = P[F]; n = np.cross(q_[:, 1] - q_[:, 0], q_[:, 2] - q_[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); m = {a: (np.asarray(x)[F.ravel()] if np.ndim(x) else x) for a, x in m.items()}
        s.poe(q_.reshape(-1, 3), np.repeat(n, 3, 0), np.asarray(C)[F.ravel()] if np.ndim(C) == 2 else C, np.arange(len(F) * 3), **m)
    def bytes(s):
        if not s.v: return struct.pack('<ii', 0, 0)
        v = np.concatenate(s.v); f = np.concatenate(s.f); k = np.zeros(len(v), PONTO); k['p'] = v[:, [0, 2, 1]]; k['n'][:, :3] = np.round(v[:, [3, 5, 4]] * 127); k['c'] = np.round(np.clip(v[:, 6:10], 0, 1) * 255); k['u'] = v[:, 10:]; return struct.pack('<ii', len(v), len(f)) + k.tobytes() + f[:, ::-1].astype('<i4').tobytes()
perto, meio, resto, solido = Malha(), Malha(), Malha(), Malha()

# ---------------------------------------------------------------- lombo de terra
def tapete(passo, sai, altura, tinta, **m):
    k = np.arange(-24, 24, passo); X = np.stack(np.meshgrid(k, k, indexing='ij'), -1).reshape(-1, 2); d = em(D, X); bom = (d > -.35 - passo) & (np.hypot(*X.T) > 5.5) & (d < largura(X) * 1.2 + passo * .6); n = len(k); i, j = np.meshgrid(np.arange(n - 1), np.arange(n - 1), indexing='ij'); a = (i * n + j).ravel(); f = np.stack([a, a + n, a + n + 1, a, a + n + 1, a + 1], 1).reshape(-1, 3); f = f[bom[f].all(1)]; u, inv = np.unique(f, return_inverse=True); X = X[u] + (sorte.random((len(u), 2)) - .5) * passo * .6; f = inv.reshape(-1, 3)
    z = altura(X); e = .05; gx = (altura(X + [e, 0]) - altura(X - [e, 0])) / 2 / e; gy = (altura(X + [0, e]) - altura(X - [0, e])) / 2 / e; nn = np.stack([-gx, -gy, np.ones(len(X))], 1); nn /= np.linalg.norm(nn, axis=1, keepdims=True); c, relva, ceu = tinta(X); sai.poe(np.column_stack([X, z]), nn, c, f, ceu=ceu, relva=relva)
def fundo(X):
    d = np.maximum(em(D, X), 0); s_ = sulco(X, d); g = grama(X, d) * (1 - sobe(.25, .7, s_)); m = ruido(X, .16, 24) * .55 + ruido(X, .5, 25) * .45; seca = sobe(.45, .8, ruido(X, 1.4, 29)) * .5; c = LAMA + (TERRA - LAMA) * sobe(.22, .75, m)[:, None]; c = c + (SECA - c) * seca[:, None]
    franja = np.exp(-((d / largura(X) - borda(X)) / .07) ** 2) * (1 - g); c = c * (1 - .28 * franja[:, None]); return c + (FUNDA - c) * (.75 * s_)[:, None], g, (.60 + .40 * sobe(0, .30, d)) * (1 - .45 * s_) * (1 - .12 * franja)
def visto(X): c, g, u = fundo(X); return c, g, np.maximum(u, .8)
tapete(.11, perto, lombo, fundo); tapete(.21, meio, lombo, fundo); tapete(.42, resto, lambda X: lombo(X, fino=False), visto)
tapete(.36, solido, lambda X: lombo(X, fino=False), fundo)
print('lombo', sum(map(len, perto.f)), '%.0f s' % (time.time() - T), flush=True)

def gira(r, a): return np.array([r[0] * np.cos(a) - r[1] * np.sin(a), r[0] * np.sin(a) + r[1] * np.cos(a)])

# ---------------------------------------------------------------- raízes finas
def tubo(P, r, c, lados=6):
    v = np.gradient(P, axis=0); v /= np.linalg.norm(v, axis=1, keepdims=True); a = np.cross(v, [0, 0, 1.]); a /= np.maximum(np.linalg.norm(a, axis=1, keepdims=True), 1e-6); b_ = np.cross(a, v); t = np.arange(lados) / lados * 2 * np.pi; k = len(P)
    n = (np.cos(t)[None, :, None] * a[:, None] + np.sin(t)[None, :, None] * b_[:, None]).reshape(-1, 3); X = np.repeat(P, lados, 0) + n * np.repeat(r, lados)[:, None]; i, j = np.meshgrid(np.arange(k - 1), np.arange(lados), indexing='ij'); i, j = i.ravel(), j.ravel(); j2 = (j + 1) % lados; f = np.concatenate([np.stack([i * lados + j, i * lados + j2, (i + 1) * lados + j2], 1), np.stack([i * lados + j, (i + 1) * lados + j2, (i + 1) * lados + j], 1)])
    q_ = X[f[0]]; 
    if np.cross(q_[1] - q_[0], q_[2] - q_[0]) @ n[f[0, 0]] < 0: f = f[:, ::-1]
    C_ = np.asarray(c) * (.72 + .28 * (n[:, 2:] * .5 + .5)) * np.repeat(.9 + .2 * sorte.random(k), lados)[:, None]; u = .55 + .45 * sobe(-.02, .16, X[:, 2] - lombo(X[:, :2]))
    for m_ in (perto, meio): m_.poe(X, n, C_, f, simples=1., ceu=u)
finas = 0; usadas = []
for i in sorte.permutation(len(BEIRA)):
    p = BEIRA[i]
    if raio[i] < 8 or livre(p) < .9 or any(np.hypot(*(p - y)) < 2.4 for y in usadas): continue
    usadas.append(p); g = para_fora(p[None])[0]; fora_ = p / np.linalg.norm(p); g = gira(g * .8 + fora_ * .7, (sorte.random() - .5) * .9); g /= np.linalg.norm(g); comp = .8 + 1.1 * sorte.random(); s = np.linspace(0, 1, 30); onda = (np.sin(s * (4 + 4 * sorte.random()) + sorte.random() * 6) * .10 + np.sin(s * (13 + 6 * sorte.random())) * .025) * comp * s; X = p - g * .22 + g * (s * (comp + .22))[:, None] + np.array([-g[1], g[0]]) * onda[:, None]
    if (em(D, X[10:]) < .05).any(): continue
    def fina(X, s, r0, nasce):     # deitada e meio enterrada, inteira até mergulhar (aos pedaços parecia minhoca), engrossa nos nós, afina até sumir na terra
        r = r0 * (1 - .86 * s ** .8) * (1 + .16 * np.sin(s * 23 + sorte.random() * 6)); z = np.maximum(lombo(X), 0) + .016 + r * .45 + nasce * (1 - sobe(0, .22, s)) + .008 * np.sin(s * (9 + 5 * sorte.random()) + sorte.random() * 6) * sobe(.1, .3, s) - .11 * sobe(.60, 1, s); tubo(np.column_stack([X, z]), r, cor('5f422b') * (.85 + .3 * sorte.random()))
    r0 = .026 + .034 * sorte.random() ** 1.5; fina(X, s, r0, .035); finas += 1
    if sorte.random() < .6:     # um ramo
        k = 9 + int(6 * sorte.random()); g2 = gira(g, (.55 + .35 * sorte.random()) * (1 if sorte.random() < .5 else -1)); s2 = np.linspace(0, 1, 18); c2 = comp * (.35 + .25 * sorte.random()); Y = X[k] + g2 * (s2 * c2)[:, None] + np.array([-g2[1], g2[0]]) * (np.sin(s2 * 7 + sorte.random() * 6) * .05 * s2)[:, None]; fina(Y, s2, r0 * .55, 0.)
print('raízes finas', finas)

# ---------------------------------------------------------------- pedras e grãos soltos
fi = (1 + 5 ** .5) / 2; ICO = np.array([(-1, fi, 0), (1, fi, 0), (-1, -fi, 0), (1, -fi, 0), (0, -1, fi), (0, 1, fi), (0, -1, -fi), (0, 1, -fi), (fi, 0, -1), (fi, 0, 1), (-fi, 0, -1), (-fi, 0, 1)]) / np.hypot(1, fi)
IF = np.array([(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)])
def onde(quantos, a, b_, r0=7.):    # lugares a uma distância da raiz, no lombo
    P = BEIRA[raio > r0]; P = P[sorte.integers(len(P), size=quantos * 3)]; x = P + para_fora(P) * (a + (b_ - a) * sorte.random((len(P), 1)) ** 1.4); d_ = em(D, x); return x[(d_ > a * .6) & (d_ < b_ * 1.1) & (livre(x) > .8)][:quantos]
def bola(x, t, c, achata, afunda, saidas, **m):
    e = t * (.75 + .5 * sorte.random(3)) * [1, 1, achata]; V = ICO * e * (.82 + .36 * sorte.random((12, 1))); a = sorte.random() * 6.3; V = np.column_stack([V[:, 0] * np.cos(a) - V[:, 1] * np.sin(a), V[:, 0] * np.sin(a) + V[:, 1] * np.cos(a), V[:, 2]]); V[:, 2] += max(lombo(x[None])[0], 0) + e[2] * (1 - 2 * afunda) + .03; V[:, :2] += x
    k_ = c * (.86 + .22 * (V[:, 2:] - V[:, 2].min()) / np.ptp(V[:, 2]));
    for s in saidas: s.facetas(V, IF, k_, simples=1., ceu=.72 + .28 * (V[:, 2] - V[:, 2].min()) / np.ptp(V[:, 2]), **m)
for i, x in enumerate(onde(150, .06, 1.5)): t = .035 + .13 * sorte.random() ** 2.4; bola(x, t, (cor('8f8a7d') if sorte.random() < .6 else cor('74736f')) * (.85 + .2 * sorte.random()), .72, .32, (perto, meio) if t > .08 else (perto,))
PV = np.concatenate([ICO] + [((ICO[IF[:, a]] + ICO[IF[:, b_]]) / 2) for a, b_ in ((0, 1), (1, 2), (2, 0))]); PV /= np.linalg.norm(PV, axis=1, keepdims=True); i = np.arange(20); PF = np.concatenate([np.stack(k, 1) for k in ((IF[:, 0], 12 + i, 52 + i), (IF[:, 1], 32 + i, 12 + i), (IF[:, 2], 52 + i, 32 + i), (12 + i, 32 + i, 52 + i))])
def grao(x, t, saidas):     # torrãozinho de terra: redondo, irregular, sem quina
    V, F_ = (PV, PF) if t > .05 else (ICO, IF); a = sorte.random(3) * 6; r = 1 + .16 * np.sin(V[:, 0] * 3.1 + a[0]) + .14 * np.sin(V[:, 1] * 3.7 + a[1]) + .12 * np.sin(V[:, 2] * 4.3 + a[2]); e = t * (.8 + .45 * sorte.random(3)) * [1, 1, .78]; Q = V * r[:, None] * e; N_ = V / e; N_ /= np.linalg.norm(N_, axis=1, keepdims=True); h_ = Q[:, 2] / e[2]
    Q = Q + [*x, lombo(x[None])[0] + e[2] * .45]; c = (LAMA + (TERRA * 1.05 - LAMA) * (.3 + .7 * sorte.random())) * (.88 + .16 * h_[:, None])
    for m_ in saidas: m_.poe(Q, N_, c, F_, ceu=np.clip(.76 + .24 * h_, .45, 1))
X = np.concatenate([onde(3200, .03, 1.5, 7.), onde(1500, .35, 1.2, 7.)]); t_ = em(D, X) / largura(X); solto = np.where(t_ < borda(X) + .06, 1., .16)     # na grama chega pouco
for x in X[sorte.random(len(X)) < solto * sobe(.25, .6, ruido(X, .8, 38) + .15)]: t = .014 + .055 * sorte.random() ** 3.2; grao(x, t, (perto, meio) if t > .045 else (perto,))

# ---------------------------------------------------------------- tufos
def tufo(x, alt, folhas, saidas):
    z0 = max(lombo(x[None])[0], 0) + .01; tom = .82 + .3 * sorte.random()
    for _ in range(folhas):
        a = sorte.random() * 2 * np.pi; r = np.array([np.cos(a), np.sin(a)]); l = np.array([-r[1], r[0]]); h_ = alt * (.55 + .55 * sorte.random()); cai = h_ * (.18 + .55 * sorte.random()); w = .010 + .010 * sorte.random() + h_ * .012; p = x + r * sorte.random() * alt * .28; s = np.array([0, .55, 1.]); esp = w * np.array([1, .8, 0]); c = p + r * (cai * s ** 1.8)[:, None]; zz = z0 - .05 + (h_ + .05) * s * (1 - .22 * s); E = np.column_stack([c - l * esp[:, None], zz]); H = np.column_stack([c + l * esp[:, None], zz]); V = np.vstack([E, H[:2]])
        cb, ct = cor('2f6b35'), cor('86b84a'); C_ = np.vstack([cb + (ct - cb) * t for t in s] + [cb + (ct - cb) * t for t in s[:2]]) * tom * (.88 + .24 * sorte.random()); n_ = np.array([r[0] * .25, r[1] * .25, 1.]); n_ /= np.linalg.norm(n_); f = np.array([(0, 3, 4), (0, 4, 1), (1, 4, 2)]); f = np.concatenate([f, f[:, ::-1]]); u = np.r_[s, s[:2]]
        for m_ in saidas: m_.poe(V, n_, C_, f, simples=1., ceu=.62 + .38 * sobe(0, .4, u), vento=.9 * u ** 1.5)
tufos = 0; todos = np.concatenate([onde(170, .03, .30, 6.5), onde(420, 1.0, 2.6, 7.)])
for x in todos:
    if ruido(x[None], 1.6, 14)[0] < .38: continue
    tufo(x, .12 + .22 * sorte.random() ** 1.5, 6 + int(6 * sorte.random()), (perto, meio) if sorte.random() < .5 else (perto,)); tufos += 1
X = onde(5200, .12, 2.2, 6.5); X = X[np.abs(em(D, X) / largura(X) - borda(X) - .03) < .10][:2300]
for x in X: tufo(x, .09 + .17 * sorte.random() ** 1.5, 4 + int(4 * sorte.random()), (perto, meio) if sorte.random() < .35 else (perto,)); tufos += 1     # a franja da grama, debruçada na terra
leivas = 0
for x in onde(160, .12, .8, 7.):    # tufos que subiram junto com a terra, com o torrão deles
    if grama(x[None])[0] > .3 or ruido(x[None], 1.1, 39)[0] < .5: continue
    r = .14 + .14 * sorte.random(); leivas += 1
    for _ in range(4): tufo(x + (sorte.random(2) - .5) * r, .10 + .14 * sorte.random(), 6, (perto, meio)); tufos += 1
print('leivas', leivas)
lug = []
for x in onde(400, .45, 1.0, 6.5):
    if all(np.hypot(*(x - y[:2])) > 3.2 for y in lug): lug.append((*x, sorte.random() * 360, .55 + .5 * sorte.random(), len(lug) % 3))
print('tufos', tufos, 'samambaias e cogumelos', len(lug))
nomes = 'perto meio longe colisor'.split(); saida_ = b''.join(m.bytes() for m in (perto, meio, resto, solido)) + struct.pack('<i', len(lug)) + np.array(lug, '<f4').tobytes(); open(SAI + '/ancia_solo.bytes', 'wb').write(saida_)
print(' '.join(f'{a} {sum(map(len, m.f))}' for a, m in zip(nomes, (perto, meio, resto, solido))), 'triângulos;', len(saida_) // 1024, 'KB', '%.0f s' % (time.time() - T))
