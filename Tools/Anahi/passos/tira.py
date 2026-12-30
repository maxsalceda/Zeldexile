# Passa os dois clipes para rotações de mundo (delta contra a pose T do json), sem depender do repouso do Blender.
import bpy,sys,json
import numpy as np
from mathutils import Matrix,Quaternion,Vector
W=sys.argv[-1]
for c in('andar','parada'):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f'{W}/clipes/anahi_{c}.fbx',ignore_leaf_bones=False)
    a=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; sc=bpy.context.scene; f0,f1=map(int,a.animation_data.action.frame_range)
    B=[b.name for b in a.pose.bones]; par=[(b.parent.name if b.parent else '') for b in a.pose.bones]
    P=[];Q=[]
    for f in range(f0,f1+1):
        sc.frame_set(f); M=[a.matrix_world@b.matrix for b in a.pose.bones]
        P.append([list(m.translation) for m in M]); Q.append([list(m.to_quaternion().normalized()) for m in M])
    rest=[list((a.matrix_world@b.matrix_local).translation) for b in a.data.bones]; rq=[list((a.matrix_world@b.matrix_local).to_quaternion().normalized()) for b in a.data.bones]
    np.savez(f'{W}/{c}.npz',P=np.array(P),Q=np.array(Q),B=np.array([b.split(':')[1] for b in B]),par=np.array([p.split(':')[-1] for p in par]),rest=np.array(rest),rq=np.array(rq))
