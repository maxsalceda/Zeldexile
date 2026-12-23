"""Etapa 52c: as zonas "axila" e "virilha", a pele que some quando uma camisa ou uma calça está vestida.

  blender -b --factory-startup -P Tools/Kaya/k52c_axila.py -- frente guarda     (as poses repartidas entre processos)
  blender -b --factory-startup -P Tools/Kaya/k52c_axila.py -- junta             (depois: junta e grava k52_axila.npz)

Entre o braço e o tronco o pano se dobra para dentro, e em algumas poses nem a pele recuada (k52b) fica atrás dele. Aqui
a pele já recuada e a camisa são postas em cada pose e procura-se que pele, coberta no repouso, ainda aparece de fora.
Esses pontos (dos dois lados, com um anel de folga) viram a zona, menos o que se vê pela gola e pela boca da manga.
"""
import sys, os, glob
import numpy as np
_a = sys.argv[sys.argv.index('--') + 1:]
_aqui = os.path.dirname(os.path.abspath(__file__))
exec(compile(open(os.path.join(_aqui, 'k52b_recuo.py'), encoding='utf-8').read().split("if a and a[0] != 'junta':")[0], 'k52b_recuo.py', 'exec'))
J = {b.name: np.array(b.head_local) for b in arm.data.bones}


def poe_c(q):
    if q != 'fletido':
        poe(q); return
    solta_pose(arm)
    for b, g in (('Spine', 14), ('Spine1', 14), ('Spine2', 12)): gira_osso(arm, b, (1, 0, 0), g)
    for l, sg in (('Left', 1), ('Right', -1)): aponta_osso(arm, l + 'Arm', (sg * 0.2, 0, -1))
    import kaya_rig as KR
    KR.resolve(arm)


if _a[0] != 'junta':
    z = np.load(os.path.join(OUT, 'k52_recuo.npz')); r = np.maximum(z['Camisa'], z['Calca']); NX = normais_np(X, F); Xp, Fp, _ = le(O['Camisa'])
    faces = lambda f: [tuple(int(i) for i in t) for t in f]
    b0 = BVHTree.FromPolygons([Vector(q) for q in Xp], faces(Fp)); ax = np.abs(X[:, 0])
    perto = np.nonzero((ax > 0.05) & (X[:, 2] > 1.10) & (X[:, 2] < 1.42) & (ax < 0.33))[0]
    dirs = [Vector(v).normalized() for v in [(x, y, zc) for x in (-1, 0, 1) for y in (-1, 0, 1) for zc in (-.6, 0, .6) if x or y]]
    cob = [v for v in perto if all(b0.ray_cast(Vector(X[v] + NX[v] * 5e-4), d, 0.6)[0] is not None for d in dirs if d.dot(Vector(NX[v])) > 0.3)]
    poe_co(corpo, X - NX * r[:, None]); sai = {}
    for q in _a:
        poe_c(q); Y = avalia(corpo); Ny = normais_np(Y, F)
        b = BVHTree.FromPolygons([Vector(v) for v in avalia(O['Camisa'])], faces(Fp)); bc = BVHTree.FromPolygons([Vector(v) for v in Y], faces(F)); m = np.zeros(n, bool)
        for v in cob:
            nv = Vector(Ny[v]); p = Vector(Y[v] + Ny[v] * 6e-4)
            m[v] = any(d.dot(nv) > 0.35 and b.ray_cast(p, d, 0.8)[0] is None and bc.ray_cast(p, d, 0.8)[0] is None for d in dirs)
            if m[v] and q in JOGO:                  # pela boca da manga erguida também se vê pele: aqui só conta a que está por fora do pano
                g = b.ray_cast(Vector(Y[v]) - nv * 1e-5, -nv, 0.03); m[v] = g[0] is not None and np.dot(g[1], Ny[v]) > 0.4
        sai[q] = m; print('[k52c] %-8s %4d vértices de %d ainda aparecem' % (q, int(m.sum()), len(cob)))
    np.savez_compressed(os.path.join(OUT, 'k52_axila_%s.npz' % _a[0]), **sai)
else:
    from mathutils.kdtree import KDTree
    por = {}
    for f in glob.glob(os.path.join(OUT, 'k52_axila_*.npz')):
        z = np.load(f); por.update({k: z[k] for k in z.files})
    assert all(len(v) == n for v in por.values()) and 'repouso' in por, 'medida de outra malha'
    m = np.any([v for k, v in por.items() if k not in ('repouso', 'alto', 'T') and k not in JOGO], 0); furo = np.any([por[k] for k in por if k in JOGO], 0)
    livre = np.zeros(n, bool)                                   # vistos pela gola e pela boca da manga: ficam
    for l, sg in (('Left', 1), ('Right', -1)):
        e = J[l + 'ForeArm'] - J[l + 'Arm']; e /= np.linalg.norm(e); rel = X - J[l + 'Arm']; t = rel @ e; lado = X[:, 0] * sg > 0
        no_braco = np.linalg.norm(rel - np.outer(t, e), axis=1) < 0.075
        livre |= lado & no_braco & (t > 0.125); furo &= ~(lado & (t > 0.150))
    livre |= (X[:, 2] > 1.36) | (np.abs(X[:, 0]) < 0.09); m &= ~livre
    kd = KDTree(n)
    for i, p in enumerate(X): kd.insert(Vector(p), i)
    kd.balance()
    for v in np.nonzero(m)[0]:
        i, d = kd.find(Vector(X[v] * [-1, 1, 1]))[1:]
        if d < 0.012: m[i] = True
    for _ in range(5): c = m.copy(); c[A[m[A[:, 0]], 1]] = True; c[A[m[A[:, 1]], 0]] = True; m = c
    for _ in range(2): c = m.copy(); c[A[~m[A[:, 0]], 1]] = False; c[A[~m[A[:, 1]], 0]] = False; m = c      # fecha buracos, fica um anel
    # o flanco inteiro, da axila à última costela, e o gancho: nenhuma abertura os mostra, em nenhuma pose
    m |= (np.abs(X[:, 0]) > 0.100) & (X[:, 2] > 1.135) & (X[:, 2] < 1.345) & (W_[:, [i for i, k in enumerate(nw_) if k in ('Spine', 'Spine1', 'Spine2', 'LeftShoulder', 'RightShoulder')]].sum(1) > 0.5)
    m &= ~livre
    # o alto do ombro, do lado de fora da gola até o começo do braço: com o braço erguido a manga se dobra ali e a pele furava a dobra
    cam = O['Camisa']; vies = np.zeros(len(cam.data.vertices), np.float32); cam.data.attributes['Vies'].data.foreach_get('value', vies); G = le(cam)[0][vies > 0.5][::5]
    alto = np.nonzero(X[:, 2] > 1.28)[0]; da_gola = np.full(n, 1.0)
    for q in np.array_split(alto, 60): da_gola[q] = np.linalg.norm(X[q][:, None] - G[None], axis=2).min(1)
    for l, sg in (('Left', 1), ('Right', -1)):
        e = J[l + 'ForeArm'] - J[l + 'Arm']; e /= np.linalg.norm(e); t = (X - J[l + 'Arm']) @ e
        m |= (X[:, 0] * sg > 0.080) & (X[:, 2] > 1.30) & (X[:, 2] < 1.47) & (t < 0.105) & (da_gola > 0.026)
    # com o braço todo erguido, a pele na orla da zona saía pela dobra da axila: some também, com dois anéis em volta
    furo &= X[:, 2] < 1.36
    for v in np.nonzero(furo)[0]:
        i, d = kd.find(Vector(X[v] * [-1, 1, 1]))[1:]
        if d < 0.012: furo[i] = True
    print('[k52c] fura com o braço erguido: %d vértices, %d fora da zona' % (int(furo.sum()), int((furo & ~m).sum())))
    for _ in range(4): c = furo.copy(); c[A[furo[A[:, 0]], 1]] = True; c[A[furo[A[:, 1]], 0]] = True; furo = c
    m |= furo
    quadril = W_[:, [i for i, k in enumerate(nw_) if k == 'Hips']].sum(1); meio = X[(np.abs(X[:, 0]) < 0.008) & (quadril > 0.35), 2].min()
    gancho = (np.abs(X[:, 0]) < 0.090) & (X[:, 2] > meio - 0.075) & (X[:, 2] < meio + 0.095)
    print('[k52c] gancho a %.3f de altura: zona da virilha com %d vértices' % (meio, int(gancho.sum())))
    np.savez_compressed(os.path.join(OUT, 'k52_axila.npz'), axila=m, virilha=gancho)
    print('[k52c] zona da axila: %d vértices (%d à esquerda); z %.3f a %.3f' % (int(m.sum()), int((m & (X[:, 0] > 0)).sum()), X[m, 2].min(), X[m, 2].max()))
