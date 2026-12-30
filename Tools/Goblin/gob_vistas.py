"""Vistas de revisão do goblin com a luz do jogo: dois tons, traço de casco e as contas em Gamma, como em Goblin.shader.
Uso: blender -b goblin.blend --python gob_vistas.py [-- vista...]"""
import bpy, math, os, sys
from mathutils import Vector
OUT = os.environ.get('GOB_SAIDA') or os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Builds', 'goblin')
so = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
sc = bpy.context.scene; o = bpy.data.objects['goblin']; me = o.data
sc.render.engine = 'BLENDER_EEVEE'; sc.eevee.taa_render_samples = 24; sc.view_settings.view_transform = 'Raw'; sc.eevee.shadow_cascade_size = '4096'; sc.eevee.use_soft_shadows = False
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.46, .58, .40, 1)
im = bpy.data.images.load(os.path.join(OUT, 'goblin_cor.png'), check_existing=False); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'
m = me.materials[0]; nt = m.node_tree; N = nt.nodes; N.clear(); L = nt.links.new
def no(t, **k):
    n = N.new(t)
    for a, b in k.items(): setattr(n, a, b)
    return n
tx = no('ShaderNodeTexImage', image=im); df = no('ShaderNodeBsdfDiffuse'); df.inputs[0].default_value = (1, 1, 1, 1); rgb = no('ShaderNodeShaderToRGB'); L(df.outputs[0], rgb.inputs[0])
rp = no('ShaderNodeValToRGB'); L(rgb.outputs[0], rp.inputs[0]); e = rp.color_ramp.elements; e[0].position = .03; e[0].color = (.62, .60, .70, 1); e[1].position = .09; e[1].color = (1.06, 1.03, .98, 1)
mu = no('ShaderNodeMixRGB', blend_type='MULTIPLY'); mu.inputs[0].default_value = 1; L(tx.outputs[0], mu.inputs[1]); L(rp.outputs[0], mu.inputs[2]); em = no('ShaderNodeEmission'); L(mu.outputs[0], em.inputs[0]); ou = no('ShaderNodeOutputMaterial'); L(em.outputs[0], ou.inputs[0])
k = bpy.data.materials.new('casco'); k.use_nodes = True; k.use_backface_culling = True; k.shadow_method = 'NONE'; n = k.node_tree.nodes; n.clear(); e = n.new('ShaderNodeEmission'); e.inputs[0].default_value = (.09, .055, .055, 1); u = n.new('ShaderNodeOutputMaterial'); k.node_tree.links.new(e.outputs[0], u.inputs[0])
me.materials.append(k); g = o.vertex_groups.new(name='casco'); cor = me.color_attributes['traco'].data; pe = {}
for l in me.loops: pe[l.vertex_index] = cor[l.index].color[0]
for i, x in pe.items(): g.add([i], x, 'REPLACE')
s = o.modifiers.new('casco', 'SOLIDIFY'); s.thickness = -.0050; s.offset = -1; s.use_flip_normals = True; s.use_rim = False; s.material_offset = 1; s.vertex_group = 'casco'; s.thickness_vertex_group = 0.
sun = bpy.data.lights.new('s', 'SUN'); sun.energy = 3; sun.angle = 0; so_ = bpy.data.objects.new('s', sun); sc.collection.objects.link(so_)
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; cam.type = 'ORTHO'
H = Vector((0, -.10, 1.03)); C = Vector((0, -.02, .68)); M = Vector((-.47, -.04, .42))
for nome, a, e, c, t, px in (('f', 0, 0, C, 1.46, 900), ('q', 35, 10, C, 1.46, 900), ('l', 90, 0, C, 1.46, 900), ('c', 180, 5, C, 1.46, 900), ('rf', 0, 0, H, .66, 900), ('rq', -35, 8, H, .66, 900), ('tq', 150, 15, H, .80, 900), ('m', -50, 0, M, .42, 900),
                             ('mc', 200, 5, M, .42, 900), ('t', 10, 0, Vector((0, -.05, .66)), .52, 900), ('pe', 25, 35, Vector((0, -.05, .12)), .46, 900), ('o', 20, 5, Vector((.33, -.05, 1.05)), .42, 900), ('jogo', 25, 12, C, 5.2, 900), ('sai', 30, 0, Vector((0, 0, .47)), .46, 900)):
    if so and nome not in so: continue
    sc.render.resolution_x = sc.render.resolution_y = px; a, e = math.radians(a), math.radians(e); d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))); co.location = c + d * 5; q = (-d).to_track_quat('-Z', 'Y'); co.rotation_euler = q.to_euler(); cam.ortho_scale = t
    so_.rotation_euler = (q @ Vector((.50, -.62, -.60))).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = os.path.join(OUT, f'm_{nome}.png'); bpy.ops.render.render(write_still=True)
