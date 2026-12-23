"""Folha de conferência do modelo cru do Meshy: quatro vistas e um close do rosto, mais as medidas.
Uso: blender -b --factory-startup --python map_fonte.py -- arquivo.glb pasta_de_saida [vista ...]
As vistas podem rodar em processos separados (f, l, c, r, p)."""
import math, os, sys
import bpy
from mathutils import Vector
arq, out = sys.argv[sys.argv.index('--') + 1:][:2]; quais = sys.argv[sys.argv.index('--') + 3:]; os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=arq)
ms = [o for o in bpy.data.objects if o.type == 'MESH']; ps = [o.matrix_world @ v.co for o in ms for v in o.data.vertices]
lo = Vector(min(p[i] for p in ps) for i in range(3)); hi = Vector(max(p[i] for p in ps) for i in range(3)); H = hi.z - lo.z
print('[map] caixa', tuple(round(x, 3) for x in lo), tuple(round(x, 3) for x in hi), 'malhas', len(ms), 'verts', len(ps), 'tris', sum(len(f.vertices) - 2 for o in ms for f in o.data.polygons))
print('[map] imagens', [(i.name, tuple(i.size)) for i in bpy.data.images])
sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.3, .34, .38); sh.background_type = 'WORLD'; sc.view_settings.view_transform = 'Standard'
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.type = 'ORTHO'; sc.render.resolution_x = sc.render.resolution_y = 900
c = (lo + hi) / 2
for n, az, el, alvo, esc in (('f', 0, 0, c, 1.08), ('l', 90, 0, c, 1.08), ('c', 180, 0, c, 1.08), ('r', 12, 0, Vector((c.x, c.y, hi.z - .13 * H)), .34), ('p', 35, 12, c, 1.12)):
    if quais and n not in quais: continue
    a, e = math.radians(az), math.radians(el); d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))); co.location = Vector(alvo) + d * 6 * H; cam.clip_end = 50 * H
    co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.ortho_scale = esc * max(H, hi.x - lo.x); sc.render.filepath = os.path.join(out, f'fonte_{n}.png'); bpy.ops.render.render(write_still=True)
