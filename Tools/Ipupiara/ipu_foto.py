"""Fotografa poses do Ipupiara no Blender em uma folha só (usado pelas provas de peso e pela revisão dos clipes)."""
import math, os, subprocess, sys, tempfile
import bpy
import numpy as np
from mathutils import Matrix, Vector
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI)
from ipu_ossos import *
RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..'))
REPOUSO = {}


def aplica(arm, pose):
    """Leva a pose para os ossos do Blender: a matriz local é o giro do mundo de repouso visto pelo próprio osso."""
    if not REPOUSO:
        for n in NOMES: M = arm.data.bones[n].matrix_local.copy(); REPOUSO[n] = (M, M.inverted())
    for i, n in enumerate(NOMES):
        L = np.eye(4); L[:3, :3] = pose.R[i]; L[:3, 3] = CAB[i] + pose.T[i] - pose.R[i] @ CAB[i]; M, Mi = REPOUSO[n]; arm.pose.bones[n].matrix_basis = Mi @ Matrix(L.tolist()) @ M


class Estudio:
    def __init__(s, malha='ipupiara_lod', larg=640, alt=440, cor=None):
        s.arm = bpy.data.objects['ipupiara_rig']; s.o = bpy.data.objects[malha]; sc = s.sc = bpy.context.scene; s.tmp = tempfile.mkdtemp(); s.fotos = []
        for x in bpy.data.objects: x.hide_render = x is not s.o; x.hide_viewport = x not in (s.o, s.arm)
        m = bpy.data.materials.new('foto'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); t = nt.nodes.new('ShaderNodeTexImage'); im = bpy.data.images.load(cor or os.path.join(RAIZ, 'Art', 'Meshy', 'ipupiara_fonte', 'ipupiara_cor.png')); im.scale(4096, 4096); t.image = im
        e = nt.nodes.new('ShaderNodeBsdfDiffuse'); q = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(t.outputs[0], e.inputs[0]); nt.links.new(e.outputs[0], q.inputs[0]); s.o.data.materials.clear(); s.o.data.materials.append(m)
        w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .6, .66, 1)
        l = bpy.data.lights.new('s', 'SUN'); l.energy = 3.2; lo = bpy.data.objects.new('s', l); lo.rotation_euler = (.75, .25, .6); sc.collection.objects.link(lo)
        pm = bpy.data.meshes.new('chao'); pm.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)]); s.chao = bpy.data.objects.new('chao', pm); sc.collection.objects.link(s.chao); pmat = bpy.data.materials.new('areia'); pmat.use_nodes = True; pmat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.5, .42, .3, 1); pmat.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 1; pm.materials.append(pmat)
        # quadriculado de 1 m para ver pata escorregar
        gv = []; gf = []
        for i in range(-15, 16):
            for a in ((i - .012, -15, i + .012, 15), (-15, i - .012, 15, i + .012)): k = len(gv); gv += [(a[0], a[1], .004), (a[2], a[1], .004), (a[2], a[3], .004), (a[0], a[3], .004)]; gf.append((k, k + 1, k + 2, k + 3))
        gm = bpy.data.meshes.new('grade'); gm.from_pydata(gv, [], gf); s.grade = bpy.data.objects.new('grade', gm); sc.collection.objects.link(s.grade)
        c = bpy.data.cameras.new('c'); c.lens = 40; c.clip_end = 200; s.cam = bpy.data.objects.new('c', c); sc.collection.objects.link(s.cam); sc.camera = s.cam
        sc.render.engine = 'BLENDER_EEVEE'; sc.view_settings.view_transform = 'Standard'; sc.eevee.taa_render_samples = 6; sc.render.resolution_x, sc.render.resolution_y = larg, alt; sc.render.image_settings.file_format = 'JPEG'; sc.render.image_settings.quality = 90

    def mira(s, giro, altura, dist, alvo=(0, -.2, 1.5)):
        """giro 0 = de frente para o focinho, 90 = lado esquerdo dele (+x), 180 = de trás."""
        a = math.radians(giro); alvo = Vector(alvo); p = alvo + Vector((math.sin(a) * dist, -math.cos(a) * dist, altura)); s.cam.location = p; s.cam.rotation_euler = (alvo - p).to_track_quat('-Z', 'Y').to_euler()

    def foto(s, pose, titulo, *cam, alvo=(0, -.2, 1.5), chao=True):
        if pose is not None: aplica(s.arm, pose); bpy.context.view_layer.update()
        s.chao.hide_render = s.grade.hide_render = not chao; s.mira(*cam, alvo=alvo); f = os.path.join(s.tmp, f'{len(s.fotos):03d}.jpg'); s.sc.render.filepath = f; bpy.ops.render.render(write_still=True); s.fotos.append((f, titulo))

    def folha(s, saida, colunas):
        lista = os.path.join(s.tmp, 'l.txt'); open(lista, 'w', encoding='utf-8').write('\n'.join(f'{a}|{b}' for a, b in s.fotos)); subprocess.run(['python', '-c', '''
import sys
from PIL import Image, ImageDraw
L=[l.split("|",1) for l in open(sys.argv[1],encoding="utf-8").read().splitlines()]; c=int(sys.argv[3]); I=[Image.open(a) for a,_ in L]; w,h=I[0].size; T=Image.new("RGB",(w*c,h*((len(I)+c-1)//c)))
for i,(im,(_,t)) in enumerate(zip(I,L)): T.paste(im,(i%c*w,i//c*h)); ImageDraw.Draw(T).text((i%c*w+6,i//c*h+5),t,fill=(0,0,0))
T.save(sys.argv[2],quality=88); print("folha",sys.argv[2],T.size)''', lista, saida, str(colunas)])
