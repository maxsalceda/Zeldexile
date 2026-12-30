"""Folha da Luzia com cor e luz de desenho, perto da do jogo, para conferir antes de exportar:
blender -b --factory-startup -P Tools/CorpoBase/lz_vista.py -- saida.png largura altura "forma=peso,...|giro|altura do centro|altura do quadro|sol" ...   (forma "mood:nome" não há: só pesos)"""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/CorpoBase')
from cb_util import *
import bpy, math
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]; sai, L, H_, poses = a[0], int(a[1]), int(a[2]), a[3:]; LZ = OUT + '/luzia'
import glob; blend = LZ + '/' + os.environ.get('LZ', 'luzia_pronta') + '.blend'; bpy.ops.wm.open_mainfile(filepath=blend); O = bpy.data.objects; sc = bpy.context.scene
PELE = (.56, .36, .26); M = JOGO + '/Moradores/'
def mat(nome):
    n = nome.split('.')[0]; t = LZ + '/tex/%s_cor.png' % n
    if n in ('corpo', 'maos', 'cabeca'): return M + 'base_mulher_%s_cor.png' % n, [c / .86 for c in PELE], 'pele'
    if n == 'luzia_rosto': return t, [c / .86 for c in PELE], 'pele'
    if n == 'roupa': return M + 'base_mulher_roupa_cor.png', (.62, .60, .56), 'pano'
    return (t if os.path.exists(t) else None), (1, 1, 1), 'olho' if 'olhos' in n else 'pele' if n.startswith('luzia_boca') or n.startswith('luzia_tracos') else 'pano'
lin = lambda c: tuple((v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4) for v in c)
for m in bpy.data.materials:
    arq, tinta, tipo = mat(m.name); m.use_nodes = True; N = m.node_tree.nodes; K = m.node_tree.links.new; N.clear(); s = N.new('ShaderNodeOutputMaterial'); e = N.new('ShaderNodeEmission'); K(e.outputs[0], s.inputs[0]); mu = N.new('ShaderNodeMixRGB'); mu.blend_type = 'MULTIPLY'; mu.inputs[0].default_value = 1; mu.inputs[2].default_value = (*lin(tinta), 1)
    if m.name == 'luzia_cabelo':                                       # a conta do shader do cabelo (ToonOutlineTextured, ZX_HAIR), por ponto
        c = cor_de(O['Luzia_Cabelo']); lz_ = lambda *v: np.array(lin(v)); T_ = json.load(open(RAIZ + '/Tools/CorpoBase/luzia.json', encoding='utf-8'))['cabelo_tintas']; k = np.clip(c[:, :1] * .7 + (c[:, 2:3] - .5) * .6, 0, 1); d_ = np.array(lin(T_['base'])) * (1 - k) + np.array(lin(T_['ponta'])) * k; q = c[:, 3:4] * T_['mecha'][3]; d_ = d_ * (1 - q) + np.array(lin(T_['mecha'][:3])) * q; q = ss(.14, .60, c[:, 1:2]); d_ = np.array(lin(T_['fundo'])) * (1 - q) + d_ * q
        O['Luzia_Cabelo'].data.color_attributes.new('Vista', 'FLOAT_COLOR', 'POINT').data.foreach_set('color', np.hstack([d_, np.ones((len(d_), 1))]).astype(np.float32).ravel()); at = N.new('ShaderNodeVertexColor'); at.layer_name = 'Vista'; K(at.outputs[0], mu.inputs[1])
    elif arq: im = N.new('ShaderNodeTexImage'); im.image = bpy.data.images.load(arq, check_existing=True); K(im.outputs[0], mu.inputs[1])
    else: mu.inputs[1].default_value = (.5, .5, .5, 1); print('[lz] sem textura', m.name)
    if tipo == 'olho': K(mu.outputs[0], e.inputs[0]); continue
    d = N.new('ShaderNodeBsdfDiffuse'); r = N.new('ShaderNodeShaderToRGB'); ra = N.new('ShaderNodeValToRGB'); K(d.outputs[0], r.inputs[0]); K(r.outputs[0], ra.inputs[0]); ra.color_ramp.elements[0].position = .10; ra.color_ramp.elements[1].position = .16; ra.color_ramp.elements[0].color = (*lin((.75, .63, .61) if tipo == 'pele' else (.75, .69, .66)), 1); v = N.new('ShaderNodeMixRGB'); v.blend_type = 'MULTIPLY'; v.inputs[0].default_value = 1; K(mu.outputs[0], v.inputs[1]); K(ra.outputs[0], v.inputs[2]); K(v.outputs[0], e.inputs[0])
for o in O:
    if o.type == 'MESH' and '_lod' in o.name: o.hide_render = True
arm = O['Mulher']; arm.data.pose_position = 'REST'; r = sc.render; r.engine = 'BLENDER_EEVEE'; r.resolution_x, r.resolution_y = L, H_; sc.eevee.taa_render_samples = 16; sc.view_settings.view_transform = 'Standard'; w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.42, .52, .60, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .0; r.film_transparent = True
so = bpy.data.objects.new('sol', bpy.data.lights.new('sol', 'SUN')); so.data.energy = 3; so.data.angle = 0; sc.collection.objects.link(so); cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; sc.eevee.shadow_cascade_size = '2048'; so.data.shadow_cascade_max_distance = 8
ro = O['Luzia_Rosto']; ks = ro.data.shape_keys.key_blocks; rig = json.load(open(M + 'base_mulher_rig.json', encoding='utf-8')); MV = {f['forma']: f for f in rig['rostoFormas']}; fs = []
for i, p in enumerate(poses):
    c = (p.split('|') + [''] * 6)[:6]; az = math.radians(float(c[1] or 0)); zc, zh, sol = float(c[2] or 1.58), float(c[3] or .30), float(c[4] or 40); pesos = {}
    for t in c[0].split(','):
        if t: k, v = t.split('='); pesos.update({k + s: float(v) for s in ('Left', 'Right')} if k + 'Left' in ks else {k: float(v)})
    for s in ('Left', 'Right'):
        if 'eyeBlink' + s in pesos: b = pesos['eyeBlink' + s]; pesos['eyeBlinkHalf' + s] = 4 * b * (1 - b)
    [setattr(k, 'value', pesos.get(k.name, 0)) for k in ks[1:]]; arm.data.pose_position = 'POSE'; S = {}
    for k, v in pesos.items():
        for j, q in zip(MV[k]['osso'], MV[k]['v']) if k in MV else (): S.setdefault(rig['rostoOssos'][j], np.zeros(3)); S[rig['rostoOssos'][j]] += v * np.array([-q['x'], -q['z'], q['y']])
    for b in arm.pose.bones: b.location = (arm.data.bones[b.name].matrix_local.to_3x3().inverted() @ Vector(S[b.name].tolist())) if b.name in S else (0, 0, 0)
    d = Vector((math.sin(az), -math.cos(az), .02)).normalized(); cam.location = Vector((0, -.02, zc)) + d * 4; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.data.ortho_scale = zh * max(1, L / H_); sd = Vector((math.sin(az + math.radians(sol)), -math.cos(az + math.radians(sol)), .75)); so.rotation_euler = (-sd).to_track_quat('-Z', 'Y').to_euler(); f = sai[:-4] + '_%d.png' % i; r.filepath = f; bpy.ops.render.render(write_still=True); fs.append(f)
cols = min(4, len(fs)); arr = []
for f in fs: im = bpy.data.images.load(f); q = np.empty(L * H_ * 4, np.float32); im.pixels.foreach_get(q); q = q.reshape(H_, L, 4); q[..., :3] = q[..., :3] * q[..., 3:] + np.array([.62, .70, .72]) * (1 - q[..., 3:]); q[..., 3] = 1; arr.append(q); os.remove(f)
while len(arr) % cols: arr.append(np.ones_like(arr[0]))
t = np.concatenate([np.concatenate(arr[i:i + cols], 1) for i in range(0, len(arr), cols)][::-1], 0); o = bpy.data.images.new('f', t.shape[1], t.shape[0]); o.pixels.foreach_set(t.ravel()); o.filepath_raw = sai; o.file_format = 'PNG'; o.save(); print('[lz] folha', sai)
