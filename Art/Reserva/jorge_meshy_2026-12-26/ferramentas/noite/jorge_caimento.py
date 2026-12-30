"""Como o pano do Jorge cai e como ele acompanha o corpo. Usado por jorge_noite.py.
Dobras com volume, desenhadas por linhas (ângulo em volta do corpo, altura) sobre o pano já assentado, e os pesos de osso que fazem a barra da camisa pousar no colo quando ele senta."""
import numpy as np
import jorge_panos as R, jorge_malha as M, jorge_pose as JP
from jorge_corpo import suave, uni, vizinhos, alisa


def pele(P, W, X, nomes):
    """A pele de quatro ossos, como na placa de vídeo."""
    Q = np.zeros_like(P)
    for i, n in enumerate(nomes):
        k = np.where(W[:, i] > 1e-6)[0]
        if len(k): r, t = X[n]; Q[k] += W[k, i, None] * ((P[k] - JP.CAB[n]) @ r.T + t)
    return Q


# ------------------------------------------------------------------------------------------------ dobras
def meia(P, F):
    """Cada triângulo em quatro; as arestas de beirada ficam inteiras. P pode ter colunas a mais, que vão junto."""
    E = vizinhos(F, len(P)); n = len(P); k = E[:, 0] * n + E[:, 1]; q = lambda a, b: n + np.searchsorted(k, np.minimum(a, b) * n + np.maximum(a, b)); A = np.stack([F, np.roll(F, -1, 1)], 2); idx = np.stack([q(F[:, i], F[:, (i + 1) % 3]) for i in range(3)], 1); c = np.bincount(idx.ravel(), minlength=n + len(E)); so = c[idx] == 1; G = []
    m = so.sum(1); a, b, c_ = F[m == 0].T; x, y, z = idx[m == 0].T; G += [np.stack(t, 1) for t in ((a, x, z), (x, b, y), (z, y, c_), (x, y, z))]
    for i in np.where(m > 0)[0]:
        f, d, s = F[i], idx[i], so[i]
        if s.sum() == 1: j = int(np.argmax(s)); a, b, c_ = np.roll(f, -j); y, z = d[(j + 1) % 3], d[(j + 2) % 3]; G.append(np.array([(a, b, y), (a, y, z), (z, y, c_)]))
        elif s.sum() == 2: j = int(np.argmin(s)); c_, a, b = np.roll(f, -j); z = d[j]; G.append(np.array([(z, a, b), (z, b, c_)]))
        else: G.append(f[None])
    G = np.concatenate(G); X = np.concatenate([P, P[E].mean(1)]); u, inv = np.unique(G, return_inverse=True); return X[u], inv.reshape(-1, 3)


def linha(pts, passo=.004):
    """Curva macia pelos pontos dados, em passos iguais."""
    p = np.asarray(pts, float); t = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]; g = np.linspace(0, t[-1], max(8, int(t[-1] / passo))); q = np.stack([np.interp(g, t, p[:, i]) for i in range(p.shape[1])], 1); n = max(2, len(g) // (len(p) * 2))
    for _ in range(n * 3): q[1:-1] = q[1:-1] * .5 + (q[:-2] + q[2:]) * .25
    return q


def dobra(P, N, k, C, larg, alto, vale=.55, lado=1, pontas=(.25, .25)):
    """Uma dobra pela curva C (pontos na superfície): crista redonda, e um vale mais fundo de um dos lados. k: vértices a que ela pode chegar. Devolve quanto cada ponto sai do lugar, ao longo da normal."""
    d = np.zeros(len(P)); i = np.where(k)[0]
    if not len(i): return d
    D = np.linalg.norm(P[i][:, None] - C[None], axis=2); j = D.argmin(1); r = D[np.arange(len(i)), j]; T = uni(np.gradient(C, axis=0))[j]; s = np.einsum('ij,ij->i', np.cross(N[i], T), P[i] - C[j]) * lado; s = np.sign(s) * r; u = j / (len(C) - 1); env = suave(0, pontas[0], u) * suave(0, pontas[1], 1 - u) if pontas[0] > 0 and pontas[1] > 0 else (suave(0, pontas[0], u) if pontas[0] > 0 else suave(0, pontas[1], 1 - u)); q = s / (larg * (.65 + .35 * env)); d[i] = alto * env * (np.exp(-q * q) - vale * np.exp(-((q - 1.45) / .75) ** 2) - vale * .35 * np.exp(-((q + 1.6) / .8) ** 2)); return d


# ------------------------------------------------------------------------------------------------ pesos
def solta(P, F, S, alcance=.05, folga=.005, voltas=3, rumo=None):
    """Empurra para fora o que entrou na superfície S (Sup com N); com rumo, só onde a superfície olha para esse lado. Devolve posições."""
    P = P.copy(); E = vizinhos(F, len(P))
    for _ in range(voltas):
        i, b, r = S.acha(P); n = uni(S.pega('N', i, b)); d = ((P - r) * n).sum(1); longe = np.linalg.norm(P - r, axis=1); k = np.where((longe < alcance) & (d < folga) & (rumo is None or (n * rumo).sum(1) > .3), folga - d, 0); k = np.maximum(k, alisa(k[:, None], E, len(P), 3)[:, 0]); P += n * k[:, None]
    return P


QUADRIL = .985        # altura da junta da coxa
TOPO = 1.36           # daqui para baixo a frente da camisa se solta do peito
def pesos_lados(P, F, B, W0, nomes, voltas=14):
    """Costas e lados, da cintura para baixo: quanto cada ponto da camisa segue o quadril, a coxa e, um pouco, a canela. P: o pano no repouso; B: a peça costurada (de onde saem os lados); W0: os pesos de cima."""
    x, y, _ = B.T; h = P[:, 2] - QUADRIL; fe = suave(.045, -.085, y); ix = nomes.index; V = np.zeros_like(W0); H = np.array((.21, .17, .13, .10, .05, 0, -.05, -.10, -.14)); tab = lambda v: np.interp(h, H[::-1], np.asarray(v)[::-1])
    a_l = tab((0, .02, .06, .11, .22, .33, .41, .46, .48)); a_t = tab((0, 0, 0, .02, .09, .23, .41, .54, .60)); b_l = tab((0, 0, 0, 0, .01, .03, .06, .08, .09)); a_t = a_t * (1 - .55 * suave(.085, .0, np.abs(x))); la = np.minimum(1, fe * 2); a = a_t + (a_l - a_t) * la; b = b_l * la
    for S, sg in (('Left', 1), ('Right', -1)): V[:, ix(S + 'UpLeg')] = a * suave(-.11, .11, x * sg); V[:, ix(S + 'Leg')] = b * suave(-.05, .05, x * sg)
    V[:, ix('Hips')] = 1 - V.sum(1); l = suave(1.30, 1.16, P[:, 2])[:, None]; W = W0 * (1 - l) + V * l; return M.quatro(alisa(W, vizinhos(F, len(P)), len(P), voltas))


FRENTE = dict(h=(1.24, 1.15, 1.07, 1.01, .95, .89, .83), quadril=(0, .433, .389, .085, .072, .168, .212), joelhos=(0, .058, .051, .014, 0, 0, .075), coxa=(0, .122, .271, .516, .763, .878, .850), meio=(0, .143, .208, .320, .511, .641, .776), teto=.44, largura=.09)
def pesos_frente(P, F, B, Wl, nomes, t=FRENTE):
    """A frente, da barriga para baixo: a barra pousa no colo porque segue a coxa, e a coxa é o que o colo é. As duas coxas se misturam numa faixa larga (teto, largura): no passo a barra sobe em curva com a perna que avança, sem degrau no meio.
    t: quanto cada osso leva por altura do repouso ('coxa' sobre a coxa, 'meio' entre as duas, 'quadril' só no meio, 'joelhos' as meias-juntas; o resto é da corrente da frente da saia, zx_saia00).
    Saiu de uma busca medida nas poses do próprio jogo (jorge_jogo.json): sentado ereto, reclinando e deitado, a barra fica à mesma distância da calça que em pé. A versão de antes pesava as meias-juntas dos joelhos e, com o tronco ereto, ficava no ar como prateleira."""
    x, z = P[:, 0], P[:, 2]; ix = nomes.index; V = np.zeros_like(Wl); z = z + .015 * np.sin(x * 19 + .8) + .009 * np.sin(x * 37 + 2.1)        # as dobras do colo não correm paralelas à barra
    f = lambda k: np.interp(z, t['h'][::-1], t[k][::-1]); j = f('joelhos') * suave(.01, .13, np.abs(x)); e = .5 + .15 * np.clip(x / .09, -1, 1)
    V[:, ix('zx_joelho_E')] = j * e; V[:, ix('zx_joelho_D')] = j * (1 - e); so = suave(.02, .12, np.abs(x)); c0 = f('coxa') * so + f('meio') * (1 - so); e = .5 + t['teto'] * np.clip(x / t['largura'], -1, 1); V[:, ix('LeftUpLeg')] = c0 * e; V[:, ix('RightUpLeg')] = c0 * (1 - e)
    # o giro da corrente é em volta da frente da cintura: nos cantos, atrás desse eixo, ela afundaria o pano na coxa, e o lugar dela é do osso da coxa
    qd = f('quadril') * suave(.065, .005, np.abs(x)); r = 1 - V.sum(1) - qd; c = suave(1.18, 1.00, z); q = suave(-.055, -.128, B[:, 1]); V[:, ix('zx_saia00_0')] = r * c * q; k = r * c * (1 - q) * .5
    for S, g in (('Left', 1), ('Right', -1)): V[:, ix(S + 'UpLeg')] += k * (x * g > 0)
    V[:, ix('Hips')] = 1 - V.sum(1)
    l = suave(t['h'][0], t['h'][1], z)[:, None]; C = Wl * (1 - l) + V * l; fr = suave(.06, -.095, B[:, 1])[:, None]; return M.quatro(alisa(Wl * (1 - fr) + C * fr, vizinhos(F, len(P)), len(P), 10))


# ------------------------------------------------------------------------------------------------ costuras
LADO_CALCA = ((.10, .20, .32, .45, .58, .70, .85, .985, 1.10), (.026, .018, -.004, -.034, -.050, -.040, -.010, .010, .014))        # y da costura por altura: no joelho ela passa perto do eixo da dobra, e sentado faz uma curva larga em vez de um cotovelo
def y_costura(z):
    g = np.linspace(0, 1.2, 241); y = np.interp(g, *LADO_CALCA)
    for _ in range(60): y[1:-1] = y[1:-1] * .5 + (y[:-2] + y[2:]) * .25
    return np.interp(z, g, y)
def riscos_camisa(P, F, B, mg):
    """Campos lisos cujo zero é a costura: a cava de cada lado (+ na manga), a frente e as costas do tronco (+ atrás) e a manga por baixo e por cima."""
    E = vizinhos(F, len(P)); n = len(P); N = R.normais(P, F); C = {}
    for sg in (1, -1):
        k = np.where((np.abs(B[:, 1] - .015) < .015) & (B[:, 0] * sg > .13) & (B[:, 0] * sg < .28) & (B[:, 2] > 1.2) & (N[:, 2] < -.3))[0]; lo = B[k[np.argsort(-B[k, 2])[:6]]].mean(0); x = lo[0] * sg + .030; k = (np.abs(B[:, 1] - .015) < .015) & (np.abs(B[:, 0] * sg - x) < .01); hi = np.array((x * sg, .015, B[k, 2].max())); lo[1] = .015; v = uni(hi - lo); u = np.cross(v, (0, 1., 0)); u *= np.sign(u[0] * sg)
        e = (B - (lo + hi) / 2) @ u; w = suave(lo[2] + .004, lo[2] + .045, B[:, 2]); f = np.clip(e, -.05, .05) * w + np.where(mg > -.5, .02, -.02) * (1 - w); f = np.where(B[:, 0] * sg > .08, f, -.05); C['cava', sg] = alisa(f[:, None], E, n, 70)[:, 0]
    C['meio'] = alisa((B[:, 1] - np.interp(B[:, 2], (.8, 1.4, 1.52, 1.60), (.012, .012, .022, .034)))[:, None], E, n, 40)[:, 0]; return C


def recolhe(cv, ct):
    """A calça que a camisa sempre cobre fica um pouco mais justa na frente e na dobra da virilha: sentado, é ali que ela furaria o pano."""
    z, y = cv[:, 2], cv[:, 1]; f = suave(.02, -.05, y) * (.011 * suave(.80, .88, z) + .026 * suave(.89, .99, z)); v = vizinhos(ct, len(cv)); a, b, c = cv[ct[:, 0]], cv[ct[:, 1]], cv[ct[:, 2]]; g = np.cross(b - a, c - a); nn = np.zeros_like(cv); [np.add.at(nn, ct[:, k], g) for k in range(3)]; nn = alisa(nn, v, len(cv), 12); nn /= np.linalg.norm(nn, axis=1, keepdims=True) + 1e-9; return cv - nn * alisa(f[:, None], v, len(cv), 4)


def cede(cv, ct, Wc, P, W, F, poses, nomes, folga=.006, voltas=5, teto=.042):
    """Onde a calça furaria a camisa em alguma destas poses, ela recua o tanto que furou, só na frente, na parte que a camisa cobre em pé."""
    v = vizinhos(ct, len(cv)); era = cv; cv = cv.copy(); tot = np.zeros(len(cv)); pode = suave(.795, .840, cv[:, 2]) * suave(-.02, -.06, cv[:, 1]) * suave(.165, .135, np.abs(cv[:, 0])); vf = vizinhos(F, len(P))
    for _ in range(voltas):
        a, b, c = cv[ct[:, 0]], cv[ct[:, 1]], cv[ct[:, 2]]; g = np.cross(b - a, c - a); nn = np.zeros_like(cv); [np.add.at(nn, ct[:, k], g) for k in range(3)]; nn = alisa(nn, v, len(cv), 8); nn /= np.linalg.norm(nn, axis=1, keepdims=True) + 1e-9; falta = np.zeros(len(cv))
        for X in poses:
            S, C = pele(P, W, X, nomes), pele(cv, Wc, X, nomes); arv = M.BVHTree.FromPolygons(S.tolist(), F.tolist()); a, b, c = C[ct[:, 0]], C[ct[:, 1]], C[ct[:, 2]]; g = np.cross(b - a, c - a); n = np.zeros_like(C); [np.add.at(n, ct[:, k], g) for k in range(3)]; n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-9
            for i in np.where(pode > .02)[0]:
                p, q, _, d = arv.find_nearest(M.Vector(C[i]), .06)
                if p is None: continue
                s = (C[i] - np.array(p)) @ np.array(q)
                if d > .003 and abs(s) < .85 * d: continue        # o mais perto é a beirada: a calça está fora da barra, não furando o pano
                if s > -folga and np.array(q) @ n[i] > -.3: falta[i] = max(falta[i], min(s + folga, .02))
        f = np.maximum(alisa(falta[:, None], v, len(cv), 6)[:, 0], falta * .6) * pode; f = np.minimum(f, teto - tot).clip(0); f = alisa(f[:, None], v, len(cv), 8)[:, 0]; tot += f; cv -= nn * f[:, None]
    # recuo demais dobra o pano sobre si mesmo, e no jogo o verso de uma face é um buraco preto: ali o recuo se espalha até nada ficar virado
    nf = lambda V: uni(np.cross(V[ct[:, 1]] - V[ct[:, 0]], V[ct[:, 2]] - V[ct[:, 0]])); n0 = nf(era); D = cv - era
    for _ in range(120):
        ruim = (n0 * nf(era + D)).sum(1) < .55
        if not ruim.any(): break
        k = np.zeros((len(cv), 1)); k[ct[ruim]] = 1; k = np.minimum(1, alisa(k, v, len(cv), 6) * 3); D = D * (1 - k) + alisa(D, v, len(cv), 12) * .85 * k
    return era + D


def confere(quem, P, W, F, poses, cv, ct, Wc, nomes, diz):
    """Quantos pontos da camisa ficam dentro da calça em cada pose, e o pior."""
    r = []
    for q, X in poses.items(): C = pele(cv, Wc, X, nomes); S = M.Sup(C, ct, N=R.normais(C, ct)); A = pele(P, W, X, nomes); e = np.linalg.norm(solta(A, F, S, .06, .0, 1) - A, axis=1); r.append('%s %d/%.0fmm' % (q, (e > .002).sum(), e.max() * 1e3))
    diz(quem, 'dentro da calça:', *r)


# ------------------------------------------------------------------------------------------------ o desenho das dobras
def no_tronco(arv, pts):
    """(ângulo em graus: 0 na frente, + à esquerda dele, 180 atrás; altura) -> pontos na superfície."""
    from mathutils import Vector
    L = []
    for g, z in linha([(a / 100., z) for a, z in pts], .01): a = np.radians(g * 100); h = arv.ray_cast(Vector((0, .012, z)), Vector((np.sin(a), -np.cos(a), 0)), .6); L.append(h[0][:] if h[0] is not None else None)
    return np.array([p for p in L if p is not None])


def no_tubo(arv, A, B, pts, frente=(0, -1, 0)):
    """Numa manga ou perna de A a B: (ângulo: 0 na frente, 90 para fora, 180 atrás; fração do comprimento)."""
    from mathutils import Vector
    A, B = np.asarray(A, float), np.asarray(B, float); d = uni(B - A); f = np.asarray(frente, float); f = uni(f - d * (f @ d)); s = np.sign(A[0]); fora = np.cross(d, f); fora = fora * np.sign(fora[0] * s); L = []
    for g, t in linha([(a / 100., t) for a, t in pts], .01): a = np.radians(g * 100); h = arv.ray_cast(Vector(A + (B - A) * t), Vector(f * np.cos(a) + fora * np.sin(a)), .4); L.append(h[0][:] if h[0] is not None else None)
    return np.array([p for p in L if p is not None])


# (pontos, largura em mm, altura em mm, lado do vale, quanto some em cada ponta)
CAMISA = [
    # frente: puxadas que saem da axila e do ombro, nenhuma igual à do outro lado
    (((58, 1.330), (46, 1.265), (35, 1.180), (30, 1.080)), 18, 10, 1, (.42, .45)), (((62, 1.290), (53, 1.215), (47, 1.110), (45, 1.000)), 16, 8.5, 1, (.42, .5)), (((44, 1.440), (33, 1.375), (25, 1.290), (22, 1.210)), 15, 6.5, 1, (.35, .5)),
    (((-57, 1.335), (-44, 1.285), (-31, 1.215), (-22, 1.120), (-19, 1.030)), 18, 10.5, -1, (.42, .45)), (((-63, 1.280), (-56, 1.190), (-52, 1.090), (-52, .985)), 16, 8.5, -1, (.42, .45)), (((-40, 1.445), (-30, 1.385), (-20, 1.310)), 14, 6, -1, (.35, .5)),
    # abaixo do decote e na folga acima da barra
    (((3, 1.330), (6, 1.220), (10, 1.100), (9, .960), (11, .840)), 20, 7, 1, (.5, 0)), (((-8, 1.130), (-9, 1.020), (-7, .920), (-8, .840)), 18, 7, -1, (.45, 0)), (((31, 1.020), (33, .930), (32, .840)), 18, 7.5, 1, (.5, 0)), (((-33, .985), (-31, .910), (-33, .840)), 18, 7, -1, (.5, 0)),
    (((58, .990), (60, .910), (59, .840)), 16, 8, 1, (.5, 0)), (((-62, 1.010), (-60, .920), (-62, .840)), 16, 8, -1, (.5, 0)),
    # a cintura: pano que sobra e se dobra de lado; é daqui que saem as pregas quando ele senta e se curva
    (((104, 1.155), (90, 1.128), (74, 1.105), (56, 1.090), (38, 1.100)), 14, 8, -1, (.25, .5)), (((98, 1.090), (80, 1.045), (62, 1.035), (47, 1.050)), 14, 7.5, -1, (.25, .5)), (((-104, 1.145), (-92, 1.108), (-77, 1.080), (-58, 1.070), (-41, 1.085)), 14, 8, 1, (.25, .5)), (((-88, 1.205), (-72, 1.175), (-60, 1.165)), 13, 6, 1, (.3, .5)),
    # costas: três quedas longas desde as escápulas, sem se fechar
    (((146, 1.420), (152, 1.310), (160, 1.180), (163, 1.040), (161, .840)), 20, 11, -1, (.3, 0)), (((-142, 1.440), (-151, 1.330), (-166, 1.200), (-172, 1.060), (-171, .930)), 20, 11.5, 1, (.3, .3)), (((-122, 1.330), (-130, 1.200), (-137, 1.050), (-136, .840)), 22, 6, 1, (.3, 0)),
    (((122, 1.290), (130, 1.170), (134, 1.030), (132, .840)), 22, 5.5, -1, (.35, 0)), (((112, 1.390), (128, 1.415), (142, 1.450)), 15, 6, 1, (.3, .5)), (((-108, 1.370), (-124, 1.395), (-138, 1.420)), 15, 6.5, -1, (.3, .5)), ]
MANGA = {1: [(((-40, .30), (10, .37), (60, .50), (95, .62)), 12, 6.5, 1, (.2, .4)), (((-55, .47), (-5, .53), (45, .64), (80, .73)), 11, 7, 1, (.2, .3)), (((230, .32), (190, .40), (145, .52), (115, .66)), 12, 7, -1, (.2, .4)), (((240, .50), (200, .56), (160, .66), (130, .74)), 11, 6.5, -1, (.2, .3)), (((20, .66), (70, .72), (120, .70)), 10, 5, 1, (.3, .3))],
         -1: [(((-45, .33), (5, .41), (50, .53), (90, .68)), 12, 7, -1, (.2, .4)), (((-50, .52), (0, .58), (40, .69), (70, .75)), 11, 6, -1, (.2, .3)), (((235, .28), (195, .37), (150, .50), (110, .62)), 12, 6.5, 1, (.2, .4)), (((240, .48), (205, .55), (165, .64), (125, .71)), 11, 7, 1, (.2, .3)), (((-10, .72), (60, .67), (110, .72)), 10, 5, -1, (.3, .3))]}
PERNA = {1: [(((40, .08), (28, .20), (22, .33)), 18, 5, 1, (.4, .6)), (((250, .06), (225, .16), (195, .24)), 15, 7, 1, (.2, .5)), (((-70, .05), (-35, .10), (5, .13)), 13, 7, 1, (.15, .5)), (((-75, .10), (-40, .17), (-8, .23)), 13, 6, 1, (.15, .5)), (((120, .20), (128, .40), (140, .58)), 17, 7, -1, (.3, .4)),
             (((100, .44), (140, .475), (185, .485), (235, .465)), 11, 7, 1, (.3, .3)), (((95, .535), (140, .515), (190, .52), (240, .535)), 11, 7.5, -1, (.3, .3)), (((110, .60), (150, .575), (200, .575)), 11, 5.5, 1, (.3, .4)), (((30, .66), (24, .76), (28, .88), (24, 1.02)), 18, 5.5, 1, (.4, 0)), (((150, .64), (160, .80), (155, 1.02)), 17, 8, 1, (.4, 0)), (((250, .66), (240, .84), (245, 1.02)), 16, 6.5, -1, (.4, 0)), (((60, .90), (100, .925), (140, .90)), 14, 3.5, 1, (.3, .4)), (((-30, .885), (15, .915), (50, .895)), 15, 2.8, 1, (.3, .4))],
         -1: [(((45, .10), (30, .22), (20, .34)), 18, 5, -1, (.4, .6)), (((245, .08), (220, .17), (190, .26)), 15, 7, -1, (.2, .5)), (((-70, .06), (-38, .12), (0, .15)), 13, 6.5, -1, (.15, .5)), (((-78, .12), (-45, .20), (-15, .27)), 13, 6, -1, (.15, .5)), (((112, .16), (122, .36), (136, .55)), 17, 7, 1, (.3, .4)),
              (((105, .455), (145, .48), (190, .485), (230, .47)), 11, 7, -1, (.3, .3)), (((100, .54), (145, .525), (195, .53), (235, .55)), 11, 7.5, 1, (.3, .3)), (((120, .61), (165, .59), (210, .60)), 11, 5.5, -1, (.3, .4)), (((10, .67), (18, .80), (12, 1.02)), 18, 5.5, -1, (.4, 0)), (((135, .66), (148, .82), (140, 1.02)), 17, 7.5, -1, (.4, 0)), (((235, .62), (228, .80), (232, 1.02)), 16, 7, 1, (.4, 0)), (((70, .88), (110, .91), (150, .895)), 14, 3.5, -1, (.3, .4)), (((-40, .91), (0, .935), (40, .91)), 15, 2.8, -1, (.3, .4))]}


def esculpe(P, F, L, quem, fica=None):
    """L: curvas já na superfície (pontos, largura, altura, lado, pontas); quem: por curva, a que vértices ela chega. Duas passadas: a segunda sente a superfície já dobrada."""
    N = R.normais(alisa(P, vizinhos(F, len(P)), len(P), 8), F); d = np.zeros(len(P))
    for (C, larg, alto, lado, pontas), k in zip(L, quem):
        if len(C) > 4: x = dobra(P, N, k, C, larg / 1000., alto / 1000., .55, lado, pontas); d = np.where(np.abs(x) > np.abs(d), x + d * .35, d + x * .35)
    d = d if fica is None else d * fica; return P + N * d[:, None]


def dobras_camisa(P, F, B, mg, J):
    S = M.Sup(P, F); L, Q = [], []; tronco = mg < .30
    for pts, *r in CAMISA: C = no_tronco(S.arv, pts); L.append((C, *r)); Q.append(tronco)
    for sg, l in MANGA.items():
        for pts, *r in l: C = no_tubo(S.arv, *J[sg], pts); L.append((C, *r)); Q.append((mg > .10) & (B[:, 0] * sg > 0))
    return esculpe(P, F, L, Q)


def dobras_calca(P, F, B, pernas):
    """pernas: {lado: (quadril, joelho, tornozelo)}"""
    S = M.Sup(P, F); L, Q = [], []
    for sg, (qd, jo, to) in pernas.items():
        c = np.array(((qd[0] * 1.02, .012, .985), (jo[0], .000, .572), (to[0], .022, .150)))
        def pe(g, t): A, C, u = (c[0], c[1], t * 2) if t < .5 else (c[1], c[2], t * 2 - 1); return A, C, u
        for pts, *r in PERNA[sg]:
            W = []
            for g, t in linha([(a / 100., t) for a, t in pts], .01): A, C, u = pe(g, t); q = no_tubo(S.arv, A, C, ((g * 100, u), (g * 100, u))); W += [q[0]] if len(q) else []
            L.append((np.array(W), *r)); Q.append(B[:, 0] * sg > 0)
    return esculpe(P, F, L, Q, suave(1.06, 1.00, P[:, 2]))
