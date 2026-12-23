import bpy, sys, os
sys.path.insert(0, r'D:\19 - Zeldexile\Tools\Kaya')
from kaya_util import *
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k53.blend')
JOGO = r'D:\19 - Zeldexile\Zeldexile\Assets\Zeldexile\Resources\Models\Skinned'
for im in bpy.data.images:
    nome = os.path.basename(im.filepath)
    if nome.startswith('kaya_') and os.path.exists(os.path.join(JOGO, nome)):
        im.filepath = os.path.join(JOGO, nome); im.reload(); print('TEX', nome)
O = bpy.data.objects
roupas = [O['Kaya_Camisa'], O['Kaya_Calca'], O['Kaya_Cabelo']]
for nome, de in (('frente', (0, -3, 0.9)), ('costas', (0, 3, 0.9)), ('esq', (3, 0, 0.9)), ('dir', (-3, 0, 0.9))):
    foto('_cu_k54_corpo_%s' % nome, de, (0, 0, 0.88), 1.9, res=(2600, 2600), modo='cor', so=[O['Kaya_Corpo']])
    foto('_cu_k54_roupa_%s' % nome, de, (0, 0, 0.88), 1.9, res=(2600, 2600), modo='cor', so=roupas)
