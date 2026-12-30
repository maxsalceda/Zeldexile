"""Empurra uma peça para fora do que está por baixo. O empurrão é um campo no espaço, não na malha: forro e tecido, que quase se tocam, andam juntos e não se trocam de lado."""
import numpy as np
from mathutils import Vector
def fora(Y, alvo, folga, passos, vale=None, cel=.012, alcance=.10):
    Y = Y.copy(); vale = np.ones(len(Y), bool) if vale is None else vale
    for sig in passos:
        D = np.zeros_like(Y)
        for i in np.nonzero(vale)[0]:
            h = alvo.find_nearest(Vector(Y[i]), alcance)
            if h[0] is not None: n = np.array(h[1]); D[i] = n * max(0., folga - (Y[i] - np.array(h[0])) @ n)
        a = np.linalg.norm(D, axis=1); lo = Y.min(0) - 3 * cel; g = np.ceil((Y.max(0) - lo) / cel).astype(int) + 4; c = ((Y - lo) / cel).astype(int); k = np.ravel_multi_index(c.T, g); n = int(np.prod(g))
        # cada célula leva o maior empurrão de quem está nela, espalhado para as vizinhas
        S = np.stack([np.bincount(k, D[:, j] * a, n) for j in range(3)], 1) / np.maximum(np.bincount(k, a, n), 1e-9)[:, None]; w = np.zeros(n); np.maximum.at(w, k, (a > 1e-5) * 1.); cheio = np.bincount(k, minlength=n) > 0
        S = S.reshape(*g, 3) * w.reshape(*g, 1); w = w.reshape(g); r = max(1, int(np.ceil(2.5 * sig / cel))); q = np.exp(-.5 * (np.arange(-r, r + 1) * cel / sig) ** 2); q /= q.sum()
        def borra(V):
            for e in range(3): V = np.apply_along_axis(lambda v: np.convolve(v, q, 'same') if len(v) >= len(q) else np.convolve(v, q)[r:r + len(v)], e, V)
            return V
        S = np.stack([borra(S[..., j]) for j in range(3)], -1); w = borra(w); C = borra(cheio.reshape(g) * 1.); M = S / np.maximum(w, 1e-6)[..., None] * np.minimum(2.2 * w / np.maximum(C, 1e-6), 1)[..., None]; M[w < 1e-6] = 0
        t = (Y - lo) / cel - .5; i0 = np.floor(t).astype(int); f = t - i0; mv = np.zeros_like(Y)
        for e in np.ndindex(2, 2, 2): p = i0 + e; mv += M[p[:, 0], p[:, 1], p[:, 2]] * np.prod(np.where(np.array(e), f, 1 - f), axis=1)[:, None]
        Y = Y + mv; print('[ara] empurra %.0f mm: %d por ajustar, até %.1f mm' % (sig * 1e3, (a > 1e-4).sum(), a.max() * 1e3))
    return Y
