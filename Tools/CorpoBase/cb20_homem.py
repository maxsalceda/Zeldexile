"""cb20: o corpo base masculino, do corpo do Kaya, com o esqueleto da Anahí: aos ossos dele entram os 82 de músculo, os do rosto e os dos olhos, cada um levado ao lugar
equivalente do corpo dele. A cabeça é a mesma do corpo feminino (mesma malha, mesma UV), nas proporções da dele. Lê mulher.blend e cabeca.npz (cb10); sai homem.blend.
blender -b --factory-startup -P Tools/CorpoBase/cb20_homem.py"""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/CorpoBase')
from cb_util import *
import bpy, bmesh, an_ossos
from mathutils import Vector
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree
V = np.array
def perto(P): kd = KDTree(len(P)); [kd.insert(p, i) for i, p in enumerate(P.tolist())]; kd.balance(); return kd
# ------------------------------------------------------------------------------------------------ o corpo feminino, para saber que ponto dele é qual ponto dela
bpy.ops.wm.open_mainfile(filepath=OUT + '/mulher.blend'); m = bpy.data.objects['Mulher_Corpo']; Xm, Lm, Um, Mm = U.co(m), loops(m.data), uv(m.data, 'UVMap'), materiais(m.data).repeat(3); Bm = bpy.data.objects['Mulher'].data.bones
rosto_m = {b.name: V(b.head_local) for b in Bm if b.name.startswith('Face') or b.name in ('LeftEye', 'RightEye')}; ossos = json.load(open(RAIZ + '/Tools/Anahi/ossos.json', encoding='utf-8'))['musculos']; Jm = {b.name: V(b.head_local) for b in Bm}
c = np.load(OUT + '/cabeca.npz'); Xh, Fh, uvh, Wh, Gh, Nh, gola, zonah, X0h = [c[k] for k in ('X', 'F', 'uv', 'W', 'G', 'N', 'gola', 'zona', 'X0')]; Gh = [str(k) for k in Gh]; nP = int(c['nP'])
bpy.ops.wm.open_mainfile(filepath=KAYA); O = bpy.data.objects; arm = O['Kaya']; arm.data.pose_position = 'REST'; k = O['Kaya_Corpo']; Xk = U.co(k).astype(float); Fk = U.tris(k)[0]; Lk, Uk, Mk = loops(k.data), uv(k.data, 'UVMap'), materiais(k.data).repeat(3); Nk = normais_de(k); Jk = {b.name: V(b.head_local) for b in arm.data.bones}
# ---- ponto dela -> ponto dele: as duas malhas têm a mesma UV
def par(mat_m, mat_k):
    j = np.nonzero(Mk == mat_k)[0]; kd = perto(np.c_[Uk[j], np.zeros(len(j))]); i = np.nonzero(Mm == mat_m)[0]; v, p = np.unique(Lm[i], return_index=True); r = [kd.find((*Um[i[q]], 0)) for q in p.tolist()]; d = V([x[2] for x in r]); w = Lk[j[V([x[1] for x in r])]]; b = d < 1e-6; return v[b], w[b]
iv, ik = [np.concatenate(q) for q in zip(par(0, 0), par(1, 2))]; dele = np.full(len(Xm), -1); dele[iv] = ik; print('[cb20] pontos com par no corpo dele: %.1f%%' % (100 * (dele >= 0).mean()), flush=True)
# ------------------------------------------------------------------------------------------------ o corte do pescoço, no mesmo lugar que o dela
gm = Xh[gola]; pd = perto(Xm[iv]); viz = np.unique([ik[pd.find(p)[1]] for p in gm.tolist()]); A_ = np.c_[Xk[viz][:, 1], np.ones(len(viz))]; (inc, z0), *_ = np.linalg.lstsq(A_, Xk[viz][:, 2], rcond=None); n_ = unit(V([0, -inc, 1.])); hk = Xk[:, 2] - inc * Xk[:, 1]; no_corpo = z0
while np.abs(Xk[np.abs(hk - z0) < .002][:, 0]).max() > .066: z0 += .001                       # os trapézios dele são mais altos: o corte sobe até passar só pelo pescoço
print('[cb20] o corte subiu %.0f mm' % (1000 * (z0 - no_corpo))); print('[cb20] corte: z = %.3f + %.2f y (resto %.1f mm)' % (z0, inc, 1000 * np.abs(A_ @ [inc, z0] - Xk[viz][:, 2]).max()))
bm = bmesh.new(); bm.from_mesh(k.data); bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, z0), plane_no=n_, clear_outer=True, dist=2e-4); bmesh.ops.triangulate(bm, faces=bm.faces[:])
bz = {v for e in bm.edges if e.is_boundary for v in e.verts}; bz = {v for v in bz if abs((v.co.z - z0 - inc * v.co.y)) < 6e-4 and abs(v.co.x) < .12}
for _ in range(40):                                                                       # a volta do corte fica lisa, e a pele junto dela acompanha
    novo = {}
    for v in bm.verts:
        h = v.co.z - z0 - inc * v.co.y
        if h < -.030 or abs(v.co.x) > .11 or not -.12 < v.co.y < .15: continue
        q = [e.other_vert(v) for e in v.link_edges]; q = [w for w in q if w in bz] if v in bz else q; s_ = Vector()
        for w in q: s_ += w.co
        novo[v] = v.co + (s_ / len(q) - v.co) * min(1., (h + .030) / .015) * .5
    for v, p in novo.items(): v.co = p
for v in bz: v.co.z = z0 + inc * v.co.y
bm.to_mesh(k.data); bm.free(); X = U.co(k).astype(float); F = U.tris(k)[0]; mi = materiais(k.data); assert not (mi == 1).any(), 'sobrou rosto no corpo'; mi = np.where(mi == 2, 1, 0); W, g = U.matriz_pesos(k); g = list(g); W = quatro(W); UVc = {q: uv(k.data, q) for q in ('UVMap', 'UV2', 'UV3')}; cor = cor_de(k)
# zonas inteiras (o corte mistura as duas do pescoço) e pele que não recua junto do anel
ZN = rig_do_jogo('kaya')['zonas']; lv = loops(k.data); alto = X[:, 2] - z0 - inc * X[:, 1]; meio = np.hypot(X[:, 0], X[:, 1] - .03) < .13; zc = np.clip(UVc['UV2'][:, 0] * 256 - .5, 0, 255).round(); zc = np.where((alto[lv] > -4e-4) & meio[lv], ZN.index('pescoco_baixo'), zc); UVc['UV2'] = np.stack([(zc + .5) / 256, np.full(len(zc), .5)], 1); UVc['UV3'] = UVc['UV3'] * np.where(meio, np.clip((-.006 - alto) / .022, 0, 1), 1)[lv][:, None]
anel = max(voltas(F), key=lambda b: X[b, 2].mean() if len(b) > 40 else 0); print('[cb20] corpo %d triângulos; anel de %d pontos' % (len(F), len(anel)))
# ------------------------------------------------------------------------------------------------ a cabeça dela nas proporções da dele
# escala e lugar por marcos: junta do pescoço, junta da cabeça, topo; largura e fundo pela casca do crânio dele
bk = BVHTree.FromPolygons(Xk.tolist(), Fk.tolist()); topo_k, topo_m = Xk[:, 2].max(), X0h[:, 2].max()
queixo_k = min(Xk[(np.abs(Xk[:, 0]) < .012) & (Xk[:, 2] > Jk['Head'][2] - .05) & (Xk[:, 1] < -.055)][:, 2]); queixo_m = min(X0h[(np.abs(X0h[:, 0]) < .012) & (X0h[:, 1] < -.055)][:, 2]); gk, gz = X[anel][:, 2].mean(), gm[:, 2].mean()
zs_m, zs_k = [gz, queixo_m, topo_m], [gk, queixo_k, topo_k]; print('[cb20] alturas dela', np.round(zs_m, 3), 'dele', np.round(zs_k, 3))
Y = np.concatenate([Xh, V(list(rosto_m.values()))]); nh = len(Xh); Z = np.interp(Y[:, 2], zs_m, zs_k); Z[Y[:, 2] < gz] = Y[Y[:, 2] < gz][:, 2] + gk - gz; esc = (topo_k - queixo_k) / (topo_m - queixo_m)
cx = lambda z_, zs, a, b: np.interp(z_, zs, [a, (a + b) / 2, b]); ym, yk = cx(Y[:, 2], zs_m, gm[:, 1].mean(), Xh[Xh[:, 2] > queixo_m + .08][:, 1].mean()), cx(Z, zs_k, X[anel][:, 1].mean(), Xk[(Xk[:, 2] > queixo_k + .08)][:, 1].mean()); Y1 = np.stack([Y[:, 0] * esc, (Y[:, 1] - ym) * esc + yk, Z], 1)
# a casca dele, sem orelhas, nariz nem os degraus da raspagem: só a parte larga e mansa da diferença passa para cá
E = arestas(Fh); orelha = (np.abs(Xh[:, 0]) > .43 * .198) & (Xh[:, 2] > queixo_m + .02) & (Xh[:, 2] < queixo_m + .14); D = np.zeros((nh, 3)); ok = np.zeros(nh); Nk_f = unit(np.cross(Xk[Fk[:, 1]] - Xk[Fk[:, 0]], Xk[Fk[:, 2]] - Xk[Fk[:, 0]])); N1 = unit(normais(Y1[:nh], Fh))
for i in np.nonzero(~orelha)[0].tolist():
    p, eixo = Y1[i], V([0, yk[i], Y1[i, 2]]); d = p - eixo; r = np.linalg.norm(d)
    if r < .02: continue
    h = bk.ray_cast(Vector(eixo + d / r * .20), Vector(-d / r)); 
    if h[0] is None: continue
    q = V(h[0]); nariz = abs(q[0]) < .028 and q[1] < yk[i] - .06 and queixo_k + .025 < q[2] < queixo_k + .115; vira = Nk_f[h[2]] @ (d / r)
    if nariz or np.linalg.norm(q - p) > .035 or vira < .5 or np.hypot((abs(q[0]) - .085) / .03, (q[2] - queixo_k - .075) / .05) < 1: continue
    D[i] = q - p; ok[i] = max(0, vira - .3)
P = ok[:, None]
for _ in range(260): D = (D * P + 2 * media(E, D * P, nh)) / np.maximum(P + 2 * media(E, P, nh), 1e-9); P = (P + 2 * media(E, P, nh)) / 3
ke = perto(Xh); D = (D + D[V([ke.find((-p[0], p[1], p[2]))[1] for p in Xh.tolist()])] * [-1, 1, 1]) / 2                 # os dois lados iguais
H = Y1[:nh] + D * .85; pd = perto(X0h); vz = V([pd.find(p)[1] for p in Y[nh:].tolist()]); JF = Y1[nh:] + D[vz] * .85
# ---- costura: a volta de baixo da cabeça dá lugar ao anel do corpo dele
tira = np.zeros(nh, bool); tira[gola] = True; Fa = Fh[~tira[Fh].any(1)]; cima = min(voltas(Fa), key=lambda b: H[b, 2].mean()); 
lig = np.zeros(nh); lig[cima] = 1; aa = V(anel); c0 = X[aa].mean(0); ang = lambda P_, c_: np.arctan2(P_[:, 0] - c_[0], -(P_[:, 1] - c_[1])); o = np.argsort(ang(X[aa], c0)); av = ang(X[aa], c0)[o]
def no_anel(P_, c_): t = ang(P_, c_); return np.stack([np.interp(t, av, X[aa][o][:, j], period=2 * np.pi) for j in range(3)], 1)
c1 = H[cima].mean(0); alvo = no_anel(H[cima], c1); passo = np.linalg.norm(Xh[cima] - Xh[gola][V([perto(Xh[gola]).find(p)[1] for p in Xh[cima].tolist()])], axis=1).mean(); baixo_ = np.zeros((nh, 3)); baixo_[cima] = alvo + n_ * passo - H[cima]; peso = lig[:, None].copy(); Q = baixo_.copy(); fixo = V(cima)
for _ in range(400): Q = media(E, Q, nh); Q[fixo] = baixo_[fixo]
cai = 1 - ss(.0, .055, H[:, 2] - z0 - inc * H[:, 1])
H = H + Q * np.maximum(cai, lig)[:, None]
for _ in range(10): s_ = media(E, H, nh); s_[tira] = H[tira]; q = (cai * (1 - lig) * ~tira)[:, None]; H = H + .5 * q * (s_ - H)
# junta tudo numa pele só: corpo, cabeça sem o anel dela, tiras da costura
usa = np.nonzero(~tira)[0]; no = np.full(nh, -1); no[usa] = np.arange(len(usa)) + len(X); T = costura(cima[::-1], anel, H, X); Fs = V([[no[i] if q == 'a' else i for q, i in t[::-1]] for t in T]); XX = np.vstack([X, H[usa]]); FF = np.vstack([F, no[Fa], Fs])
print('[cb20] costura: %d triângulos' % len(Fs))
assert len(voltas(FF)) == len(voltas(F)) - 1, 'a costura deixou buraco'
# o pescoço dos dois se funde: a pele em volta da emenda, dos dois lados, se acomoda numa curva só
EE = arestas(FF); alt = XX[:, 2] - z0 - inc * XX[:, 1]; perto_c = np.hypot(XX[:, 0], XX[:, 1] - c0[1]) < .105; faixa = ss(-.024, -.006, alt) * (1 - ss(.020, .048, alt)) * perto_c; antes = XX.copy()
v_, e_ = na_faixa(EE, faixa > 0); y_ = XX[v_]
for _ in range(140): y_ = y_ + .5 * faixa[v_, None] * (media(e_, y_, len(v_)) - y_)
XX[v_] = y_
print('[cb20] pescoço acomodado: até %.1f mm no corpo' % (1000 * np.linalg.norm(XX - antes, axis=1)[:len(X)].max())); X = XX[:len(X)]
# o calção que era esculpido no corpo dele (barras na coxa e na cintura, dobras) vira pele lisa: a roupa de baixo agora é peça à parte
mao = np.zeros(len(XX), bool); mao[:len(X)] = sum(W[:, j] for j, q in enumerate(g) if any(t in q for t in ('Arm', 'Hand', 'Elbow', 'Encaixe'))) > .3
faixa = ss(.615, .655, XX[:, 2]) * (1 - ss(.990, 1.030, XX[:, 2])) * ~mao; antes = XX.copy(); v_, e_ = na_faixa(EE, faixa > 0); y_ = XX[v_]
for _ in range(160):                                                                      # Taubin: some a ruga, fica o volume
    y_ = y_ + .5 * faixa[v_, None] * (media(e_, y_, len(v_)) - y_); y_ = y_ - .505 * faixa[v_, None] * (media(e_, y_, len(v_)) - y_)
for _ in range(60): y_ = y_ + .5 * faixa[v_, None] * (media(e_, y_, len(v_)) - y_)
XX[v_] = y_; mexido = np.linalg.norm(XX - antes, axis=1); print('[cb20] calção esculpido alisado: até %.1f mm' % (1000 * mexido.max())); X = XX[:len(X)]
# ------------------------------------------------------------------------------------------------ pesos
G = list(dict.fromkeys(g + [q for q in Gh if not q.startswith('Cabelo')])); mus = {m_['osso'] for m_ in ossos}; face = [q for q in Gh if q.startswith('Face')]
def em(W_, de, para): o_ = np.zeros((len(W_), len(para))); o_[:, [para.index(q) for q in de]] = W_; return o_
W1 = em(W, g, G); velho = [G.index(q) for q in G if q in g and (q.startswith('Cabelo') or any(t in q for t in ('Jaw', 'Brow', 'MouthCorner')))]; W1[:, G.index('Head')] += W1[:, velho].sum(1); W1[:, velho] = 0
W2 = em(Wh[:, [i for i, q in enumerate(Gh) if not q.startswith('Cabelo')]], [q for q in Gh if not q.startswith('Cabelo')], G)
for q in mus:                                                                             # o músculo dela volta ao pai: os dele são repartidos adiante, no corpo inteiro
    if q in G: pai = next(m_['pai'] for m_ in ossos if m_['osso'] == q); W2[:, G.index(pai)] += W2[:, G.index(q)]; W2[:, G.index(q)] = 0
WW = np.vstack([W1, W2[usa]]); alt = XX[:, 2] - z0 - inc * XX[:, 1]; mole = np.exp(-(alt / .018) ** 2) * (np.abs(alt) < .05) * (np.hypot(XX[:, 0], XX[:, 1] - c0[1]) < .13); nucleo = [j for j, q in enumerate(G) if not q.startswith('Face') and WW[:, j].any()]
v_, e_ = na_faixa(EE, mole > 0); nucleo = [j for j in nucleo if WW[v_, j].any()]; y_ = WW[np.ix_(v_, nucleo)]
for _ in range(30): y_ += .5 * mole[v_, None] * (media(e_, y_, len(v_)) - y_)          # de um pescoço ao outro sem degrau
WW[np.ix_(v_, nucleo)] = y_; WW = quatro(WW)
# ------------------------------------------------------------------------------------------------ os 82 músculos, nos lugares equivalentes
LADO, MEIO, GANHO = tabelas(); fora, ci = V([1., 0, 0]), V([0, 0, 1.]); pele_m = perto(Xm[iv]); pele_h = perto(X0h); final = np.full(nh, -1); final[usa] = no[usa]; soK = perto(XX); lista = {m_['osso']: m_ for m_ in ossos}; MUS = []
def lugar(p):
    a, i, d = pele_m.find(p.tolist()); b, j, e = pele_h.find(p.tolist())
    q = Xk[ik[i]] + (p - V(a)) if d <= e else H[j] + (p - V(b)); return V(soK.find(q.tolist())[0])
def musculo(nome, eixo, olha, ra, rc, mov, l, lado):
    olha = unit(V(olha, float) * [l, 1, 1]); velho_ = lista[lado + nome]; p = lugar(V(velho_['lugar']))
    if isinstance(eixo, tuple): a, b = [Jk[q if q in Jk else lado + q] for q in eixo]; ax = unit(b - a); fo = unit(olha - ax * (olha @ ax))
    else: ax, fo = ci, olha
    ra, rc = ra * 1.05, rc * 1.12                                                          # ele é mais largo que ela
    q = XX - p; na = q @ ax; d = np.sqrt((na / ra) ** 2 + ((q - np.outer(na, ax)) ** 2).sum(1) / rc ** 2); w = np.where(d < 1, (1 - d * d) ** 2, 0); dono = velho_['pai']; assert dono in G, dono; forca = min(2., 1 / max((w * WW[:, G.index(dono)]).max(), .01))
    vs = {s: forca * GANHO.get(nome, 1) * 1.1 * (fo * o_ + ax * ao + fora * l * la + ci * al) for s, (o_, ao, la, al) in mov.items()}
    MUS.append(dict(osso=lado + nome, pai=dono, lado={1: 'E', -1: 'D', 0: ''}[l if lado else 0], lugar=p.round(5).tolist(), eixo=ax.round(5).tolist(), raios=[ra, rc], move={s: (v / 1000).round(5).tolist() for s, v in vs.items()}, forca=round(forca, 2)))
for nome, eixo, t, olha, ra, rc, mov in LADO:
    for lado, l in (('Left', 1), ('Right', -1)): musculo(nome, eixo, olha, ra, rc, mov, l, lado)
for nome, eixo, olha, ra, rc, mov in MEIO: musculo(nome, eixo, olha, ra, rc, mov, 1, '')
G0 = [q for q in G if q not in mus]; W3, G3, parte, perdeu = an_ossos.reparte(XX, FF, WW[:, [G.index(q) for q in G0]], G0, MUS, .05); W3 = quatro(W3); assert len(MUS) == len(ossos); print('[cb20] %d músculos, %.0f%% do peso pedido, %d pontos sem vaga; mais fracos: %s' % (len(MUS), 100 * parte, perdeu, sorted((round(float((W3[:, G3.index(m_['osso'])]).max()), 2), m_['osso']) for m_ in MUS)[:4]))
# ------------------------------------------------------------------------------------------------ esqueleto
bpy.context.view_layer.objects.active = arm; arm.hide_set(False); arm.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); [arm.data.edit_bones.remove(b) for b in list(arm.data.edit_bones) if b.name.startswith('Cabelo')]; bpy.ops.object.mode_set(mode='OBJECT')
an_ossos.cria(arm, [(m_['osso'], m_['pai'], m_['lugar']) for m_ in MUS] + [(q, 'Head', p.tolist()) for q, p in zip(rosto_m, JF)])
# os ossos simples do rosto (queixo, sobrancelhas, cantos da boca) vão para o rosto novo, que não é o dele
bpy.ops.object.mode_set(mode='EDIT')
for b in arm.data.edit_bones:
    if any(t in b.name for t in ('Jaw', 'Brow', 'MouthCorner')) and not b.name.startswith('Face'):
        p = Jm[b.name]; q = p * [esc, esc, 1]; q = V([p[0] * esc, (p[1] - np.interp(p[2], zs_m, [gm[:, 1].mean(), ym[:nh][Xh[:, 2] > queixo_m].mean(), ym.max()])) * esc + np.interp(np.interp(p[2], zs_m, zs_k), zs_k, [X[anel][:, 1].mean(), yk[:nh][Xh[:, 2] > queixo_m].mean(), yk.max()]), np.interp(p[2], zs_m, zs_k)]); d = Vector(q) - b.head; h_, t_, r_ = b.head + d, b.tail + d, b.roll; b.use_connect = False; b.head, b.tail = h_, t_; b.roll = r_
bpy.ops.object.mode_set(mode='OBJECT'); arm.name = arm.data.name = 'Homem'
falta = sorted(set(q.name for q in arm.data.bones) ^ set(Jm)); assert not falta, falta
# ------------------------------------------------------------------------------------------------ malhas
NN = unit(normais(XX, FF)); longe = (alt < -.034) & (mexido < 1e-6); pk = perto(Xk); fica = np.nonzero(longe[:len(X)])[0]; NN[fica] = Nk[[pk.find(p)[1] for p in X[fica].tolist()]]
nB = len(X); a_ = V(anel); Fcab = FF[len(F):]; usaC = np.unique(Fcab); nc = np.full(len(XX), -1); nc[usaC] = np.arange(len(usaC)); veio = np.full(len(XX), -1); veio[no[usa]] = usa
uvC = np.zeros((len(XX), 2)); uvC[no[usa]] = uvh[usa]; 
t = ang(X[a_], c0); tg = ang(Xh[gola], Xh[gola].mean(0)); og = np.argsort(tg); uvC[a_] = np.stack([np.interp(t, tg[og], uvh[gola][og][:, j]) for j in (0, 1)], 1)
zC = np.full(len(XX), (ZN.index('pescoco_baixo') + .5) / 256); zC[no[usa]] = zonah[usa]; lvC = Fcab.ravel()
for o_ in list(O):
    if o_ is not arm: bpy.data.objects.remove(o_)
malha('Homem_Corpo', X, F, UVc, ['corpo', 'maos'], mi, NN[:nB], W3[:nB], G3, arm, cor)
malha('Homem_Cabeca', XX[usaC], nc[Fcab], dict(UVMap=uvC[lvC], UV2=np.stack([zC[lvC], np.full(len(lvC), .5)], 1)), ['cabeca'], np.zeros(len(Fcab), int), NN[usaC], W3[usaC], G3, arm)
json.dump(dict(musculos=MUS, olhos={q: JF[i].round(5).tolist() for i, q in enumerate(rosto_m) if q.endswith('Eye')}, escala=float(esc)), open(OUT + '/homem.json', 'w', encoding='utf-8'), indent=0)
print('[cb20] homem: corpo %d triângulos, cabeça %d, %d ossos, altura %.3f, cabeça %.2f da dela' % (len(F), len(Fcab), len(arm.data.bones), XX[:, 2].max(), esc)); bpy.ops.wm.save_as_mainfile(filepath=OUT + '/homem.blend', compress=True)
