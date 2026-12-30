"""Pinta o Traje do Jacarandá: python Tools/Anahi/jacaranda/jac_pinta.py [peça...]   -> Builds/anahi/jacaranda/tex/anahi_ja_<peça>_cor.png
As ferramentas de pintura são as de Tools/Anahi/corticeira/cor_pinta.py."""
import os, sys
AQUI = os.path.dirname(os.path.abspath(__file__)); fonte = open(AQUI + '/../corticeira/cor_pinta.py', encoding='utf-8').read()
def troca(s, pares):
    for a, b in pares: assert a in s, 'cor_pinta.py mudou: ' + a; s = s.replace(a, b)
    return s
fonte = troca(fonte, [("'/Builds/anahi/corticeira'", "'/Builds/anahi/jacaranda'"), ("anahi_co_", "anahi_ja_"), ("diadema=1024", "chapeu=2048"),
    ("h('6a1f38'), h('3b2536'), h('efe3cf'), h('d9a34a'), h('ffe29a'), h('8a5426'), h('c22a3c')", "h('31318a'), h('23224f'), h('9cb4f7'), h('bcc4ee'), h('f4f6ff'), h('5a5fa8'), h('7044c4')"),
    ("('6b1226', 'c4283d', 'ea5563')", "('3a2784', '7446ca', 'ab8ef2')"), ("('b79a86', 'eadac4', 'f7eedf')", "('5468c8', '86a2f4', 'bccbff')"), ("g = h('f0bd60'); d = np.abs(u)", "g = h('cfd3f8'); d = np.abs(u)"),
    ("np.tile(h('6b3fc4'), (q, q, 1)); e = mix(e, h('b79bff')", "np.tile(h('2f7fe6'), (q, q, 1)); e = mix(e, h('9fdcff')"), ("h('3f2191')", "h('1c3f9e')"), ("= h('3a2226'); im[T - q:, q:2 * q] = MARF", "= h('171633'); im[T - q:, q:2 * q] = ROXO")])
cabeca, cauda = fonte.split("quais = sys.argv[1:]"); exec(cabeca)
ROXO, PRETO = h('6f43c0'), h('15121f')
def cheio(cor, n): return np.tile(cor, (n, 1)).astype(np.float64)
def estrela(c, du, dv, r, cor=OURO_C, a=1.):
    """estrela bordada de quatro pontas; du, dv em metros a partir do centro"""
    return mix(c, cor, a * (1 - ss(.85, 1.15, (np.sqrt(np.abs(du) / r) + np.sqrt(np.abs(dv) / r)))))
def crescente(c, du, dv, r, cor=OURO_C, a=1.): return mix(c, cor, a * (np.hypot(du, dv) < r) * (np.hypot(du - r * .45, dv - r * .10) > r * .82))
def corpete(P, c):
    x, y, z = P.T; ax = np.abs(x); meio = np.exp(-(ax / .05) ** 2) * (y < 0); topo = 1.232 + .020 * np.exp(-((ax - .078) / .042) ** 2) - .034 * np.exp(-(ax / .030) ** 2) - .022 * ss(0, .05, y); baixo = 1.012 - .040 * meio; a = np.arctan2(x, -(y + .01)) * .14
    az_ = damasco(cheio(VINHO, len(P)), a, z, .15) * (1 - .18 * ss(.05, .0, z - baixo))[:, None]; c = mix(cheio(NOITE, len(P)), az_, z > baixo); p = np.minimum.reduce([topo - .016 - z, z - baixo - .010, .014 + .040 * ss(1.075, 1.20, z) - ax, -y - .01]); r = damasco(cheio(ROXO, len(P)), a, z, .12, .020) * (1 - .22 * ss(.010, 0, p))[:, None]; c = mix(c, r, p > 0)
    c = np.where((z > baixo)[:, None], ouro(c, topo - .0095 - z, .0018), c)
    for x0, c0 in ((.090, .012),): f = np.clip((z - 1.035) / .165, 0, 1); q = (p < -.002) & (z > baixo + .008) & (z < topo - .014) & (y < -.01); c = np.where(q[:, None], ouro(c, ax - (x0 - c0 * np.sin(np.pi * f)), .0017), c)
    q = (y > .02) & (z > baixo); c = np.where((q & (ax < .030) & (z < topo - .014))[:, None], ponto(ponto(c, ax - .012, z, .010, .0016), ax - .020, z, .010, .0010), c); zz = np.abs(((z - 1.03) / .018) % 1 * 2 - 1) * .012; return np.where((q & (ax < .014) & (z < topo - .012))[:, None], mix(c, OURO, linha(ax - zz, .0020)), c)
def volta_braco(P):
    r = np.zeros(len(P))
    for s, L_ in ((1, 'Left'), (-1, 'Right')): a_, b_ = J[L_ + 'Arm'], J[L_ + 'ForeArm']; d_ = (b_ - a_) / np.linalg.norm(b_ - a_); e1 = np.cross(d_, [0, 1., 0]); e1 /= np.linalg.norm(e1); e2 = np.cross(d_, e1); q = P[:, 0] * s > 0; r[q] = np.arctan2((P[q] - a_) @ e2, (P[q] - a_) @ e1)
    return r
def manga(P, c): t = np.clip((ao_longo(P) - .17) / .33, 0, 1); g = np.cos(13 * volta_braco(P)); f = .30 + .70 * np.abs(2 * t - 1) ** 1.3; c = cheio(ROXO, len(P)); c = mix(c, h('3f2788'), ss(.1, .9, -g) * f * .75); return mix(c, h('9a78e6'), ss(.55, 1, g) * (1 - np.abs(2 * t - 1)) * .55)
def liso(cor): return lambda P, c: cheio(cor, len(P))
def cinto(P, c): z = P[:, 2]; c = cheio(NOITE, len(P)); s = np.arctan2(P[:, 0], -P[:, 1]) * .14; return ponto(ponto(c, z - .957, s, .006, .0010), z - .985, s, .006, .0010)
def ceu_da_perna():
    """estrelas, luas e uma constelação da meia, em (volta da perna em metros, altura): mais cheias perto da barra, rareando para a bota"""
    r = np.random.default_rng(21); L = []
    while len(L) < 64:
        s, z = r.uniform(-.19, .19), .27 + .375 * r.uniform() ** .72; t = r.choice([.0030, .0045, .0070, .0100], p=[.42, .30, .19, .09])
        if all((s - a) ** 2 + (z - b) ** 2 > (.010 + t + k) ** 2 for a, b, k in L): L.append((s, z, t))
    return L
ASTROS = ceu_da_perna(); FIO = [(-.050, .610), (-.028, .588), (-.036, .556), (-.008, .540), (.014, .562), (.034, .536)]
def meia(P, c):
    """preta, com o céu da noite: um roxo fundo que sobe para a barra, estrelas de prata e uma constelação na frente da coxa"""
    x, y, z = P.T; lx = np.abs(x) - .091; a = np.arctan2(lx, -(y + .008)); R_ = np.interp(z, [.1, .3, .49, .8], [.045, .055, .060, .092]); s = a * R_
    c = cheio(PRETO, len(P)); c = mix(c, h('2b1f52'), .62 * ss(.44, .665, z + .012 * np.sin(a * 3 + 1))); c = c * (1 - .22 * ss(.2, 1., -np.cos(a)))[:, None]
    for (s0, z0), (s1, z1) in zip(FIO, FIO[1:]): dx, dz = s1 - s0, z1 - z0; f = np.clip(((s - s0) * dx + (z - z0) * dz) / (dx * dx + dz * dz), 0, 1); c = mix(c, h('7f7ac8'), .75 * linha(np.hypot(s - s0 - f * dx, z - z0 - f * dz), .0009))
    for s0, z0 in FIO: c = estrela(c, s - s0, z - z0, .0075)
    for k, (s0, z0, t) in enumerate(ASTROS):
        if min(np.hypot(s0 - p, z0 - q) for p, q in FIO) < .017 or abs(s0) > np.pi * np.interp(z0, [.1, .3, .49, .8], [.045, .055, .060, .092]) - .008: continue
        c = crescente(c, s - s0, z - z0, .0085) if t > .009 and k % 2 else estrela(c, s - s0, z - z0, t, OURO_C, .95 if t > .004 else .75)
    q = cheio(h('0e0c18'), len(P)); c = np.where((z > .651)[:, None], q, c)
    for k in (.6535, .6735): c = np.where((np.abs(z - k) < .004)[:, None], ouro(c, z - k, .0012), c)
    n = 14; k = np.floor(a / (2 * np.pi) * n); du = (a / (2 * np.pi) * n - k - .5) * 2 * np.pi / n * R_; return np.where((z > .651)[:, None], np.where((k % 2 == 0)[:, None], crescente(c, du, z - .6635, .0062), estrela(c, du, z - .6635, .0060)), c)
def prega(P, cores, fundo):
    u, q, D = P.T; a, b, d = [h(k) for k in cores]; c = cheio(b, len(P)); c = mix(c, a, 1 - ss(.02, .52, q)); c = mix(c, d, ss(.52, 1.02, q)); t = np.abs((u % 1) * 2 - 1); return mix(c, a, fundo * (1 - ss(.0, .42, t)) * ss(.03, .25, q))
def saia(P, c):
    u, q, D = P.T; c = prega(P, ('2f2276', '6f44c6', 'ab8ef4'), .55); k = np.floor(u + .5); du = (u + .5 - k - .5) * .055; H_ = D / np.maximum(q, 1e-3); dv = D - (H_ - .034); par = k % 2 == 0; c = np.where(par[:, None], crescente(c, du, dv, .0095), estrela(c, du, dv, .0105)); c = estrela(c, du, D - (H_ - .070 - .012 * (k % 3)), .0055, OURO_C, .85); b = H_ - D; return ouro(c, b - .0115, .0019)
def forro(P, c): return prega(P, ('3f55b8', '7d99f4', 'c4d2ff'), .45)
def pe_da_meia(P, c):
    """o pé da meia, dentro da sandália: preto como a perna, com umas estrelas no peito do pé"""
    x, y, z = P.T; ax = np.abs(x); c = cheio(PRETO, len(P)); c = c * (1 - .22 * ss(.05, .0, z))[:, None]; alto = z > .026
    for u0, v0, t in ((.088, -.068, .0062), (.106, -.050, .0040), (.078, -.040, .0036), (.099, -.092, .0036), (.118, -.080, .0044)): c = np.where(alto[:, None], estrela(c, ax - u0, y - v0, t), c)
    return c
def babado(P, c):
    a, f, _ = P.T; g = np.cos(a * 24 + .6 * np.sin(a * 3)); c = cheio(ROXO, len(P)); c = mix(c, h('3f2788'), ss(.1, .95, -g) * ss(0, .5, f) * .70); c = mix(c, h('a585f0'), ss(.4, 1, g) * ss(.2, 1, f) * .65); return c
def luva(P, c): t = ao_longo(P); c = cheio(NOITE, len(P)); r = damasco(cheio(ROXO, len(P)), volta_braco(P) * .035, t * .22, .10, .018); c = mix(c, r, t < 1.34); return np.where((t > 1.34)[:, None], ponto(c, (t - 1.375) * .22, volta_braco(P) * .035, .0055, .0010), c)
def aba(P, c):
    a, f, _ = P.T; s = a * .24; c = cheio(VINHO, len(P)); c = c * (1 - .22 * ss(.16, .0, f))[:, None]; c = ponto(c, (f - .92) * .212, s, .0070, .0012); n = 24; k = np.floor(a / (2 * np.pi) * n); du = (a / (2 * np.pi) * n - k - .5) * 2 * np.pi / n * (.105 + .212 * f); dv = (f - .74) * .212; return np.where((k % 2 == 0)[:, None], crescente(c, du, dv, .0095), estrela(c, du, dv, .0085))
rng = np.random.default_rng(7); CEU = [(rng.uniform(0, 2 * np.pi), rng.uniform(.22, .86), rng.uniform(.0035, .0085)) for _ in range(46)]
def copa(P, c):
    a, t, _ = P.T; R_ = .108 * (1 - t) ** 1.1 + .006; c = cheio(VINHO, len(P)); c = mix(c, h('4a35a6'), .75 * ss(.25, 1., t)); c = c * (1 - .20 * ss(.22, .15, t))[:, None]
    for a0, t0_, r in CEU: d = (a - a0 + np.pi) % (2 * np.pi) - np.pi; c = estrela(c, d * R_, (t - t0_) * .60, r, OURO_C, .9)
    return c
def fita(P, c): a, t, _ = P.T; return damasco(cheio(ROXO, len(P)), a * .105, t * .60, .13, .021)
TAG = dict(peitoral=corpete, gola=liso(NOITE), manga=manga, punho=liso(VINHO), calcao=liso(NOITE), cinto=cinto, meia=meia, saia=saia, forro=forro, babado=babado, bota=pe_da_meia, luva=luva, aba=aba, copa=copa, fita=fita)
for q in sys.argv[1:] or ['peitoral', 'calca', 'botas', 'luvas', 'chapeu']: pinta(q)
