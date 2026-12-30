# ---------- o desenho do Traje da Corticeira do Kaya (lido por proposta.py)
# Par do traje da Anahí: mesmas cores e a mesma flor, corte de quem anda no mato. Âmbar (os olhos dele) no lugar do violeta.
M['gema'] = mat('gema_ambar', 'e39a2c', brilho=.35, corb=(1, .85, .5)); M['couro'] = mat('couro', '4a2620', brilho=.05)
tronco = .5 - wb; costas_ = ss(-.03, .05, y); frente_ = 1 - costas_
def rente(az, zz, d, arv=ARC): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, 0, zz]); return np.array(arv.ray_cast(Vector(q + r_ * .5), Vector(-r_))[0]) + r_ * d
def pele_em(x, zz, d): h_ = ARC.ray_cast(Vector((x, -.5, zz)), Vector((0, 1, 0))); return np.array(h_[0]) + np.array(h_[1]) * d
# --- PEITORAL: colete sem mangas, aberto no peito até o esterno e fechado por cordão
abre_ = lambda z: -.004 + .086 * ss(1.120, 1.40, z)                       # meia abertura do decote em cada altura
fora_v = np.where(y < .02, ax - abre_(z), 1.)
cava = J['LeftArm'][0] - .020 - .012 * ss(1.40, 1.25, z) - ax
gola_ = 1.462 - .030 * frente_ - z
colete = np.minimum.reduce([tronco * .16 + .012, fora_v, gola_, np.where(z > 1.24, cava, 1.), z - 1.030 + .035 * np.exp(-(ax / .07) ** 2) * (y < 0)])
casca('colete', colete, .0085, 'vinho', vivo=.0024)
casca('lapela', np.minimum.reduce([colete - .004, np.maximum(np.where(y < .02, .030 - (ax - abre_(z)), -1.), .036 - gola_), z - 1.135]), .0115, 'marfim', vivo=.0014)
for s in (-1, 1):
    for k_, (x0, x1) in enumerate(((.075, .062), (.112, .098))):
        L = [pele_em(s * (x0 + (x1 - x0) * f_), 1.225 - .165 * f_ - .010 * k_, .0092) for f_ in np.linspace(0, 1, 26)]; tubo('pesponto%d%d' % (s, k_), reamostra(np.array(L), False, .006, 4), .0011, 'ouro', esp=0)
def cordao(nome, a, b, r=.0021):
    L = np.array([pele_em(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, .0135 + .004 * math.sin(math.pi * t)) for t in np.linspace(0, 1, 16)]); tubo(nome, reamostra(L, False, .005, 3), r, 'ouro', esp=.0008)
tubo('fecho', reamostra(np.array([pele_em(0, zz, .0100) for zz in np.linspace(1.150, 1.010, 20)]), False, .006, 4), .0018, 'ouro', esp=0)
zs = [1.236, 1.204, 1.172]
for i, zz in enumerate(zs):
    e = abre_(zz) + .012; e2 = abre_(zz - .030) + .012; cordao('x%da' % i, (-e, zz), (e2, zz - .030)); cordao('x%db' % i, (e, zz), (-e2, zz - .030))
    for s in (-1, 1): esfera('ilho%d%d' % (i, s), pele_em(s * e, zz, .0125), .0042, 'ouro')
# colar: a semente âmbar da corticeira num cordão
L = np.array([pele_em(s_ * .066 * (1 - t) ** .8, 1.418 - .115 * t ** .85, .0035) for s_, t in [(-1, t) for t in np.linspace(0, 1, 16)] + [(1, t) for t in np.linspace(1, 0, 16)[1:]]]); tubo('colar', reamostra(L, False, .005, 4), .0014, 'couro', esp=0); esfera('semente', pele_em(0, 1.294, .008), .0095, 'gema', esc=(.75, .6, 1.25))
# ombreira do lado direito dele (a da Anahí é no esquerdo)
om = J['RightArm']
for i, (ab, h, lg) in enumerate(((-1, .000, .110), (1, .000, .110), (0, .012, .135))):
    b_ = om + np.array([.040, .010 * ab, .056 + h]); e_ = bezier([b_, b_ + [-.055, ab * .022, .022], b_ + [-.118, ab * .060, -.030], b_ + [-.142 - .018 * (i == 2), ab * .082, -.135 - .02 * (i == 2)]], 24)
    petala('ombro%d' % i, e_, (0, -1, 0), lg, .30, 1.8, .52, debrum=.0020)
flor('ombroflor', om + [.036, -.030, .080], (-.35, -.75, .5), (0, .2, 1), .033)
# --- CALÇA: corte solto, cós alto, faixa de marfim amarrada no quadril esquerdo e casaca de pétalas só atrás e dos lados
lisa = media(P, 60)
folga = .010 + .006 * ss(.55, .75, z) * ss(.95, .85, z)
casca('calca', np.minimum.reduce([tronco * .16 + .012, .985 - z, z - .30]), folga, 'noite', base=lisa)
casca('faixa', np.minimum.reduce([tronco * .16 + .012, 1.034 - z, z - .958]), .0135, 'marfim', vivo=.0022)
for i, zz in enumerate((1.012, .984)): L = reamostra(np.array([rente(a, zz + .008 * math.sin(math.radians(a * 2 + 60 * i)), .0142) for a in range(-180, 180, 6)]), True, .008, 4); tubo('prega%d' % i, L, .0011, 'ouro', True, esp=0)
L = reamostra(np.array([rente(a, .962 - .010 * math.cos(math.radians(a - 20)), .020) for a in range(-180, 180, 6)]), True, .008, 8); tubo('cinto', L, .0082, 'couro', True)
L2 = L + [0, 0, .0085]; tubo('cinto_o', L2, .0016, 'ouro', True, esp=0)
flor('fivela', rente(0, .960, .034), (0, -1, 0), (0, 0, 1), .034)
def saia(nome, az, comp, larg, camada, abre=.15, cores=CARM, topo=.958):
    a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); lado = np.array([math.cos(a), math.sin(a), 0]); L = []
    for t in np.linspace(0, 1, 60):
        zz = topo - comp * t; q = np.array([0, 0, zz]); dd = max((np.array(ARC.ray_cast(Vector(q + r_ * .5 + lado * o_), Vector(-r_))[0] or (0, 0, 0)) - q) @ r_ for o_ in (-.04, 0, .04)); L.append([t, zz, dd])
    L = np.array(L); mx = np.maximum.accumulate(L[:, 2]); q_ = comp * L[:, 0]; rr = mx + .016 + camada * .0085 * (.35 + .65 * ss(0, .12, q_)) + abre * .55 * (q_ / .6) ** 1.35
    for _ in range(6): rr[1:-1] = .5 * rr[1:-1] + .25 * (rr[:-2] + rr[2:])
    petala(nome, np.stack([r_[0] * rr, r_[1] * rr, L[:, 1]], 1), lado, larg, .16, 1.9, .55, debrum=.0022, base=.60, grossa=.003, cores=cores, m=41)
for i, q in enumerate(((148, .74, .165, 3), (-148, .74, .165, 3), (113, .56, .150, 2), (-113, .56, .150, 2), (82, .34, .130, 3), (-82, .34, .130, 3))): saia('casaca%d' % i, *q)
for i, q in enumerate(((160, .60, .11, 0), (-160, .60, .11, 0), (130, .66, .12, 0), (-130, .66, .12, 0), (97, .46, .12, 0), (-97, .46, .12, 0))): saia('forro%d' % i, *q, cores=MARF, topo=.950)
# o nó da faixa e as duas pontas soltas, do lado esquerdo
no = rente(48, .990, .024); esfera('no', no, .013, 'marfim', esc=(1.1, .9, 1.25)); lado_ = np.array([math.cos(math.radians(48)), math.sin(math.radians(48)), 0]); fora_ = np.array([lado_[1], -lado_[0], 0])
for i, (sg, c_) in enumerate(((-1, .075), (1, .085))): petala('laco%d' % i, bezier([no, no + sg * lado_ * c_ * .4 + fora_ * .022 + [0, 0, .014], no + sg * lado_ * c_ * .9 + fora_ * .016 + [0, 0, .010], no + sg * lado_ * c_ + fora_ * -.006 + [0, 0, -.014]], 18), (0, 0, 1), .040, -.25 * sg, 1.8, .6, cores=MARF, debrum=.0014, base=.35)
for i, (da, c_, lg) in enumerate(((-7, .30, .062), (7, .24, .056))): saia('ponta%d' % i, 48 + da, c_, lg, 1.5 + i, .03, MARF, topo=.965)
# ramo de ouro só na coxa esquerda
L = []
for t in np.linspace(0, 1, 44): zz = .86 - .32 * t; k_ = np.array([J['LeftUpLeg'][0] * (1 - t) + J['LeftLeg'][0] * t, 0, zz]); a = math.radians(26 + 16 * math.sin(t * 9)); r_ = np.array([math.sin(a), -math.cos(a), 0]); L.append(np.array(ARC.ray_cast(Vector(k_ + r_ * .3), Vector(-r_))[0]) + r_ * .0172)
tubo('coxa', reamostra(np.array(L), False, .006, 3), .0014, 'ouro', esp=0)
# --- BOTAS: até abaixo do joelho, dobra de marfim, caneleira de pétala
fr = ss(.03, -.05, y)
casca('bota', np.minimum(.425 + .030 * fr - z, z - .090), .0125, 'vinho', vivo=.0028)
casca('bota_dobra', np.minimum(.425 + .030 * fr - z, z - .378 - .030 * fr), .0170, 'marfim', vivo=.0018)
casca('correia1', np.minimum(.205 - z, z - .182), .0155, 'couro', vivo=.0014); casca('tornozelo', np.minimum(.128 - z, z - .098), .0165, 'marfim', vivo=.0022)
for s, Ld in ((1, 'Left'), (-1, 'Right')):
    q = ((P[T][:, :, 0] * s > 0) & (z[T] < .135)).all(1); u, inv = np.unique(T[q], return_inverse=True); o = objeto('pe%d' % s, P[u] + N[u] * .011, inv.reshape(-1, 3), 'vinho', 0); bpy.context.view_layer.objects.active = o
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(o.data); bm.free()
    k = o.modifiers.new('r', 'REMESH'); k.mode = 'VOXEL'; k.voxel_size = .0035; k.use_smooth_shade = True; k = o.modifiers.new('s', 'SMOOTH'); k.factor = .5; k.iterations = 45
    me2 = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); o.data = me2; contorno(o, .0014); VP = np.array([v.co[:] for v in me2.vertices])
    k_ = J[Ld + 'Leg']; b_ = lambda zz, d: np.array(ARV.ray_cast(Vector((k_[0] + s * .006, -.4, zz)), Vector((0, 1, 0)))[0]) + [0, -d, 0]
    petala('canela%d' % s, reamostra(np.array([b_(zz, .020 + .008 * math.sin(math.pi * t)) for t, zz in ((t, .215 + .275 * t) for t in np.linspace(0, 1, 24))]), False, .012, 6), (1, 0, 0), .092, .40, 1.7, .5, debrum=.0020, base=.15)
    esfera('canelag%d' % s, b_(.232, .026), .0085, 'gema')
    from mathutils.geometry import convex_hull_2d
    Y = VP[VP[:, 2] < .040]; cx = Y[:, :2].mean(0); H = np.array([Y[i, :2] for i in convex_hull_2d([Vector(p) for p in Y[:, :2]])]); H = reamostra(np.c_[H, np.zeros(len(H))], True, .006, 8)[:, :2]; k = len(H); H2 = cx + (H - cx) * 1.03
    V = np.vstack([np.c_[H2, np.full(k, .008)], np.c_[H2, np.full(k, -.016)]]); objeto('sola%d' % s, V, [tuple(range(k)), tuple(range(2 * k - 1, k - 1, -1))] + [(i, i + k, (i + 1) % k + k, (i + 1) % k) for i in range(k)], 'sola', .0014, liso=False); tubo('vira%d' % s, np.c_[H2, np.full(k, .008)], .0024, 'ouro', True)
# --- LUVAS: sem dedos, braçal até perto do cotovelo com pétala; bracelete no braço esquerdo
casca('luva', np.minimum(wb - .5, np.minimum(tb - 1.18, 2.36 - tb)), .0036, 'noite', vivo=.0018)
casca('luva_m', np.minimum.reduce([wb - .5, tb - 1.18, 1.27 - tb]), .0060, 'marfim', vivo=.0014)
casca('bracal', np.minimum.reduce([wb - .5, tb - 1.34, 1.93 - tb]), .0085, 'vinho', vivo=.0024)
casca('bracelete', np.minimum.reduce([wb - .5, tb - .50, .62 - tb, P[:, 0]]), .0050, 'vinho', vivo=.0022)
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    a_, b_ = J[L_ + 'ForeArm'], J[L_ + 'Hand']; d_ = unit(b_ - a_); ext = unit(np.array([s * .75, -.25, .6]) - d_ * (np.array([s * .75, -.25, .6]) @ d_)); L = []
    for t in np.linspace(0, 1, 18): p = b_ - d_ * (.030 + .165 * t); h_ = ARV.ray_cast(Vector(p + ext * .15), Vector(-ext)); L.append(np.array(h_[0]) + ext * (.0115 + .012 * t))
    petala('braco%d' % s, np.array(L), np.cross(d_, ext), .070, .45, 1.7, .5, debrum=.0018, base=.35); esfera('bracogema%d' % s, L[1] + ext * .003, .0090, 'gema')
# --- ELMO: testeira de pano vinho amarrada atrás, com duas pétalas e a flor do lado direito
hc = O['Kaya_Cabelo']; hc.data.calc_loop_triangles(); XH = np.array([v.co[:] for v in hc.data.vertices]); print('[cab]', XH.min(0), XH.max(0)); AH = BVHTree.FromPolygons(XH.tolist(), [t.vertices[:] for t in hc.data.loop_triangles]); meio = np.array([0, (XH[:, 1].min() + XH[:, 1].max()) / 2, 0])
alt = lambda az: 1.655 - .034 * (1 - math.cos(math.radians(az))) / 2
def cab(az, d=.0): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = meio + [0, 0, alt(az)]; h_ = AH.ray_cast(Vector(q + r_ * .3), Vector(-r_)); return np.linalg.norm((np.array(h_[0]) - q)[:2]) + d
az_ = np.arange(-180, 180, 4); raio = np.array([cab(a) for a in az_]); lim = np.convolve(np.r_[raio[-9:], raio, raio[:9]], np.ones(19) / 19, 'valid') + .003
def cabo(az, d=0, sobe=0): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); return meio + [0, 0, alt(az) + sobe] + r_ * (np.interp(az, az_, lim, period=360) + d), r_
k = len(az_); V = np.array([[cabo(a, d, h)[0] for d, h in ((0, -.013), (.004, -.012), (.0055, 0), (.004, .012), (0, .013))] for a in az_]).reshape(-1, 3)
objeto('testeira', V, [(i * 5 + j, ((i + 1) % k) * 5 + j, ((i + 1) % k) * 5 + j + 1, i * 5 + j + 1) for i in range(k) for j in range(4)], 'vinho', .0014)
for h in (-.0125, .0125): tubo('testeira_o%d' % (h > 0), np.array([cabo(a, .0036, h)[0] for a in az_]), .0018, 'ouro', True)
p, r_ = cabo(0, .008); esfera('gota', p, .0095, 'gema', esc=(.85, .6, 1.2))
for i, (az, sobe, comp, lg) in enumerate(((-62, .050, .125, .038), (-76, .012, .135, .038))):
    p, r_ = cabo(az, .006); tr = np.array([-.34, .85, 0]); e_ = bezier([p, p + r_ * .018 + tr * comp * .3 + [0, 0, sobe * .4], p + r_ * .024 + tr * comp * .7 + [0, 0, sobe], p + r_ * .020 + tr * comp + [0, 0, sobe * 1.9]], 20); petala('asa%d' % i, e_, (0, -.2, 1), lg, .15, 1.6, .45, debrum=.0014)
p, r_ = cabo(-58, .012); flor('florcabelo', p, r_ + [0, 0, .15], (0, .25, 1), .034)
p, r_ = cabo(180, .010); esfera('no_testa', p, .014, 'vinho', esc=(1.1, .7, .9))
for i, (dx, c_) in enumerate(((-.022, .24), (.026, .20))):
    e_ = bezier([p + [dx * .3, .004, 0], p + [dx, .034, -.03], p + [dx * 1.7, .040, -c_ * .6], p + [dx * 2.2, .052, -c_]], 24); petala('fita%d' % i, e_, (1, 0, 0), .030, .10, 3., .75, cores=[np.array(lin(h)) for h in ('3c0f20', '5a1a30', '8a2540')], debrum=.0011, base=.6)
