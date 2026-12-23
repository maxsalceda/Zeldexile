"""Folhas de conferência em argila: blender -b arquivo.blend -P fotos.py -- saida.png objeto[,objeto] vista[,vista] [zc zh] [cor|argila|arame]
vistas: frente, costas, esq, dir, 34, 34t, cima; zc = altura do centro, zh = altura do quadro."""
import bpy, sys, math, os
import numpy as np
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]
sai, objs, vistas = a[0], a[1].split(','), a[2].split(','); zc = float(a[3]) if len(a) > 3 else .86; zh = float(a[4]) if len(a) > 4 else 1.85
modo = a[5] if len(a) > 5 else 'argila'; xc = float(a[6]) if len(a) > 6 else 0.; yc = float(a[7]) if len(a) > 7 else 0.; alto = int(a[8]) if len(a) > 8 else 900
sc = bpy.context.scene
for o in bpy.data.objects: o.hide_render = o.name not in objs and o.type != 'CAMERA'
for o in objs:
    if o in bpy.data.objects and bpy.data.objects[o].type == 'MESH': [setattr(p, 'use_smooth', True) for p in bpy.data.objects[o].data.polygons]
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); bpy.context.scene.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.clip_end = 50
r = sc.render; r.engine = 'BLENDER_WORKBENCH'; r.film_transparent = False
sh = sc.display.shading; sh.light = 'STUDIO' if modo != 'cor' else 'FLAT'; sh.color_type = 'TEXTURE' if modo == 'cor' else 'OBJECT'; sh.show_cavity = modo != 'cor'; sh.show_object_outline = False
sc.display.render_aa = '8'
sc.world = sc.world or bpy.data.worlds.new('w')
sh.show_xray = False
if modo == 'arame':
    for o in objs:
        w = bpy.data.objects[o].modifiers.new('w', 'WIREFRAME'); w.thickness = .0006; w.use_replace = False
AZ = {'frente': 0, 'costas': 180, 'esq': 90, 'dir': -90, '34': 38, '34d': -38, '34t': 142, '34td': -142}
larg = zh * (.62 if zh > 1 else 1.0)
r.resolution_y = alto; r.resolution_x = int(alto * larg / zh); cam.data.ortho_scale = max(zh, larg)
fs = []
for i, v in enumerate(vistas):
    alvo = Vector((xc, yc, zc))
    if v == 'cima': d = Vector((0, -.001, 1)); 
    elif v == 'baixo': d = Vector((0, -.6, -1))
    else: az = math.radians(AZ[v]); d = Vector((math.sin(az), -math.cos(az), 0))
    cam.location = alvo + d.normalized() * 5; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    f = sai[:-4] + '_%d.png' % i; r.filepath = f; bpy.ops.render.render(write_still=True); fs.append(f)
ims = [bpy.data.images.load(f) for f in fs]; h = ims[0].size[1]
arrs = []
for im in ims:
    p = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(p); arrs.append(p.reshape(im.size[1], im.size[0], 4))
t = np.concatenate(arrs, 1); o = bpy.data.images.new('folha', t.shape[1], t.shape[0]); o.pixels.foreach_set(t.ravel()); o.filepath_raw = sai; o.file_format = 'PNG'; o.save()
for f in fs: os.remove(f)
