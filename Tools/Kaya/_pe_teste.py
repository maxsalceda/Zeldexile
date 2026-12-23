import bpy, os, sys, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
import kaya_mao as M, kaya_pe as P
bpy.ops.wm.read_factory_settings(use_empty=True)
t0=time.time(); f=P.campo
V,Q=M.rede(f,(-24,92,-6),(104,214,70),2.3); V=M.relaxa(V,Q,f,12)
print('PE',len(V),len(Q),'%.0fs'%(time.time()-t0))
F=np.concatenate([Q[:,[0,1,2]],Q[:,[0,2,3]]])
g=M.gradiente(f,V); g/=np.linalg.norm(g,axis=1,keepdims=True)
for y in (100,110,120,130,140,148,156,164,172,180,188,196):
    a=V[np.abs(V[:,1]-y)<2]; print('PE y=%d x %.0f..%.0f z %.0f..%.0f'%(y,a[:,0].min(),a[:,0].max(),a[:,2].min(),a[:,2].max()), [(x,int(a[np.abs(a[:,0]-x)<4][:,2].max())) for x in (0,12,24,36,48,60,72) if (np.abs(a[:,0]-x)<4).any()])
S=0.001
base=np.tile(np.array([193.,138.,106.]),(len(V),1))
# malha fina para a cor por vértice
o=faz('pe',V*S,F)
me=o.data
c=P.pinta(V,g,base)/255
lin=np.where(c<=0.04045,c/12.92,((c+0.055)/1.055)**2.4)
vc=me.vertex_colors.new(name='cor'); lv=np.zeros(len(me.loops),np.int32); me.loops.foreach_get('vertex_index',lv)
vc.data.foreach_set('color',np.concatenate([c[lv],np.ones((len(lv),1))],1).ravel())
c0=(0.04,0.150,0.015)
for nome,de in (('cima',(0.04,0.16,1)),('frente',(0.05,1.0,0.45)),('lado',(0.9,0.5,0.35)),('dentro',(-0.8,0.6,0.3)),('sola',(0.04,0.16,-1))):
    foto('_pt-'+nome,de,c0,0.15,res=(700,700),modo='forma',so=[o])
