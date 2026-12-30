"""cb30: leva um corpo base ao jogo: base_<quem>.fbx (corpo, cabeça sem rosto e roupa de baixo, cada peça com três níveis de distância), as texturas neutras e as três fichas:
  _rig.json   ossos, zonas, peças, músculos (o mesmo formato dos heróis: KayaBody.RigData)
  _juntas.json e _mao.json   dedos, pernas e punho (o mesmo formato dos moradores: VillagerJoints e VillagerActor.Hands)
blender -b --factory-startup -P Tools/CorpoBase/cb30_exporta.py -- mulher|homem [pasta]"""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/CorpoBase')
from cb_util import *
from cb_pele import claviculas
import base64, zlib, bpy
from mathutils.kdtree import KDTree
ARG = sys.argv[sys.argv.index('--') + 1:]; QUEM = ARG[0]; PARA = ARG[1] if len(ARG) > 1 else JOGO + '/Moradores'; M = QUEM.capitalize(); ID = 'base_' + QUEM; ELA = QUEM == 'mulher'
bpy.ops.wm.open_mainfile(filepath=OUT + '/%s.blend' % QUEM); O = bpy.data.objects; arm = O[M]; corpo, cab = O[M + '_Corpo'], O[M + '_Cabeca']; J = {b.name: np.array(b.head_local) for b in arm.data.bones}
HER = rig_do_jogo('anahi' if ELA else 'kaya'); ZN = HER['zonas']; X, F = U.co(corpo).astype(float), U.tris(corpo)[0]; W, g = U.matriz_pesos(corpo); W = quatro(W); N = normais_de(corpo); lv = loops(corpo.data); uvb = np.zeros((len(X), 2)); uvb[lv] = uv(corpo.data, 'UVMap')
# ------------------------------------------------------------------------------------------------ roupa de baixo: peças à parte, para a pele nua nunca aparecer num morador
braco = sum(W[:, j] for j, k in enumerate(g) if any(t in k for t in ('Arm', 'Hand', 'Elbow', 'Encaixe')) and not k.startswith('Spine')); ax, y, z = np.abs(X[:, 0]), X[:, 1], X[:, 2]; mn = lambda a, b, k=.010: -k * np.logaddexp(-a / k, -b / k); mx = lambda a, b, k=.006: k * np.logaddexp(a / k, b / k)
CORTES = dict(baixo=mn(np.where(ELA, .985, .975) - z + .10 * y * 0, z - np.where(ELA, .815, .760) + .25 * (.09 - ax)))
if ELA: CORTES['cima'] = mx(mn(z - 1.190, 1.292 - z), mn(.017 - np.abs(ax - np.interp(z, [1.28, 1.37, 1.45], [.066, .062, .056])), z - 1.275))
PECAS = []; dentro_ = {}
for nome, f in CORTES.items():
    f = np.where((braco > .5) | (ax > .20), -1, f); Xp, Tp, Np, Wp, fp, nb = peca_de_pele(X, F, N, W, f); usa = np.unique(Tp); no = np.full(len(Xp), -1); no[usa] = np.arange(len(usa)); Xp, Np, Wp, fp, Tp = Xp[usa], Np[usa], Wp[usa], fp[usa], no[Tp]
    u_ = np.stack([np.clip(fp / .06, 0, 1) * .96 + .02, np.full(len(fp), .5)], 1)[Tp.ravel()]; o = malha('%s_%s' % (M, nome.capitalize()), Xp, Tp, dict(UVMap=u_), ['roupa'], np.zeros(len(Tp), int), Np, Wp, g, arm); dentro_[nome] = f
    # a pele debaixo dela some: célula do mapa da pele em que todos os pontos estão cobertos
    L = 1024; cel = np.clip((uvb * L).astype(int), 0, L - 1); c = cel[:, 1] * L + cel[:, 0]; sob = f > .009; n_, s_ = np.bincount(c, minlength=L * L), np.bincount(c, sob, L * L); bits = (n_ > 0) & (s_ == n_)
    lig, des = bits.reshape(L, L).copy(), ((n_ > 0) & (s_ < n_)).reshape(L, L)
    for _ in range(4):                                                                   # as células sem ponto entre pontos cobertos: é nelas que caem os dos níveis de longe
        viz = lambda a: a | np.roll(a, 1, 0) | np.roll(a, -1, 0) | np.roll(a, 1, 1) | np.roll(a, -1, 1); a, b = viz(lig), viz(des); lig, des = lig | (a & ~b & ~des), des | (b & ~a & ~lig)
    bits = lig.ravel(); PECAS.append(dict(id='roupa_de_baixo_' + nome, malha=o.name, lugar='baixo_' + nome, materiais=['Moradores/' + ID + '_roupa_cor'], cobre=[], sola=0., mascara_lado=L, mascara=base64.b64encode(zlib.compress(np.packbits(bits, bitorder='little').tobytes(), 9)).decode()))
    print('[cb30] %s: %d triângulos, %d barras %s; esconde %.0f%% da pele debaixo dela' % (nome, len(Tp), len(nb), nb, 100 * bits[c][sob].mean()))
# ------------------------------------------------------------------------------------------------ níveis de distância: corpo e cabeça se reduzem juntos, para o pescoço não abrir
for s, r in (('_lod1', .20), ('_lod2', .055), ('_lod3', .016)): print('[cb30] %s: corpo, cabeça %s; roupa de baixo %s' % (s, reduz([corpo, cab], r, s, arm), [reduz([O[p['malha']]], r * 1.2, s, arm)[0] for p in PECAS]))
# ------------------------------------------------------------------------------------------------ fichas
JN = dict(ossos=len(arm.data.bones)); d = {k: v for k, v in HER.items() if k not in ('cadeias', 'colisores', 'panos', 'mechas', 'pecas', 'olhos', 'medidas')}
Xc = U.co(cab).astype(float); d['altura'] = round(float(Xc[:, 2].max()), 4); d['ossos'] = JN['ossos']; d['mechas'] = []; pe = X[(z < .025) & (X[:, 0] > 0)]; tor = J['LeftFoot']; an = rig_do_jogo('anahi'); d['rostoOssos'] = an['rostoOssos']
esc = 1.
if not ELA: ex = json.load(open(OUT + '/homem.json', encoding='utf-8')); esc = ex['escala']; d['musculos'] = [dict(osso=m['osso'], lado=m['lado'], move=[dict(sinal=s, v=dict(zip('xyz', un(v)))) for s, v in m['move'].items()]) for m in ex['musculos']]
d['rostoFormas'] = [dict(f, v=[{e: round(v[e] * esc, 5) for e in 'xyz'} for v in f['v']]) for f in an['rostoFormas']]
d['olhos'] = [dict(o, centro=un(J[o['osso']]), raio=round(o['raio'] * esc, 5)) for o in an['olhos']]
d['medidas'] = dict(calcanhar=round(float(pe[:, 1].max() - tor[1]), 4), ponta_pe=round(float(tor[1] - pe[:, 1].min()), 4), quadril=round(float(J['Hips'][2]), 4), ombro=round(float(J['LeftArm'][2]), 4), olhos=round(float(J['LeftEye'][2]), 4), escudo=0.)
pc = next(p for p in HER['pecas'] if p['id'] == 'corpo'); d['pecas'] = [dict(pc, malha=corpo.name, materiais=['Moradores/%s_%s_cor' % (ID, q) for q in ('corpo', 'maos')]), dict(id='rosto', malha=cab.name, lugar='rosto', materiais=['Moradores/' + ID + '_cabeca_cor'], cobre=[], sola=0.)] + PECAS
json.dump(d, open(PARA + '/%s_rig.json' % ID, 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
maos, punho = [], {}
for l, L in (('E', 'Left'), ('D', 'Right')):
    h = J[L + 'Hand']; ded = ('Pinky', 'Ring', 'Middle', 'Index'); P = {k: [J['%sHand%s%d' % (L, k, i)] for i in (1, 2, 3, 4)] for k in ded + ('Thumb',)}; no_ = np.array([P[k][0] for k in ded]); f = unit(no_[1:3].mean(0) - h); s = no_[3] - no_[0]; s = unit(s - f * (s @ f)); n = unit(np.cross(s, f)) * (1 if l == 'D' else -1)
    dobra = np.mean([P[k][3] - P[k][0] for k in ded], 0); assert dobra @ n > -.01, ('a palma ficou do avesso', l, dobra @ n)
    t = P['Thumb']; v0 = unit(t[3] - t[1]); alvo = no_[2:].mean(0) + n * .045 + f * .010 - t[1]; eixo = unit(np.cross(v0, unit(alvo))); cano = J['Encaixe_Mao' + l]; grosso = .0070 if ELA else .0085
    ray = lambda k: dict(ossos=['%sHand%s%d' % (L, k, i) for i in (1, 2, 3)], pontos=[c for p in P[k] for c in un(p)]); maos.append(dict(lado=l, frente=un(f), palma=un(n), polegarPara=un(s), polegarEixo=un(eixo), grosso=grosso, dedos=[ray(k) for k in ded], polegar=ray('Thumb'))); punho[l] = dict(at=un(cano), along=un(s), fingers=un(f), palm=un(n), radius=.020)
pant = []
for L in ('Left', 'Right'):
    a, e = J[L + 'Leg'], J[L + 'Foot']; q = e - a; C = np.linalg.norm(q); q /= C; tras = unit(np.array([0, 1., 0]) - q * q[1]); p = X - a; t = p @ q / C; fora = p @ tras; perna = np.abs(X[:, 0] - a[0]) < .09
    for lo, hi in ((.10, .55), (.45, .85)): k = perna & (t > lo) & (t < hi); pant += [round(float(np.percentile(fora[k], 98.5)), 4), round(float(-fora[k].min()), 4)]
json.dump(dict(meias=[], torcoes=[], maos=maos, cadeias=[], panturrilhas=pant), open(PARA + '/%s_juntas.json' % ID, 'w'), indent=0)
frente = lambda z0: float(Xc[(np.abs(Xc[:, 0]) < .02) & (np.abs(Xc[:, 2] - z0) < .012)][:, 1].min()); boca = J['FaceLipUpC'][2] * .5 + J['FaceLipLowC'][2] * .5; olho = J['LeftEye'][2]; tr = X[(ax < .05) & (np.abs(z - 1.30) < .03)]
punho.update(boca=un([0, frente(boca), boca]), olhos=un([0, frente(olho), olho]), costas=round(float(tr[:, 1].max()), 4)); json.dump(punho, open(PARA + '/%s_mao.json' % ID, 'w'), indent=0)
# ------------------------------------------------------------------------------------------------ texturas neutras: só o desenho da pele, em branco; a cor é de cada pessoa (SkinShare em HumanBase.cs)
CLARO = .86
def neutra(origem, sai):
    im = bpy.data.images.load(JOGO + '/%s.png' % origem); p = U.pixels(im); c = p[..., :3]; med = np.median(c.reshape(-1, 3)[::7], 0); r = c / med; cinza = (np.ptp(c, 2) < .08) & (c.max(2) < .9); r[cinza] = 1; r = np.clip(r, .45, 1 / CLARO) * CLARO; r = claviculas(r[::-1])[::-1] if sai == 'corpo' else r; grava(r, sai)
def grava(r, sai):
    h, w = r.shape[:2]; im = bpy.data.images.new(sai, w, h); q = np.ones((h, w, 4), np.float32); q[..., :3] = r; im.pixels.foreach_set(q.ravel()); im.filepath_raw = PARA + '/%s_%s_cor.png' % (ID, sai); im.file_format = 'PNG'; im.save()
neutra('anahi_corpo_lisa_cor', 'corpo'); neutra('anahi_maos_cor', 'maos'); grava(np.full((64, 64, 3), CLARO), 'cabeca')
t = np.ones((16, 128)) * CLARO; u_ = (np.arange(128) + .5) / 128 * .0625 - .001; t[:, (u_ > .0085) & (u_ < .0100)] *= .72; t[:, u_ < .0085] *= .95; grava(np.repeat(t[..., None], 3, 2), 'roupa')
# ------------------------------------------------------------------------------------------------ fbx
todas = [o for o in O if o.type == 'MESH']; bpy.ops.object.select_all(action='DESELECT')
for o in todas:
    o.data.name = o.name; o.select_set(True); W_, g_ = U.matriz_pesos(o); assert (W_ > 0).sum(1).max() <= 4 and np.abs(W_.sum(1) - 1).max() < 2e-3, o.name; assert not [k for k in g_ if k not in J], o.name
arm.hide_set(False); arm.select_set(True); bpy.context.view_layer.objects.active = arm; arm.data.pose_position = 'REST'
bpy.ops.export_scene.fbx(filepath=PARA + '/%s.fbx' % ID, use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_armature_deform_only=False, colors_type='LINEAR')
bpy.ops.wm.save_as_mainfile(filepath=OUT + '/%s_pronto.blend' % QUEM, compress=True); print('[cb30] %s: %d peças, %d músculos, altura %.3f; fbx %.1f MB' % (ID, len(d['pecas']), len(d['musculos']), d['altura'], os.path.getsize(PARA + '/%s.fbx' % ID) / 1e6))
