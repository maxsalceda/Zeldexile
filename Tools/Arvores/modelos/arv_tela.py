"""Fotografa um pedaço de malha sem o Blender: qual face, e onde nela, cada ponto da tela enxerga (vista reta, z-buffer, em lotes que cabem na memória)."""
import numpy as np

def olha(A, B, D, e, o, d, cen, lado, S, folga=3.0, lote=3_000_000, semente=0):
    """A, B, D: cantos; e, o, d: direita, cima e rumo de quem olha; devolve face (-1 = vazio), pesos (u, v) e fundo (ao longo de d)."""
    px = lado / S; N = np.cross(B - A, D - A); ar = np.linalg.norm(N, axis=1) / 2; de = np.abs(N @ d) / 2
    m = np.clip(np.ceil(np.maximum(de, ar * .15) / px ** 2 * folga), 1, 200000).astype(np.int64); fim = np.cumsum(m); rng = np.random.default_rng(semente)
    z = np.full(S * S, -np.inf, np.float32); face = np.full(S * S, -1, np.int32); uv = np.zeros((S * S, 2), np.float32); k0 = 0
    while k0 < len(m):
        k1 = max(k0 + 1, int(np.searchsorted(fim, (fim[k0 - 1] if k0 else 0) + lote))); i = np.repeat(np.arange(k0, k1, dtype=np.int32), m[k0:k1]); a = rng.random((len(i), 2), dtype=np.float32); s = a.sum(1) > 1; a[s] = 1 - a[s]
        P = A[i] + (B[i] - A[i]) * a[:, :1] + (D[i] - A[i]) * a[:, 1:] - cen; x = np.floor((P @ e) / px + S / 2).astype(np.int32); y = np.floor(S / 2 - (P @ o) / px).astype(np.int32); f = (P @ d).astype(np.float32)
        ok = (x >= 0) & (x < S) & (y >= 0) & (y < S); q = y[ok] * S + x[ok]; f = f[ok]; g = f > z[q]; q, f = q[g], f[g]; j = np.where(ok)[0][g]; r = np.argsort(f); q, f, j = q[r], f[r], j[r]
        t = np.full(S * S, -1, np.int64); t[q] = np.arange(len(q)); w = np.where(t >= 0)[0]; z[w] = f[t[w]]; face[w] = i[j[t[w]]]; uv[w] = a[j[t[w]]]; k0 = k1
    return face.reshape(S, S), uv.reshape(S, S, 2), z.reshape(S, S)

def cor(I, U, face, uv):
    """Cor da pintura original (I) em cada ponto visto."""
    h, w = I.shape[:2]; m = face >= 0; t = U[face[m]]; p = t[:, 0] + (t[:, 1] - t[:, 0]) * uv[m][:, :1] + (t[:, 2] - t[:, 0]) * uv[m][:, 1:]; s = np.zeros(face.shape + (3,), np.float32)
    s[m] = I[np.clip((p[:, 1] % 1 * h).astype(int), 0, h - 1), np.clip((p[:, 0] % 1 * w).astype(int), 0, w - 1)] / 255.; return s
