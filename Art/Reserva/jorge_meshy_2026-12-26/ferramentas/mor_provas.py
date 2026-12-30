"""Prova dos rostos: aberto, piscando, falando, sorrindo, triste, de lado e a versão média, de cada morador preparado por mor_corpo.py.
Uso: blender -b --python mor_provas.py -- saida.png nome:r,g,b ...   (r,g,b = cor da pálpebra)"""
import math, os, sys
import bpy
import numpy as np
from mathutils import Vector
AQUI = os.path.dirname(os.path.abspath(__file__)); RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..'))
PASTA = os.environ.get('MOR_SAIDA'); out, *quem = sys.argv[sys.argv.index('--') + 1:]; S = 340; linhas = []
for q in quem:
    nome, cor = q.split(':'); cor = np.array([float(x) for x in cor.split(',')])
    bpy.ops.wm.open_mainfile(filepath=os.path.join(PASTA or os.path.join(RAIZ, 'Builds', 'moradores'), nome + '.blend'))
    sc = bpy.context.scene; ro = bpy.data.objects['mor']; ro.data.pose_position = 'REST'; cab = ro.data.bones['Head'].head_local
    src = bpy.data.images.load(os.path.join(PASTA or os.path.join(RAIZ, 'Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/Moradores'), nome + '_cor.png')); src.alpha_mode = 'CHANNEL_PACKED'
    W, H = src.size; p = np.array(src.pixels[:], np.float32).reshape(H, W, 4); a = p[..., 3:4]; f = p.copy(); f[..., 3] = 1; ab = f.copy()
    lid = np.clip((1 - a) * 2, 0, 1); cil = np.clip((.5 - a) * 2, 0, 1); f[..., :3] = f[..., :3] * (1 - lid) + cor * lid; f[..., :3] = f[..., :3] * (1 - cil) + np.array([.10, .055, .05]) * cil
    I = []
    for k, x in (('a', ab), ('f', f)): im = bpy.data.images.new(k, W, H, alpha=True); im.pixels = x.ravel(); im.update(); I.append(im)
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'FLAT'; sc.display.shading.color_type = 'TEXTURE'; sc.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; sc.render.resolution_x = sc.render.resolution_y = S; L = []
    for alvo, im, forma, g, lado in ((nome, 0, '', 0, .24), (nome, 1, '', 0, .24), (nome, 0, 'fala', 0, .24), (nome, 0, 'sorriso', 0, .24), (nome, 0, 'triste', 0, .24), (nome, 0, '', 40, .26), (nome + '_lod1', 0, '', 25, .3)):
        for o in bpy.data.objects:
            if o.type == 'MESH': o.hide_render = o.name != alvo
        for m in bpy.data.materials:
            if m.use_nodes:
                for n in m.node_tree.nodes:
                    if n.type == 'TEX_IMAGE' and n.image and n.image.size[0] > 0: n.image = I[im]; m.node_tree.nodes.active = n
        for k in bpy.data.objects[nome].data.shape_keys.key_blocks: k.value = 1. if k.name == forma else 0.
        r = math.radians(g); d = Vector((math.sin(r), -math.cos(r), 0)); c = Vector((cab.x, cab.y - .03, cab.z + .10)); cam.location = c + d * 3; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.data.ortho_scale = lado
        sc.render.filepath = os.path.abspath(out) + '.t.png'; bpy.ops.render.render(write_still=True); t = bpy.data.images.load(sc.render.filepath); L.append(np.array(t.pixels[:], np.float32).reshape(S, S, 4)); bpy.data.images.remove(t)
    linhas.append(np.concatenate(L, 1))
os.remove(os.path.abspath(out) + '.t.png'); F = np.concatenate(linhas[::-1], 0); r = bpy.data.images.new('f', F.shape[1], F.shape[0]); r.pixels = F.ravel(); r.filepath_raw = os.path.abspath(out); r.file_format = 'PNG'; r.save()
