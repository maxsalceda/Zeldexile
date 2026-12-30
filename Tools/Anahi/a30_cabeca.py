"""a30: a cabeça nova. Metade simetrizada do busto do Meshy, simplificada, com anéis próprios em volta do olho e da boca
(pálpebra com espessura encostada no globo, lábios que se separam), cavidade, dentes, língua, globos e o anel do pescoço igual ao do corpo.
Sai Builds/anahi/a30.npz (peças em metros, espaço dela) e a30.blend (para fotografar)."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, bpy, bmesh, json, math, time
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
from mathutils.bvhtree import BVHTree
t0 = time.time(); S, T = A.ROSTO_S, A.ROSTO_T
def diz(*a): print('[a30]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
XB, FB, ob = A.busto(); XB = (XB - T) / S                    # daqui em diante em unidades do busto (u = 198 mm)
gola = lambda P: (P[:, 2] * S + T[2]) - (1.357 + (P[:, 1] * S + T[1] + .045) * .29)
sv = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))
def porz(z, zs, vs, liso=.012):
    """valor por altura, com as quinas da tabela alisadas"""
    g = np.linspace(zs[0] - .1, zs[-1] + .1, 801); k = np.exp(-.5 * (np.arange(-60, 61) * (g[1] - g[0]) / liso) ** 2); return np.interp(z, g, np.convolve(np.pad(np.interp(g, zs, vs), 60, 'edge'), k / k.sum(), 'valid'))
# ---- 0. os traços dela. O busto do Meshy tem queixo comprido e em ponta, nariz de ponte alta, lábios largos e pescoço grosso: aqui ele ganha
# rosto mais curto do nariz para baixo, bochecha em curva, nariz pequeno de ponte baixa e pescoço fino (o mesmo tanto do corpo, a12). Os lábios
# do busto somem (sem_labios, mais abaixo): os dela são anéis próprios, menores. Tabelas por altura, em unidades do busto.
SOBE = ([-.40, -.36, -.27, -.22, -.12, -.05, .02, .08, .19, .30], [0, 0, .030, .030, .022, .016, .016, .012, 0, 0])
BOCHECHA = ([-.20, -.17, -.13, -.09, -.05, .0, .06, .12], [0, .004, .010, .013, .011, .007, .003, 0])
NARIZ = ([-.02, .036, .092, .15, .22, .29, .36, .43, .50], [0, .008, .040, .032, .034, .034, .020, .006, 0])
ASA = ([.0, .04, .10, .16], [0, .22, .22, 0])                 # quanto a base do nariz estreita
QUEIXO = ([-.24, -.20, -.15, -.11, -.075], [0, .008, .013, .009, 0])   # quanto o queixo avança (o do busto fugia para trás)
PESCOCO = .92; MZ = -.0345                                    # MZ: a altura da linha da boca
def tracos(P):
    P = P.copy(); x, y = P[:, 0].copy(), P[:, 1].copy(); wf = sv(-y, .04, .20)
    P[:, 2] += porz(P[:, 2], *SOBE) * wf; z = P[:, 2]
    P[:, 0] += np.sign(x) * porz(z, *BOCHECHA) * sv(np.abs(x), .10, .24) * wf
    P[:, 1] += porz(z, *NARIZ) * np.exp(-(x / np.interp(z, [.09, .22], [.040, .070])) ** 2) * sv(-y, .25, .33)
    P[:, 0] *= 1 - porz(z, *ASA) * np.exp(-(x / .08) ** 2) * sv(-y, .25, .33)
    P[:, 1] -= porz(z, *QUEIXO) * np.exp(-(x / .10) ** 2) * sv(-y, .30, .40)
    w = (1 - sv(z, -.30, -.13)) * sv(y, -.20, -.10); k = 1 - (1 - PESCOCO) * w; P[:, 0] *= k; P[:, 1] = .15 + (P[:, 1] - .15) * k
    return P
def faz(nome, X, F):
    me = bpy.data.meshes.new(nome); me.from_pydata([tuple(p) for p in X], [], [tuple(map(int, f)) for f in F]); me.update(); o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o); return o
def frente(x, z, borra=.004):
    """profundidade da pele do busto vista de frente (média de cinco raios)"""
    v = []
    for a, b in ((0, 0), (borra, 0), (-borra, 0), (0, borra), (0, -borra)):
        h = bvh.ray_cast(Vector((abs(x) + a, -2, z + b)), Vector((0, 1, 0)))[0]; v.append(h.y if h else 0)
    return float(np.mean(v))
def tps(P, v, liso=1e-6):
    n = len(P); r = np.linalg.norm(P[:, None] - P[None], axis=2); K = np.where(r > 0, r * r * np.log(np.maximum(r, 1e-12)), 0) + np.eye(n) * liso
    Q = np.c_[np.ones(n), P]; M = np.block([[K, Q], [Q.T, np.zeros((3, 3))]]); w = np.linalg.solve(M, np.r_[v, np.zeros(3)])
    def f(q):
        q = np.atleast_2d(q); r = np.linalg.norm(q[:, None] - P[None], axis=2); return np.where(r > 0, r * r * np.log(np.maximum(r, 1e-12)), 0) @ w[:n] + np.c_[np.ones(len(q)), q] @ w[n:]
    return f
def sem_labios(P):
    """a pele lisa onde ficavam os lábios do busto: a folha fina que passa pelas amostras em volta da boca (o nariz não entra na conta)"""
    b = BVHTree.FromPolygons([tuple(p) for p in P], [tuple(map(int, f)) for f in FB]); C = np.array([0, MZ + .0015]); ex, ez = .175, .066; am, vl = [], []
    def fr(x, z): return float(np.mean([h.y for h in (b.ray_cast(Vector((x + a, -2, z + c)), Vector((0, 1, 0)))[0] for a, c in ((0, 0), (.004, 0), (-.004, 0), (0, .004), (0, -.004))) if h]))
    for e in (1., 1.2):
        for t in np.linspace(0, 2 * np.pi, 40, endpoint=False):
            q = C + e * np.array([ex * np.cos(t), ez * np.sin(t)])
            if not (e > 1 and q[1] > .025 and abs(q[0]) < .09): am.append(q); vl.append(fr(*q))
    # o meio: um focinho leve, à frente da reta que vai da base do nariz ao queixo
    alto, baixo = fr(0, C[1] + ez), fr(0, C[1] - ez)
    for dz, av in ((.030, .0010), (0., .0040), (-.030, .0030)): am.append(C + [0, dz]); vl.append(baixo + (alto - baixo) * (dz + ez) / (2 * ez) - av)
    f = tps(np.array(am), np.array(vl), 1e-5); k = np.nonzero((P[:, 1] < -.25) & (np.abs(P[:, 0]) < ex) & (np.abs(P[:, 2] - C[1]) < ez))[0]
    P = P.copy(); P[k, 1] += (1 - sv(np.hypot(P[k, 0] / ex, (P[k, 2] - C[1]) / ez), .70, 1.)) * (f(P[k][:, [0, 2]]) - P[k, 1]); return P
def dentro(P, pol):
    x, y = P[:, 0], P[:, 1]; c = np.zeros(len(P), bool); a = pol; b = np.roll(pol, -1, 0)
    for (x0, y0), (x1, y1) in zip(a, b):
        if y0 != y1: c ^= ((y0 > y) != (y1 > y)) & (x < (x1 - x0) * (y - y0) / (y1 - y0) + x0)
    return c
def curva(pts, n, denso=0.0):
    """spline Catmull por comprimento, n+1 pontos; denso > 0 junta mais pontos nas pontas"""
    p = np.array(pts, float); q = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); o = []
    for i in range(1, len(q) - 2):
        for t in np.linspace(0, 1, 40, endpoint=False):
            a, b, c, d = q[i - 1:i + 3]; o.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    o.append(p[-1]); o = np.array(o); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(o, axis=0), axis=1))]; L /= L[-1]
    f = np.linspace(0, 1, n + 1); f = (1 - denso) * f + denso * (.5 - .5 * np.cos(np.pi * f))
    return np.stack([np.interp(f, L, o[:, k]) for k in range(p.shape[1])], 1)
def costura(anel, laco, proj, X, buraco):
    """triângulos entre o anel (índices) e o laço do buraco (índices), no plano da projeção; os dois são fechados"""
    ids = list(anel) + list(laco); P = proj(X[ids]); na, nl = len(anel), len(laco)
    E = [(i, (i + 1) % na) for i in range(na)] + [(na + i, na + (i + 1) % nl) for i in range(nl)]
    v, e, f, vo, *_ = delaunay_2d_cdt([Vector(p) for p in P], E, [], 0, 1e-9); assert len(v) == len(ids), 'cruzou: %d %d' % (len(v), len(ids))
    V = np.array(v); mapa = [o[0] for o in vo]; f = np.array(f); c = V[f].mean(1); k = dentro(c, P[na:]) & ~dentro(c, P[:na]); f = f[k]
    return np.array([[ids[mapa[i]] for i in t] for t in f])
def laco_de(F, cond, n):
    """laços de borda (sentido das faces) como listas de índices"""
    d = {}; e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); s = {tuple(x) for x in e.tolist()}
    for a, b in s:
        if (b, a) not in s: d[a] = b
    o = []; visto = set()
    for a in list(d):
        if a in visto: continue
        l = [a]; visto.add(a); b = d.get(a)
        while b is not None and b not in visto: l.append(b); visto.add(b); b = d.get(b)
        o.append(l)
    return [l for l in o if cond(l)]
XB = sem_labios(tracos(XB)); bvh = BVHTree.FromPolygons([tuple(p) for p in XB], [tuple(map(int, f)) for f in FB])
diz('traços: perfil no meio (z: y) %s' % ' '.join('%+.2f:%.3f' % (z_, frente(0, z_)) for z_ in (.29, .22, .15, .092, .05, .03, .0, MZ, -.07, -.10, -.15, -.19)))

# ---- 1. metade direita da folha (x >= 0), simplificada
o = faz('meia', XB, FB); bm = bmesh.new(); bm.from_mesh(o.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
g = bm.verts[:] + bm.edges[:] + bm.faces[:]; bmesh.ops.bisect_plane(bm, geom=g, plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_inner=True, dist=1e-5)
corte = Vector((0, -.29, 1)).normalized(); z0 = (1.357 + (T[1] + .045) * .29 + .056 - T[2]) / S
g = bm.verts[:] + bm.edges[:] + bm.faces[:]; bmesh.ops.bisect_plane(bm, geom=g, plane_co=(0, 0, z0), plane_no=corte, clear_inner=True, dist=1e-5)
bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(o.data); bm.free(); n0 = len(o.data.vertices)
X = U.co(o); F = U.tris(o)[0]; lab, nc, _ = U.componentes(F, len(X)); tam = np.bincount(lab); kf = lab == tam.argmax(); diz('ilhas do busto: %s' % sorted(tam.tolist())[::-1][:6])
o = faz('meia2', X, F[kf]); bpy.context.view_layer.objects.active = o
m = o.modifiers.new('d', 'DECIMATE'); m.ratio = .26; m.use_collapse_triangulate = True
dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); o2 = bpy.data.objects.new('m3', me); X = U.co(o2); F = U.tris(o2)[0]
us = np.unique(F); r = -np.ones(len(X), int); r[us] = np.arange(len(us)); X = X[us]; F = r[F]
X[np.abs(X[:, 0]) < 2e-4, 0] = 0
diz('metade: %d -> %d vértices' % (n0, len(X)))

# ---- 2. o olho (o esquerdo dela, x > 0)
# olho grande: 38 mm de canto a canto e 20 de alto, com a íris de 23 mm um pouco coberta pelas duas pálpebras (só sobra branco dos lados); o globo vem 2 mm à frente do que o busto tinha
R = .138; CG = np.array([.1875, -.388 + R, .2895]); IRIS = .0580
SUP = np.array([(.100, .2570), (.106, .2770), (.118, .2975), (.136, .3155), (.160, .3290), (.186, .3360), (.212, .3365), (.236, .3318), (.258, .3228), (.276, .3110), (.290, .2980)])
INF = np.array([(.290, .2980), (.2885, .2840), (.2805, .2680), (.2660, .2530), (.2460, .2425), (.2200, .2365), (.1930, .2350), (.1640, .2380), (.1380, .2435), (.1150, .2505), (.100, .2570)])
MS, MI = 26, 24; cs = curva(SUP, MS, .35); ci = curva(INF, MI, .35); aber = np.vstack([cs[:-1], ci[:-1]]); M = len(aber)
BE = math.radians(28); ah = np.array([math.cos(BE), math.sin(BE), 0]); dh = np.array([math.sin(BE), -math.cos(BE), 0]); zh = np.array([0, 0, 1.]); OE = np.array([.2, -.37, .285])
pE = lambda P: np.stack([(P - OE) @ ah, (P - OE) @ zh], 1)
def noglobo(xz, folga):
    """ponto sobre o globo (raio R + folga) visto de frente em x, z"""
    d = xz - CG[[0, 2]]; r2 = (d ** 2).sum(1); return np.stack([xz[:, 0], CG[1] - np.sqrt((R + folga) ** 2 - r2), xz[:, 1]], 1)
mm = .001 / S
esp = np.interp(np.arange(M + 1), [0, 3, MS / 2, MS - 3, MS, MS + 4, MS + MI / 2, M - 3, M], [3.6, 2.6, 2.3, 1.6, 1.3, 1.5, 1.8, 2.6, 3.6])[:M] * mm
C0 = noglobo(aber, 0); nr = (C0 - CG) / np.linalg.norm(C0 - CG, axis=1)[:, None]; C0 = C0 + (nr * .35 + np.array([0, -1., 0]) * .65) * esp[:, None]
# fora: direção em leque no plano da projeção
p0 = pE(C0); cen = np.array([.008, .0]); f = np.arange(M + 1) / 1.
th = np.interp(np.arange(M), [0, MS / 2, MS, MS + MI / 2, M], np.radians([190, 95, 6, -88, -170]))
def raio(t):
    c, s = np.cos(t), np.sin(t); a = np.where(c > 0, .200, .121); b = np.where(s > 0, .100, .096); e = 2.3; return (np.abs(c / a) ** e + np.abs(s / b) ** e) ** (-1 / e)
B = cen + np.stack([np.cos(th), np.sin(th)], 1) * raio(th)[:, None]
def prof(q):
    """distância da pele do busto ao plano da projeção do olho"""
    P = OE + q[0] * ah + q[1] * zh; h = bvh.ray_cast(Vector(P + dh * 1.0), Vector(-dh))[0]; return (np.array(h) - OE) @ dh
am, vl = [], []
for e in (1.0, 1.10, 1.22):
    for t in np.linspace(0, 2 * np.pi, 44, endpoint=False):
        q = cen + np.array([np.cos(t), np.sin(t)]) * raio(np.array([t]))[0] * e; d_ = np.mean([prof(q + g) for g in ((0, 0), (.006, 0), (-.006, 0), (0, .006), (0, -.006))]); am.append(q); vl.append(d_)
for a in np.linspace(-.05, .05, 7): am.append((a, -.080)); vl.append(prof((a, -.080)))
am = np.array(am + [tuple(p) for p in p0]); vl = np.array(vl + list((C0 - OE) @ dh)); pele = tps(am, vl, 3e-5)
passos = [.07, .17, .30, .46, .64, .82, 1.0]; aneis = [C0]
for t in passos:
    q = p0 + (B - p0) * t; d = pele(q)
    P = OE + q[:, :1] * ah + q[:, 1:] * zh + d[:, None] * dh
    v = P - CG; l = np.linalg.norm(v, axis=1); falta = np.clip(R + 1.6 * mm - l, 0, None); P += v / l[:, None] * falta[:, None]
    aneis.append(P)
# dentro: quina da pálpebra, encosto no globo e aba escondida
fora = np.stack([aber - np.array([.195, .287]), ], 0)[0]; fora /= np.linalg.norm(fora, axis=1)[:, None]
quina = (C0 * .45 + noglobo(aber, .15 * mm) * .55); enc = noglobo(aber + fora * .0012, .15 * mm); aba = noglobo(aber + fora * .012, -.10 * mm)
canto = np.interp(np.arange(M + 1), [0, 1, 3, M - 2, M], [1, .7, 0, .5, 1])[:M]                    # canto de dentro: carúncula cobre o fundo
OLHO = [aba, enc, quina] + aneis; diz('olho: %d pontos por anel, %d anéis; folga mínima ao globo %.2f mm' % (M, len(OLHO), min((np.linalg.norm(a - CG, axis=1) - R).min() for a in aneis) / mm))

# ---- 3. a boca (metade x >= 0; upper do centro ao canto, lower do canto ao centro)
# boca pequena (29 mm de canto a canto), de arco marcado em cima e lábio de baixo mais cheio; os cantos sobem um pouco
CX = .074; linha = lambda x: MZ + np.interp(np.minimum(x, CX), [0, .010, .025, .045, .060, CX], [0, .0003, .0012, .0015, .0019, .0035])
NB = 13; ux = CX * np.sin(np.linspace(0, np.pi / 2, NB + 1)) ** .9
sup = np.stack([MZ + np.interp(ux, [0, .009, .016, .028, .042, .058, .068, CX], [.0200, .0222, .0235, .0215, .0165, .0098, .0058, .0035]), MZ + np.interp(ux, [0, .024, .045, .060, .070, CX], [-.0285, -.0272, -.0205, -.0115, -.0035, .0035])], 1)
lx = np.r_[ux, ux[::-1][1:]]; NM = len(lx); cima = np.arange(NM) <= NB; L0 = np.stack([lx, linha(lx)], 1)
V0 = np.stack([lx, np.where(cima, np.interp(lx, ux, sup[:, 0]), np.interp(lx, ux, sup[:, 1]))], 1); V0[:, 0] += .0050 * np.clip((lx - .052) / (CX - .052), 0, 1) ** 2
tb = np.interp(np.arange(NM), [0, NB, NM - 1], [np.pi / 2, 0, -np.pi / 2]); tb = tb + .10 * np.sin(2 * tb)
Bm = np.stack([.132 * np.cos(tb), MZ + .004 + np.where(tb > 0, .052, .076) * np.sin(tb)], 1); Bm[[0, -1], 0] = 0; CM = np.array([0, MZ + .004])
def ponto(q, borra=.004): return np.array([[x, frente(x, z, borra), z] for x, z in q])
BOCA = []; lab_q = [L0 + (V0 - L0) * t for t in (.30, .62, 1.0)]; fora_q = [V0 + (Bm - V0) * t for t in (.14, .32, .54, .77, 1.0)]
labio = [ponto(q, .003) for q in lab_q]; pelem = [ponto(q) for q in fora_q]
# o volume dos lábios: sai daqui, e não do busto (que ficou liso). Cheio no meio, nada nos cantos
cheio = np.where(cima, .0090, .0125) * np.clip(1 - (lx / CX) ** 2, 0, 1) ** .7
for P, f in zip(labio + pelem, (.70, 1., .55, .22, .06)): P[:, 1] -= f * cheio
linha3 = np.c_[L0[:, 0], labio[0][:, 1] + .0080, L0[:, 1]]; linha3[NB, 1] = labio[0][NB, 1] + .004; linha3[[NB - 1, NB + 1], 1] -= .002
sg = np.where(cima, 1., -1.); fc = np.clip(1 - (lx / CX) ** 6, 0, 1)
def dent(dy, dz, ex=1.): P = linha3.copy(); P[:, 1] += dy; P[:, 2] += sg * dz * fc; P[:, 0] *= ex; return P
BOCA = [dent(.045, .032, .93), dent(.031, .019, .95), dent(.016, .005, .975), linha3] + labio + pelem
diz('boca: linha z %s, profundidade dos lábios %s' % (np.round(linha(np.array([0, .04, .08, .1])), 4), np.round(linha3[[0, 6, NB], 1], 3)))

# ---- 4. buracos na metade e costura
c = X[F].mean(1); kE = dentro(pE(c), cen + (B - cen) * 1.03) & (((c - OE) @ dh) > -.16); 
q = np.array([dentro(pE(X), cen + (B - cen) * 1.03) & (((X - OE) @ dh) > -.16)])[0]
polM = np.vstack([Bm * [1, 1], Bm[::-1] * [-1, 1]]); polM = CM + (polM - CM) * 1.05
kM = dentro(X[:, [0, 2]], polM) & (X[:, 1] < -.2)
tira = q[F].any(1) | kM[F].any(1); F = F[~tira]
nv = len(X); iE = nv + np.arange(len(OLHO) * M).reshape(len(OLHO), M); X = np.vstack([X] + OLHO); iM = len(X) + np.arange(len(BOCA) * NM).reshape(len(BOCA), NM); X = np.vstack([X] + BOCA)
def tiras(i, fecha):
    o = []; n = i.shape[1]
    for a in range(len(i) - 1):
        for b in range(n if fecha else n - 1): c = (b + 1) % n; o += [(i[a, b], i[a, c], i[a + 1, c]), (i[a, b], i[a + 1, c], i[a + 1, b])]
    return np.array(o)
FE = tiras(iE, True); FM = tiras(iM, False)
usados = np.unique(F); lE = max(laco_de(F, lambda l: True, nv), key=lambda l: dentro(pE(X[l]), cen + (B - cen) * 1.6).sum() / len(l) - (abs(len(l) - 60) > 200))
sE = costura(iE[-1], lE, pE, X, None)
abertas = laco_de(F, lambda l: True, nv); lM = [l for l in abertas if (np.abs(X[l][:, 0]) < 1e-9).any() and l is not lE]
# o contorno da metade passa pelo eixo: pega o trecho do buraco da boca
todos = [i for l in lM for i in l]; pr = {a: b for a, b in zip(todos, todos[1:] + todos[:1])}
nx = {}; e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); s = {tuple(x) for x in e.tolist()}
for a, b in s:
    if (b, a) not in s: nx[a] = b
eixo = [i for i in nx if abs(X[i, 0]) < 1e-9 and X[i, 1] < -.2 and X[nx[i], 0] > 1e-9]
melhor = None
for a in eixo:
    l = [a]; 
    while X[nx[l[-1]], 0] > 1e-9 and len(l) < 400: l.append(nx[l[-1]])
    l.append(nx[l[-1]])
    if dentro(X[l][:, [0, 2]], CM + (polM - CM) * 1.5).mean() > .9: melhor = l
trecho = melhor; an = list(iM[-1]);
if X[trecho[0], 2] < X[trecho[-1], 2]: trecho = trecho[::-1]
ids = an + trecho[::-1]; P2 = X[ids][:, [0, 2]]; n1 = len(ids); v, e_, f_, vo, *_ = delaunay_2d_cdt([Vector(p) for p in P2], [(i, (i + 1) % n1) for i in range(n1)], [], 0, 1e-9); assert len(v) == n1, 'boca cruzou %d %d' % (len(v), n1)
f_ = np.array(f_); k = dentro(np.array(v)[f_].mean(1), P2); mp = [a[0] for a in vo]; sM = np.array([[ids[mp[i]] for i in t] for t in f_[k]])
F = np.vstack([F, FE, sE, FM, sM])
# orienta: a normal tem de apontar para fora
def orienta(F, X):
    bm = bmesh.new(); vs = [bm.verts.new(p) for p in X]; [bm.faces.new([vs[i] for i in f]) for f in F if len(set(f)) == 3]; bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.verts.index_update(); G = np.array([[v.index for v in f.verts] for f in bm.faces])
    n = np.cross(X[G[:, 1]] - X[G[:, 0]], X[G[:, 2]] - X[G[:, 0]]); topo = X[G].mean(1)[:, 2].argmax(); return G if n[topo, 2] > 0 else G[:, [0, 2, 1]]
F = orienta(F, X); 
# rótulos: 0 pele, 1.. anéis do olho (1 = aba), 20.. anéis da boca
rot = np.zeros(len(X), int); um = np.zeros(len(X)); 
for i in range(len(OLHO)): rot[iE[i]] = 1 + i; um[iE[i]] = np.arange(M)
for i in range(len(BOCA)): rot[iM[i]] = 20 + i; um[iM[i]] = np.arange(NM)

# ---- 5. espelha e solda no eixo
us = np.unique(F); r = -np.ones(len(X), int); r[us] = np.arange(len(us)); X, rot, um, F = X[us], rot[us], um[us], r[F]
X[np.abs(X[:, 0]) < 1e-6, 0] = 0; meio = X[:, 0] == 0; n = len(X); par = np.arange(n) + n; par[meio] = np.arange(n)[meio]
nm = np.cumsum(~meio) - 1; esp_i = np.where(meio, np.arange(n), n + nm); X2 = np.vstack([X, X[~meio] * [-1, 1, 1]]); F2 = np.vstack([F, esp_i[F][:, [0, 2, 1]]])
rot = np.r_[rot, rot[~meio]]; um = np.r_[um, um[~meio]]; lado = np.r_[np.where(meio, 0, 1), -np.ones((~meio).sum(), int)]
par = np.r_[esp_i, np.arange(n)[~meio]]; X, F = X2, F2
diz('cabeça inteira sem pescoço: %d vértices, %d triângulos' % (len(X), len(F)))

# ---- 6. anel do pescoço: o corpo é cortado no plano da gola e a cabeça desce até ele
with bpy.data.libraries.load(A.OUT + '/a25.blend') as (de, para): para.objects = ['Anahi_Corpo']
corpo = para.objects[0]; bpy.context.scene.collection.objects.link(corpo); corpo.parent = None; corpo.modifiers.clear()
Mw = corpo.matrix_world.copy(); bm = bmesh.new(); bm.from_mesh(corpo.data); bm.transform(Mw)
zc = 1.357 + .045 * .29 + .010; bm.normal_update()
be = [e for e in bm.edges if e.is_boundary and all(abs(v.co.z - zc - v.co.y * .29) < 1e-4 and abs(v.co.x) < .1 for v in e.verts)]; viz = {}
for e in be: a, b = e.verts; viz.setdefault(a, []).append(b); viz.setdefault(b, []).append(a)
a = next(iter(viz)); anel = [a]; ant = None
while True:
    prox = [v for v in viz[anel[-1]] if v is not ant]; ant = anel[-1]
    if not prox or prox[0] is anel[0]: break
    anel.append(prox[0])
XA = np.array([v.co[:] for v in anel]); NA = np.array([v.normal[:] for v in anel]); bm.free(); diz('anel do pescoço: %d de %d vértices de borda, z %.4f a %.4f' % (len(anel), len(viz), XA[:, 2].min(), XA[:, 2].max()))
ey = float(XA[:, 1].mean() * .5 + .5 * .010); ang = lambda P: np.arctan2(P[:, 0], -(P[:, 1] - ey)); n0 = len(X); X = X * S + T
bco = BVHTree.FromPolygons([tuple(Mw @ v.co) for v in corpo.data.vertices], [tuple(p.vertices) for p in corpo.data.polygons]); bm_ = BVHTree.FromPolygons([tuple(p) for p in XB * S + T], [tuple(map(int, f)) for f in FB])
def raio_em(b, t, h):
    """raio da superfície na direção t, no plano inclinado da altura h da gola"""
    d = Vector((math.sin(t), -math.cos(t), -.29 * math.cos(t))); o_ = Vector((0, ey, h + 1.357 + (ey + .045) * .29)); q = b.ray_cast(o_, d)[0]; return math.hypot(q.x, q.y - ey) if q else np.nan
NT = 72; tt = (np.arange(NT) - NT / 2 + .5) * 2 * np.pi / NT; h0, h1 = .010, .056
def limpo(v):
    v = np.array(v); k = ~np.isnan(v); v = np.interp(np.arange(len(v)), np.arange(len(v))[k], v[k], period=len(v)); v = .5 * (v + v[::-1]); w = np.r_[v[-3:], v, v[:3]]; return np.convolve(w, [1, 3, 5, 6, 5, 3, 1], 'valid') / 24
an_ = np.linalg.norm(XA[:, :2] - [0, ey], axis=1); o_ = np.argsort(ang(XA)); r0 = np.interp(tt, ang(XA)[o_], an_[o_], period=2 * np.pi)
rm = limpo([raio_em(bco, t, h0 - .012) for t in tt]); r1 = limpo([raio_em(bm_, t, h1) for t in tt]); r2 = limpo([raio_em(bm_, t, h1 + .006) for t in tt])
m0 = np.clip((r0 - rm) / .012, -2.2, .3) * (h1 - h0); m1 = np.clip((r2 - r1) / .006, -.6, .8) * (h1 - h0)
diz('pescoço: raio no anel %.0f a %.0f mm, em cima %.0f a %.0f mm' % (1e3 * r0.min(), 1e3 * r0.max(), 1e3 * r1.min(), 1e3 * r1.max()))
lin = []
for u in (.08, .18, .30, .43, .57, .71, .85, .97):
    # a base se abre depressa e o alto segue o busto: Hermite no raio
    r_ = (2 * u ** 3 - 3 * u ** 2 + 1) * r0 + (u ** 3 - 2 * u ** 2 + u) * m0 + (3 * u ** 2 - 2 * u ** 3) * r1 + (u ** 3 - u ** 2) * m1; x_, y_ = r_ * np.sin(tt), ey - r_ * np.cos(tt); h_ = h0 + u * (h1 - h0)
    lin.append(np.stack([x_, y_, h_ + 1.357 + (y_ + .045) * .29], 1))
base = max(laco_de(F, lambda l: ((X[l][:, 2] - 1.357 - (X[l][:, 1] + .045) * .29).mean() < .07) and abs(X[l][:, 0].mean()) < .01, len(X)), key=len); nb = len(base); na = len(XA)
iL = n0 + np.arange(len(lin) * NT).reshape(-1, NT); X = np.vstack([X] + lin + [XA]); ia = n0 + iL.size + np.arange(na)
def ziper(a, b):
    a = [a[i] for i in np.argsort(ang(X[a]))]; b = [b[i] for i in np.argsort(ang(X[b]))]; ta, tb_ = ang(X[a]), ang(X[b]); i = j = 0; o = []; A_, B_ = len(a), len(b)
    while i < A_ or j < B_:
        pa = ta[(i + 1) % A_] + 2 * np.pi * ((i + 1) // A_) if i < A_ else 9e9; pb = tb_[(j + 1) % B_] + 2 * np.pi * ((j + 1) // B_) if j < B_ else 9e9
        if pa <= pb: o.append((a[i % A_], a[(i + 1) % A_], b[j % B_])); i += 1
        else: o.append((a[i % A_], b[(j + 1) % B_], b[j % B_])); j += 1
    return np.array(o)
F = np.vstack([F, tiras(iL, True), ziper(list(base), list(iL[-1])), ziper(list(iL[0]), list(ia))])
novos = iL.size; rot = np.r_[rot, np.zeros(novos, int), np.full(na, 50)]; um = np.r_[um, np.zeros(novos), np.arange(na)]; X = (X - T) / S
lado = np.r_[lado, np.where(X[n0:n0 + novos, 0] > 0, 1, -1), np.zeros(na, int)]; par = np.r_[par, iL[:, ::-1].ravel(), np.full(na, -1)]
F = orienta(F, X); diz('pescoço costurado: laço %d, anel %d' % (nb, na))
E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); gr = np.bincount(E.ravel(), minlength=len(X)); gm = gola(X)
r_ = np.linalg.norm(X[:, :2] * S + T[:2] - [0, ey], axis=1); mv = (rot == 0) & (gm < .085) & (r_ < .10); garg = np.exp(-(np.linalg.norm((X * S + T - [0, -.040, 1.438]) / [.066, .026, .015], axis=1)) ** 4) * (rot == 0); mv |= garg > .02; fz = (.5 * np.maximum(garg * 1.2, np.clip((.085 - gm) / .02, 0, 1) * np.clip((gm - .040) / .010, 0, 1)))[:, None]
for _ in range(10):
    sm = np.stack([np.bincount(E[:, 0], X[E[:, 1], a], len(X)) + np.bincount(E[:, 1], X[E[:, 0], a], len(X)) for a in range(3)], 1) / gr[:, None]; X[mv] += (fz * (sm - X))[mv]

# ---- 7. dentro da boca e globos (peças à parte)
def grade(P):  # P[a][b] -> tira aberta
    P = np.array(P); i = np.arange(P.shape[0] * P.shape[1]).reshape(P.shape[:2]); return P.reshape(-1, 3), tiras(i, False)
pecas = {}; lz = float(linha(0.)); yl = linha3[0, 1]
fund = np.vstack([BOCA[0], (BOCA[0] * [-1, 1, 1])[::-1][1:-1]]); sac = []        # rim fechado: metade + espelho
for t, dy, ex, ez in ((0, 0, 1, 1), (.3, .05, 1.02, 1.5), (.6, .11, .95, 1.7), (.85, .17, .7, 1.4), (1, .21, .3, .7)):
    P = fund.copy(); P[:, 1] = P[:, 1] * (1 - t) + (yl + .06) * t + dy; P[:, 0] *= ex; P[:, 2] = lz + (P[:, 2] - lz) * ez; sac.append(P)
P = np.array(sac); i = np.arange(P.shape[0] * P.shape[1]).reshape(P.shape[:2]); Xs = np.vstack([P.reshape(-1, 3), [[0, yl + .28, lz]]]); Fs = tiras(i, True); ult = i[-1]; Fs = np.vstack([Fs, [(ult[a], ult[(a + 1) % len(ult)], len(Xs) - 1) for a in range(len(ult))]])
pecas['saco'] = (Xs, Fs)
def arcada(z0, z1, rec, larg, n=26):
    a = np.linspace(-1, 1, n + 1); o = []
    for zz, dy in ((z0, .004), (z0 * .5 + z1 * .5, .0), (z1 * .85 + z0 * .15, .001), (z1, .006), (z1, .016), (z0, .016)):
        o.append([[larg * math.sin(t * 1.25) / math.sin(1.25), yl + rec + dy + .135 * (1 - math.cos(t * 1.25)) / (1 - math.cos(1.25)), z0 + (zz - z0) * (1 - .45 * abs(t) ** 4)] for t in a])
    return grade(o)
pecas['dentes_cima'] = arcada(lz + .034, lz - .003, .030, .082); pecas['dentes_baixo'] = arcada(lz - .033, lz - .007, .041, .076)
la, lb = 12, 14; lin = []
for a in range(la + 1):
    t = a / la; yy = yl + .056 + .20 * t; w = .050 * (1 - (1 - min(t / .35, 1)) ** 2) ** .5 if t < .35 else .050; h = .017 * (w / .050 + .15); zc_ = lz - .040 + .020 * math.sin(math.pi * min(t * 1.1, 1)) ; lin.append([[max(w, .002) * math.cos(b), yy, zc_ + h * math.sin(b) - (.004 * math.exp(-(math.cos(b) / .25) ** 2) if math.sin(b) > 0 else 0)] for b in np.linspace(0, 2 * np.pi, lb, endpoint=False)])
P = np.array(lin); i = np.arange(P.shape[0] * P.shape[1]).reshape(P.shape[:2]); Xl = np.vstack([P.reshape(-1, 3), P[0].mean(0)[None] - [[0, .002, 0]]]); pecas['lingua'] = (Xl, np.vstack([tiras(i, True), [(i[0][a], i[0][(a + 1) % lb], len(Xl) - 1) for a in range(lb)]]))
nt, na_ = 18, 40; Xg = [[0, -R, 0]]; ang_ = np.r_[np.linspace(0, .36, 7)[1:], np.linspace(.36, 2.1, nt - 5)[1:]]
for t in ang_:
    rr = R + .0045 * max(0, 1 - (math.sin(t) * R / (IRIS * 1.1)) ** 2) if t < 1 else R
    Xg += [[rr * math.sin(t) * math.cos(b), -rr * math.cos(t), rr * math.sin(t) * math.sin(b)] for b in np.linspace(0, 2 * np.pi, na_, endpoint=False)]
Xg[0] = [0, -R - .0045, 0]; Xg = np.array(Xg); Fg = [(0, 1 + (b + 1) % na_, 1 + b) for b in range(na_)]; i = 1 + np.arange(len(ang_) * na_).reshape(-1, na_); Fg = np.vstack([Fg, tiras(i, True)]); pecas['globo'] = (Xg, Fg)
sai = dict(X=X * S + T, F=F, rot=rot, um=um, lado=lado, par=par, NA=NA, S=S, T=T, CG=CG * S + T, R=R * S, IRIS=IRIS * S, M=M, MS=MS, MI=MI, NM=NM, NB=NB, lz=lz, yl=yl)
for k_, (a, b) in pecas.items():
    ce = Xg.mean(0) * 0 if k_ == 'globo' else a.mean(0)
    nn = np.cross(a[b[:, 1]] - a[b[:, 0]], a[b[:, 2]] - a[b[:, 0]]); s_ = ((a[b].mean(1) - (np.zeros(3) if k_ == 'globo' else ce)) * nn).sum(1).sum()
    if (s_ < 0) != (k_ == 'saco'): b = b[:, [0, 2, 1]]
    sai['X_' + k_] = a * S + (0 if k_ == 'globo' else T); sai['F_' + k_] = b
np.savez(A.OUT + '/a30.npz', **sai)
for o in list(bpy.data.objects):
    if o.name != 'Anahi_Corpo': bpy.data.objects.remove(o)
faz('Cabeca', sai['X'], F); [faz(k_, sai['X_' + k_], sai['F_' + k_]) for k_ in pecas if k_ != 'globo']
for l, nome in ((1, 'globo_e'), (-1, 'globo_d')): faz(nome, sai['X_globo'] + sai['CG'] * [l, 1, 1], sai['F_globo'])
cores = dict(Cabeca=(.86, .72, .64, 1), saco=(.35, .08, .1, 1), dentes_cima=(1, 1, 1, 1), dentes_baixo=(1, 1, 1, 1), lingua=(.85, .4, .42, 1), globo_e=(.95, .95, 1, 1), globo_d=(.95, .95, 1, 1))
for a, b in cores.items(): bpy.data.objects[a].color = b
fc = U.normais_np(sai['X'], F) if False else None
bord = laco_de(F, lambda l: True, len(X)); diz('bordas abertas: %s' % [len(l) for l in bord])
bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a30.blend', compress=True); diz('pronto')
