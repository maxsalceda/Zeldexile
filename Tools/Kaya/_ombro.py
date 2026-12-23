import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
from kaya_poses import *
abre('k52.blend')
O = bpy.data.objects
arm = O['Kaya']; corpo = O['corpo']
a = argumentos(); nome = a[0] if a else 'x'
def perto(tag):
    foto('omb-%s-%s-f' % (nome, tag), (0.55, -1.0, 1.55), (0.17, 0, 1.38), 0.5, res=(1100, 1100), modo='forma', so=[corpo])
    foto('omb-%s-%s-c' % (nome, tag), (0.55, 1.0, 1.55), (0.17, 0, 1.38), 0.5, res=(1100, 1100), modo='forma', so=[corpo])
for tag, ang in (('45', (1, 0, 0.9)), ('alto', None)):
    solta_pose(arm)
    if ang is None:
        pose(arm, 'alto')
    else:
        for lado, s in (('Left', 1), ('Right', -1)):
            dobra_osso(arm, lado + 'Shoulder', (0, 0, 1), 10)
            aponta_osso(arm, lado + 'Arm', (s * ang[0], ang[1], ang[2]))
        KR.resolve(arm)
    perto(tag)
print('[omb] pronto')
