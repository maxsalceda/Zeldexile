"""A madeira e o miolo de uma árvore.  blender -b -P arv_lenho.py -- <nome> <pasta>
Reduz tronco e galhos do modelo, assa neles a casca original (cor, relevo, fendas) e tira do volume das folhas (arv_folha.py) o miolo escuro
da copa e as duas cascas de longe. Grava <nome>_lenho.npz, em alturas da árvore, eixos do Blender."""
import bpy, bmesh, sys, os, time, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from arv_lista import MODELOS
nome, W = sys.argv[sys.argv.index('--') + 1:][:2]; cfg = MODELOS[nome]; T = time.time(); seco = cfg.get('seco'); de = cfg.get('de', nome); d = np.load(f'{W}/{de}.npz'); fo = np.load(f'{W}/{de}_folha.npz'); base, e = fo['base'], float(fo['escala'])
bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.samples = 1; s.cycles.use_denoising = False
def le(col, attr, n, t): a = np.empty(len(col) * n, t); col.foreach_get(attr, a); return a.reshape(-1, n) if n > 1 else a
def malha(nome, P, Q, uv=None):
    me = bpy.data.meshes.new(nome); me.vertices.add(len(P)); me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.loops.add(Q.size); me.loops.foreach_set('vertex_index', Q.astype(np.int32).ravel())
    me.polygons.add(len(Q)); k = Q.shape[1]; me.polygons.foreach_set('loop_start', np.arange(len(Q)) * k); me.polygons.foreach_set('loop_total', np.full(len(Q), k)); me.update(calc_edges=True)
    if uv is not None: me.uv_layers.new(name='uv').data.foreach_set('uv', uv.astype(np.float32).ravel())
    me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool)); ob = bpy.data.objects.new(nome, me); s.collection.objects.link(ob); return ob
def ativa(ob):
    for x in bpy.data.objects: x.select_set(False)
    ob.select_set(True); bpy.context.view_layer.objects.active = ob
def aplica(ob, tipo, **k):
    ativa(ob); m = ob.modifiers.new('m', tipo)
    for a, b in k.items(): setattr(m, a, b)
    bpy.ops.object.modifier_apply(modifier='m')
def copia(ob): c = ob.copy(); c.data = ob.data.copy(); s.collection.objects.link(c); return c
def reduz(ob, alvo): aplica(ob, 'TRIANGULATE'); aplica(ob, 'DECIMATE', ratio=min(1, alvo / len(ob.data.polygons)), use_collapse_triangulate=True)
def pecas(F, n):
    p = np.arange(n); E = np.concatenate([F[:, :2], F[:, 1:]])
    while len(E):
        a, b = p[E[:, 0]], p[E[:, 1]]; m = a != b; E, a, b = E[m], a[m], b[m]
        if not len(E): break
        lo, hi = np.minimum(a, b), np.maximum(a, b); o = np.argsort(-lo); p[hi[o]] = lo[o]
        while (p[p] != p).any(): p = p[p]
    return p
def borra(A, sig):
    k = np.exp(-.5 * (np.arange(-int(3 * sig + 1), int(3 * sig + 2)) / sig) ** 2).astype(np.float32); k /= k.sum(); r = len(k) // 2
    for x in range(3): A = sum(np.roll(A, i - r, x) * k[i] for i in range(len(k)))
    return A
def pele(A, iso, lo, q):
    A = A - iso; c = A > 0; n = A.shape; soma = np.zeros(tuple(x - 1 for x in n) + (3,), np.float32); conta = np.zeros(tuple(x - 1 for x in n), np.float32); quadros = []
    for x in range(3):
        a = np.moveaxis(A, x, 0); g = np.moveaxis(c, x, 0); t = np.zeros_like(a[:-1]); m = g[1:] != g[:-1]; t[m] = (a[:-1] / (a[:-1] - a[1:] + (a[:-1] == a[1:])))[m]; o = [y for y in range(3) if y != x]; i = np.argwhere(m); p = np.zeros((len(i), 3), np.float32); p[:, x] = i[:, 0] + t[m]; p[:, o[0]] = i[:, 1]; p[:, o[1]] = i[:, 2]; b = np.zeros((len(i), 3), int); b[:, x] = i[:, 0]; b[:, o[0]] = i[:, 1]; b[:, o[1]] = i[:, 2]; v = []
        for y, z in ((0, 0), (1, 0), (1, 1), (0, 1)): h = b.copy(); h[:, o[0]] -= y; h[:, o[1]] -= z; np.add.at(soma, tuple(h.T), p); np.add.at(conta, tuple(h.T), 1); v.append(np.ravel_multi_index(tuple(h.T), conta.shape))
        k = np.stack(v, 1); fora = g[:-1][m] ^ (x == 1); k[~fora] = k[~fora][:, ::-1]; quadros.append(k)
    k = np.concatenate(quadros); u, inv = np.unique(k, return_inverse=True); P = soma.reshape(-1, 3)[u] / conta.reshape(-1)[u, None]; return lo + (P + .5) * q, inv.reshape(-1, 4)
def incha(A, n):
    for _ in range(n):
        B = A.copy()
        for x in range(3): B |= np.roll(A, 1, x) | np.roll(A, -1, x)
        A = B
    return A
def macico(V, F, q, veda=0):
    """O corpo cheio que uma casca fecha: tudo o que o lado de fora não alcança."""
    a, b, c = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]; ar = np.linalg.norm(np.cross(b - a, c - a), axis=1) / 2; m = np.clip(np.ceil(ar / q ** 2 * 6), 3, 4000).astype(int); i = np.repeat(np.arange(len(F)), m); g = np.random.default_rng(1); r = g.random((len(i), 2)); k = r.sum(1) > 1; r[k] = 1 - r[k]
    P = a[i] + (b - a)[i] * r[:, :1] + (c - a)[i] * r[:, 1:]; lo = V.min(0) - 4 * q; n = np.ceil((V.max(0) + (4 + 2 * veda) * q - lo) / q).astype(int); casca = np.zeros(n, bool); casca[tuple(((P - lo) / q).astype(int).T)] = True; casca[:, :, :5] = True; fina = casca; casca = incha(casca, veda); fora = np.zeros(n, bool); fora[0] = fora[-1] = True; fora[:, 0] = fora[:, -1] = True; fora[:, :, -1] = True; antes = 0
    while fora.sum() != antes:
        antes = fora.sum()
        for x in range(3):
            for sen in (1, -1):
                A = np.moveaxis(fora, x, 0)[::sen]; C = np.moveaxis(casca, x, 0)[::sen]
                for j in range(1, len(A)): A[j] |= A[j - 1] & ~C[j]
    if veda: casca = fina; fora = incha(fora, veda) & ~fina      # fresta na casca do tronco: fecha antes de encher, e devolve a medida depois
    fora[:, :, :4] = True; fora[:, :, 4] = fora[:, :, 5]; return (~fora).astype(np.float32), lo
def galhos(A, lo, q, n):
    """O tronco e os n - 1 galhos mais compridos, como caminhos pelo meio da madeira: (pontos, raio em cada um)."""
    import heapq
    C = np.argwhere(A > .5); onde = -np.ones(A.shape, int); onde[tuple(C.T)] = np.arange(len(C)); viz = [(x, y, z) for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1) if x or y or z]
    N = np.stack([onde[tuple((C + v).T)] for v in viz], 1); chao = C[:, 2] <= C[:, 2].min() + 1; beira = C[((N < 0) & ~(chao[:, None] & (np.array(viz)[:, 2] < 0))).any(1)]; r = np.concatenate([np.sqrt(((C[i:i + 400, None] - beira[None]) ** 2).sum(-1).min(1)) for i in range(0, len(C), 400)]) + .5
    d = np.full(len(C), 1e9); pai = -np.ones(len(C), int); pe = np.where(C[:, 2] * q + lo[2] < .015)[0]; raiz = int(pe[r[pe].argmax()]); d[raiz] = 0; fila = [(0., raiz)]; L = np.linalg.norm(viz, axis=1); ordem = []; N = N.tolist(); custo = (1 + 6 / r).tolist()
    while fila:
        x, i = heapq.heappop(fila)
        if x > d[i]: continue
        ordem.append(i)
        for j, k in zip(N[i], L):
            if j >= 0 and x + k * custo[j] < d[j]: d[j] = x + k * custo[j]; pai[j] = i; heapq.heappush(fila, (d[j], j))
    ordem = np.array(ordem); passo = np.zeros(len(C)); passo[ordem[1:]] = np.linalg.norm(C[ordem[1:]] - C[pai[ordem[1:]]], axis=1); feito = np.zeros(len(C), bool); feito[raiz] = True; saida = []
    for _ in range(n):
        falta = np.zeros(len(C))
        for i in ordem[1:]:
            if not feito[i]: falta[i] = falta[pai[i]] + passo[i]
        falta[C[:, 2] * q + lo[2] < .16] = 0; i = int((falta * (1 + .4 * (C[:, 2] / C[:, 2].max()) * (not saida))).argmax())
        if falta[i] < 5: break
        c = [i]
        while not feito[c[-1]]: c.append(pai[c[-1]])
        feito[c] = True; c = c[::-1]; R = np.minimum.accumulate(r[c]) if saida else np.maximum.accumulate(r[c][::-1])[::-1]; saida.append((lo + (C[c] + .5) * q, R * q))
    return saida
def canos(G, desenho, gordo):
    """desenho: para o tronco e para os galhos, (lados, trechos, quantos)."""
    Vs, Ns, Fs, n, tem = [], [], [], 0, []; (kt, st, _), (kg, sg, m) = desenho
    for g, (P, R) in enumerate(G[:1 + m]):
        k, t = (kt, st) if g == 0 else (kg, sg); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; i = [0, len(P) - 1]
        while len(i) < t + 1:                                                # dobra onde o caminho mais se afasta da reta
            i.sort(); a = P[i]; w = np.searchsorted(i, np.arange(len(P)), side='right').clip(1, len(i) - 1); u = a[w] - a[w - 1]; f = (((P - a[w - 1]) * u).sum(1) / (u * u).sum(1)).clip(0, 1); f = np.linalg.norm(P - a[w - 1] - u * f[:, None], axis=1) + 1e-4 * np.minimum(l - l[np.array(i)[w - 1]], l[np.array(i)[w]] - l); f[i] = -1; i.append(int(f.argmax()))
        i.sort(); c, r = P[i].copy(), R[i] * gordo
        if g:                                                                 # nasce no meio de quem o segura
            a, b = (np.concatenate(x) for x in zip(*tem)); u = b - a; f = (((c[0] - a) * u).sum(1) / (u * u).sum(1)).clip(0, 1); j = a + u * f[:, None]; c[0] = j[np.linalg.norm(j - c[0], axis=1).argmin()]
        tem.append((c[:-1].copy(), c[1:].copy()))
        if g == 0: c[0, 2] = -.07
        r[-1] *= .45; d = np.gradient(c, axis=0); d /= np.linalg.norm(d, axis=1, keepdims=True); a = np.cross(d, [.31, .95, .05]); a /= np.linalg.norm(a, axis=1, keepdims=True); b = np.cross(d, a); w = np.arange(k) / k * 2 * np.pi
        N = a[:, None] * np.cos(w)[None, :, None] + b[:, None] * np.sin(w)[None, :, None]; Vs.append((c[:, None] + N * r[:, None, None]).reshape(-1, 3)); Ns.append(N.reshape(-1, 3))
        for j in range(t):
            for i in range(k): x, y = n + j * k + i, n + j * k + (i + 1) % k; Fs += [(x, y, x + k), (y, y + k, x + k)]
        n += (t + 1) * k
    return np.concatenate(Vs).astype(np.float32), np.concatenate(Ns).astype(np.float32), np.array(Fs, np.int32)
out = {}
# 1. O tronco e os galhos: sem farelo, sem a chapa do pé, fechados e lisos.
k = np.where(d['madeira'])[0]; F, U = d['F'][k], d['U'][k]; i, inv = np.unique(F, return_inverse=True); V = (d['V'][i] - base) * e * [1, cfg.get('fundo', 1), 1]; F = inv.reshape(-1, 3); a = d['a'][k] * e * e / 2; del d
c = V[F].mean(1); r = np.hypot(c[:, 0], c[:, 1]); raio = cfg.get('raio_pe', .14); fica = ~((c[:, 2] < cfg.get('chapa', .012)) & (r > raio * .8)); F, U, a = F[fica], U[fica], a[fica]
q = pecas(F, len(V))[F[:, 0]]; _, inv, cont = np.unique(q, return_inverse=True, return_counts=True); area = np.bincount(inv, a); fica = area[inv] > area.max() * cfg.get('solta', .006); F, U = F[fica], U[fica]; i, inv = np.unique(F, return_inverse=True); V = V[i]; F = inv.reshape(-1, 3)

# Galho afogado nas folhas ninguém vê: sai, e os triângulos ficam para o tronco.
D, lo, q = fo['vol_fundo'], fo['vol_lo'], float(fo['vol_q']); g = ((V[F].mean(1) - lo) / q).astype(int); dentro = ((g >= 0) & (g < D.shape)).all(1); g = np.clip(g, 0, np.array(D.shape) - 1); fica = ~(dentro & (not seco) & (D[g[:, 0], g[:, 1], g[:, 2]] > cfg.get('afogado', 2.2))); F, U = F[fica], U[fica]
m = pecas(F, len(V))[F[:, 0]]; _, inv, cont = np.unique(m, return_inverse=True, return_counts=True); fica = cont[inv] > cont.max() * (.02 if seco else .006); F, U = F[fica], U[fica]; i, inv = np.unique(F, return_inverse=True); V = V[i]; F = inv.reshape(-1, 3)
print('[lenho]', nome, 'faces', len(F), '%.0f s' % (time.time() - T), flush=True)
alto = malha('alto', V, F, U.reshape(-1, 2) * [1, -1] + [0, 1])
ba = copia(alto); ba.data.materials.clear()
if cfg.get('refeito'):      # tronco de cascas soltas, com frestas: a pele de um corpo cheio no lugar dele
    x = .005; A, lo = macico(V, F, x, 3); P, Q = pele(borra(A, .8), .45, lo, x); bpy.data.objects.remove(ba); ba = malha('refeito', P, Q); aplica(ba, 'REMESH', mode='VOXEL', voxel_size=x); aplica(ba, 'SMOOTH', factor=.5, iterations=4)
if len(ba.data.polygons) > 60000 and not cfg.get('refeito'): aplica(ba, 'DECIMATE', ratio=60000 / len(F)); aplica(ba, 'SMOOTH', factor=.4, iterations=3)
bm = bmesh.new(); bm.from_mesh(ba.data); bmesh.ops.holes_fill(bm, edges=[x for x in bm.edges if x.is_boundary and min(v.co.z for v in x.verts) > .05], sides=0); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(ba.data); bm.free()
reduz(ba, cfg.get('lenho', 3000))
# A sola não se vê, e a saia do pé desce para dentro da terra: em ladeira não fica fresta.
bm = bmesh.new(); bm.from_mesh(ba.data); bm.normal_update(); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z < -.5 and max(v.co.z for v in f.verts) < .03], context='FACES')
b = [x for x in bm.edges if x.is_boundary and max(v.co.z for v in x.verts) < .05]; g = bmesh.ops.extrude_edge_only(bm, edges=b)['geom']
for x in g:
    if isinstance(x, bmesh.types.BMVert): x.co.z = -.07
bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(ba.data); bm.free(); ba.data.polygons.foreach_set('use_smooth', np.ones(len(ba.data.polygons), bool))
liso = copia(ba); aplica(liso, 'SMOOTH', factor=.5, iterations=8)
for l in list(liso.data.uv_layers): liso.data.uv_layers.remove(l)
for l in list(ba.data.uv_layers): ba.data.uv_layers.remove(l)
ativa(liso); liso.data.uv_layers.new(name='uv'); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.006); bpy.ops.object.mode_set(mode='OBJECT')
ba.data.uv_layers.new(name='uv').data.foreach_set('uv', le(liso.data.uv_layers['uv'].data, 'uv', 2, np.float32).ravel()); bpy.data.objects.remove(liso); print('[lenho] malha', len(ba.data.polygons), '%.0f s' % (time.time() - T), flush=True)
# 2. A casca original na pintura nova.
mat = bpy.data.materials.new('a'); mat.use_nodes = True; nt = mat.node_tree; im = nt.nodes.new('ShaderNodeTexImage'); im.image = bpy.data.images.load(f'{W}/img_{de}.png'); emi = nt.nodes.new('ShaderNodeEmission'); nt.links.new(im.outputs[0], emi.inputs[0]); saida = [n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'][0]; bsdf = [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'][0]
alto.data.materials.append(mat); t = 1024; mb = bpy.data.materials.new('b'); mb.use_nodes = True; ba.data.materials.clear(); ba.data.materials.append(mb); no = mb.node_tree.nodes.new('ShaderNodeTexImage'); mb.node_tree.nodes.active = no
for x in ('visible_shadow', 'visible_diffuse', 'visible_glossy', 'visible_transmission'): setattr(ba, x, False)
for tipo in ('EMIT', 'NORMAL', 'AO'):
    g = bpy.data.images.new(tipo, t, t, alpha=False, float_buffer=True); g.colorspace_settings.name = 'Non-Color'; im.image.colorspace_settings.name = 'Non-Color'; no.image = g; nt.links.new((emi if tipo == 'EMIT' else bsdf).outputs[0], saida.inputs['Surface']); s.cycles.samples = 24 if tipo == 'AO' else 4
    if tipo == 'AO': s.world = s.world or bpy.data.worlds.new('w'); s.world.light_settings.distance = .03
    for x in bpy.data.objects: x.select_set(False)
    alto.select_set(True); ba.select_set(True); bpy.context.view_layer.objects.active = ba
    bpy.ops.object.bake(type=tipo, use_selected_to_active=True, cage_extrusion=.008, max_ray_distance=.03, margin=8, use_clear=True, **(dict(normal_space='OBJECT') if tipo == 'NORMAL' else {}))
    A = np.empty(t * t * 4, np.float32); g.pixels.foreach_get(A); out[tipo] = A.reshape(t, t, 4)[::-1, :, :3].astype(np.float16)
bpy.data.objects.remove(alto); print('[lenho] casca %.0f s' % (time.time() - T), 'falta %.3f' % (out['NORMAL'].sum(-1) < .02).mean(), flush=True)
def guarda(x, ob):
    ob.data.calc_loop_triangles(); f, l = le(ob.data.loop_triangles, 'vertices', 3, np.int32), le(ob.data.loop_triangles, 'loops', 3, np.int32); out[x + '_V'], out[x + '_N'], out[x + '_F'] = le(ob.data.vertices, 'co', 3, np.float32), le(ob.data.vertices, 'normal', 3, np.float32), f
    if ob.data.uv_layers: out[x + '_U'] = le(ob.data.uv_layers[0].data, 'uv', 2, np.float32)[l]
    return len(f)
n = [guarda('lenho0', ba)]
c = copia(ba); reduz(c, 1900); n.append(guarda('lenho1', c))
# A meia distância o tronco perde a pintura: um corpo fechado e simples, com a cor da casca em cada ponto.
q = cfg.get('voxel', .0075); A, lo = macico(out['lenho0_V'], out['lenho0_F'], q, 3 if seco else 2); P, Q = pele(borra(A, .8), .42, lo, q); k = pecas(np.concatenate([Q[:, :3], Q[:, [0, 2, 3]]]), len(P)); g, cont = np.unique(k, return_counts=True); Q = Q[np.isin(k, g[cont > cont.max() * .02])[Q[:, 0]]]; g, inv = np.unique(Q, return_inverse=True); c = malha('meio', P[g], inv.reshape(-1, 4)); aplica(c, 'REMESH', mode='VOXEL', voxel_size=q); aplica(c, 'SMOOTH', factor=.3, iterations=1); print('[lenho] corpo', len(Q), len(c.data.polygons)); reduz(c, 420); n.append(guarda('lenho2', c))
if seco:      # sem folha que os esconda, os galhos vão até o horizonte: canos pelo meio de cada um, mais grossos quanto mais longe
    G = galhos(A, lo, q, 14); n.pop()
    for x, desenho, gordo in (('lenho2', ((6, 7, 1), (4, 3, 13)), 1.12), ('lenho3', ((4, 4, 1), (3, 2, 9)), 1.25), ('lenho4', ((3, 2, 1), (3, 1, 5)), 1.6)): out[x + '_V'], out[x + '_N'], out[x + '_F'] = canos(G, desenho, gordo); n.append(len(out[x + '_F']))
u = out['lenho0_U'].reshape(-1, 2) % 1; E = out['EMIT']; v = np.zeros((len(out['lenho0_V']), 3)); w = np.zeros(len(v)); k = out['lenho0_F'].ravel(); np.add.at(v, k, E[np.clip(((1 - u[:, 1]) * t).astype(int), 0, t - 1), np.clip((u[:, 0] * t).astype(int), 0, t - 1)].astype(np.float32)); np.add.at(w, k, 1); v /= np.maximum(w, 1)[:, None]
x = out['lenho2_V']; g = np.exp(-((x[:, None] - out['lenho0_V'][None]) ** 2).sum(-1) / .02 ** 2) + 1e-12; out['lenho2_C'] = (g @ v / g.sum(1, keepdims=True)).astype(np.float32)
# De longe basta um cano que segue o tronco até sumir na copa.
P, lados = out['lenho0_V'], out['lenho0_F']; saia = float(np.percentile(fo['perto_em'][:, 2], 12)); topo = max(cfg.get('topo', saia + .10), .2)
for x, k, h in () if seco else (('lenho3', 5, 5), ('lenho4', 3, 2)):
    V3 = []; c0 = np.zeros(2); r0 = .05
    for z in np.linspace(0, 1, h) * topo:
        g = P[(np.abs(P[:, 2] - max(z, .012)) < .035) & (np.hypot(*(P[:, :2] - c0).T) < cfg.get('segue', .16))][:, :2]
        if len(g) > 3: c0 = (g.min(0) + g.max(0)) / 2; r = np.median(np.hypot(*(g - c0).T)); r0 = r if z == 0 else min(r, r0)
        t = np.arange(k) / k * 2 * np.pi; V3.append(np.c_[c0[0] + np.cos(t) * r0, c0[1] + np.sin(t) * r0, np.full(k, z if z > 0 else -.07)])
    N3 = np.tile(np.c_[np.cos(t), np.sin(t), 0 * t], (h, 1)); F3 = [q for j in range(h - 1) for i in range(k) for q in ((j * k + i, j * k + (i + 1) % k, (j + 1) * k + i), (j * k + (i + 1) % k, (j + 1) * k + (i + 1) % k, (j + 1) * k + i))]
    out[x + '_V'], out[x + '_N'], out[x + '_F'] = np.concatenate(V3).astype(np.float32), N3.astype(np.float32), np.array(F3, np.int32); n.append(len(F3))
# O que nenhum raio alcançou (a saia do pé) toma a cor do que está em volta.
vazio = out['NORMAL'].sum(-1) < .02
for k in ('EMIT', 'NORMAL', 'AO'):
    A = out[k].astype(np.float32); A[vazio] = 0; w = (~vazio).astype(np.float32); m = A.sum((0, 1)) / w.sum(); tem = ~vazio
    for r in (2, 4, 8, 16, 32):
        B, y = A.copy(), w.copy()
        for x in (0, 1): B = B + np.roll(B, r, x) + np.roll(B, -r, x); y = y + np.roll(y, r, x) + np.roll(y, -r, x)
        g = ~tem & (y > 0); A[g] = B[g] / y[g][:, None]; w[g] = 1; tem |= g
    A[~tem] = m; out[k] = A.astype(np.float16)
# 3. O miolo e as cascas: a pele do volume das folhas.
D, lo, q = fo['vol_d'], fo['vol_lo'], float(fo['vol_q'])
for x, sig, iso, alvo in () if seco else (('miolo0', *cfg.get('miolo', (1.2, .80)), 1500), ('miolo2', *cfg.get('miolo2', (1.2, .93)), 420), ('casco3', *cfg.get('casco', (2.6, .27)), 320), ('casco4', *cfg.get('casco4', (4.0, .22)), 44)):
    A = borra(D, sig); P, Q = pele(A, iso * np.percentile(A[A > .02], 99), lo, q); i = pecas(np.concatenate([Q[:, :3], Q[:, [0, 2, 3]]]), len(P)); u, cont = np.unique(i, return_counts=True); vale = np.isin(i, u[cont >= max(12, cont.max() * (.012 if x[0] == 'm' else .03))]); Q = Q[vale[Q[:, 0]]]; u, inv = np.unique(Q, return_inverse=True); ob = malha(x, P[u], inv.reshape(-1, 4)); reduz(ob, alvo); n.append(guarda(x, ob))
out['casca'] = out['EMIT'][~vazio].astype(np.float32).mean(0); np.savez(f'{W}/{nome}_lenho.npz', **out); print('[lenho]', nome, 'triângulos', n, '%.0f s' % (time.time() - T), flush=True)
