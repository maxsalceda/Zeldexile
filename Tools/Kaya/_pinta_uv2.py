import bpy, sys, bmesh, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k53.blend')
o = bpy.data.objects['Kaya_Calca']
bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
bvh = BVHTree.FromBMesh(bm)
uv = bm.loops.layers.uv.active
cam = Vector((0, -3, 0.9)); d = (Vector((0, 0, 0.88)) - cam).normalized()
right = Vector((1, 0, 0)); up = d.cross(right).normalized()
if up.z < 0: up = -up
px = 1.9 / 2600
for (X, Y) in [(1100 + 985 - 650, 1250 + 636), (1100 + 960 - 650, 1250 + 628), (1100 + 1010 - 650, 1250 + 628), (1100 + 940 - 650, 1250 + 716)]:
    org = cam + right * ((X - 1300) * px) + up * ((1300 - Y) * px)
    h = bvh.ray_cast(org, d)
    if h[0] is None: print('PUV nada', X, Y); continue
    f = bm.faces[h[2]]
    w = poly_3d_calc([v.co for v in f.verts], h[0])
    u = sum((l[uv].uv * wi for l, wi in zip(f.loops, w)), Vector((0, 0)))
    print('PUV', X, Y, 'ponto', tuple(round(c, 4) for c in h[0]), 'texel', round(u.x * 4096, 1), round((1 - u.y) * 4096, 1), 'face', f.index,
          [tuple(round(c * 4096, 1) for c in (l[uv].uv.x, 1 - l[uv].uv.y)) for l in f.loops])
