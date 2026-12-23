"""Escava a Lapa da Mãe-d'Água na mesa do nordeste e grava Resources/World/Lapa/lapa.bytes.
A rocha é um campo de distância: o terreno do próprio jogo (malha.f32, de Tools/Mapa) menos os salões. A luz do dia,
a das tochas e a dos cristais é calculada por raios e fica guardada na cor dos vértices.
Uso: python lapa.py <pasta com malha.f32> [rapido]"""
import os, sys, time, math, struct
import numpy as np
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(AQUI, '..', 'Goblin'))
import importlib.util
def pega(arq, nomes):  # só as funções puras: gob_sdf importa o Blender no topo
    txt = open(os.path.join(AQUI, '..', 'Goblin', arq), encoding='utf8').read(); g = {'np': np}
    for n in nomes: i = txt.index('def %s(' % n); j = txt.find('\ndef ', i + 4); exec(txt[i:j if j > 0 else None], g)
    return g
surface_nets = pega('gob_sdf.py', ['surface_nets'])['surface_nets']; _t = pega('gob_tinta.py', ['h3', 'ru', 'fbm']); ru, fbm = _t['ru'], _t['fbm']
RAP = 'rapido' in sys.argv; T0 = time.time(); rng = np.random.default_rng(1810)
OUT = os.path.join(os.environ.get('ZX_MUNDO') or os.path.join(AQUI, '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'World'), 'Lapa'); os.makedirs(OUT, exist_ok=True)
def diz(*a): print('[lapa]', *a, round(time.time() - T0, 1), 's', flush=True)

CEL, NU = 2.5, 401; malha = np.fromfile(os.path.join(sys.argv[1], 'malha.f32'), np.float32).reshape(-1, NU)
def chao(u, v):  # a altura nos mesmos triângulos do jogo
    x, z = u / CEL, v / CEL; i = np.floor(x).astype(int); j = np.floor(z).astype(int); fx, fz = x - i, z - j
    a, b, c, d = malha[j, i], malha[j + 1, i], malha[j + 1, i + 1], malha[j, i + 1]; par = ((i + j) & 1) == 0
    return np.where(par, np.where(fz > fx, a + (c - b) * fx + (b - a) * fz, a + (d - a) * fx + (c - d) * fz),
                    np.where(fx + fz < 1, a + (d - a) * fx + (b - a) * fz, c + (b - c) * (1 - fx) + (d - c) * (1 - fz)))
def smin(a, b, k): h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b + (a - b) * h - k * h * (1 - h)
def smax(a, b, k): return -smin(-a, -b, k)
def ss(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

# ---------------------------------------------------------------- o desenho (u, v, chão, meia largura, altura)
AGUA = 14.4; POCO = (874., 902.)
BOCA = [(885, 833, 25, 4.0, 6.4), (885, 841, 25, 3.9, 6.3), (885, 848, 25, 3.6, 5.8), (883, 856, 24.6, 4.6, 6.6), (877, 865, 23.8, 7.4, 8.8)]
RAMOS = [BOCA, [(877, 865, 23.8, 7.0, 8.4), (867, 868, 22.6, 3.4, 5.0), (859, 872, 20.6, 2.7, 4.4), (852, 879, 18.2, 2.9, 4.7), (850, 888, 16.2, 3.7, 5.6), (857, 895, 15.3, 4.2, 7.0)],
         [(877, 865, 23.8, 6.5, 8.0), (881, 874, 24.1, 2.5, 4.2), (879, 882, 24.3, 2.7, 4.4), (878, 888, 24.3, 2.7, 4.6)],
         [(850, 888, 16.2, 3.0, 4.6), (838, 895, 16.0, 6.6, 6.8)], [(890, 900, 15.2, 3.4, 5.5), (898, 904, 15.7, 5.4, 7.6)]]
SALAO = (874., 900., 15., 20.5, 15.5, 22.5); LAGO = (877., 901.5, 12.6, 9.4, 5.0)
h = .8 if RAP else .5; lo = np.array([829., 829., 8.]); hi = np.array([910., 921., 80.]); n = np.ceil((hi - lo) / h).astype(int) + 1
u, v, z = (lo[i] + h * np.arange(n[i]) for i in range(3)); U2, V2 = np.meshgrid(u, v, indexing='ij'); ZZ = z[None, None, :].astype(np.float32)

def trecho(a, b, P2u, P2v):
    a, b = np.array(a, float), np.array(b, float); d = b[:2] - a[:2]; t = np.clip(((P2u - a[0]) * d[0] + (P2v - a[1]) * d[1]) / (d @ d), 0, 1); t = t * t * (3 - 2 * t) * .4 + t * .6
    m = a[None, None, 2:] + (b - a)[None, None, 2:] * t[..., None]; return np.hypot(P2u - a[0] - d[0] * t, P2v - a[1] - d[1] * t), m[..., 0], m[..., 1], m[..., 2]

ar = np.full(n, 1e3, np.float32); pesos = np.zeros(U2.shape); chaos = np.zeros(U2.shape)
for r in RAMOS:
    for a, b in zip(r, r[1:]):
        d, f, w, alt = trecho(a, b, U2, V2); q = np.sqrt((d / w)[..., None] ** 2 + ((ZZ - (f + alt * .40)[..., None]) / (alt * .60)[..., None]) ** 2)
        ar = smin(ar, ((q - 1) * np.minimum(w, alt * .55)[..., None]).astype(np.float32), 1.1); k = 1 / (np.maximum(0, d - w * .8) + .25) ** 5; pesos += k; chaos += k * f
su, sv, sz, ru_, rv_, rz_ = SALAO; q = np.sqrt(((U2 - su) / ru_)[..., None] ** 2 + ((V2 - sv) / rv_)[..., None] ** 2 + ((ZZ - sz) / rz_) ** 2)
ar = smin(ar, ((q - 1) * 15.).astype(np.float32), 1.6); d = np.maximum(0, (np.sqrt(((U2 - su) / ru_) ** 2 + ((V2 - sv) / rv_) ** 2) - .93) * 15); k = 1.2 / (d + .25) ** 5; pesos += k; chaos += k * 15.
# o poço de luz: garganta torta do teto do salão ao alto da mesa
cu, cv = POCO[0] + 1.3 * np.sin(z * .13), POCO[1] + 1.0 * np.sin(z * .10 + 1); raio = 4.0 + 3.6 * np.exp(-np.maximum(0, z - 32) / 4.5) + 1.9 * ss(z, 69, 76)
gar = np.hypot(U2[..., None] - cu, V2[..., None] - cv) - raio; gar = np.maximum(gar, 28 - ZZ); ar = smin(ar, gar.astype(np.float32), 2.2); diz('salões', ar.shape)
# o chão: segue o caminho, com o lago fundo e um ressalto no meio
F0 = chaos / pesos; e = np.sqrt(((U2 - LAGO[0]) / LAGO[2]) ** 2 + ((V2 - LAGO[1]) / LAGO[3]) ** 2) + .10 * (fbm(np.stack([U2, V2, 0 * U2], -1).reshape(-1, 3), .16, 3, 2).reshape(U2.shape) - .5)
dentro = (np.hypot((U2 - su) / ru_, (V2 - sv) / rv_) < 1.02) & (F0 < 16.5); F0 = np.where(dentro, F0 - LAGO[4] * (1 - ss(e, .55, 1.04)) + 6.2 * np.exp(-((U2 - 883.) ** 2 + (V2 - 904.5) ** 2) / 5.5), F0)
P2 = np.stack([U2, V2, 0 * U2], -1).reshape(-1, 3); F0 = F0 + (.30 * (fbm(P2, .55, 9, 3) - .5)).reshape(U2.shape) - .40 * (1 - ss(V2, 839.4, 841.0)); ar = smax(ar, (F0[..., None] - ZZ).astype(np.float32), .7)
# a parede: massas largas, camadas de calcário e lascas (o chão fica mais liso)
perto = np.abs(ar) < 3.2; I = np.argwhere(perto); P = lo + h * I; piso = np.exp(-np.maximum(0, P[:, 2] - F0[I[:, 0], I[:, 1]]) / 1.1)
desl = np.zeros(len(P), np.float32)
for s in range(0, len(P), 400000):
    p = P[s:s + 400000]; m = fbm(p, .085, 2, 2); cam = p[:, 2] * .62 + 1.7 * m + .5 * ru(p, .33, 5); fr = cam - np.floor(cam)
    desl[s:s + 400000] = 4.2 * (m - .5) + 1.7 * (fbm(p, .32, 7, 3) - .5) + .42 * (ss(fr, 0, .7) - ss(fr, .8, 1.) - .4)
fundo_ = chao(P[:, 0], P[:, 1]) - P[:, 2]; ar[perto] -= desl * (1 - .93 * piso) * (.16 + .84 * ss(fundo_, .5, 7)); del P, I; diz('parede')  # lisa perto da pele do morro

# ---------------------------------------------------------------- o terreno por cima
H2 = chao(U2, V2); gu = (chao(U2 + .4, V2) - chao(U2 - .4, V2)) / .8; gv = (chao(U2, V2 + .4) - chao(U2, V2 - .4)) / .8; EXT = np.sqrt(1 + gu * gu + gv * gv); ter = ((ZZ - H2[..., None]) / EXT[..., None]).astype(np.float32)
def amostra(G, p):  # trilinear
    q = (p - lo) / h; q = np.clip(q, 0, np.array(G.shape) - 1.001); i = q.astype(int); t = (q - i).astype(np.float32); o = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1): o = o + G[i[:, 0] + a, i[:, 1] + b, i[:, 2] + c] * (t[:, 0] if a else 1 - t[:, 0]) * (t[:, 1] if b else 1 - t[:, 1]) * (t[:, 2] if c else 1 - t[:, 2])
    return o
# o que sobra do terreno: tudo o que fica a mais de BEIRA do vão. Na soleira ele vai até o pé do penhasco.
BEIRA = .24
def vao(p): return np.maximum(amostra(ar, p), np.minimum(840.35 + .5 * np.sin(p[:, 0] * 1.7) * np.sin(p[:, 0] * .61 + 1) - p[:, 1], 27.2 - p[:, 2]))
furos = set(); bu, bv = np.meshgrid(np.linspace(0, 1, 13), np.linspace(0, 1, 91)); bu, bv = bu.ravel(), bv.ravel()
for i in range(int(lo[0] / CEL) + 1, int(hi[0] / CEL)):
    for j in range(int(lo[1] / CEL) + 1, int(hi[1] / CEL)):
        p = np.stack([(i + .0001 + bu * .9998) * CEL, (j + .0001 + bv * .9998) * CEL, 0 * bu], 1); p[:, 2] = chao(p[:, 0], p[:, 1])
        if p[:, 2].max() > lo[2] + 1 and p[:, 1].max() > 838 and (vao(p) < BEIRA).any(): furos.add((i, j))
furos = sorted(furos); FU = np.zeros((400, 400), bool)
for i, j in furos: FU[i, j] = True
diz('células abertas no terreno', len(furos), furos[:3], furos[-3:])
def recorta(T, A, d):  # triângulos (n,3,3) com atributos (n,3,k) onde d >= 0, cortados na linha
    sai, saiA = [], []
    m = (d >= 0).sum(1); sai.append(T[m == 3]); saiA.append(A[m == 3])
    for q in np.nonzero((m > 0) & (m < 3))[0]:
        P_, Q_, e = [], [], d[q]
        for a in range(3):
            b = (a + 1) % 3
            if e[a] >= 0: P_.append(T[q, a]); Q_.append(A[q, a])
            if (e[a] >= 0) != (e[b] >= 0): t = e[a] / (e[a] - e[b]); P_.append(T[q, a] + (T[q, b] - T[q, a]) * t); Q_.append(A[q, a] + (A[q, b] - A[q, a]) * t)
        for k in range(1, len(P_) - 1): sai.append(np.array([[P_[0], P_[k], P_[k + 1]]])); saiA.append(np.array([[Q_[0], Q_[k], Q_[k + 1]]]))
    return np.concatenate(sai), np.concatenate(saiA)
restos = []
for i, j in furos:
    q = np.array([[(i + a) * CEL, (j + b) * CEL, malha[j + b, i + a]] for a, b in ((0, 0), (0, 1), (1, 1), (1, 0))], float); meias = [(0, 1, 2), (0, 2, 3)] if ((i + j) & 1) == 0 else [(0, 1, 3), (1, 2, 3)]
    for k, meia in enumerate(meias):
        T = q[list(meia)][None]; B3 = np.eye(3)[None]; fica, ficaB = [], []
        for _ in range(16):  # parte o lado maior enquanto a beira passar por ali
            if not len(T): break
            d = vao(T.reshape(-1, 3)).reshape(-1, 3) - BEIRA; lado = np.linalg.norm(T - np.roll(T, -1, 1), axis=2); g = lado.max(1); cen = vao(T.mean(1)) - BEIRA; perto_ = np.abs(np.concatenate([d, cen[:, None]], 1)).min(1) < g * .7; mais = (g > .30) & perto_
            pronto_ = ~mais & ((d >= 0).any(1)); a_, b_ = recorta(T[pronto_], B3[pronto_], d[pronto_]); fica.append(a_); ficaB.append(b_); T, B3, lado = T[mais], B3[mais], lado[mais]
            if not len(T): break
            m = lado.argmax(1); r = np.arange(len(T)); a, b, c = m, (m + 1) % 3, (m + 2) % 3; M = (T[r, a] + T[r, b]) / 2; MB = (B3[r, a] + B3[r, b]) / 2
            T, B3 = np.concatenate([np.stack([T[r, a], M, T[r, c]], 1), np.stack([M, T[r, b], T[r, c]], 1)]), np.concatenate([np.stack([B3[r, a], MB, B3[r, c]], 1), np.stack([MB, B3[r, b], B3[r, c]], 1)])
        t = np.concatenate(fica); tb = np.concatenate(ficaB)
        if len(t): c_, x_ = np.unique(np.round(tb.reshape(-1, 3), 6), axis=0, return_inverse=True); x_ = x_.reshape(-1, 3); x_ = x_[(x_[:, 0] != x_[:, 1]) & (x_[:, 1] != x_[:, 2]) & (x_[:, 0] != x_[:, 2])]; restos.append((i, j, k, c_, x_))
diz('restos do terreno', len(restos), 'triângulos', sum(len(r[4]) for r in restos))
# pedras soltas do portal e da beira do poço: cobrem a emenda com o terreno
def dist_furo(uu, vv):
    d = np.full(uu.shape, 1e3)
    for i, j in furos: d = np.minimum(d, np.hypot(np.maximum(0, np.abs(uu - (i + .5) * CEL) - CEL / 2), np.maximum(0, np.abs(vv - (j + .5) * CEL) - CEL / 2)))
    return d
ped = np.full(n, 1e3, np.float32)
def caixa(c, r):
    a = np.maximum(0, ((np.array(c) - r - lo) / h).astype(int)); b = np.minimum(n, ((np.array(c) + r - lo) / h).astype(int) + 2); return tuple(slice(x, y) for x, y in zip(a, b))
def pontos(s): return np.stack(np.meshgrid(u[s[0]], v[s[1]], z[s[2]], indexing='ij'), -1)
def bloco(c, r, giro, sem):
    s = caixa(c, max(r) * 1.5 + 1); p = pontos(s); d = p - np.array(c, float); a = math.radians(giro); x = d[..., 0] * math.cos(a) + d[..., 1] * math.sin(a); y = -d[..., 0] * math.sin(a) + d[..., 1] * math.cos(a)
    q = np.stack([np.abs(x) / r[0], np.abs(y) / r[1], np.abs(d[..., 2]) / r[2]], -1); k = (q ** 3.2).sum(-1) ** (1 / 3.2); f = p.reshape(-1, 3)
    return s, ((k - 1) * min(r)).astype(np.float32) - min(1., min(r) / 1.7) * (1.1 * (fbm(f, .45, sem, 3) - .5) + .35 * np.abs(ru(f, 1.1, sem + 3) - .5)).reshape(k.shape).astype(np.float32)
PORTAL = [((878.6, 841.2, 27.2), (2.3, 2.0, 4.4), 12), ((891.6, 841.4, 26.8), (2.4, 2.1, 4.0), -15), ((877.6, 839.4, 25.0), (1.6, 1.5, 1.5), 40), ((893.2, 838.8, 24.9), (1.8, 1.4, 1.3), 20),
          ((880.4, 842.2, 32.3), (2.6, 1.9, 1.9), 8), ((889.8, 842.4, 32.0), (2.7, 1.9, 1.8), -6), ((885.2, 842.3, 33.6), (3.4, 1.9, 1.6), 3), ((876.4, 842.3, 31.5), (1.8, 1.9, 3.6), 0), ((894.2, 842.6, 31.0), (1.9, 1.9, 3.8), 0)]
for k, (c, r, g) in enumerate(PORTAL): s, d = bloco(c, r, g, 40 + k); ped[s] = np.minimum(ped[s], d)
ang = 0.
for k in range(11):
    ang += rng.uniform(.28, .95); a = ang; r = 6.5 + rng.uniform(-.3, 1.3); c = (POCO[0] + 1.3 * math.sin(76 * .13) + r * math.cos(a), POCO[1] + math.sin(8.6) + r * math.sin(a)); t = rng.choice([.55, .8, 1.1, 1.7, 2.1]) * rng.uniform(.85, 1.15)
    s, d = bloco((c[0], c[1], 75.7 - t * .12), (t, t * rng.uniform(.6, 1.), t * .62), math.degrees(a) + rng.uniform(-50, 50), 60 + k); ped[s] = np.minimum(ped[s], d)
# o lábio: em volta do vão a pedra estufa para fora do morro e cobre a emenda; mais longe mergulha por baixo dele
def alem(p): return 1.9 * (1 - ss(p[:, 1], 846.5, 850)) * (1 - ss(p[:, 2], 35.5, 38.5))  # na boca o lábio vai até as pedras do portal: antes disso o relevo aparecia entre os dois
perto = (np.abs(ter) < 2.5) & (ar < 4) & (ar > -3); I = np.argwhere(perto); P = lo + h * I; lab_ = np.full(n, -.4, np.float32); gros = .20 + 1.0 * np.clip(fbm(P, .42, 77, 3) - .30, 0, .55) + .22 * np.abs(ru(P, .9, 78) - .5)
lab_[perto] = (gros * (1 - 1.9 * ss(ar[perto] - alem(P), .25, 1.5)) * (q_ := ss(P[:, 2] - F0[I[:, 0], I[:, 1]], .75, 2.1)) - .30 * (1 - q_)).astype(np.float32); del P, I
rocha = smin(ter - lab_, ped, .35); F = smax(rocha, -ar, .4).astype(np.float32)

# ---------------------------------------------------------------- estalactites, colunas, blocos caídos
def coluna_ar(uu, vv):  # chão e teto do vão que passa sobre o chão do caminho
    i, j = int(round((uu - lo[0]) / h)), int(round((vv - lo[1]) / h)); c = F[i, j]; k0 = int((F0[i, j] + 1.4 - lo[2]) / h)
    if c[k0] <= 0: return None
    a = k0; b = k0
    while a > 0 and c[a] > 0: a -= 1
    while b < n[2] - 1 and c[b] > 0: b += 1
    return z[a] + h * .5, z[b] - h * .5
def cone(uu, vv, z0, z1, r0, r1, sem):  # r0 na raiz z0, r1 na ponta z1
    m = (uu, vv, (z0 + z1) / 2); s = caixa(m, max(abs(z1 - z0) / 2, r0) + 1.2); p = pontos(s); t = np.clip((p[..., 2] - z0) / (z1 - z0), 0, 1); r = r1 + (r0 - r1) * (1 - t) ** 1.7
    r = r * (1 + .16 * np.sin(p[..., 2] * 3.1 + sem) * (1 - t)); d = np.hypot(p[..., 0] - uu - .18 * np.sin(p[..., 2] * .9 + sem), p[..., 1] - vv) - r; fora = np.maximum(z0 - .6 * np.sign(z1 - z0) - p[..., 2], p[..., 2] - z1) if z1 > z0 else np.maximum(p[..., 2] - z0 - .6, z1 - p[..., 2])
    F[s] = smin(F[s], np.maximum(d * .85, fora).astype(np.float32), .45)
gotas = []; livre = [np.array(p[:2]) for r in RAMOS for a, b in zip(r, r[1:]) for t in np.linspace(0, 1, 9) for p in [np.array(a) + (np.array(b) - np.array(a)) * t]]
def anda(p, r): return min(np.hypot(*(q - p)) for q in livre) < r
tent = 0; feitas = 0
while feitas < 120 and tent < 4000:
    tent += 1; a = rng.uniform(0, 2 * math.pi); q = math.sqrt(rng.uniform(0, 1))
    if tent % 3: p = np.array([su + ru_ * .95 * q * math.cos(a), sv + rv_ * .95 * q * math.sin(a)])
    else: p = np.array([877, 865.]) + 7 * q * np.array([math.cos(a), math.sin(a)]) if tent % 2 else np.array([838, 895.]) + 6 * q * np.array([math.cos(a), math.sin(a)])
    if np.hypot(*(p - POCO)) < 7.5: continue
    vao = coluna_ar(*p)
    if vao is None or vao[1] - vao[0] < 3.4: continue
    b, t = vao; al = t - b; comp = min(al * .52, rng.uniform(.8, 2.4) * (1 + al * .09)); r0 = rng.uniform(.34, .56) * (1 + comp * .16); feitas += 1; molhado = b < AGUA + .1; beira = np.hypot((p[0] - su) / ru_, (p[1] - sv) / rv_) > .80 and p[1] > 890
    if beira and not anda(p, 3.0) and al < 14 and rng.random() < .5: cone(p[0], p[1], t + .8, b - .5, r0 * 1.5, r0 * 1.1, tent); cone(p[0], p[1], b - .8, b + al * .4, r0 * 2.2, r0 * 1.0, tent); continue
    cone(p[0], p[1], t + .5, t - comp, r0, .25, tent); gotas.append((p[0], p[1], t - comp, max(b, AGUA)))
    if not molhado and not anda(p, 2.4) and rng.random() < .8: cone(p[0], p[1], b - .4, b + min(comp * .7, 2.2), r0 * 1.5, .29, tent + 1)
for k in range(46):
    p = np.array([su + ru_ * .9 * rng.uniform(.62, 1) * math.cos(k * 2.4), sv + rv_ * .9 * rng.uniform(.62, 1) * math.sin(k * 2.4)]) if k < 34 else np.array([877, 865.]) + rng.uniform(4.5, 6.6) * np.array([math.cos(k * 2.4), math.sin(k * 2.4)])
    if anda(p, 2.0): continue
    vao = coluna_ar(*p)
    if vao is None: continue
    r = rng.uniform(.35, 1.15); s, d = bloco((p[0], p[1], vao[0] + r * .15), (r, r * .8, r * .7), k * 47, 90 + k); F[s] = np.minimum(F[s], d)
F[0] = F[-1] = -1; F[:, 0] = F[:, -1] = -1; F[:, :, 0] = -1; F[:, :, -1] = 1; diz('estalactites', feitas)

# ---------------------------------------------------------------- malha
vv, ff = surface_nets(F, lo, h); lab = np.arange(len(vv)); E_ = np.concatenate([ff[:, [0, 1]], ff[:, [1, 2]], ff[:, [2, 3]]])
while True:
    m = np.minimum(lab[E_[:, 0]], lab[E_[:, 1]]); novo = lab.copy(); np.minimum.at(novo, E_[:, 0], m); np.minimum.at(novo, E_[:, 1], m); novo = novo[novo]
    if (novo == lab).all(): break
    lab = novo
cont = np.bincount(lab); ff = ff[cont[lab[ff[:, 0]]] > 500]; bt, bp, ba = amostra(ter, vv), amostra(ped, vv), amostra(ar, vv)
dfv = dist_furo(vv[:, 0], vv[:, 1]); cav = (-ba > np.minimum(bt, bp) - .5) & (np.minimum(bt, bp) < -.45)
labio = (ba < 1.45 + alem(vv)) & (bt < 1.6) & (bt > -1.2) & (dfv < 2.6) & (vv[:, 2] > 20); solta = (bp < .3) & (dfv < 9); fica_ = cav | labio | solta; mc = fica_[ff].all(1); mf = np.zeros(len(ff), bool); fora_v = ss(bt, -2.8, -.6)
# normais pelo gradiente, com o relevo fino da rocha
def grad(p, e=.45): g = np.stack([amostra(F, p + d) - amostra(F, p - d) for d in np.eye(3) * e], 1); return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)
nn = grad(vv)
uso = np.zeros(len(vv), bool); uso[ff[mc]] = True; diz('malha', uso.sum(), 'vértices', mc.sum(), 'faces')

# ---------------------------------------------------------------- tochas, cristais, pinturas: raios até a parede
GAR = np.transpose(np.hypot(U2[..., None] - cu, V2[..., None] - cv) < raio + .5, (0, 1, 2))
def tiro(o, d, longe=60., passo=.72):
    baixo = o[:, 2] < 33
    t = np.full(len(o), .02, np.float32); viva = np.arange(len(o)); bate = np.zeros(len(o), bool)
    for _ in range(150):
        p = o[viva] + d[viva] * t[viva, None]; q = np.rint((p - lo) / h).astype(int); f = ((q < 0) | (q >= n)).any(1); q = np.clip(q, 0, n - 1); s = F[q[:, 0], q[:, 1], q[:, 2]]; ceu = f | (ter[q[:, 0], q[:, 1], q[:, 2]] > 1.6) | (baixo[viva] & (p[:, 2] > 35) & GAR[q[:, 0], q[:, 1], q[:, 2]])
        hit = (s < .02) & ~ceu; bate[viva[hit]] = True; t[viva] += np.maximum(.22, s * passo); fica = ~hit & ~ceu & (t[viva] < longe); viva = viva[fica]
        if not len(viva): break
    return t, bate
def parede(p, giro, sobe=0.):
    a = math.radians(giro); d = np.array([[math.sin(a), math.cos(a), sobe]]); d /= np.linalg.norm(d); t, b = tiro(np.array([p], float), d); q = p + d[0] * t[0]; g = grad(q[None])[0]; return q, g
def piso_em(uu, vv_): return coluna_ar(uu, vv_)
tochas = []
for (uu, vv_, giro) in [(884, 851, 270), (884, 861, 75), (872, 862, 235), (862, 871, 20), (851, 885, 85), (857, 897, 330), (868, 889, 185), (889, 892, 150), (898, 904, 25), (881, 876, 100), (879, 884, 265)]:
    b = coluna_ar(uu, vv_); p = np.array([uu, vv_, (b[0] if b else 16) + 2.35]); q, g = parede(p, giro); g[2] = 0; g /= np.linalg.norm(g); tochas.append(np.concatenate([q + g * .10, g]))
fogo = np.array([838., 895.3, coluna_ar(838, 895.3)[0] + .5]); cristais = []
for k in range(60):
    if len(cristais) >= 26: break
    c = [(874, 900, 17), (898, 904, 17.5), (851, 883, 18.6), (878, 903, 13.6)][min(3, k % 5)]; g = rng.uniform(0, 360); q, m = parede(np.array(c, float) + np.array([0, 0, rng.uniform(-.8, 2.5)]), g, rng.uniform(-.25, .3))
    if anda(q[:2], 1.9) or m[2] < -.35 or any(np.linalg.norm(q - x[:3]) < 2.4 for x in cristais): continue
    cristais.append(np.concatenate([q - m * .06, m, [rng.uniform(.7, 1.6)]]))
diz('tochas', len(tochas), 'cristais', len(cristais))

# ---------------------------------------------------------------- luz
idx = np.nonzero(uso)[0]; Pv = vv[idx]; Nv = nn[idx]; NR = 24 if RAP else 72
i3 = np.rint((Pv - lo) / h).astype(int); celula = -np.ones(n, np.int32); celula[tuple(np.clip(i3, 0, n - 1).T)] = np.arange(len(idx))
for _ in range(2):  # a célula vazia herda o vértice do lado
    for ax in range(3):
        for s in (1, -1): r = np.roll(celula, s, ax); celula = np.where(celula < 0, r, celula)
def base(m): a = np.where(np.abs(m[:, 2:]) > .9, np.array([[1., 0, 0]]), np.array([[0, 0, 1.]])); t = np.cross(a, m); t /= np.linalg.norm(t, axis=1, keepdims=True); return t, np.cross(m, t)
def ceu_de(d): return np.where(d[:, 2] > 0, .75 + .35 * d[:, 2], .42)
def luzes(P, N, pts, cor=None):
    e = np.zeros(len(P), np.float32)
    for q in pts:
        d = q[:3] - P; r = np.linalg.norm(d, axis=1); d /= r[:, None]; c = np.clip((d * N).sum(1) * .85 + .15, 0, 1) if N is not None else np.full(len(P), .5); s = (r < 26) & (c > 0); o = np.nonzero(s)[0]
        if not len(o): continue
        a = P[o] + (N[o] * .35 if N is not None else 0); dd = q[:3] - a; rr = np.linalg.norm(dd, axis=1); t, _ = tiro(a, dd / rr[:, None], 28); e[o] += (t > rr - .7) * c[o] * q[-1] / (1 + .30 * r[o] ** 2)
    return e
Lt = [np.concatenate([q[:3] + q[3:6] * .35, [4.6]]) for q in tochas] + [np.concatenate([fogo + [0, 0, .5], [7.]])]; Lc = [np.concatenate([q[:3] + q[3:6] * .55, [1.7 * q[6]]]) for q in cristais]
def bate_em(P, D):
    t, b = tiro(P, D); q = np.clip(np.rint((P + D * t[:, None] - lo) / h).astype(int), 0, n - 1); k = celula[q[:, 0], q[:, 1], q[:, 2]]; return t, b, np.where(b, k, -2)
T_, B_ = base(Nv); alvo = np.empty((len(Pv), NR), np.int32); dist = np.empty((len(Pv), NR), np.float32); dire = np.zeros((len(Pv), NR), np.float32)
for r in range(NR):
    a = 2 * math.pi * ((r * .618034 + rng.random(len(Pv)) * .5) % 1); s = np.sqrt((r + rng.random(len(Pv))) / NR); D = T_ * (s * np.cos(a))[:, None] + B_ * (s * np.sin(a))[:, None] + Nv * np.sqrt(np.maximum(0, 1 - s * s))[:, None]
    dist[:, r], b, alvo[:, r] = bate_em(Pv + Nv * .32, D); dire[:, r] = np.where(b, 0, ceu_de(D))
diz('raios'); ao = np.clip(ss(dist, 0, 3.6), 0, 1).mean(1); ceu = dire.mean(1); et, ec = luzes(Pv, Nv, Lt), luzes(Pv, Nv, Lc); S0, T0_, C0 = ceu.copy(), et.copy(), ec.copy()
def ricochete(E, alb): v_ = np.where(alvo >= 0, E[np.maximum(alvo, 0)], 0); return alb * v_.mean(1)
for _ in range(4): ceu = S0 + ricochete(ceu, .62); et = T0_ + ricochete(et, .55); ec = C0 + ricochete(ec, .6)
diz('luz: dia', np.percentile(ceu, [5, 50, 95]).round(3), 'tocha', np.percentile(et, [5, 50, 95]).round(3), 'cristal', np.percentile(ec, [5, 50, 95]).round(3))
# alisa pela malha: quem nasceu dentro da pedra copia os vizinhos
mapa = -np.ones(len(vv), int); mapa[idx] = np.arange(len(idx)); fa = mapa[ff[mc]]; A_ = np.concatenate([fa[:, [0, 1]], fa[:, [1, 2]], fa[:, [2, 3]], fa[:, [3, 0]]]); A_ = np.concatenate([A_, A_[:, ::-1]])
bom = (dist.max(1) > .6).astype(float)
for k in range(3):
    s = np.bincount(A_[:, 0], bom[A_[:, 1]], len(idx)); o = np.maximum(s, 1e-6)
    def al(x): m_ = np.bincount(A_[:, 0], (x * bom)[A_[:, 1]], len(idx)) / o; return np.where(s > 0, np.where(bom > 0, x * .5 + m_ * .5, m_), x)
    ceu, et, ec, ao = al(ceu), al(et), al(ec), al(ao); bom = np.where(s > 0, 1., bom)
def b8(x, m): return np.clip(np.sqrt(np.clip(x / m, 0, 1)) * 255 + .5, 0, 255).astype(np.uint8)
cor = np.stack([b8(ceu, 1.), b8(et, 2.), b8(ec, 1.), np.clip(ao * 255, 0, 255).astype(np.uint8)], 1); volta = -np.ones(len(vv), int); volta[idx] = np.arange(len(idx))
# sondas: a luz que chega a quem anda lá dentro, de 2 em 2 metros
PS = 2.; dim = ((np.array([908., 919., 40.]) - np.array([830., 834., 9.])) / PS).astype(int) + 1; so = np.array([830., 834., 9.]); gs = np.stack(np.meshgrid(*[so[i] + PS * np.arange(dim[i]) for i in range(3)], indexing='ij'), -1).reshape(-1, 3)
livre_ = (amostra(F, gs) > .15) & (amostra(ter, gs) < 1.); pl = gs[livre_]; acc = np.zeros((len(pl), 3)); NP = 48
for r in range(NP):
    c = 1 - 2 * (r + .5) / NP; a = r * 2.399963; D = np.tile([math.sqrt(1 - c * c) * math.cos(a), math.sqrt(1 - c * c) * math.sin(a), c], (len(pl), 1)); t, b, k = bate_em(pl, D); ok = k >= 0
    acc[:, 0] += np.where(b, np.where(ok, ceu[np.maximum(k, 0)] * .62, 0), ceu_de(D)); acc[:, 1] += np.where(ok, et[np.maximum(k, 0)] * .55, 0); acc[:, 2] += np.where(ok, ec[np.maximum(k, 0)] * .6, 0)
acc /= NP; acc[:, 1] += luzes(pl, None, Lt); acc[:, 2] += luzes(pl, None, Lc); sonda = np.zeros((len(gs), 4), np.uint8); sonda[livre_, 0] = b8(acc[:, 0], 1.); sonda[livre_, 1] = b8(acc[:, 1], 2.); sonda[livre_, 2] = b8(acc[:, 2], 1.); sonda[livre_, 3] = 255
diz('sondas', len(pl))

# ---------------------------------------------------------------- a malha de ver: cada face em quatro, com o relevo da própria textura de rocha
from PIL import Image
ALTO = np.asarray(Image.open(os.path.join(OUT, '..', 'Materia', 'cor.png')))[8 * 1024:9 * 1024, :, 3][::-1].astype(np.float32) / 255 - .5; ORIG = np.array([0., 0., 20.])
def textura(a, b): x, y = (a % 1) * 1024 - .5, (b % 1) * 1024 - .5; i, j = np.floor(x).astype(int), np.floor(y).astype(int); s_, t_ = x - i, y - j; g = lambda p, q: ALTO[q % 1024, p % 1024]; return (g(i, j) * (1 - s_) + g(i + 1, j) * s_) * (1 - t_) + (g(i, j + 1) * (1 - s_) + g(i + 1, j + 1) * s_) * t_
def relevo(p, m):  # as mesmas três projeções do Matter.cginc (x leste, y alto, z norte), quadrado de 3,7 m
    q = (p + ORIG) / 3.7; w_ = np.abs(m) ** 5; w_ = np.maximum(0, w_ / w_.sum(1, keepdims=True) - .04); w_ /= w_.sum(1, keepdims=True); return w_[:, 0] * textura(q[:, 1] + .37, q[:, 2] + .37) + w_[:, 2] * textura(q[:, 0], q[:, 1]) + w_[:, 1] * textura(q[:, 0] + .71, q[:, 2] + .71)
fi = ff[mc]; ar_ = np.sort(np.concatenate([fi[:, [0, 1]], fi[:, [1, 2]], fi[:, [2, 3]], fi[:, [3, 0]]]), 1); ua, ia = np.unique(ar_, axis=0, return_inverse=True); ia = ia.reshape(4, -1).T + len(vv); ic = np.arange(len(fi)) + len(vv) + len(ua)
def mistura(x): return np.concatenate([x, (x[ua[:, 0]] + x[ua[:, 1]]) / 2, x[fi].mean(1)])
V3 = mistura(vv); cheia = np.zeros((len(vv), 4)); cheia[idx] = cor.astype(float); C3 = mistura(cheia); E3 = mistura(fora_v); usa3 = np.zeros(len(V3), bool); FF = np.concatenate([np.stack([fi[:, k], ia[:, k], ic, ia[:, (k + 3) % 4]], 1) for k in range(4)]); usa3[FF] = True; k3 = np.nonzero(usa3)[0]; volta3 = -np.ones(len(V3), int); volta3[k3] = np.arange(len(k3)); FF = volta3[FF]; V3, C3, E3 = V3[k3], C3[k3], E3[k3]
N3 = grad(V3, .4); V3 -= N3 * np.clip(amostra(F, V3), -.2, .2)[:, None] * .8; N3 = grad(V3, .4); fz3 = np.array([F0[tuple(q)] for q in np.clip(np.rint((V3[:, :2] - lo[:2]) / h).astype(int), 0, n[:2] - 1)])
solto = 1 - np.clip(ss(N3[:, 2], .45, .85) * (1 - ss(V3[:, 2] - fz3, .6, 1.6) + (E3 < .5)), 0, 1)  # onde se pisa a malha fica igual ao chão de verdade
V3 += N3 * (relevo(V3, N3) * .34 * solto * (.75 + .5 * E3))[:, None]; diz('malha de ver', len(V3), 'vértices', 2 * len(FF), 'triângulos')
TR = np.concatenate([FF[:, [0, 1, 2]], FF[:, [0, 2, 3]]])

# ---------------------------------------------------------------- pinturas: os próprios triângulos da parede, recortados no tamanho da folha
folhas = []; cen3 = V3[TR].mean(1); nor3 = N3[TR].mean(1)
for (cu_, cv_, giro, alt_, larg, altp, q) in [(882, 857, 285, 1.9, 5.2, 2.6, 0), (883, 855, 95, 1.8, 4.6, 2.3, 1), (877, 865, 95, 2.0, 6.2, 3.1, 2), (877, 865, 200, 2.0, 5.4, 2.7, 3), (877, 865, 325, 2.1, 5.6, 2.8, 0), (881, 874, 88, 1.7, 3.6, 1.8, 1), (898, 904, 75, 2.2, 5.4, 2.7, 2)]:
    b = coluna_ar(cu_, cv_); o = np.array([cu_, cv_, b[0] + alt_])
    def lisura(g_):  # quanto a parede foge de um plano em volta do ponto
        a_ = math.radians(g_); l_ = np.array([math.cos(a_), -math.sin(a_), 0]); D_ = np.array([math.sin(a_), math.cos(a_), 0]); q_ = np.array([o + l_ * i * larg * .3 + np.array([0, 0, j * altp * .36]) for i in (-1, -.5, 0, .5, 1) for j in (-1, 0, 1)]); t_, _ = tiro(q_, np.tile(D_, (15, 1)), 30); return t_.max() - t_.min() + .004 * abs(g_ - giro)
    giro = min([giro + k for k in range(-45, 46, 9)], key=lisura); c0, _ = parede(o, giro); a = math.radians(giro); ld = np.array([math.cos(a), -math.sin(a), 0]); fr = np.array([math.sin(a), math.cos(a), 0]); d = cen3 - c0
    s_ = (np.abs(d @ ld) < larg * .62) & (np.abs(d[:, 2]) < altp * .68) & (np.abs(d @ fr) < 1.5) & ((nor3 @ fr) < -.12); t3 = TR[s_]; uvl = np.stack([(V3[t3] - c0) @ ld / larg + .5, (V3[t3] - c0)[..., 2] / altp + .5], -1); T, A = V3[t3], np.concatenate([uvl, N3[t3], C3[t3]], -1)
    for e, s1 in ((0, 1), (0, -1), (1, 1), (1, -1)): T, A = recorta(T, A, A[..., e] - .004 if s1 > 0 else .996 - A[..., e])
    p = T.reshape(-1, 3); A = A.reshape(-1, A.shape[-1]); uvs = np.stack([(q % 2 + A[:, 0]) / 2, (q // 2 + A[:, 1]) / 2], 1); folhas.append((p + A[:, 2:5] * .012, A[:, 2:5], uvs, np.clip(A[:, 5:9], 0, 255).astype(np.uint8)))
diz('pinturas', [len(f[0]) // 3 for f in folhas])
# o lago: grade de 0,8 m com a profundidade no vértice
G = np.stack(np.meshgrid(np.arange(856, 899, .8), np.arange(886, 917, .8), indexing='ij'), -1); fz = np.zeros(G.shape[:2]); molha = np.zeros(G.shape[:2], bool)
for i in range(G.shape[0]):
    for j in range(G.shape[1]):
        a, b = int(round((G[i, j, 0] - lo[0]) / h)), int(round((G[i, j, 1] - lo[1]) / h)); k = int((AGUA - lo[2]) / h); c = F[a, b]; kk = k
        while kk > 0 and c[kk] > 0: kk -= 1
        fz[i, j] = AGUA - (z[kk] + h * (0 if c[kk + 1] - c[kk] == 0 else -c[kk] / (c[kk + 1] - c[kk]))) if c[k] > 0 else 0; molha[i, j] = c[k] > 0

# ---------------------------------------------------------------- gravação (x = leste, y = alto, z = norte, na origem da região, nível do lago)
def eixo(p): return np.stack([p[..., 0], p[..., 2], p[..., 1]], -1)
arq = open(os.path.join(OUT, 'lapa.bytes'), 'wb'); w = lambda f, *a: arq.write(struct.pack('<' + f, *a)); w('ii', 3, len(furos)); [w('ii', *c) for c in furos]
w('i', len(restos))
for i, j, k, c_, x_ in restos: w('iiiii', i, j, k, len(c_), x_.size); arq.write(c_.astype('<f4').tobytes()); arq.write(x_.astype('<u2').tobytes())
def pedaco(T, V):  # corta em blocos de 18 m
    cen = V[T].mean(1); ch = np.floor((cen - lo) / np.array([18., 18., 40.])).astype(int); chave = ch[:, 0] * 1000 + ch[:, 1] * 10 + ch[:, 2]; return [np.unique(T[chave == c], return_inverse=True) for c in np.unique(chave)]
def em_triangulos(f, V): d = (np.linalg.norm(V[f[:, 0]] - V[f[:, 2]], axis=1) <= np.linalg.norm(V[f[:, 1]] - V[f[:, 3]], axis=1))[:, None]; return np.where(d, f[:, [0, 1, 2, 0, 2, 3]], f[:, [0, 1, 3, 1, 2, 3]]).reshape(-1, 3)
def vira(P_, M_, t): q = P_[t]; s = (np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]) * M_[t].sum(1)).sum(1) < 0; t = t.copy(); t[s] = t[s][:, ::-1]; return t  # horário visto de fora
def grava(V, N, T, C=None, E=None):  # C vazio: só para pisar e bater
    ps_ = pedaco(T, V); w('i', len(ps_))
    for u_, t in ps_:
        p, m = eixo(V[u_]).astype('<f4'), eixo(N[u_]); t = vira(p, m, t.reshape(-1, 3)); w('ii', len(u_), t.size); arq.write(p.tobytes()); assert len(u_) < 65535
        if C is not None: arq.write(np.clip(np.rint(m * 127), -127, 127).astype(np.int8).tobytes()); arq.write(np.clip(C[u_], 0, 255).astype(np.uint8).tobytes()); arq.write(np.clip(E[u_] * 255, 0, 255).astype(np.uint8).tobytes())
        arq.write(t.astype('<u2').tobytes())
grava(V3, N3, em_triangulos(FF, V3), C3, E3); grava(vv, nn, em_triangulos(ff[mc], vv))
w('i', sum(len(f[0]) for f in folhas))
for k in range(4): [arq.write((eixo(f[k]).astype('<f4') if k < 2 else f[k].astype('<f4') if k == 2 else f[k]).tobytes()) for f in folhas]
w('fii', AGUA, *G.shape[:2]); arq.write(G.astype('<f4').tobytes()); arq.write(np.where(molha, fz, -1).astype('<f4').tobytes())
def lista(L, k): w('i', len(L)); [arq.write(np.array(list(eixo(np.array(q[:3]))) + (list(eixo(np.array(q[3:6]))) if k > 3 else []) + list(q[6:k]), '<f4').tobytes()) for q in L]
lista(tochas, 6); lista([fogo], 3); lista(cristais, 7); w('i', len(gotas)); [arq.write(np.array([g[0], g[2], g[1], g[3]], '<f4').tobytes()) for g in gotas]
w('iii', *[int(dim[i]) for i in (0, 2, 1)]); w('ffff', so[0], so[2], so[1], PS); arq.write(np.transpose(sonda.reshape(*dim, 4), (0, 2, 1, 3)).tobytes()); arq.close()
np.savez(os.path.join(sys.argv[1], 'lapa.npz'), vv=vv, nn=nn, ver=V3, faces=FF, fora=E3, F=F.astype(np.float32), lo=lo, h=h); diz('pronto', os.path.getsize(os.path.join(OUT, 'lapa.bytes')) // 1024, 'KB', 'triângulos de bater', 2 * mc.sum())
