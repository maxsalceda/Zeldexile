"""Peças de couro por cima do Kaya: as ferramentas comuns das armaduras (roda dentro do Blender).

Uma armadura não toca no corpo nem na roupa básica: é feita por cima do que está em Builds/kaya/k53.blend (o mesmo que o jogo
tem) e sai num FBX só dela, com o mesmo esqueleto (vq_exporta.py). Cada peça é uma lista de Partes:

  - casca: a superfície da camisa (ou da calça), alisada como couro esticado e afastada do pano. Guarda de que ponto do pano
    veio, e por isso herda os pesos e as formas corretivas dele: nas poses em que o pano se dobra, o couro vai junto por fora.
  - tubo: anéis em volta de um membro (manga justa, perna), com o raio medido na pele.
  - vies: um cordão achatado ao longo de uma beirada; cada seção é rígida, como couro.
  - pano: o pedaço da roupa de baixo que continua à vista, copiado com os pesos e as formas dele. O que o couro esconde não
    existe na peça: não há o que atravessar.

Medidas em metros, no repouso (braços a 55 graus). O herói olha para -Y; a esquerda dele é +X.
"""
import copy
import json
import math
import os
import types

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from kaya_util import OUT, abre, arestas_np, le, matriz_pesos, normais_np
import kaya_corretivos as KC
import kaya_rig as KR
from kaya_pano import Pano

mm = 0.001


def suave(a, b, x):
    t = np.clip((np.asarray(x, np.float64) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def unit(v):
    v = np.asarray(v, np.float64)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def arvore(X, F):
    return BVHTree.FromPolygons([Vector(p) for p in X], [tuple(int(i) for i in f) for f in F])


# ---------------------------------------------------------------- o que já existe


class Roupa:
    """Uma malha do k53.blend: pontos, faces, UV, pesos na lista comum de ossos e formas corretivas com as normais delas."""

    def __init__(self, base, nome):
        o = bpy.data.objects[nome]
        self.nome = nome
        self.X, self.F, self.UV = le(o)
        self.X = self.X.astype(np.float64)
        W, nomes = matriz_pesos(o)
        self.W = np.zeros((len(self.X), len(base.ossos)))
        for i, nm in enumerate(nomes):
            if nm in base.io:
                self.W[:, base.io[nm]] = W[:, i]
        self.W /= np.maximum(self.W.sum(1, keepdims=True), 1e-9)
        self.D, self.Dn = {}, {}
        if o.data.shape_keys:
            z = np.load(os.path.join(OUT, 'k52_normais.npz'))
            for k in o.data.shape_keys.key_blocks:
                if k.name == 'Basis':
                    continue
                c = np.zeros(len(self.X) * 3)
                k.data.foreach_get('co', c)
                self.D[k.name] = c.reshape(-1, 3) - self.X
                self.Dn[k.name] = z['%s|%s' % (nome.split('_')[1], k.name)].astype(np.float64)
        self.N = normais_np(self.X, self.F)
        self.cor = np.ones((len(self.X), 4))
        ca = o.data.color_attributes
        if len(ca):
            c = np.zeros(len(self.X) * 4, np.float32)
            ca[0].data.foreach_get('color', c)
            self.cor = c.reshape(-1, 4).astype(np.float64)


class Base:
    def __init__(self, corpo=True):
        abre('k53.blend')
        self.arm = bpy.data.objects['Kaya']
        self.arm.data.pose_position = 'POSE'            # o k53 é gravado travado no repouso, para a exportação
        self.rig = json.load(open(os.path.join(OUT, 'k52_rig.json'), encoding='utf-8'))
        self.J = {k: np.array(v) for k, v in self.rig['juntas'].items()}
        self.ossos = [b.name for b in self.arm.data.bones]
        self.io = {k: i for i, k in enumerate(self.ossos)}
        self.rest = np.stack([np.array(b.matrix_local.inverted()) for b in self.arm.data.bones])
        self.camisa = Roupa(self, 'Kaya_Camisa')
        self.calca = Roupa(self, 'Kaya_Calca')
        self.corpo = Roupa(self, 'Kaya_Corpo') if corpo else None

    def matrizes(self):
        """Onde cada osso está agora, contra o repouso (4x4)."""
        bpy.context.view_layer.update()
        return np.stack([np.array(self.arm.pose.bones[k].matrix) for k in self.ossos]) @ self.rest

    def poses(self, peca):
        """As poses das formas corretivas da peça ('Camisa' ou 'Calca'): (nome, lado, matrizes, {forma: quanto})."""
        for p, nome in KC.FORMAS:
            if p != peca:
                continue
            for lado in (('dois',) if peca == 'Calca' else ('Left', 'Right')):
                KC.poe(self.arm, nome, lado)
                formas = [KC.chave(nome, l) for l in ('Left', 'Right')] + [KC.chave_meio(nome)] if lado == 'dois' else [KC.chave(nome, lado)]
                yield nome, lado, self.matrizes(), formas


def leva(X, W, B):
    """Pele linear: X (n,3) pelos pesos W (n,ossos) com as matrizes B."""
    T = np.einsum('nb,bij->nij', W, B[:, :3, :])
    return np.einsum('nij,nj->ni', T[:, :, :3], X) + T[:, :, 3]


def giro_da_pele(W, B):
    return np.einsum('nb,bij->nij', W, B[:, :3, :3])


# ---------------------------------------------------------------- malhas


def pedacos(F, n):
    """Número do pedaço conexo de cada ponto."""
    A = arestas_np(F, n)
    r = np.arange(n)
    while True:
        q = r.copy()
        np.minimum.at(q, A[:, 0], r[A[:, 1]])
        np.minimum.at(q, A[:, 1], r[A[:, 0]])
        q = q[q]
        if (q == r).all():
            return r
        r = q


class Alisa:
    """Média dos vizinhos numa malha fixa."""

    def __init__(self, F, n):
        self.A = arestas_np(F, n)
        self.n = n
        self.g = np.maximum(np.bincount(self.A.ravel(), minlength=n), 1).astype(np.float64)

    def media(self, V):
        V = np.asarray(V, np.float64)
        i, j = self.A[:, 0], self.A[:, 1]
        if V.ndim == 1:
            return (np.bincount(i, V[j], self.n) + np.bincount(j, V[i], self.n)) / self.g
        return np.stack([(np.bincount(i, V[j, c], self.n) + np.bincount(j, V[i, c], self.n)) / self.g for c in range(V.shape[1])], 1)

    def passa(self, V, voltas, forca=0.5, onde=None):
        f = forca if onde is None else (forca * onde if np.ndim(V) == 1 else (forca * onde)[:, None])
        for _ in range(voltas):
            V = V + (self.media(V) - V) * f
        return V

    def taubin(self, V, voltas, onde=None):
        """Alisa sem encolher."""
        for _ in range(voltas):
            V = self.passa(V, 1, 0.5, onde)
            V = self.passa(V, 1, -0.52, onde)
        return V


def giros(X, Q, al):
    """Quanto a vizinhança de cada ponto girou de X até Q (mínimos quadrados), já alisado."""
    i, j = al.A[:, 0], al.A[:, 1]
    e0, e = X[j] - X[i], Q[j] - Q[i]
    C = np.zeros((al.n, 3, 3))
    for a in range(3):
        for b in range(3):
            v = e[:, a] * e0[:, b]
            C[:, a, b] = np.bincount(i, v, al.n) + np.bincount(j, v, al.n)
    C = al.passa(C.reshape(-1, 9), 4).reshape(-1, 3, 3)
    U, _, Vt = np.linalg.svd(C)
    U[:, :, 2] *= np.sign(np.linalg.det(U @ Vt))[:, None]
    return U @ Vt


class Parte:
    """Um pedaço da peça. mistura: de quais pontos do pano cada ponto veio (k índices e pesos), para herdar tudo dele."""

    def __init__(self, nome, X, F, W, tinta='couro', UV=None, mat=0):
        self.nome, self.X, self.F, self.W = nome, np.asarray(X, np.float64), np.asarray(F, np.int64), np.asarray(W, np.float64)
        self.tinta, self.mat = tinta, mat
        self.UV = np.zeros((len(self.F), 3, 2)) if UV is None else np.asarray(UV, np.float64)
        self.campo = {}                 # por ponto: distâncias, comprimentos, coordenadas; é com isso que o vq_pinta desenha
        self.D, self.Dn = {}, {}
        self.cor = np.ones((len(self.X), 4))
        self.pose = None                # (matrizes, contexto) -> onde a parte fica numa pose; None: só a pele
        self.N0 = None                  # normais próprias no repouso
        self.luz = None                 # (Alisa, voltas): normais alisadas, para a sombra do desenho não seguir cada face

    def normais(self, X=None):
        n = normais_np(self.X if X is None else X, self.F)
        return n if self.luz is None else unit(self.luz[0].passa(n, self.luz[1], 0.5))

    def __len__(self):
        return len(self.X)


# ---------------------------------------------------------------- recorte


def recorta_por(X, F, f, extras):
    """Fica com o lado f > 0 da malha, cortando as faces bem na linha f = 0.

    Devolve X, F, extras já com os pontos novos, e os pares de pontos da beirada nova. extras: {nome: vetor por ponto}."""
    n = len(X)
    dentro = f > 0
    novo = {}
    Xs, Es = [X], {k: [v] for k, v in extras.items()}
    pares = []
    conta = [n]
    # ponto do corte em cada aresta que atravessa a linha
    A = arestas_np(F, n)
    cruza = A[dentro[A[:, 0]] != dentro[A[:, 1]]]
    t = f[cruza[:, 0]] / (f[cruza[:, 0]] - f[cruza[:, 1]])
    t = np.clip(t, 0.0, 1.0)
    for e, (a, b) in enumerate(cruza):
        novo[(int(a), int(b))] = n + e
    Xs.append(X[cruza[:, 0]] * (1 - t)[:, None] + X[cruza[:, 1]] * t[:, None])
    for k, v in extras.items():
        tt = t if v.ndim == 1 else t.reshape((-1,) + (1,) * (v.ndim - 1))
        Es[k].append(v[cruza[:, 0]] * (1 - tt) + v[cruza[:, 1]] * tt)
    conta[0] += len(cruza)

    def corte(a, b):
        return novo[(a, b) if a < b else (b, a)]

    d = dentro[F]
    s = d.sum(1)
    Fs = [F[s == 3]]
    origem = [np.nonzero(s == 3)[0]]
    extra_f, extra_o = [], []
    for i in np.nonzero(s == 1)[0]:
        k = int(np.argmax(d[i]))
        a, b, c = int(F[i, k]), int(F[i, (k + 1) % 3]), int(F[i, (k + 2) % 3])
        ab, ac = corte(a, b), corte(a, c)
        extra_f.append((a, ab, ac)); extra_o.append(i); pares.append((ab, ac))
    for i in np.nonzero(s == 2)[0]:
        k = int(np.argmin(d[i]))
        a, b, c = int(F[i, k]), int(F[i, (k + 1) % 3]), int(F[i, (k + 2) % 3])
        ab, ac = corte(a, b), corte(a, c)
        extra_f += [(ab, b, c), (ab, c, ac)]; extra_o += [i, i]; pares.append((ac, ab))
    if extra_f:
        Fs.append(np.array(extra_f, np.int64)); origem.append(np.array(extra_o))
    X = np.concatenate(Xs)
    F2 = np.concatenate(Fs)
    ex = {k: np.concatenate(v) for k, v in Es.items()}
    # faces de área nula (o corte passou em cima de um ponto) e pontos soltos saem
    ar = np.linalg.norm(np.cross(X[F2[:, 1]] - X[F2[:, 0]], X[F2[:, 2]] - X[F2[:, 0]]), axis=1)
    F2 = F2[ar > 1e-12]
    usa = np.zeros(len(X), bool); usa[F2] = True
    mapa = np.cumsum(usa) - 1
    pares = [(mapa[a], mapa[b]) for a, b in pares if usa[a] and usa[b] and a != b]
    return X[usa], mapa[F2], {k: v[usa] for k, v in ex.items()}, np.array(pares, np.int64).reshape(-1, 2)


def solda_curtas(X, F, extras, minimo=0.6 * mm):
    """Junta os pontos ligados por arestas curtas demais (o corte deixa lascas), sem mexer no resto."""
    n = len(X)
    A = arestas_np(F, n)
    c = A[np.linalg.norm(X[A[:, 0]] - X[A[:, 1]], axis=1) < minimo]
    r = np.arange(n)
    for a, b in c:
        while r[a] != a: a = r[a]
        while r[b] != b: b = r[b]
        if a != b: r[max(a, b)] = min(a, b)
    for v in range(n):
        while r[v] != r[r[v]]: r[v] = r[r[v]]
    F = r[F]
    F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]
    usa = np.zeros(n, bool); usa[F] = True
    mapa = np.cumsum(usa) - 1
    return X[usa], mapa[F], {k: v[usa] for k, v in extras.items()}


def beiradas(F, n):
    """As voltas da beirada, cada uma uma lista de pontos em ordem (com a malha à esquerda de quem anda nela)."""
    E = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    chave = E[:, 0] * (n + 1) + E[:, 1]
    volta = E[:, 1] * (n + 1) + E[:, 0]
    so = E[~np.isin(chave, volta)]
    prox = {}
    for a, b in so:
        prox.setdefault(int(a), []).append(int(b))
    voltas = []
    while prox:
        a = next(iter(prox))
        linha = [a]
        while True:
            seg = prox.get(linha[-1])
            if not seg:
                break
            b = seg.pop()
            if not seg:
                del prox[linha[-1]]
            if b == a:
                voltas.append((linha, True)); break
            linha.append(b)
        else:
            continue
        if not voltas or voltas[-1][0] is not linha:
            voltas.append((linha, False))
    return sorted([v for v in voltas if len(v[0]) > 3], key=lambda v: -len(v[0]))


# ---------------------------------------------------------------- linhas


def comprimento(P, fechada):
    Q = np.concatenate([P, P[:1]]) if fechada else P
    return np.r_[0.0, np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))]


def reamostra(P, passo, fechada, junto=()):
    """Pontos a cada 'passo' ao longo da linha; junto: outros vetores por ponto levados do mesmo jeito."""
    c = comprimento(P, fechada)
    n = max(int(round(c[-1] / passo)), 8)
    s = np.linspace(0, c[-1], n, endpoint=False) if fechada else np.linspace(0, c[-1], n + 1)

    def em(V):
        V = np.asarray(V, np.float64)
        V = np.concatenate([V, V[:1]]) if fechada else V
        f = V.reshape(len(V), -1)
        return np.stack([np.interp(s, c, f[:, k]) for k in range(f.shape[1])], 1).reshape((len(s),) + V.shape[1:])
    return em(P), s, [em(v) for v in junto]


def vincos(F, Q):
    """As arestas internas (n,2) e o quanto cada uma dobra: 1 lisa, 0 em esquadro, -1 dobrada sobre si."""
    n = unit(np.cross(Q[F[:, 1]] - Q[F[:, 0]], Q[F[:, 2]] - Q[F[:, 0]])); e = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); f = np.tile(np.arange(len(F)), 3)
    o = np.lexsort((e[:, 1], e[:, 0])); e, f = e[o], f[o]; par = np.nonzero((e[1:] == e[:-1]).all(1))[0]
    return e[par], (n[f[par]] * n[f[par + 1]]).sum(1)


def placa(al, Q, livre, corpo, folga, solto=0.004, voltas=900):
    """Refaz os pontos livres (0 a 1) como uma chapa que só quer ficar lisa, presa ao resto e nunca por dentro do corpo.

    É o couro passando por cima de um vinco: onde a pele e o linho entram na dobra, ele faz ponte."""
    ids = np.nonzero(al.passa((livre > 1e-3).astype(float), 4) > 1e-7)[0]
    if not len(ids): return Q
    m = np.full(al.n, -1); m[ids] = np.arange(len(ids)); A = m[al.A]; A = A[(A >= 0).all(1)]; n = len(ids); i, j = np.concatenate([A[:, 0], A[:, 1]]), np.concatenate([A[:, 1], A[:, 0]]); g = np.maximum(np.bincount(i, minlength=n), 1).astype(float)
    dentro = (g >= al.g[ids]).astype(float)[:, None]; soma = lambda V: np.stack([np.bincount(i, V[j, c], n) for c in range(3)], 1); q, alvo = Q[ids].copy(), Q[ids].copy(); fixo = livre[ids] <= 1e-3
    lap = lambda V: dentro * (soma(V) / g[:, None] - V); volta = lambda V: soma(dentro * V / g[:, None]) - dentro * V

    def resolve(w, b, x):                                      # gradiente conjugado: a chapa mais os pesos
        w = w[:, None]; M = 1 / (1.2 + w); liga = ~fixo[:, None]; K = lambda V: volta(lap(V)) + w * V
        r = (w * b - K(x)) * liga; z = M * r; d = z.copy(); rz = (r * z).sum(0)
        for _ in range(voltas):
            Kd = K(d) * liga; a = rz / np.maximum((d * Kd).sum(0), 1e-30); x = x + a * d; r = r - a * Kd; z = M * r; novo = (r * z).sum(0)
            if np.abs(r).max() < 1e-8: break
            d = z + d * (novo / np.maximum(rz, 1e-30)); rz = novo
        return x
    w = 0.6 * (1 - livre[ids]) ** 3 + solto; q = resolve(w, alvo, q)
    for _ in range(5):
        e = empurra(q, corpo, folga); fora = np.linalg.norm(e - q, axis=1) > 0.05 * mm
        if not (fora & ~fixo).any(): break
        w2 = w + 0.5 * fora; q = resolve(w2, (w[:, None] * alvo + 0.5 * fora[:, None] * e) / w2[:, None], q)
    Q = Q.copy(); Q[ids] = q; return Q


def alisa_linha(V, sigma, fechada):
    """Alisa ao longo da linha (sigma em pontos); nas abertas as pontas ficam no lugar."""
    if sigma <= 0:
        return V
    m = int(3 * sigma) + 1
    k = np.exp(-0.5 * (np.arange(-m, m + 1) / sigma) ** 2); k /= k.sum()
    f = np.asarray(V, np.float64).reshape(len(V), -1)
    if fechada:
        r = int(np.ceil(m / len(f)))
        b = np.concatenate([f] * (2 * r + 1)); ini = r * len(f) - m
        b = b[ini:ini + len(f) + 2 * m]
    else:
        m2 = min(m, len(f) - 1)
        b = np.concatenate([2 * f[0] - f[m2:0:-1], f, 2 * f[-1] - f[-2:-m2 - 2:-1]])
        if m2 < m:
            b = np.pad(b, ((m - m2, m - m2), (0, 0)), mode='edge')
    s = np.stack([np.convolve(b[:, c], k, 'valid') for c in range(f.shape[1])], 1)
    if not fechada:
        s[0], s[-1] = f[0], f[-1]
    return s.reshape(np.shape(V))


class NaMalha:
    """Pontos presos a uma malha: cada um guarda a face, as coordenadas nela e a distância, e volta em qualquer pose."""

    def __init__(self, P, X, F, bvh=None):
        from kaya_util import baricentricas
        self.X, self.F = X, F
        bvh = bvh or arvore(X, F)
        self.t = np.zeros((len(P), 3), np.int64); self.b = np.zeros((len(P), 3)); self.dist = np.zeros(len(P))
        for i, p in enumerate(P):
            loc, _, f, d = bvh.find_nearest(Vector(p))
            t = F[f]; b = np.maximum(np.array(baricentricas(np.array(loc), X[t[0]], X[t[1]], X[t[2]])), 0)
            self.t[i], self.b[i], self.dist[i] = t, b / max(b.sum(), 1e-12), d
        self.P = np.asarray(P, np.float64)

    def leva(self, V):
        """Um vetor por ponto da malha levado aos pontos presos."""
        V = np.asarray(V, np.float64)
        return sum(V[self.t[:, k]] * self.b[:, k].reshape((-1,) + (1,) * (V.ndim - 1)) for k in range(3))

    def na_pose(self, Q, R):
        """Os pontos com a malha em Q, girando com ela (R: giro de cada ponto da malha)."""
        s = 0
        for k in range(3):
            v = self.t[:, k]
            s = s + (Q[v] + np.einsum('nij,nj->ni', R[v], self.P - self.X[v])) * self.b[:, k][:, None]
        return s


# ---------------------------------------------------------------- partes


def quadros_da_linha(P, N, fechada):
    """Em cada ponto da linha: ao longo, para o lado e para fora (colunas)."""
    if fechada:
        t = np.roll(P, -1, 0) - np.roll(P, 1, 0)
    else:
        t = np.gradient(P, axis=0)
    t = unit(t)
    n = unit(N - t * (N * t).sum(1, keepdims=True))
    return np.stack([t, np.cross(n, t), n], 2)


def cordao(nome, P, N, W, perfil, fechada, tinta='vies', repete=None, tampa=True, liga=None, sigma=0.0, chato=False):
    """Um perfil varrido ao longo de uma linha. perfil: pontos (para o lado, para fora) em metros, em volta (fechado).

    repete: metros de linha para ir de 0 a 1 em u (a textura vai e volta, sem costura). liga: função (contexto) -> (P, N) na
    pose; sem ela a parte só segue os pesos."""
    perfil = np.asarray(perfil, np.float64); K = len(perfil); n = len(P)
    G = quadros_da_linha(P, N, fechada)

    def poe(P_, G_):
        return (P_[:, None] + G_[:, None, :, 1] * perfil[None, :, :1] + G_[:, None, :, 2] * perfil[None, :, 1:]).reshape(-1, 3)
    X = poe(P, G)
    s = comprimento(P, fechada); c = comprimento(perfil, True); c = np.r_[c[:-1] / c[-2], 1.0] if chato else c / c[-1]      # chato: o desenho ocupa só a face de fora
    F, UV = [], []
    rep = repete or s[-1]

    def vai(x):                                   # vai e volta entre 0 e 1
        y = (x / rep) % 2.0
        return y if y <= 1 else 2 - y
    for i in range(n if fechada else n - 1):
        j = (i + 1) % n; u0, u1 = vai(s[i]), vai(s[i + 1])
        if abs(u1 - u0) < 0.25 * (s[i + 1] - s[i]) / rep: u1 = u0
        for k in range(K):
            m = (k + 1) % K; a, b, c_, d = i * K + k, j * K + k, j * K + m, i * K + m
            F += [(a, b, c_), (a, c_, d)]
            UV += [((u0, c[k]), (u1, c[k]), (u1, c[k + 1])), ((u0, c[k]), (u1, c[k + 1]), (u0, c[k + 1]))]
    F, UV = np.array(F, np.int64), np.array(UV)
    if not fechada and tampa:
        for i, sinal in ((0, 1), (n - 1, -1)):
            meio = len(X); X = np.concatenate([X, X[i * K:(i + 1) * K].mean(0)[None]])
            f = [(meio, i * K + (k + 1) % K, i * K + k) if sinal > 0 else (meio, i * K + k, i * K + (k + 1) % K) for k in range(K)]
            u = vai(s[i])
            F = np.concatenate([F, np.array(f)]); UV = np.concatenate([UV, np.array([((u, 0.5), (u, 0.4), (u, 0.6))] * K)])
    # as faces olham para fora do perfil?
    v0, v1, v2 = X[F[0]]
    if np.cross(v1 - v0, v2 - v0) @ ((v0 + v1 + v2) / 3 - P[0]) < 0:
        F = F[:, ::-1]; UV = UV[:, ::-1]
    dona = np.repeat(np.arange(n), K)
    if len(X) > n * K:
        dona = np.r_[dona, [0, n - 1]]
    p = Parte(nome, X, F, np.asarray(W)[dona], tinta, UV)
    local = np.einsum('nji,nj->ni', G[dona], X - P[dona])
    if liga is not None:
        def pose(B, ctx):
            Pq, Nq = liga(B, ctx)
            if sigma: Pq, Nq = alisa_linha(Pq, sigma, fechada), alisa_linha(Nq, sigma, fechada)
            Gq = quadros_da_linha(Pq, Nq, fechada)
            return Pq[dona] + np.einsum('nij,nj->ni', Gq[dona], local)
        p.pose = pose
    p.campo['s'] = s[:n][dona]
    return p


def oval(largo, alto, n=10, base=0.0):
    """Perfil oval achatado, com o fundo em 'base'."""
    a = np.linspace(0, 2 * math.pi, n, endpoint=False)
    return np.stack([np.sin(a) * largo * 0.5, base + alto * 0.5 - np.cos(a) * alto * 0.5], 1)


def torno(nome, perfil, voltas=24, tinta='metal'):
    """Um botão torneado: perfil [(raio, altura)] de fora para o meio, em volta de +Z. Sem lugar ainda (ver finca)."""
    perfil = np.asarray(perfil, np.float64); a = np.linspace(0, 2 * math.pi, voltas, endpoint=False)
    X, F, UV = [], [], []
    for r, h in perfil:
        X += [(r * math.cos(t), r * math.sin(t), h) for t in a]
    R = perfil[:, 0].max()
    X = np.array(X)
    for i in range(len(perfil) - 1):
        for k in range(voltas):
            m = (k + 1) % voltas
            F += [(i * voltas + k, i * voltas + m, (i + 1) * voltas + m), (i * voltas + k, (i + 1) * voltas + m, (i + 1) * voltas + k)]
    if perfil[-1, 0] > 1e-6:
        c = len(X); X = np.concatenate([X, [[0, 0, perfil[-1, 1]]]]); b = (len(perfil) - 1) * voltas
        F += [(b + k, b + (k + 1) % voltas, c) for k in range(voltas)]
    F = np.array(F, np.int64)
    ok = np.linalg.norm(np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]), axis=1) > 1e-14
    F = F[ok]
    UV = 0.5 + X[F][:, :, :2] / (2 * R)
    return Parte(nome, X, F, np.zeros((len(X), 1)), tinta, UV)


def finca(parte, onde, fora, cima, W, liga=None):
    """Põe uma parte rígida (feita na origem, +Z para fora, +Y para cima) num lugar. W: os pesos do lugar (um só para toda ela).
    liga: (matrizes, contexto) -> (ponto, fora, cima) na pose."""
    def quadro(f, c):
        z = unit(np.asarray(f, np.float64)); y = unit(np.asarray(c, np.float64) - z * (np.asarray(c) @ z)); return np.stack([np.cross(y, z), y, z], 1)
    G = quadro(fora, cima); local = parte.X.copy()
    p = Parte(parte.nome, np.asarray(onde) + local @ G.T, parte.F, np.repeat(np.asarray(W).reshape(1, -1), len(local), 0), parte.tinta, parte.UV, parte.mat)
    p.campo = dict(parte.campo)
    if liga is not None:
        def pose(B, ctx):
            o, f, c = liga(B, ctx); return np.asarray(o) + local @ quadro(f, c).T
        p.pose = pose
    return p


def forro(parte, faixa, fundo, tinta='forro'):
    """A face de dentro do couro junto das beiradas: a mesma malha, mais para dentro e virada. faixa: distância de cada ponto à
    beirada e até onde o forro vai."""
    d, ate = faixa
    sel = (d[parte.F] < ate).any(1)
    F = parte.F[sel]
    usa = np.zeros(len(parte), bool); usa[F] = True
    mapa = np.cumsum(usa) - 1; ids = np.nonzero(usa)[0]
    p = Parte(parte.nome + '_forro', parte.X[ids] - parte.normais()[ids] * fundo, mapa[F][:, ::-1], parte.W[ids], tinta, parte.UV[sel][:, ::-1])
    p.campo = {k: v[ids] for k, v in parte.campo.items()}

    def pose(B, ctx):
        Q = ctx[parte.nome]; return Q[ids] - parte.normais(Q)[ids] * fundo
    p.pose = pose
    return p


def copia_de_pano(roupa, nome, fica, mat):
    """O pedaço da roupa de baixo que continua à vista. fica: por face."""
    F = roupa.F[fica]
    usa = np.zeros(len(roupa.X), bool); usa[F] = True
    mapa = np.cumsum(usa) - 1; ids = np.nonzero(usa)[0]
    p = Parte(nome, roupa.X[ids], mapa[F], roupa.W[ids], 'pano', roupa.UV[fica], mat)
    p.D = {k: v[ids] for k, v in roupa.D.items()}
    p.Dn = {k: v[ids] for k, v in roupa.Dn.items()}
    p.N0 = roupa.N[ids]                      # as normais da peça inteira: a do recorte mudaria na beirada
    p.cor = roupa.cor[ids]
    p.pronta = True
    return p


def prende_pano(pano, amarras):
    """O pano debaixo do couro passa a ser levado por ele: com pesos próprios ele fura a beirada quando o corpo dobra.

    amarras: [(parte de couro, ou os pesos de uma peça rígida, quanto (n,))]; o que sobra segue a roupa inteira, como antes.
    Devolve o acabamento, para depois de formas_corretivas."""
    solto = copy.copy(pano); solto.D, solto.Dn = dict(pano.D), dict(pano.Dn); lig = []
    for couro, k in amarras:
        if isinstance(couro, Parte): sob = NaMalha(pano.X, couro.X, couro.F); lig.append((couro, sob, sob.leva(couro.W), k[:, None]))
        else: lig.append((None, None, np.tile(couro, (len(pano.X), 1)), k[:, None]))
    livre = 1 - sum(l[3] for l in lig); pano.W = quatro(solto.W * livre + sum(l[2] * l[3] for l in lig)); pano.pronta = False

    def pose(B, ctx):
        fs = [f for f in (KC.chave(ctx['pose'], 'Left'), KC.chave(ctx['pose'], 'Right'), KC.chave_meio(ctx['pose'])) if f in solto.D] if ctx['lado'] == 'dois' else [KC.chave(ctx['pose'], ctx['lado'])]
        Q = leva(solto.X + sum(solto.D[f] for f in fs), solto.W, B) * livre
        for couro, sob, W, k in lig:
            q = leva(pano.X, W, B)
            if couro is not None: q = q + sob.leva(ctx[couro.nome] - leva(couro.X, couro.W, B))
            Q = Q + q * k
        return Q

    def acaba():
        so = livre[:, 0] > 0.9999; longe = max(np.abs(pano.D[f] - solto.D[f])[so].max() for f in solto.D); print('[couro] %s: %d pontos presos ao couro; nos soltos as dobras mudam no máximo %.2f mm' % (pano.nome, (~so).sum(), longe * 1000))
        for f in solto.D: pano.D[f][so] = solto.D[f][so]
        pano.Dn = solto.Dn                     # a luz do pano à vista não muda
    pano.pose = pose; return solto, acaba


COXAS = [(g, 0) for g in (25, 40, 55, 70, 88, 108, 125)] + [(45, 25), (45, -14), (65, 25), (65, -14), (0, 25), (0, 45), (25, 45)]      # graus: para a frente, para o lado


def poe_coxa(base, um, frente, lado):
    from kaya_util import solta_pose, aponta_osso
    solta_pose(base.arm); a, l = math.radians(frente), math.radians(lado); s = 1 if um == 'Left' else -1
    aponta_osso(base.arm, um + 'UpLeg', (s * math.sin(l), -math.sin(a) * math.cos(l), -math.cos(a) * math.cos(l))); KR.resolve(base.arm); bpy.context.view_layer.update()
    return base.matrizes()


def coxas(base, um):
    """[(matrizes, {forma: quanto entra})] de cada pose de COXAS. Resolver os ossos auxiliares leva 4 s por pose: fica guardado."""
    arq = os.path.join(OUT, 'vaqueiro', 'coxas_%s.npz' % um); chave_ = json.dumps(COXAS)
    if os.path.exists(arq) and os.path.getmtime(arq) > max(os.path.getmtime(q) for q in (os.path.join(OUT, 'k52_rig.json'), KC.__file__)):
        z = np.load(arq)
        if str(z['chave']) == chave_: return list(zip(z['B'], json.loads(str(z['acesas']))))
    r = [(poe_coxa(base, um, *c), formas_acesas(base, 'Calca')) for c in COXAS]
    os.makedirs(os.path.dirname(arq), exist_ok=True)
    np.savez_compressed(arq, chave=chave_, B=np.array([b for b, _ in r]), acesas=json.dumps([{f: float(w) for f, w in a.items()} for _, a in r])); return r


def relaxa_dobras(base, p, onde, voltas=80, passo=0.5, lasca=0.0, estica=0.0, guarda=0.0):
    """Refaz as dobras de p para o pano ficar solto em todo o caminho da coxa, não só na pose em que cada dobra foi feita.

    onde {perna: (n,)}: quanto cada ponto pode andar nas formas dela. Cada volta mede, em cada pose, quanto o ponto foge da
    média dos vizinhos e leva isso de volta às formas acesas nela, na proporção de cada uma: o pano se acomoda liso entre o
    que está preso, como um tecido que cede, e não em pontas. lasca: a fração da altura de repouso que toda face conserva; sem
    ela o pano que sobra some encolhido, em vez de cair em dobras largas. estica: até quantas vezes o comprimento de repouso uma
    aresta pode chegar; guarda: quanto do lugar que tem entre os vizinhos cada ponto conserva. Sem os dois o desenho pintado no pano
    (o bolso) se deforma."""
    toda = arestas_np(p.F, len(p.X)); n0 = p.normais()
    for um, _ in KR.LADOS:
        mexe = onde[um] > 1e-3; A = toda[mexe[toda].any(1)]; ids = np.unique(A); m_ = np.zeros(len(p.X), int); m_[ids] = np.arange(len(ids)); A = m_[A]; n = len(ids)
        i_, j_ = np.concatenate([A[:, 0], A[:, 1]]), np.concatenate([A[:, 1], A[:, 0]]); o = np.argsort(i_, kind='stable'); i_, j_ = i_[o], j_[o]; quantos = np.bincount(i_, minlength=n); ini = np.r_[0, np.cumsum(quantos)[:-1]]
        foge = lambda Q: np.add.reduceat(Q[j_], ini, 0) / quantos[:, None] - Q
        X, W, forca = p.X[ids], p.W[ids], onde[um][ids][:, None]
        if lasca: rede = types.SimpleNamespace(X=X, F=m_[p.F[np.isin(p.F, ids).all(1)]], n=n)
        l0 = np.linalg.norm(X[A[:, 1]] - X[A[:, 0]], axis=1); lugar = foge(X) * guarda; nx = n0[ids]; lugar -= nx * (lugar * nx).sum(1)[:, None]
        P = []; D = {}; soma = {}
        for B, todas in coxas(base, um):
            ac = {f: w for f, w in todas.items() if f in p.D and w > 0.03 and not f.endswith('M')}
            if ac: M = giro_da_pele(W, B); P.append((leva(X, W, B), M, ac))
            for f, w in ac.items(): soma[f] = soma.get(f, 0) + w * w; D[f] = p.D[f][ids].copy()
        for _ in range(voltas):
            anda = {f: 0 for f in soma}
            for L, M, ac in P:
                Q = L + np.einsum('nij,nj->ni', M, sum(D[f] * w for f, w in ac.items())); d = foge(Q) - np.einsum('nij,nj->ni', M, lugar)
                if estica:
                    e = Q[A[:, 1]] - Q[A[:, 0]]; c = np.linalg.norm(e, axis=1); e *= (np.maximum(c - estica * l0, 0) / np.maximum(c, 1e-9) * 0.5)[:, None]; longa = (c > estica * l0).astype(float)
                    d = d + 1.5 * np.stack([np.bincount(A[:, 0], e[:, k], n) - np.bincount(A[:, 1], e[:, k], n) for k in range(3)], 1) / np.maximum(np.bincount(A[:, 0], longa, n) + np.bincount(A[:, 1], longa, n), 1)[:, None]
                if lasca: d = d + 3 * Pano.abre_lascas(rede, Q, lasca)
                d = np.einsum('nji,nj->ni', M, d)
                for f, w in ac.items(): anda[f] = anda[f] + d * w
            for f, d in anda.items(): D[f] = D[f] + d * forca * (passo / max(soma[f], 0.3))
        for f in D: q = p.D[f].copy(); q[ids] = D[f]; p.D[f] = q
        # a luz acompanha em todo o caminho: as normais das formas são as que melhor acertam as da malha em todas as poses juntas
        k = suave(0, 0.3, onde[um])[:, None]; fs = sorted(D); S = np.zeros((len(fs), len(fs))); R = np.zeros((len(fs), len(p.X), 3)); al = Alisa(p.F, len(p.X))
        for B, todas in coxas(base, um):
            w = np.array([todas[f] for f in fs]); n = unit(al.passa(p.normais(leva(p.X + sum(p.D[f] * w_ for f, w_ in zip(fs, w)), p.W, B)), 6))
            alvo = unit(np.linalg.solve(giro_da_pele(p.W, B), n[:, :, None])[:, :, 0]) - n0; S += np.outer(w, w); R += w[:, None, None] * alvo
        novo = np.einsum('fg,gni->fni', np.linalg.inv(S + 0.02 * np.eye(len(fs))), R)
        for f, d in zip(fs, novo): p.Dn[f] = p.Dn[f] * (1 - k) + d * k


def acerta_dobras(base, p, um, pano, *outras):
    """As dobras de uma tira presa ao pano, para ela seguir por cima dele em todo o caminho da coxa e não só na pose de cada dobra:
    em cada pose de COXAS, onde p deveria estar (p.pose, com o pano e as outras partes como ficam ali); as dobras são as que melhor
    acertam todas."""
    P = coxas(base, um); fs = sorted(f for f in P[0][1] if f in p.D and f.endswith(KC.chave('', um))); S = np.zeros((len(fs), len(fs))); R = np.zeros((len(fs), len(p.X), 3)); Rn = R.copy(); n0 = p.normais()
    for B, todas in P:
        w = np.array([todas[f] for f in fs])
        if w.sum() < 0.05: continue
        ctx = {q.nome: leva(q.X + sum(q.D[f] * w_ for f, w_ in zip(fs, w)), q.W, B) for q in (pano,) + outras}; ctx.update(pose=None, lado=um); Q = p.pose(B, ctx); M = giro_da_pele(p.W, B)
        S += np.outer(w, w); R += w[:, None, None] * np.linalg.solve(M, (Q - leva(p.X, p.W, B))[:, :, None])[:, :, 0]; Rn += w[:, None, None] * (unit(np.linalg.solve(M, p.normais(Q)[:, :, None])[:, :, 0]) - n0)
    G = np.linalg.inv(S + 0.02 * np.eye(len(fs)))
    for f, d, dn in zip(fs, np.einsum('fg,gni->fni', G, R), np.einsum('fg,gni->fni', G, Rn)): p.D[f], p.Dn[f] = d, dn


def quadro(f, c):
    """Uma base (colunas) com a frente f e o lado de cima perto de c."""
    f = unit(f); c = unit(c - f * (c @ f)); return np.stack([f, c, np.cross(f, c)], 1)


def ponte(P, N, ia, ib, embaixo, em_cima, gira=(0.7, 0.35)):
    """Uma fita P (n,3) entre dois pontos rígidos: até ia vai com 'embaixo' e de ib em diante com 'em_cima' (giro 3x3, translação).

    No meio é uma curva lisa; o que a fita tinha de próprio em repouso vai junto, encolhido com ela. gira: quanto cada ponta vira
    para o lado da outra (0 sai sempre reta, 1 aponta para ela), como couro preso por um rebite só."""
    (Ra, ta), (Rb, tb) = embaixo, em_cima; Qa, Qb = P @ Ra.T + ta, P @ Rb.T + tb; g = np.gradient(P, axis=0); u = np.clip((np.arange(len(P)) - ia) / (ib - ia), 0, 1)[:, None]; s = suave(0, 1, u)

    def curva(a, b, da, db):
        m = np.linalg.norm(b - a); return (2 * u ** 3 - 3 * u ** 2 + 1) * a + (u ** 3 - 2 * u ** 2 + u) * unit(da) * m + (3 * u ** 2 - 2 * u ** 3) * b + (u ** 3 - u ** 2) * unit(db) * m
    a, b = Qa[ia], Qb[ib]; vira = lambda R, d, q: unit(unit(R @ d) * (1 - q) + (unit(b - a) - unit(R @ (P[ib] - P[ia])) + unit(R @ d)) * q); da, db = vira(Ra, g[ia], gira[0]), vira(Rb, g[ib], gira[1])
    resto = P - curva(P[ia], P[ib], g[ia], g[ib]); k = min(np.linalg.norm(b - a) / np.linalg.norm(P[ib] - P[ia]), 1.0)
    Q = curva(a, b, da, db) + k * ((resto @ Ra.T) * (1 - s) + (resto @ Rb.T) * s); Q[:ia], Q[ib:] = Qa[:ia], Qb[ib:]
    return Q, unit((N @ Ra.T) * (1 - s) + (N @ Rb.T) * s)


def raio_em_volta(bvh, centros, dirs, longe, padrao=None):
    """A distância da última superfície que cada raio atravessa do centro para fora (até 'longe')."""
    r = np.full(len(centros), np.nan)
    for i, (c, d) in enumerate(zip(centros, dirs)):
        o = Vector(c); v = Vector(d); anda = 0.0
        while True:
            h = bvh.ray_cast(o, v, longe - anda)
            if h[0] is None:
                break
            anda = (h[0] - Vector(c)).dot(v); r[i] = anda
            o = h[0] + v * 2e-4; anda += 2e-4
            if anda >= longe:
                break
    if padrao is not None:
        r[np.isnan(r)] = padrao
    return r


# ---------------------------------------------------------------- formas corretivas e gravação


def quatro(W):
    """O jogo leva cada ponto por quatro ossos no máximo: os mais fracos saem antes de as formas serem medidas, não depois."""
    k = np.argpartition(-W, 3, axis=1)[:, :4]; R = np.zeros_like(W); np.put_along_axis(R, k, np.take_along_axis(W, k, 1), 1)
    R[R < 0.002] = 0; return R / R.sum(1, keepdims=True)


def formas_corretivas(base, peca, roupa, partes, prepara=None):
    """Põe todas as partes em cada pose da roupa de baixo e guarda a diferença como forma, com as normais.

    prepara(matrizes, contexto): roda antes das partes; o contexto traz 'pano' (a roupa já corrigida na pose), 'giros' (o
    giro de cada ponto dela), e depois, por nome, onde cada parte ficou."""
    al = Alisa(roupa.F, len(roupa.X))
    for p in partes: p.W = quatro(p.W)
    for nome, lado, B, formas in base.poses(peca):
        total = sum(roupa.D[f] for f in formas)
        Qp = leva(roupa.X + total, roupa.W, B)
        ctx = {'pano': Qp, 'giros': giros(roupa.X, Qp, al), 'pose': nome, 'lado': lado}
        if prepara is not None:
            prepara(B, ctx)
        for p in partes:
            P = leva(p.X, p.W, B)
            if getattr(p, 'pronta', False):
                ctx[p.nome] = leva(p.X + sum(p.D[f] for f in formas), p.W, B); continue
            Q = P if p.pose is None else p.pose(B, ctx)
            ctx[p.nome] = Q
            M = giro_da_pele(p.W, B)
            D = np.linalg.solve(M, (Q - P)[:, :, None])[:, :, 0]
            Nq = unit(np.linalg.solve(M, p.normais(Q)[:, :, None])[:, :, 0])
            Dn = Nq - (p.N0 if p.N0 is not None else p.normais())
            longe = np.linalg.norm(D, axis=1) > 1e-6
            Dn = Dn * longe[:, None] if not longe.any() else Dn
            if lado == 'dois':
                larg = KC.MEIO[peca]
                l, r = suave(0, larg, p.X[:, 0])[:, None], suave(0, larg, -p.X[:, 0])[:, None]
                for f, parte in zip(formas, (l, r, 1 - l - r)):
                    p.D[f], p.Dn[f] = D * parte, Dn * parte
            else:
                p.D[formas[0]], p.Dn[formas[0]] = D, Dn


def grava(arquivo, partes, **mais):
    """Todas as partes num .npz: o vq_exporta junta numa malha e o vq_pinta desenha a textura."""
    z = {'partes': np.array(json.dumps([{'nome': p.nome, 'tinta': p.tinta, 'mat': p.mat, 'campos': sorted(p.campo), 'formas': sorted(p.D)} for p in partes]))}
    for i, p in enumerate(partes):
        z['%d|X' % i], z['%d|F' % i], z['%d|UV' % i], z['%d|W' % i], z['%d|cor' % i] = p.X, p.F.astype(np.int32), p.UV, p.W.astype(np.float32), p.cor.astype(np.float32)
        z['%d|N' % i] = p.N0 if p.N0 is not None else p.normais()
        for k, v in p.campo.items(): z['%d|c|%s' % (i, k)] = np.asarray(v, np.float32)
        for k, v in p.D.items(): z['%d|D|%s' % (i, k)] = v.astype(np.float32); z['%d|Dn|%s' % (i, k)] = p.Dn[k].astype(np.float32)
    z.update(mais)
    os.makedirs(os.path.dirname(arquivo), exist_ok=True)
    np.savez_compressed(arquivo, **z)
    print('[couro] %s: %d partes, %d pontos, %d faces' % (os.path.basename(arquivo), len(partes), sum(map(len, partes)), sum(len(p.F) for p in partes)))


def desdobra(partes, folga=0.004):
    """Encaixa ilhas de UV já em metros num quadrado, da mais alta à mais baixa, em prateleiras. Devolve a escala (u por metro).

    partes: lista de ilhas [(lista de (parte, faces ou None)), ...] em que cada UV está em metros."""
    ilhas = []
    for grupo in partes:
        pts = np.concatenate([p.UV[f].reshape(-1, 2) if f is not None else p.UV.reshape(-1, 2) for p, f in grupo])
        lo, hi = pts.min(0), pts.max(0); ilhas.append([grupo, lo, hi - lo])
    ilhas.sort(key=lambda i: -i[2][1])

    def tenta(lado):
        x = y = folga; alto = 0; lugar = []
        for _, _, (w, h) in ilhas:
            if x + w + folga > lado:
                x = folga; y += alto + folga; alto = 0
            if x + w + folga > lado or y + h + folga > lado:
                return None
            lugar.append((x, y)); x += w + folga; alto = max(alto, h)
        return lugar
    a, b = 0.05, 8.0
    for _ in range(40):
        m = 0.5 * (a + b)
        if tenta(m) is None: a = m
        else: b = m
    for (grupo, lo, _), (x, y) in zip(ilhas, tenta(b)):
        for p, f in grupo:
            sel = slice(None) if f is None else f
            p.UV[sel] = (p.UV[sel] - lo + [x, y]) / b
    return 1.0 / b




def perto_da_linha(X, P, fechada):
    """Distância de cada ponto à linha e o comprimento dela até o ponto mais próximo."""
    s = comprimento(P, fechada)
    A = P; B = np.roll(P, -1, 0) if fechada else np.concatenate([P[1:], P[-1:]])
    if not fechada: A, B = A[:-1], B[:-1]
    d2 = np.full(len(X), np.inf); arco = np.zeros(len(X)); E = B - A; L2 = np.maximum((E * E).sum(1), 1e-16)
    for ini in range(0, len(X), 4000):
        x = X[ini:ini + 4000]; r = x[:, None] - A[None]
        t = np.clip((r * E[None]).sum(2) / L2, 0, 1); q = r - t[:, :, None] * E[None]; dd = (q * q).sum(2); k = dd.argmin(1); i = np.arange(len(x))
        d2[ini:ini + 4000] = dd[i, k]; arco[ini:ini + 4000] = s[k] + t[i, k] * np.sqrt(L2[k])
    return np.sqrt(d2), arco


def periodica(graus, valores, onde):
    """Interpola em volta de um círculo, lisa: valores dados em alguns ângulos (graus)."""
    g = np.asarray(graus, float); v = np.asarray(valores, float); o = np.argsort(g); g, v = g[o], v[o]
    fino = np.arange(0, 360.0); y = np.interp(fino, np.r_[g - 360, g, g + 360], np.r_[v, v, v]); y = alisa_linha(y[:, None], 16, True)[:, 0]
    return np.interp(np.asarray(onde) % 360.0, np.r_[fino, 360.0], np.r_[y, y[0]])


def monta(nome, partes, imagens=()):
    """As partes num objeto só do Blender, para fotografar. imagens: caminho da textura de cada material."""
    from kaya_util import faz
    V = np.concatenate([p.X for p in partes]); ini = np.cumsum([0] + [len(p) for p in partes])
    F = np.concatenate([p.F + i for p, i in zip(partes, ini)]); UV = np.concatenate([p.UV for p in partes])
    o = faz(nome, V, F, UV)
    o.data.materials.clear()
    for k, img in enumerate(imagens):
        m = bpy.data.materials.new('%s_%d' % (nome, k)); m.use_nodes = True
        if img and os.path.exists(img):
            t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(img, check_existing=True); m.node_tree.nodes.active = t
        o.data.materials.append(m)
    o.data.polygons.foreach_set('material_index', np.concatenate([np.full(len(p.F), p.mat) for p in partes]).astype(np.int32))
    o.data.polygons.foreach_set('use_smooth', np.ones(len(o.data.polygons), bool)); o.data.update()
    return o


def poe_na_pose(o, partes, B, acesas):
    """Leva o objeto do monta() à pose: pesos e formas, como o jogo faz. acesas: {forma: quanto}."""
    Q = []
    for p in partes:
        D = sum((p.D[f] * w for f, w in acesas.items() if f in p.D and w > 0), np.zeros_like(p.X)); Q.append(leva(p.X + D, p.W, B))
    Q = np.concatenate(Q); o.data.vertices.foreach_set('co', Q.astype(np.float32).ravel()); o.data.update()
    return Q


def formas_acesas(base, peca):
    """Quanto de cada forma entra na pose de agora, como em KayaRig.Correct."""
    if not hasattr(base, 'tabelas'): base.tabelas = {}
    if peca not in base.tabelas:
        guarda = {b.name: b.matrix_basis.copy() for b in base.arm.pose.bones}
        base.tabelas[peca] = {l: KC.tabela(base.arm, peca, l) for l, _ in KR.LADOS}
        for b in base.arm.pose.bones: b.matrix_basis = guarda[b.name]
        bpy.context.view_layer.update()
    r = {}; W = {}
    for l, t in base.tabelas[peca].items():
        W[l] = KC.pesos(t, KC.direcao(base.arm, peca, l)); r.update(zip(t['formas'], W[l]))
    if peca in KC.MEIO:
        r.update(zip([KC.chave_meio(n) for p, n in KC.FORMAS if p == peca], np.minimum(W['Left'], W['Right'])))
    return r


def smin(a, b, k):
    """O menor dos dois, com a passagem arredondada (k em metros): os cantos do molde saem redondos."""
    m = np.minimum(a, b); return m - k * np.log(np.exp(-np.clip((a - m) / k, 0, 60)) + np.exp(-np.clip((b - m) / k, 0, 60)))


def uv_caixa(p, miuda=60):
    """UV em metros por projeção na direção para onde cada região olha. Devolve as ilhas (listas de faces)."""
    X, F = p.X, p.F; n = unit(np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]])); N = p.normais()[F].mean(1)
    dirs = np.array([(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)], float); nota = (0.4 * n + N) @ dirs.T
    E = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); dona = np.tile(np.arange(len(F)), 3); o = np.lexsort((E[:, 1], E[:, 0])); E, dona = E[o], dona[o]
    ig = (E[1:] == E[:-1]).all(1); viz = np.stack([dona[:-1][ig], dona[1:][ig]], 1)
    for _ in range(12):                          # as fronteiras entre regiões ficam lisas
        s = nota.copy(); np.add.at(s, viz[:, 0], nota[viz[:, 1]]); np.add.at(s, viz[:, 1], nota[viz[:, 0]]); nota = s / np.linalg.norm(s, axis=1, keepdims=True)
    c = nota.argmax(1)

    def ilhas(c):
        r = np.arange(len(F)); l = viz[c[viz[:, 0]] == c[viz[:, 1]]]
        while True:
            q = r.copy(); np.minimum.at(q, l[:, 0], r[l[:, 1]]); np.minimum.at(q, l[:, 1], r[l[:, 0]]); q = q[q]
            if (q == r).all(): return r
            r = q
    for _ in range(4):                           # ilhas miúdas passam para a região vizinha
        r = ilhas(c); t = np.bincount(r, minlength=len(F))[r]; peq = t < miuda
        if not peq.any(): break
        for a, b in ((0, 1), (1, 0)):
            m = peq[viz[:, a]] & ~peq[viz[:, b]]; c[viz[m, a]] = c[viz[m, b]]
    eixos = {0: ((0, 1, 0), 1), 1: ((0, -1, 0), 1), 2: ((-1, 0, 0), 1), 3: ((1, 0, 0), 1), 4: ((1, 0, 0), 0), 5: ((1, 0, 0), 0)}
    for k, (u, emz) in eixos.items():
        m = c == k; q = X[F[m]]; v = (0, 0, 1) if emz else ((0, 1, 0) if k == 4 else (0, -1, 0)); p.UV[m] = np.stack([q @ np.array(u, float), q @ np.array(v, float)], 2)
    r = ilhas(c); return [np.nonzero(r == k)[0] for k in np.unique(r)]


def isolinha(X, F, f, extras):
    """As linhas f = 0 na malha: [(pontos, [extras nelas], fechada)], das maiores para as menores."""
    n = len(X); Xk, Fk, ex, pares = recorta_por(X, F, f, extras); prox = {}
    for a, b in pares: prox.setdefault(int(a), []).append(int(b)); prox.setdefault(int(b), []).append(int(a))
    visto = set(); r = []
    for ini in sorted(prox, key=lambda v: len(prox[v])):
        if ini in visto: continue
        l = [ini]; visto.add(ini)
        while True:
            q = [v for v in prox[l[-1]] if v not in visto]
            if not q: break
            l.append(q[0]); visto.add(q[0])
        if len(l) > 5: r.append((Xk[l], [ex[k][l] for k in extras], l[0] in prox[l[-1]] and len(l) > 8))
    return sorted(r, key=lambda t: -len(t[0]))


def primeira_saida(bvh, centros, dirs, longe):
    """A distância da primeira superfície que cada raio atravessa de dentro para fora."""
    r = np.full(len(centros), np.nan)
    for i, (c, d) in enumerate(zip(centros, dirs)):
        o = Vector(c); v = Vector(d); anda = 0.0
        while anda < longe:
            h = bvh.ray_cast(o, v, longe - anda)
            if h[0] is None: break
            anda = (h[0] - Vector(c)).dot(v)
            if h[1].dot(v) > 0: r[i] = anda; break
            o = h[0] + v * 2e-4; anda += 2e-4
    return r


def empurra(Q, bvh, folga, longe=0.05, onde=None):
    """Quem está a menos de 'folga' por fora da superfície sai até ela."""
    Q = Q.copy()
    for v in (range(len(Q)) if onde is None else np.nonzero(onde)[0]):
        h = bvh.find_nearest(Vector(Q[v]), longe)
        if h[0] is None: continue
        n_ = np.array(h[1]); s = (Q[v] - np.array(h[0])) @ n_; g = folga if np.isscalar(folga) else folga[v]
        if s < g: Q[v] += n_ * (g - s)
    return Q
