"""cb10: o corpo base feminino, do corpo da Anahí (porte e umbigo já feitos), com o esqueleto dela sem os ossos do cabelo e uma cabeça sem rosto. Sai Builds/corpobase/mulher.blend e cabeca.npz.
blender -b --factory-startup -P Tools/CorpoBase/cb10_mulher.py"""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/CorpoBase')
from cb_util import *
import bpy, an_porte
bpy.ops.wm.open_mainfile(filepath=ANAHI); O = bpy.data.objects; arm = O['Anahi']; arm.data.pose_position = 'REST'
c, r = O['Anahi_Corpo'], O['Anahi_Rosto']; z = np.load(A30); nP = len(z['X'])
if r.data.shape_keys:
    for k in r.data.shape_keys.key_blocks: k.value = 0
# ---- corpo, como está
X, F = U.co(c), U.tris(c)[0]; W, g = U.matriz_pesos(c); g = list(g); me = c.data; assert (np.array([len(p.vertices) for p in me.polygons]) == 3).all(); UVc = {k: uv(me, k) for k in ('UVMap', 'UV2', 'UV3')}; mi = materiais(me); Nc = normais_de(c); corc = cor_de(c)
# ---- cabeça: só a pele, com olhos e boca tapados
Xr, Fr = U.co(r), U.tris(r)[0]; Wr, gr = U.matriz_pesos(r); Lr = U.tris(r)[1]; pele = (Fr < nP).all(1); uvr = np.zeros((nP, 2)); uvr[Fr[pele].ravel()] = uv(r.data, 'UVMap')[Lr[pele].ravel()]
Fp = Fr[pele]; usa = np.unique(Fp); assert len(usa) == nP, (len(usa), nP)
z2r = np.zeros(nP); z2r[Fp.ravel()] = uv(r.data, 'UV2')[Lr[pele].ravel(), 0]; Nr0 = normais_de(r)[:nP]
Xh, Fh, uvh, Wh, gola = sem_rosto(Xr[:nP].astype(float), Fp, uvr, Wr[:nP], float(z['S']), z['T'] + [0, 0, an_porte.H])
# a pele é uma só através do anel: mesma posição, mesma normal, mesmos pesos
from mathutils.kdtree import KDTree
kd = KDTree(len(X)); [kd.insert(p, i) for i, p in enumerate(X.tolist())]; kd.balance(); par = [kd.find(Xh[i].tolist()) for i in gola]; assert max(p[2] for p in par) < 2e-5, max(p[2] for p in par); ic = np.array([p[1] for p in par]); gola = np.array(gola)
Nh = unit(normais(Xh, Fh)); Nh[gola] = Nc[ic]; G = list(dict.fromkeys(g + list(gr)))
def em(W_, de): o = np.zeros((len(W_), len(G))); o[:, [G.index(k) for k in de]] = W_; return o
Wc, Wh = em(W, g), quatro(em(Wh, gr)); Wh[gola] = quatro(Wc[ic]); Xh[gola] = X[ic]
soltos = [j for j, k in enumerate(G) if k.startswith('Cabelo')]; assert not Wc[:, soltos].any() and not Wh[:, soltos].any(), 'pele presa ao cabelo'
zona = np.full(len(Xh), (rig_do_jogo('anahi')['zonas'].index('rosto') + .5) / 256); zona[:nP] = z2r
np.savez_compressed(OUT + '/cabeca.npz', X=Xh, F=Fh, uv=uvh, W=Wh, G=np.array(G), N=Nh, gola=gola, zona=zona, nP=nP, X0=Xr[:nP])
# ---- esqueleto: fora os ossos do cabelo, que é de cada pessoa
for o in list(O):
    if o is not arm: bpy.data.objects.remove(o)
bpy.context.view_layer.objects.active = arm; arm.hide_set(False); arm.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); [arm.data.edit_bones.remove(b) for b in list(arm.data.edit_bones) if b.name.startswith('Cabelo')]; bpy.ops.object.mode_set(mode='OBJECT'); arm.name = arm.data.name = 'Mulher'
fora = [k for k in G if k not in arm.data.bones and k not in [G[j] for j in soltos]]; assert not fora, fora
k = [j for j in range(len(G)) if j not in soltos]; G = [G[j] for j in k]
cb = np.ones((len(Xh), 4), np.float32)
malha('Mulher_Corpo', X, F, UVc, ['corpo', 'maos'], mi, Nc, Wc[:, k], G, arm, corc)
lv = Fh.ravel(); malha('Mulher_Cabeca', Xh, Fh, dict(UVMap=uvh[lv], UV2=np.stack([zona[lv], np.full(len(lv), .5)], 1)), ['cabeca'], np.zeros(len(Fh), int), Nh, Wh[:, k], G, arm, cb)
print('[cb10] mulher: corpo %d triângulos, cabeça %d, %d ossos, anel de %d pontos, altura %.3f' % (len(F), len(Fh), len(arm.data.bones), len(gola), Xh[:, 2].max()))
bpy.ops.wm.save_as_mainfile(filepath=OUT + '/mulher.blend', compress=True)
