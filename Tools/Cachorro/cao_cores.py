"""Pinta, no quadrado livre que cao_rig.py achou, as cores do que ele acrescentou: boca, língua, dentes e pálpebras.  python cao_cores.py
Lê Builds/cachorro/cachorro_cor.png e cachorro_cores.txt; regrava a pintura."""
import os, numpy as np
from PIL import Image
S = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Builds', 'cachorro')); im = Image.open(f'{S}/cachorro_cor.png'); A = np.asarray(im).copy(); L = A.shape[0]
u, v, d = [float(x) for x in open(f'{S}/cachorro_cores.txt').read().split()]; n = int(round(d * L)); i0, j1 = int(round(u * L)), L - int(round(v * L))
# de baixo (0) para cima (1), em cada coluna: boca, língua, dentes, pálpebra
FAIXAS = [((0, (34, 24, 22)), (.10, (52, 28, 28)), (.24, (150, 78, 80)), (.45, (112, 50, 54)), (.75, (62, 26, 30)), (1, (38, 16, 20))), ((0, (150, 70, 78)), (.35, (206, 104, 112)), (.8, (226, 126, 130)), (1, (232, 138, 140))), ((0, (206, 176, 138)), (.35, (238, 224, 196)), (1, (250, 244, 228))), ((0, (22, 16, 14)), (.22, (40, 28, 22)), (.45, (104, 68, 40)), (1, (168, 112, 62)))]
y = np.linspace(0, 1, n); bloco = np.zeros((n, n, A.shape[2]), np.uint8)
for c, F in enumerate(FAIXAS):
    a, b = n * c // 4, n * (c + 1) // 4; bloco[:, a:b, :3] = np.stack([np.interp(y, [f[0] for f in F], [f[1][k] for f in F]) for k in range(3)], 1)[:, None]
A[j1 - n:j1, i0:i0 + n] = bloco[::-1]; Image.fromarray(A).save(f'{S}/cachorro_cor.png'); print('[cao] cores em', i0, j1, n, 'px')
