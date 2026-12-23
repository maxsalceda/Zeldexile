"""Folhas de conferência do rig: textura, partes e uma pose de teste. Uso: blender -b bugio.blend --python bug_vistas.py"""
import bpy, os, math
from mathutils import Vector, Quaternion
OUT = os.path.dirname(bpy.data.filepath); sc = bpy.context.scene; ro = bpy.data.objects['bugio_rig']; o = bpy.data.objects['bugio']
for i in bpy.data.images: i.alpha_mode = 'NONE'
sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'
w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.25, .29, .33); sh.background_type = 'WORLD'; sc.view_settings.view_transform = 'Standard'
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.type = 'ORTHO'; sc.render.resolution_x = sc.render.resolution_y = 600
def foto(nome, az, el, alvo, esc):
    a, e = math.radians(az), math.radians(el); d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))); co.location = Vector(alvo) + d * 6; co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.ortho_scale = esc
    f = os.path.join(OUT, f'v_{nome}.png'); sc.render.filepath = f; bpy.ops.render.render(write_still=True); return f
fs = [foto('f', 0, 0, (0, 0, .75), 2.2), foto('c', 180, 0, (0, 0, .75), 2.2)]
sh.color_type = 'VERTEX'; fs += [foto('pf', 20, 10, (0, 0, .75), 2.2), foto('pc', 200, 10, (0, 0, .75), 2.2)]
sh.color_type = 'TEXTURE'
def gira(n, eixo, g):
    b = ro.pose.bones[n]; b.rotation_mode = 'QUATERNION'; R = ro.data.bones[n].matrix_local.to_3x3(); q = Quaternion(Vector(eixo), math.radians(g)); b.rotation_quaternion = (R.inverted() @ q.to_matrix() @ R).to_quaternion() @ b.rotation_quaternion
gira('braco_E', (0, 1, 0), 72); gira('braco_D', (0, 1, 0), -72); gira('antebraco_E', (0, 0, 1), -40); gira('antebraco_D', (0, 0, 1), 40)
gira('dedos_E', (0, 1, 0), 70); gira('dedos_D', (0, 1, 0), -70); gira('mandibula', (1, 0, 0), 24); gira('cabeca', (1, 0, 0), -20)
for j in range(1, 7): gira(f'cauda{j}', (1, 0, 0), -22)
gira('capa_M', (1, 0, 0), -30); gira('capa_E', (0, 1, 0), -25); gira('capa_D', (0, 1, 0), 25); gira('coxa_E', (1, 0, 0), -60); gira('canela_E', (1, 0, 0), 70)
fs += [foto('t1', 25, 8, (0, 0, .75), 2.0), foto('t2', 90, 5, (0, 0, .75), 2.0), foto('t3', 205, 12, (0, 0, .75), 2.0), foto('t4', 12, 0, (0, 0, 1.33), .55)]
from subprocess import call
call(['python', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Goblin', 'folha.py'), os.path.join(OUT, 'rig.png'), '4', '600'] + fs)
