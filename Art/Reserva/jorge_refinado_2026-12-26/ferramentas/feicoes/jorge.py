"""Jorge: ferreiro e guerreiro, sério e de prontidão. Medidas tiradas de Art/Meshy/moradores/jorge.png (1,586 mm por pixel; meio dos olhos em 448,5, 160,5; queixo em 239)."""
import numpy as np
from feicoes import base as b
from mor_face import suave, borra

# O padrão é o dos personagens de Genshin em jogo (pedido do dono em 25/12/2026): olho grande e amendoado com linha de cílio forte, íris viva cortada pela pálpebra,
# nariz e boca de poucos traços, queixo curto, maxilar que afina, barba de borda limpa e cabelo em mechas grandes. O que lia como retrato realista saiu.
VB, WN = -40., 14.5         # base do nariz e meia largura das asas
ALTO, FUNDO = 7.8, 10.6      # lábios
OLHOS = dict(o=((299, 347), (523, 347)), hw=61, hh=23.0, r=28.1, simetrico=True, iris=(.60, .302, .080), area=(86, 47), cil=(.42, .10), forma=(.27, .51, .64, .84, .16), testa=276, risco=.60,
             boca=(310, 512, (540, 547.8, 547.2, 550.8, 547.2, 547.8, 540.6)), asa=.20, branco=(.965, .926, .877), cor_cilio=(.070, .040, .036),
             cilio=dict(gr=((0, .9), (.14, 2.9), (.45, 4.9), (.80, 5.4), (1, 2.6)), asa=(5.2, .9), baixo=((0, 0), (.50, .1), (.72, .9), (.90, 1.5), (1, 2.0))))
FORMA = dict(labio=(ALTO, FUNDO, 2.4, 3.0), passo=2.4)
TRACO = dict(sem=('nariz', 'sobrancelha', 'barba'), nariz=(VB, WN), boca=((.69, .45, .40), (.94, .64, .51), .87, .32))
# o contorno do rosto: quanto a largura muda e quanto a pele sobe em cada altura
LADOS = ((-175,1.),(-138,1.),(-122,.92),(-108,.865),(-95,.875),(-81,.91),(-67,.96),(-48,.997),(-29,.99),(0,.962),(60,1.))
SOBE = ((-190, 0), (-146, 0), (-134, 2.5), (-120, 6.), (-105, 6.5), (-85, 4.), (-60, 2.), (-35, 0), (60, 0))


# ------------------------------------------------------------------------------------------------ cabeça: lados, maxilar e queixo
CV, CY = -55., -22.          # centro das direções, em mm (v, y)


def _dir(L): x, y, z = L[:, 0], -(L[:, 2] - CY), L[:, 1] - CV; h = np.hypot(x, y); return np.degrees(np.arctan2(x, y)), np.degrees(np.arctan2(z, h)), np.hypot(h, z)


def _volta(az, el, r): a, e = np.radians(az), np.radians(el); return np.stack([r * np.cos(e) * np.sin(a), r * np.sin(e) + CV, CY - r * np.cos(e) * np.cos(a)], 1)


def _orelha(L): Y, Z = L[:, 2] / 10, L[:, 1] / 10 + 1.9; u, v = (Y + .1) * .454 + Z * .891, (Y + .1) * .891 - Z * .454; return np.where(np.abs(L[:, 0]) > 55, np.hypot(u / 3.75, v / 2.35), 9.)


def _peso(L):
    """Onde a pele é refeita: da testa ao começo do pescoço e até a frente da orelha. Nariz, olhos e boca nascem depois, em relevo()."""
    u, v, y = L.T; pe = np.interp(y, (-45, -20, 0, 20), (-142, -114, -94, -82)); return suave(pe, pe + 18, v) * suave(np.interp(v, (-48, -25), (36, 14)), np.interp(v, (-48, -25), (8, -6)), y) * suave(1.12, 1.45, _orelha(L))


def _traco(L):
    """Nariz, olhos e boca de antes: fora da conta da superfície lisa."""
    u, v, y = L.T; return (y < -60) & ((np.hypot(u / 27, (v + 22) / 42) < 1) | (np.hypot(u / 40, (v + 70) / 20) < 1) | (np.hypot((np.abs(u) - 37) / 26, (v - 2) / 17) < 1))


def molda(o, ro, px, ros):
    """A malha antiga dos lados da cabeça tem triângulos de centímetro, uma dobra dupla na têmpora e um lado diferente do outro. Aqui ela ganha pontos e passa
    a seguir uma superfície só, lisa e igual dos dois lados, medida em volta do centro da cabeça: é dela que nasce o contorno em curva."""
    import bmesh
    from mor_face import Mapa, borra_so
    b.contorno(o, ros, LADOS, SOBE, atras=(55, 110), fora=(78, 125))
    me = o.data; oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; mm = lambda P: np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000], 1)
    bm = bmesh.new(); bm.from_mesh(me); marca = bm.verts.layers.int.new('pele'); bm.verts.ensure_lookup_table(); L = mm(np.array([v.co[:] for v in bm.verts])); ini = int(np.argmin(np.abs(L[:, 0]) + np.abs(L[:, 1] + 30) + (L[:, 2] - L[:, 2].min()) * .0 + 200 * (L[:, 2] > -80)))
    corpo = {ini}; pil = [bm.verts[ini]]
    while pil:
        for e in pil.pop().link_edges:
            for q in e.verts:
                if q.index not in corpo: corpo.add(q.index); pil.append(q)
    # o globo solto do olho de antes, com o brilho dele, furava a face nova
    ul = bm.loops.layers.uv.active; H_, W_ = px.shape[:2]
    def azul(v): c = [px[int(np.clip(l[ul].uv.y, 0, .9999) * H_), int(np.clip(l[ul].uv.x, 0, .9999) * W_), :3] for l in v.link_loops]; c = np.mean(c, 0); return c[2] > c[0] * .95
    frio = {i for i in corpo if L[i, 1] < -85 and azul(bm.verts[i])}; corpo -= frio | {q.index for i in frio for e in bm.verts[i].link_edges for q in e.verts}        # metal e pano não são pele
    solto = [v for v in bm.verts if v.index not in corpo and abs(L[v.index, 0]) < 60 and -30 < L[v.index, 1] < 30 and L[v.index, 2] < -80]; nm = len(solto)
    for i in corpo: bm.verts[i][marca] = 1
    bmesh.ops.delete(bm, geom=solto, context='VERTS')
    for alvo in (10., 7., 6.):
        bm.verts.ensure_lookup_table(); L = mm(np.array([v.co[:] for v in bm.verts])); az, _, _ = _dir(L); w = (_peso(L) > .01) & np.array([v[marca] for v in bm.verts], bool); bm.verts.index_update()
        es = [e for e in bm.edges if e.calc_length() * 1000 > alvo and (w[e.verts[0].index] or w[e.verts[1].index])]; bmesh.ops.subdivide_edges(bm, edges=es, cuts=1, use_grid_fill=True); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bm.verts.index_update(); P = np.array([v.co[:] for v in bm.verts]); L = mm(P); pele = np.array([v[marca] for v in bm.verts], bool); bm.verts.layers.int.remove(marca); F = np.array([[v.index for v in f.verts] for f in bm.faces])
    W = _peso(L) * pele; borda = np.zeros(len(P), bool)
    for x in bm.edges:
        if len(x.link_faces) < 2: borda[x.verts[0].index] = borda[x.verts[1].index] = True
    k = np.where(borda & pele & (L[:, 1] > 40))[0]; D = np.full(len(P), 99.); al = np.where(pele & (L[:, 1] > 30))[0]; D[al] = np.sqrt(((L[al][:, None] - L[k][None]) ** 2).sum(2).min(1)); W = W * suave(1, 9, D)        # a beirada debaixo do cabelo não sai do lugar
    az, el, r = _dir(L); f = F[pele[F].all(1) & (np.abs(L[F][:, :, 1] + 50).max(1) < 125)]; A, E, RR = az[f], el[f], r[f]; k = np.ptp(A, axis=1) < 60; A, E, RR = A[k], E[k], RR[k]; f = f[k]
    M = Mapa(1., -180, 180, -88, 88); Y, _ = M.risca(np.stack([A, E, -RR], 2), np.zeros((len(A), 3, 1))); G = _volta(M.u.ravel(), M.v.ravel(), np.where(np.isfinite(Y), -Y, 100).ravel()); ok = np.isfinite(Y) & (_orelha(G).reshape(Y.shape) > 1.25) & (G[:, 1].reshape(Y.shape) < 66) & ~_traco(G).reshape(Y.shape); ok2 = ok | ok[:, ::-1]
    S = np.where(ok, -np.where(np.isfinite(Y), Y, 0), 0); S = np.where(ok & ok[:, ::-1], .5 * (S + S[:, ::-1]), np.where(ok, S, S[:, ::-1])); cheio, q = borra_so(S, ok2 * 1., SIG); largo, _ = borra_so(S, ok2 * 1., 14.); kk = suave(.05, .4, q); C = cheio * kk + largo * (1 - kk)
    for _ in range(3): x1, _ = borra_so((S - C) * ok2, ok2 * 1., SIG); x2, _ = borra_so((S - C) * ok2, ok2 * 1., 14.); C = C + x1 * kk + x2 * (1 - kk)        # devolve o que a média come nas curvas e nas beiradas
    C = desenho(M, C); FORMA_LISA.update(M=M, C=C, ros=ros)
    d0 = (r - M.le(C, az, el)) * (1 - W); e = np.array([[a.index for a in x.verts] for x in bm.edges]); e = e[(W[e] > 0).any(1)]; n = len(P); ct = np.maximum(np.bincount(e.ravel(), minlength=n), 1)
    Q = L.copy(); wr = .5 * np.where(borda, 0, suave(.05, .8, W))
    for _ in range(300):
        lap = np.stack([np.bincount(e[:, 0], Q[e[:, 1], j], n) + np.bincount(e[:, 1], Q[e[:, 0], j], n) for j in range(3)], 1) / ct[:, None]; Q = Q + (lap - Q) * wr[:, None]; a, b_, _ = _dir(Q); R_ = _volta(a, b_, M.le(C, a, b_) + d0); Q = np.where((W > 0)[:, None], R_, Q)
    # o encontro com o pescoço e com a frente da orelha: só amacia, sem superfície para seguir
    u, v, y = L.T; oe = _orelha(L); wn = np.maximum(suave(-60, -80, v) * suave(-165, -140, v) * suave(45, 25, y) * suave(-70, -50, y), suave(.98, 1.12, oe) * suave(1.7, 1.4, oe) * suave(np.interp(v, (-48, -25), (28, 4)), np.interp(v, (-48, -25), (16, -6)), y)) * suave(.98, 1.12, oe) * pele * (~borda) * .5
    e2 = np.array([[a.index for a in x.verts] for x in bm.edges]); e2 = e2[(wn[e2] > 0).any(1)]; c2 = np.maximum(np.bincount(e2.ravel(), minlength=n), 1)
    for _ in range(24): lap = np.stack([np.bincount(e2[:, 0], Q[e2[:, 1], j], n) + np.bincount(e2[:, 1], Q[e2[:, 0], j], n) for j in range(3)], 1) / c2[:, None]; Q = Q + (lap - Q) * wn[:, None]
    # atrás do maxilar o pescoço era tão largo quanto ele, e de frente sobrava um fio de pele entre a barba e o contorno
    u, v, y = Q.T; k = suave(-22, 2, y) * suave(75, 45, y) * suave(-36, -52, v) * suave(-135, -100, v) * suave(1.05, 1.35, _orelha(Q)) * suave(35, 55, np.abs(u)) * pele * (np.abs(u) < 95); Q[:, 0] -= np.sign(u) * 5.0 * k
    ff = F[(W[F] > .5).all(1)]; nn = np.cross(Q[ff[:, 1]] - Q[ff[:, 0]], Q[ff[:, 2]] - Q[ff[:, 0]]); fora = (nn[:, 0] * (Q[ff].mean(1)[:, 0]) + nn[:, 1] * (Q[ff].mean(1)[:, 1] - CV) + nn[:, 2] * (Q[ff].mean(1)[:, 2] - CY))
    print('[feicao] lados: globo solto', nm, 'pontos', len(me.vertices), '->', n, 'andam até', round(float(np.linalg.norm(Q - L, axis=1).max()), 1), 'mm; faces ao contrário', int((fora > 0).sum()), int((fora < 0).sum()))
    for v, x in zip(bm.verts, Q): v.co = (x[0] / 1000 + ros.meio, x[2] / 1000, x[1] / 1000 + oz)
    # um ponto de pele limpa da pintura de antes, na bochecha: é a cor de partida da face nova
    q = np.array([[l[ul].uv[:] for l in f.loops] for f in bm.faces]); q_ = np.clip(q.mean(1), 0, .9999); cf = px[(q_[..., 1] * H_).astype(int), (q_[..., 0] * W_).astype(int), :3]; g = Q[F].mean(1); mi = pele[F].all(1) & (np.abs(g[:, 0]) < 45) & (g[:, 1] < 10) & (g[:, 1] > -40) & (g[:, 2] < -60); med = np.median(cf[mi], 0); FORMA_LISA['uv'] = q_[np.where(mi)[0][np.argmin(np.abs(cf[mi] - med).sum(1))]]; print('[feicao] pele', med.round(3))
    # o que sobrou de dobras (narinas, pálpebras, cantos da boca) virou avesso colado na pele: sai, e com ele as pecinhas soltas
    bm.faces.ensure_lookup_table(); C0 = np.array([0, CV, CY]); q = Q[F]; nn = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]); ar = np.linalg.norm(nn, axis=1); co = (nn * (q.mean(1) - C0)).sum(1) / (ar * np.linalg.norm(q.mean(1) - C0, axis=1) + 1e-12); co = co * np.sign(np.median(co[(W[F] > .9).all(1)])); ruim = (W[F] > .5).all(1) & ((co < .04) | (ar < 1e-3))
    vivo = ~ruim & pele[F].any(1); pai = np.arange(len(F))
    def raiz(a):
        while pai[a] != a: pai[a] = pai[pai[a]]; a = pai[a]
        return a
    ar_ = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); dono = np.tile(np.arange(len(F)), 3); k = vivo[dono]; ar_, dono = ar_[k], dono[k]; _, iv, ct_ = np.unique(ar_, axis=0, return_inverse=True, return_counts=True); iv = iv.ravel(); o_ = np.argsort(iv, kind='stable'); ini_ = np.cumsum(np.r_[0, ct_[:-1]])[ct_ == 2]
    for a, c in zip(dono[o_[ini_]].tolist(), dono[o_[ini_ + 1]].tolist()): pai[raiz(a)] = raiz(c)
    rz = np.array([raiz(i) for i in range(len(F))]); u_, ct_ = np.unique(rz[vivo], return_counts=True); print('[feicao] pedaços de pele', sorted(ct_.tolist())[-8:]); peq = vivo & np.isin(rz, u_[ct_ < 600]) & (W[F] > .5).any(1)
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.where(ruim | peq)[0]], context='FACES'); print('[feicao] avesso', int(ruim.sum()), 'pecinhas', int(peq.sum()))
    orelha_redonda(bm, mm, ros, oz); bm.to_mesh(me); bm.free(); me.update(); cabelo(o, ros)


SIG, FORMA_LISA = 6.5, {}


def desenho(M, C): return C


def _liso(M):
    """A superfície lisa da cabeça vista de frente, no quadriculado do relevo: encosta sem degrau na pele de lado, que segue a mesma."""
    from mor_face import borra_so
    A, C = FORMA_LISA['M'], FORMA_LISA['C']; a, e = np.meshgrid(np.arange(-100, 100.1, 2), np.arange(-86, 72.1, 2)); X = _volta(a.ravel(), e.ravel(), A.le(C, a.ravel(), e.ravel())); n = a.shape[1]; i = (np.arange(a.shape[0] - 1)[:, None] * n + np.arange(n - 1)).ravel()
    t = np.concatenate([np.stack([i, i + 1, i + n], 1), np.stack([i + 1, i + n + 1, i + n], 1)]); Y, _ = M.risca(X[t], np.zeros((len(t), 3, 1))); ok = np.isfinite(Y); B = np.where(ok, Y, 0); f, _ = borra_so(B, ok * 1., 3 / M.p); return np.where(ok, B, f)


def relevo(M, H, ros):
    H = _liso(M); FORMA_LISA['H'] = (M, H); FORMA_LISA['Mt_'] = M
    H += b.nariz(M, ((22,0),(8,2),(0,4),(-14,8),(-28,16),(-37,22),(-40,20),(-44,13),(-47,6),(-51,0)),
                 ((22,13),(5,8.4),(-16,8.8),(-31,10.5),(-39,12),(-50,10)),
                 asas=(11,-39,6.1,5.6,5.2), narinas=(8.4,-43,3.6,1.9,2.))
    H = H + b.morro(M, (0, 40), (46, 24), 3.0, dois=False) + b.morro(M, (0, 19), (15, 8), 1.2, dois=False)
    H = H + b.olhos(M, ros, cova=3.8, globo=2.25, palpebra=.9, canto=1., osso=1.6) + b.labios(M, ros, ALTO, FUNDO, 2.4, 3.0, covinha=.85, queixo=.9, dentes=4.1, filtro=.3)
    # de perfil a íris parecia deitada: na altura do olho a pele não avança nem recua de baixo para cima
    ex = abs(ros.olhos[1][0] - ros.meio) * 1000; k = suave(13.5, 8.5, np.abs(M.v)) * suave(28, 21, np.abs(np.abs(M.u) - ex)); i = np.abs(M.v[:, 0]) < 9; reto = H[i].mean(0)[None] + .012 * M.v ** 2; H = H * (1 - .85 * k) + reto * .85 * k
    # Um plano mais frontal na faixa dos olhos. De três quartos, o olho distante
    # estreitava até a íris virar uma fenda enquanto o próximo ficava redondo.
    faixa = suave(4, 21, np.abs(M.u)) * suave(73, 54, np.abs(M.u)) * suave(31, 8, np.abs(M.v))
    H = H - faixa * .18 * (H - M.le(H, np.full_like(M.u, ex), M.v))
    H = H + b.morro(M, (46, -22), (19, 14), 2.7, -28) - b.morro(M, (48, -54), (14, 17), 2.) + b.morro(M, (0, -98), (26, 16), 1.1, dois=False); H = .5 * (H + H[:, ::-1])
    FORMA_LISA['Hf'] = H
    return H


# ------------------------------------------------------------------------------------------------ cabelo e orelhas
RAMPA = 270          # lado, em texels, da paleta do cabelo, no canto vazio da pintura nova: para a direita, do vão entre cachos ao meio deles; para cima, a luz


def rampa():
    """Três tons de borda nítida, como cabelo pintado em mechas: o vão, o corpo da mecha e o brilho."""
    g = (np.arange(RAMPA + 24) - 12) / RAMPA; x, y = np.meshgrid(np.clip(g, 0, 1), np.clip(g, 0, 1)); s = lambda a, c, q: suave(a, c, q)[..., None]
    fundo, meio, luz = np.array((.092, .055, .048)), np.array((.204, .135, .117)), np.array((.354, .238, .182)); C = fundo + (meio - fundo) * s(.28, .73, x) * (.55 + .45 * s(.16, .26, y)) * (.84 + .40 * s(.26, .56, y)); return C + (luz - C) * s(.64, .80, y) * s(.60, .78, x)


def _uv_rampa(x, y): p = lambda q: (12 + np.clip(q, 0, 1) * RAMPA) / LADO; return np.stack([1 + p(x), p(y)], 1)        # x acima de 1: mor_face.py ainda divide por dois


def espelha_cabeca(bm, meio, oz):
    """O centro do rosto é o meio dos olhos. Espelha também as orelhas e o maxilar, até o pescoço.
    A costura usa os próprios pontos do corpo. Os dois lados de cada traço móvel nascem depois."""
    import bmesh
    z = oz - .128
    eps = 1.e-6
    def recorte(fs, p, n):
        geom = list(fs) + list({e for f in fs for e in f.edges}) + list({v for f in fs for v in f.verts})
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=p, plane_no=n, dist=eps)
    # Parte do nariz e desce até o meio do pescoço. A gola passa por essa altura também.
    def cabeca():
        ini = min((v for v in bm.verts if abs(v.co.x - meio) < .005 and
                   oz - .045 < v.co.z < oz), key=lambda v: v.co.y)
        pilha = [ini]
        vistos = {ini}
        while pilha:
            for e in pilha.pop().link_edges:
                for v in e.verts:
                    if v not in vistos and v.co.z > z + eps:
                        vistos.add(v)
                        pilha.append(v)
        return {f for v in vistos for f in v.link_faces}
    recorte(cabeca(), (0, 0, z), (0, 0, 1))
    recorte(cabeca(), (meio, 0, 0), (1, 0, 0))
    cima = cabeca()
    anel = {v for f in cima for v in f.verts if abs(v.co.z - z) < eps}
    frente, nuca = sorted([v for v in anel if abs(v.co.x - meio) < eps], key=lambda v: v.co.y)
    def volta(s):
        vs = [frente]
        while vs[-1] != nuca:
            vs.append(next(w for e in vs[-1].link_edges for w in e.verts
                           if w in anel and w not in vs and (w.co.x - meio) * s >= -eps))
        return vs
    a, b_ = volta(1), volta(-1)
    bmesh.ops.delete(bm, geom=[f for f in cima if f.calc_center_median().x < meio], context='FACES')
    assert len(a) > 8 and a[0] == b_[0] and a[-1] == b_[-1], 'corte fora do pescoço'
    while len(a) != len(b_):
        lado = a if len(a) < len(b_) else b_
        i = max(range(len(lado)-1), key=lambda j: (lado[j].co - lado[j+1].co).length)
        e = bm.edges.get((lado[i], lado[i+1]))
        _, v = bmesh.utils.edge_split(e, lado[i], .5)
        lado.insert(i+1, v)
    # Mesma ordem ao redor do pescoço, sem esticar o tecido abaixo do corte.
    for va, vb in zip(a, b_):
        u = .5 * (va.co.x - vb.co.x)
        va.co.x, vb.co.x = meio + u, meio - u
        va.co.y = vb.co.y = .5 * (va.co.y + vb.co.y)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    fs = list(cabeca())
    copia = dict(zip(a, b_))
    for f in fs:
        for v in f.verts:
            if v in copia: continue
            if abs(v.co.x - meio) < eps:
                v.co.x = meio
                copia[v] = v
            else:
                copia[v] = bm.verts.new((2 * meio - v.co.x, v.co.y, v.co.z), v)
    for f in fs:
        ls = list(f.loops)[::-1]
        g = bm.faces.new([copia[l.vert] for l in ls], f)
        for l, r in zip(ls, g.loops): r.copy_from(l)
    assert all(bm.edges.get((v, w)).is_manifold for v, w in zip(b_, b_[1:])), 'emenda do pescoço aberta'
    print('[feicao] simetria: metade com', len(fs), 'faces e', len(a), 'pontos na gola')


def cabelo(o, ros):
    """Substitui os pedaços soltos do cabelo original pela base ajustada e pelas mechas."""
    import bmesh
    me = o.data; oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; mm = lambda P: np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000], 1); volta = lambda L: np.stack([L[:, 0] / 1000 + ros.meio, L[:, 2] / 1000, L[:, 1] / 1000 + oz], 1)
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.verts.index_update(); L = mm(np.array([v.co[:] for v in bm.verts])); visto = np.zeros(len(L), bool); fora = []
    for i in range(len(L)):
        if visto[i]: continue
        visto[i] = True; pil = [i]; c = [i]
        while pil:
            for e in bm.verts[pil.pop()].link_edges:
                for q in e.verts:
                    if not visto[q.index]: visto[q.index] = True; pil.append(q.index); c.append(q.index)
        if L[c, 1].max() > 70 and L[c, 1].min() > 30: fora += c
    print('[feicao] cabelo de antes', len(fora), 'pontos')
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in fora], context='VERTS')
    espelha_cabeca(bm, ros.meio, oz)
    bm.to_mesh(me); bm.free(); me.update()
    # A borda vem da pele já espelhada. Mede abaixo da abertura, em vez de estimar o raio
    # pelo ponto mais distante num setor de 18 graus (o que deixava um beiral nas têmporas).
    from mathutils.bvhtree import BVHTree
    from mathutils import Vector
    pele = BVHTree.FromPolygons(mm(np.array([v.co[:] for v in me.vertices])).tolist(),
                                [p.vertices[:] for p in me.polygons], all_triangles=True)
    ang = np.arange(0., 181., 3.)
    def Bv(a):
        return np.interp(np.abs((a + 180) % 360 - 180), [0, 15, 32, 45, 60, 85, 105, 132, 160, 180],
                         [56., 59., 59., 55., 53., 51., 49., 42., 35., 29.])
    def raio_pele(a, h):
        d = Vector((np.sin(np.radians(a)), 0, -np.cos(np.radians(a))))
        _, _, _, dist = pele.ray_cast(d * 155 + Vector((0, h, -7)), -d, 105)
        assert dist is not None, (a, h)
        return 155 - dist
    orla = np.array([raio_pele(a, Bv(a)) for a in ang])
    raio = np.convolve(np.pad(orla, 2, 'reflect'), [1, 2, 3, 2, 1], 'valid') / 9
    def Br(a): return np.interp(np.abs((a + 180) % 360 - 180), ang, raio)
    pecas = mechas(Bv, Br)
    print('[feicao] cabelo novo', len(pecas) - 1, 'mechas', sum(len(p[1]) for p in pecas), 'triângulos')
    # no corpo, preso à cabeça
    V = np.concatenate([p[0] for p in pecas]); ini = np.cumsum([0] + [len(p[0]) for p in pecas]); T = np.concatenate([p[1] + i for p, i in zip(pecas, ini)]); U = np.concatenate([p[2] for p in pecas]); bm = bmesh.new(); bm.from_mesh(me); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify(); gh = o.vertex_groups['Head'].index; vs = [bm.verts.new(tuple(q)) for q in volta(V)]
    for v in vs: v[dl][gh] = 1.
    # (u, v, y) é um eixo canhoto: no mundo a volta da face se inverte
    for t in T.tolist():
        try: f = bm.faces.new([vs[i] for i in t[::-1]])
        except ValueError: continue
        f.smooth = True; f.material_index = 0
        for q, i in zip(f.loops, t[::-1]): q[ul].uv = U[i]
    bm.to_mesh(me); bm.free(); me.update()


TOPO_, V0_, POT = 149., 68., 2.18


def _raio(a, v, Br):
    t = np.clip((v - V0_) / (TOPO_ - V0_), 0, 1)
    return (Br(a) + 5.) * (1 - t ** POT) ** (1 / POT)


def _na_casca(p, Br):
    """O ponto da casca do cabelo na direção de p, e a normal ali."""
    def leva(p):
        q = p - np.array((0, V0_, -7.)); a = np.degrees(np.arctan2(q[0], -q[2])); R = Br(a) + 5.; r = np.hypot(q[0], q[2])
        if q[1] > 0: q = q / ((r / R) ** POT + (q[1] / (TOPO_ - V0_)) ** POT) ** (1 / POT)
        else: k = max(_raio(a, q[1] + V0_, Br), 20.) / max(r, 1e-6); q = np.array((q[0] * k, q[1], q[2] * k))
        return q + np.array((0, V0_, -7.))
    o_ = leva(p); n = o_ - np.array((0, V0_ - 20, -7.)); n /= np.linalg.norm(n); t = np.cross(n, (.3, .2, .9)); t /= np.linalg.norm(t); w = np.cross(n, t); n2 = np.cross(leva(o_ + t) - o_, leva(o_ + w) - o_); n2 /= np.linalg.norm(n2); return o_, n2 * np.sign(n2 @ n)


def mechas(Bv, Br):
    """Cachos sobre uma casca contínua. Cada curva vira uma mecha com seção oval e ponta recurvada."""
    rng = np.random.RandomState(29)
    pecas = []
    # Ângulo inicial e final no meridiano da cabeça, largura e altura de cada camada.
    camadas = ((23, .65, -.11, 16, 4), (19, .96, .12, 18, 10), (16, 1.23, .52, 19, 11),
               (13, 1.49, .86, 19, 13), (7, 1.52, .93, 17, 14), (4, 1.56, 1.04, 16, 14))
    K, nl = 20, 10
    s = np.linspace(0, 1, K)
    g = np.arange(nl) * 2 * np.pi / nl
    # Mechas fechadas inclusive no verso, para que o contorno nunca apareça no dorso.
    i = np.arange((K-1)*nl)
    j = i + 1 - nl * ((i+1)%nl == 0)
    T = np.vstack([np.stack([i,j,i+nl],1), np.stack([j,j+nl,i+nl],1)])
    for camada, (quantos, ini, fim, largura, altura) in enumerate(camadas):
        for idx in range(quantos):
            passo = 360. / quantos
            base = (idx + .5 * (camada%2) + rng.uniform(-.12,.12)) * passo - 180
            mao = -1 if (idx + 2*camada)%5 in (0,3) else 1
            if camada == 0: mao = -1 if idx in (4, 8, 13, 14, 18) else 1
            # O meridiano perde altura antes da ponta, que vira para o lado.
            dobra = s + .10*np.sin(np.pi*s)
            ang = ini + (fim + rng.uniform(-.095,.085) - ini)*dobra
            x = 1 - s
            curva = mao * (rng.uniform(.63,1.06)*np.sin(np.pi*x) - 1.03*x + .095*np.sin(2*np.pi*x))
            az = base + passo * curva
            if camada == 0:
                az = base + mao*passo * ((.62+.16*np.sin(idx*4))*np.sin(np.pi*x) - .23*x + .135*np.sin(2*np.pi*x))
            if camada in (1,2):
                az += mao*passo*.19*np.sin(np.pi*s)
            # A curva termina antes do polo. Cruzá-lo dobra a seção no alto da cabeça.
            if camada == 3: az = base + 68*s + mao*passo*.25*np.sin(np.pi*s)
            if camada >= 4: az = base + 65*s
            B = Bv(az)
            v = B + (TOPO_-B)*np.sin(np.maximum(0,ang))
            if camada == 0:
                z = B[-1] - rng.uniform(1,12)
                if abs(base)<40: z = 38 if idx==10 else rng.uniform(49,57)
                v = (1-dobra)*v[0] + dobra*z + (7+3*np.cos(idx))*suave(.75,1,s)
            elif camada <= 3:
                v += (6+3*np.cos(idx)) * suave(.70,1,s)
            a = np.radians(az)
            raio = _raio(az,v,Br)
            P = np.stack([raio*np.sin(a), v, -raio*np.cos(a)-7],1)
            N = np.array([_na_casca(p,Br)[1] for p in P])
            h = altura + rng.uniform(-1.4,1.5) + (2.6*(idx%2) if camada == 0 else 0.)
            elev = -3 + (h+3)*suave(0,.35,s) + 2.8*np.sin(np.pi*s)
            elev -= (h - (4 if camada==0 else 11))*suave(.80,1,s)
            P += elev[:,None]*N
            P[:,0] *= .961
            t = np.gradient(P,axis=0)
            t /= np.maximum(np.linalg.norm(t,axis=1)[:,None],1.e-8)
            l = np.cross(t,N)
            l /= np.maximum(np.linalg.norm(l,axis=1)[:,None],1.e-8)
            f = np.cross(l,t)
            ra = largura * rng.uniform(.86,1.12) * b.liga(((0,.06),(.22,.79),(.47,1),(.68,.75),(.84,.36),(.96,.085),(1,.013)),s)
            nn = np.cos(g)[None,:,None]*l[:,None] + .60*np.sin(g)[None,:,None]*f[:,None]
            # No lado de dentro da curva a largura da seção não pode ultrapassar
            # o plano da seção vizinha. O lado externo conserva todo o volume.
            dP = np.diff(P, axis=0)
            limite = np.broadcast_to(ra[:,None], (K,nl)).copy()
            for atual, vizinho, sinal in ((slice(1,None), slice(None,-1), -1),
                                         (slice(None,-1), slice(1,None), 1)):
                dist = np.sum(dP*t[vizinho], axis=1)[:,None]
                avanco = sinal*np.sum(nn[atual]*t[vizinho,None], axis=2)
                maximo = .86*dist/np.maximum(avanco,1e-6)
                limite[atual] = np.minimum(limite[atual],np.maximum(.01,maximo))
            Q = (P[:,None] + limite[:,:,None]*nn).reshape(-1,3)
            nf = np.cross(Q[T[:,1]]-Q[T[:,0]], Q[T[:,2]]-Q[T[:,0]])
            tri = T if np.sum(nf*nn.reshape(-1,3)[T[:,0]])>0 else T[:,::-1]
            # O UV acompanha o fio. A faixa de brilho atravessa cada cacho um pouco de viés.
            costas = np.maximum(np.sin(g),0)[None]
            x = costas * (.48+.52*suave(.04,.29,s)[:,None]) * (1-.60*suave(.76,1,s)[:,None])
            centro = rng.uniform(.44,.63) + .11*np.cos(g)[None]
            brilho = np.exp(-((s[:,None]-centro)/.18)**2)
            y = .20 + .23*suave(.03,.35,s)[:,None] + rng.uniform(-.08,.08) + .04*camada
            y = y + (.27 if camada==0 else .34)*brilho*costas - .18*suave(.67,1,s)[:,None]
            pecas.append((Q,tri,_uv_rampa(x.ravel(),y.ravel())))
    # A primeira volta nasce dentro da pele e a segunda encosta nela. A base e o topo
    # formam uma só superfície contínua, inclusive entre os cachos e olhando de baixo.
    na = 96
    al = np.linspace(-180, 180, na, endpoint=False)
    base = Bv(al)
    Q, tinta = [], []
    def anel(v, r, tom):
        Q.append(np.stack([r * np.sin(np.radians(al)), v, -r * np.cos(np.radians(al)) - 7], 1))
        tinta.append(_uv_rampa(np.full(na, tom), np.full(na, .22)))
    for h, d, tom in ((-3., -3.5, .24), (0., .95, .29), (4., 2.2, .36), (10., 3., .42)):
        anel(base + h, Br(al) + d, tom)
    for q in np.linspace(.06, .985, 11):
        v = base + 10 + (TOPO_ - base - 10) * np.sin(q * np.pi / 2)
        anel(v, _raio(al, v, Br) - 1.9, .44)
    ultimo = (len(Q) - 1) * na
    i = np.arange(ultimo)
    j = i + 1 - na * ((i + 1) % na == 0)
    t = np.arange(ultimo, ultimo + na)
    T = np.vstack([np.stack([i, j, i + na], 1), np.stack([j, j + na, i + na], 1),
                   np.stack([t, np.roll(t, -1), np.full(na, ultimo + na)], 1)])
    Q = np.vstack([*Q, [0., TOPO_, -7.]])
    tinta.append(_uv_rampa(np.array([.44]), np.array([.22])))
    pecas.append((Q, T[:, ::-1], np.vstack(tinta)))
    return pecas


def orelha_redonda(bm, mm, ros, oz):
    """A orelha tinha uma dúzia de quinas no contorno: mais pontos, e a média dos vizinhos as arredonda sem encolher."""
    import bmesh
    for alvo in (6., 4.):
        bm.verts.ensure_lookup_table(); bm.verts.index_update(); L = mm(np.array([v.co[:] for v in bm.verts])); w = _orelha(L) < 1.12; es = [e for e in bm.edges if e.calc_length() * 1000 > alvo and w[e.verts[0].index] and w[e.verts[1].index]]; bmesh.ops.subdivide_edges(bm, edges=es, cuts=1, use_grid_fill=True); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bm.verts.ensure_lookup_table(); bm.verts.index_update(); L = mm(np.array([v.co[:] for v in bm.verts])); n = len(L); w = suave(1.16, 1.0, _orelha(L)) * (L[:, 2] > -22); e = np.array([[a.index for a in x.verts] for x in bm.edges]); e = e[(w[e] > 0).any(1)]; ct = np.maximum(np.bincount(e.ravel(), minlength=n), 1); Q = L.copy(); lap = lambda X: np.stack([np.bincount(e[:, 0], X[e[:, 1], j], n) + np.bincount(e[:, 1], X[e[:, 0], j], n) for j in range(3)], 1) / ct[:, None] - X
    for _ in range(14): Q = Q + .55 * w[:, None] * lap(Q); Q = Q - .50 * w[:, None] * lap(Q)
    for i in np.where(w > 0)[0]: bm.verts[i].co = (Q[i, 0] / 1000 + ros.meio, Q[i, 2] / 1000, Q[i, 1] / 1000 + oz)
    # duas faces nas mesmas três pontas, uma de costas para a outra: dobra sem espessura, sem normal
    igual = {}; [igual.setdefault(frozenset(v.index for v in f.verts), []).append(f) for f in bm.faces]; dup = [f for g in igual.values() if len(g) > 1 for f in g]; bmesh.ops.delete(bm, geom=dup, context='FACES')
    print('[feicao] orelhas', int((w > 0).sum()), 'pontos, até', round(float(np.linalg.norm(Q - L, axis=1).max()), 1), 'mm')


# ------------------------------------------------------------------------------------------------ barba
CIMA = ((0,-51), (4,-49), (12,-50), (23,-53), (34,-59), (38,-70), (40,-74), (45,-72), (52,-63),(59,-51),(65,-37),(73,-24),(82,-10),(110,-10),(110,-165),(0,-165))
VAO = ((0,-57), (7,-56), (17,-58), (29,-61), (34,-66), (32,-78), (25,-89), (17,-93), (7,-92), (4,-87), (7,-81), (0,-80))


def dentro(u, v, pol):
    """Distância com sinal (positiva dentro) ao polígono do lado direito, espelhado."""
    from mor_face_pinta import curva
    p = np.array(pol, float); u = np.abs(u); D = np.full(u.shape, 1e9); I = np.zeros(u.shape, bool); p = np.concatenate([p, [(-6, p[-1][1]), (-6, p[0][1])]])
    for a, c in zip(p, np.roll(p, -1, 0)):
        e = c - a; t = np.clip(((u - a[0]) * e[0] + (v - a[1]) * e[1]) / (e @ e + 1e-9), 0, 1); d = np.hypot(u - a[0] - t * e[0], v - a[1] - t * e[1]); D = np.minimum(D, d) if a[0] > -5 or c[0] > -5 else D
        I ^= ((a[1] > v) != (c[1] > v)) & (u < (c[0] - a[0]) * (v - a[1]) / (e[1] if abs(e[1]) > 1e-9 else 1e-9) + a[0])
    return np.where(I, D, -D)


def redonda(M, pol, s):
    """O mesmo, com os cantos amaciados."""
    return M.le(borra(dentro(M.u[::4, ::4], M.v[::4, ::4], pol), s / (M.p * 4)), M.u, M.v) if False else _amplia(borra(np.clip(dentro(M.u[::4, ::4], M.v[::4, ::4], pol), -12, 12), s / (M.p * 4)), M)


def _amplia(a, M):
    from mor_face import Mapa
    m = Mapa(M.p * 4, M.u0 - M.p * 1.5, M.u0 - M.p * 1.5 + a.shape[1] * M.p * 4, M.v0 - M.p * 1.5, M.v0 - M.p * 1.5 + a.shape[0] * M.p * 4); return m.le(a, M.u, M.v)


S0, Y0 = 1.55, -22.          # de lado a barba se mede em volta da cabeça: s = graus x S0 (mm), 0 na frente
CIMA_S = ((-9, -70), (0, -60), (11, -50), (24, -38), (36, -23.5), (43.5, -6), (47, 14), (49, 60), (74, 60), (73, 20), (69, -2), (64.8, -18), (62.6, -32), (64.4, -44), (67.4, -56), (67.4, -68), (62, -81), (46, -95), (27, -106), (0, -118), (-40, -200), (-60, -200), (-60, -80), (-22, -78))        # zero de s aqui é o ponto (54, -55) da borda da bochecha


class _Plano:
    """O que fios() pede de um quadriculado: só as coordenadas."""
    def __init__(self, u, v): self.u, self.v = u, v


def pelos(u, v, y):
    """Quanto há de barba (0..1), o fio e o fundo escuro em cada ponto da pele: a mesma conta na face, dos lados e por baixo do queixo."""
    from mor_face_pinta import fios, curva
    tudo = (slice(None),) * u.ndim; a = np.abs(u); s = np.degrees(np.arctan2(a, -(y - Y0))) * S0; so = FORMA_LISA['s0']; ds = s - so
    # as duas medidas da mesma borda: de frente em u, de lado em s
    p = np.array(CIMA_S, float); p = curva(np.concatenate([p, p[:1]]), 240); cs = _dist(ds, v, p) if u.ndim < 2 else _amplia(_dist(ds[::4, ::4], v[::4, ::4], p), FORMA_LISA['Mt']); cf = FORMA_LISA['c_frente'](u, v); w = suave(50, 58, a) if u.ndim < 2 or True else 0
    baixo = np.interp(y, (-112, -104, -96, -88, -75, -54, -40, -33, -28, -24, -16), (-240, -200, -150, -135, -124, -109, -97, -89, -81, -69, -47)); mole = 1 + 3.0 * suave(-62, -92, y) * suave(-100, -112, v); alto = suave(-34, 12, v) * w; c = np.minimum((cf * (1 - w) + cs * w) / (1 + 1.6 * alto), (v - baixo) * .8 / mole) - 99 * suave(-12, -6, y)
    P1, P2 = _Plano(u, v), _Plano(np.sign(u) * s, v); f1 = fios(P1, tudo, 11, 90, 1.9, .20); f2 = np.where(u > 0, fios(P1, tudo, 12, 72, 1.6, .18), fios(P1, tudo, 12, 108, 1.6, .18)); g2 = np.where(u > 0, fios(P2, tudo, 14, 66, 2.2, .24), fios(P2, tudo, 14, 114, 2.2, .24)); fi = .55 * f1 * (1 - w) + (.6 * f2 * (1 - w) + 1.0 * g2 * w)
    vao = FORMA_LISA['vao'](u, v) * (1 - w) - 9 * w; q = suave(-.45 - 1.4 * alto, .65 + 2.6 * alto, c + .56 * fi + .28 * np.sin(.95 * a + v*.3)) * suave(.5, -.5, vao - .36 * fi)
    forca = .97 - .42 * alto - .22 * suave(8, 34, v) * w; fundo = suave(-82, -118, v); m = np.clip(q * (forca + (.01 + .05 * alto) * fi), 0, .97); raspado = suave(-6, 44, v) * suave(-68, -46, y) * suave(44, 12, y) * w; m = np.maximum(m, np.clip(raspado * (.52 + .03 * fi), 0, .9))        # e o lado da cabeça é raspado curto: a costeleta some nele
    # Degradê dos fios rente à pele entre a costeleta e os cachos. Em perfil,
    # a costeleta antiga terminava numa faixa de pele clara sob a cabeleira.
    costeleta = suave(-14, 14, v) * suave(38, 29, v) * suave(20, 5, np.abs(ds - 54))
    curto = suave(-67, -41, y) * suave(44, 22, y) * suave(0, 38, v) * w
    m = np.maximum(m, np.clip((.62 * costeleta + .94 * curto) * (1 + .16 * fi), 0, .96))
    tom = np.array((.123, .087, .079)) * (1 - fundo)[..., None] + np.array((.091, .067, .062)) * fundo[..., None]; return m, tom * (1 + .55 * suave(.0, .86, fi) * (1 - .32 * fundo) + .10*np.sin(.66*a + .2*v))[..., None]


def _dist(u, v, p):
    """Distância com sinal a um polígono fechado (positiva dentro)."""
    D = np.full(u.shape, 1e9); I = np.zeros(u.shape, bool)
    for a, c in zip(p[:-1], p[1:]):
        e = c - a; t = np.clip(((u - a[0]) * e[0] + (v - a[1]) * e[1]) / (e @ e + 1e-9), 0, 1); D = np.minimum(D, np.hypot(u - a[0] - t * e[0], v - a[1] - t * e[1])); I ^= ((a[1] > v) != (c[1] > v)) & (u < (c[0] - a[0]) * (v - a[1]) / (e[1] if abs(e[1]) > 1e-9 else 1e-9) + a[0])
    return np.where(I, D, -D)


def barba(T, ros):
    M = T.M; Mh, Hh = FORMA_LISA['H']; c, vao = redonda(M, CIMA, .7), redonda(M, VAO, 1.7); FORMA_LISA.update(c_frente=lambda u, v: M.le(c, u, v), vao=lambda u, v: M.le(vao, u, v), s0=float(np.degrees(np.arctan2(54., -(Mh.le(Hh, 54., -55.) - Y0))) * S0)); print('[feicao] barba: s0', round(FORMA_LISA['s0'], 1))
    FORMA_LISA['Mt'] = M; m, tom = pelos(M.u, M.v, Mh.le(Hh, M.u, M.v)); T.C[:] = T.C * (1 - m[..., None]) + tom * m[..., None]


SOB = ((14.8,12.1),(21,14.1),(32,17.5),(43,20.6),(50,21.6),(57,20.2),(65,16.2))
SOB_LARG = ((0,3.5),(.08,7.6),(.32,8.3),(.58,8.5),(.69,8.3),(.81,5.5),(1,.12))


def _sob(n=110): from mor_face_pinta import curva; p = curva(SOB, n); s_ = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]; return p, s_, b.liga(SOB_LARG, s_ / s_[-1]) / 2


def sob_baixo(a):
    """A borda de baixo da sobrancelha em cada distância a do meio: é logo abaixo dela que a pele começa a andar."""
    p, _, w = _sob(); g = np.linspace(0, 2 * np.pi, 60)[None]; x, z = (p[:, :1] + w[:, None] * np.cos(g)).ravel(), (p[:, 1:] + w[:, None] * np.sin(g)).ravel(); q = np.arange(10, 67.); m = np.array([z[np.abs(x - k) < 1.2].min() if (np.abs(x - k) < 1.2).any() else np.nan for k in q]); k = np.isfinite(m); return np.interp(a, q[k], m[k])


def sobrancelha(T):
    """Uma peça só, como na arte: cheia, de contorno limpo, ponta de dentro redonda e a de fora em lâmina; os fios só aparecem por dentro e mal mordem a borda."""
    from mor_face_pinta import borra
    cor = np.array((.112, .078, .064)); p, s_, w = _sob(); comp = s_[-1]
    R = np.random.RandomState(8).rand(256, 256); R = borra(np.tile(R, (1, 1)), .7); R = (R - R.mean()) / R.std()
    def ruido(x, z): i, j = np.floor(x).astype(int), np.floor(z).astype(int); f, g = x - i, z - j; f, g = f * f * (3 - 2 * f), g * g * (3 - 2 * g); r = lambda a, c: R[a % 256, c % 256]; return (r(i, j) * (1 - f) + r(i + 1, j) * f) * (1 - g) + (r(i, j + 1) * (1 - f) + r(i + 1, j + 1) * f) * g
    for lado in (1, -1):
        s = T.janela(*sorted((lado * 4, lado * 72)), 0, 34); u, v = T.M.u[s] * lado, T.M.v[s]; d = np.full(u.shape, 99.); ao = np.zeros(u.shape); per = np.zeros(u.shape)
        for i in range(len(p) - 1):
            e = p[i + 1] - p[i]; L = np.hypot(*e); t = np.clip(((u - p[i, 0]) * e[0] + (v - p[i, 1]) * e[1]) / (L * L), 0, 1); x = np.hypot(u - p[i, 0] - t * e[0], v - p[i, 1] - t * e[1]) - (w[i] + (w[i + 1] - w[i]) * t); k = x < d; d = np.where(k, x, d); ao = np.where(k, s_[i] + t * L, ao); per = np.where(k, ((v - p[i, 1]) * e[0] - (u - p[i, 0]) * e[1]) / L, per)
        q = np.clip(ao / comp, 0, 1); e = (p[4] - p[0]) / np.hypot(*(p[4] - p[0])); a0 = (u - p[0, 0]) * e[0] + (v - p[0, 1]) * e[1]; k = a0 < 0; per = np.where(k, (v - p[0, 1]) * e[0] - (u - p[0, 0]) * e[1], per); aof = np.where(k, a0, ao); th = np.radians(np.interp(q, (0, .15, .5, 1), (50, 38, 20, 8))); x = aof * np.sin(th) - per * np.cos(th); z = aof * np.cos(th) + per * np.sin(th); fi = .65 * ruido(x / .50, z / 6 + 20) + .45 * ruido(x / .27 + 40, z / 4)
        m = suave(.45, -.45, d + .26 * fi * np.where(per > 0, 1, .35)) * np.interp(ao, (0, 5), (.90, .97)); T.tinge(s, m, cor, False); T.C[s] *= (1 + .18 * fi * m)[..., None]


# ------------------------------------------------------------------------------------------------ pintura
def nariz(T):
    """Poucos traços: a sombra debaixo da ponta, um risco curto em cada narina e um lado do dorso."""
    T.risco(((11,9),(9,1),(10,-18),(14,-35)),(3,5,5,2),(.72,.51,.42),.52,2.6)
    T.mancha((0,-36),(5.8,3.1),(1.16,1.14,1.08),.87,dois=False)
    T.mancha((0,-18),(4.8,16),(1.07,1.07,1.06),.7,dois=False)
    T.risco(((0,-46),(4,-45),(10,-43),(16,-42)),(4.4,6.6,6.5,1.4),(.54,.32,.26),.88,1.2)
    T.risco(((4,-45),(7,-42.8),(10,-42.2),(13,-43.1)),(.4,1.65,1.72,.45),(.26,.13,.11),.98,.35)
    T.risco(((13,-43.6),(17,-41),(17,-37),(15,-32)),(.5,.75,.48,.1),(.40,.22,.18),.85,.46)


def desfaz(T, c, r, cor, forca):
    """Tira uma T.mancha já pintada: a mesma conta ao contrário."""
    for lado in (1, -1): d2 = ((T.M.u - c[0] * lado) / r[0]) ** 2 + ((T.M.v - c[1]) / r[1]) ** 2; k = (np.abs(T.M.u - c[0] * lado) < r[0] * 2.6) & (np.abs(T.M.v - c[1]) < r[1] * 2.6); m = np.where(k, forca * np.exp(-d2 * 1.4), 0)[..., None]; T.C[:] = T.C / (1 + (np.array(cor) - 1) * m)


def pinta(T, ros, g):
    ex = abs(ros.olhos[1][0] - ros.meio) * 1000
    # volumes: órbitas, raiz do nariz, cova da bochecha, maçãs, testa
    hw, hh = ros.hw * 1000, ros.hh * 1000
    # a sombra que mor_face_pinta.py põe na pálpebra ia até a sobrancelha, e esticava em placa quando ela sobe: sai, e entra uma curta, rente ao olho, onde a pele não anda
    for c, r, cor, f in (((ex - 2, hh * 1.5), (hw * 1.05, 5.0), (.88, .78, .78), .50), ((ex * .36, 6), (4.0, 9), (.88, .78, .78), .35)): desfaz(T, c, r, cor, f)
    T.risco([(ex + t * hw, hh * float(ros.cima(np.array([-t]))[0]) + 2.2 + d) for t, d in ((-.98, 1.2), (-.6, .4), (0, 0), (.6, .2), (1.0, .6))], (.8, 2.0, 2.4, 2.0, .8), (.84, .68, .62), .55, 2.0); T.mancha((14.0, 3), (3.6, 6.0), (.86, .74, .68), .32)
    T.mancha((ex + 9, -26), (13, 7), (1.05, .90, .84), .55)                                                  # calor na maçã do rosto
    T.risco(((70, -14), (63, -32), (55, -48), (48, -60)), (5, 12, 9, 3), (.90, .80, .75), .18, 7.0)
    # Sombra curta de contato na testa seguindo a implantação arredondada.
    T.risco(((0, 53), (23, 55), (44, 55), (58, 53), (70, 48)), (6, 6, 6, 7, 8), (.76, .59, .54), .60, 3.)
    # Planos da órbita e das maçãs com sombra curta no canto lacrimal.
    T.risco(((11,9),(19,8),(35,11),(51,10),(59,5)),(2,8,6,5,1),(.65,.44,.38),.63,2.4)
    T.risco(((19,3),(30,9),(42,10),(53,7)),(.25,.95,1.15,.25),(.52,.30,.23),.72,.54)
    T.risco(((24,-7),(37,-10),(51,-8)),(.4,3,.5),(.77,.54,.46),.65,1.)
    T.risco(((70,22),(68,-19),(57,-37),(50,-59)),(7,12,11,1),(.89,.76,.69),.53,4.5)
    T.risco(((0,-75),(8,-75),(15,-73)),(4,3,1),(.61,.40,.32),.7,1.2)
    T.mancha((6,-69),(7,1.3),(1.14,1.21,1.18),.84)
    barba(T, ros); nariz(T)
    sobrancelha(T)
    C = .5 * (T.C + T.C[:, ::-1]); M = T.M; FORMA_LISA.update(C_face=np.clip(C, 0, 1), Mt=M, centro=(ros.meio, (ros.olhos[0][1] + ros.olhos[1][1]) / 2)); ros._pele = lambda *a: lambda x, z: M.le(C, (np.asarray(x) - ros.meio) * 1000, (np.asarray(z) - (ros.olhos[0][1] + ros.olhos[1][1]) / 2) * 1000)      # embaixo dos olhos, a pele já com a sombra da órbita


import mor_face, mor_face_pinta as FP, reparos.jorge
from mor_face import LADO
_pinta_antes, _recorta_antes = FP.pinta, mor_face.recorta


def _orelha_pintada(y, v, sg, pele):
    """A orelha vista de lado: o tom do rosto, a concha na sombra e três traços limpos."""
    from mor_face_pinta import curva, Tela
    t = Tela(pele.copy()[None], _Plano(y[None], v[None])); t.janela = lambda *a: (slice(None), slice(None)); r = lambda pts, larg, cor, f, macio: t.risco(pts, larg, cor, f, macio, True, False); m = lambda c, rr, cor, f: t.mancha(c, rr, cor, f, True, False); L = (.36, .19, .13); S = (.64, .43, .35)
    m((-1, -12), (10, 15), (.59,.34,.24), .86); m((-4, -17), (5, 9), (.62, .45, .40), .75); m((4, 2), (9, 4.5), S, .45); m((-11, -45), (8, 6), (1.05, 1.04, 1.03), .6)
    r(((-9, -7), (-7.5, 1), (-1, 6.0), (7, 6.6), (14.5, 2.6), (18.2, -5.5), (16.6, -15), (10.5, -25), (3.6, -33.5)), (.8, 1.7, 2.0, 1.9, 1.8, 1.9, 1.8, 1.3, .5), L, .80, .95)
    r(((3.5, -1.5), (9.0, -6.0), (9.4, -13.5), (4.6, -23.5), (-2.0, -29.5), (-7.6, -28.8)), (.5, 1.5, 1.8, 1.8, 1.6, .5), L, .68, .95); r(((-10.4, -10.5), (-7.4, -16.0), (-8.6, -22.5), (-11.4, -25.0)), (.6, 1.6, 1.6, .5), L, .66, .95)
    r(((-10,-6),(-4,-11),(-6,-19),(-10,-23)),(1.2,5,4,1),(.50,.25,.17),.8,.9)
    r(((0,-3),(6,-7),(6,-13),(1,-24)),(1,3.4,3.5,.8),(1.23,1.17,1.13),.85,.95)
    return t.C[0]


def _barba_por_cima(o, px, texels):
    """Dos lados e por baixo do queixo: a orelha no tom do rosto e a barba com a mesma conta da de frente, subindo em costeleta até o degradê do cabelo."""
    reparos.jorge.BARBA = ((50, 400), (51, 400), (51, 401)); px = _lado_antes(o, px, texels); M = FORMA_LISA['Mt']; k = (suave(60, 50, np.abs(M.u)) * suave(-62, -68, M.v) * suave(-158, -150, M.v))[..., None]; px[:, LADO:, :3] = px[:, LADO:, :3] * (1 - k) + FORMA_LISA['C_face'] * k
    H, W = px.shape[:2]; me = o.data; F = np.array([p.vertices[:] for p in me.polygons]); P = np.array([v.co[:] for v in me.vertices]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); meio, oz = FORMA_LISA['centro']; L = np.stack([(P[:, 0] - meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000], 1); C = L[F].mean(1); n = np.cross(L[F[:, 1]] - L[F[:, 0]], L[F[:, 2]] - L[F[:, 0]]); n = n / (np.linalg.norm(n, axis=1)[:, None] + 1e-9)
    f = np.where((uv[:, :, 0].max(1) < .5) & (C[:, 1] < 70) & (C[:, 1] > -160) & (np.abs(C[:, 0]) < 104) & (C[:, 2] < 45))[0]; R = reparos.jorge.raster(o, W, H, f, .6); R = R[np.argsort(R[:, 6])]; ij = R[:, 0].astype(int) * W + R[:, 1].astype(int); _, q = np.unique(ij[::-1], return_index=True); R = R[len(R) - 1 - q]; i, j = R[:, 0].astype(int), R[:, 1].astype(int); u, y, v = (R[:, 2] - meio) * 1000, R[:, 3] * 1000, (R[:, 4] - oz) * 1000; c = px[i, j, :3].astype(float); e = _orelha(np.stack([u, v, y], 1)); quente = c[:, 0] > 1.10 * c[:, 2]
    anel = (e > 1.35) & (e < 1.8) & (y < 0) & (v < 12) & quente; tom = np.median(c[anel], 0); print('[feicao] pele junto da orelha', tom.round(3)); lado = R[:, 5].astype(int); fora = suave(-.10, .30, n[lado, 0] * np.sign(u) * np.sign((n[(np.abs(C[:, 0]) > 60) & (np.abs(C[:, 2]) < 60)] * np.sign(C[(np.abs(C[:, 0]) > 60) & (np.abs(C[:, 2]) < 60)])).sum(0)[0]))
    lisa = tom * np.ones((len(u), 1)); desenho_ = lisa.copy(); q = e < 1.2; desenho_[q] = _orelha_pintada(y[q], v[q], np.sign(u[q]), lisa[q]); kq = suave(-15.5, -12.5, y)[:, None]; desenho_ = lisa * (1 - kq) + desenho_ * kq; ore = lisa * (1 - .16 * (1 - fora))[:, None] * (1 - fora[:, None]) + desenho_ * fora[:, None]; k = (suave(1.62, 1.36, e) * suave(36, 24, v))[:, None]; dentro_ = suave(1.16, 1.06, e)[:, None]; c = c * (1 - k) + (lisa * (1 - dentro_) + ore * dentro_) * k
    m, t = pelos(u, v, y); lob = suave(-34, -46, v); m = m * suave(1.10 - .08 * lob, 1.22 - .10 * lob, e) * np.clip(quente + 1. * (v > -110) * (v < 60), 0, 1); m = np.where((v < -112) & ~quente, 0, m); novo = c * (1 - m)[:, None] + t * m[:, None]; k = (novo.sum(1) > c.sum(1))[:, None] * suave(-20, 0, v)[:, None]; c = novo * (1 - k) + c * k; px[i, j, :3] = np.clip(c, 0, 1)        # onde o degradê do cabelo já é mais escuro, vale ele
    # à frente da orelha há faces miúdas que dividem o mesmo pedaço da textura com outras, e ali saía um cisco de outra cor: a pele lisa de lá usa um ponto só da pintura
    g = f[(L[F[f], 2].min(1) > -46) & (L[F[f], 2].max(1) < -12.5) & (C[f, 1] < 0) & (C[f, 1] > -60) & (np.abs(C[f, 0]) > 50)]; mc = np.max([pelos(L[F[g, a], 0], L[F[g, a], 1], L[F[g, a], 2])[0] * suave(1.10, 1.22, _orelha(L[F[g, a]])) for a in range(3)], 0); ruim = g[mc < .10]; dados = me.uv_layers[0].data; cu = uv[ruim].mean(1); ci, cj = np.clip((cu[:, 1] * H).astype(int), 3, H - 4), np.clip((cu[:, 0] * W).astype(int), 3, W - 4)
    viz = np.array([px[a - 3:a + 4, d - 3:d + 4, :3].reshape(-1, 3) for a, d in zip(ci, cj)]); bom = int(np.argmin(np.abs(viz - tom).sum(2).max(1))); [setattr(dados[l], 'uv', cu[bom]) for a in ruim for l in me.polygons[int(a)].loop_indices]
    print('[feicao] ciscos de textura', len(ruim))
    # a pálpebra que sobe no riso tem a cor da pele logo abaixo do olho (o shader ainda a clareia um pouco): sem placa de outra cor
    ros = FORMA_LISA['ros']; g = np.linspace(-9, 9, 19); C_ = px[:, LADO:, :3]; q = np.concatenate([M.le(C_, lado * (36.4 + g), -ros.hh * 1000 * .95 - 3.4 + .012 * g ** 2) for lado in (1, -1)]); cima_ = np.concatenate([M.le(C_, lado * (36.4 + g), 33. - .012 * g ** 2) for lado in (1, -1)]); ros.tom = .45 * np.median(q, 0) / (1.03, 1.045, 1.05) + .55 * np.median(cima_, 0); print('[feicao] pálpebra', ros.tom.round(3), 'embaixo', np.median(q, 0).round(3), 'em cima', np.median(cima_, 0).round(3))        # e a da borda de cima: fechada, não faz placa; ros.g['risco'] = 2.2; return px


def _limpa(P, F, uv, ros):
    """Para o recorte e para a cor de partida, a frente da cabeça é toda pele: olho, sobrancelha, barba e riscos de antes não mandam em mais nada."""
    L = np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - (ros.olhos[0][1] + ros.olhos[1][1]) / 2) * 1000, P[:, 1] * 1000], 1); az, el, r = _dir(L); k = (np.abs(r - FORMA_LISA['M'].le(FORMA_LISA['C'], az, el)) < 2.5) & (L[:, 2] < -20) & (L[:, 1] < 72) & (_orelha(L) > 1.4); u = uv.copy(); u[k[F].all(1)] = FORMA_LISA['uv']; return u


def _recorta(P, F, uv, px, ros):
    rec = _recorta_antes(P, F, _limpa(P, F, uv, ros), px, ros); rec['cor'] = FP.le_img(px, uv.reshape(-1, 3, 2) * .8 + uv.mean(1, keepdims=True) * .2).mean(1); rec['cor'][uv.reshape(-1, 3, 2)[:, :, 0].min(1) > .999] = 1.; return rec        # o cacho novo passa na frente da testa: não é sobra


def _sem_beirada(rec, F, uv, px, ros):
    """mor_face_pinta.py mistura a pintura antiga na beirada da face, para casar com a pele de lado. A do Jorge é toda refeita em volta: só a nova vale, sem mancha na emenda."""
    _, M, med = _pinta_antes(rec, F, np.broadcast_to(FORMA_LISA['uv'], uv.shape), px, ros); FORMA_LISA['C_face'][:RAMPA + 24, :RAMPA + 24] = rampa(); return FORMA_LISA['C_face'], M, med


_lado_antes = reparos.jorge.pinta
FP.pinta, mor_face.recorta, reparos.jorge.pinta = _sem_beirada, _recorta, _barba_por_cima        # vale só nesta montagem: cada pessoa é montada num processo


def mexe_sobrancelha(o, ros, nome, sobe, junta=0., meio=0., lado=0, soma=False):
    """Como base.move_sobrancelha, com a borda de baixo da sobrancelha (que aqui encosta no olho) andando junto: peça única, sem engordar nem fazer gancho."""
    (ud, vd), (uf, vf) = (12., 12.), (67., 16.); ex, hw, hh = abs(ros.olhos[1][0] - ros.meio) * 1000, ros.hw * 1000, ros.hh * 1000
    x = np.arange(0, 90., .5); t = (ex - x) / hw; cil = np.where(np.abs(t) < .97, hh * ros.cima(np.clip(t, -.97, .97)) + np.interp(t, (-1, -.6, 0, .6, 1), (3.0, 5.2, 4.8, 3.6, 2.2)), np.where(t > 0, 1.2, 4.6)); cil = np.convolve(np.pad(np.max([np.roll(cil, k) for k in range(-3, 4)], 0), 4, 'edge'), np.ones(9) / 9, 'valid'); fim_ = np.maximum(sob_baixo(x) - .7, cil + 1.8)
    def anda(u, v, y):
        a = np.abs(u); q = np.clip((a - ud) / (uf - ud), 0, 1); w = suave(np.interp(a, x, cil), np.interp(a, x, fim_), v) * suave(66, 29, v) * suave(uf + 17, uf + 2, a) * (.45 + .55 * suave(0, ud - 2, a))
        if lado: w = w * suave(-3, 5, u * lado)
        du, dv = -np.sign(u) * junta * (1 - q) * w * suave(1, 7, a), (sobe[0] * (1 - q) + sobe[1] * q + meio * 4 * q * (1 - q)) * w; M, H = FORMA_LISA['Mt_'], FORMA_LISA['Hf']; return du, dv, M.le(H, u + du, v + dv) - M.le(H, u, v)        # desliza sobre a testa, sem estufar
    # base.forma só mexe até 38 mm acima dos olhos, e a testa rasgava ali: aqui anda toda a pele nova, menos cabelo e cacho
    me = o.data
    if nome not in me.shape_keys.key_blocks: o.shape_key_add(name=nome, from_mix=False)
    K = me.shape_keys.key_blocks; n = len(me.vertices); X = np.zeros(n * 3, np.float32); K['base'].data.foreach_get('co', X); P = X.reshape(-1, 3).astype(float); vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); uv = np.zeros(len(vi) * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); r_ = (RAMPA + 24) / LADO
    pode = np.zeros(n, bool); pode[vi[(uv[:, 0] > .5) & ~((uv[:, 0] < .5 + r_ / 2) & (uv[:, 1] < r_))]] = True; L = np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000, P[:, 1] * 1000], 1); D = np.stack(anda(*L.T), 1) * pode[:, None]; k = K[nome]; Q = P
    if soma: k.data.foreach_get('co', X); Q = X.reshape(-1, 3).astype(float)
    k.data.foreach_set('co', (Q + D[:, [0, 2, 1]] / 1000).astype(np.float32).ravel()); me.update(); print('[feicao] forma', nome, 'até', round(float(np.linalg.norm(D, axis=1).max()), 1), 'mm')


def _pontos(cont, ros, passo=2.4):
    """Mais pontos na borda de baixo e na ponta de dentro da sobrancelha: ali a pele estica quando ela sobe, e em triângulos grandes a borda saía em dentes."""
    q = _pontos_antes(cont, ros, passo); a = np.abs(q[:, 0]); faixa = lambda a, v, f=0.: (a < 67 + f) & ((v - sob_baixo(a) < 3.2 + f) & (v - sob_baixo(a) > -7.5 - f) & (v > 1.5 - f) | ((a < 21 + f) & (v > -1 - f) & (v < 19 + f))); fica = q[~faixa(a, q[:, 1])]; p = 1.3; L = []
    for i, v in enumerate(np.arange(-4, 34, p * .87)): u = np.arange(0 if i % 2 == 0 else p / 2, 72, p); L += [np.stack([u, np.full(len(u), v)], 1), np.stack([-u[u > 0], np.full((u > 0).sum(), v)], 1)]
    n = np.concatenate(L); n = n[faixa(np.abs(n[:, 0]), n[:, 1])]; perto = lambda A, B: np.sqrt(((A[:, None] - B[None]) ** 2).sum(2)).min(1); n = n[(perto(n, q) < 2.) & (perto(n, fica) > .8)]; print('[feicao] sobrancelha: pontos', len(q), '->', len(fica) + len(n)); return np.concatenate([fica, n])


_pontos_antes = mor_face.pontos; mor_face.pontos = _pontos


def redondo(cx, bw, lin):
    """O 'o': com bico .7 e a boca aberta a abertura é oval. A fala abre em parábola, com pontas; aqui cada coluna da boca anda para o lugar que ela ocupa numa
    elipse de meia largura W, os cantos entram, os dois lábios sobem juntos no meio e ficam mais cheios."""
    W, PESO, SOBE = 14.5, .7, 3.6
    def anda(u, v, y):
        t = (u - cx) / bw; a = np.minimum(np.abs(t), 1); f = v - lin(u); s = np.sqrt(np.clip(1 - np.clip(1 - a * a, 0, 1) ** 2.2, 0, 1)); quer = W * (.50 * s + .50 * a); dx = (quer - a * bw) / PESO * suave(52, 0, (np.abs(t) - 1) * bw) * np.where(f > 0, np.exp(-(f / 11.) ** 2), np.exp(-np.abs(f / 17.) ** 3))
        p = np.clip(1 - a * a, 0, 1) ** 1.1; lon = suave(1.0, .9, np.abs(t)); perto = np.exp(-(f / np.where(f > 0, 13., 9.)) ** 2); nivel = -(lin(cx + np.clip(t, -1, 1) * bw) - lin(cx) + 1.0 * a ** 2) * np.exp(-(f / 12) ** 2) * suave(1.7, 1.0, np.abs(t))
        return np.sign(t) * dx, SOBE * p * perto * lon + nivel, -3.8 * np.exp(-(t / .95) ** 2) * np.exp(-(f / 12) ** 2)
    return anda


def formas(o, ros, cab):
    """A testa em repouso já é franzida: quem sorri, se espanta ou sofre a abre, com a sobrancelha inteira girando."""
    for nome, lado in (('testaE', -1), ('testaD', 1)): mexe_sobrancelha(o, ros, nome, (13.0, 7.4), meio=1.4, lado=lado)
    mexe_sobrancelha(o, ros, 'franze', (-4.6, 2.0), junta=2.0, meio=.6); mexe_sobrancelha(o, ros, 'aflige', (8.6, -4.6), junta=1.0, meio=-1.8)
    mexe_sobrancelha(o, ros, 'sorriso', (4.4, 1.0), meio=1.6, soma=True); mexe_sobrancelha(o, ros, 'fala', (1.6, .8), meio=.4, soma=True)
    # o sorriso num arco só, de canto a canto: a linha em repouso tem ondas e cantos baixos, e aberta parecia careta
    cx, bw, lin = b.boca_mm(ros); bz = float(lin(0))
    def arco(u, v, y):
        t = (u - cx) / bw; a = np.minimum(np.abs(t), 1); f = v - lin(u); g = np.exp(-(f / 11) ** 2) * suave(1.55, 1.0, np.abs(t)) * suave(-70, -85, y); quer = bz - 1.2 + 8.8 * a ** 2.0; tem = lin(cx + np.clip(t, -1, 1) * bw) + 5.2 * ros.esc * a ** 1.7; return np.sign(t) * 1.6 * a ** 2 * g, (quer - tem) * g, 0
    b.forma(o, ros, 'sorriso', arco, True)
    # a boca abre mais: surpresa e fala mal passavam de uma fresta
    K = o.data.shape_keys.key_blocks; X, Y = (np.zeros(len(o.data.vertices) * 3, np.float32) for _ in range(2)); K['base'].data.foreach_get('co', X); K['fala'].data.foreach_get('co', Y); abaixo = np.repeat(X[2::3] < ros.origem[1] - .030, 3); Y[abaixo] = X[abaixo] + 1.95 * (Y - X)[abaixo]; K['fala'].data.foreach_set('co', Y); D = (Y - X).reshape(-1, 3) * abaixo.reshape(-1, 3)
    b.forma(o, ros, 'bico', redondo(cx, bw, lin)); Z = np.zeros_like(X); K['bico'].data.foreach_get('co', Z); K['bico'].data.foreach_set('co', Z + (.24 * D).ravel().astype(np.float32)); ros.esc *= 1.95


def termina(o, ros, cab):
    """Luz contínua do maxilar ao pescoço: na emenda cada malha tinha a sua normal, e a sombra acabava em degrau no queixo e atrás do maxilar."""
    import bpy
    b.alisa(o, ros, lambda u, v, y: suave(1.75, 1.5, _orelha(np.stack([u, v, y], 1))) * suave(-11, -15, y) * suave(-42, -34, y) * (np.abs(u) > 52), 30, .5, .9)        # a prega onde a orelha nasce
    # a orelha era comprida e acabava em ponta: a metade de baixo sobe, e o conjunto fica um pouco menor
    me = o.data; K = me.shape_keys.key_blocks; X = np.zeros(len(me.vertices) * 3, np.float32); K['base'].data.foreach_get('co', X); Q = X.reshape(-1, 3).astype(float); L = np.stack([(Q[:, 0] - ros.meio) * 1000, (Q[:, 2] - ros.origem[1]) * 1000, Q[:, 1] * 1000], 1); w = suave(1.55, 1.02, _orelha(L)) * suave(-24, -14, L[:, 2]); D = np.zeros_like(Q); D[:, 2] = w * (.29 * np.clip(-14 - L[:, 1], 0, 40) - .10 * np.clip(L[:, 1] + 14, 0, 40)) / 1000; D[:, 1] = -w * .30 * np.clip(-22 - L[:, 1], 0, 40) / 1000 * suave(-10, 14, L[:, 2])
    # Curva única entre as duas quinas da barba. A ponta do queixo era plana de frente.
    queixo = suave(-72, -96, L[:, 1]) * suave(-133, -111, L[:, 1]) * suave(-38, -90, L[:, 2])
    D[:, 2] += .0017 * queixo * (suave(0, 30, np.abs(L[:, 0])) - .65)
    # O ângulo da mandíbula segue até o mento sem a reentrância entre os dois.
    u, v, y = L.T
    D[:,2] -= .0052*np.exp(-((np.abs(u)-35)/16)**2)*suave(-77,-98,v)*suave(-130,-109,v)*suave(-25,-64,y)
    D[:,2] += w * .00015*(v+7)*suave(30,9,v)*suave(-70,-42,v)
    # Orelha esculpida e volume de barba solidário à mandíbula em todas as formas.
    concha = np.exp(-((y+1)/9)**2 - ((v+14)/16)**2)
    helix = np.exp(-((np.hypot((y-3)/16,(v+15)/26)-.86)/.16)**2)
    D[:,0] += np.sign(u)*w*(.0016*helix - .0036*concha)
    D[:,1] += .0016*queixo
    D[:,2] -= .0035*queixo
    D[:,0] += np.sign(u)*.0011*suave(25,53,np.abs(u))*suave(-40,-75,v)*suave(-122,-97,v)*suave(2,-40,y)
    # Medidas da vista frontal em mm a partir da linha dos olhos. Só as laterais
    # afinam. A região das pálpebras e da boca continua nas coordenadas do rig.
    lateral = suave(49,81,np.abs(u))
    estreita = np.interp(v, (-58,-40,-22,-5,14,38,54,79,106,129,149,166),
                            (0,1.4,1.2,2.9,3.1,3.2,3.2,1.5,1.7,.1,2.7,3.3))
    ponta = suave(-80,-94,v)*suave(-130,-113,v)*suave(7,27,np.abs(u))*suave(-34,-79,y)
    D[:,0] -= np.sign(u)*.001*(lateral*estreita + 1.5*ponta)
    # As mechas acima das têmporas caem mais para a esquerda.
    D[:,0] -= .0036*suave(51,75,v)*suave(171,126,v)
    assert np.max(np.linalg.norm(D,axis=1)) < .02, "Deslocamento facial acima de 20 mm"
    for k in K: k.data.foreach_get('co', X); k.data.foreach_set('co', (X.reshape(-1, 3) + D).astype(np.float32).ravel())
    me.vertices.foreach_set('co', (Q + D).astype(np.float32).ravel()); me.update(); P = np.array([v.co[:] for v in K['base'].data]); nv = len(P); L = np.stack([(P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000, P[:, 1] * 1000], 1); u, v, y = L.T
    F = np.array([p.vertices[:] for p in me.polygons]); vi = F.ravel(); im = [i for i in bpy.data.images if i.name.endswith('_cor')][-1]; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); i = np.clip((uv * (W, H)).astype(int), 0, (W - 1, H - 1)); ct = np.maximum(np.bincount(vi, minlength=nv), 1); cor = np.stack([np.bincount(vi, px[i[:, 1], i[:, 0], k], nv) / ct for k in range(3)], 1)
    pele = (cor[:, 0] > 1.18 * cor[:, 2]) & (np.hypot(u, y - 12) < 135); k = suave(-58, -76, v) * suave(-172, -150, v) * suave(60, 38, y) * suave(1.0, 1.12, _orelha(L)) * np.maximum(suave(-96, -106, v), suave(38, 50, np.abs(u))) * pele; k = np.maximum(k, suave(-38, -54, v) * suave(-120, -100, v) * suave(-40, -26, y) * suave(60, 38, y) * suave(1.0, 1.08, _orelha(L)) * (np.abs(u) > 50) * pele)
    perto = (np.abs(u) > 50) & (y > -46) & (y < -10) & (v < 14) & (v > -62); k = np.maximum(k, perto * suave(-46, -38, y) * suave(-10, -14, y) * suave(14, 6, v)); pele = pele | perto
    vies = suave(20, 38, np.abs(u)) * suave(-8, -84, v) * suave(-130, -112, v) * suave(-4, -30, y) * suave(1.15, 1.5, _orelha(L)) * pele
    costas = suave(8, 34, y) * suave(-172, -150, v) * suave(44, 26, v) * suave(1.02, 1.25, _orelha(L)) * pele; k = np.maximum(k, costas); f = np.where(pele & (v < 60) & (v > -182) & ((v < -48) | (y > -14) | perto | (vies > 0)) & ((_orelha(L) > 1.02) | perto))[0]; mand = suave(20, 36, np.abs(u)) * suave(-52, -68, v) * suave(-128, -112, v) * suave(-8, -26, y) * pele; k = np.maximum(np.maximum(k, mand), np.minimum(vies * 3, .9)); largo = 8.5 + 9.5 * np.maximum(costas, .8 * mand)[f]
    me.calc_normals_split(); N = np.zeros(len(vi) * 3, np.float32); me.loops.foreach_get('normal', N); N = N.reshape(-1, 3).astype(float); m = np.stack([np.bincount(vi, N[:, j], nv) for j in range(3)], 1); m /= np.linalg.norm(m, axis=1)[:, None] + 1e-9
    ng = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); g = np.zeros((nv, 3)); [np.add.at(g, F[:, j], ng) for j in range(3)]; g /= np.linalg.norm(g, axis=1)[:, None] + 1e-15; m[perto] = g[perto]        # ali algumas normais herdadas apontavam para outro lado, e brilhavam na sombra
    ar = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1); A = np.zeros(nv); [np.add.at(A, F[:, j], ar) for j in range(3)]; r = m[f].copy(); kk = k[f][:, None]; X = L[f].astype(np.float32); out = np.zeros((len(f), 3))
    for a in range(0, len(f), 1500): D = np.exp(-((X[a:a + 1500, None] - X[None]) ** 2).sum(2) / (2 * largo[a:a + 1500, None].astype(np.float32) ** 2)) * A[f][None]; out[a:a + 1500] = (D * np.clip(m[f][a:a + 1500] @ m[f].T, 0, 1)) @ m[f]
    n = np.linalg.norm(out, axis=1)[:, None]; r = np.where(n > 1e-9, r * (1 - kk) + out / np.maximum(n, 1e-9) * kk, r); r[:, 1] -= .50 * vies[f];        # e um pouco virada para a frente: a sombra cortava a barba em cunha
    r /= np.maximum(np.linalg.norm(r, axis=1), 1e-9)[:, None]; novo = m.copy(); novo[f] = r; w = np.minimum(k * 4, 1)[vi][:, None]; N = N * (1 - w) + novo[vi] * w; N /= np.maximum(np.linalg.norm(N, axis=1), 1e-9)[:, None]
    # cachos: metade da luz de cada um, metade da cabeleira inteira; no lado da sombra pareciam pedrinhas lapidadas
    r_ = (RAMPA + 24) / LADO; pelo = (uv[:, 0] > .5) & (uv[:, 0] < .5 + r_ / 2) & (uv[:, 1] < r_); e_ = np.stack([u, (y + 7), (v - 78) * 1.1], 1)[vi][pelo]; e_ /= np.linalg.norm(e_, axis=1)[:, None]; N[pelo] = N[pelo] * .38 + e_ * .62; N[pelo] /= np.linalg.norm(N[pelo], axis=1)[:, None]; print('[feicao] cabelo: normais', int(pelo.sum()))
    me.normals_split_custom_set([tuple(a) for a in N]); sem = (_orelha(L) < 1.7) & (y < -13) & (np.abs(u) > 50) & pele; q = np.array([l.uv[:] for l in me.uv_layers['boca'].data]); q[sem[vi], 0] = np.maximum(q[sem[vi], 0], .06)
    # o contorno da testa e da maçã saía picado: volta inteiro, menos em volta dos olhos e da boca
    cx, bw, lin = b.boca_mm(ros); ex = abs(ros.olhos[1][0] - ros.meio) * 1000; livre = pele & (y < -24) & (v < 72) & (v > -92) & (_orelha(L) > 1.7) & ((np.abs(u) > 26) | (v > 13)) & (np.hypot(u / (bw + 12), (v - float(lin(0))) / 19) > 1) & (np.hypot((np.abs(u) - ex) / (ros.hw * 1450), v / (ros.hh * 2100)) > 1); q[livre[vi] & (q[:, 0] < .10), 0] = 0; canto = pele & (np.abs(u) > 52) & (y > -60) & (y < 34) & (v < -34) & (v > -128) & (_orelha(L) > 1.10); q[canto[vi] & (q[:, 0] < .10), 0] = 0        # e o do maxilar, da orelha ao queixo, sai inteiro
    lin_ = (q[:, 0] > .3) & (q[:, 1] > .5); at_ = np.abs((u[vi] - b.boca_mm(ros)[0]) / b.boca_mm(ros)[1])[lin_]; q[lin_, 1] = .5 + (q[lin_, 1] - .5) * (.36 + .34 * suave(.34, .75, at_))        # a língua é um monte baixo e escuro no fundo, não um V claro até a borda do lábio
    me.uv_layers['boca'].data.foreach_set('uv', q.astype(np.float32).ravel()); print('[feicao] luz do maxilar:', int((k > .05).sum()), 'normais')

