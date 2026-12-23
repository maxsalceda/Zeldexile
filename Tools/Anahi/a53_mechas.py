"""a53: mechas próprias da frente e do ombro, ossos em cadeia, pesos, UV e tinta por vértice do cabelo. Lê a52.npz e a40.blend; sai a53.blend e a53.json (cadeias, colisores)."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, an_campo as AC, bpy, json, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
t0 = time.time()
def diz(*a): print('[a53]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
sv = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a40.blend'); O = bpy.data.objects; arm = O['Anahi']
XH, FH = np.load(A.OUT + '/a52.npz')['X'], np.load(A.OUT + '/a52.npz')['F']; nH = len(XH)
def bvh(objs):
    P, F, n = [], [], 0
    for o in objs: x = U.co(O[o]); P.append(x); F.append(U.tris(O[o])[0] + n); n += len(x)
    P, F = np.vstack(P), np.vstack(F); return BVHTree.FromPolygons(P.tolist(), F.tolist()), P, F
vestida, PV, FV = bvh(['Anahi_Corpo', 'Anahi_Camisa', 'Anahi_Calca', 'Anahi_Rosto'])
def afasta(p, folga):
    for _ in range(4):
        q, nn, _, d = vestida.find_nearest(Vector(p)); q, nn = np.array(q), np.array(nn); s = (p - q) @ nn; dd = d if s >= 0 else -d
        if dd >= folga: break
        v = (p - q) / d if d > 1e-5 and s >= 0 else (nn if d <= 1e-5 else (q - p) / d); p = p + v * (folga - dd)
    return p
# ================= mechas próprias
MX, MF, MUV, MS, MCH = [], [], [], [], []; base = 0; CEN = {}
def mecha(nome, G, N, hw, ht, lados=12, voltas=34, u0=.0, cad=None, curva=7., folga=.007, livre_acima=1.43, vinco=.10):
    """G: pontos da linha do meio; N: para onde olha o dorso em cada um; hw/ht: meia largura e meia espessura em cada um."""
    global base
    G, N, hw, ht = [np.array(k, float) for k in (G, N, hw, ht)]; s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(G, axis=0), axis=1))]; t = s[-1] * (1 - (1 - np.linspace(0, 1, voltas)) ** 1.15); L = lambda V: np.stack([AC.liso(t, s, V[:, j]) for j in range(V.shape[1])], 1)
    P = L(G); N0 = L(N); W = L(hw[:, None])[:, 0]; H = L(ht[:, None])[:, 0]; ponta = np.clip((s[-1] - t) / (s[-1] * .30), 0, 1) ** .62; raiz = np.sqrt(np.clip(t / .055, .02, 1)); W, H = W * ponta * raiz, H * np.sqrt(ponta) * raiz
    th = np.linspace(0, 2 * np.pi, lados, endpoint=False); ca, sa = np.cos(th), np.sin(th); a = np.sign(ca) * np.abs(ca) ** .85; b = sa * (1 - .30 * ca * ca) - vinco * np.exp(-((a - .25) / .14) ** 2) * (sa > .1); des = np.zeros_like(P); P0 = P.copy()
    for volta in range(7):
        P = P0 + des; T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1)[:, None]; NN = N0 - (N0 * T).sum(1)[:, None] * T; NN /= np.linalg.norm(NN, axis=1)[:, None]; B = np.cross(T, NN)
        V = P[:, None] + B[:, None] * (a[None] * W[:, None])[..., None] + NN[:, None] * (b[None] * H[:, None] - curva * (a[None] * W[:, None]) ** 2)[..., None]
        if volta == 6: break
        # o dorso inteiro fora da roupa: cada volta de lados anda o que a pior quina pede
        for i in range(voltas):
            if P[i, 2] > livre_acima: continue
            pior = np.zeros(3)
            for v in V[i, ::2]:
                q = afasta(v, folga) - v
                if np.linalg.norm(q) > np.linalg.norm(pior): pior = q
            des[i] += pior
        for _ in range(5 if volta < 5 else 3): des[1:-1] = .5 * des[1:-1] + .25 * (des[2:] + des[:-2]); des[-1] = .5 * des[-1] + .5 * des[-2]
    V = V[:-1].reshape(-1, 3); m = voltas - 1; V = np.vstack([V, P[-1], P[0]]); f = []
    i, j = [k.ravel() for k in np.mgrid[0:m - 1, 0:lados]]; p, q, r, s_ = i * lados + j, i * lados + (j + 1) % lados, (i + 1) * lados + (j + 1) % lados, (i + 1) * lados + j; f = [np.stack([p, s_, r], 1), np.stack([p, r, q], 1)]; j = np.arange(lados); f += [np.stack([(m - 1) * lados + j, np.full(lados, m * lados), (m - 1) * lados + (j + 1) % lados], 1), np.stack([(j + 1) % lados, np.full(lados, m * lados + 1), j], 1)]; f = np.concatenate(f)
    vol = np.einsum('ij,ij->', V[f[:, 0]], np.cross(V[f[:, 1]], V[f[:, 2]])); f = f if vol > 0 else f[:, ::-1]; al = np.r_[np.repeat(t[:-1], lados), t[-1], 0]; la = np.r_[(a[None] * W[:-1, None]).ravel(), 0, 0]
    MX.append(V); MF.append(f + base); MUV.append(np.stack([u0 + la / .62, 1.62 - al / 1.0], 1)); MS.append(al / s[-1]); MCH.append(np.full(len(V), -1 if cad is None else cad)); base += len(V); return P, np.stack([np.interp(s, t, P[:, j]) for j in range(3)], 1)
nomes_cad = {}
for lado, l in (('E', 1), ('D', -1)):
    k = lambda pts: [(x * l, y, z) for x, y, z in pts]; r = 0 if l > 0 else .006      # os dois lados não são espelho exato
    prin = [(.0790, -.024, 1.585), (.0865, -.029, 1.535), (.0930, -.031, 1.480), (.0930, -.031, 1.425), (.0880, -.042, 1.382), (.0880, -.068, 1.340), (.0935, -.098, 1.300), (.1000, -.119, 1.260), (.1035, -.127, 1.222), (.0960, -.131, 1.190 - r), (.0760, -.134, 1.166 - r)]; nor = [(1, -.25, .1), (1, -.3, .05), (1, -.35, 0), (1, -.5, 0), (.9, -.8, .1), (.7, -1, .4), (.55, -1, .45), (.45, -1, .25), (.35, -1, .05), (.2, -1, 0), (0, -1, 0)]
    CEN['Frente' + lado], dd = mecha('p' + lado, k(prin), k(nor), [.020, .025, .027, .026, .024, .023, .022, .021, .018, .015, .011], [.006, .008, .009, .009, .009, .009, .009, .009, .008, .007, .005], lados=16, voltas=44, u0=.31 * l, cad=100 + (l < 0))
    d = dd * [l, 1, 1]; fino = d + [-.0165, -.012, 0]; fino[:2] += [.006, .0, 0]; fino = np.vstack([fino[:8], fino[7] + [-.0050, -.012, -.030 + r], fino[7] + [-.0165, -.015, -.056 + r]])
    CEN['Fio' + lado], _ = mecha('f' + lado, k(fino), k(nor[:10]), [.008, .010, .011, .0105, .010, .0095, .009, .008, .006, .004], [.004, .0055, .006, .006, .006, .006, .0055, .005, .004, .003], lados=10, voltas=36, u0=.24 * l, cad=102 + (l < 0), curva=10)
    fora = np.vstack([d[:7] + [.013, .021, 0], d[6] + [.0225, .010, -.034], d[6] + [.0285, -.004, -.066 - r], d[6] + [.0245, -.012, -.097 - r]]); mecha('o' + lado, k(fora), k(nor[:10]), [.011, .014, .015, .014, .013, .012, .011, .009, .007, .004], [.005, .0065, .007, .007, .007, .006, .006, .005, .004, .003], lados=10, voltas=36, u0=.38 * l, cad=100 + (l < 0), curva=10)
    solto = np.vstack([d[:6] + [-.004, -.021, 0], d[5] + [-.0125, -.042, -.026], d[5] + [-.0145, -.058, -.052 + r], d[5] + [-.0210, -.066, -.074 + r]]); mecha('s' + lado, k(solto), k(nor[:9]), [.004, .0055, .006, .0055, .005, .0045, .004, .003, .002], [.003, .004, .004, .004, .004, .0035, .003, .0025, .002], lados=8, voltas=30, u0=.20 * l, cad=102 + (l < 0), curva=0)
    # do lado da cabeça para trás do ombro: cobrem a emenda onde o cabelo encostava na camisa
    omb = [(.094, -.002, 1.560), (.1050, .002, 1.500), (.1155, .011, 1.445), (.1240, .031, 1.400), (.1330, .062, 1.352), (.1450, .096, 1.300), (.1560, .122, 1.240), (.1690, .141, 1.175), (.1840, .154, 1.110), (.1960, .160, 1.045), (.1990, .162, .985 + r), (.1930, .164, .930 + r)]; no = [(1, .0, .1), (1, .05, 0), (1, .1, 0), (1, .2, .1), (1, .3, .25), (1, .5, .3), (1, .7, .2), (1, .9, .1), (1, 1, .1), (1, 1, 0), (1, 1, 0), (1, 1, 0)]
    mecha('b' + lado, k(omb), k(no), [.018, .024, .026, .025, .023, .021, .019, .017, .015, .013, .010, .006], [.006, .008, .009, .009, .008, .008, .008, .007, .007, .006, .005, .004], lados=14, voltas=46, u0=.44 * l, folga=.006)
    f2 = np.array(omb) + [.010, -.014, 0]; f2 = np.vstack([f2[1:9], [.2030, .138, 1.060], [.2110, .143, 1.005 - r], [.2090, .147, .960 - r]]); mecha('c' + lado, k(f2), k(no[1:12]), [.006, .008, .009, .009, .008, .008, .007, .007, .006, .005, .003], [.004, .005, .005, .005, .005, .005, .005, .004, .004, .003, .002], lados=8, voltas=40, u0=.41 * l, curva=0, folga=.006)
XM, FM, UM, SM, CM = np.vstack(MX), np.vstack(MF), np.vstack(MUV), np.concatenate(MS), np.concatenate(MCH); X = np.vstack([XH, XM]); F = np.vstack([FH, FM + nH]); n = len(X); diz('mechas próprias: %d vértices, %d triângulos; total %d / %d' % (len(XM), len(FM), n, len(F)))
# ================= cadeias
cad, linhas = [], {}; ZR = 1.495
fmax = lambda h: np.interp(h, [1.30, 1.35, 1.40, 1.45, 1.52], np.radians([60, 63, 78, 95, 104])); az = np.arctan2(X[:, 0], X[:, 1]); tt = az / fmax(X[:, 2])
TK = np.linspace(-.92, .92, 9); atras = (np.arange(n) < nH) & (X[:, 1] > 0); rad = np.hypot(X[:, 0], X[:, 1])
def meio(t, h):
    f = t * fmax(h)
    for lz, la in ((.010, .05), (.02, .10), (.03, .16)):
        k = atras & (np.abs(X[:, 2] - h) < lz) & (np.abs(az - f) < la)
        if k.sum() > 6: r = .5 * (rad[k].min() + rad[k].max()); return np.array([np.sin(f) * r, np.cos(f) * r, h]), .5 * (rad[k].max() - rad[k].min())
    return None, None
NOM = ['CostasD4', 'CostasD3', 'CostasD2', 'CostasD1', 'CostasM', 'CostasE1', 'CostasE2', 'CostasE3', 'CostasE4']; pontas = []
for t, nome in zip(TK, NOM):
    k = atras & (np.abs(tt - t) < .10); zp = max(.80, np.quantile(X[k][:, 2], .002) + .004); nb = 8; hs = np.linspace(ZR, zp, nb + 1); J, R = [], []
    for h in hs:
        p, e = meio(t, h)
        if p is None: p = 2 * J[-1] - J[-2]; p[2] = h; e = R[-1]
        J.append(p); R.append(e)
    J = np.array(J); R = np.clip(R, .005, .016); 
    for _ in range(3): J[1:-1] = .5 * J[1:-1] + .25 * (J[2:] + J[:-2])
    cad.append(dict(nome=nome, lugar='nuca' if abs(t) < .3 else 'costas', J=J, raios=R, rig=(.36, .16))); pontas.append(J[-1][2])
def linha(nome, P, nb, r0, r1, lugar, rig, ini=0):
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; J = np.stack([np.interp(np.linspace(ini, s[-1], nb + 1), s, P[:, j]) for j in range(3)], 1); cad.append(dict(nome=nome, lugar=lugar, J=J, raios=np.linspace(r0, r1, nb + 1), rig=rig))
for l in 'ED': linha('Frente' + l, CEN['Frente' + l], 7, .009, .006, 'mecha', (.34, .15), .060)
for l in 'ED': linha('Fio' + l, CEN['Fio' + l], 6, .006, .004, 'mecha', (.30, .12), .060)
XF = np.array([-.050, -.026, -.001, .025, .050]); fr = (np.arange(n) < nH) & (X[:, 1] < -.072)
def frente(x, h, dx): k = fr & (np.abs(X[:, 2] - h) < .008) & (np.abs(X[:, 0] - x) < dx); return X[k][:, 1].min() + .004 if k.any() else None
for i, x in enumerate(XF):
    k = fr & (np.abs(X[:, 0] - x) < .012); zp = X[k][:, 2].min() + .002; J = []
    for h in np.linspace(1.612, zp, 3): y_ = frente(x, h, .014); J.append([x, y_ if y_ is not None else J[-1][1], h])
    cad.append(dict(nome='Franja%d' % (i + 1), lugar='franja', J=np.array(J), raios=np.full(3, .005), rig=(.85, .60))); print('franja', i + 1, np.round(J, 3).tolist())
for l, s in (('E', 1), ('D', -1)):
    k = (np.arange(n) < nH) & (X[:, 0] * s > .064) & (X[:, 1] < -.040) & (X[:, 2] < 1.62); Q = X[k]; zp = Q[:, 2].min(); J = []
    for h in np.linspace(1.605, zp + .002, 4): q = Q[np.abs(Q[:, 2] - h) < .008]; J.append([q[:, 0].mean(), q[:, 1].mean(), h] if len(q) else [J[-1][0], J[-1][1], h])
    cad.append(dict(nome='Lateral' + l, lugar='lateral', J=np.array(J), raios=np.full(4, .006), rig=(.60, .35))); print('lateral', l, np.round(J, 3).tolist())
IX = {c['nome']: i for i, c in enumerate(cad)}; ossos = []; pri = []
for c in cad: c['ossos'] = ['Cabelo%s_%d' % (c['nome'], i + 1) for i in range(len(c['J']) - 1)]; pri.append(len(ossos) + 1); ossos += c['ossos']
diz('cadeias %d, ossos %d; pontas de trás %s' % (len(cad), len(ossos), np.round(pontas, 3).tolist()))
# ================= pesos: coluna 0 é a cabeça
W = np.zeros((n, len(ossos) + 1), np.float32)
def ao_longo(c, s):
    """s: 0 na raiz, 1 na ponta -> pares (osso, peso), troca suave em torno de cada junta"""
    m = len(cad[c]['ossos']); q = np.clip(s, 0, 1) * m - .5; i = np.floor(q).astype(int); f = q - i; f = f * f * (3 - 2 * f); return pri[c] + np.clip(i, 0, m - 1), pri[c] + np.clip(i + 1, 0, m - 1), f
def soma(v, c, s, p):
    a, b, f = ao_longo(c, s); np.add.at(W, (v, a), p * (1 - f)); np.add.at(W, (v, b), p * f)
def srel(c, P):
    J = cad[c]['J']; h = J[:, 2]; return np.interp(-P[:, 2], -h, np.linspace(0, 1, len(h)))
cabeca = np.ones(n)
# costas e as mechas do ombro
v = np.nonzero(((np.arange(n) < nH) & ((X[:, 1] > -.028) | (X[:, 2] < 1.44))) | np.r_[np.zeros(nH, bool), CM < 0])[0]; solta = 1 - sv(X[v][:, 2], 1.455, 1.530); q = np.interp(np.clip(tt[v], -.92, .92), TK, np.arange(9)); i = np.clip(np.floor(q).astype(int), 0, 7); f = q - i; f = f * f * (3 - 2 * f)
for c in range(9):
    for alvo, p in ((i, 1 - f), (i + 1, f)): k = (alvo == c) & (p * solta > 0); soma(v[k], c, srel(c, X[v[k]]), (p * solta)[k])
cabeca[v] = 1 - solta
# mechas da frente
for lz, nome in ((100, 'FrenteE'), (101, 'FrenteD'), (102, 'FioE'), (103, 'FioD')):
    v = nH + np.nonzero(CM == lz)[0]; c = IX[nome]; J = cad[c]['J']; solta = 1 - sv(X[v][:, 2], J[0, 2] - .025, J[0, 2] + .025); soma(v, c, srel(c, X[v]), solta); cabeca[v] = 1 - solta
# franja e laterais
v = np.nonzero((np.arange(n) < nH) & (X[:, 1] < -.040) & (X[:, 2] < 1.622) & (X[:, 2] > 1.44))[0]; P = X[v]; lat = sv(np.abs(P[:, 0]), .056, .070); solta = (1 - sv(P[:, 2], 1.588, 1.618)) * sv(-P[:, 1], .040, .062); q = np.interp(P[:, 0], XF, np.arange(5)); i = np.clip(np.floor(q).astype(int), 0, 3); f = q - i; f = f * f * (3 - 2 * f); W[v] = 0
for c in range(5):
    for alvo, p in ((i, 1 - f), (i + 1, f)): p_ = p * solta * (1 - lat); k = (alvo == c) & (p_ > 0); g = IX['Franja%d' % (c + 1)]; soma(v[k], g, srel(g, P[k]), p_[k])
for l, s in (('E', 1), ('D', -1)): p_ = solta * lat * (P[:, 0] * s > 0); k = p_ > 0; g = IX['Lateral' + l]; soma(v[k], g, srel(g, P[k]), p_[k])
cabeca[v] = 1 - solta; W[:, 0] = cabeca
E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]
for _ in range(6): W = .5 * W + .5 * np.stack([np.bincount(E[:, 0], W[E[:, 1], j], n) + np.bincount(E[:, 1], W[E[:, 0], j], n) for j in range(W.shape[1])], 1) / gr
c4 = np.sort(W, 1)[:, -4][:, None]; W = np.where(W >= c4, W, 0); W[W < .01] = 0; W /= W.sum(1)[:, None]; diz('pesos: até %d por vértice, %.0f%% dos vértices com osso de cabelo' % ((W > 0).sum(1).max(), 100 * (W[:, 0] < .5).mean()))
# ================= malha, UV, normais e tinta
if 'Cabelo' in O: bpy.data.objects.remove(O['Cabelo'])
me = bpy.data.meshes.new('Anahi_Cabelo'); me.from_pydata(X.tolist(), [], F.tolist()); o = bpy.data.objects.new('Anahi_Cabelo', me); bpy.context.scene.collection.objects.link(o)
u = np.zeros((n, 2)); u[:, 0] = np.arctan2(X[:, 0], X[:, 1] + .010) / (2 * np.pi); u[:, 1] = X[:, 2]; u[nH:] = UM; L = u[F]; d = L[:, :, 0].max(1) - L[:, :, 0].min(1) > .5; k = L[d]; k[:, :, 0] = np.where(k[:, :, 0] < 0, k[:, :, 0] + 1, k[:, :, 0]); L[d] = k; me.uv_layers.new(name='UVMap').data.foreach_set('uv', L.ravel())
N = np.zeros_like(X); fn = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); [np.add.at(N, F[:, j], fn) for j in range(3)]; N /= np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]; lap = lambda Y: np.stack([np.bincount(E[:, 0], Y[E[:, 1], a], n) + np.bincount(E[:, 1], Y[E[:, 0], a], n) for a in range(Y.shape[1])], 1) / gr
S = N.copy()
for _ in range(3): S = .5 * S + .5 * lap(S); S /= np.maximum(np.linalg.norm(S, axis=1), 1e-9)[:, None]
curv = ((X - lap(X)) * N).sum(1) / .004
for _ in range(2): curv = .5 * curv + .5 * lap(curv[:, None])[:, 0]
crista = np.clip(.5 + curv * 1.2, 0, 1)
tudo = BVHTree.FromPolygons(np.vstack([X, U.co(O['Anahi_Rosto'])]).tolist(), np.vstack([F, U.tris(O['Anahi_Rosto'])[0] + n]).tolist()); rng = np.random.default_rng(3); D = rng.normal(size=(18, 3)); D /= np.linalg.norm(D, axis=1)[:, None]; luz = np.zeros(n)
for i in range(n):
    nn = N[i]; p = Vector(X[i] + nn * .0012); q = 0.; T_ = 0.
    for d_ in D:
        c = d_ @ nn; v_ = d_ if c > 0 else d_ - 2 * c * nn; c = abs(c); T_ += c
        if tudo.ray_cast(p, Vector(v_), .045)[0] is None: q += c
    luz[i] = q / T_
for _ in range(2): luz = .5 * luz + .5 * lap(luz[:, None])[:, 0]
fio = np.zeros(n); baixo = np.interp(np.clip(np.abs(tt), 0, .92), np.abs(TK[4:]), np.maximum(pontas[4:], pontas[:5][::-1])); fio[:nH] = (1 - sv(X[:, 2], baixo, baixo + .17))[:nH]; fio[nH:] = sv(SM, .55, 1.0); fio *= X[:, 2] < 1.45
cor = np.stack([fio, luz, crista, np.zeros(n)], 1).astype(np.float32); COR = O['Anahi_Corpo'].data.color_attributes[0].name; me.color_attributes.new(COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor.ravel()); diz('luz entre as mechas: mediana %.2f' % np.median(luz))
me.use_auto_smooth = True; me.auto_smooth_angle = np.pi; me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); me.normals_split_custom_set_from_vertices(S.tolist())
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
for c in cad:
    pai = eb['Head']
    for i, nome in enumerate(c['ossos']):
        b = eb.new(nome); b.head = c['J'][i]; b.tail = c['J'][i + 1]; b.parent = pai; b.use_connect = False; b.use_deform = True; b.align_roll(Vector((0, -1, 0)) if c['lugar'] in ('franja', 'mecha', 'lateral') else Vector((0, 1, 0))); pai = b
bpy.ops.object.mode_set(mode='OBJECT'); U.poe_pesos(o, W, ['Head'] + ossos); o.parent = arm; o.modifiers.new('Armature', 'ARMATURE').object = arm
# ================= colisores: medidos no corpo vestido
un = lambda p: [round(float(-p[0]), 5), round(float(p[2]), 5), round(float(-p[1]), 5)]; jt = {b.name: np.array(b.head_local) for b in arm.data.bones}; col = []
tron = np.vstack([U.co(O['Anahi_Camisa']), U.co(O['Anahi_Calca'])]); Wc, gc = U.matriz_pesos(O['Anahi_Corpo']); 
def deitada(osso, h, corpo_, larg):
    k = (np.abs(corpo_[:, 2] - h) < .012) & (np.abs(corpo_[:, 0]) < larg); q = corpo_[k]; y0, y1 = np.quantile(q[:, 1], [.01, .99]); r = .5 * (y1 - y0) - .004; w = max(.01, np.quantile(np.abs(q[:, 0]), .98) - r); col.append(dict(osso=osso, a=un((-w, .5 * (y0 + y1), h)), b=un((w, .5 * (y0 + y1), h)), raio_a=round(float(r), 4), raio_b=round(float(r), 4))); return w, r
for osso, h, larg in (('Spine2', 1.315, .13), ('Spine2', 1.25, .135), ('Spine1', 1.18, .14), ('Spine1', 1.11, .15), ('Spine', 1.04, .16), ('Hips', .96, .18), ('Hips', .89, .19)): w, r = deitada(osso, h, tron, larg); print('  %s z %.2f: meia largura %.3f, raio %.3f' % (osso, h, w + r, r))
def capsula(osso, a, b, ra, rb): col.append(dict(osso=osso, a=un(a), b=un(b), raio_a=ra, raio_b=rb))
capsula('Head', (0, -.030, 1.580), (0, .012, 1.580), .083, .083); capsula('Head', (0, -.075, 1.475), (0, -.02, 1.500), .038, .055); capsula('Neck', jt['Neck'], jt['Head'], .052, .050)
for s in ('Left', 'Right'):
    capsula(s + 'Shoulder', jt[s + 'Shoulder'] * [1, 1, 1], jt[s + 'Arm'], .045, .052); capsula(s + 'Arm', jt[s + 'Arm'], jt[s + 'ForeArm'], .052, .040); capsula(s + 'ForeArm', jt[s + 'ForeArm'], jt[s + 'Hand'], .038, .028); m = jt[s + 'Hand']; capsula(s + 'Hand', m, m + (jt[s + 'HandMiddle1'] - m) * 1.1, .030, .034); capsula(s + 'UpLeg', jt[s + 'UpLeg'] + [0, .012, -.03], jt[s + 'Leg'], .088, .058)
# a camisa se move por cima destas cápsulas quando os braços sobem: quem segura o cabelo por fora dela são as esferas de a55_panos.py
viz = {}
for i, c in enumerate(cad): viz[c['nome']] = [NOM[j] for j in (i - 1, i + 1) if 0 <= j < 9] if i < 9 else []
for l in 'ED': viz['Frente' + l] = ['Fio' + l]; viz['Fio' + l] = ['Frente' + l]
for i in range(1, 6): viz['Franja%d' % i] = ['Franja%d' % j for j in (i - 1, i + 1) if 1 <= j <= 5]
js = dict(cadeias=[dict(nome=c['nome'], lugar=c['lugar'], ossos=c['ossos'], raios=[round(float(r), 4) for r in c['raios']], ponta=un(c['J'][-1]), rigidez=c['rig'][0], rigidez_ponta=c['rig'][1], vizinhas=viz[c['nome']]) for c in cad], colisores=col); json.dump(js, open(A.OUT + '/a53.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
m = bpy.data.materials.new('cabelo'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); e = nt.nodes.new('ShaderNodeBsdfDiffuse'); e.inputs[0].default_value = (.05, .03, .08, 1); m.diffuse_color = (.10, .06, .15, 1); s_ = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(e.outputs[0], s_.inputs[0]); me.materials.append(m); o.color = (.30, .24, .38, 1)
bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a53.blend', compress=True); diz('pronto; colisores', len(col))
