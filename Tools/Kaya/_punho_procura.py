"""Apoio do punho: afina os números de kaya_punho.py (PUNHO e POLEGAR) na pele do jogo, por busca aleatória em volta dos atuais.

  python Tools/Kaya/_punho_procura.py          (imprime as linhas novas para colar em kaya_punho.py)

Primeiro os quatro dedos no punho (encostados um no outro e na palma, sem entrar), depois o polegar no punho (a polpa no médio, a
junta no indicador) e por fim o caminho do polegar da pegada ao punho, conferido também entre as chaves, como o jogo interpola.
"""
import sys

import numpy as np

import _punho_lib as L
import kaya_mao as M
import kaya_punho as K

V, T, W, NOMES = L.malha('E'); W = np.asarray(W, np.float64)
k, fal = L.partes(W, NOMES)
IND = {n: i for i, n in enumerate(NOMES)}
QUER = {'Index': (85.0, 105.0, 77.0), 'Middle': (87.0, 106.0, 75.0), 'Ring': (85.0, 98.5, 71.0), 'Pinky': (82.0, 92.0, 68.0)}
rng = np.random.default_rng(11)


def falta(X, P, N):
    """Distância com sinal (mm; negativa dentro) dos pontos X (..., 3) à pele P de normais N, pelo vértice mais perto."""
    x = X.reshape(-1, 3).astype(np.float32); p = P.astype(np.float32)
    d2 = (x * x).sum(1)[:, None] + (p * p).sum(1)[None] - 2 * x @ p.T
    q = d2.argmin(1); r = x - p[q]
    return np.where(d2[np.arange(len(x)), q] < 36, (r * N[q]).sum(1), np.sqrt(np.maximum(d2[np.arange(len(x)), q], 0))).reshape(X.shape[:-1])


def giros4(f=95.0, punho=None):
    if punho is not None:
        K.PUNHO.update(punho)
    return {'%s%d' % (d, i + 1): r for d in M.DEDOS4 for i, r in enumerate(K.giros_dedo(d, f))}


def posa(R):
    X, _ = L.posa(V, W, NOMES, R); n = L.normais(X, T)
    # o quadro da mão esquerda é espelhado: as normais têm de sair da pele
    return X, n * SINAL


SINAL = 1.0
_X, _n = posa({n: np.eye(3) for n in ['%s%d' % (d, i) for d in M.DEDOS for i in (1, 2, 3)]})
SINAL = float(np.sign((_n[k == 3] * (V[k == 3] - V[k == 3].mean(0))).sum()))

# ---------------- os quatro dedos ----------------
SEG = {}
for a, d in enumerate(M.DEDOS4):
    longe = (V - M.J[d][0]) @ M.un(M.J[d][1] - M.J[d][0]) > 22          # a raiz é pele partilhada
    for f in range(3):
        SEG[d, f] = np.nonzero((k == a + 2) & (fal == f) & longe)[0]
    SEG[d] = np.concatenate([SEG[d, f] for f in range(3)])
# a palma que as pontas alcançam: o que fica antes da linha dos nós, com o tenar que o polegar leva junto
PALMA = np.nonzero(((k == 0) | ((k == 1) & (fal == 0))) & (V[:, 1] > 15) & (V[:, 1] < 76) & (V[:, 2] > -4))[0]


# a ponta de cada dedo (os últimos 4 mm do jogo), e onde ela passa com a mão a 0, 18, 45 e 75: KayaHandTests quer o caminho todo,
# com o punho, a menos de 5 mm de um plano só (o plano passa por 0, 45 e o punho)
JOGO = 1.1
PONTA = {}
for a, d in enumerate(M.DEDOS4):
    _e = (V - M.J[d][3]) @ M.un(M.J[d][3] - M.J[d][2]); _m = k == a + 2
    PONTA[d] = np.nonzero(_m & (_e >= _e[_m].max() - 4 / JOGO))[0]
_R0 = {n: np.eye(3) for n in ['%s%d' % (d, i) for d in M.DEDOS for i in (1, 2, 3)]}
ANTES = [L.posa(V, W, NOMES, dict(_R0, **giros4(f)))[0] for f in (0.0, 18.0, 45.0, 75.0)]
ANTES = {d: np.array([X[PONTA[d]].mean(0) for X in ANTES]) * JOGO for d in M.DEDOS4}


def fora_do_plano(X):
    r = []
    for d in M.DEDOS4:
        q = np.vstack([ANTES[d], X[PONTA[d]].mean(0) * JOGO]); n = M.un(np.cross(q[2] - q[0], q[4] - q[0]))
        r.append(np.abs((q - q[0]) @ n).max())
    return np.array(r)


def mede_dedos(p, polegar):
    R = giros4(95.0, {d: (tuple(p[i, :3]), p[i, 3], p[i, 4]) for i, d in enumerate(M.DEDOS4)}); R.update(polegar)
    X, n = posa(R); g = []
    for a, b in zip(M.DEDOS4[:-1], M.DEDOS4[1:]):
        for f in range(3):
            g.append(min(falta(X[SEG[a, f]], X[SEG[b]], n[SEG[b]]).min(), falta(X[SEG[b, f]], X[SEG[a]], n[SEG[a]]).min()))
    pal = []
    for d in M.DEDOS4:
        s = SEG[d, 2]
        pal.append(min(falta(X[s], X[PALMA], n[PALMA]).min(), falta(X[PALMA], X[s], n[s]).min()))
    return np.array(g).reshape(3, 3), np.array(pal), fora_do_plano(X)


def custo_dedos(p, polegar):
    g, pal, fora = mede_dedos(p, polegar)
    e = g + 0.15; e = np.where(e < 0, 4 * e, e)
    q = pal + 0.6                  # a palma é macia: as pontas afundam um pouco nela
    r = np.array([QUER[d] + K0[d] for d in M.DEDOS4])
    return (e ** 2).sum() + 2 * (q ** 2).sum() + 20 * (np.maximum(fora - 4.2, 0) ** 2).sum() + 0.04 * ((p - r) ** 2 * np.array([1.5, 1, 1, 0.3, 0.3])).sum(), g, pal, fora


K0 = {d: K.PUNHO[d][1:] for d in M.DEDOS4}


def afina_dedos(polegar, voltas):
    p = np.array([K.PUNHO[d][0] + K.PUNHO[d][1:] for d in M.DEDOS4]); c, g, pal, fora = custo_dedos(p, polegar)
    print('dedos antes: custo %.2f\n%s %s plano %s' % (c, np.round(g, 2).tolist(), np.round(pal, 2), np.round(fora, 1)))
    for i in range(voltas):
        q = p + rng.normal(size=p.shape) * np.array([1.5, 2, 2, 2, 1.0]) * (1 - 0.92 * i / voltas) * (rng.random(p.shape) < 0.3)
        cq = custo_dedos(q, polegar)[0]
        if cq < c:
            p, c = q, cq
    p = np.round(p, 1); c, g, pal, fora = custo_dedos(p, polegar)
    print('dedos depois: custo %.2f\n%s %s plano %s' % (c, np.round(g, 2).tolist(), np.round(pal, 2), np.round(fora, 1)))
    for i, d in enumerate(M.DEDOS4):
        print("  '%s': ((%.1f, %.1f, %.1f), %.1f, %.1f)," % ((d,) + tuple(p[i])))
    return p


# ---------------- polegar ----------------
SP = np.nonzero((k == 1) & (fal >= 1))[0][::2]                             # a pele que se mexe com as duas falanges de fora
PESO = [W[SP, IND[a]] for a in ('Thumb1Half', 'Thumb1', 'Thumb2Half', 'Thumb2', 'Thumb3Half', 'Thumb3')]; RESTO = 1 - sum(PESO)
j = M.J['Thumb']; _q = V[SP] - j[2]; _v = M.un(j[3] - j[2])
POLPA = (fal[SP] == 2) & (_q @ _v > 0.25 * np.linalg.norm(j[3] - j[2])) & (_q @ M.N['Thumb'][2] < 1.0)


def pele(x, pula=1):
    """A pele SP (um ponto a cada 'pula') para um lote de poses x (B, 6)."""
    s = slice(None, None, pula)
    rv = K.rotv
    w2 = x[:, 3:4] * K.LP[1] + x[:, 5:6] * K.VP[1]; w3 = x[:, 4:5] * K.LP[2]
    R1 = rv(x[:, :3]); R2 = R1 @ rv(w2); R3 = R2 @ rv(w3)
    p0 = np.broadcast_to(j[0], (len(x), 3)); p1 = p0 + R1 @ K.CP[0]; p2 = p1 + R2 @ K.CP[1]
    X = RESTO[s][None, :, None] * V[SP][s]
    for w, A, c, p in zip(PESO, (rv(0.5 * x[:, :3]), R1, R1 @ rv(0.5 * w2), R2, R2 @ rv(0.5 * w3), R3), (0, 0, 1, 1, 2, 2), (p0, p0, p1, p1, p2, p2)):
        X = X + w[s][None, :, None] * (np.einsum('nd,bed->bne', V[SP][s] - j[c], A) + p[:, None])
    return X


def alvos(R):
    """A pele do indicador, do médio e do anular nesta pose (R sem o polegar)."""
    R = dict(R); R.update({'Thumb%d' % i: np.eye(3) for i in (1, 2, 3)})
    X, n = posa(R)
    return [(X[SEG[d]], n[SEG[d]]) for d in ('Index', 'Middle', 'Ring')]


def afina_polegar(x0, voltas=260, lote=32):
    A = alvos(giros4())

    def custo(x):
        X = pele(x); D = [falta(X, P, N) for P, N in A]
        ind = D[0].min(1); med = D[1][:, POLPA].min(1)
        fundo = np.maximum(-0.25 - np.minimum(np.minimum(D[0], D[1]), D[2]), 0)
        return 30 * (ind + 0.12) ** 2 + 30 * (med + 0.12) ** 2 + 60 * (fundo ** 2).sum(1) + 0.02 * ((x - x0) ** 2).sum(1), ind, med, fundo.max(1)
    x = np.repeat(x0[None], lote, 0); c = custo(x)[0]
    print('polegar antes: custo %.2f' % c[0])
    for i in range(voltas):
        y = x + rng.normal(size=x.shape) * 3.0 * (1 - 0.97 * i / voltas) * rng.choice([0.3, 1.0], (lote, 1)); cy = custo(y)[0]
        m = cy < c; x[m] = y[m]; c[m] = cy[m]
        if i % 60 == 59:
            o = np.argsort(c)[:lote // 4]; x = np.repeat(x[o], 4, 0); c = np.repeat(c[o], 4)
    b = x[c.argmin()][None]; s = custo(b)
    print('polegar depois: custo %.2f, indicador %.2f, médio %.2f, fundo além de 0,25: %.2f; %s' % (s[0][0], s[1][0], s[2][0], s[3][0], np.round(b[0], 2).tolist()))
    return b[0]


def afina_caminho(X0, primeira=11, voltas=420, lote=12):
    """Refaz as linhas de 'primeira' a 18; as de até 75 graus ficam o mais perto possível do que eram."""
    dob = np.array(K.DOBRAS); G4 = {n: np.array([giros4(f)[n] for f in dob]) for n in giros4()}
    fs = np.arange(dob[primeira] - 2.5, 94.0, 2.5); A = [alvos(L.na_dobra(dob, G4, f))[:2] for f in fs]
    livre = np.arange(primeira, 19); X = X0.copy()
    preso = np.where(livre <= 15, 0.10, 0.0)

    def custo(Y):
        c = 0.0; pior = []
        for f, a in zip(fs, A):
            i = int(f / 5); t = f / 5 - i; S = pele(Y[:, i] * (1 - t) + Y[:, i + 1] * t, 3)
            d = np.minimum(falta(S, *a[0]), falta(S, *a[1]))
            c = c + 14.0 * (np.maximum(-0.15 - d, 0) ** 2).sum(1); pior.append(d.min(1))
        dd = Y[:, primeira - 1:18] + Y[:, primeira + 1:20] - 2 * Y[:, primeira:19]
        passo = Y[:, 16:20] - Y[:, 15:19]
        return c + 0.9 * (dd ** 2).sum((1, 2)) + 0.05 * (passo ** 2).sum((1, 2)) + ((Y[:, livre] - X0[livre]) ** 2 * preso[None, :, None]).sum((1, 2)), np.array(pior)
    c, p = custo(X[None]); print('caminho antes: custo %.1f; polegar aos dedos (mm) %s' % (c[0], np.round(p[:, 0], 1).tolist()))
    c = c[0]
    for i in range(voltas):
        # empurra um trecho do caminho de cada vez
        m = rng.uniform(primeira, 19, lote); larg = rng.uniform(0.6, 3.0, lote)
        sino = np.exp(-0.5 * ((np.arange(20)[None] - m[:, None]) / larg[:, None]) ** 2); sino[:, :primeira] = 0; sino[:, 19] = 0
        Y = X[None] + sino[..., None] * rng.normal(size=(lote, 1, 6)) * np.array([2, 2, 2, 2, 2, 1.0]) * 1.6 * (1 - 0.95 * i / voltas)
        cy, _ = custo(Y); b = cy.argmin()
        if cy[b] < c:
            X, c = Y[b], cy[b]
    c, p = custo(X[None]); print('caminho depois: custo %.1f; polegar aos dedos (mm) %s' % (c[0], np.round(p[:, 0], 1).tolist()))
    return X


if __name__ == '__main__':
    X = K.POLEGAR.copy()
    for volta in range(2):
        P = {'Thumb%d' % (i + 1): r for i, r in enumerate(K.giros_polegar(X[19]))}
        afina_dedos(P, 700 if volta == 0 else 350)
        X[19] = afina_polegar(X[19])
        sys.stdout.flush()
    X[16:19] = X[15] + (X[19] - X[15]) * np.array([0.25, 0.5, 0.75])[:, None]
    X = afina_caminho(X)
    for r in X:
        print('    [%s],' % ', '.join('%.3f' % (round(v, 3) + 0.0) for v in r))
