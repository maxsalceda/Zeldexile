"""Pinta a tela de inventário: pedra do vale, bronze com gregas marajoaras, o sol da Guardiã e as onças da entrada.

Uso: python Tools/Inventario/pintar_moldura.py [-s pasta de saída] [inventario heroi vazios]   (sem nomes, pinta tudo)
Grava inventario.png, heroi.png e vazios.png em Resources/UI. Tudo nasce de um mapa de altura, então o relevo recebe luz
de verdade. As medidas estão em unidades da tela (as mesmas de GameHud.Gear.cs); mudou lá, muda aqui.
"""
import math, struct, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

RAIZ = Path(__file__).resolve().parents[2]
JOGO = RAIZ / 'Zeldexile/Assets/Zeldexile/Resources'
PEDIDO = sys.argv[1:]; SAIDA = JOGO / 'UI'
if PEDIDO[:1] == ['-s']: SAIDA, PEDIDO = Path(PEDIDO[1]), PEDIDO[2:]
S = 3  # pontos por unidade
ALTO, BOLSA, HEROI = 524, 488, 424
# ---- as mesmas caixas de GameHud.Gear.cs
CAIXAS = {'arma': (40, 62, 92, 150), 'segunda': (356, 62, 92, 150), 'arco': (147, 62, 44, 44), 'flechas': (297, 62, 44, 44),
          'elmo': (212, 50, 64, 64), 'peitoral': (206, 120, 76, 88), 'calca': (212, 214, 64, 74), 'luvas': (54, 226, 64, 64), 'botas': (370, 226, 64, 64)}
FRASCOS = ((148, 234, 34, 56), (306, 234, 34, 56))
GRADE, CELULA = (28, 308, 432, 180), 36
RETRATO, NUMEROS = (24, 50, 188, 440), (226, 50, 176, 440)
LUZ = np.array((-.46, -.66, .60)); LUZ = LUZ / np.linalg.norm(LUZ)
BRONZE, OURO = np.array((.50, .335, .17)), np.array((.86, .66, .36))
PEDRA, FUNDO = np.array((.150, .205, .225)), np.array((.075, .115, .135))


def malha(w, h):
    y, x = np.mgrid[0:h * S, 0:w * S].astype('f'); return (x + .5) / S, (y + .5) / S
def ruido(w, h, passo, seed, oitavas=4, cai=.55):
    rng = np.random.default_rng(seed); t = np.zeros((h * S, w * S), 'f')
    for o in range(oitavas):
        c = max(1., passo / 2 ** o); n = (int(w / c) + 4, int(h / c) + 4)
        g = Image.fromarray(rng.random((n[1], n[0])).astype('f'), 'F').resize((int(n[0] * c * S), int(n[1] * c * S)), Image.Resampling.BICUBIC)
        t += np.asarray(g, 'f')[:h * S, :w * S] * cai ** o
    lo, hi = np.percentile(t, (1, 99)); return np.clip((t - lo) / (hi - lo), 0, 1)
def caixa(x, y, r, raio=3.):
    cx, cy = r[0] + r[2] / 2, r[1] + r[3] / 2; qx, qy = np.abs(x - cx) - r[2] / 2 + raio, np.abs(y - cy) - r[3] / 2 + raio
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - raio
def chanfro(x, y, r, corte):
    """Caixa de cantos cortados."""
    cx, cy = r[0] + r[2] / 2, r[1] + r[3] / 2; qx, qy = np.abs(x - cx) - r[2] / 2, np.abs(y - cy) - r[3] / 2
    return np.maximum(np.maximum(qx, qy), (qx + qy + corte) * .7071)
def suave(d, a, b): t = np.clip((d - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def borra(a, r):
    """Três médias corridas em cada eixo: quase uma gaussiana."""
    k = max(1, round(r * S)); a = a.astype('f')
    for eixo in (0, 1):
        for _ in range(3):
            c = np.cumsum(np.pad(a, [(k + 1, k) if i == eixo else (0, 0) for i in (0, 1)], 'edge'), eixo, dtype='d'); n = a.shape[eixo]
            a = ((np.take(c, np.arange(2 * k + 1, 2 * k + 1 + n), eixo) - np.take(c, np.arange(n), eixo)) / (2 * k + 1)).astype('f')
    return a
def traco(w, h, desenha, k=3):
    im = Image.new('L', (w * S * k, h * S * k)); desenha(ImageDraw.Draw(im), S * k); return np.asarray(im.resize((w * S, h * S), Image.Resampling.LANCZOS), 'f') / 255


class Tela:
    def __init__(s, w, h, seed):
        s.w, s.h = w, h; s.x, s.y = malha(w, h); s.H = np.zeros_like(s.x); s.A = np.ones_like(s.x); s.M = np.zeros_like(s.x); s.O = np.zeros_like(s.x); s.C = np.empty(s.x.shape + (3,), 'f'); s.C[:] = PEDRA
        s.gr = ruido(w, h, 26, seed, 6, .62); s.fino = ruido(w, h, 2.2, seed + 1, 2); s.mancha = ruido(w, h, 90, seed + 2, 4)
        rach = np.abs(ruido(w, h, 60, seed + 3, 4) - .5); s.H += s.gr * 1.1 + s.fino * .22 - (1 - suave(rach, 0, .012)) * .8
        s.C *= (.72 + .5 * s.mancha + .16 * (s.fino - .5))[..., None]

    def cor(s, m, c, metal=0., ouro=0.):
        m = m[..., None]; s.C = s.C * (1 - m) + np.asarray(c) * m; s.M = s.M * (1 - m[..., 0]) + metal * m[..., 0]; s.O = s.O * (1 - m[..., 0]) + ouro * m[..., 0]
    def liso(s, m, h): s.H = s.H * (1 - m) + h * m

    def bronze(s, m, h, ouro=0.):
        s.liso(m, h); s.cor(m, BRONZE * (1 - ouro) + OURO * ouro, 1., ouro)
        s.H += m * (s.fino - .5) * .18 + m * (s.gr - .5) * .25

    def poco(s, r, fundo=4., aro=3.2, raio=3., ouro=.35):
        """Um espaço cavado na pedra com aro de bronze."""
        d = caixa(s.x, s.y, r, raio); m = 1 - suave(d, aro + .2, aro + .9)
        s.bronze(m, 1.2 + 1.6 * np.sqrt(np.clip(1 - ((d - aro * .5) / (aro * .56)) ** 2, 0, 1)), ouro)
        dentro = 1 - suave(d, -.6, .1); s.cor(dentro, FUNDO * (.8 + .5 * s.mancha)[..., None]); s.liso(dentro, -fundo + s.gr * .5 + s.fino * .12)
        s.liso(suave(d, -1.6, -.2) * dentro, -fundo * .55)

    def grega(s, faixa, alto=1.3, ouro=.6):
        """Ganchos que se encaixam, das urnas da ilha de Marajó, corridos por uma faixa (x, y, comprimento, largura, em pé)."""
        x0, y0, comp, larg, emp = faixa; n = max(1, round(comp / (larg * 1.7))); u = comp / n
        def risca(d, k):
            for i in range(n):
                for vira in (0, 1):
                    p = [(.02, 1), (.02, .10), (.44, .10), (.44, .66), (.20, .66), (.20, .40)]
                    q = [((i + (a if not vira else 1 - a)) * u, (b if not vira else 1 - b) * larg) for a, b in p]
                    q = [(x0 + b, y0 + a) if emp else (x0 + a, y0 + b) for a, b in q]
                    d.line([(a * k, b * k) for a, b in q], fill=255, width=max(1, round(larg * .125 * k)), joint='curve')
        m = traco(s.w, s.h, risca); s.H += m * alto; s.O = np.maximum(s.O, m * ouro); s.C = s.C * (1 - m[..., None] * ouro) + OURO * m[..., None] * ouro

    def sol(s, cx, cy, r, alto=2.6, raios=12, ouro=.85):
        """O sol da Guardiã, o mesmo dos pedestais do vale."""
        d, a = np.hypot(s.x - cx, s.y - cy), np.arctan2(s.y - cy, s.x - cx); dente = np.abs(((a * raios / (2 * math.pi)) % 1) - .5) * 2
        borda = r * (.70 + .30 * dente); m = 1 - suave(d - borda, -.5, .3); s.bronze(m, 2.2 + alto * np.clip((borda - d) / (r * .35), 0, 1), ouro)
        for ra, h in ((.52, -1.6), (.30, 1.9)): s.H += (1 - suave(np.abs(d - r * ra), r * .03, r * .09)) * h
        s.H += np.sqrt(np.clip(1 - (d / (r * .26)) ** 2, 0, 1)) * alto

    def moldura(s):
        """Aro de fora: chanfro, canal com a grega e filete por dentro, com um sol em cada canto."""
        w, h = s.w, s.h; d = -chanfro(s.x, s.y, (1.5, 1.5, w - 3, h - 3), 15.)  # para dentro é positivo
        s.A = suave(d, 0, .5); m = 1 - suave(d, 15.5, 16.1)
        perfil = np.interp(d, [0, 2.2, 3.4, 4.2, 11.6, 12.4, 13.6, 15.2, 16], [0, 4.6, 4.8, 2.6, 2.6, 4.3, 4.6, 3.0, 0]); s.bronze(m, perfil)
        s.cor(m * suave(d, 3.6, 4.2) * (1 - suave(d, 11.6, 12.2)), np.array((.085, .16, .165)), .35)
        for f in ((26, 5.4, w - 52, 5.2, 0), (26, h - 10.6, w - 52, 5.2, 0), (5.4, 26, h - 52, 5.2, 1), (w - 10.6, 26, h - 52, 5.2, 1)): s.grega(f)
        for cx in (17.5, w - 17.5):
            for cy in (17.5, h - 17.5):
                b = np.hypot(s.x - cx, s.y - cy); s.bronze(1 - suave(b, 13.2, 13.8), np.interp(b, [0, 10.4, 11.4, 12.6, 13.8], [2.4, 2.4, 5.6, 5.6, 2.2]), .15); s.cor(1 - suave(b, 10.0, 10.6), np.array((.075, .15, .155)), .3); s.sol(cx, cy, 9.4)

    def placa(s, cx, y0, y1, meia):
        """A placa do título, de pontas recortadas."""
        r = (cx - meia, y0, 2 * meia, y1 - y0); meio = (y0 + y1) / 2
        for lado in (-1, 1):
            px = cx + lado * (meia + 9); m = 1 - suave(np.abs(s.x - px) + np.abs(s.y - meio) - 15, -.5, .4); s.bronze(m, 2.6 + np.clip(15 - np.abs(s.x - px) - np.abs(s.y - meio), 0, 3.5), .2)
        d = chanfro(s.x, s.y, r, 9.); m = 1 - suave(d, -.4, .3); s.bronze(m, 4.8 + np.interp(-d, [0, 1.8, 3.4, 4.2], [0, 3.4, 3.4, 2.0]), .62)
        dentro = 1 - suave(d, -4.6, -4.0); s.cor(dentro, np.array((.070, .125, .135)), .15); s.liso(dentro, 5.2 + s.gr * .5)
        for lado in (-1, 1): s.sol(cx + lado * (meia + 9), meio, 7.6, 2.0)

    def luz(s):
        gy, gx = np.gradient(s.H * S); f = .62; n = np.stack([-gx * f, -gy * f, np.ones_like(gx)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
        ao = np.ones_like(s.H)
        for r, k in ((1.2, .16), (3.5, .085), (9., .035)): ao -= np.clip(borra(s.H, r) - s.H, 0, 6) * k
        ao = np.clip(ao, .16, 1); dif = np.clip(n @ LUZ, 0, 1); meio = LUZ + (0, 0, 1); meio = meio / np.linalg.norm(meio); esp = np.clip(n @ meio, 0, 1)
        pedra = s.C * (.42 + 1.05 * dif)[..., None] + (.10 * esp ** 24)[..., None] * np.array((.75, .95, 1.))
        ceu = n[..., 1] * -.75 + n[..., 0] * -.45; faixa = np.interp(ceu, [-1, -.45, -.1, .12, .42, .75, 1], [.16, .30, .50, .78, 1.18, 1.62, 1.35])
        met = s.C * faixa[..., None] * (1 + .25 * s.O[..., None]) + (.55 * esp ** 46 * (.4 + .6 * s.O))[..., None] * np.array((1., .86, .60))
        verd = np.clip((.62 - ao) * 1.5, 0, .5)[..., None] * s.M[..., None]; met = met * (1 - verd) + np.array((.07, .21, .20)) * verd  # azinhavre no fundo
        c = (pedra * (1 - s.M[..., None]) + met * s.M[..., None]) * ao[..., None]; return c

    def grava(s, nome, c):
        im = np.concatenate([np.clip(c, 0, 1) ** (1 / 1.12), s.A[..., None]], -1); Image.fromarray((im * 255).round().astype('uint8'), 'RGBA').save(SAIDA / nome, optimize=True); print(nome, im.shape)


def estatua(nome, alto, giro, piso, k=2):
    """Desenha uma escultura do vale (Resources/World/Esculturas) sem o pedestal, que acaba em piso, com a mesma luz: cor e alfa."""
    b = (JOGO / f'World/Esculturas/{nome}.bytes').read_bytes(); nv, ni = struct.unpack_from('<ii', b); o = 8
    P = np.frombuffer(b, '<f4', nv * 3, o).reshape(-1, 3).astype(float); o += nv * 12; N = np.frombuffer(b, 'i1', nv * 3, o).reshape(-1, 3) / 127.; o += nv * 3
    C = np.frombuffer(b, 'u1', nv * 4, o).reshape(-1, 4) / 255.; o += nv * 4; T = np.frombuffer(b, '<u2', ni, o).reshape(-1, 3)
    T = T[P[T][:, :, 1].max(1) > piso]; u, T = np.unique(T, return_inverse=True); T = T.reshape(-1, 3); P, N, C = P[u], N[u], C[u]
    a, e = math.radians(giro), math.radians(7); R = np.array(((math.cos(a), 0, math.sin(a)), (0, 1, 0), (-math.sin(a), 0, math.cos(a)))); E = np.array(((1, 0, 0), (0, math.cos(e), -math.sin(e)), (0, math.sin(e), math.cos(e))))
    M = E @ R; P, N = P @ M.T, N @ M.T; q = np.stack([P[:, 0], -P[:, 1], P[:, 2]], 1); n = np.stack([N[:, 0], -N[:, 1], N[:, 2]], 1); q -= q.min(0); f = alto * S * k / q[:, 1].max(); q *= f
    w, h = int(q[:, 0].max()) + 3, int(q[:, 1].max()) + 3; Z = np.full((h, w), -1e9); I = np.zeros((h, w, 7))
    for t in T:
        a, b_, c = q[t]; x0, x1, y0, y1 = int(min(a[0], b_[0], c[0])), int(max(a[0], b_[0], c[0])) + 1, int(min(a[1], b_[1], c[1])), int(max(a[1], b_[1], c[1])) + 1
        ar = (b_[0] - a[0]) * (c[1] - a[1]) - (b_[1] - a[1]) * (c[0] - a[0])
        if abs(ar) < 1e-9: continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5); u = ((b_[0] - X) * (c[1] - Y) - (b_[1] - Y) * (c[0] - X)) / ar; v = ((c[0] - X) * (a[1] - Y) - (c[1] - Y) * (a[0] - X)) / ar; g = 1 - u - v
        ok = (u >= -.001) & (v >= -.001) & (g >= -.001); z = u * a[2] + v * b_[2] + g * c[2]; sub = Z[y0:y1 + 1, x0:x1 + 1]; ok = ok[:sub.shape[0], :sub.shape[1]]; z = z[:sub.shape[0], :sub.shape[1]]; ok &= z > sub
        if not ok.any(): continue
        u, v, g = (m[:sub.shape[0], :sub.shape[1]][ok][:, None] for m in (u, v, g)); sub[ok] = z[ok]; I[y0:y1 + 1, x0:x1 + 1][ok] = np.concatenate([u * n[t[0]] + v * n[t[1]] + g * n[t[2]], u * C[t[0]] + v * C[t[1]] + g * C[t[2]]], 1)
    al = (Z > -1e8).astype(float); nn = I[..., :3] / np.maximum(np.linalg.norm(I[..., :3], axis=-1, keepdims=True), 1e-6); cor, met = I[..., 3:6], np.clip(I[..., 6] * 2.5, 0, 1)[..., None]
    dif = np.clip(nn @ LUZ, 0, 1)[..., None]; bor = np.clip(1 - nn[..., 2], 0, 1)[..., None] ** 3
    cinza = cor.mean(-1, keepdims=True); base = cinza * np.array((.54, .61, .59)) * (1 - met) + cor * 1.5 * met; c = base * (.17 + 1.12 * dif) + bor * .06 * np.array((.6, .9, 1.))
    im = np.concatenate([c, al[..., None]], -1); im[..., :3] *= al[..., None]; return np.asarray(Image.fromarray((np.clip(im, 0, 1) * 255).astype('uint8'), 'RGBA').resize((w // k, h // k), Image.Resampling.BOX), 'f') / 255


def cola(c, st, x, y, sombra=.55):
    """Pousa a estátua (cor já multiplicada pelo alfa) com a base em y e o centro em x, com sombra para a direita."""
    h, w = st.shape[:2]; x0, y0 = round(x * S - w / 2), round(y * S - h); al = np.zeros(c.shape[:2], 'f'); al[y0:y0 + h, x0:x0 + w] = st[..., 3]
    s = np.roll(borra(al, 2.6), (4 * S, 3 * S), (0, 1)); c = c * (1 - s * sombra)[..., None]; c[y0:y0 + h, x0:x0 + w] = c[y0:y0 + h, x0:x0 + w] * (1 - st[..., 3:]) + st[..., :3]; return c


def inventario():
    t = Tela(BOLSA, ALTO, 5); cx, cy = 244., 164.
    # Nicho do corpo: pedra rebaixada com os raios do sol abrindo por trás do peitoral.
    d = caixa(t.x, t.y, (24, 44, 440, 254), 6.); dentro = 1 - suave(d, -1.2, .2); t.H -= dentro * 2.2; t.cor(dentro * .55, PEDRA * .62)
    a = np.arctan2(t.y - cy, t.x - cx); r = np.hypot(t.x - cx, t.y - cy); raio = np.abs(((a * 24 / (2 * math.pi)) % 1) - .5) * 2
    t.H += dentro * suave(raio, .42, .58) * 1.1 * suave(r, 52, 70) * (1 - suave(r, 190, 260)); m = 1 - suave(np.abs(r - 62), .8, 1.8); t.H += m * 1.6 * dentro
    t.moldura()
    for f in ((28, 298.2, 432, 5.4, 0),): t.bronze(1 - suave(caixa(t.x, t.y, (24, 296, 440, 9.6), 1.5), -.2, .4), 1.6); t.cor(1 - suave(caixa(t.x, t.y, (25.6, 297.6, 436.8, 6.4), 1.), -.2, .4), np.array((.085, .16, .165)), .35); t.grega(f, 1.2)
    # Pedestais das onças
    for lado in (-1, 1):
        px = cx + lado * 75; m = 1 - suave(caixa(t.x, t.y, (px - 33, 217, 66, 10), 1.5), -.3, .4); t.liso(m, 4.2 + t.gr * .7); t.cor(m, PEDRA * 1.25)
    for r in CAIXAS.values(): t.poco(r, 4. if r[2] > 50 else 3.2, 3.4 if r[2] > 50 else 2.6)
    for r in FRASCOS: t.poco(r, 3.2, 2.6, 8.)
    # Mochila: um só poço com as divisões de couro costurado entre as células.
    t.poco((GRADE[0] - 1, GRADE[1] - 1, GRADE[2] + 2, GRADE[3] + 2), 3.4, 3.2, 2.)
    gx, gy = (t.x - GRADE[0]) / CELULA, (t.y - GRADE[1]) / CELULA; dentro = 1 - suave(caixa(t.x, t.y, GRADE, 1.), -.8, 0)
    e = np.minimum(np.abs(gx - np.round(gx)), np.abs(gy - np.round(gy))) * CELULA; m = (1 - suave(e, .7, 1.5)) * dentro; t.H += m * 2.0; t.cor(m * .8, np.array((.27, .22, .15)), .35)
    no = np.hypot(gx - np.round(gx), gy - np.round(gy)) * CELULA; m = (1 - suave(no, 1.5, 2.3)) * dentro; t.bronze(m, 1.0 + np.sqrt(np.clip(1 - (no / 2.4) ** 2, 0, 1)) * 1.6, .5)
    t.placa(cx, 5, 39, 84); c = t.luz()
    onca = estatua('onca', 98, -34, .70)
    c = cola(c, onca, cx - 75, 221); c = cola(c, onca[:, ::-1], cx + 75, 221)
    t.grava('inventario.png', c)


def heroi():
    t = Tela(HEROI, ALTO, 17); t.moldura(); x, y, w, h = RETRATO; t.poco(RETRATO, 5., 3.6, 4.)
    # A coluna de números fica numa laje lisa, para a leitura.
    d = caixa(t.x, t.y, NUMEROS, 4.); m = 1 - suave(d, -.6, .2); t.liso(m, -1.6 + t.gr * .35); t.cor(m * .75, FUNDO * 1.05); t.H += (1 - suave(np.abs(d - .4), .5, 1.1)) * 1.4
    t.placa(HEROI / 2, 5, 39, 84); c = t.luz()
    # O poço do retrato é vazado: o herói aparece por baixo, e daqui só fica a sombra das bordas.
    d = caixa(t.x, t.y, RETRATO, 4.); dentro = 1 - suave(d, -.9, -.2); s = np.clip(np.exp(d / 7.) * .78 + suave(t.y, y + h - 90, y + h) * .34 + suave(-t.x + x + 26, 0, 26) * .10, 0, .92)
    c = c * (1 - dentro)[..., None] + np.array((.018, .032, .040)) * dentro[..., None]; t.A = t.A * (1 - dentro) + s * dentro; t.grava('heroi.png', c)


def vazios():
    """Oito desenhos entalhados de 128 x 192 (2 linhas de 5): o que cada espaço espera."""
    k, cw, ch = 4, 128, 192; folha = Image.new('RGBA', (cw * 5, ch * 2))
    def polig(d, *ps):
        for p in ps: d.polygon([(a * k, b * k) for a, b in p], fill=255)
    def linha(d, p, w): d.line([(a * k, b * k) for a, b in p], fill=255, width=round(w * k), joint='curve')
    def apaga(d, p, w): d.line([(a * k, b * k) for a, b in p], fill=0, width=round(w * k), joint='curve')
    def bola(d, x, y, r, c=255, ry=None): d.ellipse([(x - r) * k, (y - (ry or r)) * k, (x + r) * k, (y + (ry or r)) * k], fill=c)
    def espada(d): polig(d, [(64, 6), (74, 24), (72, 126), (56, 126), (54, 24)], [(32, 126), (96, 126), (100, 138), (28, 138)], [(58, 138), (70, 138), (69, 170), (59, 170)]); bola(d, 64, 177, 9); apaga(d, [(64, 26), (64, 122)], 2.4)
    def segunda(d):
        polig(d, [(20, 40), (64, 26), (108, 40), (106, 96), (92, 130), (64, 156), (36, 130), (22, 96)]); apaga(d, [(31, 49), (64, 38), (97, 49), (95, 93), (84, 122), (64, 142), (44, 122), (33, 93), (31, 49)], 3)
        bola(d, 64, 88, 15, 0); bola(d, 64, 88, 10); [apaga(d, [(64 + 20 * math.cos(a), 88 + 20 * math.sin(a)), (64 + 29 * math.cos(a), 88 + 29 * math.sin(a))], 4) for a in np.arange(8) * math.pi / 4]
    def arco(d):
        p = [(44 + 46 * math.sin(t * math.pi) ** .8, 40 + 112 * t) for t in np.linspace(0, 1, 40)]; linha(d, p, 9); linha(d, [(44, 38), (44, 154)], 2.6); linha(d, [(20, 96), (104, 96)], 4); polig(d, [(100, 86), (118, 96), (100, 106)])
    def flechas(d):
        for dx, dy in ((-24, 8), (0, 0), (24, 8)): linha(d, [(64 + dx, 58 + dy), (64 + dx * .5, 146)], 4.5); polig(d, [(64 + dx, 36 + dy), (73 + dx, 60 + dy), (55 + dx, 60 + dy)]); polig(d, [(64 + dx * .5, 128), (73 + dx * .5, 138), (73 + dx * .5, 158), (64 + dx * .5, 148), (55 + dx * .5, 158), (55 + dx * .5, 138)])
    def elmo(d): d.pieslice([24 * k, 40 * k, 104 * k, 132 * k], 180, 360, fill=255); polig(d, [(24, 84), (104, 84), (104, 122), (90, 142), (76, 146), (72, 112), (56, 112), (52, 146), (38, 142), (24, 122)]); apaga(d, [(24, 92), (104, 92)], 3.4); apaga(d, [(64, 42), (64, 88)], 3); polig(d, [(60, 24), (68, 24), (70, 44), (58, 44)])
    def peitoral(d): polig(d, [(34, 40), (50, 34), (56, 46), (72, 46), (78, 34), (94, 40), (118, 60), (108, 88), (96, 82), (98, 152), (64, 162), (30, 152), (32, 82), (20, 88), (10, 60)]); apaga(d, [(64, 50), (64, 156)], 3); apaga(d, [(34, 122), (94, 122)], 4); apaga(d, [(40, 62), (60, 82)], 2.6); apaga(d, [(88, 62), (68, 82)], 2.6)
    def calca(d): polig(d, [(34, 30), (94, 30), (104, 164), (72, 164), (64, 78), (56, 164), (24, 164)]); apaga(d, [(32, 46), (96, 46)], 3.6); apaga(d, [(26, 146), (57, 146)], 3); apaga(d, [(71, 146), (102, 146)], 3); bola(d, 64, 38, 5, 0)
    def luvas(d):
        polig(d, [(42, 148), (38, 104), (30, 92), (88, 92), (86, 148)]); [linha(d, [(38 + i * 14.5, 98), (36 + i * 15.6, 58 - (8 if i in (1, 2) else 0))], 13) for i in range(4)]; linha(d, [(84, 108), (106, 80)], 13)
        [bola(d, 36 + i * 15.6, 57 - (8 if i in (1, 2) else 0), 6.4) for i in range(4)]; bola(d, 106.5, 79.5, 6.4); apaga(d, [(38, 128), (90, 128)], 3.6)
    def botas(d):
        for dx in (0, 46): polig(d, [(16 + dx, 40), (46 + dx, 40), (46 + dx, 112), (66 + dx, 128), (68 + dx, 146), (16 + dx, 146)])
        for dx in (0, 46): apaga(d, [(12 + dx, 54), (48 + dx, 54)], 3.4); apaga(d, [(14 + dx, 137), (70 + dx, 137)], 3)
        apaga(d, [(64, 38), (64, 112), (70, 118), (70, 150)], 3)
    for i, f in enumerate((elmo, peitoral, calca, luvas, botas, espada, segunda, arco, flechas)):
        im = Image.new('L', (cw * k, ch * k)); f(ImageDraw.Draw(im)); m = np.asarray(im.resize((cw, ch), Image.Resampling.LANCZOS), 'f') / 255
        h = -np.asarray(Image.fromarray(m * 255).convert('L').filter(ImageFilter.GaussianBlur(1.6)), 'f') / 255 * 5; gy, gx = np.gradient(h); l = np.clip((gx * .46 + gy * .66) * -.55, -1, 1)
        claro = np.clip(l, 0, 1) * .75; escuro = np.clip(-l, 0, 1) * .8; al = np.clip(m * .26 + claro * .8 + escuro, 0, 1); tom = (np.array((.36, .52, .54))[None, None] * (m * .26)[..., None] + np.array((.80, .82, .72)) * (claro * .8)[..., None]) / np.maximum(al, 1e-4)[..., None]
        folha.paste(Image.fromarray((np.clip(np.concatenate([tom, al[..., None]], -1), 0, 1) * 255).astype('uint8'), 'RGBA'), (i % 5 * cw, i // 5 * ch))
    folha.save(SAIDA / 'vazios.png', optimize=True)


SAIDA.mkdir(parents=True, exist_ok=True)
for pinta in (inventario, heroi, vazios):
    if not PEDIDO or pinta.__name__ in PEDIDO: pinta()
