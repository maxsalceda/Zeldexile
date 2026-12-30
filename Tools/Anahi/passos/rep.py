import bpy,sys,numpy as np
W=sys.argv[-1]; bpy.ops.wm.open_mainfile(filepath=W+'/corpo.blend'); T=bpy.data.objects['Anahi']; b=T.data.bones
np.savez(W+'/alvo.npz',B=np.array([x.name for x in b]),par=np.array([x.parent.name if x.parent else '' for x in b]),P=np.array([list(x.head_local) for x in b]),T=np.array([list(x.tail_local) for x in b]),Q=np.array([list(x.matrix_local.to_quaternion().normalized()) for x in b]),mw=np.array(T.matrix_world))
