"""a53r: leva o modelo do rabo de cavalo (Meshy, 4 partes, 2,1 milhões de triângulos) ao que o jogo usa e guarda em Art/Meshy/anahi_rabo/cabelo.npz.
Só se roda de novo se o modelo mudar (uns 2 min):  blender -b --factory-startup -P Tools/Anahi/a53_rabo_reduz.py -- <arquivo .glb>
Sai no espaço do modelo (1 = 1 unidade, frente = -Y): X, F, a parte de cada vértice (0 rabo, 1 casco, 2 franja, 3 elástico) e o fio, o relevo do modelo inteiro
naquele ponto (negativo no sulco entre dois fios, positivo na crista): é ele que desenha os fios no jogo, e a malha menor já não o teria."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, bpy, bmesh, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
t0 = time.time(); diz = lambda *a: print('[a53r]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
S, T = 7.7, np.array([0., .048, 1.183])                        # as mesmas medidas de a53_rabo.py: a cabeça dela tapa o que fica por dentro
MEIO, FIM = [320000, 170000, 220000, 9000], [170000, 80000, 120000, 4000]       # com 85 mil ao todo o relevo dos fios sumia e o cabelo parecia de massa
FOLGA = .0045                                                  # quanto do que está tapado fica em volta do que se vê: menos que isso e o corte aparece em dentes
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a40.blend'); O = bpy.data.objects; XR, FR = U.co(O['Anahi_Rosto']), U.tris(O['Anahi_Rosto'])[0]
ja = set(O); bpy.ops.import_scene.gltf(filepath=sys.argv[sys.argv.index('--') + 1]); ob = sorted((o for o in O if o not in ja and o.type == 'MESH'), key=lambda o: o.name); assert len(ob) == 4
def reduz(o, n):
    k = len(o.data.polygons)
    if k <= n: return
    bpy.context.view_layer.objects.active = o; m = o.modifiers.new('d', 'DECIMATE'); m.ratio = n / k; m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
def relevo(X, F):
    """quanto cada ponto está acima (+) ou abaixo (-) da vizinhança de uns 2 mm, em metros"""
    n = len(X); E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); g = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]
    lap = lambda Y: np.stack([np.bincount(E[:, 0], Y[E[:, 1], a], n) + np.bincount(E[:, 1], Y[E[:, 0], a], n) for a in range(Y.shape[1])], 1) / g
    N = np.zeros_like(X); f = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); [np.add.at(N, F[:, j], f) for j in range(3)]
    passo = np.linalg.norm(X[E[:, 0]] - X[E[:, 1]], axis=1).mean(); voltas = int(np.clip((.0020 / passo) ** 2, 8, 60)); Y = X
    for _ in range(voltas): Y = .4 * Y + .6 * lap(Y); N = .5 * N + .5 * lap(N)
    N /= np.maximum(np.linalg.norm(N, axis=1), 1e-15)[:, None]; r = ((X - Y) * N).sum(1); return .5 * r + .5 * lap(r[:, None])[:, 0], passo
fio = []
for o, n in zip(ob, MEIO):
    M = np.array(o.matrix_world); X = U.co(o) @ M[:3, :3].T + M[:3, 3]; r, passo = relevo(X * S, U.tris(o)[0]); kd = KDTree(len(X)); [kd.insert(p, i) for i, p in enumerate((X * 100).tolist())]; kd.balance(); fio.append((kd, r))
    diz(o.name, len(X), 'passo %.2f mm, relevo %s mm' % (passo * 1e3, (np.quantile(r, [.05, .25, .75, .95]) * 1e3).round(3).tolist()))
    o.parent = None; o.matrix_world = np.eye(4).tolist(); o.data.vertices.foreach_set('co', (X * 100).astype(np.float32).ravel()); o.data.update(); reduz(o, n)
# o que ninguém vê: o avesso do casco e da franja, encostado na cabeça
P, F, n = [XR], [FR], len(XR)
for o in ob: X = U.co(o) / 100 * S + T; P.append(X); F.append(U.tris(o)[0] + n); n += len(X)
tudo = BVHTree.FromPolygons(np.vstack(P).tolist(), np.vstack(F).tolist()); rng = np.random.default_rng(1); D = rng.normal(size=(40, 3)); D /= np.linalg.norm(D, axis=1)[:, None]
for o, x in zip(ob, P[1:]):
    f = U.tris(o)[0]; c = x[f].mean(1); nn = np.cross(x[f[:, 1]] - x[f[:, 0]], x[f[:, 2]] - x[f[:, 0]]); nn /= np.maximum(np.linalg.norm(nn, axis=1), 1e-15)[:, None]; ve = np.zeros(len(f), bool)
    for i in range(len(f)):
        p = Vector(c[i] + nn[i] * .0004)
        ve[i] = any(tudo.ray_cast(p, Vector(d if d @ nn[i] > 0 else -d), 2.)[0] is None for d in D)
    vv = np.zeros(len(x), bool); vv[f[ve]] = True; passo = np.linalg.norm(x[f[:, 0]] - x[f[:, 1]], axis=1).mean()
    for _ in range(int(np.ceil(FOLGA / passo))): vv[f[vv[f].any(1)]] = True
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not vv[v.index]], context='VERTS'); bm.to_mesh(o.data); bm.free(); diz(o.name, 'vistos %d de %d' % (len(o.data.polygons), len(f)))
P, F, Q, R, n = [], [], [], [], 0
for i, (o, k) in enumerate(zip(ob, FIM)):
    reduz(o, k); x = U.co(o); f = U.tris(o)[0]; kd, r = fio[i]; R.append(np.array([np.mean([r[j] for _, j, _ in kd.find_n(p, 3)]) for p in x.tolist()]))
    P.append(x / 100); F.append(f + n); Q.append(np.full(len(x), i)); n += len(x); diz(o.name, len(x), len(f))
np.savez_compressed(A.RAIZ + '/Art/Meshy/anahi_rabo/cabelo.npz', X=np.vstack(P).astype(np.float32), F=np.vstack(F).astype(np.int32), parte=np.concatenate(Q).astype(np.int8), fio=np.concatenate(R).astype(np.float32)); diz('pronto')
