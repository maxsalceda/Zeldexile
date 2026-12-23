"""Cabelo do Kaya: tira os talos soltos do alto, abre a franja sobre o olho direito, pinta por vértice e dá os ossos do balanço.

Usado pelo k51d_bordas.py (limpa, tinta) e pelo k52_esqueleto.py (ossos, pesos).

A cor vai por vértice porque o atlas do cabelo veio com manchas claras e ferrugem de outra arte. O jogo (ZX_HAIR no
ToonOutlineTextured.shader) monta a cor com os quatro canais:
  r  ponta: 0 na mecha grossa, 1 no fio fino da ponta
  g  luz do lugar: 1 à mostra, 0 no fundo entre as mechas (raios contra o cabelo e a cabeça)
  b  crista: 0,5 na mecha plana, mais no dorso dela, menos no vão (é onde o brilho pousa)
  a  a mecha clara da frente, à direita dele, que está no conceito
"""
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from kaya_util import le, arestas_np, normais_np, laplaciano, componentes, amostra, pixels
from kaya_pesos import suave

COR = 'Tinta'


def _unida(o):
    X, F, U = le(o)
    _, pr, ju = np.unique(np.round(X / 1e-6).astype(np.int64), axis=0, return_index=True, return_inverse=True); ju = ju.ravel()
    Fu = ju[F]; Fu = Fu[(Fu[:, 0] != Fu[:, 1]) & (Fu[:, 1] != Fu[:, 2]) & (Fu[:, 0] != Fu[:, 2])]
    return X, F, U, X[pr], Fu, ju


def _faces(F):
    return [tuple(int(i) for i in f) for f in F]


def grossura(X, F, N, maximo=0.05):
    """Quanto cabelo há debaixo de cada ponto, ao longo da normal."""
    arv = BVHTree.FromPolygons([Vector(p) for p in X], _faces(F)); g = np.full(len(X), maximo)
    for v in range(len(X)):
        h = arv.ray_cast(Vector(X[v] - N[v] * 0.0004), Vector(-N[v]), maximo)
        if h[0] is not None: g[v] = h[3]
    return g


def limpa(o):
    """Derrete os talos finos e soltos do alto da cabeça e recolhe as duas mechas que tapam o olho direito de perfil."""
    X, F, U, Xu, Fu, ju = _unida(o); m = len(Xu); A = arestas_np(Fu, m); N = normais_np(Xu, Fu)
    fino = laplaciano(grossura(Xu, Fu, N), A, m, voltas=4) < 0.012
    rot, k, _ = componentes(Fu, m, fino[Fu].all(1)); q = np.bincount(rot[rot >= 0], minlength=k); sai = np.zeros(m, bool); quantos = 0
    for i in np.nonzero(q > 150)[0]:
        v = np.unique(Fu[rot == i]); c = Xu[v].mean(0)
        if c[2] > 1.700: sai[v] = True; quantos += 1
    dentro = np.nonzero(sai)[0]
    # a base do talo sai junto: alguns anéis de vértices em volta
    for _ in range(5):
        t = sai.copy(); np.logical_or.at(t, A[:, 0], sai[A[:, 1]]); np.logical_or.at(t, A[:, 1], sai[A[:, 0]]); sai = t
    # com a borda parada, a superfície mais lisa possível: o tubo fecha num remendo rente à mecha (gradiente conjugado)
    gr = np.bincount(A.ravel(), minlength=m).astype(float); livre = sai

    def L(v):
        r = gr[:, None] * v; np.add.at(r, A[:, 0], -v[A[:, 1]]); np.add.at(r, A[:, 1], -v[A[:, 0]])
        return r
    Y = Xu.copy(); fixo = np.where(livre[:, None], 0.0, Xu); r = -L(fixo) * livre[:, None]; x = np.zeros_like(Xu); p = r.copy(); rs = (r * r).sum()
    for _ in range(4000):
        Ap = L(p) * livre[:, None]; a = rs / max((p * Ap).sum(), 1e-30); x += a * p; r -= a * Ap; n2 = (r * r).sum()
        if n2 < 1e-18: break
        p = r + p * (n2 / rs); rs = n2
    Y[livre] = x[livre]
    # um alisamento curto em volta tira a marca do remendo
    borda = laplaciano(sai.astype(float), A, m, voltas=12); S = laplaciano(Y, A, m, voltas=14); Y += (S - Y) * np.clip(borda * 1.6, 0, 1)[:, None]
    # as duas mechas ao lado do olho direito: mais curtas e um pouco para fora
    w = suave(-0.084, -0.074, Y[:, 0]) * suave(-0.034, -0.042, Y[:, 0]) * suave(-0.022, -0.030, Y[:, 1]); t = np.clip(1.632 - Y[:, 2], 0, 1) * w
    Y[:, 2] += t * 0.36; Y[:, 0] -= t * 0.24
    o['topo'] = float(Xu[:, 2].max())        # a escala do Kaya (k52) foi medida com os talos: guarda a medida para o corpo não mudar de tamanho
    o.data.vertices.foreach_set('co', Y[ju].ravel()); o.data.update()
    print('[cabelo] %d talos derretidos (%d vértices, conta parou em %.1e); topo de %.4f para %.4f' % (quantos, len(dentro), n2, Xu[:, 2].max(), Y[:, 2].max()))


def fecha_pontas(o, corpo):
    """As mechas vieram cortadas onde tocavam a cabeça. As que ficaram abertas no ar ganham uma ponta; a borda de baixo do cabelo desce até a pele."""
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6); uv = bm.loops.layers.uv.active
    Xc, Fc, _ = le(corpo); pele = BVHTree.FromPolygons([Vector(p) for p in Xc], _faces(Fc)); vistos = set(); lacos = []
    for v in [v for v in bm.verts if v.is_boundary]:
        if v in vistos: continue
        pilha, laco = [v], []
        while pilha:
            a = pilha.pop()
            if a in vistos: continue
            vistos.add(a); laco.append(a); pilha += [e.other_vert(a) for e in a.link_edges if e.is_boundary]
        lacos.append(laco)
    maior = max(lacos, key=len); novos = 0; pontas = 0
    for laco in lacos:
        if laco is maior or len(laco) < 3: continue
        # em ordem, dando a volta; um laço que se cruza fica como está
        viz = {v: [e.other_vert(v) for e in v.link_edges if e.is_boundary] for v in laco}
        if any(len(k) != 2 for k in viz.values()): print('[cabelo] ponta aberta com nó, em', tuple(round(c, 3) for c in laco[0].co)); continue
        volta = [laco[0], viz[laco[0]][0]]
        while len(volta) < len(laco): volta.append(next(k for k in viz[volta[-1]] if k is not volta[-2]))
        e = bm.edges.get((volta[0], volta[1])); l_ = e.link_loops[0]
        if l_.vert is volta[0]: volta.reverse()          # a face nova corre ao contrário da vizinha
        P = np.array([v.co for v in volta]); c = P.mean(0); R = np.linalg.norm(P - c, axis=1).mean(); cor_uv = e.link_loops[0][uv].uv.copy()
        fora = np.zeros(3)
        for v in volta:
            m = [k.other_vert(v).co for k in v.link_edges if not k.is_boundary]
            if m: d = np.array(v.co) - np.mean([np.array(k) for k in m], 0); fora += d / max(np.linalg.norm(d), 1e-9)
        fora /= max(np.linalg.norm(fora), 1e-9); antes = volta; feitos = []
        for t in (0.18, 0.38, 0.58, 0.78, 0.92):
            anel = [bm.verts.new(p * (1 - t) + c * t + fora * R * 1.25 * t ** 0.85) for p in P]; n = len(anel)
            feitos += [bm.faces.new((antes[i], antes[(i + 1) % n], anel[(i + 1) % n], anel[i])) for i in range(n)]; antes = anel
        bico = bm.verts.new(c + fora * R * 1.25); n = len(antes); feitos += [bm.faces.new((antes[i], antes[(i + 1) % n], bico)) for i in range(n)]
        for f in feitos:
            f.smooth = True
            for l_ in f.loops: l_[uv].uv = cor_uv
        zona = set(volta) | {v for f in feitos for v in f.verts}
        for v in list(zona): zona |= {k.other_vert(v) for k in v.link_edges}
        for _ in range(8):
            alvo = {v: sum((k.other_vert(v).co for k in v.link_edges), Vector()) / len(v.link_edges) for v in zona if v is not bico and not v.is_boundary}
            for v, q in alvo.items(): v.co = v.co.lerp(q, 0.5)
        novos += len(feitos); pontas += 1
    # a borda de baixo: até 1,5 mm dentro da pele, e a mecha acompanha
    bm.verts.index_update(); anda = {}
    for v in maior:
        r = pele.find_nearest(v.co); alvo = r[0] - r[1] * 0.0015
        if (v.co - r[0]).dot(r[1]) > -0.0015: anda[v] = alvo - v.co
    peso = {v: d.copy() for v, d in anda.items()}; frente = set(anda)
    for volta_ in range(7):
        frente |= {k.other_vert(v) for v in frente for k in v.link_edges}
        novo = {v: sum((peso.get(k.other_vert(v), Vector()) for k in v.link_edges), Vector()) / len(v.link_edges) for v in frente if not v.is_boundary}
        peso.update(novo)
    for v, d in peso.items(): v.co += d
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); bm.normal_update(); bm.to_mesh(o.data); bm.free(); o.data.update()
    print('[cabelo] %d pontas fechadas (%d faces); borda levada à pele em %d pontos, até %.1f mm' % (pontas, novos, len(anda), max(d.length for d in anda.values()) * 1000))


def esfera(k):
    i = np.arange(k) + 0.5; fi = np.arccos(1 - 2 * i / k); te = np.pi * (1 + 5 ** 0.5) * i
    return np.stack([np.cos(te) * np.sin(fi), np.sin(te) * np.sin(fi), np.cos(fi)], 1)


def tinta(o, corpo, imagem):
    """Grava os quatro canais da cor do cabelo (ver o alto do arquivo)."""
    X, F, U, Xu, Fu, ju = _unida(o); m = len(Xu); A = arestas_np(Fu, m); N = normais_np(Xu, Fu)
    ponta = laplaciano(1 - suave(0.006, 0.022, grossura(Xu, Fu, N)), A, m, voltas=6)
    Xc, Fc, _ = le(corpo); alto = Xc[:, 2] > 1.42; Fc = Fc[alto[Fc].all(1)]
    arv = BVHTree.FromPolygons([Vector(p) for p in Xu] + [Vector(p) for p in Xc], _faces(Fu) + _faces(Fc + m)); D = esfera(72); luz = np.zeros(m)
    for v in range(m):
        c = D @ N[v]; d = D[c > 0.1]; c = c[c > 0.1]; p = Vector(Xu[v] + N[v] * 0.0006); s = 0.0
        for dd, cc in zip(d, c):
            h = arv.ray_cast(p, Vector(dd), 0.035); s += cc * (1.0 if h[0] is None else (h[3] / 0.035) ** 2 * 0.6)
        luz[v] = s / c.sum()
    luz = laplaciano(luz, A, m, voltas=3)
    crista = np.zeros(m)
    for voltas, esc in ((12, 0.0011), (45, 0.0028)):
        crista += 0.5 * np.tanh(((Xu - laplaciano(Xu, A, m, voltas=voltas)) * N).sum(1) / esc)
    crista = laplaciano(crista, A, m, voltas=4) * 0.5 + 0.5
    # a mecha clara: a pintura do atlas só vale onde o conceito a tem, na frente à direita dele
    px = pixels(imagem); C = amostra(px, U.reshape(-1, 2)).reshape(len(F), 3, 3) @ np.array([0.3, 0.59, 0.11]); lum = np.zeros(m); q = np.zeros(m)
    for k in range(3): np.add.at(lum, ju[F[:, k]], C[:, k]); np.add.at(q, ju[F[:, k]], 1)
    lum = laplaciano(lum / np.maximum(q, 1), A, m, voltas=5); perto = np.exp(-(((Xu - np.array([-0.052, -0.086, 1.678])) / np.array([0.036, 0.030, 0.030])) ** 2).sum(1))
    clara = laplaciano(suave(0.15, 0.27, lum) * suave(0.15, 0.5, perto), A, m, voltas=3)
    T = np.clip(np.stack([ponta, luz, crista, clara], 1), 0, 1)
    me = o.data
    if COR in me.color_attributes: me.color_attributes.remove(me.color_attributes[COR])
    a = me.color_attributes.new(COR, 'FLOAT_COLOR', 'POINT'); a.data.foreach_set('color', T[ju].astype(np.float32).ravel())
    print('[cabelo] cor por vértice (p5, meio, p95):', [tuple(np.percentile(T[:, k], [5, 50, 95]).round(2)) for k in range(4)])


# ---------------- ossos do balanço ----------------
# Nome: onde nasce, em milímetros da cabeça final (x para a esquerda dele, y para trás, z acima do queixo).
OSSOS = {
    'CabeloFranjaE': (24, -80, 190), 'CabeloFranjaD': (-30, -80, 190), 'CabeloTemporaE': (92, 5, 170), 'CabeloTemporaD': (-92, 5, 170),
    'CabeloNucaE': (55, 110, 130), 'CabeloNucaC': (0, 135, 130), 'CabeloNucaD': (-55, 110, 130), 'CabeloTopo': (0, 40, 235),
}


def pesos(X, zq, x0, y0):
    """Peso de cada osso do balanço por vértice: nada na raiz, crescendo até a ponta; o resto fica com Head."""
    x = (X[:, 0] - x0) * 1000; y = (X[:, 1] - y0) * 1000; z = (X[:, 2] - zq) * 1000
    az = np.degrees(np.arctan2(np.abs(x), -y))                      # 0 na frente, 90 ao lado, 180 atrás
    frente = 1 - suave(42, 66, az); tras = suave(112, 138, az); lado = np.clip(1 - frente - tras, 0, 1)
    E = suave(-14, 14, x); meio = np.exp(-(x / 34) ** 2) * tras
    cai_f = suave(196, 118, z) ** 1.3; cai_l = suave(178, 78, z) ** 1.3; cai_t = suave(150, 25, z) ** 1.3
    raio = np.sqrt((x / 105) ** 2 + ((y - 0) / 118) ** 2 + ((z - 120) / 128) ** 2)
    topo = suave(186, 236, z) * suave(0.90, 1.10, raio)
    W = {'CabeloFranjaE': frente * cai_f * E, 'CabeloFranjaD': frente * cai_f * (1 - E), 'CabeloTemporaE': lado * cai_l * E, 'CabeloTemporaD': lado * cai_l * (1 - E),
         'CabeloNucaE': (tras - meio) * cai_t * E, 'CabeloNucaD': (tras - meio) * cai_t * (1 - E), 'CabeloNucaC': meio * cai_t, 'CabeloTopo': topo * 0.8}
    return {k: np.clip(v, 0, 0.94) for k, v in W.items()}
