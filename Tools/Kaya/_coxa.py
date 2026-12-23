import bpy, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import foto
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k52.blend')
foto('coxa-1', (0.55, -0.75, 0.75), (0.14, -0.08, 0.678), 0.22, res=(900, 900), modo='cor')
foto('coxa-2', (0.14, -1.0, 0.70), (0.14, -0.08, 0.678), 0.22, res=(900, 900), modo='cor')
