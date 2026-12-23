"""Orelhas do Kaya: tira os dentes da escultura e desenha as linhas dela (o contorno do jogo não chega nelas).

Usado pelo k51d_bordas.py; quem pinta é o k51e_pinta_bordas.py, com Builds/kaya/k51d_orelha.npz.
"""
import os

import numpy as np

try:
    from kaya_util import OUT, le, arestas_np, laplaciano, normais_np, vizinhos_de_face
except ImportError:          # fora do Blender (k51e) só o desenho interessa
    pass


def alisa(o):
    """Tira os dentes de escultura da orelha direita e das têmporas."""
    X, F, U = le(o); n = len(X); rosto = np.array([p.material_index for p in o.data.polygons]) == 1; A = arestas_np(F, n)
    Nf = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); Nf /= np.maximum(np.linalg.norm(Nf, axis=1), 1e-12)[:, None]
    viz = vizinhos_de_face(F, n); ang = np.zeros(len(F)); C = X[F].mean(1)
    for k in range(3):
        v = viz[:, k]; m = v >= 0; ang[m] = np.maximum(ang[m], np.degrees(np.arccos(np.clip((Nf[m] * Nf[v[m]]).sum(1), -1, 1))))
    # do lado esquerdo a orelha é limpa: lá, só o que está fora dela
    fora_e = (C[:, 0] > 0) & (np.linalg.norm(C - np.array([0.080, 0.028, 1.595]), axis=1) < 0.034)
    ruim = (ang > 28) & (C[:, 2] > 1.562) & (np.abs(C[:, 0]) > 0.050) & ~rosto & ~fora_e; w = np.zeros(n); w[F[ruim]] = 1
    for _ in range(3):
        d = w.copy(); np.maximum.at(d, A[:, 0], w[A[:, 1]]); np.maximum.at(d, A[:, 1], w[A[:, 0]]); w = d
    trava = np.zeros(n, bool); trava[F[rosto]] = True; w = laplaciano(w, A, n, voltas=4); w[trava] = 0; Y = X.copy(); gr = np.maximum(np.bincount(A.ravel(), minlength=n), 1).astype(float)

    def media(a): return np.stack([np.bincount(A[:, 0], a[A[:, 1], c], n) + np.bincount(A[:, 1], a[A[:, 0], c], n) for c in range(3)], 1) / gr[:, None]
    for _ in range(16):
        for passo in (0.55, -0.50): Y += passo * w[:, None] * (media(Y) - Y)
    o.data.vertices.foreach_set('co', Y.ravel()); o.data.update()
    print('[orelha] %d vértices alisados (até %.1f mm)' % (int((w > 0.05).sum()), np.linalg.norm(Y - X, axis=1).max() * 1000))


def linhas(o):
    """Guarda onde cada texel da orelha fica no espaço, para o k51e desenhar por cima."""
    X, F, U = le(o); rosto = np.array([p.material_index for p in o.data.polygons]) == 1
    perto = (np.abs(X[:, 0]) > 0.048) & (np.abs(X[:, 1] - 0.036) < 0.050) & (np.abs(X[:, 2] - 1.595) < 0.050); f = perto[F].all(1) & ~rosto
    N = laplaciano(normais_np(X, F), arestas_np(F, len(X)), len(X), voltas=6); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
    # vira: o quanto a pele olha para o lado; onde ela dobra para trás ou para a frente o desenho escorreria
    np.savez_compressed(os.path.join(OUT, 'k51d_orelha.npz'), uv=U.reshape(-1, 3, 2)[f], p=np.concatenate([X[F[f]], np.abs(N[F[f]][..., :1])], 2))
    print('[orelha] %d faces para desenhar' % int(f.sum()))


# O desenho, em milímetros vistos de lado: para trás e para cima, a partir do meio da orelha (y 0,026 e z 1,595 no k51d).
# (pontos, meia largura no meio do traço, força)
TRACOS = [
    ([(-4, -9), (-2, 4), (3, 17), (11, 26.5), (18, 24), (21.5, 12), (19, 0), (13.5, -11), (8, -18)], 0.55, 0.95),     # por dentro da borda
    ([(10, 6), (6, -2), (2, -9), (-2, -16)], 0.50, 0.85),                                                             # a dobra da concha
    ([(1, 27), (8, 32), (15, 32.5), (23, 27), (28, 13), (25, -1), (18, -14), (11, -25), (3, -28.5)], 0.45, 0.80),     # onde ela encosta na cabeça
]


def curva(pontos, passos=24):
    """Catmull-Rom pelos pontos."""
    P = np.array(pontos, np.float64); P = np.concatenate([[2 * P[0] - P[1]], P, [2 * P[-1] - P[-2]]]); t = np.linspace(0, 1, passos, endpoint=False)[:, None]; r = []
    for a, b, c, d in zip(P, P[1:], P[2:], P[3:]):
        r.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    return np.concatenate(r + [P[-2:-1]])


def desenha(p):
    """(traço, concha) de 0 a 1 para cada posição (metros, no espaço do k51d)."""
    u = (p[:, 1] - 0.026) * 1000; v = (p[:, 2] - 1.595) * 1000; q = np.stack([np.where(p[:, 0] > 0, u, (u + 6) * 32 / 30 - 5), v], 1); traco = np.zeros(len(p))
    for pontos, meia, forca in TRACOS:
        c = curva(pontos); d = np.linalg.norm(q[:, None] - c[None], axis=2); k = d.argmin(1); t = k / (len(c) - 1); m = meia * np.minimum(1, 6 * t * (1 - t) + 0.12)
        traco = np.maximum(traco, forca * np.clip((m + 0.35 - d.min(1)) / 0.55, 0, 1))
    # a concha: dentro da primeira curva fechada
    c = curva(TRACOS[0][0]); a, b = c, np.roll(c, -1, 0); x, y = q[:, 0:1], q[:, 1:2]
    corta = ((a[None, :, 1] > y) != (b[None, :, 1] > y)) & (x < (b[None, :, 0] - a[None, :, 0]) * (y - a[None, :, 1]) / np.where(np.abs(b[:, 1] - a[:, 1]) < 1e-9, 1e-9, b[:, 1] - a[:, 1])[None] + a[None, :, 0])
    dentro = corta.sum(1) % 2 == 1; perto = np.linalg.norm(q[:, None] - c[None], axis=2).min(1)
    vira = np.clip((p[:, 3] - 0.30) / 0.30, 0, 1) if p.shape[1] > 3 else 1.0
    # na frente do trago e debaixo do lóbulo as linhas cairiam soltas na bochecha
    vira = vira * np.clip((q[:, 0] - 1.0) / 5.0, 0, 1) * np.clip((q[:, 1] + 24.0) / 8.0, 0, 1)
    return traco * vira, np.where(dentro, np.clip(perto / 1.5, 0, 1), 0)
