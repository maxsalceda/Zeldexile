"""lz20 (Python comum): as texturas do rosto da Luzia. A pele sai em tom neutro (0,86), como a do corpo base: o jogo a multiplica pela cor da pessoa, e a emenda do pescoço é uma cor só.
Usa o rasterizador de Tools/Anahi/a35_pinta.py e a UV da cabeça comum (Builds/anahi/a34.npz). python Tools/CorpoBase/lz20_pinta.py -> Builds/corpobase/luzia/tex/luzia_*_cor.png"""
import os, sys
import numpy as np
from PIL import Image
R = 'D:/19 - Zeldexile'; OUT = R + '/Builds/corpobase/luzia'; os.makedirs(OUT + '/tex', exist_ok=True); fonte = open(R + '/Tools/Anahi/a35_pinta.py', encoding='utf-8').read(); corte = '# ---------------- corpo e mãos'; assert fonte.count(corte) == 1
sys.argv = sys.argv[:1]; exec(compile(fonte.split(corte)[0], 'a35_pinta.py', 'exec')); OUT = R + '/Builds/corpobase/luzia'; TEX = OUT + '/tex'          # o trecho de lá aponta para a pasta da Anahí
def grava(nome, a): Image.fromarray(np.clip(a + .5, 0, 255).astype(np.uint8)).save('%s/luzia_%s_cor.png' % (TEX, nome)); print('[lz20] %s %s' % (nome, a.shape[:2]), flush=True)
CLARO = .86; TOM = np.array([.56, .36, .26]) * 255              # o mesmo de VillagerLook.Skin dela em Villagers.cs
# ---------------------------------------------------------------- rosto
n = 2048; zl = np.load(OUT + '/a30.npz'); S, T = float(zl['S']), zl['T']; u = (zl['X'] - T) / S; F, uv, rot, cam = z['fF'], z['fuv'], z['frot'], z['fcam']; cm = np.where(cam > 12, 12, cam); olho = np.where((rot >= 1) & (rot <= 11), rot, 14)
dentro = np.where(cm[F].min(1) < 3, 0, 1) + np.where(olho[F].min(1) < 4, 0, 1); at = np.concatenate([u[F], cm[F][..., None], olho[F][..., None], z['fum'][F][..., None]], 2).astype(np.float32); bom = ~z['fruim']; P = raster(uv, at, n, np.nonzero(bom & (dentro < 2))[0]); P2 = raster(uv, at, n, np.nonzero(bom & (dentro == 2))[0]); P = np.where(np.isnan(P2), P, P2)
cheio = ~np.isnan(P[..., 0]); P = np.nan_to_num(P); x, y, h, c_, o_, m_ = [P[..., i] for i in range(6)]; ax = np.abs(x); fr = 1 - sv(y, -.30, -.10); cor = np.broadcast_to(TOM, (n, n, 3)).copy().astype(np.float32); todo = lambda *c: np.array(c, float) * np.ones_like(cor)
g = lambda cx, cz, rx, rz: np.exp(-((ax - cx) / rx) ** 2 - ((h - cz) / rz) ** 2) * fr
cor = mix(cor, todo(168, 86, 62), g(.225, .115, .100, .058) * .26)                                                   # maçãs quentes
cor = mix(cor, todo(166, 92, 68), g(0, .092, .040, .028) * .30 + g(0, -.165, .06, .03) * .18)
cor *= 1 - np.array([.06, .12, .12]) * (sv(ax, .425, .47) * sv(h, .06, .10) * (1 - sv(h, .33, .36)) * .8)[..., None]        # orelha
cor *= 1 - np.array([.16, .20, .18]) * (np.exp(-((ax - .195) / .095) ** 2 - ((h - .352) / .024) ** 2) * fr * .55 + np.clip(1 - np.abs(o_ - 5.2) / 1.6, 0, 1) * (h > .283) * .40)[..., None]   # pálpebra
# sardas: um punhado sobre o nariz e as maçãs, umas poucas soltas; menores e mais claras longe do meio
rng = np.random.default_rng(27); sarda = np.zeros((n, n)); postas = []
for _ in range(900):
    a, b = rng.normal(0, .150), rng.normal(.128, .034); l = abs(a)
    if len(postas) >= 34 or l > .33 or b < .060 or b > .215 or (l > .09 and b > .195 - .1 * (l - .09)) or (l < .04 and b < .10) or any(np.hypot(a - p, b - q) < .026 for p, q in postas): continue
    postas.append((a, b)); r = rng.uniform(.0040, .0068) * (1 - .8 * l); e = rng.uniform(.8, 1.2); sarda = np.maximum(sarda, (1 - sv(np.hypot((x - a) * e, (h - b) / e), r * .55, r * 1.25)) * fr * rng.uniform(.45, .85) * (1 - 1.1 * l))
cor = mix(cor, todo(92, 50, 34), sarda * .66)
# lábios: ameixa quente, o de cima mais escuro, o de baixo com a luz no meio
NBm = int(zl['NB']); s_ = np.sin(np.pi / 2 * np.clip(np.where(m_ <= NBm, m_, 2 * NBm - m_) / NBm, 0, 1)) ** .9; baixo = m_ > NBm
t = (1 - sv(c_, 5.2, 6.7)) * (1 - .25 * sv(s_, .7, 1.)); tom = np.where(baixo[..., None], np.array([164, 86, 74.]), np.array([126, 64, 54.])); tom = mix(tom, todo(104, 42, 44), (1 - sv(c_, 3.1, 5.0)) * .75); tom = mix(tom, todo(214, 136, 122), np.exp(-((c_ - 5.0) / .60) ** 2 - (s_ / .42) ** 2) * baixo * .55); cor = mix(cor, tom, t * .92)
lin = (1 - sv(c_, 3.10, 3.42)) * (1 - .30 * sv(s_, .75, 1.)); cor = mix(cor, todo(52, 20, 22), lin * (c_ < 6) * .92); cor = mix(cor, todo(96, 40, 40), (c_ < 2.6) * .8)
cor *= 1 - np.array([.14, .18, .17]) * (np.exp(-(ax / .050) ** 2 - ((h + .092) / .010) ** 2) * fr * .5)[..., None]                    # sob o lábio
nar = np.abs((h - .0835) + (ax - .034) * -.30 + ((ax - .026) / .011) ** 2 * .0040); cor = mix(cor, todo(58, 28, 22), np.exp(-(nar / .0034) ** 2) * (1 - sv(np.abs(ax - .026), .0080, .0125)) * fr * (y > -.54) * .85)
t = 1 - sv(o_, 3.0, 4.1); cor = mix(cor, todo(120, 66, 54), t * .8); cor = mix(cor, todo(150, 84, 74), np.exp(-((ax - .106) / .010) ** 2 - ((h - .262) / .012) ** 2) * (o_ < 4) * .8)
cor[~cheio] = TOM; cor = espalha(cor, cheio, 12) / TOM * CLARO * 255; print('[lz20] mais claro que a pele: até %.2f' % (cor.max() / 255)); grava('rosto', cor)
# ---------------------------------------------------------------- olhos: mel, com a luz embaixo; os brilhos brancos são do shader (HeroEye)
n = 1024; yy, xx = np.mgrid[0:n, 0:n]; qx, qy = (xx + .5) / n - .5, .5 - (yy + .5) / n; r = np.hypot(qx, qy); IR = float(zl['IRIS']) / (2 * float(zl['R'])); a = np.arctan2(qy, qx); q = r / IR; aa = 1 / (n * IR); v = np.clip(.5 - .5 * qy / IR, 0, 1); C = lambda *c: np.array(c, float) * np.ones((n, n, 3))
cor = np.array([250, 246, 240.]) * (1 - .12 * sv(r, .20, .50))[..., None]; iris = mix(C(74, 34, 12), C(168, 92, 26), sv(v, .16, .60)); iris = mix(iris, C(240, 178, 70), sv(v, .55, .98) * sv(q, .30, .75)); rng = np.random.default_rng(9); fib = np.zeros_like(a)
for _ in range(18): fib += np.sin(a * rng.integers(9, 60) + rng.uniform(0, 6.28)) / 18 ** .5
iris *= (1 + .09 * fib * sv(q, .42, .70) * (1 - sv(q, .80, .93)))[..., None]; lua = sv(q, .47, .53) * (1 - sv(q, .80, .86)) * sv(-qy / IR, .02, .40); iris = mix(iris, C(255, 214, 122), lua * .42); iris = mix(iris, C(255, 236, 178), np.exp(-((q - .66) / .09) ** 2) * sv(-qy / IR, .20, .70) * .42); iris = mix(iris, C(222, 132, 66), np.exp(-((q - .81) / .045) ** 2) * sv(-qy / IR, .35, .85) * .40)
iris = mix(iris, C(44, 20, 10), sv(q, .885, .945)); iris = mix(iris, C(60, 26, 12), (1 - sv(q, .34, .52)) * .85); iris = mix(iris, C(206, 134, 60), np.exp(-((q - .355) / .022) ** 2) * .45 * sv(v, .25, .8)); iris = mix(iris, C(18, 9, 7), 1 - sv(q, .315, .315 + 3 * aa))
cor = mix(cor, iris, 1 - sv(q, 1 - 2 * aa, 1 + 2 * aa)); cor *= (1 - .12 * np.exp(-((q - 1.03) / .05) ** 2) * (q > 1))[..., None]; grava('olhos', cor)
# ---------------------------------------------------------------- traços (cílio de cima, de baixo, sobrancelha, vinco) e boca: as mesmas paletas da Anahí, nas cores dela
def paleta(nome, cols, n=128):
    o = np.zeros((n, n, 3), np.float32); w = n // len(cols)
    for i, ps in enumerate(cols):
        t = 1 - (np.arange(n) + .5) / n; ps = np.array(ps, float); o[:, i * w:(i + 1) * w if i < len(cols) - 1 else n] = np.stack([np.interp(t, np.linspace(0, 1, len(ps)), ps[:, j]) for j in range(3)], 1)[:, None]
    grava(nome, o)
paleta('tracos', [[(30, 17, 15), (22, 13, 12)], [(70, 36, 30), (56, 28, 24)], [(48, 28, 22), (36, 21, 18)], [(92, 52, 38), (92, 52, 38)]])
paleta('boca', [[(150, 62, 62), (118, 40, 44), (82, 22, 30), (48, 12, 18)], [(252, 249, 243), (248, 243, 236), (206, 180, 170), (112, 64, 64)], [(244, 240, 234), (238, 230, 222), (188, 156, 146), (102, 56, 56)], [(206, 104, 104), (194, 90, 92), (170, 70, 76), (116, 38, 46)]])
