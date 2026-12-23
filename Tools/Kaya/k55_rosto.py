"""Etapa 55: a pele limpa do rosto. Olhos, sobrancelhas, nariz e boca são desenhados pelo jogo (KayaFace.cginc; o mesmo
desenho fora do Unity está em kaya_rosto.py), então a textura do rosto guarda só a pele que fica por baixo.
  python Tools/Kaya/k55_rosto.py        (Python do sistema; depois do k54, que grava a textura pintada)
"""
import os
import numpy as np
from PIL import Image, ImageFilter

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
JOGO = os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned')
a = np.asarray(Image.open(os.path.join(RAIZ, 'Builds', 'kaya', 'saida', 'kaya_rosto_cor.png')).convert('RGB')).astype(np.float32)
pele = np.median(a.reshape(-1, 3), 0)
traco = np.abs(a - pele).max(2) > 9                                       # tudo que não é pele lisa
m = np.asarray(Image.fromarray((traco * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(13))) < 128


def borra(x, s):
    k = np.exp(-0.5 * (np.arange(-3 * s, 3 * s + 1) / s) ** 2); k /= k.sum()
    for e in (0, 1):
        x = np.apply_along_axis(lambda v: np.convolve(np.pad(v, 3 * s, mode='edge'), k, 'valid'), e, x)
    return x


p = borra(m.astype(np.float32), 24); c = np.stack([borra(a[..., k] * m, 24) for k in range(3)], 2)
w = np.clip(p, 0, 1)[..., None]; fora = c / np.maximum(p, 1e-4)[..., None]
fina = fora * np.clip(w * 8, 0, 1) + pele * (1 - np.clip(w * 8, 0, 1))
Image.fromarray(np.clip(fina + 0.5, 0, 255).astype(np.uint8)).save(os.path.join(JOGO, 'kaya_rosto_cor.png'))
print('[k55] pele do rosto: %s; varia de %s a %s; %.0f%% era pele lisa' % (pele.astype(int), fina.min((0, 1)).astype(int), fina.max((0, 1)).astype(int), 100 * m.mean()))
