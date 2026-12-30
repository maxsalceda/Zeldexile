"""an_chapeu: o cabelo da Anahí debaixo de um chapéu. O que cabe na copa se recolhe para dentro dela; o rabo de cavalo (a53_rabo.py) perde o arco de cima e
sai por baixo da aba, atrás. No jogo a peça é uma versão do cabelo (versao_de 'cabelo', com o chapéu), e `prende` diz que parte do rabo, a partir do
elástico, o chapéu segura: ali o HairSim não balança. Serve também para um cabelo sem rabo, que não perde nada e não prende nada."""
import kaya_util as U
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)
CEN = np.array([0, -.008, 1.560])          # de onde se mede a copa
def rabo(o):
    """quais vértices do cabelo são do rabo de cavalo (nenhum, no cabelo solto)"""
    W, g = U.matriz_pesos(o); j = [i for i, n in enumerate(g) if n.startswith('CabeloRabo')]; return W[:, j].sum(1) > .02 if j else np.zeros(len(W), bool)
def sem_rabo(o):
    """pontos e triângulos do cabelo sem o rabo: para medir a cabeça ou assentar uma peça nela"""
    X, F, r = U.co(o), U.tris(o)[0], rabo(o); return X[~r], X, F[~r[F].all(1)]
def normal(X, F): N = np.zeros_like(X); f = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); [np.add.at(N, F[:, j], f) for j in range(3)]; return unit(N)
def le(o):
    me = o.data; nl = len(me.loops); lv = np.zeros(nl, int); me.loops.foreach_get('vertex_index', lv); uv = np.zeros(nl * 2); me.uv_layers['UVMap'].data.foreach_get('uv', uv); me.calc_normals_split(); q = np.zeros(nl * 3); me.loops.foreach_get('normal', q); X = U.co(o); N = np.zeros_like(X); N[lv] = q.reshape(-1, 3); ca = me.color_attributes[0]; ponto = ca.domain == 'POINT'
    c = np.zeros((len(X) if ponto else nl) * 4); ca.data.foreach_get('color', c); cor = np.ones((len(X), 4)); cor[np.arange(len(X)) if ponto else lv] = c.reshape(-1, 4); W, g = U.matriz_pesos(o); assert nl == 3 * len(me.polygons)
    return dict(X=X, F=lv.reshape(-1, 3), UV=uv.reshape(-1, 3, 2), N=unit(N), cor=cor, W=W.astype(float), ossos=np.array(g), rabo=rabo(o))
def guarda(c, HX, HF, pele, juntas, folga=.0055):
    """c: o cabelo de le(); HX, HF: o chapéu no lugar; pele: BVH do rosto; juntas: os pontos do meio do rabo, do elástico à ponta. Devolve o cabelo assentado e `prende`"""
    X, F, r = c['X'], c['F'], c['rabo']; hat = BVHTree.FromPolygons(HX.tolist(), HF.tolist()); v = X - CEN; rr = np.linalg.norm(v, axis=1); u = v / rr[:, None]; nr = rr.copy(); q = 0
    for i in np.nonzero((X[:, 2] > 1.545) & ~r)[0]:
        h = hat.ray_cast(Vector(CEN), Vector(u[i]), .30); s = pele.ray_cast(Vector(CEN), Vector(u[i]), .30)
        if h[0] is None or h[3] > rr[i] + .005: continue
        nr[i] = max(h[3] - folga, (s[3] if s[0] else 0) + .0012); q += 1
    dl = (np.minimum(nr, rr) - rr)[:, None] * u; E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); m = len(X); g = np.maximum(np.bincount(E.ravel(), minlength=m), 1)[:, None]; mex = np.linalg.norm(dl, axis=1) > 1e-6
    for _ in range(10): md = np.stack([np.bincount(E[:, 0], dl[E[:, 1], a], m) + np.bincount(E[:, 1], dl[E[:, 0], a], m) for a in range(3)], 1) / g; dl = np.where(mex[:, None], dl, md)
    dl[r] = 0; Y = X + dl; fica = np.ones(len(F), bool); prende = 0.
    if r.any():
        baixo = lambda x, y: (lambda h: h[0][2] if h[0] else np.nan)(hat.ray_cast(Vector((x, y, 1.56)), Vector((0, 0, 1)), .6)); perfil = [(y, baixo(0, y)) for y in np.arange(.05, .30, .003)]; dentro = next(y for y, z in perfil if z < 1.67) + .006      # onde a copa acaba e a aba começa
        aba = np.full(len(X), np.nan); fora_ = [y for y, z in perfil if y > dentro and np.isnan(z)]; borda = fora_[0] if fora_ else 9.; z0 = baixo(0, min(dentro + .03, borda - .012)); beirada = r & (np.abs(X[:, 2] - z0) < .012) & (X[:, 1] > .06)
        if X[beirada, 1].max() > borda - .006:
            # a aba é curta e o rabo passaria por fora dela: junta-se rente à nuca, como amarrado sob o chapéu, e abre dali até 17 cm abaixo
            alt = np.arange(z0 - .18, z0 + .02, .006); nuca = np.array([X[~r & (np.abs(X[:, 0]) < .04) & (np.abs(X[:, 2] - max(a, 1.50)) < .010), 1].max() for a in alt]); faixa = [X[r & (np.abs(X[:, 2] - a) < .010) & (X[:, 1] > .06)] for a in alt]; meio_ = np.array([q_[:, :2].mean(0) for q_ in faixa]); meia = np.array([np.quantile(np.abs(q_[:, 1] - q_[:, 1].mean()), .97) for q_ in faixa])
            z_ = np.clip(X[r, 2], alt[0], z0); k = np.clip((X[r, 2] - (z0 - .17)) / .15, 0, 1); k = k * k * (3 - 2 * k); ap = 1 - .60 * k; cy = np.interp(z_, alt, meio_[:, 1]); cx = np.interp(z_, alt, meio_[:, 0]); quer = np.minimum(cy, np.interp(z_, alt, nuca) + np.interp(z_, alt, meia) * ap + .002); quer = np.minimum(quer, borda - .016 - np.interp(z_, alt, meia) * ap)          # o que sobra entra no cabelo da nuca
            Y[r, 0] = X[r, 0] * (1 - k) + k * (cx * .3) + (X[r, 0] - cx) * (ap - 1 + k); Y[r, 1] = cy + (quer - cy) * k + (X[r, 1] - cy) * ap; Y[r, 1] = np.minimum(Y[r, 1], borda - .012 + 3 * (1 - k)); print('[chapeu] aba curta (até %.3f): o rabo se junta na nuca, até %.0f mm para a frente' % (borda, 1e3 * (X[r, 1] - Y[r, 1])[np.abs(X[r, 2] - z0) < .012].max()))
        aba[r] = [baixo(x, min(max(y, dentro), borda - .004)) for x, y in Y[r][:, :2]]; aba = np.where(np.isnan(aba), np.nanmedian(aba), aba); acima = r & (X[:, 2] > aba - .0012); fica = ~acima[F].any(1)
        # a borda do corte se encosta por baixo na aba, para não haver fresta
        beira = np.zeros(len(X), bool); beira[F[fica].ravel()] = True; perto = r & beira & (X[:, 2] > aba - .012); Y[perto, 2] += (aba - .0012 - X[:, 2])[perto] * np.clip((X[:, 2] - aba + .012) / .010, 0, 1)[perto]
        s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(juntas, axis=0), axis=1))]; s /= s[-1]; f = np.linspace(0, 1, 400); P = np.stack([np.interp(f, s, juntas[:, a]) for a in range(3)], 1); topo = f[np.argmax(P[:, 2])]; z = z0; prende = float(f[np.nonzero((f > topo) & (P[:, 2] < z - (.09 if beirada.any() and X[beirada, 1].max() > borda - .006 else .035)))[0][0]])
        print('[chapeu] aba a %.3f; saem %d de %d triângulos do rabo; o chapéu segura %.0f%% dele' % (z, (~fica).sum(), r[F].all(1).sum(), prende * 100))
    N0, N1 = normal(X, F), normal(Y, F); b = np.cross(N0, N1); k = np.clip((N0 * N1).sum(1), -.98, 1)[:, None]; N = unit(c['N'] * k + np.cross(b, c['N']) + b * ((b * c['N']).sum(1)[:, None] / (1 + k)))
    usa = np.unique(F[fica]); novo = np.full(len(X), -1); novo[usa] = np.arange(len(usa)); print('[chapeu] %d pontos recolhidos, até %.1f mm' % (q, 1000 * np.linalg.norm(dl, axis=1).max()))
    return dict(X=Y[usa], F=novo[F[fica]], UVL=c["UV"][fica], N=N[usa], cor=c['cor'][usa], W=c['W'][usa], ossos=c['ossos'], mat=np.zeros(int(fica.sum()), int), inteiro=Y), prende
def meio_do_rabo(arm):
    """os pontos do meio do rabo, do elástico à ponta: a média dos ossos CabeloRabo*; vazio no cabelo solto"""
    L = {}; [L.setdefault(b.name.rsplit('_', 1)[0], {}).__setitem__(int(b.name.rsplit('_', 1)[1]), b) for b in arm.data.bones if b.name.startswith('CabeloRabo')]
    return np.mean([[np.array(k[i].head_local) for i in sorted(k)] + [np.array(k[max(k)].tail_local)] for k in L.values()], 0) if L else np.zeros((0, 3))
