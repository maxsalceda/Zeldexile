"""Fecha a Árvore Anciã nos arquivos do jogo.  python an_junta.py <pasta de trabalho> [pasta de prova em vez do jogo]
Resources/Models/Nature/ancia.bytes: madeira e copa, quatro níveis cada; cada malha: int pontos, int triângulos, os pontos e os triângulos (3 int).
Um ponto são 32 bytes: lugar (3 float), normal (4 sbyte), cor (4 byte: a = quanto balança), marca (3 float: madeira = uv e 0; copa = luz do céu que chega, ponta da folha e 0).
Eixos da Unity.
Resources/Textures/ancia_casca.png: cor, A = sombra das fendas.  ancia_relevo.png: para onde a casca olha, nos eixos da árvore."""
import sys, os, struct, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from an_medida import metros
from PIL import Image, ImageFilter
W = sys.argv[1]; SAI = sys.argv[2] if len(sys.argv) > 2 else None; T = time.time(); R = 'D:/19 - Zeldexile/Zeldexile/Assets/Zeldexile/Resources/'
LUM = np.array([.30, .59, .11], np.float32)
def sobe(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def cinza(h): return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)
def balanco(P):     # madeira e copa pela mesma conta: o galho nunca se solta da ramada
    return .26 * sobe(6, 38, np.hypot(P[:, 0], P[:, 1])) * sobe(22, 44, P[:, 2]) + .05 * sobe(24, 58, P[:, 2])

# ---------------------------------------------------------------- copa: volume, luz do céu, normal da massa
d = np.load(f'{W}/folha.npz'); V = metros(d['V']); C = d['C'].astype(np.float32) / 255; F = d['F']; q = .36
lo = V.min(0) - 5; n = np.ceil((V.max(0) + 5 - lo) / q).astype(int); g = ((V - lo) / q).astype(np.int64); D = np.bincount(g[:, 0] * n[1] * n[2] + g[:, 1] * n[2] + g[:, 2], minlength=n.prod()).reshape(n).astype(np.float32)
D = np.minimum(D / np.percentile(D[D > 0], 60), 1)
def borra(A, s):
    k = np.exp(-.5 * (np.arange(-int(3 * s + 1), int(3 * s + 2)) / s) ** 2); k = (k / k.sum()).astype(np.float32); r = len(k) // 2
    for e in range(3): A = sum(np.roll(A, i - r, e) * k[i] for i in range(len(k)))
    return A
massa = borra(D, 1.0 / q); fino = borra(D, .45 / q); G = np.stack(np.gradient(-massa), -1); G /= np.maximum(np.linalg.norm(G, axis=-1, keepdims=True), 1e-6)
def ve(dirs, passo, vezes, peso):
    s = np.zeros_like(D)
    for v in dirs:
        t = np.ones_like(D)
        for i in range(1, vezes + 1): o = np.round(v * i * passo / q).astype(int); t *= 1 - peso * np.roll(fino, tuple(-o), (0, 1, 2))
        s += t
    return s / len(dirs)
i = np.arange(20) + .5; z = 1 - i / 20 * .85; a = i * 2.39996; ceu = ve(np.stack([np.cos(a) * np.sqrt(1 - z * z), np.sin(a) * np.sqrt(1 - z * z), z], 1), .72, 9, .62)
print('volume', n, '%.0f s' % (time.time() - T), flush=True)
def em(A, P): k = np.clip(((P - lo) / q - .5), 0, np.array(n) - 1.001); i = k.astype(int); f = (k - i).astype(np.float32); return sum(A[i[:, 0] + x, i[:, 1] + y, i[:, 2] + w] * ((f[:, 0] if x else 1 - f[:, 0]) * (f[:, 1] if y else 1 - f[:, 1]) * (f[:, 2] if w else 1 - f[:, 2])).reshape(-1, *[1] * (A.ndim - 3)) for x in (0, 1) for y in (0, 1) for w in (0, 1))
meio = V[F].mean(1); tom0 = C @ LUM; p5, p50, p95 = np.percentile(tom0, [5, 50, 95]); claro = np.interp(tom0, [p5, p50, p95], [0, .5, 1]).astype(np.float32); print('tom do original', p5, p50, p95)
def do_original(P, c):  # o tom que o original tem ali, na média de um cubo de lado c
    k = lambda X: ((X - lo) / c).astype(np.int64) @ np.array([1 << 42, 1 << 21, 1])
    a = k(meio); u, inv = np.unique(a, return_inverse=True); m = np.bincount(inv, claro) / np.bincount(inv); j = np.clip(np.searchsorted(u, k(P)), 0, len(u) - 1); return np.where(u[j] == k(P), m[j], -1)
FUNDO, MEIO, LUZ = np.array([.094, .301, .193], np.float32), np.array([.222, .480, .170], np.float32), np.array([.490, .735, .240], np.float32)
malhas = []; copa = []
faixa = None
# As folhas do modelo e o miolo escuro por dentro, cada nível com folhas maiores e em menor número: nenhum vira bola lisa.
for k, partes in enumerate(([f'fatia{j}_55000' for j in range(6)] + ['miolo'],) * 4):
    P, f, dentro = [], [], []; z = 0
    for x in partes: e = np.load(f'{W}/{x}.npz'); P.append(e['V']); f.append(e['F'] + z); dentro.append(np.full(len(e['V']), x == 'miolo')); z += len(e['V'])
    P = metros(np.concatenate(P)); f = np.concatenate(f); dentro = np.concatenate(dentro)
    if k:           # folhas vizinhas viram uma só, na ponta da que sai mais longe: a franja continua franja
        g = ((P - lo) / (0, .62, 1.0, 1.55)[k]).astype(np.int64) @ np.array([1 << 42, 1 << 21, 1]) * 2 + dentro; o = np.lexsort((em(fino, P), g)); _, i, inv = np.unique(g[o], return_index=True, return_inverse=True); para = np.empty(len(P), int); para[o] = o[i][inv]
        f = para[f]; f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 2] != f[:, 0])]; _, i = np.unique(np.sort(f, 1), axis=0, return_index=True); f = f[i]; u, inv = np.unique(f, return_inverse=True); P, dentro, f = P[u], dentro[u], inv.reshape(-1, 3)
    N = np.zeros_like(P); x = np.cross(P[f[:, 1]] - P[f[:, 0]], P[f[:, 2]] - P[f[:, 0]])
    for j in range(3): np.add.at(N, f[:, j], x)
    N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); g = em(G, P); g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-6); s = (.70, .78, .88, .94)[k]; M = N * (1 - s) + g * s; M /= np.maximum(np.linalg.norm(M, axis=1, keepdims=True), 1e-6)
    luz = em(ceu, P) * .74 + (g[:, 2] * .5 + .5) * .26
    if faixa is None: faixa = np.percentile(luz, [4, 50, 96])
    luz = np.interp(luz, faixa, [.05, .52, 1]).astype(np.float32)
    luz[dentro] *= .45; ponta = 1 - np.clip(em(fino, P) / .55, 0, 1); ponta[dentro] = 0
    tom = do_original(P, (.12, .26, .6, 1.2)[k])
    for c in (.3, .7, 1.6, 4): tom = np.where(tom < 0, do_original(P, c), tom)
    tom = np.where(tom < 0, .5, tom); tom[dentro] *= .5; ponta = np.clip(ponta * .6 + tom * .4, 0, 1); y = np.clip(luz * .62 + tom * .52 - .07, 0, 1)
    if k == 0: perto = (P[~dentro], np.stack([y, luz, ponta], 1)[~dentro], em(fino, P)[~dentro])
    if k > 1:       # os de longe levam o tom que as folhas de perto têm naquele lugar, contando mais as de fora: a troca de nível não clareia a copa
        s = np.zeros((len(P), 4))
        for c, w in ((1.1, 1), (2.6, .05), (6, .001), (40, 1e-6)):
            a = lambda X: ((X - lo) / c).astype(np.int64) @ np.array([1 << 42, 1 << 21, 1]); z = np.exp(-4 * perto[2]); u, inv = np.unique(a(perto[0]), return_inverse=True); m = np.stack([np.bincount(inv, z * v) for v in (perto[1][:, 0], perto[1][:, 1], perto[1][:, 2], np.ones(len(z)))], 1)
            j = np.clip(np.searchsorted(u, a(P)), 0, len(u) - 1); t = u[j] == a(P); s[t] += m[j[t]] * w
        y, luz, ponta = (s[:, :3] / np.maximum(s[:, 3:], 1e-12)).T.astype(np.float32)
    y = y[:, None]
    cor = np.where(y < .5, FUNDO + (MEIO - FUNDO) * y * 2, MEIO + (LUZ - MEIO) * (y * 2 - 1))
    copa.append((P, M, cor, balanco(P), np.stack([luz, ponta], 1), f)); print('copa', k, len(P), len(f), 'luz', luz.mean().round(2), 'cor', y.mean().round(2), '%.0f s' % (time.time() - T), flush=True)

# ---------------------------------------------------------------- madeira
d = dict(np.load(f'{W}/madeira_pronta.npz')); c = d['EMIT'].astype(np.float32) / 255; rel = d['NORMAL'].astype(np.float32) / 255; ao = d['AO'][..., 0].astype(np.float32) / 255; tem = d['NORMAL'].sum(-1) > 8; t = c.shape[0]
def b2(a, r): return np.asarray(Image.fromarray(np.uint8(np.clip(a, 0, 1) * 255)).filter(ImageFilter.GaussianBlur(r)), np.float32) / 255
l = c @ LUM; musgo = b2(np.clip((c[..., 1] - c[..., 0] * 1.02) / .10, 0, 1), 1.2); palido = np.clip((c[..., 2] - c[..., 0] * .72) / .12, 0, 1) * (1 - musgo); lenho = tem & (musgo < .2) & (palido < .3)
w0 = np.maximum(b2(lenho.astype(np.float32), 40), .02); largo = b2(l * lenho, 40) / w0; base = np.median(l[lenho]); print('casca: tom', base, 'musgo', musgo[tem].mean(), 'liquen', palido[tem].mean())
# A luz larga que veio pintada fica pela metade (quem ilumina é o sol do jogo); fendas e veios ficam inteiros, na cor da casca do vale.
x = l / np.maximum(largo, .06) * (1 + (np.clip(largo / base, .5, 1.6) - 1) * .5); x = np.clip(x, .2, 1.9)
quente = np.clip((x - .55) / .9, 0, 1)[..., None]; casca = (np.array([.66, .70, .84], np.float32) * (1 - quente) + np.array([1.10, 1.02, .90], np.float32) * quente) * np.array([.50, .33, .21], np.float32) * x[..., None]
m0 = np.percentile(l[tem & (musgo > .7)], [5, 95]); z = np.clip((l - m0[0]) / (m0[1] - m0[0]), 0, 1)[..., None]; verde = np.array([.20, .32, .13], np.float32) * (1 - z) + np.array([.50, .62, .24], np.float32) * z
liq = np.array([.60, .62, .52], np.float32) * (l / max(np.median(l[tem & (palido > .6)]) if (tem & (palido > .6)).sum() > 99 else .5, .1))[..., None]
cor = casca * (1 - musgo[..., None]) + verde * musgo[..., None]; cor = cor * (1 - palido[..., None] * .8) + liq * palido[..., None] * .8; fenda = np.clip(ao * 1.12, 0, 1); cor[~tem] = (.40, .27, .18); fenda[~tem] = 1; rel = rel[..., [0, 2, 1]]; rel[~tem] = .5
# O pé do original é oco e arqueado (a beira do tronco fica 1,5 m acima da ponta das raízes): cada rumo e cada raio descem até encostar no chão.
def chao(P):
    g = np.zeros((72, 28)); g[:] = 99; r, a = np.hypot(P[:, 0], P[:, 1]), np.degrees(np.arctan2(P[:, 1], P[:, 0])) % 360; m = (P[:, 2] < 4) & (r < 28); np.minimum.at(g, ((a[m] / 5).astype(int), r[m].astype(int)), P[m, 2]); tem = g < 99
    x = np.where(tem, g, 0); w = tem.astype(float)
    def b(z): return sum(np.roll(z, i, 0) * j for i, j in ((-2, .1), (-1, .2), (0, .4), (1, .2), (2, .1)))
    for _ in range(6): y, v = b(x * w), b(w); e = lambda z: np.pad(z, ((0, 0), (1, 1)), 'edge'); y, v = [e(z)[:, :-2] * .2 + z * .6 + e(z)[:, 2:] * .2 for z in (y, v)]; x = np.where(w > .999, x, y / np.maximum(v, 1e-9)); w = np.where(tem, 1, np.minimum(v * 9, .5))
    return b(np.pad(x, ((0, 0), (1, 1)), 'edge')[:, 1:-1])
def assenta(P):
    r, a = np.minimum(np.hypot(P[:, 0], P[:, 1]) - .5, 26.9), np.degrees(np.arctan2(P[:, 1], P[:, 0])) % 360 / 5 - .5; i, j = np.floor(a).astype(int), np.maximum(np.floor(r).astype(int), 0); u, v = a - i, np.clip(r - j, 0, 1)
    h = sum(CHAO[(i + x) % 72, j + y] * (u if x else 1 - u) * (v if y else 1 - v) for x in (0, 1) for y in (0, 1)); Q = P.copy(); Q[:, 2] -= h * (1 - sobe(h + .3, h + 3.2, P[:, 2])); return Q     # só a barra se estica: o dorso das raízes fica como veio
for _ in range(3):
    CHAO = np.maximum(chao(d['V0']), 0)
    for k in range(4): d[f'V{k}'] = assenta(d[f'V{k}'])
print('pé: a beira fica em', np.percentile(chao(d['V0']), [5, 50, 95]).round(2))
mad = []
for k in range(4):
    P, N, f, U = d[f'V{k}'], d[f'N{k}'], d[f'F{k}'], d[f'U{k}']; K = np.concatenate([P[f].reshape(-1, 3), N[f].reshape(-1, 3), U.reshape(-1, 2)], 1); _, i, inv = np.unique(np.round(K, 4), axis=0, return_index=True, return_inverse=True); K = K[i]
    mad.append((K[:, :3], K[:, 3:6], np.full((len(K), 3), 1.0), balanco(K[:, :3]), K[:, 6:], inv.reshape(-1, 3))); print('madeira', k, len(K), len(f))
PONTO = np.dtype([('p', '<f4', 3), ('n', 'i1', 4), ('c', 'u1', 4), ('u', '<f4', 3)])
def grava(P, N, c, b, u, f):
    k = np.zeros(len(P), PONTO); k['p'] = P[:, [0, 2, 1]]; k['n'][:, :3] = np.round(N[:, [0, 2, 1]] * 127); k['c'][:, :3] = np.round(np.clip(c, 0, 1) * 255); k['c'][:, 3] = np.round(np.clip(b, 0, 1) * 255); k['u'][:, :2] = u
    return [struct.pack('<ii', len(P), len(f)), k.tobytes(), f[:, ::-1].astype('<i4').tobytes()]
D = SAI or None; A, B, E = (f'{D}/ancia.bytes', f'{D}/ancia_casca.png', f'{D}/ancia_relevo.png') if D else (R + 'Models/Nature/ancia.bytes', R + 'Textures/ancia_casca.png', R + 'Textures/ancia_relevo.png')
open(A, 'wb').write(b''.join(y for m in mad + copa for y in grava(*m)))
def png(a, n): Image.fromarray(np.uint8(np.clip(a[::-1], 0, 1) * 255 + .5)).save(n, compress_level=3)
png(np.concatenate([cor, fenda[..., None]], -1), B); png(rel, E); print('ok', os.path.getsize(A) // 1024, 'KB', '%.0f s' % (time.time() - T))
