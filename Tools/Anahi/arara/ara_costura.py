"""Costura os rasgos que ficam entre a manga e o tronco da jaqueta. O modelo veio com os dois fundidos onde se encostam: ali não há pano, só o contorno da emenda.
Descolados, cada contorno vira uma volta com um lado de manga e um lado de tronco. A volta se parte na dobra da axila (a linha entre as duas trocas de lado) e cada
lado ganha o seu pano, esticado como uma película de sabão entre a borda e a dobra; a dobra é dos dois."""
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
def voltas(F):
    H = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); u, inv, c = np.unique(np.sort(H, 1), axis=0, return_inverse=True, return_counts=True); sai = {}
    for a, b in H[c[inv.ravel()] == 1].tolist(): sai.setdefault(a, []).append(b)
    L = []
    while sai:
        s = next(iter(sai)); w = [s]
        while True:
            n = sai[w[-1]].pop()
            if not sai[w[-1]]: del sai[w[-1]]
            if n == s: break
            w.append(n)
            if n not in sai: w = []; break
        if w: L.append(w)
    return L
def pano(P, passo):
    """triângulos e pontos de dentro para a volta fechada P (n, d): a volta vai para um círculo e os pontos de dentro ficam na média dos vizinhos"""
    n = len(P); l = np.linalg.norm(np.roll(P[:, :3], -1, 0) - P[:, :3], axis=1); an = np.r_[0, np.cumsum(l)[:-1]] / l.sum() * 2 * np.pi; C = np.stack([np.cos(an), np.sin(an)], 1)
    c = P[:, :3].mean(0); area = .5 * np.linalg.norm(np.cross(P[:, :3] - c, np.roll(P[:, :3], -1, 0) - c), axis=1).sum(); h = np.clip(passo / np.sqrt(max(area, 1e-8) / np.pi), .05, .5)
    G = np.array([(i * h + (j % 2) * h / 2, j * h * .866) for j in range(-24, 25) for i in range(-24, 25)]); G = G[np.linalg.norm(G, axis=1) < 1 - .7 * h]
    v, _, T, ov, _, _ = delaunay_2d_cdt([Vector(q) for q in np.vstack([C, G])], [(i, (i + 1) % n) for i in range(n)], [], 1, 1e-7); assert len(v) == n + len(G) and all(o == [i] for i, o in enumerate(ov)), 'a volta se cruzou'
    v = np.array([q[:] for q in v]); T = np.array([t for t in T], int); q = v[T]; ar = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]); T[ar < 0] = T[ar < 0][:, ::-1]; T = T[np.abs(ar) > 1e-9]
    N = len(v); L = np.zeros((N, N)); [L.__setitem__((T[:, i], T[:, j]), 1.) for i in range(3) for j in range(3) if i != j]; L = L / np.maximum(L.sum(1, keepdims=True), 1); d = np.arange(n, N); Q = np.linalg.solve(np.eye(len(d)) - L[np.ix_(d, d)], L[np.ix_(d, np.arange(n))] @ P); r = np.linalg.norm(v[d], axis=1)
    return Q, T, r
def costura(X, F, UV, m, extras, cor, passo=.010, folga=.004):
    """extras: dados por ponto que também se interpolam; cor: imagem (h, w, 3) de baixo para cima; o pano novo leva a cor clara mais comum em volta, nunca o galão dourado. Devolve X, F, UV e os extras, com os pontos novos no fim"""
    D = np.hstack([X] + [np.asarray(e, float).reshape(len(X), -1) for e in extras]); novos, FN, UN = [], [], []; base = len(X); ce = X[F].mean(1); h, w = cor.shape[:2]
    for vo in voltas(F):
        k = [i for i in range(len(vo)) if m[vo[i]] != m[vo[i - 1]]]
        if len(k) != 2: continue
        vo = vo[k[0]:] + vo[:k[0]]; c = (k[1] - k[0]) % len(vo); a, b = vo[:c], vo[c:]; man, tro = (a, b) if m[a[0]] else (b, a)                                     # vo anda pela manga e volta pelo tronco
        A_, B_ = tro[-1], tro[0]; nl = max(1, int(np.linalg.norm(X[A_] - X[B_]) / passo)); t = (np.arange(1, nl) / nl)[:, None]; dobra = D[A_] * (1 - t) + D[B_] * t; ids = list(range(base, base + len(dobra))); novos.append(dobra); base += len(dobra)      # da ponta A à ponta B
        for lado, volta, dd in ((True, [A_] + man + [B_], dobra[::-1]), (False, tro, dobra)):
            borda = volta + (ids[::-1] if lado else ids); P = np.vstack([D[volta], dd]); Q, T, r = pano(P[::-1], passo); idx = np.r_[borda[::-1], np.arange(base, base + len(Q))]; T = idx[T]; todos = np.vstack([D] + novos + [Q]); q = todos[T][:, :, :3]
            nv = np.zeros((base + len(Q), 3)); [np.add.at(nv, T[:, i], np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])) for i in range(3)]; Q[:, :3] -= unit(nv[base:]) * (folga * np.clip((1 - r) / .3, 0, 1))[:, None]     # manga e tronco não se encostam
            perto = np.nonzero((m[F].all(1) if lado else ~m[F].any(1)) & (np.linalg.norm(ce[:, None] - X[volta][None, ::3], axis=2).min(1) < .05))[0]; uc = UV.reshape(-1, 3, 2)[perto].mean(1); px = np.clip((uc * [w, h]).astype(int), 8, [w - 9, h - 9]); J = np.array([cor[y - 6:y + 7, x - 6:x + 7].reshape(-1, 3) for x, y in px]); med = J.mean(1); bom = (med.max(1) > .5) & (med[:, 2] >= med[:, 0]) & (J.std(1).sum(1) < np.median(J.std(1).sum(1)) + 1e-6); junto = (np.linalg.norm(med[:, None] - med[None], axis=2) < .08) @ bom.astype(float); nota = np.where(bom, -junto, 1e9); melhor = uc[nota.argmin()]
            novos.append(Q); base += len(Q); FN.append(T); UN.append(np.broadcast_to(melhor, (len(T), 3, 2))); print('[ara] costura %s: volta de %d pontos, %d faces, dobra de %.0f mm, cor %s' % ('a manga ' if lado else 'o tronco', len(volta), len(T), 1e3 * np.linalg.norm(X[A_] - X[B_]), np.round(med[nota.argmin()], 2).tolist()))
    if not FN: return X, F, UV, extras
    N = np.vstack(novos); n = len(X); D = np.vstack([D, N]); r, i = [], 3
    for e in extras: g = np.asarray(e).reshape(n, -1).shape[1]; r.append(D[:, i:i + g].reshape((-1,) + np.asarray(e).shape[1:])); i += g
    return D[:, :3], np.vstack([F] + FN), np.concatenate([UV.reshape(-1, 3, 2)] + UN).reshape((-1,) + UV.shape[1:]), r
