"""Esqueleto do goblin e pesos analíticos do corpo, a partir das mesmas cadeias do campo de distância."""
import numpy as np
import gob_sdf as G
from gob_sdf import V, unit, HEAD
from gob_pecas import CAP_C, CAP_UP, lado

BONES = {}  # nome -> (cabeça, cauda, pai), pais antes dos filhos
DEDOS = (('polegar1', 'polegar2'), ('dedo1a', 'dedo1b'), ('dedo2a', 'dedo2b'), ('dedo3a', 'dedo3b'))
MX = V(-1, 1, 1)


def b(n, h, t, p): BONES[n] = (np.array(h, float), np.array(t, float), p)
def b2(n, h, t, p): b(n + '_E', h, t, p); b(n + '_D', h * MX, t * MX, lado(p))


b('raiz', V(0, 0, 0), V(0, 0, .1), None)
b('quadril', V(0, .01, .52), V(0, .015, .60), 'raiz')
b('coluna', V(0, .015, .60), V(0, .03, .72), 'quadril')
b('torax', V(0, .03, .72), V(0, .0, .84), 'coluna')
b('pescoco', V(0, -.01, .84), V(0, -.05, .895), 'torax')
b('cabeca', V(0, -.05, .895), V(0, -.06, 1.15), 'pescoco')
b('mandibula', HEAD + V(0, -.005, -.075), HEAD + V(0, -.13, -.15), 'cabeca')
b('broto', CAP_C + CAP_UP * .158, CAP_C + CAP_UP * .24, 'cabeca')
b2('olho', G.EYE, G.EYE + V(0, -.06, 0), 'cabeca')
b2('palpebra', G.EYE, G.EYE + V(0, -.04, .04), 'cabeca')
E45 = G.EAR_BASE + (G.EAR_TIP - G.EAR_BASE) * .45
b2('orelha1', G.EAR_BASE, E45, 'cabeca')
b2('orelha2', E45, G.EAR_TIP, 'orelha1_E')
b2('clavicula', V(.045, .01, .805), G.SHOULDER, 'torax')
b2('braco', G.SHOULDER, G.ELBOW, 'clavicula_E')
b2('antebraco', G.ELBOW, G.WRIST, 'braco_E')
b2('mao', G.WRIST, G.WRIST + G.HD * .09, 'antebraco_E')
for i, (p, q) in enumerate(DEDOS):
    a, c, d, e = G.finger_chain(i); b2(p, a, c, 'mao_E'); b2(q, c, e, p + '_E')
GRIP = G.WRIST + G.HD * .088 + G.HN * .030
b('arma', GRIP * MX, (GRIP + G.HF * .12) * MX, 'mao_D')
BALL = V(.122, -.098, .022)
b2('coxa', G.HIP, G.KNEE, 'quadril')
b2('canela', G.KNEE, G.ANKLE, 'coxa_E')
# meia-junta: gira metade da dobra e segura o volume do ombro, do cotovelo e do joelho
b2('ombro', G.SHOULDER, G.SHOULDER + V(0, .05, 0), 'clavicula_E')
b2('cotovelo', G.ELBOW, G.ELBOW + V(0, .05, 0), 'braco_E')
b2('joelho', G.KNEE, G.KNEE + V(0, -.05, 0), 'coxa_E')
b2('pe', G.ANKLE, BALL, 'canela_E')
b2('dedosp', BALL, BALL + V(0, -.06, 0), 'pe_E')
b('capa_M', V(0, .115, .80), V(0, .15, .62), 'torax')
b2('capa', V(.10, .080, .80), V(.14, .12, .62), 'torax')


def sm(x, a, c): t = np.clip((x - a) / (c - a), 0, 1); return t * t * (3 - 2 * t)
def corta(p, at, n, w): return sm((p - at) @ unit(n), -w, w)  # 0 antes da junta, 1 depois


def corpo(P):
    p = P.copy(); esq = P[:, 0] >= 0; p[:, 0] = np.abs(p[:, 0]); W = {}
    def add(k, x): W[k] = W.get(k, 0) + x
    z = p[:, 2]; h = p - HEAD
    # a que região cada vértice pertence (mistura macia entre as vizinhas)
    tr = G.torso(p)
    hd = np.minimum(G.head(p), G.cone(p, V(0, -.015, .83), HEAD + V(0, .005, -.09), .066, .064)); er = G.ear(p)
    ar = G.cone(p, G.SHOULDER, G.ELBOW, .047, .034, .007, .45); fo = G.cone(p, G.ELBOW, G.WRIST, .038, .031, .021, .32)
    q = p - G.PALM; pa = G.ell(np.stack([q @ G.HD, q @ G.HF, q @ G.HN], 1), V(0, 0, 0), V(.062, .054, .027)); fi = []
    for i in range(4):
        a, c, d, e = G.finger_chain(i)
        fi.append(np.minimum(G.cone(p, a, c, .021, .02), np.minimum(G.cone(p, c, d, .021, .019), G.cone(p, d, e, .019, .014))))
    lg = np.minimum(G.cone(p, G.HIP, G.KNEE, .063, .041, .006, .3), G.cone(p, G.KNEE, G.ANKLE, .039, .026, .013, .32))
    lg = np.where(z < .10, -1., lg)
    D = np.stack([tr, hd, er, np.minimum(ar, np.minimum(fo, pa))] + fi + [lg], 1)
    K = np.array([.016, .012, .008, .012, .006, .006, .006, .006, .016])
    e = -np.maximum(D, -.02) / K; e -= e.max(1, keepdims=True); R = np.exp(e); R /= R.sum(1, keepdims=True)
    # dentro de cada região, a cadeia de ossos
    c1 = sm(z, .545, .655); c2 = sm(z, .665, .775); c3 = sm(z, .815, .875) * .6
    add('quadril', R[:, 0] * (1 - c1)); add('coluna', R[:, 0] * c1 * (1 - c2))
    add('torax', R[:, 0] * c1 * c2 * (1 - c3)); add('pescoco', R[:, 0] * c1 * c2 * c3)
    up = sm(z - .35 * (p[:, 1] + .05), .835, .925); thr = sm(z, .80, .84)
    mz = h[:, 2] - G.mouth(np.minimum(h[:, 0], .13))
    jaw = sm(-mz, -.004, .006) * sm(-h[:, 1], .010, .075) * (1 - sm(h[:, 0], .118, .150)) * sm(h[:, 2], -.215, -.175)
    jaw = np.where(h[:, 1] < -.05, jaw, jaw * sm(-mz, .0, .05))
    add('mandibula', R[:, 1] * up * jaw); add('cabeca', R[:, 1] * up * (1 - jaw))
    add('pescoco', R[:, 1] * (1 - up) * thr); add('torax', R[:, 1] * (1 - up) * (1 - thr))
    s = G.ear_local(p)[0]; s2 = sm(s, .28, .62); s0 = sm(s, -.08, .14)
    add('cabeca', R[:, 2] * (1 - s0)); add('orelha1_E', R[:, 2] * s0 * (1 - s2)); add('orelha2_E', R[:, 2] * s0 * s2)
    sh = corta(p, G.SHOULDER + V(-.012, 0, -.004), unit(G.ELBOW - G.SHOULDER) + V(.35, 0, 0), .058)
    el = corta(p, G.ELBOW, unit(G.WRIST - G.ELBOW) + unit(G.ELBOW - G.SHOULDER), .036); wr = corta(p, G.WRIST, G.HD, .026); A = R[:, 3]
    s1 = np.clip(1 - 2 * sh, 0, 1); sm_ = 1 - s1 - np.clip(2 * sh - 1, 0, 1); sh = np.clip(2 * sh - 1, 0, 1); add('ombro_E', A * sm_)
    add('clavicula_E', A * s1); e1 = np.clip(1 - 2 * el, 0, 1); e2 = np.clip(2 * el - 1, 0, 1)
    add('braco_E', A * sh * e1); add('cotovelo_E', A * sh * (1 - e1 - e2)); add('antebraco_E', A * sh * e2 * (1 - wr)); add('mao_E', A * sh * e2 * wr)
    for i, (n1, n2) in enumerate(DEDOS):
        a, c, d, _ = G.finger_chain(i); k0 = corta(p, a, c - a, .014); k1 = corta(p, c, d - a, .011); r = R[:, 4 + i]
        add('mao_E', r * (1 - k0)); add(n1 + '_E', r * k0 * (1 - k1)); add(n2 + '_E', r * k0 * k1)
    L = R[:, 8]; hp = corta(p, G.HIP + V(0, 0, -.004), V(.15, 0, -1), .050)
    kn = corta(p, G.KNEE, unit(G.KNEE - G.HIP) + unit(G.ANKLE - G.KNEE), .032); an = sm(-z, -.112, -.070); ba = corta(p, BALL, V(0, -1, 0), .020) * an
    add('quadril', L * (1 - hp)); k1 = np.clip(1 - 2 * kn, 0, 1); kn = np.clip(2 * kn - 1, 0, 1)
    add('coxa_E', L * hp * k1); add('joelho_E', L * hp * (1 - k1 - kn)); add('canela_E', L * hp * kn * (1 - an))
    add('pe_E', L * hp * kn * an * (1 - ba)); add('dedosp_E', L * hp * kn * an * ba)
    out = {}
    for k, x in W.items():
        if k.endswith('_E'): out[k] = np.where(esq, x, 0); out[lado(k)] = np.where(esq, 0, x)
        else: out[k] = x
    return out
