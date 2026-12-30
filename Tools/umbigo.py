"""O umbigo do Kaya e da Anahí: a cavidade na malha e a pintura dela, com as mesmas medidas.

  esculpe(corpo, 'kaya')          no Blender, na hora de exportar (k53_exporta.py e a60_exporta.py)
  pinta(img, afim(...), 'kaya')   com numpy, na textura do corpo (k51g_pinta_corpo.py e a35_pinta.py)

A malha do corpo tem arestas de 5 mm, grandes demais para uma cavidade de 2 cm: ela é refinada só ali e só no que vai para o
jogo. Ali o mapa da textura também é endireitado: no corpo da Anahí ele vinha amassado, e a pintura saía aos pedaços. O .blend
continua com a malha de sempre, da qual dependem as roupas, as zonas e os números medidos por vértice. Quem mudar MEDIDAS refaz
a pintura e a exportação dos dois.
"""
import numpy as np

# z do centro (m); meia largura, meia altura e fundo (mm); força da pintura
MEDIDAS = {'kaya': dict(z=1.073, a=8.0, b=10.5, fundo=7.0, forca=1.0), 'anahi': dict(z=1.040, a=6.5, b=9.5, fundo=6.0, forca=0.72)}
TOM = np.array([0.885, 0.770, 0.725]); TRACO = np.array([0.640, 0.440, 0.390])


def sobe(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def altura(u, v, m):
    """Relevo em mm (para fora +) a u e v mm do centro: parede de cima íngreme com uma prega, a de baixo deitada."""
    q = np.hypot(u / m['a'], v / m['b'])
    dentro = np.hypot(u / m['a'], (v - 0.28 * m['b'] * np.clip(1 - q, 0, 1)) / m['b'])
    cima = sobe(-0.4, 0.9, v / m['b'])
    return -m['fundo'] * (1 - sobe(0.10, 1.05, dentro)) + (0.25 + 0.75 * cima) * np.exp(-((q - 1.18) / 0.24) ** 2)


def afim(X, uv, quem):
    """Mapa reto de (x, z) em mm do centro para a textura (0..1), ajustado aos vértices do lugar: X (n, 3) em metros, uv (n, 2)."""
    m = MEDIDAS[quem]; u, v = X[:, 0] * 1000, (X[:, 2] - m['z']) * 1000
    k = (np.hypot(u / m['a'], v / m['b']) < 2.0) & (X[:, 1] < 0)
    d = np.unique(np.round(np.c_[u[k], v[k], uv[k] * 2048], 2), axis=0)          # cada vértice uma vez, venha de onde vier
    A = np.linalg.lstsq(np.c_[d[:, :2], np.ones(len(d))], d[:, 2:] / 2048, rcond=None)[0]
    print('[umbigo] %s: mapa por %d pontos, %s texels por mm, centro em %s' % (quem, len(d), np.round(np.linalg.svd(A[:2] * 2048)[1], 2), np.round(A[2] * 2048, 1)))
    return A


def pinta(img, A, quem, fino=4):
    """Pinta o umbigo na textura img (T, T, 3; linha 0 em cima) pelo mapa A, com fino x fino amostras por texel."""
    m = MEDIDAS[quem]; T = len(img); cx, cy = A[2, 0] * T, (1 - A[2, 1]) * T; r = 48
    x0, y0 = int(cx) - r, int(cy) - r; s = (np.arange(2 * r * fino) + 0.5) / fino
    p = np.stack(np.meshgrid((x0 + s) / T, 1 - (y0 + s) / T), 2) - A[2]; uv = p @ np.linalg.inv(A[:2]); u, v = uv[..., 0], uv[..., 1]
    a, b, f = m['a'], m['b'], m['forca']; q = np.hypot(u / a, v / b); k = np.ones(q.shape + (3,))
    def mult(tinta, peso): k[...] *= 1 - (1 - tinta) * (peso * f)[..., None]
    mult(TOM, 0.75 * (1 - sobe(0.60, 1.45, q)))                                                        # a cavidade, mais quente
    fundo = 1 - sobe(0.70, 1.20, np.hypot(u / (0.46 * a), (v - 0.26 * b) / (0.62 * b)))                 # o fundo, encostado na prega
    prega = (1 - sobe(0.35, 1.0, np.abs(q - 0.90) * a / 1.3)) * sobe(0.10, 0.80, v / b)
    mult(TRACO, np.maximum(0.90 * fundo, 0.75 * prega))
    luz = np.exp(-((q - 1.12) / 0.16) ** 2) * sobe(0.25, 0.85, -v / b); k += (0.05 * luz * f)[..., None]     # a beira de baixo
    k = k.reshape(2 * r, fino, 2 * r, fino, 3).mean((1, 3)); sai = img.astype(float).copy(); sai[y0:y0 + 2 * r, x0:x0 + 2 * r] *= k
    return np.clip(sai, 0, 255)


def esculpe(o, quem, cor_do_contorno=None):
    """Refina a malha em volta do umbigo e a afunda. Preserva UVs, pesos, zonas e as normais de fora da cavidade."""
    import bmesh
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    m = MEDIDAS[quem]; me = o.data; assert not me.shape_keys and np.allclose(np.array(o.matrix_world), np.eye(4), atol=1e-6)
    n0 = len(me.vertices); X = np.zeros(n0 * 3); me.vertices.foreach_get('co', X); X = X.reshape(-1, 3)
    me.calc_normals_split(); lv = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', lv)
    nl = np.zeros(len(lv) * 3); me.loops.foreach_get('normal', nl); nl = nl.reshape(-1, 3)
    N = np.zeros((n0, 3)); np.add.at(N, lv, nl); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
    print('[umbigo] normais: a que mais varia num vértice, %.1f graus' % np.degrees(np.arccos(np.clip((N[lv] * nl).sum(1), -1, 1))).max())
    me.calc_loop_triangles(); T = [tuple(t.vertices) for t in me.loop_triangles]
    antes = BVHTree.FromPolygons([Vector(p) for p in X], T)
    camadas = {u.name: u for u in me.uv_layers}
    uv0 = np.zeros(len(lv) * 2); camadas['UVMap'].data.foreach_get('uv', uv0); A = afim(X[lv], uv0.reshape(-1, 2), quem)
    uv2 = np.zeros(len(lv) * 2); camadas['UV2'].data.foreach_get('uv', uv2); zona = np.zeros(n0); zona[lv] = uv2[0::2]
    d = np.hypot(X[:, 0] * 1000 / m['a'], (X[:, 2] - m['z']) * 1000 / m['b']); perto = (d < 2.5) & (X[:, 1] < 0)

    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
    faces = [f for f in bm.faces if any(perto[v.index] for v in f.verts)]; ar = {e for f in faces for e in f.edges}
    bmesh.ops.subdivide_edges(bm, edges=list(ar), cuts=3, use_grid_fill=True)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bm.to_mesh(me); bm.free(); me.update()

    n = len(me.vertices); P = np.zeros(n * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3)
    assert np.abs(P[:n0] - X).max() < 1e-7, 'a ordem dos vértices antigos mudou'
    Nn = np.vstack([N, np.zeros((n - n0, 3))]); Zn = np.concatenate([zona, np.zeros(n - n0)])
    for i in range(n0, n):                                         # cada vértice novo está sobre uma face antiga
        _, _, f, _ = antes.find_nearest(Vector(P[i])); t = T[f]; q = X[list(t)]
        w = np.linalg.lstsq(np.vstack([q.T, np.ones(3)]), np.append(P[i], 1), rcond=None)[0]
        Nn[i] = w @ N[list(t)]; Zn[i] = zona[t[int(np.argmax(w))]]
    Nn /= np.linalg.norm(Nn, axis=1, keepdims=True)
    # afunda pela normal média do lugar, para as paredes não se cruzarem
    c = (d < 1.0) & (X[:, 1] < 0); eixo = N[c].mean(0); eixo /= np.linalg.norm(eixo)
    u, v = P[:, 0] * 1000, (P[:, 2] - m['z']) * 1000; alvo = (np.hypot(u / m['a'], v / m['b']) < 2.0) & (P[:, 1] < 0)
    u, v = u[alvo], v[alvo]; h = altura(u, v, m); e = 0.05
    P[alvo] += eixo * h[:, None] / 1000
    gu, gv = (altura(u + e, v, m) - altura(u - e, v, m)) / (2 * e), (altura(u, v + e, m) - altura(u, v - e, m)) / (2 * e)
    Nn[alvo] -= np.stack([gu, np.zeros(len(gu)), gv], 1); Nn /= np.linalg.norm(Nn, axis=1, keepdims=True)
    me.vertices.foreach_set('co', P.ravel()); me.update()

    lv = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', lv)
    # o mapa da textura: reto na cavidade, voltando ao de antes em volta dela
    xz = np.stack([P[:, 0] * 1000, (P[:, 2] - m['z']) * 1000], 1); qv = np.hypot(xz[:, 0] / m['a'], xz[:, 1] / m['b'])
    k = 1 - sobe(1.5, 2.3, qv); k[P[:, 1] >= 0] = 0; uv = np.zeros(len(lv) * 2); me.uv_layers['UVMap'].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
    uv += (np.c_[xz, np.ones(n)][lv] @ A - uv) * k[lv][:, None]; me.uv_layers['UVMap'].data.foreach_set('uv', uv.astype(np.float32).ravel())
    uv2 = np.full(len(lv) * 2, 0.5); uv2[0::2] = Zn[lv]
    me.uv_layers['UV2'].data.foreach_set('uv', uv2.astype(np.float32)); me.uv_layers.active = me.uv_layers['UVMap']
    # a casca do contorno se cortaria dentro da cavidade: ali ela afina, como na axila (k53)
    ca = me.color_attributes.get(cor_do_contorno) if cor_do_contorno else None
    if ca is not None:
        cor = np.zeros(n * 4, np.float32); ca.data.foreach_get('color', cor); cor = cor.reshape(-1, 4); k = np.nonzero(alvo)[0]
        cor[k, 3] = np.minimum(cor[k, 3], 1 - 0.72 * (1 - sobe(1.2, 1.9, np.hypot(u / m['a'], v / m['b'])))); ca.data.foreach_set('color', cor.ravel())
    me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool)); me.use_auto_smooth = True; me.auto_smooth_angle = np.pi
    me.normals_split_custom_set_from_vertices(Nn.tolist())
    print('[umbigo] %s: %d vértices novos, fundo %.1f mm, contorno %s' % (quem, n - n0, -h.min(), 'afinado' if ca is not None else 'sem cor por vértice'))
