import bpy, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k51d.blend'); O=bpy.data.objects; c,k,b=O['Camisa'],O['Calca'],O['corpo']
for n,a,d,l,S in (('a',(-0.004,-0.12,0.94),(0,-1,0.1),0.14,[k,c]),('b',(0.07,0.0,1.45),(0.6,-1,1.2),0.16,[b,c]),('c',(-0.004,-0.05,1.40),(0,-1,0.5),0.2,[b,c]),('d',(0.12,-0.05,0.985),(1,-0.8,0.2),0.18,[k,c])):
    a=np.array(a); foto('_zo-'+n,tuple(a+unit(np.array(d))*0.8),tuple(a),l,res=(640,640),modo='cor',so=S)
