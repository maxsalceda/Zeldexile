"""Peças comuns às etapas de montagem do Kaya (rodam dentro do Blender 3.6).

Cada etapa é um script k10, k20... que abre o resultado da anterior em Builds/kaya, faz a sua parte,
salva um .blend e fotografa o que fez para conferência.
"""
import bpy, os, sys, math, json
import numpy as np
from mathutils import Vector, Matrix

RAIZ = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
ART = os.path.join(RAIZ, 'Art', 'Kaya')
MESHY = os.path.join(ART, 'meshy')
OUT = os.path.join(RAIZ, 'Builds', 'kaya')
FOTOS = os.path.join(OUT, 'fotos')
os.makedirs(FOTOS, exist_ok=True)


def argumentos():
    return sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []


def limpa():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def abre(nome):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(OUT, nome))


def salva(nome):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, nome), compress=True)


# ---------- malha em numpy ----------
def co(o):
    a = np.empty(len(o.data.vertices) * 3, np.float64)
    o.data.vertices.foreach_get('co', a)
    return a.reshape(-1, 3)


def poe_co(o, a):
    o.data.vertices.foreach_set('co', np.asarray(a, np.float64).ravel())
    o.data.update()
    # o foreach_set não refaz a caixa envolvente, e o Workbench descarta o objeto pela caixa antiga
    o.data.vertices[0].co = o.data.vertices[0].co
    o.update_tag()
    bpy.context.view_layer.update()


def tris(o):
    """Índices de vértice (T,3) e de canto (T,3) de cada triângulo, e o polígono de origem."""
    me = o.data
    me.calc_loop_triangles()
    n = len(me.loop_triangles)
    v = np.empty(n * 3, np.int32); me.loop_triangles.foreach_get('vertices', v)
    l = np.empty(n * 3, np.int32); me.loop_triangles.foreach_get('loops', l)
    p = np.empty(n, np.int32); me.loop_triangles.foreach_get('polygon_index', p)
    return v.reshape(-1, 3), l.reshape(-1, 3), p


def uvs(o, camada=0):
    me = o.data
    a = np.empty(len(me.loops) * 2, np.float64)
    me.uv_layers[camada].data.foreach_get('uv', a)
    return a.reshape(-1, 2)


def pixels(img):
    w, h = img.size
    a = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(h, w, 4)


def amostra(px, uv):
    """Cor (N,3) do pixel mais próximo de cada uv (N,2)."""
    h, w = px.shape[:2]
    x = np.clip((uv[:, 0] % 1.0) * w, 0, w - 1).astype(np.int64)
    y = np.clip((uv[:, 1] % 1.0) * h, 0, h - 1).astype(np.int64)
    return px[y, x, :3]


def matriz_pesos(o):
    """Pesos (N,G) e nomes dos grupos."""
    nomes = [g.name for g in o.vertex_groups]
    W = np.zeros((len(o.data.vertices), len(nomes)), np.float32)
    for v in o.data.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    return W, nomes


def poe_pesos(o, W, nomes, corte=1e-4):
    for g in list(o.vertex_groups):
        o.vertex_groups.remove(g)
    for j, nome in enumerate(nomes):
        col = W[:, j]
        idx = np.nonzero(col > corte)[0]
        if len(idx) == 0:
            o.vertex_groups.new(name=nome)
            continue
        g = o.vertex_groups.new(name=nome)
        # agrupa por valor arredondado para chamar add poucas vezes
        vals = np.round(col[idx], 4)
        for val in np.unique(vals):
            g.add([int(i) for i in idx[vals == val]], float(val), 'REPLACE')


def bvh_de(o, X=None):
    from mathutils.bvhtree import BVHTree
    if X is None:
        X = co(o)
    t, _, _ = tris(o)
    return BVHTree.FromPolygons([tuple(p) for p in X], [tuple(int(i) for i in f) for f in t]), t


def baricentricas(p, a, b, c):
    v0, v1, v2 = b - a, c - a, p - a
    d00, d01, d11 = v0.dot(v0), v0.dot(v1), v1.dot(v1)
    d20, d21 = v2.dot(v0), v2.dot(v1)
    den = d00 * d11 - d01 * d01
    if abs(den) < 1e-20:
        return 1.0, 0.0, 0.0
    v = (d11 * d20 - d01 * d21) / den
    w = (d00 * d21 - d01 * d20) / den
    u = 1.0 - v - w
    return u, v, w


def vizinhos_de_face(t, n_vertices):
    """Para cada triângulo, os até 3 triângulos que dividem uma aresta com ele (-1 quando não há)."""
    T = len(t)
    e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]])
    e.sort(axis=1)
    chave = e[:, 0].astype(np.int64) * n_vertices + e[:, 1]
    face = np.tile(np.arange(T), 3)
    ordem = np.argsort(chave, kind='stable')
    chave, face = chave[ordem], face[ordem]
    viz = -np.ones((T, 3), np.int64)
    cont = np.zeros(T, np.int64)
    igual = np.nonzero(chave[1:] == chave[:-1])[0]
    for i in igual:
        a, b = face[i], face[i + 1]
        if cont[a] < 3:
            viz[a, cont[a]] = b; cont[a] += 1
        if cont[b] < 3:
            viz[b, cont[b]] = a; cont[b] += 1
    return viz


# ---------- fotos ----------
_cam = None


def _cena():
    global _cam
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.render.film_transparent = False
    sc.display.render_aa = '8'
    sc.view_settings.view_transform = 'Standard'
    if sc.world is None:
        sc.world = bpy.data.worlds.new('w')
    sc.world.color = (0.5, 0.5, 0.5)
    if _cam is None or _cam.name not in bpy.data.objects:
        cd = bpy.data.cameras.new('cam_k')
        _cam = bpy.data.objects.new('cam_k', cd)
        sc.collection.objects.link(_cam)
    sc.camera = _cam
    return sc


def foto(nome, de, alvo, largura, res=(900, 1400), modo='cor', so=None, culling=False, transparente=False):
    """Fotografa em vista ortográfica. modo: cor (textura sem luz), forma (matcap), material, objeto, atributo."""
    sc = _cena()
    escondidos = []
    if so is not None:
        nomes = {o.name for o in so}
        for o in bpy.data.objects:
            if o.type in ('MESH', 'ARMATURE') and o.name not in nomes and not o.hide_render:
                o.hide_render = True; escondidos.append(o)
    sc.render.film_transparent = transparente
    sc.render.image_settings.color_mode = 'RGBA' if transparente else 'RGB'
    sh = sc.display.shading
    sh.show_backface_culling = culling
    sh.show_cavity = False
    if modo == 'forma':
        sh.light = 'MATCAP'; sh.color_type = 'SINGLE'; sh.single_color = (0.8, 0.8, 0.8)
        try:
            sh.studio_light = 'clay_brown.exr'
        except Exception:
            pass
        sh.show_cavity = True; sh.cavity_type = 'BOTH'
    elif modo == 'cor':
        sh.light = 'FLAT'; sh.color_type = 'TEXTURE'
    elif modo == 'material':
        sh.light = 'STUDIO'; sh.color_type = 'MATERIAL'
    elif modo == 'objeto':
        sh.light = 'STUDIO'; sh.color_type = 'OBJECT'
    elif modo == 'atributo':
        sh.light = 'FLAT'; sh.color_type = 'VERTEX'
    de, alvo = Vector(de), Vector(alvo)
    _cam.location = de
    d = (alvo - de).normalized()
    _cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    _cam.data.type = 'ORTHO'; _cam.data.ortho_scale = largura
    _cam.data.clip_start = 0.01; _cam.data.clip_end = 100
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.filepath = os.path.join(FOTOS, nome + '.png')
    bpy.ops.render.render(write_still=True)
    for o in escondidos:
        o.hide_render = False
    return sc.render.filepath


def voltas(prefixo, objs, modo='cor', altura=1.80, centro=(0, 0, 0.88), vistas=('frente', 'costas', 'esquerda', 'direita'), res=(700, 1300), **kw):
    """Fotos de corpo inteiro. O modelo olha para -Y."""
    c = Vector(centro); D = 6.0
    de = {'frente': (0, -D, 0), 'costas': (0, D, 0), 'esquerda': (D, 0, 0), 'direita': (-D, 0, 0),
          '3-4': (D * 0.6, -D * 0.8, 0), '3-4-costas': (-D * 0.6, D * 0.8, 0), 'alto': (0, -0.01, D), 'baixo': (0, -0.01, -D)}
    saida = []
    for v in vistas:
        saida.append(foto('%s-%s' % (prefixo, v), c + Vector(de[v]), c, altura * 1.06 if v not in ('alto', 'baixo') else 1.3, res=res, modo=modo, so=objs, **kw))
    return saida


def material_de_cor(nome, cor):
    m = bpy.data.materials.get(nome) or bpy.data.materials.new(nome)
    m.diffuse_color = (cor[0], cor[1], cor[2], 1)
    return m


def icp(fonte, bvh, voltas=40, escala=True, apara=0.8, log=None):
    """Registro rígido (com escala uniforme opcional) de pontos numa superfície. Devolve s, R, t com p' = s*R@p + t."""
    from mathutils import Vector
    s, R, t = 1.0, np.eye(3), np.zeros(3)
    P0 = np.asarray(fonte, np.float64)
    for it in range(voltas):
        P = s * P0 @ R.T + t
        Q = np.empty_like(P); d = np.empty(len(P))
        for i, p in enumerate(P):
            loc, nor, fi, dist = bvh.find_nearest(Vector(p))
            Q[i] = loc; d[i] = dist
        ok = d <= np.quantile(d, apara)
        A, B = P0[ok], Q[ok]
        ma, mb = A.mean(0), B.mean(0)
        H = (A - ma).T @ (B - mb)
        U, S, Vt = np.linalg.svd(H)
        D = np.diag([1, 1, np.sign(np.linalg.det(Vt.T @ U.T))])
        R = Vt.T @ D @ U.T
        if escala:
            s = float((S * np.diag(D)).sum() / ((A - ma) ** 2).sum())
        t = mb - s * R @ ma
        if log and (it % 10 == 0 or it == voltas - 1):
            print('[icp] %s volta %d: erro médio %.5f escala %.4f' % (log, it, d[ok].mean(), s))
    return s, R, t


def distancia_assinada(P, bvh, normais_face=None):
    """Para cada ponto: ponto mais próximo, normal da face e distância com sinal (negativa por dentro)."""
    from mathutils import Vector
    Q = np.empty_like(P); N = np.empty_like(P); d = np.empty(len(P)); F = np.empty(len(P), np.int64)
    for i, p in enumerate(P):
        loc, nor, fi, dist = bvh.find_nearest(Vector(p))
        Q[i] = loc; N[i] = nor; F[i] = fi
        d[i] = dist if (p - np.array(loc)).dot(np.array(nor)) >= 0 else -dist
    return Q, N, d, F


def laplaciano(valores, arestas, n, voltas=10, fator=0.5, fixo=None):
    """Suaviza um campo por vértice, (N,) ou (N,k), pela média dos vizinhos. 'fixo' marca quem não muda."""
    v = np.array(valores, np.float64)
    plano = v.ndim == 1
    if plano:
        v = v[:, None]
    a, b = arestas[:, 0], arestas[:, 1]
    grau = np.maximum(np.bincount(a, minlength=n) + np.bincount(b, minlength=n), 1)
    for _ in range(voltas):
        novo = np.empty_like(v)
        for k in range(v.shape[1]):
            soma = np.bincount(a, weights=v[b, k], minlength=n) + np.bincount(b, weights=v[a, k], minlength=n)
            novo[:, k] = v[:, k] + fator * (soma / grau - v[:, k])
        if fixo is not None:
            novo[fixo] = v[fixo]
        v = novo
    return v[:, 0] if plano else v


def extremo_vizinho(valores, arestas, voltas=1, maior=True):
    """Dilata (maior) ou corrói (menor) um campo escalar pela vizinhança."""
    v = np.array(valores, np.float64)
    a, b = arestas[:, 0], arestas[:, 1]
    op = np.maximum if maior else np.minimum
    for _ in range(voltas):
        novo = v.copy()
        op.at(novo, a, v[b]); op.at(novo, b, v[a])
        v = novo
    return v


def degrau(x, a, b):
    t = np.clip((np.asarray(x, np.float64) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def normais(o):
    me = o.data
    me.calc_normals() if hasattr(me, 'calc_normals') else None
    a = np.empty(len(me.vertices) * 3, np.float64)
    me.vertices.foreach_get('normal', a)
    return a.reshape(-1, 3)


def bvh_faces(X, t, mascara=None):
    from mathutils.bvhtree import BVHTree
    f = t if mascara is None else t[mascara]
    return BVHTree.FromPolygons([tuple(p) for p in X], [tuple(int(i) for i in q) for q in f]), (np.arange(len(t)) if mascara is None else np.nonzero(mascara)[0])


def grupo(o, nome, valores=None):
    """Lê (valores=None) ou grava um campo escalar por vértice num grupo de vértices."""
    g = o.vertex_groups.get(nome)
    n = len(o.data.vertices)
    if valores is None:
        r = np.zeros(n)
        if g is None:
            return r
        gi = g.index
        for v in o.data.vertices:
            for e in v.groups:
                if e.group == gi:
                    r[v.index] = e.weight
        return r
    if g is not None:
        o.vertex_groups.remove(g)
    g = o.vertex_groups.new(name=nome)
    vals = np.round(np.clip(valores, 0, 1), 3)
    for val in np.unique(vals):
        if val > 0:
            g.add([int(i) for i in np.nonzero(vals == val)[0]], float(val), 'REPLACE')
    return g


def arestas_de(o):
    a = np.empty(len(o.data.edges) * 2, np.int32)
    o.data.edges.foreach_get('vertices', a)
    return a.reshape(-1, 2)


# ---------- malhas de triângulos como matrizes ----------
def le(o):
    """Vértices (N,3), triângulos (T,3) e UV por canto (T,3,2) de uma malha só de triângulos."""
    me = o.data
    assert len(me.loops) == 3 * len(me.polygons), o.name + ' tem faces que não são triângulos'
    F = np.empty(len(me.loops), np.int32); me.loops.foreach_get('vertex_index', F)
    UV = uvs(o).reshape(-1, 3, 2) if me.uv_layers else np.zeros((len(me.polygons), 3, 2))
    return co(o), F.reshape(-1, 3).astype(np.int64), UV


def faz(nome, X, F, UV=None, mat=None):
    """Cria um objeto de malha a partir das matrizes (substitui o que tiver o mesmo nome)."""
    velho = bpy.data.objects.get(nome)
    if velho is not None:
        bpy.data.objects.remove(velho, do_unlink=True)
    me = bpy.data.meshes.new(nome)
    me.vertices.add(len(X)); me.vertices.foreach_set('co', np.asarray(X, np.float64).ravel())
    me.loops.add(len(F) * 3); me.loops.foreach_set('vertex_index', np.asarray(F, np.int32).ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set('loop_start', np.arange(0, len(F) * 3, 3, dtype=np.int32))
    me.polygons.foreach_set('loop_total', np.full(len(F), 3, np.int32))
    me.update(calc_edges=True)
    if UV is not None:
        me.uv_layers.new(name='UVMap').data.foreach_set('uv', np.asarray(UV, np.float32).ravel())
    me.polygons.foreach_set('use_smooth', np.ones(len(F), bool))
    if mat is not None:
        me.materials.append(mat)
    me.update()
    o = bpy.data.objects.new(nome, me)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.update()
    return o


def recorta(X, F, UV, sel):
    """Fica só com as faces marcadas, jogando fora os vértices que sobram. Devolve também o mapa velho -> novo."""
    f = F[sel]
    usados = np.unique(f)
    mapa = -np.ones(len(X), np.int64); mapa[usados] = np.arange(len(usados))
    return X[usados], mapa[f], UV[sel], mapa


def componentes(F, n, mascara=None):
    """Rótulo da ilha de cada face (ligadas por aresta); -1 fora da máscara."""
    viz = vizinhos_de_face(F, n)
    T = len(F)
    dentro = np.ones(T, bool) if mascara is None else mascara
    rot = -np.ones(T, np.int64); atual = 0
    for s in np.nonzero(dentro)[0]:
        if rot[s] >= 0:
            continue
        rot[s] = atual; pilha = [s]
        while pilha:
            f = pilha.pop()
            for v in viz[f]:
                if v >= 0 and dentro[v] and rot[v] < 0:
                    rot[v] = atual; pilha.append(v)
        atual += 1
    return rot, atual, viz


def areas(X, F):
    return np.linalg.norm(np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]), axis=1) / 2


def normais_np(X, F):
    fn = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]])
    N = np.zeros_like(X)
    for k in range(3):
        np.add.at(N, F[:, k], fn)
    return N / np.maximum(np.linalg.norm(N, axis=1), 1e-20)[:, None]


def arestas_np(F, n):
    e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    e = np.sort(e, axis=1)
    chave = np.unique(e[:, 0].astype(np.int64) * n + e[:, 1])
    return np.stack([chave // n, chave % n], axis=1)


def bordas(F, n):
    """Arestas de borda, no sentido em que a face as percorre (a -> b), e a face de cada uma."""
    e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    face = np.tile(np.arange(len(F)), 3); canto = np.repeat(np.arange(3), len(F))
    chave = np.minimum(e[:, 0], e[:, 1]).astype(np.int64) * n + np.maximum(e[:, 0], e[:, 1])
    _, inv, cont = np.unique(chave, return_inverse=True, return_counts=True)
    so = cont[inv] == 1
    return e[so], face[so], canto[so]


def dist_geo(X, A, sementes, limite, inicio=None):
    """Distância pela malha (ao longo das arestas) até o conjunto de sementes; inf além do limite.
    'inicio' dá a distância de partida de cada semente (para sementes que não estão exatamente sobre a linha)."""
    import heapq
    n = len(X)
    src = np.concatenate([A[:, 0], A[:, 1]]); dst = np.concatenate([A[:, 1], A[:, 0]])
    comp = np.linalg.norm(X[src] - X[dst], axis=1)
    ordem = np.argsort(src, kind='stable')
    src, dst, comp = src[ordem], dst[ordem], comp[ordem]
    ini = np.concatenate([[0], np.cumsum(np.bincount(src, minlength=n))])
    d = np.full(n, np.inf)
    fila = []
    for k, s in enumerate(sementes):
        d0 = 0.0 if inicio is None else float(inicio[k])
        if d0 < d[s]:
            d[s] = d0; fila.append((d0, int(s)))
    heapq.heapify(fila)
    while fila:
        dv, v = heapq.heappop(fila)
        if dv > d[v]:
            continue
        for k in range(ini[v], ini[v + 1]):
            nd = dv + comp[k]
            w = dst[k]
            if nd < d[w] and nd <= limite:
                d[w] = nd; heapq.heappush(fila, (nd, int(w)))
    return d


def decima(o, alvo):
    """Reduz a malha para cerca de 'alvo' triângulos, guardando a forma (colapso de arestas)."""
    n = len(o.data.polygons)
    if n <= alvo:
        return
    mod = o.modifiers.new('reduz', 'DECIMATE')
    mod.decimate_type = 'COLLAPSE'; mod.ratio = alvo / n; mod.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = o
    for x in bpy.context.view_layer.objects:
        x.select_set(x is o)
    bpy.ops.object.modifier_apply(modifier=mod.name)


def casca(X, F, UV, faixa, espessura):
    """Dá espessura às aberturas: repete por dentro, virada, a faixa de pano junto das bordas e fecha a beirada.

    A beirada tem vértices próprios (não soldados), para a luz do lado de fora não dobrar na borda."""
    n = len(X)
    be, bf, bc = bordas(F, n)
    if len(be) == 0:
        return X, F, UV, 0
    A = arestas_np(F, n)
    d = dist_geo(X, A, np.unique(be), faixa)
    fsel = (d[F] < faixa).all(1)
    usados = np.unique(F[fsel])
    N = normais_np(X, F)
    # afina a casca ao se afastar da borda, para o lado de dentro não aparecer do outro lado
    esp = espessura * (1 - 0.5 * np.clip(d[usados] / faixa, 0, 1))
    mapa = -np.ones(n, np.int64); mapa[usados] = n + np.arange(len(usados))
    Xi = X[usados] - N[usados] * esp[:, None]
    Fi = mapa[F[fsel]][:, ::-1]; UVi = UV[fsel][:, ::-1]
    # beirada: uma fita entre a borda de fora e a de dentro
    bv = np.unique(be)
    bv = bv[mapa[bv] >= 0]
    base = n + len(usados)
    topo = -np.ones(n, np.int64); topo[bv] = base + np.arange(len(bv))
    fundo = -np.ones(n, np.int64); fundo[bv] = base + len(bv) + np.arange(len(bv))
    Xr = np.concatenate([X[bv], X[bv] - N[bv] * espessura])
    uv_v = np.zeros((n, 2)); uv_v[F[bf, bc]] = UV[bf, bc]
    ok = (topo[be[:, 0]] >= 0) & (topo[be[:, 1]] >= 0)
    a, b = be[ok, 0], be[ok, 1]
    Fr = np.concatenate([np.stack([topo[b], topo[a], fundo[a]], 1), np.stack([topo[b], fundo[a], fundo[b]], 1)])
    UVr = np.concatenate([np.stack([uv_v[b], uv_v[a], uv_v[a]], 1), np.stack([uv_v[b], uv_v[a], uv_v[b]], 1)])
    return (np.concatenate([X, Xi, Xr]), np.concatenate([F, Fi, Fr]), np.concatenate([UV, UVi, UVr]), len(Fi) + len(Fr))


# ---------- cortes e esqueleto ----------
def unit(v):
    v = np.asarray(v, np.float64)
    return v / max(np.linalg.norm(v), 1e-20)


def secao(X, F, p, n, raio, faces=None):
    """Corte da malha pelo plano (p, n), só o que fica a menos de 'raio' de p: centro, raio médio e perímetro."""
    p = np.asarray(p, np.float64); n = unit(n)
    d = (X - p) @ n
    S = d[F]
    cruza = (S.min(1) < 0) & (S.max(1) >= 0)
    if faces is not None:
        cruza &= faces
    idx = np.nonzero(cruza)[0]
    if len(idx) == 0:
        return None, 0.0, 0.0
    A = X[F[idx]]; S = S[idx]
    m = []; P = []
    for i, j in ((0, 1), (1, 2), (2, 0)):
        m.append((S[:, i] < 0) != (S[:, j] < 0))
        t = S[:, i] / np.where(np.abs(S[:, i] - S[:, j]) < 1e-30, 1e-30, S[:, i] - S[:, j])
        P.append(A[:, i] + t[:, None] * (A[:, j] - A[:, i]))
    m = np.stack(m, 1); P = np.stack(P, 1)
    ok = m.sum(1) == 2
    m, P = m[ok], P[ok]
    k = np.arange(len(P))
    p1 = P[k, np.argmax(m, 1)]; p2 = P[k, 2 - np.argmax(m[:, ::-1], 1)]
    meio = (p1 + p2) / 2; comp = np.linalg.norm(p2 - p1, axis=1)
    perto = np.linalg.norm(meio - p, axis=1) < raio
    if not perto.any():
        return None, 0.0, 0.0
    meio, comp = meio[perto], comp[perto]
    c = (meio * comp[:, None]).sum(0) / comp.sum()
    r = (np.linalg.norm(meio - c, axis=1) * comp).sum() / comp.sum()
    return c, float(r), float(comp.sum())


def gira(P, origem, eixo, ang):
    """Gira pontos (N,3) em torno do eixo que passa por 'origem'; 'ang' (radianos) pode ser um por ponto."""
    eixo = unit(eixo); v = np.asarray(P, np.float64) - origem
    ang = np.asarray(ang, np.float64)
    c = np.cos(ang); s = np.sin(ang)
    if ang.ndim:
        c = c[:, None]; s = s[:, None]
    return origem + v * c + np.cross(eixo, v) * s + np.outer(v @ eixo, eixo) * (1 - c)


def varetas(nome, juntas, pares, grossura=0.004, cor=(1.0, 0.25, 0.1)):
    """Malha de conferência: uma vareta por par de juntas e um cubinho em cada junta."""
    V = []; Fq = []
    def caixa(c, ex, ey, ez):
        b = len(V)
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    V.append(c + sx * ex + sy * ey + sz * ez)
        for q in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
            Fq.append([b + i for i in q])
    for a, b in pares:
        if a not in juntas or b not in juntas:
            continue
        pa, pb = np.array(juntas[a], float), np.array(juntas[b], float)
        d = pb - pa; L = np.linalg.norm(d)
        if L < 1e-6:
            continue
        d /= L
        u = unit(np.cross(d, [0, 0, 1] if abs(d[2]) < 0.9 else [1, 0, 0])); w = np.cross(d, u)
        caixa((pa + pb) / 2, d * L / 2, u * grossura / 2, w * grossura / 2)
    for n_, p_ in juntas.items():
        g = grossura * 1.1
        caixa(np.array(p_, float), np.array([g, 0, 0]), np.array([0, g, 0]), np.array([0, 0, g]))
    velho = bpy.data.objects.get(nome)
    if velho is not None:
        bpy.data.objects.remove(velho, do_unlink=True)
    me = bpy.data.meshes.new(nome)
    me.from_pydata([tuple(v) for v in V], [], Fq); me.update()
    o = bpy.data.objects.new(nome, me)
    o.color = (cor[0], cor[1], cor[2], 1)
    bpy.context.scene.collection.objects.link(o)
    return o


# ---------- armadura e poses de teste ----------
def ativa(o, outros=()):
    for x in bpy.context.view_layer.objects:
        x.select_set(False)
    o.hide_set(False)
    for x in outros:
        x.hide_set(False); x.select_set(True)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


def monta_armadura(nome, J, PAI, aponta=None, matrizes=None, comprimento=None):
    """Armadura com um osso por junta. aponta: osso -> junta (ou ponto) para onde a ponta vai; sem isso segue o
    primeiro filho, ou a direção do pai. matrizes: osso -> 3x3 com os eixos do osso (o Y é a direção dele)."""
    velho = bpy.data.objects.get(nome)
    if velho is not None:
        bpy.data.objects.remove(velho, do_unlink=True)
    ad = bpy.data.armatures.new(nome); ao = bpy.data.objects.new(nome, ad)
    bpy.context.scene.collection.objects.link(ao)
    ativa(ao)
    bpy.ops.object.mode_set(mode='EDIT')
    filhos = {}
    for k, p in PAI.items():
        if p:
            filhos.setdefault(p, []).append(k)
    feitos = {}

    def faz_osso(k):
        if k in feitos:
            return feitos[k]
        p = PAI.get(k)
        pe = faz_osso(p) if p else None
        eb = ad.edit_bones.new(k)
        cab = Vector(J[k])
        alvo = None
        if aponta and k in aponta:
            a = aponta[k]
            alvo = Vector(J[a]) if isinstance(a, str) else Vector(a)
        elif k in filhos:
            alvo = Vector(J[filhos[k][0]])
        if alvo is None or (alvo - cab).length < 1e-5:
            d = (pe.tail - pe.head).normalized() if pe is not None else Vector((0, 0, 1))
            alvo = cab + d * 0.03
        eb.head = cab; eb.tail = alvo
        if comprimento and k in comprimento:
            eb.tail = cab + (alvo - cab).normalized() * comprimento[k]
        if matrizes and k in matrizes:
            L = eb.length
            m = Matrix(np.asarray(matrizes[k], float).tolist()).to_4x4()
            m.translation = cab
            eb.matrix = m
            eb.length = L
        if pe is not None:
            eb.parent = pe
        eb.use_connect = False
        feitos[k] = eb
        return eb
    for k in J:
        if k in PAI:
            faz_osso(k)
    bpy.ops.object.mode_set(mode='OBJECT')
    return ao


def prende(malha, arm, automatico=False):
    """Liga a malha à armadura. automatico=True calcula os pesos pelo calor dos ossos (Blender)."""
    for m in list(malha.modifiers):
        if m.type == 'ARMATURE':
            malha.modifiers.remove(m)
    if automatico:
        ativa(arm, [malha])
        bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    else:
        malha.parent = arm
        malha.matrix_parent_inverse = arm.matrix_world.inverted()
        md = malha.modifiers.new('Armadura', 'ARMATURE')
        md.object = arm


def solta_pose(arm):
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.view_layer.update()


def gira_osso(arm, nome, eixo, graus):
    """Gira o osso em torno de um eixo do mundo que passa pela sua cabeça; os filhos vão junto."""
    pb = arm.pose.bones[nome]
    M = pb.matrix.copy()
    cab = M.translation.copy()
    R = Matrix.Rotation(math.radians(graus), 4, Vector(eixo).normalized())
    pb.matrix = Matrix.Translation(cab) @ R @ Matrix.Translation(-cab) @ M
    bpy.context.view_layer.update()


def dir_osso(arm, nome):
    pb = arm.pose.bones[nome]
    return (pb.tail - pb.head).normalized()


def aponta_osso(arm, nome, alvo):
    d = dir_osso(arm, nome); alvo = Vector(alvo).normalized()
    e = d.cross(alvo)
    if e.length < 1e-6:
        return
    gira_osso(arm, nome, e, math.degrees(d.angle(alvo)))


def dobra_osso(arm, nome, para, graus):
    """Dobra o osso 'graus' na direção do vetor 'para' (do mundo)."""
    d = dir_osso(arm, nome)
    e = d.cross(Vector(para))
    if e.length < 1e-6:
        return
    gira_osso(arm, nome, e, graus)


def torce_osso(arm, nome, graus):
    gira_osso(arm, nome, dir_osso(arm, nome), graus)


# ---------- rotações e pesos levados de uma malha a outra ----------
def rot_de_para(a, b):
    """Menor rotação (3x3) que leva a direção a até b."""
    a = unit(a); b = unit(b)
    v = np.cross(a, b); c = float(a @ b)
    if np.linalg.norm(v) < 1e-12:
        if c > 0:
            return np.eye(3)
        e = unit(np.cross(a, [1, 0, 0]) if abs(a[0]) < 0.9 else np.cross(a, [0, 1, 0]))
        return 2 * np.outer(e, e) - np.eye(3)
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + K + K @ K * (1 / (1 + c))


def rot_eixo(eixo, ang):
    e = unit(eixo)
    K = np.array([[0, -e[2], e[1]], [e[2], 0, -e[0]], [-e[1], e[0], 0]])
    return np.eye(3) + math.sin(ang) * K + (1 - math.cos(ang)) * (K @ K)


def transfere(Xg, Xc, Fc, Wc):
    """Pesos da pele levados a outra malha: cada vértice recebe os do ponto mais próximo da pele."""
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromPolygons([Vector(p) for p in Xc], [tuple(int(i) for i in f) for f in Fc])
    out = np.zeros((len(Xg), Wc.shape[1]), np.float32)
    dist = np.zeros(len(Xg))
    for i in range(len(Xg)):
        loc, _, idx, d = bvh.find_nearest(Vector(Xg[i]))
        a, b, c = Fc[idx]
        u, v, w = baricentricas(np.array(loc), Xc[a], Xc[b], Xc[c])
        u, v, w = max(u, 0.0), max(v, 0.0), max(w, 0.0)
        s = u + v + w
        out[i] = (u * Wc[a] + v * Wc[b] + w * Wc[c]) / max(s, 1e-12)
        dist[i] = d
    return out, dist


def solda(X, casas=5):
    """Índice do ponto único de cada vértice (vértices no mesmo lugar contam como um)."""
    _, inv = np.unique(np.round(X, casas), axis=0, return_inverse=True)
    return inv.ravel()


def alisa_pesos(W, X, F, voltas_=3, fator=0.5):
    """Alisa pesos pela malha, tratando vértices no mesmo lugar como um só (para não abrir frestas)."""
    inv = solda(X)
    m = inv.max() + 1
    A = np.unique(np.sort(inv[arestas_np(F, len(X))], axis=1), axis=0)
    A = A[A[:, 0] != A[:, 1]]
    cont = np.bincount(inv, minlength=m).astype(np.float64)
    U = np.zeros((m, W.shape[1])); np.add.at(U, inv, W); U /= cont[:, None]
    grau = np.bincount(A.ravel(), minlength=m).astype(np.float64)
    for _ in range(voltas_):
        S = np.zeros_like(U)
        np.add.at(S, A[:, 0], U[A[:, 1]]); np.add.at(S, A[:, 1], U[A[:, 0]])
        U = np.where(grau[:, None] > 0, U * (1 - fator) + fator * S / np.maximum(grau, 1)[:, None], U)
    return U[inv].astype(np.float32)


def lbs(X, W, nomes, transf, padrao):
    """Deforma X pelos pesos: transf[osso] = (R, pivô antigo, pivô novo); os outros ossos usam 'padrao'."""
    s = W.sum(1, keepdims=True); s[s < 1e-9] = 1
    Wn = W / s
    Y = np.zeros_like(X)
    for i, nm in enumerate(nomes):
        w = Wn[:, i]
        if not w.any():
            continue
        R, p, q = transf.get(nm, padrao)
        Y += w[:, None] * ((X - p) @ np.asarray(R).T + q)
    sem = W.sum(1) < 1e-9
    if sem.any():
        R, p, q = padrao
        Y[sem] = (X[sem] - p) @ np.asarray(R).T + q
    return Y


def tapa_furos(o, max_arestas=14, max_perimetro=0.06):
    """Fecha os furos pequenos de uma malha (triângulos que a separação das peças deixou faltando). As aberturas de
    verdade (gola, punho, barra) têm contornos muito maiores e ficam como estão. Não cria vértices."""
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data)
    uv = bm.loops.layers.uv.active
    borda = [e for e in bm.edges if e.is_boundary]
    visto = set(); pequenos = []; grandes = []
    por_vert = {}
    for e in borda:
        for v in e.verts:
            por_vert.setdefault(v.index, []).append(e)
    for e in borda:
        if e.index in visto:
            continue
        laco = []; pilha = [e]
        while pilha:
            a = pilha.pop()
            if a.index in visto:
                continue
            visto.add(a.index); laco.append(a)
            for v in a.verts:
                pilha.extend(b for b in por_vert[v.index] if b.index not in visto)
        per = sum(a.calc_length() for a in laco)
        (pequenos if len(laco) <= max_arestas and per <= max_perimetro else grandes).append((laco, per))
    antes = set(f.index for f in bm.faces)
    if pequenos:
        r = bmesh.ops.holes_fill(bm, edges=[a for laco, _ in pequenos for a in laco], sides=max_arestas)
        novas = r['faces']
        r = bmesh.ops.triangulate(bm, faces=novas)
        novas = r['faces']
        for f in novas:
            f.smooth = True
            vizinha = None
            for l in f.loops:
                for outro in l.vert.link_loops:
                    if outro.face not in novas:
                        vizinha = outro.face
                        if uv is not None:
                            l[uv].uv = outro[uv].uv
                        break
            if vizinha is not None:
                f.material_index = vizinha.material_index
        bmesh.ops.recalc_face_normals(bm, faces=novas)
        # a orientação segue a das vizinhas: recalcular só as novas pode virá-las; confere com a média das vizinhas
        for f in novas:
            ref = Vector((0, 0, 0))
            for e in f.edges:
                for g in e.link_faces:
                    if g not in novas:
                        ref += g.normal
            if ref.length > 0 and f.normal.dot(ref) < 0:
                f.normal_flip()
    bm.to_mesh(o.data); bm.free(); o.data.update()
    return [(len(l), round(p_, 4)) for l, p_ in pequenos], [(len(l), round(p_, 3)) for l, p_ in grandes]
