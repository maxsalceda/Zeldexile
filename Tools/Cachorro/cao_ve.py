"""Vistas de um .blend ou .glb do Sereno, para medir juntas e julgar poses.
  blender -b --factory-startup -P cao_ve.py -- <arquivo> <saida.png> <vista[@x,y,z,lado]>... [flat] [malha] [clipe=nome:quadro] [cor=pintura.png]
Vistas: lado, esq, frente, costas, cima, baixo, q34, t34, focinho, queixo. A régua (na saída padrão) diz o centro e os metros de cada quadro."""
import bpy, sys, math, os, numpy as np
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]; arq, out = a[0], a[1]; vis = [x for x in a[2:] if x not in ('flat', 'malha') and '=' not in x]
if arq.endswith('.glb'): bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=arq)
else: bpy.ops.wm.open_mainfile(filepath=arq)
s = bpy.context.scene
for x in a[2:]:                                                          # cor=<pintura.png>: a pintura pronta do jogo
    if x.startswith('cor='):
        for m in bpy.data.materials:
            for n in (m.node_tree.nodes if m.use_nodes else ()):
                if n.type == 'TEX_IMAGE': n.image = bpy.data.images.load(x[4:]); n.image.alpha_mode = 'NONE'; m.node_tree.nodes.active = n
ms = [o for o in s.objects if o.type == 'MESH' and '_lod' not in o.name]
for o in s.objects:
    if '_lod' in o.name or o.type == 'ARMATURE': o.hide_render = True
for x in a[2:]:
    if x.startswith('clipe='):
        c, q = x[6:].split(':'); r = [o for o in s.objects if o.type == 'ARMATURE'][0]; r.animation_data.action = bpy.data.actions[c]; s.frame_set(int(q))
Q = np.array([o.matrix_world @ Vector(c) for o in ms for c in o.bound_box]); C = (Q.min(0) + Q.max(0)) / 2; L = float((Q.max(0) - Q.min(0)).max()) * 1.08
s.render.engine = 'BLENDER_WORKBENCH'; h = s.display.shading; h.light = 'FLAT' if 'flat' in a else 'STUDIO'; h.color_type = 'TEXTURE'; s.view_settings.view_transform = 'Standard'; N = 700; s.render.resolution_x = s.render.resolution_y = N; s.render.film_transparent = False
if 'malha' in a:
    for o in ms: m = o.modifiers.new('fio', 'WIREFRAME'); m.thickness = .0008; m.use_replace = False; m.material_offset = 0
s.world = s.world or bpy.data.worlds.new('w'); h.background_type = 'VIEWPORT'; h.background_color = (.55, .6, .62)
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); s.collection.objects.link(cam); s.camera = cam; cam.data.type = 'ORTHO'; F = []
D = dict(lado=(1, 0, 0), esq=(-1, 0, 0), frente=(0, -1, 0), costas=(0, 1, 0), cima=(0, -.001, 1), baixo=(0, -.001, -1), q34=(.62, -.72, .3), t34=(-.62, .72, .3), focinho=(.45, -.9, -.1), queixo=(0, -.8, -.6))
for v in vis:
    n, _, r = v.partition('@'); c, l = C, L
    if r: q = [float(x) for x in r.split(',')]; c, l = np.array(q[:3]), q[3]
    d = Vector(D[n]).normalized(); cam.data.ortho_scale = l; cam.location = Vector(c) + d * 8; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); s.render.filepath = out + '_t.png'; bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(out + '_t.png', check_existing=False); P = np.array(im.pixels[:], np.float32).reshape(N, N, 4); bpy.data.images.remove(im); P[:2] = P[-2:] = P[:, :2] = P[:, -2:] = 0
    for k in range(1, 10): P[::3, int(k * N / 10)] *= .75; P[int(k * N / 10), ::3] *= .75                 # régua: dez casas por quadro
    F.append(P); print('[ve]', n, 'centro', np.round(c, 3).tolist(), 'casa', round(l / 10, 4), 'm')
k = min(3, len(F)) if len(F) != 4 else 2; F += [np.zeros_like(F[0])] * (-len(F) % k); G = np.concatenate([np.concatenate(F[i:i + k], 1) for i in range(0, len(F), k)][::-1], 0); G[..., 3] = 1
im = bpy.data.images.new('g', G.shape[1], G.shape[0]); im.pixels = G.ravel(); im.filepath_raw = out; im.file_format = 'PNG'; im.save(); os.remove(out + '_t.png')
