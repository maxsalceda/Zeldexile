"""Matinta, a feiticeira das poções: mulher madura, morena, olhar verde firme, nariz reto, maçãs altas, queixo delicado. Medidas tiradas de
Art/Meshy/moradores/matinta.png (1,437 mm por pixel; meio dos olhos em 448,2 x 209,5; queixo em 276)."""
import bmesh, bpy
import numpy as np
from feicoes import base as b
from mor_face import suave, borra, boca_mm

HH, LAB = 21, (4.9, 8.2)
OLHOS = dict(o=((291.5, 455), (500.5, 455)), hw=53, hh=HH, r=28, iris=(.265, .385, .195), area=(76, 54), testa=402, cil=(.24, .10), asa=.26, branco=(.945, .93, .905), forma=(.35, .66, .78, .83, .03), risco=.4, sombra=(.40, .22, .16, .0),
             boca=(315, 481, (639.2, 642.6, 644.2, 643.4, 643.0, 638.8, 631.8)),
             cilio=dict())
FORMA = dict(labio=(*LAB, 1.9, 2.4), passo=1.9)
TRACO = dict(sem=('nariz', 'sobrancelha', 'labios'), nariz=(-42.5, 13.), rubor=((44, -28), (14, 10), (.98, .82, .77), .28))
# a largura da cabeça levada à da arte, por altura: fator do lado direito da pessoa e do esquerdo (a malha da Meshy era torta e quadrada)
LARGO = (((-104, 1), (-96, .97), (-86, .97), (-78, .96), (-70, .95), (-66, .96), (-62, .985), (-58, 1.01), (-50, 1.035), (-40, 1.055), (-30, 1.05), (-20, 1.03), (-10, 1), (0, 1)),
         ((-104, 1), (-94, 1.0), (-86, 1.02), (-78, .995), (-72, .985), (-66, 1.0), (-62, 1.02), (-58, 1.03), (-50, 1.02), (-40, 1), (0, 1)))
MAXILAR = ((0, -96), (8, -95.2), (18, -90.5), (27.6, -83), (35, -75.4), (42.7, -66.5), (47.8, -58.5), (52, -48), (56, -38), (60, -20), (64, 0))        # a volta do maxilar vista de frente: v para cada |u|
SOBE = ((0, 2.6), (9, 2.3), (16, 2.4), (24, 3.6), (31, 4.3), (38, 3.6), (45, 1.6), (52, 0))        # quanto o maxilar sobe, por |u|: de quadrado a queixo fino, de base curta e redonda
# a cabeça por baixo de nariz, olhos e lábios: y em mm (menor: mais à frente) para cada altura v, em |u| = 0, 12, 24, 36, 48, 58
COL = (0, 12, 24, 36, 48, 58)
CASCA = ((62, -111, -110.6, -109, -105.5, -98.5, -86), (46, -117.6, -117, -115, -110.5, -102.5, -89), (30, -120, -119.4, -117, -112.2, -103.5, -89.5), (15, -118.8, -118, -115.8, -110.8, -101.5, -87), (2, -115.8, -115.2, -112.6, -107.8, -97.5, -82),
         (-12, -115.2, -114.4, -111.9, -106.7, -95.8, -79), (-24, -115.8, -115, -112.4, -106.6, -94.5, -76), (-36, -116.4, -115.4, -111.9, -104.3, -89.5, -66), (-48, -116.6, -115.1, -110, -99.5, -80, -50), (-60, -115.9, -113.8, -106.5, -92, -68, -40),
         (-72, -114.2, -111.2, -101.5, -82, -60, -36), (-84, -115.2, -110.6, -94.5, -74, -54, -32), (-91, -111.4, -104.6, -86, -68, -50, -30), (-110, -98, -92, -78, -62, -46, -28))



def refina(o, px, ros):
    """O maxilar e o pescoço da Meshy têm faces de 2 cm: divide só essa pele em quatro, duas vezes, em curva."""
    me = o.data; H, W = px.shape[:2]; oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; bm = bmesh.new(); bm.from_mesh(me); ul = bm.loops.layers.uv.active; n0 = len(bm.verts)
    for volta in range(2):
        fs = []
        for f in bm.faces:
            c = f.calc_center_median(); u, v, y = (c.x - ros.meio) * 1000, (c.z - oz) * 1000, c.y * 1000
            if abs(u) > 72 or v > 0 or v < -150 or y > 25 or (abs(u) > 56 and v > -40): continue
            q = [l[ul].uv for l in f.loops]; m = sum((k.copy() for k in q), q[0] * 0) / len(q); r, g, z = px[min(int(m.y * H), H - 1), min(int(m.x * W), W - 1), :3]
            if r - z > .12 and r - g > .05 and r + g + z > .9: fs.append(f)
        es = list({e for f in fs for e in f.edges if e.calc_length() > (.007, .004)[volta]}); bmesh.ops.subdivide_edges(bm, edges=es, cuts=1, smooth=.8 if volta == 0 else 0, use_grid_fill=True); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    for f in bm.faces: f.smooth = True
    print('[feicao] maxilar refinado', n0, '->', len(bm.verts), 'vértices'); bm.to_mesh(me); bm.free(); me.update()


def mechas(o, px, ros):
    """As mechas da frente: arestas longas partidas em curva, e as duas um pouco para fora e para trás à altura dos olhos, para o canto do olho e a cauda da sobrancelha aparecerem."""
    me = o.data; H, W = px.shape[:2]; oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; bm = bmesh.new(); bm.from_mesh(me); ul = bm.loops.layers.uv.active; n0 = len(bm.verts)
    def pelo(f):
        q = [l[ul].uv for l in f.loops]; m = sum((k.copy() for k in q), q[0] * 0) / len(q); r, g, z = px[min(int(m.y * H), H - 1), min(int(m.x * W), W - 1), :3]; return m.x < .5 and max(r, g, z) - min(r, g, z) < .085
    def perto(f): c = f.calc_center_median(); u, v, y = (c.x - ros.meio) * 1000, (c.z - oz) * 1000, c.y * 1000; return abs(u) < 125 and -125 < v < 135 and y < -28
    def alto(f): c = f.calc_center_median(); u, v, y = (c.x - ros.meio) * 1000, (c.z - oz) * 1000, c.y * 1000; return 45 < abs(u) < 140 and 5 < v < 135 and -30 < y < 45        # a volta da cabeça, que aparecia em quinas
    def orelha(f): c = f.calc_center_median(); u, v, y = (c.x - ros.meio) * 1000, (c.z - oz) * 1000, c.y * 1000; return 54 < abs(u) < 88 and -48 < v < 18 and -70 < y < 25 and not pelo(f) and f.loops[0][ul].uv.x < .5
    fs = [f for f in bm.faces if perto(f) and pelo(f)]; es = {e for f in fs for e in f.edges if e.calc_length() > .013} | {e for f in bm.faces if alto(f) and pelo(f) for e in f.edges if e.calc_length() > .016} | {e for f in bm.faces if orelha(f) for e in f.edges if e.calc_length() > .005}; es = list(es); bmesh.ops.subdivide_edges(bm, edges=es, cuts=1, smooth=.8, use_grid_fill=True); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    cab_ = {v for f in bm.faces if perto(f) and pelo(f) for v in f.verts}; dl = bm.verts.layers.deform.verify(); joia = {g.index for g in o.vertex_groups if g.name.startswith('marca_')}; cab_ = [v for v in cab_ if all(pelo(f) for f in v.link_faces) and not joia & set(v[dl].keys())]
    for _ in range(4): bmesh.ops.smooth_vert(bm, verts=cab_, factor=.45, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    for v in cab_:
        u, z = (v.co.x - ros.meio) * 1000, (v.co.z - oz) * 1000; a = abs(u); k = float(np.exp(-((z - 6) / 26) ** 2) * suave(24, 44, a) * suave(120, 70, a) * suave(-28, -50, v.co.y * 1000)); s = 1 if u > 0 else -1; v.co.x += s * (4.5 if u < 0 else 3.5) * k / 1000; v.co.y += .004 * k
    for f in bm.faces: f.smooth = True
    print('[feicao] mechas da frente', n0, '->', len(bm.verts), 'vértices'); bm.to_mesh(me); bm.free(); me.update()


def molda(o, ro, px, ros):
    refina(o, px, ros); P, L, oz = b._mm(o, ros); u, v, y = L.T; a = np.abs(u); n = y[(a < 8) & (v < -8) & (v > -60)].min(); k = suave(100, 55, y - n - 30) * suave(120, 72, a)
    f = np.where(u < 0, b.liga(LARGO[0], v), b.liga(LARGO[1], v))
    u2 = u * (1 + (f - 1) * k); v2 = v + b.liga(SOBE, a) * k * suave(-52, -76, v) * suave(-122, -99, v)
    y2 = y - 3.4 * k * suave(-62, -84, v) * suave(-114, -97, v) * np.exp(-(u / 24) ** 2)        # e o queixo vem à frente
    Q = np.stack([u2 / 1000 + ros.meio, y2 / 1000, v2 / 1000 + oz], 1); o.data.vertices.foreach_set('co', Q.astype(np.float32).ravel()); o.data.update(); print('[feicao] molda até', round(float(np.abs(Q - P).max() * 1000), 1), 'mm')
    veste_olho(ros); limpa_pele(ros)


def veste_olho(ros):
    """A pálpebra da arte: faixa clara rente ao cílio, dobra castanha em arco e sombra quente até a sobrancelha. Entra antes do olho ser pintado."""
    antes = ros.olho
    def olho(cor, t, y, dx, dz, f):
        s = -t; tc = np.clip(t, -.95, .97); Y = (y - ros.cima(tc)) * ros.hh * 1000; X = np.abs(t) * ros.hw * 1000; d = np.hypot(dx / (76 * .000325), dz / (54 * .000325)); some = suave(1., .80, d)
        alto = b.liga(((-1.25, 1.4), (-.9, 3.5), (-.4, 5.7), (.1, 7.1), (.7, 7.6), (1.1, 7.1), (1.35, 6.2)), s); ex = suave(-1.2, -.75, s) * suave(1.30, .92, s) * some
        def tinge(c, m, q): return c * (1 + (np.array(q) - 1) * m[:, None])
        cor = tinge(cor, .60 * suave(alto + 7.5, alto + .3, Y) * suave(alto - .9, alto + .3, Y) * ex, (.80, .64, .58))        # acima da dobra
        cor = tinge(cor, .55 * suave(alto + .2, alto - 1., Y) * suave(-1, .5, Y) * ex * suave(1.0, .8, s) * suave(-1, -.3, s), (1.05, .99, .95))
        cor = tinge(cor, .42 * suave(.05, .85, s) * suave(1.42, 1.05, s) * suave(alto + 1.2, alto - 2.2, Y) * suave(-3.5, .5, Y) * some, (.66, .44, .36))        # sombra de carvão no canto de fora
        w = .25 + .55 * suave(-1.1, .1, s); cor = tinge(cor, .72 * suave(w + .30, w - .30, np.abs(Y - alto)) * ex, (.52, .34, .28))
        # a luz do canto de dentro e a dobrinha de baixo
        lo = (y - ros.baixo(np.clip(t, -.95, .97))) * ros.hh * 1000; cor = tinge(cor, .55 * np.exp(-((lo + 2.4) / 1.3) ** 2) * suave(-1.25, -.95, s) * suave(-.1, -.6, s) * some, (1.16, 1.14, 1.10))
        cor = tinge(cor, .30 * np.exp(-((lo + 1.6) / 1.5) ** 2) * suave(-.2, .5, s) * suave(1.3, .9, s) * some, (.80, .64, .58))
        # Rosto.olho risca ali uma dobra cinzenta, rente demais ao cílio: some, porque a de cima já está pintada
        cu = ros.cima(t); cor = cor / (1 - .30 * suave(.16, .03, np.abs(y - cu * .92 - .50)) * suave(1., .55, np.abs(t)))[:, None]; return antes(cor, t, y, dx, dz, f)
    ros.olho = olho; ros.cilios = lambda t, y: cilios(ros, t, y)


def cilios(ros, t, y):
    """Traço de pincel da arte: fino no canto de dentro, grosso no de fora, onde se junta ao de baixo e sai numa ponta curta."""
    from mor_face_pinta import curva
    sx, sy = ros.hw * 1000, ros.hh * 1000; X = np.stack([-t * sx, y * sy], 1); m = np.zeros(len(t)); aa = .17
    def traco(p, w, passa=0):
        d = np.full(len(X), 99.)
        for a, c, wa, wb in zip(p[:-1], p[1:], w[:-1], w[1:]): e = c - a; s = np.clip(((X - a) @ e) / (e @ e + 1e-9), 0, 1); d = np.minimum(d, np.linalg.norm(X - a - s[:, None] * e, axis=1) - (wa + (wb - wa) * s))
        return suave(aa, -aa, d)
    fim = float(ros.cima(np.array([-.99]))[0]) * sy
    # a pálpebra de cima, que sai em ponta única antes do canto, para fora e para cima
    s = np.linspace(-.97, .62, 40); w = b.liga(((-.97, .7), (-.7, 1.5), (-.3, 2.4), (.2, 3.1), (.62, 3.5)), s) / 2; p = np.stack([s * sx, ros.cima(-s) * sy + w * .80], 1)
    q = curva((p[-1], (sx * .88, fim + 3.7), (sx + .9, fim + 2.55), (sx + ASA[0], fim + ASA[1])), 40)[1:]; f = np.linspace(0, 1, 40)[1:]; h = np.interp(f, (0, .33, .66, 1), (1.72, 1.5, 1.05, .03)); lp, lw = np.concatenate([p, q]), np.concatenate([w, h])
    c = np.r_[0, np.cumsum(np.hypot(*np.diff(lp, axis=0).T))]; g = np.linspace(0, c[-1], 90); lp = np.stack([np.interp(g, c, lp[:, i]) for i in (0, 1)], 1); lw = np.interp(g, c, lw)
    for _ in range(30): lp[1:-1] = .5 * lp[1:-1] + .25 * (lp[2:] + lp[:-2]); lw[1:-1] = .5 * lw[1:-1] + .25 * (lw[2:] + lw[:-2])        # sem quina onde a ponta nasce
    m = np.maximum(m, traco(lp, lw))
    # o vão entre a ponta e a pálpebra, cheio até o canto do olho; além do canto o shader tem ali a pálpebra dele
    u, v = X.T; alto = np.interp(u, q[:, 0], q[:, 1]); piso = np.where(u < sx, ros.cima(np.clip(-u / sx, -1, 1)) * sy, fim + np.interp(u - sx, (0, .35, .9, 1.8, 2.8, 4.0), (-2.5, -1.75, -.70, .65, 1.75, 2.85))); m = np.maximum(m, suave(-aa, aa, u - p[-1, 0]) * suave(aa, -aa, v - alto) * suave(-aa, aa, v - piso) * suave(sx + ASA[0], sx + ASA[0] - 1.2, u))
    # a linha de baixo nasce no meio e entra na ponta
    s = np.linspace(-.25, .985, 40); w = b.liga(((-.35, .02), (.10, .55), (.6, 1.45), (.985, 2.1)), s) / 2; p = np.stack([s * sx, ros.baixo(-s) * sy - w * .4], 1); q = curva((p[-1], (sx + .5, fim + .55), (sx + 1.3, fim + 1.5)), 10)[1:]
    return np.maximum(m, traco(np.concatenate([p, q]), np.concatenate([w, np.linspace(1.05, .4, 9)])))


ASA = (4.0, 2.8)        # a ponta do cílio, em mm a partir do canto de fora
TOM = (.87, .885, .835)        # da pele da escultura para a da arte: mais escura, do laranja para o oliva


def tinge_pele(px):
    """Rosto, pescoço, orelhas e mãos descem juntos para o moreno oliva da arte: antes dos olhos, que tiram daqui a cor da pálpebra."""
    o = bpy.data.objects['matinta']; me = o.data; H, W = px.shape[:2]; n = len(me.vertices); P = np.array([v.co[:] for v in me.vertices]); maos = {g.index for g in o.vertex_groups if 'hand' in g.name.lower() or 'mao' in g.name.lower()}
    onde = (P[:, 2] > 1.36) & (np.abs(P[:, 0]) < .13) & (P[:, 1] < .06)
    for v in me.vertices: onde[v.index] |= sum(g.weight for g in v.groups if g.group in maos) > .05
    F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); fs = np.where(onde[F].any(1))[0]; k = np.zeros((H, W), bool); k[:, W // 2:] = True
    for t in uv[fs]:
        q = t * (W, H) - .5; lo = np.floor(q.min(0)).astype(int) - 1; hi = np.ceil(q.max(0)).astype(int) + 2; X, Y = np.meshgrid(np.arange(max(lo[0], 0), min(hi[0], W)), np.arange(max(lo[1], 0), min(hi[1], H))); a, c, e = q; d = (c[0] - a[0]) * (e[1] - a[1]) - (e[0] - a[0]) * (c[1] - a[1])
        if abs(d) < 1e-9 or not X.size: continue
        w1 = ((X - a[0]) * (e[1] - a[1]) - (e[0] - a[0]) * (Y - a[1])) / d; w2 = ((c[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (c[1] - a[1])) / d; j = (w1 > -.15) & (w2 > -.15) & (w1 + w2 < 1.15); k[Y[j], X[j]] = True
    for _ in range(8): k[1:] |= k[:-1]; k[:-1] |= k[1:]; k[:, 1:] |= k[:, :-1]; k[:, :-1] |= k[:, 1:]        # e a margem em volta de cada ilha
    c = px[k][:, :3]; r, g, z = c.T; m = suave(.05, .12, r - z) * suave(.02, .06, r - g) * suave(.46, .54, g / np.maximum(r, .01)) * suave(1.0, .97, r); m[r > .955] = 0
    q = px[k]; q[:, :3] = c * (1 + (np.array(TOM) - 1) * m[:, None]); px[k] = q; print('[feicao] pele no tom da arte', int((m > .5).sum()), 'texels; grupos de mão', len(maos)); return px


def limpa_pele(ros):
    """A pele antiga em volta da face nova (têmpora, maxilar, pescoço de cima) tinha manchas de cílio, cabelo e sombra: cada texel vai para a cor lisa do lugar."""
    antes = ros.pinta
    def pinta(px, texels):
        px = antes(tinge_pele(px), texels); W = px.shape[1]; q = texels(ros.meio, ros.origem[1] if hasattr(ros, 'origem') else (ros.olhos[0][1] + ros.olhos[1][1]) / 2, .078, .040, .45); r, c = q[:, 0].astype(int), q[:, 1].astype(int); u, v = q[:, 2] * 1000, q[:, 3] * 1000; cor = px[r, c, :3].astype(float)
        k = (c < W / 2) & (np.abs(u) < np.where(v < -34, 76, 63)) & (v > -92) & (v < 24) & (cor[:, 0] - cor[:, 2] > .07) & (cor.sum(1) > .62); novo = (c >= W / 2) & (np.abs(u) > 30); novo_ = c >= W / 2; r, c, u, v = r[k], c[k], u[k], v[k]; C = cor[k]; p = 4.; nx, ny = 40, 36; S = np.zeros((ny, nx, 3)); q_ = np.zeros((ny, nx))
        todas = np.concatenate([np.stack([u, v], 1), np.stack([q[novo, 2], q[novo, 3]], 1) * 1000]); tc = np.concatenate([C, cor[novo]]); med = np.median(tc, 0); bom = (np.abs(np.log(tc.sum(1) / med.sum())) < .13) & (np.abs(tc / tc.sum(1)[:, None] - med / med.sum()).sum(1) < .06); i, j = ((todas[bom, 1] + 100) / p).astype(int).clip(0, ny - 1), ((todas[bom, 0] + 80) / p).astype(int).clip(0, nx - 1); np.add.at(S, (i, j), tc[bom]); np.add.at(q_, (i, j), 1)
        a = borra(S, 1.6) + med * 1.; a = a / (borra(q_, 1.6) + 1.)[..., None]; y_, x_ = np.clip((v + 100) / p - .5, 0, ny - 1.01), np.clip((u + 80) / p - .5, 0, nx - 1.01); i, j = y_.astype(int), x_.astype(int); fy, fx = (y_ - i)[:, None], (x_ - j)[:, None]; alvo = (a[i, j] * (1 - fx) + a[i, j + 1] * fx) * (1 - fy) + (a[i + 1, j] * (1 - fx) + a[i + 1, j + 1] * fx) * fy
        # o tom é o da face nova, sem o avermelhado de antes: só o claro e escuro é o do lugar
        n_ = q[novo_]; j = (n_[:, 3] < -.030) & (n_[:, 3] > -.048) & (np.abs(n_[:, 2]) > .030) & (np.abs(n_[:, 2]) < .052); face = np.median(px[n_[j, 0].astype(int), n_[j, 1].astype(int), :3], 0); a = face * np.clip(a.sum(-1, keepdims=True) / face.sum(), .97, 1.03); alvo = face * np.clip(alvo.sum(1, keepdims=True) / face.sum(), .97, 1.03)
        m = (.94 * np.where(v < -42, suave(76, 68, np.abs(u)), suave(63, 58, np.abs(u))) * suave(-1, 5, v - b.liga(MAXILAR, np.abs(u))) * suave(24, 16, v))[:, None]; px[r, c, :3] = C * (1 - m) + alvo * m; iguala(ros, px, a, p, nx, ny); ros.tom = ros.tom / (.95, .90, .89) * (.98, .95, .94); print('[feicao] pele limpa', int(k.sum()), 'texels'); return px
    ros.pinta = pinta
    import mor_traje
    branca = mor_traje.mecha_branca        # as mechas só andam depois da última pintura do cabelo: antes, a costura da face nova e a mecha branca se perderiam
    def depois(o, px, texels): px = branca(o, px, texels); mechas(o, px, ros); return px
    mor_traje.mecha_branca = depois


def iguala(ros, px, a, p, nx, ny):
    """A metade nova, no queixo, no maxilar e na têmpora, cai na mesma cor lisa da pele em volta: as duas se encontram sem borda."""
    from mor_face import RES, LADO
    from mor_face_pinta import U0, V0
    H, W = px.shape[:2]; r, c = (k.ravel() for k in np.mgrid[0:LADO, W - LADO:W]); u, v = U0 + (c - (W - LADO) + .5) / RES, V0 + (r + .5) / RES; k = (np.abs(u) < 92) & (v < 16); r, c, u, v = r[k], c[k], u[k], v[k]; cx, bw, lin = boca_mm(ros); bz = float(lin(0)); C = px[r, c, :3].astype(float); x_, y_ = np.clip((u + 80) / p - .5, 0, nx - 1.01), np.clip((v + 100) / p - .5, 0, ny - 1.01); i, j = y_.astype(int), x_.astype(int); fy, fx = (y_ - i)[:, None], (x_ - j)[:, None]
    alvo = (a[i, j] * (1 - fx) + a[i, j + 1] * fx) * (1 - fy) + (a[i + 1, j] * (1 - fx) + a[i + 1, j + 1] * fx) * fy
    m = np.maximum(suave(-52, -70, v) * suave(1., 1.5, np.hypot(u / (bw + 4), (v - bz + 3) / 13)), np.maximum(suave(51, 57, np.abs(u)), suave(20, 7, v - b.liga(MAXILAR, np.abs(u)))) * suave(16, 4, v)) * suave(.60, .75, C.sum(1) / np.maximum(alvo.sum(1), .01)); m = (.92 * m)[:, None]; px[r, c, :3] = C * (1 - m) + alvo * m; print('[feicao] face igualada à pele em volta', int((m > .5).sum()), 'texels')


def relevo(M, H, ros):
    a = np.abs(M.u); t = np.array(CASCA); C = [b.liga(list(zip(t[:, 0], t[:, i + 1])), M.v[:, 0]) for i in range(len(COL))]; H = np.empty_like(M.u)
    for i in range(M.h): H[i] = b.liga([(-COL[1], C[1][i])] + [(c, q[i]) for c, q in zip(COL, C)], a[i])
    H = borra(H, 3.2 / M.p)
    H = H + b.nariz(M, ((20, 0), (8, .8), (0, 2.0), (-10, 5.2), (-22, 10.0), (-30.5, 13.6), (-34.5, 14.4), (-38, 13.2), (-41.8, 7.6), (-46, 1.8), (-52, 0)), ((20, 9), (4, 5.4), (-14, 5.4), (-28, 6.6), (-36, 7.8), (-42, 8.4), (-52, 9)), asas=(8.4, -37.4, 4.0, 4.4, 3.4), narinas=(4.8, -41.6, 2.6, 1.6, 1.0))
    H = H + b.olhos(M, ros, osso=1.5) + b.labios(M, ros, *LAB, 1.8, 2.3, covinha=1.1)
    return H + b.morro(M, (42, -20), (16, 11), 1.6, -25)


def pinta(T, ros, g):
    M = T.M; E, S = (.40, .22, .18), (.74, .55, .49)
    # nariz: os lados descem da sobrancelha, a base fica na sombra, asas e narinas em traço que afina, luz no dorso e na ponta
    T.risco(((8.6, -3), (8.0, -10), (7.8, -17), (8.8, -25), (10.5, -31)), (.6, 2.6, 3.2, 2.6, .8), (.88, .77, .72), .34, 4.2)
    T.mancha((0, -41.2), (8.6, 2.5), S, .62, dois=False); T.risco(((-5.2, -44.4), (0, -47.0), (5.2, -44.4)), (.4, 2.0, .4), S, .30, 1.1, dois=False)
    T.risco(((3.9, -41.9), (5.4, -40.5), (7.4, -40.3), (9.4, -41.2)), (.25, 1.35, 1.2, .15), E, .88, .34)
    T.risco(((10.0, -41.3), (12.1, -39.9), (12.9, -36.9), (12.0, -33.6)), (.35, .95, .75, .08), E, .66, .36)
    T.risco(((-3.7, -42.3), (-1.8, -43.7), (0, -44.1), (1.8, -43.7), (3.7, -42.3)), (.25, .7, .55, .7, .25), E, .50, .40, dois=False)
    T.mancha((0, -32.3), (2.9, 2.5), (1.13, 1.14, 1.13), .90, dois=False); T.mancha((0, -13), (2.1, 15), (1.07, 1.07, 1.05), .60, dois=False)
    T.mancha((9.2, -37), (2.4, 2.4), (1.05, 1.02, 1.0), .5)
    boca(T, ros)
    supercilio(T)
    for u, v, r in ((50.6, -12.6, 1.75), (46.4, -15.8, .95), (42.0, -18.4, 1.3)): T.risco(((u - .3, v - .25), (u + .3, v + .25)), (r * 1.7, r * 1.7), (1.0, .93, .85), .94, .35, mult=False)


SOB = ((13.0, 14.7), (19, 17.2), (26, 19.9), (33, 22.0), (39, 22.6), (46, 21.2), (53, 17.6), (58.5, 13.6))        # o arco: o alto fica antes da mecha


def supercilio(T):
    """Sobrancelha em arco, de ponta de dentro esfumada em fios e cauda fina."""
    c = (.092, .064, .060); b.sobrancelha(T, SOB, ((0, 3.4), (.08, 5.2), (.24, 6.2), (.46, 5.9), (.70, 4.0), (.88, 2.0), (1, .3)), c, forca=.84, fios=.36)
    b.sobrancelha(T, SOB[1:], ((0, 1.6), (.16, 4.8), (.40, 5.0), (.66, 3.3), (.88, 1.5), (1, .2)), c, forca=.72, fios=.22)
    for u, v, du, dv in ((11.7, 13.0, 2.2, 3.2), (12.7, 12.7, 2.8, 4.0), (14.2, 13.0, 3.4, 4.2)): T.risco(((u, v), (u + du * .45, v + dv * .58), (u + du, v + dv)), (.12, .85, .05), c, .38, .36, mult=False)


def boca(T, ros):
    """Lábios da arte: arco do cupido, o de baixo cheio só no meio, cantos em ponta que sobem, brilho partido."""
    cx, bw, lin = boca_mm(ros); bz = float(lin(0)); s = T.janela(-bw - 10, bw + 10, bz - 20, bz + 14); u, v = T.M.u[s], T.M.v[s]; t = (u - cx) / bw; at = np.abs(t); f = v - lin(u); k = np.clip(1 - at ** 2, 0, 1); dentro = suave(1.0, .93, at)
    alto = LAB[0] * k ** 1.45 * (1 + .10 * np.exp(-((at - .24) / .13) ** 2)) * (1 - .24 * np.exp(-(t / .10) ** 2)) * 1.03; fundo = LAB[1] * k ** 1.25 * (1 - .03 * np.exp(-(t / .1) ** 2)); e = .38
    c = suave(alto + e, alto - e, f) * (f >= 0) * dentro; d = suave(fundo + e * 1.4, fundo - e * 1.4, -f) * (f < 0) * dentro
    T.tinge(s, .90 * c, (.67, .48, .46)); T.tinge(s, .88 * d, (.90, .72, .72))
    T.C[s] *= (1 + .10 * c * suave(alto - 1.8, alto, f) * suave(.8, .3, at))[..., None]; T.C[s] *= (1 - (.22 * suave(2.6, 0, -f) + .16 * suave(.62, 1., -f / (fundo + .1))) * d)[..., None]        # o de cima faz sombra no de baixo; a volta de baixo escurece
    luz = np.exp(-((-f - fundo * .46) / (fundo * .17 + .3)) ** 2) * (np.exp(-((at - .16) / .11) ** 2)) * d; T.C[s] += (.24 * luz)[..., None] * (1. - T.C[s])
    T.C[s] *= 1 - (.30 * np.exp(-((-f - LAB[1] - 2.0) / 1.5) ** 2) * suave(.50, .05, at))[..., None] * np.array([.75, 1, 1])
    esp = .42 + .16 * np.exp(-(t / .2) ** 2) + .22 * np.exp(-((at - .93) / .07) ** 2) - .35 * suave(.97, 1.03, at); m = suave(esp + .24, esp - .24, np.abs(f)) * suave(1.045, 1.0, at); T.tinge(s, .93 * m, (.33, .17, .16))
    for q in (-1, 1): T.mancha((cx + q * (bw + 1.2), float(lin(cx + q * bw)) + .2), (1.8, 1.8), (.82, .69, .63), .24, dois=False)
    # o sorriso de lado: o canto esquerdo dela afunda um pouco mais, colado à boca (um risquinho solto na bochecha ficava para trás quando a boca estreitava)
    z = float(lin(cx + bw)); T.mancha((cx + bw + .5, z + .3), (1.3, 1.6), (.76, .61, .55), .22, dois=False)


def testa(o, ros, nome, dentro, fora, sobe, junta=0., meio=0., lado=0, alto=11., soma=False):
    """base.move_sobrancelha com o começo mais alto por cima do olho: ali a pálpebra que o shader arregala andava junto com a sobrancelha, em bico."""
    (ud, vd), (uf, vf) = dentro, fora
    def anda(u, v, y):
        a = np.abs(u); q = np.clip((a - ud) / (uf - ud), 0, 1); linha = vd + (vf - vd) * q; z = b.liga(((8, 5), (16, 5.5), (22, 9.5), (30, 12.2), (44, 12.2), (54, 9), (64, 7)), a)
        w = np.where(v > linha, np.exp(-((v - linha) / alto) ** 4), 1) * suave(z, z + 6, v) * suave(uf + 16, uf + 3, a) * (.45 + .55 * suave(0, ud, a))
        if lado: w = w * suave(-3, 5, u * lado)
        return -np.sign(u) * junta * (1 - q) * w * suave(1, 7, a), (sobe[0] * (1 - q) + sobe[1] * q + meio * 4 * q * (1 - q)) * w, 0
    b.forma(o, ros, nome, anda, soma=soma)


def formas(o, ros, cab):
    d, f = (14, 14.6), (56, 15.6)
    for nome, lado in (('testaE', -1), ('testaD', 1)): testa(o, ros, nome, d, f, (6.0, 3.4), meio=1.0, lado=lado)
    testa(o, ros, 'aflige', d, f, (4.6, -2.0), junta=1.8); testa(o, ros, 'sorriso', d, f, (1.8, -.4), soma=True); b.move_sobrancelha(o, ros, 'franze', d, f, (-3.4, .8), junta=2.8)
    # o brinco esquerdo ficava solto, meio centímetro fora do lóbulo, desde que o maxilar daquele lado foi acertado
    me = o.data; marca = {g.index for g in o.vertex_groups if g.name.startswith('marca_')}; k = np.array([any(g.group in marca and g.weight > .1 for g in v.groups) and v.co.x > ros.meio + .04 for v in me.vertices])
    for q in me.shape_keys.key_blocks: X = np.zeros(len(k) * 3, np.float32); q.data.foreach_get('co', X); X = X.reshape(-1, 3); X[k] += np.array([-.0055, 0, .0020], np.float32); q.data.foreach_set('co', X.ravel())
    X = np.array([v.co[:] for v in me.vertices], np.float32); X[k] += np.array([-.0055, 0, .0020], np.float32); me.vertices.foreach_set('co', X.ravel()); print('[feicao] brinco no lóbulo', int(k.sum()))
    # fiapos do lábio de cima que ficavam parados logo acima do corte, e o serrilhavam com a boca aberta
    me = o.data; f, t = ros.f, ros.t; k = ros.ok & ~ros.atras & (f > ros.e * 1.02) & (f <= ros.e * 1.55) & (np.abs(t) < 1); K = me.shape_keys.key_blocks; B = np.array([q.co[:] for q in K['base'].data]); X = np.array([q.co[:] for q in K['fala'].data])
    X[k] = B[k]; X[k, 2] += .0009 * ros.esc * np.clip(1 - t[k] ** 2, 0, 1) ** 1.1; prof = np.clip(1 - t ** 2, 0, 1) ** 1.1; d = me.uv_layers['boca'].data; q = np.zeros(len(me.loops) * 2, np.float32); d.foreach_get('uv', q); q = q.reshape(-1, 2); vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi)
    for sinal, anda_ in ((1, .0009), (-1, -.0115)): na = ros.ok & ~ros.atras & (np.abs(f * sinal - ros.e) < ros.e * .16) & (np.abs(t) < .998); X[na] = B[na]; X[na, 2] += anda_ * ros.esc * prof[na]; q[na[vi], 0] = .5
    d.foreach_set('uv', q.ravel()); K['fala'].data.foreach_set('co', X.astype(np.float32).ravel()); print('[feicao] fiapos do lábio', int(k.sum()))
    # com a boca aberta os cantos vêm um pouco para dentro; e o bico desenha o "o"
    bz = (ros.bz - ros.origem[1]) * 1000; bw = ros.bw * 1000
    b.forma(o, ros, 'fala', lambda u, v, y: (-2.5 * np.clip(u / bw, -1, 1) * np.exp(-(np.clip(np.abs(u) - bw, 0, None) / 13) ** 2) * np.exp(-((v - bz) / 13) ** 2), 0, 0), soma=True)
    n = len(me.vertices); le = lambda q: (K[q].data.foreach_get('co', X_), X_.reshape(-1, 3).astype(float).copy())[1]; X_ = np.zeros(n * 3, np.float32); B = le('base'); D = le('fala') - B
    u, v = (B[:, 0] - ros.meio) * 1000, (B[:, 2] - ros.origem[1]) * 1000; perto = face_de(o) | ros.ok
    Q = bico_redondo(u, v, D[:, [0, 2, 1]] * 1000, ros.f * 1000, ros.dentro, ros.ok, ros.atras | ros.funda, bw, lambda x: (ros.linha(ros.meio + np.asarray(x) / 1000) - ros.origem[1]) * 1000) * (perto & (B[:, 1] < ros.boca_y + .05))[:, None]
    K['bico'].data.foreach_set('co', (B + Q[:, [0, 2, 1]] / 1000).astype(np.float32).ravel()); me.update(); print('[feicao] bico redondo até', round(float(np.linalg.norm(Q, axis=1).max()), 1), 'mm')


def face_de(o):
    me = o.data; vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); q = np.zeros(len(vi) * 2, np.float32); me.uv_layers['rosto'].data.foreach_get('uv', q); f = np.zeros(len(me.vertices), bool); f[vi[np.abs(q[1::2]) < 5]] = True; return f


O = dict(fala=.50, bico=.70, a=7.8, cima=2.7, baixo=-6.4, lc=4.0, lb=4.9)        # a boca do "o" nessa pose: meia largura, borda de cima e de baixo do vão, grossura dos lábios


def bico_redondo(u, v, F, f, dentro, ok, fundo, bw, lin):
    """A forma 'bico' (n, 3) em mm (u, v, y): com a boca aberta como em O, o vão é uma oval e os lábios outra, em volta dela. F é a forma 'fala'; f a altura
    sobre a linha dos lábios. Fora dos lábios a pele acompanha em curva (placa fina) e some antes do nariz e do queixo."""
    v0 = float(lin(0)); t = np.clip(u / bw, -1, 1); q = np.clip(1 - t * t, 0, 1)
    alto = LAB[0] * q ** 1.45 * 1.03 + .05; baixo = LAB[1] * q ** 1.25 + .05
    casca = lambda x: b.liga(((-48, -72), (-36, -92), (-24, -106.5), (-12, -113.8), (0, -115.9), (12, -113.8), (24, -106.5), (36, -92), (48, -72)), x)
    def pose(t, s, em_cima):
        """Onde fica, no "o", o ponto da coluna t à fração s da grossura do lábio (0 na beira do vão, 1 na beira da pele)."""
        th = t * np.pi / 2; se, co = np.sin(th), np.cos(th); q = np.clip(1 - t * t, 0, 1); h = np.where(em_cima, O['cima'], -O['baixo']); meia = (O['cima'] - O['baixo']) / 2; w = np.where(em_cima, O['lc'] * (1 - .16 * np.exp(-(t / .13) ** 2)), O['lb']) * np.clip(co, 0, 1) ** 1.15 * s
        nu, nv = se / O['a'], co / meia; m = np.hypot(nu, nv); nu = nu * .22; x = O['a'] * se + w * nu / m; z = (h * co + w * nv / m) * np.where(em_cima, 1, -1); return x, v0 + .2 + z, casca(x) - casca(t * bw) - 1.9 * np.exp(-(se / .9) ** 2)
    def Q_(x, z, y, u, v, F): return np.stack([x - u - O['fala'] * F[:, 0], z - v - O['fala'] * F[:, 1], y], 1) / O['bico']
    R = np.zeros((len(u), 3)); cima = f >= 0; s = np.where(cima, f / alto, -f / baixo); labio = ok & ~fundo & (dentro < .55) & (np.abs(u) < bw * .99) & (s <= 1)
    R[labio] = Q_(*pose(t, np.clip(s, 0, 1), cima), u, v, F)[labio]
    # a pele em volta: as beiras dos lábios mandam
    tt = np.sin(np.linspace(-1, 1, 33) * np.pi / 2) * .985; A = []; V = []
    for c in (True, False):
        qq = 1 - tt * tt; hh = LAB[0] * qq ** 1.45 * 1.03 + .05 if c else -(LAB[1] * qq ** 1.25 + .05); uu = tt * bw; vv = lin(uu) + hh; k = np.where(ok & ~fundo & (dentro < .55) & (cima == c) & (s > .3) & (np.abs(u) < bw + 6) & (np.abs(v - v0) < 22))[0]; d = np.hypot(uu[:, None] - u[k], vv[:, None] - v[k]); w = 1 / (d + .15) ** 3; Fs = (w[..., None] * F[k]).sum(1) / w.sum(1)[:, None]
        x, z, y = pose(tt, np.ones(len(tt)), np.full(len(tt), c)); A.append(np.stack([uu, vv], 1)); V.append(Q_(x, z, y, uu, vv, Fs))
    for lado in (-1, 1):        # e a pele junto do canto vai inteira com ele, para a sombra dali não esticar em risco
        um = np.ones(1); x, z, y = pose(um * lado * .999, um * 0, um > 0); d = np.concatenate([(x - lado * bw) / O['bico'] + O['fala'] * 2.5 * lado / O['bico'], (z - lin(lado * bw)) / O['bico'], y / O['bico']])
        for e, k in ((.25, 1.), (.8, 1.), (1.6, 1.), (3., .97), (5.5, .86)): A.append(np.array([[lado * (bw + e), float(lin(lado * bw))]])); V.append(d[None] * k)
    pt = np.concatenate(A); val = np.concatenate(V); g = np.linspace(0, 2 * np.pi, 41)[:-1]
    for r in (1., 1.25): anel = np.stack([40 * r * np.cos(g), v0 + np.where(np.sin(g) > 0, 15, 25) * r * np.sin(g)], 1); pt = np.concatenate([pt, anel]); val = np.concatenate([val, np.zeros((len(g), 3))])
    U = lambda r2: .5 * r2 * np.log(r2 + 1e-9); esc = 20.; X = np.stack([pt[:, 0], pt[:, 1] - v0], 1) / esc; n = len(X); M_ = np.zeros((n + 3, n + 3)); M_[:n, :n] = U(((X[:, None] - X[None]) ** 2).sum(2)) + np.eye(n) * 2e-4; M_[:n, n] = M_[n, :n] = 1; M_[:n, n + 1:] = X; M_[n + 1:, :n] = X.T; W = np.linalg.solve(M_, np.concatenate([val, np.zeros((3, 3))]))
    rr = np.hypot(u / 40, (v - v0) / np.where(v > v0, 15, 25)); pele = ~labio & (rr < 1.25); Y = np.stack([u[pele], v[pele] - v0], 1) / esc; r2 = ((Y[:, None] - X[None]) ** 2).sum(2); R[pele] = (U(r2) @ W[:n] + W[n] + Y @ W[n + 1:]) * suave(1.2, .95, rr[pele])[:, None]
    # o vão e o fundo da boca andam com as beiras da mesma coluna
    k = (fundo | (dentro >= .45) & ok) & (np.abs(u) < bw * 1.12); x, z1, y = pose(t, 0 * t, np.ones(len(t), bool)); _, z2, _ = pose(t, 0 * t, np.zeros(len(t), bool)); lu = lin(np.clip(u, -bw, bw)); prof = q ** 1.1
    c1 = (z1 - lu - O['fala'] * ALTO[0] * prof) / O['bico']; c2 = (z2 - lu - O['fala'] * ALTO[1] * prof) / O['bico']; m = np.clip((dentro - .5) * 2, 0, 1); zz = np.where(fundo, (c1 + c2) / 2, np.where(f >= -1e-3, c1, c2) * (1 - m) + (c1 + c2) / 2 * m)
    R[k] = np.stack([(x - t * bw + O['fala'] * 2.5 * t) / O['bico'], zz, y / O['bico']], 1)[k]; return R


ALTO = (.79, -10.1)        # quanto a forma 'fala' anda no meio do lábio de cima e do de baixo, em mm


# ------------------------------------------------------------------------------------------------ última etapa
def termina(o, ros, cab):
    me = o.data; me.calc_normals_split(); vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); N0 = np.zeros(len(vi) * 3, np.float32); me.loops.foreach_get('normal', N0); N0 = N0.reshape(-1, 3).astype(float)
    im = [i for i in bpy.data.images if i.name.startswith('matinta_cor')][0]; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); uv = np.zeros(len(vi) * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); c = px[np.clip((uv[:, 1] * H).astype(int), 0, H - 1), np.clip((uv[:, 0] * W).astype(int), 0, W - 1), :3]
    nv = len(me.vertices); ct = np.maximum(np.bincount(vi, minlength=nv), 1); cor = np.stack([np.bincount(vi, c[:, k], nv) / ct for k in range(3)], 1); moreno = (suave(.10, .16, cor[:, 0] - cor[:, 2]) * suave(.03, .07, cor[:, 0] - cor[:, 1])); nova = np.bincount(vi, uv[:, 0] > .5, nv) / ct > .5; moreno = np.maximum(moreno, nova)
    bz = (ros.bz - ros.origem[1]) * 1000; bw = ros.bw * 1000; ex = abs(ros.olhos[1][0] - ros.meio) * 1000
    def onde(u, v, y):
        a = np.abs(u); fora = suave(1., 1.35, np.hypot(u / (bw + 7), (v - bz + 1) / 15)) * suave(1., 1.4, np.hypot(u / 18, (v + 32) / 18)) * suave(1., 1.2, np.hypot((a - ex) / 22, v / 13))
        return moreno * fora * suave(30, 0, y) * suave(76, 66, a) * suave(-128, -112, v) * suave(4, -8, v) * np.where((a > 52) & (v > -38), suave(60, 54, a), 1)
    b.alisa(o, ros, onde, voltas=40, forca=.55, guarda=.96); espelha(o, ros, onde)
    b.alisa(o, ros, lambda u, v, y: onde(u, v, y) * suave(34, 44, np.abs(u)) * suave(-10, -22, v) * suave(-84, -74, v), voltas=60, forca=.55, guarda=.985)
    b.alisa(o, ros, lambda u, v, y: onde(u, v, y) * suave(12, 24, np.abs(u)) * suave(-58, -68, v) * suave(-108, -98, v), voltas=90, forca=.55, guarda=.985); queixo_redondo(o, ros, onde); amacia_formas(o, ros); tira_fundo(o, ros, vi); orelha(o, ros, vi, moreno); mecha_lisa(o, ros, cor); luz(o, ros, vi, N0, moreno); luz_mecha(o, ros, vi, cor)


def espelha(o, ros, onde):
    """O lado esquerdo do maxilar tinha uma reentrância da malha de antes: pousa no espelho do direito, que é liso."""
    from mathutils.bvhtree import BVHTree
    me = o.data; K = me.shape_keys.key_blocks; P = np.array([q.co[:] for q in K['base'].data]); F = np.array([q.vertices[:] for q in me.polygons]); u, v, y = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000, P[:, 1] * 1000; w = np.clip(onde(u, v, y), 0, 1); serve = (w[F] > .02).all(1) & (u[F].max(1) < 4)
    E = P.copy(); E[:, 0] = 2 * ros.meio - E[:, 0]; arv = BVHTree.FromPolygons(E.tolist(), F[serve][:, ::-1].tolist()); w = w * suave(5, 14, u) * suave(-14, -26, v) * suave(-104, -96, v); D = np.zeros_like(P)
    for i in np.where(w > .01)[0]:
        q, _, _, d = arv.find_nearest(tuple(P[i]))
        if q is not None: D[i] = (np.array(q) - P[i]) * w[i] * float(suave(.018, .012, d))
    _, g = np.unique(np.round(P, 6), axis=0, return_inverse=True); g = g.ravel(); m = g.max() + 1; e = np.unique(np.sort(g[np.array([x.vertices[:] for x in me.edges])], 1), axis=0); e = e[e[:, 0] != e[:, 1]]; dg = np.maximum(np.bincount(e.ravel(), minlength=m), 1)[:, None]; A = np.zeros((m, 3)); A[g] = D
    for _ in range(6): Z = np.zeros_like(A); np.add.at(Z, e[:, 0], A[e[:, 1]]); np.add.at(Z, e[:, 1], A[e[:, 0]]); A = .5 * A + .5 * Z / dg
    D = A[g]
    for k in K: X = np.zeros(len(P) * 3, np.float32); k.data.foreach_get('co', X); k.data.foreach_set('co', (X.reshape(-1, 3) + D).astype(np.float32).ravel())
    me.vertices.foreach_set('co', (P + D).astype(np.float32).ravel()); me.update(); print('[feicao] maxilar espelhado', int((w > .01).sum()), 'pontos, até', round(float(np.linalg.norm(D, axis=1).max() * 1000), 1), 'mm')


def queixo_redondo(o, ros, onde):
    """A ponta do queixo tinha um lado reto e outro caído: a silhueta de frente cai numa curva só, igual dos dois lados."""
    b.alisa(o, ros, lambda u, v, y: onde(u, v, y) * suave(32, 20, np.abs(u)) * suave(-76, -84, v), voltas=30, forca=.5, guarda=.93)
    me = o.data; K = me.shape_keys.key_blocks; X = np.zeros(len(me.vertices) * 3, np.float32); K['base'].data.foreach_get('co', X); P = X.reshape(-1, 3).astype(float); u, v, y = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000, P[:, 1] * 1000; F = np.array([q.vertices[:] for q in me.polygons])
    w = onde(u, v, y); T = F[(w[F] > .02).all(1) & (v[F].max(1) < -50) & (y[F].max(1) < -30)]; E = np.unique(np.sort(np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), 1), axis=0); c = np.arange(-44, 45, 1.); s_ = np.full(len(c), 9.); a, d = E.T
    for i, x in enumerate(c):
        k = (u[a] - x) * (u[d] - x) <= 0; k &= np.abs(u[a] - u[d]) > 1e-6; q = (x - u[a[k]]) / (u[d[k]] - u[a[k]]); z = v[a[k]] + q * (v[d[k]] - v[a[k]]); z = z[y[a[k]] + q * (y[d[k]] - y[a[k]]) < -64 + .5 * abs(x)]        # sem o pescoço
        if len(z): s_[i] = z.min()
    ok = s_ < 0; pol = np.linalg.lstsq(np.stack([(c[ok] / 44) ** (2 * i) for i in range(5)], 1), s_[ok], rcond=None)[0]; alvo = sum(k * (c / 44) ** (2 * i) for i, k in enumerate(pol)); dv = np.where(ok, alvo - s_, 0); sil = np.interp(u, c, np.where(ok, s_, alvo))
    m = np.interp(u, c, dv) * suave(43, 34, np.abs(u)) * suave(16, 3, v - sil) * suave(-52, -68, y - .5 * np.abs(u)) * suave(0, .3, w)
    for k in K: k.data.foreach_get('co', X); Q = X.reshape(-1, 3); Q[:, 2] += (m / 1000).astype(np.float32); k.data.foreach_set('co', Q.ravel())
    P[:, 2] += m / 1000; me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.update(); print('[feicao] queixo redondo: corrige até', round(float(np.abs(dv).max()), 2), 'mm', np.round(alvo[::11], 1))


def amacia_formas(o, ros):
    """Longe dos lábios e dos olhos, o que cada forma move passa a variar aos poucos: o maxilar não quebra no pescoço quando a boca abre."""
    me = o.data; K = me.shape_keys.key_blocks; n = len(me.vertices); X = np.zeros(n * 3, np.float32); K['base'].data.foreach_get('co', X); P = X.reshape(-1, 3).astype(float).copy(); _, g = np.unique(np.round(P, 6), axis=0, return_inverse=True); g = g.ravel(); m = g.max() + 1
    e = np.zeros(len(me.edges) * 2, int); me.edges.foreach_get('vertices', e); e = np.unique(np.sort(g[e.reshape(-1, 2)], 1), axis=0); e = e[e[:, 0] != e[:, 1]]; dg = np.maximum(np.bincount(e.ravel(), minlength=m), 1)
    u, v = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000; bz = (ros.bz - ros.origem[1]) * 1000; w = suave(1.15, 1.6, np.hypot(u / (ros.bw * 1000 + 5), (v - bz + 2) / 13)) * suave(-12, -30, v) * suave(-150, -130, v); W = np.ones(m); np.minimum.at(W, g, w)
    for nome in ('fala', 'sorriso', 'triste', 'bico', 'suga', 'bochechaE', 'bochechaD'):
        K[nome].data.foreach_get('co', X); D = X.reshape(-1, 3) - P; A = np.zeros((m, 3)); A[g] = D; A0 = A.copy()
        for _ in range(24): Z = np.zeros_like(A); np.add.at(Z, e[:, 0], A[e[:, 1]]); np.add.at(Z, e[:, 1], A[e[:, 0]]); A = A + .5 * W[:, None] * (Z / dg[:, None] - A)
        K[nome].data.foreach_set('co', (P + D + (A - A0)[g]).astype(np.float32).ravel())


def orelha(o, ros, vi, moreno):
    """Dentro da orelha o traço do contorno riscava a dobra em zigue-zague: ali só a volta de fora o leva."""
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); N = np.array([v.normal[:] for v in me.vertices]); u, v = np.abs(P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000; k = (moreno > .5) & (u > 54) & (u < 92) & (v > -50) & (v < 20) & (P[:, 1] > -.075) & (P[:, 1] < .03) & ((N[:, 1] < -.30) | (u > 62) & ((N[:, 1] < .15) | (u < 71)) & (v > -42))
    b.alisa(o, ros, lambda u, v, y: moreno * suave(59, 65, np.abs(u)) * suave(92, 86, np.abs(u)) * suave(-34, -24, v) * suave(22, 14, v) * suave(-76, -70, y) * suave(32, 24, y), voltas=10, forca=.5, guarda=.9)
    d = me.uv_layers['boca'].data; q = np.zeros(len(vi) * 2, np.float32); d.foreach_get('uv', q); q = q.reshape(-1, 2); w = k[vi] & (q[:, 0] < .06); q[w, 0] = .06; d.foreach_set('uv', q.ravel()); print('[feicao] orelha sem risco por dentro', int(k.sum()))


def mecha_lisa(o, ros, cor):
    """O dentinho onde o cacho branco começa, uns 10 cm abaixo dos olhos."""
    pelo = np.ptp(cor, axis=1) < .10; claro = suave(.22, .36, cor.mean(1)); b.alisa(o, ros, lambda u, v, y: pelo * claro * suave(38, 46, u) * suave(112, 100, u) * suave(-68, -82, v) * suave(-148, -132, v) * suave(-15, -25, y), voltas=30, forca=.5, guarda=.97)


def tira_fundo(o, ros, vi):
    """O corte da boca marcava como fundo dela a pele de baixo do maxilar, que subiu: ficava preta vista de lado."""
    me = o.data; P = np.array([v.co[:] for v in me.vertices])[vi]; v = (P[:, 2] - ros.origem[1]) * 1000; k = P[:, 1] > ros.boca_y + np.where(v < -72, .026, .030); n = 0
    for nome, valor in (('boca', (0, 0)), ('rosto', None)):
        d = me.uv_layers[nome].data; q = np.zeros(len(vi) * 2, np.float32); d.foreach_get('uv', q); q = q.reshape(-1, 2)
        if valor: k = k & (q[:, 0] > .4); q[k] = valor; n = int(k.sum())
        else: q[k, 1] += 30
        d.foreach_set('uv', q.ravel())
    print('[feicao] fundo da boca fora do pescoço', n, 'cantos')


def luz(o, ros, vi, N0, moreno):
    """A luz de ovo vai até a volta do maxilar, sem serrilhado: a sombra do rosto vira uma curva só."""
    me = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); F = vi.reshape(-1, 3); _, g = np.unique(np.round(P, 6), axis=0, return_inverse=True); g = g.ravel(); m = g.max() + 1
    fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); S = np.zeros((m, 3)); [np.add.at(S, g[F[:, i]], fn) for i in range(3)]; n = (S / (np.linalg.norm(S, axis=1)[:, None] + 1e-15))[g]
    u, v = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000; fr = float(np.percentile(P[(np.abs(u) < 10) & (np.abs(v + 20) < 25) & (P[:, 1] < -.08), 1], 5)); E = np.stack([u / 78 ** 2, (P[:, 1] - fr - .098) * 1000 / 98 ** 2, (v + 22) / 128 ** 2], 1); E /= np.linalg.norm(E, axis=1)[:, None]
    a = np.abs(u); fundo = (P[:, 1] - fr) * 1000; q = suave(-.05, .62, (n * E).sum(1)); q = np.maximum(q, suave(46, 36, a) * suave(-86, -76, v) * suave(.2, -.1, n[:, 1])); q *= suave(-7, 1, v - b.liga(MAXILAR, a)) * suave(1., .75, fundo / (62 + 55 * suave(34, 50, a)))
    X = n * (1 - .92 * q)[:, None] + E * (.92 * q)[:, None]; X /= np.linalg.norm(X, axis=1)[:, None]
    e = np.array([x.vertices[:] for x in me.edges]); e = np.unique(np.sort(g[e], 1), axis=0); e = e[e[:, 0] != e[:, 1]]; Y = np.zeros((m, 3)); Y[g] = X; pe = np.zeros(m); np.maximum.at(pe, g, moreno); solto = np.where((pe[e] > .5).all(1))[0]; e = e[solto]; dg = np.maximum(np.bincount(e.ravel(), minlength=m), 1)
    for _ in range(26):
        Z = np.zeros_like(Y); np.add.at(Z, e[:, 0], Y[e[:, 1]]); np.add.at(Z, e[:, 1], Y[e[:, 0]]); Z /= dg[:, None]; Y = np.where((np.bincount(e.ravel(), minlength=m) > 0)[:, None], .5 * Y + .5 * Z, Y); Y /= np.linalg.norm(Y, axis=1)[:, None] + 1e-12
    X = Y[g]; w = (moreno * np.maximum(suave(-4, -18, v), suave(38, 48, a)) * suave(30, 20, v) * suave(-148, -132, v) * suave(74, 64, a) * suave(.03, -.01, P[:, 1]) * np.where(v > -36, suave(65, 58, a), 1))[vi][:, None]
    R = N0 * (1 - w) + X[vi] * w; R /= np.linalg.norm(R, axis=1)[:, None]; me.normals_split_custom_set([tuple(x) for x in R]); print('[feicao] luz do maxilar', int((w > .5).sum()), 'cantos')


def luz_mecha(o, ros, vi, cor):
    """As mechas em volta do rosto: normais alisadas ao longo do fio, para a sombra correr em faixa e não em dentes de triângulo."""
    me = o.data; me.calc_normals_split(); R = np.zeros(len(vi) * 3, np.float32); me.loops.foreach_get('normal', R); R = R.reshape(-1, 3).astype(float); n = len(me.vertices); P = np.array([v.co[:] for v in me.vertices]); u, v = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000
    k = (np.ptp(cor, axis=1) < .085) & (np.abs(u) < 135) & (v > -190) & (v < 140) & (P[:, 1] < -.02); marca = {g.index for g in o.vertex_groups if g.name.startswith('marca_')}
    for i in np.where(k)[0]: k[i] = not any(g.group in marca for g in me.vertices[i].groups)
    face = np.zeros(n, bool); uv = np.zeros(len(vi) * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', uv); face[vi[uv[::2] > .5]] = True; k &= ~face
    N = np.stack([np.bincount(vi, R[:, j], n) for j in range(3)], 1); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-12; e = np.array([x.vertices[:] for x in me.edges]); e = e[k[e].all(1)]; e = e[(N[e[:, 0]] * N[e[:, 1]]).sum(1) > .1]; g = np.bincount(e.ravel(), minlength=n); N0 = N.copy()
    for _ in range(14): Z = np.zeros_like(N); np.add.at(Z, e[:, 0], N[e[:, 1]]); np.add.at(Z, e[:, 1], N[e[:, 0]]); N = np.where((g > 0)[:, None], .5 * N + .5 * Z / np.maximum(g, 1)[:, None], N); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-12
    w = ((g > 0) & k)[vi]; R[w] = N[vi[w]]; me.normals_split_custom_set([tuple(x) for x in R]); print('[feicao] luz das mechas', int(k.sum()), 'pontos')
