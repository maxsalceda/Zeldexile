"""Pinta o Traje da Corticeira do Kaya: python Tools/Kaya/corticeira/cor_pinta.py [peça...]   -> Builds/kaya/corticeira/tex/kaya_co_<peça>_cor.png
Pincéis, pétalas e montagem da folha vêm de Tools/Anahi/corticeira/cor_pinta.py; aqui fica o desenho de cada pano dele."""
import os, sys
R_ = 'D:/19 - Zeldexile'; FONTE = open(R_ + '/Tools/Anahi/corticeira/cor_pinta.py', encoding='utf-8').read()
def trecho(de, ate, *trocas):
    i = FONTE.index(de); s = FONTE[i:FONTE.index(ate, i) if ate else len(FONTE)]
    for a, b in trocas: assert a in s, a; s = s.replace(a, b)
    return s
exec(trecho('import sys, os', 'def peitoral(', ("/Builds/anahi/corticeira'", "/Builds/kaya/corticeira'"), ("R + '/Builds/anahi/a20_rig.json', encoding='utf-8'))['juntas']", "E + '/juntas.json', encoding='utf-8'))")))
exec(open(os.path.dirname(os.path.abspath(__file__)) + '/campos.py', encoding='utf-8').read())
COURO, MARF_E = h('4a2a22'), h('cdb79c')
def liso(cor, P): return np.tile(cor, (len(P), 1))
def colete(P, c):
    x, y, z = P.T; ax = np.abs(x); co, la = campos_colete(P, np.full(len(P), 1.), J['LeftArm'][0]); a = np.arctan2(x, -(y - .02)) * .15; c = damasco(liso(VINHO, P), a, z, .15, .032); c = c * (1 - .20 * ss(.012, 0, co))[:, None]
    tras = y > .03; c = np.where(tras[:, None], mix(c, h('4a1328'), .8 * linha(ax, .0016)), c); c = np.where((tras & (z < 1.40) & (z > 1.05))[:, None], ponto(c, ax - .060 - .020 * ss(1.1, 1.36, z), z, .010, .0014), c)                    # costas: costura do meio e dois pespontos
    for x0, x1, zt in ((.075, .062, 1.225), (.112, .098, 1.215)): f = np.clip((zt - z) / .165, 0, 1); c = np.where(((y < .02) & (z < zt) & (z > zt - .165) & (la < -.003))[:, None], ouro(c, ax - x0 - (x1 - x0) * f, .0021), c)
    m = damasco(liso(MARF, P), a, z, -.06, .022); m = mix(m, MARF_E, .5 * ss(.007, 0, la)); return np.where((la > 0)[:, None], m, c)
def calca(P, c):
    x, y, z = P.T; ax = np.abs(x); c = liso(NOITE, P); xc = np.interp(z, [.08, .5, .88], [J['LeftFoot'][0], J['LeftLeg'][0], J['LeftUpLeg'][0]]); a = np.arctan2(ax - xc, -(y + .008)); Rr = np.interp(z, [.1, .3, .49, .8], [.045, .062, .062, .098])
    c = np.where((z < .93)[:, None], mix(c, h('241521'), .85 * linha((a - 1.75) * Rr, .0013)), c); c = np.where((z < .93)[:, None], ponto(c, (a - 1.75) * Rr - .005, z, .006, .0009, h('7a5570')), c)
    s = .86 - z; q = (s > 0) & (s < .34) & (a > -.7) & (a < 1.6) & (x > 0); c = np.where(q[:, None], ramo(c, (a - .55) * Rr, s, .33, .016, 1.6, .016, .0026), c)
    b = z > .958; g = np.arctan2(x, -y); m = liso(MARF, P); m = mix(m, MARF_E, .55 * np.maximum(ss(.007, 0, z - .958), ss(.007, 0, 1.034 - z)))
    for zz, am, f in ((1.016, .006, 2), (.998, .005, 3), (.978, .006, 2)): m = mix(m, h('bda488'), .75 * linha(z - zz - am * np.sin(g * f + zz * 90), .0016, .0007))
    return np.where(b[:, None], m, c)
def bota(P, c):
    x, y, z = P.T; ax = np.abs(x); fr = ss(.03, -.05, y); lim = .378 + .030 * fr; a = np.arctan2(ax - .089, -(y + .008)); Rr = np.interp(z, [.1, .3, .45], [.048, .062, .062]); c = damasco(liso(VINHO, P), a * .058, z, .10, .030); c = c * (1 - .16 * ss(.16, .09, z))[:, None]
    c = np.where((z < lim - .004)[:, None], mix(c, h('3d1020'), .85 * linha((np.abs(a) - 1.75) * Rr, .0016)), c); c = np.where((z < lim - .006)[:, None], ponto(c, (np.abs(a) - 1.75) * Rr - .006, z, .007, .0011), c); t = (z > .182) & (z < .205); c = np.where(t[:, None], ponto(liso(COURO, P), np.abs(z - .1935) - .0075, a * .058, .006, .0010, h('b98a5a')), c)
    m = mix(liso(MARF, P), MARF_E, .5 * ss(.008, 0, z - lim)); return np.where((z > lim)[:, None], m, c)
exec(trecho('def pe(', 'def luva(', ('y + .115', 'y + .125')))
def luva(P, c):
    t = ao_longo(P); c = liso(NOITE, P); d = 2.10 - t; c = np.where((np.abs(d) < .06)[:, None], ponto(c, d * .23, P[:, 1], .006, .0010, h('8a6a80')), c); c = mix(c, MARF, t < 1.27); v = liso(VINHO, P); v = damasco(v, P[:, 1], t * .25, .12, .026); v = np.where((np.abs(t - 1.635) < .27)[:, None], ouro(v, (np.abs(t - 1.635) - .245) * .23, .0019), v); return mix(c, v, (t > 1.34) & (t < 1.93))
def bracelete(P, c): t = ao_longo(P); return ouro(liso(VINHO, P), (t - .56) * .245, .0022)
TAG = dict(colete=colete, calca=calca, bota=bota, pe=pe, tornozelo=tornozelo, luva=luva, bracelete=bracelete)
exec(trecho('# ---------------------------------------------------------------- amostras', 'quais = sys.argv', ('6b3fc4', 'e08a1e'), ('b79bff', 'ffd98a'), ('3f2191', '9a4a10'), ('anahi_co_', 'kaya_co_')))
for q in sys.argv[1:] or list(TAM): pinta(q)
