import bpy, os, sys, json
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k52.blend')
corpo = bpy.data.objects['corpo']
rig = json.load(open(os.path.join(OUT, 'k52_rig.json')))
J = {k: np.array(v) for k, v in rig['juntas'].items()}
X, F, UV = le(corpo)
bvh = BVHTree.FromPolygons([Vector(p) for p in X], [tuple(int(i) for i in f) for f in F])
a = J['LeftArm']; print('[m] LeftArm', np.round(a, 3), 'LeftShoulder', np.round(J['LeftShoulder'], 3), 'Neck', np.round(J['Neck'], 3), 'Spine2', np.round(J['Spine2'], 3), 'ForeArm', np.round(J['LeftForeArm'], 3))
for x in (0.06, 0.08, 0.10, 0.12, 0.134, 0.146, 0.16, 0.175, 0.19, 0.20):
    alt = []
    for y in (a[1] - 0.03, a[1], a[1] + 0.03):
        h = bvh.ray_cast(Vector((x, y, 2.0)), Vector((0, 0, -1)))
        alt.append(h[0].z if h[0] is not None else float('nan'))
    print('[m] x %.3f: topo da pele em z %s' % (x, np.round(alt, 3).tolist()))
for z in (1.42, 1.40, 1.38, 1.36, 1.341, 1.32, 1.30, 1.28):
    h = bvh.ray_cast(Vector((1.0, a[1], z)), Vector((-1, 0, 0)))
    hf = bvh.ray_cast(Vector((a[0], -1.0, z)), Vector((0, 1, 0))); hb = bvh.ray_cast(Vector((a[0], 1.0, z)), Vector((0, -1, 0)))
    print('[m] z %.3f: lado de fora em x %.3f; na frente y %.3f, atrás y %.3f' % (z, h[0].x if h[0] else float('nan'), hf[0].y if hf[0] else float('nan'), hb[0].y if hb[0] else float('nan')))
