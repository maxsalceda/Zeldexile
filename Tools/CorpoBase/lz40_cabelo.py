"""lz40: o cabelo crespo da Luzia e a faixa que o segura, duas peças à parte, presas ao osso da cabeça. Tudo em conta, sem sorteio do sistema: a mesma semente dá o mesmo cabelo.
Cada cacho é um cano em mola que nasce no couro cabeludo, sai para fora e tomba; por baixo deles há uma massa escura que tapa os vãos. A cor do ponto é a que o shader do cabelo lê
(vermelho: ponta; verde: fundo entre cachos; azul: crista ou sulco; alfa: cacho mais claro). blender -b --factory-startup -P Tools/CorpoBase/lz40_cabelo.py"""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/CorpoBase')
from cb_util import *
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
LZ = OUT + '/luzia'; bpy.ops.wm.open_mainfile(filepath=LZ + '/luzia.blend'); O = bpy.data.objects; arm = O['Mulher']; [bpy.data.objects.remove(O[k]) for k in ('Luzia_Cabelo', 'Luzia_Faixa') if k in O]
ro = O['Luzia_Rosto']; z = np.load(LZ + '/a30.npz'); nP = len(z['X']); X = U.co(ro).astype(float); F = U.tris(ro)[0]; F = F[(F < nP).all(1)]; bv = BVHTree.FromPolygons(X[:nP].tolist(), F.tolist()); N = unit(normais(X[:nP], F))
C = np.array([0, .012, 1.615])                                                      # o meio do crânio
# ------------------------------------------------------------------------------------------------ a faixa: um plano inclinado, da testa à nuca, por cima das orelhas
frente, nuca = np.array([0, -.098, 1.679]), np.array([0, .098, 1.540]); eixo = unit(frente - nuca); meio = (frente + nuca) / 2; no_ = unit(np.cross(eixo, [1., 0, 0])); no_ = no_ * np.sign(no_[2]); acima = lambda P: (P - meio) @ no_
def pele(o, d): h = bv.ray_cast(Vector(o.tolist()), Vector(d.tolist())); return np.array(h[0]) if h[0] is not None else None
NA, NW = 144, 13; th = np.arange(NA) / NA * 2 * np.pi; lat = np.array([1., 0, 0]); FX, FN, FU, FC = [], [], [], []; org = meio + no_ * .004
larg = .021 + .006 * np.cos(th) ** 8 * 0 - .004 * (np.sin(th / 2) ** 4)               # meia largura: mais estreita na nuca
for i, t in enumerate(th):                                                          # t = 0 na testa
    r = eixo * np.cos(t) + lat * np.sin(t)
    for j in range(NW):
        w = -1 + 2 * j / (NW - 1); p = pele(org + no_ * larg[i] * w * .82, r); s = pele(org + no_ * larg[i] * w * .82, r) if p is None else p; assert s is not None
        # três dobras de pano que correm e se cruzam de leve ao longo da faixa
        dobra = .0016 * np.cos(w * 7.2 + 1.1 * np.sin(2 * t) + .5 * np.sin(5 * t)) + .0006 * np.sin(9 * t + 4 * w); alto = .0052 * (1 - w ** 6) + dobra * (1 - w ** 4); FX.append(s + r * alto + no_ * larg[i] * w * .18)
        FU.append((i / NA * 6, .5 + .5 * w)); FC.append((0, 1, 1, 1))
FX = np.array(FX).reshape(NA, NW, 3)
for _ in range(3): FX = .5 * FX + .25 * (np.roll(FX, 1, 0) + np.roll(FX, -1, 0))
idx = np.arange(NA * NW).reshape(NA, NW); T, uvT = [], []
for i in range(NA):
    for j in range(NW - 1):
        a, b, c, d = idx[i, j], idx[(i + 1) % NA, j], idx[(i + 1) % NA, j + 1], idx[i, j + 1]; u0, u1, v0, v1 = i / NA * 6, (i + 1) / NA * 6, j / (NW - 1), (j + 1) / (NW - 1); T += [(a, b, c), (a, c, d)]; uvT += [(u0, v0), (u1, v0), (u1, v1), (u0, v0), (u1, v1), (u0, v1)]
P_, T_, UV_ = [FX.reshape(-1, 3)], [np.array(T)], [np.array(uvT)]; cont = NA * NW
def fecho(p):                                                                       # a normal para fora
    global T_; n = normais(P_[0], T_[0]); 
    if (n * (P_[0] - C)).sum() < 0: T_[0] = T_[0][:, ::-1]; UV_[0] = UV_[0].reshape(-1, 3, 2)[:, ::-1].reshape(-1, 2)
fecho(0)
# o nó, do lado esquerdo dela, atrás da orelha para cima: um bulbo amarrado e duas pontas curtas de pano
def fita(cam, larg_, grosso, lado_, nv=9):
    """pano de duas faces ao longo de um caminho; lado_: direção da largura em cada ponto"""
    global cont
    k = len(cam); w = np.linspace(-1, 1, nv); tg = unit(np.gradient(cam, axis=0)); no = unit(np.cross(tg, lado_)); vs = []
    for s in (1, -1): vs.append(np.stack([cam[i] + lado_[i] * larg_[i] * w[:, None] + no[i] * (s * grosso * (1 - w ** 4) + .0022 * np.sin(w * 5 + i * .35))[:, None] for i in range(k)]))
    V = np.stack(vs); ii = np.arange(2 * k * nv).reshape(2, k, nv) + cont; t, uvs = [], []
    for s in (0, 1):
        for i in range(k - 1):
            for j in range(nv - 1):
                q = [(ii[s, i, j], i, j), (ii[s, i + 1, j], i + 1, j), (ii[s, i + 1, j + 1], i + 1, j + 1), (ii[s, i, j + 1], i, j + 1)]; q = q if s == 0 else q[::-1]
                for tri in ((0, 1, 2), (0, 2, 3)): t.append([q[m][0] for m in tri]); uvs += [(.4 * q[m][1] / k + 1.3, q[m][2] / (nv - 1)) for m in tri]
    for i in range(k - 1):                                                          # as bordas
        for j, o_ in ((0, 1), (nv - 1, 0)):
            a, b, c, d = ii[0, i, j], ii[0, i + 1, j], ii[1, i + 1, j], ii[1, i, j]; q = (a, d, c, b) if o_ else (a, b, c, d); t += [(q[0], q[1], q[2]), (q[0], q[2], q[3])]; uvs += [(1.3, .02)] * 6
    a = [ii[0, -1, j] for j in range(nv)]; b = [ii[1, -1, j] for j in range(nv)]
    for j in range(nv - 1): t += [(a[j], b[j], b[j + 1]), (a[j], b[j + 1], a[j + 1])]; uvs += [(1.7, .02)] * 6
    P_.append(V.reshape(-1, 3)); T_.append(np.array(t)); UV_.append(np.array(uvs)); cont += 2 * k * nv
tn = np.radians(47); rn = eixo * np.cos(tn) + lat * np.sin(tn); base = pele(org, rn) + rn * .010; tgn = unit(np.cross(no_, rn))
s = np.linspace(0, 1, 12)
for lado__, comp, ab in ((1, .062, .55), (-1, .050, .35)):
    d = unit(tgn * lado__ * .75 + no_ * ab + rn * .45); cam = base + d * (comp * s)[:, None] + rn * (.012 * np.sin(np.pi * s))[:, None] + np.array([0, 0, -1.]) * (.020 * s ** 2)[:, None]; tg = unit(np.gradient(cam, axis=0)); la = unit(np.cross(tg, rn)); fita(cam, .0045 + .0125 * np.sin(np.pi * np.clip(s * .62 + .06, 0, 1)) , .0013, la)
nu, nv_ = 20, 12; b_ = []
for i in range(nu):
    for j in range(nv_ + 1):
        a, f = i / nu * 2 * np.pi, j / nv_ * np.pi; q = 1 + .09 * np.sin(3 * a + 2 * f) * np.sin(f); b_.append(base + rn * (.004 + .0105 * np.sin(f) * np.cos(a) * q) + no_ * (.0145 * np.cos(f)) + tgn * (.0115 * np.sin(f) * np.sin(a) * q))
ii = np.arange(nu * (nv_ + 1)).reshape(nu, nv_ + 1) + cont; t, uvs = [], []
for i in range(nu):
    for j in range(nv_):
        q = [ii[i, j], ii[(i + 1) % nu, j], ii[(i + 1) % nu, j + 1], ii[i, j + 1]]; uq = [(2.2 + i / nu, j / nv_), (2.2 + (i + 1) / nu, j / nv_), (2.2 + (i + 1) / nu, (j + 1) / nv_), (2.2 + i / nu, (j + 1) / nv_)]
        for tri in ((0, 1, 2), (0, 2, 3)): t.append([q[m] for m in tri]); uvs += [uq[m] for m in tri]
b_ = np.array(b_); t = np.array(t); n = normais(np.vstack([np.zeros((cont, 3)), b_]), t)[cont:]
if (n * (b_ - base)).sum() < 0: t = t[:, ::-1]; uvs = np.array(uvs).reshape(-1, 3, 2)[:, ::-1].reshape(-1, 2)
P_.append(b_); T_.append(t); UV_.append(np.array(uvs)); cont += len(b_)
Xf, Tf, Uf = np.vstack(P_), np.vstack(T_), np.vstack(UV_); print('[lz40] faixa: %d triângulos' % len(Tf))
malha('Luzia_Faixa', Xf, Tf, dict(UVMap=Uf), ['luzia_faixa'], np.zeros(len(Tf), int), normais(Xf, Tf), np.ones((len(Xf), 1)), ['Head'], arm)
# ------------------------------------------------------------------------------------------------ o cabelo
rng = np.random.default_rng(31); nuca_ = lambda p: ss(.045, .070, p[..., 1]) * ss(1.508, 1.530, p[..., 2]) * ss(.082, .066, np.abs(p[..., 0]))      # abaixo da faixa, só na nuca, o cabelo vai até a linha dele
couro = np.nonzero((acima(X[:nP]) > .010) & (X[:nP, 2] > 1.50) | (nuca_(X[:nP]) > .55))[0]
def espessura(p):
    """quanto o cabelo sai do couro em cada lugar: cresce logo atrás da faixa, cheio em cima e atrás, mais curto na nuca"""
    a = np.maximum(acima(p), .030 * nuca_(p)); d = unit(p - C); return (.022 + .046 * ss(.012, .055, a)) * (1 + .10 * d[..., 2]) * (1 - .30 * ss(1.60, 1.53, p[..., 2]))
# a massa de baixo
sel = np.zeros(nP, bool); sel[(acima(X[:nP]) > -.002) | (nuca_(X[:nP]) > .02)] = True; f = F[sel[F].all(1)]; us, inv = np.unique(f, return_inverse=True); f = inv.reshape(-1, 3); q = X[us]; n = unit(.5 * N[us] + unit(q - C)); E = arestas(f)
for _ in range(60): n = unit(n * .4 + .6 * media(E, n, len(us)))
sobe = np.maximum(ss(-.002, .030, acima(q)), .7 * nuca_(q)); e = espessura(q) * sobe * .70; B = q + n * (e + .0015)[:, None]
for _ in range(25): m = media(E, B, len(us)); B = B + (.5 * ss(.1, .5, sobe))[:, None] * (m - B)
LM = [np.stack([ss(.004, .050, np.linalg.norm(B - q, axis=1)), np.zeros(len(B))], 1)]            # vento (UV3): x = quanto o lugar está solto do couro (0 a 1); y = número do cacho + quanto falta para a ponta dele (0 a .99)
LX, LT, LN, LC, LU = [B], [f], [unit(normais(B, f))], [np.tile([0, .16, .5, 0], (len(B), 1))], [np.stack([np.arctan2(q[:, 0], q[:, 1]) / 6.283 + .5, np.full(len(q), .9)], 1)]; tot = len(B)
# as raízes, espalhadas por igual
R_ = []; cand = couro[rng.permutation(len(couro))]
for passo in (.0205, .0180, .0165):
    for i in cand:
        if all(np.linalg.norm(X[i] - X[k]) > passo for k in R_): R_.append(i)
        if len(R_) >= 230: break
SEG, LADOS = 36, 8; s = np.linspace(0, 1, SEG)
for k in R_:
    p = X[k]; ra = unit(p - C); n = unit(.35 * N[k] + ra); e = espessura(p); borda = 1 - ss(.012, .040, acima(p)); baixo = np.array([0, 0, -1.]); t = baixo - n * (baixo @ n); g = rng.normal(size=3); g = unit(g - n * (g @ n)); tras = no_ - n * (no_ @ n)
    t = unit(unit(t + 1e-6) * .75 * (1 - .6 * max(n[2], 0)) + g * .85 + unit(tras) * 1.6 * borda); comp = e * rng.uniform(.95, 1.25); vai = rng.uniform(.018, .034)
    cam = p + n * (comp * (1 - (1 - s) ** 1.9) * .92)[:, None] + t * (vai * s ** 1.4)[:, None] + baixo * (.012 * s ** 2.2)[:, None]
    tg = unit(np.gradient(cam, axis=0)); a = unit(np.cross(tg, unit(g + .01))); b = np.cross(tg, a); voltas_ = rng.uniform(1.8, 2.7) * rng.choice([-1, 1]); fa = rng.uniform(0, 6.28); ang = fa + voltas_ * 2 * np.pi * s; rh = .0085 * ss(0, .35, s) * (1 - .35 * ss(.7, 1, s)) * rng.uniform(.85, 1.2)
    eixo_ = cam + a * (rh * np.cos(ang))[:, None] + b * (rh * np.sin(ang))[:, None]; tt = unit(np.gradient(eixo_, axis=0)); fora_ = unit(np.stack([a * np.cos(x_) + b * np.sin(x_) for x_ in [0]])[0] * 0 + a * np.cos(ang)[:, None] + b * np.sin(ang)[:, None]); u1 = unit(fora_ - tt * (fora_ * tt).sum(1)[:, None]); u2 = np.cross(tt, u1)
    gr = .0088 * rng.uniform(.88, 1.15) * (.55 + .45 * ss(0, .25, s)) * np.sqrt(np.clip(1 - ss(.80, 1.04, s) ** 1.2, 0.02, 1)); fi = np.arange(LADOS) / LADOS * 2 * np.pi
    V = eixo_[:, None] + (u1[:, None] * np.cos(fi)[None, :, None] + u2[:, None] * np.sin(fi)[None, :, None] * 1.15) * gr[:, None, None]; nt = unit(V - eixo_[:, None]); V = V.reshape(-1, 3); nt = nt.reshape(-1, 3); massa = unit(V - C)
    # a sombra é a da massa inteira, com um pouco do cacho: assim a luz corta o cabelo em manchas grandes, e não em cada volta de mola
    n_ = unit(massa * .72 + nt * .55); i_ = np.arange(SEG * LADOS).reshape(SEG, LADOS); T = []
    for i in range(SEG - 1):
        for j in range(LADOS): x0, x1, x2, x3 = i_[i, j], i_[i, (j + 1) % LADOS], i_[i + 1, (j + 1) % LADOS], i_[i + 1, j]; T += [(x0, x1, x2), (x0, x2, x3)]
    fim = SEG * LADOS; T += [(i_[-1, j], i_[-1, (j + 1) % LADOS], fim) for j in range(LADOS)]; V = np.vstack([V, eixo_[-1] + tt[-1] * gr[-1]]); n_ = np.vstack([n_, massa[-1]]); T = np.array(T); nn = normais(V, T)
    if (nn[:-1] * nt).sum() < 0: T = T[:, ::-1]
    sai_ = (nt * massa).sum(1); crista = np.clip(.5 + .5 * sai_, 0, 1); fundo = np.repeat(ss(.05, .62, s), LADOS) * (.55 + .45 * ss(-.7, .2, sai_)); ponta = np.repeat(ss(.72, 1, s), LADOS); claro = float(rng.random() < .16) * .8
    cor = np.stack([ponta, fundo, .30 + .55 * crista, np.full(len(ponta), claro)], 1); cor = np.vstack([cor, [1, 1, .7, claro]]); LX.append(V); LT.append(T + tot); LN.append(n_); LC.append(cor); LU.append(np.vstack([np.stack([np.tile(fi / 6.283, SEG) * .25 + rng.random(), np.repeat(s, LADOS)], 1), [.5, 1]])); LM.append(np.stack([ss(.004, .050, np.array([bv.find_nearest(Vector(v_))[3] for v_ in V.tolist()])), len(LM) % 64 + np.minimum(np.r_[np.repeat(s, LADOS), 1.], .99)], 1)); tot += len(V)
Xc, Tc, Nc, Cc, Uc, Mc = np.vstack(LX), np.vstack(LT), np.vstack(LN), np.vstack(LC), np.vstack(LU), np.vstack(LM)
# nenhum cacho entra na pele do rosto nem na orelha: quem chega perto é empurrado para fora
ore = (X[:nP, 0].__abs__() > .078) & (X[:nP, 2] < 1.628) & (X[:nP, 2] > 1.52)
malha('Luzia_Cabelo', Xc, Tc, dict(UVMap=Uc[Tc.ravel()], UV3=Mc[Tc.ravel()]), ['luzia_cabelo'], np.zeros(len(Tc), int), Nc, np.ones((len(Xc), 1)), ['Head'], arm, Cc.astype(np.float32)); print('[lz40] cabelo: %d cachos, %d triângulos, de %s a %s' % (len(R_), len(Tc), Xc.min(0).round(3), Xc.max(0).round(3)))
bpy.ops.wm.save_as_mainfile(filepath=LZ + '/luzia_cabelo.blend', compress=True)
# ------------------------------------------------------------------------------------------------ texturas
n = 512; yy, xx = np.mgrid[0:n, 0:n] / n; pinta = lambda nome, r: (lambda im: (im.pixels.foreach_set(np.dstack([np.clip(r, 0, 1), np.ones((n, n))])[::-1].astype(np.float32).ravel()), setattr(im, 'filepath_raw', LZ + '/tex/luzia_%s_cor.png' % nome), setattr(im, 'file_format', 'PNG'), im.save()))(bpy.data.images.new(nome, n, n))
g_ = .403 * (1 + .05 * np.sin(2 * np.pi * (xx * 24 + .4 * np.sin(6.283 * yy))) + .03 * np.sin(2 * np.pi * (xx * 57 + yy))); pinta('cabelo', np.repeat(g_[..., None], 3, 2))
# a faixa: algodão ocre, com um fio de losangos claros bordado no meio e a barra mais escura
oc = np.array([.80, .53, .20]); c = np.ones((n, n, 3)) * oc; v = 1 - yy; c *= (1 - .10 * (np.sin(6.283 * (v * 3.2 + .12 * np.sin(6.283 * xx * 2))) > .55))[..., None]; lo = np.abs(((xx * 12) % 1) - .5) * 2 + np.abs(v - .5) / .085; c[(lo < 1) & (lo > .55)] = [.95, .87, .68]; c[lo < .30] = [.62, .20, .14]
for a_, b_ in ((.30, .325), (.675, .70)): c[(v > a_) & (v < b_)] = [.95, .87, .68]
c[(v < .055) | (v > .945)] *= .78; pinta('faixa', c)
