"""Folha de poses do Sereno, para julgar os movimentos.
  blender -b <cachorro_rig.blend> -P cao_tira.py -- <saida.png> <colunas> <lado px> <clipe:vista[:quadros a,b,c ou *n][@x,y,z,lado]>...
O chão é a linha clara. Vistas: lado, esq, frente, costas, cima, q34, t34, rosto."""
import bpy, sys, os, numpy as np
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]; out, col, N = a[0], int(a[1]), int(a[2]); s = bpy.context.scene; ro = [o for o in s.objects if o.type == 'ARMATURE'][0]; ro.hide_render = True
S = os.path.dirname(bpy.data.filepath)
for o in s.objects:
    if o.name == 'fechado' or '_lod' in o.name: o.hide_render = True
for m in bpy.data.materials:
    for n in (m.node_tree.nodes if m.use_nodes else ()):
        if n.type == 'TEX_IMAGE': n.image = bpy.data.images.load(S + '/cachorro_cor.png'); n.image.alpha_mode = 'NONE'; m.node_tree.nodes.active = n
me = bpy.data.meshes.new('chao'); me.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)]); ch = bpy.data.objects.new('chao', me); s.collection.objects.link(ch)
s.render.engine = 'BLENDER_WORKBENCH'; h = s.display.shading; h.light = 'STUDIO'; h.color_type = 'TEXTURE'; s.view_settings.view_transform = 'Standard'; h.show_cavity = False; s.render.resolution_x = s.render.resolution_y = N; s.render.film_transparent = False; s.world = s.world or bpy.data.worlds.new('w'); s.world.color = (.5, .55, .6)
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); s.collection.objects.link(cam); s.camera = cam; cam.data.type = 'ORTHO'
D = dict(lado=(1, 0, .06), esq=(-1, 0, .06), frente=(0, -1, .06), costas=(0, 1, .06), cima=(0, -.001, 1), q34=(.70, -.70, .30), t34=(-.70, .70, .3), rosto=(.45, -.9, .1)); F = []; t = out + '_%d.png' % os.getpid()
for x in a[3:]:
    x, _, r = x.partition('@'); p = x.split(':'); ac = bpy.data.actions[p[0]]; v = p[1] if len(p) > 1 else 'lado'; fim = int(ac.frame_range[1]); q = p[2] if len(p) > 2 else '*4'; qs = [int(k) for k in np.linspace(0, fim, int(q[1:]), endpoint=False)] if q[0] == '*' else [int(k) for k in q.split(',')]; ro.animation_data.action = ac
    c = [float(k) for k in r.split(',')] if r else [0, -.05, .48, 1.75]; d = Vector(D[v]).normalized(); cam.data.ortho_scale = c[3]; cam.location = Vector(c[:3]) + d * 8; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    for k in qs:
        s.frame_set(k); s.render.filepath = t; bpy.ops.render.render(write_still=True); im = bpy.data.images.load(t, check_existing=False); P = np.array(im.pixels[:], np.float32).reshape(N, N, 4); bpy.data.images.remove(im); P[:1] = P[:, :1] = 0; F.append(P)
F += [np.zeros_like(F[0])] * (-len(F) % col); G = np.concatenate([np.concatenate(F[i:i + col], 1) for i in range(0, len(F), col)][::-1], 0); G[..., 3] = 1; im = bpy.data.images.new('g', G.shape[1], G.shape[0]); im.pixels = G.ravel(); im.filepath_raw = out; im.file_format = 'PNG'; im.save(); os.remove(t)
