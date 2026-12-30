"""Luvas da Arara-azul, passo 2. O Meshy fez duas mãos esquerdas; vale a do losango, e a direita é o espelho dela. Cada falange da luva vai para o osso do mesmo dedo e a
superfície assenta na pele da mão (a de antes de an_porte.py).
  blender -b --factory-startup -P Tools/Anahi/arara/ara_luvas.py -- [pasta da foto]"""
import bpy, sys, json, numpy as np
sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
ENT = A.OUT + '/arara'; unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9); ss = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(v, float) - a) / (b - a), 0, 1))
z_ = np.load(ENT + '/luvas_reduzida.npz'); X, F, UV = z_['X'], z_['F'], z_['UV']; q = (X[F][:, :, 0] < -.02).all(1) & (X[F][:, :, 0].mean(1) < 0); F, UV = F[q], UV[q]; us, F = np.unique(F, return_inverse=True); F = F.reshape(-1, 3); X = X[us]
G = BVHTree.FromPolygons(X.tolist(), F.tolist()); J = {k: np.array(v) for k, v in json.load(open(A.OUT + '/a20_rig.json', encoding='utf-8'))['juntas'].items()}
# marcos lidos na foto de frente (500 px, 2.02 m de lado): base, meio, ponta do osso e ponta de cada dedo
MARCOS = dict(Pinky=[(52, 232), (37, 185), (32, 152), (28, 120)], Ring=[(84, 205), (80, 128), (86, 85), (93, 44)], Middle=[(121, 200), (127, 118), (138, 68), (148, 20)], Index=[(155, 210), (166, 130), (178, 87), (190, 45)], Thumb=[(172, 300), (200, 245), (214, 200), (214, 160)], Hand=[(115, 372)], ForeArm=[(105, 470)])
def ponto(px):
    x, z = (px[0] - 250) * .00404 + .002, (250 - px[1]) * .00404; h = []
    for dx, dz in ((0, 0), (.012, 0), (-.012, 0), (0, -.015), (0, -.03), (.02, -.03), (-.02, -.03)):
        a = G.ray_cast(Vector((x + dx, -1, z + dz)), Vector((0, 1, 0))); b = G.ray_cast(Vector((x + dx, 1, z + dz)), Vector((0, -1, 0)))
        if a[0] and b[0]: h.append((a[0][1] + b[0][1]) / 2)
        if len(h) == 2: break
    assert h, px; return np.array([x, np.mean(h), z])
M = {k: [ponto(p) for p in v] for k, v in MARCOS.items()}
seg = []                                                                         # (a, b na luva; a', b' na mão; grupo)
wr, w2 = M['Hand'][0], J['LeftHand']
for d in ('Index', 'Middle', 'Ring', 'Pinky', 'Thumb'):
    p = M[d]; r = [J['LeftHand%s%d' % (d, i)] for i in (1, 2, 3, 4)]
    for i in range(3): seg.append((p[i], p[i + 1], r[i], r[i + 1], d))
    if d != 'Thumb': seg.append((wr, p[0], w2, r[0], 'palma'))
e = unit(J['LeftForeArm'] - w2); lm = np.linalg.norm(M['Middle'][0] - wr); esc = np.linalg.norm(J['LeftHandMiddle1'] - w2) / lm; seg.append((wr, M['ForeArm'][0], w2, w2 + e * np.linalg.norm(M['ForeArm'][0] - wr) * esc, 'braco'))
# a normal das costas da mão: na luva é -y; na dela, do plano do pulso, indicador e mínimo
nG = np.array([0, -1., 0]); nH = unit(np.cross(J['LeftHandIndex1'] - w2, J['LeftHandPinky1'] - w2)); vB = w2 + (J['LeftHandMiddle1'] - w2) * .5; nH = nH if nH[0] > 0 else -nH; print('[ara] escala da mão %.3f' % esc, 'costas', nH.round(2))
polG, polH = unit(np.cross(M['Thumb'][3] - M['Thumb'][0], nG)), None; W = np.zeros((len(X), len(seg))); Q = np.zeros((len(seg), len(X), 3))
for k, (a, b, c, d, g) in enumerate(seg):
    u, L = unit(b - a), np.linalg.norm(b - a); v, L2 = unit(d - c), np.linalg.norm(d - c); s0, s1 = [unit(n - t * (n @ t)) for n, t in ((nG, u), (nH, v))]; t0, t1 = np.cross(u, s0), np.cross(v, s1); p = X - a; t = p @ u
    r = {'palma': esc, 'braco': esc}.get(g, esc * .95); al = np.where(t < 0, t * esc, np.where(t > L, L2 + (t - L) * esc, t * L2 / L)); Q[k] = c + al[:, None] * v + ((p @ s0)[:, None] * s1 + (p @ t0)[:, None] * t1) * r; tt = np.clip(t, 0, L); W[:, k] = 1 / (np.linalg.norm(p - tt[:, None] * u, axis=1) + .01) ** 6
# um dedo não puxa o outro: cada ponto fica com o dedo mais perto, a palma mistura
g_ = np.array([s[4] for s in seg]); W /= W.sum(1, keepdims=True); AR = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); GR = np.bincount(AR.ravel(), minlength=len(X))[:, None]
def espalha(V, n):
    for _ in range(n): V = .5 * V + .5 * np.stack([np.bincount(AR[:, 0], v[AR[:, 1]], len(X)) + np.bincount(AR[:, 1], v[AR[:, 0]], len(X)) for v in V.T], 1) / np.maximum(GR, 1)
    return V
W = espalha(W, 14); Y = np.einsum('vk,kvj->vj', W / W.sum(1, keepdims=True), Q); dedo = np.array(['palma', 'Index', 'Middle', 'Ring', 'Pinky', 'Thumb']); gr = np.stack([W[:, np.isin(g_, ['palma', 'braco'])].sum(1)] + [W[:, g_ == d].sum(1) for d in dedo[1:]], 1); dono = gr.argmax(1)
# ---- assenta na pele, dedo com dedo
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a53.blend'); O = bpy.data.objects; b = O['Anahi_Corpo']; XB, FB = U.co(b), U.tris(b)[0]; nomes = [g.name for g in b.vertex_groups]; dB = np.zeros(len(XB), int); nW = np.zeros(len(XB))
for v in b.data.vertices:
    for g in v.groups:
        if g.weight > nW[v.index]: nW[v.index] = g.weight; n = nomes[g.group]; dB[v.index] = next((i for i, d in enumerate(dedo) if i and 'Hand' + d in n), 0) if n.startswith('Left') else 0
mao = XB[FB][:, :, 0].min(1) > .27; alvo = [BVHTree.FromPolygons(XB.tolist(), FB[mao & ((dB[FB] == k).any(1) if k else (dB[FB] == 0).any(1))].tolist()) for k in range(6)]
def normais(P, F): n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); return unit(np.stack([np.bincount(F.ravel(), np.repeat(n[:, j], 3), len(P)) for j in range(3)], 1))
print('[ara] antes: a %.1f mm da pele no meio' % (np.median([alvo[dono[i]].find_nearest(Vector(Y[i]))[3] for i in range(0, len(Y), 40)]) * 1e3)); X0 = X
liga = ss(.85, .60, (X[:, 2] - wr[2]) * -4); solto = X[:, 2] < wr[2] - .10                # o punho fica largo, como veio
for n, fo in ((60, .4), (40, .7), (24, .9), (12, 1), (6, 1), (4, 1)):
    N = normais(Y, F); D = np.zeros_like(Y); w = np.zeros(len(Y))
    for i in np.nonzero(~solto)[0]:
        h = alvo[dono[i]].find_nearest(Vector(Y[i]), .03)
        if h[0] is not None and np.array(h[1]) @ N[i] > .2: D[i] = np.array(h[0]) + np.array(h[1]) * .0016 - Y[i]; w[i] = 1
    V = espalha(np.c_[D * w[:, None], w], n); Y = Y + V[:, :3] / np.maximum(V[:, 3], .08)[:, None] * fo * np.minimum(3 * V[:, 3], 1)[:, None]
e = np.array([(Y[i] - np.array(h[0])) @ np.array(h[1]) for i in np.nonzero(~solto)[0][::9] for h in [alvo[dono[i]].find_nearest(Vector(Y[i]))]]) * 1e3; print('[ara] luva a %.1f / %.1f / %.1f mm da pele (5, 50 e 95%%)' % tuple(np.percentile(e, [5, 50, 95])))
np.savez(ENT + '/luvas_ajustada.npz', X=np.vstack([Y, Y * [-1, 1, 1]]), F=np.vstack([F, F[:, ::-1] + len(Y)]), UV=np.vstack([UV, UV[:, ::-1]]), dono=np.r_[dono, dono])
if '--' in sys.argv and len(sys.argv) > sys.argv.index('--') + 1:
    S = sys.argv[-1]; sc = bpy.context.scene; me = bpy.data.meshes.new('L'); me.from_pydata(Y.tolist(), [], F.tolist()); o = O.new('Luva', me); sc.collection.objects.link(o); me.uv_layers.new(name='u').data.foreach_set('uv', UV.ravel()); me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); mt = bpy.data.materials.new('L'); mt.use_nodes = True; t = mt.node_tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(ENT + '/luvas_Image_0.png'); mt.node_tree.nodes.active = t; me.materials.append(mt)
    for q in O: q.hide_render = q.name not in ('Luva', 'Anahi_Corpo')
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'; cam = O.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = .30; sc.render.resolution_x = sc.render.resolution_y = 900
    for i, d in enumerate((nH, unit(nH + [0, -1.2, 0]), -nH, np.array([0, -1., 0]))): d = Vector(d); cam.location = Vector(vB + (vB - w2) * .8) + d * 2; cam.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); sc.render.filepath = S + '/lv%d.png' % i; bpy.ops.render.render(write_still=True)
