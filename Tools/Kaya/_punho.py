"""Procura a pose do polegar no punho fechado e quanto dela cabe a cada dobra da mão (protótipo do que o jogo faz)."""
import bpy, sys, math, json
import numpy as np
from mathutils import Vector
sys.path.insert(0, r'D:\19 - Zeldexile\Tools\Kaya')
from kaya_util import *

bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k53.blend')
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
corpo = bpy.data.objects['Kaya_Corpo']
print('PUNHO mundo da armadura', [round(v, 4) for r in arm.matrix_world for v in r])
DEDOS4 = ('Index', 'Middle', 'Ring', 'Pinky')
SHARE = (0.85, 1.1, 0.75)
RELAX = {'Index': -5.0, 'Middle': 0.0, 'Ring': 4.0, 'Pinky': 8.0}


def un(v):
    v = np.asarray(v, dtype=float); return v / max(np.linalg.norm(v), 1e-12)


def rot(eixo, graus):
    e = un(eixo); a = math.radians(graus)
    K = np.array([[0, -e[2], e[1]], [e[2], 0, -e[0]], [-e[1], e[0], 0]])
    return np.eye(3) + math.sin(a) * K + (1 - math.cos(a)) * (K @ K)


def P(n):
    return np.array(arm.data.bones[n].head_local)


def seg_seg(p1, q1, p2, q2):
    d1 = q1 - p1; d2 = q2 - p2; r = p1 - p2
    a = d1 @ d1; e = d2 @ d2; f = d2 @ r
    if a < 1e-12 and e < 1e-12: return np.linalg.norm(r)
    if a < 1e-12: s = 0.0; t = np.clip(f / e, 0, 1)
    else:
        c = d1 @ r
        if e < 1e-12: t = 0.0; s = np.clip(-c / a, 0, 1)
        else:
            b = d1 @ d2; den = a * e - b * b
            s = np.clip((b * f - c * e) / den, 0, 1) if den > 1e-12 else 0.0
            t = (b * s + f) / e
            if t < 0: t = 0.0; s = np.clip(-c / a, 0, 1)
            elif t > 1: t = 1.0; s = np.clip((b - c) / a, 0, 1)
    return np.linalg.norm(p1 + d1 * s - (p2 + d2 * t))


def pt_seg(p, a, b):
    d = b - a; t = np.clip((p - a) @ d / max(d @ d, 1e-12), 0, 1)
    return np.linalg.norm(p - (a + d * t))


class Mao:
    def __init__(self, lado):
        self.lado = lado
        self.w = P(lado + 'Hand')
        k = [P('%sHand%s1' % (lado, d)) for d in DEDOS4]
        tip = P(lado + 'HandThumb4')
        palm = un(np.cross(k[0] - self.w, k[3] - self.w))
        if (tip - self.w) @ palm < 0: palm = -palm
        mid = sum(k) / 4 - self.w
        along = un(mid - palm * (mid @ palm))
        across = np.cross(palm, along)
        if (k[0] - k[3]) @ across < 0: across = -across
        self.x, self.y, self.z = across, along, palm
        self.mirror = -1.0 if np.cross(across, along) @ palm < 0 else 1.0
        self.dedos = {}
        for d in DEDOS4:
            j = [P('%sHand%s%d' % (lado, d, i)) for i in (1, 2, 3, 4)]
            al = j[3] - j[1]; al = al - palm * (al @ palm)
            ax = un(np.cross(al, palm))
            if (rot(ax, 30) @ al) @ palm < al @ palm: ax = -ax
            self.dedos[d] = (j, ax)
        self.t = [P('%sHandThumb%d' % (lado, i)) for i in (1, 2, 3, 4)]
        self.raio = {}
        self._raios()

    def mundo(self, u):
        return un(self.mirror * (u[0] * self.x + u[1] * self.y + u[2] * self.z))

    def local(self, A):
        return self.mirror * np.array([A @ self.x, A @ self.y, A @ self.z])

    def _raios(self):
        me = corpo.data
        nomes = {g.index: g.name for g in corpo.vertex_groups}
        por = {}
        for v in me.vertices:
            if not v.groups: continue
            g = max(v.groups, key=lambda t: t.weight)
            n = nomes[g.group]
            if n.startswith(self.lado + 'Hand') and len(n) > len(self.lado + 'Hand'):
                por.setdefault(n, []).append(np.array(v.co))
        for n, pts in por.items():
            b = arm.data.bones[n]
            a = np.array(b.head_local); c = np.array(b.tail_local)
            self.raio[n] = float(np.median([pt_seg(p, a, c) for p in pts]))

    def r(self, dedo, i):
        return self.raio.get('%sHand%s%d' % (self.lado, dedo, i), 0.008)

    def dedo(self, d, fold):
        j, ax = self.dedos[d]
        ease = np.clip(fold / 22.0, 0, 1) * np.clip((56.0 - fold) / 30.0, 0, 1)
        bend = fold + RELAX[d] * ease
        p = [j[0]]; tot = 0.0; R = []
        for i in range(3):
            tot += bend * SHARE[i]
            Ri = rot(ax, tot); R.append(Ri)
            p.append(p[-1] + Ri @ (j[i + 1] - j[i]))
        return p, R, [bend * s for s in SHARE], ax

    def polegar(self, u1, u2, ang, s=1.0):
        A1 = self.mundo(u1); A2 = self.mundo(u2)
        R1 = rot(A1, s * ang[0]); R2 = R1 @ rot(A2, s * ang[1]); R3 = R2 @ rot(A2, s * ang[2])
        t = self.t
        p2 = t[0] + R1 @ (t[1] - t[0]); p3 = p2 + R2 @ (t[2] - t[1]); p4 = p3 + R3 @ (t[3] - t[2])
        return [t[0], p2, p3, p4], (A1, R1 @ A2)

    def fura(self, tp, fold, folga=0.88):
        """Quanto o polegar entra nos outros dedos (m, soma dos excessos)."""
        tot = 0.0
        for d in DEDOS4:
            p, _, _, _ = self.dedo(d, fold)
            for i in range(3):
                for k in (1, 2):
                    lim = (self.r(d, i + 1) + self.r('Thumb', k + 1)) * folga
                    dist = seg_seg(tp[k], tp[k + 1], p[i], p[i + 1])
                    if dist < lim: tot += lim - dist
        return tot


def vec(th, ph):
    return np.array([math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th)])


def custo(m, x, ver=False):
    u1 = vec(x[0], x[1]); u2 = vec(x[3], x[4]); ang = (x[2], x[5], x[6])
    tp, _ = m.polegar(u1, u2, ang)
    pi, Ri, _, _ = m.dedo('Index', 95.0); pm, Rm, _, _ = m.dedo('Middle', 95.0)
    di = Ri[1] @ (-m.z); dm = Rm[1] @ (-m.z)
    oi = di * (m.r('Index', 2) + m.r('Thumb', 3)); om = dm * (m.r('Middle', 2) + m.r('Thumb', 3))
    c3 = pt_seg(tp[2], pi[1] + oi, pi[2] + oi) + 0.25 * np.linalg.norm(tp[2] - (0.5 * (pi[1] + pi[2]) + oi))
    c4 = pt_seg(tp[3], pm[1] + om, pm[2] + om) + 0.25 * np.linalg.norm(tp[3] - (0.5 * (pm[1] + pm[2]) + om))
    f = m.fura(tp, 95.0)
    lim = max(0, x[2] - 55) + max(0, x[5] - 55) + max(0, x[6] - 80) + max(0, -x[2]) + max(0, -x[5]) + max(0, -x[6])
    if ver:
        print('PUNHO   alvo T3 %.1f mm, alvo T4 %.1f mm, entra %.2f mm' % (c3 * 1000, c4 * 1000, f * 1000))
    return c3 ** 2 + c4 ** 2 + 40.0 * f ** 2 + 1e-5 * lim ** 2 + 2e-9 * (x[2] ** 2 + x[5] ** 2 + x[6] ** 2)


def procura(m, voltas=14, passos=900):
    rng = np.random.default_rng(7)
    melhor = None
    for v in range(voltas):
        x = np.array([rng.uniform(0, math.pi), rng.uniform(-math.pi, math.pi), rng.uniform(10, 50),
                      rng.uniform(0, math.pi), rng.uniform(-math.pi, math.pi), rng.uniform(10, 50), rng.uniform(10, 70)])
        c = custo(m, x)
        esc = np.array([0.5, 0.5, 12, 0.5, 0.5, 12, 12])
        for i in range(passos):
            k = 1.0 - 0.97 * i / passos
            y = x + rng.normal(size=7) * esc * k
            cy = custo(m, y)
            if cy < c: x, c = y, cy
        if melhor is None or c < melhor[1]: melhor = (x, c)
    return melhor


E = Mao('Left'); D = Mao('Right')
print('PUNHO raios E', {k[8:]: round(v * 1000, 1) for k, v in sorted(E.raio.items())})
print('PUNHO falanges do polegar (mm)', [round(float(np.linalg.norm(E.t[i + 1] - E.t[i])) * 1000, 1) for i in range(3)],
      'entre nós do indicador e do médio', round(float(np.linalg.norm(E.dedos['Index'][0][0] - E.dedos['Middle'][0][0])) * 1000, 1))
x, c = procura(E)
u1 = vec(x[0], x[1]); u2 = vec(x[3], x[4]); ang = [float(x[2]), float(x[5]), float(x[6])]
print('PUNHO eixo1', np.round(u1, 4).tolist(), 'eixo2', np.round(u2, 4).tolist(), 'angulos', np.round(ang, 1).tolist(), 'custo', c)
custo(E, x, True)
# a mesma pose na mão direita
tpD, _ = D.polegar(u1, u2, ang)
print('PUNHO direita entra %.2f mm' % (D.fura(tpD, 95.0) * 1000))

# quanto da pose cabe a cada dobra: grade (dobra, parte) e o caminho que nunca volta atrás
FOLDS = [5.0 * i for i in range(20)]
PARTES = [i / 20.0 for i in range(21)]
G = np.zeros((20, 21))
for a, f in enumerate(FOLDS):
    for b, s in enumerate(PARTES):
        G[a, b] = max(E.fura(E.polegar(u1, u2, ang, s)[0], f), D.fura(D.polegar(u1, u2, ang, s)[0], f))
for a, f in enumerate(FOLDS):
    print('PUNHO grade %2d' % f, ' '.join('%4.1f' % (v * 1000) for v in G[a]))
quer = [f / 95.0 for f in FOLDS]
INF = 1e9
C = np.full((20, 21), INF); de = np.zeros((20, 21), dtype=int)
C[0, 0] = 0.0
for a in range(1, 20):
    for b in range(21):
        if a == 19 and b != 20: continue
        ant = C[a - 1, :b + 1]
        k = int(np.argmin(ant + 0.02 * (b - np.arange(b + 1)) ** 2))
        C[a, b] = ant[k] + 0.02 * (b - k) ** 2 + 4000.0 * G[a, b] ** 2 * 1e3 + 0.6 * (PARTES[b] - quer[a]) ** 2
        de[a, b] = k
b = 20; cam = [20]
for a in range(19, 0, -1):
    b = de[a, b]; cam.append(b)
cam = cam[::-1]
prog = [PARTES[b] for b in cam]
print('PUNHO progresso', prog)
print('PUNHO entra no caminho (mm)', [round(G[a, cam[a]] * 1000, 2) for a in range(20)])
json.dump({'eixo1': u1.tolist(), 'eixo2': u2.tolist(), 'angulos': ang, 'progresso': prog},
          open(r'D:\19 - Zeldexile\Builds\kaya\_punho.json', 'w'), indent=1)


def poe(m, fold, s):
    for d in DEDOS4:
        _, _, graus, ax = m.dedo(d, fold)
        for i in range(3):
            gira_osso(arm, '%sHand%s%d' % (m.lado, d, i + 1), ax, graus[i])
    A1 = m.mundo(u1); A2 = m.mundo(u2)
    gira_osso(arm, m.lado + 'HandThumb1', A1, s * ang[0])
    e2 = rot(A1, s * ang[0]) @ A2
    gira_osso(arm, m.lado + 'HandThumb2', e2, s * ang[1])
    gira_osso(arm, m.lado + 'HandThumb3', e2, s * ang[2])


for nome, fold in (('95', 95.0), ('75', 75.0), ('55', 55.0), ('30', 30.0)):
    s = prog[int(fold / 5)] if fold < 95 else 1.0
    solta_pose(arm)
    for m in (E, D): poe(m, fold, s)
    for m in (E, D):
        c0 = m.w + m.y * 0.075 + m.z * 0.02
        for v, dv in (('palma', m.z), ('polegar', m.x), ('frente', m.y), ('3-4', un(m.z + m.x + m.y * 0.6)), ('dorso', un(-m.z + m.x * 0.5))):
            foto('_punho_%s_%s_%s' % (m.lado[0], nome, v), tuple(c0 + dv * 0.6), tuple(c0), 0.2, res=(520, 520), modo='forma', so=[corpo])
solta_pose(arm)
print('PUNHO pronto')
