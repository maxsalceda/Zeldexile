"""Tiras de revisão: oito instantes de cada clipe, de três quartos.  blender -b flamirubu_anim.blend --python fla_tiras.py -- [az=-50] clipe..."""
import bpy, math, os, sys
from subprocess import call
from mathutils import Vector
AQUI = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'flamirubu')); arg = sys.argv[sys.argv.index('--') + 1:]; az = [float(a[3:]) for a in arg if a.startswith('az=')]; az = az[0] if az else -55; quais = [a for a in arg if '=' not in a]
sc = bpy.context.scene; ro = bpy.data.objects['flamirubu_rig']; ro.hide_render = True; bpy.data.objects['flamirubu_lod'].hide_render = True; sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sc.view_settings.view_transform = 'Standard'; w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.5, .55, .6); sh.background_type = 'WORLD'
for i in bpy.data.images: i.alpha_mode = 'NONE'          # o alfa é a máscara do jogo, não transparência
bpy.ops.mesh.primitive_plane_add(size=5); cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.type = 'ORTHO'; cam.ortho_scale = 2.9; sc.render.resolution_x = sc.render.resolution_y = 420; a, e = math.radians(az), math.radians(9); d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))); co.location = Vector((0, 0, .95)) + d * 6; co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
for c in quais:
    ac = bpy.data.actions['flamirubu_' + c]; ro.animation_data.action = ac; n = int(ac.frame_range[1]); fs = []
    for i in range(8):
        sc.frame_set(round(n * i / (8 if c in ('parado', 'guarda', 'andar', 'correr', 'atordoado', 'voar') else 7))); f = os.path.join(OUT, f'_{c}{i}.png'); sc.render.filepath = f; bpy.ops.render.render(write_still=True); fs.append(f)
    call(['python', os.path.join(AQUI, '..', 'Goblin', 'folha.py'), os.path.join(OUT, f'tira_{c}.png'), '8', '420'] + fs)
    for f in fs: os.remove(f)
