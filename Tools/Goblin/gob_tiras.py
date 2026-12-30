"""Tiras de quadros de cada clipe para revisão. Uso: blender -b goblin_anim.blend --python gob_tiras.py -- clipe..."""
import bpy, math, os, sys
from mathutils import Vector, Matrix
OUT = os.environ.get('GOB_SAIDA') or os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Builds', 'goblin')
arg = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
sc = bpy.context.scene; ro = bpy.data.objects['goblin_rig']
for i in bpy.data.images: i.alpha_mode = 'NONE'
sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_shadows = True; sh.shadow_intensity = .4
sc.display.light_direction = (.45, .45, .77); sh.show_object_outline = True; sh.object_outline_color = (.08, .05, .05); sc.view_settings.view_transform = 'Standard'
w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.25, .29, .33); sh.background_type = 'WORLD'
bpy.ops.mesh.primitive_plane_add(size=6); ch = bpy.context.object; m = bpy.data.materials.new('chao'); m.diffuse_color = (.35, .33, .28, 1); ch.data.materials.append(m)
# porrete de prova no osso da arma
bpy.ops.mesh.primitive_cone_add(vertices=10, radius1=.018, radius2=.045, depth=.62, location=(0, 0, 0)); cl = bpy.context.object; cl.parent = ro; cl.parent_type = 'BONE'; cl.parent_bone = 'arma'
cl.matrix_parent_inverse = Matrix.Identity(4); cl.rotation_euler = (math.radians(-90), 0, 0); cl.location = (0, .20 - .12, 0)
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.type = 'ORTHO'; cam.ortho_scale = 1.75; sc.render.resolution_x = sc.render.resolution_y = 300
fs = []
for nome in arg:
    ac = bpy.data.actions['goblin_' + nome]; ro.animation_data.action = ac; a, b = ac.frame_range
    for v, (az, el) in enumerate(((90, 4), (28, 10))):
        az, el = math.radians(az), math.radians(el); d = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))); co.location = Vector((0, .5 if nome == 'morrer' else 0, .62)) + d * 6; co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        for i in range(8):
            x = a + (b - a) * i / 8 if nome in ('andar', 'correr', 'parado', 'fucar', 'atordoado', 'dormir') else a + (b - a) * i / 7
            sc.frame_set(int(x), subframe=x % 1); f = os.path.join(OUT, f't_{nome}_{v}{i}.png'); sc.render.filepath = f; bpy.ops.render.render(write_still=True); fs.append(f)
from subprocess import call
call(['python', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'folha.py'), os.path.join(OUT, 'tiras_' + '_'.join(arg) + '.png'), '8', '300'] + fs)
