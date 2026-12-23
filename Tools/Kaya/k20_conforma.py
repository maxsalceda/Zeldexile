"""Etapa 20: dá ao corpo base a forma do Kaya aprovado.

  blender -b --factory-startup -P Tools/Kaya/k20_conforma.py

O corpo base (pele contínua, dedos separados) saiu do Meshy com cabeça de manequim e tronco mais largo que o do
modelo vestido. Aqui a cabeça do corpo toma o tamanho e o rosto do vestido (onde a franja cobre um lado, vale o
outro lado espelhado), o pescoço acompanha, e o tronco entra com folga por dentro da camisa e da calça. A malha,
a UV e a textura do corpo continuam as mesmas.
Saída: Builds/kaya/k20.blend e k20_simetria.json (o espelho do rosto, usado de novo ao pintar a textura).
"""
import bpy, bmesh, os, sys, json, math
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *

abre('k10.blend')
corpo = bpy.data.objects['corpo']; traje = bpy.data.objects['traje']
J = json.load(open(os.path.join(OUT, 'k10_juntas.json')))
jC = {k: np.array(v) for k, v in J['corpo'].items()}
PELE, CAMISA, CALCA, CABELO, SOLA = 0, 1, 2, 3, 4

Xt = co(traje)
tt, _, pol = tris(traje)
mi = np.empty(len(traje.data.polygons), np.int32); traje.data.polygons.foreach_get('material_index', mi)
classe_t = mi[pol]
cen = Xt[tt].mean(1)
z_pesc = jC['neck'][2]; zH = jC['Head'][2]

# onde fica a ponta do queixo do vestido: descendo pelo perfil, o ponto em que a frente recua de vez para o pescoço
pele_v = np.zeros(len(Xt), bool); pele_v[np.unique(tt[classe_t == PELE])] = True
meio = pele_v & (np.abs(Xt[:, 0]) < 0.008)
zs = np.arange(zH - 0.04, zH + 0.045, 0.002)
yf = np.array([Xt[meio & (np.abs(Xt[:, 2] - z) < 0.002), 1].min() if (meio & (np.abs(Xt[:, 2] - z) < 0.002)).any() else 9.0 for z in zs])
y_queixo = yf[zs > zH - 0.01].min()
z_queixo = float(zs[np.nonzero(yf < y_queixo + 0.012)[0][0]])
print('[k20] ponta do queixo do vestido em z = %.3f (junta da cabeça em %.3f)' % (z_queixo, zH))

cabeca_t = cen[:, 2] > z_pesc - 0.03
rosto_t = cen[:, 2] > z_queixo + 0.002
viz_t = vizinhos_de_face(tt, len(Xt))
area_t = np.linalg.norm(np.cross(Xt[tt[:, 1]] - Xt[tt[:, 0]], Xt[tt[:, 2]] - Xt[tt[:, 0]]), axis=1) / 2
ESPELHO = np.array([-1.0, 1.0, 1.0])


def pele_firme(aneis):
    """Máscara da pele do rosto a alguns anéis de qualquer mecha ou pano (a lateral de uma mecha não é rosto)."""
    ruim = classe_t != PELE
    for _ in range(aneis):
        v = np.where(viz_t >= 0, ruim[np.maximum(viz_t, 0)], False)
        ruim = ruim | v.any(1)
    return rosto_t & ~ruim


E_pele_toda, _ = bvh_faces(Xt, tt, cabeca_t & (classe_t == PELE))
E_pano, _ = bvh_faces(Xt, tt, (classe_t == CAMISA) | (classe_t == CALCA))

# plano de simetria do rosto: o rosto espelhado registrado sobre ele mesmo
vr = np.unique(tt[rosto_t & (classe_t == PELE)])
vr = vr[::max(1, len(vr) // 5000)]
_, Rm, tm = icp(Xt[vr] * ESPELHO, E_pele_toda, voltas=40, escala=False, apara=0.8, log=None)
Xesp = (Xt * ESPELHO) @ Rm.T + tm
print('[k20] espelho do rosto: giro %.2f graus, desvio lateral %.4f' % (
    math.degrees(math.acos(max(-1, min(1, (np.trace(Rm) - 1) / 2)))), tm[0] / 2))
json.dump({'R': Rm.tolist(), 't': tm.tolist(), 'z_queixo': z_queixo}, open(os.path.join(OUT, 'k20_simetria.json'), 'w'))
x_meio = float(tm[0] / 2)
E_pele_esp, _ = bvh_faces(Xesp, tt[:, ::-1], cabeca_t & (classe_t == PELE))


def alvos(aneis):
    mk = pele_firme(aneis)
    return [bvh_faces(Xt, tt, mk)[0], bvh_faces(Xesp, tt[:, ::-1], mk)[0]]


def estado():
    X = co(corpo)
    W, nomes = matriz_pesos(corpo)
    i = {n: k for k, n in enumerate(nomes)}
    return X, W, i, arestas_de(corpo)


Xc, Wc, iC, Ec = estado()
n = len(Xc)
m0 = Wc[:, iC['Head']] + Wc[:, iC['neck']] + Wc[:, iC['head_end']] + Wc[:, iC['headfront']]
m = laplaciano(degrau(m0, 0.15, 0.85), Ec, n, voltas=12)
so_cabeca = Wc[:, iC['Head']] + Wc[:, iC['head_end']] + Wc[:, iC['headfront']] > 0.95

# ---- A. tamanho e posição da cabeça: registro com escala da cabeça do corpo sobre o rosto do vestido ----
frente = np.nonzero(so_cabeca & (Xc[:, 1] < 0.02))[0]
frente = frente[::max(1, len(frente) // 5000)]
s, R, t = icp(Xc[frente], E_pele_toda, voltas=60, escala=True, apara=0.55, log=None)
print('[k20] cabeça: escala %.4f, giro %.2f graus, translação do centro %s' % (
    s, math.degrees(math.acos(max(-1, min(1, (np.trace(R) - 1) / 2)))), np.round((s * Xc[frente] @ R.T + t - Xc[frente]).mean(0), 4)))
Xc = Xc + m[:, None] * (s * Xc @ R.T + t - Xc)
poe_co(corpo, Xc)
grupo(corpo, 'k_cabeca', m)

# ---- B. mais malha no rosto, para caber o desenho das pálpebras, do nariz e da boca ----
perto = np.zeros(n, bool)
for i in np.nonzero(so_cabeca & (Xc[:, 1] < 0.035))[0]:
    d = min(E_pele_toda.find_nearest(Vector(Xc[i]))[3], E_pele_esp.find_nearest(Vector(Xc[i]))[3])
    perto[i] = d < 0.012 and Xc[i][2] > z_queixo - 0.01
perto = extremo_vizinho(perto.astype(float), Ec, voltas=3) > 0.5
bm = bmesh.new(); bm.from_mesh(corpo.data); bm.verts.ensure_lookup_table()
faces = [f for f in bm.faces if all(perto[v.index] for v in f.verts)]
arestas = list({e for f in faces for e in f.edges})
bmesh.ops.subdivide_edges(bm, edges=arestas, cuts=2, use_grid_fill=True, smooth=0.0)
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
bm.to_mesh(corpo.data); bm.free(); corpo.data.update()
print('[k20] rosto subdividido: %d faces; o corpo ficou com %d vértices' % (len(faces), len(corpo.data.vertices)))

Xc, Wc, iC, Ec = estado()
n = len(Xc)
m = grupo(corpo, 'k_cabeca')
base = Xc.copy()

# ---- C. o rosto e o queixo assentam na pele do vestido; o pescoço e o crânio acompanham ----
ativos = np.nonzero((m > 0.5) & (Xc[:, 2] > z_queixo - 0.02))[0]
orelha = (np.abs(Xc[:, 0]) > 0.066) & (Xc[:, 2] > zH + 0.04)   # as orelhas ficam com a forma do corpo


def assenta(Xc, candidatos, voltas_, rotulo):
    conf = np.zeros(n)
    for volta in range(voltas_):
        Nc = normais(corpo)
        bruto = np.zeros(n)
        alvo = Xc.copy()
        for i in ativos:
            p = Xc[i]
            # o lado da franja (x negativo) copia o lado limpo espelhado: rosto simétrico, sem marca de mecha
            lado = p[0] - x_meio
            for E in (candidatos[1:] if lado < -0.003 else (candidatos[:1] if lado > 0.003 else candidatos)):
                loc, nor, fi, d = E.find_nearest(Vector(p), 0.03)
                if loc is None:
                    continue
                nn = np.array(nor); v = np.array(loc) - p
                if Nc[i].dot(nn) < 0.4:
                    continue
                if d > 5e-4 and abs(v.dot(nn)) / d < 0.75:
                    continue              # o ponto mais próximo está de lado: ali não há pele em frente
                bruto[i] = 1.0
                alvo[i] = loc
                break
        bruto[orelha] = 0
        conf = extremo_vizinho(bruto, Ec, voltas=3, maior=False)
        conf = degrau(laplaciano(conf, Ec, n, voltas=8), 0.15, 0.85) * m
        Xc = Xc + conf[:, None] * (alvo - Xc)
        if volta < voltas_ - 1:
            # relaxa a malha ao longo da superfície antes de assentar de novo: sem dobras nem vértices amontoados
            liso = laplaciano(Xc, Ec, n, voltas=2, fator=0.6, fixo=conf < 0.05)
            Xc = Xc + (conf * 0.8)[:, None] * (liso - Xc)
        poe_co(corpo, Xc)
    print('[k20] %s: %d vértices assentados' % (rotulo, int((conf > 0.5).sum())))
    # D. o que o cabelo cobre acompanha o que ficou à mostra (interpolação harmônica do deslocamento)
    U = laplaciano(Xc - base, Ec, n, voltas=500, fator=0.9, fixo=(conf > 0.9) | (m < 0.02))
    Xc = base + U
    # e a faixa entre o rosto assentado e o resto é alisada, para não guardar marca da borda das mechas
    faixa = extremo_vizinho((conf > 0.5).astype(float), Ec, voltas=26) * (1 - conf) * m
    faixa[orelha] = 0
    for _ in range(60):
        liso = laplaciano(Xc, Ec, n, voltas=1, fator=0.6)
        Xc = Xc + faixa[:, None] * (liso - Xc)
    poe_co(corpo, Xc)
    return Xc, conf


Xc, conf = assenta(Xc, alvos(6), 6, 'primeira passada (só pele firme)')

# sobrancelhas, cílios e a sombra do nariz são tinta escura sobre a pele, não cabelo: quem está rente ao rosto
# que acabou de assentar volta a ser pele; mecha fica acima dele
tc, _, _ = tris(corpo)
E_corpo_cab, _ = bvh_faces(Xc, tc, (m[tc].min(1) > 0.3))
zona = cabeca_t & (classe_t == CABELO) & (cen[:, 1] < 0.02) & (np.abs(cen[:, 0]) < 0.075) & (cen[:, 2] > zH - 0.01) & (cen[:, 2] < zH + 0.17)
rente = np.zeros(len(tt), bool)
for f in np.nonzero(zona)[0]:
    loc, nor, fi, d = E_corpo_cab.find_nearest(Vector(cen[f]), 0.0016)
    rente[f] = loc is not None
classe_t[rente] = PELE
# sobras pequenas de "cabelo" ilhadas no meio do rosto também são tinta
resto = zona & ~rente
rot = -np.ones(len(tt), np.int64); atual = 0
for semente in np.nonzero(resto)[0]:
    if rot[semente] >= 0:
        continue
    pilha = [semente]; rot[semente] = atual; membros = [semente]; toca_fora = False
    while pilha:
        f = pilha.pop()
        for k in range(3):
            v = viz_t[f, k]
            if v < 0:
                continue
            if classe_t[v] == CABELO and not zona[v]:
                toca_fora = True
            if resto[v] and rot[v] < 0:
                rot[v] = atual; pilha.append(v); membros.append(v)
    if not toca_fora and area_t[membros].sum() < 8e-4:
        classe_t[membros] = PELE
    atual += 1
print('[k20] tinta do rosto devolvida à pele: %d faces rentes; %d faces de cabelo restam na zona do rosto' % (int(rente.sum()), int((zona & (classe_t == CABELO)).sum())))
mi[pol] = classe_t
traje.data.polygons.foreach_set('material_index', mi); traje.data.update()

Xc, conf = assenta(Xc, alvos(5), 8, 'segunda passada (com a tinta do rosto)')
grupo(corpo, 'k_rosto', conf)

# o pescoço: sem copiar ruga nem linha pintada, só a transição lisa entre a cabeça nova e o tronco
pesc = degrau(m, 0.05, 0.5) * (1 - degrau(Xc[:, 2], z_queixo - 0.015, z_queixo + 0.01)) * (1 - conf)
for _ in range(10):
    liso = laplaciano(Xc, Ec, n, voltas=1, fator=0.6)
    Xc = Xc + (pesc * 0.9)[:, None] * (liso - Xc)
poe_co(corpo, Xc)

# rosto de anime pede superfície limpa (a luz em degraus denuncia qualquer ondulação): tira o relevo miúdo do
# rosto, alisa a testa e a garganta; nariz, boca, queixo e maçãs ficam
zc = Xc[:, 2]
testa = degrau(zc, z_queixo + 0.116, z_queixo + 0.132) * m
testa[orelha] = 0
garg = degrau(zc, z_pesc - 0.04, z_pesc - 0.015) * (1 - degrau(zc, z_queixo - 0.012, z_queixo + 0.006)) * (np.abs(Xc[:, 0]) < 0.10)
for peso, voltas_ in ((conf * 0.6, 4), (testa * 0.9, 14), (garg * 0.8, 8)):
    peso = np.where(orelha, 0, peso)
    for _ in range(voltas_):
        liso = laplaciano(Xc, Ec, n, voltas=1, fator=0.5)
        Xc = Xc + peso[:, None] * (liso - Xc)
poe_co(corpo, Xc)

# a barra desfiada do calção vinha em rebarbas de malha: vira superfície lisa (o desfiado fica na pintura)
zona = (zc > 0.50) & (zc < 0.78)
rug = np.linalg.norm(laplaciano(Xc, Ec, n, voltas=12, fator=0.5) - Xc, axis=1)
marca = zona & (rug > 0.0022)
peso = laplaciano(extremo_vizinho(marca.astype(float), Ec, voltas=3), Ec, n, voltas=4) * zona
for _ in range(25):
    liso = laplaciano(Xc, Ec, n, voltas=1, fator=0.5)
    Xc = Xc + peso[:, None] * (liso - Xc)
poe_co(corpo, Xc)
print('[k20] barra do calção: %d vértices de rebarba alisados' % int(marca.sum()))

# ---- E. tronco, ombros e calção entram por dentro do pano, com folga, sem copiar as dobras ----
FOLGA = 0.004
corpo_v = np.nonzero((m < 0.6) & (Wc[:, iC['LeftHand']] + Wc[:, iC['RightHand']] < 0.5))[0]
for volta in range(4):
    Nc = normais(corpo)
    falta = np.zeros(n)
    for i in corpo_v:
        p = Xc[i]; nb = Nc[i]
        # pano logo abaixo da pele: o corpo está furando
        loc, nor, fi, d = E_pano.ray_cast(Vector(p - nb * 1e-4), Vector(-nb), 0.03)
        if loc is not None and nb.dot(np.array(nor)) > 0.3:
            falta[i] = d + FOLGA
            continue
        # pano logo acima: perto demais
        loc, nor, fi, d = E_pano.ray_cast(Vector(p + nb * 1e-4), Vector(nb), FOLGA)
        if loc is not None and nb.dot(np.array(nor)) > 0.3:
            falta[i] = FOLGA - d
    antes = falta.copy()
    falta = extremo_vizinho(falta, Ec, voltas=5)
    falta = laplaciano(falta, Ec, n, voltas=40)
    Xc = Xc - falta[:, None] * Nc
    poe_co(corpo, Xc)
    print('[k20] pano, volta %d: %d vértices para dentro, máximo %.4f, médio %.4f' % (volta, int((antes > 0).sum()), antes.max(), antes[antes > 0].mean() if (antes > 0).any() else 0))

for p in corpo.data.polygons:
    p.use_smooth = True
salva('k20.blend')

# ---- fotos ----
cab = (0, 0, 1.60)
for nome, objs, modo in (('k20-cabeca-forma', [corpo], 'forma'), ('k20-cabeca-junto', [corpo, traje], 'material')):
    for vista, de in (('frente', (0, -6, 0)), ('3-4', (3.6, -4.8, 0)), ('3-4-d', (-3.6, -4.8, 0)), ('lado', (6, 0, 0))):
        foto('%s-%s' % (nome, vista), Vector(cab) + Vector(de), cab, 0.42, res=(900, 900), modo=modo, so=objs)
voltas('k20-corpo-forma', [corpo], modo='forma', vistas=('frente', 'esquerda', '3-4', 'costas'))
voltas('k20-junto', [corpo, traje], modo='material', vistas=('frente', 'esquerda', '3-4', 'costas'))
print('[k20] pronto')
