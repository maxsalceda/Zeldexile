import bpy, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k51b.blend'); O=bpy.data.objects
D={}
for nm in ('Camisa','Calca','corpo'):
    o=O[nm]; X,F,UV=le(o); im=[n.image for m in o.data.materials for n in m.node_tree.nodes if n.type=='TEX_IMAGE']
    print('UV',nm,[(i.name,i.filepath,tuple(i.size)) for i in im], 'camadas',[u.name for u in o.data.uv_layers])
    N=normais_np(X,F); mf=np.array([p.material_index for p in o.data.polygons])
    D[nm+'_X']=X; D[nm+'_F']=F; D[nm+'_UV']=UV; D[nm+'_N']=N; D[nm+'_m']=mf
np.savez(os.path.join(OUT,'_uv_roupa.npz'),**D)
S=[O['corpo']]
for i,(a,d,l) in enumerate((((0.10,-0.12,0.03),(0.4,-1,0.9),0.24),((0.10,-0.12,0.03),(0.05,-0.6,1.4),0.24))):
    a=np.array(a); foto('_pd-%d'%i,tuple(a+unit(np.array(d))*0.8),tuple(a),l,res=(700,700),modo='cor',so=S)
