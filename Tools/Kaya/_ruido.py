import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k52.blend')
corpo = bpy.data.objects['corpo']
X, F, UV = le(corpo); n = len(X)
W, nomes = matriz_pesos(corpo)
A = arestas_np(F, n)
print('[r] arestas', A.shape, 'soma dos pesos min %.4f max %.4f' % (W.sum(1).min(), W.sum(1).max()))
d = np.abs(W[A[:, 0]] - W[A[:, 1]])
comp = np.linalg.norm(X[A[:, 0]] - X[A[:, 1]], axis=1)
print('[r] aresta: comprimento médio %.4f' % comp.mean())
pior = d.max(1)
ordem = np.argsort(-pior)[:25]
for e in ordem:
    j = int(np.argmax(d[e])); a, b = A[e]
    print('[r] %.3f em %-18s entre %s e %s | pesos a: %s | b: %s' % (pior[e], nomes[j], np.round(X[a], 3), np.round(X[b], 3),
          {nomes[k]: round(float(W[a, k]), 2) for k in np.nonzero(W[a] > 0.02)[0]}, {nomes[k]: round(float(W[b, k]), 2) for k in np.nonzero(W[b] > 0.02)[0]}))
# por osso
mx = d.max(0)
for j in np.argsort(-mx)[:15]:
    print('[r] osso %-18s maior degrau %.3f; arestas com degrau > 0.25: %d' % (nomes[j], mx[j], int((d[:, j] > 0.25).sum())))
