"""Couro de vaqueiro: o gibão. Casaco curto de couro, aberto na frente e fechado com uma tira cruzada, com capa no ombro e manga
comprida justa por baixo dela. Pela abertura e abaixo da barra aparece a camisa de linho.

  blender -b --factory-startup -P Tools/Kaya/vq_gibao.py -- 0/6     as dobras do couro em cada pose, repartidas entre processos
  blender -b --factory-startup -P Tools/Kaya/vq_gibao.py            depois: Builds/kaya/vaqueiro/gibao.npz e correia.npz

O corpo do casaco sai da superfície da camisa, alisada e assentada no corpo; nas poses passa pelo mesmo solucionador de pano dela (kaya_pano).
A correia do escudo é refeita por cima do couro: a que o herói usa com a camisa passaria por dentro dele.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_couro import *  # noqa: E402,F403
import kaya_correia as KCo  # noqa: E402
from kaya_pano import ANTES, Pano, colisor  # noqa: E402
from kaya_util import argumentos, faz  # noqa: E402

SAI = os.path.join(OUT, 'vaqueiro')
base = Base(); J = base.J; cam, corpo = base.camisa, base.corpo; bvh_corpo = arvore(corpo.X, corpo.F)
ped = pedacos(cam.F, len(cam.X)); casco = ped == np.bincount(ped).argmax(); F0 = cam.F[casco[cam.F].all(1)]
ids = np.nonzero(casco)[0]; mapa = np.full(len(cam.X), -1); mapa[ids] = np.arange(len(ids)); X0, Fx, W0 = cam.X[ids], mapa[F0], cam.W[ids]; al = Alisa(Fx, len(X0)); bvh_cam = arvore(cam.X, F0)
FOLGA = 5.2 * mm
# ---------------- a superfície do couro ----------------
voltas0 = beiradas(Fx, len(X0)); gola = max(voltas0, key=lambda v: X0[v[0], 2].mean())[0]; Pg, _, _ = reamostra(alisa_linha(X0[gola], 2, True), 4 * mm, True)
ABRE = lambda z: np.interp(z, (0.98, 1.04, 1.12, 1.24, 1.30, 1.36, 1.42), np.array((34, 28, 23, 23, 29, 44, 66)) * mm)


def molde(P):
    """Quanto cada ponto está para dentro da beirada do casaco (abertura da frente, gola e barra), sem contar as mangas."""
    x, y, z = P.T; frente = y < np.interp(z, (1.0, 1.3, 1.45), (-0.03, -0.01, 0.01)); f = np.where(frente, np.abs(x + 0.001) - ABRE(z), 0.2)
    f = smin(f, np.minimum(perto_da_linha(P, Pg, True)[0] - 13 * mm, 0.2), 9 * mm); return smin(f, z - (1.006 + 0.010 * suave(-0.02, -0.14, y)), 9 * mm)


# Debaixo do casaco não há camisa, só junto das beiradas: ali o couro passa por cima do pano; no resto ele se assenta no corpo.
borda0 = np.concatenate([X0[v] for v, _ in voltas0]); perto_b = np.min([perto_da_linha(X0, X0[v], True)[0] for v, _ in voltas0], 0); livre = suave(0.0, 0.030, perto_b)
vista = 1 - suave(0.004, 0.050, molde(X0)); S = X0.copy(); NO_PANO = FOLGA - (1 - vista) * 0.030      # longe da beirada o couro pode afundar onde o pano estaria
for t in range(26):
    S = al.passa(S, 24 if t < 18 else 6, 0.5, livre)
    S = empurra(empurra(S, bvh_corpo, 8.5 * mm), bvh_cam, NO_PANO)
for k_ in (5, 4, 3, 1): S = al.passa(empurra(empurra(S, bvh_corpo, 7.8 * mm), bvh_cam, NO_PANO), k_, 0.5, livre)
# ---------------- o molde ----------------
f = molde(S)
t_manga = np.full(len(S), -1.0)
# o quanto cada ponto é do braço (o flanco, abaixo da axila, está na mesma altura da manga)
do_braco = al.passa(W0[:, [i for k, i in base.io.items() if 'Arm' in k or 'Hand' in k]].sum(1), 30, 0.5)
for lado, sg in KR.LADOS:
    A = J[lado + 'Arm']; d = unit(J[lado + 'ForeArm'] - A); m = (S[:, 0] * sg > 0.12); t_manga[m] = (S[m] - A) @ d
    tm = 0.162; f = np.where(m, np.minimum(f, np.maximum(tm - t_manga, (0.6 - do_braco) * 0.06)), f)
Xk, Fk, ex, _ = recorta_por(S, Fx, f, {'W': W0, 't': np.where(do_braco > 0.3, t_manga, -0.2), 'bra': do_braco}); Xk, Fk, ex = solda_curtas(Xk, Fk, ex, 1.0 * mm); alk = Alisa(Fk, len(Xk)); W = alk.passa(ex['W'], 8); W[W < 0.004] = 0; W /= W.sum(1, keepdims=True)
gib = Parte('gibao', Xk, Fk, W, 'gibao'); preso_g = NaMalha(Xk, cam.X, F0, bvh_cam); bvh_g = arvore(Xk, Fk); Ng = gib.normais(); gib.luz = (alk, 8)
partes = [gib]; TUBO = {}; VISTA = molde(Xk) < 0.034


POSES = [(nm, l) for p_, nm in KC.FORMAS if p_ == 'Camisa' for l in ('Left', 'Right')]; dobras = {}


BORDA = np.zeros(len(Xk))
for v_, _ in beiradas(Fk, len(Xk)): BORDA[v_] = 1
LONGE = 1 - suave(0.0, 0.5, 4 * alk.passa(BORDA, 6))


def estica(Q, dentro_, voltas=2):
    """Onde a pele e o linho entram na dobra do ombro, o couro faz ponte: o que amassou vira uma chapa lisa, longe das beiradas."""
    for _ in range(voltas):
        e, c = vincos(Fk, Q); mk = np.zeros(len(Q)); np.maximum.at(mk, e[c < 0.85].ravel(), 1.0); Q = placa(alk, Q, suave(0.01, 0.10, alk.passa(mk * LONGE, 60)) * LONGE, dentro_, 3.0 * mm)
    return Q


def pose_gibao(B, ctx):
    """O couro já assentado na pose, por cima da camisa que aparece e da manga justa."""
    P = leva(gib.X, gib.W, B); b = ctx['bvh_vista']; cheio = [(leva(q.X, q.W, B), q.F) for q in [corpo] + list(TUBO.values())]; ini = np.cumsum([0] + [len(x) for x, _ in cheio]); dentro_ = arvore(np.concatenate([x for x, _ in cheio]), np.concatenate([f_ + k for (_, f_), k in zip(cheio, ini)]))
    D = estica(dobras['%s|%s' % (ctx['pose'], ctx['lado'])], dentro_) - P
    for L in TUBO: D = empurra(P + D, ctx['bvh_' + L], 2.2 * mm, 0.008, ex['t'] > 0.112) - P
    D = estica(P + D, dentro_) - P                                # a manga justa, ao empurrar, amassa de novo a capa
    for g_ in (3.6, 3.4, 3.2): D = alk.passa(empurra(P + D, b, g_ * mm, 0.05, VISTA) - P, 1, 0.4)
    return P + D


gib.pose = pose_gibao


def no_gibao(B, ctx):
    if 'giros_g' not in ctx: ctx['giros_g'] = giros(gib.X, ctx['gibao'], alk); ctx['normais_g'] = gib.normais(ctx['gibao'])
    return ctx['gibao'], ctx['giros_g'], ctx['normais_g']


def segue(pr, desce=0.0):
    def liga(B, ctx):
        Q, R, N = no_gibao(B, ctx); n_ = unit(pr.leva(N)); return pr.na_pose(Q, R), n_
    return liga


# ---------------- viés em toda beirada, e o forro por dentro ----------------
bs = beiradas(Fk, len(Xk)); print('[gibão] beiradas:', [(len(v), c, Xk[v].mean(0).round(3).tolist()) for v, c in bs]); dist = []
for i, (v, fechada) in enumerate(bs):
    nome = 'borda' if i == 0 else 'manga_%s' % ('E' if Xk[v, 0].mean() > 0 else 'D'); P0, _, (N0,) = reamostra(alisa_linha(Xk[v], 1.5, fechada), 3.4 * mm, fechada, [Ng[v]]); P0 = alisa_linha(P0, 2.2, fechada); N0 = unit(alisa_linha(N0, 5, fechada))
    pr = NaMalha(P0, Xk, Fk, bvh_g); Wv = alisa_linha(pr.leva(W), 3, fechada); Wv /= Wv.sum(1, keepdims=True); partes.append(cordao('vies_' + nome, P0, N0, Wv, oval(7.2 * mm, 4.8 * mm, 12, -3.6 * mm), fechada, 'vies', 0.12, liga=segue(pr), sigma=1.6))
    dd, ss = perto_da_linha(Xk, P0, fechada); gib.campo['d_' + nome], gib.campo['s_' + nome] = np.minimum(dd, 0.2), ss; dist.append(dd)
d_tudo = np.min(dist, 0); partes.append(forro(gib, (d_tudo, 0.050), 2.4 * mm))
for k, v in (('x', Xk[:, 0]), ('y', Xk[:, 1]), ('z', Xk[:, 2]), ('t', ex['t'])): gib.campo[k] = v
# a costura da cava, onde a capa se prende ao corpo
for lado, sg in KR.LADOS:
    L = 'E' if sg > 0 else 'D'; A = J[lado + 'Arm']; g_ = np.where(Xk[:, 0] * sg > 0.06, alk.passa(ex['bra'], 20) - 0.42, -0.4); li = isolinha(Xk, Fk, g_, {'N': Ng})[0]
    P0, _, (N0,) = reamostra(alisa_linha(li[0], 2, li[2]), 3.4 * mm, li[2], [li[1][0]]); P0, N0 = alisa_linha(P0, 2, li[2]), unit(alisa_linha(N0, 4, li[2])); pr = NaMalha(P0, Xk, Fk, bvh_g); Wv = pr.leva(W)
    partes.append(cordao('cava_' + L, P0, N0, Wv, oval(4.8 * mm, 3.6 * mm, 8, -1.3 * mm), li[2], 'vies', 0.12, liga=segue(pr), sigma=1.6)); dd, ss = perto_da_linha(Xk, P0, li[2]); gib.campo['cava_' + L] = np.minimum(dd, 0.2) * np.sign(g_ + 1e-9); gib.campo['bra'] = ex['bra']
    print('[gibão] cava %s: %d pontos, fechada %s' % (L, len(P0), li[2]))

# ---------------- a manga justa ----------------
VOLTA = 56; punhos = {}
for lado, sg in KR.LADOS:
    L = 'E' if sg > 0 else 'D'; A, C, H = J[lado + 'Arm'], J[lado + 'ForeArm'], J[lado + 'Hand']; l1, l2 = np.linalg.norm(C - A), np.linalg.norm(H - C); T0, T1 = 0.136, l1 + 0.905 * l2; n = int((T1 - T0) / (4.2 * mm)); T = np.linspace(T0, T1, n)
    eixo = np.where((T < l1)[:, None], A + (C - A) * (T / l1)[:, None], C + (H - C) * ((T - l1) / l2)[:, None]); eixo = alisa_linha(eixo, 6, False)
    for _ in range(3):
        tg = unit(np.gradient(eixo, axis=0)); fr = unit(np.array([0, -1.0, 0]) - tg * (tg @ np.array([0, -1.0, 0]))[:, None]); la = np.cross(tg, fr) * sg; la *= np.sign((la * [sg, 0, 0.3]).sum(1))[:, None]
        ang = np.linspace(0, 360, VOLTA, endpoint=False); a = np.radians(ang); D = fr[:, None] * np.cos(a)[None, :, None] + la[:, None] * np.sin(a)[None, :, None]; cc = np.repeat(eixo, VOLTA, 0)
        r = primeira_saida(bvh_corpo, cc, D.reshape(-1, 3), 0.075).reshape(n, VOLTA)
        for i in range(n):
            b = np.isnan(r[i]); r[i, b] = np.interp(ang[b], ang[~b], r[i, ~b], period=360.0) if (~b).any() else r[i - 1]
        meio = (D * r[:, :, None]).mean(1); eixo = eixo + alisa_linha(meio, 6, False)
    rs = alisa_linha(alisa_linha(r, 3, False).T, 2.0, True).T; punho = suave(T1 - 0.056, T1 - 0.053, T); folga = (3.0 + 3.0 * suave(0.140, 0.170, T) + 1.8 * punho + 1.2 * np.exp(-((T - l1) / 0.035) ** 2)) * mm; r = np.maximum(rs + folga[:, None], r + (folga * 0.75)[:, None]); r = alisa_linha(alisa_linha(r, 0.8, False).T, 1.2, True).T
    X = (eixo[:, None] + D * r[:, :, None]).reshape(-1, 3); F = []
    for i in range(n - 1):
        for j in range(VOLTA):
            m = (j + 1) % VOLTA; q = (i * VOLTA + j, i * VOLTA + m, (i + 1) * VOLTA + m, (i + 1) * VOLTA + j); F += [(q[0], q[1], q[2]), (q[0], q[2], q[3])] if (i + j) % 2 else [(q[0], q[1], q[3]), (q[1], q[2], q[3])]
    F = np.array(F, np.int64); fora = X[F].mean(1) - np.repeat(eixo, VOLTA, 0)[F].mean(1)
    if ((np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]) * fora).sum(1) < 0).mean() > 0.5: F = F[:, ::-1]
    pr = NaMalha(X, corpo.X, corpo.F, bvh_corpo); Wm = Alisa(F, len(X)).passa(pr.leva(corpo.W), 6); Wm[Wm < 0.004] = 0; Wm /= Wm.sum(1, keepdims=True)
    p = Parte('braco_' + L, X, F, Wm, 'braco'); g_ = np.tile(ang, n); tt = np.repeat(T, VOLTA); rm = np.repeat(r.mean(1), VOLTA)
    # aberta por dentro do braço (270 graus)
    aa = (g_[F] - 270.0) % 360.0; giro = aa.max(1) - aa.min(1) > 180; aa[giro] = np.where(aa[giro] < 180, aa[giro] + 360, aa[giro]); p.UV = np.stack([tt[F], np.radians(aa - 180.0) * 0.045], 2)
    p.campo.update({'t': tt, 'g': g_, 'fora': np.radians(((g_ - 90 + 180) % 360) - 180) * rm, 'd_punho': T1 - tt, 'cotovelo': tt - l1}); partes.append(p); TUBO[L] = p
    Na = p.normais()
    for q, ii, perf in (('punho', n - 1, oval(7.0 * mm, 4.6 * mm, 12, -3.4 * mm)), ('dobra', int(np.argmin(np.abs(T - (T1 - 0.0545)))), oval(4.6 * mm, 3.4 * mm, 8, -1.2 * mm))):
        v = np.arange(ii * VOLTA, (ii + 1) * VOLTA); P0, _, (N0,) = reamostra(X[v], 3.4 * mm, True, [Na[v]]); N0 = unit(alisa_linha(N0, 3, True)); partes.append(cordao('%s_%s' % (q, L), P0, N0, NaMalha(P0, X, F).leva(Wm), perf, True, 'vies', 0.12))
    fo = forro(p, (T1 - tt, 0.03), 2.2 * mm); fo.pose = None; partes.append(fo)
    # dois botões no punho, por fora, no vão entre dois losangos do bordado
    for q, dt in enumerate((0.016, 0.038)):
        i = int(np.argmin(np.abs(T - (T1 - dt)))); v = i * VOLTA + int(np.argmin(np.abs(ang - 135))); b_ = torno('botao_p%d_%s' % (q, L), [(5.4, -0.6), (5.8, 0.9), (5.1, 2.3), (3.8, 2.8), (2.8, 2.3), (0, 2.2)], 16, 'botao'); b_.X *= mm; partes.append(finca(b_, X[v], Na[v], tg[i], Wm[v]))


# ---------------- as dobras em cada pose ----------------
if argumentos():
    q, de = (int(v) for v in argumentos()[0].split('/')); pn = Pano(faz('couro_', gib.X, gib.F, gib.UV)); out = {}; t0 = __import__('time').time()
    r0 = NaMalha(Xk, corpo.X, corpo.F, bvh_corpo); r0 = ((Xk - r0.leva(corpo.X)) * unit(r0.leva(corpo.N))).sum(1); fol = np.clip(r0, 1.5 * mm, np.where(ex['t'] > 0.080, 7.6, 4.5) * mm)
    for nome, lado in POSES[q::de]:
        sg = 1 if lado == 'Left' else -1; A = J[lado + 'Arm']; solto = (1 - suave(0.23, 0.33, np.linalg.norm((Xk - A) * [1, 1, 0.75], axis=1))) * suave(0.0, 0.06, Xk[:, 0] * sg) * suave(Xk[:, 2].min() + 0.02, Xk[:, 2].min() + 0.09, Xk[:, 2])
        solto *= suave(0.052, 0.080, np.linalg.norm((Xk - J['Neck'] - [0, 0, 0.03]) * [1, 1, 0.6], axis=1)); kk = np.maximum(0.004, 0.03 * suave(0.05, 0.13, (Xk - A) @ unit(J[lado + 'ForeArm'] - A))); D = None
        for etapa in ANTES.get(nome, []) + [nome]:
            KC.poe(base.arm, etapa, lado); B = base.matrizes(); P = leva(Xk, W, B); M = giro_da_pele(W, B); cl = colisor(leva(corpo.X, corpo.W, B), corpo.F, pn, P, fol, solto)
            Q = pn.assenta(P, kk, solto, cl, encolhe=0.80, voltas=1500 if isinstance(etapa, str) else 600, Q=None if D is None else P + np.einsum('vij,vj->vi', M, D)); D = np.linalg.solve(M, (Q - P)[:, :, None])[:, :, 0]
        out['%s|%s' % (nome, lado)] = Q; print('[gibão] %s %s: %.0f s' % (nome, lado, __import__('time').time() - t0))
    np.savez_compressed(os.path.join(SAI, 'dobra_%d.npz' % q), malha=Xk, **out); sys.exit(0)
for f_ in sorted(os.listdir(SAI)):
    if f_.startswith('dobra_') and f_.endswith('.npz'):
        z_ = np.load(os.path.join(SAI, f_)); assert len(z_['malha']) == len(Xk) and np.abs(z_['malha'] - Xk).max() < 1e-5, 'as dobras são de outro molde: rode antes "-- i/n" (%s)' % f_
        dobras.update({k: z_[k] for k in z_.files if k != 'malha'})
assert len(dobras) == len(POSES), 'faltam dobras: %d de %d' % (len(dobras), len(POSES))


# ---------------- a tira que fecha a frente ----------------
def ilhos(sx, zc):
    xs = -0.001 + sx * (ABRE(zc) + 10.5 * mm); h = bvh_g.ray_cast(Vector((xs, -0.6, zc)), Vector((0, 1, 0))); return np.array(h[0])


ZI = (1.262, 1.206, 1.150); I = {}
for sx in (1, -1):
    for k, zc in enumerate(ZI):
        P = ilhos(sx, zc); pr = NaMalha(np.array([P, P + [0, 0, 6 * mm]]), Xk, Fk, bvh_g); N = unit(pr.leva(Ng))[0]; I[sx, k] = (P, N, pr); b_ = torno('ilhos_%s%d' % ('E' if sx > 0 else 'D', k), [(6.0, -0.8), (6.3, 0.7), (5.4, 1.7), (4.0, 1.7), (3.0, 0.7), (0, 0.4)], 20, 'metal'); b_.X *= mm
        partes.append(finca(b_, P, N, [0, 0, 1], pr.leva(W)[0], liga=lambda B, ctx, pr=pr: (lambda Q, n_: (Q[0], n_[0], Q[1] - Q[0]))(*segue(pr)(B, ctx))))


def cruza(nome, a, b, alto):
    (Pa, Na, pa), (Pb, Nb, pb) = I[a], I[b]; m = 22; u = np.linspace(0, 1, m); Wa, Wb = pa.leva(W)[0], pb.leva(W)[0]; Wt = Wa * (1 - u)[:, None] + Wb * u[:, None]

    def linha(A_, B_, Na_, Nb_, b):
        N = unit(Na_ * (1 - u)[:, None] + Nb_ * u[:, None]); P = A_ * (1 - u)[:, None] + B_ * u[:, None] + N * ((1.0 + alto * np.sin(math.pi * u)) * mm)[:, None]
        for _ in range(3): P = alisa_linha(empurra(P, b, 1.6 * mm, 0.03), 1.5, False)
        return P, N
    P, N = linha(Pa, Pb, Na, Nb, bvh_cam)

    def liga(B, ctx):
        Qa, na = segue(pa)(B, ctx); Qb, nb = segue(pb)(B, ctx)
        if 'bvh_cam' not in ctx: ctx['bvh_cam'] = arvore(ctx['pano'], F0)
        return linha(Qa[0], Qb[0], na[0], nb[0], ctx['bvh_cam'])
    partes.append(cordao(nome, P, N, Wt, oval(4.4 * mm, 3.2 * mm, 8), False, 'tira', 0.12, liga=liga))


for k in range(2): cruza('cruz_a%d' % k, (1, k), (-1, k + 1), 2.0); cruza('cruz_b%d' % k, (-1, k), (1, k + 1), 5.2)
cruza('cruz_topo', (1, 0), (-1, 0), 2.0)
# as pontas soltas, dos dois ilhoses de baixo
for sx in (1, -1):
    P0, N0, pr0 = I[sx, 2]; m = 16; comp = 0.062 if sx > 0 else 0.052; zz = P0[2] - np.linspace(0, comp, m); xs = P0[0] - sx * 9 * mm * np.sin(np.linspace(0, 2.2, m)); Pp = []
    for xx, z_ in zip(xs, zz):
        h = bvh_g.ray_cast(Vector((xx, -0.6, z_)), Vector((0, 1, 0))); h2 = bvh_cam.ray_cast(Vector((xx, -0.6, z_)), Vector((0, 1, 0))); ys = [q[0].y for q in (h, h2) if q[0] is not None]; Pp.append((xx, min(ys) - 1.4 * mm, z_))
    Pp = alisa_linha(np.array(Pp), 2.0, False); pr = NaMalha(Pp, Xk, Fk, bvh_g); Np = unit(alisa_linha(np.tile(N0, (m, 1)), 1, False)); Wp = np.tile(pr0.leva(W)[0], (m, 1)); k = np.linspace(0, 1, m)[:, None]; Wp = Wp * (1 - 0.6 * k) + pr.leva(W) * 0.6 * k
    ligas = segue(pr); partes.append(cordao('ponta_%s' % ('E' if sx > 0 else 'D'), Pp, Np, Wp, oval(4.4 * mm, 3.2 * mm, 8), False, 'tira', 0.12, liga=ligas, sigma=2.0))
    b_ = torno('conta_%s' % ('E' if sx > 0 else 'D'), [(0, -4.6), (2.6, -4.0), (4.3, -2.0), (4.8, 0), (4.3, 2.0), (2.6, 4.0), (0, 4.6)], 14, 'botao'); b_.X *= mm
    partes.append(finca(b_, Pp[-1] + Np[-1] * 1.6 * mm, Pp[-1] - Pp[-3], Np[-1], Wp[-1], liga=lambda B, ctx, l=ligas: (lambda Q, n_: (Q[-1] + n_[-1] * 1.6 * mm, Q[-1] - Q[-3], n_[-1]))(*l(B, ctx))))

# ---------------- a camisa que continua à vista ----------------
pc = cam.X; esc = molde(pc)
manga_ = np.zeros(len(pc), bool)
for lado, sg in KR.LADOS: manga_ |= (pc[:, 0] * sg > 0.17) & (((pc - J[lado + 'Arm']) @ unit(J[lado + 'ForeArm'] - J[lado + 'Arm'])) > 0.02)
fica = (esc[cam.F].min(1) < 0.012) & ~manga_[cam.F].any(1); pano = copia_de_pano(cam, 'camisa', fica, 1); usa_ = np.zeros(len(pc), bool); usa_[cam.F[fica]] = True; e_ = esc[usa_]
# debaixo da beirada o linho afunda: é ele que cede ao couro, e não o contrário
for v in np.nonzero(e_ > -0.006)[0]:
    h = bvh_g.find_nearest(Vector(pano.X[v]), 0.04)
    if h[0] is not None: n_ = np.array(h[1]); pano.X[v] -= n_ * max((pano.X[v] - np.array(h[0])) @ n_ + 2.8 * mm * float(suave(-0.006, 0.002, e_[v])), 0) * float(suave(-0.006, 0.0, e_[v]))
# por baixo do cadarço a camisa cede um pouco: torcido, o peito a empurrava para cima dele
pano.X = pano.X - pano.N0 * (1.6 * mm * (1 - suave(0.022, 0.045, np.abs(pano.X[:, 0]))) * (pano.X[:, 1] < 0) * suave(1.05, 1.08, pano.X[:, 2]) * (1 - suave(1.27, 1.30, pano.X[:, 2])))[:, None]
solto, acaba = prende_pano(pano, [(gib, suave(-0.018, -0.002, e_))]); partes.append(pano)
print('[gibão] camisa à vista: %d de %d faces' % (fica.sum(), len(cam.F)))


# as mangas justas não têm forma própria: só a pele as leva; e a capa do ombro sai de cima delas
def prepara(B, ctx):
    fs = [KC.chave(ctx['pose'], ctx['lado'])]; ctx['bvh_vista'] = arvore(leva(solto.X + sum(solto.D[f] for f in fs), solto.W, B), solto.F)
    for L, p in TUBO.items(): ctx['bvh_' + L] = arvore(leva(p.X, p.W, B), p.F)



# ---------------- a correia por cima do couro ----------------
capa = faz('capa', np.concatenate([Xk, pano.X]), np.concatenate([Fk, pano.F + len(Xk)]), np.concatenate([gib.UV, pano.UV])); o = KCo.faz_correia(capa, J, None); Xc, Fc, UVc = le(o); Xc = Xc.astype(np.float64)
tudoX, tudoF, tudoW = np.concatenate([Xk, pano.X]), np.concatenate([Fk, pano.F + len(Xk)]), np.concatenate([W, pano.W]); Wc = KCo.pesos_de_couro(Xc, NaMalha(Xc, tudoX, tudoF).leva(tudoW)).astype(np.float64)
cor = Parte('correia', Xc, Fc, Wc, 'correia', UVc); cor.pose = lambda B, ctx: KCo.na_pose(Xc, tudoX, tudoF, np.concatenate([ctx['gibao'], ctx['camisa']]))
formas_corretivas(base, 'Camisa', cam, partes + [cor], prepara); acaba(); grava(os.path.join(SAI, 'correia.npz'), [cor])

# ---------------- textura: as ilhas ----------------
grupos = [[(gib, f_)] for f_ in uv_caixa(gib)] + [[(TUBO['E'], None), (TUBO['D'], None)]]
fo = [p for p in partes if p.nome == 'gibao_forro'][0]; sel = (d_tudo[gib.F] < 0.050).any(1); fo.UV = gib.UV[sel][:, ::-1]; onde_f = np.nonzero(sel)[0]
for tinta, larg, alto in (('vies', 0.12, 0.016), ('tira', 0.12, 0.013)):
    g_ = [(p, None) for p in partes if p.tinta == tinta]
    for p, _ in g_: p.UV = p.UV * [larg, alto]
    grupos.append(g_)
for tinta, lado_ in (('metal', 0.026), ('botao', 0.026)):
    g_ = [(p, None) for p in partes if p.tinta == tinta]
    for p, _ in g_: p.UV = p.UV * lado_
    grupos.append(g_)
esc_uv = desdobra(grupos); fo.UV = gib.UV[sel][:, ::-1]
for p in partes:
    if p.nome.startswith('braco_') and p.nome.endswith('_forro'): q = TUBO[p.nome[6]]; s_ = ((q.campo['d_punho'])[q.F] < 0.03).any(1); p.UV = q.UV[s_][:, ::-1]
print('[gibão] textura: %.0f pixels por metro em 2048, %d ilhas' % (esc_uv * 2048, len(grupos)))
grava(os.path.join(SAI, 'gibao.npz'), partes, escala=esc_uv)
