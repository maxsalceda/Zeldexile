"""Vistas do modelo cru do Meshy, com grade em metros.  blender -b --factory-startup --python fla_vistas.py"""
import bpy, math, os, sys
from subprocess import call
from mathutils import Vector
AQUI = os.path.dirname(os.path.abspath(__file__)); R = os.path.join(AQUI, '..', '..'); OUT = os.path.abspath(os.path.join(R, 'Builds', 'flamirubu'))
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=os.path.abspath(os.path.join(R, 'Art', 'Meshy', 'flamirubu_fonte', 'flamirubu.glb')))
o = [x for x in bpy.data.objects if x.type == 'MESH'][0]; P = [o.matrix_world @ v.co for v in o.data.vertices]
lo = Vector([min(p[i] for p in P) for i in range(3)]); hi = Vector([max(p[i] for p in P) for i in range(3)]); print('[fla] caixa', lo[:], hi[:], 'verts', len(P), 'tris', len(o.data.polygons), [(i.name, i.size[:]) for i in bpy.data.images])
sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sc.view_settings.view_transform = 'Standard'
w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.5, .55, .6); sh.background_type = 'WORLD'; cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.type = 'ORTHO'; cam.ortho_scale = 2.2; sc.render.resolution_x = sc.render.resolution_y = 800
c = (lo + hi) / 2; fs = []
for i, (az, el) in enumerate(((0, 0), (90, 0), (180, 0), (270, 0), (0, 89), (-35, 12))):
    az, el = math.radians(az), math.radians(el); d = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))); co.location = c + d * 6; co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); f = os.path.join(OUT, f'v{i}.png'); sc.render.filepath = f; bpy.ops.render.render(write_still=True); fs.append(f)
call(['python', os.path.join(AQUI, '..', 'Goblin', 'folha.py'), os.path.join(OUT, 'vistas.png'), '3', '640'] + fs)
