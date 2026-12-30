"""lz10: o rosto da Luzia, esculpido a partir da cabeça completa da Anahí (Builds/anahi/a30.npz, só lida): pele com pálpebras e lábios, saco da boca, dentes, língua e globos.
As mesmas folhas de borracha de a31_formas.py movem pálpebra e lábio aqui; o resto são manchas suaves. O anel do pescoço, a UV e o lugar dos globos não mudam: são do esqueleto comum.
Depois a31 roda inteiro sobre a cabeça nova, e as 54 formas nascem do rosto dela. Grava Builds/corpobase/luzia/a30.npz e a31.npz.
blender -b --factory-startup -P Tools/CorpoBase/lz10_rosto.py"""
import sys; sys.path[:0] = ['D:/19 - Zeldexile/Tools/Anahi', 'D:/19 - Zeldexile/Tools/CorpoBase']
import os, math; os.environ.setdefault('OPENBLAS_NUM_THREADS', '4')        # com todas as linhas a conta fica dez vezes mais lenta
import an_util as A
import numpy as np
DELA = A.OUT; SAI = 'D:/19 - Zeldexile/Builds/corpobase/luzia'; os.makedirs(SAI, exist_ok=True); FONTE = open('D:/19 - Zeldexile/Tools/Anahi/a31_formas.py', encoding='utf-8').read(); CORTE = 'GR = 15.; Jt'
def quadrado(Q):
    """Q.T @ Q de uma matriz quase toda vazia"""
    r, c = np.nonzero(Q); q = np.bincount(r, minlength=len(Q)); m = q.max(); k = np.arange(len(r)) - np.repeat(np.cumsum(q) - q, q); C_, V = np.zeros((len(Q), m), int), np.zeros((len(Q), m)); C_[r, k], V[r, k] = c, Q[r, c]
    nq = Q.shape[1]; return np.bincount((C_[:, :, None] * nq + C_[:, None, :]).ravel(), (V[:, :, None] * V[:, None, :]).ravel(), nq * nq).reshape(nq, nq)
# a mesma conta, com a inversa guardada: as 54 formas saem em segundos
for de, para in (("Q = L / np.sqrt(ar[toca])[:, None]; K = Q.T @ Q + 1e-3 * np.abs(np.diag(Q.T @ Q)).mean() * 0;", "K = quadrado(L / np.sqrt(ar[toca])[:, None]);"), ("C = np.linalg.cholesky(K[np.ix_(f, f)] + np.eye(len(f)) * 1e-9 * np.trace(K) / len(K))", "C = np.linalg.inv(K[np.ix_(f, f)] + np.eye(len(f)) * 1e-9 * np.trace(K) / len(K))"), ("y = np.linalg.solve(C, b); D[li] = np.linalg.solve(C.T, y); return D", "D[li] = C @ b; return D")): assert FONTE.count(de) == 1, de; FONTE = FONTE.replace(de, para)
assert FONTE.count(CORTE) == 1; g = {'__name__': 'a31', 'quadrado': quadrado}; exec(compile(FONTE.split(CORTE)[0], 'a31_formas.py', 'exec'), g)
X0, F, rot, par, S, T, CG, R, mm, n = [g[k] for k in ('X', 'F', 'rot', 'par', 'S', 'T', 'CG', 'R', 'mm', 'n')]; z = dict(np.load(DELA + '/a30.npz')); ss = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(v, float) - a) / (b - a), 0, 1))
gola = g['gola']; livre = ss(.03, .11, gola)                      # 0 no anel do pescoço
# ---------------------------------------------------------------- pálpebras: amendoada e mais redonda, canto de fora sem subir, um pouco mais baixa que a da Anahí
xz0, kx, ec, eb = g['xz0'], g['kx'], g['ecima'], g['ebaixo']; f = np.clip((kx - kx.min()) / np.ptp(kx), 0, 1)
alvo = xz0.copy(); alvo[:, 1] += -.015 * ss(.35, 1., f) + np.where(ec, -.010 * np.sin(np.pi * f) ** .8, 0) + np.where(eb, .007 * np.sin(np.pi * np.clip((f - .35) / .65, 0, 1)), 0); alvo[:, 0] += .008 * ss(.55, 1., f)
De = g['palpebra'](alvo); D = De + g['espelha'](De)
# ---------------------------------------------------------------- lábios cheios, boca um pouco mais larga
L, sg, a, up, lo, cam, sL, canto = g['L'], np.sign(g['sL']), np.abs(g['sL']), g['cimaL'] > 0, g['cimaL'] < 0, g['cam'], g['sL'], g['canto']; fora = np.clip((cam - 3) / 3, 0, 1); meio = 1 - canto
arco = 1 - .42 * np.exp(-(sL / .16) ** 2)                          # o arco do cupido
D += g['boca'](L(sg * a * .015, -(.010 + .013 * np.sin(np.pi * fora) + .005 * fora) * meio, np.where(up, .0185 * fora * arco, -.0225 * fora) * meio))
X = X0 + D
# ---------------------------------------------------------------- o resto: manchas suaves (centro, raio, deslocamento), dos dois lados
def mancha(c, r, d, mascara=1.):
    global X
    for l in (1, -1): X = X + (np.exp(-((((X0 - np.array(c) * [l, 1, 1]) / np.array(r)) ** 2).sum(1))) * mascara)[:, None] * np.array(d, float) * [l, 1, 1]
olho = np.where((rot >= 1) & (rot <= 11), ss(5, 11, rot), 1.) * (1 - .0 * a); lab = np.where((rot >= 20) & (rot < 32), ss(24, 31, rot) * .55 + .45, 1.); pele = olho * livre
x, y, h = X0.T; ax = np.abs(x)
# mandíbula larga e macia, queixo redondo: a largura cresce de cima para baixo sem degrau
larg = (.035 + .100 * ss(.12, -.06, h) + .120 * ss(-.06, -.19, h)) * ss(.22, .10, h); X[:, 0] += x * larg * pele * (1 - ss(-.02, .22, y)) * lab
X[:, 2] += (-.010 * (1 - ss(.05, .16, ax)) + .012 * np.exp(-((ax - .13) / .06) ** 2) * 0) * np.exp(-((h + .20) / .05) ** 2) * (y < -.15) * livre
# maçãs cheias, altas
mancha((.235, -.375, .070), (.105, .16, .080), (.012, -.020, .008), pele)
# nariz: raiz mais baixa, ponta redonda e asas largas
nz = (rot == 0) * livre
X[:, 1] += .012 * np.exp(-((h - .235) / .070) ** 2 - (x / .050) ** 2) * (y < -.2) * nz
X[:, 0] += np.sign(x) * (.0100 * np.exp(-((h - .094) / .030) ** 2) * np.exp(-((ax - .040) / .026) ** 2) + .006 * np.exp(-((h - .135) / .05) ** 2) * np.exp(-((ax - .032) / .026) ** 2)) * (y < -.3) * nz
mancha((.045, -.500, .096), (.020, .050, .020), (.002, -.0080, .002), nz)
X[:, 1] += -.006 * np.exp(-((h - .100) / .030) ** 2 - (x / .034) ** 2) * (y < -.3) * nz; X[:, 2] += .006 * np.exp(-((h - .085) / .030) ** 2 - (x / .030) ** 2) * (y < -.3) * nz
# testa redonda e têmporas cheias
mancha((.0, -.36, .47), (.26, .22, .13), (0, -.007, 0), pele); mancha((.33, -.22, .33), (.09, .16, .13), (.010, -.004, 0), pele)
# a mudança (não a forma) se alisa: nenhuma prega nasce entre uma mancha e outra
I, J, D = g['I'], g['J'], X - X0; gr = np.maximum(np.bincount(I, minlength=n), 1)[:, None]; solta = ((rot == 0) | (rot >= 29))[:, None] * .5
for _ in range(14): D = D + solta * (np.stack([np.bincount(I, D[J, c], n) for c in range(3)], 1) / gr - D)
sob = ((np.exp(-((h - .045) / .045) ** 2 - (ax / .20) ** 2) > .25) & (y < -.25) & ((rot == 0) | (rot >= 27)))[:, None] * .5       # entre o nariz e o lábio, bem liso
for _ in range(90): D = D + sob * (np.stack([np.bincount(I, D[J, c], n) for c in range(3)], 1) / gr - D)
X = X0 + D
X = X0 + (.5 * (X - X0 + (X - X0)[par] * [-1, 1, 1])) * livre[:, None]; assert np.abs((X - X0)[gola < .02]).max() < 1e-9
# a pálpebra continua por cima do globo
k = np.nonzero((rot >= 4) & (rot <= 11))[0]
for l in (1, -1): v = X[k] - CG * [l, 1, 1]; d = np.linalg.norm(v, axis=1); X[k] += v / d[:, None] * np.clip(R + 1.25 * mm - d, 0, .02)[:, None]
# a prateleira que a boca da Anahí tem acima do lábio se desfaz, dos dois lados do sulco
k = ss(0, .5, np.exp(-((h - .035) / .030) ** 2 - (ax / .17) ** 2)) * (y < -.25) * ((rot == 0) | (rot >= 30)) * (1 - ss(.060, .072, h) * (ax < .07)); 
for _ in range(60): X = X + (.5 * k)[:, None] * (np.stack([np.bincount(I, X[J, c], n) for c in range(3)], 1) / gr - X)
# ---------------------------------------------------------------- dentro da boca: o saco nasce na borda nova; dentes e língua acompanham um pouco
NM = g['NM']; aro = np.r_[g['BE'][0], g['BD'][0][::-1][1:-1]]; NR = len(aro); un = g['un']; XS = un(z['X_saco']); tf = np.r_[np.repeat([0, .3, .6, .85, 1.], NR), 1.]; ia = np.r_[np.tile(np.arange(NR), 5), 0]; XS = XS + (X - X0)[aro][ia] * ((1 - tf) ** 1.2)[:, None]; XS[:NR] = X[aro]
re = lambda P: P * S + T
def arcada(P, larg):
    """a arcada da Anahí, rasa e mais larga: com o rosto de lado, a fileira de dentes chega ao outro canto da boca em vez de sumir na metade"""
    P = un(P); t = np.arcsin(np.clip(P[:, 0] / larg, -1, 1) * math.sin(1.25)) / 1.25
    return re(np.stack([P[:, 0] * 1.24, P[:, 1] + .004 - .70 * .135 * (1 - np.cos(t * 1.25)) / (1 - math.cos(1.25)), P[:, 2]], 1))
z.update(X=re(X), X_saco=re(XS), X_dentes_cima=arcada(z['X_dentes_cima'], .082), X_dentes_baixo=arcada(z['X_dentes_baixo'], .076)); np.savez(SAI + '/a30.npz', **z)
print('[lz10] pele esculpida: maior mudança %.1f mm, média do rosto %.1f mm' % (np.linalg.norm(X - X0, axis=1).max() / mm, np.linalg.norm(X - X0, axis=1)[(y < -.2)].mean() / mm))
if 'so' in sys.argv: sys.exit()                                  # só a pele, para conferir a forma
# ---------------------------------------------------------------- as formas, sobre o rosto dela
trocas = {
    "BX = np.array([.090, .122, .158, .198, .240, .282, .318]); BZ = np.array([.3925, .3985, .4040, .4085, .4100, .4060, .3960]); BH = np.array([.0062, .0082, .0084, .0076, .0062, .0042, .0006])":
    "BX = np.array([.078, .114, .154, .198, .243, .288, .328]); BZ = np.array([.3960, .4040, .4105, .4140, .4120, .4030, .3870]); BH = np.array([.0085, .0128, .0136, .0124, .0100, .0066, .0010])",
    # os cílios dela: traço cheio no meio e cauda curta, sem o bico de gata
    "[.0045, .0085, .0150, .0235, .0295, .0310, .0170]": "[.0050, .0100, .0180, .0245, .0270, .0255, .0130]",
    "fio(MS - 1.0, .0300, (1, -.10, .26), .040, (.0, .15, .30), 0, .005)": "fio(MS - 1.0, .0220, (1, -.10, .02), .022, (.0, .15, .22), 0, .003)"}
for de, para in trocas.items(): assert FONTE.count(de) == 1, de; FONTE = FONTE.replace(de, para)
A.OUT = SAI; exec(compile(FONTE, 'a31_formas.py', 'exec'), {'__name__': 'a31', 'quadrado': quadrado})
