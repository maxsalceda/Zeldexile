"""Couro de vaqueiro: a perneira. Duas pernas de couro justas, da coxa ao tornozelo, presas a um cinto por cima da calça.

  blender -b --factory-startup -P Tools/Kaya/vq_perneira.py        ->  Builds/kaya/vaqueiro/perneira.npz
  ... -- coxas Left (e Right)     guarda antes as poses da coxa que relaxa_dobras usa (2 min; valem até o esqueleto mudar)

A calça só continua à vista no quadril: a peça leva uma cópia desse pedaço, sem o cadarço, cujo lugar é do cinto.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_couro import *  # noqa: E402,F403

SAI = os.path.join(OUT, 'vaqueiro')
base = Base()
if 'coxas' in sys.argv: coxas(base, sys.argv[-1]); sys.exit()        # só guarda as poses de uma perna (Left ou Right)
J = base.J; calca, corpo = base.calca, base.corpo
VOLTA, ANEIS = 80, 150                      # pontos em volta e ao longo da perna
Z0, Z1 = 0.088, 0.935
ped = pedacos(calca.F, len(calca.X)); grande = ped == np.bincount(ped).argmax()
# cadarço e nó: os pedaços finos em volta da cintura, logo abaixo do cós
cadarco = np.zeros(len(calca.X), bool)
for k in np.unique(ped):
    m = ped == k; z = calca.X[m, 2]
    if not grande[m].any() and z.min() > 0.80 and z.max() < 0.99: cadarco |= m
# as voltas e as pontas do laço estão soldadas à calça: são o que tem, logo atrás, outra face virada para a frente
_b = arvore(calca.X, calca.F)
for v in np.nonzero(grande & (np.abs(calca.X[:, 0]) < 0.05) & (calca.X[:, 1] < -0.06) & (calca.X[:, 2] > 0.82) & (calca.X[:, 2] < 0.98))[0]:
    o_ = Vector(calca.X[v]) + Vector((0, 4e-4, 0))
    for _ in range(4):
        h = _b.ray_cast(o_, Vector((0, 1, 0)), 0.030)
        if h[0] is None: break
        if h[1].y < -0.2 and (h[0] - Vector(calca.X[v])).length > 0.0012: cadarco[v] = True; break
        o_ = h[0] + Vector((0, 4e-4, 0))
print('[perneira] cadarço: %d pontos' % cadarco.sum())
gancho_z = calca.X[grande & (np.abs(calca.X[:, 0]) < 0.004), 2].min(); print('[perneira] gancho da calça em z %.3f' % gancho_z)
ANG = np.linspace(0, 360.0, VOLTA, endpoint=False)       # 0: frente; 90: lado de fora
ZS = np.linspace(Z0, Z1, ANEIS)
# altura da beirada de cima, em volta da coxa: sobe para o lado de fora, onde a tira a prende ao cinto
TOPO = lambda g: periodica((0, 45, 90, 135, 180, 225, 270, 315), (0.772, 0.832, 0.893, 0.836, 0.772, gancho_z - 0.050, gancho_z - 0.062, gancho_z - 0.050), g)
bvh_corpo = arvore(corpo.X, corpo.F); Fg = calca.F[grande[calca.F].all(1)]; bvh_calca = arvore(calca.X, Fg)
partes = []; SUP = {}
# a volta da joelheira (metros, em volta do joelho): escudo de vaqueiro, reto em cima e em bico embaixo
_m = np.array([(0, 62), (22, 66), (43, 60), (50, 40), (50, 8), (44, -24), (30, -52), (12, -72), (0, -80)], float) * mm
JOELHO = np.concatenate([_m, (_m * [-1, 1])[-2:0:-1]]); JOELHO, _, _ = reamostra(JOELHO, 4 * mm, True); JOELHO = alisa_linha(JOELHO, 1.6, True)


def em_volta(X, sg, cx, cy):
    """Ângulo (graus, 0 na frente, 90 para fora) em volta do eixo da perna."""
    return np.degrees(np.arctan2((X[:, 0] - cx) * sg, -(X[:, 1] - cy))) % 360.0


for lado, sg in KR.LADOS:
    L = 'E' if sg > 0 else 'D'; pel = corpo.X[(corpo.X[:, 0] * sg > 0.002) & (corpo.X[:, 2] < 0.80)]
    c = np.array([pel[np.abs(pel[:, 2] - z) < 0.012][:, :2].mean(0) for z in np.linspace(0.13, 0.76, 40)])
    cx = np.interp(ZS, np.linspace(0.13, 0.76, 40), c[:, 0]); cy = np.interp(ZS, np.linspace(0.13, 0.76, 40), c[:, 1])
    cx, cy = (alisa_linha(v[:, None], 8, False)[:, 0] for v in (cx, cy))
    g, z = np.meshgrid(ANG, ZS); g, z = g.ravel(), z.ravel(); a = np.radians(g)
    D = np.stack([np.sin(a) * sg, -np.cos(a), np.zeros_like(a)], 1); C = np.stack([np.repeat(cx, VOLTA), np.repeat(cy, VOLTA), z], 1)
    # um raio nunca passa para a outra perna
    dentro = np.where(D[:, 0] * sg < -1e-6, (np.abs(C[:, 0]) - 0.002) / np.maximum(-D[:, 0] * sg, 1e-6), 9.0); longe = np.minimum(dentro, 0.19)

    def raios(bvh):
        r = np.array([raio_em_volta(bvh, C[i:i + 1], D[i:i + 1], float(longe[i]))[0] for i in range(len(C))]).reshape(ANEIS, VOLTA)
        for i in range(ANEIS):                  # onde nada foi achado, o vizinho em volta
            b = np.isnan(r[i])
            if b.all(): r[i] = r[i - 1] if i else 0.05
            elif b.any(): r[i, b] = np.interp(ANG[b], ANG[~b], r[i, ~b], period=360.0)
        return r
    rp, rc = raios(bvh_corpo), raios(bvh_calca)

    def borra(r, sz, sa):
        r = alisa_linha(r, sz, False) if sz else r
        return alisa_linha(r.T, sa, True).T
    zz = ZS[:, None]
    # folga do couro sobre a pele: justa na coxa e na batata, solta no joelho e aberta no peito do pé
    folga = np.interp(ZS, (0.088, 0.12, 0.17, 0.25, 0.35, 0.44, 0.50, 0.56, 0.66), np.array((17, 14.5, 11.5, 9.5, 9, 11, 12.5, 12, 11)) * mm)[:, None]
    baixo = borra(rp, 5, 2.5) + folga
    alto = np.maximum(borra(rc, 6, 3), borra(np.maximum(rc, borra(rc, 6, 3)), 4, 2)) + (4.4 + 2.6 * suave(0.0, 0.05, TOPO(ANG)[None, :] - zz)) * mm
    k = suave(0.56, 0.70, zz); r = borra(baixo * (1 - k) + alto * k, 3, 1.5)
    r = np.maximum(r, rp + 5 * mm); r = borra(r, 2, 1)
    X = C + D * r.reshape(-1)[:, None]
    F = []
    for i in range(ANEIS - 1):
        for j in range(VOLTA):
            m = (j + 1) % VOLTA; q = (i * VOLTA + j, i * VOLTA + m, (i + 1) * VOLTA + m, (i + 1) * VOLTA + j)
            # a diagonal alterna, para a dobra não ter lado
            F += [(q[0], q[1], q[2]), (q[0], q[2], q[3])] if (i + j) % 2 else [(q[0], q[1], q[3]), (q[1], q[2], q[3])]
    F = np.array(F, np.int64); F = F if sg > 0 else F[:, ::-1]
    if ((np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]) * (X[F].mean(1) - C[F].mean(1))).sum(1) < 0).mean() > 0.5: F = F[:, ::-1]
    # pesos: da calça em cima, da pele embaixo
    na_calca, na_pele = NaMalha(X, calca.X, Fg, bvh_calca), NaMalha(X, corpo.X, corpo.F, bvh_corpo)
    k = suave(0.54, 0.68, z)[:, None]; W = na_calca.leva(calca.W) * k + na_pele.leva(corpo.W) * (1 - k)
    al = Alisa(F, len(X)); W = al.passa(W, 10); W[W < 0.004] = 0; W /= W.sum(1, keepdims=True)
    raio_m = r.mean(1)
    arco = np.repeat(raio_m, VOLTA) * np.radians((g - 270.0) % 360.0)       # metros em volta, a partir de dentro da perna
    f = TOPO(g) - z
    ex = {'W': W, 'g': g, 'z': z, 'arco': arco, 'larg': np.repeat(raio_m, VOLTA), 'sup': np.stack([X, C], 1).reshape(len(X), 6), 'f': f}
    Xk, Fk, exk, pares = recorta_por(X, F, f, ex); Xk, Fk, exk = solda_curtas(Xk, Fk, exk, 0.9 * mm)
    nome = 'perna_' + L
    p = Parte(nome, Xk, Fk, exk['W'], 'perna')
    # UV em metros: a perna aberta por dentro (a costura some entre as coxas)
    gg = exk['g'][Fk]; aa = ((gg - 270.0) % 360.0)
    ruim = (gg.max(1) - gg.min(1) > 180) & (exk['g'][Fk].min(1) < 90); ref = np.median(gg, 1)      # a volta 360 -> 0 na frente
    # refaz os ângulos de cada face a partir da posição: o recorte interpola errado quem passa de 360 para 0
    cxk, cyk = np.interp(Xk[:, 2], ZS, cx), np.interp(Xk[:, 2], ZS, cy); gk = em_volta(Xk, sg, cxk, cyk); aa = ((gk[Fk] - 270.0) % 360.0)
    giro = aa.max(1) - aa.min(1) > 180; aa[giro] = np.where(aa[giro] < 180, aa[giro] + 360, aa[giro])
    rk = np.interp(Xk[:, 2], ZS, raio_m); p.UV = np.stack([np.radians(aa - 180.0) * rk[Fk], Xk[Fk][:, :, 2]], 2)
    al2 = Alisa(Fk, len(Xk)); cola = NaMalha(Xk, calca.X, Fg, bvh_calca); some = suave(0.55, 0.68, Xk[:, 2])

    def pose(B, ctx, p=p, al2=al2, cola=cola, some=some):
        P = leva(p.X, p.W, B); Q = cola.na_pose(ctx['pano'], ctx['giros']); Q = P + (Q - P) * some[:, None]
        # couro não amarrota ponto a ponto: o que o pano faz ali embaixo chega aqui alisado
        return P + al2.passa(Q - P, 14, 0.5)
    p.pose = pose
    voltas_ = beiradas(Fk, len(Xk)); topo = max(voltas_, key=lambda v: Xk[v[0], 2].mean())[0]; pe = min(voltas_, key=lambda v: Xk[v[0], 2].mean())[0]
    print('[perneira] %s: %d beiradas; em cima %d pontos, embaixo %d' % (nome, len(voltas_), len(topo), len(pe)))
    N = p.normais(); p.luz = (al2, 40); partes.append(p); SUP[L] = p
    viéses = {}
    for qual, volta in (('topo', topo), ('pe', pe)):
        P0, s0, (N0_,) = reamostra(alisa_linha(Xk[volta], 1.0, True), 3.2 * mm, True, [N[volta]]); P0 = alisa_linha(P0, 2.5, True); N0_ = unit(alisa_linha(N0_, 5, True))
        preso = NaMalha(P0, Xk, Fk); viéses[qual] = P0
        W0 = preso.leva(p.W); W0 = alisa_linha(W0, 3, True); W0 /= W0.sum(1, keepdims=True)

        def liga(B, ctx, preso=preso, p=p, al2=al2):
            Q = ctx[p.nome]; R = giros(p.X, Q, al2); return preso.na_pose(Q, R), preso.leva(p.normais(Q))
        partes.append(cordao('vies_%s_%s' % (qual, L), P0 - N0_ * 1.6 * mm, N0_, W0, oval(7.0 * mm, 4.6 * mm, 12), True, 'vies', 0.12, liga=(lambda B, ctx, liga=liga: (lambda a, b: (a - b * 1.6 * mm, b))(*[unit(v) if i else v for i, v in enumerate(liga(B, ctx))])), sigma=2.0))
        d, s_ = perto_da_linha(Xk, P0, True); p.campo['d_' + qual], p.campo['s_' + qual] = np.minimum(d, 0.2), s_
        p.campo['v_' + qual] = np.full(len(Xk), comprimento(P0, True)[-1])
    # a costura de fora: linha vertical a 90 graus, em metros para a frente (-) e para trás (+)
    p.campo['fora'] = np.radians(((gk - 90.0 + 180.0) % 360.0) - 180.0) * rk; p.campo['z'] = Xk[:, 2]; p.campo['g'] = gk
    # joelheira: coordenadas planas em volta do joelho
    jo = np.array([np.interp(0.505, ZS, cx), np.interp(0.505, ZS, cy), 0.505]); dz = Xk[:, 2] - 0.505; lat = np.radians(((gk - 4.0 + 180.0) % 360.0) - 180.0) * rk
    p.campo['jx'], p.campo['jy'] = lat, dz
    dj, sj = perto_da_linha(np.stack([lat, dz, np.zeros(len(lat))], 1), np.concatenate([JOELHO, np.zeros((len(JOELHO), 1))], 1), True)
    q0, q1 = JOELHO, np.roll(JOELHO, -1, 0); dentro_ = (((q0[None, :, 1] > dz[:, None]) != (q1[None, :, 1] > dz[:, None])) & (lat[:, None] < (q1 - q0)[None, :, 0] * (dz[:, None] - q0[None, :, 1]) / np.where(np.abs(q1 - q0)[None, :, 1] < 1e-12, 1e-12, (q1 - q0)[None, :, 1]) + q0[None, :, 0])).sum(1) % 2 == 1
    p.campo['joelho'], p.campo['s_joelho'] = np.clip(np.where(dentro_, dj, -dj), -0.1, 0.1), sj
    partes.append(forro(p, (np.minimum(p.campo['d_topo'], p.campo['d_pe']), 0.045), 2.2 * mm))
    bvh_p = arvore(Xk, Fk); Np = p.normais()

    def no_couro(g_, z_):
        """Pontos na superfície do couro, pelo ângulo e pela altura."""
        a_ = np.radians(g_); o = np.stack([np.interp(z_, ZS, cx), np.interp(z_, ZS, cy), z_], 1); d_ = np.stack([np.sin(a_) * sg, -np.cos(a_), np.zeros(len(a_))], 1)
        r_ = raio_em_volta(bvh_p, o, d_, 0.2, np.nan); P_ = o + d_ * r_[:, None]; pr = NaMalha(P_, Xk, Fk, bvh_p); return P_, unit(pr.leva(Np)), pr

    def segue(pr, p=p, al2=al2):
        return lambda B, ctx: (lambda Q: (pr.na_pose(Q, giros(p.X, Q, al2)), unit(pr.leva(p.normais(Q)))))(ctx[p.nome])
    # a joelheira é outra chapa de couro costurada por cima: um cordão baixo marca a volta dela
    borda = JOELHO; rr = np.interp(0.505 + borda[:, 1], ZS, raio_m); Pj, Nj, _ = no_couro(4.0 + np.degrees(borda[:, 0] / rr), 0.505 + borda[:, 1])
    Pj, _, (Nj,) = reamostra(Pj, 3.4 * mm, True, [Nj]); Pj, Nj = alisa_linha(Pj, 1.2, True), unit(alisa_linha(Nj, 3, True)); pr = NaMalha(Pj, Xk, Fk, bvh_p); Wj = pr.leva(p.W)
    partes.append(cordao('joelheira_' + L, Pj, Nj, Wj, oval(4.6 * mm, 3.4 * mm, 8, -1.2 * mm), True, 'vies', 0.12, liga=segue(pr), sigma=1.0))
    # botões de osso na costura de fora, do meio da batata para baixo
    for q, zb in enumerate((0.340, 0.286, 0.232, 0.178)):
        Pb, Nb, pr = no_couro(np.array([90.0, 90.0]), np.array([zb, zb + 0.01])); b_ = torno('botao', [(6.6, -0.6), (7.0, 1.0), (6.2, 2.6), (4.6, 3.2), (3.4, 2.7), (0, 2.5)], 18, 'botao'); b_.X *= mm
        b_ = finca(b_, Pb[0], Nb[0], [0, 0, 1], pr.leva(p.W)[0], liga=lambda B, ctx, sq=segue(pr): (lambda P_, N_: (P_[0], N_[0], P_[1] - P_[0]))(*sq(B, ctx))); b_.nome = 'botao_%d_%s' % (q, L); partes.append(b_)

# ---------------- a calça que continua à vista ----------------
X = calca.X; esc = np.full(len(X), -1.0)             # quanto cada ponto está abaixo da beirada do couro (m); negativo: à vista
for lado, sg in KR.LADOS:
    m = X[:, 0] * sg > 0; cx_ = 0.089 * sg; g = em_volta(X[m], sg, cx_, -0.008); esc[m] = TOPO(g) - X[m, 2]
fica = (esc[calca.F].min(1) < 0.024) & ~cadarco[calca.F].any(1)
ilha = pedacos(calca.F[fica], len(X)); quantos = np.bincount(ilha[np.unique(calca.F[fica])], minlength=len(X)); fica &= quantos[ilha[calca.F[:, 0]]] > 60      # retalhos do laço que sobraram soltos
pano = copia_de_pano(calca, 'calca', fica, 1)
usa = np.zeros(len(X), bool); usa[calca.F[fica]] = True; e = esc[usa]
rec = (suave(0.002, 0.018, e) * 3.5 * mm)[:, None]; pano.X = pano.X - pano.N0 * rec
CINTO = 0.968; quadril = np.zeros(len(base.ossos)); quadril[base.io['Hips']] = 1
# por baixo do couro o algodão afunda e vai com ele; na altura do cinto vai com o quadril, como o cinto
for L in 'ED':
    bvh_l = arvore(SUP[L].X, SUP[L].F)
    for v in np.nonzero((e > -0.004) & ((pano.X[:, 0] > 0) == (L == 'E')))[0]:
        h = bvh_l.find_nearest(Vector(pano.X[v]), 0.03)
        if h[0] is not None: n_ = np.array(h[1]); pano.X[v] -= n_ * max((pano.X[v] - np.array(h[0])) @ n_ + 2.4 * mm * float(suave(-0.004, 0.004, e[v])), 0) * float(suave(-0.004, 0.002, e[v]))
no_cinto = suave(CINTO - 0.044, CINTO - 0.016, pano.X[:, 2]); na_perna = suave(-0.018, -0.002, e) * (1 - no_cinto)
_, acaba = prende_pano(pano, [(SUP['E'], na_perna * (pano.X[:, 0] > 0)), (SUP['D'], na_perna * (pano.X[:, 0] <= 0)), (quadril, no_cinto)])
partes.append(pano); al_pano = Alisa(pano.F, len(pano.X))

# ---------------- o cinto, no lugar do cadarço ----------------
n = 220; ang = np.linspace(0, 360, n, endpoint=False); a = np.radians(ang)
meio = np.array([0.0, calca.X[np.abs(calca.X[:, 2] - CINTO) < 0.01][:, 1].mean()]); d = np.stack([np.sin(a), -np.cos(a), np.zeros(n)], 1)
bv = arvore(calca.X, calca.F[~cadarco[calca.F].any(1)]); R = np.stack([raio_em_volta(bv, np.repeat([[meio[0], meio[1], CINTO + w * mm]], n, 0), d, 0.25) for w in (-12, -6, 0, 6, 12)])
# onde o laço saiu ficou um vão no pano: vale o que há dos lados
r = np.where(np.isnan(R), 0, R).max(0); r = np.interp(ang, ang[r > 0], r[r > 0], period=360.0); pts = np.stack([np.sin(a), -np.cos(a)], 1) * r[:, None]
# couro esticado: o contorno convexo da cintura
from kaya_correia import _casco, _raio  # noqa: E402
r = alisa_linha(_raio(_casco(pts), np.linspace(0, 2 * math.pi, n, endpoint=False))[:, None], 3, True)[:, 0]; t_ = np.linspace(0, 2 * math.pi, n, endpoint=False)
P0 = np.stack([meio[0] + np.cos(t_) * r, meio[1] + np.sin(t_) * r, np.full(n, CINTO)], 1); P0, _, _ = reamostra(P0, 4 * mm, True); P0 = alisa_linha(P0, 2, True)
N0_ = quadros_da_linha(P0, np.tile([0, 0, 1.0], (len(P0), 1)), True)[:, :, 1]; N0_ = N0_ * np.sign(((P0 - [meio[0], meio[1], CINTO]) * N0_).sum(1))[:, None]
# o que restou do cós franzido e do laço não passa para fora do cinto
rel = pano.X[:, :2] - meio; rv = np.linalg.norm(rel, axis=1); aP = np.degrees(np.arctan2(P0[:, 1] - meio[1], P0[:, 0] - meio[0])); oP = np.argsort(aP)
rb = np.interp(np.degrees(np.arctan2(rel[:, 1], rel[:, 0])), aP[oP], np.linalg.norm(P0[:, :2] - meio, axis=1)[oP], period=360.0) - 0.8 * mm
sobra = np.maximum(rv - rb, 0) * (1 - suave(17 * mm, 27 * mm, np.abs(pano.X[:, 2] - CINTO))); pano.X[:, :2] -= rel / rv[:, None] * sobra[:, None]
print('[perneira] cós recolhido para dentro do cinto: %d pontos, até %.1f mm' % ((sobra > 1e-5).sum(), sobra.max() * 1000))
perfil = np.array([(-14.5, 0.2), (-15, 2.6), (-13.2, 3.9), (-5, 4.4), (5, 4.4), (13.2, 3.9), (15, 2.6), (14.5, 0.2)]) * mm
cinto = cordao('cinto', P0, N0_, np.tile(quadril, (len(P0), 1)), perfil, True, 'cinto', None, chato=True); partes.append(cinto)
# fivela redonda com a estrela, na frente
i = int(np.argmin(np.abs(P0[:, 0] + 0.003) + (P0[:, 1] > 0))); fr = unit(N0_[i] * [0, 1, 1])
fivela = finca(torno('fivela', [(23.5, 0.0), (24, 2.2), (22.4, 3.8), (20.2, 3.8), (19.2, 2.7), (17, 2.9), (9, 3.9), (0.0, 4.6)], 48, 'fivela'), [0, 0, 0], [0, 0, 1], [0, 1, 0], quadril)
fivela.X *= mm; fivela = finca(fivela, P0[i] + fr * 4.0 * mm, fr, [0, 0, 1], quadril); partes.append(fivela)
# de cada lado, a tira que segura a perna: uma só e larga (duas lado a lado se cruzam quando a coxa sobe)
# (o ângulo e a folga: mais para a frente o pano se dobra na virilha e engole a fita)
TIRAS = ((118.0, 'a', 1.2 * mm),)
for lado, sg in KR.LADOS:
    L = 'E' if sg > 0 else 'D'; p = SUP[L]
    for g0, id_, sobe in TIRAS:
        zt = float(TOPO(np.array([g0]))[0]); zl = np.linspace(zt - 0.030, CINTO - 0.004, 26); a0 = math.radians(g0); dr = np.array([math.sin(a0) * sg, -math.cos(a0), 0.0])
        cs = np.stack([np.full(26, 0.089 * sg), np.full(26, -0.008), zl], 1); dd_ = np.tile(dr, (26, 1)); ra = raio_em_volta(bv, cs, dd_, 0.2, np.nan); ra = np.where(np.isnan(ra), np.nanmean(ra), ra) + 1.0 * mm + sobe
        # ela nasce por trás da beirada do couro, com os dois cantos: dali para baixo mergulha, para a ponta nunca aparecer por fora
        bvh_l = arvore(p.X, p.F)
        for g_, mais in ((g0, 0.0), (g0 - 10, 1.4 * mm), (g0 + 10, 1.4 * mm)):
            a_ = math.radians(g_); rl = raio_em_volta(bvh_l, cs, np.tile([math.sin(a_) * sg, -math.cos(a_), 0.0], (26, 1)), 0.2, 0.0); ra = np.where(rl > 0, np.minimum(ra, rl - mais - 3.2 * mm - 5.0 * mm * suave(0.002, 0.016, float(TOPO(np.array([g_]))[0]) - zl)), ra)
        cc = np.array([0.089 * sg, -0.008, CINTO]); rel = P0 - cc; ic_ = np.argmin(np.linalg.norm(rel - dr * (rel @ dr)[:, None], axis=1) + 9 * ((rel @ dr) < 0)); rcinto = rel[ic_] @ dr
        ra = np.where(zl > CINTO - 0.017, np.minimum(ra, rcinto - 2.4 * mm), ra)      # em cima ela entra por trás do cinto
        # esticada: o contorno de fora, sem afundar no vão
        for _ in range(60): ra[1:-1] = np.maximum(ra[1:-1], 0.5 * (ra[:-2] + ra[2:]) - 0.10 * mm)
        ra = alisa_linha(ra[:, None], 1.2, False)[:, 0]; ra = np.where(zl > CINTO - 0.017, np.minimum(ra, rcinto - 1.8 * mm), ra)
        Pt = cs + dr * ra[:, None]; Pt = alisa_linha(Pt, 1.0, False); Nt = np.tile(dr, (26, 1))
        # a fita esticada aperta o algodão debaixo dela
        perto = np.linalg.norm(pano.X[:, None] - Pt[None, 6:], axis=2).min(1); pano.X = pano.X - pano.N0 * (2.6 * mm * (1 - suave(10 * mm, 24 * mm, perto)) * (1 - suave(CINTO - 0.022, CINTO - 0.010, pano.X[:, 2])))[:, None]
        # o rebite que a prende, no couro da perna: um ponto dele, um mais acima e um ao lado dão o lugar e o rumo na pose
        zr = zt - 0.0095; rr = raio_em_volta(arvore(p.X, p.F), np.array([[0.089 * sg, -0.008, zr]]), dr[None], 0.2)[0]; onde = np.array([0.089 * sg, -0.008, zr]) + dr * rr; ao_lado = np.cross([0, 0, 1.0], dr)
        tres = NaMalha(np.stack([onde, onde + [0, 0, 0.005], onde + ao_lado * 0.005]), p.X, p.F)

        def assenta(V, tres=tres):
            q = tres.leva(V); return q[0], unit(np.cross(q[2] - q[0], q[1] - q[0])), q[1] - q[0]
        o_, f_, c_ = assenta(p.X); vira = np.sign(f_ @ dr); reb = torno('rebite', [(6.2, 0), (6.4, 1.2), (5.2, 2.4), (2.6, 3.2), (0, 3.4)], 20, 'metal'); reb.X *= mm

        ia, ib = int(np.argmin(np.abs(zl - zr))), int(np.argmin(np.abs(zl - CINTO + 0.016))); u_ = suave(ia, ib, np.arange(26))[:, None]; Wt = tres.leva(p.W)[:1] * (1 - u_) + quadril * u_; q0 = quadro(f_, c_); hips = base.io['Hips']
        Nt = unit(f_ * vira * (1 - u_) + N0_[ic_] * u_)      # deitada no couro embaixo e no cinto em cima, para nenhum canto levantar

        def liga(B, ctx, sobe=sobe, Pt=Pt, Nt=Nt, assenta=assenta, o_=o_, q0=q0, ia=ia, ib=ib, hips=hips, nome=p.nome):
            # presa em dois pontos, no cinto e no rebite: entre eles é uma curva lisa, que só se desvia do pano que se vê
            if 'bvh' not in ctx: ctx['bvh'] = arvore(ctx['calca'], pano.F)
            o, f, c = assenta(ctx[nome]); R = quadro(f, c) @ q0.T; Q, Nq = ponte(Pt, Nt, ia, ib, (R, o - R @ o_), (B[hips, :3, :3], B[hips, :3, 3]))
            for _ in range(6):
                d = np.zeros(26)
                for v in range(ia + 1, ib):
                    h = ctx['bvh'].find_nearest(Vector(Q[v]), 0.05)
                    if h[0] is not None: d[v] = max(1.2 * mm + sobe - (Q[v] - np.array(h[0])) @ np.array(h[1]), 0)
                if d.max() < 0.1 * mm: break
                Q = Q + Nq * np.maximum(alisa_linha(d[:, None], 2.5, False), 0.6 * d[:, None])
            return Q, Nq
        tira = cordao('tira_%s_%s' % (id_, L), Pt, Nt, Wt, np.array([(-12.5, 0), (-12.8, 1.2), (-11.6, 2.0), (0, 2.3), (11.6, 2.0), (12.8, 1.2), (12.5, 0)]) * mm, False, 'tira', 0.12, liga=liga, sigma=1.0, chato=True); partes.append(tira)
        partes.append(finca(reb, o_ - f_ * vira * 0.3 * mm, f_ * vira, c_, tres.leva(p.W)[0], liga=lambda B, ctx, assenta=assenta, vira=vira, nome=p.nome: (lambda o, f, c: (o - f * vira * 0.3 * mm, f * vira, c))(*assenta(ctx[nome]))))
        partes[-1].nome = 'rebite_%s_%s' % (id_, L)

formas_corretivas(base, 'Calca', calca, [SUP['E'], SUP['D'], pano]); acaba()
# na virilha, com a coxa a meio caminho, os vincos da calça viravam pontas: na faixa à vista o pano se acomoda liso
solta = suave(0.83, 0.88, pano.X[:, 2]) * (1 - suave(CINTO - 0.023, CINTO - 0.016, pano.X[:, 2])) * (1 - suave(0.0, 0.05, pano.X[:, 1]))
relaxa_dobras(base, pano, {um: solta * suave(-0.02, 0.03, pano.X[:, 0] * s) for um, s in (('Left', 1), ('Right', -1))}); pano.pronta = True
formas_corretivas(base, 'Calca', calca, partes)
for p in partes:
    if p.nome.startswith('tira_'): acerta_dobras(base, p, 'Left' if p.nome.endswith('_E') else 'Right', pano, SUP[p.nome[-1]])
# ilhas do desenho: a perna (as duas usam a mesma), as fitas e os metais
for nm in ('perna_E', 'perna_D'): pass
grupos = [[(p, None) for p in partes if p.nome.startswith('perna_')]]
fita = [p for p in partes if p.tinta in ('vies', 'cinto', 'tira')]; metal = [p for p in partes if p.tinta in ('metal', 'fivela')]
for tinta, larg, alto in (('vies', 0.12, 0.016), ('cinto', 0.62, 0.038), ('tira', 0.12, 0.030)):
    g_ = [(p, None) for p in partes if p.tinta == tinta]
    for p, _ in g_: p.UV = p.UV * [larg, alto]
    grupos.append(g_)
for tinta, lado_ in (('fivela', 0.075), ('metal', 0.030), ('botao', 0.030)):
    g_ = [(p, None) for p in partes if p.tinta == tinta]
    for p, _ in g_: p.UV = p.UV * lado_
    grupos.append(g_)
esc_uv = desdobra([g_ for g_ in grupos if g_])
print('[perneira] textura: %.0f pixels por metro em 2048' % (esc_uv * 2048))
grava(os.path.join(SAI, 'perneira.npz'), partes, escala=esc_uv, fivela=np.concatenate([P0[i], fr]))
