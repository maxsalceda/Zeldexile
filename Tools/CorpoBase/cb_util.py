"""Corpo base: funções comuns. Os dois corpos (mulher e homem) nascem de Builds/anahi/anahi_ossos.blend e Builds/kaya/k53.blend, que daqui só são lidos."""
import ast, json, os, sys
RAIZ = 'D:/19 - Zeldexile'; OUT = RAIZ + '/Builds/corpobase'; JOGO = RAIZ + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned'
ANAHI = RAIZ + '/Builds/anahi/anahi_ossos.blend'; KAYA = RAIZ + '/Builds/kaya/k53.blend'; A30 = RAIZ + '/Builds/anahi/a30.npz'
sys.path[:0] = [RAIZ + '/Tools/Kaya', RAIZ + '/Tools/Anahi', RAIZ + '/Tools/CorpoBase']
import numpy as np
import kaya_util as U
os.makedirs(OUT, exist_ok=True)
ss = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(v, float) - a) / (b - a), 0, 1))
un = lambda p: [round(float(-p[0]), 5), round(float(p[2]), 5), round(float(-p[1]), 5)]                 # eixos do Unity
def rig_do_jogo(heroi): return json.load(open(JOGO + '/%s_rig.json' % heroi, encoding='utf-8'))
def loops(me): a = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', a); return a
def uv(me, camada): a = np.zeros(len(me.loops) * 2); me.uv_layers[camada].data.foreach_get('uv', a); return a.reshape(-1, 2)
def materiais(me): a = np.zeros(len(me.polygons), int); me.polygons.foreach_get('material_index', a); return a
def normais_de(o):
    """a normal com que cada ponto é desenhado (a gravada na malha)"""
    me = o.data; me.calc_normals_split(); a = np.empty(len(me.loops) * 3); me.loops.foreach_get('normal', a); N = np.zeros((len(me.vertices), 3)); np.add.at(N, loops(me), a.reshape(-1, 3)); return N / np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]
def normais(X, F): n = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); return np.stack([np.bincount(F.ravel(), np.repeat(n[:, j], 3), len(X)) for j in range(3)], 1)
def unit(N): return N / np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-12)
def arestas(F): E = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); return np.unique(E, axis=0)
def media(E, V, n): g = np.maximum(np.bincount(E.ravel(), minlength=n), 1); V = V.reshape(n, -1); return np.stack([np.bincount(E[:, 0], V[E[:, 1], j], n) + np.bincount(E[:, 1], V[E[:, 0], j], n) for j in range(V.shape[1])], 1) / g[:, None]
def voltas(F):
    """as beiradas abertas, cada uma na ordem em que se anda por ela"""
    D = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); tem = set(map(tuple, D.tolist())); prox = {a: b for a, b in tem if (b, a) not in tem}; L = []
    while prox:
        a, b = prox.popitem(); v = [a]
        while b != v[0]: v.append(b); b = prox.pop(b)
        L.append(v)
    return sorted(L, key=len, reverse=True)
def na_faixa(E, dentro):
    """os pontos marcados com os vizinhos deles, renumerados, e as arestas entre eles: alisar só ali"""
    e = E[dentro[E].any(1)]; v, q = np.unique(e, return_inverse=True); return v, q.reshape(-1, 2)
def malha(nome, X, F, UV, mats, mi, N, W, g, arm, cor=None):
    """UV: {camada: (cantos, 2)}; N por ponto; W com até 4 ossos por ponto"""
    import bpy
    me = bpy.data.meshes.new(nome); me.from_pydata(X.tolist(), [], F.tolist()); o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o)
    for k, v in UV.items(): me.uv_layers.new(name=k).data.foreach_set('uv', np.asarray(v, np.float32).ravel())
    me.uv_layers.active = me.uv_layers['UVMap']
    for m in mats: me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
    me.polygons.foreach_set('material_index', np.asarray(mi, np.int32)); me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); me.use_auto_smooth = True; me.auto_smooth_angle = np.pi; me.normals_split_custom_set_from_vertices(unit(N).tolist())
    c = np.ones((len(X), 4), np.float32) if cor is None else cor; me.color_attributes.new('Cor', 'FLOAT_COLOR', 'POINT').data.foreach_set('color', np.asarray(c, np.float32).ravel())
    poe_pesos(o, quatro(W), list(g)); o.parent = arm; o.modifiers.new('Armature', 'ARMATURE').object = arm; return o
def poe_pesos(o, W, g):
    import bmesh
    o.vertex_groups.clear(); usa = [j for j in range(len(g)) if W[:, j].any()]
    for j in usa: o.vertex_groups.new(name=g[j])
    W = W[:, usa]; bm = bmesh.new(); bm.from_mesh(o.data); dl = bm.verts.layers.deform.verify(); bm.verts.ensure_lookup_table(); i, j = np.nonzero(W); v = W[i, j]
    for a, b, w in zip(i.tolist(), j.tolist(), v.tolist()): bm.verts[a][dl][b] = w
    bpy_malha(bm, o)
def bpy_malha(bm, o):
    # to_mesh apagaria as normais gravadas: guarda e devolve
    N = normais_de(o); bm.to_mesh(o.data); bm.free(); o.data.normals_split_custom_set_from_vertices(N.tolist())
def quatro(W):
    W = np.asarray(W, float).copy(); W[W < 1e-4] = 0; i = np.nonzero((W > 0).sum(1) > 4)[0]
    if len(i): w = W[i]; k = np.argpartition(-w, 3, 1)[:, :4]; v = np.zeros_like(w); np.put_along_axis(v, k, np.take_along_axis(w, k, 1), 1); W[i] = v
    return W / W.sum(1)[:, None]
def cor_de(o):
    c = o.data.color_attributes; a = np.ones(len(o.data.vertices) * 4, np.float32)
    if len(c): assert c[0].domain == 'POINT'; c[0].data.foreach_get('color', a)
    return a.reshape(-1, 4)
def tabelas():
    """as tabelas de músculo de a58_ossos.py, sem rodar o resto dele"""
    t = ast.parse(open(RAIZ + '/Tools/Anahi/a58_ossos.py', encoding='utf-8').read()); d = {}; exec('import numpy as np\nV=np.array\ndef P(*p): return V(p,float)', d)
    for n in t.body:
        if isinstance(n, ast.Assign) and getattr(n.targets[0], 'id', '') in ('LADO', 'MEIO', 'GANHO'): exec(compile(ast.Module([n], []), 'a58', 'exec'), d)
    return d['LADO'], d['MEIO'], d['GANHO']
# ------------------------------------------------------------------------------------------------ a cabeça sem rosto
def sem_rosto(X, F, uvv, W, S, T):
    """X, F, uvv (por ponto) e W da pele do rosto da Anahí; S e T levam da medida do busto (a30) à dela. Tapa olhos e boca e estica a frente numa forma só."""
    B = voltas(F); assert len(B) == 4, [len(b) for b in B]; gola = min(B, key=lambda b: X[b, 2].mean()); X, uvv, W = X.copy(), uvv.copy(), W.copy(); u = (X - T) / S; nP = len(X); F = F.tolist()
    for b in B:
        if b is gola: continue
        n = len(b); cx, cu, cw, cb = [a[b].mean(0) for a in (X, uvv, W, u)]; antes = b
        for k in (.72, .45, .20):             # três voltas para dentro e o ponto do meio
            novo = list(range(len(X), len(X) + n)); X, uvv, W, u = [np.vstack([a, c + (a[b] - c) * k]) for a, c in ((X, cx), (uvv, cu), (W, cw), (u, cb))]
            for i in range(n): j = (i + 1) % n; F += [[antes[j], antes[i], novo[i]], [antes[j], novo[i], novo[j]]]
            antes = novo
        m = len(X); X, uvv, W, u = [np.vstack([a, c]) for a, c in ((X, cx), (uvv, cu), (W, cw), (u, cb))]
        for i in range(n): F.append([antes[(i + 1) % n], antes[i], m])
    F = np.array(F); E = arestas(F); n = len(X); assert len(voltas(F)) == 1
    # 1. os pontos de olhos, nariz e boca se espalham por igual na frente (a pálpebra vem dobrada para dentro)
    x, y, z = u.T; eli = lambda cx, cz, rx, rz: np.hypot((np.abs(x) - cx) / rx, (z - cz) / rz); traco = np.minimum(np.minimum(eli(.20, .285, .215, .175), eli(0, -.035, .215, .080)), eli(0, .18, .135, .25)); frente = y < .02
    solto = (traco < 1) & frente; solto[nP:] = True; D = solto[:, None]
    P = np.hstack([u, uvv])
    for _ in range(3000): P = np.where(D, media(E, P, n), P)
    # 2. a forma: raio em volta do eixo da cabeça, por uma folha fina que só conhece testa, maçãs, lados e queixo
    q = np.hypot(x / .43, (z - .135) / np.where(z > .135, .42, .345)); eixo = np.array([0, .10]); Nu = unit(normais(u, F)); ra = unit(np.stack([x, y - eixo[1], 0 * x], 1)); vira = (Nu * ra).sum(1); cil = lambda p: (np.stack([np.arctan2(p[:, 0], eixo[1] - p[:, 1]) * .42, p[:, 2]], 1), np.hypot(p[:, 0], p[:, 1] - eixo[1])); am = np.nonzero(frente & (traco > 1.02) & (q < 1.25) & (np.arange(n) < nP) & (vira > .62) & (z > -.190))[0]; am = am[np.argsort((np.arange(len(am)) * 7919) % len(am))][:900]
    C, R = cil(u[am]); k_ = lambda a, b: (lambda r: np.where(r > 0, r * r * np.log(np.maximum(r, 1e-12)), 0))(np.linalg.norm(a[:, None] - b[None], axis=2)); Q = np.c_[np.ones(len(C)), C]; w = np.linalg.solve(np.block([[k_(C, C) + 3e-4 * np.eye(len(C)), Q], [Q.T, np.zeros((3, 3))]]), np.r_[R, np.zeros(3)])
    mexe = np.nonzero((q < 1.02) & (P[:, 1] < .02) | solto)[0]; c, _ = cil(P[mexe]); r = k_(c, C) @ w[:len(C)] + np.c_[np.ones(len(c)), c] @ w[len(C):]; t = c[:, 0] / .42; novo = np.stack([np.sin(t) * r, eixo[1] - np.cos(t) * r, c[:, 1]], 1)
    peso = np.where(solto[mexe], 1., (1 - ss(.80, 1.0, q[mexe])) * ss(-.205, -.165, z[mexe]) * ss(.45, .75, vira[mexe]) * (1 - (z < -.10) * (np.abs(x) < .16) * (y > -.30))[mexe])[:, None]; P[mexe, :3] += (novo - P[mexe, :3]) * peso
    # (a garganta fica como está)
    # 3. a emenda entre o que mudou e o que ficou se acomoda
    m = np.zeros(n); m[mexe] = peso[:, 0] > .01
    for _ in range(3): m = np.maximum(m, (media(E, m, n)[:, 0] > 0) * (np.arange(n) < nP) * frente * 1.)
    for _ in range(30): P[:, :3] += (.5 * m)[:, None] * (media(E, P[:, :3], n) - P[:, :3])
    print('[cb] frente do rosto: %d pontos refeitos de %d amostras' % (len(mexe), len(am))); X, uvv = P[:, :3] * S + T, P[:, 3:]
    return X, F, uvv, W, gola
def costura(alto, baixo, Xa, Xb):
    """triângulos entre duas voltas fechadas na mesma direção: anda sempre pela que dá a aresta mais curta"""
    a = np.array(alto); b = np.array(baixo); i0 = int(np.argmin(np.linalg.norm(Xb[b] - Xa[a[0]], axis=1))); b = np.roll(b, -i0); i = j = 0; T = []; na, nb = len(a), len(b)
    while i < na or j < nb:
        pa, pb = Xa[a[i % na]], Xb[b[j % nb]]; da = np.linalg.norm(Xa[a[(i + 1) % na]] - pb) if i < na else 9; db = np.linalg.norm(Xb[b[(j + 1) % nb]] - pa) if j < nb else 9
        if da <= db: T.append((('a', a[i % na]), ('b', b[j % nb]), ('a', a[(i + 1) % na]))); i += 1
        else: T.append((('a', a[i % na]), ('b', b[j % nb]), ('b', b[(j + 1) % nb]))); j += 1
    return T
# ------------------------------------------------------------------------------------------------ roupa de baixo
def peca_de_pele(X, F, N, W, f, folga=.0022):
    """o pedaço da pele em que f > 0 (f em metros até a barra), cortado certinho na barra e afastado da pele"""
    dentro = f > 0; T = []; novos = {}; Xs, Ns, Ws, fs = [X], [N], [W], [f]; m = [len(X)]
    def corte(a, b):
        k = (min(a, b), max(a, b))
        if k not in novos: a, b = k; t = f[a] / (f[a] - f[b]); novos[k] = m[0]; m[0] += 1; Xs.append((X[a] + (X[b] - X[a]) * t)[None]); Ns.append((N[a] + (N[b] - N[a]) * t)[None]); Ws.append((W[a] + (W[b] - W[a]) * t)[None]); fs.append(np.zeros(1))
        return novos[k]
    nd = dentro[F].sum(1); T += F[nd == 3].tolist()
    for t in F[(nd == 1) | (nd == 2)].tolist():
        while not (dentro[t[0]] and not dentro[t[2]]): t = t[1:] + t[:1]
        a, b, c = t
        if dentro[b]: p, q = corte(b, c), corte(c, a); T += [[a, b, p], [a, p, q]]
        else: T.append([a, corte(a, b), corte(c, a)])
    X, N, W, f = np.vstack(Xs), unit(np.vstack(Ns)), np.vstack(Ws), np.concatenate(fs); T = np.array(T)
    usa = np.unique(T); no = np.full(len(X), -1); no[usa] = np.arange(len(usa)); X, N, W, f, T = X[usa], N[usa], W[usa], f[usa], no[T]
    f = f.copy()
    # a barra é uma dobra: vira para dentro até encostar na pele
    n = len(X); Y = X + N * (folga * (.55 + .45 * ss(0, .012, f)))[:, None]; B = voltas(T); XX, NN, WW, ff = [Y], [N], [W], [f]; TT = [T]; k = n
    for b in B:
        q = len(b); lad = np.arange(k, k + q); XX.append(X[b] - N[b] * .0004); NN.append(N[b]); WW.append(W[b]); ff.append(np.zeros(q)); k += q; bb = np.array(b); r = np.roll(np.arange(q), -1)
        TT += [np.stack([bb[r], bb, lad], 1), np.stack([bb[r], lad, lad[r]], 1)]
    return np.vstack(XX), np.vstack(TT), np.vstack(NN), np.vstack(WW), np.concatenate(ff), [len(b) for b in B]
def reduz(objs, razao, sufixo, arm):
    """um nível de distância: cópias reduzidas das peças (juntas, para a emenda entre elas não abrir, e com os pontos da emenda parados: a cabeça de cada pessoa encosta neles em qualquer nível), com os pesos, as UV e as cores do ponto mais perto"""
    import bpy; from mathutils.kdtree import KDTree
    copias = []
    for i, o in enumerate(objs): q = o.copy(); q.data = o.data.copy(); bpy.context.scene.collection.objects.link(q); copias.append(q)
    ks = {}                                                                              # de que peça é cada face, pelo material
    j = copias[0]; bpy.ops.object.select_all(action='DESELECT'); [q.select_set(True) for q in copias]; bpy.context.view_layer.objects.active = j
    if len(copias) > 1: bpy.ops.object.join()
    import bmesh; bm = bmesh.new(); bm.from_mesh(j.data); bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6); bm.to_mesh(j.data); bm.free(); nomes = [m.name for m in j.data.materials]
    j.modifiers.clear(); n = len(j.data.polygons); mod = j.modifiers.new('reduz', 'DECIMATE'); mod.ratio = min(1, razao); mod.use_collapse_triangulate = True
    if len(objs) > 1:
        chave = lambda P: set(map(tuple, np.round(P * 2e5).astype(int).tolist())); fixo = set.intersection(*[chave(U.co(o).astype(float)) for o in objs]); Pj = np.round(U.co(j).astype(float) * 2e5).astype(int).tolist(); pr_ = [i for i, p in enumerate(Pj) if tuple(p) in fixo]; vg = j.vertex_groups.new(name='solto'); vg.add(list(range(len(Pj))), 1., 'REPLACE'); vg.add(pr_, 0., 'REPLACE'); mod.vertex_group = 'solto'; print('   emenda: %d pontos parados' % len(pr_))
    bpy.ops.object.select_all(action='DESELECT'); j.select_set(True); bpy.context.view_layer.objects.active = j; bpy.ops.object.modifier_apply(modifier=mod.name); Xd, Fd = U.co(j).astype(float), U.tris(j)[0]; mi = materiais(j.data); uvd = uv(j.data, 'UVMap'); Nd = unit(normais(Xd, Fd)); L = []
    for o in objs:
        meus = [m.name for m in o.data.materials]; f = np.nonzero(np.isin(mi, [nomes.index(m) for m in meus]))[0]; us, inv = np.unique(Fd[f], return_inverse=True); Xo = U.co(o).astype(float); kd = KDTree(len(Xo)); [kd.insert(p, i) for i, p in enumerate(Xo.tolist())]; kd.balance(); pr = np.array([kd.find(p)[1] for p in Xd[us].tolist()])
        Wo, go = U.matriz_pesos(o); no_ = normais_de(o)[pr]; UVs = dict(UVMap=uvd.reshape(-1, 3, 2)[f]); la = o.data.uv_layers
        if 'UV2' in la: zo = np.zeros(len(Xo)); zo[loops(o.data)] = uv(o.data, 'UV2')[:, 0]; UVs['UV2'] = np.stack([zo[pr][inv.ravel()], np.full(inv.size, .5)], 1)
        if 'UV3' in la: re_ = np.zeros((len(Xo), 2)); re_[loops(o.data)] = uv(o.data, 'UV3'); UVs['UV3'] = re_[pr][inv.ravel()]     # quanto a pele se recolhe sob a roupa
        n = malha(o.name + sufixo, Xd[us], inv.reshape(-1, 3), UVs, meus, [meus.index(nomes[m]) for m in mi[f]], np.where(((no_ * Nd[us]).sum(1) > .3)[:, None], no_ + Nd[us], Nd[us]), Wo[pr], go, arm, cor_de(o)[pr]); L.append(len(f))
    bpy.data.objects.remove(j); return L
