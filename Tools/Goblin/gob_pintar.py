"""Pinta os texels do goblin em vários processos. Uso: python gob_pintar.py texels.npz  -> texels.npz.npy (RGBA)"""
import os, sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gob_tinta as T


def bloco(d):
    c, al = T.pintar(*d); return np.concatenate([c, al[:, None]], 1).astype(np.float32)


if __name__ == '__main__':
    z = np.load(sys.argv[1]); d = [z[k] for k in ('P', 'N', 'part', 'a', 'b', 'seed', 'ao', 'perto')]; n = len(d[0]); bl = 60000
    with ProcessPoolExecutor(min(14, max(1, (os.cpu_count() or 2) - 2))) as ex:
        r = list(ex.map(bloco, ([x[i:i + bl] for x in d] for i in range(0, n, bl))))
    np.save(sys.argv[1] + '.npy', np.concatenate(r))
