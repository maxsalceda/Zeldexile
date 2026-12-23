"""O pano do Kaya: o solucionador que assenta uma peça por cima do corpo numa pose, e o caminho até as poses mais extremas.

Usado pela roupa básica (k52d_corretivos.py) e pelas armaduras de couro (vq_gibao.py).
"""
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

from kaya_util import arestas_np, le, normais_np


# O caminho até as poses mais extremas: o membro sobe aos poucos e o pano vem junto, por fora do corpo. De uma vez só, o da
# axila ficaria dobrado para dentro do tronco e não sairia mais.
def rumo(de, para, *t): return [(de, para, q) for q in t]


ANTES = {'BracoCruza': ['BracoFrente'], 'BracoFrenteAlto': ['BracoFrente'] + rumo('BracoFrente', 'BracoFrenteAlto', 0.33, 0.67),
         'BracoLadoAlto': ['BracoLado'] + rumo('BracoLado', 'BracoLadoAlto', 0.33, 0.67), 'BracoAlto': ['BracoLado'] + rumo('BracoLado', 'BracoAlto', 0.2, 0.4, 0.6, 0.8),
         'CoxaPeito': ['CoxaFrente']}


class Pano:
    def __init__(self, o, liso=False):
        self.X, self.F, _ = le(o); X, F = self.X, self.F; self.n = n = len(X)
        A = arestas_np(F, n); N = normais_np(X, F)
        b = BVHTree.FromPolygons([Vector(p) for p in X], [tuple(int(i) for i in f) for f in F])
        # as duas faces do pano (e as costuras coladas) andam juntas
        liga = []
        for v in range(n):
            h = b.ray_cast(Vector(X[v] - N[v] * 2e-4), Vector(-N[v]), 0.007)
            if h[0] is not None:
                f = F[h[2]]; liga.append((v, int(f[np.argmin(np.linalg.norm(X[f] - np.array(h[0]), axis=1))])))
        L = np.array([p for p in liga if p[0] != p[1]], np.int64).reshape(-1, 2)
        self.A = np.concatenate([A, L]); self.duro = np.concatenate([np.zeros(len(A), bool), np.ones(len(L), bool)])
        self.l0 = np.linalg.norm(X[self.A[:, 0]] - X[self.A[:, 1]], axis=1)
        # cada vizinho pesa pelo valor médio (os ângulos ao lado da aresta e o comprimento dela): numa malha de triângulos
        # desiguais a média simples puxa os pontos para o lado, dentro do pano, e o que está desenhado nele treme
        self.A2 = A; onde = {(int(a), int(b_)): e for e, (a, b_) in enumerate(A)}; onde.update({(b_, a): e + len(A) for (a, b_), e in list(onde.items())}); w = np.zeros(2 * len(A))
        for k in range(3):
            a, b_, c = F[:, k], F[:, (k + 1) % 3], F[:, (k + 2) % 3]; p, q = X[b_] - X[a], X[c] - X[a]; lp, lq = np.linalg.norm(p, axis=1), np.linalg.norm(q, axis=1)
            t2 = np.linalg.norm(np.cross(p, q), axis=1) / np.maximum(lp * lq + (p * q).sum(1), 1e-12)      # tangente da metade do ângulo em a
            np.add.at(w, [onde[(int(u), int(v))] for u, v in zip(a, b_)], t2 / np.maximum(lp, 1e-9)); np.add.at(w, [onde[(int(u), int(v))] for u, v in zip(a, c)], t2 / np.maximum(lq, 1e-9))
        soma_ = np.bincount(A[:, 0], w[:len(A)], n) + np.bincount(A[:, 1], w[len(A):], n); graus = np.maximum(np.bincount(A.ravel(), minlength=n), 1)
        w *= (graus / np.maximum(soma_, 1e-12))[np.concatenate([A[:, 0], A[:, 1]])]
        # Na calça ('liso') a virilha e os bolsos dobram muito, e o valor médio não deixa facetas. A camisa fica com a cotangente,
        # igual dos dois lados da aresta: com o valor médio a axila vincava no peito, um risco preto solto com os braços cruzados.
        if not liso:
            c = np.zeros(len(A))
            for k in range(3):
                a, b_, d = F[:, k], F[:, (k + 1) % 3], F[:, (k + 2) % 3]; p, q = X[b_] - X[a], X[d] - X[a]
                np.add.at(c, [onde[(int(u), int(v))] % len(A) for u, v in zip(b_, d)], 0.5 * (p * q).sum(1) / np.maximum(np.linalg.norm(np.cross(p, q), axis=1), 1e-12))
            c = np.clip(c, 0.03, 4.0); w = np.concatenate([c, c])
        self.pi, self.pj = w[:len(A)], w[len(A):]; self.gr = np.maximum(np.bincount(A[:, 0], self.pi, n) + np.bincount(A[:, 1], self.pj, n), 1e-9)
        self.gr_tudo = np.maximum(np.bincount(self.A.ravel(), minlength=n), 1).astype(float)
        # peso das arestas compridas: o passo de cada ponto não pode ser ditado por elas
        self.curva = ((self.media(X) - X) * N).sum(1)
        # na barra e na boca da manga a face de dentro e a de fora terminam no mesmo ponto sem estar soldadas: cada par é um só
        kd = KDTree(n); [kd.insert(Vector(p), v) for v, p in enumerate(X)]; kd.balance(); dono = np.arange(n)
        for v in range(n): dono[v] = min(h[1] for h in kd.find_range(Vector(X[v]), 1.5e-5))
        self.dono = dono; self.quantos = np.maximum(np.bincount(dono, minlength=n), 1).astype(float)

    def junta(self, Q):
        """Põe os pontos colados no mesmo lugar (a média deles)."""
        return np.stack([np.bincount(self.dono, Q[:, c], self.n) / self.quantos for c in range(3)], 1)[self.dono]

    def giros(self, Q):
        """Quanto a vizinhança de cada ponto girou do repouso até aqui (a melhor rotação, por mínimos quadrados)."""
        i, j = self.A2[:, 0], self.A2[:, 1]; e0 = self.X[j] - self.X[i]; e = Q[j] - Q[i]
        C = np.zeros((self.n, 3, 3))
        for a_ in range(3):
            for b_ in range(3): v = e[:, a_] * e0[:, b_]; C[:, a_, b_] = np.bincount(i, v * self.pi, self.n) + np.bincount(j, v * self.pj, self.n)
        U, _, Vt = np.linalg.svd(C); U[:, :, 2] *= np.sign(np.linalg.det(U @ Vt))[:, None]
        return U @ Vt

    def forma(self, Q, R):
        """Onde cada ponto estaria se os vizinhos guardassem a forma do repouso, cada um com o seu giro: assim o pano dobra
        sem arrastar para o lado o que está desenhado nele (as bocas dos bolsos saíam em serra)."""
        i, j = self.A2[:, 0], self.A2[:, 1]; r = np.einsum('eij,ej->ei', 0.5 * (R[i] + R[j]), self.X[i] - self.X[j]); a_, b_ = (Q[j] + r) * self.pi[:, None], (Q[i] - r) * self.pj[:, None]
        return np.stack([np.bincount(i, a_[:, c], self.n) + np.bincount(j, b_[:, c], self.n) for c in range(3)], 1) / self.gr[:, None]

    def media(self, a_):
        m = np.stack([np.bincount(self.A2[:, 0], a_[self.A2[:, 1], c] * self.pi, self.n) + np.bincount(self.A2[:, 1], a_[self.A2[:, 0], c] * self.pj, self.n) for c in range(3)], 1)
        return m / self.gr[:, None]

    def abre_lascas(self, Q, minimo):
        """Quanto mover cada ponto para nenhuma face ficar com menos de 'minimo' da altura que tem no repouso: um triângulo
        esmagado vira um risco escuro no pano, e as arestas sozinhas não o impedem (as três podem estar no comprimento certo)."""
        F = self.F; n = np.arange(len(F))
        if not hasattr(self, 'alt0'):
            L = np.stack([np.linalg.norm(self.X[F[:, (k + 2) % 3]] - self.X[F[:, (k + 1) % 3]], axis=1) for k in range(3)], 1)
            self.alt0 = np.linalg.norm(np.cross(self.X[F[:, 1]] - self.X[F[:, 0]], self.X[F[:, 2]] - self.X[F[:, 0]]), axis=1)[:, None] / np.maximum(L, 1e-9)
        L = np.stack([np.linalg.norm(Q[F[:, (k + 2) % 3]] - Q[F[:, (k + 1) % 3]], axis=1) for k in range(3)], 1); k = L.argmax(1)      # a menor altura cai sobre o maior lado
        c, a_, b_ = F[n, k], F[n, (k + 1) % 3], F[n, (k + 2) % 3]; e = Q[b_] - Q[a_]; e /= np.maximum(np.linalg.norm(e, axis=1, keepdims=True), 1e-9)
        h = Q[c] - Q[a_]; h -= e * (h * e).sum(1)[:, None]; d = np.linalg.norm(h, axis=1); falta = np.maximum(minimo * self.alt0[n, k] - d, 0) * (d > 1e-7)
        h *= (falta / np.maximum(d, 1e-9))[:, None]; S = np.zeros_like(Q)
        for v, q in ((c, 0.5), (a_, -0.25), (b_, -0.25)):
            for x in range(3): S[:, x] += np.bincount(v, h[:, x] * q, self.n)
        m = (falta > 0).astype(float); g = np.maximum(sum(np.bincount(v, m, self.n) for v in (c, a_, b_)), 1)
        return S / g[:, None]

    def assenta(self, P, k, solto, colide, Q=None, voltas=1700, estica=1.06, encolhe=0.80, dobra=0.22, lasca=None):
        """P: pano na pose, só pela pele. k: o quanto cada ponto segue a pele (1: inteiro). solto: onde trabalhar.
        encolhe: até quanto uma aresta pode encurtar (um número, ou um por ponto). lasca: onde
        (0 a 1 por ponto) nenhuma face pode ficar com menos de 45% da altura de repouso."""
        Q = P.copy() if Q is None else Q.copy(); V = np.zeros_like(Q); Rq = None; i, j = self.A[:, 0], self.A[:, 1]; ativo = solto > 0.01
        encolhe = np.broadcast_to(encolhe, self.n); lo = np.where(self.duro, 0.95, np.minimum(encolhe[i], encolhe[j])) * self.l0; hi = np.where(self.duro, 1.05, estica) * self.l0
        for t in range(voltas):
            D = Q[j] - Q[i]; d = np.maximum(np.linalg.norm(D, axis=1), 1e-9); alvo = np.clip(d, lo, hi); c = D * ((d - alvo) / d * 0.5)[:, None]
            ruim = (np.abs(d - alvo) > 1e-7).astype(float); g = np.maximum(np.bincount(i, ruim, self.n) + np.bincount(j, ruim, self.n), 1)
            S = np.stack([np.bincount(i, c[:, e], self.n) - np.bincount(j, c[:, e], self.n) for e in range(3)], 1) / g[:, None] * (0.8 if t < voltas * 0.35 else 1.5)      # com o impulso, passo + dobra acima de ~1,8 diverge
            if t % 2 == 0:
                Nq = normais_np(Q, self.F) if t % 10 == 0 else Nq
                # primeiro as dobras se abrem (superfície lisa), depois volta a curvatura que o pano tem
                abre_ = t < voltas * 0.35
                if abre_: S += 0.6 * (self.media(Q) - Nq * (self.curva * 0.4)[:, None] - Q)
                else:
                    if t % 10 == 0 or Rq is None: Rq = self.giros(Q)
                    S += dobra * (self.forma(Q, Rq) - Q)
            if lasca is not None and t % 2: S += 2 * lasca[:, None] * self.abre_lascas(Q, 0.45)
            S = S * solto[:, None]
            freio = 0.86 if t < voltas * 0.7 else 0.5
            V = V * freio + S; Q = Q + V
            Q = self.junta(Q + (P - Q) * (k * solto + (1 - solto))[:, None])
            if t % 8 == 7:
                assert np.abs(Q).max() < 5, 'o pano divergiu'
                Q = colide(Q, ativo)
        return self.junta(colide(Q, ativo))


def casca(Yc, Fc, perto):
    """As faces do corpo que se veem de fora, na região do pano. Com o membro dobrado, a pele dele entra no tronco: o pano
    que se apoiasse nela ficaria preso lá dentro. Uma face é de fora se o ar logo à frente dela não está dentro do corpo."""
    b = BVHTree.FromPolygons([Vector(p) for p in Yc], [tuple(int(i) for i in f) for f in Fc])
    C = Yc[Fc].mean(1); N = np.cross(Yc[Fc[:, 1]] - Yc[Fc[:, 0]], Yc[Fc[:, 2]] - Yc[Fc[:, 0]]); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)
    lo, hi = perto.min(0) - 0.08, perto.max(0) + 0.08; fica = []
    for f in np.nonzero(((C > lo) & (C < hi)).all(1))[0]:
        dentro = 0
        for d in (Vector((0.13, 0.21, -1)).normalized(), Vector((0.17, 1, 0.23)).normalized(), Vector((-0.11, -1, 0.19)).normalized()):
            o = Vector(C[f] + N[f] * 8e-4); voltas = 0
            for _ in range(24):
                h = b.ray_cast(o, d)
                if h[0] is None: break
                voltas += 1 if h[1].dot(d) > 0 else -1; o = h[0] + d * 1e-5
            dentro += voltas > 0
        if dentro < 2: fica.append(f)
    return Fc[fica]


def colisor(Yc, Fc, pano, P0, folga0, solto):
    b = BVHTree.FromPolygons([Vector(p) for p in Yc], [tuple(int(i) for i in f) for f in casca(Yc, Fc, P0[solto > 0.01])])

    def colide(Q, ativo):
        for v in np.nonzero(ativo)[0]:
            h = b.find_nearest(Vector(Q[v]), 0.10)
            if h[0] is None: continue
            nv = np.array(h[1]); s_ = (Q[v] - np.array(h[0])) @ nv
            if s_ < folga0[v]: Q[v] = Q[v] + nv * (folga0[v] - s_)
        return Q
    colide.bvh = b
    return colide


def folgas(X, XC, FC):
    """Quanto cada ponto do pano fica por fora da pele no repouso (de 1,5 a 4 mm: a face de dentro entre a pele e a de fora)."""
    b = BVHTree.FromPolygons([Vector(p) for p in XC], [tuple(int(i) for i in f) for f in FC]); r = np.zeros(len(X))
    for v in range(len(X)):
        h = b.find_nearest(Vector(X[v]), 0.05); r[v] = 0.004 if h[0] is None else (X[v] - np.array(h[0])) @ np.array(h[1])
    return np.clip(r, 0.0015, 0.004)
