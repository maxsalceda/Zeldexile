"""Bancada dos olhos do Troll: tira as pálpebras antigas de Builds/troll/troll.blend, põe as chapas e as pálpebras de tro_olhos.py, vira os
ossos das pálpebras para onde elas fecham e acerta a pintura; grava Builds/troll/troll_olhos.blend e Builds/troll/exp_cor2.png, para
fotografar com tro_tiras.py antes de refazer o rig. Não mexe em troll.blend nem no jogo.
Uso: blender -b Builds/troll/troll.blend --factory-startup --python Tools/Troll/tro_olhos_ve.py [-- --cor <pintura de partida>.png]
     blender -b Builds/troll/troll_olhos.blend --factory-startup --python Tools/Troll/tro_tiras.py -- parado --t 0 --vistas livre \\
             --livre 0,0,cabeca,.40,0,-.23,.155 --plano --cor Builds/troll/exp_cor2.png"""
import os, sys
import numpy as np
import bpy, bmesh
from mathutils import Vector

AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI)
import tro_olhos as TO
arg = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def op(nome, padrao): return arg[arg.index(nome) + 1] if nome in arg else padrao
OUT = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'troll'))

ob = bpy.data.objects['troll']; ro = bpy.data.objects['troll_rig']; me = ob.data; gi = {g.name: g.index for g in ob.vertex_groups}
velhas = [v.index for v in me.vertices if any(g.group in (gi['palpebra_E'], gi['palpebra_D']) and g.weight > .5 for g in v.groups)]
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.verts[i] for i in velhas], context='VERTS'); bm.verts.ensure_lookup_table(); bm.verts.index_update()
V = np.array([v.co[:] for v in bm.verts]); T = np.array([[l.vert.index for l in t] for t in bm.calc_loop_triangles()]); T = T[V[T].mean(1)[:, 2] > 1.95]
O = TO.olhos(V, T); print('[olhos] pálpebras antigas:', len(velhas), 'vértices; cabeça:', len(T), 'triângulos')
for sg in (1, -1): print('\n'.join(TO.relato(O[sg], sg)))

W = H = 2048; uvl = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify(); tl = bm.loops.layers.float_color.get('traco'); novas = []
UV = TO.uv_tom(W, H)
for sg, L in ((1, '_E'), (-1, '_D')):
    for peca, grupo in (('chapa', 'cabeca'), ('palp', 'palpebra' + L)):
        P, Tp, tom = O[sg][peca]; vs = [bm.verts.new(p) for p in P]
        for v in vs: v[dl][gi[grupo]] = 1.
        for t, nome in zip(Tp, tom):
            f = bm.faces.new([vs[i] for i in t]); f.smooth = True; novas.append((sg, 'normal' if peca == 'chapa' else 'normal_palp'))
            for l in f.loops:
                l[uvl].uv = UV[str(nome)]
                if tl is not None: l[tl] = (0, 0, 0, 1)
bm.to_mesh(me); bm.free(); me.update(); n0 = len(me.polygons) - len(novas)
me.use_auto_smooth = True; me.calc_normals_split(); ns = np.zeros(len(me.loops) * 3, np.float32); me.loops.foreach_get('normal', ns); ns = ns.reshape(-1, 3)
for k, (sg, qual) in enumerate(novas):
    p = me.polygons[n0 + k]; ns[p.loop_start:p.loop_start + p.loop_total] = O[sg][qual]
me.normals_split_custom_set(ns.tolist()); print('[olhos] faces novas:', len(novas), '; malha:', len(me.vertices), 'vértices', len(me.polygons), 'faces')

bpy.context.view_layer.objects.active = ro; bpy.ops.object.mode_set(mode='EDIT')
for sg, L in ((1, '_E'), (-1, '_D')):
    b = ro.data.edit_bones['palpebra' + L]; b.head = Vector(O[sg]['topo']); b.tail = Vector(O[sg]['topo'] + O[sg]['baixo'] * .03); b.align_roll(Vector(O[sg]['plano']))      # Y fecha a pálpebra, Z sai da chapa, X corre pela beira de cima
    print('[olhos] osso palpebra%s: X . beira de cima = %.3f' % (L, abs(float(np.array(b.x_axis) @ O[sg]['eixo']))))
bpy.ops.object.mode_set(mode='OBJECT')

parte = op('--cor', os.path.join(OUT, 'exp_cor.png')); parte = parte if os.path.exists(parte) else os.path.join(OUT, 'troll_cor.png'); im = bpy.data.images.load(os.path.abspath(parte))
px = np.empty(W * H * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(H, W, 4); apagou = TO.pinta(px)
sai = bpy.data.images.new('exp_cor2', W, H, alpha=True); sai.pixels.foreach_set(px.ravel()); sai.filepath_raw = os.path.join(OUT, 'exp_cor2.png'); sai.file_format = 'PNG'; sai.save()
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'troll_olhos.blend')); print('[olhos] pintura de partida:', parte, '->', sai.filepath_raw, '; branco antigo apagado:', apagou, 'pixels;', os.path.join(OUT, 'troll_olhos.blend'))
