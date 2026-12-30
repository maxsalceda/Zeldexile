"""O antebraço e a mão do Pai Justino, tirados da mão esculpida por código do Kaya (só leitura do kaya.fbx) e guardados em justino_mao.npz, numa mão só,
em eixos próprios: X do cotovelo para a mão, S para o lado do polegar, N para a palma; origem na junta do punho, em metros do Kaya. As duas mãos usam a mesma.
Roda uma vez:  blender -b --python mao_modelo.py -- <pasta com justino.blend e justino_cor.png já montados>
Guarda três malhas (perto, média, longe), os pesos dos dedos, as juntas, o lugar na textura (nos vãos que a pele antiga dos braços deixa) e os
desenhos da pele (unha, dobra dos nós, linha da palma) como razão sobre o tom de base."""
import os, sys
import bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
AQ = os.path.dirname(os.path.abspath(__file__)); RAIZ = os.path.abspath(os.path.join(AQ, '..', '..', '..')); pasta = sys.argv[sys.argv.index('--') + 1]; SK = os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned'); uni = lambda v: np.asarray(v, float) / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-15)
ESC = .91; TRIS = (4300, 1100, 300)
def suave(a, b, x): t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.join(SK, 'kaya.fbx')); o = bpy.data.objects['Kaya_Corpo']; ro = next(x for x in bpy.data.objects if x.type == 'ARMATURE'); me = o.data; Mw = np.array(ro.matrix_world); osso = lambda n: Mw[:3, :3] @ np.array(ro.data.bones[n].head_local) + Mw[:3, 3]
Mo = np.array(o.matrix_world); P = np.array([v.co[:] for v in me.vertices]) @ Mo[:3, :3].T + Mo[:3, 3]; F = np.array([p.vertices[:] for p in me.polygons]); mat = np.array([p.material_index for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2)
e, p = osso('LeftForeArm'), osso('LeftHand'); X = uni(p - e); S = osso('LeftHandIndex1') - osso('LeftHandPinky1'); S = uni(S - X * (S @ X)); N = np.cross(X, S); R = np.stack([X, S, N]); Lk = np.linalg.norm(p - e); Q = (P - p) @ R.T
print('[mao] polegar na palma', (R @ (osso('LeftHandThumb4') - p)).round(3), 'antebraço', round(Lk, 4))
C = Q[F].mean(1); k = (P[F][:, :, 0].min(1) > .2) & (C[:, 0] > -Lk * .86) & (np.linalg.norm(C[:, 1:], axis=1) < .12); usa, nf = np.unique(F[k], return_inverse=True); nf = nf.reshape(-1, 3); Q = Q[usa]; uv, mat = uv[k], mat[k]
W0 = np.zeros((len(P), len(o.vertex_groups))); nomes = [g.name for g in o.vertex_groups]
for v in me.vertices:
    for g in v.groups: W0[v.index, g.group] = g.weight
W0 = W0[usa]; DED = ('Pinky', 'Ring', 'Middle', 'Index', 'Thumb'); W = np.zeros((len(Q), 16))        # 0 a 14: três ossos de cada dedo, do mindinho ao polegar; 15: a mão
for j, n in enumerate(nomes):
    w = W0[:, j]
    if not n.startswith('Left') or w.max() == 0: continue
    d = next((i for i, q in enumerate(DED) if q in n and 'Hand' in n), None)
    if d is None: W[:, 15] += w; continue
    z = int(next(c for c in n if c.isdigit())); b = min(z, 3) - 1
    if n.endswith('Half'): W[:, d * 3 + b] += w * .5; W[:, d * 3 + b - 1 if b else 15] += w * .5
    else: W[:, d * 3 + b] += w
W /= np.maximum(W.sum(1, keepdims=True), 1e-9); J = np.array([[R @ (osso('LeftHand%s%d' % (d, i)) - p) for i in (1, 2, 3, 4)] for d in DED])
# a ponta de verdade do dedo passa da última junta
for d in range(5): u = uni(J[d, 3] - J[d, 2]); q = W[:, d * 3 + 2] > .8; J[d, 3] = J[d, 2] + u * ((Q[q] - J[d, 2]) @ u).max()
# mais velho e mais magro: a falange afina, o nó fica
base = Q.copy(); D = np.zeros_like(Q)
for d in range(5):
    for i in range(3):
        a, b = J[d, i], J[d, i + 1]; u = b - a; c = np.linalg.norm(u); u /= c; t = (Q - a) @ u / c; w = W[:, d * 3 + i] * suave(-.1, .15, t); r = Q - a - ((Q - a) @ u)[:, None] * u; no = np.exp(-(np.minimum(np.abs(t), np.abs(1 - t) if i < 2 else 9) / .20) ** 2); f = (-.115 + .125 * no) if d < 4 else (-.08 + .10 * no); D += r * (f * w * (1 if i or d == 4 else suave(.25, .6, t)))[:, None]
Q = Q + D
rz_ = [np.linalg.norm((q_ := Q[W[:, d * 3 + 1] > .8] - J[d, 1]) - (q_ @ (u_ := uni(J[d, 2] - J[d, 1])))[:, None] * u_, axis=1) for d in range(4)]; GR_ = float(np.mean([np.median(x) for x in rz_])); print('[mao] raio do dedo mm', round(GR_ * ESC * 1000, 2))
def nova(nm, V, T, U=None):
    m = bpy.data.meshes.new(nm); m.from_pydata(V.tolist(), [], T.tolist()); x = bpy.data.objects.new(nm, m); bpy.context.scene.collection.objects.link(x)
    if U is not None: m.uv_layers.new(name='UVMap').data.foreach_set('uv', U.astype(np.float32).ravel())
    m.polygons.foreach_set('use_smooth', np.ones(len(T), bool)); m.update(); return x
alta = nova('alta', Q, nf); bpy.ops.object.select_all(action='DESELECT'); alta.select_set(True); bpy.context.view_layer.objects.active = alta; arvK = BVHTree.FromPolygons(Q.tolist(), nf.tolist()); Nk = np.zeros((len(Q), 3)); q = np.cross(Q[nf[:, 1]] - Q[nf[:, 0]], Q[nf[:, 2]] - Q[nf[:, 0]]); [np.add.at(Nk, nf[:, i], q) for i in range(3)]; Nk = uni(Nk)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=2e-5); bpy.ops.object.mode_set(mode='OBJECT')
g = alta.vertex_groups.new(name='fino'); VV = np.array([v.co[:] for v in alta.data.vertices]); imp = np.clip(.45 + .55 * suave(-.02, .10, VV[:, 0]), 0, 1); [g.add([i], float(w), 'REPLACE') for i, w in enumerate(imp)]
def reduz(ob, alvo, grupo=None):
    m = ob.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, alvo / len(ob.data.polygons)); m.use_collapse_triangulate = True
    if grupo: m.vertex_group = grupo; m.vertex_group_factor = 1.5; m.invert_vertex_group = False
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob; bpy.ops.object.modifier_apply(modifier='d')
tot = len(alta.data.polygons); alta.vertex_groups.clear(); reduz(alta, TRIS[0]); print('[mao] triângulos', tot, '->', len(alta.data.polygons))
# cartas: dorso, palma e antebraço
m = alta.data; V = np.array([v.co[:] for v in m.vertices]); T = np.array([f.vertices[:] for f in m.polygons]); fn = uni(np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])); c = V[T].mean(1)
import mathutils
kd = mathutils.kdtree.KDTree(len(base)); [kd.insert(x, i) for i, x in enumerate(Q)]; kd.balance(); dono = np.array([kd.find(x)[1] for x in V]); Wv = W[dono]
pol = Wv[:, 12:15].sum(1)[T].mean(1) > .5; alvo_n = np.where(pol[:, None], uni(np.array((0, -.55, .85))), np.array((0, 0, 1.))); lado = (fn * alvo_n).sum(1) + .10; carta = np.where(c[:, 0] < .012, 2, np.where(lado > 0, 1, 0))
viz = {}
for i, t in enumerate(T):
    for a in range(3): viz.setdefault(tuple(sorted((t[a], t[(a + 1) % 3]))), []).append(i)
ar = np.array([v for v in viz.values() if len(v) == 2])
viz_t = [[] for _ in T]; [(viz_t[a].append(b), viz_t[b].append(a)) for a, b in ar]
for _ in range(40):        # fronteira lisa, sem ilhas de um triângulo
    mudou = 0
    for i in np.where(carta < 2)[0]:
        q = [carta[x] for x in viz_t[i] if carta[x] < 2]
        if sum(x != carta[i] for x in q) >= 2: carta[i] = 1 - carta[i]; mudou += 1
    for i in np.where(carta == 2)[0]:
        if sum(carta[x] != 2 for x in viz_t[i]) >= 2: carta[i] = 0 if fn[i, 2] < 0 else 1; mudou += 1
    if not mudou: break
m.uv_layers.new(name='UVMap')
for ed in m.edges:
    f = viz[tuple(sorted(ed.vertices))]; ed.use_seam = len(f) == 2 and (carta[f[0]] != carta[f[1]] or carta[f[0]] == 2 and (c[f[0], 2] * c[f[1], 2] < 0 and c[f[0], 1] < 0))
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=.01); bpy.ops.object.mode_set(mode='OBJECT'); U = np.array([l.uv[:] for l in m.uv_layers[0].data]).reshape(-1, 3, 2)
# ilhas de verdade na UV
pai = np.arange(len(T))
def rz(a):
    while pai[a] != a: pai[a] = pai[pai[a]]; a = pai[a]
    return a
for f in viz.values():
    if len(f) == 2:
        a, b = f; comum = [v for v in T[a] if v in T[b]]
        if all(np.linalg.norm(U[a][list(T[a]).index(v)] - U[b][list(T[b]).index(v)]) < 1e-5 for v in comum): pai[rz(a)] = rz(b)
il = np.array([rz(i) for i in range(len(T))]); ids, n_ = np.unique(il, return_counts=True); print('[mao] ilhas', [(int(n), int(carta[il == i][0])) for i, n in zip(ids, n_)])
# ------------------------------------------------------------------ lugar na textura
img = bpy.data.images.load(os.path.join(pasta, 'justino_cor.png')); WW, HH = img.size; px = np.array(img.pixels[:], np.float32).reshape(HH, WW, 4)[..., :3]; GR = 2
def raster(t, pad=0.):
    lo = np.floor(t.min(0) - pad).astype(int); hi = np.ceil(t.max(0) + pad).astype(int); xx, yy = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); a, b, c_ = t; dt = (b[0] - a[0]) * (c_[1] - a[1]) - (c_[0] - a[0]) * (b[1] - a[1])
    if abs(dt) < 1e-9: return None
    x, y = xx + .5, yy + .5; w1 = ((x - a[0]) * (c_[1] - a[1]) - (c_[0] - a[0]) * (y - a[1])) / dt; w2 = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / dt; w0 = 1 - w1 - w2; B = np.stack([w0, w1, w2], -1); al = np.array([np.linalg.norm(c_ - b), np.linalg.norm(a - c_), np.linalg.norm(b - a)]); alt = abs(dt) / np.maximum(al, 1e-9); k = (B * alt).min(-1) > -max(pad, .5); return yy[k], xx[k], B[k], -(B * alt).min(-1)[k]
with bpy.data.libraries.load(os.path.join(pasta, 'justino.blend')) as (a, b): b.objects = ['justino', 'justino_lod1', 'justino_lod2', 'mor']
rj = next(x for x in b.objects if x.type == 'ARMATURE'); h = lambda n: np.array(rj.data.bones[n].head_local); ocupa = np.zeros((HH // GR, WW // GR), bool); ocupa[:, WW // 2 // GR - 2:] = True
for x in b.objects:
    if x.type != 'MESH': continue
    mj = x.data; pj = np.array([v.co[:] for v in mj.vertices]); fj = np.array([f.vertices[:] for f in mj.polygons]); uj = np.array([l.uv[:] for l in mj.uv_layers['UVMap'].data]).reshape(-1, 3, 2); cj = pj[fj].mean(1); um = uj.mean(1); cr = px[np.clip((um[:, 1] * HH).astype(int), 0, HH - 1), np.clip((um[:, 0] * WW).astype(int), 0, WW - 1)]; tira = np.zeros(len(fj), bool)
    for i in ('Left', 'Right'): d = uni(h(i + 'Hand') - h(i + 'ForeArm')); s = (cj - h(i + 'ForeArm')) @ d; tira |= (s > .024) & (np.abs(cj[:, 0]) > .2) & (np.linalg.norm(cj - h(i + 'ForeArm') - s[:, None] * d, axis=1) < .16) & (cj[:, 2] > .7)
    tira &= (cr[:, 0] < .5) & (cr[:, 0] > cr[:, 2] * 1.25)
    for t in uj[~tira] * (WW / GR, HH / GR):
        r = raster(t, 1.5)
        if r is not None: ok = (r[0] >= 0) & (r[0] < ocupa.shape[0]) & (r[1] >= 0) & (r[1] < ocupa.shape[1]); ocupa[r[0][ok], r[1][ok]] = True
def cabe(mask, onde):
    f = np.fft.rfft2(onde.astype(float)); s = onde.shape; g = np.fft.rfft2(mask[::-1, ::-1].astype(float), s); r = np.fft.irfft2(f * g, s); a, b_ = mask.shape; ok = np.zeros(s, bool); ok[:s[0] - a + 1, :s[1] - b_ + 1] = r[a - 1:, b_ - 1:] < .5; return np.argwhere(ok)
def densidade(i): q = il == i; a = np.linalg.norm(np.cross(V[T[q, 1]] - V[T[q, 0]], V[T[q, 2]] - V[T[q, 0]]), axis=1).sum() * ESC ** 2 * 1e6; u_ = U[q]; b_ = np.abs((u_[:, 1, 0] - u_[:, 0, 0]) * (u_[:, 2, 1] - u_[:, 0, 1]) - (u_[:, 2, 0] - u_[:, 0, 0]) * (u_[:, 1, 1] - u_[:, 0, 1])).sum(); return np.sqrt(a / b_)
Upx = np.zeros_like(U)
for i in sorted(ids, key=lambda i: (carta[il == i][0] == 2, -(il == i).sum())):
    q = il == i; k0 = densidade(i); feito = False
    for dens in (np.arange(2.1, .7, -.1) if carta[q][0] != 2 else np.arange(1.0, .45, -.1)):
        for giro in range(0, 180, 15):
            a = np.radians(giro); u_ = U[q].reshape(-1, 2) @ np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]]).T * k0 * dens; u_ -= u_.min(0) - 6; t_ = u_.reshape(-1, 3, 2); sz = (np.ceil(u_.max(0) / GR) + 4).astype(int); mk = np.zeros((sz[1], sz[0]), bool)
            for t in t_ / GR:
                r = raster(t, 1.6)
                if r is not None: ok = (r[0] >= 0) & (r[1] >= 0) & (r[0] < sz[1]) & (r[1] < sz[0]); mk[r[0][ok], r[1][ok]] = True
            onde = cabe(mk, ocupa)
            if len(onde): y0, x0 = onde[0]; ocupa[y0:y0 + mk.shape[0], x0:x0 + mk.shape[1]] |= mk; Upx[q] = t_ + (x0 * GR, y0 * GR); feito = True; print('[mao] ilha', int(q.sum()), 'carta', int(carta[q][0]), 'px/mm', round(float(dens), 2), 'giro', giro, 'em', (int(x0 * GR), int(y0 * GR)), 'tamanho', (int(sz[0] * GR), int(sz[1] * GR))); break
        if feito: break
    assert feito, 'não coube'
m.uv_layers[0].data.foreach_set('uv', (Upx / (WW, HH)).astype(np.float32).ravel())
# ------------------------------------------------------------------ desenho da pele, tirado da mão do Kaya
tk = bpy.data.images.load(os.path.join(SK, 'kaya_maos_cor.png')); wk, hk = tk.size; ck = np.array(tk.pixels[:], np.float32).reshape(hk, wk, 4)[..., :3]; med = np.median(ck[::4, ::4].reshape(-1, 3), 0); T_ = []
for i, t in enumerate(Upx):
    r = raster(t, 3.)
    if r is not None: T_.append(np.column_stack([r[0], r[1], r[2] @ V[T[i]], r[3], np.full(len(r[0]), i)]))
T_ = np.concatenate(T_); T_ = T_[np.argsort(T_[:, 5], kind='stable')]; _, k = np.unique(T_[:, 0] * 100000 + T_[:, 1], return_index=True); T_ = T_[k]; razao = np.ones((len(T_), 3)); palma = np.zeros(len(T_)); ded = np.zeros((len(T_), 16))
for a, r in enumerate(T_):
    x, nn, i, _ = arvK.find_nearest(Vector(r[2:5]))
    if i is None: continue
    w = np.clip(np.linalg.lstsq(np.vstack([Q[nf[i]].T, np.ones(3) * .3]), np.append(x, .3), rcond=None)[0], 0, 1); w /= w.sum(); palma[a] = w @ Nk[nf[i]][:, 2]; ded[a] = w @ W[nf[i]]
    if mat[i] == 2: u_ = w @ uv[i]; razao[a] = ck[int(np.clip(u_[1] * hk, 0, hk - 1)), int(np.clip(u_[0] * wk, 0, wk - 1))] / med
print('[mao] texels', len(T_), 'razão p1/50/99', np.percentile(razao, (1, 50, 99), axis=0).round(2).tolist())
S_ = {}
for n in range(3):
    if n: reduz(alta, TRIS[n])
    m = alta.data; V = np.array([v.co[:] for v in m.vertices]); T = np.array([f.vertices[:] for f in m.polygons]); w = np.zeros((len(V), 16)); nn = np.zeros((len(V), 3))
    for i, x in enumerate(V): q, _, f, _ = arvK.find_nearest(Vector(x)); b_ = np.clip(np.linalg.lstsq(np.vstack([Q[nf[f]].T, np.ones(3) * .3]), np.append(q, .3), rcond=None)[0], 0, 1); b_ /= b_.sum(); w[i] = b_ @ W[nf[f]]; nn[i] = b_ @ Nk[nf[f]]
    S_.update({'P%d' % n: V.astype(np.float32), 'F%d' % n: T, 'W%d' % n: w.astype(np.float32), 'N%d' % n: uni(nn).astype(np.float32), 'U%d' % n: np.array([l.uv[:] for l in m.uv_layers[0].data], np.float32).reshape(-1, 3, 2)}); print('[mao] malha', n, len(V), len(T))
np.savez_compressed(os.path.join(AQ, 'justino_mao.npz'), J=J, L=Lk, grosso=GR_, esc=ESC, tx=T_[:, :5].astype(np.float32), razao=razao.astype(np.float32), palma=palma.astype(np.float32), ded=ded.astype(np.float32), tam=np.array((WW, HH)), **S_)
print('[mao] juntas mm', (J * 1000).round().astype(int).tolist()); V = S_['P0']
for x in (-.18, -.15, -.12, -.09, -.06, -.04, -.02, -.01, 0, .01, .02, .04, .06): q = V[np.abs(V[:, 0] - x) < .006]; print('[mao] corte', x, 'S', (q[:, 1].min() * 1000 * ESC).round(1), (q[:, 1].max() * 1000 * ESC).round(1), 'N', (q[:, 2].min() * 1000 * ESC).round(1), (q[:, 2].max() * 1000 * ESC).round(1))
