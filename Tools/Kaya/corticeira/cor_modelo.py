"""Traje da Corticeira do Kaya, peças do jogo: malha, pesos, UV e o que cada peça cobre.
  blender -b --factory-startup -P Tools/Kaya/corticeira/cor_modelo.py          -> Builds/kaya/corticeira/<peça>.npz e saia.json
As ferramentas (casca, petala, tubo, a superfície da saia, o pé da bota, as máscaras) são trechos de Tools/Anahi/corticeira/cor_modelo.py,
lidos dali e ajustados ao corpo dele; aqui fica só o desenho. A casaca tem nove colunas de ossos: a 00 leva as pontas da faixa."""
import bpy, bmesh, sys, os, math, json, time
RAIZ = 'D:/19 - Zeldexile'; sys.path.insert(0, RAIZ + '/Tools/Kaya')
import kaya_util as U
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from mathutils.geometry import convex_hull_2d
class A: OUT = RAIZ + '/Builds/kaya'; RAIZ = RAIZ
t0 = time.time(); SAI = A.OUT + '/corticeira'; os.makedirs(SAI, exist_ok=True); bpy.ops.wm.open_mainfile(filepath=A.OUT + '/k53.blend'); O = bpy.data.objects
J = {b.name: np.array(b.head_local[:]) for b in O['Kaya'].data.bones}; json.dump({k: v.tolist() for k, v in J.items()}, open(SAI + '/juntas.json', 'w'))
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
def ss(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
FONTE = open(RAIZ + '/Tools/Anahi/corticeira/cor_modelo.py', encoding='utf-8').read()
def trecho(de, ate, *trocas):
    i = FONTE.index(de); s = FONTE[i:FONTE.index(ate, i) if ate else len(FONTE)]
    for a, b in trocas: assert a in s, a; s = s.replace(a, b)
    return s
def geo(V, fs): f = np.cross(V[fs[:, 1]] - V[fs[:, 0]], V[fs[:, 2]] - V[fs[:, 0]]); return unit(np.stack([np.bincount(fs.ravel(), np.repeat(f[:, j], 3), len(V)) for j in range(3)], 1))          # a normal da própria superfície
exec(trecho('# ---------------------------------------------------------------- o corpo', '# ================================================================ PEITORAL', ("O['Anahi_Corpo']", "O['Kaya_Corpo']"), ('(MI == 2).astype(float)', 'MI.astype(float)'),
     ('COL = [0, 38, 68, 100, 140, 180, -140, -100, -68, -38]; NOS = [0., .10, .22, .35, .49, .64]', 'COL = [48, 74, 100, 130, 160, -160, -130, -100, -74]; NOS = [0., .11, .24, .39, .56, .76]'), ('contorno_de(Q, bord, passo, lisa)]', 'contorno_de(Q + Nq * .0011, bord, passo, lisa)]'),
     ("fs = np.vstack([fs, fs[:, ::-1]]); poe(V, fs, no('noite', np.full(fs.shape, .5), np.full(fs.shape, .3)), np.vstack([Wq[i]] * 2), np.vstack([Nq[i]] * 2), 0., alto=alto)", "Na = geo(V, fs); fs = np.vstack([fs, fs[:, ::-1] + 2 * k]); poe(np.vstack([V, V]), fs, no('noite', np.full(fs.shape, .5), np.full(fs.shape, .3)), np.vstack([Wq[i]] * 4), np.vstack([Na, -Na]), 0., alto=alto)")))
lisa = media(P, 160); alisa = ((lisa - P) * N).sum(1); alisa = np.clip(alisa - np.minimum(media(alisa, 200), 0), -.0055, .012)              # quanto o pano passa reto sobre as covas do corpo
def cinta(C, R_, h, W, sw='vinho', fora=.0058, fundo=.002):
    """uma fita em pé, fechada em anel: C (k,3) o meio, R_ (k,3) para fora"""
    k = len(C); perfil = np.array([(0, -h), (fora * .75, -h * .92), (fora, 0), (fora * .75, h * .92), (0, h), (-fundo, h * .9 if fundo > .01 else 0)])
    for parte, dentro in ((perfil[:5], False), (perfil[[4, 5, 0]], True)):        # por fora e por dentro separados: cada lado com a sua normal
        m = len(parte); V = (C[:, None] + R_[:, None] * parte[None, :, :1] + np.array([0, 0, 1.]) * parte[None, :, 1:]).reshape(-1, 3); fs = []
        for i in range(k):
            for j in range(m - 1): a, b, c_, d = i * m + j, ((i + 1) % k) * m + j, ((i + 1) % k) * m + j + 1, i * m + j + 1; fs += [(a, b, c_), (a, c_, d)]
        fs = np.array(fs); q = geo(V, fs); fs = fs if ((q[::m] * R_).sum() > 0) != dentro else fs[:, ::-1]; poe(V, fs, no(sw, np.full(fs.shape, .5), np.full(fs.shape, .5)), np.repeat(W, len(V), 0), geo(V, fs), .5)

# ================================================================ PEITORAL: colete aberto no peito
PECA = 'peitoral'; exec(open(os.path.dirname(os.path.abspath(__file__)) + '/campos.py', encoding='utf-8').read())
tr_ = (.5 - media(wb, 25)) * .16 + .018; colete, lapela = campos_colete(P, tr_, J['LeftArm'][0]); folga = .0070 + .0032 * ss(-.0012, .0012, lapela)
Wc = Wb.copy(); q = [i for i in ibr] + [IO['LeftShoulder'], IO['RightShoulder']]; k = 1 - .35 * ss(1.18, 1.24, z)[:, None] * ss(1.40, 1.32, z)[:, None]; tira = Wc[:, q] * (1 - k); Wc[:, q] *= k; Wc[:, IO['Spine2']] += tira.sum(1)
casca(colete, folga, 'colete', vivo=.0028, W=Wc, lisa=8); risco(lapela, .0100, .0017, colete - .0035)
def noV(x, zz, d): h_ = ARC.ray_cast(Vector((x, -.5, zz)), Vector((0, 1, 0))); return np.array(h_[0]) + np.array(h_[1]) * d
tubo(reamostra(np.array([noV(0, zz, .0086) for zz in np.linspace(1.146, 1.036, 20)]), False, .007, 4), .0020)
def cordao(a, b): L = np.array([noV(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, .0125 + .004 * math.sin(math.pi * t)) for t in np.linspace(0, 1, 14)]); tubo(reamostra(L, False, .007, 3), .0024)
for zz in (1.236, 1.204, 1.172):
    e, e2 = abre_(zz) + .012, abre_(zz - .030) + .012; cordao((-e, zz), (e2, zz - .030)); cordao((e, zz), (-e2, zz - .030)); [esfera(noV(s * e, zz, .0118), .0046, 'ouro', None, seg=8, an=6) for s in (-1, 1)]
L_ = np.array([noV(s_ * .094 * (1 - t) ** .8, 1.418 - .115 * t ** .85, .0030) for s_, t in [(-1, t) for t in np.linspace(0, 1, 16)] + [(1, t) for t in np.linspace(1, 0, 16)[1:]]]); tubo(reamostra(L_, False, .007, 4), .0017, 'sola', lados=5); esfera(noV(0, 1.294, .007), .0100, 'gema', None, (.75, .6, 1.25))
om = J['RightArm']; Wo = rijo(1, RightShoulderHalf=.72, RightShoulder=.28); exec(trecho('def sobre_ombro(', 'for i, (ab, lg, h) in enumerate(', ('d_[i_] * .25)', 'd_[i_] * .13)'), ('.25 - h_[3] if h_[0] and h_[3] < .22 else 0', 'min(.13 - h_[3], .088) if h_[0] and h_[3] < .12 else 0')))
for i, (ab, h, lg) in enumerate(((-1, .000, .110), (1, .000, .110), (0, .012, .135))):
    b_ = om + np.array([.040, .010 * ab, .056 + h]); petala(bezier([b_, b_ + [-.055, ab * .022, .022], b_ + [-.118, ab * .060, -.030], b_ + [-.142 - .018 * (i == 2), ab * .082, -.135 - .02 * (i == 2)]], 20), (0, -1, 0), lg, Wo, concavo=.30, ponta=1.8, cheia=.52, debrum=.0025, empurra=sobre_ombro(i == 2))
flor(om + [.034, -.030, .088], (-.35, -.75, .5), (0, .2, 1), .033, Wo)

# ================================================================ CALÇA, faixa e casaca de duas caudas
PECA = 'calca'; faixa = np.minimum(1.034 - z, z - .958); dentro_ = np.clip(-N[:, 0] * np.sign(P[:, 0]), 0, 1) * ss(.90, .80, z); solta = .0045 + .0070 * ss(.43, .56, z) * (1 - .6 * dentro_)
folga = solta + alisa * ss(.42, .52, z) * (1 - dentro_) + .0040 * ss(-.0015, .0015, faixa)
z_v = z[np.abs(P[:, 0]) < .004].min(); longe = ss(.025, .080, np.hypot(P[:, 0], z - z_v)); folga = .0026 + (folga - .0026) * longe; print('[cor] virilha em z %.3f' % z_v)        # na virilha o pano vai rente: solto, um lado furava o outro
casca(np.minimum.reduce([tronco * 1.6 + .012, 1.034 - z, z - .095]), folga, 'calca', vivo=.0026); risco(z - .958, folga, .0024, tronco * 1.6 + .012)
exec(trecho('def alcance(', 'for q in ((180, .60', ('.972', '.958'), ('.66, 67', '.78, 79'), ('0, .66)', '0, .78)'), ('.astype(int), 65)', '.astype(int), 77)'), ('if a != 0]', 'if i != 0]'), ('abre = .05 + .11 * float(ss(22, 50, lado_))', 'abre = .14'), ('rr = mx + .008', 'rr = mx + .0125 + .006 * ss(0, .10, g)'), ('0, .7);', '0, .8);')))
for q in ((148, .74, .165, 3), (-148, .74, .165, 3), (113, .56, .150, 2), (-113, .56, .150, 2), (82, .34, .130, 3), (-82, .34, .130, 3)): saia(*q)
for q in ((160, .60, .11, 0), (-160, .60, .11, 0), (130, .66, .12, 0), (-130, .66, .12, 0), (97, .46, .12, 0), (-97, .46, .12, 0)): saia(*q, sw='marfim')
saia(41, .30, .062, 4.2, 'marfim', True); saia(55, .24, .056, 5.0, 'marfim', True)
Wh = rijo(1, Hips=1.); lado48 = np.array([math.cos(math.radians(48)), math.sin(math.radians(48)), 0]); fora48 = np.array([lado48[1], -lado48[0], 0])
az_ = np.arange(-180, 180, 4); rc = np.array([raio(a, .002, .3 + 2.9 * float(ss(28, 60, abs(a)))) for a in az_]); rc = np.convolve(np.r_[rc[-4:], rc, rc[:4]], np.ones(9) / 9, 'valid') + .0006; Cc = np.array([ponto(a, -.008, r)[0] for a, r in zip(az_, rc)]); Rc = np.array([[math.sin(math.radians(a)), -math.cos(math.radians(a)), 0] for a in az_])
cinta(Cc, Rc, .0145, Wh, 'sola', .0050, .024); [tubo(Cc + Rc * .0036 + [0, 0, h_], .0019, 'ouro', True, 6, Wh, alto=True) for h_ in (-.0125, .0125)]        # o cinto chato fecha o topo das pétalas
flor(Cc[45] + [0, -.012, .001], (0, -1, 0), (0, 0, 1), .034, Wh, alto=True)
no48 = ponto(48, -.030, raio(48, 0, 1.6))[0]; esfera(no48, .013, 'marfim', Wh, (1.1, .9, 1.25))
for sg, c_ in ((-1, .075), (1, .085)): petala(bezier([no48, no48 + sg * lado48 * c_ * .4 + fora48 * .022 + [0, 0, .014], no48 + sg * lado48 * c_ * .9 + fora48 * .016 + [0, 0, .010], no48 + sg * lado48 * c_ + fora48 * -.004 + [0, 0, -.014]], 14), (0, 0, 1), .040, Wh, 'marfim', concavo=-.25 * sg, ponta=1.8, cheia=.6, debrum=.0016, base=.35, m=9)

# ================================================================ BOTAS
PECA = 'botas'; fr = ss(.03, -.05, y); bt = .425 + .030 * fr; dobra = np.minimum(bt - z, z - .378 - .030 * fr); tira_ = np.minimum(.205 - z, z - .182); folga = .0085 + .0035 * ss(-.0015, .0015, dobra) + .0028 * ss(-.0012, .0012, tira_)
casca(np.minimum(bt - z, z - .088), folga, 'bota', vivo=.0029, alto=True); risco(z - .378 - .030 * fr, folga, .0019); [risco(z - zz, .0113, .0016) for zz in (.182, .205)]
exec(trecho("q = [i for i, s in enumerate(OSSOS) if 'Toe' in s", 'for s in (1, -1):\n    V, fs = pe(s)', ('(P[T][:, :, 0] > 0)', '(P[T][:, :, 0] * s > 0)'), ('V *= [s, 1, 1]', 'pass'), ('if s < 0: fs = fs[:, ::-1]', 'pass'), ('N[u] * .0105', 'N[u] * .0115')))
exec(trecho('for s in (1, -1):\n    V, fs = pe(s)', "    kx = .091 * s"))
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    kx = (J['LeftLeg'][0] + .006) * s; Wj = rijo(1, **{L_ + 'Leg': 1.}); L = reamostra(np.array([pele_em(kx, .215 + .275 * t, .016 + .010 * math.sin(math.pi * t)) for t in np.linspace(0, 1, 24)]), False, .013, 6); petala(L, (1, 0, 0), .092, Wj, concavo=.40, ponta=1.7, cheia=.5, debrum=.0025, base=.15, alto=True); esfera(pele_em(kx, .232, .0235), .0090, 'gema', Wj)
casca(np.minimum(.128 - z, z - .098), .0135, 'tornozelo', vivo=.0026)

# ================================================================ LUVAS: sem dedos, com braçal; bracelete no braço esquerdo
PECA = 'luvas'; mao = wb - .5; b1 = np.minimum(tb - 1.18, 1.27 - tb); b2 = np.minimum(tb - 1.34, 1.93 - tb); folga = .0028 + .0022 * ss(-.006, .006, b1) + .0046 * ss(-.006, .006, b2)
casca(np.minimum.reduce([mao * .1, (tb - 1.18) * .2, (2.36 - tb) * .2]), folga, 'luva', vivo=.0022); [risco(tb - t_, f_, r_, mao) for t_, f_, r_ in ((1.27, .0040, .0017), (1.34, .0060, .0026), (1.93, .0060, .0026))]
casca(np.minimum.reduce([mao * .1, (tb - .50) * .2, (.62 - tb) * .2, P[:, 0]]), .0048, 'bracelete', vivo=.0024)
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    a_, b_ = J[L_ + 'ForeArm'], J[L_ + 'Hand']; d_ = unit(b_ - a_); v = np.array([s * .75, -.25, .6]); ext = unit(v - d_ * (v @ d_)); L = []; Wf = rijo(1, **{L_ + 'ForeArmTwist2': 1.})
    for t in np.linspace(0, 1, 16): p = b_ - d_ * (.030 + .165 * t); h_ = ARV.ray_cast(Vector(p + ext * .15), Vector(-ext)); L.append(np.array(h_[0]) + ext * (.0112 + .012 * t))
    petala(np.array(L), np.cross(d_, ext), .070, Wf, concavo=.45, ponta=1.7, cheia=.5, debrum=.0023, base=.35); esfera(L[1] + ext * .003, .0095, 'gema', Wf)

# ================================================================ TESTEIRA
PECA = 'diadema'; hc = O['Kaya_Cabelo']; hc.data.calc_loop_triangles(); XH = U.co(hc); AH = BVHTree.FromPolygons(XH.tolist(), [t.vertices[:] for t in hc.data.loop_triangles]); Wk = rijo(1, Head=1.); meio = np.array([0, (XH[:, 1].min() + XH[:, 1].max()) / 2, 0]); alt = lambda az: 1.655 - .034 * (1 - math.cos(math.radians(az))) / 2
def dist(az): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = meio + [0, 0, alt(az)]; return np.linalg.norm((np.array(AH.ray_cast(Vector(q + r_ * .3), Vector(-r_))[0]) - q)[:2])
az_ = np.arange(-180, 180, 4); rr_ = np.array([dist(a) for a in az_]); lim = np.convolve(np.r_[rr_[-9:], rr_, rr_[:9]], np.ones(19) / 19, 'valid') + .003
def cabo(az, d=0., sobe=0.): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); return meio + [0, 0, alt(az) + sobe] + r_ * (np.interp(az, az_, lim, period=360) + d), r_
C_ = np.array([cabo(a)[0] for a in az_]); R_ = np.array([cabo(a)[1] for a in az_]); cinta(C_, R_, .0135, Wk); [tubo(np.array([cabo(a, .0040, h_)[0] for a in az_]), .0021, 'ouro', True, 6, Wk) for h_ in (-.0127, .0127)]
p, r_ = cabo(0, .008); esfera(p, .0100, 'gema', Wk, (.85, .6, 1.2), 16, 10)
for az, sobe, comp, lg in ((-62, .050, .125, .038), (-76, .012, .135, .038)):
    p, r_ = cabo(az, .006); tr = np.array([-.34, .85, 0]); petala(bezier([p, p + r_ * .018 + tr * comp * .3 + [0, 0, sobe * .4], p + r_ * .024 + tr * comp * .7 + [0, 0, sobe], p + r_ * .020 + tr * comp + [0, 0, sobe * 1.9]], 16), (0, -.2, 1), lg, Wk, concavo=.15, ponta=1.6, cheia=.45, debrum=.0019, m=9)
p, r_ = cabo(-58, .012); flor(p, r_ + [0, 0, .15], (0, .25, 1), .034, Wk); p, r_ = cabo(180, .010); esfera(p, .014, 'vinho', Wk, (1.1, .7, .9)); z_no = p[2]
def fitaW(Q): g = .55 * ss(.03, .24, z_no - np.asarray(Q)[:, 2]); r = np.zeros((len(Q), len(OSSOS)), np.float32); r[:, IO['Head']] = 1 - g; r[:, IO['Spine2']] = g; return r          # as pontas acompanham também as costas
for dx, c_ in ((-.022, .24), (.026, .20)): petala(bezier([p + [dx * .3, .004, 0], p + [dx, .034, -.03], p + [dx * 1.7, .040, -c_ * .6], p + [dx * 2.2, .052, -c_]], 20), (1, 0, 0), .030, fitaW, 'vinho', concavo=.10, ponta=3., cheia=.75, debrum=.0015, base=.6, m=7)

exec(trecho('# ================================================================ junta, normaliza', None, ('anahi_rig.json', 'kaya_rig.json'), ("; np.savez(SAI + '/pele.npz', P=X[F].astype(np.float32), UV=UVF.astype(np.float32), MI=MI)", '')))
