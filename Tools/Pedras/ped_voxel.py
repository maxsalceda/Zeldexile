"""Contas em grade de voxels das pedras: sólido, tirar o que é fino (capim, arbusto), separar peças."""
import numpy as np
def dil(a):
    b = a.copy()
    for k in range(a.ndim):
        s = [slice(None)] * a.ndim; t = [slice(None)] * a.ndim; s[k] = slice(1, None); t[k] = slice(None, -1)
        b[tuple(s)] |= a[tuple(t)]; b[tuple(t)] |= a[tuple(s)]
    return b
def ero(a): return ~dil(~a)
def enche(semente, livre, eixos=None):
    a = semente
    while True:
        b = a.copy()
        for k in (eixos or range(a.ndim)):
            for r in (1, -1):
                x = np.moveaxis(b, k, 0)[::r]; l = np.moveaxis(livre, k, 0)[::r]
                for i in range(1, len(x)): x[i] |= x[i - 1] & l[i]
        if (b == a).all(): return a
        a = b
def pontos(V, F, q):
    A, B, D = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]
    e = np.sqrt(np.maximum(((B - A) ** 2).sum(1), np.maximum(((D - A) ** 2).sum(1), ((D - B) ** 2).sum(1))))
    k = np.clip(np.ceil(e / q * 1.6), 1, 80).astype(int); out = []
    for z in np.unique(k):
        s = k == z; i, j = np.meshgrid(np.arange(z + 1), np.arange(z + 1)); g = i + j <= z; a = (i[g] / z)[None, :, None]; b = (j[g] / z)[None, :, None]
        out.append((A[s][:, None] * (1 - a - b) + B[s][:, None] * a + D[s][:, None] * b).reshape(-1, 3))
    return np.concatenate(out)
def solido(V, F, G, tapa=0):
    """Grade (x, y, z) do que é cheio, mesmo com o fundo aberto: fecha em 3D e também fatia por fatia, na horizontal.
    tapa: antes de encher, engrossa a casca esses voxels, para furos (onde havia capim) não vazarem."""
    lo, hi = V.min(0), V.max(0); q = (hi - lo).max() / G; lo = lo - (6 + tapa) * q; N = np.ceil((hi - lo) / q).astype(int) + 7 + tapa
    p = ((pontos(V, F, q) - lo) / q).astype(int); s = np.zeros(N, bool); s[p[:, 0], p[:, 1], p[:, 2]] = True; fino = s
    for _ in range(tapa): s = dil(s)
    t = np.zeros(N, bool); t[0, 0, 0] = True; cheio = ~enche(t, ~s)
    t = np.zeros(N, bool); t[0, 0, :] = True; cheio |= ~enche(t, ~s, (0, 1))
    for _ in range(tapa): cheio = ero(cheio)
    return cheio | fino, lo, q
def pecas(cheio, corte, menor):
    """Rótulos das peças que sobram depois de tirar `corte` voxels de cada lado; o que é mais fino que isso não volta."""
    a = cheio
    for _ in range(corte): a = ero(a)
    rot = np.zeros(cheio.shape, np.int16); r = 0
    while a.any():
        x = np.zeros(a.shape, bool); x[np.unravel_index(a.argmax(), a.shape)] = True; x = enche(x, a); a &= ~x
        if x.sum() >= menor: r += 1; rot[x] = r
    for _ in range(corte):
        for k in range(1, r + 1): rot[dil(rot == k) & (rot == 0) & cheio] = k
    return rot, r
def casca(a, lo, q):
    """A pele de um sólido em quadrados: pontos e faces, para fora."""
    a = np.pad(a, 1); quads = []
    for k in range(3):
        for r in (0, 1):
            viz = np.roll(a, 1 if r == 0 else -1, k); c = np.argwhere(a & ~viz); u, v = np.eye(3, dtype=int)[(k + 1) % 3], np.eye(3, dtype=int)[(k + 2) % 3]
            b = c + np.eye(3, dtype=int)[k] * r; f = np.stack([b, b + u, b + u + v, b + v], 1); quads.append(f if r else f[:, ::-1])
    Q = np.concatenate(quads); P, i = np.unique(Q.reshape(-1, 3), axis=0, return_inverse=True)
    return (P - 1) * q + lo, i.reshape(-1, 4)
