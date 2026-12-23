"""Etapa 30: separa as peças do Kaya e ajusta cada uma ao corpo.

  blender -b --factory-startup -P Tools/Kaya/k30_pecas.py

Do modelo vestido saem o cabelo, a camisa e a calça; a pele dele é jogada fora (a pele é a do corpo base). O crânio
entra por baixo do cabelo, as bordas são alisadas, as malhas são reduzidas ao tamanho de jogo, o pano é afastado
do corpo onde encosta e o cós da calça sobe e fecha na cintura. As alpercatas são construídas sob medida em volta
do pé descalço (sola com beirada e tira sobre o peito do pé), em vez de aproveitar as do modelo vestido, que vinham
rasgadas onde tocavam a pele.
Saída: Builds/kaya/k30.blend com corpo, Cabelo, Camisa, Calca, Alpercatas e as fontes de alta (corpo_alto, traje).
"""
import bpy, os, sys, json, math
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *

ALVO = {'corpo': 90000, 'Cabelo': 30000, 'Camisa': 14000, 'Calca': 16000}

abre('k20.blend')
corpo = bpy.data.objects['corpo']; traje = bpy.data.objects['traje']
J = json.load(open(os.path.join(OUT, 'k10_juntas.json')))
jC = {k: np.array(v) for k, v in J['corpo'].items()}
PELE, CAMISA, CALCA, CABELO, SOLA = 0, 1, 2, 3, 4
z_pesc = jC['neck'][2]; zH = jC['Head'][2]

Xt, Ft, UVt = le(traje)
classe = np.empty(len(traje.data.polygons), np.int32); traje.data.polygons.foreach_get('material_index', classe)
cen = Xt[Ft].mean(1)
area_t = areas(Xt, Ft)

# ---- 1. o crânio entra por baixo do cabelo (o rosto assentado não se mexe; as orelhas ficam) ----
Xc = co(corpo); Ec = arestas_de(corpo); n = len(Xc)
m = grupo(corpo, 'k_cabeca'); conf = grupo(corpo, 'k_rosto')
orelha = (np.abs(Xc[:, 0]) > 0.052) & (Xc[:, 2] > zH + 0.02) & (Xc[:, 2] < zH + 0.16)
E_cab, _ = bvh_faces(Xt, Ft, classe == CABELO)
cab_v = np.nonzero((m > 0.3) & ~orelha)[0]
for volta in range(3):
    Nc = normais(corpo)
    falta = np.zeros(n)
    for i in cab_v:
        p = Xc[i]; nb = Nc[i]
        loc, nor, fi, d = E_cab.ray_cast(Vector(p - nb * 1e-4), Vector(-nb), 0.012)
        if loc is not None and nb.dot(np.array(nor)) > 0.3:
            falta[i] = d + 0.003
    falta *= (1 - conf)
    antes = falta.copy()
    falta = laplaciano(extremo_vizinho(falta, Ec, voltas=3), Ec, n, voltas=20) * (1 - conf)
    falta[orelha] = 0
    Xc = Xc - falta[:, None] * Nc
    poe_co(corpo, Xc)
    print('[k30] crânio sob o cabelo, volta %d: %d vértices, máximo %.4f' % (volta, int((antes > 0).sum()), antes.max()))

# ---- 2. pele que não é pele: brilho de mecha ou de pano pintado em cor clara ----
tc, _, _ = tris(corpo)
E_corpo, _ = bvh_faces(Xc, tc)
longe = np.zeros(len(Ft), bool)
for f in np.nonzero(classe == PELE)[0]:
    loc, nor, fi, d = E_corpo.find_nearest(Vector(cen[f]), 0.008)
    longe[f] = loc is None
orelha_t = (np.abs(cen[:, 0]) > 0.058) & (cen[:, 2] > zH + 0.03) & (cen[:, 2] < zH + 0.15)
rot, quantas, viz = componentes(Ft, len(Xt), longe & ~orelha_t)
troca = 0
for k in range(quantas):
    membros = np.nonzero(rot == k)[0]
    v = viz[membros].ravel(); v = v[v >= 0]
    v = v[rot[v] != k]
    if len(v) == 0:
        continue
    cl = classe[v]
    pele_real = int(((cl == PELE) & ~longe[v]).sum())
    outras = np.bincount(cl[cl != PELE], minlength=5)
    if outras.sum() == 0:
        continue
    maior = int(outras.argmax())
    na_cabeca = cen[membros, 2].mean() > zH + 0.04
    if pele_real == 0 or (na_cabeca and maior == CABELO and pele_real < 0.3 * len(v) and area_t[membros].sum() < 2e-3):
        classe[membros] = maior; troca += len(membros)
print('[k30] %d faces de "pele" longe do corpo voltaram para a peça em volta' % troca)

# ---- 3. peças separadas, com a borda alisada (a fronteira entre as cores vinha em dente de serra) ----
nomes = {CAMISA: 'Camisa', CALCA: 'Calca', CABELO: 'Cabelo'}
mats = {c: traje.data.materials[c] for c in nomes}
pecas = {}
for c, nome in nomes.items():
    X, F, UV, _ = recorta(Xt, Ft, UVt, classe == c)
    rot, quantas, _ = componentes(F, len(X))
    tam = np.bincount(rot, weights=areas(X, F), minlength=quantas)
    X, F, UV, _ = recorta(X, F, UV, tam[rot] > 1.5e-4)
    be, _, _ = bordas(F, len(X))
    na_borda = np.zeros(len(X), bool); na_borda[be.ravel()] = True
    X = laplaciano(X, be, len(X), voltas=10, fator=0.5, fixo=~na_borda)
    # e a faixa junto da borda acompanha, para não sobrar dobra
    A = arestas_np(F, len(X))
    perto = extremo_vizinho(na_borda.astype(float), A, voltas=2) > 0.5
    X = laplaciano(X, A, len(X), voltas=2, fator=0.5, fixo=~perto | na_borda)
    print('[k30] %s: %d faces, %d ilhas (%d miúdas fora), %d vértices de borda' % (nome, len(F), quantas, int((tam <= 1.5e-4).sum()), int(na_borda.sum())))
    pecas[nome] = faz(nome, X, F, UV, mats[c])

# ---- 4. tamanho de jogo ----
alto = corpo.copy(); alto.data = corpo.data.copy(); alto.name = 'corpo_alto'
bpy.context.scene.collection.objects.link(alto)
alto.hide_render = True
for nome, o in list(pecas.items()) + [('corpo', corpo)]:
    antes = len(o.data.polygons)
    decima(o, ALVO[nome])
    print('[k30] %s: %d -> %d triângulos' % (nome, antes, len(o.data.polygons)))

# ---- 5. o pano se afasta do corpo onde encosta ou afunda ----
Xc, Fc, _ = le(corpo)
E_corpo, _ = bvh_faces(Xc, Fc)


def afasta(nome, folga, voltas_=3):
    o = pecas[nome]
    X, F, UV = le(o)
    A = arestas_np(F, len(X))
    for volta in range(voltas_):
        U = np.zeros_like(X)
        N = normais_np(X, F)
        for i in range(len(X)):
            loc, nor, fi, d = E_corpo.find_nearest(Vector(X[i]), 0.015)
            if loc is None:
                continue
            nn = np.array(nor)
            if N[i].dot(nn) < 0.35:
                continue                  # o corpo mais próximo não está por baixo deste pano (quina, barra, dobra)
            s = (X[i] - np.array(loc)).dot(nn)
            if s < folga:
                U[i] = nn * min(folga - s, 0.008)
        mexe = np.linalg.norm(U, axis=1)
        if not (mexe > 0).any():
            break
        liso = laplaciano(U, A, len(X), voltas=2)
        maior = np.linalg.norm(liso, axis=1) > mexe
        U[maior] = liso[maior]
        X = X + U
        print('[k30] %s afastado do corpo, volta %d: %d vértices, máximo %.4f' % (nome, volta, int((mexe > 0).sum()), mexe.max()))
    poe_co(o, X)


afasta('Camisa', 0.0025)
afasta('Calca', 0.0025)

# ---- 6. o cós da calça sobe e fecha na cintura ----
# No modelo vestido a calça acabava onde a barra da camisa a cobria. Sem a camisa por cima, a borda ficaria solta e
# o calção do corpo apareceria: o cós ganha três voltas niveladas, coladas ao corpo.
o = pecas['Calca']
X, F, UV = le(o)
be, bf, bc = bordas(F, len(X))
alto_v = X[be[:, 0], 2] > jC['Hips'][2] - 0.06
be_c = be[alto_v]
cos_v = np.unique(be_c)
eixo = jC['Hips'][:2]


def raio_corpo(phi, z):
    loc, nor, fi, dist = E_corpo.ray_cast(Vector((eixo[0], eixo[1], z)), Vector((math.cos(phi), math.sin(phi), 0)), 0.4)
    return dist if loc is not None else 0.15


phi = np.arctan2(X[cos_v, 1] - eixo[1], X[cos_v, 0] - eixo[0])
dphi = np.angle(np.exp(1j * (phi[:, None] - phi[None, :])))
G = np.exp(-0.5 * (dphi / math.radians(8)) ** 2); G /= G.sum(1, keepdims=True)
z_liso = 0.4 * X[cos_v, 2] + 0.6 * (G @ X[cos_v, 2])
r_borda = G @ np.array([raio_corpo(f, z) for f, z in zip(phi, z_liso)]) + 0.004
A = arestas_np(F, len(X))
d = dist_geo(X, A, cos_v, 0.05)
U = np.zeros_like(X)
U[cos_v, 0] = eixo[0] + r_borda * np.cos(phi) - X[cos_v, 0]
U[cos_v, 1] = eixo[1] + r_borda * np.sin(phi) - X[cos_v, 1]
U[cos_v, 2] = z_liso - X[cos_v, 2]
fixo = ~np.isfinite(d)
fixo[cos_v] = True
X = X + laplaciano(U, A, len(X), voltas=80, fator=0.9, fixo=fixo)
# cor do cós: uma só, a cor típica do pano na cintura
px = pixels(next(nd.image for nd in mats[CALCA].node_tree.nodes if nd.type == 'TEX_IMAGE' and nd.image))
uv_v = np.zeros((len(X), 2)); uv_v[F.ravel()] = UV.reshape(-1, 2)
faixa_v = np.nonzero(X[:, 2] > jC['Hips'][2] - 0.10)[0]
cores = amostra(px, uv_v[faixa_v])
uv_cos = uv_v[faixa_v[np.argmin(np.linalg.norm(cores - np.median(cores, axis=0), axis=1))]]
topo_z = float(np.median(z_liso))
novos, Fn = [], []
anel = {int(i): int(i) for i in cos_v}
for volta in range(1, 4):
    zr = 0.5 * z_liso + 0.5 * topo_z + 0.011 * volta
    rr = G @ np.array([raio_corpo(f, z) for f, z in zip(phi, zr)]) + (0.004 if volta < 3 else 0.0015)
    acima = {}
    for k, i in enumerate(cos_v):
        acima[int(i)] = len(X) + len(novos)
        novos.append([eixo[0] + rr[k] * math.cos(phi[k]), eixo[1] + rr[k] * math.sin(phi[k]), zr[k]])
    for a, b in be_c:
        a, b = int(a), int(b)
        Fn += [[anel[b], anel[a], acima[a]], [anel[b], acima[a], acima[b]]]
    anel = acima
X = np.concatenate([X, np.array(novos)]); F = np.concatenate([F, np.array(Fn, np.int64)])
UV = np.concatenate([UV, np.tile(uv_cos, (len(Fn), 3, 1))])
# a faixa da borda antiga vinha enrugada (era a dobra sob a barra da camisa): alisa
A2 = arestas_np(F, len(X))
d2 = dist_geo(X, A2, cos_v, 0.03)
peso = np.where(np.isfinite(d2), 1 - d2 / 0.03, 0.0)
peso[len(X) - len(novos):] = 0.5
for _ in range(8):
    X = X + peso[:, None] * (laplaciano(X, A2, len(X), voltas=1, fator=0.5) - X)
print('[k30] cós da calça: %d vértices de borda; subiu de z=%.3f para z=%.3f' % (len(cos_v), topo_z, topo_z + 0.033))
pecas['Calca'] = faz('Calca', X, F, UV, mats[CALCA])

# ---- 7. alpercatas sob medida ----
def casco(P):
    """Casco convexo 2D, em sentido anti-horário."""
    P = sorted(map(tuple, P))
    def meia(pts):
        h = []
        for p in pts:
            while len(h) >= 2 and (h[-1][0] - h[-2][0]) * (p[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (p[0] - h[-2][0]) <= 0:
                h.pop()
            h.append(p)
        return h
    a = meia(P); b = meia(P[::-1])
    return np.array(a[:-1] + b[:-1])


def reamostra(P, k):
    Q = np.vstack([P, P[:1]])
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))])
    alvo = np.linspace(0, s[-1], k, endpoint=False)
    return np.stack([np.interp(alvo, s, Q[:, 0]), np.interp(alvo, s, Q[:, 1])], 1)


def fora2(P):
    t = np.roll(P, -1, 0) - np.roll(P, 1, 0)
    t /= np.linalg.norm(t, axis=1)[:, None]
    return np.stack([t[:, 1], -t[:, 0]], 1)


Z_PALMILHA, Z_BEIRA, Z_CHAO = -0.001, 0.005, -0.016
ESP_TIRA = 0.0035
K = 72           # pontos em volta da sola
NT, M = 9, 27    # a tira: fatias ao longo do pé e pontos de um lado ao outro
# regiões da textura (u0, v0, u1, v1)
R_PAREDE, R_PALMILHA, R_FUNDO, R_TIRA = (0, 0, 1, 0.22), (0, 0.24, 0.5, 0.60), (0.5, 0.24, 1, 0.60), (0, 0.62, 1, 1)


def alpercata(lado):
    sx = 1.0 if lado == 'E' else -1.0
    pe = (Xc[:, 0] * sx > 0.05) & (Xc[:, 2] < 0.035)
    P = Xc[pe][:, :2]
    c = P.mean(0)
    w, V = np.linalg.eigh(np.cov((P - c).T))
    a = V[:, 1]
    if a[1] > 0:
        a = -a                       # o eixo aponta para os dedos (-Y)
    b = np.array([-a[1], a[0]])
    uP = (P - c) @ a
    u0, u1 = uP.min(), uP.max()
    # contorno da sola: o casco da pisada, afastado e arredondado
    C = reamostra(casco(P), 240)
    C = C + fora2(C) * 0.0085
    for _ in range(25):
        C = C + 0.5 * ((np.roll(C, 1, 0) + np.roll(C, -1, 0)) / 2 - C)
    H = casco(P)
    falta = 0.0080 - min(np.linalg.norm(C - h, axis=1).min() for h in H)
    if falta > 0:
        C = C + fora2(C) * falta
    C = reamostra(C, K)
    Nf = fora2(C)
    X, F, UV = [], [], []

    def anel(recuo, z):
        i0 = len(X)
        for k in range(K):
            p = C[k] - Nf[k] * recuo
            X.append([p[0], p[1], z])
        return i0

    perfil = [(0.0040, Z_CHAO), (0.0012, Z_CHAO + 0.0015), (0.0, Z_CHAO + 0.004), (0.0, Z_BEIRA - 0.003),
              (0.0010, Z_BEIRA - 0.0008), (0.0025, Z_BEIRA), (0.0055, Z_BEIRA), (0.0065, Z_BEIRA - 0.001),
              (0.0070, Z_PALMILHA + 0.0005), (0.0080, Z_PALMILHA)]
    comp = np.concatenate([[0], np.cumsum([math.hypot(perfil[i + 1][0] - perfil[i][0], perfil[i + 1][1] - perfil[i][1]) for i in range(len(perfil) - 1)])])
    comp = comp / comp[-1]
    aneis = [anel(r, z) for r, z in perfil]

    def uv_reg(reg, u, v):
        return [reg[0] + (reg[2] - reg[0]) * u, reg[1] + (reg[3] - reg[1]) * v]

    for i in range(len(aneis) - 1):
        for k in range(K):
            k2 = (k + 1) % K
            pa, pb, pc, pd = aneis[i] + k, aneis[i] + k2, aneis[i + 1] + k2, aneis[i + 1] + k
            ua, ub = k / K, (k + 1) / K
            F += [[pa, pb, pc], [pa, pc, pd]]
            UV += [[uv_reg(R_PAREDE, ua, comp[i]), uv_reg(R_PAREDE, ub, comp[i]), uv_reg(R_PAREDE, ub, comp[i + 1])],
                   [uv_reg(R_PAREDE, ua, comp[i]), uv_reg(R_PAREDE, ub, comp[i + 1]), uv_reg(R_PAREDE, ua, comp[i + 1])]]

    def plano(p, reg):
        q = (np.array(p[:2]) - c)
        return uv_reg(reg, 0.5 + (q @ b) * sx / 0.16, 0.5 + (q @ a) / 0.32)

    for i_anel, z, reg, para_cima in ((aneis[0], Z_CHAO, R_FUNDO, False), (aneis[-1], Z_PALMILHA, R_PALMILHA, True)):
        centro = len(X)
        pm = np.mean([X[i_anel + k][:2] for k in range(K)], axis=0)
        X.append([pm[0], pm[1], z])
        for k in range(K):
            k2 = (k + 1) % K
            tri = [centro, i_anel + k, i_anel + k2] if para_cima else [centro, i_anel + k2, i_anel + k]
            F.append(tri); UV.append([plano(X[t], reg) for t in tri])

    # a tira: um arco colado ao peito do pé, de uma beirada à outra
    meio = (C - Nf * 0.0040 - c)                         # o meio do topo da beirada, em coordenadas do pé
    mu, mw = meio @ a, meio @ b
    S = np.zeros((NT, M, 3))
    for i in range(NT):
        u = u0 + (u1 - u0) * (0.45 + 0.29 * i / (NT - 1))
        cruz = []
        for k in range(K):
            k2 = (k + 1) % K
            if (mu[k] - u) * (mu[k2] - u) <= 0 and mu[k] != mu[k2]:
                f = (u - mu[k]) / (mu[k2] - mu[k])
                cruz.append(mw[k] + f * (mw[k2] - mw[k]))
        w_hi, w_lo = max(cruz), min(cruz)
        o2 = c + a * u
        q0 = np.array([o2[0], o2[1], 0.012])
        linha = [np.array([*(o2 + b * w_hi), Z_BEIRA - 0.003])]
        for k in range(1, M - 1):
            th = math.radians(14 + 152 * (k - 1) / (M - 3))
            dire = np.array([*(b * math.cos(th)), math.sin(th)])
            orig = q0 + dire * 0.15
            loc, nor, fi, dist = E_corpo.ray_cast(Vector(orig), Vector(-dire), 0.15)
            linha.append((np.array(loc) if loc is not None else q0) + dire * 0.003)
        linha.append(np.array([*(o2 + b * w_lo), Z_BEIRA - 0.003]))
        L = np.array(linha)
        for _ in range(3):
            L[1:-1] += 0.5 * ((L[:-2] + L[2:]) / 2 - L[1:-1])
        for k in range(1, M - 1):
            loc, nor, fi, dist = E_corpo.find_nearest(Vector(L[k]))
            s = (L[k] - np.array(loc)).dot(np.array(nor))
            if s < 0.0028:
                L[k] += np.array(nor) * (0.0028 - s)
        S[i] = L
    # normal da tira (para fora do pé)
    du = np.gradient(S, axis=0); dk = np.gradient(S, axis=1)
    Ns = np.cross(dk, du); Ns /= np.maximum(np.linalg.norm(Ns, axis=2), 1e-12)[:, :, None]
    eixo = np.array([*(c + a * (u0 + (u1 - u0) * 0.6)), 0.012])
    if ((S - eixo) * Ns).sum() < 0:
        Ns = -Ns
    f0 = 0.001 / max((u1 - u0) * 0.29 / (NT - 1), 1e-6)
    linhas = [S[0] + (S[1] - S[0]) * f0, S[0] + Ns[0] * 0.0012, S[0] + Ns[0] * (ESP_TIRA - 0.0012),
              S[0] + (S[1] - S[0]) * f0 + Ns[0] * ESP_TIRA]
    linhas += [S[i] + Ns[i] * ESP_TIRA for i in range(1, NT - 1)]
    linhas += [S[-1] + (S[-2] - S[-1]) * f0 + Ns[-1] * ESP_TIRA, S[-1] + Ns[-1] * (ESP_TIRA - 0.0012), S[-1] + Ns[-1] * 0.0012,
               S[-1] + (S[-2] - S[-1]) * f0]
    linhas += [S[i] for i in range(NT - 2, 0, -1)]
    R = len(linhas)
    base = len(X)
    for L in linhas:
        X.extend(L.tolist())
    tira_ini = len(F)
    for r in range(R):
        r2 = (r + 1) % R
        for k in range(M - 1):
            pa, pb, pc, pd = base + r * M + k, base + r * M + k + 1, base + r2 * M + k + 1, base + r2 * M + k
            ua, ub, va, vb = k / (M - 1), (k + 1) / (M - 1), r / R, (r + 1) / R
            F += [[pa, pb, pc], [pa, pc, pd]]
            UV += [[uv_reg(R_TIRA, ua, va), uv_reg(R_TIRA, ub, va), uv_reg(R_TIRA, ub, vb)],
                   [uv_reg(R_TIRA, ua, va), uv_reg(R_TIRA, ub, vb), uv_reg(R_TIRA, ua, vb)]]
    X = np.array(X); F = np.array(F, np.int64); UV = np.array(UV)
    # as faces da tira olham para fora dela
    Ft_ = F[tira_ini:]
    fn = np.cross(X[Ft_[:, 1]] - X[Ft_[:, 0]], X[Ft_[:, 2]] - X[Ft_[:, 0]])
    miolo = (S + Ns * ESP_TIRA / 2).reshape(-1, 3).mean(0)
    # compara com a direção a partir do miolo local: usa a normal média das linhas de fora
    fora_ref = Ns.reshape(-1, 3).mean(0)
    topo_f = np.nonzero((X[Ft_].mean(1) @ fora_ref) > (miolo @ fora_ref) + ESP_TIRA * 0.3)[0]
    if len(topo_f) and (fn[topo_f] @ fora_ref).sum() < 0:
        F[tira_ini:] = F[tira_ini:][:, ::-1]; UV[tira_ini:] = UV[tira_ini:][:, ::-1]
    return X, F, UV, {'linhas': R, 'fora': [3 / R, (3 + NT - 1) / R], 'comprimento': float(u1 - u0), 'perfil': comp.tolist()}


partes = [alpercata('E'), alpercata('D')]
desloca = len(partes[0][0])
X = np.concatenate([partes[0][0], partes[1][0]])
F = np.concatenate([partes[0][1], partes[1][1] + desloca])
UV = np.concatenate([partes[0][2], partes[1][2]])
img = bpy.data.images.new('kaya_alpercatas_cor', 64, 64)
img.pixels.foreach_set(np.tile(np.array([0.33, 0.23, 0.16, 1.0], np.float32), 64 * 64))
mat = bpy.data.materials.new('alpercatas')
mat.use_nodes = True
tex = mat.node_tree.nodes.new('ShaderNodeTexImage'); tex.image = img
mat.node_tree.links.new(tex.outputs['Color'], mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
mat.node_tree.nodes.active = tex
mat.diffuse_color = (0.33, 0.23, 0.16, 1)
pecas['Alpercatas'] = faz('Alpercatas', X, F, UV, mat)
json.dump({'altura_sola': -Z_CHAO, 'regioes': {'parede': R_PAREDE, 'palmilha': R_PALMILHA, 'fundo': R_FUNDO, 'tira': R_TIRA},
           'tira': partes[0][3]}, open(os.path.join(OUT, 'k30_alpercatas.json'), 'w'), indent=1)
print('[k30] alpercatas: %d triângulos; sola de %.1f cm; a tira cobre %.1f cm do pé' % (len(F), -Z_CHAO * 100, partes[0][3]['comprimento'] * 0.29 * 100))

for o in list(pecas.values()) + [corpo]:
    for p in o.data.polygons:
        p.use_smooth = True
traje.hide_render = True
salva('k30.blend')

# ---- fotos ----
todos = [corpo] + list(pecas.values())
voltas('k30-junto', todos, modo='cor', vistas=('frente', 'esquerda', '3-4', 'costas'))
voltas('k30-forma', todos, modo='forma', vistas=('frente', '3-4', 'costas'))
voltas('k30-semcamisa', [corpo, pecas['Calca'], pecas['Alpercatas'], pecas['Cabelo']], modo='cor', vistas=('frente', 'costas'))
cab = (0, 0, 1.61)
for vista, de in (('frente', (0, -6, 0)), ('3-4', (3.6, -4.8, 0)), ('lado', (6, 0, 0)), ('costas', (0, 6, 0)), ('careca', (-3.6, -4.8, 0))):
    so = [corpo] if vista == 'careca' else todos
    foto('k30-cabeca-%s' % vista, Vector(cab) + Vector(de), cab, 0.40, res=(900, 900), modo='cor', so=so)
    foto('k30-cabeca-forma-%s' % vista, Vector(cab) + Vector(de), cab, 0.40, res=(900, 900), modo='forma', so=so)
for nome, alvo, de, larg in (('manga', (0.30, 0.06, 1.22), (2, -4, -3), 0.36), ('cintura', (0, 0, 1.02), (0, -6, -1), 0.60),
                             ('cintura-costas', (0, 0, 1.02), (0, 6, -1), 0.60), ('barra', (0.15, 0, 0.36), (2, -5, -2), 0.50),
                             ('pes', (0, -0.02, 0.06), (0, -6, 2.5), 0.60), ('pes-lado', (0.2, 0, 0.04), (6, -1, 0.6), 0.42),
                             ('pes-alto', (0.2, -0.02, 0.04), (0.5, -1.5, 6), 0.42), ('pes-dentro', (0.2, 0, 0.04), (-6, -1, 0.6), 0.42),
                             ('gola', (0, 0, 1.40), (0, -6, 2), 0.46), ('gola-costas', (0, 0, 1.42), (0, 6, 2), 0.46)):
    foto('k30-%s' % nome, Vector(alvo) + Vector(de), alvo, larg, res=(900, 900), modo='cor', so=todos)
    foto('k30-%s-forma' % nome, Vector(alvo) + Vector(de), alvo, larg, res=(900, 900), modo='forma', so=todos)
print('[k30] pronto')
