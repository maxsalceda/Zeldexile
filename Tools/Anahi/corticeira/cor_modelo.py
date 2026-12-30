"""Traje da Corticeira da Anahí, peças do jogo: malha, pesos, UV e o que cada peça cobre.
  blender -b --factory-startup -P Tools/Anahi/corticeira/cor_modelo.py          -> Builds/anahi/corticeira/<peça>.npz e saia.json
Tudo nasce do corpo dela (a53.blend): a peça justa é a própria pele afastada, com os mesmos pesos. A saia tem ossos próprios
(Saia<coluna>_<nó>): dez colunas em volta do quadril; cada pétala é presa às duas colunas vizinhas, então as camadas nunca se cruzam."""
import bpy, bmesh, sys, os, math, json, time
sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from mathutils.geometry import convex_hull_2d
t0 = time.time(); SAI = A.OUT + '/corticeira'; os.makedirs(SAI, exist_ok=True); bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a53.blend'); O = bpy.data.objects
J = {k: np.array(v) for k, v in json.load(open(A.OUT + '/a20_rig.json', encoding='utf-8'))['juntas'].items()}
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
def ss(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
# ---------------------------------------------------------------- o corpo
c = O['Anahi_Corpo']; me = c.data; X = U.co(c); n = len(X); me.calc_loop_triangles(); m_ = len(me.loop_triangles)
F = np.empty(m_ * 3, int); me.loop_triangles.foreach_get('vertices', F); F = F.reshape(-1, 3); L = np.empty(m_ * 3, int); me.loop_triangles.foreach_get('loops', L); L = L.reshape(-1, 3); MI = np.empty(m_, int); me.loop_triangles.foreach_get('material_index', MI)
uv = np.empty(len(me.loops) * 2); me.uv_layers['UVMap'].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); UVF = uv[L]; TUV = UVF + np.stack([(MI == 2).astype(float), np.zeros(m_)], 1)[:, None]
WB, OSSOS = U.matriz_pesos(c); nB = len(OSSOS)
_, pr, ju = np.unique(np.round(X / 1e-5).astype(np.int64), axis=0, return_index=True, return_inverse=True); ju = ju.ravel(); P = X[pr]; T = ju[F]; ok = (T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2]); T = T[ok]; TUV = TUV[ok]; nP = len(P)
COL = [0, 38, 68, 100, 140, 180, -140, -100, -68, -38]; NOS = [0., .10, .22, .35, .49, .64]; SAIA = ['Saia%02d_%d' % (i, j) for i in range(len(COL)) for j in range(len(NOS) - 1)]
OSSOS = list(OSSOS) + SAIA; IO = {b: i for i, b in enumerate(OSSOS)}; Wb = np.concatenate([WB[pr], np.zeros((nP, len(SAIA)), np.float32)], 1).astype(np.float32)
E = np.unique(np.sort(np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), 1), axis=0); gr = np.maximum(np.bincount(E.ravel(), minlength=nP), 1)
def media(V, k=1):
    V = np.asarray(V, float)
    for _ in range(k): V = .5 * V + .5 * (np.bincount(E[:, 0], V[E[:, 1]], nP) + np.bincount(E[:, 1], V[E[:, 0]], nP)) / gr if V.ndim == 1 else np.stack([media(V[:, j]) for j in range(V.shape[1])], 1)
    return V
def normais(P, T): N = np.zeros_like(P); f = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); [np.add.at(N, T[:, j], f) for j in range(3)]; return unit(N)
N1 = unit(media(normais(P, T), 2)); N = unit(media(N1, 5)); ibr = [i for i, s in enumerate(OSSOS) if any(k in s for k in ('Arm', 'Hand', 'Elbow', 'Wrist', 'ShoulderHalf'))]; wb = media(Wb[:, ibr].sum(1), 3)
ARV = BVHTree.FromPolygons(P.tolist(), T.tolist()); ARC = BVHTree.FromPolygons(P.tolist(), T[(wb[T] < .3).all(1)].tolist()); KD = KDTree(nP); [KD.insert(p, i) for i, p in enumerate(P.tolist())]; KD.balance(); ax = np.abs(P[:, 0]); y, z = P[:, 1], P[:, 2]
def ao_longo(P):
    r = np.full(len(P), -9.)
    for s, L_ in ((1, 'Left'), (-1, 'Right')):
        a, b, d = J[L_ + 'Arm'], J[L_ + 'ForeArm'], J[L_ + 'Hand']; t1 = (P - a) @ (b - a) / ((b - a) @ (b - a)); t2 = 1 + (P - b) @ (d - b) / ((d - b) @ (d - b)); q = P[:, 0] * s > 0; r[q] = np.where(t1[q] < 1, t1[q], np.maximum(t2[q], 1))
    return r
tb = ao_longo(P)
# ---------------------------------------------------------------- as partes
PARTES = []; PECA = None; COBERTO = {}
# lugares na textura: coluna da esquerda para enfeites, o resto para a peça justa
SW = dict(carmim=(0, .5, .25, 1.), marfim=(0, .25, .125, .5), ouro=(.125, .375, .25, .5), gema=(.125, .25, .25, .375), vinho=(0, .125, .125, .25), noite=(.125, .125, .25, .25), sola=(0, 0, .125, .125), pano=(.125, 0, .25, .125))
def no(sw, u, v): a = SW[sw]; m = .006; return np.stack([a[0] + m + (a[2] - a[0] - 2 * m) * np.clip(u, 0, 1), a[1] + m + (a[3] - a[1] - 2 * m) * np.clip(v, 0, 1)], -1)
def poe(X, F, UVc, W, N, alfa=1., pinta=None, alto=False):
    """guarda uma parte: UVc por canto; pinta=(etiqueta, posição na pele) para o que é pintado por lugar"""
    F = np.asarray(F, int); X = np.asarray(X, float); q = len(F); PARTES.append(dict(peca=PECA, X=X, F=F, UV=np.asarray(UVc, float), W=np.asarray(W, np.float32), N=unit(np.asarray(N, float)), alfa=np.broadcast_to(np.asarray(alfa, float), len(X)).copy(), tag=pinta[0] if pinta else '', pos=pinta[1] if pinta else np.zeros((len(X), 3)), alto=alto))
def pele_W(Q):
    r = np.zeros((len(Q), len(OSSOS)), np.float32)
    for i, p in enumerate(np.asarray(Q, float)):
        v = KD.find_n(Vector(p), 4); w = np.array([1 / (d + 1e-4) for _, _, d in v]); w /= w.sum(); r[i] = sum(a * Wb[k] for a, (_, k, _) in zip(w, v))
    return r
def rijo(k, **o): r = np.zeros((k, len(OSSOS)), np.float32); [r.__setitem__((slice(None), IO[b]), v) for b, v in o.items()]; return r
def recorte(campo):
    """faces com campo > 0, cortadas na linha: pontos como misturas (a, b, t) da malha da pele"""
    s = np.where(np.abs(campo) < 1e-7, 1e-7, campo); pos = s > 0; ct = pos[T].sum(1); novo = {}; mis = []; Fs = [T[ct == 3]]; Us = [TUV[ct == 3]]; f2 = []; u2 = []; bord = []
    def corta(a, b, ua, ub):
        t = s[a] / (s[a] - s[b]); q = (min(a, b), max(a, b))
        if q not in novo: novo[q] = nP + len(mis); mis.append((a, b, t))
        return novo[q], ua + (ub - ua) * t
    for i in np.nonzero((ct == 1) | (ct == 2))[0]:
        t = T[i].tolist(); u = list(TUV[i])
        while not (pos[t[0]] and not pos[t[2]]): t = t[1:] + t[:1]; u = u[1:] + u[:1]
        if pos[t[1]]: a, ua = corta(t[1], t[2], u[1], u[2]); b, ub = corta(t[2], t[0], u[2], u[0]) if False else corta(t[0], t[2], u[0], u[2]); f2 += [[t[0], t[1], a], [t[0], a, b]]; u2 += [[u[0], u[1], ua], [u[0], ua, ub]]; bord.append((a, b))
        else: a, ua = corta(t[0], t[1], u[0], u[1]); b, ub = corta(t[0], t[2], u[0], u[2]); f2.append([t[0], a, b]); u2.append([u[0], ua, ub]); bord.append((a, b))
    if f2: Fs.append(np.array(f2)); Us.append(np.array(u2))
    return np.concatenate(Fs), np.concatenate(Us), mis, bord
def mistura(V, mis): return np.concatenate([V, np.array([V[a] * (1 - t) + V[b] * t for a, b, t in mis]).reshape((len(mis),) + V.shape[1:])]) if mis else V
def fios(bord):
    viz = {}
    for a, b in bord: viz.setdefault(a, []).append(b); viz.setdefault(b, []).append(a)
    falta = set(viz); r = []
    while falta:
        pont = [v for v in falta if len(viz[v]) == 1]; a = pont[0] if pont else next(iter(falta)); fio = [a]; falta.discard(a)
        while True:
            q = [v for v in viz[fio[-1]] if v in falta]
            if not q: break
            fio.append(q[0]); falta.discard(q[0])
        r.append(fio)
    return r
def reamostra(L, fecha, passo=.006, alisa=0):
    if fecha: L = np.vstack([L, L[:1]])
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=1))]; k = max(8, int(d[-1] / passo)); t = np.linspace(0, d[-1], k + 1); L = np.stack([np.interp(t, d, L[:, j]) for j in range(L.shape[1])], 1)
    if fecha: L = L[:-1]
    for _ in range(alisa): a = (np.roll(L, 1, 0) + np.roll(L, -1, 0)) / 2; a = a if fecha else np.vstack([L[:1], a[1:-1], L[-1:]]); L = .5 * L + .5 * a
    return L
def tubo(L, r, sw='ouro', fecha=False, lados=6, W=None, alto=False, alfa=0.):
    L = np.asarray(L, float); k = len(L); r = np.broadcast_to(r, k); t = unit((np.roll(L, -1, 0) - np.roll(L, 1, 0)) if fecha else np.gradient(L, axis=0)); u = np.cross(t[0], [0, 0, 1.]); u = u if np.linalg.norm(u) > .1 else np.cross(t[0], [1., 0, 0]); Us = []
    for i in range(k): u = unit(u - t[i] * (u @ t[i])); Us.append(u)
    Us = np.array(Us); V_ = np.cross(t, Us); a = np.linspace(0, 2 * np.pi, lados, endpoint=False); R = Us[:, None] * np.cos(a)[None, :, None] + V_[:, None] * np.sin(a)[None, :, None]; V = (L[:, None] + r[:, None, None] * R).reshape(-1, 3); R = R.reshape(-1, 3); fs = []
    for i in range(k if fecha else k - 1):
        for j in range(lados): j2 = (j + 1) % lados; i2 = (i + 1) % k; q = (i * lados + j, i * lados + j2, i2 * lados + j2, i2 * lados + j); fs += [(q[0], q[1], q[2]), (q[0], q[2], q[3])]
    if not fecha: b = (k - 1) * lados; fs += [(0, j + 1, j) for j in range(1, lados - 1)] + [(b, b + j, b + j + 1) for j in range(1, lados - 1)]
    fs = np.array(fs); nx = (P[KD.find(Vector(L[k // 2]))[1]] - L[k // 2]); g = R[:, 2] * .5 + .5; sent = np.cross(V[fs[0, 1]] - V[fs[0, 0]], V[fs[0, 2]] - V[fs[0, 0]]) @ R[fs[0, 0]]
    if sent < 0: fs = fs[:, ::-1]
    if W is None: W = pele_W(L)
    elif callable(W): W = W(L)
    elif len(W) == 1: W = np.repeat(W, k, 0)
    s_ = np.repeat(np.arange(k) / max(k, 1), lados); UV = no(sw, (s_ * 6) % 1 * .9 + .05, g); poe(V, fs, UV[fs], np.repeat(W, lados, 0), R, alfa, alto=alto)
def casca(campo, folga, tag, vivo=0, W=None, aba=True, alto=False, cobre=True, alfa=1., passo=.006, lisa=6):
    folga = np.broadcast_to(np.asarray(folga, float), nP); Fs, Us, mis, bord = recorte(campo); W = Wb if W is None else W; Q = mistura(P + N * folga[:, None], mis); S = mistura(P + N * .0004, mis); B = mistura(P, mis); Wq = mistura(W, mis); Nq = mistura(unit(media(normais(P + N * folga[:, None], T), 3)), mis)
    u, inv = np.unique(Fs, return_inverse=True); poe(Q[u], inv.reshape(-1, 3), Us, Wq[u], Nq[u], alfa, (tag, B[u]), alto)
    if cobre: COBERTO.setdefault(PECA, np.zeros(nP, bool)); COBERTO[PECA] |= campo > 0
    if aba and bord:                                # a beirada desce até a pele: sem ela se veria o vão
        b = np.array(bord); i, inv = np.unique(b, return_inverse=True); inv = inv.reshape(-1, 2); k = len(i); V = np.vstack([Q[i], S[i]]); fs = np.vstack([np.c_[inv[:, 0], inv[:, 1], inv[:, 1] + k], np.c_[inv[:, 0], inv[:, 1] + k, inv[:, 0] + k]]); fs = np.vstack([fs, fs[:, ::-1]]); poe(V, fs, no('noite', np.full(fs.shape, .5), np.full(fs.shape, .3)), np.vstack([Wq[i]] * 2), np.vstack([Nq[i]] * 2), 0., alto=alto)
    if vivo: [tubo(q, vivo, 'ouro', fe, alto=alto) for q, fe in contorno_de(Q, bord, passo, lisa)]
def contorno_de(Q, bord, passo=.006, lisa=6):
    r = []
    for f in fios(bord):
        if len(f) < 10: continue
        L = Q[f]; fe = np.linalg.norm(L[0] - L[-1]) < .014; r.append((reamostra(L, fe, passo, lisa), fe))
    return r
def risco(campo, folga, r, dentro=None, sw='ouro'):
    """só a linha onde campo = 0, sobre uma peça de folga dada"""
    _, _, mis, bord = recorte(campo)
    if dentro is not None: d_ = mistura(np.asarray(dentro, float), mis); bord = [(a, b) for a, b in bord if d_[a] > 0 and d_[b] > 0]
    Q = mistura(P + N * np.broadcast_to(np.asarray(folga, float), nP)[:, None], mis); [tubo(L, r, sw, fe) for L, fe in contorno_de(Q, bord)]
def petala(eixo, lado, larg, W, sw='carmim', concavo=.18, ponta=1.7, cheia=.62, debrum=.0021, grossa=.0022, base=.35, m=13, alfa=.6, alto=False, sup=None, empurra=None):
    eixo = np.asarray(eixo, float); k = len(eixo); t = np.linspace(0, 1, k); Lz = np.broadcast_to(lado, (k, 3)); d = unit(np.gradient(eixo, axis=0)); Lz = unit(Lz - d * (Lz * d).sum(1)[:, None]); nor = np.cross(d, Lz)
    w = np.where(t < cheia, base + (1 - base) * np.sin(np.pi / 2 * t / cheia), np.cos(np.pi / 2 * (np.clip((t - cheia) / (1 - cheia), 0, 1)) ** ponta)) * larg / 2; w = np.maximum(w, .0006); s = np.linspace(-1, 1, m)
    V = eixo[:, None] + Lz[:, None] * (w[:, None] * s)[..., None] - nor[:, None] * (concavo * w[:, None] * s ** 2)[..., None] + nor[:, None] * (.0014 * np.exp(-(s / .10) ** 2) * (1 - t)[:, None])[..., None]
    if sup: V = sup(w[:, None] * s, s)
    if empurra: V = empurra(V)
    Nv = unit(np.cross(np.gradient(V, axis=0), np.gradient(V, axis=1))); Nv = np.where((Nv * nor[:, None]).sum(2, keepdims=True) < 0, -Nv, Nv); Vf = (V + Nv * grossa / 2).reshape(-1, 3); Vt = (V - Nv * grossa / 2).reshape(-1, 3); Nv = Nv.reshape(-1, 3); fs = []
    for i in range(k - 1):
        for j in range(m - 1): q = (i * m + j, i * m + j + 1, (i + 1) * m + j + 1, (i + 1) * m + j); fs += [(q[0], q[1], q[2]), (q[0], q[2], q[3])]
    fs = np.array(fs); a = np.cross(Vf[fs[:, 1]] - Vf[fs[:, 0]], Vf[fs[:, 2]] - Vf[fs[:, 0]]).sum(0) if False else (np.cross(Vf[fs[:, 1]] - Vf[fs[:, 0]], Vf[fs[:, 2]] - Vf[fs[:, 0]]) * Nv[fs[:, 0]]).sum()
    if a < 0: fs = fs[:, ::-1]
    UV = no(sw, np.tile(s * .5 * (w / w.max())[:, None] + .5, 1).ravel(), 1 - np.repeat(t, m)); pega = lambda Q: W(Q) if callable(W) else (np.repeat(W, len(Q), 0) if len(W) == 1 else W); Wm = pega(V.reshape(-1, 3))
    poe(np.vstack([Vf, Vt]), np.vstack([fs, fs[:, ::-1] + len(Vf)]), np.vstack([UV[fs], UV[fs[:, ::-1]]]), np.vstack([Wm, Wm]), np.vstack([Nv, -Nv]), alfa, alto=alto)
    if debrum: tubo(np.vstack([V[:, 0], V[::-1, -1]]), debrum, W=W, alto=alto)
    return V
def bezier(p, k=24): p = np.array(p, float); t = np.linspace(0, 1, k)[:, None]; return (1 - t) ** 3 * p[0] + 3 * (1 - t) ** 2 * t * p[1] + 3 * (1 - t) * t ** 2 * p[2] + t ** 3 * p[3]
def esfera(c, r, sw, W, esc=(1, 1, 1), seg=12, an=8, alto=False):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=an, radius=1); bmesh.ops.triangulate(bm, faces=bm.faces[:]); R = np.array([v.co[:] for v in bm.verts]); fs = np.array([[v.index for v in f.verts] for f in bm.faces]); bm.free(); V = R * r * np.array(esc) + c; UV = no(sw, R[:, 0] * .45 + .5, R[:, 2] * .45 + .5)
    W = pele_W([c]) if W is None else (W(np.array([c])) if callable(W) else W); poe(V, fs, UV[fs], np.repeat(W, len(V), 0), R / np.array(esc), 0., alto=alto)
def flor(c, frente, cima, tam, W=None, alto=False):
    c = np.array(c, float); W = pele_W([c]) if W is None else W; f = unit(np.array(frente, float)); u = np.array(cima, float); u = unit(u - f * (u @ f)); l = np.cross(u, f); q = lambda a, b, d: c + tam * (a * l + b * u + d * f); o = dict(debrum=.0011, alfa=.35, m=9, grossa=.0014, alto=alto)
    petala(bezier([q(0, 0, .02), q(0, .35, .22), q(0, .8, .20), q(0, 1.05, -.05)], 12), l, tam * 1.05, W, concavo=-.22, ponta=2.4, cheia=.58, **o)
    for s in (-1, 1): petala(bezier([q(0, 0, .05), q(.30 * s, .10, .26), q(.70 * s, .05, .24), q(.92 * s, -.22, .02)], 11), u, tam * .55, W, concavo=-.2 * s, ponta=2., cheia=.6, **o)
    petala(bezier([q(0, 0, .05), q(0, -.25, .32), q(0, -.62, .34), q(0, -.85, .08)], 11), l, tam * .42, W, concavo=.3, ponta=1.8, cheia=.55, **o)
    for a in (-.12, 0, .12): tubo(bezier([q(0, 0, .05), q(a, .05, .35), q(a * 2, .25, .55), q(a * 2.4, .48, .50)], 8), tam * .026, W=W, lados=5, alto=alto)
    esfera(q(0, 0, .16), tam * .15, 'gema', W, seg=10, an=6, alto=alto)
def pele_em(x, zz, d, arv=ARV): h_ = arv.ray_cast(Vector((x, -.4, zz)), Vector((0, 1, 0))); return np.array(h_[0]) + np.array(h_[1]) * d
tronco = (.5 - wb) * .1

# ================================================================ PEITORAL
PECA = 'peitoral'; atras = ss(.0, .05, y)
topo = 1.232 + .020 * np.exp(-((ax - .078) / .042) ** 2) - .034 * np.exp(-(ax / .030) ** 2) - .022 * atras; baixo = 1.040 - .070 * np.exp(-(ax / .050) ** 2) * (y < 0)
Wc = Wb.copy(); q = [i for i in ibr] + [IO['LeftShoulder'], IO['RightShoulder']]; k = 1 - .45 * ss(1.16, 1.21, z)[:, None]; tira = Wc[:, q] * (1 - k); Wc[:, q] *= k; Wc[:, IO['Spine2']] += tira.sum(1)       # o corpete não vai todo com o braço
corpete = ss(-.0015, .0015, z - baixo); folga = .0026 + .0036 * corpete
casca(np.minimum.reduce([tronco, z - .985, topo - z]), folga, 'peitoral', vivo=.0027, W=Wc, lisa=8)
risco(z - baixo, .0062, .0024, tronco)
painel = np.minimum.reduce([topo - .016 - z, z - baixo - .006, .012 + .055 * ss(1.075, 1.20, z) - ax + .010 * ss(1.06, .99, z), -y - .01]); risco(painel, folga, .0015)
g_ = z - (1.368 + (y + .02) * .25); casca(np.minimum(tronco + .002, .0085 - np.abs(g_)), .0030, 'gola', vivo=.0019, cobre=False)
for s in (-1, 1): L_ = reamostra(np.array([pele_em(s * (.092 - .046 * f_ ** 1.15), 1.246 + .112 * f_, .0036) for f_ in np.linspace(0, 1, 24)]), False, .006, 6); tubo(L_, .0036, 'vinho', alfa=.3); tubo(L_ + [-s * .0036, -.0014, 0], .0015)
tubo(np.array([pele_em(0, zz, .0032) for zz in np.linspace(1.352, 1.318, 8)]), .0011, lados=5); esfera(pele_em(0, 1.311, .005), .0066, 'gema', None, (.8, .6, 1.3)); flor(pele_em(0, 1.362, .006), (0, -1, .1), (0, 0, 1), .018); flor(pele_em(0, 1.187, .012), (0, -1, .1), (0, 0, 1), .022)
om = J['LeftArm']; Wo = rijo(1, LeftShoulderHalf=.72, LeftShoulder=.28)
def sobre_ombro(camada, borda=None):
    """empurra a pétala para fora do ombro, a partir da junta: a pele que incha quando o braço desce ou sobe não a fura"""
    def f(V):
        R_ = V - om; r_ = np.linalg.norm(R_, axis=-1); d_ = R_ / r_[..., None]; pele_ = np.zeros(r_.shape)
        for i_ in np.ndindex(r_.shape): h_ = ARV.ray_cast(Vector(om + d_[i_] * .25), Vector(-d_[i_])); pele_[i_] = .25 - h_[3] if h_[0] and h_[3] < .22 else 0
        quer = np.maximum(r_, pele_ + .017 + camada * .006); k_ = quer - r_
        for _ in range(6): k_[1:-1, 1:-1] = np.maximum(k_[1:-1, 1:-1], .25 * (k_[:-2, 1:-1] + k_[2:, 1:-1] + k_[1:-1, :-2] + k_[1:-1, 2:]))
        return om + d_ * (r_ + k_)[..., None]
    return f
for i, (ab, lg, h) in enumerate(((-.55, .095, .000), (.55, .095, .000), (0, .115, .010))):
    dy = -math.sin(ab) * .9 / 1.31; b_ = om + np.array([-.030, -.012 * np.sign(ab), .047 + h]); petala(bezier([b_, b_ + [.045, dy * .03, .020], b_ + [.095, dy * .075, -.030], b_ + [.115 + .02 * (i == 2), dy * .105, -.115]], 20), (0, 1, 0), lg, Wo, concavo=.30, ponta=1.8, cheia=.52, debrum=.0024, empurra=sobre_ombro(i == 2))
flor(om + [-.024, -.022, .078], (.35, -.75, .5), (0, .2, 1), .030, Wo)

# ================================================================ CALÇA e SAIA
PECA = 'calca'; meio = np.exp(-(ax / .05) ** 2) * (y < 0); cb, ca = 1.000 - .020 * meio, .962 - .022 * meio; cinto = np.minimum(cb - z, z - ca); folga = .0024 + .0046 * ss(-.0015, .0015, cinto)
casca(np.minimum.reduce([tronco, cb - z, z - .092]), folga, 'calca', vivo=.0025); risco(z - ca, .0070, .0025, tronco)
def alcance(az, zz, meia=.04):
    a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); l_ = np.array([math.cos(a), math.sin(a), 0]); q = np.array([0, -.01, zz]); return max((np.array(ARC.ray_cast(Vector(q + r_ * .5 + l_ * o_), Vector(-r_))[0] or (0, 0, 0)) - q) @ r_ for o_ in (-meia, 0, meia))
GR = {}
def raio(az, D, camada):
    """a superfície da saia: a mesma para todas as pétalas, uma camada sempre a mesma distância por fora da outra"""
    if not GR:
        T_ = np.stack([raio0(a) for a in range(0, 360, 5)])
        for _ in range(4): T_ = .5 * T_ + .25 * (np.roll(T_, 1, 0) + np.roll(T_, -1, 0))
        GR['t'] = T_
    a, D = np.broadcast_arrays(np.asarray(az, float) % 360 / 5, np.asarray(D, float)); i = np.floor(a).astype(int); f = a - i; q = np.clip(D, 0, .66) * 100; j = np.minimum(np.floor(q).astype(int), 65); h_ = q - j; t = GR['t']; i2 = (i + 1) % 72; i = i % 72
    return (t[i, j] * (1 - h_) + t[i, j + 1] * h_) * (1 - f) + (t[i2, j] * (1 - h_) + t[i2, j + 1] * h_) * f + camada * .0095 * (.45 + .55 * ss(0, .12, D))
def raio0(az):
    lado_ = abs((az + 180) % 360 - 180); abre = .05 + .11 * float(ss(22, 50, lado_)); g = np.linspace(0, .66, 67); mx = np.maximum.accumulate([alcance(az, .972 - q) for q in g]); rr = mx + .008 + abre * .6 * (g / .6) ** 1.35
    for _ in range(10): rr[1:-1] = .5 * rr[1:-1] + .25 * (rr[:-2] + rr[2:])
    return rr
def ponto(az, D, r): a = math.radians(az); r = np.atleast_1d(r); D = np.atleast_1d(D); return np.stack([math.sin(a) * r, -.01 - math.cos(a) * r, .972 - D], 1)
NO = np.array([ponto(az, NOS, raio(az, NOS, 0)) for az in COL])                    # (coluna, nó, 3)
def saiaW(frente=None):
    """pesos de um pedaço da saia; frente=True prende só à coluna da frente, 'ponte' deixa a corrente ir da frente ao lado"""
    def f(Q):
        Q = np.asarray(Q, float); az = np.degrees(np.arctan2(Q[:, 0], -(Q[:, 1] + .01))); D = np.clip(.972 - Q[:, 2], 0, .7); W = np.zeros((len(Q), len(OSSOS)), np.float32); voltas = sorted([(a % 360, i) for i, a in enumerate(COL) if a != 0])
        for v in range(len(Q)):
            a = az[v] % 360
            if frente is True: cs = [(0, 1.)]
            elif a <= voltas[0][0] or a >= voltas[-1][0]:
                i = voltas[0][1] if a <= 180 else voltas[-1][1]
                f0 = min(abs(az[v]) / 38, 1) if frente == 'ponte' else 1; cs = [(i, f0), (0, 1 - f0)]
            else: h = next(k for k in range(1, len(voltas)) if voltas[k][0] >= a); (a0, i0), (a1, i1) = voltas[h - 1], voltas[h]; g = float(ss(.08, .92, (a - a0) / (a1 - a0))); cs = [(i0, 1 - g), (i1, g)]
            d = D[v]; j = min(int(np.searchsorted(NOS, d, 'right')) - 1, len(NOS) - 2); q = (d - NOS[j]) / (NOS[j + 1] - NOS[j]); js = [(j, 1.)]
            if q < .4 and j > 0: g = .5 * (1 - q / .4); js = [(j, 1 - g), (j - 1, g)]
            elif q > .6 and j < len(NOS) - 2: g = .5 * (q - .6) / .4; js = [(j, 1 - g), (j + 1, g)]
            pr_ = float(ss(.05, .0, d))
            for i, wi in cs:
                for j_, wj in js: W[v, IO['Saia%02d_%d' % (i, j_)]] += wi * wj * (1 - pr_)
            W[v, IO['Hips']] += pr_
        return W
    return f
def saia(az, comp, larg, camada, sw='carmim', frente=None):
    D = np.linspace(0, comp, 30); a = math.radians(az)
    def sup(w, s):                                      # a largura vira ângulo em volta do quadril; a beirada fecha 3 mm e a nervura do meio sobressai
        Dg = D[:, None] * np.ones_like(w); ang = az + np.degrees(w / raio(az, D, camada)[:, None]); r_ = raio(ang, Dg, camada) - .003 * s ** 2 + .0014 * np.exp(-(s / .10) ** 2); q = np.radians(ang); return np.stack([np.sin(q) * r_, -.01 - np.cos(q) * r_, .972 - Dg], -1)
    petala(ponto(az, D, raio(az, D, camada)), (math.cos(a), math.sin(a), 0), larg, saiaW(frente), sw, concavo=.16, ponta=1.9, cheia=.55, debrum=.0028, base=.55, grossa=.003, m=17, sup=sup)
for q in ((180, .60, .21, 3), (135, .60, .19, 2), (-135, .50, .18, 2), (90, .54, .18, 3), (-92, .36, .17, 3), (52, .42, .145, 4), (-56, .25, .13, 4)): saia(*q)
for q in ((158, .62, .15, 0), (-158, .56, .15, 0), (113, .62, .15, 0), (-113, .45, .15, 0), (71, .50, .13, 1), (-74, .33, .13, 1)): saia(*q, sw='marfim')
saia(0, .27, .115, 1, 'marfim', True); saia(0, .205, .095, 3, 'carmim', True)
Wh = rijo(1, Hips=1.); fv = np.array(ARV.find_nearest(Vector((0, -.13, .965)))[0]) + [0, -.022, 0]; flor(fv, (0, -1, 0), (0, 0, 1), .036, Wh, alto=True)
def rente(az, zz, d): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); return np.array([0, -.01, zz]) + r_ * (alcance(az, zz, .0) + d)
anel = np.array([ponto(a, .005 + .012 * math.exp(-(a / 25) ** 2), raio(a, .006, 1.2 + 4 * float(ss(24, 40, abs(a)))))[0] for a in range(-180, 180, 4)]); tubo(reamostra(anel, True, .007, 6), .0042, 'ouro', True, 8, Wh, alto=True)          # o cordão que esconde o topo das pétalas
for f_ in (.045, .075): [esfera(p, .0034, 'ouro', saiaW('ponte'), seg=8, an=5, alto=True) for p in reamostra(np.array([ponto(a, .028 + f_ * math.sin(math.pi * (a + 86) / 80), raio(a, .028 + f_ * math.sin(math.pi * (a + 86) / 80), 4.9))[0] for a in np.linspace(-86, -6, 30)]), False, .0095, 5)]

# ================================================================ BOTAS
PECA = 'botas'; fr = ss(.02, -.05, y); bt = .565 + .045 * fr; dobra = np.minimum(bt - .010 - z, z - .530 - .045 * fr); folga = .0050 + .0022 * ss(-.0015, .0015, dobra)
casca(np.minimum(bt - z, z - .088), folga, 'bota', vivo=.0029, alto=True); risco(z - .530 - .045 * fr, folga, .0018)
q = [i for i, s in enumerate(OSSOS) if 'Toe' in s and 'ToeBase' not in s]; Wt = Wb.copy()
for i in q: Wt[:, IO['LeftToeBase' if OSSOS[i].startswith('Left') else 'RightToeBase']] += Wt[:, i]; Wt[:, i] = 0
def pe(s):
    sel = (P[T][:, :, 0] > 0).all(1) & (z[T] < .135).all(1); u, inv = np.unique(T[sel], return_inverse=True); me2 = bpy.data.meshes.new('pe'); me2.from_pydata((P[u] + N[u] * .0105).tolist(), [], inv.reshape(-1, 3).tolist()); o = bpy.data.objects.new('pe', me2); bpy.context.scene.collection.objects.link(o)
    bm = bmesh.new(); bm.from_mesh(me2); bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(me2); bm.free()
    for nome, tipo, at in (('r', 'REMESH', dict(mode='VOXEL', voxel_size=.0042, use_smooth_shade=True)), ('s', 'SMOOTH', dict(factor=.5, iterations=34)), ('d', 'DISPLACE', dict(strength=-.0022, mid_level=0)), ('t', 'TRIANGULATE', {})): k = o.modifiers.new(nome, tipo); [setattr(k, a, b) for a, b in at.items()]
    ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); q = ev.to_mesh(); V = np.array([v.co[:] for v in q.vertices]); fs = np.array([p.vertices[:] for p in q.polygons]); ev.to_mesh_clear(); bpy.data.objects.remove(o)
    fs = fs[(V[fs][:, :, 2] < .114).all(1)]; u, inv = np.unique(fs, return_inverse=True); V = V[u]; fs = inv.reshape(-1, 3); V[:, 2] = np.maximum(V[:, 2], -.003); V *= [s, 1, 1]
    if s < 0: fs = fs[:, ::-1]
    return V, fs
def sola_W(Q, s): L_ = 'Left' if s > 0 else 'Right'; tb_ = J['LeftToeBase']; g = ss(tb_[1] + .022, tb_[1] - .022, np.asarray(Q)[:, 1]); r = np.zeros((len(Q), len(OSSOS)), np.float32); r[:, IO[L_ + 'ToeBase']] = g; r[:, IO[L_ + 'Foot']] = 1 - g; return r
COBERTO['botas'] |= z < .10
for s in (1, -1):
    V, fs = pe(s); Nf = unit(np.stack([np.bincount(fs.ravel(), np.repeat(np.cross(V[fs[:, 1]] - V[fs[:, 0]], V[fs[:, 2]] - V[fs[:, 0]])[:, j], 3), len(V)) for j in range(3)], 1)); guarda = Wb; Wb = Wt; Wn = pele_W(V); Wb = guarda; g = ss(.075, .040, V[:, 2])[:, None]; W = Wn * (1 - g) + sola_W(V, s) * g
    fora = np.where(Nf[fs].mean(1)[:, 0] * s > 0, 1, 0); cx = {(1, 1): 0, (1, 0): 1, (-1, 1): 2, (-1, 0): 3}; k = np.array([cx[(s, a)] for a in fora]); U_ = np.stack([.268 + .182 * k[:, None] + .172 * (V[fs][:, :, 1] + .215) / .28, .012 + .172 * V[fs][:, :, 2] / .28 + .004], 2); poe(V, fs, U_ - 10, W, Nf, 1., ('pe', V))        # -10: já no lugar certo da textura
    Y = V[V[:, 2] < .040]; H = np.array([Y[i, :2] for i in convex_hull_2d([Vector(p) for p in Y[:, :2]])]); H = reamostra(np.c_[H, np.zeros(len(H))], True, .007, 8)[:, :2]; cx_ = Y[:, :2].mean(0); H = cx_ + (H - cx_) * 1.03; k = len(H); yy = H[:, 1]; fundo = -.020 + .008 * np.exp(-((yy + .045) / .022) ** 2); r_ = [np.c_[H, np.full(k, .007)], np.c_[H, fundo + .001], np.c_[cx_ + (H - cx_) * .97, fundo]]; V = np.vstack(r_ + [np.c_[cx_ + (H - cx_) * 0, [-.018] * k]]); fs = []
    for a in range(3):
        for i in range(k): j = (i + 1) % k; fs += [(a * k + i, a * k + k + i, a * k + k + j), (a * k + i, a * k + k + j, a * k + j)]
    fs = np.array(fs); area = np.cross(V[fs[0, 1]] - V[fs[0, 0]], V[fs[0, 2]] - V[fs[0, 0]]) @ np.r_[H[0] - cx_, 0]; fs = fs if area > 0 else fs[:, ::-1]; Ns = np.vstack([np.c_[unit(H - cx_), np.zeros(k)]] * 2 + [np.tile([0, 0, -1.], (2 * k, 1))]); poe(V, fs, no('sola', np.full(fs.shape, .5), V[fs][:, :, 2] / .03 + .7), sola_W(V, s), Ns, .8)
    tubo(r_[0], .0026, 'ouro', True, W=lambda Q, s=s: sola_W(Q, s)); L_ = 'Left' if s > 0 else 'Right'
    kx = .091 * s; Wj = rijo(1, **{L_ + 'KneeHalf': 1.}); petala(np.array([pele_em(kx, .400 + .175 * t, .011 + .012 * math.sin(math.pi * t)) for t in np.linspace(0, 1, 16)])[::-1], (1, 0, 0), .080, Wj, concavo=.35, ponta=1.7, cheia=.5, debrum=.0024, base=.12, alto=True)
casca(np.minimum(.128 - z, z - .098), .0112, 'tornozelo', vivo=.0026)

# ================================================================ LUVAS
PECA = 'luvas'; mao = wb - .5; b1 = np.minimum(tb - .56, .66 - tb); b2 = np.minimum(tb - 1.42, 1.90 - tb); folga = .0019 + .0020 * ss(-.004, .004, b1) + .0040 * ss(-.004, .004, b2)
casca(np.minimum(mao * .1, (tb - .52) * .2), folga, 'luva', vivo=.0025); [risco(tb - t_, f_, r_, mao) for t_, f_, r_ in ((.56, .0040, .0019), (.66, .0040, .0019), (1.42, .0060, .0025), (1.90, .0060, .0025))]
for s, L_ in ((1, 'Left'), (-1, 'Right')):
    a_, b_ = J[L_ + 'ForeArm'], J[L_ + 'Hand']; d_ = unit(b_ - a_); v = np.array([s * .75, -.25, .6]); ext = unit(v - d_ * (v @ d_)); L = []; Wf = rijo(1, **{L_ + 'ForeArmTwist2': 1.})
    for t in np.linspace(0, 1, 16): p = b_ - d_ * (.028 + .125 * t); h_ = ARV.ray_cast(Vector(p + ext * .15), Vector(-ext)); L.append(np.array(h_[0]) + ext * (.0085 + .012 * t))
    petala(np.array(L), np.cross(d_, ext), .058, Wf, concavo=.45, ponta=1.7, cheia=.5, debrum=.0022, base=.35); esfera(L[1] + ext * .003, .0090, 'gema', Wf)

# ================================================================ DIADEMA
PECA = 'diadema'; XH, FH = __import__('an_chapeu').sem_rabo(O['Anahi_Cabelo'])[1:]; AH = BVHTree.FromPolygons(XH.tolist(), FH.tolist()); Wk = rijo(1, Head=1.)
def cab(az, alto, d=.004): a = math.radians(az); r_ = np.array([math.sin(a), -math.cos(a), 0]); q = np.array([0, -.012, alto]); h_ = AH.ray_cast(Vector(q + r_ * .3), Vector(-r_)); return np.array(h_[0]) + r_ * d, r_
alt = lambda az: 1.592 + .024 * (1 - math.cos(math.radians(az))) - .012 * math.exp(-(az / 14) ** 2)
tubo(reamostra(np.array([cab(az, alt(az), .0055 - .0060 * float(ss(100, 130, abs(az))))[0] for az in range(-180, 180, 5)]), True, .006, 5), .0040, 'ouro', True, 8, Wk); tubo(reamostra(np.array([cab(az, alt(az) + .014 * math.cos(math.radians(az * .9)), .0045)[0] for az in range(-100, 101, 5)]), False, .006, 4), .0024, W=Wk)
esfera(cab(0, alt(0), .011)[0] + [0, 0, -.006], .0100, 'gema', Wk, (.8, .55, 1.35), 16, 10)
for s in (-1, 1):
    for az, sobe, comp, lg in ((58, .045, .115, .036), (72, .015, .130, .036), (86, -.020, .115, .032)):
        p, r_ = cab(s * az, alt(az), .006); tr = np.array([s * .30, .85, 0]); petala(bezier([p, p + r_ * .018 + tr * comp * .3 + [0, 0, sobe * .4], p + r_ * .024 + tr * comp * .7 + [0, 0, sobe], p + r_ * .020 + tr * comp + [0, 0, sobe * 2.0]], 16), (0, -.2, 1), lg, Wk, concavo=.15, ponta=1.6, cheia=.45, debrum=.0018, m=9)
p, r_ = cab(56, alt(56) + .004, .012); flor(p, r_ + [0, 0, .15], (0, .25, 1), .036, Wk); esfera(cab(-56, alt(56), .010)[0], .0085, 'gema', Wk)

# ================================================================ junta, normaliza a textura e grava
zv = None; uz = np.empty(len(me.loops) * 2); me.uv_layers['UV2'].data.foreach_get('uv', uz); lv = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', lv); Z = np.zeros(n, int); Z[lv] = np.floor(uz[0::2] * 256).astype(int); ZN = json.load(open(A.RAIZ + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/anahi_rig.json', encoding='utf-8'))['zonas']
Eo = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)
import base64, zlib
def mascara(cob):
    LADO = 4096; aberto = ~cob; d = U.dist_geo(P, E, np.nonzero(aberto)[0], .03); fundo = (~np.isfinite(d) | (d > .011))[ju]; cobre = [nm for i, nm in enumerate(ZN) if (Z == i).any() and fundo[Z == i].all()]; apaga = np.zeros((LADO, LADO), bool); acende = apaga.copy()
    for dx, dy in ((0, 0), (1e-5, 0), (-1e-5, 0), (0, 1e-5), (0, -1e-5)): q = np.clip(((uv + [dx, dy]) * LADO).astype(int), 0, LADO - 1); ok = fundo[lv]; acende[q[ok, 1], q[ok, 0]] = True; apaga[q[~ok, 1], q[~ok, 0]] = True
    print('[cor]    cobre %d zonas e %d de %d pontos da pele' % (len(cobre), fundo.sum(), n)); return dict(cobre=cobre, mascara_lado=LADO, mascara=base64.b64encode(zlib.compress(np.packbits((acende & ~apaga).ravel(), bitorder='little').tobytes(), 9)).decode())
def empacota(ps, y0):
    """as ilhas de textura das partes justas, cada uma no seu retângulo, em prateleiras; a escala é a maior que cabe"""
    ilhas = []
    for p in ps:
        k = np.round(p['UV'].reshape(-1, 2) * 2e5).astype(np.int64); _, inv = np.unique(np.c_[k, p['F'].reshape(-1)], axis=0, return_inverse=True); f = inv.reshape(-1, 3); pai = np.arange(f.max() + 1)
        while True:                                      # menor rótulo da vizinhança até parar de mudar
            m = pai[f].min(1); novo = pai.copy(); [np.minimum.at(novo, f[:, j], m) for j in range(3)]; novo = novo[novo]
            if (novo == pai).all(): break
            pai = novo
        rot = pai[f[:, 0]]; [ilhas.append((p, rot == q)) for q in np.unique(rot)]
    cx = [];
    for p, q in ilhas: u = p['UV'][q].reshape(-1, 2); lo = u.min(0); hi = u.max(0); cx.append((lo, hi - lo))
    tam = np.array([c[1] for c in cx]); vira = tam[:, 1] > tam[:, 0]; tam[vira] = tam[vira][:, ::-1]; ordem = np.argsort(-tam[:, 1]); folga_ = .005
    def cabe(e):
        x = 0.; y = 0.; alto_ = 0.; pos = np.zeros((len(cx), 2))
        for i in ordem:
            w, h_ = tam[i] * e + folga_
            if w > .738: return None
            if x + w > .738: x = 0.; y += alto_; alto_ = 0.
            pos[i] = x, y; x += w; alto_ = max(alto_, h_)
        return pos if y + alto_ <= 1. - y0 - .004 else None
    a, b = .05, 12.
    for _ in range(30): m = (a + b) / 2; a, b = (m, b) if cabe(m) is not None else (a, m)
    pos = cabe(a)
    for i, (p, q) in enumerate(ilhas): u = p['UV'][q] - cx[i][0]; u = u[..., ::-1] if vira[i] else u; p['UV'][q] = u * a + pos[i] + [.260, y0]
    print('[cor]    %d ilhas de textura, escala %.2f' % (len(ilhas), a))
MASC = {}
for peca in ('peitoral', 'calca', 'botas', 'luvas', 'diadema'):
    ps = [p for p in PARTES if p['peca'] == peca]; q = [p['UV'].reshape(-1, 2) for p in ps if p['tag'] and p['UV'].min() > -5]
    if q: empacota([p for p in ps if p['tag'] and p['UV'].min() > -5], .20 if peca == 'botas' else .004)
    ini = 0; r = {k: [] for k in ('X', 'F', 'UV', 'W', 'N', 'alfa', 'pos', 'tag', 'alto')}; tags = []
    for p in ps:
        if p['tag']: p['UV'] = p['UV'] + 10 if p['UV'].min() < -5 else p['UV']
        if p['tag'] not in tags: tags.append(p['tag'])
        r['F'].append(p['F'] + ini); ini += len(p['X']); r['tag'].append(np.full(len(p['F']), tags.index(p['tag']))); r['alto'].append(np.full(len(p['F']), p['alto'])); [r[k].append(p[k]) for k in ('X', 'UV', 'W', 'N', 'alfa', 'pos')]
    r = {k: np.concatenate(v) for k, v in r.items()}; W = r['W']; W[W < .004] = 0
    k4 = np.sort(W, 1)[:, -4][:, None]; W = np.where(W >= k4, W, 0); W /= W.sum(1, keepdims=True); r['W'] = W
    np.savez(SAI + '/%s.npz' % peca, ossos=np.array(OSSOS), tags=np.array(tags), **r); print('[cor] %s: %d pontos, %d faces, até %d ossos (%.0f s)' % (peca, len(r['X']), len(r['F']), (W > 0).sum(1).max(), time.time() - t0), flush=True)
    if peca in COBERTO: MASC[peca] = mascara(COBERTO[peca])
json.dump(MASC, open(SAI + '/mascaras.json', 'w')); json.dump(dict(colunas=COL, nos=NO.tolist(), quantos=len(NOS)), open(SAI + '/saia.json', 'w')); np.savez(SAI + '/pele.npz', P=X[F].astype(np.float32), UV=UVF.astype(np.float32), MI=MI)
