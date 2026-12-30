"""Veste o esqueleto no Ipupiara: cria os ossos, calcula o peso de cada vértice em uma malha média e leva os pesos para todas as outras.
Os pesos não vêm do automático do Blender, que cola a mandíbula na cabeça e a barriga no cotovelo. Cada parte tem a sua regra: a espinha e a cauda dobram em curva,
as pernas têm um osso de apoio na junta para não murchar, e garra, dente, mandíbula, ponta de nadadeira e espinho são duros.
Uso: blender -b Builds/ipupiara/malha.blend --python Tools/Ipupiara/ipu_rig.py   (~2 min; grava Builds/ipupiara/rig.blend e pesos.npz)"""
import heapq, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI)
from ipu_ossos import *

RAIZ = os.path.abspath(os.path.join(AQUI, '..', '..')); PROVA = os.path.join(RAIZ, 'Builds', 'ipupiara'); COR = os.path.join(RAIZ, 'Art', 'Meshy', 'ipupiara_fonte', 'ipupiara_cor.png')
liso = lambda x: (lambda t: t * t * (3 - 2 * t))(np.clip(x, 0, 1))
MED = bpy.data.objects['ipupiara_lod']; me = MED.data; n = len(me.vertices); P = np.empty(n * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3)
F = np.empty(len(me.polygons) * 3, int); me.polygons.foreach_get('vertices', F); F = F.reshape(-1, 3)
E = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0); C = np.linalg.norm(P[E[:, 0]] - P[E[:, 1]], axis=1)
viz = [[] for _ in range(n)]
for (a, b), c in zip(E.tolist(), C.tolist()): viz[a].append((b, c)); viz[b].append((a, c))
x, y, z = P.T; B = len(OSSOS)


def geodesica(fontes, limite):
    """Distância andando pela pele a partir dos vértices dados."""
    d = np.full(n, np.inf); h = [(0., i) for i in fontes]
    for _, i in h: d[i] = 0
    while h:
        q, i = heapq.heappop(h)
        if q > d[i]: continue
        for j, c in viz[i]:
            r = q + c
            if r < d[j] and r < limite: d[j] = r; heapq.heappush(h, (r, j))
    return d


def perto(p): return int(np.argmin(np.sum((P - p) ** 2, 1)))


def segmento(Q, a, b):
    u = b - a; t = np.clip((Q - a) @ u / (u @ u), 0, 1); return np.linalg.norm(Q - a - t[:, None] * u, axis=1), t


def alisa(W, livre, voltas, passo=.5):
    """Espalha os pesos pela pele; vértice com livre = 0 não muda."""
    g = np.bincount(E.ravel(), minlength=n).astype(np.float32)[:, None]; k = (livre * passo).astype(np.float32)[:, None]; usa = np.flatnonzero(W.max(0) > 0); X = W[:, usa].astype(np.float32)
    for _ in range(voltas):
        S = np.zeros_like(X); np.add.at(S, E[:, 0], X[E[:, 1]]) if X.shape[1] < 2 else None
        if X.shape[1] >= 2:
            for c in range(X.shape[1]): S[:, c] = np.bincount(E[:, 0], X[E[:, 1], c], n) + np.bincount(E[:, 1], X[E[:, 0], c], n)
        X += (S / g - X) * k
    W[:, usa] = X; return W


# --- 1. espinha: em que altura do fio cada vértice está, pelo plano que corta o corpo ali -----------------------------
fioT = [f'cauda{i}' for i in range(9, 0, -1)] + ['bacia', 'lombar', 'torax1', 'torax2', 'torax3', 'pescoco1', 'pescoco2', 'cabeca']
J = [PONTA[IND['cauda9']]] + [CAB[IND[f'cauda{i}']] for i in range(9, 0, -1)] + [CAB[IND['bacia']], CAB[IND['torax1']]] + [CAB[IND[k]] for k in fioT[12:]] + [PONTA[IND['cabeca']]]
J = np.array(J); comp = np.r_[0, np.cumsum(np.linalg.norm(np.diff(J, axis=0), axis=1))]
am = np.linspace(-.6, comp[-1] + .1, 420); cur = np.array([np.interp(am, comp, J[:, k]) for k in range(3)]).T
cur[am < 0] = J[0] + (J[0] - J[1]) / np.linalg.norm(J[0] - J[1]) * -am[am < 0][:, None]
for _ in range(60): cur[1:-1] += (cur[:-2] + cur[2:] - 2 * cur[1:-1]) * .25
tan = np.gradient(cur, axis=0); tan /= np.linalg.norm(tan, axis=1)[:, None]
s = np.empty(n)
for a in range(0, n, 6000):
    q = P[a:a + 6000]; f = np.einsum('nkj,kj->nk', q[:, None, :] - cur[None], tan); d = np.linalg.norm(q[:, None, :] - cur[None], axis=2); troca = (f[:, :-1] >= 0) & (f[:, 1:] < 0); custo = np.where(troca, d[:, :-1], 1e9); k = custo.argmin(1); ok = custo[np.arange(len(q)), k] < 1e8
    t = f[np.arange(len(q)), k] / np.maximum(f[np.arange(len(q)), k] - f[np.arange(len(q)), k + 1], 1e-9); s[a:a + 6000] = np.where(ok, am[k] + (am[k + 1] - am[k]) * np.clip(t, 0, 1), np.where(f[:, -1] >= 0, am[-1], am[0]))
W = np.zeros((n, B), np.float32); seg = np.diff(comp)
deg = [np.ones(n)]
for j in range(1, len(fioT)):
    b = min(seg[j - 1], seg[j]) * .95; b = min(b, .46)
    if fioT[j] == 'cabeca': b = .24
    deg.append(liso((s - comp[j] + b) / (2 * b)))
deg.append(np.zeros(n))
for j, nome in enumerate(fioT): W[:, IND[nome]] = np.clip(deg[j] - deg[j + 1], 0, 1)
W /= W.sum(1)[:, None]

# --- 2. pernas: quem está mais perto do osso da perna do que do tronco, medido na grossura de cada um -------------------
yy = [-3.4, -3, -2.6, -2.2, -1.8, -1.4, -1, -.6, -.2, .2, .6, 1, 1.4, 1.8, 2.4]
meia = np.interp(y, yy, [.5, .62, .8, .9, .95, .97, .97, .95, .88, .78, .68, .58, .52, .45, .36]); meioz = np.interp(y, yy, [1.95, 2.0, 2.05, 2.15, 2.12, 2.08, 2.05, 2.1, 2.2, 2.15, 2.08, 1.98, 1.92, 1.87, 1.8]); altz = np.interp(y, yy, [.6, .7, .78, .85, .9, 1, 1, .98, .9, .85, .8, .7, .6, .52, .4])
meiox = np.interp(y, yy, [.5, .32, .2, .05, 0, 0, 0, 0, 0, 0, 0, -.05, -.04, -.04, -.04]); dT = np.sqrt(((x - meiox) / meia) ** 2 + ((z - meioz) / altz) ** 2)
dentroP = np.zeros(n)
for l in 'ED':
    p = PATAS[l]; sg = 1 if l == 'E' else -1
    for quem, js, raios in (('frente', [p['ombro'], p['cotovelo'], p['punho'], p['palma']], [.42, .33, .3, .38]), ('tras', [p['quadril'], p['joelho'], p['jarrete'], p['sola']], [.52, .4, .27, .36])):
        melhor = np.full(n, 9.); par = np.zeros(n); ini = 0.; jun = [0.]
        for a, b, ra, rb in zip(js[:-1], js[1:], raios[:-1], raios[1:]):
            d, t = segmento(P, a, b); q = d / (ra + (rb - ra) * t); c = np.linalg.norm(b - a); m = q < melhor; melhor[m] = q[m]; par[m] = ini + t[m] * c; ini += c; jun.append(ini)
        # do ombro para cima a perna some dentro do corpo; a pata baixa é só dela
        perna = liso((dT - melhor * .92) / .36 + .5) * (x * sg > .1); alto = js[0][2]; perna *= liso((alto + .42 - z) / .45); perna = np.where((z < 1.0) & (melhor < 2.2) & (x * sg > .75) & ((y < -1.0) == (quem == 'frente')) & (dT > 1.02), 1, perna)
        lado = (y < -.55) if quem == 'frente' else (y > -.35); perna *= lado
        # só vale o que está ligado à pata sem sair da perna
        dentro = perna > .02; vis = np.zeros(n, bool); fila = [perto(js[-1] + V(0, 0, .25))]; vis[fila[0]] = True
        while fila:
            i = fila.pop()
            for j, _ in viz[i]:
                if dentro[j] and not vis[j]: vis[j] = True; fila.append(j)
        perna = np.where(vis, perna, 0); perna = np.minimum(perna, 1 - dentroP); dentroP += perna
        nomes = ['braco', 'antebraco', 'mao'] if quem == 'frente' else ['coxa', 'canela', 'pe']; meio = ['cotovelo', None] if quem == 'frente' else ['joelho', None]; larg = [.24, .13] if quem == 'frente' else [.24, .16]
        G = [np.ones(n)] + [liso((par - jun[k + 1] + larg[k]) / (2 * larg[k])) for k in (0, 1)] + [np.zeros(n)]; W *= (1 - perna)[:, None]
        for k, nome in enumerate(nomes):
            w = np.clip(G[k] - G[k + 1], 0, 1) * perna
            if k < 2:
                # metade de cima fica no osso, metade perto da outra junta vai para o osso que divide a torção
                metade = liso((par - jun[k]) / (jun[k + 1] - jun[k]) * 1.25 - .12); tor = IND[f'{nome}_torce_{l}']
                if nome in ('braco', 'coxa'): W[:, tor] += w * (1 - metade); W[:, IND[f'{nome}_{l}']] += w * metade
                else: W[:, tor] += w * metade; W[:, IND[f'{nome}_{l}']] += w * (1 - metade)
            else: W[:, IND[f'{nome}_{l}']] += w
        ap = np.exp(-((par - jun[1]) / .17) ** 2) * .5 * perna; t = f'{meio[0]}_{l}'; W *= (1 - ap)[:, None]; W[:, IND[t]] += ap
        if quem == 'frente':
            # a escápula leva a parede do ombro junto com o braço
            d, _ = segmento(P, p['escapula'], p['ombro']); e = np.exp(-(d / .42) ** 2) * .75 * (1 - perna) * (x * sg > .12) * liso((3.1 - z) / .3) * liso((y + 2.55) / .25); W *= (1 - e)[:, None]; W[:, IND[f'escapula_{l}']] += e
print('pernas', [round(float(W[:, [IND[k + '_' + l] for k in ('braco', 'antebraco', 'mao', 'coxa', 'canela', 'pe')]].sum()), 0) for l in 'ED'], flush=True)

# --- 3. partes moles: respiro e couro -------------------------------------------------------------------------------
def mole(nome, c, r, forca):
    w = np.exp(-np.sum(((P - V(*c)) / np.array(r)) ** 2, 1)) * forca * (1 - np.clip(dentroP, 0, 1)); W[:] *= (1 - w)[:, None]; W[:, IND[nome]] += w
mole('peito', (0, -1.35, 1.1), (.55, .5, .35), .7); mole('barriga', (0, -.35, 1.3), (.6, .5, .35), .7); mole('garganta', (.28, -2.75, 1.38), (.4, .32, .25), .6)
mole('costela_E', (.95, -.55, 1.8), (.35, .5, .5), .6); mole('costela_D', (-.95, -.55, 1.8), (.35, .5, .5), .6); mole('guelra_E', (.95, -2.68, 1.9), (.25, .22, .35), .6); mole('guelra_D', (-.42, -2.6, 1.9), (.28, .25, .35), .6)
W = alisa(W, np.ones(n), 26)

# --- 4. boca: acima e abaixo do plano que corta a abertura ------------------------------------------------------------
im = bpy.data.images.load(COR); im.scale(2048, 2048); px = np.empty(2048 * 2048 * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(2048, 2048, 4)
uv = np.empty(len(me.loops) * 2); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); li = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', li); U = np.zeros((n, 2)); U[li] = uv
cor = px[np.clip((U[:, 1] * 2048).astype(int), 0, 2047), np.clip((U[:, 0] * 2048).astype(int), 0, 2047), :3]
fr = np.array([.36, -.933, 0.]); fr /= np.linalg.norm(fr); dirt = np.array([.96, .27, 0.]); dirt /= np.linalg.norm(dirt); H = V(.46, -3.28, 1.7); fre = np.cross(V(0, 0, 1), dirt); fre = fre if fre[1] < 0 else -fre
af = (P - H) @ fre; ab = z - H[2]; corte = -.24 * af  # o plano desce 24 cm por metro para a frente
acima = ab - corte; cabeca = IND['cabeca']; mand = IND['mandibula']
frente = (y < -2.35) & (z > .8) & (z < 2.9) & (dentroP < .05)
# à frente do canto a separação é seca; atrás dele a bochecha e a garganta esticam
nitido = liso(.5 - acima / .03); molex = liso((af + .62) / .62) * liso(.5 - (acima - .02) / .2); wj = np.where(af > .02, nitido, molex); wj = np.where(frente, wj, 0)
livre = np.where(frente & (af > .1), 0., 1.); tmp = wj[:, None].astype(np.float32).repeat(2, 1); wj = np.clip(alisa(tmp, livre * (frente | (af < 0)), 30)[:, 0], 0, 1)
W *= (1 - wj)[:, None]; W[:, mand] += wj
dura = liso((af + .05) / .2) * (1 - wj) * frente; W *= (1 - dura)[:, None]; W[:, cabeca] += dura
# língua: o vermelho do assoalho, longe dos dentes
verm = (cor[:, 0] > .28) & (cor[:, 1] < cor[:, 0] * .5); lat = np.abs((P - V(.56, -3.5, 0)) @ dirt); lin = verm & (wj > .9) & (lat < .2) & (af > -.1) & (af < .5); wl = alisa(lin[:, None].astype(np.float32).repeat(2, 1), np.ones(n), 6)[:, 0] * (wj > .6); t2 = liso((af - .12) / .25)
for nm, w in (('lingua1', wl * (1 - t2)), ('lingua2', wl * t2)): W *= (1 - w)[:, None]; W[:, IND[nm]] += w
def franze(nome, c, r, forca):
    w = np.exp(-np.sum(((P - V(*c)) / np.array(r)) ** 2, 1)) * forca * (acima > .05) * (1 - wj); W[:] *= (1 - w)[:, None]; W[:, IND[nome]] += w
franze('labio_E', (.98, -3.72, 1.93), (.12, .3, .13), .8); franze('labio_D', (.26, -3.95, 1.93), (.14, .28, .13), .8); franze('cenho_E', (.98, -3.45, 2.27), (.14, .38, .1), .85); franze('cenho_D', (.06, -3.62, 2.27), (.16, .38, .1), .85)

# --- 5. nadadeiras ------------------------------------------------------------------------------------------------
def nada(nome, quem, larg):
    js = [CAB[IND[nome + '1']], CAB[IND[nome + '2']], CAB[IND[nome + '3']], PONTA[IND[nome + '3']]]; c = np.r_[0, np.cumsum([np.linalg.norm(b - a) for a, b in zip(js[:-1], js[1:])])]; eixo = js[-1] - js[0]; eixo /= np.linalg.norm(eixo); par = (P - js[0]) @ eixo; g = [np.ones(n)] + [liso((par - c[k] + larg) / (2 * larg)) for k in (1, 2)] + [np.zeros(n)]
    W[:] *= (1 - quem)[:, None]
    for k in range(3): W[:, IND[f'{nome}{k + 1}']] += quem * np.clip(g[k] - g[k + 1], 0, 1)
nada('leque_alto', liso((z - 1.98 - .0 * y) / .4) * (y > 3.05), .28); nada('leque_baixo', liso((1.6 - z) / .35) * (y > 2.98), .26)
nada('dorsal', liso((z - 2.98 - np.interp(y, [-.8, .2, .8], [.12, 0, .1])) / .3) * (np.abs(x + .06) < .3) * (y > -.72) * (y < 1.1) * (z > 2.95), .3)

# --- 6. garras, dedos e espinhos: pela distância andando na pele a partir da ponta ------------------------------------
for l in 'ED':
    p = PATAS[l]
    for tipo, lista, osso, ponta, palma in (('f', p['dedos'], 'dedo', 'garra', 'mao'), ('t', p['garras'], 'artelho', 'unha', 'pe')):
        gs = np.array([geodesica([perto(t)], 1.0) for b, t in lista]); dono = gs.argmin(0)
        for i, (b, t) in enumerate(lista):
            c = np.linalg.norm(t - b); g = gs[i]; e = np.linalg.norm(CAB[IND[f'{osso}{i + 1}_{l}']] - b); w = liso((c + e * 1.1 - g) / (e * .9)) * (dono == i) * np.isfinite(g) * (z < .75); ga = liso((c * 1.12 - g) / .05) * (dono == i); w = np.maximum(w, ga)
            W *= (1 - w)[:, None]; W[:, IND[f'{osso}{i + 1}_{l}']] += w * (1 - ga); W[:, IND[f'{ponta}{i + 1}_{l}']] += w * ga
    b, t = p['esporao']; g = geodesica([perto(t)], .5); w = liso((.3 - g) / .12); W *= (1 - w)[:, None]; W[:, IND[f'esporao_{l}']] += w
W = alisa(W, np.where((z < .7) & (np.abs(x) > .8), .6, 0.) * (1 - np.max([W[:, IND[f'{k}{i}_{l}']] for k in ('garra', 'unha') for i in (1, 2, 3, 4) for l in 'ED'], 0) > .3), 6)
tam = np.zeros(n); dono = np.full(n, -1); forca = np.zeros(n)
for i, (nome, pai, t, b) in enumerate(ESPINHOS):
    c = np.linalg.norm(t - b); g = geodesica([perto(t)], c * 1.5); e = (t - b) / c; at = (P - b) @ e / c; w = liso((c * 1.12 - g) / (c * .62)) * liso((at + .02) / .35) * np.isfinite(g); m = w > forca; forca[m] = w[m]; dono[m] = i
for i, (nome, *_) in enumerate(ESPINHOS):
    w = np.where(dono == i, forca, 0); W *= (1 - w)[:, None]; W[:, IND[nome]] += w; tam[i] = (w > .5).sum()
print('espinho com menos pele própria', [(ESPINHOS[i][0], int(tam[i])) for i in np.argsort(tam[:len(ESPINHOS)])[:6]])

# o modelo traz um caroço solto debaixo do cotovelo direito: pedaço sem ligação com o corpo segue a pele mais próxima
raiz_ = np.arange(n)
while True:
    m = np.minimum(raiz_[E[:, 0]], raiz_[E[:, 1]]); q = raiz_.copy(); np.minimum.at(q, E[:, 0], m); np.minimum.at(q, E[:, 1], m); q = q[q]
    if (q == raiz_).all(): break
    raiz_ = q
u, qt = np.unique(raiz_, return_counts=True); corpo_ = u[qt.argmax()]; bom = np.flatnonzero(raiz_ == corpo_)
for r_ in u[u != corpo_]:
    c_ = np.flatnonzero(raiz_ == r_); d = np.linalg.norm(P[c_][:, None] - P[bom][None], axis=2) if len(c_) * len(bom) < 4e7 else None; i, j = np.unravel_index(d.argmin(), d.shape); W[c_] = W[bom[j]]; print('pedaço solto', len(c_), 'vértices em', P[c_].mean(0).round(2), '-> segue', NOMES[int(W[bom[j]].argmax())])


def quatro(W):
    k = np.argsort(-W, 1)[:, :4]; v = np.take_along_axis(W, k, 1); v[v < .008] = 0; return k, v / v.sum(1)[:, None]


# --- ossos no Blender ----------------------------------------------------------------------------------------------
for ob in [o for o in bpy.data.objects if o.type == 'ARMATURE']: bpy.data.objects.remove(ob)
A = bpy.data.armatures.new('ipupiara_rig'); arm = bpy.data.objects.new('ipupiara_rig', A); bpy.context.scene.collection.objects.link(arm); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT'); eb = []
for nome, pai, h, t in OSSOS: b = A.edit_bones.new(nome); b.head = h; b.tail = t; b.roll = 0; eb.append(b)
for i, p in enumerate(PAI): eb[i].parent = eb[p] if p >= 0 else None; eb[i].use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')

# --- pesos para todas as malhas ----------------------------------------------------------------------------------------
arv = BVHTree.FromPolygons([Vector(p) for p in P], F.tolist()); salvo = {}
for nome in ('ipupiara', 'ipupiara_lod', 'ipupiara_longe', 'ipupiara_sombra'):
    o = bpy.data.objects[nome]; m = o.data; k = len(m.vertices); Q = np.empty(k * 3); m.vertices.foreach_get('co', Q); Q = Q.reshape(-1, 3)
    if nome == 'ipupiara_lod': I, w = quatro(W.copy())
    else:
        ach = [arv.find_nearest(Vector(q)) for q in Q]; tri = np.array([a[2] for a in ach]); pt = np.array([a[0] for a in ach]); a, b, c = (P[F[tri, i]] for i in range(3)); v0, v1, v2 = b - a, c - a, pt - a; d00, d01, d11, d20, d21 = ((v0 * v0).sum(1), (v0 * v1).sum(1), (v1 * v1).sum(1), (v2 * v0).sum(1), (v2 * v1).sum(1)); den = np.maximum(d00 * d11 - d01 * d01, 1e-14); vv = np.clip((d11 * d20 - d01 * d21) / den, 0, 1); ww = np.clip((d00 * d21 - d01 * d20) / den, 0, 1); uu = np.clip(1 - vv - ww, 0, 1)
        I = np.zeros((k, 4), int); w = np.zeros((k, 4), np.float32)
        for a0 in range(0, k, 40000): sl = slice(a0, a0 + 40000); X = W[F[tri[sl], 0]] * uu[sl, None] + W[F[tri[sl], 1]] * vv[sl, None] + W[F[tri[sl], 2]] * ww[sl, None]; I[sl], w[sl] = quatro(X)
        print(nome, 'distância até a malha dos pesos: média %.1f mm, máxima %.1f mm' % (np.mean([a[3] for a in ach]) * 1000, max(a[3] for a in ach) * 1000), flush=True)
    o.vertex_groups.clear(); [o.vertex_groups.new(name=q) for q in NOMES]; bm = bmesh.new(); bm.from_mesh(m); dl = bm.verts.layers.deform.verify()
    for v, ii, wi in zip(bm.verts, I.tolist(), w.tolist()):
        dv = v[dl]; dv.clear()
        for a, b in zip(ii, wi):
            if b > 0: dv[a] = b
    bm.to_mesh(m); bm.free(); o.parent = arm
    for md in list(o.modifiers): o.modifiers.remove(md)
    md = o.modifiers.new('rig', 'ARMATURE'); md.object = arm; salvo[nome + '_i'] = I; salvo[nome + '_w'] = w
    uso = np.zeros(B); np.add.at(uso, I.ravel(), w.ravel()); vaz = [NOMES[i] for i in range(B) if uso[i] < .5]; print(nome, k, 'vértices; ossos sem pele:', vaz, flush=True)
np.savez(os.path.join(PROVA, 'pesos.npz'), P=P, F=F, W=W.astype(np.float16), **salvo)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PROVA, 'rig.blend')); print('ossos', B, 'gravado')
