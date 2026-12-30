"""O Cosme de noite: o mesmo esqueleto, a mesma cabeça, o mesmo rosto e as mesmas mãos, sem boné, de pijama e meias. Traz também o boné dele, solto, para pendurar na cama.

Como rodar (nada do jogo é tocado):
  1. PASTA="D:/algum/lugar/base" bash Tools/Moradores/retrato/retrato.sh cosme        monta cosme.blend, cosme.fbx e cosme_cor.png com mor_corpo.py
  2. blender -b -P Tools/Moradores/noite/cosme_noite.py -- <pasta base> <pasta de saída>
     PANO=1 refaz a queda do pano (uns dois minutos); sem isso, <saída>/pano.npz é aproveitado se existir.
Saem cosme_noite.fbx (cosme_noite, _lod1, _lod2, o esqueleto e a peça parada cosme_bone), cosme_noite_cor.png e cosme_noite.blend.

O que é feito:
  guarda   do corpo de dia ficam a cabeça, as mãos e o cabelo que saía do boné: com os mesmos UV, formas, normais e pesos; a base do pescoço é nova, emendada num corte plano
  pano     blusa e calça nascem de tubos em volta dos ossos, unidos por voxel e alisados; depois o pano cai de verdade sobre um corpo mais fino (simulação) e as
           dobras são as dele; punhos, barras, gola e botões são peças à parte, em volta das bocas do pano
  prega    atrás do joelho e dentro do cotovelo cada lado do pano só vai até o plano que corta a dobra ao meio (prega), e o miolo é alisado com a junta dobrada
           (passa; na cintura, passa_sentado, com os giros da pose de pernas cruzadas): nenhum lado atravessa o outro
  sentar   a barra da blusa e o cós seguem juntos a meia-junta do quadril (com_o_colo): sentado, a barra faz um arco e pousa em cima do colo
  longe    as versões leves guardam mais triângulos nas dobras e nas faixas, e cada peça solta busca a pintura só na peça dela
  cabelo   casco e mechas grandes que saem do redemoinho e cobrem a raiz das mechas de antes
  riscos   as poucas dobras largas da calça (virilha, cós, atrás do joelho, sobre a barra) são traços à parte: entram depois do ferro, que as apagava, e a pintura escurece de leve o mesmo traço
  pinta    um atlas novo do lado esquerdo (o rosto, à direita, não muda): as ilhas guardadas mudam de lugar e o pano é pintado pela posição no corpo antes de cair,
           para a listra acompanhar a dobra (com a diferença entre os dois lugares alisada, por alinha: senão a beira da listra saía em degraus); o alfa do rosto continua igual
Metros, frente = -Y, esquerda da pessoa = +X, alto = +Z."""
import math, os, sys
import bmesh, bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'reparos')); import ombro_cosme

BASE, SAIDA = sys.argv[sys.argv.index('--') + 1:][:2]; os.makedirs(SAIDA, exist_ok=True); NOME = 'cosme'; NOITE = 'cosme_noite'


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def uni(v): v = np.asarray(v, float); return v / (np.linalg.norm(v) + 1e-12)
def unis(v): return v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-12)


def curva(x, X, Y):
    """Passa por todos os pontos (Hermite), coluna por coluna."""
    X, Y = np.asarray(X, float), np.asarray(Y, float); o = np.argsort(X); X, Y = X[o], Y[o]; x = np.asarray(x, float); m = np.gradient(Y, X, axis=0); i = np.clip(np.searchsorted(X, x) - 1, 0, len(X) - 2); h = X[i + 1] - X[i]; t = np.clip((x - X[i]) / h, 0, 1)
    if Y.ndim > 1: t = t[..., None]; h = h[..., None]
    return (2 * t ** 3 - 3 * t ** 2 + 1) * Y[i] + (t ** 3 - 2 * t ** 2 + t) * h * m[i] + (-2 * t ** 3 + 3 * t ** 2) * Y[i + 1] + (t ** 3 - t ** 2) * h * m[i + 1]


# ==================================================================================================== o pano
TH = np.linspace(0, 2 * np.pi, 48, endpoint=False)
# (z, meia largura, y da frente, y das costas)
TRONCO = [(.620, .117, -.110, .057), (.660, .119, -.111, .058), (.682, .122, -.114, .061), (.703, .131, -.128, .073), (.725, .134, -.133, .076), (.755, .127, -.129, .071), (.80, .118, -.121, .068), (.85, .119, -.112, .071), (.89, .122, -.100, .069), (.92, .120, -.086, .062), (.940, .104, -.074, .053), (.955, .080, -.064, .045), (.968, .056, -.055, .035), (.985, .043, -.050, .026), (1.0, .040, -.049, .024)]
QUADRIL = [(.535, .105, -.100, .060), (.555, .126, -.114, .073), (.58, .134, -.119, .075), (.62, .131, -.118, .070), (.66, .125, -.116, .062), (.72, .119, -.112, .053), (.77, .116, -.109, .050)]
BRACO = {1: ((.055, -.010, .898), (.100, -.0096, .893), (.1766, .0002, .8019), (.2809, .0045, .6922)), -1: ((-.060, -.010, .896), (-.106, -.0087, .891), (-.1899, .0003, .8019), (-.2862, .0047, .6869))}
# (t, x, y, z, raio de frente a costas, raio de lado)
PERNA = [(0, .066, -.026, .585, .088, .062), (.12, .068, -.027, .53, .086, .062), (.25, .070, -.026, .47, .080, .060), (.45, .071, -.022, .385, .071, .057), (.60, .069, -.013, .30, .061, .052), (.75, .067, -.004, .215, .055, .050), (.85, .066, .000, .160, .053, .049), (.905, .064, .003, .134, .046, .044), (.94, .0615, .005, .117, .034, .033), (1., .0605, .005, .080, .032, .031)]
SOBE = .56
BARRA, COS, TORNOZELO = .680, .728, .120
SOBRA = .0062        # quanto o pano da blusa passa por fora da barra de elástico
GOLA = (np.array((0, -.013, .969)), uni((0, -.34, 1)))


def limpa():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)


def ativa(o):
    for x in bpy.context.scene.objects: x.select_set(False)
    o.select_set(True); bpy.context.view_layer.objects.active = o


def malha(nome, V, F): me = bpy.data.meshes.new(nome); me.from_pydata([tuple(map(float, v)) for v in V], [], [tuple(map(int, f)) for f in F]); o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o); return o


def tubo(nome, A):
    m, n, _ = A.shape; V = list(A.reshape(-1, 3)) + [A[0].mean(0), A[-1].mean(0)]; F = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(m - 1) for j in range(n)]
    return malha(nome, V, F + [(m * n, (j + 1) % n, j) for j in range(n)] + [(m * n + 1, (m - 1) * n + j, (m - 1) * n + (j + 1) % n) for j in range(n)])


def torso(nome, L, k=1., e=2.3, n=60):
    L = np.array(L); z = np.linspace(L[:, 0].min(), L[:, 0].max(), n); q = curva(z, L[:, 0], L[:, 1:]); c, s = np.cos(TH), np.sin(TH); r = (np.abs(c) ** e + np.abs(s) ** e) ** (-1 / e)
    return tubo(nome, np.stack([np.stack([a * k * r * c, (f + b) / 2 + (b - f) / 2 * k * r * s, np.full(48, h)], 1) for h, (a, f, b) in zip(z, q)]))


def membro(nome, L, k=1., n=60):
    L = np.array(L); q = curva(np.linspace(L[0, 0], L[-1, 0], n), L[:, 0], L[:, 1:]); d = unis(np.gradient(q[:, :3], axis=0)); s = unis(np.array((0, -1., 0)) - d * -d[:, 1:2]); w = np.cross(d, s)
    return tubo(nome, q[:, None, :3] + k * (q[:, 3, None, None] * np.cos(TH)[None, :, None] * s[:, None] + q[:, 4, None, None] * np.sin(TH)[None, :, None] * w[:, None]))


def manga(sg, k=1.):
    a, b, c, d = map(np.array, BRACO[sg]); e = d - c; L = [(0, *a, .050, .040), (.35, *b, .052, .043), (.62, *(b + (c - b) * .5), .050, .040), (1, *c, .049, .040)] + [(1 + t, *(c + e * t), r, r) for t, r in ((.3, .048), (.6, .052), (.80, .056), (.90, .054), (.955, .042), (1., .0335), (1.12, .031))]; return membro('m', L, k)


def une(objs, nome, alisa):
    ativa(objs[0]); [o.select_set(True) for o in objs]; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT'); bpy.ops.object.join()
    o = objs[0]; o.name = nome; o.data.remesh_voxel_size = .0045; o.data.remesh_voxel_adaptivity = 0; bpy.ops.object.voxel_remesh(); m = o.modifiers.new('s', 'SMOOTH'); m.factor = .5; m.iterations = alisa; bpy.ops.object.modifier_apply(modifier='s'); return o


def blusa(nome, k=1.): return une([torso('t', TRONCO, k), manga(1, k), manga(-1, k)], nome, 34)
def calca(nome, k=1.): return une([torso('q', QUADRIL, k)] + [membro('p', [(t, sg * x, y, z, r, s) for t, x, y, z, r, s in PERNA], k) for sg in (1, -1)], nome, 28)


def corta(o, p, n, raio=None):
    """Tira o que fica do lado de n; com raio, só perto de p."""
    p, n = Vector(p), Vector(n); bm = bmesh.new(); bm.from_mesh(o.data); s = {v for v in bm.verts if raio is None or (v.co - p).length < raio}; g = list(s) + [e for e in bm.edges if e.verts[0] in s and e.verts[1] in s] + [f for f in bm.faces if all(v in s for v in f.verts)]
    bmesh.ops.bisect_plane(bm, geom=g, plane_co=p, plane_no=n, dist=1e-5); bmesh.ops.delete(bm, geom=[v for v in bm.verts if (raio is None or (v.co - p).length < raio) and (v.co - p).dot(n) > 1e-5], context='VERTS'); bm.to_mesh(o.data); bm.free()


def quadros(o):
    nome = o.name; ativa(o); bpy.ops.object.quadriflow_remesh(use_mesh_symmetry=False, use_preserve_sharp=False, use_preserve_boundary=True, preserve_paint_mask=False, smooth_normals=False, mode='FACES', target_faces=4500, seed=0); o = bpy.context.view_layer.objects.active; o.name = nome
    if len(o.data.polygons) < 9000: m = o.modifiers.new('s', 'SUBSURF'); m.levels = 1; bpy.ops.object.modifier_apply(modifier='s')
    print('[noite]', nome, len(o.data.polygons), 'quadros'); return o


def borda(o): bm = bmesh.new(); bm.from_mesh(o.data); k = np.array([v.is_boundary for v in bm.verts]); bm.free(); return k
def pontos(me): a = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get('co', a); return a.reshape(-1, 3)


def cai(o, corpo, solta, folga, dobra, quadros_=30):
    """A queda: preso nas bocas (menos onde solta diz), o pano assenta no corpo fino; folga é quanto pano sobra."""
    sc = bpy.context.scene; P = pontos(o.data); B = P[borda(o) & ~solta(P)]; kd = KDTree(len(B)); [kd.insert(p, i) for i, p in enumerate(B)]; kd.balance(); w = np.clip(1 - np.array([kd.find(p)[2] for p in P]) / .012, 0, 1) ** 2; g = o.vertex_groups.new(name='preso')
    for i in np.where(w > .01)[0]: g.add([int(i)], float(w[i]), 'REPLACE')
    corpo.modifiers.new('col', 'COLLISION'); corpo.collision.thickness_outer = .004; corpo.collision.cloth_friction = 8; m = o.modifiers.new('cl', 'CLOTH'); s = m.settings; s.quality = 6; s.mass = .25; s.tension_stiffness = s.compression_stiffness = 12; s.shear_stiffness = 6; s.bending_model = 'ANGULAR'; s.bending_stiffness = dobra; s.air_damping = 2; s.vertex_group_mass = 'preso'; s.pin_stiffness = 5; s.shrink_min = -folga
    c = m.collision_settings; c.use_collision = True; c.distance_min = .003; c.use_self_collision = False; c.collision_quality = 2; m.point_cache.frame_start = 1; m.point_cache.frame_end = sc.frame_end = quadros_
    for f in range(1, quadros_ + 1): sc.frame_set(f)
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); Q = pontos(me); o.modifiers.remove(m); corpo.modifiers.clear(); print('[noite] queda', o.name, 'mm', np.percentile(np.linalg.norm(Q - P, axis=1) * 1000, (50, 90, 100)).round(1)); me.calc_loop_triangles(); return P, Q, np.array([t.vertices[:] for t in me.loop_triangles])


def pano():
    arq = os.path.join(SAIDA, 'pano.npz')
    if os.path.exists(arq) and not os.environ.get('PANO'): return dict(np.load(arq))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    b = blusa('blusa'); corta(b, (0, -.028, BARRA), (0, 0, -1), .175); corta(b, GOLA[0], GOLA[1], .085)
    for sg in (1, -1): c, d = map(np.array, BRACO[sg][2:]); corta(b, d, uni(d - c), .075)
    b = quadros(b); c = calca('calca'); corta(c, (0, 0, TORNOZELO), (0, 0, -1)); corta(c, (0, 0, COS), (0, 0, 1)); c = quadros(c)
    R = {}; R['cP'], R['cQ'], R['cF'] = cai(c, calca('dentro_c', .78), lambda P: P[:, 2] > 9, .030, 9); R['bP'], R['bQ'], R['bF'] = cai(b, blusa('dentro_b', .80), lambda P: P[:, 2] > 9, .012, 26)
    np.savez(arq, **R); return R


# ==================================================================================================== leitura do corpo de dia
def le(o, forma=True):
    me = o.data; n = len(me.loops); g = lambda c, a, k, t=np.float32: (lambda x: (c.foreach_get(a, x), x.reshape(-1, k) if k > 1 else x)[1])(np.zeros(n * k if c is not me.vertices else len(me.vertices) * k, t)); me.calc_normals_split(); D = {}
    D['vi'] = g(me.loops, 'vertex_index', 1, int); D['N'] = g(me.loops, 'normal', 3).astype(float); D['UV'] = [g(u.data, 'uv', 2) for u in me.uv_layers]; D['F'] = D['vi'].reshape(-1, 3); K = me.shape_keys; D['P'] = pontos(me); D['formas'] = {}
    if K:
        for k in K.key_blocks: a = np.zeros(len(me.vertices) * 3); k.data.foreach_get('co', a); D['formas'][k.name] = a.reshape(-1, 3)
        D['P'] = D['formas']['base']
    D['W'] = np.zeros((len(D['P']), len(o.vertex_groups)))
    for v in me.vertices:
        for q in v.groups: D['W'][v.index, q.group] = q.weight
    D['nomes'] = [q.name for q in o.vertex_groups]; return D


def pedacos(n, F):
    pai = np.arange(n)
    def r(a):
        while pai[a] != a: pai[a] = pai[pai[a]]; a = pai[a]
        return a
    for a, b, c in F.tolist(): pai[r(a)] = r(b); pai[r(b)] = r(c)
    return np.array([r(i) for i in range(n)])


def separa(D, px):
    """Que parte do corpo de dia é cada triângulo: cabeca, maos, franja (o cabelo que saía do boné), bone ou nada."""
    H, W = px.shape[:2]; P, F = D['P'], D['F']; c = D['UV'][0].reshape(-1, 3, 2).mean(1); cor = px[np.clip((c[:, 1] * H).astype(int), 0, H - 1), np.clip((c[:, 0] * W).astype(int), 0, W - 1), :3]; r, g, b = cor.T; r = np.maximum(r, 1e-3); C = P[F].mean(1)
    pc = pedacos(len(P), F)[F[:, 0]]; topo = pc[np.argmax(C[:, 2])]; capa = pc == topo; verm = (g / r < .48) & (b / r < .55); pele = (b / r > .36) & (b / r < .75) & (g / r > .52) & (g / r < .82) & (r > .40)
    q = np.full(len(F), '', 'U8'); q[~capa & ((C[:, 2] > .99) | (C[:, 2] > .94) & pele & (np.hypot(C[:, 0], C[:, 1] + .013) < .0385))] = 'cabeca'; q[capa & verm] = 'bone'; q[capa & ~verm] = 'franja'
    ing = {1: 'Left', -1: 'Right'}; ponta = D['W'][:, [i for i, n in enumerate(D['nomes']) if 'Hand' in n or 'dedo' in n or 'polegar' in n]].sum(1)
    for sg in (1, -1): a, e = map(np.array, BRACO[sg][2:]); t = (C - a) @ uni(e - a) / np.linalg.norm(e - a); q[~capa & (C[:, 0] * sg > .2) & (pele & (t > .93) | (t > 1.15))] = 'mao'
    # farpas na beira do pulso: triângulo com dois lados soltos sai, até a beira ficar limpa
    _, g = np.unique(np.round(P, 5), axis=0, return_inverse=True); G = g.ravel()[F]
    for _ in range(12):
        f = np.where(q == 'mao')[0]; e = np.sort(np.stack([G[f][:, [i, (i + 1) % 3]] for i in range(3)], 1), 2); _, inv, n = np.unique(e.reshape(-1, 2), axis=0, return_inverse=True, return_counts=True); ruim = (n[inv.ravel()].reshape(-1, 3) == 1).sum(1) >= 2
        if not ruim.any(): break
        q[f[ruim]] = ''
    # sobras soltas: o topete que saía pela abertura do boné e farelos do recorte
    f = np.where(q == 'franja')[0]; k = pedacos(len(P), F[f])[F[f, 0]]
    for i in np.unique(k):
        m = f[k == i]
        if len(m) < 24 or C[m, 2].max() > 1.18: q[m] = ''
    for parte, minimo in (('bone', 60), ('mao', 60), ('cabeca', 6)):
        f = np.where(q == parte)[0]; k = pedacos(len(P), F[f])[F[f, 0]]
        for i in np.unique(k):
            if (k == i).sum() < minimo: q[f[k == i]] = ''
    print('[noite]', {n: int((q == n).sum()) for n in ('cabeca', 'mao', 'franja', 'bone')}); return q


# ==================================================================================================== montagem
class Monte:
    """Junta peças: pontos, triângulos, UV em metros por ilha, lugar no pano (para pintar), peso e normal."""
    def __init__(self, nomes): self.nomes = list(nomes); self.pecas = []

    def poe(self, nome, V, F, uv, ilha, lugar, W, N=None, tinta=None, cava=None, formas=None):
        V = np.asarray(V, float); F = np.asarray(F, int)
        if F.shape[1] == 4: uv = np.concatenate([uv[:, [0, 1, 2]], uv[:, [0, 2, 3]]]); ilha = np.concatenate([ilha, ilha]); F = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]]])
        fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
        if N is None: N = np.zeros_like(V); [np.add.at(N, F[:, i], fn) for i in range(3)]; N = unis(N)
        bom = np.linalg.norm(fn, axis=1) > 1e-12; F, uv, ilha = F[bom], np.asarray(uv, float)[bom], np.asarray(ilha)[bom]; W = np.asarray(W, float)
        self.pecas.append(dict(nome=nome, V=V, F=F, uv=uv, ilha=ilha, lugar=np.asarray(lugar, float), W=W, N=N, tinta=tinta or nome, cava=np.zeros(len(V)) if cava is None else cava, formas=formas or {})); return self.pecas[-1]


class Pesos:
    """Os pesos do corpo de dia, copiados do ponto mais próximo da roupa dele e alisados na malha nova."""
    def __init__(self, D, usa):
        self.D = D; b = D['W'][:, [i for i, n in enumerate(D['nomes']) if any(t in n for t in ('Arm', 'Hand', 'ante', 'braco', 'cotov', 'punho', 'dedo', 'poleg'))]].sum(1)[D['F']].mean(1); f = D['F'][usa]; b = b[usa]
        self.F, self.arv = {}, {}
        for k, m in (('tudo', b > -1), ('manga', b > .55), ('tronco', b < .25)): self.F[k] = f[m]; self.arv[k] = BVHTree.FromPolygons(D['P'].tolist(), f[m].tolist())

    def blusa(self, P, V, F, voltas=8):
        """P: o lugar no pano. Embaixo da axila a manga encosta no tronco: ali cada um copia só do seu, ou a lateral da blusa andaria com o antebraço."""
        q = suave(.800, .850, P[:, 2])[:, None]; m = suave(-.004, .004, np.abs(P[:, 0]) - costura(P[:, 2]))[:, None]; baixo = self.de(P, None, 0, 'manga') * m + self.de(P, None, 0, 'tronco') * (1 - m); return alisa(self.de(P, None, 0) * q + baixo * (1 - q), V, F, voltas)


    def de(self, V, F, voltas=6, quem='tudo'):
        P, W, FF, arv = self.D['P'], self.D['W'], self.F[quem], self.arv[quem]; R = np.zeros((len(V), W.shape[1]))
        for i, v in enumerate(V):
            p, _, t, _ = arv.find_nearest(Vector(v)); T = P[FF[t]]; b = np.clip(np.linalg.lstsq(np.vstack([T.T, np.ones(3) * .3]), np.append(p, .3), rcond=None)[0], 0, 1); R[i] = (b / b.sum()) @ W[FF[t]]
        return alisa(R, V, F, voltas) if voltas else R


def arestas(F): e = np.sort(np.concatenate([F[:, [i, (i + 1) % F.shape[1]]] for i in range(F.shape[1])]), 1); return np.unique(e, axis=0, return_counts=True)


def alisa(X, V, F, voltas, fator=.5, solto=None):
    e, _ = arestas(F); a, b = e.T; w = 1 / np.maximum(np.linalg.norm(V[a] - V[b], axis=1), 1e-3); den = np.maximum(np.bincount(a, w, len(V)) + np.bincount(b, w, len(V)), 1e-9); X = np.array(X, float); um = X.ndim == 1; X = X[:, None] if um else X; k = 1. if solto is None else np.asarray(solto, float)[:, None]
    for _ in range(voltas): S = np.zeros_like(X); np.add.at(S, a, X[b] * w[:, None]); np.add.at(S, b, X[a] * w[:, None]); X = X + fator * k * (S / den[:, None] - X)
    return X[:, 0] if um else X


def normais(V, F):
    F = F if F.shape[1] == 3 else np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]]]); f = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); N = np.zeros_like(V); [np.add.at(N, F[:, i], f) for i in range(3)]; return unis(N)


def abre(V, F, ilha):
    """UV sem esticar, ilha por ilha (o corte é onde a ilha muda), em metros."""
    o = malha('abre', V, F); me = o.data; e, _ = arestas(F); liga = {}
    for f, k in zip(F.tolist(), ilha.tolist()):
        for i in range(len(f)): liga.setdefault(tuple(sorted((f[i], f[(i + 1) % len(f)]))), set()).add(k)
    for q in me.edges: q.use_seam = len(liga[tuple(sorted(q.vertices))]) > 1
    me.uv_layers.new(name='u'); ativa(o); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=.001); bpy.ops.object.mode_set(mode='OBJECT'); a = np.zeros(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', a); u = a.reshape(-1, F.shape[1], 2).astype(float); bpy.data.objects.remove(o)
    for k in np.unique(ilha):
        m = ilha == k; T, U = V[F[m]], u[m]; at = np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1).sum(); au = np.abs(np.cross(U[:, 1] - U[:, 0], U[:, 2] - U[:, 0])).sum(); u[m] *= np.sqrt(at / max(au, 1e-12))
    return u


def anel(P, c, eixo, ref, n, macio=6):
    """A boca do pano vira uma volta lisa de n pontos em torno do eixo."""
    e = uni(eixo); x = uni(np.asarray(ref, float) - np.dot(ref, e) * e); y = np.cross(e, x); d = P - c; a = np.arctan2(d @ y, d @ x); r = np.hypot(d @ x, d @ y); h = d @ e; g = np.linspace(0, 2 * np.pi, n, endpoint=False); o = np.argsort(a); a, r, h = a[o], r[o], h[o]; A = np.concatenate([a - 2 * np.pi, a, a + 2 * np.pi]); R, Hh = np.interp(g, A, np.tile(r, 3)), np.interp(g, A, np.tile(h, 3))
    for _ in range(macio): R = .5 * R + .25 * (np.roll(R, 1) + np.roll(R, -1)); Hh = .5 * Hh + .25 * (np.roll(Hh, 1) + np.roll(Hh, -1))
    fora = np.cos(g)[:, None] * x + np.sin(g)[:, None] * y; return c + R[:, None] * fora + Hh[:, None] * e, fora, e


def faixa(L, fora, eixo, perfil):
    """Uma tira em volta da boca: perfil = [(para fora, ao longo do eixo)]. Devolve pontos, quadros, uv em metros."""
    n, m = len(L), len(perfil); pf = np.array(perfil, float); V = (L[None] + pf[:, 0, None, None] * fora[None] + pf[:, 1, None, None] * np.asarray(eixo)[None, None]).reshape(-1, 3); passo = np.linalg.norm(np.roll(L, -1, 0) - L, axis=1); u = np.concatenate([[0], np.cumsum(passo)]); v = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(pf, axis=0), axis=1))]); F, U = [], []
    for i in range(m - 1):
        for j in range(n): k = (j + 1) % n; F.append((i * n + j, i * n + k, (i + 1) * n + k, (i + 1) * n + j)); U.append(((u[j], v[i]), (u[j + 1], v[i]), (u[j + 1], v[i + 1]), (u[j], v[i + 1])))
    F, U = np.array(F), np.array(U); f = V[F]; vira = (np.cross(f[:, 1] - f[:, 0], f[:, 3] - f[:, 0]) * np.tile(fora, (m - 1, 1))).sum(1)[:n * 2].sum() < 0
    if vira: F, U = F[:, ::-1], U[:, ::-1]
    return V, F, U, np.stack([np.tile(u[:-1], m), np.repeat(v, n), np.zeros(n * m)], 1)


def reduz(V, F, alvo, solto=None):
    """Menos triângulos onde o pano é liso; solto (0 a 1) pede mais malha; nunca trava de todo, ou o resto da peça ficaria grosso demais."""
    o = malha('r', V, F); m = o.modifiers.new('d', 'DECIMATE'); m.use_collapse_triangulate = True
    if solto is not None:
        g = o.vertex_groups.new(name='g')
        for i, w in enumerate(np.clip(1 - np.asarray(solto), .22, 1)): g.add([i], float(w), 'REPLACE')
        m.vertex_group = 'g'; m.vertex_group_factor = 1.2
    m.ratio = min(1, alvo / (2 * len(F) if F.shape[1] == 4 else len(F))); ativa(o); bpy.ops.object.modifier_apply(modifier='d'); P = pontos(o.data); T = np.array([p.vertices[:] for p in o.data.polygons]); bpy.data.objects.remove(o); return P, T


def leva(Pa, Fa, campos, Q):
    """Valores da malha cheia nos pontos da leve."""
    Fa = Fa if Fa.shape[1] == 3 else np.concatenate([Fa[:, [0, 1, 2]], Fa[:, [0, 2, 3]]]); arv = BVHTree.FromPolygons(Pa.tolist(), Fa.tolist()); S = [np.zeros((len(Q),) + c.shape[1:]) for c in campos]
    for i, q in enumerate(Q):
        p, _, t, _ = arv.find_nearest(Vector(q)); T = Pa[Fa[t]]; b = np.clip(np.linalg.lstsq(np.vstack([T.T, np.ones(3) * .3]), np.append(p, .3), rcond=None)[0], 0, 1); b /= b.sum()
        for s, c in zip(S, campos): s[i] = b @ c[Fa[t]]
    return S


# ==================================================================================================== roupa
def costura(z): return np.where(z > .80, .117 + (.94 - z) * .04, .1226 + (.80 - z) * .45)


def no_braco(P):
    """De que lado é a manga (0 = tronco), e a distância ao longo do braço a partir da costura do ombro."""
    sg = np.sign(P[:, 0]); x, z = np.abs(P[:, 0]), P[:, 2]; m = (x > costura(z)) & (z > .60); t = np.zeros(len(P))
    for s in (1, -1): b, c, d = map(np.array, BRACO[s][1:]); e1, e2 = uni(c - b), uni(d - c); L = np.linalg.norm(c - b); t1, t2 = (P - b) @ e1, L + (P - c) @ e2; k = sg == s; q = suave(-.02, .02, (P - c) @ uni(e1 + e2)); t[k] = (t1 * (1 - q) + t2 * q)[k]
    return np.where(m, sg, 0), t


def assenta(R, k):
    """Junta a queda (em parte: o pano de algodão é macio, não cortina) e separa a barra da blusa do cós da calça."""
    P, Q, F = R[k + 'P'], R[k + 'Q'], R[k + 'F']; V = P + (Q - P) * .85; V = alisa(V, V, F, 7 if k == 'b' else 4, .5); z = V[:, 2]; c = np.array((0, -.028)); f = np.ones(len(z)) if k == 'b' else 1 - .085 * suave(.635, .672, z) - .20 * suave(.680, .705, z)
    if k == 'c': atras = suave(-.02, .04, V[:, 1]) * morro(z - .370, .075); V[:, 1] -= .012 * atras        # menos pano na curva de trás do joelho
    if k == 'c':        # o pano que escorreu sobre o elástico sobe de volta, aos poucos: com um degrau, ele se dobrava em cima de si mesmo e virava um pontinho escuro na canela
        V[:, 2] += np.maximum(TORNOZELO + .8 * (P[:, 2] - TORNOZELO) - V[:, 2], 0) * suave(.32, .20, P[:, 2]); m = suave(.127, .140, P[:, 2]) * suave(.34, .26, P[:, 2]); V = V + (alisa(V, V, F, 12, .5) - V) * m[:, None]
    if k == 'b':
        perto = suave(BARRA + .020, BARRA + .004, P[:, 2]) * (no_braco(P)[0] == 0) + suave(.045, .012, np.linalg.norm(P - GOLA[0], axis=1) - .05); W = alisa(V, V, F, 45, .5); d = W - V; d[P[:, 2] < BARRA + .05, 2] = 0; V = V + d * np.clip(perto, 0, 1)[:, None]; z = V[:, 2]
    V[:, :2] = c + (V[:, :2] - c) * f[:, None]
    if k == 'b': V[:, :2] += unis(V[:, :2] - c) * (SOBRA * suave(BARRA + .030, BARRA + .006, P[:, 2]) * (no_braco(P)[0] == 0))[:, None]        # o pano sai por cima da barra e acaba numa beira lisa
    return P, V + normais(alisa(V, V, F, 6), F) * vincos(k, P)[:, None], F, V


def crista(x): return 2 * (.5 - .5 * np.cos(2 * np.pi * x)) ** .80 - 1        # vale mais fino nos inteiros, crista redonda no meio
def morro(v, r): return np.exp(-(v / r) ** 2)


def vincos(k, P, tinta=False):
    """As dobras que a queda não faz, porque ela cai com o corpo esticado: onde a junta dobra, onde o elástico junta o pano e onde ele sobra. Em metros, para fora. Poucas, largas e
    desencontradas: cada uma nasce num lado e morre no outro. A mesma conta dá a sombra delas na pintura (tinta): só as que dobram a junta aparecem forte."""
    junta, leve, franze = (1.25, .30, 0.) if tinta else (1., 1., 1.); P = np.asarray(P, float); x, y, z = np.moveaxis(P, -1, 0); h = np.zeros(P.shape[:-1])
    if k == 'b':
        sg, _ = no_braco(P); tronco = suave(.004, -.012, np.abs(x) - costura(z))
        for s in (1, -1):
            b, c, d = map(np.array, BRACO[s][1:]); e1, e2 = uni(c - b), uni(d - c); Lf = np.linalg.norm(d - c); q = suave(-.03, .03, (P - c) @ uni(e1 + e2)); ax = unis(e1 * (1 - q)[..., None] + e2 * q[..., None]); T = (P - c) @ e1 * (1 - q) + (P - c) @ e2 * q; r = unis(P - c - T[..., None] * ax); frente = unis(np.array((0, -1., 0)) - ax * -ax[..., 1:2]); co = (r * frente).sum(-1); an = np.arctan2((r * np.cross(ax, frente)).sum(-1), co); m = sg == s
            for t0, a0, amp, larg in ((.0, .0, .0052, .0105), (-.026, .50, .0036, .0100), (.027, -.45, .0036, .0100)): v = T - t0 - .010 * (1 - np.cos(an - a0)) * np.sign(-t0 + 1e-9) * (t0 != 0); h += junta * m * amp * suave(-.25, .80, np.cos(an - a0)) * (morro(v - larg * 1.25, larg) + morro(v + larg * 1.25, larg) - 1.45 * morro(v, larg * .62)) * .62
            # as largas: saem da dobra do cotovelo e dão meia volta no braço, em diagonal, uma para cima e duas para baixo
            for t0, a0, inc, amp in ((-.050, 1.15, .020, .0066), (.050, 1.0, -.022, .0070), (.083, -1.5, .018, .0056), (-.080, -1.3, -.016, .0050)): g = (an - a0 * s + np.pi) % (2 * np.pi) - np.pi; v = T - t0 - inc * g * s; h += (.75 if tinta else 1.) * m * amp * suave(1.75, .55, np.abs(g)) * (.62 * morro(v - .0165, .0120) + .50 * morro(v + .0165, .0120) - morro(v, .0085))
            for t0, a0, amp in ((.905, 2.2, .0040), (.80, -.6, .0034), (.69, 1.2, .0026)): v = T - (t0 * Lf + .008 * np.sin(an - a0 * s)); h += m * amp * suave(-.75, .55, np.cos(an - a0 * s)) * (morro(v, .0088) - .85 * morro(v - .0135, .0055))
            for th0, amp in ((2.5, .0032), (3.35, .0036), (1.75, .0024)): v = np.stack([x - s * .126, z - .838], -1); u = np.array((np.cos(th0) * s, np.sin(th0))); la = v @ u; at = v @ np.array((-u[1], u[0])); h -= leve * amp * morro(at, .0042 + .06 * np.clip(la, 0, .1)) * suave(.006, .022, la) * suave(.082, .040, la) * suave(.010, .030, np.abs(y + .012)) * (x * s > 0)
        for x0, z0, giro_, comp, amp in ((-.045, .722, .10, .085, .0050), (.060, .738, -.16, .075, .0044), (.0, .764, .06, .060, .0028), (-.085, .752, -.30, .050, .0030), (.10, .716, .22, .055, .0036)):
            v = z - z0 - giro_ * (x - x0) + 1.2 * (x - x0) ** 2; h += .30 * tronco * amp * morro(x - x0, comp) * (.62 * morro(v - .0115, .0098) - morro(v, .0058)) * (1 if comp > .07 else suave(.03, -.03, y + .02))
        az = np.arctan2(x, -(y + .028)); h += franze * tronco * .0021 * np.sin(az * 15 + .9 * np.sin(az * 3)) * suave(.722, .700, z) * suave(.681, .692, z)
    else:
        for s, kx in ((1, .0705), (-1, -.0750)):
            m = (x * s > 0) & (z < .52); an = np.arctan2((x - kx) * s, y + .022); T = z - .376; pe = m * suave(.121, .134, z)
            for t0, a0, amp, larg in ((.0, .0, .0018, .0140), (.035, .5, .0016, .0130), (-.034, -.45, .0016, .0130)): v = T - t0 + .012 * (1 - np.cos(an - a0)) * np.sign(t0); h += junta * m * amp * suave(-.25, .80, np.cos(an - a0)) * (morro(v - larg * 1.25, larg) + morro(v + larg * 1.25, larg) - 1.45 * morro(v, larg * .62)) * .62
            if not tinta: h -= m * .0045 * morro(T + .002, .0170) * suave(-.066, -.048, y) * suave(.030, .012, y)        # dos lados do joelho o pano entra: ao dobrar, a prega fecha por cima deste sulco
            for z0, a0, amp in ((.143, 2.6, .0032), (.170, .3, .0032), (.202, -2.0, .0026)): v = z - (z0 + .009 * np.sin(an - a0 * s)); h += leve * pe * amp * suave(-.80, .50, np.cos(an - a0 * s)) * (morro(v, .0110) - .70 * morro(v + .0170, .0080))
            for z0, inc, comp, amp in ((.628, .52, .060, .0052), (.600, .30, .052, .0044), (.572, .10, .040, .0032)): xs = s * x; v = z - (z0 + inc * (xs - .070)); h += leve * (x * s > 0) * amp * morro(xs - .072, comp * .8) * suave(-.02, -.055, y) * suave(.008, .030, xs) * (.60 * morro(v - .0120, .0100) + .3 * morro(v + .0120, .0100) - morro(v, .0060))
            h -= leve * (x * s > 0) * .0034 * morro(z - .546 - .10 * (np.abs(x) - .06), .0120) * suave(.03, .055, y) * suave(.012, .03, np.abs(x))
    return h


def _riscos():
    """Os traços da calça: (carta, lado, giro do centro, três pontos em metros, meia largura, fundo, tinta). Cartas: 'f' e 't' = de frente e de trás, para fora do meio e altura; 'p' = volta da
    perna (0 atrás, + para fora) e altura; 'c' = volta do corpo (0 na frente) e altura. Cada lado é um pouco diferente do outro."""
    # as da virilha descem para as coxas, começam a uns 3 cm do meio e as de cima são só tinta: sentado, o colo se fecha acima disso, e ali qualquer traço vira risco ou mancha
    L = [('f', 1, 0, ((.028, .526), (.064, .522), (.106, .474)), .0078, 0., .74), ('f', 1, 0, ((.020, .508), (.036, .476), (.038, .420)), .0066, .0018, .70), ('f', -1, 0, ((.030, .537), (.068, .545), (.116, .522)), .0074, 0., .68), ('f', -1, 0, ((.020, .500), (.032, .476), (.033, .432)), .0062, .0018, .62)]
    L += [('t', 1, 0, ((.004, .534), (.046, .514), (.094, .528)), .0064, .0026, .62), ('t', -1, 0, ((.004, .533), (.036, .516), (.076, .516)), .0064, .0026, .62)]
    L += [('p', 1, 0., ((-.050, .392), (.004, .380), (.058, .410)), .0062, 0., .72), ('p', 1, 0., ((-.044, .350), (-.012, .357), (.022, .346)), .0050, 0., .50), ('p', -1, 0., ((-.052, .404), (-.004, .378), (.048, .384)), .0062, 0., .72), ('p', -1, 0., ((-.006, .352), (.026, .356), (.054, .340)), .0050, 0., .50)]
    for s, d in ((1, 0.), (-1, 1.)): L += [('p', s, 3.05 - .5 * d, ((-.052, .182 - .010 * d), (-.006, .150), (.050, .168 + .012 * d)), .0062, .0032, .78), ('p', s, 1.45 + .3 * d, ((-.042, .154), (.004, .165), (.046, .197)), .0060, .0032, .70), ('p', s, -.35 - .3 * d, ((-.050, .190 - .014 * d), (.0, .158), (.050, .156 + .014 * d)), .0060, .0032, .74)]
    # o franzido do cós: fundo só atrás; na frente, tinta curta, que sentado some debaixo da barra
    for a, z, k in ((-2.95, .604, 1), (-2.42, .622, 1), (-1.98, .606, 1), (-1.50, .636, 0), (-1.02, .646, 0), (-.56, .650, 0), (-.16, .645, 0), (.33, .651, 0), (.84, .644, 0), (1.33, .638, 0), (1.80, .620, 1), (2.22, .602, 1), (2.70, .618, 1)): L.append(('c', 0, a, ((.0, .700), (.001, .670), (.004 * np.sin(a * 5), z)), .0050, .0018 * k, .55))
    return L


def riscos(P):
    """(relevo em metros, sombra de 0 a 1) dos traços da calça em cada ponto do pano."""
    P = np.asarray(P, float); forma = P.shape[:-1]; x, y, z = P.reshape(-1, 3).T; h, som = np.zeros(len(x)), np.zeros(len(x)); volta = lambda a: (a + np.pi) % (2 * np.pi) - np.pi; q = np.linspace(0, 1, 25)[:, None]
    for carta, s, a0, pts, w, fundo, tinta in _riscos():
        if carta in 'ft': u = s * x + .002 * s; tem = suave(-.015, -.045, y) if carta == 'f' else suave(.010, .030, y)
        elif carta == 'p': u = volta(np.arctan2((x - (.0705 if s > 0 else -.0750)) * s, y + .022) - a0) * .055; tem = (x * s > 0) * 1.
        else: u = volta(np.arctan2(x, -(y + .028)) - a0) * .118; tem = np.ones(len(x))
        a, b, c = map(np.array, pts); C = (1 - q) ** 2 * a + 2 * q * (1 - q) * b + q ** 2 * c; k = np.where((tem > 0) & (u > C[:, 0].min() - 5 * w) & (u < C[:, 0].max() + 5 * w) & (z > C[:, 1].min() - 5 * w) & (z < C[:, 1].max() + 5 * w))[0]
        if not len(k): continue
        X = np.stack([u[k], z[k]], 1); melhor, ql, sd = np.full(len(k), 9.), np.zeros(len(k)), np.zeros(len(k))
        for i in range(24):
            e = C[i + 1] - C[i]; tt = np.clip((X - C[i]) @ e / (e @ e), 0, 1); r = X - C[i] - tt[:, None] * e; d = np.hypot(*r.T); m = d < melhor; melhor[m] = d[m]; ql[m] = (i + tt[m]) / 24; sd[m] = np.sign(e[0] * r[m, 1] - e[1] * r[m, 0])
        pf = suave(-.35, .12, ql) * suave(1., .30, ql) if carta in 'ft' else suave(1., .35, ql) if carta == 'c' else suave(0, .35, ql) * suave(1., .65, ql); lg = w * (.45 + .55 * pf); d = melhor * sd
        h[k] += tem[k] * fundo * pf * (.55 * morro(d - 2. * w, 1.4 * w) + .40 * morro(d + 2. * w, 1.4 * w) - morro(d, lg)); som[k] = np.maximum(som[k], tem[k] * tinta * suave(0, .25, pf) * (.35 + .65 * pf) * (suave(1.15 * lg, .25 * lg, melhor) if carta == 'c' else suave(.55 * lg, .10 * lg, d) * suave(-1.9 * lg, -.35 * lg, d)))        # em cima a sombra acaba seca, embaixo ela se desfaz
    h += .0022 * morro(z - .150, .013); h *= (1 - suave(.640, .662, z)) * np.maximum(suave(.022, .040, np.abs(x)), suave(.44, .38, z))        # debaixo da barra da blusa a calça não engrossa, nem entre as pernas: andando, uma coxa entraria na outra
    return (h * suave(.122, .136, z)).reshape(forma), som.reshape(forma)


def alinha(p):
    """O lugar no pano de cada ponto da blusa e da calça, para a listra, a dobra pintada e a estrela: o lugar de verdade mais a diferença até o pano, alisada na malha. A altura anda lisa, e a beira da listra também."""
    V, F = p['V'], p['F']; p['lugar'] = V + alisa(p['lugar'] - V, V, F, 60)


def rega(V, F, escalas=((6, 1.), (24, .6))):
    """Quanto cada ponto está no fundo (-) ou na crista (+) da dobra, em mm."""
    N = normais(V, F); s = np.zeros(len(V))
    for voltas, peso in escalas: s += peso * ((V - alisa(V, V, F, voltas)) * N).sum(1) * 1000
    return s


OSSO = {}


def reparte(x): return np.clip(1 - 2 * x, 0, 1), 1 - np.abs(2 * x - 1), np.clip(2 * x - 1, 0, 1)


def teto_da_prega(u, r, graus):
    """O maior peso do osso de um lado, a u do plano da prega e r para dentro. Duas contas: o ponto não passa do plano, e o pano da lateral não se dobra por cima dele mesmo
    (quem está mais para dentro continua mais para dentro): por isso o peso já começa a ceder na lateral, antes da dobra."""
    c, s = math.cos(math.radians(graus / 2)), math.sin(math.radians(graus / 2)); U, R = np.linspace(0, .32, 65), np.arange(-.080, .1501, .002); d = R[1] - R[0]; T = np.zeros((len(U), len(R)))
    for i, a in enumerate(np.maximum(U, 1e-4)):
        resto = min(.35 * a, .05 * a + .0035); teto = np.minimum((a - resto) / (a * (1 - c) + np.maximum(R, 0) * s + 1e-9), 1); T[i, -1] = teto[-1]
        for j in range(len(R) - 2, -1, -1): w = T[i, j + 1]; k = a * s - R[j] * (1 - c); T[i, j] = min(teto[j], w + d * max(.85 - w * (1 - c), .05) / k if k > 1e-4 else 1)
    a, b = np.clip(u / (U[1] - U[0]), 0, len(U) - 1.001), np.clip((r - R[0]) / d, 0, len(R) - 1.001); i, j = a.astype(int), b.astype(int); a, b = a - i, b - j; return (T[i, j] * (1 - b) + T[i, j + 1] * b) * (1 - a) + (T[i + 1, j] * (1 - b) + T[i + 1, j + 1] * b) * a


def prega(W, P, nomes, pivo, d1, d2, dentro, A, meia, B, graus, solto=None):
    """A dobra de dentro da junta sem um lado atravessar o outro. Nos eixos da meia-junta, o plano que corta o ângulo ao meio passa pelo osso; um ponto do lado de cima, a h do osso e r
    para dentro da dobra, cai em  h (cos g/2) - r (sen g/2)  se for todo do osso de cima e em h se for todo da meia-junta. A conta dá o maior peso que o deixa do lado dele do plano:
    o pano dos dois lados se deita um contra o outro, com um resto de distância que cresce ao se afastar da prega. graus: o giro a partir do repouso (a perna já nasce dobrada uns 21)."""
    e = uni(uni(d1) + uni(d2)); x = np.asarray(dentro, float); x = uni(x - (x @ e) * e); u, r = (P - pivo) @ e, (P - pivo) @ x; teto = teto_da_prega(np.abs(u), r, graus)
    if solto is not None: teto = teto + (1 - teto) * solto
    W = W.copy(); j = nomes.index(meia); ia, ib = [nomes.index(n) for n in A], [nomes.index(n) for n in B]; cima = suave(.006, -.006, u); k = suave(-.015, .012, r)
    for ii, lado in ((ia, cima), (ib, 1 - cima)):        # do lado de lá do plano, dentro da dobra, este osso não manda nada
        q = W[:, ii].sum(1); total = q + W[:, j] + W[:, ib if ii is ia else ia].sum(1); lim = total * teto * (lado * k + 1 - k); f = np.where(q > lim, lim / np.maximum(q, 1e-9), 1); W[:, j] += q * (1 - f); W[:, ii] *= f[:, None]
    return W


def prega_joelhos(W, P, nomes):
    for l, ing in (('E', 'Left'), ('D', 'Right')):
        a, b, d = (OSSO[ing + k][0] for k in ('UpLeg', 'Leg', 'Foot')); W = prega(W, P, nomes, b, b - a, d - b, (0, 1, 0), [ing + 'UpLeg'], 'zx_joelho_' + l, [ing + 'Leg'], 122, np.maximum(suave(.190, .135, P[:, 2]), suave(.53, .60, P[:, 2])))
    return W


def prega_cotovelos(W, P, nomes):
    for l, ing in (('E', 'Left'), ('D', 'Right')):
        a, b, d = (OSSO[ing + k][0] for k in ('Arm', 'ForeArm', 'Hand')); W = prega(W, P, nomes, b, b - a, d - b, (0, -1, 0), [ing + 'Arm'] + ['zx_braco%d_%s' % (i, l) for i in range(3)], 'zx_cotovelo_' + l, [ing + 'ForeArm'] + ['zx_ante%d_%s' % (i, l) for i in range(3)], 108)
    return W


def passa(P, T, W, N, nomes, pivo, d1, d2, dentro, A, meia, B, graus, voltas=14, limite=.0055):
    """Passa a prega a ferro com a junta dobrada: dobra a peça, alisa só o miolo da prega e desfaz a dobra. As farpas que a malha faria lá dentro somem, e em repouso
    a mudança é de poucos milímetros."""
    e = uni(uni(d1) + uni(d2)); x = np.asarray(dentro, float); x = uni(x - (x @ e) * e); n = np.cross(x, e); I = np.stack([e, x, n]); X = (P - pivo) @ I.T; g = math.radians(graus / 2); c, s = math.cos(g), math.sin(g); RA, RB = np.array([[c, s, 0], [-s, c, 0], [0, 0, 1.]]), np.array([[c, -s, 0], [s, c, 0], [0, 0, 1.]])
    wa, wb = (W[:, [nomes.index(k) for k in q]].sum(1) for q in (A, B)); M = wa[:, None, None] * RA + wb[:, None, None] * RB + (1 - wa - wb)[:, None, None] * np.eye(3); junta = wa + wb + W[:, nomes.index(meia)]
    m = suave(.078, .036, np.abs(X[:, 0])) * suave(-.046, -.008, X[:, 1]) * suave(.5, .9, junta); Q = np.einsum('nij,nj->ni', M, X); S = alisa(Q, Q, T, voltas, .5, m); D = np.linalg.solve(M + 1e-4 * np.eye(3), S - Q); L = np.linalg.norm(D, axis=1, keepdims=True); D = D * np.minimum(1, limite / np.maximum(L, 1e-9)); V = P + D @ I
    return V, unis(N * (1 - m[:, None]) + normais(V, T) * m[:, None])


# onde ficam o quadril, a coluna e as coxas na pose de pernas cruzadas (giro em linhas, depois o deslocamento), a partir do repouso
SENTADO = {'Hips': (1, 0, 0, 0, 0.9925, 0.1219, 0, -0.1219, 0.9925, 0, -0.0604, -0.5497), 'Spine02': (1, 0, 0, 0, 0.9962, -0.0872, 0, 0.0872, 0.9962, 0, 0.0998, -0.5511),
           'Spine01': (1, 0, 0, 0, 0.9613, -0.2756, 0, 0.2756, 0.9613, 0, 0.2576, -0.5209), 'Spine': (1, 0, 0, 0, 0.9205, -0.3907, 0, 0.3907, 0.9205, 0, 0.3625, -0.4833),
           'zx_quadril_E': (0.8413, -0.5374, 0.0592, 0.222, 0.4432, 0.8685, -0.4929, -0.7175, 0.4921, -0.0341, -0.5458, -0.2157), 'zx_quadril_D': (0.8474, 0.5228, -0.093, -0.198, 0.4736, 0.8582, 0.4927, -0.7088, 0.5049, 0.054, -0.5408, -0.2179),
           'LeftUpLeg': (0.5297, -0.7744, -0.346, -0.0904, -0.4572, 0.8848, -0.8433, -0.4374, -0.3122, 0.2341, -0.5485, 0.31), 'RightUpLeg': (0.5407, 0.794, 0.278, 0.1096, -0.3942, 0.9125, 0.8341, -0.4629, -0.3001, -0.1958, -0.5642, 0.3121),
           'zx_joelho_E': (0.5056, -0.7057, 0.4963, -0.0642, 0.5429, 0.8374, -0.8604, -0.4553, 0.2291, -0.0751, -0.4749, 0.1078), 'zx_joelho_D': (0.5279, 0.7807, -0.3344, 0.0713, 0.3516, 0.9334, 0.8463, -0.5166, 0.1299, 0.0347, -0.5321, 0.1468)}


def passa_sentado(P, T, W, N, nomes, onde, voltas=10, limite=.006):
    """O mesmo ferro na cintura e na virilha, com ele sentado de pernas cruzadas: a sobra do pano faz uma dobra redonda, e não um amassado."""
    M, t, tem = np.zeros((len(P), 3, 3)), np.zeros((len(P), 3)), np.zeros(len(P))
    for b, a in SENTADO.items(): w = W[:, nomes.index(b)]; a = np.array(a); M += w[:, None, None] * a[:9].reshape(3, 3); t += w[:, None] * a[9:]; tem += w
    m = onde * suave(.55, .85, tem); M[tem < .5] = np.eye(3); Q = np.einsum('nij,nj->ni', M, P) + t; S = alisa(Q, Q, T, voltas, .5, m); D = np.linalg.solve(M + 1e-3 * np.eye(3), S - Q); L = np.linalg.norm(D, axis=1, keepdims=True); V = P + D * np.minimum(1, limite / np.maximum(L, 1e-9)); return V, unis(N * (1 - m[:, None]) + normais(V, T) * m[:, None])


def pregas(P, T, W, N, nomes, joelhos):
    for l, ing in (('E', 'Left'), ('D', 'Right')):
        if joelhos: a, b, d = (OSSO[ing + k][0] for k in ('UpLeg', 'Leg', 'Foot')); P, N = passa(P, T, W, N, nomes, b, b - a, d - b, (0, 1, 0), [ing + 'UpLeg'], 'zx_joelho_' + l, [ing + 'Leg'], 119)
        else: a, b, d = (OSSO[ing + k][0] for k in ('Arm', 'ForeArm', 'Hand')); P, N = passa(P, T, W, N, nomes, b, b - a, d - b, (0, -1, 0), [ing + 'Arm'] + ['zx_braco%d_%s' % (i, l) for i in range(3)], 'zx_cotovelo_' + l, [ing + 'ForeArm'] + ['zx_ante%d_%s' % (i, l) for i in range(3)], 97, 6)
    return P, N


def pesos_perna(P, nomes):
    """Pesos próprios da calça. Os de dia levam a meia-junta do quadril até o joelho (herança da malha original), e com as pernas cruzadas a coxa virava papel: aqui a dobra do
    quadril fica entre o cós e um palmo de coxa, a do joelho em volta do joelho, e cada perna é só dela."""
    W = np.zeros((len(P), len(nomes))); c = nomes.index; x, y, z = P.T; lado = suave(-.014, .014, x - OSSO['Hips'][0][0] * .5) * suave(.50, .54, z) + (x > 0) * (1 - suave(.50, .54, z))
    for l, ing, sg in (('E', 'Left', 1), ('D', 'Right', -1)):
        parte_ = lado if sg > 0 else 1 - lado; a, b, d = (OSSO[ing + k][0] for k in ('UpLeg', 'Leg', 'Foot')); d1, d2 = uni(b - a), uni(d - b); s = (a[2] - z) + .30 * (sg * x - .066) - .022 * suave(-.01, .06, y); fr = suave(.0, -.07, y); f0, fm, f1 = reparte(suave(-.055, .105, s) * suave(.656 + .046 * fr, .600 + .038 * fr, z)); u0, um, u1 = reparte(suave(-.052, .052, (P - b) @ uni(d1 + d2))); v0, vm, v1 = reparte(suave(-.020, .020, d[2] - .012 - z))
        W[:, c('Hips')] += parte_ * f0; W[:, c('zx_quadril_' + l)] += parte_ * fm; f = parte_ * f1; W[:, c(ing + 'UpLeg')] += f * u0; W[:, c('zx_joelho_' + l)] += f * um; W[:, c(ing + 'Leg')] += f * u1 * v0; W[:, c('zx_tornozelo_' + l)] += f * u1 * vm; W[:, c(ing + 'Foot')] += f * u1 * v1
    return W


def sem_perna(W, nomes, para=None):
    """Tira das peças de cima (ou da meia) o peso de quadril e coxa que veio da malha de dia."""
    W = W.copy(); j = [i for i, n in enumerate(nomes) if ('UpLeg' in n or 'quadril' in n or 'joelho' in n) or para is None and ('Leg' in n or 'Foot' in n or 'tornozelo' in n) or para is not None and n in ('Hips', 'Spine02')]; q = W[:, j].sum(1); W[:, j] = 0
    if para is None: W[:, nomes.index('Hips')] += q
    else: W /= np.maximum(W.sum(1, keepdims=True), 1e-6)
    return W


def com_o_colo(W, V, nomes, quanto):
    """Ao sentar, o colo sobe até onde a barra da blusa estava: a frente dela vai com a meia-junta do quadril e pousa em cima da coxa, com a sobra fazendo a dobra da barriga. O cós
    da calça, escondido debaixo dela, leva a mesma conta: assim um nunca passa para fora da outra."""
    # a subida começa lá atrás, no lado do corpo, e o peso de coxa que já havia ali sai: senão a barra quebra em V em cima do quadril em vez de fazer um arco
    q = np.asarray(quanto, float)[:, None]; W = W * (1 - q) + sem_perna(W, nomes) * q; k = SOBE * suave(.070, -.135, V[:, 1])[:, None] * q; e = suave(-.05, .05, V[:, 0] - OSSO['Hips'][0][0]); alvo = np.zeros_like(W); alvo[:, nomes.index('zx_quadril_E')], alvo[:, nomes.index('zx_quadril_D')] = e, 1 - e; return W * (1 - k) + alvo * k


def solta_barra(W, P, nomes, V=None):
    """A barra da blusa é de elástico e fica na cintura, acima da dobra da coxa: leva os pesos do pano da calça que está debaixo dela, e o resto do tronco é o do corpo."""
    W = sem_perna(W, nomes); V = P if V is None else V; z = V[:, 2]; k = (suave(.745, .690, z) * (no_braco(P)[0] == 0))[:, None]; W = W * (1 - k) + pesos_perna(V, nomes) * k
    W = com_o_colo(W, V, nomes, suave(.800, .700, z) * (no_braco(P)[0] == 0))
    g = suave(.105, .055, np.linalg.norm(P - GOLA[0], axis=1))[:, None]; topo = np.zeros_like(W); topo[:, nomes.index('Spine')] = 1; return W * (1 - g) + topo * g        # em volta da gola, tudo com o peito: a gola não descola


def pesos_pe(P, nomes, sg):
    """Meia, elástico e a ponta da perna da calça: o que está no elástico é da canela, a dobra do tornozelo é da meia-junta, o resto é do pé."""
    ing, l = ('Left', 'E') if sg > 0 else ('Right', 'D'); W = np.zeros((len(P), len(nomes))); c = nomes.index; a, t = OSSO[ing + 'Foot']; tb = OSSO[ing + 'ToeBase'][0]; d = uni(np.array((0, 0, -1.)) + uni(t - a)); f0, fm, f1 = reparte(suave(-.024, .024, (P - a) @ d + .010) * suave(.101, .084, P[:, 2])); ex = uni((tb - a) * (1, 1, 0)); k = suave(-.012, .020, (P - tb) @ ex)
    W[:, c(ing + 'Leg')] = f0; W[:, c('zx_tornozelo_' + l)] = fm; W[:, c(ing + 'Foot')] = f1 * (1 - k); W[:, c(ing + 'ToeBase')] = f1 * k; return W


def veste(M, R, pesos):
    """Blusa, calça e tudo o que fica em volta das bocas delas."""
    cheia = {}
    for k, nome, alvo in (('b', 'blusa', 5950), ('c', 'calca', 5600)):
        P, V, F, V0 = assenta(R, k); N = unis(normais(V, F) + normais(alisa(V, V, F, 2), F)); cav = rega(V0, F); vi = (vincos(k, P) + (riscos(P)[0] if k == 'c' else 0)) * 1000; e, n = arestas(F); beira = np.unique(e[n == 1]); junta = np.zeros(len(V))
        for a, r in (((.18, 0, .80), .07), ((-.19, 0, .80), .07), ((.07, -.03, .375), .125), ((-.075, -.03, .375), .125), ((.085, .0, .585), .14), ((-.09, .0, .585), .14), ((.262, .004, .712), .05), ((-.268, .004, .708), .05), ((.066, 0, .165), .06), ((-.066, 0, .165), .06)): junta = np.maximum(junta, suave(r, r * .5, np.linalg.norm(P - np.array(a), axis=1)))
        Q, T = reduz(V, F, alvo, (.55 if k == 'b' else .75) * junta + .25 * suave(.3, 1.5, np.abs(cav)) + .35 * suave(.4, 2., np.abs(vi)) + ((.45 * suave(.716, .700, P[:, 2]) + .45 * suave(-.03, -.07, P[:, 1]) * suave(.690, .705, P[:, 2]) * suave(.825, .800, P[:, 2])) * (no_braco(P)[0] == 0) if k == 'b' else .16 * suave(.060, .020, np.abs(P[:, 2] - .374)))); Lg, Nq, Cq = leva(V, F, [P, N, cav], Q); Nq = unis(Nq); C = Lg[T].mean(1)
        if k == 'b': sg, _ = no_braco(C); ilha = np.where(sg == 0, 0, np.where(sg > 0, 2, 4)) + (C[:, 1] > np.where(sg == 0, -.028, -.004)); base = 0
        else: ilha = 10 + (C[:, 0] > 0) * 2 + (C[:, 1] > curva(C[:, 2], (.09, .155, .215, .30, .385, .47, .66), (.003, .001, -.004, -.013, -.022, -.026, -.030)))
        Wq = solta_barra(pesos.blusa(Lg, Q, T), Lg, M.nomes, Q) if k == 'b' else alisa(com_o_colo(pesos_perna(Q, M.nomes), Q, M.nomes, suave(.635, .675, Q[:, 2])), Q, T, 3); Wq = alisa((prega_cotovelos if k == 'b' else prega_joelhos)(Wq, Q, M.nomes), Q, T, 1); Q, Nq = pregas(Q, T, Wq, Nq, M.nomes, k == 'c'); z_ = Q[:, 2]; Q, Nq = passa_sentado(Q, T, Wq, Nq, M.nomes, suave(.688, .704, z_) * suave(.815, .785, z_) * (no_braco(Lg)[0] == 0) if k == 'b' else suave(.44, .50, z_) * suave(.665, .640, z_), *((22, .010) if k == 'b' else (10, .006)))
        if k == 'c': Q2 = Q + Nq * riscos(Lg)[0][:, None]; Nq = unis(Nq + normais(Q2, T) - normais(Q, T)); Q = Q2        # depois do ferro, que apagaria as dobras
        M.poe(nome, Q, T, abre(Q, T, ilha), ilha, Lg, Wq, Nq, cava=Cq); cheia[nome] = (P, V, F, N, cav)
    # bocas
    P, V, F, _, _ = cheia['blusa']; e, n = arestas(F); beira = np.unique(e[n == 1]); B = V[beira]; Bp = P[beira]
    def tira(nome, L, fora, eixo, perfil, ilha, voltas=3):
        Vv, Ff, U, lg = faixa(L, fora, eixo, perfil); Wv = pesos.de(Vv, Ff, voltas); Wv = solta_barra(Wv, Vv, M.nomes) if nome == 'barra' else Wv
        if nome.startswith('torn'): Wv = pesos_pe(Vv, M.nomes, 1 if nome[9:] == '1' else -1)
        if nome == 'gola': Wv = np.zeros_like(Wv); Wv[:, M.nomes.index('Spine')] = 1
        M.poe(nome, Vv, Ff, U, np.full(len(Ff), ilha), lg, Wv)
    def encosta(nome, L, c, eixo, ref, quem):
        """A beira da peça de pano entra na tira."""
        p = next(q for q in M.pecas if q['nome'] == nome); ee, nn = arestas(p['F']); b = np.unique(ee[nn == 1]); b = b[quem(p['lugar'][b])]; e_ = uni(eixo); x = uni(np.asarray(ref, float) - np.dot(ref, e_) * e_); y = np.cross(e_, x); g = lambda X: np.arctan2((X - c) @ y, (X - c) @ x); a = g(L); o = np.argsort(a); A = np.concatenate([a[o] - 2 * np.pi, a[o], a[o] + 2 * np.pi]); p['V'][b] = np.stack([np.interp(g(p['V'][b]), A, np.tile(L[o, i], 3)) for i in range(3)], 1)
    k = (Bp[:, 2] < BARRA + .01) & (np.abs(Bp[:, 0]) < .18); c = np.array((0, -.028, B[k, 2].mean())); L, fora, _ = anel(B[k], c, (0, 0, 1), (0, -1, 0), 46, 8); encosta('blusa', L + np.array((0, 0, -.0015)), c, (0, 0, 1), (0, -1, 0), lambda q: (q[:, 2] < BARRA + .01) & (np.abs(q[:, 0]) < .18))
    tira('barra', L - fora * SOBRA, fora, (0, 0, -1), [(-.006, -.008), (.0005, -.0050), (.0040, -.0010), (.0050, .008), (.0050, .017), (.0034, .0215), (-.0008, .0220), (-.0040, .017), (-.0050, .004)], 20)
    k = np.linalg.norm(Bp - GOLA[0], axis=1) < .10; c = B[k].mean(0); L, fora, e_ = anel(B[k], c, GOLA[1], (0, -1, 0), 44, 10); encosta('blusa', L, c, GOLA[1], (0, -1, 0), lambda q: q[:, 2] > .93)
    tira('gola', L, fora, e_, [(.0058, -.0040), (.0062, -.0008), (.0042, .0042), (.0008, .0082), (-.0030, .0102), (-.0062, .0092), (-.0068, .0050), (-.0040, -.0060)], 21)
    for sg in (1, -1):
        a, d = map(np.array, BRACO[sg][2:]); ex = uni(d - a); k = np.linalg.norm(Bp - d, axis=1) < .07; L, fora, _ = anel(B[k], d, ex, (0, -1, 0), 26, 12); encosta('blusa', L, d, ex, (0, -1, 0), lambda q, s=sg: q[:, 0] * s > .2)
        tira('punho%d' % sg, L, fora, ex, [(-.002, -.006), (.0035, -.0035), (.0046, .0005), (.0036, .008), (.0006, .017), (-.0012, .0215), (-.0044, .0225), (-.0068, .019), (-.0080, .012), (-.0125, .006), (-.0190, .002)], 22 + (sg > 0))
    P, V, F, _, _ = cheia['calca']; e, n = arestas(F); beira = np.unique(e[n == 1]); B = V[beira]; Bp = P[beira]
    for sg in (1, -1):
        k = (Bp[:, 2] < TORNOZELO + .02) & (Bp[:, 0] * sg > 0); c = np.array((sg * .0605, .0053, TORNOZELO)); g = np.linspace(0, 2 * np.pi, 28, endpoint=False); fora = np.stack([np.sin(g) * sg, -np.cos(g), 0 * g], 1); L = c + fora * (.0312, .0325, 1); encosta('calca', L, c, (0, 0, -1), (0, -1, 0), lambda q, s=sg: (q[:, 2] < TORNOZELO + .02) & (q[:, 0] * s > 0))
        # o elástico abraça a meia: em toda a volta, 1 mm para dentro dela
        tira('tornozelo%d' % sg, L, fora, (0, 0, -1), [(-.001, -.006), (.0036, -.0030), (.0044, .0010), (.0040, .009), (.0028, .0165), (.0004, .0195), (-.0028, .0196), (-.0056, .0165)], 24 + (sg > 0))
    [alinha(p) for p in M.pecas if p['nome'] in cheia]; return cheia


# (ao longo do pé, meia largura, altura, desvio para o dedão)
PE = [(-.002, .010, .022, 0), (.010, .021, .046, 0), (.032, .0265, .064, 0), (.058, .0265, .062, 0), (.084, .0290, .051, .001), (.108, .0325, .041, .003), (.128, .0325, .034, .005), (.144, .0275, .030, .007), (.156, .0195, .025, .009), (.163, .0080, .015, .010)]


def meias(M, pesos):
    for sg in (1, -1):
        calc, ponta = np.array((sg * .056, .036, 0.)), np.array((sg * .102, -.118, 0.)); ex = uni(ponta - calc); la = np.array((-ex[1], ex[0], 0)) * sg      # la: para o lado do dedão quando negativo
        L = np.array(PE); q = curva(np.linspace(L[0, 0], L[-1, 0], 50), L[:, 0], L); c, s = np.cos(TH), np.sin(TH); r = (np.abs(c) ** 2.5 + np.abs(s) ** 2.5) ** (-1 / 2.5); dentro = -np.sign((la * (sg, 0, 0)).sum()) * la
        A = np.stack([calc + ex * u + (dentro * d)[None] + (w * r * c)[:, None] * la + (.0025 + .006 * suave(.13, .16, u) + h / 2 + h / 2 * r * s)[:, None] * np.array((0, 0, 1.)) for u, w, h, d in q]); t = np.linspace(0, 1, 20)
        P0, P1 = np.array((sg * .0605, .005, .142)), np.array((sg * .0605, .006, .028)); perna = np.stack([P0 + (P1 - P0) * k + np.stack([(.0245 + .003 * k) * c, (.0262 + .0045 * k) * s, 0 * c], 1) for k in t])
        o = une([tubo('pe', A), tubo('c', perna)], 'meia', 1); m = o.data; m.remesh_voxel_size = .0028; ativa(o); bpy.ops.object.voxel_remesh(); d = o.modifiers.new('s', 'SMOOTH'); d.iterations = 9; bpy.ops.object.modifier_apply(modifier='s'); corta(o, (0, 0, .128), (0, 0, 1)); V = pontos(o.data); F = [tuple(p.vertices) for p in o.data.polygons]; F = np.array([(f[0], f[i], f[i + 1]) for f in F for i in range(1, len(f) - 1)]); bpy.data.objects.remove(o)
        # rugas do tornozelo
        N = normais(V, F); pr = np.array((sg * .0605, .006)); az = np.arctan2(V[:, 0] - pr[0], -(V[:, 1] - pr[1])); z = V[:, 2]; ruga = .0015 * crista((z + .005 * np.cos(az * 2 + sg)) / .0135) * suave(.056, .066, z) * suave(.108, .096, z); V = V + N * ruga[:, None]; N = normais(V, F); cav = rega(V, F, ((5, 1.5),))
        Q, T = reduz(V, F, 770); Nq, Cq = leva(V, F, [N, cav], Q); Nq = unis(Nq); C = Q[T].mean(1); fn = np.cross(Q[T[:, 1]] - Q[T[:, 0]], Q[T[:, 2]] - Q[T[:, 0]]); fn = unis(fn); il = 30 + (sg > 0) * 3 + np.where((fn[:, 2] < -.55) & (C[:, 2] < .02), 0, np.where((C - calc) @ la > 0, 1, 2)); lg = np.stack([(Q - calc) @ ex, (Q - calc) @ la, Q[:, 2]], 1); M.poe('meia%d' % sg, Q, T, abre(Q, T, il), il, lg, pesos_pe(Q, M.nomes, sg), Nq, 'meia', Cq)


def botoes(M, cheia):
    """Três botões na frente da blusa, cada um uma pastilha de beira redonda presa ao pano."""
    P, V, F, N, _ = cheia['blusa']; frente = (N[:, 1] < -.5) & (np.abs(P[:, 0]) < .03); b = M.pecas[0]
    for i, z in enumerate((.915, .872, .829)):
        k = np.where(frente)[0]; j = k[np.argmin(np.abs(P[k, 0]) + np.abs(P[k, 2] - z))]; n = unis(alisa(N, V, F, 0)[np.linalg.norm(V - V[j], axis=1) < .012].mean(0)); x = uni(np.cross((0, 0, 1), n)); y = np.cross(n, x); c = V[j] - x * P[j, 0] + y * (z - P[j, 2]) + n * .0009; g = np.linspace(0, 2 * np.pi, 13, endpoint=False); A = [(.0088, -.002), (.0090, .0022), (.0078, .0036), (.0058, .0034), (.0050, .0026)]
        Vv = np.concatenate([c + n * h + r * (np.cos(g)[:, None] * x + np.sin(g)[:, None] * y) for r, h in A] + [(c + n * .0026)[None]]); T, U = [], []; m = 13; uvp = np.concatenate([np.stack([np.cos(g), np.sin(g)], 1) * r_ for r_ in (.0115, .0095, .0078, .0058, .0050)] + [np.zeros((1, 2))])
        for a in range(len(A) - 1): T += [(a * m + q, a * m + (q + 1) % m, (a + 1) * m + (q + 1) % m) for q in range(m)] + [(a * m + q, (a + 1) * m + (q + 1) % m, (a + 1) * m + q) for q in range(m)]
        a = len(A) - 1; T += [(a * m + q, a * m + (q + 1) % m, len(Vv) - 1) for q in range(m)]; T = np.array(T); w = b['W'][np.argmin(np.linalg.norm(b['V'] - c, axis=1))]; M.poe('botao%d' % i, Vv, T, uvp[T], np.full(len(T), 40 + i), np.concatenate([uvp, np.zeros((len(Vv), 1))], 1), np.tile(w, (len(Vv), 1)), tinta='botao')


# ==================================================================================================== cabelo
MX = np.array((.075, .19))
CENTRO, EIXOS = np.array((0, -.011, 1.105)), np.array((.0900, .0945, .1040)); REDEMOINHO = (160., 58.)        # giro (0 na frente, 90 na esquerda da pessoa) e subida, em graus


def rumo(az, el): a, e = np.radians(az), np.radians(el); return np.stack([np.sin(a) * np.cos(e), -np.cos(a) * np.cos(e), np.sin(e)], -1)
def casca(d): r = 1 / np.linalg.norm(d / EIXOS, axis=-1, keepdims=True); return CENTRO + d * r, unis(d / EIXOS ** 2)
def beira_do_bone(az): return np.interp(np.abs((np.asarray(az) + 180) % 360 - 180), (0, 20, 40, 60, 80, 100, 120, 140, 160, 180), (1.168, 1.160, 1.142, 1.130, 1.114, 1.098, 1.088, 1.080, 1.074, 1.071))


def mecha(raiz, ponta, larg, grossa, alto=(.002, .004, .010), volta=0., cai_=0., n=10):
    """Uma mecha grande: nasce na raiz, corre pela cabeça e solta a ponta. alto: distância da casca na raiz, no meio e na ponta; volta: curva para o lado; cai_: quanto a ponta desce."""
    t = np.linspace(0, 1, n) ** .92; a, b = rumo(*raiz), rumo(*ponta); w = np.arccos(np.clip(a @ b, -1, 1)); d = (np.sin((1 - t) * w)[:, None] * a + np.sin(t * w)[:, None] * b) / max(np.sin(w), 1e-6); lado = uni(np.cross(a, b)); d = unis(d + (volta * np.sin(np.pi * t) * (.4 + .6 * t))[:, None] * lado)
    p, nn = casca(d); p = p + curva(t, (0, .5, 1), alto)[:, None] * nn; p[:, 2] -= cai_ * suave(.55, 1, t); T = unis(np.gradient(p, axis=0)); nn = unis(nn - (nn * T).sum(1)[:, None] * T); S = np.cross(T, nn); lw = larg / 2 * np.interp(t, (0, .12, .3, .48, .68, .84, .94, 1), (.50, .74, .97, 1, .80, .50, .24, .015)); h = grossa * np.interp(t, (0, .2, .5, .8, 1), (.55, .9, 1, .72, .04))
    x = np.array((-1, -.62, -.12, .50, 1)); z = np.array((-.10, .66, 1., .62, -.10)); q = [p + S * (xx * lw)[:, None] + nn * (zz * h - (xx * lw) ** 2 / .17)[:, None] for xx, zz in zip(x, z)] + [p - nn * (.55 * h)[:, None]]; V = np.stack(q, 1).reshape(-1, 3); m = 6; ux = np.array((0, .22, .47, .74, 1., 1.5)); F, U = [], []
    for i in range(n - 1):
        for j in range(m):
            k = (j + 1) % m; u0, u1 = ((ux[j], ux[k]) if j < 4 else (1., .55) if j == 4 else (.55, 0.)); F.append((i * m + j, i * m + k, (i + 1) * m + k, (i + 1) * m + j)); U.append(((u0, t[i]), (u1, t[i]), (u1, t[i + 1]), (u0, t[i + 1])))
    F, U = np.array(F), np.array(U); f = V[F[:, :3]]; c = np.repeat(p, m, 0).reshape(n, m, 3)
    if (np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0])[2::m] * nn[:-1]).sum() < 0: F, U = F[:, ::-1], U[:, ::-1]
    # raiz fechada
    r = [(0, k + 1, k) if k + 1 < m else None for k in range(1, m)]; r = np.array([x + (x[-1],) for x in r if x]); N0 = normais(V, F); fr = np.cross(V[r[:, 1]] - V[r[:, 0]], V[r[:, 2]] - V[r[:, 0]]); r = r if (fr @ -T[0]).sum() > 0 else r[:, [0, 2, 1, 1]]
    return V, np.concatenate([F, r]), np.concatenate([U, np.zeros((len(r), 4, 2)) + (.5, .02)])


def cabeleira():
    """A lista das mechas, todas saindo do redemoinho: as de baixo cobrem a raiz do cabelo que saía do boné, as compridas correm a cabeça inteira, as da coroa giram e as rebeldes ficam em pé."""
    A = []; g = np.random.default_rng(5); w = rumo(*REDEMOINHO); graus = lambda d: (math.degrees(math.atan2(d[0], -d[1])), math.degrees(math.asin(np.clip(d[2], -1, 1)))); sobe = lambda z: np.degrees(np.arcsin(np.clip((z - CENTRO[2]) / EIXOS[2], -.9, .98)))
    def entre(d, s): o = np.arccos(np.clip(w @ d, -1, 1)); return uni(np.sin((1 - s) * o) * w + np.sin(s * o) * d)
    def poe(az, z, s0, larg, grossa, alto, volta): d = rumo(az, sobe(z)); A.append((graus(entre(d, s0)), (az, sobe(z)), larg, grossa, dict(alto=alto, volta=volta)))
    lado = lambda az: float(np.interp(az, (-180, -100, -62, -22), (-1, -1, -.15, 1)))        # a franja vai para a esquerda dele; do lado direito, para trás, sem risca no meio
    baixo = [-172, -149, -128, -108, -88, -70, -53, -36, -18, 2, 21, 39, 57, 76, 96, 117, 138, 159, 179]
    for i, az in enumerate(baixo): a = abs(az); tras = a > 110; z = float(beira_do_bone(az)) - (.022 if a > 60 else .019) + (.010, -.008, .003, -.004)[i % 4]; poe(az + 7 * lado(az), z, .42 + .10 * (i % 3), (.050, .040, .058)[i % 3], .0125, (-.003, .0050, -.0045 + .0085 if tras else .0065 + .004 * (i % 2)), g.uniform(.05, .13) * lado(az))
    longas = [(-162, -.004, .072), (-122, .008, .066), (-88, -.004, .076), (-57, .010, .070), (-27, -.002, .080), (3, .006, .072), (31, -.010, .066), (60, .008, .076), (93, -.006, .066), (128, .010, .072), (165, -.004, .070)]
    for i, (az, dz, l) in enumerate(longas): poe(az + 10 * lado(az), float(beira_do_bone(az)) + dz, .10 + .05 * (i % 2), l, .0165, (.000, .0115, .0120 if abs(az) > 110 else .0135 + .004 * (i % 2)), (.16, .09, .20)[i % 3] * lado(az))
    medias = [(-142, 1.112, .058), (-74, 1.146, .062), (-12, 1.180, .056), (44, 1.160, .064), (104, 1.122, .058), (-178, 1.104, .062)]
    for i, (az, z, l) in enumerate(medias): poe(az, z, .06, l, .0150, (.004, .0180, .0165 + .005 * (i % 3 == 0)), (.24, .15)[i % 2] * lado(az))
    # rebeldes: a cama amassou e elas não abaixaram
    for az, z, l, h, v in ((24, 1.203, .040, .040, .34), (-58, 1.196, .036, .034, -.28), (-150, 1.165, .036, .024, .2), (98, 1.186, .034, .030, .30)): poe(az, z, .03, l, .0120, (.006, .0200, h), v)
    return A


def cabelo(M, W1):
    for i, (r, p, l, h, k) in enumerate(cabeleira()):
        V, F, U = mecha(r, p, l, h, **k); v = i % 4; uv = U * MX; lg = np.zeros((len(V), 3)); M.poe('mecha%02d' % i, V, F, uv, np.full(len(F), 50 + v), lg, np.tile(W1, (len(V), 1)), tinta='mecha%d' % v)
    # o casco: fecha tudo por baixo das mechas, um pouco para dentro da raiz das de antes
    n, m = 32, 9; az = np.linspace(-180, 180, n, endpoint=False); zb = beira_do_bone(az) - .012; V = []
    for j in range(m):
        s = j / (m - 1); e0 = np.degrees(np.arcsin(np.clip((zb - CENTRO[2]) / EIXOS[2], -.95, .95))); e = e0 + (90 - e0) * s; V.append(casca(rumo(az, e))[0] - casca(rumo(az, e))[1] * (.0015 + .006 * suave(.12, 0, s)))
    V = np.concatenate(V[:-1] + [V[-1][:1]]); F = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(m - 2) for i in range(n)] + [((m - 2) * n + i, (m - 2) * n + (i + 1) % n, (m - 1) * n, (m - 1) * n) for i in range(n)]; F = np.array(F); a_ = lambda q: (q[:, :2] - CENTRO[:2]) * (1 + .5 * ((1.21 - q[:, 2:3]) / .14) ** 2); u = a_(V); f = V[F[:, :3]]
    if (np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0]) * (f.mean(1) - CENTRO)).sum() < 0: F = F[:, ::-1]
    M.poe('casco', V, F, u[F], np.full(len(F), 54), V, np.tile(W1, (len(V), 1)))


# ==================================================================================================== o boné
BONE = (.098, .101, .117)        # meia largura, meia profundidade e altura da copa, medidas no boné de dia
ABERTURA = (.034, .0190, .036)   # a meia-lua de trás: meia largura, onde começa (acima da tira) e altura


def copa(az, t, folga=0.):
    """Um ponto da copa: az em graus (0 na frente), t de 0 (beira) a 1 (botão). Parede quase reta embaixo, redonda em cima."""
    az, t = np.broadcast_arrays(np.asarray(az, float), np.asarray(t, float)); a, f = np.radians(az), t * np.pi / 2; r = np.cos(f) ** .78; z = np.sin(f) ** .86; A, B, H = (v - folga for v in BONE); frente = 1 + .015 * np.maximum(np.cos(a), 0) * np.sin(np.pi * np.asarray(t))
    return np.stack([A * r * np.sin(a), -B * r * np.cos(a) * frente, H * z], -1)


def bone(M):
    """O boné, peça parada: origem no meio da abertura, aba para a frente (-Y). Seis gomos, botão, meia-lua com tira atrás, forro e a fita de dentro. As medidas e a cor são as do boné de dia."""
    az = np.concatenate([np.linspace(-142, 142, 28), np.linspace(142, 218, 19)[1:-1]]); n = len(az); tt = np.array((0, .055, .112, .16, .21, .27, .34, .42, .52, .64, .77, .89)); W = lambda V: np.zeros((len(V), 1)); G, Uq = [], []
    for i in range(len(tt) - 1):
        for j in range(n): k = (j + 1) % n; a0, a1 = az[j], az[k] + (360 if k == 0 else 0); G += [(i * n + j, i * n + k, (i + 1) * n + k), (i * n + j, (i + 1) * n + k, (i + 1) * n + j)]; u = [(a0, tt[i]), (a1, tt[i]), (a1, tt[i + 1]), (a0, tt[i + 1])]; Uq += [(u[0], u[1], u[2]), (u[0], u[2], u[3])]
    m = len(tt); G += [((m - 1) * n + j, (m - 1) * n + (j + 1) % n, m * n) for j in range(n)]; Uq += [((az[j], tt[-1]), (az[(j + 1) % n] + (360 if j == n - 1 else 0), tt[-1]), (az[j], 1.)) for j in range(n)]; G, Uq = np.array(G), np.array(Uq); AZ, TT = np.append(np.tile(az, m), 0), np.append(np.repeat(tt, n), 1.); X = copa(AZ, TT)
    # o gomo afunda de leve na costura
    s = np.abs((AZ + 30) % 60 - 30); centro = np.array((0, 0, .02)); X = X - unis(X - centro) * (.0011 * np.exp(-(s / 3.2) ** 2) * suave(1., .85, TT) * suave(.02, .12, TT))[:, None]
    # a meia-lua: tudo o que fica dentro dela sai, com a beira cortada na linha certa
    L, z0, alt = ABERTURA; dentro = np.where(X[:, 1] > 0, np.maximum(np.hypot(X[:, 0] / L, (X[:, 2] - z0) / alt) - 1, (z0 - X[:, 2]) / alt), 1.); (X, AZ_, TT_), fica, Fn, Un, beira = talha(X, G, dentro, [Uq], [AZ[:, None], TT[:, None]]); F = np.concatenate([G[fica], Fn]); U = np.concatenate([Uq[fica], Un[0]]); AZ_, TT_ = AZ_[:, 0], TT_[:, 0]
    usa, F = np.unique(F, return_inverse=True); F = F.reshape(-1, 3); X = X[usa]; f = X[F]
    if (np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0]) * (f.mean(1) - centro)).sum() < 0: F, U = F[:, ::-1], U[:, ::-1]
    N = normais(X, F); plano_ = lambda q: np.stack([np.sin(np.radians(q[..., 0])), -np.cos(np.radians(q[..., 0]))], -1) * (1.02 - q[..., 1])[..., None] * .135; esq = suave(10, -10, 0) ; lugar = lambda q, k: np.stack([q[..., 0], q[..., 1], np.full(q.shape[:-1], k)], -1)
    # o lugar vai pelo plano da copa (a volta não tem emenda): az e t saem de volta dele na pintura
    pl = plano_(np.stack([AZ_[usa], TT_[usa]], 1)); M.poe('copa', X, F, plano_(U), np.full(len(F), 70), np.concatenate([pl, X[:, 2:]], 1), W(X), N, 'bone_copa'); D_ = X - N * .0028; M.poe('forro', D_, F[:, ::-1], plano_(U)[:, ::-1] * .45, np.full(len(F), 71), np.concatenate([pl, X[:, 2:]], 1), W(X), -N, 'bone_forro')
    e, q = arestas(F); solta = {tuple(x) for x in e[q == 1].tolist()}; T = [(t[(i + 1) % 3], t[i]) for t in F.tolist() for i in range(3) if tuple(sorted((t[i], t[(i + 1) % 3]))) in solta]; T = np.array(T); k = len(X); Fr = np.concatenate([np.stack([T[:, 0], T[:, 1], T[:, 1] + k], 1), np.stack([T[:, 0], T[:, 1] + k, T[:, 0] + k], 1)]); XX = np.concatenate([X, D_]); us, Fr = np.unique(Fr, return_inverse=True); Fr = Fr.reshape(-1, 3); V = XX[us]; uv = np.stack([np.arctan2(V[:, 0], -V[:, 1]) * .02, V[:, 2] * .3], 1); M.poe('debrum', V, Fr, uv[Fr], np.full(len(Fr), 72), V, W(V), None, 'bone_debrum')
    # a aba: sai da frente da copa, cai um pouco nos lados e na ponta
    u = np.linspace(-1, 1, 23); v = np.array((0, .30, .62, .88, 1.)); s_, c_ = np.sin(u * np.pi / 2), np.cos(u * np.pi / 2); I = copa(u * 64, .022, .0012); O = np.stack([.0880 * np.sign(s_) * np.abs(s_) ** .86 + .0085 * np.sin(np.pi * u), I[[0, -1], 1].mean() - .137 * c_ ** .74, 0 * u], 1); A = I[None] * (1 - v[:, None, None]) + O[None] * v[:, None, None]; A[..., 2] = .0040 - .0170 * (A[..., 0] / .09) ** 2 * v[:, None] * suave(0, .75, c_)[None] - .0065 * v[:, None] ** 1.5 * c_[None]; nv, nu = len(v), len(u); q = np.array([(i * nu + j, i * nu + j + 1, (i + 1) * nu + j + 1, (i + 1) * nu + j) for i in range(nv - 1) for j in range(nu - 1)])
    C = A.reshape(-1, 3); f = C[q]; q = q if np.cross(f[:, 1] - f[:, 0], f[:, 3] - f[:, 0])[:, 2].sum() > 0 else q[:, ::-1]; Na = normais(C, q); lg = np.stack([C[:, 0], C[:, 1], np.repeat(v, nu)], 1); M.poe('aba', C + Na * .0013, q, C[q][..., :2], np.full(len(q), 73), lg, W(C), Na, 'bone_aba'); M.poe('aba_baixo', C - Na * .0013, q[:, ::-1], C[q[:, ::-1]][..., :2] * .5, np.full(len(q), 74), lg, W(C), -Na, 'bone_baixo')
    b = C[-nu:]; nb = Na[-nu:]; d = unis(np.cross(nb, np.gradient(b, axis=0))); d *= np.sign((d * (b - C.mean(0))).sum(1))[:, None]; V = np.concatenate([b + nb * .0013, b + nb * .0007 + d * .0011, b - nb * .0007 + d * .0011, b - nb * .0013]); q = np.array([(i * nu + j, i * nu + j + 1, (i + 1) * nu + j + 1, (i + 1) * nu + j) for i in range(3) for j in range(nu - 1)]); f = V[q]; q = q if (np.cross(f[:, 1] - f[:, 0], f[:, 3] - f[:, 0]) * np.tile(d[:-1], (3, 1))).sum() > 0 else q[:, ::-1]; uv = np.stack([np.tile(np.linspace(0, .28, nu), 4), np.repeat(np.arange(4) * .002, nu)], 1); M.poe('aba_beira', V, q, uv[q], np.full(len(q), 75), np.concatenate([uv, uv[:, :1]], 1), W(V), None, 'bone_debrum')
    # botão do alto e, na tira de trás, o fecho
    g = np.linspace(0, 2 * np.pi, 12, endpoint=False); A = [(.0085, -.0030), (.0084, .0006), (.0064, .0026), (.0030, .0036)]; V = np.concatenate([np.stack([r * np.cos(g), r * np.sin(g), np.full(12, BONE[2] + h)], 1) for r, h in A] + [np.array([(0, 0, BONE[2] + .0039)])]); T = [t for a in range(3) for q in range(12) for t in ((a * 12 + q, a * 12 + (q + 1) % 12, (a + 1) * 12 + (q + 1) % 12), (a * 12 + q, (a + 1) * 12 + (q + 1) % 12, (a + 1) * 12 + q))] + [(36 + q, 36 + (q + 1) % 12, 48) for q in range(12)]; T = np.array(T); M.poe('bone_botao', V, T, V[T][..., :2] * 1.2, np.full(len(T), 76), V, W(V), None, 'bone_debrum')


# o rosto do boné na pintura
CAPA = np.array((.720, .200, .188))


def tinge_bone(tipo, L, tx):
    um = np.ones(L.shape[:-1])
    if tipo in ('bone_copa', 'bone_forro'):
        r = np.hypot(L[..., 0], L[..., 1]) / .135; t = 1.02 - r; az = np.degrees(np.arctan2(L[..., 0], -L[..., 1])); arco = np.radians(np.abs((az + 30) % 60 - 30)) * r * .115
        if tipo == 'bone_forro': return np.clip(CAPA * (.60, .52, .56) * (um * (1 - .20 * suave(.5, 1., t)) * (1 - .25 * np.exp(-(arco / .0022) ** 2)) * np.where(t < .135, 1.28, 1.) * (1 - .35 * np.exp(-((t - .135) / .010) ** 2)))[..., None], 0, 1)
        c = CAPA * (um * (.96 + .07 * suave(0, .9, t)))[..., None]; w = max(.0009, .8 * tx); c = c * (1 - .34 * np.exp(-(arco / w) ** 2) * suave(1., .94, t))[..., None]; ponto = suave(.1, .5, np.sin(t * .16 * 2 * np.pi / .0056)); c = c * (1 + .16 * np.exp(-((arco - .0040) / (.8 * w)) ** 2) * ponto * suave(.97, .90, t))[..., None]; alt = L[..., 2]; c = c * (1 - .24 * np.exp(-((alt - .0135) / w) ** 2) * (np.abs(az) > 1))[..., None]
        lua = (np.hypot(L[..., 0] * 0 + np.sin(np.radians(az)) * BONE[0] / ABERTURA[0], np.maximum(alt - ABERTURA[1], 0) / ABERTURA[2]) - 1) * .034; tras = np.abs(az) > 90; c = c * (1 - .22 * np.exp(-((lua - .0055) / w) ** 2) * tras * (alt > ABERTURA[1]))[..., None]; return np.clip(c, 0, 1)
    if tipo in ('bone_aba', 'bone_baixo'):
        v = L[..., 2]; w = max(.0009, .8 * tx); c = CAPA * (um * (1.02 if tipo == 'bone_aba' else .74) * (1 - .22 * suave(.10, .0, v)))[..., None]
        for k in (.52, .70, .88): c = c * (1 - .15 * np.exp(-((v - k) * .11 / w) ** 2))[..., None]
        return np.clip(c, 0, 1)
    return np.clip(CAPA * .86 * um[..., None], 0, 1)


# ==================================================================================================== atlas
def rasteriza(T2, ids, W, H, valores=None, alarga=.02):
    """Triângulos em pixels -> quem está em cada texel e, se pedido, valores interpolados (t, 3, k)."""
    quem = np.full((H, W), -1, np.int32); val = None if valores is None else np.zeros((H, W, valores.shape[2]), np.float32)
    for i, (a, b, c) in enumerate(T2):
        lo = np.maximum(np.floor(np.minimum(np.minimum(a, b), c) - .5).astype(int), 0); hi = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c) + .5).astype(int), (W - 1, H - 1)); d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9 or (hi < lo).any(): continue
        X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1) + .5, np.arange(lo[1], hi[1] + 1) + .5); w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; w0 = 1 - w1 - w2; k = (w0 > -alarga) & (w1 > -alarga) & (w2 > -alarga)
        if not k.any(): continue
        y, x = Y[k].astype(int), X[k].astype(int); quem[y, x] = ids[i]
        if val is not None: val[y, x] = np.stack([w0[k], w1[k], w2[k]], 1) @ valores[i]
    return quem, val


def dilata(px, cheio, voltas):
    """Estende a cor para fora das ilhas."""
    px = px.copy(); ch = cheio.copy()
    for _ in range(voltas):
        s = np.zeros_like(px); n = np.zeros(ch.shape, np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)): r = np.roll(np.roll(ch, dy, 0), dx, 1); s += np.where(r[..., None], np.roll(np.roll(px, dy, 0), dx, 1), 0); n += r
        novo = ~ch & (n > 0); px[novo] = s[novo] / n[novo][:, None]; ch |= novo
    return px


def encaixa(tam, W, H):
    """Encaixe por linha do horizonte: [(l, a)] -> cantos, ou None se não couber. Tenta por altura, por largura e por área."""
    for chave in (lambda i: (-tam[i][1], -tam[i][0]), lambda i: (-tam[i][0], -tam[i][1]), lambda i: -tam[i][0] * tam[i][1]):
        pos = encaixa_(tam, W, H, sorted(range(len(tam)), key=chave))
        if pos: return pos


def encaixa_(tam, W, H, ordem):
    sk = np.zeros(W, int); pos = [None] * len(tam)
    for i in ordem:
        l, a = tam[i]
        if l > W: return None
        cand = np.arange(0, W - l + 1, 4); topo = np.array([sk[x:x + l].max() for x in cand]); j = int(np.argmin(topo * 4096 + cand)); y = int(topo[j])
        if y + a > H: return None
        pos[i] = (int(cand[j]), y); sk[cand[j]:cand[j] + l] = y + a
    return pos


class Atlas:
    """O lado esquerdo da pintura: ilhas guardadas do corpo de dia (sem mudar de tamanho) e as ilhas novas."""
    def __init__(self, D, usa, px, novas):
        H, W2 = px.shape[:2]; self.H, self.W2 = H, W2; W = W2 // 2; self.W = W; U = D['UV'][0].reshape(-1, 3, 2); esq = usa & (U[..., 0].max(1) < .5); f = np.where(esq)[0]; q = np.round(U[f].reshape(-1, 2) * (W2, H), 1); _, n = np.unique(q, axis=0, return_inverse=True); n = n.reshape(-1, 3); pc = pedacos(n.max() + 1, n)[n[:, 0]]; self.lista = np.unique(pc); ilha = np.full(len(U), -1); ilha[f] = np.searchsorted(self.lista, pc); T2 = U[f] * (W2, H)
        quem, _ = rasteriza(T2, ilha[f], W, H, alarga=.35); self.quem = quem; tam, cx = [], []
        for i in range(len(self.lista)): y, x = np.where(quem == i); cx.append((max(x.min() - 5, 0), max(y.min() - 5, 0), min(x.max() + 6, W), min(y.max() + 6, H))); tam.append((cx[-1][2] - cx[-1][0], cx[-1][3] - cx[-1][1]))
        # as novas: caixa em metros de cada ilha, com a maior densidade que couber
        nv = {}
        for p in novas:
            for k in np.unique(p['ilha']): u = p['uv'][p['ilha'] == k].reshape(-1, 2); lo, hi = u.min(0), u.max(0); a = nv.get(k); nv[k] = (lo, hi) if a is None else (np.minimum(lo, a[0]), np.maximum(hi, a[1]))
        ks = list(nv); lo_, hi_ = 300., 3000.
        for _ in range(12):
            s = (lo_ + hi_) / 2; pos = encaixa(tam + [tuple(np.ceil((nv[k][1] - nv[k][0]) * s).astype(int) + 14) for k in ks], W, H)
            if pos: melhor, lo_ = (s, pos), s
            else: hi_ = s
        self.s, pos = melhor; print('[noite] atlas: %d ilhas guardadas, %d novas, %.2f px por mm' % (len(tam), len(ks), self.s / 1000)); m = len(tam); self.desl = np.array([(p[0] - c[0], p[1] - c[1]) for p, c in zip(pos[:m], cx)], float).reshape(-1, 2); self.novo = {k: (nv[k][0], np.array(p) + 7) for k, p in zip(ks, pos[m:])}
        # copia
        out = np.zeros((H, W2, 4), np.float32); cheio = np.zeros((H, W2), bool); out[:, W:] = px[:, W:]; cheio[:, W:] = True
        for i, d in enumerate(self.desl.astype(int)): y, x = np.where(quem == i); out[y + d[1], x + d[0]] = px[y, x]; cheio[y + d[1], x + d[0]] = True
        self.px, self.cheio = out, cheio

    def muda(self, U, guia=None):
        """UV velho -> novo, cada triângulo com a sua ilha (pelo texel do meio)."""
        U = np.array(U, float); g = U if guia is None else guia; esq = g[..., 0].mean(1) < .5; c = np.clip((g.mean(1) * (self.W2, self.H)).astype(int), 0, (self.W - 1, self.H - 1)); k = self.quem[c[:, 1], np.minimum(c[:, 0], self.W - 1)]; perdido = esq & (k < 0)
        if perdido.any():
            y, x = np.where(self.quem >= 0); s = slice(None, None, 7); kd = KDTree(len(y[s])); [kd.insert((a, b, 0), i) for i, (a, b) in enumerate(zip(x[s].tolist(), y[s].tolist()))]; kd.balance(); v = self.quem[y[s], x[s]]
            for i in np.where(perdido)[0]: k[i] = v[kd.find((*c[i], 0))[1]]
        U[esq] += (self.desl[k[esq]] / (self.W2, self.H))[:, None]; return U

    def uv(self, p):
        o = np.zeros_like(p['uv'])
        for k in np.unique(p['ilha']): lo, c = self.novo[k]; m = p['ilha'] == k; o[m] = ((p['uv'][m] - lo) * self.s + c) / (self.W2, self.H)
        return o


# ==================================================================================================== pintura
CEU, CREME, SOL, CALCA, HORTELA, MATO = (np.array(c) for c in ((.455, .700, .885), (.915, .900, .845), (.940, .896, .455), (.350, .565, .795), (.470, .750, .585), (.235, .570, .380)))


def mistura(c, d, k): return c * (1 - k[..., None]) + d * k[..., None]
def barulho(x, s): return np.sin(x * 1.0 + s) * .5 + np.sin(x * 2.3 + s * 2.1) * .3 + np.sin(x * 4.9 + s * 3.7) * .2


def dobra(c, cav):
    """A dobra pintada: vale mais escuro e um pouco mais frio, crista clareada de leve."""
    v = suave(.15, 1.6, -cav) * .24 + suave(1.1, 3.0, -cav) * .14; cr = suave(.4, 2.2, cav) * .06; return c * (1 - v[..., None] * np.array((1.02, 1.04, .84))) * (1 - cr[..., None]) + cr[..., None]


def tinge(tipo, L, cav, uvm, estrelas, tx):
    """Cor de cada texel de uma peça; L: lugar no pano, em metros; tx: o tamanho do texel, para a beira de cada cor nunca sair em degrau."""
    um = np.ones(L.shape[:-1])
    if tipo == 'blusa':
        sg, t = no_braco(L); z = L[..., 2]; s = np.where(sg == 0, (z - .589) / .0440, (t + .010) / .0415); k = np.floor(s); f = s - k; d = np.minimum(f, 1 - f) * .0425; c = mistura(CEU * um[..., None], CREME, suave(-tx, tx, np.where(k.astype(int) % 2 == 0, d, -d)))
        c = c * (1 - .16 * np.exp(-(d / max(.0009, .8 * tx)) ** 2))[..., None]; ct = costura(z) - np.abs(L[..., 0]); c = c * (1 - .26 * np.exp(-(ct / max(.0012, .9 * tx)) ** 2) * (z > .70))[..., None]
        # a carcela: tira amarela com beira, onde ficam os botões
        fr = (L[..., 1] < -.03) & (sg == 0); x = np.abs(L[..., 0]); dentro = fr & (z > .805); r = np.maximum(x - .0125, np.where(z < .8175, np.hypot(np.maximum(x - .0075, 0), .8175 - z - .0) - .0125 + 0 * z, x - .0125)); r = np.where(z < .815, np.maximum(x - .0125, .8065 - z), x - .0125); c = mistura(c, SOL, dentro * suave(tx, -tx, r)); c = c * (1 - (dentro * .30 * np.exp(-(r / .0009) ** 2) + dentro * .12 * np.exp(-((r + .0032) / .0006) ** 2)))[..., None]
    elif tipo == 'calca':
        c = CALCA * um[..., None]
        for p, n, x, y, giro, R in estrelas:
            d = L - p; perto = (d ** 2).sum(-1) < (R * 1.6) ** 2; u, v, w = d @ x, d @ y, d @ n; a = np.arctan2(v, u) + giro; r = np.hypot(u, v); q = np.abs((a / (2 * np.pi / 5)) % 1 - .5) * 2; bordo = R * (.50 + .50 * q ** 1.25) * (1 - .10 * suave(.86, 1, q)); k = suave(tx, -tx, r - bordo) * perto * (np.abs(w) < R * .9); c = c * (1 - .16 * perto * (np.abs(w) < R * .9) * np.exp(-((r - bordo) / .0011) ** 2))[..., None]; c = mistura(c, SOL, k)
    elif tipo in ('punho1', 'punho-1', 'tornozelo1', 'tornozelo-1', 'gola', 'barra'):
        c = SOL * um[..., None]
        c = c * (1 - .15 * suave(.35, .95, np.abs(np.sin(L[..., 0] * np.pi / .0046))) * suave(.004, .008, L[..., 1]))[..., None]
    elif tipo == 'meia':
        c = HORTELA * um[..., None]; u, z = L[..., 0], L[..., 2]; k = np.maximum(suave(.1300, .1300 + 2 * tx, u), suave(.0215, .0215 - 2 * tx, u + .45 * np.maximum(z - .010, 0))); c = mistura(c, CREME * (.98, 1., .96), k); c = c * (1 - .16 * np.exp(-((k - .5) / .30) ** 2))[..., None]
    elif tipo == 'botao':
        r = np.hypot(L[..., 0], L[..., 1]); c = MATO * um[..., None] * (1 + .18 * suave(.0046, .0070, r) - .22 * np.exp(-((r - .0050) / .0006) ** 2))[..., None]; furo = np.minimum(np.hypot(np.abs(L[..., 0]) - .0017, np.abs(L[..., 1]) - .0017), 9); c = c * (1 - .72 * suave(.0011, .0007, furo))[..., None]
    elif tipo.startswith('mecha'):
        v = int(tipo[5:]); x = uvm[..., 0] / MX[0]; y = uvm[..., 1] / MX[1]; g = np.random.default_rng(40 + v); c = np.array((.570, .380, .222)) * (1 + .17 * (suave(.10, .95, y) - .45))[..., None] * (1 + .055 * np.sin(np.pi * np.clip(x, 0, 1)))[..., None]; afina = x + .035 * np.sin(y * 3.1 + v)
        for _ in range(13): x0, a, w = g.uniform(.04, .96), g.uniform(-.13, .17), g.uniform(.006, .017); y0, y1 = sorted(g.uniform(0, 1, 2)); c = c * (1 + a * np.exp(-((afina - x0 - (x0 - .5) * -.18 * y) / w) ** 2) * suave(y0 - .16, y0 + .08, y) * suave(y1 + .30, y1, y))[..., None]
        c = c * (1 - .16 * suave(.09, .0, np.minimum(np.clip(x, 0, 1), 1 - np.clip(x, 0, 1))))[..., None] * (1 - .22 * suave(.22, .0, y))[..., None]
    elif tipo == 'casco':
        a = np.arctan2(L[..., 0] - CENTRO[0], -(L[..., 1] - CENTRO[1])); c = np.array((.480, .305, .168)) * (1 + .07 * barulho(a * 23, 1.))[..., None]
    elif tipo == 'cor': return np.clip(L, 0, 1)
    elif tipo.startswith('bone'): return tinge_bone(tipo, L, tx)
    else: c = np.array((.5, .1, .1)) * um[..., None]
    if tipo == 'blusa': cav = cav * (1 - .85 * suave(.775, .735, L[..., 2]) * (no_braco(L)[0] == 0))        # o franzido miúdo do elástico fica só no relevo: pintado, virava uma fila de manchinhas
    # no cós, no colo e na virilha a sombra pintada esticava em manchas quando ele senta: ali só o relevo e a luz do jogo escurecem
    colo = suave(.440, .520, L[..., 2]) if tipo == 'calca' else 0
    if tipo == 'calca': cav = np.clip(cav, -1.4, 2.4) * .55 * (1 - .85 * suave(.34, .26, L[..., 2])) * (1 - .97 * colo) * (1 - .6 * suave(.46, .42, L[..., 2]))
    if tipo in ('blusa', 'calca'): cav = cav + .36 * vincos('b' if tipo == 'blusa' else 'c', L, True) * 1000 * (1 - .85 * colo)
    c = dobra(c, cav)
    if tipo == 'calca': c = c * (1 - riscos(L)[1][..., None] * np.array((.30, .25, .15)))
    return np.clip(c, 0, 1)


# uma a uma: de que lado se vê (f frente, t trás, e/d os lados de fora), x, altura, tamanho. Inteiras, longe das bocas, das dobras, da prega do joelho e do assento
ESTRELAS = (('f', .088, .562, .0240), ('f', -.094, .570, .0225), ('f', -.079, .446, .0255), ('f', .086, .404, .0245), ('f', -.062, .322, .0260), ('f', .062, .268, .0260), ('f', -.086, .226, .0235), ('e', 0, .470, .0240), ('d', 0, .490, .0240), ('t', .080, .468, .0240), ('t', -.070, .452, .0240), ('t', .064, .238, .0250), ('t', -.082, .262, .0235))


def semeia(cheia):
    """As estrelas da calça: ponto, normal, eixos, giro e tamanho."""
    P, V, F, _, _ = cheia['calca']; N = normais(P, F); g = np.random.default_rng(11); E = []; som = riscos(P)[1]
    for v, x, z, R in ESTRELAS:
        k = np.where((P[:, 1] < -.03) if v == 'f' else (P[:, 1] > 0) if v == 't' else (P[:, 0] * (1 if v == 'e' else -1) > .03) & (np.abs(N[:, 0]) > .8))[0]; i = k[np.argmin(np.hypot(P[k, 1] + .02 if v in 'ed' else P[k, 0] - x, P[k, 2] - z))]; n = N[i]; x_ = uni(np.cross((0, 0, 1), n)); E.append((P[i], n, x_, np.cross(n, x_), g.uniform(-.35, .35) + np.pi * .3, R)); q = som[np.linalg.norm(P - P[i], axis=1) < R].max()
        if q > .15: print('[noite] estrela em cima de dobra', v, x, z, q.round(2))
    print('[noite] estrelas', len(E)); return E


def pinta(at, M, cheia, Mb):
    est = semeia(cheia); H, W = at.H, at.W; T2, ids, val, cava = [], [], [], []; todas = M.pecas + Mb.pecas
    for i, p in enumerate(todas): u = at.uv(p); T2.append(u * (at.W2, H)); ids.append(np.full(len(u), i)); val.append(np.concatenate([p['lugar'][p['F']], p['cava'][p['F']][..., None], p['uv']], 2))
    quem, v = rasteriza(np.concatenate(T2), np.concatenate(ids), W, H, np.concatenate(val), .06)
    # as dobras vêm da malha cheia, e não da que vai para o jogo
    for i, p in enumerate(todas):
        m = quem == i
        if not m.any(): continue
        if p['nome'] in cheia:
            P, V, F, N, cav = cheia[p['nome']]; kd = KDTree(len(P)); [kd.insert(q, j) for j, q in enumerate(P)]; kd.balance(); y, x = np.where(m); s = (y % 3 == 0) & (x % 3 == 0); C = np.zeros((H // 3 + 1, W // 3 + 1), np.float32); n = np.zeros_like(C)
            for a, b, q in zip((y[s] // 3).tolist(), (x[s] // 3).tolist(), v[y[s], x[s], :3].tolist()): r = kd.find_n(q, 4); w = [1 / (t[2] + 1e-3) for t in r]; C[a, b] = sum(cav[t[1]] * k for t, k in zip(r, w)) / sum(w); n[a, b] = 1
            for _ in range(2): C, n = [sum(np.roll(np.roll(A, dy, 0), dx, 1) for dy in (-1, 0, 1) for dx in (-1, 0, 1)) for A in (C, n)]
            C = C / np.maximum(n, 1e-6); gy, gx = (y - 1) / 3, (x - 1) / 3; y0, x0 = np.clip(np.floor(gy).astype(int), 0, C.shape[0] - 2), np.clip(np.floor(gx).astype(int), 0, C.shape[1] - 2); fy, fx = gy - y0, gx - x0; v[y, x, 3] = (C[y0, x0] * (1 - fx) + C[y0, x0 + 1] * fx) * (1 - fy) + (C[y0 + 1, x0] * (1 - fx) + C[y0 + 1, x0 + 1] * fx) * fy
        c = tinge(p['tinta'], v[m][:, :3].astype(float), v[m][:, 3].astype(float), v[m][:, 4:].astype(float), est, 1 / at.s); at.px[:, :W][m] = np.concatenate([c, np.ones((len(c), 1))], 1); at.cheio[:, :W][m] = True
    # a cor sobra bem para fora das ilhas: nas versões de longe um triângulo grande passa por cima do vão entre elas, e com o fundo cinza aparecia um cisco
    y, x = at.H - 24, 8; at.forro = None
    at.px[:, :W] = dilata(at.px[:, :W], at.cheio[:, :W], 72); at.px[:, :W, 3][~at.cheio[:, :W]] = 1; vazio = at.px[:, :W, :3].sum(-1) == 0; at.px[:, :W, :3][vazio] = (.45, .42, .40); at.px[..., 3][:, :W][vazio] = 1


# ==================================================================================================== malhas finais
def cria(nome, V, F, UV, W, nomes, N=None, formas=None, ro=None, mat=None):
    """N: por canto; formas: {nome: pontos}."""
    o = malha(nome, V, F); me = o.data; me.materials.append(mat)
    for n, u in zip(('UVMap', 'rosto', 'boca'), UV): me.uv_layers.new(name=n).data.foreach_set('uv', np.asarray(u, np.float32).ravel())
    me.uv_layers.active_index = 0; me.uv_layers[0].active_render = True; me.polygons.foreach_set('use_smooth', np.ones(len(F), bool))
    if W is not None:
        W = np.clip(W, 0, None); k = np.argsort(-W, 1)[:, 4:]; np.put_along_axis(W, k, 0, 1); W[W < .004] = 0; W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
        for j, n in enumerate(nomes):
            g = o.vertex_groups.new(name=n); ii = np.where(W[:, j] > 0)[0]; q = np.round(W[ii, j], 4)
            for x in np.unique(q): g.add(ii[q == x].tolist(), float(x), 'REPLACE')
        o.parent = ro; m = o.modifiers.new('Armature', 'ARMATURE'); m.object = ro
    if formas:
        for n, P in formas.items(): o.shape_key_add(name=n, from_mix=False).data.foreach_set('co', P.astype(np.float32).ravel())
    if N is not None: me.use_auto_smooth = True; me.auto_smooth_angle = math.pi; me.normals_split_custom_set(np.asarray(N, float).tolist())
    me.update(); return o


def talha(P, F, g, cantos, pontos_):
    """Corta os triângulos onde g passa por zero e guarda o lado positivo: a beira sai limpa. cantos: [(t, 3, k)]; pontos_: [(n, k)]. Os pontos novos vão para o fim."""
    novos, idx, Fn, Cn = [], {}, [], [[] for _ in cantos]; lado = g[F] > 0; n = lado.sum(1); fica = n == 3
    def corta_(f, i, j):
        a, b = F[f, i], F[f, j]; t = g[a] / (g[a] - g[b]); k = (min(a, b), max(a, b))
        if k not in idx: idx[k] = len(P) + len(novos); novos.append((a, b, t))
        return idx[k], [c[f, i] * (1 - t) + c[f, j] * t for c in cantos]
    for f in np.where((n > 0) & (n < 3))[0]:
        i = int(np.argmax(lado[f] if n[f] == 1 else ~lado[f])); j, k = (i + 1) % 3, (i + 2) % 3; q = lambda m: (F[f, m], [c[f, m] for c in cantos])
        A, B = corta_(f, *((i, j) if n[f] == 1 else (j, i))), corta_(f, *((i, k) if n[f] == 1 else (k, i)))
        for tri in ([(q(i), A, B)] if n[f] == 1 else [(A, q(j), q(k)), (A, q(k), B)]):
            Fn.append([x[0] for x in tri]); [Cn[c].append([x[1][c] for x in tri]) for c in range(len(cantos))]
    a, b, t = (np.array(x) for x in zip(*novos)); a, b = a.astype(int), b.astype(int); t = t[:, None]
    return [np.concatenate([x, x[a] * (1 - t) + x[b] * t]) for x in [P] + pontos_], fica, np.array(Fn), [np.array(c) for c in Cn], np.arange(len(P), len(P) + len(novos))


CORTE = (np.array((0, -.005, .989)), np.array((0, -.34, 1.)))        # onde a pele do pescoço de dia termina: acima dos dentes que a gola antiga deixou


def pescoco(M, D, px, P, W, formas, beira, F, U, N):
    """Do corte limpo para baixo, uma pele nova e lisa que desce e se abre até encostar por dentro da gola. A cor continua a do dia em cada lado."""
    H, W2 = px.shape[:2]; _, um, inv = np.unique(np.round(P[beira], 5), axis=0, return_index=True, return_inverse=True); inv = inv.ravel(); usa = beira[um]; volta = next(p for p in M.pecas if p['nome'] == 'gola')['V']; pes = volta.mean(0); g_ = lambda q: np.arctan2(q[..., 0] - pes[0], -(q[..., 1] - pes[1])); o = np.argsort(g_(P[usa])); usa = usa[o]; n = len(usa); X = P[usa]; a = g_(X)
    cor, no = np.zeros((n, 3)), np.zeros((n, 3)); onde = {tuple(np.round(q, 5)): i for i, q in enumerate(X)}; ck = np.clip((U.mean(1) * (W2, H)).astype(int), 0, (W2 - 1, H - 1)); ct = px[ck[:, 1], ck[:, 0], :3]; m = np.zeros(n)
    for f in np.where(np.isin(F, beira).any(1))[0]:
        for c in range(3):
            i = onde.get(tuple(np.round(P[F[f, c]], 5)))
            if i is not None: cor[i] += ct[f]; no[i] += N[f, c]; m[i] += 1
    cor /= m[:, None]; no = unis(no)
    for _ in range(14): cor = .5 * cor + .25 * (np.roll(cor, 1, 0) + np.roll(cor, -1, 0))
    d = np.abs((g_(volta)[None] - a[:, None] + np.pi) % (2 * np.pi) - np.pi); alvo = np.stack([volta[np.argsort(q)[:24]].mean(0) for q in d]); fora = alvo - pes
    for _ in range(3): fora = .5 * fora + .25 * (np.roll(fora, 1, 0) + np.roll(fora, -1, 0))
    alvo = pes + fora * .97 - GOLA[1] * .0050; S = np.linspace(0, 1, 6); L = np.linalg.norm(alvo - X, axis=1, keepdims=True); t0 = np.array((0, -.05, -1.)) * L * .9; t1 = unis(fora) * L * 1.3; V, W_, C, dl = [], [], [], {k: [] for k in formas}; j = M.nomes.index('Spine'); medio = cor.mean(0)
    for s in S:
        V.append((2 * s ** 3 - 3 * s ** 2 + 1) * X + (s ** 3 - 2 * s ** 2 + s) * t0 + (-2 * s ** 3 + 3 * s ** 2) * alvo + (s ** 3 - s ** 2) * t1); w = W[usa] * (1 - suave(0, .8, s)); w[:, j] += suave(0, .8, s); W_.append(w); C.append((cor * (1 - s) + medio * s) * (1 - .06 * s)); [dl[k].append((q[usa] - formas['base'][usa]) * (1 - s) ** 2) for k, q in formas.items()]
    m = len(S); Fq = np.array([(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(m - 1) for k in range(n)]); V = np.concatenate(V); f = V[Fq]; larg = np.concatenate([[0], np.cumsum(np.linalg.norm(np.roll(X, -1, 0) - X, axis=1))]); uv = np.array([((larg[k], i * .004), (larg[k + 1], i * .004), (larg[k + 1], (i + 1) * .004), (larg[k], (i + 1) * .004)) for i in range(m - 1) for k in range(n)])
    if (np.cross(f[:, 1] - f[:, 0], f[:, 3] - f[:, 0])[:n] * no).sum() < 0: Fq, uv = Fq[:, ::-1], uv[:, ::-1]
    Nn = normais(V, Fq); Nn[:n] = no; Nn[n:2 * n] = unis(Nn[n:2 * n] + no); M.poe('pescoco', V, Fq, uv, np.full(len(Fq), 60), np.concatenate(C), np.concatenate(W_), Nn, 'cor', formas={k: np.concatenate(q) for k, q in dl.items()}); print('[noite] pescoço novo:', n, 'pontos na volta')


def estica_boca(P, F, UV, N, W, formas, onde, leva_, limpo):
    """Prolonga a pele por baixo do pano: cada ponto da beira ganha um par em leva_(ponto)."""
    _, g = np.unique(np.round(P, 5), axis=0, return_inverse=True); g = g.ravel(); G = g[F]; e, n = arestas(G); solta = {tuple(x) for x in e[n == 1].tolist()}; novos, idx, Fn, Un, Nn = [], {}, [], [[], [], []], []; meios = P[F].mean(1)
    for f in range(len(F)):
        for i in range(3):
            a, b = F[f, i], F[f, (i + 1) % 3]
            if tuple(sorted((g[a], g[b]))) not in solta or not (onde(P[a]) and onde(P[b])): continue
            for x in (a, b):
                if x not in idx: idx[x] = len(P) + len(novos); novos.append(x)
            for tri in ((b, a, idx[a]), (b, idx[a], idx[b])):
                Fn.append(tri); q = {a: i, b: (i + 1) % 3, idx[a]: i, idx[b]: (i + 1) % 3}; m = int(np.argmin(np.linalg.norm(meios - limpo(P[a]), axis=1)))
                for c in range(3): Un[c].append([UV[c].reshape(-1, 3, 2)[m].mean(0)] * 3)
                Nn.append([N.reshape(-1, 3, 3)[f, q[t]] for t in tri])
    if not novos: print('[noite] sem boca para esticar'); return P, F, UV, N, W, formas
    Q = np.array([leva_(P[x]) for x in novos]); P2 = np.concatenate([P, Q]); print('[noite] pele por baixo do pano:', len(novos), 'pontos'); return P2, np.concatenate([F, np.array(Fn)]), [np.concatenate([u, np.array(x, np.float32).reshape(-1, 2)]) for u, x in zip(UV, Un)], np.concatenate([N, np.array(Nn).reshape(-1, 3)]), np.concatenate([W, W[novos]]), {k: np.concatenate([v, Q + (v[novos] - formas['base'][novos])]) for k, v in formas.items()}


def normais_das_formas(fbx):
    """As normais das formas que mor_corpo.py gravou no fbx de dia: {nome: (pontos, diferenças)}."""
    import io_scene_fbx.parse_fbx as PF
    raiz, _ = PF.parse(fbx); ob = next(e for e in raiz.elems if e.id == b'Objects'); S = {}
    for e in ob.elems:
        if e.id == b'Geometry' and e.props[2] == b'Shape': c = {x.id: np.array(x.props[0]) for x in e.elems if x.props}; S[e.props[1].split(b'\x00')[0].decode()] = (c[b'Indexes'].astype(int), c[b'Vertices'].reshape(-1, 3), c[b'Normals'].reshape(-1, 3))
    return S


def exporta(objs, ro, arq, normais_, nv_dia, de_dia):
    """Como no fim de mor_corpo.py, com as normais das formas de dia no lugar dos zeros que o exportador grava (reparos/cosme.py, luz_das_formas)."""
    import io_scene_fbx.export_fbx_bin as EX
    formas_, vetor_ = EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array; fila = []; novo = np.full(nv_dia, -1); velho = de_dia < nv_dia; novo[de_dia[velho]] = np.where(velho)[0]
    def com_nome(raiz, me_obj, me, dados, *resto):
        if me in dados.data_deformers_shape:
            for forma, (_, _, _, quem) in dados.data_deformers_shape[me][2].items():
                A = np.zeros((len(me.vertices), 3))
                if forma.name in normais_: i, _, n = normais_[forma.name]; j = novo[i]; A[j[j >= 0]] = n[j >= 0]
                fila.append(A[np.asarray(quem)])
        formas_(raiz, me_obj, me, dados, *resto); assert not fila, 'sobraram normais de formas'
    def com_normal(elem, nome, valores):
        if fila and nome == b'Normals': v = fila.pop(0); assert v.size == valores.size; valores = v.astype(np.float64).ravel()
        return vetor_(elem, nome, valores)
    EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array = com_nome, com_normal; ativa(ro); [o.select_set(True) for o in objs]
    bpy.ops.export_scene.fbx(filepath=arq, bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type='NONE')


# onde o pano dobra as versões de longe guardam mais triângulos
LEVE = [((s * .072, -.055, .377), .085) for s in (1, -1)] + [((s * .075, -.02, .60), .10) for s in (1, -1)] + [((s * .185, .0, .80), .06) for s in (1, -1)]


def devolve_uv(P, F, V0, F0, U0, ilha0, peca0=None):
    """A malha reduzida perde as costuras da pintura e as listras viram retalho: cada triângulo leve escolhe uma ilha e pega, em cada canto, o ponto dela mais perto."""
    arv = BVHTree.FromPolygons(V0.tolist(), F0.tolist()); por = {}; U = np.zeros((len(F), 3, 2)); C = P[F].mean(1)
    dela = [arv] * len(F); onde = [np.arange(len(F0))] * len(F)
    if peca0 is not None:        # cada pedaço solto é de uma peça só: decide por voto e não pega a cor da vizinha
        pc = pedacos(len(P), F)[F[:, 0]]; perto = peca0[[arv.find_nearest(Vector(c))[2] for c in C]]; arvs = {}
        for k in np.unique(pc):
            m = np.where(pc == k)[0]; q = int(np.bincount(perto[m]).argmax())
            if q not in arvs: f = np.where(peca0 == q)[0]; arvs[q] = (BVHTree.FromPolygons(V0.tolist(), F0[f].tolist()), f)
            for i in m: dela[i], onde[i] = arvs[q]
    for i, c in enumerate(C):
        k = int(ilha0[onde[i][dela[i].find_nearest(Vector(c))[2]]])
        if k not in por: m = np.where(ilha0 == k)[0]; por[k] = (m, BVHTree.FromPolygons(V0.tolist(), F0[m].tolist()))
        m, a = por[k]
        for j in range(3):
            p, _, t, _ = a.find_nearest(Vector(P[F[i, j]])); T = V0[F0[m[t]]]; b = np.clip(np.linalg.lstsq(np.vstack([T.T, np.ones(3) * .3]), np.append(p, .3), rcond=None)[0], 0, 1); U[i, j] = (b / b.sum()) @ U0[m[t]]
    return U.reshape(-1, 2)


def tudo():
    R = pano(); bpy.ops.wm.open_mainfile(filepath=os.path.join(BASE, NOME + '.blend')); ro = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); o = bpy.data.objects[NOME]; l1, l2 = (bpy.data.objects[NOME + s] for s in ('_lod1', '_lod2')); mat = o.data.materials[0]; im = bpy.data.images.load(os.path.join(BASE, NOME + '_cor.png')); im.alpha_mode = 'CHANNEL_PACKED'; W2, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W2, 4)
    D = le(o); OSSO.update({b.name: (np.array(b.head_local), np.array(b.tail_local)) for b in ro.data.bones}); parte = separa(D, px); fica = np.isin(parte, ('cabeca', 'mao', 'franja')); nomes = D['nomes']; roupa = np.isin(parte, ('',)) & (D['P'][D['F']].mean(1)[:, 2] < .985); pesos = Pesos(D, roupa); W1 = np.zeros(len(nomes)); W1[nomes.index('Head')] = 1
    # ---- a raiz das mechas guardadas ainda tem o vermelho do boné na beira da pintura
    q = rasteriza(D['UV'][0].reshape(-1, 3, 2)[parte == 'franja'] * (W2, H), np.zeros((parte == 'franja').sum(), int), W2, H, alarga=.6)[0] == 0; r, g, b = np.moveaxis(px[..., :3], -1, 0); verm = q & (g < .555 * r); px[verm, :3] = np.array((.490, .310, .175)) * (px[verm, :3].mean(1, keepdims=True) / .30).clip(.6, 1.15)
    # ---- um calombo da mecha antiga fura a mecha nova em cima da orelha direita: recolhe para dentro
    k = np.unique(D['F'][parte == 'franja']); d = np.linalg.norm(D['P'][k] - (-.0950, -.0270, 1.1010), axis=1); m = k[d < .016]; rd = -unis(D['P'][m] - CENTRO) * (.010 * suave(.016, .009, d[d < .016]))[:, None]; D['P'][m] = D['P'][m] + rd; print('[noite] calombo:', len(m), 'pontos')
    for n in D['formas']:
        if n != 'base': D['formas'][n][m] += rd
    # ---- farelo azul da jardineira na ponta dos dedos: pega a cor do vizinho de pele
    cu = D['UV'][0].reshape(-1, 3, 2); c = cu.mean(1); cor = px[np.clip((c[:, 1] * H).astype(int), 0, H - 1), np.clip((c[:, 0] * W2).astype(int), 0, W2 - 1)]; ruim = np.where((parte == 'mao') & (cor[:, 2] > cor[:, 0] * .8))[0]; boa = np.where((parte == 'mao') & (cor[:, 2] < cor[:, 0] * .75))[0]; C = D['P'][D['F']].mean(1)
    for i in ruim: j = boa[np.argmin(np.linalg.norm(C[boa] - C[i], axis=1))]; cu[i] = cu[j]
    D['UV'][0] = cu.reshape(-1, 2)
    # ---- peças novas
    M = Monte(nomes); cheia = veste(M, R, pesos); botoes(M, cheia); meias(M, pesos); cabelo(M, W1); Mb = Monte(['x']); bone(Mb)
    # ---- o que fica do corpo de dia
    pe_, no_ = CORTE; tri = lambda a, k: a.reshape(-1, 3, k); f = np.where(fica)[0]; g = (D['P'] - pe_) @ no_; g[(D['P'][:, 2] > 1.03) | (np.hypot(D['P'][:, 0], D['P'][:, 1] + .013) > .075)] = 1; franja = np.unique(D['F'][parte == 'franja']); g[franja] = 1; fn = list(D['formas'])
    pts, k, Fn, Cn, beira = talha(D['P'], D['F'][f], g, [tri(u, 2)[f] for u in D['UV']] + [tri(D['N'], 3)[f]], [D['W']] + [D['formas'][n] for n in fn]); P0 = pts[0]; F0 = np.concatenate([D['F'][f][k], Fn]); CA = [np.concatenate([c, d]) for c, d in zip([tri(u, 2)[f][k] for u in D['UV']] + [tri(D['N'], 3)[f][k]], Cn)]; CA[3] = unis(CA[3]); fo0 = dict(zip(fn, pts[2:])); fo0['base'] = P0
    pescoco(M, D, px, P0, pts[1], fo0, beira, F0, CA[0], CA[3]); at = Atlas(D, fica, px, M.pecas + Mb.pecas); pinta(at, M, cheia, Mb)
    usa, F = np.unique(F0, return_inverse=True); F = F.reshape(-1, 3); P = P0[usa]; UV = [c.reshape(-1, 2) for c in CA[:3]]; UV[0] = at.muda(CA[0]).reshape(-1, 2); N = CA[3].reshape(-1, 3); W = pts[1][usa]; fo = {k: v[usa] for k, v in fo0.items()}
    # a mão de dia tem agulhas (um ponto só, longe da roda de vizinhos dele): em repouso ficam deitadas na palma, com o punho dobrado viram espinho. O ponto volta para a roda.
    for i in np.unique(F[np.abs(P[F].mean(1)[:, 0]) > .24]):
        r = np.setdiff1d(F[(F == i).any(1)], i); c = P[r].mean(0); raio = np.linalg.norm(P[r] - c, axis=1).max(); h = np.linalg.norm(P[i] - c)
        if h > .015 and h > 2.2 * raio: print('[noite] agulha na mão', P[i].round(3), 'altura', h.round(3), 'roda', raio.round(3)); d = c - P[i]; P[i] = c; W[i] = W[r].mean(0); fo = {k: np.concatenate([v[:i], v[i:i + 1] + d, v[i + 1:]]) for k, v in fo.items()}
    guardados = len(F)
    for sg in (1, -1): a, d = map(np.array, BRACO[sg][2:]); ex = uni(d - a); P, F, UV, N, W, fo = estica_boca(P, F, UV, N, W, fo, lambda p, s=sg, a=a, ex=ex: p[0] * s > .2 and (p - a) @ ex < .185, lambda p, d=d, ex=ex: (lambda q: d - ex * .022 + (q - (q @ ex) * ex) * .92)(p - d), lambda p, ex=ex: p + ex * .016)
    # ---- junta
    nv = len(P); Vt, Ft, Ut, Nt, Wt = [P], [F], [UV[0]], [N], [W]; k = nv; Ki = [p['ilha'] + 1000 * i for i, p in enumerate(M.pecas)]
    for p in M.pecas: Vt.append(p['V']); Ft.append(p['F'] + k); Ut.append(at.uv(p).reshape(-1, 2)); Nt.append(p['N'][p['F']].reshape(-1, 3)); Wt.append(p['W']); k += len(p['V'])
    nn = sum(len(p['F']) for p in M.pecas) * 3; V, Ff = np.concatenate(Vt), np.concatenate(Ft); fora = [np.concatenate([UV[1], np.tile((0, 50), (nn, 1))]), np.concatenate([UV[2], np.zeros((nn, 2))])]; desl = lambda n: np.concatenate([p['formas'].get(n, np.zeros((len(p['V']), 3))) for p in M.pecas]); formas = {n: np.concatenate([q, V[nv:] + (desl(n) if n != 'base' else 0)]) for n, q in fo.items()}
    print('[noite] triângulos:', {'guardado': len(F), **{n: sum(len(p['F']) for p in M.pecas if p['tinta'].rstrip('-0123456789') == n) for n in dict.fromkeys(p['tinta'].rstrip('-0123456789') for p in M.pecas)}}, 'total', len(Ff))
    G = cria(NOITE, V, Ff, [np.concatenate(Ut)] + fora, np.concatenate(Wt), nomes, np.concatenate(Nt), formas, ro, mat)
    # ---- as de longe: a cabeça e as mãos vêm das versões leves de dia; o resto, da malha de perto com menos triângulos
    arv = BVHTree.FromPolygons(D['P'].tolist(), D['F'].tolist()); leves = []; _, cola = np.unique(np.round(UV[0], 5), axis=0, return_inverse=True); cola = cola.ravel().reshape(-1, 3); ilhas = np.concatenate([-1 - pedacos(cola.max() + 1, cola)[cola[:, 0]], np.concatenate(Ki)])        # o pescoço das leves de dia usa pintura que hoje é de outra peça: pega da malha nova
    for l, suf, alvo in ((l1, '_lod1', 14000), (l2, '_lod2', 3600)):
        d = le(l); C = d['P'][d['F']].mean(1); f = np.array([fica[arv.find_nearest(Vector(c))[2]] for c in C]); gl = (d['P'] - pe_) @ no_ + .004; gl[(d['P'][:, 2] > 1.03) | (np.hypot(d['P'][:, 0], d['P'][:, 1] + .013) > .075)] = 1
        # o pescoço de dia sai pelo mesmo corte limpo da malha de perto (4 mm mais baixo, para as duas peles se cobrirem), e pega a pintura da malha nova: a dele hoje é de outra peça
        (Pl, Wl), k_, Fc, Cc, _ = talha(d['P'], d['F'][f], gl, [tri(d['UV'][0], 2)[f]], [d['W']]); Fl = np.concatenate([d['F'][f][k_], Fc]); Ul = at.muda(np.concatenate([tri(d['UV'][0], 2)[f][k_], Cc[0]])); us, Fl = np.unique(Fl, return_inverse=True); Fl = Fl.reshape(-1, 3); Pl, Wl = Pl[us], Wl[us]; Cl = Pl[Fl].mean(1); baixo = np.where((Cl[:, 2] < 1.045) & (np.hypot(Cl[:, 0], Cl[:, 1] + .013) < .080))[0]; Ul[baixo] = devolve_uv(Pl, Fl[baixo], V, Ff, np.concatenate(Ut).reshape(-1, 3, 2), ilhas).reshape(-1, 3, 2)
        novos = np.arange(len(F), len(Ff)); de_quem = np.concatenate([np.full(len(p['F']), i) for i, p in enumerate(M.pecas)]); novos = novos[~np.isin(de_quem, [i for i, p in enumerate(M.pecas) if suf == '_lod2' and p['nome'].startswith('botao')])]; faixas = np.unique(np.concatenate([Ff[len(F):][de_quem == i].ravel() for i, p in enumerate(M.pecas) if p['nome'].startswith(('barra', 'punho', 'torn', 'gola'))])); uu, Fn = np.unique(Ff[novos], return_inverse=True); Fn = Fn.reshape(-1, 3); x = cria('x', V[uu], Fn, [np.concatenate(Ut)[(novos[:, None] * 3 + np.arange(3)).ravel()]], np.concatenate(Wt)[uu], nomes, None, None, ro, mat); m = x.modifiers.new('d', 'DECIMATE'); m.ratio = (alvo - len(Fl)) / len(Fn); g_ = x.vertex_groups.new(name='zz_solto'); Pu = V[uu]; so = np.max([suave(r, r * .55, np.linalg.norm(Pu - np.array(c_), axis=1)) for c_, r in LEVE], 0); so = np.maximum.reduce([so * (.8 if suf == '_lod1' else .3), .62 * np.isin(uu, faixas) * (suf == '_lod2'), .90 * suave(.082, .066, np.linalg.norm(Pu - GOLA[0], axis=1)) * (suf == '_lod2')]); [g_.add([int(i)], float(1 - w_), 'REPLACE') for i, w_ in enumerate(so)]; m.vertex_group = 'zz_solto'; m.vertex_group_factor = 1.; ativa(x)
        while x.modifiers.find('d') > 0: bpy.ops.object.modifier_move_up(modifier='d')
        bpy.ops.object.modifier_apply(modifier='d'); x.vertex_groups.remove(x.vertex_groups['zz_solto']); y = le(x); bpy.data.objects.remove(x); y['UV'][0] = devolve_uv(y['P'], y['F'], V, Ff[novos], np.concatenate(Ut).reshape(-1, 3, 2)[novos], np.concatenate(Ki)[novos - len(F)], de_quem[novos - len(F)]); j = [d['nomes'].index(n) for n in nomes]; tot = len(Fl) + len(y['F']); u0 = np.concatenate([Ul.reshape(-1, 2), y['UV'][0]]); c = cria(NOITE + suf, np.concatenate([Pl, y['P']]), np.concatenate([Fl, y['F'] + len(us)]), [u0, np.tile((0, 50), (tot * 3, 1)), np.zeros((tot * 3, 2))], np.concatenate([Wl[:, j], y['W']]), nomes, None, None, ro, mat); c.data.use_auto_smooth = False; leves.append(c); print('[noite]', c.name, len(Fl), '+', len(y['F']), '=', tot)
    # ---- o boné
    q, k = Mb.pecas, 0; Vb, Fb, Ub, Nb = [], [], [], []
    for p in q: Vb.append(p['V']); Fb.append(p['F'] + k); Ub.append(at.uv(p).reshape(-1, 2)); Nb.append(p['N'][p['F']].reshape(-1, 3)); k += len(p['V'])
    Vb, Fb = np.concatenate(Vb), np.concatenate(Fb); B = cria('cosme_bone', Vb, Fb, [np.concatenate(Ub), np.tile((0, 50), (len(Fb) * 3, 1)), np.zeros((len(Fb) * 3, 2))], None, None, np.concatenate(Nb), None, None, mat); print('[noite] boné', len(Fb), 'triângulos, caixa', Vb.min(0).round(3), Vb.max(0).round(3))
    for x in [o, l1, l2]: bpy.data.objects.remove(x)
    bpy.ops.outliner.orphans_purge(do_local_ids=True, do_recursive=True)
    novo = bpy.data.images.new(NOITE + '_cor', W2, H, alpha=True); novo.alpha_mode = 'CHANNEL_PACKED'; novo.pixels = at.px.ravel(); novo.filepath_raw = os.path.join(SAIDA, NOITE + '_cor.png'); novo.file_format = 'PNG'; novo.save()
    for x in [G] + leves: ombro_cosme.aplica(x, True)        # a cabeça da manga: depois da pintura e do UV, que assim não mudam
    exporta([G] + leves + [B, ro], ro, os.path.join(SAIDA, NOITE + '.fbx'), normais_das_formas(os.path.join(BASE, NOME + '.fbx')), len(D['P']), usa); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SAIDA, NOITE + '.blend')); print('[noite] pronto', SAIDA)


if __name__ == '__main__': tudo()
