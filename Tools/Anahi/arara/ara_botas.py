"""Botas da Arara-azul, passo 2: gira cada bota para a frente, abaixa o salto (a do Meshy ergueria 11 cm) e calça por cima do macacão ajustado.
  blender -b --factory-startup -P Tools/Anahi/arara/ara_botas.py -- [pasta da foto]"""
import bpy, sys, json, numpy as np
sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi'); sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi/arara')
import an_util as A, kaya_util as U
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ENT = A.OUT + '/arara'; ss = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(v, float) - a) / (b - a), 0, 1))
z_ = np.load(ENT + '/botas_reduzida.npz'); X, F, UV = z_['X'], z_['F'], z_['UV']; mc = np.load(ENT + '/macacao_ajustada.npz')
ESC, SOLA, SEAT, ABRE = .172, .065, .668, np.radians(7)                          # escala, quanto o salto ergue, altura do salto no modelo, pé aberto
AR = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); GR = np.bincount(AR.ravel(), minlength=len(X)); T = BVHTree.FromPolygons(X.tolist(), F.tolist()); Y = np.zeros_like(X); baixo = np.zeros(len(X))
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a53.blend'); O = bpy.data.objects; XB, FB = U.co(O['Anahi_Corpo']), U.tris(O['Anahi_Corpo'])[0]
def espalha(v, n):
    for _ in range(n): v = .5 * v + .5 * (np.bincount(AR[:, 0], v[AR[:, 1]], len(X)) + np.bincount(AR[:, 1], v[AR[:, 0]], len(X))) / np.maximum(GR, 1)
    return v
for s in (1, -1):
    q = X[:, 0] * s > 0; P = X[q] * [s, 1, 1]; f = np.array([.651, -.759]); f /= np.hypot(*f); l = np.array([-f[1], f[0]]); u, w, h = P[:, :2] @ f, P[:, :2] @ l, P[:, 2] + .846; u0, u1 = u.min(), u.max(); wm = np.median(w[h < .06])
    # por baixo: a sola, o arco e, no salto, a altura em que ele nasce
    us = np.linspace(u0 + .01, u1 - .01, 80); b = []
    for a in us:
        c = f * a + l * wm; r = T.ray_cast(Vector((c[0] * s, c[1], -1.)), Vector((0, 0, 1)), 2.); b.append(r[3] - .154 if r[0] else 0)
    b = np.array(b); arco = np.nonzero(b > .30)[0]; k = arco.max() if len(arco) else 20; i0 = np.nonzero((us > us[k] - 9) & (b > .5))[0]; topo = i0.min() if len(i0) else k; b[:topo] = np.interp(us[:topo], [us[0], us[topo]], [SEAT, b[topo]]); b = np.convolve(np.pad(b, 3, 'edge'), np.ones(7) / 7, 'valid'); print('[ara] bota', s, 'comprimento %.3f' % (u1 - u0), 'arco', np.round(b[::8], 2).tolist())
    bu = np.interp(u, us, b); r = SOLA / (SEAT * ESC); hh = np.where(h > bu, ESC * (h - (1 - r) * bu), ESC * r * h) - SOLA; baixo[q] = 1 - np.clip(bu / SEAT, 0, 1)
    cima = h > 1.25; uc, wc = [(np.percentile(v[cima], 2) + np.percentile(v[cima], 98)) / 2 for v in (u, w)]; zt = float(np.median(hh[cima])); leg = XB[(np.abs(XB[:, 2] - zt) < .008) & (XB[:, 0] > 0) & (XB[:, 0] < .18)]; c = (leg.min(0) + leg.max(0))[:2] / 2
    du, dw = (u - uc) * ESC, (w - wc) * ESC; fr, la = np.array([np.sin(ABRE), -np.cos(ABRE)]), np.array([np.cos(ABRE), np.sin(ABRE)]); Y[q] = np.stack([s * (c[0] + du * fr[0] + dw * la[0]), c[1] + du * fr[1] + dw * la[1], hh], 1); print('[ara] cano até %.3f, y de %.3f a %.3f' % (hh.max(), Y[q][:, 1].min(), Y[q][:, 1].max()))
just = mc['justa'][mc['F']].all(1); alvo = BVHTree.FromPolygons(mc['X'].tolist(), mc['F'][just].tolist())
import ara_empurra; Y = ara_empurra.fora(Y, alvo, .0030, (.03, .022, .016, .012), Y[:, 2] > .09, alcance=.05)
np.savez(ENT + '/botas_ajustada.npz', X=Y, F=F, UV=UV, baixo=baixo, sola=SOLA)
if '--' in sys.argv and len(sys.argv) > sys.argv.index('--') + 1:
    S = sys.argv[-1]; sc = bpy.context.scene
    def poe(nome, X, F, UV, tex):
        me = bpy.data.meshes.new(nome); me.from_pydata(X.tolist(), [], F.tolist()); o = O.new(nome, me); sc.collection.objects.link(o); me.uv_layers.new(name='u').data.foreach_set('uv', UV.ravel()); me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); mt = bpy.data.materials.new(nome); mt.use_nodes = True; t = mt.node_tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(ENT + '/' + tex); mt.node_tree.nodes.active = t; me.materials.append(mt)
    poe('Macacao', mc['X'], mc['F'], mc['UV'], 'macacao_Image_0.png'); poe('Botas', Y, F, UV, 'botas_Image_0.png')
    for q in O: q.hide_render = q.name not in ('Macacao', 'Botas', 'Anahi_Corpo')
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'; cam = O.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = .42; sc.render.resolution_x, sc.render.resolution_y = 1000, 1000
    for i, a in enumerate((0, 50, 90, 180)): d = Vector((np.sin(np.radians(a)), -np.cos(np.radians(a)), .15)).normalized(); cam.location = Vector((0, -.05, .10)) + d * 4; cam.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); sc.render.filepath = S + '/bo%d.png' % i; bpy.ops.render.render(write_still=True)
