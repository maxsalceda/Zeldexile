"""Uma coleção de pedras do Meshy -> pedras leves do jogo.  blender -b -P ped_faz.py -- <conjunto> <pasta de trabalho>
Separa cada pedra, tira capim e arbusto, refaz a malha com poucos triângulos e assa na pintura nova o que o original tem de bom:
tom e rachaduras, onde há musgo (ou neve, que aqui no vale vira musgo), relevo e sombra das fendas. Grava <pasta>/<pedra>.npz."""
import bpy, sys, os, time, numpy as np, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import ped_voxel as vx
from ped_lista import CONJUNTOS
R = 'D:/19 - Zeldexile'; nome, SAI = sys.argv[sys.argv.index('--') + 1:][:2]; so = sys.argv[sys.argv.index('--') + 3:]; c = CONJUNTOS[nome]; T = time.time()
bpy.ops.wm.read_factory_settings(use_empty=True); arq = f'{R}/Art/Pedras/{c["arquivo"]}'
bpy.ops.import_scene.gltf(filepath=arq) if arq.endswith('.glb') else bpy.ops.wm.usd_import(filepath=arq)
o = [o for o in bpy.data.objects if o.type == 'MESH'][0]; m = o.data; m.calc_loop_triangles(); mat = m.materials[0]
def le(col, attr, n, t): a = np.empty(len(col) * n, t); col.foreach_get(attr, a); return a.reshape(-1, n) if n > 1 else a
M = np.array(o.matrix_world); V = le(m.vertices, 'co', 3, np.float32) @ M[:3, :3].T + M[:3, 3]; F = le(m.loop_triangles, 'vertices', 3, np.int32); L = le(m.loop_triangles, 'loops', 3, np.int32)
U = le(m.uv_layers[0].data, 'uv', 2, np.float32)[L]
canal = m.uv_layers[0].name; bpy.data.objects.remove(o)
s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.samples = 1; s.cycles.use_denoising = False
nt = mat.node_tree; bsdf = [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'][0]; saida = [n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'][0]; cor = bsdf.inputs['Base Color'].links[0].from_socket
emi = nt.nodes.new('ShaderNodeEmission'); nt.links.new(cor, emi.inputs['Color'])

def malha(nome, P, Q, uv=None):
    me = bpy.data.meshes.new(nome); me.from_pydata(P.tolist(), [], Q.tolist()) if len(P) < 60000 else None
    if len(P) >= 60000:
        me.vertices.add(len(P)); me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.loops.add(Q.size); me.loops.foreach_set('vertex_index', Q.astype(np.int32).ravel())
        me.polygons.add(len(Q)); k = Q.shape[1]; me.polygons.foreach_set('loop_start', np.arange(len(Q)) * k); me.polygons.foreach_set('loop_total', np.full(len(Q), k)); me.update(calc_edges=True)
    if uv is not None: me.uv_layers.new(name=canal).data.foreach_set('uv', uv.astype(np.float32).ravel())
    me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool)); ob = bpy.data.objects.new(nome, me); s.collection.objects.link(ob); return ob
def ativa(ob):
    for x in bpy.data.objects: x.select_set(False)
    ob.select_set(True); bpy.context.view_layer.objects.active = ob
def aplica(ob, tipo, **k):
    ativa(ob); d = ob.modifiers.new('m', tipo)
    for a, b in k.items(): setattr(d, a, b)
    bpy.ops.object.modifier_apply(modifier='m')
def encosta(ob, alvo, longe):
    """Cola a pele na pedra original; onde ela não tem superfície por perto (o fundo aberto), fica como está."""
    A = le(ob.data.vertices, 'co', 3, np.float32); aplica(ob, 'SHRINKWRAP', target=alvo, wrap_method='NEAREST_SURFACEPOINT'); D = le(ob.data.vertices, 'co', 3, np.float32)
    g = np.linalg.norm(D - A, axis=1) > longe; D[g] = A[g]; ob.data.vertices.foreach_set('co', D.ravel()); ob.data.update()
def tris(me):
    me.calc_loop_triangles(); f, l = le(me.loop_triangles, 'vertices', 3, np.int32), le(me.loop_triangles, 'loops', 3, np.int32)
    return f, le(me.uv_layers[0].data, 'uv', 2, np.float32)[l]

sai = np.zeros(len(F), bool)
if c.get('capim'):     # o capim seco é mais amarelo que qualquer pedra: sai
    im = [n for n in nt.nodes if n.type == 'TEX_IMAGE' and any(k.to_socket == bsdf.inputs['Base Color'] for k in n.outputs[0].links)][0].image; w, h = im.size
    px = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(px); g = px.reshape(h, w, 4)[..., :3]; u = U.mean(1) % 1; k = g[(u[:, 1] * h).astype(int) % h, (u[:, 0] * w).astype(int) % w]
    erva = (np.minimum(k[:, 0], k[:, 1]) - k[:, 2]) / np.maximum(k.max(1), .02) > c['capim']
    area = np.linalg.norm(np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), axis=1); miuda = area < np.median(area[erva]) * 6     # os tampos da rocha são faces grandes
    sai = miuda & erva; print('[pedra] capim: saem', sai.sum(), 'faces de', len(F))
# 1. As peças do conjunto, na grade grossa.
cheio, lo, q = vx.solido(V, F, c['grade']); rot, r = vx.pecas(cheio, c.get('corte', 2), 60)
meio = V[F].mean(1); cel = ((meio - lo) / q).astype(int); achadas = []
for k in range(1, r + 1):
    z = np.argwhere(rot == k); achadas.append((k, z.min(0) * q + lo, (z.max(0) + 1) * q + lo, len(z)))
if c.get('inteiro'): achadas = [(0, V.min(0), V.max(0), 0)]
usadas = set()
for p in c['pedras']:
    if so and p['nome'] not in so: continue
    x = np.array(p['em']); perto = min(achadas, key=lambda a: np.linalg.norm((a[1] + a[2]) / 2 - x))
    k, a0, b0, n = perto; assert c.get('inteiro') or k not in usadas, (p['nome'], 'peça repetida', k); usadas.add(k)
    if c.get('inteiro'): dono = np.ones(len(F), bool)
    else:
        g = rot == k
        for _ in range(2): g = vx.dil(g) & ((rot == 0) | (rot == k))
        dono = g[cel[:, 0], cel[:, 1], cel[:, 2]]
    dono &= ~sai; Fk, Uk = F[dono], U[dono]     # o capim ajuda a separar as peças e só então sai
    # 2. De perto, numa grade só dela: some o que é fino, fica a rocha.
    i, inv = np.unique(Fk, return_inverse=True); ch, l2, q2 = vx.solido(V[i], inv.reshape(-1, 3), p.get('grade', 120), p.get('tapa', 0))
    ro, nn = vx.pecas(ch, p.get('fino', 3), 80); vol = [(ro == j).sum() for j in range(1, nn + 1)]
    fica = np.isin(ro, [j + 1 for j, w in enumerate(vol) if w > max(vol) * p.get('resto', .03)])
    borda = vx.dil(fica); ce = np.clip(((V[Fk].mean(1) - l2) / q2).astype(int), 0, np.array(ch.shape) - 1); rocha = borda[ce[:, 0], ce[:, 1], ce[:, 2]]
    P, Q = vx.casca(fica, l2, q2)
    i, inv = np.unique(Fk[rocha], return_inverse=True); alto = malha('alto', V[i], inv.reshape(-1, 3), Uk[rocha]); alto.data.materials.append(mat)
    ba = malha('baixo', P, Q); aplica(ba, 'SMOOTH', factor=.5, iterations=5)
    encosta(ba, alto, 2.5 * q2); aplica(ba, 'REMESH', mode='VOXEL', voxel_size=q2 * .9); encosta(ba, alto, 1.2 * q2); aplica(ba, 'SMOOTH', factor=.3, iterations=1)
    aplica(ba, 'TRIANGULATE'); aplica(ba, 'DECIMATE', ratio=min(1, p['tris'] * 1.12 / len(ba.data.polygons)), use_collapse_triangulate=True)
    # 3. No tamanho do jogo: pé no chão, no meio, em metros. A base que o chão esconde sai.
    B = le(ba.data.vertices, 'co', 3, np.float32); chao = np.percentile(B[:, 2], .5); larg = (B.max(0) - B.min(0))[:2].max(); e = p['larg'] / larg; cen = (B.max(0) + B.min(0)) / 2
    for ob in (ba, alto):
        X = le(ob.data.vertices, 'co', 3, np.float32); X = (X - [cen[0], cen[1], chao]) * e
        X[:, 2] *= p.get('alto', 1); ob.data.vertices.foreach_set('co', X.astype(np.float32).ravel()); ob.data.update()
    import bmesh
    bm = bmesh.new(); bm.from_mesh(ba.data); alt = max(v.co.z for v in bm.verts)
    fora = [f for f in bm.faces if f.normal.z < -.6 and max(v.co.z for v in f.verts) < alt * .10]; bmesh.ops.delete(bm, geom=fora, context='FACES'); bm.to_mesh(ba.data); bm.free()
    ba.data.polygons.foreach_set('use_smooth', np.ones(len(ba.data.polygons), bool))
    # A planificação se decide numa cópia alisada: as quinas não picotam a pintura em centenas de ilhas.
    liso = ba.copy(); liso.data = ba.data.copy(); s.collection.objects.link(liso); aplica(liso, 'SMOOTH', factor=.5, iterations=p.get('alisa', 14))
    ativa(liso); liso.data.uv_layers.new(name='uv'); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.012); bpy.ops.object.mode_set(mode='OBJECT')
    ba.data.uv_layers.new(name='uv').data.foreach_set('uv', le(liso.data.uv_layers['uv'].data, 'uv', 2, np.float32).ravel()); bpy.data.objects.remove(liso)
    # 4. Assa o original na pintura nova.
    t = p['tela']; mb = bpy.data.materials.new('b'); mb.use_nodes = True; ba.data.materials.clear(); ba.data.materials.append(mb); no = mb.node_tree.nodes.new('ShaderNodeTexImage'); mb.node_tree.nodes.active = no
    for a in ('visible_shadow', 'visible_diffuse', 'visible_glossy', 'visible_transmission'): setattr(ba, a, False)
    out = {}
    for tipo in ('EMIT', 'NORMAL', 'AO'):
        im = bpy.data.images.new(tipo, t, t, alpha=False, float_buffer=True); im.colorspace_settings.name = 'Non-Color'; no.image = im
        nt.links.new((emi.outputs[0] if tipo == 'EMIT' else bsdf.outputs[0]), saida.inputs['Surface']); s.cycles.samples = 40 if tipo == 'AO' else 1
        if tipo == 'AO': s.world = s.world or bpy.data.worlds.new('w'); s.world.light_settings.distance = p['larg'] * .16
        for x in bpy.data.objects: x.select_set(False)
        alto.select_set(True); ba.select_set(True); bpy.context.view_layer.objects.active = ba
        kw = dict(normal_space='OBJECT') if tipo == 'NORMAL' else {}
        bpy.ops.object.bake(type=tipo, use_selected_to_active=True, cage_extrusion=p['larg'] * .02, max_ray_distance=p['larg'] * .06, margin=max(4, t // 128), use_clear=True, **kw)
        A = np.empty(t * t * 4, np.float32); im.pixels.foreach_get(A); out[tipo] = A.reshape(t, t, 4)[..., :3].astype(np.float16)
    # 5. De longe, bem menos triângulos na mesma pintura.
    f, _ = tris(ba.data)
    lo2 = ba.copy(); lo2.data = ba.data.copy(); s.collection.objects.link(lo2); aplica(lo2, 'DECIMATE', ratio=max(.09, 260 / len(ba.data.polygons)), use_collapse_triangulate=True)
    d = {}
    for y, ob in (('p', ba), ('l', lo2)):
        f, u = tris(ob.data); ob.data.calc_normals_split() if hasattr(ob.data, 'calc_normals_split') else None
        d[y + 'V'], d[y + 'N'], d[y + 'F'], d[y + 'U'] = le(ob.data.vertices, 'co', 3, np.float32), le(ob.data.vertices, 'normal', 3, np.float32), f, u
    B = d['pV']; np.savez(f'{SAI}/{p["nome"]}.npz', **d, **out)
    print('[pedra] %-12s %5d/%4d tri  %.2f x %.2f x %.2f m  peça %d  falta %.3f  %.0f s' % (p['nome'], len(d['pF']), len(d['lF']), *(B.max(0) - B.min(0)), k, (out['NORMAL'].sum(-1) < .02).mean(), time.time() - T), flush=True)
    for ob in (alto, ba, lo2): bpy.data.objects.remove(ob)
