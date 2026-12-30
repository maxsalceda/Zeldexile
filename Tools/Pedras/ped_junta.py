"""Junta as pedras de <pasta>/*.npz numa pintura só e nos arquivos do jogo.  python ped_junta.py <pasta>
Resources/Models/Nature/pedras.bytes: int quantas; cada uma: nome (int tamanho + ascii), float altura, e duas malhas (perto, longe): int pontos, int triângulos,
pontos (3 float), normais (3 float), uv (2 float), triângulos (3 int).  Eixos da Unity (x, z, y do Blender).
Resources/Textures/pedras_tom.png: R tom (0,5 = a cor da pedra), G musgo, B sombra das fendas.  pedras_relevo.png: para onde a pedra olha, nos eixos dela."""
import sys, struct, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from ped_lista import CONJUNTOS
from PIL import Image, ImageFilter
R = 'D:/19 - Zeldexile/Zeldexile/Assets/Zeldexile/Resources/'; E = sys.argv[1]; SAI = sys.argv[2] if len(sys.argv) > 2 else None; T = 4096
P = [dict(p, conj=c) for c, d in CONJUNTOS.items() for p in d['pedras']]
# Lugares: quadros em grade de 512; os maiores primeiro.
livre = np.ones((T // 512, T // 512), bool); lugar = {}
for p in sorted(P, key=lambda p: -p['tela']):
    n = p['tela'] // 512; y, x = next((y, x) for y in range(9 - n) for x in range(9 - n) if livre[y:y + n, x:x + n].all()); livre[y:y + n, x:x + n] = False; lugar[p['nome']] = (x * 512, y * 512)
def lum(a): return a @ np.array([.30, .59, .11], np.float32)
def borra(a, r): return np.asarray(Image.fromarray(np.uint8(np.clip(a, 0, 1) * 255)).filter(ImageFilter.GaussianBlur(r)), np.float32) / 255
tom, rel = np.zeros((T, T, 3), np.float32), np.zeros((T, T, 3), np.float32); tom[:] = (.5, 0, 1); rel[:] = .5; saida = [struct.pack('<i', len(P))]
for p in P:
    d = np.load(f'{E}/{p["nome"]}.npz'); c = d['EMIT'].astype(np.float32); n = d['NORMAL'].astype(np.float32); ao = lum(d['AO'].astype(np.float32)); tem = n.sum(-1) > .02; t = p['tela']
    c = np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-6) ** (1 / 2.4) - .055) if p.get('linear', True) else c
    # Onde sobrou raiz de capim ou um furo, o relevo assado vira de repente num pontinho: a rocha em volta o cobre.
    nx = n * 2 - 1; w0 = borra(tem.astype(np.float32), t / 60); med = np.stack([borra(n[..., i] * tem, t / 60) for i in range(3)], -1) / np.maximum(w0, .02)[..., None] * 2 - 1
    ponto = tem & ((nx * med).sum(-1) / np.maximum(np.linalg.norm(nx, axis=-1) * np.linalg.norm(med, axis=-1), .05) < .25) & (ao < .62)
    ruim = borra(ponto.astype(np.float32), t / 400) > .10; ruim |= ~tem; bom = (tem & ~ruim).astype(np.float32)
    def cobre(a):
        y = a.copy(); falta = ruim.copy()
        for raio in (t / 90, t / 40, t / 16):
            w = borra(bom, raio); k = falta & (w > .08); y[k] = (borra(a * bom, raio) / np.maximum(w, .01))[k]; falta = falta & ~k
        return y
    ao = cobre(ao); c = np.stack([cobre(c[..., i]) for i in range(3)], -1); n = np.stack([cobre(n[..., i]) for i in range(3)], -1); tem = tem | (borra(bom, t / 40) > .08)
    l = lum(c); r, g, b = c[..., 0], c[..., 1], c[..., 2]
    musgo = np.clip((g - np.maximum(r * .98, b * 1.10)) / .07, 0, 1)
    if p['conj'] == 'monolitos': musgo = np.clip(((r + g) / 2 - b * 1.45) / .08, 0, 1)
    if p['conj'] == 'trio': musgo = np.maximum(musgo, np.clip((l - .62) / .10, 0, 1) * np.clip((b - r) / .02 + .5, 0, 1))   # no vale não neva: onde havia neve, musgo
    pedra = tem & (musgo < .3); base = np.median(l[pedra]); fora = np.median(l[tem & (musgo > .6)]) if (tem & (musgo > .6)).sum() > 500 else base
    ref = base * (1 - musgo) + fora * musgo; x = l / np.maximum(ref, .02)
    # O desenho largo da luz do modelo fica pela metade: quem ilumina é o sol do jogo. As rachaduras e quinas ficam inteiras.
    largo = borra(x / 2, t / 26) * 2; x = x / np.maximum(largo, .2) * (1 + (largo - 1) * .45)
    q = np.stack([np.clip(.5 + (x - 1) * .5, .04, .98), borra(musgo, t / 700), np.clip(ao * 1.15, 0, 1)], -1); q[~tem] = (.5, 0, 1)
    X, Y = lugar[p['nome']]; tom[Y:Y + t, X:X + t] = q; nn = n[..., [0, 2, 1]]; nn[~tem] = .5; rel[Y:Y + t, X:X + t] = nn
    print('%-11s base %.2f musgo %.2f sombra %.2f' % (p['nome'], base, musgo[tem].mean(), ao[tem].mean()))
    nome = p['nome'].encode(); s = [struct.pack('<i', len(nome)), nome, struct.pack('<f', d['pV'][:, 2].max())]
    for y in 'pl':
        V, N, F, U = d[y + 'V'], d[y + 'N'], d[y + 'F'], d[y + 'U']; U = (U * t + [X, Y]) / T
        K = np.concatenate([V[F].reshape(-1, 3), N[F].reshape(-1, 3), U.reshape(-1, 2)], 1).astype(np.float32); K, inv = np.unique(np.round(K, 5), axis=0, return_inverse=True)
        f = inv.reshape(-1, 3)[:, ::-1]; s += [struct.pack('<ii', len(K), len(f)), K[:, [0, 2, 1]].astype('<f4').tobytes(), K[:, [3, 5, 4]].astype('<f4').tobytes(), K[:, 6:8].astype('<f4').tobytes(), f.astype('<i4').tobytes()]
    saida += s
def png(a, n): Image.fromarray(np.uint8(np.clip(a[::-1], 0, 1) * 255 + .5)).save(n, compress_level=6)
D = SAI or R; A, B, C = (D + '/pedras.bytes', D + '/pedras_tom.png', D + '/pedras_relevo.png') if SAI else (R + 'Models/Nature/pedras.bytes', R + 'Textures/pedras_tom.png', R + 'Textures/pedras_relevo.png')
open(A, 'wb').write(b''.join(saida)); png(tom, B); png(rel, C); print('ok', len(P), os.path.getsize(A) // 1024, 'KB')
