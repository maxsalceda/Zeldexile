import bpy, sys
sys.path.insert(0, r'D:\19 - Zeldexile\Tools\Kaya')
from kaya_util import *
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k53.blend')
O = bpy.data.objects
so = [O['Kaya_Camisa'], O['Kaya_Calca']]
for cul in (False, True):
    s = 'c' if cul else 'n'
    foto('_pt_frente_' + s, (0, -3, 1.0), (0, 0, 0.92), 1.35, res=(2400, 2400), modo='cor', so=so, culling=cul)
    foto('_pt_costas_' + s, (0, 3, 1.0), (0, 0, 0.92), 1.35, res=(2400, 2400), modo='cor', so=so, culling=cul)
