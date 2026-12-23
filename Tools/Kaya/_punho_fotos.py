"""Apoio do punho: fotografa as mãos do jogo (pele e pintura do k52.blend) com uma tabela de giros.

  blender -b --factory-startup -P Tools/Kaya/_punho_fotos.py -- <prefixo> <giros.json> [E|D|ED] [dobras...] [cabo=raio] [cor|forma] [vistas=a,b]
"""
import json
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *  # noqa: E402,F403
import _punho_lib as L  # noqa: E402
import kaya_util as U  # noqa: E402

arg = argumentos()
prefixo, arq = arg[:2]
lados = next((a for a in arg[2:] if a in ('E', 'D', 'ED')), 'E')
dobras = [float(a) for a in arg[2:] if a.replace('.', '').lstrip('-').isdigit()] or [0, 18, 75, 95]
cabo = next((float(a[5:]) for a in arg if a.startswith('cabo=')), 0.0)
modo = 'forma' if 'forma' in arg else 'cor'
# de onde olhar, no quadro da mão: x para o polegar, y para a ponta dos dedos, z para fora da palma
VISTAS = {'palma': (0.1, 0.05, 1), 'frente': (0.15, 1, 0.45), 'polegar': (1, 0.1, 0.15), '3-4': (0.75, 0.55, 0.8), 'baixo': (0.35, -0.75, 0.9), 'jogo': (0.3, 0.55, 1), 'jogo2': (0.7, 0.1, 1), 'dorso': (0.25, 0.3, -1), 'minimo': (-1, 0.1, 0.5)}
quais = next((a[7:].split(',') for a in arg if a.startswith('vistas=')), list(VISTAS))
U.FOTOS = os.path.join(L.DIR, 'fotos'); os.makedirs(U.FOTOS, exist_ok=True)

abre('k52.blend')
corpo = bpy.data.objects['corpo']; rig = json.load(open(os.path.join(OUT, 'k52_rig.json')))
for m in list(corpo.modifiers):
    corpo.modifiers.remove(m)
z = np.load(os.path.join(L.DIR, 'malha.npz'))
dob, G = L.le_giros(arq)
if dob[-1] != 95:
    print('atenção: a tabela vai até', dob[-1])
sc = U._cena()
sh = sc.display.shading


def estilo():
    sh.light = 'STUDIO'; sh.color_type = 'TEXTURE' if modo == 'cor' else 'SINGLE'; sh.single_color = (0.78, 0.60, 0.47)
    sh.show_cavity = True; sh.cavity_type = 'BOTH'; sh.cavity_ridge_factor = 0.6; sh.cavity_valley_factor = 1.4
    sh.curvature_ridge_factor = 0.4; sh.curvature_valley_factor = 1.0
    sh.show_shadows = True; sh.shadow_intensity = 0.35; sh.show_object_outline = True; sh.object_outline_color = (0.05, 0.03, 0.02)
    sh.show_backface_culling = False


for l in lados:
    lado = {'E': 'Left', 'D': 'Right'}[l]
    Q = np.array(rig['maos'][lado]['quadro']); mm = rig['maos'][lado]['mm']; J = np.array(rig['juntas'][lado + 'Hand'])
    V, T, W, nomes = L.malha(l); usa = z['usa_' + l]
    o = corpo.copy(); o.data = corpo.data.copy(); bpy.context.scene.collection.objects.link(o)
    fica = np.zeros(len(corpo.data.vertices), bool); fica[usa] = True
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not fica[v.index]], context='VERTS')
    bm.to_mesh(o.data); bm.free()
    for p in o.data.polygons:
        p.use_smooth = True
    assert len(o.data.vertices) == len(usa)
    alvo = [o]
    if cabo:
        bpy.ops.mesh.primitive_cylinder_add(radius=cabo * mm, depth=170 * mm, vertices=48)
        c = bpy.context.object; e = Q @ unit(np.array([0.965, 0.25, 0.06]))
        c.rotation_mode = 'QUATERNION'; c.rotation_quaternion = Vector(e).to_track_quat('Z', 'Y'); c.location = J + Q @ (np.array([-7.3, 80.3, 28.7]) * mm)
        for p in c.data.polygons:
            p.use_smooth = True
        alvo.append(c)
    for f in dobras:
        X, _ = L.posa(V, W, nomes, L.na_dobra(dob, G, f))
        poe_co(o, J + (X * mm) @ Q.T)
        c0 = np.array((4.0, 66.0 if f > 60 else 90.0, 14.0 if f > 60 else 6.0))
        for nome in quais:
            d = unit(np.array(VISTAS[nome], float))
            larg = (0.17 if f > 60 else 0.25)
            _foto_real = U.foto
            U._cena = lambda: sc
            de = J + Q @ (c0 * mm) + Q @ d * 0.6; para = J + Q @ (c0 * mm)
            # a mesma câmera de kaya_util, com sombreado, sombra e linha
            U._cam.location = de
            U._cam.rotation_euler = Vector(para - de).to_track_quat('-Z', 'Y').to_euler()
            up = Q @ np.array([0, -1.0, 0]) if nome != 'frente' else Q @ np.array([0, 0, -1.0])
            zc = -unit(para - de); xc = unit(np.cross(up, zc)); yc = np.cross(zc, xc)
            U._cam.rotation_euler = Matrix(np.stack([xc, yc, zc], 1).tolist()).to_euler()
            U._cam.data.type = 'ORTHO'; U._cam.data.ortho_scale = larg; U._cam.data.clip_start = 0.01
            for ob in bpy.data.objects:
                if ob.type in ('MESH', 'ARMATURE'):
                    ob.hide_render = ob not in alvo
            estilo(); sc.render.resolution_x = sc.render.resolution_y = 560
            sc.render.filepath = os.path.join(U.FOTOS, '%s-%s-%02d-%s.png' % (prefixo, l, int(f), nome))
            bpy.ops.render.render(write_still=True)
print('[fotos] pronto')
