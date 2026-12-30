"""Acertos de modelagem dos cinco do acampamento antes do rosto e do esqueleto. Usado por mor_corpo.py.

  proporção   o rosto da Meshy é de foto: queixo comprido e largo. Um campo liso encurta e afina do olho para baixo, com cabelo
              e gola junto; os números de mor_rosto_vivo.G acompanham (ajusta_g).
  chapéu      o da Matinta tapava os olhos dela em qualquer câmera acima do chão: vai para trás da cabeça, como quem trabalha.
  brincos     os das duas eram massas soltas: saem, e entram argola e gota de metal, penduradas num osso (mor_esqueleto.py).
  normais     a luz do rosto vem de uma forma lisa, não de cada dobra: a sombra cai num desenho só, sem mancha."""
import math
import bmesh, bpy
import numpy as np
from mathutils import Matrix, Vector

# encurta do olho ao queixo, afina o maxilar, largura da boca
ROSTO = dict(matinta=(.060, .060, .86), carmem=(.075, .105, .86), cosme=(.050, .020, 1.), jorge=(.030, .020, .92), justino=(.0, .0, 1.))
MPP = .000325


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def ajusta_g(nome, g):
    s, _, larga = ROSTO[nome]; oy = (g['o'][0][1] + g['o'][1][1]) / 2; f = lambda y: oy + (y - oy) * (1 - s) if y > oy else y; a, b, ys = g['boca']; m, h = (a + b) / 2, (b - a) / 2 * larga
    g['boca'] = (m - h, m + h, tuple(f(y) for y in ys)); g['queixo'] = f(g['queixo'])


def proporcao(o, ros, queixo_antes):
    s, su, _ = ROSTO[ros.nome]
    if s == 0 and su == 0: return
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); oz = (ros.olhos[0][1] + ros.olhos[1][1]) / 2; u, v = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - oz) * 1000; c = (queixo_antes - oz) * 1000
    perto = 1 - suave(75, 135, np.abs(u)); sobe = np.where(v < 0, -np.maximum(v, c) * s * (1 - suave(c, c - 95, v)), 0) * perto
    afina = su * suave(6, c * .62, v) * (1 - suave(c - 6, c - 60, v)) * perto; P[:, 0] = ros.meio + u * (1 - afina) / 1000; P[:, 2] = oz + (v + sobe) / 1000
    me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.update(); print('[traje]', ros.nome, 'queixo', round(c, 1), 'sobe', round(float(sobe.max()), 1), 'mm')


def pedacos(me):
    pai = list(range(len(me.vertices)))
    def r(a):
        while pai[a] != a: pai[a] = pai[pai[a]]; a = pai[a]
        return a
    for e in me.edges: a, b = e.vertices; pai[r(a)] = r(b)
    g = {}
    for i in range(len(pai)): g.setdefault(r(i), []).append(i)
    return [np.array(k) for k in g.values()]


def chapeu(o):
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); L = pedacos(me); aba = max((k for k in L if P[k, 2].min() > 1.5 and len(k) > 500), key=lambda k: P[k, 2].max()); lo = P[aba].min(0) - .02; hi = P[aba].max(0) + .02; n = 0
    R = Matrix.Rotation(math.radians(-15), 3, 'X'); c = np.array((0, .05, 1.665)); q = np.array(R)
    for k in L:
        m = P[k].mean(0)
        if m[2] > 1.62 and (P[k] > lo).all() and (P[k] < hi).all() and (k is aba or abs(m[0]) < .3 and m[2] > 1.70): P[k] = (P[k] - c) @ q.T + c + np.array((0, .006, .004)); n += 1
    me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.update(); print('[traje] chapéu para trás', n, 'peças, aba na frente em', round(float(P[aba][np.abs(P[aba, 0]) < .06, 2].min()), 3))


BRINCO = dict(carmem=dict(x=.0665, y=-.040, z=1.512, argola=.0165, gota=.010), matinta=dict(x=.060, y=-.032, z=1.582, argola=.0, gota=.0105))


def brincos(o, nome):
    """Tira os de antes e pendura os novos; cada um leva o grupo marca_E/marca_D, por onde o esqueleto os acha."""
    g = BRINCO[nome]; me = o.data; P = np.array([v.co[:] for v in me.vertices]); velhos = []
    for k in pedacos(me):
        m = P[k].mean(0); t = np.ptp(P[k], axis=0)
        if len(k) < 90 and .045 < abs(m[0]) < .095 and -.075 < m[1] < .0 and (1.455 < m[2] < 1.53 if nome == 'carmem' else 1.52 < m[2] < 1.60) and t.max() < .075: velhos += k.tolist()
    uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); vi = np.array([l.vertex_index for l in me.loops])
    img = [i for i in bpy.data.images if i.size[0] > 0][0]; W, H = img.size; px = np.array(img.pixels[:], np.float32).reshape(H, W, 4)[..., :3]
    # um pedaço da pintura que já é ouro: o mais perto do dourado das pulseiras
    alvo = np.array((.86, .66, .25) if nome == 'carmem' else (.80, .80, .86)); i = np.clip((uv * (W, H)).astype(int), 2, (W - 3, H - 3)); cor = px[i[:, 1], i[:, 0]]; ruim = np.abs(px[i[:, 1] + 2, i[:, 0]] - px[i[:, 1] - 2, i[:, 0]]).sum(1) + np.abs(px[i[:, 1], i[:, 0] + 2] - px[i[:, 1], i[:, 0] - 2]).sum(1); ouro = uv[int(np.argmin(np.abs(cor - alvo).sum(1) + ruim))]
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.verts[i] for i in velhos], context='VERTS'); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify()
    head = o.vertex_groups['Head'].index; marca = {}
    for l in 'ED': marca[l] = (o.vertex_groups.get('marca_' + l) or o.vertex_groups.new(name='marca_' + l)).index
    def roda(pts, r, l, fecha=True):
        """Tubo de seção redonda por uma linha de pontos; r = raio em cada um."""
        pts = [Vector(p) for p in pts]; n = len(pts); aneis = []
        for i, p in enumerate(pts):
            d = (pts[(i + 1) % n] - pts[i - 1] if fecha else pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized(); a = d.cross(Vector((0, 1, 0)) if abs(d.y) < .9 else Vector((1, 0, 0))).normalized(); b = d.cross(a); an = []
            for k in range(8): v = bm.verts.new(p + (a * math.cos(k * math.pi / 4) + b * math.sin(k * math.pi / 4)) * r[i]); v[dl][head] = 1; v[dl][marca[l]] = 1; an.append(v)
            aneis.append(an)
        for i in range(n if fecha else n - 1):
            A, B = aneis[i], aneis[(i + 1) % n]
            for k in range(8):
                for f in ((A[k], A[(k + 1) % 8], B[(k + 1) % 8]), (A[k], B[(k + 1) % 8], B[k])):
                    f = bm.faces.new(f); f.smooth = True
                    for q in f.loops: q[ul].uv = ouro
    for l, s in (('E', 1), ('D', -1)):
        x, y, z = g['x'] * s, g['y'], g['z']; an = g['argola']; roda([(x, y, z + .004), (x + s * .002, y - .0035, z + .001), (x + s * .001, y, z - .004)], (.0013, .0015, .0013), l, False); base = z - .004
        if an: roda([(x + s * .0, y + an * math.sin(t), base - an + an * math.cos(t)) for t in np.linspace(0, 2 * math.pi, 22, endpoint=False)], [.0021] * 22, l); base -= 2 * an
        roda([(x, y, base - q * g['gota'] * 2.1) for q in (0, .12, .35, .60, .80, .94, 1)], [g['gota'] * r for r in (.10, .16, .30, .46, .44, .26, .03)], l, False)
    bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if any(marca[l] in v[dl] for l in 'ED' for v in f.verts)]); bm.to_mesh(me); bm.free(); me.update(); print('[traje]', nome, 'brincos: saem', len(velhos), 'vértices; ouro', np.round(px[int(ouro[1] * H), int(ouro[0] * W)], 2))


def normais(o, ros, cab, cor):
    """Luz do rosto: a normal vai para a de um ovo liso, e só um pouco do nariz e dos lábios fica."""
    from mor_face import FACE
    me = o.data; g = FACE[ros.nome]; me.calc_normals_split(); vi = np.array([l.vertex_index for l in me.loops]); N = np.array([l.normal[:] for l in me.loops]); P = np.array([v.co[:] for v in me.shape_keys.key_blocks['base'].data])[vi]
    u, v = (P[:, 0] - ros.meio) * 1000, (P[:, 2] - ros.origem[1]) * 1000; a, b = g['alto'], g['baixo']; d = (np.abs(u / g['largo']) ** 2.6 + np.abs((v - (a + b) / 2) / ((a - b) / 2)) ** 2.6) ** (1 / 2.6); fr = float(np.percentile(P[(np.abs(u) < 10) & (np.abs(v + 20) < 25), 1], 5))
    rosto = np.array([q.uv[1] for q in me.uv_layers['rosto'].data]) < 5; w = suave(1.06, .80, d) * rosto * suave(fr + .115, fr + .075, P[:, 1]) * suave(.25, -.15, N[:, 1])
    # na emenda da testa e das têmporas as duas malhas seguem o mesmo ovo: cada uma com a sua normal, a luz fazia um degrau reto na testa
    c = cor[vi]; pele = np.median(c[rosto & (np.abs(u) < 25) & (np.abs(v - a * .75) < 12)], axis=0) if (rosto & (np.abs(u) < 25) & (np.abs(v - a * .75) < 12)).any() else np.median(c[rosto], axis=0); alto = suave(-40, 10, v) * suave(fr + .115, fr + .075, P[:, 1]) * suave(.35, -.05, N[:, 1])
    w = np.where(rosto, np.maximum(w, alto), alto * suave(1.55, 1.08, d) * suave(.30, .16, np.linalg.norm(c - pele, axis=1)))
    E = np.stack([u / 78 ** 2 * 1.0, (P[:, 1] - fr - .098) * 1000 / 98 ** 2, (v + 22) / 128 ** 2], 1); E /= np.linalg.norm(E, axis=1)[:, None]; k = .90 if ros.nome not in ('justino', 'jorge') else .80
    n = N * (1 - k * w)[:, None] + E * (k * w)[:, None]; n /= np.linalg.norm(n, axis=1)[:, None]; me.use_auto_smooth = True; me.normals_split_custom_set([tuple(x) for x in n]); print('[traje]', ros.nome, 'cantos com luz de rosto', int((w > .5).sum()), 'na testa antiga', int((w[~rosto] > .3).sum()))


def forro(o, px):
    """A capa da Matinta não tem pano onde o cabelo a cobria, e o cabelo agora se mexe: fecha as costas dela por dentro."""
    me = o.data; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); vi = np.array([l.vertex_index for l in me.loops])
    i = np.clip((uv * (W, H)).astype(int), 0, (W - 1, H - 1)); c = px[i[:, 1], i[:, 0], :3]; azul = (c[:, 2] > c[:, 0] * 1.35) & (c[:, 1] > c[:, 0] * 1.2) & (c[:, 1] > .16); q = np.unique(vi[azul]); q = q[(P[q, 2] > 1.0) & (P[q, 2] < 1.52) & (np.abs(P[q, 0]) < .30)]
    cy = .02; az = np.degrees(np.arctan2(P[q, 0], P[q, 1] - cy)); r = np.hypot(P[q, 0], P[q, 1] - cy); z = P[q, 2]; A = np.arange(-120, 121, 8.); M = 16
    def enche(v): k = np.isfinite(v); return np.interp(A, A[k], v[k]) if k.sum() > 1 else None
    baixo = enche(np.array([np.percentile(z[np.abs(az - a) < 7], 2) if (np.abs(az - a) < 7).sum() > 6 else np.nan for a in A])); alto = 1.45; baixo = np.convolve(np.pad(baixo, 2, 'edge'), np.ones(5) / 5, 'valid') + .012
    R = np.zeros((M, len(A))); Z = np.zeros_like(R)
    for j in range(M):
        zz = baixo + (alto - baixo) * j / (M - 1); Z[j] = zz; l = enche(np.array([np.percentile(r[k], 65) if (k := (np.abs(az - a) < 8) & (np.abs(z - w) < .028)).sum() > 4 else np.nan for a, w in zip(A, zz)])); R[j] = R[j - 1] if l is None else l
    for _ in range(3): R[:, 1:-1] = (R[:, :-2] + 2 * R[:, 1:-1] + R[:, 2:]) / 4; R[1:-1] = (R[:-2] + 2 * R[1:-1] + R[2:]) / 4
    R -= .012; R += .0085 * np.linspace(1, 0, M)[:, None] ** 1.3 * (np.sin(np.radians(A) * 9 + .7) - 1)[None] * suave(125, 95, np.abs(A))[None]; bm = bmesh.new(); bm.from_mesh(me); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify(); bm.verts.ensure_lookup_table(); an = np.radians(A)
    # um retalho limpo da própria pintura: o triângulo azul mais liso das costas
    lisa = np.where(azul & (P[vi, 1] > .0) & (P[vi, 2] > 1.15))[0]; d = np.abs(c[lisa] - np.array((.17, .27, .29))).sum(1); base = uv[lisa[int(np.argmin(d))]]; G = [[bm.verts.new((math.sin(a) * R[j, k], cy + math.cos(a) * R[j, k], Z[j, k])) for k, a in enumerate(an)] for j in range(M)]
    pq = P[q]
    for L in G:
        for v in L:
            n = q[np.argsort(((pq - np.array(v.co)) ** 2).sum(1))[:6]]; w = {}
            for m in n:
                for g in me.vertices[m].groups: w[g.group] = w.get(g.group, 0) + g.weight / 6
            for g, x in w.items(): v[dl][g] = x
    for j in range(M - 1):
        for k in range(len(A) - 1):
            a, b, e, f = G[j][k], G[j][k + 1], G[j + 1][k + 1], G[j + 1][k]
            for t in ((a, e, b), (a, f, e)):
                f_ = bm.faces.new(t); f_.smooth = True
                for s in f_.loops: s[ul].uv = base
    bm.normal_update(); t = G[M // 2][len(A) // 2].link_faces[0]
    if t.normal.y < 0: bmesh.ops.reverse_faces(bm, faces=list({x for L in G for v in L for x in v.link_faces}))
    FORRO.append(np.array([v.co[:] for L in G for v in L]))
    bm.to_mesh(me); bm.free(); me.update(); print('[traje] forro da capa', M * len(A), 'pontos, raio', np.round((R.min(), R.max()), 3), 'cor', np.round(px[int(base[1] * H), int(base[0] * W), :3], 2))


def calca(o, ro):
    """A calça larga do Justino sobrava atrás do joelho e, sentado, virava uma aba: o pano chega mais perto da perna."""
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); grupo = {g.index: g.name for g in o.vertex_groups}; n = 0
    for ing in ('Left', 'Right'):
        a, b, c = (np.array(ro.data.bones[ing + k].head_local) for k in ('UpLeg', 'Leg', 'Foot')); w = np.array([sum(g.weight for g in v.groups if grupo[g.group] in (ing + 'UpLeg', ing + 'Leg')) for v in me.vertices])
        t = (a[2] - P[:, 2]) / (a[2] - c[2]); eixo = np.where((P[:, 2] > b[2])[:, None], a + (b - a) * ((a[2] - P[:, 2]) / (a[2] - b[2]))[:, None], b + (c - b) * ((b[2] - P[:, 2]) / (b[2] - c[2]))[:, None]); d = P - eixo; d[:, 2] = 0; r = np.linalg.norm(d, axis=1)
        k = suave(.16, .34, t) * suave(.80, .62, t) * suave(.3, .7, w); R0 = .066; novo = np.where(r > R0, R0 + (r - R0) * .36, r); m = 1 + (novo / np.maximum(r, 1e-6) - 1) * k; n += int((m < .97).sum()); P[:, :2] = eixo[:, :2] + d[:, :2] * m[:, None]
    me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.update(); print('[traje] calça mais justa em', n, 'vértices')


def avesso(o, px):
    """O avesso da capa da Matinta aparecia preto (só o contorno desenha a face de trás): o que se vê de fora ganha a face da frente."""
    from mathutils.bvhtree import BVHTree
    me = o.data; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); F = [list(p.vertices) for p in me.polygons]; ini = np.array([p.loop_start for p in me.polygons])
    C = np.array([p.center[:] for p in me.polygons]); N = np.array([p.normal[:] for p in me.polygons]); m = np.stack([uv[ini], uv[ini + 1], uv[ini + 2]], 1).mean(1); i = np.clip((m * (W, H)).astype(int), 0, (W - 1, H - 1)); c = px[i[:, 1], i[:, 0], :3]; r, v, b = c.T
    # cabelo e braços se mexem: não escondem nada
    azul = (b > r * 1.30) & (v > r * 1.2) & (v > .10); pelo = ~azul & (c.max(1) - c.min(1) < .10) & (c.mean(1) < .30) & (C[:, 2] > 1.0); manga = ~azul & (np.abs(C[:, 0]) > .15) & (C[:, 2] < 1.45); fica = np.where(~pelo & ~manga)[0]; arv = BVHTree.FromPolygons(P.tolist(), [F[k] for k in fica]); alvo = np.where(azul & (C[:, 2] > 1.0) & (C[:, 2] < 1.52))[0]; L = []
    dirs = [Vector((math.cos(e) * math.sin(a), math.cos(e) * math.cos(a), math.sin(e))) for a in np.radians(np.arange(0, 360, 20)) for e in (-.45, -.1, .25)]
    for k in alvo:
        for d in dirs:
            if d.dot(Vector(N[k])) > -.12: continue
            if arv.ray_cast(Vector(C[k]) + d * .0015, d)[0] is None: L.append(k); break
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify(); novos = {}; faces = [bm.faces[k] for k in L]
    for f in faces:
        vs = []
        for q in reversed(f.loops):
            w = q.vert
            if w not in novos:
                n = sum((g.normal for g in w.link_faces if g in faces_set(faces)), Vector()); n = n.normalized() if n.length > 1e-6 else f.normal; x = bm.verts.new(w.co - n * .0009); novos[w] = x
                for g, y in w[dl].items(): x[dl][g] = y
            vs.append((novos[w], q[ul].uv.copy()))
        g = bm.faces.new([x for x, _ in vs]); g.smooth = True
        for q, (_, u) in zip(g.loops, vs): q[ul].uv = u
    # sem traço: o contorno do avesso, do forro e das cópias riscava a capa de preto
    q = np.array([w.co[:] for f in faces for w in f.verts] + [x.co[:] for x in novos.values()]); SEM.append(q); vz = np.array([w.normal[:] for w in me.vertices]); d = P[:, :2] - (0, .02); teal = np.unique(np.concatenate([F[k] for k in alvo])); SEM.append(P[teal][(vz[teal, :2] * d[teal]).sum(1) < .15 * np.linalg.norm(d[teal], axis=1)]); SEM.append(FORRO[-1])
    bm.to_mesh(me); bm.free(); me.update(); print('[traje] avesso da capa:', len(L), 'faces de', len(alvo))


_conj = {}
SEM, FORRO = [], []


def faces_set(faces):
    if id(faces) not in _conj: _conj.clear(); _conj[id(faces)] = set(faces)
    return _conj[id(faces)]


def mecha_branca(o, px, texels):
    """A mecha branca acabava num corte reto no ombro: a ponta escurece até virar o resto do cabelo."""
    T = texels(.09, 1.47, .06, .035, 2.); y, x = T[:, 0].astype(int), T[:, 1].astype(int); c = px[y, x, :3]; claro = (c.min(1) > .33) & (c.max(1) - c.min(1) < .16) & (T[:, 2] + .09 > .03); z = T[:, 3] + 1.47; onda = .010 * np.sin((T[:, 2] + .09) * 420); w = (suave(1.515, 1.455, z + onda) * claro)[:, None]
    px[y, x, :3] = c * (1 - w) + (c * .16 + (.012, .012, .016)) * w; print('[traje] mecha branca:', int(claro.sum()), 'pontos claros, z', np.round(np.percentile(z[claro], (0, 50, 100)), 3) if claro.any() else ''); return px


def saia_dentro(o):
    """O avesso da saia da Matinta ficava rente ao lado de fora e o atravessava quando a perna recuava: recua para dentro."""
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); N = np.array([v.normal[:] for v in me.vertices]); d = P[:, :2] - (0, .02); r = np.maximum(np.linalg.norm(d, axis=1), 1e-6); fora = (N[:, :2] * d).sum(1) / r
    barra = .345; k = suave(-.2, -.5, fora) * suave(.10, .125, r) * suave(barra + .010, barra + .055, P[:, 2]) * suave(.96, .88, P[:, 2]) * (r < .27); P[:, :2] -= d / r[:, None] * (.014 * k)[:, None]
    me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.update(); print('[traje] avesso da saia', int((k > .5).sum()), 'vértices')


def sem_traco(P):
    """Quais vértices não levam contorno (posições guardadas por avesso)."""
    if not SEM: return np.zeros(len(P), bool)
    q = set(map(tuple, np.round(np.concatenate(SEM), 5).tolist())); return np.array([tuple(x) in q for x in np.round(P, 5).tolist()])


def mecha_lado(o, px):
    """A mecha direita da Matinta caía na frente do rosto e, de perfil, só sobrava uma janela com a orelha: vai para o lado e emoldura."""
    me = o.data; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); vi = np.array([l.vertex_index for l in me.loops]); i = np.clip((uv * (W, H)).astype(int), 0, (W - 1, H - 1)); c = px[i[:, 1], i[:, 0], :3]; n = len(P)
    pelo = np.bincount(vi, ((c.sum(1) < .62) & (c.max(1) - c.min(1) < .10)).astype(float), n) / np.maximum(np.bincount(vi, minlength=n), 1); e = np.array([k.vertices[:] for k in me.edges]); gr = np.maximum(np.bincount(e.ravel(), minlength=n), 1); m = pelo
    for _ in range(3): m = np.maximum(m * .5 + .5 * (np.bincount(e[:, 0], m[e[:, 1]], n) + np.bincount(e[:, 1], m[e[:, 0]], n)) / gr, pelo * .9)
    az = np.degrees(np.arctan2(-P[:, 0], -P[:, 1])); r = np.hypot(P[:, 0], P[:, 1]); a = 32 * suave(1, 14, az) * suave(94, 50, az) * suave(1.655, 1.560, P[:, 2]) * suave(1.29, 1.42, P[:, 2]) * suave(.25, .6, m) * (r > .098); z = np.radians(az + a); k = a > .1; P[k, 0] = -np.sin(z[k]) * r[k]; P[k, 1] = -np.cos(z[k]) * r[k]
    me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.update(); print('[traje] mecha para o lado', int((a > 5).sum()), 'vértices')


def miolo(o, px, cab):
    """A costura do cabelo do Jorge tem frestas por onde o céu aparecia em pontinhos: um miolo escuro, logo abaixo da superfície, fecha todas."""
    me = o.data; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); vi = np.array([l.vertex_index for l in me.loops]); i = np.clip((uv * (W, H)).astype(int), 0, (W - 1, H - 1)); luz = px[i[:, 1], i[:, 0], :3].sum(1)
    alto = P[:, 2] > cab.z + .02; q = np.where(alto & (np.abs(P[:, 0]) < .13))[0]; c = np.array((0, np.median(P[q, 1]), P[q, 2].max() - .115)); V = P[q] - c; r = np.linalg.norm(V, axis=1); V /= r[:, None]; escuro = np.where((luz < .16) & alto[vi] & (P[vi, 1] > 0))[0]; base = uv[escuro[len(escuro) // 2]]
    M, N = 12, 28; g = next(k.index for k in o.vertex_groups if k.name == 'Head'); bm = bmesh.new(); bm.from_mesh(me); ul = bm.loops.layers.uv.active; dl = bm.verts.layers.deform.verify(); G = []; menor = 9
    for a in np.linspace(.02, 1.62, M):
        linha = []
        for b in np.arange(N) * 2 * math.pi / N:
            d = np.array((math.sin(a) * math.cos(b), math.sin(a) * math.sin(b), math.cos(a))); k = V @ d > .955; x = (float(r[k].min()) if k.any() else .07) * .955 - .003; menor = min(menor, x); v = bm.verts.new(c + d * x); v[dl][g] = 1; linha.append(v)
        G.append(linha)
    for a in range(M - 1):
        for b in range(N):
            for t in ((G[a][b], G[a + 1][b], G[a + 1][(b + 1) % N]), (G[a][b], G[a + 1][(b + 1) % N], G[a][(b + 1) % N])):
                f = bm.faces.new(t); f.smooth = True
                for l in f.loops: l[ul].uv = base
    bm.to_mesh(me); bm.free(); me.update(); print('[traje] miolo do cabelo em', c.round(3), 'raio menor', round(menor, 3), 'cor', px[int(base[1] * H), int(base[0] * W), :3].round(2))


def nuca(o, px, sg=.0035):
    """A nuca do Jorge trazia uma ranhura escura de orelha a orelha: a malha alisa ali e a pintura perde só o risco fino, não a sombra."""
    me = o.data; H, W = px.shape[:2]; P = np.array([v.co[:] for v in me.vertices]); uv = np.array([l.uv[:] for l in me.uv_layers[0].data]); me.calc_loop_triangles(); T = np.array([t.loops[:] for t in me.loop_triangles]); TV = np.array([t.vertices[:] for t in me.loop_triangles]); C = P[TV].mean(1)
    perto = np.where((C[:, 1] > .012) & (C[:, 2] > 1.64) & (C[:, 2] < 1.80) & (np.abs(C[:, 0]) < .088))[0]; L = []
    for t in perto:
        a, b, c = uv[T[t]] * (W, H) - .5; lo = np.floor(np.minimum(np.minimum(a, b), c)).astype(int) - 1; hi = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1; d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9: continue
        X, Y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1)); w1 = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; w2 = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d; w0 = 1 - w1 - w2; k = (w0 > -.1) & (w1 > -.1) & (w2 > -.1)
        q = w0[k, None] * P[TV[t, 0]] + w1[k, None] * P[TV[t, 1]] + w2[k, None] * P[TV[t, 2]]; L.append(np.column_stack([np.clip(Y[k], 0, H - 1), np.clip(X[k], 0, W - 1), np.arctan2(q[:, 0], q[:, 1] + .01), q[:, 2]]))
    L = np.concatenate(L); y, x = L[:, 0].astype(int), L[:, 1].astype(int); c = px[y, x, :3]; pele = (c[:, 0] > c[:, 1] * 1.25) & (c[:, 0] > c[:, 2] * 1.35) & (c.sum(1) > .30)
    na, dz = 40, .0025; ia = np.clip(((L[:, 2] + 1.6) / 3.2 * na).astype(int), 0, na - 1); iz = ((L[:, 3] - 1.64) / dz).astype(int); nz = iz.max() + 1; S = np.zeros((na, nz)); N = np.zeros((na, nz)); np.add.at(S, (ia[pele], iz[pele]), c[pele].sum(1)); np.add.at(N, (ia[pele], iz[pele]), 1); M = np.where(N > 3, S / np.maximum(N, 1), np.nan); r = 6
    def janela(A, f): B = np.pad(A, ((0, 0), (r, r)), constant_values=np.nan); return f(np.stack([B[:, i:i + nz] for i in range(2 * r + 1)]), axis=0)
    # onde está o risco em cada ângulo; ali a cor passa a ser a da pele de cima e de baixo dele
    import warnings; warnings.simplefilter('ignore'); F = janela(janela(M, np.nanmax), np.nanmin); G = np.where(np.isfinite(M) & np.isfinite(F), F / M, 1); zc = 1.64 + (np.arange(nz) + .5) * dz; topo = np.array([zc[k].max() if (k := np.isfinite(m_)).any() else 1.64 for m_ in M]); Gz = np.where((zc[None] > 1.672) & (zc[None] < topo[:, None] - .016), G, 1)
    tem = Gz.max(1) > 1.06; zl = np.where(tem, zc[Gz.argmax(1)], np.nan); zl = np.array([np.nanmedian(zl[max(0, i - 2):i + 3]) for i in range(na)]); zl = np.interp(np.arange(na), np.where(np.isfinite(zl))[0], zl[np.isfinite(zl)]); an = (L[:, 2] + 1.6) / 3.2 * na - .5; dl = L[:, 3] - np.interp(an, np.arange(na), zl)
    def media(lo, hi):
        R = np.zeros((na, 3))
        for i in range(na): k = pele & (np.abs(an - i) < 1.6) & (dl > lo) & (dl < hi); R[i] = np.median(c[k], axis=0) if k.sum() > 20 else np.nan
        for j in range(3): k = np.isfinite(R[:, j]); R[:, j] = np.interp(np.arange(na), np.where(k)[0], R[k, j]); R[:, j] = np.convolve(np.pad(R[:, j], 2, 'edge'), np.ones(5) / 5, 'valid')
        return np.stack([np.interp(an, np.arange(na), R[:, j]) for j in range(3)], 1)
    baixo, alto = media(-.018, -.009), media(.009, .018); t = np.clip((dl + .011) / .022, 0, 1)[:, None]; w = (suave(.013, .008, np.abs(dl)) * ((c[:, 0] > c[:, 2] * 1.15)))[:, None]; m = w[:, 0] > .01; px[y[m], x[m], :3] = (c * (1 - w) + (baixo * (1 - t) + alto * t) * w)[m]; g = np.array([zl.min(), zl.max()])
    # a ranhura da malha
    _, u = np.unique(np.round(P, 5), axis=0, return_inverse=True); u = u.ravel(); n = u.max() + 1; Q = np.zeros((n, 3)); Q[u] = P; e = np.array([u[list(k.vertices)] for k in me.edges]); e = e[e[:, 0] != e[:, 1]]; gr = np.maximum(np.bincount(e[:, 0], minlength=n) + np.bincount(e[:, 1], minlength=n), 1)
    f = suave(1.668, 1.686, Q[:, 2]) * suave(1.765, 1.735, Q[:, 2]) * suave(.015, .035, Q[:, 1]) * suave(.086, .076, np.abs(Q[:, 0])); Q0 = Q.copy()
    for _ in range(30): V = np.stack([np.bincount(e[:, 0], Q[e[:, 1], k], n) + np.bincount(e[:, 1], Q[e[:, 0], k], n) for k in range(3)], 1) / gr[:, None]; Q += (V - Q) * (.5 * f)[:, None]
    nv = np.zeros((n, 3)); np.add.at(nv, u, np.array([v.normal[:] for v in me.vertices])); nv /= np.linalg.norm(nv, axis=1)[:, None] + 1e-9; Q = Q0 + nv * np.clip(((Q - Q0) * nv).sum(1), -.005, .009)[:, None]
    me.vertices.foreach_set('co', Q[u].astype(np.float32).ravel()); me.update(); print('[traje] nuca: texels', int(m.sum()), 'risco entre', g.round(3), 'malha até', round(float(np.linalg.norm(Q - Q0, axis=1).max() * 1000), 1), 'mm'); return px


def coroa(o):
    """O cabelo do Justino acabava aberto debaixo do chapéu, como um copo: a borda encosta no crânio e some nele."""
    me = o.data; P = np.array([v.co[:] for v in me.vertices]); L = pedacos(me); topo = P[:, 2].max()
    pelo = max((k for k in L if P[k, 2].min() > 1.40 and P[k, 2].max() < topo - .06 and np.ptp(P[k, 0]) > .15), key=len); cab = set(max(L, key=len).tolist()); T = [f.vertices[:] for f in me.polygons if f.vertices[0] in cab]
    from mathutils.bvhtree import BVHTree
    arv = BVHTree.FromPolygons(P.tolist(), T); z = P[pelo, 2]; c = np.array((0, P[pelo, 1].mean(), 0)); n = 0; ne = np.array([v.normal[:] for v in me.vertices])
    fim = np.array([z[np.abs(np.arctan2(P[pelo, 0], P[pelo, 1] - c[1]) - a) < .30].max() for a in np.arctan2(P[pelo, 0], P[pelo, 1] - c[1])])
    for i, k, f in zip(range(len(pelo)), pelo, fim):
        w = float(suave(f - .034, f - .004, P[k, 2]))
        if w <= 0: continue
        q, m, _, _ = arv.find_nearest(Vector(P[k])); alvo = np.array(q) + np.array(m) * (.0015 if w < .97 else -.0015); P[k] += (alvo - P[k]) * w; n += 1
    me.vertices.foreach_set('co', P.astype(np.float32).ravel()); me.update(); print('[traje] coroa do cabelo', n, 'de', len(pelo))
