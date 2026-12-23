"""Fotos soltas para conferência: blender -b -P _olha.py -- arquivo.blend"""
import bpy, os, sys
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre(argumentos()[0])
O = bpy.data.objects
corpo = O['corpo']; traje = O['traje']; traje.hide_render = False
pecas = [O[n] for n in ('Cabelo', 'Camisa', 'Calca', 'Alpercatas')]
cab = (0, 0, 1.61)
for vista, de in (('frente', (0, -6, 0)), ('3-4', (3.6, -4.8, 0))):
    foto('olha-rosto-corpo-%s' % vista, Vector(cab) + Vector(de), cab, 0.30, res=(1400, 1400), modo='cor', so=[corpo])
    foto('olha-rosto-traje-%s' % vista, Vector(cab) + Vector(de), cab, 0.30, res=(1400, 1400), modo='cor', so=[traje])
    foto('olha-rosto-junto-%s' % vista, Vector(cab) + Vector(de), cab, 0.30, res=(1400, 1400), modo='cor', so=[corpo, O['Cabelo']])
# alpercatas na alta, sozinhas
Xt, Ft, UVt = le(traje)
cl = np.empty(len(traje.data.polygons), np.int32); traje.data.polygons.foreach_get('material_index', cl)
X, F, UV, _ = recorta(Xt, Ft, UVt, cl == 4)
s = faz('sola_alta', X, F, UV, traje.data.materials[4])
N = normais_np(X, F)
for lado, sel in (('E', X[:, 0] > 0), ('D', X[:, 0] < 0)):
    z = X[sel, 2]
    print('[olha] pé %s: z min %.4f max %.4f; percentis 5/25/50/75/95: %s' % (lado, z.min(), z.max(), np.round(np.percentile(z, [5, 25, 50, 75, 95]), 4)))
    par = sel & (np.abs(N[:, 2]) < 0.3) & (X[:, 2] < 0.02)
    print('[olha]   parede: z de %.4f a %.4f (95%%: %.4f); x de %.3f a %.3f; y de %.3f a %.3f' % (X[par, 2].min(), X[par, 2].max(), np.percentile(X[par, 2], 95), X[sel, 0].min(), X[sel, 0].max(), X[sel, 1].min(), X[sel, 1].max()))
Xc = co(corpo)
pe = (Xc[:, 2] < 0.05)
print('[olha] pé do corpo: z min %.4f; x %.3f a %.3f; y %.3f a %.3f' % (Xc[pe, 2].min(), Xc[pe & (Xc[:, 0] > 0), 0].min(), Xc[pe, 0].max(), Xc[pe, 1].min(), Xc[pe, 1].max()))
alvo = (0.2, 0.0, 0.04)
for vista, de in (('lado', (6, 0, 0.3)), ('frente', (0, -6, 1.5)), ('alto', (0, -0.5, 6)), ('dentro', (-6, 0, 0.6))):
    foto('olha-sola-%s' % vista, Vector(alvo) + Vector(de), alvo, 0.34, res=(1000, 700), modo='forma', so=[s])
    foto('olha-sola-cor-%s' % vista, Vector(alvo) + Vector(de), alvo, 0.34, res=(1000, 700), modo='cor', so=[s])
    foto('olha-pe-traje-%s' % vista, Vector(alvo) + Vector(de), alvo, 0.34, res=(1000, 700), modo='cor', so=[traje])
