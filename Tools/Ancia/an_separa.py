"""Lê o .glb (sem o Blender, em segundos), solda os pontos e separa madeira de folhagem pela cor e pelo lugar.  python an_separa.py <arquivo.glb> <pasta de trabalho>"""
import sys, json, struct, time, numpy as np
from PIL import Image; Image.MAX_IMAGE_PIXELS = None
T = time.time(); W = sys.argv[2]; f = open(sys.argv[1], 'rb'); f.read(12); n, _ = struct.unpack('<II', f.read(8)); j = json.loads(f.read(n)); base = 20 + n + 8
def vista(k): b = j['bufferViews'][k]; f.seek(base + b.get('byteOffset', 0)); return f.read(b['byteLength'])
def acc(k): a = j['accessors'][k]; c = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[a['type']]; return np.frombuffer(vista(a['bufferView']), {5126: '<f4', 5125: '<u4'}[a['componentType']], a['count'] * c, a['byteOffset']).reshape(-1, c)
p = j['meshes'][0]['primitives'][0]; P, U, F = acc(p['attributes']['POSITION']), acc(p['attributes']['TEXCOORD_0']), acc(p['indices']).reshape(-1, 3).astype(np.int32)
P = P[:, [0, 2, 1]] * np.array([1, -1, 1], np.float32); k = np.round((P + 2) * 200000).astype(np.int64); _, i, inv = np.unique((k[:, 0] << 42) | (k[:, 1] << 21) | k[:, 2], return_index=True, return_inverse=True)
V = P[i]; G = inv.reshape(-1)[F].astype(np.int32); open(f'{W}/img0.jpg', 'wb').write(vista(j['images'][0]['bufferView'])); im = np.asarray(Image.open(f'{W}/img0.jpg').convert('RGB')); h = im.shape[0]
u = U[F].mean(1); C = im[np.clip((u[:, 1] * h).astype(int), 0, h - 1), np.clip((u[:, 0] * h).astype(int), 0, h - 1)]; c = V[G].mean(1); r = np.hypot(c[:, 0], c[:, 1]); z = c[:, 2]; m = len(V)
# Folha é onde o verde passa do vermelho, alisado pela vizinhança; o musgo do tronco também é verde, por isso o lugar decide ali.
g = np.repeat((C[:, 1].astype(np.float32) - C[:, 0]) / 255, 3); w = np.maximum(np.bincount(G.ravel(), minlength=m), 1); s = np.bincount(G.ravel(), g, m) / w
for _ in range(12): s = np.bincount(G.ravel(), np.repeat(s[G].mean(1), 3), m) / w
folha = (s[G].mean(1) > .02) & ~((z < -.02) & (r < .30) | (z < -.35) | (r < .10) & (z < .08))
def pecas(F, n):
    p = np.arange(n); E = np.concatenate([F[:, :2], F[:, 1:]])
    while len(E):
        a, b = p[E[:, 0]], p[E[:, 1]]; d = a != b; E, a, b = E[d], a[d], b[d]
        if not len(E): break
        lo, hi = np.minimum(a, b), np.maximum(a, b); o = np.argsort(-lo); p[hi[o]] = lo[o]
        while (p[p] != p).any(): p = p[p]
    return p
# Farelo de madeira solto dentro das ramadas não se vê; a sola fica debaixo da terra.
nrm = np.cross(V[G[:, 1]] - V[G[:, 0]], V[G[:, 2]] - V[G[:, 0]]); nz = nrm[:, 2] / np.maximum(np.linalg.norm(nrm, axis=1), 1e-20); k = np.where(~folha)[0]; q = pecas(G[k], m)[G[k][:, 0]]; _, inv, cont = np.unique(q, return_inverse=True, return_counts=True)
fica = np.zeros(len(G), bool); fica[k[cont[inv] > 900]] = True; print('madeira', len(k), 'sem farelo', fica.sum(), 'peças', (cont > 900).sum()); fica &= ~((nz < -.55) & (z < -.55))
# O miolo das ramadas quase não se vê, e lá as folhas se cruzam em milhares de túneis que prenderiam a redução: só fica o que duas vistas alcançam.
# As frestas que sobram, o miolo escuro (an_miolo.py) tapa por dentro.
def visto(k, vistas=44, tela=.004, folga=.004):
    c = V[G[k]].mean(1); v = np.zeros(len(k), np.int8); i = np.arange(vistas) + .5; h = 1 - 2 * i / vistas; a = i * 2.39996; L = int(3 / tela) + 2
    for d in np.stack([np.cos(a) * np.sqrt(1 - h * h), np.sin(a) * np.sqrt(1 - h * h), h], 1).astype(np.float32):
        e = np.cross(d, [0, 0, 1] if abs(d[2]) < .9 else [1, 0, 0]).astype(np.float32); e /= np.linalg.norm(e); o = np.cross(d, e); q = ((c @ o + 1.5) / tela).astype(np.int32) * L + ((c @ e + 1.5) / tela).astype(np.int32); z = c @ d
        t = np.full(L * L, -9, np.float32); np.maximum.at(t, q, z); v += z > t[q] - folga
    return v > 1
def grava(nome, x): i, inv = np.unique(G[x], return_inverse=True); np.savez(f'{W}/{nome}.npz', V=V[i], F=inv.reshape(-1, 3).astype(np.int32), U=U[F[x]], C=C[x]); print(nome, len(i), len(x), '%.0f s' % (time.time() - T), flush=True)
grava('madeira', np.where(fica)[0]); k = np.where(folha)[0]; grava('folha', k); x = visto(k)
for _ in range(2): m = np.zeros(len(V), bool); m[G[k[x]]] = True; x = m[G[k]].all(1) | x     # fecha os furinhos dentro de uma folha
k = k[x]; _, inv, cont = np.unique(pecas(G[k], len(V))[G[k][:, 0]], return_inverse=True, return_counts=True); print('peças', len(cont), 'faces nas de menos de 40, 100, 250:', [int(cont[cont < n].sum()) for n in (40, 100, 250)], [int((cont >= n).sum()) for n in (40, 100, 250)])
# Os frutos do original são bolas lisas de 2 m que pairam ao lado das ramadas: reduzidas, virariam pedras verdes no ar. Saem todas.
def frutos(P, c, a):    # acha as bolas pela cor de oliva e pela forma
    o = (c[:, 2] < 26) & (c[:, 0] > 68) & (c[:, 1].astype(int) - c[:, 0] < 42); Q, s = P[o], a[o]; u, inv = np.unique(np.floor(Q / .03).astype(int), axis=0, return_inverse=True); inv = inv.ravel(); w = np.bincount(inv, s); rng = np.random.default_rng(3); bolas = []; livre = np.ones(len(Q), bool)
    for i in np.argsort(-w)[:400]:
        for _ in range(2):
            m = np.where(livre & (np.linalg.norm(Q - (u[i] + .5) * .03, axis=1) < .045))[0]
            if s[m].sum() < 8e-4: break
            q = Q[m]; melhor = (0, None, 0)
            for _ in range(160):
                p = q[rng.choice(len(q), 4, replace=False)].astype(float); M = 2 * (p[1:] - p[0])
                if abs(np.linalg.det(M)) < 1e-9: continue
                x = np.linalg.solve(M, (p[1:] ** 2).sum(1) - (p[0] ** 2).sum()); r = np.linalg.norm(p[0] - x)
                if .016 < r < .032:
                    v = s[m][np.abs(np.linalg.norm(q - x, axis=1) - r) < .0016].sum()
                    if v > melhor[0]: melhor = (v, x, r)
            if melhor[0] < .4 * 4 * np.pi * max(melhor[2], .02) ** 2: break
            bolas.append(melhor); livre &= np.linalg.norm(Q - melhor[1], axis=1) > melhor[2] * 1.15
    return bolas
g = V[G[k]].mean(1); a = np.linalg.norm(np.cross(V[G[k, 1]] - V[G[k, 0]], V[G[k, 2]] - V[G[k, 0]]), axis=1) / 2; bolas = frutos(g, C[k], a); m = np.ones(len(k), bool)
for v, x, r in bolas: m &= np.linalg.norm(g - x, axis=1) > r * 1.12; print('fruto', x.round(3), round(r, 4), round(v / (4 * np.pi * r * r), 2))
k = k[m]; _, inv, cont = np.unique(pecas(G[k], len(V))[G[k][:, 0]], return_inverse=True, return_counts=True)
# As peças soltas são lascas de folha; as ramadas têm dezenas de milhares de faces cada.
k = k[cont[inv] >= 3000]; print('folha à vista', len(k), flush=True)
# Seis fatias em volta do tronco: seis Blenders reduzem ao mesmo tempo.
o = k[np.argsort(np.arctan2(c[k, 1], c[k, 0]))]
for j, x in enumerate(np.array_split(o, 6)): grava(f'fatia{j}', x)
