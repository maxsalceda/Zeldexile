"""Luvas e botas do Kaya: o que as duas usam (roda dentro do Blender, sobre as ferramentas do kaya_couro.py).

Modela-se só o lado esquerdo; espelha() faz o direito, que divide com ele a textura. Cada conjunto de armadura tem um par de luvas
e um de botas em Builds/kaya/extremos/<conjunto>_<luvas|botas>.npz, no formato do grava() do kaya_couro.py.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_couro import *  # noqa: E402,F403

SAI = os.path.join(OUT, 'extremos')
CONJUNTOS = ('vaqueiro', 'basico', 'frio')


def nucleo(W, base, nomes):
    return W[:, [base.io[n] for n in nomes]].sum(1)


def pedaco(roupa, quem):
    """As faces de uma malha cujos três pontos estão em 'quem', renumeradas: X, F, UV, ids."""
    f = quem[roupa.F].all(1); F = roupa.F[f]; usa = np.zeros(len(roupa.X), bool); usa[F] = True
    m = np.cumsum(usa) - 1; ids = np.nonzero(usa)[0]
    return roupa.X[ids], m[F], roupa.UV[f], ids


def tubo(nome, R, centros, eixo_x, eixo_y, W, tinta, dentro=False):
    """Um cano: R (anéis, voltas) em volta de 'centros' (anéis,3), com os eixos dados. W: um peso por anel ou por ponto.
    UV em metros: a volta média e o comprimento. campo: 't' (comprimento desde o último anel) e 'g' (graus)."""
    n, k = R.shape; a = np.linspace(0, 2 * math.pi, k, endpoint=False); d = np.cos(a)[:, None] * eixo_x + np.sin(a)[:, None] * eixo_y
    X = (centros[:, None] + R[:, :, None] * d[None]).reshape(-1, 3); desce = np.r_[0, np.cumsum(np.linalg.norm(np.diff(X.reshape(n, k, 3), axis=0), axis=2).mean(1))]; volta = 2 * math.pi * R.mean()
    F, UV = [], []
    for i in range(n - 1):
        for j in range(k):
            m = (j + 1) % k; A, B, C, D = i * k + j, i * k + m, (i + 1) * k + m, (i + 1) * k + j; u0, u1 = j / k * volta, (j + 1) / k * volta; v0, v1 = desce[i], desce[i + 1]
            if (i + j) % 2: F += [(A, B, C), (A, C, D)]; UV += [((u0, v0), (u1, v0), (u1, v1)), ((u0, v0), (u1, v1), (u0, v1))]
            else: F += [(A, B, D), (B, C, D)]; UV += [((u0, v0), (u1, v0), (u0, v1)), ((u1, v0), (u1, v1), (u0, v1))]
    F, UV = np.array(F, np.int64), np.array(UV); v0, v1, v2 = X[F[0]]
    fora = np.cross(v1 - v0, v2 - v0) @ (v0 - centros[0]) > 0
    if fora == dentro: F, UV = F[:, ::-1], UV[:, ::-1]
    W = np.asarray(W); W = np.repeat(W, k, 0) if len(W) == n else W
    p = Parte(nome, X, F, W, tinta, UV); p.campo['t'] = np.repeat(desce[-1] - desce, k); p.campo['g'] = np.tile(np.degrees(a), n); return p


def chato(larg, alto, base=0.0, quina=0.9 * mm):
    """Perfil de uma tira de couro: fundo reto e quinas quebradas."""
    l = larg / 2; return np.array([(-l + 0.3 * mm, base), (-l, base + alto * 0.35), (-l + quina, base + alto * 0.92), (0, base + alto), (l - quina, base + alto * 0.92), (l, base + alto * 0.35), (l - 0.3 * mm, base)])


def pena(nome, raiz, ao_longo, fora, comp, larg, W, abre_=0.25, tinta='pena'):
    """Uma pena curta: duas faces, a haste em relevo, a ponta redonda que se afasta do corpo. ao_longo: para onde ela aponta."""
    a = unit(ao_longo); f = unit(np.asarray(fora) - a * (np.asarray(fora) @ a)); l = np.cross(a, f); l = unit(l + f * 0.16); f = np.cross(l, a); nv, nu = 12, 7; X, uv = [], []        # tombada de leve: cada uma passa por cima da vizinha, como telha
    for face in (1, -1):
        for v in 1 - np.linspace(1, 0, nv) ** 1.7:
            meia = larg / 2 * (0.45 + 0.55 * math.sin(min(v / 0.5, 1) * math.pi / 2)) * max(1 - max((v - 0.55) / 0.45, 0) ** 2.6, 0.0) ** 0.55; sobe_ = comp * (abre_ * v ** 1.5)
            for u in np.linspace(-1, 1, nu):
                esp = (0.42 * mm * (1 - u * u) ** 0.5 + 0.12 * mm + 0.60 * mm * max(1 - abs(u) * 3.0, 0)) * (1 - 0.6 * v); X.append(raiz + a * comp * v + l * u * meia + f * (sobe_ - 1.6 * mm * u * u + face * esp * (1 if face > 0 else 0.55))); uv.append((0.5 + 0.5 * u * meia / (larg / 2), v))
    X, uv = np.array(X), np.array(uv); F = []
    for lado in (0, 1):
        o = lado * nv * nu
        for i in range(nv - 1):
            for j in range(nu - 1):
                A, B, C, D = o + i * nu + j, o + i * nu + j + 1, o + (i + 1) * nu + j + 1, o + (i + 1) * nu + j; F += [(A, B, C), (A, C, D)] if lado == 0 else [(A, C, B), (A, D, C)]
    o = nv * nu; volta = [j for j in range(nu)] + [i * nu + nu - 1 for i in range(1, nv)] + [(nv - 1) * nu + j for j in range(nu - 2, -1, -1)] + [i * nu for i in range(nv - 2, 0, -1)]
    for i in range(len(volta)):
        A, B = volta[i], volta[(i + 1) % len(volta)]; F += [(B, A, A + o), (B, A + o, B + o)]
    F = np.array(F); n0 = np.cross(X[F[0, 1]] - X[F[0, 0]], X[F[0, 2]] - X[F[0, 0]])
    if n0 @ f < 0: F = F[:, ::-1]
    ar = np.linalg.norm(np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]), axis=1); F = F[ar > 1e-13]
    p = Parte(nome, X, F, np.repeat(np.asarray(W).reshape(1, -1), len(X), 0), tinta, uv[F]); p.campo['pv'] = uv[:, 1]; p.campo['pu'] = uv[:, 0] * 2 - 1; return p


def espelha(partes, base):
    """O outro lado: X trocado de sinal, pesos de Left para Right, a mesma textura."""
    troca = np.array([base.io[n.replace('Left', 'Right') if 'Left' in n else n.replace('Right', 'Left')] for n in base.ossos]); r = []
    for p in partes:
        q = Parte(p.nome[:-2] + '_D' if p.nome.endswith('_E') else p.nome + '_D', p.X * [-1, 1, 1], p.F[:, ::-1], p.W[:, troca], p.tinta, p.UV[:, ::-1], p.mat); q.campo = dict(p.campo); q.cor = p.cor; q.N0 = (p.N0 if p.N0 is not None else p.normais()) * [-1, 1, 1]; r.append(q)
    return r


def une_uv(partes, miudas):
    """Encaixa tudo num quadrado: as partes de mesma tinta em 'miudas' {tinta: (largura, altura) em metros} dividem uma ilha só."""
    grupos = []; juntos = {}
    for p in partes:
        if p.tinta in miudas:
            p.UV = p.UV * np.asarray(miudas[p.tinta]); juntos.setdefault(p.tinta, []).append((p, None))
        elif getattr(p, 'ilhas', None) is not None: grupos += [[(p, f)] for f in p.ilhas]
        else: grupos.append([(p, None)])
    return desdobra(grupos + list(juntos.values()))


def cola_na(casca, bvh, P, fora, longe=0.03):
    """Os pontos P levados à superfície da casca, vindo de fora na direção dada: pontos e normais lisas."""
    Q, N = [], []; Nc = casca.normais()
    for p, d in zip(P, np.broadcast_to(fora, np.shape(P))):
        d = unit(d); h = bvh.ray_cast(Vector(p + d * longe), Vector(-d), 2.5 * longe); h = h if h[0] is not None else bvh.find_nearest(Vector(p)); q = np.array(h[0]); t = casca.F[h[2]]
        w = 1 / np.maximum(np.linalg.norm(casca.X[t] - q, axis=1), 1e-6); Q.append(q); N.append(unit((Nc[t] * w[:, None]).sum(0)))
    return np.array(Q), np.array(N)


def fotografa(saida, partes, vistas, corpo=None, tapa=None, outros=(), textura=None, res=(640, 640), modo='forma'):
    """vistas: [(nome, de, alvo, largura)]. corpo: a Roupa da pele; tapa: por ponto dela, o que a peça esconde. Só para conferir."""
    import kaya_util as KU
    KU.FOTOS = os.path.join(SAI, 'fotos'); o = monta('ex_' + saida, partes, [textura] if textura else ()); objs = [o] + list(outros)
    if corpo is not None:
        fica = ~tapa[corpo.F].all(1) if tapa is not None else np.ones(len(corpo.F), bool); objs.append(KU.faz('ex_corpo', corpo.X, corpo.F[fica], corpo.UV[fica]))
    return [KU.foto('%s-%s' % (saida, n), de, al, la, res, modo, objs) for n, de, al, la in vistas]
