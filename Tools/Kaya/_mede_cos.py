import bpy, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
from mathutils import Vector
from mathutils.bvhtree import BVHTree
abre('k51b.blend'); O=bpy.data.objects
def arv(X,F): return BVHTree.FromPolygons([Vector(p) for p in X],[tuple(int(i) for i in f) for f in F])
Xc,Fc,UVc=le(O['Calca']); Xs,Fs,_=le(O['Camisa']); Xb,Fb,_=le(O['corpo'])
# componentes por vértice
def comp(F,n):
    p=np.arange(n)
    def r(i):
        while p[i]!=i: p[i]=p[p[i]]; i=p[i]
        return i
    for a,b,c in F:
        ra,rb,rc=r(a),r(b),r(c); m=min(ra,rb,rc); p[ra]=p[rb]=p[rc]=m
    return np.array([r(i) for i in F[:,0]])
for nm,X,F in (('Calca',Xc,Fc),('Camisa',Xs,Fs)):
    c=comp(F,len(X)); u,k=np.unique(c,return_counts=True)
    for i in np.argsort(-k)[:26]:
        P=X[F[c==u[i]].ravel()]; print('CO %s comp faces %5d  x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f'%(nm,k[i],*[v for a in range(3) for v in (P[:,a].min(),P[:,a].max())]))
Tc,Ts,Tb=arv(Xc,Fc),arv(Xs,Fs),arv(Xb,Fb)
ax=np.array([-0.004,0.008])
px=pixels([i for i in bpy.data.images if 'traje' in i.name][0])
def raio(T,z,a,todos=False):
    d=np.array([np.cos(a),np.sin(a),0]); o=np.array([ax[0],ax[1],z]); hs=[]; r=0.30
    while r>0.02 and len(hs)<8:
        h=T.ray_cast(Vector(o+d*r),Vector(-d),r-0.02)
        if h[0] is None: break
        q=np.hypot(h[0][0]-ax[0],h[0][1]-ax[1]); hs.append((q,h[2])); r=q-0.0002
    return hs
for k in range(0,16):
    a=-np.pi/2+k*np.pi/8
    print('CO th=%4d'%np.degrees(a), 'camisa', ' '.join('%.2f:%s'%(z,'/'.join('%d'%(h[0]*1000) for h in raio(Ts,z,a)[:3])) for z in (0.995,1.0,1.005,1.01,1.02)))
    print('CO     calça', ' '.join('%.3f:%s'%(z,'/'.join('%.0f'%(h[0]*1000) for h in raio(Tc,z,a)[:3])) for z in np.arange(0.955,1.022,0.005)))
    print('CO     corpo', ' '.join('%.3f:%.0f'%(z,raio(Tb,z,a)[0][0]*1000) for z in (0.96,0.98,1.0,1.02)))
    s=''
    for z in np.arange(0.955,1.020,0.004):
        h=raio(Tc,z,a)
        if h:
            c=amostra(px,UVc[h[0][1]].mean(0)[None])[0,:3]; s+='%.3f:%s '%(z,'C' if c[0]>=c[2]-0.03 and c.mean()>0.45 else 'e' if c.mean()<0.32 else 'a')
    print('CO     cor',s)
V=[('a',(0,-0.12,0.985),(0,-1,0.1),0.36),('b',(0,0.12,0.985),(0,1,0.1),0.36),('c',(0.14,0,0.985),(1,0,0.1),0.30),('d',(0,-0.10,0.96),(0.1,-1,0.15),0.16)]
for n,a,d,l in V:
    a=np.array(a); foto('_cs-'+n,tuple(a+unit(np.array(d))*0.9),tuple(a),l,res=(640,640),modo='forma',so=[O['Calca']])
