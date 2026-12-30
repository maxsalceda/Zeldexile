"""Sela do cavalete para o jogo.  blender -b Builds/curral/sela.blend -P Tools/Curral/cur_sela.py [-- pasta]  -> sela_boiadeiro.bytes (formato de PaintedModel.cs, uma parte; frente em +Z, estribos em y = 0)"""
import bpy, sys, os, numpy as np
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')).replace('\\', '/'); a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
D = a[0] if a else R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Props'; o = [x for x in bpy.context.scene.objects if x.type == 'MESH'][0]; m = o.data; m.calc_normals_split(); m.calc_loop_triangles(); M = np.array(o.matrix_world); uv = m.uv_layers.active.data; V, N, U, T, visto = [], [], [], [], {}
for t in m.loop_triangles:
    q = []
    for l in t.loops:
        p, n, u = M[:3, :3] @ np.array(m.vertices[m.loops[l].vertex_index].co) + M[:3, 3], np.array(m.loops[l].normal), np.array(uv[l].uv); k = (m.loops[l].vertex_index, *n.round(2), *u.round(5))
        if k not in visto: visto[k] = len(V); V.append((p[1], p[2], -p[0])); N.append((n[1], n[2], -n[0])); U.append(u)
        q.append(visto[k])
    T.append(q[::-1])
with open(D + '/sela_boiadeiro.bytes', 'wb') as f:
    np.array([len(V), len(T)], '<i4').tofile(f)
    for x in (V, N, U): np.array(x, '<f4').tofile(f)
    np.array(T, '<i4').tofile(f)
V = np.array(V); print('[cur] sela', len(V), 'pontos', len(T), 'triângulos; caixa', V.min(0).round(3), V.max(0).round(3))
