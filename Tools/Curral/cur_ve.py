"""Vistas de um .blend de Builds/curral com régua de 10 cm (para medir juntas).  blender -b <arq.blend> -P cur_ve.py -- saida.jpg [vistas] [centro x,y,z] [lado m] [malha] [cor=pintura.png]"""
import bpy, sys, os, math, numpy as np
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]; cor = [x[4:] for x in a if x.startswith('cor=')]; a = [x for x in a if not x.startswith('cor=')]; out = a[0]; vis = (a[1] if len(a) > 1 else 'lado,frente,cima,q34').split(','); s = bpy.context.scene
ms = [o for o in s.objects if o.type == 'MESH' and not o.hide_render and '_lod' not in o.name]; s.render.engine = 'BLENDER_WORKBENCH'; h = s.display.shading; h.light = 'STUDIO'; h.color_type = 'TEXTURE'; s.view_settings.view_transform = 'Standard'
h.show_object_outline = True
if cor:        # cor=<arquivo>: a pintura pronta, sem luz
    h.light = 'FLAT'
    for m in bpy.data.materials:
        for n in (m.node_tree.nodes if m.use_nodes else ()):
            if n.type == 'TEX_IMAGE': n.image = bpy.data.images.load(cor[0]); n.image.alpha_mode = 'NONE'; m.node_tree.nodes.active = n
Q = np.array([o.matrix_world @ Vector(c) for o in ms for c in o.bound_box]); c = (Q.min(0) + Q.max(0)) / 2; L = float((Q.max(0) - Q.min(0)).max()) * 1.05
if len(a) > 2 and a[2] != '-': c = np.array([float(x) for x in a[2].split(',')])
if len(a) > 3: L = float(a[3])
if len(a) > 4: h.show_wireframes = True
N = 900; s.render.resolution_x = s.render.resolution_y = N; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); s.collection.objects.link(cam); s.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = L; F = []
D = dict(lado=(1, 0, 0), esq=(-1, 0, 0), frente=(0, -1, 0), costas=(0, 1, 0), cima=(0, -.0001, 1), baixo=(0, -.0001, -1), q34=(.62, -.72, .3), t34=(-.62, .72, .3))
import tempfile
t = tempfile.gettempdir().replace('\\', '/') + f'/cur_{os.getpid()}.png'
for v in vis:
    d = Vector(D[v]).normalized(); cam.location = Vector(c) + d * 8; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); s.render.filepath = t; bpy.ops.render.render(write_still=True); bpy.context.view_layer.update()
    im = bpy.data.images.load(t, check_existing=False); A = np.array(im.pixels[:], np.float32).reshape(N, N, 4)[..., :3].copy(); bpy.data.images.remove(im)
    if v[1:] != '34':
        m = cam.matrix_world; X, Y = np.array(m.col[0][:3]), np.array(m.col[1][:3]); passo = .1 if L > .9 else .02
        for ax, e in ((X, 1), (Y, 0)):
            k = int(np.abs(ax).argmax()); sg = np.sign(ax[k]); o = c[k] * sg - L / 2
            for i in range(int(np.ceil(o / passo)), int((o + L) / passo) + 1):
                p = int((i * passo - o) / L * N)
                if not 0 <= p < N: continue
                f = .45 if i % 5 == 0 else .15; cor = np.array((1, .1, .1) if i == 0 else (0, 0, 0)); sl = (slice(None), p) if e else (p, slice(None)); A[sl] = A[sl] * (1 - f) + cor * f
    F.append(A)
os.remove(t); r = bpy.data.images.new('f', N * len(F), N); B = np.ones((N, N * len(F), 4), np.float32); B[..., :3] = np.concatenate(F, 1); r.pixels.foreach_set(B.ravel()); r.filepath_raw = out; r.file_format = 'JPEG'; r.save()
