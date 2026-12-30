"""a31: as formas do rosto (nomes da ARKit), os cílios, o traço da pálpebra e as sobrancelhas. Lê a30.npz e grava a31.npz (tudo em metros, espaço dela).
Cada forma dá o deslocamento dos pontos que os músculos levam (borda da pálpebra, lábios, queixo, sobrancelha, bochecha); a pele entre eles
sai de uma solução biarmônica, como uma folha de borracha presa nas bordas."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, math, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
t0 = time.time()
def diz(*a): print('[a31]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
z = np.load(A.OUT + '/a30.npz'); S, T = float(z['S']), z['T']; un = lambda P: (P - T) / S
X, F, rot, um, lado, par = un(z['X']), z['F'], z['rot'], z['um'].astype(int), z['lado'], z['par']; n = len(X); CG = un(z['CG']); R = float(z['R']) / S; mm = .001 / S
M, MS, MI, NM, NB = [int(z[k]) for k in ('M', 'MS', 'MI', 'NM', 'NB')]; lz, yl = float(z['lz']), float(z['yl'])
gola = (X[:, 2] * S + T[2]) - (1.357 + (X[:, 1] * S + T[1] + .045) * .29)
NO, NBo = 11, 12                                               # anéis do olho (rot 1..11) e da boca (rot 20..31)
# índice [anel, ponto] do olho esquerdo dela e da boca (lado x >= 0 e o espelho)
def tabela(base, linhas, col, l):
    t = -np.ones((linhas, col), int)
    for i in range(linhas):
        k = np.nonzero((rot == base + i) & ((lado == l) | (lado == 0)))[0]; t[i, um[k]] = k
    return t
OE, OD = tabela(1, NO, M, 1), tabela(1, NO, M, -1); BE, BD = tabela(20, NBo, NM, 1), tabela(20, NBo, NM, -1); assert min(t.min() for t in (OE, OD, BE, BD)) >= 0
# ---- laplaciano com cotangentes
def lap():
    i, j, k = F.T; W = {}
    def cot(a, b, c): u, v = X[a] - X[c], X[b] - X[c]; return np.clip((u * v).sum(1) / np.maximum(np.linalg.norm(np.cross(u, v), axis=1), 1e-9), .02, 6)
    I = np.r_[i, j, k, j, k, i]; J = np.r_[j, k, i, i, j, k]; w = np.r_[cot(i, j, k), cot(j, k, i), cot(k, i, j)]; return I, J, np.r_[w, w] * .5
I, J, Wc = lap(); ar = np.zeros(n); a_ = np.linalg.norm(np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]), axis=1) / 6
for c in range(3): np.add.at(ar, F[:, c], a_)
ar = np.maximum(ar, np.median(ar) * .15)
fator = {}
def solta(nome, livre, D):
    """preenche D nos vértices livres (os outros valem como estão)"""
    if nome not in fator:
        li = np.nonzero(livre)[0]; viz = np.zeros(n, bool); viz[li] = True; k = viz[I] | viz[J]; toca = np.unique(np.r_[I[k], J[k]]); pos = -np.ones(n, int); pos[toca] = np.arange(len(toca))
        k = (pos[I] >= 0) & (pos[J] >= 0); L = np.zeros((len(toca), len(toca))); np.add.at(L, (pos[I[k]], pos[J[k]]), -Wc[k]); L[np.arange(len(toca)), np.arange(len(toca))] = -L.sum(1)
        # só as linhas dos vértices que têm toda a volta dentro contam
        Q = L / np.sqrt(ar[toca])[:, None]; K = Q.T @ Q + 1e-3 * np.abs(np.diag(Q.T @ Q)).mean() * 0; f = pos[li]; o = np.setdiff1d(np.arange(len(toca)), f)
        C = np.linalg.cholesky(K[np.ix_(f, f)] + np.eye(len(f)) * 1e-9 * np.trace(K) / len(K)); fator[nome] = (li, toca[o], C, K[np.ix_(f, o)]); diz('%s: %d livres' % (nome, len(li)))
    li, o, C, Kfo = fator[nome]; b = -Kfo @ D[o]; y = np.linalg.solve(C, b); D[li] = np.linalg.solve(C.T, y); return D
suave = lambda x: np.clip(x, 0, 1) ** 2 * (3 - 2 * np.clip(x, 0, 1))
formas = {}; ESP = np.ones(n)
def espelha(D): return D[par] * [-1, 1, 1]
par = np.where(par < 0, np.arange(n), par)
# a sobrancelha: fina, em arco suave, mais alta que a do busto (o olho cresceu para cima)
BX = np.array([.090, .122, .158, .198, .240, .282, .318]); BZ = np.array([.3925, .3985, .4040, .4085, .4100, .4060, .3960]); BH = np.array([.0062, .0082, .0084, .0076, .0062, .0042, .0006])
# ---------------------------------------------------------------- olhos
ob = X[OE]; aber = X[OE[1]][:, [0, 2]]; C0 = X[OE[3]]; esp = np.linalg.norm(C0 - CG, axis=1) - R
def noglobo(xz, folga):
    d = xz - CG[[0, 2]]; r2 = (d ** 2).sum(1); return np.stack([xz[:, 0], CG[1] - np.sqrt(np.maximum((R + folga) ** 2 - r2, 1e-6)), xz[:, 1]], 1)
xz0 = C0[:, [0, 2]]; c0 = noglobo(xz0, 0); offC = C0 - c0       # a espessura da borda em cada ponto
sup, inf = np.arange(MS + 1), np.r_[np.arange(MS, M), 0]; kx = xz0[:, 0]
o_s, o_i = np.argsort(kx[sup]), np.argsort(kx[inf]); zsup = lambda x: np.interp(x, kx[sup][o_s], xz0[sup, 1][o_s]); zinf = lambda x: np.interp(x, kx[inf][o_i], xz0[inf, 1][o_i])
meio = np.sin(np.pi * np.clip((kx - kx.min()) / np.ptp(kx), 0, 1)) ** .7; ecima = np.zeros(M, bool); ecima[1:MS] = True; ebaixo = np.zeros(M, bool); ebaixo[MS + 1:] = True
distE = np.linalg.norm((X - np.array([CG[0] + .006, CG[1] - R - .002, CG[2] - .002])) / [1., 1., .92], axis=1)
patch = np.zeros(n, bool); patch[OE[4:].ravel()] = True; livreE = (patch | ((rot == 0) & (distE < .235) & (X[:, 0] > .035) & (X[:, 1] < -.05))) & ~((X[:, 2] > np.interp(X[:, 0], BX, BZ) - .020) & (X[:, 0] > .02)); fixoE = OE[:4].ravel()
def palpebra(xz):
    """desloca a borda para xz (visto de frente) e leva junto a quina, o encosto e a aba, sempre sobre o globo"""
    D = np.zeros((n, 3)); novo = noglobo(xz, 0) ; d3 = novo + offC - C0; D[OE[3]] = d3; D[OE[2]] = d3
    for i in (0, 1):
        q = X[OE[i]]; r = np.linalg.norm(q - CG, axis=1) - R; D[OE[i]] = noglobo(q[:, [0, 2]] + xz - xz0, 0) + (q - noglobo(q[:, [0, 2]], 0)) - q
    D = solta('olho', livreE, D); 
    P = X + D; k = np.nonzero(livreE & patch)[0]; v = P[k] - CG; l = np.linalg.norm(v, axis=1); falta = np.clip(R + 1.25 * mm - l, 0, None); D[k] += v / l[:, None] * falta[:, None]; return D
def move_z(cs, ci, dx=0.):
    xz = xz0.copy(); xz[:, 1] += np.where(ecima, cs, 0) * meio + np.where(ebaixo, ci, 0) * meio; xz[:, 0] += dx * meio; return xz
alt_ = np.where(np.abs(kx - kx.min()) < 1e-9, 0, zsup(kx) - zinf(kx)); fecha = zinf(kx) + .13 * alt_
xzb = xz0.copy(); xzb[ecima | ebaixo, 1] = fecha[ecima | ebaixo]; xzb[ecima, 1] += .0008
olho = dict(eyeBlink=palpebra(xzb), eyeWide=palpebra(move_z(.0190, -.0070)), eyeSquint=palpebra(move_z(-.0100, .0300)), eyeLookUp=palpebra(move_z(.0160, .0090)), eyeLookDown=palpebra(move_z(-.0480, -.0130)), eyeLookIn=palpebra(move_z(.000, .000, -.0050)), eyeLookOut=palpebra(move_z(.000, .000, .0050)))
# bochecha sobe com o aperto do olho
cheek = lambda p, r: np.exp(-(np.linalg.norm((X - np.array(p)) / np.array(r), axis=1)) ** 2) * (rot != 1)
Db = np.zeros((n, 3)); w = cheek([.235, -.36, .12], [.11, .16, .075]) * ((rot == 0) | (rot >= 9) & (rot < 12)); 
def meia(D):
    """o que falta a meio caminho para a pálpebra andar em arco sobre o globo, e não em corda por dentro dele"""
    k = np.nonzero(np.linalg.norm(D, axis=1) > 1e-5)[0]; k = k[(rot[k] >= 1) & (rot[k] <= NO)]; C = np.zeros((n, 3)); a, b = np.linalg.norm(X[k] - CG, axis=1), np.linalg.norm(X[k] + D[k] - CG, axis=1); v = X[k] + .5 * D[k] - CG; l = np.linalg.norm(v, axis=1); C[k] = v / l[:, None] * np.clip(.5 * (a + b) - l, 0, None)[:, None]; return C
olho['eyeBlinkHalf'] = meia(olho['eyeBlink'])
for k_, D in olho.items(): formas[k_ + 'Left'] = D; formas[k_ + 'Right'] = espelha(D)
diz('olhos prontos; corda do piscar: %.2f mm' % (np.linalg.norm(olho['eyeBlinkHalf'], axis=1).max() / mm))
# ---------------------------------------------------------------- sobrancelha
from mathutils.geometry import interpolate_bezier
brow_t = lambda x: np.interp(x, BX, BZ)
arco = (rot == 0) & (np.abs(X[:, 2] - brow_t(X[:, 0])) < .030) & (X[:, 0] > BX[0] - .010) & (X[:, 0] < BX[-1] + .010) & (X[:, 1] < -.10)
livreB = (~arco) & (((rot == 0) & (X[:, 1] < -.08) & (X[:, 0] > -.055) & (X[:, 0] < .42) & (X[:, 2] > .19) & (X[:, 2] < .60)) | np.isin(rot, np.arange(7, NO + 1)) & (lado == 1) & (X[:, 2] > .285))
f = np.clip((X[:, 0] - BX[0]) / (BX[-1] - BX[0]), 0, 1)
def testa(dx, dz, dy): D = np.zeros((n, 3)); D[arco, 0], D[arco, 1], D[arco, 2] = dx[arco], dy[arco], dz[arco]; return solta('sobrancelha', livreB, D)
o_ = np.zeros(n)
bd = testa(-.010 * (1 - f), -(.024 * (1 - f) ** .8 + .010 * f), -.004 * (1 - f)); formas['browDownLeft'] = bd; formas['browDownRight'] = espelha(bd)
bi = testa(.004 * (1 - f), .034 * (1 - f) ** 1.3, o_); formas['browInnerUp'] = bi + espelha(bi)
bo = testa(o_, .030 * suave(f * 1.25), .004 * f); formas['browOuterUpLeft'] = bo; formas['browOuterUpRight'] = espelha(bo)
# ---------------------------------------------------------------- boca e queixo
labios = np.unique(np.r_[BE[:7].ravel(), BD[:7].ravel()]); CX = np.abs(X[labios, 0]).max()
# coordenadas no lábio: s = -1..1 de canto a canto, cima, camada (0 dentro .. 6 contorno)
sL = np.zeros(n); cimaL = np.zeros(n); cam = np.zeros(n); 
for tb, sg in ((BE, 1), (BD, -1)):
    for i in range(NBo):
        lx = X[BE[3], 0] / X[BE[3], 0].max(); sL[tb[i]] = sg * lx; cimaL[tb[i]] = np.where(np.arange(NM) < NB, 1, np.where(np.arange(NM) > NB, -1, 0)); cam[tb[i]] = i
eL = np.zeros(n, bool); eL[labios] = True; canto = np.abs(sL) ** 2.6
qx = np.array([0, -.40, -.178]); queixo = (rot == 0) & (np.linalg.norm((X - qx) / [.115, .15, .062], axis=1) < 1) & (gola > .075)
PIVO = np.array([0, .02, .12])
def gira(P, g): a = math.radians(g); v = P - PIVO; c, s = math.cos(a), math.sin(a); return np.stack([v[:, 0], v[:, 1] * c - v[:, 2] * s, v[:, 1] * s + v[:, 2] * c], 1) + PIVO - P
frente_ = (X[:, 1] < .02) & (np.abs(X[:, 0]) < .43)
livreJ = ~eL & ~queixo & ((rot >= 27) & (rot < 40) | (rot == 0) & frente_ & (X[:, 2] < .10 - .12 * np.exp(-(X[:, 0] / .07) ** 2) * (X[:, 1] < -.44)) & (gola > .062))
livreM = ~eL & ~queixo & ((rot >= 27) & (rot < 40) | (rot == 0) & frente_ & (np.abs(X[:, 0]) < .34) & (X[:, 1] < -.10) & (X[:, 2] < .16 - .13 * np.exp(-(X[:, 0] / .085) ** 2)) & (gola > .085))
def boca(D, nome='boca'): return solta(nome, livreJ if nome == 'queixo' else livreM, D)
def L(dx=0., dy=0., dz=0.):
    D = np.zeros((n, 3)); 
    for a, v in enumerate((dx, dy, dz)): D[eL, a] = np.broadcast_to(v, n)[eL]
    return D
GR = 15.; Jt = gira(X, GR); up, lo = cimaL > 0, cimaL < 0; c0_ = cimaL == 0
wj = np.where(lo, .46 + .54 * (1 - canto), np.where(up, .46 * canto ** 1.3, .46))[:, None]
D = L(); D[eL] = (Jt * wj)[eL]; D[eL, 0] -= (np.sign(sL) * .010 * canto)[eL]; D[eL & up, 2] += .004 * (1 - canto[eL & up]); D[queixo] = Jt[queixo]; formas['jawOpen'] = boca(D, 'queixo')
D = L(); D[eL] = -formas['jawOpen'][eL]; k = eL & lo; D[k, 1] -= .003; formas['mouthClose'] = boca(D)
D = L(); wl = np.where(lo, 1 - .5 * canto, .5 * canto); 
for nome, v in (('jawForward', (0, -.030, 0)), ('jawLeft', (.034, 0, 0)), ('jawRight', (-.034, 0, 0))):
    D = np.zeros((n, 3)); D[eL] = (wl[:, None] * np.array(v))[eL]; D[queixo] = v; formas[nome] = boca(D, 'queixo')
sg = np.sign(sL); cen_ = 1 - np.abs(sL) ** 2; dentro_ = np.clip((3.5 - cam) / 3.5, 0, 1); borda = np.clip((cam - 3) / 3, 0, 1); a_ = np.abs(sL)
formas['mouthFunnel'] = boca(L(-sg * a_ * .024, -.026 - .008 * cen_, cimaL * cen_ * np.where(up, .020, .023)))
formas['mouthPucker'] = boca(L(-sg * a_ * .030, -.030 - .010 * cen_, cimaL * borda * .006 * (1 - .4 * a_)))
formas['mouthLeft'] = boca(L(.028, .004 * sL, .004 * sL)); formas['mouthRight'] = espelha(formas['mouthLeft'])
def lat(p=1.6, ini=-.25): return suave((sL - ini) / (1 - ini)) ** p        # só o lado esquerdo dela
hl = lat(2.3); hf = lat(1.8); pico = np.exp(-((sL - .34) / .46) ** 2) * (1 - canto)
lados = dict(
    mouthSmile=L(hl * .021, hl * .011, hl * .025 + (.002 * lat(1, -.6))), mouthFrown=L(hf * .004, hf * .004, -hf * .022), mouthDimple=L(hl * .011, hl * .014, hl * .003), mouthStretch=L(hl * .024, hl * .010, -hl * .010),
    mouthPress=L(0., lat(1, -.4) * .006, -cimaL * lat(1, -.4) * borda * .008), mouthLowerDown=L(pico * lo * .004, -pico * lo * .004, -pico * lo * .026), mouthUpperUp=L(pico * up * .003, -pico * up * .003, pico * up * .024))
pele__ = (rot == 0) | (rot >= 28) & (rot < 40)
for k_, D in lados.items():
    D = boca(D)
    if k_ == 'mouthSmile': w = cheek([.215, -.37, .040], [.13, .20, .12]) * pele__; D = D + w[:, None] * np.array([.005, -.010, .010])
    formas[k_ + 'Left'] = D; formas[k_ + 'Right'] = espelha(D)
rola = np.clip(cam / 6, 0, 1) * (cam >= 3)
formas['mouthRollLower'] = boca(L(0., lo * (1 - canto) * (.008 + .006 * rola), lo * (1 - canto) * (.004 + .018 * rola))); formas['mouthRollUpper'] = boca(L(0., up * (1 - canto) * (.007 + .006 * rola), -1. * up * (1 - canto) * (.003 + .017 * rola)))
D = L(0., -1. * lo * (1 - canto) * .014, lo * (1 - canto) * .013 + up * (1 - canto) * .006); D[queixo] = [0, -.004, .012]; formas['mouthShrugLower'] = boca(D)
formas['mouthShrugUpper'] = boca(L(0., -1. * up * (1 - canto) * .010, up * (1 - canto) * .012))
# bochecha e nariz: manchas suaves
Nv = np.zeros((n, 3)); fn = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); [np.add.at(Nv, F[:, c], fn) for c in range(3)]; Nv /= np.maximum(np.linalg.norm(Nv, axis=1), 1e-12)[:, None]
pele_ = (rot == 0) | (rot >= 27) & (rot < 40)
w = cheek([.215, -.36, -.030], [.105, .16, .095]) * pele_; D = Nv * (w * .040)[:, None]; formas['cheekPuff'] = D + espelha(D) + boca(L(-sg * a_ * .006, -.004, 0.))
w = cheek([.225, -.38, .115], [.10, .16, .07]) * (pele_ | (rot >= 9) & (rot < 12)); D = w[:, None] * np.array([.002, -.010, .018]) + .30 * olho['eyeSquint']; formas['cheekSquintLeft'] = D; formas['cheekSquintRight'] = espelha(D)
w = cheek([.060, -.475, .088], [.050, .10, .055]) * (rot == 0); D = w[:, None] * np.array([.004, .004, .018]) + boca(L(0., 0., up * np.exp(-((sL - .35) / .4) ** 2) * .012)) + .35 * bd; formas['noseSneerLeft'] = D; formas['noseSneerRight'] = espelha(D)
diz('boca, queixo, bochecha e nariz prontos')
# ---------------------------------------------------------------- dentro da boca
pecas = {k_: (un(z['X_' + k_]), z['F_' + k_]) for k_ in ('saco', 'dentes_cima', 'dentes_baixo', 'lingua')}
XS = pecas['saco'][0]; NR = 2 * NM - 2; aro = np.r_[BE[0], BD[0][::-1][1:-1]]; assert len(aro) == NR and np.abs(XS[:NR] - X[aro]).max() < 1e-6
tfu = np.r_[np.repeat([0, .3, .6, .85, 1.], NR), 1.]; ia = np.r_[np.tile(np.arange(NR), 5), 0]; baixo_ = np.r_[np.tile(suave(.5 - (X[aro][:, 2] - lz) / .05), 5), .5]
XT = np.vstack([p[0] for p in pecas.values()]); ini = np.cumsum([0] + [len(p[0]) for p in pecas.values()]); FT = np.vstack([p[1] + i for p, i in zip(pecas.values(), ini)]); qual = np.repeat(np.arange(4), np.diff(ini))
JT = dict(jawOpen=gira(XT, GR), jawForward=np.tile([0, -.03, 0], (len(XT), 1)), jawLeft=np.tile([.034, 0, 0], (len(XT), 1)), jawRight=np.tile([-.034, 0, 0], (len(XT), 1)))
formaT = {}
for k_, D in formas.items():
    E = np.zeros((len(XT), 3)); r = D[aro][ia] * (1 - tfu)[:, None] ** 1.2; j = JT.get(k_)
    if j is not None: r = r + (tfu * baixo_)[:, None] * j[:ini[1]]; E[ini[2]:] = j[ini[2]:]
    E[:ini[1]] = r
    if np.abs(E).max() > 1e-6: formaT[k_] = E
k = qual == 3; yy = XT[k, 1]; tt = np.clip((yl + .056 + .20 - yy) / .20, 0, 1.1); E = np.zeros((len(XT), 3)); E[k] = np.stack([0 * tt, -.150 * tt ** 1.1, .030 * np.sin(np.pi * np.clip(tt * 1.1, 0, 1)) - .050 * np.clip(tt - .55, 0, 1) ** 1.3 * 2], 1); formaT['tongueOut'] = E; formas['tongueOut'] = np.zeros((n, 3))
# ---------------------------------------------------------------- traços: cílios, vinco, sobrancelha
tr_X, tr_F, tr_c, tr_u, tr_D = [], [], [], [], {}
def tria(P, F_, cor, u, desl):
    b = sum(len(a) for a in tr_X); tr_X.append(P); tr_F.append(np.array(F_) + b); tr_c.append(np.full(len(P), cor)); tr_u.append(u)
    for k_, D in desl.items(): tr_D.setdefault(k_, []).append((b, D))
nomesE = [k_ + 'Left' for k_ in olho] + ['browDownLeft', 'browInnerUp', 'browOuterUpLeft', 'cheekSquintLeft', 'noseSneerLeft']
Rq = lambda P: (P - CG) / np.linalg.norm(P - CG, axis=1)[:, None]
def quadro(edge):
    """eixos da borda da pálpebra: tangente, normal do globo e 'para fora' (sobe na de cima)"""
    t = np.roll(edge, -1, 0) - np.roll(edge, 1, 0); t[0], t[MS] = edge[1] - edge[0], edge[MS] - edge[MS - 1]; t /= np.linalg.norm(t, axis=1)[:, None]; nn = Rq(edge); nn -= (nn * t).sum(1)[:, None] * t; nn /= np.linalg.norm(nn, axis=1)[:, None]; return np.stack([t, nn, np.cross(nn, t)], 2)
Q0 = quadro(C0)
def preso(mf, off, queda=None):
    """posição e deslocamentos de um ponto preso à borda (índice fracionário mf) com afastamento off (no espaço)"""
    a = np.floor(mf).astype(int) % M; b = (a + 1) % M; w_ = (mf - np.floor(mf))[:, None]; mix = lambda V: V[a] * (1 - w_) + V[b] * w_
    P0 = mix(C0) + off; des = {}
    for k_ in nomesE:
        D = formas[k_][OE[3]]; nv_ = mix(C0 + D)
        if k_ in ('eyeBlinkLeft', 'eyeLookDownLeft', 'eyeSquintLeft', 'eyeWideLeft', 'eyeLookUpLeft'):
            Q1 = quadro(C0 + D); Rr = Q1 @ Q0.transpose(0, 2, 1); o1 = np.einsum('nij,nj->ni', Rr[a] * (1 - w_[..., None]) + Rr[b] * w_[..., None], off)
            if queda is not None and k_ in ('eyeBlinkLeft', 'eyeLookDownLeft'):
                g = np.radians((62 if k_ == 'eyeBlinkLeft' else 22) * queda); tq = Q1[a][:, :, 0]; o1 = o1 * np.cos(g)[:, None] + np.cross(tq, o1) * np.sin(g)[:, None] + tq * (tq * o1).sum(1)[:, None] * (1 - np.cos(g))[:, None]
            wq = (np.clip((mf - (MS - 5.5)) / 3.5, 0, 1) * (mf <= MS))[:, None]            # a cauda de fora continua apontando para fora, só baixa
            if queda is not None: o1 = o1 * (1 - wq) + wq * (off * [1, 1, (.25 if k_ == 'eyeBlinkLeft' else .6 if k_ == 'eyeLookDownLeft' else 1)])
            des[k_] = nv_ + o1 - P0
        else: des[k_] = nv_ - mix(C0)
    return P0, des
subida = X[OE[5]] - C0; subida /= np.linalg.norm(subida, axis=1)[:, None]; fr = np.array([0, -1., 0])
def faixa_borda(ms, h, avanco, cor, pele_=True):
    """fita rente à pálpebra: da borda até h para fora"""
    a = np.floor(ms).astype(int) % M; b = (a + 1) % M; w_ = (ms - np.floor(ms))[:, None]; up_ = subida[a] * (1 - w_) + subida[b] * w_; k_ = len(ms); P, des = [], {}
    for t in (-.10, .5, 1.):
        p, d = preso(ms, up_ * (h * t)[:, None] + fr * (avanco * (1 if t > 0 else .5))); P.append(p); [des.setdefault(q, []).append(v) for q, v in d.items()]
    i = np.arange(3 * k_).reshape(3, k_); Fq = [t for r in range(2) for c in range(k_ - 1) for t in ((i[r, c], i[r, c + 1], i[r + 1, c + 1]), (i[r, c], i[r + 1, c + 1], i[r + 1, c]))]
    tria(np.vstack(P), Fq, cor, np.repeat([0, .5, 1.], k_), {q: np.vstack(v) for q, v in des.items()})
def fio(m_, larg, dirv, comp, curv, cor, sobe=0., avanco=.0025, baixo=False):
    """um cílio: base de largura larg na borda, ponta curva"""
    a = int(m_) % M; b = (a + 1) % M; w_ = m_ - int(m_); t = Q0[a][:, 0]; base = subida[a] * (1 - w_) + subida[b] * w_; dirv = np.array(dirv, float); dirv /= np.linalg.norm(dirv); cu = np.array(curv, float); off, q = [], []
    N = 5
    for i in range(N + 1):
        f_ = i / N; c = base * sobe + fr * avanco + dirv * comp * f_ + cu * comp * f_ * f_; l_ = larg * (1 - f_) ** .8 * .5
        off += [c - t * l_, c + t * l_] if i < N else [c]; q += [f_, f_] if i < N else [f_]
    P0, d = preso(np.full(len(off), float(m_)), np.array(off), np.array(q)); Fq = [t_ for i in range(N - 1) for t_ in ((2 * i, 2 * i + 1, 2 * i + 3), (2 * i, 2 * i + 3, 2 * i + 2))] + [(2 * N - 2, 2 * N - 1, 2 * N)]; tria(P0, Fq, cor, np.array(q), d)
ms = np.linspace(0, MS - .001, 44); fr_ = ms / MS
# o traço de cima é grosso e escuro, como nas referências do dono (a mais próxima dela tem a linha dos cílios com um quarto da altura do olho):
# fino no canto de dentro, engrossa até o terço de fora e fecha na cauda. Com 3 a 4 mm a linha sumia à distância de jogo. O terço de dentro
# não engrossa: ali a fita aponta para a frente, e mais comprida vira uma barra escura no canto do olho visto de três quartos
faixa_borda(ms, np.interp(fr_, [0, .08, .3, .55, .8, .93, 1.], [.0045, .0085, .0150, .0235, .0295, .0310, .0170]), .0030, 0)
# canto de fora: a cauda do traço, curta e grossa, com um bico menor acima dela e um cílio pequeno. Eram quatro espetos compridos em leque, e o olho parecia uma aranha
fio(MS - 1.0, .0300, (1, -.10, .26), .040, (.0, .15, .30), 0, .005); fio(MS - 2.6, .0220, (.86, -.28, .50), .022, (.10, .10, .30), 0, .009)
fio(MS - 4.8, .0170, (.74, -.40, .60), .011, (.12, .05, .32), 0, .009)
fio(.6, .010, (-.75, -.15, -.62), .013, (0, 0, -.1), 0, .000)
ms = np.linspace(MS + .001, MS + MI * .62, 22); fr_ = np.linspace(0, 1, 22); faixa_borda(ms, np.interp(fr_, [0, .2, .6, 1], [.0060, .0042, .0028, .0008]), .0022, 1)
fio(MS + 2.6, .0075, (.62, -.40, -.62), .009, (.12, 0, -.05), 1, .002)
# coisas presas na pele: vinco e sobrancelha
bv = BVHTree.FromPolygons([tuple(p) for p in X], [tuple(map(int, f_)) for f_ in F])
def napele(q, sobe):
    o1, o2, idx, bar = [], [], [], []
    for x, zz in q:
        h = bv.ray_cast(Vector((x, -2, zz)), Vector((0, 1, 0))); f_ = F[h[2]]; a, b, c = X[f_]; p = np.array(h[0]); v0, v1, v2 = b - a, c - a, p - a; d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1; de = d00 * d11 - d01 * d01; v_, w_ = (d11 * d20 - d01 * d21) / de, (d00 * d21 - d01 * d20) / de; idx.append(f_); bar.append((1 - v_ - w_, v_, w_)); nn = (Nv[f_] * np.array(bar[-1])[:, None]).sum(0); o1.append(p + nn / np.linalg.norm(nn) * sobe)
    idx, bar = np.array(idx), np.array(bar); return np.array(o1), {k_: (formas[k_][idx] * bar[..., None]).sum(1) for k_ in nomesE + ['mouthSmileLeft']}
def fita(xs, zc, h, cor, sobe, linhas=3):
    q = [(x, a + b * t) for t in np.linspace(-1, 1, linhas) for x, a, b in zip(xs, zc, h)]; P, d = napele(q, sobe); k_ = len(xs); i = np.arange(linhas * k_).reshape(linhas, k_); Fq = [t for r in range(linhas - 1) for c in range(k_ - 1) for t in ((i[r, c], i[r, c + 1], i[r + 1, c + 1]), (i[r, c], i[r + 1, c + 1], i[r + 1, c]))]; tria(P, Fq, cor, np.tile(np.linspace(0, 1, k_), linhas), d)
def spl(x, xp, yp):
    m_ = np.gradient(yp, xp); i = np.clip(np.searchsorted(xp, x) - 1, 0, len(xp) - 2); h = xp[i + 1] - xp[i]; t = (x - xp[i]) / h; return (2 * t ** 3 - 3 * t ** 2 + 1) * yp[i] + (t ** 3 - 2 * t ** 2 + t) * h * m_[i] + (-2 * t ** 3 + 3 * t ** 2) * yp[i + 1] + (t ** 3 - t ** 2) * h * m_[i + 1]
xs = np.linspace(BX[0], BX[-1], 26); fita(xs, spl(xs, BX, BZ), np.maximum(spl(xs, BX, BH), .0008) * np.r_[.30, .72, .93, np.ones(23)], 2, .0028)
vx = np.array([.106, .128, .160, .196, .232, .262, .284]); vz = zsup(vx) + np.array([.0203, .0200, .0208, .0234, .0265, .0285, .0275]); xs = np.linspace(vx[0], vx[-1], 24); fita(xs, spl(xs, vx, vz), .0011 * np.sin(np.pi * np.linspace(.06, .94, 24)) ** .6, 3, .0010, 2); b_, D_ = tr_D['eyeBlinkLeft'][-1]; q_ = tr_X[-1]; D_[:24] += .45 * (q_[24:] - q_[:24]); D_[24:] -= .45 * (q_[24:] - q_[:24])
XR = np.vstack(tr_X); FR = np.vstack(tr_F); cR, uR = np.concatenate(tr_c), np.concatenate(tr_u); nr = len(XR); DR = {}
for k_, ls in tr_D.items():
    E = np.zeros((nr, 3)); [E.__setitem__(slice(b, b + len(d)), d) for b, d in ls]; DR[k_] = E
# espelha os traços
XR2 = np.vstack([XR, XR * [-1, 1, 1]]); FR2 = np.vstack([FR, FR[:, [0, 2, 1]] + nr]); DR2 = {}
for k_, E in DR.items():
    o1 = np.zeros((2 * nr, 3)); o1[:nr] = E; m1 = np.zeros((2 * nr, 3)); m1[nr:] = E * [-1, 1, 1]
    if k_ == 'browInnerUp': DR2[k_] = o1 + m1
    else: DR2[k_] = o1; DR2[k_.replace('Left', 'Right')] = m1
diz('traços: %d triângulos' % len(FR2))
assert len(formas) == 54, len(formas)
nomes = sorted(formas); mx = {k_: np.linalg.norm(formas[k_], axis=1).max() / mm for k_ in nomes}; diz('maior deslocamento (mm):', {k_: round(v, 1) for k_, v in mx.items()})
np.savez(A.OUT + '/a31.npz', nomes=np.array(nomes), D=np.stack([formas[k_] for k_ in nomes]).astype(np.float32) * S, DT=np.stack([formaT.get(k_, np.zeros((len(XT), 3))) for k_ in nomes]).astype(np.float32) * S, DR=np.stack([DR2.get(k_, np.zeros((2 * nr, 3))) for k_ in nomes]).astype(np.float32) * S,
    XT=XT * S + T, FT=FT, qual=qual, tfu=tfu, XR=XR2 * S + T, FR=FR2, corR=np.r_[cR, cR], uR=np.r_[uR, uR]); diz('pronto')
