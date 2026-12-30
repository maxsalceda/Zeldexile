"""lz55 (Python comum): a tinta das roupas da Luzia, desenhada ponto a ponto no lugar onde cada um está no corpo. python Tools/CorpoBase/lz55_tinta.py -> Builds/corpobase/luzia/tex"""
import sys
import numpy as np
from PIL import Image
R = 'D:/19 - Zeldexile'; fonte = open(R + '/Tools/Anahi/a35_pinta.py', encoding='utf-8').read(); corte = '# ---------------- corpo e mãos'; assert fonte.count(corte) == 1; sys.argv = sys.argv[:1]; exec(compile(fonte.split(corte)[0], 'a35_pinta.py', 'exec')); OUT = R + '/Builds/corpobase/luzia'
r_ = np.load(OUT + '/roupas.npz')
def grava(nome, a): Image.fromarray(np.clip(a + .5, 0, 255).astype(np.uint8)).save('%s/tex/luzia_%s_cor.png' % (OUT, nome)); print('[lz55] %s %s' % (nome, a.shape[:2]), flush=True)
def mapa(p, campos, n):
    T = r_[p + '_T']; at = np.concatenate([r_[p + '_X'][T]] + [r_[p + '_' + k][T][..., None] for k in campos], 2).astype(np.float32)
    # um ângulo que dá a volta não se mistura entre -180 e 180: vai em seno e cosseno
    P = raster(r_[p + '_uv'], at, n); cheio = ~np.isnan(P[..., 0]); return np.nan_to_num(P), cheio
for p in ('blusa', 'calca'): pass
def ang(p, k): return {'%s_%s_%s' % (p, k, q): f(r_['%s_%s' % (p, k)]) for q, f in (('s', np.sin), ('c', np.cos))}
D = dict(r_); [D.update(ang(p, k)) for p, k in (('blusa', 'th'), ('blusa', 'phi'), ('calca', 'th'), ('calca', 'phi'))]; r_ = D
fio = lambda d, e, s=.0004: 1 - sv(np.abs(d), e - s, e + s)
# ---------------------------------------------------------------- blusa: algodão cru; o bordado da gola e do punho é a fita costurada por cima
n = 2048; P, cheio = mapa('blusa', ('f', 'gola', 'manga', 'br', 'th_s', 'th_c', 'phi_s', 'phi_c'), n); x, y, h, f, go, ma, br = [P[..., i] for i in range(7)]; th, phi = np.arctan2(P[..., 7], P[..., 8]), np.arctan2(P[..., 9], P[..., 10]); CRU, VER, OCR, ANIL = [np.array(c, float) for c in ((240, 226, 202), (168, 52, 40), (214, 146, 52), (52, 74, 104))]; cor = np.ones((n, n, 3)) * CRU
trama = 1 + .012 * np.sin(h * 2600) * np.sin((x + y) * 2600); cor *= trama[..., None]
corpo_ = br < .35; vin = np.cos(phi * 13 + 1.2 * np.sin(3 * phi)); cor *= 1 - np.array([.10, .13, .17]) * (sv(-vin, .45, .95) * sv(-h, -1.17, -1.05) * corpo_)[..., None]            # o fundo das pregas acima do cós
fr = np.cos(phi * 24 + 2 * np.sin(phi * 3)); cor *= 1 - np.array([.10, .13, .17]) * (sv(-fr, .35, .95) * np.exp(-((go - .030) / .016) ** 2) * corpo_ * (h > 1.27))[..., None]; pm = np.cos(th * 11 + 1.3 * np.sin(2 * th)); cor *= 1 - np.array([.10, .13, .17]) * (sv(-pm, .35, .95) * sv(ma, .018, .030) * (1 - sv(ma, .060, .100)) * ~corpo_)[..., None]
cor *= (1 - .16 * fio(np.where(corpo_, go, ma) - .0012, .0012))[..., None]; cor[~cheio] = CRU; grava('blusa', espalha(cor, cheio, 16))
# ---------------------------------------------------------------- pantalona: algodão tingido de anil, pesponto no cós; as faixas da barra são a fita costurada por cima, e nada delas se pinta aqui: a tinta de baixo vazava na borda da fita
P, cheio = mapa('calca', ('f', 'dentro', 'th_s', 'th_c', 'phi_s', 'phi_c'), n); x, y, h, f, de = [P[..., i] for i in range(5)]; th, phi = np.arctan2(P[..., 5], P[..., 6]), np.arctan2(P[..., 7], P[..., 8]); AN = np.array([62, 88, 122.]); cor = np.ones((n, n, 3)) * AN; rng = np.random.default_rng(5)
man = sum(np.sin(x * a + h * b + c) * np.sin(y * d + h * e + c) for a, b, c, d, e in rng.uniform(20, 75, (5, 5))) / 5; cor *= (1 + .035 * man)[..., None]; on = np.cos(th * 6 + .9 * np.sin(th * 2)); cor *= 1 - np.array([.20, .18, .14]) * (sv(-on, .40, .95) * sv(-h, -.76, -.45) * (1 - .5 * de))[..., None]; cor = mix(cor, np.broadcast_to(AN * 1.16, cor.shape), sv(on, .55, 1.) * sv(-h, -.72, -.45) * .55)
CR = np.array([232, 216, 188.]); 
cos_ = np.where(h > .8, f, 1); cor *= (1 - .10 * (cos_ < .046) * (cos_ > .002))[..., None]; cor = mix(cor, np.broadcast_to(AN * .60, cor.shape), fio(cos_ - .046, .0009)); cor = mix(cor, np.broadcast_to(CR, cor.shape), fio(cos_ - .043, .0004) * (np.sin(phi * 210) > -.2) * .8)
cor[~cheio] = AN; grava('calca', espalha(cor, cheio, 16))
# ---------------------------------------------------------------- as fitas bordadas: desenho próprio, 20 pontos por milímetro, todo traço com contorno. Embaixo a gola e o punho, em cima a barra da calça (malhas em lz50, função fita)
n = 1024; W4 = 50.; xm = (np.arange(n) + .5) / n * W4; meio_n = n // 2
def liso(d, px): return np.clip(.5 - d / px, 0, 1)                                    # d em mm, negativo por dentro
def forma(c, d, tinta, contorno, larg, px): c = mix(c, np.broadcast_to(contorno, c.shape), liso(d - larg, px)); return mix(c, np.broadcast_to(tinta, c.shape), liso(d, px))
def tela(alt): v = 1 - (np.arange(meio_n) + .5) / meio_n; v = (v - .02) / .96; return np.meshgrid(xm, v * alt)
ESC = np.array([74, 26, 24.]); px = .06; X_, V_ = tela(17.4); c = np.ones((meio_n, n, 3)) * CRU; los = lambda x_, y_, a, b: (np.abs(x_) / a + np.abs(y_) / b - 1) * a * b / np.hypot(a, b); q = (X_ % 12.5) - 6.25; q2 = ((X_ + 6.25) % 12.5) - 6.25; m_ = V_ - 8.7
for e in (1.75, 17.4 - 1.75): c = forma(c, np.abs(V_ - e) - .75, VER, ESC, .28, px)
c = forma(c, los(q, m_, 5.7, 5.2), VER, ESC, .30, px); c = forma(c, los(q, m_, 3.5, 3.1), CRU, ESC, .26, px); c = forma(c, los(q, m_, 1.9, 1.7), OCR, ESC, .26, px)
for s_ in (-1, 1): c = forma(c, los(q2, m_ - s_ * 3.6, 1.7, 1.5), ANIL, ANIL * .45, .26, px)
c = forma(c, np.hypot(q2, m_) - .85, OCR, ESC, .24, px); gola_ = c
X_, V_ = tela(36.5); X_ = X_ * 2; px = .11; c = np.ones((meio_n, n, 3)) * AN; AZ = AN * .42; V_ = V_ + 5.0; pe = ((X_ % 5.0) - 2.5); c = forma(c, np.hypot(np.maximum(np.abs(pe) - 1.15, 0), V_ - 9.0) - .38, CR * .92, AZ, .22, px)
for e, w, k in ((22.0, 2.2, CR), (29.0, 1.35, OCR), (36.0, 2.2, CR)): c = forma(c, np.abs(V_ - e) - w, k, AZ, .42, px)
q = (X_ % 6.25) - 3.125
for e in (22.0, 36.0): c = forma(c, los(q, V_ - e, 1.35, 1.15), AN, AZ, .22, px)
grava('fitas', np.vstack([c, gola_]))
# ---------------------------------------------------------------- adornos: a paleta (CORES em lz50_roupas.py)
cs = [((186, 118, 66), (120, 68, 36)), ((214, 58, 38), (138, 22, 20)), ((62, 50, 48), (28, 22, 24)), ((240, 220, 176), (186, 152, 100)), ((142, 88, 52), (86, 50, 30)), ((226, 176, 96), (164, 106, 48)), ((116, 146, 88), (68, 94, 56)), ((206, 116, 78), (146, 70, 46))]; n = 256; o = np.zeros((n, n, 3)); w = n // len(cs); t = np.arange(n) / (n - 1)
for i, (a, b) in enumerate(cs): o[:, i * w:(i + 1) * w] = (np.array(a) * (1 - t[:, None]) + np.array(b) * t[:, None])[:, None]
grava('adornos', o)
