"""Etapa 51c: pinta a textura das mãos e da frente dos pés (unhas, vincos, linhas da palma) ponto a ponto, a partir da posição de
cada texel na mão ou no pé.

  python Tools/Kaya/k51c_pinta_maos.py [-lado 2048]      (Python do sistema, usa vários processos)
Entrada: Builds/kaya/k51b_maos.npz. Saída: Builds/kaya/saida/kaya_maos_cor.png.
"""
import os
import sys
import time
from multiprocessing import Pool

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SAI = os.path.join(RAIZ, 'Builds', 'kaya')


def texels(uv, p, nr, T):
    """Para cada texel sob os triângulos: índice, posição e normal na mão."""
    q = uv * T - 0.5
    x0 = np.floor(q[:, :, 0].min(1) - 1.5).astype(int); x1 = np.ceil(q[:, :, 0].max(1) + 1.5).astype(int)
    y0 = np.floor(q[:, :, 1].min(1) - 1.5).astype(int); y1 = np.ceil(q[:, :, 1].max(1) + 1.5).astype(int)
    ids, pos, nor, fora = [], [], [], []
    for k in range(len(uv)):
        xs, ys = np.meshgrid(np.arange(x0[k], x1[k] + 1), np.arange(y0[k], y1[k] + 1))
        xs = xs.ravel(); ys = ys.ravel()
        a, b, c = q[k]
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-12:
            continue
        w0 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / den
        w1 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / den
        w = np.stack([w0, w1, 1 - w0 - w1], 1)
        lado = np.sqrt(abs(den))
        f = np.maximum(-w.min(1), 0) * lado                   # quanto está fora, em texels (aprox.)
        m = (f < 1.6) & (xs >= 0) & (ys >= 0) & (xs < T) & (ys < T)
        ids.append(ys[m] * T + xs[m]); fora.append(f[m])
        pos.append(w[m] @ p[k]); nor.append(w[m] @ nr[k])
    ids = np.concatenate(ids); fora = np.concatenate(fora); pos = np.concatenate(pos); nor = np.concatenate(nor)
    o = np.lexsort((fora, ids)); ids = ids[o]
    prim = np.r_[True, ids[1:] != ids[:-1]]
    return ids[prim], pos[o][prim], nor[o][prim]


def parte(a):
    import kaya_mao as M
    import kaya_pe as P
    nome, pos, nor, anel = a
    pe = nome.endswith('_pe')
    ang = np.arctan2(pos[:, 0] - (38.0 if pe else 0.0), pos[:, 2] - (28.0 if pe else 0.0)); t = (ang + np.pi) / (2 * np.pi) * (len(anel) - 1)
    pele = np.stack([np.interp(t, np.arange(len(anel)), anel[:, c]) for c in range(3)], 1)
    geral = np.median(anel, axis=0)
    w = (M.sobe(106.0, 136.0, pos[:, 1]) if pe else M.sobe(-30.0, 5.0, pos[:, 1]))[:, None]
    pele = pele * (1 - w) + geral * w
    nor = nor / np.maximum(np.linalg.norm(nor, axis=1, keepdims=True), 1e-9)
    return (P if pe else M).pinta(pos, nor, pele * 255.0)


if __name__ == '__main__':
    from PIL import Image
    T = int(sys.argv[sys.argv.index('-lado') + 1]) if '-lado' in sys.argv else 2048
    t0 = time.time()
    z = np.load(os.path.join(SAI, 'k51b_maos.npz'))
    sai = np.zeros((T * T, 3)); tem = np.zeros(T * T, bool)
    with Pool(8) as pool:
        for lado in ('Left_mao', 'Right_mao', 'Left_pe', 'Right_pe'):
            uv, p, nr = z[lado + '_uv'], z[lado + '_p'], z[lado + '_n']
            blocos = pool.starmap(texels, [(uv[i::8], p[i::8], nr[i::8], T) for i in range(8)])
            ids = np.concatenate([b[0] for b in blocos]); pos = np.concatenate([b[1] for b in blocos]); nor = np.concatenate([b[2] for b in blocos])
            ids, prim = np.unique(ids, return_index=True); pos, nor = pos[prim], nor[prim]
            novo = ~tem[ids]; ids, pos, nor = ids[novo], pos[novo], nor[novo]
            corte = np.array_split(np.arange(len(ids)), 48)
            cor = np.concatenate(pool.map(parte, [(lado, pos[c], nor[c], z[lado + '_anel']) for c in corte]))
            sai[ids] = cor; tem[ids] = True
            print('[k51c] %s: %d texels pintados (%.0f s)' % (lado, len(ids), time.time() - t0))
    img = np.where(tem[:, None], sai, np.median(sai[tem], axis=0)).reshape(T, T, 3)[::-1]
    Image.fromarray(np.clip(np.rint(img), 0, 255).astype(np.uint8)).save(os.path.join(SAI, 'saida', 'kaya_maos_cor.png'))
    print('[k51c] pronto (%.0f s)' % (time.time() - t0))
