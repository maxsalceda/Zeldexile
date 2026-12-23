import bpy, sys, os, numpy as np
sys.path.insert(0, r'D:\19 - Zeldexile\Tools\Kaya')
import kaya_uv
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k53.blend')
O = bpy.data.objects
P = [('corpo', 'Kaya_Corpo', ['kaya_corpo_cor', 'kaya_rosto_cor']), ('cabelo', 'Kaya_Cabelo', ['kaya_traje_cor']), ('camisa_de_linho', 'Kaya_Camisa', ['kaya_traje_cor']),
     ('calca_de_algodao', 'Kaya_Calca', ['kaya_traje_cor']), ('alpercatas', 'Kaya_Alpercatas', ['kaya_alpercatas_cor'])]
usos = {}
for pid, malha, mats in P:
    for i, nome in enumerate(mats):
        usos[nome + '|' + pid] = kaya_uv.triangulos_uv(O[malha], i if len(mats) > 1 else None)
np.savez_compressed(r'D:\19 - Zeldexile\Builds\kaya\k53_uv.npz', **usos)
print('NPZ', {k: v.shape for k, v in usos.items()})
