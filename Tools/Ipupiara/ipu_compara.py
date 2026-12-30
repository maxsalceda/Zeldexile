"""Põe lado a lado o modelo original (1,87 milhão de triângulos) e a malha do jogo, com a mesma luz e a mesma câmera, com pintura e em barro.
Uso: blender -b Builds/ipupiara/malha.blend --python Tools/Ipupiara/ipu_compara.py -- <saida.jpg>"""
import math, os, subprocess, sys, tempfile
import bpy
import numpy as np
from mathutils import Vector
RAIZ = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')); FONTE = os.path.join(RAIZ, 'Art', 'Meshy', 'ipupiara_fonte'); saida = os.path.abspath(sys.argv[sys.argv.index('--') + 1])
antes = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(FONTE, 'ipupiara.fbx')); alta = [o for o in bpy.data.objects if o not in antes and o.type == 'MESH'][0]
bpy.ops.object.select_all(action='DESELECT'); alta.select_set(True); bpy.context.view_layer.objects.active = alta; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = alta.data; n = len(me.vertices); P = np.empty(n * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3); P *= 9 / np.ptp(P[:, 1]); P[:, 2] -= P[:, 2].min(); P[:, 0] -= np.median(P[P[:, 2] > 2.2, 0]); me.vertices.foreach_set('co', P.ravel()); me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool)); me.use_auto_smooth = False; me.update()
jogo = bpy.data.objects['ipupiara']; sc = bpy.context.scene
def mat(normal, barro):
    m = bpy.data.materials.new('m'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; b.inputs['Roughness'].default_value = .7; b.inputs['Specular'].default_value = .25
    if barro: b.inputs['Base Color'].default_value = (.5, .5, .5, 1)
    else: t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(os.path.join(FONTE, 'ipupiara_cor.png'), check_existing=True); nt.links.new(t.outputs[0], b.inputs['Base Color'])
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(normal, check_existing=True); t.image.colorspace_settings.name = 'Non-Color'; nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(t.outputs[0], nm.inputs['Color']); nt.links.new(nm.outputs[0], b.inputs['Normal']); return m
M = {(o, b): mat(p, b) for o, p in ((alta, os.path.join(FONTE, 'ipupiara_normal.png')), (jogo, os.path.join(RAIZ, 'Builds', 'ipupiara', 'ipupiara_normal.png'))) for b in (0, 1)}
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.5, .55, .6, 1); l = bpy.data.lights.new('s', 'SUN'); l.energy = 3.4; l.use_shadow = False; sc.eevee.use_gtao = True; lo = bpy.data.objects.new('s', l); lo.rotation_euler = (.8, .2, .9); sc.collection.objects.link(lo)
c = bpy.data.cameras.new('c'); c.lens = 50; cam = bpy.data.objects.new('c', c); sc.collection.objects.link(cam); sc.camera = cam; sc.render.engine = 'BLENDER_EEVEE'; sc.view_settings.view_transform = 'Standard'; sc.eevee.taa_render_samples = 16; sc.render.image_settings.file_format = 'JPEG'; sc.render.image_settings.quality = 93; sc.render.resolution_x, sc.render.resolution_y = 960, 600
tmp = tempfile.mkdtemp(); L = []
for barro, giro, alt, dist, alvo in ((0, 48, 1.6, 13.5, (0, -.2, 1.7)), (0, 62, .3, 4.6, (.45, -3.35, 1.95)), (1, 62, .3, 4.6, (.45, -3.35, 1.95)), (1, 95, 1.2, 5.2, (.6, -.6, 2.2)), (0, 40, 1.3, 3.6, (1.6, -2.6, .5))):
    for o, t in ((alta, 'ORIGINAL  %s triângulos' % f'{len(alta.data.polygons):,}'.replace(',', '.')), (jogo, 'NO JOGO  %s triângulos + relevo do original' % f'{len(jogo.data.polygons):,}'.replace(',', '.'))):
        for x in bpy.data.objects: x.hide_render = x.type == 'MESH' and x is not o
        o.data.materials.clear(); o.data.materials.append(M[o, barro]); a = math.radians(giro); q = Vector(alvo); p = q + Vector((math.sin(a) * dist, -math.cos(a) * dist, alt)); cam.location = p; cam.rotation_euler = (q - p).to_track_quat('-Z', 'Y').to_euler(); f = os.path.join(tmp, f'{len(L)}.jpg'); sc.render.filepath = f; bpy.ops.render.render(write_still=True); L.append((f, t))
open(os.path.join(tmp, 'l.txt'), 'w', encoding='utf-8').write('\n'.join('|'.join(x) for x in L))
subprocess.run(['python', '-c', '''
import sys
from PIL import Image, ImageDraw, ImageFont
L=[l.split("|",1) for l in open(sys.argv[1],encoding="utf-8").read().splitlines()]; w,h=960,600; T=Image.new("RGB",(w*2+8,(h+8)*(len(L)//2)),(20,24,32)); d=ImageDraw.Draw(T); f=ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf",24)
for i,(a,t) in enumerate(L):
    x,y=i%2*(w+8),i//2*(h+8); T.paste(Image.open(a),(x,y)); d.text((x+15,y+11),t,fill=(255,255,255),font=f); d.text((x+14,y+10),t,fill=(16,22,34),font=f)
T.save(sys.argv[2],quality=92); print("folha",T.size)''', os.path.join(tmp, 'l.txt'), saida])
