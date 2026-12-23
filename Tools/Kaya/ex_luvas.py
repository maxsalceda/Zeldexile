"""Luvas do Kaya, um par para cada conjunto (só o lado esquerdo é modelado).

    blender -b --factory-startup -P Tools/Kaya/ex_luvas.py [-- fotos]     ->  Builds/kaya/extremos/<conjunto>_luvas.npz

A mão da luva é a pele do Kaya alisada e afastada 2 mm, ponto a ponto: leva os pesos dela e fecha em punho como ela. O punho é um cano
que se abre por cima da manga do gibão.
  vaqueiro  couro, dedos cortados antes da segunda junta, estrela pespontada nas costas da mão
  basico    a do campo: dedos inteiros, três nervuras, punho com dois galões
  frio      a de penas: como a do campo, com duas voltas de penas no lugar dos galões
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ex_comum import *  # noqa: E402,F403

base = Base(); J = base.J; pele = base.corpo; E0, H0 = J['LeftForeArm'], J['LeftHand']; U = unit(H0 - E0); LONGO = np.linalg.norm(H0 - E0); DEDOS = ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky')
AX = unit(J['LeftHandMiddle1'] - H0); LAT = J['LeftHandIndex1'] - J['LeftHandPinky1']; LAT = unit(LAT - AX * (LAT @ AX)); DOR = np.cross(AX, LAT); DOR = DOR if DOR[0] > 0 else -DOR
DX = unit(DOR - U * (DOR @ U)); DY = np.cross(U, DX)                         # em volta do antebraço: 0 grau é o dorso
braco = [n for n in base.ossos if n.startswith(('LeftHand', 'LeftForeArm', 'LeftWrist'))]; da_mao = nucleo(pele.W, base, braco) > 0.5; ao = (pele.X - E0) @ U
bvh_pele = arvore(pele.X, pele.F)
ponta = {}                                                                  # por ponto da pele: de que dedo é e a quantos metros do nó dele
dono = np.stack([nucleo(pele.W, base, [n for n in base.ossos if n.startswith('LeftHand' + d)]) for d in DEDOS], 1); DEDO = np.where(dono.max(1) > 0.30, dono.argmax(1), -1)
JD = np.stack([[J['LeftHand%s%d' % (d, k)] for k in (1, 2, 3, 4)] for d in DEDOS]); ELO = np.linalg.norm(np.diff(JD, axis=1), axis=2)


def no_dedo(X, dedo):
    """Comprimento ao longo do dedo desde o primeiro nó (m), pela falange mais próxima."""
    s = np.full(len(X), -0.02)
    for d in range(5):
        m = np.nonzero(dedo == d)[0]
        if not len(m): continue
        melhor = np.full(len(m), 9.0); antes = 0.0
        for k in range(3):
            a, v = JD[d, k], unit(JD[d, k + 1] - JD[d, k]); q = (X[m] - a) @ v; r = np.linalg.norm(X[m] - a - np.clip(q, 0, ELO[d, k])[:, None] * v, axis=1); vale = r < melhor
            s[m[vale]] = antes + (q[vale] if k in (0, 2) else np.clip(q[vale], 0, ELO[d, k])); melhor = np.minimum(melhor, r); antes += ELO[d, k]
    return s


# ---------------- a mão: a pele alisada, 2 mm para fora ----------------
Xm, Fm, UVm, ids = pedaco(pele, da_mao & (ao > 0.194)); al = Alisa(Fm, len(Xm)); Xl = al.taubin(Xm, 14); Q = Xl + normais_np(Xl, Fm) * 2.0 * mm
for _ in range(3): Q = empurra(Q, bvh_pele, 1.5 * mm, 0.02); Q = al.taubin(Q, 2)
MAO = dict(X=Q, F=Fm, W=quatro(pele.W[ids]), dedo=DEDO[ids], s=no_dedo(Xm, DEDO[ids]), cor=pele.cor[ids], uv=UVm); print('[luva] mão: %d pontos, afastada %.1f a %.1f mm' % (len(Q), *(1000 * np.percentile([bvh_pele.find_nearest(Vector(q))[3] for q in Q[::9]], (2, 98)))))
# ---------------- o antebraço por fora: pele e manga do gibão ----------------
VOLTAS = 72; G = np.linspace(0, 2 * math.pi, VOLTAS, endpoint=False); DIR = np.cos(G)[:, None] * DX + np.sin(G)[:, None] * DY
z = np.load(os.path.join(OUT, 'vaqueiro', 'gibao.npz')); GX, GF, n_ = [], [], 0
for i, p in enumerate(json.loads(str(z['partes']))):
    if z['%d|X' % i][:, 0].mean() > 0.15: GX.append(z['%d|X' % i]); GF.append(z['%d|F' % i] + n_); n_ += len(GX[-1])
bvh_manga = arvore(np.concatenate(GX), np.concatenate(GF))


def em_volta(bvh, ts):
    c = E0 + np.asarray(ts)[:, None] * U; return np.stack([raio_em_volta(bvh, np.repeat(c[i:i + 1], VOLTAS, 0), DIR, 0.075) for i in range(len(ts))])


def pesos_do_anel(ts):
    r = []
    for t in ts:
        c = E0 + t * U; P = c + DIR[::6] * 0.03; r.append(NaMalha(P, pele.X, pele.F, bvh_pele).leva(pele.W).mean(0))
    return quatro(np.array(r))


def luva(tipo):
    partes = []; abre_t = {'vaqueiro': 0.160, 'basico': 0.143, 'frio': 0.150}[tipo]
    # a mão, com os dedos cortados na do vaqueiro
    X, F, W, dedo, s, cor = MAO['X'], MAO['F'], MAO['W'], MAO['dedo'].astype(float), MAO['s'], MAO['cor']; ex = {'W': W, 's': s, 'dedo': dedo, 'cor': cor}
    if tipo == 'vaqueiro':
        ate = np.where(dedo == 0, ELO[0, 0] + 0.62 * ELO[0, 1], 0.0)
        for d in range(1, 5): ate = np.where(dedo == d, 0.84 * ELO[d, 0], ate)
        f = np.where(dedo >= 0, np.minimum(ate - s, 0.012), 0.012); f = al.passa(f, 2); X, F, ex, _ = recorta_por(X, F, f, ex); X, F, ex = solda_curtas(X, F, ex)
    p = Parte('mao_E', X, F, quatro(ex['W']), 'mao'); a2 = Alisa(F, len(X)); p.luz = (a2, 2); p.cor = np.clip(ex['cor'], 0, 1); N = p.normais(); bainhas = []
    for linha, fechada in beiradas(F, len(X)):
        P = X[linha]; longe_ = (P.mean(0) - E0) @ U
        if longe_ < 0.215: continue
        P2, _, (N2, W2) = reamostra(P, 1.7 * mm, True, [N[linha], p.W[linha]]); P2 = alisa_linha(P2, 1.2, True); bainhas.append(P2); c = P2.mean(0); fora = unit(P2 - c - (P2 - c) @ AX[:, None] * AX)
        partes.append(cordao('bainha_%d_E' % len(bainhas), P2 - fora * 0.3 * mm, fora, quatro(W2), oval(3.6 * mm, 2.7 * mm, 8, -0.8 * mm), True, 'vies', 0.12))
    d = np.full(len(X), 0.05)
    for b in bainhas: d = np.minimum(d, perto_da_linha(X, b, True)[0])
    k = ex['dedo'].round().astype(int); elo2 = np.where(k >= 0, ELO[k, 0], 9); elo3 = np.where(k >= 0, ELO[k, 0] + ELO[k, 1], 9); p.campo.update(d=d, eixo=(X - H0) @ AX, lat=(X - H0) @ LAT, dor=N @ DOR, sd=ex['s'], j2=ex['s'] - elo2, j3=ex['s'] - elo3, polegar=(k == 0).astype(float))
    p.ilhas = uv_caixa(p); partes.insert(0, p); bvh_mao = arvore(X, F)
    # o punho: justo no pulso, aberto por cima da manga
    ts = np.r_[np.linspace(0.2290, 0.205, 9), np.linspace(0.2015, abre_t, 13)[0:]]; Rp = em_volta(bvh_pele, ts); Rg = np.nan_to_num(em_volta(bvh_manga, ts), nan=0.0)
    Rm = np.nan_to_num(em_volta(bvh_mao, ts), nan=0.0)
    folga = np.interp(ts, [0.143, 0.165, 0.190, 0.205, 0.216, 0.229], np.array([15.5, 11.5, 9.2, 7.6, 4.8, 3.0]) * mm); Rg = np.max([np.roll(Rg, k, 1) for k in range(-4, 5)], 0); Rg = np.max([Rg[np.clip(np.arange(len(ts)) + k, 0, len(ts) - 1)] for k in (-1, 0, 1)], 0)      # os botões da manga não marcam o punho
    R = np.maximum(np.maximum(Rp + folga[:, None], Rm + 0.8 * mm), np.where(Rg > 0, Rg + 1.4 * mm, 0)); C = np.concatenate([R[:, -8:], R, R[:, :8]], 1)
    for _ in range(3): C = np.stack([alisa_linha(l[:, None], 2.5, False)[:, 0] for l in C])
    R = C[:, 8:-8]; Rn = np.stack([alisa_linha(R[:, j:j + 1], 1.4, False)[:, 0] for j in range(VOLTAS)], 1); R = np.maximum(Rn, Rm + 0.7 * mm); cc = E0 + ts[:, None] * U; Wt = pesos_do_anel(ts); grosso = 1.9 * mm
    print('[luva] %s: punho de %.0f a %.0f mm de raio na boca' % (tipo, 1000 * R[-1].min(), 1000 * R[-1].max()))
    fora = tubo('punho_E', R + grosso, cc, DX, DY, Wt, 'punho'); dentro = tubo('punho_forro_E', R[4:], cc[4:], DX, DY, Wt[4:], 'forro', dentro=True); partes += [fora, dentro]; bvh_punho = arvore(fora.X, fora.F)
    anel = lambda t, mais: (lambda r: (E0 + t * U + DIR * r[:, None]))(np.array([np.interp(-t, -ts, R[:, j]) for j in range(VOLTAS)]) + grosso + mais)

    def volta(nome, t, perfil, tinta, mais=0.0, rep=0.12, passo=2.6 * mm, incl=True):
        P = anel(t, mais); P2, _, (N2,) = reamostra(P, passo, True, [DIR]); ds = 0.004; q = anel(t - ds, mais) - anel(t + ds, mais); N3 = np.cross(np.cross(unit(q), DIR), unit(q)) if incl else DIR; N3 = reamostra(P, passo, True, [unit(N3)])[2][0]
        w = quatro(np.array([[np.interp(-t, -ts, Wt[:, b]) for b in range(Wt.shape[1])]])); r = cordao(nome, P2, unit(N3), np.repeat(w, len(P2), 0), perfil, True, tinta, rep, chato=tinta != 'vies'); partes.append(r); return r
    volta('vies_boca_E', abre_t, oval(4.6 * mm, 4.0 * mm, 10, -2.9 * mm), 'vies', incl=False)
    volta('tira_pulso_E', 0.2235, chato(12.5 * mm, 2.5 * mm, -0.6 * mm), 'tira', 0.2 * mm, 0.10)
    # o fecho da tira, no dorso
    P = E0 + 0.2235 * U + DX * 0.05; Pf, Nf = cola_na(fora, bvh_punho, P[None], DX); w = quatro(np.array([[np.interp(-0.2235, -ts, Wt[:, b]) for b in range(Wt.shape[1])]]))[0]
    if tipo == 'vaqueiro': b = torno('fecho_E', [(8.6, -1.5), (9.2, 0.6), (8.4, 1.9), (7.4, 2.0), (6.8, 1.4), (6.0, 1.5), (3, 2.3), (0, 2.7)], 28, 'fivela')
    else: b = torno('fecho_E', [(9.6, -1.5), (10.2, 0.4), (8.8, 1.9), (6.6, 1.9), (5.6, 1.2), (4.6, 1.3), (0, 2.6)], 4, 'fivela')
    b.X *= mm; partes.append(finca(b, Pf[0] + Nf[0] * 2.0 * mm, Nf[0], U, w))
    if tipo == 'basico':
        volta('galao_a_E', abre_t + 0.0085, chato(8.5 * mm, 1.7 * mm, -0.5 * mm), 'galao', 0, 0.12); volta('galao_b_E', abre_t + 0.0205, chato(3.6 * mm, 1.4 * mm, -0.5 * mm, 0.6 * mm), 'galao', 0, 0.12)
    if tipo == 'frio':
        for fila, (t0, comp, n, giro) in enumerate(((0.200, 0.040, 13, 0.0), (0.180, 0.044, 13, 0.5))):
            w = quatro(np.array([[np.interp(-t0, -ts, Wt[:, b_]) for b_ in range(Wt.shape[1])]]))[0]
            for i in range(n):
                g = 2 * math.pi * (i + giro) / n; dr = math.cos(g) * DX + math.sin(g) * DY; P1, N1 = cola_na(fora, bvh_punho, (E0 + t0 * U + dr * 0.05)[None], dr); P2, N2 = cola_na(fora, bvh_punho, (E0 + (t0 - 0.028) * U + dr * 0.05)[None], dr); P2 = P2 if np.linalg.norm(P2 - P1) < 0.05 else P1 - U * 0.028
                r_ = 1 + 0.10 * math.sin(i * 2.399 + fila); partes.append(pena('pena_%d_%d_E' % (fila, i), P1[0] + N1[0] * (1.0 + 0.9 * (1 - fila)) * mm, (P2 - P1)[0], N1[0], comp * r_, 0.0265, w, 0.17))
        volta('galao_a_E', 0.2015, chato(6.5 * mm, 2.6 * mm, 0.2 * mm), 'galao', 0, 0.12)
    # nervuras nas costas da mão
    if tipo != 'vaqueiro':
        for i in range(3):
            a = H0 + AX * 0.014 + LAT * (0.0085 - 0.0085 * i); fim = 0.5 * (JD[1 + i, 0] + JD[2 + i, 0]) - AX * 0.004; L = a + (fim - a) * np.linspace(0, 1, 30)[:, None]; P, Nn = cola_na(p, bvh_mao, L, DOR); P, _, (Nn,) = reamostra(alisa_linha(P, 2, False), 2.0 * mm, False, [alisa_linha(Nn, 2, False)]); fio = np.sin(np.linspace(0.12, math.pi - 0.12, len(P))) ** 0.5
            c = cordao('nervura_%d_E' % i, P, unit(Nn), quatro(NaMalha(P, X, F, bvh_mao).leva(p.W)), oval(3.3 * mm, 2.5 * mm, 8, -1.1 * mm), False, 'nervura', 0.12); eixo_ = np.repeat(np.arange(len(P)), 8); eixo_ = np.r_[eixo_, [0, len(P) - 1]]; c.X = P[eixo_] + (c.X - P[eixo_]) * fio[eixo_][:, None]; partes.append(c)
    miudas = {'vies': (0.12, 0.010), 'tira': (0.10, 0.018), 'galao': (0.12, 0.014), 'nervura': (0.12, 0.009), 'fivela': (0.022, 0.022), 'pena': (0.030, 0.048)}; esc = une_uv(partes, miudas)
    # o que a pele perde: tudo, menos 3 cm dentro da boca do punho e o que sai dos dedos cortados
    some = da_mao & (ao > abre_t + 0.030)
    if tipo == 'vaqueiro':
        s_ = no_dedo(pele.X, DEDO); ate = np.where(DEDO == 0, ELO[0, 0] + 0.62 * ELO[0, 1], 9.0)
        for d_ in range(1, 5): ate = np.where(DEDO == d_, 0.84 * ELO[d_, 0], ate)
        some &= (s_ < ate - 0.005)
    print('[luva] %s: %d partes, %.0f pixels por metro em 2048' % (tipo, len(partes), esc * 2048)); marcos = dict(esquerda=some, H0=H0, AX=AX, LAT=LAT, DOR=DOR, nos=JD, escala=esc); return partes, marcos


for tipo in CONJUNTOS:
    P, marcos = luva(tipo)
    if 'fotos' in sys.argv:
        c = np.array((0.425, 0.035, 0.925)); fotografa('luva-' + tipo, P, [('dorso', c + DOR * 1 + [0, -.25, .2], c, .30), ('palma', c - DOR * 1, c, .30), ('frente', c + [0.35, -1, 0.1], c, .30)], pele, marcos['esquerda'])
    grava(os.path.join(SAI, tipo + '_luvas.npz'), P + espelha(P, base), **marcos)
