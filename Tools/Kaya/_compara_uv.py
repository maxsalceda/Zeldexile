import bpy, sys
sys.path.insert(0, r'D:\19 - Zeldexile\Tools\Kaya')
from kaya_util import *
qual = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\%s.blend' % qual)
O = bpy.data.objects
def acha(*nomes):
    for n in nomes:
        if n in O: return O[n]
corpo = acha('Kaya_Corpo', 'corpo'); roupas = [acha('Kaya_Camisa', 'Camisa'), acha('Kaya_Calca', 'Calca'), acha('Kaya_Cabelo', 'Cabelo')]
for nome, de in (('frente', (0, -3, 0.9)), ('costas', (0, 3, 0.9)), ('esq', (3, 0, 0.9)), ('dir', (-3, 0, 0.9))):
    foto('_cu_%s_corpo_%s' % (qual, nome), de, (0, 0, 0.88), 1.9, res=(2600, 2600), modo='cor', so=[corpo])
    foto('_cu_%s_roupa_%s' % (qual, nome), de, (0, 0, 0.88), 1.9, res=(2600, 2600), modo='cor', so=roupas)
