import bpy, sys, bmesh, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k53.blend')
o = bpy.data.objects['Kaya_Calca']
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.faces.ensure_lookup_table()
bvh = BVHTree.FromBMesh(bm)
uv = bm.loops.layers.uv.active
cam = Vector((0, -3, 1.0)); d = (Vector((0, 0, 0.92)) - cam).normalized()
right = Vector((1, 0, 0)); up = right.cross(d).normalized() * -1
if up.z < 0: up = -up
px = 1.35 / 2400
for (X, Y) in ((1427, 1728), (1425, 1395)):
    org = cam + right * ((X - 1200) * px) + up * ((1200 - Y) * px)
    h = bvh.ray_cast(org, d)
    if h[0] is None: print('PUV nada', X, Y); continue
    f = bm.faces[h[2]]
    from mathutils.interpolate import poly_3d_calc
    w = poly_3d_calc([v.co for v in f.verts], h[0])
    u = sum((l[uv].uv * wi for l, wi in zip(f.loops, w)), Vector((0, 0)))
    print('PUV', X, Y, 'ponto', tuple(round(c, 4) for c in h[0]), 'uv', tuple(round(c, 5) for c in u), 'texel', round(u.x * 4096, 1), round((1 - u.y) * 4096, 1),
          'uvs da face', [tuple(round(c * 4096, 1) for c in (l[uv].uv.x, 1 - l[uv].uv.y)) for l in f.loops])
