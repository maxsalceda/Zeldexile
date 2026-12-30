"""Fotos do Ipupiara no Blender com régua em metros e, se houver, os ossos por cima. Para medir juntas e conferir pesos.
Uso: blender -b <arquivo.blend> --python ipu_ve.py -- <saida.jpg> <objeto> vista[,vista...] [--ossos] [--cor <textura>] [--res 1000] [--caixa x0,x1,y0,y1,z0,z1]
Vistas: ladoE ladoD frente tras cima baixo. A caixa recorta o que se vê (metros), para olhar de perto."""
import os, sys, tempfile
import bpy
from mathutils import Vector

arg = sys.argv[sys.argv.index('--') + 1:]; saida, nome, vistas = arg[0], arg[1], arg[2].split(',')
def op(n, d=None): return arg[arg.index(n) + 1] if n in arg else d
res = int(op('--res', 1000)); RAIZ = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
cor = op('--cor', os.path.join(RAIZ, 'Art', 'Meshy', 'ipupiara_fonte', 'ipupiara_cor.png')); cx = [float(v) for v in op('--caixa', '-2.3,2.3,-4.7,4.7,-0.1,4.0').split(',')]
sc = bpy.context.scene; o = bpy.data.objects[nome]
for x in bpy.data.objects: x.hide_render = x is not o
m = bpy.data.materials.new('v'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(cor); e = nt.nodes.new('ShaderNodeBsdfDiffuse'); s = nt.nodes.new('ShaderNodeOutputMaterial')
nt.links.new(t.outputs[0], e.inputs[0]); nt.links.new(e.outputs[0], s.inputs[0]); o.data.materials.clear(); o.data.materials.append(m)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.6, .65, .7, 1)
l = bpy.data.lights.new('s', 'SUN'); l.energy = 3; lo = bpy.data.objects.new('s', l); lo.rotation_euler = (.7, .3, .4); sc.collection.objects.link(lo)
c = bpy.data.cameras.new('c'); c.type = 'ORTHO'; c.clip_end = 100; co = bpy.data.objects.new('c', c); sc.collection.objects.link(co); sc.camera = co
sc.render.engine = 'BLENDER_EEVEE'; sc.view_settings.view_transform = 'Standard'; sc.eevee.taa_render_samples = 8
# direção do olhar, eixo da largura (índice, sinal), eixo da altura
V = dict(ladoE=((1, 0, 0), (1, 1), (2, 1)), ladoD=((-1, 0, 0), (1, -1), (2, 1)), frente=((0, -1, 0), (0, 1), (2, 1)), tras=((0, 1, 0), (0, -1), (2, 1)), cima=((0, 0, 1), (0, 1), (1, 1)), baixo=((0, 0, -1), (0, 1), (1, -1)))
tmp = tempfile.mkdtemp(); fim = []
arma = next((x for x in bpy.data.objects if x.type == 'ARMATURE'), None)
for v in vistas:
    d, (a, sa), (b, sb) = V[v]; d = Vector(d); lim = [(cx[0], cx[1]), (cx[2], cx[3]), (cx[4], cx[5])]
    La, Lb = lim[a][1] - lim[a][0], lim[b][1] - lim[b][0]; rx = res; ry = max(16, int(res * Lb / La)); sc.render.resolution_x, sc.render.resolution_y = rx, ry
    c.ortho_scale = max(La, Lb); meio = Vector([(x + y) / 2 for x, y in lim]); co.location = meio + d * 20
    right = Vector((0, 0, 0)); right[a] = sa; up = Vector((0, 0, 0)); up[b] = sb
    from mathutils import Matrix
    M = Matrix((right, up, d)).transposed(); co.rotation_euler = M.to_euler()
    f = os.path.join(tmp, v + '.png'); sc.render.filepath = f; bpy.ops.render.render(write_still=True)
    linhas = []
    if '--ossos' in arg and arma:
        for pb in arma.pose.bones:
            h, tl = arma.matrix_world @ pb.head, arma.matrix_world @ pb.tail
            def px(p): return ((p[a] - meio[a]) * sa / La + .5) * rx, (.5 - (p[b] - meio[b]) * sb / Lb) * ry
            linhas.append((pb.name, px(h), px(tl)))
    fim.append((f, rx, ry, a, sa, lim[a], b, sb, lim[b], linhas))
import json; json.dump(fim, open(os.path.join(tmp, 'x.json'), 'w')); print('TMP', tmp)
import subprocess; subprocess.run(['python', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'ipu_regua.py'), os.path.join(tmp, 'x.json'), saida])
