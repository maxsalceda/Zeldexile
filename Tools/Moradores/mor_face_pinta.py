"""A pintura da face nova (mor_face.py): pele lisa tirada da própria escultura, e por cima os traços desenhados em milímetros,
iguais dos dois lados. Olhos e cílios continuam em mor_rosto_vivo.py (Rosto.pinta), que passa depois."""
import numpy as np
from mor_face import Mapa, barba_forma, RES, LADO, FORMA, suave, borra, borra_so, le_img, boca_mm

U0 = -LADO / RES / 2; V0 = -147.
# sobrancelha: ponta de dentro, alto, ponta de fora (u, v) e grossura em mm, cor, quanto dos fios aparece; nariz: v da base, meia largura
# boca: cor dos lábios sobre a pele (de cima, de baixo), força, brilho; rubor: centro, raio, tinta, força
TRACO = dict(
    matinta=dict(sob=((15, 20.0), (36, 25.2), (52, 19.0), 3.4), cor=(.10, .075, .085), fios=.35, nariz=(-42.8, 9.5), boca=((.74, .43, .45), (.86, .54, .54), .92, .10), rubor=((40, -27), (15, 11), (1.0, .84, .82), .32)),
    justino=dict(sob=((14, 18.2), (34, 22.8), (50, 16.4), 5.8), cor=(.70, .68, .66), fios=.8, nariz=(-47.5, 18.5), boca=((1.10, .88, .88), (1.36, 1.10, 1.10), .85, .06), rubor=None),
    carmem=dict(sob=((18, 21.6), (42, 27.4), (60, 20.6), 3.2), cor=(.44, .19, .09), fios=.35, nariz=(-43.5, 9.0), boca=((.72, .10, .16), (.84, .13, .20), .97, .20), rubor=((44, -25), (16, 11), (1.0, .82, .79), .42)),
    jorge=dict(sob=((17, 16.2), (44, 21.8), (61, 15.8), 6.0), cor=(.095, .062, .055), fios=.5, nariz=(-48.5, 16.0), boca=((.80, .62, .60), (.95, .72, .69), .80, .07), rubor=None),
    cosme=dict(sob=((21, 28.6), (37, 32.8), (53, 28.4), 4.0), cor=(.42, .25, .11), fios=.4, nariz=(-25.6, 6.5), boca=((.90, .66, .62), (.95, .72, .68), .50, .04), rubor=((43, -24), (14, 10), (1.03, .80, .77), .55)))


def curva(p, n=48):
    """Pontos por onde a linha passa, alisados (Catmull-Rom)."""
    p = np.array(p, float); q = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]]); s = np.linspace(0, len(p) - 1 - 1e-9, n); i = s.astype(int); t = (s - i)[:, None]; a, b, c, d = q[i], q[i + 1], q[i + 2], q[i + 3]
    return .5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3)


class Tela:
    def __init__(self, base, M): self.C, self.M = base, M

    def janela(self, u0, u1, v0, v1):
        M = self.M; a, b = np.clip([int((u0 - M.u0) / M.p), int((u1 - M.u0) / M.p) + 2], 0, M.w); c, d = np.clip([int((v0 - M.v0) / M.p), int((v1 - M.v0) / M.p) + 2], 0, M.h); return slice(c, d), slice(a, b)

    def tinge(self, s, m, cor, mult=True):
        """Leva a pele para cor (vezes a pele, ou a cor mesma) com força m."""
        q = self.C[s]; alvo = q * np.array(cor) if mult else np.broadcast_to(np.array(cor), q.shape); self.C[s] = q + (alvo - q) * m[..., None]

    def risco(self, pts, larg, cor, forca, macio=.28, mult=True, dois=True):
        """Traço de grossura variável, larg = grossuras (mm) ao longo dele; dois = também espelhado."""
        for lado in ((1, -1) if dois else (1,)):
            p = curva(pts); p[:, 0] *= lado; w = np.interp(np.linspace(0, 1, len(p)), np.linspace(0, 1, len(larg)), larg) / 2; g = max(larg) + macio * 3; s = self.janela(p[:, 0].min() - g, p[:, 0].max() + g, p[:, 1].min() - g, p[:, 1].max() + g); u, v = self.M.u[s], self.M.v[s]; d = np.full(u.shape, 99.)
            for a, b, wa, wb in zip(p[:-1], p[1:], w[:-1], w[1:]):
                e = b - a; t = np.clip(((u - a[0]) * e[0] + (v - a[1]) * e[1]) / (e @ e + 1e-9), 0, 1); d = np.minimum(d, np.hypot(u - a[0] - t * e[0], v - a[1] - t * e[1]) - (wa + (wb - wa) * t))
            self.tinge(s, forca * suave(macio, -macio, d), cor, mult)

    def mancha(self, c, r, cor, forca, mult=True, dois=True):
        for lado in ((1, -1) if dois else (1,)):
            s = self.janela(c[0] * lado - r[0] * 2.6, c[0] * lado + r[0] * 2.6, c[1] - r[1] * 2.6, c[1] + r[1] * 2.6); d2 = ((self.M.u[s] - c[0] * lado) / r[0]) ** 2 + ((self.M.v[s] - c[1]) / r[1]) ** 2; self.tinge(s, forca * np.exp(-d2 * 1.4), cor, mult)


def pele(rec, F, uv, px, ros, M):
    """A pele visível de frente e a mesma sem traço nenhum, espelhada."""
    q = rec['R'] & (rec['n'][:, 1] < 0); Y, V = M.risca(rec['L'][F[q]], uv[q]); tem = np.isfinite(Y); A = le_img(px, V[..., :2]); f = 6; h, w = M.h // f, M.w // f
    red = lambda a: a[:h * f, :w * f].reshape(h, f, w, f, -1).mean((1, 3)); t = red(tem * 1.)[..., 0]; a = red(A * tem[..., None]) / np.maximum(t, 1e-6)[..., None]; u, v = red(M.u)[..., 0], red(M.v)[..., 0]
    ex = abs(ros.olhos[1][0] - ros.meio) * 1000; hw = ros.hw * 1000; cx, bw, lin = boca_mm(ros); bz = float(lin(0)); g = TRACO[ros.nome]
    fora = (np.hypot((np.abs(u) - ex) / (hw * 1.75), (v - 5) / 27) < 1) | (np.hypot(u / (bw + 10), (v - bz) / 15) < 1) | (np.hypot(u / (g['nariz'][1] + 5), (v - g['nariz'][0] - 3) / 12) < 1)
    if ros.nome in ('jorge', 'justino'): fora |= (v < g['nariz'][0] + 12) & ((v < g['nariz'][0]) | (np.abs(u) > 30))
    a = np.maximum(a, 1e-4); vale = (t > .98) & ~fora; med = np.median(a[vale], 0); tomq = lambda c: c / c.sum(-1, keepdims=True); vale &= (np.abs(tomq(a) - tomq(med)).sum(-1) < .10) & (np.abs(np.log(a.sum(-1) / med.sum())) < .30)
    vs = vale | vale[:, ::-1]; so = np.where((vale & vale[:, ::-1])[..., None], .5 * (a + a[:, ::-1]), np.where(vale[..., None], a, a[:, ::-1]))
    p = M.p * f; B, q1 = borra_so(so, vs * 1., 5 / p); B2, q2 = borra_so(so, vs * 1., 16 / p); k = suave(.05, .4, q1)[..., None]; B = B * k + B2 * (1 - k); k = suave(.002, .03, q2)[..., None]; B = borra(B * k + med * (1 - k), 3 / p)
    m = Mapa(p, M.u0, M.u0 + w * p, M.v0, M.v0 + h * p); return A, tem, m.le(B, M.u, M.v), med


def fios(M, s, semente, ang, comp=2.2, grosso=.16):
    """Ruído penteado: fios curtos na direção ang (graus)."""
    r = np.random.RandomState(semente); u, v = M.u[s], M.v[s]; a = np.radians(ang); x, y = u * np.cos(a) + v * np.sin(a), -u * np.sin(a) + v * np.cos(a); T = r.rand(512, 512); T = borra(np.tile(T, (1, 1)), .8); T = (T - T.mean()) / T.std()
    i, j = np.floor(y / grosso).astype(int), x / comp; k = np.floor(j).astype(int); f = j - k; f = f * f * (3 - 2 * f); return T[i % 512, k % 512] * (1 - f) + T[i % 512, (k + 1) % 512] * f


def sobrancelha(T, g):
    a, b, c, gr = g['sob']; x = np.linspace(a[0] - 2, c[0] + 2, 120); p = np.stack([x, np.where(x < b[0], a[1] + (b[1] - a[1]) * np.sin(np.pi / 2 * np.clip((x - a[0]) / (b[0] - a[0]), -.2, 1)), b[1] - (b[1] - c[1]) * (1 - np.cos(np.pi / 2 * np.clip((x - b[0]) / (c[0] - b[0]), 0, 1.1))))], 1)
    for lado in (1, -1):
        s = T.janela(*sorted((lado * (a[0] - 4), lado * (c[0] + 4))), min(a[1], c[1]) - 6, b[1] + 6); u, v = T.M.u[s] * lado, T.M.v[s]; cv = np.interp(u, p[:, 0], p[:, 1]); q = np.clip((u - a[0]) / (c[0] - a[0]), 0, 1)
        meia = gr / 2 * np.interp(q, (0, .10, .45, .70, .90, 1), (.55, .90, 1.0, .82, .42, .08)); fi = fios(T.M, s, 5, 62 - 40 * 1, 2.6, .20) if lado > 0 else fios(T.M, s, 5, 180 - 22, 2.6, .20); fi = fi * g['fios']
        d = np.abs(v - cv) - meia + fi * .20; ponta = suave(a[0] - .9, a[0] + .9, u + fi * .5) * suave(c[0] + .5, c[0] - .8, u); m = suave(.42, -.42, d) * ponta * np.interp(q, (0, .12, 1), (.72, .94, .96)); T.tinge(s, m * np.clip(1 - .16 * np.abs(fi), 0, 1), np.array(g['cor']), False)
        T.C[s] *= (1 + .10 * fi * m)[..., None]


def labios(T, ros, g):
    k = FORMA[ros.nome]; hc, hb = k['labio'][:2]; cx, bw, lin = boca_mm(ros); bz = float(lin(0)); s = T.janela(-bw - 8, bw + 8, bz - 18, bz + 14); u, v = T.M.u[s], T.M.v[s]; t = (u - cx) / bw; at = np.abs(t); f = v - lin(u); tc, tb, forca, brilho = g['boca']
    alto = hc * np.clip(1 - at ** 1.75, 0, 1) * (1 - .22 * np.exp(-(t / .13) ** 2)); fundo = hb * np.clip(1 - at ** 2.3, 0, 1) ** .92; e = .34; dentro = suave(1.02, .97, at)
    c = suave(alto + e, alto - e, f) * (f >= 0) * dentro * forca; b = suave(fundo + e, fundo - e, -f) * (f < 0) * dentro * forca
    T.tinge(s, c, tc); T.tinge(s, b, tb)
    luz = brilho * np.exp(-((-f - fundo * .42) / (fundo * .22 + .3)) ** 2) * suave(.72, .15, at) * (f < 0); T.C[s] += (luz * b)[..., None] * (1.0 - T.C[s])
    T.C[s] *= (1 - .16 * suave(2.2, 0, -f) * (f < 0) * b)[..., None]
    som = .17 * np.exp(-((-f - hb - 2.0) / 1.7) ** 2) * suave(.62, .1, at); T.C[s] *= 1 - som[..., None] * np.array([.8, 1, 1])
    esp = .34 + .30 * suave(.55, .95, at); m = suave(esp + .22, esp - .22, np.abs(f)) * suave(1.05, .99, at); T.tinge(s, .92 * m, (.36, .20, .20) if ros.nome != 'carmem' else (.42, .06, .08))
    T.mancha((bw + 1.2, float(lin(bw)) + .1), (1.9, 1.5), (.72, .60, .58), .42)


def nariz(T, ros, g):
    vb, w = g['nariz']; esc = w / 11.5; f = {'justino': .8, 'jorge': .85}.get(ros.nome, 1.)
    if ros.nome == 'cosme':
        T.mancha((0, vb - .6), (5.4, 1.9), (.80, .60, .56), .55, dois=False); T.risco(((2.0, vb - .2), (3.2, vb + .3), (4.2, vb + .1)), (.3, .75, .2), (.55, .36, .34), .75); T.mancha((0, vb + 6.0), (2.2, 1.7), (1.10, 1.10, 1.10), .75, dois=False); T.mancha((0, vb + 3), (8, 6), (1.02, .82, .78), .45, dois=False); return
    if ros.nome in ('matinta', 'carmem'):
        T.mancha((0, vb - 1.2), (w * .60, 2.1), (.80, .62, .60), .50, dois=False); T.risco(((w * .24, vb - .1), (w * .42, vb + .7), (w * .58, vb + .3)), (.25, .85, .2), (.48, .28, .28), .70); T.mancha((0, vb + 7.5), (2.2, 2.6), (1.09, 1.08, 1.06), .7, dois=False); T.mancha((w * .55, vb + 16), (2.2, 12), (.93, .84, .83), .22); return
    T.mancha((0, vb - 1.4), (w * .72, 2.7), (.76, .62, .62), .55, dois=False)
    T.risco(((w * .24, vb - .3), (w * .42, vb + 1.0), (w * .66, vb + .5)), (.35, 1.25 * f + .15, .3), (.38, .22, .22), .88)
    T.risco(((w * .84, vb + .8), (w * 1.0, vb + 3.6), (w * .90, vb + 7.2 * min(esc, 1.2))), (.25, .60, .12), (.52, .36, .35), .62)
    T.risco(((w * .10, vb - 1.5), (w * .22, vb - .9)), (.25, .4), (.62, .46, .45), .4)
    T.mancha((w * .62, vb + 15), (2.6, 13), (.90, .80, .79), .34); T.mancha((0, vb + 8), (2.6, 3.2), (1.09, 1.07, 1.05), .55, dois=False); T.mancha((0, vb + 26), (1.8, 12), (1.05, 1.05, 1.04), .45, dois=False)


def barba_rala(T, ros, g):
    """Jorge: barba curta e bem aparada, do lado do rosto ao queixo."""
    M = T.M; s = T.janela(-90, 90, V0, 0); u, v = np.abs(M.u[s]), M.v[s]; cx, bw, lin = boca_mm(ros); bz = float(lin(0)); vb = g['nariz'][0]
    linha = np.interp(u, (0, 14, 21, 26, 30, 36, 46, 56, 64, 74), (bz - 13.5, bz - 13, bz - 11, bz - 3, bz + 5.5, -63.5, -57, -46, -34, -22)); q = suave(2.4, -2.4, v - linha)
    q *= 1 - .92 * suave(1.12, .86, np.hypot(u / 8.6, (v - bz + 13.6) / 3.8)) * (u < 12)
    big = suave(1.2, -1.2, np.abs(v - (vb - 7.2 - .010 * u ** 2)) - 2.9) * suave(bw + 6, bw + 2, u) * (1 - .55 * np.exp(-(u / 1.7) ** 2))
    m = np.maximum(q, big * .92); fi = fios(M, s, 11, 90, 1.5, .17); m = m * (.80 + .055 * fi) * suave(100, 60, u); T.tinge(s, np.clip(m, 0, .93), (.15, .10, .085), False)


def barba_branca(T, cor):
    """Pai Justino: a barba grisalha que mor_face.py modela por cima da pele."""
    M = T.M; s = T.janela(-80, 80, V0, -15); u, v = M.u[s], M.v[s]; d = barba_forma(u, v); a = np.abs(u); fi = np.where(u >= 0, fios(M, s, 21, 90 - 0, 3.0, .24), fios(M, s, 21, 90, 3.0, .24)); mv = suave(-66, -60, v) * suave(34, 26, a)
    fb = np.where(u >= 0, fios(M, s, 23, -38, 3.0, .24), fios(M, s, 23, 218, 3.0, .24)); fi = fi * (1 - mv) + fb * mv; m = suave(-1.1, .1, d + .22 * fi) * suave(76, 66, a); tom = np.minimum(np.array(cor) * 1.13, .93) * (1 + .036 * fi - .13 * suave(4.5, 0, d) - .05 * suave(-100, -135, v))[..., None]; T.C[s] = T.C[s] * (1 - m[..., None]) + tom * m[..., None]


def rugas(T, ros, g):
    """Pai Justino: as marcas do tempo, finas e calmas, iguais dos dois lados."""
    ex = abs(ros.olhos[1][0] - ros.meio) * 1000; hw = ros.hw * 1000; vb, w = g['nariz']; L = (.50, .38, .36); K = (1.20, 1.17, 1.15)
    for v0, larg, f in ((33, 27, .60), (41, 33, .55), (49, 30, .45)):
        T.risco(((-larg, v0 - 2.6), (-larg * .55, v0 + .8), (0, v0 - .6), (larg * .55, v0 + .8), (larg, v0 - 2.6)), (.08, .55, .45, .55, .08), L, f, dois=False); T.risco(((-larg * .8, v0 - 3.0), (0, v0 - 2.2), (larg * .8, v0 - 3.0)), (.1, 1.4, .1), K, .20, .8, dois=False)
    for dv, a in ((3.6, 6.5), (.2, 1.6), (-3.2, -3.6)): T.risco(((ex + hw + 2.2, dv), (ex + hw + 6, dv + a * .35), (ex + hw + 10.5, dv + a)), (.15, .48, .08), L, .55)
    T.risco(((ex - hw * .9, -8.2), (ex - hw * .1, -12.4), (ex + hw * .85, -9.2)), (.10, .62, .10), L, .62); T.mancha((ex, -9.6), (hw * .8, 2.0), K, .30); T.risco(((ex - hw * .55, -13.4), (ex + hw * .2, -16.2), (ex + hw * 1.0, -13.6)), (.08, .42, .08), L, .40)
    T.risco(((w + 2.6, vb + 9), (w + 7.4, vb + 1.5), (w + 11.4, vb - 9), (w + 12.6, vb - 18)), (.15, .85, .75, .2), L, .72); T.mancha((w + 13.5, vb + 1), (4.2, 7), K, .28); T.risco(((41, -31), (45.5, -42), (45, -54)), (.08, .50, .10), L, .42)


def pinta(rec, F, uv, px, ros):
    """A metade nova da textura (LADO x LADO, linha 0 embaixo) e o quadriculado dela."""
    M = Mapa(1 / RES, U0, U0 + LADO / RES, V0, V0 + LADO / RES); A, tem, B, med = pele(rec, F, uv, px, ros, M); g = TRACO[ros.nome]; T = Tela(B.copy(), M)
    ex = abs(ros.olhos[1][0] - ros.meio) * 1000; hw, hh = ros.hw * 1000, ros.hh * 1000
    if g['rubor']: c, r, t, f = g['rubor']; T.mancha(c, r, t, f)
    T.mancha((ex - 2, hh * 1.5), (hw * 1.05, 5.0), (.88, .78, .78), .50); T.mancha((ex * .36, 6), (4.0, 9), (.88, .78, .78), .35)
    if ros.nome == 'jorge' and 'barba' not in g.get('sem', ()): barba_rala(T, ros, g)
    sem = g.get('sem', ())        # o que a pintura própria da pessoa (feicoes/<nome>.py) faz no lugar
    if 'nariz' not in sem: nariz(T, ros, g)
    if ros.nome == 'justino' and 'rugas' not in sem: rugas(T, ros, g)
    if 'labios' not in sem: labios(T, ros, g)
    if 'sobrancelha' not in sem: sobrancelha(T, g)
    import mor_face
    if hasattr(mor_face.FEICAO, 'pinta'): mor_face.FEICAO.pinta(T, ros, g)
    pelo = None
    if ros.nome == 'justino':
        c = rec['L'][F].mean(1); k = (rec['cor'].sum(1) > 1.2) & (c[:, 1] < -45) & (c[:, 1] > -130) & (np.abs(c[:, 0]) < 70); barba_branca(T, np.median(rec['cor'][k], 0)); pelo = suave(-1.4, -.6, barba_forma(M.u, M.v)) * suave(76, 66, np.abs(M.u))
    # na beirada, a pintura de antes: a face nova começa sem emenda
    f = 6; h, w = M.h // f, M.w // f; t = tem[:h * f, :w * f].reshape(h, f, w, f).mean((1, 3)); mi = Mapa(M.p * f, M.u0, M.u0 + w * f * M.p, M.v0, M.v0 + h * f * M.p); mm = suave(.80, .97, borra(t, 4.0 / (M.p * f))); mm = np.maximum(mm, suave(1.12, .95, np.hypot((np.abs(mi.u) - ex) / (hw * 1.8), (mi.v - 6) / 26))); mm = mi.le(mm, M.u, M.v)[..., None]; mm = mm if pelo is None else np.maximum(mm, pelo[..., None])
    # restos das sobrancelhas e dos cílios de antes, na beirada: pele
    esc_ = A.sum(-1) / (B.sum(-1) + 1e-6); zo = suave(-30, -22, M.v) * suave(48, 40, M.v) * (ros.nome != 'cosme'); lim = zo * np.maximum(suave(.93, .84, esc_), suave(1.10, 1.2, esc_)); lim = mi.le(borra(lim[::f, ::f][:h, :w], .8), M.u, M.v); lim = np.clip(lim * 1.8, 0, 1)[..., None]; A = np.where(tem[..., None], A * (1 - lim) + B * lim, A)
    # fora do que se via, a cor mais próxima
    q, p1 = borra_so(A[::f, ::f][:h, :w], tem[::f, ::f][:h, :w] * 1., 2.); fora = np.where(p1[..., None] > .01, q, B[::f, ::f][:h, :w]); A = np.where(tem[..., None], A, mi.le(fora, M.u, M.v)); return np.clip(A * (1 - mm) + T.C * mm, 0, 1), M, med
