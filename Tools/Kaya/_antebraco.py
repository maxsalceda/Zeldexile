import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
from mathutils import Vector
from mathutils.bvhtree import BVHTree
abre('k52.blend'); O=bpy.data.objects
rig=json.load(open(os.path.join(OUT,'k52_rig.json'))); J={k:np.array(v) for k,v in rig['juntas'].items()}
print('MED objs',[o.name for o in O if o.type=='MESH'])
c=[o for o in O if o.type=='MESH' and 'orpo' in o.name][0]
X,F,UV=le(c)
b=BVHTree.FromPolygons([Vector(p) for p in X],[tuple(int(i) for i in f) for f in F])
Q=np.array(rig['maos']['Left']['quadro'])
a,w=J['LeftForeArm'],J['LeftHand']; e=unit(w-a); dorso=unit(-Q[:,2]-e*(-Q[:,2]@e)); lado=np.cross(e,dorso)
print('MED antebraco',np.linalg.norm(w-a))
for t in (0.06,0.08,0.09,0.10,0.12,0.15,0.2):
    p=a+e*t; r=[]
    for ang in range(0,360,45):
        d=np.cos(np.radians(ang))*dorso+np.sin(np.radians(ang))*lado
        h=b.ray_cast(Vector(p),Vector(d)); r.append(round(h[3]*1000) if h[0] else None)
    print('MED t=%.2f raios (0=dorso)'%t,r)
# costas: superficie da camisa atras do peito
s=O.get('Kaya_Camisa') or O.get('Camisa')
if s:
    Xs,Fs,_=le(s); bs=BVHTree.FromPolygons([Vector(p) for p in Xs],[tuple(int(i) for i in f) for f in Fs])
    for z in (-0.12,-0.08,-0.04,0,0.03,0.06,0.10,0.14):
        l=[]
        for x in (-0.12,-0.06,0,0.06,0.12):
            o=J['Spine2']+np.array([x,0.5,z]); h=bs.ray_cast(Vector(o),Vector((0,-1,0))); l.append(round((h[0][1]-J['Spine2'][1])*1000) if h[0] else None)
        print('MED costas z=%+.2f'%z,l)
print('MED Spine2',J['Spine2'].round(3),'costas',J.get('Encaixe_Costas'))
