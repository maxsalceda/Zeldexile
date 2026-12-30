"""Jura de Guaraci: a espada do Meshy (Art/Espadas/jura_de_guaraci.glb) reduzida, com a cor por ponto como toda arma do jogo (TravelGear), a pega na origem e a ponta em +Z.
  bash Tools/Espadas/refaz.sh   -> Resources/Models/Props/jura_de_guaraci.bytes
Formato (TravelGear.Modelled): int pontos, int triângulos; pontos (3 float, m); cores (4 byte: r, g, b, metal); triângulos (3 int)."""
import bpy, bmesh, sys, numpy as np
R = 'D:/19 - Zeldexile'
# 1,2 m do pomo à ponta (o dono: "12cv de altura"). PEGA é onde fica o meio do punho direito, em unidades do modelo. FINO afina o punho até o raio que a mão fecha (17 mm).
# GROSSO: faces depois da redução, antes de dividir as que cruzam o contorno do desenho até FIO (m).
GROSSO, ALTO, PEGA, FINO, FIO = 56000, 1.2, -.645, .84, .0019
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=R + '/Art/Espadas/jura_de_guaraci.glb')
o = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]; bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
im = {i.name: i for i in bpy.data.images if i.size[0]}
def pixels(i): w, h = i.size; p = np.empty(w * h * 4, np.float32); i.pixels.foreach_get(p); return p.reshape(h, w, 4)
cor, rm = pixels(im['Image_0']), pixels(im['Image_1'])
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(o.data); bm.free()
d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, GROSSO / len(o.data.polygons)); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
# As chamas douradas correm por faces grandes e lisas: cada aresta que cruza uma mudança de cor se divide até o fio ficar fino.
hh, ww = cor.shape[:2]; bm = bmesh.new(); bm.from_mesh(o.data); luz = bm.loops.layers.uv.active; escala = ALTO / 1.902
for volta in range(6):
    ed = [e for e in bm.edges if e.link_loops and e.verts[0].co.z > -.42 and e.calc_length() * escala > FIO]; q = np.array([[*l[luz].uv, *l.link_loop_next[luz].uv] for l in (e.link_loops[0] for e in ed)])
    k = np.linspace(0, 1, 9)[None, :, None]; w = q[:, None, :2] * (1 - k) + q[:, None, 2:] * k
    am = cor[np.clip((w[..., 1] * hh).astype(int), 0, hh - 1), np.clip((w[..., 0] * ww).astype(int), 0, ww - 1), :3]; salto = np.ptp(am, axis=1).max(1)
    corta = [e for e, x in zip(ed, salto) if x > .3]
    if not corta: break
    bmesh.ops.subdivide_edges(bm, edges=corta, cuts=1); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    print('[jura] volta %d: %d arestas, %d faces' % (volta, len(corta), len(bm.faces)))
bm.to_mesh(o.data); bm.free()
m = o.data; m.use_auto_smooth = True; m.auto_smooth_angle = np.radians(35); m.polygons.foreach_set('use_smooth', np.ones(len(m.polygons), bool)); m.calc_normals_split()
nl = len(m.loops); lv = np.empty(nl, int); m.loops.foreach_get('vertex_index', lv); uv = np.empty(nl * 2); m.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
ln = np.empty(nl * 3); m.loops.foreach_get('normal', ln); ln = ln.reshape(-1, 3); X = np.empty(len(m.vertices) * 3); m.vertices.foreach_get('co', X); X = X.reshape(-1, 3)
def le(p, u):
    h, w = p.shape[:2]; s = 0
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1): s = s + p[np.clip((u[:, 1] * h).astype(int) + dy, 0, h - 1), np.clip((u[:, 0] * w).astype(int) + dx, 0, w - 1), :3] / 9
    return s
centro = uv.reshape(-1, 3, 2).mean(1).repeat(3, 0); dentro = uv * .85 + centro * .15     # um pouco para dentro da face: na costura, a cor vazaria da ilha vizinha
C = le(cor, dentro); metal = le(rm, dentro)[:, 2]
_, a, inv = np.unique(np.c_[lv, np.round(ln * 40).astype(int)], axis=0, return_index=True, return_inverse=True); inv = inv.ravel(); n = len(a); k = np.bincount(inv, minlength=n)
Cv = np.stack([np.bincount(inv, C[:, j], n) / k for j in range(3)], 1)
P0 = X[lv[a]]; esc = ALTO / (X[:, 2].max() - X[:, 2].min()); punho = np.clip((-.565 - P0[:, 2]) / .02, 0, 1) * np.clip((P0[:, 2] + .875) / .02, 0, 1)
P = (P0 - [0, 0, PEGA]) * esc; P[:, :2] *= (1 - (1 - FINO) * punho)[:, None]
# o brilho de metal (GearSurface.cginc: 0,30 fosco, 0,86 polido): lâmina e guarda claras, chama dourada, corda e fio fosco
s = Cv.max(1) - Cv.min(1); claro = Cv.min(1) > .5; ouro = (Cv[:, 0] > .62) & (Cv[:, 2] < Cv[:, 0] * .75) & (Cv[:, 1] > Cv[:, 0] * .66)
al = np.where(ouro, .80, np.where(claro & (s < .22), .74, .12))
P = P * [-1, 1, 1]; T = inv.reshape(-1, 3)[:, ::-1]; Q = np.c_[np.clip(Cv, 0, 1), al]
saida = R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Props/jura_de_guaraci.bytes'
with open(saida, 'wb') as f: np.array([n, len(T)], '<i4').tofile(f); P.astype('<f4').tofile(f); (np.clip(Q, 0, 1) * 255 + .5).astype('u1').tofile(f); T.astype('<i4').tofile(f)
raio = np.hypot(*P[np.abs(P[:, 2]) < .03][:, :2].T); lam = P[(P[:, 2] > .2) & (P[:, 2] < .7)]
print('[jura] %d pontos, %d faces, de %.3f a %.3f m; metal do Meshy %.2f; raio na pega %.1f mm; lâmina %.0f x %.0f mm; guarda %.0f mm; dourado %.0f%%, claro %.0f%%' % (n, len(T), P[:, 2].min(), P[:, 2].max(), metal.mean(), 1e3 * np.median(raio), 1e3 * np.ptp(lam[:, 0]), 1e3 * np.ptp(lam[:, 1]), 1e3 * np.ptp(P[:, 0]), 100 * ouro.mean(), 100 * claro.mean()))
