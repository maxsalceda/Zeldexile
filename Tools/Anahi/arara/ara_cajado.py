"""Cajado da Arara-azul: a malha do Meshy (Art/Anahi/arara/cajado.glb) reduzida, com a cor por ponto como toda arma do jogo (TravelGear), a pega na origem e a cabeça em +Z.
  blender -b --factory-startup -P Tools/Anahi/arara/ara_cajado.py   -> Resources/Models/Props/cajado_arara.bytes
Formato: int pontos, int triângulos; pontos (3 float, m); cores (4 byte: r, g, b, metal); triângulos (3 int)."""
import bpy, bmesh, numpy as np
R = 'D:/19 - Zeldexile'; ALVO, ESC, PEGA = 90000, .95, -.12
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=R + '/Art/Anahi/arara/cajado.glb'); o = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]; bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
im = {i.name: i for i in bpy.data.images if i.size[0]}
def pixels(i): w, h = i.size; p = np.empty(w * h * 4, np.float32); i.pixels.foreach_get(p); return p.reshape(h, w, 4)
cor, rm = pixels(im['Image_0']), pixels(im['Image_1'])
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(o.data); bm.free()
d = o.modifiers.new('d', 'DECIMATE'); d.ratio = ALVO / len(o.data.polygons); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d'); m = o.data; m.use_auto_smooth = True; m.auto_smooth_angle = np.radians(42); m.polygons.foreach_set('use_smooth', np.ones(len(m.polygons), bool)); m.calc_normals_split()
nl = len(m.loops); lv = np.empty(nl, int); m.loops.foreach_get('vertex_index', lv); uv = np.empty(nl * 2); m.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); ln = np.empty(nl * 3); m.loops.foreach_get('normal', ln); ln = ln.reshape(-1, 3); X = np.empty(len(m.vertices) * 3); m.vertices.foreach_get('co', X); X = X.reshape(-1, 3)
def le(p, u, r):
    h, w = p.shape[:2]; s = 0
    for dx in (-r, 0, r):
        for dy in (-r, 0, r): s = s + p[np.clip((u[:, 1] * h).astype(int) + dy, 0, h - 1), np.clip((u[:, 0] * w).astype(int) + dx, 0, w - 1), :3] / 9
    return s
F = lv.reshape(-1, 3); centro = uv.reshape(-1, 3, 2).mean(1).repeat(3, 0); dentro = uv * .8 + centro * .2     # um pouco para dentro da face: na costura, a cor vazaria da ilha vizinha
C = le(cor, dentro, 2); metal = le(rm, dentro, 2)[:, 2]
# pontos partidos só onde a normal muda (arestas vivas); a cor é a média dos cantos
_, a, inv = np.unique(np.c_[lv, np.round(ln * 40).astype(int)], axis=0, return_index=True, return_inverse=True); inv = inv.ravel(); n = len(a); k = np.bincount(inv, minlength=n); Cv = np.stack([np.bincount(inv, C[:, j], n) / k for j in range(3)], 1); Mv = np.bincount(inv, metal, n) / k
ouro = (Cv[:, 0] > Cv[:, 2] * 1.15) & (Cv.max(1) > .3); al = np.where(ouro, .62, .22); srgb = np.clip(Cv, 0, 1); P = (X[lv[a]] - [0, 0, PEGA]) * ESC
# eixos do Unity: x, y, z do modelo -> x, z, y troca a mão; aqui o cajado fica deitado em +Z, então basta espelhar x
P = P * [-1, 1, 1]; T = inv.reshape(-1, 3)[:, ::-1]; Q = np.c_[srgb, al]
with open(R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Props/cajado_arara.bytes', 'wb') as f: np.array([n, len(T)], '<i4').tofile(f); P.astype('<f4').tofile(f); (np.clip(Q, 0, 1) * 255 + .5).astype('u1').tofile(f); T.astype('<i4').tofile(f)
print('[ara] cajado: %d pontos, %d faces, de %.2f a %.2f m; metal médio %.2f; raio na pega %.1f mm' % (n, len(T), P[:, 2].min(), P[:, 2].max(), metal.mean(), 1e3 * np.median(np.hypot(*P[np.abs(P[:, 2]) < .03][:, :2].T))))
