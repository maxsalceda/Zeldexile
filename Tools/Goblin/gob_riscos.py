"""Traços do goblin desenhados à mão sobre o corpo: cada um é uma linha no espaço, com pressão de caneta (grossa no meio,
fina nas pontas), projetada na superfície. TINTA separa as formas; LUZ é o reflexo recortado nas quinas.
Tudo vale para |x|: o outro lado do corpo é o espelho."""
import math
import numpy as np
import gob_sdf as G
from gob_sdf import V, unit, HEAD
from gob_pecas import rosto, so_torso, bracos, pernas

AA = .00038  # meia borda do traço (m): perto de um texel, para a linha sair nítida e sem serrilha
_F = V(0, -1, 0)


def saida(f, o, d, r0, r1, n=90):
    """Como gob_pecas.sair, para muitos raios de uma vez: ponto da última saída da superfície."""
    o = np.atleast_2d(np.asarray(o, float)); d = np.broadcast_to(np.asarray(d, float), o.shape); t = np.linspace(r1, r0, n)
    s = f((o[:, None] + t[None, :, None] * d[:, None]).reshape(-1, 3)).reshape(len(o), n) < 0
    i = np.argmax(s, 1); a = t[i].copy(); b = t[np.maximum(i - 1, 0)].copy()
    for _ in range(12):
        m = (a + b) / 2; q = f(o + d * m[:, None]) < 0; a = np.where(q, m, a); b = np.where(q, b, m)
    return o + d * np.where(s.any(1), (a + b) / 2, 0)[:, None]


def _curva(c, n):
    """Catmull-Rom pelos pontos de controle."""
    c = np.asarray(c, float); q = np.vstack([2 * c[0] - c[1], c, 2 * c[-1] - c[-2]]); o = []
    for t in np.linspace(0, len(c) - 1, n):
        i = min(int(t), len(c) - 2); u = t - i; a, b, d, e = q[i:i + 4]
        o.append(.5 * (2 * b + (d - a) * u + (2 * a - 5 * b + 4 * d - e) * u * u + (3 * b - a - 3 * d + e) * u ** 3))
    return np.array(o)


class Risco:
    def __init__(s, p, larg, tipo='tinta', forca=1., ini=0., fim=0.):
        """larg: largura total no ponto mais grosso (m). ini/fim: quanto da largura sobra em cada ponta."""
        t = np.linspace(0, 1, len(p)); pr = np.sin(np.pi * t) ** .65
        pr = np.maximum(pr, np.where(t < .5, ini, fim)); s.p = np.asarray(p, float); s.w = larg * .5 * pr; s.tipo = tipo; s.forca = forca; s.limites()

    def limites(s): m = s.w.max() * 2 + .001; s.lo = s.p.min(0) - m; s.hi = s.p.max(0) + m

    def cobre(s, P):
        o = np.zeros(len(P)); m = ((P > s.lo) & (P < s.hi)).all(1)
        if not m.any(): return o
        q = P[m]; best = np.full(len(q), -9.)
        for a, b, wa, wb in zip(s.p[:-1], s.p[1:], s.w[:-1], s.w[1:]):
            e = b - a; t = np.clip(((q - a) @ e) / max(e @ e, 1e-12), 0, 1); best = np.maximum(best, wa + (wb - wa) * t - np.linalg.norm(q - a - t[:, None] * e, axis=1))
        x = np.clip((best + AA) / (2 * AA), 0, 1); o[m] = x * x * (3 - 2 * x) * s.forca; return o


def face(c, larg, n=22, f=rosto, y0=0., **k):
    """Controle em (x, z) a partir da cabeça, visto de frente."""
    return Risco(saida(f, [HEAD + V(x, y0, z) for x, z in _curva(c, n)], _F, .01, .35), larg, **k)


def tronco(c, larg, n=18, d=_F, **k):
    """Controle em (x, z) absolutos, visto de frente (ou de trás com d = +Y)."""
    return Risco(saida(so_torso, [V(x, 0, z) for x, z in _curva(c, n)], d, 0, .3), larg, **k)


def membro(a, b, c, larg, f, ref, n=16, r1=.12, **k):
    """Controle em (t ao longo de a->b, ângulo em graus a partir de ref)."""
    d = unit(b - a); x = unit(ref - d * (ref @ d)); y = np.cross(d, x); q = _curva(c, n); an = np.radians(q[:, 1])
    return Risco(saida(f, a + q[:, :1] * (b - a), np.outer(np.cos(an), x) + np.outer(np.sin(an), y), 0, r1, 60), larg, **k)


def orelha(c, larg, n=22, **k):
    """Controle em (s ao longo da orelha, u através dela, de -1 a 1), na face da frente."""
    a = unit(G.EAR_TIP - G.EAR_BASE); L = np.linalg.norm(G.EAR_TIP - G.EAR_BASE); w = V(0, .10, 1); w = unit(w - a * (w @ a)); t = np.cross(a, w)
    if t[1] > 0: t = -t
    o = [G.EAR_BASE + a * s * L + w * (u * float(G.ear_shape(s)) + .012 - .05 * s * s) - t * .06 for s, u in _curva(c, n)]
    return Risco(saida(G.ear, o, t, 0, .14), larg, **k)


def todos():
    R = []; T = R.append
    # ---- rosto: poucos traços, cada um numa dobra que existe
    T(face([(.060, -.0500), (.078, -.0580), (.108, -.0660), (.142, -.0760), (.157, -.0980)], .0046))                    # do nariz à bochecha
    T(face([(.050, -.0445), (.078, -.0505), (.108, -.0480), (.134, -.0370), (.153, -.0215)], .0034))                 # bolsa do olho
    T(face([(.150, -.058), (.160, -.044), (.164, -.030)], .0024))                                                   # pé de galinha
    T(face([(.0125, .066), (.0195, .042), (.0150, .016)], .0044)); T(face([(.029, .074), (.0345, .058), (.0330, .044)], .0028))   # testa franzida
    T(face([(0, .0060), (.013, .0030), (.024, -.0060)], .0028, ini=.8))  # pregas do nariz
    T(face([(.0520, -.0480), (.0490, -.0590), (.0370, -.0675)], .0036))               # aba do nariz
    T(face([(.127, -.0880), (.139, -.0850), (.146, -.0900)], .0040, ini=.8))                                           # canto do sorriso
    T(face([(0, -.1520), (.030, -.1500), (.058, -.1410)], .0034, ini=.9)); T(face([(0, -.1660), (.0004, -.1800)], .0030, n=6))    # sob o lábio, covinha
    T(face([(.082, -.140), (.104, -.128), (.122, -.114)], .0022))                                                   # lábio de baixo, lado
    for i in range(3): T(face([(.128 + i * .0085, -.0500 + i * .0020), (.1240 + i * .0085, -.0590 + i * .0010)], .0016, n=5))   # três riscos na bochecha
    T(face([(.050, .0830), (.085, .0885), (.122, .0820)], .0026))                                                   # prega sobre a sobrancelha
    # reflexos recortados do rosto
    T(face([(.004, -.0225), (.014, -.0245), (.022, -.0310)], .0060, tipo='luz', ini=.8)); T(face([(.052, .0545), (.085, .0635), (.120, .0640)], .0066, tipo='luz', forca=.8))
    T(face([(.112, -.0640), (.128, -.0630), (.140, -.0680)], .0056, tipo='luz', forca=.8)); T(face([(.010, -.1395), (.034, -.1370), (.056, -.1300)], .0040, tipo='luz', forca=.7))
    # ---- orelha: a borda enrolada e as nervuras
    T(orelha([(.05, .30), (.12, .70), (.30, .78), (.55, .76), (.78, .66), (.93, .30)], .0040)); T(orelha([(.06, -.42), (.14, -.74), (.30, -.79), (.50, -.77), (.70, -.70), (.88, -.40)], .0038))
    T(orelha([(.10, .06), (.30, .16), (.55, .24), (.80, .22)], .0034)); T(orelha([(.10, -.10), (.28, -.26), (.46, -.36), (.60, -.38)], .0030))
    T(orelha([(.33, .17), (.42, .36), (.52, .50)], .0020)); T(orelha([(.52, .23), (.60, .38), (.68, .46)], .0018)); T(orelha([(.24, -.22), (.32, -.44), (.40, -.58)], .0020)); T(orelha([(.36, .10), (.48, -.02), (.62, -.06)], .0018))
    # ---- tronco
    T(tronco([(0, .806), (.0008, .770), (0, .722)], .0040)); T(tronco([(.008, .722), (.040, .7065), (.082, .7130), (.112, .7400)], .0044, ini=.6))   # esterno e peito
    T(tronco([(.018, .8085), (.060, .8065), (.105, .8150)], .0034))                                                 # clavícula
    for z, x0, x1, w in ((.6830, .056, .110, .0030), (.6600, .064, .113, .0028), (.6370, .074, .111, .0024)): T(tronco([(x0, z - .010), ((x0 + x1) / 2, z - .003), (x1, z + .012)], w))   # costelas
    T(tronco([(0, .6310), (.040, .6325), (.080, .6410)], .0036, ini=1.)); T(tronco([(0, .5530), (.044, .5555), (.088, .5640)], .0040, ini=1.))        # dobras da barriga
    T(tronco([(.0, .6040), (.0075, .6030), (.0125, .5960)], .0028, ini=1.)); T(tronco([(.050, .7560), (.057, .7600), (.064, .7560)], .0026, n=8))     # umbigo, mamilo
    T(tronco([(.034, .7480), (.062, .7690), (.092, .7700)], .0060, tipo='luz', forca=.55)); T(tronco([(.030, .6170), (.056, .6130), (.078, .6010)], .0070, tipo='luz', forca=.6))
    for z in (.745, .705, .665, .625): T(tronco([(0, z + .010), (.006, z), (0, z - .010)], .0032, n=8, d=V(0, 1, 0), ini=.5, fim=.5))                       # vértebras
    # ---- braço (0 grau = frente do corpo)
    a, b, w = G.SHOULDER, G.ELBOW, G.WRIST; f = bracos; fr = V(0, -1, 0)
    T(membro(a, b, [(.18, -30), (.34, 6), (.30, 50)], 0.0049, f, fr)); T(membro(a, b, [(.18, 150), (.36, 176), (.32, 215)], 0.0046, f, fr))                  # deltoide
    T(membro(a, b, [(.44, 40), (.62, 48), (.80, 34)], 0.0043, f, fr)); T(membro(a, b, [(.46, 130), (.66, 138), (.84, 150)], 0.0038, f, fr))                  # bíceps e tríceps
    T(membro(a, b, [(.955, -55), (.985, 0), (.965, 55)], 0.0049, f, fr)); T(membro(a, b, [(1.02, -30), (1.045, 6), (1.03, 38)], 0.0032, f, fr))              # prega do cotovelo
    T(membro(a, b, [(.94, 145), (.915, 180), (.94, 215)], 0.0043, f, fr)); T(membro(b, w, [(.03, 150), (.065, 180), (.03, 210)], 0.0041, f, fr))             # ponta do cotovelo
    T(membro(b, w, [(.12, 62), (.34, 70), (.60, 58), (.80, 52)], 0.0043, f, fr)); T(membro(b, w, [(.16, -78), (.40, -70), (.66, -58)], 0.0038, f, fr))        # antebraço
    T(membro(a, b, [(.10, 60), (.22, 74), (.30, 84)], 0.0095, f, fr, tipo='luz', forca=.7)); T(membro(a, b, [(.52, 12), (.64, 14), (.74, 8)], 0.0068, f, fr, tipo='luz', forca=.6))
    T(membro(b, w, [(.14, 20), (.28, 24), (.44, 18)], 0.0081, f, fr, tipo='luz', forca=.6))
    # ---- mão: dorso = -HN, palma = +HN
    dorso, palma = -G.HN, G.HN; W2 = w + G.HD * .11
    for t, l in ((-.10, .0030), (-.02, .0024)): T(membro(w, W2, [(t, -58), (t + .03, 0), (t, 58)], l, f, palma)); T(membro(w, W2, [(t, -50), (t + .03, 0), (t, 50)], l * .9, f, dorso))
    for s in (-1, 0, 1):
        c = [w + G.HD * u + G.HF * (.030 * s * q + .012 * s * q * (q - 1)) for u, q in ((.034, .45), (.060, .72), (.084, .95))]
        T(Risco(saida(f, _curva([x + G.HF * .0095 for x in c], 12), dorso, 0, .08), .0026))                                       # tendões
    for c, l in (([(.082, .040), (.076, .010), (.088, -.030)], .0034), ([(.066, .046), (.058, .010), (.046, -.036)], .0032), ([(.074, .036), (.050, .022), (.026, .020)], .0034)):
        T(Risco(saida(f, _curva([w + G.HD * u + G.HF * v for u, v in c], 14), palma, 0, .08), l))                                 # linhas da palma
    for i in range(4):
        c = G.finger_chain(i); up = dorso if i else unit(np.cross(unit(c[1] - c[0]), G.HF) * 1.); up = up if up @ dorso > 0 else -up
        for j, (p, q, L) in enumerate(((c[0], c[1], 1.), (c[1], c[2], 1.))):
            for t, l, g in ((.90, .0028, 62), (1.02, .0024, 56), (1.13, .0020, 44)): T(membro(p, q, [(t, -g), (t - .05, 0), (t, g)], l, f, up, n=10, r1=.034))    # nós dos dedos
            T(membro(p, q, [(1.0, 180 - 60), (.97, 180), (1.0, 180 + 60)], .0028, f, up, n=10, r1=.034))                                                     # dobra por dentro
            T(membro(p, q, [(.42, -18), (.58, -20), (.72, -16)], .0046, f, up, n=8, r1=.034, tipo='luz', forca=.7))
        T(membro(c[2], c[3], [(.62, -70), (.42, 0), (.62, 70)], .0026, f, up, n=10, r1=.034, ini=.5, fim=.5))                                                # pele em volta da garra
    # ---- perna
    h, k, z = G.HIP, G.KNEE, G.ANKLE; f = pernas
    T(membro(h, k, [(.40, 58), (.62, 44), (.82, 30)], 0.0046, f, fr)); T(membro(h, k, [(.48, -60), (.68, -48), (.84, -32)], 0.0041, f, fr))                  # coxa
    T(membro(h, k, [(.955, -52), (.885, -30), (.870, 0), (.885, 30), (.955, 52)], 0.0049, f, fr)); T(membro(k, z, [(.05, -52), (.115, -28), (.135, 0), (.115, 28), (.05, 52)], 0.0054, f, fr))  # patela
    T(membro(k, z, [(.175, -26), (.195, 0), (.175, 26)], 0.0032, f, fr)); T(membro(h, k, [(.80, -20), (.79, 0), (.80, 20)], 0.0030, f, fr))
    T(membro(h, k, [(.97, 140), (.99, 180), (.97, 220)], 0.0049, f, fr)); T(membro(k, z, [(.12, 128), (.32, 134), (.52, 156)], 0.0043, f, fr)); T(membro(k, z, [(.12, 232), (.32, 226), (.50, 206)], 0.0041, f, fr))   # atrás do joelho, panturrilha
    T(membro(h, k, [(.98, -10), (1.0, 0), (.98, 12)], 0.0108, f, fr, n=8, tipo='luz', forca=.7)); T(membro(h, k, [(.46, 4), (.62, 0), (.74, -4)], 0.0086, f, fr, tipo='luz', forca=.55))
    # ---- pé: vistos de cima
    up = V(0, 0, 1)
    def pe(c, l, **q): return Risco(saida(f, [V(x, y, .0) for x, y in _curva(c, 12)], up, 0, .10), l, **q)
    for (x0, x1) in ((.103, .098), (.117, .124), (.133, .150)): T(pe([(x0, -.052), ((x0 + x1) / 2, -.080), (x1, -.112)], .0028))                             # tendões do pé
    for i, t in enumerate(G.TOES):
        for dy, l in ((.004, .0030), (.013, .0024)): T(pe([(t[0] - .017, t[1] + dy + .004), (t[0], t[1] + dy), (t[0] + .017, t[1] + dy + .004)], l))
        T(pe([(t[0] - .012, t[1] - .010), (t[0], t[1] - .0065), (t[0] + .012, t[1] - .010)], .0026, ini=.6, fim=.6))
    # assenta cada ponto na pele do corpo inteiro, onde as partes se fundem
    n = np.cumsum([0] + [len(r.p) for r in R]); P = np.concatenate([r.p for r in R])
    for _ in range(4):
        g = G.grad(G.body, P); P = P - g * np.clip(G.body(P) / np.maximum((g * g).sum(1), .2), -.006, .006)[:, None]
    for r, i, j in zip(R, n[:-1], n[1:]): r.p = P[i:j]; r.limites()
    return R


_C = None
def cobertura(P):
    """P em |x|. Devolve (tinta, luz), 0..1."""
    global _C
    if _C is None: _C = todos()
    t = np.zeros(len(P)); l = np.zeros(len(P))
    for r in _C:
        c = r.cobre(P)
        if r.tipo == 'tinta': t = np.maximum(t, c)
        else: l = np.maximum(l, c)
    return t, l


if __name__ == '__main__':
    import time
    t = time.time(); R = todos(); print(len(R), 'traços', round(time.time() - t, 1), 's')
    P = np.concatenate([r.p for r in R]); d = np.abs(G.body(P)); print('longe da pele', [(i, round(float(np.abs(G.body(r.p)).max() * 1000), 1)) for i, r in enumerate(R) if np.abs(G.body(r.p)).max() > .004])
