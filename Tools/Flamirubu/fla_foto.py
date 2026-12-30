"""Fotos grandes de instantes escolhidos.  blender -b flamirubu_anim.blend --python fla_foto.py -- saida.png clipe:segundos:azimute ..."""
import bpy, math, os, sys
from subprocess import call
from mathutils import Vector
AQUI = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'flamirubu')); arg = sys.argv[sys.argv.index('--') + 1:]
sc = bpy.context.scene; ro = bpy.data.objects['flamirubu_rig']; ro.hide_render = True; bpy.data.objects['flamirubu_lod'].hide_render = True; sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sc.view_settings.view_transform = 'Standard'; w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.5, .55, .6); sh.background_type = 'WORLD'
for i in bpy.data.images: i.alpha_mode = 'NONE'
bpy.ops.mesh.primitive_plane_add(size=5); cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.type = 'ORTHO'; cam.ortho_scale = 2.6; sc.render.resolution_x = sc.render.resolution_y = 700; fs = []
for k, a in enumerate(arg[1:]):
    c, t, az = a.split(':'); ro.animation_data.action = bpy.data.actions['flamirubu_' + c]; sc.frame_set(round(float(t) * 30)); q, e = math.radians(float(az)), math.radians(7); d = Vector((math.sin(q) * math.cos(e), -math.cos(q) * math.cos(e), math.sin(e))); co.location = Vector((0, 0, 1.05)) + d * 6; co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); f = os.path.join(OUT, f'_f{k}.png'); sc.render.filepath = f; bpy.ops.render.render(write_still=True); fs.append(f)
call(['python', os.path.join(AQUI, '..', 'Goblin', 'folha.py'), os.path.join(OUT, arg[0]), '3', '640'] + fs)
for f in fs: os.remove(f)
