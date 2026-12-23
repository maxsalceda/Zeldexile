"""Etapa 52e: as dobras da roupa básica valem para o caminho inteiro do membro, e não só para as poses em que o k52d as assentou.
Sem isto, no meio de um golpe a calça fazia pontas entre o bolso e o cordão (kaya_solta.py) e a camisa amassava na axila (kaya_camisa.py).

  blender -b --factory-startup -P Tools/Kaya/k52e_solta.py             (a calça; e o que a camisa precisa, em k52_camisa_entra.npz)
  python Tools/Kaya/kaya_camisa.py                                     (a camisa)
  blender -b --factory-startup -P Tools/Kaya/k52e_solta.py -- camisa   (depois: grava a camisa e assenta a correia por cima dela)

Lê e grava as formas em k52.blend e k52_normais.npz. As do k52d ficam em k52_presas.npz e k52_presas_camisa.npz: rodar de novo parte
delas, não do já solto.
"""
import json, os, sys
import bpy
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import OUT, abre, argumentos, le, matriz_pesos, normais_np, salva  # noqa: E402
from kaya_camisa import solta_correia  # noqa: E402
from kaya_solta import solta_calca  # noqa: E402

abre('k52.blend'); arm = bpy.data.objects['Kaya']; o = bpy.data.objects['Calca']; corpo = bpy.data.objects['corpo']
PRESAS, NORMAIS = os.path.join(OUT, 'k52_presas.npz'), os.path.join(OUT, 'k52_normais.npz'); normais = dict(np.load(NORMAIS))


def formas(ob, presas, nome):
    """(pontos, faces, blocos, formas, normais delas) como o k52d as deixou; na primeira vez, guardadas em presas."""
    X_, F_, _ = le(ob); X_ = X_.astype(np.float64); bl = {k.name: k for k in ob.data.shape_keys.key_blocks if k.name != 'Basis'}
    if ob.get('solta'):
        z = np.load(presas); return X_, F_, bl, {f: z['D|' + f].astype(np.float64) for f in bl}, {f: z['n|' + f].astype(np.float64) for f in bl}
    D_ = {}
    for f, k in bl.items(): q = np.zeros(len(X_) * 3, np.float32); k.data.foreach_get('co', q); D_[f] = q.reshape(-1, 3).astype(np.float64) - X_
    N_ = {f: normais[nome + '|' + f].astype(np.float64) for f in bl}
    np.savez_compressed(presas, **{'D|' + f: d.astype(np.float32) for f, d in D_.items()}, **{'n|' + f: d.astype(np.float32) for f, d in N_.items()}); return X_, F_, bl, D_, N_


def guarda(ob, nome, X_, bl, D_, N_):
    for f, k in bl.items(): k.data.foreach_set('co', (X_ + D_[f]).astype(np.float32).ravel()); normais[nome + '|' + f] = N_[f].astype(np.float32)
    ob['solta'] = 1


class Osso:                                                       # o que kaya_couro.coxas pede da base
    pass


base = Osso(); base.arm = arm; base.rig = json.load(open(os.path.join(OUT, 'k52_rig.json'), encoding='utf-8')); base.J = {k: np.array(v) for k, v in base.rig['juntas'].items()}
base.ossos = [b.name for b in arm.data.bones]; base.io = {k: i for i, k in enumerate(base.ossos)}; base.rest = np.stack([np.array(b.matrix_local.inverted()) for b in arm.data.bones])


def pesos(ob):
    P_, nomes = matriz_pesos(ob); W_ = np.zeros((len(P_), len(base.ossos)))
    for i, nm in enumerate(nomes):
        if nm in base.io: W_[:, base.io[nm]] = P_[:, i]
    return W_ / np.maximum(W_.sum(1, keepdims=True), 1e-9)


base.matrizes = lambda: (bpy.context.view_layer.update(), np.stack([np.array(arm.pose.bones[k].matrix) for k in base.ossos]) @ base.rest)[1]
cam, cor = bpy.data.objects['Camisa'], bpy.data.objects['Correia']; ENTRA, SAI = os.path.join(OUT, 'k52_camisa_entra.npz'), os.path.join(OUT, 'k52_camisa_sai.npz')
if argumentos() != ['camisa']:
    X, F, blocos, D, Dn = formas(o, PRESAS, 'Calca'); Xc, Fc, _ = le(corpo); novas, novas_n, _ = solta_calca(base, X, F, pesos(o), D, Dn, (Xc, Fc)); guarda(o, 'Calca', X, blocos, novas, novas_n)
    X, F, _, D, Dn = formas(cam, os.path.join(OUT, 'k52_presas_camisa.npz'), 'Camisa'); kd = KDTree(len(X)); [kd.insert(Vector(p), i) for i, p in enumerate(X)]; kd.balance()
    um = np.unique([min(h[1] for h in kd.find_range(Vector(p), 1.5e-5)) for p in X], return_inverse=True)[1]          # os pontos colados contam como um
    perto = np.nonzero((Xc[:, 2] > 1.0) & (Xc[:, 2] < 1.52) & (np.abs(Xc[:, 0]) < 0.42))[0]; perto = perto[np.unique(np.round(Xc[perto] / 0.006).astype(int), axis=0, return_index=True)[1]]      # a pele do tronco e dos braços, um ponto a cada 6 mm
    if os.path.exists(SAI): os.remove(SAI)
    np.savez(ENTRA, X=X, F=F, W=pesos(cam), um=um, ossos=base.ossos, CX=Xc[perto], CN=normais_np(Xc, Fc)[perto], CW=pesos(corpo)[perto], **{'J|' + k: v for k, v in base.J.items()}, **{'D|' + f: d for f, d in D.items()}, **{'n|' + f: d for f, d in Dn.items()})
else:
    z = np.load(SAI); X, F, blocos, _, _ = formas(cam, os.path.join(OUT, 'k52_presas_camisa.npz'), 'Camisa'); novas = {f: z['D|' + f].astype(np.float64) for f in blocos}; guarda(cam, 'Camisa', X, blocos, novas, {f: z['n|' + f] for f in blocos})
    Xr, Fr, _ = le(cor); Xr = Xr.astype(np.float64); d, dn = solta_correia(Xr, Fr, pesos(cor), X, F, pesos(cam), novas, base.ossos); guarda(cor, 'Correia', Xr, {k.name: k for k in cor.data.shape_keys.key_blocks if k.name != 'Basis'}, d, dn)
np.savez_compressed(NORMAIS, **normais); salva('k52.blend'); print('[k52e] pronto')
