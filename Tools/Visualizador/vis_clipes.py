"""Blender 3.6 em segundo plano. Amostra os FBX no espaço de repouso do Visualizador."""
import bpy
import json
import math
import os
import sys
import numpy as np


def sample(path, dest):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path, anim_offset=0)
    scene = bpy.context.scene
    arm = next(o for o in scene.objects if o.type == 'ARMATURE')
    # Uma conexão automática do importador prende a cabeça à ponta do pai.
    # Desfaça apenas na cópia de leitura para avaliar as curvas de posição.
    bpy.context.view_layer.objects.active=arm
    bpy.ops.object.mode_set(mode='EDIT')
    for bone in arm.data.edit_bones: bone.use_connect=False
    bpy.ops.object.mode_set(mode='OBJECT')
    bones = list(arm.pose.bones)
    rest = [arm.matrix_world @ b.bone.matrix_local for b in bones]
    inv = [m.to_quaternion().inverted() for m in rest]
    names = [b.name.split(':')[-1] for b in bones]
    data = dict(names=names, rest=[list(m.translation) for m in rest], clips={})
    actions = [a for a in bpy.data.actions if any(c.data_path.startswith('pose.bones') for c in a.fcurves)]
    if not actions: raise ValueError('Não há trilhas de ossos em ' + path)
    for action in actions:
        arm.animation_data_create().action = action
        start, end = action.frame_range
        seconds = (end-start)*scene.render.fps_base/scene.render.fps
        count = max(2, round(seconds*30)+1)
        samples = np.empty((count,len(bones),7), np.float32)
        shifts = {}
        for i, time in enumerate(np.linspace(start,end,count)):
            scene.frame_set(math.floor(time), subframe=float(time%1))
            world = arm.matrix_world
            for j,b in enumerate(bones):
                m = world @ b.matrix
                samples[i,j,:4] = m.to_quaternion() @ inv[j]
                samples[i,j,4:] = m.translation
                # Nos humanos o editor adapta o comprimento dos membros ao corpo.
                # Conserve o deslocamento animado sem importar as proporções do ator.
                if 'Hips' in names and b.parent and names[j]!='Hips' and b.location.length>1e-7:
                    v = m.to_3x3() @ b.matrix_basis.to_3x3().inverted_safe() @ b.location
                    if v.length>1e-5:
                        shifts.setdefault(j,{})[i]=list(v)
        if not np.isfinite(samples).all(): raise ValueError('Quadro inválido em ' + path)
        key = action.name.split('|')[-1] if len(actions)>1 else os.path.basename(path)[:-4]
        file = str(len(data['clips'])) + '.bin'
        samples.tofile(os.path.join(dest,file))
        data['clips'][key] = dict(file=file, duration=seconds, frames=count, shifts=shifts)
    with open(os.path.join(dest,'index.json'), 'w', encoding='utf8') as out:
        json.dump(data,out)


for folder in sys.argv[sys.argv.index('--')+1:]:
    with open(os.path.join(folder,'source.json'),encoding='utf8') as stream:
        sample(json.load(stream),folder)
