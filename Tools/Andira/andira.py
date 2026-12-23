"""Andirá-lume: o morcego pequeno que ataca em bando. python Tools/Andira/andira.py
Escreve Resources/World/Andira/andira.bytes (perto e longe). Espaço do corpo: focinho em +z, cima em +y, asas abertas em x.
Por vértice: posição, normal, cor (a = brilho próprio), uv (posição na membrana), parte (0 corpo, 1 asa, 2 orelha) e traço.
As asas batem no shader (Andira.shader): ombro em x = OMBRO, punho em x = PUNHO."""
import os, struct, sys
import numpy as np
A = np.array
RAIZ = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
SAIDA = os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'World', 'Andira')
OMBRO, PUNHO = .045, .19
PELO, PELO2, GOLA = A([.17, .15, .33]), A([.27, .23, .47]), A([.66, .60, .84])
ROSTO, MEMB, MEMB2, OSSO = A([.36, .27, .46]), A([.34, .12, .32]), A([.55, .20, .44]), A([.21, .13, .29])
LUME, OLHO, DENTE, GARRA = A([.46, .86, 1.]), A([1., .80, .30]), A([.98, .96, .88]), A([.13, .10, .16])

class Malha:
    def __init__(s): s.p, s.n, s.c, s.u, s.k, s.t = [], [], [], [], [], []
    def v(s, p, n, c, a=0., uv=(0, 0), parte=0, traco=1.):
        n = A(n, float); s.p.append(A(p, float)); s.n.append(n / max(1e-9, np.linalg.norm(n))); s.c.append((*c, a)); s.u.append(uv); s.k.append((parte, traco)); return len(s.p) - 1
    def tri(s, a, b, c):
        g = np.cross(s.p[b] - s.p[a], s.p[c] - s.p[a])
        if np.dot(g, s.n[a] + s.n[b] + s.n[c]) < 0: b, c = c, b
        s.t += [a, b, c]
    def grade(s, I, fecha=False):
        for i in range(len(I) - 1):
            m = len(I[i])
            for j in range(m if fecha else m - 1):
                a, b, c, d = I[i][j], I[i][(j + 1) % m], I[i + 1][j], I[i + 1][(j + 1) % m]; s.tri(a, b, d); s.tri(a, d, c)
    def bytes(s):
        return struct.pack('<ii', len(s.p), len(s.t)) + b''.join(struct.pack('<14f', *p, *n, *c, *u, *k) for p, n, c, u, k in zip(s.p, s.n, s.c, s.u, s.k)) + A(s.t, '<u2').tobytes()

def bola(m, o, r, cor, n=(10, 14), eixo=None, parte=0, a=0., traco=1.):
    """Elipsoide; cor pode ser função da direção."""
    o, r = A(o, float), A(r, float); I = []
    for i in range(n[0] + 1):
        th = np.pi * i / n[0]; I.append([])
        for j in range(n[1]):
            w = 2 * np.pi * j / n[1]; d = A([np.sin(th) * np.cos(w), np.sin(th) * np.sin(w), np.cos(th)]); q = d * r; nn = d / r
            if eixo is not None: q, nn = eixo @ q, eixo @ nn
            c = cor(d) if callable(cor) else cor; I[-1].append(m.v(o + q, nn, c, a, parte=parte, traco=traco))
    m.grade(I, True)
def cone(m, o, d, r, cor, ponta=None, n=5, parte=0, a=0., traco=.6, chato=1., lado=(1, 0, 0), curva=(0, 0, 0)):
    """Tufo, dente ou garra: cone de três anéis, que pode ser chato e curvo."""
    o, d = A(o, float), A(d, float); f = d / np.linalg.norm(d); l = A(lado, float); l = l - f * np.dot(l, f); l /= max(1e-9, np.linalg.norm(l)); b = np.cross(f, l); I = []
    ponta = cor if ponta is None else ponta
    for q, w in ((0, 1.), (.45, .72), (1., .03)):
        I.append([m.v(o + d * q + A(curva) * q * q + (l * np.cos(t) + b * np.sin(t) * chato) * r * w, l * np.cos(t) + b * np.sin(t) / chato + f * .25, cor + (ponta - cor) * q, a, parte=parte, traco=traco) for t in np.arange(n) * 2 * np.pi / n])
    m.grade(I, True)
def tubo(m, P, R, cor, n=5, parte=1, a=0.):
    P = [A(p, float) for p in P]; I = []
    for i, p in enumerate(P):
        f = P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]; f /= np.linalg.norm(f); l = np.cross(f, [0, 1, 0]); l /= np.linalg.norm(l); b = np.cross(l, f)
        I.append([m.v(p + (l * np.cos(t) + b * np.sin(t)) * R[i], l * np.cos(t) + b * np.sin(t), cor, a, parte=parte, traco=.45, uv=(9, 9)) for t in np.arange(n) * 2 * np.pi / n])
    m.grade(I, True)

def corpo(m, perto):
    N = (14, 18) if perto else (6, 8)
    def pelo(d):
        barriga = np.clip(-d[1] * 1.3 + .1, 0, 1); listra = .5 + .5 * np.sin(np.arctan2(d[1], d[0]) * 9 + d[2] * 7)
        return PELO + (PELO2 - PELO) * (.35 * listra + .65 * barriga)
    bola(m, (0, 0, -.035), (.056, .054, .105), pelo, N)
    # Cabeça grande, focinho curto.
    cab = A([0, .026, .098]); cor = lambda d: ROSTO + (PELO - ROSTO) * np.clip((.62 - d[2]) * 2.2 + d[1] * .5, 0, 1)
    bola(m, cab, (.058, .052, .055), cor, N); bola(m, cab + A([0, -.016, .046]), (.029, .021, .027), ROSTO * 1.12, (8, 10) if perto else (4, 6))
    # Olhos de brasa clara com pupila em fenda.
    for l in (1, -1):
        o = cab + A([l * .028, .010, .042]); bola(m, o, (.0165, .0175, .013), OLHO, (8, 10) if perto else (4, 6), a=1., traco=.5)
        if perto: bola(m, o + A([l * .003, 0, .0105]), (.0035, .0115, .0035), A([.10, .05, .12]), (5, 6), traco=0.)
        # Sobrancelha de pelo: a cara brava.
        cone(m, cab + A([l * .012, .020, .053]), A([l * .042, .022, -.014]), .008, PELO * .8, PELO2, 4)
    # A folha do focinho, que brilha.
    I = []
    for q in np.linspace(0, 1, 7 if perto else 4):
        w = .017 * np.sin(np.pi * min(1, .18 + .82 * q)) ** .8 + .001; y = -.008 + .062 * q; z = .072 + .006 * np.sin(q * 3) - .012 * q * q
        I.append([m.v(cab + A([x * w, y, z + (1 - x * x) * .008]), (x * .7, .1, 1), LUME * (.72 + .28 * q), .9, parte=0, traco=.5) for x in (-1, -.5, 0, .5, 1)])
    m.grade(I); costas = [[m.v(m.p[k] - A([0, 0, .004]), -m.n[k], LUME * .5, .4, traco=.5) for k in L] for L in I]; m.grade(costas)
    # Boca com as duas presas.
    for l in (1, -1): cone(m, cab + A([l * .011, -.026, .064]), (l * .001, -.020, .002), .0045, DENTE, n=4, traco=.5)
    # Orelhas enormes, em concha.
    for l in (1, -1):
        base = cab + A([l * .030, .030, .002]); cima = A([l * .36, .90, -.12]); cima /= np.linalg.norm(cima); lado = np.cross(cima, [0, 0, 1.]); lado /= np.linalg.norm(lado); fr = np.cross(lado, cima); fr *= np.sign(fr[2])
        nq, nx = (11, 9) if perto else (5, 5); F, B = [], []
        for q in np.linspace(0, 1, nq):
            w = .040 * (np.sin(np.pi * (.16 + .84 * q)) ** .75) * (1 - .25 * q) + .0008; F.append([]); B.append([])
            for x in np.linspace(-1, 1, nx):
                fundo = -.020 * (1 - x * x) * (1 - .55 * q); p = base + cima * .150 * q + lado * x * w + fr * (fundo - .020 * q * q); nn = fr - lado * x * .8
                risca = np.exp(-((abs(x) - .45) / .10) ** 2) * (1 - q) ** .5; c = MEMB2 * (1.15 - .4 * abs(x)); c = c + (LUME - c) * risca * .55
                beira = abs(x) > .97; F[-1].append(m.v(p, nn, PELO if beira else c, risca * .45, parte=2, uv=(x, q), traco=0.)); B[-1].append(m.v(p - fr * .004 * (1 - x * x + .2), -nn, PELO * (1.05 - .3 * q), 0, parte=2, uv=(x, q), traco=.8))
        m.grade(F); m.grade(B)
    # Gola de tufos claros e tufos do lombo.
    if perto:
        rng = np.random.default_rng(5)
        for anel, (z, r, L, cor) in enumerate(((.052, .047, .050, GOLA), (.030, .052, .050, GOLA * .86), (.002, .053, .046, PELO2), (-.035, .053, .044, PELO2 * .85), (-.075, .046, .040, PELO), (-.112, .030, .036, PELO))):
            n = 13 - anel
            for j in range(n):
                w = 2 * np.pi * (j + .5 * (anel % 2)) / n; d = A([np.cos(w), np.sin(w), 0]); c = cor * (1 - .32 * max(0, d[1])) if anel < 2 else cor
                cone(m, A([0, 0, z]) + d * r * A([1., .95, 0]) * .90, d * .017 * rng.uniform(.8, 1.2) + A([0, 0, -L * rng.uniform(.85, 1.2)]), .0135, c, c * 1.18, 5, traco=.7, chato=.55, lado=np.cross(d, [0, 0, 1]))
        for j in range(5): cone(m, cab + A([(j - 2) * .011, .046, .012 - abs(j - 2) * .004]), A([(j - 2) * .006, .024, -.016]), .008, PELO, PELO2, 4)
    # Pés com garras e cauda curta.
    for l in (1, -1):
        cone(m, (l * .022, -.020, -.120), (l * .006, -.010, -.040), .009, PELO, OSSO, 5)
        for j in (-1, 0, 1): cone(m, (l * .028 + j * .005, -.030, -.158), (j * .004, -.007, -.017), .003, GARRA, n=4, traco=.3)

def asa(m, l, perto):
    H = lambda x, z, y=0.: A([l * x, .018 + y, z])
    ombro, punho = H(OMBRO, .045), H(PUNHO, .098, .006)
    dedos = [H(.445, .040, -.004), H(.408, -.118, -.006), H(.305, -.182, -.006), H(.185, -.186, -.004)]; quadril = H(.034, -.128, -.012)
    nq, nw = (9, 9) if perto else (4, 4)
    def rib(o, p, q, arco): d = p - o; return o + d * q + A([0, arco * np.sin(np.pi * q), 0])
    def painel(orig_a, a, orig_b, b, recorte, idx, braco=False):
        for face in (1, -1):
            I = []
            for i in range(nq):
                q = i / (nq - 1); I.append([])
                for j in range(nw):
                    w = j / (nw - 1); pa, pb = rib(orig_a, a, q, .010), rib(orig_b, b, q, .010); p = pa + (pb - pa) * w
                    # A beira de trás entra em arco entre um dedo e outro; a pele cede no meio.
                    centro = punho if not braco else (ombro + punho) * .5
                    p = p + (centro - p) * recorte * 4 * w * (1 - w) * q ** 3; p[1] -= .016 * 4 * w * (1 - w) * np.sin(np.pi * min(1, q * .9)) - .0006 * face
                    luz = q ** 1.5; c = MEMB + (MEMB2 - MEMB) * (.25 + .55 * luz)
                    I[-1].append(m.v(p, (0, face, 0), c, 0, uv=(idx + w, q), parte=1, traco=0.))
            m.grade(I)
    for i in range(3): painel(punho, dedos[i], punho, dedos[i + 1], .22, i + 1)
    painel(punho, dedos[3], ombro, quadril, .24, 4, True)
    # Pele da frente, entre o ombro e o punho.
    fr = (ombro + punho) * .5 + H(0, .022, -.018) * A([0, 1, 1]) 
    ossos = [([ombro, (ombro + punho) * .5 + A([0, .004, -.012]), punho], (.0095, .0075, .0070))] + [([punho, rib(punho, d, .5, .010), d], (.0055, .0038, .0012)) for d in dedos]
    for P, R in ossos: tubo(m, P, R, OSSO, 6 if perto else 3)
    cone(m, punho, A([l * .006, .010, .026]), .0045, GARRA, n=4, parte=1, traco=.4)

def morcego(perto):
    m = Malha(); corpo(m, perto)
    for l in (1, -1): asa(m, l, perto)
    # Membrana da cauda.
    for face in (1, -1):
        I = [[m.v([x * .050 * (1 - .15 * q), -.014 - .004 * q + .0006 * face, -.105 - .062 * q * (1 - .32 * (1 - x * x))], (0, face, 0), MEMB, 0, uv=(6 + (x + 1) / 2, q), traco=0.) for x in np.linspace(-1, 1, 5)] for q in np.linspace(0, 1, 4)]
        m.grade(I)
    assert len(m.p) < 65000 and np.isfinite(A(m.p)).all(); return m
os.makedirs(SAIDA, exist_ok=True); P, L = morcego(True), morcego(False)
with open(os.path.join(SAIDA, 'andira.bytes'), 'wb') as f: f.write(P.bytes() + L.bytes())
print(f'andira: perto {len(P.t) // 3} triângulos, longe {len(L.t) // 3}')
