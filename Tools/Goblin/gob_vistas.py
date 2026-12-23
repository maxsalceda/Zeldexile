"""Vistas de revisão do goblin pintado. Uso: blender -b goblin.blend --python gob_vistas.py"""
import bpy, math, os
from mathutils import Vector
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Builds', 'goblin')
sc = bpy.context.scene
for i in bpy.data.images: i.alpha_mode = 'NONE'
sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_cavity = False
sh.show_shadows = True; sh.shadow_intensity = .35; sc.display.light_direction = (.45, .45, .77); sh.show_object_outline = True; sh.object_outline_color = (.08, .05, .05)
sc.view_settings.view_transform = 'Standard'; sc.render.film_transparent = False
sc.display.render_aa = '8'
w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.20, .24, .28); sh.background_type = 'WORLD'
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.type = 'ORTHO'
sc.render.resolution_x = sc.render.resolution_y = 700
H = Vector((0, -.10, 1.03)); C = Vector((0, -.02, .68)); M = Vector((-.47, -.04, .42))
for n, a, e, c, s in (('f', 0, 0, C, 1.46), ('q', 35, 10, C, 1.46), ('l', 90, 0, C, 1.46), ('c', 180, 5, C, 1.46), ('rf', 0, 0, H, .66), ('rq', -35, 8, H, .66), ('tq', 150, 15, H, .80), ('m', -50, 0, M, .42)):
    a, e = math.radians(a), math.radians(e); d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
    co.location = c + d * 5; co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.ortho_scale = s
    sc.render.filepath = os.path.join(OUT, f'm_{n}.png'); bpy.ops.render.render(write_still=True)
