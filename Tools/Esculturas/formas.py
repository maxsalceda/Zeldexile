"""Esculturas de pedra do Vale como campos de distância (numpy). Metros, Z para cima, frente = -Y.
Cada forma devolve (distância, bronze 0..1). A erosão e os lascados entram depois, em esculpir.py."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Goblin'))
from gob_sdf import V, unit, smin, smax, ell, cone
from gob_tinta import h3, ru, fbm


def L(q): return np.linalg.norm(q, axis=1)
def rot(p, c, x=0, y=0, z=0):
    """p no referencial de uma peça centrada em c e girada (graus)."""
    a, b, g = np.radians([x, y, z]); ca, sa, cb, sb, cg, sg = np.cos(a), np.sin(a), np.cos(b), np.sin(b), np.cos(g), np.sin(g)
    R = np.array([[cg, -sg, 0], [sg, cg, 0], [0, 0, 1]]) @ np.array([[cb, 0, sb], [0, 1, 0], [-sb, 0, cb]]) @ np.array([[1, 0, 0], [0, ca, -sa], [0, sa, ca]])
    return (p - V(*c)) @ R
def caixa(p, c, h, r=.02):
    q = np.abs(p - V(*c)) - (V(*h) - r); return L(np.maximum(q, 0)) + np.minimum(q.max(1), 0) - r
def disco(p, c, R, h, r=.02, ax=2):
    q = p - V(*c); o = [i for i in range(3) if i != ax]; a = np.stack([L(q[:, o]) - R + r, np.abs(q[:, ax]) - h + r], 1)
    return L(np.maximum(a, 0)) + np.minimum(a.max(1), 0) - r
def toro(p, c, R, r, ax=2):
    q = p - V(*c); o = [i for i in range(3) if i != ax]; return np.hypot(L(q[:, o]) - R, q[:, ax]) - r
def menor(*d): return np.minimum.reduce(d)
def espelho(p): q = p.copy(); q[:, 0] = np.abs(q[:, 0]); return q
def junta(pedra, metal): return np.minimum(pedra, metal), (metal < pedra).astype(float)
def linha(p, *pts, r=.01): return menor(*[cone(p, V(*a), V(*b), r, r) for a, b in zip(pts[:-1], pts[1:])])
def sol(p, c, R, ax=1, n=12, fundo=.02):
    """Sol da Ordem em relevo: disco, anel e raios."""
    q = p - V(*c); o = [i for i in range(3) if i != ax]; r = L(q[:, o]); t = np.arctan2(q[:, o[1]], q[:, o[0]])
    k = np.abs(((t / (2 * np.pi) * n) % 1) - .5) * 2; raio = r - R * (.62 + .38 * k ** 1.6)
    return np.maximum(np.where(r < R * .36, r - R * .30, np.maximum(raio, R * .42 - r)), np.abs(q[:, ax]) - fundo)
def pedestal(p, w, h, d=None):
    d = d or w
    return menor(caixa(p, (0, 0, -.17), (w * 1.22, d * 1.22, .33), .025), caixa(p, (0, 0, .22), (w * 1.12, d * 1.12, .09), .035),
                 caixa(p, (0, 0, h / 2), (w, d, h / 2), .02), caixa(p, (0, 0, h - .06), (w * 1.13, d * 1.13, .07), .03))


def rosto(p, s=1.):
    """Rosto sereno de olhos fechados, centro da cabeça na origem; cerca de 0,30 m de altura com s = 1."""
    q = espelho(p / s)
    d = smin(ell(q, V(0, .012, .030), V(.108, .128, .122)), ell(q, V(0, -.022, -.052), V(.084, .096, .100)), .05)
    d = smin(d, ell(q, V(.050, -.070, -.040), V(.034, .030, .036)), .035)               # maçã do rosto
    d = smin(d, ell(q, V(0, -.078, -.128), V(.028, .022, .018)), .028)                  # queixo
    d = smax(d, -ell(q, V(.044, -.136, .004), V(.036, .036, .024)), .014)               # órbita
    d = smin(d, cone(q, V(.012, -.112, .030), V(.074, -.084, .030), .011, .008), .016)  # arcada
    d = smin(d, ell(q, V(.044, -.092, .000), V(.029, .026, .018)), .004)                # pálpebra
    d = smax(d, -linha(q, (.016, -.112, -.002), (.030, -.119, -.009), (.046, -.119, -.011), (.066, -.105, -.004), r=.0040), .003)
    d = smin(d, cone(q, V(0, -.114, .030), V(0, -.143, -.030), .011, .016), .009)        # nariz
    d = smin(d, ell(q, V(.013, -.126, -.035), V(.011, .013, .009)), .008)
    d = smin(d, ell(q, V(0, -.114, -.069), V(.036, .021, .0105)), .005)                  # lábios
    d = smin(d, ell(q, V(0, -.111, -.086), V(.029, .022, .0115)), .005)
    d = smax(d, -linha(q, (0, -.134, -.0775), (.018, -.129, -.0768), (.039, -.112, -.073), r=.0036), .003)
    d = smin(d, smax(ell(q, V(.108, .012, -.004), V(.013, .026, .036)), -ell(q, V(.120, .004, -.002), V(.010, .014, .022)), .006), .008)
    return d * s


def guardia(p):
    """Guardiã da Aurora: manto, capuz e um sino rachado nas mãos."""
    b = pedestal(p, .62, .78); b = np.minimum(b, sol(p, (0, -.63, .45), .20, 1, 12, .035))
    q = p - V(0, 0, .78); m = espelho(q); z = q[:, 2]; th = np.arctan2(q[:, 0], -q[:, 1])
    t = np.clip(z / 1.45, 0, 1); r = np.interp(z, [0, .10, .5, 1.0, 1.42, 1.75, 1.98], [.53, .50, .405, .315, .262, .30, .25])
    dobra = (np.sin(th * 9 + np.sin(z * 2.2) * .5) * .5 + np.sin(th * 15 + 1.3) * .22) * .040 * (1 - t) ** .7 * (1 - np.exp(-np.abs(th) * 2.2) * .6)
    robe = np.hypot(q[:, 0], q[:, 1] * 1.16) - r - dobra; robe = np.maximum(robe * .86, np.maximum(-z - .02, z - 2.0))
    d = smin(robe, ell(m, V(.10, .01, 1.70), V(.305, .195, .20)), .10)
    # faixa na cintura, com as pontas caídas
    d = smin(d, toro(q * V(1, 1.16, 1), (0, 0, 1.36), .268, .030), .012)
    d = smin(d, caixa(q, (.07, -.295, 1.02), (.045, .030, .34), .018), .02); d = smin(d, caixa(q, (-.03, -.290, 1.10), (.038, .028, .26), .018), .02)
    # mangas largas até as mãos em volta do sino
    cot = V(.43, -.10, 1.30); pul = V(.175, -.40, 1.34)
    d = smin(d, cone(m, V(.31, .0, 1.72), cot, .125, .128), .06); d = smin(d, cone(m, cot, pul, .128, .120), .05)
    d = smin(d, cone(m, V(.36, -.16, 1.24), V(.24, -.33, .92), .105, .045), .07)         # sobra da manga pendendo
    d = smax(d, -ell(m, V(.125, -.465, 1.335), V(.085, .075, .085)), .015)
    mao_ = smin(cone(m, V(.175, -.40, 1.34), V(.125, -.475, 1.34), .050, .052), cone(m, V(.10, -.52, 1.315), V(.045, -.56, 1.30), .030, .026), .03)
    for k in range(3): mao_ = smin(mao_, cone(m, V(.135, -.50, 1.385 - k * .042), V(.075, -.575, 1.37 - k * .042), .023, .019), .010)
    d = smin(d, mao_, .012)
    # capuz: casca em volta do rosto, com a borda virada e a ponta às costas
    hq = q - V(0, -.035, 2.11)
    cap = smin(ell(hq, V(0, .030, .030), V(.200, .215, .245)), ell(hq, V(0, .175, -.02), V(.120, .155, .205)), .10)
    cap = smin(cap, cone(m, V(0, .06, 1.86), V(.17, .02, 1.74), .17, .16), .09)
    vao = ell(hq, V(0, -.200, -.016), V(.138, .205, .188)); borda = np.abs(vao) - .016
    cap = smin(smax(cap, -vao, .02), smax(borda, np.maximum(cap - .028, -(hq[:, 1] + .23)), .015), .015)
    d = smin(d, cap, .05); d = np.minimum(d, rosto(hq - V(0, -.062, -.020), 1.02)); d = smin(d, cone(q, V(0, -.01, 1.72), V(0, -.03, 2.02), .085, .072), .03)
    # capa nas costas
    capa = np.hypot(q[:, 0], (q[:, 1] - .05) * 1.05) - np.interp(z, [0, .8, 1.5, 1.8], [.58, .46, .36, .30]) - np.sin(th * 11) * .030 * (1 - t)
    capa = np.maximum(np.abs(capa) * .85 - .030, np.maximum(.10 - q[:, 1] + .12 * (1 - t), np.maximum(-z - .02, z - 1.80))); d = smin(d, capa, .03)
    # sino de bronze, com a rachadura
    s = q - V(0, -.50, 0); R = L(s[:, :2]); hz = s[:, 2]
    perfil = np.interp(hz, [1.10, 1.13, 1.18, 1.30, 1.42, 1.48, 1.51], [.165, .160, .132, .108, .092, .066, .0])
    sino = np.maximum((R - perfil) * .8, np.maximum(1.10 - hz, hz - 1.51)); sino = smax(sino, -np.maximum((R - perfil + .022) * .8, hz - 1.45), .006)
    for zz, rr in ((1.175, .134), (1.40, .096)): sino = smin(sino, toro(s, (0, 0, zz), rr, .010), .008)
    racha = np.maximum(np.abs(s[:, 0] - .035 - .02 * np.sin(hz * 60)) - .007, np.maximum(hz - 1.33, s[:, 1])); sino = np.maximum(sino, -racha)
    sino = np.minimum(sino, np.minimum(toro(s, (0, 0, 1.545), .034, .012, 1), ell(s, V(0, 0, 1.13), V(.032, .032, .05))))
    return junta(np.minimum(b, d), sino)


def manchas(p, f, seed=0.):
    """Distância ao centro de célula sorteada (para as rosetas da onça)."""
    q = p * f + seed; i = np.floor(q); d1 = np.full(len(p), 9.)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            for c in (-1, 0, 1):
                j = i + V(a, b, c); o = np.stack([h3(j), h3(j + 37), h3(j + 91)], -1) * .7 + .15; d1 = np.minimum(d1, L(q - j - o))
    return d1 / f


def onca(p):
    """Onça sentada, guarda das entradas."""
    b = pedestal(p, .50, .62, d=.66); q = p - V(0, .06, .62); m = espelho(q)
    d = cone(q, V(0, .30, .36), V(0, -.10, .86), .30, .245)
    d = smin(d, ell(q, V(0, -.20, .80), V(.215, .19, .25)), .10)                      # peito
    d = smin(d, ell(m, V(.215, .24, .30), V(.165, .30, .285)), .05)                   # coxa
    d = smin(d, cone(m, V(.27, .14, .10), V(.275, -.20, .07), .10, .082), .04)        # pata de trás
    d = smin(d, cone(m, V(.175, -.20, .80), V(.170, -.30, .42), .125, .092), .06); d = smin(d, cone(m, V(.170, -.30, .42), V(.165, -.36, .10), .088, .082), .03)
    for x0, y0 in ((.165, -.42), (.275, -.27)):
        d = smin(d, ell(m, V(x0, y0, .062), V(.098, .135, .078)), .03)
        for k in (-1, 0, 1): d = smin(d, ell(m, V(x0 + k * .052, y0 - .105, .045), V(.030, .050, .042)), .010)
    d = smin(d, cone(q, V(0, -.12, .92), V(0, -.22, 1.14), .205, .185), .08)           # pescoço
    h = q - V(0, -.28, 1.28); hm = espelho(h)
    c = ell(h, V(0, .02, .01), V(.205, .205, .180)); c = smin(c, ell(hm, V(.095, -.085, -.045), V(.095, .095, .085)), .05)
    c = smin(c, ell(h, V(0, -.185, -.055), V(.088, .115, .072)), .045); c = smin(c, ell(hm, V(.046, -.238, -.072), V(.052, .058, .046)), .016)
    c = smin(c, ell(h, V(0, -.245, -.125), V(.052, .050, .028)), .016)                # queixo
    c = smin(c, cone(h, V(0, -.10, .075), V(0, -.262, -.020), .050, .038), .03)         # focinho
    c = smax(c, -ell(hm, V(.088, -.185, .045), V(.036, .040, .022)), .016); c = smin(c, ell(hm, V(.086, -.150, .045), V(.029, .030, .020)), .004)
    c = smin(c, cone(hm, V(.040, -.175, .068), V(.135, -.120, .098), .017, .014), .016)
    c = smin(c, ell(h, V(0, -.290, -.022), V(.033, .020, .020)), .008)
    c = smax(c, -linha(hm, (0, -.306, -.045), (0, -.300, -.090), (.040, -.290, -.108), (.085, -.235, -.098), (.110, -.165, -.075), r=.0065), .006)
    ore = smax(ell(hm, V(.150, -.005, .165), V(.068, .038, .072)), -ell(hm, V(.152, -.040, .168), V(.045, .030, .050)), .012); c = smin(c, ore, .022)
    d = smin(d, c, .05)
    # rosetas entalhadas no couro, menos no rosto e nas patas
    zona = np.clip((q[:, 2] - .22) / .12, 0, 1) * np.clip((L(h - V(0, -.12, 0)) - .22) / .06, 0, 1)
    d = d + .019 * zona * np.exp(-((manchas(q, 5.2) - .052) / .019) ** 2)
    rabo = linha(q, *[(.40 * np.sin(a), .34 - .30 * np.cos(a), .075) for a in np.linspace(3.0, 1.2, 8)], (.40, -.10, .09), r=.055); d = smin(d, rabo, .02)
    colar = toro(rot(q, (0, -.155, 1.005), x=-24), (0, 0, 0), .205, .020); med = disco(q, (0, -.405, .885), .062, .020, .008, 1)
    return junta(np.minimum(b, d), np.minimum(colar, med))


def capivara(p):
    """Capivara deitada na margem, a cabeça um pouco virada."""
    b = caixa(p, (0, 0, -.12), (.40, .66, .19), .05); q = p - V(0, .05, .06); m = espelho(q)
    d = ell(q, V(0, .10, .27), V(.285, .47, .275)); d = smin(d, ell(q, V(0, .36, .25), V(.270, .26, .255)), .10)
    d = smin(d, ell(m, V(.235, .33, .16), V(.125, .23, .17)), .04); d = smin(d, cone(m, V(.17, -.18, .10), V(.165, -.47, .055), .080, .052), .04)
    d = smin(d, cone(m, V(.29, .22, .06), V(.30, .0, .045), .060, .045), .03)
    h = rot(q, (0, -.36, .46), x=6, z=-16); hm = espelho(h); lon = L(h)
    c = ell(h, V(0, .08, .0), V(.148, .20, .150)); c = smin(c, caixa(h, (0, -.14, -.015), (.112, .185, .122), .062), .05); c = smin(c, ell(h, V(0, -.285, .020), V(.104, .055, .098)), .03)
    c = smin(c, ell(hm, V(.112, .150, .122), V(.030, .026, .034)), .012); c = smax(c, -ell(hm, V(.120, .128, .126), V(.017, .014, .020)), .008)
    c = smin(c, ell(hm, V(.112, .010, .086), V(.026, .034, .022)), .010); c = smax(c, -linha(hm, (.132, -.015, .081), (.138, .012, .077), (.131, .040, .083), r=.004), .004)
    c = smax(c, -ell(hm, V(.042, -.338, .052), V(.015, .014, .020)), .008); c = smax(c, -linha(hm, (0, -.336, -.012), (.060, -.318, -.052), (.112, -.200, -.060), r=.0055), .005)
    d = smin(d, smin(c, cone(q, V(0, -.16, .33), V(0, -.30, .42), .19, .145), .09), .05)
    d = d - .0030 * np.sin(np.arctan2(q[:, 0], q[:, 2]) * 34 + 2.2 * np.sin(q[:, 1] * 19) + 1.7 * np.sin(q[:, 1] * 43 + q[:, 2] * 9)) * np.clip((lon - .24) / .1, 0, 1)
    return np.minimum(b, d), np.zeros(len(p))


def coruja(p):
    """Coruja-buraqueira no alto de um marco de estrada, com o sol da Ordem."""
    b = menor(caixa(p, (0, 0, -.16), (.30, .30, .30), .03), caixa(p, (0, 0, .52), (.205, .205, .50), .03), caixa(p, (0, 0, 1.02), (.255, .255, .055), .022))
    b = np.maximum(b, -np.maximum(caixa(p, (0, -.205, .60), (.150, .022, .24), .01), -sol(p, (0, -.20, .66), .125, 1, 12, .03)))
    for k in range(3): b = np.maximum(b, -caixa(p, (0, -.21, .44 - k * .055), (.11, .03, .010), .004))
    q = p - V(0, .01, 1.06); m = espelho(q)
    d = ell(q, V(0, .015, .245), V(.172, .165, .250)); d = smin(d, ell(m, V(.135, .045, .240), V(.070, .145, .225)), .012)
    d = smin(d, cone(q, V(0, .09, .16), V(0, .23, .015), .075, .035), .04)
    # fileiras de penas
    th = np.arctan2(q[:, 0], -q[:, 1]); fil = q[:, 2] / .046; par = np.floor(fil) % 2; esc = np.abs(((th * 3.1 + par * .5) % 1) - .5)
    d = d - .0075 * np.clip(1 - ((fil % 1) - esc * .9) * 1.4, 0, 1) * np.clip((.42 - q[:, 2]) / .05, 0, 1) * np.clip((q[:, 2] - .04) / .04, 0, 1)
    h = q - V(0, -.012, .50); hm = espelho(h); c = ell(h, V(0, .005, 0), V(.160, .145, .128))
    c = smin(c, ell(hm, V(.063, -.100, .004), V(.072, .045, .076)), .012); c = smax(c, -ell(hm, V(.062, -.148, .004), V(.049, .022, .051)), .008)
    c = smin(c, ell(hm, V(.060, -.122, .006), V(.030, .022, .030)), .003); c = smin(c, cone(hm, V(.008, -.145, .050), V(.112, -.098, .082), .016, .011), .012)
    c = smin(c, cone(h, V(0, -.135, -.005), V(0, -.168, -.050), .021, .005), .006); d = smin(d, c, .030)
    for x in (.052, .082, .112): d = smin(d, cone(m, V(x, -.115, .035), V(x, -.205, .012), .020, .015), .006)
    return np.minimum(b, d), np.zeros(len(p))


def cabeca(p):
    """Cabeça colossal de um astrônomo dos Antigos, caída e meio enterrada, olhando para o céu."""
    q = rot(p, (0, .15, .42), x=-50, y=15); s = 7.4; d = rosto(q, s); n = q / s; m = espelho(n)
    # touca lisa com a tira de bronze e o sol na testa; a nuca se parte
    casca = ell(n, V(0, .020, .040), V(.122, .140, .130))
    touca = smax(casca, .046 - n[:, 2] - .35 * np.maximum(n[:, 1] + .05, 0), .010) * s; d = smin(d, touca, .04)
    ang = np.abs(np.arctan2(m[:, 0], n[:, 2] - .02))
    for k in range(5): d = np.maximum(d, -np.maximum(np.abs(ang - .28 * k - .14) * .11 - .0026, np.maximum(np.abs(touca / s) - .003, -touca / s - .003)) * s)
    tira = np.maximum(np.abs(casca - .003) - .005, np.abs(n[:, 2] - .058 - .28 * np.maximum(n[:, 1] + .05, 0)) - .010) * s
    disc = np.minimum(sol(q, (0, -.114 * s, .076 * s), .030 * s, 1, 12, .020 * s), disco(q, (0, -.112 * s, .076 * s), .016 * s, .026 * s, .02, 1))
    d = smin(d, cone(q, V(0, .02, -.10) * s, V(0, .05, -.22) * s, .062 * s, .075 * s), .10)
    d = smax(d, ((n @ unit(V(.35, .25, -1))) - .165 + .018 * ru(n, 26)) * s, .02)
    racha = np.abs(n[:, 0] - .062 - .022 * np.sin(n[:, 2] * 34) - .012 * np.sin(n[:, 2] * 81)) * s - .036 * np.clip(1.15 - np.abs(n[:, 2] + .02) * 3, .5, 1); d = smax(d, -np.maximum(racha, -(d + .11)), .02)
    d = smax(d, -ell(n, V(-.118, -.030, -.040), V(.030, .040, .034)) * s, .03)             # orelha perdida
    return junta(d, np.minimum(tira, disc))


def mao(p):
    """Mão de pedra que sai do chão sustentando um arco de bronze graduado."""
    q = rot(p, (0, 0, 0), x=6); d = cone(q, V(0, .05, -.6), V(0, 0, .75), .50, .40)
    d = smin(d, toro(q, (0, 0, .62), .43, .085), .03); d = smin(d, toro(q, (0, 0, .42), .46, .055), .02)
    d = smin(d, caixa(q, (0, 0, 1.45), (.50, .215, .58), .20), .16); d = smin(d, ell(q, V(.33, -.16, 1.25), V(.24, .22, .42)), .12); d = smin(d, ell(q, V(-.30, -.14, 1.20), V(.20, .18, .40)), .12)
    d = smax(d, -ell(q, V(0, -.40, 1.50), V(.26, .26, .34)), .12)
    for i, (x, c, k) in enumerate(((.375, .92, .30), (.125, 1.06, .22), (-.125, 1.0, .26), (-.365, .80, .42))):
        a = V(x, 0, 1.90); j1 = a + V(x * .12, -.04, .44 * c); j2 = j1 + V(x * .04, -.34 * c * k * 2.2, .34 * c); j3 = j2 + V(0, -.34 * c * (k + .35), .17 * c)
        r = .135 if i < 3 else .112; f = smin(cone(q, a, j1, r, r * .95), cone(q, j1, j2, r * .97, r * .86), .03); f = smin(f, ell(q, j1 + V(0, .04, 0), V(r, r, r) * 1.06), .03)
        if i != 3: f = smin(f, cone(q, j2, j3, r * .88, r * .70), .03)
        else: f = smax(f, (q - j2) @ unit(V(.2, -.4, 1)) + .05, .01)                        # mindinho partido
        d = smin(d, f, .05)
    t0 = V(.42, -.10, 1.12); t1 = V(.80, -.34, 1.50); t2 = V(.74, -.60, 1.86); d = smin(d, smin(cone(q, t0, t1, .19, .145), cone(q, t1, t2, .145, .105), .05), .10)
    # arco de bronze partido, apoiado entre o polegar e os dedos
    a_ = rot(q, (.10, -.46, 2.06), x=28, z=12); rr = np.hypot(a_[:, 0], a_[:, 2]); an = np.degrees(np.arctan2(a_[:, 2], a_[:, 0])) % 360
    anel = np.maximum(np.abs(rr - .86) - .075, np.abs(a_[:, 1]) - .055); anel = np.maximum(anel, np.where((an > 200) & (an < 262), np.minimum(an - 200, 262 - an) * .015, -1))
    g = np.abs(((an / 15) % 1) - .5) * 15 * .015; anel = np.maximum(anel, -np.maximum(np.maximum(g - .014, np.abs(rr - .90) - .03), .040 - np.abs(a_[:, 1])))
    ag = np.maximum(np.maximum(np.abs(a_[:, 0] * np.cos(.6) - a_[:, 2] * np.sin(.6)) - .034 * (1 - np.clip(rr / 1.1, 0, .8)), np.abs(a_[:, 1]) - .022), rr - .90)
    return junta(d, menor(anel, ag, disco(a_, (0, 0, 0), .105, .06, .012, 1)))


def coluna(p):
    """Coluna canelada quebrada, com a base inteira."""
    b = menor(caixa(p, (0, 0, -.15), (.56, .56, .33), .03), disco(p, (0, 0, .24), .50, .09, .04), toro(p, (0, 0, .37), .42, .06)); th = np.arctan2(p[:, 1], p[:, 0])
    r = L(p[:, :2]); z = p[:, 2]; f = (r - .41 + .020 * np.clip(z, 0, 3) / 2 + .030 * (1 - np.abs(np.sin(th * 8)) ** .7)) * .85
    f = smax(f, z - 2.15 - .42 * (p[:, 0] * .8 + p[:, 1] * .5) - .22 * (ru(p, 3.1) - .5), .03); f = np.maximum(f, .3 - z)
    for zz in (1.02, 1.74): f = np.maximum(f, -np.maximum(np.abs(z - zz) - .010, .34 - r))
    return np.minimum(b, f), np.zeros(len(p))


def tambor(p):
    """Tambor de coluna tombado e o capitel ao lado, afundados na terra."""
    q = rot(rot(p, (0, 0, .30), z=24), (0, 0, 0), x=90); th = np.arctan2(q[:, 1], q[:, 0]); r = L(q[:, :2])
    f = np.maximum((r - .43 + .030 * (1 - np.abs(np.sin(th * 8)) ** .7)) * .85, np.abs(q[:, 2]) - .62 - .10 * (ru(q, 4.) - .5)); f = np.maximum(f, -np.maximum(np.abs(q[:, 2] + .02) - .009, .37 - r))
    c = rot(p, (1.05, -.25, .14), x=12, y=-17, z=32); k = menor(caixa(c, (0, 0, .13), (.46, .46, .10), .03), disco(c, (0, 0, -.02), .40, .07, .05), disco(c, (0, 0, -.18), .345, .14, .02))
    return np.minimum(f, k), np.zeros(len(p))


def blocos(p, lista, r=.035):
    d = np.full(len(p), 9.)
    for i, (c, h, a) in enumerate(lista): d = np.minimum(d, caixa(rot(p, c, *a), (0, 0, 0), h, r) - .012 * (ru(p + i * 3.7, 2.6) - .5))
    return d


def muro(p):
    """Trecho de muro antigo, com a ponta desmoronada."""
    g = np.random.default_rng(5); B = []; z = -.45
    for f, (hh, fim) in enumerate(((.30, 2.3), (.23, 2.1), (.21, 1.5), (.19, .75), (.17, .1))):
        x = -2.3 + (f % 2) * .16
        while x < fim:
            w = g.uniform(.26, .46); B.append(((x + w, g.uniform(-.03, .03), z + hh), (w - .012, .34 - f * .012, hh - .010), (g.uniform(-1.2, 1.2), g.uniform(-1.4, 1.4), g.uniform(-2, 2)))); x += 2 * w
        z += 2 * hh
    B += [((2.75, -.35, .10), (.30, .24, .20), (14, 20, 35)), ((2.45, .62, .04), (.24, .28, .17), (-18, 8, 60)), ((1.5, -.78, .03), (.28, .20, .16), (10, -24, 15)), ((3.35, .18, -.02), (.18, .22, .14), (22, 5, 80))]
    miolo = np.maximum(np.abs(p[:, 1]) - .27, np.maximum(-2.1 - p[:, 0], np.maximum(p[:, 0] + 1.12 * np.maximum(p[:, 2], 0) - 2.05, p[:, 2] - 1.6)))
    return np.minimum(blocos(p, B), miolo), np.zeros(len(p))


def poco(p):
    """Boca do poço: anéis de pedra com a beira gasta."""
    th = np.arctan2(p[:, 1], p[:, 0]); r = L(p[:, :2]); z = p[:, 2]; d = np.full(len(p), 9.)
    for k, (z0, z1, n, R, e) in enumerate(((-.4, .24, 11, .71, .18), (.24, .50, 10, .69, .165), (.50, .70, 11, .68, .16), (.70, .80, 8, .70, .21))):
        a = th / (2 * np.pi) * n + k * .5; i = np.floor(a); u = (a - i - .5) * 2 * np.pi / n * R; sai = .018 * np.sin(i * 12.7 + k * 5.1)
        c = np.stack([np.abs(r - R - sai) - e + .045, np.abs(z - (z0 + z1) / 2) - (z1 - z0) / 2 + .052, np.abs(u) - np.pi / n * R + .060], 1)
        d = np.minimum(d, L(np.maximum(c, 0)) + np.minimum(c.max(1), 0) - .045)
    miolo = np.maximum(np.abs(r - .69) - .135, np.abs(z - .18) - .57); return np.minimum(d, miolo), np.zeros(len(p))


def arcada(p):
    """Portal partido: dois pilares, o arranque do arco e as pedras caídas."""
    B = []; g = np.random.default_rng(11); zc = 0
    for s in (-1, 1):
        z = -.45; x = s * 1.55
        for k, h in enumerate((.32, .20, .24, .22, .25, .21, .23) if s < 0 else (.32, .20, .24, .22, .25, .21)):
            w = .46 if k == 0 else .50 if k == 1 else .37; B.append(((x + g.uniform(-.012, .012), g.uniform(-.015, .015), z + h), (w, w * .95, h - .008), (g.uniform(-.8, .8), g.uniform(-.8, .8), g.uniform(-2, 2)))); z += 2 * h
        if s < 0: B.append(((x, 0, z + .09), (.50, .48, .09), (0, 0, 0))); zc = z + .18
    for k in range(5):
        a = 180 - 9 - k * 18; B.append(((1.55 * np.cos(np.radians(a)), 0, zc + 1.55 * np.sin(np.radians(a))), (.30, .34, .235), (0, -a, 0)))
    B += [((.55, -.75, .10), (.30, .34, .24), (16, 25, 30)), ((1.0, .95, .08), (.28, .34, .25), (-14, 18, 70)), ((2.55, -.3, .05), (.26, .30, .22), (8, -20, 12)), ((.1, 1.35, -.02), (.2, .24, .18), (25, 5, 40))]
    return np.minimum(blocos(p, B), sol(p, (-1.55, -.37, 1.05), .22, 1, 12, .035)), np.zeros(len(p))


def altar(p):
    """Mesa de medição: laje redonda com as estações em bronze."""
    b = menor(disco(p, (0, 0, -.06), .80, .24, .04), disco(p, (0, 0, .40), .44, .34, .03), disco(p, (0, 0, .78), .82, .09, .035)); q = p - V(0, 0, .87)
    r = L(q[:, :2]); th = np.arctan2(q[:, 1], q[:, 0]); h = np.abs(q[:, 2]) - .014; raio = np.abs(((th / (2 * np.pi) * 24) % 1) - .5) * 2 * np.pi / 24 * r
    m = menor(np.maximum(np.abs(r - .70) - .016, h), np.maximum(np.abs(r - .52) - .010, h), sol(p, (0, 0, .87), .40, 2, 16, .018), np.maximum(np.maximum(raio - .010, np.abs(r - .61) - .075), h))
    ag = np.maximum(np.abs(q[:, 0]) - .012, np.maximum(np.maximum(q[:, 1] - .30, -.25 - q[:, 1]), np.maximum(-q[:, 2], (q[:, 2] - .30 * np.clip((.30 - q[:, 1]) / .55, 0, 1)) * .8)))
    return junta(b, np.minimum(m, ag))


def sino_(p, c, k):
    """Sino de bronze rachado, boca em c, k vezes 0,33 m de boca."""
    s = (p - V(*c)) / k; R = L(s[:, :2]); hz = s[:, 2]
    perfil = np.interp(hz, [0, .03, .08, .20, .32, .38, .41], [.165, .160, .132, .108, .092, .066, .0])
    d = np.maximum((R - perfil) * .8, np.maximum(-hz, hz - .41)); d = smax(d, -np.maximum((R - perfil + .026) * .8, hz - .35), .006)
    for zz, rr in ((.075, .134), (.30, .096)): d = smin(d, toro(s, (0, 0, zz), rr, .010), .008)
    d = np.maximum(d, -np.maximum(np.abs(s[:, 0] - .035 - .02 * np.sin(hz * 60)) - .009, np.maximum(hz - .23, s[:, 1])))
    return np.minimum(d, np.minimum(ell(s, V(0, 0, .02), V(.034, .034, .06)), cone(s, V(0, 0, .02), V(0, 0, .36), .010, .010))) * k


def vao(p, c, w, h, prof, ax=1):
    """Vão de porta com verga redonda: base no centro c, meia largura w, altura até o arranque h."""
    q = p - V(*c); lado, fundo = (q[:, 0], q[:, 1]) if ax == 1 else (q[:, 1], q[:, 0])
    return np.maximum(np.where(q[:, 2] > h, np.hypot(lado, q[:, 2] - h) - w, np.maximum(np.abs(lado) - w, -q[:, 2])), np.abs(fundo) - prof)


def torre(p):
    """Torre do sino da aldeia que o lago cobriu: oca, com porta, escada de luz e o sino ainda no lugar."""
    m = espelho(p); m[:, 1] = np.abs(m[:, 1])
    d = menor(caixa(p, (0, 0, -.35), (2.45, 2.45, .75), .06), caixa(p, (0, 0, .50), (2.22, 2.22, .16), .05), caixa(p, (0, 0, 4.2), (1.86, 1.86, 4.2), .05))
    d = menor(d, caixa(m, (1.74, 1.74, 4.2), (.24, .24, 4.2), .04))
    for z, a, h in ((4.35, 2.06, .13), (4.60, 1.98, .09), (8.35, 2.14, .16), (8.62, 2.28, .10)): d = np.minimum(d, caixa(p, (0, 0, z), (a, a, h), .05))
    # molduras dos vãos
    d = np.minimum(d, np.maximum(vao(p, (0, -1.92, .30), 1.02, 1.95, .16), .30 - p[:, 2]))
    for s in (-1, 1): d = np.minimum(d, vao(p, (s * 1.92, 0, 5.45), .56, .95, .10, 0))
    d = np.minimum(d, vao(p, (0, 1.92, 5.45), .56, .95, .10)); d = np.minimum(d, sol(p, (0, -1.92, 5.95), .92, 1, 12, .13))
    # campanário: quatro pilares, arcos dos quatro lados
    d = np.minimum(d, caixa(p, (0, 0, 10.15), (1.80, 1.80, 1.55), .05)); d = np.minimum(d, caixa(m, (1.66, 1.66, 10.15), (.25, .25, 1.55), .05))
    d = np.minimum(d, caixa(p, (0, 0, 11.78), (2.18, 2.18, .13), .05)); d = np.minimum(d, caixa(p, (0, 0, 11.98), (2.0, 2.0, .10), .05))
    # cúpula de meia-laranja e coruchéus nos cantos
    r = L(p[:, :2]); th = np.arctan2(p[:, 1], p[:, 0]); z = p[:, 2] - 12.0
    cup = (r * (np.cos(((th + np.pi / 8) % (np.pi / 4)) - np.pi / 8)) - np.interp(z, [0, .3, .8, 1.3, 1.75, 2.0, 2.3], [1.62, 1.66, 1.50, 1.10, .52, .24, .14])) * .8
    d = np.minimum(d, np.maximum(cup, np.maximum(-z, z - 2.3))); d = np.minimum(d, ell(p, V(0, 0, 14.42), V(.26, .26, .26)))
    d = menor(d, caixa(m, (1.78, 1.78, 12.25), (.22, .22, .22), .04), cone(m, V(1.78, 1.78, 12.45), V(1.78, 1.78, 13.25), .22, .05))
    # por dentro
    oco = np.minimum(caixa(p, (0, 0, 4.35), (1.36, 1.36, 4.05), .05), caixa(p, (0, 0, 10.05), (1.30, 1.30, 1.45), .3)); oco = np.minimum(oco, caixa(p, (0, 0, 8.6), (.95, .95, .8), .05))
    oco = np.minimum(oco, vao(p, (0, -1.9, .30), .78, 1.95, .75))
    for ax in (0, 1): oco = np.minimum(oco, vao(p, (0, 0, 8.95), .92, 1.35, 2.6, ax))
    for s in (-1, 1): oco = np.minimum(oco, vao(p, (s * 1.7, 0, 5.45), .36, .95, .7, 0))
    oco = np.minimum(oco, vao(p, (0, 1.7, 5.45), .36, .95, .7)); d = smax(d, -oco, .03)
    # o canto da frente ruiu e uma rachadura desce até a porta
    d = smax(d, -(ell(p, V(2.35, -2.2, 12.6), V(1.55, 1.5, 1.9)) + .35 * (fbm(p, 1.3, 4, 3) - .5)), .05)
    d = smax(d, -(ell(p, V(-2.5, 1.9, 3.4), V(1.35, 1.1, 1.5)) + .5 * (fbm(p, 1.1, 9, 3) - .5)), .05)
    fenda = np.abs(p[:, 0] - .75 - .30 * np.sin(p[:, 2] * 1.7) - .12 * np.sin(p[:, 2] * 5.1)) - .05 * np.clip((8.6 - p[:, 2]) / 5, 0, 1); d = np.maximum(d, -np.maximum(fenda, np.maximum(p[:, 1] + 1.3, 2.2 - p[:, 2])))
    # reboco caído deixa ver as fiadas de pedra
    nu = np.clip((fbm(p, .55, 21, 3) - .50) * 9, 0, 1); fi = np.floor(p[:, 2] / .42); jh = np.abs((p[:, 2] / .42) % 1 - .5) * .42; u = np.where(np.abs(p[:, 0]) > np.abs(p[:, 1]), p[:, 1], p[:, 0]); jv = np.abs(((u / .74 + (fi % 2) * .5) % 1) - .5) * .74
    d = d + nu * (.035 + .05 * np.clip(1 - np.minimum(.21 - jh, .37 - jv) / .05, 0, 1)) * (p[:, 2] > .7)
    metal = np.minimum(sino_(p, (0, 0, 9.15), 3.6), cone(p, V(0, 0, 10.6), V(0, 0, 11.6), .05, .05)); d = np.minimum(d, caixa(p, (0, 0, 10.98), (1.75, .13, .13), .03))
    return junta(d, metal)


def arcos(p):
    """Três arcos de uma nave sem telhado, com a ponta caída."""
    top = 3.95 - .16 * np.maximum(p[:, 0] - 1.5, 0) ** 1.8 - .5 * np.clip(fbm(p * V(1, 0, 0), .9, 3, 3) - .45, 0, 1)
    d = np.maximum(caixa(p, (0, 0, 1.6), (4.75, .42, 2.6), .05), (p[:, 2] - top) * .8); d = np.minimum(d, np.maximum(caixa(p, (0, 0, 3.05), (4.80, .52, .10), .04), (p[:, 2] - top) * .8))
    for x in (-4.45, -1.5, 1.5, 4.45):
        d = np.minimum(d, np.maximum(caixa(p, (x, 0, 1.0), (.50, .56, 1.55), .05), (p[:, 2] - top) * .8)); d = menor(d, caixa(p, (x, 0, -.1), (.62, .68, .42), .05), np.maximum(caixa(p, (x, 0, 1.62), (.60, .66, .10), .04), (p[:, 2] - top) * .8))
    for x in (-2.98, 0, 2.98): d = smax(d, -vao(p, (x, 0, -.6), .98, 2.35, 2.), .03)
    B = [((3.6, -1.15, .12), (.42, .30, .26), (14, 20, 35)), ((4.6, -1.0, .02), (.30, .34, .22), (-18, 8, 60)), ((2.4, 1.2, .08), (.36, .28, .24), (10, -24, 15)), ((5.3, .5, .05), (.34, .28, .24), (22, 5, 80)), ((.6, -1.3, .02), (.26, .30, .18), (12, 30, 10))]
    nu = np.clip((fbm(p, .7, 11, 3) - .48) * 9, 0, 1); fi = np.floor(p[:, 2] / .36); jh = np.abs((p[:, 2] / .36) % 1 - .5) * .36; jv = np.abs(((p[:, 0] / .66 + (fi % 2) * .5) % 1) - .5) * .66
    d = d + nu * (.03 + .045 * np.clip(1 - np.minimum(.18 - jh, .33 - jv) / .05, 0, 1))
    return np.minimum(d, blocos(p, B)), np.zeros(len(p))


def camadas(p, d, passo, fundo, seed):
    """Rocha em camadas: bancos de altura desigual, recuos gastos e faces lascadas."""
    z = p[:, 2] + 1.5 * (fbm(p, .16, seed, 2) - .5) + .16 * p[:, 0]; k = z / passo + .38 * np.sin(z / passo * 2.1 + seed); i = np.floor(k); f = k - i; um = np.zeros(len(p))
    peso, prox = (h3(np.stack([j, um, um], 1) + seed) for j in (i, i + 1)); peso = peso + (prox - peso) * np.clip((f - .86) / .14, 0, 1); some = np.clip((fbm(p, .45, seed + 13, 2) - .36) * 5, 0, 1)
    d = d - fundo * (peso - .5) + fundo * .42 * some * np.clip(1 - np.minimum(f, 1 - f) * 11, 0, 1)
    q = p + 1.1 * (fbm(p, .4, seed + 8, 2) - .5)[:, None]
    for n, w in ((unit(V(.8, .5, .12)), 1.9), (unit(V(-.45, .85, -.1)), 2.3), (unit(V(.2, -.6, .5)), 2.9)): d = d + .13 * np.clip(1 - np.abs(((q @ n / w) % 1) - .5) * 2 / .12, 0, 1) * some   # diáclases
    return d - 1.0 * (fbm(p, .30, seed + 2, 3) - .5) - .34 * (fbm(p, .95, seed + 5, 3) - .5)


def arco(p):
    """Arco natural, 13 m de pé a pé: o que sobrou de um paredão."""
    pts = [V(-5.6, .4, -1.2), V(-5.3, .2, 2.4), V(-3.8, -.1, 5.2), V(-1.0, -.3, 6.7), V(2.2, -.1, 6.4), V(4.6, .3, 4.3), V(5.7, .2, 1.4), V(6.0, 0, -1.2)]; rs = [2.3, 1.65, 1.35, 1.15, 1.2, 1.45, 1.75, 2.5]; q = p * V(1, .80, 1)
    d = cone(q, pts[0], pts[1], rs[0], rs[1])
    for a, b, r, t in zip(pts[1:-1], pts[2:], rs[1:-1], rs[2:]): d = smin(d, cone(q, a, b, r, t), .5)
    d = smin(d, ell(p, V(-7.0, -1.6, -.5), V(1.9, 1.7, 1.5)), .5); d = smin(d, ell(p, V(7.3, 1.4, -.6), V(1.7, 1.8, 1.3)), .5)
    return camadas(p, d, 1.9, .46, 5) * .8, np.zeros(len(p))


def agulha(p):
    """Agulha de rocha, 9 m, mais larga no alto que na cintura."""
    z = p[:, 2]; r = np.hypot(p[:, 0] - .35 * np.sin(z * .5), (p[:, 1] - .25 * np.sin(z * .37 + 1)) * 1.12) - np.interp(z, [-1, 0, 1.4, 3.4, 5.4, 7.2, 8.4, 9.1], [2.5, 2.2, 1.55, 1.20, 1.25, 1.05, .66, .10]) * .92
    d = np.maximum(r * .8, np.maximum(z - 9.2, -1.2 - z)); d = smin(d, np.maximum((np.hypot(p[:, 0] - 1.75, p[:, 1] + .7) - np.interp(z, [-1, 0, 1.8, 3.4, 4.2], [1.3, 1.1, .75, .55, .05])) * .8, z - 4.3), .3)
    d = smin(d, ell(p, V(-1.9, .9, -.1), V(1.0, .9, .9)), .3)
    return camadas(p, d, 1.5, .34, 17) * .8, np.zeros(len(p))


def batel(p):
    """Batelão dos Barqueiros, 10 m, adernado: casco de tábuas, cavernas à vista, um rombo e o mastro partido."""
    q = rot(p, (0, 0, .75), x=0, y=17); x, y, z = q[:, 0], q[:, 1], q[:, 2]; t = np.clip(np.abs(y) / 5.0, 0, 1)
    boca = 1.42 * (1 - t ** 2.6) ** .75 + .02; quilha = -.95 + .75 * t ** 3.2; borda = .55 + .55 * t ** 2.4
    zz = np.clip((z - quilha) / np.maximum(borda - quilha, .1), 0, 1.2); w = boca * np.clip(zz, 1e-4, 1.2) ** .42; casco = (np.abs(x) - w) * np.interp(zz, [0, .15, .4, 1], [.45, .6, .8, .9])
    casco = np.maximum(casco, (quilha - z) * .8); casco = np.maximum(casco, np.abs(y) - 5.0); fora = casco; tab = np.abs(((zz * 6.5) % 1) - .5) * 2; pele = np.maximum(np.maximum(fora + .018 * np.clip((tab - .86) / .1, 0, 1), -(fora + .085)), z - borda)
    d = pele; dentro = np.maximum(fora + .05, z - borda + .02)
    for k in range(-7, 8): d = np.minimum(d, np.maximum(np.maximum(np.abs(y - k * .62) - .055, -(fora + .21)), dentro))        # cavernas
    d = np.minimum(d, np.maximum(np.maximum(np.abs(fora + .02) - .075, np.abs(z - borda) - .055), np.abs(y) - 4.95)); d = np.minimum(d, np.maximum(np.maximum(np.abs(x) - .10, np.abs(z - quilha + .02) - .13), np.abs(y) - 4.9))
    for yy in (-3.3, -1.0, 1.6, 3.4): d = np.minimum(d, np.maximum(np.maximum(np.abs(y - yy) - .13, np.abs(z - borda + .16) - .035), fora + .03))                          # bancos
    conves = np.maximum(np.maximum(np.abs(z - borda + .10) - .035, fora + .03), 3.1 - y); d = np.minimum(d, np.maximum(conves, .012 - np.abs(((x / .26) % 1) - .5) * .26))
    d = np.minimum(d, cone(q, V(0, .55, -.75), V(.05, .62, 1.9), .115, .10)); d = np.minimum(d, cone(q, V(1.2, -.2, .75), V(2.35, -3.6, -.55), .085, .055))
    d = np.maximum(d, -(ell(q, V(1.15, 1.2, -.25), V(.85, 1.0, .62)) + .22 * (ru(q, 2.7) - .5))); d = np.maximum(d, -(ell(q, V(-1.45, -2.6, .55), V(.7, .95, .5)) + .22 * (ru(q, 3.1) - .5)))
    d = np.maximum(d, z - 1.75 - .2 * ru(q, 9.)); return d, np.zeros(len(p))


# nome: (função, baixo, alto, passo, triângulos de perto, erosão)
# ---------------------------------------------------------------- Ruínas dos Sete Sinos
def fiadas(p, x0, x1, alturas, larg, esp, topo, seed=0., r=.045, junta_=.014):
    """Parede de cantaria ao longo de x: fiadas de alturas dadas, blocos de largura larg, meia espessura esp.
    topo(x) diz até onde a parede ficou em pé; o bloco cujo meio passa disso caiu inteiro."""
    z = p[:, 2]; b = np.concatenate([[alturas[0]], alturas[0] + np.cumsum(alturas[1:])]); k = np.clip(np.searchsorted(b, z) - 1, 0, len(b) - 2); hh = (b[k + 1] - b[k]) / 2; zc = (b[k + 1] + b[k]) / 2
    a = (p[:, 0] - x0) / larg + np.mod(np.sin(k * 7.13 + seed) * 43.7, 1.); i = np.floor(a); u = (a - i - .5) * larg; xc = p[:, 0] - u; sai = .035 * np.sin(i * 12.7 + k * 5.1 + seed)
    q = np.stack([np.abs(u) - larg / 2 + junta_ + r, np.abs(p[:, 1]) - esp - sai + r, np.abs(z - zc) - hh + junta_ + r], 1); d = L(np.maximum(q, 0)) + np.minimum(q.max(1), 0) - r
    falta = zc > topo(xc) + .25 * np.sin(i * 5.3 + k * 9.1 + seed); borda = np.maximum(.012, np.minimum(larg / 2 - np.abs(u), hh - np.abs(z - zc)) + .012)
    d = np.where(falta, np.maximum(borda, np.abs(p[:, 1]) - esp), d); miolo = np.maximum(np.abs(p[:, 1]) - esp + .045, (z - topo(p[:, 0]) + .35) * .8)
    return np.maximum(np.minimum(d, miolo), np.maximum(np.maximum(x0 - p[:, 0], p[:, 0] - x1), np.maximum(b[0] - z, z - b[-1])))


def rampa(x, *pts): return np.interp(x, [a for a, _ in pts], [b for _, b in pts])


def fachada(p):
    """Frontão da igreja dos Antigos: três portas, janela do sol e a espadaña com os sete vãos dos sinos."""
    m = espelho(p); x = p[:, 0]; z = p[:, 2]
    topo = lambda x: rampa(x, (-8.6, 5.2), (-7.4, 8.4), (-6.9, 10.9), (-5.3, 11.2), (-4.9, 14.1), (-2.75, 14.3), (-2.45, 17.0), (-1.3, 17.5), (0, 19.4), (1.3, 17.6), (2.5, 16.6), (2.8, 14.0), (4.6, 13.6), (5.0, 9.9), (6.6, 8.1), (7.4, 6.6), (8.6, 3.6))
    alt = [-.9] + [.52, .46, .50, .44, .48, .46, .50, .44, .46, .50, .46, .44, .48, .46, .44, .46, .44, .46, .44, .42, .46, .44, .42, .44, .42, .44, .42, .44, .42, .40, .42, .40, .42, .40, .42, .40, .40, .42, .40, .40, .40, .40, .40, .40, .40, .40]
    d = fiadas(p, -8.3, 8.3, alt, 1.02, .72, topo, 3.)
    t = z - topo(x) + .1
    def peca(c, h, r=.05): return np.maximum(caixa(p, c, h, r), t * .8)
    # embasamento, cornijas e pilastras em relevo
    d = np.minimum(d, caixa(p, (0, 0, -.35), (8.6, 1.05, .72), .07))
    for zz, w, s, h in ((6.45, 8.55, 1.10, .16), (6.80, 8.45, .95, .20), (10.75, 7.1, 1.05, .15), (11.02, 6.9, .92, .13), (14.0, 5.0, 1.0, .13), (16.75, 2.75, .98, .12)): d = np.minimum(d, peca((0, 0, zz), (w, s, h)))
    for xx in (2.45, 7.55): d = np.minimum(d, np.maximum(caixa(m, (xx, -.62, 3.4), (.42, .42, 3.0), .06), t * .8)); d = np.minimum(d, np.maximum(caixa(m, (xx, -.62, .62), (.56, .56, .30), .06), t)); d = np.minimum(d, np.maximum(caixa(m, (xx, -.62, 5.95), (.56, .56, .22), .06), t))
    for xx in (2.45, 6.35): d = np.minimum(d, np.maximum(caixa(m, (xx, -.58, 8.75), (.34, .34, 1.85), .05), t * .8))
    # molduras e vãos
    for xx, w, h in ((0, 1.62, 3.35), (4.95, 1.02, 2.75), (-4.95, 1.02, 2.75)): d = np.minimum(d, np.maximum(vao(p, (xx, -.62, -.2), w + .34, h + .2, .28), t))
    d = np.minimum(d, np.maximum(vao(p, (0, -.62, 7.75), 1.28, 1.15, .24), t))
    vaos = [((0, 0, -.35), 1.62, 3.70), ((4.95, 0, -.35), 1.02, 3.10), ((-4.95, 0, -.35), 1.02, 3.10), ((0, 0, 7.95), .94, .95)] + [((xx, 0, 11.55), .66, 1.15) for xx in (-3.55, -1.18, 1.18, 3.55)] + [((xx, 0, 14.45), .60, 1.0) for xx in (-1.15, 1.15)] + [((0, 0, 17.1), .52, .72)]
    for c, w, h in vaos[4:]: d = np.minimum(d, np.maximum(vao(p, (c[0], -.60, c[2] - .1), w + .17, h + .1, .20), t))
    for c, w, h in vaos: d = smax(d, -vao(p, c, w, h, 3.), .03)
    d = np.minimum(d, np.maximum(sol(p, (0, -.95, 5.75), .62, 1, 12, .20), t)); d = np.minimum(d, np.maximum(sol(p, (-4.95, -.80, 8.9), .60, 1, 8, .13), t))
    # rachadura do lado que cedeu e pedras no pé
    fenda = np.abs(x - 3.55 - .42 * np.sin(z * 1.3) - .16 * np.sin(z * 4.3)) - .06 * np.clip((z - 3.4) / 5, 0, 1); d = np.maximum(d, -np.maximum(fenda, 6.3 - z))
    B = [((6.6, -2.2, .30), (.52, .42, .34), (12, 18, 25)), ((8.2, -1.5, .22), (.48, .40, .32), (-16, 10, 70)), ((7.6, -2.9, .12), (.40, .34, .26), (20, -14, 15)), ((9.2, .2, .20), (.50, .38, .30), (9, 24, 40)), ((7.2, 1.9, .24), (.52, .40, .34), (-12, -18, 60)), ((8.6, 1.7, .10), (.40, .36, .24), (18, 6, 10)), ((5.4, -1.7, .05), (.36, .30, .22), (10, 14, 50)), ((-8.9, -1.6, .10), (.42, .36, .26), (14, -8, 30))]
    d = np.minimum(d, blocos(p, B))
    # os dois sinos que ficaram
    metal = np.full(len(p), 9.)
    for c, k in (((-3.55, 0, 11.72), 2.9), ((1.15, 0, 14.58), 2.5)):
        metal = menor(metal, sino_(p, c, k), cone(p, V(c[0], 0, c[2] + .37 * k), V(c[0], 0, c[2] + .37 * k + .35), .06, .06)); d = np.minimum(d, caixa(p, (c[0], 0, c[2] + .37 * k + .22), (.72, .10, .10), .03))
    return junta(d, metal)


def nave(p):
    """Dois tramos da nave: pilares de feixe, arcos inteiros e o começo da abóbada que caiu."""
    topo = lambda x: rampa(x, (-6.6, 7.4), (-4.4, 7.9), (-1.5, 7.2), (.4, 6.7), (2.2, 6.9), (3.6, 5.3), (4.6, 4.9), (6.6, 4.2))
    d = fiadas(p, -5.4, 5.4, [-.6] + [.44, .42, .46, .40, .44, .42, .44, .42, .40, .44, .42, .40, .42, .40, .42, .40, .40, .40, .40, .40, .40], .90, .46, topo, 8.); t = p[:, 2] - topo(p[:, 0]) + .1
    d = np.minimum(d, np.maximum(caixa(p, (0, 0, 5.72), (5.5, .66, .13), .05), t))
    for xx in (-4.7, 0, 4.7):
        q = p - V(xx, 0, 0); feixe = menor(*[disco(p, (xx + a, b, 2.5), .27, 3.1, .05) for a, b in ((.40, .40), (-.40, .40), (.40, -.40), (-.40, -.40))], caixa(p, (xx, 0, 2.5), (.56, .56, 3.1), .06)); d = np.minimum(d, np.maximum(feixe, t))
        d = menor(d, caixa(p, (xx, 0, -.10), (.92, .92, .42), .07), caixa(p, (xx, 0, .42), (.80, .80, .11), .05), np.maximum(caixa(p, (xx, 0, 3.55), (.80, .80, .13), .05), t), np.maximum(caixa(p, (xx, 0, 3.80), (.72, .72, .12), .05), t))
    for xx in (-2.35, 2.35): d = np.minimum(d, np.maximum(np.maximum(vao(p, (xx, 0, 0), 1.88, 3.35, .56), 3.6 - p[:, 2]), t)); d = smax(d, -vao(p, (xx, 0, -.8), 1.62, 4.15, 3.), .03)
    # nervura que ainda aponta para o vão
    for j in range(6): a = 5 + j * 11; d = np.minimum(d, caixa(rot(p, (-4.7, -3.45 + 3.1 * np.cos(np.radians(a)), 4.4 + 3.1 * np.sin(np.radians(a))), x=a), (0, 0, 0), (.25, .23, .325), .05))
    B = [((3.2, -1.5, .22), (.46, .36, .30), (14, 20, 35)), ((4.6, 1.6, .16), (.44, .38, .28), (-18, 8, 60)), ((2.0, 1.4, .12), (.36, .30, .24), (10, -24, 15)), ((5.9, -.8, .14), (.42, .32, .26), (22, 5, 80)), ((-1.8, -1.4, .02), (.30, .30, .20), (12, 30, 10))]
    return np.minimum(d, blocos(p, B)), np.zeros(len(p))


def muralha(p):
    """Muro da praça: cantaria grande, uma janela estreita, contraforte e a ponta desfeita."""
    topo = lambda x: rampa(x, (-5, 3.4), (-3.2, 4.6), (-1, 4.3), (.6, 3.4), (1.8, 3.6), (3.0, 1.9), (4.6, .7))
    d = fiadas(p, -4.6, 4.6, [-.7] + [.50, .46, .50, .44, .48, .46, .44, .46, .44, .42, .44, .42], .98, .55, topo, 21.); t = p[:, 2] - topo(p[:, 0]) + .1
    d = np.minimum(d, np.maximum(caixa(p, (0, 0, 4.18), (4.7, .72, .12), .05), t)); d = np.minimum(d, caixa(p, (0, 0, -.32), (4.75, .80, .52), .07))
    d = np.minimum(d, np.maximum(caixa(p, (-2.55, .62, 1.4), (.48, .55, 1.75), .07), (p[:, 1] * .9 + p[:, 2] - 3.6) * .7)); d = smax(d, -vao(p, (-.75, 0, 1.45), .34, 1.0, 3.), .03)
    B = [((3.6, -1.1, .25), (.50, .38, .32), (14, 20, 35)), ((4.6, .9, .18), (.46, .40, .28), (-18, 8, 60)), ((2.4, 1.3, .12), (.40, .32, .26), (10, -24, 15)), ((5.4, -.3, .08), (.36, .34, .24), (22, 5, 80)), ((1.4, -1.2, .04), (.32, .28, .20), (12, 30, 10))]
    return np.minimum(d, blocos(p, B)), np.zeros(len(p))


def megalito(p):
    """Pedra em pé dos que vieram antes, com o sol e as marcas do ano riscadas."""
    q = p.copy(); q[:, 0] -= .04 * p[:, 2]; z = q[:, 2]; w = np.interp(z, [-1, 0, 1.2, 2.6, 3.4, 3.9], [.80, .78, .72, .60, .46, .22]); e = np.interp(z, [-1, 0, 2.4, 3.9], [.40, .38, .32, .17])
    a = L(np.maximum(np.stack([np.abs(q[:, 0]) - w + .16, np.abs(q[:, 1]) - e + .14], 1), 0)) - .15; d = np.maximum(a * .85, np.maximum(-.9 - z, z - 3.75 - .30 * q[:, 0])); d = d + .10 * (fbm(p, .9, 5, 3) - .5) + .05 * (ru(p, 2.3) - .5)
    for k in range(9): d = np.maximum(d, -np.maximum(np.abs(z - .62 - k * .13) - .018, np.maximum(np.abs(q[:, 0]) - (.34 if k % 3 else .46), q[:, 1] + e - .055)))
    s = np.stack([q[:, 0], q[:, 1] + e, z], 1); return smax(d, -sol(s, (0, 0, 2.35), .36, 1, 10, .05), .01), np.zeros(len(p))


def sinocaido(p):
    """O maior dos sete, tombado e meio enterrado, com o jugo partido ao lado."""
    q = rot(p, (0, 0, .62), x=-62, z=14); metal = sino_(q, (0, 0, -.8), 4.6); d = caixa(rot(p, (1.65, .5, .14), x=6, y=10, z=38), (0, 0, 0), (1.15, .17, .17), .04); d = np.minimum(d, caixa(rot(p, (-1.5, -.7, .10), x=14, y=-8, z=20), (0, 0, 0), (.36, .30, .24), .05))
    metal = np.maximum(metal, -.35 - p[:, 2]); return junta(d, metal)


def torreao(p):
    """Pé de torre redonda: porta, seteiras e a escada de pedra colada por dentro até onde o muro caiu."""
    r = L(p[:, :2]); th = np.arctan2(p[:, 1], p[:, 0]); R = 3.35; e = .62; q = np.stack([th * R, r - R, p[:, 2]], 1)
    topo = lambda x: 5.2 + 1.9 * np.sin(x / R - .7) + .8 * np.sin(x / R * 3 + 1.)
    n = 21; larg = 2 * np.pi * R / n; d = fiadas(q, -np.pi * R, np.pi * R, [-.7] + [.50, .46, .48, .44, .46, .44, .46, .44, .46, .44, .42, .44, .42, .44, .42, .40, .40, .40, .40], larg, e, topo, 33.) * .9
    d = np.minimum(d, np.maximum(np.maximum(r - R - e - .22, R - e - .02 - r), np.abs(p[:, 2] + .30) - .55)); d = np.minimum(d, np.maximum(np.maximum(np.abs(r - R) - e - .12, np.abs(p[:, 2] - 3.3) - .13), p[:, 2] - topo(th * R)))
    d = np.minimum(d, np.maximum(vao(p, (0, -R, -.2), 1.05, 2.0, .85), -p[:, 2] - .3)); d = smax(d, -vao(p, (0, -R, -.02), .80, 1.85, 1.6), .03)
    for a in (35, 150): g = rot(p, (0, 0, 0), z=a); d = smax(d, -vao(g, (0, -R, 1.7), .15, .75, 1.2), .02)
    # degraus em espiral
    for k in range(15):
        a = np.radians(-50 + k * 15); c = V(2.28 * np.cos(a), 2.28 * np.sin(a), 0); g = rot(p, (c[0], c[1], .10 + k * .27), z=np.degrees(a)); d = np.minimum(d, caixa(g, (0, 0, -.35), (.55, .36, .48), .04))
    B = [((4.6, -1.2, .18), (.44, .36, .30), (14, 20, 35)), ((4.9, .9, .10), (.40, .34, .26), (-18, 8, 60)), ((-4.4, 1.9, .14), (.42, .34, .26), (10, -24, 15)), ((-1.0, 1.0, .06), (.36, .28, .20), (12, 9, 40))]
    return np.minimum(d, blocos(p, B)), np.zeros(len(p))


def lajes(p):
    """Piso da praça: lajes irregulares, algumas afundadas, com terra entre elas."""
    c = 1.28; i = np.floor(p[:, 0] / c); j = np.floor(p[:, 1] / c); d = np.full(len(p), 9.)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            ii, jj = i + a, j + b; s = lambda k: np.mod(np.sin(ii * 127.1 + jj * 311.7 + k * 74.7) * 43758.5453, 1.)
            cx = (ii + .5 + .16 * (s(1) - .5)) * c; cy = (jj + .5 + .16 * (s(2) - .5)) * c; g = (s(3) - .5) * .20; u, v = p[:, 0] - cx, p[:, 1] - cy; x, y = u * np.cos(g) + v * np.sin(g), -u * np.sin(g) + v * np.cos(g)
            z = p[:, 2] - .02 - .055 * (s(4) - .4) - .05 * (s(5) - .5) * u - .05 * (s(6) - .5) * v; w, h = c * (.40 + .075 * s(7)), c * (.40 + .075 * s(8)); q = np.stack([np.abs(x) - w + .05, np.abs(y) - h + .05, np.abs(z + .07) - .085], 1); k = L(np.maximum(q, 0)) + np.minimum(q.max(1), 0) - .04
            tem = (np.hypot(cx, cy) < 4.6 + 1.5 * s(9)) & (s(10) > .10); d = np.where(tem, np.minimum(d, k), np.minimum(d, 9.))
    return np.minimum(d, .6), np.zeros(len(p))


def escadaria(p):
    """Sete degraus gastos até o adro."""
    d = np.full(len(p), 9.)
    for k in range(5): d = np.minimum(d, caixa(p, (0, .19 * 2 * k * .5 + .9, -.55 + .17 * k), (3.6 - .03 * k, 1.9 - .38 * k * .5, .55), .045) - .015 * (ru(p + k * 3.1, 1.6) - .5))
    for s in (-1, 1): d = np.minimum(d, caixa(p, (s * 3.95, .7, .02), (.34, 1.9, .72), .06)); d = np.minimum(d, ell(p, V(s * 3.95, -.9, 1.05), V(.34, .34, .34)))
    return d, np.zeros(len(p))


TODAS = {
    'guardia': (guardia, (-.80, -.82, -.35), (.80, .82, 3.25), .0125, 16000, .55), 'onca': (onca, (-.66, -.86, -.35), (.66, .86, 2.25), .0105, 13000, .6),
    'capivara': (capivara, (-.50, -.80, -.25), (.50, .80, .85), .0085, 7000, .6), 'coruja': (coruja, (-.36, -.36, -.35), (.36, .36, 1.80), .0078, 9000, .5),
    'cabeca': (cabeca, (-1.2, -1.45, -.65), (1.2, 1.6, 2.1), .016, 14000, 1.3), 'mao': (mao, (-1.0, -1.45, -.5), (1.15, .75, 3.35), .0165, 14000, 1.2),
    'coluna': (coluna, (-.65, -.65, -.4), (.65, .65, 2.75), .0150, 5200, 1.), 'tambor': (tambor, (-.75, -.95, -.35), (1.75, .95, .95), .0150, 5200, 1.),
    'muro': (muro, (-2.55, -1.15, -.35), (3.75, 1.0, 1.95), .0230, 8000, 1.), 'poco': (poco, (-1.0, -1.0, -.35), (1.0, 1.0, .88), .0130, 7000, .7),
    'arcada': (arcada, (-2.2, -1.3, -.4), (3.0, 1.75, 5.1), .0270, 10000, 1.2), 'altar': (altar, (-.9, -.9, -.28), (.9, .9, 1.25), .0115, 9000, .5),
    'torre': (torre, (-2.6, -2.6, -.6), (2.6, 2.6, 14.8), .056, 20000, 1.2), 'arcos': (arcos, (-5.2, -1.9, -.4), (5.9, 1.8, 4.3), .042, 11000, 1.2),
    'arco': (arco, (-9.4, -4.0, -1.2), (9.4, 3.8, 9.0), .105, 12000, 2.), 'agulha': (agulha, (-3.6, -3.4, -1.0), (3.6, 3.2, 9.8), .072, 8000, 2.),
    'batel': (batel, (-2.6, -5.2, -.6), (2.6, 5.2, 2.7), .036, 18000, .5),
    'fachada': (fachada, (-9.9, -3.8, -1.2), (10.1, 2.9, 19.9), .082, 34000, 1.6), 'nave': (nave, (-6.2, -3.9, -.9), (6.8, 2.6, 8.5), .058, 20000, 1.5),
    'muralha': (muralha, (-5.2, -2.0, -1.0), (6.3, 2.2, 5.3), .048, 13000, 1.4), 'megalito': (megalito, (-1.2, -.8, -.9), (1.3, .8, 4.2), .025, 7000, 1.2),
    'sinocaido': (sinocaido, (-2.2, -2.2, -.4), (3.0, 2.2, 2.2), .026, 12000, .5), 'torreao': (torreao, (-5.3, -5.0, -1.0), (5.7, 5.0, 8.6), .062, 22000, 1.4),
    'lajes': (lajes, (-6.6, -6.6, -.12), (6.6, 6.6, .22), .05, 14000, .8), 'escadaria': (escadaria, (-4.6, -1.5, -.4), (4.6, 3.0, 1.6), .04, 8000, 1.)}
