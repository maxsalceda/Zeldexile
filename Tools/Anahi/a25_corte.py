"""a25: corta o corpo no plano da gola (a cabeça nova encosta ali) e alisa a volta do corte. Sai Builds/anahi/a25.blend."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, bpy, bmesh
import numpy as np
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a20.blend'); o = bpy.data.objects['Anahi_Corpo']
bm = bmesh.new(); bm.from_mesh(o.data); zc = 1.357 + .045 * .29 + .010; assert max(abs(a - b) for l, m in zip(o.matrix_world, __import__('mathutils').Matrix()) for a, b in zip(l, m)) < 1e-6
bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, zc), plane_no=Vector((0, -.29, 1)).normalized(), clear_outer=True, dist=2e-4)
bmesh.ops.triangulate(bm, faces=bm.faces[:])
gola = lambda p: p.z - (1.357 + (p.y + .045) * .29)
borda = {v for e in bm.edges if e.is_boundary for v in e.verts if abs(gola(v.co) - .010) < 4e-4 and abs(v.co.x) < .12}
zona = [v for v in bm.verts if -.034 < gola(v.co) and abs(v.co.x) < .115 and -.09 < v.co.y < .12]
for it in range(40):
    novo = {}
    for v in zona:
        f = min(1., (gola(v.co) + .034) / .014) * .5
        viz = [e.other_vert(v) for e in v.link_edges]; viz = [w for w in viz if w in borda] if v in borda else viz
        m = Vector(); [m.__iadd__(w.co) for w in viz]; m /= len(viz); novo[v] = v.co + (m - v.co) * f
    for v, p in novo.items(): v.co = p
for v in borda: v.co.z += .010 - gola(v.co)
bm.to_mesh(o.data); bm.free(); print('[a25] anel com %d vértices, corpo com %d' % (len(borda), len(o.data.vertices)))
bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a25.blend', compress=True)
