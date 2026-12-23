"""As dobras da calça básica refeitas para o caminho inteiro da coxa, e não só para as três poses em que cada uma foi assentada.

Com a coxa a meio caminho (o começo de um golpe, um passo largo) as formas se somam pela metade, e o pano que cada uma dobrou
num lugar diferente virava pontas entre o bolso e o cordão. relaxa_dobras (kaya_couro.py) resolve isso, mas alisa tudo o que
encontra: o laço do cordão é relevo esculpido no próprio pano e sairia achatado. Aqui ele sai antes (fica o pano liso por
baixo), o pano se acomoda, e o laço volta por cima, girado com o pano em cada pose.
"""
import os
import numpy as np
from kaya_util import OUT
from kaya_couro import KR, Alisa, Parte, arvore, coxas, giro_da_pele, giros, leva, mm, pedacos, placa, relaxa_dobras, suave, unit


def relevo_do_laco(X):
    """Quanto cada ponto da frente da calça sai do pano liso por ser laço (a grade que o k51d mediu)."""
    h = np.load(os.path.join(OUT, '_laco.npy')); z = np.load(os.path.join(OUT, 'k51d_bordas.npz')); xn = z['calca_eixo'][3]; GP = 0.0015
    a, b = np.clip((X[:, 0] - xn + 0.075) / GP, 0, h.shape[1] - 1.001), np.clip((X[:, 2] - 0.872) / GP, 0, h.shape[0] - 1.001); a0, b0 = a.astype(int), b.astype(int); fa, fb = a - a0, b - b0
    r = (h[b0, a0] * (1 - fa) + h[b0, a0 + 1] * fa) * (1 - fb) + (h[b0 + 1, a0] * (1 - fa) + h[b0 + 1, a0 + 1] * fa) * fb
    return np.where((np.abs(X[:, 0] - xn) < 0.070) & (X[:, 1] < -0.05) & (X[:, 2] > 0.870), np.nan_to_num(r), 0.0)


def solta_calca(base, X, F, W, D, Dn, corpo, voltas=100, firme=0.95, baixo=(0.82, 0.87), lado=(0.0, 0.03), lasca=0.60, gancho=(0.030, 0.055), estica=1.3, guarda=0.3):
    """As formas D e as normais delas Dn, refeitas. corpo: (pontos, faces) da pele em repouso, que o pano sem laço não pode furar.

    baixo: de que altura (m) em diante o pano se acomoda; abaixo é o gancho, que amassaria. lado: a que distância do meio (m) cada
    coxa começa a mandar: sem isso ela puxava o cordão e a outra metade 22 mm. lasca: quanto da altura toda face conserva. gancho:
    até onde (m do meio) o agachamento com as duas coxas fica exatamente como o k52d o assentou. estica: até quantas vezes o comprimento
    de repouso uma aresta chega; guarda: quanto cada ponto guarda do lugar entre os vizinhos, para o bolso pintado não se deformar."""
    n = len(X); al = Alisa(F, n); ped = pedacos(F, n); pano = ped == np.bincount(ped).argmax(); topo = X[pano, 2].max()
    # o pano sem o laço
    laco = np.clip(al.passa((np.abs(relevo_do_laco(X)) > 1.0 * mm).astype(float) * pano, 3, 0.7) * 2.5, 0, 1); laco[~pano | (X[:, 2] > topo - 0.6 * mm)] = 0
    liso = placa(al, X, laco, arvore(*corpo), 1.0 * mm, solto=1e-5); p = Parte('calca', liso, F, W); p.D = {f: al.passa(d, 60, 0.5, laco) for f, d in D.items()}; p.Dn = {f: d.copy() for f, d in Dn.items()}
    # onde ele se acomoda: a frente, da virilha até a costura do cós; sob o laço, pouco, para não o encolher
    onde = pano * suave(*baixo, X[:, 2]) * (1 - suave(topo - 0.036, topo - 0.018, X[:, 2])) * (1 - suave(0.0, 0.05, X[:, 1])) * (1 - firme * al.passa(laco, 6))
    relaxa_dobras(base, p, {um: onde * suave(*lado, X[:, 0] * s) for um, s in KR.LADOS}, voltas, lasca=lasca, estica=estica, guarda=guarda)
    # o laço volta, em pé sobre o pano; e a luz é a do pano com ele
    N0 = Parte('calca', X, F, W).normais(); sai = X - liso; NovaD, NovaDn = {f: d.copy() for f, d in D.items()}, {f: d.copy() for f, d in Dn.items()}; k = np.maximum(onde, laco)[:, None] ** 0.5
    for um, s in KR.LADOS:
        P = coxas(base, um); fs = [f for f in D if f.endswith('E' if s > 0 else 'D')]; Sm = np.zeros((len(fs), len(fs))); R = np.zeros((len(fs), n, 3))
        for B, ac in P:
            w = np.array([ac[f] for f in fs])
            if w.sum() < 0.05: continue
            Q = leva(liso + sum(p.D[f] * v for f, v in zip(fs, w)), W, B); G = al.passa(giros(liso, Q, al).reshape(-1, 9), 20).reshape(-1, 3, 3); U, _, Vt = np.linalg.svd(G); G = U @ Vt
            volta = np.linalg.solve(giro_da_pele(W, B), np.einsum('nij,nj->ni', G, sai)[:, :, None])[:, :, 0] - sai; Sm += np.outer(w, w); R += w[:, None, None] * volta * (laco > 0)[:, None]
        E = np.einsum('fg,gni->fni', np.linalg.inv(Sm + 0.02 * np.eye(len(fs))), R)
        for f, e in zip(fs, E): NovaD[f] = D[f] + (p.D[f] + e - D[f]) * suave(*lado, X[:, 0] * s)[:, None]
        Sm[:] = 0; R[:] = 0
        for B, ac in P:
            w = np.array([ac[f] for f in fs]); Nq = Parte('q', leva(X + sum(NovaD[f] * v for f, v in zip(fs, w)), W, B), F, W).normais(); Nq = unit(al.passa(Nq, 6, 0.5, 1 - 0.8 * laco))
            Sm += np.outer(w, w); R += w[:, None, None] * (unit(np.linalg.solve(giro_da_pele(W, B), Nq[:, :, None])[:, :, 0]) - N0)
        for f, d in zip(fs, np.einsum('fg,gni->fni', np.linalg.inv(Sm + 0.02 * np.eye(len(fs))), R)):
            kf = k * suave(*lado, X[:, 0] * s)[:, None]; NovaDn[f] = NovaDn[f] * (1 - kf) + d * kf
    # o meio não anda com uma coxa só; e, com as duas dobradas, o gancho fica como o k52d o assentou (a forma M devolve a diferença)
    for f in [f for f in D if f.endswith('M')]:
        for lado_, s in (('E', 1), ('D', -1)):
            g = f[:-1] + lado_; m = ((X[:, 0] * s > 0) * (1 - suave(*gancho, X[:, 0] * s)))[:, None]; NovaD[f] = NovaD[f] - (NovaD[g] - D[g]) * m; NovaDn[f] = NovaDn[f] - (NovaDn[g] - Dn[g]) * m
    print('[solta] laço em %d pontos (sai até %.1f mm); as dobras mudam até %.0f mm' % ((laco > 0.5).sum(), np.linalg.norm(sai, axis=1).max() * 1000, max(np.abs(NovaD[f] - D[f]).max() for f in D) * 1000))
    return NovaD, NovaDn, {'liso': liso, 'laco': laco, 'onde': onde}
