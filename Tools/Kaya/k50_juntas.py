"""Etapa 50: prepara o corpo para o esqueleto.

  blender -b --factory-startup -P Tools/Kaya/k50_juntas.py

- Gira antebraços e mãos 90 graus, para as palmas olharem as coxas quando os braços descem (o corpo do Meshy vem
  com as palmas para a frente).
- Mede onde fica cada junta: no centro do membro (ombro, cotovelo, punho, joelho, tornozelo), e nos dedos da mão e
  do pé, achados pela própria forma (cada dedo é um "morro" que se separa dos vizinhos na altura da membrana).
Saída: Builds/kaya/k50.blend e k50_juntas.json (juntas ainda na pose de origem, pernas abertas).
"""
import bpy, os, sys, json, math
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *

abre('k45.blend')
O = bpy.data.objects
corpo = O['corpo']
X, F, UV = le(corpo)
n = len(X)
A = arestas_np(F, n)
Wm, nomes = matriz_pesos(corpo)
gi = {nm: i for i, nm in enumerate(nomes)}
JM = {k: np.array(v) for k, v in json.load(open(os.path.join(OUT, 'k10_juntas.json')))['corpo'].items()}
sim = json.load(open(os.path.join(OUT, 'k20_simetria.json')))
zq = sim['z_queixo']; x0 = sim['t'][0] / 2
Z = np.array([0.0, 0.0, 1.0])
J = {}
PAI = {}
info = {}


def w(*ns):
    return sum(Wm[:, gi[x]] for x in ns)


def viz_de(As):
    v = {}
    for a, b in As:
        v.setdefault(int(a), []).append(int(b)); v.setdefault(int(b), []).append(int(a))
    return v


def morros(idx, viz, g, limiar, quantos):
    """Os 'quantos' morros mais altos do campo g (pontas de dedo): para cada um, o vértice da ponta, o vértice onde
    ele se junta a outro morro (a membrana) e os vértices que são só dele."""
    ordem = idx[np.argsort(-g[idx])]

    def passada(pontas):
        pai = {}; topo = {}; rot = {}; eventos = []; teia = {}; dono = {}

        def acha(v):
            while pai[v] != v:
                pai[v] = pai[pai[v]]; v = pai[v]
            return v
        for v in ordem:
            v = int(v)
            raizes = {acha(u) for u in viz.get(v, ()) if u in pai}
            if not raizes:
                pai[v] = v; topo[v] = v
                rot[v] = pontas.index(v) if (pontas is not None and v in pontas) else None
            else:
                r = max(raizes, key=lambda q: g[topo[q]])
                rs = {rot[q] for q in raizes if rot[q] is not None}
                if len(rs) >= 2 or -1 in rs:
                    for q in rs:
                        if q != -1 and q not in teia:
                            teia[q] = v
                    novo = -1
                elif len(rs) == 1:
                    novo = next(iter(rs))
                else:
                    novo = None
                pai[v] = r
                for q in raizes:
                    if q != r:
                        eventos.append((g[topo[q]] - g[v], topo[q], v))
                        pai[q] = r
                rot[r] = novo
            dono[v] = rot[acha(v)]
        return eventos, teia, dono
    eventos, _, _ = passada(None)
    eventos.sort(key=lambda e: -e[0])
    pontas = [int(ordem[0])] + [int(e[1]) for e in eventos if e[0] > limiar][:quantos - 1]
    _, teia, dono = passada(pontas)
    membros = [[] for _ in pontas]
    for v, d in dono.items():
        if d is not None and d >= 0:
            membros[d].append(v)
    # os calombos pequenos dentro de um dedo nascem sem dono: herdam do vizinho
    for _ in range(6):
        for v, d in list(dono.items()):
            if d is None:
                for u in viz.get(v, ()):
                    du = dono.get(u)
                    if du is not None and du >= 0 and g[v] > g[teia.get(du, v)]:
                        dono[v] = du; membros[du].append(v); break
    return pontas, teia, [np.array(m, np.int64) for m in membros]


def eixo_de(P):
    c = P.mean(0)
    _, _, vt = np.linalg.svd(P - c, full_matrices=False)
    return c, vt[0]


# ================= braços =================
def braco(lado, sinal):
    global X
    S0, E0, P0 = JM[lado + 'Arm'], JM[lado + 'ForeArm'], JM[lado + 'Hand']
    wb = w(lado + 'Arm', lado + 'ForeArm', lado + 'Hand', lado + 'Shoulder')
    fb = (wb[F] > 0.5).all(1)
    d = unit(E0 - S0)
    c1 = secao(X, F, S0 + (E0 - S0) * 0.40, d, 0.09, fb)[0]; c2 = secao(X, F, S0 + (E0 - S0) * 0.85, d, 0.09, fb)[0]
    eixo_b = unit(c2 - c1)
    S = c1 + eixo_b * ((S0 - c1) @ eixo_b)
    d = unit(P0 - E0)
    f1 = secao(X, F, E0 + (P0 - E0) * 0.25, d, 0.08, fb)[0]; f2 = secao(X, F, E0 + (P0 - E0) * 0.75, d, 0.08, fb)[0]
    eixo_a = unit(f2 - f1)
    E = secao(X, F, E0, unit(eixo_b + eixo_a), 0.08, fb)[0]
    # o punho é o ponto mais fino entre o antebraço e a palma
    perfil = []
    for s in np.arange(0.12, 0.30, 0.004):
        c, r, per = secao(X, F, f1 + eixo_a * ((E - f1) @ eixo_a + s), eixo_a, 0.075, fb)
        if c is not None:
            perfil.append((s, per, c))
    k = int(np.argmin([p[1] for p in perfil]))
    s_fino = perfil[k][0]
    P = secao(X, F, f1 + eixo_a * ((E - f1) @ eixo_a + s_fino + 0.008), eixo_a, 0.075, fb)[0]
    print('[k50] %s: braço %.3f, antebraço %.3f; punho mais fino a %.3f do cotovelo (perímetro %.3f); Meshy punha o punho a %.3f'
          % (lado, np.linalg.norm(E - S), np.linalg.norm(P - E), s_fino, perfil[k][1], (P0 - E) @ eixo_a))
    # giro do antebraço: nada no cotovelo, 90 graus do punho em diante
    eixo_a = unit(P - E); L = np.linalg.norm(P - E)
    t = ((X - E) @ eixo_a) / L
    rel = X - E; longe = np.linalg.norm(rel - np.outer(rel @ eixo_a, eixo_a), axis=1)
    m = (w(lado + 'ForeArm', lado + 'Hand') > 0.05) & (longe < 0.30) & (t > 0)
    tt = np.clip((t - 0.08) / 0.86, 0, 1)
    rampa = 0.5 * tt + 0.5 * tt * tt * (3 - 2 * tt)
    X = gira(X, E, eixo_a, sinal * (math.pi / 2) * rampa * m)
    J[lado + 'Arm'] = S; J[lado + 'ForeArm'] = E; J[lado + 'Hand'] = P
    info[lado + '_antebraco'] = {'eixo': eixo_a.tolist(), 'comprimento': float(L)}
    return E, P, eixo_a


def mao(lado, E, P, eixo_a):
    L = np.linalg.norm(P - E)
    t = ((X - E) @ eixo_a) / L
    sel = (w(lado + 'Hand', lado + 'ForeArm') > 0.5) & (t > 0.90)
    As = A[sel[A[:, 0]] & sel[A[:, 1]]]
    sem = np.nonzero(sel & (t < 0.97))[0]
    g = dist_geo(X, As, sem, 1.0)
    idx = np.nonzero(sel & np.isfinite(g))[0]
    viz = viz_de(As)
    pontas, teia, membros = morros(idx, viz, g, 0.018, 5)
    if len(pontas) != 5:
        raise RuntimeError('%s: achei %d dedos' % (lado, len(pontas)))
    polegar = min(range(5), key=lambda k: g[teia[k]])
    outros = [k for k in range(5) if k != polegar]
    h = unit(np.mean([X[pontas[k]] for k in outros], axis=0) - P)
    atr = X[pontas[polegar]] - P
    atr = unit(atr - h * (atr @ h))
    outros.sort(key=lambda k: -((X[pontas[k]] - P) @ atr))
    nomes_d = {polegar: 'Thumb'}
    for nome_d, k in zip(('Index', 'Middle', 'Ring', 'Pinky'), outros):
        nomes_d[k] = nome_d
    dedo_v = -np.ones(n, np.int64)
    res = {}
    for k in range(5):
        V = membros[k]
        dedo_v[V] = k
        c, d = eixo_de(X[V])
        if (X[pontas[k]] - c) @ d < 0:
            d = -d
        s = (X[V] - c) @ d
        s_ponta = s.max(); s_teia = (X[teia[k]] - c) @ d
        livre = s_ponta - s_teia
        fk = np.zeros(n, bool); fk[V] = True
        ff = fk[F].all(1)

        def centro(sv):
            q = secao(X, F, c + d * sv, d, 0.02, ff)[0]
            return q if q is not None else c + d * sv
        base = centro(s_teia + 0.25 * livre); meio = centro(s_teia + 0.60 * livre)
        dp = unit(meio - base)
        if nomes_d[k] == 'Thumb':
            mcp = base + dp * (-(0.25 + 0.10) * livre)
            total = s_ponta - (s_teia - 0.10 * livre)
            ip = centro(s_teia - 0.10 * livre + 0.56 * total)
            ponta = centro(s_ponta - 0.004) + d * 0.004
            rad = P + atr * 0.020
            cmc = mcp + (rad - mcp) * 0.80
            cadeia = [cmc, mcp, ip, ponta]
        else:
            s_mcp = s_teia - 0.30 * livre
            total = s_ponta - s_mcp
            mcp = base + dp * (s_mcp - (s_teia + 0.25 * livre))
            pip = centro(s_mcp + 0.47 * total); dip = centro(s_mcp + 0.75 * total)
            ponta = centro(s_ponta - 0.004) + d * 0.004
            cadeia = [mcp, pip, dip, ponta]
        res[nomes_d[k]] = cadeia
        print('[k50]   %s%-6s livre %.3f; ossos %s' % (lado[0], nomes_d[k], livre, ' '.join('%.3f' % np.linalg.norm(cadeia[i + 1] - cadeia[i]) for i in range(3))))
        for i, p in enumerate(cadeia):
            nome_j = '%sHand%s%d' % (lado, nomes_d[k], i + 1)
            J[nome_j] = p
            PAI[nome_j] = lado + 'Hand' if i == 0 else '%sHand%s%d' % (lado, nomes_d[k], i)
    # rótulo de dedo por vértice (0 polegar ... 4 mínimo), para os pesos
    ordem_d = {'Thumb': 0, 'Index': 1, 'Middle': 2, 'Ring': 3, 'Pinky': 4}
    rot = np.zeros(n)
    for k in range(5):
        rot[membros[k]] = (ordem_d[nomes_d[k]] + 1) / 10.0
    grupo(corpo, 'k_dedo_' + lado, rot)
    info[lado + '_palma'] = {'atravessado': atr.tolist(), 'ao_longo': h.tolist()}


# ================= pernas =================
def perna(lado):
    H0, K0, A0 = JM[lado + 'UpLeg'], JM[lado + 'Leg'], JM[lado + 'Foot']
    wp = w(lado + 'UpLeg', lado + 'Leg', lado + 'Foot', lado + 'ToeBase')
    fp = (wp[F] > 0.5).all(1)
    d = unit(K0 - H0)
    c1 = secao(X, F, H0 + (K0 - H0) * 0.45, d, 0.13, fp)[0]; c2 = secao(X, F, H0 + (K0 - H0) * 0.85, d, 0.11, fp)[0]
    eixo_c = unit(c2 - c1)
    d = unit(A0 - K0)
    s1 = secao(X, F, K0 + (A0 - K0) * 0.25, d, 0.10, fp)[0]; s2 = secao(X, F, K0 + (A0 - K0) * 0.75, d, 0.09, fp)[0]
    eixo_s = unit(s2 - s1)
    K = secao(X, F, K0, unit(eixo_c + eixo_s), 0.11, fp)[0]
    na_coxa = c1 + eixo_c * ((H0[2] - c1[2]) / eixo_c[2])
    H = np.array([H0[0], 0.5 * (na_coxa[1] + 0.03), H0[2]])
    ct = secao(X, F, np.array([A0[0], A0[1], 0.10]), Z, 0.07, fp)[0]
    T = np.array([ct[0], ct[1], 0.085])
    # eixo do pé pela sola
    sola = np.nonzero((w(lado + 'Foot', lado + 'ToeBase') > 0.5) & (X[:, 2] < 0.03))[0]
    c, f = eixo_de(X[sola] * np.array([1, 1, 0]))
    f = unit(f * np.array([1, 1, 0]))
    if f[1] > 0:
        f = -f
    u = X[sola] @ f
    comp = u.max() - u.min()
    B = T + f * (0.06 / 0.45) - Z * 0.06
    ponta = B + f * (u.max() - B @ f)
    print('[k50] %s: coxa %.3f, canela %.3f; quadril Meshy y %.3f, eixo da coxa y %.3f -> %.3f; tornozelo %s; pé %.3f, aberto %.1f graus; bola a %.0f%% do pé'
          % (lado, np.linalg.norm(K - H), np.linalg.norm(T - K), H0[1], na_coxa[1], H[1], np.round(T, 3).tolist(), comp,
             math.degrees(math.atan2(abs(f[0]), -f[1])), 100 * (B @ f - u.min()) / comp))
    J[lado + 'UpLeg'] = H; J[lado + 'Leg'] = K; J[lado + 'Foot'] = T; J[lado + 'ToeBase'] = B; J[lado + 'Toe_End'] = ponta
    info[lado + '_pe'] = {'frente': f.tolist(), 'calcanhar': float(u.min()), 'ponta': float(u.max())}
    # dedos do pé: os vãos entre eles aparecem como reentrâncias no contorno da frente do pé visto de cima
    wf = w(lado + 'Foot', lado + 'ToeBase')
    uu = X @ f
    lat = np.cross(Z, f)
    if lat[0] * (1 if lado == 'Left' else -1) < 0:
        lat = -lat                       # aponta para fora do corpo
    ll = X @ lat
    frente = np.nonzero((wf > 0.5) & (uu > u.min() + 0.70 * comp))[0]
    l0, l1 = ll[frente].min(), ll[frente].max()
    passo = 0.0012
    nb = int((l1 - l0) / passo) + 1
    perfil = np.full(nb, -np.inf)
    np.maximum.at(perfil, ((ll[frente] - l0) / passo).astype(int), uu[frente])
    for k in range(1, nb):
        if not np.isfinite(perfil[k]):
            perfil[k] = perfil[k - 1]
    pf = np.convolve(np.pad(perfil, 2, mode='edge'), np.ones(5) / 5, mode='valid')
    # reentrâncias: mínimos locais com pelo menos 1,5 mm de fundo dos dois lados
    vaos = []
    for k in range(3, nb - 3):
        if pf[k] <= pf[k - 1] and pf[k] <= pf[k + 1]:
            e = pf[:k].max() - pf[k]; d_ = pf[k + 1:].max() - pf[k]
            el = pf[max(0, k - 14):k].max() - pf[k]; dl = pf[k + 1:k + 15].max() - pf[k]
            if min(el, dl) > 0.0015:
                if vaos and k - vaos[-1][0] < 5:
                    if pf[k] < vaos[-1][1]:
                        vaos[-1] = (k, pf[k])
                else:
                    vaos.append((k, pf[k]))
    print('[k50]   vãos entre os dedos do pé: %d, em %s (largura da frente %.3f)' % (len(vaos), ['%.3f' % (l0 + k * passo - l0) for k, _ in vaos], l1 - l0))
    rot = np.zeros(n)
    # o vão do dedão é o único nítido nesse contorno, porque os dedos não apontam para onde o pé aponta.
    # Com ele se mede a direção do dedão, e o contorno é refeito nessa direção.
    larg = l1 - l0
    c1 = (vaos[0][0] * passo) if (vaos and 0.30 < vaos[0][0] * passo / larg < 0.50) else 0.40 * larg
    u_vao = vaos[0][1] if vaos else u.max() - 0.03
    dedao = frente[(ll[frente] < l0 + c1) & (uu[frente] > u_vao - 0.004)]
    pe_ = dedao[uu[dedao] < u_vao + 0.004]; bico = dedao[uu[dedao] > uu[dedao].max() - 0.008]
    td = unit((np.median(X[bico], axis=0) - np.median(X[pe_], axis=0)) * np.array([1, 1, 0]))
    # neste corpo os dedos apontam para a frente do corpo, e não para onde o pé (aberto) aponta
    td = np.array([0.0, -1.0, 0.0])
    lt_ = np.cross(Z, td)
    if lt_ @ lat < 0:
        lt_ = -lt_
    ut = X @ td; lt = X @ lt_
    fr = np.nonzero((wf > 0.5) & (uu > B @ f - 0.012))[0]
    m0, m1 = lt[fr].min(), lt[fr].max()
    nb = int((m1 - m0) / passo) + 1
    perfil = np.full(nb, -np.inf)
    np.maximum.at(perfil, ((lt[fr] - m0) / passo).astype(int), ut[fr])
    for k in range(1, nb):
        if not np.isfinite(perfil[k]):
            perfil[k] = perfil[k - 1]
    pf = np.convolve(np.pad(perfil, 1, mode='edge'), np.ones(3) / 3, mode='valid')
    vaos = []
    for k in range(4, nb - 4):
        if pf[k] <= pf[k - 1] and pf[k] <= pf[k + 1]:
            el = pf[max(0, k - 12):k].max() - pf[k]; dl = pf[k + 1:k + 13].max() - pf[k]
            if min(el, dl) > 0.0010:
                if vaos and k - vaos[-1][0] < 6:
                    if pf[k] < vaos[-1][1]:
                        vaos[-1] = (k, pf[k])
                else:
                    vaos.append((k, pf[k]))
    larg = m1 - m0
    print('[k50]   dedos apontam %.1f graus para dentro do eixo do pé; vãos achados: %d em %s de %.3f'
          % (math.degrees(math.acos(min(1, td @ f))), len(vaos), ['%.3f' % (k * passo) for k, _ in vaos], larg))
    if len(vaos) == 4:
        lim = [m0] + [m0 + k * passo for k, _ in vaos] + [m1 + 1e-6]
        fundos = [v[1] for v in vaos]
    else:
        c1 = (vaos[0][0] * passo) if (vaos and 0.30 < vaos[0][0] * passo / larg < 0.62) else 0.50 * larg
        resto = larg - c1
        lim = [m0, m0 + c1, m0 + c1 + 0.27 * resto, m0 + c1 + 0.52 * resto, m0 + c1 + 0.76 * resto, m1 + 1e-6]
        fundos = None
    recuo = [0.006, 0.000, -0.007, -0.015, -0.024]          # a linha das juntas dos dedos é oblíqua
    Bu = B @ td
    for pos, nome_d in enumerate(('Big', 'Index', 'Middle', 'Ring', 'Pinky')):
        a_, b_ = lim[pos], lim[pos + 1]
        banda = fr[(lt[fr] >= a_) & (lt[fr] < b_)]
        u_ponta = ut[banda].max()
        V = banda[ut[banda] > u_ponta - 0.018]
        rot[banda[ut[banda] > Bu + recuo[pos]]] = (pos + 1) / 10.0
        lado_c = float(np.median(lt[V]))
        zc = float(np.median(X[V][:, 2]))

        def no(uv, zv):
            return td * uv + lt_ * lado_c + Z * zv
        u1 = min(Bu + recuo[pos], u_ponta - 0.022)
        j1 = no(u1, max(zc, 0.016)); j2 = no(u1 + 0.55 * (u_ponta - u1), zc); j3 = no(u_ponta, zc)
        for i, p in enumerate((j1, j2, j3)):
            nome_j = '%sToe%s%d' % (lado, nome_d, i + 1)
            J[nome_j] = p
            PAI[nome_j] = lado + 'ToeBase' if i == 0 else '%sToe%s%d' % (lado, nome_d, i)
        print('[k50]     %s%-6s largura %.3f, ossos %.3f %.3f' % (lado[0], nome_d, b_ - a_, np.linalg.norm(j2 - j1), np.linalg.norm(j3 - j2)))
    info[lado + '_pe'].update({'dedos_frente': td.tolist(), 'dedos_lado': lt_.tolist(), 'limites': [float(v) for v in lim]})
    grupo(corpo, 'k_artelho_' + lado, rot)


EL, PL, eaL = braco('Left', +1)
ER, PR, eaR = braco('Right', -1)
mao('Left', EL, PL, eaL)
mao('Right', ER, PR, eaR)
perna('Left'); perna('Right')

# ================= tronco e cabeça =================
xs = 0.5 * (J['LeftUpLeg'][0] + J['RightUpLeg'][0])
xs = 0.5 * (xs + x0)
ys = 0.065
topo = float(X[:, 2].max())
for nome, z in (('Hips', JM['Hips'][2]), ('Spine', JM['Spine02'][2]), ('Spine1', JM['Spine01'][2]), ('Spine2', JM['Spine'][2]),
                ('Neck', JM['neck'][2] + 0.006), ('Head', zq + 0.022), ('HeadTop_End', topo)):
    J[nome] = np.array([xs, ys, z])
for lado, s in (('Left', 1), ('Right', -1)):
    a = J[lado + 'Arm']
    J[lado + 'Shoulder'] = np.array([xs + s * 0.032, a[1], a[2]])
PAI.update({'Hips': None, 'Spine': 'Hips', 'Spine1': 'Spine', 'Spine2': 'Spine1', 'Neck': 'Spine2', 'Head': 'Neck', 'HeadTop_End': 'Head'})
for lado in ('Left', 'Right'):
    PAI.update({lado + 'Shoulder': 'Spine2', lado + 'Arm': lado + 'Shoulder', lado + 'ForeArm': lado + 'Arm', lado + 'Hand': lado + 'ForeArm',
                lado + 'UpLeg': 'Hips', lado + 'Leg': lado + 'UpLeg', lado + 'Foot': lado + 'Leg', lado + 'ToeBase': lado + 'Foot', lado + 'Toe_End': lado + 'ToeBase'})
print('[k50] coluna em x %.4f y %.3f; cabeça gira em z %.3f; topo %.3f' % (xs, ys, J['Head'][2], topo))

poe_co(corpo, X)
json.dump({'juntas': {k: [float(c) for c in v] for k, v in J.items()}, 'pais': PAI, 'info': info, 'z_queixo': zq, 'x_meio': x0},
          open(os.path.join(OUT, 'k50_juntas.json'), 'w'), indent=1)
salva('k50.blend')

# ================= fotos =================
pares = [(k, v) for k, v in PAI.items() if v]
pecas = [O[nm] for nm in ('Cabelo', 'Camisa', 'Calca', 'Alpercatas')]


def par(nome, de, alvo, larg, res, so_juntas=None, grossura=0.004):
    jj = J if so_juntas is None else {k: v for k, v in J.items() if so_juntas(k)}
    var = varetas('k_varetas', jj, pares, grossura=grossura)
    foto(nome + '-c', de, alvo, larg, res=res, modo='forma', so=[corpo])
    foto(nome + '-v', de, alvo, larg, res=res, modo='objeto', so=[var], transparente=True)


par('k50-frente', (0, -6, 0.88), (0, 0, 0.88), 1.9, (1100, 1500))
par('k50-lado', (6, 0, 0.88), (0, 0, 0.88), 1.9, (1100, 1500))
for letra, lado, s in (('E', 'Left', 1), ('D', 'Right', -1)):
    p = J[lado + 'Hand']; q = J[lado + 'HandMiddle2']
    c = (p + q) / 2 + (q - p) * 0.35
    ao = np.array(info[lado + '_palma']['ao_longo']); atr = np.array(info[lado + '_palma']['atravessado'])
    nrm = unit(np.cross(ao, atr)) * s
    so = lambda k, lado=lado: k.startswith(lado + 'Hand')
    par('k50-mao%s-dorso' % letra, c - nrm * 0.5 * (1 if (c - nrm)[0] * s > c[0] * s else -1), c, 0.24, (1000, 1000), so, 0.0018)
    par('k50-mao%s-palma' % letra, c + nrm * 0.5 * (1 if (c - nrm)[0] * s > c[0] * s else -1), c, 0.24, (1000, 1000), so, 0.0018)
    par('k50-mao%s-polegar' % letra, c + atr * 0.5, c, 0.24, (1000, 1000), so, 0.0018)
    t = J[lado + 'ToeBase']
    so = lambda k, lado=lado: k.startswith(lado + 'Toe') or k == lado + 'Foot'
    par('k50-pe%s-alto' % letra, t + np.array([0, 0.021, 0.30]), t + np.array([0, 0.02, 0]), 0.30, (1000, 1000), so, 0.0018)
    par('k50-pe%s-lado' % letra, t + np.array([s * 6, 0.03, 0.05]), t + np.array([0, 0.03, 0.05]), 0.36, (1000, 800), so, 0.0018)
voltas('k50-junto', [corpo] + pecas, modo='cor', vistas=('frente', '3-4'))
print('[k50] pronto')
