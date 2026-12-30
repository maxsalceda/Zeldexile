"""Só da Chiquinha (modelo do Meshy de 30/12/2026): os joelhos vieram 14 cm à frente da perna, enganados pela saia. Voltam para 3 cm à frente da linha entre o quadril e o
tornozelo: com o joelho em linha reta (tentado antes), o Unity não sabe para que lado a perna dobra, e a canela girava até 38 graus num quadro."""
import bpy
import numpy as np


def malha(o, ro, px):
    P = np.array([v.co[:] for v in o.data.vertices]); bpy.context.view_layer.objects.active = ro; bpy.ops.object.mode_set(mode='EDIT'); eb = ro.data.edit_bones
    for l, s in (('Left', 1), ('Right', -1)):
        def meio(z, d=.012): q = P[(np.abs(P[:, 2] - z) < d) & (P[:, 0] * s > .01) & (np.abs(P[:, 0]) < .2)]; return (q.min(0) + q.max(0)) / 2
        q = eb[l + 'UpLeg']; c = eb[l + 'Leg']; p = eb[l + 'Foot']; t = meio(.115); canela = meio(.20); k_ = (q.head.z - .500) / (q.head.z - .115); jo = np.array([q.head.x + (t[0] - q.head.x) * k_, q.head.y + (t[1] - q.head.y) * k_ - .030, .500]); eixo = {b.name: b.z_axis.copy() for b in (q, c)}
        for b in (q, c, p): b.use_connect = False
        q.tail = jo; c.head = jo; c.tail = (t[0], t[1], .115); p.head = c.tail
        for b in (q, c): b.align_roll(eixo[b.name])
        print('[rep] chiquinha', l, 'joelho', jo.round(3), 'tornozelo', t.round(3))
    bpy.ops.object.mode_set(mode='OBJECT'); bpy.context.view_layer.objects.active = o
    for s, raiz, ponta in ((1, (.4826, .826), (.5096, .7650)), (-1, (-.4808, .827), (-.5120, .7640))): separa(o, s, np.array(raiz), np.array(ponta))


def separa(o, s, raiz, ponta):
    """O dedo médio e o anelar vieram colados: corta pelo vinco entre eles (medido na malha, estação a estação) e fecha cada lado."""
    import bmesh
    from mathutils import Vector
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); e = ponta - raiz; L = np.linalg.norm(e); e /= L; n = np.array((-e[1], e[0])); q = P[:, [0, 2]] - raiz; u, w = q @ e, q @ n; vinco = []
    for c in np.linspace(.35 * L, .9 * L, 7):        # o vinco é onde a mão é mais fina
        k = (np.abs(u - c) < .006) & (np.abs(w) < .010); b = np.linspace(-.005, .005, 11); g = [np.ptp(P[k & (np.abs(w - x) < .0014), 1]) if (k & (np.abs(w - x) < .0014)).sum() > 3 else 1. for x in b]; vinco.append((c, b[int(np.argmin(g))]))
    a, b0 = np.polyfit(*np.array(vinco).T, 1); a = float(np.clip(a, -.08, .08)); meio = float(np.median([y - a * x for x, y in vinco])); fino = .00045
    d2 = e + n * a; d2 /= np.linalg.norm(d2); n2 = np.array((-d2[1], d2[0])); p0 = raiz + n * meio; co = Vector((p0[0], 0, p0[1])); no = Vector((n2[0], 0, n2[1])); dr = Vector((d2[0], 0, d2[1]))
    bm = bmesh.new(); bm.from_mesh(me); uvl = bm.loops.layers.uv.active; dentro = lambda c: 0 < (c - co).dot(dr) < L * 1.4 and abs((c - co).dot(no)) < .012 and c.x * s > .4
    def corta(p, m):
        fs = [f for f in bm.faces if dentro(f.calc_center_median())]; bmesh.ops.bisect_plane(bm, geom=fs + list({x for f in fs for x in f.edges}) + list({x for f in fs for x in f.verts}), dist=1e-6, plane_co=p, plane_no=m)
    for x in (-fino, fino): corta(co + no * x, no)
    corta(co, dr); fora = [f for f in bm.faces if dentro(f.calc_center_median()) and abs((f.calc_center_median() - co).dot(no)) < fino * .98]; bmesh.ops.delete(bm, geom=fora, context='FACES')
    borda = [x for x in bm.edges if x.is_boundary and all(dentro(v.co + dr * .0005) for v in x.verts)]; novas = []; cantos = []
    for sinal in (-1, 1):        # cada lado é uma curva aberta na raiz: uma aresta a fecha
        r = [x for x in borda if all(abs((v.co - co).dot(no) * sinal - fino) < 1e-4 for v in x.verts)]; conta = {}
        for x in r:
            for v in x.verts: conta[v] = conta.get(v, 0) + 1
        pt = [v for v, k in conta.items() if k == 1]; print('[rep] chiquinha lado', sinal, 'arestas', len(r), 'pontas', len(pt))
        if len(pt) != 2: raise RuntimeError('o corte dos dedos não fecha')
        pt.sort(key=lambda v: v.co.y); cantos.append(pt); r.append(bm.edges.get(pt) or bm.edges.new(pt)); g = bmesh.ops.triangle_fill(bm, use_beauty=True, edges=r, normal=no * -sinal); novas += [f for f in g['geom'] if isinstance(f, bmesh.types.BMFace)]
    (a0, a1), (b0_, b1) = cantos; novas.append(bm.faces.new((a0, a1, b1, b0_))); bmesh.ops.recalc_face_normals(bm, faces=novas)
    for f in novas:
        if len(f.verts) == 3 and f.normal.dot(no) * (1 if (f.calc_center_median() - co).dot(no) < 0 else -1) < 0: f.normal_flip()
        if len(f.verts) == 4 and f.normal.dot(dr) < 0: f.normal_flip()
    for f in novas:        # a pintura vem da pele ao lado
        f.smooth = True; viz = [l for l in f.verts[0].link_loops if l.face not in novas]
        for l in f.loops:
            k = [x for x in l.vert.link_loops if x.face not in novas]; l[uvl].uv = (k or viz)[0][uvl].uv if (k or viz) else l[uvl].uv
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); resto = sum(x.is_boundary for x in bm.edges if dentro(x.verts[0].co)); bm.to_mesh(me); bm.free(); me.update(); print('[rep] chiquinha dedos', s, 'vinco mm', [round(1000 * y, 1) for _, y in vinco], 'faces fora', len(fora), 'novas', len(novas), 'bordas abertas', resto)

