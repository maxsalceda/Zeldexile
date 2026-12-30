"""Rig do Troll da Lapa, a partir do modelo do Meshy (Art/Meshy/troll_fonte).
O rig do Meshy só tem 24 ossos e a malha vem fundida e rala (arestas de 2 a 3 cm). Aqui:
  - as presas fundidas ao rosto são apagadas (a malha assenta, a textura é repintada) e refeitas como peças da mandíbula;
  - o lábio é aberto ao longo do vinco: de um lado a cabeça, do outro a mandíbula, e por dentro entram céu da boca,
    língua e dentes;
  - entram mandíbula, sobrancelhas, orelhas, barriga que respira, dedos
    (três falanges), torção de braço e antebraço e a pegada do porrete (`arma`, com `ponta` na cabeça dele);
  - cristais, colar e moicano são rígidos; a tanga de palha é fundida às coxas e segue as duas, com os pesos alisados;
  - as duas abas da tanga têm ossos próprios e o rig grava a faixa que prende cada uma à bainha (`faixas`, para o tro_anima);
    as pontas do nó da cintura seguem a aba da frente. No fim, as duas ganham o arco de um pano que pende (tro_abas.py): o Meshy as entrega como tábuas;
  - os olhos são refeitos (tro_olhos.py): em cada órbita uma chapa branca, maior do que a fenda que o Meshy deixou, e a pálpebra que a fecha;
  - as costas, que o Meshy entrega num tom só, são pintadas, e a pele debaixo do saiote ganha a cor da palha (tro_pintura.py);
  - a textura ganha a máscara do shader de criatura (alfa 0,5 = pele que recebe a cor do tier; 1 = olhos; 0,79 = cristais, que acendem a um terço).
O porrete (porrete.glb, também do Meshy) e as peças da boca ficam em `troll_pecas`, com a textura `troll_pecas.png`.
Eixos: x = esquerda dele, -y = frente, z = cima.
Uso: blender -b --factory-startup --python tro_rig.py   -> Builds/troll/troll.blend, troll_cor.png, troll_pecas.png"""
import heapq, json, math, os, sys
import numpy as np
import bmesh, bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI)
import tro_abas as AB
import tro_olhos as TO
import tro_pintura as TP
FONTE = os.path.abspath(os.path.join(AQUI, '..', '..', 'Art', 'Meshy', 'troll_fonte'))
OUT = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'troll')); os.makedirs(OUT, exist_ok=True)
NOMES = dict(Hips='quadril', Spine02='coluna1', Spine01='coluna2', Spine='torax', neck='pescoco', Head='cabeca',
             LeftShoulder='ombro_E', LeftArm='braco_E', LeftForeArm='antebraco_E', LeftHand='mao_E',
             RightShoulder='ombro_D', RightArm='braco_D', RightForeArm='antebraco_D', RightHand='mao_D',
             LeftUpLeg='coxa_E', LeftLeg='canela_E', LeftFoot='pe_E', LeftToeBase='dedosp_E',
             RightUpLeg='coxa_D', RightLeg='canela_D', RightFoot='pe_D', RightToeBase='dedosp_D')
DEDOS = ('polegar', 'indicador', 'medio', 'anelar', 'minimo')
PONTAS = {'_E': ((1.367, -.081, 1.823), (1.574, .026, 1.956), (1.605, .100, 1.913), (1.561, .188, 1.880), (1.479, .226, 1.879)),
          '_D': ((-1.378, -.091, 1.828), (-1.574, .025, 1.953), (-1.604, .097, 1.913), (-1.566, .189, 1.879), (-1.490, .244, 1.882))}
COMP = (.205, .245, .250, .225, .200)      # da ponta ao nó, pela pele
FRAC = (.0, .30, .61, 1.0)                 # juntas, em fração do comprimento
CANTOS = ((-.112, -.308, 2.183), (.100, -.308, 2.183))            # cantos da boca
EIXO_QUEIXO = np.array([0, -.10, 2.27])                           # a mandíbula gira em volta daqui
ESC_PORRETE, PEGA, MIOLO = 1.7, -.335, .30                         # tamanho; altura da pegada e do meio da cabeça (antes da escala)
SW = dict(boca=0, garganta=1, lingua=2, osso=3, osso_s=4, gengiva=5)
COR_SW = dict(boca=(.150, .050, .062), garganta=(.060, .020, .030), lingua=(.560, .235, .250), osso=(.850, .800, .660), osso_s=(.640, .570, .430), gengiva=(.330, .150, .190))


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def unit(v): return np.asarray(v, float) / max(1e-12, np.linalg.norm(v))
def zl(x): return 2.205 - np.maximum(np.abs(np.asarray(x) + .005) - .05, 0) * .36       # altura do vinco dos lábios


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(FONTE, 'troll_rig.fbx'))
ro = [x for x in bpy.data.objects if x.type == 'ARMATURE'][0]; o = [x for x in bpy.data.objects if x.type == 'MESH'][0]
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
ro.animation_data_clear()
bpy.ops.object.select_all(action='SELECT'); bpy.context.view_layer.objects.active = ro
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
ro.name = ro.data.name = 'troll_rig'; o.name = o.data.name = 'troll'; me = o.data
img = bpy.data.images.load(os.path.join(FONTE, 'troll_base_color.png')); W, H = img.size
px = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(px); px = px.reshape(H, W, 4).copy()


class Malha:
    """A malha lida de novo: vértices soldados por posição (as costuras de UV não abrem), vizinhos, cores e ilhas."""
    def __init__(g):
        g.n = len(me.vertices); g.P = np.empty(g.n * 3); me.vertices.foreach_get('co', g.P); g.P = g.P.reshape(-1, 3)
        g.uvl = np.empty(len(me.loops) * 2); me.uv_layers[0].data.foreach_get('uv', g.uvl); g.uvl = g.uvl.reshape(-1, 2)
        g.li = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', g.li); uv = np.zeros((g.n, 2)); uv[g.li] = g.uvl
        C = px[np.clip((uv[:, 1] * H).astype(int), 0, H - 1), np.clip((uv[:, 0] * W).astype(int), 0, W - 1), :3]
        ch = {}; g.s = np.array([ch.setdefault(tuple(np.round(p, 5)), len(ch)) for p in g.P]); g.m = len(ch)
        g.Q = np.zeros((g.m, 3)); g.Q[g.s] = g.P; g.C = np.zeros((g.m, 3)); g.C[g.s] = C
        g.tri = g.s[g.li.reshape(-1, 3)]; e = np.concatenate([g.tri[:, [0, 1]], g.tri[:, [1, 2]], g.tri[:, [2, 0]]])
        g.ed = np.unique(np.sort(e[e[:, 0] != e[:, 1]], 1), axis=0); g.viz = [[] for _ in range(g.m)]
        for (x, y), d in zip(g.ed, np.linalg.norm(g.Q[g.ed[:, 0]] - g.Q[g.ed[:, 1]], axis=1)): g.viz[x].append((y, d)); g.viz[y].append((x, d))
        r = np.arange(g.m)
        while True:
            t = r.copy(); np.minimum.at(t, g.ed[:, 0], r[g.ed[:, 1]]); np.minimum.at(t, g.ed[:, 1], r[g.ed[:, 0]]); t = t[t]
            if (t == r).all(): break
            r = t
        g.ilha = r; ids, cnt = np.unique(r, return_counts=True); g.principal = ids[np.argmax(cnt)]
    def perto(g, p): return int(np.argmin(np.linalg.norm(g.Q - np.asarray(p), axis=1)))
    def geodesica(g, origens, limite, pode=None):
        d = np.full(g.m, np.inf); h = [(0., int(a)) for a in origens]
        for _, a in h: d[a] = 0
        heapq.heapify(h)
        while h:
            x, a = heapq.heappop(h)
            if x > d[a]: continue
            for y, e in g.viz[a]:
                z = x + e
                if z < d[y] and z < limite and (pode is None or pode[y]): d[y] = z; heapq.heappush(h, (z, y))
        return d
    def alisa(g, v, vezes, k=.5):
        for _ in range(vezes):
            a = np.zeros(v.shape); c = np.zeros(g.m); np.add.at(a, g.ed[:, 0], v[g.ed[:, 1]]); np.add.at(a, g.ed[:, 1], v[g.ed[:, 0]]); np.add.at(c, g.ed[:, 0], 1); np.add.at(c, g.ed[:, 1], 1)
            c = np.maximum(c, 1); v = (1 - k) * v + k * a / (c[:, None] if v.ndim > 1 else c)
        return v


def pinta(faces, uvl, faz, folga=.08):
    """Passa por cada texel dos triângulos dados: faz(y0, y1, x0, x1, dentro)."""
    for f in faces:
        t = uvl[3 * f:3 * f + 3] * (W, H); x0, y0 = np.floor(t.min(0)).astype(int) - 2; x1, y1 = np.ceil(t.max(0)).astype(int) + 2
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, W - 1), min(y1, H - 1)
        if x1 - x0 > 500 or y1 - y0 > 500 or x1 < x0 or y1 < y0: continue
        ys, xs = np.mgrid[y0:y1 + 1, x0:x1 + 1]; A_, B3, C3 = t; den = (B3[1] - C3[1]) * (A_[0] - C3[0]) + (C3[0] - B3[0]) * (A_[1] - C3[1])
        if abs(den) < 1e-9: continue
        l1 = ((B3[1] - C3[1]) * (xs + .5 - C3[0]) + (C3[0] - B3[0]) * (ys + .5 - C3[1])) / den; l2 = ((C3[1] - A_[1]) * (xs + .5 - C3[0]) + (A_[0] - C3[0]) * (ys + .5 - C3[1])) / den
        e = folga + 1.5 / max(4., math.sqrt(abs(den))); faz(y0, y1 + 1, x0, x1 + 1, (l1 >= -e) & (l2 >= -e) & (l1 + l2 <= 1 + e))


# ================================================================== 1. cirurgia: presas fundidas, lábios, pálpebras
# o Meshy entrega os vértices repetidos em cada costura de UV: soldados, as bordas de verdade aparecem (o UV é da face)
bm = bmesh.new(); bm.from_mesh(me); n0 = len(bm.verts); bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5); print('[tro] vértices', n0, '->', len(bm.verts), 'bordas', sum(1 for e in bm.edges if e.is_boundary))
bm.to_mesh(me); bm.free(); me.update()
g = Malha(); X, Y, Z = g.Q.T; r_, g_, b_ = g.C.T; mx = g.C.max(1); mn = g.C.min(1)
presa = (b_ - r_ < .015) & (mx > .30) & (np.abs(X) > .033) & (np.abs(X) < .128) & (Z > 2.18) & (Z < 2.275) & (Y < -.295) & (Y > -.352)
anel = np.zeros(g.m, bool)
for i in np.where(presa)[0]:
    for y, _ in g.viz[i]: anel[y] = True
anel &= ~presa; cor_labio = np.median(g.C[anel & (mx > .36) & (b_ > r_)], 0); cor_sulco = np.array([.165, .200, .258])
print('[tro] presas fundidas', int(presa.sum()), 'cor do lábio', cor_labio.round(3))
for sg in (1, -1):
    P_ = g.Q[presa & (sg * X > 0)]; print(f'[tro] presas fundidas do lado {sg:+d}: {len(P_)} vértices, x {P_[:, 0].min():.3f}..{P_[:, 0].max():.3f} y {P_[:, 1].min():.3f}..{P_[:, 1].max():.3f} z {P_[:, 2].min():.3f}..{P_[:, 2].max():.3f}')
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); uvb = bm.loops.layers.uv.active
fora = [f for f in bm.faces if any(presa[g.s[v.index]] for v in f.verts)]
def area_uv(f): a, b, c = (np.array(l[uvb].uv) * (W, H) for l in f.loops); return abs(float(np.cross(b - a, c - a))) / 2
maiores = sorted(fora, key=area_uv, reverse=True); print('[tro] faces de presa', len(fora), 'maiores no atlas (px²)', [round(area_uv(f)) for f in maiores[:6]])
def meio_uv(f): return np.mean([l[uvb].uv[:] for l in f.loops], 0)
UV_LABIO, UV_SULCO = meio_uv(maiores[1]), meio_uv(maiores[2]); idx_sulco = maiores[2].index; idx_fora = [f.index for f in fora]
def de_cor(cor):
    def f(y0, y1, x0, x1, q): px[y0:y1, x0:x1, :3] = np.where(q[..., None], cor, px[y0:y1, x0:x1, :3])
    return f
pinta(idx_fora, g.uvl, de_cor(cor_labio), .3); pinta([idx_sulco], g.uvl, de_cor(cor_sulco), .05)
# Esses texels passam a ser amostras de cor (as faces que os usam têm os três cantos no mesmo ponto, e nenhum triângulo os cobre): ficam reservados, para a pintura das
# costas não estender a cor das ilhas vizinhas por cima deles.
RESERVA = np.zeros((H, W), bool)
def reserva_(y0, y1, x0, x1, q): RESERVA[y0:y1, x0:x1] |= q
pinta(idx_fora, g.uvl, reserva_, .3)
# em volta do buraco sobra uma franja cor de osso na pele: vira lábio
viz_f = [i for i in range(len(g.tri)) if anel[g.tri[i]].any() and not presa[g.tri[i]].any()]
def franja(y0, y1, x0, x1, q):
    b3 = px[y0:y1, x0:x1, :3]; osso_ = q & (b3[..., 0] > b3[..., 2] * 1.02) & (b3.max(-1) > .40); px[y0:y1, x0:x1, :3] = np.where(osso_[..., None], cor_labio, b3)
pinta(viz_f, g.uvl, franja, .05)
bmesh.ops.delete(bm, geom=fora, context='FACES'); bm.verts.ensure_lookup_table(); bm.edges.ensure_lookup_table()
def na_boca(v): return abs(v.co.x) < .14 and 2.16 < v.co.z < 2.29 and v.co.y < -.28
borda = [e for e in bm.edges if e.is_boundary and all(na_boca(v) for v in e.verts)]
tampas = bmesh.ops.holes_fill(bm, edges=borda, sides=0)['faces']
for f in tampas:                           # a tampa olha para o mesmo lado da pele vizinha
    for l in f.loops:
        outro = [x for x in l.edge.link_loops if x.face is not f]
        if outro:
            if outro[0].vert is l.vert: f.normal_flip()
            break
pok = bmesh.ops.poke(bm, faces=tampas); bm.faces.ensure_lookup_table()
for f in pok['faces']:
    f.smooth = True
    for l in f.loops: l[uvb].uv = UV_LABIO
print('[tro] buracos das presas: bordas', len(borda), 'tampas', len(tampas), 'faces novas', len(pok['faces']), 'bordas que sobraram na boca', sum(1 for e in bm.edges if e.is_boundary and all(na_boca(v) for v in e.verts)))
bm.normal_update(); bm.to_mesh(me); bm.free(); me.update()

# ------------------------------------------------------------------ o lábio: o caminho de arestas mais perto do vinco, de canto a canto
g = Malha(); Qn = g.Q.copy()
ca, cb = (g.perto(c) for c in CANTOS); d = np.full(g.m, np.inf); pv = -np.ones(g.m, int); d[ca] = 0; h = [(0., ca)]
while h:
    x, i = heapq.heappop(h)
    if x > d[i]: continue
    if i == cb: break
    for y, _ in g.viz[i]:
        if Qn[y, 1] > -.29 or abs(Qn[y, 2] - zl(Qn[y, 0])) > .03: continue
        z = x + np.linalg.norm(Qn[y] - Qn[i]) * (1 + 90 * abs(Qn[y, 2] - zl(Qn[y, 0])))
        if z < d[y]: d[y] = z; pv[y] = i; heapq.heappush(h, (z, y))
vinco = [cb]
while vinco[-1] != ca: vinco.append(int(pv[vinco[-1]]))
vinco = vinco[::-1]; miolo = set(vinco[1:-1]); todo = set(vinco)
desvio = np.array([Qn[i, 2] - zl(Qn[i, 0]) for i in vinco]); print('[tro] vinco', len(vinco), 'vértices; fora da linha até', np.abs(desvio).max().round(4), 'média', np.abs(desvio).mean().round(4))
# de que lado do corte fica cada face: quem tem a aresta no sentido do caminho (canto direito dele -> esquerdo) está em cima
de_v = {}
for f, t in enumerate(g.tri):
    for v in t:
        if v in miolo: de_v.setdefault(int(v), []).append(f)
baixo_de = {}
for k in range(1, len(vinco) - 1):
    v, ant, seg = vinco[k], vinco[k - 1], vinco[k + 1]; leque = de_v[v]; lado_ = {}
    for f in leque:
        t = [int(x) for x in g.tri[f]]; arestas = {(t[0], t[1]), (t[1], t[2]), (t[2], t[0])}
        if (ant, v) in arestas or (v, seg) in arestas: lado_[f] = 1
        if (v, ant) in arestas or (seg, v) in arestas: lado_[f] = -1
    muda = True
    while muda:                              # o resto do leque herda o lado pela aresta comum (que não seja a do corte)
        muda = False
        for f in leque:
            if f in lado_: continue
            for h_ in leque:
                if h_ in lado_:
                    comum = (set(map(int, g.tri[f])) & set(map(int, g.tri[h_]))) - {v}
                    if comum and not (comum & {ant, seg}): lado_[f] = lado_[h_]; muda = True; break
    cz = lambda fs: np.mean([Qn[g.tri[f]].mean(0)[2] for f in fs]) if fs else float('nan')
    em_baixo = [f for f in leque if lado_.get(f, 1) < 0]; em_cima = [f for f in leque if lado_.get(f, 1) > 0]
    if not em_baixo or not em_cima or cz(em_baixo) > cz(em_cima): print(f'[tro] ATENÇÃO: leque estranho no lábio, vértice {k} x {Qn[v, 0]:.3f}: baixo {len(em_baixo)} ({cz(em_baixo):.4f}) cima {len(em_cima)} ({cz(em_cima):.4f}) sem lado {len(leque) - len(lado_)}')
    baixo_de[v] = set(em_baixo)
for i, dz in zip(vinco, desvio):
    if i in miolo: Qn[i, 2] -= float(np.clip(dz, -.006, .006))          # a linha do lábio fica lisa, sem puxar a malha
LABIO = np.array([Qn[i] for i in vinco]); print('[tro] lábio de', LABIO[0].round(3), 'a', LABIO[-1].round(3))

bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); uvb = bm.loops.layers.uv.active
for v in bm.verts: v.co = Qn[g.s[v.index]]
corta = []
for v_, fs in baixo_de.items():
    for f in fs:
        face = bm.faces[f]; corta.append((face, [x for x in face.verts if g.s[x.index] == v_]))
novos = []
for f, em in corta:
    for v in em:
        nv = bmesh.utils.face_vert_separate(f, v); novos.append(nv if nv is not None else v)
novos = list({v for v in novos if v.is_valid})
bmesh.ops.remove_doubles(bm, verts=novos, dist=1e-5); NUDGE = np.array((0, .0014, .0009))       # o lábio de baixo entra um fio por trás do de cima: nenhuma fresta
for v in novos:
    if v.is_valid: v.co += Vector(NUDGE)

# ------------------------------------------------------------------ olhos (tro_olhos.py). O Meshy entrega uma fenda de 3 x 2 cm no fundo da órbita: de três
# quartos ela some atrás do nariz e da sobrancelha. Cada órbita ganha uma chapa branca maior, que sai de baixo do beiral da sobrancelha, e por cima dela a
# pálpebra. Em repouso a pálpebra tapa o olho; aberta, o osso achata-a contra a beira de cima (e encolhe-a ao comprido) e ela some dentro da sobrancelha.
# As quatro cores (branco, orla, pálpebra, cílios) são amostras num canto livre da pintura: cada face tem os três cantos no meio da sua.
bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); bm.normal_update()
Vo = np.array([v.co[:] for v in bm.verts]); To = np.array([[l.vert.index for l in t] for t in bm.calc_loop_triangles()]); co_ = Vo[To].mean(1); To = To[(co_[:, 2] > 2.0) & (co_[:, 1] < .0) & (np.abs(co_[:, 0]) < .32)]          # a metade da frente da cabeça
OLHOS = TO.olhos(Vo, To); UV_TOM = TO.uv_tom(W, H); PALP = {}; CHAPA = {}
for (l_, c_), cor_, _ in TO.AMOSTRA.values(): px[l_:l_ + TO.LADO, c_:c_ + TO.LADO, :3] = cor_; RESERVA[l_:l_ + TO.LADO, c_:c_ + TO.LADO] = True
for L, sg in (('_E', 1), ('_D', -1)):
    ol = OLHOS[sg]; print('\n'.join(TO.relato(ol, sg)).replace('[olhos]', '[tro] olhos:'))
    if max(ol['med']['vista'][1.].values()) > .5: raise SystemExit(f'[tro] o olho{L} fechado deixa branco à vista (mm2): ' + str(ol['med']['vista'][1.]))
    for peca, guarda in (('chapa', CHAPA), ('palp', PALP)):
        P_, T_, tom = ol[peca]; vs = [bm.verts.new(p_) for p_ in P_]
        for t_, nome in zip(T_, tom):
            nf = bm.faces.new([vs[i] for i in t_]); nf.smooth = True
            for l in nf.loops: l[uvb].uv = UV_TOM[str(nome)]
        guarda[L] = dict(pts=np.array(P_, float), normal=np.array(ol['normal' if peca == 'chapa' else 'normal_palp'], float), topo=np.array(ol['topo'], float), baixo=np.array(ol['baixo'], float), plano=np.array(ol['plano'], float))
    print(f'[tro] olho{L}: chapa {len(ol["chapa"][1])} faces, pálpebra {len(ol["palp"][1])} faces; a pálpebra fecha de {PALP[L]["topo"].round(4)} para {PALP[L]["baixo"].round(3)}')
# Lasca na dobradiça da aba da frente da tanga: na beira dela, três vértices quase em linha (um da bainha, um a meio e o primeiro da aba) fazem um triângulo de 9 cm por 2 mm. A aba
# puxa uma ponta, a coxa a outra, e ele vira do avesso em quase todo passo (o traço do jogo pinta de preto o que vira). O vértice do meio funde-se no da aba e a lasca some.
bm.verts.ensure_lookup_table(); LASCA = (Vector((.14161, -.14984, .96986)), Vector((.13338, -.14325, .93692))); de, para = (min(bm.verts, key=lambda v: (v.co - p).length_squared) for p in LASCA)
if (de.co - LASCA[0]).length > .003 or (para.co - LASCA[1]).length > .003 or not any(para in e.verts for e in de.link_edges): raise SystemExit('[tro] a lasca da aba da frente não está onde estava: confira LASCA')
bmesh.ops.weld_verts(bm, targetmap={de: para}); print('[tro] lasca da aba da frente desfeita:', len(bm.verts), 'vértices')
# Triângulos de costas. A malha do Meshy traz, na palha da tanga, nas voltas de corda do pulso e em algumas pontas, triângulos de costas para fora: quem olha vê o avesso deles. O jogo
# não desenha costas, e o traço, que só desenha costas, pinta esses de preto: pontinhos pretos parados no corpo. A normal alisada não serve de juiz (na palha fina ela acompanha o
# erro): o juiz é a vista. De cada lado do triângulo saem 40 raios, e quem se vê mais por trás do que pela frente é virado. Os tapados dos dois lados ficam como estão.
arv = BVHTree.FromBMesh(bm); DIRS = np.random.RandomState(3).normal(size=(300, 3)); DIRS /= np.linalg.norm(DIRS, axis=1, keepdims=True); bm.normal_update(); vira = []
def a_vista(c, n): d = DIRS[DIRS @ n > .25][:40]; return sum(arv.ray_cast(Vector(c + v * .0003), Vector(v), 4.)[0] is None for v in d) / len(d)
for f in bm.faces:
    if f.calc_area() < 2e-6: continue
    c = np.array(f.calc_center_median()); n = np.array(f.normal); tras = a_vista(c, -n)
    if tras > .1 and tras - a_vista(c, n) > .1: vira.append(f)
print('[tro] triângulos de costas para fora, virados:', len(vira), 'com %.0f cm²' % (sum(f.calc_area() for f in vira) * 1e4)); bmesh.ops.reverse_faces(bm, faces=vira)
# Lâminas: alguns tufos da palha têm uma camada só e veem-se dos dois lados; de um deles o jogo mostraria as costas, em preto. Mede-se como o jogo desenha (as costas, 3,5 mm mais
# longe de quem olha, tapadas só pelo que está de frente para quem olha), de 96 lados em que a câmera pode estar, e quem mostra as costas em algum deles ganha um verso: uma cópia
# virada, 0,4 mm adiante, com vértices seus (a normal do verso aponta para o lado dele). O verso recebe, mais abaixo, o peso e o traço do vértice de que foi copiado (VERSO).
bm.normal_update(); bm.faces.ensure_lookup_table(); bm.faces.index_update(); bm.verts.index_update(); arv = BVHTree.FromBMesh(bm); FN = np.array([f.normal[:] for f in bm.faces]); FC = np.array([f.calc_center_median()[:] for f in bm.faces])
FA = np.array([f.calc_area() for f in bm.faces]); visto = np.zeros(len(bm.faces), int); VISTAS = np.array([(math.cos(e) * math.sin(a), -math.cos(e) * math.cos(a), math.sin(e)) for e in np.radians((-15, 5, 25, 45)) for a in np.radians(np.arange(24) * 15 + 4)])
for v in VISTAS:
    cos = FN @ v; vv = Vector(v)
    for k in np.where((cos < -.15) & (FA > 2e-6))[0]:
        de = FC[k] - v * .0035
        for salto in range(12):
            h = arv.ray_cast(Vector(de), vv, 6.)
            if h[0] is None: visto[k] += 1; break
            if cos[h[2]] > 0 or any(cos[q[2]] > 0 for q in arv.find_nearest_range(h[0], 6e-5)): break        # o segundo teste: lâminas de duas faces coladas, em que o raio só acha uma
            de = np.array(h[0]) + v * 2e-5
# As costas que só aparecem em movimento (dobras que a pele de ossos vira do avesso) estão na lista do tro_versos.py (`tudo.sh --versos`), pelo centro e pela normal do triângulo.
LISTA_V = os.path.join(AQUI, 'versos.json'); da_lista = set(); kf = KDTree(len(FC))
for k_, c_ in enumerate(FC): kf.insert(c_, k_)
kf.balance(); lista_ = json.load(open(LISTA_V, encoding='utf-8')) if os.path.exists(LISTA_V) else {}; pedidos = lista_.get('versos', []); do_avesso = set()
def da_malha(c_):                                                   # o centro e a normal: há pares de triângulos colados costas com costas, com o mesmo centro
    perto_ = [k_ for _, k_, _ in kf.find_range(c_[:3], 2e-4) if FN[k_] @ c_[3:6] > .5]; return max(perto_, key=lambda k_: float(FN[k_] @ c_[3:6])) if perto_ else None
da_lista = {da_malha(c_) for c_ in pedidos} - {None}; do_avesso = {da_malha(c_) for c_ in lista_.get('avessos', [])} - {None}
if len(da_lista) < len(pedidos) * .9: raise SystemExit('[tro] versos.json não é desta malha: só %d de %d triângulos achados. Apague-o e refaça com tudo.sh --versos' % (len(da_lista), len(pedidos)))
def cor_de(f): return np.mean([px[min(H - 1, max(0, int(u[1] * H))), min(W - 1, max(0, int(u[0] * W))), :3] for u in [meio_uv(f)] + [l[uvb].uv for l in f.loops]], 0)
def lamina(f):
    """Palha e corda da tanga, corda do pulso e do colar, cabelo: veem-se dos dois lados. A pele (azulada) e o musgo dela nunca ganham verso: costas de pele à vista são dobra (coisa
    de peso ou de movimento), e um verso ali deixaria uma lasca escura junto dela. Do rosto para a frente, nada: o rosto fica como foi conferido."""
    c = f.calc_center_median(); r, g2, b = cor_de(f)
    if b > r + .04 or g2 > max(r, b) + .03: return False
    return bool((.66 < c.z < 1.47 and abs(c.x) < .6) or .9 < abs(c.x) < 1.2 or (2.0 < c.z < 2.40 and abs(c.x) < .25 and c.y > -.25 and r > b + .05) or (c.z > 2.38 and abs(c.x) < .2 and r > b + .03 and max(r, g2, b) < .32))
def onde_(fs): return sorted((round(f.calc_center_median().x, 2), round(f.calc_center_median().y, 2), round(f.calc_center_median().z, 2)) for f in fs)
print('[tro] virados que são pele:', sum(1 for f in vira if cor_de(f)[2] > cor_de(f)[0] + .04), '| virados na cabeça ou no pescoço:', onde_(f for f in vira if f.calc_center_median().z > 2.05 and abs(f.calc_center_median().x) < .4))
cand = sorted(set(np.where(visto >= 1)[0]) | da_lista | do_avesso); verso = [bm.faces[k] for k in cand if lamina(bm.faces[k])]; recusa = [bm.faces[k] for k in cand if not lamina(bm.faces[k])]; antes_v = set(bm.verts)
# Quem tem verso, e quem a pele de ossos vira do avesso em movimento, não desloca o traço de lado (peso 0 nos cantos, mais abaixo). O passe de contorno do jogo pinta as costas de cada
# triângulo 3,5 mm mais longe e desloca-as de lado pela normal do vértice. Num triângulo virado do avesso a normal continua de frente, e o preto escorrega para cima do próprio verso; numa
# lâmina de uma camada só, vista de frente, a normal do verso aponta para longe e o lado para onde o preto sai muda a cada passo. Sem deslocamento, o preto fica atrás do verso, tapado.
SEM_TRACO = [(FC[k].copy(), FN[k].copy()) for k in cand if lamina(bm.faces[k]) or k in do_avesso]
print('[tro] virados do avesso em movimento (versos.json):', len(do_avesso), 'de', len(lista_.get('avessos', [])), '| deles sem verso (pele, rosto, cristal):', sum(1 for k in do_avesso if not lamina(bm.faces[k])), '| sem deslocamento de traço:', len(SEM_TRACO))
print('[tro] costas à vista sem verso (pele, rosto, cristal):', len(recusa), 'com %.0f cm²' % (sum(f.calc_area() for f in recusa) * 1e4), onde_(recusa))
gemeas = [x for x in bmesh.ops.duplicate(bm, geom=verso)['geom'] if isinstance(x, bmesh.types.BMFace)]; bmesh.ops.reverse_faces(bm, faces=gemeas); bm.normal_update()
VERSO = []
for v in {v for f in gemeas for v in f.verts}: de = v.co.copy(); v.co += sum((f.normal for f in v.link_faces), Vector()).normalized() * .0004; VERSO.append((np.array(v.co), np.array(de)))
if any(v in antes_v for f in gemeas for v in f.verts): raise SystemExit('[tro] o verso das lâminas ficou preso à frente')
print('[tro] lâminas da palha: costas à vista, parado, em', int((visto > 0).sum()), 'triângulos; em movimento (versos.json),', len(da_lista), 'de', len(pedidos), '; com verso novo', len(gemeas), 'com %.0f cm²' % (sum(f.calc_area() for f in gemeas) * 1e4), 'e', len(VERSO), 'vértices; perto dos olhos', sum(1 for a_, b_ in VERSO if b_[2] > 2.28 and b_[2] < 2.45 and b_[1] < -.2))
bm.normal_update(); bm.to_mesh(me); bm.free(); me.update()

# ================================================================== 2. a malha depois da cirurgia
g = Malha(); m = g.m; Q = g.Q; X, Y, Z = Q.T; C = g.C; r_, g_, b_ = C.T; mx = C.max(1); mn = C.min(1); sat = (mx - mn) / np.maximum(mx, .02); viz = g.viz
kd = KDTree(m)
for i in range(m): kd.insert(Q[i], i)
kd.balance()
def acha(p, tol=2e-4): c, i, dist = kd.find(Vector(p)); return i if dist < tol else None
labio_baixo = np.zeros(m, bool); labio_cima = np.zeros(m, bool); lab_b = []; lab_c = []; canto = [acha(LABIO[0]), acha(LABIO[-1])]
for p in LABIO[1:-1]:
    i = acha(p + NUDGE); j = acha(p)
    if i is None or j is None or i == j: raise SystemExit(f'[tro] lábio não achado em {p.round(4)}')
    labio_baixo[i] = True; labio_cima[j] = True; lab_b.append(i); lab_c.append(j)
print('[tro] lábio aberto:', int(labio_baixo.sum()), 'vértices de cada lado; cantos', canto)
def peso_labio(x): return 1 - .3 * suave(.085, .108, np.abs(np.asarray(x) + .005))
palp = {L: [acha(p) for p in PALP[L]['pts']] for L in PALP}; chapa = {L: [acha(p) for p in CHAPA[L]['pts']] for L in CHAPA}
if any(v is None for L in PALP for v in palp[L] + chapa[L]): raise SystemExit('[tro] peça dos olhos sem vértice na malha soldada')
palp = {L: np.array(v) for L, v in palp.items()}; chapa = {L: np.array(v) for L, v in chapa.items()}; dos_olhos = np.zeros(m, bool)
for L in PALP: dos_olhos[palp[L]] = True; dos_olhos[chapa[L]] = True
pr_ = g.ilha == g.principal; palha = (r_ > b_ * 1.15) & (mx > .2); branco = (mx > .8) & ((mx - mn) < .12) & (Z > 2.3) & (Z < 2.4) & (Y < -.25)
ids, cnt = np.unique(g.ilha, return_counts=True)

# ------------------------------------------------------------------ dedos: distância da ponta e juntas pelo meio da carne
dedo_de = {}; junta = {}
for L in ('_E', '_D'):
    D = np.stack([g.geodesica([g.perto(t)], .5) for t in PONTAS[L]]); dono = np.argmin(D, 0); dmin = D.min(0); dedo_de[L] = (dono, dmin)
    for j, nome in enumerate(DEDOS):
        c = [Q[(dono == j) & (np.abs(dmin - COMP[j] * f) < .018)].mean(0) for f in FRAC[1:]]
        junta[nome + L] = [Q[(dono == j) & (dmin < .016)].mean(0)] + c                       # ponta, dist, meio, nó
    print('[tro] dedos', L, {k2: [tuple(np.round(x, 3)) for x in v] for k2, v in junta.items() if k2.endswith(L)})

# ------------------------------------------------------------------ orelhas
orelha = {}
for L, sg in (('_E', 1), ('_D', -1)):
    q = pr_ & (sg * X > .2) & (sg * X < .36) & (Z > 2.32) & (Z < 2.42) & (Y < 0.) & (Y > -.25); i = np.where(q)[0]; t = i[np.argmax(sg * X[i])]
    d = g.geodesica([t], .34); pe = Q[np.abs(d - .185) < .014].mean(0); orelha[L] = (d, Q[t].copy(), pe); print('[tro] orelha', L, 'ponta', Q[t].round(3), 'pé', pe.round(3))

# ------------------------------------------------------------------ ossos
bpy.context.view_layer.objects.active = ro; bpy.ops.object.mode_set(mode='EDIT'); eb = ro.data.edit_bones
for velho in ('head_end', 'headfront'):
    if velho in eb: eb.remove(eb[velho])
for velho, novo in NOMES.items(): eb[velho].name = novo
for bn in eb: bn.use_connect = False


def osso(nome, h, t, pai): c = eb.new(nome); c.head = Vector(h); c.tail = Vector(t); c.parent = eb[pai] if pai else None; return c


osso('raiz', (0, 0, 0), (0, 0, .3), None); eb['quadril'].parent = eb['raiz']
osso('mandibula', EIXO_QUEIXO, (0, -.36, 2.12), 'cabeca'); osso('barriga', (0, .02, 1.56), (0, -.25, 1.56), 'coluna1')
# abas da tanga (a da frente e a de trás pendem soltas abaixo da virilha): o primeiro osso gira no eixo dos quadris, para a
# aba acompanhar a coxa que a empurra; o segundo dobra a ponta
yq, zq = float(eb['coxa_E'].head.y), float(eb['coxa_E'].head.z)
osso('tanga_F1', (0, yq, zq), (0, -.125, .90), 'quadril'); osso('tanga_F2', (0, -.125, .90), (0, -.115, .72), 'tanga_F1')
osso('tanga_T1', (0, yq, zq), (0, .318, .90), 'quadril'); osso('tanga_T2', (0, .318, .90), (0, .305, .72), 'tanga_T1')
# nádegas: de pé vão com a coxa, do mesmo ponto e com o mesmo giro (a pele fica como se fosse dela); sentado guardam o volume. Sem elas a carne de trás ia para a frente com
# as coxas, o corpo só encostava no chão com a bacia afundada nele e, visto por trás, o tronco acabava num corte reto, sem quadril nem cinto (tro_anima.py, canal 'na')
for L in ('_E', '_D'): h_ = eb['coxa' + L].head.copy(); osso('nadega' + L, h_, h_ + Vector((0, 0, -.25)), 'quadril')
EIXO = {}
for L, sg in (('_E', 1), ('_D', -1)):
    d, ponta, pe = orelha[L]; osso('orelha' + L, pe, ponta, 'cabeca')
    osso('sobrancelha' + L, (sg * .065, -.14, 2.385), (sg * .065, -.345, 2.385), 'cabeca')
    t = PALP[L]['topo']; osso('palpebra' + L, t, t + PALP[L]['baixo'] * .03, 'cabeca').align_roll(Vector(PALP[L]['plano']))        # Y fecha a pálpebra, Z sai da chapa, X corre pela beira de cima (tro_anima.palp)
    sh, el, wr = (np.array(eb[x + L].head) for x in ('braco', 'antebraco', 'mao'))
    osso('braco_t' + L, sh, sh + (el - sh) * .5, 'ombro' + L); meio = el + (wr - el) * .5; osso('antebraco_t' + L, meio, wr, 'antebraco' + L)
    nos = np.array([junta[d_ + L][3] for d_ in DEDOS[1:]]); eb['mao' + L].tail = Vector(nos.mean(0))
    for d_ in DEDOS:
        J = junta[d_ + L]; pai = 'mao' + L
        for f in range(3): osso(f'{d_}{f + 1}{L}', J[3 - f], J[2 - f], pai); pai = f'{d_}{f + 1}{L}'
    # pegada: o cabo passa pela palma, do mínimo para o indicador; a cabeça do porrete sai do lado do polegar
    ao_longo = unit(nos[0] - nos[3]); frente = unit(nos.mean(0) - wr); ao_longo = unit(ao_longo - frente * (ao_longo @ frente))
    palma = np.cross(ao_longo, frente); alvo = np.mean([junta[d_ + L][1] for d_ in DEDOS[1:]], 0) - nos.mean(0); palma = palma if palma @ alvo > 0 else -palma
    centro = nos.mean(0) - frente * .030 + palma * .100
    ext = unit(unit(el - sh) - unit(wr - el) * (unit(el - sh) @ unit(wr - el)))              # lado de fora do cotovelo
    EIXO[L] = dict(ao_longo=ao_longo, frente=frente, palma=palma, centro=centro, fora=ext, braco=unit(wr - el), punho=wr, cotovelo=el)
    print('[tro] pegada', L, {a: tuple(np.round(v, 3)) for a, v in EIXO[L].items()})
e = EIXO['_D']; osso('arma', e['centro'], e['centro'] + e['ao_longo'] * .3, 'mao_D')
pt = e['centro'] + e['ao_longo'] * (MIOLO - PEGA) * ESC_PORRETE; osso('ponta', pt, pt + e['ao_longo'] * .2, 'arma')
bpy.ops.object.mode_set(mode='OBJECT')
B = {bn.name: (np.array(bn.head_local), np.array(bn.tail_local), bn.parent.name if bn.parent else None) for bn in ro.data.bones}
nomes = list(B); ix = {a: i for i, a in enumerate(nomes)}

# ================================================================== 3. pesos (nos vértices soldados: nenhuma costura abre)
gn = {g_i.index: g_i.name if g_i.name in ix else NOMES.get(g_i.name, 'cabeca') for g_i in o.vertex_groups}; Wt = np.zeros((m, len(nomes)))
for v in me.vertices:
    for q in v.groups: Wt[g.s[v.index], ix[gn[q.group]]] += q.weight
semp = Wt.sum(1) < 1e-6; Wt /= np.maximum(Wt.sum(1, keepdims=True), 1e-9); lado = {'_E': X > 0, '_D': X < 0}


def passa(de, para, f):
    a = Wt[:, ix[de]] * f; Wt[:, ix[de]] -= a; Wt[:, ix[para]] += a
def toma(para, f):
    """Os vértices passam a seguir `para` na fração f."""
    global Wt
    Wt = Wt * (1 - f)[:, None]; Wt[:, ix[para]] += f


for L in ('_E', '_D'):
    sh, el, wr = B['braco' + L][0], B['antebraco' + L][0], B['mao' + L][0]
    u = ((Q - sh) @ unit(el - sh)) / np.linalg.norm(el - sh); passa('braco' + L, 'braco_t' + L, 1 - suave(.10, .75, u))
    u = ((Q - el) @ unit(wr - el)) / np.linalg.norm(wr - el); passa('antebraco' + L, 'antebraco_t' + L, suave(.25, .75, u))
    dono, d = dedo_de[L]
    for j, nome in enumerate(DEDOS):
        fal = [COMP[j] * f for f in FRAC]; q = (dono == j) & np.isfinite(d); fim = fal[3] + .020; tr = .022
        p3 = 1 - suave(fal[1] - tr, fal[1] + tr, d); p2 = (1 - suave(fal[2] - tr, fal[2] + tr, d)) - p3; p1 = (1 - suave(fim - .045, fim + .008, d)) - p3 - p2; t = np.where(q, p1 + p2 + p3, 0)
        Wt = Wt * (1 - t)[:, None]
        for f, x in ((1, p1), (2, p2), (3, p3)): Wt[:, ix[f'{nome}{f}{L}']] += np.where(q, np.maximum(x, 0), 0)
mao_v = np.zeros(m, bool)
for L in ('_E', '_D'): mao_v |= np.isfinite(dedo_de[L][1]) & (dedo_de[L][1] < .34)
A = g.alisa(Wt, 2); Wt = np.where(mao_v[:, None], A, Wt)                     # a palma não rasga entre um dedo e outro

# a cabeça é uma peça só (rosto, crânio, orelhas até o pé); a carne do pescoço acompanha aos poucos
zc = np.interp(Y, [-.40, -.22, -.12, 0., .10, .20], [2.045, 2.06, 2.14, 2.30, 2.40, 2.60]); rig = np.zeros(m); alvo = np.zeros((m, len(nomes)))
cab = (Z > zc) & (np.abs(X) < np.where(Z > 2.3, .19, .17))
for L in ('_E', '_D'): cab |= orelha[L][0] < .27
cab |= branco; rig[cab] = 1; alvo[cab, ix['cabeca']] = 1
Wt = np.where(rig[:, None] > 0, alvo, Wt)
for _ in range(7):
    A = g.alisa(Wt, 1); carne = (rig == 0) & pr_ & (Z > 1.93) & (np.abs(X) < .5); Wt = np.where(carne[:, None], A, Wt)

# mandíbula: o lado de baixo do corte (pela malha, não pela altura: o lábio de baixo passa por cima do de cima em
# alguns pontos), em leque em volta do eixo; no canto da boca a pele estica
dy, dz = EIXO_QUEIXO[1] - Y, EIXO_QUEIXO[2] - Z; phi = np.degrees(np.arctan2(dz, dy)); rr = np.hypot(dy, dz)
d_b = g.geodesica(np.where(labio_baixo)[0], .5); d_c = g.geodesica(np.where(labio_cima)[0], .5)
lado_b = np.where(np.isfinite(d_b), suave(-.02, .02, np.where(np.isfinite(d_c), d_c, 9.) - np.where(np.isfinite(d_b), d_b, 9.)), 0.)
wj = suave(.05, .11, rr) * (1 - suave(46, 66, phi)) * (1 - suave(.155, .20, np.abs(X))) * lado_b * (dy > 0) * ~palha * (Z > 2.0); wj[~pr_] = 0
for _ in range(2): wj = np.where(labio_cima, 0, np.where(labio_baixo, peso_labio(X), g.alisa(wj, 1)))
wj[canto] = .38; toma('mandibula', wj)
uvd = me.uv_layers[0].data; n_s = 0
for f in me.polygons:                       # nas tampas das presas, o lado de baixo do corte fica no tom do sulco da boca
    if all(abs(uvd[l].uv[0] - UV_LABIO[0]) < 1e-6 and abs(uvd[l].uv[1] - UV_LABIO[1]) < 1e-6 for l in f.loop_indices) and np.mean(lado_b[g.s[list(f.vertices)]]) > .5:
        n_s += 1
        for l in f.loop_indices: uvd[l].uv = UV_SULCO
print('[tro] faces das tampas no tom do sulco', n_s)
# orelhas, sobrancelhas e barriga
for L, sg in (('_E', 1), ('_D', -1)):
    toma('orelha' + L, 1 - suave(.08, .20, orelha[L][0]))
    d2 = ((X - sg * .065) / .050) ** 2 + ((Z - 2.388) / .024) ** 2 + ((Y + .335) / .045) ** 2; toma('sobrancelha' + L, np.where(pr_ & ~branco, .9 * np.exp(-d2 * 1.6), 0))
wb = np.exp(-((X / .30) ** 2 + ((Z - 1.58) / .25) ** 2)) * suave(.02, -.20, Y) * .85; toma('barriga', np.where(pr_ & (Z > 1.2) & (Z < 2.0), wb, 0))

# tanga: palha fundida às coxas e ao quadril; os pesos passam de uma coxa à outra sem degrau
tg = pr_ & palha & (Z > .66) & (Z < 1.47) & (np.abs(X) < .6)
for _ in range(10): A = g.alisa(Wt, 1); Wt = np.where(tg[:, None], A, Wt)
for L in ('_E', '_D'): passa('coxa' + L, 'nadega' + L, np.where(pr_, suave(.08, .22, Y) * suave(.76, .94, Z), 0.))         # as nádegas e a parte de trás do saiote
# a aba da frente é palha entre as coxas (e a pele do verso dela, só no vão das pernas); a de trás pende livre
SOLDA = .05; n_viz = np.zeros(m); np.add.at(n_viz, g.ed[:, 0], 1); np.add.at(n_viz, g.ed[:, 1], 1); TODOS = np.ones(m, bool); FAIXAS = {}
def janela(nome, pal):
    """Quanto cada ponto é da aba, só pelo lugar: tudo abaixo da bainha, nada acima dela nem fora da largura do pano (`pal`: os pontos que contam como palha)."""
    aX = np.abs(X); q, zt, jan = (Y < -.085, 1.02, np.where(pal, 1 - suave(.17, .21, aX), 1 - suave(.09, .12, aX))) if nome == 'F' else (Y > .285, 1.00, 1 - suave(.17, .20, aX))
    return np.where(q & (Z > .64) & (Z < zt), suave(zt, zt - .09, Z) * jan, 0.)
def solda(f):
    """O maior peso que não passa de f nem muda, ao longo da malha, mais do que tudo em SOLDA metros."""
    d = f.copy(); h = [(float(d[i]), int(i)) for i in np.where(pr_ & (d < 1))[0]]; heapq.heapify(h)
    while h:
        x, a = heapq.heappop(h)
        if x > d[a]: continue
        for y, e in viz[a]:
            if x + e / SOLDA < d[y]: d[y] = x + e / SOLDA; heapq.heappush(h, (d[y], y))
    return d
for nome in 'FT':
    f = np.where(pr_, janela(nome, palha), 0.)
    # A faixa do ajuste (por ela o tro_anima acha para onde a bainha e as coxas levam a aba): os pontos em que a janela passa de nada a tudo, no alto, junto à bainha, e nos vincos
    # escuros a meia altura da aba da frente. Cada um vai com a parte do peso que não é da aba, cortada nos quatro ossos do jogo (é para lá que a pele o puxa), e conta mais no meio
    # da passagem. Fica gravada no rig: a pele da aba pode ser acertada abaixo sem mexer no movimento dela.
    fx = np.where((f > .02) & (f < .98))[0]; da_aba = [ix['tanga_' + nome + '1'], ix['tanga_' + nome + '2']]; wv = Wt[fx] * (1 - f[fx])[:, None]; pt2 = suave(.93, .85, Z[fx])
    wv[:, da_aba[0]] += f[fx] * (1 - pt2); wv[:, da_aba[1]] += f[fx] * pt2; wv[wv < np.sort(wv, 1)[:, -4:-3]] = 0; wv /= wv.sum(1, keepdims=True); wv[wv <= .004] = 0; wv /= wv.sum(1, keepdims=True)
    wa = wv[:, da_aba].sum(1); wv[:, da_aba] = 0; fica = (wa > .03) & (wa < .97)
    FAIXAS[nome] = dict(p=Q[fx[fica]].tolist(), c=(wa * (1 - wa))[fica].tolist(), w=[{nomes[j]: float(x) for j, x in enumerate(w_) if x > 0} for w_ in wv[fica]])
    # Vinco: um traço escuro da pintura no meio da palha não passa por palha e, fora do vão das pernas, ficava com a coxa. A aba esticava até ele e o triângulo virava do avesso
    # (o traço do jogo o pinta de preto). Ponto cercado de aba é aba.
    pal = palha.copy()
    for _ in range(4):
        cheio = f > .5; n_ch = np.zeros(m); np.add.at(n_ch, g.ed[:, 0], cheio[g.ed[:, 1]]); np.add.at(n_ch, g.ed[:, 1], cheio[g.ed[:, 0]])
        fechou = pr_ & ~pal & (janela(nome, TODOS) > f + .02) & (n_ch >= .6 * np.maximum(n_viz, 1))
        if not fechou.any(): break
        pal |= fechou; f = np.where(pr_, janela(nome, pal), 0.)
    # Solda: no canto de cima a aba sai de dentro da pele da coxa, e o último ponto do pano fica a 4 mm do primeiro da pele. Um seguia a aba e o outro a coxa: o triângulo entre os
    # dois esticava vinte vezes. Ao longo da malha o peso da aba não vai de nada a tudo em menos de SOLDA metros: o canto fica preso à coxa, como costurado, e o pano solta-se dali.
    d = solda(f); presos = np.where(f - d > .02)[0]
    print('[tro] aba', nome, 'vértices', int((d > .5).sum()), 'na passagem', int(((d > .02) & (d <= .5)).sum()), '| faixa do ajuste', len(FAIXAS[nome]['p']), '| vincos fechados', int((pal & ~palha).sum()), '| presos pela solda', len(presos))
    f = d; toma('tanga_' + nome + '1', f); passa('tanga_' + nome + '1', 'tanga_' + nome + '2', suave(.93, .85, Z))

# colar: a corda vem fundida à pele do peito, do pescoço e do alto dos ombros. Com os pesos da pele, cada lado da seção dela seguia um
# osso (o de dentro o pescoço, o de fora a cabeça) e a corda virava um pano esticado quando a cabeça gira. Ela segue a pele em que
# pousa, com o mesmo peso em toda a seção: dobra e inclina como corda, sem alargar, e não fica no ar quando a cabeça baixa.
corda = pr_ & (r_ > b_ * 1.25) & (g_ > b_ * 1.08) & (g_ < r_ * .95) & (g_ > r_ * .62) & (mx > .34) & (Z > 2.0) & (Z < 2.37) & (np.abs(X) < .34) & (Y > -.30) & (Y < .26)
DA_CABECA = [ix[a] for a in nomes if a in ('cabeca', 'mandibula') or a.startswith(('orelha', 'sobrancelha', 'palpebra'))]
pele_c = np.where(pr_ & ~corda & (Z > 1.9) & (Z < 2.45) & (np.abs(X) < .5))[0]; kt = KDTree(len(pele_c))
for k_, i in enumerate(pele_c): kt.insert(Q[i], k_)
kt.balance(); wc = Wt.copy()
for i in np.where(corda)[0]: wc[i] = Wt[pele_c[kt.find(Vector(Q[i]))[1]]]
so_cab = [i for i in DA_CABECA if i != ix['cabeca']]; wc[:, ix['cabeca']] += np.where(corda, wc[:, so_cab].sum(1), 0.); wc[np.ix_(corda, so_cab)] = 0      # a boca que abre não leva a corda
for _ in range(16): A = g.alisa(np.where(corda[:, None], wc, 0.), 1); c_ = g.alisa(corda.astype(float), 1); wc = np.where(corda[:, None], A / np.maximum(c_[:, None], 1e-6), wc)
Wt = np.where(corda[:, None], wc / np.maximum(wc.sum(1, keepdims=True), 1e-9), Wt)
print('[tro] corda do colar', int(corda.sum()), 'vértices, z', Z[corda].min().round(2), Z[corda].max().round(2), '|x| até', np.abs(X[corda]).max().round(2), 'y', Y[corda].min().round(2), Y[corda].max().round(2))

# ilhas soltas: pedra, osso e cabelo são rígidos e seguem a pele de baixo; corda e nó seguem a pele ponto a ponto
corpo = np.where(pr_)[0]; kc = KDTree(len(corpo))
sem_aba = corpo[Wt[corpo][:, [ix[a] for a in nomes if a.startswith('tanga_')]].sum(1) < .02]; kb = KDTree(len(sem_aba))        # a pele sem aba: a bainha de onde a corda pende
for k_, i in enumerate(sem_aba): kb.insert(Q[i], k_)
kb.balance()
for k_, i in enumerate(corpo): kc.insert(Q[i], k_)
kc.balance(); cristal = np.zeros(m, bool); duro = np.zeros(m, bool)
for i_ in ids:
    if i_ == g.principal: continue
    vs = np.where(g.ilha == i_)[0]; c = Q[vs].mean(0); cor = C[vs].mean(0); pt_ = [kc.find(Vector(Q[v])) for v in vs]; dist = np.array([p[2] for p in pt_]); viz_c = corpo[[p[1] for p in pt_]]
    if dos_olhos[vs].any(): continue
    if c[2] > 2.28 and abs(c[0]) < .16: tipo = 'cabeca'; Wt[vs] = 0; Wt[vs, ix['cabeca']] = 1
    elif (cor[2] > cor[0] * 1.12 and cor.max() > .45) or (c[2] > 1.75 and c[2] < 2.12 and c[1] < -.12 and abs(c[0]) < .22) or c[0] > .95:
        tipo = 'rígida'; base_i = viz_c[dist <= np.percentile(dist, 30)]; w = Wt[base_i].mean(0); w[w < .08] = 0; Wt[vs] = w / w.sum(); duro[vs] = True
        if cor[2] > cor[0] * 1.12 and cor.max() > .45: cristal[vs] = True; tipo = 'cristal'
    else:
        tipo = 'mole'; Wt[vs] = Wt[viz_c]
        # As pontas do nó da cintura pendem sobre a aba da frente. Com o peso do vértice mais próximo, ponto a ponto, um anel da corda ficava com a bainha e o seguinte com a aba, e a
        # corda partia-se ali quando a aba balançava. Corda sobre uma aba segue a aba pela mesma janela da pele (a passagem fica contínua ao longo da corda) e o resto segue a bainha.
        for nome_ in 'FT':
            jn = janela(nome_, TODOS)[vs]
            if (jn > .02).sum() < 8: continue
            pt2 = suave(.93, .85, Z[vs]); Wt[vs] = Wt[sem_aba[[kb.find(Vector(Q[v]))[1] for v in vs]]] * (1 - jn)[:, None]; Wt[vs, ix['tanga_' + nome_ + '1']] += jn * (1 - pt2); Wt[vs, ix['tanga_' + nome_ + '2']] += jn * pt2
            tipo = 'corda ' + nome_; print('[tro] corda sobre a aba', nome_, ':', int((jn > .98).sum()), 'vértices com a aba,', int(((jn > .02) & (jn <= .98)).sum()), 'na passagem,', int((jn <= .02).sum()), 'com a bainha')
    if len(vs) > 60: print(f'[tro] ilha {len(vs):4d} {tipo:8s} centro {c.round(2)} cor {cor.round(2)} ->', {nomes[j]: round(float(Wt[vs[0], j]), 2) for j in np.argsort(-Wt[vs[0]])[:3] if Wt[vs[0], j] > .02})
verso_de = [(acha(a_), acha(b_)) for a_, b_ in VERSO]                # o verso de cada lâmina move-se com a frente dela
if any(a_ is None or b_ is None or a_ == b_ for a_, b_ in verso_de): raise SystemExit('[tro] verso de lâmina sem a frente')
for a_, b_ in verso_de: Wt[a_] = Wt[b_]; cristal[a_] = cristal[b_]
for L in PALP: Wt[palp[L]] = 0; Wt[palp[L], ix['palpebra' + L]] = 1; Wt[chapa[L]] = 0; Wt[chapa[L], ix['cabeca']] = 1
Wt /= np.maximum(Wt.sum(1, keepdims=True), 1e-9)
for g_i in list(o.vertex_groups): o.vertex_groups.remove(g_i)
gs = [o.vertex_groups.new(name=a) for a in nomes]; topo = np.argsort(-Wt, 1)[:, :4]
val = np.take_along_axis(Wt, topo, 1); val /= val.sum(1, keepdims=True)
for i in range(g.n):
    q = g.s[i]
    for j, x in zip(topo[q], val[q]):
        if x > .004: gs[j].add([i], float(x), 'REPLACE')

# ================================================================== 4. textura do corpo com a máscara
# a dobra da axila vem pintada de preto (o braço fechado sobre o tronco): com o braço erguido vira uma tarja. Fica no
# tom de sombra da pele em volta.
cen_f = Q[g.tri].mean(1); nf_ = np.cross(Q[g.tri[:, 1]] - Q[g.tri[:, 0]], Q[g.tri[:, 2]] - Q[g.tri[:, 0]]); nf_ /= np.maximum(np.linalg.norm(nf_, axis=1, keepdims=True), 1e-12)
caixa = (np.abs(cen_f[:, 0]) > .24) & (np.abs(cen_f[:, 0]) < .60) & (cen_f[:, 1] > -.16) & (cen_f[:, 1] < .30) & (cen_f[:, 2] > 1.82) & (cen_f[:, 2] < 2.04) & pr_[g.tri].all(1)
axila = np.where(caixa & (nf_[:, 2] < -.05))[0]
SOMBRA_PELE = np.array((.212, .258, .342)); n_ax = [0]
def clareia(y0, y1, x0, x1, q): b3 = px[y0:y1, x0:x1, :3]; q = q & (b3.max(-1) < .205); px[y0:y1, x0:x1, :3] = np.where(q[..., None], SOMBRA_PELE, b3); n_ax[0] += int(q.sum())
pinta(axila, g.uvl, clareia, .25); print('[tro] axila: faces', len(axila), 'texels clareados', n_ax[0])
# O preto continua em faces da prega que não olham para baixo (a de trás da axila aparece como um retângulo preto quando o braço sobe)
# e no resto da mancha na textura, que os mipmaps espalhariam pela pele vizinha. A mancha inteira vai para o tom de sombra: a partir do
# preto das faces da caixa, pelos texels pretos vizinhos, sem entrar em texel que uma face de fora da caixa usa (o traço preto do peito).
sem = np.zeros((H, W), bool); fora_ = np.zeros((H, W), bool)
def semeia(y0, y1, x0, x1, q): sem[y0:y1, x0:x1] |= q & (px[y0:y1, x0:x1, :3].max(-1) < .205)
def de_fora(y0, y1, x0, x1, q): fora_[y0:y1, x0:x1] |= q
pinta(np.where(caixa)[0], g.uvl, semeia, .0); pinta(np.where(~caixa)[0], g.uvl, de_fora, .0); pode_ = (px[..., :3].max(-1) < .205) & ~fora_; mancha = sem & pode_
for _ in range(300):
    c_ = mancha.copy(); c_[1:] |= mancha[:-1]; c_[:-1] |= mancha[1:]; c_[:, 1:] |= mancha[:, :-1]; c_[:, :-1] |= mancha[:, 1:]; c_ &= pode_
    if c_.sum() == mancha.sum(): break
    mancha = c_
mancha |= sem; px[mancha, :3] = SOMBRA_PELE; print('[tro] axila: preto que sobrava nas faces', int(sem.sum()), 'texels; mancha inteira', int(mancha.sum()))
# O branco do olho do Meshy fica atrás da chapa nova: vira fundo escuro de órbita, só nos texels das faces das órbitas. Entram também as amostras de cor dos olhos.
orb = np.where((np.abs(cen_f[:, 0]) < .12) & (cen_f[:, 1] < -.25) & (cen_f[:, 2] > 2.30) & (cen_f[:, 2] < 2.40) & pr_[g.tri].all(1))[0]; da_orbita = np.zeros((H, W), bool)
def marca_orbita(y0, y1, x0, x1, q): da_orbita[y0:y1, x0:x1] |= q
pinta(orb, g.uvl, marca_orbita, .3)
if any(fora_[l_:l_ + TO.LADO, c_:c_ + TO.LADO].any() for (l_, c_), _, _ in TO.AMOSTRA.values()): raise SystemExit('[tro] o canto das amostras de cor dos olhos está em uso por alguma face')
print('[tro] branco do olho do Meshy apagado:', TO.pinta(px, da_orbita), 'texels, nas', len(orb), 'faces das órbitas')
# As costas: o Meshy entrega-as num tom só. Ganham o desenho da frente, o manto de musgo, a espiral e as águas da galeria da Lapa e as cicatrizes (tro_pintura.py).
# As regiões saem dos pesos como eles ficam na malha (os quatro maiores de cada vértice), para a bancada (tro_pinta_ve.py) pintar igual.
Wt4 = np.zeros_like(Wt); np.put_along_axis(Wt4, topo, np.where(val > .004, val, 0.), 1); Wt4 /= np.maximum(Wt4.sum(1, keepdims=True), 1e-9)
print('[tro] costas pintadas (texels):', TP.costas(px, Q, g.tri, g.uvl, None, TP.regioes(Wt4, nomes, pr_)), '| atlas: texels usados e estendidos', TP.estende(px, np.arange(len(g.tri)), g.uvl, reserva=RESERVA))
me.uv_layers[0].data.foreach_set('uv', g.uvl.ravel()); me.update()
R_, G_, B_ = px[..., 0], px[..., 1], px[..., 2]; M_ = px[..., :3].max(-1); m_ = px[..., :3].min(-1)
musgo = (G_ > R_ * 1.12) & (G_ > B_ * 1.12); pele_t = (B_ >= R_ * .97) & ~musgo & (M_ > .06) & ~((M_ > .78) & (M_ - m_ < .12))
ACESO = 201 / 255              # os cristais acendem a um terço dos olhos (Goblin.shader: o brilho sobe de 0 a 1 entre alfa 0,72 e 0,90); alfa 1 fica para os olhos
alfa = np.where(pele_t, .5, 0.).astype(np.float32); cont = [0]
def brilho(y0, y1, x0, x1, q): alfa[y0:y1, x0:x1] = np.where(q, ACESO, alfa[y0:y1, x0:x1]); cont[0] += int(q.sum())
pinta(np.where(cristal[g.tri].all(1))[0], g.uvl, brilho)
for (l_, c_), _, a_ in TO.AMOSTRA.values(): alfa[l_:l_ + TO.LADO, c_:c_ + TO.LADO] = a_
print('[tro] texels que brilham: cristais', cont[0], '(alfa %.3f); olhos: as amostras de' % ACESO, TO.LADO, 'texels de lado (alfa 1)')


def salva(nome, a):
    im = bpy.data.images.new(nome, a.shape[1], a.shape[0], alpha=True); im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(a.astype(np.float32).ravel()); im.filepath_raw = os.path.join(OUT, nome + '.png'); im.file_format = 'PNG'; im.save(); return im
fim = px.copy(); fim[..., 3] = alfa; ic = salva('troll_cor', fim)

# ================================================================== 5. normais: lisas pelos vértices soldados; cristal em facetas
def normais(ob, facetas=None, liso=None, fixas=None):
    me2 = ob.data; n2 = len(me2.vertices); P2 = np.empty(n2 * 3); me2.vertices.foreach_get('co', P2); P2 = P2.reshape(-1, 3); l2 = np.empty(len(me2.loops), int); me2.loops.foreach_get('vertex_index', l2)
    ch = {}; s2 = np.array([ch.setdefault(tuple(np.round(p, 5)), len(ch)) for p in P2]); t = l2.reshape(-1, 3); fn = np.cross(P2[t[:, 1]] - P2[t[:, 0]], P2[t[:, 2]] - P2[t[:, 0]])
    N = np.zeros((len(ch), 3))
    for k_ in range(3): np.add.at(N, s2[t[:, k_]], fn)
    N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12); ln = N[s2[l2]]
    if facetas is not None:
        fu = fn / np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12); q = facetas(s2, t); ln = np.where(np.repeat(q, 3)[:, None], np.repeat(fu, 3, axis=0), ln)
    if fixas is not None: q, nx = fixas; ln = np.where(np.repeat(q, 3)[:, None], np.repeat(nx, 3, axis=0), ln)          # faces com a mesma normal em todos os cantos (os olhos)
    for p in me2.polygons: p.use_smooth = True
    me2.use_auto_smooth = True; me2.normals_split_custom_set([tuple(x) for x in ln]); me2.update()
# A chapa do olho tem uma normal só, de frente (o branco nunca cai na sombra); a pálpebra, a do plano dela, virada para baixo como o teto da órbita (escurece com a pele em volta).
fx_q = np.zeros(len(g.tri), bool); fx_n = np.zeros((len(g.tri), 3))
for L in PALP:
    for ids_, pc_ in ((palp[L], PALP[L]), (chapa[L], CHAPA[L])): q_ = np.isin(g.tri, ids_).all(1); fx_q |= q_; fx_n[q_] = pc_['normal']
normais(o, lambda s2, t: cristal[g.tri].all(1), fixas=(fx_q, fx_n)); print('[tro] faces dos olhos com normal fixa:', int(fx_q.sum()))

# ================================================================== 6. porrete e peças da boca
bpy.ops.import_scene.gltf(filepath=os.path.join(FONTE, 'porrete.glb')); po = [x for x in bpy.context.selected_objects if x.type == 'MESH'][0]
for x in list(bpy.context.selected_objects):
    if x is not po: bpy.data.objects.remove(x)
bpy.ops.object.select_all(action='DESELECT'); po.select_set(True); bpy.context.view_layer.objects.active = po; po.parent = None; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
pm_ = po.data; PP = np.empty(len(pm_.vertices) * 3); pm_.vertices.foreach_get('co', PP); PP = PP.reshape(-1, 3)
cabo = np.abs(PP[:, 2] - PEGA) < .07; eixo_c = PP[cabo, :2].mean(0); raio_c = float(np.median(np.linalg.norm(PP[cabo, :2] - eixo_c, axis=1))) * ESC_PORRETE; print('[tro] cabo: raio', round(raio_c, 3), 'eixo', eixo_c.round(3))
e = EIXO['_D']; GIRO = math.radians(-70); c_, s_ = math.cos(GIRO), math.sin(GIRO); xa = e['frente'] * c_ + e['palma'] * s_; ya = np.cross(e['ao_longo'], xa)
Mp = np.stack([xa, ya, e['ao_longo']], 1); PP = (PP - (eixo_c[0], eixo_c[1], PEGA)) * ESC_PORRETE @ Mp.T + e['centro']; pm_.vertices.foreach_set('co', PP.ravel()); pm_.update()
ipo = [i for i in bpy.data.images if i.name.startswith('Image_0')][0]; Wp, Hp = ipo.size; pp = np.empty(Wp * Hp * 4, np.float32); ipo.pixels.foreach_get(pp); pp = pp.reshape(Hp, Wp, 4)
NP = 1024; FA = 896        # o porrete ocupa as 896 linhas de baixo; as amostras de cor das peças, as 128 de cima
iy = (np.arange(FA) + .5) * Hp / FA; ixx = (np.arange(NP) + .5) * Wp / NP; b2 = Wp // NP
peq = pp[:Hp // b2 * b2, :Wp // b2 * b2, :3].reshape(Hp // b2, b2, Wp // b2, b2, 3).mean((1, 3)); peq = peq[np.clip((iy / b2).astype(int), 0, peq.shape[0] - 1)][:, np.clip((ixx / b2).astype(int), 0, peq.shape[1] - 1)]
tp = np.zeros((NP, NP, 4), np.float32); tp[:FA, :, :3] = peq; cr = (peq[..., 2] > peq[..., 0] * 1.12) & (peq.max(-1) > .42); tp[:FA, :, 3] = cr * ACESO
for nome, k_ in SW.items(): tp[FA:, k_ * 128:(k_ + 1) * 128, :3] = COR_SW[nome]
ipc = salva('troll_pecas', tp); print('[tro] cristais do porrete: texels', int(cr.sum()))
uvp = pm_.uv_layers[0]; uvp.name = 'UVMap'; uu = np.empty(len(pm_.loops) * 2); uvp.data.foreach_get('uv', uu); uu = uu.reshape(-1, 2); uu[:, 1] *= FA / NP; uvp.data.foreach_set('uv', uu.ravel())
po.name = pm_.name = 'pc_porrete'; vg = po.vertex_groups.new(name='arma'); vg.add(range(len(pm_.vertices)), 1., 'REPLACE')
# cristais do porrete em facetas, o resto liso
lp = np.empty(len(pm_.loops), int); pm_.loops.foreach_get('vertex_index', lp); cu = uu.reshape(-1, 3, 2).mean(1); crf = cr[np.clip((cu[:, 1] * NP).astype(int), 0, FA - 1), np.clip((cu[:, 0] * NP).astype(int), 0, NP - 1)]
normais(po, lambda s2, t: crf)


class Peca:
    """Malha feita por código: anéis de pontos ligados por faces, cada face com a sua amostra de cor e o seu osso."""
    def __init__(p): p.v = []; p.f = []; p.t = []; p.w = []
    def anel(p, pts, w): i = len(p.v); p.v += [tuple(map(float, x)) for x in pts]; p.w += [w] * len(pts) if isinstance(w, dict) else list(w); return list(range(i, i + len(pts)))
    def liga(p, a, c, t, fecha=True):
        for i in range(len(a) if fecha else len(a) - 1): j = (i + 1) % len(a); p.f.append((a[i], a[j], c[j], c[i])); p.t.append(t)
    def tampa(p, a, t, inv=False): p.f.append(tuple(reversed(a)) if inv else tuple(a)); p.t.append(t)
    def malha(p, nome, para_dentro=False, traco=.5):
        me2 = bpy.data.meshes.new(nome); me2.from_pydata(p.v, [], p.f); bm2 = bmesh.new(); bm2.from_mesh(me2); bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces[:])
        if para_dentro: bmesh.ops.reverse_faces(bm2, faces=bm2.faces[:])
        bmesh.ops.triangulate(bm2, faces=bm2.faces[:]); bm2.to_mesh(me2); bm2.free()
        ob = bpy.data.objects.new(nome, me2); bpy.context.scene.collection.objects.link(ob); uvm = me2.uv_layers.new(name='UVMap').data
        # a triangulação pode trocar a ordem das faces: a amostra de cada uma vem do ponto mais perto do meio dela
        cen = np.array([np.mean([p.v[i] for i in f], 0) for f in p.f]); kf = KDTree(len(cen))
        for i, c in enumerate(cen): kf.insert(c, i)
        kf.balance()
        for f in me2.polygons:
            t = p.t[kf.find(f.center)[1]]; f.use_smooth = True
            for l in f.loop_indices: uvm[l].uv = ((SW[t] + .5) / 8, (FA + 64) / NP)
        for b_ in sorted({k for w in p.w for k in w}): ob.vertex_groups.new(name=b_)
        for i, w in enumerate(p.w):
            for b_, x in w.items(): ob.vertex_groups[b_].add([i], x, 'REPLACE')
        ob['traco'] = traco; print('[tro]', nome, 'tris', len(me2.polygons)); return ob


CAB, MAN = {'cabeca': 1.}, {'mandibula': 1.}; WJ = Wt[:, ix['mandibula']] / np.maximum(Wt.sum(1), 1e-9)


PRESAS = ((.080, .0180, 2.188, 2.266, .079, -.337, -.3455, -.341), (-.104, .0170, 2.188, 2.266, -.101, -.337, -.3455, -.341),
          (.046, .0098, 2.200, 2.233, .045, -.334, -.337, -.335), (-.077, .0098, 2.200, 2.233, -.079, -.334, -.337, -.335))


def presas():
    """As quatro presas da mandíbula, no lugar e com a frente das que vieram fundidas ao rosto."""
    p = Peca()
    for xb, r0, zb_, zt, xt, f0, f1, f2 in PRESAS:
        grande = r0 > .012; lados = 10 if grande else 8; K = 10; z0 = zb_ - .020; w = float(peso_labio(xb)); pesos = {'mandibula': w, 'cabeca': 1 - w} if w < .995 else MAN; ant = None
        for k_ in range(K + 1):
            u = k_ / K; z = z0 + (zt - z0) * u; raiz = max(0., 1 - u / .24); r = r0 * (1 - u) ** .72 * math.sqrt(max(.02, 1 - raiz ** 2.2)); xc = xb + (xt - xb) * u; yf = f0 * (1 - u) ** 2 + 2 * f1 * u * (1 - u) + f2 * u * u + .024 * raiz ** 1.6
            if k_ == K: an = p.anel([(xc, yf + .003, z)], pesos); [p.f.append((ant[i], ant[(i + 1) % lados], an[0])) or p.t.append('osso') for i in range(lados)]; break
            an = p.anel([(xc + r * math.cos(a), yf + r * .92 * (1 + math.sin(a)), z) for a in np.linspace(0, 2 * math.pi, lados, endpoint=False)], pesos)
            if ant: p.liga(ant, an, 'osso_s' if k_ <= 1 else 'osso')
            else: p.tampa(an, 'osso_s', inv=True)
            ant = an
    return p.malha('pc_presas', traco=.62)


def boca():
    """Por dentro: um saco que nasce na borda dos lábios (ponto a ponto, com os mesmos pesos) e fecha na garganta, a
    língua e os dentes. Fechada, some atrás dos lábios; aberta, é o que se vê lá dentro."""
    p = Peca(); n_ = len(vinco); cima_i = [canto[0]] + lab_c + [canto[1]]; baixo_i = [canto[0]] + lab_b + [canto[1]]
    laco = cima_i + baixo_i[-2:0:-1]; sinal = np.array([1.] * n_ + [-1.] * (n_ - 2)); sinal[0] = sinal[n_ - 1] = 0; P0 = Q[laco]; wl = WJ[laco]; cx = -.005; zc = float(zl(0)); prof = (0, .16, .40, .70, 1.); aneis = []
    for t in prof:
        x = cx + (P0[:, 0] - cx) * (1 - .58 * t); y = P0[:, 1] * (1 - t) + (-.185) * t + .003 * (t > 0)
        z = P0[:, 2] + (zc - .012 - P0[:, 2]) * t * .7 + sinal * .034 * math.sin(math.pi * min(1, t * 1.25) * .8) * (1 - np.clip(np.abs(P0[:, 0] - cx) / .125, 0, 1) ** 2)
        w = np.where(sinal > 0, wl * (1 - t), np.where(sinal < 0, wl * (1 - .45 * t), wl * (1 - .5 * t)))
        aneis.append(p.anel(np.stack([x, y, z], 1), [{'mandibula': float(a), 'cabeca': float(1 - a)} for a in w]))
    for k_, (a, c) in enumerate(zip(aneis[:-1], aneis[1:])): p.liga(a, c, 'garganta' if k_ == len(prof) - 2 else 'boca')
    meio = p.anel([np.mean([p.v[i] for i in aneis[-1]], 0)], {'mandibula': .3, 'cabeca': .7})[0]
    for i in range(len(laco)): p.f.append((aneis[-1][i], aneis[-1][(i + 1) % len(laco)], meio)); p.t.append('garganta')
    sacola = p.malha('pc_boca', para_dentro=True, traco=0.)
    o_ = np.argsort(LABIO[:, 0]); yl = lambda x: float(np.interp(x, LABIO[o_, 0], LABIO[o_, 1])); zb = lambda x: float(np.interp(x, LABIO[o_, 0], LABIO[o_, 2]))
    d = Peca()
    for i in range(6):                        # dentes de cima (cabeça) e de baixo (mandíbula), blocos tortos
        for cima_ in (True, False):
            x = cx + (i - 2.5) * (.0136 if cima_ else .0124) + .0010 * ((i * 7) % 3 - 1); la = .0058 if cima_ else .0052; y = yl(x) + (.019 if cima_ else .022) + .0022 * (i - 2.5) ** 2; z = zb(x)
            z0, z1 = (z + .003, z - .017 - .003 * (i % 2)) if cima_ else (z - .014, z + .008 + .002 * (i % 2)); w = CAB if cima_ else MAN
            a = d.anel([(x - la, y - .004, z0), (x + la, y - .004, z0), (x + la, y + .007, z0), (x - la, y + .007, z0)], w); b_ = d.anel([(x - la * .8, y - .0035, z1), (x + la * .8, y - .0035, z1), (x + la * .8, y + .005, z1), (x - la * .8, y + .005, z1)], w)
            d.liga(a, b_, 'osso'); d.tampa(b_, 'osso_s', inv=not cima_); d.tampa(a, 'gengiva', inv=cima_)
    ant = None                                # língua
    for k_ in range(8):
        t = k_ / 7; y = yl(cx) + .020 + .120 * t; la = .012 + .026 * math.sin(math.pi * min(1, .18 + t * 1.1) * .5); al = .005 + .008 * math.sin(math.pi * (.1 + .8 * t)); z = zc - .024 + .006 * t
        an = d.anel([(cx + la * math.cos(a), y - (.012 * (1 - abs(math.cos(a))) if k_ == 0 else 0), z + al * math.sin(a) * (1.2 if math.sin(a) > 0 else .5)) for a in np.linspace(0, 2 * math.pi, 8, endpoint=False)], MAN)
        if ant: d.liga(ant, an, 'lingua')
        else: d.tampa(an, 'lingua', inv=True)
        ant = an
    d.tampa(ant, 'lingua'); return sacola, d.malha('pc_dentes', traco=.3)


pc_p = presas(); pc_b, pc_d = boca()
for x in (pc_p, pc_d, pc_b): normais(x)


# ================================================================== 7. traço, materiais, LOD
def traco(ob, val):
    vc = ob.data.color_attributes.new('traco', 'FLOAT_COLOR', 'CORNER'); l2 = np.empty(len(ob.data.loops), int); ob.data.loops.foreach_get('vertex_index', l2); e_ = np.asarray(val, float)[l2] if np.ndim(val) else np.full(len(l2), float(val))
    vc.data.foreach_set('color', np.stack([e_, e_, e_, np.ones(len(e_))], 1).astype(np.float32).ravel())


# a linha de cada parte: cheia no corpo, fina em dente, cabelo, palha, cristal e ponta de dedo; nenhuma nos olhos
tr = np.ones(m); tr[palha] = .72; tr[~pr_] = .55; tr[cristal] = .5; tr[(Z > 2.4) & (np.abs(X) < .16)] = np.minimum(tr[(Z > 2.4) & (np.abs(X) < .16)], .6); tr[(Z > 2.05) & (Z < 2.42) & (Y < -.2) & (np.abs(X) < .17) & pr_] = .85
for L in ('_E', '_D'): tr = np.where(np.isfinite(dedo_de[L][1]), np.minimum(tr, .62 + .38 * suave(.05, .30, dedo_de[L][1])), tr); tr[palp[L]] = 0; tr[chapa[L]] = 0
tr[branco] = 0
# Em volta dos olhos não há linha. Com a espessura do resto do rosto, o traço do beiral da sobrancelha descia 7 mm por cima do branco: de frente tapava um décimo do olho
# e, de cima ou do outro lado do nariz, mais de metade dele (à distância de jogo, um dos dois pixels de altura que o olho tem). Uma linha fina não serve: sai em lascas, que
# cintilam sobre o branco. O peso é zero a menos de 8 mm da chapa e volta ao do rosto a 20 mm dela.
for L in PALP:
    pts_ = np.vstack([CHAPA[L]['pts'], PALP[L]['pts']]); ia = np.where((np.abs(Q - pts_.mean(0)) < .08).all(1))[0]
    d3 = np.array([np.linalg.norm(pts_ - q_, axis=1).min() for q_ in Q[ia]]); antes_ = tr[ia].copy(); tr[ia] = tr[ia] * suave(.008, .020, d3)
    print(f'[tro] sem traço em volta do olho{L}: {int(((d3 < .008) & (antes_ > 0)).sum())} vértices a zero, {int(((d3 >= .008) & (d3 < .020) & (antes_ > 0)).sum())} na passagem')
for a_, b_ in verso_de: tr[a_] = 0
traco(o, tr[g.s])
cen_ = np.array([p_.center[:] for p_ in o.data.polygons]); nor_ = np.array([p_.normal[:] for p_ in o.data.polygons]); kp = KDTree(len(cen_))        # os cantos dos triângulos sem deslocamento (SEM_TRACO, mais acima)
for k_, c_ in enumerate(cen_): kp.insert(c_, k_)
kp.balance(); vc_ = o.data.color_attributes['traco']; cor_ = np.empty(len(o.data.loops) * 4, np.float32); vc_.data.foreach_get('color', cor_); cor_ = cor_.reshape(-1, 4); sem_ = 0
for c_, n_ in SEM_TRACO:
    for _, k_, _ in kp.find_range(c_, 2e-4):
        if nor_[k_] @ n_ > .5: cor_[list(o.data.polygons[k_].loop_indices), :3] = 0; sem_ += 1
vc_.data.foreach_set('color', cor_.ravel()); print('[tro] triângulos sem deslocamento de traço:', sem_, 'de', len(SEM_TRACO))
if sem_ < len(SEM_TRACO) * .98: raise SystemExit('[tro] triângulos sem deslocamento de traço não achados na malha final')
cu = uu.reshape(-1, 3, 2).mean(1); traco(po, np.repeat(np.where(crf, .5, 1.), 3)[np.argsort(np.argsort(lp, kind='stable'), kind='stable')] if False else 1.)
for x in (pc_p, pc_d, pc_b): traco(x, x['traco'])


def material(nome, im):
    mt = bpy.data.materials.new(nome); mt.use_nodes = True; t = mt.node_tree.nodes.new('ShaderNodeTexImage'); t.image = im; mt.node_tree.links.new(t.outputs['Color'], mt.node_tree.nodes['Principled BSDF'].inputs['Base Color']); return mt
me.materials.clear(); me.materials.append(material('troll', ic)); mp = material('troll_pecas', ipc)
for x in (po, pc_p, pc_d, pc_b): x.data.materials.clear(); x.data.materials.append(mp)
md = o.modifiers.get('Armature') or next((x for x in o.modifiers if x.type == 'ARMATURE'), None)
if md is None: md = o.modifiers.new('rig', 'ARMATURE')
md.object = ro; o.parent = ro


def copia(ob, nome):
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob; bpy.ops.object.duplicate(); c = bpy.context.object; c.name = c.data.name = nome; return c
def junta_(lista, nome):
    bpy.ops.object.select_all(action='DESELECT')
    for x in lista: x.select_set(True)
    bpy.context.view_layer.objects.active = lista[0]; bpy.ops.object.join(); c = bpy.context.object; c.name = c.data.name = nome; c.parent = ro
    for x in list(c.modifiers): c.modifiers.remove(x)
    a = c.modifiers.new('rig', 'ARMATURE'); a.object = ro; return c
def decima(ob, razao):
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob; dm = ob.modifiers.new('dec', 'DECIMATE'); dm.ratio = razao
    bpy.ops.object.modifier_move_to_index(modifier='dec', index=0); bpy.ops.object.modifier_apply(modifier='dec')


def quatro(ob):
    """O Unity guarda quatro ossos por vértice: aqui ficam os quatro maiores, com a soma acertada, em vez de ele cortar por conta própria."""
    corte = 0
    for v in ob.data.vertices:
        g = sorted(((x.group, x.weight) for x in v.groups), key=lambda x: -x[1])
        for i, _ in g[4:]: ob.vertex_groups[i].remove([v.index]); corte += 1
        t = sum(w for _, w in g[:4])
        if t > 1e-9:
            for i, w in g[:4]: ob.vertex_groups[i].add([v.index], w / t, 'REPLACE')
    return corte


def so_olhos(ob, fica):
    """Deixa na malha só as peças dos olhos (fica) ou tudo menos elas: são as faces com os três cantos numa das amostras de cor. Devolve quantas são."""
    me2 = ob.data; uv2 = np.empty(len(me2.loops) * 2); me2.uv_layers[0].data.foreach_get('uv', uv2); uv2 = uv2.reshape(-1, 3, 2); pts = np.array(list(UV_TOM.values()))
    q = (np.abs(uv2[:, :, None, :] - pts[None, None]).max(-1) < 1e-5).any(-1).all(1); b2 = bmesh.new(); b2.from_mesh(me2); b2.faces.ensure_lookup_table()
    bmesh.ops.delete(b2, geom=[f for f in b2.faces if bool(q[f.index]) != fica], context='FACES'); b2.to_mesh(me2); b2.free(); me2.update(); return int(q.sum())


# A malha de longe: o corpo é dizimado sem os olhos (peças pequenas, que a dizimação desfaria), eles à parte e menos, e cada face deles volta a ter os três cantos numa amostra
# de cor (com os cantos em amostras diferentes a placa de vídeo escolheria um mipmap alto e traria cor de fora).
lod = copia(o, 'troll_lod'); ol_ = copia(o, 'troll_olhos_lod'); n_ol = so_olhos(lod, False); so_olhos(ol_, True); decima(lod, .21); decima(ol_, .30)
uv2 = np.empty(len(ol_.data.loops) * 2); ol_.data.uv_layers[0].data.foreach_get('uv', uv2); uv2 = uv2.reshape(-1, 3, 2); pts = np.array(list(UV_TOM.values()))
uv2[:] = pts[np.linalg.norm(uv2.mean(1)[:, None] - pts[None], axis=-1).argmin(1)][:, None]; ol_.data.uv_layers[0].data.foreach_set('uv', uv2.ravel()); n_ol2 = len(ol_.data.polygons)
lod = junta_([lod, ol_], 'troll_lod'); print('[tro] malha de longe: olhos', n_ol, '->', n_ol2, 'faces; pesos além do quarto osso cortados', quatro(lod))
# A medida dos movimentos (o rosto que cede diante do ombro, a mão no corpo, o chão; tro_anima.py) usa uma malha rala do corpo. É feita sem os versos, para que ela, e os movimentos
# que dependem dela, não mudem quando a lista dos versos muda.
med = copia(o, 'troll_medida'); bm_ = bmesh.new(); bm_.from_mesh(med.data); dos_versos = {tuple(np.round(a_, 5)) for a_, b_ in VERSO}
bmesh.ops.delete(bm_, geom=[v for v in bm_.verts if tuple(np.round(v.co, 5)) in dos_versos], context='VERTS'); bm_.to_mesh(med.data); bm_.free(); med.data.update(); so_olhos(med, False)        # nem os olhos
decima(med, .21); quatro(med); print('[tro] malha da medida: tris', len(med.data.polygons))
pl = copia(po, 'pc_porrete_lod'); decima(pl, .30); pl2 = copia(pc_p, 'pc_presas_lod')
pecas = junta_([po, pc_p, pc_d, pc_b], 'troll_pecas'); pecas_lod = junta_([pl, pl2], 'troll_pecas_lod')
print('[tro] tris', len(me.polygons), 'lod', len(lod.data.polygons), 'peças', len(pecas.data.polygons), 'lod', len(pecas_lod.data.polygons), 'ossos', len(B), 'sem peso de origem', int(semp.sum()))
for x in (lod, pecas_lod, med): x.hide_set(True); x.hide_render = True
ro['faixas'] = json.dumps(FAIXAS)
ro['eixos'] = {L: {a: list(map(float, v)) for a, v in e.items()} for L, e in EIXO.items()}
ro['labio'] = [list(map(float, p)) for p in LABIO]; ro['porrete'] = dict(raio=raio_c, ponta=float((MIOLO - PEGA) * ESC_PORRETE), topo=float((.475 - PEGA) * ESC_PORRETE), pe=float((-.475 - PEGA) * ESC_PORRETE))
# os vértices dos versos ficam marcados na malha (o tro_versos.py não os mede)
vp = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get('co', vp); dos_versos = {tuple(np.round(a_, 5)) for a_, b_ in VERSO}; marca = o.data.attributes.new('verso', 'BOOLEAN', 'POINT')
marca.data.foreach_set('value', [tuple(np.round(p_, 5)) in dos_versos for p_ in vp.reshape(-1, 3)]); print('[tro] vértices de verso marcados:', sum(d.value for d in marca.data), 'de', len(VERSO))
for x in (o, lod, med): print('[tro] abas em arco em', x.name, ': %d vértices, de %.3f a %.3f m' % AB.arqueia(x, x is o))        # por último: tudo acima reconhece os triângulos pelo lugar de antes (guardado em 'co0')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'troll.blend')); print('[tro] rig pronto')
