"""Anahí: caminhos próprios sobre as funções do pipeline do Kaya. Nada daqui grava na pasta do Kaya."""
import os, sys, json
RAIZ = 'D:/19 - Zeldexile'
sys.path.insert(0, RAIZ + '/Tools/Kaya')
sys.path.insert(0, RAIZ + '/Tools/Anahi')
import kaya_util as U
ART = RAIZ + '/Art/Anahi'
MESHY = ART + '/meshy'
OUT = RAIZ + '/Builds/anahi'
KAYA = OUT + '/seguranca-kaya/builds'          # cópia congelada do Kaya: a fonte da topologia, da UV e dos pesos
for nome in ('OUT', 'ART'):
    if hasattr(U, nome): setattr(U, nome, dict(OUT=OUT, ART=ART)[nome])
os.makedirs(OUT, exist_ok=True)

# o busto do Meshy (rosto.glb) no espaço dela: p = ROSTO_S * x + ROSTO_T
import numpy as np
ROSTO_S = .198; ROSTO_T = np.array([0., -.0226, 1.4798])
def busto():
    """vértices (já no espaço dela), triângulos e objeto do busto do Meshy"""
    import bpy
    antes = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=MESHY + '/rosto.glb')
    o = [o for o in bpy.data.objects if o not in antes and o.type == 'MESH'][0]
    X = np.array([o.matrix_world @ v.co for v in o.data.vertices]) * ROSTO_S + ROSTO_T
    return X, U.tris(o)[0], o
