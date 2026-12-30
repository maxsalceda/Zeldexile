"""Fotografa rostos de frente em escala conhecida (para marcar olhos e boca em metros).
Uso: blender -b --python mor_rosto.py -- pasta_saida lado arquivo.fbx ...   Imprime x0,z0 (canto de baixo) e metros por pixel."""
import math, os, sys
import bpy
import numpy as np
from mathutils import Vector
out, lado, *arqs = sys.argv[sys.argv.index('--') + 1:]; lado = float(lado)
for a in arqs:
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.abspath(a))
    ro = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]; ro.data.pose_position = 'REST'; bpy.context.view_layer.update()
    ms = [o for o in bpy.data.objects if o.type == 'MESH']; cab = ro.matrix_world @ ro.data.bones['Head'].head_local
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'FLAT'; sc.display.shading.color_type = 'TEXTURE'; sc.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = lado
    sc.render.resolution_x = sc.render.resolution_y = 800; c = Vector((cab.x, -3, cab.z + lado * .42)); cam.location = c; cam.rotation_euler = (math.pi / 2, 0, 0)
    n = os.path.basename(a).split('_')[0]; sc.render.filepath = os.path.join(os.path.abspath(out), f'rosto_{n}.png'); bpy.ops.render.render(write_still=True)
    print('[ros]', n, 'x0', round(c.x - lado / 2, 4), 'z0', round(c.z - lado / 2, 4), 'm/px', lado / 800)
