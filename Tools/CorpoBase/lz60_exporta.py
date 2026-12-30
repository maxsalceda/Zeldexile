"""lz60: leva a Luzia ao jogo. Dois arquivos na pasta dos moradores, com os nomes que KayaRig.Hang e HumanBase procuram:
  base_mulher_luzia.fbx/.json   cabelo, faixa, blusa, pantalona, cinto, colar e brincos, cada um uma peça com quatro níveis de distância
  base_mulher_rosto_luzia.fbx   o rosto com as expressões e os olhos; de longe (_lod2, _lod3), só a pele, os traços e os olhos parados
e as texturas base_mulher_luzia_*_cor.png e base_mulher_rosto_luzia_*_cor.png.
blender -b --factory-startup -P Tools/CorpoBase/lz60_exporta.py -- [pasta]"""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/CorpoBase')
from cb_util import *
import bpy, shutil
from mathutils.kdtree import KDTree
ARG = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; PARA = JOGO + '/Moradores' if ARG == ['jogo'] else ARG[0] if ARG else OUT + '/luzia/jogo'; LZ = OUT + '/luzia'; bpy.ops.wm.open_mainfile(filepath=LZ + '/luzia_pronta.blend'); O = bpy.data.objects; arm = O['Mulher']; JO = {b.name for b in arm.data.bones}; FICHA = json.load(open(LZ + '/roupas.json'))
for o in O: o.hide_render = False; o.hide_viewport = False; o.hide_set(False)
# id, malha, lugar, texturas, o que diz do corpo. "adorno_*" são lugares que só os moradores têm: não disputam com chapéu nem com cabelo
P = [('luzia_cabelo', 'Cabelo', 'cabelo', 'cabelo', {}, .30), ('luzia_faixa', 'Faixa', 'adorno_cabeca', 'faixa', {}, .45), ('luzia_blusa', 'Blusa', 'tronco', 'blusa', dict(fecha='cima', recuo=1), .22), ('luzia_calca', 'Calca', 'pernas', 'calca', dict(fecha='baixo', recuo=2), .20),
     ('luzia_bordado', 'Bordado', 'adorno_gola', 'fitas', {}, .30), ('luzia_barras', 'Barras', 'adorno_barra', 'fitas', {}, .30),
     ('luzia_cinto', 'Cinto', 'adorno_cintura', 'adornos', {}, .5), ('luzia_colar', 'Colar', 'adorno_colo', 'adornos', {}, .40), ('luzia_brincos', 'Brincos', 'adorno_orelhas', 'adornos', {}, .5)]
pecas, vestes = [], []
for id_, m, lugar, tex, mais, r in P:
    o = O['Luzia_' + m]; n = len(o.data.polygons); vestes.append(o); L = []
    for s, f in (('_lod1', 1), ('_lod2', .30), ('_lod3', .09)): L += reduz([o], r * f, s, arm); vestes.append(O[o.name + s])
    pecas.append(dict(id=id_, malha=o.name, lugar=lugar, materiais=['Moradores/base_mulher_luzia_%s_cor' % tex], cobre=[], sola=0., **mais, **FICHA.get(m, {}))); print('[lz60] %s: %d triângulos; de longe %s' % (o.name, n, L))
json.dump(dict(pecas=pecas), open(PARA + '/base_mulher_luzia.json', 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
# ------------------------------------------------------------------------------------------------ o rosto de longe: sem o céu da boca e sem formas, com o anel do pescoço posto sobre o do corpo daquele nível
ro, ol = O['Luzia_Rosto'], O['Luzia_Olhos']; X, F = U.co(ro).astype(float), U.tris(ro)[0]; mi = materiais(ro.data); nomes = [m.name for m in ro.data.materials]; f = mi != nomes.index('luzia_boca'); W, g = U.matriz_pesos(ro); N = normais_de(ro); uvr = uv(ro.data, 'UVMap').reshape(-1, 3, 2)[f]; us, inv = np.unique(F[f], return_inverse=True); meus = ['luzia_rosto', 'luzia_tracos']
perto = malha('Luzia_Longe', X[us], inv.reshape(-1, 3), dict(UVMap=uvr), meus, [meus.index(nomes[m]) for m in mi[f]], N[us], W[us], g, arm, cor_de(ro)[us]); rosto = [ro, ol]
with bpy.data.libraries.load(OUT + '/mulher_pronto.blend') as (de, para): para.objects = ['Mulher_Corpo_lod%d' % i for i in (1, 2, 3)]
corpos = para.objects
def anel(X, F):                                                                      # a volta do pescoço: a mais alta do corpo, a mais baixa da cabeça
    b = max((b for b in voltas(F) if len(b) > 3 and abs(X[b, 0].mean()) < .02 and X[b, 2].mean() > 1.30), key=lambda b: np.ptp(X[b, 0]) * np.ptp(X[b, 1])); return np.asarray(b)
def no_anel(P, A):                                                                   # o ponto mais perto na linha quebrada A, fechada
    a, b = A, np.roll(A, -1, 0); d = b - a; t = np.clip(((P[:, None] - a) * d).sum(-1) / np.maximum((d * d).sum(-1), 1e-12), 0, 1); q = a + d * t[..., None]; k = np.linalg.norm(q - P[:, None], axis=-1).argmin(1); return q[np.arange(len(P)), k]
for i, r in ((2, .16), (3, .06)):
    reduz([perto], r, '_lod%d' % i, arm); o = O['Luzia_Longe_lod%d' % i]; o.name = o.data.name = 'Luzia_Rosto_lod%d' % i; Y, Fy = U.co(o).astype(float), U.tris(o)[0]; Xc, Fc = U.co(corpos[i - 1]).astype(float), U.tris(corpos[i - 1])[0]; me_ = [m.name for m in o.data.materials]; pele = materiais(o.data) == me_.index('luzia_rosto'); a = anel(Y, Fy[pele]); A = Xc[anel(Xc, Fc)]; q = no_anel(Y[a], A); v = no_anel(A, q)
    n_ = normais_de(o); Y0 = Y.copy(); Y[a] = q; o.data.vertices.foreach_set('co', Y.astype(np.float32).ravel()); o.data.normals_split_custom_set_from_vertices(n_.tolist()); o.data.update(); rosto.append(o); print('[lz60] %s: %d triângulos; anel do pescoço andou até %.1f mm; fresta de até %.1f mm' % (o.name, len(Fy), 1000 * np.linalg.norm(Y - Y0, axis=1).max(), 1000 * np.linalg.norm(v - A, axis=1).max()))
    reduz([ol], .35 if i == 2 else .12, '_lod%d' % i, arm); rosto.append(O['Luzia_Olhos_lod%d' % i])
A = X[anel(X, F[mi == nomes.index('luzia_rosto')])]; Xc, Fc = U.co(corpos[0]).astype(float), U.tris(corpos[0])[0]; B = Xc[anel(Xc, Fc)]; print('[lz60] rosto inteiro sobre o corpo do primeiro nível de longe: fresta de até %.2f mm' % (1000 * max(np.linalg.norm(no_anel(A, B) - A, axis=1).max(), np.linalg.norm(no_anel(B, A) - B, axis=1).max())))
bpy.data.objects.remove(perto); [bpy.data.objects.remove(c) for c in corpos]
# ------------------------------------------------------------------------------------------------ as normais das formas, que o exportador do Blender grava em zeros: a da expressão inteira, mais calma em volta dos olhos e da boca (Tools/Anahi/a60_exporta.py)
z, y = np.load(LZ + '/a30.npz'), np.load(LZ + '/a31.npz'); D = dict(zip([str(n) for n in y['nomes']], np.concatenate([y['D'], y['DT'], y['DR']], 1).astype(float))); nP = len(z['X']); u = (z['X'] - z['T']) / float(z['S']); rot = z['rot']; N0 = unit(normais(X, F)); ex = lambda cx, cz, rx, rz: np.clip((1.35 - np.hypot((np.abs(u[:, 0]) - cx) / rx, (u[:, 2] - cz) / rz)) / .55, 0, 1)
calma = np.ones(len(X)); q = np.maximum(np.maximum(ex(.20, .285, .13, .09), ex(0, -.05, .13, .07)), ex(.20, .40, .15, .04) * .7); calma[:nP] = q * q * (3 - 2 * q) * (rot < 40) * (u[:, 1] < -.1)
import io_scene_fbx.export_fbx_bin as EX
formas_, vetor_ = EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array; fila = []
def formas_com_normal(root, me_obj, me, dados, *resto):
    if me in dados.data_deformers_shape:
        for k, (_, _, _, quem) in dados.data_deformers_shape[me][2].items(): fila.append(((unit(normais(X + D[k.name], F)) - N0) * (1 - .85 * calma)[:, None])[np.asarray(quem)])
    formas_(root, me_obj, me, dados, *resto); assert not fila, 'sobraram normais de formas'
def vetor_com_normal(elem, nome_e, valores):
    if fila and nome_e == b'Normals': n_ = fila.pop(0); assert n_.size == valores.size; valores = n_.astype(np.float64).ravel()
    return vetor_(elem, nome_e, valores)
EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array = formas_com_normal, vetor_com_normal
def exporta(objs, nome):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.data.name = o.name; o.select_set(True); W_, g_ = U.matriz_pesos(o); assert (W_ > 0).sum(1).max() <= 4 and np.abs(W_.sum(1) - 1).max() < 2e-3, o.name; assert not [k for k in g_ if k not in JO], o.name
    arm.select_set(True); bpy.context.view_layer.objects.active = arm; arm.data.pose_position = 'REST'
    bpy.ops.export_scene.fbx(filepath=PARA + '/%s.fbx' % nome, use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_armature_deform_only=False, colors_type='LINEAR')
    print('[lz60] %s.fbx: %d malhas, %.1f MB' % (nome, len(objs), os.path.getsize(PARA + '/%s.fbx' % nome) / 1e6))
exporta(vestes, 'base_mulher_luzia'); exporta(rosto, 'base_mulher_rosto_luzia')
for t in ('cabelo', 'faixa', 'blusa', 'calca', 'fitas', 'adornos'): shutil.copyfile('%s/tex/luzia_%s_cor.png' % (LZ, t), '%s/base_mulher_luzia_%s_cor.png' % (PARA, t))
for t in ('rosto', 'boca', 'tracos', 'olhos'): shutil.copyfile('%s/tex/luzia_%s_cor.png' % (LZ, t), '%s/base_mulher_rosto_luzia_%s_cor.png' % (PARA, t))
