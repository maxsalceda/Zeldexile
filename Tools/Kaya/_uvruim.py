import bpy, bmesh, numpy as np
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k53.blend')
for o in bpy.data.objects:
    if o.type != 'MESH': continue
    me = o.data
    n = len(me.loops)
    co = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    lv = np.zeros(n, dtype=np.int64); me.loops.foreach_get('vertex_index', lv)
    uv = np.zeros(n * 2); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
    ls = np.zeros(len(me.polygons), dtype=np.int64); me.polygons.foreach_get('loop_start', ls)
    lt = np.zeros(len(me.polygons), dtype=np.int64); me.polygons.foreach_get('loop_total', lt)
    assert (lt == 3).all()
    mi = np.zeros(len(me.polygons), dtype=np.int64); me.polygons.foreach_get('material_index', mi)
    P = co[lv].reshape(-1, 3, 3); U = uv.reshape(-1, 3, 2)
    e3 = np.linalg.norm(P - np.roll(P, -1, axis=1), axis=2); eu = np.linalg.norm(U - np.roll(U, -1, axis=1), axis=2)
    r = eu / np.maximum(e3, 1e-9)
    for m in range(len(me.materials)):
        s = mi == m
        med = np.median(r[s])
        pior = r[s].max(axis=1) / med
        idx = np.nonzero(s)[0]
        ruins = idx[pior > 3.0]
        print('UVR', o.name, me.materials[m].name, 'faces', int(s.sum()), 'densidade mediana (uv/m)', round(float(med), 3), 'faces com aresta >3x', len(ruins), '>6x', int((pior > 6).sum()), '>12x', int((pior > 12).sum()))
        cent = P[ruins].mean(axis=1)
        for i in np.argsort(-pior[pior > 3.0])[:6]:
            f = ruins[i] if False else idx[pior > 3.0][i]
            print('UVR      face', int(f), 'x', round(float((r[f].max() / med)), 1), 'centro', np.round(P[f].mean(axis=0), 3), 'lado 3d max (mm)', round(float(e3[f].max() * 1000), 2))
