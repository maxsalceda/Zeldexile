"""Os olhos do Troll da Lapa: uma chapa branca por cima de cada órbita e a pálpebra que a fecha.

O modelo do Meshy traz o olho como uma fenda de 3 x 2 cm na pele, com uma casca branca por trás: só aparece o que passa pela fenda
(60% da largura do desenho de conceito), e de cima ou de lado a sobrancelha e a ponte do nariz o tapam. Aqui o olho é refeito por fora:
uma chapa em amêndoa, inclinada, que nasce dentro da sobrancelha, sai por baixo do beiral dela e desce até a pele por baixo e dos lados.
De frente, a beira de cima do olho é o próprio beiral, como no desenho de conceito. A pálpebra é outra chapa igual, 2 mm à frente, com um
chanfro escuro (os cílios) na beira de baixo; o osso dela a achata contra uma linha reta que corre por dentro da sobrancelha, e é lá
dentro que ela fica enquanto o olho está aberto.

O desenho é feito num plano por olho, que é o rosto visto de frente, da altura do herói: 'a' corre para fora do rosto, 'b' para cima,
'h' para quem olha. O contorno é o mesmo nos dois olhos (espelhado) e a inclinação da chapa também; só a altura dela se acerta à pele
de cada órbita. Só numpy: a bancada (tro_olhos_ve.py) e o rig (tro_rig.py) usam o mesmo código.

Uso sem Blender (desenha as órbitas vistas do plano de desenho, com o contorno por cima, e escreve as medidas):
    python Tools/Troll/tro_olhos.py cabeca.npz troll_cor.png saida.jpg"""
import math
import numpy as np

MEIO = -.006                    # o meio do rosto (a ponte do nariz não está em x = 0)
INCLINA, ABRE = 6., 12.         # o plano de desenho é o rosto visto de frente: olha 6 graus para baixo e 12 para fora
CENTRO = (.062, -.305, 2.343)   # origem do plano: (distância ao meio do rosto, y, z), sobre a parede da órbita
PLACA = (35., 31.)              # a chapa olha 35 graus para baixo e 31 para fora: é como a pele corre do pé da órbita ao teto dela, na média das duas
# Onde começa o beiral da sobrancelha, visto de frente (a, b), na mais baixa das duas órbitas: daí para cima a chapa e a pálpebra ficam
# dentro da sobrancelha. Para fora de TETO_FIM não há beiral (a pele sobe em rampa) e a beira de cima do olho é a da própria chapa.
TETO = ((-.030, -.0085), (-.026, -.0080), (-.022, -.0065), (-.018, -.0040), (-.014, .0010), (-.010, .0035), (-.006, .0065), (-.002, .0095), (.002, .0115), (.006, .0135), (.010, .0140), (.018, .0145))
TETO_FIM, MARGEM = .019, .002
# O contorno, igual nos dois olhos. A beira de cima é reta e fica toda dentro da sobrancelha: vai de C0 (por cima da ponta de dentro) a C1
# (onde o beiral acaba), 2 a 3 mm acima do trecho quase horizontal do beiral; é contra ela que a pálpebra se achata. A volta, de C1 a C0,
# desce pela ponta de fora, gorda, faz a barriga, a ponta de dentro junto ao nariz e sobe por dentro da sobrancelha.
C0, C1 = (-.0265, .0160), (.0180, .0185)
VOLTA = ((.0205, .0163), (.0235, .0144), (.0265, .0122), (.0292, .0096), (.0310, .0064), (.0312, .0034), (.0294, .0010), (.0260, -.0008), (.0215, -.0026), (.0165, -.0046), (.0115, -.0068), (.0060, -.0089),
         (.0000, -.0104), (-.0065, -.0109), (-.0125, -.0104), (-.0180, -.0092), (-.0228, -.0076), (-.0258, -.0048), (-.0272, .0000), (-.0275, .0070))
NT, NR = 12, 44                 # lados do contorno: na beira de cima e na volta
ORLA = .0024                    # largura da orla azul-gelo
FOLGA_CHAPA, FOLGA_BEIRA, FOLGA_PALP, ENTRA = .0013, .0003, .0020, .0006   # a chapa passa 1,3 mm à frente da pele no miolo e 0,3 na beira (pele por cima da beira dá recorte serrilhado); a pálpebra, 2 mm à frente da chapa; a beira que alcança a pele entra 0,6 mm nela
CAI_CHAPA, CAI_PALP = .003, .014                                 # quanto a beira desce para alcançar a pele: a da chapa pouco (onde a órbita é funda, fica solta por cima da cova); a da pálpebra tudo, para fechar o olho por inteiro
SOBRA = .0015                   # quanto a pálpebra é maior que a chapa, em toda a volta
CILIO = (.0022, .0018)          # a linha dos cílios: o chanfro da beira e uma faixa plana por dentro dele
RECUO = .010                    # a chapa recua até 1 cm para acompanhar a pele ao longo do olho
ABERTA, RECOLHE = .02, .15      # altura da pálpebra com o olho aberto (fração da fechada); abaixo de RECOLHE ela encolhe também ao comprido e some dentro da sobrancelha
FIXA = (.20, -.97, .10)         # normal de todos os cantos da chapa e da pálpebra do olho esquerdo (luz igual na peça toda; no direito, x troca de sinal)
# As quatro cores dos olhos moram num canto livre da pintura do corpo (linha e coluna contadas de baixo e da esquerda, em pixels; quadrados de
# LADO): nome -> (canto, cor, alfa). Alfa 1 acende (Goblin.shader); alfa 0,5 é pele, que recebe a cor do tier. A pálpebra tem a cor da faixa
# escura que o Meshy pintou em volta da órbita, para sumir nela quando fecha.
AMOSTRA = dict(olho=((1791, 1956), (.93, .98, 1.), 1.), orla=((1791, 1996), (.62, .86, 1.), 1.), palp=((1831, 1956), (.218, .259, .332), .5), cilio=((1831, 1996), (.135, .172, .228), .5))
LADO = 40                       # os quadrados encostam uns nos outros: nenhuma cor de fora entra entre duas amostras
FUNDO = (.150, .180, .235)      # o branco do olho do Meshy, que fica atrás da chapa, vira fundo escuro de órbita
VISTAS = dict(frente=(0, 0), fora25=(25, 0), fora42=(42, 0), fora60=(60, 0), dentro25=(-25, 0), dentro42=(-42, 0), dentro60=(-60, 0), baixo22=(0, -22), cima22=(0, 22), cima35=(0, 35))


def unit(v): v = np.asarray(v, float); return v / np.linalg.norm(v)


def plano(sg):
    """O plano de desenho do olho do lado sg (+1 o esquerdo dele): origem e os eixos a (para fora), b (para cima), h (para quem olha)."""
    p, y = math.radians(INCLINA), math.radians(ABRE); h = np.array([sg * math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), -math.sin(p)])
    a = unit(np.cross(h, (0, 0, 1))); a = a if a[0] * sg > 0 else -a; b = unit(np.cross(a, h)); b = b if b[2] > 0 else -b
    return np.array([MEIO + sg * CENTRO[0], CENTRO[1], CENTRO[2]]), a, b, h


def raios(V, tris, O, D, lote=1500):
    """Primeiro encontro de cada raio (origens O, direção comum D) com os triângulos: distância (inf sem encontro), triângulo e baricêntricas."""
    D = unit(D); v0 = V[tris[:, 0]]; e1 = V[tris[:, 1]] - v0; e2 = V[tris[:, 2]] - v0; pv = np.cross(D, e2); det = (e1 * pv).sum(1); ok = np.abs(det) > 1e-14; inv = np.where(ok, 1. / np.where(ok, det, 1.), 0.)
    dist = np.full(len(O), np.inf); qual = np.full(len(O), -1); bar = np.zeros((len(O), 2))
    for i in range(0, len(O), lote):
        tv = O[i:i + lote, None, :] - v0[None]; u = (tv * pv[None]).sum(-1) * inv; qv = np.cross(tv, e1[None]); v = (qv * D).sum(-1) * inv; t = (qv * e2[None]).sum(-1) * inv
        bom = ok[None] & (u >= -1e-9) & (v >= -1e-9) & (u + v <= 1 + 1e-9) & (t > 1e-9); t = np.where(bom, t, np.inf); k = t.argmin(1); r = np.arange(len(k))
        dist[i:i + lote] = t[r, k]; qual[i:i + lote] = np.where(np.isfinite(t[r, k]), k, -1); bar[i:i + lote, 0] = u[r, k]; bar[i:i + lote, 1] = v[r, k]
    return dist, qual, bar


class Campo:
    """A pele da órbita vista do plano de desenho: a altura h de cada ponto (a, b), numa grade de meio milímetro."""
    def __init__(c, V, tris, sg, passo=.0005, caixa=(-.040, .046, -.030, .062)):
        c.o, c.a, c.b, c.h = plano(sg); c.sg = sg; c.passo = passo; c.A = np.arange(caixa[0], caixa[1] + 1e-9, passo); c.B = np.arange(caixa[2], caixa[3] + 1e-9, passo)
        cen = V[tris].mean(1) - c.o; perto = (np.abs(cen @ c.a) < .075) & (np.abs(cen @ c.b) < .07) & (cen @ c.h > -.08); c.tris = tris[perto]; c.quais = np.where(perto)[0]; c.V = V
        ga, gb = np.meshgrid(c.A, c.B); O = c.o + ga.ravel()[:, None] * c.a + gb.ravel()[:, None] * c.b + .25 * c.h
        d, k, bar = raios(V, c.tris, O, -c.h); c.H = (.25 - d).reshape(ga.shape); c.K = np.where(k >= 0, c.quais[np.maximum(k, 0)], -1).reshape(ga.shape); c.bar = bar.reshape(ga.shape + (2,))
        c.H = np.where(np.isfinite(c.H), c.H, -.08)
    def ind(c, a, b): return np.clip(np.rint((np.asarray(b) - c.B[0]) / c.passo).astype(int), 0, len(c.B) - 1), np.clip(np.rint((np.asarray(a) - c.A[0]) / c.passo).astype(int), 0, len(c.A) - 1)
    def alt(c, a, b, raio=0.):
        """Altura da pele em (a, b); com raio, a mais alta nessa vizinhança."""
        j, i = c.ind(a, b)
        if raio <= 0: return c.H[j, i]
        n = int(math.ceil(raio / c.passo)); m = np.full(np.shape(j), -np.inf)
        for dj in range(-n, n + 1):
            for di in range(-n, n + 1):
                if dj * dj + di * di <= n * n: m = np.maximum(m, c.H[np.clip(j + dj, 0, len(c.B) - 1), np.clip(i + di, 0, len(c.A) - 1)])
        return m
    def ponto(c, a, b, h): return c.o + np.asarray(a)[..., None] * c.a + np.asarray(b)[..., None] * c.b + np.asarray(h)[..., None] * c.h


def catmull(P, n):
    """Curva lisa pelos pontos P[1] a P[-2] (P[0] e P[-1] só dão a direção nas pontas)."""
    P = np.asarray(P, float); sai = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(n):
            t = k / n; sai.append(.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    sai.append(P[-2]); return np.array(sai)


def passo_igual(linha, n, fecha=False):
    """Pontos a passo igual ao longo da linha: n + 1 se ela é aberta (as pontas ficam), n se é fechada."""
    if fecha: linha = np.vstack([linha, linha[:1]])
    seg = np.linalg.norm(np.diff(linha, axis=0), axis=1); ac = np.concatenate(([0.], np.cumsum(seg))); s = ac[-1] * np.arange(n + (0 if fecha else 1)) / n; k = np.clip(np.searchsorted(ac, s, 'right') - 1, 0, len(seg) - 1)
    return linha[k] + (linha[k + 1] - linha[k]) * ((s - ac[k]) / np.maximum(seg[k], 1e-12))[:, None]


def contorno():
    """O contorno do olho, NT + NR pontos: os NT + 1 primeiros são a beira de cima, reta, do canto de dentro ao de fora; o resto é a volta."""
    c0, c1 = np.array(C0), np.array(C1); cima = np.array([c0 + (c1 - c0) * k / NT for k in range(NT + 1)])
    P = [c1 - (c1 - c0) * .25, c1] + [np.array(p) for p in VOLTA] + [c0, c0 + (c0 - np.array(VOLTA[-1]))]; return np.vstack([cima, passo_igual(catmull(P, 12), NR)[1:-1]])


def dentro(poli, a, b):
    """Quais pontos (a, b) caem dentro do contorno."""
    a = np.asarray(a, float); b = np.asarray(b, float); q = np.roll(poli, -1, 0); c = np.zeros(a.shape, bool)
    for (x0, y0), (x1, y1) in zip(poli, q):
        c ^= ((y0 > b) != (y1 > b)) & (a < x0 + (x1 - x0) * (b - y0) / np.where(y1 == y0, 1e-12, y1 - y0))
    return c


def para_dentro(poli, d):
    """O contorno recuado d para dentro (d negativo: para fora). A normal de cada ponto vem dos vizinhos; o canto agudo recua menos para não cruzar."""
    tg = np.roll(poli, -1, 0) - np.roll(poli, 1, 0); tg /= np.linalg.norm(tg, axis=1, keepdims=True); nr = np.stack([-tg[:, 1], tg[:, 0]], 1); c = poli.mean(0)
    nr = np.where(((c - poli) * nr).sum(1, keepdims=True) < 0, -nr, nr); raio = np.linalg.norm(c - poli, axis=1); return poli + nr * np.minimum(d, raio * .32)[:, None]


def malha(campo, r0, faixas, miolo, h_plano, solta, cai):
    """Chapa plana sobre o anel r0 (pontos (a, b) do plano de desenho): anéis a 'faixas' metros para dentro, outros encolhidos para o
    meio ('miolo') e o centro. h_plano(a, b) dá a altura da chapa; a beira desce até a pele (no máximo 'cai'), menos onde 'solta' é 1.
    Devolve (pontos, triângulos, anel de cada triângulo, (a, b) de cada vértice, quanto cada vértice da beira desceu)."""
    m = len(r0); AB = [r0]; ac = 0.
    for f in faixas: ac += f; AB.append(para_dentro(r0, ac))
    c = AB[-1].mean(0); AB += [c + (AB[-1] - c) * f for f in miolo] + [c[None]]; n_an = len(AB) - 1; ab = np.concatenate(AB); h = h_plano(ab[:, 0], ab[:, 1])
    desce = np.clip(h[:m] - (campo.alt(r0[:, 0], r0[:, 1]) - ENTRA), 0., cai) * (1 - solta); h[:m] -= desce; tris, anel = [], []
    for k in range(n_an - 1):
        for j in range(m):
            a0, a1, b0, b1 = k * m + j, k * m + (j + 1) % m, (k + 1) * m + j, (k + 1) * m + (j + 1) % m; tris += [(a0, a1, b1), (a0, b1, b0)]; anel += [k, k]
    for j in range(m): tris.append(((n_an - 1) * m + j, (n_an - 1) * m + (j + 1) % m, n_an * m)); anel.append(n_an - 1)
    P = campo.ponto(ab[:, 0], ab[:, 1], h); tris = np.array(tris); nf = np.cross(P[tris[:, 1]] - P[tris[:, 0]], P[tris[:, 2]] - P[tris[:, 0]])
    if (nf @ campo.h).sum() < 0: tris = tris[:, ::-1]
    return P, tris, np.array(anel), ab, desce


def fecha(P, topo, baixo, k, eixo=None):
    """Os pontos da pálpebra com ela a k da altura (1 fechada, ABERTA aberta): é o que o osso faz. Ela se achata contra a beira de cima (escala
    no eixo 'baixo', em volta de 'topo') e, abaixo de RECOLHE, encolhe também ao longo dessa beira ('eixo'), para sumir dentro da sobrancelha."""
    Q = P - np.outer((P - topo) @ baixo, baixo) * (1 - k)
    return Q if eixo is None or k >= RECOLHE else Q - np.outer((Q - topo) @ eixo, eixo) * (1 - k / RECOLHE)


def a_vista(P, T, sel, V, tris, sg, tapa=()):
    """Área (mm²) das faces 'sel' vista de cada direção de VISTAS, descontado o que a cabeça (V, tris) e as peças de 'tapa' escondem.
    Cada vista é (para o lado, para cima) em graus: 'fora' é o lado do próprio olho, 'dentro' o outro, por cima do nariz."""
    T = T[sel]; cen = P[T].mean(1); nf = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]) / 2; sai = {}
    for nome, (az, el) in VISTAS.items():
        az, el = math.radians(az * sg), math.radians(el); d = np.array([math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el)]); livre = ~np.isfinite(raios(V, tris, cen + d * 2e-4, d)[0])
        for Pt, Tt in tapa: livre &= ~np.isfinite(raios(Pt, Tt, cen + d * 2e-4, d)[0])
        sai[nome] = float((nf @ d)[livre & (nf @ d > 0)].sum() * 1e6)
    return sai


def teto(a):
    """A altura b em que começa o beiral da sobrancelha sobre cada a (infinito onde não há beiral)."""
    t = np.array(TETO); a = np.asarray(a, float); return np.where(a > TETO_FIM, np.inf, np.interp(a, t[:, 0], t[:, 1]))


def olhos(V, tris):
    """Chapa e pálpebra dos dois olhos, sobre a cabeça (V, tris) sem as pálpebras antigas. Devolve {+1: olho esquerdo, -1: direito}; em cada um:
    chapa e palp = (pontos, triângulos, tom de cada triângulo: 'olho', 'orla', 'palp' ou 'cilio'); topo, baixo e eixo = o ponto em volta do qual
    a pálpebra se achata, a direção em que fecha e a da beira de cima (a cabeça do osso, o eixo Y dele e o X); plano = a normal da chapa (o eixo Z
    do osso); normal = a de luz da chapa, igual na peça toda (de frente, para o branco nunca cair na sombra); normal_palp = a da pálpebra (a do plano dela,
    virada para baixo como o teto da órbita, para ela escurecer junto com a pele em volta); med = as medidas."""
    poli = contorno(); m = len(poli); solta = np.zeros(m); passo_t = np.linalg.norm(np.subtract(C1, C0)) / NT; sai = {}; aberto = lambda a, b: np.asarray(b) < teto(a) - MARGEM
    solta[:NT + 1] = np.clip(np.minimum(np.arange(NT + 1), NT - np.arange(NT + 1)) * passo_t / .004, 0., 1.); campos = {sg: Campo(V, tris, sg) for sg in (1, -1)}
    miolo = para_dentro(poli, .003); gs = np.arange(-.008, .0701, .001); rec = {}; base = {}; p_, y_ = math.radians(PLACA[0]), math.radians(PLACA[1]); ra = poli[aberto(poli[:, 0], poli[:, 1])]
    for sg, c in campos.items():
        # 1. o plano. A inclinação é a mesma nos dois olhos; a altura, em cada órbita, é a mais funda que deixa a folga sobre a pele em todo
        #    o miolo do olho que fica à vista (o que está por baixo do beiral) e em toda a beira à vista
        nor = np.array([sg * math.sin(y_) * math.cos(p_), -math.cos(y_) * math.cos(p_), -math.sin(p_)]); ga, gb = -(c.a @ nor) / (c.h @ nor), -(c.b @ nor) / (c.h @ nor)
        qa, qb = np.meshgrid(c.A[::2], c.B[::2]); na = dentro(miolo, qa.ravel(), qb.ravel()) & aberto(qa.ravel(), qb.ravel()); qa, qb = qa.ravel()[na], qb.ravel()[na]; h0 = float(max((c.alt(qa, qb) + FOLGA_CHAPA - ga * qa - gb * qb).max(), (c.alt(ra[:, 0], ra[:, 1]) + FOLGA_BEIRA - ga * ra[:, 0] - gb * ra[:, 1]).max()))
        hp0 = lambda a, b, h0=h0, ga=ga, gb=gb: h0 + ga * np.asarray(a) + gb * np.asarray(b); t0 = c.ponto(C0[0], C0[1], hp0(*C0)); e3 = unit(c.ponto(C1[0], C1[1], hp0(*C1)) - t0)
        baixo = unit(np.cross(e3, nor)); baixo = baixo if (c.ponto(*poli.mean(0), hp0(*poli.mean(0))) - t0) @ baixo > 0 else -baixo; ao_longo = lambda a, b, c=c, hp0=hp0, t0=t0, e3=e3: (c.ponto(a, b, hp0(a, b)) - t0) @ e3
        # 2. a curva: a chapa é um cilindro de geratrizes paralelas à direção em que a pálpebra fecha (assim a pálpebra corre por cima dela sem nunca
        #    a atravessar); ao longo do olho ela recua até onde a pele das duas órbitas deixa, o que dobra a ponta de dentro para a cova junto ao nariz
        sa = np.concatenate([ao_longo(qa, qb), ao_longo(ra[:, 0], ra[:, 1])]); so = np.concatenate([hp0(qa, qb) - c.alt(qa, qb) - FOLGA_CHAPA, hp0(ra[:, 0], ra[:, 1]) - c.alt(ra[:, 0], ra[:, 1]) - FOLGA_BEIRA]); r = np.full(len(gs), np.nan)
        for i, x in enumerate(gs):
            perto = np.abs(sa - x) < .001
            if perto.any(): r[i] = so[perto].min()
        ok = ~np.isnan(r); rec[sg] = np.clip(np.interp(gs, gs[ok], r[ok]), 0., RECUO); base[sg] = (hp0, nor, baixo, ao_longo, qa, qb, math.sqrt(1 + ga * ga + gb * gb), e3)
    rec = np.minimum(rec[1], rec[-1]); n_ = len(gs); ero = np.array([rec[max(0, i - 2):i + 3].min() for i in range(n_)]); liso = np.array([ero[max(0, i - 2):i + 3].mean() for i in range(n_)])
    for sg, c in campos.items():
        hp0, nor, baixo, ao_longo, qa, qb, obl, e3 = base[sg]; hp = lambda a, b: hp0(a, b) - np.interp(ao_longo(np.asarray(a, float), np.asarray(b, float)), gs, liso); hq = lambda a, b: hp(a, b) + FOLGA_PALP * obl
        # 3. as duas peças, com o mesmo contorno (a pálpebra um pouco maior)
        Pc, Tc, kc, abc, dc = malha(c, poli, (ORLA,), (.62, .28), hp, solta, CAI_CHAPA); grande = para_dentro(poli, -SOBRA); Pp, Tp, kp, abp, dp = malha(c, grande, CILIO, (.60, .25), hq, solta, CAI_PALP)
        topo = Pp[1:NT].mean(0); alto = float(((Pp - topo) @ baixo).max()); vo = grande[NT + 1:]; pf, pd = vo[vo[:, 0].argmax()], vo[vo[:, 0].argmin()]; cm = abp[Tp].mean(1)
        # a linha dos cílios: só na beira de baixo, de uma ponta à outra, e só no anel plano (a saia que desce até a pele fica da cor da pálpebra:
        # escura, de lado ela viraria uma parede preta)
        tom_p = np.where((kp == 1) & (cm[:, 1] < pd[1] + (cm[:, 0] - pd[0]) * (pf[1] - pd[1]) / (pf[0] - pd[0])), 'cilio', 'palp')
        ve = {k: a_vista(Pc, Tc, np.ones(len(Tc), bool), V, tris, sg, ((fecha(Pp, topo, baixo, k, e3), Tp),)) for k in (ABERTA, .5, 1.)}; fo = hp(qa, qb) - c.alt(qa, qb)
        solto = hp(poli[:, 0], poli[:, 1]) - c.alt(poli[:, 0], poli[:, 1]); solto_p = hq(grande[:, 0], grande[:, 1]) - c.alt(grande[:, 0], grande[:, 1]); av = aberto(poli[NT + 1:, 0], poli[NT + 1:, 1])
        med = dict(inclina=math.degrees(math.asin(-nor[2])), abre=math.degrees(math.atan2(sg * nor[0], -nor[1])), folga=(float(fo.min() * 1e3), float(np.median(fo) * 1e3), float(fo.max() * 1e3)), recuo=float(liso.max() * 1e3),
                   voa=float((solto[NT + 1:] - dc[NT + 1:] + ENTRA)[av].max() * 1e3), voa_palp=float(np.maximum(solto_p[NT + 1:] - dp[NT + 1:] + ENTRA, 0)[av].max() * 1e3),
                   cima=(float(-solto[:NT + 1].max() * 1e3), float(-solto[:NT + 1].min() * 1e3)), cima_palp=float(-solto_p[:NT + 1].max() * 1e3),
                   alto=alto * 1e3, largo=float(np.linalg.norm(Pp[NT] - Pp[0]) * 1e3), vista=ve, beira=(solto * 1e3, solto_p * 1e3))
        sai[sg] = dict(campo=c, poli=poli, grande=grande, chapa=(Pc, Tc, np.where(kc > 0, 'olho', 'orla')), palp=(Pp, Tp, tom_p), topo=topo, baixo=baixo, eixo=e3, plano=nor, normal=unit((sg * FIXA[0], FIXA[1], FIXA[2])), normal_palp=nor, med=med)
    return sai


def uv_tom(largura=2048, altura=2048):
    """O ponto da pintura (u, v) de cada tom: o meio da amostra. Todos os cantos de uma face vão para lá."""
    return {k: ((c + LADO / 2) / largura, (l + LADO / 2) / altura) for k, ((l, c), _, _) in AMOSTRA.items()}


def pinta(px, onde=None):
    """Acerta a pintura do corpo (px: altura x largura x 4, linha 0 embaixo): apaga o branco do olho do Meshy (em toda a pintura, ou só onde
    'onde' for verdadeiro) e pinta as quatro amostras. Devolve quantos pixels de branco apagou."""
    mx = px[..., :3].max(-1); branco = (mx > .8) & (mx - px[..., :3].min(-1) < .12)
    if onde is not None: branco &= onde
    for _ in range(3): e = branco.copy(); e[1:] |= branco[:-1]; e[:-1] |= branco[1:]; e[:, 1:] |= branco[:, :-1]; e[:, :-1] |= branco[:, 1:]; branco = e
    px[branco, :3] = FUNDO; px[branco, 3] = .5
    for (l, c), cor, alfa in AMOSTRA.values(): px[l:l + LADO, c:c + LADO, :3] = cor; px[l:l + LADO, c:c + LADO, 3] = alfa
    return int(branco.sum())


def relato(o, sg):
    """As medidas de um olho, em texto."""
    m = o['med']; v = m['vista']; L = 'esquerdo' if sg > 0 else 'direito'
    return ['[olhos] %s: chapa inclinada %.0f graus para baixo e %.0f para fora, recuada até %.1f mm nas pontas; folga sobre a pele no miolo à vista %.1f a %.1f mm (mediana %.1f); na volta, a beira da chapa fica até %.1f mm solta por cima da pele e a da pálpebra até %.1f; a beira de cima da chapa corre %.1f a %.1f mm para dentro da sobrancelha (a da pálpebra, %.1f no mínimo)'
            % (L, m['inclina'], m['abre'], m['recuo'], m['folga'][0], m['folga'][2], m['folga'][1], m['voa'], m['voa_palp'], *m['cima'], m['cima_palp']),
            '[olhos] %s: pálpebra de %.1f x %.1f mm; olho à vista (mm2) ' % (L, m['largo'], m['alto']) + '; '.join('%s: %s' % (('aberto', 'meio fechado', 'fechado')[i], ' '.join('%s %.0f' % (n, v[k][n]) for n in VISTAS)) for i, k in enumerate((ABERTA, .5, 1.)))]


if __name__ == '__main__':
    import sys
    from PIL import Image, ImageDraw
    d = np.load(sys.argv[1]); V, T, UV = d['V'], d['tris'][~d['palp']], d['UV'][~d['palp']]; tex = np.asarray(Image.open(sys.argv[2]).convert('RGB'))[::-1] / 255.; Ht, Wt = tex.shape[:2]; K = 12; quadros = []; O = olhos(V, T)
    cf = tex[np.clip((UV.mean(1)[:, 1] * Ht).astype(int), 0, Ht - 1), np.clip((UV.mean(1)[:, 0] * Wt).astype(int), 0, Wt - 1)]; alvo = (cf.max(1) > .8) & (cf.max(1) - cf.min(1) < .12) & (V[T].mean(1)[:, 2] > 2.3) & (V[T].mean(1)[:, 2] < 2.4) & (V[T].mean(1)[:, 1] < -.25)
    for sg in (-1, 1):
        o = O[sg]; c = o['campo']; k = c.K; w = c.bar; ok = k >= 0; fi = np.where(ok, k, 0); uv = UV[fi, 0] * (1 - w[..., 0] - w[..., 1])[..., None] + UV[fi, 1] * w[..., :1] + UV[fi, 2] * w[..., 1:]
        cor = tex[np.clip((uv[..., 1] * Ht).astype(int), 0, Ht - 1), np.clip((uv[..., 0] * Wt).astype(int), 0, Wt - 1)]; cor = np.where(ok[..., None], cor, 0.)
        nivel = np.floor(c.H / .004); lin = (nivel != np.roll(nivel, 1, 0)) | (nivel != np.roll(nivel, 1, 1)); cor2 = np.clip(cor * 1.5 + .05, 0, 1); cor2[lin] = cor2[lin] * .55 + np.array((.9, .5, .1)) * .45
        img = Image.fromarray((cor2[::-1] * 255).astype(np.uint8)).resize((len(c.A) * K // 2, len(c.B) * K // 2), Image.BICUBIC); Wd, Hd = img.size
        if sg < 0: img = img.transpose(Image.FLIP_LEFT_RIGHT)
        dr = ImageDraw.Draw(img); X = lambda a: ((a - c.A[0]) / (c.A[-1] - c.A[0]) * Wd) if sg > 0 else (Wd - (a - c.A[0]) / (c.A[-1] - c.A[0]) * Wd); Y = lambda b: (c.B[-1] - b) / (c.B[-1] - c.B[0]) * Hd
        for t in np.arange(-.04, .0461, .01): dr.line([(X(t), 0), (X(t), Hd)], fill=(120, 120, 80)); dr.text((X(t) + 2, 2), '%.0f' % (t * 1000), fill=(255, 255, 150))
        for t in np.arange(-.03, .0601, .01): dr.line([(0, Y(t)), (Wd, Y(t))], fill=(120, 120, 80)); dr.text((2, Y(t) + 2), '%.0f' % (t * 1000), fill=(255, 255, 150))
        g = np.array(TETO); dr.line([(X(a), Y(b)) for a, b in g], fill=(255, 230, 60), width=1)
        for p, cor_l in ((o['grande'], (60, 230, 255)), (o['poli'], (255, 40, 220))): dr.line([(X(a), Y(b)) for a, b in np.vstack([p, p[:1]])], fill=cor_l, width=2)
        dr.text((Wd - 150, Hd - 16), 'olho %s (a, b em mm)' % ('esquerdo' if sg > 0 else 'direito'), fill=(255, 255, 255)); quadros.append(img)
        print('\n'.join(relato(o, sg))); print('   chapa à frente da pele na beira (mm):', ' '.join('%d:%.0f' % i for i in enumerate(o['med']['beira'][0])), '| da pálpebra:', ' '.join('%d:%.0f' % i for i in enumerate(o['med']['beira'][1]))); e = sg * (V[T].mean(1)[:, 0] - MEIO) > 0
        print('[olhos] %s: o olho do Meshy à vista (mm2):' % ('esquerdo' if sg > 0 else 'direito'), ' '.join('%s %.0f' % i for i in a_vista(V, T, alvo & e, V, T, sg).items()))
    folha = Image.new('RGB', (quadros[0].width * 2 + 6, quadros[0].height)); folha.paste(quadros[0], (0, 0)); folha.paste(quadros[1], (quadros[0].width + 6, 0)); folha.save(sys.argv[3], quality=92); print(sys.argv[3], folha.size)
