"""Bancada da pintura do Troll: aplica tro_pintura.py à textura já pronta de Builds/troll e grava outra, para olhar antes de refazer o rig.
Uso: blender -b Builds/troll/troll.blend --python Tools/Troll/tro_pinta_ve.py -- [--saida Builds/troll/exp_cor.png] [--relevo]
Depois: bash Tools/Troll/ve.sh parado --t 0 --vistas costas --plano --cor Builds/troll/exp_cor.png"""
import os, sys, time
import numpy as np
import bpy
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI)
import tro_pintura as TP
arg = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def op(nome, padrao): return arg[arg.index(nome) + 1] if nome in arg else padrao
OUT = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'troll')); saida = os.path.abspath(op('--saida', os.path.join(OUT, 'exp_cor.png')))


def malha(o):
    """Como a Malha do tro_rig: vértices soldados por posição, triângulos, UV por canto, arestas, a ilha principal e as regiões pelos pesos."""
    me = o.data; n = len(me.vertices); P = np.empty(n * 3); me.vertices.foreach_get('co', P); P = P.reshape(-1, 3)
    li = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', li); uvl = np.empty(len(me.loops) * 2); me.uv_layers[0].data.foreach_get('uv', uvl); uvl = uvl.reshape(-1, 2)
    assert all(p.loop_total == 3 for p in me.polygons)
    ch = {}; s = np.array([ch.setdefault(tuple(np.round(p, 5)), len(ch)) for p in P]); m = len(ch); Q = np.zeros((m, 3)); Q[s] = P; tri = s[li.reshape(-1, 3)]
    e = np.concatenate([tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]]); ed = np.unique(np.sort(e[e[:, 0] != e[:, 1]], 1), axis=0); r = np.arange(m)
    while True:
        t = r.copy(); np.minimum.at(t, ed[:, 0], r[ed[:, 1]]); np.minimum.at(t, ed[:, 1], r[ed[:, 0]]); t = t[t]
        if (t == r).all(): break
        r = t
    ids, cnt = np.unique(r, return_counts=True); principal = r == ids[np.argmax(cnt)]
    nomes = [g.name for g in o.vertex_groups]; Wt = np.zeros((m, len(nomes)))
    for v in me.vertices:
        for q in v.groups: Wt[s[v.index], q.group] = max(Wt[s[v.index], q.group], q.weight)
    Wt /= np.maximum(Wt.sum(1, keepdims=True), 1e-9)
    return Q, tri, uvl, ed, principal, Wt, nomes


regioes = TP.regioes


if __name__ == '__main__':
    t0 = time.time(); o = bpy.data.objects['troll']; Q, tri, uvl, ed, principal, Wt, nomes = malha(o); R = regioes(Wt, nomes, principal)
    im = bpy.data.images.load(os.path.join(OUT, 'troll_cor.png')); W, H = im.size; px = np.empty(W * H * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(H, W, 4).copy()
    print('[pinta] vértices soldados', len(Q), 'triângulos', len(tri), 'principal', int(principal.sum()), 'tronco', int(R['tronco'].sum()), 'textura', W, H)
    if '--mapa' in arg:                         # cada texel da ilha principal com a sua posição no modelo: a bancada sem Blender (python tro_pintura.py mapa.npy saida.jpg) pinta em cima
        N, nf = TP.normais(Q, tri); cod = np.zeros(len(Q))
        for i_, nome_ in enumerate(('tronco', 'cabeca', 'braco_E', 'braco_D', 'perna_E', 'perna_D')): cod[R[nome_]] = i_ + 1
        iy, ix, P, Ns, fs = TP.colhe(np.where(principal[tri].all(1))[0], tri, uvl, Q, N, W, H, 0.)                 # colunas: x y z r g b nx ny nz região
        xs = np.concatenate([P, px[iy, ix, :3], Ns, cod[tri[fs]].max(1)[:, None]], 1).astype(np.float32); np.save(os.path.join(OUT, 'mapa_texels.npy'), xs); print('[pinta] mapa:', xs.shape); raise SystemExit
    c = TP.costas(px, Q, tri, uvl, ed, R, debug='relevo' if '--relevo' in arg else None); print('[pinta] texels:', c)
    if '--relevo' not in arg: print('[pinta] atlas: texels usados e estendidos', TP.estende(px, np.arange(len(tri)), uvl))
    n = bpy.data.images.new('exp', W, H, alpha=True); n.alpha_mode = 'CHANNEL_PACKED'; n.pixels.foreach_set(px.astype(np.float32).ravel()); n.filepath_raw = saida; n.file_format = 'PNG'; n.save()
    print('[pinta]', saida, 'em %.0f s' % (time.time() - t0))
