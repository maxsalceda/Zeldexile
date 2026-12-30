"""O que é só do Sereno na malha: abre a boca. O modelo do Meshy traz a cabeça maciça, com um sulco pintado de língua; girar o queixo assim rasgaria o beiço.
Não roda sozinho: Tools/Curral/cur_malha.py lê este arquivo logo depois de soldar a malha (ba), com o original (alto) ainda pintado.
Tira o que é cor-de-rosa ou está escondido dentro do sulco e alisa a beirada; o céu da boca, a língua e os dentes vêm em cao_rig.py, a partir dessa beirada."""
from mathutils import Vector
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree
# uma cópia ainda fechada, leve e invisível: é nela que cao_rig.py calcula o peso dos ossos
fechado = ba.copy(); fechado.data = ba.data.copy(); fechado.name = fechado.data.name = 'fechado'; s.collection.objects.link(fechado); fechado.hide_render = True; ativa(fechado); _d = fechado.modifiers.new('m', 'DECIMATE'); _d.ratio = 30000 / len(ba.data.polygons); bpy.ops.object.modifier_apply(modifier='m'); fechado.data.materials.clear()
# em metros do jogo: a caixa onde a boca está
_o = P(ba); _k = V[:, 2].max() / 1.286; _in = lambda X: (np.abs(X[:, 0]) < .13 * _k) & (X[:, 1] < X[:, 1].min() + .27 * _k) & (X[:, 2] < 1.046 * _k) & (X[:, 2] > .895 * _k)
_me = alto.data; _li = np.empty(len(_me.loops), np.int32); _me.loops.foreach_get('vertex_index', _li); _u = np.empty(len(_li) * 2, np.float32); _me.uv_layers[0].data.foreach_get('uv', _u); _u = _u.reshape(-1, 2)
_im = max(bpy.data.images, key=lambda i: i.size[0]); _w, _h = _im.size; _px = np.empty(_w * _h * 4, np.float32); _im.pixels.foreach_get(_px); _px = _px.reshape(_h, _w, 4)
_c = np.zeros((len(V), 3)); _c[_li] = _px[np.clip((_u[:, 1] * _h).astype(int), 0, _h - 1), np.clip((_u[:, 0] * _w).astype(int), 0, _w - 1), :3]
_q = np.where(_in(V))[0]; _kd = KDTree(len(_q)); [_kd.insert(V[i], int(i)) for i in _q]; _kd.balance()
_n = len(_o); _cx = np.where(_in(_o))[0]; _m = np.zeros(_n, bool); _bv = BVHTree.FromPolygons([Vector(p) for p in _o], [tuple(p.vertices) for p in ba.data.polygons]); _rosa = np.zeros(_n, bool)
for i in _cx:
    r, gg, b = _c[_kd.find(_o[i])[1]]; _rosa[i] = r - gg > .10 and b - gg > -.03; nn = ba.data.vertices[i].normal; _m[i] = _rosa[i] or _bv.ray_cast(Vector(_o[i]) + nn * .002, nn, .04)[0] is not None
_e = np.empty(len(ba.data.edges) * 2, np.int32); ba.data.edges.foreach_get('vertices', _e); _e = _e.reshape(-1, 2)
def _cresce(m, k):
    for _ in range(k): a = m[_e].any(1); m = m.copy(); m[_e[a].ravel()] = True
    return m
def _ilhas(m):
    """O rótulo da ilha de cada ponto marcado."""
    r = np.where(m, np.arange(_n), _n); ed = _e[m[_e].all(1)]
    while True:
        a = r.copy(); mn = np.minimum(r[ed[:, 0]], r[ed[:, 1]]); np.minimum.at(r, ed[:, 0], mn); np.minimum.at(r, ed[:, 1], mn)
        if (a == r).all(): return r
_m = ~_cresce(~_cresce(_m, 4), 3); _r = _ilhas(_m); _v, _q = np.unique(_r[_rosa & _m], return_counts=True); _m = _r == _v[_q.argmax()]     # só a ilha da língua
_r = _ilhas(~_m); _v, _q = np.unique(_r[~_m], return_counts=True); _m |= _r != _v[_q.argmax()]                                            # o que sobrou solto lá dentro também sai
_f = _m.astype(float); _g = np.maximum(np.bincount(_e.ravel(), minlength=_n), 1)
for _ in range(14): _f = _f * .4 + .6 * (np.bincount(_e[:, 0], _f[_e[:, 1]], _n) + np.bincount(_e[:, 1], _f[_e[:, 0]], _n)) / _g
bm = bmesh.new(); bm.from_mesh(ba.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[f for f in bm.faces if sum(_f[v.index] for v in f.verts) > 1.5], context='FACES')
for _ in range(3):                                                        # pontas soltas da beirada
    x = [f for f in bm.faces if sum(e.is_boundary for e in f.edges) > 1]; bmesh.ops.delete(bm, geom=x, context='FACES')
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
for _ in range(25):
    p = {v: sum((e.other_vert(v).co for e in v.link_edges if e.is_boundary), Vector()) / 2 for v in bm.verts if sum(e.is_boundary for e in v.link_edges) == 2}
    for v, c in p.items(): v.co = v.co * .5 + c * .5
_b = [e for e in bm.edges if e.is_boundary]; _x = np.array([v.co[:] for e in _b for v in e.verts]); print('[cur] boca aberta:', int(_m.sum()), 'pontos fora; beirada', len(_b), 'arestas', _x.min(0).round(3), _x.max(0).round(3)); bm.to_mesh(ba.data); bm.free()
# a barriga lisa, no original e na cópia: sem anatomia que o jogo não precisa mostrar
def _barriga(ob):
    X = P(ob).astype(float); y = X[:, 1] / _k; al = np.interp(y, _ys, _zs) - .012 * (1 - np.clip(np.abs(X[:, 0]) / (.065 * _k), 0, 1) ** 2); d = al - X[:, 2]
    dentro = np.clip((.078 * _k - np.abs(X[:, 0])) / (.018 * _k), 0, 1) * np.clip((y - .07) / .05, 0, 1) * np.clip((.47 - y) / .05, 0, 1) * (d > 0) * (d < .12); X[:, 2] += d * dentro; ob.data.vertices.foreach_set('co', X.astype(np.float32).ravel()); ob.data.update(); return float((d * dentro).max())
_L = P(ba); _ys = np.linspace(.05, .48, 14); _zs = []
for y in _ys: q = _L[(np.abs(_L[:, 1] - y * _k) < .015) & (np.abs(np.abs(_L[:, 0]) - .066 * _k) < .008) & (_L[:, 2] > .36) & (_L[:, 2] < .62), 2]; _zs.append(q.min() if len(q) else np.nan)
_zs = np.array(_zs); _zs = np.where(np.isnan(_zs), np.nanmax(_zs), _zs); _zs = np.maximum.accumulate(_zs); print('[cur] barriga', _zs.round(3), 'subiu até', round(_barriga(ba), 3), round(_barriga(alto), 3))
