"""Baú do herói: o modelo do Meshy (Art/Bau/bau_do_heroi.glb, que vem com a tampa aberta) reduzido, com a tampa separada e fechada em torno da dobradiça.
  bash Tools/Bau/refaz.sh [pasta das provas]   -> Resources/Models/Props/bau_do_heroi.bytes e bau_do_heroi_cor.png (alfa: metal)
Formato (HeroChest.cs), frente em +Z, chão em y = 0: eixo da dobradiça (2 float: y, z) e abertura (float, graus); depois corpo e tampa (fechada, em torno do eixo), cada um com
int pontos, int triângulos, pontos (3 float), normais (3 float), uv (2 float), triângulos (3 int)."""
import bpy, bmesh, sys, os, numpy as np, math
R = 'D:/19 - Zeldexile'; RES = R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Props/'
FACES, LARGO = 34000, 1.08      # triângulos ao todo; largura com as alças (m)
CORTE, FUNDO = -.019, .2        # o corte entre corpo e tampa, só atrás (y > FUNDO), em unidades do modelo
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=R + '/Art/Bau/bau_do_heroi.glb')
o = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]; bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
def pixels(i): w, h = i.size; p = np.empty(w * h * 4, np.float32); i.pixels.foreach_get(p); return p.reshape(h, w, 4)
im = {i.name: i for i in bpy.data.images if i.size[0]}; cor, rm = pixels(im['Image_0']), pixels(im['Image_1'])
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(o.data); bm.free()
d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, FACES / len(o.data.polygons)); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')

def metade(tampa):
    bm = bmesh.new(); bm.from_mesh(o.data); uv = bm.loops.layers.uv.active
    atras = [f for f in bm.faces if max(v.co.y for v in f.verts) > FUNDO]
    geo = set(atras) | {e for f in atras for e in f.edges} | {v for f in atras for v in f.verts}
    bmesh.ops.bisect_plane(bm, geom=list(geo), dist=1e-6, plane_co=(0, 0, CORTE), plane_no=(0, 0, 1))
    def em_cima(f): c = f.calc_center_median(); return c.z > CORTE and c.y > FUNDO
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if em_cima(f) != tampa], context='FACES')
    borda = [e for e in bm.edges if e.is_boundary and all(abs(v.co.z - CORTE) < 1e-4 for v in e.verts)]
    antigas = set(bm.faces); bmesh.ops.holes_fill(bm, edges=borda, sides=0); novas = [f for f in bm.faces if f not in antigas]
    for f in novas:                          # a tampa do corte leva a cor de quem está ao lado
        viz = [l for e in f.edges for l in e.link_loops if l.face in antigas]; u = viz[0][uv].uv.copy() if viz else None
        for l in f.loops:
            if u: l[uv].uv = u
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    # restos soltos do corte, menores que um prego
    vistos, ilhas = set(), []
    for f in bm.faces:
        if f in vistos: continue
        pilha, ilha = [f], []; vistos.add(f)
        while pilha:
            g = pilha.pop(); ilha.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h not in vistos: vistos.add(h); pilha.append(h)
        ilhas.append(ilha)
    maior = max(map(len, ilhas)); lixo = [f for i in ilhas if len(i) < maior * .004 for f in i]
    if lixo: bmesh.ops.delete(bm, geom=lixo, context='FACES')
    m = bpy.data.meshes.new('t' if tampa else 'c'); bm.to_mesh(m); bm.free(); n = bpy.data.objects.new(m.name, m); bpy.context.collection.objects.link(n)
    print('[bau] %s: %d faces, %d ilhas, %d faces de restos' % ('tampa' if tampa else 'corpo', len(m.polygons), len(ilhas), len(lixo))); return n
def pontos(m): X = np.empty(len(m.vertices) * 3); m.vertices.foreach_get('co', X); return X.reshape(-1, 3)
corpo, tampa = metade(False), metade(True); C, L = pontos(corpo.data), pontos(tampa.data)

# Quanto a tampa está aberta: o lado de fora dela, que é o plano mais largo.
m = tampa.data; m.calc_loop_triangles(); A = np.array([p.area for p in m.polygons]); N = np.array([p.normal for p in m.polygons]); k = (np.abs(N[:, 0]) < .05) & (N[:, 1] > .8)
g = np.arctan2(N[k, 2], N[k, 1]); h, b = np.histogram(g, 400, (-.5, .1), weights=A[k]); pico = b[h.argmax()]; q = np.abs(g - pico) < .02; tomba = np.average(g[q], weights=A[k][q]); abre = math.pi / 2 - tomba
n = np.array([math.cos(tomba), math.sin(tomba)]); a = np.array([-n[1], n[0]])          # (y, z): para fora e ao longo da tampa
def meio(P): return (np.abs(P[:, 0]) > .22) & (np.abs(P[:, 0]) < .34)                     # entre o brasão e as dobradiças
l, c = L[meio(L)][:, 1:], C[meio(C)][:, 1:]
l = l[(l @ a) < (l @ a).min() + .83]                                                      # sem o fecho
borda_z = np.percentile(c[c[:, 0] > .2][:, 1], 99.5); atras_y = np.percentile(c[:, 0], 99.5); frente_y = np.percentile(c[(c[:, 1] > -.1)][:, 0], .5)
la, ln = (l @ a).min(), np.percentile((l @ n)[(l @ a) < (l @ a).min() + .05], .5); la2 = (l @ a).max()
folga = ((atras_y - frente_y) - (la2 - la)) / 2
# fechada: ao longo -> -y, para fora -> +z, a borda encostada na do corpo
G = np.array([-a, n]); t = np.array([atras_y - folga + la, borda_z - ln + .001]); eixo = np.linalg.solve(np.eye(2) - G, t)
print('[bau] aberta %.1f graus; corpo de %.3f a %.3f, tampa com %.3f; borda em z %.3f; dobradiça em y %.3f z %.3f' % (math.degrees(abre), frente_y, atras_y, la2 - la, borda_z, *eixo))
esc = LARGO / np.ptp(np.r_[C, L][:, 0]); x0 = (C[:, 0].min() + C[:, 0].max()) / 2; y0 = (frente_y + atras_y) / 2; z0 = C[:, 2].min()
def unity(P): return np.c_[-(P[:, 0] - x0), P[:, 2] - z0, -(P[:, 1] - y0)] * esc
Lf = np.c_[L[:, 0], (L[:, 1:] - eixo) @ G.T + eixo]
ex = np.array([(eixo[1] - z0) * esc, -(eixo[0] - y0) * esc])
def grava(f, ob, P, gira):
    m = ob.data; m.use_auto_smooth = True; m.auto_smooth_angle = math.radians(38); m.polygons.foreach_set('use_smooth', np.ones(len(m.polygons), bool)); m.calc_normals_split(); nl = len(m.loops)
    lv = np.empty(nl, int); m.loops.foreach_get('vertex_index', lv); uv = np.empty(nl * 2); m.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); ln = np.empty(nl * 3); m.loops.foreach_get('normal', ln); ln = ln.reshape(-1, 3)
    if gira: ln = np.c_[ln[:, 0], ln[:, 1:] @ G.T]
    ln = np.c_[-ln[:, 0], ln[:, 2], -ln[:, 1]]
    _, i, inv = np.unique(np.c_[lv, np.round(ln * 60).astype(int), np.round(uv * 8192).astype(int)], axis=0, return_index=True, return_inverse=True); T = inv.ravel().reshape(-1, 3)[:, ::-1]
    np.array([len(i), len(T)], '<i4').tofile(f); P[lv[i]].astype('<f4').tofile(f); ln[i].astype('<f4').tofile(f); uv[i].astype('<f4').tofile(f); T.astype('<i4').tofile(f); return len(i), len(T)
with open(RES + 'bau_do_heroi.bytes', 'wb') as f:
    np.array([*ex, math.degrees(abre)], '<f4').tofile(f); Pc = unity(C); print('[bau] corpo', grava(f, corpo, Pc, False)); Pt = unity(Lf); print('[bau] tampa', grava(f, tampa, Pt - [0, *ex], True))
print('[bau] corpo %s a %s; fechado até %.3f m; eixo y %.3f z %.3f' % (Pc.min(0).round(3), Pc.max(0).round(3), Pt[:, 1].max(), *ex))
i = bpy.data.images.new('cor', cor.shape[1], cor.shape[0], alpha=True); q = cor.copy(); q[..., 3] = np.clip(rm[..., 2], .004, 1); i.alpha_mode = 'CHANNEL_PACKED'; i.pixels.foreach_set(q.ravel()); i.filepath_raw = RES + 'bau_do_heroi_cor.png'; i.file_format = 'PNG'; i.save()
print('[bau] metal médio %.2f' % rm[..., 2].mean())
