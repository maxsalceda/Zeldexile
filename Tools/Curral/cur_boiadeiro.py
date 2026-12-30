"""O boiadeiro no esqueleto dos moradores: sai Art/Meshy/moradores/boiadeiro_rig.fbx, que Tools/Moradores/mor_corpo.py leva para o jogo.
  blender -b Builds/curral/boiadeiro.blend -P cur_boiadeiro.py
Pega os ossos do Tião, põe cada junta no lugar medido neste corpo, pesa a pele com os braços abertos e os abaixa para o repouso dos outros moradores
(os movimentos são os mesmos quinze de todos; um repouso diferente torceria os braços)."""
import bpy, os, numpy as np
from mathutils import Vector, Matrix
from mathutils.kdtree import KDTree
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')).replace('\\', '/'); s = bpy.context.scene; o = bpy.data.objects['boiadeiro']
def ativa(*obs):
    for x in bpy.data.objects: x.select_set(False)
    for x in obs: x.select_set(True)
    bpy.context.view_layer.objects.active = obs[-1]
antes = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=R + '/Art/Meshy/moradores/tiao_rig.fbx'); novos = [x for x in bpy.data.objects if x not in antes]; ro = [x for x in novos if x.type == 'ARMATURE'][0]
for x in novos:
    if x.type != 'ARMATURE': bpy.data.objects.remove(x)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
ro.animation_data_clear(); [b.matrix_basis.identity() for b in ro.pose.bones]; ativa(ro); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
D0 = {b.name: (b.tail_local - b.head_local).normalized() for b in ro.data.bones}
# juntas deste corpo (m, frente em -Y); os braços já na direção de repouso dos moradores
J = dict(Hips=((0, .02, 1.0), (0, .025, 1.12)), Spine02=((0, .025, 1.12), (0, .03, 1.24)), Spine01=((0, .03, 1.24), (0, .035, 1.36)), Spine=((0, .035, 1.36), (0, .04, 1.43)), neck=((0, .04, 1.50), (0, .032, 1.595)), Head=((0, .032, 1.595), (.0, .0, 1.80)), head_end=((0, 0, 1.86), (0, -.03, 2.0)), headfront=((0, -.12, 1.595), (0, -.32, 1.595)))
for l, x in (('Left', 1), ('Right', -1)):
    om, a, b = Vector((x * .188, .035, 1.455)), .299, .262; d1, d2, d3 = [D0[l + k] for k in ('Arm', 'ForeArm', 'Hand')]; co = om + d1 * a; pu = co + d2 * b
    J.update({l + 'Shoulder': ((x * .035, .035, 1.45), om), l + 'Arm': (om, co), l + 'ForeArm': (co, pu), l + 'Hand': (pu, pu + d3 * .18), l + 'UpLeg': ((x * .098, .02, .93), (x * .152, .012, .515)), l + 'Leg': ((x * .152, .012, .515), (x * .168, .068, .115)),
              l + 'Foot': ((x * .168, .068, .115), (x * .172, -.045, .035)), l + 'ToeBase': ((x * .172, -.045, .035), (x * .176, -.165, .035))})
bpy.ops.object.mode_set(mode='EDIT')
for n, (a, z) in J.items():
    e = ro.data.edit_bones[n]; z0 = e.z_axis.copy(); e.use_connect = False; e.head, e.tail = Vector(a), Vector(z); e.align_roll(z0)
bpy.ops.object.mode_set(mode='POSE')
def vira(n, para):
    b = ro.pose.bones[n]; bpy.context.view_layer.update(); d = (b.tail - b.head).normalized(); q = d.rotation_difference(Vector(para)); m = b.matrix.copy(); b.matrix = Matrix.Translation(b.head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-b.head) @ m; bpy.context.view_layer.update()
volta = {n: ro.data.bones[n].matrix_local.copy() for n in J}
for l, x in (('Left', 1), ('Right', -1)):
    for k in ('Arm', 'ForeArm', 'Hand'): vira(l + k, (x, 0, 0))
bpy.ops.pose.armature_apply(selected=False); bpy.ops.object.mode_set(mode='OBJECT')
su = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((x - a) / (b - a), 0, 1))
def peca(k): f = np.array([d.value for d in o.data.attributes['rot'].data]); m = np.zeros(len(o.data.vertices), bool); m[[v for p in o.data.polygons if f[p.index] == k for v in p.vertices]] = True; return m
ROT = 'rot' in o.data.attributes        # a malha de Tools/Curral/rosalino traz a peça de cada triângulo: 1 camisa, 2 colete, 8 corda, 9 lenço
if ROT:
    from mathutils.bvhtree import BVHTree
    V = np.array([v.co[:] for v in o.data.vertices]); tr = [p.vertices[:] for p in o.data.polygons]; bv = BVHTree.FromPolygons(V.tolist(), tr); cg = peca(1) | peca(2); n_r = 0
    for i in np.where(cg & (V[:, 2] > 1.085) & (V[:, 2] < 1.37) & (np.abs(V[:, 0]) < .235) & ((np.abs(V[:, 0]) > .115) | (V[:, 1] > .05)))[0]:        # o que está atrás do colete (forro e camisa) fica a 11 mm dele: a cintura dobra sem furar
        d = Vector((V[i, 0] / .2, (V[i, 1] - .03) / .13, 0)).normalized(); dentro = o.data.vertices[int(i)].normal.dot(d) < -.15; q = Vector(V[i]) + d * (-.014 if dentro else .0004); fim = -.02        # na dobra da axila o forro já nasce do lado de fora: procura desde 14 mm para dentro
        while True:
            h = bv.ray_cast(q, d, .03 - fim)
            if h[0] is None: break
            fim = (h[0] - Vector(V[i])).dot(d) if h[1].dot(d) > .2 else fim; q = h[0] + d * .0004
            if (q - Vector(V[i])).dot(d) > .029: break
        if fim > (-.014 if dentro else .0015): o.data.vertices[int(i)].co -= d * max(0, .011 - fim) * float(su(1.085, 1.105, V[i, 2]) * su(1.37, 1.33, V[i, 2])); n_r += 1
    for i in np.where(peca(8))[0]: o.data.vertices[int(i)].co.x += .015 * float(su(1.0, .88, V[i, 2]))        # a corda sai da coxa, para o corpo sentado não a engolir
    o.data.update(); print('[cur] atrás do colete', n_r)
# ---- pesos numa pele fechada
V = np.array([v.co[:] for v in o.data.vertices]); No = np.array([v.normal[:] for v in o.data.vertices]); nb = [b.name for b in ro.data.bones if b.name not in ('head_end', 'headfront')]; ib = {n: i for i, n in enumerate(nb)}
for n in ('head_end', 'headfront'): ro.data.bones[n].use_deform = False
pr = o.copy(); pr.data = o.data.copy(); s.collection.objects.link(pr); pr.data.materials.clear(); ativa(pr); m = pr.modifiers.new('r', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = .011; bpy.ops.object.modifier_apply(modifier='r'); ativa(pr, ro); bpy.ops.object.parent_set(type='ARMATURE_AUTO')
Wp = np.zeros((len(pr.data.vertices), len(nb))); g = {x.index: ib[x.name] for x in pr.vertex_groups if x.name in ib}
for v in pr.data.vertices:
    for e in v.groups:
        if e.group in g: Wp[v.index, g[e.group]] = e.weight
Np = np.array([v.normal[:] for v in pr.data.vertices]); k = KDTree(len(Wp)); [k.insert(v.co, v.index) for v in pr.data.vertices if Wp[v.index].sum() > .01]; k.balance(); W = np.zeros((len(V), len(nb))); print('[cur] sem peso', int((Wp.sum(1) < .01).sum()), 'de', len(Wp))
for i, p in enumerate(V):
    L = k.find_n(p, 8); w = np.array([1 / (d + .003) * (.15 + max(0, float(No[i] @ Np[j]))) for _, j, d in L]); W[i] = (Wp[[j for _, j, _ in L]] * w[:, None]).sum(0) / w.sum()
bpy.data.objects.remove(pr); su = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((x - a) / (b - a), 0, 1)); x, y, z = V.T
def so(quais, onde): c = [ib[q] for q in quais]; m = np.zeros(len(nb)); m[c] = 1; W[onde] *= m; f = onde & (W.sum(1) < 1e-4); W[f, c[0]] = 1
img = [n.image for n in o.data.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE'][0]; w_, h_ = img.size; px = np.array(img.pixels[:], np.float32).reshape(h_, w_, 4); uv = np.array([l.uv[:] for l in o.data.uv_layers[0].data]); lv = np.array([l.vertex_index for l in o.data.loops]); c_ = px[np.clip((uv[:, 1] * h_).astype(int), 0, h_ - 1), np.clip((uv[:, 0] * w_).astype(int), 0, w_ - 1), :3]
cor = np.stack([np.bincount(lv, c_[:, i], len(V)) / np.maximum(np.bincount(lv, minlength=len(V)), 1) for i in range(3)], 1); r, gr, b = cor.T
so(['Head'], (z > 1.655) & (np.abs(x) < .3)); pele = (r > .5) & (r > b * 1.5) & (gr > .28); lenco = (r > .35) & (gr < .16) & (b < .2) & (z > 1.35)
if ROT: lenco = peca(9)
so(['Spine', 'neck'], lenco & (z < 1.60)); W[lenco, ib['neck']] *= .5
so(['Spine', 'Spine01', 'Spine02', 'LeftShoulder', 'RightShoulder'], (z > 1.18) & (z < 1.50) & (np.abs(x) < .10) & (y < -.02))
laco = peca(8) if ROT else (x > .085) & (z > .70) & (z < 1.06) & (r - b > .16) & (r > .33) & (b < .36); q = (.22 if ROT else .7) * su(1.02, .86, z)[laco]; W[laco] = 0; W[laco, ib['Hips']] = 1 - q; W[laco, ib['LeftUpLeg']] = q
if ROT:        # colete e camisa no tronco: forro e lado de fora com o mesmo peso (média por distância, sem olhar a normal)
    t = np.where((peca(1) | peca(2)) & (z > 1.06) & (z < 1.36) & (np.abs(x) < .235))[0]; W /= W.sum(1)[:, None] + 1e-9; d2 = ((V[t][:, None] - V[t][None]) ** 2).sum(2); f_ = np.exp(-d2 / (2 * .022 ** 2)); m_ = (f_ @ W[t]) / f_.sum(1)[:, None]; a_ = (su(1.36, 1.30, z) * su(.235, .215, np.abs(x)))[t][:, None]; W[t] = W[t] * (1 - a_) + m_ * a_
    bra = [ib[l + k] for l in ('Left', 'Right') for k in ('Arm', 'ForeArm', 'Hand')]; k_ = np.where(peca(2) | ((z < 1.36) & (np.abs(x) < .2) & peca(1)), su(1.35, 1.42, z), 1.); W[:, bra] *= k_[:, None]; W[:, [ib['LeftShoulder'], ib['RightShoulder']]] *= np.where(peca(1) | peca(2), su(1.16, 1.36, z), 1.)[:, None]        # o braço que balança não puxa o colete
W /= W.sum(1)[:, None] + 1e-9; viz = np.array([e.vertices[:] for e in o.data.edges]); solto = laco | (z > 1.655)
for _ in range(2): S = np.zeros_like(W); n_ = np.zeros(len(V)); np.add.at(S, viz[:, 0], W[viz[:, 1]]); np.add.at(S, viz[:, 1], W[viz[:, 0]]); np.add.at(n_, viz.ravel(), 1); W = np.where(solto[:, None], W, W * .6 + .4 * S / np.maximum(n_, 1)[:, None])
for i in range(len(V)): W[i, np.argsort(W[i])[:-4]] = 0
if ROT: c_ = peca(6) | peca(7); W[c_] = 0; W[c_, ib['Hips']] = 1        # cinto, alça e fivela são couro e metal: não esticam
W /= W.sum(1)[:, None]; o.vertex_groups.clear()
for j, n in enumerate(nb):
    gp = o.vertex_groups.new(name=n)
    for i in np.where(W[:, j] > .004)[0]: gp.add([int(i)], float(W[i, j]), 'REPLACE')
print('[cur] laço', int(laco.sum()), 'lenço', int(lenco.sum()))
# ---- braços para o repouso dos moradores
o.parent = ro; am = o.modifiers.new('rig', 'ARMATURE'); am.object = ro; ativa(ro); bpy.ops.object.mode_set(mode='POSE')
for l in ('Left', 'Right'):
    for n in ('Arm', 'ForeArm', 'Hand'): ro.pose.bones[l + n].matrix = volta[l + n]; bpy.context.view_layer.update()
bpy.ops.object.mode_set(mode='OBJECT'); ativa(o); bpy.ops.object.modifier_copy(modifier='rig'); bpy.ops.object.modifier_apply(modifier=o.modifiers[0].name); ativa(ro); bpy.ops.object.mode_set(mode='POSE'); bpy.ops.pose.armature_apply(selected=False); bpy.ops.object.mode_set(mode='OBJECT')
im = bpy.data.images.load(R + '/Builds/curral/boiadeiro_cor.png'); im.alpha_mode = 'NONE'; im.name = 'boiadeiro'; mt = o.data.materials[0]; nt = mt.node_tree
for n in nt.nodes:
    if n.type == 'TEX_IMAGE': n.image = im
ro.name = 'Armature'; ativa(o, ro); bpy.ops.export_scene.fbx(filepath=R + '/Art/Meshy/moradores/boiadeiro_rig.fbx', use_selection=True, bake_anim=False, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, path_mode='COPY', embed_textures=True, apply_scale_options='FBX_SCALE_ALL'); bpy.ops.wm.save_as_mainfile(filepath=R + '/Builds/curral/boiadeiro_rig.blend'); print('[cur] pronto')
