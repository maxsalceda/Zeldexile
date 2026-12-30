"""Proporção do Pai Justino, por cima do modelo pronto (malha, ossos, formas, malhas de longe e fichas ao mesmo tempo).

O dono: "o pescoço muito grosso e grande pra cabeça, ele não tem ombros, os punhos parecem quebrados". Aqui:
  cabeça   desce inteira (DESCE) sobre um pescoço mais curto e mais fino, que abre em curva no trapézio
  ombros   a junta vai para fora e para cima; a camisa passa a contornar um ombro redondo (TUBO), com costura de manga e poucas dobras
  braços   mais compridos, na mesma direção de antes (o giro de repouso de cada osso não muda)
  mãos     antebraço, punho e mão novos (justino_mao.npz, feito por mao_modelo.py), com nós, unhas e pesos em curva no punho
  pano     deitado sobre o ombro novo, preso à clavícula e não ao braço
Tudo é medido em metros nos eixos do Blender (x lado esquerdo dele, -y frente, z alto) a partir do resultado final dos outros passos, e por isso as
constantes de reparos/justino.py e feicoes/justino.py continuam valendo."""
import json, os
import bmesh, bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import mor_esqueleto
from mor_mao import segura

AQUI = os.path.dirname(os.path.abspath(__file__))
DESCE = .028                                              # quanto a cabeça desce
JUNTA = dict(Left=(.1930, .0400, 1.3690), Right=(-.1920, .0420, 1.3700)); BRACO, ANTE = .249, .230        # juntas novas do ombro; comprimento do braço e do antebraço
MEIO = -.0033                                             # o meio do rosto
# raio do ombro e da manga ao longo do braço (m a partir da junta; negativo: para o pescoço), e quanto a frente e as costas passam dele
TUBO = ((-.14, .043), (-.09, .041), (-.05, .0395), (-.02, .0395), (0, .0405), (.03, .0425), (.06, .0425), (.10, .0405), (.14, .0400), (.18, .0415), (.22, .0445), (.26, .046))
FUNDO = ((-.14, 1.0), (-.03, 1.06), (.02, 1.16), (.07, 1.18), (.12, 1.12), (.20, 1.05), (.26, 1.0))


def suave(a, b, x): t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def uni(v): v = np.asarray(v, float); return v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-15)
def interp(p, x): p = np.array(p); from_ = np.linspace(p[0, 0], p[-1, 0], 200); y = np.interp(from_, p[:, 0], p[:, 1]); k = np.exp(-.5 * (np.arange(-12, 13) / 5.) ** 2); y = np.convolve(np.pad(y, 12, 'edge'), k / k.sum(), 'valid'); return np.interp(x, from_, y)


# ------------------------------------------------------------------------------------------------ a malha em números
class Malha:
    """Vértices, formas, faces, UV, luz e pesos de uma malha."""
    def __init__(s, o):
        s.o = o; me = o.data; s.n = len(me.vertices); K = me.shape_keys.key_blocks if me.shape_keys else None; s.chaves = {k.name: s.le(k.data) for k in K} if K else {}; s.P = s.chaves['base'].copy() if K else s.le(me.vertices)
        s.F = np.array([p.vertices[:] for p in me.polygons]); s.nomes = [g.name for g in o.vertex_groups]; s.W = np.zeros((s.n, len(s.nomes)))
        for v in me.vertices:
            for g in v.groups: s.W[v.index, g.group] = g.weight
        s.W /= np.maximum(s.W.sum(1, keepdims=True), 1e-9); me.calc_normals_split(); a = np.zeros(len(me.loops) * 3); me.loops.foreach_get('normal', a); s.N = a.reshape(-1, 3, 3); s.UV = {}
        for l in me.uv_layers: a = np.zeros(len(me.loops) * 2); l.data.foreach_get('uv', a); s.UV[l.name] = a.reshape(-1, 3, 2)
        s.pedacos()

    @staticmethod
    def le(d): a = np.zeros(len(d) * 3); d.foreach_get('co', a); return a.reshape(-1, 3)

    def pedacos(s):
        s.A = np.unique(np.sort(np.concatenate([s.F[:, :2], s.F[:, 1:], s.F[:, ::2]]), 1), axis=0); r = np.arange(s.n)
        while True:
            q = r.copy(); np.minimum.at(q, s.A[:, 0], r[s.A[:, 1]]); np.minimum.at(q, s.A[:, 1], r[s.A[:, 0]]); q = q[q]
            if (q == r).all(): break
            r = q
        s.pc = r

    def col(s, f): return [i for i, n in enumerate(s.nomes) if f(n)]
    def vn(s, P): f = np.cross(P[s.F[:, 1]] - P[s.F[:, 0]], P[s.F[:, 2]] - P[s.F[:, 0]]); n = np.stack([sum(np.bincount(s.F[:, k], f[:, j], s.n) for k in range(3)) for j in range(3)], 1); return uni(n)

    def alisa(s, X, peso, voltas, f=.5, volta=0.):
        """Média com os vizinhos, onde peso > 0. volta < 0: sem encolher."""
        k = peso > 0; a, b = s.A[k[s.A].any(1)].T; g = np.maximum(np.bincount(a, minlength=s.n) + np.bincount(b, minlength=s.n), 1)[:, None]; X = X.copy()
        for _ in range(voltas):
            for q in (f, volta) if volta else (f,): X += (np.stack([np.bincount(a, X[b, j], s.n) + np.bincount(b, X[a, j], s.n) for j in range(X.shape[1])], 1) / g - X) * (q * peso)[:, None]
        return X


def refaz(m, F, P, chaves, UV, N, W, nomes):
    """Grava uma malha nova no lugar da de antes, com as mesmas formas, camadas, material e grupos."""
    o = m.o; velho = o.data; me = bpy.data.meshes.new('t'); me.from_pydata(P.tolist(), [], F.tolist())
    for k, a in UV.items(): me.uv_layers.new(name=k).data.foreach_set('uv', a.astype(np.float32).ravel())
    for x in velho.materials: me.materials.append(x)
    me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); me.update()
    vals = [(k.name, k.value, k.slider_min, k.slider_max) for k in velho.shape_keys.key_blocks] if velho.shape_keys else []
    if vals: o.shape_key_clear()
    nm = velho.name; velho.name = nm + '_velha'; o.data = me; me.name = nm; bpy.data.meshes.remove(velho)
    for k, v, lo, hi in vals: q = o.shape_key_add(name=k, from_mix=False); q.data.foreach_set('co', chaves[k].astype(np.float32).ravel()); q.slider_min, q.slider_max, q.value = lo, hi, v
    pesa(o, W, nomes); me.use_auto_smooth = True; me.auto_smooth_angle = 3.1416; me.normals_split_custom_set(uni(N).reshape(-1, 3).tolist()); return Malha(o)


def pesa(o, W, nomes):
    W = np.clip(W, 0, None); k = np.argsort(-W, 1)[:, 4:]; W = W.copy(); np.put_along_axis(W, k, 0, 1); W[W < .004] = 0; W /= np.maximum(W.sum(1, keepdims=True), 1e-9); o.vertex_groups.clear()
    for j, n in enumerate(nomes):
        g = o.vertex_groups.new(name=n); ii = np.where(W[:, j] > 0)[0]; q = np.round(W[ii, j], 4)
        for x in np.unique(q): g.add(ii[q == x].tolist(), float(x), 'REPLACE')
    return W


def divide(m, marca, passo):
    """Arestas mais compridas que o passo, entre pontos marcados, ganham um ponto no meio. Tudo o que é por ponto e por canto divide junto."""
    F, n = m.F, m.n; e = np.sort(np.stack([F, np.roll(F, -1, 1)], 2), 2); L = np.linalg.norm(m.P[e[..., 0]] - m.P[e[..., 1]], axis=2); quer = (L > passo) & marca[e].all(2); ch = e[..., 0].astype(np.int64) * n + e[..., 1]; u = np.unique(ch[quer]); corta = np.isin(ch, u); novo = n + np.searchsorted(u, ch); a, b = u // n, u % n
    por_v = lambda X: np.concatenate([X, (X[a] + X[b]) / 2]); T, org, bar = [], [], []; I = np.eye(3); mid = [(I[i] + I[(i + 1) % 3]) / 2 for i in range(3)]
    for f, (t, c) in enumerate(zip(F, corta)):
        k = c.sum()
        if k == 0: S = [((t[0], I[0]), (t[1], I[1]), (t[2], I[2]))]
        else:
            r = 0
            if k == 1: r = int(np.argmax(c))
            elif k == 2: r = (int(np.argmin(c)) + 1) % 3
            i, j, l = r, (r + 1) % 3, (r + 2) % 3; A_, B_, C_ = (t[i], I[i]), (t[j], I[j]), (t[l], I[l]); p = (novo[f, i], mid[i])
            if k == 1: S = [(A_, p, C_), (p, B_, C_)]
            elif k == 2: q = (novo[f, j], mid[j]); S = [(p, B_, q), (A_, p, q), (A_, q, C_)]
            else: q, s_ = (novo[f, j], mid[j]), (novo[f, l], mid[l]); S = [(A_, p, s_), (p, B_, q), (s_, q, C_), (p, q, s_)]
        for x in S: T.append([y[0] for y in x]); org.append(f); bar.append([y[1] for y in x])
    org, bar = np.array(org), np.array(bar); canto = lambda X: np.einsum('fij,fjk->fik', bar, X[org])
    print('[proporção]', m.o.name, 'triângulos', len(F), '->', len(T)); return refaz(m, np.array(T), por_v(m.P), {k: por_v(v) for k, v in m.chaves.items()}, {k: canto(v) for k, v in m.UV.items()}, canto(m.N), por_v(m.W), m.nomes)


# ------------------------------------------------------------------------------------------------ o corpo
class Lado:
    def __init__(s, ro, ing):
        s.ing = ing; s.l = 'E' if ing == 'Left' else 'D'; s.sg = 1 if ing == 'Left' else -1; h = lambda n: np.array(ro.data.bones[ing + n].head_local); s.j0, s.e0, s.p0 = h('Arm'), h('ForeArm'), h('Hand'); s.d1, s.d2 = uni(s.e0 - s.j0), uni(s.p0 - s.e0)
        s.j = np.array(JUNTA[ing]); s.e = s.j + s.d1 * BRACO; s.p = s.e + s.d2 * ANTE; s.L1, s.L2 = np.linalg.norm(s.e0 - s.j0), np.linalg.norm(s.p0 - s.e0)

    def leva(s, P):
        """Quanto cada ponto anda com as juntas do braço, no lugar de antes."""
        x = P[:, 0] * s.sg; z = P[:, 2]; n = np.array((.907, .42)); d = (x - .165) * n[0] + (z - 1.24) * n[1]; w = suave(-.035, .035, d) * suave(.050, .150, x) * (P[:, 2] > .7) * suave(1.485, 1.450, z)        # do lado de fora da linha que separa o braço do tronco
        t = (P - s.j0) @ s.d1 / s.L1; a = suave(.05, .72, t)[:, None]; return ((s.j - s.j0) * (1 - a) + (s.e - s.e0) * a) * w[:, None], w


def cabeca(P, corpo, junto):
    """A cabeça desce inteira; o pescoço encolhe entre a gola e a linha do queixo à nuca, e afina."""
    d = (P[:, 2] - 1.457 - .35 * (P[:, 1] + .089)) / 1.0595; w = np.where(corpo, suave(-.088, -.020, d), junto); U = np.zeros_like(P); U[:, 2] = -DESCE * w
    x, y, z = P[:, 0] - MEIO, P[:, 1], P[:, 2]; yc = .010 - .40 * (z - 1.455); f = suave(1.424, 1.453, z) * suave(1.552, 1.500, z) * suave(-.070, -.048, y) * suave(.100, .075, np.abs(x)) * corpo
    U[:, 0] += -x * .175 * f; U[:, 1] += -(y - yc) * np.where(y > yc, .10, .05) * f; return U


def tubo(P, W_braco, s, tudo):
    """Leva a camisa ao tubo redondo pescoço-ombro-braço: o deltoide. Devolve a posição e o quanto agiu."""
    N = np.array((s.sg * .050, .040, 1.398)); j, e = s.j, s.e; c0, c1 = uni(j - N), s.d1; Lc = np.linalg.norm(j - N); t = np.linspace(-Lc, .25, 160); eixo = np.where(t[:, None] < 0, j + c0 * t[:, None], j + c1 * t[:, None])
    for _ in range(26): eixo[1:-1] = (eixo[:-2] + 2 * eixo[1:-1] + eixo[2:]) / 4        # o ombro é uma curva, não uma quina
    D = P[:, None] - eixo[None]; r2 = (D ** 2).sum(2); k = r2.argmin(1); q = eixo[k]; sv = t[k]; v = P - q; r = np.linalg.norm(v, axis=1); u = v / (r[:, None] + 1e-9); T = uni(np.gradient(eixo, axis=0))[k]; fora = uni(np.array((s.sg * .55, 0, .83)) - T * (T @ np.array((s.sg * .55, 0, .83)))[:, None])
    c = (u * fora).sum(1); y = u[:, 1]; R = interp(TUBO, sv) * (1 + (interp(FUNDO, sv) - 1) * np.abs(y) ** 1.5)
    m = np.where(sv < .10, suave(-.25, .35, c), 0) * (1 - suave(.06, .13, sv)) + suave(.06, .13, sv) * suave(.35, .75, W_braco); m = m * suave(-Lc + .052, -Lc + .100, sv) * suave(.238, .195, sv) * suave(.115 * (g := suave(.03, .10, sv)) + (R + .050) * (1 - g), .085 * g + (R + .008) * (1 - g), r) * (P[:, 0] * s.sg > .05)        # nas costas, só o que está rente ao ombro: a omoplata fica; m = np.where(tudo, m, 0)
    return q + u * (r + (R - r) * m)[:, None], m, sv, c


def aplica(o, ro, outros, saida, nome='justino'):
    img = bpy.data.images.load(os.path.join(saida, nome + '_cor.png'), check_existing=False); img.colorspace_settings.name = 'sRGB'; img.alpha_mode = 'CHANNEL_PACKED'; W_, H_ = img.size; px = np.array(img.pixels[:], np.float32).reshape(H_, W_, 4)
    L = [Lado(ro, i) for i in ('Left', 'Right')]; m = Malha(o); tri0 = len(m.F)
    def cor(m): u = m.UV['UVMap'].mean(1); return px[np.clip((u[:, 1] * H_).astype(int), 0, H_ - 1), np.clip((u[:, 0] * W_).astype(int), 0, W_ - 1), :3]
    FI = json.load(open(os.path.join(saida, nome + '_rig.json')))
    # quem é quem
    def separa(m):
        q, n_ = np.unique(m.pc, return_counts=True); corpo = m.pc == max(q, key=lambda k: np.ptp(m.P[m.pc == k, 2])); pano = np.zeros(m.n, bool); alto = np.zeros(m.n, bool); miudo = []
        for k, c in zip(q, n_):
            i = np.where(m.pc == k)[0]; p = m.P[i]
            if corpo[i[0]]: continue
            if 1.38 < p[:, 2].max() < 1.48 and p[:, 2].min() < 1.05 and p[:, 0].min() > 0: pano[i] = True
            elif p[:, 2].mean() > 1.485 or p[:, 2].min() > 1.45: alto[i] = True
            elif p[:, 2].min() > 1.10: miudo.append(i)
        conta = np.bincount([len(i) for i in miudo]).argmax()        # as contas da nuca ficam acima da gola: são do colar, não da cabeça
        for k, c in zip(q, n_):
            i = np.where(m.pc == k)[0]
            if c == conta and alto[i[0]] and m.P[i, 2].mean() < 1.50 and np.ptp(m.P[i], axis=0).max() < .018: alto[i] = False; miudo.append(i)
        return corpo, pano, alto, miudo
    tom = tom_do_braco(m, L, cor(m)); m = sem_braco(m, L, cor(m)); outros_m = [sem_braco(q, L, cor(q)) for q in map(Malha, outros)]
    corpo, pano, alto, miudo = separa(m); m = divide(m, corpo & (m.P[:, 2] > 1.13) & (m.P[:, 2] < 1.47) & (np.abs(m.P[:, 0]) > .07) & (np.abs(m.P[:, 0]) < .30), .0155); corpo, pano, alto, miudo = separa(m); m = divide(m, corpo & sum((np.linalg.norm(m.P - s.e0, axis=1) < .095) & ((m.P - s.e0) @ s.d2 < .016) & (m.P[:, 0] * s.sg > .15) for s in L).astype(bool), .0110); corpo, pano, alto, miudo = separa(m); print('[proporção] pano', pano.sum(), 'cabeça', alto.sum(), 'miudezas', len(miudo))
    c = cor(m); escura = np.zeros(m.n); cont = np.zeros(m.n); [np.add.at(escura, m.F[:, k], (c[:, 0] < .5) & (c[:, 0] > c[:, 2] * 1.2)) for k in range(3)]; [np.add.at(cont, m.F[:, k], 1) for k in range(3)]; pele = escura / np.maximum(cont, 1) > .5
    P0 = m.P.copy(); P = P0.copy(); N0 = m.vn(P0)
    # 1. o braço vai com a junta do ombro, 2. a cabeça desce e o pescoço afina
    U = np.zeros_like(P)
    for s in L: U += s.leva(P0)[0]
    U[alto] = 0; P = P0 + U + cabeca(P0, corpo | pano, alto * 1.)
    # 3. o ombro redondo
    ag = np.zeros(m.n); SV = np.full(m.n, 9.); CO = np.zeros(m.n)
    for s in L:
        wb = m.W[:, m.col(lambda n: n.endswith('_' + s.l) and any(t in n for t in ('braco', 'ante', 'cotovelo', 'punho', 'ombro')) or n in (s.ing + 'Arm', s.ing + 'ForeArm'))].sum(1); Q, a, sv, co = tubo(P, wb, s, corpo & ~pele); k = a > 0; P[k] = Q[k]; ag = np.maximum(ag, a); d = P0[:, 0] * s.sg > 0; SV[d] = sv[d]; CO[d] = co[d]
    perto = suave(.02, .3, m.alisa(ag[:, None], corpo * 1., 6)[:, 0]) * (corpo & ~pele); P = m.alisa(P, perto * .9, 14, .52, -.54)
    P = cotovelo(P, m, L, corpo & ~pele); ax = axila(P, L, corpo & ~pele); P = m.alisa(P, ax, 40, .52, -.50)
    P = dobras(P, m, L, corpo & ~pele); P, quina = sem_quina(P, m, corpo & ~pele)
    # o pescoço: sem cordas nem sulcos
    gar = corpo & pele & (P0[:, 2] > 1.36); w = gar * suave(1.375, 1.40, P0[:, 2]) * suave(1.492, 1.470, P0[:, 2]) * suave(-.075, -.055, P0[:, 1]) * suave(.11, .09, np.abs(P0[:, 0])) * suave(.72, .98, m.alisa(pele[:, None] * 1., corpo * 1., 5)[:, 0]); P = m.alisa(P, w, 30, .5, -.52)
    # a boca da manga fecha sobre o antebraço
    P = boca_da_manga(m, P, L, corpo)
    PA = Pano(m, P0, P, corpo, pano); P[pano] = PA.em(PA.U)
    # contas e botões andam inteiros com o que está debaixo deles
    arv = BVHTree.FromPolygons(P0.tolist(), m.F[corpo[m.F].all(1)].tolist()); Fc = m.F[corpo[m.F].all(1)]
    cen, anda = np.array([P0[i].mean(0) for i in miudo]), []
    for a in cen: q, _, f, _ = arv.find_nearest(Vector(a)); t = Fc[f]; w = 1 / (np.linalg.norm(P0[t] - np.array(q), axis=1) + 1e-4); anda.append((P[t] - P0[t]).T @ (w / w.sum()))
    k = np.exp(-(((cen[:, None] - cen[None]) ** 2).sum(2)) / .022 ** 2); conta = np.bincount([len(i) for i in miudo]).argmax(); eh = np.array([len(i) == conta and np.ptp(P0[i], axis=0).min() > .7 * np.ptp(P0[i], axis=0).max() for i in miudo])        # os botões são chatos
    anda = np.where(eh[:, None], k @ np.array(anda) / k.sum(1)[:, None], np.array(anda))        # as contas seguem juntas, sem se amontoar
    novo = cen + anda; raio = np.array([np.ptp(P0[i], axis=0).max() / 2 for i in miudo]); arv = BVHTree.FromPolygons(P.tolist(), Fc.tolist())
    for _ in range(3):        # e nenhuma afunda na pele nem na gola
        sobe = np.zeros_like(novo)
        for j, a in enumerate(novo): q, n, _, _ = arv.find_nearest(Vector(a)); h = (a - np.array(q)) @ np.array(n); h = h if len(miudo[j]) == conta else 9; sobe[j] = np.array(n) * max(0, raio[j] * .85 - h)
        novo = novo + np.maximum(np.abs(sobe), np.abs(k @ sobe / k.sum(1)[:, None])) * np.sign(sobe + 1e-12 * (k @ sobe)) * eh[:, None]
    for i, a, b in zip(miudo, cen, novo): P[i] = P0[i] + b - a
    N1 = m.vn(P); N = uni(m.N + (N1 - N0)[m.F])
    # a luz da camisa no ombro novo: lisa, da forma, e não os caroços da malha
    so = corpo & ~pele; Ns = uni(m.alisa(N1, so * 1., 10)); w = (np.maximum(suave(0, .45, perto), suave(.10, .45, quina)) * so)[m.F][..., None]; N = uni(N * (1 - w) + Ns[m.F] * w)
    chaves = {k: v + (P - P0) for k, v in m.chaves.items()}; pesa_pano(m, pano); PA.pesa(m); pesa_cotovelo(m, P, L, corpo & ~pele); m.W = m.alisa(m.W, ax, 14); m2 = refaz(m, m.F, P, chaves, m.UV, N, m.W, m.nomes); so = corpo & ~pele
    pinta_camisa(px, m2, L, so); PA.pinta(px, [m2] + outros_m, [separa(q)[1] for q in [m2] + outros_m]); BO = [Boca(m2, s, corpo) for s in L]
    for s in L: print('[proporção]', s.ing, 'junta', s.j.round(4), 'cotovelo', s.e.round(4), 'punho', s.p.round(4))
    # as malhas de longe andam o que andou a superfície mais próxima
    arv = BVHTree.FromPolygons(P0.tolist(), m.F.tolist())
    for lod, q in enumerate(outros_m, 1):
        ml = q; D = np.zeros_like(ml.P)
        for i, p in enumerate(ml.P): c_, _, f, _ = arv.find_nearest(Vector(p)); t = m.F[f]; b = bari(P0[t], np.array(c_)); D[i] = b @ (P - P0)[t]
        cl, pl, _, _ = separa(ml); pesa_pano(ml, pl); pesa_cotovelo(ml, ml.P + D, L, cl); ml.W = ml.alisa(ml.W, axila(ml.P + D, L, cl), 14 // (2 * lod))
        n0 = ml.vn(ml.P); n1 = ml.vn(ml.P + D); ml = refaz(ml, ml.F, ml.P + D, {}, ml.UV, uni(ml.N + (n1 - n0)[ml.F]), ml.W, ml.nomes); ml = PA.poe(ml, separa(ml)[1], lod); poe_maos(ml, L, FI, lod, BO)
    pontos = pontos_do_pano(FI, m, P0, P, pano, L); m2 = PA.poe(m2, pano, 0); m2, dedos = poe_maos(m2, L, FI, 0, BO); pinta_maos(px, tom); ossos(ro, L, {**dedos, **pontos}); fichas(o, ro, FI, dedos, L, saida, nome)
    img.pixels = px.ravel(); img.filepath_raw = os.path.join(saida, nome + '_cor.png'); img.file_format = 'PNG'; img.save(); print('[proporção] triângulos', tri0, '->', len(m2.F))


def bari(T, p): b = np.clip(np.linalg.lstsq(np.vstack([T.T, np.ones(3) * .3]), np.append(p, .3), rcond=None)[0], 0, 1); return b / b.sum()


# ------------------------------------------------------------------------------------------------ antebraço e mão
def do_unity(p): return np.array((-p[0], -p[2], p[1]), float)
MAO = np.load(os.path.join(AQUI, 'justino_mao.npz'))


def pele_do_braco(m, L, c):
    """As faces da pele antiga, da boca da manga à ponta dos dedos."""
    C = m.P[m.F].mean(1); r = np.zeros(len(m.F), bool)
    for s in L: x = (C - s.e0) @ s.d2; r |= (x > .024) & (np.abs(C[:, 0]) > .2) & (np.linalg.norm(C - s.e0 - x[:, None] * s.d2, axis=1) < .16) & (C[:, 2] > .7)
    return r & (c[:, 0] < .5) & (c[:, 0] > c[:, 2] * 1.25)
def tom_do_braco(m, L, c): return np.median(c[pele_do_braco(m, L, c)], 0)
def sem_braco(m, L, c):
    fica = ~pele_do_braco(m, L, c); usa, F = np.unique(m.F[fica], return_inverse=True); return refaz(m, F.reshape(-1, 3), m.P[usa], {k: v[usa] for k, v in m.chaves.items()}, {k: v[fica] for k, v in m.UV.items()}, m.N[fica], m.W[usa], m.nomes)


def boca_da_manga(m, P, L, corpo):
    """O anel de dentro do punho arregaçado entra na pele: entre os dois não se vê o vazio. E o punho abraça mais o antebraço."""
    e = np.sort(np.concatenate([m.F[:, :2], m.F[:, 1:], m.F[:, ::2]]), 1); u, n = np.unique(e, axis=0, return_counts=True); beira = np.zeros(m.n, bool); beira[u[n == 1]] = True; P = P.copy()
    for s in L:
        for _ in range(3):        # o punho volta ao meio do antebraço: por dentro dele o raio é o mesmo em toda a volta
            x = (P - s.e) @ s.d2; v = P - s.e - x[:, None] * s.d2; r = np.linalg.norm(v, axis=1); k = corpo & (x > .044) & (x < .078) & (r > .015) & (r < .085); E1 = uni(np.cross(s.d2, (0, 1, 0))); G1 = np.cross(s.d2, E1); g = np.arctan2(v @ G1, v @ E1); a = np.linspace(-np.pi, np.pi, 25)[:-1]; R = np.array([np.percentile(r[k][q], 6) if (q := np.abs((g[k] - t + np.pi) % (2 * np.pi) - np.pi) < .35).sum() > 2 else .034 for t in a]); f = 2 * ((R * np.cos(a)).mean() * E1 + (R * np.sin(a)).mean() * G1); P = P - f * (suave(-.075, .020, x) * corpo * (np.linalg.norm(P - s.e, axis=1) < .13) * (P[:, 0] * s.sg > .2))[:, None]; print('[proporção] punho fora do meio mm', round(np.linalg.norm(f) * 1000, 1))
        x = (P - s.e) @ s.d2; v = P - s.e - x[:, None] * s.d2; r = np.linalg.norm(v, axis=1); b = beira & corpo & (r < .08) & (x > .01) & (x < .06); viz = np.zeros(m.n, bool); viz[m.A[b[m.A[:, 0]], 1]] = True; viz[m.A[b[m.A[:, 1]], 0]] = True; viz &= ~b
        g = np.arctan2(v @ G1, v @ E1); q = corpo & (x > .050) & (x < .078) & (r > .027) & (r < .075) & ~viz & ~b; a = np.linspace(-np.pi, np.pi, 37)[:-1]; R = np.array([np.percentile(r[q][z], 5) if (z := np.abs(np.angle(np.exp(1j * (g[q] - t)))) < .30).sum() > 2 else np.nan for t in a]); R[np.isnan(R)] = np.nanmean(R); R = sum(np.roll(R, i) for i in (-2, -1, 0, 1, 2)) / 5        # e fica redondo e justo: 2 mm e pouco de folga da pele
        k = corpo & (r < .080) & (x > -.03) & (x < .09); f = 1 + (.0350 / np.interp(g, np.append(a, np.pi), np.append(R, R[0])) - 1) * suave(-.015, .045, x); P[k] = (P - v * (1 - f)[:, None])[k]; v = P - s.e - x[:, None] * s.d2; r = np.linalg.norm(v, axis=1); print('[proporção] beira da manga', int(b.sum()), int(viz.sum()), 'raio mm', (R.min() * 1000).round(1), (R.max() * 1000).round(1), '-> 35')
        for q, alvo in ((b, .018), (viz, .026)): P[q] = (s.e + x[:, None] * s.d2 + v / r[:, None] * alvo)[q]
    return P


class Boca:
    """A boca da manga arregaçada, medida em volta do antebraço: a pele nova enche o punho com 2 mm de folga e anda com ele."""
    def __init__(b, m, s, corpo):
        b.s = s; x = (m.P - s.e) @ s.d2; v = m.P - s.e - x[:, None] * s.d2; r = np.linalg.norm(v, axis=1); b.E = uni(np.cross(s.d2, (0, 1, 0))); b.G = np.cross(s.d2, b.E); g = np.arctan2(v @ b.G, v @ b.E); k = corpo & (x > .044) & (x < .078) & (r > .0275) & (r < .075); a = np.linspace(-np.pi, np.pi, 37)[:-1]; R = []
        for q in a: d = np.abs((g[k] - q + np.pi) % (2 * np.pi) - np.pi) < .30; R.append(np.percentile(r[k][d], 4) if d.sum() > 2 else np.nan)
        R = np.array(R); R[np.isnan(R)] = np.nanmean(R); R = sum(np.roll(R, i) for i in (-2, -1, 0, 1, 2)) / 5; b.a, b.R = np.append(a, np.pi), np.append(R, R[0]); b.fim = x[k].max(); k = corpo & (x > -.01) & (r < .075); b.arv = BVHTree.FromPolygons(m.P.tolist(), m.F[k[m.F].all(1)].tolist()); b.F, b.P, b.W = m.F[k[m.F].all(1)], m.P, m.W; print('[proporção]', s.ing, 'boca da manga: raio mm', (R * 1000).min().round(1), (R * 1000).max().round(1), 'até', b.fim.round(4))

    def cabe(b, V, W, lod, X, Sd, Nn):
        """O antebraço numa curva só: da largura da boca da manga até o punho, sem mudar de inclinação de repente. Sd e Nn: os lados largo e fundo da mão."""
        s = b.s; x = (V - s.e) @ s.d2; v = V - s.e - x[:, None] * s.d2; perto = x < .245; u, w = v @ Sd, v @ Nn; cx = np.linspace(.03, .24, 43); C = []
        for a in cx: k = perto & (np.abs(x - a) < .006 + .006 * lod); C.append(((np.percentile(u[k], 98) + np.percentile(u[k], 2)) / 2, (np.percentile(w[k], 98) + np.percentile(w[k], 2)) / 2) if k.sum() > 5 else (np.nan, np.nan))
        C = np.array(C); ok = ~np.isnan(C[:, 0]); C = np.stack([np.polyval(np.polyfit(cx[ok], C[ok, j], 3), cx) for j in (0, 1)], 1); some = suave(.10, .20, cx)[:, None]; C = C * some; cu, cw = (np.interp(x, cx, C[:, j]) for j in (0, 1)); u1, w1 = u - cu, w - cw; r = np.hypot(u1, w1); g = np.arctan2(w1, u1); la, fu = interp(LARGO, x) / 2, interp(FUNDO_ANTE, x) / 2; alvo = 1 / np.sqrt((np.cos(g) / la) ** 2 + (np.sin(g) / fu) ** 2) - .0008 * lod
        gb = np.arctan2(v @ b.G, v @ b.E); teto = np.interp(gb, b.a, b.R) - .0018 - .001 * lod; alvo = np.where(x < b.fim + .004, np.minimum(alvo, teto), alvo); dentro = suave(.045, .025, x) * .006; k = suave(.232, .185, x); r2 = r + (alvo + (r - alvo) * .12 * suave(.10, .17, x) - dentro - r) * k; f = (r2 / (r + 1e-9))[:, None]; V = V + (u1[:, None] * Sd + w1[:, None] * Nn) * (f - 1); W = W.copy()
        for i in np.where(x < .112)[0]:
            q, _, f, _ = b.arv.find_nearest(Vector(V[i])); t = b.F[f]; f = suave(.112, .070, x[i]); W[i, :b.W.shape[1]] = W[i, :b.W.shape[1]] * (1 - f) + f * (bari(b.P[t], np.array(q)) @ b.W[t])
        return V, W, k[:, None]


# largura e fundo do antebraço (m) pela distância do cotovelo (m)
LARGO = ((.02, .068), (.07, .0675), (.10, .0660), (.14, .0618), (.18, .0567), (.21, .0525), (.24, .0510)); FUNDO_ANTE = ((.02, .064), (.07, .0630), (.10, .0605), (.14, .0545), (.18, .0470), (.21, .0405), (.24, .0390))


# a costura da cava: um plano pela junta, inclinado para fora em cima, que recua na frente e atrás
def cava(P, s): v = P - s.j; return v @ np.array((s.sg * .955, 0, .297)) - .006 + 2.2 * (v[:, 1] - .004) ** 2, v
# as dobras da camisa, como um idoso magro a veste: do ombro para a axila na frente e atrás, uma no braço e uma no peito. (pontos em x para fora, y, z), funda mm, larga mm
DOBRAS = ((((.196, -.022, 1.392), (.184, -.052, 1.350), (.158, -.068, 1.300), (.150, -.070, 1.262)), 2.6, 8.), (((.170, -.045, 1.392), (.150, -.070, 1.352), (.128, -.082, 1.300)), 1.9, 8.5), (((.232, -.030, 1.335), (.215, -.036, 1.285), (.206, -.020, 1.245)), 2.4, 7.5),
          (((.194, .078, 1.385), (.176, .108, 1.335), (.160, .115, 1.280)), 1.7, 9.), (((.160, .105, 1.385), (.130, .125, 1.325), (.116, .130, 1.260)), 1.4, 9.))


def KD(q, P):
    d = np.full(len(P), 9.); k = np.zeros(len(P), int)
    for i, a in enumerate(q): e = np.linalg.norm(P - a, axis=1); m = e < d; d[m] = e[m]; k[m] = i
    return d, k
def perto_da_dobra(P, sg, pts):
    """Distância de cada ponto (mm) à dobra, e onde ele cai ao longo dela (0 a 1)."""
    p = np.array(pts, float) * (sg, 1, 1); t = np.linspace(0, 1, 90); q = np.stack([np.interp(t, np.linspace(0, 1, len(p)), p[:, i]) for i in range(3)], 1)
    for _ in range(120): q[1:-1] = (q[:-2] + 2 * q[1:-1] + q[2:]) / 4
    _, i = KD(q, P); return _ * 1000, t[i]


def dobras(P, m, L, onde):
    n = m.vn(P); S = P.copy()
    for s in L:
        for pts, fu, la in DOBRAS:
            p = np.array(pts); k = np.where(onde & (P[:, 0] * s.sg > .08) & (P[:, 2] > 1.2))[0]; arv = np.array(pts) * (s.sg, 1, 1); q = np.stack([P[k][np.linalg.norm(P[k] - a, axis=1).argmin()] for a in arv]); q[:, 0] *= s.sg; d, t = perto_da_dobra(P[k], s.sg, q); f = np.sin(np.pi * np.clip(t, .04, .96)) ** .7; h = f * fu * (-np.exp(-(d / la) ** 2) + .75 * np.exp(-((d - 2 * la) / la) ** 2)); S[k] += n[k] * (h / 1000)[:, None]; s.dob = getattr(s, 'dob', []) + [(q, fu, la)]
    return S


def pinta_camisa(px, m, L, so):
    """Na pintura da camisa: a costura da cava com pesponto e o fundo de cada dobra, num tom quente e baixo como as que já existem."""
    H, W = px.shape[:2]; Q = m.UV['UVMap'] * (W, H); n = 0
    for s in L:
        k = so[m.F].all(1) & (m.P[m.F][:, :, 0].mean(1) * s.sg > .09) & (m.P[m.F][:, :, 2].min(1) > 1.21); Y, X, B = [], [], []
        for f in np.where(k)[0]:
            t = Q[f]; lo, hi = np.floor(t.min(0) - 1).astype(int), np.ceil(t.max(0) + 1).astype(int); xx, yy = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); a, b, c = t; d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
            if abs(d) < 1e-6: continue
            x, y = xx + .5, yy + .5; w1 = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / d; w2 = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / d; w = np.stack([1 - w1 - w2, w1, w2], -1); g = (w > -.12).all(-1) & (xx >= 0) & (yy >= 0) & (xx < W) & (yy < H); Y.append(yy[g]); X.append(xx[g]); B.append(w[g] @ m.P[m.F[f]])
        Y, X, B = map(np.concatenate, (Y, X, B)); _, u = np.unique(Y * W + X, return_index=True); Y, X, B = Y[u], X[u], B[u]; d, v = cava(B, s); d = d * 1000; fora = suave(-.095, -.062, v[:, 2]) * suave(.115, .10, np.linalg.norm(v, axis=1)); linha = fora * np.exp(-(d / 1.15) ** 2); sombra = fora * np.exp(-((d - 2.2) / 4.0) ** 2); arco = np.arctan2(v[:, 1], v[:, 2]) * 95; ponto = fora * suave(-.052, -.028, v[:, 2]) * np.exp(-((d + 4.2) / .8) ** 2) * (np.sin(arco * 2 * np.pi / 6.5) > -.2)
        fundo = np.zeros(len(B)); larga = np.zeros(len(B))
        for q, fu, la in s.dob: e, t = perto_da_dobra(B, s.sg, q); f = np.sin(np.pi * np.clip(t, .02, .98)) ** .8 * (t > .01) * (t < .99); fundo = np.maximum(fundo, f * np.exp(-(e / 2.6) ** 2)); larga = np.maximum(larga, f * np.exp(-(e / (la * .75)) ** 2))
        esc = np.clip(.30 * linha + .12 * sombra + .13 * ponto + .10 * fundo + .15 * larga, 0, .55); px[Y, X, :3] *= 1 - esc[:, None] * np.array((.74, .82, .90)); n += len(Y)
    print('[proporção] camisa pintada', n, 'texels')


def pesa_pano(m, pano):
    """O pano fica com a clavícula e o tronco: do braço, só um quarto do que tinha. Assim o canto de fora não sobe em bico com o braço."""
    c = lambda n: m.nomes.index(n); br = [i for i, n in enumerate(m.nomes) if n in ('LeftArm', 'LeftForeArm', 'zx_ombro_E', 'zx_cotovelo_E') or n.startswith('zx_braco') and n.endswith('_E')]; k = np.where(pano)[0]; s = m.W[k][:, br].sum(1); m.W[np.ix_(k, br)] *= .30; m.W[k, c('LeftShoulder')] += s * .45; m.W[k, c('Spine')] += s * .25


def pontos_do_pano(FI, m, P0, P, pano, L):
    """As juntas da cadeia do pano andam com o pano em volta delas."""
    k = np.where(pano)[0]; R = {}
    for c in FI['cadeias']:
        if c['tipo'] != 'pano': continue
        q = [do_unity(c['pontos'][i * 3:i * 3 + 3]) for i in range(len(c['ossos']) + 1)]; q = [a + (np.exp(-(np.linalg.norm(P0[k] - a, axis=1) / .03) ** 2)[:, None] * (P - P0)[k]).sum(0) / (np.exp(-(np.linalg.norm(P0[k] - a, axis=1) / .03) ** 2).sum() + 1e-12) for a in q]; c['pontos'] = [x for a in q for x in mor_esqueleto.Corpo.eixo(a)]
        for i, n in enumerate(c['ossos']): R[n] = (q[i], q[i + 1])
    return R


def fichas(o, ro, FI, dedos, L, saida, nome):
    """As fichas do jogo com os números novos: dedos, pano, apoios, mão que segura, olhos e boca."""
    E = mor_esqueleto.Corpo.eixo; MA = json.load(open(os.path.join(saida, nome + '_mao.json')))
    for s in L:
        f = next(x for x in FI['maos'] if x['lado'] == s.l); q = dedos['pontos_' + s.l]; f['grosso'] = round(float(MAO['grosso']) * float(MAO['esc']), 5)
        for d in range(5): (f['polegar'] if d == 4 else f['dedos'][d])['pontos'] = [x for p in q[d] for x in E(p)]
        fr = do_unity(f['frente']); pa = do_unity(f['palma']); po = uni(q[3, 0] - q[0, 0]); po = uni(po - fr * (po @ fr)); f['polegarPara'] = E(po); v0 = uni(q[4, 3] - q[4, 0]); r = MA[s.l]['radius']
        at = (q[:4, 0] * .65 + q[:4, 1] * .35).mean(0) + pa * r; MA[s.l].update(at=E(at), along=E(po)); ei = np.cross(v0, uni(q[2, 0] - q[4, 0] + pa * .045)); f['polegarEixo'] = E(uni(ei))
    for k in ('boca', 'olhos'): MA[k][1] = round(MA[k][1] - DESCE, 4)
    json.dump(MA, open(os.path.join(saida, nome + '_mao.json'), 'w'), indent=1); c = mor_esqueleto.Corpo(o, ro, nome, None); c.ficha = FI; P = c.P; dono = lambda t: np.where(c.W[:, [i for i, n in enumerate(c.nomes) if n.startswith(t)]].sum(1) > .3)[0]; inteira = lambda t: np.where(c.pc == np.bincount(c.pc[dono(t)]).argmax())[0]; c.pano, c.faixa = inteira('zx_panof_'), inteira('zx_faixa_'); alto = P[c.pano, 2].max(); fre = P[c.pano, 1] < P[c.pano][P[c.pano, 2] > alto - .03, 1].mean(); c.panos = []
    for x in FI['cadeias']:
        if x['tipo'] in ('pano', 'faixa'): n = len(x['ossos']) + 1; c.panos.append(([do_unity(x['pontos'][i * 3:i * 3 + 3]) for i in range(n)], tuple(do_unity(x['dir'])), c.faixa if x['tipo'] == 'faixa' else c.pano[fre] if 'panof' in x['ossos'][0] else c.pano[~fre]))
    c.apoios(); json.dump(FI, open(os.path.join(saida, nome + '_rig.json'), 'w'), indent=0); pior = max(np.linalg.norm(np.array(ro.data.bones[n].head_local) - do_unity(p[i * 3:i * 3 + 3])) for f in FI['maos'] for d in f['dedos'] + [f['polegar']] for p in [d['pontos']] for i, n in enumerate(d['ossos'])); pior = max([pior] + [np.linalg.norm(np.array(ro.data.bones[n].head_local) - do_unity(x['pontos'][i * 3:i * 3 + 3])) for x in FI['cadeias'] for i, n in enumerate(x['ossos'])]); print('[proporção] fichas: maior diferença entre junta da ficha e osso, mm', round(pior * 1000, 3)); assert pior < .001


# as duas beiras do pano: distância do alto do ombro ao longo do pano (m, negativo na frente) e o x da beira do pescoço e da beira do ombro
BEIRAS = ((-.52, .061, .176), (-.30, .063, .175), (-.15, .066, .172), (-.05, .069, .165), (.03, .067, .163), (.12, .052, .166), (.22, .030, .167), (.32, .020, .167), (.54, .020, .170))


class Pano:
    """O pano xadrez refeito como pano: o antigo é aberto no plano, ganha beiras lisas e uma malha em grade, é deitado de volta com os comprimentos que tem no
    plano (rente à camisa por cima do ombro, igual ao de antes do peito para baixo) e o xadrez é riscado no próprio tecido. t: atravessado; s: ao comprido."""
    NT, NS, PT, PS = 12, 66, 2, 6
    def __init__(s, m, P0, P, corpo, pano):
        k = np.where(pano)[0]; X0 = P0[k]; s.U, _, fo = abre(m, P0, pano, corpo); u = np.unique(fo); es = np.sort(np.concatenate([fo[:, :2], fo[:, 1:], fo[:, ::2]]), 1); v_, c = np.unique(es, axis=0, return_counts=True); nb = np.unique(v_[c == 1]); t, s_ = s.U.T
        s.s0, s.s1 = np.percentile(s_[u], (.8, 99.2)) + (.027, -.006); sb = np.linspace(s.s0, s.s1, 200); me = np.median(t[u])
        def beira(sg): q = nb[(t[nb] - me) * sg > .02]; w = np.exp(-((sb[:, None] - s_[q][None]) / .012) ** 2) * np.exp(sg * (t[q] - me) / .008) + 1e-30; r = (w * t[q]).sum(1) / w.sum(1); g = np.exp(-((sb[:, None] - sb[None]) / .070) ** 2); g = g * (np.abs(sb - (s.s0 + s.s1) / 2) < (s.s1 - s.s0) / 2 - .035); y = g @ r / g.sum(1); i = np.arange(200).clip(*(np.searchsorted(sb, (s.s0 + .05, s.s1 - .05)))); return y[i]
        topo = s_[X0[:, 2].argmax()]; cr = np.exp(-((sb - topo) / .080) ** 2); s.sb, s.e, s.d = sb, beira(-1) + .009 * cr, beira(1) - .014 * cr; print('[proporção] pano: largura mm', ((s.d - s.e) * 1000)[[0, 50, 100, 150, 199]].round(), 'comprido', round((s.s1 - s.s0) * 1000))
        s.uu, s.ss = np.linspace(0, 1, s.NT + 1), np.linspace(s.s0, s.s1, s.NS + 1); S_, V_ = np.meshgrid(s.ss, s.uu, indexing='ij'); T_ = s.t_de(V_, S_); q = np.stack([T_, S_], 2).reshape(-1, 2); X = np.zeros((len(q), 3)); s.q = q
        for i, a in enumerate(q):        # a forma de antes, na grade: reta ajustada em volta de cada ponto
            d = s.U[u] - a; w = np.exp(-(d ** 2).sum(1) / .013 ** 2) + 1e-9 * np.exp(-(d ** 2).sum(1) / .04 ** 2); A = np.column_stack([np.ones(len(d)), d]); M = (A * w[:, None]).T @ A + np.diag((0, 1e-5, 1e-5)) * w.sum(); X[i] = np.linalg.solve(M, (A * w[:, None]).T @ X0[u])[0]
        G = X.reshape(s.NS + 1, s.NT + 1, 3); x_ = np.linspace(-1, 1, s.NT + 1)
        for L_ in (np.arange(13), s.NS - np.arange(13)):        # as pontas caem a prumo e acabam numa barra reta, de cantos vivos
            fim = np.stack([G[L_[9], :, 0], G[L_[2:7], :, 1].mean(0) - ((.012 + .028 * suave(-.4, .6, x_)) if L_[0] == 0 else 0), np.polyval(np.polyfit(x_[2:-2], G[L_[0], 2:-2, 2], 1) * (.30, 1), x_)], 1); f = (1 - np.arange(13) / 12)[:, None, None]; G[L_] = G[L_[12]][None] * (1 - f) + fim[None] * f
        X = G.reshape(-1, 3); s.X0 = X.copy(); n1 = s.NT + 1; I = np.arange(len(q)).reshape(-1, n1); par = lambda a, b: np.stack([a.ravel(), b.ravel()], 1); A = np.concatenate([par(I[1:], I[:-1]), par(I[:, 1:], I[:, :-1]), par(I[1:, 1:], I[:-1, :-1]), par(I[1:, :-1], I[:-1, 1:])]); a, b = A.T; L0 = np.linalg.norm(q[a] - q[b], axis=1); n_ = len(q); gr = (np.bincount(a, minlength=n_) + np.bincount(b, minlength=n_))[:, None]
        media = lambda Z: np.stack([np.bincount(a, Z[b, j], n_) + np.bincount(b, Z[a, j], n_) for j in range(Z.shape[1])], 1) / gr
        T = m.F[corpo[m.F].all(1)]; a0, a1 = BVHTree.FromPolygons(P0.tolist(), T.tolist()), BVHTree.FromPolygons(P.tolist(), T.tolist()); Mv = np.zeros_like(X)
        for i, p in enumerate(X): c_, _, f, _ = a0.find_nearest(Vector(p)); Mv[i] = bari(P0[T[f]], np.array(c_)) @ (P - P0)[T[f]]
        z = X[:, 2]; w = suave(1.030, 1.270, z)[:, None]; cola = suave(1.290, 1.370, z)
        for _ in range(60): Mv += (media(Mv) - Mv) * .6
        X = X + Mv * w; db = np.minimum(V_, 1 - V_).ravel() * (np.interp(q[:, 1], sb, s.d - s.e)); alto = .0072 - .0036 * suave(.024, 0, db) * cola + .003 * suave(.6, 1, V_.ravel()) * suave(1.20, 1.27, z) * suave(1.40, 1.34, z); Q, Nn = np.zeros_like(X), np.zeros_like(X)
        B_ = np.array(BEIRAS); so = q[:, 1] - topo; sm = lambda c: interp(np.column_stack([B_[:, 0], B_[:, c]]), so); xt = sm(1) + V_.ravel() * (sm(2) - sm(1)); X[:, 0] += (xt - X[:, 0]); vert = np.abs(np.round((q[a, 1] - q[b, 1]) / (s.ss[1] - s.ss[0]))) * (V_.ravel()[a] == V_.ravel()[b]) > .5
        for volta in range(700):
            if volta % 8 == 0:
                for i in range(n_): c_, n, _, _ = a1.find_nearest(Vector(X[i])); Q[i], Nn[i] = c_, n
                for _ in range(3): Nn = uni(media(Nn) + Nn)
            d = ((X - Q) * Nn).sum(1); X = X + Nn * (np.maximum(alto - d, 0) + np.minimum(alto * 1.08 - d, 0) * .25 * cola)[:, None] * w
            if volta < 600: V = media(X) - X; X = X + Nn * ((V * Nn).sum(1) * (.12 + .25 * cola))[:, None] * w;
            if volta < 640: G = X.reshape(-1, n1, 3); G[1:-1] += ((G[:-2] + G[2:]) / 2 - G[1:-1]) * .22 * w.reshape(-1, n1, 1)[1:-1]
            e = X[b] - X[a]; c = np.linalg.norm(e, axis=1)
            for sg in (-1, 1):        # o que sobra de pano desce para a ponta, em vez de enrugar no peito
                h = so * sg > 0; k_ = vert & h[a]; X[h, 2] -= (np.sum((L0 - c)[k_]) / n1 * .04 * (1 - w[h, 0])).clip(-.001, .001)
            e = e * ((c - L0) / (c + 1e-9) * .5 * vert)[:, None]; X = X + np.stack([np.bincount(a, e[:, j], n_) - np.bincount(b, e[:, j], n_) for j in range(3)], 1) / 2 * w; X[:, 0] += (xt - X[:, 0]) * .5
        for volta in range(6):        # sem degrau onde o ponto mais próximo pula do tronco para a manga; e nada afunda na camisa
            G = X.reshape(-1, n1, 3)
            for f in (.5, -.51) * 14: G[1:-1] += ((G[:-2] + G[2:]) / 2 - G[1:-1]) * f * w.reshape(-1, n1, 1)[1:-1]
            for i in range(n_): c_, n, _, _ = a1.find_nearest(Vector(X[i])); Q[i], Nn[i] = c_, n
            E = Nn * np.maximum(alto * .75 - ((X - Q) * Nn).sum(1), 0)[:, None] * w; G = E.reshape(-1, n1, 3).copy()
            for _ in range(6): G[1:-1] += ((G[:-2] + G[2:]) / 2 - G[1:-1]) * .6
            X = X + G.reshape(-1, 3) * 1.6
        print('[proporção] pano: folga da camisa mm', (np.percentile(((X - Q) * Nn).sum(1)[w[:, 0] > .5], (0, 2, 50, 98)) * 1000).round(1))
        c = np.linalg.norm(X[b] - X[a], axis=1) / L0 - 1; k_ = (w[a, 0] > .3) & vert;  print('[proporção] pano: ao comprido, espaço / tecido %', (np.percentile(c[k_], (2, 25, 50, 75, 98)) * 100).round(1)); s.X = X; s.k = k; s.fino = .0032 - .0009 * suave(.024, 0, db) * cola; s.cola = cola * suave(.45, 1, V_.ravel()); s.baixo = [T[a1.find_nearest(Vector(p))[2]] for p in X]

    def t_de(s, u, q): return np.interp(q, s.sb, s.e) + u * np.interp(q, s.sb, s.d - s.e)
    def grade(s, C, u, q):
        """Valor de uma coluna da grade (bilinear) em u (0 a 1) e s."""
        G = C.reshape(s.NS + 1, s.NT + 1, -1); y = np.clip((q - s.s0) / (s.s1 - s.s0), 0, 1) * s.NS; x = np.clip(u, 0, 1) * s.NT; j, i = np.minimum(y.astype(int), s.NS - 1), np.minimum(x.astype(int), s.NT - 1); fy, fx = (y - j)[:, None], (x - i)[:, None]; return (G[j, i] * (1 - fx) + G[j, i + 1] * fx) * (1 - fy) + (G[j + 1, i] * (1 - fx) + G[j + 1, i + 1] * fx) * fy
    def em(s, U): return s.grade(s.X, (U[:, 0] - np.interp(U[:, 1], s.sb, s.e)) / np.interp(U[:, 1], s.sb, s.d - s.e), U[:, 1])

    def pesa(s, m):
        """Os pesos do pano de antes, em média larga no tecido: a grade dobra sem degrau."""
        W = m.W[s.k]; s.W = np.stack([(w := np.exp(-((s.U - a) ** 2).sum(1) / .020 ** 2) + 1e-12) @ W / w.sum() for a in s.q])
        s.W = s.W * (1 - .5 * s.cola)[:, None] + .5 * s.cola[:, None] * np.stack([m.W[t].mean(0) for t in s.baixo])        # na beira de fora, metade do que a camisa debaixo faz

    def pinta(s, px, malhas, panos):
        """Acha lugar na textura para o pano em doze pedaços (o avesso usa os mesmos) e risca o xadrez, com a bainha e a sombra das dobras."""
        H, W = px.shape[:2]; oc = np.zeros((H // 2, W // 2), bool); oc[:, W // 4 - 3:] = True
        for m, pn in zip(malhas, panos): r = varre(m.UV['UVMap'][~pn[m.F].all(1)] * (W / 2, H / 2), np.zeros((int((~pn[m.F].all(1)).sum()), 3, 1)), 1.5, W // 2, H // 2); oc[r[:, 0].astype(int), r[:, 1].astype(int)] = True
        y, x = (MAO['tx'][:, i].astype(int) // 2 for i in (0, 1)); oc[y, x] = True; f_ = None; cx = []
        for a, b in [np.linspace(s.s0, s.s1, s.PS + 1)[i:i + 2] for i in range(s.PS)]:
            for i in range(s.PT): q = np.linspace(a, b, 50); lo, hi = s.t_de(i / s.PT, q).min(), s.t_de((i + 1) / s.PT, q).max(); cx.append((lo, hi, a, b))
        for dens in np.arange(2.0, .9, -.05):
            o_ = oc.copy(); s.lugar = []
            for lo, hi, a, b in cx:
                wd, ht = int(np.ceil((hi - lo) * 1000 * dens)) + 8, int(np.ceil((b - a) * 1000 * dens)) + 8; ok = False
                for vira in (0, 1):
                    w, h = ((ht, wd) if vira else (wd, ht)); w2, h2 = (w + 1) // 2 + 1, (h + 1) // 2 + 1; I = np.pad(o_, ((1, 0), (1, 0))).cumsum(0).cumsum(1); so = I[h2:, w2:] - I[:-h2, w2:] - I[h2:, :-w2] + I[:-h2, :-w2]; v = np.argwhere(so == 0)
                    if len(v): y0, x0 = v[0]; o_[y0:y0 + h2, x0:x0 + w2] = True; s.lugar.append((x0 * 2 + 4, y0 * 2 + 4, vira, dens, lo, a, b, w, h)); ok = True; break
                if not ok: break
            if len(s.lugar) == s.PT * s.PS: break
        assert len(s.lugar) == s.PT * s.PS, 'o pano não coube'; print('[proporção] pano na textura', round(float(dens), 2), 'px/mm em', [(int(l[0]), int(l[1]), l[2]) for l in s.lugar]); k = s.k; m = malhas[0]; an = m.UV['UVMap'][panos[0][m.F].all(1)].mean(1); cor = px[np.clip((an[:, 1] * H).astype(int), 0, H - 1), np.clip((an[:, 0] * W).astype(int), 0, W - 1), :3]; lu = cor.mean(1); ok = np.ptp(cor, axis=1) < .16
        tons = [np.median(cor[ok & (lu >= np.percentile(lu, a)) & (lu <= np.percentile(lu, b))], 0) for a, b in ((3, 14), (42, 58), (86, 97))]; G = s.X.reshape(s.NS + 1, s.NT + 1, 3); g2 = np.pad(G, ((1, 1), (1, 1), (0, 0)), 'reflect', reflect_type='odd'); me = (g2[:-2, 1:-1] + g2[2:, 1:-1] + g2[1:-1, :-2] + g2[1:-1, 2:]) / 4; va = ((me - G) * s.normal(s.X)[0].reshape(G.shape)).sum(2) * 1000; al = np.linalg.norm(np.diff(G, axis=1), axis=2); tt = np.pad(np.cumsum(al, 1), ((0, 0), (1, 0))); tt = tt - tt[:, s.NT // 2, None]; ll = np.append(0, np.cumsum(np.linalg.norm(np.diff(G, axis=0), axis=2).mean(1))); tt, ll = tt.reshape(-1, 1), np.repeat(ll, s.NT + 1).reshape(-1, 1); print('[proporção] xadrez tons', np.round(tons, 3).tolist())
        for x0, y0, vira, dens, lo, a, b, w, h in s.lugar:
            yy, xx = np.mgrid[y0 - 4:y0 - 4 + h, x0 - 4:x0 - 4 + w]; p, q = (xx + .5 - x0) / dens / 1000, (yy + .5 - y0) / dens / 1000; t, l = ((q, p) if vira else (p, q)); t = (t + lo).ravel(); l = (l + a).ravel(); lq = np.clip(l, s.s0, s.s1); e, d = np.interp(lq, s.sb, s.e), np.interp(lq, s.sb, s.d); u_ = (t - e) / (d - e); v, T_, S_ = (s.grade(z.reshape(-1, 1), u_, lq)[:, 0] for z in (va, tt, ll)); bd = np.minimum(np.minimum(t - e, d - t), np.minimum(l - s.s0, s.s1 - l)) * 1000; t, l = T_, S_
            sf = .0009; faixa = lambda c: suave(-sf, sf, np.abs((c / XADREZ) % 1 - .5) * XADREZ - XADREZ / 4); fa, fb = faixa(t + XADREZ / 4), faixa(l); u = 1 - np.maximum(fa, fb); mi, es = np.abs(fa - fb), np.minimum(fa, fb); so = u + mi + es; c = (np.array(tons[2])[None] * u[:, None] + np.array(tons[1])[None] * mi[:, None] + np.array(tons[0])[None] * es[:, None]) / so[:, None]
            bainha = -.16 * np.exp(-((bd - 6) / .7) ** 2) + .03 * suave(6, 4, bd); fio = np.sin((t + l) * 2 * np.pi / .0042) * mi * .035 + np.sin(t * 2 * np.pi / .0031) * np.sin(l * 2 * np.pi / .0031) * .018; mancha = .030 * np.sin(t * 61 + 1.3 * np.sin(l * 23)) * np.sin(l * 37 + 2)
            c = c * (1 + fio + mancha + bainha - np.clip(v, 0, 1.6) * .11 + np.clip(-v, 0, 1.2) * .025)[:, None]; px[yy.ravel(), xx.ravel(), :3] = np.clip(c, 0, 1); px[yy.ravel(), xx.ravel(), 3] = 1

    def normal(s, X):
        n1 = s.NT + 1; G = X.reshape(-1, n1, 3); n = np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0)).reshape(-1, 3); n = uni(n); sg = 1 if (n[(s.NS // 6) * n1 + s.NT // 2] @ np.array((0, -1, 0))) > 0 else -1; return n * sg, sg

    def poe(s, m, pano, lod):
        """Tira o pano de antes da malha e põe a grade: direito, avesso 3 mm atrás e a beira que fecha os dois."""
        nt, ns = ((12, 66), (6, 30), (4, 12))[lod]; fica = ~pano[m.F].all(1); usa, F = np.unique(m.F[fica], return_inverse=True); F = F.reshape(-1, 3); N0, sg = s.normal(s.X); q, u = (a.ravel() for a in np.meshgrid(np.linspace(s.s0, s.s1, ns + 1), np.linspace(0, 1, nt + 1), indexing='ij')); X = s.grade(s.X, u, q); N = uni(s.grade(N0, u, q)); X = X + N * ((0, .0015, .0100)[lod] * suave(1.20, 1.34, X[:, 2]))[:, None]; W = s.grade(s.W, u, q);        # de longe a malha é grossa: a camisa não pode furar o pano
        nv = len(X); I = np.arange(nv).reshape(ns + 1, nt + 1); T, C, NN = [], [], []
        
        def lugar(i, j, c): x0, y0, vira, dens, lo, a, b, _, _ = s.lugar[j * s.PS // ns * s.PT + c * s.PT // nt]; t, l = (s.t_de(u[i], q[i]) - lo) * 1000 * dens, (q[i] - a) * 1000 * dens; return ((x0 + l) / px_[0], (y0 + t) / px_[1]) if vira else ((x0 + t) / px_[0], (y0 + l) / px_[1])
        px_ = MAO['tam'].astype(float)
        def tri(v, j, c, n=None):
            T.append(v); C.append([lugar(i % nv, j, c) for i in v]); NN.append([(N[i % nv] * (-1 if i >= nv else 1)) if n is None else n for i in v])
        for j in range(ns):
            for i in range(nt):
                a, b, c, d = I[j, i], I[j, i + 1], I[j + 1, i + 1], I[j + 1, i]; Q = ((a, b, c), (a, c, d)) if (i + j) % 2 else ((a, b, d), (b, c, d))
                for x in Q: x = x if sg > 0 else x[::-1]; tri(x, j, i); tri(tuple(y + nv for y in x[::-1]), j, i)
        V = np.concatenate([X, X - N * s.grade(s.fino.reshape(-1, 1), u, q)]); beiras = [(I[j, 0], I[j + 1, 0], j, 0) for j in range(ns)] + [(I[j + 1, nt], I[j, nt], j, nt - 1) for j in range(ns)] + [(I[0, i + 1], I[0, i], 0, i) for i in range(nt)] + [(I[ns, i], I[ns, i + 1], ns - 1, i) for i in range(nt)]
        for a, b, j, co in beiras:
            n = np.cross(V[b] - V[a], V[a + nv] - V[a]); fora = uni(V[a] - s.grade(s.X, np.array([.5]), np.array([np.clip(q[a], s.s0 + .02, s.s1 - .02)]))[0]); x = (a, b, b + nv, a + nv)
            if n @ fora > 0: tri((x[0], x[1], x[2]), j, co, uni(n)); tri((x[0], x[2], x[3]), j, co, uni(n))
            else: tri((x[0], x[2], x[1]), j, co, uni(-n)); tri((x[0], x[3], x[2]), j, co, uni(-n))
        base = len(usa); r = refaz(m, np.concatenate([F, np.array(T) + base]), np.concatenate([m.P[usa], V]), {k: np.concatenate([v[usa], V]) for k, v in m.chaves.items()}, {k: np.concatenate([v[fica], np.array(C) if k == 'UVMap' else np.tile(FORA[k], (len(T), 3, 1))]) for k, v in m.UV.items()}, np.concatenate([m.N[fica], np.array(NN)]), np.concatenate([m.W[usa], W, W]), m.nomes); print('[proporção] pano em', m.o.name, int((~fica).sum()), '->', len(T), 'triângulos'); return r


def desenrola(P, F, voltas=80):
    """Abre uma superfície no plano sem esticar (cada triângulo só gira): dá a cada ponto o lugar dele no tecido, em metros."""
    z, y = P[:, 2], P[:, 1]; th = np.arctan2(y - .03, z - 1.33); s = np.where(z < 1.33, np.where(y < .03, z - 1.0, .33 + np.pi * .1 + 1.33 - z), .33 + (th + np.pi / 2) * .1); U = np.stack([P[:, 0], s], 1); n = len(P)
    e1 = uni(P[F[:, 1]] - P[F[:, 0]]); nn = uni(np.cross(e1, P[F[:, 2]] - P[F[:, 0]])); e2 = np.cross(nn, e1); D = P[F] - P[F[:, :1]]; X = np.stack([(D * e1[:, None]).sum(2), (D * e2[:, None]).sum(2)], 2); G = np.zeros((n, n)); cot = np.zeros((len(F), 3))
    if ((U[F[:, 1]] - U[F[:, 0]])[:, 0] * (U[F[:, 2]] - U[F[:, 0]])[:, 1] - (U[F[:, 1]] - U[F[:, 0]])[:, 1] * (U[F[:, 2]] - U[F[:, 0]])[:, 0]).sum() < 0: X[..., 1] *= -1
    for c in range(3): p, q = X[:, (c + 1) % 3] - X[:, c], X[:, (c + 2) % 3] - X[:, c]; cot[:, c] = np.clip((p * q).sum(1) / (np.abs(p[:, 0] * q[:, 1] - p[:, 1] * q[:, 0]) + 1e-12), .08, 6)
    for c in range(3): i, j, w = F[:, (c + 1) % 3], F[:, (c + 2) % 3], cot[:, c]; np.add.at(G, (i, i), w); np.add.at(G, (j, j), w); np.add.at(G, (i, j), -w); np.add.at(G, (j, i), -w)
    G[0, 0] += 1; I = np.linalg.inv(G)
    for _ in range(voltas):
        M = np.zeros((len(F), 2, 2))
        for c in range(3): i, j = (c + 1) % 3, (c + 2) % 3; M += np.einsum('f,fa,fb->fab', cot[:, c], U[F[:, i]] - U[F[:, j]], X[:, i] - X[:, j])
        t = np.arctan2(M[:, 1, 0] - M[:, 0, 1], M[:, 0, 0] + M[:, 1, 1]); R = np.stack([np.stack([np.cos(t), -np.sin(t)], 1), np.stack([np.sin(t), np.cos(t)], 1)], 1); B = np.zeros((n, 2))
        for c in range(3): i, j = (c + 1) % 3, (c + 2) % 3; v = np.einsum('fab,fb->fa', R, X[:, i] - X[:, j]) * cot[:, c, None]; np.add.at(B, F[:, i], v); np.add.at(B, F[:, j], -v)
        B[0] += U[0]; U = I @ B
    return U


def varre(Q, V, folga, W, H):
    """Os pontos da textura debaixo de cada triângulo (e folga em volta): linha, coluna, valor interpolado e quanto está fora."""
    R = []
    for t, v in zip(Q, V):
        lo, hi = np.floor(t.min(0) - folga).astype(int), np.ceil(t.max(0) + folga).astype(int); xx, yy = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); a, b, c = t; d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-6: continue
        x, y = xx + .5, yy + .5; w1 = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / d; w2 = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / d; w = np.stack([1 - w1 - w2, w1, w2], -1); al = abs(d) / np.array([np.linalg.norm(c - b), np.linalg.norm(a - c), np.linalg.norm(b - a)]); f = np.maximum(-(w * al).min(-1), 0); g = (f <= folga) & (xx >= 0) & (yy >= 0) & (xx < W) & (yy < H); R.append(np.column_stack([yy[g], xx[g], f[g], w[g] @ v]))
    R = np.concatenate(R); R = R[np.argsort(R[:, 2], kind='stable')]; _, u = np.unique(R[:, 0] * W + R[:, 1], return_index=True); return R[u]


def abre(m, X, pano, corpo):
    """O lugar de cada ponto do pano no tecido aberto: t atravessado (m, cresce para o ombro), s ao comprido (da frente para as costas). E as faces de fora."""
    k = np.where(pano)[0]; f = pano[m.F].all(1); nv = np.full(m.n, -1); nv[k] = np.arange(len(k)); F = nv[m.F[f]]; P = X[k]; arv = BVHTree.FromPolygons(X.tolist(), m.F[corpo[m.F].all(1)].tolist()); C = P[F].mean(1); no = uni(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])); nc = np.array([arv.find_nearest(Vector(c))[1][:] for c in C]); fo = F[(no * nc).sum(1) > .05]
    pai = np.arange(len(k))
    while True:
        q = pai.copy(); [np.minimum.at(q, fo[:, i], pai[fo[:, j]]) for i in range(3) for j in range(3)]; q = q[q]
        if (q == pai).all(): break
        pai = q
    g = np.bincount(pai[fo[:, 0]]).argmax(); fo = fo[pai[fo[:, 0]] == g]; u, fi = np.unique(fo, return_inverse=True); fi = fi.reshape(-1, 3); U0 = desenrola(P[u], fi); L3, L2 = (np.linalg.norm(X[fi] - np.roll(X[fi], -1, 1), axis=2) for X in (P[u], U0)); print('[proporção] pano aberto', len(u), 'pontos; estica %', (np.percentile(L2 / L3 - 1, (2, 25, 50, 75, 98)) * 100).round(1))
    # a faixa corre com o comprimento do pano
    q = U0 - U0.mean(0); v = np.linalg.svd(q, full_matrices=False)[2][0]; v = v * np.sign(q[P[u][:, 1] > .08].mean(0) @ v); q = np.stack([q @ np.array((v[1], -v[0])), q @ v], 1); ca = np.linspace(q[:, 1].min() + .02, q[:, 1].max() - .02, 30); me = [np.percentile(q[np.abs(q[:, 1] - a) < .02, 0], (3, 97)).mean() for a in ca]; g = np.polyfit(ca, me, 4)
    ca = np.linspace(q[:, 1].min() - .03, q[:, 1].max() + .03, 400); li = np.stack([np.polyval(g, np.clip(ca, q[:, 1].min() + .02, q[:, 1].max() - .02)), ca], 1); co = np.append(0, np.cumsum(np.linalg.norm(np.diff(li, axis=0), axis=1))); T = uni(np.gradient(li, axis=0)); i = ((q[:, None] - li[None]) ** 2).sum(2).argmin(1); d = q - li[i]; U0 = np.stack([d[:, 0] * T[i, 1] - d[:, 1] * T[i, 0], co[i] + (d * T[i]).sum(1)], 1)
    arv = BVHTree.FromPolygons(P[u].tolist(), fi.tolist()); U = np.zeros((len(k), 2)); U[u] = U0
    for i in np.setdiff1d(np.arange(len(k)), u): q, _, t, _ = arv.find_nearest(Vector(P[i])); U[i] = bari(P[u][fi[t]], np.array(q)) @ U0[fi[t]]
    U[:, 0] *= np.sign(np.corrcoef(U[:, 0], P[:, 0])[0, 1]); return U, F, fo


XADREZ = .0350                                            # uma faixa clara e uma escura, m


def curva_do_cotovelo(s):
    """A linha do meio da manga, do meio do braço ao punho arregaçado, com o cotovelo em curva."""
    t = np.linspace(-.15, .10, 126); e = np.where(t[:, None] < 0, s.e + s.d1 * t[:, None], s.e + s.d2 * t[:, None])
    for _ in range(140): e[1:-1] = (e[:-2] + 2 * e[1:-1] + e[2:]) / 4
    return t, e
def na_curva(P, s):
    t, e = curva_do_cotovelo(s); d = ((P[:, None] - e[None]) ** 2).sum(2); k = d.argmin(1); T = uni(np.gradient(e, axis=0)); a = np.zeros(len(P)); k2 = np.clip(k, 1, len(t) - 2); a = np.clip(((P - e[k2]) * T[k2]).sum(1), -.004, .004); sv = t[k2] + a; q = e[k2] + T[k2] * a[:, None]; v = P - q; v = v - T[k2] * (v * T[k2]).sum(1)[:, None]; E = uni(np.cross(T[k2], (0, 1, 0))); G = np.cross(T[k2], E); return sv, q + 0 * v, (v * E).sum(1), (v * G).sum(1), E, G


def cotovelo(P, m, L, onde):
    """A manga em volta do cotovelo é um tubo mole: em cada altura e em cada lado o raio é a média da vizinhança. Sem bico atrás nem dente na dobra."""
    P = P.copy()
    for s in L:
        i = np.where(onde & (P[:, 0] * s.sg > .16) & (np.linalg.norm(P - s.e, axis=1) < .15))[0]; sv, q, x, y, E, G = na_curva(P[i], s); r = np.hypot(x, y); g = np.arctan2(y, x); de = (sv > -.135) & (sv < .019) & (r > .028) & (r < .075); w = suave(-.118, -.080, sv) * suave(.026, .012, sv) * (r > .024) * (r < .080)
        meio = np.array([np.average(np.column_stack([x[de], y[de]]), axis=0, weights=np.exp(-((sv[de] - a) / .030) ** 2)) for a in np.linspace(-.13, .03, 40)]); cx, cy = (np.interp(sv, np.linspace(-.13, .03, 40), meio[:, j]) for j in (0, 1)); x, y = x - cx, y - cy; r = np.hypot(x, y); g = np.arctan2(y, x)
        R = np.array([np.average(r[de], weights=np.exp(-((sv[de] - a) / .024) ** 2 - ((np.angle(np.exp(1j * (g[de] - b)))) / .55) ** 2) + 1e-12) for a, b in zip(sv, g)]); M = np.array([np.average(r[de], weights=np.exp(-((sv[de] - a) / .024) ** 2) + 1e-12) for a in sv]); R = M + (R - M) * .75; f = 1 + (R / np.maximum(r, 1e-6) - 1) * w
        P[i] = P[i] + E * (x * (f - 1))[:, None] + G * (y * (f - 1))[:, None]; print('[proporção] cotovelo', s.ing, 'raio mm', (np.percentile(R[w > .5], (2, 50, 98)) * 1000).round(1), 'mexeu mm', (np.abs(r * (f - 1))).max().round(4) * 1000)
    return P


def axila(P, L, onde):
    """O fundo da cava e o flanco logo abaixo: ali a malha antiga tinha uma prega dura, na forma e nos pesos."""
    return sum(suave(.100, .050, np.linalg.norm(P - (s.j + np.array((-s.sg * .004, .004, -.128))), axis=1)) for s in L) * onde


def sem_quina(P, m, onde):
    """Na cava e no flanco nenhuma aresta dobra em quina: é nelas que o traço aparece solto no meio da camisa."""
    k = onde[m.F].all(1) & (np.abs(P[m.F][:, :, 0].mean(1)) > .09) & (np.abs(P[m.F][:, :, 0].mean(1)) < .235) & (P[m.F][:, :, 2].mean(1) > 1.10) & (P[m.F][:, :, 2].mean(1) < 1.345); F = m.F[k]; e = np.sort(np.concatenate([F[:, :2], F[:, 1:], F[:, ::2]]), 1); f = np.tile(np.arange(len(F)), 3); o = np.lexsort((e[:, 1], e[:, 0])); e, f = e[o], f[o]; i = np.where((e[1:] == e[:-1]).all(1))[0]; ar = m.A[(onde[m.A]).all(1)]
    tudo = np.zeros(m.n)
    for volta in range(5):
        n = uni(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])); g = np.degrees(np.arccos(np.clip((n[f[i]] * n[f[i + 1]]).sum(1), -1, 1))); q = e[i][g > 24]
        if volta in (0, 4): print('[proporção] cava e flanco: arestas acima de 24 graus', len(q), 'pior', g.max().round())
        if volta == 4 or not len(q): break
        w = np.zeros(m.n); w[q.ravel()] = 1
        for _ in range(3): np.maximum.at(w, ar[:, 0], w[ar[:, 1]] * .75); np.maximum.at(w, ar[:, 1], w[ar[:, 0]] * .75)
        P = m.alisa(P, w * onde, 6, .5); tudo = np.maximum(tudo, w * onde)
    for _ in range(4): np.maximum.at(tudo, ar[:, 0], tudo[ar[:, 1]] * .85); np.maximum.at(tudo, ar[:, 1], tudo[ar[:, 0]] * .85)
    return P, m.alisa(tudo[:, None], onde * 1., 4)[:, 0]


def pesa_cotovelo(m, P, L, onde):
    """Do braço ao antebraço em curva larga: braço, meia-junta, antebraço. Começa 65 mm acima do cotovelo e acaba onde começa o punho arregaçado."""
    for s in L:
        i = np.where(onde & (P[:, 0] * s.sg > .16) & (np.linalg.norm(P - s.e, axis=1) < .12))[0]
        if not len(i): continue
        sv, _, x, y, _, _ = na_curva(P[i], s); c = lambda n: m.nomes.index(n % s.l); br = [c('zx_ombro_%s'), c('zx_braco0_%s'), c('zx_braco1_%s'), c('zx_braco2_%s')]; an = [c('zx_ante0_%s'), c('zx_ante1_%s'), c('zx_ante2_%s')]; co = c('zx_cotovelo_%s'); todos = br + an + [co]
        k = (sv > -.10) & (sv < .10) & (np.hypot(x, y) < .085) & (m.W[i][:, todos].sum(1) > .6); i, sv = i[k], sv[k]; v = suave(-.066, .024, sv); t = m.W[i][:, todos].sum(1); B = m.W[np.ix_(i, br)]; b2 = B.sum(1); B = np.where(b2[:, None] > .05, B / np.maximum(b2, 1e-9)[:, None], (0, 0, 0, 1.)); A_ = m.W[np.ix_(i, an)]; a2 = A_.sum(1); A_ = np.where(a2[:, None] > .05, A_ / np.maximum(a2, 1e-9)[:, None], (1., 0, 0)); m.W[np.ix_(i, br)] = B * (t * np.clip(1 - 2 * v, 0, 1))[:, None]; m.W[np.ix_(i, an)] = A_ * (t * np.clip(2 * v - 1, 0, 1))[:, None]; m.W[i, co] = t * (1 - np.abs(2 * v - 1))


def vao_do_polegar(Q, F, w, J, lod):
    """No vão entre o polegar e o indicador o peso passa aos poucos: com o salto numa aresta só, a pele virava do avesso com a mão no cabo."""
    a = np.unique(np.sort(np.concatenate([F[:, :2], F[:, 1:], F[:, ::2]]), 1), axis=0); a, b = a.T; g = np.maximum(np.bincount(a, minlength=len(Q)) + np.bincount(b, minlength=len(Q)), 1)[:, None]; m = J[4, 0] * .35 + J[4, 1] * .65; d = np.linalg.norm(Q - m, axis=1); k = suave(.050, .026, d) * (1 - suave(.2, .7, w[:, [c for c in range(15) if c not in (12, 13)]].sum(1))); w = np.column_stack([w[:, :15], 1 - w[:, :15].sum(1)])
    for _ in range((24, 8, 3)[lod]): w = w + (np.stack([np.bincount(a, w[b, j], len(Q)) + np.bincount(b, w[a, j], len(Q)) for j in range(16)], 1) / g - w) * (.6 * k)[:, None]
    return w[:, :15]


def poe_maos(m, L, FI, lod, BO):
    """Junta o antebraço e a mão novos aos dois lados, com os pesos do punho em curva larga. Devolve a malha e os ossos dos dedos."""
    Q0, F0, w0, n0, U0 = (MAO[k + str(lod)] for k in 'PFWNU'); J = MAO['J']; esc = float(MAO['esc']); P, F, N, W = [m.P], [m.F], [m.N], [m.W]; UV = {k: [v] for k, v in m.UV.items()}; nomes = list(m.nomes); base = m.n; dedos = {}; novos = 0; w0 = vao_do_polegar(Q0, F0, w0, J, lod)
    def c(n): return nomes.index(n)
    for s, bo in zip(L, BO):
        ficha = next(x for x in FI['maos'] if x['lado'] == s.l); f_, pa = do_unity(ficha['frente']), do_unity(ficha['palma']); X = s.d2; Nn = uni(pa - X * (pa @ X)); cr = lambda a, b: np.cross(a, b) if s.l == 'E' else np.cross(b, a); A = np.stack([X, cr(Nn, X), Nn], 1)
        fk = uni(J[:4, 3].mean(0)); nk = uni(np.array((0, 0, 1.)) - fk * fk[2]); K = np.stack([fk, np.cross(nk, fk), nk], 1); fj = uni(f_); nj = uni(pa - fj * (pa @ fj)); B = np.stack([fj, cr(nj, fj), nj], 1) @ K.T
        def leva(q): q = np.asarray(q, float); g = suave(-.035, .030, q[..., 0])[..., None]; a = q * esc; a[..., 1:] *= (1 - .15 * suave(-.095, -.165, q[..., 0]))[..., None]; a[..., 0] = np.where(q[..., 0] < 0, q[..., 0] * ANTE / float(MAO['L']), a[..., 0]); return s.p + (a @ A.T) * (1 - g) + (a @ B.T) * g
        V = leva(Q0); g = suave(-.035, .030, Q0[:, 0])[:, None]; nn = uni((n0 @ A.T) * (1 - g) + (n0 @ B.T) * g); T = F0 if s.l == 'E' else F0[:, ::-1]; ordem = [0, 1, 2] if s.l == 'E' else [2, 1, 0]
        x = Q0[:, 0] * esc; v = suave(-.042, .036, x); t = 1 + Q0[:, 0] / float(MAO['L']); w = np.zeros((len(V), len(nomes))); ante, punho, mao = np.clip(1 - 2 * v, 0, 1), 1 - np.abs(2 * v - 1), np.clip(2 * v - 1, 0, 1); a2 = suave(.64, 1.0, t); a1 = suave(.32, .74, t) * (1 - a2)
        for n, q in (('zx_ante0_', 1 - a1 - a2), ('zx_ante1_', a1), ('zx_ante2_', a2)): w[:, c(n + s.l)] = ante * q
        w[:, c('zx_punho_' + s.l)] = punho; so = w0[:, :15].sum(1); w[:, c(s.ing + 'Hand')] = mao * (1 - so)
        for d in range(5):
            for i in range(3): w[:, c('zx_%s%d_%s' % ('polegar' if d == 4 else 'dedo%d' % d, i, s.l))] = mao * w0[:, d * 3 + i]
        V, w, mexe = bo.cabe(V, w, lod, *A.T); nv = np.zeros_like(V); f3 = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); [np.add.at(nv, T[:, i], f3) for i in range(3)]; nn = uni(nn * (1 - mexe) + uni(nv) * mexe)
        P.append(V); F.append(T + base); base += len(V); W.append(w); N.append(nn[T]); novos += len(T)
        for k in UV: UV[k].append(U0[:, ordem] if k == 'UVMap' else np.tile(FORA[k], (len(T), 3, 1)))
        for d in range(5):
            q = leva(J[d]); [dedos.__setitem__('zx_%s%d_%s' % ('polegar' if d == 4 else 'dedo%d' % d, i, s.l), (q[i], q[i + 1])) for i in range(3)]
        dedos['pontos_' + s.l] = np.array([leva(J[d]) for d in range(5)])
    X = np.concatenate(P); n = m.n; r = refaz(m, np.concatenate(F), X, {k: np.concatenate([v, X[n:]]) for k, v in m.chaves.items()}, {k: np.concatenate(v) for k, v in UV.items()}, np.concatenate(N), np.concatenate(W), nomes); print('[proporção] mãos em', m.o.name, novos, 'triângulos'); return r, dedos


FORA = dict(rosto=(0., 43.), boca=(0., 1.))        # longe do rosto: o shader não procura olho nem boca ali


def pinta_maos(px, tom):
    """Pele do antebraço e da mão no tom dos braços: nós e dobras escuros, tendões no dorso, palma e unhas claras."""
    tx = MAO['tx']; y, x = tx[:, 0].astype(int), tx[:, 1].astype(int); q = tx[:, 2:5].astype(float); r = MAO['razao'].astype(float); pa = MAO['palma'].astype(float); ded = MAO['ded'].astype(float); J = MAO['J']; lum = r.mean(1); H, W = px.shape[:2]; assert tuple(MAO['tam']) == (W, H), 'textura de outro tamanho'
    unha = suave(1.05, 1.12, lum) * (ded[:, [2, 5, 8, 11, 14]].max(1) > .5) * suave(.35, -.05, pa); f = np.clip(np.minimum(r, 1), 0, 1) ** 1.6; c = tom * f; dorso = suave(.15, -.35, pa) * suave(-.01, .02, q[:, 0])
    for d in range(4):
        a, b = np.array((.006, J[d, 0, 1] * .30)), J[d, 0, :2]; u = b - a; k = np.linalg.norm(u); u = u / k; t = ((q[:, :2] - a) @ u) / k; e = (q[:, :2] - a) @ np.array((-u[1], u[0])) * 1000; w = dorso * suave(.12, .4, t) * suave(1.02, .86, t); c = c * (1 + (.055 * np.exp(-(e / 2.4) ** 2) - .075 * np.exp(-((np.abs(e) - 5.5) / 3.0) ** 2)) * w * (1, .75, .9, .7)[d])[:, None]
        for i in (0, 1, 2): g = np.exp(-(np.linalg.norm(q[:, :2] - J[d, i, :2], axis=1) / (.0085 if i == 0 else .0060)) ** 2) * suave(.1, -.3, pa) * (1 if i == 0 else ded[:, d * 3 + i - 1] + ded[:, d * 3 + i]); c = c * (1 - .20 * g[:, None])
    clara = suave(.0, .75, pa) * suave(-.012, .022, q[:, 0]); c = c * (1 + clara[:, None] * np.array((.36, .42, .46))); c = c + (np.array((.50, .335, .275)) * np.clip(lum, 1, 1.25)[:, None] - c) * (unha * .85)[:, None]
    px[y, x, :3] = np.clip(c, 0, 1); px[y, x, 3] = 1; print('[proporção] mãos pintadas', len(y), 'texels, unhas', int((unha > .5).sum()), 'tom', np.round(tom, 3))


def ossos(ro, L, novos={}):
    """Muda as juntas sem mudar o giro de repouso de nenhum dos 22 ossos."""
    bpy.ops.object.select_all(action='DESELECT'); ro.select_set(True); bpy.context.view_layer.objects.active = ro; bpy.ops.object.mode_set(mode='EDIT'); eb = ro.data.edit_bones; R = {e.name: (np.array(e.head), np.array(e.tail), e.roll) for e in eb}
    for e in eb: e.use_connect = False
    def poe(n, a, b=None): h, t, r = R[n]; a = np.array(a, float); eb[n].head = a; eb[n].tail = a + (t - h) if b is None else b; eb[n].roll = r
    baixa = np.array((0, 0, -DESCE)); h, t, _ = R['neck']; h2 = np.array(R['Head'][0]) + baixa; dn = uni(t - h); a = h2 - dn * (np.linalg.norm(t - h) - .016); poe('neck', a, h2)
    for n in R:
        if n in ('Head', 'zx_chapeu') or n.startswith('zx_brinco'): poe(n, R[n][0] + baixa)
    for s in L:
        i, l = s.ing, s.l; h, t, _ = R[i + 'Shoulder']; d = uni(t - h); c = np.linalg.norm(t - h) + (abs(s.j[0]) - abs(s.j0[0])) * .6; poe(i + 'Shoulder', s.j - d * c, s.j); poe(i + 'Arm', s.j, s.e); poe(i + 'ForeArm', s.e, s.p); poe(i + 'Hand', s.p); poe('zx_ombro_' + l, s.j); poe('zx_cotovelo_' + l, s.e); poe('zx_punho_' + l, s.p)
        for k, q in enumerate((.10, .48, .86)): poe('zx_braco%d_%s' % (k, l), s.j + (s.e - s.j) * q)
        for k, q in enumerate((.12, .50, .88)): poe('zx_ante%d_%s' % (k, l), s.e + (s.p - s.e) * q)
    for n, v in novos.items():
        if n in eb: eb[n].head, eb[n].tail = v
    bpy.ops.object.mode_set(mode='OBJECT')
