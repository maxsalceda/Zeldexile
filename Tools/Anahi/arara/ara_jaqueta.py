"""Jaqueta da Arara-azul, passo 2: leva a malha reduzida para o corpo da Anahí (o de antes de an_porte.py), por cima do macacão já ajustado.
Tronco e gola por escala; cada manga vai para o eixo do braço; o que ainda entra no corpo é empurrado para fora.
  blender -b --factory-startup -P Tools/Anahi/arara/ara_jaqueta.py -- [pasta da foto]"""
import bpy, sys, json, numpy as np
sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi'); sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi/arara')
import an_util as A, kaya_util as U
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
ENT = A.OUT + '/arara'; unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9); ss = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(v, float) - a) / (b - a), 0, 1))
z_ = np.load(ENT + '/jaqueta_reduzida.npz'); X, F, UV = z_['X'], z_['F'], z_['UV']; mc = np.load(ENT + '/macacao_ajustada.npz')
AR = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); GR = np.bincount(AR.ravel(), minlength=len(X)); JU = {k: np.array(v) for k, v in json.load(open(A.OUT + '/a20_rig.json', encoding='utf-8'))['juntas'].items()}
def espalha(v, n):
    for _ in range(n): v = .5 * v + .5 * (np.bincount(AR[:, 0], v[AR[:, 1]], len(X)) + np.bincount(AR[:, 1], v[AR[:, 0]], len(X))) / np.maximum(GR, 1)
    return v
ax, z = np.abs(X[:, 0]), X[:, 2]
# ---- mangas: tubos fechados; o centro e o raio de cada altura foram lidos em cortes. A capa que passa por trás deles é do tronco
ZC = [-.95, -.50, -.35, -.20, -.10, .0, .10, .20, .30]; I = lambda v: np.interp(z, ZC, v); cx, rx = I([.62, .59, .575, .515, .475, .438, .395, .350, .33]), I([.25, .24, .235, .19, .165, .140, .118, .118, .12]); cy, ry = I([-.13, -.12, -.11, -.085, -.055, -.045, -.020, -.010, .0]), I([.25, .24, .20, .17, .15, .138, .135, .135, .14])
no = np.hypot((ax - cx) / rx, (X[:, 1] - cy) / ry); m = (z < .22) & ((no < 1.12) | ((X[:, 1] < cy - ry) & (ax > cx - rx)) | ((z < -.25) & (ax > np.where(z < -.52, .43, .38)) & (X[:, 1] < .16))); 
# a ponta da aba passa rente ao punho: manda quem está mais perto pela malha, a partir do que é manga sem dúvida (fora, à meia altura) e do que é tronco sem dúvida
sm, st = (z > -.12) & (z < .12) & (ax > cx), (ax < .27) & (z < .12); lon = lambda q: U.dist_geo(X, AR, np.nonzero(q)[0], 3.); gm, gt = lon(sm), lon(st); sabe = np.isfinite(gm) | np.isfinite(gt); print('[ara] trocam de dono: %d; soltos: %d' % (((gm < gt) != m)[sabe & (z < .05)].sum(), (~sabe).sum())); m = np.where(sabe & (z < .05), gm < gt, m) | ((z > -.72) & (z < -.42) & (X[:, 1] < .12) & (ax > np.interp(z, [-.72, -.66, -.42], [.38, .335, .34])))     # o lado de dentro da barra de pelo encosta na aba, mas é punho
cola = m[F].any(1) & ~m[F].all(1) & (z[F].max(1) < .02); F, UV = F[~cola], UV[~cola]; AR = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); GR = np.bincount(AR.ravel(), minlength=len(X)); print('[ara] descola %d faces entre a manga e a aba' % cola.sum())     # vieram fundidas: esticavam com o braço erguido
alto = ss(.20, .38, ax); capa = alto * ss(-.10, .12, z)
man = np.where(m, 1., capa); g = ss(.14, .24, z); man = man * (1 - g) + alto * g; man = espalha(man, 10); print('[ara] manga: %d pontos' % m.sum())
# ---- tronco
cor = [(.952, 1.478), (.70, 1.366), (.60, 1.330), (.134, 1.070), (-.953, .530)]; ZT = np.interp(z, *np.array(cor[::-1]).T); T = np.stack([X[:, 0] * .53, .014 + (X[:, 1] - .04) * .62, ZT], 1)
# ---- mangas
M = np.zeros_like(X); OM, PU = np.array([.300, 0, .60]), np.array([.690, 0, -.62])
for s, L in ((1, 'Left'), (-1, 'Right')):
    q = X[:, 0] * s > 0; p = X[q] * [s, 1, 1]; c = m & q & (z < .1); d0 = unit(PU - OM); t = (p - OM) @ d0
    tc = (X[c] * [s, 1, 1] - OM) @ d0; bins = np.linspace(np.percentile(tc, 1), np.percentile(tc, 97), 14); mid = (bins[1:] + bins[:-1]) / 2; cen = []
    for a, b in zip(bins[:-1], bins[1:]): r = (X[c] * [s, 1, 1])[(tc >= a) & (tc < b)]; cen.append((np.percentile(r, 3, axis=0) + np.percentile(r, 97, axis=0)) / 2)
    cen = np.array(cen); k = 4; cen = np.array([cen[max(0, i - 2):i + 3].mean(0) for i in range(len(cen))]); mid = np.r_[0, mid]; cen = np.vstack([OM + [0, cen[0, 1] * .5, 0], cen]); C = np.stack([np.interp(t, mid, cen[:, j]) for j in range(3)], 1); off = p - C
    a, b, h = [JU[L + n] * [s, 1, 1] for n in ('Arm', 'ForeArm', 'Hand')]; comp = np.linalg.norm(PU - OM); u = np.clip(t / comp, -.4, 1.25); la, lb = np.linalg.norm(b - a), np.linalg.norm(h - b); g = u * (la + lb) * 1.02; k = ss(la - .05, la + .05, g)[:, None]; base = (a + unit(b - a) * g[:, None]) * (1 - k) + (b + unit(h - b) * (g - la)[:, None]) * k; d1 = unit(unit(b - a) * (1 - k) + unit(h - b) * k)
    # o giro que leva o eixo da manga ao do braço, no plano da frente
    al = (off @ d0)[:, None] * d0; pr = off - al; e2 = np.array([0, 1., 0]); e1 = np.cross(e2, d0); f2 = unit(e2 - d1 * (d1 @ e2)[:, None]); f1 = np.cross(f2, d1); M[q] = (base + ((pr @ e1)[:, None] * f1 + (pr @ e2)[:, None] * f2) * .50) * [s, 1, 1]
    print('[ara] centro da manga', L, np.round(cen[[1, 7, -1]], 2).tolist())
Y = T * (1 - man[:, None]) + M * man[:, None]
# ---- para fora do corpo e do macacão
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a53.blend'); O = bpy.data.objects; XB, FB = U.co(O['Anahi_Corpo']), U.tris(O['Anahi_Corpo'])[0]; just = mc['justa'][mc['F']].all(1); alvo = BVHTree.FromPolygons(np.vstack([XB, mc['X']]).tolist(), np.vstack([FB, mc['F'][just] + len(XB)]).tolist())
import ara_empurra; Y = ara_empurra.fora(Y, alvo, .010, (.05, .035, .025, .018, .014), Y[:, 2] > .55)
# ---- atrás de cada punho ficou uma folha solta, sobra dele que veio grudada na aba: virada para dentro, o jogo a desenhava preta. O tecido da aba está inteiro por baixo dela
aba = ~(man[F] > .5).any(1); fa = Y[F]; ce = fa.mean(1); Nf = np.cross(fa[:, 1] - fa[:, 0], fa[:, 2] - fa[:, 0]); ar = np.linalg.norm(Nf, axis=1); Nf = Nf / np.maximum(ar, 1e-12)[:, None]; so = np.nonzero(aba)[0]; tb = BVHTree.FromPolygons(Y.tolist(), F[so].tolist())
rad = unit(np.stack([ce[:, 0], ce[:, 1] - .03, 0 * ce[:, 0]], 1)); sai = (Nf * rad).sum(1); zona = np.nonzero(aba & (np.abs(ce[:, 0]) > .07) & (ce[:, 2] > .70) & (ce[:, 2] < 1.07) & (sai < -.25))[0]; raio = lambda i, d: (lambda r: (r[3], sai[so[r[2]]]) if r[0] is not None else (9., 0.))(tb.ray_cast(Vector(ce[i] + d * 2e-4), Vector(d), .08))
fora_ = np.array([raio(i, -Nf[i])[0] for i in zona]); dent = np.array([raio(i, Nf[i]) for i in zona]); nu = zona[(fora_ > .03) & (dent[:, 0] < .08) & (dent[:, 1] > 0)]; print('[ara] folha solta: %d faces (%s por lado) de %d sem nada por fora; tecido inteiro %.1f mm por baixo' % (len(nu), [int((ce[nu, 0] * s > 0).sum()) for s in (1, -1)], (fora_ > .03).sum(), 1000 * np.median(dent[(fora_ > .03) & (dent[:, 0] < 9), 0])))
for _ in range(12):     # e os fiapos presos nela
    toca = np.zeros(len(Y), bool); toca[F[nu]] = True; c = np.setdiff1d(np.nonzero(aba & toca[F].any(1) & (ce[:, 2] > .70) & (ce[:, 2] < 1.07) & (sai < .1))[0], nu); c = np.array([i for i in c if raio(i, rad[i])[0] > .03], int)
    if not len(c): break
    nu = np.r_[nu, c]
print('[ara] com os fiapos: %d faces' % len(nu))
fica = np.ones(len(F), bool); fica[nu] = False; F, UV = F[fica], UV[fica]
# ---- o pano que falta entre a manga e o tronco (pedido do dono, 28/12/2026): com o braço erguido aparecia a pele por ali
import ara_costura; im = bpy.data.images.load(ENT + '/jaqueta_Image_0.png'); cor = np.array(im.pixels[:], np.float32).reshape(im.size[1], im.size[0], -1)[:, :, :3]; n0 = len(Y); Y, F, UV, (man, X) = ara_costura.costura(Y, F, UV, m, (man, X), cor)
novo = np.arange(len(Y)) >= n0; d0 = Y.copy(); Y = np.where(novo[:, None], ara_empurra.fora(Y, alvo, .008, (.018, .012), novo), Y); print('[ara] costurada: %d pontos novos, empurrados até %.1f mm' % (novo.sum(), 1e3 * np.linalg.norm(Y - d0, axis=1).max()))
np.savez(ENT + '/jaqueta_ajustada.npz', X=Y, F=F, UV=UV, manga=man, X0=X, velhos=n0, dono=np.r_[m, np.zeros(len(Y) - n0, bool)])
if '--' in sys.argv and len(sys.argv) > sys.argv.index('--') + 1:
    S = sys.argv[-1]; sc = bpy.context.scene
    def poe(nome, X, F, UV, tex):
        me = bpy.data.meshes.new(nome); me.from_pydata(X.tolist(), [], F.tolist()); o = O.new(nome, me); sc.collection.objects.link(o); me.uv_layers.new(name='u').data.foreach_set('uv', UV.ravel()); me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); mt = bpy.data.materials.new(nome); mt.use_nodes = True; t = mt.node_tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(ENT + '/' + tex); mt.node_tree.nodes.active = t; me.materials.append(mt)
    poe('Macacao', mc['X'], mc['F'], mc['UV'], 'macacao_Image_0.png'); poe('Jaqueta', Y, F, UV, 'jaqueta_Image_0.png')
    for q in O: q.hide_render = q.name not in ('Macacao', 'Jaqueta', 'Anahi_Corpo', 'Anahi_Rosto', 'Anahi_Cabelo')
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'; cam = O.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.8; sc.render.resolution_x, sc.render.resolution_y = 1000, 1500
    for i, a in enumerate((0, 50, 90, 180)): d = Vector((np.sin(np.radians(a)), -np.cos(np.radians(a)), 0)); cam.location = Vector((0, 0, .84)) + d * 4; cam.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); sc.render.filepath = S + '/jk%d.png' % i; bpy.ops.render.render(write_still=True)
