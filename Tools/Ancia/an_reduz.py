"""Reduz uma malha de <pasta>/<nome>.npz a cada número de triângulos pedido, um depois do outro.  blender -b -P an_reduz.py -- <pasta> <nome> <n> [n...]"""
import bpy,sys,numpy as np,time
a=sys.argv[sys.argv.index('--')+1:]; W,nome=a[0],a[1]; alvos=[int(x) for x in a[2:]]; t=time.time()
d=np.load(f'{W}/{nome}.npz'); V,F=d['V'],d['F']; bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene
me=bpy.data.meshes.new(nome); me.vertices.add(len(V)); me.vertices.foreach_set('co',V.ravel()); me.loops.add(F.size); me.loops.foreach_set('vertex_index',F.ravel()); me.polygons.add(len(F))
me.polygons.foreach_set('loop_start',np.arange(len(F))*3); me.polygons.foreach_set('loop_total',np.full(len(F),3)); me.update(calc_edges=True); me.validate()
o=bpy.data.objects.new(nome,me); s.collection.objects.link(o); bpy.context.view_layer.objects.active=o; o.select_set(True); print('[r] malha',time.time()-t,flush=True)
for n in alvos:
    m=o.modifiers.new('d','DECIMATE'); m.ratio=n/len(o.data.polygons); m.use_collapse_triangulate=True; bpy.ops.object.modifier_apply(modifier='d')
    q=o.data; q.calc_loop_triangles(); v=np.empty(len(q.vertices)*3,np.float32); q.vertices.foreach_get('co',v); f=np.empty(len(q.loop_triangles)*3,np.int32); q.loop_triangles.foreach_get('vertices',f)
    np.savez(f'{W}/{nome}_{n}.npz',V=v.reshape(-1,3),F=f.reshape(-1,3)); print('[r]',nome,n,len(v)//3,len(f)//3,time.time()-t,flush=True)
