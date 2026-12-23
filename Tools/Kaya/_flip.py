import bpy, bmesh, numpy as np
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k53.blend')
for o in bpy.data.objects:
    if o.type != 'MESH': continue
    bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); bm.normal_update()
    ruins = []; naom = 0; borda = 0
    for e in bm.edges:
        n = len(e.link_faces)
        if n == 1: borda += 1
        elif n > 2: naom += 1
    for f in bm.faces:
        viz = []
        for e in f.edges:
            for g in e.link_faces:
                if g is not f: viz.append(g)
        if not viz: continue
        # vizinha virada: a aresta comum corre no mesmo sentido nas duas faces
        vir = 0
        for e in f.edges:
            for g in e.link_faces:
                if g is f: continue
                lf = [l for l in f.loops if l.edge == e][0]; lg = [l for l in g.loops if l.edge == e][0]
                if lf.vert == lg.vert: vir += 1
        m = sum((g.normal for g in viz), f.normal * 0)
        if m.length > 1e-9 and f.normal.dot(m.normalized()) < -0.2 or vir >= 2:
            ruins.append((f.index, f.calc_area(), tuple(round(c, 3) for c in f.calc_center_median()), vir))
    print('FLIP', o.name, 'faces', len(bm.faces), 'bordas', borda, 'nao-variedade', naom, 'suspeitas', len(ruins))
    for r in sorted(ruins, key=lambda r: -r[1])[:14]: print('FLIP    ', r)
    bm.free()
