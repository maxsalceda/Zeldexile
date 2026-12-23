"""Couro de vaqueiro: o chapéu. Copa redonda e baixa, aba média com a frente um pouco erguida, fita com medalhão e barbicacho.

  blender -b --factory-startup -P Tools/Kaya/vq_chapeu.py        ->  Builds/kaya/vaqueiro/chapeu.npz e cabelo.npz

O cabelo do Kaya é mais alto que qualquer copa: cabelo.npz é o mesmo, com as mesmas mechas, assentado debaixo da carneira. O que
fica dentro da copa não existe nele.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_couro import *  # noqa: E402,F403
from kaya_correia import _casco, _raio  # noqa: E402

SAI = os.path.join(OUT, 'vaqueiro')
base = Base(); J = base.J; corpo = base.corpo; cab = Roupa(base, 'Kaya_Cabelo')
cabeca = np.zeros(len(base.ossos)); cabeca[base.io['Head']] = 1
pele = corpo.X[corpo.W[:, base.io['Head']] > 0.4]
# ---------------- a carneira: a volta da cabeça, inclinada para trás ----------------
C0 = np.array([0.0025, 0.000, 1.630]); INCL = math.radians(8.5)          # a frente mais alta que a nuca
EY = np.array([0, math.cos(INCL), -math.sin(INCL)]); EZ = np.array([0, math.sin(INCL), math.cos(INCL)]); EX = np.array([1.0, 0, 0])
local = lambda P: np.stack([(P - C0) @ EX, (P - C0) @ EY, (P - C0) @ EZ], 1)
mundo = lambda q: C0 + q[:, :1] * EX + q[:, 1:2] * EY + q[:, 2:] * EZ
q = local(pele); q = q[np.abs(q[:, 2]) < 0.012]; q = q[np.hypot(q[:, 0], q[:, 1]) > 0.05]
N_ANG = 128; ANG = np.linspace(0, 2 * math.pi, N_ANG, endpoint=False)    # 0: a frente (-Y); cresce para a esquerda dele
dirs = np.stack([np.sin(ANG), -np.cos(ANG)], 1); pt = _casco(q[:, :2]); r0 = _raio(pt, np.arctan2(dirs[:, 1], dirs[:, 0]) % (2 * math.pi)); r0 = alisa_linha(r0[:, None], 4, True)[:, 0]
FOLGA = 20.5 * mm; R = r0 + FOLGA; ALTO = 0.096
print('[chapéu] carneira: %.0f x %.0f mm; volta de %.0f cm' % (1000 * (R[32] + R[96]), 1000 * (R[0] + R[64]), 100 * comprimento(dirs * R[:, None], True)[-1]))
frente, lado_, tras = (np.clip(np.cos(ANG), 0, 1) ** 1.9, np.abs(np.sin(ANG)) ** 2, np.clip(-np.cos(ANG), 0, 1) ** 1.5)
ABA = (0.056 + 0.008 * lado_ + 0.004 * tras)
CAIDA = np.radians(-20 * frente + 11 * lado_ + 15 * tras)               # quanto a aba desce (a frente sobe)


def perfil():
    """A linha da copa ao avesso, em cada ângulo: [(raio, altura)] e a que parte pertence (0 copa, 1 aba, 2 debaixo, 3 forro)."""
    linhas, parte = [], []
    t = np.linspace(0, 1, 34)[1:]                                       # do alto da copa até a base
    for u in t:
        a = u * math.pi / 2; rr = math.sin(a) ** 0.80; hh = math.cos(a) ** 0.72
        linhas.append((R * rr, np.full(N_ANG, ALTO * hh))); parte.append(0)
    for u in np.linspace(0, 1, 15)[1:]:                                 # a aba, com a dobra macia na base e a beira que vira para cima
        w = ABA * u; h = -np.sin(CAIDA) * w * suave(0, 0.35, u) + 0.0055 * suave(0.55, 1.0, u) * (0.35 + frente + 0.5 * lado_) - 0.0015 * np.sin(math.pi * min(u * 3, 1))
        linhas.append((R + w * np.cos(CAIDA * 0.9), h)); parte.append(1)
    topo = linhas[-14:]
    for k in range(13, -1, -1):                                         # por baixo, 3,4 mm de couro
        r_, h_ = topo[k]; linhas.append((r_ - (0.0004 if k == 13 else 0), h_ - 3.4 * mm)); parte.append(2)
    for hh in (0.000, 0.012, 0.026, 0.040): linhas.append((R - 3.2 * mm - hh * 0.06, np.full(N_ANG, hh + 0.001))); parte.append(3)
    return linhas, np.array(parte)


L, PARTE = perfil(); n = len(L); X = [np.array([[0, 0, ALTO]])]
for r_, h_ in L: X.append(np.stack([dirs[:, 0] * r_, dirs[:, 1] * r_, h_], 1))
Xl = np.concatenate(X); F = [(0, 1 + (k + 1) % N_ANG, 1 + k) for k in range(N_ANG)]
for i in range(n - 1):
    for k in range(N_ANG):
        m = (k + 1) % N_ANG; a, b, c, d = 1 + i * N_ANG + k, 1 + i * N_ANG + m, 1 + (i + 1) * N_ANG + m, 1 + (i + 1) * N_ANG + k; F += [(a, b, c), (a, c, d)] if (i + k) % 2 else [(a, b, d), (b, c, d)]
F = np.array(F, np.int64); X = mundo(Xl); v0, v1, v2 = X[F[0]]
if np.cross(v1 - v0, v2 - v0) @ EZ < 0: F = F[:, ::-1]
por_ponto = np.r_[0, np.repeat(PARTE, N_ANG)]; ang = np.r_[0, np.tile(ANG, n)]
Q = Xl.reshape(-1, 3); P2 = np.concatenate([[[0, 0, ALTO]], Q[1::N_ANG]]); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P2, axis=0), axis=1))]; s = np.r_[0, np.repeat(s[1:], N_ANG)]
corpo_f = por_ponto[F].max(1); partes = []


def recorte(nome, quais, tinta):
    m = np.isin(corpo_f, quais); f = F[m]; usa = np.zeros(len(X), bool); usa[f] = True; mp = np.cumsum(usa) - 1; ids = np.nonzero(usa)[0]
    p = Parte(nome, X[ids], mp[f], np.tile(cabeca, (len(ids), 1)), tinta); p.N0 = NORMAIS[ids]; p.campo.update({'s': s[ids], 'ang': ang[ids], 'q': por_ponto[ids].astype(float), 'h': Xl[ids, 2], 'r': np.hypot(Xl[ids, 0], Xl[ids, 1]) - np.interp(ang[ids], ANG, R, period=2 * math.pi)}); return p


NORMAIS = normais_np(X, F); copa = recorte('copa', (0, 1), 'copa'); baixo = recorte('aba_baixo', (2, 3), 'aba_baixo')
for p in (copa, baixo):                                                # aberta como um disco: o alto da copa no meio
    rr = p.campo['s'] - (0 if p is copa else p.campo['s'].min() - 0.09); rr = rr if p is copa else 0.09 + (p.campo['s'].max() - p.campo['s'])
    uv = np.stack([np.sin(p.campo['ang']) * rr, -np.cos(p.campo['ang']) * rr], 1); p.UV = uv[p.F]; partes.append(p)
# ---------------- viés da aba, fita e medalhão ----------------
r_, h_ = L[33 + 13]; Pa = mundo(np.stack([dirs[:, 0] * r_, dirs[:, 1] * r_, h_ - 1.7 * mm], 1)); Na = unit(np.stack([dirs[:, 0], dirs[:, 1], np.zeros(N_ANG)], 1) @ np.stack([EX, EY, EZ])); Pa, _, (Na,) = reamostra(Pa, 4 * mm, True, [Na]); W1 = lambda k: np.tile(cabeca, (k, 1))
partes.append(cordao('vies_aba', Pa, unit(Na), W1(len(Pa)), oval(7.4 * mm, 5.0 * mm, 12, -3.0 * mm), True, 'vies', 0.12))
hf = 0.0125; rf = np.array([np.interp(-hf, -np.array([l[1][k] for l in L[:33]]), np.array([l[0][k] for l in L[:33]])) for k in range(N_ANG)]); Pf = mundo(np.stack([dirs[:, 0] * rf, dirs[:, 1] * rf, np.full(N_ANG, hf)], 1)); Nf = unit(np.stack([dirs[:, 0], dirs[:, 1], np.full(N_ANG, 0.10)], 1) @ np.stack([EX, EY, EZ])); Pf, _, (Nf,) = reamostra(Pf, 4 * mm, True, [Nf])
fita = cordao('fita', Pf, unit(Nf), W1(len(Pf)), np.array([(-8.6, -0.6), (-9.0, 1.4), (-7.4, 2.5), (0, 2.9), (7.4, 2.5), (9.0, 1.4), (8.6, -0.6)]) * mm, True, 'fita', None, chato=True); partes.append(fita)
# o medalhão fica na frente da copa, alto o bastante para aparecer por cima da aba
k = int(np.argmin([abs(l[1][0] - 0.041) for l in L[:33]])); Pm, Nm = X[1 + k * N_ANG], NORMAIS[1 + k * N_ANG]; b_ = torno('medalhao', [(16.5, -2.6), (17.2, 0.6), (16.0, 2.6), (14.2, 2.8), (13.2, 1.8), (11.5, 2.0), (6, 3.2), (0, 4.0)], 40, 'fivela'); b_.X *= mm
partes.append(finca(b_, Pm + Nm * 1.0 * mm, Nm, EZ, cabeca))
# ---------------- barbicacho: das têmporas ao queixo, esticado ----------------
bvh = arvore(corpo.X, corpo.F); alto = np.array([0.0025, -0.020, 1.628]); chao = np.array([0.0025, -0.066, 1.478]); v = unit(chao - alto); meio = alto + v * 0.075; pts = []
for a in np.linspace(0, 2 * math.pi, 180, endpoint=False):
    d = math.cos(a) * v + math.sin(a) * EX; h = bvh.ray_cast(Vector(meio + d * 0.16), Vector(-d), 0.16)
    if h[0] is not None: e = np.array(h[0]) - meio; pts.append((e @ v, e @ EX))
hull = _casco(np.array(pts)); aa = np.linspace(-2.36, 2.36, 90); rr = _raio(hull, aa % (2 * math.pi)); rr = alisa_linha(rr[:, None], 2.0, False)[:, 0] + 2.6 * mm
Pb = meio + np.cos(aa)[:, None] * v * rr[:, None] + np.sin(aa)[:, None] * EX * rr[:, None]; Nb = unit(Pb - meio)
sobe = Pb[(local(Pb)[:, 2] < 0.004)]; Nb = Nb[(local(Pb)[:, 2] < 0.004)]; Pb = sobe
# as pontas entram na carneira
for ponta in (0, -1):
    alvo = Pb[ponta] + EZ * 0.016; alvo[0] += 0.004 * np.sign(alvo[0]); ext = Pb[ponta] + (alvo - Pb[ponta]) * np.linspace(0, 1, 5)[1:, None]; en = np.tile(Nb[ponta], (4, 1)); Pb, Nb = (np.concatenate([ext[::-1], Pb]), np.concatenate([en, Nb])) if ponta == 0 else (np.concatenate([Pb, ext]), np.concatenate([Nb, en]))
Pb, sb, (Nb,) = reamostra(Pb, 3.6 * mm, False, [Nb]); Pb, Nb = alisa_linha(Pb, 1.5, False), unit(alisa_linha(Nb, 2, False)); Wq = NaMalha(Pb, corpo.X, corpo.F, bvh).leva(corpo.W); jaw = np.zeros(len(base.ossos)); jaw[base.io['Jaw']] = 1; k = alisa_linha(np.clip(Wq[:, base.io['Jaw']], 0, 1)[:, None], 5, False); Wb = cabeca * (1 - k) + jaw * k
partes.append(cordao('barbicacho', Pb, Nb, Wb, oval(5.2 * mm, 3.0 * mm, 10, -1.4 * mm), False, 'tira', 0.12))
i = int(np.argmin(Pb[:, 2])) + 6; b_ = torno('passador', [(0, -5), (3.4, -4.6), (4.9, -2.6), (5.3, 0), (4.9, 2.6), (3.4, 4.6), (0, 5)], 18, 'botao'); b_.X *= mm; partes.append(finca(b_, Pb[i], Pb[i + 1] - Pb[i - 1], Nb[i], Wb[i]))
grupos = [[(copa, None)], [(baixo, None)]]
for tinta, larg, alto_ in (('vies', 0.12, 0.016), ('fita', 0.36, 0.024), ('tira', 0.12, 0.013)):
    g_ = [(p, None) for p in partes if p.tinta == tinta]
    for p, _ in g_: p.UV = p.UV * [larg, alto_]
    grupos.append(g_)
for tinta, lado in (('fivela', 0.055), ('botao', 0.026)):
    g_ = [(p, None) for p in partes if p.tinta == tinta]
    for p, _ in g_: p.UV = p.UV * lado
    grupos.append(g_)
esc = desdobra(grupos); print('[chapéu] textura: %.0f pixels por metro em 2048' % (esc * 2048)); grava(os.path.join(SAI, 'chapeu.npz'), partes, escala=esc)

# ---------------- o cabelo assentado ----------------
q = local(cab.X); a = np.arctan2(q[:, 0], -q[:, 1]) % (2 * math.pi); rr = np.hypot(q[:, 0], q[:, 1]); Ri = np.interp(a, ANG, R, period=2 * math.pi) - 4.2 * mm; r1 = np.interp(a, ANG, r0, period=2 * math.pi)
# até onde o cabelo pode ir: justo na carneira, e abaixo dela cada vez mais solto
solto = np.clip(-q[:, 2] - 0.004, 0, None); teto = Ri + 1.35 * solto + 9.0 * solto ** 2; kk = 0.006
novo = -kk * np.log(np.exp(-rr / kk) + np.exp(-teto / kk)); novo = np.where(rr < teto - 0.03, rr, novo)
# quem estava fundo continua fundo: a espessura inteira da mecha se achata na mesma proporção
f = np.where(rr > r1, (novo - np.minimum(r1, novo)) / np.maximum(rr - r1, 1e-6), 1.0); novo = np.minimum(novo, teto); dentro_ = q[:, 2] > -0.045; rn = np.where(dentro_, novo, rr)
al = Alisa(cab.F, len(cab.X)); _, ju = np.unique(np.round(cab.X / 1e-6).astype(np.int64), axis=0, return_inverse=True); ju = ju.ravel(); cont = np.bincount(ju)
esc_r = rn / np.maximum(rr, 1e-6)
for _ in range(4): esc_r = al.passa(esc_r, 1, 0.5); esc_r = np.minimum(esc_r, rn / np.maximum(rr, 1e-6) * 1.02 + 0.0); esc_r = (np.bincount(ju, esc_r) / cont)[ju]
qn = np.stack([q[:, 0] * esc_r, q[:, 1] * esc_r, np.minimum(q[:, 2], 0.060)], 1); Xh = mundo(qn)
fica = (qn[:, 2][cab.F] < 0.030).any(1); usa = np.zeros(len(Xh), bool); usa[cab.F[fica]] = True; mp = np.cumsum(usa) - 1; ids = np.nonzero(usa)[0]
Wh = cab.W[ids].copy(); preso = suave(-0.045, -0.012, qn[ids, 2])[:, None]; Wh = Wh * (1 - preso) + cabeca * preso
p = Parte('cabelo', Xh[ids], mp[cab.F[fica]], Wh, 'cabelo', cab.UV[fica]); Nh = normais_np(Xh, cab.F); Nh = unit(np.stack([np.bincount(ju, Nh[:, c]) for c in range(3)], 1)[ju]); p.N0 = Nh[ids]; p.cor = cab.cor[ids]
print('[chapéu] cabelo: %d de %d faces; encolheu até %.0f mm' % (fica.sum(), len(cab.F), 1000 * (rr - rr * esc_r).max())); grava(os.path.join(SAI, 'cabelo.npz'), [p])
