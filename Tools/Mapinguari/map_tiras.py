"""Revisão do Mapinguari. Tiras de cada clipe:  blender -b mapinguari_anim.blend --python map_tiras.py -- clipe...
Sem clipe: o modelo parado de quatro lados e closes de mãos, rosto e armas.  '--pose' usa o arquivo como está."""
import bpy, math, os, sys
from subprocess import call
from mathutils import Vector
OUT = os.path.dirname(bpy.data.filepath); arg = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
sc = bpy.context.scene; ro = bpy.data.objects['mapinguari_rig']
for i in bpy.data.images: i.alpha_mode = 'NONE'
sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_shadows = True; sh.shadow_intensity = .4
sc.display.light_direction = (.45, .45, .77); sh.show_object_outline = True; sh.object_outline_color = (.08, .05, .05); sc.view_settings.view_transform = 'Standard'
w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.25, .29, .33); sh.background_type = 'WORLD'
bpy.ops.mesh.primitive_plane_add(size=14); m = bpy.data.materials.new('chao'); m.diffuse_color = (.35, .33, .28, 1); bpy.context.object.data.materials.append(m)
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.type = 'ORTHO'; sc.render.resolution_x = sc.render.resolution_y = 420
LACO = ('andar', 'investida', 'virar', 'parado', 'atordoado', 'defender', 'raio'); fs = []


def foto(nome, az, el, alvo, esc):
    az, el = math.radians(az), math.radians(el); d = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))); co.location = Vector(alvo) + d * 9; co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.ortho_scale = esc
    f = os.path.join(OUT, f'{nome}.png'); sc.render.filepath = f; bpy.ops.render.render(write_still=True); fs.append(f)


if arg:
    for nome in arg:
        ac = bpy.data.actions['mapinguari_' + nome]; ro.animation_data.action = ac; a, b = ac.frame_range
        for v, (az, el) in enumerate(((78, 4), (-24, 10))):
            for i in range(8):
                x = a + (b - a) * i / (8 if nome in LACO else 7); sc.frame_set(int(x), subframe=x % 1); foto(f't_{nome}_{v}{i}', az, el, (0, -.25, 1.05), 3.3)
    saida, cols = 'tiras_' + '_'.join(arg), 8
else:
    sc.render.resolution_x = sc.render.resolution_y = 640
    for i, (az, el) in enumerate(((0, 4), (90, 4), (180, 4), (-35, 12))): foto(f'm_{i}', az, el, (0, 0, 1.0), 2.9)
    P = {b.name: ro.matrix_world @ b.head for b in ro.pose.bones}
    foto('m_4', -60, 0, P['arma'], .7); foto('m_5', 40, -10, P['arma'], .7); foto('m_6', 60, 10, P['escudo'], 1.1); foto('m_7', 12, 2, P['olho'], .5); saida, cols = 'modelo', 4
call(['python', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Goblin', 'folha.py'), os.path.join(OUT, saida + '.png'), str(cols), '640' if not arg else '420'] + fs)
