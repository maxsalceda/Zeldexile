"""Etapa 52b: quanto a pele precisa afundar sob cada peça de roupa para nunca atravessar o tecido.

  blender -b --factory-startup -P Tools/Kaya/k52b_recuo.py -- 0/3     (e 1/3, 2/3: as poses repartidas entre processos)
  blender -b --factory-startup -P Tools/Kaya/k52b_recuo.py -- junta   (depois: junta, alisa e grava k52_recuo.npz)
  blender -b --factory-startup -P Tools/Kaya/k52b_recuo.py -- junta axila   (depois da k52c: refaz a junção sem a pele que ela tira)

As zonas (k53) tiram do corpo o que fica bem fundo sob o pano. Perto das bainhas a pele continua lá, e nas poses em que
a axila, o ombro ou a cintura dobram ela podia furar o tecido. Aqui o corpo e a roupa são postos em poses extremas, com
os mesmos pesos e o mesmo solucionador do jogo, e em cada vértice coberto mede-se quanto ele teria de recuar pela normal
para ficar MARGEM abaixo da face de dentro do pano. O jogo aplica o maior recuo das peças vestidas (KayaRig).
"""
import bpy, os, sys, json, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
from kaya_poses import pose, POSES
import kaya_corretivos as KC
from kaya_camisa import le_poses, pele
from mathutils import Vector
from mathutils.bvhtree import BVHTree

MARGEM = 0.0030
LIMITE = 0.016            # num braço ou numa perna, mais que isto afinaria o membro
LIMITE_TRONCO = 0.040     # o flanco, sob a camisa, tem espaço: é onde o pano mais entra quando o braço vai à frente
PECAS = ('Camisa', 'Calca')
QUAIS = ['repouso', 'baixo', 'corrida', 'guarda', 'cruzado', 'dobrado', 'estendido', 'erguido'] + [p for p in POSES if p not in ('punho', 'ponta-do-pe', 'careta', 'cenho', 'dedos-do-pe')]
JOGO = ['p_bracos-acima-170', 'p_bracos-frente-90', 'p_mao-nuca', 'c_draw30', 'c_cut250', 'c_heavy65']      # como o jogo as faz (poses_camisa.npz): só a camisa
t0 = time.time()
abre('k52.blend')
O = bpy.data.objects; arm = O['Kaya']; corpo = O['corpo']
X, F, _ = le(corpo); n = len(X); A = arestas_np(F, n)
ROUPA = [O[p_] for p_ in ('Camisa', 'Calca', 'Correia')]; TABS = [KC.tabela(arm, p_, l_) for p_ in ('Camisa', 'Calca') for l_ in ('Left', 'Right')]; solta_pose(arm)
a = argumentos()
W_, nw_ = matriz_pesos(corpo)
tronco = W_[:, [i for i, k in enumerate(nw_) if k in ('Hips', 'Spine', 'Spine1', 'Spine2', 'LeftShoulder', 'RightShoulder', 'Neck')]].sum(1)
tronco = np.clip((tronco - 0.45) / 0.40, 0, 1)
for l_ in ('Left', 'Right'):                 # a raiz do braço também: a manga nunca a mostra
    d_ = np.linalg.norm(X - np.array(arm.data.bones[l_ + 'Arm'].head_local), axis=1); tronco = np.maximum(tronco, np.clip((0.165 - d_) / 0.045, 0, 1))
LIM = {'Camisa': LIMITE + (LIMITE_TRONCO - LIMITE) * tronco * tronco * (3 - 2 * tronco), 'Calca': np.full(n, LIMITE)}      # no gancho, mais que isto e um lado sairia pelo outro


_ossos = [b_.name for b_ in arm.data.bones]; _jogo = {}; _do_jogo = None; _pele = {}


def posto(o):
    """Os pontos de o na pose do jogo: as formas e, por cima, a pele."""
    if o.name not in _pele:
        P_, nomes = matriz_pesos(o); w = np.zeros((len(P_), len(_ossos)))
        for i, k in enumerate(nomes):
            if k in _ossos: w[:, _ossos.index(k)] = P_[:, i]
        _pele[o.name] = w / np.maximum(w.sum(1, keepdims=True), 1e-9)
    G, fo = _do_jogo; X_ = le(o)[0].astype(np.float64); Y = X_.copy()
    for k in (o.data.shape_keys.key_blocks if o.data.shape_keys else []):
        if fo.get(k.name, 0) > 0: q = np.zeros(len(X_) * 3, np.float32); k.data.foreach_get('co', q); Y += fo[k.name] * (q.reshape(-1, 3) - X_)
    T = pele(_pele[o.name], G); return np.einsum('nij,nj->ni', T[:, :, :3], Y) + T[:, :, 3]


def poe(qual):
    global _do_jogo
    if qual in JOGO and not _jogo: _jogo.update({n_: (G_, f_) for n_, G_, f_ in le_poses(_ossos, [k.name for k in O['Camisa'].data.shape_keys.key_blocks if k.name != 'Basis'])})
    _do_jogo = _jogo[qual] if qual in JOGO else None
    if _do_jogo: return
    import kaya_rig as KR
    if qual == 'repouso':
        solta_pose(arm); return
    if qual in ('baixo', 'corrida', 'guarda', 'cruzado', 'dobrado', 'estendido', 'erguido'):
        solta_pose(arm)
        for lado, s in (('Left', 1), ('Right', -1)):
            if qual == 'baixo':
                aponta_osso(arm, lado + 'Arm', (s * 0.12, 0, -1)); aponta_osso(arm, lado + 'ForeArm', (s * 0.08, -0.08, -1))
            elif qual == 'corrida':
                aponta_osso(arm, lado + 'Arm', (s * 0.18, s * 0.9, -0.8)); dobra_osso(arm, lado + 'ForeArm', (0, -1, 0.2), 85)
                dobra_osso(arm, lado + 'UpLeg', (0, -s, 0), 45 if s > 0 else 30)
                dobra_osso(arm, lado + 'Leg', (0, 1, 0), 35 if s > 0 else 70)
            elif qual == 'cruzado':
                aponta_osso(arm, lado + 'Arm', (s * -0.10, -0.75, -0.65)); dobra_osso(arm, lado + 'ForeArm', (-s, -0.1, 0.1), 85)
            elif qual == 'estendido':
                aponta_osso(arm, lado + 'Arm', (s * -0.12, -1, 0.0))
            elif qual == 'erguido':
                dobra_osso(arm, lado + 'Shoulder', (0, 0, 1), 34); aponta_osso(arm, lado + 'Arm', (s * 0.17, 0, 1)); torce_osso(arm, lado + 'Arm', s * 90)
            elif qual == 'dobrado':
                aponta_osso(arm, lado + 'Arm', (s * 0.05, -0.12, -1)); dobra_osso(arm, lado + 'ForeArm', (0, -1, 0.2), 140)
            else:
                aponta_osso(arm, lado + 'Arm', (s * -0.25, -0.8, -0.55)); dobra_osso(arm, lado + 'ForeArm', (-s, -0.4, 0.6), 80)
        KR.resolve(arm); return
    pose(arm, qual)


def avalia(o):
    if _do_jogo: return posto(o)
    KC.aplica(arm, ROUPA, TABS); bpy.context.view_layer.update()      # as formas corretivas que o jogo acende nesta pose
    dg = bpy.context.evaluated_depsgraph_get(); ev = o.evaluated_get(dg); me = ev.to_mesh()
    Y = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get('co', Y); ev.to_mesh_clear()
    return Y.reshape(-1, 3)


def mede(Y, Nv, bvh, Nf, sel, lim):
    """Recuo pedido em cada vértice de sel (0 onde o pano está longe). Trata pano de uma face só e pano com avesso."""
    r = np.zeros(len(sel))
    for i, v in enumerate(sel):
        p = Y[v]; nv = Nv[v]; P = Vector(p); D = Vector(nv)
        h = bvh.ray_cast(P + D * 1e-5, D, 0.05)
        if h[0] is not None:
            f = Nf[h[2]] @ nv; d = h[3]
            if f < -0.15:                       # avesso do pano por fora da pele: está no lugar
                r[i] = max(0.0, MARGEM - d); continue
            if f > 0.15:                        # direito do pano: ou não há avesso, ou a pele está entre as duas faces
                g = bvh.ray_cast(P - D * 1e-5, -D, 0.012)
                if g[0] is not None and Nf[g[2]] @ nv < -0.15 and g[3] + d < 0.012:
                    r[i] = g[3] + MARGEM
                else:
                    r[i] = max(0.0, MARGEM - d)
                continue
        g = bvh.ray_cast(P - D * 1e-5, -D, float(lim[v]) + 0.002)
        if g[0] is not None and Nf[g[2]] @ nv > 0.15:      # a pele furou o pano
            d = g[3]; q = Vector(g[0]) - D * 1e-5
            g2 = bvh.ray_cast(q, -D, 0.006)
            if g2[0] is not None and Nf[g2[2]] @ nv < -0.15:
                d += g2[3]
            r[i] = d + MARGEM
    return r


if a and a[0] != 'junta':
    k, de = (int(v) for v in a[0].split('/'))
    malhas = {p: (O[p], le(O[p])) for p in PECAS}
    # só a pele que o pano cobre no repouso
    NX = normais_np(X, F); sel = {}
    for p in PECAS:
        Xp, Fp, _ = malhas[p][1]
        b = BVHTree.FromPolygons([Vector(q) for q in Xp], [tuple(int(i) for i in f) for f in Fp])
        lo, hi = Xp.min(0) - 0.01, Xp.max(0) + 0.01; cand = np.nonzero(((X > lo) & (X < hi)).all(1))[0]
        ok = [v for v in cand if b.ray_cast(Vector(X[v]), Vector(NX[v]), 0.07)[0] is not None or (lambda g: g[0] is not None and np.array(g[1]) @ NX[v] > 0.15)(b.ray_cast(Vector(X[v]), Vector(-NX[v]), 0.010))]
        sel[p] = np.array(ok)
    out = {}
    for q in (JOGO + QUAIS)[k::de]:
        poe(q); Y = avalia(corpo); Ny = normais_np(Y, F)
        for p in PECAS[:1] if q in JOGO else PECAS:
            Yp = avalia(malhas[p][0]); Fp = malhas[p][1][1]
            b = BVHTree.FromPolygons([Vector(v) for v in Yp], [tuple(int(i) for i in f) for f in Fp])
            e1 = Yp[Fp[:, 1]] - Yp[Fp[:, 0]]; Nf = np.cross(e1, Yp[Fp[:, 2]] - Yp[Fp[:, 0]]); Nf /= np.maximum(np.linalg.norm(Nf, axis=1, keepdims=True), 1e-12)
            r = np.zeros(n); r[sel[p]] = mede(Y, Ny, b, Nf, sel[p], LIM[p]); out['%s|%s' % (p, q)] = r
            fura = r > MARGEM + 1e-4
            print('[k52b] %-9s %-7s pele por fora do pano em %5d vértices de %d, até %.1f mm; perto demais em %d (%.0f s)' % (q, p, int(fura.sum()), len(sel[p]), r.max() * 1000, int((r > 0).sum()), time.time() - t0))
    np.savez_compressed(os.path.join(OUT, 'k52_recuo_%d.npz' % k), **out)
else:
    import glob
    tudo = {p: np.zeros(n) for p in PECAS}
    for f in glob.glob(os.path.join(OUT, 'k52_recuo_[0-9].npz')):
        z = np.load(f)
        for ch in z.files:
            p = ch.split('|')[0]; assert len(z[ch]) == n, 'recuo medido em outra malha'
            tudo[p] = np.maximum(tudo[p], z[ch])
    grau = np.bincount(A.ravel(), minlength=n).astype(float); sai = {}
    if a[1:] == ['axila']:                      # a pele que some sob a peça não precisa recuar, e puxava para o fundo a que fica à vista pela boca da manga
        z = np.load(os.path.join(OUT, 'k52_axila.npz'))
        for p, q in (('Camisa', 'axila'), ('Calca', 'virilha')):
            m = z[q].copy()
            for _ in range(2): c = m.copy(); c[A[~m[A[:, 0]], 1]] = False; c[A[~m[A[:, 1]], 0]] = False; m = c
            tudo[p][m & (X[:, 2] < 1.36)] = 0      # junto à gola a pele funda ajuda: ali se olha de cima
    for p in PECAS:
        need = np.minimum(tudo[p], LIM[p]); r = need.copy()
        for _ in range(3):                      # os vizinhos também: entre dois vértices a face não pode voltar a furar
            m = r.copy(); np.maximum.at(m, A[:, 0], r[A[:, 1]]); np.maximum.at(m, A[:, 1], r[A[:, 0]]); r = m
        alvo = r.copy()
        for _ in range(14):
            s_ = np.zeros(n); np.add.at(s_, A[:, 0], r[A[:, 1]]); np.add.at(s_, A[:, 1], r[A[:, 0]])
            r = np.maximum(0.5 * r + 0.5 * s_ / np.maximum(grau, 1), need)
        sai[p] = r.astype(np.float32)
        print('[k52b] %s: recuo em %d vértices, máximo %.1f mm, médio %.1f mm' % (p, int((r > 1e-4).sum()), r.max() * 1000, r[r > 1e-4].mean() * 1000))
    if a[1:] == ['axila']:
        # o recuo segue a normal do repouso, que na pose aponta para outro lado: com a pele já recuada mede-se o que falta e soma-se
        cam = O['Camisa']; Fp = le(cam)[1]; r = sai['Camisa'].astype(np.float64); NX = normais_np(X, F); faces = [tuple(int(i) for i in f) for f in Fp]
        sel = np.nonzero((r > 1e-4) & ~z['axila'])[0]
        for vez in range(3):
            poe_co(corpo, X - NX * r[:, None]); falta = np.zeros(n)
            for q in JOGO:
                poe(q); Y = avalia(corpo); Yp = avalia(cam); Nf = np.cross(Yp[Fp[:, 1]] - Yp[Fp[:, 0]], Yp[Fp[:, 2]] - Yp[Fp[:, 0]]); Nf /= np.maximum(np.linalg.norm(Nf, axis=1, keepdims=True), 1e-12)
                m = mede(Y, normais_np(Y, F), BVHTree.FromPolygons([Vector(v) for v in Yp], faces), Nf, sel, LIM['Camisa']); falta[sel] = np.maximum(falta[sel], np.where((m > MARGEM + 1e-4) & (m < 0.010), m, 0))      # mais que isso é outra dobra do pano, e recuar não a alcança
            print('[k52b] Camisa: com a pele recuada, ainda furam %d vértices, até %.1f mm (%.0f s)' % (int((falta > 0).sum()), max(0, falta.max() - MARGEM) * 1000, time.time() - t0))
            if vez == 2: break
            need = np.minimum(r + falta, np.maximum(LIM['Camisa'], r)); r = need.copy(); mexe = falta > 0
            for _ in range(4): c = mexe.copy(); c[A[mexe[A[:, 0]], 1]] = True; c[A[mexe[A[:, 1]], 0]] = True; mexe = c
            for _ in range(8):
                s_ = np.zeros(n); np.add.at(s_, A[:, 0], r[A[:, 1]]); np.add.at(s_, A[:, 1], r[A[:, 0]]); r = np.where(mexe, np.maximum(0.5 * r + 0.5 * s_ / np.maximum(grau, 1), need), r)
        # entre a gola e a zona do ombro sobra uma tira de pele por onde passa a dobra da manga erguida: 2 mm de folga a mais, que se desfazem antes da gola
        vies = np.zeros(len(cam.data.vertices), np.float32); cam.data.attributes['Vies'].data.foreach_get('value', vies); G = le(cam)[0][vies > 0.5][::5]
        tira = np.nonzero((X[:, 2] > 1.38) & (np.abs(X[:, 0]) > 0.085) & (np.abs(X[:, 0]) < 0.16) & (r > 1e-4))[0]
        d = np.concatenate([np.linalg.norm(X[q][:, None] - G[None], axis=2).min(1) for q in np.array_split(tira, 20)])
        r[tira] = np.minimum(r[tira] + 0.002 * np.clip((d - 0.008) / 0.008, 0, 1), LIM['Camisa'][tira])
        print('[k52b] Camisa: folga a mais em %d vértices junto à gola' % int((d > 0.008).sum()))
        sai['Camisa'] = r.astype(np.float32)
    np.savez_compressed(os.path.join(OUT, 'k52_recuo.npz'), **sai)
    print('[k52b] pronto')
