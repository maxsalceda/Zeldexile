"""A correia de couro que leva o escudo e o arco: uma volta do ombro direito ao flanco esquerdo, esticada sobre a camisa.

A volta é a seção da camisa por um plano; como couro esticado não entra nas covas do corpo, vale o contorno convexo dela.
faz_correia() cria a malha (chamada pelo k52, que lhe dá os pesos do tecido que está embaixo). Rodado sozinho pelo Python
do sistema, pinta a textura: python Tools/Kaya/kaya_correia.py  ->  Builds/kaya/saida/kaya_correia_cor.png
"""
import math
import os

import numpy as np

NOME = 'Correia'
LARGA = 17.0                 # meia largura, mm
SECOES = 200                 # em volta do corpo
FILAS = 4                    # a volta é cortada em 4 tiras, uma embaixo da outra na textura
TEX = 1024
ALTO_FILA = 0.16             # altura de cada tira na textura
METAL = (0.04, 0.05, 0.30, 0.29)   # retângulo do latão na textura (u0, v0, u1, v1), v para cima
# perfil do couro: (de lado, altura) em mm, da borda de baixo de um lado à do outro
PERFIL = ((-17.0, 0.4), (-17.0, 3.4), (-15.2, 4.9), (-8.0, 5.5), (0.0, 5.7), (8.0, 5.5), (15.2, 4.9), (17.0, 3.4), (17.0, 0.4))


def _v_da(fila, lado):
    """v (0 embaixo) de um ponto a 'lado' mm do meio, na tira 'fila'."""
    return 1.0 - (fila + 0.5) * ALTO_FILA - lado / (2 * 22.0) * (ALTO_FILA * 0.86)


def faz_correia(camisa, J, s):
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    from kaya_util import le, faz, unit
    X, F, _ = le(camisa)
    bvh = BVHTree.FromPolygons([Vector(p) for p in X], [tuple(int(i) for i in f) for f in F])
    mm = 0.001
    alto = np.array([-0.092, 0.0, 1.462]); baixo = np.array([0.155, 0.0, 1.085])
    v = unit(baixo - alto); y = np.array([0.0, 1.0, 0.0]); lado = unit(np.cross(v, y))      # lado: atravessa a correia
    C = 0.5 * (alto + baixo) + np.array([0, J['Spine2'][1] - 0.012, 0])
    lanes = []
    for w in (-LARGA, -0.5 * LARGA, 0.0, 0.5 * LARGA, LARGA):
        c = C + lado * w * mm; pts = []
        for a in np.linspace(0, 2 * math.pi, 240, endpoint=False):
            d = math.cos(a) * v + math.sin(a) * y
            h = bvh.ray_cast(Vector(c + d * 0.42), Vector(-d), 0.42)
            if h[0] is not None:
                q = np.array(h[0]) - c; pts.append((q @ v, q @ y))
        pts = np.array(pts); lanes.append(_casco(pts))
    # mesma medida ao longo de todas: ângulo em volta do meio
    NS = SECOES
    ang = np.linspace(0, 2 * math.pi, 720, endpoint=False)
    R = np.stack([_raio(h, ang) for h in lanes])                    # 5 x 720
    ker = np.exp(-0.5 * (np.arange(-14, 15) / 6.0) ** 2); ker /= ker.sum()
    R = np.stack([np.convolve(np.r_[r[-14:], r, r[:14]], ker, 'valid') for r in R])
    # torcer é natural, dobrar no meio não: cada seção é uma reta no lado, encostada por fora
    lat = np.array([-1, -0.5, 0, 0.5, 1.0])
    coef = np.polyfit(lat, R, 1); reta = coef[0][None] * lat[:, None] + coef[1][None]
    reta += np.maximum((R - reta).max(0), 0)[None]
    meio = reta[2]
    P = np.stack([meio * np.cos(ang), meio * np.sin(ang)], 1)
    comp = np.r_[0, np.cumsum(np.linalg.norm(np.diff(np.r_[P, P[:1]], axis=0), axis=1))]
    alvo = np.linspace(0, comp[-1], NS, endpoint=False)
    aa = np.interp(alvo, comp, np.r_[ang, 2 * math.pi]); ang2 = np.r_[ang, 2 * math.pi]
    r1 = np.interp(aa, ang2, np.r_[reta[0], reta[0][0]]); r2 = np.interp(aa, ang2, np.r_[reta[4], reta[4][0]])
    dirs = np.cos(aa)[:, None] * v + np.sin(aa)[:, None] * y
    A = C - lado * LARGA * mm + dirs * r1[:, None]; B = C + lado * LARGA * mm + dirs * r2[:, None]
    M = 0.5 * (A + B); tan = np.roll(M, -1, 0) - np.roll(M, 1, 0); tan /= np.linalg.norm(tan, axis=1, keepdims=True)
    lad = B - A; lad /= np.linalg.norm(lad, axis=1, keepdims=True)
    nor = np.cross(lad, tan); nor /= np.linalg.norm(nor, axis=1, keepdims=True)
    nor *= np.sign((nor * dirs).sum(1))[:, None]
    K = len(PERFIL)
    V = np.concatenate([(M + lad * (w * mm) + nor * ((h + 1.2) * mm))[:, None] for w, h in PERFIL], 1)     # NS x K x 3
    por = NS // FILAS
    Fs, UVs = [], []
    # caminho do perfil na textura: os lados descem um pouco além da largura
    cam = np.cumsum([0.0] + [math.dist(PERFIL[i], PERFIL[i + 1]) for i in range(K - 1)]); cam = cam - cam[-1] / 2
    vira = np.dot(np.cross(tan[0], lad[0]), nor[0]) > 0
    for i in range(NS):
        fila = i // por; u0 = 0.01 + 0.98 * (i - fila * por) / por; u1 = 0.01 + 0.98 * (i - fila * por + 1) / por; j = (i + 1) % NS
        for k in range(K - 1):
            a, b, c, d = i * K + k, j * K + k, j * K + k + 1, i * K + k + 1
            ta, tb, tc, td = (u0, _v_da(fila, cam[k])), (u1, _v_da(fila, cam[k])), (u1, _v_da(fila, cam[k + 1])), (u0, _v_da(fila, cam[k + 1]))
            q = [(a, b, c), (a, c, d)]; t = [(ta, tb, tc), (ta, tc, td)]
            if not vira:
                q = [f[::-1] for f in q]; t = [f[::-1] for f in t]
            Fs += q; UVs += t
    V = V.reshape(-1, 3)
    # fivela no peito
    i = int(np.argmin(np.abs(M[:, 2] - 1.30) + np.where(M[:, 1] < C[1], 0, 9)))
    Vf, Ff, UVf = _fivela(M[i] + nor[i] * 7.4 * mm, tan[i], lad[i], nor[i], mm)
    Fs = np.array(Fs + [tuple(int(x) + len(V) for x in f) for f in Ff]); UVs = np.array(UVs + UVf, np.float64)
    V = np.concatenate([V, Vf])
    o = faz(NOME, V, Fs, UVs)
    print('[correia] volta de %.2f m, %d triângulos; fivela em %s' % (comp[-1], len(Fs), np.round(M[i], 3)))
    return o


def _roda(a, sigma):
    """Alisa ao longo da volta (que se fecha): a tem uma linha por seção."""
    m = int(3 * sigma) + 1; k = np.exp(-0.5 * (np.arange(-m, m + 1) / sigma) ** 2); k /= k.sum()
    b = np.concatenate([a[-m:], a, a[:m]])
    return np.stack([np.convolve(b[:, c], k, 'valid') for c in range(a.shape[1])], 1)


def _quadros(meio, atravessa, fora):
    """Em cada seção: ao longo, de lado e para fora (colunas), perpendiculares entre si."""
    t = np.roll(meio, -1, 0) - np.roll(meio, 1, 0); t /= np.linalg.norm(t, axis=1, keepdims=True)
    l = atravessa - t * (atravessa * t).sum(1, keepdims=True); l /= np.linalg.norm(l, axis=1, keepdims=True)
    n = np.cross(l, t); return np.stack([t, l, n * np.sign((n * fora).sum(1))[:, None]], 2)


def _partes(X):
    """A volta em seções, os quadros no repouso, a seção de cada ponto (a fivela segue a dela) e as coordenadas nela."""
    K = len(PERFIL); n = SECOES * K; V = X[:n].reshape(SECOES, K, 3); meio = 0.5 * (V[:, 0] + V[:, -1])
    Q = _quadros(meio, V[:, -1] - V[:, 0], V[:, K // 2] - meio); dona = np.arange(len(X)) // K
    if len(X) > n: dona[n:] = np.argmin(np.linalg.norm(meio - X[n:].mean(0), axis=1))
    return meio, Q, dona, np.einsum('nji,nj->ni', Q[dona], X - meio[dona])


def pesos_de_couro(X, W):
    """Uma tira de couro não estica de lado nem dobra ponto a ponto: cada seção tem um peso só, e ele muda devagar ao longo da volta."""
    K = len(PERFIL); w = _roda(np.asarray(W[:SECOES * K], np.float64).reshape(SECOES, K, -1).mean(1), 5.0)
    return (w / w.sum(1, keepdims=True))[_partes(X)[2]].astype(np.float32)


def na_pose(X, pano, faces, posto):
    """Onde a correia fica com a camisa numa pose: esticada por cima do pano, da mesma largura em toda a volta.
    X: a correia no repouso; pano e posto: os pontos da camisa no repouso e na pose."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    from kaya_util import transfere, normais_np
    meio, Q, dona, local = _partes(X); lados = np.array([-1, -0.5, 0, 0.5, 1.0]) * LARGA * 0.001
    pts = (meio[:, None] + Q[:, None, :, 1] * lados[None, :, None]).reshape(-1, 3)
    onde, _ = transfere(pts, pano, faces, np.concatenate([pano, posto, normais_np(posto, faces)], 1))
    nr = onde[:, 6:9] / np.maximum(np.linalg.norm(onde[:, 6:9], axis=1, keepdims=True), 1e-9)
    alto = np.maximum(((pts - onde[:, :3]) * np.repeat(Q[:, :, 2], 5, 0)).sum(1), 0)
    P = (onde[:, 3:6] + nr * alto[:, None]).reshape(SECOES, 5, 3)
    c = _roda(P.mean(1), 7.0); fora = _roda(nr.reshape(SECOES, 5, 3).mean(1), 7.0); G = _quadros(c, _roda(P[:, 4] - P[:, 0], 7.0), fora)
    b = BVHTree.FromPolygons([Vector(p) for p in posto], [tuple(int(i) for i in f) for f in faces])
    for _ in range(3):                         # o que ainda estiver debaixo do pano sobe, a seção inteira de uma vez
        sobe = np.zeros(SECOES)
        for i in range(SECOES):
            for w in lados:
                o = c[i] + G[i, :, 1] * w; h = b.ray_cast(Vector(o + G[i, :, 2] * 0.035), Vector(-G[i, :, 2]), 0.035)
                if h[0] is not None: sobe[i] = max(sobe[i], (np.array(h[0]) - o) @ G[i, :, 2])
        if sobe.max() < 3e-4: break
        sobe = np.max([np.roll(sobe, k) for k in range(-4, 5)], 0); c = c + G[:, :, 2] * _roda(sobe[:, None], 3.0); G = _quadros(c, G[:, :, 1], G[:, :, 2])
    return c[dona] + np.einsum('nij,nj->ni', G[dona], local)


def _casco(p):
    """Contorno convexo (cadeia de Andrew), anti-horário."""
    p = p[np.lexsort((p[:, 1], p[:, 0]))]

    def meia(q):
        h = []
        for a in q:
            while len(h) > 1 and (h[-1][0] - h[-2][0]) * (a[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (a[0] - h[-2][0]) <= 0:
                h.pop()
            h.append(a)
        return h[:-1]
    return np.array(meia(p) + meia(p[::-1]))


def _raio(h, ang):
    """Distância do meio ao contorno em cada direção."""
    d = np.stack([np.cos(ang), np.sin(ang)], 1); r = np.zeros(len(ang))
    for a, b in zip(h, np.roll(h, -1, 0)):
        e = b - a; den = d[:, 0] * e[1] - d[:, 1] * e[0]
        with np.errstate(divide='ignore', invalid='ignore'):
            t = (a[0] * e[1] - a[1] * e[0]) / den; u = (a[0] * d[:, 1] - a[1] * d[:, 0]) / den
        ok = np.isfinite(t) & (t > 0) & (u > -1e-9) & (u < 1 + 1e-9)
        r[ok] = np.maximum(r[ok], t[ok])
    return r


def _tubo(cam, raio, cima, lados=10, fecha=True):
    n = len(cam); V = []
    for i in range(n):
        a, b = cam[(i - 1) % n] if fecha or i else cam[0], cam[(i + 1) % n] if fecha or i < n - 1 else cam[-1]
        t = b - a; t = t / np.linalg.norm(t); e1 = cima - t * (cima @ t); e1 = e1 / np.linalg.norm(e1); e2 = np.cross(t, e1)
        for k in range(lados):
            an = 2 * math.pi * k / lados
            V.append(cam[i] + raio * (math.cos(an) * e1 + math.sin(an) * e2))
    F = []
    for i in range(n if fecha else n - 1):
        j = (i + 1) % n
        for k in range(lados):
            m = (k + 1) % lados
            F += [(i * lados + k, j * lados + m, j * lados + k), (i * lados + k, i * lados + m, j * lados + m)]
    if not fecha:
        for k in range(1, lados - 1):
            F += [(0, k, k + 1), ((n - 1) * lados, (n - 1) * lados + k + 1, (n - 1) * lados + k)]
    return V, F


def _fivela(o, t, l, n, mm):
    """Aro retangular de cantos redondos em volta da correia, com o pino."""
    hx, hy, rc = 17.0, 22.5, 6.0; cam = []
    for cx, cy, a0 in ((hx - rc, hy - rc, 0), (-hx + rc, hy - rc, 90), (-hx + rc, -hy + rc, 180), (hx - rc, -hy + rc, 270)):
        for a in np.linspace(a0, a0 + 90, 7):
            cam.append((cx + rc * math.cos(math.radians(a)), cy + rc * math.sin(math.radians(a))))
    cam3 = [o + (t * x + l * yy) * mm + n * (-0.010 * abs(yy) + 0.4) * mm for x, yy in cam]
    V, F = _tubo(cam3, 2.7 * mm, n)
    pino = [o + (t * x) * mm + n * h * mm for x, h in ((-17.0, 0.4), (-8.0, 1.6), (6.0, 1.8), (17.5, 2.6))]
    V2, F2 = _tubo(pino, 1.9 * mm, n, 8, False)
    F = F + [tuple(i + len(V) for i in f) for f in F2]; V = np.array(V + V2)
    # sentido das faces: para fora do tubo
    u0, v0, u1, v1 = METAL
    q = (V - o) / mm; x = q @ t; yy = q @ l; h = q @ n
    U = u0 + (u1 - u0) * np.clip((x + 21) / 42, 0, 1); W = v0 + (v1 - v0) * np.clip((yy + 26) / 52 * 0.7 + (h + 4) / 8 * 0.3, 0, 1) * 0.0 + (v1 - v0) * np.clip((h + 3.2) / 7.0, 0.02, 0.98)
    F = _para_fora(V, F, len(cam3) * 10, cam3, pino)
    return V, F, [tuple((float(U[i]), float(W[i])) for i in f) for f in F]


def _para_fora(V, F, n1, c1, c2):
    out = []
    c1 = np.array(c1); c2 = np.array(c2)
    for f in F:
        p = V[list(f)]; m = p.mean(0); c = c1 if f[0] < n1 else c2
        e = c[np.argmin(np.linalg.norm(c - m, axis=1))]
        out.append(tuple(f) if np.cross(p[1] - p[0], p[2] - p[0]) @ (m - e) > 0 else tuple(f[::-1]))
    return out


def pinta():
    from PIL import Image, ImageFilter
    rng = np.random.default_rng(7)
    T = TEX; yy, xx = np.mgrid[0:T, 0:T]; u = (xx + 0.5) / T; v = 1 - (yy + 0.5) / T
    grao = np.asarray(Image.fromarray((rng.random((T, T)) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.2)), np.float64)
    grao = (grao - grao.mean()) / grao.std()
    onda = np.asarray(Image.fromarray((rng.random((T // 16, T // 4)) * 255).astype(np.uint8)).resize((T, T), Image.BICUBIC).filter(ImageFilter.GaussianBlur(9)), np.float64)
    onda = (onda - onda.mean()) / onda.std()
    base = np.array([126.0, 78.0, 47.0])
    cor = base[None, None] * (1 + 0.012 * grao + 0.035 * onda)[..., None]
    fila = np.floor((1 - v) / ALTO_FILA).astype(int); dentro = fila < FILAS
    lado = -((v - (1 - (fila + 0.5) * ALTO_FILA)) / (ALTO_FILA * 0.86) * 44.0)
    ao = (fila + (u - 0.01) / 0.98) / FILAS * 1300.0                     # mm ao longo da volta, aproximado

    def risco(d, m, f=0.35):
        return np.clip((m + f - np.abs(d)) / (2 * f), 0, 1)

    def poe(c, alvo, f):
        return c + (np.array(alvo, np.float64) - c) * f[..., None]
    a = np.abs(lado)
    cor = poe(cor, [84, 48, 30], np.clip((a - 15.4) / 1.2, 0, 1) * 0.95)             # canto queimado
    cor = poe(cor, [160, 104, 64], risco(a - 14.6, 0.5) * 0.7)                        # luz na quina
    cor = poe(cor, [98, 58, 35], risco(a - 11.6, 0.75) * 0.75)                        # sulco da costura
    ponto = np.clip((2.35 - np.abs((ao % 7.6) - 3.8)) / 0.5, 0, 1)
    cor = poe(cor, [214, 178, 122], risco(a - 11.6, 0.55) * ponto)                    # linha encerada
    cor = np.where(dentro[..., None], cor, base[None, None])
    u0, v0, u1, v1 = METAL; m = (u > u0 - 0.02) & (u < u1 + 0.02) & (v > v0 - 0.02) & (v < v1 + 0.02)
    h = np.clip((v - v0) / (v1 - v0), 0, 1)
    lat = np.array([120.0, 78.0, 34.0]) + (np.array([226.0, 172.0, 84.0]) - np.array([120.0, 78.0, 34.0])) * np.clip((h - 0.18) / 0.35, 0, 1)[..., None]
    lat = poe(lat, [252, 224, 150], np.clip((h - 0.80) / 0.08, 0, 1) * 0.9)
    cor = np.where(m[..., None], lat, cor)
    sai = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), 'Builds', 'kaya', 'saida', 'kaya_correia_cor.png')
    Image.fromarray(np.clip(cor, 0, 255).astype(np.uint8)).save(sai)
    print('[correia]', sai)


if __name__ == '__main__':
    pinta()
