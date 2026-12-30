"""O que o corpo faz ao pano no caminho: perna que fura a saia, camisa que fura o pano do ombro.
python panos_mede.py <pasta da captura -zxatores -zxparte anda> matinta carmem justino jorge
Lê a-passo-<nome>-<trecho>-NN.bin (a pele a cada 15 quadros) e a ficha do modelo."""
import glob, os, re, sys
from multiprocessing import Pool
import numpy as np
from atores_mede import Modelo, Solido, le_bin, le_fbx, MODELOS


def grupos(pessoa):
    """Peso cru de cada vértice do modelo nas cadeias de pano e nas pernas."""
    R = le_fbx(os.path.join(MODELOS, pessoa + '.fbx')); ob = [k for n, _, F in R if n == 'Objects' for k in F]; con = [q[1] for n, _, F in R if n == 'Connections' for q in F]
    nome = lambda k: k[1][1].split(b'\0')[0].decode(); g = next(k for k in ob if k[0] == 'Geometry' and nome(k) == pessoa and k[1][2] == b'Mesh')
    pele = [a[1] for a in con if a[2] == g[1][0]]; pele = {a[1] for a in con if a[2] in pele}; n = len([x for x in g[2] if x[0] == 'Vertices'][0][1][0]) // 3
    G = {k: np.zeros(n) for k in ('saia', 'pano', 'faixa', 'perna', 'tudo')}
    for k in ob:
        if k[0] != 'Deformer' or k[1][0] not in pele or k[1][2] != b'Cluster': continue
        d = {x[0]: x[1][0] for x in k[2]}
        if 'Indexes' not in d: continue
        b = nome(k); G['tudo'][d['Indexes']] += d['Weights']
        for c, m in (('saia', 'zx_saia'), ('pano', 'zx_pano'), ('faixa', 'zx_faixa'), ('perna', 'Leg|Foot|Toe|joelho|coxa|canela')):
            if re.search(m, b): G[c][d['Indexes']] += d['Weights']
    return G


def cruza(A, B, V, T):
    """Quais segmentos A→B atravessam algum triângulo, e a que distância de B."""
    a, u, v = V[T[:, 0]], V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]; fora = np.zeros(len(A))
    for i, (p, q) in enumerate(zip(A, B)):
        d = q - p; h = np.cross(d, v); e = (u * h).sum(1); ok = abs(e) > 1e-12; f = 1 / np.where(ok, e, 1); s = p - a; x = f * (s * h).sum(1); w = np.cross(s, u); y = f * (w @ d); t = f * (v * w).sum(1)
        k = ok & (x >= 0) & (y >= 0) & (x + y <= 1) & (t > .02) & (t < 1)
        if k.any(): fora[i] = (1 - t[k].min()) * np.linalg.norm(d)
    return fora


def um(arg):
    pasta, pessoa, arq = arg; Mo = Modelo(pessoa, pasta); G = grupos(pessoa); P = le_bin(arq); _, V, uv, T = P[0]; l = np.maximum(Mo.veste(uv), 0); g = {k: v[l] for k, v in G.items()}; r = dict(arq=os.path.basename(arq))
    saia, pano, perna = g['saia'] > .2, g['pano'] > .2, (g['perna'] > .75) & (g['saia'] < .05)
    if saia.sum() > 200 and perna.any():
        S = T[saia[T].all(1)]; i = np.where(perna)[0]; i = i[np.unique(V[i].round(3), axis=0, return_index=True)[1]]; meio = V[saia].mean(0); i = i[(V[i][:, 1] > V[saia][:, 1].min() + .01)]; A = np.stack([np.full(len(i), meio[0]), V[i][:, 1], np.full(len(i), meio[2])], 1); f = cruza(A, V[i], V, S); r['perna'] = (int((f > .004).sum()), f.max() * 1000 if len(f) else 0., V[i][f.argmax()].round(2).tolist() if len(f) and f.max() > 0 else None)
    for c, m in (('pano', pano), ('faixa', g['faixa'] > .6)):
        if m.sum() < 40: continue
        C = Solido(V, T[~m[T].any(1)]); i = np.where(m)[0]; d = i[C.voltas(V[i]) > .5]; D = C.longe(V[d])[0] * 1000 if len(d) else np.zeros(1); r[c] = (len(d) / len(i), D.max(), V[d][D.argmax()].round(2).tolist() if len(d) else None)
    return pessoa, r


if __name__ == '__main__':
    pasta = sys.argv[1]; A = [(pasta, n, f) for n in sys.argv[2:] for f in sorted(glob.glob(os.path.join(pasta, f'*passo-{n}-*.bin')))]
    with Pool(8) as p: R = p.map(um, A)
    for n in sys.argv[2:]:
        r = [x for m, x in R if m == n]; print('==', n, len(r), 'quadros')
        for k in ('perna', 'pano', 'faixa'):
            L = [(x[k][1], x['arq'][-10:-4], x[k]) for x in r if k in x]
            if L: print('  ', k, 'ruins', sum(a[0] > 8 for a in L), 'de', len(L), '| piores', [(a[1], round(a[0], 1), a[2][0] if isinstance(a[2][0], int) else round(a[2][0], 3), a[2][2]) for a in sorted(L, reverse=True)[:6]])
