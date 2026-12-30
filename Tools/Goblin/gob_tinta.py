"""Pintura do goblin: cada texel conhece posição 3D, normal, peça e coordenada local; a cor sai daí (sRGB 0..1).
Desenho recortado: cada tom é uma forma de borda nítida e cada dobra tem o seu traço (gob_riscos.py); nada de aerógrafo.
Alfa: 1 = brilho próprio (olhos, veios da ferrugem), 0,5 = pele (recebe a cor do tier), 0 = resto."""
import numpy as np
import gob_sdf as G, gob_riscos as R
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


TRACO = V(.105, .062, .062)
def deg(x, e, w=.03): return sm(x, e - w, e + w)            # degrau de borda nítida
def linha(d, l, w=.25): return 1 - sm(d, l * (1 - w), l * (1 + w))
def bola(p, o, r): return np.exp(-(np.linalg.norm(p - o, axis=1) / r) ** 2)


def pintar(P, N, part, a, b, seed, ao, perto):
    """perto: distância até a outra peça mais próxima; ali vai o traço de contato."""
    C = np.zeros((len(P), 3)); A = np.zeros(len(P)); fora = part > 0; pel = (part == 0) & (seed < .4); q = P.copy(); q[:, 0] = np.abs(q[:, 0])
    F = {0: pele, 1: olho, 3: dente, 4: ourico, 5: crina, 6: pinha, 7: folha, 8: cipo, 9: pano, 10: linho, 11: couro, 12: garra, 13: ferrugem, 14: broto, 15: lingua}
    for k in np.unique(part):
        m = part == k; c, al = F[int(k)](P[m], N[m], a[m], b[m], seed[m], ao[m]); C[m] = c; A[m] = al
    # sombra de contato em dois recortes, como na animação: meio-tom e fundo, cada um com a sua borda
    h = q - HEAD; rosto = .16 * (pel & (P[:, 2] > .83) & (h[:, 1] < -.07) & (np.abs(h[:, 2]) < .20))  # no rosto a sombra é pouca: quem desenha é a linha
    grao = (fbm(P, 60, 11, 2) - .5) * .05; meio, fundo = deg(ao + grao + rosto, .52, .020), deg(ao + grao + rosto, .31, .020); livre = A < .9
    C = np.where(livre[:, None], C * mix(cheio(P, .58, .52, .62), mix(cheio(P, .80, .76, .84), V(1, 1, 1), meio), fundo), C)
    if pel.any():
        ti, lu = R.cobertura(q[pel]); c = C[pel]; c = mix(c, np.minimum(c * 1.22 + V(.050, .050, .020), 1), lu * .85); C[pel] = mix(c, TRACO, ti * .92)
    solta = np.isin(part, (1, 3, 5, 15)) | ((part == 0) & (seed > .4))
    if fora.any(): perto = perto.copy(); perto[fora] = np.abs(G.body_full(P[fora]))
    return np.clip(mix(C, TRACO, linha(perto, .0022) * ~solta * .92), 0, 1), A


def pele(P, N, a, b, seed, ao):
    p = P.copy(); p[:, 0] = np.abs(p[:, 0]); h = p - HEAD; x = p[:, 0]; hx, hy, hz = x, -h[:, 1], h[:, 2]
    big = fbm(P, 9, 1); mid = fbm(P, 28, 2); fin = fbm(P, 70, 3, 2); tors, lim = G.torso(p), G.limbs(p); tr = np.exp(-np.maximum(tors, 0) / .012)
    braco = np.exp(-np.maximum(lim[0], 0) / .010); per = np.exp(-np.maximum(lim[1], 0) / .010); cara = (p[:, 2] > .895) | ((p[:, 2] > .825) & (hy > .03));  # o queixo desce até .84
    pal = seed > .4
    barr = V(.800, .755, .440)
    # dorso, flanco e ventre: três verdes de borda desenhada, ondulada como pele de sapo
    lado_ = N[:, 0] * np.sign(P[:, 0]) * np.maximum(braco, per * .6); dorso = N[:, 1] + .35 * N[:, 2] + .45 * np.maximum(lado_, 0) + (big - .5) * .45 + (mid - .5) * .16
    dorso = np.where(p[:, 2] < .125, .34 + 4 * p[:, 1] - 6 * np.maximum(.035 - p[:, 2], 0) + (mid - .5) * .10, dorso)  # no pé, a meia de verde escuro acaba antes dos dedos
    c = mix(cheio(P, .565, .590, .235), V(.445, .510, .205), deg(dorso, .16, .010) * ~pal); c = mix(c, V(.330, .425, .195), deg(dorso, .50, .010) * ~pal)
    zz = np.array([.50, .545, .60, .645, .685, .725, .760, .785, .800]); larg = np.interp(p[:, 2], zz, [.052, .074, .092, .084, .068, .074, .083, .066, -.01]) + .0045 * np.abs(np.sin(p[:, 2] * 125)) + (mid - .5) * .006
    vent = np.where((np.maximum(braco, per) > .75) | (tr < .3) | (N[:, 1] > .1), -1, larg - x); c = mix(c, barr, deg(vent, 0, .0007)); c = mix(c, V(.440, .465, .190), linha(np.abs(vent + .0011), .0012, .3) * .85)
    esc = np.abs(((p[:, 2] + .5 * x * x) * 62) % 1 - .5); c = mix(c, c * V(.90, .87, .80), linha(.5 - esc, .07) * deg(vent, .010, .002) * .7)     # escamas largas do ventre
    # focinho claro, queixo e mancha dos olhos
    foc = np.hypot(hx / .150, (hz + .112 - 1.2 * hx * hx) / np.where(hz + .112 - 1.2 * hx * hx > 0, .042, .062)); c = mix(c, V(.675, .665, .330), cara * ~pal * (hy > .02) * linha(foc, 1., .012))
    e = np.hypot((hx - .087) / 1.18, hz + .002 - .10 * (hx - .087)) + (mid - .5) * .004; oc = cara * ~pal * (hy > .03)
    e = e + .55 * np.maximum(.040 - hx, 0); c = mix(c, V(.455, .490, .195), oc * linha(e, .0690, .02)); c = mix(c, V(.365, .350, .165), oc * linha(e, .0600, .02))
    # rubor em duas manchas recortadas: nariz, cotovelo, joelho, nós dos dedos e dos pés
    r = 1.05 * bola(p, HEAD + V(0, -.226, -.040), .036) + .56 * bola(p, G.ELBOW + V(0, .034, 0), .026) 
    for i in range(4): q = G.finger_chain(i); r = r + .85 * bola(p, q[1], .0165) * (i > 0) + .85 * bola(p, q[2], .0150) + .80 * bola(p, q[3], .017)
    for t in G.TOES: r = r + .95 * bola(p, t, .023)
    r = r + (mid - .5) * .06; c = mix(c, V(.685, .505, .250), deg(r, .42, .012) * .80); c = mix(c, V(.760, .430, .270), deg(r, .66, .012) * .85)
    # joelho: calo de borda recortada, rachado, com uma lasca de luz em cima
    q = p - G.KNEE - V(0, -.040, .001); jr = np.hypot(q[:, 0] / .0225, q[:, 2] / .0270) + (mid - .5) * .30; jf = q[:, 1] < .022; calo = jf * linha(jr, 1., .05)
    j1, j2, jid = celulas(P, 52., 5.); c = mix(c, np.where((jid > .5)[:, None], V(.640, .590, .275), V(.610, .550, .250)), calo * .92)
    c = mix(c, V(.400, .310, .140), calo * linha(j2 - j1, .045, .20) * .75); c = mix(c, V(.395, .345, .140), jf * linha(np.abs(jr - 1.03), .035, .25) * (q[:, 2] < .010) * .8)
    c = mix(c, V(.845, .730, .430), calo * linha(np.hypot((q[:, 0] + .006) / .0085, (q[:, 2] - .0115) / .0042), 1., .10) * .9)
    # orelha: borda verde enrolada, concha terracota em dois tons
    es, ew, _, _ = G.ear_local(p); ore = np.exp(-np.maximum(G.ear(p), 0) / .006) * sm(es, .02, .06); u = (ew - .012 + .05 * es * es) / np.maximum(G.ear_shape(es), .004)
    fr = (ore > .5) * deg(-N[:, 1] + (es > .1) * .10, .10, .06); con = np.abs(u) + (mid - .5) * .03
    conch = fr * linha(con, .77, .012) * linha(es, .93, .01) * deg(es, .035, .004)
    c = mix(c, V(.785, .425, .295), conch); c = mix(c, V(.610, .275, .215), conch * deg(.62 - es * 1.05 - np.abs(u + .08) * .70 + (mid - .5) * .10, .20, .010)); c = mix(c, V(.400, .150, .140), conch * deg(.40 - es * 1.6 - np.abs(u + .05) * .65 + (big - .5) * .1, .13, .010))
    c = mix(c, V(.885, .560, .400), conch * linha(np.abs(u - .50 + .1 * es), .045) * (es > .14) * (es < .80) * .75)
    c = mix(c, V(.650, .430, .215), (ore > .5) * deg(es, .90, .006) * .85)
    # manchas de sapo nas costas, nos ombros e na testa: miolo escuro, aro claro
    d1, _, cid = celulas(P + (mid[:, None] - .5) * .012, 26.); zona = ((dorso > .34) | (cara & (hz > .045) & (hy < .10))) & (cid > .42) & ~pal & (conch < .5) & ~((ore > .5) & (N[:, 1] < .2)) & ((p - G.WRIST) @ G.HD < .02); ra = .22 + .20 * cid
    c = mix(c, V(.620, .610, .280), linha(d1, 1, .001) * zona * linha(d1 / ra, 1.20, .02) * .55); c = mix(c, V(.235, .325, .160), zona * linha(d1 / ra, 1., .02) * .90)
    # relevo: o próprio campo diz onde há quina (luz) e vinco (sombra e nanquim)
    cv = G.curva(P) * ~pal * (1 - .9 * (cara & (hz > .02) & (hy < .06))); q = np.maximum(ore, 0)
    c = mix(c, c * V(.87, .90, .92), np.maximum(((p - G.ELBOW) @ unit(G.WRIST - G.ELBOW) > .20 + .02 * mid) * braco, 0) * .8)
    c = mix(c, np.minimum(c * 1.17 + V(.035, .035, .010), 1), deg(cv, 135, 14) * .60 * ~(cara & (hy > .045)) * (1 - q)); c = mix(c, c * V(.70, .64, .66), deg(-cv, 44, 4) * .80 * ~(cara & (hy > .045)) * (1 - q * .6))
    c = mix(c, TRACO, deg(-cv, 135, 18) * .92 * ~(cara & (hy > .045)) * (1 - q * .7) * (1 - .6 * per * (p[:, 2] < .13) * (p[:, 1] > -.10)))
    c = mix(c, TRACO, linha(np.hypot(x / .0085, (p[:, 2] - .590) / .0125), 1., .12) * tr * (1 - np.maximum(braco, per)) * .92)
    # boca: lábio de borda escura, interior, narinas e pálpebras
    z = hz - G.mouth(np.minimum(x, .13)); frente = cara & (hy > .055)
    dentro = cara * deg(hy, .037, .003) * deg(-G.head(p, False), .0048, .0006) * (np.abs(z) < .075) * (x < .126); az = np.abs(z); fim = np.clip((.133 - x) / .004, 0, 1)
    lab = .0085 * np.clip(1 - (x / np.where(z > 0, .134, .100)) ** 4, 0, 1)
    c = mix(c, V(.560, .390, .215), frente * (lab > .0006) * linha(np.abs(az - .0150), lab + .0001, .06) * (1 - dentro) * .85); c = mix(c, TRACO, frente * linha(np.abs(az - .0258), .0011, .3) * fim * linha(x, .118, .06) * (z < 0) * .85)
    c = mix(c, V(.225, .050, .065), dentro); c = mix(c, V(.130, .025, .045), dentro * deg(-G.head(p, False), .022, .002))
    c = mix(c, V(.215, .100, .070), pal * linha(a, .165, .06) * (1 - .75 * sm(np.maximum(b - .95, -b - 1.0), 0, .18)) * .95); c = mix(c, c * V(.74, .70, .70), pal * deg(a, .165, .008) * linha(a, .29, .02))
    c = mix(c, TRACO, pal * linha(np.abs(a - .30), .014) * (np.abs(b) < 1.05) * .85); c = mix(c, np.minimum(c * 1.20 + .03, 1), pal * linha(np.abs(a - .42), .035, .1) * (np.abs(b + .1) < .55) * .7)
    c = mix(c, V(.140, .045, .045), cara * deg(-G.ell(h, V(.020, -.236, -.052), V(.0118, .021, .0092)), .0, .0008))
    # verrugas e sardas, terra nos pés e nas mãos: manchas de borda seca
    f1, _, fid = celulas(P, 95.); s_ = (fid > .62) & cara & (hy > .07) & (np.abs(hz + .050) < .022) & (x > .055) & ~pal; c = mix(c, V(.345, .270, .125), linha(f1, .20, .08) * s_ * .85)
    c = mix(c, V(.400, .330, .185), linha(p[:, 2] + (mid - .5) * .060 + (fin - .5) * .020, .050, .03) * .60); c = mix(c, V(.290, .210, .135), linha(p[:, 2] + (mid - .5) * .040 + (fin - .5) * .020, .020, .05) * .65)
    # ferrugem lunar no antebraço direito: crosta em placas com veios de prata e lascas soltas na beira
    eixo = G.WRIST - G.ELBOW; t = ((p - G.ELBOW) @ eixo) / (eixo @ eixo); re = (P[:, 0] < 0) * np.exp(-np.maximum(lim[0], 0) / .008)
    d1, d2, cid = celulas(P, 40., 3.); k = re * sm(t + (big - .5) * .7 + (cid - .5) * .30, -.10, .10) * (1 - sm(t + (big - .5) * .4 + (cid - .5) * .20, .98, 1.16)) * ((p - G.WRIST) @ G.HD < .030)
    fer = np.where((cid > .66)[:, None], V(.715, .315, .155), np.where((cid > .33)[:, None], V(.600, .220, .120), V(.475, .150, .100))); fer = mix(fer, np.minimum(fer * 1.30, 1), linha(d1, .26, .06) * .6); fer = mix(fer, V(.235, .060, .065), linha(d2 - d1, .070, .15))
    # um só veio de prata: sobe serpenteando pelo braço, afina, e solta quatro ramos curtos
    ex = eixo / np.linalg.norm(eixo); e1 = np.cross(ex, V(0, 0, 1)); e1 /= np.linalg.norm(e1); e2 = np.cross(ex, e1); w = p - G.ELBOW
    an = np.arctan2(w @ e2, w @ e1); raio = np.hypot(w @ e2, w @ e1); L = np.linalg.norm(eixo); ve = np.zeros(len(p))
    def curva(t0): return .55 * np.sin(t0 * 6.5 + .6) + .22 * np.sin(t0 * 15.)
    for ini, fim_, incl, lg, base in ((-.12, 1.12, 0., .0030, -2.2), (-.12, 1.12, 0., .0024, .9), (.18, .42, 3.4, .0022, -2.2), (.48, .70, -3.2, .0022, -2.2), (.74, .96, 3.0, .0019, -2.2), (.30, .56, 3.2, .0019, .9), (.62, .84, -3.2, .0017, .9)):
        u_ = np.clip((t - ini) / (fim_ - ini), 0, 1); alvo = base + curva(t if incl == 0 else ini) + incl * (t - ini) + (0. if incl == 0 else .5 * (curva(t) - curva(ini)))
        dan = (an - alvo + np.pi) % (2 * np.pi) - np.pi; meia = lg * (1 - .55 * u_) * (.80 + .5 * mid); inc = np.hypot(1., raio * incl / L)
        ve = np.maximum(ve, (t >= ini) * (t <= fim_) * linha(np.abs(dan) * raio / inc, meia, .15))
    fer = mix(fer, V(.86, .90, .95), ve * .97)
    kk = deg(k, .5, .05); c = mix(c, V(.210, .085, .075), deg(k, .34, .04) * .92); c = mix(c, fer, kk); return c, np.where(kk > .5, np.where(ve > .6, .80, 0.), .5)


def olho(P, N, a, b, seed, ao):
    s = np.sign(seed); um = np.ones(len(s)); d = (P - G.EYE * np.stack([s, um, um], 1)) / G.EYE_R
    g = np.stack([s * -.10, -um, -.04 * um], 1); g /= np.linalg.norm(g, axis=1, keepdims=True)
    x = d[:, 0] - g[:, 0]; z = d[:, 2] - g[:, 2]; r = np.linalg.norm(d - g, axis=1); an = np.arctan2(z, x)
    c = mix(cheio(P, .955, .900, .720), V(.830, .660, .455), deg(r, 1.02, .02)); iris = linha(r, .645, .02); fib = np.abs(np.sin(an * 13 + 1.5 * np.sin(an * 5)))
    i = mix(cheio(P, 1., .82, .24), V(.965, .520, .080), deg(r - .10 * fib, .34, .02)); i = mix(i, V(.800, .270, .045), deg(r - .05 * fib, .50, .02)); i = mix(i, V(1., .94, .52), linha(np.hypot(x / 1.3, z + .34), .165, .05) * .9)
    c = mix(c, i, iris); anel = deg(r, .585, .008) * linha(r, .680, .012); c = mix(c, V(.190, .055, .035), anel)
    pu = linha(np.abs(x) / (.150 * np.sqrt(np.clip(1 - (z / .50) ** 2, 0, 1)) + 1e-4), 1., .05) * (np.abs(z) < .5); c = mix(c, V(.060, .022, .035), pu)
    br = linha(np.hypot(x + .20, z - .25), .125, .05); br2 = linha(np.hypot(x - .21, z + .22), .055, .10)
    c = c * mix(cheio(P, .56, .46, .50), V(1, 1, 1), linha(d[:, 2] + .06 * np.abs(d[:, 0]), .235, .05)); c = mix(c, V(1., 1., .96), np.maximum(br, br2 * .85))   # sombra da pálpebra, recortada
    return c, np.where((iris > .5) & (pu < .5) & (anel < .5), 1., 0.)


def lingua(P, N, a, b, seed, ao):
    c = mix(cheio(P, .640, .235, .235), V(.850, .440, .400), deg(N[:, 2] + .6 * a, .85)); return mix(c, V(.400, .110, .130), linha(np.abs(b), .07) * (a < .85) * .85), 0.


def dente(P, N, a, b, seed, ao):
    c = mix(cheio(P, .955, .905, .730), V(.800, .660, .400), linha(a, .34, .06)); c = mix(c, V(.590, .390, .190), linha(a, .16, .08)); c = mix(c, c * V(.80, .74, .72), deg(b, .38, .05) * .9)
    return mix(c, V(.400, .250, .140), linha(np.abs(b + .15 - .2 * a), .035) * (a > .2) * (a < .62) * (np.abs(seed) == 1) * .7), 0.


def ourico(P, N, a, b, seed, ao):
    if (seed > 5).any():  # semente: brilho recortado
        s = mix(cheio(P, .430, .165, .090), V(.690, .330, .160), deg(N[:, 2], .15)); s = mix(s, V(.930, .640, .380), deg(N[:, 2] - .8 * np.abs(N[:, 0] + .35), .52)); s = mix(s, V(.255, .090, .060), linha(np.abs(a - .5), .045))
    else: s = None
    # ripas de madeira: cada uma com o seu tom, fresta escura entre elas e uma lasca clara ao lado da fresta
    n = 54 / (2 * np.pi); w = b * n + .55 * np.sin(a * 6 + b * 3) + .22 * np.sin(a * 17 + b * 9); i = np.floor(w); f = w - i; id3 = np.stack([i, np.zeros_like(i), np.zeros_like(i)], 1); q = h3(id3); q2 = h3(id3 + 7)
    larg = .085 + .07 * q2 * np.abs(np.sin(a * 5 + q * 9)); fresta = np.minimum(f, 1 - f); c = np.where((q > .68)[:, None], V(.690, .455, .245), np.where((q > .30)[:, None], V(.585, .360, .190), V(.490, .285, .150)))
    c = mix(c, c * 1.22 + .015, (f > larg) * linha(f, larg + .13, .05) * .85); c = mix(c, c * .80, (f > .62) * (q2 > .35) * .9)
    veio = np.abs(f - .45 - .12 * np.sin(a * 11 + q * 20)); c = mix(c, V(.330, .185, .105), linha(veio, .045, .3) * (q2 > .45) * (np.sin(a * 9 + q * 30) > -.2)); c = mix(c, V(.190, .095, .062), linha(fresta, larg, .12) * (a > .03))
    no, _, nid = celulas(np.stack([b * .19, a * .33, a * 0], 1), 11., 2.); nm = nid > .74; c = mix(c, V(.330, .185, .110), linha(no, .200, .03) * nm); c = mix(c, V(.215, .110, .070), linha(np.abs(no - .125), .022, .2) * nm)     # nós da madeira
    lq, _, lid = celulas(P, 34., 5.); lq = lq + (fbm(P, 130, 5, 2) - .5) * .16; lm = (lid > .72) & (a > .06); c = mix(c, V(.440, .490, .270), linha(lq, .30, .04) * lm); c = mix(c, V(.640, .670, .400), linha(lq, .21, .05) * lm)   # líquen em dois tons
    c = mix(c, V(.850, .650, .400), linha(a, .020, .06)); c = mix(c, V(.150, .075, .055), linha(np.abs(a - .0245), .0050, .12)); c = mix(c, c * .72, (a > .029) * linha(a + .02 * q, .062, .04))
    c = mix(c, V(.215, .115, .075), deg(a, .90, .015)); c = mix(c, V(.27, .150, .09), (a > 1.1) * .95); return c if s is None else np.where((seed > 5)[:, None], s, c), 0.


def crina(P, N, a, b, seed, ao):
    c = mix(cheio(P, .165, .115, .105), V(.285, .190, .130), deg(np.sin(b * 5 + seed * 5), .1, .1)); c = mix(c, V(.400, .275, .165), deg(a + .10 * np.sin(b * 7 + seed), .80, .02) * .8)
    faixa = np.abs(a - .33 - .05 * np.sin(b * 6 + seed * 2)) - .055 * np.abs(np.sin(b * 8 + seed)); c = mix(c, V(.560, .415, .260), linha(faixa, .022, .3) * (N[:, 2] > -.55) * .9)     # brilho recortado na curva da mecha
    for o in (-.45, .12, .58): c = mix(c, V(.075, .045, .055), linha(np.abs(b - o - .10 * np.sin(a * 5 + seed + o * 9)), .070 * (1 - .7 * a), .3) * (a < .92))
    return c, 0.


def pinha(P, N, a, b, seed, ao):
    c = mix(cheio(P, .365, .200, .110), V(.560, .335, .165), deg(a + .05 * np.sin(b * 6 + seed), .34, .015)); c = mix(c, V(.710, .460, .225), deg(a + .10 * np.abs(b), .60, .015)); c = mix(c, V(.890, .695, .390), deg(a - .06 * np.abs(b), .84, .012))
    c = mix(c, c * V(.76, .70, .70), (b > .06) * .85); c = mix(c, V(.215, .100, .070), linha(np.abs(b), .060, .3) * (a < .93)); ri = np.abs(np.sin(b * 11 + seed)); return mix(c, V(.250, .125, .080), linha(ri, .16, .3) * (a > .10) * (a < .52) * .75), 0.


def folha(P, N, a, b, seed, ao):
    s = seed % 20; r = ((np.sin(s * 12.9) * 43758.5) % 1)[:, None]
    c = np.where(r > .72, V(.700, .485, .165), np.where(r < .16, V(.590, .290, .145), V(.345, .475, .190))); c = np.where((seed >= 20)[:, None] & (r <= .72) & (r >= .16), V(.300, .425, .195), c); esc = c * V(.66, .72, .74)
    c = mix(c, esc, ((b > 0) | (a < .16)) * .95); c = mix(c, np.minimum(c * 1.16 + .02, 1), deg(a - .35 * np.abs(b), .52, .02) * .8); t = (a * 5.2 - np.abs(b) * 1.3); nv = np.abs((t + .5) % 1 - .5)
    c = mix(c, esc * .72, linha(nv, .045, .3) * (np.abs(b) > .07) * (np.abs(b) < .90)); c = mix(c, np.minimum(c * 1.55 + .06, .95), linha(np.abs(b), .060 * (1.15 - a * .6), .25)); c = mix(c, esc * .50, deg(np.abs(b), .93, .015) * .9)
    fu, _, fid = celulas(P, 60., 4.); return mix(c, V(.330, .215, .105), linha(fu, .20, .06) * (fid > .84) * .9), 0.


def cipo(P, N, a, b, seed, ao):
    f = np.sin(a * np.where((seed < 1.5) | (seed > 4.1), 150, 95) + b * 3.2 + seed); c = mix(cheio(P, .440, .280, .145), V(.690, .500, .270), deg(N[:, 2] + .25 * f, .12, .05)); return mix(c, V(.170, .090, .060), linha(np.abs(f), .26, .15) * .95), 0.


def pano(P, N, a, b, seed, ao):
    c = cheio(P, .700, .345, .155); h = fbm(P, 26, 3, 2)
    # pregas: cunhas de sombra que nascem no cinto e abrem até a barra, com o vinco a nanquim de um lado e a luz do outro
    for j, o in enumerate((-.78, -.36, .06, .47, .84)):
        o = o + .07 * np.sin(seed * 9 + j * 2.3); eixo = b - o - .10 * (a - .3) * np.sin(seed * 3 + j * 1.7); m = .018 + .085 * a + .02 * np.sin(a * 9 + j); ate = 1.02 - .35 * abs(np.sin(seed * 5 + j * 4.1))
        c = mix(c, V(.500, .205, .115), (eixo > 0) * linha(eixo, m, .06) * (a < ate)); c = mix(c, V(.860, .505, .235), (eixo < 0) * linha(-eixo, m * .42, .12) * (a > .16) * .9); c = mix(c, V(.200, .080, .065), linha(np.abs(eixo), .012 + .010 * (1 - a), .3) * (a < ate - .06))
    c = mix(c, V(.320, .170, .110), deg(a + (h - .5) * .10, .925, .008)); on = .72 + .030 * np.sin(b * 22); c = mix(c, V(.330, .130, .085), linha(np.abs(a - on - .016), .010, .2)); pt = np.sin(b * 95) > -.35; c = mix(c, V(.930, .780, .460), linha(np.abs(a - on), .0125, .12) * pt)     # costura
    c = mix(c, V(.265, .115, .080), linha(a, .055, .08)); d = np.maximum(np.abs(b - .35) / .20, np.abs(a - .42) / .14); rem = (d < 1) & (seed == 4); c = np.where(rem[:, None], np.where((((b * 9).astype(int) + (a * 14).astype(int)) % 2 == 0)[:, None], V(.500, .470, .250), V(.430, .400, .205)), c)
    c = np.where(((d > .95) & (d < 1.08) & (seed == 4))[:, None], V(.200, .100, .070), c); pt = rem & (np.abs(d - .82) < .055) & (np.sin((P[:, 0] + P[:, 2]) * 720) > 0); return np.where(pt[:, None], V(.930, .830, .570), c), 0.


def linho(P, N, a, b, seed, ao):
    c = mix(cheio(P, .860, .795, .620), V(.700, .600, .435), deg(fbm(P, 34, 6, 2), .58, .015)); c = mix(c, V(.560, .445, .310), linha(np.abs(a - .36 - .07 * np.sin(b * 9 + seed)), .028, .3) * (np.sin(b * 5 + seed * 3) > -.2)); c = mix(c, V(.560, .445, .310), linha(np.abs(a - .66 - .05 * np.sin(b * 7 + seed * 2)), .022, .3) * (np.sin(b * 6 + seed) > .1))
    c = mix(c, V(.950, .905, .760), linha(np.abs(a - .20), .035, .2) * .8); return mix(c, V(.235, .150, .110), np.maximum(linha(a, .075, .12), deg(a, .925, .012))), 0.


def couro(P, N, a, b, seed, ao):
    aba = seed > 2; c = mix(cheio(P, .375, .205, .125), V(.545, .330, .190), deg(N[:, 2] + (fbm(P, 38) - .5) * .8, .15)); c = np.where(aba[:, None], c * V(.86, .80, .80), c)
    ar, _, ai = celulas(P, 70., 8.); c = mix(c, V(.255, .130, .085), linha(ar, .13, .15) * (ai > .7) * .8); pt = aba & (np.abs(np.abs(b) - .78) < .050); c = mix(c, V(.200, .100, .070), pt * .8); c = mix(c, V(.650, .420, .250), aba * deg(np.abs(b), .90, .01) * .9)
    return np.where((pt & (np.sin(a * 70) > -.1))[:, None], V(.900, .790, .530), c), 0.


def garra(P, N, a, b, seed, ao):
    c = mix(cheio(P, .255, .165, .125), V(.520, .395, .250), deg(a, .48, .03)); c = mix(c, V(.800, .700, .490), deg(a, .74, .03)); return mix(c, V(.900, .830, .660), linha(np.abs(b + .30), .10, .15) * (a > .18) * (a < .70) * .85), 0.


def ferrugem(P, N, a, b, seed, ao):
    c = mix(cheio(P, .430, .120, .095), V(.640, .240, .130), deg(a + .3 * np.sin(b * 3 + seed), .40)); c = mix(c, V(.800, .400, .200), deg(a + .3 * np.sin(b * 3 + seed), .72)); v = linha(np.abs(b - .25 * np.sin(a * 9 + seed)), .10, .2)
    c = mix(c, V(.88, .92, .97), v * .95); c = mix(c, V(.93, .95, 1.), deg(a, .90, .015)); return c, np.where((v > .6) | (a > .9), .80, 0.)


def broto(P, N, a, b, seed, ao):
    c = cheio(P, .545, .745, .255); fo = seed != 3.; c = mix(c, V(.345, .585, .200), ((b > 0) | (a < .15)) * .95); c = mix(c, V(.700, .850, .350), deg(a - .3 * np.abs(b), .55, .02) * (b < 0) * .9)
    nv = np.abs((a * 4.5 - np.abs(b) * 1.1 + .5) % 1 - .5); c = mix(c, V(.250, .460, .150), linha(nv, .045, .3) * fo * (np.abs(b) > .08)); return mix(c, V(.870, .930, .580), linha(np.abs(b), .065, .25) * fo), 0.
