import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k45.blend')
O = bpy.data.objects
for o in O:
    if o.type == 'MESH':
        X = co(o)
        print(o.name, len(o.data.vertices), 'v', len(o.data.polygons), 'f', 'grupos', [g.name for g in o.vertex_groups][:40], 'z', X[:, 2].min().round(4), X[:, 2].max().round(4), 'x', X[:, 0].min().round(3), X[:, 0].max().round(3), 'y', X[:, 1].min().round(3), X[:, 1].max().round(3), 'oculto', o.hide_render)
corpo = O['corpo']
X, F, UV = le(corpo)
rot, quantas, _ = componentes(F, len(X))
print('componentes do corpo', quantas, np.bincount(rot)[:10])
print('bordas', len(bordas(F, len(X))[0]))
# seções do tronco
for z in (0.90, 0.98, 1.05, 1.10, 1.20, 1.30, 1.34, 1.38, 1.42, 1.45, 1.48, 1.50):
    s = (np.abs(X[:, 2] - z) < 0.006) & (np.abs(X[:, 0]) < 0.16)
    if s.sum():
        print('z %.2f  x %.3f..%.3f  y %.3f..%.3f  centro y %.3f' % (z, X[s, 0].min(), X[s, 0].max(), X[s, 1].min(), X[s, 1].max(), (X[s, 1].min() + X[s, 1].max()) / 2))
