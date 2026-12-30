"""Carmem: jovem, ruiva, olhar de quem vende. Medidas tiradas de Art/Meshy/moradores/carmem.png (1,40 mm por pixel; meio dos olhos em 448,5, 171)."""
import numpy as np
from feicoes import base as b
from mor_face import suave

OLHOS = dict(o=((286, 357), (510, 357)), hw=58, hh=23, r=28.5, iris=(.56, .325, .095), forma=(.30, .78, .92, 1.04, .14), asa=.38, branco=(.965, .945, .92), risco=2.3, sombra=(.46, .20, .16, 0.), boca=(309.5, 486.5, (542, 553.5, 559, 560.5, 559, 553.5, 542)), cor_cilio=(.075, .040, .040))
# os cílios, em mm (a de cima engrossa para fora e vira o rabo de gato; os fios de fora são longos e curvos, a marca do olhar dela)
CILIO = dict(cima=((0, .5), (.18, 1.6), (.42, 2.8), (.70, 3.9), (.88, 4.1), (1, 3.5)), asa=(7.0, 2.6), fios=((-.34, 3.0, .9, 1.2), (-.50, 4.4, .9, 1.5), (-.67, 5.7, .6, 1.7), (-.83, 6.6, .3, 1.8)), baixo=((0, 0), (.36, .1), (.70, 1.2), (1, 2.8)))
FORMA = dict(labio=(6.6, 10.8, 2.1, 2.6), passo=2.0)
TRACO = dict(sem=('nariz', 'sobrancelha'), nariz=(-42., 12.), boca=((.60, .10, .17), (.76, .13, .21), .97, .26), rubor=((42, -27), (15, 10), (1.0, .83, .80), .34))
# o contorno do rosto na arte, visto de frente: (meia largura, altura), da orelha ao queixo
ARTE = ((63.5, -14), (62, -28), (59.5, -42), (55, -55), (48, -67.5), (37, -79), (25, -88.8), (12.6, -96.2), (0, -99))
# a primeira passada, antes do recorte da face nova, usa um queixo um pouco mais largo: com o fino a beira do recorte se cruzava
ANTES = ((63.5, -14), (62, -28), (59.5, -42), (55, -55), (47.5, -67.5), (38, -78.5), (26.5, -88.5), (13.5, -96), (0, -99))
MEIO = -36.        # altura do ponto de onde se medem os raios do contorno


def camada(me, nome): Z = np.zeros(len(me.polygons), int); me.attributes[nome].data.foreach_get('value', Z); return Z


def pele_de(o):
    """Pontos só de pele (nem cabelo, nem pano, nem ouro)."""
    me = o.data; F = np.array([p.vertices[:] for p in me.polygons]); Z = camada(me, 'zxp'); n = len(me.vertices); pele = np.zeros(n, bool); pele[F[Z == 0]] = True; pele[F[Z != 0]] = False; g = {v.index for v in o.vertex_groups if v.name.startswith(('marca_', 'zx_brinco'))}
    return pele & ~np.array([any(x.group in g and x.weight > .3 for x in v.groups) for v in me.vertices])


def afina_malha(o, ros, voltas=2):
    """A pele do maxilar e do pescoço vinha em triângulos de 1 cm: era deles o queixo de polígono. Cada lado se parte ao meio, em curva."""
    import bmesh
    me = o.data; pele = pele_de(o); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); tag = bm.verts.layers.int.new('zp')
    for v, p in zip(bm.verts, pele): v[tag] = int(p)
    n0 = len(bm.verts)
    for _ in range(voltas):
        es = [e for e in bm.edges if e.calc_length() > .0032 and all(v[tag] and abs(v.co.x - ros.meio) < .076 and -.128 < v.co.z - oz < .012 and v.co.y < (-.038 if v.co.z - oz > -.050 else .012) for v in e.verts)]
        r = bmesh.ops.subdivide_edges(bm, edges=es, cuts=1, smooth=.85, use_grid_fill=True, use_only_quads=False)
        for v in r['geom_inner']:
            if isinstance(v, bmesh.types.BMVert): v[tag] = 1
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    for f in bm.faces: f.smooth = True
    bm.verts.layers.int.remove(tag); bm.to_mesh(me); bm.free(); me.update(); print('[feicao] malha do maxilar', n0, '->', len(me.vertices))


def raio_da_arte(a, arte=None):
    """Raio do contorno da arte para o ângulo a (0 = para baixo, 90 = para o lado)."""
    p = np.array(arte or ARTE, float); q = np.degrees(np.arctan2(p[:, 0], MEIO - p[:, 1])); return b.liga(list(zip(q, np.hypot(p[:, 0], p[:, 1] - MEIO))), a)


def estica(o, ros, solto, rigor, diz=''):
    """Pele esticada sem caroços (placa fina): os pontos de solto(u, v, y) > 0 vão para a superfície mais lisa que ainda fica perto de onde estavam; rigor(u, v, y):
    quanto cada um se prende ao lugar de antes. O resto não anda, e as formas andam junto."""
    me = o.data; K = me.shape_keys.key_blocks if me.shape_keys else None; oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; P = np.array([v.co[:] for v in (K['base'].data if K else me.vertices)]) * 1000; L = np.stack([P[:, 0] - ros.meio * 1000, P[:, 2] - oz * 1000, P[:, 1]], 1)
    _, ig, g = np.unique(np.round(P, 3), axis=0, return_index=True, return_inverse=True); g = g.ravel(); m = len(ig); Q = P[ig]; w = np.full(m, 9.); np.minimum.at(w, g, solto(*L.T)); r = rigor(*L.T)[ig]; livre = np.where(w > .02)[0]; F = g[np.array([p.vertices[:] for p in me.polygons])]; vz = np.zeros(m, bool); vz[livre] = True
    F = F[vz[F].any(1)]; F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 2] != F[:, 0])]; W = {}
    for i in range(3):
        a, b_, c = F[:, i], F[:, (i + 1) % 3], F[:, (i + 2) % 3]; e, f = Q[a] - Q[c], Q[b_] - Q[c]; ct = np.clip((e * f).sum(1) / (np.linalg.norm(np.cross(e, f), axis=1) + 1e-6), .08, 3.) / 2
        for x, y, z in zip(a.tolist(), b_.tolist(), ct.tolist()): W[(x, y)] = W.get((x, y), 0) + z; W[(y, x)] = W.get((y, x), 0) + z
    us = sorted({x for k in W for x in k}); pos = {x: i for i, x in enumerate(us)}; n = len(us); A = np.zeros((n, n), np.float32)
    for (x, y), z in W.items(): A[pos[x], pos[y]] = z
    A = A / np.maximum(A.sum(1), 1e-6)[:, None] - np.eye(n, dtype=np.float32); us = np.array(us); fl = vz[us]; todas = np.array([True] * n); borda = ~fl
    # a beira presa só empresta o lugar: a curvatura dela vem de fora e não entra na conta
    anel = fl | (np.abs(A[:, fl]).sum(1) > .55); A = A[anel]; X = Q[us]; lam = r[us][fl] * (1 + 60 * (1 - np.clip(w[us][fl], 0, 1)) ** 4); Al = A[:, fl].astype(float); M_ = Al.T @ Al; M_[np.diag_indices(len(M_))] += lam; rhs = -Al.T @ (A[:, borda] @ X[borda]) + lam[:, None] * X[fl]; D = np.zeros((m, 3)); D[us[fl]] = np.linalg.solve(M_, rhs) - X[fl]; D = D[g] / 1000
    for c in (K or [me.vertices]):
        dados = c.data if K else c; Y = np.zeros(len(P) * 3, np.float32); dados.foreach_get('co', Y); dados.foreach_set('co', (Y.reshape(-1, 3) + D).astype(np.float32).ravel())
    if K: me.vertices.foreach_set('co', (P / 1000 + D).astype(np.float32).ravel())
    me.update(); print('[feicao] estica', diz, len(livre), 'pontos, até', round(float(np.linalg.norm(D, axis=1).max() * 1000), 1), 'mm em', L[np.argmax(np.linalg.norm(D, axis=1))].round(0))


def contorna(o, ros, forca=1., diz='', arte=None):
    """Leva o contorno do rosto, visto de frente, para a curva contínua da arte. O que está perto do meio não anda; o pescoço e as orelhas também não."""
    me = o.data; K = me.shape_keys.key_blocks if me.shape_keys else None; oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; P = np.array([v.co[:] for v in (K['base'].data if K else me.vertices)]); u, v, y = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000; pele = pele_de(o)
    r = np.hypot(u, v - MEIO); a = np.degrees(np.arctan2(u, MEIO - v)); fundo = np.interp(v, (-106, -84, -50, -40), (-76, -70, -40, -38)); beira = pele & (y < fundo) & (v > -106) & (np.abs(a) < 86); G = np.arange(-85, 86, 2.5); s = np.zeros(len(G))
    for i, g in enumerate(G): k = beira & (np.abs(a - g) < 3.); s[i] = r[k].max() if k.any() else np.nan
    k = np.isfinite(s); s = np.interp(G, G[k], s[k]); fim = suave(82, 62, np.abs(G)); f = 1 + (raio_da_arte(np.abs(G), arte) / s - 1) * fim * forca; f = np.convolve(np.pad(f, 2, 'edge'), (.1, .2, .4, .2, .1), 'valid')
    q = np.interp(a, G, f, 1., 1.); w = pele * suave(.35, .95, r / np.interp(a, G, s)) * suave(fundo + 45, fundo + 6, y) * suave(-128, -104, v); m = 1 + (q - 1) * w; D = np.stack([u * (m - 1), np.zeros(len(P)), (v - MEIO) * (m - 1)], 1) / 1000
    for c in (K or [me.vertices]):
        dados = c.data if K else c; X = np.zeros(len(P) * 3, np.float32); dados.foreach_get('co', X); dados.foreach_set('co', (X.reshape(-1, 3) + D).astype(np.float32).ravel())
    if K: me.vertices.foreach_set('co', (P + D).astype(np.float32).ravel())
    me.update(); print('[feicao] contorno da arte', diz, 'raio', s[::11].round(1), 'fator', f.min().round(3), f.max().round(3), 'anda', round(float(np.linalg.norm(D, axis=1).max() * 1000), 1), 'mm')


def longe_da_orelha(o): pele = pele_de(o) * 1.; return lambda u, v, y: pele * np.where(v > -62, np.maximum(suave(-34, -46, y), suave(-50, -62, v)), 1.) * suave(8, -8, y)


def mede_maxilar(o, ros):
    """A linha do maxilar da malha nova, em volta do pescoço (0 na frente, 100 no lóbulo): onde a pele vira para baixo. É sobre ela que reparos/carmem.py pinta a sombra
    do queixo; a tabela de lá era da malha de antes, e a sombra subia na bochecha."""
    import reparos.carmem as rc
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); N = np.array([v.normal[:] for v in me.vertices]); pele = pele_de(o); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; k = pele & (P[:, 2] > oz - .108) & (P[:, 2] < oz - .030) & (P[:, 1] < .02) & (np.abs(P[:, 0]) < .075); ang = np.degrees(np.arctan2(np.abs(P[:, 0] + .0007), -(P[:, 1] + .02))); G = np.arange(0, 96, 5.); Z = np.full(len(G), np.nan)
    for i, g in enumerate(G):
        q = k & (np.abs(ang - g) < 4) & (np.abs(N[:, 2] + .72) < .12) & ((P[:, 2] - oz) * 1000 < np.interp(ang, (0, 30, 60, 95), (-88, -74, -56, -40)))
        if q.sum() > 3: Z[i] = np.median(P[q, 2])
    t = np.isfinite(Z); print('[feicao] linha do maxilar', dict(zip(G[t].astype(int).tolist(), ((Z[t] - oz) * 1000).round(1).tolist())))
    c = np.polyfit(G[t], Z[t], 4); g = np.arange(0, G[t].max() + 1, 3.); z = np.polyval(c, g); g, z = np.append(g, (105, 118)), np.append(z, (max(1.5290, z[-1] + .012), 1.5400)); rc.traco_do_rosto = lambda *a: None; return g, z        # a linha e a sombra pintadas lá seguiam a malha de antes


def pescoco(o, ros, px):
    """A pele de antes, do maxilar ao pescoço, vinha com manchas e uma sombra borrada que não seguia o queixo. Ela ganha um tom só; a sombra é desenhada no fim, na malha pronta (sombra_do_queixo)."""
    import reparos.carmem as rc
    me = o.data; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); C = P[F].mean(1); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; v = (C[:, 2] - oz) * 1000; pele = pele_de(o)
    k = np.where(pele[F].all(1) & (np.abs(C[:, 0]) < .078) & (v > -172) & (v < 12) & (C[:, 1] < np.where(v > -56, np.where(v > -22, -.022, -.036), .085)))[0]; y, x, _, q = rc.rasteriza(P, F, uv, k, W, H, .5); c = px[y, x, :3].copy(); r = np.maximum(c[:, 0], 1e-3); v = (q[:, 2] - oz) * 1000; e = (r > .55) & (c[:, 1] / r > .56) & (c[:, 2] / r > .36)
    tom = np.median(c[e & (v < -30) & (v > -75) & (q[:, 1] < -.05)], 0)
    novo = tom; w = suave(-168, -138, v) * np.where(v > -30, suave(12, 4, v) * suave(.46, .54, c[:, 1] / r) * suave(1., .94, c[:, 1] / r) * suave(.40, .52, r), 1.); w = (w * np.where(v > -56, np.where(v > -22, suave(-.022, -.030, q[:, 1]), suave(-.036, -.044, q[:, 1])), suave(.085, .070, q[:, 1])))[:, None]; px[y, x, :3] = c * (1 - w) + novo * w
    ros.tom_pescoco = tom; print('[feicao] pescoço', len(y), 'pontos, tom', tom.round(3))


def sombra_do_queixo(o, ros):
    """A sombra debaixo do queixo, na malha pronta: o maxilar ainda anda depois de pescoco(), e pintada lá a borda saía torta e esfiapada."""
    import bpy, reparos.carmem as rc
    me = o.data; im = bpy.data.images[ros.nome + '_cor']; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); C = P[F].mean(1); oz = ros.origem[1]; v = (C[:, 2] - oz) * 1000
    k = np.where(pele_de(o)[F].all(1) & (np.abs(C[:, 0]) < .078) & (v > -160) & (v < -50) & (C[:, 1] < .085))[0]; y, x, _, q = rc.rasteriza(P, F, uv, k, W, H, .5); c = px[y, x, :3].copy(); v = (q[:, 2] - oz) * 1000; u = np.abs(q[:, 0] - ros.meio) * 1000; a = np.degrees(np.arctan2(np.abs(q[:, 0] + .0007), -(q[:, 1] + .02))); d = v - b.liga(MAXILAR, a) + np.interp(a, (0, 12, 24, 42), (3.4, 2.9, 1.0, 0)); borda = -125 + 34 * (u / 36) ** 2
    sombra = suave(1.2, -1.2, d) * suave(borda - 3.2, borda + 3.2, v) * suave(150, 118, a); novo = ros.tom_pescoco * (1 - sombra[:, None] * (1 - np.array((.88, .80, .79)))); w = (suave(9, 5, d) * suave(-150, -136, v) * suave(.085, .070, q[:, 1]))[:, None]; px[y, x, :3] = c * (1 - w) + novo * w; 
    # a linha do maxilar, do lóbulo ao ponto onde o contorno começa: em 3/4 o maxilar olha para o lado e não faz silhueta, e só a sombra o separava do pescoço
    meia = np.interp(a, (6, 30, 70, 100, 112), (.25, .46, .54, .46, .20)); linha = suave(meia + .48, meia - .34, np.abs(d)) * suave(21, 31, a) * suave(113, 98, a); px[y, x, :3] *= 1 - (.88 * linha)[:, None] * (1 - np.array((.50, .33, .30))); im.pixels = px.ravel(); im.save(); print('[feicao] sombra do queixo', int((w > .5).sum()), 'pontos')


def zona_do_avesso(P, ros):
    """Quanto cada ponto (em metros) está na folha de cabelo que desce por trás da têmpora esquerda: o lado de dentro da franja, em triângulos de 2 cm."""
    oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; u, v, y = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000; return suave(48, 54, u) * suave(124, 106, u) * suave(-86, -56, v) * suave(56, 34, v) * suave(8, -14, y)


def normal_lisa(o, faces, voltas=6):
    me = o.data; P = np.array([v.co[:] for v in (me.shape_keys.key_blocks['base'].data if me.shape_keys else me.vertices)]); F = np.array([p.vertices[:] for p in me.polygons]); _, g = np.unique(np.round(P, 6), axis=0, return_inverse=True); g = g.ravel(); G = g[F[faces]]; n = np.cross(P[F[faces][:, 1]] - P[F[faces][:, 0]], P[F[faces][:, 2]] - P[F[faces][:, 0]]); m = g.max() + 1; N = np.zeros((m, 3)); [np.add.at(N, G[:, i], n) for i in range(3)]; E = np.unique(np.sort(np.concatenate([G[:, (0, 1)], G[:, (1, 2)], G[:, (2, 0)]]), 1), axis=0); un = lambda X: X / (np.linalg.norm(X, axis=1)[:, None] + 1e-12); N = un(N)
    for _ in range(voltas): N = un(N + .9 * np.stack([np.bincount(E[:, 0], N[E[:, 1], k], m) + np.bincount(E[:, 1], N[E[:, 0], k], m) for k in range(3)], 1) / np.maximum(np.bincount(E.ravel(), minlength=m), 1)[:, None])
    return N[g]


def avesso_da_franja(o, ros, px):
    """Por dentro da franja a pintura era de retalhos de outras mechas, um por triângulo. A folha toda ganha fios contínuos, que seguem a queda da franja, na sombra."""
    import reparos.carmem as rc
    me = o.data; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); pelo = camada(me, 'zxp') == 5; N = normal_lisa(o, pelo, 7); k = np.where(pelo & (zona_do_avesso(P[F].mean(1), ros) > .01))[0]; oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2
    y, x, _, q = rc.rasteriza(P, F, uv, k, W, H, .6); nx = rc.rasteriza(N, F, uv, k, W, H, .6)[3][:, 0]; u, v = (q[:, 0] - ros.meio) * 1000, (q[:, 2] - oz) * 1000; atr = (u + .95 * v - .35 * q[:, 1] * 1000); ao = u - v; fio = rc.ruido(atr * .22 + 40, ao * .010 + 9, 31); fundo = suave(-22, -62, q[:, 1] * 1000)
    w = (suave(.50, .05, nx) * zona_do_avesso(q, ros))[:, None]; novo = np.array((.605, .250, .142)) * ((.88 + .20 * fio) * (.70 + .30 * fundo))[:, None]; px[y, x, :3] = px[y, x, :3] * (1 - w) + novo * w; print('[feicao] avesso da franja', len(k), 'faces', len(y), 'pontos')


def lascas(o, ros):
    """Restos soltos da pele de antes, em pé dentro da bochecha, furavam a face nova: vão para dentro da cabeça."""
    me = o.data; K = me.shape_keys.key_blocks; P = np.array([v.co[:] for v in K['base'].data]); F = np.array([p.vertices[:] for p in me.polygons]); Z = camada(me, 'zxp'); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; velha = (Z == 0) & (np.array([l.uv[0] for l in me.uv_layers[0].data]).reshape(-1, 3).mean(1) < .5); _, g = np.unique(np.round(P, 6), axis=0, return_inverse=True); g = g.ravel(); G = g[F]
    p = np.arange(g.max() + 1); fs = np.where(velha)[0]
    for _ in range(60):
        m = p[G[fs]].min(1); q = p.copy(); [np.minimum.at(q, G[fs, i], m) for i in range(3)]
        if (q == p).all(): break
        p = q
    r = p[G[fs, 0]]; nova = np.zeros(len(p), bool); nova[G[~velha].ravel()] = True; sai = np.zeros(len(p), bool)
    for c in np.unique(r):
        k = fs[r == c]; q = P[F[k]].reshape(-1, 3); u, v = np.abs(q[:, 0] - ros.meio) * 1000, (q[:, 2] - oz) * 1000
        if len(k) < 80 and u.max() < 64 and u.min() > 40 and v.max() < 16 and v.min() > -30 and not nova[G[k]].any(): sai[G[k]] = True
    s = sai[g]
    for k in K: X = np.zeros(len(P) * 3, np.float32); k.data.foreach_get('co', X); X = X.reshape(-1, 3); X[s, 1] += .022; X[s, 0] = ros.meio + (X[s, 0] - ros.meio) * .70; k.data.foreach_set('co', X.ravel())
    print('[feicao] lascas para dentro', int(s.sum()), 'pontos')


def restos_do_olho(o, ros):
    """Lascas das pálpebras de antes, que com o olho novo, menor, ficaram à mostra: vão para trás da face."""
    me = o.data; K = me.shape_keys.key_blocks; P = np.array([v.co[:] for v in K['base'].data]); F = np.array([p.vertices[:] for p in me.polygons]); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; nova = np.zeros(len(P), bool); nova[F[np.array([l.uv[0] for l in me.uv_layers[0].data]).reshape(-1, 3).mean(1) > .5]] = True; u, v, y = np.abs(P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000
    k = np.where(~nova & (camada_pt(o) == 0) & (u < 57) & (u > 10) & (v > -20) & (v < 26))[0]; i = np.where(nova & (v > -30) & (v < 36))[0]; D = np.hypot(P[k][:, None, 0] - P[i][None, :, 0], P[k][:, None, 2] - P[i][None, :, 2]) * 1000; frente = y[i][D.argmin(1)]; k = k[(y[k] < frente + 14) & (y[k] > frente - 6)]
    for c in K: X = np.zeros(len(P) * 3, np.float32); c.data.foreach_get('co', X); X = X.reshape(-1, 3); X[k, 1] += .022; c.data.foreach_set('co', X.ravel())
    print('[feicao] restos do olho', len(k), 'pontos')


def camada_pt(o): me = o.data; F = np.array([p.vertices[:] for p in me.polygons]); z = np.zeros(len(me.vertices), int); Z = camada(me, 'zxp'); z[F.ravel()] = np.repeat(Z, 3); return z


# a linha do maxilar que se quer: (graus em volta do pescoço, altura): sobe do queixo ao lóbulo numa curva só
MAXILAR = ((0, -94.5), (15, -91.5), (30, -86), (45, -79), (60, -71), (75, -62), (90, -53), (105, -44), (125, -40))


def sobe_o_maxilar(o, ros, linha):
    """O canto do maxilar era baixo e reto, pesado de lado: a pele em volta dele sobe até a curva pedida, com a sombra pintada junto."""
    me = o.data; K = me.shape_keys.key_blocks; P = np.array([v.co[:] for v in K['base'].data]); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; a = np.degrees(np.arctan2(np.abs(P[:, 0] + .0007), -(P[:, 1] + .02))); v = (P[:, 2] - oz) * 1000; z = (np.interp(a, *linha) - oz) * 1000; d = v - z; falta = b.liga(MAXILAR, a) - z; dz = falta * np.exp(-(d / np.where(d > 0, 20, 26)) ** 2) * pele_de(o) * suave(8, 25, a) * suave(118, 92, a) * (P[:, 1] < .02) * suave(-20, -34, v)
    for c in list(K) + [None]:
        dados = me.vertices if c is None else c.data; X = np.zeros(len(P) * 3, np.float32); dados.foreach_get('co', X); X[2::3] += (dz / 1000).astype(np.float32); dados.foreach_set('co', X)
    me.update(); print('[feicao] maxilar sobe até', dz.max().round(1), 'e desce até', dz.min().round(1), 'mm')


def luz_lisa(o, faces, peso, voltas, puxa=None):
    """Normais sem degrau: a média das vizinhas, só dentro das faces pedidas. puxa: vetor somado, por ponto (vira a pele para a luz)."""
    me = o.data; me.calc_normals_split(); vi = np.array([l.vertex_index for l in me.loops]); N = np.array([l.normal[:] for l in me.loops]); P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); _, g = np.unique(np.round(P, 6), axis=0, return_inverse=True); g = g.ravel(); n = g.max() + 1; L = np.repeat(faces, 3); a = g[vi]; F = a.reshape(-1, 3)[faces]; E = np.concatenate([F[:, (0, 1)], F[:, (1, 2)], F[:, (2, 0)]]); E = np.unique(np.sort(E, 1), axis=0)
    M = np.stack([np.bincount(a[L], N[L, k], n) for k in range(3)], 1); norma = lambda X: X / (np.linalg.norm(X, axis=1)[:, None] + 1e-12); M = norma(M)
    for _ in range(voltas): M = norma(M + .9 * np.stack([np.bincount(E[:, 0], M[E[:, 1], k], n) + np.bincount(E[:, 1], M[E[:, 0], k], n) for k in range(3)], 1) / np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None])
    w = (peso(P)[vi] * L)[:, None]; R = M[a] + (puxa(P)[vi] if puxa else 0); N = norma(N * (1 - w) + norma(R) * w); me.normals_split_custom_set([tuple(x) for x in N])


def termina(o, ros, cab):
    oz = ros.origem[1] * 1000; me = o.data; F = np.array([p.vertices[:] for p in me.polygons]); pele = pele_de(o); mm = lambda P: ((P[:, 0] - ros.meio) * 1000, P[:, 2] * 1000 - oz, P[:, 1] * 1000)
    def peso(P): u, v, y = mm(P); return suave(-56, -72, v) * suave(-150, -128, v) * suave(40, 10, y)
    def puxa(P): u, v, y = mm(P); return (suave(-66, -92, v) * suave(-60, -80, y))[:, None] * np.array((0, -.75, .45))
    luz_lisa(o, pele[F].all(1), peso, 14, puxa)
    # o lado do maxilar olhava para baixo e a luz do jogo riscava nele uma faixa cinza, da orelha ao queixo: ele segue a luz da bochecha
    def lado(P): u, v, y = mm(P); a = np.degrees(np.arctan2(np.abs(P[:, 0] + .0007), -(P[:, 1] + .02))); return np.exp(-((v - b.liga(MAXILAR, a) - 3) / 11) ** 2) * suave(6, 26, np.abs(u)) * suave(-34, -52, v) * suave(12, -4, y)
    luz_lisa(o, pele[F].all(1), lado, 12, lambda P: lado(P)[:, None] * np.array((0, -.40, .55)))
    def canto(P): u, v, y = mm(P); return suave(57, 63, np.abs(u)) * suave(-44, -30, v) * suave(14, 4, v) * suave(-26, -40, y) * (np.linalg.norm(P[:, None, :] - ros.flor[None, ::1], axis=2).min(1) > .0004 if len(P) * len(ros.flor) < 4e7 else 1.)
    luz_lisa(o, pele[F].all(1), canto, 12)        # a luz da têmpora não muda de tom entre a pele de antes e a face nova
    luz_lisa(o, camada(me, 'zxp') == 5, lambda P: .92 * zona_do_avesso(P, ros), 10)
    # o cabelo ao lado do pescoço tem duas covas fundas que olhavam para trás da luz: viravam manchas escuras soltas, sem relação com as mechas pintadas
    def covas(P): u, v, y = mm(P); return .90 * suave(40, 56, np.abs(u)) * suave(-150, -118, v) * suave(10, -22, v) * suave(-96, -70, y) * suave(100, 62, y)
    luz_lisa(o, camada(me, 'zxp') == 5, covas, 12, lambda P: covas(P)[:, None] * np.stack([np.sign(mm(P)[0]) * .35, np.zeros(len(P)), np.full(len(P), .10)], 1))
    import bpy
    poe_mechas(o, ros); poe_mechas(bpy.data.objects[o.name + '_lod1'], ros, False); pinta_mechas(o.name)


def pontos_da_flor(o, px):
    """A rosa e as folhas estão na camada da pele: guarda onde ficam, pela cor, para a têmpora não as arrastar."""
    me = o.data; H, W = px.shape[:2]; F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2).mean(1); c = px[np.clip((uv[:, 1] * H).astype(int), 0, H - 1), np.clip((uv[:, 0] * W).astype(int), 0, W - 1), :3]; P = np.array([v.co[:] for v in me.vertices]); r = np.maximum(c[:, 0], 1e-3)
    k = (camada(me, 'zxp') == 0) & ((c[:, 1] / r < .40) | (c[:, 1] / r > .98)) & (P[F][:, :, 2].min(1) > 1.50); return np.unique(np.round(P[np.unique(F[k])], 4), axis=0)


def tempora(o, ros):
    """Debaixo da rosa e da franja um canto da pele de antes sobrava 6 mm para fora e fazia um degrau no contorno, da têmpora à maçã. Só depende do lugar: a costura não abre."""
    me = o.data; K = me.shape_keys.key_blocks; P = np.array([v.co[:] for v in K['base'].data]); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; u, v, y = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000; a = np.abs(u)
    w = pele_de(o) * suave(-34, -17, v) * suave(26, 12, v) * suave(-18, -32, y) * (a < 84); d = -np.sign(u) * np.maximum(a - 63.5, 0) * .85 * w
    i = np.where(np.abs(d) > .02)[0]; flor = np.linalg.norm(P[i][:, None] - ros.flor[None], axis=2).min(1) < .0004; d[i[flor]] = 0
    for c in list(K) + [None]:
        dados = me.vertices if c is None else c.data; X = np.zeros(len(P) * 3, np.float32); dados.foreach_get('co', X); X[0::3] += (d / 1000).astype(np.float32); dados.foreach_set('co', X)
    me.update(); print('[feicao] têmpora', int((np.abs(d) > .3).sum()), 'pontos, até', np.abs(d).max().round(1), 'mm')


def limpa_a_tempora(o, ros, px):
    """Diante das orelhas a pele de antes tinha restos rosados e pedaços de cabelo borrados: um tom só, o do rosto."""
    import reparos.carmem as rc
    me = o.data; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); C = P[F].mean(1); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; v = (C[:, 2] - oz) * 1000; a = np.abs(C[:, 0] - ros.meio) * 1000
    k = np.where(pele_de(o)[F].all(1) & (a > 50) & (a < 86) & (v > -48) & (v < 8) & (C[:, 1] < -.026) & (C[:, 1] > -.100))[0]; y, x, _, q = rc.rasteriza(P, F, uv, k, W, H, .5); c = px[y, x, :3].copy(); r = np.maximum(c[:, 0], 1e-3); g = c[:, 1] / r; v = (q[:, 2] - oz) * 1000
    w = (suave(.42, .50, g) * suave(1., .92, g) * suave(8, 2, v) * suave(-48, -40, v) * suave(-.026, -.036, q[:, 1]) * suave(50, 56, np.abs(q[:, 0] - ros.meio) * 1000))[:, None]; px[y, x, :3] = c * (1 - w) + np.array((.835, .592, .42)) * w; print('[feicao] têmpora limpa', len(k), 'faces', int((w > .5).sum()), 'pontos')


def orelhas(o, ros, px):
    """As orelhas vinham mais rosadas e claras que o rosto: o tom médio vira o da pele, e o desenho de dentro fica."""
    import reparos.carmem as rc
    me = o.data; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); C = P[F].mean(1); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; v = (C[:, 2] - oz) * 1000
    k = np.where(pele_de(o)[F].all(1) & (np.abs(C[:, 0] - ros.meio) > .054) & (np.abs(C[:, 0] - ros.meio) < .088) & (v > -60) & (v < 24) & (C[:, 1] > -.046) & (C[:, 1] < .02))[0]; y, x, _, q = rc.rasteriza(P, F, uv, k, W, H, .5); c = px[y, x, :3].copy(); r = np.maximum(c[:, 0], 1e-3); e = (r > .55) & (c[:, 1] / r > .5) & (c[:, 2] / r > .34)
    f = np.array((.835, .592, .42)) / np.median(c[e], 0); w = (e * suave(-.046, -.040, q[:, 1]))[:, None]; px[y, x, :3] = np.clip(c * (1 + (f - 1) * w), 0, 1); print('[feicao] orelhas', len(k), 'faces, fator', f.round(3))


def cilios(ros, t, y):
    """Cílios desenhados: a linha de cima cresce até o rabo de gato, a de baixo nasce no meio do olho e se une a ele, e os fios de fora saem em arco e afinam."""
    k = CILIO; sx, sy = ros.hw * 1000, ros.hh * 1000; X = np.stack([t * sx, y * sy], 1); m = np.zeros(len(t)); perto = np.where((np.abs(t) < 1.8) & (np.abs(y) < 2.6))[0]; Q = X[perto]; s_ = np.zeros(len(perto))
    def traco(p, w, aa=.15):
        p = np.asarray(p, float); d = np.full(len(Q), 99.)
        for a, c, wa, wb in zip(p[:-1], p[1:], w[:-1], w[1:]): e = c - a; q = np.clip(((Q - a) @ e) / (e @ e + 1e-9), 0, 1); d = np.minimum(d, np.linalg.norm(Q - a - q[:, None] * e, axis=1) - (wa + (wb - wa) * q))
        np.maximum(s_, suave(aa, -aa, d), out=s_)
    tt = np.linspace(.97, -.97, 70); fr = np.linspace(0, 1, 70); w = b.liga(k['cima'], fr) / 2; p = np.stack([tt * sx, ros.cima(tt) * sy + w * .72], 1); a = p[-1]; ex, ez = k['asa']; q = np.linspace(0, 1, 22)[1:]
    dr = p[-1] - p[-6]; dr = dr / np.linalg.norm(dr); asa = np.stack([a[0] - ex * q, a[1] + dr[1] * ex * .30 * q * (1 - q) + ez * q ** 1.5], 1); traco(np.concatenate([p, asa]), np.concatenate([w, w[-1] * (1 - q) ** .85]))
    for t0, fx, fz, gr in k['fios']: i = np.argmin(np.abs(tt - t0)); c = p[i]; q = np.linspace(0, 1, 14); traco(np.stack([c[0] - fx * (.75 * q + .25 * q * q), c[1] + w[i] * .5 + fz * (.25 * q + .75 * q ** 2.2)], 1), gr / 2 * (1 - q) ** .75)
    # a de baixo: do meio do olho ao canto, e dali por dentro do rabo de gato
    wb = b.liga(k['baixo'], fr) / 2; pb = np.stack([tt * sx, ros.baixo(tt) * sy - wb * .15], 1); q = np.linspace(0, 1, 9)[1:]; c = pb[-1]; alvo = asa[9]; ponte = np.stack([c[0] + (alvo[0] - c[0]) * q, c[1] + (alvo[1] - c[1]) * q ** 1.25], 1); n = 26; traco(np.concatenate([pb[n:], ponte]), np.concatenate([wb[n:], wb[-1] * (1 - .55 * q)]))
    # a dobra da pálpebra: uma linha fina e clara, logo acima do que a pálpebra do jogo cobre ao piscar (mais baixa, ficava cortada ao meio)
    tc = np.linspace(.86, -.92, 40); f = np.linspace(0, 1, 40); guarda = s_.copy(); s_[:] = 0; traco(np.stack([tc * sx, ros.cima(tc) * sy * .94 + b.liga(((0, 4.4), (.25, 6.2), (.46, 7.5), (.7, 8.0), (1, 8.0)), f)], 1), .46 * np.sin(np.pi * np.clip(f, .02, .98)) ** .6, .22); m[perto] = np.maximum(guarda, .38 * s_); return m


def olho(ros, cor, t, y, dx, dz, f):
    """O olho da base sem o traço largo da dobra, que caía rente ao cílio grosso e virava uma segunda linha: a dobra fina é a de cilios()."""
    forte = ros.g['risco']; ros.g['risco'] = 1.; novo = type(ros).olho(ros, cor, t, y, dx, dz, f); ros.g['risco'] = forte        # o risco forte é só da pálpebra de baixo que sobe: fecha a fresta do riso
    m = .92 * ros.cilios(t, y)[:, None]; fora = suave(.0, .06, y - ros.cima(t))[:, None]; return novo * (1 - fora) + (cor * (1 - m) + np.array(ros.g['cor_cilio']) * m) * fora


def repinta_os_olhos(ros):
    """A maquiagem dos olhos com um tom só em toda a faixa que a pálpebra do jogo cobre quando arregala, e a beira macia fora dela: a cobertura some na pele que imita."""
    import bpy
    from mor_face import RES
    im = bpy.data.images[ros.nome + '_cor']; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); M = ros.mapa; ex = abs(ros.olhos[1][0] - ros.meio) * 1000; sx, sy = ros.hw * 1000, ros.hh * 1000; C = ros.pele_pronta; perto = C[(np.abs(np.abs(M.u) - ex) < 8) & (M.v > 13) & (M.v < 16)]; tom = np.median(perto, 0) * SOMBRA
    for lado, f in ((-1, 1), (1, -1)):
        k = np.where((np.hypot((M.u - lado * ex) / (sx * 1.78), (M.v - 3) / 21) < 1) & (np.abs(M.u) < 71)); u, v = M.u[k], M.v[k]; dx = u - lado * ex; t = dx / sx * f; y = v / sy; cor = C[k].astype(float)
        a = y - ros.cima(np.clip(t, -1, 1)); canto_ = suave(.90, 1.45, np.abs(t)); z = suave(ALTO[0] - ALTO[1] * np.clip(t, -1, 1), ALTO[2], a) * suave(1.75, 1.10, t) * suave(-1.95, -1.45, t) * suave(-.15 - .9 * canto_, .0 + 1.1 * canto_, a); z = z[:, None]; base = tom * (1 - np.array((.22, .30, .28)) * (suave(.75, 0, a) * suave(1.05, .7, np.abs(t)))[:, None])
        cor = ros.olho(cor * (1 - z) + base * z, t, y, dx / 1000, v / 1000, f); w = suave(1., .90, np.hypot(dx / (sx * 1.78), (v - 3) / 21))[:, None]; ln, cl = k[0], k[1] + W // 2; px[ln, cl, :3] = px[ln, cl, :3] * (1 - w) + np.clip(cor, 0, 1) * w
    im.pixels = px.ravel(); im.save(); print('[feicao] olhos repintados, tom', tom.round(3)); return tom.astype(float)


# o tom da maquiagem sobre a pele, e até onde ela sobe acima do cílio (em meias alturas do olho): fim, quanto a mais por fora, e até onde é cheia
SOMBRA, ALTO = (.985, .925, .925), (2.05, .25, 1.10)


def molda(o, ro, px, ros):
    import bpy, types
    ros.cilios = types.MethodType(cilios, ros); ros.olho = types.MethodType(olho, ros); ros.g['cilio'] = True
    ros.g['cil'] = (.42, 0.); ros.esc = 1.; b.contorno(o, ros, lado=((-112, 1.), (-97, 1.04), (-82, 1.04), (-62, .98), (-35, .95), (0, .93), (40, .95), (70, 1.)))
    afina_malha(o, ros); onde = longe_da_orelha(o); b.alisa(o, ros, lambda u, v, y: onde(u, v, y) * suave(-135, -115, v) * suave(-14, -26, v), 8, .5, 1.); contorna(o, ros, diz='antes', arte=ANTES); ros.linha_max = mede_maxilar(o, ros); pescoco(o, ros, px); orelhas(o, ros, px); limpa_a_tempora(o, ros, px); avesso_da_franja(o, ros, px)
    ros.flor = pontos_da_flor(o, px); i = [i for i in bpy.data.images if i.size[0] > 0][0]; i.pixels = px.astype(np.float32).ravel()


# o perfil no meio do rosto: (altura, y), da testa ao lábio, em mm do meio dos olhos
PERFIL = ((44, -116.6), (30, -118.6), (20, -118.4), (11, -117.6), (4, -117.1), (-2, -117.0), (-9, -117.9), (-19, -120.6), (-29, -123.9), (-34.5, -125.8), (-37.5, -125.9), (-40.5, -123.9), (-43, -119.4), (-45.5, -114.2), (-49, -111.0), (-53, -109.9))


# a linha dos olhos vista de cima: (|u|, y). Cada olho mora num plano quase reto, que recua do nariz para fora, e a têmpora só dobra depois do canto. Redonda como era, a
# superfície virava no meio da íris: a 35 graus o olho de longe saía cortado e a 65 sobrava uma lasca branca na borda.
PLANO = ((12, -114.9), (14.5, -113.8), (17, -112.5), (20, -111.0), (24, -109.0), (28, -107.0), (32, -105.0), (36, -102.9), (40, -100.6), (44, -98.1), (48, -95.2), (51, -92.5), (54, -89.0), (56, -86.0), (58, -81.9), (60, -77.0), (62, -71.2), (64, -64.5))


def plano_dos_olhos(o, ros):
    """Leva a linha dos olhos para PLANO, com a testa, a maçã e a pele da têmpora atrás dela. Só anda em profundidade: visto de frente o rosto é o mesmo."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    me = o.data; K = me.shape_keys.key_blocks; P = np.array([v.co[:] for v in K['base'].data]); F = np.array([p.vertices[:] for p in me.polygons]); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; u, v, y = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000; pele = pele_de(o); arv = BVHTree.FromPolygons(P.tolist(), F[pele[F].all(1)].tolist()); g = np.arange(10, 65, 1.); a = np.abs(u); D = np.zeros(len(P))
    for lado in (1, -1):
        def mede(x):
            t = [arv.ray_cast(Vector((lado * (x + .013) / 1000 + ros.meio, -.3, (z + .017) / 1000 + oz)), Vector((0, 1, 0)))[0] for z in (-3, 0, 3)]; t = [q.y * 1000 for q in t if q is not None and q.y < -.045]; return np.mean(t) if t else np.nan
        h = np.array([mede(x) for x in g]); bom = np.isfinite(h); h = np.interp(g, g[bom], h[bom]); d = (b.liga(PLANO, g) - h) * suave(11, 16, g); d = np.where(g > 58, np.minimum(d, 0), d); d = np.convolve(np.pad(d, 2, 'edge'), (.1, .2, .4, .2, .1), 'valid'); k = u * lado > 0; D[k] = np.interp(a[k], np.r_[0, g, 70], np.r_[0, d, 0]); print('[feicao] plano dos olhos', lado, d[::5].round(1))
    D *= pele * b.liga(((-58, 0), (-32, .52), (-15, .92), (-6, 1), (10, 1), (24, .62), (46, 0)), v) * suave(-34, -52, y)
    i = np.where(D != 0)[0]; flor = np.linalg.norm(P[i][:, None] - ros.flor[None], axis=2).min(1) < .0004; D[i[flor]] = 0
    for c in list(K) + [None]:
        dados = me.vertices if c is None else c.data; X = np.zeros(len(P) * 3, np.float32); dados.foreach_get('co', X); X[1::3] += (D / 1000).astype(np.float32); dados.foreach_set('co', X)
    me.update()


def relevo(M, H, ros):
    H = b.ovo(M, H, ros, 11)
    # a escultura tinha a testa para a frente e o meio do rosto para dentro: a boca e o queixo vêm para baixo do nariz, a testa recua um pouco
    H = H - b.liga(((8, 0), (-20, 3.0), (-45, 5.0), (-66, 4.6), (-86, 3.4), (-101, 1.2)), M.v) * np.exp(-(M.u / 34) ** 2) + b.morro(M, (0, 17), (46, 17), -1.6, dois=False)
    meio = H[:, H.shape[1] // 2 - 1:H.shape[1] // 2 + 1].mean(1); p = (meio - b.liga(PERFIL, M.v[:, 0])) * suave(44, 34, M.v[:, 0]) * suave(-53, -49, M.v[:, 0]); w = b.liga(((30, 24), (12, 20), (3, 13), (-6, 7.2), (-18, 6.2), (-32, 7.4), (-40, 8.6), (-46, 8.6), (-55, 9)), M.v)
    H = H - p[:, None] * np.exp(-np.abs(M.u / w) ** 2.3) + b.morro(M, (7.8, -38.2), (4.2, 4.6), 3.4, ponta=2.4) + b.morro(M, (4.6, -42.4), (2.4, 1.5), -1.0)
    H = H + b.olhos(M, ros, palpebra=.35, osso=.6) + b.labios(M, ros, *FORMA['labio'], covinha=.7)
    return H + b.morro(M, (40, -22), (18, 14), 1.8, -25) + b.morro(M, (0, -88), (13, 9), 2.2, dois=False)


RISQUINHO = 4.0        # quanto o traço do sorriso passa do canto da boca, em mm


def canto(ros): cx, bw, lin = b.boca_mm(ros); return float(bw), float(lin(bw))


def pinta(T, ros, g):
    # nariz: o vão da sobrancelha que desce pelo lado do dorso, a base na sombra, narinas, asas e a luz na ponta
    ex = abs(ros.olhos[1][0] - ros.meio) * 1000; T.mancha((ex * .36, 6), (4.0, 9), (1.13, 1.26, 1.26), .33)        # tira a mancha estreita da base: esticada pela sobrancelha que sobe, virava um risco em pé
    T.mancha((13, 3), (7.5, 12), (.93, .82, .78), .30)
    T.mancha((0, -44.0), (6.6, 2.4), (.80, .60, .56), .60, dois=False)
    T.risco(((2.9, -43.9), (5.6, -42.1), (9.0, -40.9)), (.45, 1.45, .30), (.38, .19, .17), .82, .36)
    T.risco(((9.4, -41.0), (12.6, -38.8), (13.3, -35.4), (11.9, -31.6)), (.25, .80, .62, .08), (.55, .32, .28), .68, .38); T.mancha((10.6, -36), (3.2, 4.4), (.95, .80, .76), .45)
    T.mancha((0, -31), (7.5, 6), (1.04, 1.035, 1.02), .7, dois=False); T.mancha((.4, -31.6), (2.1, 1.9), (1.20, 1.24, 1.26), 1., dois=False); T.mancha((0, -8), (3.2, 12), (1.03, 1.03, 1.02), .6, dois=False)
    T.mancha((51, -15.5), (3.0, 2.0), (1.08, 1.08, 1.08), .60)
    b.sobrancelha(T, ((14.0, 14.8), (24, 19.0), (36, 23.6), (47, 25.8), (55, 24.2), (62, 20.4)), ((0, 4.4), (.12, 6.0), (.35, 6.0), (.65, 3.9), (.85, 2.3), (1, .5)), (.41, .17, .085))
    # o canto da boca sobe num sorriso de lado, como na arte
    c, z = canto(ros); T.risco(((c - 1.4, z - .7), (c + 1.6, z + .8), (c + RISQUINHO, z + 2.4)), (.80, .75, .15), (.40, .13, .13), .85, .34); T.mancha((c + 4.6, z + 1.6), (2.4, 3.0), (.90, .78, .74), .32)
    ros.pele_pronta, ros.mapa = T.C.copy(), T.M


def move_a_sobrancelha(o, ros, nome, dentro, fora, sobe, junta=0., meio=0., lado=0, alto=12.):
    """Como base.move_sobrancelha, mas só acima dos cílios e da dobra: aqui eles sobem 6 mm além do olho, e a sobrancelha os arrastava."""
    (ud, vd), (uf, vf) = dentro, fora
    def anda(u, v, y):
        a = np.abs(u); q = np.clip((a - ud) / (uf - ud), 0, 1); linha = vd + (vf - vd) * q; g = np.interp(a, (13, 25, 34, 42, 50, 62), (6.2, 10.9, 14.3, 16.0, 15.2, 12.5)); w = np.exp(-((v - linha) / alto) ** 4) * suave(g, g + 4., v) * suave(uf + 16, uf + 3, a) * (.45 + .55 * suave(0, ud, a))
        if lado: w = w * suave(-3, 5, u * lado)
        return -np.sign(u) * junta * (1 - q) * w * suave(1, 7, a), (sobe[0] * (1 - q) + sobe[1] * q + meio * 4 * q * (1 - q)) * w, 0
    b.forma(o, ros, nome, anda)


def humores(o, ros):
    """Sorriso em arco (era um V, cara de mau) e sobrancelha que se abre quando sobe: a ponta de dentro sobe mais que a de fora."""
    cx, bw, lin = b.boca_mm(ros)
    def anda(u, v, y):
        t = (u - cx) / bw; a = np.abs(t); f = v - lin(u); g = np.exp(-(f / 13) ** 2) * suave(1.7, 1.0, a) * suave(-85, -95, y); h = np.where(a < 1, a ** 2.7 - a ** 1.7, 0); return np.sign(t) * 1.5 * np.minimum(a, 1) ** 2 * g, 4.6 * h * g, 0
    b.forma(o, ros, 'sorriso', anda, True)
    ros.esc = 1.6        # só para a ficha: os dentes já aparecem com a boca pouco aberta (a alegria mostrava um vão escuro)
    ros.canto = .00256        # idem: com este valor o jogo mostra, em repouso, o sorriso exatamente como foi esculpido (com o de verdade, 5 mm, ele o achatava)
    # o bico arredonda a boca: os cantos descem ao nível do meio e entram mais (com o sorriso esculpido, o "ó" da surpresa ficava sorrindo)
    def redonda(u, v, y): t = (u - cx) / bw; a = np.abs(t); f = v - lin(u); g = np.exp(-(f / 11) ** 2) * suave(1.9, 1.0, a) * suave(-85, -95, y); return -np.sign(t) * 8.4 * np.minimum(a, 1) ** 1.5 * g, -10.5 * np.minimum(a, 1) ** 2.1 * g, 0
    b.forma(o, ros, 'bico', redonda, True)
    # o risquinho além do canto se recolhe para dentro dele quando a boca faz bico ou abre
    def recolhe(quanto):
        def anda(u, v, y): e = np.abs(u - cx) - bw; f = v - lin(u); w = np.interp(e, (-.5, 0, 5.5, 8, 22), (0, 0, 5.0, 5.4, 0)) * np.exp(-((f - 1.2) / 9) ** 4) * suave(-85, -95, y); return -np.sign(u - cx) * quanto * w, -quanto * .55 * w * np.exp(-((e - 4) / 5) ** 2), 0
        return anda
    b.forma(o, ros, 'bico', recolhe(.95), True); b.forma(o, ros, 'fala', recolhe(.52), True)
    # na tristeza os cantos passam do meio para baixo, e o risquinho vai com eles
    def cai(u, v, y): e = np.abs(u - cx) - bw; a = np.minimum(np.abs(u - cx) / bw, 1); f = v - lin(u); g = np.exp(-(f / 12) ** 2) * suave(-85, -95, y); return 0, -(3.4 * a ** 1.8 * suave(16, 2, e) + 4.4 * np.exp(-((e - 4.2) / 4.0) ** 2)) * g, 0
    b.forma(o, ros, 'triste', cai, True)
    D, F = (14.0, 14.8), (62.0, 19.0)        # pontas da sobrancelha
    for nome, lado in (('testaE', -1), ('testaD', 1)): move_a_sobrancelha(o, ros, nome, D, F, (9.4, 5.6), meio=1.4, lado=lado, alto=13)
    move_a_sobrancelha(o, ros, 'franze', D, F, (-4.2, 1.0), junta=2.4); move_a_sobrancelha(o, ros, 'aflige', D, F, (7.4, -4.8), junta=2.6, meio=-1.0, alto=13)


def risca_o_rosto(o, ros):
    """O contorno entre a face e a orelha tinha sido apagado para esconder lascas da malha antiga; com a pele esticada ele volta, inteiro."""
    me = o.data; P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data]); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; u, v, y = np.abs(P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000, P[:, 1] * 1000; k = pele_de(o) & (u > 46) & (v < np.where(P[:, 0] > ros.meio, 40, 16)) & (v > -95) & (y < -36) & (y > np.where(v < -8, -92, -106)); d = me.uv_layers['boca'].data; q = np.zeros(len(d) * 2, np.float32); d.foreach_get('uv', q); q = q.reshape(-1, 2); vi = np.array([l.vertex_index for l in me.loops]); m = k[vi] & (q[:, 0] < .1); q[m, 0] = 0; 
    # e o perfil: testa, nariz, lábios e queixo ganham a linha fina da silhueta. Ficam sem ela os olhos, o corte da boca e o que olha para baixo (narinas)
    nova = np.zeros(len(P), bool); nova[vi[np.array([l.uv[0] for l in me.uv_layers[0].data]) > .5]] = True; N = np.array([w.normal[:] for w in me.vertices]); ex = abs(ros.olhos[1][0] - ros.meio) * 1000; lin = (ros.linha(P[:, 0]) - oz) * 1000
    k = nova & (v < 60) & (N[:, 2] > -.80) & ((np.hypot((u - ex) / (ros.hw * 1350), v / (ros.hh * 1800)) > 1) | (u > 30)) & ((np.abs(v - lin) > 2.2) | (u > ros.bw * 1000 + 5)); m = k[vi] & (q[:, 0] < .1); q[m, 0] = 0
    d.foreach_set('uv', q.ravel()); print('[feicao] contorno de volta', int(k.sum()), 'pontos')


# ------------------------------------------------------------------------------------------------ mechas novas, diante das orelhas
# Como na arte (e nas moças de Genshin): uma mecha sai de baixo do cabelo, cobre a têmpora e o alto da orelha, onde a face nova encontra a pele de antes, e acaba em ponta curva.
# caminho: (u, v, y) em mm do meio dos olhos; larg e alto: (fração, mm); lugar: canto da pintura, em pontos (coluna na metade nova, linha), largura e altura
MECHAS = (
    dict(caminho=((-59, 33, -101), (-62.5, 19, -94), (-66, 5, -81), (-69.5, -12, -69.5), (-69.5, -25, -66), (-65.5, -35, -69), (-59.5, -39.5, -73)), larg=((0, .6), (.10, 6), (.26, 12.5), (.45, 16), (.68, 12), (.86, 6.5), (1, .5)), alto=((0, .3), (.12, 1.6), (.35, 4.2), (.6, 4.2), (.85, 2.6), (1, .3)), lugar=(40, 40, 300, 700), semente=3),
    dict(caminho=((58, 34, -99), (62.5, 19, -92), (66.6, 5, -86.5), (67.3, -10, -78), (67, -24, -68.5), (64, -36, -67), (58.5, -43.5, -70)), giro=((0, 55), (.40, 48), (.70, 18), (1, 18)), larg=((0, 16), (.2, 18), (.45, 17), (.68, 13), (.86, 7), (1, .5)), alto=((0, 3.), (.3, 4.6), (.6, 4.2), (.85, 2.6), (1, .3)), lugar=(1708, 40, 300, 700), semente=8),
)


def curva3(p, n):
    from mor_face_pinta import curva
    q = curva(p, 400); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]; s /= s[-1]; t = np.linspace(0, 1, n); return np.stack([np.interp(t, s, q[:, i]) for i in range(3)], 1), t


def forma_da_mecha(m, arv, ros, n=34, volta=12):
    """Anéis da mecha: frente em arco, costas quase planas, pousada na pele com 1 mm de folga."""
    from mathutils import Vector
    C, t = curva3(m['caminho'], n); T = np.gradient(C, axis=0); T /= np.linalg.norm(T, axis=1)[:, None]; N = np.stack([C[:, 0], np.zeros(n), C[:, 2] + b.liga(m.get('giro', ((0, 18), (1, 18))), t)], 1); N /= np.linalg.norm(N, axis=1)[:, None]; N -= (N * T).sum(1)[:, None] * T; N /= np.linalg.norm(N, axis=1)[:, None]; W = np.cross(T, N); L, A = b.liga(m['larg'], t) / 2, b.liga(m['alto'], t)
    mundo = lambda c: Vector((c[0] / 1000 + ros.meio, c[2] / 1000, c[1] / 1000 + ros.origem[1])); eixo = lambda d: Vector((d[0], d[2], d[1])); falta = np.zeros(n)
    for i in range(n):
        for x in (-.85, -.45, 0, .45, .85):
            h = arv.ray_cast(mundo(C[i] + W[i] * x * L[i] + N[i] * 14), -eixo(N[i]), .030)
            if h[0] is not None: falta[i] = max(falta[i], 14 - h[3] * 1000 + 1.0 + .25 * A[i])
    falta = np.array([falta[max(0, i - 2):i + 3].max() for i in range(n)]); falta = np.convolve(np.pad(falta, 3, 'edge'), np.ones(7) / 7, 'valid'); C = C + N * falta[:, None]; print('[feicao] mecha pousa', falta.round(1)[::4]); R = []; X = []
    for i in range(n):
        f = np.concatenate([np.linspace(-1, 1, volta - 3), np.linspace(.5, -.5, 3)]); alto = np.concatenate([(1 - np.linspace(-1, 1, volta - 3) ** 2) ** .62, np.full(3, -.25)]); R.append(C[i] + W[i] * (f * L[i])[:, None] + N[i] * (alto * A[i])[:, None]); X.append(f)
    return np.array(R), np.array(X), t


def pinta_mecha(m, h, w):
    """A mecha pintada em pé: fios que acompanham o comprido e se juntam na ponta, sulcos escuros, beira na sombra e uma faixa de brilho."""
    r = np.random.RandomState(m['semente']); y, x = np.mgrid[0:h, 0:w]; s = 1 - y / (h - 1); x = x / (w - 1) * 2 - 1; C = np.ones((h, w)); onda = .06 * np.sin(s * 5 + r.rand() * 6); q = x + onda
    for a, gr, f in ((-.52, .050, .30), (.10, .042, .26), (.55, .055, .32), (-.18, .022, .16), (.34, .022, .15), (-.78, .03, .16), (.80, .03, .14)): d = q - a - .10 * np.sin(s * (2 + 2 * r.rand()) + r.rand() * 6); C *= 1 - f * np.exp(-(d / gr) ** 2) * suave(-.05, .25, s + .3 * r.rand()) * suave(1.06, .80, s)
    fino = sum(np.sin((q + .05 * np.sin(s * k * .7 + j)) * k * 6.3 + r.rand() * 6) for j, k in enumerate((3.1, 5.3, 8.7))) / 3; C *= 1 + .045 * fino; C *= 1 - .20 * suave(.62, 1., np.abs(x)) - .10 * suave(.8, 1, s); C *= 1 - .52 * suave(.89, .97, np.abs(x)) * suave(1., .9, s); b_ = suave(.13, 0, np.abs(s - .36 - .05 * fino - .05 * x * x)) * suave(.85, .4, np.abs(x)); T = C[..., None] * np.array((.665, .290, .165)); return np.clip(T * (1 - .30 * b_[..., None]) + np.array((.86, .47, .29)) * .30 * b_[..., None], 0, 1)


def poe_mechas(o, ros, perto=True):
    """Acrescenta as mechas à malha pronta: presas à cabeça, na camada do cabelo, com as formas paradas."""
    import bmesh
    from mathutils.bvhtree import BVHTree
    me = o.data; Kb = me.shape_keys.key_blocks if me.shape_keys else None; P = np.array([v.co[:] for v in (Kb['base'].data if Kb else me.vertices)]); F = np.array([p.vertices[:] for p in me.polygons]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2); nova = uv[:, :, 0].mean(1) > .5; pele = pele_de(o); C = P[F].mean(1); k = nova | (pele[F].all(1) & (C[:, 2] < ros.origem[1] + .004)) if perto else nova; arv = BVHTree.FromPolygons(P.tolist(), F[k].tolist())
    if perto: me.calc_normals_split(); N0 = np.array([l.normal[:] for l in me.loops])
    bm = bmesh.new(); bm.from_mesh(me); dl = bm.verts.layers.deform.verify(); gh = o.vertex_groups['Head'].index; sh = list(bm.verts.layers.shape.values()); U = bm.loops.layers.uv; zp = bm.faces.layers.int.get('zxp'); novos = []; LADO = 2048
    for m in MECHAS:
        R, X, t = forma_da_mecha(m, arv, ros); n, q = X.shape; c0, l0, w, h = m['lugar']; V = []
        for i in range(n):
            L = []
            for p in R[i]:
                x = bm.verts.new((p[0] / 1000 + ros.meio, p[2] / 1000, p[1] / 1000 + ros.origem[1])); x[dl][gh] = 1.
                for s in sh: x[s] = x.co
                L.append(x)
            V.append(L)
        G = R; meio = R.mean(1); Nv = np.zeros_like(R)
        for i in range(n):
            a = G[min(i + 1, n - 1)] - G[max(i - 1, 0)]; e = np.roll(G[i], -1, 0) - np.roll(G[i], 1, 0); z = np.cross(a, e); z *= np.sign((z * (G[i] - meio[i])).sum(1))[:, None]; Nv[i] = z / (np.linalg.norm(z, axis=1)[:, None] + 1e-9)
        Nv[-1] = Nv[-2]; lado = 1
        def face(ix):
            f = bm.faces.new([V[i][j % q] for i, j in ix]); f.smooth = True
            if zp: f[zp] = 5
            for l, (i, j) in zip(f.loops, ix): l[U['UVMap']].uv = ((LADO + c0 + w * (.5 + .47 * X[i, j % q])) / (2 * LADO), (l0 + h * (1 - (.02 + .96 * t[i]))) / LADO); l[U['rosto']].uv = (0, 50); l[U['boca']].uv = (0, 0)
            novos.extend([(Nv[i, j % q][0], Nv[i, j % q][2], Nv[i, j % q][1]) for i, j in ix])
        a, c, d = R[8, 3], R[8, 4], R[9, 3]; fora = np.cross(c - a, d - a) @ (R[8, 4] - meio[8]) ; ordem = 1 if fora < 0 else -1        # (u, v, y) é espelhado em relação ao mundo: o sinal se inverte
        for i in range(n - 1):
            for j in range(q):
                for ix in (((i, j), (i, j + 1), (i + 1, j + 1)), ((i, j), (i + 1, j + 1), (i + 1, j))): face(ix[::ordem])
    bm.to_mesh(me); bm.free(); me.update()
    if perto: me.normals_split_custom_set([tuple(x) for x in np.concatenate([N0, np.array(novos)])])
    print('[feicao] mechas novas em', o.name, len(novos) // 3, 'triângulos')


def pinta_mechas(nome):
    import bpy
    im = bpy.data.images[nome + '_cor']; W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4)
    for m in MECHAS: c, l, w, h = m['lugar']; px[l:l + h, W // 2 + c:W // 2 + c + w, :3] = pinta_mecha(m, h, w)[::-1]; px[l:l + h, W // 2 + c:W // 2 + c + w, 3] = 1
    im.pixels = px.ravel(); im.save()


def formas(o, ros, cab):
    humores(o, ros); lascas(o, ros); restos_do_olho(o, ros); tempora(o, ros); plano_dos_olhos(o, ros); ros.tom = repinta_os_olhos(ros)
    livre = longe_da_orelha(o); onde = lambda u, v, y: livre(u, v, y) * suave(-128, -110, v) * np.where(np.abs(u) < 60, suave(-22, -34, v), suave(-2, -20, v)) * suave(70, 64, np.where(v > -34, np.abs(u), 0)) * np.maximum(suave(27, 39, np.abs(u)), suave(-77, -88, v))
    beira = lambda u, v, y: suave(9, 3, np.abs(np.hypot(u, v - MEIO) - raio_da_arte(np.degrees(np.arctan2(np.abs(u), MEIO - v))))) * suave(-50, -60, v) * suave(-30, -50, y)
    estica(o, ros, onde, lambda u, v, y: 0.006 + .02 * beira(u, v, y), 'maxilar'); sobe_o_maxilar(o, ros, ros.linha_max); contorna(o, ros, diz='depois'); estica(o, ros, onde, lambda u, v, y: np.full(len(u), .10), 'fim'); pele = pele_de(o) * 1.; b.alisa(o, ros, lambda u, v, y: pele * suave(29, 36, np.abs(u)) * suave(62, 56, np.abs(u)) * suave(-14, -26, v) * suave(-88, -78, v) * suave(-40, -52, y), 50, .5, .7); b.alisa(o, ros, lambda u, v, y: pele * suave(46, 34, np.abs(u)) * suave(-76, -84, v) * suave(-116, -106, v) * suave(-36, -52, y), 24, .5, .8); contorna(o, ros, .5, diz='por fim'); sombra_do_queixo(o, ros); risca_o_rosto(o, ros)
