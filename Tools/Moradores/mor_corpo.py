"""Prepara um morador para o jogo a partir do esqueleto da Meshy (Art/Meshy/moradores/<nome>_rig.fbx):
solda a malha, refaz as normais, cria duas versões leves para longe e o rosto que se mexe (mor_rosto_vivo.py): olhos
refeitos, boca fechada com corte de verdade, sete formas e a ficha <nome>_rosto.json que o shader Zeldexile/Villager usa.
Uso: blender -b --python mor_corpo.py -- nome    (MOR_SAIDA=pasta grava fora do jogo, para prova)"""
import os, sys
import bpy
import numpy as np
AQUI = os.path.dirname(os.path.abspath(__file__)); RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..'))
sys.path.insert(0, AQUI); from mor_rosto_vivo import Rosto, suave
PROVA = os.environ.get('MOR_SAIDA')
FONTE = os.path.join(RAIZ, 'Art', 'Meshy', 'moradores'); OUT = PROVA or os.path.join(RAIZ, 'Builds', 'moradores')
JOGO = PROVA or os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned', 'Moradores')
nome = sys.argv[sys.argv.index('--') + 1]
# canto de baixo, à esquerda, das fotos de mor_rosto.py
x0, z0 = dict(zefa=(-.1335, 1.333), jurema=(-.14, 1.2912), damiao=(-.13, 1.608), bento=(-.134, 1.5327), raimundo=(-.13, 1.4728), halina=(-.1374, 1.45),
              hideo=(-.13, 1.4218), tico=(-.1329, 1.0811), tiao=(-.13, 1.5203), cida=(-.1372, 1.3904))[nome]
ros = Rosto(nome, x0, z0)

bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.join(FONTE, nome + '_rig.fbx'))
ro = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]; o = [m for m in bpy.data.objects if m.type == 'MESH'][0]
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
ro.animation_data_clear()
for b in ro.pose.bones: b.matrix_basis.identity()
bpy.ops.object.select_all(action='SELECT'); bpy.context.view_layer.objects.active = ro
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
ro.name = ro.data.name = 'mor'; o.name = o.data.name = nome
bpy.ops.object.mode_set(mode='EDIT')
for v in ('head_end', 'headfront'):
    if v in ro.data.edit_bones: ro.data.edit_bones.remove(ro.data.edit_bones[v])
bpy.ops.object.mode_set(mode='OBJECT')
for v in ('head_end', 'headfront'):
    if v in o.vertex_groups: o.vertex_groups.remove(o.vertex_groups[v])
cab = ro.data.bones['Head'].head_local.copy(); alt = max(v.co.z for v in o.data.vertices)

# ---------------------------------------------------------------- malha: solda, normais lisas
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
antes = len(o.data.vertices)
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=alt * 4e-5)
bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode='OBJECT'); bpy.ops.object.shade_smooth()
o.data.use_auto_smooth = True; o.data.auto_smooth_angle = 1.35
me = o.data; print('[cor]', nome, 'alt', round(alt, 3), 'verts', antes, '->', len(me.vertices), 'tris', len(me.polygons), 'cabeca', [round(x, 3) for x in cab])

# ---------------------------------------------------------------- textura
img = [i for i in bpy.data.images if i.size[0] > 0][0]; W, H = img.size
px = np.array(img.pixels[:], np.float32).reshape(H, W, 4); px[..., 3] = 1.
n = len(me.vertices); P = np.array([v.co[:] for v in me.vertices]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); me.calc_loop_triangles()
T = np.array([t.loops[:] for t in me.loop_triangles]); TV = np.array([t.vertices[:] for t in me.loop_triangles])
nor = np.cross(P[TV[:, 1]] - P[TV[:, 0]], P[TV[:, 2]] - P[TV[:, 0]]); nor /= np.linalg.norm(nor, axis=1)[:, None] + 1e-12


def texels(cx, cz, rx, rz, vira=-.12):
    """Todo texel do rosto dentro da caixa vista de frente: linha, coluna, x e z relativos."""
    C = P[TV].mean(1); perto = np.where((np.abs(C[:, 0] - cx) < rx * 2.4) & (np.abs(C[:, 2] - cz) < rz * 3.2) & (C[:, 1] < cab.y - .01) & (nor[:, 1] < vira))[0]; L = []
    for t in perto:
        a, b, c = uv[T[t]] * (W, H) - .5; lo = np.floor(np.minimum(np.minimum(a, b), c)).astype(int) - 1; hi = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1
        X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9: continue
        w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; w0 = 1 - w1 - w2
        k = (w0 > -.12) & (w1 > -.12) & (w2 > -.12)        # um pouco além da borda: sem fresta na emenda
        if not k.any(): continue
        q = w0[k, None] * P[TV[t, 0]] + w1[k, None] * P[TV[t, 1]] + w2[k, None] * P[TV[t, 2]]
        L.append(np.stack([np.clip(Y[k], 0, H - 1), np.clip(X[k], 0, W - 1), q[:, 0] - cx, q[:, 2] - cz], 1))
    return np.concatenate(L) if L else np.zeros((0, 4))


px = ros.pinta(px, texels)
os.makedirs(JOGO, exist_ok=True)
novo = bpy.data.images.new(nome + '_cor', W, H, alpha=True); novo.alpha_mode = 'CHANNEL_PACKED'; novo.pixels = px.ravel(); novo.filepath_raw = os.path.join(JOGO, nome + '_cor.png'); novo.file_format = 'PNG'; novo.save()

# ---------------------------------------------------------------- versões de longe
def leve(sufixo, razao):
    c = o.copy(); c.data = o.data.copy(); c.name = c.data.name = nome + sufixo; bpy.context.scene.collection.objects.link(c)
    m = c.modifiers.new('d', 'DECIMATE'); m.ratio = razao; bpy.ops.object.select_all(action='DESELECT'); c.select_set(True); bpy.context.view_layer.objects.active = c
    while c.modifiers.find('d') > 0: bpy.ops.object.modifier_move_up(modifier='d')
    bpy.ops.object.modifier_apply(modifier='d'); c.data.use_auto_smooth = False; print('[cor]', nome + sufixo, 'tris', len(c.data.polygons)); return c


l1, l2 = leve('_lod1', .32), leve('_lod2', .085)

# ---------------------------------------------------------------- o rosto que se mexe, só na malha de perto
def cinza(malha):
    """Vértices de pelo grisalho (o bigode do Bento): não descem com o queixo."""
    uv = np.array([l.uv[:] for l in malha.uv_layers[0].data]); i = np.clip((uv * (W, H)).astype(int), 0, (W - 1, H - 1)); c = px[i[:, 1], i[:, 0], :3]; g = ((c.max(1) - c.min(1)) < .10).astype(float)
    v = np.array([l.vertex_index for l in malha.loops]); return np.bincount(v, g, len(malha.vertices)) / np.maximum(np.bincount(v, minlength=len(malha.vertices)), 1) > .5


ros.corta(o, cab, cinza(o.data)); ros.camadas(o, cab); ros.formas(o, cab, cinza(o.data)); ros.forra(o); ros.ficha(JOGO); ros.longe(l1); ros.longe(l2)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, nome + '.blend'))
bpy.ops.object.select_all(action='DESELECT')
for y in (o, l1, l2, ro): y.select_set(True)
bpy.context.view_layer.objects.active = ro
bpy.ops.export_scene.fbx(filepath=os.path.join(JOGO, nome + '.fbx'), bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                         add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type='NONE')
