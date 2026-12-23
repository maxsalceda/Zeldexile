"""Fotos do Kaya em poses de teste, com os ossos extras resolvidos como o jogo resolve.

  blender -b --factory-startup -P Tools/Kaya/k52_poses.py [-- pose1,pose2]
"""
import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
from kaya_poses import *
SUF = os.environ.get('K52S', '')
abre('k52%s.blend' % SUF)
O = bpy.data.objects
arm = O['Kaya']; corpo = O['corpo']
pecas = [O[nm] for nm in ('Cabelo', 'Camisa', 'Calca', 'Alpercatas')]
rig = json.load(open(os.path.join(OUT, 'k52%s_rig.json' % SUF)))
J = {k: np.array(v) for k, v in rig['juntas'].items()}; zq = rig['z_queixo']
quais = POSES
a = argumentos()
if a:
    quais = tuple(a[0].split(','))
PERTO = {
    'punho': [('mao', lambda: (J['LeftHand'] + np.array([0.5, -0.7, 0.2]), None, 0.34))],
    'cotovelo': [('braco', lambda: (np.array([0.9, -0.9, 1.25]), np.array([0.2, -0.1, 1.2]), 0.7))],
    'careta': [('rosto', lambda: (np.array([0.25, -1.0, zq + 0.09]), np.array([0, 0, zq + 0.09]), 0.36))],
    'cenho': [('rosto', lambda: (np.array([0.25, -1.0, zq + 0.09]), np.array([0, 0, zq + 0.09]), 0.36))],
    'dedos-do-pe': [('pe', lambda: (np.array([0.9, -0.6, 0.25]), np.array([0.09, -0.08, 0.08]), 0.42))],
    'ponta-do-pe': [('pe', lambda: (np.array([0.9, -0.6, 0.25]), np.array([0.09, -0.08, 0.08]), 0.42))],
    'torcido': [('braco', lambda: (np.array([0.5, -1.0, 1.5]), np.array([0.4, 0, 1.36]), 0.8))],
    'alto': [('ombro', lambda: (np.array([0.5, -1.0, 1.5]), np.array([0.12, 0, 1.4]), 0.7)), ('ombro-costas', lambda: (np.array([0.5, 1.0, 1.5]), np.array([0.12, 0, 1.4]), 0.7))],
    'sentado': [('quadril', lambda: (np.array([1.0, -0.6, 1.0]), np.array([0.05, -0.2, 0.85]), 0.9))],
    'agachado': [('joelho', lambda: (np.array([1.0, -0.6, 0.6]), np.array([0.1, -0.2, 0.5]), 0.9))],
}
X0, F0, _ = le(corpo); A0 = arestas_np(F0, len(X0)); W0, n0 = matriz_pesos(corpo)
for p in quais:
    pose(arm, p)
    e = esticamento(arm, corpo, X0, A0, n0, W0, 3)
    print('[p52] %-12s esticamento p99 %.2f máximo %.1f; arestas acima de 3x: %d; menor %.2f | %s' % (p, e[0], e[1], e[2], e[3], '; '.join(e[4])))
    voltas('p52%s-%s' % (SUF, p), [corpo], modo='forma', vistas=VISTAS[p], res=(700, 1100), altura=2.0, centro=(0, 0, 0.95))
    voltas('p52v%s-%s' % (SUF, p), [corpo] + pecas, modo='cor', vistas=VISTAS[p][:1], res=(700, 1100), altura=2.0, centro=(0, 0, 0.95))
    for nome, f in PERTO.get(p, ()):
        de, alvo, larg = f()
        if alvo is None:
            mm = arm.matrix_world @ arm.pose.bones['LeftHandMiddle1'].head
            alvo = np.array(mm); de = alvo + np.array([0.5, -0.8, 0.3])
        foto('p52%s-%s-%s' % (SUF, p, nome), tuple(de), tuple(alvo), larg, res=(900, 900), modo='forma', so=[corpo])
        foto('p52v%s-%s-%s' % (SUF, p, nome), tuple(de), tuple(alvo), larg, res=(900, 900), modo='cor', so=[corpo] + pecas)
solta_pose(arm)
print('[p52] pronto')
