"""lz30: põe o rosto da Luzia no corpo base. A malha tem a topologia do rosto da Anahí, então herda dela UV, zonas e pesos (os 196 ossos de rosto e os músculos do pescoço);
cada forma fica só com o que os ossos não fazem (o mesmo de Tools/Anahi/an_ossos.py). Sai Builds/corpobase/luzia/luzia.blend, com corpo, rosto e olhos.
blender -b --factory-startup -P Tools/CorpoBase/lz30_monta.py"""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/CorpoBase')
from cb_util import *
import bpy, an_porte
LZ = OUT + '/luzia'; bpy.ops.wm.open_mainfile(filepath=OUT + '/mulher.blend'); O = bpy.data.objects; arm = O['Mulher']; arm.data.pose_position = 'REST'
with bpy.data.libraries.load(ANAHI) as (de, para): para.objects = ['Anahi_Rosto', 'Anahi_Olhos']
for o, nome in zip(para.objects, ('Luzia_Rosto', 'Luzia_Olhos')):
    velho = o.parent; bpy.context.scene.collection.objects.link(o); o.parent = arm; o.name = o.data.name = nome; o.modifiers.clear(); o.modifiers.new('Armature', 'ARMATURE').object = arm
[bpy.data.objects.remove(o) for o in list(O) if o.name.startswith('Anahi')]
ro = O['Luzia_Rosto']; z, y, a = np.load(LZ + '/a30.npz'), np.load(LZ + '/a31.npz'), np.load(A30); H = np.array([0, 0, an_porte.H]); ks = ro.data.shape_keys.key_blocks; [setattr(k, 'value', 0) for k in ks]
X = np.vstack([z['X'], y['XT'], y['XR']]) + H; D = np.concatenate([y['D'], y['DT'], y['DR']], 1).astype(float); nomes = [str(n) for n in y['nomes']]; assert len(X) == len(ro.data.vertices), (len(X), len(ro.data.vertices)); assert {k.name for k in ks} - {'Basis'} == set(nomes)
assert np.abs((z['X'] - a['X'])[np.load(OUT + '/cabeca.npz')['gola']]).max() < 1e-7, 'o anel do pescoço mudou'; assert np.abs(z['CG'] - a['CG']).max() < 1e-9 and z['R'] == a['R'], 'os globos são do esqueleto'
bo = np.load(RAIZ + '/Builds/anahi/a58_rosto.npz'); B, ossos, formas = bo['B'].astype(float), [str(s) for s in bo['nomes']], [str(s) for s in bo['formas']]; W, g = U.matriz_pesos(ro); W = quatro(W); WF = np.zeros((len(X), len(ossos))); g = list(g)
for j, k in enumerate(ossos):
    if k in g: WF[:, j] = W[:, g.index(k)]
F = U.tris(ro)[0]; ks['Basis'].data.foreach_set('co', X.astype(np.float32).ravel()); sobra = []
for i, k in enumerate(nomes):
    d = D[i]; r = d - (WF @ B[formas.index(k)] if k in formas else 0); l, m = np.linalg.norm(d, axis=1), np.linalg.norm(r, axis=1); q = (m < 4e-6) & ((l > 1e-6) | (m > 1e-7)); r[q] = [0, 0, 4e-6]; r[(l <= 1e-6) & (m <= 1e-7)] = 0; sobra.append(m.max() * 1000); ks[k].data.foreach_set('co', (X + r).astype(np.float32).ravel())
ro.data.vertices.foreach_set('co', X.astype(np.float32).ravel()); ro.data.update()
# normais: a do anel é a do corpo; os traços e a boca, as deles
N = unit(normais(X, F)); c = np.load(OUT + '/cabeca.npz'); go = c['gola']; N[go] = c['N'][go]; ro.data.use_auto_smooth = True; ro.data.auto_smooth_angle = np.pi; ro.data.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); ro.data.normals_split_custom_set_from_vertices(N.tolist())
fora = [k for k in g if W[:, g.index(k)].any() and k not in arm.data.bones]; assert not fora, fora
for o in [ro, O['Luzia_Olhos']]:
    for v in [v for v in o.vertex_groups if v.name not in arm.data.bones]: o.vertex_groups.remove(v)
    for i, m in enumerate(list(o.data.materials)): o.data.materials[i] = bpy.data.materials.get('luzia_' + m.name.split('.')[0]) or bpy.data.materials.new('luzia_' + m.name.split('.')[0])
print('[lz30] %d pontos, %d formas, %d ossos de rosto; o que sobra dos ossos: até %.1f mm (%s)' % (len(X), len(nomes), (WF > 0).any(0).sum(), max(sobra), nomes[int(np.argmax(sobra))]))
O['Mulher_Cabeca'].hide_render = O['Mulher_Cabeca'].hide_viewport = True; bpy.ops.wm.save_as_mainfile(filepath=LZ + '/luzia.blend', compress=True)
