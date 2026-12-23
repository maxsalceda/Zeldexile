"""Esculpe uma peça e grava Resources/World/Esculturas/<nome>.bytes (perto + longe) e as vistas de revisão.
Uso: blender -b --python esculpir.py -- <nome> [rapido]"""
import os, struct, sys, time, math
import numpy as np, bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI)
import formas as F
from formas import V, ru, fbm
from gob_sdf import surface_nets
nome = sys.argv[sys.argv.index('--') + 1]; RAP = 'rapido' in sys.argv; T0 = time.time()
OUT = os.path.join(AQUI, '..', '..', 'Builds', 'esculturas'); JOGO = os.path.join(AQUI, '..', '..', 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'World', 'Esculturas')
os.makedirs(OUT, exist_ok=True); os.makedirs(JOGO, exist_ok=True)
fn, lo, hi, h, ntri, ero = F.TODAS[nome]; lo, hi = V(*lo), V(*hi); seed = sum(map(ord, nome)) % 97
if RAP: h *= 1.5


def campo(p):
    d, b = fn(p); per = np.abs(d) < .12
    if per.any():  # a chuva comeu a pedra: ondulação larga, grão e lascas; o bronze fica
        q = p[per]; e = ero * (1 - b[per])
        d[per] += e * (.020 * (fbm(q, 2.6, seed, 3) - .5) + .005 * (ru(q, 24., seed + 5) - .5) + .060 * np.clip(fbm(q, 3.4, seed + 9, 2) - .66, 0, 1))
    return d, b
def so(p): return campo(p)[0]
def em(f, P, n=200000): return np.concatenate([f(P[i:i + n]) for i in range(0, len(P), n)])


n = np.ceil((hi - lo) / h).astype(int) + 1; ax = [lo[i] + h * np.arange(n[i]) for i in range(3)]; G = np.empty(n, np.float32)
for i, x in enumerate(ax[0]):
    Y, Z = np.meshgrid(ax[1], ax[2], indexing='ij'); G[i] = so(np.stack([np.full(Y.size, x), Y.ravel(), Z.ravel()], 1)).reshape(n[1], n[2])
G[0] = G[-1] = 1; G[:, 0] = G[:, -1] = 1; G[:, :, 0] = G[:, :, -1] = 1
v, f = surface_nets(G, lo, h)
# bolhas por dentro da pedra (volume negativo) não aparecem: fora
lab = np.arange(len(v)); E_ = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 3]]])
while True:
    m = np.minimum(lab[E_[:, 0]], lab[E_[:, 1]]); novo = lab.copy(); np.minimum.at(novo, E_[:, 0], m); np.minimum.at(novo, E_[:, 1], m); novo = novo[novo]
    if (novo == lab).all(): break
    lab = novo
c_ = v[f] - v.mean(0); vol = np.bincount(lab[f[:, 0]], (np.cross(c_[:, 0], c_[:, 1]) * c_[:, 2] + np.cross(c_[:, 0], c_[:, 2]) * c_[:, 3]).sum(1), len(v)); sinal = np.sign(vol[np.abs(vol).argmax()])
f = f[vol[lab[f[:, 0]]] * sinal > 1e-4]; u, f = np.unique(f, return_inverse=True); v = v[u]; f = f.reshape(-1, 4)
print('[esc]', nome, n, 'malha', len(v), round(time.time() - T0, 1), flush=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene


def reduz(alvo):
    me = bpy.data.meshes.new('m'); me.from_pydata([tuple(x) for x in v], [], [list(map(int, x)) for x in f]); me.update(); o = bpy.data.objects.new('m', me); sc.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o; o.select_set(True); m = o.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, alvo / (2 * len(f))); bpy.ops.object.modifier_apply(modifier='d')
    o.modifiers.new('t', 'TRIANGULATE'); bpy.ops.object.modifier_apply(modifier='t')
    P = np.array([x.co[:] for x in o.data.vertices]); T = np.array([p.vertices[:] for p in o.data.polygons]); bpy.data.objects.remove(o)
    T = T[~(P[T][:, :, 2] < lo[2] + 1.6 * h).all(1)]  # a tampa de baixo fica sob a terra
    u, T = np.unique(T, return_inverse=True); return P[u], T.reshape(-1, 3)


def grad(P, e):
    g = np.empty_like(P)
    for i in range(3): o = np.zeros(3); o[i] = e; g[:, i] = em(so, P + o) - em(so, P - o)
    return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)


def pronta(alvo, e):
    P, T = reduz(alvo); N = grad(P, e); fnv = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); g = np.zeros_like(P)
    for j in range(3): np.add.at(g, T[:, j], fnv)
    g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-12); N = np.where(((N * g).sum(1) > .35)[:, None], N, g); N = N * .75 + g * .25; m = np.linalg.norm(N, axis=1, keepdims=True)
    return P, T, np.where(m > 1e-6, N / np.maximum(m, 1e-6), V(0, 0, 1))


P, T, N = pronta(ntri, h * .9); P2, T2, N2 = pronta(ntri // 7, h * 2)
bvh = BVHTree.FromPolygons([Vector(x) for x in P], [tuple(map(int, t)) for t in T]); nr = 40; tam = min(.5, float((hi - lo).max()) * .16)
g = np.arange(nr) + .5; ph = np.arccos(1 - 2 * g / nr); th = np.pi * (1 + 5 ** .5) * g; D = np.stack([np.cos(th) * np.sin(ph), np.sin(th) * np.sin(ph), np.cos(ph)], 1)


def sombra(P, N):
    ao = np.zeros(len(P))
    for i in range(len(P)):
        m = N[i]; o = Vector(P[i] + m * h * .8); s = t = 0.
        for e in D[D @ m > .05]:
            c = e @ m; hit = bvh.ray_cast(o, Vector(e), tam); t += c; s += c * (1. if hit[0] is None else (hit[3] / tam) ** .6 * .85)
        ao[i] = s / max(t, 1e-6)
    return ao * np.clip(.55 + .45 * em(so, P + N * h * 2.5) / (h * 2.5), .55, 1.)  # sulcos finos escurecem


CHALK, ASH, BR, OURO, VERD = V(.81, .73, .55), V(.49, .51, .47), V(.53, .29, .105), V(.88, .59, .205), V(.075, .51, .49)
def pinta(P, N):
    if nome == 'batel':  # madeira que passou anos no fundo
        global CHALK, ASH
        CHALK, ASH = V(.50, .36, .22), V(.30, .27, .19)
    b = em(lambda p: campo(p)[1], P - N * h * .3); ao = np.clip(sombra(P, N), 0, 1); t = np.clip(fbm(P, 1.7, seed + 3, 3) * 1.5 - .42, 0, 1)[:, None]; c = CHALK * (1 - t) + ASH * t
    esc = np.clip((fbm(P * V(1, 1, .35), 5., seed + 21, 2) - .52) * 5, 0, 1) * np.clip(.7 - N[:, 2], 0, 1); c = c * (1 - .30 * esc[:, None])  # água escorrida
    gas = np.clip(fbm(P, 6., seed + 31, 2) * 2.4 - .9, 0, 1)[:, None]; m = BR * (1 - gas) + OURO * gas; m = m * .9 + VERD * .2 * np.clip(1.4 - ao, 0, 1)[:, None]
    c = np.where(b[:, None] > .5, m, c) * (.36 + .64 * ao[:, None] ** 1.1); return np.concatenate([c, np.where(b > .5, .4, 0.)[:, None]], 1), ao


C, ao = pinta(P, N); C2, _ = pinta(P2, N2); print('[esc]', nome, 'tri', len(T), len(T2), 'ao', ao.min().round(2), ao.mean().round(2), round(time.time() - T0, 1), flush=True)


def grava(fp, P, T, N, C):
    """int vértices, int índices, posições f4x3, normais i1x3, cores u1x4, índices u2. Unity: Y para cima, frente +Z, mão esquerda."""
    q = np.stack([-P[:, 0], P[:, 2], -P[:, 1]], 1).astype('<f4'); m = np.stack([-N[:, 0], N[:, 2], -N[:, 1]], 1)
    fc = np.cross(q[T[:, 1]] - q[T[:, 0]], q[T[:, 2]] - q[T[:, 0]]); T = T[:, ::-1] if (fc * m[T].mean(1)).sum() < 0 else T
    fp.write(struct.pack('<ii', len(q), T.size)); fp.write(q.tobytes()); fp.write((np.clip(m, -1, 1) * 127).round().astype('i1').tobytes())
    fp.write((np.clip(C, 0, 1) * 255).round().astype('u1').tobytes()); fp.write(T.astype('<u2').tobytes())


if not RAP:
    with open(os.path.join(JOGO, nome + '.bytes'), 'wb') as fp: grava(fp, P, T, N, C); grava(fp, P2, T2, N2, C2)

# ---------- vistas
me = bpy.data.meshes.new(nome); me.from_pydata([tuple(x) for x in P], [], [list(map(int, x)) for x in T]); me.update(); o = bpy.data.objects.new(nome, me); sc.collection.objects.link(o)
for p in me.polygons: p.use_smooth = True
a = me.color_attributes.new('cor', 'FLOAT_COLOR', 'POINT'); a.data.foreach_set('color', np.concatenate([C[:, :3], np.ones((len(C), 1))], 1).astype(np.float32).ravel())
sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'VERTEX'; sh.show_shadows = True; sh.shadow_intensity = .5; sc.display.light_direction = (.5, .35, .72)
sc.view_settings.view_transform = 'Standard'; sc.display.render_aa = '8'; w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.16, .20, .24); sh.background_type = 'WORLD'
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.type = 'ORTHO'; sc.render.resolution_x = sc.render.resolution_y = 620
c = Vector(((lo + hi) / 2).tolist()); cam.ortho_scale = float((hi - lo).max()) * 1.12
for k, (a, e) in enumerate(((0, 4), (38, 14), (0, 48) if nome == 'cabeca' else (90, 6))):
    a, e = math.radians(a), math.radians(e); d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))); co.location = c + d * 12; co.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(OUT, f'{nome}_{k}.png'); bpy.ops.render.render(write_still=True)
