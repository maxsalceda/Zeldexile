"""Rig do Flamirubu (flamingo com cara de urubu) a partir do modelo do Meshy (Art/Meshy/flamirubu_fonte).
O modelo vem torto de propósito (cabeça e corpo virados, asas diferentes): os ossos seguem a malha como ela é e
fla_anima.py escreve cada pose em direções do mundo, o que endireita tudo.
O bico, que era uma peça só, é cortado pela linha da boca e ganha céu e assoalho para poder abrir.
A textura ganha a máscara do shader de criatura no alfa (0,5 = penas rosas, que tomam a cor do tier; 1 = íris, que brilha).
Uso: blender -b --factory-startup --python fla_rig.py   -> Builds/flamirubu/flamirubu.blend e _cor.png"""
import math, os
import numpy as np
import bmesh, bpy
from mathutils import Vector

AQUI = os.path.dirname(os.path.abspath(__file__)); RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..'))
FONTE = os.path.join(RAIZ, 'Art', 'Meshy', 'flamirubu_fonte', 'flamirubu.glb'); OUT = os.path.join(RAIZ, 'Builds', 'flamirubu'); os.makedirs(OUT, exist_ok=True)


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def unit(v): return np.asarray(v, float) / max(1e-12, np.linalg.norm(v))


bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=FONTE)
o = [x for x in bpy.data.objects if x.type == 'MESH'][0]
for x in list(bpy.data.objects):
    if x is not o and x.type == 'EMPTY' and o.parent is not x: bpy.data.objects.remove(x)
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM'); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
o.name = o.data.name = 'flamirubu'; me = o.data
if me.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
img = [i for i in bpy.data.images if i.size[0] > 0][0]; W, H = img.size; px = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(px); px = px.reshape(H, W, 4)

# ------------------------------------------------------------------ solda, chão em zero e corte da boca
HF = unit((-.471, -.882, 0)); HL = np.array([.882, -.471, 0]); HC = np.array([-.165, -.40, 1.5])       # frente, lado e centro da cabeça
BOCA = [(.016, 1.4945), (-.05, 1.4765), (-.10, 1.4575), (-.128, 1.439), (-.1425, 1.412), (-.1465, 1.375), (-.1475, 1.30)]


def uz(p): return -(np.asarray(p)[..., :3] - HC) @ HF, np.asarray(p)[..., 2]
def cabeca_v(p): u, z = uz(p); l = (np.asarray(p) - HC) @ HL; return (u < .03) & (z > 1.28) & (np.abs(l) < .13)


bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); z0 = min(v.co.z for v in bm.verts)
for v in bm.verts: v.co.z -= z0
bico = lambda f: all(cabeca_v(np.array(v.co)) for v in f.verts)
for (u1, z1), (u2, z2) in zip(BOCA[:-1], BOCA[1:]):
    p1 = HC * (1, 1, 0) - HF * u1 + (0, 0, z1); d = unit(-HF * (u2 - u1) + np.array([0, 0, z2 - z1])); fs = [f for f in bm.faces if bico(f)]
    # só as faces perto deste trecho da boca
    fs = [f for f in fs if min(uz(np.array(v.co))[0] for v in f.verts) < max(u1, u2) + .004 and max(uz(np.array(v.co))[0] for v in f.verts) > min(u1, u2) - .004 and min(v.co.z for v in f.verts) < max(z1, z2) + .004 and max(v.co.z for v in f.verts) > min(z1, z2) - .004]
    ge = list({x for f in fs for x in list(f.edges) + list(f.verts)}) + fs
    bmesh.ops.bisect_plane(bm, geom=ge, dist=1e-6, plane_co=Vector(p1), plane_no=Vector(np.cross(d, HL)))
bu = np.array([b[0] for b in BOCA]); bz = np.array([b[1] for b in BOCA])


def embaixo(p):
    """Abaixo da linha da boca (e atrás do gancho do bico de cima)."""
    u, z = uz(p)
    if u > BOCA[0][0] or z > BOCA[0][1]: return False
    return bool(z < np.interp(u, bu[:5][::-1], bz[:5][::-1])) and bool(u > np.interp(z, bz[::-1], bu[::-1]) - 1e-5 if z < bz[4] else True)


bm.faces.ensure_lookup_table(); cam = bm.faces.layers.int.new('queixo'); alvo = [f for f in bm.faces if all(cabeca_v(np.array(v.co)) for v in f.verts)]
for f in alvo: f[cam] = 1 if embaixo(np.array(f.calc_center_median())) else 0
corte = [e for e in bm.edges if len(e.link_faces) == 2 and e.link_faces[0][cam] != e.link_faces[1][cam] and max(uz(np.array(v.co))[0] for v in e.verts) <= BOCA[0][0] + 1e-4 and min(abs(uz(np.array(v.co))[1] - np.interp(uz(np.array(v.co))[0], bu[:5][::-1], bz[:5][::-1])) if uz(np.array(v.co))[0] > bu[4] else 0 for v in e.verts) < .006]
print('[fla] arestas da boca', len(corte)); bmesh.ops.split_edges(bm, edges=corte)
bm.edges.index_update(); borda = [e for e in bm.edges if e.is_boundary and all(cabeca_v(np.array(v.co)) for v in e.verts)]; uvb = bm.loops.layers.uv.active; tampa = bm.faces.layers.int.new('tampa')
for lado in (0, 1):
    es = [e for e in borda if e.link_faces[0][cam] == lado]; g = {}
    for e in es:
        for v in e.verts: g[v] = g.get(v, 0) + 1
    pontas = [v for v, c in g.items() if c == 1]; print('[fla] borda', lado, len(es), 'pontas', len(pontas), [tuple(round(x, 3) for x in v.co) for v in pontas[:6]])
    ex = [bm.edges.get(pontas[:2]) or bm.edges.new(pontas[:2])] if len(pontas) == 2 else []
    r = bmesh.ops.triangle_fill(bm, use_beauty=True, edges=es + ex); novas = [x for x in r['geom'] if isinstance(x, bmesh.types.BMFace)]
    for f in novas: f[tampa] = 1; f[cam] = lado
    print('[fla] tampa', lado, len(novas))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
# lugar livre na textura para a cor da boca
usa = np.zeros((128, 128), bool)
for f in bm.faces:
    if f[tampa]: continue
    t = np.array([l[uvb].uv[:] for l in f.loops]); a = np.clip(np.floor(t.min(0) * 128).astype(int) - 0, 0, 127); b = np.clip(np.floor(t.max(0) * 128).astype(int), 0, 127); usa[a[1]:b[1] + 1, a[0]:b[0] + 1] = True
livre = np.argwhere(~usa); print('[fla] blocos livres na textura', len(livre)); ly, lx = livre[len(livre) // 2]; bl = W // 128
px[ly * bl:(ly + 1) * bl, lx * bl:(lx + 1) * bl, :3] = (.36, .075, .10)
for f in bm.faces:
    if f[tampa]:
        for l in f.loops: l[uvb].uv = ((lx + .5) / 128, (ly + .5) / 128)
bm.to_mesh(me); bm.free()
for f in me.polygons: f.use_smooth = True
me.use_auto_smooth = True; me.auto_smooth_angle = math.radians(70)
queixo_f = np.array([d.value for d in me.attributes['queixo'].data]); tampa_f = np.array([d.value for d in me.attributes['tampa'].data]); n = len(me.vertices); Q = np.array([v.co[:] for v in me.vertices]); queixo_v = np.zeros(n, bool)
for f, q in zip(me.polygons, queixo_f):
    if q: queixo_v[list(f.vertices)] = True

# ------------------------------------------------------------------ ossos
def ponta(x, z):
    """O vértice da malha que, visto de frente, é a ponta de pena em (x, z)."""
    return Q[int(np.argmin(np.hypot(Q[:, 0] - x, Q[:, 2] - z)))]


ad = bpy.data.armatures.new('flamirubu_rig'); ro = bpy.data.objects.new('flamirubu_rig', ad); bpy.context.scene.collection.objects.link(ro)
bpy.ops.object.select_all(action='DESELECT'); ro.select_set(True); bpy.context.view_layer.objects.active = ro; bpy.ops.object.mode_set(mode='EDIT'); eb = ad.edit_bones; SEM = {'raiz'}


def osso(nome, h, t, pai): c = eb.new(nome); c.head = Vector(h); c.tail = Vector(t); c.parent = eb[pai] if pai else None; c.use_deform = nome not in SEM


PESC = [(-.045, -.20, .985), (-.09, -.31, .965), (-.107, -.385, 1.02), (-.108, -.398, 1.13), (-.100, -.335, 1.245), (-.080, -.245, 1.355), (-.058, -.180, 1.465), (-.060, -.200, 1.575), (-.098, -.278, 1.602)]
osso('raiz', (0, 0, 0), (0, 0, .2), None); osso('quadril', (.02, .12, .86), (-.02, -.04, .92), 'raiz'); osso('peito', (-.02, -.04, .92), PESC[0], 'quadril')
osso('cauda1', (.05, .24, .88), (.12, .40, .66), 'quadril'); osso('cauda2', (.12, .40, .66), (.205, .54, .36), 'cauda1')
pai = 'peito'
for i in range(8): osso(f'pescoco{i + 1}', PESC[i], PESC[i + 1], pai); pai = f'pescoco{i + 1}'
osso('cabeca', PESC[8], (-.215, -.50, 1.50), 'pescoco8'); hb = HC * (1, 1, 0) - HF * .035 + (0, 0, 1.492); osso('mandibula', hb, HC * (1, 1, 0) + HF * .13 + (0, 0, 1.415), 'cabeca')
osso('crista', (-.09, -.235, 1.655), (-.085, -.115, 1.665), 'cabeca')
osso('pluma_E', (.08, -.06, 1.08), ponta(.45, 1.0), 'peito'); osso('pluma_D', (-.17, -.04, 1.04), ponta(-.48, .98), 'peito'); osso('pluma_T', (.0, .10, 1.12), (.08, .22, 1.42), 'peito')
for L, hip, tz, pe in (('_E', (.128, .085, .80), (.122, .128, .475), (.136, .100, .070)), ('_D', (-.102, .080, .80), (-.094, .128, .475), (-.120, .100, .070))):
    x = pe[0]; osso('coxa' + L, hip, tz, 'quadril'); osso('tarso' + L, tz, pe, 'coxa' + L); osso('pe' + L, pe, (x, .03, .04), 'tarso' + L); osso('dedos' + L, (x, .03, .04), (x, -.13, .02), 'pe' + L); osso('halux' + L, (x, .135, .045), (x, .25, .02), 'pe' + L)
ASA = {'_E': dict(om=(.09, .10, 1.13), co=(.32, .10, 1.29), pu=(.325, -.03, 1.565), p=((.325, .75), (.465, .637), (.62, .25), (.78, .39), (.93, .58)), k=(.47, 1.28)),
       '_D': dict(om=(-.16, .08, 1.10), co=(-.465, .04, 1.25), pu=(-.505, -.085, 1.455), p=((-.244, .652), (-.445, .70), (-.62, .285), (-.787, .40), (-.942, .633)), k=(-.63, 1.22))}
for L, a in ASA.items():
    om, co_, pu = (np.array(a[x]) for x in ('om', 'co', 'pu')); T = [ponta(*x) for x in a['p']]; osso('umero' + L, om, co_, 'peito'); osso('antebraco' + L, co_, pu, 'umero' + L)
    fim = pu + (T[3] - pu) * .28; osso('mao' + L, pu, fim, 'antebraco' + L); h1 = om + (co_ - om) * .55 + (0, 0, -.04); osso('sec1' + L, h1, h1 + (T[0] - h1) * .9, 'umero' + L); h2 = co_ + (pu - co_) * .15 + unit(T[1] - co_) * .05; osso('sec2' + L, h2, h2 + (T[1] - h2) * .92, 'antebraco' + L)
    for j in (2, 3, 4): h = pu + (T[j] - pu) * .28; osso(f'prim{j - 1}{L}', h, h + (T[j] - h) * .93, 'mao' + L)
bpy.ops.object.mode_set(mode='OBJECT')
B = {b.name: (np.array(b.head_local), np.array(b.tail_local)) for b in ad.bones}; nomes = [x for x in B if x not in SEM]; ix = {a: i for i, a in enumerate(nomes)}

# ------------------------------------------------------------------ pesos: calor dos ossos, depois acertos à mão
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); ro.select_set(True); bpy.context.view_layer.objects.active = ro; bpy.ops.object.parent_set(type='ARMATURE_AUTO')
Wt = np.zeros((n, len(nomes))); gn = {g.index: g.name for g in o.vertex_groups}
for v in me.vertices:
    for g in v.groups:
        if gn[g.group] in ix: Wt[v.index, ix[gn[g.group]]] = g.weight
ed = np.array([e.vertices[:] for e in me.edges]); soma = Wt.sum(1); print('[fla] vértices sem calor', int((soma < .01).sum()), 'de', n)


def alisa(v, vezes, k=.5):
    for _ in range(vezes):
        a = np.zeros(v.shape); c = np.zeros(n); np.add.at(a, ed[:, 0], v[ed[:, 1]]); np.add.at(a, ed[:, 1], v[ed[:, 0]]); np.add.at(c, ed[:, 0], 1); np.add.at(c, ed[:, 1], 1); c = np.maximum(c, 1); v = (1 - k) * v + k * a / (c[:, None] if v.ndim > 1 else c)
    return v


def segmento(p, a, b): d = b - a; t = np.clip((p - a) @ d / (d @ d), 0, 1); return np.linalg.norm(p - a - t[:, None] * d, axis=1)


falta = soma < .01
for _ in range(60):          # o que o calor não alcançou toma o peso dos vizinhos
    if not falta.any(): break
    A = np.zeros(Wt.shape); np.add.at(A, ed[:, 0], Wt[ed[:, 1]]); np.add.at(A, ed[:, 1], Wt[ed[:, 0]]); q = falta & (A.sum(1) > .01); Wt[q] = A[q] / A[q].sum(1, keepdims=True)
    if not q.any(): break
    falta &= ~q
if falta.any():
    D = np.stack([segmento(Q[falta], *B[a]) for a in nomes], 1); Wt[falta] = np.eye(len(nomes))[D.argmin(1)]
Wt /= Wt.sum(1, keepdims=True); X, Y, Z = Q.T; u, _ = uz(Q); lat = (Q - HC) @ HL


def so(mask, ossos):
    """Nesta região só estes ossos mandam."""
    k = np.zeros(len(nomes)); k[[ix[a] for a in ossos]] = 1; w = Wt[mask] * k; s = w.sum(1); idx = np.where(mask)[0]
    if (s < .05).any(): D = np.stack([segmento(Q[idx], *B[a]) for a in ossos], 1); e = np.zeros((len(idx), len(nomes))); e[:, [ix[a] for a in ossos]] = np.eye(len(ossos))[D.argmin(1)]; w = np.where((s < .05)[:, None], e, w)
    Wt[idx] = w / w.sum(1, keepdims=True)


for L, sg in (('_E', 1), ('_D', -1)):
    perna = (np.abs(X - sg * .115) < .20) & (Z < .24) | (np.hypot(X - B['tarso' + L][0][0], Y - .115) < .075) & (Z < .66); so(perna & (X * sg > 0), [a + L for a in ('coxa', 'tarso', 'pe', 'dedos', 'halux')]); q = perna & (X * sg > 0)
    # cada junta dobra num trecho curto: a escama da canela não amolece
    t = suave(.445, .505, Z); w = np.zeros((n, len(nomes))); w[:, ix['coxa' + L]] = t; pz = 1 - suave(.055, .115, Z); w[:, ix['tarso' + L]] = (1 - t) * (1 - pz); fr = 1 - suave(.015, .045, Y); tr = suave(.125, .15, Y); w[:, ix['dedos' + L]] = pz * fr; w[:, ix['halux' + L]] = pz * tr; w[:, ix['pe' + L]] = pz * (1 - fr) * (1 - tr); Wt[q] = w[q]
# a cabeça é rígida; a crista balança; o queixo desce com a mandíbula
cab = (Z > 1.42) & (u < .135) & (np.abs(lat) < .14) & (Y < -.17); rig = np.where(cab, 1 - suave(.085, .125, u), 0)
Wt *= (1 - rig)[:, None]; Wt[:, ix['cabeca']] += rig
cr = suave(1.655, 1.690, Z) * suave(-.02, .06, .0 * Z + u) * (np.abs(X + .08) < .1); Wt *= (1 - cr * .8)[:, None]; Wt[:, ix['crista']] += cr * .8
qx = (Z < 1.4925) & (u > .012) & (u < .085) & (np.abs(lat) < .11) & (Z > 1.42); f = np.where(queixo_v, 1., np.where(qx, (1 - suave(.012, .075, u)) * (1 - suave(1.462, 1.492, Z)), 0)); f = np.where(queixo_v, 1., alisa(f, 2)); f = np.where(cab, f, 0)
sobre = ~queixo_v & (u < .012) & cab; f[sobre] = 0; Wt *= (1 - f)[:, None]; Wt[:, ix['mandibula']] += f
# penas: alisa o corpo e as asas para não rasgar entre plumas; bico, cara e pernas ficam como estão
mole = ~cab & (Z > .62) ; A = alisa(Wt, 3); Wt = np.where(mole[:, None], A, Wt); Wt /= Wt.sum(1, keepdims=True)
for g in list(o.vertex_groups): o.vertex_groups.remove(g)
gs = [o.vertex_groups.new(name=a) for a in nomes]; topo = np.argsort(-Wt, 1)[:, :4]; val = np.take_along_axis(Wt, topo, 1); val /= val.sum(1, keepdims=True)
for i in range(n):
    for j, x in zip(topo[i], val[i]):
        if x > .004: gs[j].add([i], float(x), 'REPLACE')
print('[fla] peso por osso', {a: int((Wt[:, ix[a]] > .4).sum()) for a in nomes})

# ------------------------------------------------------------------ textura: máscara no alfa
R_, G_, B_ = px[..., 0], px[..., 1], px[..., 2]; rosa = (R_ > .30) & (R_ > G_ * 1.9) & (B_ > G_ * .85); alfa = np.where(rosa, .5, 0).astype(np.float32); amar = (R_ > .45) & (G_ > .22) & (B_ < G_ * .55); uvl = me.uv_layers.active.data; k = 0
for f in me.polygons:
    c = Q[list(f.vertices)].mean(0); uu, zz = uz(c)
    # pernas e pés continuam rosados em todos os tiers
    if zz < .62 and abs(c[0]) < .31 and -.2 < c[1] < .3: tipo = 0.
    elif abs(uu - .006) < .045 and 1.51 < zz < 1.57 and abs((c - HC) @ HL) > .03: tipo = 1.
    else: continue
    t = np.array([uvl[l].uv[:] for l in f.loop_indices]) * (W, H); x0, y0 = np.floor(t.min(0)).astype(int) - 1; x1, y1 = np.ceil(t.max(0)).astype(int) + 1
    if x1 - x0 > 700 or y1 - y0 > 700: continue
    ys, xs = np.mgrid[y0:y1 + 1, x0:x1 + 1]; a, b, c3 = t[:3]; den = (b[1] - c3[1]) * (a[0] - c3[0]) + (c3[0] - b[0]) * (a[1] - c3[1])
    if abs(den) < 1e-9: continue
    l1 = ((b[1] - c3[1]) * (xs + .5 - c3[0]) + (c3[0] - b[0]) * (ys + .5 - c3[1])) / den; l2 = ((c3[1] - a[1]) * (xs + .5 - c3[0]) + (a[0] - c3[0]) * (ys + .5 - c3[1])) / den; q = (l1 >= -.03) & (l2 >= -.03) & (l1 + l2 <= 1.03); ys = np.clip(ys, 0, H - 1); xs = np.clip(xs, 0, W - 1)
    if tipo: q &= amar[ys, xs]; k += int(q.sum())
    alfa[ys[q], xs[q]] = tipo
print('[fla] texels da íris', k, 'rosa %.2f' % (alfa == .5).mean()); px[..., 3] = alfa
b2 = px.reshape(H // 2, 2, W // 2, 2, 4).mean((1, 3)); b2[..., 3] = np.maximum(px[::2, ::2, 3], px[1::2, 1::2, 3])
im = bpy.data.images.new('flamirubu_cor', W // 2, H // 2, alpha=True); im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(b2.astype(np.float32).ravel()); im.filepath_raw = os.path.join(OUT, 'flamirubu_cor.png'); im.file_format = 'PNG'; im.save()

# ------------------------------------------------------------------ malha de perto, malha de longe e material de revisão
mt = bpy.data.materials.new('flamirubu'); mt.use_nodes = True; nt = mt.node_tree; tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = im; nt.links.new(tx.outputs[0], nt.nodes['Principled BSDF'].inputs[0]); nt.nodes['Principled BSDF'].inputs['Roughness'].default_value = 1
o.data.materials.clear(); o.data.materials.append(mt)
for a in ('queixo', 'tampa'): me.attributes.remove(me.attributes[a])


def reduz(ob, r, nome):
    d = ob.copy(); d.data = ob.data.copy(); d.name = d.data.name = nome; bpy.context.scene.collection.objects.link(d); md = d.modifiers.new('red', 'DECIMATE'); md.ratio = r; bpy.ops.object.select_all(action='DESELECT'); d.select_set(True); bpy.context.view_layer.objects.active = d
    while d.modifiers[0].name != 'red': bpy.ops.object.modifier_move_up(modifier='red')
    bpy.ops.object.modifier_apply(modifier='red'); bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4); bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False); return d


longe = reduz(o, .14, 'flamirubu_lod'); perto = reduz(o, .62, 'perto'); velho = o.name; bpy.data.objects.remove(o); perto.name = perto.data.name = 'flamirubu'; longe.hide_set(True); longe.hide_render = True
print('[fla] triângulos', len(perto.data.polygons), len(longe.data.polygons), 'ossos', len(B)); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'flamirubu.blend'))
