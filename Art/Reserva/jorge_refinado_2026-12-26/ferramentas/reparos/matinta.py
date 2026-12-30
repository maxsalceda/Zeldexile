"""Acertos só da Matinta, chamados por mor_corpo.py.

  mecha branca  descia até o ombro, dobrava em L e corria deitada até o cabelo de trás, colada na capa: a cabeça puxava uma ponta e o ombro
                a outra, e o meio virava um bloco. Corta na altura do pescoço, recua para trás do queixo e termina em cacho fino.
  manga         o "buraco" preto era uma face só, cópia do avesso de um cacho (mor_traje.avesso tomou o cabelo escuro por capa), que ficava
                com os pesos do cotovelo enquanto o cacho balançava longe dela.
  vareta        a ponta de um cacho das costas tinha cor clara demais para mor_esqueleto.cabelo: presa ao ombro, esticava até virar haste.
  pernas        a calça roxa subia até o meio da coxa por dentro da saia, e a cada passo a furava: sai de dentro do cano da bota para cima.
  meia          no lugar dela, uma meia escura e fina que nasce dentro do cano, segue canela, joelho e coxa e some, fechada, no fundo da saia: com a barra
                erguida pelo joelho via-se antes um toco preto em ponta.
  saia          tinha faces de 6 a 17 cm, que dobravam em quina nas juntas dos gomos: repartida em curva, com o pano indo do quadril ao terceiro gomo numa passagem só.
  forro da saia o avesso escurece para dentro, como sombra; a barra e as faixas claras não.
  mecha preta   o traço dela se soltava sobre a testa e riscava a pele perto da sobrancelha: ali o cabelo fica sem contorno.
  forro         mor_traje.forro estende um pano liso por dentro da capa, mas ela tem costas, avesso e barra próprios, inteiros: o forro sobrava,
                passava pela frente dos braços e os cortava num triângulo. Sai inteiro.
  avessos       cada cópia do avesso leva os pesos exatos da face de que é cópia: com pesos próprios, furava a capa em lascas de folha.
  cacho preto   o da frente, à direita dela, atravessava a capa e flutuava a 3 cm do peito: pousa por fora do pano e desce com o peito; só de
                metade do pescoço para cima acompanha a cabeça.
  retalho       dobra solta da capa junto ao broche: um pano liso a cobre, sem contorno.
  mandíbula     a covinha entre o maxilar e o pescoço era rasa demais e o traço saía em pontinhos: mais funda, a linha fica inteira.
  cano          acima da barra da saia o cano da bota baixa, afina e fecha escuro em volta da meia: com a canela para trás, a boca larga dele furava o pano.
  botas         o lado de dentro da bota direita tinha peso do quadril: a cada passo a panturrilha esticava como uma teia. Cada bota só obedece à
                própria perna, e a panturrilha direita, esculpida 13 cm atrás do osso, se inclina para ele.
  olho perdido  a face que liga o rosto à pele de antes leva a posição no rosto de -0,08 a +1,4 dm: no caminho passa pela altura do olho, e o
                shader riscava ali um fio de cílio e íris, os pontinhos da mandíbula. Essas faces ficam inteiras fora do rosto.
  ombro         a capa tinha faces de 3 a 6 cm e a borda da sombra seguia cada uma: repartidas em curva, com normais alisadas, como as da saia."""
import bmesh, bpy, mathutils.kdtree, mor_esqueleto, mor_traje
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ZC = 1.512                              # altura em que a mecha branca é cortada
RET = (1396, 644, 72, 136)              # canto livre da pintura para a ponta nova da mecha: coluna, linha (de cima), largura, altura
BARRA = .345
FOLGA = .009                            # do cacho preto ao pano, em metros
G = {}                                  # o que malha() guarda para pinta() e pesos()


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


# ------------------------------------------------------------------------------------------------ apoio
def cor_faces(faces, ul, px):
    H, W = px.shape[:2]; L = []
    for f in faces:
        q = [l[ul].uv for l in f.loops]; q = q + [sum(q, Vector((0, 0))) / len(q)]; L.append(np.median([px[min(int(p.y * H), H - 1), min(int(p.x * W), W - 1), :3] for p in q], axis=0))
    return np.array(L).reshape(-1, 3)


def lacos(arestas):
    """Encadeia arestas de borda em voltas de vértices; diz também se a volta fecha."""
    viz = {}
    for e in arestas:
        a, b = e.verts; viz.setdefault(a, []).append(b); viz.setdefault(b, []).append(a)
    R, visto = [], set()
    for v in list(viz):
        if v in visto: continue
        volta = [v]; visto.add(v); at = v
        while True:
            n = [x for x in viz[at] if x not in visto]
            if not n: break
            at = n[0]; visto.add(at); volta.append(at)
        R.append((volta, all(len(viz[x]) == 2 for x in volta)))
    return R


def ilhas(bm):
    visto, R = set(), []
    for v in bm.verts:
        if v in visto: continue
        p, k = [v], []; visto.add(v)
        while p:
            a = p.pop(); k.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b not in visto: visto.add(b); p.append(b)
        R.append(k)
    return R


def longe_de(A, B, r):
    """Quais pontos de A ficam a mais de r de todos os de B (grade de lado r)."""
    g = {}
    for q in np.unique(np.round(B / (r / 4)), axis=0) * (r / 4): g.setdefault(tuple(np.floor(q / r).astype(int)), []).append(q)
    g = {k: np.array(v) for k, v in g.items()}; R = np.ones(len(A), bool); viz = [(i, j, k) for i in (-1, 0, 1) for j in (-1, 0, 1) for k in (-1, 0, 1)]
    cel = np.floor(A / r).astype(int); u, inv = np.unique(cel, axis=0, return_inverse=True); inv = inv.ravel()
    for i, c in enumerate(u):
        q = [g[t] for d in viz if (t := tuple(c + d)) in g]
        if q: k = np.where(inv == i)[0]; q = np.concatenate(q); R[k] = np.linalg.norm(A[k][:, None] - q[None], axis=2).min(1) > r
    return R


def alinha(faces):
    """Vira as faces novas para o mesmo lado das vizinhas que já existiam."""
    novas = set(faces); falta = list(faces)
    for _ in range(60):
        resto = []
        for f in falta:
            for l in f.loops:
                o = [x for x in l.edge.link_loops if x.face is not f and x.face not in novas]
                if o:
                    if o[0].vert is l.vert: f.normal_flip()
                    novas.discard(f); break
            else: resto.append(f)
        if not resto or len(resto) == len(falta): break
        falta = resto


# ------------------------------------------------------------------------------------------------ malha
def tira_forro(bm, ul):
    q = set(map(tuple, np.round(mor_traje.FORRO[-1], 5).tolist())); k = [v for v in bm.verts if tuple(round(x, 5) for x in v.co) in q]; base = k[0].link_loops[0][ul].uv.copy(); bmesh.ops.delete(bm, geom=k, context='VERTS')
    # mor_traje.avesso também copiou o avesso dele: toda pintada com o mesmo ponto, como ele
    f = [f for f in bm.faces if all((l[ul].uv - base).length < 1e-6 for l in f.loops)]; bmesh.ops.delete(bm, geom=f, context='FACES'); print('[rep] avesso do forro fora', len(f))
    mor_esqueleto.Corpo.forro = lambda c: None        # sem forro, não há pesos a copiar para ele
    print('[rep] forro da capa fora', len(k), 'de', len(q))


def ligados(ini, viz, serve):
    """Tudo o que se alcança de ini pelas arestas sem sair de serve."""
    v, p = {ini}, [ini]
    while p:
        for b in viz(p.pop()):
            if b not in v and serve(b): v.add(b); p.append(b)
    return v


PONTA, TOPO = (-.090, -.205, 1.290), 1.600        # o cacho preto da frente: a ponta, e a altura em que ele se junta ao resto do cabelo


def cacho(bm, ul, px):
    """O cacho preto pousa por fora do pano: cada altura dele anda inteira até a folga certa da capa e do vestido."""
    ini = min(bm.verts, key=lambda v: (v.co - Vector(PONTA)).length_squared); k = list(ligados(ini, lambda v: [e.other_vert(v) for e in v.link_edges], lambda v: v.co.z < TOPO)); P = np.array([v.co[:] for v in k])
    assert 250 < len(k) < 450 and P[:, 0].max() < -.05, 'o cacho preto não foi achado'
    fs = [f for f in bm.faces if f.calc_center_median().z > 1.15 and f.calc_center_median().z < 1.50 and f.calc_center_median().y < .03]; c = cor_faces(fs, ul, px); pano = ((c[:, 2] > c[:, 0] * 1.25) & (c[:, 1] > c[:, 0] * 1.1)) | (c[:, 0] > c[:, 1] * 1.45) & (c[:, 2] > c[:, 1])
    fs = [f for f, q in zip(fs, pano) if q]; ix = {}; tri = [[ix.setdefault(v, len(ix)) for v in f.verts] for f in fs]; arv = BVHTree.FromPolygons([v.co[:] for v in ix], tri)
    P[:, 2] -= .028 * suave(1.350, 1.283, P[:, 2])        # a ponta, que apontava para a frente, cai no peito com o mesmo comprimento
    # para fora = para longe do meio do peito; mais de frente embaixo, onde o cacho cruza o vestido
    fora = lambda z: (lambda t: np.array((-(.62 - .32 * t), -(.78 + .17 * t), 0)) / np.hypot(.62 - .32 * t, .78 + .17 * t))(float(suave(1.40, 1.32, z)))
    zs = np.arange(P[:, 2].min(), TOPO, .006); U = np.array([fora(z) for z in P[:, 2]]); soma = np.zeros(len(zs)); Q = P.copy()
    for volta in range(4):
        falta = np.full(len(zs), np.nan)
        for i, z in enumerate(zs):
            L = [.15 - h[3] for p, u in zip(Q[np.abs(P[:, 2] - z) < .007], U[np.abs(P[:, 2] - z) < .007]) if (h := arv.ray_cast(Vector(p + u * .15), Vector(-u), .30))[0] is not None]
            if len(L) > 2: falta[i] = FOLGA + max(L)
        ok = np.isfinite(falta) & (zs < 1.47); q = np.where(ok)[0]; d = np.interp(zs, zs[q], falta[q]) * (zs < 1.47); m = d if volta else np.array([d[max(0, i - 1):i + 2].max() for i in range(len(d))])
        soma += np.convolve(np.pad(m, 3, 'edge'), np.ones(7) / 7, 'valid') * suave(1.53, 1.45, zs); soma = np.maximum(soma, -.032 * suave(1.38, 1.31, zs) - .026 * suave(1.295, 1.250, zs)); Q = P + U * np.interp(P[:, 2], zs, soma)[:, None]
    for v, p in zip(k, Q): v.co = Vector(p)
    m = soma
    G['ponta'] = np.array(ini.co[:]); print('[rep] cacho preto', len(k), 'vértices; anda mm', dict(zip((zs[::4]).round(2).tolist(), (m[::4] * 1000).round(1).tolist())))


ABA = [(-.0715, -.1213, 1.4082), (-.0991, -.1213, 1.3973), (-.0971, -.1223, 1.3895), (-.0863, -.1325, 1.3816), (-.0535, -.1330, 1.3964), (-.0478, -.1223, 1.4102)]; ABA_UV = (-.1001, -.1134, 1.4052)


def aba(bm, ul):
    """Um pano liso por cima da dobra solta junto ao broche, com a pintura que já corre ao lado dela."""
    perto = lambda p: min(bm.verts, key=lambda v: (v.co - Vector(p)).length_squared); vs = [perto(p) for p in ABA]; e = perto(ABA_UV)
    if max((v.co - Vector(p)).length for v, p in zip(vs + [e], ABA + [ABA_UV])) > 1e-3: print('[rep] aba: dobra não achada'); return
    f = next(f for f in e.link_faces if vs[0] in f.verts and vs[1] in f.verts); uv = {l.vert: l[ul].uv.copy() for l in f.loops}; A = np.array([(v.co.x, v.co.z, 1) for v in uv]); M = np.linalg.solve(A, np.array([u[:] for u in uv.values()])); n = Vector((-.30, -.92, .25)).normalized()
    dl = bm.verts.layers.deform.active; novos = []
    for v in vs:
        x = bm.verts.new(v.co + n * .0007); novos.append(x)
        for g, w in v[dl].items(): x[dl][g] = w
    G['gemeos'] = [(x.co[:], v.co[:]) for x, v in zip(novos, vs)]
    for t in ((0, 1, 2), (0, 2, 3), (0, 3, 4), (0, 4, 5)):
        g = bm.faces.new([novos[i] for i in t]); g.smooth = True; g.normal_update()
        if g.normal.dot(n) < 0: g.normal_flip()
        for l in g.loops: l[ul].uv = np.array((l.vert.co.x, l.vert.co.z, 1)) @ M
    G['aba'] = np.array([v.co[:] for v in novos]); print('[rep] aba coberta')


def mecha(bm, ul, dl, px, head):
    def cinza(cx):
        fs = [f for f in bm.faces if cx(f.calc_center_median())]; c = cor_faces(fs, ul, px); return [f for f, k in zip(fs, c) if k.max() - k.min() < .07]
    fs = cinza(lambda c: .03 < c.x < .11 and c.y < -.015 and 1.45 < c.z < 1.57); g = set(fs) | {e for f in fs for e in f.edges} | {v for f in fs for v in f.verts}
    bmesh.ops.bisect_plane(bm, geom=list(g), plane_co=(0, 0, ZC), plane_no=(0, 0, 1), dist=1e-5); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    fora = cinza(lambda c: .03 < c.x < .14 and c.y < -.003 and 1.45 < c.z < ZC); ar = {e for f in fora for e in f.edges}; antes = {e for e in ar if e.is_boundary}; bmesh.ops.delete(bm, geom=fora, context='FACES')
    L = lacos([e for e in ar if e.is_valid and e.is_boundary and e not in antes]); anel = max((k for k, ok in L if ok and all(abs(v.co.z - ZC) < 1e-4 for v in k)), key=len); aneis = set(anel)

    # onde o pé da mecha encostava: a capa fecha com o próprio pano, e o toco que sobrou no cabelo de trás se recolhe
    n = 0
    for k, ok in L:
        if k is anel or not ok or len(k) < 3: continue
        if len(k) > 8:                  # o toco do cabelo de trás se recolhe para dentro da massa dele
            for v in k:
                c = cor_faces([f for f in v.link_faces], ul, px)
                if len(c) and (c.max(1) - c.min(1)).max() < .07: v.co = v.co.lerp(Vector((.128, .016, 1.466)), .75)
        # o corte deixava um degrau de 8 mm na capa, junto do toco: vira cunha preta no contorno; as duas bordas se juntam
        print('[rep] volta', len(k), np.mean([v.co[:] for v in k], 0).round(3))
        velho = [v.co.copy() for v in k if v.co.x > .098]; bmesh.ops.remove_doubles(bm, verts=[v for v in k if v.co.x > .098], dist=.009); k = [v for v in k if v.is_valid]
        # a cópia do avesso (mor_traje.avesso, feita antes) acompanha: sem isso a face velha fica atravessada na capa
        if len(k) < len(velho) + 3:
            av = []
            for v in bm.verts:
                if v in k: continue
                d = min(((v.co - p).length for p in velho), default=1)
                if d < .0022:
                    q = min(k, key=lambda x: (x.co - v.co).length_squared)
                    if .002 < (q.co - v.co).length < .012: v.co = q.co - Vector((0, 0, .0012)); av.append(v)
                    elif (q.co - v.co).length <= .002: av.append(v)
            bmesh.ops.remove_doubles(bm, verts=[v for v in av if v.is_valid], dist=.0025); print('[rep] avesso junto', len(av))
        ed = [e for v in k for e in v.link_edges if e.is_boundary and e.other_vert(v) in k]
        if len(set(ed)) < 3: continue
        novas = [f for f in bmesh.ops.holes_fill(bm, edges=list(set(ed)), sides=0)['faces']]; novas = bmesh.ops.triangulate(bm, faces=novas)['faces']; alinha(novas); nv = set(novas)
        for f in novas:
            viz = [x for e in f.edges for x in e.link_faces if x not in nv] or [x for v in f.verts for x in v.link_faces if x not in nv]; c = cor_faces(viz, ul, px); q = viz[int(np.argmax(c[:, 2] - c[:, 0]))]; m = sum((l[ul].uv for l in q.loops), Vector((0, 0))) / len(q.loops); f.smooth = True; n += 1
            for l in f.loops: l[ul].uv = m
    # a mecha inteira, do queixo para baixo, recua e estreita: de perfil o queixo fica livre
    fs = cinza(lambda c: .03 < c.x < .115 and c.y < -.012 and ZC - .002 < c.z < 1.615); vs = {v for f in fs for v in f.verts}; c0 = np.mean([v.co[:] for v in anel], 0)
    for v in vs:
        z = v.co.z; w = float(suave(1.600, 1.522, z)) * (1. if v in aneis else float(suave(-.008, -.026, v.co.y))); s = 1 - .40 * w * float(suave(1.590, ZC, z)) ** .7
        v.co.x = c0[0] + (v.co.x - c0[0]) * s + .009 * w; v.co.y = c0[1] + (v.co.y - c0[1]) * s + .020 * w
    # a volta do corte, sempre no mesmo sentido, com a cor da pintura em cada ponto: a ponta nova continua os mesmos fios
    H, W = px.shape[:2]; Q = np.array([v.co[:] for v in anel]); c0 = Q.mean(0); d = Q - c0
    if np.sum(d[:, 0] * np.roll(d[:, 1], -1) - d[:, 1] * np.roll(d[:, 0], -1)) < 0: anel = anel[::-1]; Q = Q[::-1]
    ini = int(np.argmin(Q[:, 0])); anel = anel[ini:] + anel[:ini]; Q = np.roll(Q, -ini, 0); N = len(anel); seg = np.linalg.norm(np.roll(Q, -1, 0) - Q, axis=1); u = np.append(0, np.cumsum(seg)); u /= u[-1]; perfil = []
    for i in range(N):
        a, b = anel[i], anel[(i + 1) % N]; f = bm.edges.get((a, b)).link_faces[0]; ua, ub = (next(l[ul].uv for l in f.loops if l.vert is x) for x in (a, b))
        for t in (.2, .5, .8): p = ua.lerp(ub, t); perfil.append((u[i] + (u[i + 1] - u[i]) * t, *px[min(int(p.y * H), H - 1), min(int(p.x * W), W - 1), :3]))
    G['perfil'] = np.array(perfil)
    # o cacho: desce, encosta no lado do pescoço e vira a ponta para fora
    p = np.array([c0, c0 + (-.011, -.001, -.026), c0 + (-.004, -.017, -.053), c0 + (.023, .003, -.036)]); M = 13; B = lambda t: ((1 - t) ** 3) * p[0] + 3 * t * (1 - t) ** 2 * p[1] + 3 * t * t * (1 - t) * p[2] + t ** 3 * p[3]; rel = Q - c0; x0, y0, lw, lh = RET; m = 7
    uvp = lambda k, t: ((x0 + m + (lw - 2 * m) * t) / W, 1 - (y0 + m + (lh - 2 * m) * k) / H); ant = anel; R = None; dir0 = np.array((0, 0, -1.)); base = np.eye(3); novos = set()
    for j in range(1, M + 1):
        t = j / M; c = B(t); tg = B(min(t + .01, 1)) - B(t - .01); tg /= np.linalg.norm(tg); ei = np.cross(dir0, tg); sn = np.linalg.norm(ei); cs = float(dir0 @ tg)
        if sn > 1e-6: ei /= sn; K = np.array(((0, -ei[2], ei[1]), (ei[2], 0, -ei[0]), (-ei[1], ei[0], 0))); base = (np.eye(3) + sn * K + (1 - cs) * K @ K) @ base; dir0 = tg
        s = (1 - t) ** .75 * (1 + .10 * np.sin(t * np.pi)); at = [bm.verts.new(c + base @ (r * s)) for r in rel] if j < M else [bm.verts.new(c)]; novos |= set(at)
        for v in at: v[dl][head] = 1.
        for i in range(N):
            k = (i + 1) % N; A, B_ = (ant[i], u[i]), (ant[k], u[i + 1])
            fs = [((A, t - 1 / M), ((at[0], (u[i] + u[i + 1]) / 2), t), (B_, t - 1 / M))] if j == M else [((A, t - 1 / M), ((at[i], u[i]), t), (B_, t - 1 / M)), ((B_, t - 1 / M), ((at[i], u[i]), t), ((at[k], u[i + 1]), t))]
            for q in fs:
                f = bm.faces.new([v for (v, _), _ in q]); f.smooth = True
                for l, ((_, a), b) in zip(f.loops, q): l[ul].uv = uvp(a, b)
        ant = at
    f = next(iter(anel[0].link_faces)); bm.normal_update(); nf = [f for v in novos for f in v.link_faces]; alinha(list(dict.fromkeys(nf)))
    # face que faltava na raiz da mecha: por ela aparecia a testa, um risco cor de pele
    P3 = [(.0222, -.1243, 1.6892), (.0173, -.1154, 1.6833), (.0143, -.1065, 1.6833)]; vs = [min(bm.verts, key=lambda v: (v.co - Vector(p)).length_squared) for p in P3]
    if len(set(vs)) == 3 and max((v.co - Vector(p)).length for v, p in zip(vs, P3)) < 5e-4:
        f = bm.faces.new(vs); f.smooth = True; alinha([f])
        for l, q in zip(f.loops, [dict(zip(vs, ((910, 1639), (915, 1631), (917, 1624))))[l.vert] for l in f.loops]): l[ul].uv = (q[0] / 2048, q[1] / 2048)
    G['mecha'] = c0; print('[rep] mecha: pé fora', len(fora), 'faces, tapadas', n, 'volta', N, 'centro', c0.round(3), 'ponta', B(1.).round(3))


def soltas(bm, ul, px):
    """Sai a face solta que é avesso de cabelo, e sai a folha solta do quadril, resto do ramo pintado na saia."""
    n = 0
    for k in ilhas(bm):
        fs = list({f for v in k for f in v.link_faces}); m = np.mean([v.co[:] for v in k], 0)
        if not fs: continue
        c = cor_faces(fs, ul, px).mean(0)
        if len(k) <= 6 and c.max() - c.min() < .05 and c.sum() / 3 < .16 and 1.0 < m[2] < 1.45 or len(k) < 14 and c[1] > c[0] > c[2] * 1.3 and .10 < m[0] < .15 and .95 < m[2] < 1.08: n += len(fs); print('[rep] solta fora', len(k), m.round(3), c.round(2)); bmesh.ops.delete(bm, geom=k, context='VERTS')


DOBRA = (.345, .30, .20)        # a dobra do cano: de que altura para cima ela baixa, quanto sobra da altura e quanto o raio fecha


def pernas(bm, ul, px, ro):
    for k in ilhas(bm):
        z = [v.co.z for v in k]
        if not (min(z) < .05 and .60 < max(z) < .72 and len(k) > 200): continue
        P = np.array([v.co[:] for v in k]); zs = np.arange(.18, .60, .03); cs = np.array([(P[np.abs(P[:, 2] - q) < .022, :2].min(0) + P[np.abs(P[:, 2] - q) < .022, :2].max(0)) / 2 for q in zs]); fx, fy = (np.polyfit(zs, cs[:, i], 2) for i in (0, 1)); eixo = lambda q: np.array((np.polyval(fx, q), np.polyval(fy, q)))
        roxa = {}
        for f in {f for v in k for f in v.link_faces}:
            c = cor_faces([f], ul, px)[0]; r = c[2] > c[1] * 2.0
            for v in f.verts: roxa[v] = roxa.get(v, True) and r
        # o cano fica 16% mais fino junto da barra; os laços soltos acompanham
        lado = np.sign(P[:, 0].mean()); perto = set(k)
        for j in ilhas(bm):
            if len(j) < 80 and max(v.co.z for v in j) < .36 and np.linalg.norm(np.mean([v.co[:2] for v in j], 0) - eixo(np.mean([v.co.z for v in j]))) < .075: perto |= set(j)
        for v in perto:
            a = eixo(v.co.z); d = np.array(v.co[:2]) - a; s = 1 - .16 * float(suave(.27, .37, v.co.z))
            if (roxa.get(v) or v.co.z > .445) and v.co.z > .43: s = .84 * float(np.sqrt(max(0., 1 - ((min(v.co.z, .4799) - .43) / .05) ** 2)))
            v.co.x, v.co.y = a + d * s
        fora = [v for v in k if v.co.z > .482]; bmesh.ops.delete(bm, geom=[f for f in {f for v in fora for f in v.link_faces} if all(v in set(fora) for v in f.verts)], context='FACES'); fora = [v for v in fora if v.is_valid]
        bmesh.ops.delete(bm, geom=[v for v in fora if not v.link_faces], context='VERTS'); vivos = [v for v in k if v.is_valid]
        for v in vivos:
            if v.co.z > .48: v.co.z = .48; v.co.x, v.co.y = eixo(.48) + (np.array(v.co[:2]) - eixo(.48)) * .3
        topo = [v for v in vivos if v.co.z > .4795]; bmesh.ops.pointmerge(bm, verts=topo, merge_co=(*eixo(.48), .48))
        for v in k:                     # a cúpula fica rasa: por baixo da barra só se vê o cano da bota escuro
            if v.is_valid and v.co.z > .43: v.co.z = .43 + (v.co.z - .43) * .25
        # a dobra do cano desce até logo acima do debrum e fecha por dentro: dali sai a meia, e a boca larga não chega ao pano
        a, b = (np.array(ro.data.bones[('Left' if lado > 0 else 'Right') + q].head_local) for q in ('Leg', 'Foot')); osso = lambda z: a[:2] + (b[:2] - a[:2]) * (z - a[2]) / (b[2] - a[2])
        # a panturrilha direita foi esculpida 13 cm atrás do osso: de cima do tornozelo para cima ela se inclina para ele, laços também
        ida = lambda z: (osso(z) - eixo(z)) / np.linalg.norm(osso(z) - eixo(z)) * (.026 if lado < 0 else .0) * float(np.clip((z - .19) / .144, 0, 1)) ** 1.4
        for v in {v for v in set(k) | perto if v.is_valid}:
            z = v.co.z; q = ida(min(z, DOBRA[0])); z1 = z if z < DOBRA[0] else DOBRA[0] + (z - DOBRA[0]) * DOBRA[1]; e = eixo(z); e1 = eixo(z1) + q; f = 1 - DOBRA[2] * float(suave(DOBRA[0], .43, z)); v.co.x, v.co.y = e1 + (np.array(v.co[:2]) - e) * f; v.co.z = z1
        G.setdefault('tampa', []).append((*(eixo(.37) + ida(DOBRA[0])), .37)); print('[rep] perna', len(P), '->', sum(v.is_valid for v in k), 'boca do cano', np.round(G['tampa'][-1], 3))
        meia(bm, ul, 'Left' if lado > 0 else 'Right', ro, lambda z: eixo(z) + ida(min(z, DOBRA[0])))


# da boca do cano à coxa: altura, quanto o meio da perna fica do lado do osso (0 = onde a bota foi esculpida), o raio, e quanto recua (a coxa afina:
# o pano passa esticado por cima dela)
MEIA = ((.325, 0., .034, 0.), (.350, 0., .0385, 0.), (.385, .10, .0405, 0.), (.430, .30, .0415, 0.), (.480, .52, .0410, 0.), (.530, .66, .0400, 0.), (.580, .72, .0395, .001), (.630, .72, .0380, .004), (.680, .66, .0345, .008), (.730, .60, .0290, .012), (.770, .56, .0240, .015))
MEIA_N, MEIA_PASSO = 14, .020


def meia(bm, ul, ing, ro, bota):
    """A perna que a saia esconde: nasce dentro do cano, passa pelo joelho e some no alto da saia, fechada nas duas pontas. Com a barra erguida, vê-se perna, e não um toco."""
    B = {q: np.array(ro.data.bones[ing + q].head_local) for q in ('UpLeg', 'Leg', 'Foot')}; dl = bm.verts.layers.deform.verify(); g = {q: bpy.data.objects['matinta'].vertex_groups[ing + q].index for q in ('UpLeg', 'Leg')}
    def osso(z): a, b = (B['Leg'], B['Foot']) if z < B['Leg'][2] else (B['UpLeg'], B['Leg']); return a[:2] + (b[:2] - a[:2]) * (z - a[2]) / (b[2] - a[2])
    T = np.array(MEIA); zs = np.linspace(T[0, 0], T[-1, 0], int((T[-1, 0] - T[0, 0]) / MEIA_PASSO) + 1); fim = bota(.40); C = []
    for z in zs: t = np.interp(z, T[:, 0], T[:, 1]); o = np.mean([osso(z + d) for d in np.linspace(-.06, .06, 9)], 0); C.append((*((bota(z) if z < .40 else fim) * (1 - t) + o * t + (0, np.interp(z, T[:, 0], T[:, 3]))), z))
    C = np.array(C)
    for _ in range(3): C[1:-1] = .25 * C[:-2] + .5 * C[1:-1] + .25 * C[2:]
    R = np.interp(C[:, 2], T[:, 0], T[:, 2]); ax = np.gradient(C, axis=0); ax /= np.linalg.norm(ax, axis=1)[:, None]; comp = np.append(0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))); comp /= comp[-1]; an = np.arange(MEIA_N + 1) * 2 * np.pi / MEIA_N; aneis = []
    corte = lambda p: 'UpLeg' if (p - B['Leg']) @ (B['UpLeg'] - B['Foot']) > 0 else 'Leg'
    for c, r, e in zip(C, R, ax):
        x = np.array((1., 0, 0)) - e * e[0]; x /= np.linalg.norm(x); y = np.cross(e, x); vs = [bm.verts.new(c + r * (np.cos(t) * x + np.sin(t) * y)) for t in an[:-1]]; aneis.append(vs)
    G.setdefault('meia', []).extend(tuple(v.co) for a in aneis for v in a); G['meia'].append(tuple(C[-1] + ax[-1] * .012))
    pontas = [bm.verts.new(C[0] - ax[0] * .006), bm.verts.new(C[-1] + ax[-1] * .012)]
    for v in [v for a in aneis for v in a] + pontas: v[dl][g[corte(np.array(v.co[:]))]] = 1.
    def face(vs, uvs):
        f = bm.faces.new(vs); f.smooth = True; f.normal_update()
        for l in f.loops: l[ul].uv = uvs[vs.index(l.vert)]
        return f
    # a pintura da meia é posta em pinta(): até lá as coordenadas ficam fora do quadro, onde ninguém as confunde
    U = lambda i, j: (MARCA + i / MEIA_N, MARCA + comp[j])
    for j in range(len(C) - 1):
        for i in range(MEIA_N):
            a, b, c, d = aneis[j][i], aneis[j][(i + 1) % MEIA_N], aneis[j + 1][(i + 1) % MEIA_N], aneis[j + 1][i]; q = [U(i, j), U(i + 1, j), U(i + 1, j + 1), U(i, j + 1)]; face([a, b, c], q[:3]); face([a, c, d], [q[0], q[2], q[3]])
    for i in range(MEIA_N): face([aneis[0][(i + 1) % MEIA_N], aneis[0][i], pontas[0]], [U(i + 1, 0), U(i, 0), U(i + .5, 0)]); face([aneis[-1][i], aneis[-1][(i + 1) % MEIA_N], pontas[1]], [U(i, -1), U(i + 1, -1), U(i + .5, -1)])
    print('[rep] meia', ing, len(C), 'anéis, do cano', C[1].round(3), 'joelho', C[int(np.argmin(np.abs(C[:, 2] - B['Leg'][2])))].round(3), 'fim', C[-1].round(3))


MARCA = 3.          # coordenada de textura provisória da meia


def barra(bm):
    """A barra da saia abre 1,4 cm, por dentro e por fora, para o cano da bota passar."""
    k = max(ilhas(bm), key=lambda k: max((np.hypot(v.co.x, v.co.y) for v in k if .5 < v.co.z < .8), default=0))
    for v in k:
        w = .014 * float(suave(.66, BARRA, v.co.z)); d = Vector((v.co.x, v.co.y - .01, 0))
        if w > 0 and d.length > .05: v.co += d.normalized() * w


def malha(o, ro, px):
    me = o.data; bm = bmesh.new(); bm.from_mesh(me); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify()
    # quem não leva contorno (avesso e forro da capa e da saia) é reconhecido pela posição em mor_traje.sem_traco: a marca acompanha quem sai do lugar
    bm.verts.ensure_lookup_table(); sem = [v for v, k in zip(bm.verts, mor_traje.sem_traco(np.array([v.co[:] for v in bm.verts]))) if k]; antes = {v: v.co.copy() for v in sem}
    tira_forro(bm, ul); sem = [v for v in sem if v.is_valid]; soltas(bm, ul, px); cacho(bm, ul, px); aba(bm, ul); mecha(bm, ul, dl, px, o.vertex_groups['Head'].index); pernas(bm, ul, px, ro); barra(bm)
    muda = [v.co[:] for v in sem if v.is_valid and (v.co - antes[v]).length > 1e-6]; print('[rep] sem contorno', len(sem), 'movidos', len(muda))
    if muda: mor_traje.SEM.append(np.array(muda))
    bm.normal_update(); bm.to_mesh(me); bm.free(); me.update()


# ------------------------------------------------------------------------------------------------ rosto
def formas(o, ros, cab):
    """A covinha entre o maxilar e o pescoço fica mais funda: o lado de baixo do maxilar vira de costas para a câmera e o traço corre inteiro."""
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); ax = np.abs(P[:, 0]); zg = np.interp(ax, (0, .020, .035, .045, .055), (1.539, 1.541, 1.558, 1.574, 1.582)); yg = np.interp(ax, (0, .020, .035, .045, .055), (-.060, -.051, -.037, -.038, -.038))
    w = np.exp(-((P[:, 1] - yg) / .013) ** 2 - ((P[:, 2] - zg) / .013) ** 2) * suave(.062, .050, ax); d = np.zeros_like(P); d[:, 2] = COVA * w; d[:, 1] = COVA * .35 * w; d[:, 0] = -np.sign(P[:, 0]) * COVA * .5 * w * suave(.015, .035, ax)
    for v, q in zip(me.vertices, d): v.co = v.co + Vector(q)
    for k in me.shape_keys.key_blocks: X = np.array([v.co[:] for v in k.data]) + d; k.data.foreach_set('co', X.astype(np.float32).ravel())
    # o retalho junto do broche não leva traço
    b = me.uv_layers['boca'].data; vi = np.array([l.vertex_index for l in me.loops]); m = np.zeros(len(P), bool)
    for q in G.get('aba', []): m |= np.linalg.norm(P - q, axis=1) < .0012
    for i in np.where(m[vi])[0]: b[i].uv = (.06, b[i].uv[1])
    me.update(); print('[rep] covinha do maxilar', int((w > .1).sum()), 'vértices; retalho sem traço', int(m.sum()))


COVA = .009


# ------------------------------------------------------------------------------------------------ pesos
def avessos(c):
    """Toda face de avesso é cópia virada de outra, com a mesma pintura: vértice a vértice, leva os pesos dela."""
    me = c.o.data; uv = np.round(np.array([l.uv[:] for l in me.uv_layers[0].data]) * 2 ** 16).astype(int).reshape(-1, 3, 2); F = np.array([p.vertices[:] for p in me.polygons]); visto, par = {}, {}
    for i, u in enumerate(uv.tolist()):
        k = tuple(sorted(map(tuple, u)))
        if len(set(k)) < 3: continue
        j = visto.setdefault(k, i)
        if j == i: continue
        for a, q in enumerate(u):
            v, w = int(F[i, a]), int(F[j, uv[j].tolist().index(q)])
            if v != w and np.linalg.norm(c.P[v] - c.P[w]) < .004: par.setdefault(v, w)
    for a, b in G.get('gemeos', []): i, j = (int(np.argmin(np.linalg.norm(c.P - x, axis=1))) for x in (a, b)); par[i] = j
    for v, w in par.items():
        while w in par and par[w] != v and w != par[w]: w = par[w]
        c.W[v] = c.W[w]
    print('[rep] avessos com os pesos do lado certo', len(par))


def capa_no_braco(c, quanto=.6):
    """Onde a capa pousa na manga ou no vestido, ela anda mais com o que tem por baixo: o ombro da manga não sai por cima da barra."""
    P = c.P; r, v, b = c.cor.T; longe = np.min([np.linalg.norm(P - c.osso[i + 'Hand'][0], axis=1) for i in ('Left', 'Right')], axis=0); alt = (P[:, 2] > 1.03) & (P[:, 2] < 1.50) & (longe > .115)
    capa = np.where(alt & (b > r * 1.25) & (v > r * 1.1) & (v > .09))[0]; vest = np.where(alt & (r > v * 1.45) & (b > v))[0]; D = np.linalg.norm(P[capa][:, None] - P[vest][None], axis=2); m = np.argsort(D, 1)[:, :6]; d = np.take_along_axis(D, m, 1); w = 1 / (d + .004); A = (c.W[vest[m]] * w[..., None]).sum(1) / w.sum(1, keepdims=True)
    ix = np.full(c.n, -1); ix[capa] = np.arange(len(capa)); e = ix[c.A]; e = e[(e >= 0).all(1)]; g = np.bincount(e.ravel(), minlength=len(capa)); k = quanto * suave(.050, .020, d[:, 0]) * np.where(P[capa, 0] > 0, suave(.085, .030, P[capa, 1]), suave(.045, -.010, P[capa, 1]))
    def alisa(V, voltas):
        for _ in range(voltas): Y = np.zeros_like(V); np.add.at(Y, e[:, 0], V[e[:, 1]]); np.add.at(Y, e[:, 1], V[e[:, 0]]); V = np.where((g > 0)[:, None], .5 * V + .5 * Y / np.maximum(g, 1)[:, None], V)
        return V
    A, k = alisa(A, 5), alisa(k[:, None], 3); c.W[capa] = c.W[capa] * (1 - k) + A * k; print('[rep] capa com a manga', len(capa), 'vértices, média', round(float(k.mean()), 2))


TOCO = (.120, .018, 1.463)


def no_toco(P): return suave(.037, .025, np.linalg.norm(P - TOCO, axis=1)) * suave(1.488, 1.476, P[:, 2])


def toco_pesos(c):
    """O toco de cabelo soldado ao ombro da capa vira prega dela: anda com o pano, e não com o cabelo."""
    P = c.P; r, v, b = c.cor.T; w = no_toco(P); k = np.where(w > 0)[0]; pano = np.where((b > r * 1.35) & (v > r * 1.25) & (v > .12) & (w < .2) & (np.linalg.norm(P - TOCO, axis=1) < .10))[0]; D = np.linalg.norm(P[k][:, None] - P[pano][None], axis=2); m = np.argsort(D, 1)[:, :6]; q = 1 / (np.take_along_axis(D, m, 1) + .006); A = (c.W[pano[m]] * q[..., None]).sum(1) / q.sum(1, keepdims=True)
    c.W[k] = c.W[k] * (1 - w[k, None]) + A * w[k, None]; print('[rep] toco no ombro', len(k), 'vértices,', len(pano), 'do pano')


def cacho_pesos(c):
    """De metade do pescoço para baixo o cacho preto é do pano em que pousa, altura por altura; dali para cima, aos poucos, da cabeça."""
    P = c.P; viz = [[] for _ in P]
    for a, b in c.A.tolist(): viz[a].append(b); viz[b].append(a)
    k = np.array(sorted(ligados(int(np.argmin(np.linalg.norm(P - G['ponta'], axis=1))), viz.__getitem__, lambda i: P[i, 2] < TOPO))); r, v, b = c.cor.T
    pano = np.where(((b > r * 1.25) & (v > r * 1.1) & (v > .12) | (r > v * 1.45) & (b > v)) & (P[:, 2] > 1.18) & (P[:, 2] < 1.47) & (P[:, 1] < 0) & (P[:, 0] < .0))[0]; pano = np.setdiff1d(pano, k); zs = np.arange(P[k, 2].min(), TOPO + .01, .01); V = np.zeros((len(zs), c.W.shape[1]))
    for i, z in enumerate(zs):
        q = k[np.abs(P[k, 2] - min(z, 1.45)) < .012]; D = np.linalg.norm(P[q][:, None] - P[pano][None], axis=2); m = np.argsort(D, 1)[:, :5]; w = 1 / (np.take_along_axis(D, m, 1) + .004); V[i] = (c.W[pano[m]] * w[..., None]).sum((0, 1)) / w.sum()
    g = np.exp(-((zs[:, None] - zs[None]) / .022) ** 2); V = g @ V / g.sum(1, keepdims=True); W = np.stack([np.interp(P[k, 2], zs, V[:, j]) for j in range(V.shape[1])], 1); h = suave(CABECA[0], CABECA[1], P[k, 2])[:, None]
    c.W[k] = W * (1 - h) + c.W[k] * h; print('[rep] cacho preto com o pano', len(k), 'vértices')


CABECA = (1.400, 1.620)


def longe_sem_traco(c):
    """As malhas de longe nascem sem a marca de "sem contorno": o avesso da capa e da saia saía em lascas pretas. Cada face leva a da face de perto que olha para o mesmo lado."""
    me = c.o.data; C = np.array([p.center[:] for p in me.polygons]); N = np.array([p.normal[:] for p in me.polygons]); m = np.array([l.uv[0] for l in me.uv_layers['boca'].data]).reshape(-1, 3).max(1) > .02
    for n in ('_lod1', '_lod2'):
        l = bpy.data.objects.get(c.o.name + n)
        if not l or 'boca' not in l.data.uv_layers: continue
        b = l.data.uv_layers['boca'].data; k = 0
        for p in l.data.polygons:
            if p.center.z > 1.50: continue
            if m[int(np.argmin(np.linalg.norm(C - p.center, axis=1) + .02 * (1 - N @ np.array(p.normal))))]:
                k += 1
                for i in p.loop_indices: b[i].uv = (.06, b[i].uv[1])
        print('[rep]', l.name, 'sem traço', k, 'de', len(l.data.polygons))


def ombro(o, cor):
    """Reparte as faces grandes da capa, já com pesos e formas: cada meio de aresta sai na curva das duas pontas. Devolve a cor por vértice."""
    me = o.data; velho = np.array([v.co[:] for v in me.vertices]); bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); dl = bm.verts.layers.deform.active; sh = [bm.verts.layers.shape[k] for k in bm.verts.layers.shape.keys()]; r, v, b = cor.T; verde = (b > r * 1.25) & (v > r * 1.1) & (v > .09)
    pano = {f for f in bm.faces if all(verde[x.index] for x in f.verts) and 1.06 < f.calc_center_median().z < 1.485 and f.normal.x * f.calc_center_median().x + f.normal.y * (f.calc_center_median().y - .02) > .25 * np.hypot(f.calc_center_median().x, f.calc_center_median().y - .02)}; n0 = len(bm.faces); todos = set()
    for lado in OMBRO:
        bm.normal_update(); ed = [e for e in {e for f in pano for e in f.edges} if len(e.link_faces) == 2 and all(f in pano for f in e.link_faces) and e.calc_length() > lado and e.link_faces[0].normal.dot(e.link_faces[1].normal) > .3]; alvo = {}; ix = {}; tri = [[ix.setdefault(v, len(ix)) for v in f.verts] for f in pano]; arv = BVHTree.FromPolygons([v.co[:] for v in ix], tri); tudo = BVHTree.FromBMesh(bm)
        for e in ed:
            p, q = e.verts; m = (p.co + q.co) / 2; d = -((m - p.co).dot(p.normal) * p.normal + (m - q.co).dot(q.normal) * q.normal) / 2 if p.normal.dot(q.normal) > .4 else Vector(); d *= .8; n = (p.normal + q.normal).normalized()
            # onde outra dobra passa por fora, a de baixo não cresce, nem a de cima encolhe: uma furaria a outra numa lasca
            for w in (m, m.lerp(p.co, .5), m.lerp(q.co, .5)):
                h = arv.ray_cast(w + n * 2e-4, n, .012)
                if d.dot(n) > 0 and h[0] is not None and h[1].dot(n) > .2 or d.dot(n) < 0 and tudo.ray_cast(w - n * 1.6e-3, -n, .012)[0] is not None: d = Vector(); break
            alvo[tuple(round(x, 5) for x in m)] = d
        fs = {f for e in ed for f in e.link_faces}; g = bmesh.ops.subdivide_edges(bm, edges=ed, cuts=1, use_grid_fill=True); nv = [x for x in g['geom_inner'] if isinstance(x, bmesh.types.BMVert)]; nf = {f for x in nv for f in x.link_faces}; pano = {f for f in pano if f.is_valid} | nf
        for x in nv:
            d = alvo.get(tuple(round(c, 5) for c in x.co))
            if d is None: continue
            x.co += d
            for s in sh: x[s] = x[s] + d
            w = sorted(x[dl].items(), key=lambda t: -t[1])[:4]; tot = sum(t[1] for t in w); x[dl].clear()
            for i, y in w: x[dl][i] = y / tot
        pano -= {f for f in nf if len(f.verts) > 3}; pano |= set(bmesh.ops.triangulate(bm, faces=[f for f in nf if len(f.verts) > 3])['faces'])
        for f in pano: f.smooth = True
        todos |= set(nv)
    G['ombro'] = np.array([x.co[:] for x in {x for f in pano for x in f.verts}]); print('[rep] ombro da capa: faces', n0, '->', len(bm.faces), 'vértices novos', len(todos)); bm.to_mesh(me); bm.free(); me.update()
    P = np.array([v.co[:] for v in me.vertices]); R = np.zeros((len(P), 3)); arv = mathutils.kdtree.KDTree(len(velho))
    for i, p in enumerate(velho): arv.insert(p, i)
    arv.balance(); return np.array([cor[arv.find(p)[1]] for p in P])


OMBRO = (.020, .013)


CINTO, SOLTA, PONTA_SAIA, FINO = .970, .58, (.56, .40), (.050, .034)        # onde a saia começa a se soltar do quadril e onde já é toda dos ossos dela; de onde a onde passa do terceiro gomo ao quarto; e o lado maior que cada volta deixa passar


def quanto_saia(z):
    """Uma reta de pontas arredondadas: a curva em S comum concentra a inclinação no meio."""
    t = np.clip((z - CINTO) / (SOLTA - CINTO), 0, 1); c = .3; return np.where(t < c, t * t / (2 * c), np.where(t < 1 - c, t - c / 2, 1 - c - (1 - t) ** 2 / (2 * c))) / (1 - c)


def saia_ossos(p, hip):
    """Quanto cada um dos 48 ossos da saia leva de cada ponto, contando o quadril. Os dois primeiros gomos de cada cadeia não puxam pano: quando a coxa avança o
    primeiro se deita quase na horizontal e o segundo volta, e a saia dobrava em degrau logo abaixo dos frascos. O pano vai do quadril direto ao terceiro gomo, em 39 cm,
    esticado por cima da coxa; assim cada ponto obedece a poucos ossos e cabe nos quatro do jogo sem degrau."""
    az = np.degrees(np.arctan2(p[:, 0] - hip[0], -(p[:, 1] - hip[1]))); K = np.clip(1 - np.abs((az[:, None] - np.arange(12) * 30 + 180) % 360 - 180) / 30, 0, 1); K = K * K * (3 - 2 * K); K /= K.sum(1, keepdims=True)
    m = quanto_saia(p[:, 2]); c3 = np.minimum(suave(*PONTA_SAIA, p[:, 2]), m); return (K[:, :, None] * np.stack([m * 0, m * 0, m - c3, c3], 1)[:, None]).reshape(-1, 48)


def quatro(W):
    """Quatro ossos por ponto sem degrau: tira de todos o peso do quinto, em vez de cortar o que passa (o corte faz o vizinho saltar)."""
    t = np.sort(W, 1)[:, -5][:, None]; V = np.clip(W - t, 0, None); return V / np.maximum(V.sum(1, keepdims=True), 1e-9)


def saia_pesa(P, solto, R):
    """Pesos de pontos da saia: solto = 1 em quem é só pano, R = de quem o ponto era antes. Do cinto para baixo o pano passa a pender das duas meias-juntas do quadril, a da
    esquerda e a da direita, misturadas ao longo da frente: elas giram metade da coxa, e preso ao quadril parado ele recuava 2 cm debaixo do cinto, num joelho."""
    S = G['saia']; e = suave(-.09, .09, P[:, 0]); h = np.zeros((len(P), R.shape[1])); h[:, S['quadril'][0]] = e; h[:, S['quadril'][1]] = 1 - e; q = suave(1.0, .945, P[:, 2])[:, None]; R = R * (1 - q) + h * q; R /= np.maximum(R.sum(1, keepdims=True), 1e-9); X = saia_ossos(P, S['hip']) * solto[:, None]; W = R * (1 - X.sum(1, keepdims=True)); W[:, S['col']] += X; return quatro(W)


def saia_macia(c):
    col = [c.c('zx_saia%02d_%d' % (j, i)) for j in range(12) for i in range(4)]; hip = c.osso['Hips'][0]; s = c.W[:, col].sum(1); z = c.P[:, 2]; g = mor_esqueleto.SAIA['matinta']; quadris = [c.c('zx_quadril_E'), c.c('zx_quadril_D')]
    k = np.where(s > 1e-4)[0]; R = c.W[k].copy(); R[:, col] = 0; solto = np.clip(s[k] / np.maximum(suave(g['cintura'] + .02, g['cintura'] - .10, z[k]), 1e-4), 0, 1); vazio = R.sum(1) < 1e-6; R[vazio, c.c('Hips')] = 1; R /= R.sum(1, keepdims=True)
    G['saia'] = dict(col=col, hip=hip, quadril=quadris, nomes=list(c.nomes), cru=(c.P[k], [(float(q), r) for q, r in zip(solto, R)])); c.W[k] = saia_pesa(c.P[k], solto, R); print('[rep] saia: curva larga em', len(k), 'vértices, ossos por ponto', float((c.W[k] > 0).sum(1).mean().round(2)))


def arvore(P):
    a = mathutils.kdtree.KDTree(len(P))
    for i, p in enumerate(P): a.insert(p, i)
    a.balance(); return a


def saia_fina(o, cor):
    """A saia vinha em faces de 6 a 17 cm: nenhum peso faz curva nelas. Reparte-se em duas voltas; o ponto novo sai na curva das pontas e com o peso do seu próprio lugar."""
    me = o.data; velho = np.array([v.co[:] for v in me.vertices]); bm = bmesh.new(); bm.from_mesh(me); nl = bm.verts.layers.int.new('zx_saia'); dl = bm.verts.layers.deform.active; sh = [bm.verts.layers.shape[k] for k in bm.verts.layers.shape.keys()]; S = G['saia']; n0 = len(bm.faces); arv = arvore(S['cru'][0]); ficha = [None] + S['cru'][1]        # subdivide_edges muda os vértices de endereço: quem é quem fica numa camada, e não num dicionário
    for v in bm.verts:
        h = arv.find(v.co); v[nl] = h[1] + 1 if h[2] < 2e-6 else 0
    vazio = np.zeros(len(S['nomes']))
    def dados(v):
        if v[nl]: return ficha[v[nl]]
        r = vazio.copy()
        for g, w in v[dl].items(): r[g] = w
        return float(v.co.z > CINTO - .01), r / max(r.sum(), 1e-9)
    novos = 0
    for lado in FINO:
        bm.normal_update(); cima, baixo = {}, {}; pano = [f for f in bm.faces if any(v[nl] for v in f.verts)]
        for f in pano:
            q = f.calc_center_median(); t = f.normal.x * q.x + f.normal.y * (q.y - .01); a = f.calc_area(); d = cima if t > .15 * np.hypot(q.x, q.y - .01) else baixo
            for v in f.verts: d[v] = d.get(v, Vector()) + f.normal * a
        for d in (cima, baixo):
            for v in d: d[v] = d[v].normalized()
        ed = [e for e in {e for f in pano for e in f.edges} if e.calc_length() > lado and len(e.link_faces) == 2]; alvo = []
        for e in ed:
            p, q = e.verts; m = (p.co + q.co) / 2; fs = [f for f in e.link_faces]; ext = [f.normal.x * f.calc_center_median().x + f.normal.y * (f.calc_center_median().y - .01) > .15 * np.hypot(f.calc_center_median().x, f.calc_center_median().y - .01) for f in fs]; T = cima if any(ext) else baixo; np_, nq = T.get(p), T.get(q); d = Vector()
            if np_ and nq and np_.dot(nq) > .72:
                if all(ext) is not any(ext) and abs(p.co.z - q.co.z) < .5 * e.calc_length(): np_, nq = (Vector((x.x, x.y, 0)).normalized() for x in (np_, nq))        # a barra: curva deitada
                d = -((m - p.co).dot(np_) * np_ + (m - q.co).dot(nq) * nq) / 2 * .75
                if d.length > .006: d *= .006 / d.length
            (a, ra), (b, rb) = dados(p), dados(q); alvo.append((m, d, (a + b) / 2, (ra + rb) / 2))
        g = bmesh.ops.subdivide_edges(bm, edges=ed, cuts=1, use_grid_fill=True); nv = [x for x in g['geom_inner'] if isinstance(x, bmesh.types.BMVert)]; nf = {f for x in nv for f in x.link_faces}; feitos = []; arv = arvore([t[0] for t in alvo])
        for x in nv:
            h = arv.find(x.co); t = alvo[h[1]]; assert h[2] < 2e-6; x.co += t[1]; feitos.append(x); ficha.append(t[2:]); x[nl] = len(ficha) - 1
            for k in sh: x[k] = x[k] + t[1]
        W = saia_pesa(np.array([x.co[:] for x in feitos]), np.array([ficha[x[nl]][0] for x in feitos]), np.array([ficha[x[nl]][1] for x in feitos])); novos += len(feitos)
        for x, w in zip(feitos, W):
            x[dl].clear()
            for i in np.where(w > 0)[0]: x[dl][int(i)] = float(w[i])
        for f in nf: f.smooth = True
        bmesh.ops.triangulate(bm, faces=[f for f in nf if len(f.verts) > 3])
    print('[rep] saia repartida: faces', n0, '->', len(bm.faces), 'vértices novos', novos); G['pano_saia'] = np.array([v.co[:] for v in bm.verts if v[nl]]); bm.verts.layers.int.remove(nl); bm.to_mesh(me); bm.free(); me.update(); arv = arvore(velho); return np.array([cor[arv.find(v.co)[1]] for v in me.vertices])


def acaba(normais):
    """Troca mor_traje.normais, o último passo sobre a malha de perto: antes dele o ombro; depois, as normais da capa e as faces da emenda do rosto."""
    def novo(o, ros, cab, cor):
        cor = ombro(o, saia_fina(o, cor)); normais(o, ros, cab, cor); me = o.data; me.calc_normals_split(); vi = np.array([l.vertex_index for l in me.loops]); N = np.array([l.normal[:] for l in me.loops]); P = np.array([v.co[:] for v in me.vertices])
        q = set(map(tuple, np.round(np.concatenate([G['ombro'], G['pano_saia']]), 5).tolist())); k = np.array([tuple(p) in q for p in np.round(P, 5).tolist()]); V = np.zeros_like(P); np.add.at(V, vi, N); V /= np.linalg.norm(V, axis=1)[:, None] + 1e-9; A = np.array([e.vertices[:] for e in me.edges]); A = A[k[A].all(1)]; L = V.copy()
        for _ in range(10):
            Y = L * 1.; w = np.clip((L[A[:, 0]] * L[A[:, 1]]).sum(1, keepdims=True), 0, 1) ** 4; np.add.at(Y, A[:, 0], L[A[:, 1]] * w); np.add.at(Y, A[:, 1], L[A[:, 0]] * w); L = Y / (np.linalg.norm(Y, axis=1)[:, None] + 1e-9)
        m = k[vi] & ((N * V[vi]).sum(1) > .8); N[m] = L[vi[m]]; me.normals_split_custom_set([tuple(x) for x in N]); print('[rep] normais da capa e da saia', int(k.sum()), 'vértices')
        # posição no rosto: ou a face é toda do rosto, ou toda de fora; 1 dm é onde o véu da sombra ainda é o do rosto
        d = me.uv_layers['rosto'].data; y = np.array([l.uv[1] for l in d]).reshape(-1, 3); perto = np.abs(y) < 5; mista = np.where(perto.any(1) & ~perto.all(1))[0]
        for f in mista:
            for j in range(3):
                if perto[f, j]: d[3 * f + j].uv = (d[3 * f + j].uv[0], 10.)
        # o lábio de baixo da dobra do ombro, que mal sai por entre as duas, riscava um traço solto na capa
        b = me.uv_layers['boca'].data; n = 0
        for p in me.polygons:
            x, y, z = p.center
            if .125 < x < .215 and .0 < y < .105 and 1.265 < z < 1.345 and p.normal.x * x + p.normal.y * (y - .02) < .35 * np.hypot(x, y - .02):
                n += 1
                for i in p.loop_indices: b[i].uv = (.06, b[i].uv[1])
        # a mecha preta contra a testa: o traço se soltava dela e riscava a pele junto da sobrancelha; preto sobre moreno já é linha, e ela fica sem contorno
        C = P[vi].reshape(-1, 3, 3).mean(1); esc = cor[vi].reshape(-1, 3, 3).max(2).max(1) < .20; tr = np.where(esc & ~perto.any(1) & (C[:, 0] > -.14) & (C[:, 0] < .03) & (C[:, 1] < -.015) & (C[:, 2] > 1.53) & (C[:, 2] < 1.70))[0]
        for f in tr:
            for j in range(3): b[3 * f + j].uv = (.06, b[3 * f + j].uv[1])
        print('[rep] mecha da testa sem traço', len(tr)); print('[rep] dobra do ombro sem traço', n); print('[rep] emenda do rosto sem olho perdido', len(mista), 'faces')
    return novo


def botas(c):
    """Cada bota é só da própria perna: o lado de dentro ficava preso ao quadril e à outra perna, e a cada passo a panturrilha esticava como teia."""
    P = c.P; n = 0
    for ing, l, sg in (('Left', 'E', 1), ('Right', 'D', -1)):
        meus = [c.c(k) for k in (ing + 'Leg', ing + 'Foot', ing + 'ToeBase', 'zx_tornozelo_' + l, 'zx_joelho_' + l)]
        for t in np.unique(c.pc[(P[:, 2] < .30) & (P[:, 2] > .20)]):
            k = np.where(c.pc == t)[0]
            if P[k, 2].max() > .50 or np.sign(np.mean(P[k[P[k, 2] > .2], 0])) != sg: continue
            S = c.W[k][:, meus].sum(1); bom = k[S > .85]; ruim = k[S < .999]
            if not len(ruim) or not len(bom): continue
            D = np.linalg.norm((P[ruim][:, None] - P[bom][None]) * (.6, .6, 2.), axis=2); m = np.argsort(D, 1)[:, :8]; w = 1 / (np.take_along_axis(D, m, 1) + .004); A = (c.W[bom[m]] * w[..., None]).sum(1); so = np.zeros(c.W.shape[1]); so[meus] = 1; A = A * so; c.W[ruim] = A / A.sum(1, keepdims=True); n += int((S < .85).sum())
    print('[rep] botas só da própria perna', n, 'vértices')


def meia_no_quadril(c):
    """O alto da meia, que ninguém vê, segue em parte o quadril: preso só à coxa, no passo largo saía pelo pano, na frente e atrás."""
    arv = arvore(G['meia']); k = np.array([i for i in np.where((c.P[:, 2] > .60) & (c.P[:, 2] < .80))[0] if arv.find(c.P[i])[2] < 1e-4]); h = .6 * suave(.62, .78, c.P[k, 2])[:, None]; c.W[k] *= 1 - h; c.W[k, c.c('Hips')] += h[:, 0]; print('[rep] alto da meia no quadril', len(k), 'vértices')


def pesos(c):
    mor_traje.normais = acaba(mor_traje.normais); longe_sem_traco(c); capa_no_braco(c); toco_pesos(c); avessos(c); cacho_pesos(c); botas(c)
    P, cor = c.P, c.cor; a, b = c.A.T; cab = c.c('Head'); pelo = [j for j, n in enumerate(c.nomes) if 'mecha' in n] + [cab]; m = c.W[:, pelo].sum(1); sat = cor.max(1) - cor.min(1)
    # pontas de cacho que ficaram no ombro: levam o peso do cacho de que são ponta
    alvo = (m < .95) & (sat < .035) & (P[:, 2] > .95) & (P[:, 2] < 1.40) & (P[:, 1] > .05) & (cor.sum(1) < .75); bom = (m > .95) & ~alvo; n0 = int(alvo.sum()); q = np.where(bom)[0]
    for i in np.where(alvo)[0]:
        d = np.linalg.norm(P[q] - P[i], axis=1); k = np.argsort(d)[:4]
        if d[k[0]] < .03: w = 1 / (d[k] + 1e-3); c.W[i] = (c.W[q[k]] * w[:, None]).sum(0) / w.sum(); print('[rep] ponta de cacho', P[i].round(3), 'cor', cor[i].round(2))
    # a mecha branca é da cabeça; a ponta, metade do ombro em que descansa: quando ela baixa o rosto, o cacho não afunda na capa
    k = (np.abs(P[:, 0] - G['mecha'][0]) < .055) & (np.abs(P[:, 1] - G['mecha'][1]) < .045) & (P[:, 2] < 1.60) & (P[:, 2] > 1.44) & (sat < .10); k &= c.pc == c.pc[int(np.argmin(np.linalg.norm(P - G['mecha'], axis=1)))]; desce = suave(1.535, 1.470, P[:, 2]); solto = .10 * desce; ombro = .50 * desce; cad = c.W * 0; j1 = [j for j in pelo if j != cab]; s = c.W[:, j1].sum(1)
    cad[:, j1] = c.W[:, j1] / np.maximum(s, 1e-6)[:, None]; solto = np.where(s > .05, solto, 0); novo = cad * solto[:, None]; novo[:, cab] = 1 - solto - ombro; novo[:, c.c('LeftShoulder')] += ombro; print('[rep] mecha na cabeça', int(k.sum())); q = (k * suave(-.010, -.028, P[:, 1]))[:, None]; c.W = c.W * (1 - q) + novo * q
    meia_no_quadril(c); saia_macia(c)


# ------------------------------------------------------------------------------------------------ pintura
def lisa(im, r):
    """Média numa janela de lado 2r+1."""
    k = np.ones(2 * r + 1) / (2 * r + 1)
    for e in (0, 1): im = np.apply_along_axis(lambda v: np.convolve(np.pad(v, r, 'edge'), k, 'valid'), e, im)
    return im


def pano(im, y0, y1, x0, x1, desvio, grao, deitado=False, macio=6, lim=1e9, lim2=1e9):
    """Refaz um pedaço de pano pela trama: cada ponto vem das linhas limpas logo antes de y0 e logo depois de y1, seguindo o debrum
    (desvio = quanto ele anda, em x, de y0 a y1; lim, lim2 = última coluna do pano nas duas linhas). im: linha 0 em cima; deitado: a trama corre em x."""
    V = im.transpose(1, 0, 2) if deitado else im; X = np.arange(x0, x1); cima, baixo = V[y0 - 3:y0 + 1].mean(0), V[y1:y1 + 4].mean(0)
    le = lambda L, x: np.stack([np.interp(x, np.arange(L.shape[0]), L[:, k]) for k in range(3)], 1)
    for y in range(y0, y1 + 1):
        t = (y - y0) / (y1 - y0); s = t * t * (3 - 2 * t); novo = le(cima, np.minimum(X - desvio * t, lim)) * (1 - s) + le(baixo, np.minimum(X + desvio * (1 - t), lim2)) * s
        novo = novo * grao[(y - y0) % grao.shape[0], (X - x0) % grao.shape[1]][:, None]; a = np.clip(np.minimum(X - x0 + 1, macio) / macio, 0, 1) * np.clip(min(y - y0, y1 - y) / 2, 0, 1); V[y, x0:x1] = V[y, x0:x1] * (1 - a[:, None]) + novo * a[:, None]


def texturiza(o, faces, W, H, folga=.10):
    """Todo texel das faces dadas: linha, coluna, posição (x, y, z) e a face."""
    me = o.data; uv = me.uv_layers[0].data; R = []
    for i in faces:
        p = me.polygons[i]; a, b, c = (np.array(uv[l].uv) * (W, H) - .5 for l in p.loop_indices); q = np.array([me.vertices[v].co[:] for v in p.vertices]); lo = np.floor(np.min((a, b, c), 0)).astype(int) - 1; hi = np.ceil(np.max((a, b, c), 0)).astype(int) + 2
        X, Y = np.meshgrid(np.arange(max(lo[0], 0), min(hi[0], W)), np.arange(max(lo[1], 0), min(hi[1], H))); d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9 or not X.size: continue
        w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; w = np.stack([1 - w1 - w2, w1, w2], -1); k = (w > -folga).all(-1)
        if k.any(): R.append(np.concatenate([Y[k][:, None], X[k][:, None], w[k] @ q, np.full((k.sum(), 1), i)], 1))
    return np.concatenate(R)


MEIA_RET = (2090, 60, 96, 288)         # canto livre da metade do rosto: coluna, linha (de cima), largura, altura
MEIA_COR = (.150, .098, .158)


def pinta_meia(o, px):
    """Meia de lã fina, da cor da calça antiga: o meio da frente um pouco mais claro, os lados e o alto na sombra da saia."""
    H, W = px.shape[:2]; d = o.data.uv_layers[0].data; uv = np.array([l.uv[:] for l in d]); k = np.where(uv[:, 1] > MARCA - .5)[0]; x0, y0, lw, lh = MEIA_RET; m = 6; u0, u1 = uv[k, 0].min(), uv[k, 0].max(); assert W > 2048 and x0 + lw < W
    for i in k: d[i].uv = ((x0 + m + (lw - 2 * m) * (uv[i, 0] - u0) / (u1 - u0)) / W, 1 - (y0 + m + (lh - 2 * m) * (uv[i, 1] - MARCA)) / H)
    t = np.clip((np.arange(lh) + .5 - m) / (lh - 2 * m), 0, 1)[:, None]; a = (np.arange(lw) + .5 - m) / (lw - 2 * m) * 2 * np.pi; frente = (.5 - .5 * np.sin(a))[None]
    # a = -y é a frente da perna; canelado miúdo, que some com a distância
    L = (.86 + .20 * frente ** 1.5) * (1 + .055 * np.sin(a * 24)[None]) * (1 - .52 * suave(.16, .62, t)); L = L * (1 - .35 * suave(.075, .02, t)); px[y0:y0 + lh, x0:x0 + lw] = px[y0:y0 + lh, x0:x0 + lw]; im = px[::-1]; im[y0:y0 + lh, x0:x0 + lw, :3] = np.clip(np.array(MEIA_COR) * L[..., None], 0, 1); print('[rep] meia pintada', len(k) // 3, 'faces')


def pinta_forro(o, px):
    """O avesso da saia escurece para dentro: a perna some na sombra, e não contra um rosa claro."""
    me = o.data; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); C = P[F].mean(1); N = np.array([p.normal[:] for p in me.polygons]); d = C[:, :2] - (0, .01); r = np.linalg.norm(d, axis=1); fora = (N[:, :2] * d).sum(1) / r
    uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2).mean(1); c = px[np.clip((uv[:, 1] * H).astype(int), 0, H - 1), np.clip((uv[:, 0] * W).astype(int), 0, W - 1), :3]; vinho = (c[:, 0] > c[:, 1] * 1.3) & (c[:, 2] > c[:, 1] * 1.05)
    saia = (C[:, 2] > .352) & (C[:, 2] < .70) & (r < .26) & vinho; dentro = saia & ((fora < -.30) | (N[:, 2] < -.7) & (C[:, 2] > .55)); arv = BVHTree.FromPolygons(P.tolist(), F.tolist())
    # avesso de verdade tem o pano de fora entre ele e o mundo
    for i in np.where(dentro)[0]:
        if N[i, 2] > -.7 and any(arv.ray_cast(Vector(C[i] - N[i] * .003), Vector((d[i, 0] / r[i], d[i, 1] / r[i], q)), .6)[0] is None for q in (-.15, 0., .15)): dentro[i] = False
    lado = ~dentro
    # só o que o lado de fora não usa
    T = texturiza(o, np.where(dentro)[0], W, H, .3); X = texturiza(o, np.where(lado)[0], W, H, .3); y, x = T[:, 0].astype(int), T[:, 1].astype(int); u, i = np.unique(y * W + x, return_index=True); livre = ~np.isin(u, np.unique(X[:, 0].astype(int) * W + X[:, 1].astype(int))); u, i = u[livre], i[livre]
    f = 1 - .62 * suave(.352, .56, T[i, 4]); px[u // W, u % W, :3] *= f[:, None]; print('[rep] forro da saia na sombra', int(dentro.sum()), 'faces,', len(u), 'texels, dos', len(livre))


def pinta(o, px, texels):
    me = o.data; H, W = px.shape[:2]; im = px[::-1, :, :3]; P = np.array([v.co[:] for v in me.vertices]); F = np.array([p.vertices[:] for p in me.polygons]); C = P[F].mean(1); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]).reshape(-1, 3, 2).mean(1); cor = px[np.clip((uv[:, 1] * H).astype(int), 0, H - 1), np.clip((uv[:, 0] * W).astype(int), 0, W - 1), :3]
    # ramo de ervas chapado no quadril, sobre o pano, o debrum e o pano da frente; e um rabisco nas costas da saia
    g = im[1330:1420, 60:170].mean(2); grao = np.clip(g / np.maximum(lisa(g, 4), 1e-3), .85, 1.15)
    pano(im, 1432, 1555, 96, 212, -9., grao, lim2=201); pano(im, 1328, 1420, 970, 1007, 16., grao, lim=992)
    # no alto do recorte o debrum entrava de uma vez, num degrau de 3 mm: entra aos poucos
    roxo = im[1532:1540, 184:192].mean((0, 1))
    for y in range(1346, 1396):
        x = np.arange(985, 1007); borda = 998.6 + (y - 1349) * .142 - 2.6 * (1 - suave(1350, 1394, y)); a = (np.clip(x - borda, 0, 1) * (1 - suave(1386, 1396, y)))[:, None]; im[y, x] = im[y, x] * (1 - a) + roxo * a
    pano(im, 764, 794, 1242, 1274, 0., grao, True)

    # o vestido aparecia entre as duas dobras da capa ao lado do broche: ali quem está por baixo é a própria capa
    fs = np.where((C[:, 0] < -.028) & (C[:, 0] > -.13) & (C[:, 1] < -.02) & (C[:, 2] > 1.385) & (C[:, 2] < 1.475))[0]; T = texturiza(o, fs, W, H); y, x = T[:, 0].astype(int), T[:, 1].astype(int); c = px[y, x, :3]; teal = (c[:, 2] > c[:, 0] * 1.3) & (c[:, 1] > c[:, 0] * 1.2)
    quente = c[:, 0] > c[:, 1] * 1.25; topo = 1.4495 - .10 * np.maximum(T[:, 2] + .060, 0); k = quente & (T[:, 2] < -.037) & (T[:, 2] > -.115) & (T[:, 4] > 1.4185) & (T[:, 4] < topo); base = np.median(c[teal], axis=0); lum = c[k].mean(1); lum = np.clip(lum / np.median(lum), .75, 1.2) if k.any() else lum
    px[y[k], x[k], :3] = base * .80 * lum[:, None] ** .6; print('[rep] capa junto do broche', int(k.sum()), 'texels, cor', base.round(2))
    # o corpo por baixo da capa: onde ela o esconde, ele é da cor dela, e não fura vinho quando o braço sobe
    me.calc_loop_triangles(); arv = BVHTree.FromPolygons(P.tolist(), F.tolist()); verde = (cor[:, 2] > cor[:, 0] * 1.3) & (cor[:, 1] > cor[:, 0] * 1.2); fn = np.array([p.normal[:] for p in me.polygons])
    fs = np.where((np.abs(C[:, 0]) < .135) & (C[:, 2] > 1.385) & (C[:, 2] < 1.47) & (cor[:, 0] > cor[:, 1] * 1.25))[0]; T = texturiza(o, fs, W, H); y, x = T[:, 0].astype(int), T[:, 1].astype(int); tapa = np.zeros(len(T), bool)
    for i, t in enumerate(T):
        q, nn = t[2:5], fn[int(t[5])]; n_ = 0
        for d in (nn, nn + (0, 0, -.8), nn + (0, 0, .5), nn + (.6, 0, -.3), nn + (-.6, 0, -.3)): h = arv.ray_cast(Vector(q + nn * .0012), Vector(d).normalized(), .07); n_ += h[2] is not None and bool(verde[h[2]])
        tapa[i] = n_ == 5
    # só troca de cor quem está longe do que aparece (a pele, 16 mm; o vestido, 6 mm): rente à gola e à barra a troca saía em dentes
    c = px[y, x, :3]; fresta = (T[:, 2] < -.022) & (T[:, 4] < 1.440); tapa = tapa & np.where((c.sum(1) > 1.0) & ~fresta, longe_de(T[:, 2:5], T[~tapa, 2:5], .016), longe_de(T[:, 2:5], T[~tapa, 2:5], .006));
    for q in ((-.0340, -.0850, 1.4205), (-.1156, -.0187, 1.4482)): tapa |= np.linalg.norm(T[:, 2:5] - q, axis=1) < .009        # duas frestas entre as dobras da capa
    k = tapa & (c[:, 0] > c[:, 1] * 1.2); px[y[k], x[k], :3] = base * .80; print('[rep] corpo por baixo da capa', int(k.sum()), 'texels')
    # o toco de cabelo soldado ao ombro da capa: pano, com um pouco do claro e escuro que já tinha
    T = texturiza(o, np.where(no_toco(P)[F].min(1) > .25)[0], W, H); y, x = T[:, 0].astype(int), T[:, 1].astype(int); c = px[y, x, :3]; a = suave(.0, .6, no_toco(T[:, 2:5])) * np.maximum(suave(1.32, 1.12, c[:, 2] / np.maximum(c[:, 0], .01)), suave(.13, .09, c.mean(1))); u = np.unique(y * W + x, return_index=True)[1]; y, x, c, a = y[u], x[u], c[u], a[u][:, None]
    lum = np.clip(c.mean(1) / np.median(c.mean(1)), .8, 1.25)[:, None] ** .5; px[y, x, :3] = c * (1 - a) + base * .82 * lum * a; print('[rep] toco com a cor da capa', int((a > .5).sum()), 'texels')
    # o que fecha o cano da bota fica escuro, em volta da meia
    fs = np.where((C[:, 2] > .368) & (C[:, 2] < .385) & (cor[:, 2] > cor[:, 1] * 2.0) & np.any([np.linalg.norm(C[:, :2] - q[:2], axis=1) < .07 for q in G['tampa']], 0))[0]
    if len(fs): T = texturiza(o, fs, W, H); y, x = T[:, 0].astype(int), T[:, 1].astype(int); u = np.unique(y * W + x); y, x = u // W, u % W; px[y, x, :3] = px[y, x, :3] * .22 + (.022, .017, .020); print('[rep] tampa da bota', len(fs), 'faces')
    pinta_meia(o, px); pinta_forro(o, px)
    # o cacho novo da mecha: os mesmos fios do corte, mais finos e um pouco mais escuros até a ponta
    x0, y0, lw, lh = RET; p = G['perfil']; m = 7; k = (np.arange(lh) + .5 - m) / (lh - 2 * m); t = np.clip((np.arange(lw) + .5 - m) / (lw - 2 * m), 0, 1); K, Tt = np.meshgrid(k, t, indexing='ij'); on = .012 * np.sin(Tt * 5 + K * 9) * Tt; U = np.mod(K + on, 1.)
    q = np.concatenate([p[-6:] - (1, 0, 0, 0), p, p[:6] + (1, 0, 0, 0)]); base = np.stack([np.interp(U, q[:, 0], q[:, i]) for i in (1, 2, 3)], -1); L = base.mean(-1); br = p[p[:, 1:].mean(1) > np.percentile(p[:, 1:].mean(1), 60), 1:].mean(0); w = suave(.30, .85, Tt)[..., None]; base = base * (1 - w) + br * w
    fio = 1 + (.13 * np.sin(U * 2 * np.pi * 17 + 1.1) + .10 * np.sin(U * 2 * np.pi * 31 + .4 + Tt * 1.5) + .07 * np.sin(U * 2 * np.pi * 47 + 2.)) * suave(.0, .35, Tt); som = 1 - .30 * suave(.55, 1., Tt); novo = base * (fio * som)[..., None]; im[y0:y0 + lh, x0:x0 + lw] = np.clip(novo, 0, 1)
    return px
