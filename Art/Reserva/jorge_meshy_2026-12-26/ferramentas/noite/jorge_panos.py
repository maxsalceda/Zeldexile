"""As roupas do Jorge à noite: camisa de linho e calça de pano, costuradas em volta do corpo e assentadas com a simulação de pano do Blender. Usado por jorge_noite.py.
Cada peça nasce de um volume (corpo engordado + tubos), é cortada por campos contínuos (barra, gola, punho) e cai sobre o corpo com peso e sobra de tecido: as dobras são as do pano."""
import bpy, bmesh
import numpy as np
from jorge_corpo import suave, uni, vizinhos, alisa


def corta(P, F, s, extras=(), junta=.28):
    """Fica o lado s > 0 da malha de triângulos, com a borda exatamente em s = 0, sem lascas: ponto que está quase na borda vai para ela. extras: colunas por vértice, interpoladas também."""
    X = [np.array(P, float)] + [np.array(e, float) for e in extras]; s = np.array(s, float); d = np.sign(s); E = vizinhos(F, len(s)); a, b = E.T; k = d[a] * d[b] < 0; a, b = a[k], b[k]; t = s[a] / (s[a] - s[b]); X0 = [x.copy() for x in X]; o = np.argsort(np.minimum(t, 1 - t)); preso = np.zeros(len(s), bool)
    for i in o.tolist():
        q = min(t[i], 1 - t[i])
        if q > junta: break
        v, w = (a[i], b[i]) if t[i] < .5 else (b[i], a[i])
        if preso[v] or d[w] == 0 or preso[w]: continue
        preso[v] = True; d[v] = 0
        for x, y in zip(X, X0): x[v] = y[v] * (1 - q) + y[w] * q
    novo = {}; N = [[] for _ in X]; n = len(s); D = d[F]; mais, menos = (D > 0).sum(1), (D < 0).sum(1); L = [F[(mais > 0) & (menos == 0)]]; G = []
    def meio(a, b):
        c = (a, b) if a < b else (b, a)
        if c not in novo:
            t = s[c[0]] / (s[c[0]] - s[c[1]]); novo[c] = n + len(novo)
            for q, x in zip(N, X0): q.append(x[c[0]] * (1 - t) + x[c[1]] * t)
        return novo[c]
    for f in F[(mais > 0) & (menos > 0)].tolist():
        i = [d[v] for v in f]
        if 0 in i:
            j = i.index(0); a, b, c = f[j], f[(j + 1) % 3], f[(j + 2) % 3]; G += [(a, b, meio(b, c))] if d[b] > 0 else [(a, meio(b, c), c)]; continue
        um = 1 if i.count(1) == 1 else -1; j = i.index(um); a, b, c = f[j], f[(j + 1) % 3], f[(j + 2) % 3]; ab, ca = meio(a, b), meio(a, c); G += [(a, ab, ca)] if um == 1 else [(ab, b, c), (ab, c, ca)]
    F = np.concatenate(L + ([np.array(G)] if G else [])); X = [np.concatenate([x, np.array(q)]) if len(q) else x for q, x in zip(N, X)]; u, inv = np.unique(F, return_inverse=True); return X[0][u], inv.reshape(-1, 3), [x[u] for x in X[1:]]


def tubo(pts, raios, lados=48, ref=(0, -1, 0)):
    """Tubo fechado por uma linha de centros; raios = (na direção ref, de lado) por ponto."""
    pts = np.asarray(pts, float); V, F = [], []; n = len(pts); a = np.arange(lados) * 2 * np.pi / lados; T = np.gradient(pts, axis=0)
    for p, t, (r1, r2) in zip(pts, T, raios): t = uni(t); e = np.asarray(ref, float); e = uni(e - t * (e @ t)); g = np.cross(t, e); V.append(p + np.cos(a)[:, None] * e * r1 + np.sin(a)[:, None] * g * r2)
    V = np.concatenate(V + [pts[[0, -1]]])
    for i in range(n - 1):
        for j in range(lados): q = (j + 1) % lados; F += [(i * lados + j, i * lados + q, (i + 1) * lados + q), (i * lados + j, (i + 1) * lados + q, (i + 1) * lados + j)]
    for j in range(lados): q = (j + 1) % lados; F += [(n * lados, q, j), (n * lados + 1, (n - 1) * lados + j, (n - 1) * lados + q)]
    return V, np.array(F)


def malha(nome, P, F):
    me = bpy.data.meshes.new(nome); me.from_pydata(np.asarray(P).tolist(), [], np.asarray(F).tolist()); me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool)); o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o); return o


def le(o, avaliado=False):
    q = o.evaluated_get(bpy.context.evaluated_depsgraph_get()) if avaliado else o; me = q.to_mesh() if avaliado else o.data; P = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get('co', P); me.calc_loop_triangles(); T = np.zeros(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get('vertices', T); P, T = P.reshape(-1, 3).copy(), T.reshape(-1, 3).copy()
    if avaliado: q.to_mesh_clear()
    return P, T


def ativa(o): bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
def aplica(o, tipo, **k):
    m = o.modifiers.new('m', tipo)
    for a, v in k.items(): setattr(m, a, v)
    ativa(o); bpy.ops.object.modifier_apply(modifier='m')


def normais(P, F):
    f = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); n = np.zeros_like(P); [np.add.at(n, F[:, i], f) for i in range(3)]; return uni(n)


def volume(nome, partes, voxel, voltas=12):
    """A união de várias peças fechadas, em quadradinhos por igual."""
    V, F, k = [], [], 0
    for p, f in partes: V.append(p); F.append(f + k); k += len(p)
    o = malha(nome, np.concatenate(V), np.concatenate(F)); o.data.remesh_voxel_size = voxel; ativa(o); bpy.ops.object.voxel_remesh(); P, T = le(o); E = vizinhos(T, len(P)); P = alisa(P, E, len(P), voltas); o.data.vertices.foreach_set('co', P.astype(np.float32).ravel()); return o


def tampa(P, F):
    """Fecha os buracos com leques."""
    bm = bmesh.new(); v = [bm.verts.new(p) for p in np.asarray(P).tolist()]; [bm.faces.new([v[i] for i in f]) for f in F.tolist()]; bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.verts.index_update(); P = np.array([q.co[:] for q in bm.verts]); F = np.array([[q.index for q in f.verts] for f in bm.faces]); bm.free(); return P, F


def simplifica(P, F, alvo):
    o = malha('s', P, F); aplica(o, 'DECIMATE', ratio=min(1, alvo / len(F))); r = le(o); bpy.data.objects.remove(o); return r


def simula(nome, P, F, corpo, preso, quadros, sobra, rigidez=6., dobra=.25, peso=1., folga=.006, atrito=12., alvo=None, auto=True, vento=None):
    """Pano sobre o corpo: preso (0..1 por vértice), sobra de tecido, e alvo (posições do que está preso no fim)."""
    sc = bpy.context.scene; sc.frame_start = 1; sc.frame_end = quadros; sc.render.fps = 24; sc.gravity = (0, 0, -9.81); sc.frame_set(1)
    c = malha(nome + '_col', *corpo); m = c.modifiers.new('c', 'COLLISION'); c.collision.thickness_outer = folga; c.collision.thickness_inner = .02; c.collision.cloth_friction = atrito; c.collision.damping = .6
    o = malha(nome, P, F); aplica(o, 'WELD', merge_threshold=.00002); P0, F0 = le(o); g = o.vertex_groups.new(name='preso')
    from mathutils.kdtree import KDTree
    t = KDTree(len(P)); [t.insert(p, i) for i, p in enumerate(np.asarray(P).tolist())]; t.balance(); ii = np.array([t.find(p)[1] for p in P0.tolist()])
    for i, w in enumerate(preso[ii].tolist()):
        if w > .001: g.add([i], w, 'REPLACE')
    if alvo is not None:
        o.shape_key_add(name='base'); k = o.shape_key_add(name='alvo'); k.data.foreach_set('co', np.asarray(alvo, np.float32)[ii].ravel()); k.value = 0; k.keyframe_insert('value', frame=1); k.value = 1; k.keyframe_insert('value', frame=int(quadros * .45))
    cl = o.modifiers.new('pano', 'CLOTH'); s, k = cl.settings, cl.collision_settings; s.quality = 7; s.mass = .25; s.tension_stiffness = s.compression_stiffness = rigidez; s.shear_stiffness = rigidez * .4; s.bending_stiffness = dobra; s.bending_model = 'ANGULAR'; s.tension_damping = s.compression_damping = 6; s.bending_damping = .6; s.air_damping = 2.; s.vertex_group_mass = 'preso'; s.pin_stiffness = 1.; s.shrink_min = -sobra; s.effector_weights.gravity = peso
    k.use_collision = True; k.collision_quality = 3; k.distance_min = .004; k.use_self_collision = auto; k.self_distance_min = .004; k.self_friction = 5; cl.point_cache.frame_start = 1; cl.point_cache.frame_end = quadros
    for q in range(1, quadros + 1): sc.frame_set(q)
    R = le(o, True); bpy.data.objects.remove(o); bpy.data.objects.remove(c); return R[0], R[1], ii


def perto(Q, P):
    """O vértice de P mais perto de cada ponto de Q."""
    from mathutils.kdtree import KDTree
    t = KDTree(len(P)); [t.insert(p, i) for i, p in enumerate(np.asarray(P).tolist())]; t.balance(); return np.array([t.find(q)[1] for q in np.asarray(Q).tolist()])


def refina(P, F, onde, alvo):
    """Mais pontos só onde se vai cortar um desenho fino: parte ao meio as arestas longas da região."""
    for _ in range(3):
        E = vizinhos(F, len(P)); k = onde(P); m = k[E].all(1) & (np.linalg.norm(P[E[:, 0]] - P[E[:, 1]], axis=1) > alvo); E = E[m]
        if not len(E): break
        n = len(P); D = {(a, b): n + i for i, (a, b) in enumerate(E.tolist())}; P = np.concatenate([P, P[E].mean(1)]); G = []; q = lambda a, b: D.get((a, b) if a < b else (b, a))
        for a, b, c in F.tolist():
            t = [q(a, b), q(b, c), q(c, a)]; h = 3 - t.count(None)
            if h == 0: G.append((a, b, c))
            elif h == 3: x, y, z = t; G += [(a, x, z), (x, b, y), (z, y, c), (x, y, z)]
            elif h == 1: i = [j for j in range(3) if t[j] is not None][0]; v = (a, b, c); u, w, o = v[i], v[(i + 1) % 3], v[(i + 2) % 3]; G += [(u, t[i], o), (t[i], w, o)]
            else: i = t.index(None); v = (a, b, c); u, w, o = v[i], v[(i + 1) % 3], v[(i + 2) % 3]; x, y = t[(i + 1) % 3], t[(i + 2) % 3]; G += [(x, o, y), (u, w, x), (u, x, y)]
        F = np.array(G)
    return P, F


def maior(P, F, extras=()):
    """Só o pedaço ligado com mais faces."""
    n = len(P); r = np.arange(n); a, b = vizinhos(F, n).T
    while True:
        m = r.copy(); np.minimum.at(m, a, r[b]); np.minimum.at(m, b, r[a]); m = m[m]
        if (m == r).all(): break
        r = m
    k = np.bincount(r[F[:, 0]], minlength=n).argmax(); F = F[r[F[:, 0]] == k]; u, inv = np.unique(F, return_inverse=True); return P[u], inv.reshape(-1, 3), [np.asarray(e)[u] for e in extras]


CUNHA, VE = 1.0, 1.452
def ao_longo(V, J): return np.stack([((V - a) @ (b - a)) / ((b - a) @ (b - a)) for a, b in J.values()], 1)


def camisa(corpo, J, braco, voxel=.012, largo=0.):
    """corpo: (P, F) do corpo inteiro, cortado no pescoço e tampado; braco: por vértice dele, 1 à esquerda, -1 à direita, 0 no tronco. Devolve a camisa ainda sem peso, com quanto cada ponto é de cada manga e quanto está costurado à gola."""
    P, F = corpo; N = normais(P, F); partes = [(P + N * .014, F)]
    z = np.array((.78, .86, .95, 1.05, 1.15, 1.25, 1.36)); rx = np.array((.238, .234, .226, .214, .204, .198, .192)); ry = np.array((.176, .170, .160, .150, .146, .146, .146)); cy = np.array((.012, .012, .010, .010, .010, .012, .014)); partes.append(tubo(np.stack([z * 0, cy, z], 1), list(zip(ry + largo, rx + largo * suave(1.22, 1.05, z))), 72, (0, -1, 0)))
    for sg, (omb, cot) in J.items(): L = [omb + (cot - omb) * t for t in np.linspace(.12, 1.12, 9)]; partes.append(tubo(L, [(r, r * 1.02) for r in np.linspace(.082, .066, 9)], 40))
    o = volume('camisa', partes, voxel, 8); V, T = le(o); bpy.data.objects.remove(o); V, T, _ = corta(V, T, V[:, 2] - .83)
    dono = lambda V: np.where((np.abs(V[:, 0]) < .222 + (1.33 - V[:, 2]) * .30) & (V[:, 2] < 1.36), 0, braco[perto(V, P)])        # da axila para baixo, uma linha separa o tronco da manga: a mão passa rente ao quadril
    lado = dono(V); t = ao_longo(V, J); br = np.where(lado > 0, t[:, 0], np.where(lado < 0, t[:, 1], -1)); V, T, _ = corta(V, T, np.where((lado != 0) & (br > .3), CUNHA - br, 1.)); V, T, _ = maior(V, T)
    V, T = refina(V, T, lambda V: (np.abs(V[:, 0]) < .075) & (V[:, 1] < -.02) & (V[:, 2] > 1.42), .0065)
    x, y, zz = V.T; d = (np.hypot(x / .094, (y - .012) / np.where(y < .012, .092, .084)) - 1) * .09; V, T, _ = corta(V, T, np.where(zz > 1.47, d, 1.)); V, T, _ = maior(V, T)
    x, y, zz = V.T; d = np.where(zz > VE, np.abs(x) - .036 * np.clip((zz - VE) / (1.55 - VE), 0, 1.2) ** .8 - .0012, np.hypot(x, zz - VE)); V, T, _ = corta(V, T, np.where((y < 0) & (np.abs(x) < .09), d, 1.))
    ang = np.arctan2(np.abs(V[:, 0]) / .23, np.abs(V[:, 1] - .01) / .16); barra = .872 + .038 * suave(.75, 1.45, ang); V, T, _ = corta(V, T, V[:, 2] - barra); V, T, _ = maior(V, T)
    lado = dono(V); t = ao_longo(V, J); return V, T, np.where((lado > 0)[:, None] * (1, 0) + (lado < 0)[:, None] * (0, 1), t, -1.)




def pregas(V, amp=.004, semente=0):
    """Desigualdades pequenas: o pano não cai igual dos dois lados."""
    r = np.random.RandomState(semente); d = np.zeros(len(V))
    for _ in range(14): k = r.normal(size=3) * 16; d += np.sin(V @ k + r.rand() * 6.3)
    return d / 14 ** .5 * amp


COS, BAINHA = 1.075, .150
def calca(corpo, L, voxel=.0125, cedo=0.):
    """L: (quadril, joelho, tornozelo) por lado."""
    P, F = corpo; N = normais(P, F); q = P[:, 2] < 1.16; partes = [corta(P + N * .011, F, 1.13 - P[:, 2])[:2]]; partes[0] = tampa(*partes[0])
    for sg, (qd, jo, to) in L.items():
        d = to - jo; fim = jo + d * ((jo[2] - .06) / (jo[2] - to[2])); pts = np.array([qd + (jo - qd) * t for t in (.10, .28, .5, .75)] + [jo + (fim - jo) * t for t in (0, .25, .5, .75, 1)]); pts[:, 1] += (.006, .006, .006, .004, .004, .008, .008, .004, .0); r = np.array((.112, .114, .110, .104, .098, .095, .092, .090, .090)) + cedo; partes.append(tubo(pts, list(zip(r * 1.03, r)), 44))
    o = volume('calca', partes, voxel, 8); V, T = le(o); bpy.data.objects.remove(o); V, T, _ = corta(V, T, COS - V[:, 2]); V, T, _ = corta(V, T, V[:, 2] - BAINHA - .010 * suave(.05, .12, V[:, 1])); return maior(V, T)[:2]


def veste(corpo, braco, J, L, quadros=50):
    """As duas peças, assentadas uma por cima da outra."""
    V, T = calca(corpo, L); V0 = V; V = V + normais(V, T) * pregas(V, .009, 3)[:, None]; z = V[:, 2]; preso = suave(COS - .035, COS - .015, z)
    Vc, Tc, ii = simula('calca', V, T, corpo, preso, quadros, .035, rigidez=10., dobra=3., peso=1.2, folga=.007, auto=False)
    Bc = V0[ii]; F2 = np.concatenate([corpo[1], Tc + len(corpo[0])]); junto = (np.concatenate([corpo[0], Vc]), F2)
    V, T, t = camisa(corpo, J, braco, largo=.012); V0 = V; V = V + normais(V, T) * pregas(V, .009)[:, None]; x, y, z = V0.T; br = t.max(1); preso = (br > CUNHA - .012) * 1.; preso = np.maximum(preso, ((np.hypot(x / .094, (y - .012) / np.where(y < .012, .092, .084)) < 1.13) & (z > 1.5)) * 1.); alvo = V.copy()
    for k, (a, b) in enumerate(J.values()): alvo -= ((b - a) * .075)[None] * suave(.4, .8, t[:, k])[:, None]
    Vs, Ts, ii = simula('camisa', V, T, junto, preso, quadros, .035, rigidez=10., dobra=3., peso=1.35, folga=.007, auto=False, alvo=alvo)
    return dict(calca=(Vc, Tc), calca_base=Bc, camisa=(Vs, Ts), camisa_base=V0[ii], manga=t[ii])
