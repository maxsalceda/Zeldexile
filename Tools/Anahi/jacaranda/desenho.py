# ---------- o desenho do Traje do Jacarandá (lido por proposta.py): bruxa em azul e roxo
tronco = .5 - wb; SALTO = .072                                            # altura do salto: o chão desce esse tanto e ela fica mais alta
def pele_em(x, zz, d): h_ = ARV.ray_cast(Vector((x, -.4, zz)), Vector((0, 1, 0))); return np.array(h_[0]) + np.array(h_[1]) * d
def malha(nome, G, m, fecha=False, cor=None, grossa=.0026, esp=.0014):
    """grade (linhas, colunas, 3) virada em pano com espessura"""
    a, b = G.shape[:2]; fs = [(i * b + j, i * b + (j + 1) % b, (i + 1) * b + (j + 1) % b, (i + 1) * b + j) for i in range(a - 1) for j in range(b if fecha else b - 1)]
    o = objeto(nome, G.reshape(-1, 3), fs, m, 0, None if cor is None else cor.reshape(-1, 3)); g = o.modifiers.new('g', 'SOLIDIFY'); g.thickness = grossa; g.offset = 0; contorno(o, esp); return o
def tom(q, cs): return cs[0] * (1 - ss(0, .5, q))[..., None] + cs[1] * (ss(0, .5, q) * (1 - ss(.6, 1, q)))[..., None] + cs[2] * ss(.6, 1, q)[..., None]
def lua(nome, c_, frente, cima, r, m='ouro', gema_=True):
    """lua minguante deitada sobre a peça, com uma gema no vão"""
    f = unit(np.array(frente, float)); u = np.array(cima, float); u = unit(u - f * (u @ f)); l = np.cross(u, f); a = np.linspace(math.radians(40), math.radians(320), 34); L = np.array([c_ + r * (math.cos(t) * l + math.sin(t) * u) for t in a])
    tubo(nome, L, r * .30 * np.sin(np.linspace(.06, math.pi - .06, 34)) ** .8, m, esp=.0009)
    if gema_: esfera(nome + 'g', c_ + l * r * .25 + f * r * .15, r * .34, 'gema')
# --- CORPETE curto, decote em coração, painel lilás com laço cruzado
atras = ss(.0, .05, y)
topo = 1.236 + .018 * np.exp(-((ax - .078) / .042) ** 2) - .030 * np.exp(-(ax / .030) ** 2) - .020 * atras
baixo = 1.012 - .040 * np.exp(-(ax / .050) ** 2) * (y < 0)
casca('base', np.minimum.reduce([tronco * .1, z - .93, topo - .004 - z]), .0024, 'noite')
casca('corpete', np.minimum.reduce([tronco * .1, topo - z, z - baixo]), .0060, 'vinho', vivo=.0022)
casca('painel', np.minimum.reduce([tronco * .1, topo - .016 - z, z - baixo - .010, .014 + .040 * ss(1.075, 1.20, z) - ax, -y - .01]), .0080, 'carmim', vivo=.0012)
for i in range(5):
    zz = 1.045 + .027 * i; l_ = .012 + .040 * float(ss(1.075, 1.20, zz)) - .004
    for s in (-1, 1): tubo('laco%d%d' % (i, s), np.array([pele_em(s * l_ * (1 - 2 * f_), zz + .020 * f_, .0105 + .0012 * s) for f_ in np.linspace(0, 1, 12)]), .0016, 'ouro', esp=.0006)
for s in (-1, 1):
    L = [pele_em(s * (.092 - .010 * math.sin(math.pi * f_)), 1.035 + .165 * f_, .0070) for f_ in np.linspace(0, 1, 26)]; tubo('risca%d' % s, reamostra(np.array(L), False, .006, 4), .0010, 'ouro', esp=0)
g_ = z - (1.368 + (y + .02) * .25); casca('gargantilha', np.minimum(tronco * .1 + .02, .0075 - np.abs(g_)), .0030, 'noite', vivo=.0011)
lua('pingente', pele_em(0, 1.345, .007), (0, -1, .1), (0, 0, 1), .0105); flor('broche', pele_em(0, 1.196, .012), (0, -1, .1), (0, 0, 1), .021)
# --- MANGAS bufantes caídas do ombro e luvas
fr_ = np.zeros(len(P))                                                      # franzido: gomos em volta do braço
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    a_, b_ = J[L_ + 'Arm'], J[L_ + 'ForeArm']; d_ = unit(b_ - a_); e1 = unit(np.cross(d_, [0, 1., 0])); e2 = np.cross(d_, e1); q = P[:, 0] * s > 0; fr_[q] = np.cos(13 * np.arctan2((P[q] - a_) @ e2, (P[q] - a_) @ e1))
u_ = np.clip((tb - .17) / .33, 0, 1); cheio = np.sin(np.pi * u_ ** 1.25) ** .75; casca('manga', np.minimum.reduce([wb - .30, tb - .17, .50 - tb]), .005 + cheio * (.0155 + .0032 * fr_), 'carmim', vivo=0)
for k_, a_ in enumerate((.17, .50)): casca('punho%d' % k_, np.minimum.reduce([wb - .30, tb - a_ + .025, a_ + .025 - tb]), .0066, 'vinho', vivo=.0014)
casca('luva', np.minimum(wb - .5, tb - 1.18), .0022, 'noite', vivo=.0018); casca('luva_dobra', np.minimum.reduce([wb - .5, tb - 1.18, 1.34 - tb]), .0058, 'carmim', vivo=.0018)
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    a_, b_ = J[L_ + 'ForeArm'], J[L_ + 'Hand']; d_ = unit(b_ - a_); ext = np.array([s * .75, -.25, .6]); ext = unit(ext - d_ * (ext @ d_)); p = a_ + (b_ - a_) * .62; h_ = ARV.ray_cast(Vector(p + ext * .15), Vector(-ext)); lua('lualuva%d' % s, np.array(h_[0]) + ext * .006, ext, -d_, .014)
# --- SAIA curta, pregueada, com fenda na lateral da coxa esquerda dela (mais à frente, mostraria o calção); por baixo um calção justo
casca('calcao', np.minimum.reduce([tronco * .1, .95 - z, z - (.800 - .3 * np.maximum(ax - .055, 0) * -1.0 * 0 + .35 * np.maximum(ax - .07, 0))]), .0026, 'noite')
AZ0 = 66.; CINT = .968
def saia(nome, barra, camada, abre, cores, pregas, funda, fenda, m=361, k=46):
    az = np.linspace(0, 360, m); G = np.zeros((k, m, 3)); q = np.linspace(0, 1, k); RR = np.zeros((k, m)); ZZ = np.zeros((k, m)); BB = np.zeros((k, m))
    for j in range(m):
        comp = CINT - barra(az[j]); u = az[j] / 360                                    # 0 e 360 são as duas beiradas da fenda
        ab = fenda * ss(.40, 1.05, q) ** .9; a = np.radians(AZ0 + ab * (1 - 2 * u) * np.exp(-np.minimum(u, 1 - u) * 9) * 1 + az[j]) if fenda else np.radians(AZ0 + az[j] + 0 * q)
        BB[:, j] = a; ZZ[:, j] = CINT - comp * q
        for i in range(k):
            r_ = np.array([math.sin(a[i]), -math.cos(a[i]), 0]); p = np.array([0, -.01, ZZ[i, j]]); h_ = ARC.ray_cast(Vector(p + r_ * .5), Vector(-r_)); RR[i, j] = (np.array(h_[0]) - p) @ r_ if h_[0] else 0
    RR = np.maximum.accumulate(RR, 0)
    for _ in range(14): RR = .5 * RR + .25 * (np.roll(RR, 1, 1) + np.roll(RR, -1, 1)); RR[1:-1] = .5 * RR[1:-1] + .25 * (RR[:-2] + RR[2:])
    d = (CINT - ZZ); dente = np.abs(((az / 360 * pregas) % 1) * 2 - 1); dente = (ss(.12, .88, dente) - .5)[None] * funda * ss(.02, .2, d); RR = RR + .008 + camada * .006 + abre * (d / .24) ** 1.15 + dente
    G = np.stack([np.sin(BB) * RR, -.01 - np.cos(BB) * RR, ZZ], 2); C = tom(q[:, None] * np.ones(m), cores) * (.86 + .14 * (dente / funda + .5) * 1.0)[..., None]
    malha(nome, G, 'petala', cor=C); tubo(nome + '_barra', np.vstack([G[2:, 0], G[-1, 1:-1], G[2:, -1][::-1]]), .0021, 'ouro', esp=.0008); return G
def barra_fora(a): return .742 - .030 * math.exp(-((a - 114) / 80) ** 2) + .012 * (math.exp(-(a / 22) ** 2) + math.exp(-((a - 360) / 22) ** 2))
SF = saia('saia', barra_fora, 1.4, .060, CARM, 22, .013, 20.)
saia('forro', lambda a: barra_fora(a) - .016, 0., .050, MARF, 30, .008, 15.)
casca('cos', np.minimum.reduce([tronco * .1, .990 - z, z - .952]), .0125, 'noite', vivo=.0022)
def rente(az, zz, d): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, -.01, zz]); return np.array(ARC.ray_cast(Vector(q + r_ * .5), Vector(-r_))[0]) + r_ * d, r_
p, r_ = rente(0, .971, .017); lua('fivela', p, r_, (0, 0, 1), .025)
p, r_ = rente(AZ0, .962, .022); flor('florsaia', p, r_ + [0, 0, .15], (0, 0, 1), .034)
for i, f_ in enumerate((.040, .068)):
    L = reamostra(np.array([rente(a, .950 - f_ * math.sin(math.pi * (a + 86) / 78), .044 + .014 * i)[0] for a in np.linspace(-86, -8, 30)]), False, .0095, 5); [esfera('elo%d_%d' % (i, k), p, .0028, 'ouro', .0006) for k, p in enumerate(L)]
# --- MEIAS marrons até o meio da coxa
casca('meia', np.minimum(.676 - z, z - .10), .0024, 'meia'); casca('meia_cos', np.minimum(.682 - z, z - .652), .0042, 'meia2', vivo=0)
# --- BOTAS de salto alto: o pé inteiro gira no tornozelo e se dobra na raiz dos dedos
TX, TY, TZ = J['LeftFoot']; BY, BZ = -.112, .012; ANG = math.asin(SALTO / math.hypot(TY + .02 - BY, .0) * .80)
def arqueia(V):
    V = np.array(V, float); w = ss(.150, .070, V[:, 2]) if False else 1 - ss(.075, .150, V[:, 2]); a = ANG * w; c_, s_ = np.cos(a), np.sin(a)
    gira = lambda Y, Z: (TY + (Y - TY) * c_ - (Z - TZ) * s_ * -1 * -1, TZ + (Z - TZ) * c_ + (Y - TY) * s_)
    Y, Z = gira(V[:, 1], V[:, 2]); by, bz = TY + (BY - TY) * math.cos(ANG) - (BZ - TZ) * math.sin(ANG), TZ + (BZ - TZ) * math.cos(ANG) + (BY - TY) * math.sin(ANG)
    t = 1 - ss(BY - .012, BY + .022, V[:, 1]); b = -ANG * t; Y2 = by + (Y - by) * np.cos(b) - (Z - bz) * np.sin(b); Z2 = bz + (Z - bz) * np.cos(b) + (Y - by) * np.sin(b); return np.stack([V[:, 0], Y2, Z2], 1)
CHAO = float(arqueia(np.array([[TX, BY - .03, .0]]))[0, 2]) - .012; print('chao', CHAO, 'angulo', math.degrees(ANG))
def bota(s_):
    q = (P[T][:, :, 0] > 0).all(1) & (z[T] < .300).all(1); u, inv = np.unique(T[q], return_inverse=True); V = P[u] + N[u] * (.0075 + .003 * ss(.10, .02, P[u][:, 2]))[:, None]
    f_ = ss(BY, BY - .09, V[:, 1]); V[:, 0] = TX + .012 + (V[:, 0] - TX - .012) * (1 - .66 * f_ ** 1.3); V[:, 1] -= .034 * f_                     # bico afilado
    o = objeto('bota%d' % s_, V, inv.reshape(-1, 3), 'vinho', 0); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(o.data); bm.free()
    k = o.modifiers.new('r', 'REMESH'); k.mode = 'VOXEL'; k.voxel_size = .0032; k.use_smooth_shade = True; k = o.modifiers.new('s', 'SMOOTH'); k.factor = .5; k.iterations = 40
    me2 = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data = me2; V0 = np.array([v.co[:] for v in me2.vertices]); esp_ = np.array([s_, 1, 1]); V = arqueia(V0) * esp_; me2.vertices.foreach_set('co', V.astype(np.float32).ravel())
    if s_ < 0: me2.flip_normals()
    contorno(o, .0014); AB = BVHTree.FromPolygons(V.tolist(), [p.vertices[:] for p in me2.polygons]); return V0, V, AB
def anel(AB, s_, zz, d, k=40):
    c_ = np.array([s_ * TX, TY + .012, zz]); L = []
    for a in np.linspace(0, 2 * np.pi, k, endpoint=False): r_ = np.array([math.sin(a), -math.cos(a), 0]); h_ = AB.ray_cast(Vector(c_ + r_ * .2), Vector(-r_)); L.append(np.array(h_[0]) + r_ * d if h_[0] else c_ + r_ * .05)
    return reamostra(np.array(L), True, .006, 2)
for s in (-1, 1):
    V0, VB, AB = bota(s); Y = V0[V0[:, 2] < .030]; H = np.array([Y[i, :2] for i in convex_hull_2d([Vector(p) for p in Y[:, :2]])]) if 'convex_hull_2d' in globals() else None
    if H is None:
        from mathutils.geometry import convex_hull_2d; H = np.array([Y[i, :2] for i in convex_hull_2d([Vector(p) for p in Y[:, :2]])])
    H = H.mean(0) + (H - H.mean(0)) * np.stack([np.where(H[:, 1] < -.05, 1.03, .95), np.where(H[:, 1] < -.05, 1.015, .955)], 1); ys = np.linspace(H[:, 1].min() + .001, H[:, 1].max() - .001, 40); R_ = []
    for yy in ys:
        xs = []
        for i in range(len(H)):
            a_, b_ = H[i], H[(i + 1) % len(H)]
            if (a_[1] - yy) * (b_[1] - yy) <= 0 and a_[1] != b_[1]: xs.append(a_[0] + (b_[0] - a_[0]) * (yy - a_[1]) / (b_[1] - a_[1]))
        R_.append((min(xs), max(xs)))
    R_ = np.array(R_); arco = ss(-.10, -.045, ys) * (1 - ss(-.02, .02, ys)); mx = R_.mean(1); R_ = mx[:, None] + (R_ - mx[:, None]) * (1 - .30 * arco)[:, None]
    G = np.stack([R_[:, :1] + (R_[:, 1:] - R_[:, :1]) * np.linspace(0, 1, 9), ys[:, None] * np.ones(9), np.full((40, 9), -.001)], 2); G = arqueia(G.reshape(-1, 3)).reshape(40, 9, 3) * [s, 1, 1]; malha('sola%d' % s, G, 'sola', grossa=.006); tubo('vira%d' % s, np.vstack([G[:, 0], G[::-1, -1]]) + [0, 0, .0035], .0013, 'ouro', True, esp=.0005)
    ca = arqueia(np.array([[TX, .010, .0]]))[0] * [s, 1, 1]; A_ = []                                          # salto: largo no calcanhar, fino no chão
    for t in np.linspace(0, 1, 16):
        r1 = .0165 * (1 - t) ** 1.7 + .0070; zz = ca[2] + .010 + (CHAO - ca[2] - .010) * t; A_.append([[ca[0] + r1 * math.sin(a), ca[1] + .012 * t ** .7 - .006 * math.sin(math.pi * t) + r1 * 1.15 * -math.cos(a), zz + (-.010 * math.cos(a) * (1 - t) ** 3)] for a in np.linspace(0, 2 * np.pi, 24, endpoint=False)])
    A_ = np.array(A_); objeto('salto%d' % s, A_.reshape(-1, 3), [(i * 24 + j, (i + 1) * 24 + j, (i + 1) * 24 + (j + 1) % 24, i * 24 + (j + 1) % 24) for i in range(15) for j in range(24)] + [tuple(range(15 * 24, 16 * 24))[::-1]], 'noite')
    # cano com dobra roxa em V, cadarço e fivela de lua
    alt_ = lambda L: L; LT = anel(AB, s, .300, .004); B1 = anel(AB, s, .262, .012); n_ = 48
    volta = lambda zf, d: np.array([(lambda r_, c_: np.array((AB.ray_cast(Vector(c_ + r_ * .2), Vector(-r_))[0] or c_ + r_ * .05)) + r_ * d)(np.array([math.sin(a), -math.cos(a), 0]), np.array([s * TX, TY + .010, zf(a)])) for a in np.linspace(0, 2 * np.pi, n_, endpoint=False)])
    G = np.stack([volta(lambda a, f_=f_: .292 * (1 - f_) + f_ * (.262 - .030 * max(0, math.cos(a)) ** 3),   .003 + .013 * f_ ** .6) for f_ in np.linspace(0, 1, 9)]); malha('dobra%d' % s, G, 'carmim', True, grossa=.003); tubo('dobrav%d' % s, G[-1], .0021, 'ouro', True)
    for i in range(6):
        zz = .225 - .021 * i
        for e in (-1, 1):
            L = []
            for f_ in np.linspace(0, 1, 10): h_ = AB.ray_cast(Vector((s * TX + e * .017 * (1 - 2 * f_), -.4, zz - .016 * f_)), Vector((0, 1, 0))); L.append(np.array(h_[0]) + [0, -.0022, 0])
            tubo('cad%d%d%d' % (s, i, e), np.array(L), .0014, 'ouro', esp=.0005)
    G = volta(lambda a: .082 + .018 * math.cos(a) * -.6 + .006, .0036); tubo('tira%d' % s, reamostra(G, True, .006, 3), .0050, 'noite', True); h_ = AB.ray_cast(Vector((s * .3, TY, .088)), Vector((-s, 0, 0))); lua('luabota%d' % s, np.array(h_[0]) + [s * .008, 0, 0], (s, 0, 0), (0, 0, 1), .014)
g = c.vertex_groups.new(name='_some'); g.add([int(i) for i in np.where(X[:, 2] < .30)[0]], 1, 'REPLACE'); k = c.modifiers.new('some', 'MASK'); k.vertex_group = '_some'; k.invert_vertex_group = True
for nome in ('meia',):                                                    # a meia some dentro do cano
    o = O[nome]; bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < .255], context='VERTS'); bm.to_mesh(o.data); bm.free()
# --- CHAPÉU de bruxa: aba larga ondulada, copa alta que dobra para trás
hc = O['Anahi_Cabelo']; XH = np.array([v.co[:] for v in hc.data.vertices]); alto = XH[XH[:, 2] > 1.605]; print('cabeca', alto.min(0), alto.max(0))
cx, cy = 0., float((alto[:, 1].min() + alto[:, 1].max()) / 2); rx, ry = float(np.abs(alto[:, 0]).max()) + .007, float((alto[:, 1].max() - alto[:, 1].min()) / 2) + .007; BASE = 1.612; INC = math.radians(-11)
def assenta(V):                                                           # inclina um pouco para trás: o rosto fica livre para a câmera do jogo
    V = np.array(V, float); q = V - [cx, cy, BASE]; return np.stack([q[..., 0], q[..., 1] * math.cos(INC) - q[..., 2] * math.sin(INC) * 1, q[..., 1] * math.sin(INC) + q[..., 2] * math.cos(INC)], -1) + [cx, cy, BASE]
m = 96; a = np.linspace(0, 2 * np.pi, m, endpoint=False)
def aba(d):
    G = []
    for f_ in np.linspace(0, 1, 18): e = 1 + 0 * a; w = .150 * f_; G.append(np.stack([cx + (rx + w) * np.sin(a), cy - (ry + w) * np.cos(a), BASE + d + .012 * f_ * (1 - f_) * 4 - .016 * f_ ** 2 + f_ ** 2 * (.014 * np.sin(2 * a + .9) + .008 * np.sin(3 * a))], 1))
    return assenta(np.stack(G))
AB_ = aba(0); malha('aba_cima', AB_, 'vinho', True, grossa=.003); malha('aba_baixo', aba(-.0036), 'aba', True, grossa=.002, esp=0); tubo('aba_vivo', AB_[-1], .0030, 'ouro', True)
eixo = bezier([(0, 0, 0), (0, .004, .15), (.018, .035, .245), (.075, .135, .262)], 44); G = []
for i, t in enumerate(np.linspace(0, 1, 44)):
    d_ = unit(np.gradient(eixo, axis=0)[i]); lx = unit(np.cross([0, 1., 0] if abs(d_[1]) < .9 else [0, 0, -1.], d_)); lx = unit(np.array([1., 0, 0]) - d_ * d_[0]); ly = np.cross(d_, lx); f_ = (1 - t) ** .86 * (1 + .10 * math.sin(math.pi * min(t * 1.6, 1))) + .02; amassa = .0045 * math.sin(t * 21) * ss(.25, .5, t) * (1 - ss(.85, 1, t))
    G.append(np.array([cx, cy, BASE]) + eixo[i] + lx * ((rx * f_ + amassa) * np.sin(a))[:, None] - ly * ((ry * f_ + amassa) * np.cos(a))[:, None])
G = assenta(np.stack(G)); malha('copa', G, 'vinho', True, grossa=.003); esfera('ponta', G[-1].mean(0), .0085, 'gema')
F_ = lambda i0, i1, d: np.stack([G[i] + unit(G[i] - G[i].mean(0)) * d for i in range(i0, i1)]); fx = F_(1, 9, .0035); malha('fita', fx, 'carmim', True, grossa=.002); tubo('fita0', fx[0], .0018, 'ouro', True); tubo('fita1', fx[-1], .0018, 'ouro', True)
def lado_(graus, i, d): j = int(round(graus / 360 * m)) % m; r_ = unit(G[i][j] - G[i].mean(0)); return G[i][j] + r_ * d, r_
p, r_ = lado_(-14, 5, .010); lua('luachapeu', p, r_, (0, 0, 1), .025)
for i, (gr, li, t_) in enumerate(((52, 4, .046), (74, 7, .036), (34, 7, .028))): p, r_ = lado_(gr, li, .012); flor('florch%d' % i, p, r_ + [0, 0, .2], (0, .2, 1), t_)
# cachos de jacarandá e correntinha de estrelas que pendem da aba
j = int(66 / 360 * m); b0 = AB_[-1][j]
for i, (dx, comp) in enumerate(((-.012, .085), (.012, .060))):
    q = b0 + [0, dx, 0]; tubo('fio%d' % i, np.array([q, q - [0, 0, comp / 2], q - [0, 0, comp]]), .0009, 'ouro', esp=0); esfera('gt%d' % i, q - [0, 0, comp + .006], .0065, 'gema', esc=(.8, .8, 1.35))
