"""Apoio do punho: posa a pele do jogo com uma tabela de giros e mede quanto um dedo entra no outro ou na palma."""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kaya_mao as M  # noqa: E402

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
DIR = os.path.join(RAIZ, 'Builds', 'kaya', 'punho')


def malha(l='E'):
    z = np.load(os.path.join(DIR, 'malha.npz'))
    return z['V_' + l], z['T_' + l], z['W_' + l], [str(a) for a in z['nomes_' + l]]


def le_giros(arq):
    d = json.load(open(arq))
    return np.array(d['dobras']), {k: np.array(v) for k, v in d['giros'].items()}


def eixo_ang(R):
    a = math.acos(max(-1.0, min(1.0, (np.trace(R) - 1) / 2)))
    e = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]])
    return e, math.degrees(a)


def fracao(R, t):
    e, a = eixo_ang(R)
    return np.eye(3) if a < 1e-4 else M.rot(e, a * t)


def na_dobra(dob, G, f):
    """Os giros na dobra f, interpolados como o jogo faz (slerp entre chaves; abaixo de 0 segue o primeiro passo)."""
    x = f / (dob[1] - dob[0]); i = int(np.clip(int(x), 0, len(dob) - 2)); t = min(x - i, 1.0)
    return {k: g[i] @ fracao(g[i].T @ g[i + 1], t) for k, g in G.items()}


def posa(V, W, nomes, R):
    """Leva a pele V à pose dos giros R (um por osso, no quadro da mão). Devolve também os quadros de cada falange."""
    ind = {n: i for i, n in enumerate(nomes)}
    sai = np.maximum(1 - W.sum(1), 0)[:, None] * V
    Q = {}
    for d in M.DEDOS:
        j = M.J[d]; Ac = np.eye(3); p = np.array(j[0])
        for i in range(3):
            r = R['%s%d' % (d, i + 1)]
            if i:
                p = p + Ac @ (j[i] - j[i - 1])
            meio = Ac @ fracao(r, 0.5)
            sai += W[:, ind['%s%dHalf' % (d, i + 1)], None] * ((V - j[i]) @ meio.T + p)
            Ac = Ac @ r
            sai += W[:, ind['%s%d' % (d, i + 1)], None] * ((V - j[i]) @ Ac.T + p)
            Q[(d, i)] = (Ac, p)
        Q[(d, 'ponta')] = p + Ac @ (j[3] - j[2])
    return sai, Q


def partes(W, nomes):
    """Dedo de cada vértice (0 palma, 1 polegar ... 5 mínimo) e a falange que manda nele (0 a 2; -1 na palma)."""
    s = np.stack([sum(W[:, i] for i, n in enumerate(nomes) if n.startswith(d)) for d in M.DEDOS], 1)
    k = np.where(s.max(1) > 0.5, s.argmax(1) + 1, 0)
    f = np.stack([sum(W[:, i] for i, n in enumerate(nomes) if n[-1] == str(a) or n.endswith('%dHalf' % a)) for a in (1, 2, 3)], 1).argmax(1)
    return k, np.where(k > 0, f, -1)


def normais(V, T):
    c = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); n = np.zeros_like(V)
    for i in range(3):
        np.add.at(n, T[:, i], c)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def voltas(P, V, T, bloco=400):
    """Número de voltas da malha em torno de cada ponto (0 fora, 1 dentro, 2 dentro de duas partes)."""
    A, B, C = (V[T[:, i]].astype(np.float32) for i in range(3)); s = np.zeros(len(P))
    for i in range(0, len(P), bloco):
        p = P[i:i + bloco, None].astype(np.float32); a = A - p; b = B - p; c = C - p
        la, lb, lc = (np.sqrt((x * x).sum(-1)) for x in (a, b, c))
        num = (a * np.cross(b, c)).sum(-1)
        den = la * lb * lc + (a * b).sum(-1) * lc + (b * c).sum(-1) * la + (c * a).sum(-1) * lb
        s[i:i + bloco] = 2 * np.arctan2(num, den).sum(-1) / (4 * math.pi)
    return np.abs(s)                # o quadro da mão pode estar espelhado e virar o sentido dos triângulos


def prox(P, V, T, bloco=300):
    """Distância de cada ponto aos triângulos T (pontos amostrados: vértices, meios das arestas e centros)."""
    S = np.concatenate([V[np.unique(T)], V[T].mean(1), 0.5 * (V[T[:, 0]] + V[T[:, 1]]), 0.5 * (V[T[:, 1]] + V[T[:, 2]])]).astype(np.float32)
    d = np.empty(len(P)); q = np.empty(len(P), np.int64)
    for i in range(0, len(P), bloco):
        D = ((P[i:i + bloco, None].astype(np.float32) - S) ** 2).sum(-1); q[i:i + bloco] = D.argmin(1)
        d[i:i + bloco] = np.sqrt(D.min(1))
    return d, S[q]


NOMES = ('palma', 'polegar', 'indicador', 'médio', 'anular', 'mínimo')


def enterra(V0, X, T, k):
    """Quanto a pele de cada parte afunda em outra: {(a, b): (mm, vértices, onde)}, e o fundo por vértice.
    Dentro de b é onde a pele de b (sozinha) dá mais de meia volta no ponto; a raiz que as duas partilham não conta."""
    tk = k[T]; sai = {}; fundo = np.zeros(len(X)); quem = np.zeros(len(X), np.int64)
    for b in range(6):
        tb = T[(tk == b).any(1)]; vb = X[np.unique(tb)]
        lo, hi = vb.min(0), vb.max(0)
        alvo = np.nonzero((k != b) & (V0[:, 1] > 8) & ((X > lo) & (X < hi)).all(1))[0]
        if len(alvo) == 0:
            continue
        alvo = alvo[prox(V0[alvo], V0, tb)[0] > 7.0]
        if len(alvo) == 0:
            continue
        d = alvo[voltas(X[alvo], X, tb) > 0.5]
        if len(d) == 0:
            continue
        f, _ = prox(X[d], X, tb)
        m = f > fundo[d]; fundo[d[m]] = f[m]; quem[d[m]] = b
        for a in range(6):
            m = k[d] == a
            if m.any():
                q = d[m][f[m].argmax()]
                sai[(NOMES[a], NOMES[b])] = (float(f[m].max()), int(m.sum()), np.round(X[q], 1).tolist())
    return sai, fundo
