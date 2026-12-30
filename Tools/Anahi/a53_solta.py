"""a53s: o cabelo solto da Anahí, do modelo Meshy do dono (Art/Meshy/anahi_cabelo, 29/12/2026). Assenta o modelo na cabeça dela, afasta-o da roupa, separa as mechas e dá a
cada uma os ossos em cadeia que o jogo balança (as mesmas 20 cadeias de a53_mechas.py, que fazia o cabelo anterior e fica como receita dele). Lê a40.blend; sai a53.blend e a53.json.
O modelo é uma casca com três partes. As mechas dele se separam pela altura: subindo da ponta, uma mecha é tudo o que ainda não encontrou outra mais comprida (a sela)."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, an_campo as AC, bpy, json, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
t0 = time.time()
def diz(*a): print('[a53s]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
sv = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
SAI = __import__('os').environ.get('ANAHI_OUT', A.OUT)      # ANAHI_OUT: grava em outra pasta, para provar sem mexer no que vale
bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a40.blend'); O = bpy.data.objects; arm = O['Anahi']
def bvh(objs):
    P, F, n = [], [], 0
    for o in objs: x = U.co(O[o]); P.append(x); F.append(U.tris(O[o])[0] + n); n += len(x)
    P, F = np.vstack(P), np.vstack(F); return BVHTree.FromPolygons(P.tolist(), F.tolist()), P, F
vestida, PV, FV = bvh(['Anahi_Corpo', 'Anahi_Camisa', 'Anahi_Calca', 'Anahi_Rosto'])
def afasta(p, folga, olha=None):
    """olha: para onde o dorso da mecha olha ali. A barra da camisa e a boca das mangas têm uma aba virada para dentro: um ponto solto no ar atrás delas tinha a aba
    como face mais próxima, era dado como dentro da roupa e puxado até ela (a mecha do ombro ia parar ao lado da cintura, e as pontas das costas iam para baixo da
    barra). Dentro só vale se, saindo pelo dorso, o ponto fura o pano de dentro para fora; e, se a face mais próxima é a aba, sai por onde o dorso aponta"""
    for _ in range(4):
        q, nn, _, d = vestida.find_nearest(Vector(p)); q, nn = np.array(q), np.array(nn); s = (p - q) @ nn; dd = d if s >= 0 else -d
        if dd < 0 and olha is not None:
            h, hn, _, _ = vestida.ray_cast(Vector(p), Vector(olha), .06)
            if h is None or np.array(hn) @ olha <= 0: dd = d
            elif nn @ olha < -.3: p = np.array(h) + olha * folga; continue
        if dd >= folga: break
        v = (p - q) / d if d > 1e-5 and dd >= 0 else (nn if d <= 1e-5 else (q - p) / d); p = p + v * (folga - dd)
    return p
FONTE = A.RAIZ + '/Art/Meshy/anahi_cabelo/cabelo'
# ================= assentar: medidas da cabeça dela (o modelo tem 1 m de altura, o topo em 0,5)
EX, EY, EZ, TOPO, Y0 = .585, .585, .575, 1.707, .022; CORTE, PONTA, PONTA_F = 1.42, .905, 1.075      # do ombro para baixo estica até a ponta; as duas mechas da frente acabam no peito
ja = set(O); bpy.ops.import_scene.fbx(filepath=FONTE + '.fbx'); o = [x for x in O if x not in ja and x.type == 'MESH'][0]; me = o.data
M = np.array(o.matrix_world); X = U.co(o) @ M[:3, :3].T + M[:3, 3]; o.parent = None; o.matrix_world = np.eye(4).tolist(); me.vertices.foreach_set('co', X.astype(np.float32).ravel())
im = bpy.data.images.load(FONTE + '.png'); wi, hi = im.size; px = np.empty(wi * hi * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(hi, wi, 4)[:, :, :3].mean(2)
uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2) % 1; lu = px[(uv[:, 1] * (hi - 1)).astype(int), (uv[:, 0] * (wi - 1)).astype(int)]
me.uv_layers.new(name='lu').data.foreach_set('uv', np.repeat(lu, 2)); import bmesh; bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
bmesh.ops.join_triangles(bm, faces=bm.faces, cmp_seam=False, cmp_sharp=False, cmp_uvs=False, cmp_vcols=False, cmp_materials=False, angle_face_threshold=.9, angle_shape_threshold=1.2); bm.to_mesh(me)
if me.has_custom_normals: bpy.context.view_layer.objects.active = o; bpy.ops.mesh.customdata_custom_splitnormals_clear()
sb = o.modifiers.new('s', 'SUBSURF'); sb.levels = sb.render_levels = 1; sb.uv_smooth = 'NONE'; ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); ev.calc_loop_triangles()
X = np.array([v.co[:] for v in ev.vertices]); F = np.array([t.vertices[:] for t in ev.loop_triangles]); n = len(X); q = np.empty(len(ev.loops) * 2, np.float32); ev.uv_layers['lu'].data.foreach_get('uv', q); lv = np.empty(len(ev.loops), int); ev.loops.foreach_get('vertex_index', lv)
LU = np.bincount(lv, q[0::2], n) / np.maximum(np.bincount(lv, minlength=n), 1); [bpy.data.objects.remove(x) for x in set(O) - ja]; diz('modelo: %d vértices, %d triângulos' % (n, len(F)))
E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]
lap = lambda Y: np.stack([np.bincount(E[:, 0], Y[E[:, 1], a], n) + np.bincount(E[:, 1], Y[E[:, 0], a], n) for a in range(Y.shape[1])], 1) / gr
viz_ = [[] for _ in range(n)]; [(viz_[a].append(b), viz_[b].append(a)) for a, b in E.tolist()]
parte = -np.ones(n, int); np_ = 0
for a in range(n):
    if parte[a] >= 0: continue
    pilha = [a]; parte[a] = np_
    while pilha:
        for w in viz_[pilha.pop()]:
            if parte[w] < 0: parte[w] = np_; pilha.append(w)
    np_ += 1
Z = (X[:, 2] - .5) * EZ + TOPO; fim = TOPO - EZ; frente = np.isin(parte, [p for p in range(np_) if X[parte == p, 1].mean() < -.12 and (parte == p).sum() < n / 3]); assert np_ >= 3 and frente.any()
Z = np.where(Z < CORTE, CORTE - (CORTE - Z) * (CORTE - np.where(frente, PONTA_F, PONTA)) / (CORTE - fim), Z); X = np.stack([X[:, 0] * EX, X[:, 1] * EY + Y0, Z], 1)
# o canto de fora dos olhos fica à vista: a têmpora abre um pouco para o lado
ab = sv(X[:, 2], 1.500, 1.530) * (1 - sv(X[:, 2], 1.555, 1.600)) * (1 - sv(X[:, 1], -.085, -.045)); X[:, 0] += np.sign(X[:, 0]) * .006 * ab * sv(np.abs(X[:, 0]), .030, .060)
# ================= as mechas
pai = -np.ones(n, int); tip, mem, MEC, MAIOR = {}, {}, [], {}
def acha(a):
    while pai[a] != a: pai[a] = pai[pai[a]]; a = pai[a]
    return a
for v in np.argsort(X[:, 2]):
    r = sorted({acha(w) for w in viz_[v] if pai[w] >= 0}, key=lambda k: X[tip[k], 2]); pai[v] = v
    if not r: tip[v] = v; mem[v] = [v]; continue
    pai[v] = r[0]; mem[r[0]].append(v)
    if r[0] not in MAIOR and any(X[v, 2] - X[tip[k], 2] > .06 for k in r[1:]): MAIOR[r[0]] = (tip[r[0]], X[v, 2], np.array(mem[r[0]]))      # a mais comprida nunca entra em MEC, porque não há outra maior que a receba
    for k in r[1:]:
        if X[v, 2] - X[tip[k], 2] > .012: MEC.append((tip[k], X[v, 2], np.array(mem[k])))
        pai[k] = r[0]; mem[r[0]] += mem.pop(k)
MEC.sort(key=lambda m: -len(m[2])); diz('mechas: %d' % len(MEC)); [print('  mecha', X[t_].round(3), 'sela %.3f' % s_, len(v_), 'frente' if frente[t_] else '') for t_, s_, v_ in MEC]
def desce(vs, hs):
    """o meio da mecha em cada altura"""
    P = X[vs]; return np.stack([[np.average(P[:, a], weights=np.exp(-((P[:, 2] - h) / .008) ** 2) + 1e-9) for a in (0, 1)] + [h] for h in hs])
# fios finos: o modelo os traz com poucas dobras; o meio de cada um é alisado e a grossura fica
for t_, sela, vs in MEC:
    cp = sela - X[t_, 2]
    if len(vs) / max(cp, .01) > 2600 or cp < .05: continue
    hs = np.linspace(X[t_, 2], sela, 40); m_ = desce(vs, hs)[:, :2]; w_ = np.exp(-((hs[:, None] - hs[None]) / (.16 * cp)) ** 2); l_ = np.stack([np.sum(w_ * (hs[None] - hs[:, None]), 1), w_.sum(1)], 1)
    li = np.empty_like(m_)
    for i in range(40): A_ = np.stack([np.ones(40), hs - hs[i], (hs - hs[i]) ** 2], 1) * w_[i][:, None] ** .5; li[i] = np.linalg.lstsq(A_, m_ * w_[i][:, None] ** .5, rcond=None)[0][0]
    pr = sv(sela - X[vs, 2], 0, .3 * cp)
    for a in (0, 1): X[vs, a] += pr * np.interp(X[vs, 2], hs, li[:, a] - m_[:, a])
# as orelhas ficam cobertas dos dois lados, só o lóbulo aparece (pedido do dono, 29/12/2026; antes o lado direito a mostrava inteira e parecia faltar cabelo), e o cabelo
# ao lado do pescoço vem 2 cm para a frente, para não deixar um vão entre ele e as mechas do peito
pele, _, _ = bvh(['Anahi_Rosto', 'Anahi_Corpo'])
X[:, 1] -= .022 * ~frente * sv(X[:, 2], 1.300, 1.400) * (1 - sv(X[:, 2], 1.500, 1.560)) * sv(np.abs(X[:, 0]), .035, .070) * sv(X[:, 1], -.045, -.005) * (1 - sv(X[:, 1], .060, .120))
# do rosto: franja, têmpora e mechas da frente ficam a 7,5 mm da pele. É a folga que deixa a franja balançar 3,4 graus sem entrar no rosto (HairChains, _faceLimit)
perto_ = np.nonzero((X[:, 2] > 1.455) & (X[:, 2] < 1.600) & ((X[:, 1] < np.where(X[:, 0] > 0, -.030, -.052)) | (frente & (X[:, 1] < -.015))))[0]; dr_ = X * [1, 1, 0] - [0, -.012, 0]; dr_ /= np.maximum(np.linalg.norm(dr_, axis=1), 1e-9)[:, None]
for volta in range(6):
    T0 = np.zeros((n, 1))
    for i in perto_:
        q, nn, _, d_ = pele.find_nearest(Vector(X[i])); s_ = d_ if (Vector(X[i]) - q).dot(nn) >= 0 else -d_; T0[i] = max(0, (.0075 if X[i, 1] < -.060 else .0045) - s_)
    if T0.max() < .0008: break
    T_ = T0.copy()
    for _ in range(24): T_ = np.maximum(T0, lap(T_))
    for _ in range(4): T_ = .5 * T_ + .5 * lap(T_)
    X += dr_ * T_ * (sv(X[:, 2], 1.440, 1.470) * (1 - sv(X[:, 2], 1.600, 1.630)))[:, None]
diz('rosto: o pior ponto ainda pede %.1f mm (%d voltas)' % (T0.max() * 1000, volta + 1))
# por trás dos braços o cabelo tem a largura do anterior (12,5 cm de cada lado): com 15 cm a mecha de fora encostava no braço e dava um tranco a cada respiração
ax_ = np.abs(X[:, 0]); X[:, 0] += ~frente * (1 - sv(X[:, 2], 1.385, 1.480)) * np.sign(X[:, 0]) * -.55 * np.maximum(ax_ - .095, 0)
# a roupa e o corpo empurram o cabelo para fora em fatias: cada altura de cada gomo anda inteira, e a mecha não se amassa
def falta(p, dr):
    h, hn, _, d_ = vestida.ray_cast(Vector(p), Vector(dr), .07)
    if h is not None and np.array(hn) @ dr > 0 and abs(h[0]) < .155: return d_ + .007
    q, nn, _, d_ = vestida.find_nearest(Vector(p)); return .007 - d_ if d_ < .007 and abs(q[0]) < .155 else 0.
GZ = np.arange(.86, 1.50, .012); GA = np.linspace(-2.4, 2.4, 41)
for volta in range(5):
    ang = np.arctan2(X[:, 0], X[:, 1] + .005); maior = 0
    for quais, dr_ in ((np.nonzero(~frente & (X[:, 2] < 1.50))[0], None), (np.nonzero(frente & (X[:, 0] > 0) & (X[:, 2] < 1.44))[0], [.20, -1, 0]), (np.nonzero(frente & (X[:, 0] < 0) & (X[:, 2] < 1.44))[0], [-.20, -1, 0])):
        D = np.tile(np.array(dr_, float) / np.linalg.norm(dr_), (len(quais), 1)) if dr_ else np.stack([.30 * np.sin(ang[quais]), np.ones(len(quais)), np.zeros(len(quais))], 1) / np.sqrt(1 + .09 * np.sin(ang[quais]) ** 2)[:, None]      # para trás, não para os lados: o cabelo cai por trás dos ombros
        fa = np.array([falta(X[i], D[j]) for j, i in enumerate(quais)]); maior = max(maior, fa.max()); T_ = np.zeros((len(GZ), len(GA))); iz = np.clip(((X[quais, 2] - GZ[0]) / .012).round().astype(int), 0, len(GZ) - 1); ia = np.zeros(len(quais), int) if dr_ else np.clip(((ang[quais] - GA[0]) / (GA[1] - GA[0])).round().astype(int), 0, len(GA) - 1)
        np.maximum.at(T_, (iz, ia), fa)
        if dr_: T_[:] = T_[:, :1]
        T0 = T_
        for _ in range(20): B_ = np.pad(T_, 1, 'edge'); T_ = np.maximum(T0, .25 * (B_[2:, 1:-1] + B_[:-2, 1:-1] + B_[1:-1, 2:] + B_[1:-1, :-2]))
        for _ in range(3): B_ = np.pad(T_, 1, 'edge'); T_ = .5 * T_ + .125 * (B_[2:, 1:-1] + B_[:-2, 1:-1] + B_[1:-1, 2:] + B_[1:-1, :-2])
        fz = np.clip((X[quais, 2] - GZ[0]) / .012, 0, len(GZ) - 1.001); fa_ = np.zeros(len(quais)) if dr_ else np.clip((ang[quais] - GA[0]) / (GA[1] - GA[0]), 0, len(GA) - 1.001); i0, j0 = fz.astype(int), fa_.astype(int); u_, v_ = fz - i0, fa_ - j0
        X[quais] += D * (1 - sv(X[quais, 2], *((1.385, 1.440) if dr_ else (1.360, 1.500))))[:, None] * ((1 - u_) * (1 - v_) * T_[i0, j0] + u_ * (1 - v_) * T_[i0 + 1, j0] + (1 - u_) * v_ * T_[i0, j0 + 1] + u_ * v_ * T_[i0 + 1, j0 + 1])[:, None]
    diz('roupa: o pior ponto pedia %.1f mm' % (maior * 1000))
    if maior < .002: break
# as mechas da frente contornavam o busto e se fechavam por baixo dele, iguais dos dois lados: pareciam duras. Do ponto mais alto para baixo caem soltas, cada lado de um jeito
for sg, ab, fr_ in ((1, .026, .040), (-1, .009, .030)):
    v = np.nonzero(frente & (X[:, 0] * sg > 0))[0]; c_ = np.clip((1.240 - X[v, 2]) / .142, 0, 1.1) ** 1.35; X[v, 0] += sg * ab * c_; X[v, 1] -= fr_ * c_
# as mechas de trás do modelo são tubos (a do meio chega à ponta com 17 mm por 10): ao dobrar, viravam um gomo redondo. Afila e achata cada uma em volta do próprio eixo
ja_ = {m[0] for m in MEC}
for t_, sela, vs in MEC + [m for m in MAIOR.values() if m[0] not in ja_]:
    if frente[t_] or X[t_, 2] > 1.20 or X[t_, 1] < 0 or len(vs) < 60: continue
    vs = np.asarray(vs); zp = X[vs, 2].min(); H = np.arange(zp, sela + .006, .006); eixo = []; meia = []
    for h in H:
        w = np.exp(-((X[vs, 2] - h) / .007) ** 2); m = (X[vs, :2] * w[:, None]).sum(0) / w.sum(); k = np.abs(X[vs, 2] - h) < .008; eixo.append(m); meia.append(np.abs(X[vs[k], :2] - m).max(0) if k.any() else [.001, .001])
    eixo, meia = np.array(eixo), np.maximum(np.array(meia), 1e-4); sobe = (H - zp)[:, None]; k = np.minimum(1, (np.array([[.0016, .0013]]) + sobe * [[.17, .085]]) / meia); k = 1 - (1 - k) * (1 - sv(H, sela - .06, sela))[:, None]
    for _ in range(4): k[1:-1] = .5 * k[1:-1] + .25 * (k[:-2] + k[2:])
    # e tira o gancho da ponta: a mecha segue reta no rumo que trazia
    if sela - zp > .12: h0 = zp + min(.15, .7 * (sela - zp)); x0, x1 = np.interp([h0, h0 + .05], H, eixo[:, 0]); reto = x0 + np.clip((x1 - x0) / .05, -.05, .05) * (X[vs, 2] - h0); X[vs, 0] += (reto - np.interp(X[vs, 2], H, eixo[:, 0])) * (1 - sv(X[vs, 2], h0 - .05, h0)); eixo[:, 0] += (x0 + np.clip((x1 - x0) / .05, -.05, .05) * (H - h0) - eixo[:, 0]) * (1 - sv(H, h0 - .05, h0))
    if len(vs) < 150: continue                          # os fios já são finos
    for j in (0, 1): c = np.interp(X[vs, 2], H, eixo[:, j]); X[vs, j] = c + (X[vs, j] - c) * np.interp(X[vs, 2], H, k[:, j])
# ================= cadeias
cad = []; NOM = ['CostasD4', 'CostasD3', 'CostasD2', 'CostasD1', 'CostasM', 'CostasE1', 'CostasE2', 'CostasE3', 'CostasE4']; TK = np.linspace(-.92, .92, 9); ZR = 1.495; NB, CRESCE = 11, 1.09
az = np.arctan2(X[:, 0], X[:, 1] + .005); casca = ~frente & (X[:, 1] > -.045) & (X[:, 2] < 1.56); hz = np.arange(.90, 1.56, .02); fm = np.array([np.quantile(np.abs(az[casca & (np.abs(X[:, 2] - h) < .02)]), .97) if (casca & (np.abs(X[:, 2] - h) < .02)).sum() > 20 else np.nan for h in hz]); fm = np.interp(hz, hz[~np.isnan(fm)], fm[~np.isnan(fm)]); fm = np.convolve(np.pad(fm, 2, 'edge'), np.ones(5) / 5, 'valid'); tt = az / np.interp(X[:, 2], hz, fm); pontas = []
for ci, (t, nome) in enumerate(zip(TK, NOM)):
    perto_ = casca & (np.abs(tt - t) < .13); zp = np.quantile(X[perto_, 2], .002) + .006; hs = ZR - (ZR - zp) * np.r_[0, np.cumsum(CRESCE ** np.arange(NB))] / (CRESCE ** np.arange(NB)).sum(); J = []
    for h in hs: w = casca * np.exp(-((X[:, 2] - h) / .012) ** 2 - ((tt - t) / .10) ** 2); J.append([(X[:, 0] * w).sum() / w.sum(), (X[:, 1] * w).sum() / w.sum(), h])
    J = np.array(J)
    for _ in range(3): J[1:-1, :2] = .5 * J[1:-1, :2] + .25 * (J[:-2, :2] + J[2:, :2])
    cad.append(dict(nome=nome, lugar='nuca' if abs(t) < .3 else 'costas', J=J, raios=np.linspace(.014, .006, NB + 1), rig=(.30, .11))); pontas.append(zp)
def linha(nome, P, nb, r0, r1, lugar, rig):
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; J = np.stack([np.interp(np.linspace(0, s[-1], nb + 1), s, P[:, j]) for j in range(3)], 1); cad.append(dict(nome=nome, lugar=lugar, J=J, raios=np.linspace(r0, r1, nb + 1), rig=rig))
QUEM = {}                                              # ponta da mecha -> cadeia que a leva inteira
lad = lambda x: 'E' if x > 0 else 'D'
for l, sg in (('E', 1), ('D', -1)):
    v = np.nonzero(frente & (X[:, 0] * sg > 0))[0]; linha('Frente' + l, desce(v, np.linspace(1.540, X[v, 2].min() + .004, 40)), 7, .007, .0045, 'mecha', (.21, .0))
fios = {l: max((m for m in MEC if X[m[0], 1] < -.09 and 1.10 < X[m[0], 2] < 1.40 and lad(X[m[0], 0]) == l), key=lambda m: len(m[2])) for l in 'ED'}
for l in 'ED': m = fios[l]; QUEM[m[0]] = 'Fio' + l; linha('Fio' + l, desce(m[2], np.linspace(min(1.530, m[1] - .004), X[m[0], 2] + .004, 40)), 6, .0045, .003, 'mecha', (.15, .0))
fr = sorted([m for m in MEC if X[m[0], 1] < -.080 and 1.50 < X[m[0], 2] < 1.575], key=lambda m: X[m[0], 0]); capa = BVHTree.FromPolygons(X.tolist(), F.tolist()); diz('pontas da franja', [X[m[0]].round(3).tolist() for m in fr])
alvos = [-.060, -.024, .009, .032, .060]; XF = []
for i, a in enumerate(alvos):
    m = min(fr, key=lambda m: abs(X[m[0], 0] - a) + (0 if abs(X[m[0], 0] - a) < .02 else 1)); zp = X[m[0], 2] + .002; J = []
    for h in np.linspace(1.612, zp, 3):
        q = capa.ray_cast(Vector((a * float(np.interp(h, [zp, 1.612], [1, .80])), -.5, h)), Vector((0, 1, 0)), 1)[0]; J.append(np.array(q) + [0, .002, 0] if q is not None and q[1] < -.085 else [a, X[m[0], 1], h])
    J = np.array(J, float); J[2] = X[m[0]] + [0, .001, .002]; J[1] = .5 * J[1] + .25 * (J[0] + J[2]); XF.append(J[1, 0]); cad.append(dict(nome='Franja%d' % (i + 1), lugar='franja', J=J, raios=np.full(3, .004), rig=(.74, .46))); print('franja', i + 1, np.round(J, 3).tolist())
XF = np.array(XF); assert (np.diff(XF) > 0).all(), XF
for l in 'ED':
    m = max((m for m in MEC if X[m[0], 1] < -.055 and 1.40 < X[m[0], 2] < 1.505 and lad(X[m[0], 0]) == l), key=lambda m: len(m[2])); QUEM[m[0]] = 'Lateral' + l; P = desce(m[2], np.linspace(m[1] - .004, X[m[0], 2] + .003, 12)); q = P[0]; cima = np.array(capa.ray_cast(Vector((q[0], -.5, 1.612)), Vector((0, 1, 0)), 1)[0] or (q[0], q[1], 1.612)); linha('Lateral' + l, np.vstack([cima, P]), 3, .005, .005, 'lateral', (.50, .26)); print('lateral', l, np.round(cad[-1]['J'], 3).tolist())
IX = {c['nome']: i for i, c in enumerate(cad)}; ossos = []; pri = []
for c in cad: c['ossos'] = ['Cabelo%s_%d' % (c['nome'], i + 1) for i in range(len(c['J']) - 1)]; pri.append(len(ossos) + 1); ossos += c['ossos']
diz('cadeias %d, ossos %d; pontas de trás %s' % (len(cad), len(ossos), np.round(pontas, 3).tolist()))
# ================= pesos: coluna 0 é a cabeça
W = np.zeros((n, len(ossos) + 1), np.float32)
def ao_longo(c, s):
    m = len(cad[c]['ossos']); q = np.clip(s, 0, 1) * m - .5; i = np.floor(q).astype(int); f = q - i; f = f * f * (3 - 2 * f); return pri[c] + np.clip(i, 0, m - 1), pri[c] + np.clip(i + 1, 0, m - 1), f
def soma(v, c, s, p): a, b, f = ao_longo(c, s); np.add.at(W, (v, a), p * (1 - f)); np.add.at(W, (v, b), p * f)
def srel(c, h): J = cad[c]['J']; return np.interp(-h, -J[:, 2], np.linspace(0, 1, len(J)))
C = np.zeros((n, len(cad)))                             # quanto cada cadeia leva de cada vértice (a soma, no máximo 1; o resto é da cabeça)
v = np.nonzero(~frente)[0]; so = 1 - sv(X[v, 2], 1.455, 1.530); q = np.interp(np.clip(tt[v], -.92, .92), TK, np.arange(9)); i = np.clip(np.floor(q).astype(int), 0, 7); f = q - i; f = f * f * (3 - 2 * f); C[v, i] = (1 - f) * so; C[v, i + 1] = f * so
# a franja: a barra inteira se reparte entre os ossos vizinhos
v = np.nonzero(~frente & (X[:, 1] < -.070) & (np.abs(X[:, 0]) < .085) & (X[:, 2] > 1.49))[0]; so = (1 - sv(X[v, 2], 1.590, 1.630)) * (1 - sv(X[v, 1], -.085, -.070)) * (1 - sv(np.abs(X[v, 0]), .068, .082)); q = np.interp(X[v, 0], XF, np.arange(5)); i = np.clip(np.floor(q).astype(int), 0, 3); f = q - i; f = f * f * (3 - 2 * f); C[v] *= (1 - so)[:, None]; C[v, 9 + 4 + i] += (1 - f) * so; C[v, 9 + 4 + i + 1] += f * so
for l, sg in (('E', 1), ('D', -1)): v = np.nonzero(frente & (X[:, 0] * sg > 0))[0]; C[v] = 0; C[v, IX['Frente' + l]] = 1 - sv(X[v, 2], 1.515, 1.560)
# cada mecha solta vai inteira com uma cadeia só (ou com as duas entre as quais pende), a partir da sela para baixo
FINA = np.zeros(n); REL = np.zeros(n); destino = {}
for t_, sela, vs in MEC:
    P = X[t_]; cp = sela - P[2]; larg = len(vs) / max(cp, .01); a = np.zeros(len(cad)); g = QUEM.get(t_)
    if g is None and frente[t_]: a[IX['Frente' + lad(P[0])]] = .45; a[IX['Fio' + lad(P[0])]] = .55
    elif g: a[IX[g]] = 1
    elif P[1] < -.080 and P[2] > 1.505: q = np.clip(np.interp(P[0], XF, np.arange(5)), 0, 4); k = int(min(q, 3)); a[13 + k] = 1 - (q - k); a[14 + k] = q - k
    elif P[2] > 1.40 and P[1] > -.055: a[IX['Costas%s4' % lad(P[0])]] = .55      # os fios do alto e de trás da orelha: levados pela mecha da têmpora, que gira longe deles, subiam como um arame
    elif P[2] > 1.40: a[IX['Lateral' + lad(P[0])]] = 1
    else: q = float(np.interp(np.clip(np.median(tt[vs]), -.92, .92), TK, np.arange(9))); k = int(min(q, 7)); f = q - k; f = float(sv(f, .2, .8)); a[k] = 1 - f; a[k + 1] = f
    if P[1] > -.055 and not frente[t_]: a = a[None] * (1 - sv(X[vs, 2], *((1.480, 1.530) if P[2] > 1.40 else (1.455, 1.530))))[:, None]      # acima da nuca o fio é da cabeça, como o cabelo em volta: preso à cadeia, que gira a 1,495 m, o que nasce no alto subia como um arame
    solta = sv(sela - X[vs, 2], 0, min(.05, .7 * cp)); C[vs] = (1 - solta)[:, None] * C[vs] + solta[:, None] * a; destino[t_] = [cad[k]['nome'] for k in np.nonzero(np.atleast_2d(a).max(0) > .1)[0]]
    REL[vs] = np.maximum(REL[vs], sv(sela - X[vs, 2], .3 * cp, cp)); FINA[vs] = np.maximum(FINA[vs], (larg < 2600) * sv(sela - X[vs, 2], 0, .03))
print('destinos', {str(X[k].round(2).tolist()): d for k, d in destino.items()})
for _ in range(5): C = .5 * C + .5 * lap(C)
# a linha de juntas das mechas da frente passa pelo meio de cada mecha: feita com todas as da frente juntas, ficava até 15 mm ao lado, e a colisão segurava
# a linha fora da camisa enquanto a mecha de verdade afundava nela, no ombro (parada nova, 29/12/2026)
for c, q_ in enumerate(cad):
    if q_['lugar'] != 'mecha': continue
    J = q_['J']; d = np.zeros_like(J); dela = C[:, c] > .6
    for k in range(1, len(J)):
        v = np.nonzero(dela & (np.abs(X[:, 2] - J[k, 2]) < .012))[0]; d[k] = d[k - 1]
        if len(v) > 5: d[k, :2] = X[v, :2].mean(0) - J[k, :2]
    d[0] = .5 * d[1]; J += np.stack([np.r_[d[0, j], .25 * d[:-2, j] + .5 * d[1:-1, j] + .25 * d[2:, j], d[-1, j]] for j in range(3)], 1); print('meio da mecha', q_['nome'], 'mudou (mm)', np.round(np.linalg.norm(d, axis=1) * 1e3).astype(int).tolist())
for c in range(len(cad)): v = np.nonzero(C[:, c] > 1e-4)[0]; soma(v, c, srel(c, X[v, 2]), C[v, c])
W[:, 0] = np.clip(1 - W.sum(1), 0, 1)
for _ in range(3): W = .5 * W + .5 * lap(W)
# ================= o forro: o couro cabeludo pintado de cabelo, 1,2 mm acima da pele, para nenhuma fresta da risca mostrar pele
RX_, RF = U.co(O['Anahi_Rosto']), U.tris(O['Anahi_Rosto'])[0]; rn = np.zeros_like(RX_); fn = np.cross(RX_[RF[:, 1]] - RX_[RF[:, 0]], RX_[RF[:, 2]] - RX_[RF[:, 0]]); [np.add.at(rn, RF[:, j], fn) for j in range(3)]; rn /= np.maximum(np.linalg.norm(rn, axis=1), 1e-12)[:, None]
linha_ = np.interp(RX_[:, 1], [-.115, -.080, -.040, .0, .05], [1.628, 1.612, 1.590, 1.575, 1.545]); orelha = (np.abs(RX_[:, 0]) > .062) & (RX_[:, 1] > -.050) & (RX_[:, 1] < .045) & (RX_[:, 2] > 1.518); ok = (RX_[:, 2] > linha_) | orelha      # o alto da orelha também: pelas frestas entre as mechas aparecia uma lasca de pele
tapa = np.array([orelha[i] or ok[i] and capa.ray_cast(Vector(RX_[i] + rn[i] * .0005), Vector(rn[i]), .09)[0] is not None for i in range(len(RX_))]); ff = RF[ok[RF].all(1) & (tapa[RF].sum(1) >= 2)]; us, inv = np.unique(ff, return_inverse=True); ff = inv.reshape(-1, 3) + n
nc = n; X = np.vstack([X, RX_[us] + rn[us] * .0012]); F = np.vstack([F, ff]); n = len(X); W = np.vstack([W, np.eye(1, W.shape[1], dtype=np.float32).repeat(len(us), 0)]); LU = np.r_[LU, np.full(len(us), .10)]; FINA = np.r_[FINA, np.zeros(len(us))]; REL = np.r_[REL, np.zeros(len(us))]
E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]
c4 = np.sort(W, 1)[:, -4][:, None]; W = np.where(W >= c4, W, 0); W[W < .01] = 0; W /= W.sum(1)[:, None]; diz('pesos: até %d por vértice, %.0f%% com osso de cabelo; forro %d triângulos; total %d / %d' % ((W > 0).sum(1).max(), 100 * (W[:, 0] < .5).mean(), len(ff), n, len(F)))
# ================= malha, UV, normais e tinta
if 'Cabelo' in O: bpy.data.objects.remove(O['Cabelo'])
me = bpy.data.meshes.new('Anahi_Cabelo'); me.from_pydata(X.tolist(), [], F.tolist()); o = bpy.data.objects.new('Anahi_Cabelo', me); bpy.context.scene.collection.objects.link(o)
u = np.stack([np.arctan2(X[:, 0], X[:, 1] + .010) / (2 * np.pi), X[:, 2]], 1); L = u[F]; d = L[:, :, 0].max(1) - L[:, :, 0].min(1) > .5; k = L[d]; k[:, :, 0] = np.where(k[:, :, 0] < 0, k[:, :, 0] + 1, k[:, :, 0]); L[d] = k; me.uv_layers.new(name='UVMap').data.foreach_set('uv', L.ravel())
N = np.zeros_like(X); fn = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); [np.add.at(N, F[:, j], fn) for j in range(3)]; N /= np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]; S = N.copy()
for k_ in range(8): S = .5 * S + .5 * lap(S); S /= np.maximum(np.linalg.norm(S, axis=1), 1e-9)[:, None]
coroa = (X - [0., -.009, 1.558]) / np.square([.108, .134, .143]); coroa /= np.maximum(np.linalg.norm(coroa, axis=1), 1e-9)[:, None]
topo = sv(X[:, 2], 1.562, 1.615) * sv(np.sum(coroa * S, axis=1), -.1, .55); S += .72 * topo[:, None] * (coroa - S); S /= np.maximum(np.linalg.norm(S, axis=1), 1e-9)[:, None]      # no alto a luz é quase a de um ovo: o brilho corre numa faixa só, e o que sobra do relevo a recorta de mecha em mecha
curv = ((X - lap(X)) * N).sum(1) / .003
for _ in range(2): curv = .5 * curv + .5 * lap(curv[:, None])[:, 0]
crista = np.clip(.5 + curv * .7, 0, 1); crista += .6 * topo * (.5 - crista)
tudo = BVHTree.FromPolygons(np.vstack([X, U.co(O['Anahi_Rosto'])]).tolist(), np.vstack([F, U.tris(O['Anahi_Rosto'])[0] + n]).tolist()); rng = np.random.default_rng(3); D = rng.normal(size=(18, 3)); D /= np.linalg.norm(D, axis=1)[:, None]; luz = np.zeros(n)
for i in range(n):
    nn = N[i]; p = Vector(X[i] + nn * .0012); q = 0.; T_ = 0.
    for d_ in D:
        c = d_ @ nn; v_ = d_ if c > 0 else d_ - 2 * c * nn; c = abs(c); T_ += c
        if tudo.ray_cast(p, Vector(v_), .045)[0] is None: q += c
    luz[i] = q / T_
for _ in range(2): luz = .5 * luz + .5 * lap(luz[:, None])[:, 0]
traco_ = np.interp(LU, [.090, .125, .17, .24], [.45, .80, 1., 1.12]); luz = np.clip(np.maximum(luz, .62 * topo) * traco_, 0, 1); luz[nc:] = .30      # os sulcos pintados no modelo do dono escurecem entre as mechas
fio = np.clip(np.maximum(.8 * REL, .60 * FINA), 0, 1)
cor = np.stack([fio, luz, crista, np.zeros(n)], 1).astype(np.float32); COR = O['Anahi_Corpo'].data.color_attributes[0].name; me.color_attributes.new(COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', cor.ravel()); diz('luz entre as mechas: mediana %.2f' % np.median(luz))
me.use_auto_smooth = True; me.auto_smooth_angle = np.pi; me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); me.normals_split_custom_set_from_vertices(S.tolist())
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = arm.data.edit_bones
for c in cad:
    pai = eb['Head']
    for i, nome in enumerate(c['ossos']):
        b = eb.new(nome); b.head = c['J'][i]; b.tail = c['J'][i + 1]; b.parent = pai; b.use_connect = False; b.use_deform = True; b.align_roll(Vector((0, -1, 0)) if c['lugar'] in ('franja', 'mecha', 'lateral') else Vector((0, 1, 0))); pai = b
bpy.ops.object.mode_set(mode='OBJECT'); U.poe_pesos(o, W, ['Head'] + ossos); o.parent = arm; o.modifiers.new('Armature', 'ARMATURE').object = arm
# ================= colisores: medidos no corpo vestido
un = lambda p: [round(float(-p[0]), 5), round(float(p[2]), 5), round(float(-p[1]), 5)]; jt = {b.name: np.array(b.head_local) for b in arm.data.bones}; col = []
tron = np.vstack([U.co(O['Anahi_Camisa']), U.co(O['Anahi_Calca'])]); Wc, gc = U.matriz_pesos(O['Anahi_Corpo']); 
def deitada(osso, h, corpo_, larg):
    k = (np.abs(corpo_[:, 2] - h) < .012) & (np.abs(corpo_[:, 0]) < larg); q = corpo_[k]; y0, y1 = np.quantile(q[:, 1], [.01, .99]); r = .5 * (y1 - y0) - .004; w = max(.01, np.quantile(np.abs(q[:, 0]), .98) - r); col.append(dict(osso=osso, a=un((-w, .5 * (y0 + y1), h)), b=un((w, .5 * (y0 + y1), h)), raio_a=round(float(r), 4), raio_b=round(float(r), 4))); return w, r
for osso, h, larg in (('Spine2', 1.315, .13), ('Spine2', 1.25, .135), ('Spine1', 1.18, .14), ('Spine1', 1.11, .15), ('Spine', 1.04, .16), ('Hips', .96, .18), ('Hips', .89, .19)): w, r = deitada(osso, h, tron, larg); print('  %s z %.2f: meia largura %.3f, raio %.3f' % (osso, h, w + r, r))
def capsula(osso, a, b, ra, rb): col.append(dict(osso=osso, a=un(a), b=un(b), raio_a=ra, raio_b=rb))
capsula('Head', (0, -.030, 1.580), (0, .012, 1.580), .083, .083); capsula('Head', (0, -.075, 1.475), (0, -.02, 1.500), .038, .055); capsula('Neck', jt['Neck'], jt['Head'], .052, .050)
for s in ('Left', 'Right'):
    capsula(s + 'Shoulder', jt[s + 'Shoulder'] * [1, 1, 1], jt[s + 'Arm'], .045, .052); capsula(s + 'Arm', jt[s + 'Arm'], jt[s + 'ForeArm'], .052, .040); capsula(s + 'ForeArm', jt[s + 'ForeArm'], jt[s + 'Hand'], .038, .028); m = jt[s + 'Hand']; capsula(s + 'Hand', m, m + (jt[s + 'HandMiddle1'] - m) * 1.1, .030, .034); capsula(s + 'UpLeg', jt[s + 'UpLeg'] + [0, .012, -.03], jt[s + 'Leg'], .088, .058)
# a camisa se move por cima destas cápsulas quando os braços sobem: quem segura o cabelo por fora dela são as esferas de a55_panos.py
# as juntas da mecha da frente estão a 7 cm uma da outra: pousada no ombro, o trecho reto entre duas cortava a curva da camisa e sumia nela (parada nova, 29/12/2026).
# As três que passam por ali ficam mais longe do pano; o repouso não muda, porque HairSim desconta o que já está dentro nele
OMBRO = {1: .012, 2: .017, 3: .015}
for c in cad:
    if c['nome'].startswith('Frente'):
        for k, r in OMBRO.items(): c['raios'][k] = r
viz = {}
for i, c in enumerate(cad): viz[c['nome']] = [NOM[j] for j in (i - 1, i + 1) if 0 <= j < 9] if i < 9 else []
for l in 'ED': viz['Frente' + l] = ['Fio' + l]; viz['Fio' + l] = ['Frente' + l]
for i in range(1, 6): viz['Franja%d' % i] = ['Franja%d' % j for j in (i - 1, i + 1) if 1 <= j <= 5]
js = dict(cadeias=[dict(nome=c['nome'], lugar=c['lugar'], ossos=c['ossos'], raios=[round(float(r), 4) for r in c['raios']], ponta=un(c['J'][-1]), rigidez=c['rig'][0], rigidez_ponta=c['rig'][1], vizinhas=viz[c['nome']]) for c in cad], colisores=col); json.dump(js, open(SAI + '/a53.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
m = bpy.data.materials.new('cabelo'); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); e = nt.nodes.new('ShaderNodeBsdfDiffuse'); e.inputs[0].default_value = (.05, .03, .08, 1); m.diffuse_color = (.10, .06, .15, 1); s_ = nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(e.outputs[0], s_.inputs[0]); me.materials.append(m); o.color = (.30, .24, .38, 1)
bpy.ops.wm.save_as_mainfile(filepath=SAI + '/a53.blend', compress=True); diz('pronto; colisores', len(col))
