"""Gola da camisa do Kaya: um viés costurado em volta da abertura, no lugar da vira rasgada que veio com o modelo.

Usado pelo k51d_bordas.py (faz), pelo k51e_pinta_bordas.py (pinta) e pelo k52_esqueleto.py (NOME do atributo dos vértices).
O viés é uma fita varrida pela beira alisada do pano: por fora assenta 1 mm acima dele, dobra na beira e desce por dentro.
"""
import numpy as np

NOME = 'Vies'          # atributo dos vértices que são do viés
# o corte da fita: (distância da beira para dentro do pano, altura sobre o pano), em milímetros, de fora para dentro
PERFIL = [(7.2, -0.6), (7.0, 0.45), (6.3, 0.95), (3.6, 1.05), (0.9, 1.00), (-0.8, 0.60), (-1.6, -0.35), (-1.7, -1.30), (-1.1, -2.30), (0.8, -2.90), (4.0, -3.10), (8.0, -3.20)]


def _ao_longo(a, sigma, passo):
    """Média gaussiana numa curva fechada; sigma em metros (um número ou um por ponto)."""
    n = len(a); s = np.broadcast_to(np.asarray(sigma, float) / passo, n); k = np.arange(-60, 61)
    w = np.exp(-0.5 * (k[None] / np.maximum(s[:, None], 1e-3)) ** 2); w /= w.sum(1, keepdims=True)
    return np.einsum('ik,ikc->ic', w, a[(np.arange(n)[:, None] + k[None]) % n])


def faz(o, corpo, faixa, ilhas):
    """Troca a vira velha pelo viés. 'faixa' é o retângulo do atlas dele. Devolve (objeto novo, pontos da beira)."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    from kaya_util import le, faz as cria, normais_np, arestas_np, laplaciano
    X, F, U = le(o); il = ilhas(F, len(X)); casca = np.bincount(il).argmax(); velha = np.zeros(len(F), bool)
    for i in np.unique(il):
        if i != casca and X[F[il == i]][..., 2].min() > 1.3: velha |= il == i
    Fc = F[il == casca]; e = np.stack([Fc, np.roll(Fc, -1, 1)], 2).reshape(-1, 2); s = np.sort(e, 1); u, inv, q = np.unique(s, axis=0, return_inverse=True, return_counts=True)
    b = e[q[inv.ravel()] == 1]; b = b[(X[b][:, :, 2] > 1.30).all(1)]; seg = {int(i): int(j) for i, j in b}
    v = int(b[0, 0]); volta = [v]
    while seg[volta[-1]] != v: volta.append(seg[volta[-1]])
    assert len(volta) == len(b), 'a beira da gola não é uma volta só'
    # a beira em passos iguais, alisada: mais nas costas, menos nos cantos do decote
    P = X[volta]; d = np.r_[0, np.cumsum(np.linalg.norm(np.roll(P, -1, 0) - P, axis=1))]; n = int(d[-1] / 0.0024); t = np.linspace(0, d[-1], n, endpoint=False); passo = d[-1] / n
    C = np.stack([np.interp(t, d, np.r_[P[:, c], P[:1, c]]) for c in range(3)], 1)
    decote = np.clip((0.060 - np.abs(C[:, 0])) / 0.025, 0, 1) * (C[:, 1] < -0.02); C = _ao_longo(C, 0.0075 - 0.0050 * decote, passo)
    # o quadro em cada ponto: para fora da pele (N) e para dentro do pano (B)
    A = arestas_np(Fc, len(X)); Nv = laplaciano(normais_np(X, Fc), A, len(X), voltas=6); usados = np.unique(Fc)
    N = np.zeros((n, 3))
    for i, c in enumerate(C):
        w = np.exp(-0.5 * ((X[usados] - c) ** 2).sum(1) / 0.007 ** 2); N[i] = (Nv[usados] * w[:, None]).sum(0)
    N = _ao_longo(N, 0.009, passo); T = np.roll(C, -1, 0) - np.roll(C, 1, 0); T /= np.linalg.norm(T, axis=1, keepdims=True)
    N -= T * (N * T).sum(1, keepdims=True); N /= np.linalg.norm(N, axis=1, keepdims=True); B = np.cross(N, T)
    miolo = np.array([X[Fc[(Fc == v).any(1)]].mean((0, 1)) for v in volta]); lado = ((miolo - P) * np.stack([np.interp(d[:-1], t, B[:, c]) for c in range(3)], 1)).sum(1)
    if np.median(lado) < 0: B = -B
    pano = BVHTree.FromPolygons([Vector(p) for p in X], [tuple(int(i) for i in f) for f in Fc]); Xk, Fk, _ = le(corpo); pele = BVHTree.FromPolygons([Vector(p) for p in Xk], [tuple(int(i) for i in f) for f in Fk])
    # onde a pele passa rente, a beira sobe até ficar 1,6 mm acima dela
    falta = np.zeros(n)
    for i in range(n):
        h = pele.find_nearest(Vector(C[i])); falta[i] = max(0.0, 0.0016 - (C[i] - np.array(h[0])) @ np.array(h[1]))
    C = C + N * _ao_longo(falta[:, None], 0.006, passo)
    linhas = []
    for k, (b_, h_) in enumerate(PERFIL):
        Q = C + B * b_ / 1000
        if b_ > 0.5:                                     # sobre (ou sob) o pano de verdade
            alt = np.full(n, np.nan)
            for i in range(n):
                r = pano.ray_cast(Vector(Q[i] + N[i] * 0.015), Vector(-N[i]), 0.035)
                if r[0] is not None and np.array(r[1]) @ N[i] > 0.2: alt[i] = 0.015 - r[3]
            tem = np.nonzero(np.isfinite(alt))[0]; alt = np.interp(np.arange(n), tem, alt[tem], period=n)
            # por fora, nunca abaixo do pano; por dentro, nunca acima
            fila_ = np.stack([np.roll(alt, q) for q in range(-2, 3)]); alt = fila_.max(0) if h_ > 0 else fila_.min(0) if h_ < -1 else alt
            Q = Q + N * (_ao_longo(alt[:, None], 0.005, passo) * np.clip(b_ / 3.5, 0, 1))
        linhas.append(Q + N * h_ / 1000)
    P = np.stack(linhas, 1); K = len(PERFIL); base = len(X); pf = np.array(PERFIL); comp = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pf, axis=0), axis=1))]; comp /= comp[-1]
    u0, v0, u1, v1 = faixa; um = (u0 + u1) / 2; fs, us = [], []
    for i in range(n):
        j = (i + 1) % n
        for k in range(K - 1):
            a, b2, c, d2 = base + i * K + k, base + j * K + k, base + j * K + k + 1, base + i * K + k + 1; y0, y1 = v0 + (v1 - v0) * comp[k], v0 + (v1 - v0) * comp[k + 1]
            fs += [(a, b2, c), (a, c, d2)]; us += [((um, y0), (um, y0), (um, y1)), ((um, y0), (um, y1), (um, y1))]
    fs = np.array(fs); us = np.array(us); p = np.concatenate([X, P.reshape(-1, 3)])
    fora = fs[(np.arange(len(fs)) // 2) % (K - 1) == 3]; nf = np.cross(p[fora[:, 1]] - p[fora[:, 0]], p[fora[:, 2]] - p[fora[:, 0]])
    if (nf * np.repeat(N, 2, 0)).sum() < 0: fs = fs[:, ::-1]; us = us[:, ::-1]
    # sem os vértices que ficaram soltos
    XX = p; FF = np.concatenate([F[~velha], fs]); UU = np.concatenate([U[~velha], us]); usa = np.zeros(len(XX), bool); usa[FF] = True; novo = np.cumsum(usa) - 1
    nome, mat = o.name, o.data.materials[0]; o = cria(nome, XX[usa], novo[FF], UU, mat); vies = (np.arange(len(XX)) >= base)[usa]
    a = o.data.attributes.new(NOME, 'FLOAT', 'POINT'); a.data.foreach_set('value', vies.astype(np.float32))
    print('[gola] viés de %.0f cm, %d faces, no lugar de %d; beira andou até %.1f mm; subiu da pele até %.1f mm' % (passo * n * 100, len(fs), int(velha.sum()), 1000 * max(np.linalg.norm(C - X[v], axis=1).min() for v in volta), falta.max() * 1000))
    return o, C, vies


def contorno(o, beira, vies):
    """Quanto do contorno do jogo cada vértice leva: nada na dobra do viés e no pano debaixo dele (ali a linha é a pintada)."""
    from kaya_util import le
    X = le(o)[0]; d = np.full(len(X), 1.0); alto = np.nonzero(X[:, 2] > 1.25)[0]
    for q in np.array_split(alto, 40): d[q] = np.linalg.norm(X[q][:, None] - beira[None], axis=2).min(1)
    w = np.clip((d - 0.006) / 0.005, 0, 1); k = np.arange(int(vies.sum())) % len(PERFIL); w[vies] = np.where((k >= 2) & (k <= 4), 1.0, 0.0)
    return w


def pinta(k, pano):
    """Cor do viés pela posição k (0 a 1) no corte da fita."""
    pf = np.array(PERFIL); comp = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pf, axis=0), axis=1))]; mm = np.clip(k, 0, 1) * comp[-1]
    b = np.interp(mm, comp, pf[:, 0]); dobra = comp[6]; c = np.repeat(np.asarray(pano, float)[None], len(mm), 0)

    def poe(c, cor, f): return c + (np.asarray(cor, float) - c) * np.clip(f, 0, 1)[:, None]
    c = poe(c, pano * np.array([0.60, 0.57, 0.56]), (1.35 - mm) / 0.35)                                              # a sombra onde ele assenta no pano
    c = poe(c, pano * np.array([0.84, 0.825, 0.81]), (0.42 - np.abs(b - 5.2)) / 0.22 * (mm < comp[5]))                # a costura
    c = poe(c, pano * np.array([0.30, 0.25, 0.24]), np.minimum((mm - dobra + 0.35) / 0.25, (dobra + 1.75 - mm) / 0.3))   # a linha da dobra
    return poe(c, pano * np.array([0.87, 0.85, 0.84]), (mm - dobra - 1.6) / 0.3)                                     # o avesso
