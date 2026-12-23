"""Pinta as quatro folhas de arte rupestre da lapa (ocre sobre calcário, fundo transparente): figuras próprias, no
espírito dos paredões da Serra da Capivara (PI): bichos, caçadores, danças, mãos e sinais. Grava Resources/World/Lapa/pinturas.png."""
import math, os, numpy as np
from PIL import Image, ImageDraw, ImageFilter
rng = np.random.default_rng(1978); W, H, K = 1024, 512, 2; OCRE, ESC, AMA, BRA = (150, 42, 24), (96, 26, 20), (196, 118, 38), (226, 212, 186)
fs = [Image.new('RGBA', (W * K, H * K), (150, 60, 36, 0)) for _ in range(4)]
class Folha:
    def __init__(s, im): s.d = ImageDraw.Draw(im)
    def lin(s, P, w, c=OCRE, fecha=False):
        P = [(x * K + rng.normal(0, .9), y * K + rng.normal(0, .9)) for x, y in P]
        if fecha: P.append(P[0])
        s.d.line(P, fill=c + (235,), width=int(w * K), joint='curve'); [s.d.ellipse([x - w * K / 2, y - w * K / 2, x + w * K / 2, y + w * K / 2], fill=c + (235,)) for x, y in P]
    def pol(s, P, c=OCRE): s.d.polygon([(x * K, y * K) for x, y in P], fill=c + (235,))
    def bola(s, x, y, r, c=OCRE, r2=None): r2 = r2 or r; s.d.ellipse([(x - r) * K, (y - r2) * K, (x + r) * K, (y + r2) * K], fill=c + (235,))
    def bicho(s, x, y, t, lado=1, tipo='veado', c=OCRE):
        X = lambda a, b: (x + a * t * lado, y + b * t); alto = {'veado': 1, 'capivara': .75, 'onca': .8, 'tatu': .55, 'ema': 1.1}[tipo]
        if tipo == 'ema':
            s.bola(x, y - .1 * t, .42 * t, c, .28 * t); s.lin([X(.3, -.2), X(.52, -.8), X(.46, -1.2), X(.66, -1.22)], .10 * t, c); s.lin([X(-.05, .1), X(.02, .9), X(.18, .92)], .06 * t, c); s.lin([X(.12, .1), X(.22, .5), X(.10, .9), X(.26, .92)], .06 * t, c); s.lin([X(-.4, -.15), X(-.68, -.02)], .13 * t, c); return
        cor = .95 if tipo != 'tatu' else .7; s.pol([X(-cor * .8, -.18), X(-.3, -.36), X(.35, -.30), X(cor * .8, -.42), X(cor * .82, -.05), X(.35, .16), X(-.35, .13), X(-cor * .82, .10)], c)
        for a, k in ((-.66, -.05), (-.48, .07), (.50, -.03), (.66, .1)): s.lin([X(a, 0), X(a + k, .45 * alto), X(a + k * .4, .86 * alto)], .085 * t, c)
        if tipo == 'veado':
            s.lin([X(.74, -.3), X(1.0, -.78)], .15 * t, c); s.pol([X(.92, -.92), X(1.32, -.74), X(1.28, -.64), X(.96, -.68)], c)
            for q in (0, .13): s.lin([X(1.0 + q, -.88), X(1.02 + q * 1.5, -1.25), X(1.22 + q * 2, -1.52)], .045 * t, c); s.lin([X(1.02 + q * 1.5, -1.25), X(.86 + q, -1.46)], .04 * t, c)
            s.lin([X(-.76, -.12), X(-.92, .02)], .06 * t, c)
        elif tipo == 'capivara': s.pol([X(.7, -.44), X(1.18, -.42), X(1.22, -.14), X(.78, -.02)], c); s.bola(*X(.84, -.46), .06 * t, c)
        elif tipo == 'onca':
            s.bola(*X(.98, -.36), .20 * t, c, .16 * t); s.lin([X(-.76, -.1), X(-1.15, -.2), X(-1.3, -.55), X(-1.1, -.62)], .07 * t, c); [s.bola(*X(rng.uniform(-.6, .6), rng.uniform(-.24, .04)), .035 * t, BRA) for _ in range(12)]
        else: s.lin([X(-.55, 0), X(-.95, .22)], .07 * t, c); s.pol([X(.5, -.2), X(.92, .08), X(.5, .1)], c); [s.lin([X(a, -.33 + abs(a) * .2), X(a, .1)], .03 * t, BRA) for a in (-.3, -.1, .1, .3)]
    def gente(s, x, y, t, bra=(-40, 40), per=(-18, 18), c=OCRE, arma=None, toucado=False):
        s.lin([(x, y - .62 * t), (x, y)], .15 * t, c); s.bola(x, y - .82 * t, .13 * t, c)
        for a, l in zip(per, (-1, 1)): a = math.radians(a); k = (x + math.sin(a) * .42 * t, y + math.cos(a) * .42 * t); s.lin([(x, y), k, (k[0] + math.sin(a * .3) * .4 * t, k[1] + .42 * t)], .09 * t, c)
        maos = []
        for a in bra: b = math.radians(a); e = (x + math.sin(b) * .36 * t, y - .55 * t + math.cos(b) * .2 * t); m = (e[0] + math.sin(b * 1.5) * .34 * t, e[1] - math.cos(b * .9) * .22 * t * (1 if abs(a) > 60 else -1)); s.lin([(x, y - .55 * t), e, m], .075 * t, c); maos.append(m)
        if toucado: [s.lin([(x, y - .9 * t), (x + q * .22 * t, y - 1.22 * t + abs(q) * .08 * t)], .035 * t, c) for q in (-1, -.5, 0, .5, 1)]
        if arma == 'lanca': m = maos[1]; s.lin([(m[0] - .7 * t, m[1] + .22 * t), (m[0] + .8 * t, m[1] - .25 * t)], .035 * t, ESC)
        if arma == 'arco': m = maos[1]; s.lin([(m[0] + .16 * t * math.cos(q) - .05 * t, m[1] + .42 * t * math.sin(q)) for q in np.linspace(-1.4, 1.4, 9)], .035 * t, ESC); s.lin([(m[0] - .3 * t, m[1]), (m[0] + .35 * t, m[1])], .025 * t, ESC)
        return maos
    def mao(s, x, y, t, c=AMA, vaz=False):
        s.bola(x, y, .30 * t, c, .34 * t); [s.lin([(x + math.sin(a) * .22 * t, y - math.cos(a) * .22 * t), (x + math.sin(a) * l * t, y - math.cos(a) * l * t)], .13 * t, c) for a, l in ((-.95, .62), (-.42, .84), (-.10, .92), (.22, .86), (.52, .72))]
    def sol(s, x, y, r, n=14, c=AMA): [s.lin([(x + q * math.cos(a), y + q * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 30)], .06 * r + 1, c) for q in (r, r * .62)]; s.bola(x, y, r * .28, c); [s.lin([(x + r * 1.12 * math.cos(a), y + r * 1.12 * math.sin(a)), (x + r * 1.5 * math.cos(a), y + r * 1.5 * math.sin(a))], .08 * r + 1, c) for a in np.arange(n) * 2 * math.pi / n]
    def sino(s, x, y, t, c=OCRE): s.pol([(x - .14 * t, y - .5 * t), (x + .14 * t, y - .5 * t), (x + .24 * t, y), (x + .42 * t, y + .3 * t), (x - .42 * t, y + .3 * t), (x - .24 * t, y)], c); s.bola(x, y + .42 * t, .09 * t, c); s.lin([(x - .1 * t, y - .55 * t), (x, y - .7 * t), (x + .1 * t, y - .55 * t)], .05 * t, c)
    def pontos(s, x, y, n, d, c=OCRE, col=1): [s.bola(x + (i % col) * d * .9, y + (i // col) * d, d * .24, c) for i in range(n)]
    def espiral(s, x, y, r, v=3, c=ESC): s.lin([(x + r * q * math.cos(q * v * 2 * math.pi), y + r * q * math.sin(q * v * 2 * math.pi)) for q in np.linspace(.03, 1, 70)], 5, c)
    def onda(s, x0, x1, y, a, n, c=ESC): s.lin([(x, y + a * math.sin((x - x0) / (x1 - x0) * n * 2 * math.pi)) for x in np.linspace(x0, x1, 90)], 5, c)
f = Folha(fs[0])  # a caçada
for x, y, t, l in ((250, 210, 92, -1), (460, 165, 78, -1), (420, 330, 66, -1), (160, 370, 58, -1)): f.bicho(x, y, t, l)
f.bicho(120, 170, 34, -1, c=ESC); f.gente(690, 260, 100, (-110, 100), (-34, 26), arma='lanca'); f.gente(820, 210, 92, (-30, 95), (-24, 30), arma='arco'); f.gente(780, 400, 84, (-100, 110), (-30, 22), arma='lanca', c=ESC); f.gente(930, 330, 80, (-40, 95), (-20, 26), arma='arco'); f.pontos(560, 60, 16, 20, AMA, 8); f.bicho(560, 420, 52, -1, 'tatu', ESC)
f = Folha(fs[1])  # os bichos do rio e as mãos
f.bicho(190, 330, 96, 1, 'capivara'); f.bicho(370, 372, 56, 1, 'capivara', ESC); f.bicho(300, 160, 88, 1, 'onca', OCRE); f.bicho(560, 300, 92, 1, 'ema'); f.bicho(690, 340, 64, 1, 'ema', ESC); f.onda(60, 520, 455, 11, 7); f.onda(80, 500, 482, 11, 7)
for x, y, t, c in ((800, 120, 110, AMA), (910, 180, 96, OCRE), (790, 260, 90, OCRE), (930, 330, 104, AMA), (830, 400, 84, ESC), (670, 120, 80, AMA)): f.mao(x, y, t, c)
f.pontos(90, 60, 21, 19, OCRE, 7)
f = Folha(fs[2])  # a dança dos sete sinos
f.sol(512, 140, 72, 18); m0 = [f.gente(130 + i * 96, 360 + 22 * math.cos(i * 1.6), 104, (-104, 104), (-16 - 8 * (i % 2), 16 + 8 * (i % 2)), OCRE if i % 2 else ESC, toucado=i % 3 == 1) for i in range(9)]
for i in range(7): f.sino(118 + i * 131, 72 + 34 * abs(i - 3) ** .8 if i != 3 else 262, 62 if i != 3 else 46, OCRE if i != 5 else AMA)
f.lin([(60, 486), (964, 486)], 4, ESC); f.pontos(70, 500, 45, 19, AMA, 45)
f = Folha(fs[3])  # os antigos, a mãe-d'água e os sinais
f.espiral(140, 150, 92); f.espiral(880, 140, 74, 3, OCRE); f.lin([(512, 90), (506, 160), (528, 240), (500, 320), (540, 392), (500, 440)], 40, OCRE); f.bola(512, 74, 34, OCRE); [f.lin([(512, 60), (512 + q * 74, 110 + abs(q) * 40), (512 + q * 92, 200)], 8, ESC) for q in (-1, -.6, .6, 1)]
f.lin([(510, 170), (420, 230), (400, 180)], 13, OCRE); f.lin([(516, 170), (610, 230), (634, 180)], 13, OCRE); f.lin([(500, 440), (440, 486)], 18, OCRE); f.lin([(500, 440), (566, 486)], 18, OCRE); [f.onda(210, 820, y, 9, 9, ESC) for y in (420, 446)]
for x, y in ((250, 330), (330, 300), (720, 300), (800, 330)): f.gente(x, y, 80, (-120, 120), (-14, 14), ESC if x % 3 else OCRE)
f.sino(236, 110, 70, AMA); f.sino(772, 110, 70, AMA); [f.lin([(60 + i * 24, 300), (60 + i * 24, 372)], 6, OCRE) for i in range(6)]; f.lin([(50, 336), (190, 336)], 6, OCRE); f.pontos(860, 300, 20, 22, OCRE, 5)
# o tempo comeu a tinta: falhas, grão da pedra e borda gasta
def ruido(w, h, c): a = Image.fromarray((rng.random((h // c + 2, w // c + 2)) * 255).astype(np.uint8)).resize((w + 2 * c, h + 2 * c), Image.BICUBIC); return np.asarray(a, float)[c:h + c, c:w + c] / 255
tela = Image.new('RGBA', (W * 2, H * 2))
for k, im in enumerate(fs):
    im = im.resize((W, H), Image.LANCZOS); a = np.asarray(im, float).copy(); gasto = .55 * ruido(W, H, 70) + .30 * ruido(W, H, 16) + .15 * ruido(W, H, 4); grao = ruido(W, H, 2); al = a[..., 3] / 255 * np.clip((gasto - .30) * 5.5, 0, 1) * (.62 + .38 * grao)
    y, x = np.mgrid[0:H, 0:W]; al *= np.clip(np.minimum(np.minimum(x, W - 1 - x) / 26., np.minimum(y, H - 1 - y) / 20.), 0, 1); a[..., :3] *= (.86 + .28 * gasto[..., None]); a[..., 3] = al * 255
    c = np.asarray(im.filter(ImageFilter.GaussianBlur(6)), float)[..., :3]; viva = np.asarray(im)[..., 3:] > 20; a[..., :3] = np.where(viva, a[..., :3], c * .9); tela.paste(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), ((k % 2) * W, (1 - k // 2) * H))
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'World', 'Lapa'); tela.save(os.path.join(OUT, 'pinturas.png'))
f = Image.new('RGBA', tela.size, (176, 160, 138, 255)); f.alpha_composite(tela); import sys; f.convert('RGB').resize((1400, 700)).save(sys.argv[1]) if len(sys.argv) > 1 else None
