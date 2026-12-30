"""Junta os movimentos dos moradores (Meshy, no esqueleto da Dona Zefa) em um só arquivo de clipes para o Unity.
Uso: blender -b --python mor_clipes.py [-- tiras.png]   -> Resources/Models/Skinned/Moradores/clipes_moradores.fbx"""
import os, sys, math
import bpy
import numpy as np
from mathutils import Vector
AQUI = os.path.dirname(os.path.abspath(__file__)); RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..'))
FONTE = os.path.join(RAIZ, 'Art', 'Meshy', 'moradores'); JOGO = os.environ.get('MOR_SAIDA') or os.path.join(RAIZ, 'Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/Moradores')
NOMES = {'Idle_02': 'parado', 'Chair_Sit_Idle_M': 'sentado', 'Stand_and_Chat': 'prosa', 'Wave_One_Hand': 'acena', 'Pull_Radish': 'arranca', 'Talk_with_Left_Hand_Raised': 'explica',
         'Agree_Gesture': 'concorda', 'Sleep_Normally': 'dorme', 'Sit_and_Drink': 'bebe', 'Listening_Gesture': 'escuta'}
bpy.ops.wm.read_factory_settings(use_empty=True); acoes = {}


def traz(arq):
    antes = set(bpy.data.actions); obs = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(FONTE, arq)); return [a for a in bpy.data.actions if a not in antes], [o for o in bpy.data.objects if o not in obs]


base, obs = traz('zefa_rig.fbx'); ro = [o for o in obs if o.type == 'ARMATURE'][0]; o = [m for m in obs if m.type == 'MESH'][0]
for a in base: bpy.data.actions.remove(a)
for arq in ('_acoes.fbx', '_andar.fbx', '_correr.fbx', '_mexer.fbx', '_varrer.fbx', '_colher.fbx'):
    novas, obs = traz(arq); chave = arq[1:-4]
    for a in novas:
        nome = NOMES.get(a.name.split('|')[-1], None) if chave == 'acoes' else chave
        if chave != 'acoes' and a.frame_range[1] - a.frame_range[0] < 4: nome = None
        if nome and nome not in acoes: a.name = nome; a.use_fake_user = True; acoes[nome] = a
        else: print('[cli] ignorada', a.name, a.frame_range[:])
    for x in obs: bpy.data.objects.remove(x, do_unlink=True)
sc = bpy.context.scene; ro.animation_data_clear()
for b in ro.pose.bones: b.matrix_basis.identity()
bpy.ops.object.select_all(action='DESELECT'); ro.select_set(True); o.select_set(True); bpy.context.view_layer.objects.active = ro; esc = ro.scale[0]
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); ro.name = ro.data.name = 'mor'; o.name = 'corpo'
for a in acoes.values():
    for c in list(a.fcurves):
        if not c.data_path.startswith('pose') or 'head_end' in c.data_path or 'headfront' in c.data_path: a.fcurves.remove(c)
        elif c.data_path.endswith('location'):
            for k in c.keyframe_points: k.co.y *= esc; k.handle_left.y *= esc; k.handle_right.y *= esc
        elif c.data_path.endswith('scale'): a.fcurves.remove(c)
ro.animation_data_create()
from mathutils import Matrix
desc = ro.data.bones['Hips'].matrix_local.to_3x3().inverted()
for nome, a in acoes.items():                                   # o corpo fica no centro: quem anda é o jogo
    ro.animation_data.action = a; lo, hi = a.frame_range; Q = []
    for f in np.linspace(lo, hi, 25): sc.frame_set(int(round(f))); Q.append(ro.pose.bones['Hips'].head[:])
    m = np.mean(Q, 0); d = desc @ Vector((-m[0], -m[1] - .01, 0))
    for c in a.fcurves:
        if c.data_path == 'pose.bones["Hips"].location':
            for k in c.keyframe_points: k.co.y += d[c.array_index]; k.handle_left.y += d[c.array_index]; k.handle_right.y += d[c.array_index]
for nome, a in sorted(acoes.items()):
    ro.animation_data.action = a; lo, hi = a.frame_range; H = []
    for f in np.linspace(lo, hi, 25): sc.frame_set(int(round(f))); H.append([ro.pose.bones[b].head[:] for b in ('Hips', 'Head', 'LeftHand', 'RightHand', 'LeftFoot', 'RightFoot')])
    H = np.array(H); print('[cli]', nome.ljust(9), 'quadros', int(hi - lo), 'fps', sc.render.fps, 'quadril', H[:, 0].min(0).round(2), H[:, 0].max(0).round(2), 'volta', np.abs(H[-1] - H[0]).max().round(3), 'cabeca z', H[:, 1, 2].min().round(2), 'pe z', H[:, 4:, 2].min().round(2))
if '--' in sys.argv:
    saida = os.path.abspath(sys.argv[sys.argv.index('--') + 1]); sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'; sc.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.1; sc.render.resolution_x, sc.render.resolution_y = 190, 230; lin = []
    d = Vector((.72, -.69, .12)).normalized(); cam.location = Vector((0, 0, .85)) + d * 6; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    for nome, a in sorted(acoes.items()):
        ro.animation_data.action = a; lo, hi = a.frame_range; L = []
        for f in np.linspace(lo, hi, 11)[:10]:
            sc.frame_set(int(round(f))); sc.render.filepath = saida + '.t.png'; bpy.ops.render.render(write_still=True); t = bpy.data.images.load(sc.render.filepath); L.append(np.array(t.pixels[:], np.float32).reshape(230, 190, 4)); bpy.data.images.remove(t)
        lin.append(np.concatenate(L, 1))
    os.remove(saida + '.t.png'); m = (len(lin) + 1) // 2; lin += [np.zeros_like(lin[0])] * (2 * m - len(lin)); F = np.concatenate([np.concatenate(lin[:m][::-1], 0), np.concatenate(lin[m:][::-1], 0)], 1)
    r = bpy.data.images.new('f', F.shape[1], F.shape[0]); r.pixels = F.ravel(); r.filepath_raw = saida; r.file_format = 'PNG'; r.save()
# malha mínima só para o Unity ler a pose de descanso
ro.animation_data.action = None
for b in ro.pose.bones: b.matrix_basis.identity()
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=.0002); bpy.ops.object.mode_set(mode='OBJECT')
m = o.modifiers.new('d', 'DECIMATE'); m.ratio = .02; bpy.ops.object.modifier_move_to_index(modifier='d', index=0); bpy.ops.object.modifier_apply(modifier='d')
bpy.ops.object.mode_set(mode='OBJECT'); bpy.context.view_layer.objects.active = ro; ro.select_set(True); bpy.ops.object.mode_set(mode='EDIT')
for v in ('head_end', 'headfront'):
    if v in ro.data.edit_bones: ro.data.edit_bones.remove(ro.data.edit_bones[v])
bpy.ops.object.mode_set(mode='OBJECT')
for a in list(bpy.data.actions):
    if a.name not in acoes: bpy.data.actions.remove(a)
sc.render.fps = 30
bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, 'clipes_moradores.fbx'), bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0., object_types={'ARMATURE', 'MESH'}, path_mode='STRIP',
                         use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type='NONE')
print('[cli] exportado', len(acoes), 'clipes', os.path.getsize(os.path.join(JOGO, 'clipes_moradores.fbx')) // 1024, 'KB')
