"""a53: mechas próprias (franja, costeletas, frente, ombro e a queda das costas), ossos em cadeia, pesos, UV e tinta por vértice do cabelo. Lê a52.npz e a40.blend; sai a53.blend e
a53.json (cadeias, colisores). As mechas são fitas finas de ponta comprida, não tubos: é o que deixa o cabelo leve. A franja e as costeletas são fios soltos rentes à pele, com vãos
entre as pontas; nas costas, mechas largas que se cobrem como telhas e acabam em ponta, cada uma com a sua cadeia de ossos."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, an_campo as AC, bpy, json, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
t0 = time.time()
def diz(*a): print('[a53]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
sv = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a40.blend'); O = bpy.data.objects; arm = O['Anahi']
XH, FH = np.load(A.OUT + '/a52.npz')['X'], np.load(A.OUT + '/a52.npz')['F']; nH = len(XH)
def bvh(objs):
    P, F, n = [], [], 0
    for o in objs: x = U.co(O[o]); P.append(x); F.append(U.tris(O[o])[0] + n); n += len(x)
    P, F = np.vstack(P), np.vstack(F); return BVHTree.FromPolygons(P.tolist(), F.tolist()), P, F
vestida, PV, FV = bvh(['Anahi_Corpo', 'Anahi_Camisa', 'Anahi_Calca', 'Anahi_Rosto'])
def afasta(p, folga, olha=None):
    """olha: para onde o dorso da mecha olha ali. A barra da camisa e a boca das mangas têm uma aba virada para dentro: um ponto solto no ar atrás delas tinha a aba
    como face mais próxima, era dado como dentro da roupa e puxado até ela (a mecha do ombro ia parar ao lado da cintura, e as pontas das costas iam para baixo da
    barra). Dentro só vale se, saindo pelo dorso, o ponto fura o pano de dentro para fora; e, se a face mais próxima é a aba, sai por onde o dorso aponta"""
    for _ in range(4):
        q, nn, _, d = vestida.find_nearest(Vector(p)); q, nn = np.array(q), np.array(nn); s = (p - q) @ nn; dd = d if s >= 0 else -d
        if dd < 0 and olha is not None:
            h, hn, _, _ = vestida.ray_cast(Vector(p), Vector(olha), .06)
            if h is None or np.array(hn) @ olha <= 0: dd = d
            elif nn @ olha < -.3: p = np.array(h) + olha * folga; continue
        if dd >= folga: break
        v = (p - q) / d if d > 1e-5 and dd >= 0 else (nn if d <= 1e-5 else (q - p) / d); p = p + v * (folga - dd)
    return p
# ================= mechas próprias
MX, MF, MUV, MS, MCH, MND, MXL, MTI, MAF = [], [], [], [], [], [], [], [], []; base = 0; CEN = {}
def mecha(nome, G, N, hw, ht, lados=12, voltas=34, u0=.0, cad=None, curva=7., folga=.007, livre_acima=1.43, vinco=.10, afina=.30, bico=.62, nasce=.055, v0=1.62, xl=0., brota=.5, tinta=-1.):
    """G: pontos da linha do meio; N: para onde olha o dorso em cada um; hw/ht: meia largura e meia espessura em cada um.
    afina: a parte do comprimento em que a ponta afina, e bico a curva disso (1 = ponta reta e comprida); nasce: em quantos metros a raiz ganha a largura, e brota a curva disso (acima de 1 a raiz abre em bico); xl: por onde a mecha se prende (franja);
    tinta: o vermelho da tinta em toda ela (1: fio fino, mais claro e de traço fino; 0: forro, escuro); -1 deixa clarear só a ponta."""
    global base
    G, N, hw, ht = [np.array(k, float) for k in (G, N, hw, ht)]; s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(G, axis=0), axis=1))]; t = s[-1] * (1 - (1 - np.linspace(0, 1, voltas)) ** 1.15); L = lambda V: np.stack([AC.liso(t, s, V[:, j]) for j in range(V.shape[1])], 1)
    P = L(G); N0 = L(N); W = L(hw[:, None])[:, 0]; H = L(ht[:, None])[:, 0]; ponta = np.clip((s[-1] - t) / (s[-1] * afina), 0, 1) ** bico; raiz = np.clip(t / nasce, .02, 1) ** brota; W, H = W * ponta * raiz, H * np.sqrt(ponta) * raiz
    th = np.linspace(0, 2 * np.pi, lados, endpoint=False); ca, sa = np.cos(th), np.sin(th); a = np.sign(ca) * np.abs(ca) ** .85; b = sa * (1 - .30 * ca * ca) - vinco * np.exp(-((a - .25) / .14) ** 2) * (sa > .1); des = np.zeros_like(P); P0 = P.copy()
    for volta in range(7):
        P = P0 + des; T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1)[:, None]; NN = N0 - (N0 * T).sum(1)[:, None] * T; NN /= np.linalg.norm(NN, axis=1)[:, None]; B = np.cross(T, NN)
        V = P[:, None] + B[:, None] * (a[None] * W[:, None])[..., None] + NN[:, None] * (b[None] * H[:, None] - curva * (a[None] * W[:, None]) ** 2)[..., None]
        if volta == 6: break
        # o dorso inteiro fora da roupa: cada volta de lados anda o que a pior quina pede
        for i in range(voltas):
            if P[i, 2] > livre_acima: continue
            pior = np.zeros(3)
            for v in V[i, ::2]:
                q = afasta(v, folga, NN[i]) - v
                if np.linalg.norm(q) > np.linalg.norm(pior): pior = q
            des[i] += pior
        for _ in range(5 if volta < 5 else 3): des[1:-1] = .5 * des[1:-1] + .25 * (des[2:] + des[:-2]); des[-1] = .5 * des[-1] + .5 * des[-2]
    V = V[:-1].reshape(-1, 3); m = voltas - 1; V = np.vstack([V, P[-1], P[0]]); f = []
    i, j = [k.ravel() for k in np.mgrid[0:m - 1, 0:lados]]; p, q, r, s_ = i * lados + j, i * lados + (j + 1) % lados, (i + 1) * lados + (j + 1) % lados, (i + 1) * lados + j; f = [np.stack([p, s_, r], 1), np.stack([p, r, q], 1)]; j = np.arange(lados); f += [np.stack([(m - 1) * lados + j, np.full(lados, m * lados), (m - 1) * lados + (j + 1) % lados], 1), np.stack([(j + 1) % lados, np.full(lados, m * lados + 1), j], 1)]; f = np.concatenate(f)
    vol = np.einsum('ij,ij->', V[f[:, 0]], np.cross(V[f[:, 1]], V[f[:, 2]])); f = f if vol > 0 else f[:, ::-1]; al = np.r_[np.repeat(t[:-1], lados), t[-1], 0]; la = np.r_[(a[None] * W[:-1, None]).ravel(), 0, 0]
    MX.append(V); MF.append(f + base); MUV.append(np.stack([u0 + la / .62, v0 - al / 1.0], 1)); MS.append(al / s[-1]); MCH.append(np.full(len(V), -1 if cad is None else cad)); MND.append(np.vstack([np.repeat(NN[:-1], lados, 0), NN[-1:], NN[:1]])); MXL.append(np.full(len(V), xl)); MTI.append(np.full(len(V), tinta)); MAF.append(np.full(len(V), afina)); base += len(V); return P, np.stack([np.interp(s, t, P[:, j]) for j in range(3)], 1)
def desfaz():
    """tira a última mecha feita, para refazê-la"""
    global base
    base -= len(MX.pop()); [k.pop() for k in (MF, MUV, MS, MCH, MND, MXL, MTI, MAF)]
nomes_cad = {}
for lado, l in (('E', 1), ('D', -1)):
    k = lambda pts: [(x * l, y, z) for x, y, z in pts]; r = 0 if l > 0 else .006      # os dois lados não são espelho exato
    prin = [(.0790, -.024, 1.585), (.0865, -.029, 1.535), (.0930, -.031, 1.480), (.0930, -.031, 1.425), (.0880, -.042, 1.382), (.0880, -.068, 1.340), (.0935, -.098, 1.300), (.1000, -.119, 1.260), (.1035, -.127, 1.222), (.0960, -.131, 1.190 - r), (.0760, -.134, 1.166 - r)]; nor = [(1, -.25, .1), (1, -.3, .05), (1, -.35, 0), (1, -.5, 0), (.9, -.8, .1), (.7, -1, .4), (.55, -1, .45), (.45, -1, .25), (.35, -1, .05), (.2, -1, 0), (0, -1, 0)]
    CEN['Frente' + lado], dd = mecha('p' + lado, k(prin), k(nor), [.013, .0165, .018, .018, .017, .016, .015, .014, .012, .009, .006], [.0035, .0045, .005, .005, .005, .005, .0048, .0045, .004, .0032, .0024], lados=12, voltas=44, u0=.31 * l, cad=100 + (l < 0), afina=.30, bico=.66)
    # as três companheiras nascem dentro da principal e só se soltam dela perto da ponta: afastadas dela por inteiro, de três quartos sobrava entre as duas uma
    # fresta de 3 mm ao longo de todo o comprimento, e a camisa aparecia nela em risco tracejado
    d = dd * [l, 1, 1]; fino = d + [-.0105, -.012, 0]; fino[:2] += [.006, .0, 0]; fino = np.vstack([fino[:8], fino[7] + [-.0050, -.012, -.030 + r], fino[7] + [-.0165, -.015, -.056 + r]])
    CEN['Fio' + lado], _ = mecha('f' + lado, k(fino), k(nor[:10]), [.0065, .008, .009, .0088, .0085, .008, .0075, .0065, .005, .003], [.0024, .003, .0033, .0033, .0033, .0033, .003, .0028, .0024, .002], lados=8, voltas=36, u0=.24 * l, cad=102 + (l < 0), curva=10, afina=.42, bico=.8)
    fora = np.vstack([d[:7] + [.0045, .0215, 0], d[6] + [.0225, .010, -.034], d[6] + [.0285, -.004, -.066 - r], d[6] + [.0245, -.012, -.097 - r]]); mecha('o' + lado, k(fora), k(nor[:10]), [.008, .0105, .0115, .011, .0105, .0095, .0085, .007, .005, .003], [.003, .0038, .004, .004, .004, .0036, .0034, .003, .0025, .002], lados=8, voltas=36, u0=.38 * l, cad=100 + (l < 0), curva=10, afina=.42, bico=.8)
    solto = np.vstack([d[:6] + [-.002, -.0165, 0], d[5] + [-.0060, -.030, -.026], d[5] + [-.0080, -.040, -.052 + r], d[5] + [-.0120, -.046, -.074 + r]]); mecha('s' + lado, k(solto), k(nor[:9]), [.0035, .0045, .005, .0048, .0044, .004, .0035, .0028, .002], [.0018, .0022, .0024, .0024, .0024, .0022, .002, .0018, .0015], lados=6, voltas=30, u0=.20 * l, cad=102 + (l < 0), curva=0, afina=.5, bico=.85, tinta=.55)      # (todo claro, 1, lia-se como um arame lilás solto ao lado do rosto)
    # do lado da cabeça para trás do ombro, pela beirada da folha das costas: cobrem a emenda onde o cabelo encostava na camisa
    omb = [(.094, -.002, 1.560), (.1050, .002, 1.500), (.1155, .011, 1.445), (.1240, .031, 1.400), (.1300, .056, 1.352), (.1350, .075, 1.300), (.1375, .087, 1.245), (.1375, .095, 1.190), (.1345, .101, 1.135), (.1295, .106, 1.085), (.1235, .110, 1.045 + r), (.1170, .113, 1.012 + r)]; no = [(1, .0, .1), (1, .05, 0), (1, .1, 0), (1, .2, .1), (1, .3, .25), (1, .5, .3), (1, .7, .2), (1, .9, .1), (1, 1, .1), (1, 1, 0), (1, 1, 0), (1, 1, 0)]
    mecha('b' + lado, k(omb), k(no), [.018, .024, .026, .025, .023, .021, .019, .017, .015, .013, .010, .006], [.004, .005, .0056, .0056, .005, .005, .005, .0045, .0045, .004, .0032, .0025], lados=12, voltas=46, u0=.44 * l, folga=.006, afina=.28, bico=.64)
    # (a companheira encosta na mecha do ombro: 1 cm para fora dela, ficava entre as duas um vão de 2 mm, que de três quartos saía em risco tracejado)
    f2 = np.array(omb) + [.0055, -.014, 0]; f2 = np.vstack([f2[1:9], [.1420, .090, 1.145], [.1400, .094, 1.105 - r], [.1365, .098, 1.070 - r]]); mecha('c' + lado, k(f2), k(no[1:12]), [.006, .008, .009, .009, .008, .008, .007, .007, .006, .005, .003], [.0024, .003, .003, .003, .003, .003, .003, .0026, .0024, .002, .0015], lados=8, voltas=40, u0=.41 * l, curva=0, folga=.006, afina=.45, bico=.8)
# ================= franja e costeletas: fios finos e soltos, rentes à pele (a52 tirou a placa do modelo)
capa = BVHTree.FromPolygons(XH.tolist(), FH.tolist()); pele = BVHTree.FromPolygons(U.co(O['Anahi_Rosto']).tolist(), U.tris(O['Anahi_Rosto'])[0].tolist())
def toca(o, d):
    """onde um raio vindo de fora toca primeiro o cabelo ou a pele"""
    r = [h for h in (b.ray_cast(Vector(o), Vector(d), 1.) for b in (capa, pele)) if h[0] is not None]; return np.array(min(r, key=lambda h: h[3])[0]) if r else None
def cai(pts, lado, folga, volta=.22):
    """pts de cima para baixo. lado 0: (x, z), o fio encosta na testa pela frente; lado ±1: (y, z), encosta na têmpora por fora.
    Fio pendurado não volta para dentro mais que `volta` por metro de queda: passa reto pela beirada de onde nasce."""
    G = []
    for i, (a, z_) in enumerate(pts):
        if lado == 0:
            q = toca((a, -.45, z_), (0, 1, 0)); assert q is not None or G, ('a mecha nasce fora da cabeça', a, z_); p = np.array([a, (q[1] if q is not None else G[-1][1] + folga[i]) - folga[i], z_])
            if G: p[1] = min(p[1], G[-1][1] + volta * (G[-1][2] - z_))
        else:
            q = toca((.45 * lado, a, z_), (-lado, 0, 0)); e = (abs(q[0]) if q is not None else abs(G[-1][0]) - folga[i]) + folga[i]
            if G: e = max(e, abs(G[-1][0]) - volta * (G[-1][2] - z_))
            p = np.array([lado * e, a, z_])
        G.append(p)
    # o fio cai esticado: passa por cima dos degraus (a beirada do cabelo, a sobrancelha) em vez de copiar cada um, senão a mecha sai ondulada
    G = np.array(G); eixo = 1 if lado == 0 else 0; sinal = -1. if lado == 0 else float(lado); h = G[:, eixo] * sinal; casco = []
    for i in range(len(G)):
        while len(casco) > 1 and (h[casco[-1]] - h[casco[-2]]) * (G[i, 2] - G[casco[-2], 2]) >= (h[i] - h[casco[-2]]) * (G[casco[-1], 2] - G[casco[-2], 2]): casco.pop()
        casco.append(i)
    G[:, eixo] = np.interp(-G[:, 2], -G[casco, 2], h[casco]) * sinal
    return G
# franja: duas camadas de mechas de ponta inclinada, a de baixo (camada 0) meia mecha para o lado da de cima (camada 1) e 3 mm mais curta. Cada ponta de baixo
# cai no meio do entalhe entre duas de cima, e a pele só aparece em entalhes de 4 a 5 mm. As de cima são telhas: cada uma pousa uma beira na vizinha e deixa a
# outra junto da camada de baixo, e o risco que separa duas mechas é o degrau entre elas (com uma fresta entre as duas via-se a pele de três quartos). Cada mecha: x da linha da ponta na raiz e na ponta, z da ponta, quanto ela se estende para -x e
# para +x vista de frente, camada, a parte do comprimento em que afina e a curva do bico.
# A barra fica na altura das sobrancelhas (1,557 a 1,562), não sobre os olhos. O olho é fundo: a franja pende 2 cm à frente dele, e a câmera do jogo, que olha
# 18 graus de cima, vê a barra 7 mm mais baixa do que ela está. Com as pontas a 1,552 (o desenho anterior) essa câmera via meio olho tapado, e o olho inteiro
# quando ela baixava a cabeça; de 1,560 para cima, os olhos ficam inteiros até 40 graus. A barra sobe sobre o meio de cada olho, desce num tufo entre os dois até
# o alto do nariz e numa mecha por fora do canto de cada um; cada lado varre para a sua têmpora.
# As mechas são fitas de 1,5 mm deitadas sobre a superfície (o dorso segue o cabelo e a testa que estão por baixo), a 3 a 6 mm da pele: lâminas de 4 mm de
# grossura a 9 mm da testa eram uma viseira de perfil e, vistas do alto, uma fileira de tábuas. A raiz fica enterrada no alto da cabeça e sai dele rasa, fina e
# já com a largura inteira: saindo aos poucos, cada raiz era uma língua redonda pousada no cabelo.
# (o alto da cabeça estreita para os lados: de 5 cm do meio para fora, uma raiz no alto ficava na parede do lado da cabeça, longe da testa; ali a mecha nasce
# mais baixo, no canto da testa, e as fitas da têmpora nascem atrás dela)
nasce_em = lambda x: float(np.interp(abs(x), [0, .03, .045, .052, .058, .064, .070], [1.674, 1.670, 1.660, 1.651, 1.643, 1.635, 1.627]))
# (quanto a testa vira de lado em cada distância do meio, medido na pele entre a beira do cabelo e a sobrancelha. Com as fitas menos viradas do que ela, 10 graus
# a menos a 3 cm do meio, cada uma ficava com a beira de fora 3 mm à frente da beira da vizinha: de três quartos via-se por esses degraus a camada de baixo, e
# pelos degraus dela a pele)
de_lado = lambda x: np.radians(np.interp(np.abs(x), [0, .008, .016, .024, .032, .040, .048, .056, .064, .072], [0, 5, 12, 19, 26.5, 34, 40, 46.5, 55, 68]))               # quanto a testa já virou para o lado em cada x
MEIO = np.array([0, -.02, 1.60])
def perto(p):
    """o ponto mais próximo do cabelo ou da pele, a normal ali (para fora) e a distância com sinal, medida nessa normal"""
    q, n_, _, d = min((h for h in (b.find_nearest(Vector(p)) for b in (capa, pele)) if h[0] is not None), key=lambda h: h[3]); q, n_ = np.array(q), np.array(n_); n_ = n_ if n_ @ (p - MEIO) > 0 else -n_; return q, n_, (p - q) @ n_
def a_vista(c):
    """o ponto está fora do cabelo e da pele: à frente de onde os toca um raio de frente, ou por fora de onde os toca um raio de lado, e a mais de 0,4 mm do cabelo"""
    if np.linalg.norm(c - np.array(capa.find_nearest(Vector(c))[0])) <= .0004: return False
    l = 1. if c[0] >= 0 else -1.; f = toca((c[0], -.45, c[2]), (0, 1, 0)); d = toca((.45 * l, c[1], c[2]), (-l, 0, 0)); return f is None or f[1] > c[1] or d is None or abs(d[0]) < abs(c[0])
def assenta(sobre, nome, G, N, hw, ht, telha=False, entre=.0006, **k):
    """faz a mecha e, onde ela está à vista e abaixo das que já estão feitas (a árvore `sobre`), levanta-a pelo dorso e refaz: assentadas cada uma por si, duas fitas
    trocavam de lugar em manchas de borda rasgada, e a de baixo saía pela fresta entre duas de cima. Mede vértice a vértice, por um raio que desce pelo dorso, e
    triângulo a triângulo; dentro do cabelo, na raiz, podem cruzar-se. `entre` é a folga que fica entre uma e outra (com 0,3 mm, balançando, a de baixo aparecia).
    Com `telha`, levanta só a beira que tem outra por baixo, inclinando a fita, e a outra beira fica onde estava, junto da pele: é assim que se cobrem as fitas do
    lado da cabeça. Levantadas por inteiro, cada uma ficava um degrau acima da anterior (a quarta, a 19 mm da cabeça), e de frente, por baixo da beira de cada
    degrau, via-se a pele"""
    G, N, hw, ht = [np.array(v, float) for v in (G, N, hw, ht)]
    if len(G) < 24:      # pontos bastantes para levantar só onde falta
        s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(G, axis=0), axis=1))]; t_ = np.linspace(0, s[-1], 24); G, N = [np.stack([AC.liso(t_, s, V[:, j]) for j in range(3)], 1) for V in (G, N)]; hw, ht = [AC.liso(t_, s, v) for v in (hw, ht)]
    for volta in range(16):
        r = mecha(nome, G, N, hw, ht, **k)
        if sobre is None: break
        V_, f_ = MX[-1], MF[-1] - (base - len(MX[-1])); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(G, axis=0), axis=1))]; u = s / s[-1]; passo = np.gradient(u); fora = np.array([a_vista(v) for v in V_])
        la = (MUV[-1][:, 0] - k.get('u0', 0.)) * .62 if telha else np.zeros(len(V_)); sobe = np.zeros((3, len(G)))      # quanto pedem o meio da fita, uma beira e a outra
        def pede(a0, a1, w, quanto):
            q = (u >= a0 - 1.5 * passo) & (u <= a1 + 1.5 * passo); j = 0 if abs(w) < 5e-4 else 1 if w > 0 else 2; sobe[j][q] = np.maximum(sobe[j][q], quanto)
        for v_, n_, a_, fo, w_ in zip(V_, MND[-1], MS[-1], fora, la):
            if not fo: continue
            h = sobre.ray_cast(Vector(v_ + n_ * .006), Vector(-n_), .012)      # (o que passa a mais de 6 mm acima não é camada de baixo: é outra mecha, mais de fora)
            if h[0] is not None and .006 - h[3] + entre > 0: pede(a_, a_, w_, .006 - h[3] + entre)
        for ia in {ia for ia, _ in BVHTree.FromPolygons(V_.tolist(), f_.tolist()).overlap(sobre)}:
            if fora[f_[ia]].any(): pede(MS[-1][f_[ia]].min(), MS[-1][f_[ia]].max(), la[f_[ia]].mean(), .00025)
        if sobe.max() < 1e-5: break
        if volta == 15: diz('AVISO: a mecha %s ainda cruza as de baixo (%.2f mm)' % (nome, sobe.max() * 1000)); break
        for j in range(3):
            for _ in range(2): sobe[j][1:-1] = np.maximum(sobe[j][1:-1], .5 * sobe[j][1:-1] + .25 * (sobe[j][2:] + sobe[j][:-2]))
        T = np.gradient(G, axis=0); T /= np.linalg.norm(T, axis=1)[:, None]; NN = N - (N * T).sum(1)[:, None] * T; NN /= np.linalg.norm(NN, axis=1)[:, None]
        if telha:
            W = np.array([max(.003, np.abs(la[np.abs(MS[-1] - a_) <= 1.5 * p_]).max(initial=0)) for a_, p_ in zip(u, passo)]); a, b = np.maximum(sobe[1], sobe[0]), np.maximum(sobe[2], sobe[0])
            G = G + NN * (.5 * (a + b))[:, None]; N = NN - np.cross(T, NN) * np.clip(.5 * (a - b) / W, -.6, .6)[:, None]
        else: G = G + NN * sobe[0][:, None]; N = NN
        desfaz()
    return r
def dorso(G, xs):
    """para onde olha o dorso da fita em cada ponto: metade a superfície que está por baixo, alisada ao longo do fio, metade o quanto a testa virou de lado ali"""
    N = np.array([perto(p)[1] for p in G])
    for _ in range(8): N[1:-1] = .5 * N[1:-1] + .25 * (N[2:] + N[:-2])
    N /= np.linalg.norm(N, axis=1)[:, None]; a = de_lado(xs) * np.sign(xs); N = .5 * N + .5 * np.stack([np.sin(a), -np.cos(a), np.full(len(a), .2)], 1); return N / np.linalg.norm(N, axis=1)[:, None]
CIMA = [(-.0655, -.0668, 1.5490, .0012, .0095, 1, .26, .85), (-.0552, -.0557, 1.5610, .0020, .0110, 1.35, .10, .88), (-.0425, -.0428, 1.5650, .0022, .0095, 1, .09, .90), (-.0315, -.0318, 1.5632, .0018, .0100, 1.35, .10, .88), (-.0200, -.0203, 1.5596, .0016, .0088, 1, .11, .88),
        (-.0002, .0002, 1.5470, .0105, .0010, 1.35, .25, .82), (.0000, .0008, 1.5445, .0010, .0095, 1.7, .27, .82),
        (.0198, .0201, 1.5600, .0090, .0016, 1, .11, .88), (.0318, .0321, 1.5636, .0102, .0018, 1.35, .10, .88), (.0430, .0433, 1.5656, .0096, .0022, 1, .09, .90), (.0556, .0561, 1.5606, .0108, .0020, 1.35, .10, .88), (.0660, .0673, 1.5486, .0095, .0012, 1, .26, .85)]
# (em cada camada as mechas alternam meia camada, -0,4 e 0 em baixo, 1 e 1,35 em cima, e cobrem-se como telhas: vizinhas na mesma altura, lado a lado, cruzavam-se
# pelas beiras onde a testa vira, e sobrepostas eram duas superfícies no mesmo lugar, que cintilavam)
BAIXO = [(-.0610, -.0614, 1.5585, .0018, .0100, 0, .085, .90), (-.0493, -.0496, 1.5660, .0018, .0100, -.4, .08, .90), (-.0373, -.0376, 1.5672, .0020, .0100, 0, .08, .90), (-.0260, -.0263, 1.5645, .0018, .0098, -.4, .085, .90), (-.0148, -.0151, 1.5605, .0016, .0090, 0, .09, .90),
         (.0002, .0003, 1.5530, .0075, .0070, -.4, .16, .85),
         (.0150, .0153, 1.5610, .0092, .0016, 0, .09, .90), (.0260, .0263, 1.5648, .0098, .0018, -.4, .085, .90), (.0376, .0379, 1.5676, .0100, .0020, 0, .08, .90), (.0494, .0497, 1.5664, .0100, .0018, -.4, .08, .90), (.0608, .0612, 1.5580, .0100, .0018, 0, .085, .90)]
FRANJA = CIMA + BAIXO; GUIA = [1, 3, 6, 8, 10]        # as mechas que conduzem os cinco ossos da franja
QF = 1 - (1 - np.linspace(0, 1, 40)) ** 1.25          # mais pontos perto da ponta, onde a fita afina e o meio dela desvia
m0 = len(MX)
def arv(ks):
    """as mechas `ks` numa árvore só (os índices de MF são os da fila inteira de mechas)"""
    ks = list(ks); of = np.cumsum([0] + [len(v) for v in MX]); ini = np.cumsum([0] + [len(MX[k_]) for k_ in ks])
    return BVHTree.FromPolygons(np.vstack([MX[k_] for k_ in ks]).tolist(), np.vstack([MF[k_] - of[k_] + ini[j] for j, k_ in enumerate(ks)]).tolist()) if ks else None
FRJ = [None] * len(FRANJA); feitas = None; nivel = None
for i in sorted(range(len(FRANJA)), key=lambda i: FRANJA[i][5]):      # de baixo para cima: cada camada assenta sobre as que já estão feitas
    xr, xt, zt, wl, wr, cam, AF_, BI_ = FRANJA[i]
    if nivel is not None and cam > nivel + 1e-6: feitas = arv(range(m0, len(MX)))
    nivel = cam; xm = xr + .5 * (wr - wl); ZRF = nasce_em(xm); zs = ZRF + (zt - ZRF) * QF; u = QF.copy(); cheia = np.interp(QF, [0, .10, 1], [.90, 1., 1.])
    rente = float(np.interp(abs(xm), [.045, .066], [1., .82]))      # na têmpora a franja passa por baixo da lâmina do lado: mais rente à pele
    # Reserva espaço para o balanço e para o relevo da sobrancelha levantada.
    fn = ((.0021 + .0010 * cam) * sv(QF, .07, .26) + (.0018 + .0002 * cam) * sv(QF, .45, .85)) * rente; ht = (.0004 + .0004 * sv(QF, .16, .55)) * (1. if cam > .5 else .9)
    for _ in range(2):                                # a linha da ponta é reta: o meio da fita desvia dela a largura que a fita tem de fato em cada altura, medida ao longo dela
        vivo = cheia * np.clip((1 - u) / AF_, 0, 1) ** BI_; xs = xr + (xt - xr) * QF + .5 * (wr - wl) * vivo; G = cai(list(zip(xs, zs)), 0, fn / np.cos(de_lado(xs)))
        # a raiz entra no cabelo pela normal dele (4,5 mm) e sai em 1 cm, já com a largura inteira: baixada só na altura, na têmpora, onde o cabelo é parede, ficava de fora
        nr = np.array([perto(q)[1] for q in G[:14]]); nr = nr.mean(0) / np.linalg.norm(nr.mean(0)); G -= nr * (.0045 * (1 - sv(QF, .02, .11)))[:, None]
        s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(G, axis=0), axis=1))]; u = s / s[-1]
    N = dorso(G, xs); hw = (.5 * (wl + wr) + (.00040 if cam > 1.2 else 0.)) * cheia / np.clip(np.cos(de_lado(xs)), .6, 1)      # a telha de cima cobre a beira das vizinhas
    # a folga de `cai` é medida de frente e só no meio da fita. Aqui, ponto a ponto, no meio e nas beiras, nada fica mais perto do cabelo e da pele do que a
    # folga (no alto da cabeça 2 mm de frente são meio milímetro de altura, e a beirada do cabelo, na testa, furava a fita em manchas). A folga é a distância ao
    # ponto mais próximo, e o empurrão, pelo dorso, é alisado ao longo da fita: medida pela normal do triângulo, que na beirada do cabelo vira de um ponto para o
    # outro, a fita saía aos degraus
    for _ in range(3):
        T = np.gradient(G, axis=0); T /= np.linalg.norm(T, axis=1)[:, None]; B = np.cross(T, N); B /= np.maximum(np.linalg.norm(B, axis=1), 1e-9)[:, None]; sobe = np.zeros(len(G))
        for k in range(len(G)):
            if QF[k] < .16: continue
            for e in (-.85, 0., .85):
                pe = G[k] + e * hw[k] * vivo[k] / cheia[k] * B[k]; h = toca((pe[0], -.45, pe[2]), (0, 1, 0))
                if h is not None and pe[1] > h[1] + .0002: sobe[k] = max(sobe[k], fn[k] + (pe[1] - h[1]) * np.cos(de_lado(pe[0])))      # a beira entrou no cabelo
                else: sobe[k] = max(sobe[k], fn[k] - np.linalg.norm(pe - perto(pe)[0]))
        for _ in range(8): sobe[1:-1] = np.maximum(sobe[1:-1], .5 * sobe[1:-1] + .25 * (sobe[2:] + sobe[:-2]))
        G += N * sobe[:, None]
    FRJ[i], _ = assenta(feitas, 'j%d' % i, G, N, hw, ht, telha=True, lados=8, voltas=30, u0=np.arctan2(xm, -.11) / (2 * np.pi), cad=200, curva=float(np.interp(abs(xm), [0, .03, .06], [6, 8, 11])), livre_acima=0, vinco=0, afina=AF_, bico=BI_, nasce=.010, v0=ZRF,
                         xl=float(np.mean(xs[20:])), tinta=.06 if cam > .5 else 0.)
# costeletas: duas fitas sobre a têmpora, até a maçã do rosto (sem elas sobrava um retângulo de pele entre a franja e o cabelo do lado), uma mecha larga à frente
# da orelha até o queixo, e outra que cobre a beirada do cabelo do lado e desce até o pescoço por baixo da mecha da frente: três pontas na mesma altura, junto do
# queixo, liam-se como serrilha.
# As fitas da têmpora são como as da franja, finas e rentes, nascem na altura das raízes de fora dela e são as telhas seguintes, cada uma mais comprida que a
# anterior. Cobrem-se como telhas de verdade (`telha` em `assenta`): a beira da frente de cada uma pousa 6 mm ou mais sobre a anterior (a primeira sobre a ponta
# de fora da franja, a segunda sobre a primeira, a mecha da orelha sobre a segunda, a de trás sobre a da orelha) e a beira de trás desce até junto da pele. Assim não há
# fresta por onde se veja a pele, nem de frente nem de trás, e a mecha da orelha fica rente à cabeça.
# Cada uma assenta só sobre o que fica por baixo dela: assentando sobre tudo o que já estava feito, subia para passar por cima de outra que nem lhe tocava. A
# segunda já sai do cabelo 0,8 mm acima da primeira: saindo na mesma fundura as duas cruzavam-se na raiz, onde não há como levantar uma.
# A ponta de fora da franja nasce na parede do lado da cabeça e vem em diagonal para o canto da testa nos primeiros 2 cm. As fitas da têmpora fazem o mesmo
# caminho, cada uma 12 mm atrás da anterior: nascidas direto acima de onde pendem, ficavam por baixo dessa diagonal e subiam 15 mm para lhe passar por cima,
# num calombo no alto do canto da testa.
# Por baixo delas, a 1,8 mm da pele, vai um forro de duas fitas finas que só a cabeça leva (cadeia 220 e 221: nenhum osso do cabelo): as fitas balançam com a
# mecha da orelha e destapam a têmpora, e por uma fresta de meio milímetro entre duas telhas, de frente, via-se um risco de pele. Com o forro vê-se cabelo.
# Uma lâmina só, grossa, a 4 mm da pele e nascida mais alto, cruzava as pontas de fora da franja; levantada para passar por cima delas era uma aba solta ao lado
# da testa; e uma chapa reta de 4 cm não acompanha a curva da cabeça: a beira de trás ficava a 8 mm da pele e empurrava a mecha da orelha para fora.
def de_fora(G):
    """para onde olha o dorso de uma fita deitada no lado da cabeça: a superfície que está por baixo, alisada ao longo do fio"""
    N = np.array([perto(q)[1] for q in G])
    for _ in range(8): N[1:-1] = .5 * N[1:-1] + .25 * (N[2:] + N[:-2])
    N[:, 2] = 0; return N / np.linalg.norm(N, axis=1)[:, None]
LAT = {}; franja = list(range(m0, len(MX)))
for lado, l in (('E', 1), ('D', -1)):
    r = 0 if l > 0 else .005; u_ = np.arctan2(l * .08, -.04) / (2 * np.pi); k = dict(cad=210 + (l < 0), curva=8, livre_acima=0, bico=.8); i_ = len(MX)
    for j, (yf, hf, cf) in enumerate(((-.081, .0145, 7), (-.056, .0145, 4))):
        # Na vista de três quartos o forro de trás ainda precisa cobrir o vão entre a costeleta e a orelha.
        G = cai([(yf, 1.623), (yf, 1.613), (yf, 1.603), (yf + .0005, 1.588), (yf + .0012, 1.574 - .022 * j), (yf + .0020, 1.552 + r - .038 * j)], l, [-.003, .0002, .0016, .0019, .0023, .0022])
        mecha('t%d' % j + lado, G, de_fora(G), [hf * .8, hf, hf, hf, hf * .9, hf * .6], [.0004] * 6, lados=8, voltas=14, u0=u_ + (.03 - .05 * j) * l, cad=220 + (l < 0), curva=cf, livre_acima=0, afina=.22, bico=.8, nasce=.006, v0=1.623, tinta=0.)
    c2 = [(-.0640, 1.640), (-.0685, 1.632), (-.0740, 1.624), (-.0790, 1.616), (-.0825, 1.608), (-.0840, 1.600), (-.0840, 1.590), (-.0820, 1.575), (-.0795, 1.555), (-.0775, 1.535 + r)]; G = cai(c2, l, [-.004, .0005, .0018, .0028, .0036, .0041, .0044, .0046, .0050, .0053])
    assenta(arv(franja), 'm' + lado, G, de_fora(G), [.0080, .0090, .0095, .0095, .0095, .0095, .0095, .0090, .0078, .0052], [.0005, .0006, .0007, .0008, .0009, .0010, .0010, .0010, .0010, .0009], telha=True, entre=.0004, lados=8, voltas=26, u0=u_ + .04 * l, afina=.30, nasce=.010, v0=1.640, **dict(k, curva=9, bico=.85))
    c4 = [(-.0520, 1.642), (-.0567, 1.633), (-.0618, 1.624), (-.0668, 1.616), (-.0704, 1.608), (-.0720, 1.600), (-.0720, 1.590), (-.0703, 1.570), (-.0672, 1.545), (-.0638, 1.520), (-.0610, 1.500 + r)]; G = cai(c4, l, [-.0032, .0010, .0026, .0036, .0046, .0051, .0053, .0057, .0062, .0066, .0068])
    assenta(arv(franja + [i_ + 2]), 'k' + lado, G, de_fora(G), [.0090, .0105, .0115, .0115, .0115, .0115, .0115, .0108, .0092, .0068, .0042], [.0005, .0006, .0007, .0008, .0009, .0010, .0010, .0010, .0010, .0010, .0009], telha=True, entre=.0004, lados=8, voltas=26, u0=u_ + .02 * l, afina=.32, nasce=.010, v0=1.642, **dict(k, curva=5, bico=.85))
    c1 = [(-.048, 1.652), (-.052, 1.625), (-.053, 1.590), (-.051, 1.555), (-.047, 1.520), (-.044, 1.490), (-.045, 1.462 - r), (-.049, 1.440 - r)]
    LAT[lado], _ = assenta(arv([i_ + 2, i_ + 3]), 'l' + lado, cai(c1, l, [-.0015, .0040, .0057, .0068, .0072, .0074, .0078, .0080]), [(l, -.35, 0)] * 8, [.013, .017, .0175, .0165, .014, .010, .007, .003], [.0026] * 8, telha=True, lados=8, voltas=24, u0=u_, afina=.50, nasce=.014, v0=1.652, **k)
    c3 = [(-.034, 1.640), (-.032, 1.600), (-.026, 1.560), (-.019, 1.520), (-.016, 1.480), (-.018, 1.450), (-.023, 1.420), (-.029, 1.392 + r)]
    assenta(arv([i_ + 4]), 'n' + lado, cai(c3, l, [-.0015, .0036, .005, .0062, .0065, .0065, .006, .0055]), [(l, -.15, 0)] * 8, [.006, .009, .012, .014, .014, .012, .009, .004], [.0024] * 8, telha=True, lados=8, voltas=26, u0=u_ - .03 * l, afina=.45, nasce=.014, v0=1.640, **k)
    # (o forro antigo, grosso e sobre o canto da testa, cobria o vão entre as lâminas da franja antiga; a franja de fitas rentes não tem esse vão, e ele a furava)
# ================= a queda das costas: a52 deixa a folha de trás acabar na cintura, fina. Daí para baixo o cabelo é feito destas mechas: nascem enterradas na folha
# entre as escápulas e a cintura, cobrem-se como telhas (camada 0 por baixo, 1 por cima) e acabam em ponta, cada uma no seu comprimento e inteira com a sua cadeia de
# ossos, para balançar solta. Entre elas, fios finos. O modelo trazia ali uma barra de fiapos, que de longe cintilava.
z52 = np.load(A.OUT + '/a52.npz'); SD, PONTA, ARCO = z52['SD'], z52['PONTA'], float(z52['ARCO']); hwn = lambda h: np.interp(h, z52['HWZ'], z52['HWX']); COS = {}
def pend(x, z_):
    """até onde o cabelo pendurado chega perto das costas vestidas (a52)"""
    xq, zq, G = z52['xq'], z52['zq'], z52['YQ']; i = int(np.clip(np.searchsorted(xq, x) - 1, 0, len(xq) - 2)); j = int(np.clip(np.searchsorted(zq, z_) - 1, 0, len(zq) - 2)); a = np.clip((x - xq[i]) / (xq[i + 1] - xq[i]), 0, 1); b = np.clip((z_ - zq[j]) / (zq[j + 1] - zq[j]), 0, 1)
    return G[i, j] * (1 - a) * (1 - b) + G[i + 1, j] * a * (1 - b) + G[i, j + 1] * (1 - a) * b + G[i + 1, j + 1] * a * b
def costas(nome, s_, zt, w, camada, c, topo, desvio, afina, bico, onda=0., fase=0., vira=0., sob=False):
    """s_: lugar na folha, de -1 a 1; zt: altura da ponta; w: meia largura; topo: onde nasce; desvio: quanto a ponta foge para o lado; onda e fase: o vaivém ao longo
    dela; vira: quanto a ponta sai (+) ou entra (-); c: a cadeia que a leva; sob: é do forro, rente às costas por baixo das outras, e vai com as duas cadeias
    entre as quais pende (pesos repartidos como os da folha)"""
    zs = np.r_[np.arange(topo, zt + .02, -.03), zt]; q = (topo - zs) / (topo - zt); xs = s_ * hwn(zs) + desvio * sv(q, .45, 1.) + onda * np.sin(2 * np.pi * (1.15 * q + fase)) * sv(q, .12, .45); ys = []
    for x, z_ in zip(xs, zs):
        y = pend(x, z_) + (.0015 if sob else .004)
        for dx in (() if sob else (-.5 * w, 0, .5 * w)):
            h = capa.ray_cast(Vector((x + dx, .9, z_)), Vector((0, -1, 0)), 2.)[0]
            if h is not None: y = max(y, h[1])
        ys.append(y)
    ys = np.array(ys)
    for _ in range(2): ys[1:-1] = .5 * ys[1:-1] + .25 * (ys[2:] + ys[:-2])
    for i in range(1, len(ys)): ys[i] = max(ys[i], ys[i - 1] - .25 * (zs[i - 1] - zs[i]))
    fino = w < .01
    if not sob: ys += -.008 + (.008 + (.0105 if fino else (.0010, .0060)[camada])) * sv(q, 0, .30) + vira * sv(q, .80, 1.) ** 2
    G = np.stack([xs, ys, zs], 1); N = [(2 * ARCO * x, 1, .04) for x in xs]; hw = w * np.interp(q, [0, .25, .7, 1], [.75, 1, 1, .9]); ht = (.0020 if fino else .0022 if sob else .0034) * np.interp(q, [0, .3, 1], [1.1, 1, .7])
    if sob: mecha(nome, G, N, hw, ht, lados=8, voltas=30, u0=np.arctan2(xs[len(xs) // 2], ys[len(xs) // 2] + .01) / (2 * np.pi), cad=None, curva=2., folga=.006, afina=afina, bico=bico, nasce=.10, brota=1., v0=topo, tinta=0.); return
    COS.setdefault(c, []).append(mecha(nome, G, N, hw, ht, lados=6 if fino else 10, voltas=30 if fino else 40, u0=np.arctan2(xs[len(xs) // 2], ys[len(xs) // 2] + .01) / (2 * np.pi), cad=300 + c, curva=0 if fino else 3., folga=.006, afina=afina, bico=bico, nasce=.09 if fino else .16, brota=1.25, v0=topo, tinta=1. if fino else -1.)[0])
# as nove mechas, da direita dela para a esquerda: onde nasce, meia largura, camada, desvio da ponta, quanto do comprimento afina e a curva disso, onda, fase, ponta que vira.
# Largas até perto do fim: afinam só no último quarto, em folha, e cada ponta foge um pouco para um lado, a de fora para fora. Afinando em 40% do comprimento,
# quase em linha reta, eram nove agulhas em serrilha.
QUEDA = [(1.37, .0195, 0, -.007, .28, .60, .0030, .10, .004), (1.32, .0235, 1, .005, .26, .58, .0035, .55, -.003), (1.41, .0210, 0, -.004, .25, .62, .0030, .30, .005), (1.33, .0255, 1, .006, .27, .58, .0040, .80, -.004), (1.42, .0230, 0, .004, .24, .60, .0030, .45, .006),
         (1.31, .0250, 1, -.006, .27, .58, .0040, .15, -.003), (1.40, .0210, 0, .004, .25, .62, .0030, .70, .005), (1.34, .0240, 1, -.005, .26, .58, .0035, .35, -.004), (1.38, .0195, 0, .007, .28, .60, .0030, .90, .004)]
for c, (topo, w, cam, des, af, bi, on, fa, vi) in enumerate(QUEDA): costas('q%d' % c, SD[c], PONTA[c], w, cam, c, topo, des, af, bi, on, fa, vi)
# os fios soltos: lugar na folha, ponta, meia largura, onde nasce e a cadeia que o leva
# (acabam por cima de uma mecha larga, 4 a 6 cm antes da ponta dela: passando das pontas, cada um era mais uma agulha na barra)
for i, (s_, zt, w, topo, c) in enumerate(((-.75, 1.010, .0055, 1.27, 0), (-.52, .985, .0060, 1.35, 1), (-.11, .930, .0055, 1.25, 3), (.11, .945, .0050, 1.31, 4), (.52, .975, .0060, 1.36, 6), (.76, 1.020, .0055, 1.28, 8))): costas('r%d' % i, s_, zt, w, 2, c, topo, .006 * (-1) ** i, .35, .70, .004, .23 * i, .006 * (-1) ** i)
# o forro: oito mechas largas e rentes às costas, uma entre cada duas cadeias, cobrindo-se pela metade e repartidas entre as duas como a folha. Quando as mechas de
# cima se abrem no movimento, é o forro que aparece entre elas, e não a camisa: sem ele, de costas, cada golpe abria furos brancos no meio do cabelo. Acaba 4 cm
# antes da ponta mais curta das duas vizinhas, para as pontas continuarem soltas.
for k in range(8): costas('u%d' % k, .5 * (SD[k] + SD[k + 1]), max(PONTA[k], PONTA[k + 1]) + .040, .0205, 0, k, 1.235 + .012 * (k % 2), 0., .20, .55, sob=True)
XM, FM, UM, SM, CM, NDM, XLM, TIM, AFM = np.vstack(MX), np.vstack(MF), np.vstack(MUV), np.concatenate(MS), np.concatenate(MCH), np.vstack(MND), np.concatenate(MXL), np.concatenate(MTI), np.concatenate(MAF); X = np.vstack([XH, XM]); F = np.vstack([FH, FM + nH]); n = len(X); diz('mechas próprias: %d vértices, %d triângulos; total %d / %d' % (len(XM), len(FM), n, len(F)))
# ================= cadeias
cad, linhas = [], {}; ZR = 1.495
# até onde o cabelo de trás dá a volta em cada altura: em cima, à mão (ali a massa inclui os lados da cabeça); do ombro para baixo, o que a52 deu à folha das costas
FZ, FA = z52['FZ'].tolist(), z52['FA'].tolist(); az = np.arctan2(X[:, 0], X[:, 1])
fmax = lambda h: np.interp(h, FZ + [1.30, 1.35, 1.40, 1.45, 1.52], np.radians(FA + [60, 63, 78, 95, 104])); tt = az / fmax(X[:, 2]); diz('a folha de trás dá a volta até', np.round(FA).tolist(), 'graus')
TK = np.linspace(-.92, .92, 9); atras = (np.arange(n) < nH) & (X[:, 1] > 0); rad = np.hypot(X[:, 0], X[:, 1])
def meio(t, h):
    f = t * fmax(h)
    for lz, la in ((.010, .05), (.02, .10), (.03, .16)):
        k = atras & (np.abs(X[:, 2] - h) < lz) & (np.abs(az - f) < la)
        if k.sum() > 6: r = .5 * (rad[k].min() + rad[k].max()); return np.array([np.sin(f) * r, np.cos(f) * r, h]), .5 * (rad[k].max() - rad[k].min())
    return None, None
NOM = ['CostasD4', 'CostasD3', 'CostasD2', 'CostasD1', 'CostasM', 'CostasE1', 'CostasE2', 'CostasE3', 'CostasE4']; pontas = []
# cada cadeia de trás desce pelo meio da folha e, onde a sua mecha já saiu dela, pela mecha, até a ponta. Os ossos crescem da nuca para a ponta (de 3,5 a 8,5 cm):
# rente às costas, o cabelo dá a volta no ombro que sobe até a nuca, e um osso mais comprido que a grossura do ombro ficava espetado nele, uma ponta de cada lado
# (34 mm dentro do corpo no golpe pesado, -zxcabelo). Com ossos curtos ali a mecha também dobra mais perto da raiz, e cai mais solta.
NB, CRESCE = 11, 1.09
for ci, (t, nome) in enumerate(zip(TK, NOM)):
    L_ = COS[ci][0]; zp = L_[-1, 2] + .004; nb = NB; hs = ZR - (ZR - zp) * np.r_[0, np.cumsum(CRESCE ** np.arange(nb))] / (CRESCE ** np.arange(nb)).sum(); J, R = [], []
    for h in hs:
        p, e = meio(t, h)
        if h < L_[0, 2]:
            g = np.array([np.interp(-h, -L_[:, 2], L_[:, j]) for j in range(3)]); k_ = 0. if p is None else float(sv(h, L_[0, 2] - .16, L_[0, 2] - .02)); p = g if p is None else k_ * p + (1 - k_) * g; e = .006 if e is None else k_ * e + (1 - k_) * .006
        elif p is None: p = 2 * J[-1] - J[-2]; p[2] = h; e = R[-1]
        J.append(p); R.append(e)
    J = np.array(J); R = np.clip(R, .005, .016); d_ = np.diff(J[:, 2]); a_ = (d_[1:] / (d_[:-1] + d_[1:]))[:, None]
    for _ in range(3): J[1:-1, :2] = .5 * J[1:-1, :2] + .5 * (a_ * J[:-2, :2] + (1 - a_) * J[2:, :2])
    cad.append(dict(nome=nome, lugar='nuca' if abs(t) < .3 else 'costas', J=J, raios=R, rig=(.30, .11))); pontas.append(J[-1][2])
def linha(nome, P, nb, r0, r1, lugar, rig, ini=0):
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; J = np.stack([np.interp(np.linspace(ini, s[-1], nb + 1), s, P[:, j]) for j in range(3)], 1); cad.append(dict(nome=nome, lugar=lugar, J=J, raios=np.linspace(r0, r1, nb + 1), rig=rig))
for l in 'ED': linha('Frente' + l, CEN['Frente' + l], 7, .007, .0045, 'mecha', (.28, .10), .060)
for l in 'ED': linha('Fio' + l, CEN['Fio' + l], 6, .0045, .003, 'mecha', (.22, .07), .060)
XF = []                                               # franja e costeletas: os ossos seguem os fios que as conduzem
ao = lambda P_, hs: np.stack([np.interp(-hs, -P_[:, 2], P_[:, j]) for j in range(3)], 1)
for i, e in enumerate(GUIA): J = ao(FRJ[e], np.linspace(1.612, FRJ[e][-1, 2] + .002, 3)); XF.append(J[1, 0]); cad.append(dict(nome='Franja%d' % (i + 1), lugar='franja', J=J, raios=np.full(3, .004), rig=(.74, .46))); print('franja', i + 1, np.round(J, 3).tolist())
XF = np.array(XF); assert (np.diff(XF) > 0).all(), XF
for l in 'ED': J = ao(LAT[l], np.linspace(1.606, LAT[l][-1, 2] + .003, 4)); cad.append(dict(nome='Lateral' + l, lugar='lateral', J=J, raios=np.full(4, .005), rig=(.50, .26))); print('lateral', l, np.round(J, 3).tolist())
IX = {c['nome']: i for i, c in enumerate(cad)}; ossos = []; pri = []
for c in cad: c['ossos'] = ['Cabelo%s_%d' % (c['nome'], i + 1) for i in range(len(c['J']) - 1)]; pri.append(len(ossos) + 1); ossos += c['ossos']
diz('cadeias %d, ossos %d; pontas de trás %s' % (len(cad), len(ossos), np.round(pontas, 3).tolist()))
# ================= pesos: coluna 0 é a cabeça
W = np.zeros((n, len(ossos) + 1), np.float32)
def ao_longo(c, s):
    """s: 0 na raiz, 1 na ponta -> pares (osso, peso), troca suave em torno de cada junta"""
    m = len(cad[c]['ossos']); q = np.clip(s, 0, 1) * m - .5; i = np.floor(q).astype(int); f = q - i; f = f * f * (3 - 2 * f); return pri[c] + np.clip(i, 0, m - 1), pri[c] + np.clip(i + 1, 0, m - 1), f
def soma(v, c, s, p):
    a, b, f = ao_longo(c, s); np.add.at(W, (v, a), p * (1 - f)); np.add.at(W, (v, b), p * f)
def srel(c, P):
    J = cad[c]['J']; h = J[:, 2]; return np.interp(-P[:, 2], -h, np.linspace(0, 1, len(h)))
cabeca = np.ones(n)
# costas e as mechas do ombro
v = np.nonzero(((np.arange(n) < nH) & ((X[:, 1] > -.028) | (X[:, 2] < 1.44))) | np.r_[np.zeros(nH, bool), CM < 0])[0]; solta = 1 - sv(X[v][:, 2], 1.455, 1.530); q = np.interp(np.clip(tt[v], -.92, .92), TK, np.arange(9)); i = np.clip(np.floor(q).astype(int), 0, 7); f = q - i; f = f * f * (3 - 2 * f)
for c in range(9):
    for alvo, p in ((i, 1 - f), (i + 1, f)): k = (alvo == c) & (p * solta > 0); soma(v[k], c, srel(c, X[v[k]]), (p * solta)[k])
cabeca[v] = 1 - solta
# as mechas da queda e os fios soltos: cada um inteiro com a sua cadeia
for c in range(9): v = nH + np.nonzero(CM == 300 + c)[0]; solta = 1 - sv(X[v][:, 2], 1.455, 1.530); soma(v, c, srel(c, X[v]), solta); cabeca[v] = 1 - solta
# mechas da frente
for lz, nome in ((100, 'FrenteE'), (101, 'FrenteD'), (102, 'FioE'), (103, 'FioD')):
    v = nH + np.nonzero(CM == lz)[0]; c = IX[nome]; J = cad[c]['J']; solta = 1 - sv(X[v][:, 2], J[0, 2] - .025, J[0, 2] + .025); soma(v, c, srel(c, X[v]), solta); cabeca[v] = 1 - solta
# franja e costeletas: cada mecha inteira vai com os dois ossos entre os quais nasce
v = nH + np.nonzero(CM == 200)[0]; P = X[v]; solta = 1 - sv(P[:, 2], 1.602, 1.634); q = np.interp(XLM[v - nH], XF, np.arange(5)); i = np.clip(np.floor(q).astype(int), 0, 3); f = q - i; f = f * f * (3 - 2 * f)
for c in range(5):
    for alvo, p in ((i, 1 - f), (i + 1, f)): p_ = p * solta; k = (alvo == c) & (p_ > 0); g = IX['Franja%d' % (c + 1)]; soma(v[k], g, srel(g, P[k]), p_[k])
cabeca[v] = 1 - solta
for lz, nome in ((210, 'LateralE'), (211, 'LateralD')): v = nH + np.nonzero(CM == lz)[0]; c = IX[nome]; solta = 1 - sv(X[v][:, 2], 1.592, 1.630); soma(v, c, srel(c, X[v]), solta); cabeca[v] = 1 - solta
W[:, 0] = cabeca
E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]
for _ in range(6): W = .5 * W + .5 * np.stack([np.bincount(E[:, 0], W[E[:, 1], j], n) + np.bincount(E[:, 1], W[E[:, 0], j], n) for j in range(W.shape[1])], 1) / gr
c4 = np.sort(W, 1)[:, -4][:, None]; W = np.where(W >= c4, W, 0); W[W < .01] = 0; W /= W.sum(1)[:, None]; diz('pesos: até %d por vértice, %.0f%% dos vértices com osso de cabelo' % ((W > 0).sum(1).max(), 100 * (W[:, 0] < .5).mean()))
# ================= malha, UV, normais e tinta
if 'Cabelo' in O: bpy.data.objects.remove(O['Cabelo'])
me = bpy.data.meshes.new('Anahi_Cabelo'); me.from_pydata(X.tolist(), [], F.tolist()); o = bpy.data.objects.new('Anahi_Cabelo', me); bpy.context.scene.collection.objects.link(o)
# Na franja e nas têmporas as pinceladas continuam as do alto da cabeça. Com um UV próprio em cada
# fita, o brilho mudava de lugar na emenda e a raiz parecia uma mancha recortada.
u = np.zeros((n, 2)); u[:, 0] = np.arctan2(X[:, 0], X[:, 1] + .010) / (2 * np.pi); u[:, 1] = X[:, 2]
FJ = (CM >= 200) & (CM < 300)
u[nH:][~FJ] = UM[~FJ]
L = u[F]; d = L[:, :, 0].max(1) - L[:, :, 0].min(1) > .5; k = L[d]; k[:, :, 0] = np.where(k[:, :, 0] < 0, k[:, :, 0] + 1, k[:, :, 0]); L[d] = k; me.uv_layers.new(name='UVMap').data.foreach_set('uv', L.ravel())
N = np.zeros_like(X); fn = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); [np.add.at(N, F[:, j], fn) for j in range(3)]; N /= np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]; lap = lambda Y: np.stack([np.bincount(E[:, 0], Y[E[:, 1], a], n) + np.bincount(E[:, 1], Y[E[:, 0], a], n) for a in range(Y.shape[1])], 1) / gr
S = N.copy()
for k_ in range(14):
    S = .5 * S + .5 * lap(S); S /= np.maximum(np.linalg.norm(S, axis=1), 1e-9)[:, None]
    if k_ == 2: S3 = S.copy()
dn = np.where(FJ, .85, .55)[:, None]        # a franja e as costeletas são uma superfície só: quase toda a normal é a do dorso, e as fitas não se leem uma a uma
# o dorso de cada fita é só dela: o brilho do cabelo segue a normal (onde ela dobra para o alto da lente), e fitas vizinhas o viravam em alturas até 2 cm
# diferentes. A faixa de luz da franja saía num mosaico de blocos. Na franja e nas costeletas o dorso é a média do das fitas em volta (gaussiana de 12 mm, o
# passo de duas fitas): a faixa corre numa altura só, e os 15 % da normal de cada fita só a sobem ou descem um fio. Onde a fita deita no cabelo (a raiz
# da franja, a costeleta inteira) a normal é a dele ali: a faixa passa do cabelo para a fita sem degrau, e a linha das raízes não vira um pente de dentes claros
ND = NDM / np.linalg.norm(NDM, axis=1)[:, None]; Pf, Nf = X[nH:][FJ], ND[FJ]; med = np.zeros_like(Nf)
for a_ in range(0, len(Pf), 800): med[a_:a_ + 800] = np.exp(-((Pf[a_:a_ + 800, None] - Pf[None]) ** 2).sum(2) / (2 * .012 ** 2)) @ Nf
med /= np.maximum(np.linalg.norm(med, axis=1), 1e-9)[:, None]
capa_ = BVHTree.FromPolygons(X[:nH].tolist(), FH.tolist()); perto = [capa_.find_nearest(Vector(q)) for q in Pf]; deita = np.exp(-(np.array([h[3] for h in perto]) / .006) ** 2)[:, None]
ND[FJ] = (1 - deita) * med + deita * S[FH[[h[2] for h in perto]]].mean(1); ND[FJ] /= np.maximum(np.linalg.norm(ND[FJ], axis=1), 1e-9)[:, None]
S[nH:] = (1 - dn) * S3[nH:] + dn * ND; S /= np.maximum(np.linalg.norm(S, axis=1), 1e-9)[:, None]
# A cabeça e a raiz das fitas usam a mesma curva de luz. Na divisão das duas superfícies,
# a normal de uma fita por vezes apontava para a têmpora e recortava o brilho em manchas.
coroa = (X - [0., -.009, 1.558]) / np.square([.102, .128, .137])
coroa /= np.maximum(np.linalg.norm(coroa, axis=1), 1e-9)[:, None]
topo = sv(X[:, 2], 1.562, 1.615) * sv(np.sum(coroa * S, axis=1), -.1, .55)
S += topo[:, None] * (coroa - S)
S /= np.maximum(np.linalg.norm(S, axis=1), 1e-9)[:, None]
curv = ((X - lap(X)) * N).sum(1) / .004
for _ in range(2): curv = .5 * curv + .5 * lap(curv[:, None])[:, 0]
crista = np.clip(.5 + curv * .7, 0, 1); crista[nH:][FJ] = .5 + .25 * (crista[nH:][FJ] - .5)       # a beira de uma fita fina é toda crista: clara, cada mecha da franja virava uma pena
tudo = BVHTree.FromPolygons(np.vstack([X, U.co(O['Anahi_Rosto'])]).tolist(), np.vstack([F, U.tris(O['Anahi_Rosto'])[0] + n]).tolist()); rng = np.random.default_rng(3); D = rng.normal(size=(18, 3)); D /= np.linalg.norm(D, axis=1)[:, None]; luz = np.zeros(n)
for i in range(n):
    nn = N[i]; p = Vector(X[i] + nn * .0012); q = 0.; T_ = 0.
    for d_ in D:
        c = d_ @ nn; v_ = d_ if c > 0 else d_ - 2 * c * nn; c = abs(c); T_ += c
        if tudo.ray_cast(p, Vector(v_), .045)[0] is None: q += c
    luz[i] = q / T_
for _ in range(2): luz = .5 * luz + .5 * lap(luz[:, None])[:, 0]
# junto da raiz a franja não escurece nas beiras: os riscos entre as mechas nascem aos poucos, do primeiro quinto do comprimento para baixo. Com eles desde a
# raiz, o começo de cada mecha era um dente recortado no alto da cabeça
luz = np.maximum(luz, .62 * topo)
crista += topo * (.5 - crista)
FR = CM == 200; luz[nH:][FR] = np.maximum(luz[nH:][FR], .66 * (1 - sv(SM[FR], .16, .42)))
fio = np.zeros(n); baixo = np.interp(np.clip(np.abs(tt), 0, .92), np.abs(TK[4:]), np.maximum(pontas[4:], pontas[:5][::-1])); fio[:nH] = ((1 - sv(X[:, 2], baixo, baixo + .22)) * (X[:, 2] < 1.45))[:nH]; fio[nH:] = sv(SM, .50, 1.0) * np.where((CM >= 200) & (CM < 300), .8, 1.); fio[nH:] = np.where(TIM >= 0, TIM, fio[nH:]); fio[nH:][FJ] = np.clip(np.maximum(TIM[FJ], 0) + .6 * sv(SM[FJ], 1 - .30 * AFM[FJ], 1.), 0, 1)      # na franja e nas costeletas só o bico clareia (é o vermelho que afina o traço): clareando do meio para baixo, a barra era uma faixa clara
cor = np.stack([fio, luz, crista, np.zeros(n)], 1).astype(np.float32); COR = O['Anahi_Corpo'].data.color_attributes[0].name; me.color_attributes.new(COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor.ravel()); diz('luz entre as mechas: mediana %.2f' % np.median(luz))
if __import__('os').environ.get('ZX_MECHAS_CORES'):      # para conferir (blender ... -P a53_mechas.py com ZX_MECHAS_CORES=1; não vai para o jogo): onde duas fitas da franja ou das costeletas se atravessam à vista, e cada mecha própria de uma cor
    of = np.cumsum([0] + [len(v) for v in MX]); arvs = {k: BVHTree.FromPolygons(MX[k].tolist(), (MF[k] - of[k]).tolist()) for k in range(len(MX)) if 200 <= MCH[k][0] < 300}; total = 0
    for ka in arvs:
        for kb in arvs:
            if kb <= ka: continue
            cs = np.array([c for c in (MX[ka][(MF[ka] - of[ka])[ia]].mean(0) for ia, ib in arvs[ka].overlap(arvs[kb])) if a_vista(c)]).reshape(-1, 3)
            if len(cs): total += len(cs); print('  cruzam %d e %d: %d triângulos, x %.4f a %.4f, z %.4f a %.4f' % (ka, kb, len(cs), cs[:, 0].min(), cs[:, 0].max(), cs[:, 2].min(), cs[:, 2].max()))
    diz('franja e costeletas: %d triângulos atravessados à vista' % total)
    de = np.concatenate([np.full(len(v), i) for i, v in enumerate(MX)]); pal = np.random.default_rng(7).uniform(.15, 1., (len(MX), 3)); [print('  mecha %d: cadeia %d, x %.4f a %.4f, z %.4f a %.4f, cor %.2f %.2f %.2f' % (i, MCH[i][0], v[:, 0].min(), v[:, 0].max(), v[:, 2].min(), v[:, 2].max(), *pal[i])) for i, v in enumerate(MX) if 200 <= MCH[i][0] < 300]; dc = np.ones((n, 4), np.float32); dc[:nH, :3] = .35; dc[nH:, :3] = pal[de]; me.color_attributes.new('depura', 'FLOAT_COLOR', 'POINT').data.foreach_set('color', dc.ravel())
me.use_auto_smooth = True; me.auto_smooth_angle = np.pi; me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); me.normals_split_custom_set_from_vertices(S.tolist())
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
for c in cad:
    pai = eb['Head']
    for i, nome in enumerate(c['ossos']):
        b = eb.new(nome); b.head = c['J'][i]; b.tail = c['J'][i + 1]; b.parent = pai; b.use_connect = False; b.use_deform = True; b.align_roll(Vector((0, -1, 0)) if c['lugar'] in ('franja', 'mecha', 'lateral') else Vector((0, 1, 0))); pai = b
bpy.ops.object.mode_set(mode='OBJECT'); U.poe_pesos(o, W, ['Head'] + ossos); o.parent = arm; o.modifiers.new('Armature', 'ARMATURE').object = arm
# ================= colisores: medidos no corpo vestido
un = lambda p: [round(float(-p[0]), 5), round(float(p[2]), 5), round(float(-p[1]), 5)]; jt = {b.name: np.array(b.head_local) for b in arm.data.bones}; col = []
tron = np.vstack([U.co(O['Anahi_Camisa']), U.co(O['Anahi_Calca'])]); Wc, gc = U.matriz_pesos(O['Anahi_Corpo']); 
def deitada(osso, h, corpo_, larg):
    k = (np.abs(corpo_[:, 2] - h) < .012) & (np.abs(corpo_[:, 0]) < larg); q = corpo_[k]; y0, y1 = np.quantile(q[:, 1], [.01, .99]); r = .5 * (y1 - y0) - .004; w = max(.01, np.quantile(np.abs(q[:, 0]), .98) - r); col.append(dict(osso=osso, a=un((-w, .5 * (y0 + y1), h)), b=un((w, .5 * (y0 + y1), h)), raio_a=round(float(r), 4), raio_b=round(float(r), 4))); return w, r
for osso, h, larg in (('Spine2', 1.315, .13), ('Spine2', 1.25, .135), ('Spine1', 1.18, .14), ('Spine1', 1.11, .15), ('Spine', 1.04, .16), ('Hips', .96, .18), ('Hips', .89, .19)): w, r = deitada(osso, h, tron, larg); print('  %s z %.2f: meia largura %.3f, raio %.3f' % (osso, h, w + r, r))
def capsula(osso, a, b, ra, rb): col.append(dict(osso=osso, a=un(a), b=un(b), raio_a=ra, raio_b=rb))
capsula('Head', (0, -.030, 1.580), (0, .012, 1.580), .083, .083); capsula('Head', (0, -.075, 1.475), (0, -.02, 1.500), .038, .055); capsula('Neck', jt['Neck'], jt['Head'], .052, .050)
for s in ('Left', 'Right'):
    capsula(s + 'Shoulder', jt[s + 'Shoulder'] * [1, 1, 1], jt[s + 'Arm'], .045, .052); capsula(s + 'Arm', jt[s + 'Arm'], jt[s + 'ForeArm'], .052, .040); capsula(s + 'ForeArm', jt[s + 'ForeArm'], jt[s + 'Hand'], .038, .028); m = jt[s + 'Hand']; capsula(s + 'Hand', m, m + (jt[s + 'HandMiddle1'] - m) * 1.1, .030, .034); capsula(s + 'UpLeg', jt[s + 'UpLeg'] + [0, .012, -.03], jt[s + 'Leg'], .088, .058)
# a camisa se move por cima destas cápsulas quando os braços sobem: quem segura o cabelo por fora dela são as esferas de a55_panos.py
viz = {}
for i, c in enumerate(cad): viz[c['nome']] = [NOM[j] for j in (i - 1, i + 1) if 0 <= j < 9] if i < 9 else []
for l in 'ED': viz['Frente' + l] = ['Fio' + l]; viz['Fio' + l] = ['Frente' + l]
for i in range(1, 6): viz['Franja%d' % i] = ['Franja%d' % j for j in (i - 1, i + 1) if 1 <= j <= 5]
js = dict(cadeias=[dict(nome=c['nome'], lugar=c['lugar'], ossos=c['ossos'], raios=[round(float(r), 4) for r in c['raios']], ponta=un(c['J'][-1]), rigidez=c['rig'][0], rigidez_ponta=c['rig'][1], vizinhas=viz[c['nome']]) for c in cad], colisores=col); json.dump(js, open(A.OUT + '/a53.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
m = bpy.data.materials.new('cabelo'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); e = nt.nodes.new('ShaderNodeBsdfDiffuse'); e.inputs[0].default_value = (.05, .03, .08, 1); m.diffuse_color = (.10, .06, .15, 1); s_ = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(e.outputs[0], s_.inputs[0]); me.materials.append(m); o.color = (.30, .24, .38, 1)
bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a53.blend', compress=True); diz('pronto; colisores', len(col))
