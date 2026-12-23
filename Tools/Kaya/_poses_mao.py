"""Descartável: mãos do k52 com pesos e meias-juntas, com os giros da tabela, na pele pintada."""
import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
from kaya_poses import *
from mathutils import Matrix
abre('k52.blend')
O=bpy.data.objects; arm=O['Kaya']; corpo=O['corpo']
rig=json.load(open(os.path.join(OUT,'k52_rig.json'))); G=json.load(open(os.path.join(OUT,'mao_giros.json')))
arm.data.pose_position='POSE'
a=[int(x) for x in argumentos()] or [20,75,95]
for f in a:
    solta_pose(arm)
    for lado in ('Left','Right'):
        Q=np.array(rig['maos'][lado]['quadro']); k=f//5
        for nome,gs in G['giros'].items():
            osso=lado+'Hand'+nome; B=np.array(rig['quadros'][osso]); g=B.T@Q@np.array(gs[k])@Q.T@B
            pb=arm.pose.bones[osso]; pb.rotation_mode='QUATERNION'; pb.rotation_quaternion=Matrix(g.tolist()).to_quaternion()
    bpy.context.view_layer.update(); KR.resolve(arm)
    for lado,l in (('Left','E'),('Right','D')):
        if l=='D' and f!=75: continue
        Q=np.array(rig['maos'][lado]['quadro']); c=np.array(rig['juntas'][lado+'Hand'])+Q@np.array([5,55,8])*0.001
        for nome,d in (('palma',(0.15,0.1,1)),('dorso',(0.1,0.1,-1)),('polegar',(1,0.15,0.5)),('ponta',(0.2,1,0.5))):
            d=Q@unit(np.array(d)); foto('_pm-%s-%02d-%s'%(l,f,nome),tuple(c+d*0.6),tuple(c),0.26,res=(560,560),modo='cor',so=[corpo])
print('PM pronto')
