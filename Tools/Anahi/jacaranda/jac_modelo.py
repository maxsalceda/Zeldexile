"""Traje do Jacarandá da Anahí (bruxa), peças do jogo: malha, pesos, UV e o que cada peça cobre. Desenho aprovado: Art/Anahi/jacaranda/proposta-1.png.
  blender -b --factory-startup -P Tools/Anahi/jacaranda/jac_modelo.py          -> Builds/anahi/jacaranda/<peça>.npz, saia.json e botas.json
As ferramentas (casca, tubo, flor, empacota...) são as de Tools/Anahi/corticeira/cor_modelo.py: quem mudar aquelas refaz também este traje.
A saia tem ossos próprios (Pregas<coluna>_<nó>): doze colunas de uma beirada da fenda à outra. O salto alto nasce na malha: os ossos do pé ficam
como estão, a bota desce abaixo do chão e o jogo ergue o corpo pela sola ("sola", no .json)."""
import os
AQUI = os.path.dirname(os.path.abspath(__file__)); fonte = open(AQUI + '/../corticeira/cor_modelo.py', encoding='utf-8').read()
marca = '# ================================================================ '; antes = fonte[:fonte.index(marca + 'PEITORAL')]; depois = fonte[fonte.index(marca + 'junta'):]
def troca(s, pares):
    for a, b in pares: assert a in s, 'cor_modelo.py mudou: ' + a; s = s.replace(a, b)
    return s
antes = troca(antes, [("A.OUT + '/corticeira'", "A.OUT + '/jacaranda'"), ("COL = [0, 38, 68, 100, 140, 180, -140, -100, -68, -38]; NOS = [0., .10, .22, .35, .49, .64]", "AZ0 = 66.; COL = [AZ0 + 15 + 30 * i for i in range(12)]; NOS = [0., .08, .165, .26]"), ("'Saia%02d_%d'", "'Pregas%02d_%d'")])
exec(antes); SW['forro'] = SW['marfim']
DENS = math.sqrt(np.abs(np.cross(TUV[:, 1] - TUV[:, 0], TUV[:, 2] - TUV[:, 0])).sum() / np.linalg.norm(np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]), axis=1).sum())      # UV por metro da pele
nPANO = 0
def pano(G, tag, W, fecha=False, grossa=.0026, avesso='pano', para=None, pos=None, partes=1, alfa=.6, lustre=1.):
    """grade (linhas, colunas, 3) virada em pano de dois lados: o direito é pintado por lugar (tag), o avesso tem uma cor só (avesso)"""
    global nPANO
    a, b = G.shape[:2]; du = np.roll(G, -1, 1) - np.roll(G, 1, 1) if fecha else np.gradient(G, axis=1); Nv = unit(np.cross(np.gradient(G, axis=0), du)); lado = np.broadcast_to(np.array(para, float), G.shape) if para is not None else G - G.mean(1, keepdims=True)
    if (Nv * lado).sum() < 0: Nv = -Nv
    pos = G if pos is None else pos; Vf, Vt, Nf = (G + Nv * grossa / 2).reshape(-1, 3), (G - Nv * grossa / 2).reshape(-1, 3), Nv.reshape(-1, 3); nb = b if fecha else b - 1
    larg = np.linalg.norm(np.roll(G, -1, 1) - G, axis=2)[:, :nb].mean(0); us = np.r_[0, np.cumsum(larg)] * DENS * lustre; vs = np.r_[0, np.cumsum(np.linalg.norm(np.diff(G, axis=0), axis=2).mean(1))] * DENS * lustre; fs = []; uv_ = []
    for i in range(a - 1):
        for j in range(nb):
            j2 = (j + 1) % b; q = (i * b + j, i * b + j2, (i + 1) * b + j2, (i + 1) * b + j); o = 20. * (nPANO + (j * partes) // nb); c = ((us[j] + o, vs[i]), (us[j + 1] + o, vs[i]), (us[j + 1] + o, vs[i + 1]), (us[j] + o, vs[i + 1])); fs += [(q[0], q[1], q[2]), (q[0], q[2], q[3])]; uv_ += [(c[0], c[1], c[2]), (c[0], c[2], c[3])]
    nPANO += partes; fs = np.array(fs); uv_ = np.array(uv_)
    if (np.cross(Vf[fs[:, 1]] - Vf[fs[:, 0]], Vf[fs[:, 2]] - Vf[fs[:, 0]]) * Nf[fs[:, 0]]).sum() < 0: fs = fs[:, ::-1]; uv_ = uv_[:, ::-1]
    if not tag: uv_ = no(avesso, np.full(fs.shape, .5), np.linspace(1, 0, a)[fs // b])                                                     # sem pintura própria: a cor do avesso
    Wm = W(G.reshape(-1, 3)) if callable(W) else np.repeat(W, a * b, 0); poe(Vf, fs, uv_, Wm, Nf, alfa, (tag, pos.reshape(-1, 3))); t = np.repeat(np.linspace(1, 0, a), b); UV = no(avesso, np.full(a * b, .5), t); poe(Vt, fs[:, ::-1], UV[fs[:, ::-1]], Wm, -Nf, 0.)
def lua(c_, frente, cima, r, W=None, gema_=True):
    f = unit(np.array(frente, float)); u = np.array(cima, float); u = unit(u - f * (u @ f)); l = np.cross(u, f); a = np.linspace(math.radians(40), math.radians(320), 22); W = pele_W([c_]) if W is None else W
    tubo(np.array([c_ + r * (math.cos(t) * l + math.sin(t) * u) for t in a]), r * .30 * np.maximum(np.sin(np.linspace(.06, math.pi - .06, 22)), .03) ** .8, W=W, lados=8)
    if gema_: esfera(c_ + l * r * .25 + f * r * .15, r * .34, 'gema', W, seg=10, an=6)

# ================================================================ PEITORAL: corpete, gargantilha e mangas caídas
PECA = 'peitoral'; atras = ss(.0, .05, y); meio = np.exp(-(ax / .05) ** 2) * (y < 0)
topo = 1.232 + .020 * np.exp(-((ax - .078) / .042) ** 2) - .034 * np.exp(-(ax / .030) ** 2) - .022 * atras; baixo = 1.012 - .040 * meio                # topo igual ao da Corticeira: usa a mesma pele sem o top
Wc = Wb.copy(); q = [i for i in ibr] + [IO['LeftShoulder'], IO['RightShoulder']]; k = 1 - .45 * ss(1.16, 1.21, z)[:, None]; tira = Wc[:, q] * (1 - k); Wc[:, q] *= k; Wc[:, IO['Spine2']] += tira.sum(1)
folga = .0026 + .0036 * ss(-.0015, .0015, z - baixo); casca(np.minimum.reduce([tronco, z - .955, topo - z]), folga, 'peitoral', vivo=.0027, W=Wc, lisa=8); risco(z - baixo, .0062, .0024, tronco)
painel = np.minimum.reduce([topo - .016 - z, z - baixo - .010, .014 + .040 * ss(1.075, 1.20, z) - ax, -y - .01]); risco(painel, folga, .0014)
for i in range(5):
    zz = 1.045 + .027 * i; l_ = .010 + .040 * float(ss(1.075, 1.20, zz))
    for s in (-1, 1): tubo(np.array([pele_em(s * l_ * (1 - 2 * f_), zz + .020 * f_, .0085 + .0011 * s) for f_ in np.linspace(0, 1, 9)]), .0017, lados=5)
g_ = z - (1.368 + (y + .02) * .25); casca(np.minimum(tronco + .002, .0075 - np.abs(g_)), .0030, 'gola', vivo=.0015, cobre=False)
lua(pele_em(0, 1.345, .007), (0, -1, .1), (0, 0, 1), .0105); flor(pele_em(0, 1.196, .012), (0, -1, .1), (0, 0, 1), .021)
fr_ = np.zeros(nP)
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    a_, b_ = J[L_ + 'Arm'], J[L_ + 'ForeArm']; d_ = unit(b_ - a_); e1 = unit(np.cross(d_, [0, 1., 0])); e2 = np.cross(d_, e1); q = P[:, 0] * s > 0; fr_[q] = np.cos(13 * np.arctan2((P[q] - a_) @ e2, (P[q] - a_) @ e1))
u_ = np.clip((tb - .17) / .33, 0, 1); cheio = np.sin(np.pi * u_ ** 1.25) ** .75; br = (wb - .30) * .1; esc = .235; Wm = Wb.copy()                                      # a manga é só do braço: com o peso do tronco e do ombro que a axila tem, rasgava com o braço erguido
for L_ in ('Left', 'Right'):
    dono = [i for i, s in enumerate(OSSOS) if s.startswith(L_ + 'Arm') or s.startswith(L_ + 'ForeArm')]; fica = Wm[:, dono].sum(1); q = (P[:, 0] > 0) == (L_ == 'Left'); q &= wb > .25; falta = 1 - fica[q]; k = Wm[np.ix_(q, dono)]; Wm[q] = 0; Wm[np.ix_(q, dono)] = k; Wm[q, IO[L_ + 'Arm']] += falta
casca(np.minimum.reduce([br, (tb - .17) * esc, (.50 - tb) * esc]), .0050 + cheio * (.0145 + .0030 * fr_), 'manga', W=Wm, cobre=False); COBERTO[PECA] |= (br > 0) & (tb > .30) & (tb < .45)    # perto da axila a pele fica: com o braço erguido abria um buraco
Wguarda = Wb; Wb = Wm
for a_ in (.17, .50): casca(np.minimum.reduce([br, (tb - a_ + .025) * esc, (a_ + .025 - tb) * esc]), .0066, 'punho', vivo=.0017, W=Wm, cobre=False)
Wb = Wguarda

# ================================================================ SAIA curta com fenda, calção justo, cinto e meias
PECA = 'calca'; CINT = .968
casca(np.minimum.reduce([tronco, .955 - z, z - (.772 + .9 * np.maximum(ax - .05, 0))]), .0024, 'calcao')
cinto = np.minimum(.990 - z, z - .952); casca(np.minimum(tronco, cinto), .0195, 'cinto', vivo=.0026)
casca(np.minimum(.676 - z, z - .092), .0024 + .0016 * ss(.650, .653, z), 'meia')
for s_ in (1, -1):                                                                                                  # o babado da barra: sobe da fita e se abre em ondas
    m_ = 157; az_ = np.linspace(0, 2 * np.pi, m_)[:-1]; u_ = np.stack([np.sin(az_) * s_, -np.cos(az_), 0 * az_], 1); G_ = []; ps_ = []
    def coxa(zz): c_ = np.array([s_ * .0915, -.008, zz]); hs = [ARV.ray_cast(Vector(c_), Vector(u))[0] for u in u_]; return np.array([np.array(h_) if h_ else c_ + u * .07 for h_, u in zip(hs, u_)])
    junto = ss(.1, .9, -u_[:, 0] * s_)                                                                                  # entre as coxas não há lugar para onda larga
    for f_ in np.linspace(0, 1, 9):
        onda = np.cos(az_ * 24 + .6 * np.sin(az_ * 3)) * .0062 * ss(.0, .8, f_); G_.append(coxa(.6765 + .010 * f_) + [0, 0, .018 * f_] + u_ * ((.0056 + .0120 * f_ ** 1.2 + onda) * (1 - .62 * junto))[:, None]); ps_.append(np.stack([az_, np.full(m_ - 1, f_), 0 * az_], 1))
    pele_ = [pele_W([p])[0] for p in coxa(.678)]; Wg = lambda Q, pele_=np.array(pele_): np.tile(pele_, (len(Q) // len(pele_), 1))
    pano(np.stack(G_), 'babado', Wg, True, grossa=.0018, avesso='pano', pos=np.stack(ps_), partes=2); tubo(G_[-1], .0012, 'ouro', True, W=np.array(pele_), lados=5); tubo(G_[0] + u_ * .0010, .0026, 'vinho' if 'vinho' in SW else 'pano', True, W=np.array(pele_), lados=6)
def alcance(az, zz): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, -.01, zz]); h_ = ARC.ray_cast(Vector(q + r_ * .5), Vector(-r_)); return (np.array(h_[0]) - q) @ r_ if h_[0] else 0.
gD = np.linspace(0, .30, 31); TR = np.maximum.accumulate(np.array([[alcance(a, CINT - d) for d in gD] for a in range(0, 360, 5)]), 1)
for _ in range(10): TR = .5 * TR + .25 * (np.roll(TR, 1, 0) + np.roll(TR, -1, 0)); TR[:, 1:-1] = .5 * TR[:, 1:-1] + .25 * (TR[:, :-2] + TR[:, 2:])
def raio(az, D):
    a, d = np.broadcast_arrays(np.asarray(az, float) % 360 / 5, np.clip(np.asarray(D, float), 0, .2999) * 100); i = np.floor(a).astype(int); f = a - i; j = np.floor(d).astype(int); h_ = d - j; i2 = (i + 1) % 72; i = i % 72; g = lambda i, j: TR[i, j]
    return (g(i, j) * (1 - h_) + g(i, j + 1) * h_) * (1 - f) + (g(i2, j) * (1 - h_) + g(i2, j + 1) * h_) * f
def ponto(az, D, r): a = np.radians(az); return np.stack(np.broadcast_arrays(np.sin(a) * r, -.01 - np.cos(a) * r, CINT - np.asarray(D, float)), -1)
ABRE = .055; NO = np.array([ponto(az, np.array(NOS), raio(az, NOS) + .010 + ABRE * (np.array(NOS) / .24) ** 1.15) for az in COL])
def saiaW(Q):
    """entre as duas colunas vizinhas, em volta, e entre as duas juntas vizinhas, para baixo; a fenda não liga a primeira à última"""
    Q = np.asarray(Q, float).reshape(-1, 3); a = (np.degrees(np.arctan2(Q[:, 0], -(Q[:, 1] + .01))) - AZ0) % 360; D = np.clip(CINT - Q[:, 2], 0, .30); W = np.zeros((len(Q), len(OSSOS)), np.float32); c = np.clip((a - 15) / 30, 0, 11); k0 = np.minimum(np.floor(c).astype(int), 10); g = ss(.05, .95, c - k0); pr_ = ss(.03, .0, D); r_ = np.arange(len(Q))
    j = np.clip(np.searchsorted(NOS, D, 'right') - 1, 0, len(NOS) - 2); q = (D - np.array(NOS)[j]) / np.diff(NOS)[j]; viz = np.where(q < .4, np.maximum(j - 1, 0), np.where(q > .6, np.minimum(j + 1, len(NOS) - 2), j)); gj = np.where(q < .4, .5 * (1 - q / .4), np.where(q > .6, .5 * (q - .6) / .4, 0)); gj = np.where(viz == j, 0, gj); i0 = IO['Pregas00_0']; nj = len(NOS) - 1
    for cc, wc in ((k0, 1 - g), (k0 + 1, g)):
        for jj, wj in ((j, 1 - gj), (viz, gj)): np.add.at(W, (r_, i0 + cc * nj + jj), wc * wj * (1 - pr_))
    W[:, IO['Hips']] += pr_; return W
def barra(a): return .742 - .030 * np.exp(-((a - 114) / 80) ** 2) + .012 * (np.exp(-(a / 22) ** 2) + np.exp(-((a - 360) / 22) ** 2))
def saia(tag, desce, camada, abre, pregas, funda, fenda, m, k, avesso):
    az = np.linspace(0, 360, m); q = np.linspace(0, 1, k)[:, None]; u = az / 360; ab = fenda * ss(.40, 1.05, q) ** .9; A_ = AZ0 + az + ab * (1 - 2 * u) * np.exp(-np.minimum(u, 1 - u) * 9); D = q * (CINT - barra(az) + desce)
    dente = np.abs(((u * pregas) % 1) * 2 - 1); dente = (ss(.12, .88, dente) - .5) * funda * ss(.02, .2, D); G = ponto(A_, D, raio(A_, D) + .008 + camada * .006 - .013 * (1 - ss(.016, .046, D)) + abre * (D / .24) ** 1.15 + dente)
    pos = np.stack([np.broadcast_to(u, D.shape) * pregas, q * np.ones(m), D], 2); pano(G, tag, saiaW, avesso=avesso, partes=3, pos=pos, lustre=1.15); L = np.vstack([G[2:, 0], G[-1, 1:-1], G[2:, -1][::-1]]); tubo(L, .0026 if tag == 'saia' else .0018, W=saiaW, lados=5); return G
SF = saia('saia', 0., 1.4, .060, 22, .013, 20., 243, 24, 'forro'); saia('forro', .016, 0., .050, 30, .008, 15., 211, 20, 'forro')
Wh = rijo(1, Hips=1.)
def rente(az, zz, d): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); return np.array([0, -.01, zz]) + r_ * (alcance(az, zz) + d), r_
p, r_ = rente(0, .971, .024); lua(p, r_, (0, 0, 1), .025, Wh); p, r_ = rente(AZ0, .962, .029); flor(p, r_ + [0, 0, .15], (0, 0, 1), .034, Wh)
for i, f_ in enumerate((.040, .068)):
    az = np.linspace(-86, -10, 30); D = .018 + f_ * np.sin(np.pi * (az + 86) / 78); L = ponto(az, D, raio(az, D) + .0235 + .006 * i + .060 * (D / .24) ** 1.15); [esfera(p, .0031, 'ouro', saiaW, seg=8, an=5) for p in reamostra(L, False, .0095, 3)]

# ================================================================ SANDÁLIAS de salto alto (a peça se chama 'botas'), com o pé dentro da meia
PECA = 'botas'; q = [i for i, s in enumerate(OSSOS) if 'Toe' in s and 'ToeBase' not in s]; Wt = Wb.copy()
for i in q: Wt[:, IO['LeftToeBase' if OSSOS[i].startswith('Left') else 'RightToeBase']] += Wt[:, i]; Wt[:, i] = 0
TOPO = .146; COBERTO['botas'] = z < .122; SALTO = .072; TX, TY, TZ = J['LeftFoot']; BY, BZ = -.112, .012; ANG = math.asin(SALTO / (TY + .02 - BY) * .80)
def arqueia(V):
    """o pé gira no tornozelo e volta a deitar na raiz dos dedos"""
    V = np.array(V, float); a = ANG * (1 - ss(.075, .150, V[:, 2])); c_, s_ = np.cos(a), np.sin(a); Y = TY + (V[:, 1] - TY) * c_ - (V[:, 2] - TZ) * s_; Z = TZ + (V[:, 2] - TZ) * c_ + (V[:, 1] - TY) * s_
    by = TY + (BY - TY) * math.cos(ANG) - (BZ - TZ) * math.sin(ANG); bz = TZ + (BZ - TZ) * math.cos(ANG) + (BY - TY) * math.sin(ANG); b = -ANG * (1 - ss(BY - .012, BY + .022, V[:, 1])); return np.stack([V[:, 0], by + (Y - by) * np.cos(b) - (Z - bz) * np.sin(b), bz + (Z - bz) * np.cos(b) + (Y - by) * np.sin(b)], 1)
CHAO = float(arqueia(np.array([[TX, BY - .03, .0]]))[0, 2]) - .012
def bota():
    sel = (P[T][:, :, 0] > 0).all(1) & (z[T] < TOPO).all(1); u, inv = np.unique(T[sel], return_inverse=True); V = P[u] + N[u] * (.0014 + .0024 * ss(-.75, -.1, N[u][:, 2]))[:, None]; f_ = ss(BY, BY - .09, V[:, 1]); V[:, 0] = TX + .012 + (V[:, 0] - TX - .012) * (1 - .20 * f_ ** 1.3); V[:, 1] -= .004 * f_
    me2 = bpy.data.meshes.new('bota'); me2.from_pydata(V.tolist(), [], inv.reshape(-1, 3).tolist()); o = bpy.data.objects.new('bota', me2); bpy.context.scene.collection.objects.link(o); bm = bmesh.new(); bm.from_mesh(me2); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(me2); bm.free()
    for nome, tipo, at in (('r', 'REMESH', dict(mode='VOXEL', voxel_size=.0034, use_smooth_shade=True)), ('s', 'SMOOTH', dict(factor=.5, iterations=24)), ('t', 'TRIANGULATE', {})): k = o.modifiers.new(nome, tipo); [setattr(k, a, b) for a, b in at.items()]
    ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); q = ev.to_mesh(); V = np.array([v.co[:] for v in q.vertices]); fs = np.array([p.vertices[:] for p in q.polygons]); ev.to_mesh_clear(); bpy.data.objects.remove(o); n_ = unit(np.cross(V[fs[:, 1]] - V[fs[:, 0]], V[fs[:, 2]] - V[fs[:, 0]])); tampa = (V[fs][:, :, 2].min(1) > TOPO - .012) & (n_[:, 2] > .6); fs = fs[~tampa]; u, inv = np.unique(fs, return_inverse=True); return V[u], inv.reshape(-1, 3)
def anda_W(Q0, s):
    """pesos do pé pelo lugar antes do salto: sola e bico são rijos, o cano segue a perna; Q0 do lado esquerdo"""
    global Wb
    Q0 = np.asarray(Q0, float); L_ = 'Left' if s > 0 else 'Right'; guarda = Wb; Wb = Wt; W = pele_W(Q0 * [s, 1, 1]); Wb = guarda; g = ss(.085, .045, Q0[:, 2])[:, None]; t = ss(BY + .026, BY - .026, Q0[:, 1]); r = np.zeros_like(W); r[:, IO[L_ + 'ToeBase']] = t; r[:, IO[L_ + 'Foot']] = 1 - t; return W * (1 - g) + r * g
V0, F0 = bota(); V1 = arqueia(V0); TOPO = float(V1[:, 2].max()) - .005; print('[cor] meia do pé até %.3f' % TOPO); ps = np.zeros(len(V1)); nn = np.zeros((len(V1), 3))                       # o giro puxa o cano para dentro do calcanhar: a meia o furava
for i, p in enumerate(V1.tolist()):
    if p[2] > .070: h_ = ARV.find_nearest(Vector(p)); nn[i] = h_[1]; ps[i] = max(0., .0034 - (Vector(p) - h_[0]) @ h_[1]) * float(ss(.070, .090, p[2]))
Eb = np.unique(np.sort(np.concatenate([F0[:, [0, 1]], F0[:, [1, 2]], F0[:, [2, 0]]]), 1), axis=0); gb = np.maximum(np.bincount(Eb.ravel(), minlength=len(V1)), 1); viz_ = lambda q: (np.bincount(Eb[:, 0], q[Eb[:, 1]], len(V1)) + np.bincount(Eb[:, 1], q[Eb[:, 0]], len(V1))) / gb; bruto = ps.copy()
for _ in range(12): ps = np.maximum(bruto, viz_(ps))
nn = unit(np.stack([viz_(nn[:, j]) + nn[:, j] for j in range(3)], 1)); V1 = V1 + nn * ps[:, None]; print('[cor] cano: afastado até %.1f mm da perna' % (ps.max() * 1000))
KB = KDTree(len(V1)); [KB.insert(p, i) for i, p in enumerate(V1.tolist())]; KB.balance()
Y_ = V0[V0[:, 2] < .030]; H = np.array([Y_[i, :2] for i in convex_hull_2d([Vector(p) for p in Y_[:, :2]])]); fr = H[:, 1] < -.05; H = H.mean(0) + (H - H.mean(0)) * np.stack([np.where(fr, .975, .95), np.where(fr, .985, .955)], 1); ys = np.linspace(H[:, 1].min() + .001, H[:, 1].max() - .001, 40); R_ = []
for yy in ys:
    xs = [a_[0] + (b_[0] - a_[0]) * (yy - a_[1]) / (b_[1] - a_[1]) for a_, b_ in zip(H, np.roll(H, -1, 0)) if (a_[1] - yy) * (b_[1] - yy) <= 0 and a_[1] != b_[1]]; R_.append((min(xs), max(xs)))
R_ = np.array(R_); arco = ss(-.10, -.045, ys) * (1 - ss(-.02, .02, ys)); mx = R_.mean(1); R_ = mx[:, None] + (R_ - mx[:, None]) * (1 - .30 * arco)[:, None]
BASE_S = np.stack([R_[:, :1] + (R_[:, 1:] - R_[:, :1]) * np.linspace(0, 1, 7), ys[:, None] * np.ones(7), np.full((40, 7), -.001)], 2)
for s in (1, -1):
    esp = np.array([s, 1, 1]); L_ = 'Left' if s > 0 else 'Right'; V = V1 * esp; fs = F0 if s > 0 else F0[:, ::-1]; WV = anda_W(V0, s); fn = np.cross(V[fs[:, 1]] - V[fs[:, 0]], V[fs[:, 2]] - V[fs[:, 0]]); Nf = unit(np.stack([np.bincount(fs.ravel(), np.repeat(fn[:, j], 3), len(V)) for j in range(3)], 1)); AB = BVHTree.FromPolygons(V.tolist(), fs.tolist())
    fora = (Nf[fs].mean(1)[:, 0] * s > 0).astype(int); lin = 0 if s > 0 else 1; U_ = np.stack([.268 + .366 * fora[:, None] + (V0[fs][:, :, 1] + .255) * .98, .008 + .49 * lin + (V0[fs][:, :, 2] + .006) * 1.45], 2); assert U_[..., 0].min() > .262 and U_[..., 0].max() < .999 and U_[..., 1].max() < .999, (U_.min((0, 1)), U_.max((0, 1)))
    poe(V, fs, U_ - 10, WV, Nf, 1., ('bota', V0)); perto = lambda Q, s=s, WV=WV: np.array([WV[KB.find(Vector(np.asarray(p) * [s, 1, 1]))[1]] for p in np.asarray(Q)])
    B0 = BASE_S.reshape(-1, 3); S_ = arqueia(B0).reshape(40, 7, 3); WS = anda_W(B0, s); Sg = S_ * esp; n_ = np.array([0, 0, 1.]); cima = (Sg + [0, 0, .003]).reshape(-1, 3); fundo = (Sg - [0, 0, .0035]).reshape(-1, 3); fs = np.array([t for i in range(39) for j in range(6) for t in (((i * 7 + j), (i + 1) * 7 + j, (i + 1) * 7 + j + 1), (i * 7 + j, (i + 1) * 7 + j + 1, i * 7 + j + 1))])
    if np.cross(fundo[fs[:, 1]] - fundo[fs[:, 0]], fundo[fs[:, 2]] - fundo[fs[:, 0]])[:, 2].sum() > 0: fs = fs[:, ::-1]
    poe(fundo, fs, no('sola', np.full(fs.shape, .5), np.full(fs.shape, .5)), WS, np.tile([0, 0, -1.], (280, 1)), .8); ir = [i * 7 for i in range(40)] + [39 * 7 + j for j in range(1, 6)] + [i * 7 + 6 for i in range(39, -1, -1)] + [j for j in range(5, 0, -1)]; k = len(ir); Vb = np.vstack([cima[ir], fundo[ir]]); fb_ = np.array([t for i in range(k) for t in ((i, k + i, k + (i + 1) % k), (i, k + (i + 1) % k, (i + 1) % k))]); cc = Vb.mean(0); Nb = unit((Vb - cc) * [1, 1, 0]); 
    if (np.cross(Vb[fb_[:, 1]] - Vb[fb_[:, 0]], Vb[fb_[:, 2]] - Vb[fb_[:, 0]]) * Nb[fb_[:, 0]]).sum() < 0: fb_ = fb_[:, ::-1]
    poe(Vb, fb_, no('sola', np.full(fb_.shape, .5), np.full(fb_.shape, .5)), np.vstack([WS[ir]] * 2), Nb, .8); tubo(cima[ir], .0017, 'ouro', True, W=WS[ir], lados=5)
    ca = arqueia(np.array([[TX, .010, .0]]))[0]; A_ = []; NA = []; ang = np.linspace(0, 2 * np.pi, 20, endpoint=False)                                  # o salto
    for t in np.linspace(0, 1, 14): r1 = .0165 * (1 - t) ** 1.7 + .0072; zz = ca[2] + .010 + (CHAO - ca[2] - .010) * t; A_.append(np.stack([ca[0] + r1 * np.sin(ang), ca[1] + .012 * t ** .7 - .006 * math.sin(math.pi * t) - r1 * 1.15 * np.cos(ang), zz - .010 * np.cos(ang) * (1 - t) ** 3], 1)); NA.append(np.stack([np.sin(ang), -np.cos(ang), 0 * ang], 1))
    A_ = np.vstack(A_ + [A_[-1]]) * esp; NA = np.vstack(NA + [np.tile([0, 0, -1.], (20, 1))]) * esp; fs = [t for i in range(13) for j in range(20) for t in ((i * 20 + j, (i + 1) * 20 + j, (i + 1) * 20 + (j + 1) % 20), (i * 20 + j, (i + 1) * 20 + (j + 1) % 20, i * 20 + (j + 1) % 20))] + [(280, 280 + j + 1, 280 + j) for j in range(1, 19)]; fs = np.array(fs)
    mau = (np.cross(A_[fs[:, 1]] - A_[fs[:, 0]], A_[fs[:, 2]] - A_[fs[:, 0]]) * NA[fs[:, 0]]).sum(1) < 0; fs[mau] = fs[mau][:, ::-1]; poe(A_, fs, no('noite', np.full(fs.shape, .5), np.full(fs.shape, .5)), rijo(len(A_), **{L_ + 'Foot': 1.}), NA, .8)
    def volta(zf, d, n_=44):
        r = []
        for a in np.linspace(0, 2 * np.pi, n_, endpoint=False): r_ = np.array([math.sin(a), -math.cos(a), 0]); c_ = np.array([s * TX, TY + .010, zf(a)]); h_ = AB.ray_cast(Vector(c_ + r_ * .2), Vector(-r_)); r.append((np.array(h_[0]) if h_[0] else c_ + r_ * .05) + r_ * d)
        return np.array(r)
    # tira do tornozelo (esconde a beirada da meia do pé), contraforte atrás e tira sobre os dedos
    G = np.stack([volta(lambda a, f_=f_: TOPO - .013 + .014 * f_, .0009 + .0012 * math.sin(math.pi * f_)) for f_ in np.linspace(0, 1, 5)]); pano(G, '', perto, True, grossa=.0032, partes=1); [tubo(L, .0013, 'ouro', True, W=perto, lados=5) for L in (G[0], G[-1])]
    lados_ = []
    for f_ in np.linspace(0, 1, 9):
        zz = ca[2] + .004 + (TOPO - .008 - ca[2] - .004) * f_; ab = math.radians(62 - 44 * f_ ** .8); lin_ = []
        for a in np.linspace(math.pi - ab, math.pi + ab, 13): r_ = np.array([math.sin(a), -math.cos(a), 0]); c_ = np.array([s * TX, TY + .004, zz]); h_ = AB.ray_cast(Vector(c_ + r_ * .2), Vector(-r_)); lin_.append(np.array(h_[0] if h_[0] else c_ + r_ * .03) + r_ * .0018)
        lados_.append(lin_)
    G = np.array(lados_); pano(G, '', perto, grossa=.0030, partes=1); [tubo(L, .0012, 'ouro', W=perto, lados=5) for L in (G[:, 0], G[:, -1])]
    for y0, larg, sobe in ((BY + .004, .021, .010),):
        G = []
        for f_ in np.linspace(0, 1, 6):
            lin_ = []
            for t in np.linspace(-.12, 1.12, 27) * math.pi:
                r_ = np.array([math.cos(t) * s, 0, math.sin(t)]); yy = y0 - larg * (f_ - .5) + sobe * math.cos(t); c0_ = arqueia(np.array([[TX + .014, yy, .016]]))[0] * esp; c0_[1] = yy; h_ = AB.ray_cast(Vector(c0_), Vector(r_)); lin_.append((c0_, r_, h_[3] if h_[0] else .03))
            dd = np.array([q[2] for q in lin_]); d2 = np.maximum.reduce([np.roll(np.pad(dd, 3, 'edge'), k_)[3:-3] for k_ in range(-3, 4)]); d2 = np.convolve(np.pad(d2, 3, 'edge'), np.ones(7) / 7, 'valid'); dd = np.maximum(dd, d2)      # esticada por cima dos dedos, sem entrar em cada vão
            G.append([q[0] + q[1] * (e_ + .0014 + .0008 * math.sin(math.pi * f_)) for q, e_ in zip(lin_, dd)])
        G = np.array(G); pano(G, '', perto, grossa=.0030, partes=1); [tubo(L, .0013, 'ouro', W=perto, lados=5) for L in (G[0], G[-1])]
    h_ = AB.ray_cast(Vector((s * .3, TY + .006, TOPO - .006)), Vector((-s, 0, 0))); lua(np.array(h_[0]) + [s * .006, 0, 0], (s, 0, 0), (0, 0, 1), .0105, perto([np.array(h_[0])]))
chao = min(p['X'][:, 2].min() for p in PARTES if p['peca'] == 'botas'); json.dump(dict(sola=float(-chao)), open(SAI + '/botas.json', 'w')); print('[cor] salto: ergue o corpo %.1f cm, pé a %.0f graus' % (-chao * 100, math.degrees(ANG)))

# ================================================================ LUVAS
PECA = 'luvas'; mao = wb - .5; folga = .0020 + .0036 * ss(.004, -.004, tb - 1.34); casca(np.minimum(mao * .1, (tb - 1.18) * .2), folga, 'luva', vivo=.0023); risco(tb - 1.34, .0048, .0019, mao)
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    a_, b_ = J[L_ + 'ForeArm'], J[L_ + 'Hand']; d_ = unit(b_ - a_); v = np.array([s * .75, -.25, .6]); ext = unit(v - d_ * (v @ d_)); p = a_ + (b_ - a_) * .62; h_ = ARV.ray_cast(Vector(p + ext * .15), Vector(-ext)); lua(np.array(h_[0]) + ext * .006, ext, -d_, .014, rijo(1, **{L_ + 'ForeArmTwist2': 1.}))

# ================================================================ CHAPÉU de bruxa
PECA = 'chapeu'; Wk = rijo(1, Head=1.); XH = __import__('an_chapeu').sem_rabo(O['Anahi_Cabelo'])[0]; alto_ = XH[XH[:, 2] > 1.605]; cx = 0.; cy = float((alto_[:, 1].min() + alto_[:, 1].max()) / 2); rx, ry = float(np.abs(alto_[:, 0]).max()) + .007, float((alto_[:, 1].max() - alto_[:, 1].min()) / 2) + .007; BASE = 1.612; INC = math.radians(-2); m = 96; a = np.linspace(0, 2 * np.pi, m, endpoint=False)
def assenta(V): V = np.array(V, float); q = V - [cx, cy, BASE]; return np.stack([q[..., 0], q[..., 1] * math.cos(INC) - q[..., 2] * math.sin(INC), q[..., 1] * math.sin(INC) + q[..., 2] * math.cos(INC)], -1) + [cx, cy, BASE]
G = []; ps_ = []
for f_ in np.linspace(0, 1, 20): w = .212 * f_; frente = np.maximum(np.cos(a), 0) ** 1.4; G.append(np.stack([cx + (rx + w) * np.sin(a), cy - (ry + w * (1 - .10 * frente)) * np.cos(a), BASE + .052 * f_ * (1 - f_) - .022 * f_ ** 2 - .014 * f_ ** 1.8 * frente + f_ ** 2 * (1 - .7 * frente) * (.020 * np.sin(2 * a + .9) + .011 * np.sin(3 * a))], 1)); ps_.append(np.stack([a, np.full(m, f_), 0 * a], 1))
AB_ = assenta(np.stack(G)); pano(AB_, 'aba', Wk, True, grossa=.0034, para=(0, 0, 1), pos=np.stack(ps_), partes=2); tubo(AB_[-1], .0032, 'ouro', True, W=Wk)
TT = np.linspace(0, 1, 60)[:, None]; eixo = sum(math.comb(4, k_) * (1 - TT) ** (4 - k_) * TT ** k_ * np.array(q_) for k_, q_ in enumerate([(0, 0, 0), (0, -.004, .200), (.010, .010, .375), (.055, .190, .395), (.100, .235, .165)])); de = unit(np.gradient(eixo, axis=0)); G = []; ps_ = []
for i, t in enumerate(np.linspace(0, 1, 60)):
    d_ = de[i]; lx = unit(np.array([1., 0, 0]) - d_ * d_[0]); ly = np.cross(d_, lx); f_ = (1 - t) ** 1.30 * (1 + .06 * math.sin(math.pi * min(t * 1.6, 1))) + .028 * (1 - t) + .012; am = .0042 * math.sin(t * 34) * float(ss(.22, .42, t) * (1 - ss(.70, .92, t)))
    G.append(np.array([cx, cy, BASE]) + eixo[i] + lx * ((rx * f_ + am) * np.sin(a))[:, None] - ly * ((ry * f_ + am) * np.cos(a))[:, None]); ps_.append(np.stack([a, np.full(m, t), 0 * a], 1))
G = assenta(np.stack(G)); eixo = G.mean(1); pano(G, 'copa', Wk, True, grossa=.003, pos=np.stack(ps_), partes=2); esfera(eixo[-1], .0090, 'gema', Wk)
fx = np.stack([G[i] + unit(G[i] - eixo[i]) * .0036 for i in range(1, 9)]); pano(fx, 'fita', Wk, True, grossa=.002, pos=np.stack(ps_)[1:9], partes=2); [tubo(L, .0022, 'ouro', True, W=Wk) for L in (fx[0], fx[-1])]
def lado_(graus, i, d): j = int(round(graus / 360 * m)) % m; r_ = unit(G[i][j] - eixo[i]); return G[i][j] + r_ * d, r_
p, r_ = lado_(-14, 5, .010); lua(p, r_, (0, 0, 1), .025, Wk)
for gr, li, t_ in ((52, 4, .046), (74, 7, .036), (34, 7, .028)): p, r_ = lado_(gr, li, .012); flor(p, r_ + [0, 0, .2], (0, .2, 1), t_, Wk)
b0 = AB_[-1][int(66 / 360 * m)]
for dy, comp in ((-.012, .085), (.012, .060)): q = b0 + [0, dy, 0]; tubo(np.array([q - [0, 0, comp * f_] for f_ in (0, .33, .66, 1)]), .0012, W=Wk, lados=5); esfera(q - [0, 0, comp + .006], .0068, 'gema', Wk, (.8, .8, 1.35))
exec(troca(depois, [("'luvas', 'diadema')", "'luvas', 'chapeu')"), (".20 if peca == 'botas' else .004", ".004")]))
