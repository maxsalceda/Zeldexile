"""Prova da árvore pronta sem abrir o jogo.  blender -b -P arv_ve.py -- <nome> <pasta> <foto.png> [nivel 0..4] [angulos]
A luz imita a do jogo de longe: cor da copa pelo quanto de céu cada ramada vê. O juízo final é no executável."""
import bpy, sys, os, numpy as np, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from arv_lista import MEIO
a = sys.argv[sys.argv.index('--') + 1:]; nome, W, foto = a[:3]; nivel = int(a[3]) if len(a) > 3 else 1; ang = [float(x) for x in (a[4].split(',') if len(a) > 4 else ('0', '110'))]; perto = float(a[5]) if len(a) > 5 else 0
l = np.load(f'{W}/{nome}_lenho.npz'); seca = 'miolo0_V' not in l; f = None if seca else np.load(f'{W}/{nome}_folha.npz'); bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; s.render.engine = 'BLENDER_EEVEE'; s.view_settings.view_transform = 'Standard'; s.eevee.taa_render_samples = 16
s.world = bpy.data.worlds.new('w'); s.world.use_nodes = True; s.world.node_tree.nodes['Background'].inputs[0].default_value = (.35, .5, .66, 1)
def mat(nome, img=None, corte=False, sol=False):
    m = bpy.data.materials.new(nome); m.use_nodes = True; n = m.node_tree; n.nodes.clear(); o = n.nodes.new('ShaderNodeOutputMaterial'); e = n.nodes.new('ShaderNodeEmission'); c = n.nodes.new('ShaderNodeVertexColor'); c.layer_name = 'Col'; x = c.outputs[0]
    if img:
        t = n.nodes.new('ShaderNodeTexImage'); t.image = img; img.colorspace_settings.name = 'Non-Color'; g = n.nodes.new('ShaderNodeGamma'); g.inputs[1].default_value = 2.2; k = n.nodes.new('ShaderNodeMixRGB'); k.blend_type = 'MULTIPLY'; k.inputs[0].default_value = 1; n.links.new(t.outputs[0], k.inputs[1]); n.links.new(x, k.inputs[2]); n.links.new(k.outputs[0], g.inputs[0]); x = g.outputs[0]
    else: g = n.nodes.new('ShaderNodeGamma'); g.inputs[1].default_value = 2.2; n.links.new(x, g.inputs[0]); x = g.outputs[0]
    n.links.new(x, e.inputs[0])
    if corte:
        b = n.nodes.new('ShaderNodeBsdfTransparent'); y = n.nodes.new('ShaderNodeMixShader'); n.links.new(t.outputs[1], y.inputs[0]); n.links.new(b.outputs[0], y.inputs[1]); n.links.new(e.outputs[0], y.inputs[2]); n.links.new(y.outputs[0], o.inputs[0]); m.blend_method = 'CLIP'; m.alpha_threshold = .42
    else: n.links.new(e.outputs[0], o.inputs[0])
    return m
def malha(P, Q, cor, m, uv=None):
    me = bpy.data.meshes.new('x'); me.from_pydata(P.tolist(), [], Q.tolist()); at = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT'); at.data.foreach_set('color', np.concatenate([cor, np.ones((len(cor), 1))], 1).astype(np.float32).ravel())
    if uv is not None: me.uv_layers.new(name='uv').data.foreach_set('uv', uv.astype(np.float32).ravel())
    me.materials.append(m); o = bpy.data.objects.new('x', me); s.collection.objects.link(o)
def imagem(nome, A): h, w = A.shape[:2]; i = bpy.data.images.new(nome, w, h, alpha=True, float_buffer=True); i.pixels.foreach_set(np.concatenate([A[::-1], np.ones((h, w, 1))], 2).astype(np.float32).astype(np.float32).ravel()); i.update(); i.pack(); return i
sol = np.array([.45, -.5, .74]); media = None if seca else f['media']
j = nivel; P, N, F = l[f'lenho{j}_V'], l[f'lenho{j}_N'], l[f'lenho{j}_F']; malha(P, F, np.repeat((.55 + .55 * np.clip(N @ sol, 0, 1))[:, None], 3, 1) * (1 if j < 2 else l['lenho2_C'] if j == 2 else l['casca']), mat('casca', imagem('casca', l['EMIT'])) if j < 2 else mat('cano'), l[f'lenho{j}_U'] if j < 2 else None)
if not seca: c = 'miolo0' if nivel < 2 else 'miolo2' if nivel == 2 else f'casco{nivel}'; P, N, F = l[c + '_V'], l[c + '_N'], l[c + '_F']; malha(P, F, media * (.30 if nivel < 3 else .55) * (1 + (.8 * np.clip(N @ sol, 0, 1))[:, None]), mat('miolo'))
if nivel < 3 and not seca:
    fo = bpy.data.images.load(f'{W}/{nome}_ramada.png'); m = mat('folha', fo, True)
    for camada in (('perto', 'colado') if nivel == 0 else ('perto',) if nivel == 1 else ('meio',)):
        g = {k: f[f'{camada}_{k}'] for k in ('em', 'sobe', 'face', 'tam', 'ceu', 'cor', 'rola', 'fora')}; g['tam'] = g['tam'] * (MEIO if camada == 'meio' else 1); lado = np.cross(g['face'], g['sobe']) * np.where(g['rola'] > .5, 1, -1)[:, None]; P = []; UV = []; n = len(lado); q = np.floor(g['rola'] * 8) % 4
        for u, v in ((0, 0), (1, 0), (1, 1), (0, 1)): P.append(g['em'] + (lado * (u - .5) + g['sobe'] * (v - .42)) * g['tam'][:, None]); UV.append(np.stack([(q + .01 + u * .98) / 4, np.full(n, v)], 1))
        P = np.stack(P, 1).reshape(-1, 3); UV = np.stack(UV, 1).reshape(-1, 2); luz = np.clip(.62 + .75 * g['ceu'] + .25 * (g['fora'] @ sol), .5, 1.45); malha(P, np.arange(n * 4).reshape(-1, 4), np.repeat(np.repeat(luz[:, None], 3, 1), 4, 0), m, UV)
alt = 1.0; al = max(1.0, 2 * float(np.abs(l['lenho0_V' if seca else 'casco3_V'][:, :2]).max())); cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); s.collection.objects.link(cam); s.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = perto or al * 1.06; s.render.resolution_x = s.render.resolution_y = 900; fs = []
for g in ang:
    t = math.radians(g); alvo = np.array([0, 0, .5 if not perto else .62]); cam.location = alvo + np.array([math.sin(t) * 5, -math.cos(t) * 5, .6]); cam.rotation_euler = (math.radians(90 - math.degrees(math.atan(.6 / 5))), 0, t); s.render.filepath = f'{foto}.{len(fs)}.png'; bpy.ops.render.render(write_still=True); fs.append(s.render.filepath)
