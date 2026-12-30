"""a58: calcula os ossos finos da Anahí: 82 de músculo no corpo e os do rosto. Lê a53.blend, a30.npz e a31.npz; grava Tools/Anahi/ossos.json (lugar e
movimento de cada osso, lido por an_ossos.py em toda exportação) e Builds/anahi/a58_rosto.npz (pesos do rosto e quanto cada expressão move cada osso).
blender -b --factory-startup -P Tools/Anahi/a58_ossos.py      (30 s; só é preciso se mudar o corpo, o rosto, an_porte.py ou as tabelas daqui)

Regra de todo osso daqui: é filho do osso de quem toma peso. Parado no lugar, a malha sai igual à de antes, ponto por ponto; só o deslocamento dele deforma.
Músculo: (nome, eixo, altura no eixo, para onde olha, raio ao longo, raio em volta, {sinal: (para fora, ao longo do eixo, para o lado de fora do corpo, para cima)} em mm).
Os sinais (cotovelo, braco_alto...) são medidos no jogo por BodyMuscles.cs, de 0 a 1."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, an_porte, kaya_util as U, bpy, json, heapq, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
t0 = time.time()
def diz(*a): print('[a58]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a53.blend'); O = bpy.data.objects; arm = O['Anahi']
J0 = {k: np.array(v) for k, v in json.load(open(A.OUT + '/a20_rig.json', encoding='utf-8'))['juntas'].items()}
an_porte.aplica(arm, J0, ossos=False); J = {b.name: np.array(b.head_local) for b in arm.data.bones}
c = O['Anahi_Corpo']; X = U.co(c); F = U.tris(c)[0]; W, g = U.matriz_pesos(c); g = list(g)
# a garganta de cima é da malha do rosto: entra junto, só a pele
r_ = O['Anahi_Rosto']; nr = len(np.load(A.OUT + '/a30.npz')['X']); Wr, gr_ = U.matriz_pesos(r_); Fr = U.tris(r_)[0]; Fr = Fr[(Fr < nr).all(1)]; W2 = np.zeros((nr, len(g)), W.dtype)
for j, k in enumerate(gr_):
    if k in g: W2[:, g.index(k)] = Wr[:nr, j]
    else: assert not Wr[:nr, j].any(), k
F = np.vstack([F, Fr + len(X)]); X = np.vstack([X, U.co(r_)[:nr]]); W = np.vstack([W, W2]); bv = BVHTree.FromPolygons([tuple(p) for p in X], [tuple(map(int, f)) for f in F])
# ------------------------------------------------------------------------------------------------ corpo
V = np.array; fr, tr, ci = V([0, -1., 0]), V([0, 1., 0]), V([0, 0, 1.]); fora = V([1., 0, 0])         # tudo escrito para o lado esquerdo dela (x > 0)
def P(*p): return V(p, float)
LADO = [
    # ombro, peito e costas
    ('ShoulderTrap', ('Neck', 'Arm'), .42, (0, .5, .85), .055, .045, dict(braco_alto=(5, -4, 0, 0))),
    ('ShoulderCollar', ('Neck', 'Arm'), .46, (0, -1, .25), .055, .035, dict(braco_alto=(0, 0, 0, 5), braco_frente=(3, 0, 0, 0))),
    ('ShoulderBlade', P(.078, .03, 1.335), 0, (0, 1, 0), .070, .055, dict(braco_alto=(1, 0, 8, 4), braco_frente=(2, 0, 9, 0), braco_tras=(4, 0, -5, 0))),
    ('ShoulderDelt', ('Arm', 'ForeArm'), .10, (.85, 0, .5), .060, .055, dict(braco_alto=(3, -5, 0, 0), braco_frente=(2, 0, 0, 0))),
    ('ShoulderRear', ('Arm', 'ForeArm'), .08, (.35, 1, .1), .055, .045, dict(braco_tras=(4, 0, 0, 0), braco_frente=(-2, 0, 0, 0))),
    ('ShoulderPec', P(.100, 0, 1.352), 0, (0, -1, 0), .055, .050, dict(braco_alto=(0, 0, 3, 6), braco_frente=(3, 0, -4, 0), braco_tras=(-1, 0, 4, 0))),
    ('Chest', P(.066, 0, 1.296), 0, (0, -1, 0), .060, .060, dict(braco_alto=(0, 0, 0, 6), respira=(2.2, 0, 0, .8))),
    ('ChestUnder', P(.062, 0, 1.245), 0, (.1, -1, 0), .045, .055, dict(braco_alto=(0, 0, 0, 4), respira=(1.8, 0, 0, 0))),
    ('AxillaFront', P(.085, 0, 1.315), 0, (.8, -.6, 0), .045, .040, dict(braco_alto=(1, 0, 0, 5), braco_frente=(2, 0, -2, 0))),
    ('Lat', P(.060, .02, 1.275), 0, (.9, .45, 0), .075, .055, dict(braco_alto=(2, 0, 0, 8), braco_tras=(3, 0, 0, 0), respira=(1.2, 0, 0, 0))),
    ('LatLow', P(.050, .02, 1.195), 0, (.85, .5, 0), .070, .055, dict(braco_alto=(0, 0, 0, 5), respira=(1.2, 0, 0, 0))),
    # braço
    ('ArmBiceps', ('Arm', 'ForeArm'), .42, (-.15, -1, 0), .080, .040, dict(cotovelo=(5, -6, 0, 0))),
    ('ArmBicepsLow', ('Arm', 'ForeArm'), .70, (-.1, -1, 0), .060, .035, dict(cotovelo=(2, -6, 0, 0))),
    ('ArmTriceps', ('Arm', 'ForeArm'), .46, (.1, 1, 0), .085, .040, dict(cotovelo=(-2.5, 4, 0, 0), braco_tras=(3, 0, 0, 0))),
    ('ElbowPoint', ('ForeArm', 'Hand'), .0, (.25, 1, 0), .035, .030, dict(cotovelo=(4, 0, 0, 0))),
    ('ElbowCrease', ('ForeArm', 'Hand'), .0, (-.2, -1, 0), .035, .030, dict(cotovelo=(-2, 0, 0, 0))),
    ('ForeArmBrachio', ('ForeArm', 'Hand'), .14, (.7, -.7, 0), .055, .032, dict(cotovelo=(3, 3, 0, 0), mao_fecha=(1, 0, 0, 0))),
    ('ForeArmFlexor', ('ForeArm', 'Hand'), .27, (-.7, -.5, 0), .065, .032, dict(cotovelo=(1.5, 0, 0, 0), mao_fecha=(2, -2, 0, 0))),
    ('ForeArmExtensor', ('ForeArm', 'Hand'), .27, (.5, .85, 0), .065, .032, dict(cotovelo=(1.5, 0, 0, 0), mao_fecha=(1.5, 0, 0, 0))),
    # quadril e coxa
    ('Glute', P(.080, .02, .950), 0, (.1, 1, 0), .075, .070, dict(quadril_flete=(-3, 0, 2, -6), quadril_estende=(5, 0, 0, 3))),
    ('HipCrest', P(.060, 0, 1.030), 0, (.85, -.5, 0), .055, .050, dict(quadril_flete=(1.5, 0, 0, 2), quadril_abre=(-2.5, 0, 0, 3))),
    ('UpLegFold', ('UpLeg', 'Leg'), .10, (.15, 1, 0), .060, .055, dict(quadril_flete=(-2, 3, 0, 0), quadril_estende=(3, -2, 0, 0))),
    ('UpLegGroin', ('UpLeg', 'Leg'), .08, (-.35, -1, 0), .055, .045, dict(quadril_flete=(-3, 2, 0, 0), quadril_abre=(2, 0, 0, 0))),
    ('UpLegQuad', ('UpLeg', 'Leg'), .36, (.15, -1, 0), .120, .060, dict(quadril_flete=(3.5, -3, 0, 0), joelho=(-3, 5, 0, 0))),
    ('UpLegQuadLow', ('UpLeg', 'Leg'), .70, (.05, -1, 0), .090, .050, dict(joelho=(-2, 5, 0, 0))),
    ('UpLegInner', ('UpLeg', 'Leg'), .30, (-1, .1, 0), .110, .050, dict(quadril_abre=(3, 0, 0, 0), quadril_flete=(2, 0, 0, 0))),
    ('UpLegOuter', ('UpLeg', 'Leg'), .36, (1, 0, 0), .120, .055, dict(quadril_flete=(2, 0, 0, 0), quadril_abre=(3, -3, 0, 0))),
    ('UpLegHam', ('UpLeg', 'Leg'), .42, (0, 1, 0), .120, .060, dict(joelho=(5, -4, 0, 0), quadril_flete=(-3, 3, 0, 0))),
    # joelho, canela e pé
    ('KneeCap', ('Leg', 'Foot'), .0, (0, -1, 0), .045, .038, dict(joelho=(4, 0, 0, 0))),
    ('KneeBack', ('Leg', 'Foot'), .0, (0, 1, 0), .045, .040, dict(joelho=(-2.5, 0, 0, 0))),
    ('LegShin', ('Leg', 'Foot'), .12, (0, -1, 0), .055, .035, dict(joelho=(2.5, 0, 0, 0), pe_dobra=(1.5, 0, 0, 0))),
    ('LegCalfIn', ('Leg', 'Foot'), .26, (-.5, 1, 0), .085, .038, dict(pe_ponta=(4, -5, 0, 0), pe_dobra=(-2, 4, 0, 0), joelho=(2, -2, 0, 0))),
    ('LegCalfOut', ('Leg', 'Foot'), .24, (.55, 1, 0), .080, .038, dict(pe_ponta=(3.5, -5, 0, 0), pe_dobra=(-2, 4, 0, 0), joelho=(2, -2, 0, 0))),
    ('LegAchilles', ('Leg', 'Foot'), .80, (0, 1, 0), .065, .028, dict(pe_ponta=(2, -2, 0, 0), pe_dobra=(-1.5, 2, 0, 0))),
    ('AnkleFront', ('Leg', 'Foot'), .96, (0, -1, 0), .035, .030, dict(pe_dobra=(2, 0, 0, 0), pe_ponta=(1.5, 0, 0, 0))),
    ('FootInstep', ('Foot', 'ToeBase'), .52, (0, -.3, 1), .045, .032, dict(pe_ponta=(2, 0, 0, 0))),
    ('NeckCord', ('Neck', 'Head'), .62, (.75, -.75, 0), .050, .028, dict(vira_contra=(2.5, 0, 0, 0))),
]
MEIO = [
    ('SpineBelly', P(0, 0, 1.075), (0, -1, 0), .070, .070, dict(respira=(2, 0, 0, 0), dobra=(2.5, 0, 0, 0))),
    ('Spine1Front', P(0, 0, 1.180), (0, -1, 0), .065, .065, dict(respira=(2.2, 0, 0, 0), dobra=(-2.5, 0, 0, 0))),
    ('Spine2Front', P(0, 0, 1.345), (0, -1, 0), .060, .045, dict(respira=(2, 0, 0, 1.5))),
    ('SpineBack', P(0, 0, 1.075), (0, 1, 0), .070, .060, dict(dobra=(2.5, 0, 0, 0))),
    ('Spine1Back', P(0, 0, 1.190), (0, 1, 0), .070, .055, dict(dobra=(3, 0, 0, 0))),
    ('Spine2Back', P(0, 0, 1.365), (0, 1, 0), .060, .045, dict(dobra=(2.5, 0, 0, 0), braco_frente=(1.5, 0, 0, 0))),
    ('NeckFront', ('Neck', 'Head'), (0, -1, 0), .040, .030, dict(engole=(0, 0, 0, 5))),
    ('NeckBack', ('Neck', 'Head'), (0, 1, 0), .040, .035, dict(dobra=(1.5, 0, 0, 0))),
]
# Nas medidas acima, anatômicas, braço e perna mal se viam na luz de desenho: estes andam mais. Tronco e quadril ficam como estão. Só muda ossos.json e anahi_rig.json, não a malha.
GANHO = dict(ShoulderDelt=1.4, ArmBiceps=1.6, ArmBicepsLow=1.6, ArmTriceps=1.4, ForeArmBrachio=1.8, ForeArmFlexor=1.8, ForeArmExtensor=1.8, UpLegQuad=1.5, UpLegQuadLow=1.5, UpLegHam=1.5, LegCalfIn=1.9, LegCalfOut=1.9, LegAchilles=1.3)
def un(v): return V(v, float) / np.linalg.norm(v)
musculos = []
def musculo(nome, eixo, t, olha, ra, rc, mov, l, lado):
    olha = un(V(olha, float) * [l, 1, 1])
    if isinstance(eixo, tuple):
        a, b = [J[k if k in J else lado + k] for k in eixo]; cen = a + (b - a) * t; ax = un(b - a); fo = un(olha - ax * (olha @ ax))
    else: cen, ax, fo = eixo * [l, 1, 1], ci, olha
    h = bv.ray_cast(Vector(cen), Vector(fo)); assert h[0] is not None and h[3] < .20, (nome, h)
    p = np.array(h[0]); q = X - p; na = q @ ax; d = np.sqrt((na / ra) ** 2 + ((q - np.outer(na, ax)) ** 2).sum(1) / rc ** 2); k = np.where(d < 1, (1 - d * d) ** 2, 0)
    tot = k @ W; dono = g[int(np.argmax(tot))]
    if 'Neck' in nome: dono = 'Neck'
    forca = min(2., 1 / max((k * W[:, g.index(dono)]).max(), .01))        # o osso só leva a parte do pai: anda mais para a pele andar o que a tabela pede
    vs = {s: forca * GANHO.get(nome, 1) * (fo * o_ + ax * ao + fora * l * la + ci * al) for s, (o_, ao, la, al) in mov.items()}
    musculos.append(dict(osso=lado + nome, pai=dono, lado={1: 'E', -1: 'D', 0: ''}[l if lado else 0], lugar=p.round(5).tolist(), eixo=ax.round(5).tolist(), raios=[ra, rc], move={s: (v / 1000).round(5).tolist() for s, v in vs.items()})); print('[a58] %-22s de %-18s cobre %.0f%% do alcance; anda x%.2f' % (lado + nome, dono, 100 * tot[g.index(dono)] / tot.sum(), forca))
for m in LADO:
    for lado, l in (('Left', 1), ('Right', -1)): musculo(*m, l, lado)
for nome, eixo, olha, ra, rc, mov in MEIO: musculo(nome, eixo, .55, olha, ra, rc, mov, 1, '')
diz('%d músculos' % len(musculos))
# ------------------------------------------------------------------------------------------------ rosto (espaço de antes do porte, como a30 e a31)
z, y = np.load(A.OUT + '/a30.npz'), np.load(A.OUT + '/a31.npz'); S, T = float(z['S']), z['T']; XF, FF, rot, um, lado_, par = z['X'], z['F'], z['rot'], z['um'].astype(int), z['lado'], z['par']; n = len(XF); par = np.where(par < 0, np.arange(n), par); u = (XF - T) / S
XT, FT, qual, XR = y['XT'], y['FT'], y['qual'], y['XR']; NM, NB, M, MS = [int(z[k]) for k in ('NM', 'NB', 'M', 'MS')]
bf = BVHTree.FromPolygons([tuple(p) for p in u], [tuple(map(int, f)) for f in FF]); ang = {}       # nome: vértice da pele
def anel(r, i, l): k = np.nonzero((rot == r) & (um == i) & ((lado_ == l) | (lado_ == 0)))[0]; assert len(k), (r, i, l); return int(k[0])
def frente(x, zz, de=(0, -1.)):
    """o ponto da pele visto de frente (ou de lado: de = direção de onde se olha, no plano do chão)"""
    d = V([de[0], de[1], 0]) / np.hypot(*de); 
    for _ in range(14):
        h = bf.ray_cast(Vector(V([x, 0, zz]) + d * 1.2), Vector(-d))
        if h[0] is not None: break
        x *= .97                                     # passou do contorno do rosto: entra até achar pele
    assert h[0] is not None, (x, zz)
    k = FF[h[2]]; k = k[rot[k] == 0] if (rot[k] == 0).any() else k; return int(k[np.argmin(np.linalg.norm(u[k] - np.array(h[0]), axis=1))])
for l, s in ((1, 'L'), (-1, 'R')):
    esp = lambda v: v if l == 1 else int(par[v])
    for q in range(8):
        i = int(round((MS * q / 4) if q <= 4 else MS + (M - MS) * (q - 4) / 4)) % M; ang['FaceLid%s%02d' % (s, q)] = anel(3, i, l); ang['FaceSocket%s%02d' % (s, q)] = anel(11, i, l)
    for q, i in enumerate((4, 8, 11)):         # do meio ao canto, em cima e embaixo (NB é o canto)
        for k_, r in (('Edge', 30), ('', 26), ('In', 21)): ang['FaceLip%sUp%s%d' % (k_, s, q)] = anel(r, i, l); ang['FaceLip%sLow%s%d' % (k_, s, q)] = anel(r, NB + (NM - 1 - NB) - (i if i < 11 else 11) , l)
    for k_, r in (('Edge', 30), ('', 26), ('In', 21)): ang['FaceLip%sCorner%s' % (k_, s)] = anel(r, NB, l)
    def pts(nome, lista, **kw):
        for q, p in enumerate(lista): ang['%s%s%d' % (nome, s, q)] = esp(frente(p[0], p[1], p[2] if len(p) > 2 else (0, -1.)))
    pts('FaceBrow', [(.095, .395), (.150, .404), (.205, .410), (.260, .409), (.312, .397)]); pts('FaceBrowTop', [(.130, .455), (.250, .460)])
    pts('FaceMouth', [(.055, .045), (.105, .028), (.155, -.028), (.125, -.095), (.062, -.128)])
    pts('FaceFold', [(.082, .075), (.150, .062), (.205, -.015), (.185, -.100), (.115, -.165), (.050, -.195)])
    pts('FaceCheek', [(.135, .135), (.200, .130), (.270, .130), (.205, .068), (.270, .050), (.330, .095), (.262, -.045), (.320, -.010), (.235, -.120), (.300, -.090)])
    pts('FacePouch', [(.140, .180), (.245, .175)])
    pts('FaceJaw', [(.110, -.210), (.200, -.180), (.290, -.150), (.360, -.060, (.8, -.6)), (.400, .060, (1., -.2))])
    pts('FaceNose', [(.050, .092), (.045, .165), (.064, .080)])
    pts('FaceForehead', [(.110, .530), (.230, .540), (.345, .500), (.130, .660), (.280, .650), (.140, .780), (.400, .380, (.9, -.4)), (.420, .240, (.95, -.3))])
    pts('FaceEar', [(.46, .30, (1., 0.)), (.46, .16, (1., 0.)), (.46, .04, (1., 0.))])
for nome, lista in (('FaceNose', [(0, .300), (0, .225), (0, .160), (0, .100), (0, .071)]), ('FaceForehead', [(0, .440), (0, .590), (0, .740)])):
    for q, p in enumerate(lista): ang['%sC%d' % (nome, q)] = frente(*p)
ang['FacePhiltrum'] = frente(0, .042); ang['FaceChinUp'] = frente(0, -.130); ang['FaceChin'] = frente(0, -.178); m_ = np.nonzero((np.abs(u[:, 0]) < .006) & (rot == 0))[0]
for nome, p in (('FaceChinUnder', (0, -.375, -.216)), ('FaceThroat', (0, -.215, -.170))): ang[nome] = int(m_[np.argmin(np.linalg.norm(u[m_] - p, axis=1))])
for k_, r in (('Edge', 30), ('', 26), ('In', 21)): ang['FaceLip%sUpC' % k_] = anel(r, 0, 1); ang['FaceLip%sLowC' % k_] = anel(r, NM - 1, 1)
nomes = list(ang); iv = np.array([ang[k] for k in nomes]); dup = [nomes[i] for i in range(len(iv)) if (iv == iv[i]).sum() > 1]; assert not dup, dup; nb = len(nomes)
espelho = np.array([nomes.index(k) if (k := next((a + 'R' + b for a, b in [(q[:i], q[i + 1:]) for i in range(4, len(q)) if q[i] == 'L' and (i + 1 == len(q) or q[i + 1:].isdigit())] if a + 'R' + b in ang), None)) else -1 for q in nomes])
for i, e in enumerate(espelho):
    if e >= 0: iv[e] = par[iv[i]]
diz('%d ossos na pele do rosto' % nb)
# distância andando pela malha: os lábios e as pálpebras se encostam sem se misturar. O saco da boca entra soldado ao lábio
aro = 261; Z = np.vstack([XF, XT[:aro]]); FZ = np.vstack([FF, FT[(FT < aro).all(1)] + n]); m = len(Z)
ch = {}; so = np.arange(m)
for i, p in enumerate(map(tuple, np.round(Z / 2e-5).astype(int))):
    if i >= n and p in ch: so[i] = ch[p]
    else: ch.setdefault(p, i)
for i in range(n, n + 52): so[i] = int(np.argmin(np.linalg.norm(XF - Z[i], axis=1)))        # a primeira volta do saco é a borda de dentro do lábio
FZ = so[FZ]; E = np.unique(np.sort(np.concatenate([FZ[:, [0, 1]], FZ[:, [1, 2]], FZ[:, [2, 0]]]), 1), axis=0); E = E[E[:, 0] != E[:, 1]]
# atalhos por cima de cada aresta (a diagonal do outro lado): a distância fica mais redonda
da = {}
for f in FZ:
    for a, b, c_ in ((f[0], f[1], f[2]), (f[1], f[2], f[0]), (f[2], f[0], f[1])): da.setdefault((min(a, b), max(a, b)), []).append(int(c_))
D2 = np.array([v for v in da.values() if len(v) == 2 and v[0] != v[1]]); EE = np.vstack([E, np.sort(D2, 1)]); L = np.linalg.norm(Z[EE[:, 0]] - Z[EE[:, 1]], axis=1); viz = [[] for _ in range(m)]
for (a, b), l in zip(EE.tolist(), L.tolist()): viz[a].append((b, l)); viz[b].append((a, l))
def dist(s, lim):
    d = np.full(m, np.inf); d[s] = 0; h = [(0., int(s))]
    while h:
        a, v = heapq.heappop(h)
        if a > d[v]: continue
        for w_, l in viz[v]:
            q = a + l
            if q < d[w_] and q < lim: d[w_] = q; heapq.heappush(h, (q, w_))
    return d
DI = np.stack([dist(s, .075) for s in iv]); esp_ = np.sort(np.where(np.isfinite(DI[:, iv]), DI[:, iv], .075), 1)[:, 1:4].mean(1); raio = np.clip(1.75 * esp_, .006, .048); diz('distâncias; raio de %.1f a %.1f mm' % (raio.min() * 1000, raio.max() * 1000))
K = np.where(DI < raio[:, None], (1 - np.minimum(DI / raio[:, None], 1) ** 2) ** 2, 0).T
gr = np.bincount(E.ravel(), minlength=m).astype(float); gr[gr == 0] = 1
for _ in range(3): K = .5 * K + .5 * np.stack([np.bincount(E[:, 0], K[E[:, 1], j], m) + np.bincount(E[:, 1], K[E[:, 0], j], m) for j in range(nb)], 1) / gr[:, None]
K = K[so]; K[:n] = .5 * (K[:n] + K[par][:, np.where(espelho >= 0, espelho, 0)] * (espelho >= 0) + 0) if False else K[:n]
# três ossos por ponto, tirando de todos o tamanho do quarto: quem entra ou sai da conta entra ou sai em zero, sem degrau. O resto do peso é da cabeça
o4 = np.sort(K, 1)[:, -4][:, None]; K = np.maximum(K - o4, 0); K /= (K.sum(1) + .035)[:, None]
rosto = O['Anahi_Rosto']; WR, gR = U.matriz_pesos(rosto); gR = list(gR); cab = WR[:, gR.index('Head')]; N = len(WR); assert N == n + len(XT) + len(XR)
WF = np.zeros((N, nb + 5)); WF[:n + aro, :nb] = K; soltos = ['FaceTeethUp', 'FaceTeethLow', 'FaceTongue0', 'FaceTongue1', 'FaceTongue2']; q = np.r_[np.full(n, -1), qual, np.full(len(XR), -1)]
WF[q == 1, nb] = 1; WF[q == 2, nb + 1] = 1; k = np.nonzero(q == 3)[0]; yy = np.r_[XF, XT, XR][k, 1]; t = np.clip((yy.max() - yy) / np.ptp(yy), 0, 1); WF[k, nb + 2] = np.clip(1 - 2 * t, 0, 1); WF[k, nb + 3] = 1 - np.abs(2 * t - 1); WF[k, nb + 4] = np.clip(2 * t - 1, 0, 1)
# o fundo do saco da boca vai com os dentes de baixo, embaixo
k = np.nonzero(q == 0)[0]; ff = np.clip(y['tfu'], 0, 1); bx = np.clip(.5 - (((XT[:aro] - T) / S)[:, 2] - float(z['lz'])) / .05, 0, 1); WF[k] *= (1 - ff)[:, None]; WF[k, nb + 1] += ff * bx;
# cílios, traço e sobrancelha: os pesos do ponto da pele em que assentam
Xq = np.r_[XF][:, :]; ra_ = n + len(XT)
for a in range(ra_, N):
    p = XR[a - ra_]; l = np.sign(p[0]); d = np.linalg.norm(XF - p, axis=1) + (XF[:, 0] * l < 0) * 1.; WF[a] = WF[int(np.argmin(d))]
taper = np.clip((cab - .90) / .10, 0, 1); taper = taper * taper * (3 - 2 * taper); WF *= taper[:, None]
outros = 1 - cab; aperta = np.clip(outros / .02, 0, 1)[:, None]; o3 = np.sort(WF, 1)[:, -3][:, None]; WF = np.where(WF > 0, np.maximum(WF - aperta * o3, 0), 0); WF[(cab < 1 - 1e-5) & ((WF > 0).sum(1) > 2)] = [0]          # quem perdeu tudo aqui é conferido abaixo
WF[WF < .004] = 0; assert (WF > 0).sum(1).max() <= 4
# ---- quanto cada expressão move cada osso: mínimos quadrados sobre a malha inteira; o que sobra continua sendo forma
nf = [str(s) for s in y['nomes']]; D = np.concatenate([y['D'], y['DT'], y['DR']], 1).astype(float); H = WF.T @ WF; lam = .02 * np.eye(len(H)) * np.diag(H)[np.diag(H) > 0].mean() * .05
B = np.linalg.solve(H + lam, np.einsum('vb,svc->sbc', WF, D).transpose(1, 0, 2).reshape(len(H), -1)).reshape(len(H), len(nf), 3).transpose(1, 0, 2)
B[np.linalg.norm(B, axis=2) < 5e-5] = 0; R = D - np.einsum('vb,sbc->svc', WF, B)
for i, s in enumerate(nf):
    a, b = np.linalg.norm(D[i], axis=1), np.linalg.norm(R[i], axis=1)
    if not s.endswith('Right'): print('[a58] %-20s %5.1f mm; os ossos fazem %3.0f%%, sobra no máximo %.1f mm; %d ossos' % (s, a.max() * 1000, 100 * (1 - np.sqrt((b ** 2).sum() / max((a ** 2).sum(), 1e-12))), b.max() * 1000, (np.linalg.norm(B[i], axis=1) > 0).sum()))
tudo = nomes + soltos; lug = np.vstack([XF[iv]] + [[XT[qual == 1].mean(0)], [XT[qual == 2].mean(0)]] + [[(lambda P_: P_[np.argmin(np.abs((P_[:, 1].max() - P_[:, 1]) / np.ptp(P_[:, 1]) - t_))])(XT[qual == 3])] for t_ in (.0, .5, 1.)]); lug = lug * [1, 1, 1]; lug[-3:, 0] = 0
a, b = np.linalg.norm(D, axis=2), np.linalg.norm(R, axis=2); diz('rosto: %d ossos, fazem %.0f%% das expressões; peso da cabeça na frente do rosto %.2f' % (len(tudo), 100 * (1 - np.sqrt((b ** 2).sum() / (a ** 2).sum())), 1 - WF[:n][(rot == 0) & (u[:, 1] < -.35)].sum(1).mean()))
np.savez_compressed(A.OUT + '/a58_rosto.npz', W=WF.astype(np.float32), B=B.astype(np.float32), nomes=np.array(tudo), formas=np.array(nf), pele=len(XF))
json.dump(dict(musculos=musculos, rosto=[dict(osso=k, lugar=an_porte.campo(p).round(5).tolist()) for k, p in zip(tudo, lug)]), open(A.RAIZ + '/Tools/Anahi/ossos.json', 'w', encoding='utf-8'), indent=0, ensure_ascii=False)
diz('ossos novos: %d; no esqueleto, %d fora os do cabelo' % (len(musculos) + len(tudo), len(musculos) + len(tudo) + sum(not b.name.startswith('Cabelo') for b in arm.data.bones)))
