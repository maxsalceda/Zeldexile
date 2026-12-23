"""Botas do Kaya, um par para cada conjunto (só o lado esquerdo é modelado).

    blender -b --factory-startup -P Tools/Kaya/ex_botas.py -- vaqueiro|basico|frio [fotos]     ->  Builds/kaya/extremos/<conjunto>_botas.npz

O cabedal é uma superfície só (o campo F, em milímetros), fundida do cano, medido na perna, com o pé, desenhado como uma forma de
sapateiro: bico redondo puxado para o dedão, peito alto e calcanhar. Pele nenhuma sobra por fora dela. A sola, a vira, os cadarços e as
correias são partes à parte. O cano cabe por dentro da perneira do vaqueiro, e o da bota alta acaba onde começa a barra da calça.
  vaqueiro  botina de couro com elástico dos lados e puxador
  basico    bota alta do campo, de amarrar
  frio      bota alta de penas (as penas são uma parte à parte: debaixo da perneira a bota vai sem elas)
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ex_comum import *  # noqa: E402,F403
from kaya_mao import rede, relaxa, gradiente  # noqa: E402

tipo = [a for a in sys.argv if a in CONJUNTOS][0]
base = Base(); J = base.J; pele = base.corpo; SOLA = 20.0
perna = [n for n in base.ossos if n.startswith(('LeftLeg', 'LeftFoot', 'LeftToe', 'LeftAnkle', 'LeftKnee'))]; da_perna = (nucleo(pele.W, base, perna) > 0.5) & (pele.X[:, 2] < 0.46); P_ = pele.X[da_perna] * 1000; bvh_pele = arvore(pele.X, pele.F)
# ---------------- o eixo do pé e a forma (mm) ----------------
CALC = np.array([91.0, 23.5]); A = unit(np.array([0.135, -0.991])); B_ = np.array([-A[1], A[0]])      # do calcanhar para o bico; para o lado de fora
u_de = lambda p: (p[..., 0] - CALC[0]) * A[0] + (p[..., 1] - CALC[1]) * A[1]
w_de = lambda p: (p[..., 0] - CALC[0]) * B_[0] + (p[..., 1] - CALC[1]) * B_[1]
pe = P_[P_[:, 2] < 62]; CALC = CALC + A * u_de(pe).min(); pu, pw = u_de(pe), w_de(pe); BICO = pu.max() + 9.0; print('[bota] pé de %.0f mm; dedão em w = %.0f' % (pu.max() - pu.min(), pw[pu.argmax()]))
Us = np.arange(0, 277, 12.0); dentro_, fora_, topo_ = [], [], []
for u in Us:
    m = np.abs(pu - np.clip(u, 6, pu.max() - 18)) < 7; dentro_.append(pw[m].min()); fora_.append(pw[m].max())
    q = P_[(np.abs(u_de(P_) - np.clip(u, 6, pu.max() - 12)) < 6) & (P_[:, 2] < 118)]; topo_.append(q[:, 2].max())
lisa = lambda v, s=1.2: alisa_linha(np.array(v, float)[:, None], s, False)[:, 0]
CRISTA = np.interp(Us, [0, 60, 130, 180, 220, 262], [0, 2, 0, -9, -17, -23]); DENTRO, FORA = lisa(dentro_) - 5.0, lisa(fora_) + 6.4
ALTO = np.maximum(lisa(topo_) + 5.5, np.interp(Us, [0, 170, 200, 262], [0, 47, 43, 40]))


def plano(u, w, mais=0.0):
    """0 no meio do pé, 1 no contorno (superelipse no bico e no calcanhar)."""
    c = np.interp(u, Us, CRISTA); d, f = np.interp(u, Us, DENTRO) - mais, np.interp(u, Us, FORA) + mais; tw = np.where(w < c, (c - w) / (c - d), (w - c) / (f - c)); rt, rh = 50.0, 40.0
    tu = np.where(u > BICO + mais - rt, (u - (BICO + mais - rt)) / rt, np.where(u < rh - 5.0 - mais, (rh - 5.0 - mais - u) / rh, 0.0)); return (np.abs(tw) ** 2.5 + np.abs(tu) ** 2.5) ** (1 / 2.5)


# ---------------- o cano, medido na perna ----------------
TOPO = {'vaqueiro': 168.0, 'basico': 316.0, 'frio': 314.0}[tipo]; ZC = np.arange(92, 352, 8.0); VOLTAS = 48; G = np.linspace(0, 2 * math.pi, VOLTAS, endpoint=False); DIR = np.stack([np.sin(G), -np.cos(G), 0 * G], 1)      # 0 grau: a frente; 90: o lado de fora
CEN, RAI = [], []
for z in ZC:
    s = P_[np.abs(P_[:, 2] - z) < 4]; s = s if z > 118 else P_[np.abs(P_[:, 2] - 118) < 4]; c = np.array([*((s.min(0) + s.max(0)) / 2)[:2], max(z, 104)]); CEN.append(c); RAI.append(1000 * raio_em_volta(bvh_pele, np.repeat(c[None] / 1000, VOLTAS, 0), DIR, 0.085))
CEN = alisa_linha(np.array(CEN), 1.5, False); RAI = np.array(RAI); RAI = np.where(np.isfinite(RAI), RAI, np.nanmedian(RAI)); RAI = np.minimum(RAI, 72); C2 = np.concatenate([RAI[:, -6:], RAI, RAI[:, :6]], 1); RAI = np.stack([alisa_linha(l[:, None], 1.6, False)[:, 0] for l in C2])[:, 6:-6]; RAI = np.stack([alisa_linha(RAI[:, j:j + 1], 1.2, False)[:, 0] for j in range(VOLTAS)], 1)
FOLGA = np.interp(ZC, [92, 120, 160, 220, 316], {'vaqueiro': [7.0, 7.6, 6.6, 6, 6], 'basico': [7.5, 8.5, 7.5, 5.2, 4.4], 'frio': [8, 9, 8, 6, 4.6]}[tipo])[:, None] + RAI


def cano(p):
    z = np.clip(p[:, 2], ZC[0], ZC[-1]); i = np.clip(((z - ZC[0]) / 8).astype(int), 0, len(ZC) - 2); t = (z - ZC[0]) / 8 - i; c = CEN[i, :2] * (1 - t)[:, None] + CEN[i + 1, :2] * t[:, None]
    c = c + np.stack([0 * z, np.interp(p[:, 2], [0, 40, 92], [4.0, 3.0, 0.0])], 1); d = p[:, :2] - c; r = np.hypot(*d.T); g = (np.arctan2(d[:, 0], -d[:, 1]) % (2 * math.pi)) / (2 * math.pi) * VOLTAS; j = g.astype(int) % VOLTAS; s = g - np.floor(g); k = (j + 1) % VOLTAS
    R = (FOLGA[i, j] * (1 - s) + FOLGA[i, k] * s) * (1 - t) + (FOLGA[i + 1, j] * (1 - s) + FOLGA[i + 1, k] * s) * t; R = np.where(p[:, 2] < 92, R * np.interp(p[:, 2], [0, 92], [0.86, 1.0]), R); return r - R


def campo(p):
    u, w = u_de(p), w_de(p); q = plano(u, w); alto = np.interp(u, Us, ALTO); h = np.maximum(p[:, 2], 0) / alto; f = ((q ** 2.35 + h ** 2.35) ** (1 / 2.35) - 1) * 32.0
    return smin(f, cano(p), 6.0 + 4.0 * suave(60, 110, p[:, 2]))


lo, hi = np.array([18, -232, -9.0]), np.array([190, 72, TOPO + 9]); V, Qd = rede(campo, lo, hi, 3.6); V = relaxa(V, Qd, campo, 14)
Fb = np.concatenate([Qd[:, [0, 1, 2]], Qd[:, [0, 2, 3]]]); X = V / 1000
if np.cross(X[Fb[0, 1]] - X[Fb[0, 0]], X[Fb[0, 2]] - X[Fb[0, 0]]) @ gradiente(campo, V[Fb[0, :1]])[0] < 0: Fb = Fb[:, ::-1]
dentro = campo(P_[(P_[:, 2] < TOPO - 4) & (P_[:, 2] > 4)]); print('[bota] %s: a pele fica de %.1f a %.1f mm para dentro do couro; %d pontos de fora' % (tipo, -dentro.max(), -np.percentile(dentro, 5), (dentro > -1.0).sum())); q_ = P_[(P_[:, 2] < TOPO - 4) & (P_[:, 2] > 4)][dentro > -1.0]; print('[bota]    u %s w %s z %s' % tuple(np.percentile(v, (0, 50, 100)).round() for v in (u_de(q_), w_de(q_), q_[:, 2])) if len(q_) else '[bota]    nenhum')
# ---------------- pesos: os da pele, sem os artelhos, bem alisados; o bico dobra por igual na largura toda ----------------
io = base.io; Wp = pele.W.copy(); tb = io['LeftToeBase']; art = [io[n] for n in base.ossos if n.startswith('LeftToe') and n != 'LeftToeBase']; Wp[:, tb] += Wp[:, art].sum(1); Wp[:, art] = 0; UJ = u_de(J['LeftToeBase'][:2] * 1000)


def pesos_da_sola(X):
    r = np.zeros((len(X), len(base.ossos))); b = suave(UJ - 24, UJ + 20, u_de(X * 1000)); r[:, tb], r[:, io['LeftFoot']] = b, 1 - b; return r


def pesos(X, F, voltas):
    W = NaMalha(X, pele.X, pele.F, bvh_pele).leva(Wp); al = Alisa(F, len(X)); W = np.stack([al.passa(W[:, k], voltas, 0.5) if W[:, k].any() else W[:, k] for k in range(W.shape[1])], 1); pe_ = W[:, [io['LeftFoot'], tb]].sum(1); b = suave(UJ - 24, UJ + 20, u_de(X * 1000)) * suave(110, 60, X[:, 2] * 1000); W[:, tb] = pe_ * b; W[:, io['LeftFoot']] = pe_ * (1 - b)
    q = suave(104, 38, X[:, 2] * 1000)[:, None]; return quatro(W * (1 - q) + pesos_da_sola(X) * q)      # junto da vira o couro anda com a sola, senão o calcanhar se solta dela


W = pesos(X, Fb, 26); partes = []
# ---------------- recortes: a boca do cano e o fundo (a sola tapa) ----------------
azul = np.degrees(np.arctan2(X[:, 0] - 0.093, -(X[:, 1] - 0.006))) % 360; onda = {'vaqueiro': 7.0 * np.cos(np.radians(2 * azul)), 'basico': 3.0 * np.cos(np.radians(azul)), 'frio': 0 * azul}[tipo]
for f in ((TOPO + onda) / 1000 - X[:, 2], None):
    if f is None: f = X[:, 2] + 0.0068
    X, Fb, e, _ = recorta_por(X, Fb, f, {'W': W}); X, Fb, e = solda_curtas(X, Fb, e, 0.9 * mm); W = e['W']
U_, W_, Z_ = u_de(X * 1000), w_de(X * 1000), X[:, 2] * 1000; az = np.degrees(np.arctan2(X[:, 0] - 0.093, -(X[:, 1] - 0.006))) % 360
al = Alisa(Fb, len(X)); N = al.passa(normais_np(X, Fb), 3); N = unit(N)
# relevo: biqueira e contraforte são uma segunda camada de couro, 1,1 mm mais alta (distâncias com sinal, em mm, positivas dentro da peça)
cap = U_ - (BICO - 62 + 0.0042 * (W_ + 8) ** 2) - 0.10 * Z_; contra = np.minimum(68 - U_ - 0.004 * (Z_ - 20) ** 2, 62 - Z_); lado_ = np.abs(((az + 0) % 180) - 90); goma = np.minimum(24.0 - lado_ * 0.72 - np.clip(70 - Z_, 0, 99) * 0.55, Z_ - 62) if tipo == 'vaqueiro' else np.full(len(X), -99.0)
camada = np.maximum(suave(-1.2, 1.2, cap), suave(-1.2, 1.2, contra)); X = X + N * (camada * 1.1 * mm)[:, None]; X = X - N * (suave(-1.5, 1.5, goma) * 1.0 * mm)[:, None]
c = Parte('cabedal_E', X, Fb, W, 'cabedal'); c.luz = (al, 2); topo = [l for l, _ in beiradas(Fb, len(X)) if X[l, 2].mean() > 0.1][0]; d_t, s_t = perto_da_linha(X, X[topo], True); c.campo.update(u=U_, w=W_, z=Z_, az=az, cap=cap, contra=contra, goma=goma, boca=d_t * 1000, sb=s_t); c.ilhas = uv_caixa(c, 200); partes.append(c); bvh = arvore(X, Fb); Nc = c.normais()
partes.append(forro(c, (d_t, 0.042), 2.4 * mm)); partes[-1].pose = None


def fio(nome, P, Nn, perfil, tinta, fechada=False, passo=2.4 * mm, rep=0.12, **mais):
    P, _, (Nn,) = reamostra(P, passo, fechada, [Nn]); p = cordao(nome, P, unit(Nn), quatro(NaMalha(P, c.X, c.F, bvh).leva(c.W)), perfil, fechada, tinta, rep, **mais); partes.append(p); return p


def contorno(nome, f, perfil, tinta, onde=None, **mais):
    """Um vivo ao longo de f = 0 sobre o cabedal."""
    for i, (P, (Nn,), fechada) in enumerate(isolinha(X, Fb, f, {'N': Nc})):
        if len(P) < 12: continue
        P, _, (Nn,) = reamostra(P, 2.4 * mm, fechada, [Nn]); P = alisa_linha(P, 1.4, fechada); Nn = unit(alisa_linha(Nn, 1.4, fechada))
        if onde is not None:
            k = onde(P * 1000)
            if k.sum() < 8: continue
            P, Nn = P[k], Nn[k]; fechada = fechada and k.all()
        fio('%s%d_E' % (nome, i), P, Nn, perfil, tinta, fechada, **mais)


VIVO = oval(2.6 * mm, 2.0 * mm, 8, -0.7 * mm); Pb = X[topo]; fio('vies_boca_E', Pb - Nc[topo] * 1.2 * mm, Nc[topo], oval(4.6 * mm, 4.4 * mm, 10, -2.0 * mm), 'vies', True); so_alto = lambda P: P[:, 2] > -4
contorno('vivo_cap', cap, VIVO, 'vivo', so_alto); contorno('vivo_contra', contra, VIVO, 'vivo', so_alto)
# ---------------- a sola: vira, lateral, salto e enfranque ----------------
NS = 120; fi = np.linspace(0, 2 * math.pi, NS, endpoint=False); cu, cw = 0.5 * BICO, -4.0; con = []
for a in fi:                                                              # 0: o bico; o raio até o contorno plano(u,w) = 1
    r0, r1 = 5.0, 170.0
    for _ in range(40):
        r = 0.5 * (r0 + r1); r0, r1 = (r, r1) if plano(np.array([cu + r * math.cos(a)]), np.array([cw + r * math.sin(a)]))[0] < 1 else (r0, r)
    con.append((cu + r0 * math.cos(a), cw + r0 * math.sin(a)))
con = np.array(con); con, _, _ = reamostra(np.c_[con, 0 * fi], comprimento(np.c_[con, 0 * fi], True)[-1] / NS, True); con = alisa_linha(con[:NS, :2], 1.0, True); tn = np.roll(con, -1, 0) - np.roll(con, 1, 0); nn = unit(np.stack([tn[:, 1], -tn[:, 0]], 1)); nn *= np.sign(((con - con.mean(0)) * nn).sum(1).mean())


def mundo(uw, z): return np.c_[(CALC + uw[:, :1] * A + uw[:, 1:2] * B_), z] / 1000


def fundo(u): return -SOLA + 9.0 * suave(74, 78, u) * suave(142, 94, u)      # o salto acaba em pé; o enfranque sobe e desce macio
perfil = [(-9, -4.6), (1.6, -4.6), (3.2, -5.2), (3.7, -6.6), (3.3, -8.3), (2.0, -9.0), (1.7, -9.9), (2.4, -10.8)]; aneis = [mundo(con + nn * o, np.full(NS, z)) for o, z in perfil]
for o, q in ((2.3, 0.55), (2.0, 0.90), (0.6, 1.0)): zb = fundo(con[:, 0]); aneis.append(mundo(con + nn * o, -10.8 + (zb + 10.8) * q))
Xs = np.concatenate(aneis); k = len(aneis); Fs, UVs = [], []; arco = comprimento(np.c_[con, 0 * fi], True); alt = np.r_[0, np.cumsum(np.hypot(*np.diff(np.array(perfil + [(2.3, -15.0), (2.0, -18.5), (0.6, -20.0)]), axis=0).T))]
for i in range(k - 1):
    for j in range(NS): m = (j + 1) % NS; q = (i * NS + j, i * NS + m, (i + 1) * NS + m, (i + 1) * NS + j); s0, s1 = arco[j], arco[j + 1]; Fs += [(q[0], q[1], q[2]), (q[0], q[2], q[3])]; UVs += [((s0, alt[i]), (s1, alt[i]), (s1, alt[i + 1])), ((s0, alt[i]), (s1, alt[i + 1]), (s0, alt[i + 1]))]
Fs, UVs = np.array(Fs), np.array(UVs, float) * mm; q = Xs[Fs[2 * NS]]
if np.cross(q[1] - q[0], q[2] - q[0]) @ np.r_[nn[0, 0] * A + nn[0, 1] * B_, 0] < 0: Fs, UVs = Fs[:, ::-1], UVs[:, ::-1]


s_ = Parte('sola_E', Xs, Fs, pesos_da_sola(Xs), 'sola', UVs); s_.campo.update(h=np.repeat(np.array([z for _, z in perfil] + [-15, -18.5, -20]), NS).astype(float), s=np.tile(arco[:NS], k) * mm, u=u_de(Xs * 1000)); partes.append(s_)
# o chão da sola, em faixas de um lado ao outro
b0 = aneis[-1]; m2 = NS // 2; esq = [(j) % NS for j in range(0, m2 + 1)]; dir_ = [(-j) % NS for j in range(0, m2 + 1)]; Xf, Ff = [], []
for a_, b_ in zip(esq, dir_):
    for t in np.linspace(0, 1, 7): P = b0[a_] * (1 - t) + b0[b_] * t; P = P.copy(); P[2] = fundo(np.array([u_de(P * 1000)]))[0] / 1000; Xf.append(P)
for i in range(m2):
    for t in range(6): q = i * 7 + t; Ff += [(q, q + 1, q + 8), (q, q + 8, q + 7)]
Xf, Ff = np.array(Xf), np.array(Ff); ar = np.linalg.norm(np.cross(Xf[Ff[:, 1]] - Xf[Ff[:, 0]], Xf[Ff[:, 2]] - Xf[Ff[:, 0]]), axis=1); Ff = Ff[ar > 1e-12]
if np.cross(Xf[Ff[60, 1]] - Xf[Ff[60, 0]], Xf[Ff[60, 2]] - Xf[Ff[60, 0]])[2] > 0: Ff = Ff[:, ::-1]
ch = Parte('chao_E', Xf, Ff, pesos_da_sola(Xf), 'chao'); ch.UV = np.stack([u_de(Xf * 1000), w_de(Xf * 1000)], 1)[Ff] * mm; ch.campo.update(u=u_de(Xf * 1000), w=w_de(Xf * 1000)); partes.append(ch)


# ---------------- o que é de cada uma ----------------
def anel_no_cano(z, incl=0.0, mais=0.0):
    """Uma volta no cano à altura z (mm), mais baixa atrás se incl > 0: pontos e normais."""
    f = X[:, 2] * 1000 - (z + incl * np.cos(np.radians(az))); l = isolinha(X, Fb, f, {'N': Nc}); P, (Nn,), _ = l[0]; Nn = unit(alisa_linha(Nn, 2, True)); return P + Nn * mais, Nn


def na_frente(lista):
    """Pontos (lado em mm a partir da crista, z) sobre a frente do cano e do peito do pé."""
    r = []
    for x, z in lista: cz = 0.093 + 0.0 * z; r.append((cz + x / 1000, 0.0, z / 1000))
    return cola_na(c, bvh, np.array(r), np.array([[0, -1, 0.35]] * len(r)), 0.16)


def ilhos(nome, P, Nn, raio, tinta='ilhos'):
    b = torno(nome, [(raio, -1.0), (raio * 1.06, 0.4), (raio * 0.92, 1.1), (raio * 0.62, 1.2), (raio * 0.46, 0.3), (0, 0.2)], 14, tinta); b.X *= mm; partes.append(finca(b, P, Nn, (0, 0, 1), quatro(NaMalha(P[None], c.X, c.F, bvh).leva(c.W))[0]))


def fivela(nome, P, Nn, larg, alto_):
    """Um quadro de latão com o pino."""
    l, a = larg / 2, alto_ / 2; t = np.linspace(0, 2 * math.pi, 28, endpoint=False); q = np.stack([l * np.sign(np.cos(t)) * np.abs(np.cos(t)) ** 0.5, a * np.sign(np.sin(t)) * np.abs(np.sin(t)) ** 0.5], 1); z = unit(Nn); y = unit(np.array([0, 0, 1.0]) - z * z[2]); x = np.cross(y, z); w = quatro(NaMalha(P[None], c.X, c.F, bvh).leva(c.W)); L = P + z * 4.0 * mm + q[:, :1] * mm * x + q[:, 1:] * mm * y
    partes.append(cordao(nome + '_E', L, np.repeat(z[None], len(L), 0), np.repeat(w, len(L), 0), oval(2.6 * mm, 2.4 * mm, 8, -1.2 * mm), True, 'metal', 0.12)); L = P + z * 5.0 * mm + np.linspace(-l, l * 1.1, 6)[:, None] * mm * x; partes.append(cordao(nome + '_pino_E', L, np.repeat(z[None], 6, 0), np.repeat(w, 6, 0), oval(1.9 * mm, 1.9 * mm, 8, -0.9 * mm), False, 'metal', 0.12))


def correia(nome, z, incl, larg=13.0):
    P, Nn = anel_no_cano(z, incl, 0.4 * mm); fio(nome + '_E', P, Nn, chato(larg * mm, 2.6 * mm, -0.7 * mm), 'tira', True, rep=0.10, chato=True); i = int(np.argmax((P - P.mean(0)) @ unit(np.array([1, -0.55, 0])))); fivela(nome + '_fivela', P[i], Nn[i], larg + 5.0, larg + 5.5)


if tipo == 'vaqueiro':
    contorno('vivo_goma', goma, VIVO, 'vivo', so_alto)
    for lado, g in (('frente', 0.0), ('tras', 180.0)):                    # os puxadores
        i = int(np.argmin(np.abs((az[topo] - g + 180) % 360 - 180))); P, Nn = X[topo][i], Nc[topo][i]; h = np.linspace(-1, 1, 15); arco_ = np.stack([P + np.array([0, 0, 1]) * (13 * mm * (1 - t * t) - 9 * mm * (abs(t) > 0.999)) + Nn * (2.0 * mm if t < 0 else -3.4 * mm) * abs(t) - np.array([0, 0, 1]) * 9 * mm * max(abs(t) - 0.55, 0) / 0.45 for t in h]); lat = np.cross(unit(np.gradient(arco_, axis=0)), np.cross(Nn, [0, 0, 1.0])); lat = unit(lat); lat *= np.sign(lat[7, 2]); w = quatro(NaMalha(P[None], c.X, c.F, bvh).leva(c.W)); partes.append(cordao('puxador_%s_E' % lado, arco_, lat, np.repeat(w, 15, 0), chato(15 * mm, 1.7 * mm, -0.8 * mm), False, 'galao', 0.12, chato=True))
else:
    # a frente aberta: dois vivos, a língua e os cadarços cruzados
    zs = np.linspace(127, TOPO - 34, 7) if tipo == 'basico' else np.linspace(127, TOPO - 78, 5); meia = lambda z: np.interp(z, [90, TOPO], [13.0, 17.0])
    for lado in (-1, 1): P, Nn = na_frente([(lado * (meia(z) - 4.5), z) for z in np.linspace(120, TOPO - 5, 40)]); fio('vivo_frente_%d_E' % (lado > 0), alisa_linha(P, 1.5, False), unit(alisa_linha(Nn, 1.5, False)), VIVO, 'vivo')
    furos = {l: na_frente([(l * (meia(z) + 2.0), z) for z in zs]) for l in (-1, 1)}
    for l in (-1, 1):
        for i in range(len(zs)): ilhos('ilhos_%d_%d_E' % (l > 0, i), furos[l][0][i], furos[l][1][i], 3.9)
    for i in range(len(zs)):
        for l in ((-1, 1) if i + 1 < len(zs) else (1,)):
            x0, x1, z0, z1 = l * (meia(zs[i]) + 1.5), -l * (meia(zs[min(i + 1, len(zs) - 1)]) + 1.5), zs[i], zs[min(i + 1, len(zs) - 1)]; t = np.linspace(0, 1, 16); P, Nn = na_frente([(x0 + (x1 - x0) * a_, z0 + (z1 - z0) * a_) for a_ in t]); sobe_ = np.sin(np.pi * t) ** 0.4 * (1.5 if l > 0 else 0.6) * mm; fio('cadarco_%d_%d_E' % (i, l > 0), P + Nn * sobe_[:, None], Nn, oval(3.4 * mm, 2.5 * mm, 8, -0.4 * mm), 'cadarco')
    # o laço, no alto (na de penas ele fica embaixo delas, e não se vê)
    P, Nn = na_frente([(0, zs[-1])]); P, Nn = P[0] + Nn[0] * 3.0 * mm, Nn[0]; w = quatro(NaMalha(P[None], c.X, c.F, bvh).leva(c.W)); ex_ = np.array([1.0, 0, 0]); cz_ = unit(np.array([0, 0, 1.0]) - Nn * Nn[2])
    for l in (-1, 1) if tipo == 'basico' else ():
        t = np.linspace(0, 1, 18); L = P + ex_ * (l * 21 * np.sin(np.pi * t) ** 1.0 * (0.55 + 0.45 * t))[:, None] * mm + cz_ * (9 * np.sin(2 * np.pi * t) - 9 * np.sin(np.pi * t))[:, None] * mm + Nn * (2.0 * np.sin(np.pi * t))[:, None] * mm; partes.append(cordao('laco_%d_E' % (l > 0), L, np.repeat(Nn[None], 18, 0), np.repeat(w, 18, 0), oval(3.0 * mm, 2.4 * mm, 8, -1.0 * mm), False, 'cadarco', 0.12)); L = P + ex_ * (l * (3 + 9 * t))[:, None] * mm - cz_ * (30 * t ** 1.1)[:, None] * mm + Nn * (0.6 + 1.0 * np.sin(np.pi * t))[:, None] * mm; Lc, Ln = cola_na(c, bvh, L, Nn); partes.append(cordao('ponta_%d_E' % (l > 0), Lc + Ln * 1.0 * mm, Ln, quatro(NaMalha(Lc, c.X, c.F, bvh).leva(c.W)), oval(2.8 * mm, 2.2 * mm, 8, -0.8 * mm), False, 'cadarco', 0.12))
    if tipo == 'basico': b = torno('no_E', [(0, -3.6), (3.6, -2.6), (4.8, 0), (3.6, 2.6), (0, 3.6)], 14, 'cadarco'); b.X *= mm; b.UV = b.UV * [0.2, 1]; partes.append(finca(b, P, Nn, cz_, w[0]))
    if tipo == 'basico':
        correia('correia_pe', 101.0, 17.0)
        P, Nn = anel_no_cano(TOPO - 14, 2.0); fio('galao_a_E', P, Nn, chato(9.0 * mm, 1.8 * mm, -0.6 * mm), 'galao', True, chato=True); P, Nn = anel_no_cano(TOPO - 26.5, 2.0); fio('galao_b_E', P, Nn, chato(3.6 * mm, 1.5 * mm, -0.6 * mm, 0.6 * mm), 'galao', True, chato=True)
    else:
        correia('correia_a', 100.0, 16.0, 11.0); correia('correia_b', 176.0, 0.0, 11.0)
        for fila, (z0, comp, n, giro) in enumerate(((TOPO - 24, 0.052, 15, 0.0), (TOPO - 6, 0.052, 15, 0.5))):
            Pa, Na = anel_no_cano(z0); Pa, _, (Na,) = reamostra(Pa, comprimento(Pa, True)[-1] / 240, True, [Na])
            for i in range(n): j = int((i + giro) / n * 240) % 240; w = quatro(NaMalha(Pa[j:j + 1], c.X, c.F, bvh).leva(c.W))[0]; f_ = unit(Na[j] * [1, 1, 0]); partes.append(pena('pena_%d_%d_E' % (fila, i), Pa[j] + Na[j] * (0.8 + 1.0 * fila) * mm, np.array([0, 0, -1.0]) + f_ * 0.04, f_, comp * (1 + 0.10 * math.sin(i * 2.399 + fila)), 0.031, w, 0.17))
        P, Nn = anel_no_cano(TOPO - 5.5); fio('galao_a_E', P, Nn, chato(8.0 * mm, 3.4 * mm, 0.4 * mm), 'galao', True, chato=True)
miudas = {'vies': (0.12, 0.011), 'vivo': (0.12, 0.008), 'tira': (0.10, 0.018), 'galao': (0.12, 0.014), 'cadarco': (0.12, 0.010), 'metal': (0.06, 0.010), 'ilhos': (0.012, 0.012), 'pena': (0.034, 0.056)}; esc = une_uv(partes, miudas)
some = da_perna & (pele.X[:, 2] < (TOPO - 38) / 1000); print('[bota] %s: %d partes, %.0f pixels por metro em 2048' % (tipo, len(partes), esc * 2048))
if 'fotos' in sys.argv:
    a = np.array((0.095, -0.06, 0.15)); o = bpy.data.objects; fotografa('bota-' + tipo, partes, [('lado', a + [1, 0, .1], a, .42), ('frente', a + [.45, -1, .35], a, .42), ('dentro', a + [-1, .3, .2], a, .42), ('sola', a + [.6, -.3, -1], a, .42)], pele, some, [o['Kaya_Calca']])
grava(os.path.join(SAI, tipo + '_botas.npz'), partes + espelha(partes, base), esquerda=some, escala=esc)
