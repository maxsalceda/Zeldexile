"""Carmem: o cabelo, a blusa e a saia dela saíram da escultura numa peça só.

  cabelo      era costurado nas mangas, nos ombros e nas costas: o corte segue a fronteira das duas pinturas, o cabelo ganha beira lisa por
              cima do pano e fundo próprio, e as costas (mangas, blusa, corpete) ganham a superfície que nunca existiu ali debaixo.
  cinto       o dourado das moedas passava por cabelo na conta de cor de mor_esqueleto.Corpo.cabelo e ficava preso às mechas, que o braço
              empurra: daí o espeto e o rasgo. Aqui só é cabelo o que é cabelo na malha.
  saia        a tampa cinza sai; entra forro que desce da cintura à barra, e as pernas sobem até onde se pode ver.
  pintura     pele e cabelo borrados no preto das mangas, preto borrado no cabelo.
  mãos        dedos refeitos mais finos sobre os mesmos ossos, pele de um tom só e unha vermelha com lugar próprio na pintura.
  joelho      acima da barra a perna afina por trás (afina_perna): no passo largo ela furava a saia.
  giro        o cabelo da frente passa da cabeça ao peito aos poucos, da orelha ao peito (segue): antes torcia num palmo e esticava."""
import math
import bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt
import mor_traje
from mor_rosto_vivo import G as ROSTO

# A asa pintada do cílio passava do canto do olho, onde a pálpebra do shader (EyeInk) não chega: com o olho a meio, sobrava um ponto escuro.
ROSTO['carmem']['cil'] = (.30, 0.)

CORTE = 1.4400                                          # daqui para cima o cabelo segue preso ao pescoço e à cabeça
COSTAS, FUNDO, FORRO, PERNA, PELO, MANGA, CORPETE, UNHA = 1, 2, 3, 4, 5, 6, 7, 8        # camada 'zxp' das faces
TAM = 2048
# lugar de cada peça nova na pintura, onde ficava a tampa cinza (x0, y0, x1, y1 em pontos, de baixo para cima)
ILHA = {FORRO: (140, 126, 610, 236), COSTAS: (130, 250, 470, 544), FUNDO: (482, 250, 562, 480), PERNA: (98, 252, 120, 530), UNHA: (624, 256, 714, 350)}; METAL = (580, 256, 604, 280)


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def classes(px, uv):
    """Que tinta tem cada face: cabelo, ouro, pele, vermelho, preto."""
    H, W = px.shape[:2]; b = np.array([(i + .5, j + .5) for i in range(6) for j in range(6 - i)]) / 7; b = np.c_[b, 1 - b.sum(1)]
    i = np.clip((np.einsum('sk,fkd->fsd', b, uv) * (W, H)).astype(int), 0, (W - 1, H - 1)); m = tinta(px[i[..., 1], i[..., 0], :3]); fr = m.mean(1); cl = fr.argmax(1); cl[fr.max(1) < .35] = 5; return cl, px[i[..., 1], i[..., 0], :3].mean(1)


def tinta(C):
    r, g, b = np.moveaxis(C, -1, 0); q = np.maximum(r, 1e-3); ouro = (r > .5) & (g / q > .62) & (b / q < .52); pele = (r > .45) & (g / q > .55) & (b / q > .42)
    return np.stack([(r > .32) & (g / q > .24) & (g / q < .62) & (b / q < .42) & (b < g * .85) & ~ouro & ~pele, ouro & ~pele, pele, (r > .22) & (g / q < .24), (r < .32) & (C.max(-1) - C.min(-1) < .14)], -1)


def vizinhas(F):
    n = len(F); E = np.sort(F[:, [0, 1, 1, 2, 2, 0]].reshape(-1, 2), 1); u, inv = np.unique(E, axis=0, return_inverse=True); inv = inv.ravel(); fa = np.repeat(np.arange(n), 3); o = np.argsort(inv, kind='stable'); iv, fv = inv[o], fa[o]; k = np.where(iv[1:] == iv[:-1])[0]
    return np.stack([fv[k], fv[k + 1]], 1), u[iv[k]]


def grupos(n, A, m):
    p = np.arange(n)
    def r(a):
        while p[a] != a: p[a] = p[p[a]]; a = p[a]
        return a
    for a, b in A[m[A[:, 0]] & m[A[:, 1]]].tolist(): p[r(a)] = r(b)
    return np.array([r(i) for i in range(n)])


def separa(P, F, cl):
    """Quais faces são cabelo: a grande peça alaranjada, sem lascas de um lado nem do outro."""
    A, Ae = vizinhas(F); n = len(F); C = P[F].mean(1); h = cl == 0; ar = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1)
    c = grupos(n, A, h); h &= c == max(np.unique(c[h]), key=lambda x: ar[(c == x) & h].sum()); c = grupos(n, A, ~h); perto = np.unique(A[h[A[:, 0]] != h[A[:, 1]]])
    for x in np.unique(c[perto[~h[perto]]]):
        k = (c == x) & ~h
        if k.sum() < 60 and C[k, 2].mean() < 1.6: h |= k
    baixo = C[:, 2] < CORTE + .02
    for _ in range(4):        # face com dois lados na fronteira é dente: muda de lado
        for quem in (False, True): dif = A[h[A[:, 0]] != h[A[:, 1]]]; t = np.bincount(dif.ravel(), minlength=n); h[(t >= 2) & (h == quem) & baixo] = not quem
    return h, A, Ae


def biharmonica(Y, viz, livre, voltas=1):
    """Altura lisa dos pontos livres, que chega às vizinhas presas sem quina. viz = lista de vizinhos de cada ponto."""
    linhas = [i for i in range(len(viz)) if viz[i] is not None]; col = {i: k for k, i in enumerate(livre)}; M = np.zeros((len(linhas), len(livre))); b = np.zeros(len(linhas))
    for l, i in enumerate(linhas):
        for j, w in [(i, 1.)] + [(j, -1 / len(viz[i])) for j in viz[i]]:
            if j in col: M[l, col[j]] += w
            else: b[l] -= w * Y[j]
    Y = Y.copy(); Y[livre] = np.linalg.lstsq(M, b, rcond=None)[0]; return Y


def malha(o, ro, px):
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); cl, cor = classes(px, uv); C = P[F].mean(1); h, A, Ae = separa(P, F, cl)
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify(); zp = bm.faces.layers.int.new('zxp'); peso = [dict(v[dl].items()) for v in bm.verts]
    # ---------------------------------------------------------------- quem é o quê
    mao = np.abs(C[:, 0]) > .13; braco = mao & (C[:, 2] > 1.0) & (C[:, 2] < 1.40) & ~h; pele = (cl == 2) & mao & (C[:, 2] < 1.30); g = grupos(len(F), A, pele); dedo = np.unique(g[pele & (C[:, 2] < .95)]); antebraco = pele & np.isin(g, dedo)
    # os riscos de pele no babado encostam no antebraço: só é pele o que está junto do osso
    for lado in ('Left', 'Right'): a, b = (np.array(ro.data.bones[lado + k].head_local) for k in ('ForeArm', 'Hand')); e = b - a; t = np.clip((C - a) @ e / (e @ e), 0, 1); antebraco &= (np.linalg.norm(C - a - t[:, None] * e, axis=1) < .052) | (np.sign(C[:, 0]) != np.sign(a[0]))
    pv = grupos(len(F), A, np.ones(len(F), bool)); ct = np.bincount(pv); grande = np.zeros(len(P), int); grande[F.ravel()] = np.repeat(ct[pv], 3)
    vermelha = (cl == 3) & ~h; g = grupos(len(F), A, vermelha); corpete = vermelha & (C[:, 2] > 1.08) & (C[:, 2] < 1.40); manga = braco & ~antebraco & ~corpete & ((cl == 4) | (np.abs(C[:, 0]) > .175)) & (C[:, 2] > 1.02) & (P[F][:, :, 2].max(1) < 1.352) & (C[:, 2] < 1.325) & (grande[F[:, 0]] > 1000) & ~((cl == 2) & (C[:, 2] > 1.31))
    for i in np.where(h)[0]: bm.faces[i][zp] = PELO
    for i in np.where(manga)[0]: bm.faces[i][zp] = MANGA
    for i in np.where(corpete)[0]: bm.faces[i][zp] = CORPETE
    # ---------------------------------------------------------------- corte entre cabelo e corpo
    liga = {}
    for a, b in np.unique(Ae[h[A[:, 0]] != h[A[:, 1]]], axis=0).tolist():
        if max(P[a, 2], P[b, 2]) < CORTE: liga.setdefault(a, []).append(b); liga.setdefault(b, []).append(a)
    ini = min(liga, key=lambda v: P[v, 2]); L = [ini]
    for sentido in (0, 1):
        ant, v = ini, (liga[ini] + [None])[sentido]
        while v is not None:
            L = L + [v] if sentido == 0 else [v] + L; prox = [x for x in liga[v] if x != ant and x not in L]; ant, v = v, (prox[0] if prox else None)
    if P[L[0], 0] < P[L[-1], 0]: L = L[::-1]
    print('[carmem] cabelo', int(h.sum()), 'faces; fronteira', len(L), 'de', len(liga), 'pontos', P[L[0]].round(3), P[L[-1]].round(3)); assert len(L) > 60
    copia = {}
    for v in L[1:-1]: x = bm.verts.new(P[v]); copia[v] = x; [x[dl].__setitem__(k, w) for k, w in peso[v].items()]
    # as faces de cabelo passam para as cópias; o corpo fica com os pontos de antes
    toca = {f for v in copia for f in bm.verts[v].link_faces if f[zp] == PELO} if False else None
    bm.verts.ensure_lookup_table(); troca = [f for f in {f for v in copia for f in bm.verts[v].link_faces} if f[zp] == PELO]
    for f in troca:
        vs = [copia.get(q.vert.index, q.vert) if q.vert.index < len(P) and q.vert.index in copia else q.vert for q in f.loops]; us = [q[ul].uv.copy() for q in f.loops]; n = bm.faces.new(vs); n.smooth = True; n[zp] = PELO; n.material_index = f.material_index
        for q, w in zip(n.loops, us): q[ul].uv = w
    bmesh.ops.delete(bm, geom=troca, context='FACES'); bm.verts.ensure_lookup_table()
    # ---------------------------------------------------------------- costas novas
    n = len(L); X2 = P[L][:, [0, 2]].copy()
    for _ in range(3): X2[1:-1] = X2[1:-1] * .5 + (X2[:-2] + X2[2:]) * .25        # só o desenho plano da costura: sem cruzar consigo mesma
    a, b = P[L[-1]], P[L[0]]; t = np.linspace(0, 1, 9)[1:-1]; nuca = a + (b - a) * t[:, None]; nuca[:, 1] += .030 * np.sin(np.pi * t) ** .6; X2 = np.concatenate([X2, nuca[:, [0, 2]]]); passo = .0125; lo, hi = X2.min(0), X2.max(0); q = []
    for j, z in enumerate(np.arange(lo[1], hi[1], passo * .866)):
        for x in np.arange(lo[0] + (j % 2) * passo / 2, hi[0], passo): q.append((x, z))
    q = np.array(q); m = len(X2); S0, S1 = X2, np.roll(X2, -1, 0); e = S1 - S0; tt = np.clip(((q[:, None] - S0) * e).sum(2) / np.maximum((e ** 2).sum(1), 1e-12), 0, 1); d = np.linalg.norm(q[:, None] - S0 - tt[..., None] * e, axis=2).min(1); q = q[d > passo * .55]
    todos = np.concatenate([X2, q]); vs, _, fs, ov, _, _ = delaunay_2d_cdt([Vector(p) for p in todos], [(i, (i + 1) % m) for i in range(m)], [], 1, 1e-7); assert len(vs) == len(todos), 'a costura das costas se cruza'
    dono = [k[0] for k in ov]; fs = [tuple(dono[i] for i in f) for f in fs]; usados = sorted({i for f in fs for i in f}); XYZ = np.zeros((len(todos), 3)); XYZ[:n] = P[L]; XYZ[n:m] = nuca; XYZ[m:, 0] = todos[m:, 0]; XYZ[m:, 2] = todos[m:, 1]
    # vizinhança: as faces novas mais o anel de corpo que já existia, que dá a inclinação de chegada
    dentro = [i for i in usados if i >= m]; mapa = {v: i for i, v in enumerate(L)}; pts = [*XYZ]; viz = {i: set() for i in usados}
    for f in fs:
        for i in range(3): viz[f[i]].update((f[i - 1], f[i - 2]))
    for v in L[1:-1]:
        for y in bm.verts[v].link_edges:
            w = y.other_vert(bm.verts[v]).index
            if w not in mapa: mapa[w] = len(pts); pts.append(P[w])
            viz[mapa[v]].add(mapa[w])
    pts = np.array(pts); V = [sorted(viz[i]) if i in viz and (i < n and 0 < i < n - 1 or i >= m) else None for i in range(len(pts))]; Y = biharmonica(pts[:, 1], V, dentro)
    # nunca sai pelo cabelo afora
    pf = [f for f in bm.faces if f[zp] == PELO]; arv = BVHTree.FromPolygons([v.co[:] for v in bm.verts], [[w.index for w in f.verts] for f in pf]); teto = np.full(len(pts), 9.)
    for i in dentro:
        r = arv.ray_cast(Vector((pts[i, 0], .6, pts[i, 2])), Vector((0, -1, 0)))
        if r[0] is not None: teto[i] = r[0].y - .010
    antes = Y.copy(); Y = np.minimum(Y, np.where(teto < 8, np.maximum(teto, -.02), 9))
    for _ in range(12):
        N = Y.copy()
        for i in dentro: N[i] = .5 * Y[i] + .5 * np.mean([Y[j] for j in viz[i]])
        cede = np.zeros(len(Y), bool); cede[dentro] = np.abs(antes[dentro] - Y[dentro]) > .001; Y = np.where(cede, np.minimum(N, teto), Y)
    print('[carmem] costas', len(dentro), 'pontos', len(fs), 'faces; fundo', Y[dentro].min().round(3), Y[dentro].max().round(3), 'contidos pelo cabelo', int((antes[dentro] > Y[dentro] + .001).sum()))
    pts[:, 1] = Y
    # pesos: das beiradas para dentro
    G = sorted({k for v in L for k in peso[v]}); W = np.zeros((len(pts), len(G)))
    for v, i in mapa.items():
        for k, w in peso[v].items():
            if k in G: W[i, G.index(k)] = w
    for i in range(n, m): W[i] = W[0] * (i - n + 1) / (m - n + 1) + W[n - 1] * (m - i) / (m - n + 1)
    M = np.eye(len(dentro)); B = np.zeros((len(dentro), len(G))); col = {i: k for k, i in enumerate(dentro)}
    for i in dentro:
        for j in viz[i]:
            if j in col: M[col[i], col[j]] -= 1 / len(viz[i])
            else: B[col[i]] += W[j] / len(viz[i])
    W[dentro] = np.linalg.solve(M, B); corpo = [None] * len(pts); pelo = [None] * len(pts)
    # beira do cabelo: linha lisa, um pouco acima do pano
    Nc = np.zeros((n, 3))
    for i, v in enumerate(L): s = sum((f.normal * f.calc_area() for f in bm.verts[v].link_faces if f[zp] != PELO), Vector()); Nc[i] = s.normalized() if s.length > 0 else (0, 1, 0)
    R = P[L].copy()
    for _ in range(14): R[1:-1] = R[1:-1] * .5 + (R[:-2] + R[2:]) * .25; Nc[1:-1] = Nc[1:-1] * .5 + (Nc[:-2] + Nc[2:]) * .25
    Nc /= np.linalg.norm(Nc, axis=1)[:, None]; sobe = .0045 * np.minimum(1, np.minimum(np.arange(n), np.arange(n)[::-1]) / 6); R += Nc * sobe[:, None]; R[:, 1] += .002 * (sobe > 0)
    for i, v in enumerate(L):
        corpo[i] = bm.verts[v]; pelo[i] = copia.get(v, bm.verts[v])
        if v in copia: copia[v].co = R[i]
    for i in list(range(n, m)) + dentro:
        for lista, dy in ((corpo, 0.), (pelo, .004)):
            if i < m and lista is pelo: lista[i] = corpo[i]; continue
            x = bm.verts.new((pts[i, 0], pts[i, 1] + dy, pts[i, 2])); lista[i] = x
            for k, w in zip(G, W[i]):
                if w > 1e-4: x[dl][k] = float(w)
    def ilha(qual, s, t): x0, y0, x1, y1 = ILHA[qual]; return ((x0 + (x1 - x0) * s) / TAM, (y0 + (y1 - y0) * t) / TAM)
    lo, hi = pts[usados].min(0), pts[usados].max(0)
    for lista, qual in ((corpo, COSTAS), (pelo, FUNDO)):
        for f in fs:
            i, j, k = f; cr = np.cross(pts[j] - pts[i], pts[k] - pts[i])[1] if False else (todos[j] - todos[i])[0] * (todos[k] - todos[i])[1] - (todos[j] - todos[i])[1] * (todos[k] - todos[i])[0]
            f = f if (cr > 0) == (qual == FUNDO) else f[::-1]        # costas olham para trás (+Y); o fundo do cabelo, para a frente
            nf = bm.faces.new([lista[i] for i in f]); nf.smooth = True; nf[zp] = qual
            for l, i in zip(nf.loops, f): l[ul].uv = ilha(qual, (XYZ[i, 0] - lo[0]) / (hi[0] - lo[0]), (XYZ[i, 2] - lo[2]) / (hi[2] - lo[2]))
    recua(bm, {id(corpo[i]) for i in range(1, n - 1)}, {id(pelo[i]) for i in range(1, n - 1)}, zp, ul); cordao(bm, zp, ul); brincos(o, bm, dl, zp); joias(o, bm, ul, dl)
    saia(bm, ro, P, F, C, cl, cor, zp, ul, dl, ilha, o); babado(bm, zp); mechas(bm, zp); afasta(bm, zp); pousa(bm, zp)
    bm.normal_update(); bm.to_mesh(me); bm.free(); me.update(); maos_finas(o, ro)


def recua(bm, corpo, pelo, zp, ul):
    """Na pintura, cabelo e pano continuam colados: a beira de cada um lê dois pontos para dentro da própria tinta."""
    for quais, pecas in ((corpo, (0, MANGA, CORPETE)), (pelo, (PELO,))):
        for v in bm.verts:
            if id(v) not in quais: continue
            G = {}
            for l in v.link_loops:
                if l.face[zp] in pecas: G.setdefault((round(l[ul].uv.x, 5), round(l[ul].uv.y, 5)), []).append(l)
            for L in G.values():
                m = sum((sum((q[ul].uv for q in l.face.loops), Vector((0, 0))) / 3 for l in L), Vector((0, 0))) / len(L); d = m - L[0][ul].uv; k = min(1., 2.6 / TAM / max(d.length, 1e-9)); u = L[0][ul].uv + d * k
                for l in L: l[ul].uv = u


def cordao(bm, zp, ul):
    """No cordão das moedas, atrás, há faces dobradas para dentro: viravam mancha preta no contorno."""
    ruins = set()
    for e in bm.edges:
        c = (e.verts[0].co + e.verts[1].co) / 2
        if len(e.link_faces) > 2 and .88 < c.z < 1.08 and math.hypot(c.x, c.y) < .28:
            for f in e.link_faces:
                m = f.calc_center_median(); r = Vector((m.x, m.y - .0, 0)).normalized(); f.normal_update()
                if f.normal.dot(r) < -.15: ruins.add(f)
    onde = {v for f in ruins for v in f.verts}; bmesh.ops.delete(bm, geom=list(ruins), context='FACES'); E = [e for e in bm.edges if e.is_boundary and all(v.is_valid and .88 < v.co.z < 1.08 and math.hypot(v.co.x, v.co.y) < .28 for v in e.verts)]
    novas = bmesh.ops.holes_fill(bm, edges=E, sides=6)['faces'] if E else []; novas = [f for f in novas if len(f.verts) == 3] + (bmesh.ops.triangulate(bm, faces=[f for f in novas if len(f.verts) > 3])['faces'] if any(len(f.verts) > 3 for f in novas) else []); novas = [f for f in dict.fromkeys(novas) if f.is_valid]
    for f in novas:
        f.normal_update(); m = f.calc_center_median(); print('   ', [tuple(round(x, 3) for x in v.co) for v in f.verts], [round(x, 2) for x in f.normal])
        if f.normal.dot(Vector((m.x, m.y, 0))) < 0: f.normal_flip()
    for f in novas:
        f.smooth = True; viz = sorted((q for e in f.edges for q in e.link_faces if q not in novas), key=lambda q: -q.normal.dot(f.normal)); u = {l.vert: l[ul].uv.copy() for q in viz[:1] for l in q.loops}; m = sum(u.values(), Vector((0, 0))) / max(len(u), 1)
        for l in f.loops: l[ul].uv = u.get(l.vert, m)
    print('   abertas', len(E), [tuple(round(x, 3) for x in ((e.verts[0].co + e.verts[1].co) / 2)) for e in E])
    print('[carmem] cordão', len(ruins), 'faces dobradas fora,', len(novas), 'refeitas')


def joias(o, bm, ul, dl):
    """O ouro dos brincos vinha de um risco na manga, que agora é preta: ganha lugar seu."""
    g = [k.index for k in o.vertex_groups if k.name.startswith('marca_')]; u = ((METAL[0] + METAL[2]) / 2 / TAM, (METAL[1] + METAL[3]) / 2 / TAM); n = 0
    for f in bm.faces:
        if all(any(k in v[dl] for k in g) for v in f.verts):
            for l in f.loops: l[ul].uv = u
            n += 1
    print('[carmem] brincos', n, 'faces')


def saia(bm, ro, P, F, C, cl, cor, zp, ul, dl, ilha, o):
    """Fora a tampa; dentro, um forro de pano da barra à cintura e as pernas até acima do joelho."""
    A, _ = vizinhas(F); cinza = (cor.max(1) - cor.min(1) < .07) & (cor[:, 0] > .27) & (cor[:, 0] < .50) & (C[:, 2] > .27) & (C[:, 2] < .50); g = grupos(len(F), A, cinza); q = np.unique(g[cinza]); t = max(q, key=lambda x: (g[cinza] == x).sum()); sai = cinza & (g == t)
    # a tinta não acaba na quina da barra: a tampa vai até onde a malha dobra para cima, sem deixar dente
    N = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-12; pode = (C[:, 2] > .27) & (C[:, 2] < .50) & (N[:, 2] < -.42) & (np.hypot(C[:, 0], C[:, 1]) > .10)
    for _ in range(12):
        x = sai[A]; k = x[:, 0] != x[:, 1]; de, para = np.where(x[k, 0], A[k, 0], A[k, 1]), np.where(x[k, 0], A[k, 1], A[k, 0]); ok = pode[para] & ((N[de] * N[para]).sum(1) > .60); novo = para[ok]
        if not len(novo): break
        sai[novo] = True
    for _ in range(5):
        x = sai[A]; k = x[:, 0] != x[:, 1]; t = np.bincount(np.where(x[k, 0], A[k, 1], A[k, 0]), minlength=len(F)); m = (t >= 2) & ~sai & (N[:, 2] < .1) & (C[:, 2] < .50) & (C[:, 2] > .27); sai |= m
        x = sai[A]; k = x[:, 0] != x[:, 1]; t = np.bincount(np.where(x[k, 0], A[k, 0], A[k, 1]), minlength=len(F)); sai &= ~((t >= 2) & (N[:, 2] > -.30))
    # lascas que ficariam soltas do pano
    fic = (C[:, 2] > .27) & (C[:, 2] < .50) & ~sai & (np.hypot(C[:, 0], C[:, 1]) > .20); g = grupos(len(F), A, ~sai); ct = np.bincount(g, minlength=len(F)); sai |= fic & (ct[g] < 60)
    chave = {tuple(np.round(c, 5)) for c in C[sai]}; fora = [f for f in bm.faces if f[zp] == 0 and tuple(np.round(sum((v.co for v in f.verts), Vector()) / 3, 5)) in chave]; bmesh.ops.delete(bm, geom=fora, context='FACES')
    aberta = [e for e in bm.edges if e.is_boundary and all(.25 < v.co.z < .52 for v in e.verts) and max(math.hypot(v.co.x, v.co.y) for v in e.verts) > .20]; viz = {}
    for e in aberta: a, b = e.verts; viz.setdefault(a, []).append(b); viz.setdefault(b, []).append(a)
    L = []; livres = set(viz)
    while livres:
        v = livres.pop(); K = [v]; fila = [v]
        while fila:
            for w in viz[fila.pop()]:
                if w in livres: livres.discard(w); K.append(w); fila.append(w)
        L.append(K)
    print('[carmem] tampa', len(fora), 'de', int(sai.sum()), 'faces; barra aberta em', [(len(k), round(min(v.co.z for v in k), 3), round(max(v.co.z for v in k), 3)) for k in L]); L.sort(key=len, reverse=True); assert all(len(viz[k]) == 2 for k in L[0])
    if len(L) > 1: k = {x for q in L[1:] for x in q}; r = bmesh.ops.holes_fill(bm, edges=[e for e in aberta if e.verts[0] in k], sides=12)['faces']; [setattr(f, 'smooth', True) for f in r]
    v = min(L[0], key=lambda w: tuple(w.co)); barra = [v, min(viz[v], key=lambda w: tuple(w.co))]        # sempre o mesmo começo: o resultado não muda de uma vez para outra
    while True:
        a, b = barra[-2:]; w = [x for x in viz[b] if x is not a][0]
        if w is v: break
        barra.append(w)
    B = np.array([w.co[:] for w in barra])
    for _ in range(3): B = .5 * B + .25 * (np.roll(B, 1, 0) + np.roll(B, -1, 0))        # a quina da barra em linha lisa
    for w, b in zip(barra, B): w.co = b
    cx, cy = B[:, 0].mean(), B[:, 1].mean(); az = np.unwrap(np.arctan2(B[:, 0] - cx, -(B[:, 1] - cy)))
    if az[-1] < az[0]: barra = barra[::-1]; B = B[::-1]; az = np.unwrap(np.arctan2(B[:, 0] - cx, -(B[:, 1] - cy)))
    # por dentro da saia: até onde vai o pano em cada direção e altura (a barra sobe dos lados: as alturas contam a partir dela)
    bm.verts.ensure_lookup_table(); bm.verts.index_update(); meio = lambda f: f.calc_center_median(); pano = [f for f in bm.faces if f[zp] == 0 and .27 < meio(f).z < 1.0 and math.hypot(meio(f).x, meio(f).y) > (.22 if meio(f).z < .50 else .13) and not (meio(f).z > .90 and abs(meio(f).x) > .30)]; arv = BVHTree.FromPolygons([w.co[:] for w in bm.verts], [[w.index for w in f.verts] for f in pano])
    n = len(barra); N = 120; al = az[0] + np.arange(N) * 2 * math.pi / N; TOPO = .90; ac = lambda z: (cx * suave(.95, .45, z), cy * suave(.95, .45, z) + .02 * suave(.45, .95, z)); ondas = lambda V, k, m: [V := m(V, np.roll(V, i, -1)) for _ in range(k) for i in (1, -1)][-1]
    hz = np.array([np.max(B[np.abs((az - x + math.pi) % (2 * math.pi) - math.pi) < .16, 2]) for x in al])
    for _ in range(10): hz = .5 * hz + .25 * (np.roll(hz, 1) + np.roll(hz, -1))
    sobe = np.array([.035, .075, .125, .19, .27, .37, .48]); Z = np.array([[min(x + d, TOPO) if k < 4 else x + (TOPO - x) * d / .48 for x in hz] for k, d in enumerate(sobe)]); R = np.zeros(Z.shape)
    for k in range(len(Z)):
        for q, x in enumerate(al):
            o0 = ac(Z[k, q]); r = [arv.ray_cast(Vector((*o0, Z[k, q] + dz)), Vector((math.sin(x), -math.cos(x), 0)))[3] for dz in (-.012, 0, .012)]; r = [y for y in r if y is not None]; R[k, q] = min(r) if r else np.nan
        ok = np.isfinite(R[k]); R[k] = np.interp(al, al[ok], R[k][ok], period=2 * math.pi)
    R = ondas(R, 3, np.minimum)        # o fundo de cada prega, sem as ondas miúdas, e uma folga
    for _ in range(8): R = .5 * R + .25 * (np.roll(R, 1, 1) + np.roll(R, -1, 1))
    R[1:-1] = np.minimum(R[1:-1], .5 * R[1:-1] + .25 * (R[:-2] + R[2:])); R -= .010
    mi = barra[0].link_faces[0].material_index; reto = az[0] + np.arange(n) * 2 * math.pi / n; raio0 = np.hypot(B[:, 0] - cx, B[:, 1] - cy); pega = lambda V, x: np.interp(x, al, V, period=2 * math.pi)
    # o primeiro anel acompanha cada prega, meio centímetro para dentro do pano; só o segundo já é liso
    dentro_ = []
    for w, i in zip(barra, range(n)):
        t = B[(i + 1) % n] - B[i - 1]; q = np.array((-t[1], t[0])); q /= np.linalg.norm(q) + 1e-9; dentro_.append(q)
    q = np.array(dentro_); q = q if (q * (B[:, :2] - (cx, cy))).sum() < 0 else -q; q = .5 * q + .25 * (np.roll(q, 1, 0) + np.roll(q, -1, 0)); Q = np.c_[B[:, :2] + q * .004, B[:, 2] + .009]
    # onde a barra dobra sobre si mesma, o anel fica do lado de dentro da dobra mais funda
    for i, p in enumerate(Q):
        o0 = np.array(ac(p[2])); d = p[:2] - o0; r = np.linalg.norm(d); d /= r; h = [arv.ray_cast(Vector((*o0, p[2] + dz)), Vector((d[0], d[1], 0)))[3] for dz in (-.004, 0, .006)]; h = [x for x in h if x is not None]
        if h and r > min(h) - .003: Q[i, :2] = o0 + d * (min(h) - .003)
    for _ in range(1): Q = .6 * Q + .2 * (np.roll(Q, 1, 0) + np.roll(Q, -1, 0))
    dentro_ = [bm.verts.new(p) for p in Q]
    def roda(x, r, z): return [bm.verts.new((ac(q)[0] + math.sin(i) * p, ac(q)[1] - math.cos(i) * p, q)) for i, p, q in zip(x, r, z)]
    anel = [(barra, np.arange(n) / n, 0.), (dentro_, np.arange(n) / n, .05)]
    for k, v_ in enumerate((.14, .26, .38, .52, .68, .84, 1.)): m = n if k == 0 else 80; x = .8 * az + .2 * reto if k == 0 else az[0] + np.arange(m) * 2 * math.pi / m; anel.append((roda(x, pega(R[k], x), pega(Z[k], x)), np.arange(m) / m, v_))
    # sentido: a face de fora percorre a barra num sentido, o forro no outro
    e = next(e for e in barra[0].link_edges if e.other_vert(barra[0]) is barra[1]); q = next(l for l in e.link_faces[0].loops if l.edge is e); direto = q.vert is barra[0]
    def face(t):
        t = t[::-1] if direto else t; f = bm.faces.new([w for w, _, _ in t]); f.smooth = True; f[zp] = FORRO; f.material_index = mi
        for l, (_, p, w) in zip(f.loops, t): l[ul].uv = ilha(FORRO, p, w)
    for (A0, sa, va), (A1, sb, vb) in zip(anel, anel[1:]):
        i = j = 0; na, nb = len(A0), len(A1); pa = lambda k: (A0[k % na], k / na, va); pb = lambda k: (A1[k % nb], k / nb, vb)
        while i < na or j < nb:
            if j >= nb or (i < na and (i + 1) / na <= (j + 1) / nb + 1e-9): face([pa(i), pa(i + 1), pb(j)]); i += 1
            else: face([pa(i), pb(j + 1), pb(j)]); j += 1
    U = anel[-1][0]; m = len(U); topo = bm.verts.new((*ac(TOPO), TOPO + .015))
    for i in range(m): face([(U[i], i / m, 1.), (U[(i + 1) % m], (i + 1) / m, 1.), (topo, (i + .5) / m, 1.)])
    anel = [x for x, _, _ in anel]
    # nenhum ponto do forro pode furar o babado: quem cruza o pano (com 2 mm de folga) recua para o eixo até não cruzar
    bm.verts.index_update(); presos = set(barra); ff = [f for f in bm.faces if f[zp] == FORRO]; pv = [w.co[:] for w in bm.verts]; pp = [[w.index for w in f.verts] for f in pano if f.is_valid]; ap = BVHTree.FromPolygons(pv, pp); livre = [w for x in anel[1:] for w in x]; veio = {w: w.co.copy() for w in livre}; melhor = None        # recuo de 26 mm no máximo: mais que isso viraria ponta
    bm.verts.ensure_lookup_table()
    for volta in range(24):
        q = [tuple(w.co) for w in bm.verts]
        for w in livre: o0 = Vector((*ac(w.co.z), w.co.z)); d = (w.co - o0).normalized(); q[w.index] = tuple(w.co + d * .002)
        pares = [(i, j) for i, j in BVHTree.FromPolygons(q, [[w.index for w in f.verts] for f in ff]).overlap(ap) if not {w.index for w in ff[i].verts} & set(pp[j])]; pares.sort(); cruza = {i for i, _ in pares}
        if volta == 0: antes = len(cruza)
        if melhor is None or len(cruza) < melhor[0]: melhor = len(cruza), {w: w.co.copy() for w in livre}
        if not cruza: break
        rumo = {}
        for i, j in pares:
            a, b, c = (bm.verts[k].co for k in pp[j][:3]); nj = (b - a).cross(c - a).normalized()
            for w in set(ff[i].verts) - presos: rumo[w] = rumo.get(w, Vector()) - nj
        for w, r in sorted(rumo.items(), key=lambda x: x[0].index):
            if (w.co - veio[w]).length > .026: continue
            o0 = Vector((*ac(w.co.z), w.co.z)); w.co += (r.normalized() + (o0 - w.co).normalized() * .5).normalized() * .0025
    if cruza:
        for w, c in melhor[1].items(): w.co = c
    print('[carmem] forro cruzava o pano em', antes, 'faces; agora', min(len(cruza), melhor[0]) if melhor else 0, 'depois de', volta, 'voltas')
    g = {k.name: k.index for k in o.vertex_groups}
    for x in anel[1:]:
        for w in x: w[dl][g['Hips']] = 1.
    topo[dl][g['Hips']] = 1.; bm.verts.index_update(); print('[carmem] forro', len(anel), 'anéis de', n, 'raio', R.min(1).round(3), R.max(1).round(3), 'direto', direto)
    pernas(bm, ro, zp, ul, dl, ilha, g)


RECUO = .050, .018, .13        # joelho: quanto as costas da perna recuam, quanto ela toda vai para a frente e quanto estreita. No passo largo a panturrilha girava com a canela e furava a barra por trás


def pernas(bm, ro, zp, ul, dl, ilha, g):
    """A panturrilha acabava num corte reto rente à tampa: sobe pelo joelho até o meio da coxa, mais fina que a saia em qualquer passo."""
    for lado, sg in (('Left', 1), ('Right', -1)):
        q = [f for f in bm.faces if f[zp] == 0 and .03 < sg * f.calc_center_median().x < .16 and .30 < f.calc_center_median().z < .40 and math.hypot(f.calc_center_median().x, f.calc_center_median().y) < .17]; alto = max(v.co.z for f in q for v in f.verts); tampa = [f for f in q if all(v.co.z > alto - .012 for v in f.verts)]
        if tampa: bmesh.ops.delete(bm, geom=tampa, context='FACES')
        E = {e for f in q if f.is_valid for e in f.edges if e.is_boundary and all(v.co.z > alto - .02 for v in e.verts)}; viz = {}
        for e in E: a, b = e.verts; viz.setdefault(a, []).append(b); viz.setdefault(b, []).append(a)
        L = [next(iter(viz))]
        while True:
            w = [x for x in viz[L[-1]] if x not in L]
            if not w: break
            L.append(w[0])
        B = np.array([v.co[:] for v in L]); c0 = B.mean(0); quadril, joelho = (np.array(ro.data.bones[lado + k].head_local) for k in ('UpLeg', 'Leg')); n = len(L); r0 = np.linalg.norm(B[:, :2] - c0[:2], axis=1)
        e = next(e for e in L[0].link_edges if e.other_vert(L[0]) is L[1]); q = next(l for l in e.link_faces[0].loops if l.edge is e); direto = q.vert is L[0]; anel = [L]; zs = [*(alto + (joelho[2] - .02 - alto) * np.array((.18, .38, .58, .79, 1.))), joelho[2] + .05, joelho[2] + .13, joelho[2] + .21, joelho[2] + .29]; raios = np.interp(zs, [alto, joelho[2], zs[-1]], [r0.mean(), r0.mean() * .97, .062]); eixo = lambda z: c0 + (np.append(c0[:2] * .35 + (quadril[0] * .65, 0), quadril[2]) - c0) * (z - c0[2]) / (quadril[2] - c0[2])        # o joelho da Meshy fica fora do corpo: a perna sobe reta
        dirc = (B[:, :2] - c0[:2]) / r0[:, None]
        for z, r in zip(zs, raios): c = eixo(z); t = suave(alto, alto + .12, z); x = [bm.verts.new((*(c[:2] + d * (r * t + rr * r / r0.mean() * (1 - t))), z)) for d, rr in zip(dirc, r0)]; anel.append(x); [w[dl].__setitem__(g[lado + ('UpLeg' if z > joelho[2] else 'Leg')], 1.) for w in x]
        zz = [alto] + zs
        for k in range(len(anel) - 1):
            for i in range(n):
                j = (i + 1) % n; va, vb = ((zz[h] - alto) / (zz[-1] - alto) for h in (k, k + 1)); T = ((anel[k][i], i / n, va), (anel[k][j], (i + 1) / n, va), (anel[k + 1][j], (i + 1) / n, vb), (anel[k + 1][i], i / n, vb)); T = T[::-1] if direto else T
                for t in (T[:3], (T[0], T[2], T[3])):
                    f = bm.faces.new([w for w, _, _ in t]); f.smooth = True; f[zp] = PERNA
                    for l, (_, s, w) in zip(f.loops, t): l[ul].uv = ilha(PERNA, s, w)
        t = anel[-1][::-1] if direto else anel[-1]; f = bm.faces.new(t); f[zp] = PERNA
        for l in f.loops: l[ul].uv = ilha(PERNA, .5, 1.)
        bmesh.ops.triangulate(bm, faces=[f]); print('[carmem] perna', lado, 'corte em', round(alto, 3), 'tampa', len(tampa), 'anel', n, 'joelho', joelho.round(3), 'quadril', quadril.round(3))
        afina_perna(bm, zp, sg, joelho[2] - .02)


def afina_perna(bm, zp, sg, fim):
    """Da panturrilha ao joelho a perna afina por trás, com a canela parada, e só acima da barra vai um pouco para a frente."""
    L = [v for v in {v for f in bm.faces if f[zp] in (0, PERNA) for v in f.verts} if .20 < v.co.z < .80 and .0 < sg * v.co.x < .19 and math.hypot(v.co.x, v.co.y) < .19]; P = np.array([v.co[:] for v in L]); z = P[:, 2]; hs = np.arange(.21, .79, .01); T = []
    for h in hs:
        q = P[abs(z - h) < .013]; T.append((q[:, 1].min(), q[:, 1].max(), q[:, 0].mean()) if len(q) > 3 else (np.nan,) * 3)
    T = np.array(T); ok = ~np.isnan(T[:, 0]); frente, costas, meio = (np.interp(z, hs[ok], T[ok, k]) for k in range(3)); w = suave(.30, fim, z); b = np.clip((P[:, 1] - frente) / np.maximum(costas - frente, 1e-4), 0, 1)
    P[:, 1] -= RECUO[0] * w * b + RECUO[1] * suave(.33, fim, z); P[:, 0] = meio + (P[:, 0] - meio) * (1 - RECUO[2] * w)
    for v, p in zip(L, P): v.co = p
    print('[carmem] perna afinada', len(L), 'pontos, costas de', (costas.min() * 1000).round(), 'a', (costas.max() * 1000).round(), 'mm')


# ------------------------------------------------------------------------------------------- brincos no lóbulo
def brincos(o, bm, dl, zp):
    """O gancho pendia no ar, 9 mm abaixo da orelha: agora uma bolinha de ouro senta no lóbulo e o fio sai dela para a argola."""
    bm.verts.ensure_lookup_table(); bm.verts.index_update(); g = {k.name: k.index for k in o.vertex_groups}; joia = [g[k] for k in g if k.startswith('marca_')]; pele = [f for f in bm.faces if f[zp] != PELO and not any(k in v[dl] for k in joia for v in f.verts)]
    arv = BVHTree.FromPolygons([v.co[:] for v in bm.verts], [[v.index for v in f.verts] for f in pele])
    for l, s in (('E', 1), ('D', -1)):
        k = g['marca_' + l]; V = [v for v in bm.verts if k in v[dl]]; livres = set(V); pecas = []
        while livres:
            v = livres.pop(); K = [v]; fila = [v]
            while fila:
                for e in fila.pop().link_edges:
                    for w in e.verts:
                        if w in livres: livres.discard(w); K.append(w); fila.append(w)
            pecas.append(K)
        gancho = max(pecas, key=lambda K: max(v.co.z for v in K)); topo = min(v.co.z for v in gancho) + .0013; x0 = sum(v.co.x for v in gancho) / len(gancho); y0 = sum(v.co.y for v in gancho) / len(gancho)
        # o lóbulo: a orelha vista de lado, entre a quina de baixo e 8 mm acima
        L = [h[0] for z in np.arange(1.522, 1.545, .0015) for y in np.arange(-.034, .002, .002) for h in [arv.ray_cast(Vector((s * .16, y, z)), Vector((-s, 0, 0)), .20)] if h[0] is not None and s * h[0].x > .0655]
        q = [p for p in L if p.z < min(p.z for p in L) + .0075]; c = sum(q, Vector()) / len(q); h = arv.ray_cast(Vector((s * .16, c.y - .0015, c.z)), Vector((-s, 0, 0)), .20)[0]; baixo = min(p.z for p in L)
        print('[carmem] lóbulo', l, 'de', round(baixo, 4), 'meio', [round(x, 4) for x in c], 'pele', [round(x, 4) for x in h])
        b = h + Vector((s * .0008, -.0004, 0)); fim = Vector((h.x + s * .0010, h.y - .0006, baixo - .0040)); bmesh.ops.delete(bm, geom=gancho, context='VERTS')
        for K in pecas:
            if K is not gancho:
                for v in K: v.co += fim - Vector((x0, y0, topo))
        def tubo(pts, r, n=8):
            aneis = []
            for i, p in enumerate(pts):
                d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); a = d.cross(Vector((0, 1, 0)) if abs(d.y) < .9 else Vector((1, 0, 0))).normalized(); e = d.cross(a); an = [bm.verts.new(p + (a * math.cos(j * 2 * math.pi / n) + e * math.sin(j * 2 * math.pi / n)) * r[i]) for j in range(n)]; aneis.append(an)
                for v in an: v[dl][g['Head']] = 1.; v[dl][k] = 1.
            F = [bm.faces.new(t) for A, B in zip(aneis, aneis[1:]) for j in range(n) for t in ((A[j], A[(j + 1) % n], B[(j + 1) % n]), (A[j], B[(j + 1) % n], B[j]))] + [bm.faces.new((an[0], an[j], an[j + 1])) for an in (aneis[0], aneis[-1]) for j in range(1, n - 1)]
            for f in F: f.smooth = True
            bmesh.ops.recalc_face_normals(bm, faces=F)
        R = .0027; tubo([b + Vector((0, 0, R * math.cos(t))) for t in np.linspace(0, math.pi, 7)], [max(R * math.sin(t), .0002) for t in np.linspace(0, math.pi, 7)])        # a bolinha, metade dentro da pele
        tubo([b, b + Vector((s * .0014, -.0010, -.0022)), (b + fim) / 2 + Vector((s * .0014, -.0008, 0)), fim + Vector((0, 0, .0004))], [.0011] * 4)


# ------------------------------------------------------------------------------------------- babado do decote
def babado(bm, zp):
    """A aba do babado saía até 28 mm do peito e, deitada, furava o lençol: metade disso basta para ele ler como babado."""
    V = [v for v in bm.verts if v.co.y < -.10 and abs(v.co.x) < .14 and 1.24 < v.co.z < 1.33 and not any(f[zp] in (PELO, FUNDO) for f in v.link_faces)]; B = np.array([v.co[:] for v in V if 1.245 < v.co.z < 1.2625]); X = np.linspace(-.13, .13, 27)
    ya = np.array([B[np.abs(B[:, 0] - x) < .018, 1].min() if (np.abs(B[:, 0] - x) < .018).any() else np.nan for x in X]); ok = np.isfinite(ya); ya = np.interp(X, X[ok], ya[ok]); ya = np.convolve(np.pad(ya, 1, 'edge'), (.25, .5, .25), 'valid'); n, maior = 0, 0.
    for v in V:
        x, y, z = v.co; a = float(np.interp(x, X, ya)); sobe = float(np.interp(abs(x), (0, .03, .06, .09, .11), (.027, .029, .023, .019, .010))); peito = a + sobe * (z - 1.262) / .034 if z > 1.262 else a; e = peito - .002 - y
        k = float(.60 * suave(1.318, 1.300, z) * suave(1.255, 1.266, z) * suave(.130, .100, abs(x)))
        if e > 0 and k > 0: v.co.y += e * k; n += 1; maior = max(maior, e * k)
    print('[carmem] babado', n, 'pontos, até', round(maior * 1000, 1), 'mm para dentro')


# ------------------------------------------------------------------------------------------- mechas dos lados
# pontas da Meshy coladas na lateral, como cabides: lado, y, z e alcance
GANCHOS = ((-1, .076, 1.371, .026), (-1, .108, 1.224, .030), (-1, .119, 1.084, .024), (-1, .044, 1.489, .030), (1, .077, 1.384, .026), (1, .110, 1.227, .024), (1, .122, 1.085, .024), (1, -.039, 1.587, .022), (1, -.084, 1.577, .013))
LINHA = {}        # começo da frente do cabelo em cada altura, por lado: malha() mede, pinta() usa


def giro(P):
    """Graus em volta do pescoço: 0 na frente, 180 atrás, iguais dos dois lados."""
    return np.degrees(np.arctan2(np.abs(P[:, 0]), -(P[:, 1] - .02)))


def do_lado(P, tinta=False):
    """Quanto cada lugar é da lateral refeita (0 a 1). As costas, a franja, o cacho da frente e as pontas ficam como estavam. A tinta vai
    além do relevo: sobe até perto da risca, onde some aos poucos, e cobre atrás o nó que a pintura antiga tinha."""
    a, z = giro(P), P[:, 2]; esq = P[:, 0] > 0; fr = np.where(esq, np.maximum(suave(1.455, 1.49, z), suave(72, 88, a)), 1.)
    if not tinta: return fr * suave(42, 62, a) * suave(158, 132, a) * suave(1.600, 1.535, z) * suave(1.015, 1.060, z)
    fim = 152 + 14 * suave(1.32, 1.24, z) * suave(1.04, 1.10, z); m = suave(46, 54, a) * suave(fim + 3, fim - 5, a) * suave(.965, .990, z) * suave(1.655, 1.560, z)
    return fr * m * np.where(esq, np.maximum(suave(1.580, 1.560, z), suave(84, 104, a)), 1.)


def mecha(P):
    """Em que ponto de qual mecha se está: de 0 (vale) a 1 (crista), a posição corrida entre as mechas, para os fios, e o número dela."""
    a, z = giro(P), P[:, 2]; u = np.zeros(len(P)); D = P[:, 0] < 0
    for s, k in ((-1, D), (1, ~D)): zs, af = LINHA[s]; f = np.interp(z[k], zs, af); u[k] = (a[k] - f) / (172 - f)
    amp = .040 * suave(1.56, 1.36, z); u = u + amp * np.sin(2 * math.pi * (1.60 - z) / .148 + 2.2 * u + np.where(D, 0., 1.3)) + .010 * np.sin(2 * math.pi * z / .061 + 9 * u)
    q = np.empty(len(P)); n = np.zeros(len(P), int); fundo = np.ones(len(P))
    for s, k in ((-1, D), (1, ~D)):
        c = np.cumsum(np.array((0, .8, 1.15, .9, 1.25, .85, 1.1, .95, 1.2, 1.))) if s < 0 else np.cumsum(np.array((0, 1.1, .85, 1.2, .9, 1.1, .8, 1.2, .95, 1.))); c = c / c[7]; c = np.r_[c[0] - .2, c]; i = np.clip(np.searchsorted(c, u[k]) - 1, 0, len(c) - 2); q[k] = np.clip((u[k] - c[i]) / (c[i + 1] - c[i]), 0, 1); n[k] = i
        vale = i + (q[k] > .5); fundo[k] = .58 + .42 * suave(.25, .65, ruido(vale * 5.37 + 2 + 11 * (s > 0), z[k] * 8.5 + vale * 2.1, 17))        # cada vale se aprofunda e se desfaz ao longo do fio: as mechas se juntam e se abrem
    return 1 - np.abs(2 * q - 1) ** 2.2 * fundo, u, n


def mechas(bm, zp):
    """De lado o cabelo da Meshy era um volume derretido com ganchinhos colados. O lado direito vai para trás da orelha, o esquerdo abre um
    pouco, os ganchos somem num alisamento que não encolhe, e a lateral ganha mechas inteiras da raiz à ponta, no ritmo das costas."""
    pelo = lambda v: any(f[zp] == PELO for f in v.link_faces); bm.normal_update()
    # ---------------------------------------------------------------- abre a orelha
    zt = np.array((1.440, 1.460, 1.480, 1.500, 1.515, 1.530, 1.545, 1.560, 1.580, 1.605)); T = {-1: ((-.015, -.026, -.038, -.053, -.064, -.073, -.079, -.085, -.095, -.100), (0, .020, .034, .046, .055, .062, .058, .036, .012, 0), 0.), 1: ((-.063, -.063, -.067, -.075, -.085, -.095, -.095, -.100, -.105, -.110), (0, .004, .013, .024, .031, .037, .032, .018, .004, 0), .009)}
    for v in bm.verts:
        if not (1.44 < v.co.z < 1.605 and abs(v.co.x) > .045 and v.co.y < .10) or not pelo(v): continue
        s = 1 if v.co.x > 0 else -1; yf, d, fora = T[s]; yf, d = float(np.interp(v.co.z, zt, yf)), float(np.interp(v.co.z, zt, d)); dentro = float(suave(-.2, .35, -s * v.normal.x)); fim = .095 * (1 - dentro) + .004 * dentro
        if any(f[zp] != PELO for f in v.link_faces): continue
        k = float(np.clip((fim - v.co.y) / (fim - yf), 0, 1.)); v.co.y += d * k; v.co.x += s * fora * k * d / .037
    # ---------------------------------------------------------------- malha mais fina só ali
    lado = lambda V: do_lado(np.array([v.co[:] for v in V])); V = [v for v in bm.verts if pelo(v)]; m = dict(zip(V, lado(V))); E = [e for e in bm.edges if all(f[zp] == PELO for f in e.link_faces) and min(m.get(v, 0) for v in e.verts) > .25 and e.calc_length() > .0105]
    bmesh.ops.subdivide_edges(bm, edges=E, cuts=1, use_grid_fill=False); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    V = [v for v in bm.verts if pelo(v)]; ix = {v: i for i, v in enumerate(V)}; P = np.array([v.co[:] for v in V]); A = np.array([(ix[e.verts[0]], ix[e.verts[1]]) for e in bm.edges if e.verts[0] in ix and e.verts[1] in ix]); n = len(V); g = np.maximum(np.bincount(A.ravel(), minlength=n), 1)
    media = lambda X: np.stack([np.bincount(A[:, 0], X[A[:, 1], k], n) + np.bincount(A[:, 1], X[A[:, 0], k], n) for k in range(X.shape[1])], 1) / g[:, None]
    livre = np.array([all(f[zp] == PELO for f in v.link_faces) for v in V]) * 1.
    for _ in range(3): livre = np.minimum(livre, media(livre[:, None])[:, 0] * 1.15)
    # ---------------------------------------------------------------- ganchos fora: a pele do cabelo se fecha por cima de cada um
    gancho = np.zeros(n)
    for s, y, z, r in GANCHOS: gancho = np.maximum(gancho, suave(r, r * .62, np.hypot(P[:, 1] - y, P[:, 2] - z)) * (s * P[:, 0] > .07))
    gancho *= np.array([all(f[zp] == PELO for f in v.link_faces) for v in V])
    for _ in range(500): P = P + .9 * gancho[:, None] * (media(P) - P)
    franja = suave(.050, .028, np.linalg.norm(P - (.122, -.035, 1.590), axis=1)); w = livre * np.maximum(suave(.05, .6, do_lado(P)), franja); antes = P.copy()
    for _ in range(45):
        for f in (.55, -.575): P = P + f * w[:, None] * (media(P) - P)
    print('[carmem] mechas: arestas partidas', len(E), 'pontos', n, 'alisa até', round(float(np.linalg.norm(P - antes, axis=1).max()) * 1000, 1), 'mm')
    # ---------------------------------------------------------------- linha da frente e relevo
    a = giro(P)
    for s in (-1, 1):
        zs = np.arange(.96, 1.62, .02); af = []
        for z in zs: k = (np.sign(P[:, 0]) == s) & (np.abs(P[:, 2] - z) < .016) & (a > 40) & ((s < 0) | (z > 1.47) | (a > 80)); af.append(np.percentile(a[k], 3) if k.sum() > 4 else np.nan)
        af = np.array(af); ok = np.isfinite(af); af = np.interp(zs, zs[ok], af[ok])
        for _ in range(4): af = np.convolve(np.pad(af, 1, 'edge'), (.25, .5, .25), 'valid')
        LINHA[s] = zs, af; print('[carmem] frente do cabelo', s, af.round(0).tolist())
    for v, p in zip(V, P): v.co = p
    bm.normal_update(); N = np.array([v.normal[:] for v in V]); N[:, 2] *= .3; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-9; eixo = P * (1, 1, 0) - (0, .02, 0); eixo /= np.linalg.norm(eixo, axis=1)[:, None]; fora = suave(.05, .5, (N * eixo).sum(1)); p, _, _ = mecha(P); k = livre * do_lado(P) * fora; P = P + N * (k * (.0075 * (p - .62)))[:, None]
    for v, q in zip(V, P): v.co = q


# ------------------------------------------------------------------------------------------- o cacho da frente
SOLTO = 1.420        # daqui para baixo o cacho da frente, do lado esquerdo dela, é uma peça à parte; dali para cima emenda no resto do cabelo


def do_cacho(P, A, pelo):
    """Os pontos do cacho da frente abaixo de SOLTO: a peça de cabelo que tem a ponta diante do peito."""
    k = pelo & (P[:, 2] < SOLTO); pai = np.arange(len(P))
    def r(a):
        while pai[a] != a: pai[a] = pai[pai[a]]; a = pai[a]
        return a
    for a, b in A[k[A].all(1)].tolist(): pai[r(a)] = r(b)
    q = np.where(k & (P[:, 0] > .05) & (P[:, 1] < -.12))[0]; t = r(int(q[np.argmin(P[q, 2])])); return np.array([i for i in np.where(k)[0] if r(i) == t])


def afasta(bm, zp, folga=.010, largo=.032):
    """O cabelo das costas e dos lados nascia costurado na manga e no ombro, a 4 mm do pano: sai para trás e para fora, junto com o fundo dele,
    até sobrar folga; em volta a mudança se desfaz devagar, e o desenho das mechas não muda."""
    bm.verts.ensure_lookup_table(); bm.verts.index_update(); bm.normal_update(); pelo = np.array([any(f[zp] in (PELO, FUNDO) for f in v.link_faces) for v in bm.verts]); P = np.array([v.co[:] for v in bm.verts]); A = np.array([(e.verts[0].index, e.verts[1].index) for e in bm.edges]); cacho = np.zeros(len(P), bool); cacho[do_cacho(P, A, pelo)] = True
    pano = [f for f in bm.faces if not any(pelo[v.index] for v in f.verts) and f[zp] in (0, MANGA) and .95 < f.calc_center_median().z < 1.45 and abs(f.calc_center_median().x) > .10]; arv = BVHTree.FromPolygons(P.tolist(), [[v.index for v in f.verts] for f in pano])
    k = np.where(pelo & ~cacho & (P[:, 2] > 1.0) & (P[:, 2] < 1.47) & (np.abs(P[:, 0]) > .08) & (giro(P) > 72))[0]; pede = np.zeros(len(k)); rumo = np.zeros((len(k), 3))
    for i, v in enumerate(k):
        q, m, _, d = arv.find_nearest(Vector(P[v]), .05)
        if q is None: continue
        s = (Vector(P[v]) - q).dot(m); t = d if s > 0 else -d; pede[i] = np.clip(folga - t, 0, .017) * suave(1.45, 1.40, P[v, 2])
    x = np.sign(P[k, 0]); rumo = np.stack([.45 * x, np.full(len(k), .89), np.zeros(len(k))], 1); D = np.zeros(len(P)); perto = np.where(pelo & ~cacho & (P[:, 2] < 1.52))[0]; tem = pede > 0
    for i in range(0, len(perto), 400): j = perto[i:i + 400]; d2 = ((P[j][:, None] - P[k[tem]][None]) ** 2).sum(2); D[j] = (pede[tem] * np.exp(-d2 / (2 * largo ** 2))).max(1)
    n = len(P); ct = np.maximum(np.bincount(A.ravel(), minlength=n), 1)
    for _ in range(12): D = np.where(pelo & ~cacho, .5 * D + .5 * (np.bincount(A[:, 0], D[A[:, 1]], n) + np.bincount(A[:, 1], D[A[:, 0]], n)) / ct, 0)
    alto = suave(1.50, 1.43, P[:, 2]); lado = np.tanh(P[:, 0] / .05); Q = P + (D * alto)[:, None] * np.stack([.45 * lado, np.full(n, .89), np.zeros(n)], 1)
    for v, p in zip(bm.verts, Q): v.co = p
    print('[carmem] afasta da manga', int(tem.sum()), 'de', len(k), 'pontos; pedia até', round(float(pede.max()) * 1000, 1), 'mm, mediana', round(float(np.median(pede[tem])) * 1000, 1), '; anda até', round(float((D * alto).max()) * 1000, 1))


def pousa(bm, zp, folga=.0135):
    """O cacho entrava até 10 mm no ombro e no babado já em repouso: cada altura dele sai inteira para a frente, sem mudar de grossura, até
    passar por fora do pano com folga; a mudança se desfaz acima do ombro."""
    bm.verts.ensure_lookup_table(); bm.verts.index_update(); bm.normal_update(); pelo = np.array([any(f[zp] in (PELO, FUNDO) for f in v.link_faces) for v in bm.verts]); P = np.array([v.co[:] for v in bm.verts]); A = np.array([(e.verts[0].index, e.verts[1].index) for e in bm.edges]); q = do_cacho(P, A, pelo)
    arv = BVHTree.FromPolygons(P.tolist(), [[v.index for v in f.verts] for f in bm.faces if not any(pelo[v.index] for v in f.verts)]); zs = np.arange(1.215, 1.4301, .01); falta = np.zeros(len(zs)); rumo = np.array((.25, -1., 0)) / math.hypot(.25, 1)
    def precisa(p):
        """Quanto andar no rumo para ficar folga à frente do pano."""
        h = arv.ray_cast(Vector(p + rumo * .20), Vector(-rumo), .26); return folga - (p - np.array(h[0])) @ rumo if h[0] is not None else 0.
    d = np.array([precisa(P[i]) for i in q])
    for i, z in enumerate(zs): k = np.abs(P[q, 2] - z) < .011; falta[i] = max(0., np.percentile(d[k], 97)) if k.sum() > 2 else np.nan
    ok = np.isfinite(falta); falta = np.interp(zs, zs[ok], falta[ok]); cru = falta.copy()
    for _ in range(3): falta = np.maximum(falta, np.convolve(np.pad(falta, 1, 'edge'), (.25, .5, .25), 'valid'))
    for _ in range(6): falta = np.convolve(np.pad(falta, 1, 'edge'), (.25, .5, .25), 'valid')
    dentro = np.zeros(len(P), bool); dentro[q] = True; perto = pelo & (P[:, 2] >= SOLTO) & (P[:, 0] > 0) & (P[:, 2] < 1.52); a = giro(P); m = np.where(dentro, 1., perto * suave(1.50, 1.42, P[:, 2]) * suave(95, 70, a)); s = m * np.interp(P[:, 2], zs, falta); Q = P + s[:, None] * rumo
    for v, p in zip(bm.verts, Q): v.co = p
    print('[carmem] cacho da frente', len(q), 'pontos; sai', (falta[::3] * 1000).round(1).tolist(), 'mm; pedia', (cru[::3] * 1000).round(1).tolist())


# ------------------------------------------------------------------------------------------- mãos
def secao(E, V, lin, U, S, H):
    """Meio e largura (no lado s e no lado n) de um dedo em cada altura: o corte exato da malha, e não os pontos soltos dela."""
    R = []
    for x in lin:
        a, b = U[E[:, 0]] - x, U[E[:, 1]] - x; k = a * b <= 0; t = a[k] / np.where(np.abs(a[k] - b[k]) < 1e-9, 1, a[k] - b[k]); i, j = E[k].T
        if k.sum() < 4: R.append((np.nan,) * 4); continue
        p, q = S[i] + (S[j] - S[i]) * t, H[i] + (H[j] - H[i]) * t; R.append(((p.min() + p.max()) / 2, (q.min() + q.max()) / 2, np.ptp(p) / 2, np.ptp(q) / 2))
    return np.array(R)


def maos_finas(o, ro):
    """Os dedos da Meshy eram gomos de 13 a 21 mm, com nós tortos e ponta quadrada. Cada um passa a ser um tubo afilado em volta da MESMA linha do
    meio (as falanges e os ossos continuam servindo), com o comprimento de antes; a malha dele ganha pontos para a volta ficar redonda. O dorso da
    ponta lê um lugar próprio da pintura (ILHA[UNHA]), onde a unha é desenhada."""
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); viz = [[] for _ in P]
    for e in me.edges: a, b = e.vertices; viz[a].append(b); viz[b].append(a)
    D = []
    for osso, dir_ in (('LeftHand', False), ('RightHand', True)):
        R = _mao(o, ro, osso, dir_, P, viz)[1]; g = R['ossos']; f, s, n, b0 = g['f'], g['s'], g['n'], g['b0']; MAOS[osso] = dict(R=R, pontos=[])
        k = o.vertex_groups[osso].index; M = np.array([max([x.weight for x in v.groups if x.group == k] or [0]) for v in me.vertices]) > .5; U = (P - b0) @ f; polegar = np.zeros(len(P), bool); polegar[g['polegar']['v']] = True; pontas = [d['v'][int(np.argmax(U[d['v']]))] for d in g['dedos']]; MAOS[osso]['toda'] = M & (U > .030)
        for d, i in zip(g['dedos'], pontas):        # cada dedo desce até onde se solta dos vizinhos: o mindinho começa bem antes dos outros
            d['tubo'], d['raiz'] = d['v'], g['corte']
            for c in np.arange(g['corte'], g['corte'] - .035, -.0015):
                G = next(q for q in mor_mao.grupos(viz, M & ~polegar & (U > c)) if i in q)
                if any(j in G for j in pontas if j != i): break
                d['tubo'], d['raiz'] = G, c
        for k, d in enumerate(g['dedos']): D.append(dict(v=d['v'], tubo=d['tubo'], b0=b0, f=f, s=s, n=n, ponta=d['ponta'], base=d['raiz'], esc=(.86, .96, 1., 1.)[k], polegar=False, osso=osso))
        t = g['polegar']; v0 = t['dir']; pad = np.cross(t['eixo'], v0); pad /= np.linalg.norm(pad); pad += .4 * n; pad -= v0 * (pad @ v0); pad /= np.linalg.norm(pad); l = np.cross(v0, pad); D.append(dict(v=t['v'], tubo=t['v'], b0=t['base'], f=v0, s=l, n=pad, ponta=float(((P[t['v']] - t['base']) @ v0).max()), base=.012, esc=1.16, polegar=True, osso=osso))
    # ---------------------------------------------------------------- malha mais fina, só nos dedos
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); antes = len(bm.verts); cam = [bm.verts.layers.float.new('dedo%d' % i) for i in range(len(D))]; so = [bm.verts.layers.float.new('so%d' % i) for i in range(len(D))]
    for c, d in zip(cam, D):
        for i in d['tubo']: bm.verts[i][c] = 1.
    cam.append(bm.verts.layers.float.new('mao'))
    for r in MAOS.values():
        for i in np.where(r['toda'])[0]: bm.verts[i][cam[-1]] = 1.
    for c, d in zip(so, D):
        for i in d['v']: bm.verts[i][c] = 1.
    # em cada mindinho a pele se cruzava consigo mesma numa aresta de quatro faces: um nó, que virava risco preto
    for _ in range(8):
        E = [e for e in bm.edges if len(e.link_faces) > 2 and e.verts[0][cam[-1]] > .5]
        if not E: break
        bmesh.ops.pointmerge(bm, verts=list(E[0].verts), merge_co=(E[0].verts[0].co + E[0].verts[1].co) / 2)
    for maior in (.0062, .0050):
        E = [e for e in bm.edges if e.calc_length() > maior and (any(min(e.verts[0][c], e.verts[1][c]) > .99 for c in cam) or min(e.verts[0][cam[-1]], e.verts[1][cam[-1]]) > .99 and e.calc_length() > maior * 1.3)]
        bmesh.ops.subdivide_edges(bm, edges=E, cuts=1, use_grid_fill=False); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    zp = bm.faces.layers.int['zxp']; bm.verts.ensure_lookup_table(); bm.verts.index_update(); P = np.array([v.co[:] for v in bm.verts]); A = np.array([(e.verts[0].index, e.verts[1].index) for e in bm.edges]); n_ = len(P); ct = np.maximum(np.bincount(A.ravel(), minlength=n_), 1); media = lambda X: np.stack([np.bincount(A[:, 0], X[A[:, 1], k], n_) + np.bincount(A[:, 1], X[A[:, 0], k], n_) for k in range(3)], 1) / ct[:, None]
    Q = P.copy(); ul = bm.loops.layers.uv.active; x0, y0, x1, y1 = ILHA[UNHA]; med = []; unhas = 0
    for c, d in zip(cam, D):
        M = np.array([v[c] for v in bm.verts]); den = M > .99; E = A[den[A].all(1)]; q = P - d['b0']; U, S, H = q @ d['f'], q @ d['s'], q @ d['n']; pt = d['ponta']; cap = (.0085 if d['polegar'] else .0072) * d['esc']
        lin = np.arange(d['base'] + (.022 if d['polegar'] else .010), pt - .003, .002); R = secao(E, P, lin, U, S, H); ok = np.isfinite(R).all(1); cs, cn = (np.polyfit(lin[ok], R[ok, i], g_) for i, g_ in ((0, 1), (1, 2))); y = lambda x: np.clip(x, d['base'], pt - cap)
        # a grossura, em mm, da ponta para a base: ponta, última junta, junta do meio, base
        if d['polegar']: larg_ = lambda x: .001 * np.interp((pt - x) * 1000, (6, 14, 24, 32, 42, 52, 62), (5.9, 6.7, 6.8, 7.4, 8.2, 10., 12.5)); alto_ = lambda x: .001 * np.interp((pt - x) * 1000, (6, 14, 24, 32, 42, 52, 62), (4.6, 5.6, 6.0, 6.9, 8.2, 10., 12.5))
        else: larg_ = lambda x: .001 * d['esc'] * np.interp((pt - x) * 1000, (5, 12, 22, 32, 44, 56, 72, 82), (4.9, 5.5, 5.75, 5.9, 6.5, 6.9, 8.0, 9.0)); alto_ = lambda x: .001 * d['esc'] * np.interp((pt - x) * 1000, (5, 12, 22, 32, 44, 56, 72, 82), (4.1, 4.9, 5.4, 5.6, 6.3, 6.9, 8.2, 9.5))
        w = np.where(den, suave(d['base'], d['base'] + (.042 if d['polegar'] else .026), U), 0.); viva = np.where(w > .001)[0]
        def molda(X):
            q = X[viva] - d['b0']; u, a, b = q @ d['f'], q @ d['s'], q @ d['n']; c0 = pt - cap; uu = np.minimum(u, c0); a, b = a - np.polyval(cs, y(uu)), b - np.polyval(cn, y(uu)); ls, ln = larg_(uu), alto_(uu); z = np.maximum(u - c0, 0) / cap
            r = np.sqrt((a / ls) ** 2 + (b / ln) ** 2 + z ** 2); r = np.maximum(r, 1e-4); nu = np.where(u > c0, c0 + cap * z / r, u); a, b = a / r, b / r
            return d['b0'] + nu[:, None] * d['f'] + (a + np.polyval(cs, y(uu)))[:, None] * d['s'] + (b + np.polyval(cn, y(uu)))[:, None] * d['n']
        X = Q.copy()
        for volta in range(14):
            X[viva] += w[viva, None] * (molda(X) - X[viva])
            if volta < 13: X += (.5 * w)[:, None] * (media(X) - X)
        # onde o dedo encontra a palma o gomo antigo se desfaz sem encolher, um pouco para dentro da palma também
        viz_ = den * 1.
        for _ in range(7): viz_ = np.maximum(viz_, media(np.repeat(viz_[:, None], 3, 1))[:, 0] > .1)
        faixa = viz_ * suave(d['base'] - .026, d['base'] - .006, U) * suave(d['base'] + (.045 if d['polegar'] else .030), d['base'] + .012, U)
        for _ in range(26):
            for f_ in (.5, -.52): X += (f_ * faixa)[:, None] * (media(X) - X)
        Q = X; med.append((round(float(np.median(R[ok, 2])) * 2000, 1), round(float(np.median(larg_(lin[ok]))) * 2000, 1)))
        # o dorso da ponta: lugar próprio na pintura, na medida do dedo
        q = Q - d['b0']; u, a, b = q @ d['f'], q @ d['s'], q @ d['n']; m = (a - np.polyval(cs, y(u))) / larg_(np.minimum(u, pt - cap)); h = (b - np.polyval(cn, y(u))) / alto_(np.minimum(u, pt - cap)); longo = UNHA_MM[d['polegar']] * d['esc'] / 1000; v_ = (pt - u) / longo; pode = den & (h < .12) & (v_ < 1.0)
        for f in bm.faces:
            if all(pode[v.index] for v in f.verts):
                f[zp] = UNHA; unhas += 1
                for l in f.loops: i = l.vert.index; l[ul].uv = ((x0 + (x1 - x0) * (.5 + .5 * m[i] / 1.08)) / TAM, (y1 - (y1 - y0) * np.clip(v_[i], 0, 1)) / TAM)
    # o dorso e a palma, com os pontos novos, perdem as facetas de antes
    faixa = np.zeros(n_)
    for osso in MAOS: g = MAOS[osso]['R']['ossos']; U = (P - g['b0']) @ g['f']; k = np.array([v[cam[-1]] for v in bm.verts]) * (np.sign(P[:, 0]) == np.sign(g['b0'][0])); faixa = np.maximum(faixa, k * suave(.030, .046, U) * suave(g['corte'] + .012, g['corte'] - .004, U))
    for _ in range(16):
        for f_ in (.5, -.515): Q = Q + (f_ * faixa)[:, None] * (media(Q) - Q)
    # triângulo que virou do avesso na raiz de um dedo se desdobra
    T = np.array([[v.index for v in f.verts] for f in bm.faces]); T = T[np.isin(T, np.where(np.any([[v[c] > .5 for v in bm.verts] for c in cam], 0))[0]).all(1)]; total = 0
    for _ in range(12):
        N = np.cross(Q[T[:, 1]] - Q[T[:, 0]], Q[T[:, 2]] - Q[T[:, 0]]); vn = np.stack([np.bincount(T.ravel(), np.repeat(N[:, k], 3), n_) for k in range(3)], 1); vn = media(vn) + vn; vn /= np.linalg.norm(vn, axis=1)[:, None] + 1e-15; N /= np.linalg.norm(N, axis=1)[:, None] + 1e-15; mau = (N * vn[T].mean(1)).sum(1) < .25
        if not mau.any(): break
        w = np.zeros(n_); w[T[mau]] = 1; w = np.maximum(w, .7 * (media(np.repeat(w[:, None], 3, 1))[:, 0] > 0)); total = max(total, int(mau.sum()))
        for _ in range(4): Q = Q + (.6 * w)[:, None] * (media(Q) - Q)
    print('[carmem] mãos: dobras desfeitas', total, 'restam', int(mau.sum()))
    for v, p in zip(bm.verts, Q): v.co = p
    for c, d in zip(so, D): MAOS[d['osso']]['pontos'].append(np.array([v.co[:] for v in bm.verts if v[c] > .99]))
    for c in ['mao'] + [k % i for i in range(len(D)) for k in ('dedo%d', 'so%d')]: bm.verts.layers.float.remove(bm.verts.layers.float[c])
    bm.normal_update(); bm.to_mesh(me); bm.free(); me.update(); print('[carmem] mãos: pontos', antes, '->', len(me.vertices), 'largura mm', med, 'faces de unha', unhas)


UNHA_MM = {False: 17., True: 19.}
MAOS = {}        # as juntas medidas na malha de antes: com mais pontos mor_mao acharia outro polegar, e os ossos mudariam de lugar


def mao(o, ro, osso, direita, P, viz):
    """O que mor_mao.mao mediu antes de os dedos afinarem, com os pontos da malha de agora (achados pelo lugar: ninguém mais mexe nas mãos)."""
    if osso not in MAOS: return _mao(o, ro, osso, direita, P, viz)
    from mathutils.kdtree import KDTree
    R = dict(MAOS[osso]['R']); g = dict(R['ossos']); t = KDTree(len(P)); [t.insert(p, i) for i, p in enumerate(P.tolist())]; t.balance(); R['ossos'] = g; b0 = g['b0']; g['u'], g['S'], g['H'] = (P - b0) @ g['f'], (P - b0) @ g['s'], (P - b0) @ g['n']
    def acha(pts): L = [t.find_range(p, 2e-6) for p in pts.tolist()]; assert all(L), 'dedo perdido: ' + osso; return np.array(sorted({i for l in L for _, i, _ in l}))
    *dedos, pol = MAOS[osso]['pontos']; g['dedos'] = [dict(d, v=acha(p)) for d, p in zip(g['dedos'], dedos)]; g['polegar'] = dict(g['polegar'], v=acha(pol)); g['grosso'] = g['grosso'] * .82; print('[carmem] mão', osso, 'dedos', [len(d['v']) for d in g['dedos']], 'polegar', len(g['polegar']['v'])); return np.zeros_like(P), R


import mor_mao
_mao = mor_mao.mao; mor_mao.mao = mao


# -------------------------------------------------------------------------------------------- pintura
def rasteriza(P, F, uv, quais, W, H, folga=.03):
    """Os pontos da pintura de cada face pedida: linha, coluna, face e lugar no corpo. Cada ponto é da face que o contém melhor."""
    L = []
    for t in quais:
        a, b, c = uv[t] * (W, H) - .5; lo = np.floor(np.minimum(np.minimum(a, b), c)).astype(int); hi = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int); X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9: continue
        w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; w0 = 1 - w1 - w2; m = np.minimum(np.minimum(w0, w1), w2); k = m > -folga
        if k.any(): q = w0[k, None] * P[F[t, 0]] + w1[k, None] * P[F[t, 1]] + w2[k, None] * P[F[t, 2]]; L.append(np.c_[np.clip(Y[k], 0, H - 1), np.clip(X[k], 0, W - 1), np.full(k.sum(), t), m[k], q])
    T = np.concatenate(L); T = T[np.argsort(-T[:, 3], kind='stable')]; _, i = np.unique(T[:, 0] * W + T[:, 1], return_index=True); T = T[i]; return T[:, 0].astype(int), T[:, 1].astype(int), T[:, 2].astype(int), T[:, 4:7]


def dos_vizinhos(Q, S, cor, k=6):
    """A cor de cada lugar Q pela dos pontos bons mais próximos no corpo (não na pintura)."""
    from mathutils.kdtree import KDTree
    if len(S) > 60000: e = np.random.RandomState(3).permutation(len(S))[:60000]; S, cor = S[e], cor[e]
    t = KDTree(len(S)); [t.insert(p, i) for i, p in enumerate(S.tolist())]; t.balance(); R = np.zeros((len(Q), 3)); D = np.zeros(len(Q))
    for i, q in enumerate(Q.tolist()): v = t.find_n(q, k); w = np.array([1 / (d + 8e-4) for _, _, d in v]); R[i] = (cor[[j for _, j, _ in v]] * w[:, None]).sum(0) / w.sum(); D[i] = v[0][2]
    return R, D


def ruido(x, y, semente=0):
    """Ruído liso de 0 a 1."""
    g = np.random.RandomState(semente).rand(64, 64); xi, yi = np.floor(x).astype(int), np.floor(y).astype(int); u, v = x - xi, y - yi; u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v); q = lambda i, j: g[(yi + j) % 64, (xi + i) % 64]
    return (q(0, 0) * (1 - u) + q(1, 0) * u) * (1 - v) + (q(0, 1) * (1 - u) + q(1, 1) * u) * v


PRETO, VINHO, COURO, OURO = np.array((.137, .131, .135)), np.array((.498, .045, .165)), np.array((.835, .62, .42)), np.array((.755, .545, .29))


def maxilar(o):
    """A emenda da face nova com a pele de antes fazia caroços do lóbulo ao queixo, e o contorno pingava pontos pretos neles."""
    me = o.data; n = len(me.vertices); P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[0] for l in me.uv_layers[0].data]).reshape(-1, 3); Z = np.zeros(len(F), int); me.attributes['zxp'].data.foreach_get('value', Z)
    nova = uv.mean(1) > .5; vn, vv = np.zeros(n, bool), np.zeros(n, bool); vn[F[nova]] = True; vv[F[~nova]] = True; costura = P[vn & vv]; pelo = np.zeros(n, bool); pelo[F[Z == PELO]] = True; g = np.array([v.index for v in o.vertex_groups if v.name.startswith('marca_')]); joia = np.array([any(k.group in g for k in v.groups) for v in me.vertices])
    d = np.array([np.linalg.norm(costura - p, axis=1).min() if p[2] > 1.44 else 9 for p in P]); alto = suave(1.535, 1.570, P[:, 2]); w = suave(.030, .008, d) * (1 - alto) + suave(.007, .002, d) * alto; w *= suave(-.026, -.040, P[:, 1]) * suave(1.452, 1.466, P[:, 2]) * suave(1.625, 1.600, P[:, 2]) * suave(.022, .034, np.hypot(P[:, 0], P[:, 2] - 1.512)) * ~(pelo | joia)
    A = np.array([e.vertices[:] for e in me.edges]); ct = np.maximum(np.bincount(A.ravel(), minlength=n), 1); Q = P.copy()
    for _ in range(40):
        for f in (.5, -.515): Q = Q + f * w[:, None] * (np.stack([np.bincount(A[:, 0], Q[A[:, 1], k], n) + np.bincount(A[:, 1], Q[A[:, 0], k], n) for k in range(3)], 1) / ct[:, None] - Q)
    # por baixo do queixo a pele era quase plana e mostrava duas beiras de frente, com dois fios de contorno: ela sobe até ficar atrás da primeira
    cr = np.cross(Q[F[:, 1]] - Q[F[:, 0]], Q[F[:, 2]] - Q[F[:, 0]]); N = np.stack([np.bincount(F.ravel(), np.repeat(cr[:, k], 3), n) for k in range(3)], 1); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-12
    b = suave(-.35, -.75, N[:, 2]) * suave(-.018, -.036, Q[:, 1]) * suave(1.462, 1.470, Q[:, 2]) * suave(1.520, 1.505, Q[:, 2]) * suave(.016, .032, np.abs(Q[:, 0])) * suave(.070, .058, np.abs(Q[:, 0])) * ~(pelo | joia)
    for _ in range(4): b = .4 * b + .6 * ((np.bincount(A[:, 0], b[A[:, 1]], n) + np.bincount(A[:, 1], b[A[:, 0]], n)) / ct * ~(pelo | joia))
    Q[:, 2] += .0060 * b; print('[carmem] debaixo do queixo', int((b > .1).sum()), 'pontos')
    # diante da orelha direita a beirada do cabelo entrava e saía da pele e deixava lascas de contorno: ela pousa inteira por cima
    arv = BVHTree.FromPolygons(Q.tolist(), F[Z == 0].tolist()); perto = np.nonzero(pelo & (Q[:, 0] < -.05) & (Q[:, 1] > -.095) & (Q[:, 1] < -.012) & (Q[:, 2] > 1.532) & (Q[:, 2] < 1.60))[0]; d = np.zeros(n); fora = np.zeros((n, 3))
    for i in perto:
        q, m, _, _ = arv.find_nearest(Vector(Q[i]), .02)
        if q is None or m.x > -.2: continue
        falta = (.0032 if N[i, 0] < -.1 else .0004) - (Vector(Q[i]) - q).dot(m)
        if 0 < falta < .012: d[i] = falta; fora[i] = m
    Q += fora * d[:, None]; print('[carmem] beirada da orelha', int((d > 0).sum()), 'pontos, até', round(float(d.max()) * 1000, 1), 'mm')
    me.vertices.foreach_set('co', Q.astype(np.float32).ravel()); me.update(); print('[carmem] maxilar', int((w > .1).sum()), 'pontos, até', round(float(np.linalg.norm(Q - P, axis=1).max()) * 1000, 1), 'mm')


def tempora(o):
    """Na têmpora esquerda uma face que é pele, entre o canto do olho e a franja, vinha pintada de cabelo: uma cunha escura solta na bochecha."""
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); Z = np.zeros(len(F), int); me.attributes['zxp'].data.foreach_get('value', Z); C = P[F].mean(1); N = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); pele = np.zeros(len(P), bool); pele[F[Z == 0]] = True; u = me.uv_layers[0].data
    k = np.where((Z == PELO) & pele[F].all(1) & (N[:, 0] > 0) & (C[:, 0] > .055) & (C[:, 1] > -.09) & (C[:, 1] < -.03) & (C[:, 2] > 1.555) & (C[:, 2] < 1.60))[0]
    for f in k:        # a cor da pele vizinha mais comprida em comum
        g = max((g for g in np.where((Z == 0) & (np.isin(F, F[f]).sum(1) == 2))[0]), key=lambda g: np.isin(F[g], F[f]).sum() * 10 + N[g] @ N[f] / np.linalg.norm(N[g]) / np.linalg.norm(N[f])); m = sum((u[3 * int(g) + i].uv.copy() for i in range(3)), Vector((0, 0))) / 3; onde = {int(v): u[3 * int(g) + i].uv.copy() for i, v in enumerate(F[g])}
        for i, v in enumerate(F[f]): u[3 * int(f) + i].uv = m + (onde.get(int(v), m) - m) * .8
        Z[f] = 0
    me.attributes['zxp'].data.foreach_set('value', Z.astype(np.int32)); print('[carmem] têmpora', len(k), 'faces de pele')


def bico(px, P, F, uv, Z, C):
    """O debrum de baixo do espartilho acabava em duas pontas soltas: fecha o bico numa linha só, com o vermelho do corpete por cima dela."""
    H, W = px.shape[:2]; f = np.where(np.isin(Z, (0, CORPETE)) & (np.abs(C[:, 0]) < .09) & (C[:, 1] < -.08) & (C[:, 2] > .96) & (C[:, 2] < 1.07))[0]; y, x, _, q = rasteriza(P, F, uv, f, W, H, .5); c = px[y, x, :3].copy(); X, z = q[:, 0], q[:, 2]; r = np.maximum(c[:, 0], 1e-3)
    ouro = (c[:, 0] > .62) & (c[:, 1] / r > .58) & (c[:, 2] / r < .6) & (np.abs(X) > .035) & (np.abs(X) < .075) & (z > 1.0); verm = (c[:, 1] / r < .22) & (c[:, 0] > .45) & (np.abs(X) > .030) & (z > 1.035) & (z < 1.055); to, tv = np.median(c[ouro], 0), np.median(c[verm], 0)
    ap = .0015; dx = X - ap; linha = .9965 + (np.where(dx < 0, .548, .428)) * (np.sqrt(dx ** 2 + .006 ** 2) - .006); e = z - linha; mm = .0006; lado = suave(-.030, -.023, X) * suave(.034, .027, X)
    m = lado * suave(-mm, mm, e) * suave(1.0275, 1.0245, z); k = tv * (.90 + .10 * suave(0, .012, e))[:, None]; c = c * (1 - m)[:, None] + k * m[:, None]                                        # por cima: o corpete
    m = .55 * lado * suave(-.0085, -.0045, e) * (e < 0); c = c * (1 - m)[:, None]                                                  # por baixo: a sombra dele na saia
    m = lado * suave(.0044 + mm, .0044 - mm, np.abs(e)); k = to * (1.06 - .20 * suave(.0010, -.0040, e) + .10 * (ruido(X * 900 + 9, z * 160, 31) - .5))[:, None]; c = c * (1 - m)[:, None] + k * m[:, None]; px[y, x, :3] = np.clip(c, 0, 1); print('[carmem] bico', len(y), 'pontos; ouro', to.round(2), 'vermelho', tv.round(2))


def formas(o, ros, cab):
    """Nem na testa nem no liso da bochecha a casca do contorno pode pingar: ali o traço é desligado (camada boca > 0,02)."""
    me = o.data; n = len(me.vertices); P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); N = np.array([v.normal[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); Z = np.zeros(len(F), int); me.attributes['zxp'].data.foreach_get('value', Z)
    pelo = np.zeros(n, bool); pelo[F[Z == PELO]] = True; X, y, z = np.abs(P[:, 0] - ros.meio), P[:, 1], P[:, 2]; oz = ros.origem[1]; testa = (X < .075) & (z > oz + .020) & (z < oz + .10) & (N[:, 1] < -.35) & (y < -.05)
    beirada = pelo & (P[:, 0] < -.066) & (y > -.052) & (y < -.018) & (z > 1.540) & (z < 1.560)        # a beirada fina que encosta na pele, da folha da rosa até a orelha: o traço dela afundava na pele e sobrava em lascas
    lasca = ~pelo & ((np.linalg.norm(P - (-.0650, -.0690, 1.5440), axis=1) < .011) | (np.linalg.norm(P - (-.0745, -.0440, 1.5480), axis=1) < .010))        # duas lascas na face, diante da orelha direita
    lasca |= ~pelo & (P[:, 0] > .058) & (y > -.080) & (y < -.021) & (z > 1.548) & (z < 1.600)        # e na têmpora esquerda, do canto do olho até a orelha: a dobra diante dela soltava risquinhos
    k = (testa & ~pelo) | beirada | lasca; b = me.uv_layers['boca'].data; vi = np.array([l.vertex_index for l in me.loops]); q = np.array([l.uv[:] for l in b], np.float32); q[k[vi], 0] = np.maximum(q[k[vi], 0], .06); v_ = (z - oz) * 1000; u_ = P[:, 0] - ros.meio; nova = np.zeros(n, bool); nova[vi[np.array([l.uv[0] for l in me.uv_layers[0].data]) > .5]] = True
    # o corte do traço na bochecha esquerda (mor_rosto_vivo.camadas) levava junto o maxilar, a argola e o cabelo atrás dela: o contorno do rosto parava no meio
    g = {v.index for v in o.vertex_groups if v.name.startswith('marca_')}; joia = np.array([any(x.group in g for x in v.groups) for v in me.vertices]); faixa = (u_ > .046) & (u_ < .076) & (v_ > -86) & (v_ < 6); volta = faixa & (pelo | joia | (v_ < -48) & (P[:, 1] > -.066) & ~nova); m = volta[vi] & (q[:, 0] < .1); q[m, 0] = 0; m = ((u_ < -.056) & (u_ > -.080) & (v_ > -50) & (v_ < -12) & (P[:, 1] < .03) & ~pelo & ~joia)[vi]; q[m, 0] = np.maximum(q[m, 0], .06)        # e a dobra do lóbulo direito, que soltava um risco
    b.foreach_set('uv', q.ravel()); print('[carmem] sem traço', int(k.sum()), 'traço devolvido', int(volta.sum()))


def queixo_alto(P):
    """A linha do queixo à orelha: em volta do pescoço (0 na frente, 100 no lóbulo), quanto cada ponto está acima dela, em mm sobre a pele, e onde ao longo dela."""
    a = np.degrees(np.arctan2(np.abs(P[:, 0] + .0007), -(P[:, 1] + .02))); return (P[:, 2] - np.interp(a, (0, 12, 21, 28, 35, 45, 55, 70, 85, 100, 115), (1.4760, 1.4783, 1.4798, 1.4825, 1.4855, 1.4895, 1.4945, 1.5030, 1.5140, 1.5280, 1.5400))) * 1000 * .72, a


def traco_do_rosto(px, P, F, uv, Z, C):
    """Onde a malha não tem quina entre o maxilar e o pescoço o contorno parava de repente: a linha segue pintada e afina até sumir antes da orelha,
    com a sombra do pescoço logo abaixo. E a ponta do nariz ganha a sua sombra, pequena e definida."""
    H, W = px.shape[:2]; f = np.where((Z == 0) & (C[:, 2] > 1.44) & (C[:, 2] < 1.55) & (C[:, 1] < .03) & (np.abs(C[:, 0]) < .085))[0]; y, x, _, q = rasteriza(P, F, uv, f, W, H, .5); c = px[y, x, :3].copy(); r = np.maximum(c[:, 0], 1e-3); pele = suave(.34, .42, c[:, 1] / r) * suave(.26, .36, c[:, 0]); d, a = queixo_alto(q)
    m = .26 * suave(-15, -1.0, d) * suave(1.2, -1.2, d) * suave(14, 32, a) * suave(104, 84, a) * pele; c = c * (1 - m[:, None] * (1 - np.array((.72, .56, .52))))                      # a sombra, que começa na linha e some para baixo
    m = np.exp(-(d / 1.3) ** 2) * suave(13, 24, a) * suave(96, 36, a) * .62 * pele; c = c * (1 - m)[:, None] + np.array((.36, .19, .14)) * m[:, None]; px[y, x, :3] = np.clip(c, 0, 1); print('[carmem] linha do queixo', int((m > .15).sum()), 'pontos')        # macia de propósito: aqui a textura só tem 0,86 ponto por mm, e traço fino vira serra
    f = np.where((uv.mean(1)[:, 0] > .5) & (np.abs(C[:, 0]) < .014) & (np.abs(C[:, 2] - 1.529) < .012) & (C[:, 1] < -.115))[0]; y, x, _, q = rasteriza(P, F, uv, f, W, H, .5); u, v = np.abs(q[:, 0] + .0007) * 1000, (q[:, 2] - 1.5717) * 1000
    m = suave(.5, -.7, v + 43.0) * suave(-.5, .4, v + 46.0 - .075 * u ** 2) * suave(6.4, 4.6, u) * .54; px[y, x, :3] *= 1 - m[:, None] * (1 - np.array((.74, .55, .52))); print('[carmem] ponta do nariz', int((m > .3).sum()), 'pontos')


def luz_do_maxilar(o, ros, cab, cor):
    """A pele de antes, fora da face nova, olha para o lado e para baixo: a luz de contorno do shader pegava nela e corria uma faixa clara da orelha ao
    queixo. A normal dela se vira um pouco para a frente, como já é a da face."""
    _normais(o, ros, cab, cor)
    if o.data.name != 'carmem': return
    me = o.data; me.calc_normals_split(); vi = np.array([l.vertex_index for l in me.loops]); N = np.array([l.normal[:] for l in me.loops]); P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); F = np.array([p.vertices[:] for p in me.polygons]); Z = np.zeros(len(F), int); me.attributes['zxp'].data.foreach_get('value', Z)
    g = {v.index for v in o.vertex_groups if v.name.startswith(('marca_', 'zx_brinco'))}; joia = np.array([any(x.group in g and x.weight > .3 for x in v.groups) for v in me.vertices]); d, a = queixo_alto(P); w = suave(1.450, 1.474, P[:, 2]) * suave(1.615, 1.585, P[:, 2]) * suave(.030, -.005, P[:, 1]) * suave(5, 28, a) * ~joia
    # o avesso da franja, junto da têmpora esquerda, pegava a luz de contorno e fazia uma tira clara serrilhada entre a pele e o cabelo
    C = P[F].mean(1); G = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); G /= np.linalg.norm(G, axis=1)[:, None] + 1e-12; av = np.repeat((Z == PELO) & (G[:, 0] < -.6) & (C[:, 0] > .052) & (C[:, 0] < .105) & (C[:, 1] > -.112) & (C[:, 1] < -.026) & (C[:, 2] > 1.545) & (C[:, 2] < 1.610), 3); N[av] = N[av] * .35 + np.array((-.15, -1., .15)); N[av] /= np.linalg.norm(N[av], axis=1)[:, None]; print('[carmem] avesso da franja', int(av.sum() // 3), 'faces')
    w = w[vi] * np.repeat(Z == 0, 3) * suave(-.9, -.2, -np.abs(N[:, 1])); n = N + w[:, None] * np.array((0, -FRENTE, FRENTE * .35)); n /= np.linalg.norm(n, axis=1)[:, None]; me.normals_split_custom_set([tuple(x) for x in n]); print('[carmem] luz do maxilar', int((w > .3).sum()), 'cantos')
    # Fora da face, a camada "rosto" salta até 5 m de um vértice ao outro. Na beirada do triângulo a suavização (MSAA) lê um pouco fora dele, e nesse
    # salto "um pouco fora" caía dentro do olho: cílio em pontinhos na testa e na bochecha. Nenhum triângulo fica mais metade dentro e metade fora.
    # Só aqui, depois das normais: é por esta camada que elas sabem o que é face, e mudada antes a luz fazia um degrau na bochecha.
    b = me.uv_layers['rosto'].data; r = np.array([l.uv[:] for l in b], np.float32).reshape(-1, 3, 2); fora = r[:, :, 1] > 5; meio = fora.any(1) & ~fora.all(1); m = meio[:, None] & ~fora; r[m, 1] = 8; b.foreach_set('uv', r.ravel()); print('[carmem] beirada do rosto', int(meio.sum()), 'triângulos')


FRENTE = .75
_normais = mor_traje.normais; mor_traje.normais = luz_do_maxilar


def pinta_maos(o, px, P, F, uv, Z):
    """A pele das duas mãos num tom só, o do antebraço, com um degrau discreto do lado da palma e entre os dedos. A tinta antiga tinha a unha borrada em
    marrom na ponta e riscos soltos. Só as pulseiras, que são peças à parte, ficam como estavam. E a unha, uma só para as dez, em ILHA[UNHA]."""
    me = o.data; H, W = px.shape[:2]; viz = [[] for _ in P]; A = np.array([e.vertices[:] for e in me.edges])
    for a, b in A.tolist(): viz[a].append(b); viz[b].append(a)
    G = mor_mao.grupos(viz, np.ones(len(P), bool)); corpo = np.zeros(len(P), bool); corpo[G[0]] = True; cr = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); N = np.stack([np.bincount(F.ravel(), np.repeat(cr[:, k], 3), len(P)) for k in range(3)], 1); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-12; ro = o.find_armature() or next(m.object for m in o.modifiers if m.type == 'ARMATURE'); tons = []; feito = []
    for osso, dir_ in (('LeftHand', False), ('RightHand', True)):
        g = mor_mao.mao(o, ro, osso, dir_, P, viz)[1]['ossos']; f, s, n, b0 = g['f'], g['s'], g['n'], g['b0']; k = o.vertex_groups[osso].index; w = np.array([max([x.weight for x in v.groups if x.group == k] or [0]) for v in me.vertices]); U = (P - b0) @ f; S = (P - b0) @ s
        a = np.array(ro.data.bones[osso.replace('Hand', 'ForeArm')].head_local); e = b0 - a; t = (P - a) @ e / (e @ e); r = np.linalg.norm(P - a - t[:, None] * e, axis=1); ante = corpo & (t > .55) & (t < .92) & (r < .05); y, x, _, q = rasteriza(P, F, uv, np.where(ante[F].all(1) & (Z == 0))[0], W, H, -.05); c = px[y, x, :3]; R = np.maximum(c[:, 0], 1e-3); so = (c[:, 0] > .70) & (c[:, 1] / R > .60) & (c[:, 1] / R < .82) & (c[:, 2] / R > .40); tons.append(np.median(c[so], 0))
        mao = corpo & (w > .3) & (np.abs(P[:, 0]) > .2) & (U > -.045); quais = np.where(mao[F].all(1) & (Z == 0))[0]; feito.append((g, U, S, mao, quais))
    tom = np.mean(tons, 0)
    for g, U, S, mao, quais in feito:
        n = g['n']; palma = N @ n; pol = np.zeros(len(P), bool); pol[g['polegar']['v']] = True; t = g['polegar']; pad = np.cross(t['eixo'], t['dir']); pad /= np.linalg.norm(pad); palma[pol] = (N @ pad)[pol]; meios = [d['meio'] for d in g['dedos']]
        # entre os dedos: o lado de cada um que olha para o vizinho, forte na raiz e sumindo até a primeira junta
        vao = suave(.35, .8, np.abs(N @ g['s'])) * suave(g['corte'] - .010, g['corte'] + .002, U) * suave(g['corte'] + .030, g['corte'] + .006, U) * (S > min(meios) - .004) * (S < max(meios) + .004) * ~pol
        y, x, t, q = rasteriza(P, F, uv, quais, W, H, .6); a, b, c = P[F[t, 0]], P[F[t, 1]], P[F[t, 2]]; nn = np.cross(b - a, c - a); d2 = (nn ** 2).sum(1) + 1e-18; w1 = (np.cross(q - a, c - a) * nn).sum(1) / d2; w2 = (np.cross(b - a, q - a) * nn).sum(1) / d2; B = np.clip(np.stack([1 - w1 - w2, w1, w2], 1), 0, 1); B /= B.sum(1, keepdims=True); I = lambda V: (V[F[t]] * B).sum(1)
        k = np.maximum(.55 * suave(.12, .42, I(palma)), .9 * I(vao)); cor = tom * (1 - k[:, None] * (1 - np.array((.88, .79, .76)))); m = suave(-.040, -.006, I(U))[:, None]; px[y, x, :3] = np.clip(px[y, x, :3] * (1 - m) + cor * m, 0, 1)
    # ---------------------------------------------------------------- a unha: X em meias larguras do dedo, Y em mm desde a ponta
    x0, y0, x1, y1 = ILHA[UNHA]; g = 5; Y, X = np.mgrid[y0 - g:y1 + g, x0 - g:x1 + g]; X = ((X + .5 - x0) / (x1 - x0) * 2 - 1) * 1.08; Y = (y1 - Y - .5) / (y1 - y0) * UNHA_MM[False]
    def dentro(folga): lx, ly = .66 + folga / 5.4, 4.2 + folga; r = np.sqrt((X / (lx * (1 - .07 * suave(5, 0, Y)))) ** 2 + (np.maximum(Y - 6.6, 0) / ly) ** 2); return suave(1.03, .97, r)
    c = np.broadcast_to(tom, X.shape + (3,)).copy(); k = .55 * dentro(.55)[..., None]; c = c * (1 - k) + tom * np.array((.72, .55, .50)) * k                    # a cutícula, um fio
    v = np.array((.655, .070, .115)) * (1 - .22 * suave(.38, .66, np.abs(X)) - .16 * suave(7, 10.6, Y))[..., None]; luz = suave(.13, .06, np.abs(X + .22)) * suave(1.6, 2.6, Y) * suave(8.2, 6.8, Y); v = v + (np.array((.93, .50, .50)) - v) * (.65 * luz)[..., None]; k = dentro(0.)[..., None]; px[y0 - g:y1 + g, x0 - g:x1 + g, :3] = c * (1 - k) + v * k
    print('[carmem] mãos pintadas: tom', tom.round(3), 'dos dois antebraços', [x.round(3).tolist() for x in tons], 'faces', [len(x[4]) for x in feito])


def pinta(o, px, texels):
    maxilar(o); tempora(o); me = o.data; px = px.copy(); H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); Z = np.zeros(len(F), int); me.attributes['zxp'].data.foreach_get('value', Z); C = P[F].mean(1)
    # as peças novas moram onde estava a tampa cinza: confere que ninguém mais mora ali
    lim = np.zeros((H, W), bool); y, x, _, _ = rasteriza(P, F, uv, np.where(~np.isin(Z, (COSTAS, FUNDO, FORRO, PERNA, UNHA)))[0], W, H, .2); lim[y, x] = True
    for q, (x0, y0, x1, y1) in ILHA.items():
        base = {COSTAS: PRETO, FUNDO: np.array((.42, .165, .085)), FORRO: VINHO * .3, PERNA: COURO, UNHA: COURO}[q]; g = 5; livre = ~lim[y0 - g:y1 + g, x0 - g:x1 + g]; px[y0 - g:y1 + g, x0 - g:x1 + g, :3][livre] = base
        if (~livre).any(): print('[carmem] ILHA', q, 'divide lugar com', int((~livre).sum()), 'pontos')
    x0, y0, x1, y1 = METAL; px[y0:y1, x0:x1, :3] = (.86, .62, .30); print('[carmem] metal livre', not lim[y0:y1, x0:x1].sum() > 30)
    # ---------------------------------------------------------------- o que já existia: cada peça só com a sua tinta
    def limpa(nome, faces, bom, cresce=2, alcance=None):
        y, x, t, q = rasteriza(P, F, uv, faces, W, H); c = px[y, x, :3].copy(); r = np.maximum(c[:, 0], 1e-3); mau = ~bom(c, c[:, 0], c[:, 1] / r, c[:, 2] / r, q)
        M = np.zeros((H, W), bool); M[y[mau], x[mau]] = True
        for _ in range(cresce): N = M.copy(); N[1:] |= M[:-1]; N[:-1] |= M[1:]; N[:, 1:] |= M[:, :-1]; N[:, :-1] |= M[:, 1:]; M = N
        mau |= M[y, x]; alvo = mau if alcance is None else mau & alcance(q)
        if alvo.any(): px[y[alvo], x[alvo], :3], _ = dos_vizinhos(q[alvo], q[~mau], c[~mau])
        print('[carmem] pintura', nome, int(alvo.sum()), 'de', len(y)); return q[~mau], c[~mau]
    beira = P[np.unique(F[Z == COSTAS])]; beira = beira[np.isin(np.arange(len(beira)), np.arange(len(beira)))]; from mathutils.kdtree import KDTree
    comum = np.intersect1d(np.unique(F[Z == COSTAS]), np.unique(F[~np.isin(Z, (COSTAS, FUNDO, PELO))])); kd = KDTree(len(comum)); [kd.insert(P[v], i) for i, v in enumerate(comum)]; kd.balance(); junto = lambda q, d: np.array([kd.find(v)[2] < d for v in q.tolist()], bool) if len(q) else np.zeros(0, bool)
    qm, cm = limpa('mangas', np.where(Z == MANGA)[0], lambda c, r, g, b, q: (r < .27) & (g > .80) & (b > .78))
    qc, cc = limpa('corpete', np.where((Z == CORPETE) & (C[:, 1] > -.02))[0], lambda c, r, g, b, q: (r > .36) & (g < .17), alcance=lambda q: (q[:, 1] > .0) & (q[:, 2] > 1.10))
    cl_ = classes(px, uv)[0]; perto = np.array([kd.find(v)[2] < .055 for v in C.tolist()])
    limpa('cabelo', np.where((Z == PELO) & (C[:, 2] > .9) & (C[:, 2] < 1.46) & perto)[0], lambda c, r, g, b, q: (r > .50) & (g > .36) & (g < .54) & (b < .34))
    limpa('ombros', np.where((Z == 0) & (C[:, 2] > 1.30) & (C[:, 2] < 1.43) & (np.abs(C[:, 0]) > .115) & perto & (cl_ != 3))[0], lambda c, r, g, b, q: ~((r > .22) & (g > .24) & (g < .64)), cresce=1, alcance=lambda q: junto(q, .035))
    # ---------------------------------------------------------------- costas: pele, alça, blusa com babado, corpete
    y, x, _, q = rasteriza(P, F, uv, np.where(Z == COSTAS)[0], W, H, .5); X, zz = np.abs(q[:, 0]), q[:, 2]; mm = .0011; borda = lambda d: suave(-mm, mm, d)
    onda = .0035 * np.sin(q[:, 0] * 210) + .002 * np.sin(q[:, 0] * 340 + 1); gola = 1.333 + .030 * suave(.12, .19, X) + onda; barra = 1.276 + .012 * suave(.10, .20, X) + 1.7 * onda; decote = 1.247 - .016 * np.cos(np.clip(q[:, 0] / .115, -1, 1) * math.pi / 2)
    dob = ruido(q[:, 0] * 95 + 20, zz * 9 + 7, 1) * .6 + ruido(q[:, 0] * 190 + 40, zz * 14 + 3, 2) * .4; preto = PRETO * (1 + .50 * (dob - .5))[:, None]; perto_, d = dos_vizinhos(q, qm, cm); preto = preto + (perto_ - preto) * suave(.022, .004, d)[:, None]
    preto = preto * (1 - .45 * suave(.012, 0, barra - zz) * (zz < barra))[:, None] * (1 + .35 * suave(.004, 0, np.abs(zz - gola + .004)))[:, None]
    verm = VINHO * (1 + .10 * (ruido(q[:, 0] * 40 + 9, zz * 12, 3) - .5))[:, None]; v2, d = dos_vizinhos(q, qc, cc); verm = verm + (v2 - verm) * suave(.03, .006, d)[:, None]; pele = COURO * (1 - .10 * suave(.05, 0, zz - gola))[:, None]
    # a pele do ombro que ficava debaixo do cabelo continua a cor da pele que já se via, sem degrau na emenda
    ys, xs, _, qs = rasteriza(P, F, uv, np.where((Z == 0) & (C[:, 2] > 1.31) & (C[:, 2] < 1.43) & (np.abs(C[:, 0]) > .08) & perto)[0], W, H); cs = px[ys, xs, :3]; rs = np.maximum(cs[:, 0], 1e-3); so = (cs[:, 0] > .62) & (cs[:, 1] / rs > .60) & (cs[:, 1] / rs < .80) & (cs[:, 2] / rs > .42); cp, d = dos_vizinhos(q, qs[so], cs[so], 24); pele = pele + (cp - pele) * suave(.075, .010, d)[:, None]; print('[carmem] pele do ombro', int(so.sum()), 'de', len(so), 'tom', np.median(cs[so], 0).round(3))
    c = pele; m = borda(gola - zz); c = c * (1 - m)[:, None] + preto * m[:, None]; k = borda(decote - zz) * borda(.1155 + .05 * (1.258 - zz) - X); c = c * (1 - k)[:, None] + verm * k[:, None]; k = suave(.0040, .0028, np.abs(zz - decote + .001)) * borda(.1155 - X); c = c * (1 - k)[:, None] + OURO * k[:, None]
    a = np.abs(zz - (1.4235 - .004 * suave(.0, .06, X))); k = suave(.0125, .0115, a) * borda(.075 - X); c = c * (1 - k)[:, None] + VINHO * k[:, None]; k = suave(.0022, .0014, np.abs(a - .0115)) * borda(.075 - X); c = c * (1 - k)[:, None] + OURO * k[:, None]; px[y, x, :3] = np.clip(c, 0, 1)
    bico(px, P, F, uv, Z, C); traco_do_rosto(px, P, F, uv, Z, C)
    # ---------------------------------------------------------------- mechas dos lados: do vale escuro à crista clara, com fios que correm junto
    N_ = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); N_ /= np.linalg.norm(N_, axis=1)[:, None] + 1e-12; m_ = do_lado(C, True); quais = np.where((Z == PELO) & (m_ > .01))[0]; y, x, t, q = rasteriza(P, F, uv, quais, W, H, .5); eixo = q * (1, 1, 0) - (0, .02, 0); eixo /= np.linalg.norm(eixo, axis=1)[:, None]; m = do_lado(q, True) * suave(-.25, .2, (N_[t] * eixo).sum(1))
    yb, xb, _, qb = rasteriza(P, F, uv, np.where((Z == PELO) & (giro(C) > 158) & (C[:, 2] > 1.05) & (C[:, 2] < 1.45))[0], W, H); tom = np.median(px[yb, xb, :3], 0); p, u, n = mecha(q); lado_ = np.where(q[:, 0] < 0, 0, 23)
    fio = .55 * ruido(u * 62 + lado_, q[:, 2] * 7 + n * 3.7, 11) + .45 * ruido(u * 150 + lado_, q[:, 2] * 11 + n * 1.9, 12); luz = ruido(u * 9 + 5 + lado_, q[:, 2] * 13 + n * 2.3, 13)
    v = .70 + .36 * suave(.0, .75, p) + .26 * (fio - .5) + .14 * (luz - .45) * p; v *= 1 - .24 * suave(.16, .02, p); c = tom * v[:, None]; c[:, 1] *= 1 - .10 * suave(.35, 0, p); px[y, x, :3] = np.clip(px[y, x, :3] * (1 - m)[:, None] + c * m[:, None], 0, 1); print('[carmem] mechas pintadas', len(y), 'pontos; tom', tom.round(3))
    # ---------------------------------------------------------------- fundo do cabelo: na sombra, com fios
    y, x, _, q = rasteriza(P, F, uv, np.where(Z == FUNDO)[0], W, H, .5); f = .75 * ruido(q[:, 0] * 130 + 30 + 1.4 * np.sin(q[:, 2] * 38), q[:, 2] * 7, 5) + .25 * ruido(q[:, 0] * 420 + 30, q[:, 2] * 9, 6); px[y, x, :3] = np.array((.50, .205, .11)) * (.78 + .44 * f)[:, None]
    # ---------------------------------------------------------------- forro: vinho que escurece para dentro, com as pregas
    x0, y0, x1, y1 = ILHA[FORRO]; Y, X = np.mgrid[y0 - 5:y1 + 5, x0 - 5:x1 + 5]; u, v = (X + .5 - x0) / (x1 - x0), np.clip((Y + .5 - y0) / (y1 - y0), 0, 1); per = lambda k, f: .5 + .5 * np.sin(2 * math.pi * k * u + f); preg = .55 * per(34, 1.2 * np.sin(2 * math.pi * 5 * u)) + .45 * per(21, 2 + np.sin(2 * math.pi * 3 * u)); c = np.array((.30, .035, .095)) * (1 - .72 * suave(.05, .80, v))[..., None] * (.70 + .50 * preg)[..., None]; k = suave(.085, .07, v)[..., None]; px[y0 - 5:y1 + 5, x0 - 5:x1 + 5, :3] = c * (1 - k) + PRETO * .8 * k
    # ---------------------------------------------------------------- pernas: a pele da panturrilha, que entra na sombra da saia
    x0, y0, x1, y1 = ILHA[PERNA]; v = np.clip((np.arange(y0 - 5, y1 + 5) + .5 - y0) / (y1 - y0), 0, 1); px[y0 - 5:y1 + 5, x0 - 5:x1 + 5, :3] = (np.array((.812, .557, .392)) * (1 - .62 * suave(0, .7, v))[:, None])[:, None]
    B_ = np.intersect1d(np.unique(F[Z == FORRO]), np.unique(F[Z == 0])); ke = KDTree(len(B_)); [ke.insert(P[v], i) for i, v in enumerate(B_)]; ke.balance(); pe = lambda q: np.array([ke.find(v)[2] < .030 for v in q.tolist()], bool)
    # a borda da tampa sobrava, cinza, na dobra do babado
    limpa('barra', np.where((Z == 0) & (C[:, 2] > .28) & (C[:, 2] < .50) & (np.hypot(C[:, 0], C[:, 1]) > .20) & (classes(px, uv)[0] == 4))[0], lambda c, r, g, b, q: (r < .27) | (c.max(1) - c.min(1) > .12) & ~pe(q))
    pinta_maos(o, px, P, F, uv, Z); return px


# -------------------------------------------------------------------------------------------- pesos
import mor_esqueleto
_cabelo = mor_esqueleto.Corpo.cabelo


def do_corpo(c):
    """Os pontos do corpo abaixo do queixo: a peça da cintura, sem o cabelo, que desde malha() só encosta nela."""
    baixo = c.P[:, 2] < CORTE - .0035; pai = np.arange(c.n)
    def r(a):
        while pai[a] != a: pai[a] = pai[pai[a]]; a = pai[a]
        return a
    for a, b in c.A[baixo[c.A[:, 0]] & baixo[c.A[:, 1]]].tolist(): pai[r(a)] = r(b)
    g = np.array([r(i) for i in range(c.n)]); cint = int(np.argmax(np.where(np.abs(c.P[:, 2] - .85) < .02, c.P[:, 0], -9))); return baixo & (g == g[cint]), baixo


def cabelo(c):
    corpo, baixo = do_corpo(c); antes = c.cor; c.cor = antes.copy(); c.cor[corpo] = (.1, .1, .1); fio = baixo & ~corpo & (c.P[:, 2] > .93) & (np.abs(c.P[:, 0]) < .30); print('[carmem] corpo', int(corpo.sum()), 'cabelo solto', int(fio.sum())); c.cor[fio & (c.fora_do_braco() | (np.abs(c.P[:, 0]) < .27))] = (.75, .33, .15)
    # pulseiras, brincos e colar não são cabelo
    for k in c.lista:
        if len(k) < 300 and c.P[k, 2].max() < 1.56: c.cor[k] = antes[k] * (1, 1, 1) if False else (.1, .1, .1)
    c.fora_do_braco = lambda: np.ones(c.n, bool); _cabelo(c); c.cor = antes; c.soltos = corpo


mor_esqueleto.Corpo.cabelo = cabelo
_panturrilhas = mor_esqueleto.Corpo.panturrilhas
ATRAS = (.1904, .1892, .1773, .1760), .010        # o que a perna media antes de o toco recuar, e a folga a mais


def panturrilhas(c):
    """A saia continua a sair de trás da panturrilha de antes, e 1 cm além: a barra de trás ganha a folga que o recuo do toco abriu, em vez de a gastar."""
    _panturrilhas(c)
    if c.nome != 'carmem': return
    s = c.ficha['panturrilhas']
    for i, v in enumerate(ATRAS[0]): s[i * 2] = round(max(s[i * 2], v) + ATRAS[1], 4)
    print('[carmem] a saia sai de', s)


mor_esqueleto.Corpo.panturrilhas = panturrilhas


def segue(P):
    """Quanto cada ponto do cabelo gira com a cabeça, em peso de pescoço e de cabeça. O giro se reparte por igual em toda a queda, do alto do peito
    até acima da orelha: concentrado em 10 cm, o cacho deitava como um cachecol quando ela olhava para o lado. Junto do rosto a mecha é toda da
    cabeça mais cedo, para não passar por cima do olho; de lado e atrás, onde o cabelo só escorrega sobre ele mesmo, a passagem vai mais alto."""
    a, z = giro(P), P[:, 2]; alto = GIRA[1] + (GIRA[2] - GIRA[1]) * suave(48, 80, a); baixo = GIRA[0] - .085 * suave(92, 52, a) * (P[:, 0] > 0); t = np.clip((z - baixo) / (alto - baixo), 0, 1); e = .65 * t + .35 * t * t * (3 - 2 * t)
    return np.clip(2 * np.minimum(e, 1 - e), 0, 1), np.clip(2 * e - 1, 0, 1)


GIRA = 1.365, 1.590, 1.645


def costas_do_cabelo(c, F, Z, pelo):
    """O cabelo das costas e dos dois lados era da cabeça até as pontas: com ela virada 60 graus, a massa inteira girava para dentro do ombro e
    da manga, que a rasgavam. Do ombro para baixo ele agora é do tronco e, junto da manga, do braço em que encosta, com um balanço das
    mechas; o giro da cabeça se desfaz entre a orelha e o ombro. As cadeias nascem no peito, como a do cacho; nomes e lugares são os mesmos."""
    P = c.P; nm = [n for n in c.nomes if n.startswith('zx_mecha')]
    for i, (n, pai, a, b) in enumerate(c.novos):
        if n.startswith('zx_mecha') and n.endswith('_0'): assert pai == 'Head'; c.novos[i] = (n, 'Spine', a, b)
    h = np.where(pelo & (P[:, 2] < GIRA[2]))[0]; z, a = P[h, 2], giro(P[h]); corpo = np.setdiff1d(np.unique(F[np.isin(Z, (0, COSTAS, MANGA, CORPETE))]), np.where(pelo)[0]); corpo = corpo[(P[corpo, 2] > .98) & (P[corpo, 2] < 1.46) & (np.abs(P[corpo, 0]) < .34)]
    # quanto de braço há debaixo de cada fio: o meio da junta conta metade, e o que está longe da manga não conta
    B = np.zeros((c.n, 2))
    for k, (l, ing) in enumerate((('E', 'Left'), ('D', 'Right'))): todo = c.soma([ing + 'Arm', ing + 'ForeArm', ing + 'Hand'] + ['zx_%s_%s' % (n, l) for n in ('braco0', 'braco1', 'braco2', 'cotovelo', 'ante0', 'ante1', 'ante2')]); B[corpo, k] = np.clip(todo + .5 * c.soma(['zx_ombro_' + l]), 0, 1)[corpo]
    W = np.zeros((c.n, 2))
    for i in range(0, len(h), 400): j = h[i:i + 400]; D = np.linalg.norm(P[j][:, None] - P[corpo][None], axis=2); m = np.argpartition(D, 8, 1)[:, :8]; d = np.take_along_axis(D, m, 1); w = 1 / (d + .004); W[j] = (B[corpo][m] * w[..., None]).sum(1) / w.sum(1, keepdims=True) * np.exp(-(d.min(1, keepdims=True) / ALCANCE) ** 2)
    W *= suave(1.42, 1.34, P[:, 2])[:, None]; W = np.where(pelo[:, None], W, 0); V = W.copy()
    for _ in range(3): V = np.stack([np.where(pelo, c.alisa(V[:, k], 8), 0) for k in (0, 1)], 1)
    W = np.clip(V, 0, 1)[h]; braco = W.sum(1)
    # o resto é do tronco; as mechas dão o balanço: pequeno perto da manga, maior no meio das costas, onde nada o segura
    m = [c.c(n) for n in nm]; X = c.W[h][:, m]; tem = X.sum(1); X = X / np.maximum(tem, 1e-6)[:, None]; mola = np.where(tem > .02, 1., 0.) * suave(1.46, 1.32, z) * (BALANCO + (BALANCO_COSTAS - BALANCO) * suave(125, 165, a) * (1 - np.clip(braco * 3, 0, 1)))
    T = np.zeros((len(h), c.W.shape[1])); T[:, m] = X * mola[:, None]; T[:, c.c('zx_braco0_E')] = W[:, 0] * (1 - mola); T[:, c.c('zx_braco0_D')] = W[:, 1] * (1 - mola); T[:, c.c('Spine01')] = (1 - braco) * (1 - mola)
    n_, k_ = (x[:, None] for x in segue(P[h])); T *= 1 - n_ - k_; T[:, c.c('neck')] += n_[:, 0]; T[:, c.c('Head')] += k_[:, 0]
    # a raiz, da orelha para cima, continua como estava
    s = suave(GIRA[2], GIRA[2] - .02, z)[:, None]; c.W[h] = c.W[h] * (1 - s) + T * s; print('[carmem] cabelo no tronco', len(h), 'pontos; com a manga', int((braco > .2).sum()), 'até', round(float(braco.max()), 2))


BALANCO_COSTAS, ALCANCE = .45, .080


def pesos(c):
    """O cacho da frente descansa no peito: do ombro para baixo é do tronco e da manga em que pousa, altura por altura, com um balanço
    pequeno dos ossos dele; só acima do ombro passa ao pescoço e à cabeça. Preso à cabeça, entrava no ombro quando ela olhava para a esquerda.
    A cadeia dele nasce agora no peito, e não na cabeça, que a levava 12 cm para trás do ombro; nomes e lugares são os mesmos."""
    me = c.o.data; P = c.P; F = np.array([p.vertices[:] for p in me.polygons]); Z = np.zeros(len(F), int); me.attributes['zxp'].data.foreach_get('value', Z); pelo = np.zeros(c.n, bool); pelo[F[np.isin(Z, (PELO, FUNDO))]] = True; costas_do_cabelo(c, F, Z, pelo); q = do_cacho(P, c.A, pelo); nm = ['zx_mecha0_%d' % i for i in range(4)]
    # o que está debaixo dele em cada altura
    corpo = np.setdiff1d(np.unique(F[np.isin(Z, (0, MANGA, CORPETE))]), np.where(pelo)[0]); corpo = corpo[(P[corpo, 2] > 1.15) & (P[corpo, 2] < 1.46) & (P[corpo, 0] > .02) & (P[corpo, 1] < .03)]; cab = [c.c(k) for k in ('Head', 'neck')]; X = c.W[corpo].copy(); X[:, cab] = 0; X[:, [j for j, n in enumerate(c.nomes) if 'mecha' in n]] = 0; bom = X.sum(1) > .5; corpo, X = corpo[bom], X[bom] / X[bom].sum(1, keepdims=True)
    zs = np.arange(1.27, SOLTO + .01, .01); V = np.zeros((len(zs), c.W.shape[1]))        # a ponta, mais embaixo, segue o que está a 1,27: ali o tronco muda de osso e ela se rasgava
    for i, z in enumerate(zs): k = q[np.abs(P[q, 2] - z) < .013]; D = np.linalg.norm(P[k][:, None] - P[corpo][None], axis=2); m = np.argsort(D, 1)[:, :6]; w = 1 / (np.take_along_axis(D, m, 1) + .004); V[i] = (X[m] * w[..., None]).sum((0, 1)) / w.sum()
    k = np.setdiff1d(np.arange(V.shape[1]), np.argsort(-V.sum(0))[:2]); V[:, k] = 0; g = np.exp(-((zs[:, None] - zs[None]) / .03) ** 2); V = g @ V; V /= V.sum(1, keepdims=True); print('[carmem] cacho pousa em', [(round(float(z), 2), {c.nomes[j]: round(float(V[i, j]), 2) for j in np.argsort(-V[i])[:2]}) for i, z in list(enumerate(zs))[::4]])
    z = P[:, 2]; T = np.stack([np.interp(z, zs, V[:, j]) for j in range(V.shape[1])], 1)
    ponto = np.array(next(x for x in c.ficha['cadeias'] if x['ossos'] == nm)['pontos']).reshape(-1, 3)[:, 1]; x = (ponto[0] - z) / (ponto[0] - ponto[1]); L = np.stack([(suave(-.45, .45, x - i) if i else 1) * (1 - suave(.55, 1.45, x - i) if i < 3 else 1) for i in range(4)], 1); L /= np.maximum(L.sum(1, keepdims=True), 1e-6); k = np.argsort(-L, 1)[:, 2:]; np.put_along_axis(L, k, 0, 1); L /= L.sum(1, keepdims=True)
    # atrás do ombro, a que emenda nele é das costas, e não da clavícula
    j, k = c.c('LeftShoulder'), c.c('Spine01'); w = T[:, j] * suave(80, 125, giro(P)); T[:, j] -= w; T[:, k] += w; solto = np.zeros(c.n); solto[q] = 1; mola = BALANCO * suave(1.44, 1.30, z) * solto; T *= (1 - mola)[:, None]; T[:, [c.c(n) for n in nm]] += L * mola[:, None]
    # dali para cima, aos poucos: peito, pescoço, cabeça
    a, b = (x[:, None] for x in segue(P)); T *= 1 - a - b; T[:, c.c('neck')] += a[:, 0]; T[:, c.c('Head')] += b[:, 0]
    # quem é do cacho acima de SOLTO: a frente do lado esquerdo, que passa ao resto do cabelo sem degrau
    # a beira da frente da mecha do lado, junto da forquilha, também cede um pouco: presa só à cabeça, abria um rasgo quando ela olhava para a direita
    m = np.zeros(c.n); m[q] = 1; resto = pelo & (P[:, 0] > 0) & (m == 0); m = np.where(resto, suave(VOLTA[1], VOLTA[0], giro(P)) * suave(1.00, 1.38, z), m); m = np.where(resto, c.alisa(m, 8), m); m = np.clip(m, 0, 1)[:, None]; c.W = c.W * (1 - m) + T * m; print('[carmem] cacho no peito', len(q), 'pontos soltos; com emenda', int((m > .5).sum()))


BALANCO, VOLTA = .20, (60, 178)
