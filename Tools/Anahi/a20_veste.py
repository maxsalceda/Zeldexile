"""a20: abre o k53.blend do Kaya e leva para o corpo dela, no lugar, o corpo, o esqueleto e as roupas básicas (com as formas corretivas).
Sai Builds/anahi/a20.blend, ainda com a cabeça e o cabelo do Kaya deformados."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, an_campo as C, bpy, json, time
import numpy as np
from mathutils import Vector, Matrix
t0 = time.time()
bpy.ops.wm.open_mainfile(filepath=A.KAYA + '/k53.blend')
O = bpy.data.objects; k = O['Kaya_Corpo']; campo = C.Campo(A.OUT, A.KAYA)
WK, gk = U.matriz_pesos(k); gk = list(gk); famK = campo.familias(WK.astype(float), gk)
JA = campo.juntas(WK, gk)
BK = U.bvh_de(k, campo.XK)[0]; BA = U.bvh_de(k, campo.X)[0]
def assinada(b, P):
    r = np.empty(len(P)); N = np.empty_like(P)
    for i, p in enumerate(P):
        loc, nn, _, d = b.find_nearest(Vector(p)); v = Vector(p) - loc; r[i] = d if v.dot(nn) >= 0 else -d; N[i] = nn
    return r, N
def poe(o, X): U.poe_co(o, X)
FOLGA = {'Kaya_Camisa': (.040, .0050), 'Kaya_Calca': (.022, .0035), 'Kaya_Alpercatas': (.012, .0), 'Kaya_Correia': (.030, .004), 'Kaya_Cabelo': (.02, .0)}
# o corte: a roupa do Kaya cai reta. Nela a camisa acompanha a cintura e as costas, a manga encosta no braço e a perna da calça afina (quanto da
# folga fica em cada ponto; 1 = como veio). O comprimento não muda: a pele escondida por baixo é a mesma. A correia anda com a camisa.
sv = lambda x, p, q: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - p) / (q - p), 0, 1))
def corte_camisa(Y, W, g):
    manga = sum(W[:, i] for i, b in enumerate(g) if 'Arm' in b); z = Y[:, 2]
    return (1 - .50 * sv(z, .965, 1.0) * (1 - sv(z, 1.15, 1.215))) * (1 - manga) + .50 * manga
CORTE = {'Kaya_Camisa': corte_camisa, 'Kaya_Calca': lambda Y, W, g: 1 - .35 * (1 - sv(Y[:, 2], .56, .80))}; TALHO = {}
def junto(b, P):
    r = np.empty(len(P)); L = np.empty_like(P)
    for i, p in enumerate(P):
        loc, nn, _, d = b.find_nearest(Vector(p)); r[i] = d if (Vector(p) - loc).dot(nn) >= 0 else -d; L[i] = loc
    return r, L
def por_baixo(P, F):
    """Quem fica por baixo de outra camada da mesma peça (a aba virada para dentro na barra e nos punhos, o pano sob um bolso): saindo do corpo,
    bate no avesso de uma face a menos de 12 mm. A aba pode estar encostada no pano (no punho da manga está): por isso o raio sai de meio
    milímetro atrás do vértice, e quem olha para o corpo vale mesmo com o pano a zero. Devolve esses vértices, as faces de fora (as que não têm
    nenhum deles) e quais deles são aba (olham para o corpo)."""
    from mathutils.bvhtree import BVHTree
    b = BVHTree.FromPolygons(P.tolist(), F.tolist()); fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); fn /= np.maximum(np.linalg.norm(fn, axis=1), 1e-12)[:, None]
    Nv = np.zeros_like(P); cr = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    for k in range(3): np.add.at(Nv, F[:, k], cr)
    Nv /= np.maximum(np.linalg.norm(Nv, axis=1), 1e-12)[:, None]; sob = np.zeros(len(P), bool); aba = np.zeros(len(P), bool)
    for i, p in enumerate(P):
        loc, nn, _, d = BK.find_nearest(Vector(p)); u = (p - np.array(loc)) * (1 if (Vector(p) - loc).dot(nn) >= 0 else -1); u = u / d if d > 1e-6 else np.array(nn)
        aba[i] = Nv[i] @ u < -.3; de = p - u * 5e-4; resto = .0125
        while resto > 0:
            h, _, f, x = b.ray_cast(Vector(de), Vector(u), resto)
            if h is None: break
            if i not in F[f] and fn[f] @ u > .2 and ((np.array(h) - p) @ u > 5e-5 or aba[i]): sob[i] = True; break
            de = np.array(h) + u * 1e-4; resto -= x + 1e-4
    return np.where(sob)[0], F[~sob[F].any(1)], aba[sob]
def fundura(V, Fo, quem):
    """De cada vértice de baixo: a distância ao pano de fora, medida pela normal lisa do pano ali (negativa = por dentro), e essa normal."""
    from mathutils.bvhtree import BVHTree
    b = BVHTree.FromPolygons(V.tolist(), Fo.tolist()); fn = np.cross(V[Fo[:, 1]] - V[Fo[:, 0]], V[Fo[:, 2]] - V[Fo[:, 0]]); N = np.zeros_like(V)
    for k in range(3): np.add.at(N, Fo[:, k], fn)
    N /= np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]; s = np.zeros(len(quem)); D = np.zeros((len(quem), 3))
    for k, i in enumerate(quem):
        q, nn, f, _ = b.find_nearest(Vector(V[i])); q = np.array(q); a_ = V[Fo[f, 0]]; e1 = V[Fo[f, 1]] - a_; e2 = V[Fo[f, 2]] - a_; r = q - a_
        d00, d01, d11, d20, d21 = e1 @ e1, e1 @ e2, e2 @ e2, r @ e1, r @ e2; den = d00 * d11 - d01 * d01
        if den > 1e-18: v = (d11 * d20 - d01 * d21) / den; w = (d00 * d21 - d01 * d20) / den; m = (1 - v - w) * N[Fo[f, 0]] + v * N[Fo[f, 1]] + w * N[Fo[f, 2]]; m = m / np.linalg.norm(m) if np.linalg.norm(m) > .3 else np.array(nn)
        else: m = np.array(nn)
        s[k] = (V[i] - q) @ m; D[k] = m
    return s, D
# a boca da manga. No molde a barra da manga é uma aba virada para dentro, de malha rasgada: dentes de 2 a 4 mm e a própria dobra ficam abaixo da beira
# do pano. No Kaya a manga é larga e isso some na sombra dela. Nela, com a manga junto do braço, de perto era uma beira desfiada e a 2 m uma linha preta
# grossa e quebrada (o traço do jogo recua 12 mm no raio do olho, e a pele do braço fica a 8 a 15 mm da beira: ele aparecia aos pedaços). A boca fica só
# com a folha de fora, cortada por uma curva lisa: em cada ângulo em volta do braço, até onde vai o pano que se vê de fora e olha para fora; a curva de
# poucos harmônicos que passa por baixo de todos esses pontos; fica quem se liga ao resto da manga sem atravessar a dobra, e quem passou da curva volta
# para ela. Sem a aba não há traço na beira sobre o braço: a beira é o pano contra a pele, com a sombra da manga
def boca_da_manga(Y, F, manga, p0, p1, rot):
    from mathutils.bvhtree import BVHTree
    eixo = (p1 - p0) / np.linalg.norm(p1 - p0); t = (Y - p0) @ eixo; u1 = np.cross(eixo, [0, 0, 1.]); u1 /= np.linalg.norm(u1); u2 = np.cross(eixo, u1)
    fim = t[manga].max(); faixa = manga & (t > fim - .035); fb = np.where(faixa[F].all(1))[0]; Fb = F[fb]
    b = BVHTree.FromPolygons(Y.tolist(), Fb.tolist()); n0 = np.cross(Y[Fb[:, 1]] - Y[Fb[:, 0]], Y[Fb[:, 2]] - Y[Fb[:, 0]]); n0 /= np.maximum(np.linalg.norm(n0, axis=1), 1e-18)[:, None]
    A_ = np.radians(np.arange(-180, 180, 1.)); cheio = np.full(len(A_), np.nan)
    for i, a in enumerate(A_):
        d = np.cos(a) * u1 + np.sin(a) * u2
        for tt in np.arange(fim + .001, fim - .03, -.0002):
            h = b.ray_cast(Vector(p0 + tt * eixo + .12 * d), Vector(-d), .12)
            if h[0] is not None and n0[h[2]] @ d > .35: cheio[i] = tt; break
    falta = np.isnan(cheio); cheio[falta] = np.interp(A_[falta], A_[~falta], cheio[~falta], period=2 * np.pi)
    baixo = np.min([np.roll(cheio, k) for k in range(-4, 5)], 0)      # (um dente estreito não segura a curva)
    for ordem in range(2, 9):
        base = lambda a: np.stack([np.ones(len(a))] + [f(k * a) for k in range(1, ordem + 1) for f in (np.cos, np.sin)], 1)
        c = np.linalg.lstsq(base(A_), baixo, rcond=None)[0]; sobra = (base(A_) @ c - baixo).max()
        if sobra < .0010: break
    v = Y - p0; v = v - np.outer(v @ eixo, eixo); ang = np.arctan2(v @ u2, v @ u1); corte = base(ang) @ c - sobra; alem = faixa & (t > corte - .0003)
    # (a dobra: aresta com as duas pontas além do corte. Por ela não se passa da folha de fora para a aba)
    fe = np.sort(np.stack([Fb, np.roll(Fb, -1, 1)], 2).reshape(-1, 2), 1); passa = ~alem[fe].all(1); dono = np.repeat(np.arange(len(Fb)), 3); viva = ~alem[Fb].all(1)
    ch = fe[:, 0].astype(np.int64) * len(Y) + fe[:, 1]; o_ = np.argsort(ch, kind='stable'); ch, dono, passa = ch[o_], dono[o_], passa[o_]; raiz = np.arange(len(Fb))
    def acha(i):
        while raiz[i] != i: raiz[i] = raiz[raiz[i]]; i = raiz[i]
        return i
    for k in np.where((ch[1:] == ch[:-1]) & passa[1:])[0]:
        if viva[dono[k]] and viva[dono[k + 1]]: raiz[acha(dono[k])] = acha(dono[k + 1])
    R = np.array([acha(i) for i in range(len(Fb))]); folha = viva & np.isin(R, np.unique(R[viva & (t[Fb].min(1) < fim - .03)]))
    Y = Y.copy(); mexe = np.zeros(len(Y), bool); mexe[Fb[folha].ravel()] = True; mexe &= faixa & (t > corte); Y[mexe] -= np.outer((t - corte)[mexe], eixo)
    folha &= np.linalg.norm(np.cross(Y[Fb[:, 1]] - Y[Fb[:, 0]], Y[Fb[:, 2]] - Y[Fb[:, 0]]), axis=1) > 1e-8; fica = np.ones(len(F), bool); fica[fb[~folha]] = False
    e2 = np.sort(np.stack([F[fica], np.roll(F[fica], -1, 1)], 2).reshape(-1, 2), 1); eu, cn = np.unique(e2, axis=0, return_counts=True); ab = eu[cn == 1]; ab = ab[faixa[ab].all(1)]
    furos = (np.abs((Y - p0) @ eixo - corte)[ab] > .0004).any(1).sum(); tira = cheio - (base(A_) @ c - sobra)
    print('[a20] boca da manga %s: de %d faces ficam %d; o corte liso (%d harmônicos) tira até %.1f mm de pano (média %.1f); %d vértices voltam até %.1f mm; beira de %d arestas, %d fora do corte' % (rot, len(fb), folha.sum(), ordem, 1000 * tira.max(), 1000 * tira.mean(), mexe.sum(), 1000 * (t - corte)[mexe].max() if mexe.any() else 0, len(ab), furos), flush=True)
    assert furos == 0, 'a boca da manga ficou com furo'
    return Y, fica
for nome, (larg, minimo) in FOLGA.items():
    o = O[nome]; P = U.co(o); W, g = U.matriz_pesos(o); W = W.astype(float); fam = campo.familias(W, list(g))
    Y = campo.ossos(P, fam) + campo.pele(P, fam, famK, larg, 60 if larg > .03 else 40)
    F = U.tris(o)[0]; E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); n = len(P); gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]
    viz = lambda V: np.stack([np.bincount(E[:, 0], V[E[:, 1], a], n) + np.bincount(E[:, 1], V[E[:, 0], a], n) for a in range(V.shape[1])], 1)
    # o corte e a folga mínima tratam cada vértice pela distância dele à pele, e duas camadas da peça podem parar na mesma distância: a aba de
    # dentro da barra atravessa o pano de fora e aparece em tracinhos. Guarda aqui, no molde, a fundura de quem fica por baixo
    if nome in CORTE: baixo, Fo, aba = por_baixo(P, F); funda = fundura(P, Fo, baixo)[0]
    if nome in CORTE:
        d, perto = junto(BA, Y); piso = minimo + .003; fica = np.where(d > 0, np.maximum(d * CORTE[nome](Y, W, list(g)), np.minimum(d, piso)), d)
        mov = (perto - Y) * ((1 - fica / np.maximum(d, 1e-6)) * (d > 0))[:, None]
        for _ in range(8): mov = .5 * mov + .5 * viz(mov) / gr
        TALHO[nome] = (Y.copy(), mov); Y = Y + mov; print('[a20] %s: corte tira até %.1f mm de folga (mediana %.1f mm onde tira)' % (nome, 1000 * np.linalg.norm(mov, axis=1).max(), 1000 * np.median(np.linalg.norm(mov, axis=1)[np.linalg.norm(mov, axis=1) > 5e-4])))
    if nome == 'Kaya_Correia':
        from mathutils.kdtree import KDTree
        Yc, mc = TALHO['Kaya_Camisa']; kd = KDTree(len(Yc)); [kd.insert(Vector(q), i) for i, q in enumerate(Yc)]; kd.balance()
        for i, q in enumerate(Y):
            v = kd.find_n(Vector(q), 12); w = np.array([np.exp(-(a_[2] / .02) ** 2) for a_ in v]) + 1e-9; Y[i] += (w[:, None] * mc[[a_[1] for a_ in v]]).sum(0) / w.sum() * float(np.clip((.05 - v[0][2]) / .02, 0, 1))
    if minimo:
        dK, _ = assinada(BK, P); alvo = np.where(dK > 0, np.minimum(dK * .9, minimo + .003), -1.); alvo = np.where(dK > .001, np.maximum(alvo, np.minimum(dK, minimo)), alvo)
        for v in range(14):
            d, N = assinada(BA, Y); falta = np.clip(alvo - d, 0, None) * (dK > 0); 
            if v == 0: antes = (falta > 1e-4).sum()
            if falta.max() < 2e-4: break
            emp = N * falta[:, None]; esp = emp.copy()
            for _ in range(8 if v < 9 else 1): m = viz(esp) / gr; esp = np.where(np.linalg.norm(m, axis=1)[:, None] > np.linalg.norm(esp, axis=1)[:, None], m, esp) * .97
            Y += np.where(falta[:, None] > 1e-5, np.maximum(1, .0) * emp + .0 * esp, esp * .85)
        print('[a20] %s: %d de %d vértices estavam perto demais da pele, folga %d voltas, pior %.2f mm' % (nome, antes, n, v, 1000 * falta.max()))
    if nome in CORTE:
        # a aba da barra, dos punhos e da perna (abaixo das axilas) fica pelo menos meio milímetro para dentro: encostada no pano, o traço
        # do contorno dela aparece em pontinhos na borda (no Kaya aparece um pouco, atrás da manga). E ninguém é empurrado além de 3 mm para
        # dentro: basta para sumir atrás do pano, e mais que isso leva a aba para dentro do braço
        funda = np.maximum(funda, -.003); funda = np.where(aba & (Y[baixo, 2] < 1.25), np.minimum(funda, -.0005), funda)
        era = Y.copy(); s1 = fundura(Y, Fo, baixo)[0]; rasos = (s1 > funda + .0003).sum(); fora = (s1 > 0).sum()
        for _ in range(4): s1, D = fundura(Y, Fo, baixo); Y[baixo] -= D * np.clip(s1 - funda, 0, None)[:, None]
        s1 = fundura(Y, Fo, baixo)[0]; m = np.linalg.norm(Y - era, axis=1)[baixo]; d, _ = assinada(BA, Y[baixo])
        print('[a20] %s: de %d vértices por baixo de outra camada, %d estavam mais rasos que no molde (%d do lado de fora) e voltaram à fundura dele (até 3 mm): andam até %.1f mm; sobram %d do lado de fora; %d são aba; o mais fundo fica a %.1f mm da pele' % (nome, len(baixo), rasos, fora, 1000 * m.max(), (s1 > 1e-5).sum(), aba.sum(), 1000 * d.min()))
    fica = None
    if nome == 'Kaya_Camisa':
        fica = np.ones(len(F), bool)
        for lado in ('Left', 'Right'):
            Y, f_ = boca_da_manga(Y, F, sum(W[:, i] for i, b_ in enumerate(g) if b_.startswith(lado) and 'Arm' in b_) > .5, np.asarray(JA[lado + 'Arm'], float), np.asarray(JA[lado + 'ForeArm'], float), lado); fica &= f_
    if o.data.shape_keys:
        kb = o.data.shape_keys.key_blocks; base = np.array([a.co for a in kb[0].data]); novas = {}
        for b in kb[1:]:
            Q = np.array([a.co for a in b.data]); novas[b.name] = campo.ossos(Q, fam) - campo.ossos(base, fam)
        kb[0].data.foreach_set('co', Y.ravel())
        for b in kb[1:]: b.data.foreach_set('co', (Y + novas[b.name]).ravel())
    poe(o, Y)
    if fica is not None and not fica.all():
        import bmesh
        pol = U.tris(o)[2]; bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.unique(pol[~fica])], context='FACES'); bmesh.ops.delete(bm, geom=[v_ for v_ in bm.verts if not v_.link_faces], context='VERTS')
        bm.to_mesh(o.data); bm.free(); o.data.update(); n = len(o.data.vertices)
    print('[a20] %s: %d vértices (%.0f s)' % (nome, n, time.time() - t0), flush=True)
poe(k, campo.X)
# a barra da camisa acompanha o cós. No molde a barra leva de 11% a 28% do osso Spine e o cós da calça é todo do Hips: quando o tronco se inclina
# ou torce (correr), a barra escorrega sobre o cós, que aparece em tracinhos vermelhos por cima do pano, logo acima da barra. Onde a camisa cobre a
# calça os pesos dela passam a ser os do ponto mais próximo da calça, e voltam aos do molde 4 cm acima do cós. A forma em repouso não muda
def barra_no_cos():
    from mathutils.kdtree import KDTree
    oc, oq = O['Kaya_Camisa'], O['Kaya_Calca']; C_, Q_ = U.co(oc), U.co(oq); Wc, gc = U.matriz_pesos(oc); Wq, gq = U.matriz_pesos(oq); Wc, Wq, gc, gq = Wc.astype(float), Wq.astype(float), list(gc), list(gq)
    topo = Q_[:, 2].max(); f = 1 - sv(C_[:, 2], topo, topo + .04); quem = np.nonzero(f > 0)[0]; kd = KDTree(len(Q_)); [kd.insert(Vector(q), i) for i, q in enumerate(Q_)]; kd.balance()
    perto = np.array([kd.find(Vector(C_[i]))[1] for i in quem]); usa = [j for j in range(len(gq)) if Wq[perto][:, j].max() > 1e-4]
    for j in usa:
        if gq[j] not in gc: gc.append(gq[j]); Wc = np.hstack([Wc, np.zeros((len(Wc), 1))])
    col = [gc.index(gq[j]) for j in usa]; alvo = np.zeros((len(quem), len(gc))); alvo[:, col] = Wq[perto][:, usa]; alvo /= np.maximum(alvo.sum(1, keepdims=True), 1e-9)
    era = Wc[quem] / np.maximum(Wc[quem].sum(1, keepdims=True), 1e-9); novo = era * (1 - f[quem, None]) + alvo * f[quem, None]
    corta = np.sort(novo, 1)[:, -4][:, None]; novo = np.where(novo >= corta, novo, 0); novo /= novo.sum(1, keepdims=True); Wc[quem] = novo; U.poe_pesos(oc, Wc.astype(np.float32), gc)
    sp = gc.index('Spine'); m = f[quem] > .999
    print('[a20] barra da camisa no cós (z até %.3f): %d vértices mudam de peso, %d inteiros com a calça; Spine na faixa coberta: de %.2f para %.2f; maior mudança %.2f' % (topo, len(quem), m.sum(), era[m][:, sp].mean(), novo[m][:, sp].mean(), np.abs(novo - era).max()))
barra_no_cos()
# esqueleto: mesmas rotações de repouso, posições dela
arm = O['Kaya']; bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
desl = {}
for b in arm.data.edit_bones:
    R = b.matrix.to_3x3(); c = b.length
    m = R.to_4x4(); m.translation = Vector(JA[b.name]) if b.name in JA else b.head.copy()
    if b.name not in JA: print('[a20] osso sem junta', b.name)
    b.matrix = m; b.length = c * .96
bpy.ops.object.mode_set(mode='OBJECT')
for a_, b_ in (('Kaya', 'Anahi'),) + tuple((n_, n_.replace('Kaya', 'Anahi')) for n_ in ['Kaya_Corpo'] + list(FOLGA)): O[a_].name = b_
json.dump(dict(juntas={a: list(map(float, b)) for a, b in JA.items()}, pais=campo.pais, quadros=campo.quadros), open(A.OUT + '/a20_rig.json', 'w'), indent=0)
bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a20.blend', compress=True)
for g in ('Hips', 'Spine', 'Spine1', 'Spine2', 'Neck', 'Head', 'HeadTop_End', 'LeftShoulder', 'LeftArm', 'LeftForeArm', 'LeftHand', 'LeftUpLeg', 'LeftLeg', 'LeftFoot', 'LeftToeBase', 'Encaixe_Costas', 'Encaixe_Peito', 'Encaixe_Cintura', 'Encaixe_QuadrilE', 'Encaixe_MaoE'): print('[a20] %-16s K %s  A %s' % (g, np.round(campo.JK[g], 4), np.round(JA[g], 4)))
print('[a20] pronto em %.0f s' % (time.time() - t0))
