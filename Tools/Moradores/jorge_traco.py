"""A cabeça do Jorge no traço do jogo, pela arte que o dono mandou em 26/12/2026 (Art/Referencias/jorge-rosto-2026-12-26.png).
O corpo, a armadura e as proporções do rosto são os da Meshy. Aqui a pele da cabeça vira uma superfície só, medida nele e igual dos dois
lados; orelhas e cabelo são esculpidos de novo e a pintura sai da própria arte, em formas recortadas. Usado por mor_corpo.py.

A pintura leva só o que não depende da luz. O recorte da sombra (marrom) e o da luz de lado (dourado) saem em jorge_luz.png, como distância
até a borda, e Villager.shader os vira para o lado de onde vem a luz.
Medidas em mm a partir do meio dos olhos: u para a esquerda da pessoa, v para cima, y para trás."""
import os
import numpy as np
from mor_face import Mapa, borra, borra_so, suave, le_img
from feicoes import base as b
from mor_face_pinta import curva

RAIZ = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
ARTE = os.path.join(RAIZ, 'Art', 'Referencias', 'jorge-rosto-2026-12-26.png')
MM, X0, Y0 = .2422, 640., 651.          # da arte para o rosto: mm por pixel, meio do rosto e altura dos olhos
# entram em mor_rosto_vivo.G: o olho puxado da arte (o canto de fora alto, o de dentro baixo) e a boca reta de cantos caídos
OLHOS = dict(o=((288.4, 347), (533.6, 347)), hw=54.5, hh=16.3, r=25., iris=(.36, .66, .70), area=(80, 40), cil=(.44, .0), testa=300, risco=0., branco=(.86, .83, .76), alto=.052, simetrico=True,
             forma=(.83, .75, .90, 1.28, -.35), boca=(311, 511, (563.9, 557.2, 555.6, 557.8, 555.6, 557.2, 563.9)), queixo=742)
PELE, SOMBRA, OURO = [np.array(c) / 255. for c in ((200, 131, 79), (119, 75, 62), (246, 189, 110))]
FADE, BARBA, ESCURO, MEIO, CLARO = [np.array(c) / 255. for c in ((124, 82, 57), (105, 71, 53), (37, 29, 24), (71, 48, 36), (109, 69, 48))]
LADO = 2048
CV, CY = -55., -22.                     # centro das direções
RAMPA = (1716, 1456, 300)               # paleta do cabelo: x, y, lado


def _dir(L): x, y, z = L[:, 0], -(L[:, 2] - CY), L[:, 1] - CV; h = np.hypot(x, y); return np.degrees(np.arctan2(x, y)), np.degrees(np.arctan2(z, h)), np.hypot(h, z)
def _volta(az, el, r): a, e = np.radians(az), np.radians(el); return np.stack([r * np.cos(e) * np.sin(a), r * np.sin(e) + CV, CY - r * np.cos(e) * np.cos(a)], 1)
def _orelha(L): Y, Z = L[:, 2] / 10, L[:, 1] / 10 + 1.9; u, v = (Y + .1) * .454 + Z * .891, (Y + .1) * .891 - Z * .454; return np.where(np.abs(L[:, 0]) > 55, np.hypot(u / 3.75, v / 2.35), 9.)
def _traco(L): u, v, y = L.T; return (y < -60) & ((np.hypot(u / 27, (v + 22) / 42) < 1) | (np.hypot(u / 40, (v + 70) / 20) < 1) | (np.hypot((np.abs(u) - 39) / 26, (v - 2) / 17) < 1))


# ================================================================================================ o que sai da malha de antes
def separa(L, F, cor):
    """Faces do cabelo, do olho solto e da pele da cabeça (até dentro da gola)."""
    n = len(L); r = np.arange(n); e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    while True:
        m = r.copy(); np.minimum.at(m, e[:, 0], r[e[:, 1]]); np.minimum.at(m, e[:, 1], r[e[:, 0]]); m = m[m]
        if (m == r).all(): break
        r = m
    c = L[F].mean(1); ped = r[F[:, 0]]; cabelo = np.zeros(len(F), bool); olho = cabelo.copy()
    for k in np.unique(ped):
        f = ped == k; v = L[r == k]
        if v[:, 1].min() > 30: cabelo |= f
        elif f.sum() < 300 and v[:, 1].min() > -40 and v[:, 1].max() < 40 and np.abs(v[:, 0]).max() < 70: olho |= f
    frio = (cor[:, 2] > .95 * cor[:, 0]) & (cor.sum(1) > .55)
    pode = ~cabelo & ~olho & ~(frio & (c[:, 1] < -85)) & (c[:, 1] > -172) & ((np.hypot(c[:, 0], c[:, 2] + 6) < np.where(c[:, 1] < -100, 92, 140)) | (np.abs(c[:, 0]) < 66) & (c[:, 2] < -30) & (c[:, 1] > -145))
    viz = {}
    for i, f in enumerate(F.tolist()):
        for a, d in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])): viz.setdefault((min(a, d), max(a, d)), []).append(i)
    lig = [[] for _ in F]
    for q in viz.values():
        if len(q) == 2: lig[q[0]].append(q[1]); lig[q[1]].append(q[0])
    ini = int(np.argmin(np.abs(c[:, 0]) + np.abs(c[:, 1] + 30) + (c[:, 2] - c[:, 2].min()) * .5 + 1e3 * ~pode)); pele = np.zeros(len(F), bool); pele[ini] = True; pil = [ini]
    while pil:
        for j in lig[pil.pop()]:
            if pode[j] and not pele[j]: pele[j] = True; pil.append(j)
    return cabelo, olho, pele


# ================================================================================================ pele
class Pele:
    def __init__(self, L, F, ros):
        """A cabeça como distância ao centro em cada direção, espelhada, sem orelhas nem traços; e o relevo da frente em meio milímetro."""
        self.ros = ros; az, el, r = _dir(L); A, E, R = az[F], el[F], r[F]; k = np.ptp(A, axis=1) < 60; M = self.M = Mapa(1., -180, 180, -88, 88)
        Y, _ = M.risca(np.stack([A[k], E[k], -R[k]], 2), np.zeros((k.sum(), 3, 1))); G = _volta(M.u.ravel(), M.v.ravel(), np.where(np.isfinite(Y), -Y, 100).ravel()); q = lambda a: a.reshape(Y.shape)
        ok = np.isfinite(Y) & (q(_orelha(G)) > 1.75) & (q(G[:, 1]) < 64) & ~q(_traco(G)); S = np.where(ok, -np.where(np.isfinite(Y), Y, 0), 0); o2 = ok | ok[:, ::-1]; S = np.where(ok & ok[:, ::-1], .5 * (S + S[:, ::-1]), np.where(ok, S, S[:, ::-1]))
        C = 0
        for i in range(4):
            x1, w1 = borra_so((S - C) * o2, o2 * 1., 3.6); x2, _ = borra_so((S - C) * o2, o2 * 1., 13.); t = suave(.05, .4, w1); C = C + x1 * t + x2 * (1 - t)
        C = .5 * (C + C[:, ::-1])
        # largura da cabeça medida na arte: onde ficava a orelha a média inchava
        for _ in range(3):
            X = _volta(M.u.ravel(), M.v.ravel(), C.ravel()); lim = np.interp(X[:, 1], (-165, -130, -112, -95, -75, -50, -20, 10, 36, 60), (64, 64, 66, 70, 74, 77, 81, 85.5, 86.5, 86)); C = borra(C * np.minimum(1, lim / np.maximum(np.abs(X[:, 0]), 1)).reshape(C.shape), 1.5)
        # a nuca desce reta para dentro da gola: ali não há pele medida
        el = np.radians(M.v[:, 0]); alt_ = C * np.sin(el)[:, None] + CV; hz = C * np.cos(el)[:, None]; i = np.argmin(np.abs(alt_ + 88), 0); h0 = hz[i, np.arange(C.shape[1])] - 1; reto = h0 / np.maximum(np.cos(el), .2)[:, None]; k = suave(92, 122, np.abs(M.u)) * suave(-86, -96, CV + h0 * np.tan(el)[:, None]); C = C * (1 - k) + reto * k
        self.C = C; self.relevo(L, F)

    def casca(self, az, el): return _volta(az, el, self.M.le(self.C, (np.asarray(az) + 180) % 360 - 180, el))

    def relevo(self, L, F):
        from mor_face import boca_mm
        ros = self.ros; N = self.N = Mapa(.5, -90, 90, -150, 90); u, v = N.u, N.v; a, e = np.meshgrid(np.arange(-100, 100.1, 2), np.arange(-86, 80.1, 2)); X = self.casca(a.ravel(), e.ravel()); n = a.shape[1]; i = (np.arange(a.shape[0] - 1)[:, None] * n + np.arange(n - 1)).ravel()
        Y, _ = N.risca(X[np.concatenate([np.stack([i, i + 1, i + n], 1), np.stack([i + 1, i + n + 1, i + n], 1)])], np.zeros((2 * len(i), 3, 1))); ok = np.isfinite(Y); f, _ = borra_so(np.where(ok, Y, 0), ok * 1., 3 / .5); liso = np.where(ok, Y, f)
        nf = np.cross(L[F[:, 1]] - L[F[:, 0]], L[F[:, 2]] - L[F[:, 0]]); Y, _ = N.risca(L[F], np.zeros((len(F), 3, 1))); ok = np.isfinite(Y) & (Y < liso + 12); Y = np.where(ok, Y, 0); o2 = ok & ok[:, ::-1]; Y = np.where(o2, .5 * (Y + Y[:, ::-1]), np.where(ok, Y, np.where(ok[:, ::-1], Y[:, ::-1], liso)))
        cx, bw, lin = boca_mm(ros); bz = float(lin(0)); ex = abs(ros.olhos[1][0] - ros.meio) * 1000; hw, hh = ros.hw * 1000, ros.hh * 1000
        boca = suave(1.15, .8, np.hypot(u / (bw + 9), (v - bz) / 16)); olho = suave(1.15, .75, np.hypot((np.abs(u) - ex) / (hw * 1.25), (v - .5) / 11.)); fino, grosso = borra(Y, .9 / .5), borra(Y, 3.2 / .5)
        vale = 1 - np.maximum(boca, olho); cheio, _ = borra_so(Y, vale + 1e-4, 5 / .5); cima = suave(-6, 4, v); H = fino * (1 - cima) + grosso * cima + .55 * (fino - grosso) * suave(1.2, .8, np.hypot(u / 25, (v + 32) / 30)) * (1 - cima)          # os planos do nariz mais marcados; a sobrancelha é pintura, não caroço
        H = H * vale + cheio * (1 - vale)
        # olho: o globo por baixo das pálpebras, reto de cima a baixo, e a dobra que a sobrancelha carregada faz por cima
        d = np.hypot((np.abs(u) - ex) / (hw * 1.15), v / 9.); H = H - 1.9 * np.exp(-(d / .8) ** 2) + b.morro(N, (ex - 4, 8.5), (21, 3.2), -1.2, -20) - 1.5 * np.exp(-((v - 13 - .34 * (np.abs(u) - ex)) / 4.2) ** 2) * suave(10, 30, np.abs(u)) * suave(76, 58, np.abs(u))
        H = H + b.labios(N, ros, 5.6, 6.2, 1.5, 1.7, covinha=1.1, queixo=1.4, dentes=2.2, filtro=.5) * suave(1.25, .95, np.hypot(u / (bw + 12), (v - bz + 2) / 22))
        k = suave(74, 58, np.abs(u)) * suave(-118, -104, v) * suave(66, 54, v); H = liso + (H - liso) * k; self.H = .5 * (H + H[:, ::-1])

    def frente(self, u, v): return self.N.le(self.H, u, v)

    def pontos(self):
        """Pontos da malha: poucos na testa e nas faces lisas, juntos nos olhos, no nariz, na boca e no contorno do queixo. Iguais dos dois lados."""
        from mor_face import boca_mm
        ros = self.ros; cx, bw, lin = boca_mm(ros); bz = float(lin(0)); ex = abs(ros.olhos[1][0] - ros.meio) * 1000
        def malha(p, u1, v0, v1):
            q = []
            for i, v in enumerate(np.arange(v0, v1, p * .87)): u = np.arange(0 if i % 2 == 0 else p / 2, u1, p); q.append(np.stack([u, np.full(len(u), v)], 1))
            return np.concatenate(q)
        olho = lambda q, k=1.: np.hypot((q[:, 0] - ex) / (25 * k), (q[:, 1] - 2) / (16 * k)); nar = lambda q, k=1.: np.hypot(q[:, 0] / (20 * k), (q[:, 1] + 34) / (24 * k)); boca = lambda q, k=1.: np.hypot(q[:, 0] / ((bw + 7) * k), (q[:, 1] - bz) / (13 * k)); den = lambda q, k=1.: np.minimum(np.minimum(olho(q, k), nar(q, k)), boca(q, k))
        G = malha(5.4, 58, -112, 58); G = G[den(G, 1.10) > 1]; D = malha(2.9, 66, -100, 30); D = D[(np.minimum(olho(D), nar(D)) < 1) & (boca(D, 1.08) > 1)]; B = malha(3.4, 50, -100, -50); B = B[boca(B) < 1]; Q = np.concatenate([G, D, B]); Q = np.concatenate([Q, Q[Q[:, 0] > .01] * (-1, 1)]); XF = np.stack([Q[:, 0], Q[:, 1], self.frente(*Q.T)], 1); af, ef, _ = _dir(XF)
        # em volta: do limite da frente até a nuca, da borda sob o cabelo ao pescoço dentro da gola
        L = []
        for i, el in enumerate(np.r_[np.arange(-66.8, -46.2, 1.7), np.arange(-46, 66, 3.2)]):
            pa = 4.6 / max(np.cos(np.radians(max(el, -46))), .45); a = np.arange(0 if i % 2 == 0 else pa / 2, 180.01, pa); a = np.where(a > 180 - pa * .3, 180., a); L.append(np.stack([a, np.full(len(a), el)], 1))
        S = np.unique(np.concatenate(L), axis=0); X = self.casca(*S.T); fora = ~((X[:, 0] < 60) & (X[:, 1] > -115) & (X[:, 1] < 61) & (X[:, 2] < -40)); S, X = S[fora], X[fora]; topo = (X[:, 1] < borda(S[:, 0]) + 15) & (X[:, 1] > -176); S, X = S[topo], X[topo]
        # nas bordas do recorte da frente os dois se encostariam: sai quem está perto demais
        P = np.radians(S) * 100; Pf = np.radians(np.stack([af, ef], 1)) * 100; k = np.array([np.hypot(*(Pf - p).T).min() > 4.2 for p in P]); S, X = S[k], X[k]; m = (S[:, 0] > .01) & (S[:, 0] < 179.99); S = np.concatenate([S, S[m] * (-1, 1)]); X = np.concatenate([X, X[m] * (-1, 1, 1)])
        return np.concatenate([XF, X]), np.concatenate([np.stack([af, ef], 1), S])

    def malha(self):
        from mathutils.geometry import delaunay_2d_cdt
        from mathutils import Vector
        X, S = self.pontos(); n = len(X); S[:, 0] = np.where(S[:, 0] >= 180, -180, S[:, 0]); d, e = np.where(S[:, 0] > 160)[0], np.where(S[:, 0] < -160)[0]; idx = np.concatenate([np.arange(n), d, e]); J = S + np.random.RandomState(4).uniform(-4e-3, 4e-3, S.shape); Q = np.concatenate([J, J[d] - (360, 0), J[e] + (360, 0)])
        vs, _, fs, ov, _, _ = delaunay_2d_cdt([Vector(q) for q in Q.tolist()], [], [], 0, 1e-7); T = []
        for f in fs:
            i = [ov[j][0] for j in f]; c = Q[i, 0].mean()
            if -180 <= c < 180: T.append(idx[i])
        T = np.array(T); g = X[T].mean(1); lado = np.max(np.linalg.norm(X[T] - X[np.roll(T, 1, 1)], axis=2), 1); T = T[(lado < 34) & (g[:, 1] < borda(_dir(g)[0]) + 13)]
        nn = np.cross(X[T[:, 1]] - X[T[:, 0]], X[T[:, 2]] - X[T[:, 0]]); fora = (nn * (X[T].mean(1) - (0, CV, CY))).sum(1) > 0; T = np.where(fora[:, None], T, T[:, ::-1]); print('[traco] pele', n, 'pontos', len(T), 'triângulos'); return X, T


def borda(az):
    """Altura em que o cabelo encosta na pele, em volta da cabeça."""
    return np.interp(np.abs((np.asarray(az, float) + 180) % 360 - 180), (0, 18, 34, 46, 54, 62, 74, 92, 120, 150, 180), (59, 60, 60.5, 60, 55, 45, 38, 36, 28, 14, 6))


# ------------------------------------------------------------------------------------------------ onde cada pedaço cai na metade nova da textura
def uv_frente(X): return np.stack([(X[..., 0] + 80) * 8, (X[..., 1] + 140) * 8], -1)
def uv_volta(az, el): return np.stack([1292 + (np.clip(el, -62, 45) * 1.75 + 109) * 3.95, 8 + np.abs(az) * 1.6 * 4.8], -1)
def uv_orelha(p, q): return np.stack([1300 + (p + 5) * 8, 1424 + (q + 38) * 8], -1)
def uv_rampa(t, w=.5): return np.stack([RAMPA[0] + 12 + np.clip(t, 0, 1) * (RAMPA[2] - 24), np.broadcast_to(RAMPA[1] + 12 + np.asarray(w) * (RAMPA[2] - 24), np.shape(t))], -1)


MECHA = (270, 24, 740, 480, 1660)        # as mechas da arte: x, y, largura e altura no desenho; linha da textura em que começam
def uv_mecha(A, t):
    """Desdobra as mechas da arte em volta da cabeça: na frente caem como no desenho, dos lados e atrás se repetem espelhadas. t: 1 no alto, 0 na borda."""
    a = np.radians(np.abs(A)); a0, s0 = np.radians(50), np.sin(np.radians(50)); a1 = a0 + (1 - s0) / np.cos(a0); f = np.where(a < a0, np.sin(a), s0 + (a - a0) * np.cos(a0)) * np.sign(A); w = (a - a1) / (np.pi - a1); f = np.where(a < a1, f, np.where(A > 0, np.interp(w, (0, .52, 1), (1, -.85, .62)), np.interp(w, (0, .78, 1), (-1, .97, .62))))        # atrás o desenho corre inteiro: espelhado no meio da nuca pareceria uma mancha simétrica
    e = np.radians(90 * np.clip(t, 0, 1)); e0 = np.radians(35); g = np.where(e < e0, np.sin(e), np.sin(e0) + (e - e0) * (1 - np.sin(e0)) / (np.pi / 2 - e0)); y0 = 478 - g * (478 - 48)
    meia = np.interp(y0, (48, 80, 120, 180, 250, 330, 478), (20, 120, 190, 245, 285, 300, 296)); x = 640 + f * meia; fim = np.interp(np.abs(x - 640), (0, 245, 275, 296), (392, 392, 430, 476)); y = 48 + (y0 - 48) / 430 * (fim - 48)
    return np.stack([(x - MECHA[0]) * 1276 / MECHA[2] + 2, MECHA[4] + 4 + (MECHA[1] + MECHA[3] - y) * 380 / MECHA[3]], -1)


def mecha_cor(I):
    a = mediana(mediana(I)); ouro = borra(((a[..., 0] > .50) | (a[..., 2] > .45)) * 1., 1.6) > .16; a[ouro] = MEIO; yy, xx = np.mgrid[:a.shape[0], :a.shape[1]]; pele = (borra((a[..., 0] > .33) * 1., 1.5) > .2) & (yy > 330) & (np.abs(xx - 640) > 215) & (yy < 520); a[pele] = ESCURO; a[(yy > 390) & (yy < 520) & (np.abs(xx - 640) < 262)] = ESCURO; X, Y = np.meshgrid(MECHA[0] + (np.arange(1280) - 1.5) * MECHA[2] / 1276, MECHA[1] + MECHA[3] - (np.arange(388) - 3.5) * MECHA[3] / 380); C = amostra(a, X, Y); C = C + 1.1 * (C - borra(C, 2.4)); return np.clip(C, .06, .46)


# ================================================================================================ orelha
ORELHA = ((1, 22), (7, 31), (16, 35.5), (26, 33), (33.5, 25), (36.5, 13), (34.5, 0), (29.5, -11), (22.5, -21.5), (14.5, -30), (7, -33.5), (1.5, -30), (-1, -20), (-1.5, -5), (-1, 9))
FUNDO = ((25.8, 24.7), (15.7, 19.8), (7.5, 9.5), (8.6, -1.7), (3, -13.5), (8.4, -11.5), (21.2, -1), (15.9, 11.5), (21.2, 14.3), (25.8, 10.8), (30.4, 14.3), (29.4, 21.9))


def _anel(pts, n):
    p = np.array(pts, float); p = curva(np.concatenate([p[-2:], p, p[:2]]), 900); a = np.argmin(np.hypot(*(p[:450] - pts[0]).T)); z = 450 + np.argmin(np.hypot(*(p[450:] - pts[0]).T)); p = p[a:z + 1]; s = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]; t = np.linspace(0, s[-1], n, endpoint=False); return np.stack([np.interp(t, s, p[:, k]) for k in (0, 1)], 1)


def dist(u, v, pol, liso=True):
    """Distância com sinal (positiva dentro) a um polígono."""
    p = np.array(pol, float); D = np.full(np.shape(u), 1e9); I = np.zeros(np.shape(u), bool)
    for a, c in zip(p, np.roll(p, -1, 0)):
        e = c - a; t = np.clip(((u - a[0]) * e[0] + (v - a[1]) * e[1]) / (e @ e + 1e-9), 0, 1); D = np.minimum(D, np.hypot(u - a[0] - t * e[0], v - a[1] - t * e[1])); I ^= ((a[1] > v) != (c[1] > v)) & (u < (c[0] - a[0]) * (v - a[1]) / (e[1] if abs(e[1]) > 1e-9 else 1e-9) + a[0])
    return np.where(I, D, -D)


def orelha(pele):
    """Uma orelha (a da esquerda dele): aba enrolada, a dobra de dentro, a concha e o lóbulo; a outra é o espelho."""
    n = 40; an = _anel(ORELHA, n); c = np.array((15., 3.)); s = np.array((0, .16, .32, .46, .58, .69, .79, .88, .95, 1.)); P = np.concatenate([c + (an - c) * k for k in s[1:]]); P = np.concatenate([[c], P]); p, q = P.T
    d = np.maximum(dist(p, q, an), 0); aba = suave(9, 26, p + .25 * q); h = 1.2 + 3.2 * np.exp(-((d - 2.2) / 2.3) ** 2) * (.35 + .65 * aba) - 2.6 * np.exp(-((d - 7.2) / 2.2) ** 2) * aba + 2.2 * np.exp(-((dist(p, q, FUNDO) + 1.5) / 2.4) ** 2) * suave(4, 11, p) * suave(-14, -4, q) - 3.6 * suave(-.5, 4.5, dist(p, q, FUNDO)) - 3. * np.exp(-(np.hypot((p - 11) / 6, (q + 3) / 9)) ** 2) + 2.6 * np.exp(-np.hypot((p - 1.5) / 3.4, (q + 5) / 5) ** 2)
    h = h * suave(0, .8, d + .5) ; tras = np.concatenate([c + (an - c) * k for k in (.96, .80, .5)]); ht = np.repeat((-2.4, -4.6, -6.5), n); P2 = np.concatenate([P, tras]); hh = np.concatenate([h, ht]); T = [(0, 1 + (i + 1) % n, 1 + i) for i in range(n)]; m = len(s) - 1 + 3
    for k in range(m - 1):
        for i in range(n): a, e = 1 + k * n + i, 1 + k * n + (i + 1) % n; T += [(a, e, a + n), (e, e + n, a + n)]
    T = np.array(T); g = np.radians(40); pd, nd = np.array((np.sin(g), 0, np.cos(g))), np.array((np.cos(g), .05, -np.sin(g))); sobe = np.array((.02, .985, .17)); sobe /= np.linalg.norm(sobe); az, el = 91., 19.; pe = pele.casca([az], [el])[0]; base = np.array((min(pe[0], 80.) - 3.5, -20., -12.))
    X = base + P2[:, :1] * pd + P2[:, 1:] * sobe + hh[:, None] * nd + (P2[:, :1] / 36) ** 2 * np.array((-2.5, 0, 1.5)); uv = uv_orelha(p, q); uv = np.concatenate([uv, np.tile(uv_orelha(np.array(33.), np.array(-27.)), (3 * n, 1))])
    nn = np.cross(X[T[0, 1]] - X[T[0, 0]], X[T[0, 2]] - X[T[0, 0]]); T = T if nn @ nd > 0 else T[:, ::-1]; print('[traco] orelha', len(X), 'pontos', len(T), 'triângulos'); return X, T, uv


# ================================================================================================ cabelo
CH = np.array((0., 52., -14.))


class Cabelo:
    """Uma casca medida no cabelo dele, com cachos grandes em relevo. As mechas são as da arte."""
    def __init__(self, L, F, pele):
        self.pele = pele; Q = L - CH; r = np.linalg.norm(Q, axis=1); az = np.degrees(np.arctan2(Q[:, 0], -Q[:, 2])); el = np.degrees(np.arcsin(Q[:, 1] / r)); A, E, R = az[F], el[F], r[F]; k = np.ptp(A, axis=1) < 60; M = self.M = Mapa(2., -180, 180, -40, 90); Y, _ = M.risca(np.stack([A[k], E[k], -R[k]], 2), np.zeros((k.sum(), 3, 1))); ok = np.isfinite(Y); S = np.where(ok, -np.where(ok, Y, 0), 0); f, w = borra_so(S, ok * 1., 5.); g, _ = borra_so(S, ok * 1., 14.); t = suave(.05, .4, w); C = f * t + g * (1 - t); C = .5 * (C + C[:, ::-1])
        topo = suave(62, 82, M.v); self.C = C * (1 - topo) + np.median(C[M.v > 70]) * topo; self.larg = None; e = np.linspace(-40, 89, 260); X = np.array([np.abs(self.casca(np.linspace(60, 120, 21), np.full(21, q))[:, :2]).max(0) if q > -99 else 0 for q in e]); v = self.casca(np.full(260, 90.), e)[:, 1]; self.larg = (v, X[:, 0])

    def casca(self, az, el):
        a, e = np.radians(az), np.radians(el); r = self.M.le(self.C, (np.asarray(az) + 180) % 360 - 180, el); X = np.stack([r * np.cos(e) * np.sin(a), r * np.sin(e), -r * np.cos(e) * np.cos(a)], 1) * (1., .905, 1.) + CH
        if self.larg is not None: v = X[:, 1]; X[:, 0] *= np.clip(np.interp(v, (30, 40, 60, 85, 100, 115, 129, 140, 149), (85, 88, 92, 92, 84, 73, 59, 42, 18)) / np.maximum(np.interp(v, *self.larg), 1), .9, 1.25)
        return X

    def pe(self, az):
        """A elevação, vista do centro do cabelo, em que a casca chega à borda."""
        el = np.linspace(-40, 40, 161); o = []
        for a in np.atleast_1d(az): X = self.casca(np.full(161, a), el); o.append(el[np.argmin(np.abs(X[:, 1] - borda(_dir(X)[0])))])
        return np.array(o)

    def monta(self):
        from mathutils.geometry import delaunay_2d_cdt
        from mathutils import Vector
        rs = np.random.RandomState(12); ga = np.arange(-180, 181, 3.); gp = self.pe(ga); gp = np.convolve(np.pad(gp, 3, 'wrap'), np.ones(7) / 7, 'valid'); pe = lambda a: np.interp(a, ga, gp); Rm = 1.72        # mm por grau
        disco = lambda a, e: np.stack([(90 - e) * Rm * np.sin(np.radians(a)), -(90 - e) * Rm * np.cos(np.radians(a))], 1)
        # cachos: vírgulas que nascem no redemoinho e caem para os lados
        S = []; tent = rs.uniform(-1, 1, (14000, 2)) * 215; at = np.degrees(np.arctan2(tent[:, 0], -tent[:, 1])); et = 90 - np.hypot(*tent.T) / Rm; tent = tent[et > pe(at) - 1]
        for q in tent:
            if all(np.hypot(*(q - s)) > 18.5 for s in S): S.append(q)
        S = np.array(S); n = len(S); arcos = []
        for q in S:
            rad = q / max(np.hypot(*q), 1); tang = np.array((-rad[1], rad[0])); mao = rs.choice((-1, 1)); g = rs.uniform(.35, 1.15) * mao; dr = rad * np.cos(g) + tang * np.sin(g); nr = np.array((-dr[1], dr[0])) * mao; s = np.linspace(-1, 1, 12)[:, None]; arcos.append(q + dr * s * 9.5 + nr * (s ** 2 * 7. - 2.4))
        alto, larg = rs.uniform(.66, 1.15, n), rs.uniform(8.6, 11.2, n)
        def cachos(D):
            h = np.zeros(len(D)); dono = np.zeros(len(D), int); lado = np.zeros(len(D))
            for i, a in enumerate(arcos):
                k = np.where(np.hypot(*(D - S[i]).T) < 40)[0]
                if not len(k): continue
                d = np.full(len(k), 99.); sg = np.zeros(len(k))
                for j in range(len(a) - 1):
                    e = a[j + 1] - a[j]; t = np.clip(((D[k] - a[j]) @ e) / (e @ e), 0, 1); w = D[k] - a[j] - t[:, None] * e; x = np.hypot(*w.T); m = x < d; d = np.where(m, x, d); sg = np.where(m, w @ np.array((0., 1.)), sg)
                x = np.sqrt(np.clip(1 - (d / larg[i]) ** 2, 0, 1)) * alto[i]; m = x > h[k]; h[k] = np.where(m, x, h[k]); dono[k] = np.where(m, i, dono[k]); lado[k] = np.where(m, sg / larg[i], lado[k])
            return h, dono, lado
        # pontos: anéis do redemoinho à borda
        passo = 3.9; A, E, T_ = [0.], [90.], [1.]
        q = np.linspace(0, 1, 34)[1:]
        for i, t in enumerate(q):
            na = max(int(round(2 * np.pi * (t * 84) * (1.0 if t < .9 else 1.0) / passo)), 6); na += na % 2; a = (np.arange(na) + .5 * (i % 2)) * 360 / na - 180; e = 90 - (90 - pe(a)) * t; k = np.ones(na, bool); A += a[k].tolist(); E += e[k].tolist(); T_ += [1 - t] * na; ult = na
        A, E, T_ = map(np.array, (A, E, T_)); D = disco(A, E); h, dono, lado = cachos(D); X = self.casca(A, E); N = X - (CH + (0, 8, 0)); N /= np.linalg.norm(N, axis=1)[:, None]; b0 = T_ == 0
        X = X + N * np.where(b0, .5 + 4 * h, -6.5 + 14.5 * h ** 1.25)[:, None]; X[b0, 1] += rs.uniform(-2.4, 2.0, b0.sum()); az, el, rr = _dir(X); rp = _dir(self.pele.casca(az, np.minimum(el, 60)))[2]; k = np.maximum(1, (rp + 2.2 + 3.5 * h) / rr); k = 1 + (k - 1) * suave(82, 68, X[:, 1]); X = (X - (0, CV, CY)) * k[:, None] + (0, CV, CY)
        vs, _, fs, ov, _, _ = delaunay_2d_cdt([Vector(p) for p in D.tolist()], [], [], 0, 1e-7); T = np.array([[ov[j][0] for j in f] for f in fs]); m = b0[T].sum(1) < 3; T = T[m]
        # a borda vira para dentro e entra na pele
        bi = np.where(b0)[0]; bi = bi[np.argsort(A[bi])]; az = _dir(X[bi])[0]; dentro = []
        for puxa, sobe in ((5., 2.), (16., 9.)): Y = X[bi].copy(); r = np.hypot(Y[:, 0], Y[:, 2] + 14); Y[:, 0] *= (r - puxa) / r; Y[:, 2] = (Y[:, 2] + 14) * (r - puxa) / r - 14; Y[:, 1] += sobe; dentro.append(Y)
        n0, k = len(X), len(bi); X = np.concatenate([X] + dentro); an = [bi, n0 + np.arange(k), n0 + k + np.arange(k)]; TT = [T]
        for a, c in zip(an, an[1:]): TT.append(np.stack([a, np.roll(a, -1), c], 1)); TT.append(np.stack([np.roll(a, -1), np.roll(c, -1), c], 1))
        T = np.concatenate(TT); cc = X[T].mean(1); nn = np.cross(X[T[:, 1]] - X[T[:, 0]], X[T[:, 2]] - X[T[:, 0]]); m = len(TT[0]); ref = np.concatenate([X[TT[0]].mean(1) - CH, np.tile((0., -1., 0.), (len(T) - m, 1)) - .0 * cc[m:]]); T = np.where(((nn * ref).sum(1) > 0)[:, None], T, T[:, ::-1])
        # tom: vão escuro, corpo do cacho, e a luz só na crista de alguns
        uv = np.concatenate([uv_mecha(A, T_), np.tile(uv_mecha(A[bi], np.zeros(k)), (2, 1))]); print('[traco] cabelo', n, 'cachos', len(X), 'pontos', len(T), 'triângulos'); return X, T, uv


def cacho(pele):
    """O cacho caído na testa: uma fita grossa em S, com a ponta em gancho."""
    f = lambda x, y: ((x - X0) * MM, (Y0 - y) * MM); eixo = np.array([(*f(x, y), r, z) for x, y, r, z in ((452, 318, 5.0, 9), (430, 350, 5.2, 10.5), (438, 388, 5.0, 8.5), (468, 414, 5.4, 6.5), (494, 434, 5.6, 6.), (484, 458, 5.4, 5.), (456, 470, 4.9, 4.5), (466, 494, 4.6, 4.2), (490, 508, 3.6, 3.6), (511, 503, 2.2, 3.), (517, 487, .35, 2.5))]); p = curva(eixo, 34); n = 9
    y = pele.frente(p[:, 0], np.minimum(p[:, 1], 62)) - p[:, 3]; P = np.stack([p[:, 0], p[:, 1], y], 1); t = np.gradient(P, axis=0); t /= np.linalg.norm(t, axis=1)[:, None]; fr = np.array((0, .12, -1.)); fr = fr / np.linalg.norm(fr); l = np.cross(t, fr); l /= np.linalg.norm(l, axis=1)[:, None]; k = np.cross(l, t); k *= np.sign(k @ fr)[:, None]; g = np.arange(n) * 2 * np.pi / n
    X = (P[:, None] + p[:, 2][:, None, None] * (np.cos(g)[None, :, None] * l[:, None] + .62 * np.sin(g)[None, :, None] * k[:, None])).reshape(-1, 3); m = len(p); i = np.arange((m - 1) * n); j = i + 1 - n * ((i + 1) % n == 0); T = np.concatenate([np.stack([i, j, i + n], 1), np.stack([j, j + n, i + n], 1), [(0, (q + 1) % n, q) for q in range(1, n - 1)], [((m - 1) * n, (m - 1) * n + q, (m - 1) * n + q + 1) for q in range(1, n - 1)]])
    nn = np.cross(X[T[:, 1]] - X[T[:, 0]], X[T[:, 2]] - X[T[:, 0]]); T = np.where((nn * (X[T].mean(1) - np.repeat(P, n, 0)[T[:, 0]])).sum(1)[:, None] > 0, T, T[:, ::-1]); s = np.linspace(0, 1, m)[:, None]; w = np.cos(g)[None] * np.sign(l[:, :1]); tom = .30 + .30 * np.sin(g)[None] - .30 * w + .20 * np.exp(-((s - .12) / .16) ** 2) - .06 * s; tom = np.where(np.sin(g)[None] < -.2, .1, tom); return X, T, uv_rampa(np.clip(tom, 0, 1).ravel())


# ================================================================================================ pintura
def le_arte():
    import bpy
    i = bpy.data.images.load(ARTE); i.colorspace_settings.name = 'Non-Color'; W, H = i.size; p = np.zeros(W * H * 4, np.float32); i.pixels.foreach_get(p); bpy.data.images.remove(i); return p.reshape(H, W, 4)[::-1, :, :3].astype(float)


def mediana(a, r=1):
    q = np.pad(a, ((r, r), (r, r), (0, 0)), 'edge'); return np.median(np.stack([q[i:i + a.shape[0], j:j + a.shape[1]] for i in range(2 * r + 1) for j in range(2 * r + 1)]), 0)


def amostra(a, x, y):
    x = np.clip(x, 0, a.shape[1] - 1.001); y = np.clip(y, 0, a.shape[0] - 1.001); i, j = y.astype(int), x.astype(int); fy, fx = y - i, x - j
    if a.ndim == 3: fy, fx = fy[..., None], fx[..., None]
    return (a[i, j] * (1 - fx) + a[i, j + 1] * fx) * (1 - fy) + (a[i + 1, j] * (1 - fx) + a[i + 1, j + 1] * fx) * fy


def limpa(I):
    """A metade esquerda da arte (a do lado da luz), sem o dourado, sem o cacho e sem fundo: o que é cor da pessoa."""
    a = mediana(mediana(I)); yy, xx = np.mgrid[:a.shape[0], :a.shape[1]]; ouro = (a[..., 0] > .86) & (a[..., 1] > .60) & (a[..., 2] < .62); ouro = borra(ouro * 1., 1.6) > .10; ouro &= ~((xx > 395) & (xx < 556) & (yy > 622) & (yy < 682)); a[ouro] = PELE
    c = (xx > 418) & (xx < 540) & (yy > 404) & (yy < 532); a[c] = PELE; c = (xx > 352) & (xx < 400) & (yy > 396) & (yy < 470) & (np.abs(a - SOMBRA).sum(-1) < .22); a[borra(c * 1., 2.) > .15] = PELE
    # a tinta é chapada: sai o grão do papel
    t = suave(.20, .12, np.abs(a - PELE).sum(-1))[..., None]; return a * (1 - t) + PELE * t


JAW = np.array(((325, 985), (345, 1002), (400, 1040), (460, 1086), (520, 1132), (560, 1156), (600, 1165), (640, 1167)), float)


def frente_cor(I):
    """O pedaço da frente da textura: 1280 x 1760 texels, 8 por mm."""
    a = limpa(I); X, Y = np.meshgrid((np.arange(1280) + .5) / 8 - 80, (np.arange(1760) + .5) / 8 - 140); x = X0 - np.abs(X) / MM; y = Y0 - Y / MM
    x = np.maximum(x, np.interp(y, (560, 600, 640, 860, 880, 900, 960, 985, 1000), (292, 330, 341, 343, 354, 356, 358, 372, 380))); jy = np.interp(x, *JAW.T); C = amostra(a, x, np.minimum(y, jy - 24)); C = C + .8 * (C - borra(C, 2.2)); C = np.clip(C, .05, 1)
    pes = suave(jy + 8, jy + 5, y)[..., None]; return C * pes + SOMBRA * (1 - pes)


def ruido(sh, s, semente): r = borra(np.random.RandomState(semente).randn(*sh), 1.) if np.isscalar(s) else np.random.RandomState(semente).randn(*sh); r = borra_eixo(r, s) if not np.isscalar(s) else borra(r, s); return (r - r.mean()) / r.std()
def borra_eixo(a, s):
    for ax, q in enumerate(s):
        k = np.exp(-.5 * (np.arange(-int(3 * q + 1), int(3 * q + 1) + 1) / q) ** 2); a = np.apply_along_axis(lambda m: np.convolve(m, k / k.sum(), 'same'), ax, a)
    return a


def volta_cor(pele):
    """Os lados e a nuca: o corte raspado em degraus de tom com fiapos, a costeleta que desce até a barba, a borda da barba e a sombra do queixo no pescoço."""
    h, w = 1410, 752; T, A = np.meshgrid(((np.arange(w) + .5) / 3.95 - 109) / 1.75, (np.arange(h) + .5) / (1.6 * 4.8)); X = pele.casca(A.ravel(), T.ravel()); u, v, y = (X[:, k].reshape(h, w) for k in range(3)); C = np.tile(PELE, (h, w, 1)); fio = ruido((h, w), (13., 1.3), 3); solto = ruido((h, w), 9., 5); pelo = ruido((h, w), (1.5, 11.), 8); s = lambda d, k=.35: suave(-k, k, d)[..., None]; poe = lambda m, c: C * (1 - m) + np.asarray(c) * m
    bd = borda(A); fim = np.interp(A, (0, 52, 58, 66, 72, 98, 112, 140, 180), (70, 58, 30, 8, -60, -60, 0, -14, -26)); raspa = v - fim + .7 * fio        # positivo: cabelo raspado
    C = poe(s(raspa), FADE); C = poe(s(v - (bd - 12) + 1.6 * fio + 1.2 * solto), .55 * FADE + .45 * MEIO); C = poe(s(v - (bd - 4) + 1.5 * fio), .85 * MEIO + .15 * FADE); C = poe(s(v - bd + 1.2), ESCURO); fiapo = (fio > 1.35) & (raspa > 1) & (v < bd - 1); C = poe((fiapo * .55)[..., None] * s(bd - v), MEIO)
    # barba: a mesma borda da frente, contada em u e v da arte
    q = lambda x, yy: (abs(x - X0) * MM, (Y0 - yy) * MM); cima = np.array([q(*p) for p in ((333, 735), (345, 760), (362, 800), (378, 842), (400, 890), (430, 925))]); alto = np.interp(u, cima[::-1, 0], cima[::-1, 1]); atras = np.interp(v, (-125, -100, -80, -55, -20), (8, 60, 84, 95, 97)); jl = np.interp(np.abs(u), np.abs(JAW[::-1, 0] - X0) * MM, (Y0 - JAW[::-1, 1]) * MM); baixo = np.interp(A, (0, 30, 60, 80, 95), (-126, -122, -106, -92, -80)); m = np.minimum(np.minimum(np.where(A > 70, np.minimum(alto + 30, -20 + 0 * v), alto) - v, (atras - A) * 1.5), v - baixo - 0.) + .8 * pelo
    alto_s = np.interp(A, (0, 30, 60, 80, 96, 104), (-108, -108, -88, -66, -46, -44)); V = np.interp(A, (0, 25, 60, 80, 96, 106), (-190, -172, -140, -112, -84, -52)); C = poe(s(np.minimum(alto_s - v, v - V)) * (A < 106)[..., None], SOMBRA); C = poe(s(m), BARBA); C = poe(s(np.minimum(m, np.minimum(-101 - v, (52 - A) * 2) + 1.6 * pelo)), np.array((66, 46, 39)) / 255.); C = poe(((pelo > 1.2) & (m > 1))[..., None] * .5, BARBA * .72); return C


def orelha_cor():
    X, Y = np.meshgrid((np.arange(376) + .5) / 8 - 5, (np.arange(608) + .5) / 8 - 38); d = _amacia(dist(X, Y, FUNDO), 5.); C = PELE + (SOMBRA - PELE) * suave(-.18, .18, d)[..., None]; risca = suave(1.5, 1.2, d) * suave(-.2, .2, d) * suave(3, 9, X * .5 + Y * .5 + 3) ; C = C + (SOMBRA * .62 - C) * risca[..., None]; lob = suave(.2, -.2, np.hypot((X - 3) / 5, (Y + 33) / 4) - 1)[..., None]; return C + (SOMBRA - C) * lob
def _amacia(a, s): return borra(np.clip(a, -12, 12), s)


def rampa():
    g = (np.arange(RAMPA[2]) - 12) / (RAMPA[2] - 24); s = lambda a, c: suave(a, c, g)[:, None]; C = ESCURO + (MEIO - ESCURO) * s(.40, .425); C = C + (CLARO - C) * s(.74, .765); return np.tile(C[None], (RAMPA[2], 1, 1))


def textura(px, pele):
    A = le_arte(); N = np.ones((LADO, LADO, 3)) * PELE; f = frente_cor(A); N[:1760, :1280] = f; N[:1760, 1280:1286] = f[:, -1:]; N[1660:2048, :1280] = mecha_cor(A); N[8:1418, 1290:2042] = volta_cor(pele); N[:8, 1290:2042] = N[8, 1290:2042]; N[:1418, 1286:1290] = N[:1418, 1290:1291]; N[:1418, 2042:] = N[:1418, 2041:2042]; N[1424:2032, 1300:1676] = orelha_cor(); N[RAMPA[1]:RAMPA[1] + RAMPA[2], RAMPA[0]:RAMPA[0] + RAMPA[2]] = rampa()
    H, W = px.shape[:2]; assert H == LADO; o = np.ones((H, W + LADO, 4), np.float32); o[:, :W] = px; o[:, W:, :3] = N; return o, A


def abre(m, s): return borra((borra(m * 1., s) > .62) * 1., s) > .38


def luz(A, pasta):
    """jorge_luz.png: 512 x 512, u de -80 a 80 e v de -120 a 80 mm, com a luz vindo do lado direito dele (a esquerda da imagem). R: distância à borda da sombra; G: à do dourado (0,5 na borda, 8 mm de cada lado)."""
    a = mediana(mediana(A)); n = 512; X, Y = np.meshgrid((np.arange(n) + .5) / n * 160 - 80, (np.arange(n) + .5) / n * 200 - 120); g = lambda q: amostra(a, X0 + q / MM, Y0 - Y / MM); d, e = g(X), g(-X); lum = lambda c: c.sum(-1); olho = np.hypot((np.abs(X) - 40) / 22, (Y - 0) / 7) < 1
    som = (X > 3) & (lum(d) < .80 * lum(e)) & (d[..., 0] > d[..., 2]) & (lum(e) > .5) & ~olho; som |= (X > 3) & (np.abs(d - SOMBRA).sum(-1) < .13) & (np.abs(e - np.where((lum(e) > 1.9)[..., None], OURO, PELE)).sum(-1) < .22)
    # onde os dois lados já são escuros (sobrancelha, barba) a sombra passa por cima: a borda segue reta
    B = lambda *p: dist(X, Y, [((x - X0) * MM, (Y0 - y) * MM) for x, y in p]); testa = B((846, 380), (838, 505), (875, 542), (930, 588), (900, 625), (888, 665), (890, 705), (838, 795), (816, 925), (800, 1000), (770, 1075), (735, 1190), (1000, 1190), (1000, 380)); nariz = B((666, 640), (663, 768), (680, 775), (708, 832), (712, 836), (749, 793), (704, 684), (742, 672), (700, 640)); S = np.maximum(testa, nariz)
    our = B((628, 678), (633, 822), (577, 822)); our = np.maximum(our, B((331, 655), (398, 744), (401, 836), (384, 800), (336, 742))); our = np.maximum(our, B((363, 500), (361, 555), (333, 600), (326, 560))); our = np.maximum(our, B((318, 870), (343, 880), (350, 975), (372, 1012), (330, 985)))
    im = np.zeros((n, n, 4), np.float32); im[..., 3] = 1; im[..., 0] = np.clip(.5 + S / 16, 0, 1); im[..., 1] = np.clip(.5 + our / 16, 0, 1); im[..., 2] = suave(0, 3, (Y - np.interp(np.abs(X), np.abs(JAW[::-1, 0] - X0) * MM, (Y0 - JAW[::-1, 1]) * MM)))        # B: a face vai até a linha da mandíbula
    import bpy
    q = bpy.data.images.new('luz', n, n, alpha=False); q.colorspace_settings.name = 'Non-Color'; q.pixels = im.ravel(); q.filepath_raw = os.path.join(pasta, 'jorge_luz.png'); q.file_format = 'PNG'; q.save(); bpy.data.images.remove(q)


# ================================================================================================ junta tudo
def pecas(L, F, cor, ros):
    """As peças novas em mm: (nome, pontos, faces, uv por canto em texels da metade nova)."""
    cab, olho, pele = separa(L, F, cor); print('[traco] sai: cabelo', int(cab.sum()), 'olho', int(olho.sum()), 'pele', int(pele.sum())); p = Pele(L, F[pele], ros); X, T = p.malha(); n = np.cross(X[T[:, 1]] - X[T[:, 0]], X[T[:, 2]] - X[T[:, 0]]); n /= np.linalg.norm(n, axis=1)[:, None] + 1e-12; q = X[T]; g = q.mean(1); ag = np.abs(_dir(g)[0]); fr = (ag < 64) & (np.abs(q[..., 0]).max(1) < 79) & (g[:, 1] > -120) & ~((n[:, 1] < -.72) & (g[:, 1] < -100))
    qf = {}        # a divisa entre a frente e a volta sem dentes: cada face fica do lado da maioria das vizinhas
    for i, t in enumerate(T.tolist()):
        for j in range(3): qf.setdefault(tuple(sorted((t[j], t[(j + 1) % 3]))), []).append(i)
    pv = np.array([w for w in qf.values() if len(w) == 2]); pode = (np.abs(q[..., 0]).max(1) < 79) & (ag < 70)
    for _ in range(6):
        c = np.bincount(pv.ravel(), fr[pv[:, ::-1]].ravel(), len(T)); nv = np.bincount(pv.ravel(), minlength=len(T)); novo = np.where(c >= 2, pode, np.where(nv - c >= 2, False, fr))
        if (novo == fr).all(): break
        fr = novo
    az, el, _ = _dir(X); a, e = az[T], el[T]; a = np.where((np.ptp(a, axis=1) > 180)[:, None] & (a < 0), a + 360, a); a = np.where(a > 180, 360 - a, np.abs(a)); U = np.where(fr[:, None, None], uv_frente(q), uv_volta(a, e)); L_ = [('pele', X, T, U)]
    xo, to, uo = orelha(p); L_.append(('orelha', xo, to, uo[to])); L_.append(('orelha', xo * (-1, 1, 1), to[:, ::-1], uo[to[:, ::-1]])); c = Cabelo(L, F[cab], p); xc, tc, uc = c.monta(); L_.append(('cabelo', xc, tc, uc[tc])); xk, tk, uk = cacho(p); L_.append(('cabelo', xk, tk, uk[tk])); g = L[F].mean(1); resto = (g[:, 1] > -60) & (np.abs(g[:, 0]) < 98) & (g[:, 2] < 92); return L_, cab | olho | pele | resto, p


def aneis(bm, onde, so=None):
    """A maior beirada aberta com todos os pontos em 'onde', em ordem."""
    viz = {}
    for e in bm.edges:
        if len(e.link_faces) == 1 and all(onde(v.co) and (so is None or v in so) for v in e.verts): a, c = e.verts; viz.setdefault(a, []).append(c); viz.setdefault(c, []).append(a)
    ruim = {v for v, q in viz.items() if len(q) != 2}; melhor, vis = [], set()
    for v in viz:
        if v in vis or v in ruim: continue
        L, a, x = [v], None, v; vis.add(v)
        while True:
            q = [w for w in viz[x] if w not in vis and w not in ruim]
            if not q: break
            x = q[0]; vis.add(x); L.append(x)
        if len(L) > len(melhor): melhor = L
    return melhor


def emenda(bm, A, B, ul):
    """Fecha o vão entre o pescoço novo e a pele do peito, dentro da gola."""
    ang = lambda v: np.arctan2(v.co.x, -(v.co.y - .005)); A, B = sorted(A, key=ang), sorted(B, key=ang); i = j = n = 0; q = uv_orelha(33., -27.); uv = (.5 + .5 * q[0] / LADO, q[1] / LADO)
    while i < len(A) or j < len(B):
        a, c = A[i % len(A)], B[j % len(B)]; pa = ang(A[i + 1]) if i + 1 < len(A) else 9 + (i >= len(A)); pc = ang(B[j + 1]) if j + 1 < len(B) else 9 + (j >= len(B))
        if (pa <= pc and i < len(A)) or j >= len(B): t = (a, A[(i + 1) % len(A)], c); i += 1
        else: t = (a, B[(j + 1) % len(B)], c); j += 1
        if len(set(t)) < 3: continue
        m = (t[0].co + t[1].co + t[2].co) / 3; f_ = (t[1].co - t[0].co).cross(t[2].co - t[0].co); t = t if f_.x * m.x + f_.y * (m.y - .005) >= 0 else t[::-1]
        try: f = bm.faces.new(t)
        except ValueError: continue
        f.smooth = True; n += 1
        for l in f.loops: l[ul].uv = uv
    print('[traco] emenda do pescoço', len(A), len(B), n)


def monta(o, ros, px, pasta):
    """Troca a cabeça na malha do corpo e devolve a textura com o dobro da largura."""
    import bmesh
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; L = np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000], 1); cor = le_img(px[..., :3].astype(float), uv.mean(1))
    lista, sai, pele = pecas(L, F, cor, ros); tex, A = textura(px, pele); luz(A, pasta); bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.active
    for f in bm.faces:
        for l in f.loops: l[ul].uv.x *= .5
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.where(sai)[0]], context='FACES'); velha = aneis(bm, lambda q: 1.56 < q.z < 1.66 and abs(q.x) < .1); gh, gn, gs = (o.vertex_groups[k].index for k in ('Head', 'neck', 'Spine')); n = 0
    for nome, X, T, U in lista:
        V = []
        for u, v, y in X:
            w = bm.verts.new((u / 1000 + ros.meio, y / 1000, v / 1000 + oz)); k = float(suave(-150, -112, v)) if nome == 'pele' else 1.; w[dl][gh] = k
            if k < 1: w[dl][gn] = 1 - k
            V.append(w)
        for t, u in zip(T.tolist(), U):        # (u, v, y) é um eixo canhoto: no mundo a volta da face se inverte
            try: f = bm.faces.new([V[i] for i in t[::-1]])
            except ValueError: continue
            f.smooth = True; n += 1
            for l, q in zip(f.loops, u[::-1]): l[ul].uv = (.5 + .5 * q[0] / LADO, q[1] / LADO)
        if nome == 'pele': emenda(bm, velha, aneis(bm, lambda q: q.z < 1.66, set(V)), ul)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(me); bm.free(); me.update(); ros.face = True; print('[traco] cabeça nova com', n, 'triângulos no lugar de', int(sai.sum())); return tex
