"""Compara duas origens de pesos para o corpo: os do Meshy e os calculados pelo Blender (calor dos ossos)."""
import bpy, os, sys, json, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
from kaya_poses import *
abre('k50.blend')
O = bpy.data.objects
corpo = O['corpo']
D = json.load(open(os.path.join(OUT, 'k50_juntas.json')))
J = {k: np.array(v) for k, v in D['juntas'].items()}; PAI = D['pais']
aponta = {'Hips': 'Spine', 'Spine2': 'Neck', 'Head': 'HeadTop_End'}
for lado in ('Left', 'Right'):
    aponta[lado + 'Hand'] = lado + 'HandMiddle1'; aponta[lado + 'ToeBase'] = lado + 'Toe_End'; aponta[lado + 'Foot'] = lado + 'ToeBase'
    aponta[lado + 'Shoulder'] = lado + 'Arm'
arm = monta_armadura('arm_teste', J, PAI, aponta)
# pontas sem peso
for b in arm.data.bones:
    if b.name.endswith('4') or b.name.endswith('_End') or (('Toe' in b.name) and b.name.endswith('3')):
        b.use_deform = False

def copia(nome):
    o = corpo.copy(); o.data = corpo.data.copy(); o.name = nome
    bpy.context.scene.collection.objects.link(o)
    return o

Wm, nomes = matriz_pesos(corpo)
a = copia('teste_calor')
for g in list(a.vertex_groups): a.vertex_groups.remove(g)
t0 = time.time()
prende(a, arm, automatico=True)
Wc, nc = matriz_pesos(a)
print('[teste] calor dos ossos: %.1f s; grupos %d; vértices sem peso %d' % (time.time() - t0, len(nc), int((Wc.sum(1) < 0.5).sum())))
np.savez_compressed(os.path.join(OUT, 'k51_calor.npz'), W=Wc, nomes=np.array(nc))
b = copia('teste_meshy')
troca = {'Spine02': 'Spine', 'Spine01': 'Spine1', 'Spine': 'Spine2', 'neck': 'Neck', 'head_end': 'Head', 'headfront': 'Head'}
novos = sorted({troca.get(nm, nm) for nm in nomes if not nm.startswith('k_')})
W2 = np.zeros((len(Wm), len(novos)), np.float32)
for i, nm in enumerate(nomes):
    if nm.startswith('k_'): continue
    W2[:, novos.index(troca.get(nm, nm))] += Wm[:, i]
poe_pesos(b, W2, novos)
prende(b, arm)
salva('k51_teste.blend')
ps = ('T', 'alto', 'frente', 'cotovelo', 'sentado', 'agachado', 'aberto', 'curvado', 'torcido')
fotos_de_pose(arm, [a], 'pc', ps)
fotos_de_pose(arm, [b], 'pm', ps)
print('[teste] pronto')
