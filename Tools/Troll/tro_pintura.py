"""Pintura das costas e do saiote do Troll da Lapa (chamada pelo tro_rig.py e pela bancada tro_pinta_ve.py; só o saiote precisa do Blender, o resto é numpy puro).
A textura do Meshy só desenha a frente: as costas vêm num tom escuro só, com dois lóbulos claros nos ombros. Aqui elas ganham o mesmo desenho da frente:
  - a pele clara no que salta e a sombra recortada no que afunda (o sulco da espinha, a beira do grande dorsal, a dobra da cintura);
  - o manto de musgo que desce dos ombros, com o traço escuro na beira e as ilhas soltas em volta, como as da frente;
  - a espiral e as águas da galeria da Lapa (as figuras vermelhas de `World/Lapa/pinturas.png`), a ocre e já gastas;
  - três cicatrizes de garra na escápula esquerda.
O saiote de palha é uma casca por cima da pele inteira dos quadris, e essa pele o fura quando a coxa dobra: a que fica sempre coberta ganha a cor da palha de cima, e entre as pernas
passa uma tira de palha, da aba da frente à de trás (ele cai de costas, de pés para o herói).
Tudo é calculado no espaço do modelo em repouso (x = esquerda dele, -y = frente, z = cima; braços abertos) e escrito texel a texel, porque o atlas do
Meshy é um retalho de ilhas pequenas. As formas são campos de distância (positivos dentro, em metros) com a beira de 2 texels, como as da frente.
Ver sem refazer o rig: tro_pinta_ve.py (grava Builds/troll/exp_cor.png) e `ve.sh ... --cor`."""
import math
import numpy as np

PELE_CLARA = np.array((.339, .398, .434)); PELE_ESCURA = np.array((.267, .308, .382)); LINHA = np.array((.135, .172, .228))
MUSGO = np.array((.300, .365, .208)); MUSGO_LUZ = np.array((.330, .400, .205)); MUSGO_TRACO = np.array((.185, .235, .160))
OCRE = np.array((.396, .199, .172)); CICATRIZ = np.array((.452, .500, .520))
BEIRA = .0015                 # meia largura da passagem de uma cor para a outra (m): 2 texels
SAIOTE_FUNDO = 1.13; SAIOTE_BARRA = (.03, .06)          # a pele debaixo do saiote que ganha a cor da palha: a esta distância (m) da barra de baixo e da de cima; por baixo das abas, só desta altura para cima
VAO = ((-.150, .235), (-.137, .200), (-.121, .156), (-.090, .122), (-.036, .093), (.011, .070), (.049, .057), (.096, .048), (.150, .060), (.228, .095), (.270, .140), (.290, .185))      # a tira de palha que passa entre as pernas: (y, meia largura), pelas dobras da virilha


class Ruido:
    """Ruído de valor em 3D (grade de 32, repetida): sempre o mesmo para a mesma semente."""
    def __init__(s, semente): s.g = np.random.RandomState(semente).rand(32, 32, 32)
    def __call__(s, P, f):
        p = np.asarray(P, float) * f; i = np.floor(p).astype(int); t = p - i; t = t * t * (3 - 2 * t); a = i % 32; b = (i + 1) % 32; g = s.g
        tx, ty, tz = t[..., 0], t[..., 1], t[..., 2]
        def lin(u, v, k): return u * (1 - k) + v * k
        return lin(lin(lin(g[a[..., 0], a[..., 1], a[..., 2]], g[b[..., 0], a[..., 1], a[..., 2]], tx), lin(g[a[..., 0], b[..., 1], a[..., 2]], g[b[..., 0], b[..., 1], a[..., 2]], tx), ty),
                   lin(lin(g[a[..., 0], a[..., 1], b[..., 2]], g[b[..., 0], a[..., 1], b[..., 2]], tx), lin(g[a[..., 0], b[..., 1], b[..., 2]], g[b[..., 0], b[..., 1], b[..., 2]], tx), ty), tz)
    def fbm(s, P, f): return (s(P, f) + .5 * s(np.asarray(P) + 7.3, f * 2.1) + .25 * s(np.asarray(P) + 3.1, f * 4.3)) / 1.75


R1, R2, R3 = Ruido(11), Ruido(23), Ruido(37)


# ------------------------------------------------------------------ a malha vista da textura
def texels(faces, uvl, W, H, folga=.08):
    """Cada texel de cada triângulo: (face, linhas, colunas, dentro, l1, l2, l3), com os pesos de cada canto."""
    for f in faces:
        t = uvl[3 * f:3 * f + 3] * (W, H); x0, y0 = np.floor(t.min(0)).astype(int) - 2; x1, y1 = np.ceil(t.max(0)).astype(int) + 2
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, W - 1), min(y1, H - 1)
        if x1 - x0 > 500 or y1 - y0 > 500 or x1 < x0 or y1 < y0: continue
        ys, xs = np.mgrid[y0:y1 + 1, x0:x1 + 1]; A, B, C = t; den = (B[1] - C[1]) * (A[0] - C[0]) + (C[0] - B[0]) * (A[1] - C[1])
        if abs(den) < 1e-9: continue
        l1 = ((B[1] - C[1]) * (xs + .5 - C[0]) + (C[0] - B[0]) * (ys + .5 - C[1])) / den; l2 = ((C[1] - A[1]) * (xs + .5 - C[0]) + (A[0] - C[0]) * (ys + .5 - C[1])) / den; l3 = 1 - l1 - l2
        e = folga + 1.5 / max(4., math.sqrt(abs(den))); q = (l1 >= -e) & (l2 >= -e) & (l3 >= -e)
        if q.any(): yield f, slice(y0, y1 + 1), slice(x0, x1 + 1), q, l1, l2, l3


def normais(Q, tri):
    n = np.cross(Q[tri[:, 1]] - Q[tri[:, 0]], Q[tri[:, 2]] - Q[tri[:, 0]]); N = np.zeros(Q.shape)
    for j in range(3): np.add.at(N, tri[:, j], n)
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12), n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def colhe(faces, tri, uvl, Q, N, W, H, folga=.08):
    """Os texels dessas faces, de uma vez: linha, coluna, posição no modelo, normal lisa, face. Os de dentro do triângulo vêm por último: são eles que ficam quando duas
    ilhas vizinhas do atlas disputam o mesmo texel da margem."""
    iy, ix, Ps, Ns, fs, de = [], [], [], [], [], []
    for f, sy, sx, q, l1, l2, l3 in texels(faces, uvl, W, H, folga):
        a, b, c = tri[f]; yy, xx = np.nonzero(q); w1, w2, w3 = l1[q][:, None], l2[q][:, None], l3[q][:, None]
        iy.append(yy + sy.start); ix.append(xx + sx.start); Ps.append(w1 * Q[a] + w2 * Q[b] + w3 * Q[c]); Ns.append(w1 * N[a] + w2 * N[b] + w3 * N[c]); fs.append(np.full(len(yy), f)); de.append((l1[q] >= 0) & (l2[q] >= 0) & (l3[q] >= 0))
    iy, ix, Ps, Ns, fs, de = (np.concatenate(v) for v in (iy, ix, Ps, Ns, fs, de)); o = np.argsort(de, kind='stable'); Ns = Ns / np.maximum(np.linalg.norm(Ns, axis=1, keepdims=True), 1e-12)
    return iy[o], ix[o], Ps[o], Ns[o], fs[o]


def eh_pele(c):
    """A cor é de pele (azulada), e não de musgo, palha, corda, tinta, cristal ou branco do olho."""
    r, g, b = c[..., 0], c[..., 1], c[..., 2]; mx = c.max(-1); mn = c.min(-1)
    return (b >= r * .97) & ~((g > r * 1.12) & (g > b * 1.12)) & (mx > .06) & ~((mx > .78) & (mx - mn < .12)) & (mx < .56)


def eh_musgo(c): return c[..., 1] > np.maximum(c[..., 0], c[..., 2]) * 1.12


# ------------------------------------------------------------------ formas
def suave(d, s=BEIRA): return np.clip(d / (2 * s) + .5, 0, 1)                      # 0 fora, 1 dentro


def curva(pts, n=14):
    """Passa uma curva pelos pontos de controle (Catmull-Rom) e devolve a polilinha."""
    p = np.asarray(pts, float); p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); out = []
    for i in range(1, len(p) - 2):
        for t in np.linspace(0, 1, n, endpoint=False):
            out.append(.5 * ((2 * p[i]) + (-p[i - 1] + p[i + 1]) * t + (2 * p[i - 1] - 5 * p[i] + 4 * p[i + 1] - p[i + 2]) * t * t + (-p[i - 1] + 3 * p[i] - 3 * p[i + 1] + p[i + 2]) * t ** 3))
    out.append(p[-2]); return np.array(out)


def dist_poli(u, v, poli):
    """Distância de cada ponto (u, v) à polilinha, a posição ao longo dela (0 a 1) e o lado (positivo à esquerda de quem anda por ela)."""
    seg = np.linalg.norm(np.diff(poli, axis=0), axis=1); ac = np.concatenate([[0], np.cumsum(seg)]); tot = ac[-1]; d = np.full(u.shape, 1e9); s = np.zeros(u.shape); lado = np.zeros(u.shape)
    for i in range(len(poli) - 1):
        a, b = poli[i], poli[i + 1]; ab = b - a; L2 = float(ab @ ab)
        if L2 < 1e-14: continue
        t = np.clip(((u - a[0]) * ab[0] + (v - a[1]) * ab[1]) / L2, 0, 1); dx = u - (a[0] + t * ab[0]); dz = v - (a[1] + t * ab[1]); di = np.hypot(dx, dz); m = di < d
        d = np.where(m, di, d); s = np.where(m, (ac[i] + t * seg[i]) / tot, s); lado = np.where(m, ab[0] * dz - ab[1] * dx, lado)
    return d, s, np.sign(lado)


def traco(u, v, pts, larg, afina=.55, desvio=0.):
    """Traço de pincel: grosso no meio, fino nas pontas. Devolve o campo (positivo dentro). 'desvio' empurra o traço para um lado da curva."""
    d, s, lado = dist_poli(u, v, curva(pts)); w = larg * np.sin(np.clip(s, 0, 1) * math.pi) ** afina
    return w - np.abs(d * lado - desvio * np.sin(np.clip(s, 0, 1) * math.pi) ** afina) if desvio else w - d


def meia_lua(u, v, pts, alt, lado_=1.):
    """A sombra que pende de um traço: encostada na curva de um lado só, alta no meio (alt) e nula nas pontas."""
    d, s, lado = dist_poli(u, v, curva(pts)); h = alt * np.sin(np.clip(s, 0, 1) * math.pi) ** .8; e = d * lado * lado_
    return np.minimum(e + .0005, h - e)


def manchas(P, centros, raios, torto=0.):
    """União de bolhas no modelo: o campo é a maior folga (raio menos distância). 'torto' deforma cada bolha na proporção do tamanho dela (a beira deixa de ser um círculo)."""
    d = np.full(len(P), -1e9); n = (R1.fbm(P, 10.) - .5) * 2 if torto else 0.; n2 = (R3.fbm(P, 27.) - .5) * 2 if torto else 0.
    for i, (c, r) in enumerate(zip(centros, raios)): d = np.maximum(d, r * (1 + torto * (n + .45 * n2)) - np.linalg.norm(P - c, axis=1))
    return d


# ------------------------------------------------------------------ as costas do tronco
# A linha curva que o Meshy desenhou por baixo de cada escápula (|x|, z), medida na textura: a pele clara nova começa logo abaixo dela.
ESCAPULA = {1: ((.13, 2.003), (.15, 1.995), (.17, 1.982), (.19, 1.973), (.21, 1.967), (.23, 1.963), (.25, 1.959), (.27, 1.965), (.29, 1.986), (.31, 2.011), (.33, 2.034), (.36, 2.06)),
            -1: ((.13, 2.000), (.15, 1.994), (.17, 1.987), (.19, 1.977), (.21, 1.972), (.23, 1.968), (.25, 1.965), (.27, 1.964), (.29, 1.972), (.31, 2.000), (.33, 2.017), (.36, 2.05))}
SULCO = ((1.36, .018), (1.46, .021), (1.57, .027), (1.67, .016), (1.75, .0075), (1.90, .0060), (1.960, .0050), (1.995, .0125), (2.03, .030))          # o sulco da espinha: (z, meia largura)
ESPIRAL = (.0, 1.815, .104)              # centro (x, z) e raio de fora
ONDAS = ((1.664, .0125, -.118, .112, .4), (1.626, .0115, -.100, .122, 2.1))               # z, altura, de x, a x, fase


def topo_claro(x):
    ax = np.abs(x); e = np.interp(ax, [p[0] for p in ESCAPULA[1]], [p[1] for p in ESCAPULA[1]]); d = np.interp(ax, [p[0] for p in ESCAPULA[-1]], [p[1] for p in ESCAPULA[-1]])
    t = np.where(x > 0, e, d) - .0065; return t + .020 * (1 - np.clip(ax / .13, 0, 1) ** 2)          # entre as duas linhas, um arco que sobe até o sulco


def pinta_tronco(P, Ns, cur, conta):
    """As costas do tronco. P, Ns, cur: (n, 3). Devolve a cor nova de cada texel."""
    x, y, z = P.T; ax = np.abs(x); ny = Ns[:, 1]; novo = cur.copy(); pele = eh_pele(cur) & (y > .04) & (ny > -.05)
    def poe(cor, a, onde=pele):
        a = np.where(onde, a, 0.)[:, None]; novo[:] = novo * (1 - a) + np.asarray(cor) * a; return float(a.sum())
    ond = .0040 * (R1.fbm(P, 7.) - .5)                                             # a mão que pintou não é régua
    # ---------------------------------------------------------------- 1. a pele clara: do pé das escápulas até a cintura, até onde o flanco vira
    vira = np.interp(z, [1.40, 1.50, 1.60, 1.68, 1.80, 1.92, 2.0], [.50, .44, .56, .60, .46, .42, .50])        # o claro avança no dorsal e na dobra da cintura e recua entre os dois
    fora = np.interp(z, [1.40, 1.50, 1.60, 1.68, 1.80, 1.90, 1.955, 2.0], [.318, .326, .306, .300, .326, .344, .336, .305])     # e nunca além desta beira (|x|): a axila fica na sombra
    d_claro = np.minimum(np.minimum(topo_claro(x) - z, np.minimum((ny - vira) / 7.5, fora - ax) + ond), z - 1.30); conta['claro'] += poe(PELE_CLARA, suave(d_claro))
    # ---------------------------------------------------------------- 2. as sombras recortadas
    d_sulco = np.interp(z, [p[0] for p in SULCO], [p[1] for p in SULCO]) - np.abs(x - .003 * np.sin((z - 1.4) * 9.)) + .35 * ond
    dorsal = lambda s_: ((.325, 1.905), (.292, 1.815), (.232, 1.725), (.150 + .006 * s_, 1.648))               # a beira de baixo do grande dorsal, de fora para dentro
    cintura = lambda s_: ((.326, 1.588), (.282, 1.556), (.232, 1.538), (.178, 1.532 + .004 * s_))              # a dobra por cima da cintura
    d_sombra = d_sulco
    for s_ in (1., -1.):
        u = x * s_; lado = u > 0
        for pts, alt in ((dorsal(s_), .020), (cintura(s_), .013)):
            d_sombra = np.maximum(d_sombra, np.where(lado, meia_lua(u, z, pts, alt, -1.), -1.))
    conta['sombra'] += poe(PELE_ESCURA, suave(np.minimum(d_sombra, d_claro + .004)))
    d_linha = np.full(len(x), -1.)
    for s_ in (1., -1.):
        u = x * s_; lado = u > 0
        for pts, larg in ((dorsal(s_), .0034), (cintura(s_), .0030)): d_linha = np.maximum(d_linha, np.where(lado, traco(u, z, pts, larg), -1.))
    d_linha = np.maximum(d_linha, traco(x, z, ((.003, 1.975), (.001, 1.88), (-.002, 1.78), (.001, 1.69), (.0, 1.60)), .0026))      # o fio da espinha, por dentro do sulco
    conta['linha'] += poe(LINHA, suave(np.minimum(d_linha, d_claro + .006), .0011))
    # ---------------------------------------------------------------- 3. ocre: a espiral e as águas da galeria, gastas
    cx, cz, re = ESPIRAL; dx = x - cx; dz = z - cz; rr = np.hypot(dx, dz) + ond * .6; ang = np.arctan2(dz, -dx); passo = re / 2.75
    k = (rr - ang / (2 * math.pi) * passo) / passo; fr = k - np.floor(k); volta = np.floor(k)
    d_esp = (.0088 + .0016 * (R3(P, 15.) - .5)) - np.abs(fr - .5) * passo; d_esp = np.minimum(d_esp, np.minimum(re - rr, rr - .010)); d_esp = np.where((volta == 0) & (ang < -1.2), -1., d_esp)
    d_esp = np.maximum(d_esp, .0135 - np.hypot(dx, dz))                                                                           # o olho da espiral
    d_agua = np.full(len(x), -1.)
    for z0, amp, x0, x1, fase in ONDAS:
        zc = z0 + amp * np.sin(x * 2 * math.pi / .074 + fase) + .5 * ond; ponta = np.minimum(x - x0, x1 - x) / .03
        d_agua = np.maximum(d_agua, np.minimum(.0068 * np.clip(ponta, 0, 1) ** .5 - np.abs(z - zc) * .82, ponta * .03))
    gasto = R2.fbm(P, 38.); a_ocre = suave(np.maximum(d_esp, d_agua), .0013) * np.clip((.662 - gasto) / .05, .0, 1.) * (.86 + .14 * (R3(P, 90.) > .35))
    conta['ocre'] += poe(OCRE, a_ocre * (ny > .25))
    # ---------------------------------------------------------------- 4. cicatrizes: três riscos de garra na escápula esquerda, claros, com a beira de baixo escura
    d_cic = np.full(len(x), -1.); d_beira = np.full(len(x), -1.)
    for i in range(3):
        a = np.array((.292 - .040 * i, 1.940 - .012 * i)); b = np.array((.196 - .040 * i, 1.792 + .004 * i)); m = (a + b) / 2 + np.array((.010, -.006)); pts = (a, m, b)
        d_cic = np.maximum(d_cic, traco(x, z, pts, .0052 - .0006 * i, .5)); d_beira = np.maximum(d_beira, traco(x, z, pts, .0052 - .0006 * i, .5, desvio=.0062))
    conta['cicatriz'] += poe(LINHA, suave(np.minimum(d_beira, -d_cic + .001), .0010) * .9); poe(CICATRIZ, suave(d_cic, .0011))
    return novo


# O musgo é do corpo inteiro (o manto do ombro passa do tronco para o braço): centros (x, z nas costas; o y sai da malha) e raios.
MUSGO_COSTAS = (  # o manto do ombro direito (o dos cristais) desce por cima da escápula
    ((-.300, 2.215), .082), ((-.218, 2.150), .060), ((-.325, 2.120), .058), ((-.250, 2.072), .044), ((-.342, 2.045), .034), ((-.175, 2.095), .030),
    # o ombro esquerdo
    ((.318, 2.218), .060), ((.282, 2.170), .044), ((.340, 2.165), .036), ((.228, 2.128), .016),
    # a cintura, por cima da palha, e ilhas soltas
    ((.222, 1.522), .052), ((.268, 1.566), .032), ((.165, 1.498), .028), ((-.262, 1.712), .040), ((-.292, 1.672), .026), ((-.095, 1.512), .030),
    ((-.130, 2.008), .017), ((-.405, 1.985), .015), ((.212, 2.105), .014), ((.305, 1.622), .013), ((-.215, 1.650), .012), ((.110, 1.468), .015))


def pinta_musgo(P, Ns, cur, novo, centros, raios, conta):
    pele = (eh_pele(cur) | (np.abs(novo - cur).max(1) > 1e-6)) & (P[:, 1] > .0) & (Ns[:, 1] > -.25)
    d = manchas(P, centros, raios, .62) + .0050 * (R2(P, 105.) - .5); a = np.where(pele, suave(d), 0.)[:, None]
    luz = suave((R3.fbm(P, 6.5) - .56) * .05 + np.minimum(d - .012, 0)) * .9
    cor = MUSGO * (1 - luz[:, None]) + MUSGO_LUZ * luz[:, None]
    fio = suave(np.minimum(d + .0006, .0030 - d), .0009)[:, None] * .92                                     # o traço escuro na beira
    miolo = (suave(.0011 - np.abs(R2.fbm(P, 46.) - .5) * .034, .0008) * suave(d - .014) * (R3(P, 9.) > .60))[:, None] * .50     # rabiscos de folha no miolo, aqui e ali
    cor = cor * (1 - np.maximum(fio, miolo)) + MUSGO_TRACO * np.maximum(fio, miolo); novo[:] = novo * (1 - a) + cor * a; conta['musgo'] += float(a.sum()); return novo


def pinta_riscos(P, cur, conta, diz=print):
    """Os riscos vermelhos do braço só vinham pintados por cima e pela frente (em repouso; com o braço caído, por fora e pela frente): quem olha por trás não via nenhum.
    Aqui cada risco dá a volta por trás, com a ponta falhada de pincel seco. Os riscos são achados na própria textura (onde estão, a largura e para onde vão descendo),
    para o trecho novo emendar no antigo. P, cur: os texels de um braço."""
    ax = np.abs(P[:, 0]); sx = 1. if P[:, 0].mean() > 0 else -1.; c0 = P[(ax > .50) & (ax < .54)].mean(0); c1 = P[(ax > .72) & (ax < .76)].mean(0); e = (c1 - c0) / np.linalg.norm(c1 - c0)
    s = (P - c0) @ e; rad = (P - c0) - np.outer(s, e); up = np.array((0, 0, 1.)) - e * e[2]; up /= np.linalg.norm(up); tr = np.cross(e, up) * sx; tr = tr if tr[1] > 0 else -tr
    phi = np.degrees(np.arctan2(rad @ tr, rad @ up))                                       # em volta do braço: 0 = por cima, 90 = por trás, -90 = pela frente, 180 = por baixo
    red = (cur[:, 0] > cur[:, 1] * 1.5) & (cur[:, 0] > cur[:, 2] * 1.5) & (cur[:, 0] > .25) & (s > 0) & (s < .22); fim = red & (phi > 22) & (phi < 56)
    h, ed_ = np.histogram(s[fim], bins=np.arange(0, .22, .004)); cheio = h > max(4, .08 * h.max()); faixas = []; i = 0
    while i < len(h):
        if cheio[i]:
            j = i
            while j + 1 < len(h) and cheio[j + 1]: j += 1
            faixas.append((ed_[i], ed_[j + 1])); i = j + 1
        else: i += 1
    if len(faixas) != 2: raise SystemExit(f'[pintura] braço {"E" if sx > 0 else "D"}: esperava 2 riscos vermelhos na textura, achei {faixas}')
    # A ponta de trás dos riscos vinha com uma mancha cor de palha (fios de pincel seco que o Meshy tingiu com a cor da tanga): some. Por baixo do risco novo fica o
    # ocre; fora dele, a pele mais próxima.
    r_, g_, b_ = cur.T; suja = (b_ < r_ * np.where(phi < 115, 1.235, 1.18)) & ~(g_ > r_ * 1.12) & ~((r_ > g_ * 1.45) & (r_ > .30)) & (s > -.03) & (s < .24) & (phi > 25)          # a pele tem o azul a 1,25 do vermelho ou mais
    novo = cur.copy(); pele = eh_pele(cur); gasto = R2.fbm(P, 38.); limpa = np.where(pele & (b_ > r_ * 1.25) & (s > -.06) & (s < .27))[0][::5]; coberto = np.zeros(len(P))
    for k, (s0, s1) in enumerate(faixas):
        q = red & (s > s0 - .012) & (s < s1 + .012) & (phi > 8) & (phi < 56); b, a_ = np.polyfit(phi[q], s[q], 1); res = s[q] - (a_ + b * phi[q]); meia = float(np.percentile(res, 90) - np.percentile(res, 10)) / 2 + .0012
        centro = a_ + b * np.minimum(phi, 100.) + .0016 * (R1.fbm(P, 9.) - .5) * 2; d = meia - np.abs(s - centro)
        fio = R3(np.stack([s * 380., np.full(len(s), 3.7 + k), np.zeros(len(s))], 1), 1.)            # os fios do pincel correm em volta do braço: a ponta acaba cada fio num lugar
        entra = np.clip((phi - 30.) / 12., 0, 1); sai = np.clip((148. + 30. * (fio - .5) - phi) / 10., 0, 1); seco = np.clip(1.25 - np.clip((phi - 96.) / 50., 0, 1) * (.55 + 1.3 * fio), 0, 1)
        al = suave(d, .0013) * entra * sai * seco * np.clip((.665 - gasto) / .05, 0, 1) * (phi > 0); al = np.where(pele | suja | red, al, 0.); coberto = np.maximum(coberto, al); al = al[:, None]; novo = novo * (1 - al) + OCRE * al; conta['riscos'] += float(al.sum())
        diz(f'[pintura] braço {"E" if sx > 0 else "D"}, risco {k + 1}: ao longo do braço {s0:.3f} a {s1:.3f}, meia largura {meia * 1000:.1f} mm, desce {b * 1000:.3f} mm por grau; pintado por trás {int(al.sum())} texels')
    resta = np.where(suja & (coberto < .98))[0]
    for i0 in range(0, len(resta), 400):
        j = resta[i0:i0 + 400]; perto = limpa[((P[j][:, None, :] - P[limpa][None, :, :]) ** 2).sum(-1).argmin(1)]; k_ = (1 - coberto[j])[:, None]; novo[j] = novo[j] * (1 - k_) + cur[perto] * k_
    diz(f'[pintura] braço {"E" if sx > 0 else "D"}: mancha cor de palha na ponta dos riscos, {int(suja.sum())} texels limpos'); return novo


def regioes(Wt, nomes, principal):
    """As partes do corpo pelos pesos (Wt: vértices soldados x ossos, somando 1; nomes: os ossos; principal: a ilha do corpo)."""
    def soma(*pre): return sum(Wt[:, i] for i, a in enumerate(nomes) if any(a.startswith(p) for p in pre))
    return dict(principal=principal, tronco=principal & (soma('quadril', 'coluna', 'torax', 'ombro', 'pescoco', 'barriga') > .5), cabeca=principal & (soma('cabeca', 'mandibula', 'orelha', 'sobrancelha') > .5),
                braco_E=principal & (soma('braco_E', 'antebraco_E', 'braco_t_E', 'antebraco_t_E') > .5), braco_D=principal & (soma('braco_D', 'antebraco_D', 'braco_t_D', 'antebraco_t_D') > .5),
                perna_E=principal & (soma('coxa_E', 'nadega_E', 'canela_E') > .5), perna_D=principal & (soma('coxa_D', 'nadega_D', 'canela_D') > .5))


def costas(px, Q, tri, uvl, ed, regiao, debug=None):
    """Pinta as costas em px (H, W, 4), no lugar. Q: vértices soldados; tri: triângulos (índices soldados); uvl: UV de cada canto, na ordem dos triângulos;
    regiao: máscaras por vértice ('tronco', 'principal'...). Devolve quantos texels cada camada pintou."""
    H, W = px.shape[:2]; N, nf = normais(Q, tri); conta = dict(claro=0., sombra=0., linha=0., ocre=0., cicatriz=0., musgo=0., riscos=0.)
    costas_v = regiao['tronco'] & (N[:, 1] > .25)
    def no_corpo(x, z): d = (Q[costas_v, 0] - x) ** 2 + (Q[costas_v, 2] - z) ** 2; return np.array((x, float(Q[costas_v, 1][d.argmin()]), z))
    centros = [no_corpo(*c) for c, r in MUSGO_COSTAS]; raios = [r for c, r in MUSGO_COSTAS]
    do_tronco = np.where(regiao['tronco'][tri].all(1) & (Q[tri].mean(1)[:, 1] > .0))[0]; iy, ix, P, Ns, fs = colhe(do_tronco, tri, uvl, Q, N, W, H); cur = px[iy, ix, :3].astype(float)
    novo = pinta_tronco(P, Ns, cur, conta); px[iy, ix, :3] = novo
    perto = np.zeros(len(Q), bool)
    for c, r in zip(centros, raios): perto |= np.linalg.norm(Q - c, axis=1) < r + .06
    do_musgo = np.where(regiao['principal'][tri].all(1) & perto[tri].any(1))[0]; iy, ix, P, Ns, fs = colhe(do_musgo, tri, uvl, Q, N, W, H); cur = px[iy, ix, :3].astype(float)
    px[iy, ix, :3] = pinta_musgo(P, Ns, cur, cur.copy(), centros, raios, conta)
    for lado in ('braco_E', 'braco_D'):
        do_braco = np.where(regiao[lado][tri].all(1))[0]; iy, ix, P, Ns, fs = colhe(do_braco, tri, uvl, Q, N, W, H); px[iy, ix, :3] = pinta_riscos(P, px[iy, ix, :3].astype(float), conta)
    saiote(px, Q, tri, uvl, conta)
    return {k: int(v) for k, v in conta.items()}


def saiote(px, Q, tri, uvl, conta, diz=print):
    """O saiote de palha é uma casca por cima da pele inteira dos quadris, e a pele fura a casca quando a coxa dobra (sentado, levantando-se, no golpe). No miolo, longe da barra de baixo e
    da de cima, essa pele nunca aparece por si: recebe a cor da palha que está por cima dela, e onde furar não se vê. A pele perto das barras fica pele: é ela que aparece quando a palha
    se mexe. Os riscos e as pontas que o Meshy tingiu de azul na própria palha passam ao tom da palha, com a mesma luz."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    H, W = px.shape[:2]; N, nf = normais(Q, tri); cen = Q[tri].mean(1); zona = np.where((cen[:, 2] > .62) & (cen[:, 2] < 1.46) & (np.abs(cen[:, 0]) < .56) & (np.abs(cen[:, 1]) < .45))[0]
    fr = np.zeros(len(tri))
    for f, sy, sx, q, l1, l2, l3 in texels(zona, uvl, W, H, 0.): c = px[sy, sx, :3][q]; fr[f] = (eh_pele(c) | eh_musgo(c)).mean()
    # o corpo é a maior ilha de faces ligadas cor de pele ou de musgo; o resto da zona é a palha, a corda e os nós
    azul = zona[fr[zona] > .05]; r = np.arange(len(Q)); e = np.concatenate([tri[azul][:, [0, 1]], tri[azul][:, [1, 2]]])
    while True:
        t = r.copy(); np.minimum.at(t, e[:, 0], r[e[:, 1]]); np.minimum.at(t, e[:, 1], r[e[:, 0]]); t = t[t]
        if (t == r).all(): break
        r = t
    area = np.linalg.norm(np.cross(Q[tri[:, 1]] - Q[tri[:, 0]], Q[tri[:, 2]] - Q[tri[:, 0]]), axis=1) / 2; ids = r[tri[azul][:, 0]]; u, inv = np.unique(ids, return_inverse=True); corpo = np.zeros(len(tri), bool)
    corpo[azul[ids == u[np.bincount(inv, area[azul]).argmax()]]] = True; casca = zona[~corpo[zona]]
    iy, ix, P, Ns, fs = colhe(casca, tri, uvl, Q, N, W, H); cur = px[iy, ix, :3].astype(float); lum = np.array((.299, .587, .114)); azulado = eh_pele(cur); palha = (cur[:, 0] > cur[:, 2] * 1.25) & (cur[:, 0] < cur[:, 1] * 1.6) & (cur @ lum > .2)
    tom = cur[palha].mean(0); tom = tom / (tom @ lum); L = (cur[azulado] @ lum)[:, None]; px[iy[azulado], ix[azulado], :3] = tom * L; conta['palha'] = float(azulado.sum())
    # a barra de baixo e a de cima da casca, por ângulo em volta do corpo (graus: 0 = frente, positivo = esquerda dele). As abas não contam como barra: por baixo delas a coxa aparece.
    ang = np.degrees(np.arctan2(P[:, 0], -P[:, 1])); k = np.clip(((ang + 180) / 5).astype(int), 0, 71); baixo = np.full(72, 9.); alto = np.zeros(72); np.minimum.at(baixo, k, P[:, 2]); np.maximum.at(alto, k, P[:, 2])
    def lisa(v, f): v = f([np.roll(v, i) for i in (-1, 0, 1)], 0); return sum(np.roll(v, i) for i in (-1, 0, 1)) / 3
    meio = np.abs(np.arange(72) * 5 + 2.5 - 180); baixo = np.where((meio < 55) | (meio > 145), np.maximum(baixo, SAIOTE_FUNDO), baixo); baixo = lisa(baixo, np.max); alto = lisa(alto, np.min)
    coberta = np.where(corpo & (cen[:, 2] > SAIOTE_FUNDO - .08) & (cen[:, 2] < 1.44))[0]; iy, ix, P, Ns, fs = colhe(coberta, tri, uvl, Q, N, W, H); g = (np.degrees(np.arctan2(P[:, 0], -P[:, 1])) + 180) / 5 - .5
    volta = lambda v: np.interp(g, np.arange(-1, 73), np.r_[v[-1], v, v[0]]); d = np.minimum(P[:, 2] - volta(baixo) - SAIOTE_BARRA[0], volta(alto) - SAIOTE_BARRA[1] - P[:, 2]); m = np.where(d > -BEIRA)[0]
    # a cor de fora: de cada bloco de 2 x 2 texels sai um raio pela normal; o último encontro com a casca até 14 cm é a palha que se vê por cima
    eh_casca = np.zeros(len(tri), bool); eh_casca[casca] = True; bv = BVHTree.FromPolygons(Q.tolist(), tri.tolist()); blocos, primeiro, de = np.unique((iy[m] // 2) * W + ix[m] // 2, return_index=True, return_inverse=True)
    cor = np.zeros((len(blocos), 3)); achou = np.zeros(len(blocos), bool); Pm, Nm = P[m][primeiro], Ns[m][primeiro]
    for i in range(len(blocos)):
        v = Vector(Nm[i]); p = Vector(Pm[i]) + v * 2e-4; resta = .14
        for _ in range(8):
            h, nn, f, di = bv.ray_cast(p, v, resta)
            if f is None: break
            if eh_casca[f] and nn @ v > 0:
                a, b, c = (Q[j] for j in tri[f]); q = np.array(h); v0, v1, v2 = b - a, c - a, q - a; d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1; den = d00 * d11 - d01 * d01
                if abs(den) > 1e-18:
                    w1 = (d11 * d20 - d01 * d21) / den; w2 = (d00 * d21 - d01 * d20) / den; t = (1 - w1 - w2) * uvl[3 * f] + w1 * uvl[3 * f + 1] + w2 * uvl[3 * f + 2]
                    cor[i] = px[min(H - 1, max(0, int(t[1] * H))), min(W - 1, max(0, int(t[0] * W))), :3]; achou[i] = True
            p = h + v * 2e-4; resta -= di
            if resta <= 0: break
    if not achou.all():                         # sem palha por cima (uma fresta): a cor do bloco vizinho mais próximo
        ok = np.where(achou)[0][::3]
        for j in np.array_split(np.where(~achou)[0], max(1, int((~achou).sum()) // 400)): cor[j] = cor[ok[((Pm[j][:, None] - Pm[ok][None]) ** 2).sum(-1).argmin(1)]]
    antes = px[iy[m], ix[m], :3].astype(float); al = (suave(d[m]) * (eh_pele(antes) | eh_musgo(antes)))[:, None]; px[iy[m], ix[m], :3] = antes * (1 - al) + cor[de] * al; conta['saiote'] = float(al.sum())      # atrás, a palha de fora é o próprio corpo: fica como está
    # a tira que passa entre as pernas, da aba da frente à de trás: fios de palha ao longo dela, mais escuros (é sombra), que se juntam no meio e desfiam na beira
    vao = np.where(corpo & (np.abs(cen[:, 0]) < .27) & (cen[:, 2] > .97) & (cen[:, 2] < 1.30))[0]; iy, ix, P, Ns, fs = colhe(vao, tri, uvl, Q, N, W, H); ax = np.abs(P[:, 0]); yb = np.clip(((P[:, 1] + .30) / .01).astype(int), 0, 65)
    meio_ = (ax < .025) & (Ns[:, 2] < .3); cont = np.bincount(yb[meio_], minlength=66); fundo = np.bincount(yb[meio_], P[meio_, 2], 66) / np.maximum(cont, 1); tem = cont > 20; fundo = np.interp(np.arange(66), np.where(tem)[0], fundo[tem])
    hw = np.interp(P[:, 1], *zip(*VAO)); u = P[:, 0] / hw; ao = P[:, 1]
    desfia = .010 * (R2(np.stack([np.sign(P[:, 0]) * 5., ao * 70., np.zeros(len(u))], 1), 1.) - .5); dv = np.minimum(np.minimum(hw + desfia - ax, P[:, 2] - np.interp((ao + .30) / .01 - .5, np.arange(66), fundo) + .016), 1.245 - P[:, 2])
    escuro, claro = np.percentile(cur[palha], 22, axis=0) * .84, np.percentile(cur[palha], 55, axis=0) * .86; dado = np.random.RandomState(5); onda_ = lambda a, f, g: a * np.sin(ao * f + g); d_ = np.full(len(u), -1.); t_ = np.full(len(u), -1.)
    for i in range(7):                          # as dobras: tiras escuras de beira recortada, que afinam nas duas pontas
        c0, larg, y0, comp = -.86 + i * .287 + dado.uniform(-.06, .06), dado.uniform(.0050, .0095), dado.uniform(-.17, .10), dado.uniform(.13, .22); q = np.clip((ao - y0) / comp, 0, 1); d_ = np.maximum(d_, larg * np.sqrt(np.clip(4 * q * (1 - q), 0, 1)) - np.abs(u - c0 - onda_(.035, 21., i * 1.7)) * hw - 9. * ((q <= 0) | (q >= 1)))
    for i in range(16):                         # os fios: traços finos ao longo da tira, cada um com o seu começo e o seu fim
        c0, y0, comp = -.93 + i * .124 + dado.uniform(-.04, .04), dado.uniform(-.20, .20), dado.uniform(.06, .15); q = np.clip((ao - y0) / comp, 0, 1); t_ = np.maximum(t_, .0013 * np.sqrt(np.clip(4 * q * (1 - q), 0, 1)) - np.abs(u - c0 - onda_(.030, 17., i * 2.3)) * hw - 9. * ((q <= 0) | (q >= 1)))
    k_ = suave(d_)[:, None]; c_ = claro * (1 - k_) + escuro * k_; risco = suave(t_, .0008)[:, None]; c_ = c_ * (1 - risco * .5)
    beira = np.clip(1 - dv / .004, 0, 1)[:, None] * .6; c_ = c_ * (1 - beira); al = suave(dv)[:, None]; px[iy, ix, :3] = px[iy, ix, :3] * (1 - al) + c_ * al; conta['tira'] = float(al.sum())
    diz(f'[pintura] saiote: {len(casca)} faces de palha e corda, {int(azulado.sum())} texels azulados passados ao tom da palha; pele coberta {len(coberta)} faces, miolo {len(m)} texels ({len(blocos)} raios, {int((~achou).sum())} sem palha por cima)')


def estende(px, tri_faces, uvl, voltas=8, reserva=None):
    """As ilhas do atlas sangram para fora: o texel que nenhum triângulo usa copia o vizinho que algum usa (os mipmaps não puxam a cor antiga para a beira das ilhas).
    'reserva' (H, W) marca texels que contam como usados sem triângulo que os cubra: as amostras de cor, em que as faces têm os três cantos no mesmo ponto."""
    H, W = px.shape[:2]; usado = np.zeros((H, W), bool)
    for f, sy, sx, q, l1, l2, l3 in texels(tri_faces, uvl, W, H, 0.): usado[sy, sx] |= q
    if reserva is not None: usado |= reserva
    cheio = usado.copy(); c = px[..., :3].copy()
    for _ in range(voltas):
        soma = np.zeros_like(c); n = np.zeros((H, W))
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            v = np.roll(cheio, (dy, dx), (0, 1)); cc = np.roll(c, (dy, dx), (0, 1)); soma += cc * v[..., None]; n += v
        nv = ~cheio & (n > 0); c[nv] = soma[nv] / n[nv][:, None]; cheio |= nv
    px[..., :3] = c; return int(usado.sum()), int((cheio & ~usado).sum())


# ------------------------------------------------------------------ bancada sem Blender: a pintura sobre o mapa de texels (tro_pinta_ve.py --mapa), vista por trás
if __name__ == '__main__':
    import sys
    from PIL import Image
    a = np.load(sys.argv[1]); saida = sys.argv[2]; ppm = float(sys.argv[3]) if len(sys.argv) > 3 else 1500.; P = a[:, :3].astype(float); cur = a[:, 3:6].astype(float); Ns = a[:, 6:9].astype(float); reg = a[:, 9]
    conta = dict(claro=0., sombra=0., linha=0., ocre=0., cicatriz=0., musgo=0., riscos=0.); novo = cur.copy(); t = (reg == 1) & (P[:, 1] > .0); novo[t] = pinta_tronco(P[t], Ns[t], cur[t], conta)
    cv = t & (Ns[:, 1] > .25); cx_, cy_, cz_ = P[cv][::7].T
    centros = [np.array((c[0], cy_[((cx_ - c[0]) ** 2 + (cz_ - c[1]) ** 2).argmin()], c[1])) for c, r in MUSGO_COSTAS]; raios = [r for c, r in MUSGO_COSTAS]
    m = (P[:, 1] > -.05) & (reg > 0); novo[m] = pinta_musgo(P[m], Ns[m], cur[m], novo[m], centros, raios, conta); print({k: int(v) for k, v in conta.items()})
    x0, x1, z0, z1 = -.50, .50, 1.38, 2.38; v = (Ns[:, 1] > .0) & (P[:, 1] > .0) & (reg > 0) & (P[:, 0] > x0) & (P[:, 0] < x1) & (P[:, 2] > z0) & (P[:, 2] < z1)
    Wd, Hd = int((x1 - x0) * ppm), int((z1 - z0) * ppm); im = np.full((Hd, Wd * 2 + 12, 3), 38, np.uint8); o = np.argsort(P[v][:, 1]); ix = ((x1 - P[v][:, 0][o]) * ppm).astype(int); iy = ((z1 - P[v][:, 2][o]) * ppm).astype(int)
    for j, c in enumerate((cur, novo)):
        cc = (np.clip(c[v][o], 0, 1) * 255).astype(np.uint8)
        for dx in (0, 1, 2):
            for dy in (0, 1, 2): im[np.clip(iy + dy, 0, Hd - 1), np.clip(ix + dx, 0, Wd - 1) + j * (Wd + 12)] = cc
    Image.fromarray(im).save(saida, quality=93); print(saida, im.shape)
