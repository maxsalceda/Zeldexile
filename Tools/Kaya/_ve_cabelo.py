import bpy, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k51d.blend'); O=bpy.data.objects; h=O['Cabelo']; X,F,_=le(h); n=len(X); print('CB',n,len(F),X.min(0).round(3),X.max(0).round(3))
A=arestas_np(F,n); e=np.linalg.norm(X[A[:,0]]-X[A[:,1]],axis=1); alto=X[A].mean(1)[:,2]>1.70
print('CB aresta mediana',np.median(e)*1000,'alto',np.median(e[alto])*1000,np.percentile(e[alto],95)*1000)
for nm,a,d,l in (('a',(0,0.02,1.70),(1,0,0.05),0.24),('b',(0,0.02,1.70),(-1,0,0.05),0.24),('c',(0,0.02,1.70),(0.7,0.7,0.6),0.24),('d',(0,0.02,1.70),(0,-1,0.3),0.24)):
    a=np.array(a); foto('_cb-'+nm,tuple(a+unit(np.array(d))*0.8),tuple(a),l,res=(560,560),modo='forma',so=[h])
