"""A frente do pé do Kaya, esculpida por fórmula como a mão (kaya_mao.py): peito do pé, coxim, cinco dedos e unhas.

Quadro do pé (milímetros): origem no chão, sob o tornozelo; x para o lado do dedo mínimo, y para a ponta dos dedos, z para
cima. Serve aos dois pés (o direito é lido num quadro espelhado). O resto do pé continua o do corpo: a emenda fica por
baixo da tira da alpercata.
"""
import numpy as np

import kaya_mao as M
from kaya_mao import base_de, bastao, elipsoide, smax, smin, sobe, un

ARTELHOS = ('Big', 'Index', 'Middle', 'Ring', 'Pinky')
# junta da base, junta do meio, dobra perto da ponta e ponta; meia largura e meia altura em cada uma
J = {
    'Big': np.array([(12.0, 134.0, 19.5), (15.4, 169.0, 14.8), (16.6, 182.0, 13.2), (17.8, 203.5, 11.2)]),
    'Index': np.array([(37.0, 138.0, 18.0), (40.6, 166.0, 17.4), (41.8, 179.0, 13.2), (42.4, 194.5, 8.6)]),
    'Middle': np.array([(52.0, 133.0, 16.5), (55.6, 158.0, 16.0), (56.9, 170.5, 12.2), (57.5, 185.0, 8.2)]),
    'Ring': np.array([(66.0, 126.0, 15.0), (69.6, 147.0, 14.9), (70.9, 159.0, 11.4), (71.4, 172.5, 7.8)]),
    'Pinky': np.array([(79.0, 116.0, 13.0), (82.6, 133.0, 13.0), (83.8, 144.0, 10.2), (84.2, 156.5, 7.4)]),
}
R = {
    'Big': ((16.0, 19.0), (13.2, 13.2), (13.9, 12.6), (12.6, 9.9)),
    'Index': ((8.8, 13.0), (7.2, 8.4), (7.5, 7.7), (7.8, 6.9)),
    'Middle': ((8.4, 12.0), (6.9, 7.8), (7.1, 7.2), (7.3, 6.5)),
    'Ring': ((8.2, 11.0), (6.7, 7.4), (6.9, 6.9), (7.1, 6.3)),
    'Pinky': ((8.6, 10.5), (7.0, 7.2), (7.2, 6.8), (7.2, 6.2)),
}
CIMA = np.array([0.0, 0.0, 1.0])


def dorso(d, i):
    v = un(J[d][i + 1] - J[d][i])
    return un(CIMA - v * (CIMA @ v))


def unha_uv(p, d):
    """u ao longo (0 na cutícula, 1 na ponta), v de lado e a distância assinada até a borda da unha (mm, negativa dentro)."""
    a, b = J[d][2], J[d][3]
    B = base_de(b - a, dorso(d, 2)); L = np.linalg.norm(b - a)
    if d == 'Big':
        u0, u1, larg, raio = -1.5, L - 4.2, 9.0, 13.0
    else:
        w = R[d][3][0]
        u0, u1, larg, raio = 2.4, L - 0.6, w * 0.72, w
    q = (p - a) @ B
    ang = np.arctan2(q[..., 0], q[..., 2]); arco = ang * raio; comp = u1 - u0
    cy = q[..., 1] - (u0 + u1) * 0.5; hy = comp * 0.5
    ex = np.where(cy < 0, 2.5, 4.2)
    g = ((np.abs(arco) / larg) ** ex + (np.abs(cy) / hy) ** ex) ** (1.0 / ex)
    borda = np.where(np.abs(ang) > 1.6, 50.0, (g - 1.0) * min(larg, hy))
    return (q[..., 1] - u0) / comp, arco / larg, borda


def dedo(p, d):
    j, r = J[d], R[d]
    v = [un(j[i + 1] - j[i]) for i in range(3)]
    fim = j[3] - v[2] * r[3][0] * 0.95
    pts = [j[0], j[0] + (j[1] - j[0]) * 0.55, j[1], j[2], fim]
    aperta = 0.93 if d != 'Big' else 0.90
    meio = tuple(aperta * 0.5 * (r[0][k] + r[1][k]) if k == 0 else 0.5 * (r[0][k] + r[1][k]) * 0.96 for k in (0, 1))
    e = M.corrente(p, pts, [dorso(d, 0), dorso(d, 0), dorso(d, 1), dorso(d, 2)], [r[0], meio, r[1], r[2], r[3]])
    # polpa: a ponta se apoia no chão, cheia e redonda
    if d == 'Big':
        e = smin(e, elipsoide(p, j[3] - v[2] * 15.0 + np.array([0, 0, -2.2]), base_de(v[2], CIMA), (12.4, 15.0, 9.4)), 5.0)
    else:
        w = r[3][0]
        e = smin(e, elipsoide(p, j[3] - v[2] * w * 1.05 + np.array([0, 1.0, -0.6]), base_de(un([v[2][0], v[2][1], v[2][2] * 0.4]), CIMA), (w * 1.0, w * 1.12, w * 0.92)), 3.0)
    _, _, b = unha_uv(p, d)
    n = dorso(d, 2); fora = sobe(0.0, 2.5, (p - j[2]) @ n)
    return e - 0.35 * sobe(0.9, -0.9, b) * fora + 0.36 * np.exp(-((b - 0.5) / 0.9) ** 2) * fora


def peito(p):
    """Metatarsos, coxim da frente e o arco de cima, com a seção do pé do corpo onde os dois se emendam."""
    e = None
    for a, ra, d, k in (((7.0, 90.0, 33.0), (20.0, 31.0), 'Big', 1.0), ((29.0, 90.0, 32.0), (15.0, 27.0), 'Index', 1.0), ((46.0, 90.0, 28.0), (14.0, 23.5), 'Middle', 1.0),
                        ((62.0, 90.0, 23.0), (13.5, 19.5), 'Ring', 1.0), ((73.0, 86.0, 17.0), (11.5, 15.0), 'Pinky', 1.0)):
        r = R[d][0]
        b = bastao(p, np.array(a), J[d][0] + np.array([0, 2.0, 0.0]), CIMA, ra, (r[0] * 1.02, r[1] * 1.03))
        e = b if e is None else smin(e, b, 20.0)
    e = smin(e, elipsoide(p, np.array([14.0, 129.0, 11.0]), base_de(np.array([0.05, 1.0, 0.0]), CIMA), (18.5, 21.0, 10.6)), 12.0)
    e = smin(e, elipsoide(p, np.array([52.0, 124.0, 9.0]), base_de(un([1.0, -0.42, 0.0]), CIMA), (15.0, 40.0, 8.6)), 12.0)
    return e


def membranas(p):
    e = None
    # a pele entre dois dedos vai quase até as polpas, só que baixa: por cima fica um sulco, e as pontas se separam
    for a, b, y in (('Big', 'Index', 176.0), ('Index', 'Middle', 172.0), ('Middle', 'Ring', 161.0), ('Ring', 'Pinky', 147.0)):
        def entre(yy):
            # ponto do meio do vão, à altura y
            q = []
            for d, sinal in ((a, 1), (b, -1)):
                j = J[d]; k = 0 if yy < j[1][1] else (1 if yy < j[2][1] else 2)
                t = (yy - j[k][1]) / (j[k + 1][1] - j[k][1])
                c = j[k] + (j[k + 1] - j[k]) * t
                q.append((c[0] + sinal * (R[d][k][0] + (R[d][k + 1][0] - R[d][k][0]) * t), c[2]))
            return np.array([0.5 * (q[0][0] + q[1][0]), yy, min(q[0][1], q[1][1])])
        y0 = 0.5 * (J[a][0][1] + J[b][0][1]) - 4.0
        ym = 0.5 * (y0 + y)
        m = entre(ym) - np.array([0, 0, 2.5]); f = entre(y) - np.array([0, 0, 3.6])
        w = np.minimum(bastao(p, entre(y0), m, CIMA, (8.0, 12.0), (6.0, 8.6)), bastao(p, m, f, CIMA, (6.0, 8.6), (5.0, 6.0)))
        e = w if e is None else np.minimum(e, w)
    return e


def campo(p):
    p = np.asarray(p, np.float64)
    f = None
    for d in ARTELHOS:
        g = dedo(p, d)
        f = g if f is None else smin(f, g, 3.2)
    f = smin(f, membranas(p), 5.0)
    e = smin(peito(p), f, 7.0)
    # sola: assenta no chão, com a borda macia
    return smax(e, 0.4 - p[..., 2], 5.0)


def juntas():
    """As três juntas que o esqueleto usa em cada dedo: base, meio e ponta."""
    return {d: [J[d][0].copy(), J[d][1].copy(), J[d][3] - un(J[d][3] - J[d][2]) * 1.0] for d in ARTELHOS}


def _dist(p, d):
    m = np.full(len(p), np.inf)
    j = J[d]
    for i in range(3):
        a, b = j[i], j[i + 1]; ab = b - a
        if i == 0:
            a = a + ab * 0.35; ab = b - a
        t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
        m = np.minimum(m, np.linalg.norm(p - a - t[:, None] * ab, axis=1) - R[d][1][0])
    return m


def dedo_de(p):
    """0 no peito do pé; 1 dedão ... 5 mínimo."""
    D = np.stack([_dist(p, d) for d in ARTELHOS], 1)
    k = D.argmin(1)
    lim = np.array([150.0, 151.0, 146.0, 138.0, 127.0])[k]
    return np.where(p[:, 1] > lim, k + 1, 0)


def pesos(p):
    """{'Big1': peso, 'Big2': peso, ...}: quanto cada ponto segue cada osso dos dedos. O que falta para 1 fica com o pé."""
    p = np.asarray(p, np.float64)
    D = np.stack([_dist(p, d) for d in ARTELHOS], 1)
    m = np.exp(-(D - D.min(1, keepdims=True)) / 1.0); m /= m.sum(1, keepdims=True)
    P = {}
    for k, d in enumerate(ARTELHOS):
        j = J[d]; v0 = un(j[1] - j[0]); v1 = un(j[3] - j[1]); g = 1.35 if d == 'Big' else 1.0
        # a dobra da base fica onde os dedos se separam, não no fundo do coxim
        a = sobe(-1.0, 15.0 * g, (p - (j[0] + v0 * 6.0)) @ v0)
        b = sobe(-5.0 * g, 5.0 * g, (p - j[1]) @ un(v0 + v1))
        P[d + '1'] = m[:, k] * a * (1 - b); P[d + '2'] = m[:, k] * a * b
    return P


def pinta(p, nrm, pele):
    """Cor (0-255) de cada ponto da frente do pé."""
    p = np.asarray(p, np.float64); cor = np.array(pele, np.float64)

    def mistura(c, alvo, f):
        return c + (np.asarray(alvo, np.float64) - c) * np.clip(f, 0, 1)[:, None]

    def escurece(c, f):
        return c * (1 - np.clip(f, 0, 1)[:, None] * np.array([0.20, 0.30, 0.34]))
    D = np.stack([_dist(p, d) for d in ARTELHOS], 1); qual = D.argmin(1)
    # sola mais clara e rosada; pontas e nós corados
    cor = mistura(cor, cor * np.array([1.045, 1.03, 1.02]), sobe(0.1, 0.7, -nrm[:, 2]) * sobe(108, 130, p[:, 1]))
    corado = np.zeros(len(p))
    for k, d in enumerate(ARTELHOS):
        j = J[d]; g = 1.5 if d == 'Big' else 1.0
        corado = np.maximum(corado, 0.55 * sobe(15.0 * g, 4.0, np.linalg.norm(p - j[3], axis=1)))
        corado = np.maximum(corado, 0.45 * sobe(9.0 * g, 3.0, np.linalg.norm(p - (j[1] + dorso(d, 1) * R[d][1][1] * 0.8), axis=1)))
    cor = mistura(cor, cor * np.array([1.0, 0.915, 0.89]), corado)
    # o sulco entre dois dedos: um traço que nasce fino onde eles se separam e engrossa para a ponta
    S = np.sort(D, 1); sep = np.array([148.0, 150.0, 145.0, 137.0, 126.0])[qual]
    ao = sobe(0.0, 16.0, p[:, 1] - sep)
    cor = escurece(cor, 1.25 * M._risco(S[:, 1] - S[:, 0], 0.25 + 0.75 * ao, 0.45) * sobe(0.0, 7.0, p[:, 1] - sep) * sobe(4.0, 1.5, S[:, 0]))
    for k, d in enumerate(ARTELHOS):
        j = J[d]; meu = sobe(1.2, -0.2, D[:, k] - np.delete(D, k, 1).min(1))
        # vincos curtos sobre o nó do meio
        v = un(un(j[1] - j[0]) + un(j[2] - j[1])); n = dorso(d, 1); s = np.cross(v, n); q = p - j[1]
        ang = np.arctan2(q @ s, q @ n); a = q @ v
        for o, c in ((-1.5, 0.75), (0.7, 1.0)) if d != 'Big' else ((-2.4, 0.7), (0.0, 1.0), (2.4, 0.7)):
            f = M._risco(a - o - np.sign(o) * 0.8 * (ang / 0.8) ** 2, 0.20) * sobe(0.80 * c, 0.40 * c, np.abs(ang))
            cor = escurece(cor, 0.34 * f * meu)
        # unha
        u, w, b = unha_uv(p, d); em_cima = ((p - j[2]) @ dorso(d, 2) > 0) & (qual == k)
        larg = 9.0 if d == 'Big' else R[d][3][0] * 0.72
        comp = np.linalg.norm(j[3] - j[2]) - (2.7 if d == 'Big' else 3.0)
        dentro = np.clip(0.5 - b / 0.30, 0, 1) * em_cima
        c = np.tile(np.array([232.0, 178.0, 152.0]), (len(p), 1))
        if d == 'Big':
            c = mistura(c, [243.0, 205.0, 184.0], 0.7 * np.clip(0.5 + (0.13 - u - 0.08 * w ** 2) * comp / 0.35, 0, 1))
        c = mistura(c, [250.0, 232.0, 216.0], np.clip(0.5 + (u - 0.90 + 0.04 * w ** 2) * comp / 0.30, 0, 1))
        c = mistura(c, [252.0, 226.0, 208.0], 0.8 * M._risco((w + 0.40) * larg, 0.55 if d == 'Big' else 0.40) * sobe(0.22, 0.32, u) * sobe(0.76, 0.64, u))
        cor = cor + (c - cor) * dentro[:, None]
        traco = M._risco(b - 0.12, 0.20 + 0.10 * sobe(0.35, 0.0, u), 0.15) * em_cima * np.where(u > 0.93, 0.55, 1.0)
        cor = mistura(cor, [141.0, 84.0, 62.0], 0.85 * traco)
    return np.clip(cor, 0, 255)
