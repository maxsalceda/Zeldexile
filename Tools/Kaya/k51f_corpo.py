"""Etapa 51f, parte do Blender: grava os triângulos da pele do corpo (UV, posição, normal e concavidade), para o k51g pintar a anatomia.

  blender -b --factory-startup --python-exit-code 1 -P Tools/Kaya/k51f_corpo.py
Entrada: Builds/kaya/k52.blend. Saída: Builds/kaya/k51f_corpo.npz (metros, no repouso).
"""
import os

import bpy
import numpy as np

SAI = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), 'Builds', 'kaya')
bpy.ops.wm.open_mainfile(filepath=os.path.join(SAI, 'k52.blend'))
o = bpy.data.objects.get('corpo') or bpy.data.objects['Kaya_Corpo']
m = o.data
m.calc_loop_triangles(); m.calc_normals()
n = len(m.vertices)
v = np.zeros(n * 3); m.vertices.foreach_get('co', v); v = v.reshape(-1, 3)
M = np.array(o.matrix_world); v = v @ M[:3, :3].T + M[:3, 3]
nv = np.zeros(n * 3); m.vertices.foreach_get('normal', nv); nv = nv.reshape(-1, 3) @ M[:3, :3].T
nv /= np.maximum(np.linalg.norm(nv, axis=1, keepdims=True), 1e-9)
t = np.zeros(len(m.loop_triangles) * 3, int); m.loop_triangles.foreach_get('vertices', t); t = t.reshape(-1, 3)
l = np.zeros(len(m.loop_triangles) * 3, int); m.loop_triangles.foreach_get('loops', l); l = l.reshape(-1, 3)
mi = np.zeros(len(m.loop_triangles), int); m.loop_triangles.foreach_get('material_index', mi)
uv = np.zeros(len(m.loops) * 2); m.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
print('[k51f] materiais', [(i, s.name if s else None, int((mi == i).sum())) for i, s in enumerate(m.materials)], 'uv', m.uv_layers.active.name)
e = np.zeros(len(m.edges) * 2, int); m.edges.foreach_get('vertices', e); e = e.reshape(-1, 2)
# concavidade: quanto a superfície fecha em volta de cada ponto (1/m), alisada pela malha até a escala pedida
comp = np.linalg.norm(v[e[:, 0]] - v[e[:, 1]], axis=1)
w = 1.0 / np.maximum(comp, 1e-5)
soma = np.zeros(n); np.add.at(soma, e[:, 0], w); np.add.at(soma, e[:, 1], w)


def passo(a):
    r = np.zeros_like(a)
    p = w[:, None] if a.ndim == 2 else w
    np.add.at(r, e[:, 0], a[e[:, 1]] * p); np.add.at(r, e[:, 1], a[e[:, 0]] * p)
    return r / (soma[:, None] if a.ndim == 2 else soma)


def alisa(a, k):
    for _ in range(k):
        a = 0.5 * a + 0.5 * passo(a)
    return a


grosso = {}
for nome, k in (('fina', 30), ('media', 140), ('larga', 500)):
    s = alisa(v.copy(), k)
    grosso[nome] = ((s - v) * nv).sum(1) * 1000.0      # mm que o ponto está abaixo (+) da superfície alisada
np.savez_compressed(os.path.join(SAI, 'k51f_corpo.npz'), uv=uv[l].astype(np.float32), p=v[t].astype(np.float32), n=nv[t].astype(np.float32),
                    mat=mi, **{k: a[t].astype(np.float32) for k, a in grosso.items()})
print('[k51f] pronto:', len(t), 'triângulos; aresta média', round(float(np.median(comp)) * 1000, 2), 'mm')

# ---------------- onde a camisa mais estica ----------------
# A sombra pintada no fundo da axila só existe com o braço baixo; com ele erguido o pano dali estica até o triplo e o traço vira
# franja. Aqui se mede o quanto cada ponto estica nas poses de braço erguido, para o k54 clarear a pintura ali.
import sys  # noqa: E402
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import le, arestas_np, laplaciano, solta_pose  # noqa: E402
import kaya_corretivos as KC  # noqa: E402
arm, cam = bpy.data.objects['Kaya'], bpy.data.objects['Camisa']; X, F, U = le(cam)
tabs = [KC.tabela(arm, 'Camisa', lado) for lado in ('Left', 'Right')]


def planos(Y):
    """Produtos internos das duas arestas de cada face: medem a forma dela sem olhar para onde está virada."""
    a, b = Y[F[:, 1]] - Y[F[:, 0]], Y[F[:, 2]] - Y[F[:, 0]]
    return np.stack([(a * a).sum(1), (a * b).sum(1), (a * b).sum(1), (b * b).sum(1)], 1).reshape(-1, 2, 2)


G0 = planos(X) + np.eye(2) * 1e-12; L = np.linalg.inv(np.linalg.cholesky(G0)); estica = np.ones(len(X))
for nome in ('BracoLado', 'BracoAlto', 'BracoFrenteAlto', 'BracoLadoAlto', 'BracoFrente'):
    KC.poe(arm, nome, 'dois'); KC.aplica(arm, [cam], tabs); bpy.context.view_layer.update()
    ev = cam.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh(); Y = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get('co', Y); ev.to_mesh_clear()
    s = np.sqrt(np.maximum(np.linalg.eigvalsh(L @ planos(Y.reshape(-1, 3)) @ L.transpose(0, 2, 1))[:, 1], 0))
    for k in range(3): np.maximum.at(estica, F[:, k], np.minimum(s, 4))
estica = laplaciano(estica, arestas_np(F, len(X)), len(X), voltas=8)
np.savez_compressed(os.path.join(SAI, 'k51f_camisa.npz'), uv=U.reshape(-1, 3, 2).astype(np.float32), estica=estica[F].astype(np.float32), p=X[F].astype(np.float32))
print('[k51f] camisa: estica p50 %.2f p90 %.2f p99 %.2f' % tuple(np.percentile(estica, [50, 90, 99])))
