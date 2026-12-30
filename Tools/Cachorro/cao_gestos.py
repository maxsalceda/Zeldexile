"""Movimentos do Sereno. Não roda sozinho: cao_rig.py lê este arquivo com o esqueleto pronto.

Uma POSE é um dicionário de números (o que falta vale zero, que é ele de pé, quieto). Um gesto passa de uma pose a outra (`passa`) e soma o que é dele.
Graus e metros, contados da pose neutra; frente em -Y:
  x y z        o corpo anda          arfa (nariz para baixo +)  rola  guina      em volta das ancas
  curva lateral torce                a coluna, repartida em três
  p0..p3 v0..v3 g0..g3               pescoço (3 ossos) e cabeça: desce, vira para a esquerda dele, tomba
  boca         0 fechada, 13 como no modelo, 30 bem aberta        ling  língua para fora (0 a 1)
  oE0 oE1 oE2  orelha: abre, para a frente, para trás/baixo       sE sD  sobrancelha sobe (mm)       pE pD  pálpebra (0 a 1)
  rl rt rc     rabo: lado, sobe, enrola                           ar     costelas
  <pata>y z f x  o pé anda, sobe, flexiona (ponta +), abre        <pata>k h  pulso ou jarrete vai (k) à altura h      <pata>a  joelho abre       <pata>c  o pé segue o corpo, não o chão      <pata>s  o pé fica no chão debaixo do corpo torcido
Patas: FE FD TE TD (frente, trás; esquerda, direita)."""
B0 = {b.name: np.array(b.matrix_local) for b in ro.data.bones}; FECHA = 13.
def trecho(arq, ini, fim): t = open(R + '/Tools/Curral/' + arq, encoding='utf-8').read(); i = t.index(ini); return t[i:t.index(fim, i)]
exec(trecho('cur_bicho.py', 'def T4(', 'D = {n: np.eye(4)')); ap = lambda M, p: M[:3, :3] @ np.array(p, float) + M[:3, 3]
exec(trecho('cur_bicho.py', 'def quadro(', 'MEIA =')); exec(trecho('cur_cavalo.py', 'class Fita', 'ATRASO ='))      # a mesma régua de tempo do cavalo
def gira_em(u, a): u = u / np.linalg.norm(u); K = np.array([[0, -u[2], u[1]], [u[2], 0, -u[0]], [-u[1], u[0], 0]]); return np.eye(3) + math.sin(a) * K + (1 - math.cos(a)) * K @ K
ang = lambda a, b, c: math.acos(np.clip((a * a + b * b - c * c) / (2 * a * b), -1, 1))
def perna(H, F, p, frente, k, alvo, n, abre):
    """Do pé para cima: o pulso (ou jarrete) pelo encurtamento da perna, ou onde se mandou; depois o cotovelo (ou joelho)."""
    L1, L2, L3 = p['L']; e = F - H; sF = np.linalg.norm(e); e = e / sF; r1, s0 = p['r1'], p['s0']; d1 = r1 - .96 * (s0 - sF) if frente else r1 * (1 - .62 * (1 - sF / s0));      # a frente dobra no cotovelo: o pulso mal cede
    d1 = min(max(d1, abs(L1 - L2) * 1.02, sF - L3 * .9995, L3 - sF), (L1 + L2) * .9992, sF + L3 * .9995); s_ = min(sF, d1 + L3 * .9995)
    n = n - (n @ e) * e; n /= np.linalg.norm(n); f = np.cross(n, e); g3 = ang(d1, s_, L3) * p['s3']; J3 = H + d1 * (math.cos(g3) * e + math.sin(g3) * f)
    if k > 0: J3 = J3 * (1 - k) + alvo * k; J3 = F + (J3 - F) * L3 / np.linalg.norm(J3 - F)
    v = J3 - H; d = np.linalg.norm(v); u = v / d; d = min(max(d, abs(L1 - L2) * 1.02), (L1 + L2) * .9992); n = gira_em(u, abre) @ n; n = n - (n @ u) * u; n /= np.linalg.norm(n); w = np.cross(n, u); g2 = ang(L1, d, L2) * p['s2']
    J2 = H + L1 * (math.cos(g2) * u + math.sin(g2) * w); J3 = H + d * u; return H, J2, J3, J3 + (F - J3) * L3 / max(1e-6, np.linalg.norm(F - J3)), n
for q, p in PERNA.items():
    D3 = lambda a, b: np.linalg.norm(p[a] - p[b]); p['L'] = (D3('H', 'J2'), D3('J2', 'J3'), D3('J3', 'F')); p['r1'], p['s0'] = D3('J3', 'H'), D3('F', 'H'); e = p['F'] - p['H']; u = p['J3'] - p['H']
    p['s3'] = 1. if q[0] == 'T' else -1.; p['s2'] = float(np.sign(np.cross((1., 0, 0), u) @ (p['J2'] - p['H']))); p['rep'] = perna(p['H'], p['F'], p, q[0] == 'F', 0, None, np.array((1., 0, 0)), 0.)
    print('[cao] perna', q, 'ossos', np.round(p['L'], 3), 'desvio do repouso', [round(float(np.linalg.norm(p['rep'][i] - p[j])), 3) for i, j in ((1, 'J2'), (2, 'J3'))])
QUADRIL = np.array((0, .265, .615)); RT, RL = (.50, .30, .20, 0, 0, 0, 0), (.35, .30, .20, .15, 0, 0, 0)
def pose(P):
    v = lambda n: P.get(n, 0.); D = {'raiz': np.eye(4)}; D['bacia'] = T4(Rz(g(v('guina'))) @ Ry(g(v('rola'))) @ Rx(g(v('arfa'))), QUADRIL, QUADRIL + (v('x'), v('y'), v('z'))); ant = 'bacia'; cab = lambda n: np.array(TRONCO[n][0], float)
    for n in ('lombo', 'costas', 'peito'): D[n] = D[ant] @ T4(Rz(g(v('lateral') / 3)) @ Ry(g(v('torce') / 3)) @ Rx(g(v('curva') / 3)), cab(n), cab(n)); ant = n
    for i, n in enumerate((*PESC, 'cabeca')): ex = np.array(TRONCO[n][1], float) - cab(n); D[n] = D[ant] @ T4(Rz(g(v(f'v{i}'))) @ Rx(g(v(f'p{i}'))) @ gira_em(ex, g(v(f'g{i}'))), cab(n), cab(n)); ant = n
    C = D['cabeca']; b = v('boca'); D['mandibula'] = C @ T4(Rx(g(b - FECHA)), cab('mandibula'), cab('mandibula')); k = v('ling'); ant = 'mandibula'
    for i in range(3):                                                         # guardada, a língua encolhe para dentro; para fora, avança e a ponta cai
        a = np.array(LING[i]); sai = (.016 - .030 * (1 - k)) if i == 0 else -.010 + .016 * k; dobra = (-3, 2 + 10 * k, 4 + 30 * k)[i] - (0 if b > 4 else 2 * i); D[f'lingua{i + 1}'] = D[ant] @ T4(Rx(g(dobra)), a, a + (0, -sai, .001 * i)); ant = f'lingua{i + 1}'
    for l, sx in (('E', 1), ('D', -1)):
        a, b_, c = (v(f'o{l}{j}') for j in range(3)); q = 'orelha' + l; M = lambda k_: Ry(g(-a * k_) * sx) @ Rz(g(b_ * k_) * sx) @ Rx(g(c * k_)); D[q] = C @ T4(M(1.), cab(q), cab(q)); D[q + '2'] = D[q] @ T4(M(.45), cab(q + '2'), cab(q + '2'))
        q = 'sobr' + l; D[q] = C @ T4(np.eye(3), cab(q), cab(q) + (0, 0, v('s' + l) * .001)); q = 'beico' + l; D[q] = C @ T4(Rx(g(v('beico'))), cab(q), cab(q) + (0, 0, -.0006 * max(0., FECHA - b)))
        q = 'palpebra' + l; D[q] = C @ T4(np.eye(3) * max(.02, v('p' + l)), cab(q), cab(q))
    ar = v('ar'); D['ventre'] = D['costas'] @ T4(np.diag((1 + .035 * ar, 1., 1 + .028 * ar)), cab('ventre'), cab('ventre')); D['presa'] = C; ant = 'bacia'
    for i in range(NR): a = np.array(RABO[i]); D[f'rabo{i + 1}'] = D[ant] @ T4(Rz(g(v('rl') * RL[i] + v(f'rl{i}'))) @ Rx(g(v('rt') * RT[i] + v('rc') + v(f'rt{i}'))), a, a); ant = f'rabo{i + 1}'
    solto = 0.
    for q, p in PERNA.items():
        fr = q[0] == 'F'; dy, dz, fl, dx, k, h, ab, c = (v(q + j) for j in 'yzfxkhac'); sx = 1 if q[1] == 'E' else -1; base = 'peito' if fr else 'bacia'; pai = base; dx *= sx
        if fr: a = p['esc']; pai = 'escapula' + q; D[pai] = D['peito'] @ T4(Rx(g(np.clip((dy - v('y')) * 42 * (1 - k) + v(q + 'e'), -20, 20))), a, a + (0, 0, .10 * dz * (1 - c) * .3))
        H = ap(D[pai], p['H']); z = max(dz, (p['pinca'] if fl > 0 else p['talao']) * abs(math.sin(g(fl))) * .9) if c < .5 else dz; Cc = p['C'] + (dx, dy, z); pq = Rx(g(fl)); n = np.array((1., 0, 0)); sg = v(q + 's')
        if sg > 0: M = D[base]; a = math.atan2(M[1, 0], M[0, 0]) * sg; b_ = ap(M, p['C']) - p['C']; Cc = Cc + (b_[0] * sg, b_[1] * sg, 0); Rq = Rz(a); pq = Rq @ pq; n = Rq @ n
        if c > 0: M = D[base]; Q0 = Quaternion().slerp(Matrix(M[:3, :3].tolist()).to_quaternion(), c); Rc = np.array(Q0.to_matrix()); Cc = Cc * (1 - c) + ap(M, p['C'] + (dx, dy, dz)) * c; pq = Rc @ pq; n = Rc @ n
        F = Cc + pq @ (p['F'] - p['C']); alvo = F + (0, math.sqrt(max(1e-6, p['L'][2] ** 2 - (h - F[2]) ** 2)) * (1 if k else 0), h - F[2]) if k > 0 else None; hh = perna(H, F, p, fr, k, alvo, n, g(ab) * sx); r = p['rep']
        for i in range(3): D[SEG[q][i]] = T4(quadro(hh[i], hh[i + 1], hh[4]) @ quadro(r[i], r[i + 1], r[4]).T, r[i], hh[i])
        D[SEG[q][3]] = T4(pq, r[3], hh[3]); solto = max(solto, float(np.linalg.norm(hh[3] - F)))
    P['_solto'] = solto; return D
ESCALA = ('ventre', 'palpebraE', 'palpebraD'); _antes = {}
def poe_quadro(P, f):
    if f == 0: _antes.clear()
    D = pose(P)
    for n, pai in ORD:
        b = ro.pose.bones[n]; Dp = D[pai] if pai else np.eye(4); M = Matrix((np.linalg.inv(B0[n]) @ np.linalg.inv(Dp) @ D[n] @ B0[n]).tolist()); lo, ro_, sc = M.decompose()
        if n in _antes: ro_.make_compatible(_antes[n])
        _antes[n] = ro_.copy(); b.location, b.rotation_quaternion, b.scale = lo, ro_, sc; b.keyframe_insert('rotation_quaternion', frame=f); b.keyframe_insert('location', frame=f)
        if n in ESCALA: b.keyframe_insert('scale', frame=f)
# ------------------------------------------------------------------ as poses
def nuca(p=0, nariz=0, vira=0, tomba=0): return dict(p0=p * .36, p1=p * .33, p2=p * .31, p3=nariz, v0=vira * .16, v1=vira * .22, v2=vira * .26, v3=vira * .36, g0=tomba * .08, g1=tomba * .10, g2=tomba * .12, g3=tomba * .70)
def patas(quais, **k): return {q + n: x for q in quais for n, x in k.items()}
def com(*ds, **k): r = {}; [r.update(d) for d in ds]; r.update(k); return r
F2, T2 = ('FE', 'FD'), ('TE', 'TD'); RN = [math.degrees(math.atan2(b[2] - a[2], b[1] - a[1])) for a, b in zip(RABO, RABO[1:])]
def rabo_no(arfa, *quer):
    """O rabo pousado: a inclinação de cada osso contra o chão (0 deitado para trás, -90 para baixo), seja qual for a do corpo."""
    r = dict(rt=0., rc=0.); ja = 0.
    for i, q in enumerate(quer): d = q - (RN[i] + arfa) - ja; r[f'rt{i}'] = d; ja += d
    return r
PE = com(nuca(2, 0), rt=10, rc=2)
SENTADO = com(nuca(12, 20), patas(T2, y=-.36, x=.030, k=1., h=.045, a=24), patas(F2, y=-.035), y=-.10, z=-.445, arfa=-41, curva=3, **rabo_no(-41, -52, -28, -6, 0, 0, 2, 6))
DEITADO = com(nuca(2, 0), patas(F2, y=-.33, x=.005, k=1., h=.040, a=6), patas(T2, y=-.31, x=.045, k=1., h=.042, a=30), z=-.405, arfa=-4, **rabo_no(-4, -50, -62, -52, -14, 0, 4, 10))
DORMINDO = com(DEITADO, nuca(90, -84, 8, 7), curva=9, rola=-9, torce=7, z=-.395, x=.01, pE=1., pD=1., oE2=6, oD2=6, rl=30, boca=1.)
BRINCA = com(nuca(-30, 2), patas(F2, y=-.24, x=.045, k=1., h=.045, a=16), patas(T2, x=.02, y=.02), arfa=30, z=-.035, y=.01, curva=-6, rt=62, rc=6, boca=14, ling=.35, oE1=10, oD1=10, sE=4, sD=4)
FAREJA = com(nuca(82, -50), patas(('FE',), y=-.07), patas(('FD',), y=.05), arfa=11, curva=9, z=-.045, y=-.03, rt=26, rc=4, oE1=8, oD1=8)
BARRIGA = com(nuca(70, -34, 0, 0), patas(F2, c=1., y=.03, z=.20, f=48, x=.02), patas(T2, c=1., y=-.10, z=.20, f=30, x=.075, a=22), rola=172, z=-.42, curva=8, rt=10, boca=15, ling=.55, oE0=12, oD0=12, sE=4, sD=4)
AGARRA = com(nuca(84, -64), patas(('FE',), y=-.09), patas(('FD',), y=.07), arfa=12, curva=13, z=-.062, y=-.03, rt=30, rc=4)
# ------------------------------------------------------------------ do que os gestos são feitos
class Cena:
    """Um clipe: T segundos; Q guarda uma linha de tempo por canal."""
    def __init__(c, T, laco, fps=30, folego=(3.2, .7), sem=1, solta=1.):
        c.f = f = Fita(T, fps, laco); c.t = f.t; c.Q = {}; k = max(1, round(T / folego[0])); x = (f.t * k / T) % 1; ar = np.where(x < .42, .5 - .5 * np.cos(np.pi * x / .42), .5 + .5 * np.cos(np.pi * np.clip((x - .42) / .5, 0, 1))) * folego[1]; c.soma('ar', ar); c.soma('z', .0016 * ar); c.sem = sem
        for i in range(4): c.soma(f'p{i}', f.solta(.35 * solta, sem * 10 + i, (4.3, 2.9))); c.soma(f'v{i}', f.solta(.45 * solta, sem * 10 + 5 + i, (5.1, 3.3)))
        c.soma('x', f.solta(.002 * solta, sem * 10 + 9, (5.3, 3.7)))
    def soma(c, n, y): c.Q[n] = c.Q.get(n, np.zeros(c.f.n + 1)) + y; return c
    def fica(c, P): [c.soma(n, x) for n, x in P.items()]; return c
    def passa(c, ini, *passos):
        """passos: (quando sai, quanto demora, pose[, passa do ponto[, {canal: atraso}]])."""
        c.fica(ini); a = dict(ini)
        for p in passos:
            for n in set(a) | set(p[2]):
                d = p[2].get(n, 0.) - a.get(n, 0.)
                if d: c.soma(n, d * c.f.sobe(p[0] + (p[4].get(n[:1] if n[:1] in 'pvg' and n[1:].isdigit() else n, 0.) if len(p) > 4 else 0.), p[1], p[3] if len(p) > 3 else 0.))
            a = dict(p[2])
        return c
    def olha(c, *poses):
        """A cabeça sai antes e o pescoço vem atrás: (quando, quanto demora, desce, nariz, vira, tomba); começa e acaba em zero."""
        a = (0, 0, 0, 0)
        for t0, d, *v in poses:
            for m, x, y in zip(('p', 'q', 'v', 'g'), a, v):
                if y == x: continue
                for i in range(4):
                    k = {'p': (.36, .33, .31, 0), 'q': (0, 0, 0, 1.), 'v': (.16, .22, .26, .36), 'g': (.08, .10, .12, .70)}[m][i]
                    if k: c.soma(('p' if m == 'q' else m) + str(i), (y - x) * k * c.f.sobe(t0 + (3 - i) * .06, d, .06))
            a = v
        assert not any(a), 'a cabeça não volta'; return c
    def pulso(c, n, amp, *k): return c.soma(n, amp * c.f.pulso(*k))
    def pisca(c, *ts):
        for t in ts: k = c.f.pulso(t, .08, .03, .13); [c.Q.__setitem__(n, np.maximum(c.Q.get(n, 0), k)) for n in ('pE', 'pD')]
        return c
    def orelha(c, l, *ev):
        for t, d, abre, frente, tras in ev:
            for j, a in enumerate((abre, frente, tras)):
                if a: c.soma(f'o{l}{j}', a * c.f.pulso(t, .14, d, .4))
        return c
    def pesa(c):
        """O que pende vem atrás: as orelhas atrasam o tranco da cabeça, o rabo o das ancas."""
        f = c.f; z = np.zeros(f.n + 1); q = lambda n: c.Q.get(n, z); cab = q('p0') + q('p1') + q('p2') + q('p3') + q('arfa') + q('curva'); tom = q('g3') + q('rola') * .5; d = np.clip(cab - f.segue(cab, .07, .45), -30, 30); e = np.clip(tom - f.segue(tom, .07, .4), -40, 40)
        for l, sx in (('E', 1), ('D', -1)): c.soma(f'o{l}2', -.7 * d); c.soma(f'o{l}0', .8 * e * sx + .25 * np.abs(d))
        return c
    def fim(c):
        c.pesa(); return (lambda i: {n: float(y[i]) for n, y in c.Q.items()}), c.f.n, c.f.fps
sen = lambda x: np.sin(2 * np.pi * x)
def ciclo(fn, n, fps=30):
    """Marcha: fn(volta de 0 a 1) -> pose."""
    return (lambda i: fn(i / n)), n, fps
def passo_(x, dur, L, alt, sobe, cai, empurra, gira=0., C=None):
    """Um pé numa volta: no chão recua com o chão; no ar dobra, vai à frente e pousa. Devolve y, z, flexão e x."""
    if x < dur: k = x / dur; y = -L / 2 + L * k; z = 0.; fl = empurra * float(su(.62, 1., k)) - cai * float(1 - su(0, .22, k)); a = gira * (k - .5)
    else: k = (x - dur) / (1 - dur); y = L / 2 - L * (k - math.sin(2 * math.pi * k) * .10); z = alt * math.sin(math.pi * k ** .82) ** 1.15; fl = empurra * (1 - k) ** 2 + sobe * math.sin(math.pi * min(1., k * 1.12)) ** 1.2 * (k < .893) - cai * float(su(.8, 1., k)); a = gira * (.5 - k)
    dx = 0.
    if gira: q = Rz(g(a)) @ C - C; y += q[1]; dx = q[0]
    return y, z, fl, dx
def marcha(t, fases, dur, L, alt, sobe, cai=6., empurra=24., gira=0.):
    P = {}
    for q, f in fases.items(): fr = q[0] == 'F'; y, z, fl, dx = passo_((t - f) % 1, dur, L * dur if not gira else L, alt * (1 if fr else .85), sobe[0 if fr else 1], cai, empurra, gira, PERNA[q]['C']); P.update({q + 'y': y, q + 'z': z, q + 'f': fl, q + 'x': dx * (1 if q[1] == 'E' else -1)})
    return P
S1 = lambda x: math.sin(2 * math.pi * x)
# ------------------------------------------------------------------ parado, olhar em volta
def parado():
    c = Cena(16., True, folego=(3.2, .8), sem=3).fica(PE); c.olha((1.2, .7, -4, -2, 24, 0), (3.6, .6, -2, 0, 17, 7), (5.4, .9, 6, 3, -4, 0), (8.0, .5, -7, -4, -28, -3), (10.6, .7, -2, 0, -14, 0), (12.6, 1.1, 0, 0, 0, 0))
    for a, d, x, y in ((2.0, 1.2, .020, 0), (6.6, 1.3, -.020, .006), (12.4, 1.2, 0, 0)): c.soma('x', (x - (0, .020, -.020)[(2.0, 6.6, 12.4).index(a)]) * c.f.sobe(a, d))
    c.soma('rola', c.Q['x'] * 40); c.soma('torce', -c.Q['x'] * 34)
    return c.orelha('E', (1.1, .8, 4, 12, 0), (8.0, 1.6, 6, 14, -4)).orelha('D', (3.5, .5, 5, 10, 0), (7.9, 1.8, 6, 14, -4)).pulso('sE', 4, 3.7, .2, .9, .4).pulso('sD', 5, 7.9, .15, 1.4, .5).pulso('sE', 3, 7.95, .15, 1.2, .5).pulso('rl', 9, 4.2, .5, .4, .8).fim()
def andar():
    def f(t): P = com(marcha(t, dict(TE=0., FE=.25, TD=.5, FD=.75), .62, .95, .075, (52, 40)), PE); a = lambda d: 2.2 * S1(2 * t + .02 - d); n = nuca(5 + a(0), 1 - a(.10), -1.5 * S1(t + .3), 1.2 * S1(t + .2)); return com(P, n, x=.012 * S1(t + .12), y=.004 * S1(2 * t + .3), z=-.014 + .007 * S1(2 * t + .15), rola=2.6 * S1(t + .12), torce=-3.6 * S1(t + .08), guina=1.8 * S1(t + .3), lateral=4.5 * S1(t + .55), arfa=.8 * S1(2 * t + .4), rt=20, rc=4, rl=8 * S1(t + .2), oE2=2.5 * a(.2), oD2=2.5 * a(.25), oE0=2 + a(.2), oD0=2 + a(.25))
    return ciclo(f, 30)
def trotar():
    def f(t): P = marcha(t, dict(TE=0., FD=.02, TD=.5, FE=.52), .44, 1.42, .105, (66, 48), 8., 28.); b = S1(2 * t - .10); n = nuca(-3 + 1.6 * b, 2 - 1.4 * b, 0, 1. * S1(t)); return com(P, n, z=-.020 + .017 * b, y=.004 * S1(2 * t + .2), arfa=1.0 * S1(2 * t + .3), rola=1.8 * S1(t + .1), torce=-2.6 * S1(t + .05), lateral=2.6 * S1(t + .5), curva=1.5 * S1(2 * t + .1), rt=40, rc=5, rl=7 * S1(t + .2), oE2=-9 * S1(2 * t - .32), oD2=-9 * S1(2 * t - .30), oE0=7 + 7 * S1(2 * t - .36), oD0=7 + 7 * S1(2 * t - .34), boca=6 + 1.5 * b, ling=.15)
    return ciclo(f, 17)
def correr():
    """Galope: as de trás juntam, a coluna abre, as da frente recebem; há dois instantes sem pé no chão."""
    def f(t):
        P = marcha(t, dict(TE=0., TD=.10, FD=.46, FE=.57), .26, 1.95, .15, (92, 62), 10., 34.); cv = 12 * S1(t + .30); n = nuca(-8 - .30 * cv + 3 * S1(t - .1), 7 - .25 * cv, 0, 0); at = lambda d: S1(t + .16 - d)
        return com(P, n, z=-.075 + .024 * S1(2 * t - .06) + .008 * S1(t), y=.02 * S1(t + .4), arfa=3. * S1(t + .02) + .10 * cv, curva=cv, rola=1.5 * S1(t), rt=34 + 9 * at(.1), rc=5 + 3 * at(.25), oE2=-16 * at(.1), oD2=-16 * at(.12), oE0=16 + 12 * at(.2), oD0=16 + 12 * at(.22), boca=15 + 3 * at(0), ling=.7, sE=3, sD=3)
    return ciclo(f, 15)
def girar():
    """Atrás do próprio rabo: o corpo em arco para a esquerda; o jogo gira 150 graus por volta deste clipe."""
    def f(t): P = marcha(t, dict(TE=.0, FD=.06, TD=.5, FE=.56), .50, .10, .085, (56, 42), 6., 20., gira=-75.); b = S1(2 * t - .1); return com(P, patas(F2, s=1.), nuca(20 + 2 * b, 8, 66, 12), z=-.05 + .012 * b, lateral=44, rola=-5, rt=34, rl=48 + 8 * S1(2 * t), rc=3, boca=16 + 7 * S1(2 * t + .2), ling=.4, oE0=9 + 8 * S1(2 * t - .3), oD0=9 + 8 * S1(2 * t - .3), sE=4, sD=4)
    return ciclo(f, 18)
# ------------------------------------------------------------------ sentar, deitar, dormir
MEIO_S = com(nuca(8, 8), patas(T2, y=-.15, x=.02, k=.5, h=.09, a=12), patas(F2, y=-.01), y=-.045, z=-.22, arfa=-18, curva=7, **rabo_no(-18, -46, -52, -40, -12, 4, 12, 18)); MEIO_D = com(nuca(4, 2), patas(F2, y=-.27, x=.01, k=.9, h=.06, a=8), patas(T2, y=-.08, x=.02, a=8, k=.2, h=.12), z=-.20, arfa=17, y=.01, **rabo_no(17, -42, -56, -50, -30, 0, 14, 24))
def sentar(): return Cena(1.1, False, sem=21).passa(PE, (.04, .55, MEIO_S), (.40, .60, SENTADO, .06)).pisca(.5).fim()
def sentado():
    c = Cena(14., True, folego=(3.0, .9), sem=5).fica(SENTADO); c.olha((1.0, .6, -5, -2, -26, 0), (3.2, .5, -3, 0, -20, -14), (5.2, .9, 0, 0, 6, 0), (7.4, .6, -7, -5, 30, 4), (10.2, 1.0, 0, 0, 0, 0)); return c.orelha('E', (3.1, 1.2, 8, 16, 0), (7.3, .8, 4, 10, 0)).orelha('D', (1.0, .7, 5, 12, 0), (3.2, 1.2, 8, 16, 0)).pulso('sE', 6, 3.2, .2, 1.4, .5).pulso('sD', 3, 3.2, .2, 1.4, .5).pulso('sD', 5, 7.4, .2, 1.2, .5).fim()
def levantar_s(): return Cena(1.0, False, sem=22).passa(SENTADO, (.03, .50, com(MEIO_S, nuca(20, 4), y=-.07, arfa=-12)), (.36, .55, PE, .08)).fim()
def deitar(): return Cena(1.35, False, sem=23).passa(PE, (.04, .60, MEIO_D), (.50, .70, DEITADO, .05)).pisca(.6).fim()
def deitado():
    c = Cena(16., True, folego=(3.2, 1.), sem=6).fica(DEITADO); return c.olha((1.4, .8, -3, -2, 28, 0), (4.4, .8, 8, 4, 12, 3), (7.2, .6, -6, -4, -24, -3), (10.4, 1.4, 14, 4, -6, 0), (13.6, 1.0, 0, 0, 0, 0)).orelha('E', (1.4, .6, 4, 12, 0), (11.6, .1, 14, 0, 0)).orelha('D', (7.1, 1.4, 6, 14, -3)).pulso('rl', 14, 5.6, .4, .3, .7).pisca(10.6, 11.4, 12.1).fim()
def levantar_d(): return Cena(1.3, False, sem=24).passa(DEITADO, (.03, .62, com(MEIO_D, nuca(-6, 0), z=-.17)), (.52, .66, PE, .07)).fim()
def dormir():
    """Respira fundo; no meio, sonha: as patas correm um pouco e o beiço treme."""
    c = Cena(18., True, folego=(4.5, 1.5), sem=7, solta=.25).fica(DORMINDO); e = c.f.pulso(8.2, .5, 1.6, .7); tr = sen(c.t * 5.3) * e
    for q, a in (('FE', 1), ('FD', -1)): c.soma(q + 'y', .010 * a * tr); c.soma(q + 'f', 5 * np.abs(tr))
    return c.soma('beico', 3 * sen(c.t * 7.1) * e).soma('boca', 1.6 * np.maximum(0, sen(c.t * 2.65)) * e).orelha('E', (4.1, .05, 12, 0, 0), (8.6, .05, 14, 6, 0), (9.6, .05, 10, 0, 0)).pulso('rl', 10, 9.4, .3, .1, .6).pulso('sE', 3, 8.3, .3, 1., .5).fim()
def acordar():
    """Acorda e se espreguiça: a frente no chão, a anca no alto e um bocejo; depois estica uma perna de trás."""
    est = com(BRINCA, nuca(-20, -10), patas(F2, y=-.31, x=.01, k=1., h=.045, a=6), arfa=31, y=.04, rt=44, boca=2, ling=0, oE1=-6, oD1=-6, sE=0, sD=0); fre = com(PE, nuca(-12, -8), patas(F2, y=.06), patas(('TD',), y=.07, z=.02, f=50), y=-.065, z=-.02, arfa=-4, curva=-14, rt=16)
    c = Cena(6.4, False, sem=25, folego=(2.6, .9)).passa(DORMINDO, (.2, .9, com(DEITADO, pE=.35, pD=.35)), (1.2, .9, est), (3.2, .9, fre), (4.9, .8, PE, .06)); b = c.f.pulso(1.9, .55, .45, .40); c.soma('boca', 31 * b).soma('ling', .75 * b).soma('p3', -9 * b)
    for n in ('pE', 'pD'): c.Q[n] = np.maximum(np.clip(c.Q[n], 0, 1), b)
    return c.pulso('oE1', -12, 1.9, .4, .5, .4).pulso('oD1', -12, 1.9, .4, .5, .4).pisca(4.3).fim()
# ------------------------------------------------------------------ brincadeiras
def brincar():
    """O convite: peito no chão, anca no alto, dois pulinhos de lado."""
    c = Cena(2.6, False, sem=31, folego=(1.3, .5)).passa(PE, (.02, .30, BRINCA, .12), (2.10, .40, PE, .06)); t = c.t
    for a, s_ in ((.72, 1), (1.38, -1)):
        e = c.f.pulso(a, .10, .06, .18); c.soma('z', .055 * e).soma('arfa', -7 * e).soma('v3', 16 * s_ * c.f.pulso(a, .12, .3, .3)).soma('g3', 15 * s_ * c.f.pulso(a, .12, .3, .3)).soma('guina', 5 * s_ * c.f.pulso(a, .12, .35, .25)).soma('boca', 9 * e)
        for q in F2: c.soma(q + 'z', .06 * e).soma(q + 'f', 25 * e)
    return c.soma('rola', 5 * sen(t * 2.4) * c.f.pulso(.4, .3, 1.2, .4)).fim()
def pular():
    """Festa: as mãos saem do chão uma e outra vez, o corpo inteiro torce."""
    c = Cena(1.8, True, sem=32, folego=(.9, .5), solta=.4).fica(com(PE, nuca(-12, 0), rt=52, rc=5, boca=15, ling=.45, sE=5, sD=5, oE1=6, oD1=6)); t = c.t
    for a, s_ in ((.10, 1), (1.0, -1)):
        e = c.f.pulso(a, .24, .06, .26); ag = c.f.pulso(a - .12, .12, .02, .14) + c.f.pulso(a + .52, .07, .02, .22); c.soma('arfa', -19 * e + 4 * ag).soma('z', -.025 * e - .040 * ag).soma('curva', -7 * e + 6 * ag).soma('guina', 6 * s_ * e).soma('v3', -9 * s_ * e).soma('p0', 5 * e)
        for q in F2: b = c.f.pulso(a + (.02 if (q[1] == 'E') == (s_ > 0) else .05), .22, .05, .25); c.soma(q + 'z', .24 * b).soma(q + 'y', -.05 * b).soma(q + 'f', 52 * b)
        for q in T2: c.soma(q + 'k', .25 * e).soma(q + 'h', .20 * e)
    return c.soma('oE0', 10 * np.abs(sen(t / 1.8 * 2))).soma('oD0', 10 * np.abs(sen(t / 1.8 * 2))).fim()
def rolar():
    """Deita, vira de barriga para cima, esfrega o lombo no capim e volta."""
    lado = com(DEITADO, nuca(24, -10, 0, 0), rola=84, z=-.435, boca=10, ling=.3, **patas(F2, c=1., y=-.05, z=.12, f=40, x=.0), **patas(T2, c=1., y=-.10, z=.12, f=28, x=.02, a=10)); c = Cena(7.2, False, sem=33, folego=(1.6, .8)).passa(PE, (.03, .55, MEIO_D), (.42, .55, DEITADO), (.98, .50, lado), (1.32, .62, BARRIGA, .05), (4.7, .55, lado), (5.05, .55, DEITADO), (5.62, .55, com(MEIO_D, z=-.17)), (6.1, .75, PE, .06)); e = c.f.pulso(1.9, .4, 2.1, .4); t = c.t - 1.9; w = np.sin(2 * np.pi * 1.55 * t) * e
    c.soma('lateral', 17 * w).soma('rola', 9 * np.sin(2 * np.pi * 1.55 * t - .9) * e).soma('x', .018 * w).soma('v2', -8 * w).soma('v3', -13 * w).soma('g3', 10 * w).soma('rl', 20 * w)
    for q, fa in (('FE', 0), ('FD', .5), ('TD', .25), ('TE', .75)): x = np.sin(2 * np.pi * (1.55 * t + fa)); c.soma(q + 'z', .045 * x * e).soma(q + 'y', .035 * np.cos(2 * np.pi * (1.55 * t + fa)) * e).soma(q + 'f', 14 * x * e)
    return c.fim()
def latir():
    c = Cena(1.7, False, sem=34, folego=(.85, .6)).fica(com(PE, rt=10)); c.pulso('rt', 26, .0, .25, 1., .4)
    for a, k in ((.26, 1.), (.78, .85)): e = c.f.pulso(a, .055, .05, .16); c.soma('boca', 27 * k * e).soma('ling', .3 * k * e).soma('p3', -13 * k * e).soma('p0', -5 * k * e).soma('p1', -4 * k * e).soma('y', .014 * k * c.f.pulso(a + .02, .06, .03, .22)).soma('z', .008 * k * e).soma('arfa', -2.6 * k * e).soma('ar', -1.3 * k * e).soma('p3', 5 * k * c.f.pulso(a - .16, .12, .01, .08))
    return c.pulso('oE1', 10, .02, .15, 1.0, .4).pulso('oD1', 10, .02, .15, 1.0, .4).fim()
def cocar():
    """Sentado, coça o pescoço com a pata de trás; o corpo inteiro chacoalha com ela."""
    co = com(SENTADO, nuca(34, 6, 26, 22), curva=17, lateral=20, rola=-9, x=-.02, TEk=0., TEh=0., TEa=34, TEy=-.60, TEz=.50, TEf=-38, TEx=.035, pE=.75, pD=.45, boca=3, oE0=8); c = Cena(4.6, False, sem=35).passa(PE, (.03, .45, MEIO_S), (.32, .50, SENTADO), (.80, .50, co, .04), (3.15, .45, SENTADO), (3.60, .45, com(MEIO_S, nuca(16, 4))), (3.92, .55, PE, .06)); e = c.f.pulso(1.2, .15, 1.6, .2) * (1 - .8 * c.f.pulso(2.05, .1, .1, .12)); w = np.sin(2 * np.pi * 6.2 * c.t) * e
    return c.soma('TEz', .030 * w).soma('TEy', .034 * np.cos(2 * np.pi * 6.2 * c.t) * e).soma('TEf', 12 * w).soma('g3', 1.8 * w).soma('oE0', 9 * np.abs(w)).soma('x', .003 * w).soma('oD0', 5 * np.abs(w)).fim()
def sacudir():
    """O tranco nasce no nariz e desce até o rabo; as orelhas estalam."""
    c = Cena(2.3, False, sem=36).fica(PE); f, t = c.f, c.t; env = lambda d: f.pulso(.28 + d, .22, .75, .45); fa = lambda d: 2 * np.pi * 5.0 * (t - d); c.pulso('p0', 6, .05, .3, 1.2, .5).pulso('z', -.02, .05, .3, 1.2, .5)
    for i, (am, d) in enumerate(((4, .09), (6, .06), (9, .03), (24, 0.))): c.soma(f'g{i}', am * env(d) * np.sin(fa(d)))
    c.soma('torce', 9 * env(.16) * np.sin(fa(.16))).soma('rola', 6 * env(.26) * np.sin(fa(.26))).soma('rl', 26 * env(.36) * np.sin(fa(.36))); k = env(0)
    for l, s_ in (('E', 1), ('D', -1)): c.soma(f'o{l}0', 20 * k + 24 * s_ * k * np.sin(fa(.05)))
    for n in ('pE', 'pD'): c.Q[n] = np.maximum(c.Q.get(n, 0), np.clip(k * 1.2, 0, 1))
    return c.soma('beico', 7 * k * np.sin(fa(.06))).soma('boca', 4 * k).fim()
def farejar():
    c = Cena(6., True, sem=8, folego=(.75, .35), solta=.4).fica(FAREJA); c.olha((.4, .7, 3, 0, 22, 4), (2.2, .8, -4, 2, 4, 0), (3.4, .7, 2, 0, -24, -4), (4.9, .8, 0, 0, 0, 0)); e = .55 + .45 * sen(c.t / 6 * 2); return c.soma('p3', 1.5 * sen(c.t * 4) * e).soma('beico', 2.0 * sen(c.t * 4 + .2) * e).fim()
# ------------------------------------------------------------------ o graveto e o carinho
def pegar():
    c = Cena(1.5, False, sem=41).passa(PE, (.02, .50, AGARRA), (.78, .60, com(PE, nuca(-6, 0), rt=40, boca=8), .08)); return c.soma('boca', 24 * c.f.pulso(.26, .26, .06, .12)).soma('g3', 10 * c.f.pulso(.62, .10, .03, .2)).fim()
def largar():
    c = Cena(1.3, False, sem=42).passa(com(PE, nuca(-6, 0), rt=40, boca=8), (.02, .42, com(AGARRA, nuca(66, -36), arfa=9, curva=8, z=-.04, boca=8)), (.62, .55, com(PE, rt=30), .06)); return c.soma('boca', 19 * c.f.pulso(.36, .10, .12, .22)).fim()
def carinho():
    """Sentado, empurra a cabeça contra a mão: olhos fechados, orelhas para trás."""
    c = Cena(6., True, sem=9, folego=(2., .9), solta=.6).fica(com(SENTADO, nuca(2, 6, 0, 0), oE1=-9, oD1=-9, oE2=5, oD2=5, pE=.92, pD=.92, boca=-1, sE=3, sD=3)); w = sen(c.t / 6 * 3); return c.soma('g3', 13 * sen(c.t / 6 + .1) + 3 * w).soma('v3', 7 * sen(c.t / 6 + .3)).soma('p3', -6 * (.5 + .5 * w)).soma('p0', -4 * (.5 + .5 * w)).soma('x', .012 * sen(c.t / 6 + .05)).soma('rola', 1.5 * sen(c.t / 6)).fim()
def pata():
    """Dá a pata direita."""
    da = com(SENTADO, nuca(6, 10, -6, -9), rola=-3, x=.02, FDy=-.20, FDz=.33, FDf=-22, FDx=-.01, sE=5, sD=5, oE1=8, oD1=8, boca=9, ling=.2); c = Cena(3., False, sem=43).passa(SENTADO, (.05, .50, da, .08), (2.05, .60, SENTADO, .03)); return c.soma('FDz', .020 * sen(c.t * 1.9) * c.f.pulso(.7, .2, .7, .3)).fim()
FAZ = dict(parado=parado, andar=andar, trotar=trotar, correr=correr, girar=girar, sentar=sentar, sentado=sentado, levantar_s=levantar_s, deitar=deitar, deitado=deitado, levantar_d=levantar_d, dormir=dormir, acordar=acordar, brincar=brincar, pular=pular, rolar=rolar, latir=latir, cocar=cocar, sacudir=sacudir, farejar=farejar, pegar=pegar, largar=largar, carinho=carinho, pata=pata)
quer = A[A.index('--prova') + 1].split(',') if '--prova' in A else list(FAZ); ro.animation_data_create(); acoes = {}; faz_ = 'CAO_SALTA' not in os.environ
for b_ in ro.pose.bones: b_.rotation_mode = 'QUATERNION'
for c in quer:
    fn, n, fps = FAZ[c](); ac = bpy.data.actions.new(c); ac.use_fake_user = True; ro.animation_data.action = ac; so = 0.
    for i in range(n + 1): P_ = fn(i); poe_quadro(P_, i); so = max(so, P_['_solto'])
    for fc in ac.fcurves:
        for kp in fc.keyframe_points: kp.interpolation = 'LINEAR'
    acoes[c] = (ac, n, fps); dg = bpy.context.evaluated_depsgraph_get(); ba = []
    for i in np.linspace(0, n, 13).astype(int): s.frame_set(int(i)); e = o.evaluated_get(dg); me = e.to_mesh(); q = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', q); ba.append(float(q[2::3].min())); e.to_mesh_clear()
    print('[cao]', c.ljust(11), n, 'quadros; chão de %.3f a %.3f; perna curta demais %.3f' % (min(ba), max(ba), so))
if '--jogo' in A:
    ro.animation_data.action = None
    for b_ in ro.pose.bones: b_.matrix_basis = Matrix()
    com_ = dict(use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False)
    if '--malha' in A or '--prova' not in A:
        s.frame_set(0); l = o.copy(); l.data = o.data.copy(); l.name = l.data.name = nome + '_lod'; s.collection.objects.link(l); ativa(l); m = l.modifiers.new('d', 'DECIMATE'); m.ratio = .26; bpy.ops.object.modifier_move_to_index(modifier='d', index=0); bpy.ops.object.modifier_apply(modifier='d')
        o.data.materials.clear(); l.data.materials.clear(); print('[cao] jogo', len(o.data.polygons), 'e', len(l.data.polygons), 'triângulos'); ativa(o, l, ro); bpy.ops.export_scene.fbx(filepath=f'{JOGO}/{nome}.fbx', bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', colors_type='NONE', **com_)
    ativa(ro)
    for c, (ac, n, fps) in acoes.items(): s.render.fps = fps; ro.animation_data.action = ac; s.frame_start, s.frame_end = 0, n; bpy.ops.export_scene.fbx(filepath=f'{JOGO}/Animacoes/{nome}_{c}.fbx', bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0., bake_anim_step=1., object_types={'ARMATURE'}, colors_type='NONE', **com_)
else: bpy.ops.wm.save_as_mainfile(filepath=os.environ.get('CAO_BLEND', f'{SAI}/{nome}_rig.blend'))
