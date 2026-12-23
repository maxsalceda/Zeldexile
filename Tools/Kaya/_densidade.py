import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
import bpy
abre('k52.blend'); O=bpy.data.objects; arm=O['Kaya']; o=O['corpo']; X,F,U=le(o); A=arestas_np(F,len(X)); L=np.linalg.norm(X[A[:,0]]-X[A[:,1]],axis=1); M=(X[A[:,0]]+X[A[:,1]])/2
print('DN',[m.name for m in o.data.materials],[a.name for a in o.data.attributes],[l.name for l in o.data.uv_layers],[v.name for v in o.data.vertex_colors],o.data.has_custom_normals, len(F))
for b,r in (('LeftArm',.08),('LeftForeArm',.07),('LeftHand',.04),('LeftUpLeg',.12),('LeftLeg',.09),('LeftFoot',.05),('Neck',.07),('Spine1',.15),('LeftShoulder',.07)):
    d=np.linalg.norm(M-np.array(arm.data.bones[b].head_local),axis=1)<r
    print('DN %-12s arestas %5d mediana %.1f p95 %.1f mm'%(b,d.sum(),np.median(L[d])*1000 if d.any() else 0,np.percentile(L[d],95)*1000 if d.any() else 0))
