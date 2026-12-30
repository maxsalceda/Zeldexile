"""O que é só do cavalo Sete-Estrelo: ossos a mais, pálpebras, pose e movimentos. Não roda sozinho: cur_bicho.py lê as duas partes na hora certa.

Como um gesto se escreve: `trilha` recebe a lista de poses (quando sai, quanto demora, para onde vai, quem lidera). Cada osso do pescoço sai com um
atraso próprio: "cabeca" lidera quando ele presta atenção em algo, "base" quando baixa o pescoço. O corpo compensa sozinho (`corpo_segue`): o peso vai
para a frente quando a cabeça desce e para o lado contrário quando ela vira. Rabo é corrente de molas: só a raiz é comandada. Nada aqui é uma onda
regular, fora a respiração e a mastigação. Todo gesto começa e termina na pose neutra com os quatro cascos no lugar, para o jogo ligar um no outro
sem arrastar casco; os laços têm instantes calmos (CALMO) em que estão nessa mesma pose, copiados em Domain/HorseMind.cs."""
novos = {'ventre': ((0, .02, 1.20), (0, -.22, 1.20), 'costas'), 'beico': (tuple(cab + eixo * comp * .80), tuple(bico + eixo * .02), 'cabeca')}
ativa(ro); bpy.ops.object.mode_set(mode='EDIT')
for n, (a_, z_, pai) in novos.items(): osso(n, a_, z_, pai)
TRONCO['beico'] = novos['beico'][:2]; bpy.ops.object.mode_set(mode='OBJECT'); nb = [x for x, _ in ORD]; ib = {n: i for i, n in enumerate(nb)}; W = np.concatenate([W, np.zeros((len(V), len(novos)))], 1)
def toma(n, f): W[:] *= (1 - f)[:, None]; W[:, ib[n]] += f
# costelas: abrem quando ele respira, sem mexer no dorso nem na barra das pernas
toma('ventre', .85 * su(-.50, -.22, V[:, 1]) * su(.42, .16, V[:, 1]) * su(1.44, 1.26, V[:, 2]) * su(.86, .96, V[:, 2]))
# beiço de cima e narinas
toma('beico', su(comp * .84, comp * 1.0, t) * (1 - mj) * (V[:, 1] < cab[1]) * (np.linalg.norm(V - bico, axis=1) < comp * .5))
# ===== movimentos
NEUTRO = {n: np.array(TRONCO[n][0], float) for n in TRONCO}; NPE = len(PESC); OLHO = {}
CASCO_R = {}
for q, p in PERNA.items():                                               # do meio da sola à pinça e ao talão
    f = V[(V[:, 2] < .03) & (np.linalg.norm(V[:, :2] - p['C'][:2], axis=1) < .13)]; CASCO_R[q] = (p['C'][1] - f[:, 1].min(), f[:, 1].max() - p['C'][1])
def palpebras():
    """Uma concha da cor do pelo sobre cada olho. O osso dela fica debaixo da pele, na beira de cima do olho: em escala zero ela some, em escala um fecha o olho."""
    from mathutils.bvhtree import BVHTree
    bv = BVHTree.FromPolygons([Vector(p) for p in V], [tuple(p.vertices) for p in o.data.polygons]); pts, fcs, cor, dono = [], [], [], []; uv0 = o.data.uv_layers.active.data
    def uv_em(p):                                                        # a cor da pele naquele ponto
        h, nn, i, _ = bv.find_nearest(Vector(p)); f = o.data.polygons[i]; T_ = np.array([V[j] for j in f.vertices]); b_ = np.linalg.lstsq(np.concatenate([T_.T, np.ones((1, 3))]), np.r_[np.array(h), 1], rcond=None)[0]; return tuple(sum(b_[k] * np.array(uv0[l].uv) for k, l in enumerate(f.loop_indices)))
    for l, sx, alvo, meio in (('E', 1, (.1042, -1.4190, 1.7785), .0315), ('D', -1, (-.1225, -1.4330, 1.7790), .0350)):
        h, n, _, _ = bv.find_nearest(Vector(alvo)); E0 = np.array(h); n = np.zeros(3)
        for d in ((0, 0, 0), (0, .03, 0), (0, -.03, 0), (0, 0, .03), (0, 0, -.03)): n += np.array(bv.find_nearest(Vector(E0 + d))[1])
        n /= np.linalg.norm(n); x = np.array((0, -1., -.22)); x -= (x @ n) * n; x /= np.linalg.norm(x); u = np.cross(n, x); u *= np.sign(u[2]); b0 = len(pts); NX, NY = 9, 6; pelo, escuro = uv_em(E0 - u * .046 - x * .012), uv_em(E0 - x * .002)
        for j in range(NY + 1):
            for i in range(NX + 1):
                a, b = -1 + 2 * i / NX, (1, .62, .24, -.14, -.50, -.80, -1)[j]; m = math.sqrt(1 - a * a * .96); p = E0 + x * a * meio + u * (b * m * .0225 + .001); h, _, _, _ = bv.ray_cast(Vector(p + n * .05), Vector(-n)); h = np.array(h) if h is not None else p
                cheio = max(0., 1 - a * a) * max(0., 1 - b * b); pts.append(h + n * (.0022 * (b < .9) - .0010 + .0028 * cheio ** .5 + (.0035 * cheio ** .5 * (b > -.6) if l == 'D' else 0)))
        for j in range(NY):
            for i in range(NX): k = b0 + j * (NX + 1) + i; f = (k, k + 1, k + NX + 2, k + NX + 1); A_, B_, C_ = [pts[z] for z in f[:3]]; fcs.append(f if np.cross(B_ - A_, C_ - A_) @ n > 0 else f[::-1]); cor.append(escuro if j == NY - 1 else pelo)
        dono += [l] * (len(pts) - b0); OLHO[l] = (E0 + u * .024 - n * .012, n)
    m = bpy.data.meshes.new('palpebras'); m.from_pydata([tuple(p) for p in pts], [], fcs); m.update(); ob = bpy.data.objects.new('palpebras', m); s.collection.objects.link(ob)
    for l in 'ED': ob.vertex_groups.new(name='palpebra' + l).add([i for i, d in enumerate(dono) if d == l], 1., 'REPLACE')
    uv = m.uv_layers.new(name=o.data.uv_layers.active.name)
    for p in m.polygons:
        p.use_smooth = True
        for l_ in p.loop_indices: uv.data[l_].uv = cor[p.index]
    print('[cur] pálpebras', len(pts), 'pontos'); return ob
# as pálpebras são ossos desde já, para os clipes as moverem; a malha vem no fim, com o cabresto
_pa = palpebras(); bpy.data.objects.remove(_pa); ativa(ro); bpy.ops.object.mode_set(mode='EDIT')
for l in 'ED': osso('palpebra' + l, OLHO[l][0], OLHO[l][0] + np.array((0, 0, .03)), 'cabeca')
bpy.ops.object.mode_set(mode='OBJECT'); B0 = {b.name: np.array(b.matrix_local) for b in ro.data.bones}

NP, NV = np.array((.40, .28, .19, .13)), np.array((.20, .24, .27, .29))    # quanto de cada giro cabe a cada osso do pescoço, da base à nuca
def pose(P):
    """Graus e metros. corpo (x, y, z), arfa, rola, guina; torce (o tronco desfaz a rolagem da bacia), curva, lateral; pesc e vira e gira (listas da base do pescoço à cabeça),
    boca, mastiga, beico, orE/orD (abre, gira para fora, tomba), rabo (lados, trás: listas), casco[perna] = (dy, dz, flexão, dx), esc[perna], ar, pisE, pisD."""
    D = {'raiz': np.eye(4)}; q0 = NEUTRO['bacia']; pivo = np.array((0, .1, q0[2] * .75)); G = Rz(g(P['guina'])) @ Ry(g(P['rola'])) @ Rx(g(P['arfa'])); D['bacia'] = T4(G, pivo, pivo + np.array(P['corpo'])); ant = 'bacia'
    for n in ('lombo', 'costas', 'peito'): a = NEUTRO[n]; D[n] = D[ant] @ T4(Rz(g(P['lateral'] / 3)) @ Ry(g(-P['torce'] / 3)) @ Rx(g(P['curva'] / 3)), a, a); ant = n
    for i, n in enumerate((*PESC, 'cabeca')):
        a = NEUTRO[n]; ex = np.array(TRONCO[n][1]) - a; ex /= np.linalg.norm(ex); K = np.array([[0, -ex[2], ex[1]], [ex[2], 0, -ex[0]], [-ex[1], ex[0], 0]]); to = g(P['gira'][i])
        D[n] = D[ant] @ T4(Rz(g(P['vira'][i])) @ Rx(g(P['pesc'][i])) @ (np.eye(3) + math.sin(to) * K + (1 - math.cos(to)) * K @ K), a, a); ant = n
    a = NEUTRO['mandibula']; D['mandibula'] = D['cabeca'] @ T4(Rz(g(P['mastiga'])) @ Rx(g(P['boca'])), a, a)
    a = np.array(ro.data.bones['beico'].head_local); D['beico'] = D['cabeca'] @ T4(Rz(g(P['mastiga'] * .35)) @ Rx(g(-P['beico'])), a, a)
    for l, sx in (('E', 1), ('D', -1)):
        a = NEUTRO['orelha' + l]; e = P['or' + l]; D['orelha' + l] = D['cabeca'] @ T4(Rz(g(e[1]) * sx) @ Ry(g(e[0]) * sx) @ Rx(g(e[2])), a, a)
        a = OLHO[l][0]; k = max(.02, P['pis' + l]); D['palpebra' + l] = D['cabeca'] @ T4(np.eye(3) * k, a, a)
    a = np.array(ro.data.bones['ventre'].head_local); ar = P['ar']; D['ventre'] = D['costas'] @ T4(np.diag((1 + .030 * ar, 1., 1 + .022 * ar)), a, a)
    ant = 'bacia'
    for i in range(NR): a = np.array(RABO[i]); D[f'rabo{i + 1}'] = D[ant] @ T4(Ry(g(P['rabo'][0][i])) @ Rx(g(P['rabo'][1][i])), a, a); ant = f'rabo{i + 1}'
    for q, p in PERNA.items():
        c = P['casco'].get(q, (0, 0, 0, 0)); pai = 'bacia'; r_ = CASCO_R[q]; fl = c[2]
        if q[0] == 'F': a = p['esc']; pai = 'escapula' + q; D[pai] = D['peito'] @ T4(Rx(g(np.clip((c[0] - P['corpo'][1]) * 32 + P['esc'].get(q, 0), -15, 15))), a, a)
        z = max(c[1], (r_[0] if fl > 0 else r_[1]) * abs(math.sin(g(fl))) * .97)                  # a pinça ou o talão pousa, nunca entra no chão
        H = ap(D[pai], p['H']); C = p['C'] + (c[3], c[0], z); pq = Rx(g(fl)); F = C + pq @ (p['F'] - p['C']); r = p['rep']; h = resolve(H, F, p, .55 if q[0] == 'F' else .62)
        for i in range(3): Q = quadro(h[i], h[i + 1], h[4]) @ quadro(r[i], r[i + 1], r[4]).T; D[SEG[q][i]] = T4(Q, r[i], h[i])
        P.setdefault('_solto', {})[q] = float(np.linalg.norm(h[3] - F)); D[SEG[q][3]] = T4(pq, r[3], h[3])
    return D
ESCALA = ('ventre', 'palpebraE', 'palpebraD'); _antes = {}; SOLTO = [0.]
def poe_quadro(P, f):
    if f == 0: _antes.clear()
    D = pose(P); SOLTO[0] = max(SOLTO[0], max(P['_solto'].values()))
    for n, pai in ORD:
        b = ro.pose.bones[n]; Dp = D[pai] if pai else np.eye(4); M = Matrix((np.linalg.inv(B0[n]) @ np.linalg.inv(Dp) @ D[n] @ B0[n]).tolist()); lo, ro_, sc = M.decompose()
        if n in _antes: ro_.make_compatible(_antes[n])
        _antes[n] = ro_.copy(); b.location, b.rotation_quaternion, b.scale = lo, ro_, sc; b.keyframe_insert('rotation_quaternion', frame=f); b.keyframe_insert('location', frame=f)
        if n in ESCALA: b.keyframe_insert('scale', frame=f)

# ------------------------------------------------------------------ do que os gestos são feitos
class Fita:
    """Um clipe inteiro de uma vez: T segundos, fps quadros por segundo, laço ou não."""
    def __init__(f, T, fps, laco): f.T, f.fps, f.laco, f.n = T, fps, laco, int(round(T * fps)); f.t = np.arange(f.n + 1) / fps
    def sobe(f, t0, dur, passa=0.):
        """De 0 a 1 saindo em t0: parte macio, chega mais devagar do que partiu e, se passa > 0, vai um pouco além e assenta. No laço, conta a volta anterior."""
        def um(t):
            x = np.clip((t - t0) / dur, 0, 1) ** .82; y = x * x * x * (x * (x * 6 - 15) + 10); z = np.clip(((t - t0) / dur - .72) / .95, 0, 1); return y + passa * np.sin(np.pi * z) ** 2
        return um(f.t) + (um(f.t + f.T) if f.laco else 0)
    def pulso(f, t0, vai, fica, volta): return f.sobe(t0, vai) - f.sobe(t0 + vai + fica, volta)
    def trilha(f, ini, poses, atraso=0.):
        """ini: valor de partida; poses: (t0, duração, valor[, passa])."""
        y = np.full(f.n + 1, float(ini)); v = ini
        for k in poses: y += (k[2] - v) * f.sobe(k[0] + atraso, k[1], k[3] if len(k) > 3 else 0.); v = k[2]
        assert not f.laco or abs(v - ini) < 1e-9, 'o laço não volta ao começo'
        return y
    def solta(f, amp, semente, per=(7.3, 4.1, 2.7)):
        """Músculo vivo: deriva pequena de períodos que não se casam; zero nas pontas de um gesto."""
        rg = np.random.default_rng(semente); y = np.zeros(f.n + 1)
        for p in per: k = max(1, round(f.T / p)); y += np.sin(2 * np.pi * (k * f.t / f.T + rg.random())) * rg.uniform(.6, 1.1) / len(per) ** .5
        return amp * y * (1 if f.laco else np.sin(np.pi * np.clip(np.minimum(f.t, f.T - f.t) / .8, 0, .5)) ** 2)
    def segue(f, x, tau, z=1.):
        """O que vem depois: mola de segunda ordem atrás de x (z: 1 assenta direto, .4 passa do ponto)."""
        w = 1 / tau; h = 1 / (f.fps * 8); xx = np.interp(np.arange(f.n * 8 + 1) * h, f.t, x); y, v = xx[0], 0.; out = np.empty(f.n + 1)
        for volta in range(3 if f.laco else 1):
            out[0] = y
            for i in range(1, f.n * 8 + 1):
                v += h * (w * w * (xx[i] - y) - 2 * z * w * v); y += h * v
                if i % 8 == 0: out[i // 8] = y
        if f.laco: out[0] = out[-1]
        return out
ATRASO = dict(cabeca=np.array((.30, .22, .15, .07, .0)), base=np.array((.0, .07, .15, .22, .30)), junto=np.zeros(5))
def monta(T, fps, laco, poses, ini=(0, 0, 0, 0), peso=(), casco=None, abana=(), orE=(), orD=(), pisca=(), mastiga=(), mordidas=(), folego=(5.1, .8), semente=1, extra=None, olhosf=0., orelhas=((4, 6, 0), (4, 6, 0)), rabo0=0.):
    """poses: (t0, duração, pescoço desce, nariz desce, vira, tomba, quem lidera). ini e poses em graus, contados da pose neutra. peso: (t0, dur, x, y) em metros.
    abana: (t0, força, lado). orE/orD: (t0, dur, abre, gira, tomba). pisca: (t0, tempo fechado). mastiga: (de, até). mordidas: (t0, força, lado)."""
    f = Fita(T, fps, laco); t = f.t; Z = lambda: np.zeros(f.n + 1); pe, vi, gi = [[Z() for _ in range(5)] for _ in range(3)]
    PN, YN, HN, HV, TB = [np.zeros((5, f.n + 1)) for _ in range(5)]
    for b in range(5):
        v = list(ini)
        for (Y, j) in ((PN, 0), (HN, 1), (YN, 2), (TB, 3)): Y[b] += ini[j]
        for k in poses:
            e = f.sobe(k[0] + ATRASO[k[6]][b] * min(1, k[1] / 1.1), k[1], .05 if k[6] == 'cabeca' else .03)
            for (Y, j) in ((PN, 0), (HN, 1), (YN, 2), (TB, 3)): Y[b] += (k[2 + j] - v[j]) * e; v[j] = k[2 + j]
        # (no laço as somas dos deltas dão zero: a volta anterior já conta em sobe)
    for b in range(4): pe[b] += PN[b] * NP[b]; vi[b] += YN[b] * .62 * NV[b]; gi[b] += TB[b] * .10
    pe[4] += HN[4]; vi[4] += YN[4] * .38; gi[4] += TB[4] * .7
    for b in range(5): pe[b] += f.solta(.30, semente * 10 + b); vi[b] += f.solta(.32, semente * 10 + 5 + b, (8.7, 5.3, 3.1))
    desce, lado = f.segue(PN[0], .16), f.segue(YN[1], .22)
    # o corpo segue: peso à frente quando a cabeça desce, ao lado contrário quando ela vira; e muda de pata por conta própria
    px, py = f.trilha(0, [(a, d, x) for a, d, x, y in peso]), f.trilha(0, [(a + .1, d, y) for a, d, x, y in peso])
    r_ = 1 / folego[0]; k = max(1, round(T * r_)); fase = t * k / T; fase = fase + .035 * np.sin(2 * np.pi * t / T); x_ = fase % 1; ar = np.where(x_ < .40, .5 - .5 * np.cos(np.pi * x_ / .40), .5 + .5 * np.cos(np.pi * np.clip((x_ - .40) / .48, 0, 1))) * folego[1]; ar -= ar[0]
    cx = px - .00055 * lado + f.solta(.0022, semente + 70, (9.1, 5.7, 3.7)); cy = py - .00075 * desce + f.solta(.0018, semente + 71, (8.1, 4.9)); cz = -.00030 * desce - .10 * np.abs(px) + .0016 * ar
    arfa = .035 * desce - .10 * ar; rola = 34 * px; torce = rola * .8; lateral = .07 * lado - 20 * px; curva = -.05 * desce + .35 * ar; guina = -.018 * lado; boca, mast, bei = Z(), Z(), Z()
    for a, b in mastiga:                                                  # rói de lado: cada volta tem outro tamanho e o maxilar troca de lado
        rg = np.random.default_rng(int(a * 100) + 3); u = a; ld = 1
        while u < b - .3:
            d = rg.uniform(.66, .88); am = rg.uniform(.75, 1.15) * min(1, (u - a) / .8 + .5, (b - u) / 1.0 + .3); x = np.clip((t - u) / d, 0, 1); boca += 5.2 * am * np.sin(np.pi * x) ** 2; mast += 4.4 * am * ld * np.sin(2 * np.pi * x) * np.sin(np.pi * x); bei += 2.0 * am * np.sin(np.pi * x) ** 2; u += d + (rg.uniform(.25, .6) if rg.random() < .14 else 0)
            if rg.random() < .12: ld = -ld
    for a, fo, ld in mordidas:                                            # abre, junta com o beiço, puxa com a nuca e o pescoço vem atrás
        boca += fo * 7 * f.pulso(a, .16, .05, .16); bei += fo * 9 * f.pulso(a - .05, .15, .08, .14); 
        for b, k_ in ((4, 5.5), (3, 2.6), (2, 1.5), (1, .8)): pu = f.pulso(a + .30 + (4 - b) * .05, .17, .03, .42); pe[b] -= fo * k_ * pu; vi[b] += fo * ld * k_ * .6 * pu
        gi[4] += fo * ld * 6 * f.pulso(a + .28, .2, .03, .4); cy += fo * .004 * f.pulso(a + .4, .22, 0, .5)
    P = dict(orE=[], orD=[])
    for l, ev, o0 in (('orE', orE, orelhas[0]), ('orD', orD, orelhas[1])):
        for j in range(3): P[l].append(f.trilha(o0[j], [(a, d, v[j], .10) for a, d, *v in ev]) + f.solta((.6, 1.6, .5)[j], semente + 90 + j + (5 if l == 'orD' else 0), (6.1, 3.3)))
    pis = np.full(f.n + 1, float(olhosf)); pd = pis.copy()
    for a, fe in pisca: k_ = f.pulso(a, .10, fe, .20); pis = np.maximum(pis, k_); pd = np.maximum(pd, f.pulso(a + .02, .10, fe, .19))
    # rabo: a raiz chicoteia, o resto vem atrás pelo peso
    base, tras = f.solta(1.3, semente + 40, (6.7, 3.9)) + 40 * px, np.full(f.n + 1, float(rabo0)) + .5 * ar
    for a, fo, ld in abana: base += ld * fo * (23 * f.sobe(a, .26) - 44 * f.sobe(a + .30, .34) + 21 * f.sobe(a + .74, .62)); tras += fo * 13 * f.pulso(a - .12, .3, .35, .8)
    ang, agr = [], []; x, y = base, tras
    for i in range(NR): x = f.segue(x * (.99 if i else 1), .035 + .013 * i, .55); y = f.segue(y * .98, .045 + .015 * i, .6); ang.append(x * 1.12 ** i if i < 4 else x * 1.12 ** 4); agr.append(y)
    rl = [ang[0] * .8] + [ang[i] - ang[i - 1] * (1 if i > 1 else .8) for i in range(1, NR)]; rt = [agr[0]] + [agr[i] - agr[i - 1] for i in range(1, NR)]
    C = {}
    for q, ev in (casco or {}).items(): C[q] = [f.trilha(0, [(a, d, v[j]) for a, d, *v in ev]) for j in range(4)]
    Q = dict(corpo=[cx, cy, cz], arfa=arfa, rola=rola, guina=guina, torce=torce, curva=curva, lateral=lateral, pesc=pe, vira=vi, gira=gi, boca=boca, mastiga=mast, beico=bei, orE=P['orE'], orD=P['orD'], rabo=[rl, rt], casco=C, esc={}, ar=ar, pisE=pis, pisD=pd)
    if extra: extra(f, Q)
    def le_(x, i): return {k: le_(v, i) for k, v in x.items()} if isinstance(x, dict) else [le_(v, i) for v in x] if isinstance(x, list) else float(x[i])
    return (lambda k: le_(Q, int(round(k * f.n)))), f.n, fps

# ------------------------------------------------------------------ os gestos (segundos). Pescoço: + desce, + nariz para dentro, + vira para a esquerda dele
NEU = (0, 0, 0, 0); FENO = (47, -7, 0, 0)                               # focinho no feno da manjedoura
L30, L20 = 30, 20
CALMO = dict(parado=(0., 8.8, 17.2), comer=(0., 16.4))
def tirito(a, dur, amp):
    """Pele que treme para espantar mosca: a espádua, sem mover o casco."""
    def ex(f, Q):
        e = f.pulso(a, .12, dur, .3) * np.sin(2 * np.pi * 7.5 * f.t); Q['esc'] = {'FE': amp * e, 'FD': amp * .4 * e}; Q['torce'] = Q['torce'] + .25 * amp * e
    return ex
def sacode_(f, Q):
    """O tranco nasce na cabeça e desce: pescoço, espáduas, garupa, cada um mais tarde e menor."""
    t = f.t; env = lambda d: f.pulso(.95 + d, .35, .75, .95); fase = lambda d: 2 * np.pi * (4.3 * (t - .95 - d) - .22 * np.clip(t - .95 - d, 0, 3) ** 2)
    for b, (am, d) in enumerate(((3.0, .20), (4.5, .15), (6.5, .10), (8.5, .05), (17., 0.))): Q['gira'][b] = Q['gira'][b] + am * env(d) * np.sin(fase(d)); Q['vira'][b] = Q['vira'][b] + am * .32 * env(d) * np.sin(fase(d) - .9)
    Q['torce'] = Q['torce'] + 1.8 * env(.30) * np.sin(fase(.30)); Q['rola'] = Q['rola'] + .9 * env(.42) * np.sin(fase(.42)); Q['corpo'][0] = Q['corpo'][0] + .006 * env(.34) * np.sin(fase(.34))
    for l, s_ in (('orE', 1), ('orD', -1)): Q[l][0] = Q[l][0] + s_ * 20 * f.segue(env(0) * np.sin(fase(.07)), .03, .5); Q[l][1] = Q[l][1] + 14 * env(0)
    Q['beico'] = Q['beico'] + 6 * env(.05) * np.sin(fase(.12)); Q['pisE'] = np.maximum(Q['pisE'], env(0)); Q['pisD'] = np.maximum(Q['pisD'], env(0))
def bufa(a, fo=1.):
    """Sopro pelas narinas: enche, solta, o beiço treme."""
    def ex(f, Q): e = f.pulso(a, .08, .35, .35); Q['beico'] = Q['beico'] + fo * e * (4 + 3.5 * np.sin(2 * np.pi * 9 * f.t)); Q['ar'] = Q['ar'] + fo * (1.1 * f.pulso(a - .75, .6, .1, .5)); Q['pesc'][4] = Q['pesc'][4] - 3 * fo * f.pulso(a - .4, .4, .05, .45) + 4 * fo * f.pulso(a + .05, .15, .1, .6)
    return ex
def ambos(*fs):
    def ex(f, Q):
        for x in fs: x(f, Q)
    return ex
def cava_(f, Q):
    """Três batidas desiguais: a mão avança dobrada, a pinça bate e vem arrastando para trás."""
    y, z, fl = [np.zeros(f.n + 1) for _ in range(3)]; t = f.t
    for a, am, d in ((1.15, 1., 1.02), (2.12, .85, .95), (3.75, 1.1, 1.10)):
        x = (t - a) / d; m = (x > 0) & (x < 1); u = np.clip(x, 0, 1); s1 = u / .46; s2 = (u - .46) / .54; vai = u < .46; sm = lambda q: q * q * (3 - 2 * q)
        yy = np.where(vai, -.24 * am * sm(np.clip(s1, 0, 1)), -.24 * am * (1 - sm(np.clip(s2 / .86, 0, 1)))); zz = np.where(vai, .19 * am * np.sin(np.pi * np.clip(s1, 0, 1) ** .8), 0); ff = np.where(vai, 62 * am * np.sin(np.pi * np.clip(s1 * .93, 0, 1)), 14 * am * np.sin(np.pi * np.clip(s2, 0, 1)))
        y += m * yy; z += m * zz; fl += m * ff; Q['corpo'][1] = Q['corpo'][1] + .010 * am * f.pulso(a + d * .40, .12, .1, .4); Q['pesc'][3] = Q['pesc'][3] + 3.2 * am * f.pulso(a + d * .42, .14, .02, .4); Q['pesc'][4] = Q['pesc'][4] + 3 * am * f.pulso(a + d * .46, .14, .02, .4)
    Q['casco'] = {'FD': [y, z, fl, np.zeros(f.n + 1)]}
def pancada(f, Q):
    """O pé que bate no chão chega ao corpo."""
    e = f.pulso(1.62, .05, .02, .35); Q['corpo'][2] = Q['corpo'][2] - .007 * e; Q['pesc'][2] = Q['pesc'][2] + 1.8 * e; Q['pesc'][4] = Q['pesc'][4] - 2.4 * f.pulso(1.68, .08, .02, .4)
def descansa(l, T, a, b):
    """O casco de trás na ponta: a anca daquele lado cai, o peso vai para a outra."""
    s_ = 1 if l == 'TE' else -1; ps = [(a - .9, 1.5, -s_ * .034, .012), (b - .2, 1.3, 0, 0)]
    cs = {l: [(a, .38, -.035, .075, 24, 0), (a + .34, .42, -.085, 0, 33, -s_ * .015), (b + .30, .30, -.040, .070, 20, 0), (b + .58, .34, 0, 0, 0, 0)]}; return ps, cs, s_
def anca(s_, a, b, m=1.):
    def ex(f, Q): e = m * f.pulso(a + .25, 1.1, b - a - 1.0, .9); Q['rola'] = Q['rola'] + s_ * 2.6 * e; Q['torce'] = Q['torce'] + s_ * 2.4 * e; Q['lateral'] = Q['lateral'] + s_ * 1.6 * e; Q['corpo'][2] = Q['corpo'][2] - .010 * e
    return ex
B, C_, J_ = 'base', 'cabeca', 'junto'
def parado():
    return monta(26., L20, True, [(1.3, 1.1, -3, 2, 15, 2, C_), (4.6, 1.0, -1, 0, 19, -3, C_), (6.5, 1.7, *NEU, B), (9.8, 2.2, 13, 4, -4, 0, B), (13.4, 1.3, 9, 0, -10, 3, C_), (15.0, 1.6, *NEU, C_), (18.3, .8, -5, -4, -21, -2, C_), (21.6, .9, -2, 1, -14, 0, C_), (23.3, 1.6, *NEU, B)],
                 peso=[(2.6, 1.9, .020, .004), (9.5, 2.1, -.024, -.006), (15.2, 1.6, .006, 0), (19.8, 2.0, .018, .008), (23.4, 1.7, 0, 0)],
                 abana=[(3.4, .55, 1), (11.7, 1.0, -1), (12.75, .6, 1), (21.0, .7, 1)], orE=[(1.0, .22, 0, -8, -4), (3.7, .12, 14, 48, 4), (3.95, .22, 2, 0, -3), (7.0, .5, 9, 30, 4), (13.2, .3, 3, 2, -2), (16.0, .6, 8, 26, 3), (18.1, .18, 0, -10, -6), (22.6, .5, 4, 6, 0)],
                 orD=[(1.9, .3, 8, 34, 2), (6.0, .3, 1, -4, -2), (10.6, .7, 10, 38, 5), (12.2, .12, 16, 10, 0), (12.4, .2, 9, 34, 4), (18.0, .18, 0, -10, -6), (20.3, .3, 8, 30, 2), (23.9, .5, 4, 6, 0)],
                 pisca=[(1.35, .03), (5.0, .03), (7.4, .05), (7.95, .02), (12.0, .04), (14.7, .03), (18.45, .02), (22.9, .05)], mastiga=[(10.6, 12.9)], semente=3, extra=ambos(tirito(11.4, .5, 1.3), bufa(24.2, .5)))
def comer():
    F = lambda p, n, v, r: (FENO[0] + p, FENO[1] + n, v, r)
    return monta(33., L20, True, [(1.1, 1.0, *F(1, 2, -7, 3), J_), (4.6, 1.3, *F(-2, -2, 6, -4), B), (8.8, 1.35, 23, 2, 10, 0, C_), (11.2, .8, 21, -2, 14, 2, C_), (13.6, 1.4, *F(0, 0, 0, 0), B), (17.6, 1.1, *F(1, 1, 9, -3), J_), (20.8, 1.2, *F(0, -2, -4, 4), J_), (24.0, 1.25, 7, 0, -12, 0, C_), (25.5, .7, 4, -3, -22, -2, C_), (28.3, .9, 8, 2, -10, 0, C_), (29.9, 1.6, *F(0, 0, 0, 0), B)], ini=FENO,
                 peso=[(4.4, 1.8, -.018, 0), (9.0, 1.5, -.006, .006), (13.8, 1.6, .020, -.004), (24.2, 1.6, .008, .008), (29.6, 1.7, 0, 0)],
                 abana=[(6.2, .8, 1), (19.4, 1., -1), (20.35, .7, 1), (27.0, .5, -1)], mordidas=[(.55, .7, 1), (2.3, 1., -1), (3.15, .6, 1), (6.2, 1., 1), (7.0, .8, -1), (7.75, 1.1, 1), (15.4, .6, -1), (17.0, .9, 1), (19.1, 1.1, -1), (19.85, .6, -1), (22.3, 1., 1), (23.05, .9, -1), (32.0, .7, 1)],
                 mastiga=[(3.7, 6.0), (9.0, 13.9), (20.4, 22.1), (24.0, 30.2)], orE=[(2.6, .5, 10, 34, 3), (6.0, .12, 15, 52, 4), (6.25, .2, 8, 30, 2), (9.0, .3, 2, 0, -3), (13.9, .6, 9, 30, 3), (23.9, .25, 1, -6, -5), (27.2, .3, 7, 28, 2), (31.0, .5, 8, 22, 2)],
                 orD=[(4.9, .4, 3, 4, 0), (8.9, .5, 9, 34, 4), (14.2, .5, 6, 16, 0), (19.2, .12, 16, 50, 5), (19.45, .25, 6, 20, 2), (24.1, .22, 0, -8, -5), (28.6, .5, 8, 22, 2)], orelhas=((8, 22, 2), (8, 22, 2)),
                 pisca=[(1.0, .04), (4.4, .05), (8.9, .03), (12.3, .03), (16.0, .06), (18.3, .03), (21.6, .04), (24.2, .03), (26.6, .03), (30.0, .05)], semente=5, extra=tirito(19.2, .5, 1.2))
def baixar(): return monta(2.6, L30, False, [(.15, 1.75, *FENO, B)], peso=(), orE=[(.5, .6, 8, 22, 2)], orD=[(.3, .6, 8, 22, 2)], pisca=[(.55, .05)], mordidas=(), semente=11)
def erguer(): return monta(2.5, L30, False, [(.1, 1.5, *NEU, C_)], ini=FENO, orE=[(.05, .3, 4, 6, 0)], orD=[(.2, .4, 4, 6, 0)], orelhas=((8, 22, 2), (8, 22, 2)), pisca=[(.35, .04)], mastiga=[(.1, 2.4)], semente=12)
def olhar():
    return monta(8.4, L30, False, [(.25, .55, -11, -7, 26, 0, C_), (2.7, .4, -12, -4, 33, -4, C_), (4.7, .75, -7, -2, -13, 2, C_), (6.3, 1.5, *NEU, B)], peso=[(.5, .8, -.010, .012), (4.8, 1.0, .012, .004), (6.5, 1.4, 0, 0)],
                 orE=[(.10, .14, -2, -14, -8), (3.6, .12, 8, 30, 0), (3.8, .16, -2, -14, -8), (6.4, .6, 4, 6, 0)], orD=[(.12, .14, -2, -14, -8), (4.7, .3, 5, 20, 0), (5.5, .2, 0, -8, -4), (6.7, .6, 4, 6, 0)], pisca=[(2.72, .02), (4.72, .03), (6.6, .06)], abana=[(5.2, .45, 1)], folego=(4.2, .5), semente=13, extra=bufa(6.55, 1.))
def descansar():
    ps, cs, s_ = descansa('TE', 19, 1.3, 16.4); return monta(19., L20, False, [(1.2, 2.2, 11, 5, 3, 0, B), (6.6, 1.6, 14, 6, 9, 2, B), (10.9, 1.4, 9, 2, -5, 0, C_), (15.6, 1.8, *NEU, C_)], peso=ps[:1] + [(8.7, 1.8, -.026, .006)] + ps[1:], casco=cs, abana=[(5.0, .7, -1), (13.1, .9, 1)],
        orE=[(2.2, .8, 13, 46, 6), (10.7, .2, 3, 4, -2), (12.4, .8, 11, 40, 5), (15.7, .4, 4, 6, 0)], orD=[(3.1, .9, 12, 40, 6), (8.0, .12, 17, 10, 0), (8.25, .3, 12, 42, 5), (15.9, .5, 4, 6, 0)], pisca=[(3.0, .12), (5.6, .25), (7.5, .5), (9.7, .15), (12.2, .3), (15.7, .04)], folego=(5.6, .95), semente=14, extra=ambos(anca(s_, 1.3, 16.4), bufa(12.9, .5)))
def aliviar():
    ps, cs, s_ = descansa('TD', 14, 1.2, 11.4); return monta(14., L20, False, [(.9, 1.6, 5, 3, -8, 0, B), (4.8, .9, 1, -2, -18, -3, C_), (8.0, 1.8, 9, 4, -4, 1, B), (11.2, 1.6, *NEU, C_)], peso=ps, casco=cs, abana=[(3.6, .9, 1), (4.5, .5, -1), (9.6, .6, 1)],
        orE=[(1.6, .8, 11, 42, 5), (4.7, .2, 2, 0, -3), (8.4, .7, 10, 36, 4), (11.5, .5, 4, 6, 0)], orD=[(1.2, .7, 9, 34, 3), (4.6, .2, 1, -4, -4), (7.1, .12, 15, 46, 2), (7.3, .3, 7, 24, 2), (11.7, .5, 4, 6, 0)], pisca=[(1.8, .06), (4.85, .03), (7.9, .1), (9.2, .3), (11.4, .04)], semente=15, extra=anca(s_, 1.2, 11.4))
def espantar():
    """Mosca na barriga: vira o pescoço para ela, treme a pele, bate o pé e chicoteia o rabo."""
    return monta(5.4, L30, False, [(.35, .6, 12, 8, 30, 5, C_), (2.5, .8, 5, 2, 12, 0, C_), (3.7, 1.3, *NEU, B)], peso=[(.55, .55, -.026, .006), (2.0, 1.0, .004, 0), (3.6, 1.0, 0, 0)], casco=dict(TE=[(1.00, .34, -.11, .17, 34, -.01), (1.38, .26, 0, 0, 0, 0)]),
                 abana=[(.55, 1.0, 1), (1.55, 1.15, 1), (2.65, .6, -1)], orE=[(.25, .15, 14, 58, 8), (3.2, .6, 4, 6, 0)], orD=[(.30, .18, 10, 44, 6), (2.6, .5, 4, 6, 0)], pisca=[(.4, .03), (1.6, .06), (3.9, .04)], semente=16, extra=ambos(tirito(.1, .9, 2.0), pancada))
def sacudir(): return monta(4.8, L30, False, [(.1, .85, 15, 4, 0, 0, B), (2.7, 1.5, *NEU, C_)], peso=[(.1, .7, 0, -.012), (2.8, 1.3, 0, 0)], abana=[(1.7, .5, 1)], pisca=[(3.9, .04)], semente=17, extra=ambos(sacode_, bufa(3.55, .8)))
def escarvar(): return monta(6.4, L30, False, [(.35, .8, 17, 8, -5, 2, B), (3.0, .6, 12, 3, -2, 0, C_), (3.7, .5, 18, 8, -5, 2, B), (4.9, 1.3, *NEU, C_)], peso=[(.35, .75, .030, .014), (4.85, 1.1, 0, 0)], abana=[(2.9, .6, -1)], orE=[(.5, .3, 0, -8, -4), (3.0, .3, 9, 30, 2), (3.7, .3, 0, -8, -4), (5.0, .5, 4, 6, 0)], orD=[(.6, .3, 0, -8, -4), (4.9, .5, 4, 6, 0)], pisca=[(.9, .04), (3.1, .03), (5.2, .05)], semente=18, extra=ambos(cava_, bufa(5.0, .6)))
SONO = (27, 13, 5, 2); CASCO_SONO = (-.085, 0, 33, -.015); PESO_SONO = (-.034, .012)
def com_sono(q):
    """O que fica na pose do sono do começo ao fim do laço: o casco na ponta e a anca caída."""
    def ex(f, Q): e = q(f); Q['casco'] = {'TE': [v * e for v in CASCO_SONO]} if 'TE' not in Q['casco'] else Q['casco']; Q['rola'] = Q['rola'] + (2.6 + 34 * PESO_SONO[0]) * e; Q['torce'] = Q['torce'] + (2.4 + 34 * .8 * PESO_SONO[0]) * e; Q['lateral'] = Q['lateral'] + (1.6 - 20 * PESO_SONO[0]) * e; Q['corpo'][0] = Q['corpo'][0] + PESO_SONO[0] * e; Q['corpo'][1] = Q['corpo'][1] + PESO_SONO[1] * e; Q['corpo'][2] = Q['corpo'][2] - .0134 * e
    return ex
OR_S = ((13, 44, 6), (12, 38, 6))
def dormir(): return monta(22., L20, True, [(4.2, 3.6, 33, 16, 6, 3, B), (8.6, .5, 24, 9, 4, 1, C_), (10.0, 2.6, 28, 14, 3, 0, B), (17.0, 2.8, *SONO, B)], ini=SONO, orE=[(8.5, .2, 6, 14, 0), (10.4, 1.2, *OR_S[0])], orD=[(13.0, .14, 18, 14, 0), (13.3, .5, *OR_S[1])], orelhas=OR_S, olhosf=1., abana=[(14.0, .4, 1)], folego=(7.3, 1.25), semente=19, extra=com_sono(lambda f: np.ones(f.n + 1)))
def adormecer():
    cs = dict(TE=[(1.0, .38, -.035, .075, 24, 0), (1.34, .42, *CASCO_SONO)]); e = lambda f: f.sobe(.3, 1.7)
    def fecha(f, Q): k = np.maximum(1. * f.sobe(4.3, 1.2), .55 * f.pulso(2.6, .5, .4, .5)); Q['pisE'] = np.maximum(Q['pisE'], k); Q['pisD'] = np.maximum(Q['pisD'], k)
    return monta(6., L20, False, [(1.0, 2.0, 15, 6, 3, 0, B), (3.2, 2.0, *SONO, B)], casco=cs, orE=[(1.8, 1.0, *OR_S[0])], orD=[(2.6, 1.1, *OR_S[1])], semente=20, extra=ambos(com_sono(e), fecha))
def acordar():
    f_ = lambda f: 1 - f.sobe(1.6, 1.4)
    def casco_(f, Q): Q['casco'] = {'TE': [f.trilha(CASCO_SONO[j], [(1.9, .30, (-.040, .070, 20, 0)[j]), (2.18, .34, 0)]) for j in range(4)]}
    def abre(f, Q): k = 1. * (1 - f.sobe(.5, .5)); Q['pisE'] = np.maximum(Q['pisE'], k); Q['pisD'] = np.maximum(Q['pisD'], k)
    return monta(5., L30, False, [(.5, 1.1, 12, 3, 8, 0, C_), (2.4, 1.6, *NEU, C_)], ini=SONO, orelhas=OR_S, orE=[(.2, .25, 2, -6, -4), (2.8, .5, 4, 6, 0)], orD=[(.7, .3, 4, 6, 0)], pisca=[(1.4, .08), (2.4, .04)], semente=21, extra=ambos(casco_, com_sono(f_), abre, bufa(3.0, .7)))
def andar():
    """Quatro tempos: traseira esquerda, dianteira esquerda, traseira direita, dianteira direita. A cabeça desce quando cada mão carrega."""
    n = 36; passo, dur, alt = 1.38, .63, .085
    def ex(k):
        t = k % 1.; Cc = {}
        for q, f in dict(TE=0., FE=.25, TD=.5, FD=.75).items():
            x = (t - f) % 1; L = passo * dur
            if x < dur: y = -L / 2 + L * x / dur; z = 0; fl = 26 * suv(dur - .13, dur, x) ** 1.5
            else: u = (x - dur) / (1 - dur); y = L / 2 - L * (u - math.sin(2 * math.pi * u) * .09); z = alt * math.sin(math.pi * u ** .8) ** 1.2; fl = 26 * (1 - u) ** 2 + (48 if q[0] == 'F' else 36) * math.sin(math.pi * min(1, u * 1.12)) ** 1.3 * (u < .893) - 7 * suv(.8, .97, u)
            if x < .10: fl += -7 * (1 - suv(0, .10, x))
            m = MEIA[q]; Cc[q] = (y + m[1] + (.03 if q[0] == 'T' else -.02), z, fl, 0.)
        no = S(2 * t, .02); a = lambda d: 2.3 * S(2 * t, .02 - d); w = lambda d: S(t, .18 - d)
        return dict(corpo=(.016 * S(t, .12), .006 * S(2 * t, .3), -.014 + .010 * S(2 * t, .15)), arfa=.7 * S(2 * t, .38), rola=2.2 * S(t, .12), guina=1.4 * S(t, .3), torce=2.8 * S(t, .06), curva=.8 * S(2 * t, .6), lateral=2.6 * S(t, .55), pesc=[3 + a(0) * .9, 2 + a(.03) * .7, 1 + a(.06) * .5, a(.09) * .3, 1 - a(.12) * .9], vira=[-.5 * w(.03 * b) for b in range(5)], gira=[.4 * w(.04 * b) for b in range(5)], boca=0., mastiga=0., beico=0.,
                    orE=(4 + 2 * a(.2), 8 + 5 * S(t, .1), 1.4 * a(.2)), orD=(4 + 2 * a(.24), 8 + 5 * S(t, .55), 1.4 * a(.24)), rabo=[[3.2 * S(t, .2 - .07 * i) for i in range(NR)], [4] + [1.2 * S(2 * t, -.08 * i) for i in range(1, NR)]], casco=Cc, esc={}, ar=.4 * S(t), pisE=0., pisD=0.)
    return ex, n, 30
FAZ = dict(parado=parado, comer=comer, sacudir=sacudir, escarvar=escarvar, dormir=dormir, andar=andar, baixar=baixar, erguer=erguer, olhar=olhar, descansar=descansar, aliviar=aliviar, espantar=espantar, adormecer=adormecer, acordar=acordar)
_q = A[A.index('--prova') + 1].split(',') if '--prova' in A else list(FAZ); CLIPES = {c: FAZ[c]() for c in FAZ if c in _q}
LACOS = ('parado', 'comer', 'dormir', 'andar')
