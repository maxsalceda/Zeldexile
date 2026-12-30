"""Acertos só do Cosme, chamados por mor_corpo.py.

pinta   ferragens das alças refeitas em malha, catavento de quatro pás no bolso, pintura limpa por baixo de tudo isso,
        amarelo da camisa sem os riscos esverdeados, a emenda da face sem o fio de olho que pingava no maxilar e a forma "piteira"
formas  a forma "piteira": os lábios em volta do palito do pirulito; "doce": biquinho no palito e a bala estufando a bochecha direita; "bocao":
        a boca aberta o bastante para o pirulito passar deitado; "bochechaE" e "bochechaD" refeitas no lugar da bala, para somar com "doce" sem quina
pesos   as peças novas são rígidas
listras a borda pintada de cada listra vira uma curva lisa em volta do braço
mangas  malha mais fina nas duas mangas, para a borda das listras não quebrar quando o cotovelo dobra
nuca    dois restos da boca marcados no pescoço, que o shader pintava de dente e de língua sob o cabelo
emenda  luz contínua da face nova para a bochecha e o maxilar (entra depois de mor_traje.normais, que é a última a mexer nas normais)
ombro   a cabeça das mangas mais alta e cheia, para os ombros não parecerem caídos (ombro_cosme.py, a mesma do pijama)
Metros, frente = -Y, esquerda da pessoa = +X, alto = +Z."""
import json, os
import bmesh, bpy
import numpy as np
import mor_esqueleto, mor_rosto_vivo, mor_traje
from reparos import ombro_cosme
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def uni(v): v = np.asarray(v, float); return v / (np.linalg.norm(v) + 1e-12)


CANTOS = {'FE': (1, -1), 'FD': (-1, -1), 'TE': (1, 1), 'TD': (-1, 1)}
def canto(q, k): sx, sy = CANTOS[k]; return (q[:, 0] * sx > .026) & (q[:, 0] * sx < .095) & (q[:, 1] * sy > .04) & (q[:, 2] > .832) & (q[:, 2] < .906)


class Malha:
    """Leitura da malha triangulada e da pintura: ilhas da textura, cor de cada uma e texel -> lugar no corpo."""
    def __init__(self, o, px):
        me = o.data; self.px = px; self.H, self.W = px.shape[:2]; self.P = np.array([v.co[:] for v in me.vertices]); self.F = np.array([p.vertices[:] for p in me.polygons]); self.uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2)
        self.C = self.P[self.F].mean(1); Q = self.P[self.F]; self.N = np.cross(Q[:, 1] - Q[:, 0], Q[:, 2] - Q[:, 0]); self.N /= np.linalg.norm(self.N, axis=1)[:, None] + 1e-15; pai = list(range(len(self.F))); E = {}
        def r(a):
            while pai[a] != a: pai[a] = pai[pai[a]]; a = pai[a]
            return a
        for i, (f, u) in enumerate(zip(self.F.tolist(), np.round(self.uv, 5).tolist())):
            for a in range(3):
                b = (a + 1) % 3; k = tuple(sorted(((f[a], *u[a]), (f[b], *u[b]))))
                if k in E: pai[r(i)] = r(E[k])
                else: E[k] = i
        self.il = np.array([r(i) for i in range(len(self.F))]); am = [self.amostra(self.uv.mean(1) * q + self.uv[:, a] * (1 - q)) for a in range(3) for q in (1, .45)]; self.cf = np.median(np.stack(am), 0); self.ci = np.zeros_like(self.cf)
        for k in np.unique(self.il): m = self.il == k; self.ci[m] = np.median(self.cf[m], 0)
        # jeans: a ilha é azul, ou a face é (há ilhas de camisa com uma beira de alça); nos cantos das ferragens, tudo o que não é amarelo
        c, f, q = self.ci, self.cf, self.C; am = self.camisa = (c[:, 1] > c[:, 2] * 1.75) & (c[:, 1] > c[:, 0] * .60); self.azul = (c[:, 2] > c[:, 0] * 1.05) | (f[:, 2] > f[:, 0] * 1.5) | ~am & ~((f[:, 0] > .70) & (f[:, 2] < f[:, 0] * .58)) & np.any([canto(q, k) for k in CANTOS], 0)

    def dentro(self):
        """Texel -> face que o usa de verdade. As ilhas desta textura quase se tocam: a beirada de uma não pode pintar o miolo de outra."""
        D = np.full((self.H, self.W), -1, np.int32); U = self.uv * (self.W, self.H) - .5
        for i, (a, b, c) in enumerate(U):
            d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
            if abs(d) < 1e-6 or a[0] > self.W / 2 + 4: continue
            lo = np.floor(np.minimum(np.minimum(a, b), c)).astype(int); hi = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int); X, Y = np.meshgrid(np.arange(max(lo[0], 0), hi[0] + 1), np.arange(max(lo[1], 0), min(hi[1], self.H - 1) + 1))
            w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; k = (w1 > -.02) & (w2 > -.02) & (w1 + w2 < 1.02); D[Y[k], X[k]] = i
        return D

    def texels(self, faces, folga=3.):
        """Todo texel dessas faces e da beirada em volta (folga, em pixels): linha, coluna, face e lugar no corpo. O de dentro de uma face vale mais que o da beirada de outra."""
        L = []
        for i in np.where(faces)[0]:
            a, b, c = self.uv[i] * (self.W, self.H) - .5; d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
            if abs(d) < 1e-6: continue
            lo = np.floor(np.minimum(np.minimum(a, b), c) - folga).astype(int); hi = np.ceil(np.maximum(np.maximum(a, b), c) + folga).astype(int); X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
            w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; w = np.stack([1 - w1 - w2, w1, w2], -1); alt = abs(d) / np.array([np.linalg.norm(c - b), np.linalg.norm(a - c), np.linalg.norm(b - a)]); fora = (np.clip(-w, 0, None) * alt).max(-1)
            k = (fora <= folga) & (X >= 0) & (Y >= 0) & (X < self.W) & (Y < self.H)
            if k.any(): L.append(np.concatenate([Y[k][:, None], X[k][:, None], np.full((k.sum(), 1), i), np.clip(w[k], -.5, 1.5) @ self.P[self.F[i]], fora[k][:, None]], 1))
        q = np.concatenate(L); q = q[np.lexsort((q[:, 6], q[:, 1], q[:, 0]))]; novo = np.ones(len(q), bool); novo[1:] = (q[1:, 0] != q[:-1, 0]) | (q[1:, 1] != q[:-1, 1]); q = q[novo]
        if not hasattr(self, 'D'): self.D = self.dentro()
        d = self.D[q[:, 0].astype(int), q[:, 1].astype(int)]; return q[(d < 0) | faces[d]]

    def amostra(self, uv): return self.px[np.clip((uv[:, 1] * self.H).astype(int), 0, self.H - 1), np.clip((uv[:, 0] * self.W).astype(int), 0, self.W - 1), :3]


def ferro(M):
    """Faces das ferragens de antes: a argola pardacenta e os botões cinzentos."""
    c, q = M.ci, M.C; canto = (q[:, 2] > .834) & (q[:, 2] < .905) & (np.abs(q[:, 0]) > .026) & (np.abs(q[:, 0]) < .094)
    return canto & (c[:, 0] > c[:, 2] + .08) & (c[:, 0] < .66) & (c[:, 0] < c[:, 1] + .16)




def vizinhos(fonte, cor, alvo, k=24):
    """Cor de cada ponto pela média dos mais próximos de uma fonte limpa."""
    if len(fonte) > 30000: i = np.random.RandomState(1).permutation(len(fonte))[:30000]; fonte, cor = fonte[i], cor[i]
    a = KDTree(len(fonte)); d = fonte.shape[1]
    for i, p in enumerate(fonte): a.insert(tuple(p) + (0,) * (3 - d), i)
    a.balance(); s = np.zeros((len(alvo), 3))
    for i, p in enumerate(alvo): r = a.find_n(tuple(p) + (0,) * (3 - d), k); w = np.array([1 / (q[2] + 1e-3) for q in r]); s[i] = (cor[[q[1] for q in r]] * w[:, None]).sum(0) / w.sum()
    return s


def dilata(r, c, m, k):
    a = np.zeros((r.max() + 2 * k + 2, c.max() + 2 * k + 2), bool); a[r[m] + k, c[m] + k] = True; b = a.copy()
    for i in range(-k, k + 1):
        for j in range(-k, k + 1): b |= np.roll(np.roll(a, i, 0), j, 1)
    return b[r + k, c + k]


jeans = lambda c: (c[:, 2] > c[:, 0] * 1.55) & (c[:, 2] > c[:, 1] * 1.22) & (c[:, 0] < .40)
AMOSTRAS = dict(ouro=((.40, .23, .07), (.80, .53, .16), (1., .87, .50)), prata=((.33, .37, .45), (.62, .67, .75), (.93, .95, .98)), jeans=((.18, .38, .58), (.24, .47, .68), (.30, .55, .76)), vermelho=((.66, .10, .10), (.88, .19, .17), (.97, .36, .30)), creme=((.80, .70, .56), (.96, .91, .80), (1., .98, .92)),
                verde=((.09, .45, .24), (.20, .67, .36), (.45, .80, .50)), rosa=((.74, .24, .42), (.95, .45, .60), (1., .66, .74)), tinta=((.09, .06, .07), (.11, .08, .09), (.14, .10, .11)), pau=((.52, .36, .20), (.80, .62, .38), (.92, .78, .54)))


class Pecas:
    """Peças novas: cada uma com uma cor de AMOSTRAS e um tom de 0 (sombra) a 1 (luz) por canto."""
    def __init__(self, bm, W, H, pesos): self.bm, self.W, self.H = bm, W, H; self.uvl = bm.loops.layers.uv.active; self.dl = bm.verts.layers.deform.active; self.pesos = pesos; self.n = 0

    @staticmethod
    def tinta(px):
        """As amostras ficam na metade da textura que é do rosto, embaixo, onde nenhuma face chega."""
        for i, c in enumerate(AMOSTRAS.values()):
            t = np.clip((np.arange(260) - 30) / 200, 0, 1)[:, None]; c = np.array(c); m = np.where(t < .5, c[0] + (c[1] - c[0]) * t * 2, c[1] + (c[2] - c[1]) * (t * 2 - 1)); x = px.shape[1] // 2 + 120 + i * 130; px[60:320, x:x + 110, :3] = m[:, None]; px[60:320, x:x + 110, 3] = 1

    def uv(self, cor, tom): i = list(AMOSTRAS).index(cor); return ((self.W // 2 + 120 + i * 130 + 55) / self.W, (60 + 30 + 200 * float(np.clip(tom, 0, 1))) / self.H)

    def poe(self, V, faces, cor, tom, peso):
        """V pontos, faces em índices, tom por ponto (ou por face e canto); vira cada face para fora do miolo pela ordem dada."""
        vs = []
        for p in V:
            v = self.bm.verts.new(tuple(p))
            for g, w in peso.items(): v[self.dl][g] = w
            vs.append(v)
        for f in faces:
            nf = self.bm.faces.new([vs[i] for i in f]); nf.smooth = True; self.n += 1
            for l, i in zip(nf.loops, f): l[self.uvl].uv = self.uv(cor if isinstance(cor, str) else cor[i], tom[i])

    def grade(self, G, cor, tom, peso, volta=True, tampas=False):
        """G (n, m, 3): anéis de m pontos, fechados na segunda direção (e na primeira, se volta)."""
        n, m = G.shape[:2]; F = []
        for i in range(n if volta else n - 1):
            for j in range(m): a, b, c, d = i * m + j, i * m + (j + 1) % m, ((i + 1) % n) * m + (j + 1) % m, ((i + 1) % n) * m + j; F += [(a, b, c), (a, c, d)]
        V = G.reshape(-1, 3); t = np.asarray(tom, float).ravel()
        if tampas:
            for e, s in ((0, 1), (n - 1, -1)): V = np.concatenate([V, G[e].mean(0)[None]]); t = np.append(t, t[e * m:(e + 1) * m].mean()); k = len(V) - 1; F += [(k, e * m + (j + 1) % m, e * m + j)[::s] for j in range(m)]
        q = V[np.array(F)]; vol = np.einsum('ij,ij->', q[:, 0], np.cross(q[:, 1], q[:, 2]))        # volume com sinal: as faces olham para fora
        self.poe(V, F if vol > 0 else [f[::-1] for f in F], cor, t, peso)


def argola(pc, c, u, v, n, a, b, peso):
    """Argola retangular de cantos redondos, em fita grossa: a e b são as meias medidas até o meio do metal. O lado de cima, que corre por dentro da
    dobra da alça, só entra um pouco nela: inteiro, aparecia pelas frestas do pano."""
    r = .0048; cam = [(a - r - .0045, b, 0, 1)][:0]
    for q, (sx, sy) in ((1, (-1, 1)), (2, (-1, -1)), (3, (1, -1)), (0, (1, 1))):
        for k in np.linspace(0, 1, 5): g = np.pi / 2 * (q + k); cam.append((sx * (a - r) + r * np.cos(g), sy * (b - r) + r * np.sin(g), np.cos(g), np.sin(g)))
    cam = [(-a + r + .005, b, 0, 1)] + cam + [(a - r - .005, b, 0, 1)]; G, T = [], []
    for x, y, nx, ny in cam:
        f = uni(nx * u + ny * v); p = c + x * u + y * v; g = np.linspace(0, 2 * np.pi, 8, endpoint=False) + np.pi / 8; e = lambda s: np.sign(s) * np.abs(s) ** .7
        G.append(p + np.outer(e(np.cos(g)) * .0021, f) + np.outer(e(np.sin(g)) * .0016, n)); T.append(.50 + .30 * np.clip(np.sin(g), -1, 1) + .22 * (np.cos(g) * f[2]))
    pc.grade(np.array(G), 'ouro', T, peso, volta=False, tampas=True)


def botao(pc, c, n, peso, raio=.0102):
    """Botão de encaixe: calota no meio de uma aba, deitado sobre o jeans."""
    u = uni(np.cross((0, 0, 1), n)); v = np.cross(n, u); perf = np.array([(.30, .0062, .92), (.56, .0055, .82), (.70, .0042, .55), (.74, .0033, .12), (.80, .0036, .62), (.93, .0033, .86), (1., .0020, .55), (1., -.0040, .20)]); g = np.linspace(0, 2 * np.pi, 16, endpoint=False)
    G = np.array([c + h * n + r * raio * (np.outer(np.cos(g), u) + np.outer(np.sin(g), v)) for r, h, _ in perf]); T = np.array([t + .12 * np.sin(g) * (r > .2) for r, _, t in perf]); pc.grade(G, 'prata', T, peso, volta=False, tampas=True)
    # o traço em volta é uma arruela escura: a casca do contorno afunda no jeans e saía aos pedaços
    pc.grade(np.array([c + h * n + r * (np.outer(np.cos(g), u) + np.outer(np.sin(g), v)) for r, h in ((raio * .9, .0016), (raio + .0009, .0013), (raio + .0013, .0003), (raio + .0010, -.0040))]), 'tinta', np.full(64, .5), peso, volta=False, tampas=True)


# a casca de traço das pás entra só na malha de perto (_corta_fina): reduzida junto com o corpo, ela engolia as pás nas malhas de longe
TRACOS = []


def catavento(pc, c, n, baixo, peso, R=.0285, giro=.32):
    """Quatro pás de papel dobradas de verdade: cada folha sai do miolo, faz a curva e volta com a ponta para o pino.
    A do alto é creme, como na arte: amarela, sumia na camisa. O traço em volta de cada pá é uma casca dela mesma, virada do avesso e com grossura certa:
    quando era uma chapa escura atrás, de lado sobrava dela um risco curvo solto no peito."""
    u = uni(np.cross((0, 0, 1), n)); v = np.cross(n, u); esp, TRACO = .00055, .0009; N = 6
    for i, cor in enumerate(('vermelho', 'creme', 'verde', 'rosa')):
        g = giro + i * np.pi / 2; m = np.cos(g) * u + np.sin(g) * v; k = -np.sin(g) * u + np.cos(g) * v; idx, V, ab = {}, [], []
        for a in range(N + 1):
            for b in range(N + 1 - a): al, be = a / N, b / N; idx[a, b] = len(V); ab.append((al, be)); V.append(c + m * al * R + k * (.47 * R * np.sin(np.pi * be) ** .9) * (1 + .15 * al) + n * (.0105 * (1 - np.cos(np.pi * be)) / 2 - .0012 * (1 - al)))
        V, ab = np.array(V), np.array(ab); F = [f for a in range(N) for b in range(N - a) for f in ([(idx[a, b], idx[a + 1, b], idx[a, b + 1])] + ([(idx[a + 1, b], idx[a + 1, b + 1], idx[a, b + 1])] if a + b < N - 1 else []))]
        nv = np.zeros_like(V)
        for f in F: q = np.cross(V[f[1]] - V[f[0]], V[f[2]] - V[f[0]]); nv[list(f)] += q
        nv /= np.linalg.norm(nv, axis=1)[:, None]; nf = len(V); tr = TRACO * suave(.66, .50, ab[:, 1])[:, None]        # na ponta que volta ao pino, e por dentro da dobra, a casca some: ali furava a folha
        # direito e avesso: a folha é colorida do lado de fora e mais clara do lado que a dobra mostra
        roda = [idx[a, 0] for a in range(N + 1)] + [idx[N - b, b] for b in range(1, N + 1)] + [idx[0, b] for b in range(N - 1, 0, -1)]; F2 = F + [tuple(j + nf for j in f[::-1]) for f in F]
        rm = {}; mi = V[roda].mean(0); extra, casca = [], []
        for j, p in enumerate(roda): e = V[roda[(j + 1) % len(roda)]] - V[roda[j - 1]]; f = uni(np.cross(e, nv[p])); f = f if f @ (V[p] - mi) > 0 else -f; rm[p] = 2 * nf + j; extra.append(V[p] + f * esp * 1.1); casca.append(V[p] + f * (esp * 1.1 + TRACO * suave(.52, .32, ab[p, 1])))
        for p, q in zip(roda, roda[1:] + roda[:1]): F2 += [(q, p, rm[p]), (q, rm[p], rm[q]), (rm[q], rm[p], p + nf), (rm[q], p + nf, q + nf)]
        dentro = .30 + .45 * ab[:, 0] + .10 * ab[:, 1]; fora = .95 - .50 * np.sin(np.pi * np.clip(ab[:, 1], 0, 1)) * (ab[:, 1] < .5) - .1 * (ab[:, 1] >= .5); T = np.concatenate([dentro, fora, dentro[roda]]); pc.poe(np.concatenate([V + nv * esp, V - nv * esp, np.array(extra)]), F2, cor, T, peso); TRACOS.append((np.concatenate([V + nv * esp, V - nv * (esp + tr), np.array(casca)]), [q[::-1] for q in F2], 'tinta', np.full(len(T), .5), peso))
    pt = c + n * .0118; g = np.linspace(0, 2 * np.pi, 8, endpoint=False); G = np.array([pt + h * n + r * (np.outer(np.cos(g), u) + np.outer(np.sin(g), v)) for r, h in ((.0012, .0022), (.0026, .0012), (.0030, -.0006), (.0022, -.0022))]); pc.grade(G + 0, 'ouro', np.repeat([.95, .75, .45, .2], 8), peso, volta=False, tampas=True)
    G = np.array([p + .0015 * (np.outer(np.cos(g), (1, 0, 0)) + np.outer(np.sin(g), uni(np.cross((1, 0, 0), baixo[-1] - baixo[0])))) for p in baixo]); pc.grade(G, 'pau', np.tile(.55 + .35 * np.cos(g), len(G)), peso, volta=False, tampas=True)
    # o eixo que liga o cabinho às pás
    G = np.array([c + h * n + .0011 * (np.outer(np.cos(g), u) + np.outer(np.sin(g), v)) for h in (.0115, -.0030)]); pc.grade(G, 'pau', np.full(16, .4), peso, volta=False, tampas=True)


def limpa_pintura(M):
    """Refaz jeans e camisa onde havia fivela, botão e catavento pintados."""
    px = M.px; q = M.C; azul = M.azul; perto = (np.abs(q[:, 0]) < .10) & (q[:, 2] > .815) & (q[:, 2] < .925)
    for tipo, cl in (('jeans', azul), ('camisa', M.camisa & ~azul)):
        t = M.texels(perto & cl); r, c = t[:, 0].astype(int), t[:, 1].astype(int); X = t[:, 3:6]; cor = px[r, c, :3].astype(float); ax, z = np.abs(X[:, 0]), X[:, 2]; fr = X[:, 1] < 0; alca = M.alca[t[:, 2].astype(int)]
        if tipo == 'jeans':
            suja = dilata(r, c, ~jeans(cor), 3)
            lingua = np.where(fr, (ax > .0535) & (ax < .0755) & (z > .8375), (ax > .0375) & (ax < .0625) & (z > .8345)); aba = np.where(fr, (ax > .0535) & (z > .8600), (ax > .027) & (z > .8505) & (ax < .070) & ((z > .8625) | (ax > .034))); mask = np.where(alca, suja & (z < .906), lingua | aba | suja & (ax > .026) & (z > .823))
            cata = fr & ~alca & (X[:, 0] > -.0235) & (X[:, 0] < .054) & (z > .8195) | fr & ~alca & (X[:, 0] > .002) & (X[:, 0] < .026) & (z > .8155) & (X[:, 1] > -.1365)
        else:
            # some também a sombra pintada rente à borda do peitoral, que ficaria interrompida: ali o jogo já desenha o traço
            suja = dilata(r, c, (cor[:, 2] > cor[:, 0] * .60) | (cor[:, 0] < .70), 5) & fr & (X[:, 0] > -.006) & (X[:, 0] < .062) & (z < .908); beira = z < np.where(fr, M.topo(X[:, 0]) + .0085, .8735)
            mask = np.where(fr, (ax > .040) & (ax < .096) & (z > .858) & (z < .903) | (ax < .060) & beira | suja, (ax > .024) & (ax < .078) & (z > .845) & (z < .892) | (ax < .060) & beira); cata = np.zeros(len(z), bool)
        passa = np.ones(len(z)) if tipo == 'jeans' else np.where(suja | beira, 1, suave(.904, .890, z) * np.where(fr, suave(.040, .047, ax) * suave(.096, .088, ax), suave(.024, .031, ax) * suave(.078, .070, ax)))
        for sy in (True, False):
            for parte in ((True, False) if tipo == 'jeans' else (None,)):
                k = (fr == sy) & (True if parte is None else alca == parte); a = k & mask
                if not a.any(): continue
                f = k & ~mask & ~cata; med = np.median(cor[f], 0); f &= np.abs(cor - med).max(1) < (.075 if tipo == 'jeans' else .13); cor[a] += (vizinhos(X[f], cor[f], X[a]) - cor[a]) * passa[a, None]; print('[rep] limpa', tipo, 'frente' if sy else 'costas', 'alça' if parte else '', int(a.sum()), 'de', int(f.sum()))
        # o catavento pintado: a mesma altura a partir da borda do peitoral, do lado direito, que é limpo
        eixo = -.0011; topo = M.topo; h = z - topo(X[:, 0]); w = cata * suave(-.0235, -.0205, X[:, 0]) * suave(.0575, .0535, X[:, 0]); a = w > 0
        if not a.any(): px[r, c, :3] = cor; continue
        f = fr & ~alca & ~cata & (X[:, 0] < -.004) & (X[:, 0] > -.0625) & (z > .816)
        lado = -(X[a, 0] - eixo) + eixo; lado = np.minimum(lado, -.0265); novo = vizinhos(np.stack([X[f, 0], h[f]], 1), cor[f], np.stack([lado, h[a]], 1), 4); cor[a] = cor[a] * (1 - w[a, None]) + novo * w[a, None]; px[r, c, :3] = cor


def amarelo(px, M):
    """Os riscos claros da camisa eram quase verdes: o shader (Villager.shader, Surf) separa pele de pano por vermelho menos verde, e neles, abaixo de
    0,10, trocava a sombra quente e macia pela fria e recortada, com a auto-sombra em pontos. Continuam claros, mas amarelos."""
    r, g, b = (px[:, :M.W // 2, i].copy() for i in range(3)); k = suave(.76, .84, r) * suave(.60, .68, g) * suave(.62, .54, b) * suave(.16, .24, r - b); d = r - g; alvo = .118 + .5 * np.clip(d - .118, 0, None); alvo = np.maximum(alvo, d); falta = (alvo - d) * k
    r2 = np.minimum(r + falta * .55, .985); g2 = np.minimum(g, r2 - (d + falta)); px[:, :M.W // 2, 0] = r2; px[:, :M.W // 2, 1] = np.where(k > 0, g2, g); px[:, :M.W // 2, 2] = b - falta * .9; print('[rep] amarelo', int((falta > .004).sum()), 'texels')


def pinta(o, px, texels):
    px = px.copy(); M = Malha(o, px); me = o.data; bm = bmesh.new(); bm.from_mesh(me); marca = bm.faces.layers.int.new('tampa'); bm.faces.ensure_lookup_table(); bm.verts.ensure_lookup_table(); uvl = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.active; fe = ferro(M); sai = set(np.where(fe)[0].tolist()); grupo = {g.name: g.index for g in o.vertex_groups}
    media = lambda vs: {g: w / len(vs) for g, w in __import__('functools').reduce(lambda d, v: {**d, **{g: d.get(g, 0) + w for g, w in bm.verts[v][dl].items()}}, vs, {}).items()}
    quadro = {}
    for k in CANTOS:        # onde estava cada argola: meio, eixos e meias medidas
        vs = np.unique(M.F[fe & canto(M.C, k)]); p = M.P[vs]; c = (p.min(0) + p.max(0)) / 2; _, _, e = np.linalg.svd(p - p.mean(0)); u, n = e[0], e[2]; u = u * np.sign(u[0]); n = n * np.sign(n[1] * CANTOS[k][1]); v = np.cross(n, u); v = v * np.sign(v[2]); q = (p - c) @ np.stack([u, v, n], 1); lo, hi = np.percentile(q, 2, axis=0), np.percentile(q, 98, axis=0); quadro[k] = [c + np.stack([u, v, n], 1) @ ((lo + hi) / 2), u, v, n, (hi - lo) / 2, media(vs.tolist())]
        print('[rep] argola', k, quadro[k][0].round(4), 'u', u.round(2), 'n', n.round(2), 'meias', (hi - lo).round(4) / 2)
    botoes, vis = {}, set()
    for v in bm.verts:
        if v.index in vis: continue
        pil, kk = [v], []; vis.add(v.index)
        while pil:
            a = pil.pop(); kk.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b.index not in vis: vis.add(b.index); pil.append(b)
        p = np.array([a.co[:] for a in kk])
        if len(kk) < 80 and .83 < p[:, 2].min() and p[:, 2].max() < .90:
            sai |= {f.index for a in kk for f in a.link_faces}
            if p[:, 2].max() < .870: c = (p.min(0) + p.max(0)) / 2; botoes[[k for k, s in CANTOS.items() if s[0] * c[0] > 0 and s[1] * c[1] > 0][0]] = (c, media([a.index for a in kk]))
    lasca = np.any([canto(M.C, k) for k in CANTOS], 0) & ~M.azul & ~M.camisa & ~fe; lasca |= (np.linalg.norm(M.P[M.F] - (.0605, -.1003, .8821), axis=2) < .0012).any(1); print('[rep] lascas', [(i, M.C[i].round(3).tolist(), M.ci[i].round(2).tolist()) for i in np.where(lasca)[0]]); sai |= set(np.where(lasca)[0].tolist())
    print('[rep] ferragens fora', len(sai), 'faces; botões', {k: b[0].round(4).tolist() for k, b in botoes.items()})
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index in sai], context='FACES')
    furo = [e for e in bm.edges if e.is_boundary and any(canto(np.array([(e.verts[0].co + e.verts[1].co)[:]]) / 2, k)[0] for k in CANTOS)]; novas = bmesh.ops.holes_fill(bm, edges=furo, sides=30)['faces']; print('[rep] furos', len(furo), 'bordas', len(novas), 'tampas')
    for f in novas:
        f.smooth = True; f[marca] = 1
        for l in f.loops: l[uvl].uv = Pecas(bm, M.W, M.H, None).uv('jeans', .20)
    if novas: bmesh.ops.triangulate(bm, faces=novas)
    bm.verts.index_update(); bm.faces.index_update(); bm.to_mesh(me); me.update()
    # pintura por baixo
    M = Malha(o, px); bm.faces.ensure_lookup_table()
    M.alca = np.zeros(len(M.F), bool); cx = (np.abs(M.C[:, 0]) < .1) & (M.C[:, 2] > .83) & (M.C[:, 2] < .93) & M.azul; vis = set()
    for f0 in np.where(cx)[0].tolist():        # a alça é o pedaço de jeans que, dentro da caixa, chega ao alto dela
        if f0 in vis: continue
        pil, kk = [f0], []; vis.add(f0)
        while pil:
            a = pil.pop(); kk.append(a)
            for e in bm.faces[a].edges:
                for g in e.link_faces:
                    if g.index not in vis and cx[g.index]: vis.add(g.index); pil.append(g.index)
        M.alca[kk] = M.C[kk, 2].max() > .915; print('[rep] pedaço de jeans', len(kk), M.C[kk].min(0).round(3), M.C[kk].max(0).round(3))
    pano = np.where(M.azul & ~M.alca)[0]; av = BVHTree.FromPolygons(M.P.tolist(), M.F[pano].tolist()); xs = np.linspace(-.05, .05, 11)
    ys = np.array([max(z for z in np.arange(.86, .885, .0004) if (lambda h: h is not None and h.y < -.09)(av.ray_cast((x, -.3, z), (0, 1, 0))[0])) for x in xs]); co = np.polyfit(xs, ys, 2); M.topo = lambda x: np.polyval(co, np.clip(x, -.055, .055)); print('[rep] borda do peitoral', ys.round(4))
    limpa_pintura(M); amarelo(px, M); listras(px, M); Pecas.tinta(px)
    cam = np.where(M.camisa & (M.C[:, 1] > .05) & (M.uv[:, :, 0].max(1) < .5))[0]
    for f in bm.faces:        # o buraco que dá para a camisa, por trás da aba das costas, leva a cor da camisa; o da alça fica de jeans
        if f[marca] and f.calc_center_median().y > 0 and min(v.co.z for v in f.verts) < .872:
            g = cam[np.linalg.norm(M.C[cam] - np.array(f.calc_center_median()), axis=1).argmin()]
            for l in f.loops: l[uvl].uv = Vector(M.uv[g].mean(0))
    # peças novas
    arv = BVHTree.FromPolygons(M.P.tolist(), M.F.tolist()); pc = Pecas(bm, M.W, M.H, grupo)
    for k, (c, u, v, n, (a, b, _), w) in quadro.items(): 
        argola(pc, c, u, v, n, a - .0021, b - .0021, w)
        if k in ('FD', 'TE'):        # nestas duas a dobra da alça é fendida, e pela fenda se via a camisa: um rolinho de jeans por dentro
            g = np.linspace(0, 2 * np.pi, 8, endpoint=False); G = np.array([c + x * u + (b - .0021 + (.0018 if k == 'TE' else 0)) * v + e * (np.outer(np.cos(g) * .0040, v) + np.outer(np.sin(g) * .0030, n)) for x, e in (((-.002, .3), (.004, 1), (a - .0075, 1), (a - .0062, .7)) if k == 'FD' else ((-a + .0062, .7), (-a + .0075, 1), (-.002, 1), (.008, .3)))]); pc.grade(G, 'jeans', np.tile(.10 + .12 * np.cos(g), 4), w, volta=False, tampas=True)
    for k, (c, w) in botoes.items():
        s = CANTOS[k][1]; H = [arv.ray_cast((c[0] + dx, s * .3, c[2] + dz), (0, -s, 0)) for dx in (-.006, 0, .006) for dz in (-.006, 0, .006)]; n = uni(np.mean([h[1][:] for h in H], 0)); pt = np.mean([h[0][:] for h in H], 0); print('[rep] botão', k, pt.round(4), 'n', n.round(2)); botao(pc, pt + n * .0006 + np.array((-CANTOS[k][0] * .0015, 0, 0)), n, w)
    x, z = .0215, .8615; H = [arv.ray_cast((x + dx, -.3, z + dz), (0, 1, 0)) for dx in (-.015, 0, .015) for dz in (-.02, -.01, 0, .01)]; n = uni(np.mean([h[1][:] for h in H], 0)); n = uni(n * (1, 1, .5)); frente = min(h[0].y for h in H); c = np.array((x, frente, z)); roda = [c + .029 * (np.cos(g) * uni(np.cross((0, 0, 1), n)) + np.sin(g) * np.cross(n, uni(np.cross((0, 0, 1), n)))) for g in np.linspace(0, 2 * np.pi, 16)]; folga = min((q - np.array(h[0][:])) @ n * -1 if h[0] is None else (q - np.array(h[0][:])) @ n for q in roda for h in [arv.ray_cast(tuple(q + n * .1), tuple(-n))]); c = c + n * (.0050 - folga); bolso = [arv.ray_cast((x - .004, -.3, q), (0, 1, 0))[0].y for q in (.812, .816, .820, .824, .828)]; print('[rep] catavento', c.round(4), 'n', n.round(2), 'bolso y', np.round(bolso, 4))
    cabo = []        # rente ao jeans, da trás do miolo até dentro do bolso
    for t in np.linspace(0, 1, 7):
        q = np.array((x - .006 * t, 0, z + .003 - (z + .003 - .812) * t)); h = arv.ray_cast((q[0], -.3, max(q[2], .8265)), (0, 1, 0))[0]; q[1] = h.y - .0022 + max(.8265 - q[2], 0) * .24; cabo.append(q)
    print('[rep] cabinho', [k.round(4).tolist() for k in cabo]); catavento(pc, c, n, np.array(cabo), {grupo['Spine']: 1.}); o['catavento'] = [float(k) for k in c]; o['catavento_n'] = [float(k) for k in n]
    bmesh.ops.recalc_face_normals; print('[rep] peças novas', pc.n, 'faces'); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.faces.layers.int.remove(marca); FINA['M'] = M; bm.to_mesh(me); bm.free(); me.update()
    return px


def formas(o, ros, cab):
    # sem o traço da casca nos botões (têm o deles) nem nas pás do catavento, que ficavam riscadas
    me = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); c = np.array(o['catavento']); vi = np.array([l.vertex_index for l in me.loops]); u = np.array([l.uv[:] for l in me.uv_layers[0].data]); px0 = (u[:, 0] * 4096 - 2048 - 120) / 130; k = (u[:, 0] > .5) & (u[:, 1] < .165) & (P[vi, 2] < .95); i = np.floor(px0).astype(int); L = list(AMOSTRAS)
    sem = k & (np.isin(i, [L.index('prata'), L.index('tinta')]) | (np.linalg.norm(P[vi] - c, axis=1) < .035) & (i != L.index('jeans'))); b = me.uv_layers['boca'].data
    for j in np.where(sem)[0]: b[j].uv = (.06, b[j].uv[1])
    print('[rep] sem traço', int(sem.sum()), 'cantos')
    pingos(o, ros)
    piteira(o, ros)
    boca_do_doce(o, ros)
    nuca(o)


def no_braco(osso, p):
    """0 no ombro, 1 no cotovelo, 2 no punho, e a distância ao osso."""
    p = np.array(p); ing = 'Left' if p[0] > 0 else 'Right'; a, b, c = (osso[ing + k] for k in ('Arm', 'ForeArm', 'Hand')); r = []
    for i, (q, e) in enumerate(((a, b - a), (b, c - b))): t = float(np.clip((p - q) @ e / (e @ e), 0, 1.15 if i else 1)); r.append((np.linalg.norm(p - q - t * e), i + t))
    return min(r)[::-1]


def listras(px, M):
    """A pintura da Meshy quebra a borda da listra em cada emenda da textura, coisa de meio milímetro que o cotovelo dobrado estica. Mede-se onde cada
    borda passa em volta do braço, ajusta-se uma curva lisa e a passagem de uma cor à outra é repintada sobre ela, com o mesmo risco escuro e as cores do pano de cada lado."""
    osso = {b.name: np.array(b.head_local) for b in [a for a in bpy.data.objects if a.type == 'ARMATURE'][0].data.bones}
    for ing, sg in (('Left', 1), ('Right', -1)):
        a, p = osso[ing + 'Arm'], osso[ing + 'Hand']; comp = np.linalg.norm(p - a); d = (p - a) / comp; e1 = uni(np.cross(d, (0, 1, 0))); e2 = np.cross(d, e1); fs = (M.C - a) @ d; raio = M.C - a - fs[:, None] * d
        # o flanco da camisa, logo abaixo da axila, olha para o braço e fica de fora; o que se repinta some a 1 mm dele
        perto = M.camisa & ~M.azul & (M.C[:, 0] * sg > .100) & (M.C[:, 2] < .93) & (fs > .010) & (fs < comp * .92) & (np.linalg.norm(raio, axis=1) < .085); braco = (raio * M.N).sum(1) > .15 * np.linalg.norm(raio, axis=1) * np.linalg.norm(M.N, axis=1)
        T = M.texels(perto & braco); Q = M.texels(~(perto & braco) & (M.C[:, 0] * sg > .095) & (M.C[:, 2] < .95) & (fs > -.010) & (fs < comp * .95) & (np.linalg.norm(raio, axis=1) < .100))[:, 3:6][::5]; aq = KDTree(len(Q)); [aq.insert(v, i) for i, v in enumerate(Q)]; aq.balance()
        r, c, X = T[:, 0].astype(int), T[:, 1].astype(int), T[:, 3:6]; cor = px[r, c, :3].astype(float); q = X - a; sx = q @ d; g = np.arctan2(q @ e2, q @ e1); verde = cor[:, 1] > cor[:, 0] * 1.02
        A = np.radians(np.arange(-180, 180, 3.)); S = np.arange(.03, comp * .92, .0004); E = np.full((len(A), 4), np.nan); ordem = np.argsort(g); go = g[ordem]
        for i, x in enumerate(A):
            k = np.concatenate([ordem[slice(*np.searchsorted(go, (x + v - .035, x + v + .035)))] for v in (-2 * np.pi, 0, 2 * np.pi)]); h = np.floor((sx[k] - S[0]) / .0004).astype(int); u = (h >= 0) & (h < len(S)); n = np.bincount(h[u], minlength=len(S)); v = np.bincount(h[u], verde[k][u], len(S)); ok = n > 0
            if ok.sum() < 50: continue
            m = np.interp(S, S[ok], v[ok] / n[ok]) > .5; m = np.convolve(m, np.ones(9) / 9, 'same') > .5; z = np.where(m[1:] != m[:-1])[0]
            if len(z) >= 4 and m[z[0] + 1]: E[i] = S[z[:4]] + .0004
        serie = lambda v: np.stack([np.ones(len(v))] + [h(i * v) for i in range(1, 6) for h in (np.cos, np.sin)], 1); B, Bg = serie(A), serie(g); novo = cor.copy(); mm, U, V, folga = [], [], [], []
        for j in range(4):
            k = np.isfinite(E[:, j])
            for _ in range(6): x = np.linalg.lstsq(B[k], E[k, j], rcond=None)[0]; f = B @ x; k = np.isfinite(E[:, j]) & (np.abs(E[:, j] - f) < .0045)
            D = np.interp(A, A[k], (E[:, j] - f)[k], period=2 * np.pi); mm.append((int(k.sum()), round(float(np.abs(D).max() * 1000), 2))); sinal = 1 if j % 2 == 0 else -1        # + para dentro do verde
            U.append((sx - Bg @ x) * sinal); V.append(U[-1] - np.interp(g, A, D, period=2 * np.pi) * sinal); folga.append(np.interp(g, A, np.max([np.abs(np.roll(D, z)) for z in range(-3, 4)], 0), period=2 * np.pi))
        # quem está longe de toda borda guarda a cor do pano; o corte médio das oito bordas dá o risco escuro e a passagem de uma cor à outra
        limpo = np.min(np.abs(V), 0) > .0026; fv, fa = limpo & verde, limpo & ~verde & (sx > .02); P0 = np.arange(-.0030, .00301, .0002); corte = []
        for j in range(4): k = np.floor((V[j] - P0[0]) / .0002 + .5).astype(int); corte.append([np.median(cor[k == n], 0) if (k == n).sum() > 20 else np.full(3, np.nan) for n in range(len(P0))])
        corte = np.nanmean(corte, 0); corte = np.stack([np.convolve(np.pad(corte[:, n], 1, 'edge'), (.25, .5, .25), 'valid') for n in range(3)], 1); ma, mv = corte[:3].mean(0), corte[-3:].mean(0)
        dq = np.array([aq.find(v)[2] for v in X])
        for j in range(4):
            u = U[j]; b = .0024 + folga[j]; w = suave(b + .0010, b, np.abs(u)); k = np.where((w > 0) & (sx > .012))[0]; w[k] *= suave(.0002, .0010, dq[k]); lista = []
            for fonte, media in ((fa, ma), (fv, mv)): z = fonte & (np.abs(u) < .020); lista.append(vizinhos(X[z], cor[z], X[k]) / media)
            t_ = suave(-.0008, .0008, u[k])[:, None]; tom = lista[0] * (1 - t_) + lista[1] * t_; y = np.stack([np.interp(u[k], P0, corte[:, n]) for n in range(3)], 1) * tom; novo[k] += (np.clip(y, 0, 1) - novo[k]) * w[k, None]
        px[r, c, :3] = novo; print('[rep] listras', ing, len(T), 'texels; bordas (ângulos medidos de', len(A), ', desvio em mm):', mm, 'amarelo', ma.round(2), 'verde', mv.round(2), 'risco', corte[len(P0) // 2].round(2))


def mangas(o, bm, M, voltas=2):
    """As listras são pintadas atravessando triângulos de 1 cm. Com o cotovelo dobrado cada triângulo estica de um jeito, e a borda reta virava um
    degrau por triângulo. Os pesos do cotovelo são uma conta lisa sobre o lugar do ponto (mor_esqueleto.membro): com mais pontos, a dobra e a borda
    ficam lisas. A primeira volta divide a manga toda; a segunda, só a faixa das bordas de listra. Cada ponto novo vai para a curva que as normais das
    pontas pedem (o meio de um arco), e os antigos não saem do lugar: a manga fica mais redonda, com a mesma silhueta."""
    osso = {b.name: np.array(b.head_local) for b in [a for a in bpy.data.objects if a.type == 'ARMATURE'][0].data.bones}; uvl = bm.loops.layers.uv.active; antes = len(bm.faces)
    bm.verts.index_update(); GROSSA.update(P=np.array([v.co[:] for v in bm.verts]), A=np.array([[v.index for v in e.verts] for e in bm.edges]), T=[[v.index for v in f.verts] for f in bm.faces])

    for volta in range(voltas):
        bm.faces.ensure_lookup_table(); bm.verts.ensure_lookup_table(); bm.normal_update(); alvo = []
        for f in bm.faces:
            c = f.calc_center_median()
            if abs(c.x) < .115: continue
            t, d = no_braco(osso, c)
            if not .42 < t < 1.93 or d > .075: continue
            cor = M.amostra(np.array([(sum((l[uvl].uv for l in f.loops), Vector((0, 0))) / len(f.loops))[:]]))[0]
            if not (cor[1] > cor[2] * 1.6 and cor[1] > cor[0] * .6): continue        # só a manga: nem mão nem jeans
            if volta:        # perto de uma borda de listra: a pintura muda de cor dentro da face ou logo ao lado
                q = [np.array(l[uvl].uv) for l in f.loops]; m = sum(q) / 3; A = M.amostra(np.array([m + (x - m) * 1.6 for x in q] + [m + (q[i] + q[i - 1] - 2 * m) * .8 for i in range(3)] + [m])); v = A[:, 1] > A[:, 0] * 1.05
                if v.all() or not v.any(): continue
            alvo.append(f)
        velhos = {v: (v.co.copy(), v.normal.copy()) for f in alvo for v in f.verts}; ar = list({e for f in alvo for e in f.edges}); meio = {}
        for e in ar: a, b = (velhos.get(v) or (v.co.copy(), v.normal.copy()) for v in e.verts); d = b[0] - a[0]; meio[tuple(((a[0] + b[0]) / 2).to_tuple(6))] = (a[0] + b[0]) / 2 + (b[1] * d.dot(b[1]) - a[1] * d.dot(a[1])) / 8 * (a[1].dot(b[1]) > .35)
        r = bmesh.ops.subdivide_edges(bm, edges=ar, cuts=1, use_grid_fill=True); n = 0
        for v in [g for g in r['geom_inner'] if isinstance(g, bmesh.types.BMVert)]:
            k = tuple(v.co.to_tuple(6))
            if k in meio: v.co = meio[k]; n += 1
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
        for f in bm.faces: f.smooth = True
        print('[rep] mangas: volta', volta + 1, len(alvo), 'faces divididas,', n, 'de', len(ar), 'meios postos no arco')
    print('[rep] mangas:', antes, '->', len(bm.faces), 'faces')


# Junto ao ombro os pesos vêm de um alisado que anda de ponto em ponto da malha (mor_esqueleto.membro). Com a manga mais fina ele andaria metade, e a dobra
# da axila, que está boa, ficaria dura e serrilhada: nos braços a conta é feita na malha de antes, e os pontos novos ficam entre os antigos.
GROSSA = {}
_alisa = mor_esqueleto.Corpo.alisa
def _alisa_grossa(self, V, voltas, fator=.5):
    R = _alisa(self, V, voltas, fator)
    if voltas != 8 or not GROSSA: return R
    P, A, T = GROSSA['P'], GROSSA['A'], GROSSA['T']; k = KDTree(self.n); [k.insert(p, i) for i, p in enumerate(self.P)]; k.balance(); ac = [k.find(p) for p in P]; ig = np.array([q[1] for q in ac]); longe = np.array([q[2] for q in ac]) > 1e-4; v = np.array(V, float)[ig]; cheio = v > .995; a, b = A.T; n = len(P); w = 1 / np.maximum(np.linalg.norm(P[a] - P[b], axis=1), 5e-4); den = np.maximum(np.bincount(a, w, n) + np.bincount(b, w, n), 1e-12)
    for _ in range(voltas): v += fator * ((np.bincount(a, w * v[b], n) + np.bincount(b, w * v[a], n)) / den - v)
    v[cheio] = 1        # como membro faz em seguida, mas antes de repartir pelos pontos novos: depois, dava um degrau no meio da listra
    zona = np.where((np.abs(self.P[:, 0]) > .09) & (self.P[:, 2] > .60) & (self.P[:, 2] < .97))[0]; arv = BVHTree.FromPolygons(P.tolist(), T); perto = (np.abs(P[:, 0]) > .08) & (P[:, 2] > .58) & (P[:, 2] < .99); assert not (longe & perto).any()
    for i in zona:
        p, _, f, _ = arv.find_nearest(self.P[i]); q = P[T[f]]; x = np.clip(np.linalg.lstsq(np.vstack([q.T, np.ones(3) * .3]), np.append(p, .3), rcond=None)[0], 0, 1); R[i] = (x / x.sum()) @ v[T[f]]
    return R
mor_esqueleto.Corpo.alisa = _alisa_grossa


def nuca(o):
    """Alguns pontos do pescoço, atrás, ficaram marcados como fundo da boca (a marca é por distância, vista de frente): entre os cabelos da nuca o shader
    pintava ali um pedaço de dente. Voltam a ser pele comum, e nenhuma forma do rosto os mexe."""
    me = o.data; n = len(me.loops); K = me.shape_keys.key_blocks; P = np.array([v.co[:] for v in K['base'].data]); vi = np.zeros(n, int); me.loops.foreach_get('vertex_index', vi); a, b = (np.zeros(n * 2, np.float32) for _ in range(2)); me.uv_layers['rosto'].data.foreach_get('uv', a); me.uv_layers['boca'].data.foreach_get('uv', b); a, b = a.reshape(-1, 2), b.reshape(-1, 2)
    k = (P[vi, 1] > -.03) & ((np.abs(a[:, 1]) < 5) | (b[:, 0] > .3)) & (P[vi, 2] < 1.06); q = np.unique(vi[k]); a[k, 1] = 12; b[k] = (0, 1); me.uv_layers['rosto'].data.foreach_set('uv', a.ravel()); me.uv_layers['boca'].data.foreach_set('uv', b.ravel()); mexe = 0.
    for s in K:
        for i in q.tolist(): mexe = max(mexe, (s.data[i].co - K['base'].data[i].co).length); s.data[i].co = K['base'].data[i].co
    print('[rep] nuca:', len(q), 'pontos marcados de boca', P[q].round(3).tolist(), 'mexiam até mm', round(mexe * 1000, 1))


def emenda(o, ros, cor):
    """A face nova leva a luz de um ovo e a pele em volta a da malha antiga: na bochecha, junto ao maxilar, as duas normais davam um degrau, e a luz
    parava na emenda como a beira de um remendo. A menos de 4 cm da emenda a normal passa a ser a média da pele em volta, dos dois lados."""
    me = o.data; me.calc_normals_split(); n = len(me.loops); vi = np.zeros(n, int); me.loops.foreach_get('vertex_index', vi); N = np.zeros(n * 3, np.float32); me.loops.foreach_get('normal', N); N = N.reshape(-1, 3).astype(float); P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); nv = len(P)
    a, b = (np.zeros(n * 2, np.float32) for _ in range(2)); me.uv_layers['rosto'].data.foreach_get('uv', a); me.uv_layers['boca'].data.foreach_get('uv', b); face = np.abs(a.reshape(-1, 2)[:, 1]) < 5; boca = b.reshape(-1, 2)[:, 0] > .3        # .06 é só "sem traço"
    c = np.maximum(np.bincount(vi, minlength=nv), 1); m = np.stack([np.bincount(vi, N[:, i], nv) for i in range(3)], 1) / c[:, None]; m /= np.linalg.norm(m, axis=1)[:, None] + 1e-9; d_ = np.bincount(vi, face, nv) / c; bo = np.bincount(vi, boca, nv) > 0
    ref = np.median(cor[(d_ > .99) & ~bo], 0); pele = (np.linalg.norm(cor - ref, axis=1) < .26) & (cor[:, 2] > cor[:, 0] * .36) & ~bo & (P[:, 2] > .97) & (P[:, 2] < 1.13); ed = np.array([e.vertices[:] for e in me.edges])
    # na beira da pintura a cor de um ponto mistura com a do vizinho: o que tem pele em volta também é pele, e a face nova é pele inteira
    pele |= (d_ > 0) & ~bo & (P[:, 2] < 1.13); viz = np.maximum(np.bincount(ed.ravel(), minlength=nv), 1); alto = (P[:, 2] > .97) & (P[:, 2] < 1.13) & ~bo
    for _ in range(3): pele |= alto & ((np.bincount(ed[:, 0], pele[ed[:, 1]], nv) + np.bincount(ed[:, 1], pele[ed[:, 0]], nv)) / viz > .6)
    lim = (d_ > 0) & (d_ < 1) & ~bo
    # a emenda também pode ter pontos dobrados, um de cada malha
    sl = np.where(lim)[0]; ts = KDTree(len(sl)); [ts.insert(P[i], j) for j, i in enumerate(sl)]; ts.balance(); dist = np.array([ts.find(p)[2] if q else 9. for p, q in zip(P, pele)]); area = np.zeros(nv)
    for p in me.polygons:
        for v in p.vertices: area[v] += p.area / 3
    perto = np.where(dist < .070)[0]; X, w = P[perto], area[perto]; k = suave(.040, .012, dist[perto]); q = m[perto].copy(); D = np.exp(-((X[:, None] - X[None]) ** 2).sum(2) / (2 * .011 ** 2)); antes = q.copy()
    for _ in range(3):
        G = D * np.clip(q @ q.T, 0, 1) ** 2 * w[None]; r = G @ q; r /= np.linalg.norm(r, axis=1)[:, None] + 1e-12; q = antes * (1 - k[:, None]) + r * k[:, None]; q /= np.linalg.norm(q, axis=1)[:, None]
    novo = m.copy(); novo[perto] = q; kv = np.zeros(nv); kv[perto] = k; w = kv[vi][:, None]; w = np.minimum(w * 4, 1); N = N * (1 - w) + novo[vi] * w; N /= np.linalg.norm(N, axis=1)[:, None]; me.normals_split_custom_set([tuple(x) for x in N])
    print('[rep] emenda:', len(sl), 'pontos;', int((k > .01).sum()), 'normais de pele alisadas; viraram até', round(float(np.degrees(np.arccos(np.clip((q * antes).sum(1), -1, 1))).max())), 'graus')


# A manga fina é só da malha de perto: entra depois que as duas de longe já saíram da malha de antes. Reduzidas a partir da fina, elas perdiam a emenda
# da textura no meio da manga e a listra ganhava um degrau.
FINA = {}
_corta = mor_rosto_vivo.Rosto.corta
def _corta_fina(self, o, cab, cinza):
    if 'M' in FINA:
        n = len(o.data.vertices); bm = bmesh.new(); bm.from_mesh(o.data); M = FINA.pop('M'); mangas(o, bm, M); pc = Pecas(bm, M.W, M.H, None); [pc.poe(*k) for k in TRACOS]; TRACOS.clear(); print('[rep] traço do catavento', pc.n, 'faces'); bm.to_mesh(o.data); bm.free(); o.data.update(); cinza = np.concatenate([cinza, np.zeros(len(o.data.vertices) - n, bool)])
    _corta(self, o, cab, cinza); return fundo_da_boca(self, o)
mor_rosto_vivo.Rosto.corta = _corta_fina


_normais = mor_traje.normais
def agulhas(o):
    """A mão tem pontos longe da roda de vizinhos deles: em repouso ficam deitados na palma, com o punho dobrado viram espinho. Voltam para a roda, com o peso dela."""
    me = o.data; viz = {}
    for e in me.edges:
        a, b = e.vertices; viz.setdefault(a, []).append(b); viz.setdefault(b, []).append(a)
    P = np.array([v.co[:] for v in me.vertices]); K = me.shape_keys.key_blocks if me.shape_keys else (); nomes = {g.index: g for g in o.vertex_groups}
    for i in np.where(np.abs(P[:, 0]) > .24)[0]:
        i = int(i); r = viz.get(i, [])
        if len(r) < 3: continue
        c = P[r].mean(0); raio = np.linalg.norm(P[r] - c, axis=1).max(); h = np.linalg.norm(P[i] - c)
        if h <= .015 or h <= 2.2 * raio: continue
        print('[rep] agulha na mão', P[i].round(4), 'altura mm', round(h * 1000, 1), 'roda mm', round(raio * 1000, 1)); d = Vector(c - P[i]); P[i] = c; me.vertices[i].co += d
        for k in K: k.data[i].co += d
        w = {}
        for j in r:
            for g in me.vertices[j].groups: w[g.group] = w.get(g.group, 0) + g.weight / len(r)
        for g in [g.group for g in me.vertices[i].groups]: nomes[g].remove([i])
        for g, x in w.items(): nomes[g].add([i], x, 'REPLACE')


def _com_emenda(o, ros, cab, cor):
    agulhas(o); _normais(o, ros, cab, cor); emenda(o, ros, cor)
    for s in ('', '_lod1', '_lod2'): ombro_cosme.aplica(bpy.data.objects[o.name + s])        # a cabeça da manga, só depois de tudo o que mede a malha
    luz_das_formas(o)
mor_traje.normais = _com_emenda


def pingos(o, ros):
    """Os pingos pretos do maxilar eram o olho. O shader pinta o olho onde a camada "rosto" cai na altura dele; a pele em volta da face fica 8 a 50
    acima, para não o receber. Mas o triângulo que liga uma à outra passa por todas as alturas, e o olho inteiro aparecia espremido num fio de décimos
    de milímetro ao longo da emenda. Esses triângulos passam a ficar inteiros do lado de fora (a camada é por canto, as vizinhas não mudam)."""
    me = o.data; R = me.uv_layers['rosto'].data; n = len(R); a = np.zeros(n * 2, np.float32); R.foreach_get('uv', a); a = a.reshape(-1, 2); b = np.zeros(n * 2, np.float32); me.uv_layers['boca'].data.foreach_get('uv', b); b = b.reshape(-1, 2)
    v = a[:, 1].reshape(-1, 3); fundo = b[:, 0].reshape(-1, 3).max(1) > .3; perto = np.abs(v) < 5; mis = perto.any(1) & ~perto.all(1) & ~fundo; k = perto & mis[:, None]; v[k] += 8; a[:, 1] = v.reshape(-1); R.foreach_set('uv', a.ravel()); print('[rep] pingos:', int(mis.sum()), 'triângulos de emenda tirados do olho;', int((perto.any(1) & ~perto.all(1) & fundo).sum()), 'ficam, dentro da boca')



def piteira(o, ros):
    """Forma nova: a boca de quem chupa um pirulito. O meio dos lábios (12 mm) vira um anel de 4 mm de raio em volta do palito, os cantos vêm para
    dentro e perdem o sorriso, e os lábios avançam um pouco. Tudo medido a partir da linha dos lábios em repouso."""
    K = o.data.shape_keys.key_blocks; P = np.array([v.co[:] for v in K['base'].data]); x, y, z = P.T; f, ok, bw, bx = ros.f, ros.ok, ros.bw, ros.bx; dx = x - bx; ax, s = np.abs(dx), np.sign(dx); RAIO, A0, LARG = .0040, .0062, bw * .62
    frente = suave(ros.boca_y + .060, ros.boca_y + .028, y); lado = np.where(f >= 0, 1., -1.); inv = np.clip(ax / A0, 0, 1) * np.pi / 2
    # onde fica a beira do lábio: dentro de A0 anda no anel, fora dele segue fechada até o canto
    novo = np.where(ax < A0, RAIO * np.sin(inv), RAIO + (ax - A0) * (LARG - RAIO) / (bw - A0)); canto = np.exp(-(np.clip(ax - bw, 0, None) / .014) ** 2); novo = np.where(ax > bw, ax - (bw - LARG) * canto, novo); sobe = RAIO * np.cos(inv)
    longe = suave(0, .0055, np.abs(f)); sobe = sobe * (1 - longe) + RAIO * .8 * np.exp(-(ax / .0078) ** 2) * longe; novo = novo * (1 - longe) + (ax - (bw - LARG) * np.tanh(ax / .017) * canto) * longe        # longe da beira o anel se desmancha na pele, sem degrau
    linha = ros.linha(x) - ros.bz; cai = -.55 * linha * canto; gx = np.exp(-(f / .014) ** 2); gz = np.exp(-(np.abs(f) / .0085) ** 1.8)
    d = np.zeros_like(P); d[:, 0] = s * (novo - ax) * gx * frente; d[:, 2] = (lado * np.clip(sobe - ros.e, 0, None) * gz + cai * gx) * frente
    d[:, 1] = -(.0024 * np.exp(-(dx / (bw * .62)) ** 2) * np.exp(-(f / .011) ** 2) + .0009 * np.exp(-(dx / .0062) ** 2) * np.exp(-(f / .0035) ** 2)) * frente
    # o que é de dentro da boca recua e fecha o fundo do anel
    w = np.clip((ros.dentro - .5) * 2, 0, 1); fundo = (w > .05) & ok | ros.atras; m = w * np.cos(inv) ** .5 * (ax < A0); d[fundo, 2] = ((cai * gx + (1 - w) * lado * np.clip(sobe - ros.e, 0, None)) * frente)[fundo]; d[fundo, 1] = np.where(ax < A0, .0085 * m + (1 - w) * d[:, 1], d[:, 1] + .0006)[fundo]
    k = o.shape_key_add(name='piteira'); k.data.foreach_set('co', (P + d).astype(np.float32).ravel()); k.value = 0
    meio = np.abs(dx) < .0035; L = lambda a, b: P[meio & ok & (f > a) & (f < b) & (ros.dentro < .6)]; cima, baixo, beira = L(.0006, .0045), L(-.006, -.0006), P[(np.abs(dx) < .002) & ok & (np.abs(ros.dentro - .5) < .06)]
    b = K['bico'].data; pb = np.linalg.norm(np.array([v.co[:] for v in b]) - P, axis=1) ** 2; antes = (P * pb[:, None]).sum(0) / pb.sum()
    print('[rep] boca: linha no meio x %.4f z %.4f; beira dos lábios y %.4f; lábio de cima y %.4f (z %.4f); de baixo y %.4f (z %.4f); cantos x %.4f e %.4f, z %.4f; campo boca do json no Blender (%.4f, %.4f, %.4f)' % (bx, ros.bz, beira[:, 1].mean() if len(beira) else 0, cima[:, 1].min(), cima[cima[:, 1].argmin(), 2], baixo[:, 1].min(), baixo[baixo[:, 1].argmin(), 2], bx - bw, bx + bw, float(ros.linha(np.array([bx + bw]))[0]), *antes))
    q = P + d; an = (np.abs(ros.dentro - .5) < .06) & (ax < A0 * .98) & ok; print('[rep] piteira: verts', int((np.linalg.norm(d, axis=1) > 1e-4).sum()), 'raio do anel mm', (np.hypot(q[an, 0] - bx, q[an, 2] - ros.bz) * 1000).round(1).tolist(), 'frente do anel y', round(float(q[an, 1].min()), 4) if an.any() else None)


def pesos(c):
    """O peitoral pendia dos quadris e das três vértebras ao mesmo tempo, e o que se prende ao peito (o catavento e o pirulito guardado) se soltava dele ao
    curvar. O jeans rígido do peito, o bolso e a camisa atrás deles passam a acompanhar o peito; a dobra se espalha do bolso à cintura."""
    peito = c.c('Spine'); tronco = [c.c(k) for k in ('Hips', 'Spine02', 'Spine01', 'Spine', 'zx_quadril_E', 'zx_quadril_D') if k in c.nomes]; x, y, z = c.P.T
    w = suave(.670, .815, z) * suave(.960, .925, z) * suave(-.020, -.075, y) * suave(.125, .090, np.abs(x)); w = np.where(z > 1.0, 0, w); t = c.W[:, tronco].sum(1)
    c.W[:, tronco] *= (1 - w)[:, None]; c.W[:, peito] += w * t; ca = np.array(c.o['catavento']); n = 0
    for k in c.lista:
        p = c.P[k]; m = (p.min(0) + p.max(0)) / 2; lado = np.linalg.norm(np.ptp(p, axis=0))
        if len(k) < 420 and lado < .15 and w[k].max() > .02: c.W[k] = c.W[k].mean(0)
        if len(k) < 420 and np.linalg.norm(m - ca) < .030 and lado < .075: c.W[k] = 0; c.W[k, peito] = 1; n += len(k)
    # o que ainda sobra do salto entre "braço inteiro" e "quase" some num alisado curto, só na manga refinada
    osso = {k: v[0] for k, v in c.osso.items()}; perto = np.where((np.abs(x) > .085) & (z > .62) & (z < .93))[0]; lug = np.array([no_braco(osso, c.P[i]) for i in perto]); solto = suave(.20, .01, c.W[:, tronco].sum(1)); presos = perto[solto[perto] < .97]; vinco = np.array([np.sqrt(((c.P[presos] - c.P[i]) ** 2).sum(1).min()) for i in perto]); m = np.zeros(c.n); m[perto] = suave(.48, .62, lug[:, 0]) * suave(1.75, 1.45, lug[:, 0]) * (lug[:, 1] < .075) * solto[perto] * suave(.004, .022, vinco); cols = np.where(c.W[m > 0].max(0) > 1e-4)[0]; V = c.W[:, cols].copy()
    # média por distância, e não de vizinho em vizinho: a malha tem passos de 2 e de 12 mm lado a lado, e cada ponto conta pela área que ocupa. O flanco da
    # camisa, que encosta na manga perto da axila, olha para o outro lado e não entra na conta
    nn = np.array([v.normal[:] for v in c.o.data.vertices])
    for sg in (1, -1):
        i = perto[(x[perto] * sg > 0) & (lug[:, 1] < .075)]; p = c.P[i]; D = ((p[:, None] - p[None]) ** 2).sum(2); area = 1 / np.exp(-D / (2 * .004 ** 2)).sum(1); G = np.exp(-D / (2 * .009 ** 2)) * area * suave(.1, .5, nn[i] @ nn[i].T) * (solto[i] + 1e-6); V[i] += m[i, None] * (G @ c.W[np.ix_(i, cols)] / G.sum(1)[:, None] - c.W[np.ix_(i, cols)])
    print('[rep] manga', int((m > .5).sum()), 'pontos de peso alisado, até', round(float(np.abs(V - c.W[:, cols]).max()), 2)); c.W[:, cols] = V
    print('[rep] peitoral com o peito', int((w > .5).sum()), 'pontos; catavento preso ao peito', n, 'pontos')

# Meio da linha entre os lábios, no eixo da Unity: por aí passa o cabo da peça que ele leva à boca.
BOCA = [.0011, 1.0369, .1040]


def fundo_da_boca(self, o):
    """Entre a beira de cada lábio e o fundo da boca havia uma face só. Uma fileira a mais no meio de cada lado dá à boca aberta uma parede de dentes
    e um chão de língua antes do fundo. Fica na reta entre as duas de antes: nas formas que já existiam nada muda."""
    me = o.data; e = self.e; n0 = len(me.vertices); bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); lin = self.linha(np.array([v.co.x for v in bm.verts]))
    for v, l in zip(bm.verts, lin): v.co.z -= l
    for z in (e * .5, -e * .5):
        fs = [f for f in bm.faces if all((self.dentro[v.index] if v.index < n0 else .75) > .4 and abs(v.co.z) < e * 1.2 and (v.index >= n0 or self.ok[v.index]) for v in f.verts)]
        bmesh.ops.bisect_plane(bm, geom=fs + list({x for f in fs for x in f.edges}) + list({x for f in fs for x in f.verts}), dist=2e-5, plane_co=(0, 0, z), plane_no=(0, 0, 1)); bm.verts.index_update()
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.verts.ensure_lookup_table(); f = np.array([v.co.z for v in bm.verts])[n0:]; x = np.array([v.co.x for v in bm.verts])
    for v, l in zip(bm.verts, self.linha(x)): v.co.z += float(l)
    bm.to_mesh(me); bm.free(); me.update(); m = len(f); t = (x[n0:] - self.bx) / self.bw; d = np.clip(1 - .5 * np.abs(f) / e, 0, 1)
    self.f, self.t, self.ok, self.dentro, self.atras, self.funda = (np.concatenate(p) for p in ((self.f, f), (self.t, t), (self.ok, np.ones(m, bool)), (self.dentro, np.where(np.abs(t) < .998, d, np.minimum(d, .5))), (self.atras, np.zeros(m, bool)), (self.funda, np.zeros(m, bool))))
    print('[rep] fundo da boca:', m, 'pontos a mais, f mm', np.unique((f * 1000).round(2)).tolist()); return np.array([v.co[:] for v in me.vertices])


class Boca:
    """O que as duas formas do pirulito fazem com a pele, como função do lugar (metros). "lado" diz de que lábio o ponto é: 1 de cima, -1 de baixo."""
    def __init__(self, ros, centro, fora): self.r, self.c, self.fora = ros, np.array(centro), uni(fora); q = uni(np.cross((0, 0, 1), self.fora)); self.tras = q * np.sign(q[1])

    def _base(self, P):
        r = self.r; x, y, z = P.T; dx = x - r.bx; ax = np.abs(dx); return dx, y, z, ax, np.sign(dx), r.linha(x) - r.bz, z - r.linha(x), np.clip(ax - r.bw, 0, None), suave(r.boca_y + .060, r.boca_y + .028, y)

    # ---- bocao
    ABRE = .28        # quanto o shader deve achar que a boca está aberta (dm): um pouco mais que o vão, ou os dentes chegam ao fundo nos cantos
    LARGO, CIMA, BAIXO, CANTO, QUEIXO = .0200, .0078, .0122, -.0044, 7.6

    def vao(self, ax, lado, longe=0.):
        """Beira do lábio aberto: de onde sai (ax, na linha) para onde vai, x e z a partir do meio da boca."""
        t = np.clip(ax / self.r.bw, 0, 1); X = self.LARGO * (.45 * t + .55 * np.sin(t * np.pi / 2)); return X, self.CANTO + np.where(lado > 0, self.CIMA, -self.BAIXO) * np.clip(1 - (X / self.LARGO) ** 2, 0, 1) ** (.5 + longe)

    def queixo(self, y, z):
        """Giro do maxilar em volta da dobradiça, diante da orelha: o queixo desce e recua."""
        a = np.radians(self.QUEIXO); hy, hz = -.006, self.r.bz + .022; return (y - hy) * (np.cos(a) - 1) - (z - hz) * np.sin(a), (y - hy) * np.sin(a) + (z - hz) * (np.cos(a) - 1)

    def bocao(self, P, lado):
        r = self.r; dx, y, z, ax, s, lin, f, g, frente = self._base(P); t = np.clip(ax / r.bw, 0, 1); X, Z = self.vao(ax, lado, .9 * suave(0, .006, np.abs(f))); some = np.exp(-(g / .016) ** 2)
        qy, qz = self.queixo(y, z); by, _ = self.queixo(np.full(len(P), r.boca_y), np.full(len(P), r.bz)); D = np.zeros_like(P)
        beira = np.stack([s * (X - t * r.bw) * some, np.where(lado > 0, .0012 * t ** 2, by * (1 - t ** 2) + .0012 * t ** 2) * some, (Z - lin) * some], 1)
        # o que é do maxilar: abaixo do canto e da reta que vai dele à dobradiça, com passagem cada vez mais larga
        sd = z - (r.linha(np.full(len(P), r.bx + r.bw)) + .25 * g); a = np.where(ax < r.bw, 1e-6 + .003 * t ** 10, .003 + .85 * g); w = suave(a, -a, np.where(ax < r.bw, f, sd) + lado * 1e-7) * suave(r.qz - .042, r.qz - .006, z) * suave(-.010, -.050, y); M = np.stack([0 * z, qy, qz], 1) * w[:, None]
        L = np.where(lado > 0, .0115 + .0045 * t ** 2, .0125 + .002 * t ** 2); k = np.exp(-(np.abs(f) / L) ** 1.8) * frente * suave(r.bz + .0270, r.bz + .0130, z); D = beira * k[:, None] + M * (1 - k[:, None])
        # a bochecha, esticada, entra um pouco
        D[:, 0] -= s * .0022 * np.exp(-((ax - r.bw - .013) / .012) ** 2 - ((z - r.bz + .004) / .014) ** 2) * frente; return D

    # ---- doce
    RAIO, MEIO, BICO = .0028, .0046, .0070

    def doce(self, P, lado):
        r = self.r; dx, y, z, ax, s, lin, f, g, frente = self._base(P); R, A, Q = self.RAIO, self.MEIO, self.BICO; inv = np.clip(ax / A, 0, 1) * np.pi / 2; some = np.exp(-(g / .017) ** 2); D = np.zeros_like(P); G = lambda v, c, l: np.exp(-((v - c) / l) ** 2)
        X = np.where(ax < A, R * np.sin(inv), R + (ax - A) * (Q - R) / (r.bw - A)); X = np.where(ax > r.bw, ax - (r.bw - Q) * some, X); liso = ax - (r.bw - Q) * np.tanh(ax / .0165) * some; k = suave(.0002, .0060, np.abs(f)); X = X * (1 - k) + liso * k
        D[:, 0] = s * (X - ax) * G(f, 0, np.where(f > 0, .0135, .0115)); abre = np.maximum(R * np.cos(inv) - r.e, -.00024) * np.exp(-(np.abs(f) / .0065) ** 1.7)
        u = np.abs(X); D[:, 2] = lado * abre + .0013 * G(u, 0, .0070) * (G(f, .0036, .0030) - 1.2 * G(f, -.0044, .0034)) - (.86 * lin + .0006 * suave(.004, .016, ax)) * some * G(f, 0, .014)
        # os lábios avançam juntos, cada um com o seu rolinho, o sulco entre eles e a covinha embaixo do de baixo; medidos já no lugar novo
        D[:, 1] = -.0046 * G(u, 0, .0105) * G(f, 0, .0115) - .0019 * G(u, 0, .0078) * (G(f, .0032, .0024) + 1.15 * G(f, -.0040, .0027)) + .0010 * G(u, 0, .0100) * G(f, -.0130, .0042)
        # a bala vai por último, no lugar para onde a pele já foi: senão o canto da boca, que vem de 2 cm de lá, traria um pedaço dela
        D *= frente[:, None]; return D + self.bala(P + D, self.BALA)

    # ---- a bala na bochecha
    BALA, ESQ, DIR = .0088, .0018, .0062        # quanto a pele sai: na forma "doce", no que bochechaE soma por cima dela, e em bochechaD, do outro lado
    ATRAS, ADIANTE, CIMA_B, BAIXO_B, FUNDO = .031, .026, .0212, .0245, .030
    larga = 1.        # a luz sai da mesma bala com um quarto a mais de raio (LUZ): os triângulos da bochecha são grandes, e a beira exata dela saía em manchas
    LUZ = 1.25

    def bala(self, P, alto, outro=False):
        """Um volume redondo no meio da bochecha, entre a altura da boca e a da base do nariz. Baixo, inchava o maxilar e o contorno virava quina: aqui ele
        acaba 14 mm abaixo da boca e antes da pálpebra, e se alonga um pouco para trás, para o contorno descer da orelha ao queixo numa curva só. Cada ponto sai do
        miolo da bala, e não todos para o mesmo lado."""
        r = self.r; s = -1 if outro else 1; X = P.copy(); X[:, 0] = r.bx + (X[:, 0] - r.bx) * s; q = X - self.c; t, z = q @ self.tras, q[:, 2]
        d = (t / np.where(t > 0, self.ATRAS, self.ADIANTE)) ** 2 + (z / np.where(z > 0, self.CIMA_B, self.BAIXO_B)) ** 2 + (np.clip(np.abs(q @ self.fora) - .004, 0, None) / .05) ** 2
        b = alto * np.clip(1 - d / self.larga ** 2, 0, 1) ** 2 * suave(-.004, -.016, X[:, 0] - r.bx); D = q + self.fora * self.FUNDO; D *= (b / (np.linalg.norm(D, axis=1) + 1e-9))[:, None]; D[:, 0] *= s; return D


GIRO = {}


def boca_do_doce(o, ros):
    """Formas "doce" e "bocao". O lado da bala é o DIREITO dele: -X no Blender, +X no modelo dentro da Unity."""
    me = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); arv = BVHTree.FromPolygons(P.tolist(), [tuple(p.vertices) for p in me.polygons]); x0, z0 = ros.bx - .0405, ros.bz + .0108; h = arv.ray_cast(Vector((x0, -.3, z0)), Vector((0, 1, 0)), .4)
    N = np.array([v.normal[:] for v in me.vertices]); perto = np.linalg.norm(P - np.array(h[0]), axis=1) < .012; B = Boca(ros, h[0], N[perto].mean(0) * (1.35, 1, .3)); lado = np.where(ros.f >= 0, 1., -1.); t = np.clip(np.abs(ros.t), 0, 1); w = np.clip((ros.dentro - .5) * 2, 0, 1); miolo = (w > .02) & ros.ok & ~ros.atras & ~ros.funda; ax = np.abs(P[:, 0] - ros.bx); s = np.sign(P[:, 0] - ros.bx); lin = ros.linha(P[:, 0]) - ros.bz; fr = np.clip(np.abs(ros.f) / ros.e, 0, 1)
    for nome, campo in (('doce', B.doce), ('bocao', B.bocao)):
        D = campo(P, lado)
        if nome == 'bocao':        # dentes logo atrás do lábio de cima, língua atrás do de baixo, e o fundo longe, para o pirulito entrar
            X, zu = B.vao(ax, np.ones(len(P))); zl = B.vao(ax, -np.ones(len(P)))[1]; zc = (zu + zl) / 2; prof = np.sqrt(np.clip(1 - t ** 2, 0, 1)); cima = np.where(lado > 0, 1., 0); by = (1 - cima) * B.queixo(np.array([ros.boca_y]), np.array([ros.bz]))[0][0]; h_ = np.where(lado > 0, zu, zl) - zc
            mz, my = zc + h_ * (.70 * cima + .72 * (1 - cima)), by + .0050 * prof; a, b = np.clip(fr * 2, 0, 1), np.clip(fr * 2 - 1, 0, 1); q = suave(.50, .85, t)        # nos cantos o fundo sobe até os dentes: vistos de lado, eles não descem pela parede
            V = np.stack([s * (X - ax), ((.002 + .030 * prof) * (1 - q) + .008 * prof * q) * (1 - a) + my * (a - b) + by * b, (zc * (1 - q) + (zc + (zu - zc) * .62) * q) * (1 - a) + mz * (a - b) + (zc + h_) * b - lin], 1)
        else:
            inv = np.clip(ax / B.MEIO, 0, 1) * np.pi / 2; V = B.doce(np.stack([P[:, 0], P[:, 1], ros.linha(P[:, 0])], 1), np.zeros(len(P))); V[:, 2] += lado * fr * np.clip(B.RAIO * np.cos(inv) - ros.e, 0, None); V[:, 1] += .0005 + .010 * (1 - fr) * np.cos(inv) ** .5 * (ax < B.MEIO)
        D[miolo] = V[miolo]; D[ros.atras | ros.funda] = 0; k = o.shape_key_add(name=nome); k.data.foreach_set('co', (P + D).astype(np.float32).ravel()); k.value = 0
        # como a pele vira em cada ponto: a luz da forma sai daqui (luz_das_formas), e não dos triângulos, que são grandes na bochecha
        B.larga = B.LUZ; J = np.stack([(campo(P + p, lado) - campo(P - p, lado)) / 2e-5 for p in np.eye(3) * 1e-5], 2); B.larga = 1.; mexe = np.linalg.norm(D, axis=1); GIRO[nome] = np.linalg.pinv(np.eye(3)[None] + J).transpose(0, 2, 1), (mexe > 1e-5) & ~miolo & ~ros.atras & ~ros.funda
        print('[rep]', nome + ': verts', int((mexe > 1e-4).sum()), 'max mm', round(mexe.max() * 1000, 1), 'no olho mm', round(max(float(mexe[np.hypot((P[:, 0] - a) / ros.hw, (P[:, 2] - b) / ros.hh) < 1.05].max()) for a, b in ros.olhos) * 1000, 2))
    # as bochechas cheias do jogo somam-se a "doce" (até 0,95): as de todos ficavam na altura da boca e refaziam a quina. As dele são a mesma bala: a direita
    # cresce um pouco sobre ela mesma, a esquerda enche igual do outro lado
    K = me.shape_keys.key_blocks
    for nome, alto, outro in (('bochechaE', B.ESQ, False), ('bochechaD', B.DIR, True)):
        campo = lambda X: B.bala(X, alto, outro)
        D = campo(P); D[ros.atras | ros.funda] = 0; K[nome].data.foreach_set('co', (P + D).astype(np.float32).ravel()); mexe = np.linalg.norm(D, axis=1)
        B.larga = B.LUZ; J = np.stack([(campo(P + p) - campo(P - p)) / 2e-5 for p in np.eye(3) * 1e-5], 2); B.larga = 1.; GIRO[nome] = np.linalg.pinv(np.eye(3)[None] + J).transpose(0, 2, 1), (mexe > 1e-5) & ~miolo & ~ros.atras & ~ros.funda
        print('[rep]', nome + ': verts', int((mexe > 1e-4).sum()), 'max mm', round(mexe.max() * 1000, 1), 'no olho mm', round(max(float(mexe[np.hypot((P[:, 0] - a) / ros.hw, (P[:, 2] - b) / ros.hh) < 1.05].max()) for a, b in ros.olhos) * 1000, 2))
    print('[rep] bala na bochecha: x %.4f y %.4f z %.4f, para fora (%.2f, %.2f, %.2f)' % (*h[0], *B.fora)); ros.vao = B.ABRE


_ficha = mor_rosto_vivo.Rosto.ficha
def _com_vao(self, pasta):
    # "wide": o que o shader deve receber de abertura (_Mouth.z, em dm) com "bocao" em 1, somado ao "open" da fala
    _ficha(self, pasta); q = os.path.join(pasta, self.nome + '_rosto.json'); d = json.load(open(q)); d['wide'] = self.vao; json.dump(d, open(q, 'w'), indent=1)
mor_rosto_vivo.Rosto.ficha = _com_vao


NORMAIS = {}


def luz_das_formas(o):
    """A normal de cada ponto em cada forma nova, como diferença. O exportador do Blender grava zeros no lugar delas (como no k53_exporta.py do Kaya): as
    formas de sempre continuam com zero, menos as duas bochechas, refeitas aqui. Só vale no jogo se o importador ler as normais das formas (ModelImportSettings, pasta dos moradores)."""
    me = o.data; me.calc_normals_split(); n = len(me.loops); vi = np.zeros(n, int); me.loops.foreach_get('vertex_index', vi); N = np.zeros(n * 3, np.float32); me.loops.foreach_get('normal', N); N = N.reshape(-1, 3); m = np.stack([np.bincount(vi, N[:, i], len(me.vertices)) for i in range(3)], 1); m /= np.linalg.norm(m, axis=1)[:, None] + 1e-9
    for nome, (J, vale) in GIRO.items(): q = np.einsum('nij,nj->ni', J, m); q /= np.linalg.norm(q, axis=1)[:, None] + 1e-9; q = m + .5 * (q - m); q /= np.linalg.norm(q, axis=1)[:, None] + 1e-9; NORMAIS[nome] = np.where(vale[:, None], q - m, 0)
    import io_scene_fbx.export_fbx_bin as EX
    formas_, vetor_ = EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array; fila = []

    def com_nome(raiz, me_obj, malha, dados, *resto):
        if malha in dados.data_deformers_shape: fila.extend(NORMAIS.get(forma.name, np.zeros((len(malha.vertices), 3)))[np.asarray(quem)] for forma, (_, _, _, quem) in dados.data_deformers_shape[malha][2].items())
        formas_(raiz, me_obj, malha, dados, *resto); assert not fila, 'sobraram normais de formas'

    def com_normal(elem, nome, valores):
        if fila and nome == b'Normals': v = fila.pop(0); assert v.size == valores.size; valores = v.astype(np.float64).ravel()
        return vetor_(elem, nome, valores)
    EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array = com_nome, com_normal
    print('[rep] luz das formas:', {k: round(float(np.degrees(2 * np.arcsin(np.clip(np.linalg.norm(v, axis=1).max() / 2, 0, 1))))) for k, v in NORMAIS.items()}, 'graus no ponto que mais vira')
