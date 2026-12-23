import bpy, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
from kaya_poses import pose
import kaya_rig as KR
from mathutils import Vector
abre('k52.blend'); O=bpy.data.objects; arm=O['Kaya']; corpo=O['corpo']; cam=O['Camisa']
a=argumentos(); q=a[0] if a else 'tudo'
W,nm=matriz_pesos(cam); X,F,_=le(cam); ic={k:i for i,k in enumerate(nm)}
A=np.array(arm.data.bones['LeftArm'].head_local); B=np.array(arm.data.bones['LeftForeArm'].head_local); e=(B-A)/np.linalg.norm(B-A)
br=W[:,[ic[k] for k in nm if k.startswith('Left') and ('Arm' in k) and k!='LeftShoulder']].sum(1); meia=W[:,ic['LeftShoulderHalf']]
t=(X-A)@e; m=X[:,0]>A[0]-0.03; rel=X-A-np.outer(t,e); baixo=rel[:,2]<0
for k in range(-4,20,2):
    for nomeb,s2 in (('baixo',m&baixo),('alto',m&~baixo)):
        s=s2&(t>k/100)&(t<=(k+2)/100)
        if s.sum()>5: print('DB t %3d cm %s n %4d braço %.2f..%.2f meia %.2f' % (k,nomeb,s.sum(),br[s].min(),np.median(br[s]),np.median(meia[s])))
Wc,nc=matriz_pesos(corpo); Xc,Fc,_=le(corpo); jc={k:i for i,k in enumerate(nc)}
d=np.linalg.norm(Xc-B,axis=1); 
s=(d<0.07); fr=Wc[:,[jc[k] for k in nc if k.startswith('LeftForeArm')]].sum(1); ap=Wc[:,[jc[k] for k in nc if k.startswith('LeftArm')]].sum(1); mh=Wc[:,jc['LeftElbowHalf']]
tz=(Xc-B)@e
for k in range(-6,7):
    z=s&(tz>k/100)&(tz<=(k+1)/100); tr=z&(Xc[:,1]>B[1]+0.02)
    if tr.sum()>3: print('DB cotovelo atrás t %2d cm n %3d braço %.2f meia %.2f antebraço %.2f' % (k,tr.sum(),ap[tr].mean(),mh[tr].mean(),fr[tr].mean()))
corpo.color=(0.80,0.50,0.32,1); cam.color=(0.95,0.95,0.92,1)
for o in bpy.data.objects:
    if o.type=='MESH': o.hide_render = o.name not in ('corpo','Camisa')
def f(n,de,al,l,so): foto('_db-'+n,Vector(de),Vector(al),l,(640,640),'objeto',so=[O[k] for k in so]) 
solta_pose(arm); aponta_osso(arm,'LeftArm',(0.2,0,-1)); dobra_osso(arm,'LeftForeArm',(0,-1,0.2),140); KR.resolve(arm)
c=arm.matrix_world@arm.pose.bones['LeftForeArm'].head
for n,v in (('c1',(0,1,0.1)),('c2',(1,0.2,0)),('c3',(0.5,0.8,-0.5))): f(n,c+Vector(v).normalized()*2,c,0.22,['corpo'])
pose(arm,'alto'); KR.resolve(arm); c=arm.matrix_world@arm.pose.bones['LeftArm'].head+Vector((0.03,0,0.02))
for n,v in (('m1',(1,0,0)),('m2',(1,-1,0)),('m3',(0.2,-1,0))): f(n,c+Vector(v).normalized()*2,c,0.5,['corpo','Camisa'])
