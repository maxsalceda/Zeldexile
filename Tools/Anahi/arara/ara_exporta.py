"""Junta as quatro peças da Arara-azul (macacão, jaqueta, botas, luvas) com o esqueleto dela e exporta para o jogo.
  blender -b --factory-startup -P Tools/Anahi/arara/ara_exporta.py -- <pasta do jogo ou -> [pasta das fotos] [vistas]
Pesos: o que é justo segue a pele; as mangas seguem o eixo do braço; o que pende segue colunas de ossos (Abas* no macacão, Capa* na jaqueta) que o
PetalSkirt balança. As botas são de salto alto: o pé delas dobra no tornozelo e nos dedos (campo "salto", em graus), e a malha do arquivo é a do pé
desdobrado; no jogo, quem o dobra é o HeelLift."""
import bpy, sys, os, json, time, math, base64, zlib
sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
t0 = time.time(); ENT = A.OUT + '/arara'; ARG = sys.argv[sys.argv.index('--') + 1:]; JOGO = ARG[0]; FOTOS = ARG[1] if len(ARG) > 1 else ''; VISTAS = ARG[2].split(',') if len(ARG) > 2 else ['frente', '34', 'esq', 'costas']; JT = A.RAIZ + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned'; SET = 'araraazul'
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9); ss = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(v, float) - a) / (b - a), 0, 1))
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a53.blend'); O = bpy.data.objects; arm = O['Anahi']; corpo = O['Anahi_Corpo']; COR = corpo.data.color_attributes[0].name; J = {k: np.array(v) for k, v in json.load(open(A.OUT + '/a20_rig.json', encoding='utf-8'))['juntas'].items()}
XB, FB = U.co(corpo), U.tris(corpo)[0]; WB, OSSOS = U.matriz_pesos(corpo); OSSOS = list(OSSOS); BB = BVHTree.FromPolygons(XB.tolist(), FB.tolist()); braco = [i for i, s in enumerate(OSSOS) if any(k in s for k in ('Arm', 'Hand', 'Elbow', 'Wrist'))]; wbr = WB[:, braco].sum(1)
def malha(k): z = np.load('%s/%s_ajustada.npz' % (ENT, k)); return {n: z[n] for n in z.files}
def normais(P, F): n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); return unit(np.stack([np.bincount(F.ravel(), np.repeat(n[:, j], 3), len(P)) for j in range(3)], 1))
def arestas(F): return np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)
def espalha(V, E, n):
    V = np.asarray(V, float); um = V.ndim == 1; V = V[:, None] if um else V; g = np.maximum(np.bincount(E.ravel(), minlength=len(V)), 1)[:, None]
    for _ in range(n): V = .5 * V + .5 * np.stack([np.bincount(E[:, 0], v[E[:, 1]], len(V)) + np.bincount(E[:, 1], v[E[:, 0]], len(V)) for v in V.T], 1) / g
    return V[:, 0] if um else V
def da_pele(Q, vale, k=6):
    ids = np.nonzero(vale)[0]; kd = KDTree(len(ids)); [kd.insert(XB[i], int(i)) for i in ids]; kd.balance(); r = np.zeros((len(Q), len(OSSOS)))
    for i, p in enumerate(Q): v = kd.find_n(Vector(p), k); w = np.array([1 / (d + 2e-3) for _, _, d in v]); r[i] = (w[:, None] * WB[[q for _, q, _ in v]]).sum(0) / w.sum()
    return r
IO = {b: i for i, b in enumerate(OSSOS)}
# ---- colunas de pano
AZ = [0, 38, 68, 100, 140, 180, 220, 260, 292, 322]; AZC = [0] + [36 + 17 * i for i in range(18)]     # a jaqueta tem colunas a uns 6 cm, da largura de uma mão: com as do macacão (12 cm) ela não afundava sob a palma
def colunas(pref, X, pende, cint, nos, folga, AZ=AZ, larg=18, alt=.035):
    """colunas em volta do quadril (AZ, em graus; a 0 é o painel da frente), no raio do pano que pende em cada lado; devolve os nós e a função dos pesos"""
    NC = len(AZ)
    az = np.degrees(np.arctan2(X[:, 0], -(X[:, 1] + .01))) % 360; r = np.hypot(X[:, 0], X[:, 1] + .01); NO = np.zeros((NC, len(nos), 3)); RS = []
    for i, a in enumerate(AZ):
        d = np.array([math.sin(math.radians(a)), -math.cos(math.radians(a)), 0]); R = []
        for n in nos:
            h = BB.ray_cast(Vector(np.array([0, -.01, max(cint - n, .72)]) + d * .5), Vector(-d)); base = (.5 - h[3] if h[0] else .06) + folga; q = pende & (np.abs((az - a + 180) % 360 - 180) < larg) & (np.abs(X[:, 2] - cint + n) < alt); R.append(max(base, np.median(r[q])) if q.sum() > 20 else np.nan)
        R = np.array(R); R[0] = base if np.isnan(R[0]) else R[0]
        for j in range(1, len(R)): R[j] = R[j - 1] + .004 if np.isnan(R[j]) else max(R[j], R[j - 1] - .006)
        for _ in range(2): R[1:-1] = .5 * R[1:-1] + .25 * (R[:-2] + R[2:])
        RS.append(R)
    if NC > 10:     # ao lado da mão o raio batia no braço, não na coxa: a coluna ficava a 19 cm do quadril e o pano dela tremia
        for i in range(1, NC): viz = [RS[k] for k in (i - 1, i + 1) if 1 <= k < NC]; RS[i] = np.where(RS[i] > 1.25 * np.max(viz, 0), np.mean(viz, 0), RS[i])
    for i, a in enumerate(AZ): NO[i] = np.array([0, -.01, cint]) + np.array([math.sin(math.radians(a)), -math.cos(math.radians(a)), 0]) * RS[i][:, None] - np.array([0, 0, 1.]) * np.array(nos)[:, None]
    def pesos(Q, frente):
        a = np.degrees(np.arctan2(Q[:, 0], -(Q[:, 1] + .01))) % 360; c = np.clip(np.interp(a, AZ[1:], np.arange(1, NC)), 1, NC - 1); k0 = np.minimum(np.floor(c).astype(int), NC - 2); g = ss(0, 1, c - k0); D = np.clip(cint - Q[:, 2], 0, nos[-1] - 1e-4); nj = len(nos) - 1; W = np.zeros((len(Q), NC * nj)); j = np.clip(np.searchsorted(nos, D, 'right') - 1, 0, nj - 1); q = (D - np.array(nos)[j]) / np.diff(nos)[j]; viz = np.where(q < .4, np.maximum(j - 1, 0), np.where(q > .6, np.minimum(j + 1, nj - 1), j)); gj = np.where(q < .4, .5 * (1 - q / .4), np.where(q > .6, .5 * (q - .6) / .4, 0)); gj = np.where(viz == j, 0, gj); l = np.arange(len(Q))
        for cc, wc in ((k0, (1 - g) * (1 - frente)), (k0 + 1, g * (1 - frente)), (0 * k0, frente)):
            for jj, wj in ((j, 1 - gj), (viz, gj)): np.add.at(W, (l, cc * nj + jj), wc * wj)
        return W
    return NO, pesos, [pref + '%02d_%d' % (i, j) for i in range(NC) for j in range(len(nos) - 1)]
PECAS = {}; ALTO = {}
# ================ macacão
CAVA = [float(v) for v in os.environ.get('CAVA', '.10,.15').split(',')]     # até onde, abaixo do ombro, o pano segue o braço junto com a pele (m)
m = malha('macacao'); X, F = m['X'], m['F']; E = arestas(F); d = np.array([(lambda h: (Vector(p) - h[0]).dot(h[1]) if h[0] else 1.)(BB.find_nearest(Vector(p))) for p in X]); z = X[:, 2]
frente = np.clip(m['painel'] * 1.0, 0, 1) * ss(.885, .845, z); frente = espalha(frente, E, 6)
solto = ((d > .016) & (z < .93)) | (m['azul'] & (z < .86) & (d > .008)); solto = espalha(solto.astype(float), E, 14); solto = ss(.30, .75, solto) * ss(.945, .885, z); solto = np.maximum(solto, frente)
W0 = da_pele(X, wbr < .6)
# a aba do ombro e as costas da axila vão com a pele que está por baixo, braço incluído; presas só ao peito, ficavam para trás e a pele as furava (medida: cava.sh).
# Só vale a pele que olha para o mesmo lado que o tronco ali: o lado de dentro do braço, encostado no pano, não o puxa
NBC = normais(XB, FB); ab = ss(J['LeftArm'][2] - CAVA[1], J['LeftArm'][2] - CAVA[0], z) * ss(.09, .12, np.abs(X[:, 0])); qa = np.nonzero(ab > 0)[0]; tr = np.nonzero(wbr < .6)[0]; kt = KDTree(len(tr)); [kt.insert(XB[i], int(i)) for i in tr]; kt.balance(); kb = KDTree(len(XB)); [kb.insert(p, i) for i, p in enumerate(XB)]; kb.balance()
for i in qa:
    n0 = unit(NBC[[q for _, q, _ in kt.find_n(Vector(X[i]), 8)]].sum(0)); v = [(q, dd) for _, q, dd in kb.find_n(Vector(X[i]), 60) if NBC[q] @ n0 > .35][:8]
    if v: w = np.array([1 / (dd + 2e-3) for _, dd in v]); W0[i] += ab[i] * ((w[:, None] * WB[[q for q, _ in v]]).sum(0) / w.sum() - W0[i])
W0 = espalha(W0, E, 4)
for L in ('Left', 'Right'):                                                      # a barra fica com a canela: o tornozelo se dobra dentro da bota
    for i, s in enumerate(OSSOS):
        if s.startswith(L) and ('Foot' in s or 'Toe' in s or 'Ankle' in s): W0[:, IO[L + 'Leg']] += W0[:, i]; W0[:, i] = 0
NOa, fa, na = colunas('Abas', X, solto > .7, .925, [0., .07, .17, .30, .45, .62], .010); Wc = fa(X, np.where(solto > 1e-3, ss(.05, .5, frente / np.maximum(solto, 1e-3)), 0)); PECAS['macacao'] = (X, F, m['UV'], np.hstack([W0 * (1 - solto[:, None]), Wc * solto[:, None]]), OSSOS + na); ALTO['macacao'] = solto; print('[exp] macacão: %d pontos pendem, %d no painel da frente' % ((solto > .5).sum(), (frente > .5).sum()))
# ================ jaqueta
def avesso(X, F, UV, W, tronco, n0):
    """o forro da lateral ganha uma face de tecido do lado de fora, 1 mm acima dele e com os pesos dele. Com o braço à frente o tecido de cima afunda na axila, e o que aparecia ali era o avesso do forro: o traço preto, como um buraco"""
    c = X[F].mean(1); a = J['LeftArm']; n = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); z = np.nonzero(tronco[F].all(1) & (np.abs(c[:, 0]) > .09) & (c[:, 1] > -.075) & (c[:, 1] < .085) & (c[:, 2] > a[2] - .30) & (c[:, 2] < a[2] + .02))[0]; fora = np.array([c[i] - np.array(BB.find_nearest(Vector(c[i]))[0]) for i in z]); d = (unit(n[z]) * unit(fora)).sum(1); z = z[(d < -.3) & (np.linalg.norm(fora, axis=1) < .06)]
    U3 = UV.reshape(-1, 3, 2); pano = np.nonzero((F >= n0).any(1))[0]; uv = np.zeros((len(z), 3, 2))
    for s in (1, -1): q = pano[c[pano, 0] * s > 0]; u, k = np.unique(U3[q, 0].round(5), axis=0, return_counts=True); uv[c[z, 0] * s > 0] = u[k.argmax()]     # um tom só, o do remendo maior: o tecido claro. Copiar a textura de cima, face a face, virava triângulos escuros na redução da malha
    z = np.r_[z, pano]; uv = np.concatenate([uv, U3[pano][:, ::-1]])     # os remendos também: do lado de dentro eram uma faixa preta entre a capa e as costas
    us, inv = np.unique(F[z], return_inverse=True); T = inv.reshape(-1, 3); Y = X[us] - normais(X[us], T) * .001
    print('[exp] avesso da lateral: %d faces' % len(z)); return np.vstack([X, Y]), np.vstack([F, T[:, ::-1] + len(X)]), np.concatenate([UV, uv.reshape((-1,) + UV.shape[1:])]), np.vstack([W, W[us]]), us
def costurado(W, F, n):
    """o pano da costura (ara_costura) é a média do que está em volta, ponto a ponto; os pontos de antes ficam como estavam. Com ele dentro do alisamento, a manga puxava a capa"""
    W = W.copy(); E = arestas(F[(F >= n).any(1)]); E = np.vstack([E, E[:, ::-1]]); E = E[E[:, 0] >= n]; k = len(W) - n; g = np.bincount(E[:, 0] - n, minlength=k); A_ = np.eye(k); d = E[:, 1] >= n; np.add.at(A_, (E[d, 0] - n, E[d, 1] - n), -1 / g[E[d, 0] - n]); r = np.zeros((k, W.shape[1])); np.add.at(r, E[~d, 0] - n, W[E[~d, 1]] / g[E[~d, 0] - n][:, None]); W[n:] = np.linalg.solve(A_, r); return W
m = malha('jaqueta'); X, F, man = m['X'], m['F'], np.clip(m['manga'], 0, 1); aba = (man < .5) & (np.abs(X[:, 0]) > .26) & (X[:, 2] < 1.02); X = X.copy(); X[aba, 0] = np.sign(X[aba, 0]) * (.26 + .036 * np.tanh((np.abs(X[aba, 0]) - .26) / .05)); NV = int(m['velhos']); E = arestas(F[(F < NV).all(1)]); z = X[:, 2]; Wt = da_pele(X, wbr < .35, 12); Wm = np.zeros_like(Wt)
for s, L in ((1, 'Left'), (-1, 'Right')):
    a, b, h = J[L + 'Arm'], J[L + 'ForeArm'], J[L + 'Hand']; q = X[:, 0] * s > 0; u1, u2 = unit(b - a), unit(h - b); t = (X - b) @ unit(u1 + u2); fo = ss(-.055, .055, t); om = ss(.05, -.03, (X - a) @ u1); r = np.zeros_like(Wt); r[:, IO[L + 'ForeArm']] = fo * (1 - om); r[:, IO[L + 'Arm']] = (1 - fo) * (1 - om); r[:, IO[L + 'Shoulder']] = om; Wm[q] = r[q]
mang = man[:, None] * ss(.0, .02, np.abs(X[:, 0]))[:, None]; W0 = espalha(Wt * (1 - mang) + Wm * mang, E, 16); pende = ss(.94, .86, z) * (1 - ss(.15, .6, man)); pende = espalha(pende, E, 6) * (1 - ss(.30, .55, man)); longe = ((np.abs(X[:, 0]) > .285) & (z < 1.10))[:, None] * ss(.45, .55, man)[:, None]; W0 = W0 * (1 - longe) + Wm * longe     # o punho é só do braço
NOc, fc, nc = colunas('Capa', X, pende > .7, .930, [0., .06, .12, .18, .24, .30, .36, .43], .022, AZC, 14, .032); Wj_ = costurado(np.hstack([W0 * (1 - pende[:, None]), fc(X, 0 * z) * pende[:, None]]), F, NV); pende = costurado(pende[:, None], F, NV)[:, 0]; XJ, FJ, UJ, Wj_, us = avesso(X, F, m['UV'], Wj_, ~m['dono'] & (np.arange(len(X)) < NV), NV); pende = np.r_[pende, pende[us]]; PECAS['jaqueta'] = (XJ, FJ, UJ, Wj_, OSSOS + nc); ALTO['jaqueta'] = pende; print('[exp] jaqueta: %d pontos pendem, x até %.3f' % ((pende > .5).sum(), np.abs(XJ[pende > .5, 0]).max()))
# ================ botas: o pé se dobra SALTO graus no tornozelo e volta nos dedos
m = malha('botas'); X, F = m['X'].copy(), m['F']; SOLA = float(m['sola']); z = X[:, 2]; Wb = np.zeros((len(X), len(OSSOS))); an, de = J['LeftFoot'], J['LeftToeBase']; v = de - an; L_ = math.hypot(v[1], v[2]); SALTO = math.asin(min(.97, (an[2] + SOLA - .024) / L_)) - math.atan2(-v[2], -v[1]); BY = an[1] - L_ * math.cos(math.atan2(-v[2], -v[1]) + SALTO); print('[exp] salto: %.1f graus, dedos se dobram em y %.3f' % (math.degrees(SALTO), BY)); XBOTA = X.copy()
def rx(a): c, s = math.cos(a), math.sin(a); return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])
def desdobra(X, W, nomes):
    """acha, para cada ponto da bota pronta, onde ele estaria com o pé do esqueleto reto: o inverso exato da pele com pesos"""
    Y = np.empty_like(X); R = rx(SALTO); R = R if (R @ (de - an))[2] < (de - an)[2] else rx(-SALTO)
    for s, L in ((1, 'Left'), (-1, 'Right')):
        q = X[:, 0] * s > 0; a, b = J[L + 'Foot'], J[L + 'ToeBase']; p = R @ (b - a) + a; wf, wt = W[q][:, nomes.index(L + 'Foot')], W[q][:, nomes.index(L + 'ToeBase')]; wl = 1 - wf - wt; M = wf[:, None, None] * R + (wl + wt)[:, None, None] * np.eye(3); t = wf[:, None] * (a - R @ a) + wt[:, None] * (p - b); Y[q] = np.linalg.solve(M, (X[q] - t)[:, :, None])[:, :, 0]
    return Y
leg = ss(.075, .155, z); toe = ss(BY + .016, BY - .022, X[:, 1]) * (1 - leg) * ss(.075, .03, z)
for s, L in ((1, 'Left'), (-1, 'Right')): q = X[:, 0] * s > 0; Wb[q, IO[L + 'Leg']] = leg[q]; Wb[q, IO[L + 'ToeBase']] = toe[q]; Wb[q, IO[L + 'Foot']] = 1 - leg[q] - toe[q]
PECAS['botas'] = (desdobra(X, Wb, OSSOS), F, m['UV'], Wb, OSSOS)
# ================ luvas
m = malha('luvas'); X, F, dono = m['X'], m['F'], m['dono']; ded = ['', 'Index', 'Middle', 'Ring', 'Pinky', 'Thumb']; mx = WB.argmax(1); quem = np.array([next((i for i, n in enumerate(ded) if i and 'Hand' + n in OSSOS[j]), 0) for j in mx]); Wl = np.zeros((len(X), len(OSSOS)))
for s in (1, -1):
    for k in range(6):
        q = (dono == k) & (X[:, 0] * s > 0)
        if q.any(): Wl[q] = da_pele(X[q], (XB[:, 0] * s > .2) & ((quem == k) | (quem == 0)))
PECAS['luvas'] = (X, F, m['UV'], espalha(Wl, arestas(F), 3), OSSOS)
# ================ ossos das colunas
bpy.ops.object.select_all(action='DESELECT'); arm.hide_set(False); arm.select_set(True); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
for pref, NO, az in (('Abas', NOa, AZ), ('Capa', NOc, AZC)):
    for i, col in enumerate(NO):
        pai = eb['Hips']
        for j in range(len(col) - 1): b = eb.new(pref + '%02d_%d' % (i, j)); b.head = col[j]; b.tail = col[j + 1]; b.parent = pai; b.use_connect = False; b.align_roll(Vector((math.sin(math.radians(az[i])), -math.cos(math.radians(az[i])), 0))); pai = b
bpy.ops.object.mode_set(mode='OBJECT')
# ================ o que cada peça esconde da pele
me = corpo.data; uv = np.empty(len(me.loops) * 2); me.uv_layers['UVMap'].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); u2 = np.empty(len(me.loops) * 2); me.uv_layers['UV2'].data.foreach_get('uv', u2); lv = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', lv); ZN = json.load(open(JT + '/anahi_rig.json', encoding='utf-8'))['zonas']; _, pr, ju = np.unique(np.round(XB / 1e-5).astype(np.int64), axis=0, return_index=True, return_inverse=True); ju = ju.ravel(); P = XB[pr]; T = ju[FB]; T = T[(T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2])]; EP = arestas(T); NP = normais(P, T); Z = np.zeros(len(P), int); Z[ju[lv]] = np.floor(u2[0::2] * 256).astype(int)
def apara(cob, onde, n):
    """alisa a borda do que se esconde, só ali: escolhida ponto a ponto, ela deixava dentes de pele"""
    return np.where(onde, espalha(cob.astype(float), EP, n) > .5, cob)
def mascara(cob, margem=.011):
    LADO = 4096; dg = U.dist_geo(P, EP, np.nonzero(~cob)[0], .03); fundo = ~np.isfinite(dg) | (dg > margem); cobre = [n for i, n in enumerate(ZN) if (Z == i).any() and fundo[Z == i].all()]; f = fundo[ju][lv]; apaga = np.zeros((LADO, LADO), bool); acende = apaga.copy()
    for dx, dy in ((0, 0), (1e-5, 0), (-1e-5, 0), (0, 1e-5), (0, -1e-5)): q = np.clip(((uv + [dx, dy]) * LADO).astype(int), 0, LADO - 1); acende[q[f, 1], q[f, 0]] = True; apaga[q[~f, 1], q[~f, 0]] = True
    print('[exp]    esconde %d de %d pontos da pele, %d zonas inteiras' % (fundo.sum(), len(P), len(cobre))); return dict(cobre=cobre, mascara_lado=LADO, mascara=base64.b64encode(zlib.compress(np.packbits((acende & ~apaga).ravel(), bitorder='little').tobytes(), 9)).decode())
def por_baixo(X, F, ate, atras=.004):
    t = BVHTree.FromPolygons(X.tolist(), F.tolist()); return np.array([t.ray_cast(Vector(p - n * atras), Vector(n), ate + atras)[0] is not None for p, n in zip(P, NP)])
def manga_curta(X, F):
    """a pele do ombro que segue o braço, sob a manga curta do macacão: com pano do mesmo lado, até 14 mm para dentro (ela o furava)"""
    t = BVHTree.FromPolygons(X.tolist(), F.tolist()); h = [t.ray_cast(Vector(p - n * .014), Vector(n), .036) for p, n in zip(P, NP)]; return (wp >= .5) & np.array([q[0] is not None and abs(np.array(q[1]) @ n) > .5 for q, n in zip(h, NP)]) & (P[:, 2] > J['LeftArm'][2] - .09)
def dobra(X, F):
    """a dobra atrás da axila: ali a borda do macacão está enterrada até 22 mm na pele, e com o braço à frente a pele passava por cima da costura das costas"""
    t = BVHTree.FromPolygons(X.tolist(), F.tolist()); r = np.zeros(len(P), bool); zo = J['LeftArm'][2]
    for i in np.nonzero((wp > .08) & (wp < DOBRA[1]) & (P[:, 2] > zo - .13) & (P[:, 2] < zo - .04))[0]: h = t.ray_cast(Vector(P[i] - NP[i] * DOBRA[0]), Vector(NP[i]), DOBRA[0] + .012); r[i] = h[0] is not None and abs(np.array(h[1]) @ NP[i]) > .3
    return r
APARA = int(os.environ.get('APARA', '8')); DOBRA = [float(v) for v in os.environ.get('DOBRA', '.022,.65').split(',')]
wp = wbr[pr]; mc = malha('macacao'); just = mc['justa'][mc['F']].all(1); axila = (wp > .02) & (P[:, 2] > J['LeftArm'][2] - .15) & (P[:, 2] < J['LeftArm'][2] - .03); cob = apara((por_baixo(mc['X'], mc['F'], .022) & (wp < .5) | manga_curta(mc['X'], mc['F'][just]) | dobra(mc['X'], mc['F'][just])) & (P[:, 2] > .095), axila, APARA)
MASC = {'macacao': mascara(cob, np.where(wp < .08, .011, .0012)), 'luvas': mascara((por_baixo(PECAS['luvas'][0], PECAS['luvas'][1], .010) & (wp > .5)) | (WB[pr][:, [i for i, n in enumerate(OSSOS) if 'Hand' in n]].sum(1) > .97), .006), 'botas': mascara(P[:, 2] < .165, .006)}
# ================ malhas
MAT = {}; FACES = dict(macacao=115000, jaqueta=115000, botas=60000, luvas=60000); NM = dict(macacao='Macacao', jaqueta='Jaqueta', botas='Botas', luvas='Luvas'); LUG = dict(macacao='pernas', jaqueta='tronco', botas='pes', luvas='maos')
def material(tex, pasta):
    if tex not in MAT: m = MAT[tex] = bpy.data.materials.new(tex); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); im = nt.nodes.new('ShaderNodeTexImage'); im.image = bpy.data.images.load('%s/%s.png' % (pasta, tex)); e = nt.nodes.new('ShaderNodeEmission'); s = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(im.outputs[0], e.inputs[0]); nt.links.new(e.outputs[0], s.inputs[0]); nt.nodes.active = im
    return MAT[tex]
def objeto(nome, X, F, UVc, tex, W=None, ossos=None, alvo=None, pronta=None):
    """pronta: a forma em que o traço e as normais se medem (a bota calçada, não a desdobrada)"""
    me = bpy.data.meshes.new(nome); me.from_pydata(X.tolist(), [], F.tolist()); o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o); me.uv_layers.new(name='UVMap').data.foreach_set('uv', UVc.astype(np.float32).ravel()); me.materials.append(material(tex, ENT))
    if W is not None:                                                            # quatro ossos por ponto, como no jogo
        W = np.where(W >= np.sort(W, 1)[:, -4][:, None], W, 0); W = W / W.sum(1, keepdims=True); us = np.nonzero((W > 1e-3).any(0))[0]; U.poe_pesos(o, W[:, us], [str(ossos[j]) for j in us])
    if alvo and alvo < len(F): bpy.context.view_layer.objects.active = o; d = o.modifiers.new('d', 'DECIMATE'); d.ratio = alvo / len(F); d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
    X, F = U.co(o), U.tris(o)[0]; N = normais(X, F); E = arestas(F); liso = unit(espalha(N, E, 6)); pelo = 1 - (N * liso).sum(1); pelo = espalha(ss(.05, .30, pelo), E, 6); cor = np.ones((len(X), 4)); cor[:, 3] = .85 - .60 * pelo                     # a pelagem é feita de pontas: com o traço inteiro virava um borrão preto
    if tex == 'anahi_ar_botas_cor': cor[:, 2] = np.clip((X[:, 2] + (SOLA if alvo is None else -.02)) / .03, 0, 1)
    me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); me.use_auto_smooth = True; me.auto_smooth_angle = np.pi; me.normals_split_custom_set_from_vertices(N.tolist()); me.color_attributes.new(COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor.astype(np.float32).ravel())
    if W is not None: o.modifiers.new('Armature', 'ARMATURE').object = arm; o.parent = arm
    return o
pecas, saem = [], []
for k in PECAS:
    X, F, UVc, W, ossos = PECAS[k]; ok = np.linalg.norm(np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]), axis=1) > 1e-12; F, UVc = F[ok], UVc[ok]; tex = 'anahi_ar_%s_cor' % k; nome = 'Anahi_Ar' + NM[k]; o = objeto(nome, X, F, UVc, tex, W, ossos, FACES[k]); saem.append(o); p = dict(id=SET + '_' + k, malha=nome, lugar=LUG[k], materiais=[tex], cobre=[], guardada=True, sola=0.); p.update(MASC.get(k, {})); print('[exp] %s: %d faces' % (nome, len(o.data.polygons)))
    if k == 'macacao': p['inteiro'] = True; p['fecha'] = 'tudo'; p['saia'] = 'Abas'
    if k == 'jaqueta': p['saia'] = 'Capa'
    if k == 'jaqueta': p['casaco'] = .025
    if k == 'botas': p['sola'] = round(SOLA, 4); p['salto'] = round(math.degrees(SALTO), 2)
    if k == 'luvas': p['braco'] = .004
    if k in ('botas', 'luvas'):
        Xp = XBOTA + [0, 0, SOLA] if k == 'botas' else X.copy()
        if k == 'luvas':
            for s, L in ((1, 'Left'), (-1, 'Right')):
                q = X[:, 0] * s > 0; a_, b_ = J[L + 'ForeArm'], J[L + 'Hand']; dd = unit(b_ - a_); v = np.array([s * .75, -.25, .6]); e = unit(v - dd * (v @ dd)); M = np.stack([-np.cross(e, dd), -e, dd]); M[0] *= np.sign(np.linalg.det(M)); Xp[q] = (X[q] - b_) @ M.T + [s * -.075, 0, .3]
        p['par'] = nome + 'Par'; saem.append(objeto(p['par'], Xp, F, UVc, tex, W, ossos, FACES[k])); po = saem[-1]; po.vertex_groups.clear(); po.modifiers.clear(); po.parent = None
    pecas.append(p)
# ================ a correia do escudo: uma sobre o macacão, outra sobre a jaqueta
def correia(nome, com, X2, F2, longe):
    c0 = O['Anahi_Correia']; c1 = c0.copy(); c1.data = c0.data.copy(); c1.name = c1.data.name = nome; bpy.context.scene.collection.objects.link(c1); X = U.co(c1); alvo = BVHTree.FromPolygons(np.vstack([XB, X2]).tolist(), np.vstack([FB, F2 + len(XB)]).tolist()); Nc = np.zeros_like(X); alt = np.zeros(len(X))
    for i, p in enumerate(X.tolist()): h = BB.find_nearest(Vector(p)); n = Vector(p) - h[0]; n = (n if (n @ h[1]) > 0 else Vector(h[1])).normalized(); Nc[i] = n; q = alvo.ray_cast(Vector(p) + n * longe, -n); alt[i] = q[3] - longe if q[0] and q[3] < 2 * longe else h[3]
    D = np.sqrt(((X[:, None] - X[None]) ** 2).sum(-1)); mm = np.where(D < .020, alt[None], 9.).min(1); mv = np.clip(.0012 - mm, -.012, longe); w = np.exp(-(D / .030) ** 2); mv = (w @ mv) / w.sum(1); Y = X + unit(w @ Nc) * mv[:, None]
    c1.data.calc_normals_split(); lv = np.empty(len(c1.data.loops), int); c1.data.loops.foreach_get('vertex_index', lv); ln = np.empty(len(lv) * 3); c1.data.loops.foreach_get('normal', ln); NV = np.zeros_like(X); NV[lv] = ln.reshape(-1, 3); c1.data.vertices.foreach_set('co', Y.astype(np.float32).ravel()); c1.data.update(); c1.data.normals_split_custom_set_from_vertices(NV.tolist())
    if c1.data.shape_keys: bpy.context.view_layer.objects.active = c1; c1.shape_key_clear()
    if not len(c1.data.materials): c1.data.materials.append(bpy.data.materials.new('correia'))
    tras = (np.abs(X[:, 0]) < .05) & (X[:, 1] > .03); costas = float(np.median((Y - X)[tras, 1])); saem.append(c1); pecas.append(dict(id=SET + '_correia_' + com, malha=nome, lugar='costas', materiais=['anahi_correia_cor'], versao_de='correia', com=SET + '_' + com, costas=round(costas, 4), cobre=[], guardada=True, sola=0.)); print('[exp] correia sobre %s: move %.1f a %.1f mm, costas %.1f' % (com, mv.min() * 1e3, mv.max() * 1e3, costas * 1e3))
correia('Anahi_ArCorreiaMacacao', 'macacao', mc['X'], mc['F'][just], .03); jq = malha('jaqueta'); correia('Anahi_ArCorreiaJaqueta', 'jaqueta', jq['X'], jq['F'][(jq['manga'][jq['F']] < .5).all(1)], .09)
# ================ o cabelo por dentro da jaqueta (pedido do dono): afunila do queixo para dentro da gola e acaba no meio do pelo
def cabelo_guardado(nome, X0, tambem=''):
    """X0: o cabelo solto ou o assentado sob o chapéu. As pontas seguem a gola, não a cabeça nem as cadeias: nada balança para fora.
    As mechas compridas da frente ficam (pedido do dono, 28/12/2026): são tiras inteiras (ilhas da malha) nas cadeias Frente e Fio, e caem soltas por cima da jaqueta"""
    h = O['Anahi_Cabelo']; W, gr = U.matriz_pesos(h); gr = list(gr); z = X0[:, 2]; t = ss(1.545, 1.425, z); c = np.array([0, .040]); X = X0.copy(); X[:, :2] = c + (X0[:, :2] - c) * (1 - np.array([.29, .24]) * t[:, None])
    fica = [i for i, g in enumerate(gr) if 'Frente' in g or 'Fio' in g]; E0 = arestas(U.tris(h)[0]); ilha = np.arange(len(X0))
    while True:
        novo = ilha.copy(); np.minimum.at(novo, E0[:, 0], ilha[E0[:, 1]]); np.minimum.at(novo, E0[:, 1], ilha[E0[:, 0]]); novo = novo[novo]
        if (novo == ilha).all(): break
        ilha = novo
    parte = np.bincount(ilha, W[:, fica].sum(1), len(X0)) / np.maximum(np.bincount(ilha, W.sum(1), len(X0)), 1e-9); frente = parte[ilha] > .4; t[frente] = 0; X[frente] = X0[frente]
    print('[exp] %s: %d pontos nas mechas da frente, em %d tiras (parte de cada ilha: %s)' % (nome, frente.sum(), len(set(ilha[frente])), np.round(sorted(parte[parte > .02]), 2)))
    solta = [i for i, g in enumerate(gr) if any(k in g for k in ('Costas', 'Frente', 'Fio'))]; Wh = W.copy(); Wh[:, gr.index('Head')] += Wh[:, solta].sum(1); Wh[:, solta] = 0; Wh[frente] = W[frente]
    Xj, _, _, Wj, oj = PECAS['jaqueta']; kd = KDTree(len(Xj)); [kd.insert(Vector(p), i) for i, p in enumerate(Xj)]; kd.balance(); oj = [str(q) for q in oj]; todos = sorted(set(gr) | set(oj)); R = np.zeros((len(X), len(todos))); R[:, [todos.index(g) for g in gr]] = Wh / np.maximum(Wh.sum(1, keepdims=True), 1e-9); G = np.zeros_like(R); col = [todos.index(g) for g in oj]
    baixo = np.nonzero(t > 0)[0]
    for i in baixo: v = kd.find_n(Vector((X[i, 0], X[i, 1], max(X[i, 2], 1.40))), 24); w = np.array([1 / (d + .01) for _, _, d in v]); G[i, col] = (w[:, None] * Wj[[q for _, q, _ in v]]).sum(0) / w.sum()
    Fh = U.tris(h)[0]; Eh = arestas(Fh); G[baixo] = espalha(G, Eh, 8)[baixo]; G /= np.maximum(G.sum(1, keepdims=True), 1e-9); q = (ss(1.53, 1.435, z) * ~frente)[:, None]; R = R * (1 - q) + G * q; R = np.where(R >= np.sort(R, 1)[:, -4][:, None], R, 0); R /= R.sum(1, keepdims=True); us = np.nonzero((R > 1e-3).any(0))[0]
    o = h.copy(); o.data = h.data.copy(); o.name = o.data.name = nome; bpy.context.scene.collection.objects.link(o); mh = h.data; mh.calc_normals_split(); ln = np.empty(len(mh.loops) * 3); mh.loops.foreach_get('normal', ln); lh = np.empty(len(mh.loops), int); mh.loops.foreach_get('vertex_index', lh); N = np.zeros_like(X); N[lh] = ln.reshape(-1, 3)
    a, b = normais(U.co(h), Fh), normais(X, Fh); v = np.cross(a, b); k = np.clip((a * b).sum(1), -.98, 1)[:, None]; N = unit(N * k + np.cross(v, N) + v * ((v * N).sum(1)[:, None] / (1 + k)))
    if o.data.shape_keys: bpy.context.view_layer.objects.active = o; o.shape_key_clear()
    o.data.vertices.foreach_set('co', X.astype(np.float32).ravel()); o.data.update(); U.poe_pesos(o, R[:, us], [todos[j] for j in us]); o.data.normals_split_custom_set_from_vertices(N.tolist())
    # corta por ilha de altura: no meio do pelo da gola, que ali vai de 1,39 a 1,45 m
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.co.z < CORTE and not frente[v.index] for v in f.verts)], context='FACES'); bm.to_mesh(o.data); bm.free(); Y = U.co(o)[~frente[:len(o.data.vertices)]] if len(o.data.vertices) == len(frente) else U.co(o); print('[exp] %s: %d faces, até %.3f m; largura na gola %.0f mm, fundo %.0f mm' % (nome, len(o.data.polygons), Y[:, 2].min(), 2e3 * np.abs(Y[Y[:, 2] < 1.43, 0]).max(), 1e3 * Y[Y[:, 2] < 1.43, 1].max()))
    saem.append(o); pecas.append(dict(id=SET + '_cabelo' + ('_' + tambem if tambem else ''), malha=nome, lugar='cabelo', materiais=['anahi_cabelo_cor'], versao_de='cabelo', com=SET + '_jaqueta' + ('+' + tambem if tambem else ''), cobre=[], guardada=True, sola=0.)); return o
import an_chapeu
RABO = bool(an_chapeu.rabo(O['Anahi_Cabelo']).any()); CORTE = 1.412          # o rabo de cavalo nasce no alto da cabeça e cai por fora da gola: nada a guardar
if not RABO: cabelo_guardado('Anahi_ArCabelo', U.co(O['Anahi_Cabelo'])); cabelo_guardado('Anahi_ArCabeloChapeu', np.load(A.OUT + '/couro/cabelo.npz')['inteiro'], 'vaqueiro_chapeu')
CABELO = 'Anahi_Cabelo' if RABO else 'Anahi_ArCabelo'
# ================ exporta
import an_porte; an_porte.aplica(arm, J)
if JOGO != '-':
    import shutil
    bpy.ops.object.select_all(action='DESELECT'); arm.data.pose_position = 'REST'; [o.select_set(True) for o in saem + [arm]]; bpy.context.view_layer.objects.active = arm; f = JOGO + '/anahi_%s.fbx' % SET
    bpy.ops.export_scene.fbx(filepath=f, use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_armature_deform_only=False, colors_type='LINEAR')
    json.dump({'pecas': pecas}, open(JOGO + '/anahi_%s.json' % SET, 'w', encoding='utf-8'), indent=1, ensure_ascii=False); [shutil.copyfile('%s/anahi_ar_%s_cor.png' % (ENT, k), '%s/anahi_ar_%s_cor.png' % (JOGO, k)) for k in PECAS]; print('[exp] %s %.1f MB' % (os.path.basename(f), os.path.getsize(f) / 1e6))
# ================ fotos: de pé e com o salto dobrado, a pele escondida como no jogo; "dobra" levanta uma coxa e um braço
if FOTOS:
    import bmesh
    os.makedirs(FOTOS, exist_ok=True); arm.data.pose_position = 'POSE'; fora = np.zeros(len(lv), bool); u3 = np.empty(len(lv) * 2); me.uv_layers['UVMap'].data.foreach_get('uv', u3); u3 = u3.reshape(-1, 2); zz = np.floor(u2[0::2] * 256).astype(int)
    for p in pecas:
        fora |= np.isin(zz, [ZN.index(q) for q in p['cobre']])
        if p.get('mascara'): L = p['mascara_lado']; bits = np.unpackbits(np.frombuffer(zlib.decompress(base64.b64decode(p['mascara'])), np.uint8), bitorder='little').reshape(L, L); ij = np.clip((u3 * L).astype(int), 0, L - 1); fora |= bits[ij[:, 1], ij[:, 0]] > 0
    vf = np.zeros(len(me.vertices), bool); vf[lv[fora]] = True; bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(vf[v.index] for v in f.verts)], context='FACES'); bm.to_mesh(me); bm.free()
    for o, ts in ((corpo, ['anahi_corpo_cor', None, 'anahi_maos_cor']), (O[CABELO], ['anahi_cabelo_cor'])):
        for i, t in enumerate(ts):
            if t and i < len(o.data.materials): o.data.materials[i] = material(t, JT)
    ver = {'Anahi_Corpo', 'Anahi_Rosto', 'Anahi_Olhos', CABELO} | {'Anahi_Ar' + NM[k] for k in PECAS}
    for o in O:
        if o.type == 'MESH': o.hide_render = o.name not in ver
    def gira(nome, eixo, graus):
        from mathutils import Matrix
        bpy.context.view_layer.update(); b = arm.pose.bones[nome]; c = b.head.copy(); b.matrix = Matrix.Translation(c) @ Matrix.Rotation(math.radians(graus), 4, eixo) @ Matrix.Translation(-c) @ b.matrix; bpy.context.view_layer.update()
    for L in ('Left', 'Right'): gira(L + 'Foot', 'X', math.degrees(SALTO)); gira(L + 'ToeBase', 'X', -math.degrees(SALTO))
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; s = sc.display.shading; s.light = 'STUDIO'; s.color_type = 'TEXTURE'; s.show_object_outline = True; s.show_cavity = False; sc.view_settings.view_transform = 'Standard'; sc.display.render_aa = '8'; s.show_backface_culling = True; sc.world = sc.world or bpy.data.worlds.new('w'); s.background_type = 'VIEWPORT'; s.background_color = (.62, .68, .72); cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'
    V = {n: (d, .88, 1.95, (900, 1700)) for n, d in (('frente', (0, -1, .02)), ('34', (.7, -.75, .05)), ('esq', (1, 0, .02)), ('costas', (0, 1, .02)), ('34t', (-.7, .75, .05)))}; V.update(gola=((-.5, 1, .35), 1.45, .55, (900, 900)), gola_lado=((1, .1, .1), 1.45, .55, (900, 900)), gola_frente=((.35, -1, .15), 1.45, .55, (900, 900)), pes=((.8, -.7, .2), .08, .45, (900, 900)), busto=((.25, -1, .05), 1.27, .60, (900, 900)))
    def foto(v, nome): d, h, esc, res = V[v]; d = Vector(d).normalized(); cam.location = Vector((0, 0, h)) + d * 4; cam.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); cam.data.ortho_scale = esc; sc.render.resolution_x, sc.render.resolution_y = res; sc.render.filepath = '%s/ar_%s.png' % (FOTOS, nome); bpy.ops.render.render(write_still=True)
    for v in VISTAS: v in V and foto(v, v)
    if 'gola' in VISTAS:                                                         # a cabeça vira, baixa e ergue: o cabelo tem de continuar dentro
        for i, (e, g) in enumerate((('Z', 45), ('Z', -90), ('Z', 45), ('X', 25), ('X', -50), ('X', 25))):
            gira('Head', e, g)
            if i in (0, 3, 4): [foto(v, '%s_%s' % (v, {0: 'vira', 3: 'baixa', 4: 'ergue'}[i])) for v in ('gola', 'gola_lado', 'gola_frente')]
    if 'dobra' in VISTAS: gira('LeftUpLeg', 'X', -70); gira('LeftLeg', 'X', 80); gira('RightArm', 'X', -60); gira('RightForeArm', 'X', -70); gira('LeftArm', 'Y', -55); foto('34', 'dobra34'); foto('34t', 'dobra34t')
print('[exp] %.0f s' % (time.time() - t0))
