"""Contas de malha do corpo noturno do Jorge: enxuga triângulos sem mexer em pontos marcados, pesos de quatro ossos, pintura por texel. Usado por jorge_noite.py."""
import heapq
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from jorge_corpo import suave, uni, vizinhos, alisa


def enxuga(P, F, UV, alvo, preso, D=None, custo=None, move=False, nos=False, poses=()):
    """Junta cada ponto a um vizinho (nunca cria ponto novo): UV = lista de (nf, 3, k) por canto; preso = pontos que ficam; D = deslocamentos (n, k) que também não podem mudar. Devolve as faces e as UV que restam. move=True: o ponto que fica vai para o melhor lugar, em P.
    nos=True: os pontos das costuras de UV e das beiradas também se juntam, mas só ao longo delas, e cada lado fica com a UV dele: a linha pintada na costura continua inteira nas versões de longe.
    poses: a mesma malha em outras posições (sentado, curvado): o que é liso em pé mas dobra nelas também guarda triângulos (só com move=False)."""
    n = len(P); F = F.copy(); UV = [u.copy() for u in UV]; viva = np.ones(len(F), bool); de = [set() for _ in range(n)]
    for i, f in enumerate(F.tolist()):
        for v in f: de[v].add(i)
    chave = np.round(np.concatenate([u.reshape(len(F) * 3, -1) for u in UV], 1), 5); vi = F.ravel(); o = np.argsort(vi, kind='stable'); costura = np.zeros(n, bool); a, b = o[:-1], o[1:]; dif = (vi[a] == vi[b]) & (np.abs(chave[a] - chave[b]).max(1) > 2e-5); costura[vi[a[dif]]] = True
    E = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); u, inv, c = np.unique(E, axis=0, return_inverse=True, return_counts=True); inv = inv.ravel(); trava = preso | costura; trava[u[c != 2].ravel()] = True
    X = P[F]; nf = np.cross(X[:, 1] - X[:, 0], X[:, 2] - X[:, 0]); ar = np.linalg.norm(nf, axis=1); nf /= ar[:, None] + 1e-15; q = np.c_[nf, -(nf * X[:, 0]).sum(1)]; Qf = q[:, :, None] * q[:, None, :] * (ar[:, None, None] + 1e-9); Q = np.zeros((n, 4, 4)); [np.add.at(Q, F[:, i], Qf) for i in range(3)]; ct = np.ones(n) if custo is None else custo; linha = {}; QP = []
    for V in poses: Y = V[F]; g = np.cross(Y[:, 1] - Y[:, 0], Y[:, 2] - Y[:, 0]); a2 = np.linalg.norm(g, axis=1); g /= a2[:, None] + 1e-15; q = np.c_[g, -(g * Y[:, 0]).sum(1)]; Qf = q[:, :, None] * q[:, None, :] * (a2[:, None, None] + 1e-9); K_ = np.zeros((n, 4, 4)); [np.add.at(K_, F[:, i], Qf) for i in range(3)]; QP.append(K_)
    if nos:
        nF = len(F); Kc = chave.reshape(nF, 3, -1); lado = [[] for _ in range(len(u))]
        for i, e in enumerate(inv.tolist()): lado[e].append(i)
        for e, l in enumerate(lado):
            v, w = u[e].tolist()
            if len(l) > 2: linha.setdefault(v, set()).update((-1, -2, -3)); linha.setdefault(w, set()).update((-1, -2, -3)); continue
            if len(l) == 2:
                f, g = l[0] % nF, l[1] % nF; fl, gl = F[f].tolist(), F[g].tolist()
                if max(np.abs(Kc[f, fl.index(x)] - Kc[g, gl.index(x)]).max() for x in (v, w)) < 2e-5: continue
            linha.setdefault(v, set()).add(w); linha.setdefault(w, set()).add(v)
            for i in l:        # a linha não pode sair do lugar: planos em pé sobre ela
                f = i % nF; d = P[w] - P[v]; m = np.cross(d, nf[f]); lm = np.linalg.norm(m)
                if lm > 1e-12: m /= lm; h = np.append(m, -m @ P[v]); K = np.outer(h, h) * (d @ d) * 2; Q[v] += K; Q[w] += K
    quieto = trava.copy()
    def anda(v): return not trava[v] or nos and not preso[v] and v in linha and len(linha[v]) == 2 and min(linha[v]) >= 0
    def preco(v, w):
        h = np.append(P[w] if not move or quieto[w] or quieto[v] else (P[v] + P[w]) / 2, 1); e = float(h @ (Q[v] + Q[w]) @ h) + 1e-7 * float(((P[v] - P[w]) ** 2).sum())
        if D is not None: e += float(((D[v] - D[w]) ** 2).sum()) * 4e-5
        for V, K_ in zip(poses, QP): h = np.append(V[w], 1); e += float(h @ (K_[v] + K_[w]) @ h)
        return e * ct[v]
    H = []; ver = np.zeros(n, int)
    def poe(v):
        if not de[v] or not anda(v): return
        viz = {w for f in de[v] for w in F[f].tolist()} - {v} if not trava[v] else linha[v]
        for w in viz: heapq.heappush(H, (preco(v, w), v, w, ver[v]))
    for v in range(n): poe(v)
    total = len(F)
    while H and total > alvo:
        e, v, w, k = heapq.heappop(H)
        if k != ver[v] or not de[v] or not de[w]: continue
        com = tuple(de[v] & de[w]); sol = trava[v]
        if sol and (not anda(v) or w not in linha[v]): continue
        if len(com) != 2 and not (sol and len(com) == 1): continue
        vv = {x for f in de[v] for x in F[f].tolist()}; vw = {x for f in de[w] for x in F[f].tolist()}
        if len((vv & vw) - {v, w}) != len(com): continue
        jw = [F[c].tolist().index(w) for c in com]; jv = [F[c].tolist().index(v) for c in com]; dono = {}; resto = de[v] - set(com); ruim = False
        if not sol:
            if any(np.abs(U[com[0], jw[0]] - U[com[1], jw[1]]).max() > 2e-5 for U in UV): continue
        else:
            x = next(iter(linha[v] - {w}))
            if w in linha.get(x, ()): continue
            for f in resto:
                j = F[f].tolist().index(v); q = [i for i in range(len(com)) if all(np.abs(U[f, j] - U[com[i], jv[i]]).max() < 2e-5 for U in UV)]
                if not q: ruim = True; break
                dono[f] = q[0]
            if ruim: continue
        novo = P[w]
        if move and not quieto[w] and not sol:
            A = Q[v] + Q[w]; m = (P[v] + P[w]) / 2; g_ = 2e-3 * np.trace(A[:3, :3]); novo = np.linalg.solve(A[:3, :3] + np.eye(3) * g_, m * g_ - A[:3, 3])
            if ((novo - m) ** 2).sum() > ((P[v] - P[w]) ** 2).sum(): novo = m
        for f in (resto | (de[w] - set(com)) if move else resto):
            t = F[f].tolist(); X = P[t]; n0 = np.cross(X[1] - X[0], X[2] - X[0]); X = np.array([novo if x == v or x == w else P[x] for x in t]); n1 = np.cross(X[1] - X[0], X[2] - X[0]); m = np.linalg.norm(n1)
            if n0 @ n1 < .55 * np.linalg.norm(n0) * m or m < 1e-10: ruim = True; break
            for V in poses:
                Y = V[t]; g0 = np.cross(Y[1] - Y[0], Y[2] - Y[0]); Y = V[[w if x == v else x for x in t]]; g1 = np.cross(Y[1] - Y[0], Y[2] - Y[0])
                if g0 @ g1 < .3 * np.linalg.norm(g0) * np.linalg.norm(g1): ruim = True; break
            if ruim: break
            if nos and f in resto and UV[0].shape[2] == 2:        # nem virar do avesso na textura
                j = t.index(v); c = dono.get(f, 0); u0 = UV[0][f]; u1 = u0.copy(); u1[j] = UV[0][com[c], jw[c]]; z = lambda q: (q[1, 0] - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (q[1, 1] - q[0, 1])
                if z(u0) * z(u1) < 0: ruim = True; break
        if ruim: continue
        if move: P[w] = novo
        troca = [[U[com[i], jw[i]].copy() for i in range(len(com))] for U in UV]
        for f in resto:
            j = F[f].tolist().index(v); F[f, j] = w
            for U, r in zip(UV, troca): U[f, j] = r[dono.get(f, 0)]
            de[w].add(f)
        for f in com:
            viva[f] = False
            for x in F[f].tolist(): de[x].discard(f)
        if sol: x = next(iter(linha[v] - {w})); linha[w].discard(v); linha[w].add(x); linha[x].discard(v); linha[x].add(w)
        de[v] = set(); Q[w] += Q[v]; total -= len(com)
        for K_ in QP: K_[w] += K_[v]
        for x in {x for f in de[w] for x in F[f].tolist()}: ver[x] += 1; poe(x)
    return F[viva], [U[viva] for U in UV], viva


def compacta(F, *extras): u, inv = np.unique(F, return_inverse=True); return (inv.reshape(-1, 3), u) + tuple(e[u] for e in extras)


def racha(P, F, s, extras=()):
    """Corta a malha ao longo de s = 0 sem jogar fora nenhum lado: a linha passa a existir como aresta. Devolve P, F, extras."""
    import jorge_panos as R
    r = [R.corta(P, F, q, extras) for q in (s, -s)]; k = len(r[0][0]); X = [np.concatenate([np.asarray(a, float).reshape(len(a), -1), np.asarray(b, float).reshape(len(b), -1)]) for a, b in zip((r[0][0], *r[0][2]), (r[1][0], *r[1][2]))]; F_ = np.concatenate([r[0][1], r[1][1] + k])
    _, i, inv = np.unique(np.round(X[0], 7), axis=0, return_index=True, return_inverse=True); F_ = inv.ravel()[F_]; F_, _, *X = compacta(F_, *[x[i] for x in X]); return X[0], F_, [x if np.ndim(e) > 1 else x[:, 0] for x, e in zip(X[1:], extras)]


def quatro(W):
    """Quatro ossos por ponto: tira de todos o peso do quinto. Cortar os menores de repente deixaria um degrau onde a escolha muda de um ponto para o vizinho."""
    W = np.clip(W, 0, None); W = W / W.sum(1, keepdims=True); W = np.clip(W - np.sort(W, 1)[:, -5][:, None], 0, None); W /= W.sum(1, keepdims=True); W[W < .002] = 0; return W / W.sum(1, keepdims=True)


class Sup:
    """Uma superfície para consultar: o ponto mais perto e o que se guardou em cada vértice."""
    def __init__(s, P, F, **dados): s.P, s.F, s.d = np.asarray(P, float), np.asarray(F), dados; s.arv = BVHTree.FromPolygons(s.P.tolist(), s.F.tolist())
    def acha(s, Q):
        I = np.zeros(len(Q), int); R = np.zeros((len(Q), 3))
        for i, q in enumerate(np.asarray(Q).tolist()): h = s.arv.find_nearest(Vector(q)); R[i] = h[0]; I[i] = h[2]
        X = s.P[s.F[I]]; e1, e2, r = X[:, 1] - X[:, 0], X[:, 2] - X[:, 0], R - X[:, 0]; a, b, c, d, e = (e1 * e1).sum(1), (e1 * e2).sum(1), (e2 * e2).sum(1), (r * e1).sum(1), (r * e2).sum(1); m = np.maximum(a * c - b * b, 1e-18); v = (c * d - b * e) / m; w = (a * e - b * d) / m; B = np.clip(np.stack([1 - v - w, v, w], 1), 0, 1); return I, B / B.sum(1, keepdims=True), R
    def pega(s, nome, I, B): x = s.d[nome][s.F[I]]; return (x * B.reshape(B.shape + (1,) * (x.ndim - 2))).sum(1)


def cavidade(P, F, N, voltas):
    """Quanto cada ponto está no fundo (+) ou na crista (-) de uma dobra, em metros."""
    E = vizinhos(F, len(P)); return ((alisa(P, E, len(P), voltas) - P) * N).sum(1)


def sombra(Q, N, arv, raios=40, longe=.12, semente=1):
    """Quanto do céu cada ponto vê (1 = tudo), com peso de cima."""
    r = np.random.RandomState(semente); d = uni(r.normal(size=(raios, 3))); s = np.zeros(len(Q))
    for i, (q, n) in enumerate(zip(np.asarray(Q), N)):
        k = d * np.sign(d @ n)[:, None]; w = k @ n; o = Vector(q + n * .003); t = 0.
        for x, y in zip(k.tolist(), w.tolist()):
            h = arv.ray_cast(o, Vector(x), longe); t += y * (1. if h[0] is None else (h[3] / longe) ** .8)
        s[i] = t / w.sum()
    return s


def texels(uv, W, H, folga=1.2):
    """Todo texel coberto por cada triângulo: (linha, coluna, face, pesos)."""
    L = []; U = uv * (W, H) - .5
    for t in range(len(U)):
        a, b, c = U[t]; lo = np.floor(U[t].min(0) - folga).astype(int); hi = np.ceil(U[t].max(0) + folga).astype(int); X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9: continue
        w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; w0 = 1 - w1 - w2; B = np.stack([w0, w1, w2], -1); lado = np.array([np.linalg.norm(U[t][(i + 1) % 3] - U[t][(i + 2) % 3]) for i in range(3)]); fora = (-B * abs(d) / np.maximum(lado, 1e-6)).max(-1); k = (fora < folga) & (X >= 0) & (X < W) & (Y >= 0) & (Y < H)
        if k.any(): L.append(np.c_[Y[k], X[k], np.full(k.sum(), t), np.maximum(fora[k], 0), B[k]])
    A = np.concatenate(L); A = A[np.argsort(-A[:, 3], kind='stable')]; return A[:, 0].astype(int), A[:, 1].astype(int), A[:, 2].astype(int), A[:, 4:]        # os de dentro por último: ganham dos da folga


def espalha(img, feito, voltas=14):
    """Continua a pintura para fora das ilhas, para o mipmap não trazer cor estranha."""
    img = img.copy(); feito = feito.copy()
    for _ in range(voltas):
        S = np.zeros_like(img); C = np.zeros(feito.shape)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)): f = np.roll(feito, (dy, dx), (0, 1)); S += np.roll(img, (dy, dx), (0, 1)) * f[..., None]; C += f
        k = ~feito & (C > 0); img[k] = S[k] / C[k][:, None]; feito |= k
    return img, feito


def ruido(P, escala, semente=0, oitavas=2):
    """Ruído de valor em 3D, de -1 a 1."""
    t = 0; am = 1; tot = 0
    for o in range(oitavas):
        X = P * escala * 2 ** o + 17.3 * (semente + o); i = np.floor(X).astype(np.int64); f = X - i; f = f * f * (3 - 2 * f); s = 0
        for d in range(8):
            e = np.array([d & 1, d >> 1 & 1, d >> 2 & 1]); h = (((i + e) * (73856093, 19349663, 83492791)).sum(1) ^ (semente * 7919 + 13)) & 0xffffffff; h = (h ^ (h >> 13)) * 1274126177 & 0xffffffff; h = ((h ^ (h >> 16)) & 0xffff) / 32767.5 - 1; s = s + h * np.prod(np.where(e, f, 1 - f), 1)
        t = t + s * am; tot += am; am *= .5
    return t / tot


def laco(F):
    """As beiradas da malha, cada uma como uma volta de vértices em ordem."""
    H = {(a, b) for f in F.tolist() for a, b in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0]))}; prox = {}
    for a, b in H:
        if (b, a) not in H: prox[a] = b
    L = []; vis = set()
    for s in prox:
        if s in vis: continue
        c = [s]; vis.add(s); x = prox[s]
        while x != s and x not in vis and x in prox: c.append(x); vis.add(x); x = prox[x]
        L.append(np.array(c))
    return sorted(L, key=len, reverse=True)
