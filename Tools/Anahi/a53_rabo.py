"""a53b: o rabo de cavalo da Anahí, do modelo Meshy do dono (Art/Meshy/anahi_rabo, 30/12/2026). Assenta o modelo na cabeça dela, separa o rabo em seis cadeias de ossos em
volta do eixo dele, do elástico às pontas, e dá ossos às duas mechas das têmporas e à barra da franja. Toma o lugar de a53_solta.py (o cabelo solto, que fica como receita).
Lê a40.blend e cabelo.npz (a53_rabo_reduz.py); sai a53.blend e a53.json. O cabelo de cada chapéu se faz com o chapéu (an_chapeu.py)."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, bpy, json, os, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
t0 = time.time()
def diz(*a): print('[a53b]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
sv = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))
RELEVO = .00020                                               # o relevo do modelo (m) que já é sulco fundo ou crista cheia
un1 = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)
SAI = os.environ.get('ANAHI_OUT', A.OUT)                       # ANAHI_OUT: grava em outra pasta, para provar sem mexer no que vale
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a40.blend'); O = bpy.data.objects; arm = O['Anahi']
# ================= assentar: escala única, a do crânio dela com 12 a 15 mm de cabelo por cima; o elástico fica no alto da cabeça
S, T = 7.7, np.array([0., .048, 1.183]); z = np.load(A.RAIZ + '/Art/Meshy/anahi_rabo/cabelo.npz'); X = z['X'].astype(float) * S + T; F = z['F']; parte = z['parte']; fio = z['fio'].astype(float); n = len(X)
KF = max(1., len(F) / 86000)                                  # quantas vezes a malha é mais fina do que a das primeiras medidas: um alisamento de k voltas ali pede k * KF aqui
rabo, casco, franja, liga = (parte == i for i in range(4))
def vizinhos(F, n): E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); return E, np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]
E, gr = vizinhos(F, n)
def lap(Y): return np.stack([np.bincount(E[:, 0], Y[E[:, 1], a], n) + np.bincount(E[:, 1], Y[E[:, 0], a], n) for a in range(Y.shape[1])], 1) / gr
RX, RF = U.co(O['Anahi_Rosto']), U.tris(O['Anahi_Rosto'])[0]; pele = BVHTree.FromPolygons(RX.tolist(), RF.tolist())
# o avesso da franja e do casco, que no modelo fechava a peça por dentro da cabeça, aparecia no meio da testa como uma placa: sai o que nasceu dentro da pele
dentro = np.zeros(n, bool)
cen = np.array([0, -.010, 1.555]); dr = un1((X - cen) * [1, 1, .6]); N0 = np.zeros_like(X); fn = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); [np.add.at(N0, F[:, j], fn) for j in range(3)]; N0 = un1(un1(N0) + lap(un1(N0)))
for i in np.nonzero((casco | franja) & (X[:, 2] > 1.42))[0]:
    q, nn, _, d = pele.find_nearest(Vector(X[i])); s = d if (Vector(X[i]) - q).dot(nn) >= 0 else -d; olha = N0[i] @ np.array(nn)
    if s < -.004 or s < (.012 if casco[i] and X[i, 2] < 1.535 else .003) and olha < -.2: dentro[i] = True; continue
    if abs(X[i, 0]) < .070 and X[i, 2] > 1.50: h_ = pele.ray_cast(Vector(X[i]), Vector(dr[i]), .15); dentro[i] = h_[0] is not None and h_[3] > .003 and h_[1].dot(Vector(dr[i])) > 0       # sob a testa, o osso mais perto pode ser o da órbita: quem decide é o raio
fica = ~dentro[F].any(1); ilha = np.arange(n)
while True:                                                    # e os cacos que sobram soltos
    m_ = ilha[F].min(1); m_[~fica] = n; novo = ilha.copy(); [np.minimum.at(novo, F[fica][:, j], m_[fica]) for j in range(3)]; novo = novo[novo]
    if (novo == ilha).all(): break
    ilha = novo
fica &= np.bincount(ilha, minlength=n)[ilha[F[:, 0]]] > 40 * KF; us = np.unique(F[fica]); novo = -np.ones(n, int); novo[us] = np.arange(len(us)); F = novo[F[fica]]; X, parte, fio = X[us], parte[us], fio[us]; n = len(X); rabo, casco, franja, liga = (parte == i for i in range(4)); E, gr = vizinhos(F, n); diz('avesso: saem %d pontos' % dentro.sum())
def alisa_beira(X, v):
    """a borda de um corte segue os triângulos e aparece em dentes sobre a pele: vira uma linha corrida, e o que está em volta vai junto"""
    e = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); e, q = np.unique(e, axis=0, return_counts=True); e = e[q == 1]; g = np.bincount(e.ravel(), minlength=n); b_ = v & (g == 2); Y = X.copy()
    for _ in range(int(16 * KF)): m = np.stack([np.bincount(e[:, 0], Y[e[:, 1], a], n) + np.bincount(e[:, 1], Y[e[:, 0], a], n) for a in range(3)], 1) / np.maximum(g, 1)[:, None]; Y[b_] = .5 * Y[b_] + .5 * m[b_]
    dl = Y - X; dl *= np.minimum(1, .003 / np.maximum(np.linalg.norm(dl, axis=1), 1e-9))[:, None]; T_ = dl.copy()          # sem abrir fresta em volta da orelha
    for _ in range(int(8 * KF ** .5)): T_ = .92 * lap(T_); T_[b_] = dl[b_]
    T_[g > 2] = 0; diz('beira: %d pontos, até %.1f mm' % (b_.sum(), 1e3 * np.linalg.norm(dl, axis=1).max())); return X + T_
X = alisa_beira(X, casco | franja)
# as orelhas ficam livres: os fios finos do modelo que caíam sobre elas se recolhem para baixo da franja, e a mecha da têmpora passa pela frente do lóbulo
def pedacos(ok):
    f_ = F[ok[F].all(1)]; il = np.arange(n)
    while True:
        m_ = il[f_].min(1); nv = il.copy(); [np.minimum.at(nv, f_[:, j], m_) for j in range(3)]; nv = nv[nv]
        if (nv == il).all(): return [np.nonzero((il == r) & ok)[0] for r in np.unique(il[f_])]
        il = nv
finos = np.zeros(n, bool)
def acha_finos(sg):
    for zc in (1.5535, 1.5515, 1.5500, 1.5485, 1.5470, 1.5455, 1.527):
        for v in pedacos(franja & ~finos & (X[:, 2] < zc) & (X[:, 0] * sg > .070)):
            topo_ = X[v, 2].max(); la = np.ptp(X[v[X[v, 2] > topo_ - .003], 1])
            if la < .006 and X[v, 1].min() > -.075 and topo_ > 1.52 and X[v, 2].min() > 1.49: finos[v] = True
for sg in (1, -1):
    acha_finos(sg)
    v = np.nonzero(franja & ~finos & (X[:, 0] * sg > .055) & (X[:, 2] < 1.552) & (X[:, 1] < .0))[0]; H = np.linspace(1.43, 1.552, 40); lo, hi = (np.array([np.quantile(X[v[np.abs(X[v, 2] - k) < .005], 1], q_) if (np.abs(X[v, 2] - k) < .005).sum() > 5 else np.nan for k in H]) for q_ in (0, 1))
    quer = np.interp(H, [1.43, 1.480, 1.500, 1.552], [-.012, -.024, -.029, -.029]); falta = np.nan_to_num(np.clip(hi - quer, 0, None)) * (1 - sv(H, 1.541, 1.552))
    for _ in range(4): falta[1:-1] = .5 * falta[1:-1] + .25 * (falta[:-2] + falta[2:])
    k = np.clip((X[v, 1] - np.interp(X[v, 2], H, np.nan_to_num(lo, nan=-.05))) / np.maximum(np.interp(X[v, 2], H, np.nan_to_num(hi - lo, nan=.03)), .004), 0, 1); X[v, 1] -= np.interp(X[v, 2], H, falta) * (.45 + .55 * k); diz('orelha %+d: %d pontos de fio fino saem; a mecha vai até %.1f mm para a frente' % (sg, (finos & (X[:, 0] * sg > 0)).sum(), 1e3 * falta.max()))
for sg in (1, -1): acha_finos(sg)
for v in pedacos((casco | franja) & ~finos & ~(franja & (np.abs(X[:, 0]) > .085) & (X[:, 1] > -.010) & (X[:, 2] < 1.5575))): finos[v] |= len(v) < 120 * KF and np.abs(X[v, 0]).mean() > .06       # e as lascas soltas junto da orelha
fica = ~(finos | franja & (np.abs(X[:, 0]) > .085) & (X[:, 1] > -.010) & (X[:, 2] < 1.5575))[F].any(1); us = np.unique(F[fica]); novo = -np.ones(n, int); novo[us] = np.arange(len(us)); F = novo[F[fica]]; X, parte, fio = X[us], parte[us], fio[us]; n = len(X); rabo, casco, franja, liga = (parte == i for i in range(4)); E, gr = vizinhos(F, n)
# nada do casco e da franja dentro da pele: o que encosta sai pelo raio da cabeça, e a vizinhança vai junto
dr = un1((X - cen) * [1, 1, .6]); perto = np.nonzero(~rabo & ~liga & (X[:, 2] > 1.42))[0]
for volta in range(6):
    T0 = np.zeros((n, 1))
    for i in perto:
        q, nn, _, d = pele.find_nearest(Vector(X[i])); s = d if (Vector(X[i]) - q).dot(nn) >= 0 else -d; T0[i] = max(0, (.0075 if X[i, 1] < -.060 else .0040) - s)
    if T0.max() < .0008: break
    T_ = T0.copy()
    for _ in range(int(14 * KF ** .5)): T_ = np.maximum(T0, lap(T_))
    for _ in range(int(3 * KF)): T_ = .5 * T_ + .5 * lap(T_)
    X += dr * T_ * (~rabo & ~liga)[:, None]
T0.max() > .006 and diz('ATENÇÃO: sobrou avesso perto de', X[T0.argmax()].round(3), 'parte', parte[T0.argmax()])
X = alisa_beira(X, casco | franja)
diz('pele: o pior ponto ainda pede %.1f mm (%d voltas)' % (T0.max() * 1000, volta + 1))
# ================= o eixo do rabo: do elástico, pelo arco, até as pontas. Parte de um traço à mão no modelo (y, z) e se assenta no meio da malha
G = np.array([(-.0068, .0665), (-.0062, .0690), (-.0035, .0718), (.001, .0718), (.006, .0685), (.0095, .0630), (.0110, .0550), (.0115, .0470), (.0125, .0380), (.0145, .0290), (.0170, .0215), (.0195, .0140), (.0200, .0080), (.0175, .0005)])
eixo = np.stack([np.zeros(len(G)), G[:, 0], G[:, 1]], 1) * S + T; vr = np.nonzero(rabo)[0]; P = X[vr]
def anda(c, m): s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]; return np.stack([np.interp(np.linspace(0, s[-1], m), s, c[:, j]) for j in range(3)], 1), s[-1]
def no_eixo(P, c):
    """comprimento ao longo do eixo (0 a 1) do ponto do eixo mais perto de cada vértice"""
    d = ((P[:, None] - c[None]) ** 2).sum(2); k = d.argmin(1); a = np.clip(k, 1, len(c) - 1); best = None
    for i0 in (a - 1, np.clip(k, 0, len(c) - 2)):
        u = c[i0 + 1] - c[i0]; t = np.clip(((P - c[i0]) * u).sum(1) / (u * u).sum(1), 0, 1); e = ((c[i0] + u * t[:, None] - P) ** 2).sum(1); s = (i0 + t) / (len(c) - 1)
        best = (e, s) if best is None else (np.minimum(best[0], e), np.where(e < best[0], e * 0 + s, best[1]))
    return best[1]
M = 60; eixo, comp = anda(eixo, M)
for _ in range(4):
    s = no_eixo(P, eixo); novo = []
    for i in range(M): w = np.exp(-((s - i / (M - 1)) / .040) ** 2); novo.append((P * w[:, None]).sum(0) / w.sum())
    novo = np.array(novo); novo[0], novo[-1] = eixo[0], eixo[-1]
    for _ in range(12): novo[1:-1] = .5 * novo[1:-1] + .25 * (novo[:-2] + novo[2:])
    eixo, comp = anda(novo, M)
base = X[liga].mean(0); base[2] = X[liga][:, 2].max() - .004; eixo = np.vstack([base, eixo[2:]]); eixo, comp = anda(eixo, M); s = no_eixo(P, eixo)
tg = un1(np.gradient(eixo, axis=0)); lado = un1(np.array([1., 0, 0]) - tg * tg[:, :1]); fora = np.cross(lado, tg)            # fora: para trás no trecho que desce, para cima no arco
if fora[M // 2, 1] < 0: fora = -fora
em = lambda C_, s_: np.stack([np.interp(s_, np.linspace(0, 1, M), C_[:, j]) for j in range(C_.shape[1])], 1)
d = P - em(eixo, s); a, b = (d * em(lado, s)).sum(1), (d * em(fora, s)).sum(1)
meia = np.array([[np.quantile(np.abs(v[np.abs(s - i / (M - 1)) < .03]), .9) if (np.abs(s - i / (M - 1)) < .03).sum() > 8 else np.nan for v in (a, b)] for i in range(M)])
for j in (0, 1): k = ~np.isnan(meia[:, j]); meia[:, j] = np.interp(np.arange(M), np.nonzero(k)[0], meia[k, j])
for _ in range(6): meia[1:-1] = .5 * meia[1:-1] + .25 * (meia[:-2] + meia[2:])
diz('rabo: %.0f cm do elástico à ponta; base %s, alto %.3f, ponta %s; meia largura %s mm, meia grossura %s' % (comp * 100, base.round(3), eixo[:, 2].max(), eixo[-1].round(3), (meia[::12, 0] * 1e3).round().tolist(), (meia[::12, 1] * 1e3).round().tolist()))
# ================= as mechas: o rabo inteiro, dividido na vertical, para parecer ter mais fios (pedido do dono). Do modelo fica o arco; cada mecha é uma folha estreita tirada da
# superfície dele (o mesmo relevo, os mesmos fios), que corre do arco até embaixo, com vão entre uma e outra, e se fecha em ponta
CORTE = .985                                                   # onde acabam as pontas mais compridas, na conta do modelo inteiro (0 a 1)
# mechas, onde nascem, onde acabam, folga da ponta, quanto do raio do modelo, giro em graus, colunas da malha, largura (1 = encosta na vizinha)
CAMADAS = [(15, .150, .870, .075, 1.00, 3, 21, 1.20), (13, .195, .915, .060, .80, 14, 21, 1.20), (9, .250, .960, .024, .52, 8, 21, 1.25), (18, .230, .800, .170, 1.04, 11, 9, .26)]
Fr = F[rabo[F].all(1)]; lv, inv = np.unique(Fr, return_inverse=True); Fl = inv.reshape(-1, 3); sup = BVHTree.FromPolygons(X[lv].tolist(), Fl.tolist()); fl = fio[lv]; Xl = X[lv]
NG = 412; gs, ga = np.linspace(.08, 1., NG), np.linspace(0, 2 * np.pi, 480, endpoint=False); C_, L_, O_, me_ = em(eixo, gs), em(lado, gs), em(fora, gs), em(meia, gs); RR, FR = np.full((NG, 480), np.nan), np.zeros((NG, 480))
for i in range(NG):
    dd = (np.cos(ga)[:, None] * L_[i] + np.sin(ga)[:, None] * O_[i]); al = 1.7 / np.sqrt((np.cos(ga) / me_[i, 0]) ** 2 + (np.sin(ga) / me_[i, 1]) ** 2)
    for j in range(480):
        q = sup.ray_cast(Vector(C_[i] + dd[j] * al[j]), Vector(-dd[j]), al[j])
        if q[0] is None: continue
        RR[i, j] = al[j] - q[3]; tr = Fl[q[2]]; A_, B_, D_ = Xl[tr]; p_ = np.array(q[0]); v0, v1, v2 = B_ - A_, D_ - A_, p_ - A_; d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1; de = max(d00 * d11 - d01 * d01, 1e-18); y_, z_ = (d11 * d20 - d01 * d21) / de, (d00 * d21 - d01 * d20) / de; FR[i, j] = fl[tr] @ [1 - y_ - z_, y_, z_]
def borra(M_, ks, ka):
    f_ = np.fft.rfft(np.vstack([M_[::-1], M_, M_[::-1]]), axis=0); f_ *= np.exp(-.5 * (2 * np.pi * np.fft.rfftfreq(3 * len(M_)) * ks) ** 2)[:, None]; M_ = np.fft.irfft(f_, 3 * len(M_), axis=0)[len(M_):2 * len(M_)]; f_ = np.fft.rfft(M_, axis=1); f_ *= np.exp(-.5 * (2 * np.pi * np.fft.rfftfreq(M_.shape[1]) * ka) ** 2); return np.fft.irfft(f_, M_.shape[1], axis=1)
ha = ~np.isnan(RR); cheio = np.nan_to_num(RR); Rm = borra(cheio, 7, 12) / np.maximum(borra(ha * 1., 7, 12), .05); RR = np.where(ha, RR, Rm); RR = Rm + np.clip(RR - Rm, -.0045, .0035); RR = borra(RR, 6, .9); FR = 1.9 * borra(FR, 14, .9); RG = borra(Rm, 16, 60)
# no modelo o rabo se junta numa ponta só; aqui a metade de baixo abre em leque, para as mechas acabarem separadas
abre = lambda q: 1 + .16 * sv(q, .45, .70) + .62 * sv(q, .70, 1); RG *= abre(gs)[:, None]; RR *= abre(gs)[:, None]; meia = meia * abre(np.linspace(0, 1, M))[:, None]
def le_sup(M_, s_, a_):
    y_ = np.clip((s_ - gs[0]) / (gs[-1] - gs[0]) * (NG - 1), 0, NG - 1.001); x_ = (a_ / (2 * np.pi) * 480) % 480; i_, j_ = y_.astype(int), x_.astype(int) % 480; fy, fx = y_ - i_, x_ - np.floor(x_); j2 = (j_ + 1) % 480
    return (M_[i_, j_] * (1 - fx) + M_[i_, j2] * fx) * (1 - fy) + (M_[i_ + 1, j_] * (1 - fx) + M_[i_ + 1, j2] * fx) * fy
sorte = np.random.default_rng(11); NX, NF, Ns, Na, Nb, Nfio, Ngiro, Nponta, Nl = [], [], [], [], [], [], [], [], 0
for camada, (quantas, s0, s1, folga, raio, giro0, COL, cheia) in enumerate(CAMADAS):
    for m_ in range(quantas):
        fina = COL < 12; th = np.radians(giro0) + 2 * np.pi * (m_ + sorte.uniform(-.14, .14)) / quantas; nasce = s0 + sorte.uniform(0, .22 if fina else .03); fim = min(s1 + sorte.uniform(-folga, folga), CORTE); hw = np.pi / quantas * cheia * sorte.uniform(.88, 1.12)
        LIN = int((fim - nasce) * comp / .0032) + 1; v = np.linspace(0, 1, LIN)[:, None]; u_ = np.linspace(-1, 1, COL)[None]; se = nasce + (fim - nasce) * v; afina = sorte.uniform(.50, .70); x_ = np.clip((v - afina) / (1 - afina), 0, 1); solto = sv(v, .02, .30)
        larg = np.maximum((1 - x_ ** 1.7) * (1 - .34 * sv(v, .12, .50) - .16 * sv(v, .50, .75)) * (sv(v, -.12, .10) if fina else 1), .004); onda = sorte.uniform(0, 6.28, 2)
        curva = solto * (sorte.uniform(-.13, .13) * v + .07 * np.sin(4.2 * v + onda[0]) + .035 * np.sin(9.5 * v + onda[1])) + sorte.uniform(-.25, .25) * x_ ** 1.5
        ts = th + hw * u_ * (.45 + .55 * larg); tp = th + curva + hw * u_ * larg; ss = np.broadcast_to(se, ts.shape)
        lisa, det = le_sup(RG, ss, tp), le_sup(RR, ss, ts) - le_sup(RG, ss, ts); entra = (1 - sv(v, 0, .10)) * (.0012 if camada == 0 else .004); meia_m = hw * larg * lisa * raio                 # a meia largura da mecha, em metros
        r_ = (lisa + det * (1 - .5 * solto * (u_ ** 2)) * larg ** .7) * raio - entra + .0010 * solto - .75 * meia_m * solto * np.abs(u_) ** 2.2 + solto * (sorte.uniform(-.0012, .0022) + .0012 * np.sin(5 * v + onda[1])) + sorte.uniform(0, .006) * x_ ** 2
        gro = np.minimum(.0016 + .0050 * np.sqrt(larg), .0006 + 1.1 * meia_m) * (1 - u_ ** 4) * np.sqrt(larg); ri = np.maximum(r_ - gro, .0004); meio_ = COL // 2
        def poe(r, t_, s_): sv_ = np.broadcast_to(s_, r.shape).ravel(); aa, bb = (r * np.cos(t_)).ravel(), (r * np.sin(t_)).ravel(); return em(eixo, sv_) + aa[:, None] * em(lado, sv_) + bb[:, None] * em(fora, sv_), sv_, aa, bb
        P0, S0, A0, B0 = poe(r_, tp, se); dentro_ = list(range(4, COL - 1, 4)) if not fina else [2, 4, 6]; P1, S1, A1, B1 = poe(ri[:, dentro_], tp[:, dentro_], se); k0 = np.arange(LIN * COL).reshape(LIN, COL); k1 = LIN * COL + np.arange(LIN * len(dentro_)).reshape(LIN, -1); k1 = np.hstack([k0[:, :1], k1, k0[:, -1:]])
        def grade(k, vira): q_ = np.stack([k[:-1, :-1], k[1:, :-1], k[1:, 1:], k[:-1, 1:]], -1).reshape(-1, 4); q_ = q_[:, ::-1] if vira else q_; return np.vstack([q_[:, [0, 1, 2]], q_[:, [0, 2, 3]]])
        fr = np.vstack([grade(k0, False), grade(k1, True)]); cn = np.cross(P0[k0[1, meio_]] - P0[k0[0, meio_]], P0[k0[0, meio_ + 1]] - P0[k0[0, meio_]]); fr = fr if cn @ (P0[k0[0, meio_]] - em(eixo, np.array([nasce]))[0]) > 0 else fr[:, ::-1]
        ff_ = le_sup(FR, ss, ts) * (1 - .5 * x_ ** 3); NX.append(np.vstack([P0, P1])); NF.append(fr + Nl); Ns.append(np.r_[S0, S1]); Na.append(np.r_[A0, A1]); Nb.append(np.r_[B0, B1]); Nfio.append(np.r_[ff_.ravel(), np.full(len(P1), -.00004)]); Nl += len(P0) + len(P1)
        Ngiro.append(np.r_[(th + .35 * (tp - th)).ravel(), (th + .35 * (tp - th))[:, dentro_].ravel()]); Nponta.append(np.r_[np.broadcast_to(x_, ts.shape).ravel(), np.broadcast_to(x_, ts.shape)[:, dentro_].ravel()])
# do modelo inteiro fica o arco, que afunda sob as mechas antes de acabar
s_all = np.zeros(n); s_all[vr] = s; enc = np.ones(n); enc[vr] = 1 - .42 * sv(s, .165, .285); X[vr] = em(eixo, s) + (P - em(eixo, s)) * enc[vr][:, None]; fica = ~(rabo[F].all(1) & (s_all[F].min(1) > .300)); us = np.unique(F[fica]); novo = -np.ones(n, int); novo[us] = np.arange(len(us)); F = novo[F[fica]]
aa, bb = np.zeros(n), np.zeros(n); aa[vr], bb[vr] = a * enc[vr], b * enc[vr]; X, parte, fio, s_all, aa, bb = X[us], parte[us], fio[us], s_all[us], aa[us], bb[us]; nv = len(X)
F = np.vstack([F, np.vstack(NF) + nv]); X = np.vstack([X] + NX); parte = np.r_[parte, np.zeros(Nl, int)]; fio = np.r_[fio, np.concatenate(Nfio)]; s_all = np.r_[s_all, np.concatenate(Ns)]; aa = np.r_[aa, np.concatenate(Na)]; bb = np.r_[bb, np.concatenate(Nb)]; n = len(X); PONTA = np.r_[np.zeros(nv), np.concatenate(Nponta)]; GIRO = np.r_[np.full(nv, np.nan), np.concatenate(Ngiro)]; MECHA = np.r_[np.zeros(nv, bool), np.ones(Nl, bool)]
rabo, casco, franja, liga = (parte == i for i in range(4)); E, gr = vizinhos(F, n); vr = np.nonzero(rabo)[0]; diz('divisão: %d mechas em %d camadas, %d triângulos; do modelo ficam %d no arco' % (sum(c_[0] for c_ in CAMADAS), len(CAMADAS), sum(map(len, NF)), (rabo[F].all(1)).sum() - sum(map(len, NF))))
# daqui para baixo o rabo são as mechas: o eixo acaba nas pontas delas
FIM = min(CORTE + .015, 1); tudo_ = np.linspace(0, FIM, M); meia, lado, fora, eixo = em(meia, tudo_), un1(em(lado, tudo_)), un1(em(fora, tudo_)), em(eixo, tudo_); comp *= FIM; s, a, b = np.clip(s_all[vr] / FIM, 0, 1), aa[vr], bb[vr]; diz('rabo: %.0f cm; ponta em %s' % (comp * 100, eixo[-1].round(3)))
# ================= cadeias
cad = []
def cadeia(nome, lugar, J, raios, rig): cad.append(dict(nome=nome, lugar=lugar, J=np.asarray(J, float), raios=np.asarray(raios, float), rig=rig))
SEIS = ['RaboE', 'RaboTrasE', 'RaboTrasD', 'RaboD', 'RaboRenteD', 'RaboRenteE']; ANG = np.radians([0, 60, 120, 180, 240, 300]); NB = 12        # 0 graus = esquerda dela (+X), 90 = o lado de fora
h = np.r_[0, np.cumsum(np.interp(np.arange(NB), [0, 3, NB - 1], [.85, .95, 1.10]))]; h /= h[-1]                # ossos mais curtos no arco
for nome, g in zip(SEIS, ANG):
    J = em(eixo, h) + .55 * (np.cos(g) * em(meia, h)[:, :1] * em(lado, h) + np.sin(g) * em(meia, h)[:, 1:] * em(fora, h)); r = .42 * em(meia, h).mean(1); cadeia(nome, 'rabo', J, np.clip(r, .006, .018), (.16, .0))
# as mechas das têmporas: o que desce abaixo da barra da franja, uma por lado
LAT = {}
for l, sg in (('E', 1), ('D', -1)):
    v = np.nonzero(franja & (X[:, 0] * sg > .055) & (X[:, 2] < 1.535))[0]; zp = X[v, 2].min(); H = np.linspace(1.535, zp + .004, 24); C = np.stack([np.average(X[v], axis=0, weights=np.exp(-((X[v, 2] - k) / .007) ** 2) + 1e-12) * [1, 1, 0] + [0, 0, k] for k in H]); topo_ = C[0] + [0, -.004, .035]; J, _ = anda(np.vstack([topo_, C]), 6); LAT[l] = len(cad); cadeia('Lateral' + l, 'lateral', J, np.full(6, .005), (.34, .08)); diz('mecha', l, J.round(3).tolist())
# a barra da franja, dois ossos de cada lado
capa = BVHTree.FromPolygons(X.tolist(), F.tolist()); XF = []
for i, x in enumerate((-.078, -.036, .036, .078)):
    v = franja & (np.abs(X[:, 0] - x) < .010) & (X[:, 1] < -.085) & (X[:, 2] > 1.50); barra = np.quantile(X[v, 2], .02) + .004; J = []
    for k in np.linspace(1.640, barra, 3): xk = x * float(np.interp(k, [barra, 1.64], [1, .55])); J.append([xk, X[franja & (np.abs(X[:, 0] - xk) < .008) & (np.abs(X[:, 2] - k) < .008) & (X[:, 1] < -.04), 1].min() + .003, k])
    XF.append(x); cadeia('Franja%d' % (i + 1), 'franja', J, np.full(3, .004), (.74, .46)); diz('franja', i + 1, np.round(J, 3).tolist())
ossos, pri = [], []
for c in cad: c['ossos'] = ['Cabelo%s_%d' % (c['nome'], i + 1) for i in range(len(c['J']) - 1)]; pri.append(len(ossos) + 1); ossos += c['ossos']
# ================= pesos: coluna 0 é a cabeça
W = np.zeros((n, len(ossos) + 1))
def soma(v, c, s_, p):
    m = len(cad[c]['ossos']); q = np.clip(s_, 0, 1) * m - .5; i = np.floor(q).astype(int); f = q - i; f = f * f * (3 - 2 * f); np.add.at(W, (v, pri[c] + np.clip(i, 0, m - 1)), p * (1 - f)); np.add.at(W, (v, pri[c] + np.clip(i + 1, 0, m - 1)), p * f)
# o rabo: cada ponto vai com as duas cadeias entre as quais fica; no elástico, com a cabeça
q = (np.where(np.isnan(GIRO[vr]), np.arctan2(b / np.interp(s, np.linspace(0, 1, M), meia[:, 1]), a / np.interp(s, np.linspace(0, 1, M), meia[:, 0])), np.nan_to_num(GIRO[vr])) % (2 * np.pi)) / (np.pi / 3); i = np.floor(q).astype(int) % 6; f = q - np.floor(q); f = f * f * (3 - 2 * f); sj = np.interp(s, h, np.linspace(0, 1, NB + 1)); solta = sv(s, .004, .050)
Cq = np.zeros((n, 6)); Cq[vr, i] += 1 - f; Cq[vr, (i + 1) % 6] += f
for _ in range(int(6 * KF)): Cq[rabo] = (.5 * Cq + .5 * lap(Cq))[rabo]
Cq[vr] /= np.maximum(Cq[vr].sum(1, keepdims=True), 1e-9); ordem = np.sort(Cq, 1)[:, -2][:, None]; Cq = np.where(Cq >= ordem, Cq, 0); Cq[vr] /= Cq[vr].sum(1, keepdims=True)
for c in range(6): soma(vr, c, sj, Cq[vr, c] * solta)
C = np.zeros((n, len(cad)))
for l, sg in (('E', 1), ('D', -1)): v = np.nonzero(franja & (X[:, 0] * sg > .050))[0]; C[v, LAT[l]] = 1 - sv(X[v, 2], 1.505, 1.560)
v = np.nonzero(franja & (X[:, 1] < -.050))[0]; so = (1 - sv(X[v, 2], 1.575, 1.640)) * (1 - sv(X[v, 1], -.085, -.055)) * (1 - C[v].sum(1)); q = np.interp(X[v, 0], XF, np.arange(4)); i = np.clip(np.floor(q).astype(int), 0, 2); f = q - i; f = f * f * (3 - 2 * f); k0 = LAT['D'] + 1; C[v, k0 + i] += (1 - f) * so; C[v, k0 + i + 1] += f * so
for _ in range(int(5 * KF)): C = .5 * C + .5 * lap(C)
for c in range(6, len(cad)): v = np.nonzero(C[:, c] > 1e-4)[0]; J = cad[c]['J']; soma(v, c, np.interp(-X[v, 2], -J[:, 2], np.linspace(0, 1, len(J))), C[v, c])
W[:, 0] = np.clip(1 - W.sum(1), 0, 1); W[liga | casco] = 0; W[liga | casco, 0] = 1
FINA = np.zeros(n); FINA[vr] = sv(PONTA[vr], .45, 1); v = np.nonzero(franja)[0]; FINA[v] = np.maximum(FINA[v], 1 - sv(X[v, 2], 1.44, 1.52))
# ================= o forro: o couro cabeludo pintado de cabelo, 1,2 mm acima da pele, para nenhuma fresta mostrar pele (como em a53_solta.py)
rn = np.zeros_like(RX); fn = np.cross(RX[RF[:, 1]] - RX[RF[:, 0]], RX[RF[:, 2]] - RX[RF[:, 0]]); [np.add.at(rn, RF[:, j], fn) for j in range(3)]; rn = un1(rn)
linha_ = np.interp(RX[:, 1], [-.115, -.080, -.040, .0, .05], [1.620, 1.608, 1.590, 1.560, 1.490]); ok = RX[:, 2] > linha_; tapa = np.array([ok[i] and RX[i, 2] > 1.621 or ok[i] and capa.ray_cast(Vector(RX[i] + rn[i] * .0005), Vector(rn[i]), .12)[0] is not None for i in range(len(RX))])
ff = RF[ok[RF].all(1) & (tapa[RF].sum(1) >= np.where(RX[RF][:, :, 2].max(1) < 1.60, 3, 2))]; us, inv = np.unique(ff, return_inverse=True); ff = inv.reshape(-1, 3) + n; nc = n
X = np.vstack([X, RX[us] + rn[us] * .0012]); F = np.vstack([F, ff]); n = len(X); W = np.vstack([W, np.eye(1, W.shape[1]).repeat(len(us), 0)]); FINA = np.r_[FINA, np.zeros(len(us))]; parte = np.r_[parte, np.full(len(us), 4)]; rabo, casco, franja, liga = (parte == i for i in range(4)); E, gr = vizinhos(F, n)
c4 = np.sort(W, 1)[:, -4][:, None]; W = np.where(W >= c4, W, 0); W[W < .01] = 0; W /= W.sum(1)[:, None]; diz('cadeias %d, ossos %d; pesos: até %d por vértice; forro %d triângulos; total %d / %d' % (len(cad), len(ossos), (W > 0).sum(1).max(), len(ff), n, len(F)))
# ================= malha, UV, normais e tinta
if 'Cabelo' in O: bpy.data.objects.remove(O['Cabelo'])
me = bpy.data.meshes.new('Anahi_Cabelo'); me.from_pydata(X.tolist(), [], F.tolist()); o = bpy.data.objects.new('Anahi_Cabelo', me); bpy.context.scene.collection.objects.link(o)
# as pinceladas da textura correm como o fio: no casco, da raiz ao elástico; na franja, da risca para fora; no rabo, ao longo dele
u = np.zeros((n, 2)); risca = np.array([0., -.085, 1.665]); k = casco | (parte == 4) | liga; r_ = X - base; u[k] = np.stack([np.arctan2(r_[k, 0], r_[k, 1]) / (2 * np.pi), np.linalg.norm(r_[k], axis=1)], 1); r_ = X - risca; u[franja] = np.stack([np.arctan2(r_[franja, 0], -r_[franja, 2]) / (2 * np.pi), np.linalg.norm(r_[franja], axis=1) + .3], 1)
giro = np.arctan2(b, a) / (2 * np.pi); u[vr] = np.stack([giro, s * comp], 1); VOLTA = np.where(rabo, .5, 1.)            # meia volta da textura em torno do rabo: o fio fica da mesma grossura
L = u[F]; d_ = L[:, :, 0].max(1) - L[:, :, 0].min(1) > .5; q = L[d_]; q[:, :, 0] = np.where(q[:, :, 0] < 0, q[:, :, 0] + 1, q[:, :, 0]); L[d_] = q; L[:, :, 0] *= VOLTA[F]; me.uv_layers.new(name='UVMap').data.foreach_set('uv', L.ravel())
N = np.zeros_like(X); fn = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); [np.add.at(N, F[:, j], fn) for j in range(3)]; N = un1(N); Sm = N.copy()
for _ in range(int(2.5 * KF)): Sm = un1(.5 * Sm + .5 * lap(Sm))
coroa = un1((X - [0., -.012, 1.560]) / np.square([.110, .128, .125])); k = (.55 * sv(np.sum(coroa * Sm, axis=1), -.1, .5) * (casco | franja) * sv(X[:, 2], 1.50, 1.58))[:, None]; Sm = un1(Sm + k * (coroa - Sm))      # a luz do casco é quase a de um ovo; o relevo só a recorta
tubo = np.zeros_like(X); tubo[vr] = un1(a[:, None] / np.interp(s, np.linspace(0, 1, M), meia[:, 0])[:, None] * em(lado, s) + b[:, None] / np.interp(s, np.linspace(0, 1, M), meia[:, 1])[:, None] * em(fora, s)); k = (.45 * rabo * sv(np.sum(tubo * Sm, axis=1), -.1, .5))[:, None]; Sm = un1(Sm + k * (tubo - Sm))
fio = np.r_[fio, np.zeros(n - nc)][:, None]
for _ in range(1): fio = .4 * fio + .6 * lap(fio)              # sem o granulado do modelo: o traço de um fio é uma linha só
# Onde o casco encontra a franja o modelo tem uma quina, e o relevo medido nela é todo crista: um risco claro que corta os fios. Ali o desenho se refaz
# continuando cada fio dos dois lados, na direção em que ele corre (a em que o relevo em volta menos muda).
import mathutils as mu
def emenda():
    cab = np.nonzero(np.isin(parte, (1, 2)))[0]; lados = [cab[parte[cab] == k] for k in (1, 2)]; f0 = fio[:, 0]; semente = []
    def arv(v):
        t = mu.kdtree.KDTree(len(v)); [t.insert(X[i], j) for j, i in enumerate(v)]; t.balance(); return t
    for v, o in (lados, lados[::-1]):
        t = arv(o); alto = v[f0[v] > .85 * RELEVO]; semente.append(alto[[t.find(X[i])[2] < .0025 for i in alto]])
    semente = np.concatenate(semente); t = arv(semente); faixa = np.zeros(n, bool); faixa[cab] = [t.find(X[i])[2] < .0022 for i in cab]
    f = F[np.isin(parte[F], (1, 2)).all(1) & ~faixa[F].any(1)]; p0 = X[f[:, 0]]; e1, e2 = X[f[:, 1]] - p0, X[f[:, 2]] - p0; nn = np.cross(e1, e2); a2 = (nn ** 2).sum(1) + 1e-20
    g = (np.cross(e2, nn) * (f0[f[:, 1]] - f0[f[:, 0]])[:, None] + np.cross(nn, e1) * (f0[f[:, 2]] - f0[f[:, 0]])[:, None]) / a2[:, None]; area = np.sqrt(a2)
    TT = g[:, :, None] * g[:, None, :] * area[:, None, None]; meio = X[f].mean(1); tf = mu.kdtree.KDTree(len(f)); [tf.insert(c, i) for i, c in enumerate(meio)]; tf.balance()
    bons = cab[~faixa[cab]]; tb = arv(bons); novo_ = f0.copy()
    nf_ = nn / np.sqrt(a2)[:, None]
    for i in np.nonzero(faixa)[0]:
        viz = [q[1] for q in tf.find_n(X[i], 160)]; w_, V_ = np.linalg.eigh(TT[viz].sum(0)); nrm = nf_[viz].mean(0); nrm /= np.linalg.norm(nrm) + 1e-9; larg_ = V_[:, 2]; ao = np.cross(nrm, larg_)
        q = bons[[r[1] for r in tb.find_n(X[i], 90)]]; d_ = X[q] - X[i]; w = np.exp(-((d_ @ larg_) / .0006) ** 2) / (.0008 + np.abs(d_ @ ao)) ** 2 + 1e-6; novo_[i] = (w * f0[q]).sum() / w.sum()
    fio[:, 0] = novo_; diz('emenda entre casco e franja: %d pontos de fio redesenhados' % faixa.sum())
emenda()
crista = np.clip(.5 + .5 * fio[:, 0] / RELEVO, 0, 1)                    # o fio desenhado: 0 no sulco, 1 na crista (HeroHair, no shader)
rf_ = (rabo | liga)[F].all(1); T_rabo = BVHTree.FromPolygons(X.tolist(), F[rf_].tolist()); T_cabeca = BVHTree.FromPolygons(np.vstack([X, RX]).tolist(), np.vstack([F[~rf_], RF + n]).tolist())     # um não escurece o outro: o rabo balança, e a sombra dele ficava pintada na nuca como um buraco
tudo = np.where(rabo, T_rabo, T_cabeca); rng = np.random.default_rng(3); D = un1(rng.normal(size=(14, 3))); luz = np.zeros(n)
for i in range(n):
    p = Vector(X[i] + N[i] * .0012); q = T_ = 0.
    for d_ in D:
        c = d_ @ N[i]; T_ += abs(c)
        if tudo[i].ray_cast(p, Vector(d_ if c > 0 else d_ - 2 * c * N[i]), .030)[0] is None: q += abs(c)
    luz[i] = q / max(T_, 1e-9)
for _ in range(int(2 * KF)): luz = .5 * luz + .5 * lap(luz[:, None])[:, 0]
luz = np.clip(luz * 1.08, 0, 1); luz[nc:] = .30; cor = np.stack([np.clip(FINA, 0, 1), luz, crista, liga * 1.], 1).astype(np.float32); COR = O['Anahi_Corpo'].data.color_attributes[0].name; me.color_attributes.new(COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor.ravel()); diz('luz entre as mechas: mediana %.2f' % np.median(luz))
me.use_auto_smooth = True; me.auto_smooth_angle = np.pi; me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); me.normals_split_custom_set_from_vertices(Sm.tolist())
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
for c in cad:
    pai = eb['Head']
    for i, nome in enumerate(c['ossos']): x_ = eb.new(nome); x_.head = c['J'][i]; x_.tail = c['J'][i + 1]; x_.parent = pai; x_.use_connect = False; x_.use_deform = True; x_.align_roll(Vector((1, 0, 0)) if c['lugar'] == 'rabo' else Vector((0, -1, 0))); pai = x_
bpy.ops.object.mode_set(mode='OBJECT'); U.poe_pesos(o, W, ['Head'] + ossos); o.parent = arm; o.modifiers.new('Armature', 'ARMATURE').object = arm
# ================= colisores: medidos no corpo vestido, os de a53_solta.py; a cabeça é a do casco, por onde o rabo escorrega
un = lambda p: [round(float(-p[0]), 5), round(float(p[2]), 5), round(float(-p[1]), 5)]; jt = {x_.name: np.array(x_.head_local) for x_ in arm.data.bones}; col = []; tron = np.vstack([U.co(O['Anahi_Camisa']), U.co(O['Anahi_Calca'])])
def capsula(osso, a_, b_, ra, rb): col.append(dict(osso=osso, a=un(a_), b=un(b_), raio_a=round(float(ra), 4), raio_b=round(float(rb), 4)))
for osso, h_, larg in (('Spine2', 1.315, .13), ('Spine2', 1.25, .135), ('Spine1', 1.18, .14), ('Spine1', 1.11, .15), ('Spine', 1.04, .16), ('Hips', .96, .18), ('Hips', .89, .19)):
    k = (np.abs(tron[:, 2] - h_) < .012) & (np.abs(tron[:, 0]) < larg); q = tron[k]; y0, y1 = np.quantile(q[:, 1], [.01, .99]); r = .5 * (y1 - y0) - .004; w = max(.01, np.quantile(np.abs(q[:, 0]), .98) - r); capsula(osso, (-w, .5 * (y0 + y1), h_), (w, .5 * (y0 + y1), h_), r, r)
capsula('Head', (0, -.030, 1.585), (0, .010, 1.582), .088, .092); capsula('Head', (0, -.075, 1.475), (0, -.005, 1.505), .038, .068); capsula('Neck', jt['Neck'], jt['Head'], .052, .050)
for l in ('Left', 'Right'):
    capsula(l + 'Shoulder', jt[l + 'Shoulder'], jt[l + 'Arm'], .045, .052); capsula(l + 'Arm', jt[l + 'Arm'], jt[l + 'ForeArm'], .052, .040); capsula(l + 'ForeArm', jt[l + 'ForeArm'], jt[l + 'Hand'], .038, .028); m_ = jt[l + 'Hand']; capsula(l + 'Hand', m_, m_ + (jt[l + 'HandMiddle1'] - m_) * 1.1, .030, .034); capsula(l + 'UpLeg', jt[l + 'UpLeg'] + [0, .012, -.03], jt[l + 'Leg'], .088, .058)
viz = {c['nome']: [] for c in cad}
for i in range(6): viz[SEIS[i]] = [SEIS[(i + 1) % 6], SEIS[(i - 1) % 6], SEIS[(i + 3) % 6]]          # em roda, e com a do lado oposto: o rabo não murcha nem se abre
viz['Franja1'], viz['Franja2'], viz['Franja3'], viz['Franja4'] = ['Franja2'], ['Franja1'], ['Franja4'], ['Franja3']
json.dump(dict(cadeias=[dict(nome=c['nome'], lugar=c['lugar'], ossos=c['ossos'], raios=[round(float(r), 4) for r in c['raios']], ponta=un(c['J'][-1]), rigidez=c['rig'][0], rigidez_ponta=c['rig'][1], vizinhas=viz[c['nome']]) for c in cad], colisores=col), open(SAI + '/a53.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
np.savez(SAI + '/a53_rabo.npz', parte=parte, ao_longo=np.bincount(vr, s, n), eixo=eixo, comp=comp)
m = bpy.data.materials.new('cabelo'); m.use_nodes = True; m.diffuse_color = (.10, .06, .15, 1); me.materials.append(m); o.color = (.30, .24, .38, 1)
bpy.ops.wm.save_as_mainfile(filepath=SAI + '/a53.blend', compress=True); diz('pronto; colisores', len(col))
