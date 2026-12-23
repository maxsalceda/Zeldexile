"""Apoio do punho: tira do k52.blend a pele das duas mãos (no quadro da mão, em mm) com os pesos que o jogo recebe.

  blender -b --factory-startup -P Tools/Kaya/_punho_malha.py          (grava Builds/kaya/punho/malha.npz)
"""
import json
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *  # noqa: E402,F403

abre('k52.blend')
corpo = bpy.data.objects['corpo']
rig = json.load(open(os.path.join(OUT, 'k52_rig.json')))
X = co(corpo); T, _, _ = tris(corpo); W, nomes = matriz_pesos(corpo)
sai = {}
for lado, l in (('Left', 'E'), ('Right', 'D')):
    Q = np.array(rig['maos'][lado]['quadro']); mm = rig['maos'][lado]['mm']; J = np.array(rig['juntas'][lado + 'Hand'])
    L = (X - J) @ Q / mm
    perto = (np.abs(L[:, 0]) < 130) & (L[:, 1] > -70) & (np.abs(L[:, 2]) < 130) & (L[:, 1] < 230)
    t = T[perto[T].all(1)]
    usa = np.unique(t); novo = -np.ones(len(X), np.int64); novo[usa] = np.arange(len(usa))
    fam = [k for k in range(len(nomes)) if nomes[k].startswith(lado + 'Hand') and len(nomes[k]) > len(lado + 'Hand')]
    fam = [k for k in fam if not nomes[k].endswith('4')]
    w = W[usa][:, fam] / np.maximum(W[usa].sum(1, keepdims=True), 1e-9)
    sai.update({'V_' + l: L[usa], 'T_' + l: novo[t], 'W_' + l: w, 'nomes_' + l: np.array([nomes[k][len(lado) + 4:] for k in fam]), 'usa_' + l: usa})
    juntas = np.array([(np.array(rig['juntas']['%sHand%s%d' % (lado, d, i)]) - J) @ Q / mm for d in ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky') for i in (1, 2, 3, 4)])
    sai['J_' + l] = juntas
    print('[malha] mão %s: %d vértices, %d triângulos, ossos %s' % (l, len(usa), len(t), sai['nomes_' + l].tolist()))
np.savez_compressed(os.path.join(OUT, 'punho', 'malha.npz'), **sai)
