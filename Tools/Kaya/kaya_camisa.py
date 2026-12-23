"""As dobras da camisa refeitas para o caminho inteiro do braço, e não só para as seis poses em que o k52d as assentou.

Entre uma forma e outra o pano somava dobras feitas em lugares diferentes: a axila amassava num monte de riscos, um degrau saía
nas costas e a sombra tinha dentes. Aqui o pano é resolvido de uma vez em cada pose de poses_camisa.npz (as do jogo: golpes,
corridas, poses extremas; e, espelhadas, as do outro braço): a superfície que menos muda a curvatura que tem em repouso, presa
fora da região do ombro. As formas são então as que melhor acertam todas essas poses juntas, medindo o erro pelo quanto ele
estica ou comprime o pano (só pela distância, sobrava pano do avesso; pela curvatura, a manga encolhia).

poses_camisa.npz sai do jogo: o teste KayaPoseExport (PlayMode, só roda pelo nome) grava as poses e junta_poses.py as reúne.

  python Tools/Kaya/kaya_camisa.py      (entre as duas partes do k52e: lê k52_camisa_entra.npz e grava k52_camisa_sai.npz)

A conta pesada roda aqui, no Python do sistema: o que vem no Blender multiplica matrizes umas cem vezes mais devagar.
"""
import heapq
import os
import sys
from concurrent.futures import ProcessPoolExecutor, ThreadPoolExecutor

os.environ.setdefault('OPENBLAS_NUM_THREADS', '12')
import numpy as np  # noqa: E402

AQUI = os.path.dirname(os.path.abspath(__file__))
SAIDA = os.path.join(AQUI, '..', '..', 'Builds', 'kaya')
ESPELHO = np.diag([-1.0, 1, 1, 1])


def suave(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def arestas(F):
    return np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)


def normais(X, F):
    n = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]])
    return unit(np.stack([sum(np.bincount(F[:, k], n[:, c], len(X)) for k in range(3)) for c in range(3)], 1))


def rotacao(M):
    U, _, Vt = np.linalg.svd(M)
    U = U.copy()
    U[:, :, 2] *= np.sign(np.linalg.det(U @ Vt))[:, None]
    return U @ Vt


def pele(W, G):
    """A matriz 3x4 de cada ponto na pose."""
    return np.einsum('nb,bij->nij', W, G[:, :3, :], optimize=True)


def le_poses(ossos, formas):
    """[(nome, matrizes por osso, {forma: quanto})], cada pose do jogo e a espelhada dela (nome com *): o que um braço faz vale para o outro."""
    z = np.load(os.path.join(AQUI, 'poses_camisa.npz')); tem = {str(o): i for i, o in enumerate(z['ossos'])}; nomes_f = [str(f) for f in z['formas']]
    assert not [o for o in ossos if o not in tem] and set(formas) == set(nomes_f), 'poses_camisa.npz é de outro esqueleto ou de outras formas: rode o KayaPoseExport'
    troca = [ossos.index(q) if (q := o.replace('Left', '#').replace('Right', 'Left').replace('#', 'Right')) in ossos else i for i, o in enumerate(ossos)]; r = []
    for nome, G3, w in zip(z['nomes'], z['G'], z['pesos']):
        G = np.zeros((len(ossos), 4, 4)); G[:, :3] = G3[[tem[o] for o in ossos]]; G[:, 3, 3] = 1; fo = dict(zip(nomes_f, w.astype(float)))
        r.append((str(nome), G, fo)); r.append((str(nome) + '*', ESPELHO @ G[troca] @ ESPELHO, {k[:-1] + ('D' if k[-1] == 'E' else 'E'): v for k, v in fo.items()}))
    return r


class Malha:
    """A camisa com os pontos colados unidos: a bainha e o forro andam com o pano."""

    def __init__(self, X, F, W, J, um):
        self.X, self.F, self.W, self.J, self.um = X, F, W, J, um
        self.n = self.um.max() + 1; self.pri = np.zeros(self.n, int); self.pri[self.um[::-1]] = np.arange(len(X))[::-1]
        G = self.um[F]; self.G = G[(G[:, 0] != G[:, 1]) & (G[:, 1] != G[:, 2]) & (G[:, 0] != G[:, 2])]; self.XU, self.WU = X[self.pri], W[self.pri]
        self.A = arestas(self.G); self.grau = np.maximum(np.bincount(self.A.ravel(), minlength=self.n), 1)[:, None]

    def media(self, V):
        i, j = self.A[:, 0], self.A[:, 1]
        return np.stack([np.bincount(i, V[j, k], self.n) + np.bincount(j, V[i, k], self.n) for k in range(V.shape[1])], 1) / self.grau

    def longe(self, de, ate=0.10):
        """Distância de cada ponto até os pontos 'de', andando pelas arestas (o tronco e a manga se tocam na axila)."""
        A = self.A; viz = [[] for _ in range(self.n)]
        for (i, j), c in zip(A.tolist(), np.linalg.norm(self.XU[A[:, 0]] - self.XU[A[:, 1]], axis=1).tolist()): viz[i].append((j, c)); viz[j].append((i, c))
        d = np.full(self.n, np.inf); d[de] = 0; fila = [(0.0, int(i)) for i in de]; heapq.heapify(fila)
        while fila:
            c, i = heapq.heappop(fila)
            if c > d[i] or c > ate: continue
            for j, passo in viz[i]:
                if c + passo < d[j]: d[j] = c + passo; heapq.heappush(fila, (c + passo, j))
        return d

    def regiao(self, lado, raio=(0.25, 0.36), manga=(0.015, 0.05)):
        """Onde o pano se acomoda (0 a 1): em volta do ombro e da axila, menos a boca da manga, a gola, a barra e o meio do corpo."""
        s = 1 if lado == 'Left' else -1; XU = self.XU; r = np.arange(len(self.X)); A = arestas(self.F)
        while True:
            q = r.copy(); np.minimum.at(q, A[:, 0], r[A[:, 1]]); np.minimum.at(q, A[:, 1], r[A[:, 0]]); q = q[q]
            if (q == r).all(): break
            r = q
        bainha = np.unique(self.um[(r != np.bincount(r).argmax()) & (self.X[:, 0] * s > 0.15)]); assert len(bainha) > 100, 'não achei a bainha da manga'
        gola = np.linalg.norm((XU - self.J['Neck'] - [0, 0, 0.03]) * [1, 1, 0.6], axis=1); d = np.linalg.norm((XU - self.J[lado + 'Arm']) * [1, 1, 0.75], axis=1); chao = XU[:, 2].min()
        return (1 - suave(*raio, d)) * suave(0, 0.05, XU[:, 0] * s) * suave(chao + 0.02, chao + 0.09, XU[:, 2]) * suave(0.052, 0.085, gola) * suave(*manga, self.longe(bainha))


class Chapa:
    """O pano de um lado: em cada pose, a superfície mais lisa que ele pode ter."""

    def __init__(self, malha, lado, preso=30.0, solto_min=2e-3):
        self.on = malha.regiao(lado); F = malha.G[(self.on > 1e-3)[malha.G].any(1)]; ids = np.unique(F); m = np.zeros(malha.n, int); m[ids] = np.arange(len(ids)); F = m[F]; n = len(ids)
        self.ids, self.n, self.X, self.W, self.solto = ids, n, malha.XU[ids], malha.WU[ids], np.clip(self.on[ids], 0, 1); X = self.X; C = np.zeros((n, n)); area = np.zeros(n)
        for k in range(3):                       # laplaciano da cotangente, por área
            a, b, d = F[:, k], F[:, (k + 1) % 3], F[:, (k + 2) % 3]; p, q = X[b] - X[a], X[d] - X[a]; s = np.linalg.norm(np.cross(p, q), axis=1); ct = np.clip(0.5 * (p * q).sum(1) / np.maximum(s, 1e-12), 0.05, 5.0)
            np.add.at(C, (b, d), ct); np.add.at(C, (d, b), ct); np.add.at(area, a, s / 6)
        C[np.arange(n), np.arange(n)] -= C.sum(1); self.area = area = np.maximum(area, 1e-6); L = C / area[:, None]
        # a beirada do recorte não sabe a própria curvatura: não entra na conta
        inteiro = np.bincount(F.ravel(), minlength=n) == np.bincount(malha.G.ravel(), minlength=malha.n)[ids]; peso = area * inteiro
        LP = L * np.sqrt(peso)[:, None]; K = LP.T @ LP; s = (preso * (1 - self.solto) ** 2 / np.maximum(self.solto, 1e-3) + solto_min) * area / np.median(area) * np.median(np.diag(K)) * 1e-3
        self.puxa, self.inv, self.LtW, self.curva = s[:, None], np.linalg.inv(K + np.diag(s)), L.T * peso, L @ X; self.C = C
        self.A = arestas(F); self.grau = np.maximum(np.bincount(self.A.ravel(), minlength=n), 1)[:, None]

    def alisa(self, V, voltas):
        i, j = self.A[:, 0], self.A[:, 1]
        for _ in range(voltas): V = 0.5 * V + 0.5 * np.stack([np.bincount(i, V[j, k], self.n) + np.bincount(j, V[i, k], self.n) for k in range(V.shape[1])], 1) / self.grau
        return V

    def giros(self, Q, voltas):
        i, j = self.A[:, 0], self.A[:, 1]; e0, e = self.X[j] - self.X[i], Q[j] - Q[i]; C = np.zeros((self.n, 9))
        for a in range(3):
            for k in range(3): v = e[:, a] * e0[:, k]; C[:, 3 * a + k] = np.bincount(i, v, self.n) + np.bincount(j, v, self.n)
        C /= np.maximum(np.linalg.norm(C, axis=1, keepdims=True), 1e-12)
        return rotacao(self.alisa(C, voltas).reshape(-1, 3, 3))

    def resolve(self, P, M):
        """P: o pano só pela pele, M: o giro dela. A curvatura do repouso gira devagar de um osso para o outro, e o pano a acompanha."""
        R = rotacao(self.alisa(M.reshape(-1, 9), 60).reshape(-1, 3, 3))
        for volta in range(3):
            Q = self.inv @ (self.LtW @ np.einsum('nij,nj->ni', R, self.curva) + P * self.puxa)
            if volta < 2: R = self.giros(Q, 20)
        return Q


class Corpo:
    """A pele que cada ponto do pano cobre, para o pano não afundar nela. Cada ponto só vê a pele que tem perto em repouso: entre o
    braço e o tronco os dois lados do corpo se atravessam, e lá não há como o pano ficar por fora dos dois."""

    def __init__(self, X, N, W, pano, quantos=240):
        d = (pano * pano).sum(1)[:, None] + (X * X).sum(1)[None] - 2 * pano @ X.T
        self.X, self.N, self.W, self.perto = X, N, W, np.argpartition(d, quantos, axis=1)[:, :quantos]

    def posto(self, G):
        A = pele(self.W, G); return np.einsum('nij,nj->ni', A[:, :, :3], self.X) + A[:, :, 3], unit(np.einsum('nij,nj->ni', A[:, :, :3], self.N))

    def fora(self, Q, posto):
        """(quanto cada ponto está por fora da pele, m; negativo por dentro, a normal da pele ali)."""
        P, N = posto; e = Q[:, None] - P[self.perto]; k = (e * e).sum(2).argmin(1); i = np.arange(len(Q)); n = N[self.perto[i, k]]
        return (e[i, k] * n).sum(1), n


def peso_da_pose(nome):
    """Os golpes valem o dobro; as poses de estúdio, com o braço sem torção, quase nada. Só duas poses levantam o braço todo, e sozinhas perdiam."""
    muito = {'p_bracos-acima-170': 4.0, 'p_mao-nuca': 2.0}.get(nome.rstrip('*'))
    return muito or (0.15 if nome.startswith('pura') else 2.0 if nome.startswith('c_') and not nome.endswith('*') else 1.0)


def solta_lado(malha, poses, lado, D, corpo, voltas=20, lugar=0.008, fundo=0.003, insiste=1):
    """As formas de um braço refeitas: {forma: (n, 3)}. lugar: a partir de que distância (m) um erro de posição pesa mais que um de forma.
    corpo: (pontos, normais, pesos) da pele. fundo: até quanto (m) o pano pode entrar nela; a pele recua mais que isso (k52b). insiste:
    quantas vezes o que ainda afunda depois do ajuste é empurrado para fora e o ajuste refeito (com 3 vezes o pano afunda menos, mas ganha dentes no ombro erguido)."""
    c = 'E' if lado == 'Left' else 'D'; ch = Chapa(malha, lado); fs = sorted(f for f in D if f.endswith(c)); nf, n = len(fs), ch.n
    corpo = Corpo(*corpo, ch.X); P = [p for p in poses if sum(p[2][f] for f in fs) > 0.08]; w = np.array([[p[2][f] for f in fs] for p in P]); quanto = np.array([peso_da_pose(p[0]) for p in P]); M = np.zeros((len(P), n, 3, 3)); falta = np.zeros((len(P), n, 3)); bases, postos = [None] * len(P), [None] * len(P)

    def pose(q):
        _, G, fo = P[q]; T = pele(ch.W, G); M[q] = T[:, :, :3]; base = np.einsum('nij,nj->ni', M[q], ch.X + sum(D[f][malha.pri][ch.ids] * v for f, v in fo.items() if not f.endswith(c))) + T[:, :, 3]; Q = ch.resolve(base, M[q]); posto = corpo.posto(G)
        for _ in range(6):                       # o que afundou sai, e leva os vizinhos: o pano continua liso
            alto, sai = corpo.fora(Q, posto); empurra = sai * (np.clip(-fundo - alto, 0, 0.02) * ch.solto)[:, None]
            if not empurra.any(): break
            Q = Q + 0.5 * empurra + ch.alisa(empurra, 8)
        falta[q] = Q - base; bases[q], postos[q] = base, posto
    with ThreadPoolExecutor(8) as fila: list(fila.map(pose, range(len(P))))
    # gradiente conjugado: as formas que, em todas as poses juntas, menos esticam ou comprimem o pano contra o alvo delas
    K = -ch.C + np.diag(ch.area * (1 / lugar ** 2 + 4e4 * (1 - ch.solto) ** 4)); Ki = np.linalg.inv(K); wq = w * quanto[:, None]; S = w.T @ wq; pouco = 1e-3 * np.trace(S) / nf; Si = np.linalg.inv(S + pouco * np.eye(nf)); freio = 1e-3 * np.diag(K).mean() * pouco
    vai = lambda V: np.einsum('pnij,pnj->pni', M, np.tensordot(w, V, 1), optimize=True)
    volta = lambda E: np.tensordot(wq.T, np.einsum('pnji,pnj->pni', M, E, optimize=True), 1)
    aplica = lambda B, V: (B @ V.transpose(1, 0, 2).reshape(n, -1)).reshape(n, len(V), 3).transpose(1, 0, 2)
    x = np.zeros((nf, n, 3))

    def afunda(q):                               # o que as formas, já somadas, ainda deixam dentro da pele
        alto, sai = corpo.fora(bases[q] + feito[q], postos[q]); empurra = sai * (np.clip(-fundo - alto, 0, 0.02) * ch.solto)[:, None]
        falta[q] += 0.5 * empurra + ch.alisa(empurra, 8)
    for vez in range(insiste + 1):
        if vez:
            feito = vai(x)
            with ThreadPoolExecutor(8) as fila: list(fila.map(afunda, range(len(P))))
        r = volta(aplica(K, falta - vai(x))) - freio * x; y = np.tensordot(Si, aplica(Ki, r), 1); p = y.copy(); ry = r0 = (r * y).sum()
        for _ in range(voltas):
            Hp = volta(aplica(K, vai(p))) + freio * p; a = ry / (p * Hp).sum(); x += a * p; r -= a * Hp; y = np.tensordot(Si, aplica(Ki, r), 1); novo = (r * y).sum(); p = y + p * (novo / ry); ry = novo
            if ry < r0 * 1e-6: break
    assert ry < r0 * 1e-3, 'o ajuste das formas não fechou'; k = np.clip(ch.solto * 20, 0, 1)[:, None]; novas = {}
    for i, f in enumerate(fs): u = D[f][malha.pri].copy(); u[ch.ids] = u[ch.ids] * (1 - k) + x[i] * k; novas[f] = u[malha.um]
    print('[camisa] %s: %d pontos em %d poses; as dobras mudam até %.0f mm' % (lado, n, len(P), max(np.linalg.norm(novas[f] - D[f], axis=1).max() for f in fs) * 1000))
    return ch.on, novas


def luz_do_lado(malha, poses, lado, on, D, Dn, voltas=24, some=(0.35, 0.8)):
    """As normais das formas: em todas as poses juntas, as que melhor acertam as do pano alisadas. O relevo que o pano
    tem em repouso continua nele longe do ombro; perto (some: de quanto a quanto da região), as rugas se desfazem quando o braço o estica."""
    c = 'E' if lado == 'Left' else 'D'; fs = sorted(f for f in D if f.endswith(c)); nf = len(fs); X, W, um, pri = malha.X, malha.W, malha.um, malha.pri; S = np.zeros((nf, nf)); R = np.zeros((nf, len(X), 3)); N0 = normais(X, malha.F)

    def lisa(N):
        for _ in range(voltas): N = 0.5 * N + 0.5 * malha.media(N)
        return unit(N)[um]
    calmo = lisa(normais(X[pri], malha.G)); rugas = (N0 - calmo) * suave(*some, on)[um][:, None]
    for _, G, fo in poses:
        w = np.array([fo[f] for f in fs])
        if w.sum() < 0.08: continue
        T = pele(W, G); M = T[:, :, :3]; Q = np.einsum('nij,nj->ni', M, X + sum(D[f] * v for f, v in fo.items())) + T[:, :, 3]
        alvo = unit(np.linalg.solve(M, lisa(normais(Q[pri], malha.G))[:, :, None])[:, :, 0]) - calmo - rugas * min(w.sum(), 1) - sum(Dn[f] * v for f, v in fo.items() if not f.endswith(c)); S += np.outer(w, w); R += w[:, None, None] * alvo
    r = np.tensordot(np.linalg.inv(S + 0.02 * np.trace(S) / nf * np.eye(nf)), R, 1); vira = (N0 * normais(X[pri], malha.G)[um]).sum(1) < 0.5      # o avesso guarda a luz dele
    k = (suave(0, 0.3, on)[um] * ~vira)[:, None]
    return {f: Dn[f] * (1 - k) + r[i] * k for i, f in enumerate(fs)}


def um_lado(lado, **k):
    sys.stdout.reconfigure(encoding='utf-8')
    z = np.load(os.path.join(SAIDA, 'k52_camisa_entra.npz')); D, Dn = ({k[2:]: z[k].astype(np.float64) for k in z.files if k.startswith(q)} for q in ('D|', 'n|'))
    malha = Malha(z['X'], z['F'], z['W'], {k[2:]: z[k] for k in z.files if k.startswith('J|')}, z['um']); poses = le_poses([str(o) for o in z['ossos']], D)
    on, d = solta_lado(malha, poses, lado, D, (z['CX'], z['CN'], z['CW']), **k); luz = luz_do_lado(malha, poses, lado, on, {**D, **d}, Dn)
    return {**{'D|' + f: v.astype(np.float32) for f, v in d.items()}, **{'n|' + f: v.astype(np.float32) for f, v in luz.items()}}


def solta_correia(Xc, Fc, Wc, X, F, W, D, ossos):
    """As dobras da correia, que repousa sobre a camisa: as que melhor a deixam por cima do pano em todas as poses."""
    import kaya_correia
    fs = sorted(D); nf, n = len(fs), len(Xc); S = np.zeros((n, 3 * nf, 3 * nf)); T = np.zeros((n, 3 * nf)); Sn = np.zeros((nf, nf)); Rn = np.zeros((nf, n, 3)); N0 = normais(Xc, Fc)
    for nome, G, fo in le_poses(ossos, D):
        w = np.array([fo[f] for f in fs])
        if w.sum() < 0.08 or nome.endswith('*'): continue
        A = pele(W, G); Q = np.einsum('nij,nj->ni', A[:, :, :3], X + sum(D[f] * v for f, v in fo.items())) + A[:, :, 3]; B = pele(Wc, G); M = B[:, :, :3]
        Qc = kaya_correia.na_pose(Xc, X, F, Q); p = peso_da_pose(nome); falta = Qc - np.einsum('nij,nj->ni', M, Xc) - B[:, :, 3]
        S += p * np.einsum('f,g,nij->nfigj', w, w, np.einsum('nji,njk->nik', M, M)).reshape(n, 3 * nf, 3 * nf); T += p * np.einsum('f,ni->nfi', w, np.einsum('nji,nj->ni', M, falta)).reshape(n, -1)
        Sn += p * np.outer(w, w); Rn += p * w[:, None, None] * (unit(np.linalg.solve(M, normais(Qc, Fc)[:, :, None])[:, :, 0]) - N0)
    d = np.linalg.solve(S + 0.02 * np.eye(3 * nf), T[:, :, None])[:, :, 0].reshape(n, nf, 3); dn = np.tensordot(np.linalg.inv(Sn + 0.02 * np.eye(nf)), Rn, 1)
    return {f: d[:, i] for i, f in enumerate(fs)}, {f: dn[i] for i, f in enumerate(fs)}


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    with ProcessPoolExecutor(2) as p: E, D = p.map(um_lado, ('Left', 'Right'))
    np.savez_compressed(os.path.join(SAIDA, 'k52_camisa_sai.npz'), **E, **D); print('[camisa] k52_camisa_sai.npz')
