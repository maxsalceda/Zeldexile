"""Ferramentas de escultura e pintura para as feições dos cinco (feicoes/<nome>.py). Tudo em milímetros a partir do meio dos olhos:
u para a esquerda da pessoa, v para cima, y para trás (menor: mais à frente). Só frente: M é o quadriculado (M.u, M.v), H o relevo y."""
import numpy as np
from mor_face import borra, borra_so, suave, boca_mm


def liga(pts, x):
    """Curva lisa pelos pontos (x, valor), sem passar deles (cúbica monótona), parada nas pontas."""
    p = np.array(sorted(pts), float); X, Y = p[:, 0], p[:, 1]; h = np.diff(X); d = np.diff(Y) / h; m = np.zeros(len(X))
    for i in range(1, len(X) - 1): m[i] = 0 if d[i - 1] * d[i] <= 0 else 3 * (h[i - 1] + h[i]) / ((2 * h[i] + h[i - 1]) / d[i - 1] + (h[i] + 2 * h[i - 1]) / d[i])
    m[0], m[-1] = d[0], d[-1]; x = np.clip(x, X[0], X[-1]); i = np.clip(np.searchsorted(X, x, 'right') - 1, 0, len(h) - 1); t = (x - X[i]) / h[i]
    return Y[i] * (1 + 2 * t) * (1 - t) ** 2 + h[i] * m[i] * t * (1 - t) ** 2 + Y[i + 1] * t * t * (3 - 2 * t) + h[i] * m[i + 1] * t * t * (t - 1)


def morro(M, c, r, mm, giro=0., dois=True, ponta=2.):
    """Relevo de mm milímetros para a frente (negativo: cova) em volta de c = (u, v), raios r, girado giro graus; dois: também do outro lado."""
    a = np.radians(giro); s = 0
    for lado in ((1, -1) if dois else (1,)): x, y = M.u * lado - c[0], M.v - c[1]; p, q = x * np.cos(a) + y * np.sin(a), -x * np.sin(a) + y * np.cos(a); s = s + np.exp(-np.maximum(np.hypot(p / r[0], q / r[1]), 1e-9) ** ponta)
    return -mm * s


def ovo(M, H, ros, s=10., tira=1.):
    """A cabeça por baixo das feições: o relevo sem nariz, boca, olhos nem caroços, em curva contínua. É sobre ele que se esculpe."""
    cx, bw, lin = boca_mm(ros); bz = float(lin(0)); ex = abs(ros.olhos[1][0] - ros.meio) * 1000; hw, hh = ros.hw * 1000, ros.hh * 1000; u, v = M.u, M.v
    vale = (np.hypot(u / (24 * tira), (v - bz * .52) / (36 * tira)) > 1) & (np.hypot(u / (bw + 10), (v - bz) / 17) > 1) & (np.hypot((np.abs(u) - ex) / (hw * 1.3), v / (hh * 1.9)) > 1) & (np.abs(u) < 80)
    a, q = borra_so(H, vale * 1., s / M.p); b, _ = borra_so(H, vale * 1., 2.2 * s / M.p); k = suave(.02, .30, q); base = a * k + b * (1 - k)
    for _ in range(3): base = borra(np.where(vale, .5 * (base + a), base), s * .7 / M.p)
    return base


def nariz(M, perfil, largura, asas=None, narinas=None):
    """perfil: (v, mm para a frente do ovo) ao longo do dorso, da raiz à base; largura: (v, meia largura em mm); asas: (u, v, ru, rv, mm); narinas: o mesmo, para dentro."""
    p = liga(perfil, M.v); w = liga(largura, M.v); H = -p * np.exp(-np.abs(M.u / w) ** 2.3)
    if asas: H = H + morro(M, asas[:2], asas[2:4], asas[4], ponta=2.4)
    if narinas: H = H + morro(M, narinas[:2], narinas[2:4], -abs(narinas[4]))
    return H


def olhos(M, ros, cova=2.2, globo=1.6, palpebra=.7, canto=1.0, osso=1.2):
    """Órbita rasa entre a sobrancelha e a maçã, o globo por baixo das pálpebras, a dobra de cima e o osso da sobrancelha."""
    ex = abs(ros.olhos[1][0] - ros.meio) * 1000; hw, hh = ros.hw * 1000, ros.hh * 1000; d = np.hypot((np.abs(M.u) - ex) / (hw * 1.15), M.v / (hh * 1.6))
    return morro(M, (ex * .92, 2), (hw * 1.45, hh * 2.4), -cova) - globo * np.exp(-(d / .8) ** 2) - palpebra * np.exp(-((M.v - hh * 1.3) / 2.2) ** 2) * suave(1.1, .5, np.abs(np.abs(M.u) - ex) / hw) + morro(M, (ex - hw * .95, 2), (5, 7), -canto) + morro(M, (ex, hh * 2.2 + 5), (hw * 1.3, 5), osso, 6)


def labios(M, ros, alto, baixo, pa, pb, covinha=1.0, queixo=1.2, dentes=1.6, filtro=.6):
    """Lábios de altura alto/baixo que avançam pa/pb, com o corte entre eles, os cantos, a cova embaixo e o filtro."""
    cx, bw, lin = boca_mm(ros); bz = float(lin(0)); esc = min(bw / 27, 1.); u, v = M.u, M.v; t = (u - cx) / bw; at = np.abs(t); f = v - lin(u); cau = np.clip(1 - at ** 2.2, 0, 1)
    hu = alto * np.clip(1 - at ** 1.9, 0, 1) * (1 - .18 * np.exp(-(t / .12) ** 2)) + .4; hl = baixo * np.clip(1 - at ** 2.4, 0, 1) ** .9 + .4
    cima = np.where(f >= 0, np.exp(-((f / hu - .55) / .55) ** 2), np.exp(-(f / 1.6) ** 2 - 1.)); bx = np.where(f < 0, np.exp(-((-f / hl - .50) / .52) ** 2), np.exp(-(f / 1.6) ** 2 - .925))
    H = -dentes * esc * np.exp(-(t / .8) ** 4) * np.exp(-((v - bz + 1) / (11 * esc)) ** 2) - (pa * cima * suave(-1.2, .8, f) + pb * bx * suave(1.2, -.8, f)) * cau ** .8 + 1.0 * esc * np.exp(-(f / .8) ** 2) * suave(1.08, .9, at)
    return H + covinha * esc * np.exp(-(((at - 1.04) * bw / 3.2) ** 2 + (f / 3.4) ** 2)) + queixo * esc * np.exp(-((-f - baixo - 4.5 * esc) / (3.4 * esc)) ** 2) * np.exp(-(t / .62) ** 2) + filtro * esc * np.exp(-(u / 2.1) ** 2) * suave(alto, alto + 2, f) * suave(alto + 11 * esc, alto + 6 * esc, f)


# ------------------------------------------------------------------------------------------------ cabeça inteira (malha)
def _mm(o, ros): P = np.array([v.co[:] for v in o.data.vertices]); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; return P, np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000], 1), oz


def contorno(o, ros, lado, sobe=None, frente=None, atras=(40, 95), fora=(70, 125)):
    """Muda a cabeça toda em curva contínua, antes de a face nova entrar (gancho molda). lado: (v, fator) da largura; sobe: (v, mm para cima);
    frente: (v, mm para a frente, só perto do meio). O efeito some para trás (y a mais que o nariz, mm) e para fora (|u|, mm): brincos e cabelo perto acompanham."""
    P, L, oz = _mm(o, ros); u, v, y = L.T; n = y[(np.abs(u) < 8) & (v < -8) & (v > -60)].min(); k = suave(atras[1], atras[0], y - n - 30) * suave(fora[1], fora[0], np.abs(u)); u2 = u * (1 + (liga(lado, v) - 1) * k); v2 = v + (liga(sobe, v) * k if sobe else 0); y2 = y - (liga(frente, v) * k * np.exp(-(u / 32) ** 2) if frente else 0)
    Q = np.stack([u2 / 1000 + ros.meio, y2 / 1000, v2 / 1000 + oz], 1); o.data.vertices.foreach_set('co', Q.astype(np.float32).ravel()); o.data.update(); print('[feicao] contorno: anda até', round(float(np.abs(Q - P).max() * 1000), 1), 'mm')


def alisa(o, ros, onde, voltas=20, forca=.5, guarda=1.):
    """Desamassa a malha onde a máscara manda (gancho termina, vale com as formas: elas andam junto). onde(u, v, y, cor de pele) -> 0..1 por vértice.
    guarda: quanto do volume se devolve a cada volta (Taubin)."""
    me = o.data; K = me.shape_keys.key_blocks if me.shape_keys else None; oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; P = np.array([v.co[:] for v in (K['base'].data if K else me.vertices)]); L = np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000], 1); w = np.clip(onde(*L.T), 0, 1)
    # pontos no mesmo lugar (emendas, corte da boca) andam juntos
    _, g = np.unique(np.round(P, 6), axis=0, return_inverse=True); g = g.ravel(); m = g.max() + 1; e = np.array([x.vertices[:] for x in me.edges]); e = np.unique(np.sort(g[e], 1), axis=0); e = e[e[:, 0] != e[:, 1]]; Q = np.zeros((m, 3)); Q[g] = P; W = np.full(m, 1.); np.minimum.at(W, g, w); Q0 = Q.copy(); ct = np.bincount(e.ravel(), minlength=m)
    lap = lambda X: np.stack([(np.bincount(e[:, 0], X[e[:, 1], k], m) + np.bincount(e[:, 1], X[e[:, 0], k], m)) / np.maximum(ct, 1) for k in range(3)], 1) - X
    for _ in range(voltas): Q = Q + forca * W[:, None] * lap(Q); Q = Q - guarda * forca * 1.04 * W[:, None] * lap(Q) if guarda else Q
    D = (Q - Q0)[g]
    for k in (K or [me.vertices]):
        dados = k.data if K else k; X = np.zeros(len(P) * 3, np.float32); dados.foreach_get('co', X); dados.foreach_set('co', (X.reshape(-1, 3) + D).astype(np.float32).ravel())
    if K: me.vertices.foreach_set('co', (P + D).astype(np.float32).ravel())
    me.update(); print('[feicao] alisa', int((w > .05).sum()), 'pontos, até', round(float(np.linalg.norm(D, axis=1).max() * 1000), 1), 'mm')


# ------------------------------------------------------------------------------------------------ pintura
def pinta_nariz(T, vb, w, forca=1., dorso=26, sombra=(.80, .60, .56), traco=(.42, .22, .20), luz=(1.10, 1.09, 1.07)):
    """Nariz desenhado: plano de baixo na sombra, duas narinas em vírgula, a curva das asas, o lado do dorso e a luz na ponta. vb: v da base; w: meia largura das asas."""
    T.mancha((0, vb + .2), (w * .70, w * .17 + .6), sombra, .62 * forca, dois=False)
    T.risco(((w * .20, vb - .3), (w * .40, vb + w * .09), (w * .62, vb + w * .02)), (.25, .35 + w * .075, .2), traco, .80 * forca, .40)
    T.risco(((w * .80, vb + w * .10), (w * 1.0, vb + w * .36), (w * .90, vb + w * .72)), (.15, .25 + w * .03, .10), sombra, .75 * forca, .55)
    T.risco(((w * .66, vb + w * .9), (w * .50, vb + dorso * .55), (w * .62, vb + dorso)), (.6, 2.2, .8), (.93, .82, .79), .42 * forca, 1.6)
    T.mancha((0, vb + w * .62), (w * .20 + .5, w * .20 + .4), luz, .85 * forca, dois=False); T.mancha((0, vb + dorso * .62), (1.5, dorso * .30), luz, .40 * forca, dois=False)


def sobrancelha(T, meio, larg, cor, forca=.95, fios=.35, semente=5):
    """meio: pontos (u, v) da linha do meio, de dentro para fora; larg: (fração, grossura em mm); ponta de dentro reta e macia, a de fora fina."""
    from mor_face_pinta import curva, fios as F
    p = curva(meio, 90); s_ = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]; q = s_ / s_[-1]; w = liga(larg, q) / 2
    for lado in (1, -1):
        s = T.janela(*sorted((lado * (p[:, 0].min() - 5), lado * (p[:, 0].max() + 5))), p[:, 1].min() - 7, p[:, 1].max() + 7); u, v = T.M.u[s] * lado, T.M.v[s]; d = np.full(u.shape, 99.); on = np.zeros(u.shape)
        for i in range(len(p) - 1):
            e = p[i + 1] - p[i]; t = np.clip(((u - p[i, 0]) * e[0] + (v - p[i, 1]) * e[1]) / (e @ e + 1e-9), 0, 1); x = np.hypot(u - p[i, 0] - t * e[0], v - p[i, 1] - t * e[1]) - (w[i] + (w[i + 1] - w[i]) * t); k = x < d; d = np.where(k, x, d); on = np.where(k, q[i] + (q[i + 1] - q[i]) * t, on)
        fi = F(T.M, s, semente, 28 if lado > 0 else 152, 2.6, .20) * fios; m = suave(.40, -.40, d + fi * .22) * (.60 + .40 * suave(0, .16, on)) * forca; T.tinge(s, np.clip(m * (1 - .14 * np.abs(fi)), 0, 1), np.array(cor), False); T.C[s] *= (1 + .09 * fi * m)[..., None]


# ------------------------------------------------------------------------------------------------ expressões (gancho formas)
def forma(o, ros, nome, anda, soma=False):
    """Cria (ou troca; soma=True: acrescenta a) uma forma. anda(u, v, y) -> (du, dv, dy) em mm por ponto da face; só mexe na pele da face."""
    me = o.data; K = me.shape_keys.key_blocks; oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; X = np.zeros(len(me.vertices) * 3, np.float32); K['base'].data.foreach_get('co', X); P = X.reshape(-1, 3).astype(float)
    vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); uv = np.zeros(len(vi) * 2, np.float32); me.uv_layers['rosto'].data.foreach_get('uv', uv); face = np.zeros(len(P), bool); face[vi[np.abs(uv.reshape(-1, 2)[:, 1]) < 5]] = True
    L = np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000], 1); du, dv, dy = (np.broadcast_to(np.asarray(d, float), len(P)) * face for d in anda(*L.T)); k = K.get(nome); Q = P
    if k is None: k = o.shape_key_add(name=nome, from_mix=False)
    elif soma: k.data.foreach_get('co', X); Q = X.reshape(-1, 3).astype(float)
    Q = Q + np.stack([du, dy, dv], 1) / 1000; k.data.foreach_set('co', Q.astype(np.float32).ravel()); me.update(); print('[feicao] forma', nome, 'até', round(float(np.linalg.norm(np.stack([du, dy, dv], 1), axis=1).max()), 1), 'mm')


def aflige(o, ros, dentro, sobe=5.0, raio=(15, 11), fora=1.2):
    """Tristeza, preocupação e medo: a ponta de dentro da sobrancelha sobe e as duas se aproximam. dentro = (u, v) dessa ponta. O jogo usa se existir, no lugar de franzir."""
    c, z = dentro
    def anda(u, v, y):
        a = np.abs(u); m = np.exp(-(((a - c) / raio[0]) ** 2 + ((v - z) / raio[1]) ** 2)) * suave(1, 9, v); f = np.exp(-(((a - c - 34) / 16) ** 2 + ((v - z - 4) / raio[1]) ** 2)) * suave(1, 9, v); return -np.sign(u) * .22 * sobe * m * suave(2, 9, a), sobe * m - fora * f, 0
    forma(o, ros, 'aflige', anda)


def move_sobrancelha(o, ros, nome, dentro, fora, sobe, junta=0., meio=0., lado=0, alto=11.):
    """Troca a forma <nome> (testaE lado=-1, testaD lado=1, franze, aflige): a sobrancelha anda como peça única, sem gancho na ponta. dentro/fora = (u, v) das duas
    pontas em repouso; sobe = (mm na ponta de dentro, mm na de fora), a reta entre elas é o giro; meio = mm a mais no meio (arco); junta = mm para o nariz na ponta de
    dentro. O olho pintado nunca é arrastado: só anda pele acima dele."""
    (ud, vd), (uf, vf) = dentro, fora; olho = ros.hh * 1000
    def anda(u, v, y):
        a = np.abs(u); s = (a - ud) / (uf - ud); q = np.clip(s, 0, 1); linha = vd + (vf - vd) * q; w = np.exp(-((v - linha) / alto) ** 4) * suave(olho * .98, olho * .98 + 5, v) * suave(uf + 16, uf + 3, a) * (.45 + .55 * suave(0, ud, a))
        if lado: w = w * suave(-3, 5, u * lado)
        return -np.sign(u) * junta * (1 - q) * w * suave(1, 7, a), (sobe[0] * (1 - q) + sobe[1] * q + meio * 4 * q * (1 - q)) * w, 0
    forma(o, ros, nome, anda)
