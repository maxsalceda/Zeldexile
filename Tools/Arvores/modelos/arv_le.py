"""Lê um .glb do Meshy (sem o Blender, em segundos), solda os pontos e separa madeira de folha pela cor e pelo lugar.
python arv_le.py <nome> <arquivo.glb> <pasta de trabalho>   grava <pasta>/<nome>.npz: V, F, U, C (cor da face), madeira (bool), e img_<nome>.png"""
import sys, json, struct, time, io, numpy as np
from PIL import Image; Image.MAX_IMAGE_PIXELS = None
from arv_lista import MODELOS

def le(arq):
    f = open(arq, 'rb'); f.read(12); n, _ = struct.unpack('<II', f.read(8)); j = json.loads(f.read(n)); base = 20 + n + 8
    def vista(k): b = j['bufferViews'][k]; f.seek(base + b.get('byteOffset', 0)); return f.read(b['byteLength'])
    def acc(k):
        a = j['accessors'][k]; c = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[a['type']]; t = {5126: '<f4', 5125: '<u4', 5123: '<u2'}[a['componentType']]
        return np.frombuffer(vista(a['bufferView']), t, a['count'] * c, a.get('byteOffset', 0)).reshape(-1, c)
    p = j['meshes'][0]['primitives'][0]; at = p['attributes']; P, U = acc(at['POSITION']), acc(at['TEXCOORD_0']); F = acc(p['indices']).reshape(-1, 3).astype(np.int32)
    k = j['materials'][p['material']]['pbrMetallicRoughness']['baseColorTexture']['index']; im = Image.open(io.BytesIO(vista(j['images'][j['textures'][k]['source']]['bufferView']))).convert('RGB')
    return P[:, [0, 2, 1]] * np.array([1, -1, 1], np.float32), U, F, im          # eixos do Blender: z para cima

def solda(P):
    k = np.round((P + 2) * 200000).astype(np.int64); _, i, inv = np.unique((k[:, 0] << 42) | (k[:, 1] << 21) | k[:, 2], return_index=True, return_inverse=True); return P[i], inv.reshape(-1).astype(np.int32)

def grade(c, q):                                                              # célula de cada ponto numa grade de lado q
    g = np.floor((c + 1.6) / q).astype(np.int64); n = int(3.2 / q) + 2; return g[:, 0] * n * n + g[:, 1] * n + g[:, 2], n

def alisa(c, x, w, q, vezes):                                                  # média de x (peso w) pela vizinhança, célula a célula
    k, n = grade(c, q); u, inv = np.unique(k, return_inverse=True); s = np.bincount(inv, x * w); m = np.bincount(inv, w)
    viz = [(a * n * n + b * n + d) for a in (-1, 0, 1) for b in (-1, 0, 1) for d in (-1, 0, 1)]
    onde = [np.searchsorted(u, u + v).clip(0, len(u) - 1) for v in viz]; vale = [u[o] == u + v for o, v in zip(onde, viz)]
    for _ in range(vezes): s, m = sum(s[o] * v for o, v in zip(onde, vale)), sum(m[o] * v for o, v in zip(onde, vale))
    return (s / np.maximum(m, 1e-20))[inv]

if __name__ == '__main__':
    nome, arq, W = sys.argv[1:4]; T = time.time(); d = MODELOS[nome]; P, U, F, im = le(arq); V, inv = solda(P); G = inv[F]; I = np.asarray(im); h, w = I.shape[:2]
    c = V[G].mean(1); u = U[F].mean(1); C = I[np.clip((u[:, 1] % 1 * h).astype(int), 0, h - 1), np.clip((u[:, 0] % 1 * w).astype(int), 0, w - 1)]
    a = np.linalg.norm(np.cross(V[G[:, 1]] - V[G[:, 0]], V[G[:, 2]] - V[G[:, 0]]), axis=1); z = c[:, 2]; z0, z1 = z.min(), z.max(); r = np.hypot(c[:, 0] - d.get('x', 0), c[:, 1] - d.get('y', 0))
    # Duas amostras certas (o pé do tronco e o alto da copa) ensinam a cor de cada um; o resto é decidido pela mais parecida, alisada pela vizinhança.
    X = C.astype(np.float32) / 255; L = X.sum(1, keepdims=True) / 3; X = np.concatenate([L, (X[:, :1] - X[:, 1:2]) / (L + .1), (X[:, 2:] - X[:, 1:2]) / (L + .1)], 1)
    pe = (z < z0 + d.get('pe', .2) * (z1 - z0)) & (z > z0 + .05) & (r < .16); alto = z > z0 + .7 * (z1 - z0); rng = np.random.default_rng(1)
    def amostra(m): k = np.where(m)[0]; return X[rng.choice(k, min(len(k), 60000))]
    A, B = amostra(pe), amostra(alto); S = np.cov(A.T) + np.cov(B.T) + np.eye(3) * 1e-4; g = np.linalg.solve(S, B.mean(0) - A.mean(0)); v = X @ g; ma, mb = np.median(A @ g), np.median(B @ g); v = np.clip((v - ma) / (mb - ma), -.5, 1.5)
    s = alisa(c, v, a, d.get('q', .006), 1); lim = d.get('lim', .5); madeira = s < lim
    madeira |= (z < z0 + d.get('tronco', .15) * (z1 - z0)); print(nome, len(F), 'faces', 'separa', round(float(np.linalg.norm((B.mean(0) - A.mean(0)) / np.sqrt(np.diag(S)))), 2), 'madeira %.3f' % (a[madeira].sum() / a.sum()), '%.0f s' % (time.time() - T), flush=True)
    np.savez(f'{W}/{nome}.npz', V=V, F=G, U=U[F].astype(np.float32), C=C, a=a.astype(np.float32), madeira=madeira); im.save(f'{W}/img_{nome}.png', compress_level=1)
