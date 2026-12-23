"""a50: tira o cabelo de vestida.glb (Builds/anahi/a50_bruto.npz: malha soldada e cor por triângulo) e o leva para o espaço dela. Sai a51.npz e a51.blend."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, bpy, bmesh, time
import numpy as np
t0 = time.time()
def diz(*a): print('[a50]', *a, '(%.0f s)' % (time.time() - t0), flush=True)
z = np.load(A.OUT + '/a50_bruto.npz'); X, F, col = z['X'].astype(float), z['F'], z['col'].astype(float); n = len(X); C = X[F].mean(1); lum = col @ [.3, .59, .11]
# ---- cor alisada pela vizinhança decide o que é cabelo
E = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); idf = np.tile(np.arange(len(F)), 3); o = np.argsort(E[:, 0] * n + E[:, 1], kind='stable'); ch = (E[:, 0] * n + E[:, 1])[o]; ig = np.nonzero(ch[1:] == ch[:-1])[0]; a, b = idf[o[ig]], idf[o[ig + 1]]; gr = np.maximum(np.bincount(np.r_[a, b], minlength=len(F)), 1)
esc = ((lum < .24) | ((lum < .42) & (col[:, 2] > col[:, 0] + .02))).astype(float); esc[C[:, 2] < -.20] = 0
for _ in range(6): esc = .4 * esc + .6 * (np.bincount(a, esc[b], len(F)) + np.bincount(b, esc[a], len(F))) / gr
cab = esc > .5
def comp(m):
    r = np.where(m, np.arange(len(F)), -1); k = m[a] & m[b]; aa, bb = a[k], b[k]
    while True:
        nr = r.copy(); lo = np.minimum(r[aa], r[bb]); np.minimum.at(nr, r[aa], lo); np.minimum.at(nr, r[bb], lo); np.minimum.at(nr, aa, lo); np.minimum.at(nr, bb, lo); q = nr[m]
        for _ in range(3): q = nr[q]
        nr[m] = q
        if (nr == r).all(): return r
        r = nr
def tira(m, menos):
    r = comp(m); u, q = np.unique(r[m], return_counts=True); return m & np.isin(r, u[q >= menos])
cab = ~tira(~cab, 150); diz('faces escuras', int(cab.sum()))
# abertura: o que é tira estreita presa à pele (pálpebra, sobrancelha, linha do queixo, lasca sobre o ombro) sai
Eu = np.unique(E, axis=0); L = np.linalg.norm(X[Eu[:, 0]] - X[Eu[:, 1]], axis=1)
def dist(fonte, ate):
    d = np.where(fonte, 0, 9.)
    for _ in range(60):
        nd = d.copy(); np.minimum.at(nd, Eu[:, 0], d[Eu[:, 1]] + L); np.minimum.at(nd, Eu[:, 1], d[Eu[:, 0]] + L); nd[nd > ate] = np.where(nd[nd > ate] < 9, 8, 9)
        if np.allclose(nd, d): break
        d = nd
    return d
fora = np.zeros(n, bool); fora[F[~cab]] = True; R = .0065; d = dist(fora, .03); miolo = tira(cab & (d[F].min(1) > R), 4000); vm = np.zeros(n, bool); vm[F[miolo]] = True; cab2 = cab & (dist(vm, .03)[F].max(1) < R * 1.35); cab2 = tira(cab2, 4000); cab2 = ~tira(~cab2, 150) & cab; diz('depois da abertura', int(cab2.sum())); cab = cab2
# ---- do modelo vestido para ela: na cabeça escala 1,00 pelos olhos e pelo nariz; no corpo .89 na largura; o comprimento desce até o quadril
sv = lambda x, p, q: (lambda t: t * t * (3 - 2 * t))(np.clip((x - p) / (q - p), 0, 1))
Zt = np.array([-.95, -.129, .30, .52, .66, .7895, .9495]); Zd = np.array([.0, .795, 1.150, 1.305, 1.405, 1.5368, 1.696])
import an_campo as AC
def leva(P):
    w = sv(P[:, 2], .50, .72); e = .89 + .11 * w; r = P.copy(); r[:, 0] = (P[:, 0] + .001) * e; yb = P[:, 1] * .89 + DY; yh = P[:, 1] * 1.0 + .0385; r[:, 1] = yb * (1 - w) + yh * w; r[:, 2] = AC.liso(P[:, 2], Zt, Zd); return r
DY = 0; bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a40.blend'); O = bpy.data.objects; cam = U.co(O['Anahi_Camisa']); resto = X[np.unique(F[~cab])]
def costas(P, z0, dz): k = (np.abs(P[:, 2] - z0) < dz) & (np.abs(P[:, 0]) < .05); return P[k][:, 1].max(), P[k][:, 1].min()
RR = leva(resto); difs = [(z0, np.array(costas(cam, z0, .01)) - np.array(costas(RR, z0, .01))) for z0 in (1.0, 1.05, 1.1, 1.15, 1.2, 1.25)]; print([(z0, d_.round(3).tolist()) for z0, d_ in difs]); DY = float(np.mean([d_[0] for _, d_ in difs])); diz('desloca o corpo %.4f em y' % DY)
Y = leva(X); np.savez(A.OUT + '/a51.npz', X=Y, F=F[cab], resto=F[~cab])
def obj(nome, X, F):
    ids, inv = np.unique(F, return_inverse=True); me = bpy.data.meshes.new(nome); me.from_pydata([tuple(p) for p in X[ids]], [], inv.reshape(-1, 3).tolist()); o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o); me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool)); return o
c = obj('Cabelo', Y, F[cab]); bm = bmesh.new(); bm.from_mesh(c.data); ab = [e for e in bm.edges if e.is_boundary]; vis = set(); lacos = []
for e in ab:
    if e in vis: continue
    pilha = [e]; vis.add(e); g = []
    while pilha:
        q = pilha.pop(); g.append(q)
        for v in q.verts:
            for w in v.link_edges:
                if w.is_boundary and w not in vis: vis.add(w); pilha.append(w)
    lacos.append(g)
for g in sorted(lacos, key=len, reverse=True)[:30]: P = np.array([v.co for e in g for v in e.verts]); print(len(g), 'x', P[:, 0].min().round(3), P[:, 0].max().round(3), 'y', P[:, 1].min().round(3), P[:, 1].max().round(3), 'z', P[:, 2].min().round(3), P[:, 2].max().round(3))
print('laços', len(lacos)); bpy.ops.wm.save_as_mainfile(filepath=A.OUT + '/a51.blend', compress=True); diz('pronto')
