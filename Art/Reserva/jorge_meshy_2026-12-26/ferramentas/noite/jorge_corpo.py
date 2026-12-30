"""O corpo do Jorge sem armadura, só contas (numpy): o corpo do Kaya levado, osso a osso, ao esqueleto do Jorge. Usado por jorge_noite.py.
Tronco: mapa contínuo por altura; braços, mãos, pernas e pés: um mapa afim por osso, misturado pelos pesos do próprio Kaya."""
import numpy as np


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def uni(v): v = np.asarray(v, float); return v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-12)


def base(d, ref): d = uni(d); r = np.asarray(ref, float); r = uni(r - d * (r @ d)); return np.stack([d, r, np.cross(d, r)], 1)


def segmento(a, b, A, B, r1, r2=None, ref=(0, -1, 0), REF=None, longo=None):
    """Mapa afim que leva o osso a-b ao A-B, engrossando r1 (na direção ref) e r2."""
    a, b, A, B = (np.asarray(v, float) for v in (a, b, A, B)); r2 = r1 if r2 is None else r2; L = longo or np.linalg.norm(B - A) / np.linalg.norm(b - a)
    M = base(B - A, ref if REF is None else REF) @ np.diag([L, r1, r2]) @ base(b - a, ref).T; return np.c_[M, A - M @ a]


def vizinhos(F, n):
    E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); return E


def alisa(V, E, n, voltas, f=.5, peso=None):
    a, b = E.T; g = np.maximum(np.bincount(a, minlength=n) + np.bincount(b, minlength=n), 1)[:, None]; V = np.array(V, float)
    for _ in range(voltas):
        S = np.zeros_like(V)
        for k in range(V.shape[1]): S[:, k] = np.bincount(a, V[b, k], n) + np.bincount(b, V[a, k], n)
        d = f * (S / g - V); V += d if peso is None else d * peso[:, None]
    return V


# altura do Kaya -> altura, centro y e larguras do Jorge
ZK = np.array((.70, .88, 1.00, 1.10, 1.22, 1.33, 1.416, 1.46, 1.506, 1.60))
ZJ = np.array((.78, .985, 1.118, 1.225, 1.355, 1.475, 1.558, 1.622, 1.700, 1.82))
SX = np.array((1.20, 1.20, 1.17, 1.18, 1.22, 1.27, 1.24, 1.12, 1.08, 1.08))
SY = np.array((1.18, 1.18, 1.18, 1.20, 1.24, 1.24, 1.18, 1.10, 1.08, 1.08))
YK = np.array((-.008, -.004, .004, .012, .022, .033, .040, .036, .030, .030))
YJ = np.array((.012, .014, .014, .018, .022, .026, .024, .022, .018, .018))

ING = (('Left', 'E', 1), ('Right', 'D', -1))
DEDOS = (('Pinky', 0), ('Ring', 1), ('Middle', 2), ('Index', 3))


def tronco(P):
    z = P[:, 2]; f = lambda T: np.interp(z, ZK, T); return np.stack([P[:, 0] * f(SX), f(YJ) + (P[:, 1] - f(YK)) * f(SY), f(ZJ)], 1)


def anatomia(BJ, l):
    """Os centros de verdade de cada junta; os da perna não estão nos ossos, que correm pela frente do joelho."""
    sg = 1 if l == 'Left' else -1; q = lambda k: BJ[l + k][:3].copy(); omb, cot, pun = q('Arm'), q('ForeArm'), q('Hand'); omb += (-.013 * sg, 0, -.022)
    qd, jo, to = q('UpLeg'), q('Leg'), q('Foot'); qd[1:] = (.012, .985); jo = np.array((jo[0] * .87, -.006, .572)); to = np.array((sg * .186, .030, .098)); return omb, cot, pun, qd, jo, to


def mapas(BK, BJ, FJ):
    """{osso do Kaya: matriz 3x4}; FJ: a ficha das mãos no eixo do Blender, por lado."""
    M = {}
    for l, s, sg in ING:
        k = lambda n: BK[l + n][:3]; omb, cot, pun, qd, jo, to = anatomia(BJ, l); A = segmento(k('Arm'), k('ForeArm'), omb, cot, 1.26, 1.24); B = segmento(k('ForeArm'), k('Hand'), cot, pun, 1.24, 1.22)
        for n in ('Arm', 'ArmTwist0', 'ArmTwist1', 'ArmTwist2'): M[l + n] = A
        for n in ('ForeArm', 'ForeArmTwist1', 'ForeArmTwist2', 'ForeArmTwist3'): M[l + n] = B
        # mão: afim que melhor leva o punho e os nós dos dedos aos do Jorge; dedos um pouco mais juntos do que os ossos dele (o lado não muda a dobra)
        f, p, t = (uni(FJ[s][n]) for n in ('frente', 'palma', 'lado')); t = uni(t - f * (t @ f)); no = {d: BJ['zx_dedo%d0_%s' % (i, s)][:3].copy() for d, i in DEDOS}; ce = np.mean([no[d] @ t for d, _ in DEDOS]); desl = {d: t * (ce - no[d] @ t) * .20 for d, _ in DEDOS}
        X = [k('Hand')] + [k('Hand' + d + '1') for d, _ in DEDOS] + [k('HandThumb1')]; Y = [pun] + [no[d] + desl[d] for d, _ in DEDOS] + [BJ['zx_polegar0_' + s][:3]]; X, Y = np.array(X), np.array(Y)
        nk = uni(np.cross(X[4] - X[0], X[1] - X[0]) * sg); mk = X[1:5].mean(0); nj = uni(np.cross(Y[4] - Y[0], Y[1] - Y[0]) * sg); mj = Y[1:5].mean(0); h = .03
        X = np.r_[X, [mk + nk * h, mk - nk * h, X[0] + nk * h, X[0] - nk * h]]; Y = np.r_[Y, [mj + nj * h * 1.18, mj - nj * h * 1.18, Y[0] + nj * h * 1.18, Y[0] - nj * h * 1.18]]; w = np.array((2, 1, 1, 1, 1, .6, 1, 1, 1, 1.))[:, None]
        M[l + 'Hand'] = np.linalg.lstsq(np.c_[X, np.ones(len(X))] * w, Y * w, rcond=None)[0].T; lat = X[1] - X[4]
        for d, i in DEDOS:
            for j in range(3):
                b = BJ['zx_dedo%d%d_%s' % (i, j, s)]; G = segmento(k('Hand%s%d' % (d, j + 1)), k('Hand%s%d' % (d, j + 2)), b[:3] + desl[d], b[3:] + desl[d], 1.20, 1.20, ref=lat, REF=-t); M[l + 'Hand%s%d' % (d, j + 1)] = G
        for j in range(3): b = BJ['zx_polegar%d_%s' % (j, s)]; M[l + 'HandThumb%d' % (j + 1)] = segmento(k('HandThumb%d' % (j + 1)), k('HandThumb%d' % (j + 2)), b[:3], b[3:], 1.16, 1.16, ref=nk, REF=nj)
        C = segmento(k('UpLeg'), k('Leg'), qd, jo, 1.22, 1.20); D = segmento(k('Leg'), k('Foot'), jo, to, 1.18, 1.16)
        for n in ('UpLeg', 'UpLegTwist0', 'UpLegTwist1', 'UpLegTwist2'): M[l + n] = C
        for n in ('Leg', 'LegTwist1', 'LegTwist2'): M[l + n] = D
        # pé: gira para fora em volta do tornozelo e cresce por igual, com a sola no chão
        g = np.radians(12.) * sg; R = np.array(((np.cos(g), -np.sin(g), 0), (np.sin(g), np.cos(g), 0), (0, 0, 1))) @ np.diag((1.17, 1.13, to[2] / k('Foot')[2])); PE = np.c_[R, np.array((to[0], to[1], 0)) - R @ np.array((*k('Foot')[:2], 0))]
        for n in BK:
            if n == l + 'Foot' or n.startswith(l + 'Toe'): M[n] = PE
        meio = lambda a, b: (M[a] + M[b]) / 2
        M[l + 'ElbowHalf'] = meio(l + 'Arm', l + 'ForeArm'); M[l + 'WristHalf'] = meio(l + 'ForeArm', l + 'Hand'); M[l + 'KneeHalf'] = meio(l + 'UpLeg', l + 'Leg'); M[l + 'AnkleHalf'] = meio(l + 'Leg', l + 'Foot')
        for d in ('Pinky', 'Ring', 'Middle', 'Index', 'Thumb'): M[l + 'Hand' + d + '1Half'] = meio(l + 'Hand', l + 'Hand' + d + '1'); M[l + 'Hand' + d + '2Half'] = meio(l + 'Hand' + d + '1', l + 'Hand' + d + '2'); M[l + 'Hand' + d + '3Half'] = meio(l + 'Hand' + d + '2', l + 'Hand' + d + '3')
    return M


def leva(K, BK, BJ, FJ):
    """K: dados do Kaya (P, F, W, G). Devolve as posições no tamanho do Jorge."""
    P, F, W, G = K['P'], K['F'], K['W'], K['G']; n = len(P); M = mapas(BK, BJ, FJ); T = tronco(P); Q = np.zeros_like(P); tot = np.zeros(n)
    for j, g in enumerate(G):
        w = W[:, j].astype(float); u = w > 1e-5
        if not u.any(): continue
        x = T[u]
        if g in M: x = P[u] @ M[g][:, :3].T + M[g][:, 3]
        elif g[-12:] == 'ShoulderHalf' or g[-7:] == 'HipHalf': l = 'Left' if g.startswith('Left') else 'Right'; m = M[l + ('Arm' if 'Shoulder' in g else 'UpLeg')]; x = (x + P[u] @ m[:, :3].T + m[:, 3]) / 2
        Q[u] += x * w[u, None]; tot[u] += w[u]
    Q /= tot[:, None]; E = vizinhos(F, n); D = Q - P; z = P[:, 2]; rijo = W[:, [i for i, g in enumerate(G) if 'Toe' in g or 'Hand' in g and g[-1] in '123' and not g.endswith('1') or g.endswith(('2Half', '3Half')) or 'Hand' in g and g.endswith('1') and 'Thumb' not in g]].sum(1); mole = np.clip(1 - rijo * 1.5, 0, 1); return P + alisa(D, E, n, 90, .5, mole), E


# ------------------------------------------------------------------------------------------------ pesos
def nomes_jorge(G):
    """De cada osso do Kaya, o(s) do Jorge que fazem o mesmo papel."""
    D = dict(Hips='Hips', Spine='Spine02', Spine1='Spine01', Spine2='Spine', Neck='neck', Head='Head')
    for l, s, _ in ING:
        D.update({l + a: b for a, b in (('Shoulder', l + 'Shoulder'), ('ShoulderHalf', 'zx_ombro_' + s), ('Arm', 'zx_braco0_' + s), ('ArmTwist0', 'zx_braco0_' + s), ('ArmTwist1', 'zx_braco1_' + s), ('ArmTwist2', 'zx_braco2_' + s), ('ElbowHalf', 'zx_cotovelo_' + s),
                                        ('ForeArm', 'zx_ante0_' + s), ('ForeArmTwist1', 'zx_ante0_' + s), ('ForeArmTwist2', 'zx_ante1_' + s), ('ForeArmTwist3', 'zx_ante2_' + s), ('WristHalf', 'zx_punho_' + s), ('Hand', l + 'Hand'),
                                        ('HipHalf', 'zx_quadril_' + s), ('KneeHalf', 'zx_joelho_' + s), ('AnkleHalf', 'zx_tornozelo_' + s), ('Foot', l + 'Foot'))})
        for a in ('UpLeg', 'UpLegTwist0', 'UpLegTwist1', 'UpLegTwist2'): D[l + a] = l + 'UpLeg'
        for a in ('Leg', 'LegTwist1', 'LegTwist2'): D[l + a] = l + 'Leg'
        for d, i in DEDOS:
            for j in range(3): D[l + 'Hand%s%d' % (d, j + 1)] = 'zx_dedo%d%d_%s' % (i, j, s)
        for j in range(3): D[l + 'HandThumb%d' % (j + 1)] = 'zx_polegar%d_%s' % (j, s)
    X = {}
    for g in G:
        if g in D: X[g] = ((D[g], 1.),)
        elif 'Toe' in g: X[g] = (('LeftToeBase' if g.startswith('Left') else 'RightToeBase', 1.),)
        elif g.endswith('1Half') and 'Hand' in g: l = 'Left' if g[0] == 'L' else 'Right'; X[g] = ((l + 'Hand', .5), (D[g[:-4]], .5))
        elif g.endswith('Half') and 'Hand' in g: X[g] = ((D[g[:-5] + str(int(g[-5]) - 1)], .5), (D[g[:-4]], .5))
        else: X[g] = (('Head', 1.),)
    return X


def pesos(K, nj):
    W = np.zeros((len(K['P']), len(nj))); X = nomes_jorge(K['G'])
    for j, g in enumerate(K['G']):
        for o, f in X[g]: W[:, nj.index(o)] += K['W'][:, j] * f
    return W / W.sum(1, keepdims=True)
