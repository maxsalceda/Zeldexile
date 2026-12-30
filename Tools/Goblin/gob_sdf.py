"""Corpo do goblin como campo de distância (numpy). Metros, Z para cima, frente = -Y, esquerda do goblin = +X.
O corpo é simétrico: tudo é avaliado em |x|. O mesmo campo serve para a malha, as normais, a oclusão e a pintura."""
from concurrent.futures import ThreadPoolExecutor
import numpy as np

HEAD = np.array([0.0, -0.125, 1.005])
EYE = HEAD + np.array([0.087, -0.098, -0.002]); EYE_R = 0.061
SHOULDER = np.array([.160, .005, .795]); ELBOW = np.array([.325, .030, .620]); WRIST = np.array([.462, -.025, .445])
HIP = np.array([.078, .005, .485]); KNEE = np.array([.122, -.050, .275]); ANKLE = np.array([.112, .035, .078])
EAR_BASE = HEAD + np.array([.150, .012, -.012]); EAR_TIP = HEAD + np.array([.500, .100, .085])

def V(*a): return np.array(a, float)
def unit(v): return v / np.linalg.norm(v)
def smin(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)
def smax(a, b, k): return -smin(-a, -b, k)
def ell(p, c, r):
    q = (p - c) / r
    k0 = np.sqrt((q * q).sum(1)); k1 = np.sqrt(((q / r) ** 2).sum(1))
    return k0 * (k0 - 1) / np.maximum(k1, 1e-6)
def cone(p, a, b, ra, rb, bulge=0., at=.35):
    d = b - a; t = np.clip(((p - a) @ d) / (d @ d), 0, 1)
    r = ra + (rb - ra) * t + bulge * np.exp(-((t - at) / .24) ** 2)
    return np.linalg.norm(p - a - t[:, None] * d, axis=1) - r

# ---- mão: d = para os dedos, f = lado do polegar, n = para a palma
HD = unit(WRIST - ELBOW); _f = V(0, -1, 0); HF = unit(_f - HD * (_f @ HD)); HN = unit(np.cross(HD, HF))
if HN[0] > 0: HN = -HN
M = 1.28
PALM = WRIST + HD * .056
def finger_chain(i):
    """Três falanges por dedo; 0 = polegar, 1..3 = dedos."""
    if i == 0:
        a = WRIST + HD * .034 + HF * .038 + HN * .008
        d1 = unit(HD * .55 + HF * .80 + HN * .25); d2 = unit(HD * .85 + HF * .45 + HN * .30)
        b = a + d1 * .048; c = b + d2 * .042; return [a, b, c, c + d2 * .032]
    s = (i - 2) * -1.0
    a = WRIST + HD * .104 + HF * (.034 * s) + HN * .002
    L = [.054, .059, .052][i - 1]
    d1 = unit(HD + HF * .17 * s + HN * .10); d2 = unit(HD + HF * .14 * s + HN * .34); d3 = unit(HD + HF * .10 * s + HN * .58)
    b = a + d1 * L; c = b + d2 * L * .78; return [a, b, c, c + d3 * L * .62]

TOES = [V(.074, -.150, .026), V(.126, -.170, .027), V(.175, -.144, .023)]
def mouth(x): return -.112 + 1.9 * x * x - 14 * x ** 4
def mouth_open(x): return .0150 * np.sqrt(np.clip(1 - (x / .122) ** 2, 0, 1)) + .0015

def ear_local(p):
    a = unit(EAR_TIP - EAR_BASE); L = np.linalg.norm(EAR_TIP - EAR_BASE)
    w = V(0, .10, 1); w = unit(w - a * (w @ a)); t = np.cross(a, w)
    if t[1] > 0: t = -t
    q = p - EAR_BASE
    return (q @ a) / L, q @ w, q @ t, L       # s 0..1, largura, espessura (+ = frente)
def ear_shape(s):
    s = np.clip(s, 0, 1)
    return .006 + .094 * np.sin(np.pi * np.clip(s * .86 + .16, 0, 1)) ** 1.15 * (1 - s) ** .42
def ear(p):
    s, w, t, L = ear_local(p)
    bend = -.05 * np.sin(np.pi * np.clip(s, 0, 1)) * .5
    w = w - .012 + .05 * s * s
    W = ear_shape(s); T = .0145 * (1 - .40 * np.clip(s, 0, 1)) + .016 * np.exp(-(s / .16) ** 2)
    cup = .34 * w * w / np.maximum(W, .01) * np.clip(1.1 - s, 0, 1)           # bordas viradas para a frente
    tt = t - cup - bend * .3
    side = np.sqrt((w / W) ** 2 + (tt / T) ** 2)
    g = np.sqrt((w / W ** 2) ** 2 + (tt / T ** 2) ** 2) / np.maximum(side, 1e-3)
    d = np.where(side > .6, (side - 1) / np.maximum(g, 1e-3), (side - 1) * T)
    d = np.maximum(d, (s - 1) * L); d = np.maximum(d, (-.10 - s) * L)
    u = w / W; frente = np.clip(tt / T + .4, 0, 1) * np.clip((s - .04) / .08, 0, 1) * np.clip((1. - s) / .12, 0, 1)
    d = d - (.0052 * np.exp(-((np.abs(u) - .87) / .085) ** 2) + .0030 * np.exp(-((u - .02 - .20 * s) / .085) ** 2) * np.clip((.85 - s) / .2, 0, 1)) * frente
    return d
def notch(p):  # rasgo na orelha esquerda (só +X, aplicado fora do campo simétrico)
    s, w, t, L = ear_local(p)
    return np.maximum(np.abs(s - .58) * L - np.clip((.000 - w) * .62, 0, .05), w + .004)

def head(p, corte=True):
    h = p - HEAD
    d = ell(h, V(0, .025, .030), V(.172, .168, .146))
    d = smin(d, ell(h, V(0, -.018, -.045), V(.180, .142, .100)), .05)
    d = smin(d, ell(h, V(0, -.048, -.112), V(.128, .112, .066)), .045)
    d = smin(d, ell(h, V(0, -.138, -.160), V(.040, .030, .026)), .035)                 # queixo
    d = smin(d, ell(h, V(.122, -.098, -.066), V(.050, .042, .034)), .028)              # maçã do rosto
    ax = h[:, 0]
    d = smax(d, -ell(h, V(.090, -.172, -.002), V(.066, .060, .049)), .020)             # órbita
    d = smin(d, cone(h, V(.018, -.146, .014), V(.092, -.134, .060), .026, .028), .034) # sobrancelha brava
    d = smin(d, cone(h, V(.092, -.134, .060), V(.160, -.066, .058), .027, .014), .036)
    d = smin(d, cone(h, V(.045, -.150, -.058), V(.135, -.108, -.046), .014, .014), .026) # bolsa do olho
    d = smin(d, cone(h, V(0, -.138, .012), V(0, -.186, -.028), .024, .034), .032)      # focinho curto e largo
    d = smin(d, ell(h, V(0, -.206, -.040), V(.043, .034, .028)), .018)
    d = smin(d, ell(h, V(.036, -.190, -.052), V(.023, .027, .019)), .012)              # aba
    d = smax(d, -ell(h, V(.020, -.236, -.052), V(.0095, .016, .0070)), .006)           # narina
    d = smax(d, -cone(h, V(0, -.245, -.030), V(0, -.240, -.062), .0022, .0022), .006)  # sulco
    z = h[:, 2] - mouth(ax); front = np.clip((-.03 - h[:, 1]) / .05, 0, 1)
    d = d - .0075 * np.exp(-((np.abs(z) - .019) / .011) ** 2) * front * np.clip((.135 - ax) / .03, 0, 1)   # lábios
    # vincos da expressão: entre as sobrancelhas, do nariz ao canto da boca, sob a bochecha e no queixo
    def risco(a, b, larg, fundo):  # sulco que acompanha a superfície, desenhado de frente
        e = b - a; t = np.clip(((h[:, [0, 2]] - a) @ e) / (e @ e), 0, 1); q = np.linalg.norm(h[:, [0, 2]] - a - t[:, None] * e, axis=1)
        return fundo * np.exp(-(q / larg) ** 2) * np.sin(np.pi * np.clip(t * .86 + .10, 0, 1)) * np.clip((-.05 - h[:, 1]) / .04, 0, 1)
    d = d + risco(V(.012, .066), V(.017, .014), .0050, .0062) + risco(V(.029, .074), V(.034, .044), .0045, .0040)
    d = d + risco(V(.051, -.038), V(.108, -.066), .0052, .0055) + risco(V(.098, -.063), V(.157, -.092), .0055, .0062) + risco(V(.030, -.040), V(.150, -.034), .0050, .0034)
    d = smin(d, ell(h, V(.112, -.074, .002), np.full(3, .060)), .016)                  # têmpora: cobre o lado do globo
    d = smin(d, ell(h, V(.140, -.062, -.104), V(.026, .046, .022)), .020)              # canto da mandíbula
    d = smax(d, -ell(h, V(0, -.178, -.168), V(.0035, .012, .012)), .006)               # covinha do queixo
    if not corte: return d
    slit = np.maximum(np.maximum(np.abs(z) - mouth_open(ax), ax - .122), h[:, 1] + .055)
    d = smax(d, -slit, .007)
    return d

def limbs(p):
    d = cone(p, SHOULDER, ELBOW, .045, .032, .004, .45)
    eixo = unit(ELBOW - SHOULDER); fr = unit(V(0, -1, 0) + eixo * eixo[1])
    d = smin(d, ell(p, SHOULDER + V(.020, -.004, -.010), V(.047, .051, .055)), .006)                      # deltoide
    d = smin(d, cone(p, SHOULDER + eixo * .085 + fr * .020, SHOULDER + eixo * .170 + fr * .013, .026, .020), .005)  # bíceps
    d = smin(d, cone(p, SHOULDER + eixo * .075 - fr * .018, SHOULDER + eixo * .165 - fr * .012, .028, .019), .006)  # tríceps
    d = smin(d, cone(p, ELBOW, WRIST, .038, .031, .021, .32), .020)
    d = smin(d, ell(p, ELBOW + V(.004, .024, -.004), V(.019, .023, .020)), .006)
    q = p - PALM; loc = np.stack([q @ HD, q @ HF, q @ HN], 1)
    g = ell(loc, V(0, 0, 0), V(.062, .054, .027)); g = smin(g, ell(loc, V(-.014, .036, .008), V(.038, .025, .022)), .016)
    d = smin(d, ell(p, WRIST + HF * -.022 - HN * .016, V(.013, .013, .013)), .008)                       # osso do pulso
    for i in (1, 2, 3): a = finger_chain(i)[0]; g = smin(g, cone(p, a - HN * .012, a - HD * .055 - HN * .010 - HF * (i - 2) * -.006, .0125, .007), .006)  # tendões
    d = smin(d, g, .016)
    for i in range(4):
        a, b, c, e = finger_chain(i); r = .0225 if i == 0 else .0208
        f = smin(cone(p, a, b, r * .94, r * .86), cone(p, b, c, r * .94, r * .80), .006); f = smin(f, cone(p, c, e, r * .88, r * .66), .005)
        for j in (b, c): f = smin(f, ell(p, j - HN * .004, np.full(3, r * 1.04)), .003)                    # nós dos dedos
        d = smin(d, f, .006)
    l = cone(p, HIP, KNEE, .063, .041, .006, .3)
    l = smin(l, cone(p, HIP + V(.022, -.030, -.060), KNEE + V(.010, -.012, .062), .038, .025), .006)     # coxa
    l = smin(l, ell(p, KNEE + V(.0, -.021, .002), V(.026, .027, .029)), .005)                              # patela
    l = smin(l, cone(p, KNEE, ANKLE, .035, .025, .006, .30), .016)
    l = smin(l, cone(p, KNEE + V(.006, .022, -.030), KNEE + V(.0, .034, -.105), .031, .019), .006)        # panturrilha
    l = smin(l, ell(p, ANKLE + V(.024, -.002, .004), V(.013, .014, .014)), .014); l = smin(l, ell(p, ANKLE + V(-.024, -.004, .009), V(.013, .014, .014)), .014)  # tornozelo
    ft = cone(p, ANKLE + V(0, .004, -.028), V(.122, -.098, .033), .040, .049); ft = smin(ft, ell(p, V(.110, .058, .030), V(.032, .034, .030)), .025)
    for i, t in enumerate(TOES): ft = smin(ft, cone(p, t + V(-.004 if i == 0 else 0, .045, .004), t, .025, .025 if i else .029), .006)
    l = smin(l, ft, .022); l = smax(l, -p[:, 2] + .001, .010)
    return d, l

def torso(p):
    d = ell(p, V(0, -.002, .735), V(.132, .098, .115))
    d = smin(d, ell(p, V(0, .050, .790), V(.125, .070, .080)), .05)                    # corcunda
    d = smin(d, ell(p, V(0, -.044, .598), V(.122, .108, .098)), .055)                  # barriga
    d = smin(d, ell(p, V(0, .008, .500), V(.112, .088, .068)), .05)
    d = smin(d, ell(p, V(.058, -.058, .752), V(.062, .043, .040)), .010)               # peito
    d = smax(d, -cone(p, V(0, -.104, .790), V(0, -.100, .715), .0050, .0030), .009)     # meio do peito
    for zc, k in ((.700, 1.), (.676, .85), (.652, .6)):                                 # costelas
        arco = p[:, 2] - zc - .30 * (np.clip(-p[:, 1], 0, .1) - .05)
        d = d - .0060 * k * np.exp(-(arco / .0062) ** 2) * np.clip((p[:, 0] - .050) / .03, 0, 1) * np.clip((.06 - p[:, 1]) / .03, 0, 1)
    d = smin(d, cone(p, V(.015, -.074, .812), V(.140, -.020, .832), .012, .012), .006) # clavícula
    d = smax(d, -ell(p, V(0, -.152, .588), V(.010, .015, .013)), .007)                 # umbigo
    for zc in (.556, .634): d = d + .0062 * np.exp(-((p[:, 2] - zc - .9 * p[:, 0] ** 2) / .0050) ** 2) * np.clip((-p[:, 1] - .05) / .03, 0, 1) * np.clip((.104 - p[:, 0]) / .075, 0, 1)  # dobras da barriga
    return d

def body(P):
    """P (N,3) -> distância. Simétrico."""
    p = P.copy(); p[:, 0] = np.sqrt(p[:, 0] ** 2 + 1e-8)
    d = torso(p); d = smin(d, cone(p, V(0, -.015, .83), HEAD + V(0, .005, -.09), .066, .064), .035)
    d = smin(d, head(p), .022); d = smin(d, ear(p), .020)
    a, l = limbs(p); d = smin(d, ell(p, SHOULDER, V(.052, .050, .050)), .035); d = smin(d, a, .030); d = smin(d, l, .030)
    return d
def body_full(P):
    d = body(P); m = (P[:, 0] > .2) & (P[:, 2] > .95)
    if m.any(): d[m] = smax(d[m], -notch(P[m]), .004)
    return d
def curva(P, e=.0034):
    """Laplaciano do campo: negativo nos vincos, positivo nas quinas. É dele que saem os traços internos."""
    s = -6 * body_full(P)
    for i in range(3):
        for q in (e, -e): o = np.zeros(3); o[i] = q; s = s + body_full(P + o)
    return s / e ** 2
def grad(f, P, e=.0015):
    g = np.empty_like(P)
    for i in range(3):
        o = np.zeros(3); o[i] = e; g[:, i] = f(P + o) - f(P - o)
    return g / (2 * e)

def surface_nets(F, org, h):
    nx, ny, nz = F.shape; S = F < 0
    c = [S[i:nx - 1 + i, j:ny - 1 + j, k:nz - 1 + k] for i in (0, 1) for j in (0, 1) for k in (0, 1)]
    cnt = sum(x.astype(np.int8) for x in c); act = (cnt > 0) & (cnt < 8); I = np.argwhere(act)
    idx = -np.ones(act.shape, np.int64); idx[act] = np.arange(len(I))
    acc = np.zeros((len(I), 3)); n = np.zeros(len(I))
    corners = [(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)]
    for a in corners:
        for ax in range(3):
            if a[ax]: continue
            b = list(a); b[ax] = 1
            fa = F[I[:, 0] + a[0], I[:, 1] + a[1], I[:, 2] + a[2]]; fb = F[I[:, 0] + b[0], I[:, 1] + b[1], I[:, 2] + b[2]]
            m = (fa < 0) != (fb < 0); t = np.where(m, fa / np.where(m, fa - fb, 1), 0)
            q = np.tile(np.array(a, float), (len(I), 1)); q[:, ax] += t; acc[m] += q[m]; n[m] += 1
    verts = org + h * (I + acc / n[:, None]); faces = []
    for ax in range(3):
        u, v = (ax + 1) % 3, (ax + 2) % 3
        sl0 = [slice(None)] * 3; sl1 = [slice(None)] * 3; sl0[ax] = slice(0, -1); sl1[ax] = slice(1, None)
        A = S[tuple(sl0)]; B = S[tuple(sl1)]; E = np.argwhere(A != B)
        E = E[(E[:, u] > 0) & (E[:, v] > 0) & (E[:, u] < F.shape[u] - 1) & (E[:, v] < F.shape[v] - 1)]
        def g(du, dv):
            e = E.copy(); e[:, u] -= du; e[:, v] -= dv; return idx[e[:, 0], e[:, 1], e[:, 2]]
        Q = np.stack([g(1, 1), g(0, 1), g(0, 0), g(1, 0)], 1); fl = ~A[E[:, 0], E[:, 1], E[:, 2]]; Q[fl] = Q[fl][:, ::-1]; faces.append(Q)
    return verts, np.concatenate(faces)

def polygonize(h=.004, lo=(0, -.42, -.012), hi=(.66, .26, 1.24)):
    lo = np.array(lo, float); n = np.ceil((np.array(hi) - lo) / h).astype(int) + 1
    ax = [lo[i] + h * np.arange(n[i]) for i in range(3)]; F = np.empty(n, np.float32)
    # grade grossa primeiro: só vale calcular os nós finos perto da superfície; no resto basta o sinal
    c = [np.unique(np.append(np.arange(0, m, 4), m - 1)) for m in n]; g = np.stack(np.meshgrid(*[ax[i][c[i]] for i in range(3)], indexing='ij'), -1); Fc = np.concatenate([body(x.reshape(-1, 3)) for x in g]).reshape(g.shape[:3])
    q = [np.minimum(np.arange(m) // 4, len(k) - 2) for m, k in zip(n, c)]; perto = np.zeros(n, bool); I = np.ix_(*q); F[...] = Fc[I]
    for i in (0, 1):
        for j in (0, 1):
            for k in (0, 1): x = Fc[np.ix_(q[0] + i, q[1] + j, q[2] + k)]; perto |= (np.abs(x) < 9 * h) | ((x < 0) != (F < 0))
    ii, jj, kk = np.nonzero(perto); P = np.stack([ax[0][ii], ax[1][jj], ax[2][kk]], 1); bl = 40000
    with ThreadPoolExecutor(8) as ex: F[ii, jj, kk] = np.concatenate(list(ex.map(lambda a: body(P[a:a + bl]), range(0, len(P), bl))))
    X, Y, Z = np.meshgrid(*ax, indexing='ij'); m = (X > .25) & (Z > .95) & (Z < 1.2) & (Y > -.16) & (Y < .1)
    R = F.copy(); P = np.stack([X[m], Y[m], Z[m]], 1); R[m] = smax(F[m], -notch(P), .004)
    F = np.concatenate([F[:0:-1], R], 0); v, f = surface_nets(F, np.array([-ax[0][-1], lo[1], lo[2]]), h)
    for _ in range(2):
        g = grad(body_full, v); d = body_full(v); gl = np.maximum((g * g).sum(1), .15); s = np.clip(d / gl, -.004, .004); v = v - g * s[:, None]
    return v, f
