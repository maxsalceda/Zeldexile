"""Etapa 51b: troca as mãos e a frente dos pés do corpo pelas esculpidas (kaya_mao.py, kaya_pe.py) e costura cada uma.

  python Tools/Kaya/kaya_punho.py                                  (antes: como a mão fecha, Builds/kaya/mao_giros.json)
  blender -b --factory-startup -P Tools/Kaya/k51b_maos.py
  python Tools/Kaya/k51c_pinta_maos.py                             (depois: pinta a textura das mãos e dos pés)

As mãos que vinham do Meshy tinham triângulos compridos e poucos anéis nas juntas: fechando, os dedos viravam lascas; os
dedos dos pés eram gomos sem unhas. Aqui o antebraço continua o mesmo até 9 cm antes do punho; dali em diante o campo de
distâncias passa, aos poucos, do antebraço do corpo para a mão esculpida, e a malha nova é cosida na borda do corte (mesmos
vértices, sem emenda). No pé é igual, com a emenda por baixo da tira da alpercata.
Mãos e frentes dos pés têm material e textura próprios ('maos', kaya_maos_cor.png).
Saída: Builds/kaya/k51b.blend, k51b_juntas.json e k51b_maos.npz (o que a pintura precisa).
"""
import bpy, bmesh, os, sys, json, math, time
import numpy as np
from concurrent.futures import ThreadPoolExecutor
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
import kaya_mao as M
import kaya_pe as P

abre('k51.blend')
O = bpy.data.objects
corpo = O['corpo']
D = json.load(open(os.path.join(OUT, 'k51_juntas.json')))
J = {k: np.array(v) for k, v in D['juntas'].items()}; info = D['info']
topo = max(co(O[nm])[:, 2].max() for nm in ('corpo', 'Cabelo'))
MM = 1.05 * topo / 1.75 / 1000.0                # o milímetro de kaya_mao nas unidades deste arquivo (a mão é 5% maior, 19,4 cm)
H = 2.3                                          # lado dos quadrados da malha (mm)
t0 = time.time()

# ---------------- quadros das duas mãos, espelhados ----------------
eixo = {}; palma = {}
for lado, sg in (('Left', 1), ('Right', -1)):
    y = unit(J[lado + 'Hand'] - J[lado + 'ForeArm'])
    ao = np.array(info[lado + '_palma']['ao_longo']); atr = np.array(info[lado + '_palma']['atravessado'])
    z = np.cross(ao, atr)
    z = z if z[0] * sg < 0 else -z                # as palmas olham para as coxas
    eixo[lado] = y * np.array([sg, 1, 1]); palma[lado] = z * np.array([sg, 1, 1])
ym = unit(eixo['Left'] + eixo['Right']); zm = palma['Left'] + palma['Right']; zm = unit(zm - ym * (zm @ ym))
QUADRO = {}
for lado, sg in (('Left', 1), ('Right', -1)):
    e = np.array([sg, 1, 1])
    y = ym * e; z = zm * e
    x = np.cross(y, z)
    if x @ np.array(info[lado + '_palma']['atravessado']) < 0:
        x = -x                                     # x aponta para o polegar nas duas mãos (a direita é espelhada)
    QUADRO[lado] = np.stack([x, y, z], 1)
    print('[k51b] %s: polegar para %s, dedos para %s, palma para %s' % (lado, np.round(x, 2), np.round(y, 2), np.round(z, 2)))


MP = topo / 1.75 / 1000.0
PEDACOS = []
for lado, sg in (('Left', 1), ('Right', -1)):
    # corte: onde o corpo é cortado; emenda: onde a malha nova começa; mistura: de onde até onde o campo passa de um a outro
    PEDACOS.append({'nome': lado + '_mao', 'lado': lado, 'sg': sg, 'mod': M, 'o': J[lado + 'Hand'], 'Q': QUADRO[lado], 'mm': MM, 'corte': -92.0, 'emenda': -88.5,
                    'mistura': (-84.0, -4.0), 'semente': (0, 60.0, 0), 'perto': (-200.0, 110.0, 0.0), 'solta': -110.0,
                    'caixa': ((-58, -96, -46), (92, 200, 48)), 'grade': ((-60.0, -100.0, -48.0), (60.0, -1.0, 48.0)), 'cor': (-110.0, -88.0)})
for lado, sg in (('Left', 1), ('Right', -1)):
    f = np.array(info[lado + '_pe']['dedos_frente']) * np.array([sg, 1, 1]); PEDACOS.append(f)
fm = unit(PEDACOS.pop() + PEDACOS.pop())
for lado, sg in (('Left', 1), ('Right', -1)):
    y = fm * np.array([sg, 1, 1]); z = np.array([0.0, 0.0, 1.0]); x = np.cross(y, z); x = x if x[0] * sg > 0 else -x
    o = np.array([J[lado + 'Foot'][0], J[lado + 'Foot'][1], 0.0])
    PEDACOS.append({'nome': lado + '_pe', 'lado': lado, 'sg': sg, 'mod': P, 'o': o, 'Q': np.stack([x, y, z], 1), 'mm': MP, 'corte': 98.0, 'emenda': 101.5,
                    'mistura': (104.0, 138.0), 'semente': (18.0, 200.0, 12.0), 'perto': (20.0, 90.0, 40.0), 'solta': 80.0,
                    'caixa': ((-26, 94, -6), (106, 214, 74)), 'grade': ((-28.0, 91.0, -8.0), (108.0, 143.0, 76.0)), 'cor': (80.0, 100.0)})


def leva(k, p):
    return k['o'] + (np.asarray(p) * k['mm']) @ k['Q'].T


def traz(k, X_):
    return ((np.asarray(X_) - k['o']) @ k['Q']) / k['mm']


def voltas_em(P, T):
    """Quantas voltas a superfície dá em torno de cada ponto (1 dentro, 0 fora): não se engana em vincos."""
    r = np.empty(len(P)); T = T.astype(np.float32); P = P.astype(np.float32)

    def bloco(i):
        a, b, c = (T[None, :, k] - P[i:i + 400, None] for k in range(3))
        la, lb, lc = (np.sqrt(np.einsum('ijk,ijk->ij', v, v)) for v in (a, b, c))
        cx = np.stack([b[..., 1] * c[..., 2] - b[..., 2] * c[..., 1], b[..., 2] * c[..., 0] - b[..., 0] * c[..., 2], b[..., 0] * c[..., 1] - b[..., 1] * c[..., 0]], 2)
        num = np.einsum('ijk,ijk->ij', a, cx)
        den = la * lb * lc + np.einsum('ijk,ijk->ij', a, b) * lc + np.einsum('ijk,ijk->ij', b, c) * la + np.einsum('ijk,ijk->ij', c, a) * lb
        r[i:i + 400] = np.arctan2(num, den).sum(1) / (2 * np.pi)
    with ThreadPoolExecutor(8) as ex:
        list(ex.map(bloco, range(0, len(P), 400)))
    return np.abs(r)


def maior_ilha(V, Q):
    pai = np.arange(len(V))
    E = np.concatenate([Q[:, [0, 1]], Q[:, [1, 2]], Q[:, [2, 3]]])
    while True:                                    # rótulo mínimo se espalhando pelas arestas
        m = np.minimum(pai[E[:, 0]], pai[E[:, 1]]); novo = pai.copy()
        np.minimum.at(novo, E[:, 0], m); np.minimum.at(novo, E[:, 1], m)
        novo = novo[novo]
        if (novo == pai).all():
            break
        pai = novo
    r = np.bincount(pai).argmax()
    if (pai != r).any():
        print('[k51b]   pedaços soltos descartados: %d vértices' % int((pai != r).sum()))
    q = Q[pai[Q[:, 0]] == r]; usa = np.unique(q); novo = -np.ones(len(V), np.int64); novo[usa] = np.arange(len(usa))
    return V[usa], novo[q]


me = corpo.data
mao_mat = bpy.data.materials.get('maos') or me.materials[0].copy()
mao_mat.name = 'maos'
me.materials.append(mao_mat)
MAT = len(me.materials) - 1
img = bpy.data.images.get('kaya_maos_cor') or bpy.data.images.new('kaya_maos_cor', 2048, 2048)
img.filepath = os.path.join(OUT, 'saida', 'kaya_maos_cor.png'); img.source = 'FILE'
nd = next(n for n in mao_mat.node_tree.nodes if n.type == 'TEX_IMAGE'); nd.image = img; mao_mat.node_tree.nodes.active = nd

X, F, UV = le(corpo)
px = pixels(next(n for n in me.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE').image)
mat_f = np.array([p.material_index for p in me.polygons])
novas = {}; anel = {}
for k in PEDACOS:
    nome, mod = k['nome'], k['mod']
    L = traz(k, X)
    # só o membro deste lado: a pele perto da emenda que está ligada à ponta
    y0, raio_, x_ = k['perto']
    perto = (L[:, 1] > y0) & (np.linalg.norm(L[:, [0, 2]] - np.array([x_, 0]), axis=1) < raio_)
    ff = perto[F].all(1)
    rot = componentes(F, len(X), ff)[0]
    semente = int(np.argmin(np.linalg.norm(L - np.array(k['semente']), axis=1)))
    fb = ff & (rot == rot[np.nonzero((F == semente).any(1))[0][0]])
    # campo do corpo numa grade (lido depois por interpolação)
    lo, hi = np.array(k['grade'][0]), np.array(k['grade'][1]); g = 3.0
    nn = np.ceil((hi - lo) / g).astype(int) + 1
    pts = np.stack(np.meshgrid(*[lo[i] + g * np.arange(nn[i]) for i in range(3)], indexing='ij'), -1).reshape(-1, 3)
    bvh = BVHTree.FromPolygons([Vector(p) for p in L], [tuple(int(i) for i in f) for f in F[fb]])
    d = np.array([bvh.find_nearest(Vector(p))[3] for p in pts])
    d *= np.where(voltas_em(pts, L[F[fb]]) > 0.5, -1.0, 1.0)
    grade = d.reshape(nn); m0, m1 = k['mistura']

    def do_corpo(p):
        q = np.clip((p - lo) / g, 0, np.array(nn) - 1.001); i = q.astype(int); f = q - i
        r = 0.0
        for a in (0, 1):
            for b in (0, 1):
                for c in (0, 1):
                    w = (f[:, 0] if a else 1 - f[:, 0]) * (f[:, 1] if b else 1 - f[:, 1]) * (f[:, 2] if c else 1 - f[:, 2])
                    r = r + w * grade[i[:, 0] + a, i[:, 1] + b, i[:, 2] + c]
        return r

    def campo(p):
        r = mod.campo(p)
        m = p[:, 1] < m1
        if m.any():
            w = M.sobe(m0, m1, p[m, 1])
            r[m] = do_corpo(p[m]) * (1 - w) + r[m] * w
        return r
    V, Qd = M.rede(campo, k['caixa'][0], k['caixa'][1], H)
    V, Qd = maior_ilha(V, Qd)
    V = M.relaxa(V, Qd, campo, 16)
    novas[nome] = (V, Qd)
    # cor da pele do corpo no anel do corte, por ângulo
    fr = np.nonzero(fb)[0]; c = L[F[fr]].mean(1); m = (c[:, 1] > k['cor'][0]) & (c[:, 1] < k['cor'][1])
    cor = amostra(px, UV[fr[m]].mean(1))[:, :3]
    cx, cz = 0.5 * (c[m, 0].min() + c[m, 0].max()), 0.5 * (c[m, 2].min() + c[m, 2].max())
    ang = np.arctan2(c[m, 0] - cx, c[m, 2] - cz)
    anel[nome] = np.array([np.median(cor[np.abs(np.angle(np.exp(1j * (ang - a)))) < 0.5], axis=0) for a in np.linspace(-math.pi, math.pi, 25)])
    print('[k51b] %s: malha nova com %d vértices; cor da pele no corte %s a %s (%.0f s)' % (nome, len(V), np.round(anel[nome].min(0), 3), np.round(anel[nome].max(0), 3), time.time() - t0))

# ---------------- corta o corpo e cose os pedaços novos ----------------
bm = bmesh.new(); bm.from_mesh(me)
uvl = bm.loops.layers.uv.active
for k in PEDACOS:
    nome = k['nome']
    bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    L = traz(k, np.array([v.co[:] for v in bm.verts]))
    perto = (L[:, 1] > k['solta']) & (np.linalg.norm(L[:, [0, 2]] - np.array([k['perto'][2], 0]), axis=1) < 110)
    semente = int(np.argmin(np.linalg.norm(L - np.array(k['semente']), axis=1)))
    # inunda a partir da mão, sem sair da região
    visto = {semente}; fila = [bm.verts[semente]]
    while fila:
        v = fila.pop()
        for e in v.link_edges:
            w = e.other_vert(v)
            if w.index not in visto and perto[w.index]:
                visto.add(w.index); fila.append(w)
    vs = [bm.verts[i] for i in visto]
    fs = list({f for v in vs for f in v.link_faces}); es = list({e for f in fs for e in f.edges})
    vs = list({v for f in fs for v in f.verts})
    n_ = k['Q'][:, 1]
    r = bmesh.ops.bisect_plane(bm, geom=vs + es + fs, dist=1e-7, plane_co=Vector(leva(k, [0, k['corte'], 0])), plane_no=Vector(n_), clear_outer=True)
    borda = [e for e in r['geom_cut'] if isinstance(e, bmesh.types.BMEdge) and e.is_valid]
    # a malha nova, cortada no começo dela
    V, Q = novas[nome]
    nv = [bm.verts.new(Vector(p)) for p in leva(k, V)]
    vira = np.linalg.det(k['Q']) < 0
    nf = []
    for q in Q:
        f = bm.faces.new([nv[i] for i in (q[::-1] if vira else q)]); f.material_index = MAT; f.smooth = True; nf.append(f)
    ne = list({e for f in nf for e in f.edges})
    r = bmesh.ops.bisect_plane(bm, geom=nv + ne + nf, dist=1e-7, plane_co=Vector(leva(k, [0, k['emenda'], 0])), plane_no=Vector(n_), clear_inner=True)
    borda2 = [e for e in r['geom_cut'] if isinstance(e, bmesh.types.BMEdge) and e.is_valid]
    print('[k51b] %s: borda do corpo %d arestas, da malha nova %d' % (nome, len(borda), len(borda2)))
    b = bmesh.ops.bridge_loops(bm, edges=borda + borda2)
    for f in b['faces']:
        f.material_index = MAT; f.smooth = True
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3], quad_method='SHORT_EDGE', ngon_method='BEAUTY')
soltos = [v for v in bm.verts if not v.link_faces]
bmesh.ops.delete(bm, geom=soltos, context='VERTS')
abertas = sum(1 for e in bm.edges if e.is_boundary and any(f.material_index == MAT for f in e.link_faces))
torta = sum(1 for e in bm.edges if len(e.link_faces) == 2 and e.link_faces[0].material_index == MAT and not e.is_contiguous)
print('[k51b] costura: %d arestas abertas nas mãos, %d faces viradas, %d vértices soltos tirados' % (abertas, torta, len(soltos)))
bm.normal_update()
bm.to_mesh(me); bm.free(); me.update()
assert abertas == 0 and torta == 0

# ---------------- UV das mãos ----------------
ativa(corpo)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='DESELECT')
bpy.ops.mesh.select_mode(type='FACE')
bpy.ops.object.mode_set(mode='OBJECT')
me.polygons.foreach_set('select', np.array([p.material_index == MAT for p in me.polygons]))
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.uv.smart_project(angle_limit=math.radians(70), island_margin=0.0035, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
bpy.ops.object.mode_set(mode='OBJECT')
X, F, UV = le(corpo)
mat_f = np.array([p.material_index for p in me.polygons])

# ---------------- rótulos, juntas e o que a pintura precisa ----------------
N = np.array([v.normal[:] for v in me.vertices])
pinta = {}
for k in PEDACOS:
    nome, lado, sg = k['nome'], k['lado'], k['sg']
    L = traz(k, X)
    f = (mat_f == MAT) & (X[F][:, :, 0] * sg > 0).all(1) & ((X[F][:, :, 2] < 0.3) if nome.endswith('_pe') else (X[F][:, :, 2] > 0.3)).all(1)
    m = np.zeros(len(X), bool); m[np.unique(F[f])] = True
    rot = np.zeros(len(X)); rot[m] = k['mod'].dedo_de(L[m]) / 10.0
    if nome.endswith('_mao'):
        grupo(corpo, 'k_dedo_' + lado, rot)
        for d in M.DEDOS:
            for i in range(4):
                J['%sHand%s%d' % (lado, d, i + 1)] = leva(k, M.J[d][i])
        info[lado + '_palma'] = {'atravessado': k['Q'][:, 0].tolist(), 'ao_longo': k['Q'][:, 1].tolist()}
    else:
        grupo(corpo, 'k_artelho_' + lado, rot)
        for d, js in P.juntas().items():
            for i in range(3):
                J['%sToe%s%d' % (lado, d, i + 1)] = leva(k, js[i])
        info[lado + '_pe']['dedos_frente'] = k['Q'][:, 1].tolist(); info[lado + '_pe']['dedos_lado'] = (k['Q'][:, 0]).tolist()
    f = np.nonzero(f)[0]
    pinta[nome + '_uv'] = UV[f]; pinta[nome + '_p'] = L[F[f]]; pinta[nome + '_n'] = (N @ k['Q'])[F[f]]; pinta[nome + '_anel'] = anel[nome]
    a2 = areas(X, F)[f].sum() / k['mm'] ** 2 / 100
    u = UV[f]; au = 0.5 * np.abs((u[:, 1, 0] - u[:, 0, 0]) * (u[:, 2, 1] - u[:, 0, 1]) - (u[:, 2, 0] - u[:, 0, 0]) * (u[:, 1, 1] - u[:, 0, 1])).sum()
    print('[k51b] %s: %d triângulos, %.0f cm2, %.1f%% da textura (%.1f texels por mm a 2048)' % (nome, len(f), a2, 100 * au, math.sqrt(au * 2048 ** 2 / (a2 * 100))))
np.savez_compressed(os.path.join(OUT, 'k51b_maos.npz'), **pinta)
D['juntas'] = {k: [float(c) for c in v] for k, v in J.items()}; D['info'] = info
D['maos'] = {lado: {'quadro': QUADRO[lado].tolist(), 'mm': MM} for lado in QUADRO}
D['pes'] = {k['lado']: {'quadro': k['Q'].tolist(), 'mm': k['mm'], 'origem': k['o'].tolist()} for k in PEDACOS if k['nome'].endswith('_pe')}
json.dump(D, open(os.path.join(OUT, 'k51b_juntas.json'), 'w'), indent=1)
salva('k51b.blend')
print('[k51b] corpo com %d triângulos (%.0f s)' % (len(F), time.time() - t0))
for k in PEDACOS:
    c = leva(k, [5, 35, 5] if k['nome'].endswith('_mao') else [36, 135, 15])
    for nome, d in (('cima', (0.1, 0.1, 1)), ('baixo', (0.1, 0.1, -1)), ('lado', (1, 0.3, 0.4))):
        d = k['Q'] @ unit(np.array(d))
        foto('k51b-%s-%s' % (k['nome'], nome), tuple(c + d * 0.2), tuple(c), 0.30 if k['nome'].endswith('_mao') else 0.2, res=(800, 800), modo='forma', so=[corpo])
print('[k51b] pronto')
