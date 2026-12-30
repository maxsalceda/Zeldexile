"""Traje do Jacarandá do Kaya (mago), peças do jogo: malha, pesos, UV e o que cada peça cobre. Desenho aprovado: Art/Kaya/jacaranda/proposta-1.png.
  blender -b --factory-startup -P Tools/Kaya/jacaranda/jac_modelo.py          -> Builds/kaya/jacaranda/<peça>.npz, saia.json e cabelo.npz
As ferramentas são as de Tools/Kaya/corticeira/cor_modelo.py (que por sua vez usa as da Anahí) e os panos, os de Tools/Anahi/jacaranda/jac_modelo.py.
O casaco comprido tem ossos próprios (Casaco<coluna>_<nó>): doze colunas, da beirada esquerda da abertura à direita, dando a volta por trás."""
import os
AQUI = os.path.dirname(os.path.abspath(__file__)); le_ = lambda p: open(AQUI + p, encoding='utf-8').read()
def troca(s, pares):
    for a, b in pares: assert a in s, 'a fonte mudou: ' + a; s = s.replace(a, b)
    return s
marca = '# ================================================================ '; KC = le_('/../corticeira/cor_modelo.py'); AJ = le_('/../../Anahi/jacaranda/jac_modelo.py')
corte = lambda s, a, b: s[s.index(a):s.index(b, s.index(a))]
AZ1, PASSO = 34., 292. / 11
exec(troca(KC[:KC.index('\n' + marca + 'PEITORAL')], [("A.OUT + '/corticeira'", "A.OUT + '/jacaranda'"), ('COL = [48, 74, 100, 130, 160, -160, -130, -100, -74]; NOS = [0., .11, .24, .39, .56, .76]', 'COL = [AZ1 + PASSO * i for i in range(12)]; NOS = [0., .10, .21, .33, .45, .57]'),
    ("encoding='utf-8').read()\ndef trecho", "encoding='utf-8').read().replace(\"'Saia%02d_%d'\", \"'Casaco%02d_%d'\")\ndef trecho")]))
exec(corte(AJ, "SW['forro']", marca + 'PEITORAL')); exec(le_('/campos.py'))
def arvore(V, fs): return BVHTree.FromPolygons(np.asarray(V).tolist(), np.asarray(fs).tolist())
def com(Wx, f):
    """roda f com outros pesos de pele: enfeite preso a um pano segue os pesos do pano"""
    global Wb
    g = Wb; Wb = Wx
    try: return f()
    finally: Wb = g
def tecido(campo, V, tag, W, avesso='forro', grossa=.0030, vivo=.0026, passo=.007, lisa=10, onde=None):
    """pano solto: recorte da pele levado para V, com avesso próprio e um vivo na beirada; não desce até a pele"""
    Fs, Us, mis, bord = recorte(campo); Q = mistura(V, mis); B = mistura(P, mis); Wq = mistura(W, mis); Nq = mistura(unit(media(normais(V, T), 3)), mis); u, inv = np.unique(Fs, return_inverse=True); f = inv.reshape(-1, 3); poe(Q[u], f, Us, Wq[u], Nq[u], .8, (tag, B[u]))
    poe(Q[u] - Nq[u] * grossa, f[:, ::-1], no(avesso, np.full(f.shape, .5), np.full(f.shape, .45)), Wq[u], -Nq[u], 0.)
    if onde is not None: d_ = mistura(np.asarray(onde, float), mis); bord = [(a, b) for a, b in bord if d_[a] > 0 and d_[b] > 0]          # vivo só nesta parte da beirada
    if vivo: [com(W, lambda: tubo(L, vivo, 'ouro', fe)) for L, fe in contorno_de(Q - Nq * grossa / 2, bord, passo, lisa)]
    return arvore(Q[u], f)
def estrela(p, f, r, sw='ouro', W=None, giro=0.):
    f = unit(np.array(f, float)); u = unit(np.array([0, 0, 1.]) - f * f[2]); l = np.cross(u, f); an = [giro + i * math.pi / 4 for i in range(8)]; V = np.array([p + f * r * .24] + [p + (r if i % 2 == 0 else r * .30) * (math.cos(a) * u + math.sin(a) * l) for i, a in enumerate(an)]); fs = np.array([(0, 1 + i, 1 + (i + 1) % 8) for i in range(8)])
    if np.cross(V[1] - V[0], V[2] - V[0]) @ f < 0: fs = fs[:, ::-1]
    X = V[fs].reshape(-1, 3); n_ = np.repeat(unit(np.cross(X[1::3] - X[0::3], X[2::3] - X[0::3])), 3, 0); fs = np.arange(24).reshape(-1, 3); poe(X, fs, no(sw, np.full((8, 3), .5), .40 + .55 * np.clip(n_[:, 2] * .5 + .5, 0, 1).reshape(8, 3)), np.repeat(pele_W([p]) if W is None else W, 24, 0), n_, 0.)
def em(arv, az, zz, d, c_=(0, .01)): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); h_ = arv.ray_cast(Vector(np.array([c_[0], c_[1], zz]) + r_ * .6), Vector(-r_)); n_ = np.array(h_[1]); return np.array(h_[0]) + n_ * d, n_

# ================================================================ PEITORAL: gibão aberto em V, mangas em sino, manto curto e gola alta
PECA = 'peitoral'; tr_ = (.5 - media(wb, 25)) * .16 + .018; gibao, lapela = campos_gibao(P, tr_, J['LeftArm'][0]); folga = .0078 + .0032 * ss(-.0012, .0012, lapela)
Wc = Wb.copy(); q = [i for i in ibr] + [IO['LeftShoulder'], IO['RightShoulder']]; k = 1 - .35 * ss(1.18, 1.24, z)[:, None] * ss(1.40, 1.32, z)[:, None] * ss(.150, .115, ax)[:, None]; tira = Wc[:, q] * (1 - k); Wc[:, q] *= k; Wc[:, IO['Spine2']] += tira.sum(1)
casca(gibao, folga, 'gibao', W=Wc)          # na cava não há vivo: com o braço erguido ele se embolava na axila
_, _, mis, bord = recorte(gibao); d_ = mistura(ax - .150, mis); bord = [(a, b) for a, b in bord if d_[a] < 0 and d_[b] < 0]; [tubo(L, .0025, 'ouro', fe) for L, fe in contorno_de(mistura(P + N * folga[:, None], mis), bord, .006, 8)]
risco(lapela, .0108, .0015, gibao - .0035)
def noV(x, zz, d): h_ = ARC.ray_cast(Vector((x, -.5, zz)), Vector((0, 1, 0))); return np.array(h_[0]) + np.array(h_[1]) * d
for i in range(4):
    zz = 1.118 - .031 * i; tubo(reamostra(np.array([noV(x, zz + .006 * math.cos(x * 40), .0112) for x in np.linspace(-.046, .046, 20)]), False, .006, 3), .0022); [esfera(noV(s * .046, zz - .0016, .0112), .0040, 'ouro', None, seg=8, an=6) for s in (-1, 1)]; estrela(noV(0, zz + .006, .0135), (0, -1, 0), .0115, 'gema')
L_ = np.array([noV(x, 1.398 - .046 * (1 - (x / .086) ** 2), .0040) for x in np.linspace(-.086, .086, 40)]); [esfera(p, .0032, 'ouro', None, seg=8, an=5) for p in reamostra(L_, False, .0105, 3)]
# mangas
fr_ = np.zeros(nP)
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    a_, b_ = J[L_ + 'Arm'], J[L_ + 'ForeArm']; d_ = unit(b_ - a_); e1 = unit(np.cross(d_, [0, 1., 0])); e2 = np.cross(d_, e1); q = P[:, 0] * s > 0; fr_[q] = np.cos(9 * np.arctan2((P[q] - a_) @ e2, (P[q] - a_) @ e1))
sino = ss(.50, 1.55, tb); lisa_b = media(P, 25); Nb_ = unit(media(normais(lisa_b, T), 6)); f_m = .0062 + .0040 * ss(.02, .22, tb) + .034 * sino ** 1.4 + .0045 * fr_ * ss(.2, .9, tb); f_m = np.maximum(f_m, ((P - lisa_b) * Nb_).sum(1) + .0050); VM = lisa_b + Nb_ * media(f_m, 2)[:, None]
esc_ = np.linalg.norm(J['LeftForeArm'] - J['LeftArm']); manga = np.minimum.reduce([(wb - .10) * .1, (tb + .20) * esc_, (1.55 - tb) * .23]); WM = media(Wb, 6).astype(np.float32); AMG = tecido(manga, VM, 'manga', WM, 'noite', onde=tb - 1.2)
risco_ = np.minimum(manga, (tb - 1.36) * .23); _, _, mis, bord = recorte((tb - 1.36) * .23); d_ = mistura(manga, mis); bord = [(a, b) for a, b in bord if d_[a] > 0 and d_[b] > 0]; Qm = mistura(VM + Nb_ * .0008, mis); [com(WM, lambda: tubo(L, .0019, 'ouro', fe)) for L, fe in contorno_de(Qm, bord, .007, 10)]
for s, L_ in ((1, 'Left'), (-1, 'Right')):                                          # luas e estrelas em relevo na barra da manga
    a_, b_ = J[L_ + 'ForeArm'], J[L_ + 'Hand']; d_ = unit(b_ - a_); e1 = unit(np.cross(d_, [0, 1., 0])); e2 = np.cross(d_, e1); c_ = a_ + (b_ - a_) * .455
    for i in range(10):
        r_ = math.cos(i * math.pi / 5) * e1 + math.sin(i * math.pi / 5) * e2; h_ = AMG.ray_cast(Vector(c_ + r_ * .25), Vector(-r_)); n_ = np.array(h_[1]); n_ = n_ if n_ @ r_ > 0 else -n_; p = np.array(h_[0]) + n_ * .0024
        com(WM, lambda: lua(p, n_, -d_, .0105, None, False) if i % 2 == 0 else estrela(p, n_, .0100))
COBERTO[PECA] |= (manga > 0) & (tb < 1.22)
# manto
costas_ = ss(-.03, .05, y); frente_ = 1 - costas_; barra_m = 1.298 + .050 * frente_ - .055 * np.exp(-(ax / .09) ** 2) * costas_; manto = np.minimum.reduce([z - barra_m, np.where(tb > -.2, (.34 - tb) * esc_, 1.), 1.485 - z, np.where(y < .03, ax - (.060 + .05 * ss(1.44, 1.33, z)), 1.)]); manto = np.where(z > 1.10, manto, -1.)
liso_m = media(P, 40); Nm_ = unit(media(normais(liso_m, T), 8)); f_t = np.maximum(.024 + .010 * ss(1.44, 1.32, z), ((P - liso_m) * Nm_).sum(1) + .020); VT = liso_m + Nm_ * media(f_t, 4)[:, None]
WT = media(Wb, 14).astype(np.float32); AM = tecido(manto, VT, 'manto', WT, 'pano', .0034, .0031)
_, _, mis, bord = recorte(manto - .030); Qm = mistura(VT + Nm_ * .0008, mis); [com(WT, lambda: tubo(L, .0014, 'ouro', fe)) for L, fe in contorno_de(Qm, bord, .007, 10)]
def noManto(f): return com(WT, f)
p, n_ = em(AM, 180, 1.372, .006); noManto(lambda: lua(p, n_, (0, 0, 1), .044))
for a_, zz, r_ in ((166, 1.418, .014), (194, 1.404, .010), (163, 1.350, .009), (197, 1.340, .013)): p, n_ = em(AM, a_, zz, .0015); noManto(lambda: estrela(p, n_, r_))
for s in (-1, 1): h_ = AM.ray_cast(Vector((s * .092, -.5, 1.398)), Vector((0, 1, 0))); p = np.array(h_[0]) + np.array(h_[1]) * .005; noManto(lambda: lua(p, (s * .25, -1, .3), (0, 0, 1), .018))
# gola
G = []
for h in np.linspace(0, 1, 8):
    lin_ = []
    for az in np.linspace(40, 320, 57):
        a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, J['Neck'][1], 1.462]); h_ = ARV.ray_cast(Vector(q + r_ * .35), Vector(-r_)); d = min((np.array(h_[0]) - q) @ r_ if h_[0] else .07, .085); lin_.append(np.r_[q + r_ * (d + .016 + .026 * h ** 1.4) + [0, 0, -.014 + h * (.072 - .022 * float(ss(78, 40, min(az, 360 - az))))], d])
    G.append(lin_)
G = np.array(G)[..., :3]
for _ in range(3): G[:, 1:-1] = .5 * G[:, 1:-1] + .25 * (G[:, :-2] + G[:, 2:])
pe_ = com(WT, lambda: pele_W(G[0])); r = np.zeros_like(pe_); r[:, IO['Neck']] = 1.; WG = np.concatenate([pe_ * (1 - .45 * h) + r * .45 * h for h in np.linspace(0, 1, 8)]); GW = KDTree(len(WG)); [GW.insert(p, i) for i, p in enumerate(G.reshape(-1, 3).tolist())]; GW.balance(); golaW = lambda Q: np.array([WG[GW.find(Vector(p))[1]] for p in np.asarray(Q, float).reshape(-1, 3)])
pano(G, 'gola', golaW, grossa=.0042, avesso='vinho', para=np.stack([G[..., 0], G[..., 1] - J['Neck'][1], 0 * G[..., 0]], -1), pos=G, partes=2); tubo(np.vstack([G[:, 0], G[-1, 1:-1], G[::-1, -1]]), .0024, W=golaW)

# ================================================================ CALÇA justa, casaco comprido aberto na frente, cintos, livro e frascos
PECA = 'calca'; CINT = .985; dentro_ = np.clip(-N[:, 0] * np.sign(P[:, 0]), 0, 1) * ss(.90, .80, z); solta = .0045 + .0060 * ss(.43, .56, z) * (1 - .6 * dentro_)
folga = solta + alisa * ss(.42, .52, z) * (1 - dentro_); z_v = z[np.abs(P[:, 0]) < .004].min(); longe = ss(.025, .080, np.hypot(P[:, 0], z - z_v)); folga = .0026 + (folga - .0026) * longe; casca(np.minimum.reduce([tronco * 1.6 + .012, 1.000 - z, z - .095]), folga, 'calca')
lisa_c = media(P, 60); Nc_ = unit(media(normais(lisa_c, T), 6)); fc = np.maximum(.0205, ((P - lisa_c) * Nc_).sum(1) + .017); VC = lisa_c + Nc_ * media(fc, 6)[:, None]; cinto = np.minimum.reduce([tronco * 1.6 + .012, 1.016 - z, z - .950]); Wh = rijo(1, Hips=1.); Wq_ = media(Wb, 10).astype(np.float32)
AC = tecido(cinto, VC, 'cinto', Wq_, 'noite', .012, .0024)
def alcance(az, zz): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, -.01, zz]); h_ = ARC.ray_cast(Vector(q + r_ * .5), Vector(-r_)); return (np.array(h_[0]) - q) @ r_ if h_[0] else 0.
gD = np.linspace(0, .60, 61); TR = np.maximum.accumulate(np.array([[alcance(a, CINT - d) for d in gD] for a in range(0, 360, 5)]), 1)
for _ in range(14): TR = .5 * TR + .25 * (np.roll(TR, 1, 0) + np.roll(TR, -1, 0)); TR[:, 1:-1] = .5 * TR[:, 1:-1] + .25 * (TR[:, :-2] + TR[:, 2:])
exec(troca(corte(AJ, 'def raio(', 'ABRE = '), [('0, .2999)', '0, .5999)')]))
ABRE = .036; NO = np.array([ponto(az, np.array(NOS), raio(az, NOS) + .0176 + ABRE * (np.array(NOS) / .24) ** 1.15) for az in COL])
exec(troca(corte(AJ, 'def saiaW(', 'def barra('), [('- AZ0) % 360', ') % 360'), ('CINT - Q[:, 2], 0, .30)', 'CINT - Q[:, 2], 0, .569)'), ('(a - 15) / 30, 0, 11)', '(a - AZ1) / PASSO, 0, 11)'), ("'Pregas00_0'", "'Casaco00_0'")]))
fundo_ = lambda a: .455 - .10 * (.5 - .5 * np.cos(np.radians(a))) - .012 * np.cos(np.radians(a * 7))
def aba_casaco(tag, desce, camada, abre, pregas, funda, fenda, m, k, vivo, dentro=False):
    az = np.linspace(0, 360, m); q = np.linspace(0, 1, k)[:, None]; u = az / 360; ab = fenda * (.42 + .58 * ss(.0, .9, q)); A_ = az + ab * (1 - 2 * u) * np.exp(-np.minimum(u, 1 - u) * 9); D = q * (CINT - fundo_(az) - desce); dente = np.abs(((u * pregas) % 1) * 2 - 1); dente = (ss(.12, .88, dente) - .5) * funda * ss(.02, .2, D)
    G = ponto(A_, D, raio(A_, D) + .008 + camada * .006 - .013 * (1 - ss(.016, .046, D)) + abre * (D / .24) ** 1.15 + dente); pos = np.stack([A_ * np.ones_like(D), q * np.ones(m), D], 2); para = np.stack([-np.sin(np.radians(A_)) * np.ones_like(D), np.cos(np.radians(A_)) * np.ones_like(D), 0 * D * A_], 2) if dentro else None; pano(G, tag, saiaW, avesso='pano', para=para, partes=3, pos=pos, lustre=1.0, grossa=.0032); tubo(np.vstack([G[2:, 0], G[-1, 1:-1], G[2:, -1][::-1]]), vivo, W=saiaW, lados=6); return G
SF = aba_casaco('casaco', 0., 1.6, .036, 15, .016, 46., 271, 40, .0030); aba_casaco('forro', .020, .4, .030, 15, .010, 41., 211, 34, .0017, True)
fs_ = np.array([t for i in range(39) for j in range(270) for t in ((i * 271 + j, i * 271 + j + 1, (i + 1) * 271 + j + 1), (i * 271 + j, (i + 1) * 271 + j + 1, (i + 1) * 271 + j))]); AS = arvore(SF.reshape(-1, 3), fs_)
def naAba(az, zz, d): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, -.01, zz]); h_ = AS.ray_cast(Vector(q + r_ * .8), Vector(-r_)); return np.array(h_[0]) + r_ * d, r_
p, n_ = em(AC, 0, .984, .007); lua(p, (0, -1, 0), (0, 0, 1), .030, Wh)
L = np.array([ponto(a, .040 + .020 * math.sin(math.radians(a - 60)), raio(a, .05) + .0335) for a in range(-180, 180, 5)]); tubo(reamostra(L, True, .009, 6), .0066, 'sola', True, 8, saiaW)                       # o segundo cinto, frouxo e torto
def caixa(c_, r_, w, h, t, sw, W):
    l = np.array([-r_[1], r_[0], 0]); u = np.array([0, 0, 1.])
    for n_, a, b, (A_, B_, C_) in ((r_, l, u, (t, w, h)), (-r_, l, u, (t, w, h)), (l, r_, u, (w, t, h)), (-l, r_, u, (w, t, h)), (u, l, r_, (h, w, t)), (-u, l, r_, (h, w, t))):
        V = np.array([c_ + n_ * A_ + a * B_ * i + b * C_ * j for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]); fs = np.array([(0, 1, 2), (0, 2, 3)]); fs = fs if np.cross(V[1] - V[0], V[2] - V[0]) @ n_ > 0 else fs[:, ::-1]; poe(V, fs, no(sw, np.full((2, 3), .5), np.full((2, 3), .30 + .35 * (n_[2] + 1))), np.repeat(W, 4, 0), np.repeat([n_], 4, 0), .6)
AZ_L = -66; b_, r_ = naAba(AZ_L, .868, .024); l_ = np.array([-r_[1], r_[0], 0]); Wl = saiaW([b_ + [0, 0, .045]]); caixa(b_, r_, .046, .062, .016, 'pano', Wl); caixa(b_ + l_ * .003, r_, .046, .058, .0115, 'marfim', Wl); lua(b_ + r_ * .0185, r_, (0, 0, 1), .020, Wl)
for s, t_ in ((1, 1), (-1, 1), (1, -1), (-1, -1)): esfera(b_ + l_ * .043 * s + r_ * .0165 + [0, 0, .058 * t_], .0052, 'ouro', Wl, seg=8, an=6)
for e in (-.027, .027): q = b_ + l_ * e; tubo(bezier([q + r_ * .0175 + [0, 0, -.064], q + r_ * .0215 + [0, 0, .02], q + r_ * .022 + [0, 0, .062], q - r_ * .006 + [0, 0, .088]], 12), .0040, 'sola', W=Wl)
for i, (az, zz, r0_) in enumerate(((44, .890, .0165), (58, .876, .0145))):
    p, r_ = naAba(az, zz, .021); Wl = saiaW([p + [0, 0, .04]]); esfera(p, r0_, 'gema', Wl, (1, 1, 1.25), 16, 12); tubo(np.array([p + [0, 0, r0_ * 1.05], p + [0, 0, r0_ * 1.05 + .012]]), .0056, 'ouro', W=Wl, lados=8); q = ponto(az, .046 + .020 * math.sin(math.radians(az - 60)), raio(az, .05) + .037); tubo(bezier([p + [0, 0, r0_ + .012], p + [0, 0, r0_ + .022], q - [0, 0, .012], q], 8), .0016, W=Wl, lados=5)

# ================================================================ BOTAS altas de dobra roxa, com duas correias de fivela em lua
PECA = 'botas'; fr = ss(.03, -.05, y); bt = .425 + .030 * fr; dobra = np.minimum(bt - z, z - .378 - .030 * fr); FAIXAS = (.193, .300); tira_ = np.maximum.reduce([.0120 - np.abs(z - q) for q in FAIXAS]); folga = .0085 + .0035 * ss(-.0015, .0015, dobra) + .0030 * ss(-.0012, .0012, tira_)
casca(np.minimum(bt - z, z - .088), folga, 'bota', vivo=.0027, alto=True); risco(z - .378 - .030 * fr, folga, .0019); [risco(z - q - s * .0120, .0115, .0014) for q in FAIXAS for s in (-1, 1)]
exec(corte(KC, 'exec(trecho("q = [i for i, s in enumerate(OSSOS)', "for s, L_ in ((1, 'Left'), (-1, 'Right')):\n    kx = (J['LeftLeg'][0]"))
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    for q in FAIXAS: h_ = ARV.ray_cast(Vector((s * .4, J[L_ + 'Leg'][1] + .010, q)), Vector((-s, 0, 0))); lua(np.array(h_[0]) + [s * .0165, 0, 0], (s, 0, 0), (0, 0, 1), .0150, rijo(1, **{L_ + 'Leg': 1.}))
casca(np.minimum(.128 - z, z - .098), .0135, 'tornozelo', vivo=.0022)

# ================================================================ LUVAS sem dedos, com punho roxo
PECA = 'luvas'; mao = wb - .5; b1 = np.minimum(tb - 1.76, 1.95 - tb); folga = .0028 + .0040 * ss(-.006, .006, b1); casca(np.minimum.reduce([mao * .1, (tb - 1.18) * .2, (2.36 - tb) * .2]), folga, 'luva', vivo=.0018); [risco(tb - t_, .0060, .0018, mao) for t_ in (1.76, 1.95)]

# ================================================================ CHAPÉU de mago: aba larga e pesada, copa amassada que cai para trás
PECA = 'chapeu'; Wk = rijo(1, Head=1.); XH = U.co(O['Kaya_Cabelo']); BASE = 1.700; anel_ = XH[np.abs(XH[:, 2] - BASE) < .02]; cx = 0.; cy = float((anel_[:, 1].min() + anel_[:, 1].max()) / 2); rx, ry = float(np.percentile(np.abs(anel_[:, 0]), 92)) + .004, float((np.percentile(anel_[:, 1], 96) - np.percentile(anel_[:, 1], 4)) / 2) + .008
INC = math.radians(-11); m = 96; a = np.linspace(0, 2 * np.pi, m, endpoint=False); exec(corte(AJ, 'def assenta(', 'G = []; ps_ = []'))
G = []; ps_ = []
for f_ in np.linspace(0, 1, 20): w = .178 * f_; G.append(np.stack([cx + (rx + w) * np.sin(a), cy - (ry + w) * np.cos(a), BASE + .048 * f_ * (1 - f_) - .016 * f_ ** 2 + f_ ** 2 * (.022 * np.sin(2 * a + .9) + .008 * np.sin(3 * a))], 1)); ps_.append(np.stack([a, np.full(m, f_), 0 * a], 1))
AB_ = assenta(np.stack(G)); pano(AB_, 'aba', Wk, True, grossa=.0036, para=(0, 0, 1), pos=np.stack(ps_), partes=2); tubo(AB_[-1], .0034, 'ouro', True, W=Wk)
eixo = bezier([(0, 0, 0), (0, -.005, .17), (-.020, .055, .285), (-.095, .200, .255)], 56); de = unit(np.gradient(eixo, axis=0)); G = []; ps_ = []
for i, t in enumerate(np.linspace(0, 1, 56)):
    d_ = de[i]; lx = unit(np.array([1., 0, 0]) - d_ * d_[0]); ly = np.cross(d_, lx); f_ = (1 - t) ** .86 * (1 + .10 * math.sin(math.pi * min(t * 1.6, 1))) + .02; am = .0055 * math.sin(t * 19) * float(ss(.25, .5, t) * (1 - ss(.85, 1, t)))
    G.append(np.array([cx, cy, BASE]) + eixo[i] + lx * ((rx * f_ + am) * np.sin(a))[:, None] - ly * ((ry * f_ + am) * np.cos(a))[:, None]); ps_.append(np.stack([a, np.full(m, t), 0 * a], 1))
G = assenta(np.stack(G)); eixo = G.mean(1); pano(G, 'copa', Wk, True, grossa=.003, pos=np.stack(ps_), partes=2); esfera(eixo[-1], .0085, 'gema', Wk); fx = np.stack([G[i] + unit(G[i] - eixo[i]) * .0036 for i in range(1, 12)]); pano(fx, 'fita', Wk, True, grossa=.002, pos=np.stack(ps_)[1:12], partes=2); [tubo(L, .0021, 'ouro', True, W=Wk) for L in (fx[0], fx[-1])]
def lado_(graus, i, d): j = int(round(graus / 360 * m)) % m; r_ = unit(G[i][j] - eixo[i]); return G[i][j] + r_ * d, r_
p, r_ = lado_(-14, 6, .010); lua(p, r_, (0, 0, 1), .025, Wk); p, r_ = lado_(58, 6, .012); flor(p, r_ + [0, 0, .2], (0, .2, 1), .034, Wk)
for gr, t_ in ((24, .016), (-52, .012)): p, r_ = lado_(gr, 6, .0055); estrela(p, r_, t_, W=Wk)
# o cabelo assentado: cabe dentro da copa; é outra versão da malha dele, usada só com o chapéu
q = XH - [cx, cy, BASE]; yl = q[:, 1] * math.cos(-INC) - q[:, 2] * math.sin(-INC); zl = q[:, 1] * math.sin(-INC) + q[:, 2] * math.cos(-INC); raio_ = np.hypot(q[:, 0] / rx, yl / ry); f_ = ss(-.035, .005, zl); enc = np.where(raio_ > .93, .93 / np.maximum(raio_, 1e-6), 1.) * f_ + (1 - f_); zl2 = np.where(zl > 0, .060 * np.tanh(zl / .060), zl)
XC = assenta(np.stack([cx + q[:, 0] * enc, cy + yl * enc, BASE + zl2], 1)); np.savez(SAI + '/cabelo.npz', X=XC, preso=ss(-.050, -.010, zl)); print('[cor] cabelo: assentou até %.0f mm' % (np.linalg.norm(XC - XH, axis=1).max() * 1000))

fim = corte(KC, "exec(trecho('" + marca + 'junta', '\n') if '\n' in KC[KC.index("exec(trecho('" + marca + 'junta'):] else KC[KC.index("exec(trecho('" + marca + 'junta'):]
exec(troca(fim, [("('anahi_rig.json', 'kaya_rig.json')", "('anahi_rig.json', 'kaya_rig.json'), (\"'luvas', 'diadema')\", \"'luvas', 'chapeu')\")")]))
