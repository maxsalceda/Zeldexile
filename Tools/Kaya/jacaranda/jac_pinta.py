"""Pinta o Traje do Jacarandá do Kaya: python Tools/Kaya/jacaranda/jac_pinta.py [peça...]   -> Builds/kaya/jacaranda/tex/kaya_ja_<peça>_cor.png
Cores, estrelas, luas e panos vêm de Tools/Anahi/jacaranda/jac_pinta.py: os dois trajes são um par. Aqui fica o desenho de cada pano dele."""
import math, os, sys
AQ_ = os.path.dirname(os.path.abspath(__file__)); f_ = open(AQ_ + '/../../Anahi/jacaranda/jac_pinta.py', encoding='utf-8').read(); f_ = f_[:f_.index('TAG = dict')]
for a_, b_ in [("os.path.dirname(os.path.abspath(__file__))", "AQ_ + '/../../Anahi/jacaranda'"), ("'/Builds/anahi/jacaranda'", "'/Builds/kaya/jacaranda'"), ("\"anahi_ja_\"", "\"kaya_ja_\""),
               ("fonte = troca(fonte, [", "fonte = troca(fonte, [(\"json.load(open(R + '/Builds/anahi/a20_rig.json', encoding='utf-8'))['juntas']\", \"json.load(open(E + '/juntas.json', encoding='utf-8'))\"), "),
               ("('5468c8', '86a2f4', 'bccbff')", "('4a2f96', '7a58d2', 'a98bf0')"), ("h('31318a'), h('23224f'), h('9cb4f7')", "h('24367c'), h('1b1b3c'), h('7a58d2')")]: assert a_ in f_, 'jac_pinta.py da Anahí mudou: ' + a_; f_ = f_.replace(a_, b_)
exec(f_); exec(open(AQ_ + '/campos.py', encoding='utf-8').read()); COURO = h('1d1a33')
def gibao(P, c):
    x, y, z = P.T; ax = np.abs(x); co, la = campos_gibao(P, np.full(len(P), 1.), J['LeftArm'][0]); a = np.arctan2(x, -(y - .02)) * .15; c = damasco(cheio(VINHO, len(P)), a, z, .13, .032); c = c * (1 - .20 * ss(.012, 0, co))[:, None]; c = c * (1 - .20 * ss(1.06, 1.00, z))[:, None]
    tras = y > .03; c = np.where(tras[:, None], mix(c, h('1c1d52'), .8 * linha(ax, .0016)), c); c = np.where((tras & (z < 1.30) & (z > 1.03))[:, None], ponto(c, ax - .060 - .020 * ss(1.1, 1.36, z), z, .010, .0014), c)
    c = np.where(((y < .02) & (z < 1.225) & (z > 1.03) & (la < -.003))[:, None], ponto(c, ax - .078 - .012 * ss(1.03, 1.22, z), z, .010, .0014), c); r = damasco(cheio(ROXO, len(P)), a, z, .12, .022); r = mix(r, h('4a2c92'), .55 * ss(.006, 0, la)); return np.where((la > 0)[:, None], r, c)
def manga(P, c):
    t = ao_longo(P); g = np.cos(9 * volta_braco(P)); c = cheio(VINHO, len(P)); s = ss(.2, .9, t); c = mix(c, h('1c1d52'), ss(.15, .95, -g) * s * .65); c = mix(c, h('4648a6'), ss(.55, 1, g) * s * .40); r = cheio(ROXO, len(P)); r = mix(r, h('47298c'), ss(.15, .95, -g) * .55); c = mix(c, r, t > 1.36); return c
def manto(P, c):
    x, y, z = P.T; costas_ = ss(-.03, .05, y); ax = np.abs(x); barra = 1.298 + .050 * (1 - costas_) - .055 * np.exp(-(ax / .09) ** 2) * costas_; t = ao_longo(P); d = np.minimum(z - barra, np.where(t > -.2, (.34 - t) * .247, 1.)); a = np.arctan2(x, -(y - .02)) * .17; c = damasco(cheio(ROXO, len(P)), a, z, .12, .026); c = mix(c, h('4a2c92'), .55 * ss(.075, .030, d)); return mix(c, VINHO, d < .030)
def calca(P, c):
    x, y, z = P.T; ax = np.abs(x); c = cheio(PRETO * 1.25, len(P)); xc = np.interp(z, [.08, .5, .88], [J['LeftFoot'][0], J['LeftLeg'][0], J['LeftUpLeg'][0]]); a = np.arctan2(ax - xc, -(y + .008)); R_ = np.interp(z, [.1, .3, .49, .8], [.045, .062, .062, .098]); c = np.where((z < .93)[:, None], mix(c, h('0d0b16'), .85 * linha((a - 1.75) * R_, .0014)), c); return np.where((z < .93)[:, None], ponto(c, (a - 1.75) * R_ - .005, z, .006, .0009, h('6a62a8')), c)
def cinto(P, c): z = P[:, 2]; s = np.arctan2(P[:, 0], -P[:, 1]) * .15; c = cheio(COURO, len(P)); return ponto(ponto(c, z - .9585, s, .007, .0011, h('8a83c4')), z - 1.0075, s, .007, .0011, h('8a83c4'))
CONST = [(100, .60), (84, .665), (108, .72), (128, .655), (146, .70)]
def casaco(P, c):
    """noite no alto, lilás na barra; uma constelação de cada lado e estrelas soltas perto da barra"""
    A_, q, D = P.T; w = np.radians(A_ * 1.0); a, b, d = [h(k) for k in ('1d2c62', '3a3a9c', '7d58d2')]; c = cheio(a, len(P)); c = mix(c, b, ss(.02, .55, q)); c = mix(c, d, ss(.58, 1.02, q)); g = np.cos(w * 15); c = mix(c, a, ss(.2, 1, -g) * .30 * ss(.1, .4, q)); R_ = .150 + .130 * D / .5; zz = .985 - D
    for lado in (1, -1):
        L = [((lado * az) % 360, h_ - .08) for az, h_ in CONST]
        for (a0, z0), (a1, z1) in zip(L, L[1:]): s = np.radians((A_ - a0 + 180) % 360 - 180) * R_; dx, dz = np.radians((a1 - a0 + 180) % 360 - 180) * .245, z1 - z0; f = np.clip((s * dx + (zz - z0) * dz) / (dx * dx + dz * dz), 0, 1); c = mix(c, OURO, .85 * linha(np.hypot(s - f * dx, zz - z0 - f * dz), .0018))
        for (a0, z0), r in zip(L, (.024, .015, .019, .014, .022)): c = estrela(c, np.radians((A_ - a0 + 180) % 360 - 180) * R_, zz - z0, r)
    for k in range(26): a0 = 58 + k * 9.6 + 5 * math.sin(k * 5.3); q0 = .74 + .17 * ((k * .618) % 1); H_ = D / np.maximum(q, 1e-3); c = estrela(c, np.radians(A_ - a0) * R_, (q - q0) * H_, .0050 + .0045 * ((k * .37) % 1), OURO_C, .85)
    B = D / np.maximum(q, 1e-3) - D; return ouro(c, B - .014, .0019)
def forro(P, c): A_, q, D = P.T; a, b, d = [h(k) for k in ('4a2f96', '7a58d2', 'a98bf0')]; c = cheio(a, len(P)); c = mix(c, b, ss(.05, .5, q)); c = mix(c, d, ss(.55, 1., q)); return mix(c, a, ss(.2, 1, -np.cos(np.radians(A_) * 15)) * .30)
def bota(P, c):
    x, y, z = P.T; ax = np.abs(x); fr = ss(.03, -.05, y); lim = .378 + .030 * fr; a = np.arctan2(ax - .089, -(y + .008)); R_ = np.interp(z, [.1, .3, .45], [.048, .062, .062]); c = cheio(VINHO, len(P)); c = c * (1 - .18 * ss(.17, .09, z))[:, None]; c = np.where((z < lim - .004)[:, None], mix(c, h('17184a'), .85 * linha((np.abs(a) - 2.9) * R_, .0016)), c)
    for k in (.193, .300): c = np.where((np.abs(z - k) < .0120)[:, None], ponto(cheio(COURO, len(P)), np.abs(z - k) - .0085, a * .058, .006, .0010, h('8a83c4')), c)
    m = damasco(cheio(ROXO, len(P)), a * .058, z, .12, .020); m = mix(m, h('47298c'), .5 * ss(.010, 0, z - lim)); return np.where((z > lim)[:, None], m, c)
def pe(P, c): x, y, z = P.T; c = cheio(VINHO, len(P)); c = c * (1 - .20 * ss(.05, .01, z))[:, None]; b = y + .125 + .010 * np.cos((np.abs(x) - .105) / .035); c = mix(c, h('1c1d52'), b < 0); return ouro(c, b, .0022)
def luva(P, c): t = ao_longo(P); c = cheio(PRETO * 1.2, len(P)); d = 2.10 - t; c = np.where((np.abs(d) < .06)[:, None], ponto(c, d * .23, P[:, 1], .006, .0010, h('6a62a8')), c); r = damasco(cheio(ROXO, len(P)), volta_braco(P) * .035, t * .22, .10, .018); return mix(c, r, (t > 1.76) & (t < 1.95))
TAG = dict(gibao=gibao, manga=manga, manto=manto, gola=liso(VINHO), calca=calca, cinto=cinto, casaco=casaco, forro=forro, bota=bota, pe=pe, tornozelo=liso(ROXO), luva=luva, aba=aba, copa=copa, fita=fita)
for q in sys.argv[1:] or ['peitoral', 'calca', 'botas', 'luvas', 'chapeu']: pinta(q)
