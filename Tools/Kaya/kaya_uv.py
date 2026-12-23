"""UV das malhas do Kaya: faces que atravessam de uma ilha a outra do atlas.

Fechar furos, barras e bainhas cria faces cujos cantos ficam em ilhas diferentes da textura. Uma face assim, de 1 cm no
corpo, cobre vários centímetros do atlas e passa pelo vão escuro entre as ilhas: no jogo vira um pontinho ou um risco
escuro no tecido. `conserta_uv` acha essas faces pela densidade (pixels de textura por metro, muito acima da mediana da
peça) e dá a cada uma o UV da vizinha boa, espelhado na aresta comum: ela passa a mostrar o mesmo pano da vizinha.
"""
import numpy as np


def _le(me):
    n = len(me.loops)
    co = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    lv = np.zeros(n, dtype=np.int64); me.loops.foreach_get('vertex_index', lv)
    uv = np.zeros(n * 2); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
    lt = np.zeros(len(me.polygons), dtype=np.int64); me.polygons.foreach_get('loop_total', lt)
    assert (lt == 3).all(), 'a malha precisa estar em triângulos'
    ls = np.zeros(len(me.polygons), dtype=np.int64); me.polygons.foreach_get('loop_start', ls)
    assert (ls == np.arange(len(ls)) * 3).all()
    mi = np.zeros(len(me.polygons), dtype=np.int64); me.polygons.foreach_get('material_index', mi)
    return co, lv.reshape(-1, 3), uv.reshape(-1, 3, 2), mi


def _ruins(P, U, mi, materiais, limiar):
    e3 = np.linalg.norm(P - np.roll(P, -1, axis=1), axis=2)
    eu = np.linalg.norm(U - np.roll(U, -1, axis=1), axis=2)
    r = eu / np.maximum(e3, 1e-7)
    ruim = np.zeros(len(P), dtype=bool)
    for m in materiais:
        s = mi == m
        if not s.any():
            continue
        med = np.median(r[s])
        alto = r.max(axis=1) / med
        torto = r.max(axis=1) / np.maximum(r.min(axis=1), 1e-9)
        # degeneradas no corpo (aresta de comprimento quase nulo) não contam: não mostram textura nenhuma
        ruim |= s & (e3.min(axis=1) > 1e-5) & (alto > limiar) & ((torto > 2.2) | (alto > 6.0))
    return ruim


def conserta_uv(o, materiais=None, limiar=2.5, voltas=24, faixas=()):
    """Devolve (faces consertadas, faces que ficaram sem vizinha boa). faixas: retângulos do atlas (u0, v0, u1, v1) desenhados
    para a peça, com densidade própria: as faces deles ficam como estão."""
    me = o.data
    co, lv, U, mi = _le(me)
    if materiais is None:
        materiais = range(len(me.materials))
    P = co[lv]
    ruim = _ruins(P, U, mi, materiais, limiar)
    for u0, v0, u1, v1 in faixas:
        ruim &= ~((U > np.array([u0, v0]) - 1e-5) & (U < np.array([u1, v1]) + 1e-5)).all(axis=(1, 2))
    total = int(ruim.sum())
    if total == 0:
        return 0, 0
    viz = {}
    for f in range(len(lv)):
        for k in range(3):
            a, b = int(lv[f, k]), int(lv[f, (k + 1) % 3])
            viz.setdefault((a, b) if a < b else (b, a), []).append(f)
    for _ in range(voltas):
        feitas = []
        for f in np.nonzero(ruim)[0]:
            melhor = None
            for k in range(3):
                a, b = int(lv[f, k]), int(lv[f, (k + 1) % 3])
                for g in viz[(a, b) if a < b else (b, a)]:
                    if g == f or ruim[g] or mi[g] != mi[f]:
                        continue
                    comp = float(np.linalg.norm(co[a] - co[b]))
                    if melhor is None or comp > melhor[0]:
                        melhor = (comp, k, g, a, b)
            if melhor is None:
                continue
            _, k, g, a, b = melhor
            ia = int(np.nonzero(lv[g] == a)[0][0]); ib = int(np.nonzero(lv[g] == b)[0][0]); ic = 3 - ia - ib
            feitas.append((f, k, U[g, ia].copy(), U[g, ib].copy(), U[g, ic].copy()))
        if not feitas:
            break
        for f, k, ua, ub, uc in feitas:
            U[f, k] = ua; U[f, (k + 1) % 3] = ub; U[f, (k + 2) % 3] = uc
            ruim[f] = False
    me.uv_layers[0].data.foreach_set('uv', U.reshape(-1))
    me.update()
    return total - int(ruim.sum()), int(ruim.sum())


def triangulos_uv(o, material=None):
    """Os triângulos de UV (n, 3, 2) da malha, ou só os de um material."""
    _, _, U, mi = _le(o.data)
    return U if material is None else U[mi == material]
