"""Mostra a mão esculpida sozinha: forma e pintura (cor por vértice numa malha fina)."""
import bpy, sys, time
import numpy as np
sys.path.insert(0, r'D:\19 - Zeldexile\Tools\Kaya')
from kaya_util import *
import kaya_mao as M

limpa()
h = 2.0
t0 = time.time()
V, Q = M.rede(M.campo, (-62, -46, -34), (92, 200, 48), h)
print('MT rede', len(V), 'vertices', len(Q), 'quadrados', round(time.time() - t0, 1), 's')
V = M.relaxa(V, Q, M.campo, 20)
print('MT relaxada', round(time.time() - t0, 1), 's; erro max', float(np.abs(M.campo(V)).max()))
me = bpy.data.meshes.new('mao'); me.from_pydata((V / 1000).tolist(), [], Q.tolist()); me.update()
o = bpy.data.objects.new('mao', me); bpy.context.scene.collection.objects.link(o)
for p in me.polygons: p.use_smooth = True
fina = '-fina' in sys.argv
if fina:
    Vf, Qf = M.rede(M.campo, (-62, -46, -34), (92, 200, 48), 0.55)
    print('MT fina', len(Vf), round(time.time() - t0, 1), 's')
    g = M.gradiente(M.campo, Vf); g /= np.linalg.norm(g, axis=1)[:, None]
    c = M.pinta(Vf, g, np.tile([193.0, 138.0, 106.0], (len(Vf), 1)))
    mf = bpy.data.meshes.new('fina'); mf.from_pydata((Vf / 1000).tolist(), [], Qf.tolist()); mf.update()
    of = bpy.data.objects.new('fina', mf); bpy.context.scene.collection.objects.link(of)
    at = mf.color_attributes.new('cor', 'BYTE_COLOR', 'POINT')
    cc = np.concatenate([c / 255.0, np.ones((len(c), 1))], 1)
    # o Workbench mostra a cor já em sRGB: grava pelo canal sRGB
    at.data.foreach_set('color_srgb', cc.ravel().astype(np.float32))
    mf.color_attributes.active_color = at
c0 = (0.010, 0.075, 0.004)
S = {'palma': (0, 0, 1), 'dorso': (0, 0, -1), 'polegar': (1, 0, 0.15), 'minimo': (-1, 0, 0.1), 'ponta': (0.1, 1, 0.35), '3-4': (0.7, 0.5, -0.8)}
for nome, d in S.items():
    d = np.array(d, float); d /= np.linalg.norm(d)
    de = tuple(np.array(c0) + d * 0.5)
    foto('_mt_' + nome, de, c0, 0.27 if nome != 'ponta' else 0.17, res=(700, 700), modo='forma', so=[o])
    if fina:
        foto('_mtc_' + nome, de, c0, 0.27 if nome != 'ponta' else 0.17, res=(1100, 1100), modo='atributo', so=[of])
print('MT pronto', round(time.time() - t0, 1))
