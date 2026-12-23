"""a49: lê vestida.glb do Meshy: malha soldada e a cor da textura em cada triângulo. Sai Builds/anahi/a50_bruto.npz, que o a50 separa em cabelo e resto."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, bpy
import numpy as np
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=A.MESHY + '/vestida.glb')
o = [o for o in bpy.data.objects if o.type == 'MESH'][0]; me = o.data; M = np.array(o.matrix_world); X = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get('co', X); X = X.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
me.calc_loop_triangles(); T = np.zeros(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get('loops', T); T = T.reshape(-1, 3); lv = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', lv); F = lv[T]; uv = np.zeros(len(me.loops) * 2); me.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
i = [i for i in bpy.data.images if i.size[0] > 0][0]; w, h = i.size; px = np.zeros(w * h * 4, np.float32); i.pixels.foreach_get(px); px = px.reshape(h, w, 4)[..., :3]; c = uv[T].mean(1); col = px[np.clip((c[:, 1] % 1 * h).astype(int), 0, h - 1), np.clip((c[:, 0] % 1 * w).astype(int), 0, w - 1)]
_, pr, ju = np.unique(np.round(X / 2e-5).astype(np.int64), axis=0, return_index=True, return_inverse=True); ju = ju.ravel(); Fu = ju[F]; ok = (Fu[:, 0] != Fu[:, 1]) & (Fu[:, 1] != Fu[:, 2]) & (Fu[:, 0] != Fu[:, 2])
np.savez(A.OUT + '/a50_bruto.npz', X=X[pr], F=Fu[ok], col=col[ok], uvf=uv[T][ok]); print('[a49] %d pontos, %d triângulos' % (len(pr), ok.sum()))
