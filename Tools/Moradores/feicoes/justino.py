"""Pai Justino: idoso, sereno, guardião das histórias. Medidas tiradas de Art/Meshy/moradores/justino.png (1,45 mm por pixel; meio dos olhos em 448, 164,5).

A barba é desenhada por um contorno só (FORA, por fora; VAO, a pele em volta da boca), que serve à malha, à pintura e à pele por baixo: bigode que
desce em arco e se junta ao cavanhaque, a bochecha livre até a altura da boca e o tufinho debaixo do lábio, como na arte. reparos/justino.py desenha
o pelo; aqui se trocam, sem tocar no arquivo, a linha do pelo, a pintura das feições e o relevo do nariz dele."""
import inspect, textwrap
import numpy as np
import mor_face as MF, mor_face_pinta as FP
from mor_face import suave, borra, borra_so, boca_mm, RES, LADO
from feicoes import base as b

OLHOS = dict(o=((297, 372), (506, 372)), hw=46, hh=15.6, r=23.0, iris=(.315, .165, .066), cil=(.34, .0), forma=(-.05, .60, .80, .94, -.05), boca=(315, 488, (608.4, 608.8, 609.0, 611, 609.0, 608.8, 608.4)), risco=.7, cor_cilio=(.085, .035, .03),
             asa=.20, branco=(.90, .87, .82), brilho=.95, cilio=dict(gr=((0, .7), (.2, 1.9), (.6, 2.8), (.9, 2.6), (1, 2.0)), asa=(3.0, -1.7), baixo=((0, .3), (.4, .5), (.8, .9), (1, .9))))
FORMA = dict(labio=(6.0, 10.6, 2.0, 2.7), passo=2.0)
TRACO = dict(sem=('nariz', 'sobrancelha', 'rugas', 'labios'), nariz=(-50., 24.), rubor=None)
GUARDA = {}
HH = 4.875        # meia altura do olho (mm) para o relevo e as sobrancelhas; a do desenho, em OLHOS, não muda o relevo
FALA = 1.6        # quanto o queixo desce a mais que nos outros

DENTES = .60, .32   # dentes de marfim: quanto a posição de lado foge do meio (o shader os escurece para os cantos) e a altura em que começam
LINGUA = .54       # quanto a língua foge da cor cheia do shader (0: coral vivo; .7: some)
# contorno da barba visto de frente, lado esquerdo, em mm: de cima do bigode, pela bochecha, até a costeleta; e por baixo do queixo
ALTO = ((0, -54.6), (4.5, -53.2), (10, -53.2), (18, -55.0), (26, -58.6), (34, -63.8), (40, -69.4), (45, -73.6), (50, -73.4), (55, -69.4), (59, -63), (63, -55.5), (68, -46))
BAIXO = ((0, -148), (14, -147), (28, -143), (42, -134), (54, -118), (64, -98), (71, -74))
VAO = ((0, -70.6), (6, -69.6), (14, -69.2), (22, -68.8), (29.4, -70.4), (33.6, -76.0), (33.4, -83.0), (30.0, -89.6), (25.0, -94.2), (19.6, -96.6), (14.8, -96.2), (11.2, -94.0), (8.6, -91.6), (6.4, -89.8), (3.4, -89.0), (0, -88.8))


# e, do canto da bochecha para trás, a costeleta e a têmpora, em graus vistos do meio da cabeça (0 frente, 90 orelha; altura): estreita e colada na orelha à altura
# do olho (31 graus), aberta em curva para a barba só abaixo da maçã; em cima a linha recua atrás da sobrancelha e volta de leve para baixo do chapéu
LADO_ = ((35.2, -14.6), (39.4, -9.4), (44.0, -4.2), (49.2, 1.2), (54.0, 7.4), (57.2, 14.4), (59.0, 21.6), (59.2, 28.6), (59.4, 34.4), (58.0, 39.6), (56.0, 44.4), (54.8, 49), (55, 53))


def troca(M, nome, *pares):
    """Refaz uma função de outro módulo com pequenos trechos trocados, só nesta montagem. Se o trecho mudou de lá para cá, avisa e segue com o que há."""
    dono, f = (M, nome) if isinstance(nome, str) else (nome[0], nome[1]); t = textwrap.dedent(inspect.getsource(getattr(dono, f)))
    for a, c in pares:
        if a not in t: print('[feicao] AVISO: trecho não achado em', f, ':', a[:60])
        t = t.replace(a, c)
    amb = {}; exec(compile(t, 'feicoes/justino:' + f, 'exec'), M.__dict__, amb); setattr(dono, f, amb[f])


# ------------------------------------------------------------------------------------------------ barba
def _suaviza(p, n=10): return FP.curva(p, n * (len(p) - 1) + 1)


def _dist(poli, u, v):
    """Distância com sinal (dentro: positiva) a um polígono fechado."""
    d = np.full(u.shape, 1e9); d_ = np.zeros(u.shape, bool)
    for a, c in zip(poli, np.roll(poli, -1, 0)):
        e = c - a; t = np.clip(((u - a[0]) * e[0] + (v - a[1]) * e[1]) / (e @ e + 1e-12), 0, 1); d = np.minimum(d, np.hypot(u - a[0] - t * e[0], v - a[1] - t * e[1])); k = (a[1] > v) != (c[1] > v); d_ ^= k & (u < a[0] + (v - a[1]) * e[0] / (e[1] if abs(e[1]) > 1e-12 else 1e-12))
    return np.where(d_, d, -d)


def vao_poli(): p = _suaviza(VAO); return np.concatenate([p, (p * (-1, 1))[::-1][1:-1]])


def barba_forma(u, v):
    """Quanto se está para dentro da barba, em mm (negativo: pele). Lida de uma tabela: é chamada para milhões de pontos."""
    if 'forma' not in GUARDA:
        M = MF.Mapa(.5, 0, 92, -152, -30); a = _suaviza(ALTO); c = _suaviza(BAIXO)[::-1]; fora = np.concatenate([a, c]); fora = np.concatenate([(fora * (-1, 1))[::-1], fora]); GUARDA['forma'] = M, np.minimum(_dist(fora, M.u, M.v), -_dist(vao_poli(), M.u, M.v))
    M, d = GUARDA['forma']; return M.le(d, np.abs(u), v)


def linha(s):
    """No lugar de Pelo.linha (reparos): o mesmo contorno em ângulos vistos do meio da cabeça, com a bochecha livre e o vão da boca largo."""
    import reparos.justino as RJ
    a = _suaviza(ALTO); a = a[a[:, 0] <= 46]; big = RJ.angulos(s.de_frente(a[:, 0], a[:, 1]) - s.C); big[0, 0] = 0
    lado = LADO_; ju = RJ.curva(np.concatenate([big[-12::5], lado, RJ.ALTO_])); ju = ju[np.argmin(np.linalg.norm(ju - big[-1], axis=1)) + 1:]
    meia = np.concatenate([big, ju, RJ.curva(RJ.NUCA_)]); s.contorno = [np.concatenate([meia, (meia * (-1, 1))[::-1]])]; s.contorno.append(RJ.angulos(s.de_frente(*vao_poli().T) - s.C)); s.beira = []
    for c in s.contorno: c = np.concatenate([np.linspace(p, q, max(int(np.abs(q - p).max() / .35), 1), endpoint=False) for p, q in zip(c, np.roll(c, -1, 0)) if abs(p[0] - q[0]) < 90 and min(abs(p[0]), abs(q[0])) < 179.5]); s.beira.append(RJ.rumo(c) * .090)
    s.beira = np.concatenate(s.beira)


def prepara(ros):
    import reparos.justino as RJ
    RJ.ALTO_ = ((61, 54.6), (75, 54.6), (90, 54), (120, 51), (150, 48), (180, 46))        # o pelo entra por baixo do chapéu ainda cheio
    RJ.NUCA_ = RJ.NUCA_[:8] + ((97, 6), (98, 13), (98, 20), (93, 28), (86, 31.6), (79.6, 33.6), (75, 32.4), (71.6, 26.4), (69.2, 17), (68.2, 8), (66.6, -1), (63.4, -9), (59.8, -17), (57.4, -24), (54.4, -32), (48.6, -40.6)) + RJ.NUCA_[22:]; troca(RJ, (RJ.Pelo, 'onde'), ('((54.5, 47.6),)', '((54.5, 53),)')); RJ.lateral, RJ.LADOS = lateral, GUARDA.setdefault('lados', {})
    GUARDA['ros'] = ros; MF.barba_forma = FP.barba_forma = barba_forma; RJ.Pelo.linha = linha; RJ.feicoes = feicoes
    # a costura vem depois de reparos repintar a bochecha velha, senão ele a desfaz
    roupa_ = RJ.limpa_roupa; RJ.limpa_roupa = lambda P, F, px, *r: (costura(px), roupa_(P, F, px, *r))[1]
    troca(RJ, 'relevo_nariz', ('d = np.where(k, d * alto, 0)', 'd = 0 * alto')); nariz_ = RJ.relevo_nariz; RJ.relevo_nariz = lambda me: (limpa(me, RJ), nariz_(me), queixo(me), bochecha(me, RJ), fecha(me, RJ))
    # a pintura de frente segue o contorno novo até perto dos lados
    troca(RJ, 'pinta_pelo', ('np.where(np.abs(M.u) < 28, ant, d))', 'd + (ant - d) * suave(54, 48, np.abs(M.u)))'), ('dj = suave(-112, -100, M.v) * suave(30, 26, np.abs(M.u))', 'dj = suave(-116, -108, M.v) * suave(48, 42, np.abs(M.u))'), ('m = suave(-1.1, .1, d + .22 * fi)[..., None]; tom = cor * (1 + .036 * fi - .13 * suave(4.5, 0, d) - .05 * suave(-100, -135, M.v))[..., None]', 'tom, m, _ = pelagem(M); m = m[..., None]'), ('sk = y[ord_], x[ord_], D[ord_], Q[ord_], sd[ord_], sk[ord_]', 'sk = y[ord_], x[ord_], D[ord_], Q[ord_], sd[ord_], sk[ord_] * sombra_da_aba((Q[ord_][:, 2] - OZ) * 1000, (Q[ord_][:, 0] - MEIO) * 1000, 1.)'), ('(fa[:, 1] > -37)', '(fa[:, 1] > -46)'), ('.15 * fino + .10 * grosso', '.30 * fino + .20 * grosso'), ('fica = np.maximum(suave(24, 32, a), suave(-100, -112, M.v))', 'fica = suave(-50, -53, M.v)'),
          ('suave(-46, -37, ae[:, 1])', 'suave(-42, -35, ae[:, 1])'), ('tom = cor * s.fios_tom(D, sd, cob, fino, grosso, larga)[:, None]', 'm, tom, som_ = lateral(ae, dl, Q); sk = sk * (1 - som_ * (1 - np.array(SOMBRA)))'), ('px[y, x, :3] = np.clip(cl * (1 - w) + fr * w, 0, 1)', 'w = w * 0; px[y, x, :3] = np.clip(cl, 0, 1); LADOS.update(y=y, x=x, Q=Q, m=m, w=w, tom=tom, ae=ae, sk=sk, som=som_)'))
    # pelo rente na frente: grosso como vinha, o queixo passava dos lábios e a pele em volta da boca virava um buraco
    RJ.pelagem = FP.pelagem = pelagem; RJ.SOMBRA = SOMBRA; RJ.sombra_da_aba = sombra_da_aba; troca(RJ, 'pinta', ('fundo[cand] = (dd_ > 5.5)', 'fundo[cand] = (dd_ > 5.5 + 3.5 * suave(-72, -86, (P[cand][:, 2] - oz) * 1000))')); troca(FP, 'barba_branca', ('m = suave(-1.1, .1, d + .22 * fi)', 'm = suave(1.5, 3.5, d)')); pinta_ = RJ.pinta; RJ.pinta = lambda o, px, *r: interior_tinta(orelhas(o, tempora(pescoco_tinta(o, pinta_(o, px, *r))), RJ))
    RJ.alisa_costeleta = alisa_costeleta; RJ.miudo = miudo; troca(RJ, (RJ.Pelo, 'malha'), ('(34, 60, 100, 180), (5.0, 7.5, 9, 13)', '(34, 60, 100, 180), (10., 11., 10., 13)'), ('s.gomo = .0010 *', 's.gomo = 0 *'), ('V, F = parte(V, F, fina); liso', 'fina |= miudo(ae) & (perto[F].max(1) > -2); V, F = parte(V, F, fina); liso'), ('s.r = r', 'r = alisa_costeleta(r, e, g, d, rm, ae, teto, V); s.r = r'), ('(d + .6) * .0013), np', '(d + .6) * .0013 + (np.minimum(.0007, (d + 2.0) * .0013) - (d + .6) * .0013) * suave(34, 42, np.abs(ae[:, 0])) * suave(112, 106, np.abs(ae[:, 0]))), np'), ('larg = np.where(frente, 4.5,', 'larg = np.where(frente, 10.,'), ('h = np.clip(h, .0028, .016)', 'h = np.clip(h, .0028, .016); az_ = np.abs(angulos(V)[:, 0]); h = np.minimum(h, .0062 + .0098 * np.maximum(suave(30, 62, az_), suave(-34, -58, angulos(V)[:, 1])))'))
    malha_ = RJ.Pelo.malha; RJ.Pelo.malha = lambda s: tufo(malha_(s))
    RJ.Pelo.dente = lambda s, D, d=None: s.dist(D) if d is None else d        # a beira do pelo é desenhada pelos cachinhos (Cachinhos), não pelas mechas compridas de reparos
    # na têmpora o pelo nasce ralo e vai fechando: nada de faixa cortada a régua
    troca(RJ, (RJ.Pelo, 'cobre'), ('(3.4 + 6.6 * n)', '(3.4 + 6.6 * n + 1.8 * suave(-12, 6, ae[:, 1]) * suave(70, 56, a))'))
    # as mechas soltas debaixo do queixo picavam o contorno da barba
    troca(RJ, (RJ.Pelo, 'tufos'), ('for e, az in ((-37,', 'for e, az in () and ((-37,'), ('for a, e in ((62.5, 12)', 'for a, e in () and ((62.5, 12)'), ('= 2700, 24, 40, 132', '= 2700, 10, 40, 118'), ('((4, 6., .30), (11, 6.5, .22), (19, 8, .16))', '((85, 30., 0.),)'), ('np.arange(112 + sobe * .3, 248 - sobe * .3, passo)', 'np.arange(142 + sobe * .3, 218 - sobe * .3, passo)'))


    # a pele que a casca do pelo continua (calota, têmpora) tem a cor da testa
    def tom_pele(s, P, F, quais, uv, px): s.med = np.array(BASE); s.sk = np.tile(s.med, (len(s.X), 1))
    RJ.Pelo.tom_pele = tom_pele


def linha_da_aba(u): return 48.6 - 5.6 * (np.minimum(np.abs(u), 78) / 60) ** 2


def sombra_da_aba(v, u, mole=.6):
    """O alto da testa escurece de leve e aos poucos para debaixo do chapéu, igual na face, na pele de antes e na calota. Tem de servir também sem chapéu, na cama:
    a sombra da aba pintada com borda e no tom cheio virava uma touca."""
    lim = linha_da_aba(u); return 1 - suave(lim - 10 - mole, lim + 12 + mole, v)[..., None] * (1 - np.array(SOMBRA)) * .22


def miudo(ae):
    """Onde a casca tem triângulos menores: no tufo de cima da orelha, para os caroços aparecerem na silhueta."""
    a = np.abs(ae[:, 0]); return (a > 54) & (a < 122) & (ae[:, 1] > 27) & (ae[:, 1] < 56) | (a < 27) & (ae[:, 1] < -1) & (ae[:, 1] > -15)


def alisa_costeleta(r, e, g, d, rm, ae, teto, V):
    """A costeleta sem calombos, e por cima dela, da barba e da nuca os caroços miúdos do cabelo crespo, os mesmos que a pintura sombreia."""
    import reparos.justino as RJ
    a, el = np.abs(ae[:, 0]), ae[:, 1]; w = suave(35, 43, a) * suave(90, 78, a) * suave(-1.5, 2, d) * suave(44, 36, el)
    for _ in range(16): r = r + w * (RJ.media(r, e, g) - r)
    r = np.where(d > 1.5, np.maximum(r, rm + .0009), r); return r + .0011 * suave(2, 6, d) * np.maximum(suave(34, 44, a), suave(-34, -40, el)) * (grumo(V)[0] - .35)


TUFO = ((3, 0), (7, 3.8), (12, 7.8), (18, 9.8), (26, 10.4), (36, 10.4), (44, 9.0), (50, 5.5), (56, 1), (60, 0))        # altura em mm e quanto o tufo passa da cabeça ali


def tufo(s):
    """Acima de cada orelha, o tufo da arte: um volume redondo que sai de baixo do chapéu, passa da cabeça e fecha no alto da orelha. Cada ponto da casca anda para
    fora na horizontal, com caroços na superfície, e para antes da aba."""
    import reparos.justino as RJ
    from mathutils import Vector
    X, D = s.X, s.D; ae = RJ.angulos(D); a = np.abs(ae[:, 0]); v = (X[:, 2] - s.oz) * 1000; t = np.clip(s.sl / 14, 0, 1); f = np.sqrt(1 - (1 - t) ** 2) * suave(126, 98, a) * (a > 50); mm = b.liga(TUFO, v) * f; caro, _ = grumo(D); mm = mm + 2.2 * (caro - .45) * suave(2, 8, mm); q = np.where(mm > .05)[0]; R = np.stack([D[:, 0] * 1.35, D[:, 1], 0 * a], 1); R /= np.linalg.norm(R, axis=1)[:, None] + 1e-12; anda = np.zeros(len(X)); anda[q] = mm[q]
    for i in q:
        h = s.aba.ray_cast(Vector(X[i]), Vector(R[i]), mm[i] / 1000 + .002)
        if h[0] is not None: anda[i] = max(min(mm[i], h[3] * 1000 - 1.6), 0)
    e, g = RJ.vizinhos(len(X), s.S); liso = anda.copy()
    for _ in range(3): liso = RJ.media(liso, e, g)
    anda = np.where(anda < mm - .05, np.minimum(anda, liso), anda); s.X = X + R * anda[:, None] / 1000; print('[feicao] tufo', len(q), 'pontos, até mm', round(float(anda.max()), 1), 'meia largura', round(float(np.abs(s.X[q, 0] - s.meio).max() * 1000), 1)); return s


def rumo_do_pelo(u, v):
    """Para onde o fio desce, em graus a partir da vertical (positivo: para fora do rosto): o bigode abre do meio para os lados e contorna a boca; no
    queixo e no maxilar os fios fecham para baixo do queixo."""
    a = np.abs(u); big = np.interp(a, (0, 5, 12, 22, 30, 36, 46), (30, 50, 64, 58, 34, 8, -14)); alto = suave(-79, -71, v)
    baixo = np.interp(a, (0, 8, 20, 34, 44, 60), (0, -5, -15, -26, -30, -30)) * (.35 + 1.45 * suave(-88, -140, v)); return big * alto + baixo * (1 - alto)


def _sorte(i, j, k, s):
    """Um número de 0 a 1, sempre o mesmo, para cada casa inteira do espaço."""
    n = (i * 73856093 ^ j * 19349663 ^ k * 83492791 ^ s * 2654435761) & 0xffffffff
    for _ in (0, 1): n = ((n ^ (n >> 16)) * 0x45d9f3b) & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffff) / 65535.


def ruido(X, mm, s=1):
    q = X / mm; i = np.floor(q).astype(np.int64); f = q - i; f = f ** 3 * (f * (f * 6 - 15) + 10); o = 0
    for a in (0, 1):
        for c in (0, 1):
            for d in (0, 1): o = o + _sorte(i[:, 0] + a, i[:, 1] + c, i[:, 2] + d, s) * np.abs(1 - a - f[:, 0]) * np.abs(1 - c - f[:, 1]) * np.abs(1 - d - f[:, 2])
    return o * 2 - 1


def grumo(D, mm=8.5, s=1):
    """O cabelo crespo repartido em caroços redondos: 0 no vão entre dois, 1 no meio de cada um; e um tom por caroço. D: direções a partir do meio da cabeça."""
    X = np.column_stack([np.abs(D[:, 0]), D[:, 1:]]) * 95.; X = X + np.stack([ruido(X, mm * .6, s + 20 + k) for k in range(3)], 1) * mm * .14; i0 = np.floor(X / mm).astype(np.int64); d1 = np.full(len(X), 9e9); d2 = d1.copy(); tom = np.zeros(len(X))
    for a in (-1, 0, 1):
        for c in (-1, 0, 1):
            for d in (-1, 0, 1):
                i = i0 + (a, c, d); d_ = np.linalg.norm(X - (i + np.stack([_sorte(i[:, 0], i[:, 1], i[:, 2], s + k) * .8 + .1 for k in range(3)], 1)) * mm, axis=1); k = d_ < d1; d2 = np.where(k, d1, np.minimum(d2, d_)); d1 = np.where(k, d_, d1); tom[k] = _sorte(i[:, 0], i[:, 1], i[:, 2], s + 9)[k]
    q = np.clip((d2 - d1) / mm / .55, 0, 1); return q * (2 - q), tom


MECHA = dict(claro=(.770, .760, .738), luz=(.880, .870, .845), sombra=(.560, .592, .655), risco=(.385, .388, .445), beira=(.17, .065, .055))        # o pelo tem dois tons de borda dura, a luz em poucas mechas e dois traços: cinza entre elas, marrom na beira com a pele


class Mechas:
    """Cabelo e barba desenhados: barba e bigode em mechas de folha, com ponta, uma por cima da outra como telhas; o cabelo crespo em cachinhos redondos. Cada peça tem
    corpo claro, um lado na sombra, a sombra que deita na de baixo e um traço que só engrossa na ponta. Contas na direção vista do meio da cabeça, dobradas no
    meio: frente, lado e nuca saem do mesmo desenho e os dois lados são iguais."""
    def __init__(s, dist):
        import reparos.justino as RJ
        r = np.random.RandomState(5); n = 26000; z = r.uniform(-.97, .86, n); a = r.uniform(0, np.pi, n); q = np.sqrt(1 - z * z); M = np.stack([np.sin(a) * q, -np.cos(a) * q, z], 1); d = dist(M); k = d > .6; M, d = M[k], d[k]; ae = RJ.angulos(M); az, el = np.abs(ae[:, 0]), ae[:, 1]; u, v = 100 * M[:, 0], 100 * M[:, 2] - 47
        fio = (el < 14) & (az < 80); big = fio & (v > -80) & (u < 38); n = len(M); e1 = np.cross((0, 0, 1.), M); e1 /= np.linalg.norm(e1, axis=1)[:, None] + 1e-9; e2 = np.cross(M, e1)
        ru = np.radians(rumo_do_pelo(u, v)) + r.uniform(-.17, .17, n) * np.where(big, .6, 1); g = np.where(fio, np.pi + ru, np.pi + r.uniform(-1.1, 1.1, n)); y = -np.sin(g)[:, None] * e1 + np.cos(g)[:, None] * e2; x = np.cross(y, M)
        L = np.where(fio, np.where(big, r.uniform(18, 23, n), np.where(az > 34, r.uniform(26, 38, n), r.uniform(21, 29, n))), 0); W = np.where(fio, np.where(big, r.uniform(2.9, 3.7, n), np.where(az > 34, r.uniform(2.7, 4.3, n), r.uniform(3.6, 5.0, n))), r.uniform(4.2, 6.0, n)); fica = []; raiz = np.where(fio, dist((M * 90 - y * L[:, None] * .40) / 90), 9)
        for i in range(n):        # espalhadas por igual: nenhuma nasce em cima de outra
            if big[i] or fio[i] and (raiz[i] < .9 or u[i] < 6.5): continue        # o bigode é desenhado à parte (bigode)
            if fica:
                j = np.array(fica); e = (M[j] - M[i]) * 90; perto = np.hypot((e @ x[i]) / np.where(fio[j] & fio[i], (W[i] + W[j]) * np.where(az[i] > 38, .92, .62), (W[i] + W[j]) * .74), (e @ y[i]) / np.where(fio[j] & fio[i], (L[i] + L[j]) * np.where(az[i] > 34, .25, .21), (W[i] + W[j]) * .74))
                if perto.min() < 1: continue
            fica.append(i)
        j = np.array(fica); ordem = np.where(big, 400 - az, np.where(fio, el, el + r.uniform(-6, 6, n)))[j]; j = j[np.argsort(ordem, kind='stable')]; s.C, s.x, s.y, s.L, s.W, s.fio, s.d = M[j] * 90, x[j], y[j], L[j], W[j], fio[j], d[j]; s.big = big[j]; s.lado = (az > 34)[j] & fio[j]; s.n = len(j); s.curva = r.uniform(-1, 1, s.n) * .010 + .006 * np.sign(r.uniform(-1, 1, s.n)); s.vira = r.uniform(-.7, .7, s.n); s.tinta = r.uniform(size=s.n) < np.where(az[j] > 34, .30, .4); s.luz = r.uniform(size=s.n) < np.where(s.fio, .34, .45); s.degrau = r.uniform(-3.2, 3.2, s.n); print('[feicao] mechas', int(s.fio.sum()), 'cachinhos', int((~s.fio).sum()))

    def le(s, D, d, mole=.07, E=None):
        """Cor e quanto cobre, por direção; e a sombra que as pontas deitam na pele. d: mm para dentro da linha do pelo. E: a direção de verdade, quando D foi desviada (no_tufo)."""
        E = D if E is None else E; X = np.column_stack([np.abs(D[:, 0]), D[:, 1:]]) * 90; lado = 12.; ch = lambda k: k[..., 0] * 10000 + k[..., 1] * 100 + k[..., 2]; k = ch(np.floor(X / lado).astype(np.int64) + 40); o = np.argsort(k, kind='stable'); u, ini = np.unique(k[o], return_index=True); fim = np.r_[ini[1:], len(o)]; tab = {a: o[c:e] for a, c, e in zip(u.tolist(), ini.tolist(), fim.tolist())}
        viz = np.array([(a, c, e) for a in (-1, 0, 1) for c in (-1, 0, 1) for e in (-1, 0, 1)]); casas = ch(np.floor(s.C / lado).astype(np.int64)[:, None] + 40 + viz); CL, SO, RI, BE, LZ = (np.array(MECHA[k]) for k in ('claro', 'sombra', 'risco', 'beira', 'luz')); borda_ = .4 - 1.0 * suave(42, 50, np.degrees(np.arctan2(np.abs(E[:, 0]), -E[:, 1])));  el_ = np.degrees(np.arcsin(np.clip(E[:, 2], -1, 1))); az_ = np.degrees(np.arctan2(np.abs(E[:, 0]), -E[:, 1])); funda = massa(E, az_, el_); lados_ = suave(100, 90, az_); fz_ = az_ / 6.4 + .35 * np.sin(az_ / 5.1 + 1); baixo_ = suave(-.45, .45, funda + 6.0 * (np.abs(fz_ % 1 - .5) * 2) ** 1.6 - 4.) * lados_; fio_ = (el_ < 14) & (az_ < 80); fino_ = suave(12, 3, el_) * suave(80, 74, az_); traco_ = .62 * fino_; fz = (az_ * .95 - el_ * .45) / 6.2; fz = fz + .30 * np.sin(fz * 1.7 + .6) + .16 * np.sin(fz * 3.9); dt = np.abs(fz % 1 - .5) * 2; borda_ = borda_ + fino_ * (.4 - (.95 + .45 * np.sin(fz * 1.1 + 2)) * dt ** 2.4) - 1.0 * suave(4, 14, el_) * suave(100, 90, az_); fr_ = suave(2, 10, el_) * suave(74, 66, az_); bt = -.9 + 1.5 * (np.abs((el_ + 1.5 * np.sin(el_ * .31)) / 7.0 % 1 - .5) * 2) ** 2.4; borda_ = borda_ + (bt - borda_) * fr_; lim = np.where(fr_ > .01, borda_, -2.6); cob = suave(borda_ - traco_, borda_ - traco_ + 2 * mole, d); cor = CL + (SO - CL) * np.where(fio_, baixo_, 1.)[:, None]; cor = cor + (BE - cor) * (suave(borda_ + 2 * mole, borda_, d) * (fino_ > .02))[:, None]; som = np.zeros(len(X)); aa = lambda f: np.clip(.5 - f / (2 * mole), 0, 1)        # a massa do pelo é clara; debaixo do queixo, uma sombra só
        for j in range(s.n):
            G = [tab[c] for c in casas[j].tolist() if c in tab]
            if not G: continue
            i = np.concatenate(G); e = X[i] - s.C[j]; a, b = e @ s.y[j], e @ s.x[j]; W, L = s.W[j], s.L[j]; p = (np.abs(a) < max(L / 2, W) + 3) & (np.abs(b) < W + 4)
            if not p.any(): continue
            i, a, b = i[p], a[p], b[p]
            if s.fio[j]:
                b = b - s.curva[j] * (a * a - L * L / 12)
                def folha(a, b): t = a / L + .5; tc = np.clip(t, 0, 1); w = W * np.sin(np.pi * tc ** .78) ** .72; return np.maximum(np.abs(b) - w, np.maximum(-t, t - 1) * L), tc, w
                fs, _, _ = folha(a - (.5 if s.lado[j] else 1.5), b - (.75 if s.lado[j] else .5)); f, t, w = folha(a, b); tr = (.42 if s.big[j] else .55) * suave(.40, .78, t) * (suave(-.3, .5, b) if s.lado[j] else np.where(b > 0, 1, .6)) * (s.tinta[j] or s.d[j] < W + 3.5)
                lado_ = np.maximum(suave(-mole, mole, b - (.46 * w + .3 + 2.2 * (1 - t))) * (t > .3), suave(-.45, .45, funda[i] + s.degrau[j] - 6. * (1 - np.clip(np.abs(b) / (w + .1), 0, 1))) * lados_[i])
            else:
                h = lambda a, b: np.hypot(a, b) - W * (1 + .05 * np.sin(3 * np.arctan2(b, a) + s.vira[j] * 4)); fs = h(a - 1.2, b); f = h(a, b); an = np.arctan2(b, a); tr = .52 * suave(1.9, .7, np.abs(an - s.vira[j])) * (d[i] > lim[i]); lado_ = suave(-mole, mole, np.hypot(a + .30 * W, b + s.vira[j] * .3 * W) - .98 * W)
            c = aa(fs) * (suave(.30, .46, a / L + .5) if s.fio[j] else 1); som[i] = np.maximum(som[i], c * (1 - cob[i])); cor[i] = cor[i] + (np.minimum(cor[i], SO) - cor[i]) * c[:, None]
            na_beira = s.d[j] < W + 3.5; c = aa(f - tr) * (tr > .05) * (suave(-mole, mole, d[i] - borda_[i]) * (1 - .9 * suave(5, 9, funda[i])) if s.fio[j] else 1); cor[i] = cor[i] + (RI + (BE - RI) * ((na_beira and s.fio[j] and not s.lado[j]) * suave(2.2, .8, d[i]))[:, None] - cor[i]) * c[:, None]; cob[i] = np.maximum(cob[i], c)
            c = aa(f)[:, None] * (suave(-mole, mole, d[i] - (lim[i] if not s.fio[j] else borda_[i]))[:, None] if not s.big[j] else 1); tom = CL + (SO - CL) * lado_[:, None]
            if not s.fio[j]: tom = tom + (RI - tom) * (aa(np.abs(np.hypot(a, b) - .42 * W) - .20) * suave(1.9, 1.2, np.abs(an - s.vira[j] - 2.6)) * .8)[:, None]        # a volta de dentro do cachinho
            if s.luz[j]:        # o branco cheio, só no alto de algumas
                q = aa(np.abs(b + .24 * w) - .40 * w * (1 - ((t - .46) / .26) ** 2)) if s.fio[j] else aa(np.hypot(a - .40 * W, b) - .34 * W); tom = tom + (LZ - tom) * (q * (1 - lado_))[:, None]
            cor[i] = cor[i] + (tom - cor[i]) * c; cob[i] = np.maximum(cob[i], c[:, 0])
        fora = suave(-4.6, -3.9, d); return cor, cob * fora, som * suave(-2.4, -2.2, d) * (1 - suave(-8, 0, el_) * suave(30, 38, az_))


def massa(E, az, el):
    """A sombra grande da barba: quanto se está dentro dela, em graus. Debaixo do queixo e ao longo do maxilar."""
    return np.interp(az, (0, 12, 24, 36, 50, 62, 80), (-33.8, -33, -30, -25.5, -18.5, -11, -4)) - el


BIGODE = ((1, ((16, -57.6), (28, -61.6), (37.6, -71), (43.6, -85.5)), 3.7, 0), (1, ((9, -57.6), (21, -61.8), (31.4, -69.4), (37.4, -81.5)), 3.4, 1), (1, ((3, -57.6), (11.6, -61.0), (20.8, -66.2), (27.4, -73.0)), 3.9, 0),
          (-1, ((12, -56.8), (25, -60.4), (36, -69.6), (42.8, -83.4)), 4.3, 1), (-1, ((5, -57.4), (16, -61.6), (27, -67.6), (34.6, -78.6)), 4.1, 0), (-1, ((1, -57.2), (7, -61.6), (14.0, -66.6), (20.6, -71.6)), 4.0, 0), (1, ((0, -56.6), (3.0, -61.6), (6.6, -66.8), (10.4, -72.0)), 4.0, 1))        # lado, por onde passa do meio ao canto da boca, meia largura (mm), com luz; as de cima por último


def bigode(u, v, cor, cob):
    """O bigode em sete mechas de tamanhos diferentes que caem do meio para os cantos da boca, sem espelho: cada uma com o seu lado na sombra e um traço que afina.
    u, v: mm vistos de frente, com lado; vale para a pintura de frente e para a do lado, que se encontram ao lado da boca."""
    s = (np.abs(u) < 56) & (v < -50) & (v > -106); u, v = u[s], v[s]; CL, SO, RI, BE, LZ = (np.array(MECHA[k]) for k in ('claro', 'sombra', 'risco', 'beira', 'luz')); C, k = cor[s], cob[s]; aa = lambda f: np.clip(.5 - f / .15, 0, 1); a = np.abs(u)
    sob = _dist(FP.curva(((29, -76), (35, -75), (41.4, -78), (47.6, -84.6), (50.0, -93), (49.0, -104), (44.6, -98.0), (41.0, -104.8), (37.6, -97.0), (34.0, -101.6), (32.6, -90), (29, -76)), 200)[:-1], a, v); C = C + (SO - C) * (suave(-.1, .1, sob) * k * (C.sum(1) > 1.3))[:, None]        # a sombra que as pontas deitam na barba, ao lado da boca
    alto = np.interp(a, *_suaviza(ALTO)[:80].T); fundo = suave(-.3, .3, alto - 6.5 - v + .9 * np.sin(a * .9)) * suave(36, 30, a) * suave(-86, -76, v); C = C + (SO - C) * (fundo * k)[:, None]
    for lado, pts, W, luz in BIGODE:
        p = FP.curva(pts, 40); x = u * lado; d = np.full(len(x), 99.); t = np.zeros(len(x)); b = np.zeros(len(x))
        for i, (q, z) in enumerate(zip(p[:-1], p[1:])):
            e = z - q; l = np.hypot(*e); h = np.clip(((x - q[0]) * e[0] + (v - q[1]) * e[1]) / l ** 2, 0, 1); dx, dy = x - q[0] - h * e[0], v - q[1] - h * e[1]; r = np.hypot(dx, dy); m = r < d; d[m] = r[m]; t[m] = ((i + h) / 39)[m]; b[m] = ((dx * -e[1] + dy * e[0]) / l)[m]        # b: positivo para cima e para fora
        w = W * np.clip(np.sin(np.pi * np.clip(.10 + .90 * t, 0, 1) ** .74), 0, 1) ** .72; f = d - w; tr = .50 * suave(.18, .50, t) * suave(1.02, .86, t) * suave(.4, -.5, b / W) + .06; fora = 1 - k
        sm = aa(f - .9) * suave(.25, .45, t) * suave(0, -.6, b); C = C + (SO - C) * (sm * k)[:, None]
        c = aa(f - np.maximum(tr, .42 * (fora > .5))); C = C + ((BE * fora[:, None] + RI * (1 - fora[:, None])) - C) * c[:, None]; k = np.maximum(k, c)
        tom = CL + (SO - CL) * aa(b + w * (.30 + .5 * (1 - t)))[:, None]; tom = tom + (LZ - tom) * (luz * aa(np.abs(b - .28 * w) - .34 * w * (1 - ((t - .46) / .30) ** 2)))[:, None]; c = aa(f)[:, None]; C = C + (tom - C) * c
    cor[s], cob[s] = C, k; return cor, cob


def mechas():
    import reparos.justino as RJ
    if 'mechas' not in GUARDA: GUARDA['mechas'] = Mechas(RJ.GUARDA['pelo'].dist)
    return GUARDA['mechas']


def no_tufo(D, X):
    """Na face da frente do tufo, que olha para quem o vê e não para fora da cabeça, os cachinhos lidos pela direção saíam esticados: ali são lidos no plano da frente,
    com os da nuca. X: posição (m) de cada texel."""
    import reparos.justino as RJ
    from mathutils.kdtree import KDTree
    pelo = RJ.GUARDA['pelo']; ae = RJ.angulos(D); a = np.abs(ae[:, 0]); i = np.where((a > 50) & (a < 100) & (ae[:, 1] > 6) & (ae[:, 1] < 62))[0]; f = np.cross(pelo.X[pelo.S[:, 1]] - pelo.X[pelo.S[:, 0]], pelo.X[pelo.S[:, 2]] - pelo.X[pelo.S[:, 0]]); N = np.zeros_like(pelo.X); [np.add.at(N, pelo.S[:, k], f) for k in range(3)]; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15; e, g = RJ.vizinhos(len(N), pelo.S)
    for _ in range(4): N = np.stack([RJ.media(N[:, k], e, g) for k in range(3)], 1)
    N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15; kd = KDTree(len(pelo.X)); [kd.insert(q, j) for j, q in enumerate(pelo.X)]; kd.balance(); n = N[[kd.find(q)[1] for q in X[i]]]; w = suave(.90, .70, np.abs((n * D[i]).sum(1))) * suave(.50, .72, -n[:, 1]); i = i[w > .5]; D = D.copy()
    if len(i): x, z = np.abs(X[i, 0] - RJ.MEIO) * 1000, (X[i, 2] - RJ.OZ) * 1000; D[i] = RJ.rumo(np.stack([180 - (x - 80) * .637, 16 + (z - 30) * .637], 1))
    return D


def pelagem(M):
    """O pelo na pintura de frente: cada texel lido na direção em que a barba está. Cor, quanto cobre e a sombra na pele."""
    if 'pelagem' in GUARDA: return GUARDA['pelagem']
    import reparos.justino as RJ
    from mathutils import Vector
    if 'direcoes' not in GUARDA:
        pelo = RJ.GUARDA['pelo']; arv = RJ.BVHTree.FromPolygons(pelo.X.tolist(), pelo.S.tolist()); q = MF.Mapa(1., -84, 84, -152, -34); f = np.zeros((q.u.size, 3)); ok = np.zeros(q.u.size, bool); pe = pelo.de_frente(q.u.ravel(), q.v.ravel())
        for i, (a, c) in enumerate(zip(q.u.ravel(), q.v.ravel())):
            h = arv.ray_cast(Vector((pelo.meio + a / 1000, -.3, pelo.oz + c / 1000)), Vector((0, 1, 0)), .30); y = h[0].y if h[0] is not None else pe[i, 1]
            if np.isfinite(y) and y < -.02: f[i] = (pelo.meio + a / 1000, y, pelo.oz + c / 1000); ok[i] = True
        f = f.reshape(q.u.shape + (3,)); y, _ = borra_so(f[..., 1], ok.reshape(q.u.shape) * 1., .8); s = (np.abs(M.u) < 82) & (M.v < -42) & (M.v > -150); D = np.stack([pelo.meio + M.u[s] / 1000, q.le(y, M.u[s], M.v[s]), pelo.oz + M.v[s] / 1000], 1) - pelo.C; D /= np.linalg.norm(D, axis=1)[:, None]
        # onde a barba vira para baixo do queixo a leitura de frente tremia: ali cada texel é lido no próprio triângulo
        Z = np.zeros(M.u.shape + (3,)); Z[s] = D; al = np.full(M.u.shape, 9.); prof = np.full(M.u.shape, 9.); c = pelo.X[pelo.S].mean(1) - pelo.C; fa = RJ.angulos(c / np.linalg.norm(c, axis=1)[:, None]); n = np.cross(pelo.X[pelo.S[:, 1]] - pelo.X[pelo.S[:, 0]], pelo.X[pelo.S[:, 2]] - pelo.X[pelo.S[:, 0]]); uv = np.stack([((pelo.X[:, 0] - pelo.meio) * 1000 - M.u0) * RES, ((pelo.X[:, 2] - pelo.oz) * 1000 - M.v0) * RES], 1)
        for t_ in np.where((np.abs(fa[:, 0]) < 33) & (fa[:, 1] < 12) & (fa[:, 1] > -50))[0]:
            r = RJ.texeis(uv[pelo.S[t_]], 5.)
            if r is None: continue
            y_, x_, B, a_ = r; k = (y_ >= 0) & (x_ >= 0) & (y_ < M.h) & (x_ < M.w); y_, x_, B, a_ = y_[k], x_[k], B[k], np.maximum(a_[k], 0); Q = B @ pelo.X[pelo.S[t_]]; k = (a_ < al[y_, x_] - 1e-6) | (a_ <= al[y_, x_]) & (Q[:, 1] < prof[y_, x_]); y_, x_, Q = y_[k], x_[k], Q[k]; al[y_, x_] = a_[k]; prof[y_, x_] = Q[:, 1]; e_ = Q - pelo.C; Z[y_, x_] = e_ / np.linalg.norm(e_, axis=1)[:, None]
        k_ = suave(-94, -106, M.v[s])[:, None]; D = D * (1 - k_) + Z[s] * k_; GUARDA['direcoes'] = s, D / np.linalg.norm(D, axis=1)[:, None]
    s, D = GUARDA['direcoes']; cor, cob, som = np.tile(np.array(MECHA['sombra']), M.u.shape + (1,)), np.zeros(M.u.shape), np.zeros(M.u.shape); d = barba_forma(M.u[s], M.v[s]); az = np.degrees(np.arctan2(np.abs(D[:, 0]), -D[:, 1])); k = suave(24, 30, az); i = np.where((k > 0) & (np.abs(d) < 9) & (az < 40))[0]; d[i] += (RJ.GUARDA['pelo'].dist(D[i]) - d[i]) * k[i]; cor[s], cob[s], som[s] = mechas().le(D, d); cor, cob = bigode(M.u, M.v, cor, cob); GUARDA['pelagem'] = cor, cob, som; return GUARDA['pelagem']


def lateral(ae, d, Q):
    """O pelo do lado e da nuca, do chapéu à barba. d: mm para dentro da linha do pelo."""
    import reparos.justino as RJ
    if 'lateral' not in GUARDA: d = d.copy(); i = np.where(np.abs(d) < 5)[0]; d[i] = RJ.GUARDA['pelo'].dist(RJ.rumo(ae[i])); GUARDA['lateral'] = no_tufo(RJ.rumo(ae), Q), d, .07, RJ.rumo(ae)
    cor, cob, som = mechas().le(*GUARDA['lateral']); Q = GUARDA['lados']['Q'] if Q is None else Q; cor, cob = bigode((Q[:, 0] - RJ.MEIO) * 1000, np.where(Q[:, 1] < -.03, (Q[:, 2] - RJ.OZ) * 1000, 0), cor, cob); return cob[:, None], cor, som[:, None]


def tempora(px):
    """A pele que a casca do pelo mostra entre os fios, na têmpora e na bochecha, é a mesma da face ao lado: com a cor da testa ela virava uma faixa mais clara de borda reta."""
    import reparos.justino as RJ
    G = GUARDA['lados']; mq, q = GUARDA['pele']; u, v = np.abs(G['Q'][:, 0] - GUARDA['ros'].meio) * 1000, (G['Q'][:, 2] - RJ.OZ) * 1000; k = (suave(92, 74, np.abs(G['ae'][:, 0])) * suave(40, 28, v))[:, None]; y, x = G['y'], G['x']; m, w = G['m'], G['w']
    px[y, x, :3] += ((mq.le(q, np.minimum(u, 58), np.maximum(v, -62)) * sombra_da_aba(v, u, 1.) * (1 - G['som'] * (1 - np.array(SOMBRA))) - G['sk']) * k * (1 - m) * (1 - w)).astype(px.dtype); px[y, x, :3] = np.clip(px[y, x, :3], 0, 1); return px


def molda(o, ro, px, ros):
    prepara(ros); f_ = ros.formas
    def guarda(o_, cab, bigode): GUARDA['bigode'] = bigode & (ros.f > 0); f_(o_, cab, bigode)
    ros.formas = guarda


def queixo(me):
    """A barba mais curta e redonda: pele, barba velha e queixo andam juntos, antes de o pelo novo nascer sobre eles."""
    class o: data = me
    b.contorno(o, GUARDA['ros'], lado=((-150, 1.), (-134, 1.12), (-122, 1.12), (-108, 1.06), (-98, 1.0), (70, 1.)), sobe=((-160, 0), (-138, 7), (-120, 4), (-100, 0), (0, 0)))


def emenda(x, X, F, livre, mole=.001):
    """Refaz os valores livres em curva contínua com os que ficam (biharmônica): a pele de antes, em facetas, e a face nova viram uma bochecha só.
    X: onde cada ponto está, no plano."""
    n = len(x); e = np.unique(np.sort(np.concatenate([F[:, :2], F[:, 1:], F[:, ::2]]), 1), axis=0); viz = [[] for _ in range(n)]
    for a, c in e.tolist(): viz[a].append(c); viz[c].append(a)
    lv = np.where(livre)[0]; perto = set(lv.tolist())
    for i in lv: perto.update(viz[i])
    lin = sorted(i for i in perto if len(viz[i]) > 2); pos = {k: i for i, k in enumerate(lv.tolist())}; A = np.zeros((len(lin), len(lv))); B = np.zeros(len(lin))
    for r, i in enumerate(lin):
        D = X[viz[i]] - X[i]; w = 1 / (np.linalg.norm(D, axis=1) + 1e-4)
        # pesos que anulam a parte reta: a vizinhança torta não puxa o ponto
        M = np.column_stack([D[:, 0], D[:, 1]]).T * 1000; w = w - np.linalg.pinv(M * w) @ (M @ w) * w if len(D) > 3 else w; s = w.sum()
        if abs(s) < 1e-6 or (np.abs(w).max() / abs(s)) > 1.5: w = np.ones(len(D)); s = len(D)
        w = w / s
        for j, q in [(i, -1.)] + list(zip(viz[i], w)):
            if j in pos: A[r, pos[j]] += q
            else: B[r] -= q * x[j]
    y = x.copy(); y[lv] = np.linalg.lstsq(np.concatenate([A, np.eye(len(lv)) * mole]), np.concatenate([B, x[lv] * mole]), rcond=None)[0]; return y


def limpa(me, RJ):
    """Restos dos globos dos olhos de antes, atrás das pálpebras: um furava a bochecha."""
    import bmesh
    GUARDA['me'] = me; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); pc = RJ.pedacos(len(P), F); L = np.stack([np.abs(P[:, 0] - RJ.MEIO), P[:, 2] - RJ.OZ, P[:, 1]], 1) * 1000; sai = set()
    for k in np.unique(pc):
        q = L[pc == k]
        if q[:, 0].max() < 58 and np.abs(q[:, 1]).max() < 30 and q[:, 2].max() < -60: sai |= set(np.where(pc == k)[0].tolist())
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.verts[i] for i in sai], context='VERTS'); bm.to_mesh(me); bm.free(); me.update(); print('[feicao] restos de olho', len(sai), 'pontos')


def fecha(me, RJ):
    """Furos entre a face nova e o maxilar, que a barba comprida escondia."""
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me); ul = bm.loops.layers.uv.active; L = lambda v: (abs(v.co.x - RJ.MEIO) * 1000, (v.co.z - RJ.OZ) * 1000, v.co.y * 1000); ok = lambda v: (lambda q: 8 < q[0] < 62 and -128 < q[1] < -58 and q[2] < -45)(L(v))
    ar = [e for e in bm.edges if e.is_boundary and all(ok(v) for v in e.verts) and any(l[ul].uv.x > .5 for f in e.link_faces for l in f.loops) or e.is_boundary and all(ok(v) for v in e.verts)]; n = bmesh.ops.holes_fill(bm, edges=ar, sides=0)['faces']; n = bmesh.ops.triangulate(bm, faces=n)['faces'] if n else []
    M = MF.Mapa(1 / RES, FP.U0, FP.U0 + LADO / RES, FP.V0, FP.V0 + LADO / RES)
    for f in n:
        f.smooth = True
        if f.calc_center_median().x > RJ.MEIO and f.normal.x < 0 or f.calc_center_median().x < RJ.MEIO and f.normal.x > 0: f.normal_flip()
        for l in f.loops: l[ul].uv = (.5 + .5 * (float(np.clip((l.vert.co.x - RJ.MEIO) * 1000, -56, 56)) - M.u0) * RES / LADO, (max((l.vert.co.z - RJ.OZ) * 1000, -66.) - M.v0) * RES / LADO)
    bm.to_mesh(me); bm.free(); me.update(); print('[feicao] furos do maxilar', len(ar), 'beiras', len(n), 'triângulos')


def bochecha(me, RJ):
    """Da têmpora à costeleta e ao maxilar, dos dois lados: cada ponto só anda para dentro ou para fora, visto do eixo da cabeça."""
    P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); pc = RJ.pedacos(len(P), F); x = P[:, 0] - RJ.MEIO; v = (P[:, 2] - RJ.OZ) * 1000; cp = max(np.unique(pc), key=lambda k: (pc == k).sum())
    r = np.hypot(x, P[:, 1]); a = np.arctan2(x, -P[:, 1]); livre = (pc == cp) & (np.abs(a) > np.radians(31)) & (np.abs(a) < np.radians(78)) & (v > -100) & (v < 46) & (r > .045) & (r < .12); q = r + (emenda(r * 1000, np.stack([a * .085, P[:, 2]], 1), F, livre) / 1000 - r) * suave(-96, -74, v)
    Q = P.copy(); Q[:, 0] = RJ.MEIO + np.sin(a) * q; Q[:, 1] = -np.cos(a) * q; d = np.linalg.norm(Q - P, axis=1) * 1000; print('[feicao] bochecha', int(livre.sum()), 'pontos, até mm', round(float(d.max()), 1)); k = np.where(livre & (np.abs(x) > .040))[0]
    on, de = RJ.GUARDA['desvio']; RJ.GUARDA['desvio'] = np.concatenate([on, (P[k][:, [0, 2]] - (RJ.MEIO, RJ.OZ)) * 1000]), np.concatenate([de, (Q[k] - P[k])[:, [0, 2]] * 1000]); me.vertices.foreach_set('co', Q.astype(np.float32).ravel()); me.update()


# ------------------------------------------------------------------------------------------------ relevo
def nariz(M):
    """Largo e curto: dorso que abre para a ponta redonda, duas asas cheias com sulco atrás, fundidos numa forma só. Milímetros para a frente."""
    u, v = np.abs(M.u), M.v; bola = lambda c, r, mm, q: mm * np.exp(-(((u - c[0]) / r[0]) ** 2 + ((v - c[1]) / r[1]) ** 2) ** q)
    p = b.liga(((24, 0), (13, 3.2), (4, 8.6), (-6, 12.4), (-16, 14.4), (-25, 15.2), (-33, 15.8), (-40, 15.6), (-46, 11.0), (-50, 4.4), (-55, .8), (-62, 0)), v); w = b.liga(((18, 13), (4, 11.4), (-12, 12.4), (-26, 14.4), (-38, 15), (-62, 14)), v)
    X = np.stack([p * np.exp(-(u / w) ** 1.75), bola((0, -37.6), (12.8, 10.4), 18.0, 1.3), bola((15.6, -38.6), (10.0, 8.4), 11.6, 1.45)]); k = 2.2; H = k * np.log(np.exp(X / k).sum(0)) - k * np.log(3); an = np.hypot((u - 16.0) / 11.6, (v + 38.4) / 10.6)
    return (H - 1.1 * np.exp(-((an - 1.12) / .20) ** 2) * suave(15, 20, u)) * suave(-55, -49.4, v) + b.morro(M, (9.4, -48.2), (4.4, 1.9), -1.6)


class olho_do_relevo:
    """O relevo da órbita não muda com a altura do olho desenhado."""
    def __init__(s, ros): s.olhos, s.meio, s.hw, s.hh = ros.olhos, ros.meio, ros.hw, HH / 1000


def relevo(M, H, ros):
    H = b.ovo(M, H, ros, 12); k = suave(-46, -62, M.v); H = H * (1 - k) + borra(H, 13 / M.p) * k        # da barba velha sobrava um calombo na bochecha, agora livre
    H = H - nariz(M)
    H = H + b.olhos(M, olho_do_relevo(ros), cova=3.6, globo=2.0, palpebra=.9, canto=2.2, osso=.8) + b.labios(M, ros, 6.0, 10.6, 2.0, 2.7)
    H = H + b.morro(M, (43, -24), (16, 12), 2.0, -22) + b.morro(M, (48, -50), (12, 14), -1.8) + b.morro(M, (0, 20), (24, 9), 1.6, dois=False) + b.morro(M, (34, 21), (18, 8), .8) + b.morro(M, (0, 9), (10, 6), -1.4, dois=False) + b.morro(M, (0, -55), (14, 3.6), 1.4, dois=False) + b.morro(M, (55, 3), (7, 10), -2.2)
    return H + b.morro(M, (36, -14), (11, 4), .4, -6)        # a bolsa debaixo do olho


# ------------------------------------------------------------------------------------------------ pintura
BASE = (.436, .271, .196); SOMBRA = (.70, .615, .615); LUZ = (1.235, 1.27, 1.29); TINTA = (.150, .052, .044)        # pele, o tom de sombra e o de luz sobre ela, e o traço


def pinta(T, ros, g): pass        # tudo é desenhado no fim, em feicoes


class Desenho:
    """A face desenhada à mão livre em milímetros: áreas de cor chapada com borda definida e traços que afinam nas pontas, iguais dos dois lados."""
    def __init__(s, M): s.M = M; s.C = np.tile(np.array(BASE), M.u.shape + (1,)); s.u, s.v = np.abs(M.u), M.v

    def area(s, pts, tom, forca=1., mole=.10, mult=True, lado=0):
        """Uma área fechada, de contorno curvo. lado: 0 os dois, 1 ou -1 um só."""
        p = np.array(pts, float); p = FP.curva(np.concatenate([p[-2:], p, p[:3]]), 14 * (len(p) + 4) + 1); n = 14; p = p[2 * n:-2 * n - 1]
        for l in ((1, -1) if not lado else (lado,)):
            q = p * (l, 1); w = FP.Tela(s.C, s.M).janela(q[:, 0].min() - 2 - 3 * mole, q[:, 0].max() + 2 + 3 * mole, q[:, 1].min() - 2 - 3 * mole, q[:, 1].max() + 2 + 3 * mole); m = suave(-mole, mole, _dist(q, s.M.u[w], s.M.v[w])); s.tinge(w, m * forca, tom, mult)

    def tinge(s, w, m, tom, mult=True): q = s.C[w]; alvo = q * np.array(tom) if mult else np.broadcast_to(np.array(tom, float), q.shape); s.C[w] = q + (alvo - q) * m[..., None]

    def dobra(s, linha, queda, tom, forca, mole, pontas):
        """Sombra em meia-lua: definida ao longo da linha (u crescente) e desfeita em queda mm para baixo dela; some nas pontas (de, até, de, até)."""
        p = FP.curva(linha, 200); f = np.interp(s.u, p[:, 0], p[:, 1]); d = f - s.v; m = suave(-mole, mole, d) * (1 - suave(0, queda, d)) * suave(pontas[0], pontas[1], s.u) * suave(pontas[3], pontas[2], s.u); s.tinge((slice(None), slice(None)), m * forca, tom)

    def traco(s, pts, larg, cor=TINTA, forca=1., dois=True): T = FP.Tela(s.C, s.M); T.risco(pts, larg, cor, forca, .085, False, dois); s.C = T.C


def sobrancelha(D):
    """Sobrancelha branca e cheia, numa forma só: por dentro três pontas que sobem, por fora uma ponta que afina; sombra embaixo e poucos fios de traço."""
    M = D.M; CL, SO, RI, LZ = (np.array(MECHA[k]) for k in ('claro', 'sombra', 'risco', 'luz')); S = 1 - np.array(SOMBRA)
    forma = FP.curva(((13.2, 15.4), (13.6, 18.4), (15.6, 21.2), (19.0, 23.2), (21.6, 23.4), (24.6, 25.4), (27.6, 25.4), (31.0, 26.9), (37, 27.0), (43, 25.8), (47.6, 24.6), (49.6, 22.8), (56, 18.4), (62.4, 10.6), (55, 15.2), (47, 17.8), (38, 18.6), (29, 17.4), (21, 15.2), (15.4, 13.9), (13.2, 15.4)), 380)[:-1]
    aa = lambda f: np.clip(.5 + f / .16, 0, 1)
    for l in (1, -1):
        w = FP.Tela(D.C, M).janela(*sorted((l * 8, l * 68)), 5, 32); u, v = M.u[w] * l, M.v[w]; d = _dist(forma, u, v); C = D.C[w]; q = aa(_dist(forma + (0, -1.5), u, v)); C = C * (1 - q[..., None] * S); C = C + (np.array(TINTA) - C) * aa(d + .50)[..., None]
        baixo = _dist(forma + (-1.2, 2.5), u, v); tom = CL + (SO - CL) * (1 - aa(baixo))[..., None]; C = C + (tom - C) * aa(d)[..., None]; D.C[w] = C
    D.traco(((20.6, 21.4), (28, 24.0), (36, 25.2), (44, 23.6), (50, 20.6)), (.1, 1.5, 2.1, 1.4, .1), LZ)
    for p, g in ((((17.4, 17.0), (20.6, 20.0), (24.6, 21.8)), .7), (((25.4, 19.4), (31, 22.4), (38, 23.2)), .8), (((36.4, 20.2), (44, 21.4), (51, 19.6)), .8), (((47.6, 19.0), (53, 17.0), (57.4, 14.0)), .6)): D.traco(p, (.05, g, .05), RI)


def olhos(D, ros):
    """O olho aberto, com as mesmas contas de Villager.shader (EyeInk), e os cílios num traço só."""
    M = D.M; hw, hh, r = ros.hw * 1000, ros.hh * 1000, ros.r * 1000; g = ros.g; I = np.array(g['iris'])
    for cx, f in (((ros.olhos[0][0] - ros.meio) * 1000, 1), ((ros.olhos[1][0] - ros.meio) * 1000, -1)):
        w = FP.Tela(D.C, M).janela(cx - hw - 8, cx + hw + 8, -hh * 2, hh * 2.4); dx, dy = M.u[w] - cx, M.v[w]; t, y = dx / hw * f, dy / hh; cu, lo = ros.cima(t), ros.baixo(t); a = .09 / hh; dentro = suave(-a, a, cu - y) * suave(-a, a, y - lo) * (np.abs(t) < 1); C = D.C[w]
        bola = np.array(g['branco']) * (1 - np.array((.30, .27, .20)) * suave(.50, .42, cu - y)[..., None] * .9) * (1 - .08 * np.abs(t))[..., None]; ix, iy = dx / r, (dy - hh * .02) / r; d = np.hypot(ix, iy); e = .09 / r
        ir = I * (.60 + .87 * suave(.55, -.75, iy))[..., None] * (1 - .72 * suave(.80, .90, d))[..., None] + I * .55 * suave(.52, 0, np.hypot(ix * .9, iy + .52))[..., None]; b = suave(1 + e, 1 - e, d)[..., None]; bola = bola + (ir - bola) * b; p = suave(.40 + e, .40 - e, np.hypot(ix * 1.10, iy * .94))[..., None]; bola = bola + (np.array((.035, .02, .025)) - bola) * p; bola = bola * (1 - .22 * suave(.55, -.05, cu - y) * b[..., 0])[..., None]
        for q, h in ((1., suave(.27 + e, .27 - e, np.hypot(ix + .34, (iy - .40) * .85))), (.75, suave(.11 + e, .11 - e, np.hypot(ix - .36, iy + .44)))): bola = bola + (1 - bola) * (q * h)[..., None]
        C = C + (bola - C) * dentro[..., None]; m = ros.cilios(t.ravel(), y.ravel()).reshape(t.shape); D.C[w] = C + (np.array(g['cor_cilio']) - C) * m[..., None]


def labios(D, ros):
    """O de cima na sombra, com o arco do cupido; o de baixo cheio e rosado, com a luz numa forma só; entre eles a linha, que engrossa nos cantos."""
    M = D.M; hc, hb = FORMA['labio'][:2]; cx, bw, lin = boca_mm(ros); bz = float(lin(0)); w = FP.Tela(D.C, M).janela(-bw - 8, bw + 8, bz - 26, bz + 12); u, v = M.u[w], M.v[w]; t = (u - cx) / bw; at = np.abs(t); f = v - lin(u); e = .09; C = D.C[w]
    alto = hc * b.liga(((0, .80), (.08, .90), (.20, 1.08), (.45, .84), (.75, .42), (1, .02), (1.3, 0)), at); fundo = hb * b.liga(((0, 1), (.30, .96), (.55, .76), (.76, .45), (.90, .20), (1, .03), (1.3, 0)), at); poe = lambda C, m, cor: C + (np.array(cor) - C) * m[..., None]; ok = at < 1.02
    q = suave(.62, .55, at); som = suave(-e, e, 3.2 * (1 - (at / .60) ** 2) - np.abs(f + hb + 2.0) * 1.35) * (at < .60); C = C * (1 - som[..., None] * (1 - np.array(SOMBRA)))        # a sombra debaixo do lábio, em folha
    C = poe(C, suave(e, -e, np.abs(f - alto) - .34 * suave(.95, .6, at)) * ok * suave(.98, .86, at), (.24, .10, .085)); C = poe(C, suave(e, -e, np.abs(-f - fundo) - .42 * suave(.62, .35, at)) * (at < .62), TINTA)
    C = poe(C, suave(alto + e, alto - e, f) * (f >= 0) * ok, (.375, .175, .150)); C = poe(C, suave(fundo + e, fundo - e, -f) * (f < 0) * ok, (.575, .322, .272))
    C = poe(C, suave(-e, e, fundo * .30 - (-f)) * (f < 0) * suave(.90, .84, at), (.455, .225, .190)); C = poe(C, suave(-e, e, 1.15 * np.sqrt(np.clip(1 - (at / .50) ** 2, 0, 1)) - np.abs(-f - hb * .55 + 1.2 * at)) * (at < .50), (.690, .440, .375))
    esp = (.55 + .35 * suave(.30, 0, at) + .55 * suave(.60, .95, at)) * suave(1.05, .97, at); D.C[w] = poe(C, suave(esp + e, esp - e, np.abs(f)) * suave(1.05, 1.03, at), (.185, .055, .045))        # avermelhada: cinzenta, mor_corpo.py a tomava por bigode e a boca não abria inteira
    D.traco(((bw - .6, float(lin(bw)) + .2), (bw + 1.6, float(lin(bw)) - 1.2), (bw + 2.4, float(lin(bw)) - 3.0)), (1.0, 1.1, .1))


def feicoes(px, cor):
    """No lugar de feicoes de reparos: a face inteira, redesenhada. Primeiro as áreas chapadas de sombra e de luz, depois os traços, e por cima olhos, boca, sobrancelhas e barba."""
    ros = GUARDA['ros']; W = px.shape[1]; M = MF.Mapa(1 / RES, FP.U0, FP.U0 + LADO / RES, FP.V0, FP.V0 + LADO / RES); D = Desenho(M); tudo = (slice(None), slice(None)); u, v = D.u, D.v; S, L = SOMBRA, LUZ
    # luz: testa, maçãs, dorso e ponta do nariz, queixo
    D.area(((-25, 33), (-27, 39), (-20, 43.6), (0, 45), (20, 43.6), (27, 39), (25, 33), (12, 30.6), (0, 30), (-12, 30.6)), L, .28, 3., lado=1)
    D.area(((34, -20.5), (42, -18.6), (51, -17.6), (56.4, -20), (53, -26), (45, -30.4), (37.4, -29.6), (33, -25)), L, .30, 2.8)
    # sombra: a órbita desce da sobrancelha e fecha no lado do nariz
    D.area(((9.4, 12.8), (13, 13.6), (20, 15.6), (32, 18), (44, 17.4), (53, 12.0), (56, 6.6), (50, 10.4), (42, 13.6), (34, 14.4), (26, 12.8), (20.0, 8.4), (17.0, 2.0), (14.4, -5), (13.0, -13), (12.0, -21), (10.2, -14), (8.8, -6), (8.0, 2), (8.0, 8)), S, .62, 1.1)
    # sombra debaixo da maçã: uma meia-lua que sobe para a orelha, definida em cima, desfeita embaixo bem antes da barba
    D.dobra(((28, -52.5), (34, -47.6), (40, -42.4), (46, -36.6), (52, -30), (58, -23)), 13., S, .42, .9, (30, 41, 47, 54))
    # e a do nariz: a face de baixo, a asa e o que ele deita no bigode
    D.area(((22.6, -31.6), (24.8, -34.2), (26.0, -39.4), (25.0, -46.0), (19.6, -52.6), (10, -56.4), (0, -57.4), (0, -46.4), (6, -46.6), (12, -44.6), (18, -45.0), (22.4, -42), (24.0, -36.6)), S)
    D.area(((0, 8.0), (3.4, 4), (3.0, -8), (3.4, -20), (5.2, -27), (8.6, -32.6), (8.4, -39.4), (4.6, -42.8), (0, -43.4), (-4.6, -42.8), (-8.4, -39.4), (-8.6, -32.6), (-5.2, -27), (-3.4, -20), (-3.0, -8), (-3.4, 4)), L, .46, 2.4, lado=1); D.area(((14.4, -35.4), (16.4, -32.8), (19.4, -33.0), (21.4, -36.4), (18.8, -36.4)), L, .26, 1.0)
    # a pálpebra de cima pega um fio de luz; a bolsa de baixo, a sua sombra
    D.area(((24, 8.2), (29, 11.0), (36, 11.8), (44, 10.2), (49.6, 7.0), (42, 8.4), (34, 9.2)), L, .34, .5); D.area(((21.0, -9.6), (27, -14.4), (35, -16.4), (43, -14.8), (49.6, -10.0), (44.4, -16.4), (35.4, -19.4), (26.4, -17.0)), S, .55, .7)
    lado_ = suave(50, 53.5, u)[..., None]; planos = D.C * (1 - lado_) + np.array(BASE) * lado_; D.C = D.C * sombra_da_aba(v, u)        # dali para trás a pele de antes continua lisa
    # ---- traços. Olho: a dobra da pálpebra, uma linha embaixo, três riscos no canto
    D.traco(((17.6, 5.4), (20.8, 9.4), (27, 13.0), (35, 14.2), (43.6, 12.6), (50.8, 8.4), (55.2, 3.2)), (.15, 1.0, 1.35, 1.45, 1.4, 1.0, .10))
    D.traco(((20.8, -9.2), (27, -14.2), (35, -16.2), (43, -14.6), (49.8, -9.8)), (.10, 1.0, 1.35, 1.0, .10)); D.traco(((16.6, -4.6), (18.6, -8.2), (22.0, -10.8)), (.1, .8, .1))
    for a, q in ((2.4, 5.4), (-1.6, .6), (-5.4, -4.2)): D.traco(((55.6, a), (60, a + q * .36), (65.2, a + q)), (.35, 1.15, .08))
    # testa: três rugas calmas, a do meio mais funda, e a prega entre as sobrancelhas
    D.traco(((-29, 39.6), (-17, 42.6), (-7, 41.8), (0, 41.0), (7, 41.8), (17, 42.6), (29, 39.6)), (.08, 1.05, 1.25, 1.15, 1.25, 1.05, .08), dois=False); D.traco(((-34, 32.4), (-22, 36.0), (-9, 34.8), (0, 33.6), (9, 34.8), (22, 36.0), (34, 32.4)), (.08, 1.2, 1.55, 1.45, 1.55, 1.2, .08), dois=False); D.traco(((-13, 28.0), (-6, 27.4), (0, 26.6), (6, 27.4), (13, 28.0)), (.08, 1.0, 1.2, 1.0, .08), dois=False)
    D.traco(((7.2, 17.4), (6.2, 13.8), (7.0, 10.2)), (.08, .8, .08), forca=.7)
    # do nariz à boca
    D.traco(((27.8, -33.6), (31.6, -39.4), (35.8, -47.6), (39.0, -56.6), (40.4, -64)), (.08, .85, 1.10, .85, .08))
    # nariz: o contorno de cada asa, a base com as narinas, e o canto da ponta
    D.traco(((17.6, -29.0), (21.6, -29.8), (24.6, -33.6), (25.2, -39.6), (22.8, -44.6), (18.2, -47.0)), (.08, .60, .88, 1.0, 1.05, 1.0)); D.traco(((11.6, -35.6), (10.9, -39.4), (12.2, -42.6)), (.08, .6, .08), forca=.7)
    q = np.linspace(-18.4, 18.4, 41); a_ = np.abs(q); D.traco(list(zip(q, np.interp(a_, (0, 3, 6, 9, 12, 15, 18.4), (-50.4, -50.1, -48.7, -46.8, -46.0, -46.4, -47.0)))), np.interp(a_, (0, 3, 6, 9, 12, 15, 18.4), (.7, .8, .95, 1.25, 1.35, 1.2, 1.0)), dois=False); D.area(((6.4, -48.6), (9.2, -45.8), (13, -45.2), (16, -46.8), (12.6, -48.2)), (.10, .035, .03), mult=False)
    labios(D, ros); sobrancelha(D); olhos(D, ros)
    # a barba por cima de tudo
    tom, m, som = pelagem(M); k = (v < -44) * 1.; D.C = D.C * (1 - (som * k)[..., None] * (1 - np.array(S))); D.C = D.C + (tom - D.C) * (m * k)[..., None]
    f = 2; h, w = M.h // f, M.w // f; GUARDA['pele'] = MF.Mapa(M.p * f, M.u0, M.u0 + w * f * M.p, M.v0, M.v0 + h * f * M.p), planos[::f, ::f][:h, :w]
    ros.tom = np.array(BASE) * (1.0, .99, 1.07); de_lado = np.zeros(M.u.shape, bool); G = GUARDA['lados']; de_lado[G['y'], G['x'] - (W - LADO)] = True; de_lado |= u > 71.2; px[:, W - LADO:, :3] = np.where(de_lado[..., None], px[:, W - LADO:, :3], np.clip(D.C, 0, 1)); prova(ros); return px        # as beiras da folha são dos pedaços do lado (pinta_pelo)


def prova(ros):
    """JUSTINO_TINTA=arquivo guarda o que é preciso para refazer só a pintura, sem montar a pessoa (retrato/justino_tinta.py)."""
    import os, pickle, reparos.justino as RJ
    if not os.environ.get('JUSTINO_TINTA'): return
    pelo = RJ.GUARDA['pelo']; e = {k: getattr(ros, k) for k in ('g', 'nome', 'bx', 'bw', 'cz', 'bz', 'meio', 'hw', 'hh', 'r', 'olhos')}; pickle.dump(dict(ros=e, contorno=pelo.contorno, beira=pelo.beira, direcoes=GUARDA['direcoes'], lateral=GUARDA['lateral'], lados={k: GUARDA['lados'][k] for k in ('y', 'x', 'Q', 'w', 'ae')}), open(os.environ['JUSTINO_TINTA'], 'wb'))


def costura(px):
    """A pele de antes, em volta da face nova, com a cor dela; e, na linha em que as duas se encontram, a diferença que sobra some aos poucos."""
    import reparos.justino as RJ
    me = GUARDA['me']; m, q = GUARDA['pele']; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2) * (W, H)
    c = P[F].mean(1); u, v = np.abs(c[:, 0] - RJ.MEIO) * 1000, (c[:, 2] - RJ.OZ) * 1000; pc = RJ.pedacos(len(P), F); cp = np.bincount(pc).argmax(); velha = uv[:, :, 0].max(1) < W / 2; corpo = pc[F[:, 0]] == cp; L = []
    meus = velha & corpo & (u > 38) & (u < 95) & (v > -84) & (v < 96) & (c[:, 1] < -.012); dono = np.zeros((H, W), bool)
    for f in np.where(velha & ~meus)[0]:
        r = RJ.texeis(uv[f], 1.)
        if r is not None: dono[np.clip(r[0], 0, H - 1), np.clip(r[1], 0, W - 1)] = True
    for f in np.where(meus)[0]:
        r = RJ.texeis(uv[f], 12.)        # larga: de longe a textura é lida reduzida, e a cor velha ao lado da ilha aparecia num fio claro
        if r is not None: L.append(np.column_stack([r[0], r[1], r[2] @ P[F[f]], r[3]]))
    L = np.concatenate(L); L = L[(L[:, 0] >= 0) & (L[:, 0] < H) & (L[:, 1] >= 0) & (L[:, 1] < W // 2)]; L = L[(L[:, 5] < 1) | ~dono[L[:, 0].astype(int), L[:, 1].astype(int)]]; L = L[np.argsort(-L[:, 5], kind='stable')]        # o texel que está dentro de um triângulo manda no que só encosta
    y, x = L[:, 0].astype(int), L[:, 1].astype(int); a, b_, d = np.abs(L[:, 2] - RJ.MEIO) * 1000, (L[:, 4] - RJ.OZ) * 1000, L[:, 3] * 1000; w = suave(-14, -40, d) * suave(94, 80, b_) * suave(-84, -76, b_); cor = px[y, x, :3] + (m.le(q, np.minimum(a, 58), b_) * sombra_da_aba(b_, a, 1.1) - px[y, x, :3]) * w[:, None]; px[y, x, :3] = cor
    orelha(px, P, F, uv, velha & corpo & (u > 62) & (u < 112) & (v > -72) & (v < 44) & (c[:, 1] > -.045) & (c[:, 1] < .05), m.le(q, np.array(58.), np.array(-8.)), RJ)
    # as beiras comuns: a cor de um lado e do outro, um texel para dentro
    ch = np.round(P / 4e-5).astype(int); viu = {}; S = []
    for f in np.where(corpo & (u > 34) & (u < 95) & (v > -90) & (v < 98) & (c[:, 1] < -.012))[0]:
        for k in range(3): viu.setdefault(tuple(sorted((tuple(ch[F[f, k]]), tuple(ch[F[f, (k + 1) % 3]])))), []).append((f, k))
    def le(f, k, s, inv):
        A, B, C = (uv[f, (k + i) % 3] for i in range(3)); s = (1 - s if inv else s)[:, None]; z = A * (1 - s) + B * s; z = z + (C - z) / max(np.linalg.norm(C - (A + B) / 2), 1e-6) * 1.2; return px[np.clip(z[:, 1].astype(int), 0, H - 1), np.clip(z[:, 0].astype(int), 0, W - 1), :3]
    for l in viu.values():
        n_, v_ = [i for i in l if not velha[i[0]]], [i for i in l if velha[i[0]]]
        if not n_ or not v_: continue
        (f, k), (g, h) = n_[0], v_[0]; s = np.linspace(.06, .94, max(2, int(np.linalg.norm(P[F[f, k]] - P[F[f, (k + 1) % 3]]) / .0008))); X = P[F[f, k]] * (1 - s[:, None]) + P[F[f, (k + 1) % 3]] * s[:, None]; dif = le(f, k, s, False) - le(g, h, s, tuple(ch[F[f, k]]) != tuple(ch[F[g, h]])); S.append(np.column_stack([X, dif]))
    if not S: print('[feicao] AVISO: costura sem beiras'); return
    from mathutils.kdtree import KDTree
    S = np.concatenate(S); us_, vs_ = (S[:, 0] - RJ.MEIO) * 1000, (S[:, 2] - RJ.OZ) * 1000; S[:, 3:] /= sombra_da_aba(vs_, us_); S = S[(np.abs(S[:, 3:]).max(1) < .12) & (vs_ > -56) & (np.abs(vs_ - linha_da_aba(us_)) > 2.5)]; kd = KDTree(len(S)); [kd.insert(s[:3], i) for i, s in enumerate(S)]; kd.balance(); cel, inv = np.unique(np.round(L[:, 2:5] / .0005).astype(int), axis=0, return_inverse=True); inv = inv.ravel(); D = np.zeros((len(cel), 3))
    for i, X in enumerate(cel * .0005):
        z = kd.find_n(X, 12); dd = np.array([e[2] for e in z]) * 1000; pe = 1 / (dd + .5) ** 2; D[i] = (S[[e[1] for e in z], 3:] * pe[:, None]).sum(0) / pe.sum() * suave(15, 1, dd[0])
    px[y, x, :3] = np.clip(cor + D[inv] * sombra_da_aba(b_, a, 1.1), 0, 1); print('[feicao] costura', len(L), 'texels', len(S), 'amostras; diferença', np.abs(S[:, 3:]).mean().round(3), 'pior', np.abs(S[:, 3:]).max().round(3))


def orelha(px, P, F, uv, quais, pele, RJ):
    """As orelhas tinham riscos esverdeados: ficam com a cor do rosto e só parte do claro e escuro delas."""
    H, W = px.shape[:2]; L = []
    for f in np.where(quais)[0]:
        r = RJ.texeis(uv[f], 1.)
        if r is not None: L.append(np.column_stack([r[0], r[1], r[2] @ P[F[f]]]))
    L = np.concatenate(L); y, x = np.clip(L[:, 0].astype(int), 0, H - 1), np.clip(L[:, 1].astype(int), 0, W - 1); a, v, d = np.abs(L[:, 2] - RJ.MEIO) * 1000, (L[:, 4] - RJ.OZ) * 1000, L[:, 3] * 1000; cor = px[y, x, :3].astype(float); lum = cor.sum(1); med = np.median(lum); novo = pele * (np.clip(lum / med, .35, 1.5) ** .62 * .96)[:, None]
    w = suave(64, 74, a) * suave(-72, -58, v) * suave(44, 34, v) * suave(-44, -30, d) * suave(50, 40, d) * .9; px[y, x, :3] = cor + (novo - cor) * w[:, None]; print('[feicao] orelha', len(L), 'texels')


def pescoco_tinta(o, px):
    """O pescoço num tom só, com a sombra do queixo numa forma de borda definida; tendão e clavícula em traço saíam em zigue-zague na malha da garganta e não entram. Tudo em graus em volta
    do meio do próprio pescoço e em mm de altura: vale com ele mais grosso ou mais fino."""
    import reparos.justino as RJ
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); H, W = px.shape[:2]; uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2) * (W, H); pc = RJ.pedacos(len(P), F); corpo = pc[F[:, 0]] == np.bincount(pc).argmax(); c = P[F].mean(1)
    q = corpo & (uv[:, :, 0].max(1) < W / 2) & (c[:, 2] > 1.24) & (c[:, 2] < np.where(c[:, 1] > -.050, 1.57, 1.50)) & (np.abs(c[:, 0] - RJ.MEIO) < .15); y, x, Q = RJ.tinta(P, F, uv, q, 3.); cor = px[y, x, :3].astype(float); s = cor.sum(1) + 1e-6; pele = suave(.72, .64, cor[:, 2] / (cor[:, 0] + 1e-6)) * suave(1.24, 1.14, s) * suave(.03, .07, cor[:, 0] - cor[:, 2])
    v = (Q[:, 2] - RJ.OZ) * 1000; anel = corpo & (c[:, 2] > 1.415) & (c[:, 2] < 1.44) & (np.abs(c[:, 0] - RJ.MEIO) < .075); yc = float((c[anel, 1].min() + c[anel, 1].max()) / 2) if anel.any() else 0.; az = np.degrees(np.arctan2(np.abs(Q[:, 0] - RJ.MEIO), yc - Q[:, 1]))
    class M: pass
    M.u, M.v = (az * .8)[None], v[None]; D = Desenho.__new__(Desenho); D.M, D.u, D.v = M, M.u, M.v; D.C = np.tile(np.array(BASE), (1, len(v), 1)); tudo = (slice(None), slice(None)); jan, FP.Tela.janela = FP.Tela.janela, lambda *a: tudo
    try:
        D.tinge(tudo, suave(-1.6, 1.6, _dist(FP.curva(((-60, -60), (-60, -150), (-30, -176), (0, -178), (9, -175), (17, -166), (25, -150), (33, -128), (41, -100), (52, -72), (58, -52), (30, -20), (-30, -20), (-60, -60)), 300)[:-1], M.u, v[None])), SOMBRA)

    finally: FP.Tela.janela = jan
    pele = np.maximum(pele, suave(-132, -124, v) * suave(-52, -44, Q[:, 1] * 1000)); k = (pele * suave(-296, -286, v) * (1 - suave(-74, -66, v) * suave(-34, -44, Q[:, 1] * 1000)))[:, None]; px[y, x, :3] = np.clip(cor + (D.C[0] - cor) * k, 0, 1); g_ = (k[:, 0] > .5) & (v < -188) & (np.abs(Q[:, 0] - RJ.MEIO) < .05); GUARDA['garganta'] = Q[g_][::3]; print('[feicao] pescoço', int((k > .5).sum()), 'texels; meio y', round(yc, 3)); return px


# ------------------------------------------------------------------------------------------------ orelhas
BORDA = ((3, -9), (6.6, 1), (13.6, 6.8), (23, 9.2), (33, 7.6), (41.6, 1.8), (46.8, -7), (48.0, -17), (45.4, -27), (39.8, -36.6), (32.4, -45), (25.0, -52.6), (17.4, -57.8), (11.4, -57.2), (7.0, -52.0), (4.0, -43.4), (1, -33), (.8, -20)); QUADRO = (2386, 26, 4.9)        # canto e px por mm do pedaço da textura, o mesmo para as duas


def orelha_relevo(p, q, beira):
    """Quanto a orelha avança: hélice, sulco, anti-hélice, concha, trago e lóbulo, em mm. beira: distância até o contorno."""
    g = lambda c, r, mm: mm * np.exp(-((p - c[0]) / r[0]) ** 2 - ((q - c[1]) / r[1]) ** 2); aro = suave(-50, -36, q) * suave(4, 12, p + suave(-16, 0, q) * 9); dist = np.min([np.hypot(p - a, q - c) for a, c in FP.curva(((14, -42), (24, -37), (30.5, -27), (31, -17), (25.5, -8)), 40)], 0)
    return aro * (2.6 * np.exp(-((beira - 2.6) / 2.4) ** 2) - 1.2 * np.exp(-((beira - 8.2) / 2.6) ** 2)) + 2.2 * np.exp(-(dist / 3.4) ** 2) + g((17, -25), (9, 11), -6.0) + g((5, -29), (4, 6), 2.6) + g((16, -50), (9, 7), 1.6) + g((22, -3), (8, 3.6), -1.2)


def orelhas(o, px, RJ):
    """Orelhas novas: as de antes tinham cem pontos e um texel por milímetro, um contorno em quinas e uma aba solta em cima. O contorno agora é uma curva só."""
    import bmesh
    from mathutils import Vector
    me = o.data; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); pc = RJ.pedacos(len(P), F); corpo = pc == np.bincount(pc).argmax(); u, v, y = np.abs(P[:, 0] - RJ.MEIO) * 1000, (P[:, 2] - RJ.OZ) * 1000, P[:, 1] * 1000
    # a de antes murcha até a pele da cabeça e fica escondida por trás da nova
    solta = corpo & (u > 57) & (y > -43) & (y < 16) & (v > -64) & (v < 15); e, g = RJ.vizinhos(len(P), F[corpo[F].all(1)]); x = u.copy(); x[solta] = 66
    for _ in range(900): x = np.where(solta, RJ.media(x, e, g), x)
    x = np.where(solta, np.minimum(x - 1.2, u), u); Q = P.copy(); Q[:, 0] = RJ.MEIO + np.sign(P[:, 0] - RJ.MEIO) * x / 1000; me.vertices.foreach_set('co', Q.astype(np.float32).ravel())
    c = FP.curva(BORDA + BORDA[:1], 600)[:-1]; s_ = np.r_[0, np.cumsum(np.hypot(*np.diff(np.concatenate([c, c[:1]]), axis=0).T))]; n = 56; c = np.stack([np.interp(np.linspace(0, s_[-1], n, endpoint=False), s_, np.r_[c[:, k], c[0, k]]) for k in (0, 1)], 1); meio = np.array((18., -25.)); aneis = [(r, 0) for r in (.16, .32, .47, .60, .71, .80, .88, .95, 1.)] + [(1.012, -1.8), (.985, -3.6), (.90, -5.4), (.70, -9), (.42, -17)]
    pt, h = [meio[None]], [np.zeros(1)]
    for r, recua in aneis: q = meio + (c - meio) * r; pt.append(q); h.append(np.full(n, float(recua)))
    pt, h = np.concatenate(pt), np.concatenate(h); beira = np.min([np.hypot(pt[:, 0] - a, pt[:, 1] - d) for a, d in np.concatenate([c, (c + np.roll(c, -1, 0)) / 2])], 0); ok = np.arange(len(pt)) <= 9 * n; rl = orelha_relevo(pt[:, 0], pt[:, 1], beira); borda_ = rl[8 * n + 1:9 * n + 1]
    h = np.where(ok, rl - 1.2 * suave(2.0, 0, beira), h + np.r_[0, np.tile(borda_, len(aneis))] * (h > -5)) - 11.0 * suave(9, 0, pt[:, 0]) * suave(-66, -53, pt[:, 1]) * suave(3, -8, pt[:, 1]); fi = np.radians(29); a0 = b.liga(((-62, 61.5), (-45, 65), (-25, 69), (0, 73), (12, 74)), pt[:, 1])
    X = np.stack([a0 + pt[:, 0] * np.sin(fi) + h * np.cos(fi), pt[:, 1], -37 + pt[:, 0] * np.cos(fi) - h * np.sin(fi)], 1); faces = [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)]
    for a in range(len(aneis) - 1):
        for k in range(n): i, j = 1 + a * n + k, 1 + a * n + (k + 1) % n; faces += [(i, i + n, j + n), (i, j + n, j)]
    x0, y0, esc = QUADRO; U = np.stack([x0 + (pt[:, 0] + 6) * esc, y0 + (pt[:, 1] + 64) * esc], 1) / (W, H)
    # o cabelo em volta desce para trás da orelha: a casca passava por cima dela e lhe cortava o alto
    pelo = RJ.GUARDA['pelo']; K = pelo.X; perto = np.where((np.abs(K[:, 0] - RJ.MEIO) > .05) & (np.abs(K[:, 1] + .012) < .05) & (np.abs(K[:, 2] - RJ.OZ + .020) < .062))[0]; fr = X[ok & (pt[:, 0] > 3)]; d_ = np.hypot(K[perto, 1][:, None] * 1000 - fr[None, :, 2], (K[perto, 2][:, None] - RJ.OZ) * 1000 - fr[None, :, 1]); viz = d_.argmin(1); dist = np.maximum(d_.min(1) - 2.5, 0) * .62; rosto_ = RJ.BVHTree.FromPolygons(Q.tolist(), F[corpo[F].all(1)].tolist()); piso = lambda Z: np.array([abs(h_[0][0] - RJ.MEIO) * 1000 if (h_ := rosto_.ray_cast(Vector((RJ.MEIO + np.sign(q[0]) * .13, q[1], q[2])), Vector((-np.sign(q[0]), 0, 0)), .12))[0] is not None else 0 for q in Z]); chao = piso(K[perto]); teto = np.maximum(fr[viz, 0] - 3.2 + 1.5 * dist + 22 * suave(8.5, 13.5, (K[perto, 2] - RJ.OZ) * 1000), np.where(K[perto, 1] * 1000 < -25, chao + 2.2, 0)); ku = np.abs(K[perto, 0] - RJ.MEIO) * 1000; baixa = (dist < 14) & (ku > teto); pm = np.array([v_.co[:] for v_ in me.vertices]); novo_ = K.copy()
    novo_[perto[baixa], 0] = RJ.MEIO + np.sign(K[perto[baixa], 0] - RJ.MEIO) * teto[baixa] / 1000; from_ = {}
    ky, kv = K[:, 1] * 1000, (K[:, 2] - RJ.OZ) * 1000; dentro_ = 5.5 * suave(-42, -54, kv) * suave(-110, -90, kv) * suave(34, 18, ky) * suave(-6, 2, ky); n_ = np.where((dentro_ > .01) & (np.abs(K[:, 0] - RJ.MEIO) > .03))[0]; u_ = np.abs(novo_[n_, 0] - RJ.MEIO) * 1000; novo_[n_, 0] = RJ.MEIO + np.sign(novo_[n_, 0] - RJ.MEIO) * np.where(u_ > (pi_ := piso(K[n_]) + 1.1), np.maximum(u_ - dentro_[n_], pi_), u_) / 1000; muda = np.unique(np.r_[perto[baixa], np.where(dentro_ > .01)[0]])        # e a ponta da nuca não aparece por baixo do lóbulo
    for i in muda: from_[tuple(np.round(K[i], 5))] = i
    for i in np.where((np.abs(pm[:, 0]) > .04) & (np.abs(pm[:, 1]) < .08) & (np.abs(pm[:, 2] - RJ.OZ) < .1))[0]:
        k_ = from_.get(tuple(np.round(pm[i], 5)))
        if k_ is not None: me.vertices[i].co = tuple(novo_[k_])
    pelo.X = novo_; print('[feicao] cabelo atrás da orelha:', int(baixa.sum()), 'pontos, até mm', round(float((ku - teto)[baixa].max(initial=0)), 1))
    bm = bmesh.new(); bm.from_mesh(me); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.active; gh = o.vertex_groups['Head'].index; GUARDA['orelha'] = []
    for lado in (1, -1):
        Y = np.stack([RJ.MEIO + lado * X[:, 0] / 1000, X[:, 2] / 1000, RJ.OZ + X[:, 1] / 1000], 1); V = [bm.verts.new(tuple(q)) for q in Y]; GUARDA['orelha'].append(Y)
        for v_ in V: v_[dl][gh] = 1.
        nf = np.cross(Y[faces[60][1]] - Y[faces[60][0]], Y[faces[60][2]] - Y[faces[60][0]]); troca_ = nf[0] * lado < 0
        for f in faces:
            f = f[::-1] if troca_ else f; q = bm.faces.new([V[i] for i in f]); q.smooth = True
            for l, i in zip(q.loops, f): l[ul].uv = U[i]
    bm.to_mesh(me); bm.free(); me.update()
    # pintura: a pele do rosto, a concha numa sombra só, luz no aro e no lóbulo, e três traços que afinam
    m_, q_ = GUARDA['pele']; M = MF.Mapa(1 / esc, -6, 54, -64, 14); T = FP.Tela(np.ones(M.u.shape + (3,)) * m_.le(q_, np.array(58.), np.array(-8.)), M)
    D = Desenho.__new__(Desenho); D.M, D.C, D.u, D.v = M, T.C, M.u, M.v
    D.area(((9, -14), (13, -3), (23, 1.2), (33, -.6), (38.6, -8), (39.4, -17), (36, -27), (30, -36), (33.4, -25), (32.8, -14), (27, -6.6), (18.6, -6.6), (13.4, -12.6), (12.6, -20), (17, -22), (24.6, -20), (25.4, -27), (20.6, -34.4), (13, -37), (8.6, -33), (7.6, -24)), SOMBRA, lado=1); D.area(((13, 4.8), (23, 6.8), (33, 5.2), (41, -1.6), (44.4, -13), (43.4, -23), (41.2, -13), (37.6, -4), (30, 1.8), (20, 3.4)), LUZ, .7, .2, lado=1); D.area(((13, -47.6), (19, -46.6), (22, -50), (17.6, -54.4), (12.4, -52.6)), LUZ, .5, .2, lado=1); r = lambda p, w: D.traco(p, w, dois=False)
    r(((9.0, -15.0), (8.6, -6.4), (13.4, 1.0), (23, 3.8), (32.4, 2.0), (39.2, -4.6), (41.6, -14.6), (39.0, -25.4), (32.6, -35.6), (25.8, -43.0)), (.2, 1.1, 1.5, 1.6, 1.6, 1.6, 1.6, 1.4, 1.0, .1)); r(((20.0, -8.6), (26.6, -11.4), (29.6, -18.6), (27.8, -28.0), (21.6, -35.8), (13.6, -39.0), (9.0, -36.4)), (.1, 1.1, 1.5, 1.6, 1.5, 1.2, .1)); r(((8.4, -19.6), (11.6, -24.0), (11.4, -30.0), (8.2, -34.6)), (.1, 1.3, 1.4, .1)); T.C = D.C
    px[y0:y0 + M.h, x0:x0 + M.w, :3] = np.clip(T.C, 0, 1); print('[feicao] orelhas novas', len(X) * 2, 'pontos', len(faces) * 2, 'triângulos; murchas', int(solta.sum()), 'quadro', M.w, M.h); return px


# ------------------------------------------------------------------------------------------------ expressões e acabamento
def ergue(o, ros, nome, de, fo, sobe, junta=0., meio=0., lado=0, alto=14.):
    """Como base.move_sobrancelha, mas a pele entre a pálpebra e a sobrancelha estica por igual: a dobra do olho sobe numa curva só, sem canto quadrado."""
    olho = HH
    def anda(u, v, y):
        a = np.abs(u); q = np.clip((a - de[0]) / (fo[0] - de[0]), 0, 1); linha = de[1] + (fo[1] - de[1]) * q + 4 * 2.2 * q * (1 - q); k = np.clip((v - olho * 1.05) / np.maximum(linha - 1.5 - olho * 1.05, 4), 0, 1); w = np.where(v < linha, k ** 1.35, np.exp(-((v - linha) / alto) ** 4)) * suave(fo[0] + 18, fo[0] + 2, a) * (.40 + .60 * suave(0, de[0], a))
        if lado: w = w * suave(-3, 5, u * lado)
        return -np.sign(u) * junta * (1 - q) * w * suave(1, 7, a), (sobe[0] * (1 - q) + sobe[1] * q + meio * 4 * q * (1 - q)) * w, 0
    b.forma(o, ros, nome, anda)


def formas(o, ros, cab):
    GUARDA['malha'] = o.data; de, fo = (16, 17.4), (58.5, 13.6)
    for nome, lado in (('testaE', -1), ('testaD', 1)): ergue(o, ros, nome, de, fo, (9.4, 8.2), meio=1.6, lado=lado, alto=16.)
    ergue(o, ros, 'franze', de, fo, (-7.6, .6), junta=5.0, meio=-1.8, alto=9.5); ergue(o, ros, 'aflige', de, fo, (8.0, -3.0), junta=2.4, alto=14.)
    boca_limpa(o, ros)
    K = o.data.shape_keys.key_blocks; n = len(o.data.vertices) * 3; A, B = np.zeros(n, np.float32), np.zeros(n, np.float32); K['sorriso'].data.foreach_get('co', A); K['base'].data.foreach_get('co', B); K['sorriso'].data.foreach_set('co', B + (A - B) * 1.22)        # já na simpatia o canto da boca se vê subir
    # no riso a bolsa sobe com a maçã do rosto
    b.forma(o, ros, 'sorriso', lambda u, v, y: (0, 2.4 * np.exp(-(((np.abs(u) - 38) / 17) ** 2 + ((v + 17) / 9) ** 2)) * suave(-5.5, -11, v), 0), soma=True)


def boca_limpa(o, ros):
    """A pele escondida pelo bigode, que mor_rosto_vivo.py tomava por fundo de boca, volta a ser lábio; e o pelo em volta da boca anda com ela."""
    me = o.data; K = me.shape_keys.key_blocks; n = len(me.vertices); co = lambda k: (lambda a: (k.data.foreach_get('co', a), a.reshape(-1, 3).astype(float))[1])(np.zeros(n * 3, np.float32)); B = co(K['base']); f, e = ros.f, ros.e
    # a pele atrás do bigode anda com os vizinhos
    ruim = ros.atras & (np.abs(f) > .0012); ar = np.array([x.vertices[:] for x in me.edges]); ar = np.concatenate([ar, ar[:, ::-1]]); ar = ar[ruim[ar[:, 0]]]; qt = np.maximum(np.bincount(ar[:, 0], minlength=n), 1)
    for nome in ('fala', 'piteira'):
        D = co(K[nome]) - B; D[ruim] = 0
        for _ in range(60): D[ruim] = np.stack([np.bincount(ar[:, 0], D[ar[:, 1], k], n) / qt for k in range(3)], 1)[ruim]
        K[nome].data.foreach_set('co', (B + D).astype(np.float32).ravel())
    # mor_rosto_vivo.py deixa andar só um quarto a pele pintada de bigode, e a pele se rasgava em lascas no canto do sorriso: anda inteira, e o bigode vai com ela
    import reparos.justino as RJ
    pc_ = RJ.pedacos(n, np.array([p.vertices[:] for p in me.polygons])); big = GUARDA['bigode'] & (pc_ == np.bincount(pc_).argmax())
    for nome in ('sorriso', 'triste'): D = co(K[nome]) - B; D[big] *= 4; K[nome].data.foreach_set('co', (B + D).astype(np.float32).ravel())
    fala_e_bico(ros, K, co, B)
    # bigode e barba em volta da boca andam com a pele que cobrem: parados, ela os furava em pontinhos nos cantos
    import reparos.justino as RJ
    from mathutils.kdtree import KDTree
    F = np.array([p.vertices[:] for p in me.polygons]); pc = RJ.pedacos(n, F); L = np.stack([np.abs(B[:, 0] - ros.meio), B[:, 2] - ros.origem[1], B[:, 1]], 1) * 1000; perto = (L[:, 0] < 56) & (L[:, 1] < -48) & (L[:, 1] > -112) & (L[:, 2] < -45); cp = np.bincount(pc).argmax(); pelo = RJ.GUARDA['pelo']; ph = pc[int(np.argmin(np.linalg.norm(B - pelo.X[np.argmax(pelo.X[:, 1])], axis=1)))]
    ca = np.where(perto & (pc == ph))[0]; sk = np.where(perto & (pc == cp) & ~ruim & (np.abs(f) > e * 1.5))[0]; at_ = np.abs(ros.t); arv = []        # em cima e embaixo da linha da boca, cada pelo segue a pele do seu lado
    for lado in (sk, sk[(f[sk] > 0) | (at_[sk] > 1.02)], sk[(f[sk] < 0) | (at_[sk] > 1.02)]): kd = KDTree(len(lado)); [kd.insert(B[i], i) for i in lado]; kd.balance(); arv.append(kd)
    qs = [arv[0 if at_[i] > 1.12 else 1 if f[i] > 0 else 2].find_n(B[i], 6) for i in ca]; gi = np.array([[j for _, j, _ in q] for q in qs]); gd = np.array([[d for _, _, d in q] for q in qs]); w = 1 / (gd + .0008) ** 2; w /= w.sum(1)[:, None]; k_ = (suave(56, 46, L[ca, 0]) * suave(-48, -54, L[ca, 1]) * suave(-112, -100, L[ca, 1]))[:, None]
    for nome in ('fala', 'sorriso', 'triste', 'piteira'):
        D = co(K[nome]) - B; de = (D[gi] * w[..., None]).sum(1); de = de * np.where((f[ca] > 0) & (nome == 'fala'), suave(1.0, 1.25, at_[ca]), 1)[:, None]
        D[ca] += (de - D[ca]) * k_; K[nome].data.foreach_set('co', (B + D).astype(np.float32).ravel())
    vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); boca = me.uv_layers['boca'].data; uv = np.zeros(len(vi) * 2, np.float32); boca.foreach_get('uv', uv); uv = uv.reshape(-1, 2); uv[ruim[vi], 0] = .06; boca.foreach_set('uv', uv.ravel())
    me.update(); print('[feicao] boca: pele atrás do bigode', int(ruim.sum()), 'pelo em volta', len(ca))


def iguala(px):
    """Atrás da costeleta o cabelo de um lado saía mais escuro que o do outro, com um degrau reto em cima da orelha: o lado direito recebe a tinta do esquerdo, espelhada."""
    from mathutils.kdtree import KDTree
    G = GUARDA['lados']; ae, y, x = G['ae'], G['y'], G['x']; a = ae[:, 0]; de = np.where((a > 72) & (a < 140) & (ae[:, 1] > -8))[0]; pa = np.where((a < -72) & (a > -134) & (ae[:, 1] > -8))[0]; kd = KDTree(len(de)); [kd.insert((a[i], ae[i, 1], 0), i) for i in de]; kd.balance()
    q = np.array([kd.find((-a[i], ae[i, 1], 0))[1] for i in pa]); novo = px[y[q], x[q], :3].astype(float); velho = px[y[pa], x[pa], :3].astype(float); k = suave(134, 112, -a[pa])[:, None]; f = (-a[pa] > 84) & (-a[pa] < 104)
    for e in (0, 15, 30, 45): z = f & (np.abs(ae[pa, 1] - e) < 5); print('[feicao] lados: altura', e, 'era', velho[z].mean().round(3), 'fica', novo[z].mean().round(3), 'pelo', G['m'][pa][z].mean().round(2), G['m'][q][z].mean().round(2), 'tom', G['tom'][pa][z].mean().round(3), G['tom'][q][z].mean().round(3))
    px[y[pa], x[pa], :3] = velho * (1 - k) + novo * k; return px


def fala_e_bico(ros, K, co, B):
    """A boca que fala desce mais e em curva redonda, e o bico faz um "o": os cantos entram, a linha arqueia por cima e a de baixo desce."""
    t, f = ros.t, ros.f; at, s = np.abs(t), np.sign(t); mm, bw = .001 * ros.esc, ros.bw; A = 11.5 * mm; q = np.clip(1 - at ** 2, 0, 1); p0, pn = q ** 1.1, q ** .8; den = ros.dentro > .4; poe = lambda n, D: K[n].data.foreach_set('co', (B + D).astype(np.float32).ravel()); frente = suave(ros.boca_y + .060, ros.boca_y + .030, B[:, 1])
    D = co(K['fala']) - B; baixo = ros.ok & (at < 1) & (f < -1e-6) & ~den; D[baixo, 2] -= (A * (pn - p0) * np.exp(-(np.clip(-f, 0, None) / (13 * mm)) ** 1.6) * frente)[baixo]; D[den, 2] *= (pn / np.maximum(p0, .03))[den]; D[D[:, 2] < 0] *= FALA
    # de lado, o corte não recua até a barba: os cantos vêm 3 mm para a frente e o escuro da boca fica logo atrás dos lábios
    D[den | ros.atras, 1] *= .55; D[:, 1] -= .0030 * np.exp(-((at - .96) / .30) ** 2) * np.exp(-(f / .012) ** 2) * frente * ros.ok
    # pontos da malha antiga a um fio da beira do lábio (menos de .08 mm) ficavam para trás dela, e o lábio se abria em dentinhos: andam com a beira
    beira = den & ros.ok & (at < 1) & ~ros.atras & (np.abs(f) > ros.e * .62) & (np.abs(f) < ros.e * 1.01); fio = den & (np.abs(ros.dentro - .5) < .004) & ros.ok & (at < 1)
    for lado in (1, -1):
        a_, c_ = np.where(beira & (f * lado > 0))[0], np.where(fio & (f * lado > 0))[0]; c_ = c_[np.argsort(t[c_])]
        for k in range(3): D[a_, k] = np.interp(t[a_], t[c_], D[c_, k])
    print('[feicao] beira do lábio', int(beira.sum()), 'pontos, guia', int(fio.sum()))
    poe('fala', D); ros.esc *= FALA
    # o bico: os lábios andam inteiros até 6 mm em volta; a barba, um quinto disso e toda junta, e só a pele lisa entre os dois estica. A abertura em volta da boca segue oval
    dentro_ = at < 1; redonda = lambda a: (.0120 * np.sqrt(1 - np.clip(1 - a ** 2, 0, 1) ** 1.6) - .3 * bw * a) / .7; X1 = redonda(np.minimum(at, .86)); W = float(redonda(np.array(.86))); X = np.abs(B[:, 0] - ros.meio); db = barba_forma(X * 1000, (B[:, 2] - ros.origem[1]) * 1000)
    longe = np.exp(-(np.clip(at - 1, 0, None) * bw / .014) ** 2); gv = np.exp(-(f / .015) ** 2) * frente; gh = np.exp(-(f / np.where(f < 0, .022, .013)) ** 2) * frente; pele = ros.ok & ~den & ~ros.atras & (np.abs(f) < .004) & (at < 1.25); c = np.polyfit((B[pele, 0] - ros.bx) ** 2, B[pele, 1], 1)[0]; u = at * bw; curva_ = lambda dx: c * ((u + dx) ** 2 - u ** 2) * .85
    solto = np.maximum(suave(-3.2, -6.0, db), suave(.0065, .0030, np.abs(f)) * suave(1.12, 1.0, at) * np.where(at < .5, suave(-1.4, -2.8, db), suave(-1.9, -3.4, db))); solto[k_pelo(B)] = 0
    dx = np.where(dentro_, X1 - at * bw, (W - bw) * longe) * gh; Q = np.zeros_like(D); Q[:, 0] = s * dx; Q[:, 2] = -.0052 * np.where(dentro_, 1 - pn, longe) * gv - f * np.exp(-(f / .014) ** 4) * np.where(f > 0, .10 + .55 * suave(.15, .90, at), .18 + .40 * suave(.15, .90, at)) * np.where(dentro_, 1, longe) * frente * ~den;        # os dois lábios afinam para os cantos: em volta do "o" a grossura é parecida
    Q[:, 1] = curva_(dx) - .0036 * np.exp(-(t / .7) ** 2) * np.exp(-(f / .011) ** 2) * frente
    db_ = -.17 * X * np.exp(-(X / .040) ** 4) * np.exp(-((f + .006) / .030) ** 2) * frente; J = np.zeros_like(D); J[:, 0] = s * db_; J[:, 1] = curva_(db_) - .0022 * np.exp(-(t / .8) ** 2) * np.exp(-(f / .016) ** 2) * frente; J[:, 2] = .0030 * np.exp(-((f + .024) / .013) ** 2) * np.exp(-(X / .030) ** 2) * frente
    Q = Q * solto[:, None] + J * (1 - solto[:, None]); k = D[:, 2] < 0; Q[k] += .12 * D[k]
    # no "o" o fundo da boca sobe para trás do lábio de cima: os dentes somem e fica um escuro só, que clareia de leve até a língua
    fu = np.clip(ros.dentro * 2 - 1, 0, 1) * (ros.ok & dentro_ & ~beira & (np.abs(f) < ros.e * 1.01)) * pn; Q[:, 2] += .0090 * fu; Q[:, 1] += .0040 * fu; print('[feicao] fundo do bico', int((fu > 0).sum())); poe('bico', Q); print('[feicao] bico até mm', round(float(np.linalg.norm(Q, axis=1).max() * 1000), 1), 'curva da boca', round(c, 2))


def termina(o, ros, cab):
    """O traço preto não risca a testa, a têmpora nem a volta da boca: ali não há silhueta, só emenda entre pele e pelo."""
    import reparos.justino as RJ
    me = GUARDA['malha'] = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); u, v = np.abs(P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000; ae = RJ.angulos(P - (RJ.MEIO, -.005, 1.54)); az, el = np.abs(ae[:, 0]), ae[:, 1]; perto = np.linalg.norm(P - (RJ.MEIO, -.005, 1.54), axis=1) < .135
    k = perto & ((az < 57) & (el > -2) & (el < 80) & (P[:, 1] < -.02) | (barba_forma(u, v) < 9) & (u < 47) & (v < -50) & (v > -104) & (P[:, 1] < -.04))
    from mathutils.kdtree import KDTree
    X = np.concatenate(GUARDA['orelha']); X = X[X[:, 1] < -.026]; kd = KDTree(len(X)); [kd.insert(q, i) for i, q in enumerate(X)]; kd.balance(); k |= np.array([kd.find(q)[2] < 3e-5 for q in P])        # a raiz da orelha, presa ao rosto, nunca é silhueta: ali o traço era um pingo preto
    k |= k_pelo(P) & (az > 57) & (az < 84) & (el > -26) & (el < 15)        # nem a costeleta junto da orelha
    vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); boca = me.uv_layers['boca'].data; uv = np.zeros(len(vi) * 2, np.float32); boca.foreach_get('uv', uv); uv = uv.reshape(-1, 2); q = k[vi] & (uv[:, 0] < .06); uv[q, 0] = .06; boca.foreach_set('uv', uv.ravel()); print('[feicao] sem traço', int(k.sum()))
    fundo_da_boca(o, ros); pescoco(o, ros)
    pelo_ = k_pelo(P); b.alisa(o, ros, lambda u, v, y: suave(37, 43, np.abs(u)) * suave(62, 56, np.abs(u)) * suave(-86, -78, v) * suave(-44, -52, v) * suave(-38, -46, y) * (~pelo_), 24, guarda=.6); sem_fio(o); normal_do_pelo(o); luz_da_orelha(o); luz_da_bochecha(o, ros, pelo_); luz = np.zeros(len(me.loops) * 3); me.calc_normals_split(); me.loops.foreach_get('normal', luz)
    b.alisa(o, ros, lambda u, v, y: suave(.8, 2.4, barba_forma(u, v)) * suave(16, 10, np.abs(u)) * suave(-53, -56, v) * suave(-74, -71, v) * suave(-50, -60, y) * pelo_, 16, guarda=.8)
    traco_do_pelo(o, pelo_ & (barba_forma(u, v) > np.where(u < 10, -.5, .8)) & (u < 26) & (v < -57) & (v > -106) & (P[:, 1] < -.04)); b.alisa(o, ros, lambda u, v, y: pelo_ * suave(-96, -106, v) * suave(66, 54, np.abs(u)) * suave(-30, -44, y), 9, guarda=0.); espinhos(o, ros, pelo_); volume(o, ros, pelo_); por_baixo(o, pelo_); traco_da_face(o, ros)
    me.normals_split_custom_set([tuple(q) for q in luz.reshape(-1, 3)]); arremata(o, ros)        # as normais ficam guardadas em relação à malha: mexida depois, ela as entortava e abria sombras roxas na barba


def volume(o, ros, pelo_):
    """Bigode e barba do queixo ganham corpo: a casca sai da pele em curva redonda, da beira até 3 ou 4 mm para a frente, com todas as formas."""
    me = o.data; K = me.shape_keys.key_blocks; n = len(me.vertices); X = np.zeros(n * 3, np.float32); K['base'].data.foreach_get('co', X); P = X.reshape(-1, 3).astype(float); u, v = np.abs(P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000; d = barba_forma(u, v); cheio = lambda larg: np.sqrt(1 - (1 - np.clip(d / larg, 0, 1)) ** 2)
    mm = np.maximum(3.6 * cheio(5.) * suave(-80, -72, v) * suave(40, 22, u), 3.2 * cheio(9.) * suave(-84, -92, v) * suave(44, 22, u) * suave(-128, -110, v)) * suave(-35, -50, P[:, 1] * 1000) * pelo_; anda = np.stack([0 * mm, -mm, 0 * mm], 1) / 1000
    for k in K: k.data.foreach_get('co', X); k.data.foreach_set('co', (X.reshape(-1, 3) + anda).astype(np.float32).ravel())
    me.vertices.foreach_set('co', (P + anda).astype(np.float32).ravel()); me.update(); print('[feicao] volume do bigode e da barba', int((mm > .1).sum()), 'pontos, até mm', round(float(mm.max()), 1))


def espinhos(o, ros, pelo_):
    """Entre a costeleta e a orelha, pontos sozinhos da casca furavam a orelha em espinhos: cada um volta para o meio dos vizinhos."""
    me = o.data; K = me.shape_keys.key_blocks; n = len(me.vertices); X = np.zeros(n * 3, np.float32); K['base'].data.foreach_get('co', X); P = X.reshape(-1, 3).astype(float); u, v, y = np.abs(P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000, P[:, 1] * 1000; onde = pelo_ & (u > 57) & (u < 90) & (v > -52) & (v < 15) & (y > -56) & (y < -6)
    e = np.array([x.vertices[:] for x in me.edges]); e = np.concatenate([e, e[:, ::-1]]); e = e[onde[e[:, 0]]]; q = np.maximum(np.bincount(e[:, 0], minlength=n), 1); Q = P.copy(); total = np.zeros(n, bool)
    for _ in range(12): m = np.stack([np.bincount(e[:, 0], Q[e[:, 1], k], n) / q for k in range(3)], 1); fora = onde & (np.linalg.norm(m - Q, axis=1) > .0013) & (np.sign(P[:, 0] - ros.meio) * (Q - m)[:, 0] > .0006); Q[fora] = m[fora]; total |= fora
    for k in K: k.data.foreach_get('co', X); k.data.foreach_set('co', (X.reshape(-1, 3) + Q - P).astype(np.float32).ravel())
    me.vertices.foreach_set('co', Q.astype(np.float32).ravel()); me.update(); print('[feicao] espinhos na orelha', int(total.sum()), 'até mm', round(float(np.linalg.norm(Q - P, axis=1).max() * 1000), 1))


def por_baixo(o, pelo_):
    """A pele que sobrou debaixo da barba recua dois milímetros: em volta do queixo uma ponta dela furava o pelo alisado."""
    import reparos.justino as RJ
    me = o.data; K = me.shape_keys.key_blocks; n = len(me.vertices); X = np.zeros(n * 3, np.float32); K['base'].data.foreach_get('co', X); P = X.reshape(-1, 3).astype(float); D = P - RJ.GUARDA['pelo'].C; r = np.linalg.norm(D, axis=1); ae = RJ.angulos(D); q = np.where(~pelo_ & (r < .15) & (np.abs(ae[:, 0]) < 72) & (ae[:, 1] < -28))[0]; q = q[RJ.GUARDA['pelo'].dist(D[q]) > 2.5]; anda = np.zeros((n, 3)); anda[q] = -D[q] / r[q][:, None] * .0022
    for k in K: k.data.foreach_get('co', X); k.data.foreach_set('co', (X.reshape(-1, 3) + anda).astype(np.float32).ravel())
    me.vertices.foreach_set('co', (P + anda).astype(np.float32).ravel()); me.update(); print('[feicao] pele por baixo da barba', len(q))


def traco_da_face(o, ros):
    """Testa, nariz, lábios e queixo de pele levam o mesmo traço do resto da silhueta. Ficam sem ele o corte da boca, os olhos e as narinas, que olham para baixo."""
    me = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); n = len(me.loops); vi = np.zeros(n, int); me.loops.foreach_get('vertex_index', vi); a, c = np.zeros(n * 2, np.float32), np.zeros(n * 2, np.float32); me.uv_layers['boca'].data.foreach_get('uv', a); me.uv_layers[0].data.foreach_get('uv', c); a, c = a.reshape(-1, 2), c.reshape(-1, 2)
    u, v = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000; cx, bw, lin = MF.boca_mm(ros); f = v - lin(u); ex = abs(ros.olhos[1][0] - ros.meio) * 1000; olho = np.hypot((np.abs(u) - ex) / (ros.hw * 1300), v / (ros.hh * 1700)) < 1; boca = (np.abs(f) < 1.6) & (np.abs(u) < bw + 2); narina = (np.abs(u) < 19) & (np.abs(u) > 3.5) & (v < -45.5) & (v > -53); vao = (barba_forma(np.abs(u), v) > np.where(v < -64, -9., -2.)) & (v < -52) & (np.abs(u) > 3.5)
    k = (c[:, 0] > .5) & (a[:, 0] < .1) & (a[:, 0] > .02) & ~(olho | boca | narina | vao)[vi]; a[k, 0] = 0; me.uv_layers['boca'].data.foreach_set('uv', a.ravel()); me.update(); print('[feicao] traço da face', int(k.sum()), 'cantos')


def traco_do_pelo(o, quais):
    """De perfil, bigode e barbicha fecham com o mesmo traço fino do resto da barba."""
    me = o.data; vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); d = me.uv_layers['boca'].data; a = np.zeros(len(vi) * 2, np.float32); d.foreach_get('uv', a); a = a.reshape(-1, 2); q = quais[vi] & (a[:, 0] < .1); a[q, 0] = 0; d.foreach_set('uv', a.ravel()); me.update(); print('[feicao] traço do bigode e da barbicha', int(quais.sum()))


def fundo_da_boca(o, ros):
    """O escuro da boca num tom só e a língua em rosa-vinho. O shader pinta por duas medidas de cada canto: a altura entre os lábios e a posição de lado. A altura
    vai de .10 a .72 (sem as beiras avermelhadas de 0 e 1, e já passada dos dentes no meio) e, para baixo, a posição de lado foge do meio, onde a língua é cheia: ela entra pela metade, em degradê."""
    me = o.data; n = len(me.loops); a, c = np.zeros(n * 2, np.float32), np.zeros(n * 2, np.float32); lb, lr = me.uv_layers['boca'].data, me.uv_layers['rosto'].data; lb.foreach_get('uv', a); lr.foreach_get('uv', c); a, c = a.reshape(-1, 2), c.reshape(-1, 2)
    q = (a[:, 0] > .4) & (np.abs(c[:, 1]) < 5); cx, bw = (ros.bx - ros.meio) * 10, ros.bw * 10; d = np.where(a[q, 0] < .69, np.round(a[q, 1]), a[q, 1]); a[q, 0] = np.where(a[q, 0] < .69, .5, a[q, 0]); x = np.abs(c[q, 0] - cx) / bw; k = np.clip(d * 2 - 1, 0, 1); a[q, 1] = np.interp(d, (0, .5, 1), (DENTES[1], .585, .72)); c[q, 0] = cx + bw * ((DENTES[0] + (1 - DENTES[0]) * suave(.70, 1.02, x)) * (1 - k) + (x ** 6 + (.44 + (LINGUA - .44) * np.clip(d * 2 - 1, 0, 1)) ** 6) ** (1 / 6) * k)
    lb.foreach_set('uv', a.ravel()); lr.foreach_set('uv', c.ravel()); me.update(); print('[feicao] fundo da boca', int(q.sum()), 'cantos')


def k_pelo(P):
    """Quais pontos são da casca do pelo, também os que o corte da boca pôs nela."""
    import reparos.justino as RJ
    from mathutils.kdtree import KDTree
    X = RJ.GUARDA['pelo'].X; kd = KDTree(len(X)); [kd.insert(q, i) for i, q in enumerate(X)]; kd.balance(); k = np.array([kd.find(q)[2] < 2e-5 for q in P]); pc = RJ.pedacos(len(P), np.array([p.vertices[:] for p in GUARDA['malha'].polygons]))
    for i in np.unique(pc[k]): m = pc == i; k[m] = k[m].mean() > .5
    return k


def sem_fio(o):
    """O fio claro na bochecha: nos triângulos da emenda a posição no rosto (UV 2) ia de -0,5 a 8 em poucos milímetros, passava pela altura dos
    olhos, e ali o shader pintava pálpebra. Esses triângulos ficam inteiros do lado de fora."""
    me = o.data; n = len(me.loops); a = np.zeros(n * 2, np.float32); c = me.uv_layers['rosto'].data; c.foreach_get('uv', a); a = a.reshape(-1, 2); bo = np.zeros(n * 2, np.float32); me.uv_layers['boca'].data.foreach_get('uv', bo); bo = bo.reshape(-1, 3, 2)[..., 0].max(1)
    t = a.reshape(-1, 3, 2); d = np.abs(t[..., 1]) < 5; m = d.any(1) & ~d.all(1) & (bo < .3); y = t[..., 1]; y[m] = np.where(d[m], 8., y[m]); c.foreach_set('uv', t.astype(np.float32).ravel()); me.update(); print('[feicao] emenda sem fio', int(m.sum()), 'triângulos')


def normal_do_pelo(o):
    """Barba e costeleta tomam a luz como um volume só: as quinas da casca faziam triângulos claros dentro da sombra."""
    import reparos.justino as RJ
    from mathutils.kdtree import KDTree
    me = o.data; pelo = RJ.GUARDA['pelo']; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); kd = KDTree(len(pelo.X)); [kd.insert(q, i) for i, q in enumerate(pelo.X)]; kd.balance(); dono = np.full(len(P), -1)
    for i in np.where(k_pelo(P))[0]: dono[i] = kd.find(P[i])[1]
    X, S = pelo.X, pelo.S; f = np.cross(X[S[:, 1]] - X[S[:, 0]], X[S[:, 2]] - X[S[:, 0]]); N = np.zeros_like(X); [np.add.at(N, S[:, k], f) for k in range(3)]; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15; e, g = RJ.vizinhos(len(X), S)
    for _ in range(40): N = np.stack([RJ.media(N[:, k], e, g) for k in range(3)], 1); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15
    N = .65 * N + .35 * pelo.D; ae = RJ.angulos(pelo.D); az = np.abs(ae[:, 0]); w = (.85 + .14 * suave(70, 56, az) * suave(6, -4, ae[:, 1])) * np.where((az < 60) & (ae[:, 1] < 0), suave(-3, -1, pelo.sl), suave(-2, 2, pelo.sl))
    # costeleta e têmpora tomam a luz da pele ao lado (o ovo de mor_traje.normais): com a sua, a sombra as cortava num bloco lilás na altura da orelha
    ros = GUARDA['ros']; L = np.stack([(X[:, 0] - ros.meio) * 1000, X[:, 1] * 1000, (X[:, 2] - RJ.OZ) * 1000], 1); fr = float(np.percentile(P[(np.abs(P[:, 0] - ros.meio) < .010) & (np.abs((P[:, 2] - RJ.OZ) * 1000 + 20) < 25), 1], 5)) * 1000; E = np.stack([L[:, 0] / 78 ** 2, (L[:, 1] - fr - 98) / 98 ** 2, (L[:, 2] + 22) / 128 ** 2], 1); E /= np.linalg.norm(E, axis=1)[:, None]
    k_ = np.maximum(suave(28, 40, az) * suave(98, 74, az) * suave(-44, -24, ae[:, 1]), .9 * suave(50, 38, az) * suave(-26, -18, ae[:, 1])); N = N / np.linalg.norm(N, axis=1)[:, None]; N = N * (1 - k_)[:, None] + E * k_[:, None]; w = np.maximum(w, .92 * k_); vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); me.calc_normals_split(); n = np.zeros(len(vi) * 3); me.loops.foreach_get('normal', n); n = n.reshape(-1, 3); k = dono[vi] >= 0; j = dono[vi][k]
    n[k] = n[k] * (1 - w[j])[:, None] + N[j] * w[j][:, None]; n /= np.linalg.norm(n, axis=1)[:, None] + 1e-15; me.normals_split_custom_set([tuple(q) for q in n]); print('[feicao] normal do pelo', int(k.sum()), 'cantos')


def pescoco(o, ros):
    """Debaixo do maxilar uma prega do pescoço caía na conta do fundo da boca e saía preta; e na quina do pescoço corria um fio de traço sem silhueta."""
    me = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); u, v, y = np.abs(P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000, P[:, 1] * 1000; vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi)
    a, c = (np.zeros(len(vi) * 2, np.float32) for _ in (0, 1)); me.uv_layers['boca'].data.foreach_get('uv', a); me.uv_layers['rosto'].data.foreach_get('uv', c); a, c = a.reshape(-1, 2), c.reshape(-1, 2); q = ((v < -96) & (y > -52) & (v > -140))[vi] & (a[:, 0] > .3); a[q, 0] = 0; c[q, 1] = 50; print('[feicao] pescoço: cantos que eram fundo de boca', int(q.sum()))
    from mathutils.kdtree import KDTree
    G = GUARDA['garganta']; kd = KDTree(len(G)); [kd.insert(q_, i) for i, q_ in enumerate(G)]; kd.balance(); z = np.where((u < 50) & (v < -188) & (v > -330) & (y < 0))[0]; perto = np.zeros(len(P), bool); perto[z] = [(kd.find(P[i])[2] or 9) < .0016 for i in z]; print('[feicao] garganta sem traço', int(perto.sum()))        # na abertura da camisa as dobras da pele viravam risquinhos soltos
    k = ((y > -44) & (y < -3) & (u < 57) & (v < -72) & (v > -195) | perto)[vi]; a[k, 0] = np.maximum(a[k, 0], .06); me.uv_layers['boca'].data.foreach_set('uv', a.ravel()); me.uv_layers['rosto'].data.foreach_set('uv', c.ravel())


def luz_da_bochecha(o, ros, pelo):
    """Na ponta da bochecha, entre o bigode e a costeleta, cada retalho de pele tinha a sua normal e um deles saía escuro: ali a luz é a média de 9 mm em volta."""
    me = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); L = np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000, P[:, 1] * 1000], 1); u, v, y = np.abs(L[:, 0]), L[:, 1], L[:, 2]; w = suave(32, 38, u) * suave(64, 58, u) * suave(-92, -84, v) * suave(-34, -46, v) * suave(-34, -44, y) * (~pelo); f = np.where((u > 24) & (u < 74) & (v > -100) & (v < -24) & (y < -26) & ~pelo)[0]
    vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); me.calc_normals_split(); n = np.zeros(len(vi) * 3); me.loops.foreach_get('normal', n); n = n.reshape(-1, 3); N = np.stack([np.bincount(vi, n[:, k], len(P)) for k in range(3)], 1); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15; T = np.median(N[f][(np.abs(u[f] - 40) < 8) & (np.abs(v[f] + 45) < 6)], 0); R = N.copy(); D = np.exp(-((L[f][:, None] - L[f][None]) ** 2).sum(2) / (2 * 9. ** 2)) * np.exp(-((N[f] * np.stack([np.sign(L[f, 0]), np.ones(len(f)), np.ones(len(f))], 1) - np.abs(T) * np.sign((np.abs(T[0]), T[1], T[2]))) ** 2).sum(1) / .5)[None]
    m = D @ N[f]; R[f] = m / (np.linalg.norm(m, axis=1)[:, None] + 1e-12); k = w[vi] > 0; c = w[vi][k][:, None]; n[k] = n[k] * (1 - c) + R[vi][k] * c; n /= np.linalg.norm(n, axis=1)[:, None] + 1e-15; me.normals_split_custom_set([tuple(q) for q in n]); print('[feicao] luz da bochecha', int((w > 0).sum()), 'pontos')


def luz_da_orelha(o):
    """As duas orelhas tomam a luz como uma forma macia: metade da dobra, metade do lado da cabeça."""
    from mathutils.kdtree import KDTree
    me = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); me.calc_normals_split(); n = np.zeros(len(vi) * 3); me.loops.foreach_get('normal', n); n = n.reshape(-1, 3); X = np.concatenate(GUARDA['orelha']); kd = KDTree(len(X)); [kd.insert(q, i) for i, q in enumerate(X)]; kd.balance()
    dela = np.array([abs(q[0]) > .055 and kd.find(q)[2] < 3e-5 for q in P]); k = dela[vi]; F = vi.reshape(-1, 3); f = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); N = np.zeros_like(P); [np.add.at(N, F[:, j], f) for j in range(3)]; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15; lado = np.stack([np.sign(P[:, 0]) * .86, np.full(len(P), -.50), np.full(len(P), .10)], 1); fora = suave(-.3, .5, (N * lado).sum(1))[:, None]
    N = N * (1 - .55 * fora) + lado * .55 * fora; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15; n[k] = N[vi][k]; me.normals_split_custom_set([tuple(q) for q in n]); print('[feicao] luz da orelha', int(dela.sum()), 'pontos')


# ------------------------------------------------------------------------------------------------ boca, bigode e nariz: a última demão
def arremata(o, ros):
    """Depois de tudo: o nariz e os lábios avançam, bigode e barbicha nascem rentes à pele, as formas da boca são refeitas numa conta só para pele e pelo, e por trás
    dos lábios entra um interior de verdade (dentes, língua e fundo) no lugar da tela em que o shader os pintava."""
    import os
    if os.environ.get('JUSTINO_PROVA'):        # guarda o estado de antes, para acertar isto sem montar a pessoa inteira
        import bpy, pickle
        e = {k: getattr(ros, k) for k in ('g', 'nome', 'bx', 'bw', 'cz', 'bz', 'qz', 'tz', 'meio', 'origem', 'boca_y', 'e', 'esc', 'hw', 'hh', 'olhos', 'f', 't', 'ok', 'dentro', 'atras')}; e['orelha'] = GUARDA['orelha']; e['pelo'] = k_pelo(np.array([v.co[:] for v in o.data.shape_keys.key_blocks['base'].data])); e['quadro'] = GUARDA.get('interior')
        pickle.dump(e, open(os.environ['JUSTINO_PROVA'] + '.pkl', 'wb')); bpy.ops.wm.save_as_mainfile(filepath=os.environ['JUSTINO_PROVA'] + '.blend', copy=True)
    remata(o, ros, k_pelo(np.array([v.co[:] for v in o.data.shape_keys.key_blocks['base'].data]))); aba_igual(o, ros)


def aba_igual(o, ros):
    """A casca do pelo usa a mesma tinta dos dois lados, mas a esquerda passa até 1,4 mm mais alta ou mais baixa que a direita: na têmpora a sombra da aba quebrava em degraus.
    Cada ponto da esquerda passa a ler a tinta do lugar que lhe corresponde na direita."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    from mathutils.geometry import barycentric_transform
    me = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); T = np.array([p.vertices[:] for p in me.polygons]); uv = np.zeros(len(T) * 6, np.float32); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 3, 2); c = P[T].mean(1); a, v = np.abs(c[:, 0] - ros.meio) * 1000, (c[:, 2] - ros.origem[1]) * 1000
    q = (uv[:, :, 0].min(1) * 4096 > 3800) & (uv[:, :, 1].max(1) * 2048 < 400) & (a > 36) & (a < 90) & (v > 26) & (v < 66) & (c[:, 1] < -.03); D, E = np.where(q & (c[:, 0] > ros.meio))[0], np.where(q & (c[:, 0] < ros.meio))[0]
    if not len(D) or not len(E): print('[feicao] AVISO: têmpora sem par'); return
    arv = BVHTree.FromPolygons([tuple(p) for p in P[T[D]].reshape(-1, 3)], [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(D))]); n = 0; mx = 0.
    for i in E:
        for k in range(3):
            p = P[T[i, k]]; u_, v_ = (ros.meio - p[0]) * 1000, (p[2] - ros.origem[1]) * 1000; w = float(suave(35, 40, v_) * suave(80, 70, u_)); h = arv.find_nearest(Vector((2 * ros.meio - p[0], p[1], p[2])), .004)
            if w <= 0 or h[0] is None: continue
            j = D[h[2]]; z = barycentric_transform(h[0], *[Vector(P[x]) for x in T[j]], *[Vector((*x, 0)) for x in uv[j]]); d = (np.array(z[:2]) - uv[i, k]) * w; s = float(np.hypot(d[0] * 4096, d[1] * 2048))
            if s < 9: uv[i, k] += d; n += 1; mx = max(mx, s)
    me.uv_layers[0].data.foreach_set('uv', uv.astype(np.float32).ravel()); me.update(); print('[feicao] tinta da têmpora esquerda acertada em', n, 'cantos de', len(E) * 3, 'até px', round(mx, 1))


JOTA = 19.       # mm que o lábio de baixo desce com 'fala' em 1
INTERIOR = 3410, 46, 330, 180       # pedaço da textura que nenhuma face usa: x, y (de baixo para cima), largura, altura


def _elipse(x, f, bw):
    """Onde cada ponto está em volta do corte da boca (x: mm para fora do meio; f: mm acima da linha dos lábios), nas coordenadas em que o corte aberto é uma elipse perfeita:
    cosseno e seno do ângulo em volta dela e distância ao corte. Um ponto da beira do lábio em cos = 1 é o canto."""
    w = np.arccosh((x + 1j * f) / bw); return np.cos(w.imag), np.sin(w.imag), np.hypot(np.maximum(x - bw, 0), f)


def _placa(X, Y, alvo, mole=.02):
    """Superfície lisa pelos pontos X (n, 2) de altura Y (placa fina), lida em alvo (m, 2)."""
    g = lambda r2: .5 * r2 * np.log(r2 + 1e-9); n = len(X); c = X.mean(0); s = 30.; A = (X - c) / s; B = (alvo - c) / s; r = ((A[:, None] - A[None]) ** 2).sum(2); M = np.zeros((n + 3, n + 3)); M[:n, :n] = g(r) + np.eye(n) * mole * 1e-2; M[:n, n:] = np.c_[np.ones(n), A]; M[n:, :n] = M[:n, n:].T; k = np.linalg.solve(M, np.r_[Y, 0, 0, 0]); o = np.zeros(len(B))
    for i in range(0, len(B), 4000): b_ = B[i:i + 4000]; o[i:i + 4000] = g(((b_[:, None] - A[None]) ** 2).sum(2)) @ k[:n] + np.c_[np.ones(len(b_)), b_] @ k[n:]
    return o


def frente_nova(u, v):
    """Quanto o nariz e os lábios avançam (mm): dorso que desce em rampa até uma ponta redonda, asas com volume e sulco atrás, e lábios à frente da linha do bigode."""
    a = np.abs(u); g = lambda c, r, mm, q=1.: mm * np.exp(-(((a - c[0]) / r[0]) ** 2 + ((v - c[1]) / r[1]) ** 2) ** q)
    dorso = b.liga(((26, .2), (17, -.2), (10, -.7), (3, -1.6), (-4, -1.8), (-11, -.4), (-18, 1.5), (-25, 3.5), (-32, 5.0), (-37, 5.0), (-41, 6.0), (-43, 7.0), (-45, 8.2), (-46.4, 8.4), (-48, 5.8), (-50, 3.1), (-52, .9), (-54.5, 0)), v) * np.exp(-(a / b.liga(((24, 14), (4, 11), (-14, 11.5), (-28, 12.5), (-38, 13.0), (-44, 11.5), (-55, 10)), v)) ** 2.4)
    asa = g((17.0, -40.6), (7.6, 7.6), 2.6, 1.3) - g((25.4, -38.6), (2.2, 7.5), 1.1)
    boca = 3.6 * np.exp(-(a / 25.) ** 2.6) * b.liga(((-58, 0), (-66, .55), (-71, 1), (-84, 1), (-90, .55), (-98, 0)), v)
    return dorso + asa + boca


def remata(o, ros, pelo):
    me = o.data; K = me.shape_keys.key_blocks; n = len(me.vertices); X = np.zeros(n * 3, np.float32); co = lambda k: (k.data.foreach_get('co', X), X.reshape(-1, 3).astype(float))[1]; B = co(K['base']); F0 = {k.name: co(k) - B for k in K if k.name != 'base'}
    loc = lambda P: ((P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000, P[:, 1] * 1000); u, v, y = loc(B); a = np.abs(u); cx, bw, lin = MF.boca_mm(ros)
    me.calc_normals_split(); luz = np.zeros(len(me.loops) * 3); me.loops.foreach_get('normal', luz)        # a luz de cada canto é guardada antes e devolvida no fim
    vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); T = vi.reshape(-1, 3); uv0 = np.zeros(len(vi) * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', uv0); novo = np.zeros(n, bool); novo[vi[uv0.reshape(-1, 2)[:, 0] > .5]] = True; ub = np.zeros(len(vi) * 2, np.float32); me.uv_layers['boca'].data.foreach_get('uv', ub); ub = ub.reshape(-1, 2)
    rosto = novo & ~pelo & (y < -40) & (a < 74) & (v < 74) & (v > -140)
    # 1. nariz e lábios para a frente
    P = B.copy(); boca_ = np.exp(-((v + 78) / 16) ** 4) * (a < 40); P[rosto, 1] -= frente_nova(u[rosto], v[rosto]) / 1000; u, v, y = loc(P)
    # 2. bigode e barbicha: a pele por baixo é uma placa lisa entre a que se vê em volta e a barba de mais embaixo; o pelo sai dela com espessura que morre na beira
    d = barba_forma(a, v); w = suave(-86, -77, v) * suave(47, 37, a) * suave(-49, -53, v) * suave(-40, -56, y) * pelo; alto = lambda d_: 3.5 * (1 - (1 - np.clip(d_ / 7., 0, 1)) ** 2) + np.minimum(d_, 0) * .9
    an = np.where(rosto & ~ros.atras & (d < -.8) & (d > -9) & (v < -47) & (v > -90) & (a < 56) & (np.abs(v - lin(u)) > 1.0) & (y < -70))[0]; an = np.random.RandomState(4).permutation(an)[:520]; X2 = np.stack([a[an], v[an]], 1); X2 = np.concatenate([X2, X2 * (-1, 1)]); Yq = np.r_[y[an], y[an]]; al = np.where(w > 0)[0]; alvo = _placa(X2, Yq, np.stack([u[al], v[al]], 1)) - alto(d[al]); P[al, 1] += (alvo - y[al]) * w[al] / 1000
    print('[feicao] bigode novo', len(al), 'pontos; andou mm', np.round(np.percentile((alvo - y[al]) * w[al], (0, 1, 50, 99, 100)), 1), 'âncoras', len(an))
    P[:, 1] += np.interp(d, (0, 1.5, 3, 6, 9, 12.5), (0, 2.2, 3.2, 2.5, 1.3, 0)) * suave(48, 26, a) * suave(-83, -89, v) * suave(-116, -106, v) * suave(-40, -56, y) * pelo / 1000        # e a borda de cima da barbicha desce em chanfro
    es = np.where(~pelo & rosto & (d > .6) & (a < 50) & (v > -84) & (v < -50))[0]        # e a pele escondida fica bem atrás
    if len(es): S = _placa(X2, Yq, np.stack([u[es], v[es]], 1)); P[es, 1] = np.maximum(P[es, 1], (S + np.minimum(.6 + d[es] * 1.2, 4)) / 1000)
    # 3. as formas da boca: a mesma conta, só da posição, para pele e pelo
    u, v, y = loc(P); a, s = np.abs(u), np.sign(u); f = v - lin(u); cos, sen, dist = _elipse(a, f, bw); qv = (ros.qz - ros.origem[1]) * 1000; by = ros.boca_y * 1000; frente = suave(by + 60, by + 28, y); quei = suave(qv - 34, qv - 4, v); jx = suave(72, 26, a); baixo, cima = np.maximum(-sen, 0), np.maximum(sen, 0); D = {}
    pele = rosto & (np.abs(f) < 4) & (a < bw * 1.2); c = np.polyfit(u[pele] ** 2, y[pele], 1)[0]
    g = np.maximum(a - bw, 0) + .4; rampa = np.where(a < bw, (f < 0) * 1., suave(g, -1.5 * g, f)); lam = np.exp(-(dist / 13.) ** 1.6); reta = np.interp(a, (0, 40), (lin(.33 * bw), lin(.33 * bw))) - lin(u)        # a linha dos lábios desce no meio: aberta, ela faria um bico no lábio de baixo
    canto_ = -.27 * JOTA * (1 - np.abs(sen)) * np.exp(-(dist / 12.) ** 1.6); dz = -JOTA * (baixo ** .84 * lam + .62 * jx * (1 - lam) * rampa) * quei + canto_ + 1.2 * cima * np.exp(-(dist / 7) ** 2) + 1.2 * reta * np.exp(-(dist / 5) ** 2) * (a < bw); dx = -7.4 * cos * np.exp(-(dist / 15.) ** 1.6)
    D['fala'] = np.stack([s * dx, c * ((a + dx) ** 2 - a ** 2) * .8 - np.minimum(dz, 0) * .20 * (1 - lam), dz], 1) * frente[:, None]
    l2 = np.exp(-(dist / 17.) ** 1.6); l3 = np.exp(-(dist / 9.) ** 2); dx = -16.5 * cos * l2; D['bico'] = np.stack([s * dx, c * ((a + dx) ** 2 - a ** 2) * .85 - 4.4 * np.exp(-(a / 20) ** 2) * np.exp(-(f / 12) ** 2), (2.6 * cima - 1.0 * baixo) * l3 + 3.0 * np.exp(-((f + 24) / 12) ** 2) * np.exp(-(a / 28) ** 2) * suave(-6, -14, f) - f * np.exp(-(f / 14) ** 4) * np.where(f < 0, .85, .45) * suave(.08, .90, cos) * l3], 1) * frente[:, None]
    # 4. sorriso com a bochecha: canto, maçã e bolsa sobem, o sulco ao lado do nariz se abre em curva; o repouso, que já leva .28 dele, fica como está
    m = lambda c_, r_, q=1.: np.exp(-(((a - c_[0]) / r_[0]) ** 2 + ((v - c_[1]) / r_[1]) ** 2) ** q); pal = suave(-5.0, -9.5, v) * suave(-38, -52, y); sulco = m((36, -50), (9, 17)); canto = m((29, -77), (13, 11)); maca = m((40, -27), (16, 12))
    E = np.stack([s * (3.0 * sulco + 2.8 * canto), -(2.4 * maca + 1.4 * sulco), 5.0 * canto + 5.0 * maca + 1.8 * sulco], 1) * (pal * (rosto | pelo & (y < -40)))[:, None]; D['sorriso'] = F0['sorriso'] * 1000 + E; P = P - .275 * E / 1000
    # a testa de antes, que passa por baixo da nova na têmpora, sobe com ela: parada, abria uma fresta ao lado da sobrancelha
    from mathutils.kdtree import KDTree
    viva = np.where(rosto & (a > 40) & (v > 0))[0]; kd = KDTree(len(viva)); [kd.insert(P[i], i) for i in viva]; kd.balance(); par = np.where(~pelo & ~rosto & (a > 40) & (a < 84) & (v > -4) & (v < 66) & (y < -25))[0]; L = [kd.find_n(P[i], 3) for i in par]
    for nm in ('testaE', 'testaD', 'franze', 'aflige'): F0[nm][par] = np.array([sum(F0[nm][j] / (q + 1e-5) for _, j, q in l) / sum(1 / (q + 1e-5) for _, j, q in l) * float(suave(.016, .004, l[0][2])) for l in L])
    print('[feicao] têmpora que sobe junto', len(par))
    for k in K:
        q = P if k.name == 'base' else P + (D[k.name] / 1000 if k.name in D else F0[k.name]); k.data.foreach_set('co', q.astype(np.float32).ravel())
    me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.update()
    # sem traço: a têmpora junto do cabelo, onde a testa que sobe deixava a casca passar à frente, e o cabelo que encosta na orelha
    from mathutils.kdtree import KDTree
    O = np.concatenate(ros.orelha if hasattr(ros, 'orelha') else GUARDA['orelha']); kd = KDTree(len(O)); [kd.insert(q, i) for i, q in enumerate(O)]; kd.balance(); k = (a > 53) & (a < 71) & (v > 12) & (v < 46) & (y < -15) & ~pelo; z = np.where((a > 56) & (v > -10) & (v < 28) & (y < 8))[0]; dk = np.array([kd.find(P[i])[2] for i in z]); k[z[(dk < .015) & (dk > 3e-5)]] = True
    # e com traço inteiro o meio do perfil, da base do nariz ao queixo: numa tira mais estreita ficava um fio claro entre ele e a pele
    meio_ = (a < 9) & (v < -43) & (v > -122) & (y < -80) & np.where(pelo, d > .4, rosto & (d < -.2)) & ~((np.abs(f) < 1.8) | (np.abs(np.abs(a) - 9) < 3.5) & (v > -52)); ub[meio_[vi] & (ub[:, 0] < .1), 0] = 0
    N = np.zeros_like(P); fn = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); [np.add.at(N, T[:, j], fn) for j in range(3)]; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15; ar = np.concatenate([T[:, :2], T[:, 1:], T[:, ::2]]); ar = np.concatenate([ar, ar[:, ::-1]]); qt = np.maximum(np.bincount(ar[:, 0], minlength=n), 1)
    media = np.stack([np.bincount(ar[:, 0], P[ar[:, 1], j], n) / qt for j in range(3)], 1); tufo_ = pelo & (a > 50) & (v > -2) & (v < 60); cava = tufo_ & (((media - P) * N).sum(1) > .00012); cava |= tufo_ & (np.bincount(ar[:, 0], cava[ar[:, 1]], n) > 1); k |= cava; print('[feicao] dobras do cabelo sem traço', int(cava.sum()), 'de', int(tufo_.sum()))
    ub[k[vi] & (ub[:, 0] < .06), 0] = .06; me.uv_layers['boca'].data.foreach_set('uv', ub.astype(np.float32).ravel()); print('[feicao] sem traço na têmpora e na orelha', int(k.sum())); interior(o, ros, pelo, luz.reshape(-1, 3))


# ------------------------------------------------------------------------------------------------ o interior da boca
def interior_tinta(px):
    """Três faixas no pedaço livre da textura: o fundo (do lábio para dentro), os dentes (de cima para baixo) e a língua."""
    x0, y0, W, H = INTERIOR; C = np.zeros((H, W, 3)); u = (np.arange(W) + .5) / W; v = (np.arange(H) + .5) / H; U, V = np.meshgrid(u, v)
    q = np.clip((V / .32 - .06) / .86, 0, 1); C[:] = np.stack([np.interp(q, (0, .18, .5, 1), t) for t in ((.30, .235, .135, .085), (.115, .075, .035, .022), (.10, .07, .038, .026))], 2)
    q = np.clip(((V - .36) / .28 - .06) / .86, 0, 1); x = (U - .5) * 2; den = np.array((.735, .675, .585)) * (np.interp(q, (0, .45, .80, 1), (.40, .62, .97, 1.)) * (1 - .62 * np.abs(x) ** 2.4))[..., None] * np.array((1, .985, .96)) ** (np.abs(x) * 2)[..., None]
    beira = np.array([0, .165, .305, .45, .59, .72, .84]); e = np.min([np.abs(np.abs(x) - z) for z in beira], 0) * 25; den = den * (1 - .20 * np.exp(-(e / .16) ** 2) * suave(.05, .4, q))[..., None]; k = (V > .345) & (V < .655); C[k] = den[k]
    q = np.clip(((V - .68) / .30 - .06) / .86, 0, 1); lin_ = np.array((.43, .195, .18)) * (np.interp(q, (0, .5, 1), (.62, .92, 1.0)) * (1 - .28 * np.abs(x) ** 2) * (1 - .14 * np.exp(-(x / .07) ** 2)))[..., None]; k = V > .67; C[k] = lin_[k]
    px[y0:y0 + H, x0:x0 + W, :3] = np.clip(C, 0, 1); px[y0:y0 + H, x0:x0 + W, 3] = 1; return px


def interior(o, ros, pelo, luz):
    """A tela que fechava a boca sai. No lugar: um fundo costurado à beira dos lábios, que os segue em todas as formas, os dentes de cima em arco, recuados, e a língua."""
    import bmesh
    me = o.data; K = me.shape_keys.key_blocks; n = len(me.vertices); X = np.zeros(n * 3, np.float32); co = lambda k: (k.data.foreach_get('co', X), X.reshape(-1, 3).astype(float))[1]; N = [k.name for k in K]; Q = {k.name: co(k) for k in K}; B = Q['base']; cx, bw, lin = MF.boca_mm(ros)
    u, v, y = (B[:, 0] - ros.meio) * 1000, (B[:, 2] - ros.origem[1]) * 1000, B[:, 1] * 1000; f = ros.f * 1000; e = ros.e * 1000; nl = len(me.loops); vi = np.zeros(nl, int); me.loops.foreach_get('vertex_index', vi); T = vi.reshape(-1, 3); a = np.zeros(nl * 2, np.float32); me.uv_layers['boca'].data.foreach_get('uv', a); a = a.reshape(-1, 3, 2)
    perto = (~pelo) & (y < ros.boca_y * 1000 + 14) & (np.abs(ros.t) < 1.004); tela = (perto & (np.abs(f) < e * 1.12))[T].all(1) & (a[..., 0].min(1) > .4); tela |= (a[..., 0].min(1) > .4) & (np.abs(f) < 2.)[T].all(1) & (np.abs(ros.t) < 1.004)[T].all(1)
    # a beira de cima e a de baixo, em ordem, de canto a canto
    ar = np.concatenate([T[:, :2], T[:, 1:], T[:, ::2]]); tt = np.tile(tela, 3); ch = np.sort(ar, 1); ch = ch[:, 0] * n + ch[:, 1]; de, fo = set(ch[tt].tolist()), set(ch[~tt].tolist()); beira = np.unique([(c // n, c % n) for c in de & fo]); L = []
    tt_ = np.linspace(-1, 1, 41); tt_ = np.sin(tt_ * np.pi / 2) * np.abs(u[beira]).max()
    for lado in (1, -1):
        q = beira[f[beira] * lado > e * .5]; q = q[np.argsort(u[q])]; ux, i = np.unique(np.round(u[q], 4), return_index=True); L.append((ux, q[i]))
    print('[feicao] interior: tela', int(tela.sum()), 'faces, beira', [len(q[0]) for q in L])
    # em repouso e no sorriso fechado os lábios se encostam: por uma fresta de décimos de milímetro os dentes apareciam num risco branco. As duas beiras vão para a
    # mesma linha, a do meio entre elas, e o mesmo passo vale em todas as formas: o que cada uma abre continua igual
    P_ = Q['base']; passo = np.zeros((n, 3)); larg_ = np.abs(u[beira]).max()
    for lado, (ux, i_) in zip((1, -1), L):
        q = np.where((~pelo) & (y < ros.boca_y * 1000 + 14) & (np.abs(ros.t) < 1.004) & (f * lado > e * .5) & (f * lado < 5))[0]; fe = np.interp(u[q], ux, f[i_]) * lado; w_ = suave(1.0, .94, np.abs(u[q]) / larg_) * np.clip((5 - f[q] * lado) / (5 - fe), 0, 1)        # os pontos de trás da beira andam com ela, cada vez menos: só ela, passava por cima deles
        for k in (1, 2): alvo = sum(np.interp(u[q], a_, P_[b_, k]) for a_, b_ in L) / 2 - (lado * 4e-5 if k == 2 else 0); passo[q, k] = (alvo - np.interp(u[q], ux, P_[i_, k])) * w_
    print('[feicao] lábios encostados: andaram até mm', round(float(np.linalg.norm(passo, axis=1).max() * 1000), 2))
    for nm in N: Q[nm] = Q[nm] + passo
    for nm in N: K[nm].data.foreach_set('co', Q[nm].astype(np.float32).ravel())
    me.vertices.foreach_set('co', Q['base'].astype(np.float32).ravel()); me.update()
    anel = {}
    for nm in N:
        c_ = [np.stack([np.interp(tt_, ux, Q[nm][i, k] * 1000) for k in range(3)], 1) for ux, i in L]; anel[nm] = np.concatenate([c_[0], c_[1][::-1]])
    a = a.reshape(-1, 2); sobra = np.repeat((a.reshape(-1, 3, 2)[..., 0].max(1) > .3) & ~tela & (pelo[T].any(1) | (np.abs(u[T]).max(1) > 30)), 3); a[sobra, 0] = .06; me.uv_layers['boca'].data.foreach_set('uv', a.ravel().astype(np.float32)); print('[feicao] cantos pretos na barba', int(sobra.sum()))
    m = len(anel['base']); x0, y0, W, H = INTERIOR; ub_ = np.zeros(nl * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', ub_); ub_ = ub_.reshape(-1, 3, 2) * (4096, 2048); z_ = ((ub_.max(1) > (x0 - 2, y0 - 2)) & (ub_.min(1) < (x0 + W + 2, y0 + H + 2))).all(1).sum(); assert not z_, 'a tinta da boca cairia em cima de %d faces' % z_
    V = {nm: [] for nm in N}; UV, FA, NO, base = [], [], [], 0; px_ = lambda s, t, a0, a1: np.stack([(x0 + 4 + np.clip(s, 0, 1) * (W - 8)) / 4096, (y0 + H * (a0 + (a1 - a0) * (.06 + .86 * np.clip(t, 0, 1)))) / 2048], -1)
    # fundo
    ne = ((.35, 1.012, 0.), (2.2, 1.0, .06), (7., 1.02, .25), (14., .92, .55), (21., .62, .85), (25., .0, 1.))
    for r, k, t in ne:
        for nm in N: c = anel[nm].mean(0); R = c + (anel[nm] - c) * (k, k, k) + (0, r, 0); R[:, 1] = R[:, 1] * (1 - .5 * t) + (c[1] + r) * .5 * t; V[nm].append(R)
        UV.append(px_(np.full(m, .5), np.full(m, t), 0, .32))
    for j in range(len(ne) - 1):
        for i in range(m): p, q = base + j * m + i, base + j * m + (i + 1) % m; FA += [(p, q, q + m), (p, q + m, p + m)]
    base += m * len(ne); by = float(np.median(anel['base'][np.abs(tt_).argsort()[:5], 1]))
    # dentes: arco de cima, parado com a cabeça
    s_, t_ = np.linspace(-1, 1, 33), np.array((0, .35, .7, .92, 1., 1.0)); S_, T_ = np.meshgrid(s_, t_); xx = 25.5 * S_; bx = lin(0) + 3.2 + 1.5 * np.abs(S_) ** 2; zz = lin(0) + 12. + (bx - lin(0) - 12.) * T_; yy = by + 7.0 + .0150 * xx ** 2 + np.array((0, 0, 0, .15, .7, 3.))[:, None]; pt = np.stack([xx + ros.meio * 1000, yy, zz + ros.origem[1] * 1000], 2).reshape(-1, 3)
    sob = np.stack([0 * S_, 0 * S_, -3.5 + 5.2 * S_ ** 2], 2).reshape(-1, 3)        # no sorriso fechado os lados ficam escondidos
    for nm in N: V[nm].append(pt + dict(bico=np.array((0, 3.5, 7.)), piteira=np.array((0, 1., 4.)), fala=np.array((0, 0, -4.8)), sorriso=sob).get(nm, 0))
    UV.append(px_((S_ + 1) / 2, T_, .36, .64).reshape(-1, 2)); w_ = len(s_); FA += [q for j in range(len(t_) - 1) for i in range(w_ - 1) for p in [base + j * w_ + i] for q in ((p, p + 1, p + w_ + 1), (p, p + w_ + 1, p + w_))]; base += w_ * len(t_)
    # língua: um lombo macio que desce com o queixo
    s_, t_ = np.linspace(-1, 1, 17), np.linspace(0, 1, 9); S_, T_ = np.meshgrid(s_, t_); an = (T_ - .15) * np.pi * .62; xx = 15.5 * S_ * (.80 + .20 * np.sin(np.clip(T_ * 1.5, 0, 1) * np.pi / 2)); zz = lin(0) - 9.0 + 6.0 * np.sin(an) * np.sqrt(np.clip(1 - .75 * S_ ** 2, 0, 1)) + .9 * np.abs(S_); yy = by + 8.8 + .013 * xx ** 2 + 9 * (1 - np.cos(an)); pt = np.stack([xx + ros.meio * 1000, yy, zz + ros.origem[1] * 1000], 2).reshape(-1, 3)
    for nm in N: V[nm].append(pt + (np.array((0, 0, -JOTA * .33)) if nm == 'fala' else np.array((0, 0, -5.)) if nm == 'piteira' else np.array((0, 4., -7.5)) if nm == 'bico' else 0))
    UV.append(px_((S_ + 1) / 2, T_, .68, .98).reshape(-1, 2)); w_ = len(s_); FA += [q for j in range(len(t_) - 1) for i in range(w_ - 1) for p in [base + j * w_ + i] for q in ((p, p + 1, p + w_ + 1), (p, p + w_ + 1, p + w_))]
    # atrás de tudo, uma parede escura: por uma fresta do fundo se via o céu
    pt = np.array([(sx * 27 + ros.meio * 1000, by + 27 + abs(sx) * 6, lin(0) + sz + ros.origem[1] * 1000) for sz in (9, -20) for sx in (-1, 0, 1)])
    for nm in N: V[nm].append(pt)
    UV.append(px_(np.full(6, .5), np.full(6, .9), 0, .32)); FA += [(base, base + 1, base + 4), (base, base + 4, base + 3), (base + 1, base + 2, base + 5), (base + 1, base + 5, base + 4)]
    V = {nm: np.concatenate(q) / 1000 for nm, q in V.items()}; UV = np.concatenate(UV); FA = np.array(FA)
    ab = V['fala']; nf = np.cross(ab[FA[:, 1]] - ab[FA[:, 0]], ab[FA[:, 2]] - ab[FA[:, 0]]); ct = ab[FA].mean(1); fd = FA.max(1) < m * len(ne); fr_ = anel['fala'].mean(0) / 1000 + (0, .004, 0)
    ld = np.zeros(len(FA), bool); ld[-(4 + 2 * 8 * 16):-4] = True; pd = np.arange(len(FA)) >= len(FA) - 4
    for q, olha in ((fd, fr_ - ct), (~fd & ~ld & ~pd, np.array([(0, -1., 0)])), (ld, np.array([(0, -1., .6)])), (pd, np.array([(0, -1., 0)]))): FA[q] = FA[q][:, ::-1] if ((nf * olha).sum(1)[q]).sum() < 0 else FA[q]        # cada superfície inteira virada para quem olha
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); marca = bm.faces.layers.int.new('ordem'); [f_.__setitem__(marca, i + 1) for i, f_ in enumerate(bm.faces)]; ul, ur, uc = (bm.loops.layers.uv[k] for k in (me.uv_layers[0].name, 'rosto', 'boca')); sh = {nm: bm.verts.layers.shape[nm] for nm in N}; dl = bm.verts.layers.deform.active; gh = o.vertex_groups['Head'].index; mat = bm.faces[int(np.where(tela)[0][0])].material_index
    novos = []
    for i in range(len(V['base'])):
        q = bm.verts.new(tuple(V['base'][i])); q[dl][gh] = 1.; novos.append(q)
        for nm in N: q[sh[nm]] = tuple(V[nm][i])
    for t in FA:
        try: f_ = bm.faces.new([novos[i] for i in t])
        except ValueError: continue
        f_.smooth = True; f_.material_index = mat
        for l, i in zip(f_.loops, t): l[ul].uv = UV[i]; l[ur].uv = (0, 50); l[uc].uv = (.06, 0)
    bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.where(tela)[0]], context='FACES'); bm.to_mesh(me); bm.free(); me.update()
    od = np.zeros(len(me.polygons), np.int32); me.attributes['ordem'].data.foreach_get('value', od); me.attributes.remove(me.attributes['ordem']); L_ = np.zeros((len(od), 3, 3)); k = od > 0; L_[k] = luz.reshape(-1, 3, 3)[od[k] - 1]; L_[~k] = np.array((0, -.93, .36)); me.normals_split_custom_set([tuple(q) for q in L_.reshape(-1, 3)]); print('[feicao] interior da boca', len(FA), 'faces novas; saíram', int((~np.isin(np.arange(1, len(tela) + 1), od)).sum()))
