"""As dez frutas: separa as peças de Art/Frutas/frutas.glb (Meshy, todas numa malha só), dá a cada uma a sua medida, assenta no chão e reduz.
  bash Tools/Frutas/refaz.sh [foto.png]   -> Resources/Models/Props/frutas.bytes e frutas_cor.png; com a foto, as dez lado a lado na mesma escala
Formato (World/FruitModels.cs): int quantas; de cada uma: nome (byte do tamanho e ascii), altura do centro da polpa (float, m), int pontos, int triângulos,
pontos (3 float), normais (3 float), uv (2 float), triângulos (3 int). Chão em y = 0, centro da polpa em x = z = 0, a frente do modelo em -Z.
frutas_monte.bytes tem o mesmo formato e só as frutas de MONTE, com poucos triângulos: são as dos caixotes, cestos e bancas (World/Region/CampCraft.Fruit.cs)."""
import bpy, bmesh, sys, json, struct, math, numpy as np
from mathutils import Matrix, Vector, kdtree
R = 'D:/19 - Zeldexile'; FONTE = R + '/Art/Frutas/frutas.glb'; RES = R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Props/'
# O arquivo tem duas fileiras de cinco; o centro de cada peça (x, z) diz qual é.
# medida em metros: 'l' = largura da polpa, 'c' = comprimento de ponta a ponta. redonda: quanto alargar na profundidade, que o Meshy achatou.
# pose: 'pe' fica como na imagem, 'deita' cai de costas (a imagem vista de cima), 'nivela' põe o eixo comprido na horizontal.
FRUTAS = {  # id do jogo:   centro        medida      redonda  pose     triângulos
    'maca':         ((-.73,  .21), ('l', .110), 1.16, 'pe',     1500),
    'laranja_vale': ((-.38,  .21), ('l', .115), 1.28, 'pe',     1500),
    'pera_dourada': ((-.01,  .21), ('l', .110), 1.20, 'pe',     1600),
    'melancia':     (( .39,  .21), ('c', .420), 1.10, 'nivela', 2400),
    'pimenta':      (( .76,  .22), ('c', .170), 1.00, 'deita',  1500),
    'fruta_raio':   ((-.78, -.22), ('c', .155), 1.00, 'pe',     1800),
    'banana':       ((-.40, -.22), ('c', .250), 1.00, 'deita',  3000),
    'duriao':       (( .00, -.22), ('l', .230), 1.13, 'pe',     3400),
    'cenoura':      (( .35, -.21), ('c', .330), 1.00, 'deita',  2800),
    'abobora':      (( .75, -.22), ('l', .360), 1.18, 'pe',     2800)}
# As que aparecem aos montes em caixotes, cestos, sacos e bancas: quantos triângulos cada uma pode ter ali.
MONTE = {'maca': 340, 'laranja_vale': 340, 'pera_dourada': 340, 'banana': 900, 'melancia': 900}
# Manchas que o Meshy deixou na casca (um segundo cabinho verde na laranja, um pingo azul na pera): até que altura da polpa (m) procurar, a que
# distância mínima do eixo do cabo, e que cor é mancha. Cada ponto toma a cor da casca limpa em volta dele.
MANCHAS = {'laranja_vale': (.092, .020, lambda c: (c[:, 1] > c[:, 0] * .58) & (c[:, 0] < .84)), 'pera_dourada': (.090, .0, lambda c: c[:, 2] > c[:, 0] * .55)}

bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=FONTE)
o = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]; bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(o.data); bm.free()
bpy.ops.mesh.separate(type='LOOSE'); pecas = [p for p in bpy.context.scene.objects if p.type == 'MESH']
def pontos(m): X = np.empty(len(m.vertices) * 3); m.vertices.foreach_get('co', X); return X.reshape(-1, 3)
def cantos(m): m.calc_loop_triangles(); T = np.empty(len(m.loop_triangles) * 3, int); m.loop_triangles.foreach_get('vertices', T); return T.reshape(-1, 3)
for p in pecas: X = pontos(p.data); p['meio'] = ((X.min(0) + X.max(0)) / 2).tolist()
assert len(pecas) == len(FRUTAS), 'esperava %d peças soltas, achei %d' % (len(FRUTAS), len(pecas))

def centro(X, T):       # centro de massa da malha fechada: a folha quase não pesa
    a, b, c = X[T[:, 0]], X[T[:, 1]], X[T[:, 2]]; v = np.einsum('ij,ij->i', a, np.cross(b, c)); return ((a + b + c) * v[:, None]).sum(0) / v.sum() / 4
def casco(X):
    bm = bmesh.new(); [bm.verts.new(p) for p in X]; r = bmesh.ops.convex_hull(bm, input=bm.verts)
    bmesh.ops.triangulate(bm, faces=bm.faces); bm.normal_update(); q = X.mean(0); F = []
    for f in bm.faces:
        P = np.array([v.co for v in f.verts]); n = np.array(f.normal); F.append((P, n if n @ (P[0] - q) > 0 else -n))
    bm.free(); return F
def assenta(X, T):      # a posição estável mais perto desta: a face do casco sob a qual cai o centro de massa
    g = centro(X, T); melhor = None
    for P, n in casco(X):
        p = g - n * (n @ (g - P[0])); s = [np.cross(P[(i + 1) % 3] - P[i], p - P[i]) @ n for i in range(3)]
        if (min(s) >= -1e-9 or max(s) <= 1e-9) and (melhor is None or -n[2] > -melhor[2]): melhor = n
    return np.array(Vector(melhor).rotation_difference(Vector((0, 0, -1))).to_matrix()), math.degrees(math.acos(min(1, -melhor[2])))

def reduz(p, faces):
    bpy.context.view_layer.objects.active = p; d = p.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, faces / len(p.data.polygons)); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d'); return p.data
def grava(nome, m, alto):   # os bytes de uma fruta, e o que a limpeza da pintura precisa
    m.polygons.foreach_set('use_smooth', np.ones(len(m.polygons), bool)); m.use_auto_smooth = True; m.auto_smooth_angle = math.radians(55); m.update(); m.calc_normals_split(); X = pontos(m)
    nl = len(m.loops); lv = np.empty(nl, int); m.loops.foreach_get('vertex_index', lv); uv = np.empty(nl * 2); m.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); ln = np.empty(nl * 3); m.loops.foreach_get('normal', ln); ln = ln.reshape(-1, 3)
    _, i, inv = np.unique(np.c_[lv, np.round(ln * 60).astype(int), np.round(uv * 8192).astype(int)], axis=0, return_index=True, return_inverse=True); U = inv.ravel().reshape(-1, 3)[:, ::-1]
    s = [0, 2, 1]                                                # y e z trocam: a frente do modelo fica em -Z
    b = nome.encode(); return bytes([len(b)]) + b + struct.pack('<fii', alto, len(i), len(U)) + X[lv[i]][:, s].astype('<f4').tobytes() + ln[i][:, s].astype('<f4').tobytes() + uv[i].astype('<f4').tobytes() + U.astype('<i4').tobytes(), X, lv, uv, len(U), len(i)
saida, monte, vistas, cascas, leves = [], [], [], {}, []
for nome, ((cx, cz), (tipo, medida), redonda, pose, faces) in FRUTAS.items():
    p = min(pecas, key=lambda p: (p['meio'][0] - cx) ** 2 + (p['meio'][2] - cz) ** 2); assert p not in vistas, nome; vistas.append(p); p.name = nome; m = p.data
    X = pontos(m); T = cantos(m); X -= centro(X, T); X[:, 1] *= redonda
    if tipo == 'l': esc = medida / np.ptp(X[:, 1])              # a folha é fina na profundidade: ali só há polpa
    else:
        H = np.unique(np.concatenate([P for P, _ in casco(X)]).round(5), axis=0); esc = medida / max(np.linalg.norm(H - h, axis=1).max() for h in H)
    X *= esc
    if pose == 'nivela': w, V = np.linalg.eigh(np.cov(X[:, [0, 2]].T)); a = math.atan2(V[1, 1], V[0, 1]); a -= math.pi * round(a / math.pi); X = X @ np.array(Matrix.Rotation(a, 3, 'Y')).T
    if pose == 'deita': X = X @ np.array(Matrix.Rotation(-math.pi / 2, 3, 'X')).T
    m.vertices.foreach_set('co', X.ravel()); m.update(); bpy.context.view_layer.objects.active = p
    m = reduz(p, faces); X = pontos(m); T = cantos(m); G, tomba = assenta(X, T); X = X @ G.T; g = centro(X, T); X -= [g[0], g[1], X[:, 2].min()]; alto = centro(X, T)[2]
    m.vertices.foreach_set('co', X.ravel()); b, X, lv, uv, nt, np_ = grava(nome, m, alto); saida.append(b)
    if nome in MANCHAS: cascas[nome] = (X, lv.reshape(-1, 3), uv.reshape(-1, 3, 2))
    t = np.ptp(X, axis=0) * 100; print('[frutas] %-13s %4.1f x %4.1f cm, %4.1f de altura; centro a %4.1f; tombou %4.1f graus; %d triângulos, %d pontos' % (nome, t[0], t[1], t[2], alto * 100, tomba, nt, np_))
    if nome in MONTE:
        q = p.copy(); q.data = p.data.copy(); q.name = nome + '_monte'; sc_ = bpy.context.scene.collection; sc_.objects.link(q); m = reduz(q, MONTE[nome]); b, _, _, _, nt, np_ = grava(nome, m, alto); monte.append(b); leves.append(q)
        print('[frutas] %-13s no monte: %d triângulos, %d pontos' % (nome, nt, np_))
for arq, l in (('frutas', saida), ('frutas_monte', monte)): open(RES + arq + '.bytes', 'wb').write(struct.pack('<i', len(l)) + b''.join(l))

# A pintura do arquivo como veio, com alfa 0: nada de metal nestas cascas (PaintedProp.shader).
f = open(FONTE, 'rb').read(); n = struct.unpack('<I', f[12:16])[0]; j = json.loads(f[20:20 + n]); v = j['bufferViews'][j['images'][j['textures'][j['materials'][0]['pbrMetallicRoughness']['baseColorTexture']['index']]['source']]['bufferView']]
k = 28 + n + v.get('byteOffset', 0); jpg = f[k:k + v['byteLength']]
open(bpy.app.tempdir + 'cor.jpg', 'wb').write(jpg); c = bpy.data.images.load(bpy.app.tempdir + 'cor.jpg'); c.colorspace_settings.name = 'Non-Color'
w, h = c.size; q = np.empty(w * h * 4, np.float32); c.pixels.foreach_get(q); q[3::4] = 0; q = q.reshape(h, w, 4)
for nome, (X, V, UV) in cascas.items():
    alto, longe, mancha = MANCHAS[nome]; tx, em = [], []
    for v, u in zip(V, UV):                                      # os pontos da pintura sob cada triângulo, e onde eles ficam na fruta
        p = u * (w, h) - .5; a, b = np.floor(p.min(0)).astype(int) - 1, np.ceil(p.max(0)).astype(int) + 2; gx, gy = np.meshgrid(np.arange(a[0], b[0]), np.arange(a[1], b[1]))
        d = (p[1, 1] - p[2, 1]) * (p[0, 0] - p[2, 0]) + (p[2, 0] - p[1, 0]) * (p[0, 1] - p[2, 1])
        if abs(d) < 1e-6: continue
        e = ((p[1, 1] - p[2, 1]) * (gx - p[2, 0]) + (p[2, 0] - p[1, 0]) * (gy - p[2, 1])) / d; f_ = ((p[2, 1] - p[0, 1]) * (gx - p[2, 0]) + (p[0, 0] - p[2, 0]) * (gy - p[2, 1])) / d
        ok = (e > -.04) & (f_ > -.04) & (e + f_ < 1.04); tx.append(np.c_[gy[ok] % h, gx[ok] % w]); em.append(np.c_[e[ok], f_[ok], 1 - e[ok] - f_[ok]] @ X[v])
    tx, em = np.concatenate(tx), np.concatenate(em); cabo = em[em[:, 2] > em[:, 2].max() * .80].mean(0) if longe else em[0]
    polpa = (em[:, 2] < alto); c = q[tx[:, 0], tx[:, 1], :3]; suja = polpa & mancha(c)
    if longe: suja &= np.hypot(em[:, 0] - cabo[0], em[:, 1] - cabo[1]) > longe
    if not suja.any(): print('[frutas] %s: nenhuma mancha' % nome); continue
    k1 = kdtree.KDTree(int(suja.sum())); [k1.insert(p, n) for n, p in enumerate(em[suja])]; k1.balance()
    perto = np.flatnonzero(polpa); perto = perto[np.array([k1.find(em[n])[2] for n in perto]) < .010]; dist = np.array([k1.find(em[n])[2] for n in perto])
    troca, limpa = perto[dist < .0025], perto[dist >= .0035][::7]
    k2 = kdtree.KDTree(len(limpa)); [k2.insert(em[n], j) for j, n in enumerate(limpa)]; k2.balance(); cl = c[limpa]
    for n in troca:
        v = k2.find_n(em[n], 48); p = 1 / (np.array([z[2] for z in v]) + .001); q[tx[n, 0], tx[n, 1], :3] = (cl[[z[1] for z in v]] * p[:, None]).sum(0) / p.sum()
    print('[frutas] %s: mancha de %d pontos em %s (cm), %d repintados' % (nome, suja.sum(), (em[suja].mean(0) * 100).round(1), len(troca)))
i = bpy.data.images.new('cor', w, h, alpha=True); i.colorspace_settings.name = 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED'
i.pixels.foreach_set(q.ravel()); i.filepath_raw = RES + 'frutas_cor.png'; i.file_format = 'PNG'; i.save(); print('[frutas] pintura %d x %d' % (w, h))

if '--' in sys.argv and sys.argv[-1] != '--':
    nova = bpy.data.images.load(RES + 'frutas_cor.png'); nova.alpha_mode = 'NONE'
    for t in vistas[0].data.materials[0].node_tree.nodes:
        if t.type == 'TEX_IMAGE': t.image = nova
    sc = bpy.context.scene; x = 0
    for p in vistas + leves: X = pontos(p.data); p.location = (x - X[:, 0].min(), 0, 0); x += np.ptp(X[:, 0]) + .04
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = x + .04; sc.world = bpy.data.worlds.new('w')
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'; sc.render.resolution_x = 2400; sc.render.resolution_y = 560; sc.view_settings.view_transform = 'Standard'
    for ang, nm in ((90, 'lado'), (38, 'cima')):
        a = math.radians(ang); d = Vector((0, -math.sin(a), math.cos(a))); cam.location = Vector((x / 2 - .02, 0, .1)) + d * 5; cam.rotation_euler = (a, 0, 0); sc.render.filepath = sys.argv[-1].replace('.png', '-%s.png' % nm); bpy.ops.render.render(write_still=True)
