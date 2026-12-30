"""Cosme: menino de uns 8 anos, leve e espontâneo. Medidas de Art/Meshy/moradores/cosme.png (0,932 mm por pixel; meio dos olhos em 449,5, 182):
olhos a 69 mm um do outro, 30 x 26; íris 20 x 22; sobrancelha de 19 a 54 mm, 7 de grossura, alto a 34; narinas em -25, base em -29, meia largura 5,6;
linha da boca em -45, cantos em -39 e a 24 do meio; queixo em -78; meia largura do rosto 61 em -26, 54 em -45, 47 em -54, 35 em -63, 14 em -75.
O lábio fica na mesma profundidade de antes (y -104): por ali passa o palito do pirulito (reparos/cosme.py, BOCA)."""
import numpy as np
from feicoes import base as b
from mor_face import suave, boca_mm

OLHOS = dict(o=((298, 526), (512, 526)), hw=51, hh=36, r=39, iris=(.42, .277, .132), area=(80, 66), cil=(.33, .10), forma=(.03, .52, .62, 1.10, .05), risco=.6, cor_cilio=(.095, .028, .015), boca=(329.5, 480.5, (645.9, 658.7, 666.0, 668.3, 666.0, 658.7, 645.9)),
             cilio=dict(gr=((0, .3), (.12, 1.3), (.35, 3.3), (.6, 4.3), (.84, 4.4), (.93, 3.1), (1, 1.1)), asa=(-.25, -3.2), baixo=((0, 0), (.66, 0), (.86, .95), (.95, .85), (1, .3))))
FORMA = dict(labio=(2.8, 3.6, .75, 1.2), passo=2.0)
TRACO = dict(sem=('nariz', 'sobrancelha'), nariz=(-26., 6.2), boca=((.92, .70, .66), (.96, .74, .70), .50, .05), rubor=None)
# o meio do rosto visto de lado, sem nariz nem lábios: testa redonda, raiz do nariz funda, a boca saliente de criança, queixo pequeno
PERFIL = ((40, -97.0), (30, -98.6), (20, -98.9), (10, -97.6), (2, -96.2), (-8, -97.2), (-18, -99.4), (-28, -101.4), (-37, -102.6), (-46, -102.4), (-55, -100.6), (-63, -98.9), (-69, -96.2), (-74, -91.2), (-78, -82.5))
# a linha de baixo do rosto na arte, vista de frente: (u, v). Atrás dela o papo sobe, para o queixo ter beirada e o traço fechar por baixo
BEIRA = ((0, -80), (8, -79), (15, -76.2), (24, -72.4), (35, -66), (47, -57.5), (54, -51), (62, -51))
LADO = ((-125, 1.), (-100, 1.), (-84, 1.03), (-74, 1.035), (-65, 1.06), (-57, 1.065), (-48, 1.012), (-38, .985), (-20, 1.), (20, 1.))


PALPEBRA = np.array([.736, .507, .376])        # a cor da pele em volta do olho, com um nada de rosado
SOBR = ((19, 28.4), (26, 31.6), (35, 33.4), (45, 30.6), (55, 23.8))


def molda(o, ro, px, ros):
    b.contorno(o, ros, lado=LADO); import bmesh
    # a garganta tinha dois pontos entre o papo e o meio do pescoço: sem mais malha não há curva (_garganta)
    bm = bmesh.new(); bm.from_mesh(o.data); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; k = lambda c: abs(c.x - ros.meio) < .040 and -.075 < c.y < -.018 and -.112 < c.z - oz < -.058
    for _ in range(2): bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.calc_length() > .006 and all(k(v.co) for v in e.verts)], cuts=1); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    ros.corpo = o; print('[feicao] garganta: pontos', len(o.data.vertices), '->', len(bm.verts)); bm.to_mesh(o.data); bm.free(); o.data.update()


def relevo(M, H, ros):
    H = b.ovo(M, H, ros, 10); v = M.v[:, 0]; meio = H[:, M.w // 2 - 1:M.w // 2 + 1].mean(1); d = np.where((v < 44) & (v > -80), b.liga(PERFIL, v) - meio, 0) * suave(-81, -76, v) * suave(50, 34, v)
    print('[feicao] perfil: anda de', d.min().round(1), 'a', d.max().round(1)); H = H + d[:, None] * np.exp(-(np.abs(M.u) / 33) ** 2.2)
    H = H + b.nariz(M, ((14, 0), (5, 1.0), (-4, 3.4), (-11, 7.0), (-17, 10.6), (-21, 11.8), (-25, 9.8), (-28.5, 3.4), (-34, 0)), ((14, 8), (-8, 5.8), (-20, 7.0), (-26, 7.0), (-34, 7)), asas=(5.2, -23.6, 3.0, 2.9, 1.7), narinas=(2.9, -27.4, 1.6, 1.0, .6))
    H = H + b.olhos(M, ros, cova=1.6, globo=2.0, palpebra=.6, canto=.8, osso=.8) + b.labios(M, ros, 2.8, 3.6, .75, 1.2)
    return H + b.morro(M, (39, -25), (18, 15), 1.6) + b.morro(M, (0, -67), (12, 8), 1.0, dois=False)


def pinta(T, ros, g):
    _olho_de_antes(ros)
    # o corado, sem a beira de baixo e de dentro: no "o" a pele ao lado do canto da boca estica para o meio e levava uma cunha rosada junto
    for lado in (1, -1): s = T.janela(*sorted((lado * 8, lado * 84)), -50, -4); u, v = T.M.u[s] * lado, T.M.v[s]; T.tinge(s, .56 * np.exp(-1.4 * (((u - 42.5) / 15.5) ** 2 + ((v + 26.2) / 8.2) ** 2)) * suave(9.5, 17.5, np.hypot((u - 26) * .8, v + 41)), (1.0, .82, .78))
    # nariz-botão: corado, o brilho na ponta, a sombra embaixo, duas narinas curtas e a curva das asas
    T.mancha((0, -21.5), (10.5, 8), (.96, .76, .70), .62, dois=False)
    T.mancha((0, -27.8), (5.4, 1.7), (.78, .57, .51), .70, dois=False)
    T.risco(((2.1, -26.3), (3.2, -25.7), (4.3, -25.3)), (.4, 1.05, .3), (.36, .19, .15), .85, .38)
    T.risco(((5.6, -26.4), (7.0, -24.0), (6.3, -20.8)), (.15, .6, .10), (.74, .51, .45), .62, .7)
    T.mancha((.3, -18.2), (2.2, 2.1), (1.0, .905, .82), .92, False, False); T.mancha((0, -8), (1.8, 8), (1.05, 1.05, 1.04), .4, dois=False)
    b.sobrancelha(T, SOBR, ((0, 4.8), (.12, 6.2), (.45, 6.8), (.75, 4.6), (1, .5)), (.29, .165, .078), forca=1.68, fios=.22)
    # o sorriso da arte: traço que engrossa no meio e termina em gancho macio nos cantos
    cx, bw, lin = boca_mm(ros); L = lambda u: float(lin(u))
    T.risco([(u, L(u)) for u in np.linspace(-bw, bw, 13)], (.5, .8, .95, .8, .5), (.42, .22, .19), .75, .3, dois=False)
    T.risco(((bw - 2.5, L(bw - 2.5)), (bw - .4, L(bw - .4)), (bw + 1.0, L(bw) + .6)), (.5, .95, .9), (.42, .22, .19), .85, .35)
    # a covinha marcada da arte: um traço curto e gordo que atravessa a ponta do sorriso, com a sombra macia em volta
    T.risco(((bw - .7, L(bw) + 2.3), (bw + .7, L(bw) + 1.5), (bw + 2.0, L(bw) - .2)), (.25, 1.5, .3), (.40, .20, .17), .84, .42); T.mancha((bw + 1.5, L(bw) + .8), (2.5, 2.7), (.74, .53, .48), .58)
    T.mancha((0, -53.6), (6.5, 1.3), (.80, .62, .58), .45, dois=False)
    T.mancha((24, 16), (8, 5), (.93, .78, .74), .55); ros.tela = T.C.copy(), T.M


def _testa(px, texels, ros):
    """Na testa e nas têmporas ficavam restos da pintura da Meshy (a sobrancelha antiga, uma cunha clara entre as mechas): a pele de agora cobre as duas malhas."""
    C, M = ros.tela; W = px.shape[1] // 2; oz = ros.olhos[0][1]; u, v = M.u, M.v; w = np.maximum(suave(8, 16, v), suave(48, 54, np.abs(u)) * suave(-14, -4, v))[..., None]; h = min(px.shape[0], M.h); q = px[:h, W:W + M.w, :3]; px[:h, W:W + M.w, :3] = q * (1 - w[:h]) + C[:h] * w[:h]
    k = texels(ros.meio, oz + .046, .050, .030, .1); r, c = k[:, 0].astype(int), k[:, 1].astype(int); U, V = k[:, 2] * 1000, k[:, 3] * 1000 + 46; cor = px[r, c, :3]; ref = M.le(C, np.zeros(1), np.array([20.]))[0]; tom = lambda a: a / (a.sum(-1, keepdims=True) + 1e-6)
    e = suave(.075, .05, np.abs(tom(cor) - tom(ref)).sum(1)) * suave(.90, .96, cor.sum(1) / ref.sum()) * (c < W) * suave(4, 12, V); alvo = M.le(C, np.clip(U, -60, 60), np.clip(V, -90, 56)); px[r, c, :3] = cor * (1 - e[:, None]) + alvo * e[:, None]; print('[feicao] testa:', int((e > .5).sum()), 'texels da malha antiga')
    return px


def _pintinhas(px, ros):
    """Depois dos olhos: a pele refeita em volta deles comia a metade de cima delas."""
    from mor_face_pinta import Tela
    M = ros.tela[1]; W = px.shape[1] // 2; h = min(px.shape[0], M.h); T = Tela(px[:h, W:W + M.w, :3].copy(), M)
    for c, r in (((47.6, -17.4), 1.45), ((51.8, -14.0), 1.1)): T.risco(((c[0] - .2, c[1]), c, (c[0] + .2, c[1])), (r * 2, r * 2, r * 2), (.085, .035, .025), 1., .25, False, False)
    px[:h, W:W + M.w, :3] = T.C; return px


def _orelha(px, ros, raio=1.7, forca=.72):
    """Dentro da orelha a pintura da Meshy tinha anéis de risco, como veio de madeira: ficam só a sombra da concha e a beira."""
    me = ros.corpo.data; H, W = px.shape[:2]; oz = ros.olhos[0][1]; n = len(me.loops); vi = np.zeros(n, int); me.loops.foreach_get('vertex_index', vi); uv = np.zeros(n * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 3, 2) * (W, H) - .5
    P = np.array([v.co[:] for v in me.vertices]); L = np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000], 1)[vi].reshape(-1, 3, 3); m = L.mean(1); k = (np.abs(m[:, 0]) > 58) & (np.abs(m[:, 0]) < 100) & (m[:, 1] > -52) & (m[:, 1] < 14) & (m[:, 2] > -45) & (m[:, 2] < 40) & (uv[..., 0].max(1) < W / 2)
    onde = np.zeros((H, W), bool)
    for t in np.where(k)[0]:
        a, b_, c = uv[t]; lo = np.maximum(np.floor(uv[t].min(0)).astype(int), 0); hi = np.minimum(np.ceil(uv[t].max(0)).astype(int) + 1, (W, H)); X, Y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1])); d = (b_[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b_[1] - a[1])
        if abs(d) < 1e-9: continue
        w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w2 = ((b_[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b_[1] - a[1])) / d; onde[lo[1]:hi[1], lo[0]:hi[0]] |= (w1 > -.02) & (w2 > -.02) & (w1 + w2 < 1.02)
    c = px[..., :3]; tudo = onde; onde = tudo & (c[..., 0] > .36) & (c[..., 2] / (c[..., 0] + 1e-6) > .40) & (c[..., 1] / (c[..., 0] + 1e-6) < .80)
    if not onde.any(): return px
    area = lambda q: np.linalg.norm(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]), axis=-1) if q.shape[2] == 3 else np.abs(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])); mm = np.sqrt(np.median(area(uv[k]) / (area(L[k]) + 1e-9)))
    r, q = np.where(onde); s = slice(max(r.min() - 40, 0), r.max() + 40), slice(max(q.min() - 40, 0), min(q.max() + 40, W // 2))
    from mor_face import borra
    onde[s] |= tudo[s] & (borra(onde[s] * 1., 1.3 * mm) > .62 * borra(tudo[s] * 1., 1.3 * mm)); w = onde[s] * 1.; j = c[s] * w[..., None]
    g = borra(j, raio * mm) / np.maximum(borra(w, raio * mm), 1e-3)[..., None]; f = (suave(.35, .8, borra(w, .8 * mm)) * w * forca)[..., None]; px[s[0], s[1], :3] = c[s] * (1 - f) + g * f; print('[feicao] orelhas:', int(onde.sum()), 'texels alisados,', round(float(mm), 1), 'por mm'); return px


def _olho_de_antes(ros):
    """Os globos da malha da Meshy são maiores que os olhos de agora: mor_face.poe tira o que sobra deles pela medida ros.hw x ros.hh. Aqui ela vale o
    tamanho antigo até a hora de pintar os olhos, quando volta ao que é. Junto: a dobra da pálpebra em traço fino e a pálpebra fechada na cor da pele."""
    hw, hh, pinta_, olho_ = ros.hw, ros.hh, ros.pinta, ros.olho; ros.hw, ros.hh = 66 * .000325, 47 * .000325

    def olho(cor, t, y, dx, dz, f):
        # em volta do olho a pele passa aos poucos ao tom da pálpebra: a que desce não aparece como um disco. No canto de dentro, a sombra que a pálpebra móvel leva ali
        perto = suave(1., .76, np.hypot(dx / (OLHOS['area'][0] * .000325), dz / (OLHOS['area'][1] * .000325))) ; baixo = suave(.15, -.45, y)[:, None]; alvo = PALPEBRA * (.985 * (1 - baixo) + np.array([1.01, 1.055, 1.06]) * baixo); cor = cor * (1 - perto[:, None]) + alvo * perto[:, None]
        lagrima = .085 * np.exp(-((t - 1.10) / .13) ** 2 - ((y - .02) / .34) ** 2); cor = cor * (1 - lagrima[:, None] * np.array([.8, 1, 1])); cu = ros.cima(t); larga = suave(.16, .03, np.abs(y - cu * .92 - .50)) * suave(1., .55, np.abs(t)); cor = cor / (1 - .30 * larga)[:, None]        # desfaz a dobra larga de mor_rosto_vivo
        alto = ros.cima(t * .92) * .98 + .47; fina = suave(.075, .0, np.abs(y - alto)) * suave(1.0, .5, np.abs(t + .06)); cor = cor * (1 - fina[:, None] * np.array([.24, .36, .38])); sai = olho_(cor, t, y, dx, dz, f); canto = (suave(.90, 1.0, np.abs(t)) * suave(.10, .0, y - ros.baixo(t)) * np.where(t > 0, 1, suave(1.08, 1.16, np.abs(t))))[:, None]; return sai * (1 - canto) + cor * canto        # o que passa do canto não seria coberto na piscada

    def pinta(px, texels): ros.hw, ros.hh = hw, hh; px = _orelha(_testa(px, texels, ros), ros); px = _pintinhas(pinta_(px, texels), ros); print('[feicao] pálpebra: medida', (ros.tom / (.95, .90, .89)).round(3), 'usada', PALPEBRA); ros.tom = PALPEBRA.copy(); return px
    ros.pinta, ros.olho = pinta, olho


def formas(o, ros, cab):
    ex, hw, hh = abs(ros.olhos[1][0] - ros.meio) * 1000, ros.hw * 1000, ros.hh * 1000; bw, bz = ros.bw * 1000, (ros.bz - ros.origem[1]) * 1000
    def olho(u, v): a = np.abs(u); t = np.clip((ex - a) / hw, -1.5, 1.5); return a, t, np.exp(-(np.hypot((a - ex) / (hw * 1.35), v / (hh * 1.7))) ** 4)
    def canto(u, v, p=2.2): a = np.abs(u) / bw; return np.where(a < 1.15, np.minimum(a, 1.15) ** p / 1.15 ** p, np.exp(-((a - 1.15) * bw / 9) ** 2)) * np.exp(-((v - bz - 4) / 10) ** 2)        # cresce até passar do canto: a linha dobra inteira, sem ganchinho
    # quem inclina e abre o olho é a pálpebra do jogo; aqui só anda a sobrancelha, inteira
    for nome, lado in (('testaE', -1), ('testaD', 1)): _sobe(o, ros, nome, ((0, 7.0), (.5, 7.2), (1, 6.0)), lado=lado, acima=19)
    _sobe(o, ros, 'aflige', ((0, 8.2), (.5, .6), (1, -4.0)), junta=2.0, acima=16)
    _sobe(o, ros, 'franze', ((0, -10.0), (.25, -9.2), (.5, -6.6), (.75, -2.6), (1, .2)), junta=4.0, acima=10.5, reta=True)        # a ponta de dentro pousa na pálpebra e o arco se desfaz numa reta que sobe para fora
    perto = lambda v, l: np.exp(-((v - bz) / l) ** 2)
    def aperta(k, larg): return lambda u: -np.sign(u) * bw * k * np.where(np.abs(u) < bw, np.abs(u) / bw, np.exp(-(np.clip(np.abs(u) - bw, 0, None) / larg) ** 2))
    # bravo: a boca se aperta num biquinho, o meio sobe e os cantos descem
    x = aperta(.24, 20); b.forma(o, ros, 'franze', lambda u, v, y: (x(u) * perto(v, 14), 1.6 * np.exp(-(u / 11) ** 2) * perto(v, 9) - 5.2 * canto(u, v, 3.4), -1.6 * np.exp(-(u / 12) ** 2) * perto(v, 9)), True)
    # o repouso leva um quarto da forma "triste": o que falta para a boca triste entra em "aflige", que só a tristeza, a preocupação e o medo usam. Assim o sorriso de repouso fica alto
    b.forma(o, ros, 'aflige', lambda u, v, y: (0, -2.8 * canto(u, v, 3.4), 0), True)
    b.forma(o, ros, 'bico', _bico(o, ros)); b.forma(o, ros, 'fala', _abre_mais(o, ros, FALA), True)


FALA = .45        # quanto a boca dele abre a mais que a dos outros


def _bico(o, ros, W=.70, F=.50, L=5.3, ALTO=2.9, BAIXO=-7.7, CANTO=-3.0):
    """O "o" e o "u". A forma é resolvida ao contrário: na pose do "o" (bico W, fala F e o triste do repouso) a beira dos lábios tem de cair num ovo de meia largura L, do ALTO ao
    BAIXO e com os cantos em CANTO (mm a partir da linha da boca); o que falta para lá, dividido por W, é a forma. Os 5 mm de pele ao lado de cada canto, onde está a covinha
    pintada, recolhem-se num ponto. O fundo da boca (altura .5 entre os lábios) sobe para trás do lábio de cima: ali o shader pinta a sombra dos dentes, e a troca de cor
    riscava o "o" ao meio."""
    K = o.data.shape_keys.key_blocks; me = o.data; ler = lambda k: np.array([q.co[:] for q in K[k].data]) * 1000; P = ler('base'); T = getattr(ros, 'triste_o', .42) * (ler('triste') - P); A = F * getattr(ros, 'fala_o', 1 + FALA) * (ler('fala') - P); S = T + A; c0 = ros.canto * 1000
    f, e, bw, bz = ros.f * 1000, ros.e * 1000, ros.bw * 1000, ros.bz * 1000; U = P[:, 0] - ros.bx * 1000; au = np.abs(U); a = np.clip(au / bw, 0, 1); fundo = ros.atras | ros.funda; dentro = (ros.dentro > .51) & ros.ok & ~fundo; boca_y = ros.boca_y * 1000
    beira = (np.abs(ros.dentro - .5) < .01) & ros.ok & ~fundo & (au < bw * 1.01); reg = np.linspace(0, 1, 26)
    def curva(m, x): i = np.where(m)[0]; i = i[np.argsort(a[i])]; return np.interp(reg, a[i], x[i])
    par = {}
    for lado in (1, -1):
        m = beira & (f * lado > 0); t = reg * np.pi / 2; alvo_z = CANTO + ((ALTO if lado > 0 else BAIXO) - CANTO) * np.cos(t); par[lado] = [(L * np.sin(t) - curva(m, au + S[:, 0] * np.sign(U))) / W, (alvo_z - curva(m, P[:, 2] - bz + S[:, 2])) / W, alvo_z]
    dx = .5 * (par[1][0] + par[-1][0]); fim = .5 * (par[1][1][-1] + par[-1][1][-1])
    for lado in (1, -1): par[lado][1] = par[lado][1] + (fim - par[lado][1][-1]) * reg ** 8        # os dois lados chegam ao mesmo canto
    faixa = np.arange(0, 58, 3.); sai = (np.abs(f) < 4) & (au < 60) & ~fundo & (P[:, 1] < boca_y + 50); prof_ = np.maximum.accumulate([np.percentile(P[sai & (np.abs(au - c) < 3), 1], 30) for c in faixa]); vista = lambda x: np.interp(x, faixa, prof_)        # a boca vista de cima: quem anda para o meio avança junto

    def anda(u, v, y):
        g = au - bw; cima = f >= 0; q = np.where(g > 0, 1, a); ponta = np.where(g < 5, dx[-1] - np.clip(g, 0, 5) * .95 / W, (dx[-1] - 4.75 / W) * b.liga(((5, 1), (8, .72), (11, .37), (14, .11), (16.5, 0)), g)); x = np.where(g < 0, np.interp(a, reg, dx), ponta)
        z = np.where(cima, np.interp(q, reg, par[1][1]), np.interp(q, reg, par[-1][1])); som = np.where(f > 0, 7.5 - 3.6 * suave(3.5, 8, g), 14); alt = np.exp(-(np.clip(np.abs(f) - 3.6 * suave(8.5, 5, g), 0, None) / som) ** 2) * suave(-22, -34, v)
        dz = z * np.where(cima, np.exp(-(f / 9) ** 2), np.exp(-(f / 11) ** 2)) * np.exp(-(np.clip(g - 6, 0, None) / 8) ** 2) * suave(-22, -34, v); junto = suave(-3.2, -.6, g) * suave(8, 5, g) * np.exp(-(f / 7) ** 4); dz = dz - 1.25 * f * junto
        vai = (vista(np.clip(au + W * x, 0, 57)) - vista(np.clip(au, 0, 57))) / W * alt * (au < 56); dy = vai - 3.6 * np.exp(-((au + W * x * alt) / 13) ** 2) * np.exp(-((v - (bz - ros.origem[1] * 1000)) / 12) ** 2) + 2.6 * suave(.2, 1.6, g) * suave(5, 3.6, g) * np.exp(-(f / 6) ** 4); ddx = x * alt
        # dentro: cada fileira entre a beira e o fundo, medida no lugar em que tem de estar
        k = dentro | ros.atras; r = np.where(ros.atras, 1., np.clip((.88 - np.abs(f) / e) / .88, 0, 1)); zc, zb = np.interp(a, reg, par[1][2]), np.interp(a, reg, par[-1][2]); meio = zc + .45 * (zc - zb); al = np.where(cima, zc, zb); al = al + (meio - al) * r; dz = np.where(k, (al - (P[:, 2] - bz + S[:, 2])) / W, dz); dy = np.where(k, dy + 5 * r * np.sqrt(1 - a * a), dy)
        ddx = np.where(ros.funda, 0, ddx); dz = np.where(ros.funda, 0, dz); return np.sign(U) * ddx, dz, dy
    return anda


def termina(o, ros, cab):
    me = o.data; antes = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); me.calc_normals_split(); n = np.zeros(len(me.loops) * 3, np.float32); me.loops.foreach_get('normal', n)        # as normais próprias são guardadas em relação à malha: mudando a malha, giram junto
    n = n.reshape(-1, 3).astype(float); _beira(o, ros); n = _emenda(o, ros, n); _beira(o, ros, 1.2); b.alisa(o, ros, lambda u, v, y, *_: suave(27, 33, np.abs(u)) * suave(56, 48, np.abs(u)) * suave(-70, -61, v) * suave(-34, -44, v) * suave(-54, -66, y), 40, .5, .95); _garganta(o, ros); n = _luz_do_queixo(o, ros, n); me.normals_split_custom_set(n.tolist()); me.update(); _mechas(o, ros); _traco(o, ros); _manchas(o, ros); _longe(o, ros, antes)


def _longe(o, ros, antes):
    """As malhas de longe saem antes desta etapa: recebem aqui o mesmo queixo, a mesma garganta e as mesmas mechas, ou o rosto mudaria de forma na troca de distância."""
    import bpy
    from mathutils.kdtree import KDTree
    D = np.array([v.co[:] for v in o.data.shape_keys.key_blocks['base'].data]) - antes; onde = np.where(np.abs(antes[:, 2] - ros.origem[1] + .03) < .11)[0]; kd = KDTree(len(onde)); [kd.insert(antes[i], int(i)) for i in onde]; kd.balance()
    for nm in ('cosme_lod1', 'cosme_lod2'):
        l = bpy.data.objects.get(nm)
        if l is None: continue
        P = np.array([v.co[:] for v in l.data.vertices]); d = np.zeros_like(P)
        for i in np.where(np.abs(P[:, 2] - ros.origem[1] + .03) < .10)[0]: q = kd.find_n(P[i], 4); w = np.array([1 / (x[2] + 2e-4) for x in q]); d[i] = (D[[x[1] for x in q]] * w[:, None]).sum(0) / w.sum() * suave(.012, .005, q[0][2])
        l.data.vertices.foreach_set('co', (P + d).astype(np.float32).ravel()); l.data.update(); print('[feicao]', nm, 'acompanha:', int((np.linalg.norm(d, axis=1) > 2e-4).sum()), 'pontos, até', round(float(np.linalg.norm(d, axis=1).max() * 1000), 1), 'mm')


def _sobe(o, ros, nome, anda, junta=0., lado=0, acima=12., reta=False):
    """A sobrancelha anda pela linha pintada dela (SOBR), com a grossura inteira: anda = ((fração de dentro para fora, mm para cima), ...). Só mexe na pele acima de "acima"
    (19: acima do olho arregalado), e o olho pintado nunca é arrastado. reta: a pele entre o olho e a sobrancelha encolhe por igual (para descer muito sem dobrar)."""
    x = np.array(SOBR, float); d0, d1 = x[0, 0], x[-1, 0]
    def f(u, v, y):
        a = np.abs(u); q = np.clip((a - d0) / (d1 - d0), 0, 1); e = v - b.liga(SOBR, a); sobe = suave(acima, np.minimum(acima + 7, b.liga(SOBR, a) - 3), v); s = np.clip((v - acima) / (b.liga(SOBR, a) - 3.2 - acima), 0, 1); w = np.where(e < 0, .75 * s + .25 * s * s * (3 - 2 * s) if reta else sobe, np.exp(-(np.clip(e - 3, 0, None) / 9) ** 2)) * suave(d1 + 16, d1 + 2, a) * (.45 + .55 * suave(0, d0, a))
        if lado: w = w * suave(-3, 5, u * lado)
        return -np.sign(u) * junta * (1 - q) * w * suave(1, 7, a), b.liga(anda, q) * w, 0
    b.forma(o, ros, nome, f)


def _abre_mais(o, ros, k):
    """Uma parte k da própria forma "fala"."""
    me = o.data; K = me.shape_keys.key_blocks; P, Q = (np.array([v.co[:] for v in K[q].data]) for q in ('base', 'fala')); d = (Q - P) * 1000 * k; return lambda u, v, y: (d[:, 0], d[:, 2], d[:, 1])


def _pele(o, ros):
    """Pontos que só têm pele em volta (a cor sai da pintura) e a normal da malha em cada um, com os pontos dobrados andando juntos."""
    import bpy
    me, vi, uv, a, P, L = _leitura(o, ros); im = [i for i in bpy.data.images if i.name.startswith('cosme_cor')][0]; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); F = vi.reshape(-1, 3)
    cf = np.median(px[np.clip((uv[:, 1] * H).astype(int), 0, H - 1), np.clip((uv[:, 0] * W).astype(int), 0, W - 1), :3].reshape(-1, 3, 3), 1); nova = uv[:, 0].reshape(-1, 3).min(1) > .5; nova &= uv[:, 1].reshape(-1, 3).min(1) > .17
    pele = nova | ((cf[:, 0] > .45) & (cf[:, 2] / cf[:, 0] > .38) & (cf[:, 1] / cf[:, 0] < .82) & (cf[:, 1] / cf[:, 0] > .52)); _, g = np.unique(np.round(P, 5), axis=0, return_inverse=True); g = g.ravel(); m = g.max() + 1
    sim, nao = np.zeros(m, bool), np.zeros(m, bool); sim[g[F[pele]]] = 1; nao[g[F[~pele]]] = 1; f = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); N = np.zeros((m, 3))
    for i in range(3): np.add.at(N, g[F[:, i]], f)
    N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15; e = np.concatenate([g[F[pele]][:, [0, 1]], g[F[pele]][:, [1, 2]], g[F[pele]][:, [2, 0]]]); e = np.unique(np.sort(e, 1), axis=0); e = e[e[:, 0] != e[:, 1]]; ct = np.maximum(np.bincount(e.ravel(), minlength=m), 1)
    def media(X, voltas):        # por ponto da malha, andando só pela pele
        Y = np.zeros((m,) + X.shape[1:]); Y[g] = X
        for _ in range(voltas): Z = np.zeros_like(Y); np.add.at(Z, e[:, 0], Y[e[:, 1]]); np.add.at(Z, e[:, 1], Y[e[:, 0]]); k = np.bincount(e.ravel(), minlength=m) > 0; Y[k] = .5 * Y[k] + .5 * (Z[k].T / ct[k]).T
        return Y[g]
    return me, vi, P, L, (sim & ~nao)[g], sim[g], N[g], media


def _beira(o, ros, macio=2.0):
    """O papo descia sem beirada do queixo ao pescoço: de frente o queixo não tinha contorno. Aqui o que passa abaixo da linha do rosto da arte sobe para trás dela."""
    me, vi, P, L, pele, algum, N, media = _pele(o, ros); u, v, y = L.T; S = b.liga(BEIRA, np.abs(u)) + 3.5 * suave(-82, -50, y); e = S - v
    d = np.minimum(macio * np.log1p(np.exp(np.clip(e / macio, -30, 30))) * suave(-9, -3, e), 10.5 * suave(-118, -84, v)) * suave(14, -14, y + .8 * np.clip(np.abs(u) - 40, 0, None)) * suave(-116, -104, v) * suave(-26, -38, v) * suave(62, 52, np.abs(u)) * np.where(v < -84, pele * suave(37, 31, np.abs(u)), algum); D = np.stack([0 * d, 0 * d, d / 1000], 1)
    for k in me.shape_keys.key_blocks: x = np.zeros(len(P) * 3, np.float32); k.data.foreach_get('co', x); k.data.foreach_set('co', (x.reshape(-1, 3) + D).astype(np.float32).ravel())
    me.vertices.foreach_set('co', (P + D).astype(np.float32).ravel()); me.update(); print('[feicao] beira do queixo:', int((d > .1).sum()), 'pontos sobem até', round(float(d.max()), 1), 'mm')


def _garganta(o, ros, cheio=5.0, raio=10.):
    """De perfil o papo encontrava o pescoço num ângulo reto: a quina se enche numa curva."""
    me, vi, P, L, pele, algum, N, media = _pele(o, ros); u, v, y = L.T; a = np.abs(u); yc = b.liga(((0, -47), (12, -45.5), (24, -38), (36, -25)), a); vc = b.liga(((0, -76), (12, -74), (24, -69), (36, -62)), a)
    d = cheio * np.exp(-((y - yc) ** 2 + (v - vc) ** 2) / raio ** 2) * suave(40, 24, a) * suave(-72, -60, y) * algum; sobe = 1.4 * np.exp(-((y + 70) / 9) ** 2) * suave(-60, -67, v) * suave(42, 28, a) * (v > -90) * algum; D = np.stack([0 * d, -.72 * d, sobe - .69 * d], 1) / 1000
    for k in me.shape_keys.key_blocks: x = np.zeros(len(P) * 3, np.float32); k.data.foreach_get('co', x); k.data.foreach_set('co', (x.reshape(-1, 3) + D).astype(np.float32).ravel())
    me.vertices.foreach_set('co', (P + D).astype(np.float32).ravel()); me.update(); b.alisa(o, ros, lambda u, v, y, *_: np.exp(-(((y - b.liga(((0, -47), (12, -45.5), (24, -38), (36, -25)), np.abs(u))) ** 2 + (v - b.liga(((0, -76), (12, -74), (24, -69), (36, -62)), np.abs(u))) ** 2) / 11.5 ** 2) ** 2) * suave(40, 26, np.abs(u)) * suave(-68, -58, y) * algum, 22, .5, 0); print('[feicao] garganta:', int((d > .3).sum()), 'pontos, até', round(float(d.max()), 1), 'mm')


def _mechas(o, ros, voltas=90):
    """A mecha da têmpora foi cortada quando a face nova entrou e a beira ficou em dentes de serra: a beira solta vira uma curva lisa."""
    import bpy
    me, vi, uv, a, P, L = _leitura(o, ros); _, g = np.unique(np.round(P, 5), axis=0, return_inverse=True); g = g.ravel(); m = g.max() + 1; F = g[vi.reshape(-1, 3)]; velha = uv[:, 0].reshape(-1, 3).max(1) < .5
    im = [i for i in bpy.data.images if i.name.startswith('cosme_cor')][0]; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4)[..., :3]; c = px[np.clip((uv[:, 1] * H).astype(int), 0, H - 1), np.clip((uv[:, 0] * W).astype(int), 0, W - 1)].reshape(-1, 3, 3).mean(1); tom = np.zeros(m); np.maximum.at(tom, F.ravel(), np.repeat(c[:, 2] / (c[:, 0] + 1e-6), 3) * np.repeat(velha, 3)); F = F[velha]        # só cabelo: a testa antiga, por baixo, fica onde está
    e = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); e = e[e[:, 0] != e[:, 1]]; e, c = np.unique(e, axis=0, return_counts=True); X = np.zeros((m, 3)); X[g] = L; X0 = X.copy(); w = suave(44, 50, np.abs(X[:, 0])) * suave(84, 78, np.abs(X[:, 0])) * suave(-24, -14, X[:, 1]) * suave(60, 50, X[:, 1]) * (X[:, 2] < 0) * (tom < .44); beira = e[(c == 1) & (w[e].min(1) > 0)]
    k = np.bincount(beira.ravel(), minlength=m); livre = k == 2; print('[feicao] beira das mechas:', len(beira), 'arestas soltas')
    for _ in range(voltas):
        for passo in (.5, -.52): S = np.zeros((m, 3)); np.add.at(S, beira[:, 0], X[beira[:, 1]]); np.add.at(S, beira[:, 1], X[beira[:, 0]]); X[livre] += passo * w[livre, None] * (S[livre] / 2 - X[livre])
    d = X - X0; q = np.linalg.norm(d, axis=1)[:, None]; d *= np.minimum(1, 6.5 / (q + 1e-9))
    # a mecha da têmpora direita, vista em 3/4, tinha três degraus de escultura no contorno: quem fica até 1 cm para dentro da curva encosta nela
    c_, s_ = np.cos(np.radians(-35)), np.sin(np.radians(-35)); Y = X0 + d; h = Y[:, 0] * c_ + Y[:, 2] * s_; falta = b.liga(((8.9, -9.2), (15.6, -9.2), (24.8, -9.1), (30.7, -8.6), (35.4, -7.7), (40.5, -6.3), (44.3, -5.0)), Y[:, 1]) - h
    k_ = (falta > 0) * (falta < 10) * (tom < .44) * (tom > 0) * suave(6, 12, Y[:, 1]) * suave(52, 46, Y[:, 1]) * (Y[:, 0] < -40) * (Y[:, 2] < -45); anda = np.where(k_ > 0, falta - np.clip(falta, 0, 10) ** 2 / 10, 0) * k_; d = d + anda[:, None] * np.array([c_, 0, s_]) + (.35 * anda)[:, None] * np.array([s_, 0, -c_]); print('[feicao] mecha da têmpora:', int((anda > .1).sum()), 'pontos, até', round(float(anda.max()), 1), 'mm'); D = d[g][:, [0, 2, 1]] / 1000; print('[feicao] mechas: a beira anda até', round(float(np.linalg.norm(d, axis=1).max()), 1), 'mm')
    for kb in me.shape_keys.key_blocks: x = np.zeros(len(P) * 3, np.float32); kb.data.foreach_get('co', x); kb.data.foreach_set('co', (x.reshape(-1, 3) + D).astype(np.float32).ravel())
    me.vertices.foreach_set('co', (P + D).astype(np.float32).ravel()); me.update()


def _luz_do_queixo(o, ros, n):
    """O papo olha para baixo, como a malha dele, e a sombra do queixo cai no pescoço numa curva paralela ao rosto (na arte ela é o que separa os dois)."""
    me, vi, P, L, pele, algum, N, media = _pele(o, ros); u, v, y = L.T; s = b.liga(BEIRA, np.abs(u)); N = media(N, 6); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-9; papo = media(suave(-.35, -.75, N[:, 2]) * suave(s + 5, s + 1, v) * (y < 10) * algum, 9)
    velha = np.stack([np.bincount(vi, n[:, i], len(P)) for i in range(3)], 1); velha /= np.linalg.norm(velha, axis=1)[:, None] + 1e-9; lisa = media(velha, 110); lisa /= np.linalg.norm(lisa, axis=1)[:, None] + 1e-9; pesc = media(suave(s + 1, s - 4, v) * algum * (y > -66) * (np.abs(u) < 52) * (v > -128), 7)
    cai = suave(-104, -94, v + .10 * np.abs(u)) * pesc; f = lambda n, m, k: n * (1 - k[:, None]) + m * k[:, None]; alvo = f(lisa, np.array([0, -.30, -.95]) + lisa * (.5, 0, 0), cai); alvo = f(alvo, N, papo); manso = media(alvo, 40); alvo = f(alvo, manso, media(suave(s - 2, s - 9, v) * algum * (y > -66), 5)); k = np.maximum(pesc, papo); n = f(n, alvo[vi], k[vi]); return n / (np.linalg.norm(n, axis=1)[:, None] + 1e-9)


def _leitura(o, ros):
    me = o.data; n = len(me.loops); vi = np.zeros(n, int); me.loops.foreach_get('vertex_index', vi); uv = np.zeros(n * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); a = np.zeros(n * 2, np.float32); me.uv_layers['rosto'].data.foreach_get('uv', a)
    P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); L = np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000, P[:, 1] * 1000], 1); return me, vi, uv, a.reshape(-1, 2), P, L


def _manchas(o, ros, larg=.00075, fundo=.004):
    """As mechas ao lado dos olhos são cascas fendidas: pela fenda aparecia a casca do contorno, uma lasca preta de 3 mm junto do olho de lá. O jogo é imitado com raios de várias
    direções (a casca engorda `larg` e recua `fundo`, como no Villager.shader), e só as faces cuja tinta aparece em mancha mais larga que um traço ficam sem ela."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    me, vi, uv, a, P, L = _leitura(o, ros); F = [tuple(p.vertices) for p in me.polygons]; me.calc_loop_triangles(); T = np.array([t.vertices[:] for t in me.loop_triangles]); N = np.zeros_like(P); f = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
    for i in range(3): np.add.at(N, T[:, i], f)
    N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15; b_ = np.zeros(len(vi) * 2, np.float32); me.uv_layers['boca'].data.foreach_get('uv', b_); b_ = b_.reshape(-1, 2); ini = np.array([p.loop_start for p in me.polygons]); qt = np.array([p.loop_total for p in me.polygons]); k_ = np.repeat(np.arange(len(F)), qt); seco = np.zeros(len(F), bool); seco[k_[b_[:, 0] > .02]] = 1
    corpo = BVHTree.FromPolygons(P.tolist(), F); tira = np.zeros(len(F), bool); g = .0005; nu, nv = 121, 141
    for volta_ in range(3):
        achou = 0; resta = np.where(~seco & ~tira)[0]; casca = BVHTree.FromPolygons((P + N * larg).tolist(), [F[i] for i in resta])
        for lado in (1, -1):
            for giro in (0, 8, 15, 25, 35, 45, 55, 65):
                for alto in (-15, 0, 15):
                    r_, e_ = np.radians(-giro * lado), np.radians(alto); d = Vector((np.sin(r_) * np.cos(e_), -np.cos(r_) * np.cos(e_), np.sin(e_))); x = Vector((np.cos(r_), np.sin(r_), 0)); y = d.cross(x); c = Vector((ros.meio + lado * .068, -.055, ros.origem[1] + .002)); preto = np.zeros((nv, nu), bool); quem = np.full((nv, nu), -1)
                    for j in range(nv):
                        for i in range(nu):
                            q = c + x * ((i - nu // 2) * g) + y * ((j - nv // 2) * g) + d * .5; t1 = _bate(corpo, q, -d, True)[0]; t2, k = _bate(casca, q, -d, False)
                            if t2 + fundo < t1 < 9: preto[j, i] = 1; quem[j, i] = resta[k]
                    m = preto.copy()                                    # o que sobra depois de comer 0,7 mm de cada lado não é traço, é mancha
                    for dj in range(-2, 3):
                        for di in range(-2, 3):
                            if dj * dj + di * di <= 2: m &= np.roll(np.roll(preto, dj, 0), di, 1)
                    m[:2] = m[-2:] = 0; m[:, :2] = m[:, -2:] = 0
                    if m.any(): q = np.unique(quem[m]); tira[q[q >= 0]] = 1; achou += len(q)
        if not achou: break
    b_[tira[k_], 0] = .05; me.uv_layers['boca'].data.foreach_set('uv', b_.ravel()); print('[feicao] manchas de contorno nas mechas:', int(tira.sum()), 'faces sem tinta,', volta_ + 1, 'passadas')


def _bate(arv, q, r, frente):
    """Distância e face da primeira batida de frente (ou de costas) do raio."""
    s = 0.
    for _ in range(12):
        p, n, k, t = arv.ray_cast(q, r)
        if p is None: break
        s += t
        if (n.dot(r) < 0) == frente: return s, k
        q = p + r * 1e-5; s += 1e-5
    return 9., -1


def _emenda(o, ros, normais, raio=14.):
    """A face nova encosta na malha de antes com degraus de até 2 mm e amassados no maxilar. A faixa de pele em volta da emenda, do queixo à orelha, é
    refeita como uma chapa que se curva o mínimo possível entre os dois lados (biarmônica): sai lisa e com a mesma inclinação de cada lado."""
    import bpy
    me, vi, uv, _, P, L = _leitura(o, ros); F = vi.reshape(-1, 3); nova = uv[:, 0].reshape(-1, 3).min(1) > .5; nova &= uv[:, 1].reshape(-1, 3).min(1) > .17
    im = [i for i in bpy.data.images if i.name.startswith('cosme_cor')][0]; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); cf = np.median(px[np.clip((uv[:, 1] * H).astype(int), 0, H - 1), np.clip((uv[:, 0] * W).astype(int), 0, W - 1), :3].reshape(-1, 3, 3), 1)
    pele = nova | ((cf[:, 0] > .50) & (cf[:, 2] / cf[:, 0] > .38) & (cf[:, 1] / cf[:, 0] < .82) & (cf[:, 1] / cf[:, 0] > .52))
    _, g = np.unique(np.round(P, 5), axis=0, return_inverse=True); g = g.ravel(); m = g.max() + 1; X = np.zeros((m, 3)); X[g] = L; T = g[F]; bom = (T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2])
    na, nb, outro = (np.zeros(m, bool) for _ in range(3)); na[T[nova]] = True; nb[T[~nova & pele]] = True; outro[T[~pele]] = True; onde = (X[:, 1] < -6) & (X[:, 1] > -100) & (X[:, 2] < 5) & (np.abs(X[:, 0]) < 80); lim = na & nb & onde
    # distância andando pela malha, só sobre pele
    e = np.concatenate([T[bom & pele][:, [0, 1]], T[bom & pele][:, [1, 2]], T[bom & pele][:, [2, 0]]]); e = np.unique(np.sort(e, 1), axis=0); c = np.linalg.norm(X[e[:, 0]] - X[e[:, 1]], axis=1); d = np.where(lim, 0, 1e9)
    for _ in range(60): x = d.copy(); np.minimum.at(x, e[:, 0], d[e[:, 1]] + c); np.minimum.at(x, e[:, 1], d[e[:, 0]] + c); d = x
    cx, bw, lin = boca_mm(ros); perto_boca = np.hypot(X[:, 0] / (bw + 7), (X[:, 1] - float(lin(0))) / 11) < 1; r = raio * suave(-8, -40, X[:, 1]) + 3; livre = (d < r) & onde & ~outro & ~perto_boca; luz = (d < r + 20) & (X[:, 1] > -122) & (X[:, 2] < 40) & (X[:, 1] < 0) & ~outro & ~perto_boca; anel = livre | luz
    for _ in range(2): anel[e[:, 0]] |= anel[e[:, 1]]; anel[e[:, 1]] |= anel[e[:, 0]]
    Tl = T[bom & pele & anel[T].all(1)]; I = np.full(m, -1); nos = np.unique(Tl); I[nos] = np.arange(len(nos)); q = I[Tl]; Y = X[nos]; k = len(nos); A = np.zeros((k, k)); area = np.zeros(k)
    for i in range(3):        # cotangentes, sem os extremos dos triângulos finos
        a, b_, c_ = q[:, i], q[:, (i + 1) % 3], q[:, (i + 2) % 3]; p, s = Y[b_] - Y[a], Y[c_] - Y[a]; cr = np.linalg.norm(np.cross(p, s), axis=1); w = np.clip((p * s).sum(1) / (cr + 1e-9), .08, 4) / 2; np.add.at(A, (b_, c_), w); np.add.at(A, (c_, b_), w); np.add.at(area, a, cr / 6)
    A = np.diag(A.sum(1)) - A; K = A @ (A / np.maximum(area, .05)[:, None]); f = livre[nos]; Z = Y.copy(); Z[f] = np.linalg.solve(K[np.ix_(f, f)] + np.eye(f.sum()) * 1e-7, -K[np.ix_(f, ~f)] @ Y[~f]); D = np.zeros((m, 3)); D[nos] = Z - Y; D = D[g]
    # e a luz: na faixa, a normal passa de um lado ao outro pelo caminho mais liso, sem beira
    N = np.stack([np.bincount(g[vi], normais[:, i], m) for i in range(3)], 1)[nos]; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-9; h = luz[nos]; N[h] = np.linalg.solve(K[np.ix_(h, h)] + .02 * A[np.ix_(h, h)] + np.eye(h.sum()) * 1e-7, -(K[np.ix_(h, ~h)] + .02 * A[np.ix_(h, ~h)]) @ N[~h]); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-9; tr = np.zeros(m, bool); tr[nos[h]] = True; cheio = np.zeros((m, 3)); cheio[nos] = N; k_ = tr[g[vi]] & np.repeat(pele, 3); normais = np.where(k_[:, None], cheio[g[vi]], normais)
    print('[feicao] emenda:', int(lim.sum()), 'pontos na linha,', int(f.sum()), 'refeitos, andam até', round(float(np.linalg.norm(D, axis=1).max()), 1), 'mm, em média', round(float(np.linalg.norm(Z - Y, axis=1)[f].mean()), 2)); D = D[:, [0, 2, 1]] / 1000
    for kb in me.shape_keys.key_blocks: x = np.zeros(len(P) * 3, np.float32); kb.data.foreach_get('co', x); kb.data.foreach_set('co', (x.reshape(-1, 3) + D).astype(np.float32).ravel())
    me.vertices.foreach_set('co', (P + D).astype(np.float32).ravel()); me.update(); return normais


def _traco(o, ros):
    """O traço de fora some na face nova onde ela olha para a frente: no queixo e no nariz isso o deixava em pedaços. Fica inteiro na face toda, menos nos olhos e entre os lábios."""
    me, vi, uv, a, P, L = _leitura(o, ros); b_ = np.zeros(len(vi) * 2, np.float32); me.uv_layers['boca'].data.foreach_get('uv', b_); b_ = b_.reshape(-1, 2); u, v = L[vi, 0], L[vi, 1]; ex = abs(ros.olhos[1][0] - ros.meio) * 1000; cx, bw, lin = boca_mm(ros)
    olho = np.hypot((np.abs(u) - ex) / (ros.hw * 1300), v / (ros.hh * 1500)) < 1; f = v - lin(u); boca = (f < 6.0) & (f > -3.0) & (np.abs(u) < bw + 3); k = (uv[:, 0] > .5) & (uv[:, 1] > .17) & (b_[:, 0] < .1) & (b_[:, 0] > .02) & ~olho & ~boca; b_[k, 0] = 0; me.uv_layers['boca'].data.foreach_set('uv', b_.ravel()); print('[feicao] traço de volta em', int(k.sum()), 'cantos')
