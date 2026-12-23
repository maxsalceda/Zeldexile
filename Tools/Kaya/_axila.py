import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k52.blend')
O = bpy.data.objects
arm = O['Kaya']; corpo = O['corpo']
rig = json.load(open(os.path.join(OUT, 'k52_rig.json')))
J = {k: np.array(v) for k, v in rig['juntas'].items()}
X, F, UV = le(corpo); n = len(X)
print('[ax] LeftArm', np.round(J['LeftArm'], 3), 'LeftForeArm', np.round(J['LeftForeArm'], 3), 'LeftShoulder', np.round(J['LeftShoulder'], 3))
# seções horizontais: quantos contornos separados entre o tronco e o braço
T = X[F]
for z in (1.30, 1.28, 1.26, 1.24, 1.22, 1.20, 1.18, 1.15):
    corta = (T[:, :, 2].min(1) < z) & (T[:, :, 2].max(1) > z) & (T[:, :, 0].min(1) > 0.0)
    fs = np.nonzero(corta)[0]
    # componentes entre as faces cortadas (por vértice compartilhado)
    pai = {}
    def acha(a):
        while pai.setdefault(a, a) != a:
            pai[a] = pai[pai[a]]; a = pai[a]
        return a
    for f in fs:
        a, b, c = F[f]
        pai[acha(int(a))] = acha(int(b)); pai[acha(int(b))] = acha(int(c))
    grupos = {}
    for f in fs:
        grupos.setdefault(acha(int(F[f][0])), []).append(f)
    desc = []
    for g in grupos.values():
        xs = T[g][:, :, 0]
        desc.append('x %.3f..%.3f (%d faces)' % (xs.min(), xs.max(), len(g)))
    print('[ax] z %.2f: %d contornos: %s' % (z, len(grupos), ' | '.join(sorted(desc))))
foto('ax-frente', (0.35, -0.9, 1.15), (0.16, 0, 1.25), 0.32, res=(1100, 1100), modo='forma', so=[corpo])
foto('ax-baixo', (0.25, -0.5, 0.75), (0.16, 0.03, 1.25), 0.32, res=(1100, 1100), modo='forma', so=[corpo])
foto('ax-costas', (0.35, 0.9, 1.15), (0.16, 0.03, 1.25), 0.32, res=(1100, 1100), modo='forma', so=[corpo])
