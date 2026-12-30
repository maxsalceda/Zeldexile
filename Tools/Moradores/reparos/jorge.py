"""Acertos só do Jorge, chamados por mor_corpo.py.
malha   afina o pescoço dentro da gola e a calça debaixo das abas, para que nada encoste no metal nem no pano; abre a barra das abas dos
        quadris e abaixa a gola na frente, para a barba passar; solta as duas ombreiras do corpo, com beirada virada para dentro e um
        ombro de pano por baixo; refaz as lâminas e os rebites das ombreiras; põe a gola da camisa dentro da de metal; recolhe o
        tufo da testa; afina a coxa atrás da aba do meio; troca as lascas do colar por uma corrente de elos com três ferramentas
formas  tira o traço da têmpora e da frente da orelha, onde a pele nova corre rente à de antes; encurta a barba por baixo do queixo
pinta   a pele dos lados e de trás da cabeça no tom do rosto, têmporas lisas, cabelo com degradê curto, barba que acaba no maxilar;
        lâminas, rebites, gola da camisa e colar em pedaços próprios da textura; a paleta do cabelo longe da pele em volta
pesos   gola rígida, cada placa das ombreiras com um peso só (PESO), a pele debaixo delas junto, pescoço que só dobra acima da gola, abas da túnica em cadeias de mola, as dos quadris também com a coxa
arremate  depois de mor_traje.normais: luz contínua nas têmporas e a marca do rosto sem faces mistas (os pontinhos da testa)
Unidades: metros; frente = -Y, esquerda da pessoa = +X."""
import bpy
import numpy as np
import mor_traje


GUARDA = {}        # as máscaras das peças, tiradas antes de repintar
SOLTA = {}         # as ombreiras depois de separadas: posições dos vértices de cada uma e as do ombro que ficou por baixo
def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


# ------------------------------------------------------------------------------------------------ quem é o quê
def ligados(n, E, dentro):
    """Pedaços ligados da malha só pelos vértices de dentro, do maior para o menor."""
    pai = np.arange(n)
    def r(a):
        while pai[a] != a: pai[a] = pai[pai[a]]; a = pai[a]
        return a
    for a, b in E[dentro[E].all(1)].tolist(): pai[r(a)] = r(b)
    g = np.array([r(i) for i in range(n)]); return sorted((np.where(dentro & (g == k))[0] for k in np.unique(g[dentro])), key=len, reverse=True)


def tintas(c):
    r, g, b = c.T; pele = (r > 1.25 * b) & (r - b > .10); azul = (b > 1.45 * r) & (b - r > .12); return pele, azul


def partes(P, E, c, N):
    """Máscaras das peças: gola, as duas ombreiras (com as lâminas), pano das quatro abas."""
    n = len(P); x, y, z = P.T; ax = np.abs(x); r, g, b = c.T; s = c.sum(1); pele, azul = tintas(c); d = {}
    M = ~azul & ~pele & (b > .85 * r) & (z > 1.33) & (z < 1.69) & (s > .5) & (ax < .36); trilho = (ax < .21) & (z < 1.465); M &= ~trilho; M |= ~pele & (b > .85 * r) & (z > 1.32) & (z < 1.60) & (ax > .235) & (ax < .36)        # o debrum branco da cava fica com o tronco
    novas = [V for _, V, u in SOLTA.get('placas', []) if u is not None]; M &= ~perto_de(P, np.concatenate(novas)) if novas else True        # as lâminas novas são maiores que a gola e tomavam o lugar dela entre as três
    L = ligados(n, E, M); d['gola'] = np.zeros(n, bool); d['E'] = np.zeros(n, bool); d['D'] = np.zeros(n, bool)
    for k in L[:3]: q = P[k]; d['gola' if abs(q[:, 0].mean()) < .05 else 'E' if q[:, 0].mean() > 0 else 'D'][k] = True
    # o alto do debrum e a túnica logo abaixo do canto da cúpula ficam com o tronco
    gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1)
    for l in 'ED':
        for _ in range(3): m = d[l] * 1.; f = (np.bincount(E[:, 0], m[E[:, 1]], n) + np.bincount(E[:, 1], m[E[:, 0]], n)) / gr; d[l] &= ~((ax < .19) & (z < 1.53) & (f < .62)) & ~((c.min(1) > .75) & (ax < .185) & (z < 1.476) & (np.abs(y - .03) < .13))
    # e o vértice da ombreira que a cor não reconheceu, mas está cercado dela, volta: ficava para trás e virava um espinho
    for l in 'ED':
        for _ in range(2): m = d[l] * 1.; f = (np.bincount(E[:, 0], m[E[:, 1]], n) + np.bincount(E[:, 1], m[E[:, 0]], n)) / gr; d[l] |= (f > .66) & (z > 1.50) & (z < 1.62) & (ax > .13)
    # o forro azul de dentro da gola, a borda dela e os rebites
    d['gola'] |= ~pele & (z > 1.545) & (np.hypot(x, y) < .125) & (z < 1.69) & (ax < .115) & (b > .85 * r)
    todos = ligados(n, E, np.ones(n, bool))
    for k in todos[1:]:
        q = P[k].mean(0)
        if len(k) > 30 or not 1.32 < q[2] < 1.70 or (c[k, 2] < .85 * c[k, 0]).mean() > .5: continue
        o = {m: np.min(((P[d[m]] - q) ** 2).sum(1)) for m in ('gola', 'E', 'D')}; m = min(o, key=o.get)
        if o[m] < (.045 if q[2] > 1.47 else .016) ** 2: d[m][k] = True
    pano = ((b > 1.32 * r) & (s > 1.05) | (c.min(1) > .6) | (b > r * 1.7) & (b > .45)) & (z < 1.105) & (z > .60) & (ax < .30) & (np.hypot(x, y) > .09)
    d['pano'] = np.zeros(n, bool); d['pano'][ligados(n, E, pano)[0]] = True; d['corpo'] = np.zeros(n, bool); d['corpo'][todos[0]] = True
    # as dobras escuras do pano: acima do fundo do forro tudo é túnica; abaixo, quem está cercado de pano, menos o próprio fundo
    d['pano'] |= d['corpo'] & (z > .985) & (z < 1.105) & (b > .85 * r) & (ax < .30) & (np.hypot(x, y) > .09); fundo = (s < .95) & (N[:, 2] < -.45) & (z > .79) | (z < .64)
    for _ in range(4): m = d['pano'] * 1.; f = (np.bincount(E[:, 0], m[E[:, 1]], n) + np.bincount(E[:, 1], m[E[:, 0]], n)) / gr; d['pano'] |= d['corpo'] & (f > .58) & ~fundo & (ax < .30) & (np.hypot(x, y) > .09)
    d['pele'] = pele
    if SOLTA:        # as ombreiras já são peças soltas: vale a posição, não a cor
        sob = perto_de(P, SOLTA['sob']); d['gola'] &= ~sob
        for l in 'ED': d[l] = (d[l] | perto_de(P, SOLTA[l])) & ~sob
        d['gola'] = d['gola'] & ~d['E'] & ~d['D'] | perto_de(P, SOLTA['gola'])
        if 'camisa' in SOLTA: d['gola'] &= ~perto_de(P, SOLTA['camisa'])
    return d


def perto_de(P, Q, r=2e-5):
    from mathutils.kdtree import KDTree
    t = KDTree(len(Q)); [t.insert(q, i) for i, q in enumerate(np.asarray(Q).tolist())]; t.balance(); return np.array([t.find(p)[2] < r for p in P.tolist()])


def perto_mais(P, Q, D):
    """O que se guardou de cada vértice, achado pela posição; zero para quem não estava lá."""
    from mathutils.kdtree import KDTree
    t = KDTree(len(Q)); [t.insert(q, i) for i, q in enumerate(np.asarray(Q).tolist())]; t.balance(); a = [t.find(p) for p in P.tolist()]; return D[[k[1] for k in a]] * (np.array([k[2] for k in a]) < 2e-5)[:, None]


def assenta(o, P): o.data.vertices.foreach_set('co', P.astype(np.float32).ravel()); o.data.update()


def angulo(P): return np.degrees(np.arctan2(P[:, 0], -(P[:, 1] - .012)))        # em volta do pescoço: 0 na frente, 90 à esquerda da pessoa


def aro(P, gola):
    """Altura da borda da gola em volta do pescoço, como função do ângulo; os dois lados iguais."""
    a = np.abs(angulo(P)); k = gola & (P[:, 2] > 1.54) & (np.hypot(P[:, 0], P[:, 1] - .012) < .118); A = np.arange(0, 181, 6.); z = np.array([np.percentile(P[k & (np.abs(a - q) < 7), 2], 96) for q in A]); z[1:-1] = (z[:-2] + 2 * z[1:-1] + z[2:]) / 4
    return lambda q: np.interp(np.abs(q), A, z)


def lados(P, A, pano):
    """Quanto cada vértice do pano é das abas do meio (1) ou das dos quadris (0), e a altura em que as quatro se separam."""
    meio = suave(.112, .098, np.abs(P[:, 0])); baixo = []
    for corte in (.94, .955, .97):        # cada aba é um pedaço só abaixo da fenda; logo acima, as pregas já as emendam
        baixo = [k for k in ligados(len(P), A, pano & (P[:, 2] < corte)) if len(k) > 20]
        if len(baixo) != 4: break
        for k in baixo: meio[k] = 1. if np.abs(P[k, 0]).max() < .135 and np.ptp(P[k, 0]) > .12 else 0.
    return meio, corte, len(baixo)


MEIO = (.74, .40)        # quanto os cantos de baixo da aba de trás e da da frente andam com a coxa
ABRE, COXA = .014, .60        # quanto a barra das abas dos quadris se afasta da perna, e quanto a barra anda com a coxa
def abertura(z): return ABRE * suave(1.05, .92, z)
def para_fora(P): v = np.stack([P[:, 0] * .55, P[:, 1] - .015, np.zeros(len(P))], 1); return v / (np.linalg.norm(v, axis=1)[:, None] + 1e-9)


def guardadas(P):
    """As máscaras de antes da pintura, achadas pela posição: o corte da boca muda a conta dos vértices."""
    from mathutils.kdtree import KDTree
    A = GUARDA['P']; t = KDTree(len(A)); [t.insert(p, i) for i, p in enumerate(A.tolist())]; t.balance(); i = np.array([t.find(p)[1] for p in P.tolist()]); return {k: v[i] for k, v in GUARDA['d'].items()}


def cor_de(o, px):
    me = o.data; H, W = px.shape[:2]; vl = np.array([l.vertex_index for l in me.loops]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); i = np.clip((uv * (W, H)).astype(int), 0, (W - 1, H - 1)); n = len(me.vertices); ct = np.maximum(np.bincount(vl, minlength=n), 1)
    return np.stack([np.bincount(vl, px[i[:, 1], i[:, 0], k], n) / ct for k in range(3)], 1)


def le(o): me = o.data; return np.array([v.co[:] for v in me.vertices]), np.array([v.normal[:] for v in me.vertices]), np.array([e.vertices[:] for e in me.edges])


# ------------------------------------------------------------------------------------------------ malha
def malha(o, ro, px):
    P, N, E = le(o); c = cor_de(o, px); d = partes(P, E, c, N); x, y, z = P.T; ax = np.abs(x); Q = P.copy()
    # o pescoço, da borda da gola para baixo, afina até 7 mm: ninguém o vê e ele deixa de roçar o metal
    borda = 1.668 - .55 * np.clip(-y - .01, 0, None); eixo = np.stack([np.zeros(len(P)), np.full(len(P), .012), z], 1); k = d['pele'] & d['corpo'] & (z > 1.54) & (z < 1.70) & (ax < .10) & (y > -.075); f = k * suave(borda + .016, borda - .018, z); v = P - eixo; v[:, 2] = 0; v /= np.linalg.norm(v, axis=1)[:, None] + 1e-9
    Q -= v * (.007 * f)[:, None]
    # de lado a cabeça erguida leva o pescoço contra o aro: mais 3 mm de folga na pele até o alto da borda, e o aro abre 4 mm
    az = np.abs(angulo(P)); lado = suave(28, 50, az) * suave(165, 130, az); borda_ = 1.600 + (aro(P, d['gola'])(az) - 1.600) * .84; f2 = d['pele'] & d['corpo'] & (z > 1.54) & (z < 1.72) & (ax < .10); f2 = f2 * lado * suave(borda_ + .028, borda_ + .002, z); Q -= v * (.004 * f2)[:, None]
    g2 = d['gola'] * suave(1.585, 1.640, z) * (np.hypot(x, y - .012) < .135) * suave(20, 45, az); Q += v * (.004 * g2)[:, None]
    alta = d['gola'] & (z > 1.600) & (np.hypot(x, y - .012) < .135); Q[alta, 2] = 1.600 + (Q[alta, 2] - 1.600) * .84        # e desce um centímetro: o queixo virado passa por cima dela
    tufo(P, Q, E)
    # a nuca tem um degrau de 4 mm logo acima da gola: alisa
    g = d['pele'] & d['corpo'] & (ax < .075); g = g * suave(1.672, 1.684, z) * suave(1.750, 1.730, z) * suave(.025, .045, y); gr = np.maximum(np.bincount(E.ravel(), minlength=len(P)), 1)
    for _ in range(14): V = np.stack([np.bincount(E[:, 0], Q[E[:, 1], j], len(P)) + np.bincount(E[:, 1], Q[E[:, 0], j], len(P)) for j in range(3)], 1) / gr[:, None]; Q += (V - Q) * (.5 * g)[:, None]
    # a calça debaixo das abas recua até 9 mm (17 mm no alto da coxa, atrás das abas do meio), e o forro delas se afasta outro tanto da perna
    fora = np.stack([x * .55, y - .015, np.zeros(len(P))], 1); fora /= np.linalg.norm(fora, axis=1)[:, None] + 1e-9; calca = ~d['pano'] & d['corpo'] & (z > .60) & (z < 1.0) & (np.hypot(x, y) < .26) & (ax < .26) & (c.sum(1) < 1.1); lado = np.where(ax > .118, .815, .665)
    g = calca * suave(lado - .01, lado + .05, z) * suave(1.03, .97, z) * suave(.0, .5, np.abs((N * fora).sum(1))); Q -= N * ((.009 + .008 * suave(.118, .09, ax) * suave(.84, .90, z)) * g)[:, None]
    Q += fora * (.005 * d['pano'] * suave(.13, .17, ax) * suave(.96, .84, z))[:, None]        # a barra dos quadris abre meio centímetro
    antes = Q.copy()
    # ao virar para a bigorna a coxa ia à frente do pano e furava a barra: as abas dos quadris abrem mais, e a coxa afina onde elas a cobrem
    quadril = d['pano'] * (1 - lados(P, E, d['pano'])[0]); Q += fora * (quadril * abertura(z))[:, None]; g3 = calca * suave(.74, .81, z) * suave(1.06, 1.0, z) * suave(.04, .10, ax); Q -= fora * (.010 * g3)[:, None]
    # a nádega e a parte de trás da coxa recuam até 15 mm atrás da aba do meio, onde ela sempre as cobre: com a perna para trás, a coxa engolia o canto dela
    g5 = calca * suave(.142, .095, ax) * suave(.625, .70, z) * suave(1.06, .98, z) * suave(0, .5, N[:, 1]) * suave(-.02, .03, y); Q[:, 1] -= .015 * g5        # só atrás: o fundo escuro da aba da frente também olha para trás e, empurrado, furava o pano
    # a gola baixa até metade da altura na frente e dos lados e abre 6 mm: com a cabeça baixa ou virada o queixo atravessava a borda. O beiço de cima desce inteiro
    aro_ = aro(Q, d['gola'])(az); pe = 1.578; g4 = d['gola'] & (Q[:, 2] > pe) & (np.hypot(x, y - .012) < .135); frente = suave(150, 85, az) * g4; h_ = np.maximum(aro_ - pe, .01); desce = .50 * h_ * np.clip((Q[:, 2] - pe) / (.75 * h_), 0, 1) * frente; Q += v * (.006 * suave(pe, 1.63, Q[:, 2]) * frente)[:, None]; Q[:, 2] -= desce; passo = Q - antes
    forro = d['pano'] & ((N * fora).sum(1) < -.25) & (z < .96) & (ax < .118); Q += fora * (.007 * forro * suave(.96, .90, z))[:, None]
    o.data.vertices.foreach_set('co', Q.astype(np.float32).ravel()); o.data.update(); ombreiras(o, d, c); laminas(o, ro); camisa(o, d['gola'], Q); k = np.abs(passo).max(1) > 1e-6; SOLTA.update(forma=Q[k], passo=passo[k]); afunda_gola(o); colar(o, px)        # ombreiras() começa SOLTA de novo
    print('[rep] jorge malha: pescoço', int((f > .5).sum()), 'calça', int((g > .5).sum()), 'forro', int(forro.sum()), 'abas dos quadris', int((quadril > .5).sum()), 'coxa', int((g3 > .5).sum()), 'gola baixa até mm', round(float(desce.max() * 1000), 1), 'gola', int(d['gola'].sum()), 'ombreiras', int(d['E'].sum()), int(d['D'].sum()), 'pano', int(d['pano'].sum()))


def tufo(P, Q, E):
    """Um cacho comprido pendia só do lado direito da testa: volta para a linha do cabelo, medida do outro lado."""
    L = ligados(len(P), E, np.ones(len(P), bool)); k = next(k for k in L[1:] if 500 < len(k) < 3000 and P[k, 2].max() > 1.88 and P[k, 2].min() < 1.83); q = P[k]; dir_ = q[(q[:, 0] > 0) & (q[:, 1] < -.03)]; m = k[(q[:, 0] < -.006) & (q[:, 0] > -.056) & (q[:, 1] < -.08) & (q[:, 2] < 1.88)]
    fr = np.array([dir_[(np.abs(dir_[:, 0] + P[i, 0]) < .009) & (np.abs(dir_[:, 2] - max(P[i, 2], 1.826)) < .008), 1].min() for i in m]); s = P[m, 1] - fr; f = s < .002; m, s, fr = m[f], s[f], fr[f]; Q[m, 1] = fr + s * .06; Q[m, 2] = np.where(P[m, 2] < 1.829, 1.829 + (P[m, 2] - 1.829) * .4, P[m, 2])
    print('[rep] jorge tufo recolhido', len(m), 'vértices, até', round(float(-s.min() * 1000), 1), 'mm')


def formas(o, ros, cab):
    """A segunda coordenada do shader acima de 0,02 tira o traço: na têmpora e na frente da orelha a pele nova corre rente à de antes,
    e na dobra do pescoço, com a cabeça erguida, a casca do contorno aparecia por dentro como mancha preta."""
    me = o.data; K = me.shape_keys; P = np.array([v.co[:] for v in (K.key_blocks['base'].data if K else me.vertices)]); x, y, z = P.T; ax = np.abs(x); az = np.abs(angulo(P)); vl = np.array([l.vertex_index for l in me.loops]); px = [i for i in bpy.data.images if i.name.endswith('_cor')][-1]; H, W = px.size[1], px.size[0]; c = cor_de(o, np.array(px.pixels[:], np.float32).reshape(H, W, 4)); pele = (c[:, 0] > 1.12 * c[:, 2]) & (c.sum(1) > .30)
    lado = pele & (y > -.095) & (y < -.012) & (ax > .045) & (z > 1.700) & (z < 1.812) & ~((ax > .0835) & (y > -.028)); dobra = pele & (az > 24) & (az < 84) & (z > 1.56) & (z < 1.668) & (np.hypot(x, y - .012) < .092)
    # diante da orelha a costeleta de antes acabava num degrau: a malha alisa ali, igual em todas as formas
    E = np.array([e.vertices[:] for e in me.edges]); n = len(P); f = suave(-.066, -.056, y) * suave(-.012, -.020, y) * suave(1.718, 1.730, z) * suave(1.780, 1.766, z) * suave(.050, .058, ax) * (ax < .084); _, u = np.unique(np.round(P, 5), axis=0, return_inverse=True); u = u.ravel(); m = u.max() + 1; Q = np.zeros((m, 3)); Q[u] = P; g = np.zeros(m); g[u] = f; e = u[E]; e = e[e[:, 0] != e[:, 1]]; e = np.unique(np.sort(e, 1), axis=0); gr = np.maximum(np.bincount(e.ravel(), minlength=m), 1)
    for _ in range(40): V = np.stack([np.bincount(e[:, 0], Q[e[:, 1], j], m) + np.bincount(e[:, 1], Q[e[:, 0], j], m) for j in range(3)], 1) / gr[:, None]; Q += (V - Q) * (.5 * g)[:, None]
    D = Q[u] - P; D[:, 1:] = 0; D = np.clip(D, -.008, .008); D[:, 2] += .006 * suave(1.690, 1.665, z) * suave(-.030, -.070, y) * (c[:, 0] > 1.05 * c[:, 2]) * (z > 1.60) * (np.hypot(x, y) < .16)        # e a barba sobe até 6 mm por baixo do queixo
    print('[rep] jorge degrau da costeleta', int((f > .5).sum()), 'vértices, até', round(float(np.linalg.norm(D, axis=1).max() * 1000), 1), 'mm')
    for bloco in ([k.data for k in K.key_blocks] if K else []) + [me.vertices]: q = np.zeros(n * 3, np.float32); bloco.foreach_get('co', q); bloco.foreach_set('co', (q.reshape(-1, 3) + D).astype(np.float32).ravel())
    b = me.uv_layers['boca'].data; q = np.array([l.uv[:] for l in b]); seco = perto_de(P, np.concatenate([V for nome, V, _ in SOLTA['placas'] if nome.endswith('*')])); k = (lado | dobra | seco)[vl];        # nem o rebite, que já tem a volta escura
    q[k, 0] = np.maximum(q[k, 0], .06); b.foreach_set('uv', q.astype(np.float32).ravel()); print('[rep] jorge sem traço: lado', int(lado.sum()), 'dobra do pescoço', int(dobra.sum()))


def sem_mancha():
    """De longe, a malha simplificada deixava o avesso da cúpula furar a frente, e o traço dele aparecia como mancha preta: ali ele fica sem traço."""
    for q in [a for a in bpy.data.objects if a.type == 'MESH' and a.name.endswith('_lod2') and 'boca' in a.data.uv_layers]:
        u = np.array([l.uv[:] for l in q.data.uv_layers[0].data]).reshape(-1, 3, 2); av = np.array([v[:] for v in SOLTA['forro']]) * (.5, 1); k = np.where(np.ptp(u, axis=1).max(1) < .012)[0]; k = k[np.array([np.abs(av - x).sum(1).min() < .004 for x in u[k].mean(1)], bool)]; b = q.data.uv_layers['boca'].data
        for i in k:
            for j in q.data.polygons[i].loop_indices: b[j].uv = (.06, b[j].uv[1])
        print('[rep] jorge', q.name, 'avesso sem traço', len(k), 'faces')


def ombreiras(o, d, c):
    """A Meshy fez corpo e ombreira numa pele só: quando o braço subia, a túnica costurada na beirada do metal vinha junto em dentes.
    Cada ombreira vira uma casca solta, com a beirada virada para dentro; no lugar dela o corpo ganha um ombro de pano, mais baixo."""
    import bmesh
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); n = len(P); E = np.array([e.vertices[:] for e in me.edges]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); vl = np.array([l.vertex_index for l in me.loops]); uvv = np.zeros((n, 2)); uvv[vl] = uv; bm = bmesh.new(); bm.from_mesh(me); bv, bf = list(bm.verts), list(bm.faces); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify(); SOLTA.clear(); SOLTA['sob'] = []; apaga = []
    gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1); viz = lambda X: np.stack([np.bincount(E[:, 0], X[E[:, 1], j], n) + np.bincount(E[:, 1], X[E[:, 0], j], n) for j in range(3)], 1) / gr[:, None]
    for l, sg in (('E', 1), ('D', -1)):
        m = np.zeros(n, bool); m[ligados(n, E, d[l] & d['corpo'])[0]] = True; so, mista = m[F].all(1), m[F].any(1) & ~m[F].all(1); J = np.array((sg * .224, .033, 1.515))
        # o ombro de pano: a mesma malha, alisada como uma membrana presa na borda e recuada para o eixo do braço
        anel = m.copy(); beira = np.unique(F[mista]); beira = beira[~m[beira]]; Q = P.copy()
        for _ in range(60): Q[m] += .6 * (viz(Q)[m] - Q[m])
        eixo = np.array((sg * -.103, .019, -.24)); eixo /= np.linalg.norm(eixo); r = Q - J; r -= np.clip(r @ eixo, 0, None)[:, None] * eixo; rn = np.linalg.norm(r, axis=1)[:, None] + 1e-9; casca = BVHTree.FromPolygons(P.tolist(), F[so].tolist())
        for i in np.where(m)[0]:        # em toda parte um centímetro abaixo do metal
            h = [k for k in (casca.ray_cast(Vector(Q[i] - r[i]), Vector(r[i]))[3], casca.find_nearest(Vector(Q[i]))[3]) if k is not None]; alvo = min(rn[i, 0] - .004, (h[0] if len(h) > 1 else 9) - .011); Q[i] = Q[i] - r[i] + r[i] / rn[i, 0] * max(alvo, .3 * rn[i, 0])
        # quem está encostado na beirada do metal afunda um pouco: túnica, debrum e correia passam por baixo dela
        dist = np.full(n, 9.); perto = np.where(~m & d['corpo'] & (np.abs(P[:, 0]) > .06) & (P[:, 0] * sg > 0) & (P[:, 2] > 1.36) & (P[:, 2] < 1.62) & ~d['gola'])[0]; B = P[np.unique(F[mista])]; B = B[np.abs(B[:, 0]) < .20]; dist[perto] = np.sqrt(((P[perto][:, None] - B[None]) ** 2).sum(2)).min(1); f = suave(.046, .004, dist); N = np.array([v.normal[:] for v in me.vertices]); para = np.where((np.abs(P[:, 0]) > .155)[:, None], r / rn, N); Q -= para * ((.009 + .006 * suave(-.08, -.10, P[:, 1])) * f)[:, None]
        passo = np.where(m[:, None], (Q - P) * np.minimum(1, .014 / (np.linalg.norm(Q - P, axis=1) + 1e-9))[:, None], Q - P)        # sem vincos: junto da cava os vizinhos recuam juntos
        for _ in range(4): passo = np.where(m[:, None], passo, passo + .5 * (viz(passo) - passo))
        k = ~m & (f > .01); Q[k] = P[k] + passo[k]
        # a cor de baixo é a do pano, da correia ou da pele mais próximos, longe da sombra pintada no encontro
        limpo = perto[(dist[perto] > .012) & (dist[perto] < .06)]; k2 = np.where(~m & d['corpo'] & (P[:, 0] * sg > .15) & (P[:, 2] > 1.25) & (P[:, 2] < 1.47) & d['pele'])[0]; limpo = np.union1d(limpo, k2); azul = tintas(c)[1]; classe = np.where(azul, 0, np.where(c.sum(1) > .95, 1, 2)); limpo = limpo[(c[limpo].min(1) < .55) & (c[limpo].sum(1) > .45)]; tom = {}; novo = {}
        for t in range(3):
            q = limpo[classe[limpo] == t]
            if len(q): md = np.percentile(c[q], 40 if t == 1 else 60, axis=0); tom[t] = uvv[q[np.argmin(np.abs(c[q] - md).sum(1))]]
        for i in np.where(m)[0]:
            v = bm.verts.new(Q[i]); novo[i] = v
            for g, w in bv[i][dl].items(): v[dl][g] = w
        for i in np.where(~m & (f > .01))[0]: bv[i].co = Q[i]
        # a beirada da frente e a de trás, sobre a correia, abrem até 15 mm: com o braço baixo o metal continua por cima dela
        S_ = P.copy(); abre = (m | d[l]) * suave(.055, .085, np.abs(P[:, 1] - .027)) * suave(.200, .150, np.abs(P[:, 0])) * suave(1.60, 1.55, P[:, 2]); S_[:, 1] += np.sign(P[:, 1] - .027) * np.where(P[:, 1] < 0, .015, .009) * abre; S_[:, 0] -= sg * .004 * abre
        for i in np.where(m | d[l])[0]: bv[i].co = S_[i]
        for k in np.where(so | mista)[0]:
            q = F[k]; g = bm.faces.new([novo.get(i, bv[i]) for i in q]); g.smooth = True; ce = P[q].mean(0); cl = classe[limpo[np.argmin(((P[limpo] - ce) ** 2).sum(1))]]; t = tom[2 if cl == 0 and abs(ce[0]) > .165 and (ce - J) @ eixo > -.025 and 2 in tom else cl]        # dentro da cava, por baixo do metal, é pele: retalhos azuis apareciam ali com o braço erguido
            for x in g.loops: x[ul].uv = t
            if mista[k]: apaga.append(bf[k])
        SOLTA['sob'] += [Q[i] for i in novo]; SOLTA['beira' + l] = P[np.unique(F[mista])]
        # a casca: a borda aberta ganha uma dobra para dentro, que lhe dá espessura e esconde o recorte
        e = np.sort(np.concatenate([F[so][:, [0, 1]], F[so][:, [1, 2]], F[so][:, [2, 0]]]), 1); u, ct = np.unique(e, axis=0, return_counts=True); dob = u[ct == 1]; vb = np.unique(dob); R = {}; mz = lambda i: float(suave(1.47, 1.44, P[i, 2]))
        for i in vb:
            p = S_[i]; b = J + max((p - J) @ eixo, 0) * eixo; w = b - p; w /= np.linalg.norm(w); R[i] = bm.verts.new(p + w * .012)
            for g, w_ in bv[i][dl].items(): R[i][dl][g] = w_
        orient = {}
        for q in F[so]:
            for a, b in ((0, 1), (1, 2), (2, 0)): orient[(q[a], q[b])] = 1
        for a, b in dob:
            if (a, b) not in orient: a, b = b, a
            for t in ((b, a, 'A'), ('A', 'B', b)):
                vs = [bv[x] if not isinstance(x, str) else R[a if x == 'A' else b] for x in t]; g = bm.faces.new(vs); g.smooth = True
                for x in g.loops: x[ul].uv = uvv[a]
        SOLTA[l] = [S_[i] for i in np.where(m | d[l])[0]] + [np.array(v.co) for v in R.values()]; print('[rep] jorge ombreira', l, 'casca', int(m.sum()), 'dobra', len(vb), 'costura', int(mista.sum()))
    bmesh.ops.delete(bm, geom=apaga, context='FACES_ONLY'); bm.to_mesh(me); bm.free(); me.update()
    SOLTA['sob'] = np.array(SOLTA['sob'], np.float32)
    for l in 'ED': SOLTA[l] = np.array(SOLTA[l], np.float32)


# ------------------------------------------------------------------------------------------------ ombreiras
# Em volta do osso do braço: t = ao longo dele a partir da junta, fi = graus (0 para fora, + para a frente), p = distância ao osso. Em milímetros.
FI = (-105, -90, -75, -45, 0, 45, 75, 90, 105)
ARO = (50, 61, 68, 73, 72, 65, 54, 44, 31)                      # até onde desce a cúpula
FIM = ((90, 103, 111, 119, 118, 113, 99, 88, 78), (125, 137, 146, 153, 157, 147, 133, 124, 116))        # e cada lâmina
RAIO = ((99, 96, 91, 81, 74, 81, 91, 96, 99), (86, 84, 81, 73.5, 67, 73.5, 81, 84, 86))                 # o lado de fora delas junto da borda
ALTO = ((90, 87, 82, 71, 65, 71, 82, 87, 90), (79, 77, 73, 62, 56, 62, 73, 77, 79))                     # e no alto, já debaixo da peça de cima
SOBE = (30, 26)                                                 # quanto cada uma continua por baixo da de cima
PONTA = (99, 97)                                                # onde acabam, na frente e atrás
# cada placa é rígida: um peso só, do peito e do meio-ombro na cúpula para o braço na lâmina de baixo
PESO = dict(cupula=(.05, .45, .50), lamina0=(0., .36, .64), lamina1=(0., .22, .78))
LAM_F, LAM_L = 28, 3.6                                          # colunas e espessura


def eixos_braco(J, C):
    """Junta do ombro, direção do braço, para fora e para a frente, perpendiculares a ele."""
    u = C - J; u = u / np.linalg.norm(u); a = np.array((np.sign(J[0]), 0, 0)); a = a - u * (a @ u); a /= np.linalg.norm(a); b = np.array((0, -1., 0)); b = b - u * (b @ u) - a * (b @ a); return J, u, a, b / np.linalg.norm(b)


def cilindro(P, ex): J, u, a, b = ex; q = (P - J) * 1000; x, y = q @ a, q @ b; return q @ u, np.degrees(np.arctan2(y, x)), np.hypot(x, y)
def do_cilindro(t, fi, p, ex): J, u, a, b = ex; r = np.radians(fi); return J + (t[..., None] * u + (p * np.cos(r))[..., None] * a + (p * np.sin(r))[..., None] * b) / 1000
def curva(v, fi):
    """A tabela em volta do braço, sem quinas."""
    f = np.arange(-125, 126, 1.); y = np.interp(f, FI, v); k = np.exp(-(np.arange(-24, 25) / 10.) ** 2); return np.interp(fi, f, np.convolve(np.pad(y, 24, 'edge'), k / k.sum(), 'valid'))


def lamina(k, ex):
    """Uma lâmina: por fora, a beirada enrolada, e por dentro. Vértices, faces e, em cada canto, (volta, altura) para a pintura."""
    fe = PONTA[k]; s = np.linspace(-1, 1, LAM_F + 1); s = np.sign(s) * (1 - (1 - np.abs(s)) ** 1.25); fi = fe * s; topo = curva(ARO if k == 0 else FIM[0], fi) - SOBE[k]
    canto = np.clip((np.abs(fi) - (fe - 17)) / 17, 0, 1); fim = curva(FIM[k], fi) - 17 * (1 - np.sqrt(np.maximum(1 - canto ** 2, 0)))
    w = np.array((0, .25, .48, .66, .80, .90, .955, 1.)); lado = suave(7, 0, (fe - np.abs(fi)) * np.radians(1) * 80)        # a mesma dobra nas duas pontas
    p0 = lambda w: curva(ALTO[k], fi) + (curva(RAIO[k], fi) - curva(ALTO[k], fi)) * w; L = []
    for x in w: rolo = 2.6 * max(float(suave(.84, .93, x)), 0); L.append((topo + (fim - topo) * x, p0(x) + np.maximum(rolo, 2.2 * lado * float(suave(.0, .2, x)))))
    h = fim - topo; L.append((fim + .9, p0(1.) + .2)); L.append((fim - .2, p0(1.) - 2.4)); n = len(L)
    for x in (.94, .80, .55, .28, 0.): L.append((topo + h * x, p0(x) - LAM_L))
    V = np.stack([do_cilindro(t, fi, p, ex) for t, p in L]); m = LAM_F + 1; idx = np.arange(len(L) * m).reshape(len(L), m); F = []; uv = np.stack([np.broadcast_to((s + 1) / 2, V.shape[:2]), np.zeros(V.shape[:2])], 2)
    alt = np.concatenate([w, [1.02, 1.05], (1.08, 1.12, 1.16, 1.19, 1.22)]); uv[..., 1] = alt[:, None]
    for i in range(len(L) - 1):
        for j in range(m - 1): F += [(idx[i, j], idx[i, j + 1], idx[i + 1, j + 1]), (idx[i, j], idx[i + 1, j + 1], idx[i + 1, j])]
    # as pontas fecham de fora para dentro
    fora = list(range(n)); den = list(range(len(L) - 1, n - 1, -1))
    for j, vira in ((0, 0), (m - 1, 1)):
        a, b = 0, 0
        while a < len(fora) - 1 or b < len(den) - 1:
            if b == len(den) - 1 or a < len(fora) - 1 and (a + 1) / len(fora) <= (b + 1) / len(den): q = (idx[fora[a], j], idx[fora[a + 1], j], idx[den[b], j]); a += 1
            else: q = (idx[fora[a], j], idx[den[b + 1], j], idx[den[b], j]); b += 1
            F.append(q[::-1] if vira else q)
    V, F, uv = V.reshape(-1, 3), np.array(F), uv.reshape(-1, 2)
    # para fora: a normal das faces de fora se afasta do osso
    c = V[F].mean(1); g = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); q = 40; o = (V[F[q]].mean(0) - ex[0]); o = o - ex[1] * (o @ ex[1])
    if g[q] @ o < 0: F = F[:, ::-1]
    return V, F, uv


def rebite(c, n, r=5.6, h=3.0):
    """Um disco abaulado, afundado meio milímetro na chapa. uv: o raio em x."""
    n = n / np.linalg.norm(n); a = np.cross(n, (0, 0, 1.)); a /= np.linalg.norm(a); b = np.cross(n, a); V = []; uv = []; m = 10
    for raio, alto, u in ((1., -.8, 1.), (1., .9, .92), (.72, 2.2, .66), (.32, 3.0, .28)):
        for j in range(m): x = 2 * np.pi * j / m; V.append(c + (raio * r * (np.cos(x) * a + np.sin(x) * b) + alto * h / 3 * n) / 1000); uv.append((u * np.cos(x), u * np.sin(x)))
    V.append(c + h * 1.08 * n / 1000); uv.append((0, 0)); F = []
    for i in range(3):
        for j in range(m): k = (j + 1) % m; F += [(i * m + j, i * m + k, i * m + m + k), (i * m + j, i * m + m + k, i * m + m + j)]
    F += [(3 * m + j, 3 * m + (j + 1) % m, 4 * m) for j in range(m)]; V, F = np.array(V), np.array(F); g = np.cross(V[F[0, 1]] - V[F[0, 0]], V[F[0, 2]] - V[F[0, 0]])
    if g @ (V[F[0]].mean(0) - c) < 0: F = F[:, ::-1]
    return V, F, np.array(uv)


def folga(t, fi):
    """Até onde a pele e o ombro de pano podem ir debaixo do metal, em mm do osso."""
    f = np.clip(fi, -125, 125); a1, a2 = curva(ARO, f) - SOBE[0], curva(FIM[0], f) - SOBE[1]; e0, e1 = curva(FIM[0], f), curva(FIM[1], f)
    r1 = curva(ALTO[0], f) + (curva(RAIO[0], f) - curva(ALTO[0], f)) * np.clip((t - a1) / (e0 - a1), 0, 1); r2 = curva(ALTO[1], f) + (curva(RAIO[1], f) - curva(ALTO[1], f)) * np.clip((t - a2) / (e1 - a2), 0, 1)
    return np.minimum(np.where(t > a1 - 12, r1, 999), np.where(t > a2 - 14, r2, 999)) - LAM_L, e1


# onde cada rebite está pintado (o relevo da Meshy caía um centímetro ao lado): na cúpula e na gola
REBITES = ((.1678, -.0960, 1.5218), (-.1635, -.0974, 1.5218), (.1642, .1555, 1.5232), (-.1630, .1558, 1.5242)), ((.0796, -.0893, 1.5452), (-.0794, -.0887, 1.5468), (.1248, -.0459, 1.5813), (-.1286, -.0420, 1.5835), (.0002, -.1223, 1.5110))
RET_LAMINA, RET_REBITE, RET_CAMISA = (.925, .04, .05, .82), (.940, .930, .013), (.965, .90, .02, .06)        # na metade vazia da textura, ao lado do rosto: canto e lados; centro e raio; canto e lados


def laminas(o, ro):
    """O braço atravessava as lâminas de baixo, que dobravam com ele. A cúpula fica; as duas lâminas nascem de novo, lisas, com espessura e
    continuando por baixo da peça de cima; debaixo do metal a pele recua. Cada rebite passa a ser um disco só, no lugar da pintura."""
    import bmesh
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    me = o.data; P = le(o)[0]; n = len(P); T0 = np.array([q.vertices[:] for q in me.polygons]); E = np.concatenate([T0[:, [0, 1]], T0[:, [1, 2]]]); bm = bmesh.new(); bm.from_mesh(me); bv = list(bm.verts); bm.verts.ensure_lookup_table(); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify(); peito = o.vertex_groups['Spine'].index; todos = ligados(n, E, np.ones(n, bool)); corpo = np.zeros(n, bool); corpo[todos[0]] = True; sob = perto_de(P, SOLTA['sob']); Q = P.copy(); apaga = set(); novos = []; SOLTA['placas'] = []; info = []
    def poe(V, F, uv, nome):
        vs = [bm.verts.new(p) for p in V]
        for v in vs: v[dl][peito] = 1.
        for q in F: g = bm.faces.new([vs[i] for i in q]); g.smooth = True; g.material_index = 0
        SOLTA['placas'].append((nome, V, uv)); return vs
    for l, ing, sg in (('E', 'Left', 1), ('D', 'Right', -1)):
        ex = eixos_braco(*(np.array(ro.data.bones[ing + k].head_local) for k in ('Arm', 'ForeArm'))); t, fi, p = cilindro(P, ex); casca = perto_de(P, SOLTA[l]) & ~corpo & ~sob; casca = next(k for k in todos[1:] if casca[k].mean() > .8 and len(k) > 200); c = np.zeros(n, bool); c[casca] = True
        aro_c = curva(ARO, fi) - (4 if sg < 0 else 0); oco = np.interp(fi, FI, (118, 104, 95, 83, 75, 83, 95, 104, 118)); lam = c & (np.abs(fi) < 128) & ((t > aro_c + 6) | (t > aro_c - 12) & (p < oco)); cup = c & ~lam
        # os rebites de antes, em relevo, saem
        for k in todos[1:]:
            q = P[k].mean(0)
            if len(k) < 40 and q[0] * sg > .145 and np.linalg.norm(q - ex[0]) < .16: apaga |= set(k.tolist())
        # a borda que fica na cúpula ganha a sua dobra para dentro, em duas voltas: é o avesso que se vê com o braço erguido
        apaga |= set(np.where(lam)[0].tolist()); tri = np.array([[v.index for v in g.verts] for g in bm.faces]); so = tri[cup[tri].all(1)]; a = np.sort(np.concatenate([so[:, [0, 1]], so[:, [1, 2]], so[:, [2, 0]]]), 1); u, ct = np.unique(a, axis=0, return_counts=True); mist = tri[c[tri].any(1) & lam[tri].any(1)]; b = np.sort(np.concatenate([mist[:, [0, 1]], mist[:, [1, 2]], mist[:, [2, 0]]]), 1); velha = set(map(tuple, b.tolist())); borda = [tuple(x) for x in u[ct == 1].tolist() if tuple(x) in velha]; ori = {(q[i], q[(i + 1) % 3]) for q in so.tolist() for i in range(3)}; vb = sorted({i for x in borda for i in x})
        # e a beirada fica lisa: cada vértice vai para a média dos dois vizinhos da borda
        viz = {i: [x[0] if x[1] == i else x[1] for x in borda if i in x] for i in vb}
        for _ in range(3): R = {i: Q[i] * .5 + .25 * (Q[viz[i][0]] + Q[viz[i][1]]) for i in vb if len(viz[i]) == 2}; [Q.__setitem__(i, x) for i, x in R.items()]
        arv = BVHTree.FromPolygons(P.tolist(), so.tolist()); anel = {}; tb, fb, pb = cilindro(Q[vb], ex)
        for i, t_, f_, p_ in zip(vb, tb, fb, pb):
            volta = []
            for dt, folga_, vira in ((1.5, 4.5, 3.), (24., 5., 13.)):        # nos cantos, onde a borda sobe, para dentro é para o meio da peça
                w = do_cilindro(np.array(t_ - dt), np.array(f_ - np.sign(f_) * vira * suave(65, 100, abs(f_))), np.array(1.), ex); e = ex[0] + ex[1] * ((w - ex[0]) @ ex[1]); d = w - e; d /= np.linalg.norm(d); h = arv.ray_cast(Vector(e), Vector(d))[3]; r = min(p_ - 5., (h or 9.) * 1000 - folga_) if dt > 2 else p_ - folga_; volta.append(e + d * r / 1000)
            anel[i] = [bm.verts.new(x) for x in volta]; [v[dl].__setitem__(peito, 1.) for v in anel[i]]; SOLTA['placas'].append(('cupula' + l, np.array(volta), None))
        uvv = {}
        for g in bm.faces:
            for x in g.loops:
                if x.vert.index in anel: uvv[x.vert.index] = x[ul].uv.copy()
        SOLTA.setdefault('forro', []).extend(uvv.values())
        for a, b in borda:
            if (a, b) not in ori: a, b = b, a
            for q in ((bv[b], bv[a], anel[a][0], anel[b][0]), (anel[b][0], anel[a][0], anel[a][1], anel[b][1])):
                for z in ((0, 1, 2), (0, 2, 3)):
                    g = bm.faces.new([q[i] for i in z]); g.smooth = True
                    for x in g.loops: x[ul].uv = uvv[a]
        SOLTA['placas'].append(('cupula' + l, Q[cup], None))
        # a pele e o ombro de pano recuam até 8 mm por dentro das lâminas; do lado do sovaco e abaixo delas, nada muda
        lim, fim = folga(t, fi); k = corpo & (np.linalg.norm(P - ex[0], axis=1) < .24) & (np.abs(fi) < 125) & (P[:, 0] * sg > .12); f = suave(120, 98, np.abs(fi)) * suave(fim + 22, fim - 4, t) * k; tira = np.maximum(p - (lim - 8), 0) * f; k = tira > .01; Q[k] = do_cilindro(t[k], fi[k], p[k] - tira[k], ex)
        for j in (0, 1):
            V, F, uv = lamina(j, ex); poe(V, F, uv, 'lamina%d%s' % (j, l)); fora = BVHTree.FromPolygons(V.tolist(), F.tolist())
            for lado in (-1, 1):        # um rebite em cada ponta
                f_ = np.array(lado * (PONTA[j] - 13.)); t_ = curva(FIM[j], f_) - 21; w = do_cilindro(t_, f_, np.array(130.), ex); e = ex[0] + ex[1] * ((w - ex[0]) @ ex[1]); h = fora.ray_cast(Vector(w), Vector(e - w)); V2, F2, uv2 = rebite(np.array(h[0]), np.sign(np.dot(h[1], w - e)) * np.array(h[1]), 4.8, 2.6); poe(V2, F2, uv2, 'lamina%d%s*' % (j, l))
        info.append((int(cup.sum()), int(lam.sum()), len(borda), round(float(tira.max()), 1)))
    arv = BVHTree.FromBMesh(bm)
    for k in todos[1:]:        # a gola também tinha o relevo ao lado da pintura
        q = P[k].mean(0)
        if len(k) < 40 and any(np.linalg.norm(q - c) < .020 for c in REBITES[1]): apaga |= set(k.tolist())
    livre = BVHTree.FromPolygons(P.tolist(), [[v.index for v in g.verts] for g in bm.faces if all(v.index < n and v.index not in apaga for v in g.verts)] )
    for grupo, r, h in ((0, 6.2, 3.2), (1, 5.4, 2.8)):
        for c in REBITES[grupo]: q, m, _, _ = livre.find_nearest(Vector(c)); V, F, uv = rebite(np.array(q), np.array(m), r, h); poe(V, F, uv, ('gola' if grupo else 'cupula' + 'DE'[c[0] > 0]) + '*')
    for i in np.where(np.abs(Q - P).max(1) > 1e-7)[0]: bv[i].co = Q[i]
    SOLTA['sob'] = Q[sob].astype(np.float32); bmesh.ops.delete(bm, geom=[bv[i] for i in apaga], context='VERTS'); bmesh.ops.delete(bm, geom=[a for a in bm.edges if not a.link_faces], context='EDGES'); bm.to_mesh(me); bm.free(); me.update()
    for l in 'ED': SOLTA[l] = np.concatenate([V for nome, V, _ in SOLTA['placas'] if nome.rstrip('*').endswith(l) and nome[0] != 'g']).astype(np.float32)
    SOLTA['gola'] = np.concatenate([V for nome, V, _ in SOLTA['placas'] if nome[0] == 'g']).astype(np.float32); print('[rep] jorge lâminas (cúpula, saem, borda, pele recua mm):', info, 'vértices', n, '->', len(me.vertices))


def canto_gola(P, a, b):
    """0 a 1 na ponta da gola e no pano dela, a caminho do ombro; cada rebite da ponta vai inteiro, com o valor do seu centro."""
    X = np.array(P, float).reshape(-1, 3)
    for r in REBITES[1]:
        for q in (np.array(r), np.array(r) - (0, 0, .012)): X[np.linalg.norm(X - q, axis=1) < .0085] = r
    return suave(a, b, np.abs(X[:, 0])) * suave(1.50, 1.535, X[:, 2]) * (X[:, 2] < 1.66) * (np.abs(X[:, 0]) < .215), X


def mergulha(P):
    """A cúpula é rígida e desce com o braço para trás: a ponta da gola, quase toda debaixo dela, furava o metal ao andar. Ela passa mais fundo."""
    P = np.array(P, float).reshape(-1, 3); f, X = canto_gola(P, .085, .125); f = f * suave(.215, .17, np.abs(X[:, 0])); P[:, 2] -= .012 * f; P[:, 1] -= np.sign(X[:, 1] - .033) * .006 * f * suave(.03, .07, np.abs(X[:, 1] - .033)); return P


def afunda_gola(o):
    P = le(o)[0]; metal = [V for nome, V, _ in SOLTA['placas'] if nome[0] != 'g']; k = ~perto_de(P, np.concatenate(metal + [SOLTA['E'], SOLTA['D']])); Q = P.copy(); Q[k] = mergulha(P[k]); assenta(o, Q)
    for nome in ('sob', 'beiraE', 'beiraD', 'gola', 'camisa', 'forma'): SOLTA[nome] = mergulha(SOLTA[nome]).astype(np.float32)
    SOLTA['placas'] = [(nome, mergulha(V) if nome[0] == 'g' else V, u) for nome, V, u in SOLTA['placas']]


def camisa(o, gola, Q):
    """Dentro da gola, pele e pano se cruzavam em dentes: a emenda da malha sobe e desce em volta do pescoço. Entra a gola de uma camisa por
    baixo: um rolinho encostado na pele, numa linha só, e o pano que vai dele até o metal por cima do vale que ficava à mostra."""
    import bmesh
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    me = o.data; P = le(o)[0]; F = [p.vertices[:] for p in me.polygons]; arv = BVHTree.FromPolygons(P.tolist(), F); A = np.arange(-180, 180, 7.5); G = Q[gola]; ag = angulo(G); rg = np.hypot(G[:, 0], G[:, 1] - .012); volta = lambda v, n: [v := (np.roll(v, 1) + 2 * v + np.roll(v, -1)) / 4 for _ in range(n)][-1]
    z = volta(aro(Q, gola)(A) - .013 - .003 * suave(60, 20, np.abs(A)), 2); dr = np.stack([np.sin(np.radians(A)), -np.cos(np.radians(A)), 0 * A], 1); r = np.zeros(len(A)); w = np.zeros(len(A))
    for i in range(len(A)):
        h = [arv.ray_cast(Vector((0, .012, z[i] + dz)), Vector(dr[i]))[3] for dz in (-.004, 0, .004)]; r[i] = np.median([k for k in h if k]); p = (np.abs((ag - A[i] + 180) % 360 - 180) < 9) & (np.abs(G[:, 2] - z[i]) < .014) & (rg > r[i] + .002); w[i] = np.percentile(rg[p], 12) if p.any() else r[i] + .02
    r, w = volta(r, 2), volta(np.maximum(w, r + .006), 1); L = []
    for a, b, t in ((-.0040, -.009, 0), (.0012, -.0006, 0), (.0030, .0002, 0), (.0046, -.0010, 0), (.0052, -.0026, 0), (.0040, -.0042, .5), (.0050, -.0056, 1)): R = r + a if t == 0 else r + (w - r) * t + (a if t == 1 else 0); L.append(np.array((0, .012, 0)) + dr * R[:, None] + np.stack([0 * z, 0 * z, z + b], 1))
    # o vale recolhe para baixo e para junto do pescoço, debaixo do pano
    gira = lambda v, a: np.interp(a, np.append(A, 180.), np.append(v, v[0])); a = angulo(P); rp = np.hypot(P[:, 0], P[:, 1] - .012); k = (rp > gira(r, a) + .0015) & (rp < gira(r + (w - r) * .72, a)) & (P[:, 2] > gira(z, a) - .034) & (P[:, 2] < gira(z, a) + .016); P[k, 2] = np.minimum(P[k, 2], gira(z, a[k]) - .020); baixa = ~k & (rp > gira(r, a) - .003) & (rp < gira(r + (w - r) * .72, a)) & (P[:, 2] < gira(z, a) - .001) & (P[:, 2] > gira(z, a) - .034); P[baixa, 2] -= .004; novo = (gira(r, a) - .002)[k]; P[k, :2] = (0, .012) + (P[k, :2] - (0, .012)) * (novo / rp[k])[:, None]; assenta(o, P)
    m = len(A); V = np.concatenate(L); T = []
    for i in range(len(L) - 1):
        for j in range(m): q = (j + 1) % m; T += [(i * m + j, i * m + m + q, i * m + q), (i * m + j, i * m + m + j, i * m + m + q)]
    g = np.cross(V[T[4 * m][1]] - V[T[4 * m][0]], V[T[4 * m][2]] - V[T[4 * m][0]]); T = [q[::-1] for q in T] if g[2] < 0 else T
    bm = bmesh.new(); bm.from_mesh(me); dl = bm.verts.layers.deform.verify(); vs = [bm.verts.new(p) for p in V]; peito = o.vertex_groups['Spine'].index
    for v in vs: v[dl][peito] = 1.
    for q in T: bm.faces.new([vs[i] for i in q]).smooth = True
    bm.to_mesh(me); bm.free(); me.update(); SOLTA['camisa'] = V.astype(np.float32); SOLTA['pano'] = np.repeat((0., .18, .30, .42, .55, .8, 1.), m); SOLTA['linha'] = (A, z, r); print('[rep] jorge gola da camisa: altura', z.min().round(4), z.max().round(4), 'pescoço', r.min().round(4), r.max().round(4), 'até o metal mm', ((w - r) * 1000).min().round(1), ((w - r) * 1000).max().round(1), 'desceram', int(k.sum()))


# ------------------------------------------------------------------------------------------------ colar
RET_FERRO, RET_MADEIRA, FAIXA_COLAR = (.10, .30), (.46, .20), (.9815, .9965)        # na beirada vazia da textura: base e altura de cada rampa, do escuro ao brilho; e de onde a onde em x
LUZ_COLAR = np.array((-.36, -.58, .73))
PASSO, ELO, ELO_DE_LADO, ARAME = 12.2, (17.4, 11.0), (16.6, 8.4), 1.40        # mm: distância entre os elos, comprimento e largura do que está deitado e do que está de lado, meio arame


def uv_colar(v, madeira=False): b, h = RET_MADEIRA if madeira else RET_FERRO; v = np.asarray(v, float); return np.stack([np.full(v.shape, sum(FAIXA_COLAR) / 2), b + h * np.clip(v, .01, .99)], -1)


def claro(N): return .5 + .5 * (N @ (LUZ_COLAR / np.linalg.norm(LUZ_COLAR)))


def argola(centro, t, b, n, comp, larg, arame, voltas=12, quinas=4):
    """Um elo: arame de poucas quinas em volta de um caminho oval. Eixos: t ao longo, b de lado, n para fora."""
    a = np.linspace(0, 2 * np.pi, voltas, endpoint=False) + np.pi / voltas; e = lambda x: np.sign(x) * np.abs(x) ** .80; p = np.stack([(comp / 2 - arame) * e(np.cos(a)), (larg / 2 - arame) * e(np.sin(a))], 1); d = np.roll(p, -1, 0) - np.roll(p, 1, 0); d /= np.linalg.norm(d, axis=1)[:, None]; fora = np.stack([d[:, 1], -d[:, 0]], 1); V, Nn = [], []
    for g in range(quinas): c, s = np.cos((g + .25 * (4 - quinas)) * 2 * np.pi / quinas), np.sin((g + .25 * (4 - quinas)) * 2 * np.pi / quinas); m = fora[:, :1] * t + fora[:, 1:] * b; q = m * c + n * s; V.append(centro + (p[:, :1] * t + p[:, 1:] * b + arame * q) / 1000); Nn.append(q)
    V, Nn = np.concatenate(V), np.concatenate(Nn); T = []
    for g in range(quinas):
        for j in range(voltas): k, h = (j + 1) % voltas, (g + 1) % quinas; T += [(g * voltas + j, g * voltas + k, h * voltas + k), (g * voltas + j, h * voltas + k, h * voltas + j)]
    T = np.array(T); g = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); T = T if (g * Nn[T].mean(1)).sum() > 0 else T[:, ::-1]; v = np.clip(claro(Nn) * 1.12 - .08 - .22 * (Nn @ n < -.5), 0, 1); return V, T, uv_colar(v)[T]


def chapa(pol, eixos, alto, chanfro, claro_de, madeira=False):
    """Uma chapa recortada, com a quina da frente chanfrada. pol em mm (direita, para cima), em qualquer sentido; eixos: origem, direita, para cima, para fora; fundo aberto."""
    from mathutils import Vector
    from mathutils.geometry import tessellate_polygon
    o, r, u, n = eixos; pol = np.array(pol, float); area = (pol[:, 0] * np.roll(pol[:, 1], -1) - np.roll(pol[:, 0], -1) * pol[:, 1]).sum(); pol = pol if area > 0 else pol[::-1]; m = len(pol); a = pol - np.roll(pol, 1, 0); b = np.roll(pol, -1, 0) - pol; f = lambda e: np.stack([e[:, 1], -e[:, 0]], 1) / (np.linalg.norm(e, axis=1)[:, None] + 1e-9); w = f(a) + f(b); w /= np.maximum((w * f(a)).sum(1), .55)[:, None]; dentro = pol - w * chanfro
    P3 = lambda q, h: o + (q[:, :1] * r + q[:, 1:] * u + h * n) / 1000; V = np.concatenate([P3(pol, 0.), P3(pol, alto - chanfro), P3(dentro, alto)]); T, C = [], []; lado = f(b); L3 = lado[:, :1] * r + lado[:, 1:] * u; c0, c1 = claro(L3) * .55, np.clip((claro(L3 * .72 + n * .69) - .5) * 1.5 + .52, .1, .97)
    for j in range(m):
        k = (j + 1) % m
        for i, c in ((0, c0[j]), (1, c1[j])): T += [(i * m + j, i * m + k, i * m + m + k), (i * m + j, i * m + m + k, i * m + m + j)]; C += [(c,) * 3] * 2
    alt = lambda q: claro_de((q[1] - pol[:, 1].min()) / np.ptp(pol[:, 1]))
    for t in tessellate_polygon([[Vector((*q, 0)) for q in dentro]]): t = t if np.cross(dentro[t[1]] - dentro[t[0]], dentro[t[2]] - dentro[t[0]]) > 0 else t[::-1]; T.append(tuple(2 * m + i for i in t)); C.append(tuple(alt(dentro[i]) for i in t))
    return V, np.array(T), uv_colar(np.array(C), madeira)


def torno(eixos, perfil, lados=8, achata=1.):
    """Uma peça torneada ao longo da direita. perfil: (posição, raio) em mm."""
    o, r, u, n = eixos; a = np.arange(lados) * 2 * np.pi / lados + np.pi / lados; V, T, C = [], [], []; R = np.cos(a)[:, None] * u + np.sin(a)[:, None] * n
    for x, q in perfil: V.append(o + (x * r + q * R * np.where(np.abs(np.sin(a)) > 9, achata, 1)[:, None]) / 1000)
    V = np.concatenate(V + [[o + perfil[0][0] * r / 1000], [o + perfil[-1][0] * r / 1000]]); m = len(perfil)
    for i in range(m - 1):
        s = (perfil[i][1] - perfil[i + 1][1]) / (abs(perfil[i + 1][0] - perfil[i][0]) + 1e-6)
        for j in range(lados):
            k = (j + 1) % lados; f = R[j] + R[k]; f = f / np.linalg.norm(f) + np.clip(s, -3, 3) * r; c = claro(f / np.linalg.norm(f)); T += [(i * lados + j, i * lados + k, i * lados + lados + k), (i * lados + j, i * lados + lados + k, i * lados + lados + j)]; C += [(c,) * 3] * 2
    for i, p, s in ((0, m * lados, -1), (m - 1, m * lados + 1, 1)):
        for j in range(lados): T.append((i * lados + j, i * lados + (j + 1) % lados, p)); C.append((claro(s * r),) * 3)
    T, C = np.array(T), np.array(C); g = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); vira = (g * (V[T].mean(1) - V.mean(0))).sum(1) < 0; vira[:-2 * lados] = (g[:-2 * lados] * ((V[T].mean(1) - o) - ((V[T].mean(1) - o) @ r)[:, None] * r)[:-2 * lados]).sum(1) < 0; T[vira] = T[vira][:, ::-1]; return V, T, uv_colar(np.clip(C, 0, 1))


def chave(L, R, g, h):
    """Contorno de uma chave de boca pendurada pelo cabo: comprimento, raio da cabeça, meia boca e meio cabo."""
    d = ((h * .8, 0), (h, -1.5), (h, -(L - 1.95 * R)), (h * 1.5, -(L - 1.72 * R)), (R * .82, -(L - 1.36 * R)), (R, -(L - .92 * R)), (R * .98, -(L - .42 * R)), (R * .80, -(L - .02 * R)), (g + .5, -L), (g, -(L - .30 * R)), (g, -(L - .72 * R)), (g * .62, -(L - .98 * R))); return list(d) + [(0, -(L - 1.06 * R))] + [(-x, y) for x, y in d[::-1]]


def colar_pecas(tunica, tudo, peito, leve=False):
    """As peças do colar, pousadas na túnica: (nome, vértices, faces, uv por canto). tunica, tudo e peito: BVHTree do pano, do pano com correia e fivela, e do alto do peito com a gola; leve: com menos triângulos, para a versão de longe."""
    from mathutils import Vector
    # a corrente é uma catenária vista de frente; cada ponta fica presa por um pino na beirada da gola
    k = .055; meia, fundo, sobe = .0970, 1.4475, .0755 / ((np.cosh(.085 / k) - 1) * k); x = np.linspace(-meia, meia, 741); z = fundo + (np.cosh(x / k) - 1) * k * sobe
    def toca(x, z): h = tunica.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)), 1.1); return (h[0].y, h[1]) if h[0] is not None else None
    def alisa(v, n): q = np.exp(-(np.arange(-3 * n, 3 * n + 1) / n) ** 2 / 2); q /= q.sum(); return np.convolve(np.concatenate([2 * v[0] - v[3 * n:0:-1], v, 2 * v[-1] - v[-2:-3 * n - 2:-1]]), q, 'valid')
    H = [toca(a, b) for a, b in zip(x, z)]; 
    for i in np.where(np.abs(x) > .070)[0]:        # perto das pontas ela sobe na beirada do metal
        h = peito.ray_cast(Vector((x[i], -1, z[i])), Vector((0, 1, 0)), 1.1); H[i] = (h[0].y, h[1]) if h[0] is not None else H[i]
    ok = np.array([h is not None for h in H]); y = np.interp(x, x[ok], [h[0] for h in H if h])
    N = np.stack([np.interp(x, x[ok], [h[1][i] for h in H if h]) for i in range(3)], 1); N = np.stack([alisa(N[:, i], 22) for i in range(3)], 1); N /= np.linalg.norm(N, axis=1)[:, None]; y = np.minimum(alisa(y, 14), y); C = np.stack([x, y, z], 1); s = np.append(0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))) * 1000; s -= np.interp(0, x, s); P = []; onde = {}
    em = lambda V, q: np.array([np.interp(q, s, V[:, i]) for i in range(3)])
    fim = int(s[-1] // PASSO) // 2 * 2; print('[rep] jorge corrente: arco', s[-1].round(1), 'elos de cada lado', fim)
    for i in range(-fim, fim + 1):
        q = i * PASSO; t = em(C, q + 3) - em(C, q - 3); t /= np.linalg.norm(t); n = em(N, q); n -= t * (n @ t); n /= np.linalg.norm(n); b = np.cross(n, t); de_lado = i % 2; f = np.radians(58 if i > 0 else -58) * de_lado; c = em(C, q) + n * (6.0 if de_lado else 4.5) / 1000; onde[i] = (c, n)
        if abs(i) == fim:        # o último assenta no metal: o plano da chapa debaixo dele
            g = [peito.ray_cast(Vector((c[0] + t[0] * np.sign(i) * .006 + a, -1, c[2] + t[2] * np.sign(i) * .006 + e)), Vector((0, 1, 0)), 1.1)[0] for a in (-.004, 0, .004) for e in (-.004, 0, .004)]; g = np.array([a[:] for a in g if a is not None]); m = g.mean(0); n = np.linalg.svd(g - m)[2][2]; n = n if n[1] < 0 else -n; t = t - n * (t @ n); t /= np.linalg.norm(t); b = np.cross(n, t); c = np.array((c[0], m[1] - (n[0] * (c[0] - m[0]) + n[2] * (c[2] - m[2])) / n[1], c[2])) + n * .0028
        V, T, uv = argola(c, t, b * np.cos(f) + n * np.sin(f), n * np.cos(f) - b * np.sin(f), *(ELO_DE_LADO if de_lado else ELO), ARAME, *((8, 3) if leve else (12, 4)))
        P.append(('elo%d' % i, V, T, uv))
        if abs(i) == fim: c = c - n * .0028 + t * np.sign(i) * .0048; P.append(('pino%d' % np.sign(i), *torno((c, n, t, b), ((-5, 2.), (4.6, 2.), (4.8, 4.3), (5.8, 4.), (6.7, 2.7), (7.2, .7)), 6 if leve else 10)))
    # as três ferramentas da arte: uma chave pequena, o martelo de cabo de pau e a chave grande
    for nome, i, dx, comp, gira in (('chaveD', -3, .0, 33., 7.), ('martelo', 0, .0045, 39., 2.), ('chaveE', 3, .001, 50., -4.)):
        c, n = onde[i]; g = np.radians(gira); a = c + (dx, 0, -.0060); f = a + np.array((np.sin(g), 0, -np.cos(g))) * comp / 1000; pa, pf = toca(a[0], a[2]), toca(f[0], f[2]); a, f = np.array((a[0], pa[0], a[2])), np.array((f[0], pf[0], f[2])); u = a - f; u /= np.linalg.norm(u); n = np.array(pa[1]) + np.array(pf[1]); n -= u * (n @ u); n /= np.linalg.norm(n); r = np.cross(u, n) * -1; r = r if r[0] > 0 else -r; ex = (a, r, u, n)
        anel = argola(a + (u * 1.6 + n * 3.4) / 1000, u, r, n, 9.6, 8.6, 1.15, *((6, 3) if leve else (10, 4)))
        if nome == 'martelo':
            cabo = [(2.0, -1), (2.4, -8), (2.2, -15), (2.7, -25), (2.9, -33), (-2.9, -33), (-2.7, -25), (-2.2, -15), (-2.4, -8), (-2.0, -1)]; pecas = [chapa(cabo, (a + n * .0024, r, u, n), 4.6, 1.3, lambda h: .52 + .20 * h, True), torno((a + (u * -34.5 + n * 5.2) / 1000, r, u, n), ((-14, 4.2), (-13.2, 5.0), (-8.6, 5.0), (-7.4, 3.9), (-4.6, 3.9), (-3.6, 4.9), (4.2, 4.9), (6.2, 4.3), (12.2, 2.9), (14, 1.9)))]
        else: pecas = [chapa(chave(comp, *((7.2, 3.1, 1.9) if nome == 'chaveD' else (8.8, 3.7, 2.3))), ex, 4.4, 1.0, lambda h: .60 + .26 * np.cos(h * 7.5) ** 2)]
        pecas.append(anel); V = np.concatenate([p[0] for p in pecas]); ini = np.cumsum([0] + [len(p[0]) for p in pecas]); T = np.concatenate([p[1] + j for p, j in zip(pecas, ini)]); uv = np.concatenate([p[2] for p in pecas])
        vao = [.05 - h[3] for h in (tudo.ray_cast(Vector(q + n * .05), Vector(-n), .12) for q in V) if h[3] is not None]; V = V + n * max(.0032 - min(vao), -.001); P.append((nome, V, T, uv))
    return P


def velho_colar(P, F, c):
    """As lascas chapadas de antes: um cordão liso e três ferramentas escuras, todas pecinhas soltas à frente do peito."""
    E = np.concatenate([F[:, [0, 1]], F[:, [1, 2]]]); fora = [k for k in ligados(len(P), E, np.ones(len(P), bool))[1:] if len(k) < 70 and abs(P[k, 0].mean()) < .06 and 1.39 < P[k, 2].mean() < 1.50 and P[k, 1].mean() < -.10 and c[k].sum(1).mean() < 1.15 and np.ptp(c[k].mean(0)) < .08]; return fora


def martelo_velho(P, F, c):
    """A cabeça do martelo de antes era uma peça só com a fivela: cada ponto dela e o ponto da borda, na fivela ou na correia, em que ela se recolhe."""
    m = (P[:, 0] > -.0125 - .0045 * (P[:, 2] > 1.392)) & (P[:, 0] < .035) & (P[:, 2] > 1.370) & (P[:, 2] < 1.412) & (P[:, 1] < -.13) & (c.sum(1) < 1.10) & (np.ptp(c, axis=1) < .07); f = F[m[F].any(1)]; borda = np.setdiff1d(np.unique(f), np.where(m)[0]); m = np.where(m)[0]; alvo = borda[np.argmin(((P[borda] - (-.0192, -.1653, 1.3872)) ** 2).sum(1))] if len(borda) else 0; return {int(i): int(alvo) for i in m} if len(borda) else {}


def colar(o, px):
    """A corrente de ferramentas em malha de verdade, no lugar das lascas; e onde ela está, para a sombra e os pesos."""
    import bmesh
    from mathutils.bvhtree import BVHTree
    me = o.data; P = le(o)[0]; F = np.array([q.vertices[:] for q in me.polygons]); c = cor_de(o, px); fora = velho_colar(P, F, c); corpo = np.zeros(len(P), bool); corpo[ligados(len(P), np.concatenate([F[:, [0, 1]], F[:, [1, 2]]]), np.ones(len(P), bool))[0]] = True; azul = tintas(c)[1] & corpo; C = P[F].mean(1); perto = (np.abs(C[:, 0]) < .14) & (C[:, 2] > 1.30) & (C[:, 2] < 1.60) & (C[:, 1] < 0)
    pano, tudo = BVHTree.FromPolygons(P.tolist(), F[azul[F].all(1) & perto].tolist()), BVHTree.FromPolygons(P.tolist(), F[corpo[F].all(1) & perto & (C[:, 2] < 1.47)].tolist()); alto = F[corpo[F].all(1) & perto & (C[:, 2] > 1.46)]; alto_ = BVHTree.FromPolygons(P.tolist(), alto.tolist()); pecas, SOLTA['colar_leve'] = (colar_pecas(pano, tudo, alto_, q) for q in (False, True)); bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); soltas = {int(i) for k in fora for i in k}; junta = {bm.verts[a]: bm.verts[b] for a, b in martelo_velho(P, F[corpo[F].all(1)], c).items() if a not in soltas}; fora_ = [bm.verts[i] for k in fora for i in k]; bmesh.ops.weld_verts(bm, targetmap=junta); bmesh.ops.delete(bm, geom=fora_, context='VERTS'); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify(); peito = o.vertex_groups['Spine'].index
    for _, V, T, uv in pecas:
        vs = [bm.verts.new(p) for p in V]
        for v in vs: v[dl][peito] = 1.
        for t, q in zip(T.tolist(), uv):
            f = bm.faces.new([vs[i] for i in t]); f.smooth = True; f.material_index = 0
            for l, w in zip(f.loops, q): l[ul].uv = (w[0] * 2, w[1])        # a metade nova da textura ainda não existe: mor_face.py divide por dois
    bm.to_mesh(me); bm.free(); me.update(); SOLTA['lascas'] = np.concatenate([P[k] for k in fora] + [P[list(martelo_velho(P, F[corpo[F].all(1)], c))]]); SOLTA['colar'] = [(nome, V.astype(np.float32)) for nome, V, _, _ in pecas]; print('[rep] jorge colar: lascas fora', [len(k) for k in fora], 'martelo recolhido', len(junta), 'elos', sum(q[0][:3] == 'elo' for q in pecas), 'triângulos', sum(len(q[2]) for q in pecas))


def limpa_peito(o, px):
    """Debaixo das lascas a túnica guardava riscos da sombra delas: ali a cor volta a ser a do pano em volta."""
    H, W = px.shape[:2]; me = o.data; P = le(o)[0]; F = np.array([q.vertices[:] for q in me.polygons]); C = P[F].mean(1); f = np.where((np.abs(C[:, 0]) < .13) & (C[:, 2] > 1.35) & (C[:, 2] < 1.57) & (C[:, 1] < -.05) & ~perto_de(P, np.concatenate([V for _, V in SOLTA['colar']]))[F].any(1))[0]; R = raster(o, W, H, f); i, j = R[:, 0].astype(int), R[:, 1].astype(int); c = px[i, j, :3]; azul = (c[:, 2] > 1.25 * c[:, 0]) & (c.sum(1) > .5); gx, gz = np.round((R[:, 2] + .13) * 1000).astype(int).clip(0, 259), np.round((R[:, 4] - 1.35) * 1000).astype(int).clip(0, 219)
    Q = SOLTA['lascas']; from mathutils.kdtree import KDTree
    t = KDTree(len(Q)); [t.insert(q, k) for k, q in enumerate(Q.tolist())]; t.balance(); d = np.array([min(t.find((q[0], q[1], q[2]))[2], t.find((q[0] - .006, q[1], q[2] + .004))[2]) for q in R[:, 2:5].tolist()]); w = suave(.0125, .0075, d) * suave(1.379, 1.389, R[:, 4]); junto = (j > 1040 * W // 4096) & (j < 1220 * W // 4096) & (R[:, 4] < 1.42); borrao = junto & (R[:, 2] > -.021) & (R[:, 2] < -.001) & (R[:, 4] > 1.3805) & (R[:, 4] < 1.401); bom = azul & ~borrao & (w < .01) & ((c.sum(1) > 1.45) | (R[:, 4] > 1.41)); S = np.zeros((220, 260, 3)); n = np.zeros((220, 260)); np.add.at(S, (gz[bom], gx[bom]), c[bom]); np.add.at(n, (gz[bom], gx[bom]), 1); cheio = n > 0; M = np.where(cheio[..., None], S / np.maximum(n, 1)[..., None], 0); m = cheio * 1.; B, q = M.copy(), m.copy()
    for _ in range(500):        # o pano em volta escorre para dentro da mancha
        B = (np.roll(B, 1, 0) + np.roll(B, -1, 0) + np.roll(B, 1, 1) + np.roll(B, -1, 1)) / 4; q = (np.roll(q, 1, 0) + np.roll(q, -1, 0) + np.roll(q, 1, 1) + np.roll(q, -1, 1)) / 4; B[cheio], q[cheio] = M[cheio], 1
    w = np.where(borrao, np.maximum(w, suave(1.3805, 1.3835, R[:, 4]) * suave(1.401, 1.397, R[:, 4]) * suave(-.001, -.004, R[:, 2])), w); ok = (w > 0) & (q[gz, gx] > 1e-3) & (azul | junto & (R[:, 2] > -.021)); novo = B[gz, gx] / np.maximum(q[gz, gx], 1e-6)[:, None]; px[i[ok], j[ok], :3] = c[ok] * (1 - w[ok])[:, None] + novo[ok] * w[ok][:, None]; print('[rep] jorge peito limpo', int((w[ok] > .5).sum()), 'texels')


def pinta_barra(o, px):
    """Por baixo, a barra branca da aba de trás virava azul de forro nos dois cantos, e com a perna à frente isso aparecia nela como um remendo."""
    H, W = px.shape[:2]; me = o.data; P = le(o)[0]; F = np.array([q.vertices[:] for q in me.polygons]); C = P[F].mean(1); n = np.array([q.normal[:] for q in me.polygons]); R = raster(o, W, H, np.where((n[:, 2] < -.8) & (C[:, 1] > .142) & (C[:, 1] < .17) & (np.abs(C[:, 0]) < .11) & (C[:, 2] > .640) & (C[:, 2] < .672))[0]); i, j = R[:, 0].astype(int), R[:, 1].astype(int); c = px[i, j, :3]; branco = c[:, 2] < 1.15 * c[:, 0]
    if branco.any(): px[i[~branco], j[~branco], :3] = np.median(c[branco], axis=0) * .92
    print('[rep] jorge barra de trás por baixo', int((~branco).sum()), 'texels de', len(c))


def pinta_colar(o, px):
    """As rampas do ferro e da madeira, e a sombra que o colar deixa na túnica."""
    limpa_peito(o, px); H, W = px.shape[:2]; a, b = int((FAIXA_COLAR[0] - .003) * W), W
    for (base, alto), T, C in ((RET_FERRO, (0, .22, .50, .74, .88, 1), ((.115, .120, .150), (.250, .262, .310), (.480, .500, .560), (.690, .715, .780), (.900, .915, .955), (1., 1., 1.))), (RET_MADEIRA, (0, .4, .75, 1), ((.150, .085, .055), (.360, .215, .140), (.560, .360, .240), (.740, .520, .370)))):
        y = np.arange(int((base - .02) * H), int((base + alto + .02) * H)); t = np.clip((y / H - base) / alto, 0, 1); px[y[0]:y[-1] + 1, a:b, :3] = np.stack([np.interp(t, T, q) for q in np.array(C).T], 1)[:, None]
    from mathutils.kdtree import KDTree
    me = o.data; P = le(o)[0]; F = np.array([q.vertices[:] for q in me.polygons]); C = P[F].mean(1); corpo = np.zeros(len(P), bool); corpo[ligados(len(P), np.concatenate([F[:, [0, 1]], F[:, [1, 2]]]), np.ones(len(P), bool))[0]] = True; azul = tintas(cor_de(o, px))[1]; f = np.where(corpo[F].all(1) & azul[F].any(1) & (np.abs(C[:, 0]) < .12) & (C[:, 2] > 1.37) & (C[:, 2] < 1.56) & (C[:, 1] < -.05))[0]; R = raster(o, W, H, f); Q = np.concatenate([V for _, V in SOLTA['colar']]) + (.0012, 0, -.0030); t = KDTree(len(Q)); [t.insert(q, i) for i, q in enumerate(Q.tolist())]; t.balance(); d = np.array([t.find(q)[2] for q in R[:, 2:5].tolist()]); i, j = R[:, 0].astype(int), R[:, 1].astype(int); w = suave(.0080, .0035, d)[:, None]; cor = px[i, j, :3].copy(); azulado = (cor[:, 2] > 1.2 * cor[:, 0])[:, None]; px[i, j, :3] = np.where(azulado, cor * (1 - w * np.array((.40, .34, .24))), cor); print('[rep] jorge sombra do colar', int((w > .5).sum()), 'texels')


def colar_de_longe():
    """A simplificação comia os elos e deixava cacos. Na primeira versão de longe o colar entra de novo, com menos triângulos; na segunda ele já mede um ponto na tela, e basta a sombra pintada."""
    import bmesh
    for q in [a for a in bpy.data.objects if a.type == 'MESH' and a.name.endswith(('_lod1', '_lod2')) and 'boca' in a.data.uv_layers]:
        bm = bmesh.new(); bm.from_mesh(q.data); ul = bm.loops.layers.uv[q.data.uv_layers[0].name]; outras = [a for a in bm.loops.layers.uv.values() if a.name != ul.name]; velhas = [f for f in bm.faces if all(l[ul].uv.x > FAIXA_COLAR[0] - .002 and l[ul].uv.y < RET_MADEIRA[0] + RET_MADEIRA[1] + .01 for l in f.loops)]; vale = [velhas[0].loops[0][a].uv.copy() for a in outras] if velhas else []; n = len(velhas); mat = velhas[0].material_index if velhas else 0; bmesh.ops.delete(bm, geom=velhas, context='FACES')
        if q.name.endswith('_lod1') and vale:
            for _, V, T, uv in SOLTA['colar_leve']:
                vs = [bm.verts.new(p) for p in V]
                for t, w in zip(T.tolist(), uv):
                    f = bm.faces.new([vs[i] for i in t]); f.smooth = True; f.material_index = mat
                    for l, x in zip(f.loops, w):
                        l[ul].uv = x
                        for a, b in zip(outras, vale): l[a].uv = b
        bm.to_mesh(q.data); bm.free(); q.data.update(); print('[rep] jorge', q.name, 'colar: saem', n, 'faces, ficam', len(q.data.polygons), 'triângulos ao todo')


# ------------------------------------------------------------------------------------------------ cabelo de longe
def cabelo_calmo(o, px, lado=56, calma=1.):
    """A paleta do cabelo enche um quadrado de 294 texels cercado de pele: de meia distância um cacho inteiro cabe em três pontos da tela, a placa lia a textura
    reduzida e a pele em volta entrava nela em pontos alaranjados. A mesma paleta passa a caber em 40 texels no meio do quadrado, com a beirada dela estendida até a
    borda, e o claro e o escuro dos cachos se aproximam um pouco da cor do meio."""
    from feicoes import jorge as fj
    H, W = px.shape[:2]; n = fj.RAMPA + 24; x0 = W // 2; uv = np.array([l.uv[:] for l in o.data.uv_layers[0].data]); k = (uv[:, 0] > .5) & (uv[:, 0] < .5 + n / W) & (uv[:, 1] < n / H); q = (uv[k] * (W, H) - (x0 + 12, 12)) / fj.RAMPA; uv[k] = (np.clip(q, 0, 1) * lado + n / 2 - lado / 2 + (x0, 0)) / (W, H); o.data.uv_layers[0].data.foreach_set('uv', uv.astype(np.float32).ravel())
    antes = px[:n, x0:x0 + n, :3].copy(); i = (12 + np.clip((np.arange(n) + .5 - n / 2) / lado + .5, 0, 1) * fj.RAMPA).astype(int).clip(0, n - 1); a = (12 + np.clip(q, 0, 1) * fj.RAMPA).astype(int).clip(0, n - 1); meio = antes[a[:, 1], a[:, 0]].mean(0); px[:n, x0:x0 + n, :3] = meio + (antes[np.ix_(i, i)] - meio) * calma; print('[rep] jorge cabelo: cantos', int(k.sum()), 'cor do meio', meio.round(3))


def pinta_metal(o, px):
    """As lâminas e os rebites têm o seu pedaço da textura; e os rebites pintados na cúpula e na gola somem debaixo dos de relevo."""
    H, W = px.shape[:2]; me = o.data; P = le(o)[0]; F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2)
    lam = [(V, u) for nome, V, u in SOLTA['placas'] if u is not None and not nome.endswith('*')]; reb = [(V, u) for nome, V, u in SOLTA['placas'] if nome.endswith('*')]
    for peca, r in ((lam, lambda u: (RET_LAMINA[0] + RET_LAMINA[2] * u[:, 1] / 1.22, RET_LAMINA[1] + RET_LAMINA[3] * u[:, 0])), (reb, lambda u: (RET_REBITE[0] + RET_REBITE[2] * u[:, 0], RET_REBITE[1] + RET_REBITE[2] * W / H * u[:, 1]))):
        V = np.concatenate([a for a, _ in peca]); u = np.stack(r(np.concatenate([b for _, b in peca])), 1); g = perto_mais(P, V, np.column_stack([u, np.ones(len(u))])); k = g[F, 2].min(1) > 0; uv[k] = g[F[k]][:, :, :2]
    u = SOLTA['pano']; g = perto_mais(P, SOLTA['camisa'], np.column_stack([np.full(len(u), RET_CAMISA[0] + RET_CAMISA[2] / 2), RET_CAMISA[1] + RET_CAMISA[3] * u, np.ones(len(u))])); k = g[F, 2].min(1) > 0; uv[k] = g[F[k]][:, :, :2]
    me.uv_layers[0].data.foreach_set('uv', uv.astype(np.float32).ravel()); x0, x1 = int(RET_CAMISA[0] * W), int((RET_CAMISA[0] + RET_CAMISA[2]) * W); y0, y1 = int(RET_CAMISA[1] * H) - 8, int((RET_CAMISA[1] + RET_CAMISA[3]) * H) + 8; v = (np.arange(y0, y1) / H - RET_CAMISA[1]) / RET_CAMISA[3]; px[y0:y1, x0:x1, :3] = np.stack([np.interp(v, (0, .1, .25, .45, .6, 1), q) for q in ((.16, .26, .33, .25, .17, .12), (.24, .41, .50, .39, .27, .19), (.36, .60, .70, .56, .40, .29))], 1)[:, None]        # azul da túnica, mais fundo para dentro
    # a pintura velha dos rebites: a cor lisa da chapa em volta
    placa = perto_de(P, np.concatenate([V for nome, V, _ in SOLTA['placas'] if nome[:-1] == 'cupula'])); cores = []
    for c in REBITES[0] + REBITES[1]:
        c = mergulha(c)[0] if c in REBITES[1] else np.array(c); C = P[F].mean(1); f = np.where((np.linalg.norm(C - c, axis=1) < .045) & (uv[:, :, 0].max(1) < .5) & (placa[F].all(1) | (abs(c[0]) < .13)))[0]; R = raster(o, W, H, f); R = R[R[:, 6] > -.05]; i, j = R[:, 0].astype(int), R[:, 1].astype(int); q = R[:, 2:5] - c; d = np.linalg.norm(q, axis=1); cor = px[i, j, :3]; raio = .0115 if abs(c[0]) > .15 else .0125 if abs(c[0]) > .11 else .0095
        perto = (d > raio) & (d < raio + .005) & (cor[:, 2] > .9 * cor[:, 0]); G = lambda q: np.column_stack([np.ones(len(q)), q * 100]); e = np.where(perto)[0]
        for _ in range(4): co = np.linalg.lstsq(G(q[e]), cor[e], rcond=None)[0]; er = np.abs(G(q[e]) @ co - cor[e]).sum(1); e = e[er <= np.percentile(er, 85)]
        w = suave(raio + .0015, raio - .001, d)[:, None]; px[i, j, :3] = cor * (1 - w) + np.clip(G(q) @ co, 0, 1) * w; cores.append(np.median(cor[e], axis=0))
    base = np.median(np.array(cores[:4]), axis=0); clara, escura = np.clip(base * 1.22, 0, 1), base * .62; risco = base * .27
    # as lâminas: em milímetros, a distância à beirada; faixa clara, risco e a chapa que escurece debaixo da peça de cima
    a0, a1 = int(RET_LAMINA[0] * W) - 6, int((RET_LAMINA[0] + RET_LAMINA[2]) * W) + 6; b0, b1 = int(RET_LAMINA[1] * H) - 6, int((RET_LAMINA[1] + RET_LAMINA[3]) * H) + 6; X, Y = np.meshgrid(np.arange(a0, a1) + .5, np.arange(b0, b1) + .5); a = (X / W - RET_LAMINA[0]) / RET_LAMINA[2] * 1.22; s = np.clip((Y / H - RET_LAMINA[1]) / RET_LAMINA[3], 0, 1); mm = (1 - a) * 68; lado = np.minimum(s, 1 - s) * 270; d = np.where((mm < 16) & (lado < 16), 16 - np.hypot(16 - np.minimum(mm, 16), 16 - np.minimum(lado, 16)), np.minimum(mm, lado)); d = np.where(a > 1, (1 - a) * 40, d)
    onda = .5 + .5 * np.cos((s - .5) * 11.5); pinc = ruido(s * 26, a * 3 + 3, 31) * .6 + ruido(s * 61, a * 7 + 5, 32) * .4; luz = suave(.30, .72, a) * (.50 + .34 * onda + .22 * (pinc - .5)); cor = escura + (base * 1.08 - escura) * np.clip(luz * 1.25, 0, 1.15)[..., None]
    w = suave(8.6, 7.4, d)[..., None]; cor = cor * (1 - w) + (base[None, None] + (clara - base)[None, None] * (.30 + .60 * suave(7, 2, d) + .20 * (pinc - .5))[..., None]) * w
    w = (np.exp(-((d - 8.2) / .75) ** 2) * (.85 + .3 * (pinc - .5)))[..., None]; cor = cor * (1 - np.clip(w, 0, 1)) + risco * np.clip(w, 0, 1); w = suave(1.03, 1.10, a)[..., None]; cor = cor * (1 - w) + base * .42 * w; px[b0:b1, a0:a1, :3] = np.clip(cor, 0, 1)
    # o rebite: domo claro em cima, escuro na volta
    r = int(RET_REBITE[2] * W) + 5; cx, cy = int(RET_REBITE[0] * W), int(RET_REBITE[1] * H); X, Y = np.meshgrid(np.arange(-r, r), np.arange(-r, r)); e = np.hypot(X, Y) / (RET_REBITE[2] * W); g = suave(.98, .80, e)[..., None]; px[cy - r:cy + r, cx - r:cx + r, :3] = np.clip(risco * (1 - g) + (base * .80 + (clara - base * .80) * suave(.75, .05, e)[..., None]) * g, 0, 1)
    print('[rep] jorge metal: chapa', base.round(3), 'texels', d.shape)


# ------------------------------------------------------------------------------------------------ pesos
def pesos(c):
    sem_mancha()
    P = c.P; x, y, z = P.T; ax = np.abs(x); N = np.array([v.normal[:] for v in c.o.data.vertices]); d = guardadas(P) if GUARDA else partes(P, c.A, c.cor, N); peito, cab, pes = c.nomes.index('Spine'), c.nomes.index('Head'), c.nomes.index('neck')
    # A face nova prende à cabeça tudo o que estiver acima do queixo, e as pontas das ombreiras iam junto quando ele virava o rosto: fora da pele, isso volta ao peito.
    alto = d['gola'] | d['E'] | d['D'] | ~d['pele'] & d['corpo'] & (z < 1.70) & (np.hypot(x, y) > .085) & (c.cor[:, 2] > .85 * c.cor[:, 0]); t = c.W[alto][:, [cab, pes]].sum(1); c.W[np.ix_(alto, [cab, pes])] = 0; c.W[alto, peito] += t
    # a túnica encostada na gola anda com ela e só mais longe se entrega às costas e aos ombros
    bracos = c.soma([k for k in c.nomes if any(q in k for q in ('Arm', 'Hand', 'braco', 'ante', 'cotovelo', 'punho', 'dedo', 'polegar'))]); pano = d['corpo'] & ~d['gola'] & ~d['E'] & ~d['D'] & (z > 1.25) & (z < 1.60) & (ax < .20) & (bracos < .3) & ~(d['pele'] & (z > 1.545) & (ax < .11)); G = P[d['gola']]; longe = np.full(c.n, 9.); q = np.where(pano)[0]; longe[q] = np.sqrt(((P[q][:, None] - G[None]) ** 2).sum(2)).min(1); f = suave(.13, .008, longe) * pano; c.W *= (1 - f)[:, None]; c.W[:, peito] += f
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    F = np.array([p.vertices[:] for p in c.o.data.polygons]); F = F[pano[F].all(1)]; arv = BVHTree.FromPolygons(P.tolist(), F.tolist())
    def de_baixo(q):
        p, _, i, _ = arv.find_nearest(Vector(q)); w = np.clip(np.linalg.lstsq(np.vstack([P[F[i]].T, np.ones(3) * .3]), np.append(p, .3), rcond=None)[0], 0, 1); return (w / w.sum()) @ c.W[F[i]]
    for k in c.lista:
        q = P[k].mean(0)
        if len(k) < 60 and 1.30 < q[2] < 1.56 and abs(q[0]) < .20 and not (d['gola'] | d['E'] | d['D'])[k].any():
            if np.ptp(P[k], axis=0).max() < .06: c.W[k] = de_baixo(q)
            else: c.W[k] = [de_baixo(P[j]) for j in k]
    c.W[d['gola']] = 0; c.W[d['gola'], peito] = 1
    # ombreiras: cada placa gira inteira, com um peso só; da cúpula para a lâmina de baixo, cada vez mais com o braço
    for l, ing in (('E', 'Left'), ('D', 'Right')):
        a, b = c.osso[ing + 'Arm'][0], c.osso[ing + 'ForeArm'][0]; u = (b - a) / np.linalg.norm(b - a); k = d[l]; c.W[k] = 0; ossos = [peito, c.c('zx_ombro_' + l), c.c('zx_braco0_' + l)]; c.W[np.ix_(k, ossos)] = PESO['cupula']
        # o ombro de pano gira com ela, e a túnica e a correia encostadas na beirada vão junto, cada vez menos até a gola
        B = SOLTA['beira' + l]; sg = 1 if l == 'E' else -1; q = np.where(d['corpo'] & ~d['gola'] & ~d['E'] & ~d['D'] & (x * sg > .05) & (z > 1.34) & (z < 1.64))[0]; dist = np.sqrt(((P[q][:, None] - B[None]) ** 2).sum(2)).min(1); sob = perto_de(P[q], SOLTA['sob']); alto = np.maximum(suave(1.430, 1.460, P[q, 2]), 0); g = np.where(sob, 1., np.where(P[q, 2] > 1.545, .9 * suave(.045, .004, dist), .85 * suave(.080, .006, dist)) * alto * (ax[q] < .20)); w = suave(.095, .185, (P[q] - a) @ u); c.W[q] *= (1 - g)[:, None]; c.W[q, c.c('zx_ombro_' + l)] += g * (1 - w) * .70; c.W[q, peito] += g * (1 - w) * .30; c.W[q, c.c('zx_braco0_' + l)] += g * w
        for j in (0, 1): k = perto_de(P, np.concatenate([V for nome, V, _ in SOLTA['placas'] if nome[:8] == 'lamina%d%s' % (j, l)])); c.W[k] = 0; c.W[np.ix_(k, ossos)] = PESO['lamina%d' % j]
        # a pele debaixo delas anda com a placa que a cobre e só abaixo da última se entrega ao braço; o sovaco dobra como antes
        t, fi, p = cilindro(P, eixos_braco(a, b)); do_braco = d['corpo'] & ~d['E'] & ~d['D'] & (c.soma([k for k in c.nomes if k.endswith('_' + l) and ('braco' in k or 'ombro' in k)]) > .4); g = (do_braco * suave(122, 100, np.abs(fi)) * suave(205, 160, t) * (t > 25))[:, None]; s = np.clip(np.interp(t, (40, 88, 135, 172), np.arange(4.)), 0, 3); i = np.minimum(s.astype(int), 2); m = np.array([PESO['cupula'], PESO['lamina0'], PESO['lamina1'], (0, 0, 1.)]); alvo = np.zeros_like(c.W); alvo[:, ossos] = m[i] * (1 - s + i)[:, None] + m[i + 1] * (s - i)[:, None]; c.W = c.W * (1 - g) + alvo * g
    # pescoço: parado dentro da gola, dobra entre a borda dela e a nuca; na frente, até o queixo
    escuro = c.cor[:, 2] < .85 * c.cor[:, 0]; dentro = (d['pele'] | escuro) & d['corpo'] & ~d['gola'] & (z > 1.53) & (z < 1.76) & (np.hypot(x, y - .01) < .15); az = np.abs(angulo(P)); fr = suave(70, 20, az); borda = aro(P, d['gola'])(az) - .012; z0 = borda + (1.570 - borda) * fr; z1 = z0 + .060 + .006 * fr; s = np.clip((z - z0) / (z1 - z0), 0, 1); s = np.maximum(s, suave(-.058, -.078, y) * (z > 1.605))
    h, b_ = suave(.30, 1., s), 1 - suave(0., .60, s); orelha = (ax > .072) & (z > 1.695); dentro &= ~orelha; k = np.where(dentro)[0]; c.W[k] = 0; c.W[k, cab] = h[k]; c.W[k, peito] = b_[k]; c.W[k, pes] = np.clip(1 - h - b_, 0, 1)[k]
    # e a ponta da gola que fica escondida debaixo da cúpula acompanha o ombro
    f = .7 * canto_gola(P, .11, .14)[0] * ~perto_de(P, np.concatenate([V for nome, V, _ in SOLTA['placas'] if nome[0] != 'g'] + [SOLTA['E'], SOLTA['D']])); c.W *= (1 - f)[:, None]
    for l, sg in (('E', 1), ('D', -1)):
        for nome, v in zip(('Spine', 'zx_ombro_' + l, 'zx_braco0_' + l), PESO['cupula']): c.W[:, c.nomes.index(nome)] += f * v * (x * sg > 0)
    k_ = perto_de(P, SOLTA['camisa']); c.W[k_] = 0; c.W[k_, peito] = 1; abas(c, d, N)
    # O colar: cada peça gira inteira. A túnica entre a corrente e as ferramentas encolhe até 20 mm quando ele se curva, e a gola se afasta dela até 30 mm com o braço erguido:
    # cada ferramenta segue o pano da sua altura, os elos do meio seguem as ferramentas (e ninguém se solta), e os outros passam aos poucos para o pano deles e para a gola, que é
    # a dos pinos. A túnica rente à corrente vai junto, para não subir por cima dela; do lado da correia só bem de perto, que ela não pode afinar.
    pecas = SOLTA['colar']; so_gola = np.eye(len(c.nomes))[peito]; da_gola = lambda v: np.clip((abs(v) - 3) / 5, 0, 1); elos = {int(nome[3:]): V.mean(0) for nome, V in pecas if nome[:3] == 'elo'}; base = {}
    for nome, i, desce in (('chaveD', -3, .85), ('martelo', 0, .5), ('chaveE', 3, .85)): V = dict(pecas)[nome]; q = V.mean(0); q[2] = V[:, 2].max() - np.ptp(V[:, 2]) * desce; base[i] = np.mean([de_baixo(q + (a, 0, e)) for a, e in ((0, 0), (.009, 0), (-.009, 0), (0, .009), (0, -.009))], axis=0)
    do_elo = {i: (base[0] * (1 - min(abs(i) / 3, 1)) + base[3 if i > 0 else -3] * min(abs(i) / 3, 1)) * (1 - da_gola(i)) ** 2 + de_baixo(q) * da_gola(i) * (1 - da_gola(i)) + so_gola * da_gola(i) for i, q in elos.items()}
    q = np.where(d['corpo'] & ~d['gola'] & ~d['E'] & ~d['D'] & (y < -.03) & (z > 1.28) & (z < 1.60) & (ax < .16))[0]; dist = np.sqrt(((P[q][:, None] - np.array(list(elos.values()))[None]) ** 2).sum(2)); pe = np.exp(-(dist / .012) ** 2) + 1e-12; livre = suave(-.01, .03, x[q])        # e nada além do pino da correia: a cava subia com a gola e abria uma lasca na axila
    f = (da_gola((pe * np.abs(list(elos))).sum(1) / pe.sum(1)) * suave(0, 1, np.clip((.045 + .030 * livre - dist.min(1)) / (.025 + .020 * livre), 0, 1)) * suave(-.096, -.082, x[q]))[:, None]; c.W[q] = c.W[q] * (1 - f) + so_gola * f
    for nome, V in pecas: c.W[perto_de(P, V)] = do_elo[int(nome[3:])] if nome[:3] == 'elo' else so_gola if nome[:4] == 'pino' else base[{'D': -3, 'o': 0, 'E': 3}[nome[-1]]]
    colar_de_longe(); print('[rep] jorge pesos: gola', int(d['gola'].sum()), 'ombreiras', int(d['E'].sum()), int(d['D'].sum()), 'pescoço', len(k))


def abas(c, d, N):
    """Quatro abas soltas abaixo do cinto: a da frente, a de trás e as dos quadris, estas com um canto na frente e outro atrás.
    No jogo a primeira metade de uma cadeia 'saia' segue a coxa e a outra a canela (VillagerJoints.Guide). As abas acabam acima do
    joelho: cada cadeia leva, na ponta, outros tantos ossos curtos sem peso nenhum, para que todos os da aba sigam a coxa."""
    P = c.P; x, y, z = P.T; ax = np.abs(x); fora = np.stack([x * .55, y - .015, np.zeros(c.n)], 1); fora /= np.linalg.norm(fora, axis=1)[:, None] + 1e-9; pano = d['pano']
    meio, corte, quantas = lados(P, c.A, pano); R = P - fora * (pano * (1 - meio) * abertura(z))[:, None]        # os ossos ficam onde o pano estava antes de abrir
    solta = pano * suave(1.080, .985, z)
    grupos = [('00', (0, -1), meio * (y < 0), .648, 3), ('01', (0, 1), meio * (y > 0), .648, 3)] + [('%02d' % (2 + i), v, None, .845, 2) for i, v in enumerate(((.62, -.78), (.62, .78), (-.62, -.78), (-.62, .78)))]; partes_ = {}
    print('[rep] jorge abas separadas até', corte, quantas); assert corte > .94, 'as abas não se separam'
    for nm, v, m, zb, n in grupos:
        if m is None: frente = suave(.085, -.075, y); m = (1 - meio) * (x * v[0] > 0) * (frente if v[1] < 0 else 1 - frente)
        topo = 1.062; zs = np.linspace(topo, zb, n + 1); pts = []
        for q in zs:
            k = pano & (m > .6) & (np.abs(z - q) < .035)
            if nm > '01': k &= (y < -.02) if v[1] < 0 else (y > .05)
            pts.append(np.append(R[k, :2].mean(0), q) if k.sum() > 2 else np.append(pts[-1][:2], q))
        if nm < '02': pts = [np.array((0, p[1], p[2])) for p in pts]
        dr = pts[-1] - pts[-2]; dr /= np.linalg.norm(dr); pts += [pts[-1] + dr * .012 * (i + 1) for i in range(n)]; ossos = c.cadeia('saia' + nm, 'Hips', pts, 'saia', (v[0], v[1], 0)); passo = zs[0] - zs[1]
        for i in range(n): t = (topo - z) / passo - i; partes_[ossos[i]] = m * (suave(-.35, .35, t) if i else 1) * (1 - suave(.65, 1.35, t) if i < n - 1 else 1)
    tot = sum(partes_.values()); c.entrega(solta * (tot > 1e-6), partes_)
    # as dos quadris andam em parte com a coxa, cada vez mais do cinto para a barra: só com a mola, a coxa que vinha à frente saía pelo pano
    f = pano * (1 - meio) * (.3 + (COXA - .3) * suave(1.05, .90, z)) * suave(1.06, .99, z) * (1 - .65 * suave(.03, .10, y) * suave(.19, .12, ax))
    f *= 1 - suave(-.03, -.09, y) * suave(.17, .12, ax) * suave(.88, .96, z)        # nada no alto da fenda da frente: o debrum recuava com a coxa e o fundo escuro aparecia por cima dele
    c.W *= (1 - f)[:, None]        # menos junto da fenda de trás, que com a perna recuada entrava na aba do meio
    for sg, osso in ((1, 'LeftUpLeg'), (-1, 'RightUpLeg')): k = x * sg > 0; c.W[k, c.nomes.index(osso)] += f[k]
    # o fundo entre a aba do meio e a calça anda com a aba: com a coxa, atravessava-a quando a perna subia
    alto = d['corpo'] & ~pano & (np.hypot(x, y) > .06) & (np.abs(y - .015) > .05); alto = alto * suave(.885, .965, z) * suave(1.09, 1.05, z)
    alto *= (ax < .24) & (c.soma([k for k in c.nomes if any(q in k for q in ('Arm', 'Hand', 'braco', 'ante', 'cotovelo', 'punho', 'dedo', 'polegar'))]) < .02)        # as mãos passam na mesma altura
    # e o de trás das abas dos quadris, com elas: parado, ele aparecia na fenda como um rasgo escuro no debrum
    for q, f in ((pano & (meio > .5) & (z > .86) & ((N * fora).sum(1) < .2), alto * suave(.118, .095, ax)), (pano & (meio < .5) & (z > .86) & ((N * fora).sum(1) < .2), alto * suave(.095, .118, ax))):
        q = np.where(q)[0]
        for i in np.where(f > .01)[0]:
            k = q[(P[q, 1] * (y[i] - .015) > 0) & ((P[q, 0] * x[i] > 0) | (ax[i] < .095))]; v = ((P[k] - P[i]) ** 2).sum(1); w = 1 / (v + 1e-5); w[np.argsort(v)[6:]] = 0; c.W[i] = c.W[i] * (1 - f[i]) + f[i] * (w / w.sum()) @ c.W[k]
    # os dois cantos das abas do meio andam em parte com a coxa do seu lado, do nada no alto e na linha do meio até MEIO na barra: as molas correm só pela linha do meio,
    # entre as duas coxas, e a que ia para trás (ou para a frente) engolia o canto do pano com a barra branca.
    # Por último: o fundo escuro, que é copiado do pano aqui em cima, não leva essa parte e assim não o atravessa
    for m, a, corte_ in ((meio * (y > 0), MEIO[0], .70), (meio * (y < 0), MEIO[1], .70)):
        f = pano * m * a * suave(.015, .105, ax) * suave(1.02, corte_ - .02, z); c.W *= (1 - f)[:, None]
        for sg, osso in ((1, 'LeftUpLeg'), (-1, 'RightUpLeg')): k = x * sg > 0; c.W[k, c.nomes.index(osso)] += f[k]


# ------------------------------------------------------------------------------------------------ pintura
def raster(o, W, H, faces, folga=.12):
    """Todos os texels das faces: linha, coluna, posição e face."""
    me = o.data; V = np.array([v.co[:] for v in me.vertices]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); L = []
    for f in faces:
        p = me.polygons[f]; ls = list(p.loop_indices); vs = list(p.vertices); a, b, c = uv[ls] * (W, H) - .5; lo = np.floor(np.minimum(np.minimum(a, b), c)).astype(int) - 1; hi = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1; D = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(D) < 1e-9: continue
        X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / D; w2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / D; w0 = 1 - w1 - w2; k = (w0 > -folga) & (w1 > -folga) & (w2 > -folga)
        if k.any(): q = w0[k, None] * V[vs[0]] + w1[k, None] * V[vs[1]] + w2[k, None] * V[vs[2]]; L.append(np.column_stack([np.clip(Y[k], 0, H - 1), np.clip(X[k], 0, W - 1), q, np.full(int(k.sum()), f), np.minimum(np.minimum(w0, w1), w2)[k]]))
    return np.concatenate(L)


def ruido(u, v, semente=0):
    """Ruído de valor, 0 a 1, contínuo."""
    i, j = np.floor(u).astype(np.int64), np.floor(v).astype(np.int64); a, b = u - i, v - j; a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
    def h(i, j): t = (i * 73856093 ^ j * 19349663 ^ (semente + 1) * 83492791) & 0xffffffff; t = (t ^ (t >> 13)) * 1274126177 & 0xffffffff; return ((t ^ (t >> 16)) & 0xffff) / 65535.
    return (h(i, j) * (1 - a) + h(i + 1, j) * a) * (1 - b) + (h(i, j + 1) * (1 - a) + h(i + 1, j + 1) * a) * b


def dist_poligono(u, v, pol):
    """Distância com sinal: positiva por dentro."""
    q = np.stack([u, v], 1); pol = np.asarray(pol, float); D = np.full(len(q), 1e9); dentro = np.zeros(len(q), bool)
    for a, b in zip(pol, np.roll(pol, -1, 0)):
        e = b - a; t = np.clip(((q - a) @ e) / (e @ e), 0, 1); D = np.minimum(D, ((q - a - t[:, None] * e) ** 2).sum(1)); cruza = ((a[1] > v) != (b[1] > v)); dentro ^= cruza & (u < (b[0] - a[0]) * (v - a[1]) / np.where(b[1] == a[1], 1e-9, b[1] - a[1]) + a[0])
    return np.sqrt(D) * np.where(dentro, 1, -1)


# de lado, em centímetros (y, z): a barba com a costeleta; acaba no maxilar
BARBA = ((-7.9, 170.9), (-6.6, 171.9), (-5.8, 173.4), (-5.4, 175.5), (-5.5, 183), (-2.5, 183), (-2.9, 176.5), (-3.4, 174.3), (-3.1, 171.8), (-2.6, 169.2), (-3.1, 167.4), (-5.4, 166.2), (-8.8, 165.1), (-9.5, 163), (-14, 163), (-14, 170.9))
# em volta da cabeça (graus: -90 a testa, 0 a orelha, 90 a nuca), a altura em que o cabelo está pela metade, em cm, e a largura do degradê
LINHA = ((-90, 185), (-72, 183.6), (-58, 182.3), (-45, 181.2), (-25, 180.5), (0, 180.4), (20, 179.8), (40, 178.4), (65, 176.9), (90, 176.3)); FUMO = ((-90, 1.), (-40, 1.3), (0, 1.5), (30, 2.0), (90, 2.8))


def pinta(o, px, texels):
    # pinta sobre a forma de antes da barra aberta e da gola baixa: a pintura separa pano, avesso e metal pela posição e pela normal
    pinta_metal(o, px); H, W = px.shape[:2]; me = o.data; real = le(o)[0]; assenta(o, real - perto_mais(real, SOLTA['forma'], SOLTA['passo'])); P, N, E = le(o); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); C = P[F].mean(1); nova = uv[:, :, 0].min(1) > .5; corpo = np.zeros(len(P), bool); corpo[ligados(len(P), E, np.ones(len(P), bool))[0]] = True
    cv = cor_de(o, px); d = partes(P, E, cv, N); alvo = corpo[F[:, 0]] & (d['gola'][F].sum(1) < 2) & (C[:, 2] > 1.52) & (np.abs(C[:, 0]) < .115) & (np.hypot(C[:, 0], C[:, 1]) < .16); R = raster(o, W, H, np.where(alvo)[0]); i, j = R[:, 0].astype(int), R[:, 1].astype(int); x, y, z = R[:, 2:5].T; ax = np.abs(x); f = R[:, 5].astype(int); face = nova[f]; c = px[i, j, :3].copy(); s = c.sum(1)
    Y, Z = y * 100, z * 100; r_, b_ = c[:, 0], c[:, 2]; escuro = (s < .30) & (z > 1.74); A_, zc_, rc_ = SOLTA['linha']; an_ = np.degrees(np.arctan2(x, -(y - .012))); acima = (z > np.interp(an_, np.append(A_, 180.), np.append(zc_, zc_[0])) - .006) & (np.hypot(x, y - .012) < np.interp(an_, np.append(A_, 180.), np.append(rc_, rc_[0])) + .0025) & (z < 1.68); velha = ~face & ((r_ > 1.02 * b_) | escuro | (s < .30) & (z > 1.63) & (y < -.02) | acima)        # acima da gola da camisa, junto do pescoço, tudo é pele
    # o tom do rosto junto da emenda: é para ele que o resto da cabeça e o pescoço vão
    k = face & (s > 1.0) & (r_ > 1.3 * b_) & (ax > .052) & (z > 1.725) & (z < 1.80); T = np.median(c[k], axis=0); k = velha & (s > .75) & (y > .01) & (z > 1.69) & (z < 1.77); antes = np.median(c[k], axis=0); print('[rep] jorge tom do rosto', T.round(3), 'do lado da cabeça', antes.round(3))
    # as têmporas da face nova traziam riscos da pintura de antes: ali a cor é a da pele em volta, ajustada por uma superfície lisa de cada lado
    for sg in (-1, 1):
        lisa = face & (x * sg > .022) & (z > 1.715) & (z < 1.862); e_ = np.where(lisa & (s > 1.05) & (r_ > 1.3 * b_))[0]; g_ = lambda i: np.stack([np.ones(len(i)), X_[i], Z_[i], X_[i] ** 2, X_[i] * Z_[i], Z_[i] ** 2], 1); X_, Z_ = (ax - .05) / .03, (z - 1.79) / .07; e_ = e_[np.random.default_rng(3).permutation(len(e_))[:40000]]
        for _ in range(4): co = np.linalg.lstsq(g_(e_), c[e_], rcond=None)[0]; er = np.abs(g_(e_) @ co - c[e_]).sum(1); e_ = e_[er < max(np.percentile(er, 85), .02)]
        i_ = np.where(lisa)[0]; w_ = np.maximum(suave(.040, .050, ax[i_]) * suave(1.768, 1.778, z[i_]), suave(.060, .066, ax[i_]) * suave(1.722, 1.734, z[i_])) * suave(.80, .97, s[i_]) * (r_[i_] > 1.2 * b_[i_]); novo_ = g_(i_) @ co; print('[rep] jorge têmpora', sg, 'riscos de até', round(float((np.abs(novo_ - c[i_]).sum(1) * w_).max()), 3)); c[i_] = c[i_] * (1 - w_)[:, None] + novo_ * w_[:, None]
    s = c.sum(1); r_, b_ = c[:, 0], c[:, 2]
    sob = suave(-.2, -.8, N[F[f]].mean(1)[:, 2]) * (y < .0) * (z > 1.60); grao = (ruido(x * 260 + 50, z * 260 + y * 180) - .5) * .012; pele = T * (1 - .10 * np.clip(sob, 0, 1) - .10 * suave(1.64, 1.56, z) + grao)[:, None]
    # junto da emenda vale o tom que a face tem naquele ponto; mais atrás, um só
    cont = {}
    for q_ in np.where(alvo)[0]:
        for v_ in F[q_]: cont.setdefault(int(v_), set()).add(bool(nova[q_]))
    beira = np.array([v_ for v_, q_ in cont.items() if len(q_) == 2]); arv = P[beira]; am = face & (s > .95) & (r_ > 1.3 * b_); ii = np.where(am)[0]; ii = ii[np.random.default_rng(1).permutation(len(ii))[:60000]]; X = np.stack([x, y, z], 1); perto = np.array([np.sqrt(((arv - q_) ** 2).sum(1).min()) for q_ in X[ii]]); ii = ii[perto < .010]; rng = np.random.default_rng(2); ii = ii[rng.permutation(len(ii))[:900]]; tl = np.tile(T, (len(x), 1)); jj = np.where(velha & (y < .03))[0]
    for a_ in range(0, len(jj), 4000): q_ = jj[a_:a_ + 4000]; D2 = ((X[q_][:, None] - X[ii][None]) ** 2).sum(2); w_ = 1 / (D2 + 1.6e-5) ** 2; m_ = (w_ @ c[ii]) / w_.sum(1, keepdims=True); f_ = suave(.050, .012, np.sqrt(D2.min(1)))[:, None]; tl[q_] = T * (1 - f_) + m_ * f_
    pele = pele / T * tl
    # a orelha e a dobra em volta dela guardam o desenho de antes, só no tom novo
    u, v = (Y + .1) * .454 + (Z - 174.1) * .891, (Y + .1) * .891 - (Z - 174.1) * .454; e = np.hypot(u / 3.75, v / 2.35); orelha = suave(1.30, 1.02, e) * (ax > .058); base = pele * (1 - orelha)[:, None] + np.clip(c * (T / antes) * .97, 0, 1) * orelha[:, None]
    # cabelo: tom do de cima, com fiozinhos; a linha ondula um pouco e o degradê é pontilhado
    az = np.degrees(np.arctan2(y - .010, ax)); L = np.array(LINHA, float); U = np.array(FUMO, float); an = np.arctan2(y - .01, x) * 7.5; g1, g2 = ruido(an * 5.5, Z * 5.5, 3), ruido(an * 13, Z * 9, 4); zl = np.interp(az, L[:, 0], L[:, 1]) + (ruido(an * .9, Z * .35, 7) - .5) * .5; la = np.interp(az, U[:, 0], U[:, 1]); a = suave(-la, la * .75, Z - zl); a = np.clip(a + (.55 * (g2 - .5) + .35 * (g1 - .5)) * 4 * a * (1 - a) * .55, 0, 1)
    fio = np.array((.088, .066, .040)) * (.62 + .85 * (.6 * g1 + .4 * g2))[:, None]; fio[:, 0] += .012 * (1 - a)
    # barba: fios curtos que descem, no tom da barba do rosto
    q = face & (ax > .030) & (ax < .050) & (z > 1.665) & (z < 1.685); tb = np.median(c[q], axis=0); w = (Y * .35 + Z) ; v = (Y - Z * .35); risco = .55 * ruido(v * 26, w * 3.2, 11) + .45 * ruido(v * 47, w * 5.5, 12)
    m = dist_poligono(Y, Z, BARBA) + (risco - .5) * .55 + (ruido(Y * 1.6, Z * 1.6, 13) - .5) * .25; barba = suave(-.28, .42, m) * np.interp(Z, (172.6, 174.6, 176.4, 178.2), (1., .55, .16, 0)) ; pelo = tb * (.74 + .52 * risco)[:, None]
    # a costeleta rala é pontilhada, não um véu
    ralo = np.interp(Z, (172.6, 174.6), (0, 1)); barba = np.clip(barba * (1 + ralo * (risco - .5) * 1.6), 0, 1)
    novo = base * (1 - barba)[:, None] + pelo * barba[:, None]; novo = novo * (1 - a)[:, None] + fio * a[:, None]
    # na face nova só a beirada recebe a mesma barba e o mesmo degradê do cabelo, para as duas pinturas se encontrarem
    wf = suave(.046, .056, ax); wb = suave(1.664, 1.652, z); wf = np.maximum(np.maximum(wf, wb), suave(1.674, 1.666, z) * suave(.026, .036, ax)); wf = np.maximum(wf, (r_ > 1.85 * b_) * (s < .80) * suave(.028, .034, ax) * suave(1.690, 1.680, z)); cf = c * (1 - wb)[:, None] + novo * wb[:, None]; cf = cf * (1 - barba * wf)[:, None] + pelo * (barba * wf)[:, None]; af = a * suave(.050, .060, ax); cf = cf * (1 - af)[:, None] + fio * af[:, None]
    # o avesso das abas e o fundo das fendas: ali o branco do debrum escorria pelo forro, e com a aba no ar virava um triângulo claro; fica a túnica na sombra
    pf = d['pano'][F].sum(1); nf = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); nf /= np.linalg.norm(nf, axis=1)[:, None] + 1e-12; fo = np.stack([C[:, 0] * .55, C[:, 1] - .015, 0 * C[:, 0]], 1); fo /= np.linalg.norm(fo, axis=1)[:, None] + 1e-9; dentro = (nf * fo).sum(1); lado = np.abs(C[:, 0])
    ponte = (pf > 0) & (pf < 3) & (C[:, 2] > .77) & (C[:, 2] < 1.02); avesso = (pf == 3) & (C[:, 2] > .66) & (C[:, 2] < 1.03) & (dentro < -.10) & (lado < .24); perto_ = corpo[F[:, 0]] & (C[:, 2] > .62) & (C[:, 2] < 1.08)
    fv = np.stack([P[:, 0] * .55, P[:, 1] - .015, 0 * P[:, 0]], 1); fv /= np.linalg.norm(fv, axis=1)[:, None] + 1e-9; forro = d['pano'] & ((N * fv).sum(1) < -.25); beirada = (pf == 3) & ~avesso & forro[F].any(1) & (C[:, 2] > .66) & (C[:, 2] < 1.03) & (lado < .24)
    ocupa = np.zeros((H, W), bool); Ro = raster(o, W, H, np.where(~(perto_ & (ponte | avesso | beirada)))[0], 0.); ocupa[Ro[:, 0].astype(int), Ro[:, 1].astype(int)] = True
    sombra = np.array((.205, .310, .450)); calca = np.median(cv[corpo & ~d['pano'] & (P[:, 2] > .70) & (P[:, 2] < .95) & (np.abs(P[:, 0]) < .2) & (cv.sum(1) < 1.1)], axis=0) * .8
    for quais, folga in ((beirada, .12), (ponte | avesso, .4)):
        Rf = raster(o, W, H, np.where(quais & perto_)[0], folga); Rf = Rf[np.argsort(Rf[:, 6])]; a_, b_f = Rf[:, 0].astype(int), Rf[:, 1].astype(int); k = ~ocupa[a_, b_f]; Rf, a_, b_f = Rf[k], a_[k], b_f[k]; q = suave(.80, .97, Rf[:, 4])[:, None]
        cor = (sombra * 1.12 * (1 - q) + calca * q) * (1 + .10 * (ruido(Rf[:, 2] * 45, Rf[:, 4] * 14, 21) - .5))[:, None]; m = np.ones(len(Rf))
        if quais is beirada:        # a espessura do debrum fica branca; do meio para dentro escurece
            beira_ = d['pano'] & (np.abs(P[:, 0]) < .125) & ~forro; m = np.zeros(len(Rf))
            for s_ in (-1, 1):
                b_ = beira_ & (P[:, 1] * s_ > .02); zz = np.arange(.62, 1.08, .01); yy = np.array([np.median(np.sort((P[b_ & (np.abs(P[:, 2] - q_) < .035) & (np.abs(P[:, 0]) > .06), 1] * s_))[-6:]) for q_ in zz]); bom = np.isfinite(yy); yy = np.interp(zz, zz[bom], yy[bom]); yy = np.convolve(np.pad(np.array([yy[max(0, i_ - 6):i_ + 7].max() for i_ in range(len(yy))]), 6, 'edge'), np.ones(13) / 13, 'valid'); k = Rf[:, 3] * s_ > .02; m[k] = suave(.012, .017, np.interp(Rf[k, 4], zz, yy) - Rf[k, 3] * s_) * suave(.125, .115, np.abs(Rf[k, 2])) * suave(.86, .92, Rf[k, 4])
        px[a_, b_f, :3] = px[a_, b_f, :3] * (1 - m)[:, None] + cor * m[:, None]
    # duas dobras escuras do canto direito de trás aparecem por entre o debrum quando a aba sai: ficam da cor dele
    k = np.where(perto_ & (dentro > .5) & (C[:, 1] > .10) & (C[:, 0] < -.092) & (C[:, 0] > -.125) & (C[:, 2] > .984) & (C[:, 2] < 1.030) & (cv[F].mean(2).min(1) < .46))[0]; Rf = raster(o, W, H, k, .1); px[Rf[:, 0].astype(int), Rf[:, 1].astype(int), :3] = (.90, .94, .97)
    GUARDA.update(P=real, d=d); assenta(o, real)
    ordem = np.argsort(R[:, 6]); k = ordem[velha[ordem]]; px[i[k], j[k], :3] = novo[k]; k = ordem[face[ordem]]; px[i[k], j[k], :3] = cf[k]
    # a cor transborda 4 texels para fora das ilhas: sem isso a emenda da nuca virava uma linha pontilhada
    Ra = raster(o, W, H, range(len(F)), 0.); cheio = np.zeros((H, W), bool); cheio[Ra[:, 0].astype(int), Ra[:, 1].astype(int)] = True; meu = np.zeros((H, W), bool); meu[i, j] = True; meu &= cheio
    for _ in range(4):
        so = np.zeros((H, W, 3), np.float32); n_ = np.zeros((H, W), np.float32)
        for q_ in ((1, 0), (-1, 0), (0, 1), (0, -1)): so += np.roll(px[:, :, :3] * meu[:, :, None], q_, (0, 1)); n_ += np.roll(meu, q_, (0, 1))
        k = (n_ > 0) & ~cheio & ~meu; px[k, :3] = so[k] / n_[k][:, None]; meu |= k
    print('[rep] jorge pintura: texels do lado', int(velha.sum()), 'da face', int(((barba * wf + af > .02) & face).sum()), 'barba', tb.round(3)); pinta_colar(o, px); pinta_barra(o, px); cabelo_calmo(o, px); return px


# ------------------------------------------------------------------------------------------------ arremate
def arremate(o, ros, cor):
    """1. Os pontinhos claros e escuros da testa: a segunda coordenada diz ao shader onde a face está (perto de 0) ou que ali já não é rosto (8 em
    diante), e na fileira de z = 1,795 ela pulava de um valor ao outro dentro do mesmo triângulo. Na borda dele a placa extrapola o valor, caía na
    altura dos olhos e pintava ali um ponto de olho. Toda face mista passa a valer como rosto, com a coordenada verdadeira.
    2. Têmporas: cada malha tinha a sua normal na emenda, e a luz da beirada acendia num risco claro: ali a normal é a média da pele em volta."""
    me = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); nv = len(P); F = np.array([p.vertices[:] for p in me.polygons]); b = me.uv_layers['rosto'].data; q = np.zeros(len(b) * 2, np.float32); b.foreach_get('uv', q); q = q.reshape(-1, 3, 2); longe = np.abs(q[:, :, 1]) >= 5; mista = longe.any(1) & ~longe.all(1)
    i = np.where(mista)[0]; j = np.argmin(longe[i], axis=1); real = q[i, j, 1][:, None] + 10 * (P[F[i], 2] - P[F[i, j], 2][:, None]); q[i, :, 1] = np.where(longe[i], real, q[i, :, 1]); b.foreach_set('uv', q.ravel()); print('[rep] jorge faces mistas da marca do rosto', len(i), 'agora entre', q[i, :, 1].min().round(2), 'e', q[i, :, 1].max().round(2))        # em decímetros
    me.calc_normals_split(); vi = F.ravel(); N = np.zeros(len(vi) * 3, np.float32); me.loops.foreach_get('normal', N); N = N.reshape(-1, 3).astype(float); m = np.stack([np.bincount(vi, N[:, i], nv) for i in range(3)], 1); m /= np.linalg.norm(m, axis=1)[:, None] + 1e-9; x, y, z = P.T; ax = np.abs(x)
    k = suave(.034, .050, ax) * suave(1.712, 1.735, z) * suave(1.832, 1.815, z) * suave(-.018, -.030, y) * (y > -.125); fonte = np.where((ax > .02) & (z > 1.690) & (z < 1.845) & (y < .0) & (y > -.13) & (cor.sum(1) > .40) & (cor[:, 0] > 1.1 * cor[:, 2]))[0]; k[np.setdiff1d(np.arange(nv), fonte)] = 0; area = np.zeros(nv)
    ar = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1); [np.add.at(area, F[:, i], ar) for i in range(3)]; novo = m.copy()
    for sg in (-1, 1):
        f = fonte[x[fonte] * sg > 0]; D = np.exp(-((P[f][:, None] - P[f][None]) ** 2).sum(2) / (2 * .010 ** 2)) * area[f][None]; r = m[f].copy(); kk = k[f][:, None]
        for _ in range(3): g = (D * np.clip(r @ r.T, 0, 1) ** 2) @ r; g /= np.linalg.norm(g, axis=1)[:, None] + 1e-12; r = m[f] * (1 - kk) + g * kk; r /= np.linalg.norm(r, axis=1)[:, None]
        novo[f] = r
    w = np.minimum(k * 4, 1)[vi][:, None]; N = N * (1 - w) + novo[vi] * w; N /= np.linalg.norm(N, axis=1)[:, None]; me.normals_split_custom_set([tuple(a) for a in N]); print('[rep] jorge têmporas:', int((k > .01).sum()), 'normais alisadas; viraram até', round(float(np.degrees(np.arccos(np.clip((novo * m).sum(1), -1, 1))).max())), 'graus')


_normais = mor_traje.normais
def _com_arremate(o, ros, cab, cor): _normais(o, ros, cab, cor); arremate(o, ros, cor)
mor_traje.normais = _com_arremate        # mor_corpo.py a chama por último sobre a malha de perto
