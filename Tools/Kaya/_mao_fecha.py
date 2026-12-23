import bpy, sys, os, json, time
import numpy as np
sys.path.insert(0, r'D:\19 - Zeldexile\Tools\Kaya')
from kaya_util import *
import kaya_mao as M, kaya_punho as K
CACHE = r'D:\19 - Zeldexile\Builds\kaya\_mao_malha.npz'
limpa()
if '-nova' in sys.argv or not os.path.exists(CACHE):
    V, Q = M.rede(M.campo, (-62, -46, -34), (92, 200, 48), 2.0); V = M.relaxa(V, Q, M.campo, 20)
    np.savez(CACHE, V=V, Q=Q)
z = np.load(CACHE); V, Q = z['V'], z['Q']
G = json.load(open(r'D:\19 - Zeldexile\Builds\kaya\mao_giros.json'))['giros']
quais = [int(a) for a in sys.argv[sys.argv.index('--') + 1:] if a.lstrip('-').isdigit()] or [18, 50, 75, 95]
S = {'palma': (0.15, 0.1, 1), 'dorso': (0, 0.2, -1), 'polegar': (1, 0.25, 0.35), 'ponta': (0.25, 1, 0.55)}
for f in quais:
    k = int(round(f / 5)); P = K.posa(V, G, k)
    me = bpy.data.meshes.new('m%d' % f); me.from_pydata((P / 1000).tolist(), [], Q.tolist()); me.update()
    o = bpy.data.objects.new('m%d' % f, me); bpy.context.scene.collection.objects.link(o)
    for p in me.polygons: p.use_smooth = True
    for nome, d in S.items():
        d = np.array(d, float); d /= np.linalg.norm(d); c0 = np.array((0.005, 0.055 if f > 40 else 0.075, 0.012))
        foto('_fe_%d_%s' % (f, nome), tuple(c0 + d * 0.5), tuple(c0), 0.19 if f > 40 else 0.24, res=(560, 560), modo='forma', so=[o])
from os.path import join
print('FE pronto')
