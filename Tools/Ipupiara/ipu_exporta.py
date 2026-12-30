"""Leva o Ipupiara para o jogo: o modelo com as quatro malhas e um FBX por clipe, só com o esqueleto.
Uso: blender -b Builds/ipupiara/rig.blend --python Tools/Ipupiara/ipu_exporta.py -- <pasta Skinned> modelo|clipe[,clipe...]"""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ipu_foto import *
from ipu_anima import FPS
arg = sys.argv[sys.argv.index('--') + 1:]; JOGO = os.path.abspath(arg[0]); PROVA = os.path.join(RAIZ, 'Builds', 'ipupiara'); os.makedirs(os.path.join(JOGO, 'Animacoes'), exist_ok=True)
comum = dict(use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, use_tspace=False, colors_type='LINEAR')
arm = bpy.data.objects['ipupiara_rig']; sc = bpy.context.scene; sc.render.fps = FPS
def so(*obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.hide_viewport = False; o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
if arg[1] == 'modelo':
    med = np.load(os.path.join(PROVA, 'pesos.npz')); malhas = [bpy.data.objects[n] for n in ('ipupiara', 'ipupiara_lod', 'ipupiara_longe', 'ipupiara_sombra')]
    for o in malhas:
        # vermelho = grossura do traço: some nos dentes, no olho e no fundo da boca, e afina na cabeça
        me = o.data; n = len(me.vertices); P = np.empty(n * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3); I, w = med[o.name + '_i'], med[o.name + '_w']; cab = np.isin(I, [IND[k] for k in ('cabeca', 'mandibula', 'lingua1', 'lingua2', 'labio_E', 'labio_D', 'cenho_E', 'cenho_D')]); g = 1 - .45 * (cab * w).sum(1)
        fr = np.array([.36, -.933, 0]); af = (P - V(.46, -3.1, 1.7)) @ fr; r = (P - V(.46, -3.1, 1.7)) @ np.array([.933, .36, 0]); boca = np.exp(-((af - .42) / .5) ** 4 - (r / .5) ** 4 - ((P[:, 2] - (1.66 - .22 * np.clip(af, 0, 1))) / .24) ** 4); g *= 1 - .95 * np.clip(boca * 1.3, 0, 1)
        for q in ((.98, -3.58, 2.13), (.19, -3.74, 2.08)): g *= 1 - .9 * np.exp(-(np.linalg.norm(P - V(*q), axis=1) / .13) ** 4)
        for c in list(me.color_attributes): me.color_attributes.remove(c)
        c = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT'); v = np.ones((n, 4), np.float32); v[:, 0] = g; c.data.foreach_set('color', v.ravel()); me.materials.clear(); me.materials.append(bpy.data.materials.get('ipupiara') or bpy.data.materials.new('ipupiara'))
    arm.animation_data_clear(); aplica(arm, Pose()); so(arm, *malhas); bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'ipupiara.fbx'), bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', **comum)
    # onde o olho está na pintura: triângulos a menos de 9 cm do centro de cada um
    me = bpy.data.objects['ipupiara'].data; P = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3); uv = np.empty(len(me.loops) * 2); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 3, 2); li = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', li); C = P[li].reshape(-1, 3, 3).mean(1)
    pt = np.any([np.linalg.norm(C - V(*q), axis=1) < .1 for q in ((.98, -3.58, 2.13), (.19, -3.74, 2.08))], 0); json.dump(uv[pt].tolist(), open(os.path.join(PROVA, 'olhos.json'), 'w')); print('[ipu] modelo', os.path.getsize(os.path.join(JOGO, 'ipupiara.fbx')) // 1048576, 'MB; olhos', int(pt.sum()), 'triângulos')
else:
    so(arm); aplica(arm, Pose()); inv = [np.array(REPOUSO[n][1]) for n in NOMES]; mat = [np.array(REPOUSO[n][0]) for n in NOMES]
    for b in arm.pose.bones: b.rotation_mode = 'QUATERNION'
    for nome in arg[1].split(','):
        d = np.load(os.path.join(PROVA, 'clipes', nome + '.npz')); N = len(d['R']); arm.animation_data_clear(); ac = bpy.data.actions.new(nome); arm.animation_data_create().action = ac
        for i, n in enumerate(NOMES):
            L = np.repeat(np.eye(4)[None], N, 0); L[:, :3, :3] = d['R'][:, i]; L[:, :3, 3] = CAB[i] + d['T'][:, i] - np.einsum('fij,j->fi', d['R'][:, i], CAB[i]); B = inv[i] @ L @ mat[i]; q = np.array([quat(b[:3, :3]) for b in B])
            for f in range(1, N):
                if q[f] @ q[f - 1] < 0: q[f] = -q[f]
            for caminho, val in (('location', B[:, :3, 3]), ('rotation_quaternion', q)):
                for k_ in range(val.shape[1]):
                    fc = ac.fcurves.new(f'pose.bones["{n}"].{caminho}', index=k_, action_group=n); fc.keyframe_points.add(N); co = np.empty(N * 2); co[0::2] = np.arange(N); co[1::2] = val[:, k_]; fc.keyframe_points.foreach_set('co', co); fc.keyframe_points.foreach_set('interpolation', np.ones(N, int)); fc.update()
        sc.frame_start, sc.frame_end = 0, N - 1; bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'Animacoes', f'ipupiara_{nome}.fbx'), bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0., bake_anim_step=1., object_types={'ARMATURE'}, **comum); print('[ipu] clipe', nome, N, 'quadros', flush=True)
