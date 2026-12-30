"""a12: afina o corpo que veio do Meshy (a10) com traços femininos. Sai Builds/anahi/a12.npz, com as mesmas chaves do a10.npz, e a12.blend
(Anahi_teste e Anahi_antes, para fotografar com fotos.py). É o a12.npz que o campo (an_campo.py) lê: roupa, couro, encaixes e cabelo seguem daqui.

O corpo do Meshy é atlético e reto: ombro quadrado e largo, braço e perna de coluna, quadril estreito. Aqui, sobre a mesma malha:
  ombro    a junta do braço entra e desce (ombro estreito e caído); o braço inteiro vai junto, a mão sem deformar
  braço    mais fino em volta do próprio osso, do deltoide ao punho
  tronco   peito e costelas mais estreitos, cintura mais marcada, pescoço mais fino
  quadril  o lado de fora do quadril e do alto da coxa se abre: a curva desce da cintura até a coxa sem degrau
  perna    afina da coxa ao tornozelo; joelho e tornozelo mais do que a coxa
  busto    um pouco mais de volume, com a queda de baixo mais redonda
As juntas da perna não mudam (o passo é o mesmo); mãos, pés e cabeça não deformam."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, an_campo as C, bpy, json, time
import numpy as np
t0 = time.time()
# ---------------- as medidas do refinamento (metros, no espaço dela, pose de costura) ----------------
OMBRO = np.array([-.0117, 0., -.0100])          # a junta do braço esquerdo: para dentro e para baixo (a direita espelha)
BRACO = ([0, .25, .6, 1.], [.86, .87, .90, .93])                # raio do braço ao longo do osso (0 ombro, 1 cotovelo)
ANTEBRACO = ([0, .3, .7, 1.], [.93, .90, .915, .95])            # 0 cotovelo, 1 punho
COXA = ([0, .12, .35, .7, 1.], [1., .975, .945, .925, .915])    # 0 quadril, 1 joelho
CANELA = ([0, .2, .4, .6, .8, 1.], [.915, .90, .875, .875, .89, .92])
TRONCO_Z = [.95, 1.00, 1.04, 1.08, 1.12, 1.17, 1.22, 1.27, 1.31, 1.40, 1.45]      # largura do tronco por altura
TRONCO_X = [1., 1., .985, .962, .962, .972, .955, .930, .916, .916, 1.]
PESCOCO = .92                                    # fundo do pescoço (a largura já vem de TRONCO_X)
QUADRIL_Z = [.60, .70, .78, .84, .90, .96, 1.02, 1.07]          # quanto o lado de fora do quadril se abre, por altura
QUADRIL_MM = [0., 1., 4., 8., 9., 7., 3., 0.]
BUSTO = (.072, .011, .004)                       # distância do meio, volume a mais na frente e quanto o meio do peito recua

sv = lambda x, p, q: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - p) / (q - p), 0, 1))
perfil = lambda t, ts, vs: C.liso(np.clip(t, ts[0], ts[-1]), ts, vs)

bpy.ops.wm.open_mainfile(filepath=A.KAYA + '/k53.blend'); k = bpy.data.objects['Kaya_Corpo']
WK, gk = U.matriz_pesos(k); gk = list(gk); ik = {g: i for i, g in enumerate(gk)}
rig = json.load(open(A.KAYA + '/k52_rig.json')); JK = {a: np.array(b) for a, b in rig['juntas'].items()}; PAIS = rig['pais']
z = np.load(A.OUT + '/a10.npz'); XK, X0, F, livre, cab = z['P_kaya'], z['X'].astype(float), z['F'], z['livre'], z['cab']
JA0 = {a: np.array(b) for a, b in json.loads(str(z['JA'])).items()}; n = len(X0)
def raiz(g):
    while g is not None:
        if g in C.NUC: return g
        g = PAIS.get(g)
    return 'Hips'
fam = {}
for g in gk: fam[raiz(g)] = fam.get(raiz(g), 0) + WK[:, ik[g]].astype(float)
soma = sum(fam.values()); fam = {b: w / soma for b, w in fam.items()}

def fino(P, a, b, ts, ks):
    """mais fino (ou mais cheio) em volta do osso a->b, conforme a posição ao longo dele"""
    d = b - a; L = np.linalg.norm(d); d = d / L; v = P - a; t = v @ d; r = v - np.outer(t, d)
    return a + np.outer(t, d) + r * perfil(t / L, ts, ks)[:, None]
def tronco(P):
    x, y, h = P[:, 0], P[:, 1], P[:, 2]; fx = perfil(h, TRONCO_Z, TRONCO_X)
    yc = .013; fy = 1 + (PESCOCO - 1) * sv(h, 1.335, 1.385) * (1 - sv(np.hypot(x, y - yc), .060, .095)) * (1 - sv(h, 1.44, 1.47))
    return np.stack([x * fx, yc + (y - yc) * fy, h + OMBRO[2] * sv(np.abs(x), .045, .130) * sv(h, 1.235, 1.30) * (1 - sv(h, 1.40, 1.44))], 1)
M = {'Hips': tronco(X0)}; JA = {a: b.copy() for a, b in JA0.items()}
for L, s in (('Left', 1), ('Right', -1)):
    d = OMBRO * [s, 1, 1]; j = lambda b: JA0[L + b]
    M[L + 'Arm'] = fino(X0, j('Arm'), j('ForeArm'), *BRACO) + d; M[L + 'ForeArm'] = fino(X0, j('ForeArm'), j('Hand'), *ANTEBRACO) + d; M[L + 'Hand'] = X0 + d
    M[L + 'UpLeg'] = fino(X0, j('UpLeg'), j('Leg'), *COXA); M[L + 'Leg'] = fino(X0, j('Leg'), j('Foot'), *CANELA); M[L + 'Foot'] = X0
    for b in ('Arm', 'ForeArm', 'Hand'): JA[L + b] = JA0[L + b] + d
X = sum(fam[b][:, None] * M[b] for b in M)
# ---- o que não é de osso nenhum: quadril e busto, medidos na forma de antes
x, y, h = X0[:, 0], X0[:, 1], X0[:, 2]; ax = np.abs(x); sem_braco = sum(fam[L + b] for L in ('Left', 'Right') for b in ('Arm', 'ForeArm', 'Hand')) < .5
X[:, 0] += np.sign(x) * perfil(h, QUADRIL_Z, np.array(QUADRIL_MM) * 1e-3) * sv(ax, .050, .120) * sem_braco
ap = X0[sem_braco & (h > 1.16) & (h < 1.27) & (y < -.10)]; ap = np.array([BUSTO[0], ap[:, 1].min(), ap[ap[:, 1].argmin(), 2]])     # altura e frente do busto
gz = np.where(h < ap[2], np.exp(-((h - ap[2]) / .036) ** 2), np.exp(-((h - ap[2]) / .058) ** 2)); fr = sv(-y, .055, .115) * sem_braco
b = gz * np.exp(-((ax - ap[0]) / .043) ** 2) * fr; meio = gz * np.exp(-(ax / .022) ** 2) * fr
X[:, 1] += -BUSTO[1] * b + BUSTO[2] * meio; X[:, 2] += .0025 * b
X[cab >= 1] = X0[cab >= 1]                                                                                           # a cabeça do Kaya sai no a25: fica como estava
# ---- a parte dos ossos com as juntas novas (o campo soma a ela o que a pele andou)
part = C.partes(XK, JK, JA, WK, ik); Y0b = sum(fam[b][:, None] * part[b] for b in part)
np.savez_compressed(A.OUT + '/a12.npz', P_kaya=XK, X=X, F=F, livre=livre, cab=cab, Y0b=Y0b, JA=json.dumps({a: list(map(float, b)) for a, b in JA.items()}))

# ---------------- medidas, antes e depois ----------------
pernas = sum(fam[L + b] for L in ('Left', 'Right') for b in ('UpLeg', 'Leg', 'Foot')); corpo = (fam['Hips'] + pernas) > .5
def faixa(P, m, h0): s = m & (np.abs(P[:, 2] - h0) < .008); return (np.abs(P[s, 0]).max(), P[s, 1].min(), P[s, 1].max()) if s.sum() > 4 else (0, 0, 0)
print('[a12] altura  meia largura     frente          costas   (antes -> depois, mm)')
for h0 in (.20, .30, .40, .49, .58, .66, .74, .80, .86, .90, .94, .98, 1.02, 1.06, 1.08, 1.12, 1.16, 1.20, 1.22, 1.26, 1.30, 1.34, 1.38):
    a_, d_ = faixa(X0, corpo, h0), faixa(X, corpo, h0); print('[a12] %.2f   %5.1f -> %5.1f   %6.1f -> %6.1f   %5.1f -> %5.1f' % (h0, *[1000 * v for p in zip(a_, d_) for v in p]))
ombro = lambda P: max(np.abs(P[(fam['LeftArm'] + fam['RightArm']) > .5][:, 0]).max(), 0)
tudo = lambda P, h0: np.abs(P[np.abs(P[:, 2] - h0) < .008][:, 0]).max()
print('[a12] ombro a ombro, pelo deltoide: %.1f -> %.1f cm' % (200 * max(tudo(X0, h_) for h_ in (1.24, 1.26, 1.28, 1.30)), 200 * max(tudo(X, h_) for h_ in (1.23, 1.25, 1.27, 1.29))))
print('[a12] cintura %.1f -> %.1f cm; quadril %.1f -> %.1f cm; alto da coxa %.1f -> %.1f cm' % (200 * faixa(X0, corpo, 1.08)[0], 200 * faixa(X, corpo, 1.08)[0], 200 * faixa(X0, corpo, .92)[0], 200 * faixa(X, corpo, .92)[0], 200 * faixa(X0, corpo, .76)[0], 200 * faixa(X, corpo, .76)[0]))
print('[a12] busto: ponta em %s, %.1f mm a mais; maior deslocamento da pele %.1f mm' % (np.round(ap, 3).tolist(), 1000 * BUSTO[1], 1000 * np.linalg.norm(X - X0, axis=1).max()))
fn = lambda P: np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); viradas = ((fn(X) * fn(X0)).sum(1) < 0).sum(); print('[a12] faces que viraram: %d' % viradas); assert viradas == 0
# ---------------- fotos ----------------
for nome, P in (('Anahi_teste', X), ('Anahi_antes', X0)):
    me = bpy.data.meshes.new(nome); me.from_pydata(P.tolist(), [], F.tolist()); o = bpy.data.objects.new(nome, me); bpy.context.collection.objects.link(o)
for o in list(bpy.data.objects):
    if o.name not in ('Anahi_teste', 'Anahi_antes'): bpy.data.objects.remove(o)
bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a12.blend', compress=True); print('[a12] pronto em %.0f s' % (time.time() - t0))
