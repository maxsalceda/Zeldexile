import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
from kaya_poses import *
abre('k52%s.blend' % os.environ.get('K52S', ''))
O = bpy.data.objects
arm = O['Kaya']; corpo = O['corpo']
rig = json.load(open(os.path.join(OUT, 'k52%s_rig.json' % os.environ.get('K52S', ''))))
J = {k: np.array(v) for k, v in rig['juntas'].items()}
X, F, UV = le(corpo); n = len(X)
W, nomes = matriz_pesos(corpo)
A = arestas_np(F, n)
pose(arm, 'alto')
dg = bpy.context.evaluated_depsgraph_get()
ev = corpo.evaluated_get(dg); me = ev.to_mesh()
Y = np.zeros(n * 3); me.vertices.foreach_get('co', Y); Y = Y.reshape(-1, 3)
c = J['LeftArm']
perto = (np.linalg.norm(X[A[:, 0]] - c, axis=1) < 0.22) & (np.linalg.norm(X[A[:, 1]] - c, axis=1) < 0.22)
E = A[perto]
l0 = np.linalg.norm(X[E[:, 0]] - X[E[:, 1]], axis=1); l1 = np.linalg.norm(Y[E[:, 0]] - Y[E[:, 1]], axis=1)
r = l1 / np.maximum(l0, 1e-9)
print('[o] arestas perto do ombro: %d; esticamento: p50 %.2f p90 %.2f p99 %.2f max %.2f; encolhimento min %.3f p1 %.2f' % (len(E), np.median(r), np.percentile(r, 90), np.percentile(r, 99), r.max(), r.min(), np.percentile(r, 1)))
def pesos(i):
    return {nomes[k]: round(float(W[i, k]), 2) for k in np.argsort(-W[i])[:5] if W[i, k] > 0.02}
for e in np.argsort(-r)[:14]:
    a, b = E[e]
    print('[o] x%.1f (%.1f mm -> %.1f mm) %s %s\n      a %s\n      b %s' % (r[e], l0[e] * 1000, l1[e] * 1000, np.round(X[a], 3), np.round(X[b], 3), pesos(a), pesos(b)))
# quanto cada osso do ombro se moveu
for nm in ('LeftShoulder', 'LeftShoulderHalf', 'LeftArm', 'LeftArmTwist0', 'LeftArmTwist1', 'LeftArmTwist2'):
    pb = arm.pose.bones[nm]; rest = arm.data.bones[nm].matrix_local
    d = (pb.matrix @ rest.inverted()).to_quaternion()
    print('[o] %-18s girou %.1f graus em torno de %s' % (nm, np.degrees(d.angle), np.round(np.array(d.axis), 2)))
