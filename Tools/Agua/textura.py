"""Textura da água em queda (512 x 512, repete nos dois eixos, dados lineares).
R fios largos, com pontas afiladas | G fios finos | B renda de espuma | A manchas suaves.
Cada canal é equalizado: o valor é a fração da área abaixo dele, então o shader pede cobertura direto.
Uso: python Tools/Agua/textura.py"""
import os, uuid, numpy as np
from PIL import Image
N = 512
RAIZ = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Textures')

def iguala(a):
    r = np.empty(a.size); r[np.argsort(a, axis=None, kind='stable')] = np.arange(a.size)
    return (r / (a.size - 1)).reshape(a.shape)

def ruido(rng, cx, cy):
    """Ruído de valor que repete, com cx por cy células."""
    g = rng.random((cy, cx)); y, x = np.mgrid[0:N, 0:N] / N
    def eixo(t, c):
        t = t * c; i = np.floor(t).astype(int); f = t - i; return i % c, (i + 1) % c, f * f * f * (f * (6 * f - 15) + 10)
    x0, x1, fx = eixo(x, cx); y0, y1, fy = eixo(y, cy)
    a = g[y0, x0] * (1 - fx) + g[y0, x1] * fx; b = g[y1, x0] * (1 - fx) + g[y1, x1] * fx
    return a * (1 - fy) + b * fy

def nuvem(rng, corte):
    """Manchas lisas e sem direção: ruído branco filtrado no espectro, que já repete."""
    f = np.fft.fftfreq(N) * N; r = np.hypot(*np.meshgrid(f, f))
    return np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-(r / corte) ** 2) / (1 + r) ** .8))

def fios(rng, n, larg, comp, base):
    """Pinceladas ao longo da queda: cabeça cheia, cauda que afina, leve curva."""
    out = base.copy(); y, x = np.mgrid[0:N, 0:N] / N
    for _ in range(n):
        cx, cy = rng.random(2); w = rng.uniform(*larg); l = rng.uniform(*comp); k = rng.uniform(.45, 1)
        dy = (y - cy + .5) % 1 - .5; dentro = np.abs(dy) < l / 2
        s = dy[dentro] / l + .5
        dx = (x[dentro] - cx - rng.uniform(-.012, .012) * np.sin(s * 5) + .5) % 1 - .5
        meia = w * np.sin(np.pi * s ** .72) ** .8 + 1e-5
        v = k * np.clip(1 - (dx / meia) ** 2, 0, 1) ** .7
        out[dentro] = np.maximum(out[dentro], v)
    return out

def celulas(rng, n, dist):
    """Distância à borda entre células: teia clara com buracos."""
    p = (np.stack(np.meshgrid(np.arange(n), np.arange(n)), -1).reshape(-1, 2) + rng.random((n * n, 2))) / n
    y, x = np.mgrid[0:N, 0:N] / N; x = x + dist[0]; y = y + dist[1]
    d1 = np.full((N, N), 9.); d2 = d1.copy()
    for q in p:
        d = np.hypot((x - q[0] + .5) % 1 - .5, (y - q[1] + .5) % 1 - .5)
        d2 = np.where(d < d1, d1, np.minimum(d2, d)); d1 = np.minimum(d1, d)
    return 1 - np.clip((d2 - d1) * n, 0, 1)

rng = np.random.default_rng(19)
R = iguala(fios(rng, 150, (.008, .034), (.25, .85), .35 * ruido(rng, 14, 3)) + .10 * ruido(rng, 60, 5))
G = iguala(fios(rng, 420, (.0025, .009), (.12, .5), .3 * ruido(rng, 34, 4)) + .08 * ruido(rng, 120, 9))
d = [(ruido(rng, 5, 5) - .5) * .09 + (ruido(rng, 13, 13) - .5) * .035 for _ in range(2)]
B = iguala(.62 * celulas(rng, 7, d) + .38 * celulas(rng, 16, d) + .22 * ruido(rng, 6, 6))
A = iguala(nuvem(rng, 16))
png = os.path.join(RAIZ, 'agua_queda.png')
Image.fromarray((np.stack([R, G, B, A], -1) * 255 + .5).astype(np.uint8), 'RGBA').save(png, optimize=True)
if not os.path.exists(png + '.meta'):
    m = open(os.path.join(RAIZ, 'casca.png.meta'), encoding='utf8').read().splitlines()
    m[1] = 'guid: ' + uuid.uuid4().hex
    t = '\n'.join(m) + '\n'
    t = t.replace('alphaUsage: 0', 'alphaUsage: 1').replace('aniso: 4', 'aniso: 8')
    open(png + '.meta', 'w', encoding='utf8', newline='\n').write(t)
Image.fromarray((np.hstack([R, G, B, A]) * 255).astype(np.uint8)).save(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Builds', 'itens', 'agua.png'))
