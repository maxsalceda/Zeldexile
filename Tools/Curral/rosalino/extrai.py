"""1. o modelo do dono (Art/Curral/boiadero.glb, 1,1 milhão de triângulos) em números: pontos, triângulos, cor e pintura de 8192"""
import bpy,numpy as np,sys,os
R=os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)),"../../.."))
S=sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=R+'/Art/Curral/boiadero.glb')
o=[x for x in bpy.data.objects if x.type=='MESH'][0]; me=o.data; n=len(me.vertices); print(len(bpy.data.objects),n,len(me.polygons))
V=np.empty(n*3,np.float32); me.vertices.foreach_get('co',V); V=V.reshape(-1,3); M=np.array(o.matrix_world); V=V@M[:3,:3].T+M[:3,3]
V[:,1]-=(V[:,1].min()+V[:,1].max())/2; V[:,0]-=(V[:,0].min()+V[:,0].max())/2; V[:,2]-=V[:,2].min(); V*=1.86/V[:,2].max()
F=np.empty(len(me.loops),np.int32); me.loops.foreach_get('vertex_index',F); uv=np.empty(len(me.loops)*2,np.float32); me.uv_layers[0].data.foreach_get('uv',uv); uv=uv.reshape(-1,2)
nt=me.materials[0].node_tree; b=[x for x in nt.nodes if x.type=='BSDF_PRINCIPLED'][0]; im=b.inputs['Base Color'].links[0].from_node.image; w,h=im.size; px=np.empty(w*h*4,np.float32); im.pixels.foreach_get(px); px=(px.reshape(h,w,4)[...,:3]*255+.5).astype(np.uint8); np.save(S+'/tex8k.npy',px)
c=px[np.clip((uv[:,1]*h).astype(int),0,h-1),np.clip((uv[:,0]*w).astype(int),0,w-1)].astype(np.float32)
# solda
_,g,inv=np.unique(np.round(V/5e-5).astype(np.int32),axis=0,return_index=True,return_inverse=True); inv=inv.ravel(); F=inv[F].reshape(-1,3); V2=V[g]; C=np.stack([np.bincount(F.ravel(),c[:,k],len(V2)) for k in range(3)],1)/np.maximum(np.bincount(F.ravel(),minlength=len(V2)),1)[:,None]
np.savez(S+'/alto.npz',V=V2,F=F,uv=uv,C=C.astype(np.float32)); print(len(V2),V2.min(0),V2.max(0))
