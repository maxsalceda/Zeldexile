"""Jorge à noite: o mesmo homem sem armadura, de camisa de linho folgada com as mangas arregaçadas, calça simples e descalço; e a couraça dele num suporte de madeira.

Como rodar (sem Unity, uns 5 minutos):
  MOR_SAIDA=<base> blender -b --python Tools/Moradores/mor_corpo.py -- jorge          monta jorge.blend, jorge_cor.png e jorge_rig.json na pasta <base>
  blender -b --python Tools/Moradores/noite/jorge_noite.py -- <base> <saida>          grava jorge_noite.fbx, jorge_noite_cor.png, jorge_noite.blend e jorge_noite_medidas.json em <saida>
  blender -b --python Tools/Moradores/noite/jorge_noite_prova.py -- <base> <saida> <fotos> [tudo|empe,beira,...] [corpo|perto|olha|olha1|olha2|couraca|lod1|lod2]   poses em cel shading e em barro
  python Tools/Moradores/noite/jorge_noite_prova.py junta <fotos>                     junta os quadros em folhas .jpg
Opções: o caimento vem de jorge_panos.npz, ao lado deste arquivo; SIMULA=1 refaz a simulação do pano e grava <saida>/panos.npz (não sai igual duas vezes: olhe tudo de novo e, se ficar melhor, troque o arquivo); REUSA=2 parte de <saida>/meio.pkl e só refaz UV, pintura, malhas e exportação; PARA=pesos grava <saida>/fino.pkl (malha fina com pesos, para olhar as pregas) e para.

O que sai igual ao Jorge de dia: esqueleto (nomes, repouso, hierarquia), cabeça acima do meio do pescoço com cabelo, barba, UV rosto e boca, formas de rosto na mesma ordem, metade direita da textura
(a face, com o alfa de pálpebra e cílio) texel por texel. O que é novo: do pescoço para baixo, o corpo do herói Kaya levado osso a osso ao esqueleto do Jorge (jorge_corpo.py), uma pele só até
os pés, com as mãos nas juntas zx_dedo e zx_polegar dele; camisa e calça por simulação de pano (jorge_panos.py), com as pregas esculpidas e os pesos da barra calculados para ela pousar no colo e não descer com a perna no passo: na frente, zx_joelho dos dois lados, UpLeg e a corrente zx_saia00; a calça cede onde furaria a camisa sentado (jorge_caimento.py). As costuras (cavas, ombros, lados) são arestas da malha, e por isso seguem inteiras nas versões de longe. Tudo isso, conferidas nas poses de jorge_pose.py; UV, pintura, avessos, versões de longe e couraça em jorge_fecha.py; metade esquerda da textura.
Unidades: metros; frente = -Y, esquerda da pessoa = +X."""
import json, os, pickle, sys, time
import bpy
import numpy as np
AQUI = os.path.dirname(os.path.abspath(__file__)); RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..', '..')); sys.path.insert(0, AQUI)
import jorge_corpo as C, jorge_panos as R, jorge_malha as M, jorge_pose as JP, jorge_caimento as K
from jorge_corpo import suave, uni, vizinhos, alisa
BASE, SAIDA = [os.path.abspath(a) for a in sys.argv[sys.argv.index('--') + 1:][:2]]; NOME = 'jorge_noite'; KAYA = os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned')
ZC = 1.622        # altura do corte do pescoço, no meio dele, escondido debaixo da barba
FOLGA = .010      # entre o corte da cabeça e o do corpo: a faixa que costura os dois
ALVO = dict(rosto=13700, cabelo=9700, pescoco=640, braco=2000, pe=1300, camisa=5920, calca=3640)
T0 = time.time(); os.makedirs(SAIDA, exist_ok=True)
def diz(*a): print('[noite]', '%5.0fs' % (time.time() - T0), *a, flush=True)
def le_img(c): i = bpy.data.images.load(c); i.alpha_mode = 'CHANNEL_PACKED'; i.colorspace_settings.name = 'Non-Color'; W, H = i.size; p = np.zeros(W * H * 4, np.float32); i.pixels.foreach_get(p); return p.reshape(H, W, 4)
def bilinear(img, uv):
    H, W = img.shape[:2]; x, y = uv[:, 0] * W - .5, uv[:, 1] * H - .5; i, j = np.floor(x).astype(int), np.floor(y).astype(int); f, g = (x - i)[:, None], (y - j)[:, None]; q = lambda a, b: img[np.clip(b, 0, H - 1), np.clip(a, 0, W - 1)]
    return (q(i, j) * (1 - f) + q(i + 1, j) * f) * (1 - g) + (q(i, j + 1) * (1 - f) + q(i + 1, j + 1) * f) * g


if os.environ.get('REUSA') == '2':
    import jorge_fecha
    bpy.ops.wm.open_mainfile(filepath=os.path.join(BASE, 'jorge.blend')); JP.liga(bpy.data.objects['mor'], json.load(open(os.path.join(BASE, 'jorge_rig.json')))); jorge_fecha.fecha(BASE, SAIDA, NOME, KAYA, diz); sys.exit()


# ================================================================================================ 1. o que já existe
def pega_malha(o):
    me = o.data; n = len(me.vertices); K = me.shape_keys.key_blocks if me.shape_keys else None; P = np.zeros(n * 3); (K['base'].data if K else me.vertices).foreach_get('co', P); F = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', F); W = np.zeros((n, len(o.vertex_groups)))
    for v in me.vertices:
        for g in v.groups: W[v.index, g.group] = g.weight
    U = []
    for u in me.uv_layers: a = np.zeros(len(F) * 2); u.data.foreach_get('uv', a); U.append(a.reshape(-1, 3, 2))
    me.calc_normals_split(); N = np.zeros(len(F) * 3); me.loops.foreach_get('normal', N); D = np.zeros((n, 0, 3))
    if K:
        D = []
        for k in K: a = np.zeros(n * 3); k.data.foreach_get('co', a); D.append(a.reshape(-1, 3) - P.reshape(-1, 3))
        D = np.stack(D, 1)
    return dict(P=P.reshape(-1, 3), F=F.reshape(-1, 3), W=W, U=U, N=N.reshape(-1, 3, 3), D=D, G=[g.name for g in o.vertex_groups], K=[k.name for k in K] if K else [])


bpy.ops.wm.open_mainfile(filepath=os.path.join(BASE, 'jorge.blend')); JO = {s: pega_malha(bpy.data.objects['jorge' + s]) for s in ('', '_lod1', '_lod2')}; ro = bpy.data.objects['mor']; BJ = {b.name: np.array([*b.head_local, *b.tail_local]) for b in ro.data.bones}; NJ = JO['']['G']
rig = json.load(open(os.path.join(BASE, 'jorge_rig.json'))); ex = lambda v: np.array((-v[0], -v[2], v[1])); FJ = {m['lado']: dict(frente=ex(m['frente']), palma=ex(m['palma']), lado=ex(m['polegarPara'])) for m in rig['maos']}; VELHA = le_img(os.path.join(BASE, 'jorge_cor.png')); TH, TW = VELHA.shape[:2]
MATERIAL = JO and [m.name for m in bpy.data.objects['jorge'].data.materials]
antes = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(KAYA, 'kaya.fbx')); ko = next(o for o in bpy.data.objects if o not in antes and o.name.startswith('Kaya_Corpo')); ka = ko.parent if ko.parent and ko.parent.type == 'ARMATURE' else next(o for o in bpy.data.objects if o not in antes and o.type == 'ARMATURE'); BK = {b.name: np.array([*(ka.matrix_world @ b.head_local), *(ka.matrix_world @ b.tail_local)]) for b in ka.data.bones}
me = ko.data; n = len(me.vertices); P = np.zeros(n * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3) @ np.array(ko.matrix_world.to_3x3()).T + np.array(ko.matrix_world.translation); F = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', F); uv = np.zeros(len(F) * 2); me.uv_layers[0].data.foreach_get('uv', uv); mi = np.zeros(len(me.polygons), int); me.polygons.foreach_get('material_index', mi); G = [g.name for g in ko.vertex_groups]; W = np.zeros((n, len(G)), np.float32)
for v in me.vertices:
    for g in v.groups: W[v.index, g.group] = g.weight
KY = dict(P=P, F=F.reshape(-1, 3), W=W, G=G, uv=uv.reshape(-1, 3, 2), mi=mi, mats=[m.name for m in me.materials]); [bpy.data.objects.remove(o) for o in list(bpy.data.objects) if o not in antes]; TK = {k: le_img(os.path.join(KAYA, 'kaya_%s_cor.png' % k))[..., :3] for k in ('corpo', 'maos')}
for o in list(bpy.data.objects):
    if o.type == 'MESH': bpy.data.objects.remove(o)
diz('lido', len(JO['']['F']), 'faces do Jorge,', n, 'pontos do Kaya')


# ================================================================================================ 2. a cabeça dele, cortada no pescoço
def corta_cantos(m, s):
    """Corta a malha em s > 0 levando pesos, formas, UV e normais."""
    P, F, W, D, U, N = m['P'], m['F'], m['W'], m['D'], m['U'], m['N']; d = s > 0; k = d[F].sum(1); novo = {}; Vn = []; n = len(P); L = [(F[k == 3], [u[k == 3] for u in U], N[k == 3])]; nf, nu, nn = [], [[] for _ in U], []
    for i in np.where((k == 1) | (k == 2))[0]:
        f = F[i]; q = d[f]; j = int(np.argmax(q)) if q.sum() == 1 else int(np.argmin(q)); o = [j, (j + 1) % 3, (j + 2) % 3]; pts = []
        def meio(x, y):
            a, b = f[x], f[y]; c = (min(a, b), max(a, b)); t = s[c[0]] / (s[c[0]] - s[c[1]])
            if c not in novo: novo[c] = n + len(novo); Vn.append((c, t))
            t = t if a == c[0] else 1 - t; return novo[c], [u[i, x] * (1 - t) + u[i, y] * t for u in U], uni(N[i, x] * (1 - t) + N[i, y] * t)
        canto = lambda x: (f[x], [u[i, x] for u in U], N[i, x]); A, B, Cc = o; ab, ac = meio(A, B), meio(A, Cc)
        for t in ([(canto(A), ab, ac)] if q.sum() == 1 else [(ab, canto(B), canto(Cc)), (ab, canto(Cc), ac)]):
            nf.append([x[0] for x in t]); [nu[g].append([x[1][g] for x in t]) for g in range(len(U))]; nn.append([x[2] for x in t])
    a = np.array([c for c, _ in Vn]); t = np.array([t for _, t in Vn]); mix = lambda X: np.concatenate([X, X[a[:, 0]] * (1 - t).reshape((-1,) + (1,) * (X.ndim - 1)) + X[a[:, 1]] * t.reshape((-1,) + (1,) * (X.ndim - 1))])
    F = np.concatenate([L[0][0], np.array(nf)]); return dict(m, P=mix(P), F=F, W=mix(W), D=mix(D), U=[np.concatenate([x, np.array(y)]) for x, y in zip(L[0][1], nu)], N=np.concatenate([L[0][2], np.array(nn)]))


def pedaco(F, n):
    r = np.arange(n); a, b = vizinhos(F, n).T
    while True:
        m = r.copy(); np.minimum.at(m, a, r[b]); np.minimum.at(m, b, r[a]); m = m[m]
        if (m == r).all(): return r[F[:, 0]]
        r = m


def so(m, k):
    F, u, P, W, D = M.compacta(m['F'][k], m['P'], m['W'], m['D']); return dict(m, F=F, P=P, W=W, D=D, U=[x[k] for x in m['U']], N=m['N'][k])


def cabeca(m):
    m = corta_cantos(m, m['P'][:, 2] - ZC); c = pedaco(m['F'], len(m['P'])); z = m['P'][m['F']][:, :, 2].max(1); fica = np.zeros(len(c), bool)
    for k in np.unique(c): fica |= (c == k) & (z[c == k].max() > 1.70)
    return so(m, fica)


CB = {s: cabeca(JO[s]) for s in JO}; H = CB['']
# menos triângulos onde nada se mexe nem se desenha; o cabelo quase não perde: são os cachos que fazem o contorno da cabeça
def cabelo_de(q): u = q['U'][0].mean(1); c = VELHA[np.clip((u[:, 1] * TH).astype(int), 0, TH - 1), np.clip((u[:, 0] * TW).astype(int), 0, TW - 1), :3]; return (c.max(1) < .32) & ~(np.abs(q['U'][1][..., 1]) < 5).all(1) & (q['U'][2][:, 0, 0] < .3)
c = pedaco(H['F'], len(H['P'])); grande = np.bincount(c).argmax(); L = []; fio = cabelo_de(H); soltos = int((c != grande).sum()); folga = ALVO['cabelo'] / fio.sum()
def presos(q):
    n = len(q['P']); preso = np.zeros(n, bool); vi = q['F'].ravel(); r1 = q['U'][1].reshape(-1, 2); perto = np.abs(r1[:, 1]) < 5; olho = perto & (np.abs(np.abs(r1[:, 0]) - .364) < .27) & (np.abs(r1[:, 1]) < .15); boca = q['U'][2].reshape(-1, 2)[:, 0] > .3; preso[vi[olho | boca]] = True
    if boca.any(): b = q['P'][np.unique(vi[boca])]; preso |= (np.abs(q['P'][:, 0]) < np.abs(b[:, 0]).max() + .008) & (q['P'][:, 2] > b[:, 2].min() - .007) & (q['P'][:, 2] < b[:, 2].max() + .008) & (q['P'][:, 1] < b[:, 1].max())
    mex = np.abs(q['D']).max((1, 2)); return preso, 1 + 6 * suave(0, .002, mex) + 8 * np.bincount(vi, perto, n) / np.maximum(np.bincount(vi, minlength=n), 1)
def poda(q, alvo, so_cabelo):
    preso, ct = presos(q); h = cabelo_de(q); m = np.zeros(len(preso), bool); m[np.unique(q['F'][~h if so_cabelo else h])] = True; F, U, _ = M.enxuga(q['P'], q['F'], q['U'] + [q['N']], alvo, preso | m, q['D'].reshape(len(preso), -1), ct); q = dict(q, F=F, U=U[:3], N=U[3]); return so(q, np.ones(len(F), bool))
for quem in (c == grande, c != grande):
    q = so(H, quem); a = len(q['F']); h = cabelo_de(q); q = poda(q, int((~h).sum() - ((c == grande) & ~fio).sum() + ALVO['rosto'] + h.sum()) if quem[c == grande].all() else a, False); h = cabelo_de(q); q = poda(q, len(q['F']) - int(h.sum() * (1 - folga)), True); L.append(q); diz('cabeça', a, '->', len(q['F']), 'cabelo', int(cabelo_de(q).sum()))
k = len(L[0]['P']); H = dict(L[0], P=np.concatenate([x['P'] for x in L]), F=np.concatenate([L[0]['F'], L[1]['F'] + k]), W=np.concatenate([x['W'] for x in L]), D=np.concatenate([x['D'] for x in L]), N=np.concatenate([x['N'] for x in L]), U=[np.concatenate([a, b]) for a, b in zip(L[0]['U'], L[1]['U'])])
# a nuca, de um lado e do outro, entra um pouco para caber dentro da gola
def nuca(X, peso): r = np.hypot(X[:, 0] / .094, (X[:, 1] - .012) / .084); k = (np.where(r > .72, (.72 + (r - .72) * .15) / np.maximum(r, 1e-6), 1) - 1) * peso * suave(-.03, .02, X[:, 1]); X[:, :2] = (X[:, :2] - (0, .012)) * (1 + k)[:, None] + (0, .012)
nuca(H['P'], suave(1.668, 1.632, H['P'][:, 2]) * (np.abs(H['P'][:, 0]) < .12)); [nuca(CB[s_]['P'], suave(1.668, 1.632, CB[s_]['P'][:, 2]) * (np.abs(CB[s_]['P'][:, 0]) < .12)) for s_ in ('_lod1', '_lod2')]
def anel_de(m): L = [l for l in M.laco(m['F']) if np.abs(m['P'][l, 2] - ZC).max() < 2e-4]; return max(L, key=len)
AN = anel_de(H); CE = H['P'][AN].mean(0); ANG = lambda P: np.arctan2(P[:, 0] - CE[0], -(P[:, 1] - CE[1]))
diz('anel do pescoço', len(AN), CE.round(3))


# ================================================================================================ 3. o corpo
Q, E = C.leva(KY, BK, BJ, FJ); Wd = C.pesos(KY, NJ); F = KY['F']
# o pescoço novo encontra o dele: mesma volta na altura do corte, e daí para baixo cada vez menos
def volta(P, z):
    s = P[:, 2] - z; e = vizinhos(F, len(P)); a, b = e[(s[e[:, 0]] > 0) != (s[e[:, 1]] > 0)].T; t = s[a] / (s[a] - s[b]); X = P[a] * (1 - t)[:, None] + P[b] * t[:, None]; return X[np.hypot(X[:, 0], X[:, 1]) < .12]
def raios(X): a = np.arctan2(X[:, 0] - CE[0], -(X[:, 1] - CE[1])); r = np.hypot(X[:, 0] - CE[0], X[:, 1] - CE[1]); g = np.linspace(-np.pi, np.pi, 73); d = np.abs((a[:, None] - g + np.pi) % (2 * np.pi) - np.pi); w = np.exp(-(d / .10) ** 2) + 1e-12; return g, (w * r[:, None]).sum(0) / w.sum(0)
g, rh = raios(H['P'][AN]); pesc = suave(1.535, ZC - .012, Q[:, 2]) * (np.hypot(Q[:, 0], Q[:, 1] - .02) < .20) * suave(.16, .11, np.abs(Q[:, 0]))
_, rb = raios(volta(Q, ZC)); a = ANG(Q); r = np.maximum(np.hypot(Q[:, 0] - CE[0], Q[:, 1] - CE[1]), 1e-4); k = np.interp(a, g, rh) - np.interp(a, g, rb); Q[:, :2] += (Q[:, :2] - CE[:2]) / r[:, None] * (k * pesc)[:, None]; diz('pescoço: o novo mudou até', round(float(np.abs(rh - rb).max() * 1000), 1), 'mm')
nk = NJ.index('neck'); s_ = suave(1.575, ZC - .012, Q[:, 2]) * (np.abs(Q[:, 0]) < .13); Wd = Wd * (1 - s_)[:, None]; Wd[:, nk] += s_; Wd /= Wd.sum(1, keepdims=True)
# o deltoide um pouco menor: por baixo da camisa ele já ganha a espessura do pano, e com o braço caído o contorno ficava quadrado como o de uma ombreira
k = suave(.165, .235, np.abs(Q[:, 0])) * suave(1.24, 1.38, Q[:, 2]) * suave(.36, .24, np.abs(Q[:, 0])); Q -= R.normais(Q, F) * (alisa(k[:, None], E, len(Q), 6) * .011)
Nd = R.normais(Q, F); bw = lambda t: KY['W'][:, [i for i, g_ in enumerate(KY['G']) if g_.startswith(t) and any(x in g_ for x in ('Arm', 'Hand', 'Elbow', 'Wrist'))]].sum(1); ARM = np.where(bw('Left') > .5, 1, np.where(bw('Right') > .5, -1, 0)); AN_ = {sg: C.anatomia(BJ, l) for l, s, sg in C.ING}; J = {sg: v[:2] for sg, v in AN_.items()}
# o cotovelo: do braço para a meia-junta e dela para o antebraço, em curva larga por fora; com os pesos do molde a ponta se partia em dois bicos acima de 100 graus
for (l, s, sg) in C.ING:
    a, b, c = AN_[sg][:3]; d = uni(uni(b - a) + uni(c - b)); u = (Q - b) @ d; r = Q - b - u[:, None] * d; fora = uni(uni(b - a) - uni(c - b) + np.array((0, .15, 0))); R_ = .040 + .022 * suave(-.02, .035, r @ fora); X = np.zeros_like(Wd); X[:, NJ.index('zx_braco2_' + s)] = suave(0, -1, u / R_); X[:, NJ.index('zx_ante0_' + s)] = suave(0, 1, u / R_); X[:, NJ.index('zx_cotovelo_' + s)] = 1 - X.sum(1)
    k = (suave(.085, .050, np.abs(u)) * (ARM == sg) * (np.linalg.norm(r, axis=1) < .10))[:, None]; Wd = Wd * (1 - k) + X * k
denso = M.Sup(Q, F, N=Nd, W=Wd, arm=ARM * 1.); diz('corpo', Q.min(0).round(3), Q.max(0).round(3))

# ================================================================================================ 4. as roupas
colP, colF, _ = R.corta(Q, F, 1.69 - Q[:, 2]); colP, colF = R.simplifica(colP, colF, 30000); colP, colF = R.tampa(colP, colF); arq = os.path.join(AQUI, 'jorge_panos.npz')
if not os.environ.get('SIMULA'): z = np.load(arq); PN = {k: z[k] for k in z.files}        # o caimento já olhado e aprovado: a simulação do Blender não sai igual duas vezes
else: arq = os.path.join(SAIDA, 'panos.npz'); r = R.veste((colP, colF), ARM[R.perto(colP, Q)], J, {sg: v[3:] for sg, v in AN_.items()}); PN = dict(cv=r['calca'][0], ct=r['calca'][1], cb=r['calca_base'], sv=r['camisa'][0], st=r['camisa'][1], sb=r['camisa_base'], manga=r['manga']); np.savez(arq, **PN)
diz('roupas', len(PN['ct']), len(PN['st']), 'beiradas', [len(l) for l in M.laco(PN['ct'])], [len(l) for l in M.laco(PN['st'])])

PEC = []        # as peças: P, F, N (por vértice), W, tipo de pintura, uvv (UV já aberta, em metros) ou grupo (por face: cada grupo vira uma ilha), dens (texels por metro, relativo)
def poe(nome, P, F, N, W, tipo, dens=1., uvv=None, grupo=None, esmartes=False, **k): PEC.append(dict(nome=nome, P=np.asarray(P, float), F=np.asarray(F, int), N=np.asarray(N, float), W=M.quatro(np.asarray(W, float)), tipo=tipo, dens=dens, uvv=uvv, grupo=grupo, esmartes=esmartes, **k)); return PEC[-1]


# ================================================================================================ 5. pele à vista: pescoço e colo, braços, pés
def simples(P, F_, alvo):
    """Menos triângulos, com mais deles em volta do cotovelo, que dobra."""
    ct = np.ones(len(P))
    for sg in (1, -1): ct += 7 * suave(.085, .055, np.linalg.norm(P - J[sg][1], axis=1))
    if ct.max() < 2: return R.simplifica(P, F_, alvo)
    P, F_ = R.simplifica(P, F_, 12000); ct = np.ones(len(P))
    for sg in (1, -1): ct += 7 * suave(.085, .055, np.linalg.norm(P - J[sg][1], axis=1))
    P = P.copy(); F_, _, _ = M.enxuga(P, F_, [np.zeros((len(F_), 3, 2))], alvo, np.zeros(len(P), bool), None, ct, move=True); F_, _, P = M.compacta(F_, P); return P, F_
def pele(nome, campo, alvo, dens):
    denso.d['campo'] = campo; P, F_, _ = R.corta(Q, F, campo + .012); P, F_, _ = R.maior(P, F_); P, F_ = simples(P, F_, alvo); i, b, _ = denso.acha(P); P, F_, _ = R.corta(P, F_, denso.pega('campo', i, b)); P, F_, _ = R.maior(P, F_); i, b, _ = denso.acha(P); return poe(nome, P, F_, uni(denso.pega('N', i, b)), denso.pega('W', i, b), 'pele', dens, esmartes=True)


x, y, z = Q.T; campo = np.minimum(np.minimum(ZC - FOLGA - z, z - (1.400 + .13 * suave(-.02, .05, y)) - np.clip(np.abs(x) - .05, 0, 1) * .5), .125 - np.abs(x)); campo = np.minimum(campo, (.93 - np.hypot(x / .094, (y - .012) / np.where(y < .012, .16, .084))) * .09 + .2 * suave(1.565, 1.590, z) + .2 * suave(1.50, 1.47, z)); PE = pele('pescoco', campo, ALVO['pescoco'], 1.5)
for sg, l in ((1, 'E'), (-1, 'D')): t = ((Q - J[sg][0]) @ (J[sg][1] - J[sg][0])) / ((J[sg][1] - J[sg][0]) @ (J[sg][1] - J[sg][0])); pele('braco' + l, np.where(ARM == sg, t - .765, -.05), ALVO['braco'], 1.3); pele('pe' + l, np.where(x * sg > 0, .345 - z, -.05), ALVO['pe'], 1.15)
# a nuca some para dentro da gola em vez de abrir para os ombros
nuca(PE['P'], 1.)
# no jogo a cabeça desce 28 mm até a gola aberta (VillagerActor.Posture, _settled): a passagem do pescoço para a cabeça leva o pescoço inteiro, ou a pele dobra num risco
def desce(X, W):
    f = suave(-.02, .03, X[:, 1]); a, b = 1.550 + .045 * f, 1.638 + .062 * f; h = np.clip((X[:, 2] - a) / (b - a), 0, 1) * (np.abs(X[:, 0]) < .115) * (np.hypot(X[:, 0], X[:, 1] - .012) < .125); j = NJ.index('Head'); falta = np.maximum(h - W[:, j], 0)
    W = W * (1 - falta / np.maximum(1 - W[:, j], 1e-6))[:, None]; W[:, j] += falta; return W / W.sum(1, keepdims=True)
PE['W'] = M.quatro(desce(PE['P'], PE['W'])); H['W'] = desce(H['P'], H['W'])
for s_ in ('_lod1', '_lod2'): CB[s_]['W'] = desce(CB[s_]['P'], CB[s_]['W'])
# a faixa entre os dois cortes do pescoço
top = [l for l in M.laco(PE['F']) if PE['P'][l, 2].min() > ZC - FOLGA - 4e-3]; top = max(top, key=len); a1, a2 = ANG(H['P'][AN]), ANG(PE['P'][top]); o1, o2 = AN[np.argsort(a1)], top[np.argsort(a2)]; a1, a2 = np.sort(a1), np.sort(a2); Nh = np.zeros_like(H['P']); [np.add.at(Nh, H['F'][:, i], H['N'][:, i]) for i in range(3)]; Nh = uni(Nh); k = np.isin(H['F'], AN); H['N'] = H['N'].copy(); H['N'][k] = Nh[H['F'][k]]        # na emenda, uma normal só
# o queixo faz quina logo acima do corte: a luz do pescoço vem de uma média larga das normais dos dois lados, e a emenda some
hv = np.unique(H['F']); hv = hv[(H['P'][hv, 2] > ZC - .001) & (H['P'][hv, 2] < 1.70) & (np.hypot(H['P'][hv, 0], H['P'][hv, 1] - .012) < .13)]; dv = (Q[:, 2] < ZC - .002) & (Q[:, 2] > 1.44) & (np.abs(Q[:, 0]) < .14); XF = np.concatenate([H['P'][hv], Q[dv]]); NF = np.concatenate([Nh[hv], Nd[dv]]); dF = np.array([np.sort(np.linalg.norm(XF - p, axis=1))[:7].mean() ** 2 for p in XF])
def macia(X, N, r=.011): w = np.exp(-((X[:, None] - XF[None]) ** 2).sum(2) / (2 * r * r)) * dF[None] * ((N @ NF.T) > .2) + 1e-20; return uni(w @ NF)
def banda(X): return (suave(1.45, 1.49, X[:, 2]) * suave(1.655, 1.628, X[:, 2]))[:, None]
q = H['P'][H['F']].reshape(-1, 3); n0 = H['N'].reshape(-1, 3); k = np.where((q[:, 2] < 1.655) & (np.hypot(q[:, 0], q[:, 1] - .012) < .13) & ((n0 * Nh[H['F'].ravel()]).sum(1) > .9))[0]; uk, vk = np.unique(H['F'].ravel()[k], return_inverse=True); nv = macia(H['P'][uk], Nh[uk]); w = banda(H['P'][uk]); Nh[uk] = uni(Nh[uk] * (1 - w) + nv * w); w = w[vk]; n0[k] = uni(n0[k] * (1 - w) + nv[vk] * w); H['N'] = n0.reshape(H['N'].shape)
w = banda(PE['P']); PE['N'] = uni(PE['N'] * (1 - w) + macia(PE['P'], PE['N']) * w)
i = j = 0; n1, n2 = len(o1), len(o2); ZF = []; g1, g2 = np.append(a1, a1[0] + 2 * np.pi), np.append(a2, a2[0] + 2 * np.pi)
while i < n1 or j < n2:
    if j >= n2 or i < n1 and g1[i + 1] <= g2[j + 1]: ZF.append((o1[i], -1 - o2[j % n2], o1[(i + 1) % n1])); i += 1
    else: ZF.append((o1[i % n1], -1 - o2[j], -1 - o2[(j + 1) % n2])); j += 1
nh = len(H['P']); cP = np.concatenate([H['P'][AN], PE['P'][top]]); mapa = {int(v): i for i, v in enumerate(AN)}; mapa.update({int(-1 - v): len(AN) + i for i, v in enumerate(top)}); fF = np.array([[mapa[int(v)] for v in f] for f in ZF]); q = cP[fF]; nn = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
if (nn * (q.mean(1) - CE)).sum() < 0: fF = fF[:, ::-1]
poe('faixa', cP, fF, np.concatenate([Nh[AN], PE['N'][top]]), np.concatenate([H['W'][AN], PE['W'][top]]), 'pele', 1.5, esmartes=True); diz('pele', [(p['nome'], len(p['F'])) for p in PEC])


# ================================================================================================ 6. pano: a malha fina, o que ela sabe de si, e a leve
def pesos_pano(P, F_, donos, voltas):
    """Do corpo mais perto, entre os donos possíveis de cada ponto, e alisado pelo próprio pano."""
    W = np.zeros((len(P), len(NJ)))
    for d in np.unique(donos): fc = np.where(np.isin(ARM[F], (d,)).all(1))[0]; s = M.Sup(Q, F[fc], W=Wd); k = donos == d; i, b, _ = s.acha(P[k]); W[k] = s.pega('W', i, b)
    return alisa(W, vizinhos(F_, len(P)), len(P), voltas)


cv, ct = PN['cv'], PN['ct']; sv, st = PN['sv'], PN['st']; mg = PN['manga'].max(1); sb = PN['sb']; cb = PN['cb']; CORPO = M.Sup(Q, F, N=Nd)
def acerta_gola():
    """A volta da gola sem bicos: a beirada passa a uma curva lisa e o pano em volta vai junto."""
    global sv
    l = max((q for q in M.laco(st) if sv[q, 2].min() > 1.40), key=len); an = np.hypot(sb[l, 0] / .094, (sb[l, 1] - .012) / np.where(sb[l, 1] < .012, .092, .084)) < 1.05; an &= sb[l, 2] > 1.50; g = l.copy()
    p = sv[l]; s = p.copy()
    for _ in range(60): m = (np.roll(s, 1, 0) + np.roll(s, -1, 0)) / 2; s[an] = m[an]
    d = np.zeros_like(sv); d[l] = s - p; w = np.zeros(len(sv)); w[l] = 1; E_ = vizinhos(st, len(sv)); dd = d.copy()
    for _ in range(10): dd = np.where(w[:, None] > 0, d, alisa(dd, E_, len(sv), 1))
    sv = sv + dd; return l, an
def volta_gola(): l = max((q for q in M.laco(st) if sv[q, 2].min() > 1.40), key=len); return l, (np.hypot(sb[l, 0] / .094, (sb[l, 1] - .012) / np.where(sb[l, 1] < .012, .092, .084)) < 1.05) & (sb[l, 2] > 1.50)
def lisa_beira(P, F_, fixo, voltas=40):
    """Barras e aberturas em curva limpa: cada beirada é alisada ao longo dela, e o pano perto acompanha."""
    P = P.copy(); d = np.zeros_like(P); w = np.zeros(len(P))
    for l in M.laco(F_):
        p = P[l]; q = p.copy(); solto = ~fixo[l]
        for _ in range(voltas): q[solto] += .5 * ((np.roll(q, 1, 0) + np.roll(q, -1, 0)) / 2 - q)[solto]
        d[l] = q - p; w[l] = 1
    E_ = vizinhos(F_, len(P)); e = d.copy()
    for _ in range(6): e = np.where(w[:, None] > 0, d, alisa(e, E_, len(P), 1))
    return P + e


quina = lambda sb: (sb[:, 1] < -.05) & (sb[:, 2] > 1.4) & ((np.hypot(sb[:, 0], sb[:, 2] - R.VE) < .004) | (np.abs(np.hypot(sb[:, 0] / .094, (sb[:, 1] - .012) / .092) - 1) < .05) & (np.abs(sb[:, 0]) < .045))
bico = quina(sb)
beira = np.ones(len(sv)); [beira.__setitem__(l, 0) for l in M.laco(st)]; Es = vizinhos(st, len(sv)); Ec = vizinhos(ct, len(cv)); bc = np.ones(len(cv)); [bc.__setitem__(l, 0) for l in M.laco(ct)]
# a simulação dá a folga e o prumo; as rugas miúdas e tortas dela saem, e as dobras de verdade são esculpidas depois
sv = alisa(sv, Es, len(sv), 3, .5); sv = alisa(sv, Es, len(sv), 70, .5, beira * (.25 + .75 * suave(1.56, 1.46, sb[:, 2]))); cv = alisa(cv, Ec, len(cv), 3, .5); cv = alisa(cv, Ec, len(cv), 25, .5, bc)
def aperta(P, F_, w, folga):
    """Onde w manda, o pano fica a essa distância do corpo."""
    i, b, r = CORPO.acha(P); n = uni(CORPO.pega('N', i, b)); d = ((P - r) * n).sum(1); k = alisa((np.clip(d - folga, 0, None) * w)[:, None], vizinhos(F_, len(P)), len(P), 6); return P - n * k
t = R.ao_longo(sv, J).max(1); alto = suave(1.34, 1.42, sv[:, 2]) * suave(.10, .15, np.abs(sv[:, 0])) * suave(.62, .30, np.where(mg > 0, t, 0)); sv = aperta(sv, st, alto, .0085); sv = alisa(sv, Es, len(sv), 6, .5, alto * beira); sv = K.solta(sv, st, CORPO, .05, .0080); cv = K.solta(cv, ct, CORPO, .05, .0070)
GOLA, NOANEL = acerta_gola(); sv = lisa_beira(sv, st, bico, 120); cv = lisa_beira(cv, ct, np.zeros(len(cv), bool), 120)
donos = np.where(mg > .12, np.where(sb[:, 0] > 0, 1, -1), 0); Ws = pesos_pano(sv, st, donos, 14); Wc = pesos_pano(cv, ct, np.zeros(len(cv), int), 30); k = suave(.30, .42, cb[:, 2]) * suave(.76, .64, cb[:, 2]); Wc = Wc * (1 - k)[:, None] + alisa(Wc, Ec, len(cv), 40) * k[:, None]
lg = sb[GOLA[NOANEL]]; k = .66 * suave(.070, .004, np.min(np.linalg.norm(sb[:, None] - lg[None], axis=2), axis=1)); Ws = Ws * (1 - k)[:, None]; Ws[:, NJ.index('neck')] += k        # a gola acompanha um pouco o pescoço


# ------------------------------------------------ as dobras, esculpidas numa malha quatro vezes mais fina, e os pesos dela
S_ = M.Sup(cv, ct, N=R.normais(cv, ct)); i, b, r = S_.acha(sv); n = uni(S_.pega('N', i, b)); k = np.clip(.007 + .014 * suave(1.06, .90, sv[:, 2]) - ((sv - r) * n).sum(1), 0, None) * suave(1.08, 1.0, sv[:, 2]); sv = sv + n * alisa(k[:, None], Es, len(sv), 10)        # a camisa folgada na barra
def fina(P, F_, *extra):
    q = np.concatenate([P] + [e.reshape(len(P), -1) for e in extra], 1); q, G = K.meia(q, F_); c = np.cumsum([3] + [e.reshape(len(P), -1).shape[1] for e in extra]); q = np.split(q, c[:-1], 1); b = np.ones(len(q[0])); [b.__setitem__(l, 0) for l in M.laco(G)]; q[0] = alisa(q[0], vizinhos(G, len(b)), len(b), 5, .5, b); return q[0], G, *q[1:]
k = (suave(.13, .19, np.abs(sb[:, 0])) * suave(.36, .29, np.abs(sb[:, 0])) * suave(1.16, 1.26, sb[:, 2]) * suave(1.50, 1.42, sb[:, 2]))[:, None]; Ws = Ws * (1 - k) + alisa(Ws, Es, len(sv), 60) * k; nc, stc, W0c = len(sv), st, Ws; sv, st, sb, mg, Ws = fina(sv, st, sb, mg, Ws); mg = mg[:, 0]; cv, ct, cb, Wc = fina(cv, ct, cb, Wc); sv = K.dobras_camisa(sv, st, sb, mg, J); cv = K.dobras_calca(cv, ct, cb, {sg: v[3:] for sg, v in AN_.items()}); k = suave(.45, .51, cb[:, 2]) * suave(.70, .64, cb[:, 2]) * suave(.0, -.05, cv[:, 1]); cv = alisa(cv, vizinhos(ct, len(cv)), len(cv), 40, .5, k); cv = K.solta(cv, ct, CORPO, .05, .0040, 2)        # a frente do joelho é lisa: dobrada, qualquer prega vira risco
for sg, v in AN_.items(): to = np.array(v[-1]); q = (cb[:, 0] * sg > 0); cv = cv + uni((cv - (to[0], cb[q, 1].mean(), 0)) * (1, 1, 0)) * (.009 * suave(.24, .15, cb[:, 2]) * q)[:, None]        # a barra da calça abre um pouco em vez de fechar como saco
k = suave(.875, .93, cb[:, 2]) * .011; cv -= R.normais(alisa(cv, vizinhos(ct, len(cv)), len(cv), 10), ct) * k[:, None]; cv = K.recolhe(cv, ct)        # a calça escondida pela camisa recua um pouco
S_ = M.Sup(cv, ct, N=R.normais(cv, ct)); rad = uni((sv - (0, .012, 0)) * (1, 1, 0)); sv = sv + rad * (suave(1.05, .90, sb[:, 2]) * np.interp(uni((sb - (0, .012, 0)) * (1, 1, 0))[:, 1], (-1, 0, 1), (.005, .008, .017)))[:, None]; sv = K.solta(sv, st, S_, .06, .0085, 2, rad); sv = K.solta(sv, st, CORPO, .05, .0055, 2); GOLA, NOANEL = volta_gola(); bico = quina(sb); sv = lisa_beira(sv, st, bico, 12); cv = lisa_beira(cv, ct, np.zeros(len(cv), bool), 12)
Wc = M.quatro(Wc); JP.liga(ro, rig); XP = {q: f().resolve() for q, f in dict(JP.POSES, andandoD=lambda: JP.passo(False), joelhoD=lambda: JP.joelho(False)).items()}; XP.update({q: p.resolve() for q, p in JP.do_jogo().items()})
# os pesos saem na malha de antes da divisão (os primeiros nc pontos da fina) e descem para a fina
Wl = K.pesos_lados(sv[:nc], stc, sb[:nc], W0c, NJ, 40)
if os.environ.get('PARA') == 'pesos': pickle.dump(dict(cv=cv, ct=ct, cb=cb, Wc=Wc, sv=sv, st=st, stc=stc, nc=nc, sb=sb, mg=mg, W0=W0c, NJ=NJ, Q=Q, F=F, Wd=Wd, ARM=ARM), open(os.path.join(SAIDA, 'fino.pkl'), 'wb')); sys.exit()
Ws = K.meia(K.pesos_frente(sv[:nc], stc, sb[:nc], Wl, NJ), stc)[0]; cv = K.cede(cv, ct, Wc, sv, Ws, st, [XP[q] for q in ('beira', 'curvado', 'pensa', 'apoiado', 'joelho', 'jogo_ereto', 'jogo_curvo', 'jogo_sobe', 'jogo_reclina')], NJ, teto=.030); K.confere('camisa', sv, Ws, st, XP, cv, ct, Wc, NJ, diz)
# as costuras viram arestas da malha: a UV, a pintura e as versões de longe seguem a mesma linha lisa
c = K.riscos_camisa(sv, st, sb, mg); fs = [c['cava', 1], c['cava', -1], c['meio']]
for j in range(3): sv, st, (sb, mg, Ws, *fs) = M.racha(sv, st, fs[j], [sb, mg, Ws, *fs])
fc = [alisa((cb[:, 1] - K.y_costura(cb[:, 2]))[:, None], vizinhos(ct, len(cv)), len(cv), 25)[:, 0]]; cv, ct, (cb, Wc, *fc) = M.racha(cv, ct, fc[0], [cb, Wc, *fc]); GOLA, NOANEL = volta_gola(); g = np.stack([f[st].mean(1) for f in fs], 1)
grS = np.where(g[:, 0] > 0, 2, np.where(g[:, 1] > 0, 4, 0)) + (g[:, 2] > 0); grC = (cb[ct][..., 0].mean(1) > 0) * 1 + (fc[0][ct].mean(1) > 0) * 2; diz('costuras', np.bincount(grS), np.bincount(grC))


# ------------------------------------------------ o que cada ponto do pano sabe de si: distância às beiradas e às costuras, fundos de dobra, sombra
TUDO = M.BVHTree.FromPolygons(np.concatenate([Q, cv, sv]).tolist(), np.concatenate([F, ct + len(Q), st + len(Q) + len(cv)]).tolist())
def ao_laco(P, L, aberta=False):
    """Distância à volta L, pelos segmentos dela, e a quantos metros da volta fica o ponto mais perto."""
    A, B = (L[:-1], L[1:]) if aberta else (L, np.roll(L, -1, 0)); d = B - A; c = np.maximum((d * d).sum(1), 1e-12); s0 = np.r_[0, np.cumsum(np.sqrt(c))[:-1]]; D, T = [], []
    for q in np.array_split(P, max(1, len(P) // 4000)): t = np.clip(((q[:, None] - A) * d).sum(2) / c, 0, 1); e = np.linalg.norm(q[:, None] - A - d * t[..., None], axis=2); j = e.argmin(1); r = np.arange(len(q)); D.append(e[r, j]); T.append(s0[j] + t[r, j] * np.sqrt(c[j]))
    return np.concatenate(D), np.concatenate(T)
def risco(P, F_, gr, quais):
    """Distância com sinal (+ do lado 'mais') à linha onde os grupos se encontram, e a posição ao longo dela. quais: (grupo de um lado, grupos do outro lado, filtro do meio da aresta)."""
    D, T_ = np.full(len(P), .3), np.zeros(len(P)); dono = {}
    for i, f in enumerate(F_.tolist()):
        for a in range(3): e = (f[a], f[(a + 1) % 3]); dono.setdefault((min(e), max(e)), []).append(gr[i])
    for mais, menos, ok in quais:
        viz = {}
        for (a, b), l in dono.items():
            if len(l) == 2 and l[0] != l[1] and (l[0] in mais and l[1] in menos or l[1] in mais and l[0] in menos) and ok((P[a] + P[b]) / 2): viz.setdefault(a, []).append(b); viz.setdefault(b, []).append(a)
        lado = np.zeros(len(P)); lado[np.unique(F_[np.isin(gr, menos)])] = -1; lado[np.unique(F_[np.isin(gr, mais)])] = 1; visto = set()
        for a in sorted(viz, key=lambda v: len(viz[v]) != 1):        # pontas primeiro, depois as voltas fechadas
            if a in visto: continue
            c = [a]; visto.add(a)
            while True:
                q = [x for x in viz[c[-1]] if x not in visto]
                if not q: break
                c.append(q[0]); visto.add(q[0])
            if len(c) < 4: continue
            fechada = len(viz[a]) == 2; d, t = ao_laco(P, P[c], not fechada); k = d < np.abs(D); D[k] = (d * lado)[k]; D[k & (lado == 0)] = d[k & (lado == 0)]; T_[k] = t[k]
    return D, T_
def sabe(P, F_, B, W): N = R.normais(P, F_); d = dict(N=N, W=W, B=B, c1=M.cavidade(P, F_, N, 6), c2=M.cavidade(P, F_, N, 60), ao=M.sombra(P, N, TUDO, 32)); d['ao'] = alisa(d['ao'][:, None], vizinhos(F_, len(P)), len(P), 4)[:, 0]; return d, M.laco(F_)
dc, lc = sabe(cv, ct, cb, Wc); ds, ls = sabe(sv, st, sb, Ws); dc['dh'] = np.min([ao_laco(cv, cv[l])[0] for l in lc if cb[l, 2].max() < .4], 0); ds['dh'], ds['ah'] = ao_laco(sv, sv[next(l for l in ls if sb[l, 2].max() < 1.0)]); ini = int(np.where(~NOANEL & np.roll(NOANEL, 1))[0][0]); vista = np.roll(GOLA, -ini)[:int((~NOANEL).sum())]; ds['dv'], ds['av'] = ao_laco(sb, sb[vista]); u = np.linalg.norm(np.diff(sb[vista], axis=0), axis=1).sum(); ds['dv'][(ds['av'] < .004) | (ds['av'] > u - .004)] = .2; ds['mg'] = mg; dc['sb'] = np.sign(cb[:, 0]); tudo_ = lambda c: True
ds['cd'], ds['ct'] = risco(sv, st, grS, [((2, 3), (0, 1), tudo_), ((4, 5), (0, 1), tudo_)]); ds['od'], ds['ot'] = risco(sv, st, grS, [((1,), (0,), lambda c: c[2] > 1.42)]); ds['ld'], ds['lt'] = risco(sv, st, grS, [((1,), (0,), lambda c: c[2] < 1.42)])
cx = lambda c: np.interp(c[2], (.1, .572, .9), (.186, .17, .10)); dc['fd'], dc['ft'] = risco(cv, ct, grC, [(m_, n_, lambda c: abs(c[0]) > cx(c)) for m_, n_ in (((2,), (0,)), ((3,), (1,)))]); dc['id'], dc['it'] = risco(cv, ct, grC, [(m_, n_, lambda c: abs(c[0]) <= cx(c) and c[2] < .90) for m_, n_ in (((2,), (0,)), ((3,), (1,)))]); diz('pano medido')
CAL, CAM = M.Sup(cv, ct, **dc), M.Sup(sv, st, **ds)
def leve(P, F_, gr, alvo, S, custo=None, poses=()):
    """Menos triângulos sem tirar ponto nenhum das beiradas; as costuras entre os grupos ficam onde estão."""
    P = P.copy(); preso = np.zeros(len(P), bool); [preso.__setitem__(l[::2], True) for l in M.laco(F_)]        # nas beiradas e nas costuras fica um ponto a cada centímetro, mais ou menos
    for x in np.unique(gr):
        for l in M.laco(F_[gr == x]): preso[l[::3]] = True
    F_, (g,), _ = M.enxuga(P, F_, [np.repeat(gr[:, None, None], 3, 1) * 1.], alvo, preso, None, custo, nos=True, poses=poses); F_, _, P = M.compacta(F_, P); i, b, _ = S.acha(P); return P, F_, uni(S.pega('N', i, b)), S.pega('W', i, b), i, b, g[:, 0, 0].astype(int)
P, F_, N, W, i, b, gr = leve(cv, ct, grC, ALVO['calca'], CAL, (1 + 3 * suave(.40, .47, cb[:, 2]) * suave(.74, .66, cb[:, 2])) * (1 - .8 * suave(.90, .97, cb[:, 2])), [K.pele(cv, Wc, XP['beira'], NJ)]); poe('calca', P, F_, N, W, 'calca', .92, grupo=gr, forro=[dict(z=(0, .4), alvo='pele', passos=(.012, .080, .150), cor='av_calca')])
# a manga acaba debaixo do punho dobrado
PUNHO = (.745, .915); t = R.ao_longo(sv, J); corte = np.where(mg > .3, PUNHO[0] + .085 - np.where(sb[:, 0] > 0, t[:, 0], t[:, 1]), 1.); dentro = sv.copy()        # sob o punho, a manga se recolhe para o braço
for sg, (a, b) in J.items(): d = uni(b - a); q = (mg > .3) & (sb[:, 0] * sg > 0); r = sv - a - ((sv - a) @ d)[:, None] * d; k = suave(PUNHO[0] + .006, PUNHO[0] + .05, t[:, 0 if sg > 0 else 1]) * q; dentro -= r * (k * .10)[:, None]
P, F_, _ = R.corta(dentro, st, corte); P, F_, _ = R.maior(P, F_); i, b, _ = CAM.acha(P); q = CAM.pega('B', i, b); i, _, _ = CAM.acha(P[F_].mean(1)); P, F_, N, W, i, b, gr = leve(P, F_, grS[i], ALVO['camisa'], CAM, 1 + 1.5 * suave(1.26, 1.18, q[:, 2]) * suave(.02, -.04, q[:, 1]), [K.pele(P, CAM.pega('W', *CAM.acha(P)[:2]), XP['pensa'], NJ)]); poe('camisa', P, F_, N, W, 'linho', 1.15, grupo=gr, forro=[dict(z=(.8, 1.0), alvo='cal', passos=(.010, .040, .080), cor='av_linho', fundo=.0065), dict(z=(1.4, 1.7), alvo='pele', passos=(.005, .022), cor='av_linho', fundo=.0028)]); diz('leves', [(p['nome'], len(p['F'])) for p in PEC])


# ================================================================================================ 7. acabamentos: punho dobrado, gola, cordão
def grade(L, fecha=True):
    """Tira de anéis (m, n, 3): vértices, faces e UV em metros."""
    m, n, _ = L.shape; F_, U = [], []; s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=2).mean(1))]; w = L if not fecha else np.concatenate([L, L[:, :1]], 1); u = np.r_[0, np.cumsum(np.linalg.norm(np.diff(w, axis=1), axis=2).mean(0))]
    for i in range(m - 1):
        for j in range(n if fecha else n - 1):
            q = (j + 1) % n; a, b, c, d = i * n + j, i * n + q, (i + 1) * n + q, (i + 1) * n + j; ua, ub = u[j], u[j + 1]; F_ += [(a, b, c), (a, c, d)]; U += [((ua, s[i]), (ub, s[i]), (ub, s[i + 1])), ((ua, s[i]), (ub, s[i + 1]), (ua, s[i + 1]))]
    return L.reshape(-1, 3), np.array(F_), np.array(U)


def vira_fora(P, F_, U, centro):
    X = P[F_]; n = np.cross(X[:, 1] - X[:, 0], X[:, 2] - X[:, 0])
    return (F_[:, ::-1], U[:, ::-1]) if (n * (X.mean(1) - centro)).sum() < 0 else (F_, U)


for sg, l in ((1, 'E'), (-1, 'D')):
    a, b = J[sg]; d = uni(b - a); Lb = np.linalg.norm(b - a); e1 = uni(np.cross(d, (0, 1, 0))); e2 = np.cross(d, e1); fi = np.arange(24) * 2 * np.pi / 24; seno = lambda k, f, am: am * np.sin(k * fi + f)
    # raio do pano e do braço em volta do eixo, por ângulo
    def medida(P, t0, t1, pct): t = (P - a) @ d / Lb; k = (t > t0) & (t < t1) & (np.linalg.norm((P - a) - ((P - a) @ d)[:, None] * d, axis=1) < .13); q = P[k] - a; x, y = q @ e1, q @ e2; an = np.arctan2(y, x); r = np.hypot(x, y); v = np.array([np.percentile(q_, pct) if len(q_) > 2 else np.nan for q_ in (r[np.abs((an - f + np.pi) % (2 * np.pi) - np.pi) < .30] for f in fi)]); ok = ~np.isnan(v); return np.interp(fi, fi[ok], v[ok], period=2 * np.pi)
    rb, rp = medida(Q[ARM == sg], .70, .93, 90), medida(sv[(mg > .3) & (sb[:, 0] * sg > 0)], .70, .84, 80); suav = lambda r: np.real(np.fft.ifft(np.fft.fft(r) * (np.abs(np.fft.fftfreq(24) * 24) < 4.5))); rb, rp = suav(rb), suav(np.maximum(rp, rb + .006))
    # (posição ao longo do braço, folga por fora do pano); a barra vira para fora duas vezes: a de cima cobre a de baixo
    per = [(-.004, -.004), (-.002, .0025), (.004, .0062), (.013, .0078), (.024, .0076), (.0305, .0058), (.0325, .0030), (.0315, .0012), (.0335, .0018), (.039, .0030), (.0435, .0016), (.0450, -.0022), (.0430, -.0052), (.034, -.0075), (.022, None)]
    L = []; on = seno(2, .7 + sg, .0022) + seno(3, 1.9 * sg, .0012); torce = seno(5, 0, .0010) + seno(9, 1.3 * sg, .0006)
    for i, (s, f) in enumerate(per):
        if f is None: L.append(a + d * (PUNHO[0] * Lb + s * .92) + np.cos(fi)[:, None] * e1 * (rb - .004)[:, None] + np.sin(fi)[:, None] * e2 * (rb - .004)[:, None]); continue
        r = np.maximum(rp * (1 - suave(0, .045, s) * .35) + rb * suave(0, .045, s) * .35, rb + .010) + f + (torce * suave(0, 3, i) * (1 + .6 * np.sin(i * 1.1 + 3 * fi)) if i < 11 else 0); r = np.maximum(r, rb + .0022); z_ = PUNHO[0] * Lb + s * .92 + on * (.5 if i < 2 else 1); L.append(a + d * z_[:, None] + np.cos(fi)[:, None] * e1 * r[:, None] + np.sin(fi)[:, None] * e2 * r[:, None])
    P, F_, U = grade(np.array(L)); n = 24; qf = P[F_]; ce = a + d * Lb * .83; x = P - a; rad = x - (x @ d)[:, None] * d; F_, U = vira_fora(P, F_, U, ce); N = R.normais(P, F_); k = (np.linalg.norm(P - a, axis=1) < 9); t = (Q - a) @ d / Lb; w = Wd[(ARM == sg) & (t > .78) & (t < .88)].mean(0); poe('punho' + l, P, F_, N, np.tile(w, (len(P), 1)), 'punho', 1.15, uvv=U, eixo=(a, d, Lb))

# gola: uma faixa em pé, macia, aberta na frente; as pontas arredondam
an = GOLA[NOANEL]; o = np.where(~NOANEL)[0]; ini = (o[-1] + 1) % len(GOLA) if len(o) and (np.diff(o) == 1).all() else int(np.where(NOANEL & ~np.roll(NOANEL, 1))[0][0]); an = [GOLA[(ini + k) % len(GOLA)] for k in range(int(NOANEL.sum()))]; p = sv[an]; s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]; g = np.linspace(0, s[-1], 46); p = np.stack([np.interp(g, s, p[:, i]) for i in range(3)], 1)
for _ in range(6): p[1:-1] = p[1:-1] * .5 + (p[:-2] + p[2:]) * .25
tg = uni(np.gradient(p, axis=0)); cx = np.array((0, .014, 0)); fora = p - cx; fora[:, 2] = 0; fora = uni(fora - tg * (fora * tg).sum(1)[:, None]); cima = np.cross(tg, fora); cima *= np.sign(cima[:, 2])[:, None]; cima = uni(cima * .92 - fora * .30 + np.array((0, 0, .35))); u = np.minimum(g, g[-1] - g); alto = (.019 + .007 * suave(-.02, .06, p[:, 1])) * (.45 + .55 * np.sqrt(np.clip(u / .014, 0, 1))); mole = .0016 * np.sin(g * 47 + 1) + .0012 * np.sin(g * 83)
per = [(-.0115, .0004), (-.0060, .0044), (.10, .0036), (.55, .0040), (.90, .0036), (1.0, .0012), (.93, -.0014), (.5, -.0016), (0., -.0018), (-.014, -.0030)]
L = [p + cima * ((h * alto if h > .05 or h == 0 else h) + 0)[:, None] + fora * (f + mole * np.clip(h, 0, 1))[:, None] if h > .05 else p + cima * h + fora * f for h, f in per]; P, F_, U = grade(np.array(L), False)
m = len(per); n = len(p); tp = np.array([[(0, i, i + 1) for i in range(1, m - 1)], [(0, i + 1, i) for i in range(1, m - 1)]]) * n; tp[1] += n - 1; F_ = np.concatenate([F_, tp.reshape(-1, 3)]); U = np.concatenate([U, np.tile(np.array([(.004, .012), (.008, .012), (.008, .016)]), (2 * (m - 2), 1, 1))])        # as duas pontas, fechadas
X = P[F_[:180]]; nn = np.cross(X[:, 1] - X[:, 0], X[:, 2] - X[:, 0]); fl = (nn * (X.mean(1) - (0, .014, 1.56))).sum() < 0
if fl: F_, U = F_[:, ::-1], U[:, ::-1]
i, b, _ = CAM.acha(np.repeat(p[None], len(per), 0).reshape(-1, 3)); poe('gola', P, F_, R.normais(P, F_), CAM.pega('W', i, b), 'gola', 1.3, uvv=U)
# o cordão: dois ilhoses de cada lado da abertura, um X e as duas pontas soltas com nó
vb = GOLA[~NOANEL]; VB = {sg: sv[[v for v in vb if sv[v, 0] * sg > 0]] for sg in (1, -1)}
def na_beira(sg, z, dentro=.010): q = VB[sg]; q = q[np.argsort(q[:, 2])]; x = np.interp(z, q[:, 2], q[:, 0]) + sg * dentro; h = CAM.arv.ray_cast(M.Vector((x, -1, z)), M.Vector((0, 1, 0))); return np.array(h[0]), np.array(h[1])
def cordao(pts, raio, nome, lados=6, W=None):
    pts = np.asarray(pts, float); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]; m = max(4, int(s[-1] / .0065)); g = np.linspace(0, s[-1], m * 3); p = np.stack([np.interp(g, s, pts[:, i]) for i in range(3)], 1)
    for _ in range(10): p[1:-1] = p[1:-1] * .5 + (p[:-2] + p[2:]) * .25
    p = p[np.linspace(0, len(p) - 1, m).astype(int)]; rr = np.broadcast_to(raio, (m,)) if np.ndim(raio) == 0 else np.interp(np.linspace(0, 1, m), np.linspace(0, 1, len(raio)), raio); t = uni(np.gradient(p, axis=0)); e = np.array((0, -1., 0)); an = np.arange(lados) * 2 * np.pi / lados; L = []
    for c, d, r in zip(p, t, rr): e = uni(e - d * (e @ d)); f = np.cross(d, e); L.append(c + r * (np.cos(an)[:, None] * e + np.sin(an)[:, None] * f))
    L = np.array(L); L = np.concatenate([L[:1] * .15 + p[0] * .85, L, L[-1:] * .15 + p[-1] * .85]); P, F_, U = grade(L); X = P[F_]; nn = np.cross(X[:, 1] - X[:, 0], X[:, 2] - X[:, 0]); eixo_ = p[np.clip((F_.mean(1) / lados).astype(int) - 1, 0, m - 1)]
    if (nn * (X.mean(1) - eixo_)).sum() < 0: F_, U = F_[:, ::-1], U[:, ::-1]
    if W is None: i, b, _ = CAM.acha(P); W = CAM.pega('W', i, b)
    poe(nome, P, F_, R.normais(P, F_), W, 'cordao', 1.6, uvv=U)
diz('abertura', {k: (len(v), v.min(0).round(3), v.max(0).round(3)) for k, v in VB.items()}, 'anel', NOANEL.sum(), len(GOLA)); zt = min(VB[1][:, 2].max(), VB[-1][:, 2].max()); Z = (zt - .012, zt - .043); IL = {(sg, i): na_beira(sg, z, .009) for sg in (1, -1) for i, z in enumerate(Z)}; pt = lambda sg, i, f: IL[sg, i][0] + IL[sg, i][1] * f
for sg in (1, -1): cordao([pt(sg, 1, -.001), pt(sg, 1, .0030), (pt(sg, 1, .004) + pt(-sg, 0, .004)) / 2 + np.array((0, -.004 - .0034 * (sg > 0), 0)), pt(-sg, 0, .0030), pt(-sg, 0, -.001)], .0018, 'laco%d' % (sg > 0))
cordao([pt(1, 1, .0005), pt(1, 1, .0036), (pt(1, 1, .002) + pt(-1, 1, .002)) / 2 + np.array((0, -.003, -.001)), pt(-1, 1, .0036), pt(-1, 1, .0005)], .0018, 'laco2')
for sg, comp in ((1, .098), (-1, .122)):
    q = [pt(sg, 0, .001), pt(sg, 0, .0045)]; x0, z0 = q[-1][0] + sg * .003, q[-1][2]
    for k in np.linspace(.12, 1, 10): zz = z0 - comp * k; xx = x0 + sg * (.010 * np.sin(k * 2.2) + .004 * np.sin(k * 7 + sg)); h = CAM.arv.ray_cast(M.Vector((xx, -1, zz)), M.Vector((0, 1, 0))); q.append(np.array(h[0]) + np.array(h[1]) * .0030)
    r = np.full(30, .0018); r[-5:-1] = (.0036, .0042, .0036, .0024); cordao(q, r, 'ponta%d' % (sg > 0))
diz('acabamentos', sum(len(p['F']) for p in PEC), 'faces de corpo e roupa')
MEIO = dict(PEC=PEC, H=H, AN=AN, topo=top, CB=CB, JO=JO, KY=KY, Q=Q, Nd=Nd, Wd=Wd, cam=(sv, st, ds), cal=(cv, ct, dc), J=J, BJ=BJ, NJ=NJ, GOLA=GOLA, CE=CE, ZC=ZC, PUNHO=PUNHO, MATERIAL=MATERIAL); pickle.dump(MEIO, open(os.path.join(SAIDA, 'meio.pkl'), 'wb')); diz('meio guardado')
import jorge_fecha
jorge_fecha.fecha(BASE, SAIDA, NOME, KAYA, diz)
