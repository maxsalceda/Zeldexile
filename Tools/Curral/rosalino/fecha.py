"""10. junta malha, planificação e pintura em Builds/curral/boiadeiro.blend"""
import bpy,sys
S,R=sys.argv[-2:]; bpy.ops.wm.open_mainfile(filepath=S+'/uv.blend'); o=bpy.data.objects['boiadeiro']; im=bpy.data.images.load(R+'/Builds/curral/boiadeiro_cor.png'); im.alpha_mode='NONE'
o.data.uv_layers[0].name='UVMap'; m=bpy.data.materials.new('boiadeiro'); m.use_nodes=True; n=m.node_tree.nodes.new('ShaderNodeTexImage'); n.image=im; m.node_tree.links.new(n.outputs[0],[x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED'][0].inputs['Base Color']); o.data.materials.clear(); o.data.materials.append(m)
for p in o.data.polygons: p.material_index=0
bpy.ops.wm.save_as_mainfile(filepath=R+'/Builds/curral/boiadeiro.blend')
