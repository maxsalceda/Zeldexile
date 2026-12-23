"""Rig do Mapinguari, o ciclope do Observatório do Sol, a partir do modelo do Meshy (Art/Meshy/mapinguari_fonte).
O rig do Meshy só tem 22 ossos: aqui entram mandíbula, dedos (três falanges, dois no polegar mais a base), torção de
braço e antebraço, ombreiras e joelheiras de pedra (rígidas, cada uma com o seu osso), tanga em quatro ossos e os
encaixes da espada, do escudo e do olho. A espada e o escudo nascem aqui, com textura de pedra pintada por código.
A textura do corpo ganha a máscara do shader de criatura (alfa 0,5 = pele; 1 = a íris, que brilha).
Uso: blender -b --factory-startup --python map_rig.py   -> Builds/mapinguari/mapinguari.blend, _cor.png, _pedra.png"""
import heapq, math, os
import numpy as np
import bmesh, bpy
from mathutils import Vector

AQUI = os.path.dirname(os.path.abspath(__file__))
FONTE = os.path.abspath(os.path.join(AQUI, '..', '..', 'Art', 'Meshy', 'mapinguari_fonte'))
OUT = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'mapinguari')); os.makedirs(OUT, exist_ok=True)
NOMES = dict(Hips='quadril', Spine02='coluna1', Spine01='coluna2', Spine='torax', neck='pescoco', Head='cabeca',
             LeftShoulder='ombro_E', LeftArm='braco_E', LeftForeArm='antebraco_E', LeftHand='mao_E',
             RightShoulder='ombro_D', RightArm='braco_D', RightForeArm='antebraco_D', RightHand='mao_D',
             LeftUpLeg='coxa_E', LeftLeg='canela_E', LeftFoot='pe_E', LeftToeBase='dedosp_E',
             RightUpLeg='coxa_D', RightLeg='canela_D', RightFoot='pe_D', RightToeBase='dedosp_D')
DEDOS = ('polegar', 'indicador', 'medio', 'anelar', 'minimo')
PONTAS = {'_E': ((.703, -.253, .592), (.860, -.204, .528), (.923, -.157, .543), (.940, -.098, .568), (.945, -.055, .622)),
          '_D': ((-.704, -.258, .601), (-.853, -.197, .527), (-.940, -.162, .547), (-.928, -.097, .572), (-.954, -.057, .624))}
FAL = (.0, .062, .122, .190)       # juntas medidas da ponta para a mão
OLHO = np.array([-.011, -.205, 1.700])


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def unit(v): return np.asarray(v, float) / max(1e-12, np.linalg.norm(v))


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(FONTE, 'mapinguari_rig.fbx'))
ro = [x for x in bpy.data.objects if x.type == 'ARMATURE'][0]; o = [x for x in bpy.data.objects if x.type == 'MESH'][0]
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
ro.animation_data_clear()
bpy.ops.object.select_all(action='SELECT'); bpy.context.view_layer.objects.active = ro
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
ro.name = ro.data.name = 'mapinguari_rig'; o.name = o.data.name = 'mapinguari'
me = o.data; n = len(me.vertices); P = np.array([v.co[:] for v in me.vertices])

# ------------------------------------------------------------------ cor de cada vértice
img = bpy.data.images.load(os.path.join(FONTE, 'mapinguari_base_color.png')); W, H = img.size
px = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(px); px = px.reshape(H, W, 4)
uvl = np.empty(len(me.loops) * 2); me.uv_layers[0].data.foreach_get('uv', uvl); uvl = uvl.reshape(-1, 2)
li = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', li); uv = np.zeros((n, 2)); uv[li] = uvl
b4 = 4; pm = px[:H // b4 * b4, :W // b4 * b4, :3].reshape(H // b4, b4, W // b4, b4, 3).mean((1, 3))
C = pm[np.clip((uv[:, 1] * H / b4).astype(int), 0, H // b4 - 1), np.clip((uv[:, 0] * W / b4).astype(int), 0, W // b4 - 1)]
r, g, b = C.T; mx = C.max(1); mn = C.min(1); sat = (mx - mn) / np.maximum(mx, .02)
pedra0 = ((sat < .30) & (mx > .20)) | ((g > r * 1.02) & (g > b * 1.15)); pano = (b > r * 1.25) & (g > r * 1.2)

# ------------------------------------------------------------------ vértices soldados, vizinhos e ilhas de pedra
ch = {}; s = np.array([ch.setdefault(tuple(np.round(p, 5)), len(ch)) for p in P]); m = len(ch); Q = np.zeros((m, 3)); Q[s] = P
ed = np.array([e.vertices[:] for e in me.edges]); ed = s[ed]; ed = np.unique(np.sort(ed[ed[:, 0] != ed[:, 1]], 1), axis=0)
viz = [[] for _ in range(m)]
for (x, y), d in zip(ed, np.linalg.norm(Q[ed[:, 0]] - Q[ed[:, 1]], axis=1)): viz[x].append((y, d)); viz[y].append((x, d))


def alisa(v, vezes, k=.5):
    for _ in range(vezes):
        a = np.zeros(v.shape); c = np.zeros(m); np.add.at(a, ed[:, 0], v[ed[:, 1]]); np.add.at(a, ed[:, 1], v[ed[:, 0]]); np.add.at(c, ed[:, 0], 1); np.add.at(c, ed[:, 1], 1)
        c = np.maximum(c, 1); v = (1 - k) * v + k * a / (c[:, None] if v.ndim > 1 else c)
    return v
def solda(v): a = np.zeros(m); c = np.zeros(m); np.add.at(a, s, v.astype(float)); np.add.at(c, s, 1); return a / c


ped = alisa(solda(pedra0), 10) > .5; pan = alisa(solda(pano), 6) > .45
lab = -np.ones(m, int); k = 0; ilhas = []
for i in range(m):
    if lab[i] >= 0 or not ped[i]: continue
    st = [i]; lab[i] = k; q = []
    while st:
        a = st.pop(); q.append(a)
        for y, _ in viz[a]:
            if ped[y] and lab[y] < 0: lab[y] = k; st.append(y)
    ilhas.append(np.array(q)); k += 1


def geodesica(origens, limite):
    d = np.full(m, np.inf); h = [(0., int(a)) for a in origens]
    for _, a in h: d[a] = 0
    heapq.heapify(h)
    while h:
        x, a = heapq.heappop(h)
        if x > d[a]: continue
        for y, e in viz[a]:
            z = x + e
            if z < d[y] and z < limite: d[y] = z; heapq.heappush(h, (z, y))
    return d


# ------------------------------------------------------------------ dedos: distância da ponta e juntas pelo meio da carne
dedo_de = {}; junta = {}
for L in ('_E', '_D'):
    D = np.stack([geodesica([int(np.argmin(np.linalg.norm(Q - np.array(t), axis=1)))], .27) for t in PONTAS[L]]); dono = np.argmin(D, 0); dmin = D.min(0)
    dedo_de[L] = (dono, dmin)
    for j, nome in enumerate(DEDOS):
        c = []
        for f in FAL[1:]:
            anel = (dono == j) & (np.abs(dmin - f) < .014); c.append(Q[anel].mean(0))
        ponta = Q[(dono == j) & (dmin < .012)].mean(0); junta[nome + L] = [ponta] + c      # ponta, dist, meio, nó
    print('[map] dedos', L, {k2: [tuple(np.round(x, 3)) for x in v] for k2, v in junta.items() if k2.endswith(L)})

# ------------------------------------------------------------------ ossos
bpy.context.view_layer.objects.active = ro; bpy.ops.object.mode_set(mode='EDIT'); eb = ro.data.edit_bones
for velho in ('head_end', 'headfront'):
    if velho in eb: eb.remove(eb[velho])
for velho, novo in NOMES.items(): eb[velho].name = novo
for bn in eb: bn.use_connect = False


def osso(nome, h, t, pai): c = eb.new(nome); c.head = Vector(h); c.tail = Vector(t); c.parent = eb[pai] if pai else None; return c


osso('raiz', (0, 0, 0), (0, 0, .2), None); eb['quadril'].parent = eb['raiz']
osso('mandibula', (0, -.06, 1.632), (0, -.205, 1.560), 'cabeca'); osso('olho', OLHO, OLHO + (0, -.12, 0), 'cabeca')
EIXO = {}
for L, sg in (('_E', 1), ('_D', -1)):
    sh, el, wr = (np.array(eb[x + L].head) for x in ('braco', 'antebraco', 'mao'))
    osso('braco_t' + L, sh, sh + (el - sh) * .5, 'ombro' + L); meio = el + (wr - el) * .5; osso('antebraco_t' + L, meio, wr, 'antebraco' + L)
    osso('ombreira' + L, (sg * .235, .01, 1.50), (sg * .42, .01, 1.44), 'ombro' + L)
    kn = np.array(eb['canela' + L].head); osso('joelho' + L, kn, kn + (0, -.09, 0), 'coxa' + L)
    nos = np.array([junta[d + L][3] for d in DEDOS[1:]]); eb['mao' + L].tail = Vector(nos.mean(0))
    for d in DEDOS:
        J = junta[d + L]; pai = 'mao' + L
        for f in range(3): osso(f'{d}{f + 1}{L}', J[3 - f], J[2 - f], pai); pai = f'{d}{f + 1}{L}'
    # pegada: o cabo passa pela palma, do mínimo para o indicador; a lâmina sai do lado do polegar
    ao_longo = unit(nos[0] - nos[3]); frente = unit(nos.mean(0) - wr); ao_longo = unit(ao_longo - frente * (ao_longo @ frente))
    palma = np.cross(ao_longo, frente); alvo = np.mean([junta[d + L][1] for d in DEDOS[1:]], 0) - nos.mean(0); palma = palma if palma @ alvo > 0 else -palma
    centro = nos.mean(0) - frente * .012 + palma * .052
    ext = unit(unit(el - sh) - unit(wr - el) * (unit(el - sh) @ unit(wr - el)))              # lado de fora do antebraço
    EIXO[L] = dict(ao_longo=ao_longo, frente=frente, palma=palma, centro=centro, fora=ext, braco=unit(wr - el), punho=wr, cotovelo=el)
    print('[map] pegada', L, {a: tuple(np.round(v, 3)) for a, v in EIXO[L].items()})
e = EIXO['_D']; osso('arma', e['centro'], e['centro'] + e['ao_longo'] * .3, 'mao_D')
e = EIXO['_E']; ce = e['cotovelo'] + (e['punho'] - e['cotovelo']) * .62 + e['fora'] * .135; osso('escudo', ce, ce + e['fora'] * .2, 'antebraco_t_E')
for nome, y, z0 in (('tanga_F', -.150, .86), ('tanga_T', .165, .86)):
    osso(nome + '1', (0, y, z0), (0, y, .68), 'quadril'); osso(nome + '2', (0, y, .68), (0, y, .45), nome + '1')
bpy.ops.object.mode_set(mode='OBJECT')
B = {bn.name: (np.array(bn.head_local), np.array(bn.tail_local), bn.parent.name if bn.parent else None) for bn in ro.data.bones}
nomes = list(B); ix = {a: i for i, a in enumerate(nomes)}

# ------------------------------------------------------------------ pesos (nos vértices soldados: nenhuma costura abre)
# renomear o osso já renomeou o grupo de pesos
gn = {g_.index: g_.name if g_.name in ix else NOMES.get(g_.name, 'cabeca') for g_ in o.vertex_groups}; Wt = np.zeros((m, len(nomes))); vezes = np.zeros(m)
for v in me.vertices:
    for q in v.groups: Wt[s[v.index], ix[gn[q.group]]] += q.weight
Wt /= np.maximum(Wt.sum(1, keepdims=True), 1e-9); X, Y, Z = Q.T; lado = {'_E': X > 0, '_D': X < 0}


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
        q = (dono == j) & np.isfinite(d); fim = .205 if j else .215; tr = .017
        p3 = 1 - suave(FAL[1] - tr, FAL[1] + tr, d); p2 = (1 - suave(FAL[2] - tr, FAL[2] + tr, d)) - p3; p1 = (1 - suave(fim - .034, fim + .006, d)) - p3 - p2; t = np.where(q, p1 + p2 + p3, 0)
        Wt = Wt * (1 - t)[:, None]
        for f, x in ((1, p1), (2, p2), (3, p3)): Wt[:, ix[f'{nome}{f}{L}']] += np.where(q, np.maximum(x, 0), 0)
# carne sob as peças: alisa os dedos entre si para a palma não rasgar
mao_v = np.isfinite(dedo_de['_E'][1]) | np.isfinite(dedo_de['_D'][1]); A = alisa(Wt, 2); Wt = np.where(mao_v[:, None], A, Wt)

# tanga: pano solto do quadril para baixo, sem acompanhar as coxas
for nome, q in (('tanga_F', pan & (Y < .0)), ('tanga_T', pan & (Y >= .0))):
    solto = np.where(q & (np.abs(X) < .22), 1 - suave(.78, .87, Z), 0); solto = solto * (1 - suave(.15, .21, np.abs(X))); f2 = 1 - suave(.60, .74, Z)
    toma(nome + '1', solto * (1 - f2)); Wt2 = solto * f2; toma(nome + '2', Wt2)
# mandíbula: lábio de baixo, queixo e as duas presas que sobem dele
claro = solda((mx > .42) & (sat < .45)) > .4
queixo = (1 - suave(1.583, 1.593, Z)) * suave(1.500, 1.530, Z) * suave(.10, .13, -Y) * (1 - suave(.060, .074, np.abs(X))) * (~ped)
presa = claro & (np.abs(np.abs(X) - .043) < .022) & (Z > 1.575) & (Z < 1.640) & (Y < -.13)
toma('mandibula', np.where(presa, 1., alisa(queixo.astype(float), 1))); print('[map] presas', int(presa.sum()))

# pedra é rígida: cada peça segue um osso só
dono_p = {}
for i, vs in enumerate(ilhas):
    c = Q[vs].mean(0); a = Q[vs].min(0); z = Q[vs].max(0)
    if len(vs) < 12: continue
    if len(vs) > 2000:
        x, zz = np.abs(Q[vs, 0]), Q[vs, 2]; omb = (zz > 1.325) & (x > np.interp(zz, [1.325, 1.37, 1.62], [.225, .205, .275]))
        for L in ('_E', '_D'): dono_p[i, L] = (vs[omb & lado[L][vs]], 'ombreira' + L)
        dono_p[i, 'c'] = (vs[~omb], 'torax')
    elif c[2] > 1.5: dono_p[i] = (vs, 'cabeca')
    elif abs(c[0]) > .5: dono_p[i] = (vs, 'antebraco_t' + ('_E' if c[0] > 0 else '_D'))
    elif .30 < c[2] < .56 and c[1] < 0 and abs(c[0]) > .15: dono_p[i] = (vs, 'joelho' + ('_E' if c[0] > 0 else '_D'))
    elif c[2] > .84: dono_p[i] = (vs, 'quadril')
rig = np.zeros(m); alvo = np.zeros((m, len(nomes)))
for vs, nome in dono_p.values(): rig[vs] = 1; alvo[vs] = 0; alvo[vs, ix[nome]] = 1; print('[map] peça', nome, len(vs))
# a cabeça inteira dentro do elmo é rígida (menos a mandíbula); o cinto segue o quadril
cab = (Z > 1.60) & (np.abs(X) < .17) & (Wt[:, ix['mandibula']] < .02); rig[cab] = 1; alvo[cab] = 0; alvo[cab, ix['cabeca']] = 1
cinto = (Z > .885) & (Z < 1.0) & (np.abs(X) < .32) & ~pan; rig[cinto] = 1; alvo[cinto] = 0; alvo[cinto, ix['quadril']] = 1
Wt = np.where(rig[:, None] > 0, alvo, Wt)
for _ in range(4):           # a carne em volta da pedra acompanha aos poucos
    A = alisa(Wt, 1); carne = (rig == 0) & ~mao_v & (Wt[:, ix['mandibula']] < .02) & (Z > .25); Wt = np.where(carne[:, None], A, Wt)
Wt /= np.maximum(Wt.sum(1, keepdims=True), 1e-9)
for g_ in list(o.vertex_groups): o.vertex_groups.remove(g_)
gs = [o.vertex_groups.new(name=a) for a in nomes]; topo = np.argsort(-Wt, 1)[:, :4]
val = np.take_along_axis(Wt, topo, 1); val /= val.sum(1, keepdims=True)
for i in range(n):
    q = s[i]
    for j, x in zip(topo[q], val[q]):
        if x > .004: gs[j].add([i], float(x), 'REPLACE')

# ------------------------------------------------------------------ textura do corpo com a máscara; a íris brilha
R_, G_, B_ = px[..., 0], px[..., 1], px[..., 2]; M_ = px[..., :3].max(-1); m_ = px[..., :3].min(-1)
pele = (R_ > G_ * 1.18) & (G_ > B_ * 1.05) & (M_ > .20) & (R_ < G_ * 1.75); alfa = np.where(pele, .5, 0.).astype(np.float32); verm = (R_ > .30) & (G_ < R_ * .45) & (B_ < R_ * .62); tex = 0
ff = Q[s]
for f in me.polygons:
    cs = ff[list(f.vertices)]
    if np.linalg.norm(cs.mean(0)[[0, 2]] - OLHO[[0, 2]]) > .05 or cs[:, 1].max() > -.12: continue
    t = uvl[list(f.loop_indices)] * (W, H); x0, y0 = np.floor(t.min(0)).astype(int); x1, y1 = np.ceil(t.max(0)).astype(int)
    if x1 - x0 > 400 or y1 - y0 > 400: continue
    ys, xs = np.mgrid[y0:y1 + 1, x0:x1 + 1]; A_, B3, C3 = t; den = (B3[1] - C3[1]) * (A_[0] - C3[0]) + (C3[0] - B3[0]) * (A_[1] - C3[1])
    if abs(den) < 1e-9: continue
    l1 = ((B3[1] - C3[1]) * (xs + .5 - C3[0]) + (C3[0] - B3[0]) * (ys + .5 - C3[1])) / den; l2 = ((C3[1] - A_[1]) * (xs + .5 - C3[0]) + (A_[0] - C3[0]) * (ys + .5 - C3[1])) / den
    q = (l1 >= -.02) & (l2 >= -.02) & (l1 + l2 <= 1.02) & verm[y0:y1 + 1, x0:x1 + 1]; alfa[y0:y1 + 1, x0:x1 + 1] = np.where(q, 1., alfa[y0:y1 + 1, x0:x1 + 1]); tex += int(q.sum())
print('[map] íris: texels', tex)


def salva(nome, a):
    im = bpy.data.images.new(nome, a.shape[1], a.shape[0], alpha=True); im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(a.astype(np.float32).ravel()); im.filepath_raw = os.path.join(OUT, nome + '.png'); im.file_format = 'PNG'; im.save(); return im
fim = px.copy(); fim[..., 3] = alfa; salva('mapinguari_cor', fim)

# ------------------------------------------------------------------ textura de pedra das armas (repete nas bordas)
N = 1024; rng = np.random.RandomState(11); cor_p = np.median(C[pedra0 & (g < r * 1.02) & (mx > .4)], 0); print('[map] cor da pedra', cor_p.round(3))


def ruido(f):
    t = rng.rand(f, f); c = np.arange(N) * f / N; i = c.astype(int); u = c - i; u = u * u * (3 - 2 * u); j = (i + 1) % f
    a = t[i][:, i] * (1 - u) + t[i][:, j] * u; d = t[j][:, i] * (1 - u) + t[j][:, j] * u; return a * (1 - u[:, None]) + d * u[:, None]
nu = .45 * ruido(5) + .3 * ruido(11) + .15 * ruido(27) + .1 * ruido(90); pts = rng.rand(17, 2) * N; yy, xx = np.mgrid[0:N, 0:N]
wx = xx + 46 * (ruido(9) - .5) + 16 * (ruido(34) - .5); wy = yy + 46 * (ruido(9) - .5) + 16 * (ruido(34) - .5); d1 = np.full((N, N), 1e9); d2 = d1.copy()
for a, c in pts:
    dx = np.abs(wx - a); dx = np.minimum(dx, N - dx); dy = np.abs(wy - c); dy = np.minimum(dy, N - dy); d = np.hypot(dx, dy); novo = d < d1; d2 = np.where(novo, d1, np.minimum(d2, d)); d1 = np.where(novo, d, d1)
f_ = d2 - d1; forca = suave(.40, .62, ruido(6)); fenda = (1 - suave(1.5, 5, f_)) * forca; luz = (suave(4, 7, f_) - suave(8, 14, f_)) * forca
tom = 1 + (np.round((nu - .5) * 9) / 9) * .55 + (nu - .5) * .25; T_ = cor_p[None, None] * tom[..., None]; T_ *= (1 + .16 * luz - .72 * fenda)[..., None]
musgo = suave(.70, .77, .7 * ruido(7) + .3 * ruido(40)); T_ = T_ * (1 - .72 * musgo[..., None]) + np.array([.27, .36, .13]) * (.75 + .5 * ruido(60))[..., None] * .72 * musgo[..., None]
T_[:40] = cor_p * 1.22; T_[44:84] = cor_p * .42; T_[88:128] = (.52, .055, .05)     # faixas: quina clara, sulco escuro, veio vermelho
pd = np.zeros((N, N, 4), np.float32); pd[..., :3] = np.clip(T_, 0, 1); pd[88:128, :, 3] = 1.; ip = salva('mapinguari_pedra', pd)

# ------------------------------------------------------------------ espada e escudo
FAIXA = dict(quina=20 / N, sulco=64 / N, veio=108 / N)


class Peca:
    def __init__(p): p.v = []; p.f = []; p.t = []
    def anel(p, pts): i = len(p.v); p.v += [tuple(map(float, x)) for x in pts]; return list(range(i, i + len(pts)))
    def liga(p, a, c, t='pedra', fecha=True):
        for i in range(len(a) if fecha else len(a) - 1): j = (i + 1) % len(a); p.f.append((a[i], a[j], c[j], c[i])); p.t.append(t)
    def tampa(p, a, t='pedra', inv=False): p.f.append(tuple(reversed(a)) if inv else tuple(a)); p.t.append(t)
    def para_fora(p, me2):
        # normals_make_consistent erra na lâmina lascada (ficou do avesso e o jogo a desenhou preta): vale o volume de cada peça
        bm = bmesh.new(); bm.from_mesh(me2); falta = set(bm.faces); ordem = []
        while falta:
            fila = [falta.pop()]; ilha = []
            while fila:
                f = fila.pop(); ilha.append(f)
                for ed in f.edges:
                    for g in ed.link_faces:
                        if g in falta: falta.discard(g); fila.append(g)
            bmesh.ops.recalc_face_normals(bm, faces=ilha); vs = {v for f in ilha for v in f.verts}; meio = sum((v.co for v in vs), Vector()) / len(vs)
            if sum((f.calc_center_median() - meio).dot(f.normal) * f.calc_area() for f in ilha) < 0: ordem += ilha
        bmesh.ops.reverse_faces(bm, faces=ordem); bm.to_mesh(me2); bm.free()
    def malha(p, nome, M, bone):
        me2 = bpy.data.meshes.new(nome); me2.from_pydata([tuple(M[:3, :3] @ np.array(x) + M[:3, 3]) for x in p.v], [], p.f); p.para_fora(me2); ob = bpy.data.objects.new(nome, me2); bpy.context.scene.collection.objects.link(ob)
        bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob; 
        uvm = me2.uv_layers.new(name='uv').data; V_ = np.array(p.v); lo = V_.min(0); comp = int(np.argmax(np.ptp(V_, axis=0)))
        # o lado comprido da peça corre em u, que repete; v fica acima das faixas da textura e nunca dá a volta
        for f, t in zip(me2.polygons, p.t):
            no = np.linalg.inv(M[:3, :3]) @ np.array(f.normal); ax = int(np.argmax(np.abs(no))); a, c = [x for x in (0, 1, 2) if x != ax]
            if c == comp: a, c = c, a
            for l in f.loop_indices:
                q = V_[me2.loops[l].vertex_index]; uvm[l].uv = (q[a] * .95 + .37 * ax, .15 + (q[c] - lo[c]) * .93) if t == 'pedra' else (q[2] * 2, FAIXA[t])
            f.use_smooth = True
        me2.use_auto_smooth = True; me2.auto_smooth_angle = math.radians(32); vg = ob.vertex_groups.new(name=bone); vg.add(range(len(me2.vertices)), 1., 'REPLACE'); ob.parent = ro; md = ob.modifiers.new('rig', 'ARMATURE'); md.object = ro
        print('[map]', nome, 'tris', sum(len(f.vertices) - 2 for f in me2.polygons)); return ob


def mat4(orig, x, y, z): M = np.eye(4); M[:3, 0] = x; M[:3, 1] = y; M[:3, 2] = z; M[:3, 3] = orig; return M


# Espada: z = ao longo da lâmina, x = largura, y = espessura; origem no meio do cabo.
def espada():
    p = Peca(); rg = np.random.RandomState(5); nz = 30; zs = np.linspace(.235, 1.62, nz); fio = {1: [], -1: []}; pes = []
    for i, z in enumerate(zs):
        u = i / (nz - 1); w = .105 + .018 * math.sin(u * math.pi) + .012 * u; w *= 1 if u < .84 else 1 - ((u - .84) / .16) ** 1.35 * .93
        lasca = {1: 0, -1: 0}
        for sg in (1, -1):
            if rg.rand() < .20 and .06 < u < .88: lasca[sg] = rg.uniform(.010, .030)
        pes.append((z, w, lasca))
    ant = None
    for i, (z, w, lk) in enumerate(pes):
        u = i / (nz - 1); a, c = w - lk[1], w - lk[-1]; e = .036 * (1 - .45 * u); ch_ = .024; fu = .020 if .02 < u < .80 else .0; pr = .011 if fu else 0
        # contorno: fio, chanfro, face, sulco central — frente e verso
        fr = [(a, 0), (a - .006, e * .42), (a - ch_ - .012, e), (fu + .008, e * 1.04), (fu, e - pr), (-fu, e - pr), (-fu - .008, e * 1.04), (-c + ch_ + .012, e), (-c + .006, e * .42), (-c, 0)]
        an = p.anel([(x, y, z) for x, y in fr] + [(x, -y, z) for x, y in fr[-2:0:-1]])
        if ant:
            T9 = ['quina', 'quina', 'pedra', 'sulco', 'veio' if .10 < u < .70 else 'sulco', 'sulco', 'pedra', 'quina', 'quina']; T9 = T9 + T9[::-1]
            for j in range(len(an)): q = (j + 1) % len(an); p.f.append((ant[j], ant[q], an[q], an[j])); p.t.append(T9[j])
        else: p.tampa(an, inv=True)
        ant = an
    p.tampa(ant)
    def bloco(z0, z1, wx, wy, ch=.012, seg=8, topo=1.):
        ant = None
        for z, q in ((z0, 1 - ch / wx * 1.6), (z0 + ch, 1), (z1 - ch, topo), (z1, topo * (1 - ch / wx * 1.6))):
            an = p.anel([(q * wx * np.sign(math.cos(t)) * abs(math.cos(t)) ** .42, q * wy * np.sign(math.sin(t)) * abs(math.sin(t)) ** .42, z) for t in np.linspace(0, 2 * math.pi, seg * 2, endpoint=False) + .2])
            if ant: p.liga(ant, an, 'quina' if q != 1 or z == z0 + ch else 'pedra')
            else: p.tampa(an, inv=True)
            ant = an
        p.tampa(ant)
    bloco(.150, .250, .250, .062, .016); bloco(.172, .285, .085, .075, .014)              # guarda e o bloco do meio
    for sg in (1, -1):                                                                     # pontas da guarda, viradas para a lâmina
        i = p.anel([(sg * .19, -.05, .20), (sg * .262, -.05, .19), (sg * .262, .05, .19), (sg * .19, .05, .20)]); j = p.anel([(sg * .222, -.030, .345), (sg * .258, -.026, .36), (sg * .258, .026, .36), (sg * .222, .030, .345)]); p.liga(i, j); p.tampa(j, 'quina')
    ant = None
    for z in np.linspace(-.215, .16, 12):                                                   # cabo
        q = .031 + .004 * math.sin(z * 130); an = p.anel([(q * math.cos(t), q * math.sin(t), z) for t in np.linspace(0, 2 * math.pi, 10, endpoint=False)])
        if ant: p.liga(ant, an, 'sulco')
        ant = an
    bloco(-.300, -.205, .066, .060, .018)                                                    # pomo
    e = EIXO['_D']; return p.malha('mapinguari_espada', mat4(e['centro'], e['frente'], -e['palma'], e['ao_longo']), 'arma')


# Escudo: z = para fora, disco de calcário com o sol do peito; origem no meio do disco.
def escudo():
    p = Peca(); rg = np.random.RandomState(8); K = 44; ang = np.linspace(0, 2 * math.pi, K, endpoint=False); lasca = np.where(rg.rand(K) < .22, rg.uniform(.010, .040, K), 0)
    def anel(r_, z, l=1.): return p.anel([((r_ - l * lasca[i]) * math.cos(t), (r_ - l * lasca[i]) * math.sin(t), z) for i, t in enumerate(ang)])
    tras = anel(.36, -.055, 0); seq = [(tras, 'pedra')]
    for r_, z, l, t in ((.425, -.050, 1, 'pedra'), (.440, -.020, 1, 'quina'), (.440, .022, 1, 'pedra'), (.425, .040, 1, 'quina'), (.365, .046, 0, 'pedra'), (.352, .024, 0, 'sulco'), (.255, .046, 0, 'pedra'), (.150, .058, 0, 'pedra'), (.140, .036, 0, 'sulco'), (.120, .036, 0, 'sulco'), (.108, .085, 0, 'quina'), (.060, .112, 0, 'pedra')):
        an = anel(r_, z, l); p.liga(seq[-1][0], an, t); seq.append((an, t))
    p.tampa(seq[-1][0]); p.tampa(tras, inv=True)
    for i in range(12):                                                                     # raios do sol, em relevo, longos e curtos
        t = i * math.pi / 6; r0, r1, h = (.165, .335, .034) if i % 2 == 0 else (.170, .270, .026); w = .036 if i % 2 == 0 else .026; c, q = math.cos(t), math.sin(t); d = np.array([c, q, 0]); u = np.array([-q, c, 0]); z = np.array([0, 0, 1.])
        a = p.anel([d * r0 - u * w + z * .035, d * r0 + u * w + z * .035, d * r1 + z * .020]); e = p.anel([d * (r0 + .010) - u * w * .55 + z * (.056 + h), d * (r0 + .010) + u * w * .55 + z * (.056 + h), d * (r1 - .03) + z * (.040 + h * .5)]); p.liga(a, e, 'quina'); p.tampa(e)
    for i in range(8):                                                                      # rebites da borda
        t = (i + .5) * math.pi / 4; c = np.array([.395 * math.cos(t), .395 * math.sin(t), 0]); ant = None
        for r_, z in ((.020, .035), (.018, .056), (.009, .063)):
            an = p.anel([c + (r_ * math.cos(a), r_ * math.sin(a), z) for a in np.linspace(0, 2 * math.pi, 7, endpoint=False)])
            if ant: p.liga(ant, an, 'quina')
            ant = an
        p.tampa(ant, 'quina')
    e = EIXO['_E']; z = e['fora']; y = -e['braco']; x = np.cross(y, z); return p.malha('mapinguari_escudo', mat4(B['escudo'][0], x, y, z), 'escudo')


es, eu = espada(), escudo()

# ------------------------------------------------------------------ materiais de revisão, traço e LOD
def material(nome, im):
    mt = bpy.data.materials.new(nome); mt.use_nodes = True; t = mt.node_tree.nodes.new('ShaderNodeTexImage'); t.image = im; mt.node_tree.links.new(t.outputs['Color'], mt.node_tree.nodes['Principled BSDF'].inputs['Base Color']); return mt
me.materials.clear(); me.materials.append(material('mapinguari', img)); mp = material('mapinguari_pedra', ip)
for x in (es, eu): x.data.materials.append(mp)
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.duplicate(); lod = bpy.context.object; lod.name = lod.data.name = 'mapinguari_lod'
dm = lod.modifiers.new('dec', 'DECIMATE'); dm.ratio = .20; bpy.ops.object.modifier_move_to_index(modifier='dec', index=0); bpy.ops.object.modifier_apply(modifier='dec')
print('[map] tris', len(me.polygons), 'lod', len(lod.data.polygons), 'ossos', len(B), 'sem peso', int((val.sum(1) < .5).sum()))
lod.hide_set(True); lod.hide_render = True
ro['eixos'] = {L: {a: list(map(float, v)) for a, v in e.items()} for L, e in EIXO.items()}
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'mapinguari.blend')); print('[map] rig pronto')
