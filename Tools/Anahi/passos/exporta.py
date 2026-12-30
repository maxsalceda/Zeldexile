"""Leva os cortes do gera.py ao jogo: <nome>.fbx (só esqueleto), <nome>_repouso.json (a pose T, que o FBX sem malha não guarda) e <nome>_passos.json (o caminho, o giro, a fase do andar e os pés no chão).
blender -b --factory-startup -P exporta.py -- <pasta de trabalho> <pasta Animacoes>"""
import bpy, glob, json, math, os, sys
import numpy as np
from mathutils import Matrix, Quaternion, Vector
W, J = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.open_mainfile(filepath=W + '/corpo.blend'); arm = bpy.data.objects['Anahi']
nomes = sorted(glob.glob(W + '/clipes/anahi_*.npz')); assert len(nomes) == 13, nomes
B = [str(b) for b in np.load(nomes[0])['B']]
bpy.context.view_layer.objects.active = arm; bpy.ops.object.select_all(action='DESELECT'); arm.hide_set(False); arm.select_set(True)
assert max(abs(arm.matrix_world[i][j] - (i == j)) for i in range(4) for j in range(4)) < 1e-5, arm.matrix_world
for c in list(arm.constraints): arm.constraints.remove(c)
arm.animation_data_clear(); bpy.ops.object.mode_set(mode='EDIT')
for b in list(arm.data.edit_bones):
    if b.name not in B: arm.data.edit_bones.remove(b)
bpy.ops.object.mode_set(mode='OBJECT')
for o in [o for o in bpy.data.objects if o != arm]: bpy.data.objects.remove(o, do_unlink=True)
velho = {b.name: b.matrix_local.to_quaternion() for b in arm.data.bones}; quadril = arm.data.bones['Hips'].head_local.copy()
# a mesma forma dos esqueletos do Mixamo: centímetros, Y para cima, e o objeto deitado de volta
X = Matrix.Rotation(-math.pi / 2, 4, 'X'); arm.data.transform(X @ Matrix.Scale(100, 4)); arm.matrix_world = X.inverted() @ Matrix.Scale(.01, 4); bpy.context.view_layer.update()
Xq = X.to_quaternion(); rest = {b.name: b.matrix_local.to_quaternion() for b in arm.data.bones}; pai = {b.name: b.parent.name if b.parent else '' for b in arm.data.bones}
for p in arm.pose.bones:
    p.rotation_mode = 'QUATERNION'
    for c in list(p.constraints): p.constraints.remove(c)
ossos = []
for x in arm.data.bones:
    m = (x.parent.matrix_local.inverted() @ x.matrix_local) if x.parent else x.matrix_local; q, t = m.to_quaternion(), m.translation
    ossos.append({'name': x.name, 'parent': pai[x.name], 'rot': [q.x, -q.y, -q.z, q.w], 'pos': [-t.x, t.y, t.z]})
cena = bpy.context.scene; cena.render.fps = 30; cena.render.fps_base = 1; r = lambda v, n=5: [round(float(x), n) for x in v]
for arq in nomes:
    z = np.load(arq); nome = os.path.splitext(os.path.basename(arq))[0]; n = len(z['yaw']); L = z['L']; ac = bpy.data.actions.new(nome); arm.animation_data_create(); arm.animation_data.action = ac
    chaves = {b: [] for b in B}; lugar = []; pior = 0
    for f in range(n):
        G = {}
        for i, b in enumerate(B):
            G[b] = (G[pai[b]] @ Quaternion(L[f, i])) if pai[b] in G else Quaternion(L[f, i])
        mundo = {b: Xq @ G[b] @ velho[b].inverted() @ Xq.inverted() @ rest[b] for b in B}
        for b in B:
            p = pai[b]; base = (rest[p].inverted() @ rest[b]) if p else rest[b]; loc = (mundo[p].inverted() @ mundo[b]) if p else mundo[b]; q = base.inverted() @ loc
            if chaves[b] and chaves[b][-1].dot(q) < 0: q.negate()
            chaves[b].append(q)
        lugar.append(rest['Hips'].inverted() @ (Xq @ (Vector(z['hip'][f]) - quadril) * 100))
    def curva(caminho, i, v, grupo):
        c = ac.fcurves.new(caminho, index=i, action_group=grupo); c.keyframe_points.add(n); c.keyframe_points.foreach_set('co', np.stack([np.arange(n), v], 1).ravel().astype(np.float32))
        for k in c.keyframe_points: k.interpolation = 'LINEAR'
        c.update()
    for b in B:
        for i in range(4): curva('pose.bones["%s"].rotation_quaternion' % b, i, [q[i] for q in chaves[b]], b)
    for i in range(3): curva('pose.bones["Hips"].location', i, [v[i] for v in lugar], 'Hips')
    cena.frame_start, cena.frame_end = 0, n - 1; f = n // 2; cena.frame_set(f); bpy.context.view_layer.update()          # confere no meio do clipe
    alvo = Vector(z['hip'][f]); erro = ((arm.matrix_world @ arm.pose.bones['Hips'].matrix).translation - alvo).length * 1000
    saida = J + '/' + nome; json.dump({'bones': ossos}, open(saida + '_repouso.json', 'w', encoding='utf-8'), indent=1)
    # para a Unity: x para a direita, z para a frente, giro positivo para a direita
    d = dict(fps=30, x=r(-z['root'][:, 0]), z=r(-z['root'][:, 1]), yaw=r(-np.degrees(z['yaw']), 3), phase=r(z['fase']), left=[int(v) for v in z['apoio'][:, 0]], right=[int(v) for v in z['apoio'][:, 1]], stand=round(float(z['depois']), 4) if 'depois' in z else -1.)
    json.dump(d, open(saida + '_passos.json', 'w', encoding='utf-8'))
    bpy.ops.export_scene.fbx(filepath=saida + '.fbx', use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.)
    print('PASSOS %-22s %d quadros, %d ossos, quadril a %.2f mm do lugar, %.0f KB' % (nome, n, len(B), erro, os.path.getsize(saida + '.fbx') / 1e3)); assert erro < .5
