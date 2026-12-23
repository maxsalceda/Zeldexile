"""a35 (Python comum): pinta as texturas da Anahí. python Tools/Anahi/a35_pinta.py -> Builds/anahi/tex/anahi_*_cor.png"""
import os, sys, time
import numpy as np
from PIL import Image, ImageFilter
R = 'D:/19 - Zeldexile'; OUT = R + '/Builds/anahi'; TEX = OUT + '/tex'; os.makedirs(TEX, exist_ok=True); K = R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/'; t0 = time.time(); SO = sys.argv[1:]; faz = lambda k: not SO or k in SO
z = np.load(OUT + '/a34.npz'); PELE = np.array([250, 204, 186.]); TIJOLO = np.array([143, 67, 66.]); CORDAO = np.array([170, 148, 124.]); MALHA = np.array([74, 50, 66.])
def raster(uv, attr, n, ordem=None):
    """attr interpolado por texel (n x n, linha 0 em cima); triângulos com meio texel de sobra"""
    out = np.full((n, n, attr.shape[2]), np.nan, np.float32); p = np.stack([uv[..., 0] * n - .5, (1 - uv[..., 1]) * n - .5], 2); ids = np.arange(len(p)) if ordem is None else ordem
    a, b, c = p[ids, 0], p[ids, 1], p[ids, 2]; de = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1]); ok = np.abs(de) > 1e-7; ids, a, b, c, de = ids[ok], a[ok], b[ok], c[ok], de[ok]
    lo = np.floor(np.minimum(np.minimum(a, b), c) - .6).astype(int); hi = np.ceil(np.maximum(np.maximum(a, b), c) + .6).astype(int); lad = (hi - lo + 1).max(1); ini = 0
    for s in (4, 8, 16, 32, 64, 128, 512, 2048):
        k = np.nonzero((lad <= s) & (lad > ini))[0]; ini = s
        for g in range(0, len(k), max(1, 400000 // (s * s))):
            j = k[g:g + max(1, 400000 // (s * s))]; yy, xx = np.mgrid[0:s, 0:s]; X = lo[j, 0][:, None, None] + xx; Y = lo[j, 1][:, None, None] + yy; A_, B_, C_, D_ = a[j], b[j], c[j], de[j]
            w1 = ((X - A_[:, 0, None, None]) * (C_[:, 1] - A_[:, 1])[:, None, None] - (C_[:, 0] - A_[:, 0])[:, None, None] * (Y - A_[:, 1, None, None])) / D_[:, None, None]
            w2 = ((B_[:, 0] - A_[:, 0])[:, None, None] * (Y - A_[:, 1, None, None]) - (X - A_[:, 0, None, None]) * (B_[:, 1] - A_[:, 1])[:, None, None]) / D_[:, None, None]; w0 = 1 - w1 - w2
            L = np.stack([np.linalg.norm(C_ - B_, axis=1), np.linalg.norm(A_ - C_, axis=1), np.linalg.norm(B_ - A_, axis=1)], 1); m = .75 * L / np.abs(D_)[:, None]
            de_ = (w0 >= -m[:, 0, None, None]) & (w1 >= -m[:, 1, None, None]) & (w2 >= -m[:, 2, None, None]) & (X >= 0) & (Y >= 0) & (X < n) & (Y < n); t, y, x = np.nonzero(de_); w = np.stack([w0[t, y, x], w1[t, y, x], w2[t, y, x]], 1); out[Y[t, y, x], X[t, y, x]] = np.einsum('ij,ijk->ik', w, attr[ids[j[t]]])
    return out
def espalha(img, cheio, voltas=24):
    """estende a cor para fora das ilhas"""
    img, cheio = img.copy(), cheio.copy()
    for _ in range(voltas):
        s = np.zeros_like(img); c = np.zeros(cheio.shape, np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)): f = np.roll(cheio, (dy, dx), (0, 1)); s += np.roll(img, (dy, dx), (0, 1)) * f[..., None]; c += f
        k = ~cheio & (c > 0); img[k] = s[k] / c[k][:, None]; cheio |= k
    return img
def grava(nome, a): Image.fromarray(np.clip(a + .5, 0, 255).astype(np.uint8)).save('%s/anahi_%s_cor.png' % (TEX, nome)); print('[a35] %s %s (%.0f s)' % (nome, a.shape[:2], time.time() - t0), flush=True)
def abre(nome): return np.asarray(Image.open(K + 'kaya_%s_cor.png' % nome).convert('RGB')).astype(np.float32)
sv = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
mix = lambda a, b, t: a + (b - a) * t[..., None]
# ---------------- corpo e mãos
for nome, mi in (('corpo', 0), ('maos', 2)):
    if not faz(nome): continue
    im = abre(nome); n = len(im); k = z['cm'] == mi; F, uv = z['cF'][k], z['cuv'][k]
    if not k.any(): print('sem', nome); continue
    P = raster(uv, np.concatenate([z['cX'][F], z['cb'][F][..., None]], 2).astype(np.float32), n); cheio = ~np.isnan(P[..., 0]); P = np.nan_to_num(P); x, y, h, bra = P[..., 0], P[..., 1], P[..., 2], P[..., 3]
    pano = im[..., 2] > im[..., 0] + 8; pele = ~pano; base = np.median(im[pele & cheio], 0); r = np.clip(im / base, .3, 1.5); lum = r.mean(2)
    forca = .55 if nome == 'maos' else .30; tronco = (1 - sv(np.abs(h - 1.16), .17, .22)) * (bra < .5); f = forca * (1 - .85 * tronco) if nome == 'corpo' else np.full(h.shape, forca)
    cor = PELE * (1 + (np.minimum(r, 1.03) - 1) * f[..., None])
    if nome == 'maos': cor = mix(cor, np.array([250, 222, 212.]) * np.ones_like(cor), sv(lum, 1.06, 1.16) * (1 - .5 * sv(lum, 1.3, 1.4)))
    if nome == 'corpo':
        bp = np.median(im[pano & cheio], 0); rp = np.clip(im.mean(2) / bp.mean(), .5, 1.6); cor = np.where(pano[..., None], MALHA * (1 + (rp - 1) * .8)[..., None], cor)
        # o top esportivo: decote em U, cava e faixa sob o busto, sempre pintado na pele
        fr = y < .02; ry = np.where(fr, .098, .070); gola = (np.hypot(x / .097, (h - 1.392) / ry) - 1) * .085; cava = np.where(h > 1.292, .1255, np.minimum(.1255 + ((1.292 - h) / .060) ** 2 * .035, .20)) - np.abs(x); d = np.minimum(np.minimum(gola, cava), h - 1.128); d = np.where(bra > .45, -1, d); top = sv(d, -.0006, .0006) * cheio
        c = np.broadcast_to(MALHA, cor.shape).copy(); viés = 1 - sv(np.abs(np.minimum(gola, cava) - .0045), .0030, .0042); c *= (1 - .16 * viés)[..., None]; pesp = np.abs(np.minimum(gola, cava) - .0095) < .0005; c *= np.where(pesp & (np.sin((h + x) * 2400) > -.3), .74, 1)[..., None]; faixa = 1 - sv(h, 1.150, 1.151); c *= (1 - .14 * faixa * (.75 + .25 * np.sin(np.arctan2(x, -y) * 260)))[..., None]; cor = mix(cor, c, top)
        borda = np.exp(-((d + .0015) / .0016) ** 2) * (1 - top); cor *= (1 - .10 * borda)[..., None]
    grava(nome, espalha(cor, cheio))
# ---------------- roupa: a camisa fica como a do Kaya; a calça muda de cor
if faz('traje'):
    im = abre('traje'); n = len(im); k = ~np.isnan(raster(z['puv'], np.zeros((len(z['puv']), 3, 1), np.float32), n)[..., 0]); s_ = ~np.isnan(raster(z['suv'], np.zeros((len(z['suv']), 3, 1), np.float32), n)[..., 0]); k2 = np.asarray(Image.fromarray(k).filter(ImageFilter.MaxFilter(9))) & ~s_
    b = np.median(im[k], 0); r = np.clip(im.mean(2) / b.mean(), .25, 1.7); cor = im.copy(); c = TIJOLO * np.where(r[..., None] < 1, r[..., None] ** np.array([.92, 1.12, 1.10]), 1 + (r[..., None] - 1) * .75); k2 |= (im[..., 2] > im[..., 0] + 5) & ~s_; cor[k2] = c[k2]; pc = z['pcordao']; kc = ~np.isnan(raster(z['puv'], pc[:, None, None] * np.ones((1, 3, 1), np.float32), n, np.nonzero(pc)[0])[..., 0]); cor[kc] = (CORDAO * np.clip(1 + (r[..., None] - 1) * .8, .5, 1.12))[kc]; grava('traje', cor)
    for nome in ('alpercatas', 'correia'): grava(nome, abre(nome))
# ---------------- rosto
if faz('rosto'):
    n = 2048; u, F, uv, rot, cam = z['fu'], z['fF'], z['fuv'], z['frot'], z['fcam']; cm = np.where(cam > 12, 12, cam); olho = np.where((rot >= 1) & (rot <= 11), rot, 14)
    dentro = np.where(cm[F].min(1) < 3, 0, 1) + np.where(olho[F].min(1) < 4, 0, 1); at = np.concatenate([u[F], cm[F][..., None], olho[F][..., None], z['fum'][F][..., None]], 2).astype(np.float32); bom = ~z['fruim']; P = raster(uv, at, n, np.nonzero(bom & (dentro < 2))[0]); P2 = raster(uv, at, n, np.nonzero(bom & (dentro == 2))[0]); P = np.where(np.isnan(P2), P, P2); cheio = ~np.isnan(P[..., 0]); P = np.nan_to_num(P); x, y, h, c_, o_, m_ = [P[..., i] for i in range(6)]; ax = np.abs(x); cor = np.broadcast_to(PELE, (n, n, 3)).copy().astype(np.float32); fr = y < -.05
    g = lambda cx, cz, rx, rz: np.exp(-((ax - cx) / rx) ** 2 - ((h - cz) / rz) ** 2) * fr
    cor *= 1 - np.array([.012, .115, .110]) * (g(.232, .120, .085, .050) * .95)[..., None]            # blush
    cor *= 1 - np.array([.010, .070, .070]) * (g(0, .078, .035, .030) * .8 + g(.0, -.185, .06, .03) * .35)[..., None]
    cor *= 1 - np.array([.03, .10, .09]) * (sv(ax, .425, .47) * sv(h, .06, .10) * (1 - sv(h, .33, .36)) * .75)[..., None]                    # orelha
    cor *= 1 - np.array([.05, .115, .10]) * (np.exp(-((ax - .20) / .085) ** 2 - ((h - .352) / .022) ** 2) * fr * .55 + np.clip(1 - np.abs(o_ - 5.2) / 1.6, 0, 1) * (h > .285) * .30)[..., None]   # pálpebra
    LAB, LABF, LIN = np.array([222, 143, 137.]), np.array([201, 108, 108.]), np.array([118, 48, 52.])
    t = 1 - sv(c_, 5.75, 6.35); tom = mix(np.broadcast_to(LAB, cor.shape), np.broadcast_to(LABF, cor.shape), (1 - sv(c_, 3.1, 5.0)) * .75); baixo = h < -.047; tom = mix(tom, np.array([236, 160, 150.]) * np.ones_like(cor), np.exp(-((ax - .012) / .035) ** 2 - ((h + .069) / .009) ** 2) * .55); cor = mix(cor, tom, t * .92)
    lin = 1 - sv(c_, 3.12, 3.42); cor = mix(cor, np.broadcast_to(LIN, cor.shape), lin * (c_ < 6) * .95); cor = mix(cor, np.broadcast_to(np.array([150, 66, 68.]), cor.shape), (c_ < 2.6) * .8)
    cor *= 1 - np.array([.05, .12, .11]) * (np.exp(-(ax / .055) ** 2 - ((h + .104) / .010) ** 2) * fr * .55)[..., None]                      # sob o lábio
    nar = np.abs((h - .0685) + (ax - .0365) * -.35 + ((ax - .027) / .012) ** 2 * .0045); cor = mix(cor, np.array([150, 82, 74.]) * np.ones_like(cor), np.exp(-(nar / .0032) ** 2) * (1 - sv(np.abs(ax - .0275), .008, .012)) * fr * (y > -.56) * .85)
    t = 1 - sv(o_, 3.0, 4.1); cor = mix(cor, np.array([225, 150, 140.]) * np.ones_like(cor), t * .8); cor = mix(cor, np.array([214, 122, 118.]) * np.ones_like(cor), np.exp(-((ax - .124) / .010) ** 2 - ((h - .262) / .012) ** 2) * (o_ < 4) * .8)
    cor[~cheio] = PELE; grava('rosto', espalha(cor, cheio, 12))
# ---------------- olhos
n = 1024; yy, xx = np.mgrid[0:n, 0:n]; qx, qy = (xx + .5) / n - .5, .5 - (yy + .5) / n; r = np.hypot(qx, qy); IR = .0452 / .276; a = np.arctan2(qy, qx); q = r / IR; aa = 1 / (n * IR)
cor = np.array([248, 247, 252.]) * (1 - .10 * sv(r, .20, .50))[..., None]; v = np.clip(.5 - .5 * qy / IR, 0, 1)
iris = mix(np.array([58, 34, 122.]) * np.ones(cor.shape), np.array([132, 92, 206.]) * np.ones(cor.shape), sv(v, .25, .72)); iris = mix(iris, np.array([196, 160, 240.]) * np.ones(cor.shape), sv(v, .62, 1.0) * .8 * sv(q, .35, .7))
rng = np.random.default_rng(4); fib = np.zeros_like(a)
for k_ in range(18): fib += np.sin(a * rng.integers(9, 60) + rng.uniform(0, 6.28)) / 18 ** .5
iris *= (1 + .10 * fib * sv(q, .45, .75) * (1 - sv(q, .80, .95)))[..., None]; iris = mix(iris, np.array([224, 196, 255.]) * np.ones(cor.shape), np.exp(-((q - .74) / .055) ** 2) * sv(-qy / IR, .15, .75) * .55)
iris = mix(iris, np.array([36, 20, 66.]) * np.ones(cor.shape), sv(q, .845, .90)); iris = mix(iris, np.array([40, 22, 84.]) * np.ones(cor.shape), (1 - sv(q, .40, .56)) * .8); iris = mix(iris, np.array([18, 10, 28.]) * np.ones(cor.shape), 1 - sv(q, .375, .375 + 3 * aa))
cor = mix(cor, iris, 1 - sv(q, 1 - 2 * aa, 1 + 2 * aa)); cor *= (1 - .10 * np.exp(-((q - 1.03) / .05) ** 2) * (q > 1))[..., None]; grava('olhos', cor)
# ---------------- traços e boca: paletas (u = peça, v = ao longo)
def paleta(nome, cols, n=128):
    o = np.zeros((n, n, 3), np.float32); w = n // len(cols)
    for i, ps in enumerate(cols):
        t = 1 - (np.arange(n) + .5) / n; ps = np.array(ps, float); o[:, i * w:(i + 1) * w if i < len(cols) - 1 else n] = np.stack([np.interp(t, np.linspace(0, 1, len(ps)), ps[:, j]) for j in range(3)], 1)[:, None]
    grava(nome, o)
paleta('tracos', [[(34, 22, 32), (24, 17, 26)], [(120, 72, 72), (96, 58, 62)], [(58, 44, 60), (46, 35, 50)], [(204, 146, 132), (204, 146, 132)]])
paleta('boca', [[(170, 70, 74), (134, 44, 52), (92, 24, 34), (54, 12, 20)], [(252, 249, 245), (248, 243, 238), (206, 180, 172), (120, 70, 72)], [(244, 240, 236), (238, 230, 224), (190, 158, 150), (110, 62, 64)], [(226, 120, 122), (214, 104, 108), (190, 82, 88), (130, 44, 54)]])
# ---------------- cabelo: só pinceladas (o jogo tinge); u dá a volta na cabeça, v desce
if faz('cabelo'):
    n = 1024; rng = np.random.default_rng(11); y = np.arange(n) / n; o = np.zeros((n, n))
    for q, larg, forca in ((26, .016, .30), (110, .0065, .34), (300, .0026, .34), (520, .0012, .20)):
        meia = int(4 * larg * n) + 8
        for _ in range(q):
            c, y0, comp_, sinal = rng.random(), rng.random(), rng.uniform(.22, .8), rng.choice([-1, 1], p=[.58, .42]); col = int(c * n) + np.arange(-meia, meia + 1); dx = col[None] / n - c - .004 * np.sin(2 * np.pi * (y[:, None] + rng.random())); dy = (y - y0 + .5) % 1 - .5; np.add.at(o, (slice(None), col % n), sinal * forca * rng.uniform(.4, 1) * np.exp(-(dx / larg) ** 2) * (1 - sv(np.abs(dy), comp_ * .28, comp_ * .5))[:, None])
    fx = np.abs(np.fft.fftfreq(n) * n); o = np.fft.ifft(np.fft.fft(o, axis=1) * (.25 + .75 * sv(fx, 14, 40)), axis=1).real        # sem manchas largas: o brilho segue os fios claros e tem de cair por igual em volta da cabeça
    o = o / o.std(); l = .5 + .165 * np.tanh(o * .8); grava('cabelo', (np.array([1.02, .96, 1.10]) * l[..., None] * 255).astype(np.float32))
