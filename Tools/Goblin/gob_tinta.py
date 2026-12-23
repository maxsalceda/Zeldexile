"""Pintura do goblin: cada texel conhece posição 3D, normal, peça e coordenada local; a cor sai daí (sRGB 0..1).
Alfa: 1 = brilho próprio (olhos, veios da ferrugem), 0,5 = pele (recebe a cor do tier), 0 = resto."""
import numpy as np
import gob_sdf as G
from gob_sdf import V, unit, HEAD


def h3(i):
    i = i.astype(np.int64); n = (i[..., 0] * 73856093) ^ (i[..., 1] * 19349663) ^ (i[..., 2] * 83492791)
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7fffffff; return ((n ^ (n >> 16)) & 0xffff) / 65535.


def ru(p, f, s=0.):
    q = p * f + s * 17.3; i = np.floor(q); t = q - i; t = t * t * (3 - 2 * t); o = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                o = o + (h3(i + np.array([a, b, c])) * (t[..., 0] if a else 1 - t[..., 0]) * (t[..., 1] if b else 1 - t[..., 1])
                         * (t[..., 2] if c else 1 - t[..., 2]))
    return o


def fbm(p, f, s=0., o=3): return sum(ru(p, f * 2 ** k, s + k) * .5 ** k for k in range(o)) / sum(.5 ** k for k in range(o))
def sm(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, t): t = np.asarray(t, float); t = t[..., None] if t.ndim else t; return a + (np.asarray(b, float) - a) * t
def cheio(P, *c): return np.tile(V(*c), (len(P), 1))


def celulas(p, f, s=0.):
    q = p * f + s; i = np.floor(q); d1 = np.full(len(p), 9.); d2 = d1.copy(); cid = np.zeros(len(p))
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            for c in (-1, 0, 1):
                k = i + np.array([a, b, c]); o = np.stack([h3(k), h3(k + 57), h3(k + 131)], 1); d = np.linalg.norm(k + o - q, axis=1); m = d < d1
                d2 = np.where(m, d1, np.minimum(d2, d)); cid = np.where(m, h3(k + 211), cid); d1 = np.where(m, d, d1)
    return d1, d2, cid


TRACO = V(.120, .075, .070)


def pintar(P, N, part, a, b, seed, ao, perto):
    """perto: distância até a outra peça mais próxima; ali vai o traço de contato."""
    C = np.zeros((len(P), 3)); A = np.zeros(len(P))
    F = {0: pele, 1: olho, 3: dente, 4: ourico, 5: crina, 6: pinha, 7: folha, 8: cipo, 9: pano, 10: linho, 11: couro, 12: garra, 13: ferrugem, 14: broto, 15: lingua}
    for k in np.unique(part):
        m = part == k; c, al = F[int(k)](P[m], N[m], a[m], b[m], seed[m], ao[m]); C[m] = c; A[m] = al
    # oclusão pintada em degraus suaves, como guache: escurece e esfria
    s = .55 * sm(ao, .25, .95) + .25 * sm(ao, .40, .55) + .20 * sm(ao, .62, .74); esc = C * np.array([.50, .46, .56])
    C = np.where((A < .9)[:, None], mix(esc, C, s), C)
    solta = np.isin(part, (1, 3, 5, 15)) | ((part == 0) & (seed > .4))
    fora = part > 0
    if fora.any(): perto = perto.copy(); perto[fora] = np.abs(G.body_full(P[fora]))
    tr = (1 - sm(perto, .0012, .0034)) * ~solta * .80
    return np.clip(mix(C, TRACO, tr), 0, 1), A


def pele(P, N, a, b, seed, ao):
    n = len(P); p = P.copy(); p[:, 0] = np.abs(p[:, 0]); h = p - HEAD; x = p[:, 0]
    barr = V(.790, .740, .430); big = fbm(P, 9, 1); mid = fbm(P, 28, 2); fin = fbm(P, 85, 3)
    tr = np.exp(-np.maximum(G.torso(p), 0) / .012); lim = G.limbs(p)
    braco = np.exp(-np.maximum(lim[0], 0) / .010); per = np.exp(-np.maximum(lim[1], 0) / .010)
    back = sm(N[:, 1] + .35 * N[:, 2] + (big - .5) * .7, -.10, .75); c = mix(cheio(P, .565, .590, .235), V(.335, .430, .205), back * .85)
    front = sm(-N[:, 1] + (mid - .5) * .35, .25, .80) * tr * (1 - np.maximum(braco, per) * .9) * sm(p[:, 2], .46, .54)
    c = mix(c, barr, front * (1 - sm(p[:, 2], .76, .84)) * (1 - sm(x, .07, .13)) * .85)
    cara = sm(p[:, 2], .86, .93); c = mix(c, barr, cara * sm(-h[:, 2], .105, .155) * sm(-h[:, 1], .02, .10) * .65)
    c = mix(c, V(.700, .690, .330), cara * sm(N[:, 2], .35, .9) * sm(-h[:, 1], .08, .13) * .5)
    # rubores: focinho, maçãs, cotovelos, joelhos, nós dos dedos, ponta das orelhas
    def bola(o, r): return np.exp(-(np.linalg.norm(p - o, axis=1) / r) ** 2)
    es, ew, _, _ = G.ear_local(p); ore = np.exp(-np.maximum(G.ear(p), 0) / .006) * sm(es, .02, .12)
    r = (.85 * bola(HEAD + V(0, -.222, -.044), .040) + .55 * bola(HEAD + V(.122, -.120, -.066), .034)
         + .45 * bola(G.ELBOW + V(0, .03, 0), .035) + .50 * bola(G.KNEE + V(0, -.03, 0), .035))
    for i in range(4): q = G.finger_chain(i); r = r + .50 * bola(q[1], .013) + .40 * bola(q[2], .011) + .45 * bola(q[3], .016)
    for t in G.TOES: r = r + .5 * bola(t, .020)
    c = mix(c, V(.760, .420, .270), np.clip(r + ore * (.30 + .5 * sm(es, .55, 1.)), 0, .85) * (.75 + .5 * mid))
    # dentro da orelha: concha terracota com nervuras
    u = (ew - .012 + .05 * es * es) / np.maximum(G.ear_shape(es), .004)
    conch = sm(-N[:, 1], -.05, .45) * ore * (1 - sm(np.abs(u), .55, .86)) * (1 - sm(es, .70, .97))
    c = mix(c, V(.770, .395, .270), conch * .85); c = mix(c, V(.480, .200, .180), conch * sm(.40 - es, 0, .4) * .8)
    nerv = np.minimum(np.abs(u - .18 - .3 * es), np.abs(u + .22 + .25 * es)); c = mix(c, V(.560, .250, .190), conch * (1 - sm(nerv, .015, .065)) * .6)
    c = mix(c, V(.28, .26, .14), ore * sm(np.abs(u), .86, .99) * .5)
    # manchas de sapo nas costas, ombros e testa
    d1, _, cid = celulas(P + (mid[:, None] - .5) * .012, 26.); zona = np.clip(back * 1.1 + cara * sm(h[:, 2], .03, .10) * .7, 0, 1) * (cid > .42)
    c = mix(c, V(.245, .330, .165), (1 - sm(d1, .20 + .20 * cid, .26 + .20 * cid)) * zona * .78)
    c = mix(c, V(.660, .640, .300), (1 - sm(np.abs(d1 - .30 - .20 * cid), .0, .05)) * zona * .28)
    c = c * (1 + (mid - .5) * .16 + (fin - .5) * .09)[:, None]
    # volumes pintados: mãos, pés e membros mais fundos; luz nas quinas; traço a nanquim nos vincos do próprio relevo
    cv = G.curva(P) * (seed < .4) * (1 - cara * sm(h[:, 2], -.01, .01) * (1 - sm(x, .004, .009))); ponta = np.maximum(sm((p - G.ELBOW) @ unit(G.WRIST - G.ELBOW), .0, .20) * braco, sm(-p[:, 2], -.30, -.08) * per)
    c = mix(c, c * V(.80, .86, .88), ponta * .8)
    c = mix(c, c * 1.16 + V(.035, .035, .010), sm(cv, 95, 190) * .55 * (1 - ore))
    c = mix(c, c * V(.70, .64, .66), sm(-cv, 8, 70) * .75 * (1 - ore * .7))
    c = mix(c, TRACO, sm(-cv, 95, 190) * .88 * (1 - ore * .8) * (1 - .6 * per * (p[:, 2] < .13) * (p[:, 1] > -.10)))
    c = mix(c, TRACO, (1 - sm(np.hypot(x / .0085, (p[:, 2] - .590) / .0125), .75, 1.05)) * tr * (1 - np.maximum(braco, per)) * .85)
    # boca, cantos, narinas, cova dos olhos
    z = h[:, 2] - G.mouth(np.minimum(x, .13)); fre = sm(-h[:, 1], .05, .07) * cara
    dentro = cara * sm(-h[:, 1], .030, .045) * sm(-G.head(p, False), .0035, .0065) * (np.abs(z) < .035) * (x < .126); c = mix(c, V(.235, .060, .070), dentro)
    c = mix(c, V(.520, .330, .200), fre * (1 - sm(np.abs(np.abs(z) - .015), .004, .012)) * (x < .135) * .55 * (1 - dentro))
    c = mix(c, V(.30, .16, .10), fre * (1 - sm(np.hypot((x - .132) / 1.2, h[:, 2] - G.mouth(.128)), .004, .015)) * .75)
    e = np.linalg.norm(p - G.EYE, axis=1)
    c = mix(c, V(.265, .190, .130), cara * (1 - sm(e, G.EYE_R + .004, G.EYE_R + .020)) * sm(-N[:, 1], .0, .4) * .80 * (seed < .4))
    c = mix(c, V(.170, .060, .050), (seed > .4) * (1 - sm(a, .150, .185)) * (1 - .75 * sm(np.maximum(b - .95, -b - 1.0), 0, .18)) * .9)  # borda da pálpebra
    c = mix(c, V(.17, .06, .05), cara * (G.ell(h, V(.020, -.236, -.052), V(.0115, .020, .0088)) < .0015))
    # sardas, terra nos pés e nas mãos
    f1, _, fid = celulas(P, 95.)
    c = mix(c, V(.36, .27, .13), (1 - sm(f1, .16, .24)) * (fid > .55) * cara * sm(-h[:, 1], .07, .12) * sm(-np.abs(h[:, 2] + .045), -.035, -.015) * .65)
    c = mix(c, V(.330, .225, .140), (1 - sm(p[:, 2] + (mid - .5) * .06, .015, .085)) * .62)
    c = mix(c, V(.36, .26, .15), sm((p - G.WRIST) @ G.HD, .06, .16) * braco * .35)
    # ferrugem lunar no antebraço direito: crosta em placas com veios de prata
    eixo = G.WRIST - G.ELBOW; t = ((p - G.ELBOW) @ eixo) / (eixo @ eixo); re = (P[:, 0] < 0) * np.exp(-np.maximum(lim[0], 0) / .008)
    k = re * sm(t + (big - .5) * .7 + (mid - .5) * .35, -.10, .10) * (1 - sm(t + (big - .5) * .6, 1.02, 1.30))
    d1, d2, cid = celulas(P, 58., 3.); fer = mix(cheio(P, .520, .170, .105), V(.700, .300, .150), cid); fer = mix(fer, V(.300, .085, .080), 1 - sm(d2 - d1, .05, .16))
    g1, g2, _ = celulas(P + (mid[:, None] - .5) * .02, 15., 9.); ve = 1 - sm(g2 - g1, .018, .050); fer = mix(fer, V(.86, .90, .95), ve * .95)
    kk = sm(k, .35, .60); c = mix(c, V(.33, .12, .09), sm(k, .12, .35) * .7); c = mix(c, fer, kk)
    return c, np.where(kk > .5, np.where(ve > .6, .80, 0.), .5)


def olho(P, N, a, b, seed, ao):
    s = np.sign(seed); um = np.ones(len(s)); d = (P - G.EYE * np.stack([s, um, um], 1)) / G.EYE_R
    g = np.stack([s * -.10, -um, -.04 * um], 1); g /= np.linalg.norm(g, axis=1, keepdims=True)
    x = d[:, 0] - g[:, 0]; z = d[:, 2] - g[:, 2]; r = np.linalg.norm(d - g, axis=1); an = np.arctan2(z, x)
    c = mix(cheio(P, .935, .870, .660), V(.800, .600, .400), sm(r, .80, 1.25)); iris = 1 - sm(r, .63, .66); fib = .5 + .5 * np.sin(an * 26 + 3 * np.sin(an * 7))
    i = mix(cheio(P, 1., .80, .22), V(.93, .40, .06), sm(r + .10 * fib, .22, .62)); i = mix(i, V(1., .93, .50), (1 - sm(np.hypot(x, z + .30), .08, .36)) * .75)
    c = mix(c, i, iris); anel = sm(r, .55, .61) * (1 - sm(r, .67, .71)); c = mix(c, V(.23, .08, .04), anel)
    pu = (1 - sm(np.abs(x) / (.145 * np.sqrt(np.clip(1 - (z / .50) ** 2, 0, 1)) + 1e-4), .85, 1.1)) * (np.abs(z) < .5); c = mix(c, V(.07, .03, .04), pu)
    br = 1 - sm(np.hypot(x + .20, z - .27), .105, .135); br2 = 1 - sm(np.hypot(x - .20, z + .22), .045, .065); c = mix(c, V(1., 1., .96), np.maximum(br, br2 * .8))
    c = c * (1 - .50 * sm(d[:, 2], .20, .62) * (1 - br))[:, None]
    return c, np.where((iris > .5) & (pu < .5) & (anel < .5), 1., 0.)


def lingua(P, N, a, b, seed, ao):
    c = mix(cheio(P, .600, .215, .215), V(.830, .420, .385), sm(N[:, 2] + .6 * a, .4, 1.3)); return c, 0.


def dente(P, N, a, b, seed, ao):
    return mix(cheio(P, .93, .87, .68), V(.62, .42, .20), (1 - sm(a, .0, .55)) * .85) * (1 + (fbm(P, 120) - .5) * .16)[:, None], 0.


def ourico(P, N, a, b, seed, ao):
    sem = seed > 5; f = fbm(np.stack([b * 6, a * 1.2, a * 0], 1), 4., 2.); fi = ru(np.stack([b * 34, a * 3, a * 0], 1), 1.6, 5.)
    c = mix(cheio(P, .470, .265, .140), V(.655, .420, .225), sm(f + .45 * (fi - .5), .30, .72)); c = mix(c, V(.265, .140, .085), (1 - sm(fi, .16, .34)) * .75)
    lq, _, lid = celulas(P, 34., 5.); c = mix(c, V(.60, .62, .38), (1 - sm(lq, .20, .30)) * (lid > .72) * .65)  # líquen
    fio = np.abs(np.sin(b * 36 + 1.2 * np.sin(a * 9 + b * 5))); c = mix(c, V(.195, .100, .065), (1 - sm(fio, .06, .20)) * sm(ru(np.stack([b * 12, a * 5, a * 0], 1), 1.5, 8.), .35, .60) * .85)
    c = mix(c, V(.820, .610, .360), (1 - sm(a, .012, .022)) * .85); c = mix(c, V(.17, .09, .06), (1 - sm(np.abs(a - .028), .003, .009)) * .85); c = mix(c, V(.215, .115, .075), sm(a, .86, .95)); c = mix(c, V(.30, .17, .10), (a > 1.1) * .9)
    c = np.where(sem[:, None], mix(cheio(P, .50, .20, .10), V(.74, .38, .18), sm(N[:, 2], -.2, .9)), c)
    return c * (1 + (fbm(P, 60, 4) - .5) * .18)[:, None], 0.


def crina(P, N, a, b, seed, ao):
    f = .5 + .5 * np.sin(b * 9 + seed * 5 + a * 2); c = mix(cheio(P, .175, .130, .115), V(.345, .235, .150), sm(a + .35 * (f - .5), .25, .95))
    c = mix(c, V(.46, .33, .19), (1 - sm(np.abs(a - .34 - .06 * np.sin(b * 8 + seed)), .03, .08)) * sm(N[:, 2] + .6, .0, .9) * .65)
    return mix(c, V(.10, .07, .075), (1 - sm(f, .04, .22)) * .6), 0.


def pinha(P, N, a, b, seed, ao):
    c = mix(cheio(P, .385, .215, .115), V(.690, .440, .205), sm(a + np.sin(seed * 7) * .06, .30, .80)); c = mix(c, V(.870, .670, .360), sm(a, .80, .97) * .8)
    c = mix(c, V(.26, .13, .08), (1 - sm(np.abs(b), .03, .12)) * .55 * (a < .9)); st = ru(np.stack([b * 10, a * 2, seed], 1), 1.5)
    return c * (.90 + .20 * st)[:, None], 0.


def folha(P, N, a, b, seed, ao):
    s = seed % 20; r = ((np.sin(s * 12.9) * 43758.5) % 1)[:, None]; g = a[:, None]
    c = mix(cheio(P, .215, .370, .170), V(.420, .520, .195), sm(a, .05, .9))
    c = np.where(r > .72, mix(cheio(P, .480, .360, .135), V(.790, .520, .170), sm(a, .1, .9)), c)
    c = np.where(r < .16, mix(cheio(P, .39, .20, .12), V(.66, .32, .15), sm(a, .1, .9)), c)
    c = np.where((seed >= 20)[:, None], mix(c, V(.31, .43, .20), .55), c); nv = np.abs(np.sin((a * 5.2 - np.abs(b) * 1.3) * np.pi))
    c = mix(c, c * 1.32 + .03, (1 - sm(np.abs(b), .03, .11)) * .8); c = mix(c, c * .74, (1 - sm(nv, .08, .26)) * .55 * (np.abs(b) > .08))
    return mix(c, c * .70, sm(np.abs(b), .82, .97) * .6) * (.93 + .16 * fbm(P, 45))[:, None], 0.


def cipo(P, N, a, b, seed, ao):
    f = np.sin(a * 260 + b * 5 + seed); c = mix(cheio(P, .420, .265, .135), V(.670, .480, .250), sm(N[:, 2] + .25 * f, -.4, .7))
    return mix(c, V(.23, .13, .075), (1 - sm(np.abs(f), .08, .30)) * .55), 0.


def pano(P, N, a, b, seed, ao):
    c = mix(cheio(P, .720, .350, .155), V(.560, .235, .125), sm(a + (fbm(P, 22) - .5) * .7, .25, .95)); dob = .5 + .5 * np.sin(b * 8 + seed * 4 + a * 1.2)
    c = mix(c, V(.385, .140, .095), (1 - sm(dob, .10, .42)) * .50); c = mix(c, V(.850, .490, .220), sm(dob, .80, .97) * .40)
    onda = .05 * np.sin(b * 22); c = mix(c, V(.900, .730, .400), (1 - sm(np.abs(a - .74 - onda * .5), .014, .024)) * .85)  # costura clara ondulada
    c = mix(c, V(.24, .12, .085), sm(a, .90, 1.) * .55)
    rem = (np.abs(b - .35) < .20) & (np.abs(a - .42) < .14) & (seed == 4); c = np.where(rem[:, None], V(.46, .42, .22), c)  # remendo
    pt = rem & ((np.abs(np.abs(b - .35) - .17) < .018) | (np.abs(np.abs(a - .42) - .12) < .014)) & (np.sin(P[:, 0] * 700 + P[:, 2] * 700) > 0)
    c = np.where(pt[:, None], V(.88, .78, .52), c); return c * (1 + .05 * np.sin(P[:, 2] * 1500) * np.sin(b * 160))[:, None], 0.


def linho(P, N, a, b, seed, ao):
    c = mix(cheio(P, .840, .770, .590), V(.600, .490, .335), sm(fbm(P, 40, 6), .45, .75) * .8)
    return mix(c, V(.34, .24, .17), np.maximum(1 - sm(a, .03, .14), sm(a, .86, .97)) * .75) * (1 + .06 * np.sin(b * 120) * np.sin(a * 22))[:, None], 0.


def couro(P, N, a, b, seed, ao):
    aba = (seed > 2)[:, None]; c = mix(cheio(P, .395, .225, .135), V(.560, .345, .200), sm(N[:, 2] + fbm(P, 38) - .5, -.3, .9)); c = np.where(aba, c * V(.86, .80, .80), c)
    pt = aba[:, 0] & (np.abs(np.abs(b) - .80) < .045) & (np.sin(a * 70) > 0); return np.where(pt[:, None], V(.86, .74, .48), c) * (.93 + .14 * fbm(P, 110))[:, None], 0.


def garra(P, N, a, b, seed, ao):
    return mix(cheio(P, .300, .205, .150), V(.740, .620, .420), sm(a, .45, 1.) * .8) * (1 + .2 * (fbm(P, 150) - .5))[:, None], 0.


def ferrugem(P, N, a, b, seed, ao):
    c = mix(cheio(P, .430, .120, .095), V(.760, .330, .165), sm(a + .3 * np.sin(b * 3 + seed), .2, .8)); v = 1 - sm(np.abs(b - .25 * np.sin(a * 9 + seed)), .05, .16)
    c = mix(c, V(.88, .92, .97), v * .9); c = mix(c, V(.93, .95, 1.), sm(a, .86, .97)); return c, np.where((v > .6) | (a > .9), .80, 0.)


def broto(P, N, a, b, seed, ao):
    c = mix(cheio(P, .350, .600, .190), V(.690, .830, .310), sm(a, .1, .95)); c = mix(c, V(.88, .92, .55), (1 - sm(np.abs(b), .04, .13)) * .75 * (seed != 3.))
    nv = np.abs(np.sin((a * 4.5 - np.abs(b) * 1.1) * np.pi)); return mix(c, c * .78, (1 - sm(nv, .08, .25)) * .5), 0.
