"""O miolo escuro das ramadas: a pele de um volume, sem os túneis das folhas.  blender -b -P an_miolo.py -- <pasta>
Grava <pasta>/miolo.npz (fica dentro das folhas), nas unidades do arquivo."""
import bpy, sys, time, numpy as np
W = sys.argv[sys.argv.index('--') + 1]; T = time.time(); d = np.load(W + '/folha.npz'); V = d['V']; q = .0105
lo = V.min(0) - 6 * q; n = np.ceil((V.max(0) + 6 * q - lo) / q).astype(int); g = ((V - lo) / q).astype(np.int64); D = np.bincount(g[:, 0] * n[1] * n[2] + g[:, 1] * n[2] + g[:, 2], minlength=n.prod()).reshape(n).astype(np.float32); D = np.minimum(D / 12, 1)
def borra(A, s):
    k = np.exp(-.5 * (np.arange(-int(3 * s + 1), int(3 * s + 2)) / s) ** 2).astype(np.float32); k /= k.sum(); r = len(k) // 2
    for e in range(3): A = sum(np.roll(A, i - r, e) * k[i] for i in range(len(k)))
    return A
def pele(A, iso):       # um ponto por célula atravessada, um quadrado por aresta que troca de lado
    A = A - iso; c = A > 0; n = A.shape; soma = np.zeros(tuple(x - 1 for x in n) + (3,), np.float32); conta = np.zeros(tuple(x - 1 for x in n), np.float32)
    quadros = []
    for e in range(3):
        a = np.moveaxis(A, e, 0); s = np.moveaxis(c, e, 0); t = np.zeros_like(a[:-1]); m = s[1:] != s[:-1]; t[m] = (a[:-1] / (a[:-1] - a[1:] + (a[:-1] == a[1:])))[m]; o = [x for x in range(3) if x != e]
        i = np.argwhere(m); p = np.zeros((len(i), 3), np.float32); p[:, e] = i[:, 0] + t[m]; p[:, o[0]] = i[:, 1]; p[:, o[1]] = i[:, 2]; b = np.zeros((len(i), 3), int); b[:, e] = i[:, 0]; b[:, o[0]] = i[:, 1]; b[:, o[1]] = i[:, 2]; v = []
        for x, y in ((0, 0), (1, 0), (1, 1), (0, 1)): h = b.copy(); h[:, o[0]] -= x; h[:, o[1]] -= y; np.add.at(soma, tuple(h.T), p); np.add.at(conta, tuple(h.T), 1); v.append(np.ravel_multi_index(tuple(h.T), conta.shape))
        k = np.stack(v, 1); fora = s[:-1][m] ^ (e == 1); k[~fora] = k[~fora][:, ::-1]; quadros.append(k)
    k = np.concatenate(quadros); u, inv = np.unique(k, return_inverse=True); P = soma.reshape(-1, 3)[u] / conta.reshape(-1)[u, None]; return lo + (P + .5) * q, inv.reshape(-1, 4)
bpy.ops.wm.read_factory_settings(use_empty=True)
for nome, s, iso, alvo in (('miolo', 1.5, .62, 14000),):
    P, Q = pele(borra(D, s), iso); me = bpy.data.meshes.new(nome); me.from_pydata(P.tolist(), [], Q.tolist()); o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o
    m = o.modifiers.new('t', 'TRIANGULATE'); bpy.ops.object.modifier_apply(modifier='t'); m = o.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, alvo / len(o.data.polygons)); bpy.ops.object.modifier_apply(modifier='d'); y = o.data; y.calc_loop_triangles()
    v = np.empty(len(y.vertices) * 3, np.float32); y.vertices.foreach_get('co', v); f = np.empty(len(y.loop_triangles) * 3, np.int32); y.loop_triangles.foreach_get('vertices', f); np.savez(f'{W}/{nome}.npz', V=v.reshape(-1, 3), F=f.reshape(-1, 3))
    v = v.reshape(-1, 3); f = f.reshape(-1, 3); print('[c]', nome, len(Q) * 2, '->', len(f), 'volume %.4f' % (np.einsum('ij,ij->i', v[f[:, 0]], np.cross(v[f[:, 1]], v[f[:, 2]])).sum() / 6), '%.0f s' % (time.time() - T), flush=True)
