"""Pinta a biblioteca de matérias do mundo: madeira, tinta, pedra, telha, reboco, ferro, palhinha, tecido, rocha, chão da
lapa, feno e musgo. Cada uma é um quadrado que se repete sem emenda e nasce de um relevo em metros: dele saem a cor
(multiplicador, 0,5 = 1), a altura, a inclinação da superfície, a sombra das frestas e uma máscara de desgaste.
Uso: python materia.py [previa pasta]   grava Resources/World/Materia/cor.png e relevo.png (uma faixa com as 12 fatias)."""
import os, sys, time
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from PIL import Image
AQUI = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(os.environ.get('ZX_MUNDO') or os.path.join(AQUI, '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'World'), 'Materia')
N = 1024; Y, X = np.meshgrid((np.arange(N) + .5) / N, (np.arange(N) + .5) / N, indexing='ij')  # u para a direita, v para cima

def gn(x, y, fx, fy, s):  # ruído de gradiente periódico, de -1 a 1
    r = np.random.default_rng(s); a = r.random((fy, fx)) * 6.2832; gx, gy = np.cos(a), np.sin(a); x, y = (x % 1) * fx, (y % 1) * fy
    i, j = np.floor(x).astype(int), np.floor(y).astype(int); u, v = x - i, y - j; w = lambda t: t * t * t * (t * (t * 6 - 15) + 10); p, q = w(u), w(v)
    def c(di, dj): I, J = (i + di) % fx, (j + dj) % fy; return gx[J, I] * (u - di) + gy[J, I] * (v - dj)
    return 1.45 * ((c(0, 0) * (1 - p) + c(1, 0) * p) * (1 - q) + (c(0, 1) * (1 - p) + c(1, 1) * p) * q)
def fbm(x, y, fx, fy, s, o=4, g=.5): return sum(g ** k * gn(x, y, fx * 2 ** k, fy * 2 ** k, s + 31 * k) for k in range(o)) / sum(g ** k for k in range(o))
def ss(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
_f = np.fft.fftfreq(N)[:, None] ** 2 + np.fft.rfftfreq(N)[None] ** 2
def borra(h, s): return np.fft.irfft2(np.fft.rfft2(h) * np.exp(-2 * np.pi ** 2 * s * s * _f), s=(N, N))
def voro(n, s, ax=1., x=X, y=Y, k=2, jit=1.):  # células periódicas; ax estica no v
    r = np.random.default_rng(s); m = max(1, int(round((n * ax) ** .5))); l = max(1, int(round(n / m))); gx, gy = np.meshgrid(np.arange(m), np.arange(l))
    p = np.stack([(gx.ravel() + .5 + jit * (r.random(m * l) - .5)) / m, (gy.ravel() + .5 + jit * (r.random(m * l) - .5)) / l], 1) % 1
    q = p.reshape(l, m, 2); bx, by = x % 1, y % 1; cx, cy = np.floor(bx * m).astype(int), np.floor(by * l).astype(int); D = np.full((N, N, k), 9.); I = np.zeros((N, N, k), int)
    for dj in range(-2, 3):
        for di in range(-2, 3):
            a, b = (cx + di) % m, (cy + dj) % l; w = q[b, a]; ex = (bx - w[..., 0] + .5) % 1 - .5; ey = ((by - w[..., 1] + .5) % 1 - .5) / ax; d = np.hypot(ex, ey); j = b * m + a
            if k > 1: seg = (d < D[..., 1]) & (d >= D[..., 0]); D[..., 1] = np.where(seg, d, D[..., 1]); I[..., 1] = np.where(seg, j, I[..., 1])
            pri = d < D[..., 0]
            if k > 1: D[..., 1] = np.where(pri, D[..., 0], D[..., 1]); I[..., 1] = np.where(pri, I[..., 0], I[..., 1])
            D[..., 0] = np.where(pri, d, D[..., 0]); I[..., 0] = np.where(pri, j, I[..., 0])
    return D, I, p, r
def perto(x, y, p): dx = (x - p[..., 0] + .5) % 1 - .5; dy = (y - p[..., 1] + .5) % 1 - .5; return dx, dy
def mistura(a, b, t): t = np.asarray(t)[..., None]; return np.asarray(a) * (1 - t) + np.asarray(b) * t
def rgb(*c): return np.broadcast_to(np.array(c, float), (N, N, 3))

def facetas(n, s, inc, ax=1.):  # planos lascados a talhadeira: cada célula inclina para um lado
    d, i, p, r = voro(n, s, ax); t = r.normal(0, inc, (len(p), 2)); b = r.random(len(p)); dx, dy = perto(X, Y, p[i[..., 0]])
    dx2, dy2 = perto(X, Y, p[i[..., 1]]); f = lambda k, a, c: t[i[..., k], 0] * a + t[i[..., k], 1] * c + b[i[..., k]] * inc * .06
    h0, h1 = f(0, dx, dy), f(1, dx2, dy2); w = ss(d[..., 1] - d[..., 0], 0, .012); return h0 * (.5 + .5 * w) + h1 * (.5 - .5 * w), b[i[..., 0]], d[..., 1] - d[..., 0]

# Cada matéria devolve: altura em metros, cor multiplicadora, máscara (0 a 1) e o lado do quadrado em metros.
def madeira(tinta=False):
    L = 2.; torto = .020 * fbm(X, Y, 3, 2, 5, 3); r = np.random.default_rng(17); x, y = X + torto, Y + 0.; olho = np.zeros((N, N)); aro = np.zeros((N, N))
    for k in range(9):  # nós: os veios desviam e se fecham em volta
        c = r.random(2); raio = r.uniform(.006, .015); dx, dy = perto(X, Y, c); q = np.hypot(dx, dy * .52); a = np.exp(-(q / (raio * 2.6)) ** 2)
        x = x + a * dx * -.85; olho = np.maximum(olho, ss(q, raio * 1.15, raio * .5)); aro = np.maximum(aro, np.exp(-((q - raio * 1.2) / (raio * .28)) ** 2))
    anel = x * 26 + 1.3 * gn(X, Y, 5, 1, 9) + .5 * gn(x, Y, 14, 2, 11); s = anel - np.floor(anel); tarde = ss(s, .35, .93) * (1 - ss(s, .95, 1.))
    fibra = .55 * gn(x, Y, 190, 5, 21) + .45 * gn(x, Y, 380, 11, 22); poro = ss(gn(x, Y, 300, 16, 23), .38, .75); veio = gn(x, Y, 62, 3, 24)
    racha = ss(-np.abs(gn(x, Y, 9, 1, 40)), -.030, -.004) * ss(gn(X, Y, 6, 3, 41), .10, .42)
    h = .0010 * tarde + .0007 * fibra - .0011 * poro + .0007 * veio - .0052 * racha - .0016 * aro + .0010 * olho + .0012 * fbm(X, Y, 4, 3, 44, 2)
    t = .62 * tarde + .20 * (fibra * .5 + .5) + .30 * (veio * .5 + .5)
    c = mistura((1.18, 1.13, 1.04), (.74, .66, .58), np.clip(t, 0, 1)); c = c * (1 + .13 * fbm(X, Y, 3, 1, 51, 3))[..., None] * (1 - .30 * poro - .60 * racha)[..., None]
    c = mistura(c, rgb(.52, .40, .32), .85 * olho + .55 * aro)
    if not tinta: return h, c, np.clip(poro * .4 + racha + aro * .5, 0, 1), L
    # demãos grossas: o pincel corre com a tábua, a tinta trinca e solta em lascas compridas
    pincel = .5 * gn(X + .004 * gn(X, Y, 9, 9, 60), Y, 120, 3, 61) + .5 * gn(X, Y, 260, 7, 62); campo = fbm(X, Y, 5, 3, 66, 4) + .42 * gn(x, Y, 46, 4, 67) + .15 * gn(X, Y, 90, 40, 68)
    solta = ss(campo, .40, .435); beira = ss(campo, .30, .40) * (1 - solta); d, i, p, rr = voro(420, 70, .30, X + .008 * gn(X, Y, 12, 12, 71)); trinca = ss(d[..., 1] - d[..., 0], .0030, .0008) * ss(campo, .02, .34)
    ht = .0021 + .0004 * pincel + .30 * h; H = np.where(solta > .5, h, ht) * 1.; H = borra(h * solta + ht * (1 - solta), .6) - .0009 * trinca * (1 - solta) - .003 * racha
    ct = np.repeat((1. + .10 * pincel + .10 * fbm(X, Y, 3, 2, 73, 3) + .12 * beira - .28 * trinca - .30 * racha)[..., None], 3, 2) * np.array([1., 1., 1.]); return H, mistura(ct, c, solta), solta, L

def pedra():
    a, ta, _ = facetas(34, 3, .17); b, tb, eb = facetas(210, 4, .17); g = fbm(X, Y, 14, 14, 5, 5, .55); fossa = ss(gn(X, Y, 70, 70, 7), .42, .78) * ss(fbm(X, Y, 6, 6, 8, 2), -.1, .35)
    w = X + .02 * fbm(X, Y, 5, 5, 9, 3); fenda = ss(-np.abs(gn(w, Y + .02 * fbm(X, Y, 5, 5, 10, 3), 4, 4, 11)), -.011, -.001) * ss(fbm(X, Y, 5, 5, 12, 2), -.05, .22)
    h = a * .8 + b * .28 + .0050 * g - .0036 * fossa - .0055 * fenda; t = 1 + .16 * (ta - .5) + .15 * (tb - .5) + .20 * g; quina = ss(eb, .012, .002)
    c = np.stack([t * 1.02, t, t * .985], 2) * (1 - .18 * fossa - .13 * fenda + .10 * quina)[..., None]; oc = ss(fbm(X, Y, 3, 3, 14, 4), .08, .42); c = mistura(c, c * np.array([1.12, .97, .78]), .7 * oc)
    liq = ss(fbm(X, Y, 9, 9, 15, 4) + .3 * gn(X, Y, 60, 60, 16), .30, .40); return h, c, liq, 2.

def telha():
    g = fbm(X, Y, 30, 18, 3, 4); risco = gn(X, Y, 150, 4, 4); poro = ss(gn(X, Y, 120, 120, 5), .45, .8); faixa = gn(X, Y, 2, 7, 6); lasca, tl, _ = facetas(60, 9, .05); so = ss(fbm(X, Y, 6, 6, 10, 3), .22, .34)
    h = .0010 * g + .0005 * risco - .0014 * poro + so * lasca * .35 - .0016 * so; t = 1 + .16 * g + .09 * risco + .18 * faixa - .20 * poro
    c = np.stack([t * 1.03, t * (.97 + .05 * faixa), t * (.93 + .08 * faixa)], 2); c = mistura(c, c * np.array([1.12, 1.05, .98]), so); return h, c, ss(fbm(X, Y, 8, 8, 11, 4) + .25 * gn(X, Y, 90, 90, 12), .26, .36), 2.

def reboco():
    d, i, p, r = voro(60, 3); a = (r.random(len(p)) * 3.1416)[i]; f = lambda k: gn(X * 2 * np.round(np.cos(a[..., k])) + Y * np.round(np.sin(a[..., k]) * 3), Y * 3 * np.round(np.cos(a[..., k])) - X * np.round(np.sin(a[..., k]) * 2), 8, 40, 5)
    w = ss(d[..., 1] - d[..., 0], 0, .03) * .5 + .5; colher = f(0) * w + f(1) * (1 - w); g = fbm(X, Y, 5, 5, 6, 5); areia = gn(X, Y, 330, 330, 7)
    q, _, _, _ = voro(46, 8, 1., X + .012 * fbm(X, Y, 8, 8, 9, 3), Y + .012 * fbm(X, Y, 8, 8, 10, 3)); trinca = ss(q[..., 1] - q[..., 0], .0032, .0006) * ss(fbm(X, Y, 3, 3, 11, 3), .05, .30)
    campo = fbm(X, Y, 4, 4, 12, 5, .55); caiu = ss(campo, .47, .485); beira = ss(campo, .41, .47) * (1 - caiu); fund, tf, ef = facetas(150, 13, .10, .6)
    h = .0030 * g + .0011 * colher + .00035 * areia - .0028 * trinca; h = h * (1 - caiu) + (fund * .30 - .011) * caiu; t = 1 + .06 * colher + .07 * g + .03 * areia - .30 * trinca + .06 * beira
    c = np.repeat(t[..., None], 3, 2) * np.array([1., .995, .985]); adobe = np.stack([.80 + .20 * (tf - .5), .62 + .16 * (tf - .5), .47 + .12 * (tf - .5)], 2) * (.92 + .5 * ss(ef, 0, .02) * .16)[..., None]
    return h, mistura(c, adobe, caiu), caiu, 2.

def ferro():
    d, i, p, r = voro(520, 3); am = ss(d[..., 0], .045, .0); g = fbm(X, Y, 20, 20, 5, 4); fu = ss(fbm(X, Y, 5, 5, 6, 5) + .2 * gn(X, Y, 80, 80, 7), .18, .42); casca = gn(X, Y, 140, 140, 8)
    h = -.0032 * am + .0008 * g + fu * (.0012 * casca); t = 1 + .22 * (1 - am) - .12 + .12 * g; c = np.stack([t, t, t * 1.02], 2); return h, mistura(c, np.stack([1.55 + .5 * casca, .95 + .3 * casca, .62 + .15 * casca], 2), fu * .8), fu, 1.

def palhinha():  # fibra trançada em xadrez, de dois em dois
    f = 32; x, y = X * f, Y * f; i, j = np.floor(x).astype(int), np.floor(y).astype(int); u, v = x - i - .5, y - j - .5; cima = ((i + j) % 2) == 0; r = np.random.default_rng(4).random((f, f))
    a = np.sqrt(np.clip(1 - (2.05 * u) ** 2, 0, 1)) * (.62 + .38 * np.cos(v * 3.1)); b = np.sqrt(np.clip(1 - (2.05 * v) ** 2, 0, 1)) * (.62 + .38 * np.cos(u * 3.1)); al = np.where(cima, a, b)
    fio = np.where(cima, gn(X, Y, 320, 12, 5), gn(X, Y, 12, 320, 6)); h = .0052 * al + .0006 * fio; t = .62 + .48 * al + .10 * fio + .24 * (r[j % f, i % f] - .5); c = np.stack([t * 1.03, t, t * .90], 2); return h, c, 1 - ss(al, .15, .5), 1.

def tecido():
    f = 128; u, v = np.sin(X * f * 3.14159), np.sin(Y * f * 3.14159); fio = np.where((np.floor(X * f) + np.floor(Y * f)) % 2 == 0, np.abs(u) * (.6 + .4 * np.abs(v)), np.abs(v) * (.6 + .4 * np.abs(u)))
    grosso = gn(X, Y, 128, 6, 3) * .5 + gn(X, Y, 6, 128, 4) * .5; ruga = fbm(X, Y, 3, 3, 5, 4); h = .0011 * fio + .0006 * grosso + .0060 * ruga; t = .84 + .20 * fio + .12 * grosso + .14 * ruga
    return h, np.repeat(t[..., None], 3, 2), ss(ruga, .1, .5), 1.

def rocha():  # calcário da lapa, 4 m: camadas roídas pela água, blocos fraturados e bordas gastas
    wx, wy = X + .045 * fbm(X, Y, 3, 3, 3, 5), Y + .040 * fbm(X, Y, 3, 4, 4, 5); s = wy * 9 + 1.5 * gn(X, Y, 3, 2, 5) + .5 * gn(X, Y, 7, 6, 15); k = np.floor(s).astype(int) % 9; fr = s - np.floor(s); r = np.random.default_rng(6).random(9)
    some = ss(fbm(X, Y, 4, 5, 16, 4), -.16, .24); largo = .10 + .10 * (gn(X, Y, 12, 10, 17) * .5 + .5); sobe = ss(fr, 1 - largo, 1.); degrau = r[k] * (1 - sobe) + r[(k + 1) % 9] * sobe; junta = np.exp(-((fr - .97) / (.05 * (.5 + some))) ** 2) * some
    a, ta, ea = facetas(46, 7, .30, .7); b, tb, eb = facetas(330, 8, .24, .8); cc, tc, ec = facetas(1500, 18, .20, .8); g = fbm(X, Y, 9, 9, 9, 6, .58); goteira = gn(wx, Y, 26, 2, 10); oco = ss(gn(X, Y, 34, 30, 13), .46, .78) * some
    q, _, _, _ = voro(26, 19, .6, wx + .02 * fbm(X, Y, 14, 14, 20, 3), wy + .02 * fbm(X, Y, 14, 14, 21, 3)); fenda = ss(q[..., 1] - q[..., 0], .0062 * (.3 + some), .0008) * ss(fbm(X, Y, 5, 5, 12, 3), .06, .34)
    h = .070 * degrau + .8 * a + .36 * b + .22 * cc + .030 * g + .007 * goteira - .010 * junta - .011 * fenda - .012 * oco; t = 1 + .18 * (ta - .5) + .16 * (tb - .5) + .10 * (tc - .5) + .26 * g + .16 * (degrau - .5) + .07 * goteira
    q = ss(eb, .010, .001); c = np.stack([t * 1.01, t, t * .98], 2) * (1 - .10 * junta - .15 * fenda - .12 * oco + .08 * q)[..., None]; oc = ss(fbm(X, Y, 3, 5, 14, 4), .05, .40)
    return h, mistura(c, c * np.array([1.14, .97, .76]), .75 * oc), np.clip(fenda + junta, 0, 1), 4.

def chao_lapa():  # terra batida com seixos meio enterrados, 4 m
    g = fbm(X, Y, 7, 7, 3, 6, .55); onda = gn(X + .02 * g, Y + .02 * fbm(X, Y, 5, 5, 4, 3), 5, 26, 5); h = .016 * g + .004 * onda + .0016 * gn(X, Y, 240, 240, 6); c = np.stack([1 + .20 * g + .05 * onda, .985 + .19 * g + .05 * onda, .95 + .18 * g + .05 * onda], 2); m = np.zeros((N, N)); molde = ss(fbm(X, Y, 4, 4, 7, 3), -.30, .25)
    for n, s, fr, al in ((60, 11, .30, .030), (420, 12, .34, .017), (1900, 13, .30, .009)):
        d, i, p, r = voro(n, s, 1., X, Y, 1, .9); i = i[..., 0]; q = r.random((len(p), 5)); dx, dy = perto(X, Y, p[i]); an = q[i, 0] * 3.1416; ca, sa = np.cos(an), np.sin(an); raio = (.55 + .65 * q[i, 1]) * fr / n ** .5; u, v = (dx * ca + dy * sa) / raio, (dy * ca - dx * sa) / (raio * (.58 + .34 * q[i, 2]))
        w = 1 - (np.abs(u) ** 2.5 + np.abs(v) ** 2.5) + .20 * gn(X, Y, 40, 40, s + 5); ha = (q[i, 3] < .20 + .62 * molde); pe = np.clip(w, 0, 1) ** .55 * ha; vala = np.exp(-np.clip(-w, 0, 9) * 5.5) * ha * (w <= 0)
        h = np.where(pe > 0, np.maximum(h, h * .4 + al * pe), h - vala * al * .22); tm = .80 + .52 * q[i, 4] + .16 * gn(X, Y, 60, 60, s + 9); cor = np.stack([tm * (1.02 + .10 * (q[i, 2] - .5)), tm, tm * (1.0 - .16 * (q[i, 2] - .5))], 2); b = ss(pe, .05, .42); c = mistura(c * (1 - .34 * vala)[..., None], cor, b); m = np.maximum(m, b)
    return h, c, m, 4.

def feno():
    h = np.zeros((N, N)); c = np.ones((N, N, 3)) * .55
    for k, (fx, fy, dx, dy) in enumerate(((60, 5, 0, 0), (52, 5, 1, 0), (56, 5, -1, 0), (48, 6, 2, 0), (54, 6, -2, 1), (60, 5, 1, 1))):
        x, y = X * 1 + dx * Y, Y + dy * 0; q = gn(x, y, fx, fy, 11 + k); f = np.clip(1 - np.abs(q) / .20, 0, 1) ** .6 * ss(gn(x, y, fx // 4, fy, 41 + k), -.25, .15); z = f * (.4 + .12 * k); cima = z > h; h = np.where(cima, z, h)
        t = .72 + .42 * f + .18 * gn(x, y, fx, 9, 71 + k); c = np.where(cima[..., None], np.stack([t * 1.05, t, t * .84], 2), c)
    return borra(h, .7) * .016, c * (.66 + .42 * h / h.max())[..., None], 1 - ss(h, .1, .4), 1.

def musgo():
    d, i, p, r = voro(900, 3); t = np.clip(1 - d[..., 0] / .030, 0, 1) ** .7 * (.6 + .4 * r.random(len(p))[i[..., 0]]); g = fbm(X, Y, 8, 8, 5, 3); f = gn(X, Y, 210, 210, 6) * .6 + gn(X, Y, 420, 420, 7) * .4
    h = .012 * t + .010 * g + .0030 * f; v = .72 + .38 * t + .22 * f + .20 * g; return h, np.stack([v * (1 + .16 * g), v, v * (.86 - .10 * g)], 2), ss(t, .2, .8), 1.

def tinta(): return madeira(True)
LISTA = [madeira, tinta, pedra, telha, reboco, ferro, palhinha, tecido, rocha, chao_lapa, feno, musgo]
def faz(k):
    h, c, m, L = LISTA[k](); d = L / N; gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * d); gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * d); n = np.stack([-gx, -gy, np.ones_like(h)], 2); n /= np.linalg.norm(n, axis=2, keepdims=True)
    fresta = sum(np.clip((borra(h, s) - h) / (s * d * .42), -.6, 1.4) for s in (2., 6., 18.)) / 3; fresta = np.clip(1 - .85 * np.clip(fresta, 0, 1), 0, 1); a = np.percentile(h, [.5, 99.5]); alt = np.clip((h - a[0]) / (a[1] - a[0]), 0, 1); c = c / c.mean((0, 1)).mean()
    cor = np.dstack([np.clip(c * .5, 0, 1), alt]); rel = np.dstack([n[..., 0] * .5 + .5, n[..., 1] * .5 + .5, fresta, np.clip(m, 0, 1)]); f = lambda q: (q[::-1] * 255 + .5).astype(np.uint8); return k, f(cor), f(rel), a

if __name__ == '__main__':
    t0 = time.time(); os.makedirs(OUT, exist_ok=True)
    with ProcessPoolExecutor(6) as e: r = sorted(e.map(faz, range(len(LISTA))), key=lambda q: q[0])
    for k, _, _, a in r: print(k, LISTA[k].__name__, 'relevo %.1f a %.1f mm' % (a[0] * 1000, a[1] * 1000))
    if 'previa' in sys.argv:
        P = sys.argv[sys.argv.index('previa') + 1]; q = []; base = [(.62, .43, .26), (.34, .52, .42), (.55, .53, .49), (.72, .38, .24), (.86, .81, .70), (.30, .31, .34), (.78, .60, .34), (.70, .24, .18), (.62, .60, .55), (.50, .41, .30), (.82, .66, .32), (.34, .46, .18)]
        for k, c, l, _ in r:
            c, l = c / 255., l / 255.; nx, ny = l[..., 0] * 2 - 1, l[..., 1] * 2 - 1; nz = np.sqrt(np.clip(1 - nx * nx - ny * ny, 0, 1)); luz = np.clip(nx * -.50 + ny * .52 + nz * .69, 0, 1); im = c[..., :3] * 2 * np.array(base[k]) * (.42 + .80 * luz)[..., None] * (.35 + .65 * l[..., 2])[..., None]
            q.append(Image.fromarray((np.clip(im, 0, 1) * 255).astype(np.uint8)).resize((512, 512), Image.LANCZOS))
        t = Image.new('RGB', (2048, 1536)); [t.paste(m, (i % 4 * 512, i // 4 * 512)) for i, m in enumerate(q)]; t.save(os.path.join(P, 'materia.jpg'), quality=92)
    Image.fromarray(np.concatenate([q[1] for q in r]), 'RGBA').save(os.path.join(OUT, 'cor.png'), compress_level=4); Image.fromarray(np.concatenate([q[2] for q in r]), 'RGBA').save(os.path.join(OUT, 'relevo.png'), compress_level=4); print('pronto', round(time.time() - t0, 1), 's')
