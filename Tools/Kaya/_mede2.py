import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k51.blend')
O = bpy.data.objects
D = json.load(open(os.path.join(OUT, 'k51_juntas.json')))
zq = D['z_queixo']; x0 = D['x_meio']; xc = D['x_corpo']
for o in O:
    if o.type == 'MESH':
        print('[m]', o.name, len(o.data.vertices), len(o.data.polygons), [m.name for m in o.data.materials], [g.name for g in o.vertex_groups][-6:], 'uv', [u.name for u in o.data.uv_layers])
        for m in o.data.materials:
            for nd in m.node_tree.nodes:
                if nd.type == 'TEX_IMAGE' and nd.image: print('     ', m.name, '->', nd.image.name, nd.image.filepath)
corpo = O['corpo']; X, F, UV = le(corpo)
W, nomes = matriz_pesos(corpo)
for g in ('k_cabeca', 'k_rosto'):
    v = W[:, nomes.index(g)]
    m = (v > 0.05) & (v < 0.95)
    print('[m]', g, 'cheios', int((v >= 0.95).sum()), 'transição', int(m.sum()), 'z da transição %.3f..%.3f' % (X[m][:, 2].min(), X[m][:, 2].max()) if m.any() else '', 'z dos cheios %.3f..%.3f' % (X[v >= 0.95][:, 2].min(), X[v >= 0.95][:, 2].max()))
print('[m] queixo z %.4f, x0 %.4f, xc %.4f' % (zq, x0, xc))
# perfil da cabeça e do pescoço na faixa central e largura por altura
for z in np.arange(zq - 0.10, zq + 0.24, 0.01):
    m = np.abs(X[:, 2] - z) < 0.004
    c = m & (np.abs(X[:, 0] - x0) < 0.012)
    if c.sum() < 3: continue
    print('[m] z %.3f (queixo %+.3f): y frente %.3f fundo %.3f | x %.3f..%.3f' % (z, z - zq, X[c][:, 1].min(), X[c][:, 1].max(), X[m][:, 0].min(), X[m][:, 0].max()))
# orelhas: pontos mais afastados do meio na cabeça
cab = W[:, nomes.index('k_cabeca')] > 0.5
for s in (1, -1):
    m = cab & (X[:, 2] > zq + 0.03) & (X[:, 2] < zq + 0.14) & (X[:, 1] > 0.02)
    i = np.nonzero(m)[0]
    k = i[np.argmax(X[i, 0] * s)]
    perto = i[(np.abs(X[i, 0] - X[k, 0]) < 0.012)]
    print('[m] orelha lado %+d: ponto mais para fora %s; faixa a 12 mm dele: y %.3f..%.3f z %.3f..%.3f' % (s, np.round(X[k], 4), X[perto][:, 1].min(), X[perto][:, 1].max(), X[perto][:, 2].min(), X[perto][:, 2].max()))
# seções do tronco na faixa central
for z in (0.90, 0.94, 1.0, 1.05, 1.10, 1.17, 1.25, 1.315, 1.36, 1.40, 1.437, 1.47, 1.50):
    m = (np.abs(X[:, 2] - z) < 0.006) & (np.abs(X[:, 0] - xc) < 0.02)
    mm = (np.abs(X[:, 2] - z) < 0.006) & (np.abs(X[:, 0] - xc) < 0.25) & (np.abs(X[:, 1]) < 0.2)
    print('[m] tronco z %.3f: y %.3f..%.3f' % (z, X[m][:, 1].min(), X[m][:, 1].max()))
print('[m] cabelo z max %.4f; corpo z max %.4f' % (co(O['Cabelo'])[:, 2].max(), X[:, 2].max()))
