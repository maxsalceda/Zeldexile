"""Folha de quadros dos clipes: cada linha um clipe, oito quadros (ou quantos se pedir).
  blender -b Builds/curral/<bicho>_rig.blend -P cur_tira.py -- saida.jpg clipe,clipe [lado|frente|q34|t34|cabeca] [lado m] [quadros] [de-até, em segundos] [cocho]
"cocho" põe a manjedoura e o palanque onde o jogo os põe, para ver se o focinho chega ao feno e nada atravessa a madeira."""
import bpy, sys, os, math, numpy as np, tempfile
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]; coxo = 'cocho' in a; a = [x for x in a if x != 'cocho']; s = bpy.context.scene; ro = [o for o in s.objects if o.type == 'ARMATURE'][0]; nome = ro.name[:-4]
for o in s.objects:
    if '_lod' in o.name: o.hide_render = True
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')).replace('\\', '/'); cor = f'{R}/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/{nome}_cor.png'
if os.path.exists(cor):
    im = bpy.data.images.load(cor); im.alpha_mode = 'NONE'; m = bpy.data.materials.new('cor'); m.use_nodes = True; t_ = m.node_tree.nodes.new('ShaderNodeTexImage'); t_.image = im; m.node_tree.nodes.active = t_
    for o in s.objects:
        if o.type == 'MESH': o.data.materials.clear(); o.data.materials.append(m)
s.render.engine = 'BLENDER_WORKBENCH'; h = s.display.shading; h.light = 'STUDIO'; h.color_type = 'TEXTURE'; s.view_settings.view_transform = 'Standard'; N = 420; s.render.resolution_x = s.render.resolution_y = N
v = a[2] if len(a) > 2 else 'lado'; L = float(a[3]) if len(a) > 3 else 2.9; NQ = int(a[4]) if len(a) > 4 else 8; tr = [float(x) for x in a[5].split('-')] if len(a) > 5 else None
d = Vector(dict(lado=(-1, 0, 0), esq=(1, 0, 0), frente=(0, -1, 0), q34=(-.7, -.6, .3), e34=(.7, -.6, .3), t34=(-.7, .6, .3), tras=(0, 1, .1), cabeca=(-1, -.45, .1))[v]).normalized(); al = Vector((0, -1.28, 1.62)) if v == 'cabeca' else Vector((0, -.25, L * .42))
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); s.collection.objects.link(cam); s.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = L; cam.location = al + d * 8; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
bpy.ops.mesh.primitive_plane_add(size=8, location=(0, 0, 0))
if coxo:                                                              # medidas de CampCraft.HorseManger e Corral.Manger, em (-x, -z, y)
    def pau(p, q, r):
        p, q = Vector(p), Vector(q); bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=r, depth=(q - p).length, location=(p + q) / 2, rotation=(q - p).to_track_quat('Z', 'Y').to_euler())
    for x in (-.52, .52): pau((x, -1.14, 0), (x, -1.71, .92), .037); pau((x, -1.74, 0), (x, -1.17, .92), .037)
    for sg in (-1, 1):
        for k in range(3): pau((-.66, -1.44 + sg * (.075 + k * .072), .50 + k * .13), (.66, -1.44 + sg * (.075 + k * .072), .50 + k * .13), .05)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=1, location=(0, -1.44, .74)); bpy.context.object.scale = (.68, .19, .13)
    pau((-1.22, -1.96, 1.16), (1.22, -1.96, 1.18), .05)
    for x in (-.95, .95): pau((x, -1.98, 0), (x, -1.98, 1.36), .07)
t = tempfile.gettempdir().replace('\\', '/') + f'/tira_{os.getpid()}.png'; LN = []
for c in a[1].split(','):
    ac = bpy.data.actions[c]; ro.animation_data.action = ac; n = ac.frame_range[1]; F = []; fps = ac.get('fps', 30)
    for i in range(NQ):
        q = (tr[0] + (tr[1] - tr[0]) * i / (NQ - 1)) * fps if tr else n * i / (NQ if c in ('andar', 'parado', 'pastar', 'comer', 'dormir', 'deitada') else NQ - 1)
        s.frame_set(int(round(q))); s.render.filepath = t; bpy.ops.render.render(write_still=True); im = bpy.data.images.load(t, check_existing=False); F.append(np.array(im.pixels[:], np.float32).reshape(N, N, 4)); bpy.data.images.remove(im)
    for j in range(0, NQ, 8): x = F[j:j + 8]; x += [np.zeros_like(F[0])] * (min(8, NQ) - len(x)); LN.append(np.concatenate(x, 1))
os.remove(t); G = np.concatenate(LN[::-1], 0); r = bpy.data.images.new('f', G.shape[1], G.shape[0]); r.pixels.foreach_set(G.ravel()); r.filepath_raw = a[0]; r.file_format = 'JPEG'; r.save()
