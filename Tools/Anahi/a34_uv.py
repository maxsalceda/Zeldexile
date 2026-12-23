"""a34: UV do rosto e tudo o que o pintor (a35, Python comum) precisa: triângulos em UV com a posição de cada canto. Sai Builds/anahi/a34.npz."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, bpy
import numpy as np
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a25.blend'); O = bpy.data.objects; sai = {}
def malha(o):
    me = o.data; X = U.co(o); nl = len(me.loops); lv = np.zeros(nl, int); me.loops.foreach_get('vertex_index', lv); uv = np.zeros(nl * 2); me.uv_layers['UVMap'].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
    me.calc_loop_triangles(); t = np.zeros(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get('loops', t); m = np.zeros(len(me.loop_triangles), int); me.loop_triangles.foreach_get('material_index', m); t = t.reshape(-1, 3); return X, lv[t], uv[t], m
c = O['Anahi_Corpo']; X, F, uv, m = malha(c); print('[a34] materiais do corpo', [s.material.name if s.material else None for s in c.material_slots], np.bincount(m))
W, g = U.matriz_pesos(c); br = W[:, [i for i, n in enumerate(g) if any(k in n for k in ('Arm', 'Hand', 'Elbow', 'Wrist'))]].sum(1); sai.update(cX=X, cF=F, cuv=uv, cm=m, cb=br)
X, F, uv, m = malha(O['Anahi_Calca'])
def grupos(F, n):
    r = np.arange(n)
    while True:
        q = r.copy(); mi = r[F].min(1); [np.minimum.at(q, F[:, j], mi) for j in range(3)]; q = q[q]
        if (q == r).all(): return r[F[:, 0]]
        r = q
# o cordão da calça: a volta da cintura e o laço (ilhas de UV que cabem na caixa dele)
_, i_ = np.unique(np.concatenate([F.reshape(-1, 1), np.round(uv.reshape(-1, 2) * 8192).astype(int)], 1), axis=0, return_inverse=True); cordao = np.zeros(len(F), bool)
for g_, cx in ((grupos(F, len(X)), 'volta'), (grupos(i_.reshape(-1, 3), i_.max() + 1), 'laco')):
    for k in np.unique(g_):
        p = X[F[g_ == k]].reshape(-1, 3); a, b = p.min(0), p.max(0)
        if (cx == 'volta' and a[2] > .925 and b[2] < .950) or (cx == 'laco' and a[0] > -.06 and b[0] < .06 and b[1] < -.114 and a[2] > .842 and b[2] < .943): cordao[g_ == k] = True
print('[a34] cordão: %d triângulos' % cordao.sum()); sai.update(puv=uv, pcordao=cordao)
X, F, uv, m = malha(O['Anahi_Camisa']); sai.update(suv=uv)
z = np.load(A.OUT + '/a30.npz'); u = (z['X'] - z['T']) / float(z['S']); F = z['F']; CC = np.array([0, -.02, .17]); d = u - CC; r = np.linalg.norm(d, axis=1); th = np.arccos(np.clip(-d[:, 1] / r, -1, 1)); s = np.hypot(d[:, 0], d[:, 2]); T0 = np.radians(60)
rho = .5 * .985 * (1 - np.exp(-th / T0)) / (1 - np.exp(-np.pi / T0)); q = .5 + rho[:, None] * np.stack([d[:, 0], d[:, 2]], 1) / np.maximum(s, 1e-9)[:, None]
fuv = q[F].copy(); lado_ = np.max(np.linalg.norm(fuv - np.roll(fuv, 1, 1), axis=2), axis=1); ruim = (lado_ > .20) | (th[F].mean(1) > np.radians(158)); fuv[ruim] = [.5, .992]; print('[a34] rosto: %d triângulos de nuca em cor lisa' % ruim.sum())
rot, um = z['rot'], z['um']; cam = np.where((rot >= 20) & (rot < 40), rot - 20, 99); sai.update(fu=u, fF=F, fuv=fuv, frot=rot, fum=um, fcam=cam, fruim=ruim)
np.savez(A.OUT + '/a34.npz', **sai); print('[a34] pronto')
