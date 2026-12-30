"""A face nova dos cinco do acampamento. Usado por mor_corpo.py, antes de mor_rosto_vivo.py.

A malha que vem da Meshy traz a boca em lascas, o nariz com caroços e um lado diferente do outro, e a pintura do rosto picada em
dezenas de ilhas. Aqui a frente do rosto é recortada e no lugar entra uma face regular: o relevo visto de frente, espelhado e
alisado, com lábios e pálpebras esculpidos, e uma pintura própria (mor_face_pinta.py) num pedaço só da textura.
Medidas em milímetros a partir do meio dos olhos: u para a esquerda da pessoa, v para cima, y para trás."""
import numpy as np

RES = 9                 # texels por mm da pintura
LADO = 2048             # a metade nova da textura
FEICAO = None           # feicoes/<nome>.py da pessoa, posto por mor_corpo.py
# tampa: até onde a face nova sobe e desce; largo: meia largura; fecho: quanto a normal pode virar de lado
FACE = dict(
    matinta=dict(alto=62, baixo=-105, largo=64),
    justino=dict(alto=72, baixo=-138, largo=72),
    carmem=dict(alto=74, baixo=-104, largo=67),
    jorge=dict(alto=74, baixo=-130, largo=74),
    cosme=dict(alto=58, baixo=-84, largo=73))


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def borra(a, s):
    """Gaussiana separável, em pixels, sobre os dois primeiros eixos."""
    if s < .3: return a
    r = int(3 * s + 1); k = np.exp(-.5 * (np.arange(-r, r + 1) / s) ** 2); k /= k.sum()
    for ax in (0, 1):
        n = a.shape[ax]; m = np.moveaxis(a, ax, 0); q = np.concatenate([np.repeat(m[:1], r, 0), m, np.repeat(m[-1:], r, 0)]).reshape(n + 2 * r, -1); f = np.fft.rfft(q, axis=0, n=n + 4 * r + 2); kf = np.fft.rfft(k, n=n + 4 * r + 2)
        a = np.moveaxis(np.fft.irfft(f * kf[:, None], axis=0, n=n + 4 * r + 2)[2 * r:2 * r + n].reshape(m.shape), 0, ax)
    return a


def borra_so(a, m, s):
    """A mesma, só com o que vale em m (0..1); fora dali, o que os vizinhos dizem."""
    q = borra(m.astype(float), s); w = a * (m if a.ndim == 2 else m[..., None]); return borra(w, s) / (np.maximum(q, 1e-9) if a.ndim == 2 else np.maximum(q, 1e-9)[..., None]), q


class Mapa:
    """Quadriculado em (u, v): passo em mm; linha 0 embaixo."""
    def __init__(self, passo, u0, u1, v0, v1):
        self.p, self.u0, self.v0 = passo, u0, v0; self.w, self.h = int(round((u1 - u0) / passo)), int(round((v1 - v0) / passo)); self.u, self.v = np.meshgrid(u0 + (np.arange(self.w) + .5) * passo, v0 + (np.arange(self.h) + .5) * passo)

    def le(self, a, u, v):
        x = np.clip((np.asarray(u) - self.u0) / self.p - .5, 0, self.w - 1.001); y = np.clip((np.asarray(v) - self.v0) / self.p - .5, 0, self.h - 1.001); i, j = y.astype(int), x.astype(int); fy, fx = y - i, x - j
        if a.ndim == 3: fy, fx = fy[..., None], fx[..., None]
        return (a[i, j] * (1 - fx) + a[i, j + 1] * fx) * (1 - fy) + (a[i + 1, j] * (1 - fx) + a[i + 1, j + 1] * fx) * fy

    def risca(self, Q, vals):
        """Desenha triângulos Q (n, 3, 3) = u, v, y vistos de frente, o de menor y na frente; vals (n, 3, k)."""
        Y = np.full((self.h, self.w), np.inf); V = np.zeros((self.h, self.w, vals.shape[2]))
        for q, a in zip(Q, vals):
            x, y = (q[:, 0] - self.u0) / self.p - .5, (q[:, 1] - self.v0) / self.p - .5; l, r = max(int(np.floor(x.min())), 0), min(int(np.ceil(x.max())), self.w - 1); b, c = max(int(np.floor(y.min())), 0), min(int(np.ceil(y.max())), self.h - 1)
            if l > r or b > c: continue
            d = (x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])
            if abs(d) < 1e-9: continue
            X, Z = np.meshgrid(np.arange(l, r + 1), np.arange(b, c + 1)); w1 = ((X - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (Z - y[0])) / d; w2 = ((x[1] - x[0]) * (Z - y[0]) - (X - x[0]) * (y[1] - y[0])) / d; w0 = 1 - w1 - w2
            k = (w0 > -1e-6) & (w1 > -1e-6) & (w2 > -1e-6); pr = w0 * q[0, 2] + w1 * q[1, 2] + w2 * q[2, 2]; k &= pr < Y[b:c + 1, l:r + 1]
            if k.any(): Y[b:c + 1, l:r + 1][k] = pr[k]; V[b:c + 1, l:r + 1][k] = w0[k, None] * a[0] + w1[k, None] * a[1] + w2[k, None] * a[2]
        return Y, V


def le_img(px, uv):
    H, W = px.shape[:2]; x = np.clip(uv[..., 0] * W - .5, 0, W - 1.001); y = np.clip(uv[..., 1] * H - .5, 0, H - 1.001); i, j = y.astype(int), x.astype(int); fy, fx = (y - i)[..., None], (x - j)[..., None]
    return (px[i, j] * (1 - fx) + px[i, j + 1] * fx) * (1 - fy) + (px[i + 1, j] * (1 - fx) + px[i + 1, j + 1] * fx) * fy


def recorta(P, F, uv, px, ros):
    """Quais faces saem: a pele da frente do rosto, ligada à ponta do nariz, e as ilhas presas dentro dela. Devolve máscara e contorno em ordem."""
    g = FACE[ros.nome]; meio, oz = ros.meio, (ros.olhos[0][1] + ros.olhos[1][1]) / 2; L = np.stack([(P[:, 0] - meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000], 1)
    Q = L[F]; c = Q.mean(1); n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); n /= np.linalg.norm(n, axis=1)[:, None] + 1e-15
    nariz = L[(np.abs(L[:, 0]) < 8) & (L[:, 1] < -8) & (L[:, 1] > -60)][:, 2].min()
    cor = le_img(px, uv.reshape(-1, 3, 2) * .8 + uv.mean(1, keepdims=True) * .2).mean(1); mol = (np.abs(c[:, 0]) < 40) & (c[:, 1] < -14) & (c[:, 1] > -45) & (c[:, 2] < nariz + 45) & (n[:, 1] < -.3); pele = np.median(cor[mol], 0)
    tom = lambda q: q / (q.sum(-1, keepdims=True) + 1e-6)
    dist = np.abs(tom(cor) - tom(pele)).sum(1) + .35 * np.abs(np.log((cor.sum(1) + .05) / (pele.sum() + .05)))
    elip = np.abs(c[:, 0] / g['largo']) ** 2.6 + np.abs((c[:, 1] - (g['alto'] + g['baixo']) / 2) / ((g['alto'] - g['baixo']) / 2)) ** 2.6 < 1
    dom = elip & (c[:, 2] < nariz + 78) & (n[:, 1] < -.22); miolo = (np.abs(c[:, 0]) < 46) & (c[:, 1] < 20) & (c[:, 1] > g['baixo'] + 14) & (c[:, 2] < nariz + 48); 
    if ros.nome in ('justino', 'jorge'): miolo |= (c[:, 1] < -45) & (np.abs(c[:, 0]) < 60) & (dist < .9 if ros.nome == 'justino' else True)
    ok = dom & ((dist < .34) | miolo)
    ar = {}
    for i, f in enumerate(F):
        for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])): ar.setdefault((min(a, b), max(a, b)), []).append(i)
    viz = [[] for _ in F]
    for v in ar.values():
        if len(v) == 2: viz[v[0]].append(v[1]); viz[v[1]].append(v[0])
    def cresce(sem, pode):
        vis = np.zeros(len(F), bool); vis[sem] = True; pil = list(sem)
        while pil:
            for j in viz[pil.pop()]:
                if pode[j] and not vis[j]: vis[j] = True; pil.append(j)
        return vis
    sem = np.where(ok)[0]; sem = [sem[np.argmin(np.abs(c[sem, 0]) + np.abs(c[sem, 1] + 30) + (c[sem, 2] - nariz) * .5)]]; R = cresce(sem, ok)
    for _ in range(12):        # contorno sem dentes
        k = np.array([sum(R[j] for j in v) for v in viz]); tira = R & (k <= 1); poe = ~R & (k >= 2) & elip & (n[:, 1] < -.10) & (c[:, 2] < nariz + 78) & ((dist < .5) | miolo)
        if not tira.any() and not poe.any(): break
        R = (R & ~tira) | poe
    R = cresce(sem, R)
    # o que ficou preso lá dentro (dobras, lascas) sai junto: tudo o que não se liga ao resto do corpo sem passar pela face
    longe = [int(np.argmax(c[:, 2] * (np.abs(c[:, 0]) < 60)))]; fora = np.zeros(len(F), bool); resto = ~R; vis = np.zeros(len(F), bool)
    for i in np.where(resto)[0]:
        if vis[i]: continue
        k = cresce([i], resto & ~vis); vis |= k; q = c[k]
        if k.sum() < 900 and q[:, 2].max() < nariz + 60 and np.abs(q[:, 0]).max() < g['largo'] and any(R[j] for m in np.where(k)[0] for j in viz[m]): fora |= k
    R |= fora
    prox = {}
    for i in np.where(R)[0]:
        f = F[i]
        for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])):
            if sum(R[j] for j in ar[(min(a, b), max(a, b))]) == 1: prox.setdefault(a, []).append(b)
    voltas = []; 
    while prox:
        a = next(iter(prox)); volta = [a]
        while True:
            q = prox.get(volta[-1])
            if not q: break
            b = q.pop(); 
            if not q: del prox[volta[-1]]
            if b == volta[0]: break
            volta.append(b)
        voltas.append(volta)
    return dict(R=R, voltas=sorted(voltas, key=len, reverse=True), L=L, n=n, cor=cor, dist=dist, pele=pele, nariz=nariz)


# lábios: altura do de cima e do de baixo, quanto cada um avança; nariz: quanto alisa (mm); olho: cova alisada
FORMA = dict(
    matinta=dict(labio=(5.2, 7.4, 1.7, 1.9), nariz=1.6, geral=2.4),
    justino=dict(labio=(4.4, 6.4, 1.5, 1.7), nariz=2.6, geral=3.6),
    carmem=dict(labio=(6.2, 9.0, 2.1, 2.5), nariz=1.6, geral=2.4),
    jorge=dict(labio=(4.4, 6.8, 1.6, 1.8), nariz=1.8, geral=3.4),
    cosme=dict(labio=(2.4, 3.4, .9, 1.1), nariz=1.8, geral=2.4))


def boca_mm(ros):
    """Meia largura e linha dos lábios em mm do meio dos olhos."""
    oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; cx = (ros.bx - ros.meio) * 1000
    return cx, ros.bw * 1000, lambda u: (ros.linha(ros.meio + np.asarray(u) / 1000) - oz) * 1000


def relevo(rec, F, ros):
    """O relevo novo num quadriculado de meio milímetro: o da frente do rosto, espelhado e alisado, com boca e olhos refeitos."""
    k = FORMA[ros.nome]; M = Mapa(.5, -90, 90, -150, 90); L, R = rec['L'], rec['R']; q = R & (rec['n'][:, 1] < 0); Y, _ = M.risca(L[F[q]], np.zeros((q.sum(), 3, 1))); tem = np.isfinite(Y); Y0 = np.where(tem, Y, 0)
    esp = Y0[:, ::-1]; te = tem[:, ::-1]; so = np.where(tem & te, .5 * (Y0 + esp), np.where(tem, Y0, esp)); ts = tem | te
    cx, bw, lin = boca_mm(ros); u, v = M.u, M.v; ca, cb, pa, pb = k['labio']; bz = float(lin(0)); esc = min(bw / 27, 1.)
    # as partes em lascas saem da conta: boca, olhos; o que falta volta pelos vizinhos
    boca = np.hypot(u / (bw + 9 * esc), (v - bz + 1) / (15 * esc + 3)); ruim = boca < 1; ex = abs(ros.olhos[1][0] - ros.meio) * 1000; hw, hh = ros.hw * 1000, ros.hh * 1000
    olho = np.hypot((np.abs(u) - ex) / (hw * 1.22), v / (hh * 1.55)); vale = ts & ~ruim & (olho > 1)
    # liso primeiro, para preencher; depois o detalhe por cima, onde a escultura presta
    cheio, _ = borra_so(so, vale, 4 / .5); largo, pesos = borra_so(so, vale, 11 / .5); cheio = np.where(borra(vale * 1., 4 / .5) > .02, cheio, largo); base = np.where(vale, so, cheio)
    for s in (6, 4, 3):
        for _ in range(6): b = borra(base, s / .5); base = np.where(vale, so, b)
    fino = borra(base, k['nariz'] / .5); grosso = borra(base, k['geral'] / .5)
    nz = suave(1.25, .7, np.hypot(u / 22, (v + 28) / 34)); H = grosso * (1 - nz) + fino * nz
    # o globo por baixo das pálpebras, e a borda da de cima
    d = np.hypot((np.abs(u) - ex) / (hw * 1.15), v / (hh * 1.5)); H = H - 1.5 * esc * np.exp(-(d / .75) ** 2) - .7 * np.exp(-(((v - hh * 1.25) / 2.2) ** 2)) * suave(1.1, .5, np.abs(np.abs(u) - ex) / hw)
    # lábios
    t = (u - cx) / bw; f = v - lin(u); at = np.abs(t); cau = np.clip(1 - at ** 2.2, 0, 1); hu, hl = ca * np.clip(1 - at ** 1.9, 0, 1) * (1 - .18 * np.exp(-(t / .12) ** 2)) + .4, cb * np.clip(1 - at ** 2.4, 0, 1) ** .9 + .4
    H = H - 1.6 * esc * np.exp(-(t / .8) ** 4) * np.exp(-((v - bz + 1) / (11 * esc)) ** 2)                                  # os dentes por trás
    cima = np.where(f >= 0, np.exp(-((f / hu - .55) / .55) ** 2), np.exp(-(f / 1.6) ** 2) * np.exp(-1.)); baixo = np.where(f < 0, np.exp(-((-f / hl - .50) / .52) ** 2), np.exp(-(f / 1.6) ** 2) * np.exp(-.925))
    H = H - (pa * cima * suave(-1.2, .8, f) + pb * baixo * suave(1.2, -.8, f)) * cau ** .8 + 1.0 * esc * np.exp(-(f / .8) ** 2) * suave(1.08, .9, at)
    H = H + 1.1 * esc * np.exp(-(((at - 1.04) * bw / 3.2) ** 2 + (f / 3.4) ** 2)) + 1.3 * esc * np.exp(-((-f - cb - 4.5 * esc) / (3.2 * esc)) ** 2) * np.exp(-(t / .62) ** 2) + .7 * esc * np.exp(-(u / 2.1) ** 2) * suave(ca, ca + 2, f) * suave(ca + 11 * esc, ca + 6 * esc, f)
    if hasattr(FEICAO, 'relevo'): H = FEICAO.relevo(M, H, ros)        # nariz, órbitas, maçãs e queixo de cada um, em mm (menor y: mais à frente)
    H = .5 * (H + H[:, ::-1]) if abs(cx) < .4 else H
    return dict(M=M, H=H, Y=Y, tem=tem, so=so, ts=ts)


# ------------------------------------------------------------------------------------------------ barba do Pai Justino
def barba_forma(u, v):
    """Quanto se está para dentro da barba, em mm (negativo: pele): bigode, cavanhaque e o começo das costeletas, com a boca livre."""
    a = np.abs(u); alto = np.interp(a, (0, 3, 12, 20, 28, 35, 43, 50, 56, 62, 68), (-54.5, -53, -51.8, -53.5, -58.5, -62.5, -62.5, -60, -59.5, -66, -77)); vao = (np.hypot(a / 21.6, (v + 80.6) / 9.0) - 1) * 10
    baixo = np.interp(a, (0, 14, 26, 38, 48, 58, 66), (-135, -134, -130, -122, -109, -92, -76)); return np.minimum(np.minimum(alto - v, vao), v - baixo)


def soltas(F, vale):
    """Índices das faces de cada pedaço ligado."""
    pai = {}
    def raiz(a):
        while pai.setdefault(a, a) != a: pai[a] = pai[pai[a]]; a = pai[a]
        return a
    for f in F[vale].tolist(): a = raiz(f[0]); pai[raiz(f[1])] = a; pai[raiz(f[2])] = a
    g = {}
    for i in np.where(vale)[0]: g.setdefault(raiz(int(F[i, 0])), []).append(int(i))
    return list(g.values())


def pontos(cont, ros, passo=2.4):
    """Pontos de dentro do contorno, iguais dos dois lados: mais juntos na boca, no nariz e nos olhos."""
    cx, bw, lin = boca_mm(ros); bz = float(lin(0)); ex = abs(ros.olhos[1][0] - ros.meio) * 1000; hw, hh = ros.hw * 1000, ros.hh * 1000; L = []
    def malha(p):
        q = []
        for i, v in enumerate(np.arange(-150, 90, p * .87)): u = np.arange(0 if i % 2 == 0 else p / 2, 90, p); q.append(np.stack([u, np.full(len(u), v)], 1)); q.append(np.stack([-u[u > 0], np.full((u > 0).sum(), v)], 1))
        return np.concatenate(q)
    boca = lambda q, k=1.: np.hypot(q[:, 0] / (bw + 6 * k), (q[:, 1] - bz + 1.5) / (13 * k)) < 1
    nar = lambda q, k=1.: np.hypot(q[:, 0] / (19 * k), (q[:, 1] - bz - 24) / (17 * k)) < 1
    q = malha(passo); L.append(q[~boca(q, 1.12) & ~nar(q, 1.05)]); q = malha(passo * .62); L.append(q[nar(q) & ~boca(q, 1.08)]); q = malha(1.2); L.append(q[boca(q)]); q = np.concatenate(L)
    c = np.asarray(cont); d = np.full(len(q), 1e9); dentro = np.zeros(len(q), bool)
    for a, b in zip(c, np.roll(c, -1, 0)):
        e = b - a; t = np.clip(((q - a) @ e) / (e @ e + 1e-12), 0, 1); d = np.minimum(d, np.linalg.norm(q - a - t[:, None] * e, axis=1)); cruza = (a[1] > q[:, 1]) != (b[1] > q[:, 1]); xc = a[0] + (q[:, 1] - a[1]) * e[0] / (e[1] if abs(e[1]) > 1e-12 else 1e-12); dentro ^= cruza & (q[:, 0] < xc)
    return q[dentro & (d > 1.0)]


def poe(o, cab, ros, px):
    """Troca a frente do rosto pela face nova. px (H, W, 4) da textura de antes; devolve a de agora, com o dobro da largura."""
    import bmesh
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    from mathutils.geometry import delaunay_2d_cdt
    import mor_face_pinta as FP
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); cor = px[..., :3].astype(float)
    rec = recorta(P, F, uv, cor, ros); rel = relevo(rec, F, ros); C, M, med = FP.pinta(rec, F, uv, cor, ros); L, R, meio, oz = rec['L'], rec['R'], ros.meio, (ros.olhos[0][1] + ros.olhos[1][1]) / 2
    cont = rec['voltas'][0]; c2 = L[cont][:, :2]; Hm, H = rel['M'], rel['H']; ce = np.concatenate([L[a] + (L[b] - L[a]) * np.arange(0, 1, .7 / max(np.linalg.norm(L[a, :2] - L[b, :2]), .7))[:, None] for a, b in zip(cont, cont[1:] + cont[:1])]); res = ce[:, 2] - Hm.le(H, ce[:, 0], ce[:, 1])
    def altura(q):
        d = np.sqrt(((q[:, None] - ce[None, :, :2]) ** 2).sum(2)); w = 1 / (d + .3) ** 3; return Hm.le(H, q[:, 0], q[:, 1]) + (w * res).sum(1) / w.sum(1) * suave(20, 0, d.min(1))
    q = pontos(c2, ros, FORMA[ros.nome].get('passo', 2.4)); todos = np.concatenate([c2, q]); n = len(cont); vs, _, fs, ov, _, _ = delaunay_2d_cdt([Vector(p) for p in todos], [(i, (i + 1) % n) for i in range(n)], [], 1, 1e-6)
    print('[face]', ros.nome, 'faces fora', int(R.sum()), 'contorno', n, 'emenda mm', np.round(np.abs(res).max(), 1), 'pontos', len(todos), '->', len(vs), 'triângulos', len(fs)); assert len(vs) == len(todos), 'o contorno se cruza visto de frente'
    dono = [k[0] for k in ov]; Y = np.concatenate([L[cont][:, 2], altura(q) + (4 * suave(1, 5, barba_forma(q[:, 0], q[:, 1])) if ros.nome == 'justino' else 0)]); XYZ = np.stack([todos[:, 0] / 1000 + meio, Y / 1000, todos[:, 1] / 1000 + oz], 1)
    # o que ainda aparece na frente da face nova, nos olhos, na boca e na testa: globos soltos, lascas, o caroço de cabelo do Jorge
    c = L[F].mean(1); ex = abs(ros.olhos[1][0] - meio) * 1000; frente = c[:, 2] < altura(c[:, :2]) + 14; zona = (np.hypot((np.abs(c[:, 0]) - ex) / (ros.hw * 1300), c[:, 1] / (ros.hh * 1700)) < 1)
    if ros.nome == 'jorge': zona |= (np.abs(c[:, 0]) < 50) & (c[:, 1] > 34) & (c[:, 1] < 64) & (rec['cor'].sum(1) < .9)
    claro = rec['cor'].sum(1) > 1.05
    if ros.nome == 'cosme':        # as sobrancelhas de antes são pecinhas soltas por cima da pele
        for k in soltas(F, ~R):
            if len(k) < 260 and (np.abs(c[k, 0]) < 60).all() and (c[k, 1] > 14).all() and (c[k, 1] < 46).all(): zona[k] = frente[k] = True
    if ros.nome == 'justino': k = (np.abs(c[:, 0]) < np.where(c[:, 1] > -95, np.where(c[:, 1] > -62, 48, 53), 47)) & (c[:, 1] < -14) & (c[:, 1] > -128) & (c[:, 2] < altura(c[:, :2]) + 7); zona |= k; frente |= k
    sai = R | (zona & frente); print('[face]', ros.nome, 'sobras tiradas', int((sai & ~R).sum()))
    pecas = [(XYZ, [tuple(dono[i] for i in f) for f in fs], n, cont)]
    if ros.nome == 'justino':
        k = ~R & claro & (rec['n'][:, 1] < .1) & (c[:, 1] < 0) & (np.abs(c[:, 0]) < 85); Yb, _ = Hm.risca(L[F[k]], np.zeros((k.sum(), 3, 1))); tem = np.isfinite(Yb); tem &= barba_forma(Hm.u, Hm.v) > 1.5; Yb = np.where(tem, Yb, 0); sy, st = Yb[:, ::-1], tem[:, ::-1]; Yb = np.where(tem & st, .5 * (Yb + sy), np.where(tem, Yb, sy)); casca, _ = borra_so(Yb, (tem | st) * 1., 3.2 / .5)
        fim = np.array([np.abs(Hm.u[0])[t].max() if t.any() else 0 for t in tem | st]); fim = np.convolve(np.pad(fim, 6, 'edge'), np.ones(13) / 13, 'valid'); lado = lambda q: np.interp(q[:, 1], Hm.v[:, 0], fim) - 3.5 - np.abs(q[:, 0])
        q = pontos(np.array([(-72, -145), (72, -145), (72, -10), (-72, -10)], float), ros, 1.25); s = np.minimum(barba_forma(q[:, 0], q[:, 1]), lado(q)); iu, iv = np.round(q[:, 0] / .625).astype(int), np.round((q[:, 1] + 150) / 1.0875).astype(int); q = q[(s > -2.6) & ((s < 3.6) | ((iv % 2 == 0) & ((np.abs(iu) + iv) % 4 == 0)))]; s = np.minimum(barba_forma(q[:, 0], q[:, 1]), lado(q)); a = np.abs(q[:, 0]); base = altura(q); orig = Hm.le(casca, q[:, 0], q[:, 1])
        m = np.maximum(suave(30, 46, a), suave(-100, -114, q[:, 1])); y = (base - 4.6) * (1 - m) + (np.minimum(orig, base - 2.) - 1.) * m; e = np.sqrt(np.clip(s / 4.5, 0, 1)); y = np.where(s < 4.5, (base + 1.6 + np.clip(-s, 0, 3) * .5) * (1 - e) + y * e, y); y += 4.5 * np.maximum(suave(60, 68, a), suave(-131, -137, q[:, 1]))
        vs, _, fs, ov, _, _ = delaunay_2d_cdt([Vector(p) for p in q], [], [], 0, 1e-6); d2 = [k[0] for k in ov]; fs = [tuple(d2[i] for i in f) for f in fs]; fs = [f for f in fs if barba_forma(*q[list(f)].mean(0)) > -2.4 and max(np.linalg.norm(q[f[i]] - q[f[i - 1]]) for i in range(3)) < 7]
        pecas.append((np.stack([q[:, 0] / 1000 + meio, y / 1000, q[:, 1] / 1000 + oz], 1), fs, 0, [])); print('[face] barba', len(q), 'pontos', len(fs), 'triângulos')
    velha = BVHTree.FromPolygons(P.tolist(), F[R].tolist()); FR = F[R].tolist()
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); dl = bm.verts.layers.deform.active; ul = bm.loops.layers.uv.active
    for f in bm.faces:
        for l in f.loops: l[ul].uv.x *= .5
    peso = [dict(v[dl].items()) for v in bm.verts]; velhos = [bm.verts[i] for i in range(len(P))]; bmesh.ops.delete(bm, geom=[f for f, s in zip(list(bm.faces), sai) if s], context='FACES_ONLY')
    for X, fs, n, cont in pecas:
        V = [velhos[i] for i in cont]
        for p in X[n:]:
            v = bm.verts.new(tuple(p)); _, _, i, _ = velha.find_nearest(Vector(p)); t = FR[i]; w = np.linalg.lstsq(np.vstack([P[t].T, np.ones(3) * .3]), np.append(p, .3), rcond=None)[0]; w = np.clip(w, 0, 1); w /= w.sum(); g = {}
            for a, b in zip(t, w):
                for k, x in peso[a].items(): g[k] = g.get(k, 0) + b * x
            for k, x in g.items(): v[dl][k] = x
            V.append(v)
        for f in fs:
            a, b, c_ = (X[i] for i in f); f = f if np.cross(b - a, c_ - a)[1] < 0 else f[::-1]
            try: nf = bm.faces.new([V[i] for i in f])
            except ValueError: continue
            nf.smooth = True
            for l in nf.loops: l[ul].uv = (.5 + .5 * ((l.vert.co.x - meio) * 1000 - M.u0) * FP.RES / LADO, ((l.vert.co.z - oz) * 1000 - M.v0) * FP.RES / LADO)
    # o rosto é osso: gira inteiro com a cabeça. Os pesos automáticos deixavam os ombros puxarem bochecha e boca, e a face se torcia quando ela virava.
    # do queixo para baixo volta aos poucos ao que era, para o pescoço dobrar; o cabelo comprido das duas só fica preso acima dos olhos
    gh = o.vertex_groups['Head'].index; queixo = float(boca_mm(ros)[2](0)) - 34 * min(boca_mm(ros)[1] / 27, 1.); pele_v = set(F[R].ravel().tolist()); solto = ros.nome in ('matinta', 'carmem'); bm.verts.index_update(); nfix = 0
    for i, v in enumerate(bm.verts):
        g = v[dl]; t = sum(g.values())
        if t <= 0: continue
        h = (v.co.z - oz) * 1000; k = float(suave(queixo - 32, queixo + 2, h)) if not solto or i >= len(P) or i in pele_v else float(suave(5, 40, h))
        if h < queixo - 32 or abs(v.co.x - meio) > .30: k = 0.
        novo = {q: x / t * (1 - k) for q, x in g.items()}; novo[gh] = novo.get(gh, 0) + k; g.clear(); nfix += k > 0
        for q, x in novo.items():
            if x > 1e-4: g[q] = x
    print('[face]', ros.nome, 'pesos presos à cabeça', nfix)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(me); bm.free(); me.update()
    A, W = px.shape[:2]; assert A == LADO; sai_px = np.ones((A, W + LADO, 4), np.float32); sai_px[:, :W] = px; sai_px[:, W:, :3] = C; ros.face = True; return sai_px
