import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k52.blend'); O=bpy.data.objects
S={}
for nm in ('Camisa','corpo'):
    X,F,_=le(O[nm]); T=X[F]
    for z in (1.30,1.27,1.25,1.23,1.21,1.19,1.17,1.15):
        m=(T[:,:,2].min(1)<z)&(T[:,:,2].max(1)>z)&(T[:,:,0].max(1)>-0.02); L=[]
        for t in T[m]:
            p=[]
            for i in range(3):
                a,b=t[i],t[(i+1)%3]
                if (a[2]-z)*(b[2]-z)<0: p.append(a+(b-a)*(z-a[2])/(b[2]-a[2]))
            if len(p)==2: L.append([p[0][0],p[0][1],p[1][0],p[1][1]])
        S['%s|%.2f'%(nm,z)]=np.array(L)
np.savez(os.path.join(OUT,'_corte.npz'),**S)
foto('_cc',Vector((0,-3,1.25)) if False else (0.1,-3,1.25),(0.1,0,1.25),0.7,(900,900),'forma',so=[O['Camisa']])
