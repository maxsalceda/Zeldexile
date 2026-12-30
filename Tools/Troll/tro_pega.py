"""Calcula a pegada do porrete: quanto gira cada junta da mão direita para cada falange encostar no cabo sem entrar nele e o polegar fechar por cima,
do outro lado, contra a ponta do indicador. Mede na malha do modelo pronto (o raio do cabo por altura e ângulo, com a corda) e imprime as linhas de
PEGADA para colar no tro_anima.py. Refazer só se mudarem a mão, o cabo ou o lugar da pegada no rig. Leva uns 15 s:

    blender -b --factory-startup Builds/troll/troll.blend -P Tools/Troll/tro_pega.py
"""
import sys, os, types, time
sys.path.insert(0, os.path.abspath('Tools/Troll'))
import numpy as np, bpy, math
from mathutils.bvhtree import BVHTree
from mathutils import Vector
A = types.ModuleType('v'); A.__file__ = os.path.abspath('Tools/Troll/tro_anima.py'); src = open(A.__file__, encoding='utf-8').read(); exec(compile(src, A.__file__, 'exec'), A.__dict__)
ro = bpy.data.objects['troll_rig']; A.carrega(ro); ini = time.time()
def malha(nome):
    o = bpy.data.objects[nome]; me = o.data; n = len(me.vertices); P = np.zeros(n * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3); W = np.zeros((n, len(A.OSSOS))); nomes = [g.name for g in o.vertex_groups]
    for v in me.vertices:
        for g in v.groups:
            if nomes[g.group] in A.IX: W[v.index, A.IX[nomes[g.group]]] = g.weight
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9); me.calc_loop_triangles(); return P, W, np.array([t.vertices[:] for t in me.loop_triangles])
P, W, T = malha('troll'); Q, WQ, TQ = malha('troll_pecas'); e = A.EIXO['_D']; ax, fr, pm, C = e['ao_longo'], e['frente'], e['palma'], e['centro']; flex = np.cross(fr, pm)
# raio do cabo por altura e ângulo (o de fora: corda, nó), numa grade
q = Q[WQ[:, A.IX['arma']] > .5] - C; h = q @ ax; an = np.degrees(np.arctan2(q @ pm, q @ fr)) % 360; ra = np.hypot(q @ pm, q @ fr); HB = np.arange(-.18, .24, .015); G = np.full((len(HB), 24), np.nan)
for i, a in enumerate(HB):
    for j in range(24):
        k = (abs(h - a) < .014) & (abs((an - j * 15 + 180) % 360 - 180) < 12)
        if k.any(): G[i, j] = np.percentile(ra[k], 85)
for i in range(len(HB)):
    m = np.nanmedian(G[i]) if np.isfinite(G[i]).any() else .048; G[i][~np.isfinite(G[i])] = m
def folga_cabo(v):
    x = v - C; hh = x @ ax; a = (np.degrees(np.arctan2(x @ pm, x @ fr)) % 360) / 15; r = np.hypot(x @ pm, x @ fr); i = np.clip((hh - HB[0]) / .015, 0, len(HB) - 1.001); i0 = i.astype(int); fi = i - i0; j0 = a.astype(int) % 24; fj = a - a.astype(int); j1 = (j0 + 1) % 24
    R = (G[i0, j0] * (1 - fj) + G[i0, j1] * fj) * (1 - fi) + (G[i0 + 1, j0] * (1 - fj) + G[i0 + 1, j1] * fj) * fi; return r - R
def rv(v):
    g = float(np.linalg.norm(v)); return A.I3 if g < 1e-6 else A.rot(np.array(v) / g, g)
BASE = A.Pose(); R0, X0 = BASE.fk(); L = '_D'
def posa(rots):
    """rots: {osso: vetor de giro em graus}. Devolve R, X só da mão."""
    R, X = {'mao_D': A.I3}, {'mao_D': A.B['mao_D'][0]}
    for d in list(A.DEDOS) + ['polegar']:
        pai, b0 = 'mao_D', A.B['mao_D'][0]
        for f in (1, 2, 3):
            n = f'{d}{f}_D'; X[n] = X[pai] + R[pai] @ (A.B[n][0] - A.B[pai][0]); R[n] = R[pai] @ rv(rots.get(n, (0, 0, 0))); pai = n
    return R, X
def pele(idx, R, X):
    out = np.zeros((len(idx), 3)); tot = np.zeros(len(idx))
    for n in R:
        w = W[idx, A.IX[n]]
        if w.any(): out += w[:, None] * ((P[idx] - A.B[n][0]) @ R[n].T + X[n]); tot += w
    return out + (1 - tot)[:, None] * P[idx]
def nm(f, x0, passo, n=900):
    N = len(x0); S = [np.array(x0, float)] + [np.array(x0, float) + np.eye(N)[i] * passo[i] for i in range(N)]; F = [f(s) for s in S]
    for _ in range(n):
        o = np.argsort(F); S = [S[i] for i in o]; F = [F[i] for i in o]
        if F[-1] - F[0] < 1e-9: break
        c = np.mean(S[:-1], 0); r = c + (c - S[-1]); fr_ = f(r)
        if fr_ < F[0]:
            x = c + 2 * (c - S[-1]); fx = f(x); S[-1], F[-1] = (x, fx) if fx < fr_ else (r, fr_)
        elif fr_ < F[-2]: S[-1], F[-1] = r, fr_
        else:
            x = c + .5 * (S[-1] - c); fx = f(x)
            if fx < F[-1]: S[-1], F[-1] = x, fx
            else: S = [S[0]] + [S[0] + .5 * (s - S[0]) for s in S[1:]]; F = [F[0]] + [f(s) for s in S[1:]]
    return S[int(np.argmin(F))], min(F)
dono = np.array([A.OSSOS[int(w.argmax())] for w in W]); SOL = {}
def aval(d, rots, falar=False):
    R, X = posa(rots); s = []; pen = 0.
    for f in (1, 2, 3):
        idx = np.where(dono == f'{d}{f}_D')[0]; g = folga_cabo(pele(idx, R, X)); s.append(float(g.min())); pen += float((np.maximum(0, -.005 - g) ** 2).sum())
    return s, pen, R, X
for d in A.DEDOS:
    def rots(x): return {f'{d}1_D': flex * x[0] + pm * x[3], f'{d}2_D': flex * x[1], f'{d}3_D': flex * x[2]}
    def custo(x):
        s, pen, R, X = aval(d, rots(x)); lim = sum(max(0, lo - v) ** 2 + max(0, v - hi) ** 2 for v, lo, hi in zip(x, (-12, 5, 5, -8), (80, 90, 70, 8)))
        return .5 * (s[0] + .002) ** 2 * 1e4 + (s[1] + .002) ** 2 * 1e4 + (s[2] + .002) ** 2 * 1e4 + pen * 3e4 + lim * .5 + x[3] ** 2 * .004 + (x[2] - .72 * x[1]) ** 2 * .0008
    x, c = min((nm(custo, x0, (8, 8, 8, 3)) for x0 in ((25, 50, 40, 0), (40, 52, 38, 0), (5, 60, 50, 0), (0, 20, 30, 0), (10, 10, 30, 0), (20, 20, 20, 0), (-8, 40, 35, 0), (35, 30, 25, 0))), key=lambda r: r[1])
    s, pen, R, X = aval(d, rots(x)); SOL.update(rots(x))
    print(f"[pega] {d}: ângulos {x.round(1)} folgas {[round(v * 100, 1) for v in s]} cm dentro {pen:.5f} custo {c:.4f}")
# polegar: fecha por cima do cabo, contra a ponta do indicador
R, X = posa(SOL); ind = np.where(np.isin(dono, [f'{d}{f}_D' for d in A.DEDOS for f in (1, 2, 3)]))[0]; mapa = {v: i for i, v in enumerate(ind)}; tr = np.array([[mapa[a] for a in t] for t in T if all(a in mapa for a in t)]); bv = BVHTree.FromPolygons(pele(ind, R, X).tolist(), tr.tolist())
pol = [np.where(dono == f'polegar{f}_D')[0] for f in (1, 2, 3)]; t0 = A.unit(A.B['polegar2_D'][0] - A.B['polegar1_D'][0]); fx = A.unit(np.cross(fr, -pm))
def rp(x): return {**SOL, 'polegar1_D': np.array(x[:3]), 'polegar2_D': fx * x[3] + ax * 0 + pm * x[5], 'polegar3_D': fx * x[4]}
def mede(x):
    R, X = posa(rp(x)); s = []; pen = 0.; di = 0.; todos = []
    for f in (0, 1, 2):
        v = pele(pol[f], R, X); g = folga_cabo(v); s.append(float(g.min())); pen += float((np.maximum(0, -.004 - g) ** 2).sum()); todos.append(v)
    for v in np.vstack(todos[1:]):
        n = bv.find_nearest(Vector(v), .06)
        if n[0] is not None:
            dd = float((Vector(v) - n[0]) @ n[1])
            if dd < 0: di += min(0., dd + .003) ** 2
    pt = X['polegar3_D'] + R['polegar3_D'] @ (A.B['polegar3_D'][1] - A.B['polegar3_D'][0]); q = pt - C; return s, pen, di, np.array([q @ ax, q @ fr, q @ pm])
def custo(x):
    s, pen, di, pt = mede(x); alvo = np.array([.085, .030, .078]); lim = max(0, np.linalg.norm(x[:3]) - 45) ** 2 + sum(max(0, lo - v) ** 2 + max(0, v - hi) ** 2 for v, lo, hi in zip(x[3:], (0, 5, -15), (60, 65, 15)))
    return (s[1] + .002) ** 2 * 1e4 + (s[2] + .002) ** 2 * 2e4 + pen * 3e4 + di * 3e4 + float((((pt - alvo) * (1, .7, .3)) ** 2).sum()) * 1.5e3 + lim * .02 + float(np.dot(x[:3], x[:3])) * 2e-4 + x[5] ** 2 * .001
melhor = min((nm(custo, x0, (10, 10, 10, 10, 10, 5), 700) for x0 in ([*(-ax * 0 + fr * 20), 15, 25, 0], [*(pm * 20), 20, 30, 0], [*(fr * 25 - pm * 15), 25, 25, 0], [*(fx * 15 + fr * 25), 10, 30, 0])), key=lambda r: r[1]); x = melhor[0]; s, pen, di, pt = mede(x); SOL = rp(x)
s0, p0, d0, pt0 = mede([0, 0, 0, 0, 0, 0]); print(f"[pega] polegar aberto: folgas {[round(v * 100, 1) for v in s0]} ponta {pt0.round(3)} | fechado: giro1 {np.round(x[:3], 1)} ({np.linalg.norm(x[:3]):.0f} graus) flexões {np.round(x[3:], 1)} folgas {[round(v * 100, 1) for v in s]} dentro {pen:.5f} no indicador {di:.6f} ponta {pt.round(3)} custo {melhor[1]:.3f}")
print('PEGADA = dict(\n' + ',\n'.join(f'    {d}=(' + ', '.join('(' + ', '.join(f'{round(float(a), 1) + 0.:g}' for a in SOL[f'{d}{f}_D']) + ')' for f in (1, 2, 3)) + ')' for d in list(A.DEDOS) + ['polegar']) + ')')
print('[pega] segundos', round(time.time() - ini, 1))
