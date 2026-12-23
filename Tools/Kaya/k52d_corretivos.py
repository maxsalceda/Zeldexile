"""Etapa 52d: formas corretivas da roupa, uma por pose extrema do ombro e do quadril.

  blender -b --factory-startup -P Tools/Kaya/k52d_corretivos.py -- 0/6     (repartido entre processos)
  blender -b --factory-startup -P Tools/Kaya/k52d_corretivos.py -- junta   (depois: junta e grava as formas em k52.blend)

Os pesos sozinhos levam cada ponto do pano a uma média dos ossos: com o braço no alto o pano se dobra dentro de si na
axila, e com a coxa dobrada os bolsos de trás viram triângulos. Aqui cada peça é posta na pose pelo mesmo solucionador do
jogo e depois tratada como pano: as arestas voltam a ter o comprimento delas, a superfície volta a ter a curvatura dela e
nada entra no corpo. A diferença, trazida de volta para o repouso, vira uma forma ("shape key"); o jogo a acende conforme
a direção do braço ou da coxa (KayaRig, com os dados que o k53 grava em kaya_rig.json).
"""
import bpy, os, sys, json, time, glob
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
import kaya_rig as KR
import kaya_corretivos as KC
import kaya_correia
from kaya_pano import ANTES, Pano, colisor, folgas
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

t0 = time.time(); a = argumentos()
abre('k52.blend')
O = bpy.data.objects; arm = O['Kaya']; corpo = O['corpo']
rig = json.load(open(os.path.join(OUT, 'k52_rig.json'), encoding='utf-8')); J = {k: np.array(v) for k, v in rig['juntas'].items()}
for p_ in ('Camisa', 'Calca', 'Correia'):
    if O[p_].data.shape_keys: O[p_].shape_key_clear()


def suave(a_, b_, x): t = np.clip((x - a_) / (b_ - a_), 0, 1); return t * t * (3 - 2 * t)


def deforma(o):
    dg = bpy.context.evaluated_depsgraph_get(); ev = o.evaluated_get(dg); me = ev.to_mesh()
    Y = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get('co', Y); ev.to_mesh_clear()
    return Y.reshape(-1, 3)


PESOS = {}


def matrizes(o):
    """Matriz 3x3 da pele em cada vértice, na pose atual."""
    if o.name not in PESOS: W, nomes = matriz_pesos(o); PESOS[o.name] = (W / np.maximum(W.sum(1, keepdims=True), 1e-9), nomes)
    W, nomes = PESOS[o.name]
    M = np.stack([np.array((arm.pose.bones[k].matrix @ arm.data.bones[k].matrix_local.inverted()).to_3x3()) for k in nomes])
    return np.einsum('vb,bij->vij', W, M)


def regiao(peca, lado, X):
    """solto: onde o pano se acomoda; k: o quanto ainda segue a pele ali."""
    sg = 1 if lado == 'Left' else -1; x = X[:, 0] * sg
    if peca == 'Camisa':
        A = J[lado + 'Arm']; d = np.linalg.norm((X - A) * [1, 1, 0.75], axis=1)
        solto = (1 - suave(0.23, 0.33, d)) * suave(0.0, 0.06, x) * suave(X[:, 2].min() + 0.02, X[:, 2].min() + 0.09, X[:, 2])
        solto *= suave(0.052, 0.080, np.linalg.norm((X - J['Neck'] - [0, 0, 0.03]) * [1, 1, 0.6], axis=1))
        k = np.full(len(X), 0.004)
        k = np.maximum(k, 0.03 * suave(0.05, 0.13, (X - A) @ unit(J[lado + 'ForeArm'] - A)))      # a boca da manga sobe pouco
        return solto, k
    # a calça é assentada com as duas pernas na pose (o gancho é um pano só); depois cada lado leva a sua metade
    topo = X[:, 2].max(); jz = J['LeftLeg'][2]
    solto = (1 - suave(topo - 0.075, topo - 0.040, X[:, 2])) * suave(jz + 0.10, jz + 0.20, X[:, 2])
    return solto, np.full(len(X), 0.004)


def gancho(X, larg, alto):
    """1 no gancho da calça, onde os quatro panos se encontram, e 0 longe dele."""
    return np.exp(-(X[:, 0] / larg) ** 2) * np.clip((alto - np.abs(X[:, 2] - (J['LeftUpLeg'][2] - 0.080))) / 0.03, 0, 1)


def firmeza(peca, X):
    """Até quanto o pano pode encurtar. No gancho, costurado com quatro panos, quase nada: as faces dali se dobravam sobre si."""
    if peca == 'Camisa': return 0.80
    return 0.80 + 0.14 * gancho(X, 0.040, 0.09)


if a and a[0] != 'junta':
    q, de = (int(v) for v in a[0].split('/'))
    XC, FC, _ = le(corpo); panos = {}; out = {}
    lista = [(p, nm, l) for p, nm in KC.FORMAS for l in (('dois',) if p == 'Calca' else ('Left', 'Right'))]
    for peca, nome, lado in lista[q::de]:
        if peca not in panos: panos[peca] = Pano(O[peca], liso=peca == 'Calca'); panos[peca].fol = folgas(panos[peca].X, XC, FC)
        pn = panos[peca]
        solto, k = regiao(peca, lado, pn.X)
        D = None
        for etapa in ANTES.get(nome, []) + [nome]:
            KC.poe(arm, etapa, lado); Yc = deforma(corpo); P = deforma(O[peca]); M = matrizes(O[peca])
            cl = colisor(Yc, FC, pn, P, pn.fol, solto)
            Q = pn.assenta(P, k, solto, cl, encolhe=firmeza(peca, pn.X), lasca=np.ones(pn.n) if peca == 'Calca' else None, voltas=1700 if isinstance(etapa, str) else 700, Q=None if D is None else P + np.einsum('vij,vj->vi', M, D))
            D = np.linalg.solve(M, (Q - P)[:, :, None])[:, :, 0]
        # (não alisar D: no espaço do repouso vizinhos da axila têm giros muito diferentes, e o pano amarrotaria)
        i, j = pn.A2[:, 0], pn.A2[:, 1]; r0 = np.linalg.norm(P[j] - P[i], axis=1) / np.linalg.norm(pn.X[j] - pn.X[i], axis=1); r1 = np.linalg.norm(Q[j] - Q[i], axis=1) / np.linalg.norm(pn.X[j] - pn.X[i], axis=1)
        # a normal que, girada pela pele nesta pose, dá a do pano assentado: o Unity não tem como achá-la sozinho
        Nq = np.linalg.solve(M, normais_np(Q, pn.F)[:, :, None])[:, :, 0]; Nq /= np.maximum(np.linalg.norm(Nq, axis=1, keepdims=True), 1e-9)
        Dn = (Nq - normais_np(pn.X, pn.F)) * np.clip(solto * 6, 0, 1)[:, None]
        # nas pernas, cada uma leva o seu lado e o meio fica à parte: com uma só levantada o gancho não pode seguir a forma das duas
        larg = KC.MEIO.get(peca); ld, le_ = (suave(0, larg, pn.X[:, 0] * sg)[:, None] if larg else 1.0 for sg in (1, -1))
        for l, parte in ((('Left', ld), ('Right', le_), ('Meio', 1 - ld - le_)) if lado == 'dois' else ((lado, 1.0),)):
            out['%s|%s|%s' % (peca, nome, l)] = (D * parte).astype(np.float32); out['n|%s|%s|%s' % (peca, nome, l)] = (Dn * parte).astype(np.float32)
        if peca == 'Camisa':                   # a correia repousa sobre a camisa: fica por cima do pano já assentado
            oc = O['Correia']; Xc, Fc, _ = le(oc); Mc = matrizes(oc); Pc = deforma(oc); Qc = kaya_correia.na_pose(Xc, pn.X, pn.F, Q)
            nc_ = np.linalg.solve(Mc, normais_np(Qc, Fc)[:, :, None])[:, :, 0]; nc_ /= np.maximum(np.linalg.norm(nc_, axis=1, keepdims=True), 1e-9)
            out['c|%s|%s' % (nome, lado)] = np.linalg.solve(Mc, (Qc - Pc)[:, :, None])[:, :, 0].astype(np.float32); out['cn|%s|%s' % (nome, lado)] = (nc_ - normais_np(Xc, Fc)).astype(np.float32)
        preso = 0
        for v in np.nonzero(solto > 0.3)[0]:
            h = cl.bvh.find_nearest(Vector(Q[v]), 0.10); preso += h[0] is not None and (Q[v] - np.array(h[0])) @ np.array(h[1]) < -0.003
        print('[k52d] presos dentro do corpo: %d |' % preso, end=' ')
        print('%-7s %-9s %-5s andou até %4.0f mm; aresta esticada p99 %.2f -> %.2f; encolhida p1 %.2f -> %.2f (%.0f s)' % (peca, nome, lado, np.linalg.norm(D, axis=1).max() * 1000, *np.percentile(r0, [99]), *np.percentile(r1, [99]), *np.percentile(r0, [1]), *np.percentile(r1, [1]), time.time() - t0))
    np.savez_compressed(os.path.join(OUT, 'k52_forma_%d.npz' % q), **out)
else:
    tudo = {}
    for f in glob.glob(os.path.join(OUT, 'k52_forma_[0-9]*.npz')):
        z = np.load(f); tudo.update({c: z[c] for c in z.files})
    lista = [(p, nm, l) for p, nm in KC.FORMAS for l, _ in KR.LADOS]
    lista += [(p, nm, 'Meio') for p, nm in KC.FORMAS if p in KC.MEIO]
    quer = 2 * len(lista) + 2 * sum(p == 'Camisa' for p, _, _ in lista); assert len(tudo) == quer, 'faltam formas: %d de %d' % (len(tudo), quer); normais = {}
    for peca, nome, lado in lista:
        o = O[peca]; D = tudo['%s|%s|%s' % (peca, nome, lado)].astype(np.float64); assert len(D) == len(o.data.vertices)
        Dn = tudo['n|%s|%s|%s' % (peca, nome, lado)].astype(np.float64); alvos = [(o, D, Dn)]
        if peca == 'Camisa': alvos.append((O['Correia'], tudo['c|%s|%s' % (nome, lado)].astype(np.float64), tudo['cn|%s|%s' % (nome, lado)].astype(np.float64)))
        for ob, d, dn in alvos:
            ch = KC.chave_meio(nome) if lado == 'Meio' else KC.chave(nome, lado); normais['%s|%s' % (ob.name, ch)] = dn.astype(np.float32)
            if ob.data.shape_keys is None: ob.shape_key_add(name='Basis', from_mix=False)
            sk = ob.shape_key_add(name=ch, from_mix=False); sk.value = 0
            sk.data.foreach_set('co', (co(ob) + d).astype(np.float32).ravel())
    np.savez_compressed(os.path.join(OUT, 'k52_normais.npz'), **normais)
    for p_ in ('Camisa', 'Calca', 'Correia'):
        if 'solta' in O[p_]: del O[p_]['solta']              # formas novas: o k52e as solta de novo, sem as antigas
    salva('k52.blend'); print('[k52d] %d formas gravadas em k52.blend' % len(lista)); print('[k52d] pronto')
