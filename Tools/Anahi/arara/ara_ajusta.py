"""Macacão da Arara-azul, passo 2: leva a malha reduzida para o corpo da Anahí (o de antes de an_porte.py, como toda roupa dela).
Primeiro por fatias (altura, centro e largura de tronco e pernas), depois a camada justa assenta na pele e o que pende vai junto.
  blender -b --factory-startup -P Tools/Anahi/arara/ara_ajusta.py -- [pasta da foto]"""
import bpy, sys, numpy as np
sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
ENT = A.OUT + '/arara'; unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9); ss = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(v, float) - a) / (b - a), 0, 1))
z_ = np.load(ENT + '/macacao_reduzida.npz'); X, F, UV = z_['X'], z_['F'], z_['UV']; X = X - [.061, 0, 0]                                   # o Meshy a deixou fora do centro por causa da faixa
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a53.blend'); O = bpy.data.objects; XB, FB = U.co(O['Anahi_Corpo']), U.tris(O['Anahi_Corpo'])[0]; XR, FR = U.co(O['Anahi_Rosto']), U.tris(O['Anahi_Rosto'])[0]; FR = FR[(XR[FR][:, :, 2].max(1) < 1.450)]; FB = np.vstack([FB, FR + len(XB)]); XB = np.vstack([XB, XR])      # o pescoço está na malha do rosto
def normais(P, F): n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); return unit(np.stack([np.bincount(F.ravel(), np.repeat(n[:, j], 3), len(P)) for j in range(3)], 1))
G, B = BVHTree.FromPolygons(X.tolist(), F.tolist()), BVHTree.FromPolygons(XB.tolist(), FB.tolist())
# ---- 1. fatias. As alturas que se correspondem: tornozelo, panturrilha, joelho, virilha, quadril, cintura, busto, ombro, gola
ZG = np.array([-.95, -.80, -.60, -.43, -.02, .10, .43, .62, .80, .945]); ZB = np.array([.085, .195, .350, .488, .790, .865, 1.070, 1.205, 1.335, 1.425])
def raio(T, p, a, ultimo=False, lim=.26):
    d = Vector((np.sin(a), -np.cos(a), 0)); q = Vector(p); t = 0; r = np.nan
    for _ in range(10):
        h = T.ray_cast(q + d * t, d, lim - t)
        if h[0] is None: break
        t += h[3] + 1e-5
        if h[1] @ d > 0:
            r = t
            if not ultimo: break
    return r
def suave(v, k=2):
    v = np.array(v, float); i = np.arange(len(v)); ok = np.isfinite(v); v = np.interp(i, i[ok], v[ok]); m = np.array([np.median(v[max(0, j - 2):j + 3]) for j in i]); w = np.exp(-.5 * ((i[:, None] - i) / k) ** 2); return (w @ m) / w.sum(1)
def fatias(T, zs, eixo, ult):
    """x do lado de fora e de dentro, y da frente e de trás, em cada altura"""
    e = np.array([[raio(T, (*eixo(z), z), a, ult(z)) for a in (np.pi / 2, -np.pi / 2, 0, np.pi)] for z in zs]); return np.stack([suave(e[:, j]) for j in range(4)], 1)
z = np.linspace(-.95, .945, 90); zb = np.interp(z, ZG, ZB); eg = lambda q: (0., .03); nb = lambda q: False
tG, tB = fatias(G, z[z > -.06], eg, lambda q: q > .5), fatias(B, zb[z > -.06], lambda q: (0., .01), nb); tx = np.maximum(tG[:, 0], tG[:, 1]); tG[:, 0] = tG[:, 1] = np.where(z[z > -.06] < .2, np.minimum(tG[:, 0], tG[:, 1]), (tG[:, 0] + tG[:, 1]) / 2); tB[:, :2] = tB[:, :2].mean(1)[:, None]
cxG = lambda q: np.interp(q, [-.92, -.80, -.62, -.44, -.26, -.08, .02], [.075, .080, .088, .092, .100, .118, .125]); cyG = lambda q: np.interp(q, [-.92, -.80, -.62, -.44, -.26, .02], [.0, .018, .025, -.012, -.022, -.02])
pz = z[z < .04]; ex = lambda s: (lambda q: (s * float(cxG(q)), float(cyG(q)))); pB = fatias(B, np.interp(pz, ZG, ZB), lambda q: (.0915, -.0079), nb); pG = {s: fatias(G, pz, ex(s), nb) for s in (1, -1)}
pG[-1] = np.minimum(pG[-1][:, [1, 0, 2, 3]], pG[1] * 1.12)                            # na perna da faixa o raio pode bater nela
Y = np.zeros_like(X); zq = X[:, 2]; zz = z[z > -.06]; I = lambda t, f, j: np.interp(zq, t, f[:, j])
kx = I(zz, tB, 0) / I(zz, tG, 0); y0 = .5 * (I(zz, tG, 3) - I(zz, tG, 2)) + .03; hy = .5 * (I(zz, tG, 3) + I(zz, tG, 2)); y1 = .5 * (I(zz, tB, 3) - I(zz, tB, 2)) + .01; hb = .5 * (I(zz, tB, 3) + I(zz, tB, 2))
tronco = np.stack([X[:, 0] * kx, y1 + (X[:, 1] - y0) * hb / hy], 1)
perna = np.zeros_like(tronco)
for s in (1, -1):
    f = pG[s]; x = X[:, 0] * s; cg = cxG(zq) + .5 * (I(pz, f, 0) - I(pz, f, 1)); wg = .5 * (I(pz, f, 0) + I(pz, f, 1)); cb = .0915 + .5 * (I(pz, pB, 0) - I(pz, pB, 1)); wb = .5 * (I(pz, pB, 0) + I(pz, pB, 1))
    yg = cyG(zq) + .5 * (I(pz, f, 3) - I(pz, f, 2)); vg = .5 * (I(pz, f, 3) + I(pz, f, 2)); yb = -.0079 + .5 * (I(pz, pB, 3) - I(pz, pB, 2)); vb = .5 * (I(pz, pB, 3) + I(pz, pB, 2)); q = X[:, 0] * s >= 0
    perna[q] = np.stack([s * (cb + (x - cg) * wb / wg), yb + (X[:, 1] - yg) * vb / vg], 1)[q]
m = ss(-.05, .03, zq)[:, None]
# o painel da frente pende do tronco: não se abre com as pernas
im = bpy.data.images.load(ENT + '/macacao_Image_0.png'); W_, H_ = im.size; px = np.empty(W_ * H_ * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(H_, W_, 4); cor = np.zeros((len(X), 3)); uvv = UV.reshape(-1, 2); cor[F.ravel()] = px[np.clip((uvv[:, 1] * H_).astype(int), 0, H_ - 1), np.clip((uvv[:, 0] * W_).astype(int), 0, W_ - 1), :3]
azul = (cor[:, 2] > .30) & (cor[:, 2] > cor[:, 0] * 1.6); AR = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); GR = np.bincount(AR.ravel(), minlength=len(X))
def espalha(v, n):
    for _ in range(n): v = .5 * v + .5 * (np.bincount(AR[:, 0], v[AR[:, 1]], len(X)) + np.bincount(AR[:, 1], v[AR[:, 0]], len(X))) / np.maximum(GR, 1)
    return v
painel = espalha((azul & (np.abs(X[:, 0]) < .15) & (X[:, 1] < -.02) & (zq < .16) & (zq > -.15)).astype(float), 10); painel = ss(.15, .45, painel); m = np.maximum(m, painel[:, None]); Y[:, :2] = tronco * m + perna * (1 - m); Y[:, 2] = np.interp(zq, ZG, ZB)
print('[ara] larguras', np.round(kx[[np.argmin(abs(zq - v)) for v in (.0, .2, .43, .6, .8)]], 2))
# ---- 2. a camada justa: o que, visto do eixo, é a primeira superfície que se sai
def justa(i):
    p = X[i]; q = p[2]; c = (0., .03) if q > .0 else (np.sign(p[0]) * float(cxG(q)), float(cyG(q))); d = np.array([p[0] - c[0], p[1] - c[1]]); r = np.hypot(*d); return r - raio(G, (*c, q), np.arctan2(d[0], -d[1]), q > .5, .4)
NG = normais(X, F); alt = np.array([justa(i) for i in range(len(X))]); alt = np.where(np.isfinite(alt), alt, 9); rad = unit(np.where((zq > 0)[:, None], X - np.stack([0 * zq, 0 * zq + .03, zq], 1), X - np.stack([np.sign(X[:, 0]) * cxG(zq), cyG(zq), zq], 1))); fora = (NG * rad).sum(1)
ombro = zq > .66; livre = np.array([G.ray_cast(Vector(p + n * .004), Vector(n), .5)[0] is None for p, n in zip(X, NG)]); T = (painel < .05) & np.where(ombro, livre & ((NG[:, 2] > .2) | (fora > .5)), (alt < .010) & (fora > .35))
print('[ara] justa: %d de %d' % (T.sum(), len(X)))
VB = normais(XB, FB)
def segue(Y, idx, D, sig, alvo, k=24):
    """leva D (das amostras idx) a todos os pontos, por vizinhança; as pernas não se misturam"""
    kd = {s: KDTree(int(q.sum())) for s, q in ((1, X[idx, 0] >= -.01), (-1, X[idx, 0] <= .01))}; sel = {1: np.nonzero(X[idx, 0] >= -.01)[0], -1: np.nonzero(X[idx, 0] <= .01)[0]}
    for s in kd: [kd[s].insert(Y[idx[j]], int(j)) for j in sel[s]]; kd[s].balance()
    out = np.zeros((len(alvo), 3))
    for a, i in enumerate(alvo):
        v = kd[1 if X[i, 0] >= 0 else -1].find_n(Y[i], k); dist = np.array([q[2] for q in v]); w = np.exp(-.5 * ((dist - dist[0]) / sig) ** 2); out[a] = (w[:, None] * D[[q[1] for q in v]]).sum(0) / w.sum()
    return out
rng = np.random.default_rng(1); T_ = np.nonzero(T)[0]
for it, (n, sig, k) in enumerate([(1500, .05, 40), (2500, .035, 40), (4000, .022, 32), (6000, .014, 24), (9000, .010, 16), (9000, .010, 16)]):
    idx = rng.choice(T_, min(n, len(T_)), False); N = normais(Y, F); D = np.zeros((len(idx), 3)); bom = np.zeros(len(idx), bool)
    for a, i in enumerate(idx):
        h = B.find_nearest(Vector(Y[i])); q = np.array(h[0]); nb_ = np.array(h[1]); bom[a] = nb_ @ N[i] > .3 and h[3] < .09; D[a] = q + nb_ * .0035 - Y[i]
    idx, D = idx[bom], D[bom]; D = segue(Y, idx, D, sig, idx, k); Y = Y + segue(Y, idx, D, sig, range(len(Y)), 12)
    e = np.array([((np.array(h[0]) - Y[i]) @ -np.array(h[1])) for i in T_[::7] for h in [B.find_nearest(Vector(Y[i]))]]); print('[ara] volta %d: justa a %.1f mm (5%%), %.1f (meio), %.1f (95%%)' % (it, *np.percentile(e, [5, 50, 95]) * 1e3), int(bom.sum()))
np.savez(ENT + '/macacao_ajustada.npz', X=Y, F=F, UV=UV, justa=T, alt=alt, azul=azul, painel=painel, X0=X, cor=cor)
# ---- foto
if '--' in sys.argv and len(sys.argv) > sys.argv.index('--') + 1:
    S = sys.argv[-1]; me = bpy.data.meshes.new('a'); me.from_pydata(Y.tolist(), [], F.tolist()); o = O.new('Macacao', me); sc = bpy.context.scene; sc.collection.objects.link(o); me.uv_layers.new(name='u').data.foreach_set('uv', UV.ravel()); me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); mt = bpy.data.materials.new('m'); mt.use_nodes = True; t = mt.node_tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(ENT + '/macacao_Image_0.png'); mt.node_tree.nodes.active = t; me.materials.append(mt)
    for q in O: q.hide_render = q.name not in ('Macacao', 'Anahi_Corpo', 'Anahi_Rosto')
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'; cam = O.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.8; sc.render.resolution_x, sc.render.resolution_y = 900, 1500
    for i, a in enumerate((0, 50, 90, 180)): d = Vector((np.sin(np.radians(a)), -np.cos(np.radians(a)), 0)); cam.location = Vector((0, 0, .84)) + d * 4; cam.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); sc.render.filepath = S + '/aj%d.png' % i; bpy.ops.render.render(write_still=True)
