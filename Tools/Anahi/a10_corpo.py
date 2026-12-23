"""a10: leva a malha do corpo do Kaya (topologia, UV, pesos, zonas) até a forma do corpo feminino do Meshy.

1. põe o corpo do Meshy na pose de costura do Kaya, com o rig do próprio Meshy;
2. leva o Kaya para as juntas dela, osso a osso (mãos e pés por semelhança, afinados);
3. assenta tronco, braços e pernas na superfície do Meshy (registro não rígido, resolvido por gradiente conjugado).
Sai Builds/anahi/a10.npz: posição original (P_kaya), posição dela (X), juntas dos 191 ossos (Kaya -> Anahí) e o corpo do Meshy posado.
"""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, bpy, json, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
t0 = time.time()
ALTO = 1.668                      # topo do crânio; com o cabelo dá 1,70 m
from an_campo import MAO, PE
norm = lambda v: v / max(np.linalg.norm(v), 1e-12)

bpy.ops.wm.open_mainfile(filepath=A.KAYA + '/k53.blend')
k = bpy.data.objects['Kaya_Corpo']
XK = np.array([k.matrix_world @ v.co for v in k.data.vertices]); FK = U.tris(k)[0]; n = len(XK)
WK, gk = U.matriz_pesos(k); gk = list(gk); ik = {g: i for i, g in enumerate(gk)}
rig = json.load(open(A.KAYA + '/k52_rig.json')); JK = {a: np.array(b) for a, b in rig['juntas'].items()}; PAIS = rig['pais']

bpy.ops.import_scene.gltf(filepath=A.MESHY + '/corpo_rig.glb')
ob = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith('char')][0]
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE' and o.name != 'Kaya'][0]
e = ALTO / 1.70; desvio = np.array([0, .0295, 0])
XM = np.array([ob.matrix_world @ v.co for v in ob.data.vertices]) * e - desvio; FM = U.tris(ob)[0]
WM, gm = U.matriz_pesos(ob); im = {g: i for i, g in enumerate(gm)}
# as costuras da peça esportiva são relevo na malha do Meshy: a beira da cor escura é refeita lisa a partir do que há em volta
bsdf = [nd for nd in ob.data.materials[0].node_tree.nodes if nd.type == 'TEX_IMAGE'][0]; px = U.pixels(bsdf.image)
lp = np.empty(len(ob.data.loops), np.int32); ob.data.loops.foreach_get('vertex_index', lp); cor = np.zeros((len(XM), 3)); cor[lp] = U.amostra(px, U.uvs(ob))
chave = np.round(XM * 2e4).astype(np.int64); _, dono = np.unique(chave, axis=0, return_inverse=True); dono = dono.ravel(); q = dono.max() + 1
XQ = np.stack([np.bincount(dono, XM[:, a], q) for a in range(3)], 1) / np.bincount(dono, minlength=q)[:, None]
FQ = dono[FM]; FQ = FQ[(FQ[:, 0] != FQ[:, 1]) & (FQ[:, 1] != FQ[:, 2]) & (FQ[:, 0] != FQ[:, 2])]; EQ = U.arestas_np(FQ, q) if False else np.unique(np.sort(np.concatenate([FQ[:, [0, 1]], FQ[:, [1, 2]], FQ[:, [2, 0]]]), 1), axis=0)
escuro = (np.bincount(dono, cor.sum(1), q) / np.bincount(dono, minlength=q)) < 1.2
voto = escuro.astype(float); grau_q = np.maximum(np.bincount(EQ.ravel(), minlength=q), 1)
for _ in range(12): voto = .3 * voto + .7 * (np.bincount(EQ[:, 0], voto[EQ[:, 1]], q) + np.bincount(EQ[:, 1], voto[EQ[:, 0]], q)) / grau_q
escuro = voto > .5
beira = np.zeros(q, bool); dif = escuro[EQ[:, 0]] != escuro[EQ[:, 1]]; beira[EQ[dif].ravel()] = True; beira &= (XQ[:, 2] < 1.40)
gq = np.maximum(np.bincount(EQ.ravel(), minlength=q), 1)[:, None].astype(float)
def media(V): return np.stack([np.bincount(EQ[:, 0], V[EQ[:, 1], a], q) + np.bincount(EQ[:, 1], V[EQ[:, 0], a], q) for a in range(3)], 1) / gq
NQ = U.normais_np(XQ, FQ); curva = np.abs(((media(XQ) - XQ) * NQ).sum(1)); limpo = media(np.repeat(curva[:, None], 3, 1))[:, 0]
sulco = (XQ[:, 2] > .925) & (XQ[:, 2] < 1.0) & (np.abs(XQ[:, 0]) < .19) & escuro & (curva > 4 * np.median(curva[escuro]))
print('[a10] costuras do Meshy: %d vértices na beira da cor, %d no sulco da cintura (z %s)' % (beira.sum(), sulco.sum(), np.round(np.percentile(XQ[sulco, 2], [5, 50, 95]), 3)))
COSTURA = XQ[beira & (XQ[:, 2] > 1.02)]
JM = {b.name: np.array(arm.matrix_world @ b.head_local) * e - desvio for b in arm.data.bones}

# ---------- 1. juntas do Meshy pelas seções, e a pose do Kaya ----------
def centro(X, F, p, d, r):
    return U.secao(X, F, p, d, r)[0]
JM2 = {}
for L, s in (('Left', 1), ('Right', -1)):
    ua = norm(JM[L + 'ForeArm'] - JM[L + 'Arm']); fa = norm(JM[L + 'Hand'] - JM[L + 'ForeArm'])
    JM2[L + 'Arm'] = centro(XM, FM, JM[L + 'Arm'], ua, .09) + np.array([-s * .015, 0, -.003])
    JM2[L + 'ForeArm'] = centro(XM, FM, JM[L + 'ForeArm'], norm(ua + fa), .07)
    JM2[L + 'Hand'] = centro(XM, FM, JM[L + 'Hand'], fa, .06)
    c = centro(XM, FM, JM[L + 'UpLeg'], np.array([0, 0, 1.]), .13)
    JM2[L + 'UpLeg'] = np.array([s * .0915, c[1] - .003, .862])
    kn = JM[L + 'Leg'].copy(); kn[2] = .488
    JM2[L + 'Leg'] = centro(XM, FM, kn, np.array([0, 0, 1.]), .10)
    an = JM[L + 'Foot'].copy(); an[2] = .115
    c = centro(XM, FM, an, np.array([0, 0, 1.]), .08); JM2[L + 'Foot'] = np.array([c[0], c[1] - .006, .0925])
def roda(a, b): return U.rot_de_para(norm(a), norm(b))
T = {}                              # osso do Meshy -> (rotação, junta de origem, junta de chegada)
for L in ('Left', 'Right'):
    for cad in ((L + 'Arm', L + 'ForeArm', L + 'Hand'), (L + 'UpLeg', L + 'Leg', L + 'Foot')):
        pos = JM2[cad[0]].copy()
        for a, b in zip(cad, cad[1:]):
            R = roda(JM2[b] - JM2[a], JK[b] - JK[a])
            T[a] = (R, JM2[a], pos); pos = pos + R @ (JM2[b] - JM2[a])
        T[cad[2]] = (T[cad[1]][0] if 'Arm' in cad[1] else np.eye(3), JM2[cad[2]], pos)
        if 'Leg' in cad[1]: T[L + 'ToeBase'] = T[cad[2]]
P = np.zeros_like(XM); soma = np.zeros(len(XM))
for g in gm:
    w = WM[:, im[g]][:, None]
    if g in T: R, a, b = T[g]; Y = (XM - a) @ R.T + b
    else: Y = XM
    P += w * Y; soma += w[:, 0]
XP = P / np.maximum(soma, 1e-6)[:, None]; XP[soma < .01] = XM[soma < .01]
# canela esticada até o tornozelo do pé dela (o pé vem do Kaya, menor)
TOR = JK['LeftFoot'][2] * PE
JP = {b: T[b][2].copy() for b in T}
z = XP[:, 2]; pern = z < .488
XP[pern, 2] = .488 - (.488 - z[pern]) * (.488 - TOR) / (.488 - JP['LeftFoot'][2])
for L in ('Left', 'Right'): JP[L + 'Foot'][2] = TOR
print('[a10] juntas do Meshy na pose do Kaya:', {b: np.round(v, 4).tolist() for b, v in JP.items() if b[0] == 'L'})

def apaga_costura(eixo, z0, z1, faces, sel):
    """refaz a faixa z0..z1 de um membro pela interpolação (Hermite) do raio acima e abaixo dela, em volta do eixo vertical"""
    b = BVHTree.FromPolygons([tuple(p) for p in XP], [tuple(int(i) for i in f) for f in FM[faces]])
    dz = .006; ang = np.linspace(0, 2 * np.pi, 361)[:-1]
    def raio(z):
        r = []
        for a_ in ang:
            h = b.ray_cast(Vector((eixo[0], eixo[1], z)), Vector((np.cos(a_), np.sin(a_), 0)))[0]; r.append(np.hypot(h.x - eixo[0], h.y - eixo[1]) if h else np.nan)
        r = np.array(r); ok = ~np.isnan(r); r = np.interp(ang, ang[ok], r[ok], period=2 * np.pi)
        for _ in range(3): r = (np.roll(r, 1) + 2 * r + np.roll(r, -1)) / 4
        return r
    a0, a1 = raio(z0), raio(z1); m0 = (a0 - raio(z0 - dz)) / dz * (z1 - z0); m1 = (raio(z1 + dz) - a1) / dz * (z1 - z0)
    v = np.nonzero(sel & (XP[:, 2] > z0) & (XP[:, 2] < z1))[0]; d = XP[v][:, :2] - np.array(eixo); t = (XP[v][:, 2] - z0) / (z1 - z0); th = np.arctan2(d[:, 1], d[:, 0])
    f = lambda r: np.interp(th, ang, r, period=2 * np.pi)
    r = (2 * t ** 3 - 3 * t ** 2 + 1) * f(a0) + (t ** 3 - 2 * t ** 2 + t) * f(m0) + (-2 * t ** 3 + 3 * t ** 2) * f(a1) + (t ** 3 - t ** 2) * f(m1)
    antes = np.hypot(d[:, 0], d[:, 1]); print('[a10] costura z %.3f-%.3f: %d vértices, muda até %.1f mm' % (z0, z1, len(v), 1000 * np.abs(r - antes).max()))
    XP[v, 0] = eixo[0] + r * np.cos(th); XP[v, 1] = eixo[1] + r * np.sin(th)
for L, s_ in (('Left', 1), ('Right', -1)):
    p_ = WM[:, im[L + 'UpLeg']] > .5; apaga_costura((s_ * .0915, -.012), .640, .690, p_[FM].all(1), p_)
tr = sum(WM[:, im[L + b]] for L in ('Left', 'Right') for b in ('Arm', 'ForeArm', 'Hand')) < .3
apaga_costura((0, .0), .930, 1.000, tr[FM].all(1), tr)
# ---------- 2. o Kaya nas juntas dela ----------
JA = {}
nucleo = {}
def raiz(g):
    """osso do núcleo de que este depende: torções, meias e artelhos somam no membro"""
    while g is not None:
        if g in NUC: return g
        g = PAIS.get(g)
NUC = {'Hips'} | {L + b for L in ('Left', 'Right') for b in ('Arm', 'ForeArm', 'Hand', 'UpLeg', 'Leg', 'Foot')}
gr = {}
for g in gk: gr.setdefault(raiz(g) or 'Hips', []).append(ik[g])
Wn = {b: WK[:, c].sum(1).astype(float) for b, c in gr.items()}
print('[a10] famílias:', {b: round(float(w.sum())) for b, w in Wn.items()})
for L in ('Left', 'Right'):
    dK = lambda a, b: JK[L + b] - JK[L + a]
    la = np.linalg.norm(JP[L + 'Hand'] - JP[L + 'ForeArm']) + np.linalg.norm(JP[L + 'ForeArm'] - JP[L + 'Arm'])
    r = np.linalg.norm(dK('Arm', 'ForeArm')) / (np.linalg.norm(dK('Arm', 'ForeArm')) + np.linalg.norm(dK('ForeArm', 'Hand')))
    JA[L + 'Arm'] = JP[L + 'Arm']; JA[L + 'ForeArm'] = JA[L + 'Arm'] + norm(dK('Arm', 'ForeArm')) * la * r
    JA[L + 'Hand'] = JA[L + 'ForeArm'] + norm(dK('ForeArm', 'Hand')) * la * (1 - r)
    s = 1 if L == 'Left' else -1
    JA[L + 'UpLeg'] = np.array([s * .0915, -.0079, .862]); JA[L + 'Leg'] = np.array([s * .0915, -.0079, .488]); JA[L + 'Foot'] = np.array([s * .0915, -.0079, TOR])
# espelho exato dos braços: a média dos dois lados (o Kaya tem 3 a 7 mm de diferença)
Y0 = np.zeros_like(XK)
import an_campo as C
part = C.partes(XK, JK, JA, WK, ik)
for b, w in Wn.items(): Y0 += w[:, None] * part[b]
Y0 /= sum(Wn.values())[:, None]; Y0b = Y0.copy()

# ---------- 3. assentar na superfície do Meshy ----------
Er = np.unique(np.sort(np.concatenate([FK[:, [0, 1]], FK[:, [1, 2]], FK[:, [2, 0]]]), 1), axis=0)
i0 = np.concatenate([Er[:, 0], Er[:, 1]]); i1 = np.concatenate([Er[:, 1], Er[:, 0]]); o = np.argsort(i0, kind='stable'); i0, i1 = i0[o], i1[o]
grau = np.bincount(i0, minlength=n).astype(float); ini = np.concatenate([[0], np.cumsum(grau.astype(int))])[:-1]; vivo = grau > 0
cheio = np.nonzero(vivo)[0]
def viz(D):
    r = np.zeros_like(D); r[cheio] = np.add.reduceat(D[i1], ini[cheio], axis=0); return r
def lap(D): return grau[:, None] * D - viz(D)
mao_w = Wn['LeftHand'] + Wn['RightHand']; pe_w = Wn['LeftFoot'] + Wn['RightFoot']
cab = np.clip((XK[:, 2] - 1.462) / .02, 0, 1)
dist_mao = np.minimum(np.linalg.norm(XK - JK['LeftHand'], axis=1), np.linalg.norm(XK - JK['RightHand'], axis=1))
livre = (mao_w < .02) & (cab < 1) & ~((XK[:, 2] < .150))
braco = {L: (Wn[L + 'Arm'] + Wn[L + 'ForeArm'] + Wn[L + 'Hand']) for L in ('Left', 'Right')}
perna = {L: (Wn[L + 'UpLeg'] + Wn[L + 'Leg'] + Wn[L + 'Foot']) for L in ('Left', 'Right')}
bracoM = {L: sum(WM[:, im[L + b]] for b in ('Arm', 'ForeArm', 'Hand')) for L in ('Left', 'Right')}
pernaM = {L: sum(WM[:, im[L + b]] for b in ('UpLeg', 'Leg', 'Foot', 'ToeBase')) for L in ('Left', 'Right')}
def arvore(m): return BVHTree.FromPolygons([tuple(p) for p in XP], [tuple(int(i) for i in f) for f in FM[m]])
fm = lambda w: w[FM].mean(1)
R = []
for L in ('Left', 'Right'):
    R.append((braco[L] > .55, arvore(fm(bracoM[L]) > .12)))
    R.append((perna[L] > .55, arvore((fm(pernaM[L]) > .12) & (np.sign(XP[FM].mean(1)[:, 0]) == (1 if L == 'Left' else -1)))))
resto = ~(R[0][0] | R[1][0] | R[2][0] | R[3][0])
XB, FB, _ = A.busto(); gola = Y0[:, 2] - (1.357 + (Y0[:, 1] + .045) * .29); perto_gola = np.hypot(Y0[:, 0], (Y0[:, 1] - .012) * .9) < .125; nuca = (gola > .022) & (np.hypot(Y0[:, 0], Y0[:, 1] - .012) < .085)   # pescoço nu do busto, não a gola da peça esportiva
R.append((nuca, BVHTree.FromPolygons([tuple(p) for p in XB], [tuple(int(i) for i in f) for f in FB]))); resto &= ~nuca
R.append((resto, arvore((fm(bracoM['Left']) + fm(bracoM['Right'])) < .88)))
# o relevo do Kaya (músculo, cós, cordão e barra do calção) sai antes de assentar: a forma toda vem do Meshy
def dil(m, v):
    m = m.copy()
    for _ in range(v): t = m[Er].any(1); m[Er[t].ravel()] = True
    return m
z = XK[:, 2]; sem_braco = (braco['Left'] < .5) & (braco['Right'] < .5)
forte = sem_braco & ((z > 1.37) & (z < 1.47) | (np.abs(z - 1.004) < .030) | (np.abs(z - .684) < .042)); suave = livre & (z > .20)
for it in range(140):
    f = np.zeros(n); f[suave] = .5 if it < 14 else 0; f[forte & livre] = .6
    Y0 += f[:, None] * (viz(Y0) / np.maximum(grau, 1)[:, None] - Y0)
conf0 = np.ones(n)
for L in ('Left', 'Right'):           # a axila é prega: ali o ponto mais próximo engana, e a pele segue o que há em volta
    w = (braco[L] > .3) & (braco[L] < .7); fundo = XK[w][:, 2].min(); idx = np.nonzero(w & (XK[:, 2] < fundo + .012))[0]; c0 = XK[idx].mean(0)
    c1 = c0 + np.array([0, -.03, .035]); fa = dil(np.minimum(np.linalg.norm(XK - c0, axis=1), np.linalg.norm(XK - c1, axis=1)) < .042, 1) & livre
    for _ in range(220): Y0[fa] += .6 * (viz(Y0) / np.maximum(grau, 1)[:, None] - Y0)[fa]
    d = np.linalg.norm((XK - c0) * np.array([1, .8, 1]), axis=1); conf0 = np.minimum(conf0, np.clip((d - .018) / .025, 0, 1))
for L in ('Left', 'Right'):           # perto do punho a palma do Meshy está virada para a frente: quem manda é a forma do Kaya
    u = norm(JK[L + 'Hand'] - JK[L + 'ForeArm']); t = ((XK - JK[L + 'ForeArm']) @ u) / np.linalg.norm(JK[L + 'Hand'] - JK[L + 'ForeArm'])
    w = (Wn[L + 'ForeArm'] + Wn[L + 'Hand']) > .4; conf0[w] = np.minimum(conf0[w], np.clip((.80 - t[w]) / .35, 0, 1) ** 2)
conf0 *= np.clip((XK[:, 2] - .150) / .06, 0, 1)
from mathutils.kdtree import KDTree
kd = KDTree(len(COSTURA)); [kd.insert(Vector(p), i) for i, p in enumerate(COSTURA)]; kd.balance()
D = np.zeros_like(XK)
FATOR = [(30, .055), (15, .05), (8, .045), (4, .04), (2, .035), (1., .03), (.5, .03), (.25, .025), (.12, .02), (.12, .02)]
for volta, (lam, longe) in enumerate(FATOR):
    Xc = Y0 + D; N = U.normais_np(Xc, FK)
    alvo = Xc.copy(); nor = N.copy(); c = np.zeros(n)
    if volta in (0, 4): perto = np.array([kd.find(Vector(p))[2] if l else 1. for p, l in zip(Xc, livre)])
    cost = np.clip((perto - .005) / .007, 0, 1)
    for sel, arv in R:
        for i in np.nonzero(sel & livre)[0]:
            loc, nn, fi, d = arv.find_nearest(Vector(Xc[i]), longe)
            if loc is None: continue
            nn = np.array(nn)
            if N[i] @ nn < .45: continue
            alvo[i] = loc; nor[i] = nn; c[i] = 1.
    c *= (1 - cab) * conf0 * np.where(nuca, 1, cost) * np.where(perto_gola & (gola > -.016) & (gola <= .022), 0, 1) * np.where(perto_gola & (gola <= -.016), np.clip((-gola - .016) / .016, 0, 1), 1) * np.where(nuca, np.clip((gola - .022) / .012, 0, 1), 1)
    # confiança some onde há vizinho sem par (borda de dobra)
    c = c * np.clip(1.6 * (viz(c[:, None])[:, 0] / np.maximum(grau, 1)) - .6, 0, 1)
    fixo = ~livre
    B = alvo - Y0
    mu = .12
    def Ad(d): return c[:, None] * (nor * (nor * d).sum(1)[:, None] + mu * d) + lam * lap(d)
    b = c[:, None] * (nor * (nor * B).sum(1)[:, None] + mu * B)
    x = D.copy(); x[fixo] = 0; r = b - Ad(x); r[fixo] = 0; M = 1 / (c[:, None] * (.4 + mu) + lam * grau[:, None] + 1e-9)
    zc = M * r; p = zc.copy(); rz = (r * zc).sum(); r0 = np.sqrt((b * b).sum())
    for it in range(260):
        q = Ad(p); q[fixo] = 0; a = rz / max((p * q).sum(), 1e-30); x += a * p; r -= a * q
        if np.sqrt((r * r).sum()) < 1e-4 * r0: break
        zc = M * r; rn = (r * zc).sum(); p = zc + rn / rz * p; rz = rn
    D = x
    ok = c > .5
    print('[a10] volta %d lam %.2f: %d com par, distância média %.2f mm, p95 %.2f mm, %d iterações (%.0f s)' % (volta, lam, ok.sum(),
          1000 * np.abs(((Y0 + D - alvo) * nor).sum(1))[ok].mean(), 1000 * np.percentile(np.abs(((Y0 + D - alvo) * nor).sum(1))[ok], 95), it, time.time() - t0), flush=True)
X = Y0 + D
# faces viradas ou esmagadas (a barra e o cós do calção do Kaya são pregas): a malha é relaxada ali e volta para a superfície
for passo in range(12):
    fn = np.cross(X[FK[:, 1]] - X[FK[:, 0]], X[FK[:, 2]] - X[FK[:, 0]]); ar = np.linalg.norm(fn, axis=1); fn /= np.maximum(ar, 1e-12)[:, None]
    N = U.normais_np(X, FK)
    for _ in range(3): N = viz(N) + grau[:, None] * N; N /= np.maximum(np.linalg.norm(N, axis=1), 1e-9)[:, None]
    ruim = (fn * N[FK].mean(1)).sum(1) < .35; m = np.zeros(n, bool); m[FK[ruim].ravel()] = True; m &= livre
    print('[a10] relaxa %d: %d faces ruins' % (passo, int((ruim & livre[FK].all(1)).sum())))
    if not m.any(): break
    for _ in range(4): t = m[Er].any(1); m[Er[t].ravel()] = True
    m &= livre
    for _ in range(25): X[m] += .6 * (viz(X) / np.maximum(grau, 1)[:, None] - X)[m]
    for sel, arv in R:
        for i in np.nonzero(sel & m & (conf0 * cost > .5))[0]:
            loc, nn, fi, d = arv.find_nearest(Vector(X[i]), .02)
            if loc is not None and N[i] @ np.array(nn) > .45: X[i] = loc
np.savez_compressed(A.OUT + '/a10.npz', P_kaya=XK, X=X, Y0=Y0, F=FK, meshy=XP, meshyF=FM, livre=livre, cab=cab,
                    JA=json.dumps({a: list(map(float, b)) for a, b in JA.items()}), Y0b=Y0b)

# ---------- fotos ----------
me = bpy.data.meshes.new('Anahi'); me.from_pydata(X.tolist(), [], FK.tolist()); a = bpy.data.objects.new('Anahi_teste', me); bpy.context.collection.objects.link(a)
m2 = bpy.data.meshes.new('MeshyPosado'); m2.from_pydata(XP.tolist(), [], FM.tolist()); b2 = bpy.data.objects.new('Meshy_posado', m2); bpy.context.collection.objects.link(b2)
for o_ in list(bpy.data.objects):
    if o_.name not in ('Anahi_teste', 'Meshy_posado', 'Kaya_Corpo'): bpy.data.objects.remove(o_)
bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a10.blend', compress=True)
print('[a10] pronto em %.0f s' % (time.time() - t0))
