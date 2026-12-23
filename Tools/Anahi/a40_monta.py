"""a40: junta tudo no espaço dela: esqueleto (com LeftEye e RightEye), corpo cortado, rosto com formas e pesos, olhos e roupas. Sai Builds/anahi/a40.blend."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, bpy, json, time
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
t0 = time.time()
def diz(*a): print('[a40]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
rigK = json.load(open(A.KAYA + '/k52_rig.json', encoding='utf-8')); ZONAS = json.load(open(A.RAIZ + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/kaya_rig.json', encoding='utf-8'))['zonas']
# pesos do pescoço: os do corpo ainda inteiro (a20), sem os ossos do rosto dele
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a20.blend'); c = bpy.data.objects['Anahi_Corpo']; W0, g0 = U.matriz_pesos(c); g0 = list(g0); X0 = U.co(c); F0 = U.tris(c)[0]; mi = np.zeros(len(c.data.polygons), int); c.data.polygons.foreach_get('material_index', mi)
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a25.blend'); O = bpy.data.objects; arm = O['Anahi']; corpo = O['Anahi_Corpo']
if 'Anahi_Cabelo' in O: bpy.data.objects.remove(O['Anahi_Cabelo'])
z, y, uvz = np.load(A.OUT + '/a30.npz'), np.load(A.OUT + '/a31.npz'), np.load(A.OUT + '/a34.npz'); X, F, rot = z['X'], z['F'], z['rot']; n = len(X); CG = z['CG']; Rg = float(z['R'])
# ---- ossos dos olhos
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones; cab = eb['Head']
for nome, l in (('LeftEye', 1), ('RightEye', -1)):
    b = eb.new(nome); b.parent = cab; m = cab.matrix.to_3x3().to_4x4(); m.translation = Vector(CG * [l, 1, 1]); b.length = .02; b.matrix = m; b.length = .02; b.use_deform = True
bpy.ops.object.mode_set(mode='OBJECT')
# ---- pesos do rosto
G = list(g0); G += [k for k in ('Head',) if k not in G]; face = [i for i, k in enumerate(G) if k.startswith('Cabelo') or any(t in k for t in ('Jaw', 'Brow', 'Mouth'))]; W0 = W0.copy(); W0[:, G.index('Head')] += W0[:, face].sum(1); W0[:, face] = 0
bv = BVHTree.FromPolygons([tuple(p) for p in X0], [tuple(map(int, f)) for f in F0])
def pesos_em(P):
    o = np.zeros((len(P), len(G)))
    for i, p in enumerate(P):
        h = bv.find_nearest(Vector(p)); f = F0[h[2]]; a, b, c_ = X0[f]; v0, v1, v2 = b - a, c_ - a, np.array(h[0]) - a; d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1; de = d00 * d11 - d01 * d01; v, w = (d11 * d20 - d01 * d21) / de, (d00 * d21 - d01 * d20) / de; o[i] = W0[f].T @ np.clip([1 - v - w, v, w], 0, 1)
    return o / o.sum(1)[:, None]
gola = X[:, 2] - (1.357 + (X[:, 1] + .045) * .29); W = np.zeros((n, len(G))); W[:, G.index('Head')] = 1; k = (gola < .115) & (rot != 50) & (rot < 1); anel = rot == 50
W[k] = pesos_em(X[k]); W[anel] = pesos_em(X[anel]); 
# acima do queixo e da nuca tudo é cabeça
f = np.clip((gola - .075) / .035, 0, 1); f = f * f * (3 - 2 * f); alvo = np.zeros(len(G)); alvo[G.index('Head')] = 1; W = W * (1 - f)[:, None] + alvo * f[:, None]
E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); gr = np.bincount(E.ravel(), minlength=n)[:, None]
for _ in range(25):
    s = np.stack([np.bincount(E[:, 0], W[E[:, 1], j], n) + np.bincount(E[:, 1], W[E[:, 0], j], n) for j in np.nonzero(W.any(0))[0]], 1) / gr; j = np.nonzero(W.any(0))[0]; q = k & ~anel; W[np.ix_(q, j)] += .5 * (s - W[:, j])[q]
o4 = np.sort(W, 1)[:, -4][:, None]; W = np.where(W >= o4, W, 0); W[W < .004] = 0; W /= W.sum(1)[:, None]
queixo = X[:, 2] < 1.47; diz('ossos no pescoço:', {G[j]: round(float(W[anel][:, j].mean()), 3) for j in np.nonzero(W[anel].mean(0) > .002)[0]})
# o anel do corpo recebe exatamente os mesmos pesos
Wc, gc = U.matriz_pesos(corpo); gc = list(gc); Xc = U.co(corpo); assert gc == g0, 'ordem dos grupos'
from mathutils.kdtree import KDTree
kd = KDTree(len(Xc)); [kd.insert(Vector(p), i) for i, p in enumerate(Xc)]; kd.balance(); par = np.array([kd.find(Vector(p))[1:] for p in X[anel]]); ic = par[:, 0].astype(int); assert par[:, 1].max() < 2e-5, par[:, 1].max(); Wc[ic] = W[anel][:, :len(gc)]; U.poe_pesos(corpo, Wc, gc)
# ---- malha do rosto: pele, boca, traços
XT, FT, qual, tfu, XR, FR, corR, uR = [y[k_] for k_ in ('XT', 'FT', 'qual', 'tfu', 'XR', 'FR', 'corR', 'uR')]
P = np.vstack([X, XT, XR]); FF = np.vstack([F, FT + n, FR + n + len(XT)]); mat = np.r_[np.zeros(len(F), int), np.ones(len(FT), int), np.full(len(FR), 2)]
# o contorno vira a ordem? as faces degeneradas saem
ar = np.linalg.norm(np.cross(P[FF[:, 1]] - P[FF[:, 0]], P[FF[:, 2]] - P[FF[:, 0]]), axis=1); bom = ar > 1e-12; diz('faces degeneradas: %d' % (~bom).sum())
yl = float(z['yl']); S, T = float(z['S']), z['T']; uT = (XT - T) / S; v = np.zeros(len(XT)); v[qual == 0] = tfu
ax = np.abs(uT[:, 0]); v[(qual == 1) | (qual == 2)] = (.10 + .75 * np.clip((uT[:, 1] - yl - .034) / .13, 0, 1))[(qual == 1) | (qual == 2)]; v[qual == 3] = np.clip((uT[:, 1] - yl - .05) / .22, 0, 1)[qual == 3]
uvT = np.stack([(qual + .5) / 4, .02 + .96 * v], 1); uvR = np.stack([(corR + .5) / 4, .02 + .96 * uR], 1); loops = np.vstack([uvz['fuv'].reshape(-1, 2), uvT[FT].reshape(-1, 2), uvR[FR].reshape(-1, 2)]).reshape(-1, 3, 2)[bom].reshape(-1, 2); FF, mat = FF[bom], mat[bom]
me = bpy.data.meshes.new('Anahi_Rosto'); me.from_pydata([tuple(p) for p in P], [], [tuple(map(int, f_)) for f_ in FF]); rosto = bpy.data.objects.new('Anahi_Rosto', me); bpy.context.scene.collection.objects.link(rosto)
me.uv_layers.new(name='UVMap').data.foreach_set('uv', loops.ravel()); me.polygons.foreach_set('material_index', mat)
def material(nome):
    m = bpy.data.materials.get(nome) or bpy.data.materials.new(nome); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); e = nt.nodes.new('ShaderNodeBsdfDiffuse'); s_ = nt.nodes.new('ShaderNodeOutputMaterial'); t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(A.OUT + '/tex/anahi_%s_cor.png' % nome, check_existing=True); nt.links.new(t.outputs[0], e.inputs[0]); nt.links.new(e.outputs[0], s_.inputs[0]); nt.nodes.active = t; return m
for k_ in ('rosto', 'boca', 'tracos'): me.materials.append(material(k_))
# zonas: rosto, cabeça, pescoço e orelhas, como no Kaya
Zf = np.full(len(P), ZONAS.index('cabeca')); u = (X - T) / S; Zf[:n][(u[:, 1] < -.05) & (u[:, 2] < .50)] = ZONAS.index('rosto'); Zf[n:] = ZONAS.index('rosto'); Zf[:n][(np.abs(u[:, 0]) > .43) & (u[:, 2] > -.02) & (u[:, 2] < .42)] = ZONAS.index('orelha_E'); Zf[:n][(np.abs(u[:, 0]) > .43) & (u[:, 2] > -.02) & (u[:, 2] < .42) & (u[:, 0] < 0)] = ZONAS.index('orelha_D')
pe = (gola < .075) & (rot == 0) & (np.hypot(X[:, 0], X[:, 1] - .01) < .11); Zf[:n][pe] = ZONAS.index('pescoco_alto'); Zf[:n][anel | pe & (gola < .040)] = ZONAS.index('pescoco_baixo')
lv = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', lv); U2 = np.stack([(Zf[lv] + .5) / 256, np.full(len(lv), .5)], 1); me.uv_layers.new(name='UV2').data.foreach_set('uv', U2.ravel()); me.uv_layers.active = me.uv_layers['UVMap']
# normais: a pele é uma só através do anel
def normal(P_, F_):
    N = np.zeros_like(P_); f_ = np.cross(P_[F_[:, 1]] - P_[F_[:, 0]], P_[F_[:, 2]] - P_[F_[:, 0]]); [np.add.at(N, F_[:, j], f_) for j in range(3)]; return N
Fc = U.tris(corpo)[0]; Nc = normal(Xc, Fc); Nf = normal(P, FF); ia = np.nonzero(anel)[0]; so = Nc[ic] + Nf[ia]; Nc[ic] = so; Nf[ia] = so; Nc /= np.maximum(np.linalg.norm(Nc, axis=1), 1e-12)[:, None]; Nf /= np.maximum(np.linalg.norm(Nf, axis=1), 1e-12)[:, None]
# pálpebra, lábio e sobrancelha rasos: a sombra dura do jogo passa inteira ou não passa (como no k53)
Ns = Nf.copy(); ex = lambda cx, cz, rx, rz: np.clip((1.35 - np.hypot((np.abs(u[:, 0]) - cx) / rx, (u[:, 2] - cz) / rz)) / .55, 0, 1); calma = np.maximum(np.maximum(ex(.20, .285, .13, .09), ex(0, -.05, .13, .07)), ex(.20, .40, .15, .04) * .7); calma = (calma * calma * (3 - 2 * calma)) * (rot < 40) * (u[:, 1] < -.1)
for _ in range(3):
    lis = Ns[:n].copy()
    for _ in range(60): lis = .5 * lis + .5 * np.stack([np.bincount(E[:, 0], lis[E[:, 1], a], n) + np.bincount(E[:, 1], lis[E[:, 0], a], n) for a in range(3)], 1) / gr
    lis /= np.maximum(np.linalg.norm(lis, axis=1), 1e-9)[:, None]; Ns[:n] = Nf[:n] + (lis - Nf[:n]) * calma[:, None]; Ns /= np.maximum(np.linalg.norm(Ns, axis=1), 1e-9)[:, None]
# cílios e sobrancelhas tomam a normal da pele mais próxima
kd = KDTree(n); [kd.insert(Vector(p), i) for i, p in enumerate(X)]; kd.balance(); Ns[n + len(XT):] = Ns[[kd.find(Vector(p))[1] for p in XR]]
for m_, N_ in ((me, Ns), (corpo.data, Nc)): m_.use_auto_smooth = True; m_.auto_smooth_angle = np.pi; m_.polygons.foreach_set('use_smooth', np.ones(len(m_.polygons), bool)); m_.normals_split_custom_set_from_vertices(N_.tolist())
# cor de vértice: contorno (alfa mais fino nas dobras da orelha, da pálpebra e dos lábios)
fino = np.zeros(n); fino[(rot >= 1) & (rot <= 7)] = 1; fino[(rot >= 20) & (rot <= 26)] = 1; fino[np.isin(Zf[:n], [ZONAS.index('orelha_E'), ZONAS.index('orelha_D')])] = .8
for _ in range(4): fino = .5 * fino + .5 * (np.bincount(E[:, 0], fino[E[:, 1]], n) + np.bincount(E[:, 1], fino[E[:, 0]], n)) / gr[:, 0]
COR = corpo.data.color_attributes[0].name; cor = np.ones((len(P), 4), np.float32); cor[:n, 3] = 1 - .85 * np.clip(fino, 0, 1); cor[n:, 3] = 0; me.color_attributes.new(COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor.ravel())
WR = np.zeros((len(P), len(G))); WR[:, G.index('Head')] = 1; WR[:n] = W; U.poe_pesos(rosto, WR, G)
rosto.shape_key_add(name='Basis'); nomes = [str(k_) for k_ in y['nomes']]; D = np.concatenate([y['D'], y['DT'], y['DR']], 1).astype(float)
for i, nome in enumerate(nomes): kb = rosto.shape_key_add(name=nome); kb.data.foreach_set('co', (P + D[i]).ravel()); kb.value = 0
# ---- olhos
Xg, Fg = z['X_globo'], z['F_globo']; m_ = len(Xg); Po = np.vstack([Xg + CG, Xg + CG * [-1, 1, 1]]); Fo = np.vstack([Fg, Fg + m_]); mo = bpy.data.meshes.new('Anahi_Olhos'); mo.from_pydata([tuple(p) for p in Po], [], [tuple(map(int, f_)) for f_ in Fo]); olhos = bpy.data.objects.new('Anahi_Olhos', mo); bpy.context.scene.collection.objects.link(olhos)
lv = np.zeros(len(mo.loops), int); mo.loops.foreach_get('vertex_index', lv); q = np.vstack([Xg, Xg]) / (2 * Rg); mo.uv_layers.new(name='UVMap').data.foreach_set('uv', np.stack([.5 + q[lv, 0], .5 + q[lv, 2]], 1).ravel()); mo.uv_layers.new(name='UV2').data.foreach_set('uv', np.stack([(lv >= m_).astype(float), np.full(len(lv), .5)], 1).ravel()); mo.uv_layers.active = mo.uv_layers['UVMap']; mo.materials.append(material('olhos')); mo.polygons.foreach_set('use_smooth', np.ones(len(mo.polygons), bool))
Wo = np.zeros((2 * m_, 2)); Wo[:m_, 0] = 1; Wo[m_:, 1] = 1; U.poe_pesos(olhos, Wo, ['LeftEye', 'RightEye'])
for o in (rosto, olhos): o.parent = arm; md = o.modifiers.new('Armature', 'ARMATURE'); md.object = arm
if not any(m.type == 'ARMATURE' for m in corpo.modifiers): corpo.modifiers.new('Armature', 'ARMATURE').object = arm
for o, ms in (('Anahi_Corpo', ('corpo', None, 'maos')), ('Anahi_Camisa', ('traje',)), ('Anahi_Calca', ('traje',)), ('Anahi_Alpercatas', ('alpercatas',)), ('Anahi_Correia', ('correia',))):
    for i, k_ in enumerate(ms):
        if k_ and i < len(O[o].material_slots): O[o].material_slots[i].material = material(k_)
bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a40.blend', compress=True); diz('rosto: %d vértices, triângulos por parte %s, %d formas; corpo %d; %d ossos' % (len(P), np.bincount(mat).tolist(), len(nomes), len(Xc), len(arm.data.bones)))
