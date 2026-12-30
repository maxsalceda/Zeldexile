"""a52: o cabelo do Meshy limpo: sem as mechas coladas à camisa, sem a franja e sem as costeletas (a53 as refaz em fios soltos), mais rente à cabeça, com a borda lisa,
fechado por dentro e com menos triângulos. Sai a52.npz e a52.blend."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, bpy, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
t0 = time.time(); ALVO = 40000
# A franja do modelo era uma placa a 24 mm da testa e as laterais tinham 3 cm de espessura: um capacete. ZH é a altura da raiz na testa, YF até onde o corte entra
# (o que fica à frente disso e abaixo de ZH sai), RENTE quanto da espessura sobra em volta do crânio e RAIZ quanto sobra na linha onde o cabelo nasce:
# ali ele encosta na pele e engrossa em 5 cm, em vez de acabar em aba de boné.
ZH, YF, RENTE, RAIZ = 1.626, -.040, .76, .26
def diz(*a): print('[a52]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
def comp(F, n):
    r = np.arange(n); E = np.concatenate([F[:, [0, 1]], F[:, [1, 2]]])
    while True:
        a, b = r[E[:, 0]], r[E[:, 1]]; lo = np.minimum(a, b); nr = r.copy(); np.minimum.at(nr, a, lo); np.minimum.at(nr, b, lo); np.minimum.at(nr, E[:, 0], lo); np.minimum.at(nr, E[:, 1], lo)
        for _ in range(4): nr = nr[nr]
        if (nr == r).all(): return r
        r = nr
def maiores(F, n, menos):
    r = comp(F, n)[F[:, 0]]; u, q = np.unique(r, return_counts=True); return F[np.isin(r, u[q >= menos])]
def meias(F): return np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
def abertas(F, n):
    H = meias(F); k = H[:, 0] * n + H[:, 1]; kr = H[:, 1] * n + H[:, 0]; return H[~np.isin(k, kr)]
def limpa(F, n):
    while True:
        B = abertas(F, n); g = np.bincount(B[:, 0], minlength=n); ruim = g > 1
        if not ruim.any(): return F
        F = F[~ruim[F].any(1)]
z = np.load(A.OUT + '/a51.npz'); X, F = z['X'], z['F']; n = len(X); C = X[F].mean(1); h, ax = C[:, 2], np.abs(C[:, 0])
xb = np.interp(h, [1.185, 1.205, 1.225, 1.250, 1.29, 1.37, 1.44, 1.47], [.195, .176, .162, .1495, .1385, .1235, .1245, .1290])
frente = (h < np.where(C[:, 1] < 0, 1.455 - 1.25 * C[:, 1], 1.455 - .9 * C[:, 1])) & (C[:, 1] < np.interp(h, [1.38, 1.41, 1.455], [.03, .012, .02])) & ((C[:, 1] > -.068) | (h < 1.47)); fio = (h > 1.185) & (h < 1.47) & (ax > xb) & (C[:, 1] > -.02)
franja = (C[:, 1] < YF) & (h < ZH) & (h > 1.44); franja |= (h > 1.44) & (h < 1.535) & (C[:, 1] < .0) & (ax < .094) & (ax > .035)      # e o resto das costeletas, junto ao queixo
F = limpa(maiores(F[~(frente | fio | franja)], n, 3000), n); F = maiores(F, n, 3000); diz('faces depois do corte', len(F))
# mais rente à cabeça: cada ponto de fora anda para o crânio uma parte do que o separa dele; do queixo para baixo o cabelo cai como estava
sv = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a40.blend'); PR = U.co(bpy.data.objects['Anahi_Rosto']); FR = U.tris(bpy.data.objects['Anahi_Rosto'])[0]; cranio = BVHTree.FromPolygons(PR.tolist(), FR.tolist()); usa = np.unique(F); menos = 0.
for i in usa:
    w = float(sv(X[i, 2], 1.47, 1.55))
    if w <= 0: continue
    q, nn, _, d = cranio.find_nearest(Vector(X[i])); q = np.array(q)
    if d < 1e-4 or (X[i] - q) @ np.array(nn) <= 0: continue
    k = RAIZ + (RENTE - RAIZ) * float(sv(np.hypot(max(0., X[i, 2] - ZH), max(0., X[i, 1] - YF)), 0, .05)); X[i] = q + (X[i] - q) * (1 - (1 - k) * w); menos = max(menos, d * (1 - k) * w)
diz('mais rente: até %.1f mm a menos' % (menos * 1000))
# ================= a queda das costas. O modelo trazia um sino: 47 cm de largura no quadril, mais que o corpo, a 12 cm das costas, com a barra desfiada em fiapos.
# Cabelo solto cai rente ao corpo, mais estreito que os ombros e fino. Cada ponto guarda o lugar que tinha na folha (de um lado ao outro, de dentro para fora, da raiz
# à barra) e é a folha que muda de forma; do pescoço para cima nada muda. A folha acaba na cintura, afinando, numa linha em ondas (CORTE): os fiapos de baixo saem, e
# daí até as pontas o cabelo é feito das mechas largas de a53, uma para cada cadeia de ossos. Alturas em metros; meia largura e espessura novas por altura.
QZ0, QZ1, PIV, FOLGA, ARCO = 1.34, 1.46, 1.22, .010, 1.4
# Entre 1,22 e 1,40 a beirada passa 1 cm por baixo da mecha do ombro (a53): acabando antes dela, sobrava entre as duas uma fresta por onde a camisa aparecia de costas.
HWN = ([.80, .86, .94, 1.02, 1.12, 1.22, 1.30, 1.35, 1.40, 1.45, 1.50], [.092, .100, .112, .123, .132, .141, .149, .148, .142, .132, .118])
ESP = ([.84, .95, 1.10, 1.30, 1.46], [.012, .016, .022, .030, .040])
# onde ficam as nove mechas de a53 (de um lado ao outro da folha, de -1 a 1) e a altura da ponta de cada uma; e onde a folha acaba por baixo delas, mais alta nas beiradas
SD = np.array([-.87, -.63, -.415, -.21, 0, .21, .415, .63, .87]); PONTA = np.array([.975, .915, .930, .862, .845, .880, .852, .935, .960])
CORTE = lambda s_: 1.075 + .08 * np.abs(s_) ** .9 - .010 * np.cos(5 * np.pi * s_)
def barra(s_): return np.interp(s_, np.r_[-1.02, SD, 1.02], np.r_[PONTA[0] + .06, PONTA, PONTA[-1] + .06])
def bil(G, a, b, ga, gb):
    i = np.clip(np.searchsorted(ga, a) - 1, 0, len(ga) - 2); j = np.clip(np.searchsorted(gb, b) - 1, 0, len(gb) - 2); fa = np.clip((a - ga[i]) / (ga[i + 1] - ga[i]), 0, 1); fb = np.clip((b - gb[j]) / (gb[j + 1] - gb[j]), 0, 1)
    return G[i, j] * (1 - fa) * (1 - fb) + G[i + 1, j] * fa * (1 - fb) + G[i, j + 1] * (1 - fa) * fb + G[i + 1, j + 1] * fa * fb
def alisa(G, vezes):
    for _ in range(vezes): G[1:-1] = .5 * G[1:-1] + .25 * (G[2:] + G[:-2]); G[:, 1:-1] = .5 * G[:, 1:-1] + .25 * (G[:, 2:] + G[:, :-2])
    return G
def junta(nomes):
    P, Fq, k = [], [], 0
    for o in nomes: x = U.co(bpy.data.objects[o]); P.append(x); Fq.append(U.tris(bpy.data.objects[o])[0] + k); k += len(x)
    return BVHTree.FromPolygons(np.vstack(P).tolist(), np.vstack(Fq).tolist())
raio = lambda t, o, d: (lambda h: None if h[0] is None else np.array(h[0]))(t.ray_cast(Vector(o), Vector(d), 2.))
vest = junta(['Anahi_Corpo', 'Anahi_Camisa', 'Anahi_Calca', 'Anahi_Rosto']); velho = BVHTree.FromPolygons(X.tolist(), F.tolist()); usa = np.unique(F)
# a folha velha: meia largura por altura (abaixo do ponto mais largo ela é a barra em U de uma folha de largura constante), e em cada coluna o lado de dentro, o de fora e a barra
zg = np.arange(.76, 1.531, .01); tr = usa[(X[usa, 1] > -.03) & (X[usa, 2] < 1.54)]; hwo = np.array([np.abs(X[tr][np.abs(X[tr, 2] - z_) < .012][:, 0]).max(initial=0) for z_ in zg]); jm = hwo.argmax(); hwo[:jm] = hwo[jm]
for _ in range(3): hwo[1:-1] = .5 * hwo[1:-1] + .25 * (hwo[2:] + hwo[:-2])
sg = np.linspace(-1, 1, 81); Yi = np.full((len(sg), len(zg)), np.nan); Yo = Yi.copy()
for i, s_ in enumerate(sg):
    for j, z_ in enumerate(zg):
        a = raio(velho, (s_ * hwo[j] * .99, .9, z_), (0, -1, 0))
        if a is not None: b = raio(velho, (s_ * hwo[j] * .99, -.4, z_), (0, 1, 0)); Yo[i, j] = a[1]; Yi[i, j] = min(a[1] if b is None else b[1], a[1] - .004)
tem = ~np.isnan(Yo); zho = np.array([zg[tem[i]].min() if tem[i].any() else np.nan for i in range(len(sg))]); zho = np.where(np.isnan(zho), np.nanmax(zho), zho)
for _ in range(2): zho[1:-1] = .5 * zho[1:-1] + .25 * (zho[2:] + zho[:-2])
zho = np.minimum(zho, PIV - .10)
for G in (Yi, Yo):
    for i in range(len(sg)):
        k = np.where(~np.isnan(G[i]))[0]
        if len(k): G[i] = np.interp(np.arange(len(zg)), k, G[i, k])
    for i in list(range(len(sg) // 2, len(sg))) + list(range(len(sg) // 2, -1, -1)):
        if np.isnan(G[i]).all(): G[i] = G[i - 1 if i > len(sg) // 2 else i + 1]
Yi, Yo = alisa(Yi, 6), alisa(Yo, 6); Yi = np.minimum(Yi, Yo - .004)
# as costas do corpo vestido, de cima para baixo: fio pendurado não volta para dentro depois de passar por uma saliência (a nuca, as escápulas, o quadril)
xd = np.linspace(-.17, .17, 35); zd = np.arange(.74, 1.701, .01); D = np.full((len(xd), len(zd)), -1.)
for i, x_ in enumerate(xd):
    for j, z_ in enumerate(zd):
        a = raio(vest, (x_, .9, z_), (0, -1, 0))
        if a is not None: D[i, j] = a[1]
D = np.maximum.accumulate(D[:, ::-1], axis=1)[:, ::-1]
for _ in range(3): D[1:-1] = np.maximum(D[1:-1], .5 * D[1:-1] + .25 * (D[2:] + D[:-2])); D[:, 1:-1] = np.maximum(D[:, 1:-1], .5 * D[:, 1:-1] + .25 * (D[:, 2:] + D[:, :-2]))
yc = D[np.abs(xd) <= .06].max(0) + FOLGA
v = usa[X[usa, 2] < QZ1]; x0, y0, z0 = X[v].T; s = np.clip(x0 / np.interp(z0, zg, hwo), -1.04, 1.04); zo_ = np.interp(s, sg, zho); zn_ = barra(s)
z1 = np.where(z0 >= PIV, z0, zn_ + (z0 - zo_) * (PIV - zn_) / (PIV - zo_)); x1 = s * np.interp(z1, *HWN)
dn = np.clip((y0 - bil(Yi, s, z0, sg, zg)) / np.maximum(bil(Yo, s, z0, sg, zg) - bil(Yi, s, z0, sg, zg), .004), -.25, 1.25)
zc_ = CORTE(s); esp = np.interp(z1, *ESP) * np.clip(1 - np.abs(s) ** 2.5, 0, 1) ** .6 * (.28 + .72 * sv((z1 - zc_) / .15, 0, 1))
yin = np.maximum(bil(D, x1, z1, xd, zd) + FOLGA, np.interp(z1, zd, yc) - ARCO * x1 * x1); w = 1 - sv(z0, QZ0, QZ1); antes_ = X[v].copy(); X[v] += w[:, None] * (np.stack([x1, yin + dn * esp, z1], 1) - X[v])
ab = np.zeros(n, bool); ab[v] = (z1 < zc_) & (w > .5); F = F[ab[F].sum(1) < 2]; F = limpa(maiores(F, n, 3000), n); fica = v[np.isin(v, F)]
diz('queda das costas: %d pontos; meia largura de %.3f para %.3f; o mais longe das costas de %.3f para %.3f; a folha acaba entre %.3f e %.3f; faces %d' % (len(v), np.abs(antes_[:, 0]).max(), np.abs(X[fica, 0]).max(), antes_[:, 1].max(), X[fica, 1].max(), X[fica, 2].min(), CORTE(np.linspace(-1, 1, 201)).max(), len(F)))
# borda lisa: a volta inteira, com os vizinhos atrás
def lacos(F):
    B = abertas(F, n); nx = dict(zip(B[:, 0].tolist(), B[:, 1].tolist())); vis = set(); L = []
    for s in nx:
        if s in vis: continue
        l = [s]; vis.add(s); q = nx[s]
        while q != s: l.append(q); vis.add(q); q = nx[q]
        L.append(np.array(l))
    return L
L = lacos(F); diz('laços', [len(l) for l in L])
pequeno = [l for l in L if len(l) < 5]
E = np.unique(np.sort(meias(F), 1), axis=0); gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]
def lap(Y): return np.stack([np.bincount(E[:, 0], Y[E[:, 1], a], n) + np.bincount(E[:, 1], Y[E[:, 0], a], n) for a in range(3)], 1) / gr
usa = np.zeros(n, bool); usa[F] = True; X0 = X.copy()
for l in L:
    if len(l) < 12: continue
    P = X[l]; 
    for _ in range(12): P = .5 * P + .25 * (np.roll(P, 1, 0) + np.roll(P, -1, 0))
    X[l] = P
naB = np.zeros(n, bool); naB[np.concatenate(L)] = True; w = naB.astype(float)
for _ in range(8): w = np.maximum(w, .85 * (np.bincount(E[:, 0], w[E[:, 1]], n) + np.bincount(E[:, 1], w[E[:, 0]], n)) / gr[:, 0]); w[naB] = 1
for _ in range(25): X = np.where((usa & ~naB)[:, None], X + (.6 * w)[:, None] * (lap(X) - X), X)
# o grão da escultura: um Taubin curto em tudo
for _ in range(9):
    for f in (.5, -.52): X = np.where((usa & ~naB)[:, None], X + f * (lap(X) - X), X)
# fecha: disco harmônico em cada laço
XX, FF = [X], [F]; topo = n
for l in L:
    m = len(l); K = int(np.clip(m / 7, 1, 16)); cont = [max(3, int(round(m * (1 - k / K)))) if k < K else 1 for k in range(K + 1)]; cont[0] = m; ids = [l.astype(np.int64)]
    for k in range(1, K + 1): ids.append(np.arange(topo, topo + cont[k])); topo += cont[k]
    tr = []
    for k in range(K):
        a, b = ids[k], ids[k + 1]; na, nb = len(a), len(b)
        if nb == 1: tr += [(a[i], b[0], a[(i + 1) % na]) for i in range(na)]; continue
        i = j = 0
        while i < na or j < nb:
            if j >= nb or (i < na and (i + 1) / na <= (j + 1) / nb): tr.append((a[i % na], b[j % nb], a[(i + 1) % na])); i += 1
            else: tr.append((a[i % na], b[j % nb], b[(j + 1) % nb])); j += 1
    tr = np.array(tr); viz = np.unique(np.sort(meias(tr), 1), axis=0); tod = np.concatenate(ids); pos = {v: i for i, v in enumerate(tod.tolist())}; N = len(tod); A_ = np.zeros((N, N)); e = np.array([[pos[a], pos[b]] for a, b in viz.tolist()]); A_[e[:, 0], e[:, 1]] = -1; A_[e[:, 1], e[:, 0]] = -1; A_[np.arange(N), np.arange(N)] = -A_.sum(1)
    S = np.linalg.solve(A_[m:, m:], -A_[m:, :m] @ X[l]); XX.append(S); FF.append(tr)
X = np.vstack(XX); F = np.concatenate(FF); n = len(X); assert len(abertas(F, n)) == 0, len(abertas(F, n)); V = np.einsum('ij,ij->', X[F[:, 0]], np.cross(X[F[:, 1]], X[F[:, 2]])) / 6; diz('fechado: volume %.2f litros, %d triângulos' % (V * 1000, len(F)))
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a40.blend'); ids, inv = np.unique(F, return_inverse=True); me = bpy.data.meshes.new('Cabelo'); me.from_pydata(X[ids].tolist(), [], inv.reshape(-1, 3).tolist()); o = bpy.data.objects.new('Cabelo', me); bpy.context.scene.collection.objects.link(o)
bpy.context.view_layer.objects.active = o; md = o.modifiers.new('d', 'DECIMATE'); md.ratio = ALVO / len(F); bpy.ops.object.modifier_apply(modifier='d'); X = U.co(o); F = U.tris(o)[0]; diz('decimado', len(X), len(F), 'abertas', len(abertas(F, len(X)))); me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool))
# até onde a folha das costas dá a volta em cada altura, pela beirada que ela teria (as pontas de fora acabam antes): a53 reparte as cadeias de osso por esse ângulo
FZ = np.arange(.82, 1.23, .04); hf = np.interp(FZ, *HWN); FA = np.degrees(np.arctan2(hf, np.maximum(bil(D, hf, FZ, xd, zd) + FOLGA, np.interp(FZ, zd, yc) - ARCO * hf * hf)))
# e o que a53 precisa para pendurar as mechas: onde ficam, a meia largura da folha e, por dentro, até onde o cabelo pendurado chega perto das costas
np.savez(A.OUT + '/a52.npz', X=X, F=F, FZ=FZ, FA=FA, SD=SD, PONTA=PONTA, HWZ=np.array(HWN[0]), HWX=np.array(HWN[1]), xq=xd, zq=zd, YQ=np.maximum(D + FOLGA, yc[None] - ARCO * xd[:, None] ** 2), ARCO=ARCO); bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a52.blend', compress=True); diz('pronto')
