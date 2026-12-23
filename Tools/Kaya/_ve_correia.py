import bpy, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k52.blend'); O=bpy.data.objects
c=O['Correia']; im=bpy.data.images.load(os.path.join(OUT,'saida','kaya_correia_cor.png'))
m=bpy.data.materials.new('kaya_correia'); m.use_nodes=True; t=m.node_tree.nodes.new('ShaderNodeTexImage'); t.image=im
b=[x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED'][0]; m.node_tree.links.new(t.outputs[0],b.inputs[0]); m.node_tree.nodes.active=t
c.data.materials.append(m)
S=[O['corpo'],O['Camisa'],O['Calca'],O['Cabelo'],c]
for nm,de in (('f',(0,-1,0.1)),('c',(0,1,0.1)),('e',(0.8,-0.6,0.2)),('d',(-0.7,-0.7,0.4))):
    k=np.array([0.0,0.02,1.25]); foto('_co-'+nm,tuple(k+unit(np.array(de))*1.5),tuple(k),0.62,res=(600,700),modo='cor',so=S)
k=np.array([0.014,-0.12,1.30]); foto('_co-p',tuple(k+np.array([0.05,-0.6,0.1])),tuple(k),0.16,res=(600,700),modo='cor',so=S)
