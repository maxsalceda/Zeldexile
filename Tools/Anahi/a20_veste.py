"""a20: abre o k53.blend do Kaya e leva para o corpo dela, no lugar, o corpo, o esqueleto e as roupas básicas (com as formas corretivas).
Sai Builds/anahi/a20.blend, ainda com a cabeça e o cabelo do Kaya deformados."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, an_campo as C, bpy, json, time
import numpy as np
from mathutils import Vector, Matrix
t0 = time.time()
bpy.ops.wm.open_mainfile(filepath=A.KAYA + '/k53.blend')
O = bpy.data.objects; k = O['Kaya_Corpo']; campo = C.Campo(A.OUT, A.KAYA)
WK, gk = U.matriz_pesos(k); gk = list(gk); famK = campo.familias(WK.astype(float), gk)
JA = campo.juntas(WK, gk)
BK = U.bvh_de(k, campo.XK)[0]; BA = U.bvh_de(k, campo.X)[0]
def assinada(b, P):
    r = np.empty(len(P)); N = np.empty_like(P)
    for i, p in enumerate(P):
        loc, nn, _, d = b.find_nearest(Vector(p)); v = Vector(p) - loc; r[i] = d if v.dot(nn) >= 0 else -d; N[i] = nn
    return r, N
def poe(o, X): U.poe_co(o, X)
FOLGA = {'Kaya_Camisa': (.040, .0050), 'Kaya_Calca': (.022, .0035), 'Kaya_Alpercatas': (.012, .0), 'Kaya_Correia': (.030, .004), 'Kaya_Cabelo': (.02, .0)}
for nome, (larg, minimo) in FOLGA.items():
    o = O[nome]; P = U.co(o); W, g = U.matriz_pesos(o); W = W.astype(float); fam = campo.familias(W, list(g))
    Y = campo.ossos(P, fam) + campo.pele(P, fam, famK, larg, 60 if larg > .03 else 40)
    F = U.tris(o)[0]; E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); n = len(P); gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]
    viz = lambda V: np.stack([np.bincount(E[:, 0], V[E[:, 1], a], n) + np.bincount(E[:, 1], V[E[:, 0], a], n) for a in range(V.shape[1])], 1)
    if minimo:
        dK, _ = assinada(BK, P); alvo = np.where(dK > 0, np.minimum(dK * .9, minimo + .003), -1.); alvo = np.where(dK > .001, np.maximum(alvo, np.minimum(dK, minimo)), alvo)
        for v in range(14):
            d, N = assinada(BA, Y); falta = np.clip(alvo - d, 0, None) * (dK > 0); 
            if v == 0: antes = (falta > 1e-4).sum()
            if falta.max() < 2e-4: break
            emp = N * falta[:, None]; esp = emp.copy()
            for _ in range(8 if v < 9 else 1): m = viz(esp) / gr; esp = np.where(np.linalg.norm(m, axis=1)[:, None] > np.linalg.norm(esp, axis=1)[:, None], m, esp) * .97
            Y += np.where(falta[:, None] > 1e-5, np.maximum(1, .0) * emp + .0 * esp, esp * .85)
        print('[a20] %s: %d de %d vértices estavam perto demais da pele, folga %d voltas, pior %.2f mm' % (nome, antes, n, v, 1000 * falta.max()))
    if o.data.shape_keys:
        kb = o.data.shape_keys.key_blocks; base = np.array([a.co for a in kb[0].data]); novas = {}
        for b in kb[1:]:
            Q = np.array([a.co for a in b.data]); novas[b.name] = campo.ossos(Q, fam) - campo.ossos(base, fam)
        kb[0].data.foreach_set('co', Y.ravel())
        for b in kb[1:]: b.data.foreach_set('co', (Y + novas[b.name]).ravel())
    poe(o, Y); print('[a20] %s: %d vértices (%.0f s)' % (nome, n, time.time() - t0), flush=True)
poe(k, campo.X)
# esqueleto: mesmas rotações de repouso, posições dela
arm = O['Kaya']; bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
desl = {}
for b in arm.data.edit_bones:
    R = b.matrix.to_3x3(); c = b.length
    m = R.to_4x4(); m.translation = Vector(JA[b.name]) if b.name in JA else b.head.copy()
    if b.name not in JA: print('[a20] osso sem junta', b.name)
    b.matrix = m; b.length = c * .96
bpy.ops.object.mode_set(mode='OBJECT')
for a_, b_ in (('Kaya', 'Anahi'),) + tuple((n_, n_.replace('Kaya', 'Anahi')) for n_ in ['Kaya_Corpo'] + list(FOLGA)): O[a_].name = b_
json.dump(dict(juntas={a: list(map(float, b)) for a, b in JA.items()}, pais=campo.pais, quadros=campo.quadros), open(A.OUT + '/a20_rig.json', 'w'), indent=0)
bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a20.blend', compress=True)
for g in ('Hips', 'Spine', 'Spine1', 'Spine2', 'Neck', 'Head', 'HeadTop_End', 'LeftShoulder', 'LeftArm', 'LeftForeArm', 'LeftHand', 'LeftUpLeg', 'LeftLeg', 'LeftFoot', 'LeftToeBase', 'Encaixe_Costas', 'Encaixe_Peito', 'Encaixe_Cintura', 'Encaixe_QuadrilE', 'Encaixe_MaoE'): print('[a20] %-16s K %s  A %s' % (g, np.round(campo.JK[g], 4), np.round(JA[g], 4)))
print('[a20] pronto em %.0f s' % (time.time() - t0))
