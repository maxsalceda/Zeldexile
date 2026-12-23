"""Etapa 40: o rosto ganha textura própria.

  blender -b --factory-startup -P Tools/Kaya/k40_rosto.py

O rosto do corpo vira uma ilha de UV vista de frente, com material próprio ("rosto"), e recebe a pintura do rosto
aprovado (o do modelo vestido). O lado que a franja cobria é pintado com o lado limpo espelhado. Também guarda em
disco as texturas de origem e os dados de que a pintura (k41, fora do Blender) precisa.
Saída: Builds/kaya/k40.blend, k40_rosto.npz, k40_atlas.npz, tex_corpo.png, tex_traje.png.
"""
import bpy, os, sys, json, math
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *

RES = 1024
LADO = 0.168                       # a textura do rosto cobre um quadrado de 16,8 cm

abre('k30.blend')
corpo = bpy.data.objects['corpo']; traje = bpy.data.objects['traje']
sim = json.load(open(os.path.join(OUT, 'k20_simetria.json')))
Rm, tm = np.array(sim['R']), np.array(sim['t'])
x0 = tm[0] / 2; zq = sim['z_queixo']
zb, zt = zq - 0.008, zq + 0.150
zc = (zb + zt) / 2

# ---- texturas de origem em disco (a pintura do corpo acontece fora do Blender) ----
for o, nome in ((corpo, 'tex_corpo.png'), (traje, 'tex_traje.png')):
    img = next(nd.image for nd in o.data.materials[0].node_tree.nodes if nd.type == 'TEX_IMAGE' and nd.image)
    destino = os.path.join(OUT, nome)
    if not os.path.exists(destino):
        img.filepath_raw = destino; img.file_format = 'PNG'; img.save()
    print('[k40] %s: %dx%d' % (nome, img.size[0], img.size[1]))

# ---- a ilha do rosto ----
X, F, UV = le(corpo)
m = grupo(corpo, 'k_cabeca')
fn = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]])
fn /= np.maximum(np.linalg.norm(fn, axis=1), 1e-20)[:, None]
cen = X[F].mean(1)
cab = m[F].min(1) > 0.5
nariz_y = X[(m > 0.5) & (np.abs(X[:, 0] - x0) < 0.01) & (X[:, 2] > zq) & (X[:, 2] < zq + 0.12), 1].min()
cand = cab & (np.abs(cen[:, 0] - x0) < 0.064) & (cen[:, 2] > zb) & (cen[:, 2] < zt) & (fn[:, 1] < -0.22) & (cen[:, 1] < nariz_y + 0.085)
rot, quantas, _ = componentes(F, len(X), cand)
semente = np.nonzero(cand)[0][np.argmin(cen[cand, 1])]
ilha = rot == rot[semente]
print('[k40] ilha do rosto: %d faces (de %d candidatas)' % (int(ilha.sum()), int(cand.sum())))
UV = UV.copy()
P = X[F[ilha]]
UV[ilha, :, 0] = 0.5 + (P[:, :, 0] - x0) / LADO
UV[ilha, :, 1] = 0.5 + (P[:, :, 2] - zc) / LADO
me = corpo.data
me.uv_layers[0].data.foreach_set('uv', UV.reshape(-1).astype(np.float32))
img_r = bpy.data.images.new('kaya_rosto_cor', 64, 64)
mat = bpy.data.materials.new('rosto'); mat.use_nodes = True
tex = mat.node_tree.nodes.new('ShaderNodeTexImage'); tex.image = img_r
mat.node_tree.links.new(tex.outputs['Color'], mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
mat.node_tree.nodes.active = tex
me.materials[0].name = 'pele'
me.materials.append(mat)
mi = np.zeros(len(F), np.int32); mi[ilha] = 1
me.polygons.foreach_set('material_index', mi); me.update()

# ---- a pintura: cada ponto da textura olha o rosto de frente e copia a cor do modelo vestido ----
Xt, Ft, UVt = le(traje)
cl = np.empty(len(traje.data.polygons), np.int32); traje.data.polygons.foreach_get('material_index', cl)
cen_t = Xt[Ft].mean(1)
pele_t = np.nonzero((cl == 0) & (cen_t[:, 2] > zq - 0.03))[0]
E_pele, _ = bvh_faces(Xt, Ft[pele_t])
E_ilha, _ = bvh_faces(X, F[ilha])
img_t = next(nd.image for nd in traje.data.materials[0].node_tree.nodes if nd.type == 'TEX_IMAGE' and nd.image)
px = pixels(img_t); th, tw = px.shape[:2]
ESP = np.array([-1.0, 1.0, 1.0])
cor = np.zeros((RES, RES, 3), np.float32); valido = np.zeros((RES, RES), bool); cobre = np.zeros((RES, RES), bool)
for j in range(RES):
    z = zc + ((j + 0.5) / RES - 0.5) * LADO
    for i in range(RES):
        x = x0 + ((i + 0.5) / RES - 0.5) * LADO
        loc, nor, fi, d = E_ilha.ray_cast(Vector((x, -1.0, z)), Vector((0, 1, 0)), 2.0)
        if loc is None:
            continue
        cobre[j, i] = True
        p = np.array(loc)
        if p[0] < x0:
            p = Rm @ (p * ESP) + tm           # o lado da franja lê o lado limpo
        loc2, nor2, f2, d2 = E_pele.find_nearest(Vector(p), 0.003)
        if loc2 is None:
            continue
        f = pele_t[f2]
        a, b, c = Xt[Ft[f]]
        wa, wb, wc = baricentricas(np.array(loc2), a, b, c)
        uv = wa * UVt[f, 0] + wb * UVt[f, 1] + wc * UVt[f, 2]
        # amostra bilinear
        fx = (uv[0] % 1.0) * tw - 0.5; fy = (uv[1] % 1.0) * th - 0.5
        ix, iy = int(math.floor(fx)), int(math.floor(fy)); ax, ay = fx - ix, fy - iy
        ix0, ix1 = max(ix, 0), min(ix + 1, tw - 1); iy0, iy1 = max(iy, 0), min(iy + 1, th - 1)
        cor[j, i] = ((1 - ax) * (1 - ay) * px[iy0, ix0, :3] + ax * (1 - ay) * px[iy0, ix1, :3] +
                     (1 - ax) * ay * px[iy1, ix0, :3] + ax * ay * px[iy1, ix1, :3])
        valido[j, i] = True
print('[k40] textura do rosto: %.0f%% do quadro é rosto; %.0f%% do rosto tem pintura' % (100 * cobre.mean(), 100 * valido.sum() / max(cobre.sum(), 1)))
np.savez_compressed(os.path.join(OUT, 'k40_rosto.npz'), cor=cor, valido=valido, cobre=cobre)

# ---- dados para pintar o atlas do corpo ----
J = json.load(open(os.path.join(OUT, 'k10_juntas.json')))
z_pesc = J['corpo']['neck'][2]
liso = np.maximum(m[F].mean(1), ((cen[:, 2] > z_pesc - 0.03) & (np.abs(cen[:, 0]) < 0.085)).astype(float))
np.savez_compressed(os.path.join(OUT, 'k40_atlas.npz'), uv=UV[~ilha].astype(np.float32), cabeca=liso[~ilha].astype(np.float32),
                    xyz=X[F[~ilha]].astype(np.float32))
salva('k40.blend')
print('[k40] pronto')
