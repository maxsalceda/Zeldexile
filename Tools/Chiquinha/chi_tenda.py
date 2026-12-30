"""Tenda da Chiquinha: o modelo do Meshy (Art/Chiquinha/tenda.glb) reduzido, em pé, frente em +z, pé em y = 0.
  bash Tools/Chiquinha/refaz.sh [pasta das provas]   -> Resources/Models/Props/tenda_trancadeira.bytes (perto e longe) e _cor.png
A água de trás e o avesso do teto vinham com as listras borradas: recebem as da frente, por x e distância da cumeeira.
As ondas da beira de trás vinham rasgadas: saem e são refeitas aqui. Formato: o de PaintedModel.cs, duas partes seguidas."""
import bpy, bmesh, numpy as np, math, time, builtins
T0 = time.time()
def print(*a): builtins.print(*a, '(%.0f s)' % (time.time() - T0), flush=True)
R = 'D:/19 - Zeldexile'; RES = R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Props/tenda_trancadeira'
ESC = np.array((1.80, 1.90, 1.98)); FACES, LONGE, LADO = 64000, 12000, 4096       # o portal precisa de 1,95 m livres; triângulos perto e longe
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=R + '/Art/Chiquinha/tenda.glb')
def ativa(o, *outros):
    bpy.ops.object.select_all(action='DESELECT')
    for x in (o, *outros): x.select_set(True)
    bpy.context.view_layer.objects.active = o
def pontos(m, q='co'): X = np.empty(len(m.vertices) * 3); m.vertices.foreach_get(q, X); return X.reshape(-1, 3)
alto = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]; ativa(alto); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# As cores da frente: por (x, distância da cumeeira) na água e por (x, altura) nas ondas.
m = alto.data; P = pontos(m); Nn = pontos(m, 'normal'); L = len(m.loops); v = np.empty(L, int); m.loops.foreach_get('vertex_index', v); u = np.empty(L * 2); m.uv_layers[0].data.foreach_get('uv', u); U = np.zeros((len(P), 2)); U[v] = u.reshape(-1, 2)
im = [n.image for n in alto.data.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE' and n.outputs[0].links and n.outputs[0].links[0].to_socket.name == 'Base Color'][0]
W, H = im.size; px = np.empty(W * H * 4, np.float32); im.pixels.foreach_get(px); C = px.reshape(H, W, 4)[np.clip((U[:, 1] * H).astype(int), 0, H - 1), np.clip((U[:, 0] * W).astype(int), 0, W - 1), :3]
def pano(c): return ((c[..., 0] > c[..., 2] * 2.6) & (c[..., 0] > .5) & (c[..., 1] > .38)) | ((c[..., 2] > c[..., 0] * 1.7) & (c[..., 1] > .3) & (c[..., 1] < .55))
NX, NY = 760, 300; bx = lambda x: np.clip(((x + .80) / 1.60 * NX).astype(int), 0, NX - 1); by = lambda y: np.clip((y / .74 * NY).astype(int), 0, NY - 1); bz = lambda z: np.clip(((z - .05) / .35 * NY).astype(int), 0, NY - 1)
def grade(i, j, C):
    s = np.zeros((NX, NY, 3)); n = np.zeros((NX, NY)); np.add.at(s, (i, j), C); np.add.at(n, (i, j), 1); tem = n > 0; s[tem] /= n[tem][:, None]
    for _ in range(400):         # vazios (debaixo do pente) tomam o vizinho de cima, na mesma listra
        if tem.all(): break
        for e, d in ((1, 1), (1, -1), (0, 1), (0, -1)):
            t = np.roll(tem, d, e); w = ~tem & t; w[(slice(None), 0 if d > 0 else -1) if e else (0 if d > 0 else -1)] = False; s[w] = np.roll(s, d, e)[w]; tem |= w
    return s
topo = np.full((NX, NY), -9.); a = np.abs(P[:, 0]) < .80; np.maximum.at(topo, (bx(P[a, 0]), by(np.abs(P[a, 1]))), np.where(np.abs(P[a, 0]) < .74, P[a, 2], -9)); per = np.array([np.median(topo[:, j][topo[:, j] > 0]) if (topo[:, j] > 0).any() else np.nan for j in range(NY)])
ok = ~np.isnan(per); per = np.interp(np.arange(NY), np.arange(NY)[ok], per[ok]); alt = lambda y: per[by(np.abs(y))]
m.calc_loop_triangles(); nt_ = len(m.loop_triangles); tl = np.empty(nt_ * 3, int); m.loop_triangles.foreach_get('loops', tl); tl = tl.reshape(-1, 3); Q = P[v[tl]]; nq = np.cross(Q[:, 1] - Q[:, 0], Q[:, 2] - Q[:, 0]); area = np.linalg.norm(nq, axis=1); cq = Q.mean(1)
# pontos sorteados sobre os triângulos da água da frente, com a cor da pintura (o pano liso tem poucos vértices)
k = np.flatnonzero((cq[:, 1] < -.004) & (np.abs(cq[:, 0]) < .82) & (np.abs(cq[:, 2] - alt(cq[:, 1])) < .05) & (nq[:, 2] > .2 * area)); g = np.random.default_rng(3); t = g.choice(k, 2600000, p=area[k] / area[k].sum()); b1, b2 = g.random((2, len(t))); vira = b1 + b2 > 1; b1[vira], b2[vira] = 1 - b1[vira], 1 - b2[vira]; B = np.c_[1 - b1 - b2, b1, b2]
pp = (Q[t] * B[..., None]).sum(1); uvq = (u.reshape(-1, 2)[tl[t]] * B[..., None]).sum(1); cc = px.reshape(H, W, 4)[np.clip((uvq[:, 1] * H).astype(int), 0, H - 1), np.clip((uvq[:, 0] * W).astype(int), 0, W - 1), :3]; e = pano(cc) & (np.abs(pp[:, 0]) < .80); AGUA = grade(bx(pp[e, 0]), by(np.abs(pp[e, 1])), cc[e])
beira, zb = .752, .243; print('[tenda] pontos da água', e.sum())      # a beira de trás: medida no modelo

o = alto.copy(); o.data = alto.data.copy(); bpy.context.collection.objects.link(o); ativa(o)
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
# fora as ondas rasgadas de trás (pano, abaixo da beira)
bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); fora = (P[:, 1] > .716) & (P[:, 2] < .262) & (P[:, 2] > 0) & ((np.abs(P[:, 0]) < .72) | (np.abs(P[:, 0]) < .80) & pano(C)) & ~((C.min(1) > .52) & (C[:, 0] - C[:, 2] < .30) & (P[:, 2] < .20))     # a lona crua da parede fica
bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.flatnonzero(fora)], context='VERTS'); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(o.data); bm.free()
d = o.modifiers.new('d', 'DECIMATE'); d.ratio = FACES / len(o.data.polygons); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
print('[tenda] reduzida', len(o.data.polygons))
# um corte logo abaixo das ondas da frente: sem ele, as faces compridas das fitas iam até a vara e não se separavam dela
bm = bmesh.new(); bm.from_mesh(o.data); perto_ = [f for f in bm.faces if all(v_.co.y < -.60 and abs(v_.co.x) < .76 for v_ in f.verts)]; gg = list({e for f in perto_ for e in f.edges}) + list({v_ for f in perto_ for v_ in f.verts}) + perto_
bmesh.ops.bisect_plane(bm, geom=gg, plane_co=(0, 0, .150), plane_no=(0, 0, 1), dist=1e-5); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.to_mesh(o.data); bm.free()
# as ondas novas: uma por listra, com a barra em arco
classe = np.median(AGUA[:, by(np.array([.62]))[0]:by(np.array([.70]))[0]], 1); azul = classe[:, 2] > classe[:, 0]; cortes = [0] + [i for i in range(1, NX) if azul[i] != azul[i - 1]] + [NX]; cortes = [c for k, c in enumerate(cortes) if k in (0, len(cortes) - 1) or c - cortes[k - 1] > 25]; print('[tenda] listras', len(cortes) - 1, [round(c / NX * 1.6 - .8, 2) for c in cortes])
yb = beira + .004; vs, fs, dono = [], [], []
for k in range(len(cortes) - 1):
    x0, x1 = (c / NX * 1.6 - .8 for c in cortes[k:k + 2]); n = 15
    for i in range(n + 1):
        t = i / n; fundo = .055 + .060 * math.sqrt(max(0, 1 - (2 * t - 1) ** 2))
        for lado in (0, 1):
            for j in range(6):
                q = max(0, j - 2) / 3; y_, z_ = ((.690, float(alt(np.array([.690]))[0]) + .006), (.728, .254), (yb, zb))[min(j, 2)]
                vs.append((x0 + (x1 - x0) * t, y_ + .010 * math.sin(q * 1.6) + .004 * math.sin(t * 6.3) * q + lado * .004, z_ - lado * (.004 if j < 2 else 0) - fundo * q)); dono.append(k)
    b = len(vs) - (n + 1) * 12
    for i in range(n):
        for lado in (0, 1):
            for j in range(5): p = b + i * 12 + lado * 6 + j; f = (p, p + 12, p + 13, p + 1); fs.append(f if lado == 0 else f[::-1])
# a tira de lona crua atrás das ondas: fecha o alto da parede de trás, que vinha rasgado junto com elas
YP, ZP0, ZP1, b = .7065, .050, .252, len(vs)
for lado in (0, 1):
    for i in range(9): vs += [(-.76 + .19 * i, YP + lado * .0015, ZP0), (-.76 + .19 * i, YP + lado * .0015, ZP1)]
    for i in range(8): p = b + lado * 18 + i * 2; f = (p, p + 1, p + 3, p + 2); fs.append(f if lado else f[::-1])
bar = bpy.data.meshes.new('ondas'); bar.from_pydata(vs, [], fs); oo = bpy.data.objects.new('ondas', bar); bpy.context.collection.objects.link(oo); ativa(o, oo); bpy.ops.object.join()
m = o.data; m.use_auto_smooth = True; m.auto_smooth_angle = math.radians(44); m.polygons.foreach_set('use_smooth', np.ones(len(m.polygons), bool))
while m.uv_layers: m.uv_layers.remove(m.uv_layers[0])
m.uv_layers.new(name='uv'); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.0010, area_weight=.3); bpy.ops.object.mode_set(mode='OBJECT')

print('[tenda] aberta')
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 2; sc.cycles.device = 'CPU'; sc.view_settings.view_transform = 'Standard'
nt = alto.data.materials[0].node_tree; saida = [n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'][0]; tex = [n for n in nt.nodes if n.type == 'TEX_IMAGE' and n.image == im][0]; emite = nt.nodes.new('ShaderNodeEmission'); nt.links.new(emite.outputs[0], saida.inputs[0]); nt.links.new(tex.outputs[0], emite.inputs[0])
novo = bpy.data.materials.new('n'); novo.use_nodes = True; nn = novo.node_tree; alvo = nn.nodes.new('ShaderNodeTexImage'); nn.nodes.active = alvo; m.materials.clear(); m.materials.append(novo); em = nn.nodes.new('ShaderNodeEmission'); geo = nn.nodes.new('ShaderNodeNewGeometry'); nn.links.new(em.outputs[0], [n for n in nn.nodes if n.type == 'OUTPUT_MATERIAL'][0].inputs[0])
def assa(nome, proprio=None):
    i = bpy.data.images.new(nome, LADO, LADO, alpha=False, float_buffer=proprio is not None); i.colorspace_settings.name = 'Non-Color' if proprio else 'sRGB'; alvo.image = i
    if proprio: nn.links.new(geo.outputs[proprio], em.inputs[0]); alto.hide_render = True; ativa(o); sc.cycles.samples = 1; bpy.ops.object.bake(type='EMIT', use_selected_to_active=False, margin=10, use_clear=True)
    else: ativa(o, alto); bpy.ops.object.bake(type='EMIT', use_selected_to_active=True, cage_extrusion=.012, max_ray_distance=.04, margin=10, use_clear=True)
    p = np.empty(LADO * LADO * 4, np.float32); i.pixels.foreach_get(p); return p.reshape(LADO, LADO, 4)[..., :3]
cor = assa('cor'); print('[tenda] cor'); X = assa('pos', 'Position'); N = assa('nor', 'Normal'); print('[tenda] posições')
x, y, z = X[..., 0], X[..., 1], X[..., 2]; perto = (np.abs(z - alt(y)) < .055) & (np.abs(x) < .80) & (np.abs(y) < beira + .03) & (z > .2); lenho = (cor[..., 0] > cor[..., 2] * 1.25) & (cor[..., 0] < .52) & (cor[..., 1] < .40) & (np.abs(x) > .70)
corda = (cor.min(-1) > .42) & (np.abs(x) > .70); onda = (y > .686) & (z < .275) & (z > zb - .13) & (np.abs(x) < .801) & ~lenho & ~corda & ((y > .716) | (N[..., 2] > .15))
bege = (cor.min(-1) > .52) & (cor[..., 0] - cor[..., 2] < .30); viga = (np.abs(y) > .55) & (z > .10) & (z < .32) & (np.abs(x) < .79) & ~lenho & ~corda & ~bege & ((y > 0) | (N[..., 1] > .3)) & ~onda
cima = perto & (y > .0) & (N[..., 2] > .15) & ~lenho & ~corda; baixo = perto & (N[..., 2] < -.15) & ~lenho & ~corda
listra = AGUA[bx(x), by(np.minimum(np.abs(y), .70))]
cor[viga] = classe[bx(x[viga])] * .74; cor[cima & ~onda] = listra[cima & ~onda]; cor[baixo] = listra[baixo] * .74
linha = np.array([c / NX * 1.6 - .8 for c in cortes]); perto_linha = np.abs(x[..., None][onda] - linha).min(-1) < .0022; q = classe[bx(x[onda])] * .97; q[perto_linha] *= .35; cor[onda] = q
parede = bege & (y > .69) & (z > -.35) & (z < .0); tira = (y > YP - .001) & (y < YP + .0025) & (np.abs(N[..., 1]) > .98) & (z > ZP0 - .001) & (z < ZP1 + .001) & (np.abs(x) < .761); lona = np.median(cor[parede], 0); cor[tira] = lona
# manchas na lona: por dentro, tudo o que não é cru; por fora, só o que tem cor de pano (os postes e as cordas ficam)
sat = cor.max(-1) - cor.min(-1); miolo = np.abs(x) < np.where(x > 0, .800, .8225); lado = (np.abs(x) > .68) & (np.abs(y) < .655) & ((np.abs(N[..., 0]) > .55) | miolo) & (z < .16);     # miolo: o que fica aquém da lona, como o lado dos postes que a atravessam
fundo_ = (y > .655) & (np.abs(x) < .72) & (np.abs(N[..., 1]) > .55) & (z < .10); dentro = np.where(lado, (N[..., 0] * x < 0) | miolo, N[..., 1] < 0)
suja = (lado | fundo_) & ~bege & ~onda & np.where(dentro, True, pano(cor) | (sat > .42)); nodoa = suja.copy()
for _ in range(7): q = nodoa.copy(); q[1:] |= nodoa[:-1]; q[:-1] |= nodoa[1:]; q[:, 1:] |= nodoa[:, :-1]; q[:, :-1] |= nodoa[:, 1:]; nodoa = q     # o contorno da mancha sai com ela
suja |= nodoa & (lado | fundo_) & dentro & ~onda; suja |= (np.abs(y) < .06) & (x > .795) & (x < .818) & (N[..., 0] < .35) & (z < .16) & ~bege     # e o lado do poste que se vê pela fresta da lona
cor[suja] = lona; print('[tenda] manchas', int(suja.sum()))
# a lona crua é creme, como no desenho: a pintura vinha quase branca
crua = ((cor.min(-1) > .40) & (cor[..., 0] - cor[..., 2] < .30) & (cor[..., 0] >= cor[..., 2])); cor[crua] *= np.array((.95, .90, .80), np.float32)
# as fitas da frente: a pintura vinha com contorno borrado e o verso de outra cor. Traçadas de frente: a cor e três pontos do meio de cada uma (coluna, linha); cada texel fica com a fita mais perto, lisa dos dois lados
CORES = dict(v=(.74, .17, .15), l=(.93, .55, .20), g=(.25, .52, .28), t=(.12, .56, .63), a=(.25, .29, .66), r=(.52, .27, .60))
FITAS = '''r 158 270 161 315 165 360|v 212 100 207 200 222 330|t 240 60 245 160 257 388|r 270 60 280 130 276 235|l 308 60 312 180 313 302|l 338 60 340 180 340 277|g 358 60 357 160 365 245|v 395 60 390 200 389 328|g 440 60 447 180 445 330|t 473 60 470 170 480 262|v 505 60 500 130 497 208|a 540 60 540 160 550 280|t 580 60 580 130 597 190|l 605 50 605 100 620 157
v 985 60 985 120 978 187|l 1015 60 1022 150 1020 270|t 1048 60 1048 150 1052 242|v 1080 60 1078 120 1088 192|a 1120 60 1112 180 1127 324|r 1152 60 1153 150 1152 236|g 1187 60 1187 170 1185 303|l 1226 60 1224 200 1234 369|v 1265 60 1262 180 1256 310|l 1300 60 1290 150 1293 250|t 1325 60 1320 220 1322 376|g 1345 60 1345 200 1348 344|r 1380 100 1395 200 1430 330'''
zona = (y < -.60) & (z > -.42) & (z < .1505) & (np.abs(x) < .74); u = (x[zona] + .76) / 1.52 * 1600; v = (.16 - z[zona]) / .60 * 640; c = cor[zona]; st = (c.max(1) - c.min(1)) / np.maximum(c.max(1), 1e-3); longe = np.full(len(u), 21.); nova = c.copy()
for f in FITAS.replace('\n', '|').split('|'):
    q = f.split(); w = np.array(q[1:], float).reshape(3, 2); meio = np.polyval(np.polyfit(w[:, 1], w[:, 0], 2), np.clip(v, w[0, 1], w[2, 1])); d_ = np.where(v < w[2, 1] + 9, np.abs(u - meio), 99); k = d_ < longe; longe[k] = d_[k]; nova[k] = CORES[q[0]]
fita = (longe < 21) & (y[zona] > np.where(v < 58, -.700, -1)) & (((u > 240 - .32 * (v - 10)) & (u < 1350 + .36 * (v - 10))) | (st > .35)); c[fita] = nova[fita]; cor[zona] = c; print('[tenda] fitas', int(fita.sum()))
cor = np.clip(cor, 0, 1); print('[tenda] textels: trás %d, avesso %d, ondas %d' % (cima.sum(), baixo.sum(), onda.sum()))

pe = pontos(m)[:, 2].min(); partes = []
def parte(m):
    P = pontos(m); m.calc_normals_split(); nl = len(m.loops); lv = np.empty(nl, int); m.loops.foreach_get('vertex_index', lv); uv = np.empty(nl * 2); m.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); ln = np.empty(nl * 3); m.loops.foreach_get('normal', ln); ln = ln.reshape(-1, 3) / ESC
    ln /= np.linalg.norm(ln, axis=1)[:, None]; ln = np.c_[-ln[:, 0], ln[:, 2], -ln[:, 1]]; Q = P * ESC; V = np.c_[-Q[:, 0], Q[:, 2] - pe * ESC[2], -Q[:, 1]]; _, i, inv = np.unique(np.c_[lv, np.round(ln * 60).astype(int), np.round(uv * 8192).astype(int)], axis=0, return_index=True, return_inverse=True); T = inv.ravel().reshape(-1, 3)[:, ::-1]
    partes.append((V[lv[i]], ln[i], uv[i], T)); print('[tenda] %d pontos, %d triângulos; de %s a %s' % (len(i), len(T), V.min(0).round(3), V.max(0).round(3)))
parte(m); ativa(o); d = o.modifiers.new('l', 'DECIMATE'); d.ratio = LONGE / len(m.polygons); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='l'); parte(o.data)
with open(RES + '.bytes', 'wb') as f:
    for V, n, uv, T in partes: np.array([len(V), len(T)], '<i4').tofile(f); V.astype('<f4').tofile(f); n.astype('<f4').tofile(f); uv.astype('<f4').tofile(f); T.astype('<i4').tofile(f)
s = np.ones((LADO, LADO, 4), np.float32); s[..., :3] = cor; s[..., 3] = .004; g = bpy.data.images.new('final', LADO, LADO, alpha=True); g.alpha_mode = 'CHANNEL_PACKED'; g.pixels.foreach_set(s.ravel()); g.filepath_raw = RES + '_cor.png'; g.file_format = 'PNG'; g.save()
