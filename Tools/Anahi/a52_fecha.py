"""a52: o cabelo do Meshy limpo: sem as mechas coladas à camisa (a53 as refaz), com a borda lisa, fechado por dentro e com menos triângulos. Sai a52.npz e a52.blend."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, bpy, time
import numpy as np
t0 = time.time(); ALVO = 50000
def diz(*a): print('[a52]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
def comp(F, n):
    r = np.arange(n); E = np.concatenate([F[:, [0, 1]], F[:, [1, 2]]])
    while True:
        a, b = r[E[:, 0]], r[E[:, 1]]; lo = np.minimum(a, b); nr = r.copy(); np.minimum.at(nr, a, lo); np.minimum.at(nr, b, lo); np.minimum.at(nr, E[:, 0], lo); np.minimum.at(nr, E[:, 1], lo)
        for _ in range(4): nr = nr[nr]
        if (nr == r).all(): return r
        r = nr
def maiores(F, n, menos):
    r = comp(F, n)[F[:, 0]]; u, q = np.unique(r, return_counts=True); return F[np.isin(r, u[q >= menos])]
def meias(F): return np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
def abertas(F, n):
    H = meias(F); k = H[:, 0] * n + H[:, 1]; kr = H[:, 1] * n + H[:, 0]; return H[~np.isin(k, kr)]
def limpa(F, n):
    while True:
        B = abertas(F, n); g = np.bincount(B[:, 0], minlength=n); ruim = g > 1
        if not ruim.any(): return F
        F = F[~ruim[F].any(1)]
z = np.load(A.OUT + '/a51.npz'); X, F = z['X'], z['F']; n = len(X); C = X[F].mean(1); h, ax = C[:, 2], np.abs(C[:, 0])
xb = np.interp(h, [1.185, 1.205, 1.225, 1.250, 1.29, 1.37, 1.44, 1.47], [.195, .176, .162, .1495, .1385, .1235, .1245, .1290])
frente = (h < np.where(C[:, 1] < 0, 1.455 - 1.25 * C[:, 1], 1.455 - .9 * C[:, 1])) & (C[:, 1] < np.interp(h, [1.38, 1.41, 1.455], [.03, .012, .02])) & ((C[:, 1] > -.068) | (h < 1.47)); fio = (h > 1.185) & (h < 1.47) & (ax > xb) & (C[:, 1] > -.02)
F = limpa(maiores(F[~(frente | fio)], n, 3000), n); F = maiores(F, n, 3000); diz('faces depois do corte', len(F))
# borda lisa: a volta inteira, com os vizinhos atrás
def lacos(F):
    B = abertas(F, n); nx = dict(zip(B[:, 0].tolist(), B[:, 1].tolist())); vis = set(); L = []
    for s in nx:
        if s in vis: continue
        l = [s]; vis.add(s); q = nx[s]
        while q != s: l.append(q); vis.add(q); q = nx[q]
        L.append(np.array(l))
    return L
L = lacos(F); diz('laços', [len(l) for l in L])
pequeno = [l for l in L if len(l) < 5]
E = np.unique(np.sort(meias(F), 1), axis=0); gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]
def lap(Y): return np.stack([np.bincount(E[:, 0], Y[E[:, 1], a], n) + np.bincount(E[:, 1], Y[E[:, 0], a], n) for a in range(3)], 1) / gr
usa = np.zeros(n, bool); usa[F] = True; X0 = X.copy()
for l in L:
    if len(l) < 12: continue
    P = X[l]; 
    for _ in range(12): P = .5 * P + .25 * (np.roll(P, 1, 0) + np.roll(P, -1, 0))
    X[l] = P
naB = np.zeros(n, bool); naB[np.concatenate(L)] = True; w = naB.astype(float)
for _ in range(8): w = np.maximum(w, .85 * (np.bincount(E[:, 0], w[E[:, 1]], n) + np.bincount(E[:, 1], w[E[:, 0]], n)) / gr[:, 0]); w[naB] = 1
for _ in range(25): X = np.where((usa & ~naB)[:, None], X + (.6 * w)[:, None] * (lap(X) - X), X)
# o grão da escultura: um Taubin curto em tudo
for _ in range(4):
    for f in (.5, -.52): X = np.where((usa & ~naB)[:, None], X + f * (lap(X) - X), X)
# fecha: disco harmônico em cada laço
XX, FF = [X], [F]; topo = n
for l in L:
    m = len(l); K = int(np.clip(m / 7, 1, 16)); cont = [max(3, int(round(m * (1 - k / K)))) if k < K else 1 for k in range(K + 1)]; cont[0] = m; ids = [l.astype(np.int64)]
    for k in range(1, K + 1): ids.append(np.arange(topo, topo + cont[k])); topo += cont[k]
    tr = []
    for k in range(K):
        a, b = ids[k], ids[k + 1]; na, nb = len(a), len(b)
        if nb == 1: tr += [(a[i], b[0], a[(i + 1) % na]) for i in range(na)]; continue
        i = j = 0
        while i < na or j < nb:
            if j >= nb or (i < na and (i + 1) / na <= (j + 1) / nb): tr.append((a[i % na], b[j % nb], a[(i + 1) % na])); i += 1
            else: tr.append((a[i % na], b[j % nb], b[(j + 1) % nb])); j += 1
    tr = np.array(tr); viz = np.unique(np.sort(meias(tr), 1), axis=0); tod = np.concatenate(ids); pos = {v: i for i, v in enumerate(tod.tolist())}; N = len(tod); A_ = np.zeros((N, N)); e = np.array([[pos[a], pos[b]] for a, b in viz.tolist()]); A_[e[:, 0], e[:, 1]] = -1; A_[e[:, 1], e[:, 0]] = -1; A_[np.arange(N), np.arange(N)] = -A_.sum(1)
    S = np.linalg.solve(A_[m:, m:], -A_[m:, :m] @ X[l]); XX.append(S); FF.append(tr)
X = np.vstack(XX); F = np.concatenate(FF); n = len(X); assert len(abertas(F, n)) == 0, len(abertas(F, n)); V = np.einsum('ij,ij->', X[F[:, 0]], np.cross(X[F[:, 1]], X[F[:, 2]])) / 6; diz('fechado: volume %.2f litros, %d triângulos' % (V * 1000, len(F)))
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a40.blend'); ids, inv = np.unique(F, return_inverse=True); me = bpy.data.meshes.new('Cabelo'); me.from_pydata(X[ids].tolist(), [], inv.reshape(-1, 3).tolist()); o = bpy.data.objects.new('Cabelo', me); bpy.context.scene.collection.objects.link(o)
bpy.context.view_layer.objects.active = o; md = o.modifiers.new('d', 'DECIMATE'); md.ratio = ALVO / len(F); bpy.ops.object.modifier_apply(modifier='d'); X = U.co(o); F = U.tris(o)[0]; diz('decimado', len(X), len(F), 'abertas', len(abertas(F, len(X)))); me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool))
np.savez(A.OUT + '/a52.npz', X=X, F=F); bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a52.blend', compress=True); diz('pronto')
