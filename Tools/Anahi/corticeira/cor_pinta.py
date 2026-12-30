"""Pinta o Traje da Corticeira: python Tools/Anahi/corticeira/cor_pinta.py [peça...]   -> Builds/anahi/corticeira/tex/anahi_co_<peça>_cor.png
A peça justa é pintada pelo lugar de cada ponto na pele (metros, z para cima, frente em -y); os enfeites, pela coluna de amostras da esquerda."""
import sys, os, json, time
sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Kaya')
import numpy as np
from PIL import Image
from vq_pinta import rasteriza, espalha
R = 'D:/19 - Zeldexile'; E = R + '/Builds/anahi/corticeira'; SAI = E + '/tex'; os.makedirs(SAI, exist_ok=True); t0 = time.time()
h = lambda s: np.array([int(s[i:i + 2], 16) for i in (0, 2, 4)], np.float32)
VINHO, NOITE, MARF, OURO, OURO_C, OURO_E, CARM = h('6a1f38'), h('3b2536'), h('efe3cf'), h('d9a34a'), h('ffe29a'), h('8a5426'), h('c22a3c')
J = {k: np.array(v) for k, v in json.load(open(R + '/Builds/anahi/a20_rig.json', encoding='utf-8'))['juntas'].items()}
def ss(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(c, cor, a): a = np.clip(a, 0, 1)[..., None]; return c * (1 - a) + cor * a
linha = lambda d, larg, m=.0003: 1 - ss(larg / 2 - m, larg / 2 + m, np.abs(d))
def ouro(c, d, larg): c = mix(c, OURO_E, linha(d, larg + .0012)); return mix(mix(c, OURO, linha(d, larg)), OURO_C, linha(d + larg * .15, larg * .35))
def ponto(c, d, s, passo=.0055, larg=.0009, cor=OURO): return mix(c, cor, linha(d, larg) * (np.abs((s / passo) % 1 - .5) < .32))
def ramo(c, d0, s, L, amp, fase, folha=.013, larg=.0022):
    """um ramo que serpenteia: d0 = distância lateral, s = ao longo (0 a L); folhas dos dois lados, afinando nas pontas"""
    dentro = ss(0, .004, s) * ss(L, L - .004, s); eixo = amp * np.sin(s / L * 2 * np.pi * fase) * ss(0, .03, s); d = d0 - eixo; af = .45 + .55 * np.sin(np.pi * np.clip(s / L, 0, 1)); c = mix(c, OURO, linha(d, larg * af) * dentro); passo = L / max(2, round(L / .040))
    for lado in (-1, 1):
        k = np.floor(s / passo + (lado > 0) * .5); s0 = (k + .5 - (lado > 0) * .5) * passo; u = (d * lado * .82 + (s0 - s) * -.57); v = (d * lado * .57 + (s0 - s) * .82); u = u / folha; g = (u > 0) & (u < 1); lf = .30 * folha * np.sin(np.pi * np.clip(u, 0, 1)) ** .8 * af; c = mix(c, OURO, (g & (s0 > passo * .4) & (s0 < L - passo * .3)) * (1 - ss(lf - .0004, lf + .0002, np.abs(v)))); c = mix(c, OURO_E, (g & (s0 > passo * .4) & (s0 < L - passo * .3)) * linha(v, .0006) * (lf > .0012) * .7)
    return c
def damasco(c, a, b, forca, passo=.030):
    """flores miúdas, um tom acima do pano"""
    k = np.floor(b / passo); a = a / passo + .5 * (k % 2); u = (a % 1 - .5) * 2; v = (b / passo % 1 - .5) * 2; r = np.hypot(u, v); t = np.arctan2(u, v); f = .34 + .20 * np.cos(3 * t); m = 1 - ss(f - .05, f + .05, r); m = m * ss(.06, .12, r); return c * (1 + forca * m[..., None])
def peitoral(P, c):
    x, y, z = P.T; ax = np.abs(x); atras = ss(0, .05, y); topo = 1.232 + .020 * np.exp(-((ax - .078) / .042) ** 2) - .034 * np.exp(-(ax / .030) ** 2) - .022 * atras; baixo = 1.040 - .070 * np.exp(-(ax / .050) ** 2) * (y < 0)
    a = np.arctan2(x, -(y + .01)) * .14; c = np.tile(NOITE, (len(P), 1)); vin = damasco(np.tile(VINHO, (len(P), 1)), a, z, .16); vin = vin * (1 - .16 * ss(.045, .0, z - baixo))[:, None]; c = mix(c, vin, z > baixo)
    p = np.minimum.reduce([topo - .016 - z, z - baixo - .006, .012 + .055 * ss(1.075, 1.20, z) - ax + .010 * ss(1.06, .99, z), -y - .01]); marf = damasco(np.tile(MARF, (len(P), 1)), a, z, -.06, .022); marf = mix(marf, h('cdb79c'), .45 * ss(.008, 0, p)); c = mix(c, marf, p > 0)
    frente = (y < .0) | (ax > .10); d = topo - .0095 - z; c = np.where((z > baixo)[:, None], ouro(c, d, .0020), c)
    for x0, x1, c0 in ((.070, .078, .012), (.098, .100, .012)): f = np.clip((z - 1.050) / .150, 0, 1); xx = x0 + (x1 - x0) * f - c0 * np.sin(np.pi * f); q = (p < -.002) & (z > baixo + .008) & (z < topo - .014) & (y < .02); c = np.where(q[:, None], ouro(c, (ax - xx), .0019), c)
    q = (y > .02) & (z > baixo) ; c = np.where((q & (ax < .030) & (z < topo - .014))[:, None], ponto(ponto(c, ax - .012, z, .010, .0016), ax - .020, z, .010, .0010), c)                                                      # costas: ilhós e cordão
    zz = np.abs(((z - 1.03) / .018) % 1 * 2 - 1) * .012; c = np.where((q & (ax < .014) & (z < topo - .012))[:, None], mix(c, MARF, linha(ax - zz, .0020)), c); return c
def gola(P, c): return np.tile(VINHO, (len(P), 1))
def calca(P, c):
    x, y, z = P.T; ax = np.abs(x); meio = np.exp(-(ax / .05) ** 2) * (y < 0); ca = .962 - .022 * meio; cb = 1.000 - .020 * meio; c = np.tile(NOITE, (len(P), 1)); lx = ax - .091; a = np.arctan2(lx, -(y + .008)); R_ = np.interp(z, [.1, .3, .49, .8], [.045, .055, .060, .092])
    c = c * (1 - .20 * ss(.45, 1., np.abs(np.sin(a + .3)) * (np.cos(a) < 0)))[:, None]; c = np.where((z < .90)[:, None], mix(c, h('241521'), .8 * linha((a - 1.75) * R_, .0012)), c)              # costura do lado
    s = .885 - z; q = (s > 0) & (s < .29) & (a > -.6) & (a < 1.7); c = np.where(q[:, None], ramo(c, (a - .72) * R_, s, .275, .013, 1.5), c)
    b = z > ca; m = damasco(np.tile(MARF, (len(P), 1)), np.arctan2(x, -(y + .01)) * .15, z - .981, -.10, .019); m = mix(m, h('cdb79c'), .5 * np.maximum(ss(.006, 0, z - ca), ss(.006, 0, cb - z))); return np.where(b[:, None], m, c)
def bota(P, c):
    x, y, z = P.T; ax = np.abs(x); fr = ss(.02, -.05, y); lim = .530 + .045 * fr; c = damasco(np.tile(VINHO, (len(P), 1)), np.arctan2(ax - .091, -(y + .008)) * .055, z, .10, .028); a = np.arctan2(ax - .091, -(y + .008)); R_ = np.interp(z, [.1, .3, .49], [.045, .055, .060])
    c = c * (1 - .16 * ss(.16, .09, z))[:, None]; c = np.where((z < lim - .004)[:, None], mix(c, h('3d1020'), .85 * linha((np.abs(a) - 3.0) * R_, .0016)), c); s = .392 - z; q = (s > 0) & (s < .245) & (np.abs(a) < 1.2); c = np.where(q[:, None], ramo(c, (a - .10) * R_, s, .235, .013, 1.3), c)
    m = mix(np.tile(MARF, (len(P), 1)), h('cdb79c'), .5 * ss(.007, 0, z - lim)); return np.where((z > lim)[:, None], m, c)
def pe(P, c):
    x, y, z = P.T; c = np.tile(VINHO, (len(P), 1)); c = c * (1 - .18 * ss(.05, .01, z))[:, None]; b = y + .115 + .010 * np.cos((np.abs(x) - .105) / .035); c = mix(c, h('4a1328'), b < 0); c = ouro(c, b, .0024); d = z - .062 - .35 * (y + .02); q = (y > -.07); return np.where(q[:, None], ponto(c, d, y, .006, .0011), c)
def tornozelo(P, c): return np.tile(MARF, (len(P), 1))
def ao_longo(P):
    r = np.full(len(P), -9.); lat = np.zeros(len(P))
    for s, L_ in ((1, 'Left'), (-1, 'Right')):
        a, b, d = J[L_ + 'Arm'], J[L_ + 'ForeArm'], J[L_ + 'Hand']; t1 = (P - a) @ (b - a) / ((b - a) @ (b - a)); t2 = 1 + (P - b) @ (d - b) / ((d - b) @ (d - b)); q = P[:, 0] * s > 0; r[q] = np.where(t1[q] < 1, t1[q], np.maximum(t2[q], 1))
    return r
def luva(P, c):
    t = ao_longo(P); c = np.tile(NOITE, (len(P), 1)); c = mix(c, MARF, (t > .56) & (t < .66)); v = np.tile(VINHO, (len(P), 1)); v = np.where((np.abs((t - 1.66) / .16) < 1)[:, None], ouro(v, (np.abs(t - 1.66) - .15) * .222, .0016), v); return mix(c, v, (t > 1.42) & (t < 1.90))
TAG = dict(peitoral=peitoral, gola=gola, calca=calca, bota=bota, pe=pe, tornozelo=tornozelo, luva=luva)
# ---------------------------------------------------------------- amostras dos enfeites
def folha_petala(H, W, cores):
    v = (1 - (np.arange(H) + .5) / H)[:, None] * np.ones(W); u = np.ones((H, 1)) * ((np.arange(W) + .5) / W * 2 - 1); t = 1 - v; t = 1 - t                                      # t=0 na base (v=1), 1 na ponta
    t = np.linspace(0, 1, H)[:, None] * np.ones(W); a, b, c_ = [h(q) for q in cores]; c = np.tile(b, (H, W, 1)); c = mix(c, a, 1 - ss(0, .42, t)); c = mix(c, c_, ss(.55, 1, t)); esc = a * .82
    c = mix(c, esc, .55 * np.exp(-(u / .035) ** 2) * (1 - ss(.55, .95, t)))
    for k in range(9): t0_ = .06 + k * .085; d = t - (t0_ + .16 * np.abs(u) ** 1.25); c = mix(c, esc, .30 * np.exp(-(d / .0055) ** 2) * ss(.95, .6, np.abs(u)))
    g = h('f0bd60'); d = np.abs(u) - .60 * np.cos(np.pi / 2 * np.clip((t - .30) / .60, -1, 1)) ** .8; c = mix(c, g, .9 * (1 - ss(.012, .022, np.abs(d))) * (t > .34) * (t < .86)); r = np.hypot(u * .5, t - .885); c = mix(c, g, .9 * (1 - ss(.016, .020, r))); return c
def amostras(T):
    im = np.zeros((T, T // 4, 3), np.float32); q = T // 8
    im[:T // 2] = folha_petala(T // 2, T // 4, ('6b1226', 'c4283d', 'ea5563')); im[T // 2:T // 2 + T // 4, :q] = folha_petala(T // 4, q, ('b79a86', 'eadac4', 'f7eedf'))
    g = np.linspace(1, 0, q)[:, None] * np.ones(q); o = np.tile(OURO_E, (q, q, 1)); o = mix(o, OURO, ss(.12, .34, g)); o = mix(o, OURO_C, ss(.60, .68, g) * ss(.92, .84, g)); im[T // 2:T // 2 + q, q:2 * q] = o
    yy, xx = np.mgrid[1:-1:q * 1j, -1:1:q * 1j]; e = np.tile(h('6b3fc4'), (q, q, 1)); e = mix(e, h('b79bff'), ss(-.2, -.8, yy)); e = mix(e, h('3f2191'), ss(.2, .9, yy) * .7); e = mix(e, h('ffffff'), 1 - ss(.16, .22, np.hypot(xx + .28, yy - .38))); im[T // 2 + q:T // 2 + 2 * q, q:2 * q] = e
    im[T - 2 * q:T - q, :q] = VINHO; im[T - 2 * q:T - q, q:2 * q] = NOITE; im[T - q:, :q] = h('3a2226'); im[T - q:, q:2 * q] = MARF; return im
TAM = dict(peitoral=2048, calca=2048, botas=2048, luvas=2048, diadema=1024)
def pinta(peca):
    T = TAM[peca]; img = np.zeros((T, T, 3), np.float32); tem = np.zeros((T, T), bool); z = np.load(E + '/%s.npz' % peca); F, UV, tag, tags = z['F'], z['UV'], z['tag'], z['tags']; T2 = min(T * 2, 4096); k = T2 // T
    for i, nome in enumerate(tags):
        if not nome: continue
        q = tag == i; A, on = rasteriza(UV[q] * T2 - .5, z['pos'][F[q]].astype(np.float32), T2); c = np.zeros((T2, T2, 3), np.float32); c[on] = TAG[nome](A[on].astype(np.float64), None); w = on.reshape(T, k, T, k).sum((1, 3)); c = (c * on[..., None]).reshape(T, k, T, k, 3).sum((1, 3)) / np.maximum(w, 1)[..., None]; q = w > 0; img[q] = c[q]; tem |= q
    if tem.any(): img = espalha(img, tem).astype(np.float32)
    img = img[::-1].copy(); img[:, :T // 4] = amostras(T); Image.fromarray(np.clip(img + .5, 0, 255).astype(np.uint8)).save('%s/anahi_co_%s_cor.png' % (SAI, peca)); print('[pinta] %s %d (%.0f s)' % (peca, T, time.time() - t0), flush=True)
quais = sys.argv[1:] or ['peitoral', 'calca', 'botas', 'luvas', 'diadema']
for q in quais: pinta(q)
