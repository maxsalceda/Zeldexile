"""Pinta os texels do goblin em vários processos e grava a textura. Uso: python gob_pintar.py texels.npz goblin_cor.png"""
import os, sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gob_tinta as T


def bloco(d):
    c, al = T.pintar(*d); return np.concatenate([c, al[:, None]], 1).astype(np.float32)


if __name__ == '__main__':
    z = np.load(sys.argv[1]); d = [z[k] for k in ('P', 'N', 'part', 'a', 'b', 'seed', 'ao', 'perto')]; n = len(d[0]); bl = 60000; TEX = int(z['tex']); ys, xs = z['ys'], z['xs']
    with ProcessPoolExecutor(min(22, max(1, (os.cpu_count() or 2) - 2))) as ex:
        cor = np.concatenate(list(ex.map(bloco, ([x[i:i + bl] for x in d] for i in range(0, n, bl)))))
    img = np.zeros((TEX, TEX, 4), np.float32); cheio = np.zeros((TEX, TEX), bool); cheio[ys, xs] = True; img[ys, xs] = cor
    for _ in range(10):  # sangria das margens
        s = np.zeros_like(img); n = np.zeros((TEX, TEX), np.float32)
        for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)): r = np.roll(cheio, (dy, dx), (0, 1)); s += np.roll(img, (dy, dx), (0, 1)) * r[..., None]; n += r
        novo = ~cheio & (n > 0); img[novo] = s[novo] / n[novo][:, None]; cheio |= novo
    img[~cheio] = (.4, .4, .2, 0); Image.fromarray((np.clip(img[::-1], 0, 1) * 255 + .5).astype(np.uint8), 'RGBA').save(sys.argv[2], compress_level=3)
