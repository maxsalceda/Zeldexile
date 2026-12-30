"""Monta o goblin: corpo + peças, pesos, UV, oclusão, textura pintada, esqueleto e LOD. Salva goblin.blend e goblin_cor.png.
Uso: blender -b --python gob_modelo.py [-- rapido]"""
import os, subprocess, sys, time
import numpy as np
import bpy, bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI)
import gob_sdf as G, gob_pecas as Q, gob_pesos as W
OUT = os.environ.get('GOB_SAIDA') or os.path.join(AQUI, '..', '..', 'Builds', 'goblin'); RAP = 'rapido' in sys.argv
TEX = 2048 if RAP else 4096; T0 = time.time()
def diz(*a): print('[gob]', round(time.time() - T0, 1), *a, flush=True)

bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene


def malha(nome, v, f):
    me = bpy.data.meshes.new(nome); me.from_pydata([tuple(x) for x in v], [], [list(map(int, x)) for x in f]); me.update()
    o = bpy.data.objects.new(nome, me); sc.collection.objects.link(o); return o


# ---------- corpo: malha densa do campo, reduzida
v, f = G.polygonize(.005 if RAP else .0035); diz('campo', len(v)); o = malha('corpo', v, f)
bpy.context.view_layer.objects.active = o; o.select_set(True)
m = o.modifiers.new('d', 'DECIMATE'); m.ratio = 34000 / (2 * len(f)); bpy.ops.object.modifier_apply(modifier='d')
cv = np.array([x.co[:] for x in o.data.vertices]); cf = [list(p.vertices) for p in o.data.polygons]; diz('corpo', len(cv), len(cf))
bpy.data.objects.remove(o)
cn = G.grad(G.body_full, cv); cn /= np.maximum(np.linalg.norm(cn, axis=1, keepdims=True), 1e-6)

# ---------- junta tudo
P = Q.todas(); nc = len(cv); V_ = [cv]; F_ = [list(x) for x in cf]; idf = [0] * len(cf); A = [np.zeros(nc)]; B = [np.zeros(nc)]; S = [np.zeros(nc)]; k = nc
nomes = list(W.BONES); wt = [np.zeros((nc, len(nomes)))]
for n, x in W.corpo(cv).items(): wt[0][:, nomes.index(n)] = x
for p in P:
    V_.append(p.v); F_ += [[i + k for i in x] for x in p.f]; idf += [p.id] * len(p.f); A.append(p.a); B.append(p.b); S.append(p.seed); k += len(p.v)
    w = np.zeros((len(p.v), len(nomes)))
    for n, x in p.w.items(): w[:, nomes.index(n)] += x
    wt.append(w)
V_ = np.concatenate(V_); A = np.concatenate(A); B = np.concatenate(B); S = np.concatenate(S); wt = np.concatenate(wt)
o = malha('goblin', V_, F_); me = o.data; diz('total', len(V_), 'faces', len(F_))

# suaviza os pesos do corpo e limita a 4 ossos
ed = np.array([e.vertices[:] for e in me.edges if e.vertices[0] < nc and e.vertices[1] < nc]); deg = np.bincount(ed.ravel(), minlength=nc)[:, None]
w = wt[:nc]
for _ in range(3):
    s = np.zeros_like(w); np.add.at(s, ed[:, 0], w[ed[:, 1]]); np.add.at(s, ed[:, 1], w[ed[:, 0]]); w = .5 * w + .5 * s / np.maximum(deg, 1)
h = cv - G.HEAD; boca = (np.abs(h[:, 0]) < .13) & (h[:, 1] < -.05) & (np.abs(h[:, 2] - G.mouth(np.abs(h[:, 0]))) < .03)
w[boca] = wt[:nc][boca]; wt[:nc] = w  # o corte da boca fica nítido
cut = np.sort(wt, 1)[:, -4][:, None]; wt = np.where(wt >= np.maximum(cut, .004), wt, 0); wt /= wt.sum(1, keepdims=True)

# ---------- normais: do campo no corpo, lisas nas peças
for p in me.polygons: p.use_smooth = True
me.calc_normals_split(); vn = np.zeros((len(V_), 3)); tri = []
for p, i in zip(me.polygons, idf):
    q = p.vertices
    for j in range(1, len(q) - 1): tri.append((q[0], q[j], q[j + 1]))
tri = np.array(tri); fn = np.cross(V_[tri[:, 1]] - V_[tri[:, 0]], V_[tri[:, 2]] - V_[tri[:, 0]])
for j in range(3): np.add.at(vn, tri[:, j], fn)
vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12); geo = vn[:nc].copy(); bom = (geo * cn).sum(1) > .5; vn[:nc] = np.where(bom[:, None], cn, geo)
diz('normais do campo em', round(bom.mean() * 100, 1), '%')

# ---------- oclusão por raios
bvh = BVHTree.FromPolygons([Vector(x) for x in V_], [tuple(map(int, t)) for t in tri]); nr = 24 if RAP else 48
g = np.arange(nr) + .5; ph = np.arccos(1 - 2 * g / nr); th = np.pi * (1 + 5 ** .5) * g; dirs = np.stack([np.cos(th) * np.sin(ph), np.sin(th) * np.sin(ph), np.cos(ph)], 1); ao = np.zeros(len(V_))
for i in range(len(V_)):
    n = vn[i]; d = dirs[dirs @ n > .05]; org = Vector(V_[i] + n * .0025); s = t = 0.
    for e in d:
        c = e @ n; hit = bvh.ray_cast(org, Vector(e), .22); t += c; s += c * (1. if hit[0] is None else min(1., hit[3] / .22) ** .7 * .8)
    ao[i] = s / max(t, 1e-6)
ds = np.array([e.vertices[:] for e in me.edges]); dg = np.maximum(np.bincount(ds.ravel(), minlength=len(V_)), 1)
for _ in range(3):  # sem grão entre vértices: a borda da sombra pintada sai lisa
    s = np.zeros(len(V_)); np.add.at(s, ds[:, 0], ao[ds[:, 1]]); np.add.at(s, ds[:, 1], ao[ds[:, 0]]); ao = .4 * ao + .6 * s / dg
diz('oclusão', ao.min().round(2), ao.mean().round(2))

# ---------- UV
bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = o; o.select_set(True)
# projeta por região, para o lábio não cair em cima do queixo nem o miolo da orelha em cima da cabeça
reg = np.array([0] * len(cf) + [20 + i for i in idf[len(cf):]]); fc = np.array([V_[list(p.vertices)].mean(0) for p in me.polygons[:len(cf)]]); q = fc.copy(); q[:, 0] = np.abs(q[:, 0]); hh = q - G.HEAD
mz = hh[:, 2] - G.mouth(np.minimum(hh[:, 0], .13)); frente = (hh[:, 1] < -.03) & (q[:, 2] > .78); dentro = frente & (G.head(q, False) < -.004) & (np.abs(mz) < .03)
r = np.zeros(len(cf), int); r[q[:, 2] > .86] = 1; r[frente & (mz < -.014)] = 2; r[frente & (mz >= -.014) & (mz < 0)] = 3; r[frente & (mz >= 0) & (mz < .016)] = 4; r[dentro] = 5
r[G.ear(q) < .004] = 6; r[(q[:, 2] < .72) & (q[:, 0] > .2)] = 7; r[q[:, 2] < .11] = 8
cob = BVHTree.FromPolygons([Vector(x) for x in V_], [list(p.vertices) for p, i in zip(me.polygons, idf) if i in (4, 7, 9)]); fn_ = np.array([p.normal[:] for p in me.polygons[:len(cf)]])
nar = (q[:, 0] < .062) & (hh[:, 1] < -.135) & (np.abs(hh[:, 2] + .035) < .055); lat = np.abs(fn_[:, 0]) > .45; r[nar] = 15; r[nar & lat] = np.where(fc[nar & lat][:, 0] > 0, 13, 14); r[nar & (fn_[:, 2] < -.35)] = 12  # nariz em quatro faces: dobrado numa só projeção, um lado caía sobre o outro
vela = np.array([cob.ray_cast(Vector(a + n * .001), Vector(n), .035)[0] is not None for a, n in zip(fc, fn_)]); r[vela & (r < 2)] += 10  # pele debaixo do capacete, da capa e do saiote
reg[:len(cf)] = r; uv = np.zeros((len(me.loops), 2)); me.uv_layers.new(name='UVMap')
for k in np.unique(reg):
    me.polygons.foreach_set('select', reg == k); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_mode(type='FACE'); bpy.ops.uv.smart_project(angle_limit=1.0, island_margin=.0008, area_weight=.2); bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
# o que se vê de perto ganha textura; o que fica coberto perde
esc = {1: 1.5, 2: 1.5, 3: 1.5, 4: 1.5, 5: 1., 12: 1.5, 13: 1.5, 14: 1.5, 15: 1.5, 6: 1.25, 7: 1.2, 8: 1.1, 10: .4, 11: .4, 21: 1.5, 23: 1.3, 25: .75, 27: .85, 30: .9}; z_ = np.ones(len(me.loops))
for p, k in zip(me.polygons, reg): z_[list(p.loop_indices)] = esc.get(int(k), 1.)
uv = np.zeros(len(me.loops) * 2); me.uv_layers[0].data.foreach_get('uv', uv); me.uv_layers[0].data.foreach_set('uv', (uv.reshape(-1, 2) * z_[:, None]).ravel())
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True, margin=.0010)
bpy.ops.object.mode_set(mode='OBJECT'); uv = np.zeros(len(me.loops) * 2); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
tl = []; tp = []
for p, i in zip(me.polygons, idf):
    L = list(p.loop_indices)
    for j in range(1, len(L) - 1): tl.append((L[0], L[j], L[j + 1])); tp.append(i)
tl = np.array(tl); tp = np.array(tp); lv = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', lv); diz('uv')

# ---------- rasteriza e pinta
dup = np.zeros((TEX, TEX), np.int8); quem = -np.ones((TEX, TEX), int); bar = np.zeros((TEX, TEX, 2)); UVp = uv[tl] * TEX - .5
for i, (a, b, c) in enumerate(UVp):
    lo = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int) - 1, 0); hi = np.minimum(np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1, TEX - 1)
    if (hi < lo).any(): continue
    X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); den = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
    if abs(den) < 1e-9: continue
    u = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / den; t = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / den
    z = np.minimum(np.minimum(u, t), 1 - u - t); mm = (z >= 0) | ((z > -.35) & (quem[Y, X] < 0) & (z * abs(den) ** .5 > -1.0))
    dn = z * abs(den) ** .5 > .7; dup[Y[dn], X[dn]] += 1
    quem[Y[mm], X[mm]] = i; bar[Y[mm], X[mm]] = np.stack([u[mm], t[mm]], 1)
dy_, dx_ = np.nonzero(dup > 1); dq = V_[lv[tl[quem[dy_, dx_]]]].mean(1); diz('texels disputados', len(dy_), 'na cabeça', int((dq[:, 2] > .86).sum()))
ys, xs = np.nonzero(quem >= 0); ti = quem[ys, xs]; u, t = np.clip(bar[ys, xs], -.2, 1.2).T; ww = np.stack([1 - u - t, u, t], 1); vi = lv[tl[ti]]
def lerp(x): return (x[vi] * (ww[..., None] if x.ndim > 1 else ww)).sum(1)
PP = lerp(V_); NN = lerp(vn); NN /= np.maximum(np.linalg.norm(NN, axis=1, keepdims=True), 1e-9); sd = S[vi[:, 0]]; diz('texels', len(ti), round(len(ti) / TEX ** 2 * 100), '%')
# distância da pele até a peça mais próxima (pálpebras, olhos, dentes, garras e língua têm borda própria), texel a texel onde importa
de = np.array([i > 0 and i not in (1, 3, 12, 15) for i in idf]); bp = BVHTree.FromPolygons([Vector(x) for x in V_], [list(p.vertices) for p, q in zip(me.polygons, de) if q])
pp = tp[ti]; perto = np.ones(len(ti)); gr = np.ones((TEX // 4 + 1, TEX // 4 + 1)); am = np.nonzero((pp == 0) & (ys % 4 == 0) & (xs % 4 == 0))[0]
for j in am:  # de quatro em quatro texels acha onde há peça por perto; ali mede cada texel, para o traço não sair em degraus
    h_ = bp.find_nearest(Vector(PP[j]), .011)
    if h_[0] is not None: gr[ys[j] // 4, xs[j] // 4] = 0
z_ = gr.copy()
for dy in (-1, 0, 1):
    for dx in (-1, 0, 1): z_ = np.minimum(z_, np.roll(gr, (dy, dx), (0, 1)))
am = np.nonzero((pp == 0) & (z_[ys // 4, xs // 4] == 0))[0]
for j in am:
    h_ = bp.find_nearest(Vector(PP[j]), .004)
    if h_[0] is not None: perto[j] = h_[3]
diz('contatos')
# a pintura roda fora do Blender, em vários processos; texels.npz fica para repintar sem refazer a malha (gob_pintar.py)
tmp = os.path.join(OUT, 'texels.npz'); png = os.path.join(OUT, 'goblin_cor.png'); area = sum(p.area for p in me.polygons); diz('texel', round((area / len(ti)) ** .5 * 1000, 2), 'mm em média')
np.savez(tmp, P=PP, N=NN, part=pp, a=lerp(A), b=lerp(B), seed=sd, ao=lerp(ao), perto=perto, ys=ys, xs=xs, tex=TEX)
subprocess.run(['python', os.path.join(AQUI, 'gob_pintar.py'), tmp, png], check=True)
im = bpy.data.images.load(png); im.alpha_mode = 'CHANNEL_PACKED'; diz('pintado')

# ---------- esqueleto
arm = bpy.data.armatures.new('goblin_rig'); ro = bpy.data.objects.new('goblin_rig', arm); sc.collection.objects.link(ro); bpy.context.view_layer.objects.active = ro
bpy.ops.object.mode_set(mode='EDIT')
for n, (a, b, p) in W.BONES.items():
    e = arm.edit_bones.new(n); e.head = a; e.tail = b
    if p: e.parent = arm.edit_bones[p]
    if n == 'arma': e.align_roll(Vector(G.HN * W.MX))
bpy.ops.object.mode_set(mode='OBJECT')
for j, n in enumerate(nomes):
    vg = o.vertex_groups.new(name=n)
    for i in np.nonzero(wt[:, j] > 0)[0]: vg.add([int(i)], float(wt[i, j]), 'REPLACE')
# largura do contorno por vértice: a silhueta grande pesa, o miúdo fica fino, olhos e língua não têm linha
esp = np.ones(len(V_)); larg = {1: 0., 3: .45, 4: 1.1, 5: .55, 6: .60, 7: .60, 8: .50, 9: .85, 10: .42, 11: .80, 12: .55, 13: .50, 14: .70, 15: 0.}; peca = np.zeros(len(V_), int)
for p, i in zip(me.polygons, idf): peca[list(p.vertices)] = i
for i, x in larg.items(): esp[peca == i] = x
esp[(peca == 0) & (S > .4)] = .35; q = cv.copy(); q[:, 0] = np.abs(q[:, 0])
ded = np.min([np.minimum(G.cone(q, *G.finger_chain(i)[:2], .02, .02), G.cone(q, *G.finger_chain(i)[2:], .02, .016)) for i in range(4)], 0)
esp[:nc] = np.where((ded < .006) | (q[:, 2] < .035), .62, 1.); s_ = G.ear_local(q)[0]; esp[:nc] = np.where(G.ear(q) < .004, 1. - .45 * np.clip(s_, 0, 1), esp[:nc])
vc = me.color_attributes.new('traco', 'FLOAT_COLOR', 'CORNER'); e_ = esp[lv]; vc.data.foreach_set('color', np.stack([e_, e_, e_, np.ones(len(e_))], 1).astype(np.float32).ravel())
me.use_auto_smooth = True; me.auto_smooth_angle = 3.14159; me.normals_split_custom_set_from_vertices([tuple(x) for x in vn])
mat = bpy.data.materials.new('goblin'); mat.use_nodes = True; nt = mat.node_tree; tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = im; nt.links.new(tx.outputs[0], nt.nodes['Principled BSDF'].inputs[0]); nt.nodes.active = tx; me.materials.append(mat)
# LOD: a mesma malha reduzida
l = o.copy(); l.data = me.copy(); l.name = 'goblin_lod'; sc.collection.objects.link(l); bpy.ops.object.select_all(action='DESELECT'); l.select_set(True); bpy.context.view_layer.objects.active = l
d = l.modifiers.new('d', 'DECIMATE'); d.ratio = .28; d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
for x in (o, l): x.parent = ro; md = x.modifiers.new('rig', 'ARMATURE'); md.object = ro
tri_ = lambda x: sum(len(p.vertices) - 2 for p in x.data.polygons); diz('triângulos', tri_(o), 'lod', tri_(l)); l.hide_render = True; l.hide_set(True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(os.path.join(OUT, 'goblin.blend'))); diz('salvo')
