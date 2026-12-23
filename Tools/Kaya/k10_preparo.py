"""Etapa 10: traz o corpo base e o modelo vestido para o mesmo espaço e separa o vestido em peças.

  blender -b --factory-startup -P Tools/Kaya/k10_preparo.py

Entrada (Art/Kaya/meshy): corpo_a_rig.glb (corpo base com juntas do Meshy), teste1_traje.glb (vestido, textura
original) e traje_rig.glb (o mesmo vestido com juntas e pesos do Meshy).
Saída (Builds/kaya): k10.blend com 'corpo' (pele do pescoço para baixo e cabeça careca), 'traje' (vestido já
levado às juntas do corpo, com a classe de cada face no material) e k10_juntas.json.
"""
import bpy, bmesh, os, sys, json, math
import numpy as np
from mathutils import Vector, Matrix
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *

limpa()


def carrega(arquivo, nome):
    antes = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(MESHY, arquivo), merge_vertices=True)
    novos = [o for o in bpy.data.objects if o not in antes]
    malha = max((o for o in novos if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
    arm = next((o for o in novos if o.type == 'ARMATURE'), None)
    # o glTF traz um vértice por canto de UV: solda os que ocupam o mesmo lugar, senão a malha abre nas costuras
    bruto = co(malha)
    lado = float((bruto.max(0) - bruto.min(0)).max())
    bm = bmesh.new(); bm.from_mesh(malha.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=lado * 6e-5)      # cerca de 0,1 mm
    abertas = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    bm.to_mesh(malha.data); bm.free(); malha.data.update()
    print('[k10] %s: %d vértices depois de soldar, %d arestas abertas' % (nome, len(malha.data.vertices), abertas))
    juntas, pais = {}, {}
    if arm:
        for b in arm.data.bones:
            juntas[b.name] = np.array(arm.matrix_world @ b.head_local)
            pais[b.name] = b.parent.name if b.parent else None
    mw = np.array(malha.matrix_world)
    X = co(malha) @ mw[:3, :3].T + mw[:3, 3]
    W = nomes = None
    if arm:
        W, nomes = matriz_pesos(malha)
    for m in list(malha.modifiers):
        malha.modifiers.remove(m)
    malha.parent = None
    malha.matrix_world = Matrix.Identity(4)
    poe_co(malha, X)
    for o in novos:
        if o is not malha:
            bpy.data.objects.remove(o, do_unlink=True)
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    malha.name = nome; malha.data.name = nome
    if malha.data.has_custom_normals:
        bpy.context.view_layer.objects.active = malha
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for p in malha.data.polygons:
        p.use_smooth = True
    return malha, X, juntas, pais, W, nomes


corpo, Xc, jC, pais, Wc, nomesC = carrega('corpo_a_rig.glb', 'corpo')
trajeR, Xr, jT, _, Wr, nomesR = carrega('traje_rig.glb', 'traje_rig')
traje, Xo, _, _, _, _ = carrega('teste1_traje.glb', 'traje')
print('[k10] corpo', Xc.shape, 'traje', Xo.shape, 'traje rigado', Xr.shape)

# ---- o vestido original no espaço do vestido rigado (mesma forma, outra escala) ----
loO, hiO, loR, hiR = Xo.min(0), Xo.max(0), Xr.min(0), Xr.max(0)
s = (hiR[2] - loR[2]) / (hiO[2] - loO[2])
cO = np.array([(loO[0] + hiO[0]) / 2, (loO[1] + hiO[1]) / 2, loO[2]])
cR = np.array([(loR[0] + hiR[0]) / 2, (loR[1] + hiR[1]) / 2, loR[2]])
Xo = (Xo - cO) * s + cR
print('[k10] escala original->rigado', round(s, 5), 'larguras', (hiO[0] - loO[0]) * s, hiR[0] - loR[0])

# ---- pesos do rigado para o original (ponto mais próximo na superfície) ----
bvh, tr = bvh_de(trajeR, Xr)
Wo = np.zeros((len(Xo), Wr.shape[1]), np.float32)
dist = np.zeros(len(Xo))
for i, p in enumerate(Xo):
    loc, nor, fi, d = bvh.find_nearest(Vector(p))
    a, b, c = tr[fi]
    u, v, w = baricentricas(np.array(loc), Xr[a], Xr[b], Xr[c])
    Wo[i] = u * Wr[a] + v * Wr[b] + w * Wr[c]
    dist[i] = d
Wo /= np.maximum(Wo.sum(1, keepdims=True), 1e-9)
print('[k10] distância original->rigado: média %.5f máx %.5f' % (dist.mean(), dist.max()))
bpy.data.objects.remove(trajeR, do_unlink=True)

# ---- leva o vestido às juntas do corpo: cada osso estica e gira até a junta correspondente ----
g = (jC['neck'][2] - jC['LeftFoot'][2]) / (jT['neck'][2] - jT['LeftFoot'][2])
print('[k10] razão de tamanho corpo/vestido', round(g, 5))
Xo = Xo * g
jT = {k: v * g for k, v in jT.items()}
FILHO = {'Spine02': 'Spine01', 'Spine01': 'Spine', 'Spine': 'neck', 'neck': 'Head'}
for L in ('Left', 'Right'):
    FILHO.update({L + 'Shoulder': L + 'Arm', L + 'Arm': L + 'ForeArm', L + 'ForeArm': L + 'Hand',
                  L + 'UpLeg': L + 'Leg', L + 'Leg': L + 'Foot', L + 'Foot': L + 'ToeBase'})
SEGUE = {'head_end': 'Head', 'headfront': 'Head'}
for L in ('Left', 'Right'):
    SEGUE.update({L + 'Hand': L + 'ForeArm', L + 'ToeBase': L + 'Foot'})


def afim(nome):
    """Matriz 3x3 e translação que levam o osso do vestido ao do corpo."""
    if nome in FILHO:
        a0, a1 = jT[nome], jT[FILHO[nome]]
        b0, b1 = jC[nome], jC[FILHO[nome]]
        d0, d1 = a1 - a0, b1 - b0
        l0, l1 = np.linalg.norm(d0), np.linalg.norm(d1)
        u0, u1 = d0 / l0, d1 / l1
        q = Vector(u0).rotation_difference(Vector(u1)).to_matrix()
        Q = np.array(q)
        S = np.eye(3) + (l1 / l0 - 1.0) * np.outer(u0, u0)
        A = Q @ S
        return A, b0 - A @ a0
    if nome in SEGUE and nome not in ('head_end', 'headfront'):
        A, _ = afim(SEGUE[nome])
        # só a rotação do osso de cima, sem o esticão
        U, _, Vt = np.linalg.svd(A)
        Rm = U @ Vt
        return Rm, jC[nome] - Rm @ jT[nome]
    base = 'Head' if nome in SEGUE else nome
    return np.eye(3), jC[base] - jT[base]


# ---- classe de cada face do vestido pela cor da textura ----
img = next(n.image for n in traje.data.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE' and n.image)
px = pixels(img)
t, l, _ = tris(traje)
uv = uvs(traje)
cor = (amostra(px, uv[l[:, 0]]) + amostra(px, uv[l[:, 1]]) + amostra(px, uv[l[:, 2]]) + 2 * amostra(px, (uv[l[:, 0]] + uv[l[:, 1]] + uv[l[:, 2]]) / 3)) / 5
cz = Xo[t].mean(1)[:, 2]
mx, mn = cor.max(1), cor.min(1)
V = mx
S = np.where(mx > 1e-6, (mx - mn) / np.maximum(mx, 1e-6), 0)
r, gg, b = cor[:, 0], cor[:, 1], cor[:, 2]
azulado = (b > r * 1.02)
PELE, CAMISA, CALCA, CABELO, SOLA = 0, 1, 2, 3, 4
NOMES = ['pele', 'camisa', 'calca', 'cabelo', 'alpercata']
classe = np.full(len(t), PELE, np.int8)
classe[(S < 0.16) & (V > 0.55) & ~azulado] = CAMISA
classe[azulado & (V > 0.2)] = CALCA
escuro = (V < 0.42) & ~azulado
z_pescoco = jT['neck'][2]
z_torno = jT['LeftFoot'][2]
classe[escuro & (cz > z_pescoco - 0.04)] = CABELO
classe[escuro & (cz < z_torno + 0.02)] = SOLA
# camisa só existe entre a cintura e o pescoço; calça entre a canela e a cintura
classe[(classe == CAMISA) & ((cz > z_pescoco + 0.06) | (cz < 0.75))] = PELE
classe[(classe == CALCA) & ((cz > 1.15) | (cz < 0.30))] = PELE
for k, nome in enumerate(NOMES):
    m = classe == k
    print('[k10] bruto %-9s faces %7d  cor média %s' % (nome, m.sum(), np.round(cor[m].mean(0), 3) if m.any() else '-'))

# voto da vizinhança: tira o serrilhado e as manchas pequenas
viz = vizinhos_de_face(t, len(Xo))
for it in range(6):
    votos = np.zeros((len(t), 5), np.int16)
    votos[np.arange(len(t)), classe] += 2
    for k in range(3):
        ok = viz[:, k] >= 0
        votos[np.nonzero(ok)[0], classe[viz[ok, k]]] += 1
    classe = votos.argmax(1).astype(np.int8)


def componentes(mascara):
    """Rótulo de componente conexa das faces da máscara (por aresta)."""
    rot = -np.ones(len(t), np.int64)
    atual = 0
    for semente in np.nonzero(mascara)[0]:
        if rot[semente] >= 0:
            continue
        pilha = [semente]; rot[semente] = atual
        while pilha:
            f = pilha.pop()
            for k in range(3):
                n = viz[f, k]
                if n >= 0 and mascara[n] and rot[n] < 0:
                    rot[n] = atual; pilha.append(n)
        atual += 1
    return rot, atual


# ilhas pequenas de qualquer classe voltam para a classe que as cerca
area = np.linalg.norm(np.cross(Xo[t[:, 1]] - Xo[t[:, 0]], Xo[t[:, 2]] - Xo[t[:, 0]]), axis=1) / 2
for k in range(5):
    rot, n = componentes(classe == k)
    if n == 0:
        continue
    areas = np.bincount(rot[rot >= 0], weights=area[rot >= 0], minlength=n)
    limite = {PELE: 2e-4, CAMISA: 4e-3, CALCA: 4e-3, CABELO: 3e-4, SOLA: 3e-4}[k]
    for c in np.nonzero(areas < limite)[0]:
        faces = np.nonzero(rot == c)[0]
        cerca = viz[faces].ravel(); cerca = cerca[cerca >= 0]
        cerca = cerca[classe[cerca] != k]
        if len(cerca):
            classe[faces] = np.bincount(classe[cerca], minlength=5).argmax()
for k, nome in enumerate(NOMES):
    m = classe == k
    print('[k10] final %-9s faces %7d  área %.4f m2' % (nome, m.sum(), area[m].sum()))


# cabelo e rosto andam inteiros com a cabeça: nada de mecha esticada pelo ombro
classe_v = np.full(len(Xo), -1, np.int8)
for k in range(5):
    classe_v[t[classe == k].ravel()] = k
cabelo_v = np.zeros(len(Xo), bool); cabelo_v[t[classe == CABELO].ravel()] = True
sola_v = np.zeros(len(Xo), bool); sola_v[t[classe == SOLA].ravel()] = True
pele_v = np.zeros(len(Xo), bool); pele_v[t[classe == PELE].ravel()] = True
iT = {n: i for i, n in enumerate(nomesR)}
f = np.where(cabelo_v, 1.0, np.where(pele_v, degrau(Xo[:, 2], jT['neck'][2] - 0.005, jT['neck'][2] + 0.03), 0.0))[:, None]
um = np.zeros_like(Wo); um[:, iT['Head']] = 1
Wo = (1 - f) * Wo + f * um
cabeca_v = cabelo_v | (pele_v & (Xo[:, 2] > jT['neck'][2] + 0.03))

Xn = np.zeros_like(Xo)
for j, nome in enumerate(nomesR):
    A, t = afim(nome)
    w = Wo[:, j:j + 1]
    if w.max() <= 0:
        continue
    Xn += w * (Xo @ A.T + t)
poe_co(traje, Xn)
poe_co(corpo, Xc)
print('[k10] deslocamento do vestido: média %.4f máx %.4f' % (np.linalg.norm(Xn - Xo, axis=1).mean(), np.linalg.norm(Xn - Xo, axis=1).max()))

# ---- ajuste fino do encaixe: as juntas do Meshy erram alguns centímetros, a geometria não ----
dominante_T = Wo.argmax(1); dominante_C = Wc.argmax(1)
iC = {n: i for i, n in enumerate(nomesC)}
bvhC, tC = bvh_de(corpo, Xc)


def bvh_parcial(mascara_faces):
    from mathutils.bvhtree import BVHTree
    return BVHTree.FromPolygons([tuple(p) for p in Xc], [tuple(int(i) for i in f) for f in tC[mascara_faces]])


zC = Xc[tC].mean(1)[:, 2]
# pés: cada alpercata acompanha o pé de pele do vestido até o pé do corpo (gira só em torno do eixo vertical)
alt_sola = {}
for lado, sinal in (('E', 1), ('D', -1)):
    pe = pele_v & (Xn[:, 2] < 0.11) & (Xn[:, 0] * sinal > 0)
    P0 = Xn[np.nonzero(pe)[0][::max(1, pe.sum() // 4000)]]
    alvo = bvh_parcial((zC < 0.17) & (Xc[tC].mean(1)[:, 0] * sinal > 0))
    s2, ang, t3 = 1.0, 0.0, np.zeros(3)
    for it in range(40):
        c, sn = math.cos(ang), math.sin(ang)
        R2 = np.array([[c, -sn, 0], [sn, c, 0], [0, 0, 1]])
        P = s2 * P0 @ R2.T + t3
        Q = np.empty_like(P); d = np.empty(len(P))
        for i, p in enumerate(P):
            loc, nor, fi, dist = alvo.find_nearest(Vector(p)); Q[i] = loc; d[i] = dist
        ok = d <= np.quantile(d, 0.75)
        A, B = P0[ok], Q[ok]
        ma, mb = A.mean(0), B.mean(0)
        a2, b2 = (A - ma)[:, :2], (B - mb)[:, :2]
        ang = math.atan2((a2[:, 0] * b2[:, 1] - a2[:, 1] * b2[:, 0]).sum(), (a2 * b2).sum())
        c, sn = math.cos(ang), math.sin(ang)
        R2 = np.array([[c, -sn, 0], [sn, c, 0], [0, 0, 1]])
        s2 = float(((a2 @ R2[:2, :2].T) * b2).sum() / (a2 ** 2).sum())
        t3 = mb - s2 * R2 @ ma
    m = (sola_v | pe) & (Xn[:, 0] * sinal > 0)
    Xn[m] = s2 * Xn[m] @ R2.T + t3
    sola = sola_v & (Xn[:, 0] * sinal > 0)
    alt_sola[lado] = float(-np.quantile(Xn[sola, 2], 0.02))
    print('[k10] pé %s: erro %.4f escala %.4f giro %.1f graus translação %s; a sola desce a %.4f' % (lado, d[ok].mean(), s2, math.degrees(ang), np.round(t3, 4), -alt_sola[lado]))

# tronco, braços e pernas: o centro de cada seção do vestido vai para o centro da seção do corpo
TRONCO = ['Hips', 'Spine02', 'Spine01', 'Spine', 'LeftShoulder', 'RightShoulder', 'neck']
cadeias = {'tronco': (jC['Hips'] - np.array([0, 0, 0.13]), jC['Head'] - np.array([0, 0, 0.015]), TRONCO, 16)}
for L in ('Left', 'Right'):
    cadeias[L + 'Arm'] = (jC[L + 'Arm'], jC[L + 'ForeArm'], [L + 'Arm'], 5)
    cadeias[L + 'UpLeg'] = (jC[L + 'UpLeg'], jC[L + 'Leg'], [L + 'UpLeg'], 7)
    cadeias[L + 'Leg'] = (jC[L + 'Leg'], jC[L + 'Foot'], [L + 'Leg'], 7)


def centros(X, dominante, indice, a0, a1, grupos, K):
    u = a1 - a0; Lc = np.linalg.norm(u); u = u / Lc
    e1 = np.cross(u, [0, 1, 0]); e1 = e1 / np.linalg.norm(e1) if np.linalg.norm(e1) > 0.3 else np.array([1.0, 0, 0])
    e2 = np.cross(u, e1)
    sel = np.isin(dominante, [indice[g] for g in grupos])
    rel = X[sel] - a0
    sp, p1, p2 = rel @ u, rel @ e1, rel @ e2
    saida = np.full((K, 3), np.nan)
    for k in range(K):
        sk = Lc * (k + 0.5) / K
        m = np.abs(sp - sk) < Lc / K * 0.75
        if m.sum() < 40:
            continue
        c1 = (np.quantile(p1[m], 0.02) + np.quantile(p1[m], 0.98)) / 2
        c2 = (np.quantile(p2[m], 0.02) + np.quantile(p2[m], 0.98)) / 2
        saida[k] = e1 * c1 + e2 * c2
    return u, Lc, saida


residuos = {}
for nome, (a0, a1, grupos, K) in cadeias.items():
    u, Lc, cc = centros(Xc, dominante_C, iC, a0, a1, grupos, K)
    _, _, ct = centros(Xn, dominante_T, iT, a0, a1, grupos, K)
    r = cc - ct
    bom = ~np.isnan(r[:, 0])
    if not bom.any():
        r[:] = 0
    else:
        for k in range(K):
            if not bom[k]:
                r[k] = r[np.nonzero(bom)[0][np.abs(np.nonzero(bom)[0] - k).argmin()]]
        # média móvel
        r = np.array([r[max(0, k - 1):k + 2].mean(0) for k in range(K)])
    residuos[nome] = (a0, u, Lc, r)
    print('[k10] centro %-10s resíduo médio %s máx %.4f' % (nome, np.round(r.mean(0), 4), np.abs(r).max()))
CADEIA_DO_OSSO = {g: 'tronco' for g in TRONCO + ['Head', 'head_end', 'headfront']}
for L in ('Left', 'Right'):
    CADEIA_DO_OSSO.update({L + 'Arm': L + 'Arm', L + 'ForeArm': L + 'Arm', L + 'Hand': L + 'Arm', L + 'UpLeg': L + 'UpLeg', L + 'Leg': L + 'Leg'})
desl = np.zeros_like(Xn)
for j, nome in enumerate(nomesR):
    cad = CADEIA_DO_OSSO.get(nome)
    if cad is None or Wo[:, j].max() <= 0:
        continue
    a0, u, Lc, r = residuos[cad]
    K = len(r)
    sp = np.clip((Xn - a0) @ u, 0, Lc)
    est = Lc * (np.arange(K) + 0.5) / K
    campo = np.stack([np.interp(sp, est, r[:, k]) for k in range(3)], 1)
    desl += Wo[:, j:j + 1] * campo
movel = ~sola_v
Xn[movel] += desl[movel]
poe_co(traje, Xn)

# materiais por classe (todos com a mesma textura) para poder separar e conferir
base = traje.data.materials[0]
base.name = 'traje_pele'
mats = [base]
CORES = [(0.85, 0.6, 0.45), (0.95, 0.95, 0.9), (0.4, 0.5, 0.6), (0.15, 0.1, 0.08), (0.5, 0.3, 0.15)]
base.diffuse_color = (*CORES[0], 1)
for k in range(1, 5):
    m = base.copy(); m.name = 'traje_' + NOMES[k]; m.diffuse_color = (*CORES[k], 1)
    traje.data.materials.append(m); mats.append(m)
_, _, pol = tris(traje)
mi = np.zeros(len(traje.data.polygons), np.int32)
mi[pol] = classe
traje.data.polygons.foreach_set('material_index', mi)
traje.data.update()
corpo.data.materials[0].name = 'corpo_pele'
corpo.data.materials[0].diffuse_color = (0.8, 0.55, 0.4, 1)

json.dump({'corpo': {k: [float(x) for x in v] for k, v in jC.items()}, 'pais': pais,
           'traje_no_corpo': {k: [float(x) for x in v] for k, v in jT.items()},
           'altura_sola': alt_sola},
          open(os.path.join(OUT, 'k10_juntas.json'), 'w'), indent=1)
# pesos do Meshy ficam guardados nas malhas para as etapas seguintes
poe_pesos(traje, Wo, nomesR)
poe_pesos(corpo, Wc, nomesC)
bpy.ops.file.pack_all()
salva('k10.blend')

voltas('k10-classes', [traje], modo='material')
voltas('k10-junto', [traje, corpo], modo='material', vistas=('frente', 'esquerda', '3-4', 'costas'))
for nome, alvo, larg in (('cabeca', (0, 0, 1.58), 0.5), ('pes', (0, 0, 0.06), 0.6), ('tronco', (0, 0, 1.2), 0.9)):
    for vista, de in (('frente', (0, -6, 0)), ('lado', (6, 0, 0)), ('costas', (0, 6, 0))):
        foto('k10-classes-%s-%s' % (nome, vista), Vector(alvo) + Vector(de), alvo, larg, res=(1000, 1000), modo='material', so=[traje])
        foto('k10-junto-%s-%s' % (nome, vista), Vector(alvo) + Vector(de), alvo, larg, res=(1000, 1000), modo='material', so=[traje, corpo])
print('[k10] pronto')
