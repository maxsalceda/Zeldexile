"""lz50: as roupas da Luzia, cada uma uma peça, nascidas da pele do corpo base na pose de repouso e com os pesos dela: blusa de manga fofa, pantalona, cinto de sementes, colar e brincos.
A blusa e a pantalona usam a UV da própria pele, então a tinta (lz55_tinta.py) sabe onde está cada ponto. Também mede a pele que cada uma esconde. Sai Builds/corpobase/luzia/luzia_pronta.blend e roupas.npz.
blender -b --factory-startup -P Tools/CorpoBase/lz50_roupas.py"""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/CorpoBase')
from cb_util import *
import base64, zlib, bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
LZ = OUT + '/luzia'; bpy.ops.wm.open_mainfile(filepath=LZ + '/luzia_cabelo.blend'); O = bpy.data.objects; arm = O['Mulher']; c = O['Mulher_Corpo']; J = {b.name: np.array(b.head_local) for b in arm.data.bones}; PAI = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}
X, (F, Lt) = U.co(c).astype(float), U.tris(c)[:2]; uvc = uv(c.data, 'UVMap')[Lt.ravel()].reshape(-1, 3, 2); W, g = U.matriz_pesos(c); W = quatro(W); g = list(g); N = normais_de(c)
for k in ('Head', 'Hips'):
    if k not in g: g.append(k); W = np.hstack([W, np.zeros((len(W), 1))])
# pano solto segue o osso do membro, não o músculo
mus = [m['osso'] for m in json.load(open(JOGO + '/Moradores/base_mulher_rig.json', encoding='utf-8'))['musculos']]
for k in mus:
    if k in g: W[:, g.index(PAI[k])] += W[:, g.index(k)]; W[:, g.index(k)] = 0
ax = np.abs(X[:, 0]); y, z = X[:, 1], X[:, 2]; mn = lambda a, b, k=.006: -k * np.logaddexp(-a / k, -b / k)
def soma(*t): return sum(W[:, j] for j, k in enumerate(g) if any(q in k for q in t) and not k.startswith('Spine'))
braco = soma('Arm', 'Hand', 'Elbow', 'Wrist', 'Encaixe_Mao'); print('[lz50] corpo: %d pontos; ossos do braço: %s' % (len(X), [k for k in g if 'Arm' in k][:6]))
# ------------------------------------------------------------------------------------------------ cortar a pele
def recorta(f):
    """o pedaço da pele em que f > 0, cortado certinho na barra; a UV vai por canto"""
    nd = (f > 0)[F].sum(1); T = [tuple(t) for t in F[nd == 3].tolist()]; Q = [q for q in uvc[nd == 3]]; novos = {}; Xs, Ns, Ws, fs = [X], [N], [W], [f]; m = [len(X)]
    for i in np.nonzero((nd == 1) | (nd == 2))[0]:
        t, q = list(F[i]), list(uvc[i])
        while not (f[t[0]] > 0 and not f[t[2]] > 0): t, q = t[1:] + t[:1], q[1:] + q[:1]
        def corte(i0, i1):
            a, b = t[i0], t[i1]; k = (min(a, b), max(a, b)); e = f[a] / (f[a] - f[b])
            if k not in novos: novos[k] = m[0]; m[0] += 1; Xs.append((X[a] + (X[b] - X[a]) * e)[None]); Ns.append((N[a] + (N[b] - N[a]) * e)[None]); Ws.append((W[a] + (W[b] - W[a]) * e)[None]); fs.append(np.zeros(1))
            return novos[k], q[i0] + (q[i1] - q[i0]) * e
        if f[t[1]] > 0: (p, up_), (r, ur) = corte(1, 2), corte(2, 0); T += [(t[0], t[1], p), (t[0], p, r)]; Q += [np.array([q[0], q[1], up_]), np.array([q[0], up_, ur])]
        else: (p, up_), (r, ur) = corte(0, 1), corte(2, 0); T.append((t[0], p, r)); Q.append(np.array([q[0], up_, ur]))
    XX, NN, WW, ff = np.vstack(Xs), unit(np.vstack(Ns)), np.vstack(Ws), np.concatenate(fs); T = np.array(T); us, inv = np.unique(T, return_inverse=True); return XX[us], NN[us], WW[us], ff[us], inv.reshape(-1, 3), np.array(Q), us
def alisa(V, E, k, n): 
    for _ in range(n): V = V + k * (media(E, V, len(V)) - V)
    return V
def beira(T): b = voltas(T); print('   barras', [len(q) for q in b]); return b
def estica(X0, N0, T, folga, voltas_=160, passo=.5):
    """uma membrana esticada por cima da pele: nunca mais perto dela que a folga, e reta onde a pele afunda"""
    E = arestas(T); n = len(X0); bo = np.zeros(n, bool); B = voltas(T); [bo.__setitem__(b, True) for b in B]; Y = X0 + N0 * folga[:, None]; Eb = np.array([(b[i], b[(i + 1) % len(b)]) for b in B for i in range(len(b))]); so = ~bo
    for i in range(voltas_):
        M = media(E, Y, n); M[bo] = media(Eb, Y, n)[bo]; Y = Y + passo * (M - Y); d = ((Y - X0) * N0).sum(1); Y = Y + N0 * np.maximum(folga - d, 0)[:, None]
        # a barra não corre pela pele: fica na altura em que foi cortada
        Y[bo] = X0[bo] + N0[bo] * ((Y - X0) * N0).sum(1)[bo][:, None]
    return Y, E, B
def forro(Y, T, uvT, W_, f, fundo, grosso=.0014):
    """o avesso das barras abertas, visto por baixo da manga e da calça: a mesma malha virada, um fio para dentro, só perto da barra"""
    n_ = unit(normais(Y, T)); k = (f[T] < fundo).all(1); us, inv = np.unique(T[k], return_inverse=True); n = len(Y); t = inv.reshape(-1, 3) + n; bo = f[us] <= 1e-9; Y2 = Y[us] - n_[us] * np.where(bo, 0, grosso)[:, None]
    return np.vstack([Y, Y2]), np.vstack([T, t[:, ::-1]]), np.concatenate([uvT, uvT[k][:, ::-1]]), np.vstack([W_, W_[us]]), np.vstack([n_, -n_[us]]), np.concatenate([f, f[us]])
def esconde(f, limite):
    """a pele que some debaixo da peça (células do mapa da pele em que todos os pontos estão bem cobertos), como em cb30"""
    L = 1024; uvb = np.zeros((len(X), 2)); uvb[F.ravel()] = uvc.reshape(-1, 2); cel = np.clip((uvb * L).astype(int), 0, L - 1); k = cel[:, 1] * L + cel[:, 0]; sob = f > limite; n_, s_ = np.bincount(k, minlength=L * L), np.bincount(k, sob, L * L); lig, des = ((n_ > 0) & (s_ == n_)).reshape(L, L), ((n_ > 0) & (s_ < n_)).reshape(L, L); viz = lambda a: a | np.roll(a, 1, 0) | np.roll(a, -1, 0) | np.roll(a, 1, 1) | np.roll(a, -1, 1)
    for _ in range(4): a, b = viz(lig), viz(des); lig, des = lig | (a & ~b & ~des), des | (b & ~a & ~lig)
    return base64.b64encode(zlib.compress(np.packbits(lig.ravel(), bitorder='little').tobytes(), 9)).decode(), 100 * lig.ravel()[k][sob].mean()
FICHA = {}; TINTA = {}
def peca(nome, mat, X_, T_, uvT, W_, N_, f=None, limite=None, cor=None, mexe=None):
    malha('Luzia_' + nome, X_, T_, dict(UVMap=uvT.reshape(-1, 2), **({} if mexe is None else dict(UV3=mexe[T_.ravel()]))), ['luzia_' + mat], np.zeros(len(T_), int), N_, W_, g, arm, cor); d = {}
    if limite: d['mascara'], q = esconde(f, limite); d['mascara_lado'] = 1024
    FICHA[nome] = d; print('[lz50] %s: %d triângulos%s' % (nome, len(T_), '; esconde %.0f%% da pele debaixo dela' % q if limite else ''))
def fita(Y_, T_, N_, W_, a, v, usa, v0, v1, passo, linha, NA=420, alto=.0009, calma=14):
    """uma fita bordada costurada por cima da roupa, com malha e UV só dela: a (ângulo) corre ao longo da barra, v (m) é a distância até ela. Cada ponto da fita é achado no pano, então ela segue as dobras e os ossos dele"""
    vs = np.r_[0, .03, .08, np.linspace(.16, .84, 7), .92, .97, 1.]; NV = len(vs); va = v0 + (v1 - v0) * vs; aa = -np.pi + np.arange(NA) / NA * 2 * np.pi; I = np.full((NA, NV), -1); BW = np.zeros((NA, NV, 3))
    t = T_[usa[T_].all(1)]; t = t[(v[t].max(1) > v0) & (v[t].min(1) < v1)]; A_, V_ = a[t], v[t]; A_ = np.where(A_ - A_[:, :1] > np.pi, A_ - 2 * np.pi, np.where(A_ - A_[:, :1] < -np.pi, A_ + 2 * np.pi, A_))
    for k in range(len(t)):
        for volta in (-2 * np.pi, 0, 2 * np.pi):
            p, q = A_[k] + volta, V_[k]; i = np.nonzero((aa >= p.min() - 1e-9) & (aa <= p.max() + 1e-9))[0]; j = np.nonzero((va >= q.min() - 1e-9) & (va <= q.max() + 1e-9))[0]
            if not len(i) or not len(j): continue
            d = (p[1] - p[0]) * (q[2] - q[0]) - (p[2] - p[0]) * (q[1] - q[0])
            if abs(d) < 1e-14: continue
            ga, gv = aa[i][:, None] - p[0], va[j][None] - q[0]; w1 = (ga * (q[2] - q[0]) - (p[2] - p[0]) * gv) / d; w2 = ((p[1] - p[0]) * gv - ga * (q[1] - q[0])) / d; ok = (w1 > -1e-6) & (w2 > -1e-6) & (w1 + w2 < 1 + 1e-6); ii, jj = np.nonzero(ok); I[i[ii], j[jj]] = k; BW[i[ii], j[jj]] = np.stack([1 - w1 - w2, w1, w2], -1)[ii, jj]
    falta = I < 0; pega = lambda V: np.einsum('ijk,ijkl->ijl', BW, V[t[I]]); P_, n_, w_ = pega(Y_), pega(N_), pega(W_)
    for j in range(NV):                                                               # algum ponto que caiu fora do pano: entre os vizinhos da mesma linha
        if falta[:, j].any(): k = np.nonzero(~falta[:, j])[0]; assert len(k) > NA * .8, (j, len(k)); [M.__setitem__((slice(None), j, c_), np.interp(np.arange(NA), np.r_[k - NA, k, k + NA], np.tile(M[k, j, c_], 3))) for M in (P_, n_, w_) for c_ in range(M.shape[2])]
    for _ in range(calma): P_ = .5 * P_ + .25 * (np.roll(P_, 1, 0) + np.roll(P_, -1, 0)); n_ = .5 * n_ + .25 * (np.roll(n_, 1, 0) + np.roll(n_, -1, 0))
    n_ = unit(n_); P_ = P_ + n_ * (np.where(np.abs(vs * 2 - 1) > .99, -.0006, alto * (1 - np.abs(vs * 2 - 1) ** 8 * .5)))[None, :, None]; me_ = P_[:, NV // 2]; L_ = np.r_[0, np.cumsum(np.linalg.norm(np.roll(me_, -1, 0) - me_, axis=1))]; rep = round(L_[-1] / passo); u = L_ / L_[-1] * rep / 4
    ix = np.arange(NA * NV).reshape(NA, NV); T2, U2 = [], []
    for i in range(NA):
        for j in range(NV - 1): q = [(ix[i, j], u[i], vs[j]), (ix[(i + 1) % NA, j], u[i + 1], vs[j]), (ix[(i + 1) % NA, j + 1], u[i + 1], vs[j + 1]), (ix[i, j + 1], u[i], vs[j + 1])]; [(T2.append([q[m][0] for m in tr]), U2.append([(q[m][1], (linha + .02 + .96 * q[m][2]) / 2) for m in tr])) for tr in ((0, 1, 2), (0, 2, 3))]
    T2, U2, P_, n_, w_ = np.array(T2), np.array(U2), P_.reshape(-1, 3), n_.reshape(-1, 3), w_.reshape(NA * NV, -1)
    if (normais(P_, T2) * n_).sum() < 0: T2, U2 = T2[:, ::-1], U2[:, ::-1]
    print('[lz50] fita: %d repetições de %.1f mm, %d pontos fora do pano' % (rep, 1000 * L_[-1] / rep, falta.sum())); return P_, T2, U2, quatro(w_), unit(unit(normais(P_, T2)) + n_)
def costura(nome, fs):
    k = np.cumsum([0] + [len(f[0]) for f in fs]); peca(nome, 'fitas', np.vstack([f[0] for f in fs]), np.vstack([f[1] + a for f, a in zip(fs, k)]), np.vstack([f[2] for f in fs]), np.vstack([f[3] for f in fs]), np.vstack([f[4] for f in fs]))
# ------------------------------------------------------------------------------------------------ blusa: decote redondo e aberto, manga curta fofa presa num punho bordado, barra por dentro da calça
S_, C_ = {}, {}
for l, s in (('Left', 1), ('Right', -1)): S_[l], C_[l] = J[l + 'Arm'], J[l + 'ForeArm']
sg = np.sign(S_['Left'][0]); lado = np.where(X[:, 0] * sg > 0, 0, 1); om = np.array([S_['Left'], S_['Right']])[lado]; co = np.array([C_['Left'], C_['Right']])[lado]; ea = unit(co - om); La = np.linalg.norm(co - om, axis=1); sa = ((X - om) * ea).sum(1)
MANGA = .56; f_manga = np.where(braco > .30, La * MANGA - sa, .30); rz = np.where(y < -.01, .088, .050); rz = .069 - .019 * np.tanh((y + .01) / .03); f_gola = (np.hypot(ax / .100, (z - 1.452) / rz) - 1) * .080; f_gola = np.where(z > 1.452, np.where(ax < .100, (ax / .100 - 1) * .08, f_gola), f_gola)
fb = mn(mn(f_gola, f_manga), z - .950); fb = np.where((braco > .30) & (sa > La * MANGA + .02), -1, fb)
Xb, Nb, Wb, f, Tb, Qb, usb = recorta(fb); B = beira(Tb); E = arestas(Tb); Ns = unit(alisa(Nb, E, .5, 30)); brb = np.asarray(sum(Wb[:, j] for j, k in enumerate(g) if any(q in k for q in ('Arm', 'Elbow')) and not k.startswith('Spine')))
fol = .0042 + .0015 * ss(1.02, .97, Xb[:, 2]) * 0; Y, E, B = estica(Xb, Ns, Tb, np.full(len(Xb), .0042), 170)
lb = np.where(Xb[:, 0] * sg > 0, 0, 1); om_, co_ = np.array([S_['Left'], S_['Right']])[lb], np.array([C_['Left'], C_['Right']])[lb]; ea_ = unit(co_ - om_); L_ = np.linalg.norm(co_ - om_, axis=1); s_ = ((Xb - om_) * ea_).sum(1) / (L_ * MANGA); no_b = unit(Xb - om_ - ea_ * ((Xb - om_) * ea_).sum(1)[:, None])
cima = np.array([0, 0, 1.]); lat = np.stack([np.sign(Xb[:, 0]), 0 * s_, 0 * s_], 1); livre = .30 + .70 * ss(-.35, .55, (no_b * unit(lat * .8 + cima * .6)).sum(1)); e1 = unit(np.cross(ea_, np.array([0, 1., 0]))); e2 = np.cross(ea_, e1); th = np.arctan2((no_b * e2).sum(1), (no_b * e1).sum(1))
punho = ss(.80, .88, s_); fofo = np.sin(np.pi * np.clip((s_ + .12) / 1.00, 0, 1)) ** 1.2 * ss(.35, .75, brb + .35 * ss(-.05, .3, s_)) * (s_ > -.12); preg = np.cos(th * 11 + 1.3 * np.sin(2 * th)) * (.0030 * ss(.25, .80, s_) + .0014 * ss(.35, .0, s_)) * (1 - punho)
Y = Y + no_b * ((.0195 * fofo * livre + preg * fofo ** .5) * (1 - punho) + .0030 * punho * (brb > .3))[:, None]
# o corpo: solta no meio, cai reto do peito e forma um bolso de pano acima do cós
phi = np.arctan2(Xb[:, 0], -(Xb[:, 1] - .01)); ho = unit(np.stack([Xb[:, 0], (Xb[:, 1] - .01) * 1.25, 0 * phi], 1)); tr = 1 - ss(.25, .6, brb); zb = Xb[:, 2]; bolso = np.exp(-((zb - 1.030) / .034) ** 2); solto = ss(1.235, 1.13, zb) * ss(.990, 1.012, zb)
Y = Y + ho * (tr * (.0125 * solto + .0065 * bolso + (np.cos(phi * 13 + 1.2 * np.sin(3 * phi)) * .0024 + np.cos(phi * 6 + .7) * .0018) * ss(1.17, 1.03, zb) * ss(.985, 1.005, zb)))[:, None]; Y[:, 2] -= tr * .006 * bolso
franz = np.cos(phi * 24 + 2 * np.sin(phi * 3)) * .0011 * ss(.055, .012, f) * ss(.002, .010, f) * (zb > 1.30) * tr; Y = Y + Ns * franz[:, None]
Y = Y + (.5 * ss(.004, .015, f))[:, None] * (media(E, Y, len(Y)) - Y); Wb = quatro(alisa(Wb, E, .5, 14)); np_ = unit(normais(Y, Tb))
Yb, Tb2, Qb2, Wb2, Nb2, fb2 = forro(Y, Tb, Qb, Wb, f, .055); peca('Blusa', 'blusa', Yb, Tb2, Qb2, Wb2, Nb2, fb, .020)
at = lambda **k: k; TINTA['blusa'] = dict(uv=Qb, T=Tb, X=Y, f=f, gola=(lambda q: q)(np.interp(0, [0, 1], [0, 1]) + (np.hypot(np.abs(Xb[:, 0]) / .100, (Xb[:, 2] - 1.452) / (.069 - .019 * np.tanh((Xb[:, 1] + .01) / .03))) - 1) * .080), manga=np.where(brb > .3, (1 - s_) * L_ * MANGA, .3), th=th, phi=phi, br=brb)
tb = TINTA['blusa']; Nf = unit(normais(Y, Tb)); costura('Bordado', [fita(Y, Tb, Nf, Wb, phi, tb['gola'], (brb < .35) & (zb > 1.29) & (tb['gola'] < .05), .0012, .0186, .0125, 0)] + [fita(Y, Tb, Nf, Wb, th, tb['manga'], (brb > .3) & (lb == q) & (tb['manga'] < .05), .0012, .0186, .0125, 0) for q in (0, 1)])
# ------------------------------------------------------------------------------------------------ pantalona: cós alto, justa no quadril, abre até o meio da canela
BAR = .315; fc = mn(.986 - z + .012 * ss(.02, .10, y) * 0, z - BAR); fc = np.where((braco > .3) | (z > 1.0), -1, fc); Xc, Nc, Wc, f2, Tc, Qc, usc = recorta(fc); B2 = beira(Tc); E2 = arestas(Tc); Ns = unit(alisa(Nc, E2, .5, 30)); zc = Xc[:, 2]
Y2, E2, B2 = estica(Xc, Ns, Tc, .0062 + .0030 * ss(.955, .975, zc), 170)
lq = np.where(Xc[:, 0] * np.sign(J['LeftUpLeg'][0]) > 0, 0, 1); P3 = np.array([[J[l + k] for k in ('UpLeg', 'Leg', 'Foot')] for l in ('Left', 'Right')]); eixo = np.stack([np.interp(-zc, -P3[0, :, 2], P3[0, :, a]) for a in range(3)], 1); eixo[:, 0] = np.where(lq == 0, 1, -1) * np.interp(-zc, -P3[0, :, 2], P3[0, :, 0]); de = Xc - eixo; de[:, 2] = 0; ra = unit(de); t2 = np.arctan2(ra[:, 0] * np.sign(eixo[:, 0]), -ra[:, 1])
dentro = ss(.15, -.65, ra[:, 0] * np.sign(eixo[:, 0])); alto = ss(.80, .58, zc); sai = .004 * ss(.93, .84, zc) + .017 * ss(.86, .60, zc) + .030 * ss(.66, .315, zc); sai *= 1 - dentro * (1 - .62 * ss(.74, .45, zc)); onda = (np.cos(t2 * 6 + .9 * np.sin(t2 * 2)) * .0075 + np.cos(t2 * 10 + 2) * .0025) * ss(.80, .33, zc) * (1 - .55 * dentro)
quad = unit(np.stack([Xc[:, 0], Xc[:, 1] * 1.2, 0 * zc], 1)); perna_ = ss(.84, .76, zc)[:, None]; Y2 = Y2 + unit(ra * perna_ + quad * (1 - perna_)) * (sai + onda)[:, None]
fx = .0035 + .010 * ss(.78, .40, zc); s0 = np.where(lq == 0, 1, -1) * np.sign(J['LeftUpLeg'][0]); cl = zc < .775; q = Y2[:, 0] * s0; Y2[:, 0] = np.where(cl, s0 * np.maximum(q, fx + .25 * np.minimum(q - fx, 0) * 0), Y2[:, 0])     # uma perna não entra na outra
for _ in range(6): Y2 = Y2 + (.5 * ss(.004, .02, f2) * ss(.955, .94, zc))[:, None] * (media(E2, Y2, len(Y2)) - Y2)
Wc = quatro(alisa(Wc, E2, .5, 24)); Yc, Tc2, Qc2, Wc2, Nc2, fc2 = forro(Y2, Tc, Qc, Wc, f2, .11); peca('Calca', 'calca', Yc, Tc2, Qc2, Wc2, Nc2, fc, .075)
TINTA['calca'] = dict(uv=Qc, T=Tc, X=Y2, f=f2, th=t2, dentro=dentro, phi=np.arctan2(Xc[:, 0], -Xc[:, 1]))
Nf = unit(normais(Y2, Tc)); costura('Barras', [fita(Y2, Tc, Nf, Wc, t2, f2, (lq == q) & (zc < .45), .0050, .0415, .0250, 1, alto=.0013, calma=4) for q in (0, 1)])
np.savez(LZ + '/roupas.npz', **{'%s_%s' % (a, b): v for a, d in TINTA.items() for b, v in d.items()})
# ------------------------------------------------------------------------------------------------ adornos: contas, canos e corpos de revolução; a cor é uma faixa da paleta (u) com luz de cima para baixo (v)
CORES = ['madeira', 'olho_de_cabra', 'preto', 'palha', 'couro', 'cabaca', 'verde', 'barro']; u_de = lambda k: (CORES.index(k) + .5) / len(CORES)
class Junta:
    def __init__(s): s.X, s.T, s.UV, s.W, s.N, s.M, s.n = [], [], [], [], [], [], 0
    def poe(s, X_, T_, cor, W_, v=None, mexe=0.):
        s.M.append(np.stack([np.broadcast_to(mexe, len(X_)), np.zeros(len(X_))], 1).astype(float))
        T_ = np.asarray(T_); n_ = unit(normais(X_, T_)); v = np.full(len(X_), .5) if v is None else v; s.X.append(X_); s.T.append(T_ + s.n); s.N.append(n_); s.W.append(W_); s.UV.append(np.stack([np.full(T_.size, u_de(cor)), v[T_.ravel()]], 1)); s.n += len(X_)
    def fecha(s, nome, mat='adornos', mexe=False): peca(nome, mat, np.vstack(s.X), np.vstack(s.T), np.vstack(s.UV), np.vstack(s.W), np.vstack(s.N), mexe=np.vstack(s.M) if mexe else None)
def osso(k, n): w = np.zeros((n, len(g))); w[:, g.index(k)] = 1; return w
def gira(perfil, eixo_, base, L_=14, onda=0., k=5):
    """perfil: (raio, altura) de cima para baixo ao longo de eixo_"""
    a = unit(np.cross(eixo_, [0, 1., .01])); b = np.cross(eixo_, a); fi = np.arange(L_) / L_ * 2 * np.pi; V, T = [], []
    for r, h, *o in perfil: q = r * (1 + (o[0] if o else 0) * np.cos(fi * k)); V.append(base + eixo_ * h + a * (q * np.cos(fi))[:, None] + b * (q * np.sin(fi))[:, None])
    m = len(perfil); V = np.vstack(V); i = np.arange(m * L_).reshape(m, L_)
    for r in range(m - 1):
        for j in range(L_): x0, x1, x2, x3 = i[r, j], i[r, (j + 1) % L_], i[r + 1, (j + 1) % L_], i[r + 1, j]; T += [(x0, x1, x2), (x0, x2, x3)]
    T = np.array(T); vol = np.einsum('ij,ij->i', V[T[:, 0]] - base, np.cross(V[T[:, 1]] - base, V[T[:, 2]] - base)).sum(); T = T if vol > 0 else T[:, ::-1]; return V, T, np.repeat(np.linspace(1, 0, m), L_)
def conta(p, r, ach=1., eixo_=np.array([0, 0, 1.]), L_=16, m=11): f_ = np.linspace(.02, np.pi - .02, m); return gira([(r * np.sin(q), r * ach * np.cos(q)) for q in f_], eixo_, p, L_)
def cano(cam, r, L_=6, fechado=False):
    cam = np.asarray(cam, float); m = len(cam); tg = unit(np.roll(cam, -1, 0) - np.roll(cam, 1, 0)) if fechado else unit(np.gradient(cam, axis=0)); ref = np.array([.13, .2, 1.]); a = unit(np.cross(tg, ref)); b = np.cross(tg, a); fi = np.arange(L_) / L_ * 2 * np.pi; r = np.broadcast_to(r, m); V = (cam[:, None] + a[:, None] * np.cos(fi)[None, :, None] * r[:, None, None] + b[:, None] * np.sin(fi)[None, :, None] * r[:, None, None]).reshape(-1, 3); i = np.arange(m * L_).reshape(m, L_); T = []
    for q in range(m if fechado else m - 1):
        for j in range(L_): x0, x1, x2, x3 = i[q, j], i[q, (j + 1) % L_], i[(q + 1) % m, (j + 1) % L_], i[(q + 1) % m, j]; T += [(x0, x1, x2), (x0, x2, x3)]
    T = np.array(T); n_ = normais(V, T); 
    if (n_ * (V - np.repeat(cam, L_, 0))).sum() < 0: T = T[:, ::-1]
    return V, T, np.tile(.5 + .45 * np.cos(fi + .6), m)
def perto(pts, Xr, Wr): kd = KDTree(len(Xr)); [kd.insert(p, i) for i, p in enumerate(Xr.tolist())]; kd.balance(); return np.array([Wr[[q[1] for q in kd.find_n(p, 8)]].mean(0) for p in pts.tolist()])
ro = O['Luzia_Rosto']; nR = len(np.load(LZ + '/a30.npz')['X']); XR = U.co(ro).astype(float)[:nR]; FR = U.tris(ro)[0]; FR = FR[(FR < nR).all(1)]; w_, gr = U.matriz_pesos(ro); WR = np.zeros((nR, len(g))); w_ = w_[:nR]           # o pescoço é da peça do rosto
for j, k in enumerate(gr):
    while k and (k not in g or k in mus): k = PAI.get(k)
    if k: WR[:, g.index(k)] += w_[:, j]
veste = [(Y, Tb, Wb), (Y2, Tc, Wc), (X, F, W), (XR, FR, WR)]; Xv, Wv = np.vstack([v[0] for v in veste]), np.vstack([v[2] for v in veste]); ini = np.cumsum([0] + [len(v[0]) for v in veste]); Tv = np.vstack([v[1] + a for v, a in zip(veste, ini)]); bv = BVHTree.FromPolygons(Xv.tolist(), Tv.tolist())
bvR = BVHTree.FromPolygons(Xv.tolist(), Tv[:len(Tb) + len(Tc)].tolist())                          # só a roupa: o cinto não pode medir as mãos
def fora(o, d, longe=.4, bv=bv):
    """o ponto mais de fora de pele e roupa na direção d a partir do eixo o"""
    p = o + d * longe; h = bv.ray_cast(Vector(p.tolist()), Vector((-d).tolist()), longe); assert h[0] is not None, (o, d); return np.array(h[0])
# colar: um fio de contas rente ao decote, com três sementes maiores na frente
A = Junta(); n = 132; fi = np.arange(n) / n * 2 * np.pi; cam = []
for q in fi: d = np.array([np.sin(q), -np.cos(q), 0]); fr = .5 + .5 * np.cos(q); zq = 1.402 - .030 * fr ** 2; dd = unit(d + np.array([0, 0, .62 - .47 * fr ** 1.5])); p = fora(np.array([0, .004, zq]), dd, .26); cam.append(p + dd * .0040)
cam = np.array(cam)
for _ in range(14): cam = .5 * cam + .25 * (np.roll(cam, 1, 0) + np.roll(cam, -1, 0))
s = np.r_[0, np.cumsum(np.linalg.norm(np.roll(cam, -1, 0) - cam, axis=1))]; tot = s[-1]; em = lambda d: np.array([np.interp(d % tot, s, np.r_[cam[:, a], cam[0, a]]) for a in range(3)]); V, T, v = cano(cam, .0012, 6, True); A.poe(V, T, 'couro', perto(V, Xv, Wv), v, np.repeat(s[:-1] / tot, 6)); m = int(tot / .0088)       # mexe: em que ponto da volta está (0 a 1); os três pingentes levam mais 2
for i in range(m):
    d = i / m * tot; p = em(d); eixo_ = unit(em(d + .002) - em(d - .002)); meio_ = min(d, tot - d); r = .0050 if meio_ < .030 else .0036; co_r = ('olho_de_cabra' if i % 2 == 0 else 'preto') if meio_ < .030 else ('palha', 'madeira', 'palha', 'olho_de_cabra')[i % 4]; V, T, v = conta(p, r, .82, eixo_); A.poe(V, T, co_r, np.repeat(perto(p[None], Xv, Wv), len(V), 0), v, d / tot)
p = em(0) + np.array([0, -.003, -.009])
for dx, k, r in ((0, 'olho_de_cabra', .0088), (-.0145, 'madeira', .0064), (.0145, 'madeira', .0064)): q = p + np.array([dx, .0008 * (dx != 0), .003 * (dx != 0)]); V, T, v = conta(q, r, 1.12, L_=24, m=17); V[:, 1] = q[1] + (V[:, 1] - q[1]) * .62; A.poe(V, T, k, np.repeat(perto(q[None], Xv, Wv), len(V), 0), v, 2 + (dx / tot) % 1)
A.fecha('Colar', mexe=True)
# o colar é solto: 32 nós à volta do fio, cada um com o lugar de repouso e o lado de fora do corpo ali
nos = np.array([em(k / 32 * tot) for k in range(32)]); nor = np.array([np.array(bv.find_nearest(Vector(p.tolist()))[1]) for p in nos]); nor *= np.sign((nor * (nos - [0, .004, 1.40])).sum(1))[:, None]
for _ in range(3): nor = unit(.5 * nor + .25 * (np.roll(nor, 1, 0) + np.roll(nor, -1, 0)))
json.dump(dict(volta=float(tot), nos=nos.round(5).tolist(), fora=nor.round(4).tolist()), open(LZ + '/colar.json', 'w'))
# brincos: uma argola, uma conta e uma semente polida, redonda e cheia, na ponta do lóbulo
A = Junta()
for l in (1, -1):
    k = (XR[:, 0] * l > .078) & (XR[:, 2] > 1.525) & (XR[:, 2] < 1.60) & (XR[:, 1] > -.045) & (XR[:, 1] < .05); q = XR[k]; lob = q[q[:, 2] < q[:, 2].min() + .006].mean(0); base = lob + np.array([.0015 * l, -.001, .0010]); V, T, v = cano([base + np.array([0, .0045 * np.cos(a), -.004 + .0055 * np.sin(a)]) for a in np.arange(30) / 30 * 2 * np.pi], .0009, 12, True); A.poe(V, T, 'palha', osso('Head', len(V)), v)
    V, T, v = conta(base + [0, 0, -.0127], .0038, L_=28, m=19); A.poe(V, T, 'olho_de_cabra', osso('Head', len(V)), v); c0 = base + np.array([.0008 * l, 0, -.0268]); V, T, v = conta(c0, .0106, .40, np.array([l * 1., 0, 0]), 48, 25); A.poe(V, T, 'madeira', osso('Head', len(V)), .25 + .6 * ss(-.012, .012, V[:, 2] - c0[2])); V, T, v = conta(c0 + [l * .0036, 0, 0], .0034, .5, np.array([l * 1., 0, 0]), 28, 15); A.poe(V, T, 'palha', osso('Head', len(V)), v)
A.fecha('Brincos')
# cinto: tira de couro sobre o cós, argola de madeira na frente, três saquinhos de um lado e uma cabaça do outro; pendurados no quadril, ao lado do corpo, para não cruzar a coxa
A = Junta(); n = 96; m = 5; ZC = .958; anel = []
for i in range(n):
    a = i / n * 2 * np.pi; d = np.array([np.sin(a), -np.cos(a), 0]); r = [np.dot(fora(np.array([0, 0, ZC + h]), d, bv=bvR) - [0, 0, ZC + h], d) for h in (-.013, 0, .013)]; anel.append((a, max(r)))
rr = np.array([q[1] for q in anel]); 
for _ in range(8): rr = np.maximum(rr, .5 * rr + .25 * (np.roll(rr, 1) + np.roll(rr, -1)))
hh = np.array([-.0140, -.0132, 0, .0132, .0140]); ex = np.array([.0004, .0036, .0044, .0036, .0004]); V = np.array([[np.sin(a) * (r + e), -np.cos(a) * (r + e), ZC + h] for (a, _), r in zip(anel, rr) for h, e in zip(hh, ex)]); i_ = np.arange(n * m).reshape(n, m); T = []
for i in range(n):
    for j in range(m - 1): x0, x1, x2, x3 = i_[i, j], i_[(i + 1) % n, j], i_[(i + 1) % n, j + 1], i_[i, j + 1]; T += [(x0, x1, x2), (x0, x2, x3)]
T = np.array(T); nn = normais(V, T); T = T if (nn * (V * [1, 1, 0])).sum() > 0 else T[:, ::-1]; Wcin = quatro(perto(V, Xv, Wv)); A.poe(V, T, 'couro', Wcin, np.tile([.1, .35, .62, .8, .95], n))
raio = lambda a: np.interp(a % (2 * np.pi), np.r_[[q[0] for q in anel], 2 * np.pi], np.r_[rr, rr[0]]); onde = lambda a, h, e: np.array([np.sin(a) * (raio(a) + e), -np.cos(a) * (raio(a) + e), h])
p = onde(0, ZC, .0060); V, T, v = cano([p + np.array([.0165 * np.cos(q), 0, .0190 * np.sin(q)]) for q in np.arange(22) / 22 * 2 * np.pi], .0036, 8, True); A.poe(V, T, 'madeira', np.repeat(perto(p[None], Xv, Wv), len(V), 0), v)
def saco(a, r, k, comp=.020):
    d = np.array([np.sin(a), -np.cos(a), 0]); topo = onde(a, ZC - .012, .0045); W1 = osso('Hips', 1); c_ = topo + np.array([0, 0, -comp]) + d * r * .72
    h = fora(np.array([0, 0, c_[2] - r]), d, bv=bvR); falta = np.dot(h, d) + r * .93 - np.dot(c_, d); c_ = c_ + d * max(falta, 0)
    for s_ in (-1, 1): V, T, v = cano([topo + np.array([np.cos(a), np.sin(a), 0]) * s_ * .006 + d * .001, (topo + c_) / 2 + np.array([np.cos(a), np.sin(a), 0]) * s_ * .003 + d * .002, c_], .0011, 5); A.poe(V, T, 'palha', np.repeat(W1, len(V), 0), v)
    pr = [(.0004, .012, 0), (.55 * r, .013, .10), (.40 * r, .007, .16), (.24 * r, .001, .10), (.27 * r, -.002, .06), (.62 * r, -.010, .06), (.92 * r, -.45 * r - .008, .035), (1.0 * r, -.95 * r - .006, .015), (.90 * r, -1.45 * r - .004, 0), (.55 * r, -1.78 * r - .003, 0), (.0004, -1.88 * r - .003, 0)]; V, T, v = gira(pr, np.array([0, 0, 1.]), c_, 20, k=7); A.poe(V, T, k, np.repeat(W1, len(V), 0), v); V, T, v = cano([c_ + np.array([.27 * r * np.cos(q), .27 * r * np.sin(q), -.0005]) for q in np.arange(14) / 14 * 2 * np.pi], .0014, 5, True); A.poe(V, T, 'palha' if k != 'palha' else 'olho_de_cabra', np.repeat(W1, len(V), 0), v)
saco(np.radians(112), .0205, 'barro'); saco(np.radians(132), .0235, 'palha', .026); saco(np.radians(151), .0195, 'verde')        # atrás do quadril: a mão solta e a coxa de quem senta não passam por ali
a = np.radians(-132); d = np.array([np.sin(a), -np.cos(a), 0]); topo = onde(a, ZC - .012, .0045); c_ = topo + np.array([0, 0, -.022]) + d * .020; h = fora(np.array([0, 0, c_[2] - .075]), d, bv=bvR); c_ = c_ + d * max(np.dot(h, d) + .034 - np.dot(c_, d), 0); W1 = osso('Hips', 1)
pr = [(.0004, .017), (.0050, .017), (.0058, .012), (.0050, .006), (.0082, .003), (.0165, -.009), (.0205, -.021), (.0175, -.033), (.0135, -.042), (.0190, -.052), (.0290, -.068), (.0325, -.084), (.0290, -.100), (.0170, -.112), (.0004, -.116)]; V, T, v = gira(pr[4:], np.array([0, 0, 1.]), c_, 20); A.poe(V, T, 'cabaca', np.repeat(W1, len(V), 0), v); V, T, v = gira(pr[:5], np.array([0, 0, 1.]), c_, 12); A.poe(V, T, 'madeira', np.repeat(W1, len(V), 0), v); V, T, v = cano([c_ + np.array([.0142 * np.cos(q), .0142 * np.sin(q), -.0425]) for q in np.arange(18) / 18 * 2 * np.pi], .0016, 5, True); A.poe(V, T, 'olho_de_cabra', np.repeat(W1, len(V), 0), v)
V, T, v = cano([topo, topo + d * .010 + [0, 0, -.012], c_ + [0, 0, -.005] + d * .009, c_ + d * .0142 + [0, 0, -.0425]], .0013, 5); A.poe(V, T, 'palha', np.repeat(W1, len(V), 0), v); A.fecha('Cinto')
json.dump(FICHA, open(LZ + '/roupas.json', 'w')); bpy.ops.wm.save_as_mainfile(filepath=LZ + '/luzia_pronta.blend', compress=True)
