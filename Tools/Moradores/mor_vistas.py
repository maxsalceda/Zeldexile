"""Folha de vistas de um modelo (.glb/.fbx): frente, 3/4, lado, costas, rosto e rosto 3/4, com a textura crua.
Uso: blender -b --python mor_vistas.py -- modelo.glb saida.png"""
import math, os, sys
import bpy
import numpy as np
from mathutils import Vector
src, out = sys.argv[sys.argv.index('--') + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
if src.endswith('.blend'): bpy.ops.wm.open_mainfile(filepath=os.path.abspath(src))
elif src.endswith('.fbx'): bpy.ops.import_scene.fbx(filepath=os.path.abspath(src))
else: bpy.ops.import_scene.gltf(filepath=os.path.abspath(src))
sc = bpy.context.scene; ms = [o for o in sc.objects if o.type == 'MESH' and not o.hide_render and 'Icosphere' not in o.name]
P = np.array([o.matrix_world @ v.co for o in ms for v in o.data.vertices]); lo, hi = P.min(0), P.max(0); H = hi[2] - lo[2]; c = (lo + hi) / 2
print('[mor]', os.path.basename(src), 'alt', round(H, 3), 'larg', round(hi[0] - lo[0], 3), 'verts', len(P), 'tris', sum(len(o.data.loop_triangles) or sum(len(p.vertices) - 2 for p in o.data.polygons) for o in ms), 'pecas', len(ms), 'imagens', [tuple(i.size) for i in bpy.data.images])
sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'FLAT'; sc.display.shading.color_type = 'TEXTURE'
sc.display.shading.show_backface_culling = False; sc.view_settings.view_transform = 'Standard'
sc.world = bpy.data.worlds.new('w'); sc.world.color = (.42, .44, .46); sc.display.shading.background_type = 'WORLD'
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'
sc.render.resolution_x, sc.render.resolution_y = 560, 800; tmp = []
topo = P[P[:, 2] > hi[2] - .13 * H]; rosto = Vector((topo[:, 0].mean(), topo[:, 1].mean(), hi[2] - .085 * H))
for i, (g, alvo, esc) in enumerate([(0, Vector(c), 1.06), (40, Vector(c), 1.06), (90, Vector(c), 1.06), (180, Vector(c), 1.06), (0, rosto, .26), (35, rosto, .26)]):
    a = math.radians(g - 90); d = Vector((math.cos(a), math.sin(a), 0)); cam.location = alvo + d * 5 * H; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.data.ortho_scale = esc * H
    cam.data.clip_end = 100; sc.render.filepath = os.path.abspath(out) + f'.{i}.png'; tmp.append(sc.render.filepath); bpy.ops.render.render(write_still=True)
ims = []
for t in tmp:
    im = bpy.data.images.load(t); w, h = im.size; ims.append(np.array(im.pixels[:], np.float32).reshape(h, w, 4)); os.remove(t)
F = np.concatenate(ims, 1); r = bpy.data.images.new('f', F.shape[1], F.shape[0]); r.pixels = F.ravel(); r.filepath_raw = os.path.abspath(out); r.file_format = 'PNG'; r.save()
