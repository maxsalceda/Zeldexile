"""Prova das pedras prontas, sem abrir o jogo: blender -b -P ped_ve.py -- <pasta com pedras.bytes e as duas pinturas> <imagem> [l = versão de longe] [giro]"""
import bpy, sys, struct, math, numpy as np
D, SAI, qual, giro = (sys.argv[sys.argv.index('--') + 1:] + ['p', '0'])[:4] if len(sys.argv) - sys.argv.index('--') < 5 else sys.argv[sys.argv.index('--') + 1:]
b = open(D + '/pedras.bytes', 'rb').read(); i = 4; L = []
for _ in range(struct.unpack_from('<i', b)[0]):
    n = struct.unpack_from('<i', b, i)[0]; nome = b[i + 4:i + 4 + n].decode(); i += 8 + n; ms = []
    for _ in 'pl':
        v, t = struct.unpack_from('<ii', b, i); i += 8; a = []
        for k, d in ((v * 3, '<f4'), (v * 3, '<f4'), (v * 2, '<f4'), (t * 3, '<i4')): a.append(np.frombuffer(b, d, k, i)); i += k * 4
        ms.append(a)
    L.append((nome, ms['pl'.index(qual)]))
bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; m = bpy.data.materials.new('p'); m.use_nodes = True; t = m.node_tree; B = t.nodes['Principled BSDF']; B.inputs['Roughness'].default_value = 1; B.inputs['Specular'].default_value = 0
def tex(n): x = t.nodes.new('ShaderNodeTexImage'); x.image = bpy.data.images.load(f'{D}/{n}.png'); x.image.colorspace_settings.name = 'Non-Color'; return x
a, r = tex('pedras_tom'), tex('pedras_relevo'); sep = t.nodes.new('ShaderNodeSeparateRGB'); t.links.new(a.outputs[0], sep.inputs[0])
def conta(op, x, y): k = t.nodes.new('ShaderNodeMath'); k.operation = op; t.links.new(x, k.inputs[0]); (t.links.new(y, k.inputs[1]) if hasattr(y, 'node') else setattr(k.inputs[1], 'default_value', y)); return k.outputs[0]
tom = conta('MULTIPLY', conta('MULTIPLY', sep.outputs[0], 2.), sep.outputs[2]); mix = t.nodes.new('ShaderNodeMixRGB'); mix.inputs[1].default_value = (.40, .385, .36, 1); mix.inputs[2].default_value = (.13, .20, .05, 1); t.links.new(sep.outputs[1], mix.inputs[0])
mu = t.nodes.new('ShaderNodeMixRGB'); mu.blend_type = 'MULTIPLY'; mu.inputs[0].default_value = 1; t.links.new(mix.outputs[0], mu.inputs[1]); t.links.new(tom, mu.inputs[2]); t.links.new(mu.outputs[0], B.inputs['Base Color'])
# relevo guardado nos eixos da Unity: troca y e z
s2 = t.nodes.new('ShaderNodeSeparateRGB'); c2 = t.nodes.new('ShaderNodeCombineRGB'); t.links.new(r.outputs[0], s2.inputs[0])
for x, y in ((0, 0), (1, 2), (2, 1)): t.links.new(s2.outputs[x], c2.inputs[y])
nm = t.nodes.new('ShaderNodeNormalMap'); nm.space = 'OBJECT'; t.links.new(c2.outputs[0], nm.inputs['Color']); t.links.new(nm.outputs[0], B.inputs['Normal'])
x0 = y0 = 0; alto = 0; col = 0
for k, (nome, (v, n, u, f)) in enumerate(L):
    P = v.reshape(-1, 3)[:, [0, 2, 1]]; me = bpy.data.meshes.new(nome); F = f.reshape(-1, 3)[:, ::-1]; me.from_pydata(P.tolist(), [], F.tolist()); me.uv_layers.new().data.foreach_set('uv', u.reshape(-1, 2)[F.ravel()].ravel())
    me.polygons.foreach_set('use_smooth', [True] * len(F)); me.materials.append(m); o = bpy.data.objects.new(nome, me); s.collection.objects.link(o); w = np.linalg.norm(P[:, :2], axis=1).max() * 2
    if x0 + w > 44: x0 = 0; y0 -= alto + 1.0; alto = 0
    o.location = (x0 + w / 2, y0 - w / 2, 0); o.rotation_euler[2] = math.radians(float(giro)); x0 += w + .5; alto = max(alto, w)
for x in (0,):
    bpy.ops.mesh.primitive_cylinder_add(radius=.28, depth=1.8, location=(-1.2, -4, .9))
bpy.ops.mesh.primitive_plane_add(size=200, location=(20, 0, 0)); g = bpy.data.materials.new('g'); g.diffuse_color = (.2, .3, .1, 1); g.use_nodes = True; g.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.10, .17, .04, 1); bpy.context.object.data.materials.append(g)
su = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); su.data.energy = 4; su.data.angle = .02; su.rotation_euler = (math.radians(48), 0, math.radians(35)); s.collection.objects.link(su); w = bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.35, .45, .6, 1)
yb = y0 - alto; ca = bpy.data.cameras.new('c'); ca.type = 'ORTHO'; ca.ortho_scale = 48; co = bpy.data.objects.new('c', ca); s.collection.objects.link(co); s.camera = co
e = math.radians(38); d = np.array([0, -math.cos(e), math.sin(e)]); co.location = np.array([22, yb / 2, 1]) + d * 80; co.rotation_euler = (math.pi / 2 - e, 0, 0)
s.render.engine = 'BLENDER_EEVEE'; s.eevee.use_gtao = True; s.eevee.shadow_cascade_size = '4096'; s.view_settings.view_transform = 'Standard'; s.render.resolution_x = 1900; s.render.resolution_y = int(1900 * (-yb * math.sin(e) + 7) / 48); s.render.filepath = SAI; bpy.ops.render.render(write_still=True)
