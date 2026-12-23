import bpy, sys, numpy as np
sys.path.insert(0, r'D:\19 - Zeldexile\Tools\Kaya')
from kaya_util import *
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k53.blend')
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); arm.data.pose_position = 'POSE'
c = bpy.data.objects['Kaya_Corpo']
def un(v): v=np.asarray(v,float); return v/np.linalg.norm(v)
def P(n): return np.array(arm.data.bones[n].head_local)
SH=(0.85,1.1,0.75); RX={'Index':-5,'Middle':0,'Ring':4,'Pinky':8}
def dobra(l, fold):
    w=P(l+'Hand'); i=P(l+'HandIndex1'); p=P(l+'HandPinky1')
    z=un(np.cross(i-w,p-w)); 
    if (P(l+'HandThumb4')-w)@z<0: z=-z
    for d in RX:
        j=[P('%sHand%s%d'%(l,d,k)) for k in (1,2,3,4)]
        al=j[3]-j[1]; al=al-z*(al@z); ax=un(np.cross(al,z))
        e=np.clip(fold/22,0,1)*np.clip((56-fold)/30,0,1); b=fold+RX[d]*e
        for k in range(3): dobra_osso(arm,'%sHand%s%d'%(l,d,k+1),z,b*SH[k]) if False else gira_osso(arm,'%sHand%s%d'%(l,d,k+1),ax,b*SH[k])
    y=un(np.mean([P('%sHand%s1'%(l,d)) for d in RX],axis=0)-w); y=un(y-z*(y@z)); x=np.cross(z,y)
    if (i-p)@x<0: x=-x
    return w,x,y,z
for fold in (0,18,75,95):
    solta_pose(arm)
    for l in ('Left','Right'):
        w,x,y,z=dobra(l,fold); c0=w+y*0.07+z*0.01
        for v,dv in (('palma',z),('dorso',-z),('polegar',un(x+z*0.4)),('nos',un(y-z*0.6))):
            foto('_mf_%s_%d_%s'%(l[0],fold,v),tuple(c0+dv*0.35),tuple(c0),0.21,res=(640,640),modo='forma',so=[c])
print('MF pronto')
