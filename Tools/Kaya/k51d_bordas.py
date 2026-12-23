"""Etapa 51d: bainhas e cós. Alisa os degraus rasgados da barra e do cós do calção, reconstrói o cós e o cordão da calça e
prepara a pintura das bordas pela posição real de cada ponto (a pintura é do k51e_pinta_bordas.py, em seguida).

  blender -b --factory-startup -P Tools/Kaya/k51d_bordas.py      (~20 s)
Lê k51b.blend; grava k51d.blend, k51d_juntas.json (cópia, para o k52) e k51d_bordas.npz.
"""
import bpy, bmesh, os, sys, json, math, shutil
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import kaya_gola

abre('k51b.blend'); O = bpy.data.objects
shutil.copyfile(os.path.join(OUT, 'k51b_juntas.json'), os.path.join(OUT, 'k51d_juntas.json'))
BORDAS = os.path.join(OUT, 'saida', 'bordas'); os.makedirs(BORDAS, exist_ok=True)
sai = {}


def suave(a, b, x):
    t = np.clip((np.asarray(x) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def fourier(th, y, ordem, w=None, voltas=6, teto=0.003):
    """Curva periódica lisa por y(th), que não se deixa levar por pontos fora."""
    def base(t):
        return np.stack([np.ones_like(t)] + [f(k * t) for k in range(1, ordem + 1) for f in (np.cos, np.sin)], 1)
    B = base(th); w = np.ones(len(th)) if w is None else w; p = w.copy()
    for _ in range(voltas):
        c = np.linalg.lstsq(B * p[:, None], y * p, rcond=None)[0]; e = np.abs(B @ c - y); p = w * np.minimum(1, teto / np.maximum(e, 1e-9))
    return lambda t: base(np.atleast_1d(np.asarray(t, float))) @ c


# ---------------- 1. o corpo: barra das pernas e cós do calção ----------------
corpo = O['corpo']; X, F, UV = le(corpo); n = len(X); A = arestas_np(F, n)
mf = np.zeros(len(F), np.int32); corpo.data.polygons.foreach_get('material_index', mf)
viz_g = np.bincount(A.ravel(), minlength=n).astype(float)


def tabela(L, th, z0, meia, nb=48):
    """Raio mediano por direção numa faixa de altura em volta de z0(th), como curva lisa."""
    t = np.linspace(-np.pi, np.pi, nb, endpoint=False); r = []
    for a in t:
        q = (np.abs(np.angle(np.exp(1j * (th - a)))) < 0.10) & (np.abs(L[:, 1] - z0(a)) < meia)
        r.append(np.median(L[q, 0]) if q.any() else np.nan)
    r = np.array(r); ok = np.isfinite(r)
    return fourier(t[ok], r[ok], 9, teto=0.004)


def alisa(sel, eixo, zc, meia, folga):
    """Refaz a faixa zc(th) +- meia como superfície lisa entre o raio de baixo e o de cima."""
    global X
    P = X[sel]; th = np.arctan2(P[:, 1] - eixo[1], P[:, 0] - eixo[0]); r = np.hypot(P[:, 0] - eixo[0], P[:, 1] - eixo[1]); L = np.stack([r, P[:, 2]], 1)
    lo = tabela(L, th, lambda a: zc(a)[0] - meia - folga, folga); hi = tabela(L, th, lambda a: zc(a)[0] + meia + folga, folga)
    s = P[:, 2] - zc(th); faixa = sel[np.abs(s) < meia]

    def raio(p):
        t_ = np.arctan2(p[:, 1] - eixo[1], p[:, 0] - eixo[0]); s_ = p[:, 2] - zc(t_)
        k = suave(-meia, meia, s_); return t_, lo(t_) * (1 - k) + hi(t_) * k, s_
    miolo = np.zeros(n, bool); miolo[faixa] = True
    for v in range(40):
        t_, rr, s_ = raio(X[faixa]); borda = suave(0, 0.004, meia - np.abs(s_))
        atual = np.hypot(X[faixa, 0] - eixo[0], X[faixa, 1] - eixo[1]); nr = atual * (1 - borda) + rr * borda
        X[faixa, 0] = eixo[0] + nr * np.cos(t_); X[faixa, 1] = eixo[1] + nr * np.sin(t_)
        if v == 39: break
        m = np.zeros_like(X); np.add.at(m, A[:, 0], X[A[:, 1]]); np.add.at(m, A[:, 1], X[A[:, 0]]); m /= np.maximum(viz_g, 1)[:, None]
        X[faixa] = 0.5 * X[faixa] + 0.5 * m[faixa]
    print('[k51d]   faixa de %d vértices alisada, altura %.3f..%.3f' % (len(faixa), zc(np.linspace(-3, 3, 60)).min(), zc(np.linspace(-3, 3, 60)).max()))


barra = {}
for sg, lado in ((1, 'Left'), (-1, 'Right')):
    perna = np.nonzero((X[:, 0] * sg > 0.004) & (X[:, 2] > 0.58) & (X[:, 2] < 0.80) & (np.abs(X[:, 0]) < 0.19))[0]
    baixo = perna[X[perna, 2] < 0.62]; eixo = 0.5 * (X[baixo, :2].min(0) + X[baixo, :2].max(0))
    P = X[perna]; th = np.arctan2(P[:, 1] - eixo[1], P[:, 0] - eixo[0]); r = np.hypot(P[:, 0] - eixo[0], P[:, 1] - eixo[1])
    t = np.linspace(-np.pi, np.pi, 48, endpoint=False); zz = np.arange(0.655, 0.712, 0.003); zd = []; pw = []
    for a in t:
        q = np.abs(np.angle(np.exp(1j * (th - a)))) < 0.10; prof = np.array([np.median(r[q & (np.abs(P[:, 2] - z) < 0.003)]) if (q & (np.abs(P[:, 2] - z) < 0.003)).any() else np.nan for z in zz])
        d = prof[2:] - prof[:-2]; k = int(np.nanargmax(d)); zd.append(zz[k + 1]); pw.append(max(d[k], 0.0005))
    zc = fourier(t, np.array(zd), 2, np.array(pw) / np.max(pw), teto=0.0015); barra[lado] = (eixo, zc)
    alisa(perna, eixo, zc, 0.015, 0.005)
tronco = np.nonzero((np.abs(X[:, 0]) < 0.185) & (X[:, 2] > 0.93) & (X[:, 2] < 1.06))[0]
eixo_t = 0.5 * (X[tronco, :2].min(0) + X[tronco, :2].max(0))
CINTURA = 1.0140; CENTRO_COS = 1.0000
alisa(tronco, eixo_t, lambda a: np.full(np.shape(np.atleast_1d(a)), CENTRO_COS), 0.034, 0.006)
corpo.data.vertices.foreach_set('co', X.ravel()); corpo.data.update()

def livre(objetos, G=1024, faces=None):
    """Mapa do atlas em blocos de 4 texels: True onde nenhuma face usa (com 2 blocos de folga)."""
    uso = np.zeros((G, G), bool)
    for o in objetos:
        _, _, uv = le(o); q = np.clip(uv if faces is None else uv[faces], 0, 1) * G
        for t in q:
            x0, y0 = np.floor(t.min(0)).astype(int); x1, y1 = np.ceil(t.max(0)).astype(int)
            if x1 - x0 <= 6 and y1 - y0 <= 6:
                uso[max(0, y0 - 2):y1 + 2, max(0, x0 - 2):x1 + 2] = True; continue
            gx, gy = np.meshgrid(np.arange(max(0, x0 - 2), min(G, x1 + 2)), np.arange(max(0, y0 - 2), min(G, y1 + 2)))
            a, b, c = t; s = np.sign((b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])) or 1; m = np.ones(gx.shape, bool)
            for u, v in ((a, b), (b, c), (c, a)):
                m &= s * ((v[0] - u[0]) * (gy + 0.5 - u[1]) - (v[1] - u[1]) * (gx + 0.5 - u[0])) / max(np.linalg.norm(v - u), 1e-9) > -3
            uso[gy[m], gx[m]] = True
    return ~uso


def reserva(w, h, M=None):
    """Um retângulo livre do atlas, em UV (u0, v0, u1, v1); w e h em blocos (1/1024 do lado)."""
    M = MAPA if M is None else M
    I = np.cumsum(np.cumsum(np.pad((~M).astype(np.int32), ((1, 0), (1, 0))), 0), 1)
    s = I[h:, w:] - I[:-h, w:] - I[h:, :-w] + I[:-h, :-w]; y, x = np.nonzero(s == 0)
    assert len(y), 'sem espaço livre no atlas para %d x %d' % (w, h)
    y, x = y[0], x[0]; M[max(0, y - 2):y + h + 2, max(0, x - 2):x + w + 2] = False
    return ((x + 1) / 1024, (y + 1) / 1024, (x + w - 1) / 1024, (y + h - 1) / 1024)


# a barra e o cós ganham lugar próprio na textura, desenrolados: as faces do degrau velho tinham quase nenhum texel
faixas = []
def desenrola(sel, eixo, valor, lo, hi, nt, tamanhos):
    """Faces de sel vão para nt tiras do atlas: u pela direção, v pelo valor (altura) entre lo e hi."""
    global UV
    for w_, h_ in tamanhos:
        guarda = MAPA_C.copy()
        try: tiras = [reserva(w_, h_, MAPA_C) for _ in range(nt)]; break
        except AssertionError: MAPA_C[:] = guarda
    else: raise AssertionError('atlas do corpo cheio')
    P = X[F[sel]]; c = P.mean(1); tc = np.arctan2(c[:, 1] - eixo[1], c[:, 0] - eixo[0]); k = np.clip(((tc + np.pi) / (2 * np.pi) * nt).astype(int), 0, nt - 1)
    th = np.arctan2(P[..., 1] - eixo[1], P[..., 0] - eixo[0]); th = tc[:, None] + np.angle(np.exp(1j * (th - tc[:, None])))
    a = (th + np.pi) / (2 * np.pi) * nt - k[:, None]; g = 0.10; R_ = np.array(tiras)[k]
    UV[sel, :, 0] = R_[:, :1] + (R_[:, 2:3] - R_[:, :1]) * (a + g) / (1 + 2 * g); UV[sel, :, 1] = R_[:, 1:2] + (R_[:, 3:4] - R_[:, 1:2]) * np.clip((valor - lo) / (hi - lo), 0, 1)
    fora_ = (a < -g) | (a > 1 + g); print('[k51d]   desenrolada: %d faces em %d tiras de %d x %d texels; %d cantos fora da tira' % (len(sel), nt, w_ * 2, h_ * 2, fora_.sum()))


# o que será pintado: faces do calção e a pele em volta das bordas, com a posição e, por vértice, a distância à barra
PF = X[F]; cf = PF.mean(1)
reg = (mf == 0) & (cf[:, 2] > 0.60) & (cf[:, 2] < 1.06) & (np.abs(cf[:, 0]) < 0.19)
perna_esq = cf[:, 0] > 0


def dist_barra(p):
    d = np.zeros(p.shape[:-1])
    for lado, sg in (('Left', 1), ('Right', -1)):
        e, zc = barra[lado]; m = p[..., 0] * sg > 0
        d[m] = p[m][:, 2] - zc(np.arctan2(p[m][:, 1] - e[1], p[m][:, 0] - e[0]))
    return d


usa = np.ones(len(F), bool); usa[mf != 0] = False
DB = dist_barra(PF); f_barra = {lado: np.nonzero((mf == 0) & (np.abs(DB).max(1) < 0.026) & (np.abs(cf[:, 0]) < 0.19) & (cf[:, 0] * sg > 0))[0] for lado, sg in (('Left', 1), ('Right', -1))}
f_cos = np.nonzero((mf == 0) & (PF[..., 2].min(1) > 0.966) & (PF[..., 2].max(1) < 1.032) & (np.abs(cf[:, 0]) < 0.185))[0]
for q in (*f_barra.values(), f_cos): usa[q] = False
MAPA_C = livre([corpo], faces=usa)
for lado in ('Left', 'Right'):
    q = f_barra[lado]; desenrola(q, barra[lado][0], DB[q], -0.026, 0.026, 4, ((150, 60), (130, 54), (110, 46), (96, 40), (80, 34)))
desenrola(f_cos, eixo_t, PF[f_cos][..., 2], 0.966, 1.032, 6, ((150, 74), (130, 64), (110, 54), (96, 46), (80, 40)))
corpo.data.uv_layers.active.data.foreach_set('uv', np.asarray(UV, np.float32).ravel()); corpo.data.update()
sai['corpo_uv'] = UV[reg]; sai['corpo_p'] = PF[reg].astype(np.float32)
sai['corpo_barra'] = dist_barra(PF[reg]).astype(np.float32); sai['corpo_cintura'] = (CINTURA - PF[reg][..., 2]).astype(np.float32)
lateral = []                                   # costura do lado: ângulo em volta do meio da perna, 0 para fora
for lado, sg in (('Left', 1), ('Right', -1)):
    e, _ = barra[lado]; lateral.append(np.arctan2(PF[reg][..., 1] - (e[1] + 0.002), (PF[reg][..., 0] - e[0] * 0.4) * sg))
sai['corpo_lado'] = np.where(PF[reg][..., 0] > 0, lateral[0], lateral[1]).astype(np.float32)

# ---------------- 2. a calça: cós e cordão novos ----------------
calca = O['Calca']; camisa = O['Camisa']


def ilhas(F, n):
    p = np.arange(n)
    e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]]])
    while True:                                 # propaga o menor rótulo
        m = np.minimum(p[e[:, 0]], p[e[:, 1]]); q = p.copy(); np.minimum.at(q, e[:, 0], m); np.minimum.at(q, e[:, 1], m); q = q[q]
        if (q == p).all():
            return p[F[:, 0]]
        p = q


Xc, Fc, UVc = le(calca); il = ilhas(Fc, len(Xc)); fora = np.zeros(len(Fc), bool); miudas = []
for i in np.unique(il):
    m = il == i; z = Xc[Fc[m]][..., 2]
    if m.sum() < 6000 and z.min() > 0.9: fora |= m                 # forro, vira e degrau velhos do cós
    elif m.sum() < 300: miudas.append(m)                            # viras das barras
vira = np.zeros(len(Fc), bool)
for m in miudas: vira |= m
MAPA = livre([O['Cabelo'], O['Camisa'], O['Calca']])


liso = {'calca': reserva(12, 12), 'camisa': reserva(12, 12)}
UVc[vira] = np.array([(liso['calca'][0] + liso['calca'][2]) / 2, (liso['calca'][1] + liso['calca'][3]) / 2])

# raio da calça por direção, em duas alturas, medido na malha velha
arv = BVHTree.FromPolygons([Vector(p) for p in Xc], [tuple(int(i) for i in f) for f in Fc])
Xs, Fs, UVs = le(camisa); arv_s = BVHTree.FromPolygons([Vector(p) for p in Xs], [tuple(int(i) for i in f) for f in Fs])
ec = np.array([-0.004, 0.008]); T = np.linspace(-np.pi, np.pi, 240, endpoint=False)


def raio_de(tree, z, a, dentro=False):
    d = np.array([np.cos(a), np.sin(a), 0]); o = np.array([ec[0], ec[1], z])
    h = tree.ray_cast(Vector(o + d * (0.04 if dentro else 0.30)), Vector(d if dentro else -d), 0.28)
    return np.nan if h[0] is None else np.hypot(h[0][0] - ec[0], h[0][1] - ec[1])


def curva(z, ordem=10, tira=None):
    r = np.array([np.nanmedian([raio_de(arv, zz, a) for zz in z]) for a in T]); ok = np.isfinite(r)
    if tira is not None: ok &= ~tira
    return fourier(T[ok], r[ok], ordem, teto=0.002)


laco = np.abs(np.angle(np.exp(1j * (T + np.pi / 2)))) < 0.33                 # onde o laço cobre a calça
Z_CORTE = 0.9835
r_corte = curva((Z_CORTE - 0.007, Z_CORTE - 0.009, Z_CORTE - 0.011), tira=laco); r_cos = curva((0.998, 1.003), 8)
seda = np.array([raio_de(arv_s, 1.000, a, True) for a in T])
Z_TOPO = 1.0190
bm = bmesh.new(); bm.from_mesh(calca.data)
# (a) tira o cós velho e corta a calça numa altura só
UVL = bm.loops.layers.uv.active; bm.faces.ensure_lookup_table()
for f in bm.faces:
    if vira[f.index]:
        for l in f.loops: l[UVL].uv = tuple(UVc[f.index][0])
bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.nonzero(fora)[0]], context='FACES')
bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, Z_CORTE), plane_no=(0, 0, 1), clear_outer=True)
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
bm.to_mesh(calca.data); bm.free(); calca.data.update()
Xc, Fc, UVc = le(calca)
# a boca do corte vai para o raio liso (menos o laço), para o cós nascer rente
th = np.arctan2(Xc[:, 1] - ec[1], Xc[:, 0] - ec[0]); r = np.hypot(Xc[:, 0] - ec[0], Xc[:, 1] - ec[1])
alvo = r_corte(th); w = suave(Z_CORTE - 0.016, Z_CORTE - 0.004, Xc[:, 2]) * (np.abs(r - alvo) < 0.012)
frente = suave(0.20, 0.36, np.abs(np.angle(np.exp(1j * (th + np.pi / 2))))); w *= np.maximum(frente, (Xc[:, 2] > Z_CORTE - 0.002) * 1.0)
nr = r + (alvo - r) * w; Xc[:, 0] = ec[0] + nr * np.cos(th); Xc[:, 1] = ec[1] + nr * np.sin(th)

for sg in (1, -1):                                                            # punhos da calça: nada pende abaixo da borda lisa
    m = np.nonzero((Xc[:, 0] * sg > 0) & (Xc[:, 2] < 0.40))[0]; P = Xc[m]; e_ = 0.5 * (P[:, :2].min(0) + P[:, :2].max(0)); a_ = np.arctan2(P[:, 1] - e_[1], P[:, 0] - e_[0])
    il_ = ilhas(Fc, len(Xc)); casca = np.zeros(len(Xc), bool); casca[np.unique(Fc[il_ == np.bincount(il_).argmax()])] = True
    t_ = np.linspace(-np.pi, np.pi, 72, endpoint=False); ze = np.array([P[casca[m] & (np.abs(np.angle(np.exp(1j * (a_ - q)))) < 0.09), 2].min() for q in t_]); fz = fourier(t_, ze, 5, teto=0.0008)
    novo = np.maximum(P[:, 2], fz(a_) + 0.0004); print('[k51d] punho: %d vértices subidos, até %.1f mm' % ((novo > P[:, 2] + 1e-6).sum(), 1000 * (novo - P[:, 2]).max())); Xc[m, 2] = novo
N_TIRAS = 8; NT = 288; tt = np.linspace(-np.pi, np.pi, NT, endpoint=False) + np.pi / 4; QUARTO = NT // N_TIRAS
rc = r_corte(tt); rt = r_cos(tt)
folga_s = np.interp(np.mod(tt + np.pi, 2 * np.pi), np.mod(T + np.pi, 2 * np.pi), np.where(np.isfinite(seda), seda, 1.0))
rt = np.minimum(rt, folga_s - 0.004)
fr = 0.0005 * np.sin(tt * 74) + 0.0003 * np.sin(tt * 47 + 1.3)               # franzido leve do cós
novos_X, novos_F, novos_UV, tipo = [], [], [], []
for w_, h_, hc in ((64, 34, 12), (60, 30, 12), (56, 28, 10), (52, 26, 10), (48, 24, 9), (44, 22, 9)):
    guarda = MAPA.copy()
    try:
        tiras = [reserva(w_, h_) for _ in range(N_TIRAS)]; tiras_c = [reserva(w_, hc) for _ in range(N_TIRAS)]; no = reserva(18, 12)
        print('[k51d] tiras do cós: %d x %d texels' % (w_ * 4, h_ * 4)); break
    except AssertionError:
        MAPA[:] = guarda


def tubo(perfis, tiras_, k0):
    """Malha de perfis (NT x K x 3) fechada em volta, uma tira de textura por quarto de volta. O sentido é conferido por fora."""
    P = np.array(perfis); K = P.shape[1]; base = sum(len(x) for x in novos_X) + len(Xc)
    novos_X.append(P.reshape(-1, 3)); fs, us = [], []
    comp = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P.mean(0) * 0 + P[0], axis=0), axis=1))]; comp = comp / comp[-1]
    for i in range(NT):
        q = i // QUARTO; u0, v0, u1, v1 = tiras_[q]; a0 = u0 + (u1 - u0) * (i - q * QUARTO) / QUARTO; a1 = u0 + (u1 - u0) * (i - q * QUARTO + 1) / QUARTO; j = (i + 1) % NT
        for k in range(K - 1):
            b0 = v0 + (v1 - v0) * comp[k]; b1 = v0 + (v1 - v0) * comp[k + 1]
            a, b, c, d = base + i * K + k, base + j * K + k, base + j * K + k + 1, base + i * K + k + 1
            fs += [(a, b, c), (a, c, d)]; us += [((a0, b0), (a1, b0), (a1, b1)), ((a0, b0), (a1, b1), (a0, b1))]
    novos_F.append(np.array(fs)); novos_UV.append(np.array(us)); tipo.append(np.full(len(fs), k0))


dirs = np.stack([np.cos(tt), np.sin(tt)], 1)


def ponto(r, z):
    return np.stack([ec[0] + r * dirs[:, 0], ec[1] + r * dirs[:, 1], np.full(NT, z) if np.isscalar(z) else z], 1)


# cós: por fora de baixo para cima, vira arredondada, por dentro até embaixo
def mistura(k): return rc * (1 - k) + rt * k
perf = []
for z, k, dr in ((Z_CORTE - 0.0005, 0, -0.0010), (0.9880, 0.15, 0.0004), (0.9925, 0.45, 0.0008), (0.9980, 0.8, 0.0008), (1.0040, 1, 0.0006), (1.0110, 1, 0.0004), (Z_TOPO - 0.0012, 1, 0.0002), (Z_TOPO, 1, -0.0008),
                 (Z_TOPO - 0.0004, 1, -0.0020), (Z_TOPO - 0.0030, 1, -0.0026), (1.0060, 1, -0.0028), (0.9925, 0.5, -0.0030)):
    perf.append(ponto(mistura(k) + dr + (fr if dr > 0 else 0), z))
tubo(np.stack(perf, 1), tiras, 1)
# cordão
RC = 0.0036; ZC = Z_CORTE + 0.0008; cen = rc + 0.0016
tubo(np.stack([ponto(cen + RC * math.cos(a), ZC + 1.12 * RC * math.sin(a)) for a in np.linspace(-0.75 * math.pi, 0.75 * math.pi, 11)], 1), tiras_c, 2)
# nó: uma almofadinha achatada sobre o encontro das alças
frente_i = int(np.argmin(np.abs(np.angle(np.exp(1j * (tt + np.pi / 2)))))); xl = Xc[(r - alvo > 0.003) & (Xc[:, 2] > Z_CORTE - 0.012) & (Xc[:, 1] < -0.08) & (np.abs(Xc[:, 0]) < 0.03)]
xn = float(np.median(xl[:, 0])) if len(xl) else -0.004
print('[k51d] nó em x %.4f, %d vértices do laço no alto' % (xn, len(xl)))
cn = np.array([xn, ec[1] - float(r_corte(-np.pi / 2)[0]) - 0.0040, Z_CORTE - 0.0010]); U_, V_ = 20, 12; base = sum(len(x) for x in novos_X) + len(Xc); P, fs, us = [], [], []
for j in range(V_ + 1):
    ph = -math.pi / 2 + math.pi * j / V_
    for i in range(U_ + 1):
        a = 2 * math.pi * i / U_; s = math.copysign(abs(math.cos(ph)) ** 0.75, 1)
        P.append(cn + np.array([0.0078 * s * math.cos(a), 0.0048 * s * math.sin(a), 0.0062 * math.copysign(abs(math.sin(ph)) ** 0.85, math.sin(ph)) + 0.0010 * math.cos(2 * a) * s]))
for j in range(V_):
    for i in range(U_):
        a, b, c, d = [base + jj * (U_ + 1) + ii for jj, ii in ((j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i))]
        t = [(no[0] + (no[2] - no[0]) * ii / U_, no[1] + (no[3] - no[1]) * jj / V_) for jj, ii in ((j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i))]
        if j > 0: fs.append((a, b, c)); us.append((t[0], t[1], t[2]))
        if j < V_ - 1: fs.append((a, c, d)); us.append((t[0], t[2], t[3]))
novos_X.append(np.array(P)); novos_F.append(np.array(fs)); novos_UV.append(np.array(us)); tipo.append(np.full(len(fs), 3))
XX = np.concatenate([Xc] + novos_X)
for k, f in enumerate(novos_F):                                               # sentido das faces: para fora
    p = XX[f]; nf = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]); m = p.mean(1)
    if k == 0: ref = m[:len(m) // 8 * 0 + 6].mean(0); d0 = np.r_[(ref - np.r_[ec, 0])[:2], 0]; troca = (nf[2] @ d0) < 0
    elif k == 1: ang = np.arctan2(m[:, 1] - ec[1], m[:, 0] - ec[0]); rr = np.interp(np.mod(ang + np.pi, 2 * np.pi), np.sort(np.mod(tt + np.pi, 2 * np.pi)), cen[np.argsort(np.mod(tt + np.pi, 2 * np.pi))]); q = np.stack([ec[0] + rr * np.cos(ang), ec[1] + rr * np.sin(ang), np.full(len(m), ZC)], 1); troca = ((nf * (m - q)).sum(1) < 0).mean() > 0.5
    else: troca = ((nf * (m - cn)).sum(1) < 0).mean() > 0.5
    if troca: novos_F[k] = f[:, ::-1]; novos_UV[k] = novos_UV[k][:, ::-1]
FF = np.concatenate([Fc] + novos_F); UU = np.concatenate([UVc] + novos_UV); TI = np.concatenate([np.zeros(len(Fc), np.int64)] + tipo)
mat = calca.data.materials[0]; nova = faz('Calca', XX, FF, UU, mat)
print('[k51d] calça: %d triângulos (cós %d, cordão %d, nó %d)' % (len(FF), len(novos_F[0]), len(novos_F[1]), len(novos_F[2])))
NN = normais_np(XX, FF)
# o que se pinta na calça: a casca perto do cós e do laço, e as peças novas
th = np.arctan2(XX[:, 1] - ec[1], XX[:, 0] - ec[0]); r = np.hypot(XX[:, 0] - ec[0], XX[:, 1] - ec[1])
velhas = np.nonzero(TI == 0)[0]; cf = XX[FF[velhas]].mean(1); perto = velhas[(cf[:, 2] > 0.865)]
sai['calca_uv'] = UU[perto]; sai['calca_p'] = XX[FF[perto]].astype(np.float32)
# quanto cada ponto sai da calça lisa: o laço (raio de referência por direção e altura, sem o laço)
av = BVHTree.FromPolygons([Vector(p) for p in XX], [tuple(int(i) for i in f) for f in FF[velhas]])
GP = 0.0015; gx = np.arange(xn - 0.075, xn + 0.075, GP); gz = np.arange(0.872, Z_CORTE - 0.0005, GP)
hf = np.array([[(lambda h: np.nan if h[0] is None else -h[0][1])(av.ray_cast(Vector((x, -0.35, z_)), Vector((0, 1, 0)), 0.34)) for x in gx] for z_ in gz])
gX, gZ = np.meshgrid((gx - xn) / 0.05, (gz - 0.93) / 0.05); B_ = np.stack([gX ** i * gZ ** j for i in range(5) for j in range(3)], -1); ok = np.isfinite(hf); p = np.ones(ok.sum())
for _ in range(25):                                                           # o laço, que sai para fora, quase não conta
    c = np.linalg.lstsq(B_[ok] * p[:, None], hf[ok] * p, rcond=None)[0]; p = np.where(hf[ok] - B_[ok] @ c > 0.0006, 0.05, 1.0)
res_ = np.where(ok, hf - B_ @ c, 0.0); e = np.clip(res_, -0.004, 0.006)


def filtro(a, n, f, eixo_):
    q = np.pad(a, [(n, n) if k == eixo_ else (0, 0) for k in (0, 1)], 'edge'); return f(np.stack([np.roll(q, d, eixo_) for d in range(-n, n + 1)]), 0)[tuple(slice(n, -n) if k == eixo_ else slice(None) for k in (0, 1))]


chao = filtro(filtro(e, 7, np.min, 1), 2, np.min, 0)                          # abertura: 21 mm de largura engole os cordões
chao = filtro(filtro(chao, 7, np.max, 1), 2, np.max, 0)
for _ in range(3): chao = filtro(filtro(chao, 2, np.mean, 1), 2, np.mean, 0)
chao = np.minimum(chao, 0.0015) + B_ @ c


def saliencia(i):
    P_ = XX[i]; a = np.clip((P_[:, 0] - gx[0]) / GP, 0, len(gx) - 1.001); b = np.clip((P_[:, 2] - gz[0]) / GP, 0, len(gz) - 1.001); a0, b0 = a.astype(int), b.astype(int); fa, fb = a - a0, b - b0
    ref = (chao[b0, a0] * (1 - fa) + chao[b0, a0 + 1] * fa) * (1 - fb) + (chao[b0 + 1, a0] * (1 - fa) + chao[b0 + 1, a0 + 1] * fa) * fb
    return np.where((np.abs(P_[:, 0] - xn) < 0.07) & (P_[:, 1] < -0.05), -P_[:, 1] - ref, 0.0)


np.save(os.path.join(OUT, '_laco.npy'), hf - chao)
sai['calca_sai'] = saliencia(FF[perto].ravel()).reshape(-1, 3).astype(np.float32)
sai['calca_n'] = NN[FF[perto]].astype(np.float32); sai['calca_eixo'] = np.r_[ec, Z_CORTE, xn]
sai['tiras_cos'] = np.array(tiras); sai['tiras_cordao'] = np.array(tiras_c); sai['no'] = np.array(no); sai['liso_calca'] = np.array(liso['calca']); sai['liso_camisa'] = np.array(liso['camisa'])

# ---------------- 3. a camisa: a gola e as viras ----------------
il = ilhas(Fs, len(Xs))
for i in np.unique(il):
    m = il == i; z = Xs[Fs[m]][..., 2]
    if m.sum() < 340:
        UVs[m] = np.array([(liso['camisa'][0] + liso['camisa'][2]) / 2, (liso['camisa'][1] + liso['camisa'][3]) / 2])
casca = np.zeros(len(Xs), bool); casca[np.unique(Fs[il == np.bincount(il).argmax()])] = True          # bainha: nada pende abaixo da borda
m = np.nonzero((Xs[:, 2] < 1.02))[0]; a_ = np.arctan2(Xs[m, 1] - ec[1], Xs[m, 0] - ec[0]); t_ = np.linspace(-np.pi, np.pi, 96, endpoint=False)
ze = np.array([Xs[m][casca[m] & (np.abs(np.angle(np.exp(1j * (a_ - q)))) < 0.07), 2].min() for q in t_]); fz = fourier(t_, ze, 9, teto=0.0008)
novo = np.maximum(Xs[m, 2], fz(a_) + 0.0003); print('[k51d] bainha da camisa: %d vértices subidos, até %.1f mm' % ((novo > Xs[m, 2] + 1e-6).sum(), 1000 * (novo - Xs[m, 2]).max())); Xs[m, 2] = novo
camisa.data.vertices.foreach_set('co', Xs.ravel())
uvs_flat = np.asarray(UVs, np.float32).ravel(); camisa.data.uv_layers.active.data.foreach_set('uv', uvs_flat); camisa.data.update()
faixa_vies = reserva(18, 24);     # larga: de longe a textura é lida em blocos, e numa faixa estreita entrava a cor vizinha
camisa, beira, vies = kaya_gola.faz(camisa, corpo, faixa_vies, ilhas); sai['vies'] = np.array(faixa_vies); Xs, Fs, UVs = le(camisa)
alto = np.nonzero(Xs[:, 2] > 1.28)[0]; dg = np.full(len(Xs), 1.0)
for q in np.array_split(alto, 40): dg[q] = np.linalg.norm(Xs[q][:, None] - beira[None], axis=2).min(1)
m = (dg[Fs].min(1) < 0.036) & (np.abs(UVs - UVs[:, :1]).max((1, 2)) > 0) & ~vies[Fs].any(1)
sai['gola_linha'] = beira.astype(np.float32); sai['camisa_uv'] = UVs[m]; sai['camisa_gola'] = dg[Fs[m]].astype(np.float32); sai['camisa_p'] = Xs[Fs[m]].astype(np.float32)
print('[k51d] gola: %d faces a repintar' % m.sum())
np.savez_compressed(os.path.join(OUT, 'k51d_bordas.npz'), **sai)


# ---------------- 4. sem facetas: mais malha onde há curva ou dobra ----------------
def parte_arestas(X, F, U, limite, G=None, livre=None, curva=False, V=None):
    """Divide as arestas mais longas que 'limite' (metros, ou uma função do ponto médio). Cada face se parte pela aresta
    mais longa dela, quando ela também é a mais longa da vizinha: assim os triângulos nunca degeneram. G são rótulos das
    faces, que passam às filhas; 'livre' diz por rótulo quem pode mudar; com 'curva' o ponto novo fica no arco da superfície
    (verdadeiro, ou uma função do ponto médio que diz quanto, de 0 a 1).
    V são rótulos dos vértices: o ponto novo só recebe um rótulo se as duas pontas o têm."""
    G = np.zeros(len(F), np.int32) if G is None else G
    for _ in range(80):
        n = len(X); E = np.stack([F, np.roll(F, -1, 1)], 2); c = np.linalg.norm(X[E[..., 0]] - X[E[..., 1]], axis=2)
        c = c / (limite((X[E[..., 0]] + X[E[..., 1]]) / 2) if callable(limite) else limite)
        chave = E.min(2).astype(np.int64) * n + E.max(2); c = c + chave % 9973 * 1e-10
        k = c.argmax(1); T_ = np.arange(len(F)); ke = chave[T_, k]; u, inv = np.unique(ke, return_inverse=True); votos = np.bincount(inv); todos, quantas = np.unique(chave, return_counts=True)
        vale = (votos == quantas[np.searchsorted(todos, u)]) & (np.bincount(inv, c[T_, k]) / votos > 1)
        if livre is not None: vale &= np.bincount(inv, ~livre[G]) == 0
        if not vale.any(): break
        parte = vale[inv]; idx = np.cumsum(vale) - 1; f = np.nonzero(parte)[0]; kk = k[f]; a, b, d = F[f, kk], F[f, (kk + 1) % 3], F[f, (kk + 2) % 3]; m = n + idx[inv[f]]
        ua, ub, ud = U[f, kk], U[f, (kk + 1) % 3], U[f, (kk + 2) % 3]; um = (ua + ub) / 2
        pa, pb = X[u[vale] // n], X[u[vale] % n]; novo = (pa + pb) / 2
        if curva:                               # meia altura até os planos tangentes das duas pontas: o ponto do arco
            N = normais_np(X, F); na, nb = N[u[vale] // n], N[u[vale] % n]
            sobe = -0.25 * (na * ((novo - pa) * na).sum(1, keepdims=True) + nb * ((novo - pb) * nb).sum(1, keepdims=True))
            quanto = curva(novo)[:, None] if callable(curva) else 1.0
            novo = novo + sobe * ((na * nb).sum(1, keepdims=True) > 0.5) * quanto
        X = np.concatenate([X, novo]); fica = ~parte
        if V is not None: va, vb = V[u[vale] // n], V[u[vale] % n]; V = np.concatenate([V, np.where(np.abs(va - vb) < 1e-4, va, 0)])
        F = np.concatenate([F[fica], np.stack([a, m, d], 1), np.stack([m, b, d], 1)]); U = np.concatenate([U[fica], np.stack([ua, um, ud], 1), np.stack([um, ub, ud], 1)]); G = np.concatenate([G[fica], G[f], G[f]])
    return X, F, U, G, V


def alisa_cabelo(o, limite=0.0058, voltas=130):
    """Divide as arestas longas e alisa as mechas grossas sem perder volume (Taubin); pontas e fios finos não mudam."""
    X, F, U = le(o); antes = len(F); X, F, U, _, _ = parte_arestas(X, F, U, limite)
    nome, mat = o.name, o.data.materials[0]; o = faz(nome, X, F, U, mat)
    X, F, _ = le(o); n = len(X); A = arestas_np(F, n); N = normais_np(X, F); gr = np.maximum(np.bincount(A.ravel(), minlength=n), 1).astype(float)
    # vértices no mesmo lugar (emendas de UV) andam juntos
    _, junto = np.unique(np.round(X / 1e-6).astype(np.int64), axis=0, return_inverse=True); junto = junto.ravel()
    arv = BVHTree.FromPolygons([Vector(p) for p in X], [tuple(int(i) for i in f) for f in F]); gros = np.zeros(n)
    for v in range(n):
        h = arv.ray_cast(Vector(X[v] - N[v] * 0.0004), Vector(-N[v]), 0.05); gros[v] = 0.05 if h[0] is None else h[3]

    def media(a):
        m = np.zeros((n,) + a.shape[1:]); np.add.at(m, A[:, 0], a[A[:, 1]]); np.add.at(m, A[:, 1], a[A[:, 0]])
        return m / (gr[:, None] if a.ndim > 1 else gr)
    w = suave(0.009, 0.022, gros)
    for _ in range(8): w = np.minimum(w, media(w)) * 0.5 + media(w) * 0.5
    cg = np.maximum(np.bincount(junto), 1).astype(float); Y = X.copy()
    for k in range(voltas):
        for passo in (0.55, -0.565):
            Y = Y + passo * w[:, None] * (media(Y) - Y)
            m = np.stack([np.bincount(junto, Y[:, c]) for c in range(3)], 1) / cg[:, None]; Y = m[junto]
    o.data.vertices.foreach_set('co', Y.ravel()); o.data.update()
    for p in o.data.polygons: p.use_smooth = True
    d = np.linalg.norm(Y - X, axis=1); print('[k51d] cabelo: %d -> %d triângulos; andou até %.1f mm, média %.2f mm; %.0f%% alisado' % (antes, len(F), d.max() * 1000, d.mean() * 1000, 100 * (w > 0.5).mean()))


J = json.load(open(os.path.join(OUT, 'k51d_juntas.json')))['juntas']


def adensa_corpo(o):
    """Cotovelos e joelhos fecham quase todo o arco e pedem malha fina; ombros, quadris, cintura e pescoço, média."""
    X, F, U = le(o); antes = len(F); G = np.zeros(len(F), np.int32); o.data.polygons.foreach_get('material_index', G)
    mats = [m for m in o.data.materials]; nome = o.name; pele = np.array([m.name == 'pele' for m in mats])
    onde = [(k, r, lim) for l in ('Left', 'Right') for k, r, lim in ((l + 'ForeArm', 0.075, 0.0044), (l + 'Leg', 0.100, 0.0065), (l + 'Arm', 0.120, 0.0090), (l + 'UpLeg', 0.150, 0.0110))]
    onde += [('Neck', 0.080, 0.0090), ('Spine', 0.180, 0.0120)]

    def limite(M):
        L = np.full(M.shape[:-1], 0.0160)
        for k, r, lim in onde:
            L = np.minimum(L, lim + (0.0160 - lim) * suave(0.8 * r, 1.3 * r, np.linalg.norm(M - np.array(J[k]), axis=-1)))
        return L
    nomes = [g.name for g in o.vertex_groups]; V = np.stack([grupo(o, g) for g in nomes], 1) if nomes else None

    def arco(M):                                # junto dos degraus da barra e do cós do calção a normal vira de repente: lá, reto
        d = np.minimum(np.abs(dist_barra(M)), np.abs(CINTURA - M[..., 2])); d = np.where(np.abs(M[..., 0]) < 0.20, d, 1.0)
        d = np.minimum(d, np.where(np.abs(M[..., 0]) < 0.20, np.abs(CINTURA - 0.022 - M[..., 2]), 1.0))
        return suave(0.010, 0.022, d)
    X, F, U, G, V = parte_arestas(X, F, U, limite, G, pele, curva=arco, V=V)
    c = faz(nome, X, F, U)
    for i, g in enumerate(nomes): grupo(c, g, V[:, i])
    for m in mats: c.data.materials.append(m)
    c.data.polygons.foreach_set('material_index', G.astype(np.int32)); c.data.update()
    e = np.sort(np.stack([F, np.roll(F, -1, 1)], 2).reshape(-1, 2), 1); _, q = np.unique(e, axis=0, return_counts=True)
    print('[k51d] corpo: %d -> %d triângulos; arestas abertas %d' % (antes, len(F), int((q == 1).sum())))


import kaya_cabelo
import kaya_orelha
alisa_cabelo(O['Cabelo'])
kaya_cabelo.limpa(O['Cabelo'])
kaya_cabelo.fecha_pontas(O['Cabelo'], O['corpo'])
adensa_corpo(O['corpo'])
kaya_orelha.alisa(O['corpo']); kaya_orelha.linhas(O['corpo'])
for im in bpy.data.images:
    b = os.path.basename(bpy.path.abspath(im.filepath))
    if b in ('kaya_corpo_cor.png', 'kaya_traje_cor.png'):
        if not os.path.exists(os.path.join(BORDAS, b)): shutil.copyfile(os.path.join(OUT, 'saida', b), os.path.join(BORDAS, b))
        im.filepath = os.path.join(BORDAS, b); im.reload()
kaya_cabelo.tinta(O['Cabelo'], O['corpo'], [im for im in bpy.data.images if 'kaya_traje_cor' in im.filepath or 'traje' in im.name][0])
# na dobra da gola o contorno do jogo se enterra na pele e sai tracejado: ali ele some (alfa 0) e a linha é a pintada
cor_g = np.ones((len(camisa.data.vertices), 4), np.float32); cor_g[:, 3] = kaya_gola.contorno(camisa, beira, vies)
camisa.data.color_attributes.new(kaya_cabelo.COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor_g.ravel())
salva('k51d.blend'); print('[k51d] pronto')
