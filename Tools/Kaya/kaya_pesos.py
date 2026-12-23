"""Ferramentas de pesos do Kaya que valem para a pele e para qualquer peça de roupa.

O que se aprendeu com a pele (e que uma peça nova precisa repetir):
- A malha tem arestas de 0,5 mm ao lado de arestas de 7 mm. A média simples dos vizinhos puxa cada vértice para o
  vizinho distante e cria degraus justamente nas arestas curtas; aqui cada vizinho pesa pelo inverso da distância.
- No ombro e no quadril a passagem do tronco para o membro é desenhada com largura medida em metros sobre a própria
  malha, a partir de um corte plano que passa pelo fundo da dobra (axila, virilha). Pesos copiados do ponto mais
  próximo trocam de lado de um vértice para o outro dentro da dobra e rasgam a malha quando o membro abre.
"""
import numpy as np
from kaya_util import arestas_np, dist_geo, solda


def suave(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


class Malha:
    """Uma malha de triângulos com os vértices que estão no mesmo lugar tratados como um só."""

    def __init__(self, X, F):
        # os vértices unidos ficam na ordem em que aparecem: numa malha sem vértices repetidos os índices não mudam
        inv = solda(X)
        _, primeiro = np.unique(inv, return_index=True)
        ordem = np.argsort(primeiro)
        novo_id = np.empty(len(ordem), np.int64); novo_id[ordem] = np.arange(len(ordem))
        self.inv = novo_id[inv]
        m = int(self.inv.max()) + 1
        cont = np.bincount(self.inv, minlength=m).astype(np.float64)
        Xu = np.zeros((m, 3)); np.add.at(Xu, self.inv, X); Xu /= cont[:, None]
        self.cont = cont
        self.X = Xu; self.n = m
        self.F = self.inv[F]
        self.F = self.F[(self.F[:, 0] != self.F[:, 1]) & (self.F[:, 1] != self.F[:, 2]) & (self.F[:, 0] != self.F[:, 2])]
        self.A = arestas_np(self.F, m)
        self.ea, self.eb = self.A[:, 0], self.A[:, 1]
        self.comp = np.linalg.norm(Xu[self.ea] - Xu[self.eb], axis=1)
        self.peso = 1.0 / np.maximum(self.comp, 5e-4)
        self.den = np.maximum(np.bincount(self.ea, weights=self.peso, minlength=m) + np.bincount(self.eb, weights=self.peso, minlength=m), 1e-12)

    def junta(self, V):
        """Leva um campo por vértice da malha original para os vértices unidos (média)."""
        V = np.asarray(V, np.float64)
        if V.ndim == 1:
            return np.bincount(self.inv, weights=V, minlength=self.n) / self.cont
        U = np.zeros((self.n, V.shape[1])); np.add.at(U, self.inv, V)
        return U / self.cont[:, None]

    def espalha(self, U):
        return U[self.inv]

    def alisa(self, V, voltas, mascara=1.0, fator=0.5):
        V = np.array(V, np.float64); um = V.ndim == 1
        if um:
            V = V[:, None]
        for _ in range(int(voltas)):
            novo = np.empty_like(V)
            for k in range(V.shape[1]):
                soma = np.bincount(self.ea, weights=self.peso * V[self.eb, k], minlength=self.n) + np.bincount(self.eb, weights=self.peso * V[self.ea, k], minlength=self.n)
                novo[:, k] = V[:, k] + fator * mascara * (soma / self.den - V[:, k])
            V = novo
        return V[:, 0] if um else V

    def alcanca(self, dentro, semente):
        """Vértices ligados à semente por arestas sem sair de 'dentro'."""
        r = np.zeros(self.n, bool); r[semente] = True
        while True:
            novo = r.copy()
            novo[self.ea[r[self.eb]]] = True; novo[self.eb[r[self.ea]]] = True
            novo &= dentro
            if novo.sum() == r.sum():
                return r
            r = novo

    def fenda(self, sg, z_de, z_ate, x_min, x_max=9.0, minimo=20):
        """Ponto mais alto do vão entre o tronco e um membro: desce fatia a fatia até a seção se partir em dois contornos."""
        T = self.X[self.F] * np.array([sg, 1, 1])
        for z in np.arange(z_de, z_ate, -0.002):
            fs = np.nonzero((T[:, :, 2].min(1) < z) & (T[:, :, 2].max(1) > z) & (T[:, :, 0].min(1) > x_min) & (T[:, :, 0].max(1) < x_max))[0]
            rot = {}

            def acha(v):
                while rot.setdefault(v, v) != v:
                    rot[v] = rot[rot[v]]; v = rot[v]
                return v
            for f in fs:
                i, j, k = (int(v) for v in self.F[f])
                rot[acha(i)] = acha(j); rot[acha(j)] = acha(k)
            grupos = {}
            for f in fs:
                grupos.setdefault(acha(int(self.F[f][0])), []).append(f)
            gr = sorted((g for g in grupos.values() if len(g) > minimo), key=lambda g: T[g][:, :, 0].mean())
            if len(gr) >= 2:
                return np.array([sg * 0.5 * (T[gr[0]][:, :, 0].max() + T[gr[1]][:, :, 0].min()), 0.0, z + 0.002])
        return None

    def campo(self, normal, ponto, semente, wt, wm, largo=None, so=None):
        """Quanto cada vértice pertence ao membro (0 tronco, 1 membro): 'wt' metros de passagem do lado do tronco e 'wm'
        do lado do membro, medidos sobre a malha a partir do corte. Devolve também quem está do lado do membro.
        'so' limita o lado do membro (por exemplo, à metade esquerda: uma calça folgada liga as duas pernas por baixo)."""
        lado_p = (self.X - ponto) @ normal
        if so is not None:
            lado_p = np.minimum(lado_p, so)
        M = self.alcanca(lado_p > 0, semente)
        cruza = M[self.ea] != M[self.eb]
        i = np.where(M[self.ea[cruza]], self.ea[cruza], self.eb[cruza]); j = np.where(M[self.ea[cruza]], self.eb[cruza], self.ea[cruza])
        si, sj = lado_p[i], np.minimum(lado_p[j], 0.0)
        t = np.clip(si / np.maximum(si - sj, 1e-9), 0, 1)
        sem = np.concatenate([i, j]); ini = np.concatenate([t * self.comp[cruza], (1 - t) * self.comp[cruza]])
        k = 1.0 if largo is None else largo
        lim = max(float(np.max(wt * k)), float(np.max(wm * k))) * 1.2      # wt, wm e largo podem variar por vértice
        d = dist_geo(self.X, self.A, sem, lim, ini)
        d = np.where(np.isfinite(d), d, lim) * np.where(M, 1.0, -1.0)
        return suave(-wt * k, wm * k, d), M

    def variacao(self, campo):
        """Maior variação do campo por metro de aresta (para conferir que não há degrau)."""
        return float((np.abs(campo[self.ea] - campo[self.eb]) / np.maximum(self.comp, 3e-4)).max())


def plano_por(a, b, para):
    """Normal do plano que contém a direção frente-trás (Y) e passa por a e b, apontando para o lado de 'para'."""
    v = np.array([b[0] - a[0], 0.0, b[2] - a[2]])
    nrm = np.array([v[2], 0.0, -v[0]]); nrm /= np.linalg.norm(nrm)
    return nrm if (np.asarray(para) - a) @ nrm > 0 else -nrm


def reparte(W, familias, resto):
    """Põe em W (vértices x ossos) a parte de cada membro. 'familias' é uma lista de (colunas do membro, campo de 0 a
    1, coluna da raiz do membro, coluna da meia-junta ou None). Cada família fica com o seu campo e o tronco com o que
    sobra; dentro de cada família (e do tronco) a divisão que já havia é mantida. Onde uma família não tinha peso
    nenhum, o peso vai para a raiz dela (ou para 'resto', no tronco: uma coluna, ou uma por vértice). A meia-junta conta metade para cada lado.
    Todos os membros entram de uma vez, para a esquerda e a direita saírem iguais onde os campos se encontram."""
    n, m = W.shape
    tot = sum(f[1] for f in familias)
    esc = 1.0 / np.maximum(tot, 1.0)
    usados = set()
    for ks, _, _, meia in familias:
        usados |= set(ks)
        if meia is not None:
            usados.add(meia)
    fora = [i for i in range(m) if i not in usados]
    R = W.copy()
    alvo_o = np.ones(n)
    for ks, a2, raiz, meia in familias:
        ks = list(ks)
        h = W[:, meia] if meia is not None else np.zeros(n)
        a = W[:, ks].sum(1)
        fa = W[:, ks] / np.maximum(a, 1e-9)[:, None]
        ca = np.clip(a / 0.02, 0, 1)[:, None]
        pa = np.zeros_like(fa); pa[:, ks.index(raiz)] = 1
        R[:, ks] = (fa * ca + pa * (1 - ca)) * np.clip(a2 * esc - h / 2, 0, 1)[:, None]
        alvo_o -= a2 * esc + h / 2
    o = W[:, fora].sum(1)
    fo = W[:, fora] / np.maximum(o, 1e-9)[:, None]
    co = np.clip(o / 0.02, 0, 1)[:, None]
    pos = {c: i for i, c in enumerate(fora)}
    po = np.zeros_like(fo); po[np.arange(n), [pos[int(c)] for c in np.broadcast_to(resto, (n,))]] = 1
    R[:, fora] = (fo * co + po * (1 - co)) * np.clip(alvo_o, 0, 1)[:, None]
    return R / np.maximum(R.sum(1, keepdims=True), 1e-12)
