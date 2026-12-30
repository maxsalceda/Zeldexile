# ---------- o desenho do Traje do Jacarandá do Kaya (lido por proposta.py): mago de estrada, azul da noite e roxo
_an = open(AQUI_J + '/../../Anahi/jacaranda/desenho.py', encoding='utf-8').read(); exec(_an[_an.index('def malha('):_an.index('# --- CORPETE')])       # malha, tom e lua
tronco = .5 - wb; costas_ = ss(-.03, .05, y); frente_ = 1 - costas_
def rente(az, zz, d, arv=ARC): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, 0, zz]); return np.array(arv.ray_cast(Vector(q + r_ * .5), Vector(-r_))[0]) + r_ * d
def pele_em(x, zz, d): h_ = ARC.ray_cast(Vector((x, -.5, zz)), Vector((0, 1, 0))); return np.array(h_[0]) + np.array(h_[1]) * d
def estrela(nome, p, f, r, m='ouro'):                                        # quatro pontas, deitada na peça
    f = unit(np.array(f, float)); u = unit(np.array([0, 0, 1.]) - f * f[2]); l = np.cross(u, f); V = [p + f * r * .22] + [p + (r if i % 2 == 0 else r * .30) * (math.cos(i * math.pi / 4) * u + math.sin(i * math.pi / 4) * l) for i in range(8)]
    objeto(nome, np.array(V), [(0, 1 + i, 1 + (i + 1) % 8) for i in range(8)], m, .0006, liso=False)
# --- CASACO: colete fechado na cintura, aberto em V no peito
abre_ = lambda z: -.004 + .080 * ss(1.140, 1.42, z); fora_v = np.where(y < .02, ax - abre_(z), 1.); gola_ = 1.462 - .030 * frente_ - z
cava = J['LeftArm'][0] + .035 - ax
colete = np.minimum.reduce([tronco * .16 + .060, fora_v, gola_, np.where(z > 1.24, cava, 1.), z - .985])
casca('colete', colete, .0085, 'vinho', vivo=.0024)
casca('lapela', np.minimum.reduce([colete - .004, np.where(y < .02, .034 - (ax - abre_(z)), -1.), z - 1.120]), .0118, 'carmim', vivo=.0014)
for i in range(4):
    zz = 1.128 - .034 * i; p = pele_em(0, zz, .013); tubo('alamar%d' % i, reamostra(np.array([pele_em(x, zz + .006 * math.cos(x * 40), .0125) for x in np.linspace(-.048, .048, 20)]), False, .005, 3), .0024, 'ouro', esp=.0007); estrela('botao%d' % i, p, (0, -1, 0), .011, 'gema')
# --- MANGAS largas, que abrem em sino abaixo do cotovelo
fr_ = np.zeros(len(P))
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    a_, b_ = J[L_ + 'Arm'], J[L_ + 'ForeArm']; d_ = unit(b_ - a_); e1 = unit(np.cross(d_, [0, 1., 0])); e2 = np.cross(d_, e1); q = P[:, 0] * s > 0; fr_[q] = np.cos(9 * np.arctan2((P[q] - a_) @ e2, (P[q] - a_) @ e1))
sino = ss(.55, 1.55, tb); mangas = np.minimum.reduce([wb - .16, tb + .12, 1.55 - tb]); lisa_b = media(P, 25)
casca('manga', mangas, .009 + .036 * sino ** 1.4 + .004 * fr_ * ss(.2, .9, tb), 'vinho', base=lisa_b, vivo=.0026)
casca('manga_barra', np.minimum(mangas, tb - 1.36), .0125 + .036 * sino ** 1.4 + .004 * fr_, 'carmim', base=lisa_b, vivo=.0014)
# --- MANTO curto sobre os ombros, com a lua nas costas
desce = np.where(wb > .5, .30 - tb, 1.) ; barra_m = 1.298 + .050 * frente_ * 1.0 - .055 * np.exp(-(ax / .09) ** 2) * costas_
manto = np.minimum.reduce([z - barra_m, np.where(tb > -.2, .34 - tb, 1.), 1.485 - z, np.where(y < .03, ax - (.060 + .05 * ss(1.44, 1.33, z)), 1.)])
liso_m = media(P, 40); casca('manto', manto, .022 + .010 * ss(1.44, 1.32, z), 'carmim', base=liso_m, vivo=.0032)
casca('manto_o', np.minimum(manto - .012, .030 - manto), .024 + .010 * ss(1.44, 1.32, z), 'vinho', base=liso_m, vivo=.0012)
p = rente(180, 1.375, .030); lua('luacostas', p, (0, 1, .1), (0, 0, 1), .046)
for i, (a_, zz, r_) in enumerate(((163, 1.420, .014), (197, 1.405, .010), (158, 1.350, .009), (203, 1.342, .013))): estrela('estcostas%d' % i, rente(a_, zz, .034), (math.sin(math.radians(a_)), -math.cos(math.radians(a_)), 0), r_)
for s in (-1, 1): p = pele_em(s * .088, 1.400, .036); lua('broche%d' % s, p, (s * .2, -1, .3), (0, 0, 1), .019)
L = np.array([pele_em(x, 1.400 - .040 * (1 - (x / .080) ** 2), .030 - .012 * (1 - (x / .080) ** 2)) for x in np.linspace(-.080, .080, 30)]); [esfera('elo%d' % i, p, .0034, 'ouro', .0006) for i, p in enumerate(reamostra(L, False, .011, 3))]
# gola alta, aberta na frente
G = []
for h in np.linspace(0, 1, 8):
    lin_ = []
    for az in np.linspace(38, 322, 60):
        a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, J['Neck'][1] if 'Neck' in J else .02, 1.462]); h_ = ARV.ray_cast(Vector(q + r_ * .35), Vector(-r_)); d = (np.array(h_[0]) - q) @ r_ if h_[0] else .07
        d = min(d, .085); lin_.append(q + r_ * (d + .016 + .026 * h ** 1.4) + [0, 0, -.012 + h * (.070 - .022 * ss(75, 38, min(az, 360 - az)))])
    G.append(lin_)
G = np.array(G); malha('gola', G, 'vinho', grossa=.004); tubo('gola_v', G[-1], .0024, 'ouro')
# --- CALÇA escura, saia do casaco comprida e aberta na frente
lisa = media(P, 60); folga = .010 + .006 * ss(.55, .75, z) * ss(.95, .85, z); casca('calca', np.minimum.reduce([tronco * .16 + .012, .985 - z, z - .30]), folga, 'noite', base=lisa)
_s = _an[_an.index('def saia('):_an.index('def barra_fora(')]; AZ0 = 0.; CINT = .985; exec(_s.replace('.0021', '.0026').replace('ss(.40, 1.05, q) ** .9', '(.42 + .58 * ss(.0, .9, q))'))
fundo_ = lambda a: .455 - .10 * (.5 - .5 * math.cos(math.radians(a))) - .012 * math.cos(math.radians(a * 7))
saia('aba_casaco', fundo_, 1.6, .036, CARM, 15, .016, 46.); saia('forro', lambda a: fundo_(a) + .020, .4, .030, MARF, 15, .010, 41.)
# abre desde o cinto: por baixo se vê a calça
def na_saia(az, zz, d):
    B_ = BVHTree.FromPolygons([tuple(v.co) for v in O['aba_casaco'].data.vertices], [p.vertices[:] for p in O['aba_casaco'].data.polygons]); a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, -.01, zz]); h_ = B_.ray_cast(Vector(q + r_ * .8), Vector(-r_)); return np.array(h_[0]) + r_ * d, r_
CONST = [(100, .60), (84, .665), (108, .72), (128, .655), (146, .70)]; pts = []                              # constelação na lateral e atrás
for lado in (1, -1):
    pts = []
    for i, (az, zz) in enumerate(CONST): p, r_ = na_saia(lado * az, zz - .08, .006); estrela('const%d%d' % (lado, i), p, r_, (.022, .013, .017, .012, .020)[i]); pts.append((lado * az, zz - .08))
    for i in range(len(pts) - 1): tubo('traco%d%d' % (lado, i), np.array([na_saia(pts[i][0] + (pts[i + 1][0] - pts[i][0]) * t, pts[i][1] + (pts[i + 1][1] - pts[i][1]) * t, .004)[0] for t in np.linspace(.12, .88, 10)]), .0010, 'ouro', esp=0)
casca('cinto', np.minimum.reduce([tronco * .16 + .012, 1.016 - z, z - .950]), .0215, 'couro', vivo=.0022); p = rente(0, .985, .026); lua('fivela', p, (0, -1, 0), (0, 0, 1), .030)
L = reamostra(np.array([rente(a, .946 - .022 * math.sin(math.radians(a - 60)), .040) for a in range(-180, 180, 6)]), True, .008, 6); tubo('cinto2', L, .0070, 'couro', True)
# livro de feitiços no quadril direito e frascos no esquerdo
def caixa(nome, c_, r_, w, h, t, m):
    l = np.array([-r_[1], r_[0], 0]); u = np.array([0, 0, 1.]); V = [c_ + l * a * w + u * b * h + r_ * e * t for e in (-1, 1) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; objeto(nome, np.array(V), [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], m, .0014, liso=False)
az = -72; r_ = np.array([math.sin(math.radians(az)), -math.cos(math.radians(az)), 0]); b_ = na_saia(az, .870, .026)[0]; caixa('livro', b_, r_, .050, .066, .017, 'carmim'); caixa('folhas', b_ + np.array([-r_[1], r_[0], 0]) * .003, r_, .050, .062, .012, 'marfim'); lua('lualivro', b_ + r_ * .020, r_, (0, 0, 1), .021)
for i, e in enumerate((-.030, .030)): q = b_ + np.array([-r_[1], r_[0], 0]) * e; tubo('alca%d' % i, np.array([q + r_ * .019 + [0, 0, -.066], q + r_ * .021 + [0, 0, .03], q + r_ * .010 + [0, 0, .09]]), .0042, 'couro')
for i, az in enumerate((62, 78)):
    p, r_ = na_saia(az, .895 - .012 * i, .022); esfera('frasco%d' % i, p, .017, 'gema', esc=(1, 1, 1.25)); esfera('rolha%d' % i, p + [0, 0, .024], .0075, 'ouro'); tubo('fio%d' % i, np.array([p + [0, 0, .028], p + [0, 0, .05] - r_ * .008, p + [0, 0, .072] - r_ * .012]), .0014, 'ouro', esp=0)
# --- BOTAS altas, sem salto, com dobra roxa e fivelas
_k = open(AQUI_J + '/../corticeira/desenho.py', encoding='utf-8').read(); bo = _k[_k.index('fr = ss(.03, -.05, y)'):_k.index('# --- LUVAS')].replace("'marfim'", "'carmim'")
exec(bo[:bo.index('    k_ = J[Ld')] + bo[bo.index('    from mathutils.geometry'):])
for s, Ld in ((1, 'Left'), (-1, 'Right')):
    for i, zz in enumerate((.193, .300)): h_ = ARV.ray_cast(Vector((s * .4, J[Ld + 'Leg'][1] + .01, zz)), Vector((-s, 0, 0))); lua('luabota%d%d' % (s, i), np.array(h_[0]) + [s * .019, 0, 0], (s, 0, 0), (0, 0, 1), .015)
casca('correia2', np.minimum(.312 - z, z - .288), .0155, 'couro', vivo=.0014)
# --- LUVAS sem dedos, com a lua no dorso
casca('luva', np.minimum(wb - .5, np.minimum(tb - 1.30, 2.36 - tb)), .0040, 'noite', vivo=.0018); casca('punho', np.minimum.reduce([wb - .5, tb - 1.78, 1.96 - tb]), .0080, 'carmim', vivo=.0018)
# --- CHAPÉU de mago: aba larga e pesada, copa amassada que cai para trás
hc = O['Kaya_Cabelo']; XH = np.array([v.co[:] for v in hc.data.vertices]); BASE = 1.700; anel_ = XH[np.abs(XH[:, 2] - BASE) < .02]; print('[cab]', XH.min(0), XH.max(0), anel_.min(0), anel_.max(0))
cx, cy = 0., float((anel_[:, 1].min() + anel_[:, 1].max()) / 2); rx, ry = float(np.percentile(np.abs(anel_[:, 0]), 92)) + .004, float((np.percentile(anel_[:, 1], 96) - np.percentile(anel_[:, 1], 4)) / 2) + .008
f_ = ss(BASE - .035, BASE + .005, XH[:, 2]); raio_ = np.hypot(XH[:, 0] / rx, (XH[:, 1] - cy) / ry); enc = np.where(raio_ > .93, .93 / np.maximum(raio_, 1e-6), 1.) * f_ + (1 - f_); teto = np.minimum(XH[:, 2], BASE + .10)
hc.data.vertices.foreach_set('co', np.stack([XH[:, 0] * enc, cy + (XH[:, 1] - cy) * enc, np.where(XH[:, 2] > BASE, teto, XH[:, 2])], 1).astype(np.float32).ravel())
ch = _an[_an.index('INC = math'):_an.index('# cachos de jacarand')].replace('w = .150 * f_', 'w = .178 * f_').replace('.014 * np.sin(2 * a + .9)', '.022 * np.sin(2 * a + .9)').replace("[(0, 0, 0), (0, .004, .15), (.018, .035, .245), (.075, .135, .262)]", "[(0, 0, 0), (0, -.005, .17), (-.020, .055, .285), (-.095, .200, .255)]").replace('.0045 * math.sin(t * 21)', '.0055 * math.sin(t * 19)').replace('+ .02, amassa', '+ .02, amassa').replace('for i, (gr, li, t_) in enumerate(((52, 4, .046), (74, 7, .036), (34, 7, .028)))', 'for i, (gr, li, t_) in enumerate(((58, 5, .034),))')
_c = CARM[:]; CARM[:] = [np.array(lin(h)) for h in ('4a2f96', '7a58d2', 'a98bf0')]; exec(ch); CARM[:] = _c
p, r_ = lado_(24, 5, .006); estrela('estch', p, r_, .016); p, r_ = lado_(-52, 5, .006); estrela('estch2', p, r_, .012)
