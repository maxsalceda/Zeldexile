"""Macacão da Arara-azul, passo 1: lê a malha do Meshy (Art/Anahi/arara/<peça>.glb), solda e reduz.
  blender -b --factory-startup -P Tools/Anahi/arara/ara_reduz.py -- macacao|jaqueta"""
import bpy, sys, numpy as np
K = sys.argv[-1]
R = 'D:/19 - Zeldexile'; OUT = R + '/Builds/anahi/arara'; ALVO = 150000
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=R + '/Art/Anahi/arara/' + K + '.glb')
o = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]; bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
[i.save() for i in bpy.data.images if setattr(i, 'filepath_raw', OUT + '/%s_%s.png' % (K, i.name)) is None and setattr(i, 'file_format', 'PNG') is None and i.size[0]]
if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
import bmesh; bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(o.data); bm.free()
d = o.modifiers.new('d', 'DECIMATE'); d.ratio = ALVO / len(o.data.polygons); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
m = o.data; n = len(m.vertices); X = np.empty(n * 3); m.vertices.foreach_get('co', X); T = len(m.polygons); F = np.empty(T * 3, int); m.loops.foreach_get('vertex_index', F); uv = np.empty(T * 6); m.uv_layers[0].data.foreach_get('uv', uv)
np.savez(OUT + '/%s_reduzida.npz' % K, X=X.reshape(-1, 3), F=F.reshape(-1, 3), UV=uv.reshape(-1, 3, 2)); print('[ara] %d pontos, %d faces' % (n, T))
