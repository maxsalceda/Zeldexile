"""O campo que leva qualquer coisa vestida no Kaya (na pose de costura) para o corpo da Anahí.

p -> soma dos ossos (partes, com os pesos do próprio objeto) + o deslocamento que a pele em volta sofreu ao assentar no Meshy (a10)
e ao ganhar os traços femininos (a12, que é de onde o campo lê).
"""
import json, os
import numpy as np
ALTO = 1.668
MAO, PE = 0.905, 0.925            # tamanho da mão e do pé contra os do Kaya
norm = lambda v: v / max(np.linalg.norm(v), 1e-12)
DEDOS = ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky')
# alturas que se correspondem no tronco e na cabeça (Kaya -> ela), medidas nas seções dos dois
ZK = np.array([0, .8154, .8805, 1.0140, 1.1150, 1.2300, 1.3050, 1.3674, 1.4161, 1.4847, 1.5064, 1.7079])
ZA = np.array([0, .8021, .8620, .9750, 1.0800, 1.1950, 1.2740, 1.3140, 1.3660, 1.4330, 1.4540, ALTO])
def liso(x, xp, fp):
    """interpolação cúbica sem ultrapassar os pontos (Fritsch-Carlson): sem quina nos marcos, que apareceria na roupa"""
    xp = np.asarray(xp, float); fp = np.asarray(fp, float); h = np.diff(xp); d = np.diff(fp) / h; m = np.empty_like(fp); m[0], m[-1] = d[0], d[-1]
    w1, w2 = 2 * h[1:] + h[:-1], h[1:] + 2 * h[:-1]; igual = d[:-1] * d[1:] > 0
    with np.errstate(divide='ignore', invalid='ignore'): m[1:-1] = np.where(igual, (w1 + w2) / (w1 / d[:-1] + w2 / d[1:]), 0)
    x = np.asarray(x, float); i = np.clip(np.searchsorted(xp, x) - 1, 0, len(h) - 1); t = (x - xp[i]) / h[i]; fora = (x < xp[0]) | (x > xp[-1])
    y = (2 * t ** 3 - 3 * t ** 2 + 1) * fp[i] + (t ** 3 - 2 * t ** 2 + t) * h[i] * m[i] + (-2 * t ** 3 + 3 * t ** 2) * fp[i + 1] + (t ** 3 - t ** 2) * h[i] * m[i + 1]
    return np.where(fora, np.where(x < xp[0], fp[0], fp[-1] + (x - xp[-1])), y)
def alt(z): return liso(z, ZK, ZA)
def tronco(P):
    """tronco e cabeça: altura por marcos, largura e fundo pela razão entre as seções"""
    z = P[:, 2]; za = alt(z)
    zs = np.array([.80, .84, .90, .96, 1.02, 1.08, 1.115, 1.17, 1.23, 1.29, 1.35, 1.40, 1.45, 1.4847, 1.55, 1.62, 1.70])
    sx = np.array([1.13, 1.13, 1.10, 1.06, .97, .86, .83, .87, .86, .83, .84, .84, .96, 1.0, 1.05, 1.04, 1.02])
    yk = np.array([-.005, -.005, -.005, -.012, -.030, -.030, -.030, -.026, -.015, -.003, .012, .025, .025, -.02, -.012, -.006, -.006])
    ya = np.array([.002, .002, .002, -.003, -.024, -.030, -.031, -.030, -.026, -.010, .008, .018, .000, -.02, -.024, -.020, -.014])
    sy = np.array([1.0, 1.0, 1.02, 1.0, .95, .92, .94, 1.05, 1.05, .92, .85, .86, 1.0, 1.0, 1.05, 1.05, 1.02])
    f = lambda a: liso(np.clip(z, zs[0], zs[-1]), zs, a)
    return np.stack([P[:, 0] * f(sx), f(ya) + (P[:, 1] - f(yk)) * f(sy), za], 1)

NUC = {'Hips'} | {L + b for L in ('Left', 'Right') for b in ('Arm', 'ForeArm', 'Hand', 'UpLeg', 'Leg', 'Foot')}


def escala(P, a, b, a2, b2, r):
    """leva o membro a->b para a2->b2 (mesma direção), encolhendo o raio"""
    d = norm(b - a); v = P - a; t = v @ d
    return a2 + np.outer(t * np.linalg.norm(b2 - a2) / np.linalg.norm(b - a), norm(b2 - a2)) + (v - np.outer(t, d)) * r


def mao(P, L, JK, JA, W=None, ik=None):
    """a mão do Kaya em escala, com os dedos mais finos (cada ponto se aproxima do eixo da própria falange) quando há pesos"""
    Y = P
    if W is not None:
        acum = np.zeros_like(P)
        for d in DEDOS:
            for i in (1, 2, 3):
                b0, b1 = L + 'Hand%s%d' % (d, i), L + 'Hand%s%d' % (d, i + 1); c = [ik[g] for g in (b0, b0 + 'Half') if g in ik]
                if not c: continue
                w = W[:, c].sum(1); u = norm(JK[b1] - JK[b0]); v = P - JK[b0]; acum += w[:, None] * (JK[b0] + np.outer(v @ u, u) - P)
        Y = P + acum * .10
    return JA[L + 'Hand'] + (Y - JK[L + 'Hand']) * MAO


def pe(P, L, JK, JA):
    a, a2 = JK[L + 'Foot'].copy(), JA[L + 'Foot'].copy(); a[2] = a2[2] = 0
    return a2 + (P - a) * np.array([PE * .97, PE, PE])


def partes(P, JK, JA, W=None, ik=None):
    o = {'Hips': tronco(P)}
    for L in ('Left', 'Right'):
        j = lambda b: (JK[L + b[0]], JK[L + b[1]], JA[L + b[0]], JA[L + b[1]])
        o[L + 'Arm'] = escala(P, *j(('Arm', 'ForeArm')), .87)
        o[L + 'ForeArm'] = escala(P, *j(('ForeArm', 'Hand')), .88)
        o[L + 'UpLeg'] = escala(P, *j(('UpLeg', 'Leg')), 1.03)
        o[L + 'Leg'] = escala(P, *j(('Leg', 'Foot')), .95)
        o[L + 'Hand'] = mao(P, L, JK, JA, W, ik)
        o[L + 'Foot'] = pe(P, L, JK, JA)
    return o


class Campo:
    def __init__(self, pasta, kaya):
        from mathutils.kdtree import KDTree
        from mathutils import Vector
        z = np.load(pasta + '/a12.npz'); self.XK, self.X = z['P_kaya'], z['X']; self.d = self.X - z['Y0b']; self.F = z['F']
        rig = json.load(open(kaya + '/k52_rig.json')); self.JK = {a: np.array(b) for a, b in rig['juntas'].items()}; self.pais = rig['pais']; self.quadros = rig['quadros']
        self.JA = {a: np.array(b) for a, b in json.loads(str(z['JA'])).items()}
        self.V = Vector; self.kd = KDTree(len(self.XK)); [self.kd.insert(Vector(p), i) for i, p in enumerate(self.XK)]; self.kd.balance()
        self.fam = None

    def raiz(self, g):
        while g is not None:
            if g in NUC: return g
            g = self.pais.get(g)
        return 'Hips'

    def familias(self, W, nomes):
        o = {}
        for i, g in enumerate(nomes): o.setdefault(self.raiz(g), np.zeros(len(W))); o[self.raiz(g)] = o[self.raiz(g)] + W[:, i]
        return o

    def ossos(self, P, fam, W=None, nomes=None):
        """só a parte dos ossos (sem o deslocamento da pele)"""
        ik = {g: i for i, g in enumerate(nomes)} if nomes is not None else None
        p = partes(P, self.JK, self.JA, W, ik); s = sum(fam.values()); Y = np.zeros_like(P)
        for b, w in fam.items(): Y += (w / s)[:, None] * p[b]
        return Y

    def pele(self, P, fam, famK, largura=.018, quantos=40):
        """deslocamento médio da pele em volta de cada ponto, só da mesma parte do corpo"""
        D = np.zeros_like(P); nm = list(famK); A = np.stack([famK[b] for b in nm], 1); B = np.stack([fam.get(b, np.zeros(len(P))) for b in nm], 1); B = B / np.maximum(B.sum(1), 1e-9)[:, None]
        for i, p in enumerate(P):
            v = self.kd.find_n(self.V(p), quantos); idx = [a[1] for a in v]; r = np.array([a[2] for a in v])
            w = np.exp(-((r - r[0]) / largura) ** 2) * (np.minimum(A[idx], B[i]).sum(1) ** 2 + 1e-4)
            D[i] = (w[:, None] * self.d[idx]).sum(0) / w.sum()
        return D

    def juntas(self, pesosK, nomesK):
        """as juntas dela: membros por conta, tronco e encaixes pelo campo"""
        J = {}; fk = self.familias(pesosK, nomesK)
        for g, p in self.JK.items():
            if g in self.JA: J[g] = self.JA[g].copy(); continue
            r = self.raiz(g); P = p[None]; q = partes(P, self.JK, self.JA)[r][0]
            if g.startswith('Encaixe') and r not in ('LeftHand', 'RightHand', 'LeftFoot', 'RightFoot'):
                q = q + self.pele(P, {r: np.ones(1)}, fk)[0]
            J[g] = q
        J['Hips'][:2] = 0
        for g in ('Spine', 'Spine1', 'Spine2', 'Neck', 'Head', 'HeadTop_End'): J[g][0] = 0
        return J
