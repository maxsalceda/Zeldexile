# ---------- o desenho do Traje da Corticeira (lido por proposta.py)
tronco = .5 - wb
# --- PEITORAL: colo aberto, decote em coração, gargantilha e alças finas que sobem do busto
atras = ss(.0, .05, y)
topo = 1.232 + .020 * np.exp(-((ax - .078) / .042) ** 2) - .034 * np.exp(-(ax / .030) ** 2) - .022 * atras
baixo = 1.040 - .070 * np.exp(-(ax / .050) ** 2) * (y < 0)
casca('base', np.minimum.reduce([tronco * .1, z - .995, topo - .004 - z]), .0024, 'noite')
casca('corpete', np.minimum.reduce([tronco * .1, topo - z, z - baixo]), .0060, 'vinho', vivo=.0022)
casca('debrum2', np.minimum.reduce([tronco * .1, topo - .010 - z, z - baixo - .006]), .0072, 'vinho', esp=0, vivo=.0009)
casca('painel', np.minimum.reduce([tronco * .1, topo - .018 - z, z - baixo - .010, .012 + .055 * ss(1.075, 1.20, z) - ax + .010 * ss(1.06, .99, z), -y - .01]), .0084, 'marfim', vivo=.0012)
g_ = z - (1.368 + (y + .02) * .25)
casca('gargantilha', np.minimum(tronco * .1 + .02, .0085 - np.abs(g_)), .0030, 'vinho', vivo=.0014)
def pele_em(x, zz, d): h_ = ARV.ray_cast(Vector((x, -.4, zz)), Vector((0, 1, 0))); return np.array(h_[0]) + np.array(h_[1]) * d
for s in (-1, 1):
    for k_, (x0, x1) in enumerate(((.034, .046), (.070, .078), (.098, .098))):                # barbatanas que acompanham a cintura
        L = [pele_em(s * (x0 + (x1 - x0) * f_ - .012 * math.sin(math.pi * f_) * (k_ > 0)), 1.050 + (.150 - .008 * k_) * f_, .0070) for f_ in np.linspace(0, 1, 26)]
        if k_: tubo('risca%d%d' % (s, k_), reamostra(np.array(L), False, .006, 4), .0010, 'ouro', esp=0)
    L = [pele_em(s * (.092 - .046 * f_ ** 1.15), 1.246 + .112 * f_, .0036) for f_ in np.linspace(0, 1, 24)]; tubo('alca%d' % s, reamostra(np.array(L), False, .005, 6), .0034, 'vinho'); tubo('alcao%d' % s, reamostra(np.array(L), False, .005, 6) + [-s * .0036, -.0012, 0], .0011, 'ouro', esp=0)
p_ = pele_em(0, 1.362, .006); tubo('fio', reamostra(np.array([pele_em(0, zz, .0032) for zz in np.linspace(1.352, 1.318, 8)]), False, .004), .0008, 'ouro', esp=0); esfera('pingente', pele_em(0, 1.311, .005), .0062, 'gema', esc=(.8, .6, 1.3))
flor('broche', p_, (0, -1, .1), (0, 0, 1), .017); flor('laco', pele_em(0, 1.187, .012), (0, -1, .1), (0, 0, 1), .021)
# ombreira de pétalas, só do lado esquerdo dela
om = J['LeftArm']
for i, (ab, comp, lg, h) in enumerate(((-.55, .135, .095, .000), (.55, .135, .095, .000), (0, .165, .115, .010))):
    d_ = unit(np.array([.78, -math.sin(ab) * .9 if True else 0, -.62])); b_ = om + np.array([-.030, -.012 * np.sign(ab), .047 + h]); e_ = bezier([b_, b_ + [.045, d_[1] * .03, .020], b_ + [.095, d_[1] * .075, -.030], b_ + [.115 + .02 * (i == 2), d_[1] * .105, -.115]], 22)
    petala('ombro%d' % i, e_, (0, 1, 0), lg, .30, 1.8, .52, debrum=.0018)
flor('ombroflor', om + [-.022, -.020, .066], (.35, -.75, .5), (0, .2, 1), .030)
# --- CALÇA: malha justa cor de noite, cós alto e saia de pétalas aberta na frente
casca('calca', np.minimum.reduce([tronco * .1, 1.03 - z, z - .30]), .0030, 'noite', vivo=0)
casca('cos', np.minimum.reduce([tronco * .1, 1.000 - .020 * np.exp(-(ax / .05) ** 2) * (y < 0) - z, z - .962 + .022 * np.exp(-(ax / .05) ** 2) * (y < 0)]), .0065, 'marfim', vivo=.0022)
flor('fivela', fora((0, -.13, .965), .022)[0], (0, -1, 0), (0, 0, 1), .036)
def saia(nome, az, comp, larg, camada, abre=.16, cores=CARM):
    a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); lado = np.array([math.cos(a), math.sin(a), 0]); h_ = ARC.ray_cast(Vector((0, -.01, .965)) + Vector(r_) * .5, Vector(-r_)); b_ = np.array(h_[0]) + r_ * (.010 + .004 * camada); L = []
    for t in np.linspace(0, 1, 60):
        zz = .972 - comp * t; q = np.array([0, -.01, zz]); dd = max((np.array(ARC.ray_cast(Vector(q + r_ * .5 + lado * o_), Vector(-r_))[0] or (0, 0, 0)) - q) @ r_ for o_ in (-.04, 0, .04)); L.append([t, zz, dd])
    L = np.array(L); mx = np.maximum.accumulate(L[:, 2]); q_ = comp * L[:, 0]; rr = mx + .007 + camada * .0095 * (.35 + .65 * ss(0, .12, q_)) + abre * .6 * (q_ / .6) ** 1.35
    for _ in range(6): rr[1:-1] = .5 * rr[1:-1] + .25 * (rr[:-2] + rr[2:])
    eixo = np.stack([r_[0] * rr, -.01 + r_[1] * rr, L[:, 1]], 1); petala(nome, eixo, lado, larg, .16, 1.9, .55, debrum=.0021, base=.55, grossa=.003, cores=cores, m=41)
for i, q in enumerate(((180, .60, .21, 3), (135, .60, .19, 2), (-135, .50, .18, 2), (90, .54, .18, 3), (-92, .36, .17, 3), (52, .42, .145, 4), (-56, .25, .13, 4))): saia('saia%d' % i, *q)
for i, q in enumerate(((158, .62, .15, 0), (-158, .56, .15, 0), (113, .62, .15, 0), (-113, .45, .15, 0), (71, .50, .13, 1), (-74, .33, .13, 1))): saia('forro%d' % i, *q, cores=MARF)
saia('frente0', 0, .27, .115, 1, .05, MARF); saia('frente1', 0, .205, .095, 3, .05)
# corrente de ouro solta sobre o quadril direito e ramo na coxa esquerda
def rente(az, zz, d): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, -.01, zz]); return np.array(ARC.ray_cast(Vector(q + r_ * .5), Vector(-r_))[0]) + r_ * d
for i, (f_, zz) in enumerate(((.045, .944), (.075, .944))):
    L = reamostra(np.array([rente(a, zz - f_ * math.sin(math.pi * (a + 86) / 80), .030) for a in np.linspace(-86, -6, 30)]), False, .0095, 5); [esfera('elo%d_%d' % (i, k), p, .0030, 'ouro', .0006) for k, p in enumerate(L)]
# --- BOTAS: acima do joelho, com bico na frente e joelheira de pétala
frente_ = ss(.02, -.05, y)
pe = P
casca('bota', np.minimum(.565 + .045 * frente_ - z, z - .095), .0052, 'vinho', vivo=.0026)
def peito(s_):
    if s_ > 0:                                                       # o pé esquerdo é o espelho do direito
        o = O['pe-1'] if 'pe-1' in O else None
        me2 = o.data.copy(); V = np.array([v.co[:] for v in me2.vertices]) * [-1, 1, 1]; me2.vertices.foreach_set('co', V.astype(np.float32).ravel()); me2.flip_normals(); o2 = bpy.data.objects.new('pe1', me2); sc.collection.objects.link(o2); me2.materials.pop(); contorno(o2, .0014); return V
    s_ = 1
    q = (P[T][:, :, 0] * s_ > 0).all(1) & (z[T] < .135).all(1); u, inv = np.unique(T[q], return_inverse=True); g = .0105; o = objeto('pe%d' % s_, P[u] + N[u] * g, inv.reshape(-1, 3), 'vinho', 0); bpy.context.view_layer.objects.active = o
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(o.data); bm.free()
    k = o.modifiers.new('r', 'REMESH'); k.mode = 'VOXEL'; k.voxel_size = .0035; k.use_smooth_shade = True; k = o.modifiers.new('s', 'SMOOTH'); k.factor = .5; k.iterations = 45; k = o.modifiers.new('d', 'DISPLACE'); k.strength = -.0022; k.mid_level = 0
    dg = bpy.context.evaluated_depsgraph_get(); me2 = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); o.modifiers.clear(); o.data = me2; contorno(o, .0014); V = np.array([v.co[:] for v in me2.vertices]); o.name = 'pe-1'; V = V * [-1, 1, 1]; me2.vertices.foreach_set('co', V.astype(np.float32).ravel()); me2.flip_normals(); return V
casca('bota_dobra', np.minimum(.565 + .045 * frente_ - .012 - z, z - .530 - .045 * frente_), .0070, 'marfim', vivo=.0013)
casca('tornozelo', np.minimum(.128 - z, z - .098), .0115, 'marfim', vivo=.0022)
for s in (-1, 1):
    k_ = J['LeftLeg'] * [s, 1, 1]; b_ = lambda zz, d: np.array(ARV.ray_cast(Vector((k_[0], -.4, zz)), Vector((0, 1, 0)))[0]) + [0, -d, 0]
    petala('joelho%d' % s, np.array([b_(zz, .010 + .010 * math.sin(math.pi * t)) for t, zz in ((t, .400 + .175 * t) for t in np.linspace(0, 1, 18))]), (1, 0, 0), .078, .35, 1.7, .5, debrum=.0018, base=.12)
    L = [];                                                          # ramo dourado na canela
    for t in np.linspace(0, 1, 30): zz = .385 - .24 * t; xx = k_[0] + s * (.012 + .016 * math.sin(t * 7)); L.append(b_(zz, .0066) + [xx - k_[0], 0, 0])
    L = [np.array(ARV.ray_cast(Vector((q[0], -.4, q[2])), Vector((0, 1, 0)))[0]) + [0, -.0060, 0] for q in L]; tubo('ramo%d' % s, L, .0013, 'ouro', esp=0)
    VP = peito(s); Y = VP[VP[:, 2] < .040]; cx = Y[:, :2].mean(0)                # sola: o contorno do pé
    from mathutils.geometry import convex_hull_2d
    H = np.array([Y[i, :2] for i in convex_hull_2d([Vector(p) for p in Y[:, :2]])]); H = reamostra(np.c_[H, np.zeros(len(H))], True, .006, 8)[:, :2]; k = len(H); H2 = cx + (H - cx) * 1.03
    V = np.vstack([np.c_[H2, np.full(k, .006)], np.c_[H2, np.full(k, -.013)]]); objeto('sola%d' % s, V, [tuple(range(k)), tuple(range(2 * k - 1, k - 1, -1))] + [(i, i + k, (i + 1) % k + k, (i + 1) % k) for i in range(k)], 'sola', .0014, liso=False); tubo('vira%d' % s, np.c_[H2, np.full(k, .006)], .0024, 'ouro', True)
# --- LUVAS: compridas, até o meio do braço, com bracelete
casca('luva', np.minimum(wb - .5, tb - .52), .0022, 'noite', vivo=.0022)
casca('luva_marfim', np.minimum.reduce([wb - .5, tb - .56, .66 - tb]), .0040, 'marfim', vivo=.0010)
casca('bracal', np.minimum.reduce([wb - .5, tb - 1.42, 1.90 - tb]), .0062, 'vinho', vivo=.0022)
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    a_, b_ = J[L_ + 'ForeArm'], J[L_ + 'Hand']; d_ = unit(b_ - a_); ext = unit(np.array([s * .75, -.25, .6]) - d_ * (np.array([s * .75, -.25, .6]) @ d_)); L = []
    for t in np.linspace(0, 1, 16): p = b_ - d_ * (.028 + .125 * t); h_ = ARV.ray_cast(Vector(p + ext * .15), Vector(-ext)); L.append(np.array(h_[0]) + ext * (.0085 + .012 * t))
    petala('braco%d' % s, np.array(L), np.cross(d_, ext), .058, .45, 1.7, .5, debrum=.0015, base=.35); esfera('bracogema%d' % s, L[1] + ext * .003, .0085, 'gema')
# --- ELMO: diadema de ouro sobre a testa, com asas de pétalas para trás e a flor do lado
hc = O['Anahi_Cabelo']; hc.data.calc_loop_triangles(); XH = np.array([v.co[:] for v in hc.data.vertices]); AH = BVHTree.FromPolygons(XH.tolist(), [t.vertices[:] for t in hc.data.loop_triangles]); L = []
def cab(az, alto, d=.004):
    a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, -.012, alto]); h_ = AH.ray_cast(Vector(q + r_ * .3), Vector(-r_)); return np.array(h_[0]) + r_ * d, r_
alt = lambda az: 1.592 + .040 * (1 - math.cos(math.radians(az))) / 2 * 1.2 - .012 * math.exp(-(az / 14) ** 2)
L = reamostra(np.array([cab(az, alt(az))[0] for az in range(-180, 180, 5)]), True, .006, 5); tubo('aro', L, .0036, 'ouro', True)
L2 = reamostra(np.array([cab(az, alt(az) + .014 * math.cos(math.radians(az * .9)))[0] for az in range(-100, 101, 5)]), False, .006, 4); tubo('aro2', L2, .0020, 'ouro')
p, r_ = cab(0, alt(0), .010); esfera('gota', p + [0, 0, -.006], .0095, 'gema', esc=(.8, .55, 1.35))
for s in (-1, 1):
    for i, (az, sobe, comp, lg) in enumerate(((58, .045, .115, .036), (72, .015, .130, .036), (86, -.020, .115, .032))):
        p, r_ = cab(s * az, alt(az), .006); tr = np.array([s * .30, .85, 0]); e_ = bezier([p, p + r_ * .018 + tr * comp * .3 + [0, 0, sobe * .4], p + r_ * .024 + tr * comp * .7 + [0, 0, sobe], p + r_ * .020 + tr * comp + [0, 0, sobe * 2.0]], 20); petala('asa%d%d' % (s, i), e_, (0, -.2, 1), lg, .15, 1.6, .45, debrum=.0013)
p, r_ = cab(56, alt(56) + .004, .012); flor('florcabelo', p, r_ + [0, 0, .15], (0, .25, 1), .036)
p, r_ = cab(-56, alt(56), .010); esfera('gemad', p, .0080, 'gema')

# ramo de ouro na lateral das coxas, com folhas
for s in (-1, 1):
    az0 = 0; L = []
    for t in np.linspace(0, 1, 40):
        zz = .90 - .27 * t; k_ = np.array([s * .091, -.008, zz]); a = math.radians(38 + 16 * math.sin(t * 9)); r_ = np.array([s * math.sin(a), -math.cos(a), 0]); L.append(np.array(ARC.ray_cast(Vector(k_ + r_ * .3), Vector(-r_))[0]) + r_ * .0042)
    tubo('coxa%d' % s, L, .0013, 'ouro', esp=0)
